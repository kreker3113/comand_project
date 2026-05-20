using System;
using System.Collections.Generic;
using System.Linq;
using ComandProject.Prolog;
using GameLogic;

namespace ComandProject.Scripts
{
    /// <summary>
    /// Bridge between Godot ghost entities and the Prolog AI engine.
    /// Converts game state to Prolog facts, queries for ghost direction decisions,
    /// and translates results back to game actions.
    /// </summary>
    public class GhostAI
    {
        private readonly PrologEngine _engine;
        private readonly Random _rng = new Random();

        // Ghost IDs
        public const int Blinky = 0;
        public const int Pinky = 1;
        public const int Inky = 2;
        public const int Clyde = 3;

        /// <summary>Current game mode</summary>
        public enum GhostMode
        {
            Chase,
            Scatter,
            Frightened,
            Eaten
        }

        public GhostAI()
        {
            _engine = new PrologEngine();

            try
            {
                string prologPath = "src/PrologRules/ghost_ai.pl";
                if (System.IO.File.Exists(prologPath))
                {
                    string prologCode = System.IO.File.ReadAllText(prologPath);
                    _engine.Consult(prologCode);
                }
            }
            catch (Exception ex)
            {
                System.Console.Error.WriteLine($"[GhostAI] Prolog parsing failed (using F# fallback): {ex.Message}");
            }

            // Always load at least the basic facts
            try { _engine.Consult("ghost_house_entrance(10, 8)."); } catch { }
        }

        /// <summary>
        /// Determine the best direction for a ghost at the given position.
        /// </summary>
        /// <param name="ghostId">0=Blinky, 1=Pinky, 2=Inky, 3=Clyde</param>
        /// <param name="ghostX">Ghost grid X position</param>
        /// <param name="ghostY">Ghost grid Y position</param>
        /// <param name="currentDir">Current movement direction as string: "up"/"down"/"left"/"right"/"none"</param>
        /// <param name="playerX">Pacman grid X</param>
        /// <param name="playerY">Pacman grid Y</param>
        /// <param name="playerDir">Pacman direction as string</param>
        /// <param name="blinkyX">Blinky grid X (for Inky's targeting)</param>
        /// <param name="blinkyY">Blinky grid Y (for Inky's targeting)</param>
        /// <param name="mode">Current ghost mode</param>
        /// <param name="mazeWidth">Maze width in tiles</param>
        /// <param name="mazeHeight">Maze height in tiles</param>
        /// <param name="availableDirections">Array of available direction strings at current position</param>
        /// <returns>The chosen direction as string, or "none" if no choice</returns>
        public string GetDirection(
            int ghostId,
            int ghostX, int ghostY,
            string currentDir,
            int playerX, int playerY,
            string playerDir,
            int blinkyX, int blinkyY,
            GhostMode mode,
            int mazeWidth, int mazeHeight,
            string[] availableDirections)
        {
            try
            {
                // Clear dynamic facts and repopulate
                _engine.ClearDynamic("player_position");
                _engine.ClearDynamic("player_direction");
                _engine.ClearDynamic("blinky_position");
                _engine.ClearDynamic("ghost_mode");
                _engine.ClearDynamic("maze_width");
                _engine.ClearDynamic("maze_height");
                _engine.ClearDynamic("available_directions");

                // Assert current game state as Prolog facts
                _engine.Assertz(MakeFact("player_position", playerX, playerY));
                _engine.Assertz(MakeFact("player_direction", playerDir));
                _engine.Assertz(MakeFact("blinky_position", blinkyX, blinkyY));
                _engine.Assertz(MakeFact("ghost_mode", ModeToAtom(mode)));
                _engine.Assertz(MakeFact("maze_width", mazeWidth));
                _engine.Assertz(MakeFact("maze_height", mazeHeight));
                _engine.Assertz(MakeCompound("available_directions",
                    MakeVar("GX"), MakeVar("GY"), MakeVar("CurDir"),
                    ListTerm.Create(availableDirections.Select(d => (Term)new Atom(d)).ToArray())));

                // Build query: ghost_direction(GhostId, GX, GY, CurDir, ResultDir)
                var query = new Compound("ghost_direction",
                    new Number(ghostId),
                    new Number(ghostX),
                    new Number(ghostY),
                    new Atom(currentDir),
                    new Variable("Dir"));

                var result = _engine.QueryFirst(query);
                if (result != null)
                {
                    var dirTerm = result.Resolve("Dir");
                    if (dirTerm is Atom a)
                        return a.Value;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[GhostAI] Prolog query error: {ex.Message}");
            }

            // Fallback: pick first available direction
            if (availableDirections.Length > 0)
            {
                // Prefer not reversing
                var nonReverse = availableDirections.Where(d => !IsReverse(d, currentDir)).ToArray();
                return nonReverse.Length > 0 ? nonReverse[0] : availableDirections[0];
            }

            return "none";
        }

        /// <summary>
        /// Simplified direction query using pure F# PathFinding (faster, no Prolog overhead).
        /// Used when Prolog rules are unavailable or for performance-critical paths.
        /// </summary>
        public MazeData.Direction GetDirectionFS(
            int ghostId,
            MazeData.Position ghostPos,
            MazeData.Direction currentDir,
            MazeData.Position playerPos,
            MazeData.Direction playerDir,
            MazeData.Position blinkyPos,
            GhostMode mode,
            MazeData.Maze maze)
        {
            MazeData.Position target;

            switch (mode)
            {
                case GhostMode.Scatter:
                    target = PathFinding.scatterTarget(ghostId, maze);
                    return PathFinding.directionToward(maze, ghostPos, target, currentDir);

                case GhostMode.Frightened:
                    // Random: 50% run away, 50% random
                    if (_rng.Next(2) == 0)
                        return PathFinding.directionAwayFrom(maze, ghostPos, playerPos, currentDir);
                    else
                        return PathFinding.randomDirection(maze, ghostPos, currentDir, _rng);

                case GhostMode.Eaten:
                    var homeEntrance = new MazeData.Position(10, 8);
                    return PathFinding.directionToward(maze, ghostPos, homeEntrance, currentDir);

                case GhostMode.Chase:
                default:
                    switch (ghostId)
                    {
                        case 0: // Blinky: directly chase
                            target = playerPos;
                            break;
                        case 1: // Pinky: 4 tiles ahead
                            target = AheadPosition(playerPos, playerDir, 4);
                            break;
                        case 2: // Inky: mirror 2 tiles ahead
                            var ahead2 = AheadPosition(playerPos, playerDir, 2);
                            target = new MazeData.Position(
                                2 * ahead2.X - blinkyPos.X,
                                2 * ahead2.Y - blinkyPos.Y);
                            break;
                        case 3: // Clyde: chase if far, scatter if close
                            int dist = System.Math.Abs(ghostPos.X - playerPos.X)
                                     + System.Math.Abs(ghostPos.Y - playerPos.Y);
                            if (dist < 8)
                                target = PathFinding.scatterTarget(ghostId, maze);
                            else
                                target = playerPos;
                            break;
                        default:
                            target = playerPos;
                            break;
                    }
                    return PathFinding.directionToward(maze, ghostPos, target, currentDir);
            }
        }

        private MazeData.Position AheadPosition(MazeData.Position pos, MazeData.Direction dir, int tiles)
        {
            var delta = MazeData.directionDelta(dir);
            return new MazeData.Position(
                pos.X + delta.X * tiles,
                pos.Y + delta.Y * tiles);
        }

        // ── Helper methods ──

        private Compound MakeFact(string functor, params object[] args)
        {
            var terms = args.Select(a =>
                a is int i ? (Term)new Number(i) :
                a is string s ? new Atom(s) :
                a is Term t ? t :
                new Atom(a.ToString() ?? "nil")
            ).ToArray();
            return new Compound(functor, terms);
        }

        private Compound MakeCompound(string functor, params Term[] args)
        {
            return new Compound(functor, args);
        }

        private Variable MakeVar(string name) => new Variable(name);

        private string ModeToAtom(GhostMode mode) => mode switch
        {
            GhostMode.Chase => "chase",
            GhostMode.Scatter => "scatter",
            GhostMode.Frightened => "frightened",
            GhostMode.Eaten => "eaten",
            _ => "chase"
        };

        private bool IsReverse(string dir, string current)
        {
            return (dir == "up" && current == "down") ||
                   (dir == "down" && current == "up") ||
                   (dir == "left" && current == "right") ||
                   (dir == "right" && current == "left");
        }
    }
}
