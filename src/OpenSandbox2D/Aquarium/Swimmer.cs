namespace OpenSandbox2D.Aquarium;

/// <summary>Size of a swimmer's sprite in pixels (the sim only needs its extent).</summary>
public readonly record struct SwimmerSize(float Width, float Height);

/// <summary>One animal in a <see cref="TankSim"/>. Position is the sprite centre, in tank pixels.</summary>
public sealed class Swimmer
{
    internal Swimmer(SpeciesDef species, SwimmerSize size, string? name, int order)
    {
        Species = species;
        Width = size.Width;
        Height = size.Height;
        Name = name;
        Order = order;
    }

    public SpeciesDef Species { get; }
    /// <summary>Individual name ("Marta"), or null for an anonymous fish.</summary>
    public string? Name { get; }
    public float Width { get; }
    public float Height { get; }
    /// <summary>Stable draw order inside a layer.</summary>
    public int Order { get; }

    public float X { get; internal set; }
    public float Y { get; internal set; }
    public float Vx { get; internal set; }
    public float Vy { get; internal set; }
    /// <summary>+1 facing right, -1 facing left.</summary>
    public int Facing { get; internal set; } = 1;
    /// <summary>0..1 progress of the last turn (1 = settled). The painter squashes the body mid-turn.</summary>
    public float Turn { get; internal set; } = 1f;
    /// <summary>Tail-beat phase in radians.</summary>
    public float Phase { get; internal set; }
    /// <summary>Seconds of fright left after a tap on the glass.</summary>
    public float Fright { get; internal set; }
    /// <summary>Drifters only: which way the bell points, radians from straight up (+ leans right).</summary>
    public float Heading { get; internal set; }
    /// <summary>Seconds of glow left (crystal jellies light up when disturbed).</summary>
    public float Glow { get; internal set; }

    public float Speed => MathF.Sqrt(Vx * Vx + Vy * Vy);

    /// <summary>"Marta · Humpback whale", or just the species label.</summary>
    public string LabelEn => string.IsNullOrEmpty(Name) ? Species.LabelEn : $"{Name} · {Species.LabelEn}";

    public bool Contains(float x, float y, float pad = 0f) =>
        MathF.Abs(x - X) <= Width / 2f + pad && MathF.Abs(y - Y) <= Height / 2f + pad;

    // --- steering state (internal to the sim)
    internal float TargetX;
    internal float TargetY;
    internal float Pause;
    internal float SpeedScale = 1f;
    internal float Wobble;
    internal School? School;
    internal float SlotAngle;
    internal float SlotRadius;
    internal float SlotStretch = 1f;
    internal Swimmer? Leader;
    internal float HeadingTarget;
}

/// <summary>An invisible wandering point a school keeps station around.</summary>
internal sealed class School
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float TargetX;
    public float TargetY;
    public float Spin;
    public float Speed;
    public float Turn;
    public float BandTop;
    public float BandBottom;
    public float Spread;
    public float Swirl;
    public readonly List<Swimmer> Members = new();
}
