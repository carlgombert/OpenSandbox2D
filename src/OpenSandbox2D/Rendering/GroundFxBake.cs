using OpenSandbox2D.World;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Per-cell ground FX baked at map load (no per-frame alloc / hash walks).
/// Variant index, decal slot, and tint level.
/// </summary>
public sealed class GroundFxBake
{
    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _variant;
    private readonly sbyte[] _decalSlot; // -1 = none; else index into terrain decal list (resolved to id at bake)
    private readonly string?[] _decalId;
    private readonly byte[] _tintLevel;

    public int Width => _width;
    public int Height => _height;

    private GroundFxBake(int width, int height)
    {
        _width = width;
        _height = height;
        var n = width * height;
        _variant = new byte[n];
        _decalSlot = new sbyte[n];
        _decalId = new string?[n];
        _tintLevel = new byte[n];
        for (var i = 0; i < n; i++)
            _decalSlot[i] = -1;
    }

    public int VariantAt(int tx, int ty) =>
        InBounds(tx, ty) ? _variant[ty * _width + tx] : 0;

    public string? DecalIdAt(int tx, int ty) =>
        InBounds(tx, ty) ? _decalId[ty * _width + tx] : null;

    public int TintLevelAt(int tx, int ty) =>
        InBounds(tx, ty) ? _tintLevel[ty * _width + tx] : 0;

    private bool InBounds(int tx, int ty) =>
        tx >= 0 && ty >= 0 && tx < _width && ty < _height;

    public static GroundFxBake Build(TileMap map, RenderFxConfig fx, Func<int, string?> terrainKeyForId)
    {
        var bake = new GroundFxBake(map.Width, map.Height);
        var blockedDecal = BuildSolidPropMask(map);

        // Variant grids per terrain key (only cells of that terrain use the value).
        var variantBuffers = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, count) in fx.VariantCounts)
        {
            if (count <= 0)
                continue;
            var buf = new int[map.Width * map.Height];
            TileVariant.BakeGrid(map.Id + ":" + key, map.Width, map.Height, count, buf);
            variantBuffers[key] = buf;
        }

        for (var ty = 0; ty < map.Height; ty++)
        {
            for (var tx = 0; tx < map.Width; tx++)
            {
                var i = ty * map.Width + tx;
                var terrainId = map.TileAt(tx, ty);

                if (fx.Variants &&
                    TileCatalog.UsesFillOnly(terrainId) &&
                    fx.TryGetVariantKey(terrainId, out var vKey) &&
                    variantBuffers.TryGetValue(vKey, out var vbuf))
                {
                    bake._variant[i] = (byte)Math.Clamp(vbuf[i], 0, 255);
                }

                if (fx.TintNoise && TileCatalog.UsesFillOnly(terrainId))
                {
                    bake._tintLevel[i] = (byte)TintNoise.Level(
                        map.Id,
                        tx,
                        ty,
                        fx.TintFeatureTiles,
                        fx.TintLevels);
                }

                if (!fx.Decals)
                    continue;
                if (map.Backdrop is { } sky && sky.IsSky(ty))
                    continue;
                if (BuildingPerspective.IsStructure(terrainId))
                    continue;
                if (map.TryGetDoor(tx, ty, out _))
                    continue;
                if (blockedDecal[i])
                    continue;

                var key = terrainKeyForId(terrainId);
                if (key is null || !fx.DecalsByTerrain.TryGetValue(key, out var decalCfg))
                    continue;
                if (decalCfg.Ids.Count == 0)
                    continue;

                var slot = DecalScatter.PickIndex(
                    map.Id,
                    tx,
                    ty,
                    decalCfg.Density,
                    decalCfg.Ids.Count);
                if (slot < 0)
                    continue;

                bake._decalSlot[i] = (sbyte)slot;
                bake._decalId[i] = decalCfg.Ids[slot];
            }
        }

        return bake;
    }

    private static bool[] BuildSolidPropMask(TileMap map)
    {
        var mask = new bool[map.Width * map.Height];
        foreach (var box in map.SolidBoxes)
        {
            var left = (int)MathF.Floor(box.X / map.TileSize);
            var right = (int)MathF.Floor((box.X + box.W - 0.001f) / map.TileSize);
            var top = (int)MathF.Floor(box.Y / map.TileSize);
            var bottom = (int)MathF.Floor((box.Y + box.H - 0.001f) / map.TileSize);
            for (var ty = top; ty <= bottom; ty++)
            {
                if (ty < 0 || ty >= map.Height)
                    continue;
                for (var tx = left; tx <= right; tx++)
                {
                    if (tx < 0 || tx >= map.Width)
                        continue;
                    mask[ty * map.Width + tx] = true;
                }
            }
        }

        return mask;
    }
}
