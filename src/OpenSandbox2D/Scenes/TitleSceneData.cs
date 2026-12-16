using System.Text.Json;

namespace OpenSandbox2D.Scenes;

/// <summary>Where the title art smokes, glows and blinks. Written by tools/artgen/title.py.</summary>
public sealed class TitleSceneData
{
    public List<SmokeSource> Smoke { get; set; } = new();
    public List<GlowSpot> Glows { get; set; } = new();
    public List<BlinkRect> Blink { get; set; } = new();
    public LayerInfo Layers { get; set; } = new();
    public LogoInfo Logo { get; set; } = new();

    public static TitleSceneData LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return new TitleSceneData();
        return JsonSerializer.Deserialize<TitleSceneData>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new TitleSceneData();
    }

    public sealed class SmokeSource
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Rate { get; set; } = 1f;
        public float Size { get; set; } = 2f;
        public string Layer { get; set; } = "station";
        public float Drift { get; set; } = 8f;
    }

    public sealed class GlowSpot
    {
        public float X { get; set; }
        public float Y { get; set; }
        public int R { get; set; } = 16;
        public string Color { get; set; } = "lamplight";
        public float Pulse { get; set; }
        public bool Flicker { get; set; }
        /// <summary>-1: a beam stretching left, 1: right, 0: round.</summary>
        public int Beam { get; set; }
    }

    public sealed class BlinkRect
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public string Color { get; set; } = "void";
        public float Period { get; set; } = 1f;
        public float Duty { get; set; } = 0.5f;
        public string Layer { get; set; } = "station";
        /// <summary>Optional colour for every other row (e.g. a split-flap board's ruling).</summary>
        public string? Stripe { get; set; }
        public int StripePhase { get; set; }
    }

    public sealed class LayerInfo
    {
        public int FarY { get; set; } = 98;
        public int FarX { get; set; } = -20;
        public int StationY { get; set; } = 120;
        public int PlatformY { get; set; } = 226;
    }

    public sealed class LogoInfo
    {
        public int W { get; set; }
        public int H { get; set; }
    }
}
