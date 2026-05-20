namespace GameLogic

/// Pure functional scoring and game state management
module Scoring =

    /// Player score (immutable record)
    type Score = { Points: int; Lives: int; Level: int; Combo: int }

    /// Game state enum (discriminated union)
    type GameState =
        | Playing
        | PowerMode of float  // remaining time in seconds
        | GhostEaten of int   // combo multiplier
        | PacmanDied
        | LevelComplete
        | GameOver

    /// Score constants (immutable)
    let pelletPoints = 10
    let powerPelletPoints = 50
    let ghostBasePoints = 200
    let fruitBonusPoints = 100
    let extraLifeThreshold = 10000

    /// Create initial score
    let initialScore = { Points = 0; Lives = 3; Level = 1; Combo = 0 }

    /// Add points for eating a pellet (immutable — returns new Score)
    let eatPellet (score: Score) : Score =
        { score with
            Points = score.Points + pelletPoints
            Combo = 0 }

    /// Add points for eating a power pellet
    let eatPowerPellet (score: Score) : Score =
        { score with
            Points = score.Points + powerPelletPoints
            Combo = 0 }

    /// Add points for eating a ghost (power mode), combo increases
    let eatGhost (score: Score) : Score =
        let combo = score.Combo + 1
        { score with
            Points = score.Points + (ghostBasePoints * combo)
            Combo = combo }

    /// Lose a life (returns pair of new score and whether game is over)
    let loseLife (score: Score) : Score * bool =
        let newLives = score.Lives - 1
        let gameOver = newLives <= 0
        { score with Lives = newLives; Combo = 0 }, gameOver

    /// Gain extra life at threshold
    let checkExtraLife (score: Score) (oldPoints: int) : Score =
        let oldMilestone = oldPoints / extraLifeThreshold
        let newMilestone = score.Points / extraLifeThreshold
        if newMilestone > oldMilestone then
            { score with Lives = score.Lives + 1 }
        else score

    /// Advance to next level
    let nextLevel (score: Score) : Score =
        { score with
            Level = score.Level + 1
            Combo = 0 }

    /// Add fruit bonus
    let eatFruit (score: Score) : Score =
        { score with
            Points = score.Points + fruitBonusPoints * score.Level }

    /// Ghost speed multiplier based on level (functional mapping)
    let ghostSpeedMultiplier (level: int) : float =
        match level with
        | 1 -> 0.75
        | 2 -> 0.85
        | 3 -> 0.95
        | 4 -> 1.0
        | _ when level < 10 -> 1.0
        | _ when level < 15 -> 1.05
        | _ -> 1.1

    /// Pacman speed multiplier based on level
    let pacmanSpeedMultiplier (level: int) : float =
        match level with
        | 1 -> 0.8
        | 2 -> 0.9
        | 3 -> 0.95
        | 4 -> 1.0
        | _ -> 1.0

    /// Power mode duration in seconds (decreases with level)
    let powerModeDuration (level: int) : float =
        match level with
        | 1 -> 8.0
        | _ when level < 5 -> 6.0
        | _ when level < 10 -> 4.0
        | _ when level < 20 -> 2.0
        | _ -> 1.0

    /// Score formatting for display
    let formatScore (score: Score) : string =
        sprintf "Score: %d  Lives: %d  Level: %d" score.Points score.Lives score.Level

    /// Get high score from file (placeholder — pure function returning default)
    let getHighScore () : int = 0

    /// Save high score if beaten (placeholder — returns new high score)
    let saveHighScore (current: int) (highScore: int) : int =
        max current highScore

    // ── C# interop helpers ──

    /// Create score with custom lives (for C# interop, since F# 'with' is not available)
    let withLives (score: Score) (lives: int) : Score =
        { score with Lives = lives }

    /// Create score with custom points
    let withPoints (score: Score) (points: int) : Score =
        { score with Points = points }
