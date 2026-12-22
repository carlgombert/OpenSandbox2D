using OpenSandbox2D.Casino;
using OpenSandbox2D.Police;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Ui;

public enum HudMode
{
    None,
    Decorate,
    Shop,
    Blackjack,
    Roulette,
    Slots,
    /// <summary>Pressworks sorting line (draws its own full-screen chrome).</summary>
    Factory,
    Ticket,
    Read,
    Vendor,
    /// <summary>Rod out at a fishing spot; the catch meter is drawn by the world.</summary>
    Fishing,
    /// <summary>Watching an aquarium exhibit (draws its own full-screen chrome).</summary>
    Aquarium,
    /// <summary>Selling caught river fish at the Town Aquarium desk.</summary>
    FishBuyer
}

public enum HudPrompt
{
    None,
    Talk,
    Enter,
    Train,
    Read,
    /// <summary>Next to a casino table.</summary>
    Play,
    Sleep,
    Buy,
    /// <summary>Standing on a fishing spot.</summary>
    Fish,
    /// <summary>Next to a work station (factory sorting line).</summary>
    Work,
    /// <summary>At an aquarium exhibit's glass.</summary>
    Watch,
    /// <summary>A story spot: the target is the whole prompt ("Search shelf six").</summary>
    Use,
    /// <summary>At the aquarium desk once fish buying is unlocked.</summary>
    Sell
}

/// <summary>A key and what it does, shown as a keycap hint.</summary>
public readonly record struct HudHint(string Key, string LabelEn, OpenSandbox2D.Core.MenuVerb? Action = null);

/// <summary>One row of a shop, ticket or decorate list.</summary>
public sealed record HudShopLine
{
    public int Index { get; init; }
    /// <summary>Item id for the icon; empty for rows without one (stations).</summary>
    public string ItemId { get; init; } = "";
    /// <summary>What a click acts on: item id for shops and stalls, station id for tickets.</summary>
    public string Key { get; init; } = "";
    public string NameEn { get; init; } = "";
    public int Price { get; init; }
    public int Owned { get; init; }
    public bool Selected { get; init; }
    /// <summary>Shop extras: grouping, blurb, front-view prop, "2×1 tiles · floor", pieces already placed.</summary>
    public string Category { get; init; } = "";
    public string DescriptionEn { get; init; } = "";
    public string PropId { get; init; } = "";
    public string SizeEn { get; init; } = "";
    public int Placed { get; init; }
    /// <summary>The bag has no room for another one.</summary>
    public bool NoRoom { get; init; }
}

/// <summary>Snapshot of the world for the screen HUD. Inventory and wallet are read live by the HUD.</summary>
public sealed record HudState
{
    public bool Visible { get; init; } = true;
    public int HpCurrent { get; init; }
    public int HpMax { get; init; }
    public bool PlayerBleeding { get; init; }
    /// <summary>Seconds until a downed or dead player gets up; null while alive.</summary>
    public float? RespawnSecondsLeft { get; init; }
    public float RespawnSecondsTotal { get; init; }
    /// <summary>"YOU DIED", or "DOWN" where you are only knocked down.</summary>
    public string? RespawnTitleEn { get; init; }
    public int Wallet { get; init; }
    public string MapId { get; init; } = "";
    public float Hour { get; init; }
    /// <summary>Short calendar date for the clock plaque ("Spring 4"), or null.</summary>
    public string? DateText { get; init; }
    public Season CurrentSeason { get; init; } = Season.Summer;
    /// <summary>Seasonal daylight flag for the sun/moon icon; null falls back to HudFormat.IsNight.</summary>
    public bool? IsDaylight { get; init; }

    public HudPrompt Prompt { get; init; }
    /// <summary>Who or what the prompt is about ("Nina", "Station Square").</summary>
    public string? PromptTarget { get; init; }
    public HudMode Mode { get; init; }
    /// <summary>Context keys for this room (F decorate, G roulette...).</summary>
    public IReadOnlyList<HudHint> Hints { get; init; } = Array.Empty<HudHint>();
    /// <summary>Short status line ("Shop is closed").</summary>
    public string? Notice { get; init; }

    /// <summary>Tracked mission title for the objective plaque, or null when no mission is active.</summary>
    public string? TrackerTitleEn { get; init; }
    /// <summary>The tracked mission's current objective.</summary>
    public string? TrackerObjectiveEn { get; init; }
    /// <summary>Top-centre prompt for the current objective ("AIR THIS PLACE OUT"), or null.</summary>
    public string? ObjectiveCalloutEn { get; init; }
    /// <summary>Seconds the callout stays up after it appears; 0 = until the objective is done.</summary>
    public float ObjectiveCalloutSeconds { get; init; }

    /// <summary>Where the tracked objective's marker stands, in virtual pixels (ground point); null for none.</summary>
    public float? MarkerX { get; init; }
    public float? MarkerY { get; init; }
    /// <summary>How far above the ground point the pin floats (over a head, over a door).</summary>
    public float MarkerLift { get; init; } = 12f;
    public string? MarkerLabelEn { get; init; }

    /// <summary>Furniture in the bag, for the decorate tray.</summary>
    public IReadOnlyList<HudShopLine> DecorLines { get; init; } = Array.Empty<HudShopLine>();
    /// <summary>Piece on the cursor, if any.</summary>
    public string? DecorHeldId { get; init; }
    public bool DecorHeldCanTurn { get; init; }
    /// <summary>True when the held piece was lifted off the floor (storing puts it in the bag).</summary>
    public bool DecorHeldLifted { get; init; }
    /// <summary>Placed piece under the pointer.</summary>
    public string? DecorHoverEn { get; init; }
    /// <summary>Why the held piece cannot go here ("Needs a wall"); null when it can.</summary>
    public string? DecorProblemEn { get; init; }

    public string? ShopTitleEn { get; init; }
    public IReadOnlyList<HudShopLine> ShopLines { get; init; } = Array.Empty<HudShopLine>();


    public string? TicketFromEn { get; init; }
    public int TicketPrice { get; init; }
    public IReadOnlyList<HudShopLine> TicketLines { get; init; } = Array.Empty<HudShopLine>();

    public string? ReadTextEn { get; init; }

    public string? VendorTitleEn { get; init; }
    public string? VendorNoteEn { get; init; }
    public IReadOnlyList<HudShopLine> VendorLines { get; init; } = Array.Empty<HudShopLine>();

    public IReadOnlyList<HudShopLine> FishBuyerLines { get; init; } = Array.Empty<HudShopLine>();

    // Story encounter (bank heist, embankment, alley) HUD snapshot
    public bool EncounterActive { get; init; }
    public string EncounterTitleEn { get; init; } = "";
    public int EncounterLeft { get; init; }
    public string? EncounterNotice { get; init; }
    public bool DrillShown { get; init; }
    public float DrillProgress01 { get; init; }
    public float DrillHeat01 { get; init; }
    public bool DrillSnapped { get; init; }
    public float DrillRefit01 { get; init; }

    // casing a place: suspicion, notes taken, a note being taken (-1 when none)
    public bool CasingActive { get; init; }
    public string CasingTitleEn { get; init; } = "";
    public float CasingSuspicion01 { get; init; }
    public bool CasingSeen { get; init; }
    public int CasingNotesDone { get; init; }
    public int CasingNotesTotal { get; init; }
    public float CasingNoteProgress01 { get; init; } = -1f;
    public string? CasingNotice { get; init; }
    /// <summary>Label for the notes counter ("Notes", "Overheard").</summary>
    public string CasingCounterEn { get; init; } = "Notes";
    /// <summary>Shown under the title while a note is being taken.</summary>
    public string CasingProgressEn { get; init; } = "Taking notes... keep still";

    // Aquarium Defense (#PROTECTPETER) HUD snapshot
    public bool DefenseActive { get; init; }
    public string DefenseHeaderEn { get; init; } = "";
    public int DefenseWave { get; init; }
    public int DefenseWaveCount { get; init; }
    public int DefenseKilled { get; init; }
    public int DefenseTotal { get; init; }
    public float DefenseProgress01 { get; init; }
    public int DefensePeterHp { get; init; }
    public int DefensePeterHpMax { get; init; }
    public float DefensePeterHitFlash { get; init; }
    public string? DefenseBannerNotice { get; init; }

    // Wanted / Militsiya HUD snapshot
    public int WantedStars { get; init; }
    public WantedPhase WantedPhase { get; init; }
    public string WantedTitleEn { get; init; } = "";
    public float WantedEvadeProgress { get; init; }
    public float WantedStarFlash { get; init; }
    public bool WantedLethal { get; init; }
    public bool WitnessReporting { get; init; }
    public float WitnessProgress { get; init; }
    public float ArrestProgress { get; init; }
    public bool CanSurrender { get; init; }
    public bool WantedArmedStandoff { get; init; }
    public int SurrenderFine { get; init; }

    // Unarmed melee & consciousness snapshot
    public float PlayerDazeFraction { get; init; }
    public bool PlayerGroggy { get; init; }
    public bool PlayerUnconscious { get; init; }
    public string? MeleeStatusEn { get; init; }
}
