namespace OpenSandbox2D.World;

/// <summary>Axis-aligned movement against tile collision + prop solid boxes. Pure logic, no MonoGame types.</summary>
public static class Collision
{
    /// <summary>
    /// If the requested spawn tile is blocked (e.g. a door facade), nudge to the nearest
    /// walkable neighbor — prefer south, the usual exterior door apron.
    /// </summary>
    public static (int X, int Y) ResolveWalkableSpawn(TileMap map, int tileX, int tileY)
    {
        if (IsWalkableSpawn(map, tileX, tileY))
            return (tileX, tileY);

        ReadOnlySpan<(int dx, int dy)> offsets =
        [
            (0, 1), (0, 2), (0, -1), (-1, 0), (1, 0),
            (-1, 1), (1, 1), (-1, -1), (1, -1)
        ];
        foreach (var (dx, dy) in offsets)
        {
            var x = tileX + dx;
            var y = tileY + dy;
            if (IsWalkableSpawn(map, x, y))
                return (x, y);
        }

        return (tileX, tileY);
    }

    private static bool IsWalkableSpawn(TileMap map, int tx, int ty) =>
        map.InBounds(tx, ty) && !map.IsBlocked(tx, ty);

    /// <summary>
    /// A body that overlaps something solid (a cutscene left it a pixel into a wall, or it got pushed off the map)
    /// gets launched by <see cref="Move"/>'s resolve, which assumes it started clear. This finds the nearest
    /// position, centred in a tile and inside the map, where the body is clear. A body already clear stays put.
    /// Returns null if nothing within <paramref name="maxRadius"/> tiles is clear.
    /// </summary>
    public static (float X, float Y)? FindFreeSpot(TileMap map, float x, float y, float width, float height, int maxRadius = 16)
    {
        if (IsClearInside(map, x, y, width, height))
            return (x, y);

        var ts = map.TileSize;
        var cx = (int)MathF.Floor((x + width / 2f) / ts);
        var cy = (int)MathF.Floor((y + height / 2f) / ts);
        (float X, float Y)? best = null;
        var bestDist = float.MaxValue;
        for (var r = 0; r <= maxRadius; r++)
        {
            for (var ty = cy - r; ty <= cy + r; ty++)
            {
                for (var tx = cx - r; tx <= cx + r; tx++)
                {
                    if (Math.Max(Math.Abs(tx - cx), Math.Abs(ty - cy)) != r || !map.InBounds(tx, ty))
                        continue;
                    var px = tx * ts + (ts - width) / 2f;
                    var py = ty * ts + (ts - height) / 2f;
                    if (!IsClearInside(map, px, py, width, height))
                        continue;
                    var d = (px - x) * (px - x) + (py - y) * (py - y);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = (px, py);
                    }
                }
            }

            if (best is not null)
                return best;
        }

        return null;
    }

    private static bool IsClearInside(TileMap map, float x, float y, float width, float height) =>
        x >= 0 && y >= 0 && x + width <= map.PixelWidth && y + height <= map.PixelHeight &&
        !OverlapsSolid(map, x, y, width, height);

    public static void Move(
        TileMap map,
        ref float x,
        ref float y,
        float width,
        float height,
        float dx,
        float dy)
    {
        if (dx != 0)
        {
            var prevX = x;
            x += dx;
            ClampHorizontalAgainstBoxes(map, ref x, prevX, y, width, height, dx > 0);
            if (OverlapsSolid(map, x, y, width, height))
                ResolveHorizontal(map, ref x, y, width, height, dx > 0);
        }

        if (dy != 0)
        {
            var prevY = y;
            y += dy;
            ClampVerticalAgainstBoxes(map, x, ref y, prevY, width, height, dy > 0);
            if (OverlapsSolid(map, x, y, width, height))
                ResolveVertical(map, x, ref y, width, height, dy > 0);
        }
    }

    private static void ClampHorizontalAgainstBoxes(
        TileMap map,
        ref float x,
        float prevX,
        float y,
        float width,
        float height,
        bool movingRight)
    {
        foreach (var box in map.SolidBoxes)
        {
            if (!RangesOverlap(y, height, box.Y, box.H))
                continue;
            if (movingRight)
            {
                if (prevX + width <= box.X && x + width > box.X)
                    x = Math.Min(x, box.X - width);
            }
            else if (prevX >= box.Right && x < box.Right)
            {
                x = Math.Max(x, box.Right);
            }
        }
    }

    private static void ClampVerticalAgainstBoxes(
        TileMap map,
        float x,
        ref float y,
        float prevY,
        float width,
        float height,
        bool movingDown)
    {
        foreach (var box in map.SolidBoxes)
        {
            if (!RangesOverlap(x, width, box.X, box.W))
                continue;
            if (movingDown)
            {
                if (prevY + height <= box.Y && y + height > box.Y)
                    y = Math.Min(y, box.Y - height);
            }
            else if (prevY >= box.Bottom && y < box.Bottom)
            {
                y = Math.Max(y, box.Bottom);
            }
        }
    }

    private static bool RangesOverlap(float a, float aSize, float b, float bSize) =>
        a < b + bSize && a + aSize > b;

    public static bool OverlapsSolid(TileMap map, float x, float y, float width, float height)
    {
        foreach (var (tx, ty) in CoveredTiles(map, x, y, width, height))
        {
            if (map.IsBlocked(tx, ty))
                return true;
        }

        foreach (var box in map.SolidBoxes)
        {
            if (box.Intersects(x, y, width, height))
                return true;
        }

        return false;
    }

    private static void ResolveHorizontal(
        TileMap map,
        ref float x,
        float y,
        float width,
        float height,
        bool movingRight)
    {
        var resolved = x;
        var found = false;

        foreach (var (tx, ty) in CoveredTiles(map, x, y, width, height))
        {
            if (!map.IsBlocked(tx, ty))
                continue;
            found = true;
            if (movingRight)
                resolved = Math.Min(resolved, tx * map.TileSize - width);
            else
                resolved = Math.Max(resolved, (tx + 1) * map.TileSize);
        }

        foreach (var box in map.SolidBoxes)
        {
            if (!box.Intersects(x, y, width, height))
                continue;
            found = true;
            if (movingRight)
                resolved = Math.Min(resolved, box.X - width);
            else
                resolved = Math.Max(resolved, box.Right);
        }

        if (found)
            x = resolved;
    }

    private static void ResolveVertical(
        TileMap map,
        float x,
        ref float y,
        float width,
        float height,
        bool movingDown)
    {
        var resolved = y;
        var found = false;

        foreach (var (tx, ty) in CoveredTiles(map, x, y, width, height))
        {
            if (!map.IsBlocked(tx, ty))
                continue;
            found = true;
            if (movingDown)
                resolved = Math.Min(resolved, ty * map.TileSize - height);
            else
                resolved = Math.Max(resolved, (ty + 1) * map.TileSize);
        }

        foreach (var box in map.SolidBoxes)
        {
            if (!box.Intersects(x, y, width, height))
                continue;
            found = true;
            if (movingDown)
                resolved = Math.Min(resolved, box.Y - height);
            else
                resolved = Math.Max(resolved, box.Bottom);
        }

        if (found)
            y = resolved;
    }

    private static IEnumerable<(int tx, int ty)> CoveredTiles(
        TileMap map,
        float x,
        float y,
        float width,
        float height)
    {
        var left = (int)MathF.Floor(x / map.TileSize);
        var right = (int)MathF.Floor((x + width - 0.001f) / map.TileSize);
        var top = (int)MathF.Floor(y / map.TileSize);
        var bottom = (int)MathF.Floor((y + height - 0.001f) / map.TileSize);

        for (var ty = top; ty <= bottom; ty++)
        {
            for (var tx = left; tx <= right; tx++)
                yield return (tx, ty);
        }
    }
}
