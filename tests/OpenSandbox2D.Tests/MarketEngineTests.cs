using System.Text.Json;
using OpenSandbox2D.Decor;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Market;
using OpenSandbox2D.Net;
using OpenSandbox2D.Save;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class MarketEngineTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "data", "market")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root containing content/data/market.");
    }

    private static MarketConfig LoadConfig() =>
        MarketDataLoader.LoadFromDirectory(Path.Combine(RepoRoot(), "content", "data", "market"));

    // ---------------------------------------------------------------- rebounds after in-game events

    private const string ReboundTicker = "RECW";

    /// <summary>The shipped market with one test rule: a hit on RecWell with the given lasting share.</summary>
    private static MarketConfig WithTestRule(double permanentShare, double followUpChance = 0.0)
    {
        var cfg = LoadConfig();
        var rule = new GameEventRule("test_hit", "test_hit", null, null, 0, 24,
            new[] { new ShockTarget(ReboundTicker, null, null, -0.1) }, new[] { "Test incident at RecWell" },
            PermanentShare: permanentShare, RecoveryHalfLifeHours: 24, FollowUpChance: followUpChance);
        return new MarketConfig
        {
            Exchange = cfg.Exchange,
            Factors = cfg.Factors,
            Sectors = cfg.Sectors,
            Links = cfg.Links,
            Stocks = cfg.Stocks,
            Ambient = cfg.Ambient,
            Rumours = cfg.Rumours,
            GameEvents = new[] { rule },
            Text = cfg.Text
        };
    }

    [Fact]
    public void TemporaryEventDropRecovers_PermanentOneStays()
    {
        // Same seed, same random draws: the two runs differ only in how much of the hit is lasting.
        var temporary = new MarketEngine(WithTestRule(0.0), 11UL, seedHistory: false, startDay: 3, startHour: 10f);
        var lasting = new MarketEngine(WithTestRule(1.0), 11UL, seedHistory: false, startDay: 3, startHour: 10f);
        var before = temporary.GetPrice(ReboundTicker);
        Assert.Equal("test_hit", temporary.TriggerGameEvent("test_hit"));
        Assert.Equal("test_hit", lasting.TriggerGameEvent("test_hit"));
        Assert.Equal(lasting.GetPrice(ReboundTicker), temporary.GetPrice(ReboundTicker), 6);
        Assert.True(temporary.GetPrice(ReboundTicker) < before, "the hit lands at once in both");

        // ~11 recovery half-lives later the temporary hit has come back; the lasting one has not.
        temporary.AdvanceTo(14, 12f);
        lasting.AdvanceTo(14, 12f);
        var hit = 0.1 * temporary.Config.Exchange.GameEventImpactScale;
        var gap = Math.Log(temporary.GetPrice(ReboundTicker) / lasting.GetPrice(ReboundTicker));
        // The spread of the permanent share (±0.12) can keep up to 12% of the hit in either run.
        Assert.InRange(gap, hit * 0.8, hit * 1.1);
    }

    [Fact]
    public void RepeatedIncidentsAtOneCompanyDoMoreLastingDamage()
    {
        var ex = LoadConfig().Exchange;
        Assert.Equal(0.2, MarketEngine.RepeatedPermanentShare(0.2, 0, ex), 6);
        Assert.Equal(0.2 + ex.RepeatPermanentStep, MarketEngine.RepeatedPermanentShare(0.2, 1, ex), 6);
        Assert.Equal(ex.MaxPermanentShare, MarketEngine.RepeatedPermanentShare(0.2, 20, ex), 6);
        // News that is already all lasting (a harvest) is never capped down.
        Assert.Equal(1.0, MarketEngine.RepeatedPermanentShare(1.0, 3, ex), 6);
    }

    [Fact]
    public void FollowUpBadNewsArrivesADayOrTwoLater()
    {
        var engine = new MarketEngine(WithTestRule(0.2, followUpChance: 1.0), 5UL, seedHistory: false, startDay: 3, startHour: 10f);
        engine.TriggerGameEvent("test_hit");
        var name = engine.Config.Stocks.First(s => s.Ticker == ReboundTicker).NameEn;
        var expected = engine.Config.Text.FollowUp.Select(f => f.Replace("{name}", name)).ToHashSet();
        bool HasFollowUp() => engine.News.Any(n => expected.Contains(n.HeadlineEn));
        engine.AdvanceTo(3, 10f + (float)engine.Config.Exchange.FollowUpMinHours - 1f);
        Assert.False(HasFollowUp());
        engine.AdvanceTo(6, 12f);
        Assert.True(HasFollowUp());
    }

    [Fact]
    public void RepeatedArenaMatchesMoveTheStockLessEachTime()
    {
        Assert.Equal(1.0, MarketEngine.RepeatFadeScale(0.55, 0), 6);
        Assert.Equal(0.55, MarketEngine.RepeatFadeScale(0.55, 1), 6);
        Assert.Equal(0.55 * 0.55, MarketEngine.RepeatFadeScale(0.55, 2), 6);
        Assert.Equal(1.0, MarketEngine.RepeatFadeScale(1.0, 5), 6);

        var cfg = LoadConfig();
        var arena = cfg.GameEvents.Single(r => r.EventType == "arena_match");
        Assert.InRange(cfg.Exchange.PersistenceFor(arena).RepeatFade, 0.3, 0.8);

        // In the engine: fire the shipped rule every 7 game hours (past its cooldown) and watch the bumps shrink.
        var engine = new MarketEngine(cfg, 3UL, seedHistory: false, startDay: 3, startHour: 9.5f);
        var fair = new List<double>();
        for (var i = 0; i < 3; i++)
        {
            var before = engine.SaveState().Stocks.Single(s => s.Ticker == "ARNA").FairValue;
            Assert.Equal("arena_match_done", engine.TriggerGameEvent("arena_match", "arena_yard"));
            var after = engine.SaveState().Stocks.Single(s => s.Ticker == "ARNA").FairValue;
            fair.Add(Math.Log(after / before));
            engine.AdvanceTo(3 + (i + 1) * 7 / 24, 9.5f + ((i + 1) * 7) % 24);
        }

        Assert.True(fair[0] > 0.05, $"first match lifts ARNA ({fair[0]:0.000})");
        Assert.Equal(fair[0] * 0.55, fair[1], 3);
        Assert.Equal(fair[0] * 0.55 * 0.55, fair[2], 3);
    }

    [Fact]
    public void RecoveryInProgressSurvivesSaveAndLoad()
    {
        var a = new MarketEngine(WithTestRule(0.0), 21UL, seedHistory: false, startDay: 3, startHour: 10f);
        a.TriggerGameEvent("test_hit");
        a.AdvanceTo(3, 15f);
        var b = new MarketEngine(WithTestRule(0.0), 99UL, seedHistory: false, startDay: 3, startHour: 10f);
        b.LoadState(a.SaveState());
        a.AdvanceTo(9, 12f);
        b.AdvanceTo(9, 12f);
        Assert.Equal(a.GetPrice(ReboundTicker), b.GetPrice(ReboundTicker), 6);
    }

    [Fact]
    public void MarketSeasonFollowsAttachedCalendar()
    {
        var engine = new MarketEngine(LoadConfig(), 7UL, seedHistory: false)
        {
            SeasonSource = day => day >= 11 ? MarketSeason.Summer : MarketSeason.Spring
        };
        Assert.Equal(MarketSeason.Spring, engine.SeasonFor(10));
        Assert.Equal(MarketSeason.Summer, engine.SeasonFor(11));
        engine.SeasonSource = null;   // no calendar: the exchange's own season length
        Assert.Equal(MarketSeason.Spring, engine.SeasonFor(11));
    }

    [Fact]
    public void LoadConfig_HasPlausibleRegionalEconomyData()
    {
        var cfg = LoadConfig();
        Assert.Equal("Dniester Regional Exchange", cfg.Exchange.NameEn);
        Assert.True(cfg.Stocks.Count >= 12);
        Assert.True(cfg.Sectors.Count >= 8);
        Assert.True(cfg.Factors.Count >= 5);
        Assert.True(cfg.Links.Count >= 10);
        Assert.True(cfg.Ambient.Count >= 10);
        Assert.True(cfg.Rumours.Count >= 4);
        Assert.True(cfg.GameEvents.Count >= 15);
        Assert.True(cfg.Exchange.GameEventImpactScale > 1.0);

        // Both major off-map regional companies and local in-town companies exist
        Assert.Contains(cfg.Stocks, s => !s.InTown && s.Ticker == "RMZ");
        Assert.Contains(cfg.Stocks, s => !s.InTown && s.Ticker == "DGRES");
        Assert.Contains(cfg.Stocks, s => !s.InTown && s.Ticker == "KVN");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "RPW");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "RHT");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "DRF");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "RECW");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "CMOT");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "CHPT");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "AQR");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "ARNA");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "CLIN");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "IVNF");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "ARMS");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "STYL");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "CTRK");
        Assert.Contains(cfg.Stocks, s => s.InTown && s.Ticker == "MHOT");

        // Every listed stock has at least one direct competitor
        foreach (var stock in cfg.Stocks)
            Assert.NotEmpty(stock.CompetitorTickers);
    }

    [Fact]
    public void CompetitorRipple_ClearingRecWellDropsRecWellAndRalliesRivalFitnessClub()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 4242UL, seedHistory: false, startDay: 2, startHour: 11f);
        var recwBefore = engine.GetPrice("RECW");
        var dnftBefore = engine.GetPrice("DNFT");

        var rule = engine.TriggerGameEvent("business_cleared", mapId: "interior_recwell");
        Assert.Equal("cleared_recwell", rule);

        Assert.True(engine.GetPrice("RECW") < recwBefore * 0.90, "RecWell should plunge after being cleared.");
        Assert.True(engine.GetPrice("DNFT") > dnftBefore * 1.03, "Rival Dniester Fitness should rally when RecWell is hit.");
        Assert.Contains(engine.GetCompetitors("RECW"), c => c.Def.Ticker == "DNFT");
    }

    [Fact]
    public void MissionEvents_MoveTargetedBusinessesAndFlipCompetitors()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 5150UL, seedHistory: false, startDay: 3, startHour: 11f);

        // State Bank heist crashes State Bank and lifts Credit Union
        var pbbBefore = engine.GetPrice("PBB");
        var crdbBefore = engine.GetPrice("CRDB");
        Assert.Equal("story_bank_vault_open", engine.TriggerGameEvent("story_flag", subjectId: "vault_open"));
        Assert.True(engine.GetPrice("PBB") < pbbBefore);
        Assert.True(engine.GetPrice("CRDB") > crdbBefore);

        // Chipotle chicken shortage hurts Chipotle and lifts Dniester Quick Grill
        var chptBefore = engine.GetPrice("CHPT");
        var dngrBefore = engine.GetPrice("DNGR");
        Assert.Equal("mission_chipotle_shortage", engine.TriggerGameEvent("story_flag", subjectId: "chipotle_no_chicken"));
        Assert.True(engine.GetPrice("CHPT") < chptBefore);
        Assert.True(engine.GetPrice("DNGR") > dngrBefore);

        // Rail blockade hurts Rail Freight and lifts Road Haulage
        var drfBefore = engine.GetPrice("DRF");
        var ttrnBefore = engine.GetPrice("TTRN");
        Assert.Equal("story_moscow_blockade", engine.TriggerGameEvent("story_flag", subjectId: "moscow_blockade"));
        Assert.True(engine.GetPrice("DRF") < drfBefore);
        Assert.True(engine.GetPrice("TTRN") > ttrnBefore);
    }

    [Fact]
    public void SeededEngine_IsDeterministicAcrossIdenticalSeedsAndDivergesForDifferentSeeds()
    {
        var cfg = LoadConfig();
        var a = new MarketEngine(cfg, seed: 424242UL, seedHistory: true, startDay: 1, startHour: 9f);
        var b = new MarketEngine(cfg, seed: 424242UL, seedHistory: true, startDay: 1, startHour: 9f);
        var c = new MarketEngine(cfg, seed: 999999UL, seedHistory: true, startDay: 1, startHour: 9f);

        a.AdvanceTo(10, 14.5f);
        b.AdvanceTo(10, 14.5f);
        c.AdvanceTo(10, 14.5f);

        foreach (var stock in cfg.Stocks)
        {
            Assert.Equal(a.GetPrice(stock.Ticker), b.GetPrice(stock.Ticker), precision: 10);
        }

        Assert.Equal(a.News.Count, b.News.Count);
        Assert.Contains(cfg.Stocks, s => Math.Abs(a.GetPrice(s.Ticker) - c.GetPrice(s.Ticker)) > 0.01);
    }

    [Fact]
    public void TradingHoursAndWeekends_GateOrdersAndFreezePriceTicks()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 1001UL, seedHistory: false, startDay: 1, startHour: 8f);
        var wallet = new Wallet(1000);

        // Day 1 (Monday) 08:00 -> closed
        Assert.False(engine.IsOpen);
        var early = engine.ExecuteTrade(0, "RMZ", true, 2, wallet);
        Assert.False(early.Ok);

        // Day 1 10:00 -> open
        engine.AdvanceTo(1, 10f);
        Assert.True(engine.IsOpen);
        var buy = engine.ExecuteTrade(0, "RMZ", true, 2, wallet);
        Assert.True(buy.Ok);

        // Day 6 (Saturday) 12:00 -> weekend closed
        engine.AdvanceTo(6, 12f);
        Assert.Equal(6, engine.Weekday);
        Assert.False(engine.IsOpen);
        var satPrice = engine.GetPrice("RMZ");
        engine.AdvanceTo(7, 15f); // Sunday afternoon
        Assert.False(engine.IsOpen);
        Assert.Equal(satPrice, engine.GetPrice("RMZ"), precision: 10);
        var weekendTrade = engine.ExecuteTrade(0, "RMZ", true, 1, wallet);
        Assert.False(weekendTrade.Ok);

        // Day 8 (Monday) 10:00 -> open again
        engine.AdvanceTo(8, 10f);
        Assert.True(engine.IsOpen);
    }

    [Fact]
    public void PortfolioAccounting_TracksAverageCostRealisedUnrealisedAndPlayerIsolation()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 777UL, seedHistory: false, startDay: 1, startHour: 10f);
        var w0 = new Wallet(2000);
        var w1 = new Wallet(2000);

        // Player 0 buys 4 shares of RMZ
        var b1 = engine.ExecuteTrade(0, "RMZ", true, 4, w0);
        Assert.True(b1.Ok);
        var h0 = engine.GetPortfolio(0).GetHolding("RMZ");
        Assert.NotNull(h0);
        Assert.Equal(4, h0!.Shares);
        var expectedAvg1 = (4 * b1.FillPrice + b1.Fee) / 4.0;
        Assert.Equal(expectedAvg1, h0.AvgCost, precision: 6);
        Assert.Equal(2000 + b1.CashDelta, w0.Balance);

        // Player 1 portfolio stays completely independent
        Assert.Equal(0, engine.GetPortfolio(1).SharesOf("RMZ"));
        var p1Buy = engine.ExecuteTrade(1, "KVN", true, 5, w1);
        Assert.True(p1Buy.Ok);
        Assert.Equal(5, engine.GetPortfolio(1).SharesOf("KVN"));
        Assert.Equal(0, engine.GetPortfolio(0).SharesOf("KVN"));

        // Advance time so price moves, buy 2 more, then sell 3
        engine.AdvanceTo(2, 13f);
        var b2 = engine.ExecuteTrade(0, "RMZ", true, 2, w0);
        Assert.True(b2.Ok);
        Assert.Equal(6, engine.GetPortfolio(0).SharesOf("RMZ"));

        var avgBeforeSell = engine.GetPortfolio(0).GetHolding("RMZ")!.AvgCost;
        var s1 = engine.ExecuteTrade(0, "RMZ", false, 3, w0);
        Assert.True(s1.Ok);
        Assert.Equal(3, engine.GetPortfolio(0).SharesOf("RMZ"));
        var expectedRealised = (3 * s1.FillPrice - s1.Fee) - 3 * avgBeforeSell;
        Assert.Equal(expectedRealised, s1.RealisedPnL, precision: 6);
        Assert.Equal(expectedRealised, engine.GetPortfolio(0).RealisedPnL, precision: 6);

        // Cannot sell more than owned
        var oversell = engine.ExecuteTrade(0, "RMZ", false, 10, w0);
        Assert.False(oversell.Ok);
    }

    [Fact]
    public void ThinlyTradedStock_HasWiderSpreadAndLargerPlayerPriceImpact()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 3030UL, seedHistory: false, startDay: 1, startHour: 10f);
        var rmzDef = cfg.Stock("RMZ")!;
        var rhtDef = cfg.Stock("RHT")!;

        Assert.True(engine.SpreadFor(rhtDef) > engine.SpreadFor(rmzDef));

        var wallet = new Wallet(50000);
        var rhtBefore = engine.GetPrice("RHT");
        var rmzBefore = engine.GetPrice("RMZ");

        // Roughly $1650 order in each
        var rhtBuy = engine.ExecuteTrade(0, "RHT", true, 100, wallet);
        var rmzBuy = engine.ExecuteTrade(0, "RMZ", true, 20, wallet);
        Assert.True(rhtBuy.Ok);
        Assert.True(rmzBuy.Ok);

        var rhtJumpPct = (engine.GetPrice("RHT") - rhtBefore) / rhtBefore;
        var rmzJumpPct = (engine.GetPrice("RMZ") - rmzBefore) / rmzBefore;
        Assert.True(rhtJumpPct > rmzJumpPct * 1.5, $"Expected thin stock impact ({rhtJumpPct:P2}) > blue chip ({rmzJumpPct:P2})");
    }

    [Fact]
    public void BigInGameEvents_MoveAffectedStocksAndScaleWithConfigKnob()
    {
        var cfg = LoadConfig();
        var engineNormal = new MarketEngine(cfg, seed: 555UL, seedHistory: false, startDay: 2, startHour: 11f);
        var beforeRht = engineNormal.GetPrice("RHT");
        var matched = engineNormal.TriggerGameEvent("shootout", mapId: "interior_bar");
        Assert.Equal("shootout_bar_casino", matched);
        Assert.True(engineNormal.GetPrice("RHT") < beforeRht);
        Assert.Contains(engineNormal.News, n => n.IsGameEvent && n.Ticker == "RHT");

        // Key NPC death hits their specific business
        var beforeRpw = engineNormal.GetPrice("RPW");
        var npcRule = engineNormal.TriggerGameEvent("npc_killed", mapId: "pressworks", subjectId: "foreman_tamara");
        Assert.Equal("npc_killed_tamara", npcRule);
        Assert.True(engineNormal.GetPrice("RPW") < beforeRpw);

        // Cooldown prevents duplicate spam immediately
        Assert.Null(engineNormal.TriggerGameEvent("shootout", mapId: "interior_bar"));

        // Scaling knob amplifies impact when raised
        var boostedExchange = new ExchangeRules
        {
            OpenHour = cfg.Exchange.OpenHour,
            CloseHour = cfg.Exchange.CloseHour,
            TickHours = cfg.Exchange.TickHours,
            ClosedWeekdays = cfg.Exchange.ClosedWeekdays,
            ReactionMin = 1.0,
            ReactionMax = 1.0,
            GameEventImpactScale = 3.0
        };
        var calmExchange = new ExchangeRules
        {
            OpenHour = cfg.Exchange.OpenHour,
            CloseHour = cfg.Exchange.CloseHour,
            TickHours = cfg.Exchange.TickHours,
            ClosedWeekdays = cfg.Exchange.ClosedWeekdays,
            ReactionMin = 1.0,
            ReactionMax = 1.0,
            GameEventImpactScale = 1.0
        };
        var cfgHigh = new MarketConfig { Exchange = boostedExchange, Factors = cfg.Factors, Sectors = cfg.Sectors, Links = cfg.Links, Stocks = cfg.Stocks, GameEvents = cfg.GameEvents, Text = cfg.Text };
        var cfgLow = new MarketConfig { Exchange = calmExchange, Factors = cfg.Factors, Sectors = cfg.Sectors, Links = cfg.Links, Stocks = cfg.Stocks, GameEvents = cfg.GameEvents, Text = cfg.Text };
        var eHigh = new MarketEngine(cfgHigh, seed: 111UL, seedHistory: false, startDay: 2, startHour: 11f);
        var eLow = new MarketEngine(cfgLow, seed: 111UL, seedHistory: false, startDay: 2, startHour: 11f);

        var p0 = eHigh.GetPrice("RHT");
        eHigh.TriggerGameEvent("shootout", mapId: "interior_bar");
        eLow.TriggerGameEvent("shootout", mapId: "interior_bar");
        Assert.True(p0 - eHigh.GetPrice("RHT") > (p0 - eLow.GetPrice("RHT")) * 2.0);
    }

    [Fact]
    public void LongRunSimulation_CoversSeasonsHarvestRatesEarningsDividendsRumoursAndStaysStable()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 202601UL, seedHistory: true, startDay: 1, startHour: 10f);
        var wallet = new Wallet(10000);

        // Hold high-dividend stocks across a full year (4 seasons = 56 days)
        Assert.True(engine.ExecuteTrade(0, "DGRES", true, 30, wallet).Ok);
        Assert.True(engine.ExecuteTrade(0, "PBB", true, 30, wallet).Ok);

        var totalDividends = 0;
        var seenSeasons = new HashSet<MarketSeason>();
        var sawEarnings = false;
        var sawRate = false;
        var sawRumour = false;
        var sawHarvest = false;

        for (var day = 2; day <= 60; day++)
        {
            engine.AdvanceTo(day, 16f);
            seenSeasons.Add(engine.CurrentSeason);
            foreach (var div in engine.DrainPendingDividends())
                totalDividends += div.TotalCash;

            foreach (var n in engine.News)
            {
                if (n.Category == "earnings") sawEarnings = true;
                if (n.Category == "rumour") sawRumour = true;
                if (n.HeadlineEn.Contains("Central bank", StringComparison.OrdinalIgnoreCase)) sawRate = true;
                if (n.HeadlineEn.Contains("harvest", StringComparison.OrdinalIgnoreCase)) sawHarvest = true;
            }
        }

        Assert.Equal(4, seenSeasons.Count);
        Assert.True(totalDividends > 0, "Shareholder should receive quarterly dividends.");
        Assert.True(sawEarnings, "Quarterly earnings should publish headlines.");
        Assert.True(sawRate, "Central bank rate meetings should publish headlines.");
        Assert.True(sawHarvest, "Autumn harvest report should publish a headline.");
        Assert.True(sawRumour, "Market rumours should surface during multi-month play.");

        foreach (var q in engine.GetAllQuotes())
        {
            Assert.False(double.IsNaN(q.Price));
            Assert.False(double.IsInfinity(q.Price));
            Assert.True(q.Price >= MarketEngine.MinStockPrice && q.Price <= MarketEngine.MaxStockPrice);
            Assert.True(q.DailyCandles.Count > 10);
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTripsExactMarketAndPortfolioState()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 8080UL, seedHistory: true, startDay: 1, startHour: 10f);
        var wallet = new Wallet(2000);
        Assert.True(engine.ExecuteTrade(0, "RMZ", true, 5, wallet).Ok);
        Assert.True(engine.ExecuteTrade(0, "DRF", true, 8, wallet).Ok);
        engine.TriggerGameEvent("shootout", mapId: "interior_station");
        engine.AdvanceTo(4, 13.5f);

        var save = new SaveData { Day = 4, Hour = 13.5f, Market = engine.SaveState() };
        var json = JsonSerializer.Serialize(save);
        var roundTripped = JsonSerializer.Deserialize<SaveData>(json)!;
        Assert.NotNull(roundTripped.Market);

        var restored = new MarketEngine(cfg, seed: 1UL, seedHistory: false, startDay: 1, startHour: 8f);
        restored.LoadState(roundTripped.Market!);

        Assert.Equal(engine.GetPortfolio(0).SharesOf("RMZ"), restored.GetPortfolio(0).SharesOf("RMZ"));
        Assert.Equal(engine.GetPortfolio(0).SharesOf("DRF"), restored.GetPortfolio(0).SharesOf("DRF"));
        Assert.Equal(engine.GetPrice("RMZ"), restored.GetPrice("RMZ"), precision: 10);

        // Continuing both engines forward stays bit-identical
        engine.AdvanceTo(6, 11f);
        restored.AdvanceTo(6, 11f);
        foreach (var s in cfg.Stocks)
            Assert.Equal(engine.GetPrice(s.Ticker), restored.GetPrice(s.Ticker), precision: 10);
    }

    [Fact]
    public void LanMarketMessages_RoundTripThroughNetCodecAndApplySnapshot()
    {
        var snap = new MarketSnapshotMessage(
            TotalHours: 58.5,
            MarketMood: 0.12,
            Factors: new[] { new MarketFactorNet("gas_energy", 104.2), new MarketFactorNet("base_rate", 8.75) },
            Stocks: new[] { new MarketStockNet("RMZ", 87.5, 84.0, 84.5, 88.0, 83.9, 12345.0, 1.4) },
            News: new[] { new MarketNewsNet(7, 3, 10.5f, "Regional steel order signed", "regional", "RMZ", "steel", false) },
            Holdings: new[] { new MarketHoldingNet("RMZ", 12, 82.4) },
            RealisedPnL: 45.2,
            DividendsReceived: 18.0);

        var decodedSnap = Assert.IsType<MarketSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(snap)));
        Assert.Equal(snap.TotalHours, decodedSnap.TotalHours);
        Assert.Single(decodedSnap.Stocks);
        Assert.Equal(87.5, decodedSnap.Stocks[0].Price);
        Assert.Single(decodedSnap.Holdings);
        Assert.Equal(12, decodedSnap.Holdings[0].Shares);

        var req = new MarketTradeRequestMessage(2, "KVN", true, 4, 500);
        var decodedReq = Assert.IsType<MarketTradeRequestMessage>(NetCodec.Decode(NetCodec.Encode(req)));
        Assert.Equal(req, decodedReq);

        var res = new MarketTradeResultMessage(true, "Bought 4 KVN", "KVN", true, 4, 53.2, 2, -215, 0.0);
        var decodedRes = Assert.IsType<MarketTradeResultMessage>(NetCodec.Decode(NetCodec.Encode(res)));
        Assert.Equal(res, decodedRes);

        var div = new MarketDividendMessage("DGRES", 10, 8);
        var decodedDiv = Assert.IsType<MarketDividendMessage>(NetCodec.Decode(NetCodec.Encode(div)));
        Assert.Equal(div, decodedDiv);

        // Apply snapshot on a guest mirror engine
        var cfg = LoadConfig();
        var guest = new MarketEngine(cfg, seed: 1UL, seedHistory: false, startDay: 1, startHour: 8f);
        guest.ApplyNetworkSnapshot(
            decodedSnap.TotalHours,
            decodedSnap.MarketMood,
            decodedSnap.Factors.Select(f => (f.Id, f.Value)),
            decodedSnap.Stocks.Select(s => (s.Ticker, s.Price, s.PrevClose, s.DayOpen, s.DayHigh, s.DayLow, s.DayVolume, s.VarianceMult)),
            decodedSnap.News.Select(n => new MarketNewsItem(n.Id, n.Day, n.Hour, n.HeadlineEn, n.Category, n.Ticker, n.SectorId, n.IsGameEvent)),
            localPlayerId: 2,
            decodedSnap.Holdings.Select(h => (h.Ticker, h.Shares, h.AvgCost)),
            decodedSnap.RealisedPnL,
            decodedSnap.DividendsReceived);

        Assert.Equal(87.5, guest.GetPrice("RMZ"), precision: 6);
        Assert.Equal(12, guest.GetPortfolio(2).SharesOf("RMZ"));
        Assert.Equal(45.2, guest.GetPortfolio(2).RealisedPnL, precision: 6);
    }

    [Fact]
    public void ComputersExistInHomeDefaultsAndAroundTown()
    {
        var root = RepoRoot();
        var catalog = FurnitureCatalog.LoadFromFile(Path.Combine(root, "content", "data", "furniture.json"));
        Assert.True(catalog.TryGet("computer_desk", out var pc));
        Assert.Equal("computer", pc.Use);
        Assert.Contains(catalog.DefaultsFor("interior_home"), p => p.FurnitureId == "computer_desk");

        foreach (var mapId in new[] { "interior_admin", "interior_station", "interior_factory_office", "interior_walter", "interior_moscow_bank" })
        {
            var map = MapLoader.LoadFromFile(Path.Combine(root, "content", "maps", $"{mapId}.json"));
            Assert.Contains(map.Objects, o => o.PropId == "computer_terminal" && o.Use == "computer");
        }
    }

    /// <summary>Same data, but shocks land in full at once and the game-event weight is 1, so moves are exact.</summary>
    private static MarketConfig WithRules(MarketConfig cfg, IReadOnlyList<GameEventRule> rules, double volReaction = -1, double volPersistence = -1)
    {
        var ex = cfg.Exchange;
        var exchange = new ExchangeRules
        {
            NameEn = ex.NameEn,
            OpenHour = ex.OpenHour,
            CloseHour = ex.CloseHour,
            TickHours = ex.TickHours,
            ClosedWeekdays = ex.ClosedWeekdays,
            ReactionMin = 1.0,
            ReactionMax = 1.0,
            GameEventImpactScale = 1.0,
            VolReaction = volReaction >= 0 ? volReaction : ex.VolReaction,
            VolPersistence = volPersistence >= 0 ? volPersistence : ex.VolPersistence,
            ReferenceTurnover = ex.ReferenceTurnover,
            ImpactCoefficient = ex.ImpactCoefficient,
            ImpactHalfLife = ex.ImpactHalfLife,
            BaseSpread = ex.BaseSpread,
            SpreadPerThinness = ex.SpreadPerThinness
        };
        return new MarketConfig
        {
            Exchange = exchange, Factors = cfg.Factors, Sectors = cfg.Sectors, Links = cfg.Links, Stocks = cfg.Stocks,
            GameEvents = rules, Text = cfg.Text
        };
    }

    private static GameEventRule SectorRule(string id, string sector, double move) =>
        new(id, id, null, null, 0, 48, new[] { new ShockTarget(null, sector, null, move) }, new[] { "Test headline" });

    [Fact]
    public void SupplyChainSpillover_FollowsTheSignOfEachLink()
    {
        var cfg = LoadConfig();
        var rules = new[]
        {
            SectorRule("steel_slump", "steel", -0.10),
            SectorRule("tariff_rise", "energy", 0.10)
        };

        // Steel -> logistics is a positive link: a steel slump empties the freight trains.
        var a = new MarketEngine(WithRules(cfg, rules), seed: 41UL, seedHistory: false, startDay: 2, startHour: 11f);
        var drf = a.GetPrice("DRF");
        var kvn = a.GetPrice("KVN");
        a.TriggerGameEvent("steel_slump");
        Assert.True(a.GetPrice("DRF") < drf * 0.99, "rail freight should fall with steel");
        Assert.Equal(kvn, a.GetPrice("KVN"), precision: 9);   // spirits has no link from steel

        // Energy -> steel is a negative link: dearer power squeezes the electric-arc furnaces.
        var b = new MarketEngine(WithRules(cfg, rules), seed: 41UL, seedHistory: false, startDay: 2, startHour: 11f);
        var rmz = b.GetPrice("RMZ");
        var dgres = b.GetPrice("DGRES");
        b.TriggerGameEvent("tariff_rise");
        Assert.True(b.GetPrice("DGRES") > dgres, "the power station itself should rise");
        Assert.True(b.GetPrice("RMZ") < rmz * 0.99, "steel should fall when energy costs rise");
    }

    [Fact]
    public void Volatility_ClustersWithGarchAndNotWithout()
    {
        var cfg = LoadConfig();
        double SquaredReturnAutocorr(MarketConfig c)
        {
            var e = new MarketEngine(c, seed: 9001UL, seedHistory: false, startDay: 1, startHour: 9f);
            var sq = new List<double>();
            var prev = e.GetPrice("RMZ");
            for (var day = 1; day <= 160; day++)
            {
                if (cfg.Exchange.ClosedWeekdays.Contains(MarketEngine.WeekdayFor(day)))
                    continue;
                for (var h = 9.25f; h <= 17f; h += 0.25f)
                {
                    e.AdvanceTo(day, h);
                    var p = e.GetPrice("RMZ");
                    var r = Math.Log(p / prev);
                    prev = p;
                    sq.Add(r * r);
                }
            }

            // mean autocorrelation of squared returns over lags 1..10: high-volatility ticks follow each other
            var mean = sq.Average();
            var den = sq.Sum(x => (x - mean) * (x - mean));
            var total = 0.0;
            for (var lag = 1; lag <= 10; lag++)
            {
                var num = 0.0;
                for (var i = lag; i < sq.Count; i++)
                    num += (sq[i] - mean) * (sq[i - lag] - mean);
                total += num / den;
            }

            return total / 10;
        }

        var none = Array.Empty<GameEventRule>();
        var clustered = SquaredReturnAutocorr(WithRules(cfg, none));
        var flat = SquaredReturnAutocorr(WithRules(cfg, none, volReaction: 0, volPersistence: 0));
        Assert.True(clustered > 0.04, $"squared returns should be autocorrelated with GARCH on (got {clustered:0.000}, flat {flat:0.000})");
        Assert.True(clustered > flat + 0.04, $"GARCH {clustered:0.000} should cluster more than flat {flat:0.000}");
    }

    [Fact]
    public void MarketImpact_GrowsWithOrderSizeLikeASquareRoot()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 77UL, seedHistory: false, startDay: 1, startHour: 10f);
        double Impact(string ticker, int shares) => engine.EstimateTrade(0, ticker, true, shares, int.MaxValue).EstimatedImpactPct;

        var small = Impact("RFM", 10);
        var mid = Impact("RFM", 100);
        var big = Impact("RFM", 1000);
        Assert.True(small > 0 && mid > small && big > mid);
        // a hundred times the order moves the price roughly ten times as far, not a hundred
        Assert.InRange(big / small, 6.0, 14.0);

        // the same dollars move a thin stock further than a liquid one
        var dollars = 2000.0;
        var thin = Impact("RFM", (int)(dollars / engine.GetPrice("RFM")));
        var deep = Impact("RMZ", (int)(dollars / engine.GetPrice("RMZ")));
        Assert.True(thin > deep * 1.5, $"thin {thin:0.00}% vs deep {deep:0.00}%");
    }

    [Fact]
    public void WeatherEvents_AreReadyForTheWeatherSystem()
    {
        var cfg = LoadConfig();
        var engine = new MarketEngine(cfg, seed: 5UL, seedHistory: false, startDay: 2, startHour: 11f);
        var dagr = engine.GetPrice("DAGR");
        Assert.Equal("weather_drought", engine.TriggerGameEvent("weather", subjectId: "drought"));
        Assert.True(engine.GetPrice("DAGR") < dagr);

        var gas = engine.GetFactor("gas_energy");
        Assert.Equal("weather_cold_snap", engine.TriggerGameEvent("weather", subjectId: "cold_snap"));
        Assert.True(engine.GetFactor("gas_energy") > gas);
        Assert.Null(engine.TriggerGameEvent("weather", subjectId: "clear"));
    }

    [Fact]
    public void MajorityOwnership_EnforcesFloatCapAndStrictOver50Percent()
    {
        var cfg = LoadConfig();
        Assert.All(cfg.Stocks, s => Assert.True(s.TotalShares >= 400 && s.MajorityShares == s.TotalShares / 2 + 1));

        var engine = new MarketEngine(cfg, seed: 101UL, seedHistory: false, startDay: 2, startHour: 10f);
        var total = engine.TotalSharesOf("IVNF"); // 400
        var maj = engine.MajorityThreshold("IVNF"); // 201
        Assert.Equal(400, total);
        Assert.Equal(201, maj);

        var transitions = new List<(string Ticker, int? Prev, int? Next)>();
        engine.MajorityOwnerChanged += (t, prev, next) => transitions.Add((t, prev, next));

        var w0 = new Wallet(100_000);
        var w1 = new Wallet(100_000);

        // Exactly 50% (200 shares) is NOT majority
        Assert.True(engine.ExecuteTrade(0, "IVNF", true, 200, w0).Ok);
        Assert.Null(engine.ControllingOwnerOf("IVNF"));
        Assert.False(engine.IsMajorityOwner(0, "IVNF"));
        Assert.Equal(200, engine.AvailableFloat("IVNF"));
        Assert.Empty(transitions);

        // 1 more share crosses >50% -> controlling owner!
        Assert.True(engine.ExecuteTrade(0, "IVNF", true, 1, w0).Ok);
        Assert.Equal(0, engine.ControllingOwnerOf("IVNF"));
        Assert.True(engine.IsMajorityOwner(0, "IVNF"));
        Assert.Single(transitions);
        Assert.Equal(("IVNF", null, 0), transitions[0]);

        // LAN player 1 cannot buy more than remaining float (199 shares)
        Assert.False(engine.EstimateTrade(1, "IVNF", true, 200, w1.Balance).CanExecute);
        Assert.True(engine.ExecuteTrade(1, "IVNF", true, 199, w1).Ok);
        Assert.Equal(0, engine.AvailableFloat("IVNF"));
        Assert.False(engine.IsMajorityOwner(1, "IVNF"));

        // Player 0 sells 1 share -> drops back to 50%, relinquishes control
        Assert.True(engine.ExecuteTrade(0, "IVNF", false, 1, w0).Ok);
        Assert.Null(engine.ControllingOwnerOf("IVNF"));
        Assert.Equal(2, transitions.Count);
        Assert.Equal(("IVNF", 0, null), transitions[1]);

        // Player 1 buys 2 shares (Wait: only 1 share available float! Buying 1 puts P1 at 200 = 50%, still no majority)
        Assert.Equal(1, engine.AvailableFloat("IVNF"));
        Assert.True(engine.ExecuteTrade(1, "IVNF", true, 1, w1).Ok);
        Assert.Null(engine.ControllingOwnerOf("IVNF"));
    }

    [Fact]
    public void MajorityOwnership_SyncsThroughNetworkSnapshot()
    {
        var cfg = LoadConfig();
        var guest = new MarketEngine(cfg, seed: 11UL, seedHistory: false, startDay: 2, startHour: 10f);
        var snap = new MarketSnapshotMessage(
            TotalHours: MarketEngine.ToTotalHours(2, 11f),
            MarketMood: 0.1,
            Factors: new[] { new MarketFactorNet("gas_energy", 100.0) },
            Stocks: new[] { new MarketStockNet("IVNF", 15.0, 14.4, 14.5, 15.2, 14.3, 1200.0, 1.0, TotalPlayerShares: 210, ControllingOwnerId: 2) },
            News: Array.Empty<MarketNewsNet>(),
            Holdings: new[] { new MarketHoldingNet("IVNF", 210, 14.8) },
            RealisedPnL: 0,
            DividendsReceived: 0);
        var decoded = Assert.IsType<MarketSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(snap)));
        guest.ApplyNetworkSnapshot(
            decoded.TotalHours,
            decoded.MarketMood,
            decoded.Factors.Select(f => (f.Id, f.Value)),
            decoded.Stocks.Select(s => (s.Ticker, s.Price, s.PrevClose, s.DayOpen, s.DayHigh, s.DayLow, s.DayVolume, s.VarianceMult)),
            Array.Empty<MarketNewsItem>(),
            localPlayerId: 2,
            decoded.Holdings.Select(h => (h.Ticker, h.Shares, h.AvgCost)),
            decoded.RealisedPnL,
            decoded.DividendsReceived,
            decoded.Stocks.Select(s => (s.Ticker, s.TotalPlayerShares, s.ControllingOwnerId)));

        Assert.Equal(2, guest.ControllingOwnerOf("IVNF"));
        Assert.True(guest.IsMajorityOwner(2, "IVNF"));
        Assert.Equal(190, guest.AvailableFloat("IVNF"));
    }
}

public sealed class WeatherMarketSignalTests
{
    [Theory]
    [InlineData(OpenSandbox2D.Weather.WeatherKind.HeavyRain, OpenSandbox2D.Seasons.Season.Summer, "heavy_rain")]
    [InlineData(OpenSandbox2D.Weather.WeatherKind.Thunderstorm, OpenSandbox2D.Seasons.Season.Spring, "storm")]
    [InlineData(OpenSandbox2D.Weather.WeatherKind.Snow, OpenSandbox2D.Seasons.Season.Fall, "frost")]
    [InlineData(OpenSandbox2D.Weather.WeatherKind.Snow, OpenSandbox2D.Seasons.Season.Summer, "cold_snap")]
    [InlineData(OpenSandbox2D.Weather.WeatherKind.Snow, OpenSandbox2D.Seasons.Season.Winter, null)]
    [InlineData(OpenSandbox2D.Weather.WeatherKind.Clear, OpenSandbox2D.Seasons.Season.Summer, null)]
    public void NewSpellMapsToMarketRuleSubject(OpenSandbox2D.Weather.WeatherKind kind, OpenSandbox2D.Seasons.Season season, string? expected) =>
        Assert.Equal(expected, OpenSandbox2D.Market.WeatherMarketSignal.SubjectFor(kind, season));
}
