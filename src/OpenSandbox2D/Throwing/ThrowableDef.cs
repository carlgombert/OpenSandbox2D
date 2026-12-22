namespace OpenSandbox2D.Throwing;

/// <summary>Where a held or thrown thing came from, which decides what it turns back into when it stops.</summary>
public enum ThrowSource
{
    /// <summary>A map prop (chair, crate, plant pot). Lies loose where it stops; the map restores it on the next visit.</summary>
    Prop,
    /// <summary>An item off the ground (a bottle, a loaf). Becomes a pickup again where it stops.</summary>
    Item,
    /// <summary>A small animal from the map's flock. Lands on its feet and runs.</summary>
    Critter,
    /// <summary>A dead or unconscious person. Stays where they land.</summary>
    Body
}

/// <summary>An item a broken throwable can leave behind (a crate's contents).</summary>
public sealed record ThrowDrop(string ItemId, float Chance, int Count = 1);

/// <summary>
/// One kind of throwable thing (content/data/throwables.json): what it matches (prop ids, item ids, the critter,
/// bodies), how heavy it is, how hard it hits, and whether and how it breaks. Pure data.
/// </summary>
public sealed class ThrowableDef
{
    public string Id { get; init; } = "";
    /// <summary>Map prop ids that are this kind.</summary>
    public IReadOnlyList<string> Props { get; init; } = Array.Empty<string>();
    /// <summary>Item ids that are this kind (a pickup on the ground, or something spawned loose).</summary>
    public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();
    /// <summary>The map's small animals (chickens).</summary>
    public bool Critter { get; init; }
    /// <summary>Dead or unconscious people.</summary>
    public bool Body { get; init; }
    /// <summary>The kind for any item that no other entry names.</summary>
    public bool ItemFallback { get; init; }

    /// <summary>Kilograms. Slows the carrier (<see cref="Economy.CarryLoad.HeldScale"/>) and shortens the throw.</summary>
    public float Weight { get; init; } = 1f;
    /// <summary>Damage of a full-speed hit on a person.</summary>
    public int Damage { get; init; } = 4;
    /// <summary>Shove a struck person gets, px/s.</summary>
    public float Knockback { get; init; } = 60f;
    /// <summary>Seconds a struck person lies flat; 0 = they only flinch.</summary>
    public float Knockdown { get; init; }
    public bool Breaks { get; init; }
    /// <summary>Impact speed (px/s) at or above which it breaks. Ground impacts count at <see cref="ThrowTuning.GroundImpactScale"/>.</summary>
    public float BreakSpeed { get; init; } = 120f;
    /// <summary>Fraction of vertical speed kept on a bounce (0 = dead drop).</summary>
    public float Bounce { get; init; } = 0.3f;
    /// <summary>Palette colour names of the shards when it breaks.</summary>
    public IReadOnlyList<string> Debris { get; init; } = Array.Empty<string>();
    /// <summary>Shards thrown out when it breaks.</summary>
    public int DebrisCount { get; init; } = 10;
    /// <summary>Bigger pieces that stay on the floor a while after it breaks.</summary>
    public int Pieces { get; init; }
    public IReadOnlyList<ThrowDrop> Drops { get; init; } = Array.Empty<ThrowDrop>();
    /// <summary>Sprite drawn for a loose item of this kind; empty = the item's icon (or the prop's art).</summary>
    public string Sprite { get; init; } = "";

    public string LiftSfx { get; init; } = "";
    public string ThrowSfx { get; init; } = "";
    public string HitSfx { get; init; } = "";
    public string LandSfx { get; init; } = "";
    public string BreakSfx { get; init; } = "";

    /// <summary>All sound ids this kind plays (for the content check).</summary>
    public IEnumerable<string> SfxIds =>
        new[] { LiftSfx, ThrowSfx, HitSfx, LandSfx, BreakSfx }.Where(s => s.Length > 0);
}
