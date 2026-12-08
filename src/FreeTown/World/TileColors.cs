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
        Add(2, "path", "fog", "Тропинка", "Path");
        Add(3, "plaza", "slate", "Площадь", "Plaza");
        Add(4, "building", "brick", "Здание", "Building");
        Add(5, "water", "river", "Вода", "Water");
        Add(6, "wall", "ink", "Стена", "Wall");
        Add(7, "door", "teal", "Дверь", "Door");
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
