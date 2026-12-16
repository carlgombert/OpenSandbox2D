namespace OpenSandbox2D.Aquarium;

/// <summary>How a species moves around its tank.</summary>
public enum SwimStyle
{
    // Cruises the length of the tank and may swim out of view before turning (whales, sharks).
    Patrol,
    // Darts between nearby spots and pauses (reef fish).
    Hover,
    // Keeps a slot around a shared, wandering school centre (sardines, chromis, belugas).
    School,
    // Pulses upward and sinks between beats, carried round the tank by a circling current (jellies).
    Drift
}

/// <summary>How the watch screen draws a species.</summary>
public enum BodyKind
{
    // A side-on sprite bent column by column (fish, sharks, whales).
    Fish,
    // A pulsing bell sprite with trailing tentacles drawn in code.
    Jelly,
    // A comb jelly: a glassy oval with rainbow rows of beating cilia.
    Comb
}

/// <summary>One kind of animal in a tank (content/data/aquarium.json "species").</summary>
public sealed record SpeciesDef(
    string Id,
    string Sprite,
    string LabelEn,
    SwimStyle Style,
    // Cruising speed in pixels per second.
    float Speed,
    // How fast velocity follows the wanted heading (1/s).
    float Turn,
    // Vertical band of the tank this species keeps to, 0 = top, 1 = bottom.
    float BandTop,
    float BandBottom,
    // Draw layer: 0 far (tinted), 1 middle, 2 near.
    int Layer,
    // Up-and-down body wave in pixels at the tail (whale flukes).
    float Bend,
    // Side-to-side tail sweep, as a share of the tail's width (fish and sharks).
    float Sweep,
    // Tail beats per second when cruising.
    float Beat,
    // School radius in pixels.
    float Spread,
    // Angular speed (rad/s) of a swirling school (bait ball); 0 for a plain school.
    float Swirl,
    // Species id this one stays close to (a calf with its mother).
    string? Follow,
    // Optional home spot (tank fractions) and radius in pixels for hover fish.
    float HomeX,
    float HomeY,
    float HomeRadius,
    // Flees from a tap on the glass.
    bool Skittish,
    BodyKind Body = BodyKind.Fish,
    // Lights up when disturbed (crystal jellies flash green).
    bool Glows = false)
{
    public bool HasHome => HomeRadius > 0f;
}

/// <summary>How many of a species live in a tank, and the names of the individuals (optional).</summary>
public sealed record ResidentDef(string Species, int Count, IReadOnlyList<string> Names);

public enum DecorLayer
{
    Back,
    Front
}

/// <summary>A static sprite in the tank; X/Y are tank fractions of its bottom-centre.</summary>
public sealed record DecorDef(string Sprite, float X, float Y, DecorLayer Layer, bool Flip);

/// <summary>The resident octopus of an exhibit, if it has one.</summary>
public sealed record OctopusDef(string LabelEn, string Name, float DenX, float JarX);

/// <summary>One look of garden eel in a colony ("spotted", "splendid") and how many of them.</summary>
public sealed record GardenEelKind(string Look, string LabelEn, int Count);

/// <summary>A colony of garden eels living in burrows in the sand.</summary>
public sealed record GardenEelDef(IReadOnlyList<GardenEelKind> Kinds, IReadOnlyList<string> Names);

/// <summary>The resident electric eel of an exhibit: its name and its strongest discharge.</summary>
public sealed record ElectricEelDef(string LabelEn, string Name, float MaxVolts);

/// <summary>A tank players can stand at and watch.</summary>
public sealed record ExhibitDef(
    string Id,
    // Map prop that opens this exhibit when the player is next to it.
    string Prop,
    // Backdrop style: open_ocean, reef, den, jelly, sand or river.
    string Scene,
    string NameEn,
    string TitleEn,
    string BlurbEn,
    IReadOnlyList<ResidentDef> Residents,
    IReadOnlyList<DecorDef> Decor,
    OctopusDef? Octopus,
    GardenEelDef? GardenEels = null,
    ElectricEelDef? ElectricEel = null);
