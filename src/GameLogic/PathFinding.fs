namespace GameLogic

/// Pure functional pathfinding algorithms for ghost AI
module PathFinding =

    open MazeData

    /// Manhattan distance heuristic
    let manhattanDistance (a: Position) (b: Position) =
        abs (a.X - b.X) + abs (a.Y - b.Y)

    /// Euclidean distance squared (avoids sqrt)
    let euclideanSquared (a: Position) (b: Position) =
        let dx = float (a.X - b.X)
        let dy = float (a.Y - b.Y)
        dx * dx + dy * dy

    /// BFS to find shortest path distance from start to all reachable positions
    let bfsDistances (maze: Maze) (start: Position) : Map<Position, int> =
        let rec explore (queue: (Position * int) list) (visited: Map<Position, int>) =
            match queue with
            | [] -> visited
            | (pos, dist) :: rest ->
                if Map.containsKey pos visited then
                    explore rest visited
                else
                    let visited' = Map.add pos dist visited
                    let neighbors =
                        getNeighbors maze pos
                        |> List.filter (fun n -> not (Map.containsKey n visited'))
                    let queue' = rest @ List.map (fun n -> (n, dist + 1)) neighbors
                    explore queue' visited'
        explore [(start, 0)] Map.empty

    /// A* pathfinding: find shortest path from start to goal
    let aStar (maze: Maze) (start: Position) (goal: Position) : Position list option =
        let heuristic = manhattanDistance

        let rec search
            (openSet: Set<Position>)
            (cameFrom: Map<Position, Position>)
            (gScore: Map<Position, int>)
            (fScore: Map<Position, int>) =

            if Set.isEmpty openSet then
                None
            else
                // Get node with lowest fScore
                let current =
                    openSet
                    |> Set.toList
                    |> List.minBy (fun pos ->
                        match Map.tryFind pos fScore with
                        | Some s -> s
                        | None -> System.Int32.MaxValue)

                if current = goal then
                    // Reconstruct path
                    let rec reconstruct (pos: Position) (path: Position list) =
                        match Map.tryFind pos cameFrom with
                        | Some prev -> reconstruct prev (prev :: path)
                        | None -> path
                    Some (reconstruct current [current])
                else
                    let openSet' = Set.remove current openSet
                    let currentG = Map.find current gScore

                    let (openSet'', cameFrom', gScore', fScore') =
                        getNeighbors maze current
                        |> List.fold (fun (os, cf, gs, fs) neighbor ->
                            let tentativeG = currentG + 1
                            let neighborG = Map.tryFind neighbor gs |> Option.defaultValue System.Int32.MaxValue
                            if tentativeG < neighborG then
                                let gs' = Map.add neighbor tentativeG gs
                                let fs' = Map.add neighbor (tentativeG + heuristic neighbor goal) fs
                                let cf' = Map.add neighbor current cf
                                (Set.add neighbor os, cf', gs', fs')
                            else (os, cf, gs, fs)
                        ) (openSet', cameFrom, gScore, fScore)

                    search openSet'' cameFrom' gScore' fScore'

        let initialG = Map.add start 0 Map.empty
        let initialF = Map.add start (heuristic start goal) Map.empty
        search (Set.singleton start) Map.empty initialG initialF

    /// Get the best direction to move toward a target (greedy BFS)
    let directionToward (maze: Maze) (fromPos: Position) (toPos: Position) (currentDir: Direction) : Direction =
        let distances = bfsDistances maze toPos
        let available = availableDirections maze fromPos

        let isReverse dir = dir = oppositeDirection currentDir

        // Filter: prefer non-reverse directions unless it's the only option
        let candidates =
            let nonReverse = available |> List.filter (fun d -> not (isReverse d))
            if List.isEmpty nonReverse then available else nonReverse

        // Choose direction with minimum distance to target
        candidates
        |> List.minBy (fun dir ->
            let next = adjacentPos fromPos dir
            match Map.tryFind next distances with
            | Some d -> d
            | None -> System.Int32.MaxValue)

    /// Get the best direction to move AWAY from a target (frightened mode)
    let directionAwayFrom (maze: Maze) (fromPos: Position) (awayPos: Position) (currentDir: Direction) : Direction =
        let distances = bfsDistances maze awayPos
        let available = availableDirections maze fromPos

        let isReverse dir = dir = oppositeDirection currentDir

        let candidates =
            let nonReverse = available |> List.filter (fun d -> not (isReverse d))
            if List.isEmpty nonReverse then available else nonReverse

        // Choose direction with maximum distance from target (run away)
        candidates
        |> List.maxBy (fun dir ->
            let next = adjacentPos fromPos dir
            match Map.tryFind next distances with
            | Some d -> d
            | None -> -1)

    /// Get a random available direction (for scatter mode)
    let randomDirection (maze: Maze) (pos: Position) (currentDir: Direction) (rng: System.Random) : Direction =
        let available = availableDirections maze pos
        let isReverse dir = dir = oppositeDirection currentDir
        let candidates =
            let nonReverse = available |> List.filter (fun d -> not (isReverse d))
            if List.isEmpty nonReverse then available else nonReverse
        candidates.[rng.Next(List.length candidates)]

    /// Get ghost scatter target (corners of the maze)
    let scatterTarget (ghostId: int) (maze: Maze) : Position =
        match ghostId with
        | 0 -> { X = maze.Width - 2; Y = 1 }           // Blinky: top-right
        | 1 -> { X = 1; Y = 1 }                        // Pinky: top-left
        | 2 -> { X = maze.Width - 2; Y = maze.Height - 2 } // Inky: bottom-right
        | _ -> { X = 1; Y = maze.Height - 2 }          // Clyde: bottom-left
