namespace OpenSandbox2D.Business;

/// <summary>Serializable business ownership state embedded in <see cref="Save.SaveData"/>.</summary>
public sealed class SavedBusinessWorldState
{
    public int LastSteppedDay { get; set; } = 1;
    public ulong RngState { get; set; }
    public string? ActiveRegionalAgendaTicker { get; set; }
    public List<SavedCompanyOpsState> Companies { get; set; } = new();
}

public sealed class SavedCompanyOpsState
{
    public string Ticker { get; set; } = "";
    public int? OwnerPlayerId { get; set; }
    public int ControlSinceDay { get; set; }
    public bool EverOwned { get; set; }
    public int Buzz { get; set; }
    public int QuarterBuzz { get; set; }
    public int Treasury { get; set; }
    public int LastProfit { get; set; }
    public int OfficePrestige { get; set; }
    public List<string> BoughtUpgradeIds { get; set; } = new();
    public string? ActiveMemoId { get; set; }
    public int MemoArrivedDay { get; set; }
    public int LastMemoDay { get; set; }
    public string? ActiveJobId { get; set; }
    public int JobsDay { get; set; }
    public List<string> JobsDoneToday { get; set; } = new();
    public int MomentsDay { get; set; }
    public int MomentsClaimed { get; set; }
    public bool AllowCoopVisitors { get; set; } = true;
    public int ConsecutiveBeats { get; set; }
    public string LastQuarterVerdict { get; set; } = "";
    public int LastPerkClaimDay { get; set; }
    public List<string> RecentLogs { get; set; } = new();
}
