using OpenSandbox2D.Audio;
using OpenSandbox2D.Business;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Net;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Ui;

namespace OpenSandbox2D;

/// <summary>
/// Host glue for business ownership (more than half of a company's shares): loads content/data/business/*.json,
/// steps <see cref="BusinessEngine"/> daily, opens the owner-only office doors and floor props, sends the owner
/// out on jobs (story missions in the <c>business</c> group), pays them when the mission completes, and handles
/// LAN business actions and snapshots.
/// </summary>
public partial class Game1
{
    private BusinessConfig _businessConfig = new();
    private BusinessEngine _business = null!;

    private void LoadBusiness()
    {
        var dir = Path.Combine(_dataDir, "business");
        _businessConfig = BusinessDataLoader.LoadFromDirectory(dir);
        ResetBusiness();
        _events.Subscribe<MissionCompletedEvent>(OnBusinessMissionCompleted);
        _log.Info($"Business: {_businessConfig.Companies.Count} companies, {_businessConfig.Upgrades.Count} projects, " +
                  $"{_businessConfig.Memos.Count} messages, {_businessConfig.Jobs.Count} jobs, {_businessConfig.Moments.Count} moments");
    }

    private void ResetBusiness(ulong? seed = null)
    {
        _business?.Detach();
        var s = seed ?? CreateSessionMarketSeed();
        _business = new BusinessEngine(
            _businessConfig,
            _market,
            seed: s,
            isNpcDead: id => _npcWorld?.Find(id) is { IsDead: true });

        _business.OwnershipAcquired += OnBusinessOwnershipAcquired;
        _business.OwnershipRelinquished += OnBusinessOwnershipRelinquished;
        _business.MemoArrived += OnBusinessMemoArrived;
        _business.StarGained += OnBusinessStarGained;
        _bizJobScores.Clear();
        SyncOwnershipDialogueFlags();
    }

    private void TickBusiness()
    {
        if (_business is null)
            return;

        // Office decor prestige feeds the company the office belongs to.
        if (_scenes.Current is WorldScene w && w.DecorPrestigeScore() is { } score)
            _business.SetOfficePrestigeForMap(w.Map.Id, score);

        if (IsLanGuest)
            return;

        _business.AdvanceToDay(_clock.Day);
    }

    /// <summary>Hooks a world scene up to business ownership: owner-only office doors and bought floor upgrades.</summary>
    private void WireBusinessWorld(WorldScene world)
    {
        var mapId = world.Map.Id;
        world.BusinessPropsKey = () => _business is null ? "" : _business.WorldPropsSignature(mapId, LocalNetId);
        world.BusinessPropsApply = objects => _business is null ? objects : _business.ApplyWorldProps(mapId, objects, LocalNetId);
        world.BusinessDoors = () => _business is null
            ? Array.Empty<OpenSandbox2D.World.Door>()
            : _business.GetActiveOfficeDoors(mapId, LocalNetId)
                .Select(d => new OpenSandbox2D.World.Door(d.DoorX, d.DoorY, d.TargetOfficeMapId, d.OfficeSpawnX, d.OfficeSpawnY))
                .ToList();
    }

    private void OnBusinessOwnershipAcquired(string ticker, int ownerId, bool firstTimeEver)
    {
        SyncOwnershipDialogueFlags();

        if (ownerId == LocalNetId)
        {
            var name = _marketConfig.Stock(ticker)?.DisplayShortName ?? ticker;
            var def = _businessConfig.Company(ticker);
            var officeHint = def is { IsRegional: true }
                ? "Its office is in the Regional Holdings suite at Administration."
                : "The office door inside is open to you now.";
            _gameHud.Toast(new HudToast($"You run {name}. {officeHint}", "ui_coin"));
            _sfx?.Play(WorldSfx.CoinPickup);
        }

        if (IsLanHost)
            BroadcastBusinessSnapshots();
        RefreshActiveWorldBusinessState();
    }

    private void OnBusinessOwnershipRelinquished(string ticker, int prevOwnerId)
    {
        SyncOwnershipDialogueFlags();

        if (prevOwnerId == LocalNetId)
        {
            var name = _marketConfig.Stock(ticker)?.DisplayShortName ?? ticker;
            _gameHud.Toast(new HudToast($"Sold controlling stake in {name}"));
        }

        if (IsLanHost)
            BroadcastBusinessSnapshots();
        RefreshActiveWorldBusinessState();
    }

    private void OnBusinessMemoArrived(string ticker, int ownerId, BusinessMemoDef memo)
    {
        if (ownerId == LocalNetId)
        {
            var name = _marketConfig.Stock(ticker)?.DisplayShortName ?? ticker;
            _gameHud.Toast(new HudToast($"Message from {name}: {memo.TitleEn}", "ui_bag"));
        }

        if (IsLanHost)
            BroadcastBusinessSnapshots();
    }

    private void OnBusinessStarGained(string ticker, int ownerId, int stars)
    {
        if (ownerId == LocalNetId)
        {
            var name = _marketConfig.Stock(ticker)?.DisplayShortName ?? ticker;
            _gameHud.Toast(new HudToast($"{name} earned its {Ordinal(stars)} star. The safe fills faster.", "ui_coin"));
            _sfx?.Play(WorldSfx.CoinPickup);
        }
        if (IsLanHost)
            BroadcastBusinessSnapshots();
    }

    private static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", _ => "fifth" };

    private void SyncOwnershipDialogueFlags()
    {
        if (_business is null || _dialogueContext is null)
            return;

        foreach (var stock in _marketConfig.Stocks)
        {
            var flag = $"owns_{stock.Ticker.ToLowerInvariant()}";
            if (_business.GetOps(stock.Ticker)?.OwnerPlayerId == LocalNetId)
                _dialogueContext.SetFlag(flag);
            else
                _dialogueContext.ClearFlag(flag);
        }

        if (_business.OwnsAny(LocalNetId))
            _dialogueContext.SetFlag("owns_any_business");
        else
            _dialogueContext.ClearFlag("owns_any_business");
    }

    private void RefreshActiveWorldBusinessState()
    {
        if (_scenes.Current is WorldScene active)
            active.RefreshStoryProps();
        else if (_suspendedWorld is not null)
            _suspendedWorld.RefreshStoryProps();
    }

    private BusinessActionResult ExecuteLocalOrLanBusinessAction(
        string ticker, BusinessActionKind kind, string? arg, int intArg)
    {
        if (IsLanGuest && _netClient is not null)
        {
            _netClient.Send(new BusinessActionRequestMessage(
                LocalNetId, ticker, (byte)kind, arg ?? "", intArg, _wallet.Balance));
            return new BusinessActionResult(true, "Sent to the host...");
        }

        var dropping = kind == BusinessActionKind.CancelJob ? _business.ActiveJobOf(LocalNetId)?.Job : null;
        var res = _business.ExecuteAction(LocalNetId, ticker, kind, arg, intArg, _wallet);
        if (res.Ok)
        {
            if (dropping is not null)
                StopBusinessJobMission(dropping);
            RefreshActiveWorldBusinessState();
            if (IsLanHost)
                BroadcastBusinessSnapshots();
        }
        return res;
    }

    // ------------------------------------------------------------------ Owner Perks Helpers

    private bool OwnsBusinessLocally(string ticker) =>
        _business is not null && _business.GetOps(ticker)?.OwnerPlayerId == LocalNetId;

    private string? ResolveOfficeTickerForMap(string mapId)
    {
        if (_business is null)
            return null;
        if (string.Equals(mapId, BusinessEngine.RegionalHoldingsMapId, StringComparison.OrdinalIgnoreCase))
        {
            if (_business.ActiveRegionalAgendaTicker is { } agenda &&
                _business.GetOps(agenda)?.OwnerPlayerId == LocalNetId)
                return agenda;
            return _business.OwnedBy(LocalNetId).FirstOrDefault(o => _business.IsRegionalTicker(o.Ticker))?.Ticker;
        }
        return _businessConfig.CompanyByOfficeMap(mapId)?.Ticker;
    }

    // ------------------------------------------------------------------ LAN Host & Guest Business Sync

    private void SendBusinessSnapshotTo(int guestNetId)
    {
        if (_netHost is null || _business is null)
            return;
        _netHost.Send(guestNetId, BuildBusinessSnapshot());
    }

    private void BroadcastBusinessSnapshots()
    {
        if (_netHost is null || _business is null)
            return;
        var snap = BuildBusinessSnapshot();
        foreach (var id in _netHost.GuestIds)
            _netHost.Send(id, snap);
    }

    private BusinessSnapshotMessage BuildBusinessSnapshot()
    {
        var list = new List<BusinessCompanyNet>();
        foreach (var stock in _marketConfig.Stocks)
        {
            var ops = _business.GetOps(stock.Ticker);
            if (ops is null)
                continue;
            if (!ops.EverOwned && ops.OwnerPlayerId is null && ops.BoughtUpgradeIds.Count == 0 && ops.Treasury == 0)
                continue;

            list.Add(new BusinessCompanyNet(
                ops.Ticker,
                ops.OwnerPlayerId ?? -1,
                ops.ControlSinceDay,
                ops.Buzz,
                ops.QuarterBuzz,
                ops.Treasury,
                ops.LastProfit,
                ops.OfficePrestige,
                ops.BoughtUpgradeIds.OrderBy(x => x, StringComparer.Ordinal).ToList(),
                ops.ActiveMemoId ?? "",
                ops.ActiveJobId ?? "",
                ops.JobsDay,
                ops.JobsDoneToday.ToList(),
                ops.MomentsDay,
                ops.MomentsClaimed,
                ops.AllowCoopVisitors,
                ops.ConsecutiveBeats,
                ops.LastQuarterVerdict));
        }

        return new BusinessSnapshotMessage(list);
    }

    private bool HandleHostBusinessNetMessage(int netId, NetMessage message)
    {
        if (message is not BusinessActionRequestMessage req || _netHost is null || _business is null)
            return false;

        var tempWallet = new Wallet(Math.Max(0, req.WalletBalance));
        var res = _business.ExecuteAction(netId, req.Ticker, (BusinessActionKind)req.ActionKind,
            string.IsNullOrEmpty(req.Arg) ? null : req.Arg, req.IntArg, tempWallet);
        _netHost.Send(netId, new BusinessActionResultMessage(res.Ok, res.MessageEn, res.CashDelta));
        if (res.Ok)
        {
            RefreshActiveWorldBusinessState();
            BroadcastBusinessSnapshots();
        }
        return true;
    }

    private bool HandleGuestBusinessNetMessage(NetMessage message)
    {
        if (_business is null)
            return false;

        switch (message)
        {
            case BusinessSnapshotMessage snap:
            {
                var dto = new SavedBusinessWorldState { LastSteppedDay = _clock.Day };
                foreach (var c in snap.Companies)
                {
                    dto.Companies.Add(new SavedCompanyOpsState
                    {
                        Ticker = c.Ticker,
                        OwnerPlayerId = c.OwnerPlayerId >= 0 ? c.OwnerPlayerId : null,
                        ControlSinceDay = c.ControlSinceDay,
                        EverOwned = true,
                        Buzz = c.Buzz,
                        QuarterBuzz = c.QuarterBuzz,
                        Treasury = c.Treasury,
                        LastProfit = c.LastProfit,
                        OfficePrestige = c.OfficePrestige,
                        BoughtUpgradeIds = c.BoughtUpgrades.ToList(),
                        ActiveMemoId = string.IsNullOrEmpty(c.ActiveMemoId) ? null : c.ActiveMemoId,
                        ActiveJobId = string.IsNullOrEmpty(c.ActiveJobId) ? null : c.ActiveJobId,
                        JobsDay = c.JobsDay,
                        JobsDoneToday = c.JobsDone.ToList(),
                        MomentsDay = c.MomentsDay,
                        MomentsClaimed = c.MomentsClaimed,
                        AllowCoopVisitors = c.AllowCoopVisitors,
                        ConsecutiveBeats = c.ConsecutiveBeats,
                        LastQuarterVerdict = c.LastQuarterVerdict
                    });
                }
                _business.LoadState(dto);
                SyncOwnershipDialogueFlags();
                RefreshActiveWorldBusinessState();
                return true;
            }

            case BusinessActionResultMessage res:
                if (res.Ok)
                {
                    if (res.CashDelta < 0)
                        _wallet.TrySpend(-res.CashDelta);
                    else if (res.CashDelta > 0)
                        _wallet.Add(res.CashDelta);
                }
                if (_scenes.Current is DesktopScene desktop)
                    desktop.BusinessApp?.NotifyActionResult(new BusinessActionResult(res.Ok, res.MessageEn, res.CashDelta));
                return true;
        }

        return false;
    }
}
