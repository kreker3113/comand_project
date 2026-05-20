namespace GameLogic

/// Immutable maze representation using functional data structures
module MazeData =

    /// Tile types in the Pacman maze
    type Tile =
        | Wall
        | Empty
        | Pellet
        | PowerPellet
        | GhostHouse
        | GhostDoor
        | Tunnel

    /// 2D position in the maze grid (CLIMutable for C# interop)
    [<Microsoft.FSharp.Core.CLIMutable>]
    type Position = { X: int; Y: int }

    /// Direction enum for movement
    type Direction =
        | Up
        | Down
        | Left
        | Right
        | Idle

    /// Get opposite direction (functional)
    let oppositeDirection dir =
        match dir with
        | Up -> Down
        | Down -> Up
        | Left -> Right
        | Right -> Left
        | Idle -> Idle

    /// Direction to position delta
    let directionDelta dir =
        match dir with
        | Up -> { X = 0; Y = -1 }
        | Down -> { X = 0; Y = 1 }
        | Left -> { X = -1; Y = 0 }
        | Right -> { X = 1; Y = 0 }
        | Idle -> { X = 0; Y = 0 }

    /// All four cardinal directions
    let allDirections = [Up; Down; Left; Right]

    /// Maze grid as immutable 2D array
    type Maze = { Grid: Tile[,]; Width: int; Height: int }

    /// Check if a position is within maze bounds
    let inBounds (maze: Maze) (pos: Position) =
        pos.X >= 0 && pos.X < maze.Width && pos.Y >= 0 && pos.Y < maze.Height

    /// Get tile at position, returns Wall if out of bounds
    let getTile (maze: Maze) (pos: Position) =
        if inBounds maze pos then maze.Grid[pos.X, pos.Y]
        else Wall

    /// Check if tile is walkable (not a wall)
    let isWalkable tile =
        match tile with
        | Wall -> false
        | _ -> true

    /// Check if position is walkable
    let isWalkablePos (maze: Maze) (pos: Position) =
        inBounds maze pos && isWalkable (getTile maze pos)

    /// Get adjacent position in given direction
    let adjacentPos (pos: Position) (dir: Direction) =
        let delta = directionDelta dir
        { X = pos.X + delta.X; Y = pos.Y + delta.Y }

    /// Get all walkable neighbor positions (BFS expansion)
    let getNeighbors (maze: Maze) (pos: Position) : Position list =
        allDirections
        |> List.map (fun dir -> adjacentPos pos dir)
        |> List.filter (isWalkablePos maze)

    /// Get available directions from a position (excluding reverse unless no choice)
    let availableDirections (maze: Maze) (pos: Position) : Direction list =
        allDirections
        |> List.filter (fun dir ->
            let next = adjacentPos pos dir
            isWalkablePos maze next)

    /// Classic Pacman maze layout (21x23, 1=wall 0=empty 2=pellet 3=power 4=ghost_house 5=door)
    let classicMaze : Maze =
        let raw = [|
            [|1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1|];
            [|1;3;2;2;2;2;2;2;2;2;1;2;2;2;2;2;2;2;2;3;1|];
            [|1;2;1;1;1;2;1;1;1;2;1;2;1;1;1;2;1;1;1;2;1|];
            [|1;2;1;1;1;2;1;1;1;2;1;2;1;1;1;2;1;1;1;2;1|];
            [|1;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;1|];
            [|1;2;1;1;1;2;1;2;1;1;1;1;1;2;1;2;1;1;1;2;1|];
            [|1;2;2;2;2;2;1;2;2;2;1;2;2;2;1;2;2;2;2;2;1|];
            [|1;1;1;1;1;2;1;1;1;0;1;0;1;1;1;2;1;1;1;1;1|];
            [|0;0;0;0;1;2;1;0;0;0;5;0;0;0;1;2;1;0;0;0;0|];
            [|1;1;1;1;1;2;1;0;1;1;4;1;1;0;1;2;1;1;1;1;1|];
            [|0;0;0;0;0;2;0;0;1;4;4;4;1;0;0;2;0;0;0;0;0|];
            [|1;1;1;1;1;2;1;0;1;1;1;1;1;0;1;2;1;1;1;1;1|];
            [|0;0;0;0;1;2;1;0;0;0;0;0;0;0;1;2;1;0;0;0;0|];
            [|1;1;1;1;1;2;1;0;1;1;1;1;1;0;1;2;1;1;1;1;1|];
            [|1;2;2;2;2;2;2;2;2;2;1;2;2;2;2;2;2;2;2;2;1|];
            [|1;2;1;1;1;2;1;1;1;2;1;2;1;1;1;2;1;1;1;2;1|];
            [|1;2;2;1;2;2;2;2;2;2;2;2;2;2;2;2;2;1;2;2;1|];
            [|1;1;2;1;2;1;2;1;1;1;1;1;1;1;2;1;2;1;2;1;1|];
            [|1;2;2;2;2;1;2;2;2;2;1;2;2;2;2;1;2;2;2;2;1|];
            [|1;2;1;1;1;1;1;1;1;2;1;2;1;1;1;1;1;1;1;2;1|];
            [|1;3;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;2;3;1|];
            [|1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1;1|];
        |]

        let intToTile = function
            | 1 -> Wall
            | 2 -> Pellet
            | 3 -> PowerPellet
            | 4 -> GhostHouse
            | 5 -> GhostDoor
            | _ -> Empty

        let width = raw[0].Length
        let height = raw.Length
        let grid = Array2D.init width height (fun x y -> intToTile raw.[y].[x])

        { Grid = grid; Width = width; Height = height }

    /// Starting positions for Pacman and ghosts (immutable)
    let pacmanStart = { X = 10; Y = 16 }
    let blinkyStart = { X = 9;  Y = 9  }
    let pinkyStart  = { X = 10; Y = 10 }
    let inkyStart   = { X = 11; Y = 9  }
    let clydeStart  = { X = 10; Y = 9  }


    /// Get total pellet count in maze (functional fold)
    let countPellets (maze: Maze) =
        let mutable count = 0
        for x in 0 .. maze.Width - 1 do
            for y in 0 .. maze.Height - 1 do
                match maze.Grid[x, y] with
                | Pellet -> count <- count + 1
                | _ -> ()
        count

    /// Maze with pellet consumed at position (returns new immutable maze)
    let consumePellet (maze: Maze) (pos: Position) : Maze =
        let newGrid = Array2D.copy maze.Grid
        match newGrid[pos.X, pos.Y] with
        | Pellet
        | PowerPellet ->
            newGrid[pos.X, pos.Y] <- Empty
            { maze with Grid = newGrid }
        | _ -> maze

    /// Check if all pellets are consumed (win condition)
    let allPelletsConsumed (maze: Maze) =
        countPellets maze = 0
