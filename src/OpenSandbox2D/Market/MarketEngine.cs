using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Market;

/// <summary>
/// Pure C# host-authoritative regional stock market simulation.
/// Seeded and deterministic for tests; advances on WorldClock time; holds per-player portfolios.
/// </summary>
public sealed class MarketEngine
{
    public const double MinStockPrice = 0.50;
    public const double MaxStockPrice = 50000.0;
    private const int MaxIntradayCandles = 40;

    private sealed class StockState
    {
        public StockDef Def { get; }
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
        /// <summary>Event recovery accrued while the exchange was shut; added to the price at the next open.</summary>
        public double PendingRecovery { get; set; }
        public List<PriceCandle> DailyCandles { get; } = new();
        public List<PriceCandle> IntradayCandles { get; } = new();

        public StockState(StockDef def)
        {
            Def = def;
            Price = def.StartPrice;
            FairValue = def.StartPrice;
            PrevClose = def.StartPrice;
            DayOpen = def.StartPrice;
            DayHigh = def.StartPrice;
            DayLow = def.StartPrice;
        }
    }

    private sealed class ActiveShock
    {
        public string Ticker { get; init; } = "";
        public double RemainingDrift { get; set; }
        public double Overshoot { get; set; }
        public double HalfLifeHours { get; init; } = 24.0;
    }

    /// <summary>The temporary part of an in-game event's move: fair value and price drift back by it.</summary>
    private sealed class ActiveRecovery
    {
        public string Ticker { get; init; } = "";
        public double Remaining { get; set; }
        public double HalfLifeHours { get; init; } = 72.0;
    }

    private sealed class PendingFollowUp
    {
        public string Ticker { get; init; } = "";
        public double Move { get; init; }
        public double DueHours { get; init; }
        public double HalfLifeHours { get; init; }
        public double PermanentShare { get; init; }
        public double RecoveryHalfLifeHours { get; init; }
    }

    private sealed class ActiveRumour
    {
        public string TemplateId { get; init; } = "";
        public string Ticker { get; init; } = "";
        public double Move { get; init; }
        public double InitialApplied { get; init; }
        public bool WillConfirm { get; init; }
        public double ResolveAtHours { get; init; }
    }

    private readonly MarketConfig _config;
    private readonly MarketRng _rng;
    private readonly Dictionary<string, double> _factors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StockState> _stocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<StockState> _stockOrder = new();
    private readonly Dictionary<string, SectorDef> _sectors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<SectorLink>> _linksFrom = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ActiveShock> _shocks = new();
    private readonly List<ActiveRecovery> _recoveries = new();
    private readonly List<PendingFollowUp> _followUps = new();
    /// <summary>Hours at which in-game events hit each ticker (pruned to the repeat window).</summary>
    private readonly Dictionary<string, List<double>> _incidents = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Hours at which each rule fired (pruned to the repeat window), for <see cref="EventPersistence.RepeatFade"/>.</summary>
    private readonly Dictionary<string, List<double>> _ruleFires = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ActiveRumour> _rumours = new();
    private readonly List<MarketNewsItem> _news = new();
    private readonly Dictionary<int, Portfolio> _portfolios = new();
    private readonly Dictionary<string, double> _ruleCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _firedStoryFlags = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DividendPayout> _pendingDividends = new();
    private readonly Dictionary<string, int> _netTotalPlayerShares = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _netControllingOwner = new(StringComparer.OrdinalIgnoreCase);
    private bool _isNetworkMirror;

    private double _totalHours;
    private int _lastCalendarDay;
    private double _marketMood;
    private int _nextNewsId = 1;
    private bool _suppressNews;

    /// <summary>Fired on the host when a trade changes who holds strict &gt;50% control of a ticker (ticker, prevOwnerId, newOwnerId).</summary>
    public event Action<string, int?, int?>? MajorityOwnerChanged;

    /// <summary>Optional operational daily drift bonus/drag supplied by BusinessEngine (clamped to ±0.4%/day).</summary>
    public Func<string, double>? ExtraDailyDrift { get; set; }

    /// <summary>Optional quarterly earnings override supplied by BusinessEngine for majority-owned companies.</summary>
    public Func<string, int, double, EarningsOverride?>? OnCompanyEarnings { get; set; }

    public MarketConfig Config => _config;
    public double TotalHours => _totalHours;
    public int CurrentDay => Math.Max(1, (int)Math.Floor(_totalHours / 24.0) + 1);
    public float CurrentHour => (float)NormalizeHour(_totalHours);
    public int Weekday => WeekdayFor(CurrentDay);
    public MarketSeason CurrentSeason => SeasonFor(CurrentDay);
    public bool IsOpen => IsMarketOpenAt(CurrentDay, CurrentHour);
    public double MarketMood => _marketMood;
    public IReadOnlyList<MarketNewsItem> News => _news;

    public MarketEngine(MarketConfig config, ulong seed, bool seedHistory = true, int startDay = 1, float startHour = 8f)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _rng = new MarketRng(seed);

        foreach (var f in config.Factors)
            _factors[f.Id] = f.Start;
        foreach (var s in config.Sectors)
            _sectors[s.Id] = s;
        foreach (var link in config.Links)
        {
            if (!_linksFrom.TryGetValue(link.From, out var list))
            {
                list = new List<SectorLink>();
                _linksFrom[link.From] = list;
            }
            list.Add(link);
        }

        foreach (var st in config.Stocks)
        {
            var state = new StockState(st);
            _stocks[st.Ticker] = state;
            _stockOrder.Add(state);
        }

        if (seedHistory && config.Exchange.SeedDays > 0)
        {
            SeedHistoricalData(startDay, startHour);
        }
        else
        {
            _totalHours = ToTotalHours(startDay, startHour);
            _lastCalendarDay = startDay;
        }
    }

    // ------------------------------------------------------------------ time & calendar helpers

    public static double ToTotalHours(int day, float hour) =>
        (day - 1) * 24.0 + Math.Clamp(hour, 0f, 23.9999f);

    public static int WeekdayFor(int day) => (((day - 1) % 7) + 7) % 7 + 1;

    public static string WeekdayName(int weekday) => weekday switch
    {
        1 => "Mon",
        2 => "Tue",
        3 => "Wed",
        4 => "Thu",
        5 => "Fri",
        6 => "Sat",
        _ => "Sun"
    };

    /// <summary>
    /// The game calendar's season for a clock day, when one is attached (in game it is the Seasons calendar, so the
    /// market and the world agree). Returns null to fall back to <see cref="ExchangeConfig.DaysPerSeason"/>.
    /// </summary>
    public Func<int, MarketSeason?>? SeasonSource { get; set; }

    public MarketSeason SeasonFor(int day)
    {
        if (SeasonSource?.Invoke(day) is { } fromCalendar)
            return fromCalendar;
        var daysPerSeason = Math.Max(1, _config.Exchange.DaysPerSeason);
        var idx = Math.Floor((day - 1) / (double)daysPerSeason);
        var mod = (((int)idx % 4) + 4) % 4;
        return (MarketSeason)mod;
    }

    public static string SeasonKey(MarketSeason season) => season switch
    {
        MarketSeason.Spring => "spring",
        MarketSeason.Summer => "summer",
        MarketSeason.Autumn => "autumn",
        _ => "winter"
    };

    public static string SeasonName(MarketSeason season) => season switch
    {
        MarketSeason.Spring => "Spring",
        MarketSeason.Summer => "Summer",
        MarketSeason.Autumn => "Autumn",
        _ => "Winter"
    };

    public bool IsMarketOpenAt(int day, float hour)
    {
        var wd = WeekdayFor(day);
        if (_config.Exchange.ClosedWeekdays.Contains(wd))
            return false;
        return hour >= _config.Exchange.OpenHour && hour < _config.Exchange.CloseHour;
    }

    public double GetFactor(string factorId) =>
        _factors.TryGetValue(factorId, out var val) ? val : 0.0;

    public IReadOnlyDictionary<string, double> Factors => _factors;

    public Portfolio GetPortfolio(int playerId)
    {
        if (!_portfolios.TryGetValue(playerId, out var p))
        {
            p = new Portfolio(playerId);
            _portfolios[playerId] = p;
        }
        return p;
    }

    public IReadOnlyList<DividendPayout> DrainPendingDividends()
    {
        if (_pendingDividends.Count == 0)
            return Array.Empty<DividendPayout>();
        var copy = _pendingDividends.ToArray();
        _pendingDividends.Clear();
        return copy;
    }

    public double GetPrice(string ticker) =>
        _stocks.TryGetValue(ticker, out var st) ? st.Price : 0.0;

    public int TotalSharesOf(string ticker) =>
        _stocks.TryGetValue(ticker, out var st) ? st.Def.TotalShares : 1000;

    public int MajorityThreshold(string ticker) =>
        _stocks.TryGetValue(ticker, out var st) ? st.Def.MajorityShares : 501;

    public int TotalPlayerShares(string ticker)
    {
        if (!_stocks.TryGetValue(ticker, out var st))
            return 0;
        if (_isNetworkMirror && _netTotalPlayerShares.TryGetValue(st.Def.Ticker, out var netTotal))
            return Math.Clamp(netTotal, 0, st.Def.TotalShares);
        var sum = 0;
        foreach (var p in _portfolios.Values)
            sum += p.SharesOf(st.Def.Ticker);
        return sum;
    }

    public int AvailableFloat(string ticker) =>
        Math.Max(0, TotalSharesOf(ticker) - TotalPlayerShares(ticker));

    public double OwnershipPct(int playerId, string ticker)
    {
        if (!_stocks.TryGetValue(ticker, out var st))
            return 0.0;
        return GetPortfolio(playerId).SharesOf(st.Def.Ticker) / (double)st.Def.TotalShares * 100.0;
    }

    public int? ControllingOwnerOf(string ticker)
    {
        if (!_stocks.TryGetValue(ticker, out var st))
            return null;
        if (_isNetworkMirror && _netControllingOwner.TryGetValue(st.Def.Ticker, out var netOwner))
            return netOwner >= 0 ? netOwner : null;
        var threshold = st.Def.MajorityShares;
        foreach (var p in _portfolios.Values)
        {
            if (p.SharesOf(st.Def.Ticker) >= threshold)
                return p.PlayerId;
        }
        return null;
    }

    public bool IsMajorityOwner(int playerId, string ticker) =>
        ControllingOwnerOf(ticker) == playerId;

    public int SharesNeededForMajority(int playerId, string ticker) =>
        Math.Max(0, MajorityThreshold(ticker) - GetPortfolio(playerId).SharesOf(ticker));

    public double MarketCap(string ticker) =>
        _stocks.TryGetValue(ticker, out var st) ? st.Price * st.Def.TotalShares : 0.0;

    public int DaysUntilNextEarnings(string ticker)
    {
        var idx = _stockOrder.FindIndex(s => string.Equals(s.Def.Ticker, ticker, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            return 0;
        var qDays = Math.Max(4, _config.Exchange.QuarterDays);
        var targetSlot = idx % qDays;
        var curSlot = (((CurrentDay - 1) % qDays) + qDays) % qDays;
        var diff = (targetSlot - curSlot + qDays) % qDays;
        return diff == 0 ? qDays : diff;
    }

    public void PostCustomHeadline(string headlineEn, string category, string? ticker = null, string? sectorId = null, bool isGameEvent = false)
    {
        if (string.IsNullOrWhiteSpace(headlineEn))
            return;
        var sec = sectorId;
        if (sec is null && ticker is not null && _stocks.TryGetValue(ticker, out var st))
            sec = st.Def.SectorId;
        AddNews(CurrentDay, CurrentHour, headlineEn, category, ticker, sec, isGameEvent);
    }

    public void ApplyExternalFairValueNudge(string ticker, double logDelta)
    {
        if (!_stocks.TryGetValue(ticker, out var st) || Math.Abs(logDelta) < 1e-5)
            return;
        InjectStockShock(st, Math.Clamp(logDelta, -0.12, 0.12), 48.0, permanentShare: 1.0);
    }

    public StockQuote? GetQuote(string ticker) =>
        _stocks.TryGetValue(ticker, out var st) ? BuildQuote(st) : null;

    /// <summary>Direct competitor quotes for a given ticker (as defined in stocks.json).</summary>
    public IReadOnlyList<StockQuote> GetCompetitors(string ticker)
    {
        if (!_stocks.TryGetValue(ticker, out var st) || st.Def.CompetitorTickers.Count == 0)
            return Array.Empty<StockQuote>();

        var list = new List<StockQuote>(st.Def.CompetitorTickers.Count);
        foreach (var c in st.Def.CompetitorTickers)
        {
            if (_stocks.TryGetValue(c, out var comp))
                list.Add(BuildQuote(comp));
        }
        return list;
    }

    public IReadOnlyList<StockQuote> GetAllQuotes()
    {
        var list = new List<StockQuote>(_stockOrder.Count);
        foreach (var st in _stockOrder)
            list.Add(BuildQuote(st));
        return list;
    }

    /// <summary>Average index level (100 = initial start prices equal-weighted).</summary>
    public double CompositeIndex()
    {
        if (_stockOrder.Count == 0)
            return 100.0;
        var sum = 0.0;
        foreach (var st in _stockOrder)
            sum += st.Price / st.Def.StartPrice;
        return 100.0 * sum / _stockOrder.Count;
    }

    /// <summary>Average daily percentage change across all listed stocks.</summary>
    public double CompositeChangePct()
    {
        if (_stockOrder.Count == 0)
            return 0.0;
        var sum = 0.0;
        foreach (var st in _stockOrder)
            sum += st.PrevClose > 0.0001 ? (st.Price - st.PrevClose) / st.PrevClose * 100.0 : 0.0;
        return sum / _stockOrder.Count;
    }

    // ------------------------------------------------------------------ simulation stepping

    /// <summary>
    /// Advances the market to the given game day and hour. Backward jumps are ignored.
    /// </summary>
    public void AdvanceTo(int day, float hour)
    {
        var target = ToTotalHours(Math.Max(1, day), hour);
        if (target <= _totalHours)
            return;

        var step = _config.Exchange.TickHours;
        var safety = 0;
        const int maxTicksPerCall = 12000;
        while (_totalHours + step <= target + 1e-9 && safety++ < maxTicksPerCall)
        {
            StepTick(_totalHours + step);
        }

        // If target is well beyond safety cap, snap clock cursor cleanly
        if (_totalHours + step < target)
            _totalHours = target;
    }

    private void SeedHistoricalData(int startDay, float startHour)
    {
        var seedDays = _config.Exchange.SeedDays;
        var targetHours = ToTotalHours(startDay, startHour);
        _totalHours = targetHours - seedDays * 24.0;
        _lastCalendarDay = (int)Math.Floor(_totalHours / 24.0) + 1;

        var step = _config.Exchange.TickHours;
        // Keep only the last few days of seeded news so the wire starts fresh and believable
        var newsCutoff = targetHours - 5.0 * 24.0;
        while (_totalHours + step <= targetHours + 1e-9)
        {
            _suppressNews = _totalHours < newsCutoff;
            StepTick(_totalHours + step);
        }

        _suppressNews = false;
        // Clamp seeded news timestamps to Day 1 so UI never displays negative days
        for (var i = 0; i < _news.Count; i++)
        {
            if (_news[i].Day < 1)
                _news[i] = _news[i] with { Day = 1, Hour = Math.Clamp(_news[i].Hour, 0f, startHour) };
        }
    }

    private void StepTick(double nextTotalHours)
    {
        var dtHours = Math.Max(1e-6, nextTotalHours - _totalHours);
        _totalHours = nextTotalHours;

        var day = (int)Math.Floor(_totalHours / 24.0) + 1;
        var hour = (float)NormalizeHour(_totalHours);
        var season = SeasonFor(day);
        var seasonKey = SeasonKey(season);
        var isOpen = IsMarketOpenAt(day, hour);

        if (day > _lastCalendarDay)
        {
            OnNewCalendarDay(_lastCalendarDay, day, season, seasonKey);
            _lastCalendarDay = day;
        }

        // 1) Resolve matured rumours and due follow-up news
        ResolveRumours(day, hour);
        ResolveFollowUps(day, hour);

        // 2) Step macro factors (runs 24/7)
        var factorDeltas = StepFactors(dtHours, seasonKey);

        // 3) Compute market-wide & sector shocks
        var dtDayFrac = dtHours / _config.Exchange.TradingHoursPerDay;
        var sqrtDt = Math.Sqrt(dtDayFrac);
        var marketZ = _rng.NextNormal();

        var sectorNoise = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var sec in _config.Sectors)
            sectorNoise[sec.Id] = _rng.NextNormal();

        // Apply supply-chain contagion between sector noises (subtle tick-level correlation)
        var propagatedSectorNoise = new Dictionary<string, double>(sectorNoise, StringComparer.OrdinalIgnoreCase);
        foreach (var link in _config.Links)
        {
            if (sectorNoise.TryGetValue(link.From, out var fromZ) && propagatedSectorNoise.ContainsKey(link.To))
                propagatedSectorNoise[link.To] += fromZ * link.Weight * 0.25;
        }

        // 4) Decay shocks into per-stock fair-value/price pushes
        var shockPricePush = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        for (var i = _shocks.Count - 1; i >= 0; i--)
        {
            var sh = _shocks[i];
            var decay = 1.0 - Math.Pow(0.5, dtHours / Math.Max(0.5, sh.HalfLifeHours));
            var driftStep = sh.RemainingDrift * decay;
            var overshootFade = sh.Overshoot * decay;
            sh.RemainingDrift -= driftStep;
            sh.Overshoot -= overshootFade;

            var net = driftStep - overshootFade;
            shockPricePush[sh.Ticker] = shockPricePush.GetValueOrDefault(sh.Ticker) + net;

            if (Math.Abs(sh.RemainingDrift) < 1e-5 && Math.Abs(sh.Overshoot) < 1e-5)
                _shocks.RemoveAt(i);
        }

        // 4b) Event recoveries: fair value always drifts back; the price follows while open, else at the next open
        var recoveryPush = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        for (var i = _recoveries.Count - 1; i >= 0; i--)
        {
            var rc = _recoveries[i];
            var step = rc.Remaining * (1.0 - Math.Pow(0.5, dtHours / Math.Max(1.0, rc.HalfLifeHours)));
            rc.Remaining -= step;
            if (_stocks.TryGetValue(rc.Ticker, out var rst))
            {
                rst.FairValue = ClampPrice(rst.FairValue * Math.Exp(step));
                if (isOpen)
                    recoveryPush[rc.Ticker] = recoveryPush.GetValueOrDefault(rc.Ticker) + step;
                else
                    rst.PendingRecovery += step;
            }

            if (Math.Abs(rc.Remaining) < 1e-5)
                _recoveries.RemoveAt(i);
        }

        // 5) Step each stock
        var rules = _config.Exchange;
        var sumReturn = 0.0;
        foreach (var st in _stockOrder)
        {
            var def = st.Def;
            var sec = _sectors[def.SectorId];

            // Macro exposure -> fair value
            var macroLogMove = 0.0;
            foreach (var (fId, beta) in sec.Exposures)
            {
                if (factorDeltas.TryGetValue(fId, out var fDelta))
                    macroLogMove += beta * fDelta;
            }

            var secSeasonal = sec.SeasonalDrift.TryGetValue(seasonKey, out var sd) ? sd : 0.0;
            var extraDrift = ExtraDailyDrift is not null ? Math.Clamp(ExtraDailyDrift(def.Ticker), -0.004, 0.004) : 0.0;
            var driftStep = (def.DailyDrift + secSeasonal + extraDrift) * (dtHours / 24.0);

            // Fair value absorbs macro + drift + shock drift continuously (even after hours)
            var fairReturn = macroLogMove + driftStep;
            var shockPush = shockPricePush.GetValueOrDefault(def.Ticker);

            if (!isOpen)
            {
                // Off-hours: fair value moves with macro & news; traded price stays frozen until bell
                st.FairValue = ClampPrice(st.FairValue * Math.Exp(fairReturn + shockPush * 0.5));
                // Decay player impact gradually overnight
                var impactDecay = Math.Pow(0.5, dtHours / Math.Max(0.5, rules.ImpactHalfLife));
                st.PlayerImpact *= impactDecay;
                continue;
            }

            // Market is open: full price tick
            var vol = def.DailyVol * Math.Sqrt(Math.Max(0.25, st.VarianceMult));
            var idioZ = _rng.NextNormal();
            var secZ = propagatedSectorNoise.GetValueOrDefault(def.SectorId);

            // Combine market, sector, and idiosyncratic shocks (normalized variance)
            var combinedZ = 0.35 * def.MarketBeta * marketZ + 0.40 * def.SectorBeta * secZ + 0.72 * idioZ;
            var noiseReturn = vol * sqrtDt * combinedZ;

            // Fat-tailed rare jumps (smaller/thinner stocks jump more often)
            var liquidityRatio = Math.Sqrt(Math.Clamp(rules.ReferenceTurnover / Math.Max(500.0, def.Turnover), 0.3, 8.0));
            var jumpProb = rules.JumpsPerDay * liquidityRatio * dtDayFrac;
            var jumpReturn = 0.0;
            if (_rng.NextDouble() < jumpProb)
                jumpReturn = rules.JumpScale * def.DailyVol * _rng.NextStudentT(3) * 0.45;

            // Fair value update (permanent share of noise + jump + macro + drift)
            var perm = rules.PermanentNoise;
            st.FairValue = ClampPrice(st.FairValue * Math.Exp(fairReturn + perm * noiseReturn + 0.65 * jumpReturn));

            // Mean reversion toward fair value + momentum + transitory noise + decaying shock
            var logGap = Math.Log(st.FairValue / Math.Max(MinStockPrice, st.Price));
            var reversionStep = def.Reversion * dtDayFrac * logGap;
            var momentumStep = rules.Momentum * _marketMood * def.MarketBeta * dtDayFrac;

            // Decay temporary player price impact back out of price
            var prevImpact = st.PlayerImpact;
            var impactKeep = Math.Pow(0.5, dtHours / Math.Max(0.5, rules.ImpactHalfLife));
            st.PlayerImpact = prevImpact * impactKeep;
            var impactFadeDelta = st.PlayerImpact - prevImpact;

            var totalLogReturn =
                fairReturn +
                noiseReturn +
                jumpReturn +
                reversionStep +
                momentumStep +
                shockPush +
                recoveryPush.GetValueOrDefault(def.Ticker) +
                st.PendingRecovery +
                impactFadeDelta;
            st.PendingRecovery = 0.0;

            // Clamp single-tick move so prices stay believable
            totalLogReturn = Math.Clamp(totalLogReturn, -0.22, 0.22);

            var openPrice = st.Price;
            var nextPrice = ClampPrice(st.Price * Math.Exp(totalLogReturn));
            st.Price = nextPrice;

            // GARCH(1,1) volatility update
            var stdShock = (totalLogReturn / Math.Max(1e-4, def.DailyVol * sqrtDt));
            var garchBase = Math.Max(0.01, 1.0 - rules.VolReaction - rules.VolPersistence);
            var nextVar = garchBase + rules.VolReaction * Math.Min(25.0, stdShock * stdShock) + rules.VolPersistence * st.VarianceMult;
            st.VarianceMult = Math.Clamp(nextVar, 0.35, rules.VolCap);

            // Intraday & daily OHLCV tracking
            var tickVol = def.Turnover * dtDayFrac * (0.65 + 0.7 * _rng.NextDouble()) * (1.0 + Math.Abs(totalLogReturn) * 18.0);
            if (!st.HasTradedToday)
            {
                st.HasTradedToday = true;
                st.DayOpen = nextPrice;
                st.DayHigh = nextPrice;
                st.DayLow = nextPrice;
                st.DayVolume = tickVol;
                st.IntradayCandles.Clear();
            }
            else
            {
                st.DayHigh = Math.Max(st.DayHigh, nextPrice);
                st.DayLow = Math.Min(st.DayLow, nextPrice);
                st.DayVolume += tickVol;
            }

            var barHigh = Math.Max(openPrice, nextPrice) * (1.0 + 0.0015 * _rng.NextDouble());
            var barLow = Math.Min(openPrice, nextPrice) * (1.0 - 0.0015 * _rng.NextDouble());
            st.IntradayCandles.Add(new PriceCandle(day, hour, openPrice, barHigh, Math.Max(MinStockPrice, barLow), nextPrice, tickVol));
            if (st.IntradayCandles.Count > MaxIntradayCandles)
                st.IntradayCandles.RemoveAt(0);

            sumReturn += totalLogReturn;
        }

        if (isOpen && _stockOrder.Count > 0)
        {
            var avgReturn = sumReturn / _stockOrder.Count;
            _marketMood = Math.Clamp(_marketMood * rules.MoodDecay + avgReturn * 6.0, -1.5, 1.5);
        }
        else
        {
            _marketMood *= Math.Pow(rules.MoodDecay, 0.25);
        }
    }

    private void OnNewCalendarDay(int previousDay, int newDay, MarketSeason newSeason, string seasonKey)
    {
        // Close out daily candles from previous trading day
        foreach (var st in _stockOrder)
        {
            if (st.HasTradedToday)
            {
                st.DailyCandles.Add(new PriceCandle(
                    previousDay,
                    _config.Exchange.CloseHour,
                    st.DayOpen,
                    st.DayHigh,
                    st.DayLow,
                    st.Price,
                    st.DayVolume));
                if (st.DailyCandles.Count > _config.Exchange.HistoryDays)
                    st.DailyCandles.RemoveAt(0);

                st.PrevClose = st.Price;
                st.HasTradedToday = false;
                st.DayVolume = 0;
            }
        }

        // Season start headline
        var prevSeason = SeasonFor(previousDay);
        if (newSeason != prevSeason && _config.Text.SeasonStart.TryGetValue(seasonKey, out var seasonLine))
            AddNews(newDay, 8f, seasonLine, "macro", null, null, false);

        // Mid-autumn harvest report
        var daysPerSeason = Math.Max(1, _config.Exchange.DaysPerSeason);
        var dayInSeason = (((newDay - 1) % daysPerSeason) + daysPerSeason) % daysPerSeason;
        if (newSeason == MarketSeason.Autumn && dayInSeason == daysPerSeason / 2)
            RunHarvestReport(newDay);

        // Scheduled central bank rate meeting
        if (newDay > 0 && newDay % Math.Max(2, _config.Exchange.RateMeetingDays) == 0)
            RunRateMeeting(newDay);

        // Staggered quarterly earnings & dividend payouts
        var qDays = Math.Max(4, _config.Exchange.QuarterDays);
        var qSlot = (((newDay - 1) % qDays) + qDays) % qDays;
        for (var i = 0; i < _stockOrder.Count; i++)
        {
            if (i % qDays == qSlot && newDay > 1)
                RunEarningsAndDividend(_stockOrder[i], newDay);
        }

        // Roll ambient regional news
        foreach (var tpl in _config.Ambient)
        {
            if (tpl.Season is not null && !string.Equals(tpl.Season, seasonKey, StringComparison.OrdinalIgnoreCase))
                continue;
            if (_rng.NextDouble() < tpl.ChancePerDay)
            {
                ApplyShockTargets(tpl.Targets, tpl.HalfLifeHours, 1.0, applySupplyChain: true);
                if (tpl.HeadlinesEn.Count > 0)
                {
                    var headline = tpl.HeadlinesEn[_rng.NextInt(tpl.HeadlinesEn.Count)];
                    var first = tpl.Targets.FirstOrDefault();
                    AddNews(newDay, 8.5f, headline, "regional", first?.Ticker, first?.Sector, false);
                }
            }
        }

        // Roll market rumours (cap concurrent rumours to keep ticker readable)
        if (_rumours.Count < 2)
        {
            foreach (var r in _config.Rumours)
            {
                if (_rumours.Count >= 2)
                    break;
                if (_rng.NextDouble() < r.ChancePerDay)
                    LaunchRumour(r, newDay);
            }
        }
    }

    private Dictionary<string, double> StepFactors(double dtHours, string seasonKey)
    {
        var deltas = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var dtDays = dtHours / 24.0;
        var sqrtDt = Math.Sqrt(dtDays);

        foreach (var f in _config.Factors)
        {
            var cur = _factors[f.Id];
            var seasonal = f.SeasonalDrift.TryGetValue(seasonKey, out var s) ? s : 0.0;

            if (f.Kind == FactorKind.Index)
            {
                var logCur = Math.Log(Math.Max(1.0, cur));
                var logMean = Math.Log(Math.Max(1.0, f.Mean));
                var dLog = f.Reversion * (logMean - logCur) * dtDays + seasonal * dtDays + f.DailyVol * sqrtDt * _rng.NextNormal();
                if (f.JumpsPerDay > 0 && _rng.NextDouble() < f.JumpsPerDay * dtDays)
                    dLog += f.JumpMean + f.JumpVol * _rng.NextNormal();
                var next = Math.Clamp(cur * Math.Exp(dLog), f.Mean * 0.45, f.Mean * 2.2);
                deltas[f.Id] = Math.Log(next / Math.Max(1.0, cur));
                _factors[f.Id] = next;
            }
            else
            {
                var dLevel = f.Reversion * (f.Mean - cur) * dtDays + seasonal * dtDays + f.DailyVol * sqrtDt * _rng.NextNormal();
                if (f.JumpsPerDay > 0 && _rng.NextDouble() < f.JumpsPerDay * dtDays)
                    dLevel += f.JumpMean + f.JumpVol * _rng.NextNormal();
                var next = Math.Clamp(cur + dLevel, 0.5, 35.0);
                deltas[f.Id] = next - cur;
                _factors[f.Id] = next;
            }
        }

        return deltas;
    }

    private void RunHarvestReport(int day)
    {
        var roll = _rng.NextDouble();
        if (roll < 0.32)
        {
            var targets = new[]
            {
                new ShockTarget(null, "agriculture", null, 0.06),
                new ShockTarget(null, "spirits", null, 0.045),
                new ShockTarget(null, "logistics", null, 0.025)
            };
            ApplyShockTargets(targets, 60.0, 1.0, applySupplyChain: true);
            AddNews(day, 8.5f, _config.Text.HarvestGood, "macro", null, "agriculture", false);
        }
        else if (roll < 0.64)
        {
            var targets = new[]
            {
                new ShockTarget(null, "agriculture", null, -0.055),
                new ShockTarget(null, "spirits", null, -0.04),
                new ShockTarget(null, "logistics", null, -0.02)
            };
            ApplyShockTargets(targets, 60.0, 1.0, applySupplyChain: true);
            AddNews(day, 8.5f, _config.Text.HarvestPoor, "macro", null, "agriculture", false);
        }
        else
        {
            AddNews(day, 8.5f, _config.Text.HarvestAverage, "macro", null, "agriculture", false);
        }
    }

    private void RunRateMeeting(int day)
    {
        if (!_factors.TryGetValue("base_rate", out var rate))
            return;

        var infl = GetFactor("inflation");
        var inflMean = _config.Factor("inflation")?.Mean ?? 6.5;
        var fx = GetFactor("fx_rate");
        var fxMean = _config.Factor("fx_rate")?.Mean ?? 100.0;

        var pressure = (infl - inflMean) * 0.45 + (fx - fxMean) * 0.04 + _rng.NextNormal() * 0.25;
        var step = 0.0;
        if (pressure > 0.45)
            step = pressure > 1.1 ? 0.50 : 0.25;
        else if (pressure < -0.45)
            step = pressure < -1.1 ? -0.50 : -0.25;

        var nextRate = Math.Clamp(Math.Round((rate + step) * 4.0) / 4.0, 2.0, 22.0);
        var actualDelta = nextRate - rate;
        _factors["base_rate"] = nextRate;

        if (Math.Abs(actualDelta) > 1e-6)
        {
            // Apply policy-rate shock immediately across sector rate exposures
            foreach (var st in _stockOrder)
            {
                var sec = _sectors[st.Def.SectorId];
                if (sec.Exposures.TryGetValue("base_rate", out var beta) && Math.Abs(beta) > 1e-6)
                    InjectStockShock(st, beta * actualDelta * 2.2, 48.0);
            }

            var tpl = actualDelta > 0 ? _config.Text.RateUp : _config.Text.RateDown;
            AddNews(day, 9.0f, tpl.Replace("{rate}", $"{nextRate:0.00}%"), "macro", null, "banking", false);
        }
        else
        {
            AddNews(day, 9.0f, _config.Text.RateHold.Replace("{rate}", $"{nextRate:0.00}%"), "macro", null, "banking", false);
        }
    }

    private void RunEarningsAndDividend(StockState st, int day)
    {
        var specialDividendPool = 0.0;
        if (!_suppressNews && OnCompanyEarnings?.Invoke(st.Def.Ticker, day, st.Price * st.Def.TotalShares) is { } ov)
        {
            var move = Math.Clamp(ov.SurpriseMove, -0.09, 0.09);
            if (Math.Abs(move) >= 0.005)
                InjectStockShock(st, move, 48.0);
            var headline = !string.IsNullOrWhiteSpace(ov.CustomHeadlineEn)
                ? ov.CustomHeadlineEn
                : ov.IsBeat
                    ? _config.Text.EarningsBeat[_rng.NextInt(_config.Text.EarningsBeat.Count)].Replace("{name}", st.Def.NameEn)
                    : ov.IsMiss
                        ? _config.Text.EarningsMiss[_rng.NextInt(_config.Text.EarningsMiss.Count)].Replace("{name}", st.Def.NameEn)
                        : _config.Text.EarningsInline[_rng.NextInt(_config.Text.EarningsInline.Count)].Replace("{name}", st.Def.NameEn);
            AddNews(day, 8.75f, headline, "earnings", st.Def.Ticker, st.Def.SectorId, false);
            specialDividendPool = Math.Max(0.0, ov.SpecialDividendTotalPool);
        }
        else
        {
            var surprise = _rng.NextNormal();
            if (surprise > 0.75)
            {
                var move = Math.Clamp(0.03 + 0.025 * (surprise - 0.75), 0.03, 0.09);
                InjectStockShock(st, move, 48.0);
                var list = _config.Text.EarningsBeat;
                var headline = list[_rng.NextInt(list.Count)].Replace("{name}", st.Def.NameEn);
                AddNews(day, 8.75f, headline, "earnings", st.Def.Ticker, st.Def.SectorId, false);
            }
            else if (surprise < -0.75)
            {
                var move = Math.Clamp(-0.03 + 0.025 * (surprise + 0.75), -0.09, -0.03);
                InjectStockShock(st, move, 48.0);
                var list = _config.Text.EarningsMiss;
                var headline = list[_rng.NextInt(list.Count)].Replace("{name}", st.Def.NameEn);
                AddNews(day, 8.75f, headline, "earnings", st.Def.Ticker, st.Def.SectorId, false);
            }
            else if (_rng.NextDouble() < 0.35)
            {
                var list = _config.Text.EarningsInline;
                var headline = list[_rng.NextInt(list.Count)].Replace("{name}", st.Def.NameEn);
                AddNews(day, 8.75f, headline, "earnings", st.Def.Ticker, st.Def.SectorId, false);
            }
        }

        // Quarterly dividend payout to shareholders (base yield + any majority-declared special distribution)
        if ((st.Def.DividendYield > 0 || specialDividendPool > 0) && !_suppressNews)
        {
            var perShare = st.Price * (st.Def.DividendYield / 4.0) + (specialDividendPool / st.Def.TotalShares);
            var anyPaid = false;
            foreach (var p in _portfolios.Values)
            {
                var shares = p.SharesOf(st.Def.Ticker);
                if (shares <= 0)
                    continue;
                var totalCash = (int)Math.Round(shares * perShare);
                if (totalCash <= 0)
                    continue;
                p.RecordDividend(totalCash);
                _pendingDividends.Add(new DividendPayout(p.PlayerId, st.Def.Ticker, shares, totalCash));
                anyPaid = true;
            }

            if (anyPaid)
            {
                var msg = _config.Text.Dividend
                    .Replace("{name}", st.Def.NameEn)
                    .Replace("{amount}", $"${perShare:0.00}");
                AddNews(day, 9.0f, msg, "dividend", st.Def.Ticker, st.Def.SectorId, false);
            }
        }
    }

    private void LaunchRumour(RumourTemplate tpl, int day)
    {
        var candidates = _stockOrder
            .Where(s => (tpl.Sectors.Count == 0 || tpl.Sectors.Contains(s.Def.SectorId, StringComparer.OrdinalIgnoreCase)) &&
                        !_rumours.Any(a => string.Equals(a.Ticker, s.Def.Ticker, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (candidates.Count == 0)
            return;

        var chosen = candidates[_rng.NextInt(candidates.Count)];
        var initial = tpl.Move * 0.45;
        InjectStockShock(chosen, initial, 24.0);

        var willConfirm = _rng.NextDouble() < tpl.TrueChance;
        var delayHours = _rng.NextRange(30.0, 72.0);
        _rumours.Add(new ActiveRumour
        {
            TemplateId = tpl.Id,
            Ticker = chosen.Def.Ticker,
            Move = tpl.Move,
            InitialApplied = initial,
            WillConfirm = willConfirm,
            ResolveAtHours = _totalHours + delayHours
        });

        var text = tpl.RumourEn.Replace("{name}", chosen.Def.NameEn);
        AddNews(day, 10.0f, text, "rumour", chosen.Def.Ticker, chosen.Def.SectorId, false);
    }

    private void ResolveRumours(int day, float hour)
    {
        for (var i = _rumours.Count - 1; i >= 0; i--)
        {
            var r = _rumours[i];
            if (_totalHours < r.ResolveAtHours)
                continue;

            _rumours.RemoveAt(i);
            if (!_stocks.TryGetValue(r.Ticker, out var st))
                continue;
            var tpl = _config.Rumours.FirstOrDefault(x => string.Equals(x.Id, r.TemplateId, StringComparison.OrdinalIgnoreCase));

            if (r.WillConfirm)
            {
                var rest = r.Move - r.InitialApplied;
                InjectStockShock(st, rest, 36.0);
                if (tpl is not null && !string.IsNullOrWhiteSpace(tpl.ConfirmEn))
                    AddNews(day, hour, tpl.ConfirmEn.Replace("{name}", st.Def.NameEn), "rumour", st.Def.Ticker, st.Def.SectorId, false);
            }
            else
            {
                // Reversal of initial rumour move plus a small hangover
                InjectStockShock(st, -r.InitialApplied * 1.15, 24.0);
                if (tpl is not null && !string.IsNullOrWhiteSpace(tpl.DenyEn))
                    AddNews(day, hour, tpl.DenyEn.Replace("{name}", st.Def.NameEn), "rumour", st.Def.Ticker, st.Def.SectorId, false);
            }
        }
    }

    // ------------------------------------------------------------------ shocks & in-game events

    /// <summary>
    /// Routes an in-game event through the JSON rule table (<c>events.json</c>), scaled by
    /// <see cref="ExchangeRules.GameEventImpactScale"/>. Returns the matched rule id, or null.
    /// </summary>
    public string? TriggerGameEvent(string eventType, string? mapId = null, string? subjectId = null, double strength = 1.0)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            return null;

        // Avoid firing one-shot story flag rules twice
        if (string.Equals(eventType, "story_flag", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(subjectId) &&
            !_firedStoryFlags.Add(subjectId))
        {
            return null;
        }

        var rule = FindBestRule(eventType, mapId, subjectId);
        if (rule is null)
            return null;

        if (_ruleCooldowns.TryGetValue(rule.Id, out var nextAllowed) && _totalHours < nextAllowed)
            return null;

        _ruleCooldowns[rule.Id] = _totalHours + rule.CooldownHours;
        var ex = _config.Exchange;
        var persistence = _config.Exchange.PersistenceFor(rule);
        // Routine events fade with repetition: each earlier firing of this rule in the window shrinks the move.
        var fade = RepeatFadeScale(persistence.RepeatFade, CountRecent(_ruleFires, rule.Id));
        Note(_ruleFires, rule.Id);
        var scale = _config.Exchange.GameEventImpactScale * Math.Clamp(strength, 0.25, 3.0) * fade;

        // How much of the move is lasting damage (drawn around the rule's mean); the rest recovers.
        var permanent = Math.Clamp(persistence.PermanentShare + ex.PermanentShareSpread * (2.0 * _rng.NextDouble() - 1.0), 0.0, 1.0);
        var tickerPermanent = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in rule.Targets)
        {
            // Repeated trouble at the same company is a pattern, not noise: each recent bad-news incident makes the
            // next one stick more. Good news does not build up this way (a busy stadium is not a growing scandal).
            if (t.Ticker is null || t.Move >= 0 || !_stocks.ContainsKey(t.Ticker) || tickerPermanent.ContainsKey(t.Ticker))
                continue;
            var repeats = CountRecent(_incidents, t.Ticker);
            tickerPermanent[t.Ticker] = RepeatedPermanentShare(permanent, repeats, ex);
            Note(_incidents, t.Ticker);
        }

        ApplyShockTargets(rule.Targets, rule.HalfLifeHours, scale, applySupplyChain: true,
            permanentShare: permanent, recoveryHalfLifeHours: persistence.RecoveryHalfLifeHours, tickerPermanent: tickerPermanent);

        // Sometimes the damage turns out worse than first thought: a smaller second hit a day or two later.
        var worst = rule.Targets.Where(t => t.Ticker is not null && t.Move < 0 && _stocks.ContainsKey(t.Ticker))
            .OrderBy(t => t.Move).FirstOrDefault();
        if (worst is not null && persistence.FollowUpChance > 0 && _rng.NextDouble() < persistence.FollowUpChance)
        {
            _followUps.Add(new PendingFollowUp
            {
                Ticker = worst.Ticker!,
                Move = worst.Move * scale * ex.FollowUpScale * _rng.NextRange(0.7, 1.3),
                DueHours = _totalHours + _rng.NextRange(ex.FollowUpMinHours, ex.FollowUpMaxHours),
                HalfLifeHours = rule.HalfLifeHours,
                PermanentShare = Math.Min(1.0, tickerPermanent.GetValueOrDefault(worst.Ticker!, permanent) + 0.3),
                RecoveryHalfLifeHours = persistence.RecoveryHalfLifeHours
            });
        }

        if (rule.HeadlinesEn.Count > 0)
        {
            var headline = rule.HeadlinesEn[_rng.NextInt(rule.HeadlinesEn.Count)];
            var first = rule.Targets.FirstOrDefault();
            AddNews(CurrentDay, CurrentHour, headline, "event", first?.Ticker, first?.Sector, isGameEvent: true);
        }

        return rule.Id;
    }

    /// <summary>Permanent share after <paramref name="repeats"/> earlier incidents at the same company in the repeat window.</summary>
    public static double RepeatedPermanentShare(double basePermanent, int repeats, ExchangeRules ex) =>
        Math.Min(Math.Max(basePermanent, ex.MaxPermanentShare), basePermanent + Math.Max(0, repeats) * ex.RepeatPermanentStep);

    /// <summary>Move scale for a rule fired after <paramref name="priorFires"/> others inside the repeat window.</summary>
    public static double RepeatFadeScale(double repeatFade, int priorFires) =>
        Math.Pow(Math.Clamp(repeatFade, 0.0, 1.0), Math.Max(0, priorFires));

    private int CountRecent(Dictionary<string, List<double>> log, string key)
    {
        if (!log.TryGetValue(key, out var times))
            return 0;
        var since = _totalHours - _config.Exchange.RepeatWindowHours;
        times.RemoveAll(h => h < since);
        return times.Count;
    }

    private void Note(Dictionary<string, List<double>> log, string key)
    {
        if (!log.TryGetValue(key, out var times))
            log[key] = times = new List<double>();
        times.Add(_totalHours);
    }

    private void ResolveFollowUps(int day, float hour)
    {
        for (var i = _followUps.Count - 1; i >= 0; i--)
        {
            var fu = _followUps[i];
            if (_totalHours < fu.DueHours)
                continue;
            _followUps.RemoveAt(i);
            if (!_stocks.TryGetValue(fu.Ticker, out var st))
                continue;
            InjectStockShock(st, fu.Move, fu.HalfLifeHours, fu.PermanentShare, fu.RecoveryHalfLifeHours);
            var lines = _config.Text.FollowUp;
            if (lines.Count > 0)
                AddNews(day, hour, lines[_rng.NextInt(lines.Count)].Replace("{name}", st.Def.NameEn), "event",
                    st.Def.Ticker, st.Def.SectorId, isGameEvent: true);
        }
    }

    private GameEventRule? FindBestRule(string eventType, string? mapId, string? subjectId)
    {
        GameEventRule? best = null;
        var bestScore = -1;
        foreach (var r in _config.GameEvents)
        {
            if (!string.Equals(r.EventType, eventType, StringComparison.OrdinalIgnoreCase))
                continue;
            if (r.MapId is not null && !string.Equals(r.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (r.SubjectId is not null && !string.Equals(r.SubjectId, subjectId, StringComparison.OrdinalIgnoreCase))
                continue;

            var score = (r.MapId is not null ? 2 : 0) + (r.SubjectId is not null ? 4 : 0);
            if (score > bestScore)
            {
                bestScore = score;
                best = r;
            }
        }
        return best;
    }

    /// <param name="permanentShare">Share of each stock move that is lasting (1 = news about real value). Macro factor
    /// targets always pass 1: the factor itself drifts back to normal and carries the stocks with it.</param>
    private void ApplyShockTargets(
        IReadOnlyList<ShockTarget> targets,
        double halfLifeHours,
        double scale,
        bool applySupplyChain,
        double permanentShare = 1.0,
        double recoveryHalfLifeHours = 0.0,
        IReadOnlyDictionary<string, double>? tickerPermanent = null)
    {
        var sectorShocks = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var explicitTickers = new HashSet<string>(
            targets.Where(t => t.Ticker is not null).Select(t => t.Ticker!),
            StringComparer.OrdinalIgnoreCase);
        var competitorRipples = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        foreach (var t in targets)
        {
            var move = t.Move * scale;
            if (t.Factor is not null && _factors.TryGetValue(t.Factor, out var fCur))
            {
                var fDef = _config.Factor(t.Factor);
                if (fDef is not null)
                {
                    if (fDef.Kind == FactorKind.Index)
                    {
                        var next = Math.Clamp(fCur * Math.Exp(move), fDef.Mean * 0.45, fDef.Mean * 2.2);
                        var dLog = Math.Log(next / Math.Max(1.0, fCur));
                        _factors[t.Factor] = next;
                        foreach (var st in _stockOrder)
                        {
                            if (_sectors[st.Def.SectorId].Exposures.TryGetValue(t.Factor, out var beta) && Math.Abs(beta) > 1e-6)
                                InjectStockShock(st, beta * dLog, halfLifeHours);
                        }
                    }
                    else
                    {
                        var next = Math.Clamp(fCur + move, 0.5, 35.0);
                        var dLevel = next - fCur;
                        _factors[t.Factor] = next;
                        foreach (var st in _stockOrder)
                        {
                            if (_sectors[st.Def.SectorId].Exposures.TryGetValue(t.Factor, out var beta) && Math.Abs(beta) > 1e-6)
                                InjectStockShock(st, beta * dLevel, halfLifeHours);
                        }
                    }
                }
                continue;
            }

            if (t.Ticker is not null && _stocks.TryGetValue(t.Ticker, out var single))
            {
                var perm = tickerPermanent is not null && tickerPermanent.TryGetValue(t.Ticker, out var tp) ? tp : permanentShare;
                InjectStockShock(single, move, halfLifeHours, perm, recoveryHalfLifeHours);
                sectorShocks[single.Def.SectorId] = sectorShocks.GetValueOrDefault(single.Def.SectorId) + move * 0.25;

                // Market-share shift: when one business takes a hit (or boom), its direct rivals move the other way!
                var shift = _config.Exchange.CompetitorShift;
                var comps = single.Def.CompetitorTickers;
                if (shift > 0 && comps.Count > 0)
                {
                    var share = -(move * shift) / comps.Count;
                    foreach (var compTicker in comps)
                    {
                        if (!explicitTickers.Contains(compTicker))
                            competitorRipples[compTicker] = competitorRipples.GetValueOrDefault(compTicker) + share;
                    }
                }
                continue;
            }

            if (t.Sector is not null)
            {
                foreach (var st in _stockOrder)
                {
                    if (t.Hits(st.Def))
                        InjectStockShock(st, move, halfLifeHours, permanentShare, recoveryHalfLifeHours);
                }

                if (!string.Equals(t.Sector, "all", StringComparison.OrdinalIgnoreCase))
                    sectorShocks[t.Sector] = sectorShocks.GetValueOrDefault(t.Sector) + move;
            }
        }

        // Apply rival market-share shifts
        foreach (var (compTicker, compMove) in competitorRipples)
        {
            if (Math.Abs(compMove) >= 0.002 && _stocks.TryGetValue(compTicker, out var compState))
                InjectStockShock(compState, Math.Clamp(compMove, -0.22, 0.22), halfLifeHours * 1.1, permanentShare, recoveryHalfLifeHours);
        }

        // Propagate supply-chain & contagion links to related sectors
        if (applySupplyChain && sectorShocks.Count > 0)
        {
            var spillovers = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var (fromSector, move) in sectorShocks)
            {
                if (!_linksFrom.TryGetValue(fromSector, out var links))
                    continue;
                foreach (var link in links)
                    spillovers[link.To] = spillovers.GetValueOrDefault(link.To) + move * link.Weight;
            }

            foreach (var (toSector, spill) in spillovers)
            {
                if (Math.Abs(spill) < 0.002)
                    continue;
                var clamped = Math.Clamp(spill, -0.18, 0.18);
                foreach (var st in _stockOrder)
                {
                    if (string.Equals(st.Def.SectorId, toSector, StringComparison.OrdinalIgnoreCase))
                        InjectStockShock(st, clamped, halfLifeHours * 1.15, permanentShare, recoveryHalfLifeHours);
                }
            }
        }
    }

    private void InjectStockShock(StockState st, double move, double halfLifeHours, double permanentShare = 1.0,
        double recoveryHalfLifeHours = 0.0)
    {
        if (Math.Abs(move) < 1e-5)
            return;

        var clampedMove = Math.Clamp(move, -0.35, 0.35);
        var rules = _config.Exchange;
        var reaction = _rng.NextRange(rules.ReactionMin, rules.ReactionMax);
        var immediate = clampedMove * reaction;

        // Fair value moves by the full fundamental shock
        st.FairValue = ClampPrice(st.FairValue * Math.Exp(clampedMove));
        // Spike volatility slightly when a shock arrives
        st.VarianceMult = Math.Clamp(st.VarianceMult + Math.Abs(clampedMove) * 14.0, 0.35, rules.VolCap);

        // If market is open, apply immediate reaction now; otherwise let it queue into the open
        if (IsOpen)
        {
            st.Price = ClampPrice(st.Price * Math.Exp(immediate));
            if (st.HasTradedToday)
            {
                st.DayHigh = Math.Max(st.DayHigh, st.Price);
                st.DayLow = Math.Min(st.DayLow, st.Price);
            }
        }

        var remainingDrift = reaction < 1.0 ? clampedMove - immediate : 0.0;
        var overshoot = reaction > 1.0 ? immediate - clampedMove : 0.0;
        if (!IsOpen)
        {
            remainingDrift = clampedMove;
            overshoot = 0.0;
        }

        if (Math.Abs(remainingDrift) > 1e-4 || Math.Abs(overshoot) > 1e-4)
        {
            _shocks.Add(new ActiveShock
            {
                Ticker = st.Def.Ticker,
                RemainingDrift = remainingDrift,
                Overshoot = overshoot,
                HalfLifeHours = Math.Max(1.0, halfLifeHours)
            });
        }

        // The market prices the whole hit at first; only the permanent share stays. The rest drifts back.
        var transitory = clampedMove * (1.0 - Math.Clamp(permanentShare, 0.0, 1.0));
        if (recoveryHalfLifeHours > 0 && Math.Abs(transitory) > 1e-4)
        {
            _recoveries.Add(new ActiveRecovery
            {
                Ticker = st.Def.Ticker,
                Remaining = -transitory,
                HalfLifeHours = Math.Max(1.0, recoveryHalfLifeHours)
            });
        }
    }

    // ------------------------------------------------------------------ trading & pricing

    public double SpreadFor(StockDef def)
    {
        var rules = _config.Exchange;
        var thinness = Math.Clamp(rules.ReferenceTurnover / Math.Max(500.0, def.Turnover) - 1.0, 0.0, 8.0) / 8.0;
        return rules.BaseSpread + rules.SpreadPerThinness * thinness;
    }

    public TradeEstimate EstimateTrade(int playerId, string ticker, bool isBuy, int shares, int walletBalance)
    {
        if (!_stocks.TryGetValue(ticker, out var st))
            return new TradeEstimate(ticker, isBuy, shares, 0, 0, 0, 0, 0, false, "Unknown stock");
        if (shares <= 0)
            return new TradeEstimate(st.Def.Ticker, isBuy, shares, st.Price, 0, 0, 0, 0, false, "Choose quantity");

        var spread = SpreadFor(st.Def);
        var unitPrice = isBuy ? st.Price * (1.0 + spread * 0.5) : st.Price * (1.0 - spread * 0.5);
        var grossExact = shares * unitPrice;
        var gross = Math.Max(1, (int)Math.Round(grossExact));
        var fee = Math.Max(_config.Exchange.MinFee, (int)Math.Round(grossExact * _config.Exchange.FeeRate));
        var impact = ComputeTradeImpact(st.Def, grossExact);
        var impactPct = (Math.Exp(impact) - 1.0) * 100.0;

        if (!IsOpen)
        {
            var reason = _config.Exchange.ClosedWeekdays.Contains(Weekday)
                ? "Exchange closed on weekends"
                : $"Exchange open {_config.Exchange.OpenHour:00}:00–{_config.Exchange.CloseHour:00}:00";
            return new TradeEstimate(st.Def.Ticker, isBuy, shares, unitPrice, gross, fee, isBuy ? gross + fee : Math.Max(0, gross - fee), impactPct, false, reason);
        }

        if (isBuy)
        {
            var avail = AvailableFloat(st.Def.Ticker);
            var totalCost = gross + fee;
            if (shares > avail)
            {
                var floatMsg = avail == 0 ? "All shares held" : $"Only {avail} shares left";
                return new TradeEstimate(st.Def.Ticker, true, shares, unitPrice, gross, fee, totalCost, impactPct, false, floatMsg);
            }
            var ok = walletBalance >= totalCost;
            return new TradeEstimate(st.Def.Ticker, true, shares, unitPrice, gross, fee, totalCost, impactPct, ok, ok ? null : $"Need ${totalCost}");
        }
        else
        {
            var owned = GetPortfolio(playerId).SharesOf(st.Def.Ticker);
            var netProceeds = Math.Max(0, gross - fee);
            var ok = owned >= shares && netProceeds >= 0;
            return new TradeEstimate(st.Def.Ticker, false, shares, unitPrice, gross, fee, netProceeds, impactPct, ok, owned >= shares ? null : $"Own {owned} shares");
        }
    }

    public TradeResult ExecuteTrade(int playerId, string ticker, bool isBuy, int shares, Wallet wallet)
    {
        var est = EstimateTrade(playerId, ticker, isBuy, shares, wallet.Balance);
        if (!est.CanExecute)
            return new TradeResult(false, est.ReasonEn ?? "Order rejected", ticker, isBuy, 0, est.UnitPrice, 0, 0, 0);

        var st = _stocks[est.Ticker];
        var portfolio = GetPortfolio(playerId);
        var prevOwner = ControllingOwnerOf(st.Def.Ticker);
        var realised = 0.0;
        int cashDelta;

        if (isBuy)
        {
            if (!wallet.TrySpend(est.TotalCostOrProceeds))
                return new TradeResult(false, $"Need ${est.TotalCostOrProceeds}", st.Def.Ticker, true, 0, est.UnitPrice, 0, 0, 0);

            portfolio.RecordBuy(CurrentDay, CurrentHour, st.Def.Ticker, shares, est.UnitPrice, est.Fee);
            cashDelta = -est.TotalCostOrProceeds;
        }
        else
        {
            realised = portfolio.RecordSell(CurrentDay, CurrentHour, st.Def.Ticker, shares, est.UnitPrice, est.Fee);
            wallet.Add(est.TotalCostOrProceeds);
            cashDelta = est.TotalCostOrProceeds;
        }

        // Apply square-root market impact (moves thinly traded stocks visibly)
        var sign = isBuy ? 1.0 : -1.0;
        var impactLog = sign * ComputeTradeImpact(st.Def, est.GrossAmount);
        st.PlayerImpact = Math.Clamp(st.PlayerImpact + impactLog * 0.80, -0.35, 0.35);
        st.FairValue = ClampPrice(st.FairValue * Math.Exp(impactLog * 0.20));
        st.Price = ClampPrice(st.Price * Math.Exp(impactLog));
        st.DayHigh = Math.Max(st.DayHigh, st.Price);
        st.DayLow = Math.Min(st.DayLow, st.Price);
        st.DayVolume += est.GrossAmount;

        if (st.IntradayCandles.Count > 0)
        {
            var last = st.IntradayCandles[^1];
            st.IntradayCandles[^1] = last with
            {
                High = Math.Max(last.High, st.Price),
                Low = Math.Min(last.Low, st.Price),
                Close = st.Price,
                Volume = last.Volume + est.GrossAmount
            };
        }

        // Check majority (>50%) ownership transition
        var nextOwner = ControllingOwnerOf(st.Def.Ticker);
        if (prevOwner != nextOwner)
        {
            if (nextOwner is { } newBoss)
            {
                var pct = OwnershipPct(newBoss, st.Def.Ticker);
                AddNews(CurrentDay, CurrentHour,
                    $"Investor acquires controlling {pct:0.1}% stake in {st.Def.NameEn}",
                    "ownership", st.Def.Ticker, st.Def.SectorId, isGameEvent: true);
            }
            else if (prevOwner is not null)
            {
                // Selling a controlling block discloses governance uncertainty (prevents risk-free pump-and-dump)
                InjectStockShock(st, -0.025, 24.0, permanentShare: 0.4, recoveryHalfLifeHours: 48.0);
                AddNews(CurrentDay, CurrentHour,
                    $"Majority owner sells controlling stake in {st.Def.NameEn}; shares slip",
                    "ownership", st.Def.Ticker, st.Def.SectorId, isGameEvent: true);
            }
            MajorityOwnerChanged?.Invoke(st.Def.Ticker, prevOwner, nextOwner);
        }

        var verb = isBuy ? "Bought" : "Sold";
        return new TradeResult(
            true,
            $"{verb} {shares} {st.Def.Ticker} @ ${est.UnitPrice:0.00} (fee ${est.Fee})",
            st.Def.Ticker,
            isBuy,
            shares,
            est.UnitPrice,
            est.Fee,
            cashDelta,
            realised);
    }

    private double ComputeTradeImpact(StockDef def, double orderValue)
    {
        if (orderValue <= 0 || def.Turnover <= 0)
            return 0.0;
        var raw = _config.Exchange.ImpactCoefficient * def.DailyVol * Math.Sqrt(orderValue / def.Turnover);
        return Math.Clamp(raw, 0.0, 0.25);
    }

    // ------------------------------------------------------------------ persistence (Save/Load)

    public SavedMarketState SaveState()
    {
        var dto = new SavedMarketState
        {
            RngState = _rng.State,
            TotalHours = _totalHours,
            LastCalendarDay = _lastCalendarDay,
            MarketMood = _marketMood,
            NextNewsId = _nextNewsId,
            Factors = new Dictionary<string, double>(_factors, StringComparer.OrdinalIgnoreCase),
            RuleCooldowns = new Dictionary<string, double>(_ruleCooldowns, StringComparer.OrdinalIgnoreCase),
            FiredStoryFlags = _firedStoryFlags.OrderBy(f => f, StringComparer.Ordinal).ToList()
        };

        foreach (var st in _stockOrder)
        {
            dto.Stocks.Add(new SavedStockState
            {
                Ticker = st.Def.Ticker,
                Price = st.Price,
                FairValue = st.FairValue,
                VarianceMult = st.VarianceMult,
                PrevClose = st.PrevClose,
                DayOpen = st.DayOpen,
                DayHigh = st.DayHigh,
                DayLow = st.DayLow,
                DayVolume = st.DayVolume,
                PlayerImpact = st.PlayerImpact,
                HasTradedToday = st.HasTradedToday,
                PendingRecovery = st.PendingRecovery,
                DailyCandles = st.DailyCandles.Select(ToSavedCandle).ToList(),
                IntradayCandles = st.IntradayCandles.Select(ToSavedCandle).ToList()
            });
        }

        foreach (var rc in _recoveries)
            dto.Recoveries.Add(new SavedRecovery { Ticker = rc.Ticker, Remaining = rc.Remaining, HalfLifeHours = rc.HalfLifeHours });
        foreach (var fu in _followUps)
        {
            dto.FollowUps.Add(new SavedFollowUp
            {
                Ticker = fu.Ticker,
                Move = fu.Move,
                DueHours = fu.DueHours,
                HalfLifeHours = fu.HalfLifeHours,
                PermanentShare = fu.PermanentShare,
                RecoveryHalfLifeHours = fu.RecoveryHalfLifeHours
            });
        }
        foreach (var (ticker, times) in _incidents)
            dto.Incidents[ticker] = new List<double>(times);
        foreach (var (ruleId, times) in _ruleFires)
            dto.RuleFires[ruleId] = new List<double>(times);

        foreach (var sh in _shocks)
        {
            dto.ActiveShocks.Add(new SavedShock
            {
                Ticker = sh.Ticker,
                RemainingDrift = sh.RemainingDrift,
                Overshoot = sh.Overshoot,
                HalfLifeHours = sh.HalfLifeHours
            });
        }

        foreach (var r in _rumours)
        {
            dto.ActiveRumours.Add(new SavedRumour
            {
                TemplateId = r.TemplateId,
                Ticker = r.Ticker,
                Move = r.Move,
                InitialApplied = r.InitialApplied,
                WillConfirm = r.WillConfirm,
                ResolveAtHours = r.ResolveAtHours
            });
        }

        foreach (var n in _news)
        {
            dto.News.Add(new SavedNewsItem
            {
                Id = n.Id,
                Day = n.Day,
                Hour = n.Hour,
                HeadlineEn = n.HeadlineEn,
                Category = n.Category,
                Ticker = n.Ticker,
                SectorId = n.SectorId,
                IsGameEvent = n.IsGameEvent
            });
        }

        foreach (var p in _portfolios.Values)
        {
            dto.Portfolios.Add(new SavedPortfolio
            {
                PlayerId = p.PlayerId,
                RealisedPnL = p.RealisedPnL,
                DividendsReceived = p.DividendsReceived,
                Holdings = p.Holdings.Select(h => new SavedHolding
                {
                    Ticker = h.Ticker,
                    Shares = h.Shares,
                    AvgCost = h.AvgCost
                }).ToList(),
                Trades = p.Trades.Select(t => new SavedTradeLog
                {
                    Day = t.Day,
                    Hour = t.Hour,
                    Ticker = t.Ticker,
                    IsBuy = t.IsBuy,
                    Shares = t.Shares,
                    FillPrice = t.FillPrice,
                    Fee = t.Fee,
                    RealisedPnL = t.RealisedPnL
                }).ToList()
            });
        }

        return dto;
    }

    public void LoadState(SavedMarketState dto)
    {
        if (dto is null)
            return;

        _rng.Restore(dto.RngState);
        _totalHours = dto.TotalHours;
        _lastCalendarDay = Math.Max(1, dto.LastCalendarDay);
        _marketMood = dto.MarketMood;
        _nextNewsId = Math.Max(1, dto.NextNewsId);

        foreach (var (k, v) in dto.Factors)
        {
            if (_factors.ContainsKey(k))
                _factors[k] = v;
        }

        foreach (var s in dto.Stocks)
        {
            if (!_stocks.TryGetValue(s.Ticker, out var st))
                continue;
            st.Price = ClampPrice(s.Price);
            st.FairValue = ClampPrice(s.FairValue);
            st.VarianceMult = Math.Clamp(s.VarianceMult, 0.35, _config.Exchange.VolCap);
            st.PrevClose = ClampPrice(s.PrevClose);
            st.DayOpen = ClampPrice(s.DayOpen);
            st.DayHigh = ClampPrice(s.DayHigh);
            st.DayLow = ClampPrice(s.DayLow);
            st.DayVolume = Math.Max(0, s.DayVolume);
            st.PlayerImpact = Math.Clamp(s.PlayerImpact, -0.35, 0.35);
            st.HasTradedToday = s.HasTradedToday;
            st.PendingRecovery = Math.Clamp(s.PendingRecovery, -0.35, 0.35);
            st.DailyCandles.Clear();
            foreach (var c in s.DailyCandles)
                st.DailyCandles.Add(FromSavedCandle(c));
            st.IntradayCandles.Clear();
            foreach (var c in s.IntradayCandles)
                st.IntradayCandles.Add(FromSavedCandle(c));
        }

        _shocks.Clear();
        foreach (var sh in dto.ActiveShocks)
        {
            if (_stocks.ContainsKey(sh.Ticker))
                _shocks.Add(new ActiveShock
                {
                    Ticker = sh.Ticker,
                    RemainingDrift = sh.RemainingDrift,
                    Overshoot = sh.Overshoot,
                    HalfLifeHours = Math.Max(1.0, sh.HalfLifeHours)
                });
        }

        _rumours.Clear();
        foreach (var r in dto.ActiveRumours)
        {
            if (_stocks.ContainsKey(r.Ticker))
                _rumours.Add(new ActiveRumour
                {
                    TemplateId = r.TemplateId,
                    Ticker = r.Ticker,
                    Move = r.Move,
                    InitialApplied = r.InitialApplied,
                    WillConfirm = r.WillConfirm,
                    ResolveAtHours = r.ResolveAtHours
                });
        }

        _news.Clear();
        foreach (var n in dto.News.TakeLast(_config.Exchange.MaxNews))
            _news.Add(new MarketNewsItem(n.Id, n.Day, n.Hour, n.HeadlineEn, n.Category, n.Ticker, n.SectorId, n.IsGameEvent));

        _portfolios.Clear();
        foreach (var p in dto.Portfolios)
        {
            var pf = GetPortfolio(p.PlayerId);
            pf.Restore(
                p.RealisedPnL,
                p.DividendsReceived,
                p.Holdings.Select(h => (h.Ticker, h.Shares, h.AvgCost)),
                p.Trades.Select(t => new TradeLogEntry(t.Day, t.Hour, t.Ticker, t.IsBuy, t.Shares, t.FillPrice, t.Fee, t.RealisedPnL)));
        }

        _ruleCooldowns.Clear();
        foreach (var (k, v) in dto.RuleCooldowns)
            _ruleCooldowns[k] = v;

        _firedStoryFlags.Clear();
        foreach (var f in dto.FiredStoryFlags)
            _firedStoryFlags.Add(f);

        _recoveries.Clear();
        foreach (var rc in dto.Recoveries ?? new List<SavedRecovery>())
        {
            if (_stocks.ContainsKey(rc.Ticker))
                _recoveries.Add(new ActiveRecovery { Ticker = rc.Ticker, Remaining = rc.Remaining, HalfLifeHours = Math.Max(1.0, rc.HalfLifeHours) });
        }

        _followUps.Clear();
        foreach (var fu in dto.FollowUps ?? new List<SavedFollowUp>())
        {
            if (_stocks.ContainsKey(fu.Ticker))
                _followUps.Add(new PendingFollowUp
                {
                    Ticker = fu.Ticker,
                    Move = fu.Move,
                    DueHours = fu.DueHours,
                    HalfLifeHours = Math.Max(1.0, fu.HalfLifeHours),
                    PermanentShare = Math.Clamp(fu.PermanentShare, 0.0, 1.0),
                    RecoveryHalfLifeHours = Math.Max(1.0, fu.RecoveryHalfLifeHours)
                });
        }

        _incidents.Clear();
        foreach (var (ticker, times) in dto.Incidents ?? new Dictionary<string, List<double>>())
            _incidents[ticker] = new List<double>(times);

        _ruleFires.Clear();
        foreach (var (ruleId, times) in dto.RuleFires ?? new Dictionary<string, List<double>>())
            _ruleFires[ruleId] = new List<double>(times);
    }

    // ------------------------------------------------------------------ LAN sync

    /// <summary>Applies a host-authoritative snapshot onto a LAN guest's read-mirror engine.</summary>
    public void ApplyNetworkSnapshot(
        double totalHours,
        double marketMood,
        IEnumerable<(string Id, double Value)> factors,
        IEnumerable<(string Ticker, double Price, double PrevClose, double DayOpen, double DayHigh, double DayLow, double DayVolume, double VarianceMult)> stocks,
        IEnumerable<MarketNewsItem> news,
        int localPlayerId,
        IEnumerable<(string Ticker, int Shares, double AvgCost)> holdings,
        double realisedPnL,
        double dividendsReceived,
        IEnumerable<(string Ticker, int TotalPlayerShares, int ControllingOwnerId)>? ownership = null)
    {
        var prevDay = CurrentDay;
        _isNetworkMirror = true;
        _totalHours = totalHours;
        _lastCalendarDay = CurrentDay;
        _marketMood = marketMood;

        foreach (var (id, val) in factors)
        {
            if (_factors.ContainsKey(id))
                _factors[id] = val;
        }

        foreach (var s in stocks)
        {
            if (!_stocks.TryGetValue(s.Ticker, out var st))
                continue;
            var prevPrice = st.Price;
            if (CurrentDay > prevDay && st.HasTradedToday)
            {
                st.DailyCandles.Add(new PriceCandle(prevDay, _config.Exchange.CloseHour, st.DayOpen, st.DayHigh, st.DayLow, st.Price, st.DayVolume));
                if (st.DailyCandles.Count > _config.Exchange.HistoryDays)
                    st.DailyCandles.RemoveAt(0);
                st.IntradayCandles.Clear();
            }

            st.Price = ClampPrice(s.Price);
            st.FairValue = st.Price;
            st.PrevClose = ClampPrice(s.PrevClose);
            st.DayOpen = ClampPrice(s.DayOpen);
            st.DayHigh = ClampPrice(s.DayHigh);
            st.DayLow = ClampPrice(s.DayLow);
            st.DayVolume = Math.Max(0, s.DayVolume);
            st.VarianceMult = Math.Clamp(s.VarianceMult, 0.35, _config.Exchange.VolCap);
            st.HasTradedToday = st.DayVolume > 0;

            if (Math.Abs(st.Price - prevPrice) > 1e-4)
            {
                st.IntradayCandles.Add(new PriceCandle(
                    CurrentDay,
                    CurrentHour,
                    prevPrice,
                    Math.Max(prevPrice, st.Price),
                    Math.Min(prevPrice, st.Price),
                    st.Price,
                    Math.Max(1.0, st.DayVolume * 0.05)));
                if (st.IntradayCandles.Count > MaxIntradayCandles)
                    st.IntradayCandles.RemoveAt(0);
            }
        }

        _news.Clear();
        foreach (var n in news.TakeLast(_config.Exchange.MaxNews))
            _news.Add(n);
        if (_news.Count > 0)
            _nextNewsId = Math.Max(_nextNewsId, _news[^1].Id + 1);

        var p = GetPortfolio(localPlayerId);
        p.Restore(realisedPnL, dividendsReceived, holdings, p.Trades);

        if (ownership is not null)
        {
            foreach (var (ticker, totalHeld, ownerId) in ownership)
            {
                _netTotalPlayerShares[ticker] = totalHeld;
                _netControllingOwner[ticker] = ownerId;
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    private StockQuote BuildQuote(StockState st)
    {
        var spread = SpreadFor(st.Def);
        var bid = Math.Max(MinStockPrice, st.Price * (1.0 - spread * 0.5));
        var ask = st.Price * (1.0 + spread * 0.5);
        var secName = _sectors.TryGetValue(st.Def.SectorId, out var sec) ? sec.NameEn : st.Def.SectorId;
        return new StockQuote(
            st.Def,
            secName,
            st.Price,
            st.PrevClose,
            st.DayOpen,
            st.DayHigh,
            st.DayLow,
            bid,
            ask,
            spread * 100.0,
            Math.Sqrt(st.VarianceMult),
            st.DayVolume,
            st.DailyCandles,
            st.IntradayCandles);
    }

    private void AddNews(int day, float hour, string headline, string category, string? ticker, string? sectorId, bool isGameEvent)
    {
        if (_suppressNews || string.IsNullOrWhiteSpace(headline))
            return;

        _news.Add(new MarketNewsItem(_nextNewsId++, day, hour, headline.Trim(), category, ticker, sectorId, isGameEvent));
        while (_news.Count > _config.Exchange.MaxNews)
            _news.RemoveAt(0);
    }

    private static double ClampPrice(double p) =>
        double.IsNaN(p) || double.IsInfinity(p) ? MinStockPrice : Math.Clamp(p, MinStockPrice, MaxStockPrice);

    private static double NormalizeHour(double totalHours)
    {
        var h = totalHours % 24.0;
        return h < 0 ? h + 24.0 : h;
    }

    private static SavedCandle ToSavedCandle(PriceCandle c) =>
        new() { Day = c.Day, Hour = c.Hour, Open = c.Open, High = c.High, Low = c.Low, Close = c.Close, Volume = c.Volume };

    private static PriceCandle FromSavedCandle(SavedCandle c) =>
        new(c.Day, c.Hour, c.Open, c.High, c.Low, c.Close, c.Volume);
}
