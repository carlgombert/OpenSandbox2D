namespace FreeTown.Rendering;

/// <summary>
/// Loaded tile defs + autotile sets keyed by terrain tile id.
/// </summary>
public sealed class TileCatalog
{
    private readonly Dictionary<string, TileDef> _defs;
    private readonly Dictionary<int, AutotileSet> _byTileId;
    private readonly Dictionary<int, string> _singles;

    public IReadOnlyDictionary<string, TileDef> Defs => _defs;
    public IReadOnlyDictionary<int, AutotileSet> Autotiles => _byTileId;

    public TileCatalog(
        IEnumerable<TileDef> defs,
        IEnumerable<AutotileSet> sets,
        IReadOnlyDictionary<int, string>? singles = null)
    {
        _defs = new Dictionary<string, TileDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in defs)
            _defs[def.Id] = def;

        _byTileId = new Dictionary<int, AutotileSet>();
        foreach (var set in sets)
        {
            if (!_defs.ContainsKey(set.Fallback))
                throw new InvalidDataException($"Autotile '{set.Key}' fallback '{set.Fallback}' missing.");
            foreach (var tileId in set.Masks.Values)
            {
                if (!_defs.ContainsKey(tileId))
                    throw new InvalidDataException($"Autotile '{set.Key}' references missing tile '{tileId}'.");
            }

            _byTileId[set.TileId] = set;
        }

        _singles = new Dictionary<int, string>(singles ?? new Dictionary<int, string>());
        foreach (var (terrainId, defId) in _singles)
        {
            if (!_defs.ContainsKey(defId))
                throw new InvalidDataException($"Single tile id {terrainId} references missing '{defId}'.");
        }
    }

    public bool TryResolve(int terrainId, int mask, out TileDef def)
    {
        if (_byTileId.TryGetValue(terrainId, out var set))
        {
            var id = set.Resolve(mask);
            def = _defs[id];
            return true;
        }

        if (_singles.TryGetValue(terrainId, out var singleId))
        {
            def = _defs[singleId];
            return true;
        }

        def = null!;
        return false;
    }

    public bool TryResolveAt(
        int terrainId,
        int tx,
        int ty,
        Func<int, int, int> tileAt,
        int width,
        int height,
        out TileDef def)
    {
        if (terrainId == BuildingPerspective.BuildingId ||
            terrainId == BuildingPerspective.StationId)
        {
            var id = BuildingPerspective.PickBuildingDef(tileAt, width, height, tx, ty);
            if (_defs.TryGetValue(id, out def!))
                return true;
            if (terrainId == BuildingPerspective.StationId &&
                _defs.TryGetValue("station_roof", out def!))
                return true;
            if (_defs.TryGetValue("building_roof", out def!))
                return true;
            if (_defs.TryGetValue("building_fill", out def!))
                return true;
            def = null!;
            return false;
        }

        if (terrainId == BuildingPerspective.DoorId)
        {
            var id = BuildingPerspective.PickDoorDef(tileAt, width, height, tx, ty);
            if (_defs.TryGetValue(id, out def!))
                return true;
            if (_defs.TryGetValue("door_lower", out def!))
                return true;
            def = null!;
            return false;
        }

        // Ground terrains: fill only; adjacency blends come from edge overlays.
        if (UsesFillOnly(terrainId) && _byTileId.TryGetValue(terrainId, out var set))
        {
            if (_defs.TryGetValue(set.Fallback, out def!))
                return true;
        }

        var mask = AutotileMask.Compute(tileAt, width, height, tx, ty, terrainId);
        return TryResolve(terrainId, mask, out def);
    }

    /// <summary>
    /// Resolve a UsesFillOnly ground tile, optionally substituting a baked variant def
    /// (<c>fallback_v2</c>…). Falls back to the base fill if the variant def is missing.
    /// </summary>
    public bool TryResolveFill(
        int terrainId,
        int variantIndex,
        out TileDef def)
    {
        if (!UsesFillOnly(terrainId) || !_byTileId.TryGetValue(terrainId, out var set))
        {
            def = null!;
            return false;
        }

        if (variantIndex > 0)
        {
            var variantId = TileVariant.DefId(set.Fallback, variantIndex);
            if (_defs.TryGetValue(variantId, out def!))
                return true;
        }

        if (_defs.TryGetValue(set.Fallback, out def!))
            return true;

        def = null!;
        return false;
    }

    /// <summary>Terrains that draw a single fill tile; edges handled by overlays.</summary>
    public static bool UsesFillOnly(int terrainId) =>
        terrainId is >= 1 and <= 3 or 5 or (>= 8 and <= 15) or (>= 25 and <= 27);

    public static TileCatalog LoadFromDirectory(string tilesDir)
    {
        if (!Directory.Exists(tilesDir))
            throw new DirectoryNotFoundException($"Tiles directory not found: {tilesDir}");

        var defs = new List<TileDef>();
        foreach (var path in Directory.EnumerateFiles(tilesDir, "*.tile.json", SearchOption.TopDirectoryOnly)
                     .OrderBy(p => p, StringComparer.Ordinal))
            defs.Add(TileDef.LoadFromFile(path));

        var setsDir = Path.Combine(tilesDir, "sets");
        var sets = new List<AutotileSet>();
        if (Directory.Exists(setsDir))
        {
            foreach (var path in Directory.EnumerateFiles(setsDir, "*.autotile.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.Ordinal))
                sets.Add(AutotileSet.LoadFromFile(path));
        }

        var singlesPath = Path.Combine(tilesDir, "singles.json");
        Dictionary<int, string>? singles = null;
        if (File.Exists(singlesPath))
        {
            var json = File.ReadAllText(singlesPath);
            var raw = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("singles.json deserialized to null.");

            singles = new Dictionary<int, string>();
            foreach (var (key, value) in raw)
            {
                if (!int.TryParse(key, out var id))
                    throw new InvalidDataException($"singles.json key must be terrain id, got '{key}'.");
                singles[id] = value.Trim();
            }
        }

        return new TileCatalog(defs, sets, singles);
    }
}
