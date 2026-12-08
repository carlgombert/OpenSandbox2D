using System.Text.Json;

namespace FreeTown.Art;

public sealed class AutotileSetData
{
    public string Key { get; }
    public int TileId { get; }
    public string Fallback { get; }
    public IReadOnlyDictionary<int, string> Masks { get; }

    public AutotileSetData(string key, int tileId, string fallback, IReadOnlyDictionary<int, string> masks)
    {
        Key = key;
        TileId = tileId;
        Fallback = fallback;
        Masks = masks;
    }

    public string Resolve(int mask)
    {
        mask &= 0xF;
        return Masks.TryGetValue(mask, out var id) && !string.IsNullOrWhiteSpace(id) ? id : Fallback;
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

        return new AutotileSetData(dto.Key.Trim(), dto.TileId, dto.Fallback.Trim(), masks);
    }

    private sealed class Dto
    {
        public string Key { get; set; } = "";
        public int TileId { get; set; }
        public string Fallback { get; set; } = "";
        public Dictionary<string, string>? Masks { get; set; }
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

public static class BuildingPerspective
{
    public const int BuildingId = 4;
    public const int DoorId = 7;

    public static bool IsStructure(int tileId) => tileId == BuildingId || tileId == DoorId;

    public static string PickBuildingDef(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        var depth = DepthFromSouth(tileAt, width, height, tx, ty);
        var e = StructureAt(tileAt, width, height, tx + 1, ty);
        var w = StructureAt(tileAt, width, height, tx - 1, ty);
        var n = StructureAt(tileAt, width, height, tx, ty - 1);

        if (depth == 0)
        {
            if (e && w) return "building_facade";
            if (e) return "building_facade_w";
            if (w) return "building_facade_e";
            return "building_facade_alone";
        }

        if (depth == 1)
        {
            if (e && w) return "building_upper";
            if (e) return "building_upper_w";
            if (w) return "building_upper_e";
            return "building_upper_alone";
        }

        if (!n && !e && !w) return "building_roof_n";
        if (!n && e && w) return "building_roof_n";
        if (!n && !e && w) return "building_roof_ne";
        if (!n && e && !w) return "building_roof_nw";
        if (n && !e && w) return "building_roof_e";
        if (n && e && !w) return "building_roof_w";
        return "building_roof";
    }

    public static string PickDoorDef(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        var depth = DepthFromSouth(tileAt, width, height, tx, ty);
        return depth == 0 ? "door_lower" : "door_upper";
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

    private static bool StructureAt(Func<int, int, int> tileAt, int width, int height, int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height)
            return false;
        return IsStructure(tileAt(tx, ty));
    }
}
