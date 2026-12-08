using FreeTown.World;

namespace FreeTown.NpcAi;

public sealed class TileMapWalkGrid : IWalkGrid
{
    private readonly TileMap _map;

    public TileMapWalkGrid(TileMap map) => _map = map;

    public int Width => _map.Width;
    public int Height => _map.Height;
    public bool IsBlocked(int tx, int ty) => _map.IsBlocked(tx, ty);
}
