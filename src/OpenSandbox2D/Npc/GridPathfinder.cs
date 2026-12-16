namespace OpenSandbox2D.NpcAi;

public static class GridPathfinder
{
    [ThreadStatic]
    private static NavScratch? _scratch;

    private static NavScratch Scratch => _scratch ??= new NavScratch();

    /// <summary>4-dir A* path. Returns tile waypoints from start (exclusive) to goal (inclusive), or empty if none.</summary>
    public static List<(int X, int Y)> FindPath(IWalkGrid grid, int startX, int startY, int goalX, int goalY)
    {
        var result = new List<(int X, int Y)>();
        AStarPathfinder.FindPath(grid, Scratch, startX, startY, goalX, goalY, result);
        return result;
    }

    /// <summary>
    /// Among reachable walkable tiles within <paramref name="radius"/> steps, pick the one farthest from threat
    /// using a single bounded <see cref="TacticalField.Flood"/> pass (replaces O(R^2 * W * H) repeated BFS).
    /// </summary>
    public static bool TryFleeGoal(
        IWalkGrid grid,
        int startX,
        int startY,
        float threatWorldX,
        float threatWorldY,
        int tileSize,
        int radius,
        out int goalX,
        out int goalY)
    {
        goalX = startX;
        goalY = startY;
        var reachable = new List<ReachableTile>(radius * radius * 2);
        TacticalField.Flood(grid, Scratch, startX, startY, radius, reachable);
        if (reachable.Count <= 1)
            return false;

        var bestDist2 = -1f;
        var found = false;
        for (var i = 1; i < reachable.Count; i++)
        {
            var t = reachable[i];
            var wx = t.X * tileSize + tileSize * 0.5f;
            var wy = t.Y * tileSize + tileSize * 0.5f;
            var ddx = wx - threatWorldX;
            var ddy = wy - threatWorldY;
            var d2 = ddx * ddx + ddy * ddy;
            if (d2 > bestDist2)
            {
                bestDist2 = d2;
                goalX = t.X;
                goalY = t.Y;
                found = true;
            }
        }

        return found;
    }
}
