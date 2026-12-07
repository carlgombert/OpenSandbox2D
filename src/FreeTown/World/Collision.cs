namespace FreeTown.World;

/// <summary>Axis-aligned movement against tile collision. Pure logic, no MonoGame types.</summary>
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
        var solidTx = movingRight ? int.MaxValue : int.MinValue;
        foreach (var (tx, ty) in CoveredTiles(map, x, y, width, height))
        {
            if (!map.IsBlocked(tx, ty))
                continue;
            solidTx = movingRight ? Math.Min(solidTx, tx) : Math.Max(solidTx, tx);
        }

        if (movingRight)
            x = solidTx * map.TileSize - width;
        else
            x = (solidTx + 1) * map.TileSize;
    }

    private static void ResolveVertical(
        TileMap map,
        float x,
        ref float y,
        float width,
        float height,
        bool movingDown)
    {
        var solidTy = movingDown ? int.MaxValue : int.MinValue;
        foreach (var (tx, ty) in CoveredTiles(map, x, y, width, height))
        {
            if (!map.IsBlocked(tx, ty))
                continue;
            solidTy = movingDown ? Math.Min(solidTy, ty) : Math.Max(solidTy, ty);
        }

        if (movingDown)
            y = solidTy * map.TileSize - height;
        else
            y = (solidTy + 1) * map.TileSize;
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
