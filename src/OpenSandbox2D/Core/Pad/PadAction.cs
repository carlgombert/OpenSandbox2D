namespace OpenSandbox2D.Core.Pad;

/// <summary>A bindable gamepad verb. Each maps onto one or more <see cref="PlayerIntent"/> fields.</summary>
public enum PadAction
{
    // Everywhere
    /// <summary>Interact / accept (Space). In menus it also clicks under the cursor.</summary>
    Confirm,
    /// <summary>Back out of the open table, panel or menu (Esc without opening the pause menu).</summary>
    Cancel,
    /// <summary>Pause menu, or close whatever is open (Esc).</summary>
    Pause,
    /// <summary>Open or close the bag (I).</summary>
    Inventory,
    /// <summary>Player menu on the map tab (M).</summary>
    Map,
    /// <summary>Player menu on the journal tab (J).</summary>
    Journal,

    // On foot (crosshair on screen)
    Fire,
    Reload,
    HotbarPrev,
    HotbarNext,
    /// <summary>Sprint: click once and it holds until the stick returns to centre.</summary>
    Sprint,
    /// <summary>E: surrender, pick up loot; held: open Battle Royale chests.</summary>
    Use,
    QuickMelee,
    /// <summary>Held: Arena scoreboard (Tab).</summary>
    Scoreboard,
    /// <summary>F: decorate at home, open shop or blackjack.</summary>
    Decorate,
    Drop,
    /// <summary>L: Arena loadouts.</summary>
    Loadout,
    /// <summary>X key: Arena killstreak.</summary>
    Killstreak,

    // Menus (cursor on screen)
    /// <summary>Right click: put back, split, undo bet, rotate in decorate mode.</summary>
    Undo,
    /// <summary>Tab: next tab in the player menu.</summary>
    MenuTab,
    /// <summary>Shift-click: move whole stacks between bag and hotbar.</summary>
    QuickMove,
    /// <summary>Delete: remove furniture, clear casino bets.</summary>
    Remove,
    /// <summary>R in decorate mode: rotate; casino: spin / max bet.</summary>
    Rotate,
    Hit,
    Double
}

/// <summary>Whether an action is read while walking around, while a cursor is on screen, or both.</summary>
public enum PadScope
{
    Both,
    Play,
    Cursor
}

public static class PadActions
{
    public static readonly PadAction[] All = Enum.GetValues<PadAction>();

    public static PadScope ScopeOf(PadAction a) => a switch
    {
        PadAction.Confirm or PadAction.Cancel or PadAction.Pause or PadAction.Inventory or PadAction.Map
            or PadAction.Journal => PadScope.Both,
        PadAction.Undo or PadAction.MenuTab or PadAction.QuickMove or PadAction.Remove or PadAction.Rotate
            or PadAction.Hit or PadAction.Double => PadScope.Cursor,
        _ => PadScope.Play
    };

    public static bool Active(PadAction a, PadMode mode) => ScopeOf(a) switch
    {
        PadScope.Both => true,
        PadScope.Play => mode == PadMode.Play,
        _ => mode == PadMode.Cursor
    };

    /// <summary>Short English description for the controls screen.</summary>
    public static string Describe(PadAction a) => a switch
    {
        PadAction.Confirm => "Interact · Accept · Click",
        PadAction.Cancel => "Back · Close",
        PadAction.Pause => "Pause menu",
        PadAction.Inventory => "Bag",
        PadAction.Map => "Map",
        PadAction.Journal => "Journal",
        PadAction.Fire => "Shoot · Attack · Use item",
        PadAction.Reload => "Reload",
        PadAction.HotbarPrev => "Previous hotbar slot",
        PadAction.HotbarNext => "Next hotbar slot",
        PadAction.Sprint => "Sprint",
        PadAction.Use => "Surrender · Pick up · Open chest",
        PadAction.QuickMelee => "Quick melee",
        PadAction.Scoreboard => "Arena scoreboard (hold)",
        PadAction.Decorate => "Decorate · Shop · Blackjack",
        PadAction.Drop => "Drop held item",
        PadAction.Loadout => "Arena loadouts",
        PadAction.Killstreak => "Arena killstreak",
        PadAction.Undo => "Menus: right click · Rotate",
        PadAction.MenuTab => "Menus: next tab",
        PadAction.QuickMove => "Menus: move whole stack (hold)",
        PadAction.Remove => "Menus: remove · Clear bets",
        PadAction.Rotate => "Menus: spin · Max bet",
        PadAction.Hit => "Blackjack: hit",
        PadAction.Double => "Blackjack: double",
        _ => a.ToString()
    };
}

/// <summary>Twin-stick play (left stick walks, right stick aims) or a stick-driven cursor over menus.</summary>
public enum PadMode
{
    Play,
    Cursor
}
