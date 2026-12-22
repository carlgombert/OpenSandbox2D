namespace OpenSandbox2D.Market;

/// <summary>Serializable market + portfolio snapshot persisted inside <see cref="Save.SaveData"/>.</summary>
public sealed class SavedMarketState
{
    public ulong RngState { get; set; }
    public double TotalHours { get; set; }
    public int LastCalendarDay { get; set; }
    public double MarketMood { get; set; }
    public int NextNewsId { get; set; } = 1;
    public Dictionary<string, double> Factors { get; set; } = new();
    public List<SavedStockState> Stocks { get; set; } = new();
    public List<SavedShock> ActiveShocks { get; set; } = new();
    public List<SavedRumour> ActiveRumours { get; set; } = new();
    public List<SavedNewsItem> News { get; set; } = new();
    public List<SavedPortfolio> Portfolios { get; set; } = new();
    public Dictionary<string, double> RuleCooldowns { get; set; } = new();
    public List<string> FiredStoryFlags { get; set; } = new();
    public List<SavedRecovery> Recoveries { get; set; } = new();
    public List<SavedFollowUp> FollowUps { get; set; } = new();
    public Dictionary<string, List<double>> Incidents { get; set; } = new();
    public Dictionary<string, List<double>> RuleFires { get; set; } = new();
}

/// <summary>The temporary part of an in-game event's move, still to come back.</summary>
public sealed class SavedRecovery
{
    public string Ticker { get; set; } = "";
    public double Remaining { get; set; }
    public double HalfLifeHours { get; set; }
}

/// <summary>Follow-up bad news scheduled after an in-game event.</summary>
public sealed class SavedFollowUp
{
    public string Ticker { get; set; } = "";
    public double Move { get; set; }
    public double DueHours { get; set; }
    public double HalfLifeHours { get; set; }
    public double PermanentShare { get; set; }
    public double RecoveryHalfLifeHours { get; set; }
}

public sealed class SavedStockState
{
    public string Ticker { get; set; } = "";
    public double Price { get; set; }
    public double FairValue { get; set; }
    public double VarianceMult { get; set; } = 1.0;
    public double PrevClose { get; set; }
    public double DayOpen { get; set; }
    public double DayHigh { get; set; }
    public double DayLow { get; set; }
    public double DayVolume { get; set; }
    public double PlayerImpact { get; set; }
    public bool HasTradedToday { get; set; }
    /// <summary>Recovery that happened while the exchange was shut; lands as a gap at the next open.</summary>
    public double PendingRecovery { get; set; }
    public List<SavedCandle> DailyCandles { get; set; } = new();
    public List<SavedCandle> IntradayCandles { get; set; } = new();
}

public sealed class SavedCandle
{
    public int Day { get; set; }
    public float Hour { get; set; }
    public double Open { get; set; }
    public double High { get; set; }
    public double Low { get; set; }
    public double Close { get; set; }
    public double Volume { get; set; }
}

public sealed class SavedShock
{
    public string Ticker { get; set; } = "";
    public double RemainingDrift { get; set; }
    public double Overshoot { get; set; }
    public double HalfLifeHours { get; set; }
}

public sealed class SavedRumour
{
    public string TemplateId { get; set; } = "";
    public string Ticker { get; set; } = "";
    public double Move { get; set; }
    public double InitialApplied { get; set; }
    public bool WillConfirm { get; set; }
    public double ResolveAtHours { get; set; }
}

public sealed class SavedNewsItem
{
    public int Id { get; set; }
    public int Day { get; set; }
    public float Hour { get; set; }
    public string HeadlineEn { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Ticker { get; set; }
    public string? SectorId { get; set; }
    public bool IsGameEvent { get; set; }
}

public sealed class SavedPortfolio
{
    public int PlayerId { get; set; }
    public double RealisedPnL { get; set; }
    public double DividendsReceived { get; set; }
    public List<SavedHolding> Holdings { get; set; } = new();
    public List<SavedTradeLog> Trades { get; set; } = new();
}

public sealed class SavedHolding
{
    public string Ticker { get; set; } = "";
    public int Shares { get; set; }
    public double AvgCost { get; set; }
}

public sealed class SavedTradeLog
{
    public int Day { get; set; }
    public float Hour { get; set; }
    public string Ticker { get; set; } = "";
    public bool IsBuy { get; set; }
    public int Shares { get; set; }
    public double FillPrice { get; set; }
    public int Fee { get; set; }
    public double RealisedPnL { get; set; }
}
