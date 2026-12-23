using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.World;

public sealed class TileMap : Entities.TileMapLike
{
    private readonly Dictionary<(int x, int y), Door> _doorsByTile;

    public string Id { get; }
    public int Width { get; }
    public int Height { get; }
    public int TileSize { get; }
    public int[] Tiles { get; }
    public bool[] Collision { get; }
    public int SpawnX { get; }
    public int SpawnY { get; }
    public IReadOnlyList<Door> Doors { get; }
    /// <summary>Walk-through exits (bridges, paths off the map edge).</summary>
    public IReadOnlyList<MapWarp> Warps { get; }
    /// <summary>Sky and mountains behind the north edge; null for most maps.</summary>
    public MapBackdrop? Backdrop { get; }
    public IReadOnlyList<MapProp> Objects { get; private set; }
    /// <summary>Pixel AABB solids for map props (not tile-stamped).</summary>
    public IReadOnlyList<WorldSolidBox> SolidBoxes { get; private set; }
    /// <summary>The props as authored, before any story swap (<see cref="ReplaceObjects"/>).</summary>
    public IReadOnlyList<MapProp> BaseObjects { get; }
    public IReadOnlyList<WorldSolidBox> BaseSolidBoxes { get; }
    public IReadOnlyList<FacadeDecor> FacadeDecor { get; }
    public MapLightingSettings Lighting { get; }
    public IReadOnlyList<LightDef> Lights { get; }
    private readonly Dictionary<(int x, int y), List<FacadeDecor>> _facadeByTile;

    /// <summary>
    /// Story prop swaps (an opened vault door, a gate pulled shut): replace the live props and their solids.
    /// Nav grids and baked shadows that read them must be refreshed by the caller.
    /// </summary>
    public void ReplaceObjects(IReadOnlyList<MapProp> objects, IReadOnlyList<WorldSolidBox> solidBoxes)
    {
        Objects = objects;
        _propBoxes = solidBoxes;
        SolidBoxes = CombineSolids();
    }

    private IReadOnlyList<WorldSolidBox> _propBoxes = Array.Empty<WorldSolidBox>();
    private IReadOnlyList<WorldSolidBox> _dynamicBoxes = Array.Empty<WorldSolidBox>();

    /// <summary>
    /// Solids that move at runtime (the rolling stacks), kept apart from the props' own boxes so a story prop swap
    /// does not drop them. <see cref="SolidBoxes"/> is both lists together.
    /// </summary>
    public void SetDynamicSolids(IReadOnlyList<WorldSolidBox> boxes)
    {
        _dynamicBoxes = boxes;
        SolidBoxes = CombineSolids();
    }

    private IReadOnlyList<WorldSolidBox> CombineSolids()
    {
        if (_dynamicBoxes.Count == 0)
            return _propBoxes;
        var all = new List<WorldSolidBox>(_propBoxes.Count + _dynamicBoxes.Count);
        all.AddRange(_propBoxes);
        all.AddRange(_dynamicBoxes);
        return all;
    }

    public int PixelWidth => Width * TileSize;
    public int PixelHeight => Height * TileSize;

    public TileMap(
        string id,
        int width,
        int height,
        int tileSize,
        int[] tiles,
        bool[] collision,
        int spawnX,
        int spawnY,
        IReadOnlyList<Door>? doors = null,
        IReadOnlyList<MapProp>? objects = null,
        MapLightingSettings? lighting = null,
        IReadOnlyList<LightDef>? lights = null,
        IReadOnlyList<FacadeDecor>? facadeDecor = null,
        IReadOnlyList<WorldSolidBox>? solidBoxes = null,
        IReadOnlyList<MapWarp>? warps = null,
        MapBackdrop? backdrop = null)
    {
        if (tiles.Length != width * height)
            throw new ArgumentException("tiles length must equal width * height.");
        if (collision.Length != width * height)
            throw new ArgumentException("collision length must equal width * height.");

        Id = id;
        Width = width;
        Height = height;
        TileSize = tileSize;
        Tiles = tiles;
        Collision = collision;
        SpawnX = spawnX;
        SpawnY = spawnY;
        Doors = doors ?? Array.Empty<Door>();
        Warps = warps ?? Array.Empty<MapWarp>();
        Backdrop = backdrop;
        Objects = objects ?? Array.Empty<MapProp>();
        SolidBoxes = solidBoxes ?? Array.Empty<WorldSolidBox>();
        _propBoxes = SolidBoxes;
        BaseObjects = Objects;
        BaseSolidBoxes = SolidBoxes;
        FacadeDecor = facadeDecor ?? Array.Empty<FacadeDecor>();
        Lighting = lighting ?? MapLightingSettings.DefaultForMapId(id);
        Lights = lights ?? Array.Empty<LightDef>();
        _doorsByTile = new Dictionary<(int x, int y), Door>(Doors.Count);
        foreach (var door in Doors)
            _doorsByTile[(door.X, door.Y)] = door;
        _facadeByTile = new Dictionary<(int x, int y), List<FacadeDecor>>();
        foreach (var decor in FacadeDecor)
        {
            var key = (decor.X, decor.Y);
            if (!_facadeByTile.TryGetValue(key, out var list))
            {
                list = new List<FacadeDecor>();
                _facadeByTile[key] = list;
            }

            list.Add(decor);
        }
    }

    public bool TryGetFacadeDecor(int tx, int ty, out IReadOnlyList<FacadeDecor> decor)
    {
        if (_facadeByTile.TryGetValue((tx, ty), out var list))
        {
            decor = list;
            return true;
        }

        decor = Array.Empty<FacadeDecor>();
        return false;
    }

    public bool InBounds(int tx, int ty) =>
        tx >= 0 && ty >= 0 && tx < Width && ty < Height;

    public int TileAt(int tx, int ty) =>
        InBounds(tx, ty) ? Tiles[ty * Width + tx] : 0;

    public bool IsBlocked(int tx, int ty)
    {
        if (!InBounds(tx, ty))
            return true;
        return Collision[ty * Width + tx];
    }

    public bool TryGetWarp(int tx, int ty, out MapWarp warp)
    {
        foreach (var w in Warps)
        {
            if (w.Contains(tx, ty))
            {
                warp = w;
                return true;
            }
        }

        warp = default;
        return false;
    }

    private readonly Dictionary<(int x, int y), Door> _dynamicDoors = new();

    /// <summary>Doors that exist only while a condition holds (an executive office once its business is owned).</summary>
    public IReadOnlyCollection<Door> DynamicDoors => _dynamicDoors.Values;

    public void SetDynamicDoors(IEnumerable<Door> doors)
    {
        _dynamicDoors.Clear();
        foreach (var d in doors)
            _dynamicDoors[(d.X, d.Y)] = d;
    }

    public bool TryGetDoor(int tx, int ty, out Door door) =>
        _doorsByTile.TryGetValue((tx, ty), out door) || _dynamicDoors.TryGetValue((tx, ty), out door);

    public bool TryGetInteractDoor(int tx, int ty, out Door door)
    {
        if (TryGetDoor(tx, ty, out door))
            return true;

        if (TryGetDoor(tx, ty - 1, out door) ||
            TryGetDoor(tx, ty + 1, out door) ||
            TryGetDoor(tx - 1, ty, out door) ||
            TryGetDoor(tx + 1, ty, out door))
            return true;

        door = default;
        return false;
    }
}
