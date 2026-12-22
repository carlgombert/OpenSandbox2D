using OpenSandbox2D.Achievements;
using OpenSandbox2D.Core;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;

namespace OpenSandbox2D.Tests;

public sealed class AchievementsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "opensandbox2d_ach_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static string RepoRoot() => CutsceneRunnerTests.FindRepoRoot();

    private static AchievementCatalog SampleCatalog() => AchievementCatalog.Parse("""
        {
          "achievements": [
            { "id": "first_fish", "title": "First Catch", "description": "Catch a fish.",
              "condition": { "stat": "fish_caught", "atLeast": 1 } },
            { "id": "ten_fish", "title": "Angler", "description": "Catch 10 fish.",
              "condition": { "stat": "fish_caught", "atLeast": 10 } },
            { "id": "big_win", "title": "High Roller", "description": "Win $1,000 in one round.",
              "condition": { "stat": "casino_best_win", "atLeast": 1000 } },
            { "id": "three_stops", "title": "Line Rider", "description": "Visit 3 stations.",
              "condition": { "stat": "stations_visited", "atLeast": 3 } }
          ]
        }
        """);

    [Fact]
    public void Catalog_LoadsShippedContentAndIconsParse()
    {
        Palette.LoadDefaults();
        var repo = RepoRoot();
        var catalog = AchievementCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "achievements.json"));

        Assert.InRange(catalog.Count, 15, 30);
        foreach (var def in catalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(def.Id));
            Assert.False(string.IsNullOrWhiteSpace(def.Title));
            Assert.False(string.IsNullOrWhiteSpace(def.Description));
            Assert.False(string.IsNullOrWhiteSpace(def.Condition.Stat));
            Assert.True(def.Condition.AtLeast >= 1);

            var iconPath = Path.Combine(repo, "content", "icons", $"{def.Icon}.sprite.json");
            Assert.True(File.Exists(iconPath), $"Missing icon sprite '{def.Icon}' for achievement '{def.Id}'.");
            var sprite = SpriteDef.Parse(File.ReadAllText(iconPath));
            Assert.Equal(def.Icon, sprite.Id);
        }
    }

    [Theory]
    [InlineData("""{ "achievements": [{ "id": "", "title": "A", "description": "B", "condition": { "stat": "x", "atLeast": 1 } }] }""")]
    [InlineData("""{ "achievements": [{ "id": "a", "title": "", "description": "B", "condition": { "stat": "x", "atLeast": 1 } }] }""")]
    [InlineData("""{ "achievements": [{ "id": "a", "title": "A", "description": "", "condition": { "stat": "x", "atLeast": 1 } }] }""")]
    [InlineData("""{ "achievements": [{ "id": "a", "title": "A", "description": "B", "condition": { "stat": "", "atLeast": 1 } }] }""")]
    [InlineData("""{ "achievements": [{ "id": "a", "title": "A", "description": "B", "condition": { "stat": "x", "atLeast": 0 } }] }""")]
    [InlineData("""{ "achievements": [{ "id": "dup", "title": "A", "description": "B", "condition": { "stat": "x", "atLeast": 1 } }, { "id": "DUP", "title": "C", "description": "D", "condition": { "stat": "y", "atLeast": 1 } }] }""")]
    public void Catalog_RejectsInvalidDefinitions(string json)
    {
        Assert.Throws<InvalidDataException>(() => AchievementCatalog.Parse(json));
    }

    [Fact]
    public void StatBook_TracksCountersBestsAndDistinctSetsPerPlayer()
    {
        var book = new AchievementStatBook();
        Assert.True(book.Add(0, "fish_caught", 2));
        Assert.False(book.Add(0, "fish_caught", 0));
        Assert.Equal(2, book.Get(0, "fish_caught"));
        Assert.Equal(0, book.Get(1, "fish_caught"));

        Assert.True(book.RaiseTo(0, "casino_best_win", 500));
        Assert.False(book.RaiseTo(0, "casino_best_win", 200));
        Assert.True(book.RaiseTo(0, "casino_best_win", 1200));
        Assert.Equal(1200, book.Get(0, "casino_best_win"));

        Assert.True(book.AddDistinct(0, "stations_visited", "beach"));
        Assert.False(book.AddDistinct(0, "stations_visited", "BEACH"));
        Assert.True(book.AddDistinct(0, "stations_visited", "farm"));
        Assert.Equal(2, book.Get(0, "stations_visited"));
        Assert.Equal(0, book.Get(1, "stations_visited"));
    }

    [Fact]
    public void Tracker_UnlocksOnceAndReportsProgressRows()
    {
        var now = new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc);
        var tracker = new AchievementTracker(SampleCatalog(), utcNow: () => now);
        var unlocks = new List<AchievementUnlock>();
        tracker.Unlocked += unlocks.Add;

        tracker.Add(0, "fish_caught", 3);
        Assert.Single(unlocks);
        Assert.Equal("first_fish", unlocks[0].Def.Id);
        Assert.Equal(now, unlocks[0].AtUtc);

        var rows = tracker.Rows(0);
        var first = rows.Single(r => r.Def.Id == "first_fish");
        var ten = rows.Single(r => r.Def.Id == "ten_fish");
        Assert.True(first.Unlocked);
        Assert.False(first.ShowsProgress);
        Assert.Equal(1f, first.Fraction);
        Assert.False(ten.Unlocked);
        Assert.True(ten.ShowsProgress);
        Assert.Equal(3, ten.Current);
        Assert.Equal(10, ten.Target);
        Assert.Equal(0.3f, ten.Fraction, tolerance: 0.001f);

        // Reaching 10 unlocks ten_fish once; additional fish do not re-notify.
        tracker.Add(0, "fish_caught", 7);
        tracker.Add(0, "fish_caught", 5);
        Assert.Equal(2, unlocks.Count);
        Assert.Equal("ten_fish", unlocks[1].Def.Id);
        Assert.Equal(2, tracker.UnlockedCount(0));
    }

    [Fact]
    public void Tracker_IsolatesPlayersForLanCoop()
    {
        var tracker = new AchievementTracker(SampleCatalog());
        var unlocks = new List<AchievementUnlock>();
        tracker.Unlocked += unlocks.Add;

        tracker.Add(0, "fish_caught", 1);
        tracker.Add(1, "fish_caught", 10);

        Assert.True(tracker.IsUnlocked(0, "first_fish"));
        Assert.False(tracker.IsUnlocked(0, "ten_fish"));
        Assert.True(tracker.IsUnlocked(1, "first_fish"));
        Assert.True(tracker.IsUnlocked(1, "ten_fish"));
        Assert.Equal(1, tracker.UnlockedCount(0));
        Assert.Equal(2, tracker.UnlockedCount(1));

        tracker.Reset(0);
        Assert.Equal(0, tracker.UnlockedCount(0));
        Assert.Equal(2, tracker.UnlockedCount(1));
    }

    private sealed class StubStatSource : IAchievementStatSource
    {
        private readonly Dictionary<(int, string), long> _values = new();
        public void Set(int playerId, string stat, long value) => _values[(playerId, stat)] = value;
        public long Get(int playerId, string stat) => _values.TryGetValue((playerId, stat), out var v) ? v : 0;
    }

    [Fact]
    public void Tracker_CanEvaluateAgainstExternalStatSource()
    {
        var external = new StubStatSource();
        var tracker = new AchievementTracker(SampleCatalog(), source: external);
        var unlocks = new List<AchievementUnlock>();
        tracker.Unlocked += unlocks.Add;

        external.Set(0, "casino_best_win", 1500);
        var earned = tracker.Evaluate(0);

        Assert.Single(earned);
        Assert.Equal("big_win", earned[0].Id);
        Assert.Single(unlocks);
        Assert.True(tracker.IsUnlocked(0, "big_win"));
    }

    [Fact]
    public void Tracker_ManualUnlockRelockAndReset()
    {
        var tracker = new AchievementTracker(SampleCatalog());
        Assert.False(tracker.Unlock(0, "does_not_exist"));
        Assert.True(tracker.Unlock(0, "big_win"));
        Assert.False(tracker.Unlock(0, "big_win"));
        Assert.True(tracker.IsUnlocked(0, "big_win"));

        Assert.True(tracker.Relock(0, "big_win"));
        Assert.False(tracker.Relock(0, "big_win"));
        Assert.False(tracker.IsUnlocked(0, "big_win"));

        tracker.Add(0, "fish_caught", 4);
        tracker.Reset(0);
        Assert.Equal(0, tracker.Stats.Get(0, "fish_caught"));
        Assert.Equal(0, tracker.UnlockedCount(0));
    }

    [Fact]
    public void Tracker_ImportExport_PreservesUnknownIdsAndEvaluatesQuietly()
    {
        var stamp = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc);
        var saved = new SavedAchievements
        {
            Unlocked =
            {
                new SavedUnlock { Id = "first_fish", AtUtc = stamp },
                new SavedUnlock { Id = "future_removed_id", AtUtc = stamp }
            },
            Stats = { ["fish_caught"] = 12 },
            Distinct = { ["stations_visited"] = new List<string> { "beach", "farm", "arena" } }
        };

        var tracker = new AchievementTracker(SampleCatalog());
        var notified = 0;
        tracker.Unlocked += _ => notified++;
        tracker.Import(0, saved);

        // Existing stats satisfy ten_fish and three_stops quietly without toast notifications.
        Assert.Equal(0, notified);
        Assert.True(tracker.IsUnlocked(0, "first_fish"));
        Assert.True(tracker.IsUnlocked(0, "ten_fish"));
        Assert.True(tracker.IsUnlocked(0, "three_stops"));
        Assert.Equal(3, tracker.UnlockedCount(0));

        var exported = tracker.Export(0);
        Assert.Contains(exported.Unlocked, u => u.Id == "future_removed_id");
        Assert.Equal(12, exported.Stats["fish_caught"]);
        Assert.Equal(3, exported.Distinct["stations_visited"].Count);
    }

    [Fact]
    public void Store_RoundTripsAndHandlesMissingCorruptAndFutureVersions()
    {
        var store = new AchievementStore(_root);
        var empty = store.Load();
        Assert.Empty(empty.Unlocked);

        var data = new SavedAchievements
        {
            Unlocked = { new SavedUnlock { Id = "train_first", AtUtc = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc) } },
            Stats = { ["train_rides"] = 3 },
            Distinct = { ["stations_visited"] = new List<string> { "beach", "farm" } }
        };
        store.Save(data);
        Assert.False(File.Exists(store.Path + ".tmp"));

        var loaded = store.Load();
        Assert.Single(loaded.Unlocked);
        Assert.Equal("train_first", loaded.Unlocked[0].Id);
        Assert.Equal(3, loaded.Stats["train_rides"]);
        Assert.Equal(new[] { "beach", "farm" }, loaded.Distinct["stations_visited"]);

        // Corrupt JSON recovers cleanly.
        File.WriteAllText(store.Path, "{ not valid json");
        Assert.Empty(store.Load().Unlocked);

        // Future version recovers cleanly.
        data.Version = SavedAchievements.CurrentVersion + 1;
        store.Save(data);
        Assert.Empty(store.Load().Unlocked);
    }

    [Fact]
    public void Listener_RecordsAllGameEventsAndUnlocksShippedAchievements()
    {
        var catalog = AchievementCatalog.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "achievements.json"));
        var bus = new EventBus();
        var tracker = new AchievementTracker(catalog);
        using var listener = new AchievementListener(bus, tracker, localPlayerId: 0);

        // Train rides & 5 distinct stations.
        foreach (var stop in new[] { "beach", "beach", "farm", "pressworks", "cemetery", "arena" })
            bus.Publish(new StartRideRequest("central", stop, stop, 10, 10, "", "Central", "", stop, 2.5f));
        Assert.True(tracker.IsUnlocked(0, "train_first"));
        Assert.True(tracker.IsUnlocked(0, "train_stations"));
        Assert.Equal(6, tracker.Stats.Get(0, AchievementStats.TrainRides));
        Assert.Equal(5, tracker.Stats.Get(0, AchievementStats.StationsVisited));

        // Fishing (junk ignored) & selling fish.
        bus.Publish(new FishCaughtEvent("old_boot", Junk: true));
        Assert.False(tracker.IsUnlocked(0, "fish_first"));
        bus.Publish(new FishCaughtEvent("carp", Junk: false));
        Assert.True(tracker.IsUnlocked(0, "fish_first"));
        bus.Publish(new FishSoldEvent(10, 120));
        Assert.True(tracker.IsUnlocked(0, "fish_sold"));

        // Casino: loss does not win; natural blackjack, three sevens, big win unlock.
        bus.Publish(new CasinoRoundEvent(0, "roulette", Bet: 50, Payout: 0));
        Assert.False(tracker.IsUnlocked(0, "casino_first_win"));
        bus.Publish(new CasinoRoundEvent(0, "blackjack", Bet: 100, Payout: 250, NaturalBlackjack: true));
        Assert.True(tracker.IsUnlocked(0, "casino_first_win"));
        Assert.True(tracker.IsUnlocked(0, "blackjack_natural"));
        bus.Publish(new CasinoRoundEvent(0, "slots", Bet: 100, Payout: 1200, ThreeSevens: true));
        Assert.True(tracker.IsUnlocked(0, "slots_sevens"));
        Assert.True(tracker.IsUnlocked(0, "casino_big_win"));

        // Purchases & look shops.
        bus.Publish(new PurchaseEvent(0, "bread", 5, PurchaseSource.Stall));
        Assert.True(tracker.IsUnlocked(0, "shop_first"));
        Assert.Equal(0, tracker.Stats.Get(0, AchievementStats.FurnitureBought));
        for (var i = 0; i < 10; i++)
            bus.Publish(new PurchaseEvent(0, "chair", 25, PurchaseSource.FurnitureShop));
        Assert.True(tracker.IsUnlocked(0, "furniture_10"));
        bus.Publish(new LookBoughtEvent(0));
        Assert.True(tracker.IsUnlocked(0, "look_new"));

        // Factory shifts (sent home/walked off ignored, TimeUp counted).
        bus.Publish(new FactoryShiftSettledEvent(1, 40, ShiftEndReason.SentHome));
        bus.Publish(new FactoryShiftSettledEvent(1, 10, ShiftEndReason.WalkedOff));
        Assert.False(tracker.IsUnlocked(0, "factory_first"));
        bus.Publish(new FactoryShiftSettledEvent(2, 95, ShiftEndReason.TimeUp));
        Assert.True(tracker.IsUnlocked(0, "factory_first"));

        // Combat: arena bot kills ignored for town_kills, real town kills counted.
        bus.Publish(new NpcKilledEvent(0, "bot_1", "pistol", IsArenaBot: true, IsPolice: false));
        Assert.Equal(0, tracker.Stats.Get(0, AchievementStats.TownKills));
        for (var i = 0; i < 10; i++)
            bus.Publish(new NpcKilledEvent(0, $"npc_{i}", "pistol", IsArenaBot: false, IsPolice: false));
        Assert.True(tracker.IsUnlocked(0, "town_kills_10"));

        // Arena & Battle Royale.
        bus.Publish(new ArenaMatchFinishedEvent(0, Won: true, Rank: 1, Kills: 100, BattleRoyale: true));
        Assert.True(tracker.IsUnlocked(0, "arena_first"));
        Assert.True(tracker.IsUnlocked(0, "arena_win"));
        Assert.True(tracker.IsUnlocked(0, "royale_win"));
        Assert.True(tracker.IsUnlocked(0, "arena_kills_100"));

        // Police events.
        bus.Publish(new PoliceEvent(PoliceEventKind.StarRaised, 0, Stars: 5));
        bus.Publish(new PoliceEvent(PoliceEventKind.Escaped, 0));
        bus.Publish(new PoliceEvent(PoliceEventKind.Surrendered, 0));
        Assert.True(tracker.IsUnlocked(0, "wanted_five"));
        Assert.True(tracker.IsUnlocked(0, "police_escape"));
        Assert.True(tracker.IsUnlocked(0, "police_arrest"));

        // Aquarium defense, missions, critters.
        bus.Publish(new AquariumDefenseCompletedEvent());
        for (var i = 0; i < 5; i++)
            bus.Publish(new MissionCompletedEvent($"mission_{i}"));
        bus.Publish(new CritterCaughtEvent(0, "chicken"));
        Assert.True(tracker.IsUnlocked(0, "aquarium_defense"));
        Assert.True(tracker.IsUnlocked(0, "missions_5"));
        Assert.True(tracker.IsUnlocked(0, "chicken"));

        // Dispose unsubscribes cleanly.
        listener.Dispose();
        var before = tracker.Stats.Get(0, AchievementStats.FishCaught);
        bus.Publish(new FishCaughtEvent("carp", Junk: false));
        Assert.Equal(before, tracker.Stats.Get(0, AchievementStats.FishCaught));
    }
}
