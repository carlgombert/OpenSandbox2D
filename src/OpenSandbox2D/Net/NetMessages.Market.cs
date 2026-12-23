namespace OpenSandbox2D.Net;

/// <summary>Compact macro factor entry in a LAN market snapshot.</summary>
public readonly record struct MarketFactorNet(string Id, double Value);

/// <summary>Compact stock quote state in a LAN market snapshot.</summary>
public readonly record struct MarketStockNet(
    string Ticker,
    double Price,
    double PrevClose,
    double DayOpen,
    double DayHigh,
    double DayLow,
    double DayVolume,
    double VarianceMult,
    int TotalPlayerShares = 0,
    int ControllingOwnerId = -1);

/// <summary>Compact news item in a LAN market snapshot.</summary>
public sealed record MarketNewsNet(
    int Id,
    int Day,
    float Hour,
    string HeadlineEn,
    string Category,
    string Ticker,
    string SectorId,
    bool IsGameEvent);

/// <summary>Compact holding entry for one guest's own portfolio.</summary>
public readonly record struct MarketHoldingNet(string Ticker, int Shares, double AvgCost);

/// <summary>Host -> guest: authoritative market prices, macro factors, news wire, and that guest's portfolio.</summary>
public sealed record MarketSnapshotMessage(
    double TotalHours,
    double MarketMood,
    IReadOnlyList<MarketFactorNet> Factors,
    IReadOnlyList<MarketStockNet> Stocks,
    IReadOnlyList<MarketNewsNet> News,
    IReadOnlyList<MarketHoldingNet> Holdings,
    double RealisedPnL,
    double DividendsReceived) : NetMessage;

/// <summary>Guest -> host: submit a buy or sell order for authoritative execution.</summary>
public sealed record MarketTradeRequestMessage(
    int NetId,
    string Ticker,
    bool IsBuy,
    int Shares,
    int WalletBalance) : NetMessage;

/// <summary>Host -> guest: outcome of the guest's order (guest applies CashDelta to its wallet).</summary>
public sealed record MarketTradeResultMessage(
    bool Ok,
    string MessageEn,
    string Ticker,
    bool IsBuy,
    int Shares,
    double FillPrice,
    int Fee,
    int CashDelta,
    double RealisedPnL) : NetMessage;

/// <summary>Host -> guest: quarterly dividend credited to a guest shareholder.</summary>
public sealed record MarketDividendMessage(
    string Ticker,
    int Shares,
    int TotalCash) : NetMessage;
