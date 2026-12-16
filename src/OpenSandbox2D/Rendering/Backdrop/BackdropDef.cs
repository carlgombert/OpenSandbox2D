using System.Text.Json;

namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>
/// One painted backdrop from content/data/backdrops.json: sky ramps per time of day, stars, moon,
/// clouds, and parallax land layers (far peaks to near treeline). Colors are palette names.
/// Heights are pixels above the map's horizon line.
/// </summary>
public sealed class BackdropDef
{
    public string Id { get; set; } = "";
    /// <summary>Width in pixels after which the land and cloud layers repeat.</summary>
    public int Period { get; set; } = 640;
    public SkyDef Sky { get; set; } = new();
    public StarsDef? Stars { get; set; }
    public MoonDef? Moon { get; set; }
    public CloudsDef? Clouds { get; set; }
    public List<LayerDef> Layers { get; set; } = new();
    /// <summary>Multiply tint for clouds and land through the day (sky ramps carry their own color).</summary>
    public List<TintKey> Tint { get; set; } = new();
    public CrestDef Crest { get; set; } = new();
}

public sealed class SkyDef
{
    /// <summary>Top to horizon.</summary>
    public List<string> Day { get; set; } = new();
    public List<string> Dusk { get; set; } = new();
    public List<string> Night { get; set; } = new();
    /// <summary>Above 1 the deep top colors take more of the sky.</summary>
    public float Curve { get; set; } = 1f;
}

public sealed class StarsDef
{
    public int Count { get; set; } = 80;
    public List<string> Colors { get; set; } = new() { "white" };
    /// <summary>Stars stay above this many pixels over the horizon.</summary>
    public int Floor { get; set; } = 40;
    /// <summary>Share of stars drawn as a small cross.</summary>
    public float Bright { get; set; } = 0.12f;
}

public sealed class MoonDef
{
    /// <summary>0..1 across the view.</summary>
    public float X { get; set; } = 0.72f;
    /// <summary>Pixels below the top of the sky.</summary>
    public int Y { get; set; } = 22;
    public int Radius { get; set; } = 6;
    public string Lit { get; set; } = "moon";
    public string Shade { get; set; } = "mist";
    public string Crater { get; set; } = "fog";
}

public sealed class CloudsDef
{
    public int Count { get; set; } = 6;
    /// <summary>Band below the top of the sky where clouds sit (pixels).</summary>
    public int Top { get; set; } = 6;
    public int Bottom { get; set; } = 60;
    /// <summary>Drift in pixels per real second.</summary>
    public float Speed { get; set; } = 1.5f;
    public float Parallax { get; set; } = 0.04f;
    public string Light { get; set; } = "white";
    public string Body { get; set; } = "cloud";
    public string Shade { get; set; } = "mist";
    public string Underside { get; set; } = "horizon";
}

public sealed class LayerDef
{
    /// <summary>peaks | hills | forest</summary>
    public string Style { get; set; } = "peaks";
    public float Parallax { get; set; } = 0.1f;
    public int Top { get; set; } = 80;
    public int Bottom { get; set; } = 40;
    /// <summary>Major peaks (or hill swells) per period.</summary>
    public int Peaks { get; set; } = 4;
    public float Rough { get; set; } = 0.3f;
    public int Seed { get; set; } = 1;
    /// <summary>Rows above the horizon that fade toward the haze color.</summary>
    public int HazeRows { get; set; } = 0;
    /// <summary>Snow above this height (pixels over the horizon); 0 = none.</summary>
    public int SnowLine { get; set; } = 0;
    /// <summary>Extra darkening at night (0..1): near layers fall darker than the far, sky-lit peaks.</summary>
    public float NightDim { get; set; } = 0f;
    public LayerColors Colors { get; set; } = new();
}

public sealed class LayerColors
{
    public string Deep { get; set; } = "";
    public string Shade { get; set; } = "";
    public string Base { get; set; } = "";
    public string Light { get; set; } = "";
    public string Rim { get; set; } = "";
    public string Haze { get; set; } = "";
    public string Snow { get; set; } = "";
    public string SnowShade { get; set; } = "";
}

public sealed class TintKey
{
    public float Hour { get; set; }
    public float[] Color { get; set; } = { 1f, 1f, 1f };
}

/// <summary>The ground's lip at the horizon: a lit rim, darker grass under it, and tufts against the sky.</summary>
public sealed class CrestDef
{
    public string Tip { get; set; } = "leafbright";
    public string Rim { get; set; } = "meadow";
    public string Under { get; set; } = "mossmid";
    public string Tuft { get; set; } = "leaflight";
}

public sealed class BackdropCatalog
{
    private readonly Dictionary<string, BackdropDef> _defs;

    private BackdropCatalog(Dictionary<string, BackdropDef> defs) => _defs = defs;

    public static BackdropCatalog Empty { get; } = new(new Dictionary<string, BackdropDef>());

    public IReadOnlyDictionary<string, BackdropDef> Defs => _defs;

    public bool TryGet(string id, out BackdropDef def) => _defs.TryGetValue(id, out def!);

    public static BackdropCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return Empty;
        return Parse(File.ReadAllText(path), Path.GetFileName(path));
    }

    public static BackdropCatalog Parse(string json, string sourceName = "backdrops.json")
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, BackdropDef>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException($"{sourceName}: deserialized to null.");

        var defs = new Dictionary<string, BackdropDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, def) in raw)
        {
            def.Id = id;
            if (def.Period < 64)
                throw new InvalidDataException($"{sourceName}: backdrop '{id}' period must be at least 64.");
            if (def.Sky.Day.Count == 0)
                throw new InvalidDataException($"{sourceName}: backdrop '{id}' needs a day sky ramp.");
            foreach (var layer in def.Layers)
            {
                if (layer.Top <= layer.Bottom || layer.Bottom < 0)
                    throw new InvalidDataException($"{sourceName}: backdrop '{id}' layer top must sit above bottom.");
            }

            defs[id] = def;
        }

        return new BackdropCatalog(defs);
    }
}
