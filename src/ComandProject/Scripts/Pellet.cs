using Godot;

namespace ComandProject.Scripts
{
    /// <summary>
    /// Pellet collectible — placed when maze renders pellets.
    /// This is kept as a component for potential animated/particle pellets.
    /// Currently pellets are drawn by MazeRenderer for simplicity.
    /// </summary>
    public partial class Pellet : Area2D
    {
        [Export] public bool IsPowerPellet = false;
        [Export] public int Points = 10;

        private Sprite2D _sprite;
        private AnimationPlayer _animPlayer;
        private float _bobTimer = 0f;
        private float _bobOffset = 0f;

        public override void _Ready()
        {
            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            _animPlayer = GetNodeOrNull<AnimationPlayer>("AnimationPlayer");

            if (IsPowerPellet)
            {
                Points = 50;
                _animPlayer?.Play("power_pulse");
            }
        }

        public override void _Process(double delta)
        {
            if (_sprite == null || _animPlayer != null) return;

            // Simple bobbing animation for regular pellets
            _bobTimer += (float)delta * 4f;
            _bobOffset = Mathf.Sin(_bobTimer) * 1f;
            _sprite.Position = new Vector2(0, _bobOffset);
        }

        public void Collect()
        {
            // Animate collect, then remove
            _animPlayer?.Play("collect");
            GetTree().CreateTimer(0.2f).Timeout += QueueFree;
        }

        private void OnBodyEntered(Node2D body)
        {
            if (body is PacmanPlayer)
            {
                Collect();
            }
        }
    }
}
