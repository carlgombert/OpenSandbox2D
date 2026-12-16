using System.Text.Json;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// 4-neighbor blob autotile (N=1, E=2, S=4, W=8). Masks 0–15 map to tile def ids.
/// Optional <see cref="Rules"/> match first (same / other / any / terrain key per side).
/// </summary>
public sealed class AutotileSet
{
    public string Key { get; }
    public int TileId { get; }
    public string Fallback { get; }
    public IReadOnlyDictionary<int, string> Masks { get; }
    public IReadOnlyList<AutotileNeighborRule> Rules { get; }
    public bool HasRules => Rules.Count > 0;

    public AutotileSet(
        string key,
        int tileId,
        string fallback,
        IReadOnlyDictionary<int, string> masks,
        IReadOnlyList<AutotileNeighborRule>? rules = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Autotile key required.", nameof(key));
        if (string.IsNullOrWhiteSpace(fallback))
            throw new ArgumentException("Fallback tile id required.", nameof(fallback));

        Key = key;
        TileId = tileId;
        Fallback = fallback;
        Masks = masks;
        Rules = rules ?? Array.Empty<AutotileNeighborRule>();
    }

    public string Resolve(int mask)
    {
        mask &= 0xF;
        if (Masks.TryGetValue(mask, out var id) && !string.IsNullOrWhiteSpace(id))
            return id;
        return Fallback;
    }

    public string ResolveAt(
        int selfTerrainId,
        int? nId, string? nKey,
        int? eId, string? eKey,
        int? sId, string? sKey,
        int? wId, string? wKey,
        int sameMask)
    {
        foreach (var rule in Rules)
        {
            if (rule.Matches(selfTerrainId, nId, nKey, eId, eKey, sId, sKey, wId, wKey))
                return rule.Tile;
        }

        return Resolve(sameMask);
    }

    public static AutotileSet LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return Parse(json, Path.GetFileName(path));
    }

    public static AutotileSet Parse(string json, string? sourceName = null)
    {
        var label = sourceName ?? "autotile";
        var dto = JsonSerializer.Deserialize<AutotileDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException($"{label}: deserialized to null.");

        if (string.IsNullOrWhiteSpace(dto.Key))
            throw new InvalidDataException($"{label}: key required.");
        if (dto.TileId <= 0)
            throw new InvalidDataException($"{label}: tileId must be > 0.");
        if (string.IsNullOrWhiteSpace(dto.Fallback))
            throw new InvalidDataException($"{label}: fallback required.");

        var masks = new Dictionary<int, string>();
        if (dto.Masks is not null)
        {
            foreach (var (key, value) in dto.Masks)
            {
                if (!int.TryParse(key, out var mask) || mask < 0 || mask > 15)
                    throw new InvalidDataException($"{label}: mask keys must be 0–15, got '{key}'.");
                if (string.IsNullOrWhiteSpace(value))
                    throw new InvalidDataException($"{label}: mask {mask} has empty tile id.");
                masks[mask] = value.Trim();
            }
        }

        var rules = new List<AutotileNeighborRule>();
        if (dto.Rules is not null)
        {
            foreach (var r in dto.Rules)
            {
                if (string.IsNullOrWhiteSpace(r.Tile))
                    throw new InvalidDataException($"{label}: rule missing tile.");
                rules.Add(new AutotileNeighborRule(r.N, r.E, r.S, r.W, r.Tile));
            }
        }

        return new AutotileSet(dto.Key.Trim(), dto.TileId, dto.Fallback.Trim(), masks, rules);
    }

    private sealed class AutotileDto
    {
        public string Key { get; set; } = "";
        public int TileId { get; set; }
        public string Fallback { get; set; } = "";
        public Dictionary<string, string>? Masks { get; set; }
        public List<RuleDto>? Rules { get; set; }
    }

    private sealed class RuleDto
    {
        public string N { get; set; } = "any";
        public string E { get; set; } = "any";
        public string S { get; set; } = "any";
        public string W { get; set; } = "any";
        public string Tile { get; set; } = "";
    }
}

/// <summary>
/// Per-side neighbor condition for custom autotile rules.
/// Values: same, other, any, or a terrain key (e.g. water).
/// </summary>
public sealed class AutotileNeighborRule
{
    public AutotileNeighborRule(string n, string e, string s, string w, string tile)
    {
        N = NormalizeSide(n);
        E = NormalizeSide(e);
        S = NormalizeSide(s);
        W = NormalizeSide(w);
        Tile = (tile ?? "").Trim();
        if (string.IsNullOrEmpty(Tile))
            throw new ArgumentException("Rule tile id required.", nameof(tile));
    }

    public string N { get; }
    public string E { get; }
    public string S { get; }
    public string W { get; }
    public string Tile { get; }

    public bool Matches(
        int selfTerrainId,
        int? nId, string? nKey,
        int? eId, string? eKey,
        int? sId, string? sKey,
        int? wId, string? wKey) =>
        SideMatches(N, selfTerrainId, nId, nKey) &&
        SideMatches(E, selfTerrainId, eId, eKey) &&
        SideMatches(S, selfTerrainId, sId, sKey) &&
        SideMatches(W, selfTerrainId, wId, wKey);

    public static bool SideMatches(string condition, int selfTerrainId, int? neighborId, string? neighborKey)
    {
        var c = NormalizeSide(condition);
        if (c is "any" or "*")
            return true;
        // Map edge (null) or empty/unpainted cell (id <= 0).
        if (c is "nothing" or "empty" or "void" or "oob")
            return neighborId is null || neighborId.Value <= 0;
        // Not this terrain: OOB, empty, or a different painted tile.
        if (c is "open" or "gap")
            return neighborId is null ||
                   neighborId.Value <= 0 ||
                   neighborId.Value != selfTerrainId;
        // same requires an in-bounds neighbor of this terrain — OOB is not same
        // (use nothing/open for edges). Otherwise edge rules steal corner cells.
        if (c == "same")
            return neighborId is not null && neighborId.Value == selfTerrainId;
        if (c is "other" or "diff" or "edge")
            return neighborId is not null &&
                   neighborId.Value > 0 &&
                   neighborId.Value != selfTerrainId;
        return neighborKey is not null &&
               string.Equals(neighborKey, c, StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeSide(string? raw)
    {
        var s = (raw ?? "any").Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(s))
            return "any";
        if (s is "*" or "wildcard")
            return "any";
        if (s is "diff" or "edge")
            return "other";
        if (s is "not_same" or "not-same" or "gap")
            return "open";
        if (s is "empty" or "void" or "oob" or "none" or "null")
            return "nothing";
        return s;
    }
}

/// <summary>
/// Stardew-style 3/4 buildings: southernmost row is facade; the two northernmost
/// structure rows are roof (back slab + eave). Structure = building (4), door (7), station (34).
/// </summary>
public static class BuildingPerspective
{
    public const int BuildingId = 4;
    public const int DoorId = 7;
    public const int StationId = 34;
    /// <summary>How many northern structure rows resolve as roof.</summary>
    public const int RoofRows = 2;

    public static bool IsStructure(int tileId) =>
        tileId == BuildingId || tileId == DoorId || tileId == StationId;

    /// <summary>Tiles drawn in the Y-sorted overhead pass (not flat ground).</summary>
    public static bool IsOverhead(int tileId) =>
        IsStructure(tileId) ||
        tileId is 17 or 18 or 19 or 20 or 23 or 24 or 28 or 29 or 30 or 31 or 32;

    public static string PickBuildingDef(
        Func<int, int, int> tileAt,
        int width,
        int height,
        int tx,
        int ty)
    {
        var fromSouth = DepthFromSouth(tileAt, width, height, tx, ty);
        var fromNorth = DepthFromNorth(tileAt, width, height, tx, ty);
        var e = StructureAt(tileAt, width, height, tx + 1, ty);
        var w = StructureAt(tileAt, width, height, tx - 1, ty);
        var station = UsesStationArt(tileAt, width, height, tx, ty);
        var material = station ? "" : PickMaterial(tileAt, width, height, tx, ty);

        // Always keep the southernmost row as the ground facade.
        if (fromSouth == 0)
            return EdgeName(station ? "station_facade" : $"building_facade_{material}", e, w);

        // Top RoofRows (except facade) = roof. Northernmost uses back tiles (no eave).
        if (fromNorth < RoofRows)
        {
            var back = fromNorth == 0;
            return station ? PickStationRoofDef(e, w, back) : PickRoofDef(e, w, back);
        }

        // First band under the roof slab = cornice / upper.
        if (fromNorth == RoofRows)
            return EdgeName(station ? "station_upper" : $"building_upper_{material}", e, w);

        return EdgeName(station ? "station_wall" : $"building_wall_{material}", e, w);
    }

    /// <summary>Doors span two structure rows: south = lower, north = upper lintel.</summary>
    public static string PickDoorDef(
        Func<int, int, int> tileAt,
        int width,
        int height,
        int tx,
        int ty)
    {
        var depth = DepthFromSouth(tileAt, width, height, tx, ty);
        return depth == 0 ? "door_lower" : "door_upper";
    }

    /// <summary>0 = south facade row; increases toward north.</summary>
    public static int DepthFromSouth(
        Func<int, int, int> tileAt,
        int width,
        int height,
        int tx,
        int ty)
    {
        var depth = 0;
        var y = ty;
        while (StructureAt(tileAt, width, height, tx, y + 1))
        {
            depth++;
            y++;
            if (depth > 32)
                break;
        }

        return depth;
    }

    /// <summary>0 = northernmost structure row; increases toward south.</summary>
    public static int DepthFromNorth(
        Func<int, int, int> tileAt,
        int width,
        int height,
        int tx,
        int ty)
    {
        var depth = 0;
        var y = ty;
        while (StructureAt(tileAt, width, height, tx, y - 1))
        {
            depth++;
            y--;
            if (depth > 32)
                break;
        }

        return depth;
    }

    /// <summary>West-side footprints → brick; east-side → concrete (stable by blob min-x).</summary>
    public static string PickMaterial(
        Func<int, int, int> tileAt,
        int width,
        int height,
        int tx,
        int ty)
    {
        var minX = tx;
        while (StructureAt(tileAt, width, height, minX - 1, ty))
            minX--;
        // Also scan connected rows south/north for true footprint min-x.
        for (var y = ty; StructureAt(tileAt, width, height, tx, y); y++)
        {
            var x = tx;
            while (StructureAt(tileAt, width, height, x - 1, y))
                x--;
            if (x < minX)
                minX = x;
            if (y > ty + 32)
                break;
        }

        for (var y = ty - 1; StructureAt(tileAt, width, height, tx, y); y--)
        {
            var x = tx;
            while (StructureAt(tileAt, width, height, x - 1, y))
                x--;
            if (x < minX)
                minX = x;
            if (ty - y > 32)
                break;
        }

        return minX * 2 < width ? "brick" : "concrete";
    }

    private static string PickRoofDef(bool e, bool w, bool back)
    {
        var stem = back ? "building_roof_back" : "building_roof";
        if (e && w)
            return stem;
        if (e)
            return stem + "_nw";
        if (w)
            return stem + "_ne";
        return stem + "_n";
    }

    private static string PickStationRoofDef(bool e, bool w, bool back)
    {
        var stem = back ? "station_roof_back" : "station_roof";
        if (e && w)
            return stem;
        if (e)
            return stem + "_nw";
        if (w)
            return stem + "_ne";
        return stem + "_n";
    }

    /// <summary>Station art if this cell or its connected structure blob uses station terrain.</summary>
    public static bool UsesStationArt(
        Func<int, int, int> tileAt,
        int width,
        int height,
        int tx,
        int ty)
    {
        if (tileAt(tx, ty) == StationId)
            return true;
        // Door stacks embedded in a station facade should still resolve station walls nearby;
        // for the door cell itself PickDoorDef is used. For adjacent building cells, scan the blob.
        for (var y = ty; StructureAt(tileAt, width, height, tx, y); y++)
        {
            for (var x = tx; StructureAt(tileAt, width, height, x, y); x++)
            {
                if (tileAt(x, y) == StationId)
                    return true;
            }

            for (var x = tx - 1; StructureAt(tileAt, width, height, x, y); x--)
            {
                if (tileAt(x, y) == StationId)
                    return true;
            }

            if (y > ty + 32)
                break;
        }

        for (var y = ty - 1; StructureAt(tileAt, width, height, tx, y); y--)
        {
            for (var x = tx; StructureAt(tileAt, width, height, x, y); x++)
            {
                if (tileAt(x, y) == StationId)
                    return true;
            }

            for (var x = tx - 1; StructureAt(tileAt, width, height, x, y); x--)
            {
                if (tileAt(x, y) == StationId)
                    return true;
            }

            if (ty - y > 32)
                break;
        }

        return false;
    }

    private static string EdgeName(string stem, bool e, bool w)
    {
        if (e && w)
            return stem;
        if (e)
            return stem + "_w";
        if (w)
            return stem + "_e";
        return stem + "_alone";
    }

    private static bool StructureAt(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height)
            return false;
        return IsStructure(tileAt(tx, ty));
    }
}

public static class AutotileMask
{
    public const int North = 1;
    public const int East = 2;
    public const int South = 4;
    public const int West = 8;

    /// <summary>
    /// Build a 4-neighbor mask where a neighbor counts if its tile id equals <paramref name="terrainId"/>.
    /// Out-of-bounds counts as matching (so map edges look like solid terrain).
    /// </summary>
    public static int Compute(Func<int, int, int> tileAt, int width, int height, int tx, int ty, int terrainId)
    {
        var mask = 0;
        if (Matches(tileAt, width, height, tx, ty - 1, terrainId))
            mask |= North;
        if (Matches(tileAt, width, height, tx + 1, ty, terrainId))
            mask |= East;
        if (Matches(tileAt, width, height, tx, ty + 1, terrainId))
            mask |= South;
        if (Matches(tileAt, width, height, tx - 1, ty, terrainId))
            mask |= West;
        return mask;
    }

    private static bool Matches(Func<int, int, int> tileAt, int width, int height, int tx, int ty, int terrainId)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height)
            return true;
        return tileAt(tx, ty) == terrainId;
    }
}
