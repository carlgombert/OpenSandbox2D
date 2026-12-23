namespace OpenSandbox2D.Business;

public enum BusinessActionKind
{
    BuyProject = 0,
    ResolveMessage = 1,
    CollectSafe = 2,
    AcceptJob = 3,
    CancelJob = 4,
    CompleteJob = 5,
    ClaimMoment = 6,
    ToggleAllowVisitors = 7
}

/// <summary>How a job is done: a shift behind the counter (minigame) or an errand around town.</summary>
public enum BusinessJobKind
{
    Shift = 0,
    Errand = 1
}

/// <summary>One physical world prop added or swapped on a shop floor when a project is built.</summary>
public sealed record BusinessWorldProp(
    string MapId,
    float X,
    float Y,
    string PropId,
    bool Solid = true,
    string? SwapTarget = null);

/// <summary>A renovation project for an owned company. Built from the safe (then cash); adds props to the shop floor.</summary>
public sealed record BusinessUpgradeDef(
    string Id,
    string Ticker,
    string NameEn,
    string DescriptionEn,
    int Cost,
    int MinStars,
    IReadOnlyList<BusinessWorldProp> WorldProps);

/// <summary>One reply to a manager's message.</summary>
public sealed record BusinessMemoChoiceDef(
    string Id,
    string LabelEn,
    string OutcomeEn,
    int Cost,
    int MinPrestige,
    int Buzz,
    string? HeadlineEn,
    string? SynergyTicker = null);

/// <summary>A message from the manager asking the owner's opinion. No wrong answers; ignoring it costs nothing.</summary>
public sealed record BusinessMemoDef(
    string Id,
    string? Ticker,
    string? SectorId,
    string SenderNameEn,
    string TitleEn,
    string BodyEn,
    IReadOnlyList<BusinessMemoChoiceDef> Choices);

/// <summary>
/// A job the business offers its owner. Taking it starts a mission (<see cref="MissionId"/>) out in the world;
/// finishing the mission pays <see cref="Pay"/> to the owner's pocket and <see cref="Buzz"/> to the business.
/// </summary>
public sealed record BusinessJobDef(
    string Id,
    string Ticker,
    string MissionId,
    BusinessJobKind Kind,
    string TitleEn,
    string PitchEn,
    string WhereEn,
    int Pay,
    int Buzz,
    int MinStars,
    string Icon);

/// <summary>Something small that happens on the shop camera while the owner is watching. Click it for a little reward.</summary>
public sealed record BusinessMomentDef(
    string Id,
    string TextEn,
    int Buzz,
    int Cash,
    IReadOnlyList<string> Sectors);

/// <summary>Something the business sells, shown on the shop camera and in the counter shift.</summary>
public sealed record BusinessProductDef(string NameEn, string Icon);

/// <summary>Company colours for the owner's software (palette names).</summary>
public sealed record BusinessBrand(string Primary, string Accent, string Paper);

/// <summary>Metadata linking a listed ticker to its office, manager, look and products.</summary>
public sealed record BusinessCompanyDef(
    string Ticker,
    string OfficeMapId,
    string? SourceMapId,
    int DoorTileX,
    int DoorTileY,
    int OfficeSpawnX,
    int OfficeSpawnY,
    int ReturnSpawnX,
    int ReturnSpawnY,
    string? SecondarySourceMapId,
    int SecondaryDoorX,
    int SecondaryDoorY,
    int SecondaryReturnX,
    int SecondaryReturnY,
    string? ManagerNpcId,
    string ManagerNameEn,
    string? ManagerPortrait,
    string ManagerTraitTitleEn,
    string ManagerTraitDescEn,
    double ManagerProfitBonus,
    string OwnerPerkSummaryEn,
    string Venue,
    BusinessBrand Brand,
    IReadOnlyList<BusinessProductDef> Products,
    bool IsRegional = false);

/// <summary>Active partnership unlocked by owning &gt;50% of two linked companies.</summary>
public sealed record ActiveSynergyInfo(
    string Id,
    string TitleEn,
    string DescriptionEn,
    string FromTicker,
    string ToTicker,
    double ProfitBonus,
    double CapExDiscount,
    bool IsHorizontal);

/// <summary>One executive office door that exists only while the player holds &gt;50% of the business.</summary>
public readonly record struct ActiveOfficeDoor(
    string Ticker,
    string SourceMapId,
    int DoorX,
    int DoorY,
    string TargetOfficeMapId,
    int OfficeSpawnX,
    int OfficeSpawnY,
    string LabelEn,
    bool IsRegionalHub);

/// <summary>Result of an owner action. <paramref name="MissionId"/> is set when an accepted job should start its mission.</summary>
public sealed record BusinessActionResult(
    bool Ok,
    string MessageEn,
    int CashDelta = 0,
    int TreasuryDelta = 0,
    string? MissionId = null,
    int BuzzGained = 0);

/// <summary>Live state of one listed company (pure C#).</summary>
public sealed class CompanyOpsState
{
    public string Ticker { get; }
    public int? OwnerPlayerId { get; set; }
    public int ControlSinceDay { get; set; }
    public bool EverOwned { get; set; }

    /// <summary>Lifetime buzz. Stars come from it and never go down.</summary>
    public int Buzz { get; set; }
    /// <summary>Buzz earned since the last earnings day; a busy quarter beats the forecast.</summary>
    public int QuarterBuzz { get; set; }

    /// <summary>Company money: daily profit lands here. The owner collects their share or spends it on projects.</summary>
    public int Treasury { get; set; }
    public int LastProfit { get; set; }
    public int OfficePrestige { get; set; }

    public HashSet<string> BoughtUpgradeIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? ActiveMemoId { get; set; }
    public int MemoArrivedDay { get; set; }
    public int LastMemoDay { get; set; }

    public string? ActiveJobId { get; set; }
    public int JobsDay { get; set; }
    public HashSet<string> JobsDoneToday { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int MomentsDay { get; set; }
    public int MomentsClaimed { get; set; }

    public bool AllowCoopVisitors { get; set; } = true;

    public int ConsecutiveBeats { get; set; }
    public string LastQuarterVerdict { get; set; } = "";
    public int LastPerkClaimDay { get; set; }

    public List<string> RecentLogs { get; } = new();

    public CompanyOpsState(string ticker)
    {
        Ticker = ticker;
    }

    public int Stars => BusinessStars.StarsFor(Buzz);

    public void AddLog(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;
        RecentLogs.Insert(0, line);
        if (RecentLogs.Count > 6)
            RecentLogs.RemoveAt(RecentLogs.Count - 1);
    }

    /// <summary>Starts a new day's job and moment counters when the day has changed.</summary>
    public void RollDay(int day)
    {
        if (JobsDay != day)
        {
            JobsDay = day;
            JobsDoneToday.Clear();
        }
        if (MomentsDay != day)
        {
            MomentsDay = day;
            MomentsClaimed = 0;
        }
    }
}
