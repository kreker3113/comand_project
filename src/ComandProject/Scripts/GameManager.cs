using Godot;
using System;
using System.Collections.Generic;
using GameLogic;

namespace ComandProject.Scripts
{
    /// <summary>
    /// Main game controller — orchestrates Pacman, ghosts, maze, scoring, and state transitions.
    /// Integrates C# Godot scripts, F# GameLogic library, and Prolog AI engine.
    /// </summary>
    public partial class GameManager : Node2D
    {
        [Export] public float TileSize = 32f;
        [Export] public int StartingLives = 3;

        // Nodes
        private MazeRenderer _mazeRenderer;
        private PacmanPlayer _pacman;
        private List<Ghost> _ghosts = new List<Ghost>();
        private Label _scoreLabel;
        private Label _livesLabel;
        private Label _levelLabel;
        private Label _gameOverLabel;
        private Label _readyLabel;
        private AudioStreamPlayer _eatSound;
        private AudioStreamPlayer _powerSound;
        private AudioStreamPlayer _deathSound;

        // Game state
        private MazeData.Maze _maze;
        private Scoring.Score _score;
        private GhostAI _ghostAI;
        private Random _rng = new Random();

        private bool _isPlaying = false;
        private bool _isPowerMode = false;
        private float _powerTimer = 0f;
        private int _ghostCombo = 0;
        private int _level = 1;

        // Mode timing (scatter/chase cycles)
        private float _modeTimer = 0f;
        private int _modePhase = 0;
        private GhostAI.GhostMode _currentGhostMode = GhostAI.GhostMode.Scatter;

        // Ready sequence
        private float _readyTimer = 0f;
        private bool _isReadyPhase = false;

        public bool IsPlaying => _isPlaying;
        public bool IsPowerMode => _isPowerMode;
        public int Level => _level;
        public PacmanPlayer Pacman => _pacman;

        public override void _Ready()
        {
            try { _ReadyImpl(); }
            catch (Exception ex)
            {
                GD.PrintErr($"[GameManager] _Ready failed: {ex.Message}\n{ex.StackTrace}");
                try { _maze = MazeData.classicMaze; _mazeRenderer?.Initialize(_maze, TileSize); } catch { }
            }
        }

        private void _ReadyImpl()
        {
            // Get child nodes
            _mazeRenderer = GetNodeOrNull<MazeRenderer>("MazeRenderer");
            _pacman = GetNodeOrNull<PacmanPlayer>("Pacman");
            _scoreLabel = GetNodeOrNull<Label>("UI/ScoreLabel");
            _livesLabel = GetNodeOrNull<Label>("UI/LivesLabel");
            _levelLabel = GetNodeOrNull<Label>("UI/LevelLabel");
            _gameOverLabel = GetNodeOrNull<Label>("UI/GameOverLabel");
            _readyLabel = GetNodeOrNull<Label>("UI/ReadyLabel");
            _eatSound = GetNodeOrNull<AudioStreamPlayer>("EatSound");
            _powerSound = GetNodeOrNull<AudioStreamPlayer>("PowerSound");
            _deathSound = GetNodeOrNull<AudioStreamPlayer>("DeathSound");

            // Collect ghosts
            foreach (var child in GetChildren())
            {
                if (child is Ghost g) _ghosts.Add(g);
            }

            // Initialize AI engine
            try
            {
                _ghostAI = new GhostAI();
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[GameManager] Failed to initialize GhostAI: {ex.Message}");
                _ghostAI = null;
            }

            // Connect signals
            if (_pacman != null)
            {
                _pacman.PelletEaten += OnPelletEaten;
                _pacman.GhostCollision += OnGhostCollision;
            }

            // Setup input actions
            SetupInputMap();

            // Start game
            StartNewGame();
        }

        private void SetupInputMap()
        {
            GD.Print($"[Input] Has actions: up={InputMap.HasAction("move_up")} down={InputMap.HasAction("move_down")} left={InputMap.HasAction("move_left")} right={InputMap.HasAction("move_right")}");

            EnsureAction("move_up", Key.W, Key.Up);
            EnsureAction("move_down", Key.S, Key.Down);
            EnsureAction("move_left", Key.A, Key.Left);
            EnsureAction("move_right", Key.D, Key.Right);
            EnsureAction("ui_accept", Key.Enter, Key.Space);
        }

        private void EnsureAction(string action, params Key[] keys)
        {
            if (!InputMap.HasAction(action))
            {
                InputMap.AddAction(action);
                foreach (var key in keys)
                {
                    var ev = new InputEventKey { Keycode = key };
                    InputMap.ActionAddEvent(action, ev);
                }
            }
        }

        public void StartNewGame()
        {
            _level = 1;
            _score = Scoring.withLives(Scoring.initialScore, StartingLives);
            _ghostCombo = 0;

            LoadLevel();
            UpdateUI();
        }

        private void LoadLevel()
        {
            GD.Print("[GameManager] LoadLevel start");

            // Create fresh maze from F# MazeData
            _maze = MazeData.classicMaze;
            GD.Print($"[GameManager] maze loaded: W={_maze?.Width} H={_maze?.Height} grid={((_maze?.Grid != null) ? "OK" : "NULL")}");

            // Initialize maze renderer
            GD.Print($"[GameManager] mazeRenderer={((_mazeRenderer != null) ? "found" : "NULL")}");
            _mazeRenderer?.Initialize(_maze, TileSize);
            GD.Print("[GameManager] mazeRenderer.Initialize done");


            // Initialize Pacman
            _pacman?.Initialize(_maze, MazeData.pacmanStart);

            // Initialize ghosts
            var ghostStarts = new[]
            {
                (0, MazeData.blinkyStart),
                (1, MazeData.pinkyStart),
                (2, MazeData.inkyStart),
                (3, MazeData.clydeStart)
            };

            foreach (var ghost in _ghosts)
            {
                var start = ghost.GhostId switch
                {
                    0 => MazeData.blinkyStart,
                    1 => MazeData.pinkyStart,
                    2 => MazeData.inkyStart,
                    3 => MazeData.clydeStart,
                    _ => MazeData.blinkyStart
                };
                ghost.Initialize(_maze, start, _ghostAI);
            }

            _modeTimer = 0f;
            _modePhase = 0;
            _currentGhostMode = GhostAI.GhostMode.Scatter;
            _isPowerMode = false;
            _powerTimer = 0f;

            // Ready sequence
            StartReadySequence();
        }

        private void StartReadySequence()
        {
            _isReadyPhase = true;
            _isPlaying = false;
            _readyTimer = 2.5f;

            if (_readyLabel != null)
            {
                _readyLabel.Visible = true;
                _readyLabel.Text = "READY!";
            }
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;

            if (_isReadyPhase)
            {
                _readyTimer -= dt;
                if (_readyTimer <= 0f)
                {
                    _isReadyPhase = false;
                    _isPlaying = true;
                    if (_readyLabel != null) _readyLabel.Visible = false;
                    GD.Print("[GameManager] Game started! isPlaying=true");
                }
                return;
            }

            if (!_isPlaying) return;

            // Handle input for restart
            if (Input.IsActionJustPressed("ui_accept") && _score.Lives <= 0)
            {
                StartNewGame();
                return;
            }

            UpdateGhostModes(dt);
            UpdatePowerMode(dt);
            CheckGhostCollisions();

            if (_scoreLabel != null)
                _scoreLabel.Text = Scoring.formatScore(_score);
        }

        private void UpdateGhostModes(float dt)
        {
            if (_isPowerMode) return;

            _modeTimer += dt;

            // Scatter/Chase mode timing based on level
            var phases = GetModePhases();

            if (_modePhase < phases.Length &&
                _modeTimer >= phases[_modePhase].duration)
            {
                _modeTimer = 0f;
                _modePhase++;

                var mode = phases[_modePhase < phases.Length ? _modePhase : phases.Length - 1].mode;
                SetGhostMode(mode);
            }
        }

        private (GhostAI.GhostMode mode, float duration)[] GetModePhases()
        {
            if (_level == 1)
                return new[] {
                    (GhostAI.GhostMode.Scatter, 7f),
                    (GhostAI.GhostMode.Chase, 20f),
                    (GhostAI.GhostMode.Scatter, 7f),
                    (GhostAI.GhostMode.Chase, 20f),
                    (GhostAI.GhostMode.Scatter, 5f),
                    (GhostAI.GhostMode.Chase, 20f),
                    (GhostAI.GhostMode.Scatter, 5f),
                    (GhostAI.GhostMode.Chase, float.MaxValue)
                };
            else
                return new[] {
                    (GhostAI.GhostMode.Scatter, 5f),
                    (GhostAI.GhostMode.Chase, 25f),
                    (GhostAI.GhostMode.Scatter, 3f),
                    (GhostAI.GhostMode.Chase, float.MaxValue)
                };
        }

        private void SetGhostMode(GhostAI.GhostMode mode)
        {
            _currentGhostMode = mode;
            foreach (var ghost in _ghosts)
            {
                ghost.SetMode(mode);
            }
        }

        private void UpdatePowerMode(float dt)
        {
            if (!_isPowerMode) return;

            _powerTimer -= dt;
            if (_powerTimer <= 0f)
            {
                _isPowerMode = false;
                _ghostCombo = 0;
                SetGhostMode(GhostAI.GhostMode.Chase);
            }
        }

        private void CheckGhostCollisions()
        {
            if (_pacman == null) return;
            var pacmanPos = _pacman.GridPosition;

            foreach (var ghost in _ghosts)
            {
                // Check if ghost and pacman occupy the same grid cell
                if (ghost.GridPosition.X == pacmanPos.X && ghost.GridPosition.Y == pacmanPos.Y)
                {
                    if (_isPowerMode && !ghost.IsEaten)
                    {
                        // Eat ghost
                        _ghostCombo++;
                        _pacman.EatGhost(_ghostCombo);
                        ghost.SetEaten();
                        GD.Print($"Ghost {ghost.Id} eaten! Combo: {_ghostCombo}");
                    }
                    else if (!ghost.IsEaten)
                    {
                        // Pacman dies
                        PacmanDeath();
                        return;
                    }
                }
            }
        }

        public MazeData.Position GetGhostGridPos(int ghostId)
        {
            foreach (var g in _ghosts)
            {
                if (g.Id == ghostId) return g.GridPosition;
            }
            return new MazeData.Position(0, 0);
        }

        // ── Event handlers ──

        private void OnPelletEaten(int points, bool isPowerPellet)
        {
            if (isPowerPellet)
            {
                _isPowerMode = true;
                _powerTimer = (float)Scoring.powerModeDuration(_level);
                _ghostCombo = 0;
                SetGhostMode(GhostAI.GhostMode.Frightened);
            }

            // Sync maze state from PacmanPlayer (it holds the live maze)
            if (_pacman != null)
            {
                // Update ghosts' maze reference too would be ideal, but
                // PacmanPlayer holds the live maze; we forward it to MazeRenderer
            }

            // Refresh maze renderer so eaten pellets disappear
            if (_pacman != null)
                _mazeRenderer?.RefreshPellets(_pacman.GetMaze());
            else
                _mazeRenderer?.RefreshPellets(_maze);

            // Check level complete using pacman's live maze
            if (_pacman != null && MazeData.allPelletsConsumed(_pacman.GetMaze()))
            {
                LevelComplete();
            }

            UpdateUI();
        }

        private void OnGhostCollision(Node2D ghostNode)
        {
            if (ghostNode is not Ghost ghost) return;

            if (_isPowerMode && !ghost.IsEaten)
            {
                // Eat ghost
                _ghostCombo++;
                _pacman.EatGhost(_ghostCombo);
                ghost.SetEaten();

                int points = Scoring.ghostBasePoints * _ghostCombo;
                GD.Print($"Ghost {ghost.Id} eaten! Points: {points}, Combo: {_ghostCombo}");
            }
            else if (!ghost.IsEaten)
            {
                // Pacman dies
                PacmanDeath();
            }
        }

        private void PacmanDeath()
        {
            _isPlaying = false;
            var (newScore, gameOver) = Scoring.loseLife(_score);
            _score = newScore;

            if (gameOver)
            {
                ShowGameOver();
            }
            else
            {
                // Respawn after delay
                GetTree().CreateTimer(1.5f).Timeout += () =>
                {
                    _pacman?.Reset(MazeData.pacmanStart);
                    foreach (var g in _ghosts) g.Reset();
                    StartReadySequence();
                };
            }

            UpdateUI();
        }

        private void LevelComplete()
        {
            _isPlaying = false;
            _score = Scoring.nextLevel(_score);
            _level++;

            // Brief pause then load next level
            GetTree().CreateTimer(2f).Timeout += () =>
            {
                LoadLevel();
                UpdateUI();
            };
        }

        private void ShowGameOver()
        {
            if (_gameOverLabel != null)
            {
                _gameOverLabel.Visible = true;
                _gameOverLabel.Text = $"GAME OVER\nScore: {_score.Points}\nPress ENTER to restart";
            }
        }

        private void UpdateUI()
        {
            if (_livesLabel != null)
                _livesLabel.Text = $"Lives: {_score.Lives}";
            if (_levelLabel != null)
                _levelLabel.Text = $"Level: {_level}";
            if (_scoreLabel != null)
                _scoreLabel.Text = $"Score: {_score.Points}";
        }
    }
}
