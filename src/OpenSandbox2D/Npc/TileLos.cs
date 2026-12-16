namespace OpenSandbox2D.NpcAi;

public static class TileLos
{
    /// <summary>Unified raycast against bullet-blocking tiles and prop hitboxes.</summary>
    public static bool HasClearLos(NavGrid grid, float x0, float y0, float x1, float y1) =>
        grid.HasClearSight(x0, y0, x1, y1);

    /// <summary>Bresenham line of sight on the walk grid. Blocks if any intermediate tile is blocked.</summary>
    public static bool HasClearLos(IWalkGrid grid, int x0, int y0, int x1, int y1)
    {
        var dx = Math.Abs(x1 - x0);
        var dy = Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var err = dx - dy;

        var x = x0;
        var y = y0;
        while (true)
        {
            if (!(x == x0 && y == y0) && !(x == x1 && y == y1))
            {
                if (!InBounds(grid, x, y) || grid.IsBlocked(x, y))
                    return false;
            }

            if (x == x1 && y == y1)
                return true;

            var e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                x += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y += sy;
            }
        }
    }

    private static bool InBounds(IWalkGrid grid, int x, int y) =>
        x >= 0 && y >= 0 && x < grid.Width && y < grid.Height;
}
