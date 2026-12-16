using System.Text.Json;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Shared game palette (256 colors). Call <see cref="Load"/> from content/data/palette.json at startup.
/// </summary>
public static class Palette
{
    private static readonly object Gate = new();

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
    public static Microsoft.Xna.Framework.Color Ash => Named("ash");
    public static Microsoft.Xna.Framework.Color Dust => Named("dust");
    public static Microsoft.Xna.Framework.Color Concrete => Named("concrete");
    public static Microsoft.Xna.Framework.Color Soil => Named("soil");
    public static Microsoft.Xna.Framework.Color Leaf => Named("leaf");
    public static Microsoft.Xna.Framework.Color Deepwater => Named("deepwater");
    public static Microsoft.Xna.Framework.Color Skin => Named("skin");
    public static Microsoft.Xna.Framework.Color SkinMid => Named("skinmid");
    public static Microsoft.Xna.Framework.Color SkinShadow => Named("skinshadow");
    public static Microsoft.Xna.Framework.Color Hair => Named("hair");
    public static Microsoft.Xna.Framework.Color HairLight => Named("hairlight");
    public static Microsoft.Xna.Framework.Color Coat => Named("coat");
    public static Microsoft.Xna.Framework.Color Shirt => Named("shirt");
    public static Microsoft.Xna.Framework.Color Denim => Named("denim");
    public static Microsoft.Xna.Framework.Color Cream => Named("cream");
    public static Microsoft.Xna.Framework.Color Blood => Named("blood");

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

        lock (Gate)
        {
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
    }

    public static void LoadDefaults()
    {
        // Keep in sync with content/data/palette.json (256 colors).
        var path = FindPalettePath();
        if (path is not null)
        {
            Load(path);
            return;
        }

        lock (Gate)
        {
            ByName.Clear();
            void Add(string name, byte r, byte g, byte b) =>
                ByName[name] = new Microsoft.Xna.Framework.Color(r, g, b);

            foreach (var (n, r, g, b) in FallbackColors())
                Add(n, r, g, b);

            Names = ByName.Keys.ToList();
            _all = Names.Select(n => ByName[n]).ToList();
        }
    }

    private static string? FindPalettePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "content", "data", "palette.json");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        return null;
    }

    private static IEnumerable<(string n, byte r, byte g, byte b)> FallbackColors()
    {
        yield return ("black", 12, 12, 18);
        yield return ("ink", 34, 32, 40);
        yield return ("charcoal", 48, 46, 52);
        yield return ("slate", 74, 78, 88);
        yield return ("ash", 108, 104, 112);
        yield return ("concrete", 128, 124, 120);
        yield return ("fog", 160, 164, 172);
        yield return ("silver", 196, 198, 204);
        yield return ("paper", 232, 228, 220);
        yield return ("white", 248, 246, 242);
        yield return ("soil", 96, 72, 48);
        yield return ("soildark", 72, 52, 36);
        yield return ("dust", 188, 172, 148);
        yield return ("sand", 212, 192, 152);
        yield return ("cream", 236, 216, 184);
        yield return ("wood", 120, 84, 52);
        yield return ("woodlight", 160, 116, 72);
        yield return ("bark", 68, 48, 36);
        yield return ("brickdark", 112, 48, 44);
        yield return ("brick", 156, 72, 64);
        yield return ("bricklight", 184, 104, 88);
        yield return ("mortar", 168, 156, 148);
        yield return ("rust", 196, 112, 64);
        yield return ("gold", 220, 180, 72);
        yield return ("golddark", 168, 128, 48);
        yield return ("roof", 92, 64, 72);
        yield return ("roofmid", 120, 80, 88);
        yield return ("rooflight", 148, 108, 112);
        yield return ("roofshadow", 64, 44, 52);
        yield return ("tin", 140, 148, 152);
        yield return ("tinlight", 180, 188, 192);
        yield return ("mossdark", 48, 88, 56);
        yield return ("moss", 72, 128, 80);
        yield return ("leaf", 104, 152, 72);
        yield return ("leaflight", 140, 176, 96);
        yield return ("drygrass", 148, 140, 72);
        yield return ("weed", 64, 100, 60);
        yield return ("deepwater", 40, 64, 112);
        yield return ("river", 64, 96, 160);
        yield return ("water", 72, 120, 176);
        yield return ("waterlight", 112, 160, 200);
        yield return ("teal", 56, 120, 128);
        yield return ("night", 32, 40, 72);
        yield return ("sky", 120, 168, 200);
        yield return ("skinpale", 236, 200, 172);
        yield return ("skin", 224, 180, 148);
        yield return ("skinmid", 196, 140, 108);
        yield return ("skinshadow", 148, 96, 72);
        yield return ("skindeep", 112, 72, 52);
        yield return ("blush", 220, 140, 128);
        yield return ("hair", 56, 44, 40);
        yield return ("hairlight", 168, 132, 88);
        yield return ("hairgrey", 140, 136, 140);
        yield return ("hairwhite", 220, 216, 212);
        yield return ("coat", 88, 92, 120);
        yield return ("coatlight", 120, 124, 152);
        yield return ("shirt", 200, 72, 64);
        yield return ("denim", 56, 72, 120);
        yield return ("denimlight", 88, 108, 152);
        yield return ("pink", 200, 120, 144);
        yield return ("pinklight", 224, 160, 176);
        yield return ("danger", 200, 48, 48);
        yield return ("blood", 140, 28, 36);
        yield return ("window", 72, 120, 140);
        yield return ("gunmetal", 56, 56, 64);
        yield return ("pebble", 92, 90, 96);
        yield return ("stone", 120, 118, 124);
        yield return ("stonelight", 148, 146, 152);
        yield return ("warmgrey", 140, 132, 124);
        yield return ("coolgrey", 132, 140, 148);
        yield return ("mud", 84, 60, 40);
        yield return ("clay", 140, 100, 72);
        yield return ("soillight", 120, 92, 60);
        yield return ("ochre", 176, 140, 72);
        yield return ("barkmid", 88, 64, 48);
        yield return ("barklight", 112, 84, 60);
        yield return ("trunkshadow", 44, 32, 24);
        yield return ("woodmid", 140, 100, 64);
        yield return ("plank", 176, 140, 96);
        yield return ("sawdust", 208, 188, 156);
        yield return ("brickmid", 136, 60, 52);
        yield return ("terracotta", 168, 88, 64);
        yield return ("mortardark", 132, 120, 112);
        yield return ("cement", 152, 148, 144);
        yield return ("roofdeep", 52, 36, 44);
        yield return ("copper", 160, 96, 64);
        yield return ("copperlight", 188, 128, 88);
        yield return ("irondark", 60, 64, 72);
        yield return ("iron", 100, 108, 116);
        yield return ("windowdark", 48, 80, 96);
        yield return ("windowlight", 112, 160, 176);
        yield return ("canopydark", 28, 64, 40);
        yield return ("canopy", 40, 96, 56);
        yield return ("canopymid", 56, 112, 64);
        yield return ("canopylight", 88, 140, 80);
        yield return ("leafdeep", 56, 108, 48);
        yield return ("leafmid", 84, 136, 64);
        yield return ("leafbright", 160, 196, 112);
        yield return ("leafyellow", 184, 188, 96);
        yield return ("pine", 36, 76, 52);
        yield return ("pinedark", 24, 56, 40);
        yield return ("pinelight", 72, 120, 80);
        yield return ("olive", 96, 112, 56);
        yield return ("sage", 112, 132, 96);
        yield return ("fern", 48, 120, 72);
        yield return ("applegreen", 128, 168, 72);
        yield return ("mossmid", 60, 108, 68);
        yield return ("mossbright", 96, 148, 88);
        yield return ("hedge", 44, 80, 48);
        yield return ("ivy", 64, 116, 72);
        yield return ("springleaf", 156, 200, 120);
        yield return ("abyss", 24, 40, 72);
        yield return ("seagreen", 40, 100, 96);
        yield return ("foam", 168, 200, 212);
        yield return ("skymid", 96, 148, 188);
        yield return ("skydeep", 64, 112, 160);
        yield return ("cloud", 212, 220, 228);
        yield return ("dusk", 88, 88, 128);
        yield return ("horizon", 148, 180, 200);
        yield return ("skinwarm", 232, 168, 128);
        yield return ("lips", 180, 88, 96);
        yield return ("hairdark", 36, 28, 28);
        yield return ("auburn", 120, 64, 40);
        yield return ("beard", 80, 68, 56);
        yield return ("coatdark", 56, 60, 88);
        yield return ("navy", 40, 52, 96);
        yield return ("crimson", 160, 40, 48);
        yield return ("wine", 112, 36, 56);
        yield return ("void", 8, 8, 12);
        yield return ("soot", 22, 20, 24);
        yield return ("graphite", 40, 42, 48);
        yield return ("gunsmoke", 90, 92, 100);
        yield return ("pavement", 112, 110, 108);
        yield return ("sidewalk", 144, 142, 138);
        yield return ("bleached", 220, 218, 214);
        yield return ("ivory", 244, 240, 232);
        yield return ("bone", 228, 220, 208);
        yield return ("linen", 212, 204, 192);
        yield return ("peat", 56, 40, 28);
        yield return ("umber", 100, 68, 40);
        yield return ("tan", 184, 156, 120);
        yield return ("khaki", 164, 152, 112);
        yield return ("biscuit", 200, 176, 140);
        yield return ("caramel", 168, 116, 72);
        yield return ("cinnamon", 148, 88, 56);
        yield return ("sienna", 132, 76, 48);
        yield return ("sepia", 108, 80, 52);
        yield return ("toast", 176, 132, 88);
        yield return ("plaster", 220, 208, 196);
        yield return ("stucco", 196, 184, 172);
        yield return ("limewash", 236, 228, 212);
        yield return ("cinder", 76, 72, 68);
        yield return ("asphalt", 52, 52, 56);
        yield return ("grout", 156, 148, 140);
        yield return ("brickpale", 200, 132, 112);
        yield return ("brickdeep", 96, 40, 36);
        yield return ("adobe", 176, 116, 84);
        yield return ("claydull", 156, 116, 92);
        yield return ("steel", 120, 128, 136);
        yield return ("steeldark", 72, 78, 88);
        yield return ("steelight", 168, 176, 184);
        yield return ("brass", 176, 148, 72);
        yield return ("brassdark", 132, 108, 48);
        yield return ("bronze", 140, 100, 56);
        yield return ("verdigris", 72, 128, 112);
        yield return ("lead", 88, 92, 96);
        yield return ("chrome", 200, 204, 208);
        yield return ("oxidized", 96, 108, 88);
        yield return ("slateblue", 72, 84, 112);
        yield return ("slategreen", 68, 92, 84);
        yield return ("burgundy", 96, 32, 48);
        yield return ("maroon", 120, 40, 48);
        yield return ("oxblood", 88, 24, 32);
        yield return ("mustard", 188, 160, 56);
        yield return ("amber", 208, 148, 48);
        yield return ("honey", 216, 172, 80);
        yield return ("saffron", 228, 168, 64);
        yield return ("burntorange", 188, 96, 48);
        yield return ("lawn", 72, 140, 64);
        yield return ("meadow", 120, 164, 88);
        yield return ("chartreuse", 168, 196, 72);
        yield return ("mint", 128, 184, 148);
        yield return ("jade", 56, 132, 108);
        yield return ("emerald", 40, 120, 88);
        yield return ("thicket", 32, 68, 44);
        yield return ("reed", 132, 148, 84);
        yield return ("hay", 196, 180, 108);
        yield return ("lichen", 140, 164, 112);
        yield return ("lagoon", 48, 112, 132);
        yield return ("harbor", 56, 88, 120);
        yield return ("ice", 188, 212, 224);
        yield return ("frost", 220, 232, 236);
        yield return ("mist", 184, 192, 200);
        yield return ("smog", 148, 148, 152);
        yield return ("storm", 60, 72, 96);
        yield return ("twilight", 72, 64, 104);
        yield return ("dawn", 220, 180, 160);
        yield return ("sunset", 212, 120, 88);
        yield return ("afterglow", 232, 148, 112);
        yield return ("moon", 200, 208, 220);
        yield return ("skinfair", 244, 216, 192);
        yield return ("skintan", 188, 140, 100);
        yield return ("skinolive", 168, 128, 96);
        yield return ("skinbrown", 128, 88, 64);
        yield return ("skindark", 84, 56, 40);
        yield return ("rosy", 228, 164, 152);
        yield return ("ginger", 176, 96, 56);
        yield return ("blonde", 220, 188, 120);
        yield return ("platinum", 232, 228, 220);
        yield return ("raven", 28, 24, 32);
        yield return ("indigo", 48, 56, 120);
        yield return ("periwinkle", 120, 132, 184);
        yield return ("violet", 112, 72, 140);
        yield return ("lavender", 168, 148, 188);
        yield return ("magenta", 176, 64, 120);
        yield return ("fuchsia", 200, 88, 148);
        yield return ("coral", 216, 120, 104);
        yield return ("salmon", 224, 148, 128);
        yield return ("peach", 236, 184, 152);
        yield return ("apricot", 228, 164, 112);
        yield return ("signalred", 216, 56, 56);
        yield return ("signalyellow", 232, 200, 64);
        yield return ("signalgreen", 64, 168, 88);
        yield return ("neonblue", 72, 140, 200);
        yield return ("neoncyan", 72, 188, 196);
        yield return ("neonpink", 220, 96, 160);
        yield return ("neongreen", 96, 204, 112);
        yield return ("lamplight", 240, 200, 120);
        yield return ("lamport", 188, 140, 72);
        yield return ("fluorescent", 184, 220, 120);
        yield return ("wool", 176, 168, 160);
        yield return ("felt", 148, 120, 112);
        yield return ("denimmid", 72, 88, 136);
        yield return ("denimdark", 40, 52, 88);
        yield return ("canvas", 188, 172, 140);
        yield return ("burlap", 156, 132, 96);
        yield return ("velvet", 88, 40, 64);
        yield return ("silk", 232, 220, 228);
        yield return ("corduroy", 120, 88, 64);
        yield return ("plaidred", 168, 56, 56);
        yield return ("trashbag", 36, 40, 36);
        yield return ("plastic", 168, 184, 176);
        yield return ("rubber", 48, 44, 40);
        yield return ("tire", 28, 28, 32);
        yield return ("cigarette", 196, 180, 148);
        yield return ("ashtray", 108, 104, 96);
        yield return ("poster", 220, 72, 72);
        yield return ("graffiti", 72, 168, 140);
        yield return ("chalk", 228, 228, 232);
        yield return ("crayon", 64, 112, 176);
        yield return ("coal", 16, 16, 20);
        yield return ("putty", 180, 172, 160);
        yield return ("mauve", 140, 112, 128);
        yield return ("aubergine", 72, 40, 64);
        yield return ("turquoise", 56, 152, 148);
        yield return ("seafoam", 144, 196, 180);
    }

    private sealed class PaletteEntryDto
    {
        public string Name { get; set; } = "";
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
    }
}
