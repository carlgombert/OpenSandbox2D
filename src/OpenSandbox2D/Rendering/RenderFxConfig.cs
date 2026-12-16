using System.Text.Json;

namespace OpenSandbox2D.Rendering;

/// <summary>Tunables from content/data/render_fx.json. Pure data; no MonoGame types.</summary>
public sealed class RenderFxConfig
{
    public bool Variants { get; set; } = true;
    public bool Decals { get; set; } = true;
    public bool TintNoise { get; set; } = true;
    public bool Shadows { get; set; } = true;
    public bool Lights { get; set; }
    public bool Grade { get; set; }
    public bool Motion { get; set; }

    public float TintFeatureTiles { get; set; } = 8f;
    public float TintMaxDarken { get; set; } = 0.10f;
    public int TintLevels { get; set; } = 3;

    public float SunDirX { get; set; } = 0.8f;
    public float SunDirY { get; set; } = 0.35f;
    public string ShadowColor { get; set; } = "black";
    public float ShadowAlpha { get; set; } = 0.35f;
    public float LengthScale { get; set; } = 1.0f;
    public float Flatten { get; set; } = 0.5f;
    public int WallHeightPx { get; set; } = 32;
    public float Daylight { get; set; } = 1f;

    public Dictionary<string, string[]> VariantAccents { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, int> VariantCounts { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> TerrainVariantKeys { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, DecalTerrainConfig> DecalsByTerrain { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public bool TryGetVariantKey(int terrainId, out string key)
    {
        if (TerrainVariantKeys.TryGetValue(terrainId.ToString(), out key!))
            return true;
        key = "";
        return false;
    }

    public int VariantCountFor(string key) =>
        VariantCounts.TryGetValue(key, out var n) ? Math.Max(0, n) : 0;

    public float EffectiveShadowAlpha =>
        Math.Clamp(ShadowAlpha, 0f, 1f) * Math.Clamp(Daylight, 0f, 1f);

    public void ApplyOverride(string name, bool enabled)
    {
        switch (name.Trim().ToLowerInvariant())
        {
            case "variants": Variants = enabled; break;
            case "decals": Decals = enabled; break;
            case "tint":
            case "tintnoise":
            case "noise": TintNoise = enabled; break;
            case "shadows": Shadows = enabled; break;
            case "lights": Lights = enabled; break;
            case "grade": Grade = enabled; break;
            case "motion": Motion = enabled; break;
            default:
                throw new ArgumentException($"Unknown fx flag '{name}'.");
        }
    }

    public void SetDaylight(float value) => Daylight = Math.Clamp(value, 0f, 1f);

    public static RenderFxConfig LoadDefaults() => new()
    {
        Variants = true,
        Decals = true,
        TintNoise = true,
        Shadows = true,
        Lights = true,
        TintFeatureTiles = 8f,
        TintMaxDarken = 0.10f,
        TintLevels = 3,
        SunDirX = 0.8f,
        SunDirY = 0.35f,
        ShadowColor = "black",
        ShadowAlpha = 0.35f,
        LengthScale = 1.0f,
        Flatten = 0.5f,
        WallHeightPx = 32,
        Daylight = 1f,
        VariantAccents = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["grass"] = new[] { "leaflight", "mossdark", "drygrass", "weed" },
            ["path"] = new[] { "sand", "soil", "ash" },
            ["cobble"] = new[] { "fog", "concrete", "silver" },
            ["dirt"] = new[] { "soildark", "dust", "sand" }
        },
        VariantCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["grass"] = 4,
            ["path"] = 3,
            ["cobble"] = 3,
            ["dirt"] = 3
        },
        TerrainVariantKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["1"] = "grass",
            ["2"] = "path",
            ["8"] = "dirt",
            ["9"] = "cobble"
        },
        DecalsByTerrain = new Dictionary<string, DecalTerrainConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["grass"] = new DecalTerrainConfig(0.14f, new[] { "tuft", "leaf", "litter", "pebble" }),
            ["path"] = new DecalTerrainConfig(0.10f, new[] { "pebble", "crack", "stain", "litter" }),
            ["cobble"] = new DecalTerrainConfig(0.08f, new[] { "crack", "stain", "puddle", "pebble" }),
            ["dirt"] = new DecalTerrainConfig(0.12f, new[] { "pebble", "leaf", "litter", "stain" }),
            ["plaza"] = new DecalTerrainConfig(0.06f, new[] { "crack", "stain", "puddle" }),
            ["sand"] = new DecalTerrainConfig(0.07f, new[] { "pebble", "litter", "stain" })
        }
    };

    public static RenderFxConfig LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return LoadDefaults();

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<RenderFxConfigDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException("render_fx.json deserialized to null.");

        var cfg = LoadDefaults();
        cfg.Variants = dto.Variants ?? cfg.Variants;
        cfg.Decals = dto.Decals ?? cfg.Decals;
        cfg.TintNoise = dto.TintNoise ?? cfg.TintNoise;
        cfg.Shadows = dto.Shadows ?? cfg.Shadows;
        cfg.Lights = dto.Lights ?? cfg.Lights;
        cfg.Grade = dto.Grade ?? cfg.Grade;
        cfg.Motion = dto.Motion ?? cfg.Motion;
        if (dto.TintFeatureTiles is { } ft) cfg.TintFeatureTiles = ft;
        if (dto.TintMaxDarken is { } md) cfg.TintMaxDarken = md;
        if (dto.TintLevels is { } lv) cfg.TintLevels = lv;
        if (dto.SunDir is { Length: >= 2 })
        {
            cfg.SunDirX = dto.SunDir[0];
            cfg.SunDirY = dto.SunDir[1];
        }

        if (!string.IsNullOrWhiteSpace(dto.ShadowColor))
            cfg.ShadowColor = dto.ShadowColor.Trim();
        if (dto.ShadowAlpha is { } sa) cfg.ShadowAlpha = sa;
        if (dto.LengthScale is { } ls) cfg.LengthScale = ls;
        if (dto.Flatten is { } fl) cfg.Flatten = fl;
        if (dto.WallHeightPx is { } wh) cfg.WallHeightPx = wh;
        if (dto.Daylight is { } dl) cfg.Daylight = Math.Clamp(dl, 0f, 1f);

        if (dto.VariantAccents is not null)
        {
            cfg.VariantAccents = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in dto.VariantAccents)
                cfg.VariantAccents[k] = v ?? Array.Empty<string>();
        }

        if (dto.VariantCounts is not null)
        {
            cfg.VariantCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in dto.VariantCounts)
                cfg.VariantCounts[k] = v;
        }

        if (dto.TerrainVariantKeys is not null)
        {
            cfg.TerrainVariantKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in dto.TerrainVariantKeys)
                cfg.TerrainVariantKeys[k] = v;
        }

        if (dto.DecalsByTerrain is not null)
        {
            cfg.DecalsByTerrain = new Dictionary<string, DecalTerrainConfig>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in dto.DecalsByTerrain)
            {
                cfg.DecalsByTerrain[k] = new DecalTerrainConfig(
                    v.Density,
                    v.Ids ?? Array.Empty<string>());
            }
        }

        return cfg;
    }

    private sealed class RenderFxConfigDto
    {
        public bool? Variants { get; set; }
        public bool? Decals { get; set; }
        public bool? TintNoise { get; set; }
        public bool? Shadows { get; set; }
        public bool? Lights { get; set; }
        public bool? Grade { get; set; }
        public bool? Motion { get; set; }
        public float? TintFeatureTiles { get; set; }
        public float? TintMaxDarken { get; set; }
        public int? TintLevels { get; set; }
        public float[]? SunDir { get; set; }
        public string? ShadowColor { get; set; }
        public float? ShadowAlpha { get; set; }
        public float? LengthScale { get; set; }
        public float? Flatten { get; set; }
        public int? WallHeightPx { get; set; }
        public float? Daylight { get; set; }
        public Dictionary<string, string[]>? VariantAccents { get; set; }
        public Dictionary<string, int>? VariantCounts { get; set; }
        public Dictionary<string, string>? TerrainVariantKeys { get; set; }
        public Dictionary<string, DecalTerrainDto>? DecalsByTerrain { get; set; }
    }

    private sealed class DecalTerrainDto
    {
        public float Density { get; set; }
        public string[]? Ids { get; set; }
    }
}

public sealed class DecalTerrainConfig
{
    public float Density { get; }
    public IReadOnlyList<string> Ids { get; }

    public DecalTerrainConfig(float density, IReadOnlyList<string> ids)
    {
        Density = density;
        Ids = ids;
    }
}
