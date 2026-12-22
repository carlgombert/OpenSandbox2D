namespace OpenSandbox2D.Market;

/// <summary>One position held by a player.</summary>
public sealed class Holding
{
    public string Ticker { get; }
    public int Shares { get; set; }
    public double AvgCost { get; set; }

    public Holding(string ticker, int shares, double avgCost)
    {
        Ticker = ticker.ToUpperInvariant();
        Shares = shares;
        AvgCost = avgCost;
    }

    public double TotalCost => Shares * AvgCost;
}

/// <summary>Per-player stock portfolio: positions, average cost basis, realised P&amp;L and dividends. Pure C#.</summary>
public sealed class Portfolio
{
    public const int MaxTradeHistory = 40;

    private readonly Dictionary<string, Holding> _holdings = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<TradeLogEntry> _trades = new();

    public int PlayerId { get; }
    public double RealisedPnL { get; private set; }
    public double DividendsReceived { get; private set; }
    public IReadOnlyList<TradeLogEntry> Trades => _trades;

    public Portfolio(int playerId)
    {
        PlayerId = playerId;
    }

    public IReadOnlyCollection<Holding> Holdings => _holdings.Values;

    public int SharesOf(string ticker) =>
        _holdings.TryGetValue(ticker, out var h) ? h.Shares : 0;

    public Holding? GetHolding(string ticker) =>
        _holdings.TryGetValue(ticker, out var h) && h.Shares > 0 ? h : null;

    public void RecordBuy(int day, float hour, string ticker, int shares, double fillPrice, int fee)
    {
        if (shares <= 0)
            throw new ArgumentOutOfRangeException(nameof(shares));

        var key = ticker.ToUpperInvariant();
        var totalBuyCost = shares * fillPrice + fee;
        if (_holdings.TryGetValue(key, out var h) && h.Shares > 0)
        {
            var newShares = h.Shares + shares;
            h.AvgCost = (h.TotalCost + totalBuyCost) / newShares;
            h.Shares = newShares;
        }
        else
        {
            _holdings[key] = new Holding(key, shares, totalBuyCost / shares);
        }

        AddTrade(new TradeLogEntry(day, hour, key, true, shares, fillPrice, fee, 0.0));
    }

    public double RecordSell(int day, float hour, string ticker, int shares, double fillPrice, int fee)
    {
        if (shares <= 0)
            throw new ArgumentOutOfRangeException(nameof(shares));

        var key = ticker.ToUpperInvariant();
        if (!_holdings.TryGetValue(key, out var h) || h.Shares < shares)
            throw new InvalidOperationException($"Not enough shares of {key} to sell.");

        var proceeds = shares * fillPrice - fee;
        var basis = shares * h.AvgCost;
        var realised = proceeds - basis;
        RealisedPnL += realised;

        h.Shares -= shares;
        if (h.Shares <= 0)
            _holdings.Remove(key);

        AddTrade(new TradeLogEntry(day, hour, key, false, shares, fillPrice, fee, realised));
        return realised;
    }

    public void RecordDividend(double amount)
    {
        if (amount > 0)
            DividendsReceived += amount;
    }

    public double MarketValue(Func<string, double> priceOf)
    {
        var sum = 0.0;
        foreach (var h in _holdings.Values)
            sum += h.Shares * priceOf(h.Ticker);
        return sum;
    }

    public double TotalCostBasis()
    {
        var sum = 0.0;
        foreach (var h in _holdings.Values)
            sum += h.TotalCost;
        return sum;
    }

    public double UnrealisedPnL(Func<string, double> priceOf) =>
        MarketValue(priceOf) - TotalCostBasis();

    public void Restore(
        double realisedPnL,
        double dividendsReceived,
        IEnumerable<(string Ticker, int Shares, double AvgCost)> holdings,
        IEnumerable<TradeLogEntry>? trades = null)
    {
        _holdings.Clear();
        _trades.Clear();
        RealisedPnL = realisedPnL;
        DividendsReceived = dividendsReceived;
        foreach (var (ticker, shares, avgCost) in holdings)
        {
            if (shares > 0 && !string.IsNullOrWhiteSpace(ticker))
                _holdings[ticker.ToUpperInvariant()] = new Holding(ticker, shares, Math.Max(0, avgCost));
        }

        if (trades is not null)
        {
            foreach (var t in trades.TakeLast(MaxTradeHistory))
                _trades.Add(t);
        }
    }

    private void AddTrade(TradeLogEntry entry)
    {
        _trades.Add(entry);
        if (_trades.Count > MaxTradeHistory)
            _trades.RemoveAt(0);
    }
}
