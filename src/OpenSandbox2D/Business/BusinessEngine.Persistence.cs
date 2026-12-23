namespace OpenSandbox2D.Business;

/// <summary>Save/load and LAN snapshot application. Market portfolios stay the truth for who owns what.</summary>
public sealed partial class BusinessEngine
{
    public void SyncOwnersFromMarket(bool emitEvents)
    {
        foreach (var ops in _ops.Values)
        {
            var prev = ops.OwnerPlayerId;
            var cur = _market.ControllingOwnerOf(ops.Ticker);
            if (prev == cur)
                continue;
            ops.OwnerPlayerId = cur;
            if (cur is { } boss)
            {
                var first = !ops.EverOwned;
                ops.EverOwned = true;
                if (ops.ControlSinceDay <= 0)
                    ops.ControlSinceDay = _market.CurrentDay;
                if (emitEvents)
                    OwnershipAcquired?.Invoke(ops.Ticker, boss, first);
            }
            else
            {
                ops.ActiveJobId = null;
                if (prev is { } oldBoss && emitEvents)
                    OwnershipRelinquished?.Invoke(ops.Ticker, oldBoss);
            }
        }
    }

    private static bool IsUntouched(CompanyOpsState ops) =>
        !ops.EverOwned && ops.OwnerPlayerId is null && ops.BoughtUpgradeIds.Count == 0 && ops.Treasury == 0 && ops.Buzz == 0;

    public SavedBusinessWorldState SaveState()
    {
        var dto = new SavedBusinessWorldState
        {
            LastSteppedDay = _lastSteppedDay,
            RngState = _rng.State,
            ActiveRegionalAgendaTicker = ActiveRegionalAgendaTicker
        };
        foreach (var ops in _ops.Values.Where(o => !IsUntouched(o)))
            dto.Companies.Add(ToSaved(ops));
        return dto;
    }

    public static SavedCompanyOpsState ToSaved(CompanyOpsState ops) => new()
    {
        Ticker = ops.Ticker,
        OwnerPlayerId = ops.OwnerPlayerId,
        ControlSinceDay = ops.ControlSinceDay,
        EverOwned = ops.EverOwned,
        Buzz = ops.Buzz,
        QuarterBuzz = ops.QuarterBuzz,
        Treasury = ops.Treasury,
        LastProfit = ops.LastProfit,
        OfficePrestige = ops.OfficePrestige,
        BoughtUpgradeIds = ops.BoughtUpgradeIds.OrderBy(x => x, StringComparer.Ordinal).ToList(),
        ActiveMemoId = ops.ActiveMemoId,
        MemoArrivedDay = ops.MemoArrivedDay,
        LastMemoDay = ops.LastMemoDay,
        ActiveJobId = ops.ActiveJobId,
        JobsDay = ops.JobsDay,
        JobsDoneToday = ops.JobsDoneToday.OrderBy(x => x, StringComparer.Ordinal).ToList(),
        MomentsDay = ops.MomentsDay,
        MomentsClaimed = ops.MomentsClaimed,
        AllowCoopVisitors = ops.AllowCoopVisitors,
        ConsecutiveBeats = ops.ConsecutiveBeats,
        LastQuarterVerdict = ops.LastQuarterVerdict,
        LastPerkClaimDay = ops.LastPerkClaimDay,
        RecentLogs = new List<string>(ops.RecentLogs)
    };

    /// <summary>Companies present in the snapshot and touched since start (for LAN snapshots).</summary>
    public IEnumerable<CompanyOpsState> TouchedCompanies() => _ops.Values.Where(o => !IsUntouched(o));

    public void LoadState(SavedBusinessWorldState? dto)
    {
        if (dto is null)
        {
            SyncOwnersFromMarket(emitEvents: false);
            return;
        }

        _lastSteppedDay = Math.Max(1, dto.LastSteppedDay);
        if (dto.RngState != 0)
            _rng.Restore(dto.RngState);
        ActiveRegionalAgendaTicker = dto.ActiveRegionalAgendaTicker;

        foreach (var s in dto.Companies)
        {
            if (!_ops.TryGetValue(s.Ticker, out var ops))
                continue;
            ops.OwnerPlayerId = s.OwnerPlayerId;
            ops.ControlSinceDay = s.ControlSinceDay;
            ops.EverOwned = s.EverOwned;
            ops.Buzz = Math.Max(0, s.Buzz);
            ops.QuarterBuzz = Math.Max(0, s.QuarterBuzz);
            ops.Treasury = Math.Max(0, s.Treasury);
            ops.LastProfit = Math.Max(0, s.LastProfit);
            ops.OfficePrestige = Math.Clamp(s.OfficePrestige, 0, 100);
            ops.BoughtUpgradeIds.Clear();
            foreach (var u in s.BoughtUpgradeIds)
                ops.BoughtUpgradeIds.Add(u);
            ops.ActiveMemoId = s.ActiveMemoId is { } memo && _config.Memo(memo) is not null ? memo : null;
            ops.MemoArrivedDay = s.MemoArrivedDay;
            ops.LastMemoDay = s.LastMemoDay;
            ops.ActiveJobId = s.ActiveJobId is { } job && _config.Job(job) is not null ? job : null;
            ops.JobsDay = s.JobsDay;
            ops.JobsDoneToday.Clear();
            foreach (var j in s.JobsDoneToday)
                ops.JobsDoneToday.Add(j);
            ops.MomentsDay = s.MomentsDay;
            ops.MomentsClaimed = Math.Max(0, s.MomentsClaimed);
            ops.AllowCoopVisitors = s.AllowCoopVisitors;
            ops.ConsecutiveBeats = Math.Max(0, s.ConsecutiveBeats);
            ops.LastQuarterVerdict = s.LastQuarterVerdict ?? "";
            ops.LastPerkClaimDay = s.LastPerkClaimDay;
            ops.RecentLogs.Clear();
            foreach (var line in s.RecentLogs.Take(6))
                ops.RecentLogs.Add(line);
        }

        SyncOwnersFromMarket(emitEvents: false);
    }
}
