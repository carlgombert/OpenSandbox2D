namespace OpenSandbox2D.Save;

/// <summary>Everything one save slot remembers about a game. Pure C#; serialized as JSON by <see cref="SaveStore"/>.</summary>
public sealed class SaveData
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public DateTime SavedAtUtc { get; set; }
    public double PlaySeconds { get; set; }

    // clock & calendar
    public int Day { get; set; } = 1;
    public float Hour { get; set; } = 7f;
    /// <summary>Day offset added to WorldClock.Day by GameCalendar (0 on legacy saves).</summary>
    public int CalendarOffset { get; set; }

    // where the player stands
    public string MapId { get; set; } = "town_center";
    public int TileX { get; set; }
    public int TileY { get; set; }
    /// <summary>Display name of the map when saved, for the slot card.</summary>
    public string LocationName { get; set; } = "";

    // player
    public int Health { get; set; }
    public int Wallet { get; set; }
    public int SelectedHotbar { get; set; }
    /// <summary>Limbs the player has lost (DismemberedParts arm and leg bits); 0 on older saves.</summary>
    public int SeveredLimbs { get; set; }
    public List<SavedStack> Inventory { get; set; } = new();

    // story
    /// <summary>"story" or "free" (free play). Saves from before modes existed have none and load as free play.</summary>
    public string Mode { get; set; } = "";
    /// <summary>Free play only: whether police are enabled for this save (null on older saves).</summary>
    public bool? PoliceEnabled { get; set; }
    public List<string> Flags { get; set; } = new();
    public Dictionary<string, int> Stats { get; set; } = new();
    public List<string> DeadNpcs { get; set; } = new();

    /// <summary>The player's game stats (Stats/StatsBook) by stat id; empty on saves from before stats existed.</summary>
    public Dictionary<string, double> GameStats { get; set; } = new();

    /// <summary>Player look (haircut, hair colour, outfit, skin ids); null until the wardrobe lands.</summary>
    public SavedAppearance? Appearance { get; set; }

    /// <summary>Small screenshot for the slot card, as palette indices (may be null).</summary>
    public SavedThumbnail? Thumbnail { get; set; }

    /// <summary>Regional stock market state and player portfolios (null on older saves).</summary>
    public OpenSandbox2D.Market.SavedMarketState? Market { get; set; }

    /// <summary>Majority-owned business operations, upgrades, memos, and treasuries (null on older saves).</summary>
    public OpenSandbox2D.Business.SavedBusinessWorldState? Businesses { get; set; }
}

public sealed class SavedStack
{
    public int Slot { get; set; }
    public string Id { get; set; } = "";
    public int Count { get; set; }
}

public sealed class SavedAppearance
{
    public string Haircut { get; set; } = "";
    public string HairColor { get; set; } = "";
    public string Outfit { get; set; } = "";
    public string Skin { get; set; } = "";
    public string Headgear { get; set; } = "none";
}

/// <summary>A palette-index image: two hex digits per pixel, row-major.</summary>
public sealed class SavedThumbnail
{
    public int Width { get; set; }
    public int Height { get; set; }
    public string Indices { get; set; } = "";

    public bool IsValid => Width > 0 && Height > 0 && Indices.Length == Width * Height * 2;

    public int IndexAt(int i) => Convert.ToInt32(Indices.Substring(i * 2, 2), 16);
}
