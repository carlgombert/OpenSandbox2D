namespace FreeTown.NpcAi;

public static class GridPathfinder
{
    private static readonly (int dx, int dy)[] Cardinals = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>4-dir BFS. Returns tile waypoints from start (exclusive) to goal (inclusive), or empty if none.</summary>
    public static List<(int X, int Y)> FindPath(IWalkGrid grid, int startX, int startY, int goalX, int goalY)
    {
        var result = new List<(int X, int Y)>();
        if (!InBounds(grid, startX, startY) || !InBounds(grid, goalX, goalY))
            return result;
        if (grid.IsBlocked(goalX, goalY))
            return result;
        if (startX == goalX && startY == goalY)
            return result;

        var width = grid.Width;
        var height = grid.Height;
        var cameFrom = new int[width * height];
        Array.Fill(cameFrom, -1);
        var visited = new bool[width * height];
        var queue = new Queue<int>();

        var start = Index(startX, startY, width);
        var goal = Index(goalX, goalY, width);
        visited[start] = true;
        queue.Enqueue(start);

        var found = false;
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (cur == goal)
            {
                found = true;
                break;
            }

            var cx = cur % width;
            var cy = cur / width;
            foreach (var (dx, dy) in Cardinals)
            {
                var nx = cx + dx;
                var ny = cy + dy;
                if (!InBounds(grid, nx, ny) || grid.IsBlocked(nx, ny))
                    continue;
                var ni = Index(nx, ny, width);
                if (visited[ni])
                    continue;
                visited[ni] = true;
                cameFrom[ni] = cur;
                queue.Enqueue(ni);
            }
        }

        if (!found)
            return result;

        var path = new List<(int X, int Y)>();
        for (var at = goal; at != start; at = cameFrom[at])
        {
            if (at < 0)
            {
                path.Clear();
                return path;
            }

            path.Add((at % width, at / width));
        }

        path.Reverse();
        return path;
    }

    /// <summary>Among walkable tiles within radius, pick the one farthest from threat (BFS flood).</summary>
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
        if (!InBounds(grid, startX, startY))
            return false;

        var bestDist2 = -1f;
        var found = false;
        for (var dy = -radius; dy <= radius; dy++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                if (Math.Abs(dx) + Math.Abs(dy) > radius)
                    continue;
                var tx = startX + dx;
                var ty = startY + dy;
                if (!InBounds(grid, tx, ty) || grid.IsBlocked(tx, ty))
                    continue;
                if (tx == startX && ty == startY)
                    continue;

                // Must be reachable
                var path = FindPath(grid, startX, startY, tx, ty);
                if (path.Count == 0)
                    continue;

                var wx = tx * tileSize + tileSize / 2f;
                var wy = ty * tileSize + tileSize / 2f;
                var ddx = wx - threatWorldX;
                var ddy = wy - threatWorldY;
                var d2 = ddx * ddx + ddy * ddy;
                if (d2 > bestDist2)
                {
                    bestDist2 = d2;
                    goalX = tx;
                    goalY = ty;
                    found = true;
                }
            }
        }

        return found;
    }

    private static bool InBounds(IWalkGrid grid, int x, int y) =>
        x >= 0 && y >= 0 && x < grid.Width && y < grid.Height;

    private static int Index(int x, int y, int width) => y * width + x;
}
