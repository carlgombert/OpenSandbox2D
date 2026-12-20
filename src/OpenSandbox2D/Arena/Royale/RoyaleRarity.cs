namespace OpenSandbox2D.Arena;

/// <summary>Battle Royale weapon tiers, grey to gold. Legendary fires the weapon's full listed damage.</summary>
public enum RoyaleRarity
{
    Common = 0,
    Uncommon = 1,
    Rare = 2,
    Epic = 3,
    Legendary = 4
}

public static class RoyaleRarities
{
    public const int Count = 5;

    /// <summary>Damage multiplier on the weapon's listed damage: gold is the full number, each tier down loses 5%.</summary>
    public static float DamageScale(RoyaleRarity r) => r switch
    {
        RoyaleRarity.Common => 0.80f,
        RoyaleRarity.Uncommon => 0.85f,
        RoyaleRarity.Rare => 0.90f,
        RoyaleRarity.Epic => 0.95f,
        _ => 1.00f
    };

    public static string Name(RoyaleRarity r) => r switch
    {
        RoyaleRarity.Common => "Common",
        RoyaleRarity.Uncommon => "Uncommon",
        RoyaleRarity.Rare => "Rare",
        RoyaleRarity.Epic => "Epic",
        _ => "Legendary"
    };

    /// <summary>Palette colour names: grey, green, blue, purple, gold.</summary>
    public static string ColorName(RoyaleRarity r) => r switch
    {
        RoyaleRarity.Common => "silver",
        RoyaleRarity.Uncommon => "signalgreen",
        RoyaleRarity.Rare => "neonblue",
        RoyaleRarity.Epic => "violet",
        _ => "amber"
    };

    /// <summary>Darker partner colour for card gradients and outlines.</summary>
    public static string DarkColorName(RoyaleRarity r) => r switch
    {
        RoyaleRarity.Common => "slate",
        RoyaleRarity.Uncommon => "thicket",
        RoyaleRarity.Rare => "navy",
        RoyaleRarity.Epic => "aubergine",
        _ => "sienna"
    };

    public static RoyaleRarity Clamp(int value) => (RoyaleRarity)Math.Clamp(value, 0, Count - 1);
}
