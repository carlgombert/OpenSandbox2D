namespace FreeTown.Decor;

/// <summary>Host-side apartment furniture layout. Pure C# — no MonoGame types.</summary>
public sealed class DecorLayout
{
    private readonly List<PlacedFurniture> _placed = new();
    private readonly FurnitureCatalog _catalog;

    public string MapId { get; }
    public IReadOnlyList<PlacedFurniture> Placed => _placed;

    public DecorLayout(string mapId, FurnitureCatalog catalog)
    {
        MapId = mapId;
        _catalog = catalog;
    }

    public void Clear() => _placed.Clear();

    public void Load(IEnumerable<PlacedFurniture> placements)
    {
        _placed.Clear();
        foreach (var p in placements)
        {
            if (!_catalog.TryGet(p.FurnitureId, out _))
                continue;
            _placed.Add(p);
        }
    }

    public void ApplyDefaults()
    {
        Load(_catalog.DefaultsFor(MapId));
    }

    public bool TryGetAt(int tileX, int tileY, out PlacedFurniture placed, out int index)
    {
        for (var i = 0; i < _placed.Count; i++)
        {
            var p = _placed[i];
            if (!_catalog.TryGet(p.FurnitureId, out var def))
                continue;
            def.Footprint(p.Rotation, out var w, out var h);
            if (tileX >= p.TileX && tileX < p.TileX + w &&
                tileY >= p.TileY && tileY < p.TileY + h)
            {
                placed = p;
                index = i;
                return true;
            }
        }

        placed = null!;
        index = -1;
        return false;
    }

    public bool CanPlace(
        string furnitureId,
        int tileX,
        int tileY,
        int rotation,
        int mapWidth,
        int mapHeight,
        Func<int, int, bool> isBlocked,
        int? ignoreIndex = null)
    {
        if (!_catalog.TryGet(furnitureId, out var def))
            return false;

        def.Footprint(rotation, out var w, out var h);
        if (tileX < 0 || tileY < 0 || tileX + w > mapWidth || tileY + h > mapHeight)
            return false;

        for (var ty = tileY; ty < tileY + h; ty++)
        {
            for (var tx = tileX; tx < tileX + w; tx++)
            {
                if (isBlocked(tx, ty))
                    return false;

                if (TryGetAt(tx, ty, out _, out var hit) && hit != ignoreIndex)
                    return false;
            }
        }

        return true;
    }

    public bool TryPlace(
        string furnitureId,
        int tileX,
        int tileY,
        int rotation,
        int mapWidth,
        int mapHeight,
        Func<int, int, bool> isBlocked)
    {
        if (!CanPlace(furnitureId, tileX, tileY, rotation, mapWidth, mapHeight, isBlocked))
            return false;

        _placed.Add(new PlacedFurniture(furnitureId, tileX, tileY, rotation));
        return true;
    }

    public bool TryRemoveAt(int tileX, int tileY)
    {
        if (!TryGetAt(tileX, tileY, out _, out var index))
            return false;
        _placed.RemoveAt(index);
        return true;
    }

    public bool TryRotateAt(
        int tileX,
        int tileY,
        int mapWidth,
        int mapHeight,
        Func<int, int, bool> isBlocked)
    {
        if (!TryGetAt(tileX, tileY, out var placed, out var index))
            return false;

        var next = FurnitureDef.NormalizeRotation(placed.Rotation + 1);
        if (!CanPlace(
                placed.FurnitureId,
                placed.TileX,
                placed.TileY,
                next,
                mapWidth,
                mapHeight,
                isBlocked,
                ignoreIndex: index))
            return false;

        _placed[index] = placed.WithRotation(next);
        return true;
    }

    public void StampSolidCollision(bool[] collision, int mapWidth, int mapHeight, bool[]? baseCollision)
    {
        if (collision.Length != mapWidth * mapHeight)
            throw new ArgumentException("Collision length mismatch.");

        if (baseCollision is not null)
            Array.Copy(baseCollision, collision, collision.Length);

        foreach (var p in _placed)
        {
            if (!_catalog.TryGet(p.FurnitureId, out var def) || !def.Solid)
                continue;

            def.Footprint(p.Rotation, out var w, out var h);
            for (var ty = p.TileY; ty < p.TileY + h; ty++)
            {
                for (var tx = p.TileX; tx < p.TileX + w; tx++)
                {
                    if (tx < 0 || ty < 0 || tx >= mapWidth || ty >= mapHeight)
                        continue;
                    collision[ty * mapWidth + tx] = true;
                }
            }
        }
    }

    /// <summary>World feet position (bottom-center of footprint) for prop drawing.</summary>
    public static void WorldFeet(
        PlacedFurniture placed,
        FurnitureDef def,
        int tileSize,
        out float x,
        out float y)
    {
        def.Footprint(placed.Rotation, out var w, out var h);
        x = (placed.TileX + w * 0.5f) * tileSize;
        y = (placed.TileY + h) * tileSize;
    }
}
