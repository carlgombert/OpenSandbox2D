namespace OpenSandbox2D.Market;

public enum MarketSeason
{
    Spring = 0,
    Summer = 1,
    Autumn = 2,
    Winter = 3
}

/// <summary>One OHLCV bar for daily or intraday price charts.</summary>
public readonly record struct PriceCandle(
    int Day,
    float Hour,
    double Open,
    double High,
    double Low,
    double Close,
    double Volume);

/// <summary>One item on the exchange news wire and bottom ticker.</summary>
public sealed record MarketNewsItem(
    int Id,
    int Day,
    float Hour,
    string HeadlineEn,
    string Category,
    string? Ticker = null,
    string? SectorId = null,
    bool IsGameEvent = false);

/// <summary>Read-only quote view for one listed stock.</summary>
public sealed record StockQuote(
    StockDef Def,
    string SectorNameEn,
    double Price,
    double PrevClose,
    double DayOpen,
    double DayHigh,
    double DayLow,
    double Bid,
    double Ask,
    double SpreadPct,
    double VolMultiplier,
    double DayVolume,
    IReadOnlyList<PriceCandle> DailyCandles,
    IReadOnlyList<PriceCandle> IntradayCandles)
{
    public double DayChange => Price - PrevClose;
    public double DayChangePct => PrevClose > 0.0001 ? (Price - PrevClose) / PrevClose * 100.0 : 0.0;
}

/// <summary>Pre-trade estimate shown in the order ticket before execution.</summary>
public sealed record TradeEstimate(
    string Ticker,
    bool IsBuy,
    int Shares,
    double UnitPrice,
    int GrossAmount,
    int Fee,
    int TotalCostOrProceeds,
    double EstimatedImpactPct,
    bool CanExecute,
    string? ReasonEn);

/// <summary>Result of executing a buy or sell order.</summary>
public sealed record TradeResult(
    bool Ok,
    string MessageEn,
    string Ticker,
    bool IsBuy,
    int Shares,
    double FillPrice,
    int Fee,
    int CashDelta,
    double RealisedPnL);

/// <summary>Pending dividend payout owed to a player wallet (credited locally or via LAN host).</summary>
public readonly record struct DividendPayout(
    int PlayerId,
    string Ticker,
    int Shares,
    int TotalCash);

/// <summary>One completed trade in a player's history.</summary>
public sealed record TradeLogEntry(
    int Day,
    float Hour,
    string Ticker,
    bool IsBuy,
    int Shares,
    double FillPrice,
    int Fee,
    double RealisedPnL);

/// <summary>
/// Operational earnings result supplied by <c>BusinessEngine</c> when a player holds controlling ownership.
/// Replaces blind RNG with real operational performance and optional special shareholder profit distribution.
/// </summary>
public readonly record struct EarningsOverride(
    double SurpriseMove,
    string? CustomHeadlineEn,
    double SpecialDividendTotalPool,
    bool IsBeat,
    bool IsMiss);
