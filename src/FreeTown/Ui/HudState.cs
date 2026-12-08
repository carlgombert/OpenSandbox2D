using FreeTown.Casino;
using FreeTown.Economy;

namespace FreeTown.Ui;

public enum HudMode
{
    None,
    Decorate,
    Shop,
    Blackjack,
    Roulette,
    Slots,
    Ticket,
    Read
}

public enum HudPrompt
{
    None,
    Talk,
    Enter,
    Train,
    Read
}

public sealed class HudShopLine
{
    public int Index { get; init; }
    public string NameRu { get; init; } = "";
    public string NameEn { get; init; } = "";
    public int Price { get; init; }
    public int Owned { get; init; }
    public bool Selected { get; init; }
}

/// <summary>Immutable-ish snapshot of world HUD for screen-space drawing.</summary>
public sealed class HudState
{
    public bool Visible { get; init; } = true;
    public int HpCurrent { get; init; }
    public int HpMax { get; init; }
    public int Wallet { get; init; }
    public string EquippedWeaponId { get; init; } = "pistol";
    public HudPrompt Prompt { get; init; }
    public HudMode Mode { get; init; }
    public string? ModeHint { get; init; }

    public string? DecorItemRu { get; init; }
    public string? DecorItemEn { get; init; }
    public int DecorOwned { get; init; }

    public string? ShopTitleRu { get; init; }
    public string? ShopTitleEn { get; init; }
    public IReadOnlyList<HudShopLine> ShopLines { get; init; } = Array.Empty<HudShopLine>();

    public string? BlackjackDealerLine { get; init; }
    public string? BlackjackPlayerLine { get; init; }
    public string? BlackjackStatus { get; init; }
    public BlackjackPhase BlackjackPhase { get; init; }

    public string? RouletteResultLine { get; init; }
    public string? RouletteStatus { get; init; }
    public RoulettePhase RoulettePhase { get; init; }

    public string? SlotsReelsLine { get; init; }
    public string? SlotsStatus { get; init; }
    public SlotPhase SlotsPhase { get; init; }

    public string? TicketFromRu { get; init; }
    public string? TicketFromEn { get; init; }
    public int TicketPrice { get; init; }
    public IReadOnlyList<HudShopLine> TicketLines { get; init; } = Array.Empty<HudShopLine>();

    public string? ReadTextRu { get; init; }
    public string? ReadTextEn { get; init; }

    public IReadOnlyList<(string Id, int Count)> InventoryEntries { get; init; } =
        Array.Empty<(string, int)>();
}
