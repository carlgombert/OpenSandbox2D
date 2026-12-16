using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

public sealed class TileMapWalkGrid : IWalkGrid
{
    private readonly TileMap _map;

    public TileMapWalkGrid(TileMap map) => _map = map;

    public int Width => _map.Width;
    public int Height => _map.Height;
    public bool IsBlocked(int tx, int ty) => _map.IsBlocked(tx, ty);
}
