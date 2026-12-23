using OpenSandbox2D.Market;

namespace OpenSandbox2D.Business;

/// <summary>
/// Pure-C# host-authoritative simulation of businesses a player controls (&gt;50% of the shares).
/// An owned business earns a daily profit into its safe, set by its star rating. Stars come from buzz,
/// which the owner earns by doing jobs for the business (shifts and errands in the world), answering the
/// manager's messages, building projects and catching moments on the shop camera. Buzz never goes down,
/// so leaving a business alone never hurts it. Zero MonoGame types.
/// </summary>
public sealed partial class BusinessEngine
{
    public const int MinTenureDaysForEarnings = 5;
    public const int MemoExpireDays = 7;
    public const int JobsOfferedPerDay = 3;
    public const int MomentsPerDay = 6;
    public const int ProjectBuzz = 40;
    public const int QuarterBeatBuzz = 120;
    public const double ProjectProfitBonus = 0.10;
    public const double PartnershipProfitBonus = 0.05;

    /// <summary>Shared Regional Holdings Suite (appears only when the player owns &gt;=1 regional company).</summary>
    public const string RegionalHoldingsMapId = "office_holdings";

    private readonly BusinessConfig _config;
    private readonly MarketEngine _market;
    private readonly MarketRng _rng;
    private readonly Dictionary<string, CompanyOpsState> _ops = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, bool>? _isNpcDead;

    private int _lastSteppedDay;

    public BusinessConfig Config => _config;
    public MarketEngine Market => _market;
    public string? ActiveRegionalAgendaTicker { get; set; }

    /// <summary>A player newly crossed &gt;50% of a ticker (ticker, newOwnerId, firstTimeEver).</summary>
    public event Action<string, int, bool>? OwnershipAcquired;

    /// <summary>A player dropped to &lt;=50% (ticker, previousOwnerId).</summary>
    public event Action<string, int>? OwnershipRelinquished;

    /// <summary>A new manager message arrived (ticker, ownerId, memo).</summary>
    public event Action<string, int, BusinessMemoDef>? MemoArrived;

    /// <summary>A business gained a star (ticker, ownerId, stars).</summary>
    public event Action<string, int, int>? StarGained;

    public BusinessEngine(
        BusinessConfig config,
        MarketEngine market,
        ulong seed = 20030914UL,
        Func<string, bool>? isNpcDead = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _market = market ?? throw new ArgumentNullException(nameof(market));
        _rng = new MarketRng(seed);
        _isNpcDead = isNpcDead;
        _lastSteppedDay = Math.Max(1, market.CurrentDay);

        foreach (var stock in market.Config.Stocks)
            _ops[stock.Ticker] = new CompanyOpsState(stock.Ticker);

        SyncOwnersFromMarket(emitEvents: false);

        _market.MajorityOwnerChanged += OnMarketMajorityChanged;
        _market.ExtraDailyDrift = ComputeExtraDailyDrift;
        _market.OnCompanyEarnings = ComputeQuarterlyEarnings;
    }

    public void Detach()
    {
        _market.MajorityOwnerChanged -= OnMarketMajorityChanged;
        if (_market.ExtraDailyDrift == ComputeExtraDailyDrift)
            _market.ExtraDailyDrift = null;
        if (_market.OnCompanyEarnings == ComputeQuarterlyEarnings)
            _market.OnCompanyEarnings = null;
    }

    public CompanyOpsState? GetOps(string ticker) =>
        _ops.TryGetValue(ticker, out var state) ? state : null;

    public IReadOnlyList<CompanyOpsState> OwnedBy(int playerId) =>
        _ops.Values
            .Where(o => o.OwnerPlayerId == playerId)
            .OrderByDescending(o => _market.MarketCap(o.Ticker))
            .ToList();

    public bool OwnsAny(int playerId) => _ops.Values.Any(o => o.OwnerPlayerId == playerId);

    public bool OwnsAnyRegional(int playerId) =>
        _ops.Values.Any(o => o.OwnerPlayerId == playerId && IsRegionalTicker(o.Ticker));

    public bool IsRegionalTicker(string ticker) =>
        _config.Company(ticker)?.IsRegional ?? !(_market.Config.Stock(ticker)?.InTown ?? false);

    public bool IsManagerAlive(string ticker)
    {
        var def = _config.Company(ticker);
        if (def?.ManagerNpcId is null)
            return true;
        return _isNpcDead is null || !_isNpcDead(def.ManagerNpcId);
    }

    /// <summary>The manager's name, or a stand-in when the named manager has died (the business never locks up).</summary>
    public string ActiveManagerName(string ticker)
    {
        var def = _config.Company(ticker);
        if (def is null)
            return "Site manager";
        return IsManagerAlive(ticker) ? def.ManagerNameEn : "Stand-in manager";
    }

    public void SetOfficePrestige(string ticker, int prestige)
    {
        if (_ops.TryGetValue(ticker, out var ops))
            ops.OfficePrestige = Math.Clamp(prestige, 0, 100);
    }

    public void SetOfficePrestigeForMap(string mapId, int prestige)
    {
        if (string.Equals(mapId, RegionalHoldingsMapId, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var ops in _ops.Values.Where(o => IsRegionalTicker(o.Ticker)))
                ops.OfficePrestige = Math.Clamp(prestige, 0, 100);
            return;
        }

        if (_config.CompanyByOfficeMap(mapId) is { } company)
            SetOfficePrestige(company.Ticker, prestige);
    }

    // ------------------------------------------------------------------ income

    /// <summary>What the business puts in its safe each day right now.</summary>
    public int DailyProfit(string ticker)
    {
        if (!_ops.TryGetValue(ticker, out var ops))
            return 0;
        var def = _config.Company(ticker);
        var bonus = 1.0
                    + ops.BoughtUpgradeIds.Count * ProjectProfitBonus
                    + ops.OfficePrestige / 100.0 * 0.08
                    + (ops.OwnerPlayerId is { } owner ? GetActiveSynergiesForTicker(owner, ticker).Count * PartnershipProfitBonus : 0.0)
                    + (def is not null && IsManagerAlive(ticker) ? def.ManagerProfitBonus : 0.0);
        var profit = _market.MarketCap(ticker) * BusinessStars.DailyProfitRate * BusinessStars.ProfitMultiplier(ops.Stars) * bonus;
        return Math.Max(5, (int)Math.Round(profit));
    }

    /// <summary>The most the safe holds before profit stops piling up.</summary>
    public int SafeCapacity(string ticker) => DailyProfit(ticker) * BusinessStars.SafeDays;

    /// <summary>What the owner would take home from the safe right now: their share of it.</summary>
    public int OwnerShareOfSafe(int playerId, string ticker)
    {
        if (!_ops.TryGetValue(ticker, out var ops) || ops.Treasury <= 0)
            return 0;
        var pct = Math.Clamp(_market.OwnershipPct(playerId, ticker), 0.0, 100.0);
        return (int)Math.Floor(ops.Treasury * pct / 100.0);
    }

    /// <summary>Adds buzz and raises <see cref="StarGained"/> when it crosses a star.</summary>
    private int AddBuzz(CompanyOpsState ops, int amount)
    {
        if (amount <= 0)
            return 0;
        var before = ops.Stars;
        ops.Buzz += amount;
        ops.QuarterBuzz += amount;
        var after = ops.Stars;
        if (after > before && ops.OwnerPlayerId is { } owner)
        {
            ops.AddLog($"Day {_market.CurrentDay}: Now {after} stars.");
            if (_market.Config.Stock(ops.Ticker) is { } st)
                _market.PostCustomHeadline($"{st.NameEn} earns its {Ordinal(after)} star from regulars", "regional", st.Ticker, st.SectorId);
            StarGained?.Invoke(ops.Ticker, owner, after);
        }
        return amount;
    }

    // ------------------------------------------------------------------ daily stepping

    public void AdvanceToDay(int currentDay)
    {
        if (currentDay <= _lastSteppedDay)
            return;

        SyncOwnersFromMarket(emitEvents: false);

        for (var day = _lastSteppedDay + 1; day <= currentDay; day++)
            StepOneDay(day);

        _lastSteppedDay = currentDay;
    }

    private void StepOneDay(int day)
    {
        foreach (var ops in _ops.Values)
        {
            ops.RollDay(day);
            if (ops.OwnerPlayerId is not { } ownerId)
                continue;
            if (_market.Config.Stock(ops.Ticker) is not { } stock)
                continue;

            // Yesterday's takings land in the safe, up to what it holds.
            var profit = DailyProfit(ops.Ticker);
            var room = Math.Max(0, SafeCapacity(ops.Ticker) - ops.Treasury);
            ops.LastProfit = profit;
            ops.Treasury += Math.Min(profit, room);

            // An unanswered message just goes away: the manager sorts it out.
            if (ops.ActiveMemoId is not null && day - ops.MemoArrivedDay >= MemoExpireDays)
            {
                ops.AddLog($"Day {day}: {ActiveManagerName(ops.Ticker)} sorted out the last message.");
                ops.ActiveMemoId = null;
            }

            if (ops.ActiveMemoId is null && day - ops.LastMemoDay >= 3 && _rng.NextDouble() < 0.22)
                TrySpawnMemo(ops, stock, day, ownerId);
        }
    }

    private void TrySpawnMemo(CompanyOpsState ops, StockDef stock, int day, int ownerId)
    {
        var candidates = _config.Memos.Where(m =>
                (m.Ticker is not null && string.Equals(m.Ticker, ops.Ticker, StringComparison.OrdinalIgnoreCase)) ||
                (m.Ticker is null && (m.SectorId is null || string.Equals(m.SectorId, stock.SectorId, StringComparison.OrdinalIgnoreCase))))
            .ToList();
        if (candidates.Count == 0)
            return;

        var specific = candidates.Where(m => m.Ticker is not null).ToList();
        var pool = specific.Count > 0 && _rng.NextDouble() < 0.65 ? specific : candidates;
        var chosen = pool[_rng.NextInt(pool.Count)];

        ops.ActiveMemoId = chosen.Id;
        ops.MemoArrivedDay = day;
        ops.LastMemoDay = day;
        MemoArrived?.Invoke(ops.Ticker, ownerId, chosen);
    }

    // ------------------------------------------------------------------ job board

    /// <summary>
    /// Today's job offers for a company: up to <see cref="JobsOfferedPerDay"/> jobs its stars allow, picked
    /// the same way for everyone on the same day. The active job is always listed.
    /// </summary>
    public IReadOnlyList<BusinessJobDef> JobOffers(string ticker)
    {
        if (!_ops.TryGetValue(ticker, out var ops))
            return Array.Empty<BusinessJobDef>();
        var day = _market.CurrentDay;
        var pool = _config.JobsFor(ticker).Where(j => j.MinStars <= ops.Stars).ToList();
        var picked = pool
            .OrderBy(j => StableHash($"{day}:{ticker}:{j.Id}"))
            .Take(JobsOfferedPerDay)
            .ToList();
        if (ops.ActiveJobId is { } active && _config.Job(active) is { } job && !picked.Contains(job))
            picked.Insert(0, job);
        return picked;
    }

    public bool IsJobDoneToday(string ticker, string jobId) =>
        _ops.TryGetValue(ticker, out var ops) && ops.JobsDay == _market.CurrentDay && ops.JobsDoneToday.Contains(jobId);

    /// <summary>The player's current business job, if any (one at a time across all their companies).</summary>
    public (CompanyOpsState Ops, BusinessJobDef Job)? ActiveJobOf(int playerId)
    {
        foreach (var ops in _ops.Values)
        {
            if (ops.OwnerPlayerId == playerId && ops.ActiveJobId is { } id && _config.Job(id) is { } job)
                return (ops, job);
        }
        return null;
    }

    /// <summary>Moments the owner can still catch on the camera today.</summary>
    public int MomentsLeftToday(string ticker) =>
        _ops.TryGetValue(ticker, out var ops)
            ? MomentsPerDay - (ops.MomentsDay == _market.CurrentDay ? ops.MomentsClaimed : 0)
            : 0;

    // ------------------------------------------------------------------ market hooks

    private void OnMarketMajorityChanged(string ticker, int? prevOwner, int? newOwner)
    {
        if (!_ops.TryGetValue(ticker, out var ops))
            return;

        ops.OwnerPlayerId = newOwner;
        if (newOwner is { } boss)
        {
            var firstEver = !ops.EverOwned;
            ops.EverOwned = true;
            ops.ControlSinceDay = _market.CurrentDay;
            ops.AddLog($"Day {_market.CurrentDay}: You took control.");
            if (IsRegionalTicker(ticker) && ActiveRegionalAgendaTicker is null)
                ActiveRegionalAgendaTicker = ticker;
            OwnershipAcquired?.Invoke(ticker, boss, firstEver);
        }
        else if (prevOwner is { } oldBoss)
        {
            ops.ControlSinceDay = 0;
            ops.ActiveJobId = null;
            ops.AddLog($"Day {_market.CurrentDay}: Control passed on.");
            OwnershipRelinquished?.Invoke(ticker, oldBoss);
        }
    }

    private double ComputeExtraDailyDrift(string ticker)
    {
        if (!_ops.TryGetValue(ticker, out var ops) || ops.OwnerPlayerId is null)
            return 0.0;
        // A small, steady lift for a well-liked business; never a drag.
        var lift = (ops.Stars - 1) * 0.0003 + ops.OfficePrestige / 100.0 * 0.0004;
        return Math.Clamp(lift, 0.0, 0.0018);
    }

    private EarningsOverride? ComputeQuarterlyEarnings(string ticker, int day, double marketCap)
    {
        if (!_ops.TryGetValue(ticker, out var ops) || ops.OwnerPlayerId is null)
            return null;
        // Five days of control before the owner's quarter counts (no buying in on the eve of earnings).
        if (day - ops.ControlSinceDay < MinTenureDaysForEarnings)
            return null;

        var name = _market.Config.Stock(ticker)?.NameEn ?? ticker;
        var buzz = ops.QuarterBuzz;
        ops.QuarterBuzz = 0;

        double move;
        string headline;
        var beat = buzz >= QuarterBeatBuzz;
        if (beat)
        {
            move = Math.Clamp(0.03 + (buzz - QuarterBeatBuzz) * 0.0002, 0.03, 0.08);
            ops.ConsecutiveBeats++;
            ops.LastQuarterVerdict = $"Beat forecast (+{move * 100:0.0}%)";
            headline = $"{name} beats its quarterly forecast; regulars cite the new owner";
        }
        else
        {
            // A quiet quarter is never punished: results come in on forecast, a little better per star.
            move = 0.002 + ops.Stars * 0.002;
            ops.ConsecutiveBeats = 0;
            ops.LastQuarterVerdict = $"On forecast (+{move * 100:0.0}%)";
            headline = $"{name} posts steady quarterly results";
        }

        ops.AddLog($"Day {day}: Earnings: {ops.LastQuarterVerdict}");
        return new EarningsOverride(move, headline, 0.0, beat, false);
    }

    // ------------------------------------------------------------------ helpers


    /// <summary>FNV-1a: stable across runs and machines, unlike <see cref="string.GetHashCode()"/>.</summary>
    internal static uint StableHash(string s)
    {
        var h = 2166136261u;
        foreach (var ch in s)
        {
            h ^= ch;
            h *= 16777619u;
        }
        return h;
    }

    private static string Ordinal(int n) => n switch
    {
        1 => "first",
        2 => "second",
        3 => "third",
        4 => "fourth",
        _ => "fifth"
    };
}
