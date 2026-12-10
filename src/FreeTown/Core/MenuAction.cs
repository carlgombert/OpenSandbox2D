namespace FreeTown.Core;

/// <summary>What a click (or key) in a menu asks the world to do.</summary>
public enum MenuVerb
{
    /// <summary>Close the open shop, stall, ticket window, note or machine.</summary>
    Close,
    /// <summary>Buy item <see cref="MenuAction.Id"/> from the open shop or stall.</summary>
    Buy,
    /// <summary>Buy a ticket to station <see cref="MenuAction.Id"/> and board.</summary>
    Board,
    /// <summary>Decorate: take furniture <see cref="MenuAction.Id"/> from the bag onto the cursor.</summary>
    DecorPick,
    DecorTurn,
    /// <summary>Decorate: put the piece on the cursor back in the bag.</summary>
    DecorStore,
    /// <summary>Enter or leave decorate mode.</summary>
    ToggleDecorate,
    OpenBag,
    /// <summary>Open the player menu on the journal tab.</summary>
    OpenJournal,
    /// <summary>Open the player menu on the map tab.</summary>
    OpenMap,
    /// <summary>Open the wardrobe to change the player's haircut, hair colour, outfit and skin.</summary>
    OpenWardrobe,
    /// <summary>Click on the "[Space] Watch …" prompt: same as pressing the interact key.</summary>
    Interact,
    /// <summary>Voluntarily surrender to nearby militia while wanted.</summary>
    Surrender,
    /// <summary>Sell fish (item id or "all") at the Town Aquarium desk.</summary>
    SellFish
}

public readonly record struct MenuAction(MenuVerb Verb, string? Id = null, int Index = -1);

/// <summary>Result of routing a frame of input through the HUD.</summary>
public readonly record struct MenuResult(MenuAction? Action, bool Consumed)
{
    public static readonly MenuResult None = new(null, false);
    public static MenuResult Eat => new(null, true);
    public static MenuResult Do(MenuAction a) => new(a, true);
}
