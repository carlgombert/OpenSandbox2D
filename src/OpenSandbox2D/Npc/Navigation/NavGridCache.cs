using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Per-map <see cref="NavGrid"/> cache + shared <see cref="NavScratch"/> buffers.
/// Automatically rebuilds if a <see cref="TileMap"/> instance is replaced or explicitly invalidated
/// (for example after decorating interior furniture).
/// </summary>
public sealed class NavGridCache
{
    private readonly Dictionary<string, NavGrid> _grids = new(StringComparer.OrdinalIgnoreCase);
    private readonly int[]? _passThroughTileIds;

    public NavScratch Scratch { get; } = new();

    public NavGridCache(IEnumerable<int>? passThroughTileIds = null)
    {
        _passThroughTileIds = passThroughTileIds?.ToArray();
    }

    public NavGrid GetOrBuild(TileMap map)
    {
        if (_grids.TryGetValue(map.Id, out var existing) && ReferenceEquals(existing.Map, map))
            return existing;

        var grid = new NavGrid(map, _passThroughTileIds);
        _grids[map.Id] = grid;
        return grid;
    }

    public void Invalidate(string mapId)
    {
        if (_grids.TryGetValue(mapId, out var existing))
            existing.Rebuild();
    }

    public void Clear() => _grids.Clear();
}
