namespace FreeTown.World;

/// <summary>Axis-aligned movement against tile collision + prop solid boxes. Pure logic, no MonoGame types.</summary>
public static class Collision
{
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
            x += dx;
            if (OverlapsSolid(map, x, y, width, height))
                ResolveHorizontal(map, ref x, y, width, height, dx > 0);
        }

        if (dy != 0)
        {
            y += dy;
            if (OverlapsSolid(map, x, y, width, height))
                ResolveVertical(map, x, ref y, width, height, dy > 0);
        }
    }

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
