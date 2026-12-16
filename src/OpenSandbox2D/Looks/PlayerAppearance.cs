namespace OpenSandbox2D.Looks;

/// <summary>The five things a player can change about how they look.</summary>
public enum LookSlot
{
    Haircut,
    HairColor,
    Outfit,
    Skin,
    Headgear
}

/// <summary>A player's chosen look: one option id per <see cref="LookSlot"/> (ids from player_looks.json).</summary>
public sealed record PlayerAppearance(string Haircut, string HairColor, string Outfit, string Skin, string Headgear = "none")
{
    public string Get(LookSlot slot) => slot switch
    {
        LookSlot.Haircut => Haircut,
        LookSlot.HairColor => HairColor,
        LookSlot.Outfit => Outfit,
        LookSlot.Headgear => Headgear,
        _ => Skin
    };

    public PlayerAppearance With(LookSlot slot, string id) => slot switch
    {
        LookSlot.Haircut => this with { Haircut = id },
        LookSlot.HairColor => this with { HairColor = id },
        LookSlot.Outfit => this with { Outfit = id },
        LookSlot.Headgear => this with { Headgear = id },
        _ => this with { Skin = id }
    };
}
