using Godot;
using System;
using System.Linq;
using GameLogic;

namespace ComandProject.Scripts
{
    /// <summary>
    /// Ghost entity — uses both Prolog AI (via GhostAI bridge) and F# PathFinding.
    /// Each ghost has a unique ID (0=Blinky, 1=Pinky, 2=Inky, 3=Clyde).
    /// </summary>
    public partial class Ghost : Area2D
    {
        [Export] public int GhostId = 0;           // 0=Blinky, 1=Pinky, 2=Inky, 3=Clyde
        [Export] public float NormalSpeed = 120f;
        [Export] public float FrightenedSpeed = 60f;
        [Export] public float EatenSpeed = 200f;
        [Export] public Color GhostColor = Colors.Red;

        private MazeData.Maze _maze;
        private MazeData.Position _gridPos;
        private MazeData.Direction _currentDir = MazeData.Direction.Up;
        private Vector2 _pixelPos;
        private float _tileSize = 32f;

        private GhostAI _ai;
        private GhostAI.GhostMode _mode = GhostAI.GhostMode.Scatter;
        private GameManager _gameManager;

        // Ghost states
        private bool _isEaten = false;
        private MazeData.Position _spawnPos;
        private MazeData.Position _housePos;

        // Animation
        private Sprite2D _sprite;
        private AnimationPlayer _animPlayer;
        private float _frightenedTimer = 0f;
        private bool _frightenedFlash = false;

        // Direction change cooldown
        private float _dirChangeCooldown = 0f;
        private const float DirChangeDelay = 0.1f;

        // Signals
        [Signal] public delegate void GhostReadyEventHandler();

        public MazeData.Position GridPosition => _gridPos;
        public MazeData.Direction CurrentDirection => _currentDir;
        public GhostAI.GhostMode Mode => _mode;
        public bool IsEaten => _isEaten;
        public int Id => GhostId;

        private bool _createdVisual = false;

        public override void _Ready()
        {
            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            _animPlayer = GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
            _gameManager = GetParent<GameManager>();

            _createdVisual = (_sprite == null || _sprite.Texture == null);

            if (_sprite != null)
                _sprite.Modulate = GhostColor;
        }

        public override void _Draw()
        {
            if (!_createdVisual) return;
            DrawCircle(Vector2.Zero, 14f, GhostColor);
            // Simple eyes
            DrawCircle(new Vector2(-5, -5), 3f, Colors.White);
            DrawCircle(new Vector2(5, -5), 3f, Colors.White);
        }

        public void Initialize(MazeData.Maze maze, MazeData.Position startPos, GhostAI ai)
        {
            _maze = maze;
            _spawnPos = startPos;
            _housePos = startPos;
            _gridPos = startPos;
            _pixelPos = GridToPixel(startPos);
            Position = _pixelPos;
            _ai = ai;
            _mode = GhostAI.GhostMode.Scatter;
            _isEaten = false;
            GD.Print($"[Ghost {GhostId}] Initialize at ({startPos.X},{startPos.Y}), hasAI={ai != null}");
            QueueRedraw();
        }

        public void Reset()
        {
            _gridPos = _spawnPos;
            _pixelPos = GridToPixel(_spawnPos);
            Position = _pixelPos;
            _currentDir = MazeData.Direction.Up;
            _mode = GhostAI.GhostMode.Scatter;
            _isEaten = false;
            _frightenedTimer = 0f;

            if (_sprite != null)
                _sprite.Modulate = GhostColor;
        }

        public override void _Process(double delta)
        {
            if (_gameManager == null || !_gameManager.IsPlaying) return;

            float dt = (float)delta;
            _dirChangeCooldown -= dt;

            UpdateMode(dt);
            DecideDirection();
            MoveGhost(dt);
            UpdateAnimation(dt);
        }

        public void SetMode(GhostAI.GhostMode mode)
        {
            _mode = mode;

            if (mode == GhostAI.GhostMode.Frightened)
            {
                _frightenedTimer = (float)Scoring.powerModeDuration(_gameManager?.Level ?? 1);
                _currentDir = MazeData.oppositeDirection(_currentDir); // Reverse on power-up
            }
        }

        public void SetEaten()
        {
            _mode = GhostAI.GhostMode.Eaten;
            _isEaten = true;
            QueueRedraw();
        }

        private void UpdateMode(float dt)
        {
            if (_mode == GhostAI.GhostMode.Frightened)
            {
                _frightenedTimer -= dt;
                if (_frightenedTimer <= 2f)
                    _frightenedFlash = true;
                if (_frightenedTimer <= 0f)
                {
                    _mode = GhostAI.GhostMode.Chase;
                    _frightenedFlash = false;
                }
            }

            // Check if eaten ghost reached home
            if (_isEaten && _gridPos.X == _housePos.X && _gridPos.Y == _housePos.Y)
            {
                _isEaten = false;
                _mode = GhostAI.GhostMode.Chase;
            }
        }

        private void DecideDirection()
        {
            if (_dirChangeCooldown > 0f) return;
            if (!IsNearGridCenter()) return;
            if (_ai == null) return;

            var player = _gameManager?.Pacman;
            if (player == null) return;

            var playerGrid = player.GridPosition;
            var blinkyPos = _gameManager.GetGhostGridPos(0);

            // Use F# PathFinding (reliable, no Prolog parser issues)
            var newDir = _ai.GetDirectionFS(
                GhostId,
                _gridPos,
                _currentDir,
                playerGrid,
                player.CurrentDirection,
                blinkyPos,
                _mode,
                _maze);

            var available = MazeData.availableDirections(_maze, _gridPos);
            if (newDir != _currentDir && available.Contains(newDir))
            {
                _currentDir = newDir;
                _dirChangeCooldown = DirChangeDelay;
            }
        }

        private void MoveGhost(float dt)
        {
            var delta = MazeData.directionDelta(_currentDir);
            float speed = _mode switch
            {
                GhostAI.GhostMode.Frightened => FrightenedSpeed,
                GhostAI.GhostMode.Eaten => EatenSpeed,
                _ => NormalSpeed
            };

            var moveAmount = speed * dt;
            _pixelPos += new Vector2(delta.X * moveAmount, delta.Y * moveAmount);

            var nextGrid = PixelToGrid(_pixelPos);
            if (MazeData.isWalkablePos(_maze, nextGrid))
            {
                _gridPos = nextGrid;
            }

            // Tunnel wrapping
            if (_gridPos.X < 0) _gridPos = new MazeData.Position { X = _maze.Width - 1, Y = _gridPos.Y };
            if (_gridPos.X >= _maze.Width) _gridPos = new MazeData.Position { X = 0, Y = _gridPos.Y };

            _pixelPos = GridToPixel(_gridPos);
            Position = _pixelPos;
        }

        private void UpdateAnimation(float dt)
        {
            if (_sprite == null) return;

            if (_mode == GhostAI.GhostMode.Frightened && !_isEaten)
            {
                _sprite.Modulate = _frightenedFlash && ((int)(_frightenedTimer * 4) % 2 == 0)
                    ? Colors.White : Colors.Blue;
            }
            else if (_isEaten)
            {
                _sprite.Modulate = Colors.Transparent;
            }
            else
            {
                _sprite.Modulate = GhostColor;
            }
        }

        private bool IsNearGridCenter()
        {
            var center = GridToPixel(_gridPos);
            return _pixelPos.DistanceTo(center) < 6f;
        }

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

        // ── Direction conversion ──

        private string DirectionToAtom(MazeData.Direction dir)
        {
            if (dir == MazeData.Direction.Up) return "up";
            if (dir == MazeData.Direction.Down) return "down";
            if (dir == MazeData.Direction.Left) return "left";
            if (dir == MazeData.Direction.Right) return "right";
            return "none";
        }

        private MazeData.Direction AtomToDirection(string atom)
        {
            if (atom == "up") return MazeData.Direction.Up;
            if (atom == "down") return MazeData.Direction.Down;
            if (atom == "left") return MazeData.Direction.Left;
            if (atom == "right") return MazeData.Direction.Right;
            return MazeData.Direction.Idle;
        }
    }
}
