using System.Text.Json;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Story;
using Xunit;

namespace OpenSandbox2D.Tests;

public class StorySpotTests
{
    private sealed class State : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Items { get; } = new();
        public string MapId { get; set; } = "town_center";
        public int Day => 1;
        public float Hour { get; set; } = 12f;
        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => Items.Contains(itemId);
        public bool IsNpcDead(string npcId) => false;
    }

    private const string Spots = """
        { "spots": [
          { "id": "valve", "map": "town_center", "x": 103, "y": 17, "prompt": "Unbolt the valve",
            "show": { "flag": "deed_signed" },
            "require": { "hourFrom": 22, "hourTo": 6 },
            "blocked": "Too many people about.",
            "effects": [ { "setFlag": "valve_taken" }, { "giveItem": "governor_valve" } ],
            "cutscene": "the_valve" }
        ] }
        """;

    [Fact]
    public void Spot_ShowsOnItsMap_WhenItsStepIsOpen()
    {
        var world = new StoryWorld(StorySpot.ParseList(Spots, "t"), Array.Empty<DoorLock>());
        var s = new State();
        Assert.Empty(world.Shown(s));
        s.SetFlag("deed_signed");
        Assert.Single(world.Shown(s));
        s.MapId = "interior_bar";
        Assert.Empty(world.Shown(s));
    }

    [Fact]
    public void Spot_SaysNo_InWorld_UntilItsRequirementHolds_ThenFiresOnce()
    {
        var spot = StorySpot.ParseList(Spots, "t")[0];
        var s = new State();
        s.SetFlag("deed_signed");

        Assert.Equal("Too many people about.", StoryWorld.Use(spot, s, out var none));
        Assert.Empty(none);
        Assert.False(s.HasFlag("valve_taken"));

        s.Hour = 23f;
        Assert.Null(StoryWorld.Use(spot, s, out var host));
        Assert.True(s.HasFlag("valve_taken"));
        Assert.Equal(new StoryEffect[] { new GiveItemEffect("governor_valve"), new CutsceneEffect("the_valve") }, host);
        Assert.False(spot.IsShown(s));
    }

    [Fact]
    public void Spot_Reach_IsMeasuredFromTheTileCentre()
    {
        var spot = StorySpot.ParseList(Spots, "t")[0];
        Assert.True(spot.InReach(103.5f, 18.9f));
        Assert.False(spot.InReach(105.5f, 17.5f));
    }

    [Fact]
    public void Spot_WithRequire_NeedsBlockedText()
    {
        Assert.Throws<InvalidDataException>(() => StorySpot.ParseList("""
            { "spots": [ { "id": "a", "map": "m", "x": 1, "y": 1, "prompt": "p", "require": { "flag": "f" } } ] }
            """, "t"));
    }

    [Fact]
    public void Lock_KeepsTheDoorShut_UntilItsConditionHolds()
    {
        var locks = DoorLock.ParseList("""
            { "locks": [ { "map": "town_center", "x": 123, "y": 15, "open": { "item": "key_lost_property" },
                           "locked": "Locked." } ] }
            """, "t");
        var world = new StoryWorld(Array.Empty<StorySpot>(), locks);
        var s = new State();
        Assert.Equal("Locked.", world.LockedText("town_center", 123, 15, s));
        Assert.Null(world.LockedText("town_center", 40, 12, s));
        s.Items.Add("key_lost_property");
        Assert.Null(world.LockedText("town_center", 123, 15, s));
    }

    [Fact]
    public void Content_SpotsAndLocksResolve()
    {
        var content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");
        var world = StoryWorld.LoadFromDirectory(Path.Combine(content, "story"));
        var cutscenes = CutsceneCatalog.LoadFromDirectory(Path.Combine(content, "cutscenes"));
        using var itemsDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "data", "items.json")));
        var items = itemsDoc.RootElement.EnumerateArray().Select(i => i.GetProperty("id").GetString()!).ToHashSet();
        using var npcDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "data", "npcs.json")));
        var npcArray = npcDoc.RootElement.ValueKind == JsonValueKind.Array ? npcDoc.RootElement : npcDoc.RootElement.GetProperty("npcs");
        var npcs = npcArray.EnumerateArray().Select(n => n.GetProperty("id").GetString()!).ToHashSet();

        var problems = new List<string>();
        void CheckItem(string ctx, string? item)
        {
            if (item is null)
                return;
            if (!items.Contains(item))
                problems.Add($"{ctx}: item {item}");
            else if (!File.Exists(Path.Combine(content, "icons", $"icon_{item}.sprite.json")))
                problems.Add($"{ctx}: icon for {item}");
        }

        void CheckCondition(string ctx, StoryCondition c)
        {
            CheckItem(ctx, c.Item);
            foreach (var npc in new[] { c.NpcAlive, c.NpcDead })
            {
                if (npc is not null && !npcs.Contains(npc))
                    problems.Add($"{ctx}: npc {npc}");
            }

            foreach (var sub in c.Any.Concat(c.All))
                CheckCondition(ctx, sub);
            if (c.Not is { } not)
                CheckCondition(ctx, not);
        }

        Assert.NotEmpty(world.Spots);
        foreach (var spot in world.Spots)
        {
            var ctx = $"spot {spot.Id}";
            if (!File.Exists(Path.Combine(content, "maps", $"{spot.Map}.json")))
                problems.Add($"{ctx}: map {spot.Map}");
            CheckCondition(ctx, spot.Show);
            CheckCondition(ctx, spot.Require);
            foreach (var e in spot.Effects)
            {
                switch (e)
                {
                    case GiveItemEffect give: CheckItem(ctx, give.ItemId); break;
                    case TakeItemEffect take: CheckItem(ctx, take.ItemId); break;
                    case CutsceneEffect cut when !cutscenes.TryGet(cut.CutsceneId, out _): problems.Add($"{ctx}: cutscene {cut.CutsceneId}"); break;
                }
            }

            if (spot.Cutscene is { } id && !cutscenes.TryGet(id, out _))
                problems.Add($"{ctx}: cutscene {id}");
        }

        foreach (var l in world.Locks)
        {
            var path = Path.Combine(content, "maps", $"{l.Map}.json");
            if (!File.Exists(path))
            {
                problems.Add($"lock {l.Map}: map");
                continue;
            }

            using var map = JsonDocument.Parse(File.ReadAllText(path));
            var isDoor = map.RootElement.GetProperty("doors").EnumerateArray()
                .Any(d => d.GetProperty("x").GetInt32() == l.X && d.GetProperty("y").GetInt32() == l.Y);
            if (!isDoor)
                problems.Add($"lock {l.Map} ({l.X},{l.Y}): no door there");
            CheckCondition($"lock {l.Map}", l.Open);
        }

        Assert.Empty(problems);
    }
}
