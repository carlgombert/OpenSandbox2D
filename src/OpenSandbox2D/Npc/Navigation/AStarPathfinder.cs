namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Weighted 4-directional A* over <see cref="NavGrid"/> (or plain <see cref="IWalkGrid"/>)
/// using pooled <see cref="NavScratch"/> buffers, plus safe line-of-sight waypoint smoothing.
/// </summary>
public static class AStarPathfinder
{
    private static readonly (int dx, int dy)[] Cardinals = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>
    /// Computes a weighted shortest path from (startX, startY) exclusive to (goalX, goalY) inclusive.
    /// Returns true if a path was found (or start == goal).
    /// </summary>
    public static bool FindPath(
        NavGrid grid,
        NavScratch scratch,
        int startX,
        int startY,
        int goalX,
        int goalY,
        List<(int X, int Y)> output,
        bool useTerrainCosts = true,
        int maxExpanded = 24576,
        (int X, int Y)? penalizedTile = null)
    {
        output.Clear();
        if (!grid.InBounds(startX, startY) || !grid.InBounds(goalX, goalY))
            return false;
        if (grid.IsBlocked(goalX, goalY))
            return false;
        if (startX == goalX && startY == goalY)
            return true;

        var w = grid.Width;
        var h = grid.Height;
        var gen = scratch.NextGeneration(w * h);
        var seenGen = scratch.SeenGen;
        var closedGen = scratch.ClosedGen;
        var gScore = scratch.GScore;
        var cameFrom = scratch.CameFrom;
        var open = scratch.OpenHeap;

        var startIdx = startY * w + startX;
        var goalIdx = goalY * w + goalX;
        var penIdx = penalizedTile is { } p && grid.InBounds(p.X, p.Y) ? p.Y * w + p.X : -1;

        seenGen[startIdx] = gen;
        gScore[startIdx] = 0f;
        cameFrom[startIdx] = -1;
        open.Enqueue(startIdx, Heuristic(startX, startY, goalX, goalY));

        var expanded = 0;
        var found = false;
        while (open.Count > 0)
        {
            var cur = open.Dequeue();
            if (closedGen[cur] == gen)
                continue;
            closedGen[cur] = gen;

            if (cur == goalIdx)
            {
                found = true;
                break;
            }

            if (++expanded > maxExpanded)
                break;

            var cx = cur % w;
            var cy = cur / w;
            var curG = gScore[cur];

            for (var i = 0; i < 4; i++)
            {
                var (dx, dy) = Cardinals[i];
                var nx = cx + dx;
                var ny = cy + dy;
                if (!grid.InBounds(nx, ny) || grid.IsBlocked(nx, ny))
                    continue;

                var ni = ny * w + nx;
                if (closedGen[ni] == gen)
                    continue;

                var stepCost = useTerrainCosts ? grid.MoveCost(nx, ny) : 1f;
                if (ni == penIdx)
                    stepCost += 6f;

                var tentativeG = curG + stepCost;
                if (seenGen[ni] == gen && tentativeG >= gScore[ni])
                    continue;

                seenGen[ni] = gen;
                gScore[ni] = tentativeG;
                cameFrom[ni] = cur;
                var f = tentativeG + Heuristic(nx, ny, goalX, goalY);
                open.Enqueue(ni, f);
            }
        }

        if (!found)
            return false;

        Reconstruct(cameFrom, startIdx, goalIdx, w, output);
        return true;
    }

    /// <summary>Unweighted A* over any <see cref="IWalkGrid"/> (compat & unit tests).</summary>
    public static bool FindPath(
        IWalkGrid grid,
        NavScratch scratch,
        int startX,
        int startY,
        int goalX,
        int goalY,
        List<(int X, int Y)> output,
        int maxExpanded = 8192)
    {
        if (grid is NavGrid nav)
            return FindPath(nav, scratch, startX, startY, goalX, goalY, output, useTerrainCosts: false, maxExpanded: maxExpanded);

        output.Clear();
        if (startX < 0 || startY < 0 || startX >= grid.Width || startY >= grid.Height)
            return false;
        if (goalX < 0 || goalY < 0 || goalX >= grid.Width || goalY >= grid.Height)
            return false;
        if (grid.IsBlocked(goalX, goalY))
            return false;
        if (startX == goalX && startY == goalY)
            return true;

        var w = grid.Width;
        var h = grid.Height;
        var gen = scratch.NextGeneration(w * h);
        var seenGen = scratch.SeenGen;
        var closedGen = scratch.ClosedGen;
        var gScore = scratch.GScore;
        var cameFrom = scratch.CameFrom;
        var open = scratch.OpenHeap;

        var startIdx = startY * w + startX;
        var goalIdx = goalY * w + goalX;
        seenGen[startIdx] = gen;
        gScore[startIdx] = 0f;
        cameFrom[startIdx] = -1;
        open.Enqueue(startIdx, Heuristic(startX, startY, goalX, goalY));

        var expanded = 0;
        var found = false;
        while (open.Count > 0)
        {
            var cur = open.Dequeue();
            if (closedGen[cur] == gen)
                continue;
            closedGen[cur] = gen;

            if (cur == goalIdx)
            {
                found = true;
                break;
            }

            if (++expanded > maxExpanded)
                break;

            var cx = cur % w;
            var cy = cur / w;
            var curG = gScore[cur];

            for (var i = 0; i < 4; i++)
            {
                var (dx, dy) = Cardinals[i];
                var nx = cx + dx;
                var ny = cy + dy;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h || grid.IsBlocked(nx, ny))
                    continue;

                var ni = ny * w + nx;
                if (closedGen[ni] == gen)
                    continue;

                var tentativeG = curG + 1f;
                if (seenGen[ni] == gen && tentativeG >= gScore[ni])
                    continue;

                seenGen[ni] = gen;
                gScore[ni] = tentativeG;
                cameFrom[ni] = cur;
                open.Enqueue(ni, tentativeG + Heuristic(nx, ny, goalX, goalY));
            }
        }

        if (!found)
            return false;

        Reconstruct(cameFrom, startIdx, goalIdx, w, output);
        return true;
    }

    /// <summary>
    /// String-pulls a tile path into fewer waypoints when straight body-width segments are unobstructed,
    /// keeping motion smooth across plazas/rooms without clipping corners.
    /// </summary>
    public static void SmoothTilePath(
        NavGrid grid,
        int startTileX,
        int startTileY,
        List<(int X, int Y)> path)
    {
        if (path.Count <= 2)
            return;

        var anchor = grid.TileCenter(startTileX, startTileY);
        var smoothed = new List<(int X, int Y)>(path.Count);
        var i = 0;
        while (i < path.Count)
        {
            var furthest = i;
            // Limit lookahead window to 8 tiles so terrain preferences stay respected on long curves.
            var limit = Math.Min(path.Count - 1, i + 8);
            for (var j = limit; j > i; j--)
            {
                var cand = grid.TileCenter(path[j].X, path[j].Y);
                if (grid.HasClearWalkSegment(anchor.X, anchor.Y, cand.X, cand.Y))
                {
                    furthest = j;
                    break;
                }
            }

            smoothed.Add(path[furthest]);
            anchor = grid.TileCenter(path[furthest].X, path[furthest].Y);
            i = furthest + 1;
        }

        path.Clear();
        path.AddRange(smoothed);
    }

    private static float Heuristic(int x0, int y0, int x1, int y1) =>
        Math.Abs(x1 - x0) + Math.Abs(y1 - y0);

    private static void Reconstruct(int[] cameFrom, int startIdx, int goalIdx, int width, List<(int X, int Y)> output)
    {
        for (var at = goalIdx; at != startIdx; at = cameFrom[at])
        {
            if (at < 0)
            {
                output.Clear();
                return;
            }

            output.Add((at % width, at / width));
        }

        output.Reverse();
    }
}
