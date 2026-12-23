namespace OpenSandbox2D.Market;

/// <summary>
/// Everything the exchange and the regional economy are made of, loaded from content/data/market/*.json by
/// <see cref="MarketDataLoader"/>. Pure data; see docs/economy.md for what the numbers mean.
/// </summary>
public sealed class MarketConfig
{
    public ExchangeRules Exchange { get; init; } = new();
    public IReadOnlyList<FactorDef> Factors { get; init; } = Array.Empty<FactorDef>();
    public IReadOnlyList<SectorDef> Sectors { get; init; } = Array.Empty<SectorDef>();
    public IReadOnlyList<SectorLink> Links { get; init; } = Array.Empty<SectorLink>();
    public IReadOnlyList<StockDef> Stocks { get; init; } = Array.Empty<StockDef>();
    public IReadOnlyList<NewsTemplate> Ambient { get; init; } = Array.Empty<NewsTemplate>();
    public IReadOnlyList<RumourTemplate> Rumours { get; init; } = Array.Empty<RumourTemplate>();
    public IReadOnlyList<GameEventRule> GameEvents { get; init; } = Array.Empty<GameEventRule>();
    public EconomyText Text { get; init; } = new();

    public SectorDef? Sector(string id) =>
        Sectors.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));

    public FactorDef? Factor(string id) =>
        Factors.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));

    public StockDef? Stock(string ticker) =>
        Stocks.FirstOrDefault(s => string.Equals(s.Ticker, ticker, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Opening hours, fees and the knobs of the price model (exchange.json).</summary>
public sealed class ExchangeRules
{
    public string NameEn { get; init; } = "Exchange";
    public float OpenHour { get; init; } = 9f;
    public float CloseHour { get; init; } = 17f;
    /// <summary>Game hours between price ticks. The economy steps on the same grid, open or shut.</summary>
    public double TickHours { get; init; } = 0.25;
    /// <summary>Days of the week (1 = Monday .. 7 = Sunday) the exchange stays shut. Day 1 of a game is a Monday.</summary>
    public IReadOnlyList<int> ClosedWeekdays { get; init; } = new[] { 6, 7 };
    public double FeeRate { get; init; } = 0.01;
    public int MinFee { get; init; } = 1;
    public int HistoryDays { get; init; } = 60;
    public int SeedDays { get; init; } = 40;
    public int MaxNews { get; init; } = 60;
    public int DaysPerSeason { get; init; } = 14;
    public int QuarterDays { get; init; } = 21;
    public int RateMeetingDays { get; init; } = 14;

    // price model
    /// <summary>Share of everyday noise that is lasting (moves fair value) rather than chatter around it.</summary>
    public double PermanentNoise { get; init; } = 0.7;
    /// <summary>GARCH reaction (alpha) and persistence (beta), per tick. Their sum below 1 keeps volatility mean-reverting.</summary>
    public double VolReaction { get; init; } = 0.05;
    public double VolPersistence { get; init; } = 0.93;
    /// <summary>Largest volatility multiple (variance ratio) a stock can reach.</summary>
    public double VolCap { get; init; } = 9;
    /// <summary>Fat-tailed jumps: expected jumps per trading day for a stock of reference liquidity.</summary>
    public double JumpsPerDay { get; init; } = 0.03;
    /// <summary>Jump size in daily volatilities (times a Student-t draw with 3 degrees of freedom).</summary>
    public double JumpScale { get; init; } = 2.5;
    /// <summary>How much the market's recent mood feeds the next move (momentum); 0 turns it off.</summary>
    public double Momentum { get; init; } = 0.08;
    /// <summary>Per-tick decay of the market mood.</summary>
    public double MoodDecay { get; init; } = 0.97;
    /// <summary>Range a news shock's immediate share is drawn from: under 1 drifts on afterwards, over 1 overshoots and fades.</summary>
    public double ReactionMin { get; init; } = 0.45;
    public double ReactionMax { get; init; } = 1.35;

    // liquidity
    /// <summary>Daily turnover ($) at which <see cref="JumpsPerDay"/> and the base spread apply.</summary>
    public double ReferenceTurnover { get; init; } = 20000;
    public double BaseSpread { get; init; } = 0.002;
    public double SpreadPerThinness { get; init; } = 0.03;
    /// <summary>Square-root impact coefficient: impact = k * dailyVol * sqrt(order / turnover).</summary>
    public double ImpactCoefficient { get; init; } = 0.8;
    /// <summary>Hours for half of a trade's price impact to fade.</summary>
    public double ImpactHalfLife { get; init; } = 10;
    /// <summary>Single global multiplier scaling how strongly in-game events move the market.</summary>
    public double GameEventImpactScale { get; init; } = 2.2;
    /// <summary>Share of a single-company shock that flips to its direct competitors (e.g. 0.55 = rival gains 55% of what a damaged business loses).</summary>
    public double CompetitorShift { get; init; } = 0.55;

    // ---- Rebounds after in-game events (see docs/economy.md, "Rebounds")
    /// <summary>Per event type: how much of an in-game event's move is lasting damage, how fast the rest recovers, follow-up odds.</summary>
    public IReadOnlyDictionary<string, EventPersistence> EventPersistence { get; init; } =
        new Dictionary<string, EventPersistence>(StringComparer.OrdinalIgnoreCase);
    /// <summary>Used for event types not listed in <see cref="EventPersistence"/>.</summary>
    public EventPersistence DefaultEventPersistence { get; init; } = new(0.35, 72, 0.08);
    /// <summary>The permanent share is drawn uniformly within ± this of its mean, so some crashes stick and some bounce back fully.</summary>
    public double PermanentShareSpread { get; init; } = 0.12;
    /// <summary>
    /// Earlier bad-news incidents at the same company within this many hours make a new one more lasting; repeats of
    /// a rule with a <see cref="EventPersistence.RepeatFade"/> inside it move the market less.
    /// </summary>
    public double RepeatWindowHours { get; init; } = 96;
    /// <summary>Added to the permanent share for each earlier incident inside <see cref="RepeatWindowHours"/>.</summary>
    public double RepeatPermanentStep { get; init; } = 0.15;
    public double MaxPermanentShare { get; init; } = 0.92;
    /// <summary>Follow-up bad news ("worse than first thought") lands this many hours after the event.</summary>
    public double FollowUpMinHours { get; init; } = 18;
    public double FollowUpMaxHours { get; init; } = 48;
    /// <summary>Size of a follow-up relative to the original move.</summary>
    public double FollowUpScale { get; init; } = 0.45;

    public EventPersistence PersistenceFor(GameEventRule rule)
    {
        var baseline = EventPersistence.TryGetValue(rule.EventType, out var p) ? p : DefaultEventPersistence;
        return new EventPersistence(
            rule.PermanentShare ?? baseline.PermanentShare,
            rule.RecoveryHalfLifeHours ?? baseline.RecoveryHalfLifeHours,
            rule.FollowUpChance ?? baseline.FollowUpChance,
            rule.RepeatFade ?? baseline.RepeatFade);
    }

    public double TradingHoursPerDay => Math.Max(TickHours, CloseHour - OpenHour);
    public int TicksPerDay => Math.Max(1, (int)Math.Round(TradingHoursPerDay / TickHours));
}

/// <summary>
/// How an in-game event's move splits: <see cref="PermanentShare"/> (0..1) is lasting damage to the company's value; the
/// rest is fear, forced selling and disruption that recovers with half-life <see cref="RecoveryHalfLifeHours"/>.
/// <see cref="FollowUpChance"/> is the odds of a smaller second piece of bad news a day or two later.
/// <see cref="RepeatFade"/> (0..1) scales each repeat of the same rule inside the repeat window: routine events
/// (another full match at the Arena) stop being news. 1 = no fade.
/// </summary>
public sealed record EventPersistence(double PermanentShare, double RecoveryHalfLifeHours, double FollowUpChance, double RepeatFade = 1.0);

/// <summary>How a macro factor moves: a log index (energy price, currency) or a level in points (rates, inflation).</summary>
public enum FactorKind
{
    Index,
    Level
}

/// <summary>A piece of the regional economy that every company feels to some degree (energy prices, the currency...).</summary>
public sealed record FactorDef(
    string Id,
    string NameEn,
    FactorKind Kind,
    double Start,
    double Mean,
    double DailyVol,
    double Reversion,
    double JumpsPerDay,
    double JumpMean,
    double JumpVol,
    IReadOnlyDictionary<string, double> SeasonalDrift,
    string UnitEn);

/// <summary>
/// An industry. <see cref="Exposures"/> map factor id to sensitivity: for an index factor, the return per unit of
/// log change; for a level factor, the return per point.
/// </summary>
public sealed record SectorDef(
    string Id,
    string NameEn,
    IReadOnlyDictionary<string, double> Exposures,
    IReadOnlyDictionary<string, double> SeasonalDrift,
    string AboutEn);

/// <summary>Supply-chain tie: a shock to <see cref="From"/> carries <see cref="Weight"/> of itself to <see cref="To"/>.</summary>
public sealed record SectorLink(string From, string To, double Weight, string WhyEn);

/// <summary>One listed company.</summary>
public sealed record StockDef(
    string Ticker,
    string NameEn,
    string SectorId,
    double StartPrice,
    double DailyVol,
    double DailyDrift,
    double MarketBeta,
    double SectorBeta,
    double Reversion,
    double Turnover,
    double DividendYield,
    bool InTown,
    string AboutEn,
    IReadOnlyList<string>? Competitors = null,
    string? ShortNameEn = null,
    string? RivalryNoteEn = null,
    int SharesOutstanding = 1000)
{
    public IReadOnlyList<string> CompetitorTickers => Competitors ?? Array.Empty<string>();
    public string DisplayShortName => string.IsNullOrWhiteSpace(ShortNameEn) ? NameEn : ShortNameEn;
    public int TotalShares => Math.Max(2, SharesOutstanding);
    /// <summary>Strict >50% majority threshold: at most one player can ever hold control.</summary>
    public int MajorityShares => (TotalShares / 2) + 1;
}

/// <summary>Where a shock lands: a ticker, a sector ("all" for every stock), or a macro factor.</summary>
public sealed record ShockTarget(string? Ticker, string? Sector, string? Factor, double Move)
{
    public bool Hits(StockDef stock) =>
        (Ticker is not null && string.Equals(Ticker, stock.Ticker, StringComparison.OrdinalIgnoreCase)) ||
        (Sector is not null && (Sector == "all" || string.Equals(Sector, stock.SectorId, StringComparison.OrdinalIgnoreCase)));
}

/// <summary>Background news rolled on calendar days (contracts, repairs, gas talks). Optional season gate.</summary>
public sealed record NewsTemplate(
    string Id,
    double ChancePerDay,
    IReadOnlyList<ShockTarget> Targets,
    double HalfLifeHours,
    IReadOnlyList<string> HeadlinesEn,
    string? Season);

/// <summary>
/// A rumour: part of the move lands when the talk starts; days later it is confirmed (the rest lands) or denied
/// (the early move reverses and a little more). <c>{name}</c> in the text is the company's name.
/// </summary>
public sealed record RumourTemplate(
    string Id,
    double ChancePerDay,
    double Move,
    double TrueChance,
    IReadOnlyList<string> Sectors,
    string RumourEn,
    string ConfirmEn,
    string DenyEn);

/// <summary>
/// Maps an in-game event (shootout, police crackdown, key NPC death, train ride, casino win/loss, story flag, etc.)
/// to market shocks and plain-language headlines. Optional MapId / SubjectId filters narrow which events match.
/// </summary>
public sealed record GameEventRule(
    string Id,
    string EventType,
    string? MapId,
    string? SubjectId,
    double CooldownHours,
    double HalfLifeHours,
    IReadOnlyList<ShockTarget> Targets,
    IReadOnlyList<string> HeadlinesEn,
    double? PermanentShare = null,
    double? RecoveryHalfLifeHours = null,
    double? FollowUpChance = null,
    double? RepeatFade = null);

/// <summary>Headline templates the model fills in itself (earnings, rate decisions, harvest, seasons, dividends).</summary>
public sealed class EconomyText
{
    public IReadOnlyList<string> EarningsBeat { get; init; } = new[] { "{name} profit beats forecasts" };
    public IReadOnlyList<string> EarningsMiss { get; init; } = new[] { "{name} profit falls short of forecasts" };
    public IReadOnlyList<string> EarningsInline { get; init; } = new[] { "{name} reports results in line with forecasts" };
    public string Dividend { get; init; } = "{name} pays a dividend of {amount} a share";
    public string RateUp { get; init; } = "Central bank raises its rate to {rate}";
    public string RateDown { get; init; } = "Central bank cuts its rate to {rate}";
    public string RateHold { get; init; } = "Central bank holds its rate at {rate}";
    public string HarvestGood { get; init; } = "Harvest comes in well above last year";
    public string HarvestPoor { get; init; } = "Harvest comes in poor; grain and grape buyers pay more";
    public string HarvestAverage { get; init; } = "Harvest comes in about average";
    public IReadOnlyDictionary<string, string> SeasonStart { get; init; } = new Dictionary<string, string>();
    /// <summary>Follow-up bad news after an in-game event. <c>{name}</c> is the company.</summary>
    public IReadOnlyList<string> FollowUp { get; init; } = new[] { "{name} says the damage is worse than first reported" };
}
