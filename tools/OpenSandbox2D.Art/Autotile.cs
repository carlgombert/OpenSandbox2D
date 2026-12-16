using System.Text.Json;

namespace OpenSandbox2D.Art;

public sealed class AutotileSetData
{
    public string Key { get; }
    public int TileId { get; }
    public string Fallback { get; }
    public IReadOnlyDictionary<int, string> Masks { get; }
    public IReadOnlyList<AutotileNeighborRule> Rules { get; }
    public bool HasRules => Rules.Count > 0;

    public AutotileSetData(
        string key,
        int tileId,
        string fallback,
        IReadOnlyDictionary<int, string> masks,
        IReadOnlyList<AutotileNeighborRule>? rules = null)
    {
        Key = key;
        TileId = tileId;
        Fallback = fallback;
        Masks = masks;
        Rules = rules ?? Array.Empty<AutotileNeighborRule>();
    }

    public string Resolve(int mask)
    {
        mask &= 0xF;
        return Masks.TryGetValue(mask, out var id) && !string.IsNullOrWhiteSpace(id) ? id : Fallback;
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

    public static AutotileSetData Load(string path)
    {
        var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("autotile null");

        var masks = new Dictionary<int, string>();
        if (dto.Masks is not null)
        {
            foreach (var (k, v) in dto.Masks)
            {
                if (!int.TryParse(k, out var mask))
                    continue;
                masks[mask] = v.Trim();
            }
        }

        var rules = AutotileDocument.ParseRules(dto.Rules);
        return new AutotileSetData(dto.Key.Trim(), dto.TileId, dto.Fallback.Trim(), masks, rules);
    }

    private sealed class Dto
    {
        public string Key { get; set; } = "";
        public int TileId { get; set; }
        public string Fallback { get; set; } = "";
        public Dictionary<string, string>? Masks { get; set; }
        public List<AutotileDocument.RuleDto>? Rules { get; set; }
    }
}

public static class AutotileMask
{
    public const int North = 1;
    public const int East = 2;
    public const int South = 4;
    public const int West = 8;

    public static int Compute(Func<int, int, int> tileAt, int width, int height, int tx, int ty, int terrainId)
    {
        var mask = 0;
        if (Matches(tileAt, width, height, tx, ty - 1, terrainId)) mask |= North;
        if (Matches(tileAt, width, height, tx + 1, ty, terrainId)) mask |= East;
        if (Matches(tileAt, width, height, tx, ty + 1, terrainId)) mask |= South;
        if (Matches(tileAt, width, height, tx - 1, ty, terrainId)) mask |= West;
        return mask;
    }

    private static bool Matches(Func<int, int, int> tileAt, int width, int height, int tx, int ty, int terrainId)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height)
            return true;
        return tileAt(tx, ty) == terrainId;
    }
}

/// <summary>
/// Mirrors game BuildingPerspective: brick/concrete/station facades, upper/wall bands,
/// two-row roofs (back + eave).
/// </summary>
public static class BuildingPerspective
{
    public const int BuildingId = 4;
    public const int DoorId = 7;
    public const int StationId = 34;
    public const int RoofRows = 2;

    public static bool IsStructure(int tileId) =>
        tileId == BuildingId || tileId == DoorId || tileId == StationId;

    public static string PickBuildingDef(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        var fromSouth = DepthFromSouth(tileAt, width, height, tx, ty);
        var fromNorth = DepthFromNorth(tileAt, width, height, tx, ty);
        var e = StructureAt(tileAt, width, height, tx + 1, ty);
        var w = StructureAt(tileAt, width, height, tx - 1, ty);
        var station = UsesStationArt(tileAt, width, height, tx, ty);
        var material = station ? "" : PickMaterial(tileAt, width, height, tx, ty);

        if (fromSouth == 0)
            return EdgeName(station ? "station_facade" : $"building_facade_{material}", e, w);

        if (fromNorth < RoofRows)
        {
            var back = fromNorth == 0;
            return station ? PickStationRoofDef(e, w, back) : PickRoofDef(e, w, back);
        }

        if (fromNorth == RoofRows)
            return EdgeName(station ? "station_upper" : $"building_upper_{material}", e, w);

        return EdgeName(station ? "station_wall" : $"building_wall_{material}", e, w);
    }

    public static string PickDoorDef(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        var depth = DepthFromSouth(tileAt, width, height, tx, ty);
        return depth == 0 ? "door_lower" : "door_upper";
    }

    public static string PickMaterial(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        var minX = tx;
        while (StructureAt(tileAt, width, height, minX - 1, ty))
            minX--;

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

    public static bool UsesStationArt(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        if (tileAt(tx, ty) == StationId)
            return true;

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

    private static string PickRoofDef(bool e, bool w, bool back)
    {
        var stem = back ? "building_roof_back" : "building_roof";
        if (e && w) return stem;
        if (e) return stem + "_nw";
        if (w) return stem + "_ne";
        return stem + "_n";
    }

    private static string PickStationRoofDef(bool e, bool w, bool back)
    {
        var stem = back ? "station_roof_back" : "station_roof";
        if (e && w) return stem;
        if (e) return stem + "_nw";
        if (w) return stem + "_ne";
        return stem + "_n";
    }

    private static string EdgeName(string stem, bool e, bool w)
    {
        if (e && w) return stem;
        if (e) return stem + "_w";
        if (w) return stem + "_e";
        return stem + "_alone";
    }

    private static int DepthFromSouth(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        var depth = 0;
        var y = ty;
        while (StructureAt(tileAt, width, height, tx, y + 1))
        {
            depth++;
            y++;
            if (depth > 32) break;
        }

        return depth;
    }

    private static int DepthFromNorth(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        var depth = 0;
        var y = ty;
        while (StructureAt(tileAt, width, height, tx, y - 1))
        {
            depth++;
            y--;
            if (depth > 32) break;
        }

        return depth;
    }

    private static bool StructureAt(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height)
            return false;
        return IsStructure(tileAt(tx, ty));
    }
}
