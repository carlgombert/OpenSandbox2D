using System.Text.Json;
using OpenSandbox2D.Dialogue;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Minigames;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Tests;

/// <summary>Engine pieces added for Chapters 4-6: the safe dial, carry weight, new story conditions and dialogue starts.</summary>
public class EndgameEngineTests
{
    private sealed class State : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Stats { get; } = new();
        public string MapId { get; set; } = "moscow";
        public int Day { get; set; } = 1;
        public float Hour { get; set; } = 12f;
        public float PlayerTileX { get; set; }
        public float PlayerTileY { get; set; }
        public int Cash { get; set; }
        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public bool IsNpcDead(string npcId) => false;
        public int GetStat(string statId) => Stats.TryGetValue(statId, out var v) ? v : 0;
        public void AddStat(string statId, int delta) => Stats[statId] = GetStat(statId) + delta;
    }

    private static StoryCondition Cond(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return StoryCondition.Parse(doc.RootElement, "test");
    }

    // ------------------------------------------------------------------ safe

    [Fact]
    public void Safe_SignalPeaksOnTheNumber_AndSettingOpens()
    {
        var safe = new SafeLock(new[] { 19, 97 }, window: 10f);
        Assert.Equal(0f, safe.Signal);
        safe.Turn(14f);
        Assert.InRange(safe.Signal, 0.4f, 0.6f);
        safe.Turn(10f); // passes 19: the wheel catches on it
        Assert.Equal(19, safe.Reading);
        Assert.Equal(1f, safe.Signal);
        Assert.Equal(SafeSetResult.WheelSet, safe.TrySet());
        Assert.Equal(1, safe.CurrentWheel);

        safe.Turn(-22f); // wraps below zero to 97
        Assert.Equal(97, safe.Reading);
        Assert.Equal(SafeSetResult.Opened, safe.TrySet());
        Assert.True(safe.IsOpen);
    }

    [Fact]
    public void Safe_WrongNumberJams_AndTheDialWontTurnUntilItClears()
    {
        var safe = new SafeLock(new[] { 50 }, jamSeconds: 1f);
        safe.Turn(30f);
        Assert.Equal(SafeSetResult.Jammed, safe.TrySet());
        Assert.Equal(1, safe.Jams);
        Assert.Equal(0, safe.Turn(5f));
        Assert.Equal(30, safe.Reading);
        safe.Update(1.1f);
        safe.Turn(5f);
        Assert.Equal(35, safe.Reading);
    }

    [Fact]
    public void Safe_DetentHoldsTheNumber_ForSmallNudges()
    {
        var safe = new SafeLock(new[] { 40 });
        safe.Turn(45f);
        Assert.Equal(40, safe.Reading);
        safe.Turn(0.3f);
        Assert.Equal(40, safe.Reading);
        safe.Turn(2f);
        Assert.NotEqual(40, safe.Reading);
    }

    [Fact]
    public void Safe_PresetSkipsWheels()
    {
        var safe = new SafeLock(new[] { 12, 34, 56 });
        safe.Preset(1);
        Assert.True(safe.IsWheelSet(0));
        Assert.Equal(1, safe.CurrentWheel);
        safe.Turn(34f);
        Assert.Equal(SafeSetResult.WheelSet, safe.TrySet());
    }

    // ------------------------------------------------------------------ carry

    [Fact]
    public void Carry_HeavyItemsSlow_WithAFloor()
    {
        var crate = new ItemDef("crate_whistles", "", "Crate", ItemCategory.Misc, heavy: 0.7f);
        var bread = new ItemDef("bread", "", "Bread", ItemCategory.Consumable);
        ItemDef? Find(string id) => id == crate.Id ? crate : id == bread.Id ? bread : null;
        Assert.Equal(1f, CarryLoad.SpeedScale(new[] { ("bread", 3) }, Find));
        Assert.Equal(0.7f, CarryLoad.SpeedScale(new[] { ("crate_whistles", 1), ("bread", 1) }, Find), 0.001f);
        Assert.Equal(CarryLoad.Floor, CarryLoad.SpeedScale(new[] { ("crate_whistles", 9) }, Find));
    }

    // ------------------------------------------------------------------ conditions

    [Fact]
    public void Condition_Near_AtLeast_Cash_Stat()
    {
        var s = new State { PlayerTileX = 160.5f, PlayerTileY = 33.5f, Cash = 90 };
        Assert.True(Cond("""{ "near": [160, 33, 2] }""").Evaluate(s));
        Assert.False(Cond("""{ "near": [150, 33, 2] }""").Evaluate(s));

        var three = Cond("""{ "atLeast": { "n": 2, "of": [ { "flag": "a" }, { "flag": "b" }, { "flag": "c" } ] } }""");
        s.SetFlag("a");
        Assert.False(three.Evaluate(s));
        s.SetFlag("c");
        Assert.True(three.Evaluate(s));

        Assert.True(Cond("""{ "cash": 90 }""").Evaluate(s));
        Assert.False(Cond("""{ "cash": 91 }""").Evaluate(s));

        var stat = Cond("""{ "stat": { "grisha_stories": 5 } }""");
        s.AddStat("grisha_stories", 4);
        Assert.False(stat.Evaluate(s));
        s.AddStat("grisha_stories", 1);
        Assert.True(stat.Evaluate(s));
    }

    [Fact]
    public void Effects_ParseCashStatNoticeSleepMinigame()
    {
        using var doc = JsonDocument.Parse("""
            { "e": [ { "giveCash": 40 }, { "takeCash": 5 }, { "addStat": "bread_runs", "count": 2 },
                     { "notice": "Shut." }, { "sleep": true }, { "minigame": "safe:barbu" } ] }
            """);
        var list = StoryEffect.ParseList(doc.RootElement, "e", "test");
        Assert.Equal(new GiveCashEffect(40), list[0]);
        Assert.Equal(new TakeCashEffect(5), list[1]);
        Assert.Equal(new AddStatEffect("bread_runs", 2), list[2]);
        Assert.Equal(new NoticeEffect("Shut."), list[3]);
        Assert.IsType<SleepEffect>(list[4]);
        Assert.Equal(new MinigameEffect("safe:barbu"), list[5]);
    }

    // ------------------------------------------------------------------ dialogue

    private sealed class Ctx : IDialogueContext
    {
        public HashSet<string> Flags { get; } = new();
        public Dictionary<string, int> Stats { get; } = new();
        public bool HasItem(string itemId, int minCount = 1) => false;
        public bool HasFlag(string flag) => Flags.Contains(flag);
        public int GetStat(string statId) => Stats.TryGetValue(statId, out var v) ? v : 0;
        public void GiveItem(string itemId, int amount = 1) { }
        public bool TryTakeItem(string itemId, int amount = 1) => true;
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public void SetStat(string statId, int value) => Stats[statId] = value;
    }

    [Fact]
    public void Dialogue_ConditionalStart_FlagLists_AndNewEffects()
    {
        var g = DialogueLoader.LoadFromJson("""
            { "id": "t", "start": "greet",
              "starts": [ { "requires": { "flags": ["a", "b"] }, "node": "both" },
                          { "requires": { "anyFlag": ["a", "b"], "notFlags": ["c"] }, "node": "one" } ],
              "nodes": {
                "greet": { "en": "Hello.", "choices": [ { "en": "Bye.", "effects": [ { "clearFlag": "a" }, { "addStat": "n", "amount": 3 } ] } ] },
                "one":   { "en": "One." },
                "both":  { "en": "Both." } } }
            """);
        var ctx = new Ctx();
        var r = new DialogueRunner();
        r.Start(g, ctx);
        Assert.Equal("Hello.", r.CurrentNode!.En);
        ctx.Flags.Add("a");
        ctx.Flags.Add("x");
        r.Start(g, ctx);
        Assert.Equal("One.", r.CurrentNode!.En);
        ctx.Flags.Add("b");
        r.Start(g, ctx);
        Assert.Equal("Both.", r.CurrentNode!.En);

        ctx.Flags.Clear();
        r.Start(g, ctx);
        ctx.Flags.Add("a");
        r.Choose(0);
        Assert.DoesNotContain("a", ctx.Flags);
        Assert.Equal(3, ctx.GetStat("n"));
    }
}
