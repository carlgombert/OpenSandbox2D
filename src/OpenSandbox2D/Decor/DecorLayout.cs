namespace OpenSandbox2D.Decor;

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
        int? ignoreIndex = null) =>
        Check(furnitureId, tileX, tileY, rotation, DecorRoom.Open(mapWidth, mapHeight, isBlocked), ignoreIndex) == PlaceCheck.Ok;

    /// <summary>
    /// Can <paramref name="furnitureId"/> go with its top-left footprint tile at (tileX, tileY)?
    /// Floor pieces need open floor and no other floor piece; rugs only clash with rugs;
    /// wall pieces need the wall strip above the floor. Solid pieces must keep reserved tiles
    /// clear and leave a path from <see cref="DecorRoom.Start"/> to <see cref="DecorRoom.Exit"/>.
    /// </summary>
    public PlaceCheck Check(string furnitureId, int tileX, int tileY, int rotation, DecorRoom room, int? ignoreIndex = null)
    {
        if (!_catalog.TryGet(furnitureId, out var def))
            return PlaceCheck.NotFloor;

        def.Footprint(rotation, out var w, out var h);
        for (var ty = tileY; ty < tileY + h; ty++)
        for (var tx = tileX; tx < tileX + w; tx++)
        {
            if (def.Placement == FurniturePlacement.Wall ? !room.IsWallSlot(tx, ty) : !room.IsFloor(tx, ty))
                return def.Placement == FurniturePlacement.Wall ? PlaceCheck.NeedsWall : PlaceCheck.NotFloor;
            if (IndexAt(tx, ty, def.Placement, ignoreIndex) >= 0)
                return PlaceCheck.Occupied;
            if (def.Solid && def.Placement == FurniturePlacement.Floor && room.IsReserved(tx, ty))
                return PlaceCheck.BlocksWay;
        }

        if (def.Solid && def.Placement == FurniturePlacement.Floor &&
            !ExitReachable(room, ignoreIndex, new Rect(tileX, tileY, w, h)))
            return PlaceCheck.BlocksWay;

        return PlaceCheck.Ok;
    }

    /// <summary>Index of the piece of <paramref name="layer"/> covering a tile, or -1.</summary>
    public int IndexAt(int tileX, int tileY, FurniturePlacement layer, int? ignoreIndex = null)
    {
        for (var i = 0; i < _placed.Count; i++)
        {
            if (i == ignoreIndex || !_catalog.TryGet(_placed[i].FurnitureId, out var def) || def.Placement != layer)
                continue;
            if (Covers(_placed[i], def, tileX, tileY))
                return i;
        }

        return -1;
    }

    /// <summary>Adds a piece without checks (the caller has run <see cref="Check"/>).</summary>
    public int Add(PlacedFurniture placed)
    {
        _placed.Add(placed);
        return _placed.Count - 1;
    }

    /// <summary>Lifts a piece out of the layout (to move or store it).</summary>
    public PlacedFurniture TakeAt(int index)
    {
        var p = _placed[index];
        _placed.RemoveAt(index);
        return p;
    }

    public void ReplaceAt(int index, PlacedFurniture placed) => _placed[index] = placed;

    private static bool Covers(PlacedFurniture p, FurnitureDef def, int tileX, int tileY)
    {
        def.Footprint(p.Rotation, out var w, out var h);
        return tileX >= p.TileX && tileX < p.TileX + w && tileY >= p.TileY && tileY < p.TileY + h;
    }

    private readonly record struct Rect(int X, int Y, int W, int H)
    {
        public bool Contains(int x, int y) => x >= X && x < X + W && y >= Y && y < Y + H;
    }

    /// <summary>Flood fill over floor not covered by solid floor pieces (plus the candidate).</summary>
    private bool ExitReachable(DecorRoom room, int? ignoreIndex, Rect candidate)
    {
        if (room.Exit is not { } exit || room.Start is not { } start)
            return true;

        bool Open(int x, int y)
        {
            if (!room.IsFloor(x, y) || candidate.Contains(x, y))
                return false;
            for (var i = 0; i < _placed.Count; i++)
            {
                if (i == ignoreIndex || !_catalog.TryGet(_placed[i].FurnitureId, out var def) ||
                    !def.Solid || def.Placement != FurniturePlacement.Floor)
                    continue;
                if (Covers(_placed[i], def, x, y))
                    return false;
            }

            return true;
        }

        if (!Open(exit.X, exit.Y) || !Open(start.X, start.Y))
            return false;

        var seen = new HashSet<(int, int)> { start };
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            if (x == exit.X && y == exit.Y)
                return true;
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (seen.Contains((nx, ny)) || !Open(nx, ny))
                    continue;
                seen.Add((nx, ny));
                queue.Enqueue((nx, ny));
            }
        }

        return false;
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
            if (!_catalog.TryGet(p.FurnitureId, out var def) || !def.Solid || def.Placement != FurniturePlacement.Floor)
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
