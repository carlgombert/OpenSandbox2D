using System.Text.Json;

namespace FreeTown.Rendering;

/// <summary>
/// Shared game palette. Defaults match the starter set; call <see cref="Load"/> from content/data/palette.json at startup.
/// NPC/dialogue color keys are palette names (e.g. pink, rust, river).
/// </summary>
public static class Palette
{
    private static readonly Dictionary<string, Microsoft.Xna.Framework.Color> ByName =
        new(StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyList<Microsoft.Xna.Framework.Color> _all =
        Array.Empty<Microsoft.Xna.Framework.Color>();

    static Palette() => LoadDefaults();

    public static Microsoft.Xna.Framework.Color Black => Named("black");
    public static Microsoft.Xna.Framework.Color Ink => Named("ink");
    public static Microsoft.Xna.Framework.Color Slate => Named("slate");
    public static Microsoft.Xna.Framework.Color Fog => Named("fog");
    public static Microsoft.Xna.Framework.Color Paper => Named("paper");
    public static Microsoft.Xna.Framework.Color White => Named("white");
    public static Microsoft.Xna.Framework.Color Brick => Named("brick");
    public static Microsoft.Xna.Framework.Color Rust => Named("rust");
    public static Microsoft.Xna.Framework.Color Gold => Named("gold");
    public static Microsoft.Xna.Framework.Color Moss => Named("moss");
    public static Microsoft.Xna.Framework.Color Teal => Named("teal");
    public static Microsoft.Xna.Framework.Color River => Named("river");
    public static Microsoft.Xna.Framework.Color Night => Named("night");
    public static Microsoft.Xna.Framework.Color Sky => Named("sky");
    public static Microsoft.Xna.Framework.Color Pink => Named("pink");
    public static Microsoft.Xna.Framework.Color Danger => Named("danger");

    public static IReadOnlyList<Microsoft.Xna.Framework.Color> All => _all;

    public static IReadOnlyList<string> Names { get; private set; } = Array.Empty<string>();

    public static Microsoft.Xna.Framework.Color Named(string name)
    {
        if (ByName.TryGetValue(name, out var color))
            return color;
        return ByName.TryGetValue("night", out var night)
            ? night
            : new Microsoft.Xna.Framework.Color(32, 40, 72);
    }

    public static bool TryNamed(string name, out Microsoft.Xna.Framework.Color color) =>
        ByName.TryGetValue(name, out color);

    public static void Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Palette not found: {path}", path);

        var json = File.ReadAllText(path);
        var entries = JsonSerializer.Deserialize<List<PaletteEntryDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("palette.json deserialized to null.");

        if (entries.Count == 0)
            throw new InvalidDataException("palette.json is empty.");

        ByName.Clear();
        var order = new List<string>();
        var colors = new List<Microsoft.Xna.Framework.Color>();
        foreach (var e in entries)
        {
            if (string.IsNullOrWhiteSpace(e.Name))
                throw new InvalidDataException("palette.json entry missing name.");
            var key = e.Name.Trim().ToLowerInvariant();
            var color = new Microsoft.Xna.Framework.Color(e.R, e.G, e.B);
            ByName[key] = color;
            order.Add(key);
            colors.Add(color);
        }

        Names = order;
        _all = colors;
    }

    public static void LoadDefaults()
    {
        ByName.Clear();
        void Add(string name, byte r, byte g, byte b) =>
            ByName[name] = new Microsoft.Xna.Framework.Color(r, g, b);

        Add("black", 12, 12, 18);
        Add("ink", 34, 32, 40);
        Add("slate", 74, 78, 88);
        Add("fog", 160, 164, 172);
        Add("paper", 232, 228, 220);
        Add("white", 248, 246, 242);
        Add("brick", 156, 72, 64);
        Add("rust", 196, 112, 64);
        Add("gold", 220, 180, 72);
        Add("moss", 72, 128, 80);
        Add("teal", 56, 120, 128);
        Add("river", 64, 96, 160);
        Add("night", 32, 40, 72);
        Add("sky", 120, 168, 200);
        Add("pink", 200, 120, 144);
        Add("danger", 200, 48, 48);

        Names = ByName.Keys.ToList();
        _all = Names.Select(n => ByName[n]).ToList();
    }

    private sealed class PaletteEntryDto
    {
        public string Name { get; set; } = "";
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
    }
}
