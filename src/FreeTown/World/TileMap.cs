namespace FreeTown.World;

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
        IReadOnlyList<Door>? doors = null)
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
        _doorsByTile = new Dictionary<(int x, int y), Door>(Doors.Count);
        foreach (var door in Doors)
            _doorsByTile[(door.X, door.Y)] = door;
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

    public bool TryGetDoor(int tx, int ty, out Door door) =>
        _doorsByTile.TryGetValue((tx, ty), out door);
}
