using System.Text.Json;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;

namespace FreeTown.World;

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
            if (d.Name is null || string.IsNullOrWhiteSpace(d.Name.Ru) || string.IsNullOrWhiteSpace(d.Name.En))
                throw new InvalidDataException($"tile id {d.Id}: name.ru and name.en required.");
            if (string.IsNullOrWhiteSpace(d.Palette))
                throw new InvalidDataException($"tile id {d.Id}: palette required.");

            var key = string.IsNullOrWhiteSpace(d.Key) ? $"tile_{d.Id}" : d.Key.Trim();
            PaletteById[d.Id] = d.Palette.Trim().ToLowerInvariant();
            _kinds.Add(new TileKind(d.Id, key, d.Palette.Trim().ToLowerInvariant(), d.Name.Ru, d.Name.En));
        }
    }

    private static void LoadDefaults()
    {
        PaletteById.Clear();
        _kinds.Clear();
        void Add(int id, string key, string palette, string ru, string en)
        {
            PaletteById[id] = palette;
            _kinds.Add(new TileKind(id, key, palette, ru, en));
        }

        Add(1, "grass", "moss", "Трава", "Grass");
        Add(2, "path", "dust", "Тропинка", "Path");
        Add(3, "plaza", "concrete", "Площадь", "Plaza");
        Add(4, "building", "brick", "Здание", "Building");
        Add(5, "water", "river", "Вода", "Water");
        Add(6, "wall", "ink", "Стена", "Wall");
        Add(7, "door", "wood", "Дверь", "Door");
        Add(8, "dirt", "soil", "Земля", "Dirt");
        Add(9, "cobble", "ash", "Булыжник", "Cobble");
        Add(10, "gravel", "concrete", "Гравий", "Gravel");
        Add(11, "sidewalk", "fog", "Тротуар", "Sidewalk");
        Add(12, "asphalt", "charcoal", "Асфальт", "Asphalt");
        Add(13, "sand", "sand", "Песок", "Sand");
        Add(14, "mud", "soildark", "Грязь", "Mud");
        Add(15, "tallgrass", "leaf", "Высокая трава", "Tall grass");
        Add(16, "flowers", "pink", "Цветы", "Flowers");
        Add(17, "hedge", "mossdark", "Живая изгородь", "Hedge");
        Add(18, "bush", "weed", "Куст", "Bush");
        Add(19, "tree", "bark", "Дерево", "Tree");
        Add(20, "fence", "wood", "Забор", "Fence");
        Add(21, "rail", "tin", "Рельсы", "Rail");
        Add(22, "dock", "wood", "Причал", "Dock");
        Add(23, "rubble", "ash", "Обломки", "Rubble");
        Add(24, "monument", "concrete", "Памятник", "Monument");
        Add(25, "woodfloor", "wood", "Деревянный пол", "Wood floor");
        Add(26, "carpet", "blood", "Ковёр", "Carpet");
        Add(27, "tilefloor", "silver", "Плитка", "Tile floor");
        Add(28, "counter", "woodlight", "Прилавок", "Counter");
        Add(29, "crate", "bark", "Ящик", "Crate");
        Add(30, "bed", "coat", "Кровать", "Bed");
        Add(31, "table", "wood", "Стол", "Table");
        Add(32, "bar", "bark", "Барная стойка", "Bar top");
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
