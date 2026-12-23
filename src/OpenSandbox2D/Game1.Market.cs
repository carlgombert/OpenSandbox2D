using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Market;
using OpenSandbox2D.Net;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Ui.Desktop;

namespace OpenSandbox2D;

/// <summary>
/// Host glue for in-game computers and the regional stock exchange: loads content/data/market/*.json,
/// steps <see cref="MarketEngine"/> on WorldClock, routes EventBus game events into market shocks,
/// opens/closes <see cref="DesktopScene"/> through SceneManager, and handles LAN market sync.
/// </summary>
public partial class Game1
{
    private const float LanMarketSyncInterval = 2.0f;

    private MarketConfig _marketConfig = new();
    private MarketEngine _market = null!;
    private WorldScene? _suspendedWorld;
    private float _lanMarketTimer;

    private bool IsDesktopOpen => _scenes.Current is DesktopScene;

    private void LoadMarket()
    {
        var marketDir = Path.Combine(_dataDir, "market");
        _marketConfig = MarketDataLoader.LoadFromDirectory(marketDir);
        ResetMarket(seed: CreateSessionMarketSeed());

        _events.Subscribe<OpenComputerRequest>(OnOpenComputer);
        _events.Subscribe<CloseComputerRequest>(OnCloseComputer);
        _events.Subscribe<MarketGameEvent>(OnMarketGameEvent);
        _events.Subscribe<StartRideRequest>(OnMarketTrainRide);
        _events.Subscribe<DetentionRequest>(OnMarketDetention);
        _events.Subscribe<FactoryShiftSettledEvent>(OnMarketFactoryShift);
        _events.Subscribe<FishSoldEvent>(OnMarketFishSold);
        _events.Subscribe<AquariumDefenseCompletedEvent>(OnMarketAquariumDefense);

        _log.Info($"Market: {_marketConfig.Stocks.Count} stocks, {_marketConfig.Sectors.Count} sectors, {_marketConfig.GameEvents.Count} game-event rules");
    }

    private void UnloadMarket()
    {
        _events.Unsubscribe<OpenComputerRequest>(OnOpenComputer);
        _events.Unsubscribe<CloseComputerRequest>(OnCloseComputer);
        _events.Unsubscribe<MarketGameEvent>(OnMarketGameEvent);
        _events.Unsubscribe<StartRideRequest>(OnMarketTrainRide);
        _events.Unsubscribe<DetentionRequest>(OnMarketDetention);
        _events.Unsubscribe<FactoryShiftSettledEvent>(OnMarketFactoryShift);
        _events.Unsubscribe<FishSoldEvent>(OnMarketFishSold);
        _events.Unsubscribe<AquariumDefenseCompletedEvent>(OnMarketAquariumDefense);
    }

    /// <summary>The Seasons calendar's season for a clock day, so harvest and seasonal drift follow the world.</summary>
    private MarketSeason? CalendarMarketSeason(int clockDay) =>
        _calendar is { } c ? WeatherMarketSignal.ToMarketSeason(c.DateOf(c.AbsoluteFor(clockDay)).Season) : null;

    private static ulong CreateSessionMarketSeed() =>
        unchecked((ulong)DateTime.UtcNow.Ticks ^ (ulong)Environment.TickCount64 * 0x9E3779B97F4A7C15UL);

    private void ResetMarket(ulong? seed = null)
    {
        var s = seed ?? CreateSessionMarketSeed();
        _market = new MarketEngine(_marketConfig, s, seedHistory: true, startDay: _clock.Day, startHour: _clock.Hour)
        {
            SeasonSource = CalendarMarketSeason
        };
        _lanMarketTimer = 0f;
        if (_businessConfig.Companies.Count > 0)
            ResetBusiness(s);
    }

    private void CloseDesktopIfOpen()
    {
        if (_scenes.Current is not DesktopScene)
        {
            ReleaseSuspendedWorld();
            return;
        }

        if (_suspendedWorld is not null)
        {
            var back = _suspendedWorld;
            _suspendedWorld = null;
            _scenes.ChangeScene(back);
            _scenes.ApplyPending();
        }
    }

    /// <summary>Forget a world held for the desktop without returning to it, tearing it down properly.</summary>
    private void ReleaseSuspendedWorld()
    {
        if (_suspendedWorld is not { } held)
            return;
        _suspendedWorld = null;
        if (!held.HeldForOverlay || ReferenceEquals(_scenes.Current, held))
            return;
        held.HeldForOverlay = false;
        held.Exit();
    }

    private void TickMarket(float dt)
    {
        if (_market is null || IsLanGuest)
            return;

        _market.AdvanceTo(_clock.Day, _clock.Hour);

        // Watch all JSON-configured mission & story flag rules (idempotent inside MarketEngine)
        if (_storyState is not null)
        {
            foreach (var rule in _marketConfig.GameEvents)
            {
                if (rule.SubjectId is not null &&
                    string.Equals(rule.EventType, "story_flag", StringComparison.OrdinalIgnoreCase) &&
                    _storyState.HasFlag(rule.SubjectId))
                {
                    _market.TriggerGameEvent("story_flag", rule.MapId, rule.SubjectId);
                }
            }
        }

        // Credit quarterly dividends to wallets (local or LAN guests)
        foreach (var div in _market.DrainPendingDividends())
        {
            if (div.PlayerId == LocalNetId)
            {
                _wallet.Add(div.TotalCash);
                _gameHud.Toast(new HudToast($"Dividend +${div.TotalCash} ({div.Ticker})", "ui_coin"));
            }
            else if (IsLanHost && _netHost is not null)
            {
                _netHost.Send(div.PlayerId, new MarketDividendMessage(div.Ticker, div.Shares, div.TotalCash));
            }
        }

        // Periodic LAN market broadcast from host
        if (IsLanHost && _netHost is not null && _netHost.GuestIds.Any())
        {
            _lanMarketTimer += dt;
            if (_lanMarketTimer >= LanMarketSyncInterval)
            {
                _lanMarketTimer = 0f;
                BroadcastMarketSnapshots();
            }
        }
    }

    // ------------------------------------------------------------------ desktop scene open/close

    private void OnOpenComputer(OpenComputerRequest req)
    {
        if (_dialogue.IsActive || _cutscene.Active || _scenes.Current is not WorldScene world)
            return;

        _suspendedWorld = world;
        world.HeldForOverlay = true;   // the desktop hands back to this same world: don't dispose it on the way out
        var label = _locationNames is not null ? _locationNames.For(req.MapId) : req.TerminalNameEn;
        var focusTicker = req.FocusBusinessTicker ?? ResolveOfficeTickerForMap(req.MapId);
        var desktop = CreateDesktopScene(req.PlayerId, label, openStocksOnStart: true, focusBusinessTicker: focusTicker);
        _scenes.ChangeScene(desktop);
        _scenes.ApplyPending();
        SyncCursorVisibility(forceSdl: true);
        _log.Info($"Scene -> Desktop ({label})");
    }

    private void OnCloseComputer(CloseComputerRequest _)
    {
        if (_suspendedWorld is not null)
        {
            var world = _suspendedWorld;
            _suspendedWorld = null;
            _scenes.ChangeScene(world);
            _scenes.ApplyPending();
            SyncCursorVisibility(forceSdl: true);
            _log.Info($"Scene -> World ({world.Map.Id})");
        }
    }

    private DesktopScene CreateDesktopScene(int playerId, string terminalName, bool openStocksOnStart, string? focusBusinessTicker = null) =>
        new(
            _events,
            _market,
            _uiPainter,
            playerId,
            terminalName,
            getPlayerId: () => LocalNetId,
            getCash: () => _wallet.Balance,
            executeTrade: ExecuteLocalOrLanTrade,
            isLanGuest: () => IsLanGuest,
            sfx: _sfx,
            openStocksOnStart: openStocksOnStart,
            business: _business,
            executeBusinessAction: ExecuteLocalOrLanBusinessAction,
            focusBusinessTicker: focusBusinessTicker,
            startBusinessJob: StartBusinessJobFromDesk,
            businessJobsRun: () => BusinessJobsRun);

    private TradeResult ExecuteLocalOrLanTrade(string ticker, bool isBuy, int shares)
    {
        if (IsLanGuest && _netClient is not null)
        {
            _netClient.Send(new MarketTradeRequestMessage(LocalNetId, ticker, isBuy, shares, _wallet.Balance));
            return new TradeResult(true, "Order submitted to exchange...", ticker, isBuy, shares, _market.GetPrice(ticker), 0, 0, 0);
        }

        var res = _market.ExecuteTrade(LocalNetId, ticker, isBuy, shares, _wallet);
        if (res.Ok && IsLanHost)
        {
            BroadcastMarketSnapshots();
            BroadcastBusinessSnapshots();
        }
        return res;
    }

    // ------------------------------------------------------------------ EventBus -> market shocks

    private void OnMarketGameEvent(MarketGameEvent e)
    {
        if (IsLanGuest || _market is null)
            return;
        _market.TriggerGameEvent(e.EventType, e.MapId, e.SubjectId, e.Strength);
    }

    private void OnMarketTrainRide(StartRideRequest req)
    {
        if (IsLanGuest || _market is null)
            return;
        _market.TriggerGameEvent("train_ride", subjectId: req.ToStationId);
    }

    private void OnMarketDetention(DetentionRequest req)
    {
        if (IsLanGuest || _market is null)
            return;
        _market.TriggerGameEvent("police_detained", mapId: req.FromMapId);
    }

    private void OnMarketFactoryShift(FactoryShiftSettledEvent e)
    {
        if (IsLanGuest || _market is null || e.Reason == Factory.ShiftEndReason.WalkedOff)
            return;
        _market.TriggerGameEvent("factory_shift", mapId: "interior_pressworks_factory");
    }

    private void OnMarketFishSold(FishSoldEvent e)
    {
        if (IsLanGuest || _market is null || e.FishCount <= 0)
            return;
        _market.TriggerGameEvent("fish_sold", mapId: "interior_aquarium");
    }

    private void OnMarketAquariumDefense(AquariumDefenseCompletedEvent _)
    {
        if (IsLanGuest || _market is null)
            return;
        _market.TriggerGameEvent("aquarium_defense", mapId: "interior_aquarium");
    }

    // ------------------------------------------------------------------ LAN host & guest handlers

    private void SendMarketSnapshotTo(int guestNetId)
    {
        if (_netHost is null || _market is null)
            return;
        _netHost.Send(guestNetId, BuildMarketSnapshotFor(guestNetId));
    }

    private void BroadcastMarketSnapshots()
    {
        if (_netHost is null || _market is null)
            return;
        foreach (var id in _netHost.GuestIds)
            _netHost.Send(id, BuildMarketSnapshotFor(id));
    }

    private MarketSnapshotMessage BuildMarketSnapshotFor(int playerId)
    {
        var factors = _market.Factors.Select(kv => new MarketFactorNet(kv.Key, kv.Value)).ToList();
        var quotes = _market.GetAllQuotes();
        var stocks = quotes.Select(q => new MarketStockNet(
            q.Def.Ticker, q.Price, q.PrevClose, q.DayOpen, q.DayHigh, q.DayLow, q.DayVolume, q.VolMultiplier * q.VolMultiplier,
            _market.TotalPlayerShares(q.Def.Ticker), _market.ControllingOwnerOf(q.Def.Ticker) ?? -1)).ToList();
        var news = _market.News.TakeLast(24).Select(n => new MarketNewsNet(
            n.Id, n.Day, n.Hour, n.HeadlineEn, n.Category, n.Ticker ?? "", n.SectorId ?? "", n.IsGameEvent)).ToList();
        var pf = _market.GetPortfolio(playerId);
        var holdings = pf.Holdings.Select(h => new MarketHoldingNet(h.Ticker, h.Shares, h.AvgCost)).ToList();
        return new MarketSnapshotMessage(_market.TotalHours, _market.MarketMood, factors, stocks, news, holdings, pf.RealisedPnL, pf.DividendsReceived);
    }

    private bool HandleHostMarketNetMessage(int netId, NetMessage message)
    {
        if (message is not MarketTradeRequestMessage req || _netHost is null)
            return false;

        // Validate against guest's reported wallet balance using a temporary wallet mirror;
        // guest applies the exact CashDelta returned by host.
        var tempWallet = new Wallet(Math.Max(0, req.WalletBalance));
        var res = _market.ExecuteTrade(netId, req.Ticker, req.IsBuy, req.Shares, tempWallet);
        _netHost.Send(netId, new MarketTradeResultMessage(
            res.Ok, res.MessageEn, res.Ticker, res.IsBuy, res.Shares, res.FillPrice, res.Fee, res.CashDelta, res.RealisedPnL));
        BroadcastMarketSnapshots();
        return true;
    }

    private bool HandleGuestMarketNetMessage(NetMessage message)
    {
        switch (message)
        {
            case MarketSnapshotMessage snap:
                _market.ApplyNetworkSnapshot(
                    snap.TotalHours,
                    snap.MarketMood,
                    snap.Factors.Select(f => (f.Id, f.Value)),
                    snap.Stocks.Select(s => (s.Ticker, s.Price, s.PrevClose, s.DayOpen, s.DayHigh, s.DayLow, s.DayVolume, s.VarianceMult)),
                    snap.News.Select(n => new MarketNewsItem(
                        n.Id, n.Day, n.Hour, n.HeadlineEn, n.Category,
                        string.IsNullOrEmpty(n.Ticker) ? null : n.Ticker,
                        string.IsNullOrEmpty(n.SectorId) ? null : n.SectorId,
                        n.IsGameEvent)),
                    LocalNetId,
                    snap.Holdings.Select(h => (h.Ticker, h.Shares, h.AvgCost)),
                    snap.RealisedPnL,
                    snap.DividendsReceived,
                    snap.Stocks.Select(s => (s.Ticker, s.TotalPlayerShares, s.ControllingOwnerId)));
                return true;

            case MarketTradeResultMessage res:
                if (res.Ok)
                {
                    if (res.CashDelta < 0)
                        _wallet.TrySpend(-res.CashDelta);
                    else if (res.CashDelta > 0)
                        _wallet.Add(res.CashDelta);
                }
                if (_scenes.Current is DesktopScene desktop)
                {
                    desktop.StockApp.NotifyTradeResult(new TradeResult(
                        res.Ok, res.MessageEn, res.Ticker, res.IsBuy, res.Shares, res.FillPrice, res.Fee, res.CashDelta, res.RealisedPnL));
                }
                return true;

            case MarketDividendMessage div:
                _wallet.Add(div.TotalCash);
                _gameHud.Toast(new HudToast($"Dividend +${div.TotalCash} ({div.Ticker})", "ui_coin"));
                return true;
        }

        return false;
    }

    // ------------------------------------------------------------------ screenshot harness staging

    private bool StageHarnessComputer(string ui)
    {
        if (ui.StartsWith("business", StringComparison.OrdinalIgnoreCase))
            return StageHarnessBusiness(ui);

        // Log on from the world and straight back off, like a player: the world must still draw afterwards.
        if (string.Equals(ui, "desktop:return", StringComparison.OrdinalIgnoreCase))
        {
            if (_scenes.Current is not WorldScene world)
                return false;
            OnOpenComputer(new OpenComputerRequest(0, world.Map.Id, "Harness"));
            OnCloseComputer(new CloseComputerRequest(0));
            return true;
        }

        if (!string.Equals(ui, "desktop", StringComparison.OrdinalIgnoreCase) &&
            !ui.StartsWith("stocks", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Deterministic seeded exchange open during trading hours with sample positions and news
        _clock.Restore(3, 11.5f);
        _market = new MarketEngine(_marketConfig, seed: 20030914UL, seedHistory: true, startDay: 3, startHour: 11.5f);
        _wallet.Set(1850);
        // Execute sample buys and one town event so charts, portfolio, and news wire look alive
        _market.ExecuteTrade(0, "RMZ", true, 5, _wallet);
        _market.ExecuteTrade(0, "DNFT", true, 8, _wallet);
        _market.ExecuteTrade(0, "DRF", true, 8, _wallet);
        _market.AdvanceTo(3, 13.0f);
        _market.TriggerGameEvent("business_cleared", mapId: "interior_recwell");
        _market.AdvanceTo(3, 13.75f);

        var openStocks = !string.Equals(ui, "desktop", StringComparison.OrdinalIgnoreCase);
        var desktop = CreateDesktopScene(0, "Your Flat", openStocksOnStart: openStocks);
        if (!openStocks)
        {
            desktop.CloseAllWindows();
            desktop.OpenApp("notes");
        }
        else if (ui.EndsWith(":rivals", StringComparison.OrdinalIgnoreCase))
        {
            desktop.StockApp.SelectTicker("RECW");
            desktop.StockApp.SelectTab(StockAppTab.Rivals);
        }
        else if (ui.EndsWith(":portfolio", StringComparison.OrdinalIgnoreCase))
        {
            desktop.StockApp.SelectTab(StockAppTab.Portfolio);
        }
        else if (ui.EndsWith(":news", StringComparison.OrdinalIgnoreCase))
        {
            desktop.StockApp.SelectTab(StockAppTab.News);
        }
        else if (ui.EndsWith(":economy", StringComparison.OrdinalIgnoreCase))
        {
            desktop.StockApp.SelectTab(StockAppTab.Economy);
        }
        else if (ui.EndsWith(":candles", StringComparison.OrdinalIgnoreCase))
        {
            desktop.StockApp.SetChartMode(candles: true, ChartRange.Days30);
        }
        else if (ui.EndsWith(":line", StringComparison.OrdinalIgnoreCase))
        {
            desktop.StockApp.SetChartMode(candles: false, ChartRange.Days30);
        }

        _scenes.ChangeScene(desktop);
        _scenes.ApplyPending();
        return true;
    }
}
