using System.Text.Json;

namespace FreeTown.Rendering;

/// <summary>
/// 4-neighbor blob autotile (N=1, E=2, S=4, W=8). Masks 0–15 map to tile def ids.
/// </summary>
public sealed class AutotileSet
{
    public string Key { get; }
    public int TileId { get; }
    public string Fallback { get; }
    public IReadOnlyDictionary<int, string> Masks { get; }

    public AutotileSet(string key, int tileId, string fallback, IReadOnlyDictionary<int, string> masks)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Autotile key required.", nameof(key));
        if (string.IsNullOrWhiteSpace(fallback))
            throw new ArgumentException("Fallback tile id required.", nameof(fallback));

        Key = key;
        TileId = tileId;
        Fallback = fallback;
        Masks = masks;
    }

    public string Resolve(int mask)
    {
        mask &= 0xF;
        if (Masks.TryGetValue(mask, out var id) && !string.IsNullOrWhiteSpace(id))
            return id;
        return Fallback;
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

        return new AutotileSet(dto.Key.Trim(), dto.TileId, dto.Fallback.Trim(), masks);
    }

    private sealed class AutotileDto
    {
        public string Key { get; set; } = "";
        public int TileId { get; set; }
        public string Fallback { get; set; } = "";
        public Dictionary<string, string>? Masks { get; set; }
    }
}

/// <summary>
/// Stardew-style 3/4 buildings: two southern rows are wall facade (ground + upper),
/// cells farther north are roof. Structure tiles = building (4) or door (7).
/// </summary>
public static class BuildingPerspective
{
    public const int BuildingId = 4;
    public const int DoorId = 7;

    public static bool IsStructure(int tileId) =>
        tileId == BuildingId || tileId == DoorId;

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
        var depth = DepthFromSouth(tileAt, width, height, tx, ty);
        var e = StructureAt(tileAt, width, height, tx + 1, ty);
        var w = StructureAt(tileAt, width, height, tx - 1, ty);
        var n = StructureAt(tileAt, width, height, tx, ty - 1);
        var material = PickMaterial(tileAt, width, height, tx, ty);

        // Northernmost structure row only = roof slab (taller buildings grow walls, not roof).
        if (!n)
            return PickRoofDef(e, w);

        if (depth == 0)
            return EdgeName($"building_facade_{material}", e, w);

        // Row directly under the roof gets the cornice/upper band.
        var northIsRoof = StructureAt(tileAt, width, height, tx, ty - 1)
            && !StructureAt(tileAt, width, height, tx, ty - 2);
        if (northIsRoof)
            return EdgeName($"building_upper_{material}", e, w);

        return EdgeName($"building_wall_{material}", e, w);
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

    private static string PickRoofDef(bool e, bool w)
    {
        if (e && w)
            return "building_roof";
        if (e)
            return "building_roof_nw";
        if (w)
            return "building_roof_ne";
        return "building_roof_n";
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
