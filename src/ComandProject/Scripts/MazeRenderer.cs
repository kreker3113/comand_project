using Godot;
using GameLogic;

namespace ComandProject.Scripts
{
    public partial class MazeRenderer : Node2D
    {
        private float _tileSize = 32f;
        private MazeData.Maze _maze = null;
        private bool _initialized = false;

        private static readonly Color WallColor       = new Color(0.1f, 0.15f, 0.8f);
        private static readonly Color PelletColor     = new Color(1f, 0.85f, 0.55f);
        private static readonly Color PowerPelletColor= new Color(1f, 0.8f, 0.1f);
        private static readonly Color EmptyColor      = new Color(0.02f, 0.02f, 0.05f);
        private static readonly Color DoorColor       = new Color(1f, 0.6f, 0.7f);

        public MazeData.Maze CurrentMaze => _maze;

        public override void _Ready()
        {
            // Don't call QueueRedraw here — _maze is still null
        }

        public void Initialize(MazeData.Maze maze, float tileSize)
        {
            _maze = maze;
            _tileSize = tileSize;
            _initialized = (_maze != null && _maze.Grid != null);
            GD.Print($"[MazeRenderer] Initialize called, initialized={_initialized}, W={maze?.Width} H={maze?.Height}");
            QueueRedraw();
        }

        public override void _Process(double delta)
        {
            if (_initialized)
                QueueRedraw();
        }

        public void RefreshPellets(MazeData.Maze updatedMaze)
        {
            if (updatedMaze != null && updatedMaze.Grid != null)
            {
                _maze = updatedMaze;
                _initialized = true;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            if (!_initialized || _maze == null || _maze.Grid == null)
                return;

            float ts = _tileSize;

            for (int x = 0; x < _maze.Width; x++)
            {
                for (int y = 0; y < _maze.Height; y++)
                {
                    var tile = _maze.Grid[x, y];
                    var rect = new Rect2(x * ts, y * ts, ts, ts);

                    if (tile == MazeData.Tile.Wall)
                    {
                        DrawRect(rect, WallColor);
                        if (!IsWall(x, y - 1))
                            DrawLine(new Vector2(x * ts, y * ts), new Vector2((x+1)*ts, y*ts), new Color(0.2f,0.25f,1f), 2f);
                        if (!IsWall(x, y + 1))
                            DrawLine(new Vector2(x * ts, (y+1)*ts), new Vector2((x+1)*ts, (y+1)*ts), new Color(0.2f,0.25f,1f), 2f);
                        if (!IsWall(x - 1, y))
                            DrawLine(new Vector2(x * ts, y * ts), new Vector2(x*ts, (y+1)*ts), new Color(0.2f,0.25f,1f), 2f);
                        if (!IsWall(x + 1, y))
                            DrawLine(new Vector2((x+1)*ts, y*ts), new Vector2((x+1)*ts, (y+1)*ts), new Color(0.2f,0.25f,1f), 2f);
                    }
                    else if (tile == MazeData.Tile.GhostDoor)
                        DrawRect(rect, DoorColor);
                    else if (tile == MazeData.Tile.GhostHouse)
                        DrawRect(rect, new Color(0.03f, 0.03f, 0.07f));
                    else if (tile == MazeData.Tile.Pellet)
                    {
                        DrawRect(rect, EmptyColor);
                        DrawCircle(new Vector2(x*ts + ts/2, y*ts + ts/2), ts * 0.1f, PelletColor);
                    }
                    else if (tile == MazeData.Tile.PowerPellet)
                    {
                        DrawRect(rect, EmptyColor);
                        DrawCircle(new Vector2(x*ts + ts/2, y*ts + ts/2), ts * 0.2f, PowerPelletColor);
                    }
                    else
                        DrawRect(rect, EmptyColor);
                }
            }
        }

        private bool IsWall(int x, int y)
        {
            if (_maze == null || x < 0 || x >= _maze.Width || y < 0 || y >= _maze.Height) return false;
            return _maze.Grid[x, y] == MazeData.Tile.Wall;
        }
    }
}
