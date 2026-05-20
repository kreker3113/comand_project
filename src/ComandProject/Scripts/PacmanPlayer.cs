using Godot;
using System;
using System.Collections.Generic;
using GameLogic;

namespace ComandProject.Scripts
{
    /// <summary>
    /// Pacman player controller — handles input, movement, and collision.
    /// Uses F# GameLogic for scoring and maze data.
    /// </summary>
    public partial class PacmanPlayer : Area2D
    {
        [Export] public float Speed = 160f;
        [Export] public float PowerSpeed = 200f;

        private MazeData.Maze _maze;
        private MazeData.Position _gridPos;
        private MazeData.Direction _currentDir = MazeData.Direction.Idle;
        private MazeData.Direction _nextDir = MazeData.Direction.Idle;
        private Vector2 _pixelPos;
        private float _tileSize = 32f;

        private Scoring.Score _score;
        private GameManager _gameManager;

        // Animation
        private Sprite2D _sprite;
        private AnimationPlayer _animPlayer;
        private float _mouthTimer = 0f;
        private bool _mouthOpen = true;

        // Signals
        [Signal] public delegate void PelletEatenEventHandler(int points, bool isPowerPellet);
        [Signal] public delegate void GhostCollisionEventHandler(Node2D ghost);
        [Signal] public delegate void ScoreUpdatedEventHandler(int points);

        public MazeData.Position GridPosition => _gridPos;
        public MazeData.Direction CurrentDirection => _currentDir;
        public Scoring.Score Score => _score;
        public MazeData.Maze GetMaze() => _maze;

        private bool _createdVisual = false;

        public override void _Ready()
        {
            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            _animPlayer = GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
            _gameManager = GetParent<GameManager>();

            _createdVisual = (_sprite == null || _sprite.Texture == null);
            _score = Scoring.initialScore;
        }

        public override void _Draw()
        {
            if (!_createdVisual) return;
            DrawCircle(Vector2.Zero, 14f, Colors.Yellow);
            DrawCircle(Vector2.Zero, 13f, Colors.Black with { A = 0.3f });
        }

        public void Initialize(MazeData.Maze maze, MazeData.Position startPos)
        {
            _maze = maze;
            _gridPos = startPos;
            _pixelPos = GridToPixel(startPos);
            GD.Print($"[Pacman] Initialize at ({startPos.X},{startPos.Y}), pixel=({_pixelPos.X:F0},{_pixelPos.Y:F0}), maze tile={maze.Grid[startPos.X, startPos.Y]}");
            Position = _pixelPos;
            _currentDir = MazeData.Direction.Idle;
            _nextDir = MazeData.Direction.Idle;
            QueueRedraw();
        }

        public void Reset(MazeData.Position startPos)
        {
            _gridPos = startPos;
            _pixelPos = GridToPixel(startPos);
            Position = _pixelPos;
            _currentDir = MazeData.Direction.Idle;
            _nextDir = MazeData.Direction.Idle;
            QueueRedraw();
        }

        private int _frameCount = 0;

        public override void _Process(double delta)
        {
            if (_gameManager == null || !_gameManager.IsPlaying) return;

            _frameCount++;
            float dt = (float)delta;

            if (_frameCount == 1)
                GD.Print($"[Pacman] First frame! Pos=({_gridPos.X},{_gridPos.Y}) Dir={_currentDir}");

            HandleInput();
            MovePlayer(dt);
            UpdateAnimation(dt);
            CheckPelletCollection();
        }

        private bool _inputLogged = false;

        private void HandleInput()
        {
            if (Input.IsActionPressed("move_up"))
            {
                if (!_inputLogged) { GD.Print("[Pacman] Input: UP"); _inputLogged = true; }
                _nextDir = MazeData.Direction.Up;
            }
            else if (Input.IsActionPressed("move_down"))
            {
                if (!_inputLogged) { GD.Print("[Pacman] Input: DOWN"); _inputLogged = true; }
                _nextDir = MazeData.Direction.Down;
            }
            else if (Input.IsActionPressed("move_left"))
            {
                if (!_inputLogged) { GD.Print("[Pacman] Input: LEFT"); _inputLogged = true; }
                _nextDir = MazeData.Direction.Left;
            }
            else if (Input.IsActionPressed("move_right"))
            {
                if (!_inputLogged) { GD.Print("[Pacman] Input: RIGHT"); _inputLogged = true; }
                _nextDir = MazeData.Direction.Right;
            }
        }

        private void MovePlayer(float dt)
        {
            // Try to switch to queued direction when near grid center
            if (_nextDir != MazeData.Direction.Idle && IsNearGridCenter())
            {
                var turnTarget = MazeData.adjacentPos(_gridPos, _nextDir);
                if (MazeData.isWalkablePos(_maze, turnTarget))
                {
                    _currentDir = _nextDir;
                    _nextDir = MazeData.Direction.Idle;
                }
            }

            if (_currentDir == MazeData.Direction.Idle) return;

            // Check if the tile directly ahead is walkable
            var ahead = MazeData.adjacentPos(_gridPos, _currentDir);
            if (!MazeData.isWalkablePos(_maze, ahead))
            {
                // Snap to current grid center and stop
                _pixelPos = GridToPixel(_gridPos);
                Position = _pixelPos;
                _currentDir = MazeData.Direction.Idle;
                return;
            }

            // Move forward
            var delta = MazeData.directionDelta(_currentDir);
            float moveAmount = GetCurrentSpeed() * dt;
            _pixelPos += new Vector2(delta.X * moveAmount, delta.Y * moveAmount);

            // Check if we've entered the next tile
            var newGrid = PixelToGrid(_pixelPos);
            if (newGrid.X != _gridPos.X || newGrid.Y != _gridPos.Y)
            {
                if (MazeData.isWalkablePos(_maze, newGrid))
                    _gridPos = newGrid;
                else
                {
                    // Overshot — snap back
                    _pixelPos = GridToPixel(_gridPos);
                    _currentDir = MazeData.Direction.Idle;
                }
            }

            Position = _pixelPos;
        }


        private float GetCurrentSpeed()
        {
            return _gameManager != null && _gameManager.IsPowerMode ? PowerSpeed : Speed;
        }

        private bool IsNearGridCenter()
        {
            var center = GridToPixel(_gridPos);
            float threshold = GetCurrentSpeed() * 0.016f + 4f;
            return _pixelPos.DistanceTo(center) < threshold;
        }

        private void CheckPelletCollection()
        {
            var tile = MazeData.getTile(_maze, _gridPos);
            if (tile == MazeData.Tile.Pellet)
            {
                _score = Scoring.eatPellet(_score);
                _maze = MazeData.consumePellet(_maze, _gridPos);
                EmitSignal(SignalName.PelletEaten, Scoring.pelletPoints, false);
                EmitSignal(SignalName.ScoreUpdated, _score.Points);
            }
            else if (tile == MazeData.Tile.PowerPellet)
            {
                _score = Scoring.eatPowerPellet(_score);
                _maze = MazeData.consumePellet(_maze, _gridPos);
                EmitSignal(SignalName.PelletEaten, Scoring.powerPelletPoints, true);
                EmitSignal(SignalName.ScoreUpdated, _score.Points);
            }
        }

        private void OnBodyEntered(Node2D body)
        {
            if (body is Ghost ghost)
            {
                EmitSignal(SignalName.GhostCollision, ghost);
            }
        }

        private void UpdateAnimation(float dt)
        {
            _mouthTimer += dt;
            if (_mouthTimer > 0.15f)
            {
                _mouthTimer = 0f;
                _mouthOpen = !_mouthOpen;
            }

            if (_sprite != null)
            {
                float rotation = _sprite.Rotation;
                if (_currentDir == MazeData.Direction.Right) rotation = 0f;
                else if (_currentDir == MazeData.Direction.Down) rotation = Mathf.Pi / 2f;
                else if (_currentDir == MazeData.Direction.Left) rotation = Mathf.Pi;
                else if (_currentDir == MazeData.Direction.Up) rotation = -Mathf.Pi / 2f;
                _sprite.Rotation = rotation;
            }
        }

        public void EatGhost(int combo)
        {
            _score = Scoring.eatGhost(_score);
            EmitSignal(SignalName.ScoreUpdated, _score.Points);
        }

        public (Scoring.Score score, bool gameOver) LoseLife()
        {
            var result = Scoring.loseLife(_score);
            return (result.Item1, result.Item2);
        }

        public void NextLevel()
        {
            _score = Scoring.nextLevel(_score);
        }

        // ── Grid ↔ Pixel conversion ──

        private Vector2 GridToPixel(MazeData.Position pos)
        {
            return new Vector2(pos.X * _tileSize + _tileSize / 2, pos.Y * _tileSize + _tileSize / 2);
        }

        private MazeData.Position PixelToGrid(Vector2 pixel)
        {
            return new MazeData.Position(
                Mathf.RoundToInt(pixel.X / _tileSize),
                Mathf.RoundToInt(pixel.Y / _tileSize));
        }
    }
}
