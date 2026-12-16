using OpenSandbox2D.World;

namespace OpenSandbox2D.Combat;

/// <summary>Swept segment tests so fast bullets never tunnel. Pure.</summary>
public static class BulletSweep
{
    /// <summary>Slab test. Returns entry t in [0,1] along (x0,y0)→(x1,y1), and the face normal.</summary>
    public static bool SegmentAabb(
        float x0,
        float y0,
        float x1,
        float y1,
        float bx,
        float by,
        float bw,
        float bh,
        out float t,
        out int nx,
        out int ny)
    {
        t = 0f;
        nx = ny = 0;
        var dx = x1 - x0;
        var dy = y1 - y0;
        if (!Axis(x0, dx, bx, bx + bw, out var xEnter, out var xExit) ||
            !Axis(y0, dy, by, by + bh, out var yEnter, out var yExit))
            return false;

        var enter = MathF.Max(xEnter, yEnter);
        var exit = MathF.Min(xExit, yExit);
        if (enter > exit || exit < 0f || enter > 1f)
            return false;

        t = MathF.Max(0f, enter);
        if (enter < 0f)
        {
            // Started inside: push back along the dominant axis.
            if (MathF.Abs(dx) >= MathF.Abs(dy))
                nx = dx > 0 ? -1 : 1;
            else
                ny = dy > 0 ? -1 : 1;
        }
        else if (xEnter >= yEnter)
            nx = dx > 0 ? -1 : 1;
        else
            ny = dy > 0 ? -1 : 1;

        return true;
    }

    private static bool Axis(float origin, float delta, float lo, float hi, out float enter, out float exit)
    {
        if (MathF.Abs(delta) < 1e-6f)
        {
            enter = float.NegativeInfinity;
            exit = float.PositiveInfinity;
            return origin >= lo && origin <= hi;
        }

        var t0 = (lo - origin) / delta;
        var t1 = (hi - origin) / delta;
        enter = MathF.Min(t0, t1);
        exit = MathF.Max(t0, t1);
        return true;
    }

    /// <summary>
    /// Walks tiles along the segment (Amanatides–Woo). Returns the first tile that blocks bullets,
    /// the entry t and the face normal.
    /// </summary>
    public static bool SegmentTiles(
        TileMap map,
        Func<int, int, bool> blocks,
        float x0,
        float y0,
        float x1,
        float y1,
        out float t,
        out int nx,
        out int ny,
        out int tileX,
        out int tileY)
    {
        var ts = (float)map.TileSize;
        var dx = x1 - x0;
        var dy = y1 - y0;
        var tx = (int)MathF.Floor(x0 / ts);
        var ty = (int)MathF.Floor(y0 / ts);
        t = 0f;
        nx = ny = 0;
        tileX = tx;
        tileY = ty;

        if (blocks(tx, ty))
        {
            if (MathF.Abs(dx) >= MathF.Abs(dy))
                nx = dx > 0 ? -1 : 1;
            else
                ny = dy > 0 ? -1 : 1;
            return true;
        }

        var stepX = dx > 0 ? 1 : dx < 0 ? -1 : 0;
        var stepY = dy > 0 ? 1 : dy < 0 ? -1 : 0;
        var tDeltaX = stepX != 0 ? MathF.Abs(ts / dx) : float.MaxValue;
        var tDeltaY = stepY != 0 ? MathF.Abs(ts / dy) : float.MaxValue;
        var tMaxX = stepX > 0 ? ((tx + 1) * ts - x0) / dx
            : stepX < 0 ? (tx * ts - x0) / dx
            : float.MaxValue;
        var tMaxY = stepY > 0 ? ((ty + 1) * ts - y0) / dy
            : stepY < 0 ? (ty * ts - y0) / dy
            : float.MaxValue;

        // Bounded: a segment crosses at most |tiles in x| + |tiles in y| boundaries.
        var guard = (int)(MathF.Abs(dx) / ts + MathF.Abs(dy) / ts) + 4;
        while (guard-- > 0)
        {
            float tNext;
            if (tMaxX < tMaxY)
            {
                tNext = tMaxX;
                if (tNext > 1f)
                    return false;
                tx += stepX;
                tMaxX += tDeltaX;
                nx = -stepX;
                ny = 0;
            }
            else
            {
                tNext = tMaxY;
                if (tNext > 1f)
                    return false;
                ty += stepY;
                tMaxY += tDeltaY;
                nx = 0;
                ny = -stepY;
            }

            if (blocks(tx, ty))
            {
                t = MathF.Max(0f, tNext);
                tileX = tx;
                tileY = ty;
                return true;
            }
        }

        return false;
    }
}
