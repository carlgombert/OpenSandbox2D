using System.Reflection;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Police;
using OpenSandbox2D.Save;
using OpenSandbox2D.Stats;

namespace OpenSandbox2D.Tests;

public sealed class StatsTests : IDisposable
{
    private readonly string _saveRoot = Path.Combine(Path.GetTempPath(), "opensandbox2d_stats_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_saveRoot))
            Directory.Delete(_saveRoot, recursive: true);
    }

    private static string FindRepoContentPath(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(new[] { dir.FullName, "content" }.Concat(parts).ToArray());
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException($"Could not locate content/{string.Join('/', parts)} above {AppContext.BaseDirectory}.");
    }

    private static StatCatalog LoadRealCatalog() =>
        StatCatalog.LoadFromFile(FindRepoContentPath("data", "stats.json"));

    private static StatCatalog SmallCatalog() => new(
        new[]
        {
            new StatCategory("general", "General"),
            new StatCategory("casino", "Casino"),
            new StatCategory("empty", "Empty")
        },
        new[]
        {
            new StatDef("shots", "Shots", "general", StatKind.Total, StatFormat.Count),
            new StatDef("peak", "Peak", "general", StatKind.Max, StatFormat.Stars),
            new StatDef("wagered", "Wagered", "casino", StatKind.Total, StatFormat.Money),
            new StatDef("paid", "Paid", "casino", StatKind.Total, StatFormat.Money),
            new StatDef("net", "Net", "casino", StatKind.Derived, StatFormat.SignedMoney, StatOp.Difference, "paid", "wagered"),
            new StatDef("rate", "Rate", "casino", StatKind.Derived, StatFormat.Percent, StatOp.Ratio, "paid", "wagered")
        });

    // ------------------------------------------------------------------ Catalog

    [Fact]
    public void RealCatalog_ParsesAndCoversEveryStatIdConstant()
    {
        var catalog = LoadRealCatalog();
        Assert.NotEmpty(catalog.Categories);
        Assert.NotEmpty(catalog.Stats);

        var constants = typeof(StatIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(constants);
        foreach (var id in constants)
            Assert.NotNull(catalog.Find(id));

        foreach (var cat in catalog.Categories)
            Assert.NotEmpty(catalog.In(cat.Id));
    }

    [Fact]
    public void Catalog_RejectsDuplicateIdsUnknownCategoriesAndBadDerivedDefs()
    {
        var cats = new[] { new StatCategory("g", "General") };

        Assert.Throws<InvalidDataException>(() => new StatCatalog(cats, new[]
        {
            new StatDef("a", "A", "g", StatKind.Total, StatFormat.Count),
            new StatDef("A", "A2", "g", StatKind.Total, StatFormat.Count)
        }));

        Assert.Throws<InvalidDataException>(() => new StatCatalog(cats, new[]
        {
            new StatDef("a", "A", "missing", StatKind.Total, StatFormat.Count)
        }));

        Assert.Throws<InvalidDataException>(() => new StatCatalog(cats, new[]
        {
            new StatDef("a", "A", "g", StatKind.Total, StatFormat.Count),
            new StatDef("d", "D", "g", StatKind.Derived, StatFormat.Count, StatOp.Difference, "a", "nope")
        }));

        Assert.Throws<InvalidDataException>(() => new StatCatalog(cats, new[]
        {
            new StatDef("a", "A", "g", StatKind.Total, StatFormat.Count),
            new StatDef("b", "B", "g", StatKind.Total, StatFormat.Count),
            new StatDef("d1", "D1", "g", StatKind.Derived, StatFormat.Count, StatOp.Difference, "a", "b"),
            new StatDef("d2", "D2", "g", StatKind.Derived, StatFormat.Count, StatOp.Difference, "d1", "b")
        }));
    }

    [Fact]
    public void Catalog_LoadFromMissingFileReturnsEmpty()
    {
        var empty = StatCatalog.LoadFromFile(Path.Combine(_saveRoot, "does_not_exist.json"));
        Assert.Empty(empty.Categories);
        Assert.Empty(empty.Stats);
    }

    // ------------------------------------------------------------------ StatsBook / IStatsSource

    [Fact]
    public void Book_RecordsTotalsMaxesDerivedAndFiresChanged()
    {
        var book = new StatsBook(SmallCatalog());
        IStatsSource source = book;
        var changes = new List<StatChange>();
        source.Changed += changes.Add;

        Assert.Equal(0, source.Get(0, "shots"));
        Assert.Equal(0, source.Get(0, "rate")); // divide by zero -> 0

        book.Record(0, "shots", 3);
        book.Record(0, "shots", 2);
        book.Record(0, "shots", 0); // no change
        book.Record(0, "shots", double.NaN);
        book.Record(0, "shots", double.PositiveInfinity);

        book.Record(0, "peak", 2);
        book.Record(0, "peak", 1); // lower than max -> ignored
        book.Record(0, "peak", 4);

        book.Record(0, "wagered", 100);
        book.Record(0, "paid", 40);
        book.Record(0, "net", 999); // derived -> ignored

        Assert.Equal(5, source.Get(0, "shots"));
        Assert.Equal(4, source.Get(0, "peak"));
        Assert.Equal(-60, source.Get(0, "net"));
        Assert.Equal(0.4, source.Get(0, "rate"), precision: 6);

        // 2 changes for shots, 2 for peak, 1 for wagered, 1 for paid
        Assert.Equal(6, changes.Count);
        Assert.Equal(new StatChange(0, "shots", 0, 3), changes[0]);
        Assert.Equal(new StatChange(0, "shots", 3, 5), changes[1]);
        Assert.Equal(new StatChange(0, "peak", 2, 4), changes[3]);
    }

    [Fact]
    public void Book_IsolatesPlayersAndSupportsClearExportImport()
    {
        var book = new StatsBook(SmallCatalog());
        var events = 0;
        book.Changed += _ => events++;

        book.Record(0, "shots", 10);
        book.Record(1, "shots", 3);
        book.Record(1, "unknown_stat", 7);

        Assert.Equal(10, book.Get(0, "shots"));
        Assert.Equal(3, book.Get(1, "shots"));
        Assert.Equal(7, book.Get(1, "unknown_stat"));

        book.Clear(1);
        Assert.Equal(10, book.Get(0, "shots"));
        Assert.Equal(0, book.Get(1, "shots"));

        var exported = book.Export(0);
        Assert.Single(exported);
        Assert.Equal(10, exported["shots"]);

        var eventsBeforeImport = events;
        book.Import(2, new Dictionary<string, double>
        {
            ["shots"] = 42,
            ["net"] = 999, // derived -> dropped
            [""] = 5, // blank -> dropped
            ["peak"] = double.NaN // invalid -> dropped
        });
        Assert.Equal(eventsBeforeImport, events); // Import does not fire Changed
        Assert.Equal(42, book.Get(2, "shots"));
        Assert.Equal(0, book.Get(2, "net"));
        Assert.Equal(0, book.Get(2, "peak"));

        book.Clear();
        Assert.Equal(0, book.Get(0, "shots"));
        Assert.Equal(0, book.Get(2, "shots"));
    }

    // ------------------------------------------------------------------ Formatter & Sheet

    [Fact]
    public void Formatter_FormatsEveryKind()
    {
        Assert.Equal("0", StatFormatter.Format(0, StatFormat.Count));
        Assert.Equal("1,234", StatFormatter.Format(1234, StatFormat.Count));

        Assert.Equal("$0", StatFormatter.Format(0, StatFormat.Money));
        Assert.Equal("$2,500", StatFormatter.Format(2500, StatFormat.Money));

        Assert.Equal("$0", StatFormatter.Format(0, StatFormat.SignedMoney));
        Assert.Equal("+$150", StatFormatter.Format(150, StatFormat.SignedMoney));
        Assert.Equal("-$45", StatFormatter.Format(-45, StatFormat.SignedMoney));

        Assert.Equal("0 m", StatFormatter.Format(-10, StatFormat.Distance));
        Assert.Equal("10 m", StatFormatter.Format(16 * 10, StatFormat.Distance));
        Assert.Equal("1.50 km", StatFormatter.Format(16 * 1500, StatFormat.Distance));

        Assert.Equal("45s", StatFormatter.Format(45, StatFormat.Duration));
        Assert.Equal("2m 05s", StatFormatter.Format(125, StatFormat.Duration));
        Assert.Equal("2h 13m", StatFormatter.Format(2 * 3600 + 13 * 60 + 20, StatFormat.Duration));

        Assert.Equal("None", StatFormatter.Format(0, StatFormat.Stars));
        Assert.Equal("1 star", StatFormatter.Format(1, StatFormat.Stars));
        Assert.Equal("4 stars", StatFormatter.Format(4, StatFormat.Stars));

        Assert.Equal("0%", StatFormatter.Format(0, StatFormat.Percent));
        Assert.Equal("75%", StatFormatter.Format(0.75, StatFormat.Percent));

        Assert.Equal("-", StatFormatter.Format(0, StatFormat.Day));
        Assert.Equal("Day 3", StatFormatter.Format(3, StatFormat.Day));
    }

    [Fact]
    public void Sheet_BuildsNonEmptyPagesInCatalogOrder()
    {
        var catalog = SmallCatalog();
        var book = new StatsBook(catalog);
        book.Record(0, "shots", 8);
        book.Record(0, "wagered", 200);
        book.Record(0, "paid", 350);

        var pages = StatSheet.Build(new StatsView(catalog, book, 0));
        Assert.Equal(2, pages.Count);
        Assert.Equal("general", pages[0].CategoryId);
        Assert.Equal("casino", pages[1].CategoryId);
        Assert.Equal("8", pages[0].Lines.Single(l => l.StatId == "shots").ValueText);
        Assert.Equal("+$150", pages[1].Lines.Single(l => l.StatId == "net").ValueText);
    }

    // ------------------------------------------------------------------ Seed & Save round-trip

    [Fact]
    public void Seed_BackfillsLegacySavesWithoutRegressingSavedValues()
    {
        var legacy = StatsSeed.FromSave(null, playSeconds: 1800, day: 4);
        Assert.Equal(1800, legacy[StatIds.TimePlayed]);
        Assert.Equal(4, legacy[StatIds.DaysReached]);

        var existing = StatsSeed.FromSave(
            new Dictionary<string, double> { [StatIds.TimePlayed] = 3600, [StatIds.DaysReached] = 2, [StatIds.ShotsFired] = 19 },
            playSeconds: 1200,
            day: 5);
        Assert.Equal(3600, existing[StatIds.TimePlayed]);
        Assert.Equal(5, existing[StatIds.DaysReached]);
        Assert.Equal(19, existing[StatIds.ShotsFired]);
    }

    [Fact]
    public void SaveStore_RoundTripsGameStatsAndHandlesLegacySaveWithoutField()
    {
        var catalog = LoadRealCatalog();
        var book = new StatsBook(catalog);
        book.Record(0, StatIds.ShotsFired, 25);
        book.Record(0, StatIds.DistanceWalked, 1600);
        book.Record(0, StatIds.PeakWanted, 3);

        var store = new SaveStore(_saveRoot);
        store.Write(1, new SaveData
        {
            MapId = "town_ribnita",
            Day = 2,
            PlaySeconds = 600,
            GameStats = book.Export(0)
        });

        var loaded = store.TryRead(1);
        Assert.NotNull(loaded);
        Assert.Equal(25, loaded!.GameStats[StatIds.ShotsFired]);
        Assert.Equal(1600, loaded.GameStats[StatIds.DistanceWalked]);
        Assert.Equal(3, loaded.GameStats[StatIds.PeakWanted]);

        var restored = new StatsBook(catalog);
        restored.Import(0, StatsSeed.FromSave(loaded.GameStats, loaded.PlaySeconds, loaded.Day));
        Assert.Equal(25, restored.Get(0, StatIds.ShotsFired));
        Assert.Equal(600, restored.Get(0, StatIds.TimePlayed));
        Assert.Equal(2, restored.Get(0, StatIds.DaysReached));

        // Legacy save JSON without gameStats property
        Directory.CreateDirectory(store.SlotDir(2));
        File.WriteAllText(Path.Combine(store.SlotDir(2), "save.json"),
            """{"version":1,"mapId":"town_ribnita","day":3,"playSeconds":900}""");
        var legacy = store.TryRead(2);
        Assert.NotNull(legacy);
        Assert.Empty(legacy!.GameStats);
    }

    // ------------------------------------------------------------------ StatsRecorder

    [Fact]
    public void Recorder_CountsCombatEventsPerPlayerAndFiltersNonTownHits()
    {
        var catalog = LoadRealCatalog();
        var book = new StatsBook(catalog);
        var bus = new EventBus();
        var recorder = new StatsRecorder(book, bus) { LocalPlayerId = 0 };

        var civilian = new Npc("civ_1", "Гражданин", "Civilian", "town_ribnita", 0, 0, 16, "", "ink");
        var officer = new Npc("pol_1", "Милиционер", "Officer", "town_ribnita", 0, 0, 16, "", "ink") { IsPolice = true };
        var bot = new Npc("bot_1", "Бот", "Bot", "arena", 0, 0, 16, "", "ink") { ArenaTeam = 0 };
        var player = new Player(0, 0, 0);

        bus.Publish(new CombatEvent { Kind = CombatEventKind.Shot, OwnerPlayerId = 0, FromPlayer = true });
        bus.Publish(new CombatEvent { Kind = CombatEventKind.Shot, OwnerPlayerId = 1, FromPlayer = false });
        bus.Publish(new CombatEvent { Kind = CombatEventKind.Shot, OwnerPlayerId = -1, FromPlayer = false }); // NPC shot -> ignored
        bus.Publish(new CombatEvent { Kind = CombatEventKind.Shot, OwnerPlayerId = 0, FromPlayer = true, Remote = true }); // remote replay -> ignored
        bus.Publish(new CombatEvent { Kind = CombatEventKind.MeleeSlash, OwnerPlayerId = 0, FromPlayer = true });
        bus.Publish(new CombatEvent { Kind = CombatEventKind.SoftTargetHit, OwnerPlayerId = 0, FromPlayer = true });
        bus.Publish(new CombatEvent { Kind = CombatEventKind.NpcHit, OwnerPlayerId = 0, Npc = civilian });
        bus.Publish(new CombatEvent { Kind = CombatEventKind.NpcHit, OwnerPlayerId = 0, Npc = civilian, PostMortem = true }); // ignored
        bus.Publish(new CombatEvent { Kind = CombatEventKind.NpcKilled, OwnerPlayerId = 0, Npc = officer, HitZone = HitZone.Head });
        bus.Publish(new CombatEvent { Kind = CombatEventKind.NpcKilled, OwnerPlayerId = 0, Npc = bot }); // arena bot -> ignored
        bus.Publish(new CombatEvent { Kind = CombatEventKind.PlayerHit, Player = player, Damage = 25 });
        bus.Publish(new CombatEvent { Kind = CombatEventKind.PlayerHit, Player = player, Damage = 40, Deferred = true }); // deferred -> ignored

        recorder.InArenaMatch = true;
        bus.Publish(new CombatEvent { Kind = CombatEventKind.Shot, OwnerPlayerId = 0, FromPlayer = true }); // ignored in arena
        recorder.InArenaMatch = false;

        Assert.Equal(1, book.Get(0, StatIds.ShotsFired));
        Assert.Equal(1, book.Get(1, StatIds.ShotsFired));
        Assert.Equal(1, book.Get(0, StatIds.MeleeSwings));
        Assert.Equal(1, book.Get(0, StatIds.AnimalsHit));
        Assert.Equal(2, book.Get(0, StatIds.HitsLanded)); // 1 NpcHit + 1 NpcKilled
        Assert.Equal(1, book.Get(0, StatIds.PeopleKilled));
        Assert.Equal(1, book.Get(0, StatIds.HeadshotKills));
        Assert.Equal(1, book.Get(0, StatIds.OfficersKilled));
        Assert.Equal(25, book.Get(0, StatIds.DamageTaken));
    }

    [Fact]
    public void Recorder_CountsPoliceWantedEscapesAndDetention()
    {
        var book = new StatsBook(LoadRealCatalog());
        var bus = new EventBus();
        var recorder = new StatsRecorder(book, bus) { LocalPlayerId = 0 };

        // Escape while not wanted does not count
        bus.Publish(new PoliceEvent(PoliceEventKind.Escaped, 0, Stars: 0));
        Assert.Equal(0, book.Get(0, StatIds.Escapes));

        // 0 -> 1 -> 3 -> 2 -> Escaped counts 1 TimesWanted, PeakWanted 3, 1 Escape
        bus.Publish(new PoliceEvent(PoliceEventKind.StarRaised, 0, Stars: 1));
        bus.Publish(new PoliceEvent(PoliceEventKind.StarRaised, 0, Stars: 3));
        bus.Publish(new PoliceEvent(PoliceEventKind.StarDropped, 0, Stars: 2));
        bus.Publish(new PoliceEvent(PoliceEventKind.Escaped, 0, Stars: 0));

        // Second wanted stint ending in arrest + fine
        bus.Publish(new PoliceEvent(PoliceEventKind.StarRaised, 0, Stars: 2));
        bus.Publish(new DetentionRequest(0, 2, 150, "town_ribnita", Surrendered: false));

        // Third stint ending in surrender
        bus.Publish(new PoliceEvent(PoliceEventKind.StarRaised, 0, Stars: 1));
        bus.Publish(new DetentionRequest(0, 1, 50, "town_ribnita", Surrendered: true));

        Assert.Equal(3, book.Get(0, StatIds.TimesWanted));
        Assert.Equal(3, book.Get(0, StatIds.PeakWanted));
        Assert.Equal(1, book.Get(0, StatIds.Escapes));
        Assert.Equal(1, book.Get(0, StatIds.Arrests));
        Assert.Equal(1, book.Get(0, StatIds.Surrenders));
        Assert.Equal(200, book.Get(0, StatIds.FinesPaid));

        // Reset forgets current stars so a subsequent Escaped does not count
        bus.Publish(new PoliceEvent(PoliceEventKind.StarRaised, 0, Stars: 2));
        recorder.Reset();
        bus.Publish(new PoliceEvent(PoliceEventKind.Escaped, 0, Stars: 0));
        Assert.Equal(1, book.Get(0, StatIds.Escapes));
    }

    [Fact]
    public void Recorder_CountsEconomyCasinoActivitiesAndArena()
    {
        var book = new StatsBook(LoadRealCatalog());
        var bus = new EventBus();
        var recorder = new StatsRecorder(book, bus) { LocalPlayerId = 0 };

        recorder.Sample(0, movedPixels: 320, playedSeconds: 12.5, day: 2, cash: 500);
        recorder.Sample(0, movedPixels: 0, playedSeconds: 7.5, day: 1, cash: 300);

        bus.Publish(new WalletChangedEvent(0, +250, 750, AtCasino: false));
        bus.Publish(new WalletChangedEvent(0, -100, 650, AtCasino: false));
        bus.Publish(new WalletChangedEvent(0, -50, 600, AtCasino: true));
        bus.Publish(new WalletChangedEvent(0, +120, 720, AtCasino: true));
        bus.Publish(new WalletChangedEvent(0, -50, 670, AtCasino: true));
        bus.Publish(new WalletChangedEvent(0, +80, 750, AtCasino: true));

        bus.Publish(new PurchaseEvent(0, "bread", 5, PurchaseSource.Stall, Count: 2));
        bus.Publish(new StartRideRequest("ribnita", "tiraspol", "town_tiraspol", 10, 10, "Рыбница", "Rîbniţa", "Тирасполь", "Tiraspol", 12f));
        bus.Publish(new SleepRequest(0, 7f));
        bus.Publish(new FishCaughtEvent("carp", Junk: false));
        bus.Publish(new FishCaughtEvent("boot", Junk: true));
        bus.Publish(new FishSoldEvent(3, 95));
        bus.Publish(new FactoryShiftSettledEvent(1, 140, ShiftEndReason.TimeUp));
        bus.Publish(new PlayerDownedEvent(0));

        bus.Publish(new ArenaMatchFinishedEvent(0, Won: true, Kills: 7, Deaths: 2, Prize: 300));
        bus.Publish(new ArenaMatchFinishedEvent(0, Won: false, Kills: 4, Deaths: 5, Prize: 50));

        Assert.Equal(320, book.Get(0, StatIds.DistanceWalked));
        Assert.Equal(20.0, book.Get(0, StatIds.TimePlayed));
        Assert.Equal(2, book.Get(0, StatIds.DaysReached));
        Assert.Equal(500, book.Get(0, StatIds.CashPeak));

        Assert.Equal(250, book.Get(0, StatIds.MoneyEarned));
        Assert.Equal(100, book.Get(0, StatIds.MoneySpent));
        Assert.Equal(2, book.Get(0, StatIds.CasinoBets));
        Assert.Equal(100, book.Get(0, StatIds.CasinoWagered));
        Assert.Equal(200, book.Get(0, StatIds.CasinoPaidOut));
        Assert.Equal(100, book.Get(0, "casino_net"));
        Assert.Equal(120, book.Get(0, StatIds.CasinoBiggestPayout));

        Assert.Equal(2, book.Get(0, StatIds.ItemsBought));
        Assert.Equal(1, book.Get(0, StatIds.TrainRides));
        Assert.Equal(1, book.Get(0, StatIds.NightsSlept));
        Assert.Equal(1, book.Get(0, StatIds.FishCaught));
        Assert.Equal(1, book.Get(0, StatIds.JunkCaught));
        Assert.Equal(3, book.Get(0, StatIds.FishSold));
        Assert.Equal(95, book.Get(0, StatIds.FishIncome));
        Assert.Equal(1, book.Get(0, StatIds.ShiftsWorked));
        Assert.Equal(140, book.Get(0, StatIds.FactoryWages));
        Assert.Equal(1, book.Get(0, StatIds.Deaths));

        Assert.Equal(2, book.Get(0, StatIds.ArenaMatches));
        Assert.Equal(1, book.Get(0, StatIds.ArenaWins));
        Assert.Equal(0.5, book.Get(0, "arena_win_rate"), precision: 6);
        Assert.Equal(11, book.Get(0, StatIds.ArenaKills));
        Assert.Equal(7, book.Get(0, StatIds.ArenaDeaths));
        Assert.Equal(7, book.Get(0, StatIds.ArenaBestKills));
        Assert.Equal(350, book.Get(0, StatIds.ArenaPrize));
    }
}
