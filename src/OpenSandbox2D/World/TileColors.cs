using System.Text.Json;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.World;

public static class TileColors
{
    private static readonly Dictionary<int, string> PaletteById = new();
    private static readonly List<TileKind> _kinds = new();

    public static IReadOnlyList<TileKind> Kinds => _kinds;

    static TileColors() => LoadDefaults();

    public static Color ForId(int tileId)
    {
        if (PaletteById.TryGetValue(tileId, out var key))
            return Palette.Named(key);
        return Palette.Night;
    }

    public static string? KeyForId(int tileId)
    {
        foreach (var kind in _kinds)
        {
            if (kind.Id == tileId)
                return kind.Key;
        }

        return null;
    }

    public static void Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Tile kinds not found: {path}", path);

        var json = File.ReadAllText(path);
        var dtos = JsonSerializer.Deserialize<List<TileKindDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("tile_kinds.json deserialized to null.");

        PaletteById.Clear();
        _kinds.Clear();
        foreach (var d in dtos)
        {
            if (d.Name is null || string.IsNullOrWhiteSpace(d.Name.En))
                throw new InvalidDataException($"tile id {d.Id}: name.en required.");
            if (string.IsNullOrWhiteSpace(d.Palette))
                throw new InvalidDataException($"tile id {d.Id}: palette required.");

            var key = string.IsNullOrWhiteSpace(d.Key) ? $"tile_{d.Id}" : d.Key.Trim();
            PaletteById[d.Id] = d.Palette.Trim().ToLowerInvariant();
            _kinds.Add(new TileKind(
                d.Id,
                key,
                d.Palette.Trim().ToLowerInvariant(),
                d.Name.Ru ?? "",
                d.Name.En));
        }
    }

    private static void LoadDefaults()
    {
        PaletteById.Clear();
        _kinds.Clear();
        void Add(int id, string key, string palette, string en)
        {
            PaletteById[id] = palette;
            _kinds.Add(new TileKind(id, key, palette, "", en));
        }

        Add(1, "grass", "moss", "Grass");
        Add(2, "path", "dust", "Path");
        Add(3, "plaza", "concrete", "Plaza");
        Add(4, "building", "brick", "Building");
        Add(5, "water", "river", "Water");
        Add(6, "wall", "ink", "Wall");
        Add(7, "door", "wood", "Door");
        Add(8, "dirt", "soil", "Dirt");
        Add(9, "cobble", "ash", "Cobble");
        Add(10, "gravel", "concrete", "Gravel");
        Add(11, "sidewalk", "fog", "Sidewalk");
        Add(12, "asphalt", "charcoal", "Asphalt");
        Add(13, "sand", "sand", "Sand");
        Add(14, "mud", "soildark", "Mud");
        Add(15, "tallgrass", "leaf", "Tall grass");
        Add(16, "flowers", "pink", "Flowers");
        Add(17, "hedge", "mossdark", "Hedge");
        Add(18, "bush", "weed", "Bush");
        Add(19, "tree", "bark", "Tree");
        Add(20, "fence", "wood", "Fence");
        Add(21, "rail", "tin", "Rail");
        Add(22, "dock", "wood", "Dock");
        Add(23, "rubble", "ash", "Rubble");
        Add(24, "monument", "concrete", "Monument");
        Add(25, "woodfloor", "wood", "Wood floor");
        Add(26, "carpet", "blood", "Carpet");
        Add(27, "tilefloor", "silver", "Tile floor");
        Add(28, "counter", "woodlight", "Counter");
        Add(29, "crate", "bark", "Crate");
        Add(30, "bed", "coat", "Bed");
        Add(31, "table", "wood", "Table");
        Add(32, "bar", "bark", "Bar top");
        Add(48, "carpet_sea", "navy", "Aquarium carpet");
        Add(49, "wall_como", "slateblue", "Slate bar wall");
        Add(50, "wall_tin", "tin", "Corrugated tin wall");
        Add(51, "polished", "coolgrey", "Polished concrete");
        Add(52, "quarry", "brick", "Quarry tile");
    }

    private sealed class TileKindDto
    {
        public int Id { get; set; }
        public string? Key { get; set; }
        public string Palette { get; set; } = "";
        public NameDto? Name { get; set; }
    }

    private sealed class NameDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }
}

public sealed record TileKind(int Id, string Key, string Palette, string NameRu, string NameEn);
