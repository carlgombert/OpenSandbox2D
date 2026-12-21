using Microsoft.Xna.Framework;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Seasons;

/// <summary>
/// Palette-only color sets and ramps for seasonal art transforms. Every color comes from <see cref="Palette"/>.
/// Rebuilds automatically if <see cref="Palette.Load"/> reloads the palette.
/// </summary>
public sealed class SeasonPalette
{
    private static SeasonPalette? _cached;
    private static IReadOnlyList<Color>? _cachedPaletteRef;

    public static SeasonPalette Current
    {
        get
        {
            var all = Palette.All;
            if (_cached is not null && ReferenceEquals(_cachedPaletteRef, all))
                return _cached;
            _cached = new SeasonPalette();
            _cachedPaletteRef = all;
            return _cached;
        }
    }

    // Lookup sets for classifying source pixels
    public HashSet<Color> FoliageColors { get; }
    public HashSet<Color> GrassColors { get; }
    public HashSet<Color> BarkColors { get; }
    public HashSet<Color> BirchBarkColors { get; }
    public HashSet<Color> WaterColors { get; }
    public HashSet<Color> SkinColors { get; }

    // Ramps (dark -> light)
    public Color[] SpringGrass { get; }
    public Color[] FallGrass { get; }
    public Color[] WinterSnow { get; }
    public Color[] WinterSnowDeep { get; }
    public Color[] WinterFrozenSoil { get; }
    public Color[] WinterWater { get; }
    public Color[] WinterIceRim { get; }

    public Color[] SpringFoliage { get; }
    public Color[] SpringBirchFoliage { get; }
    public Color[] SpringBlossom { get; }
    public Color[] SpringWildflowers { get; }

    public Color[] FallOak { get; }
    public Color[] FallMaple { get; }
    public Color[] FallBirch { get; }
    public Color[] FallPoplar { get; }
    public Color[] FallGroundLeaves { get; }

    public Color[] OakBark { get; }
    public Color[] BirchBark { get; }
    public Color[] EvergreenSnow { get; }
    public Color[] WinterGarland { get; }

    // Coat & scarf palettes for NPC winter clothing
    public Color[][] WinterCoatRamps { get; }
    public Color[][] WinterScarfRamps { get; }

    private SeasonPalette()
    {
        FoliageColors = Set(
            "canopydark", "canopy", "canopymid", "canopylight",
            "leafdeep", "leafmid", "leaf", "leaflight", "leafbright", "leafyellow",
            "pinedark", "pine", "pinelight",
            "thicket", "hedge", "mossdark", "moss", "mossmid", "mossbright",
            "fern", "ivy", "applegreen", "springleaf", "lawn", "meadow",
            "olive", "sage", "lichen", "weed", "emerald", "jade");

        GrassColors = Set(
            "thicket", "hedge", "mossdark", "mossmid", "moss", "mossbright",
            "lawn", "meadow", "leaf", "leafmid", "leafdeep", "leaflight", "leafbright",
            "springleaf", "applegreen", "fern", "ivy", "weed", "olive", "reed", "drygrass", "sage");

        BarkColors = Set("trunkshadow", "bark", "barkmid", "barklight", "sepia", "wood", "woodmid", "peat", "umber");
        BirchBarkColors = Set("ink", "graphite", "slate", "ash", "fog", "silver", "bone", "ivory");
        WaterColors = Set("abyss", "deepwater", "harbor", "lagoon", "river", "water", "skymid", "waterlight", "neonblue", "foam");
        SkinColors = Set("skindeep", "skinshadow", "skinmid", "skin", "skinpale", "skinfair", "skinwarm", "skintan", "skinolive", "skinbrown", "skindark", "blush", "rosy", "lips");

        SpringGrass = Ramp("mossdark", "mossmid", "fern", "moss", "lawn", "applegreen", "leafbright", "springleaf");
        FallGrass = Ramp("umber", "sepia", "olive", "reed", "drygrass", "khaki", "hay");
        WinterSnow = Ramp("horizon", "mist", "cloud", "ice", "frost", "white");
        WinterSnowDeep = Ramp("coolgrey", "horizon", "mist", "cloud", "ice", "frost", "white");
        WinterFrozenSoil = Ramp("peat", "soildark", "warmgrey", "coolgrey", "mist", "frost");
        WinterWater = Ramp("abyss", "night", "deepwater", "harbor", "slateblue", "coolgrey");
        WinterIceRim = Ramp("waterlight", "horizon", "ice", "frost", "white");

        SpringFoliage = Ramp("mossdark", "fern", "moss", "leafmid", "applegreen", "leafbright", "springleaf");
        SpringBirchFoliage = Ramp("mossmid", "leafmid", "applegreen", "leaflight", "leafbright", "springleaf");
        SpringBlossom = Ramp("mauve", "pink", "blush", "pinklight", "silk", "white");
        SpringWildflowers = Ramp("pinklight", "white", "ivory", "signalyellow", "lavender", "coral");

        FallOak = Ramp("oxblood", "brickdeep", "maroon", "brick", "burntorange", "rust", "amber", "saffron");
        FallMaple = Ramp("oxblood", "burgundy", "crimson", "brick", "burntorange", "coral", "amber");
        FallBirch = Ramp("umber", "golddark", "ochre", "mustard", "gold", "honey", "saffron", "cream");
        FallPoplar = Ramp("peat", "sienna", "cinnamon", "rust", "ochre", "amber", "honey");
        FallGroundLeaves = Ramp("brickdeep", "brick", "burntorange", "rust", "cinnamon", "amber", "gold", "saffron");

        OakBark = Ramp("trunkshadow", "bark", "barkmid", "barklight");
        BirchBark = Ramp("slate", "ash", "fog", "silver", "bone");
        EvergreenSnow = Ramp("horizon", "mist", "ice", "frost", "white");
        WinterGarland = Ramp("pinedark", "pine", "signalred", "gold");

        WinterCoatRamps = new[]
        {
            Ramp("coatdark", "coat", "coatlight"),
            Ramp("navy", "denimdark", "denim"),
            Ramp("oxblood", "burgundy", "maroon"),
            Ramp("trunkshadow", "bark", "barkmid"),
            Ramp("pinedark", "pine", "mossdark"),
            Ramp("soot", "graphite", "slate"),
            Ramp("umber", "sienna", "cinnamon"),
            Ramp("aubergine", "velvet", "mauve")
        };

        WinterScarfRamps = new[]
        {
            Ramp("crimson", "signalred", "coral"),
            Ramp("golddark", "gold", "honey"),
            Ramp("teal", "verdigris", "seafoam"),
            Ramp("linen", "wool", "cream"),
            Ramp("navy", "denim", "denimlight"),
            Ramp("burntorange", "rust", "amber")
        };
    }

    public static Color Step(Color[] ramp, float t)
    {
        if (ramp.Length == 0)
            return Palette.White;
        var idx = Math.Clamp((int)MathF.Round(t * (ramp.Length - 1)), 0, ramp.Length - 1);
        return ramp[idx];
    }

    /// <summary>Maps a pixel's luminance into a target palette ramp.</summary>
    public static Color MapByLuma(Color c, Color[] ramp, float lumaMin = 0.14f, float lumaMax = 0.72f)
    {
        var l = ArtCanvas.Luma(c);
        var t = Math.Clamp((l - lumaMin) / MathF.Max(0.01f, lumaMax - lumaMin), 0f, 1f);
        return Step(ramp, t);
    }

    private static HashSet<Color> Set(params string[] names)
    {
        var set = new HashSet<Color>();
        foreach (var n in names)
            set.Add(Palette.Named(n));
        return set;
    }

    private static Color[] Ramp(params string[] names)
    {
        var arr = new Color[names.Length];
        for (var i = 0; i < names.Length; i++)
            arr[i] = Palette.Named(names[i]);
        return arr;
    }
}
