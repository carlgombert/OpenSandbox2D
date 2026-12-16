using System.Text.Json;
using OpenSandbox2D.Story;
using OpenSandbox2D.Travel;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

public class JournalTests
{
    private sealed class State : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string MapId { get; set; } = "town_center";
        public int Day => 1;
        public float Hour => 8f;
        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public bool IsNpcDead(string npcId) => false;
    }

    private static MissionDef Mission(string json) => MissionDef.Parse(json, "test.json");

    private static readonly MapRouter Town = new(new[]
    {
        new MapLink("town_center", 6, 37, "interior_home", MapLinkKind.Door),
        new MapLink("interior_home", 7, 10, "town_center", MapLinkKind.Door),
        new MapLink("town_center", 40, 12, "interior_station", MapLinkKind.Door),
        new MapLink("interior_station", 9, 10, "town_center", MapLinkKind.Door),
        new MapLink("interior_station", 14, 4, "beach", MapLinkKind.Train, "Beach"),
        new MapLink("beach", 28, 7, "town_center", MapLinkKind.Train, "Central")
    });

    // ------------------------------------------------------------------ router

    [Fact]
    public void Router_FirstStep_WalksThroughDoors()
    {
        var step = Town.FirstStep("interior_home", "interior_station", allowTrains: false);
        Assert.NotNull(step);
        Assert.Equal("town_center", step!.ToMap);
        Assert.Equal((7, 10), (step.X, step.Y));
        Assert.Null(Town.FirstStep("town_center", "town_center", allowTrains: true));
    }

    [Fact]
    public void Router_Trains_OnlyWhenTheyRun()
    {
        Assert.Null(Town.FirstStep("interior_home", "beach", allowTrains: false));
        var step = Town.FirstStep("interior_home", "beach", allowTrains: true);
        Assert.Equal("town_center", step!.ToMap);
        var kiosk = Town.FirstStep("interior_station", "beach", allowTrains: true);
        Assert.Equal(MapLinkKind.Train, kiosk!.Kind);
    }

    [Fact]
    public void Router_ReadsDoorsFromMapJson()
    {
        var links = MapRouter.DoorsFromMapJson("a", """{ "doors": [ { "x": 3, "y": 4, "target": "b", "spawnX": 1, "spawnY": 1 } ] }""").ToList();
        Assert.Single(links);
        Assert.Equal(new MapLink("a", 3, 4, "b", MapLinkKind.Door), links[0]);
        Assert.Empty(MapRouter.DoorsFromMapJson("a", "{}"));
    }

    [Fact]
    public void Router_TrainLinks_GoToArrivalMaps()
    {
        var stations = new[]
        {
            new StationDef("central", "", "Central", "interior_station", 14, 4, 12, 5, arriveMapId: "town_center"),
            new StationDef("beach", "", "Beach", "beach", 28, 7, 24, 9)
        };
        var links = MapRouter.TrainLinks(stations).ToList();
        Assert.Contains(links, l => l is { FromMap: "interior_station", ToMap: "beach", LabelEn: "Beach" });
        Assert.Contains(links, l => l is { FromMap: "beach", ToMap: "town_center", X: 28, Y: 7 });
        Assert.Equal(2, links.Count);
    }

    [Fact]
    public void Router_Content_EveryMapReachesTownOnFoot()
    {
        var root = CutsceneRunnerTests.FindRepoRoot();
        var router = MapRouter.Load(Path.Combine(root, "content", "maps"), Array.Empty<StationDef>());
        foreach (var map in new[] { "interior_home", "interior_admin", "interior_bar", "interior_station" })
        {
            Assert.NotNull(router.FirstStep(map, "town_center", allowTrains: false));
            Assert.NotNull(router.FirstStep("town_center", map, allowTrains: false));
        }

        Assert.DoesNotContain(router.LinksFrom("set_breakdown"), _ => true);
    }

    // ------------------------------------------------------------------ locator

    private static ObjectiveLocator Locator(NpcSpot? pavel = null) => new(
        Town,
        id => id == "conductor_pavel" ? pavel : null,
        map => map == "interior_home" ? "Your Flat" : map == "town_center" ? "Town Center" : map);

    [Fact]
    public void Locator_PointsAtTheSpot_OnTheSameMap()
    {
        var m = Locator().Locate(new ObjectiveTarget("town_center", 102, 37, null, "Door"), "town_center", false);
        Assert.Equal(new ObjectiveMarker(MarkerKind.Here, 102, 37, "Door"), m);
    }

    [Fact]
    public void Locator_WholeMapTarget_LeadsToTheDoor_ThenStops()
    {
        var target = new ObjectiveTarget("interior_home", null, null, null, null);
        var m = Locator().Locate(target, "town_center", false);
        Assert.Equal(MarkerKind.Door, m!.Kind);
        Assert.Equal((6.5f, 37.5f), (m.TileX, m.TileY));
        Assert.Equal("Your Flat", m.LabelEn);
        Assert.Null(Locator().Locate(target, "interior_home", false));
    }

    [Fact]
    public void Locator_FollowsNpc_AcrossMaps()
    {
        var target = new ObjectiveTarget(null, null, null, "conductor_pavel", null);
        var inStation = Locator(new NpcSpot("interior_station", 5, 6, "Pavel"));
        var here = inStation.Locate(target, "interior_station", false);
        Assert.Equal(new ObjectiveMarker(MarkerKind.Here, 5, 6, "Pavel", FollowsNpc: true), here);
        var fromHome = inStation.Locate(target, "interior_home", false);
        Assert.Equal(MarkerKind.Door, fromHome!.Kind);
        Assert.Equal("Town Center", fromHome.LabelEn);
        Assert.Null(Locator().Locate(target, "town_center", false));
    }

    [Fact]
    public void Locator_TrainCaption()
    {
        var m = Locator().Locate(new ObjectiveTarget("beach", 3, 3, null, null), "interior_station", trainsRun: true);
        Assert.Equal(MarkerKind.Train, m!.Kind);
        Assert.Equal("Train to Beach", m.LabelEn);
        Assert.Null(Locator().Locate(new ObjectiveTarget("beach", 3, 3, null, null), "interior_station", trainsRun: false));
    }

    // ------------------------------------------------------------------ journal

    private const string Ordered = """
        { "id": "a", "title": "A", "start": { "flag": "go" },
          "objectives": [
            { "id": "one", "en": "One", "done": { "flag": "x" }, "target": { "map": "interior_home" } },
            { "id": "two", "en": "Two", "done": { "flag": "y" } },
            { "id": "three", "en": "Three", "done": { "flag": "z" } } ] }
        """;

    private const string Loose = """
        { "id": "b", "title": "B", "group": "side", "ordered": false,
          "objectives": [
            { "id": "p", "en": "P", "done": { "flag": "p" } },
            { "id": "q", "en": "Q", "done": { "flag": "q" } } ] }
        """;

    [Fact]
    public void Journal_ShowsOnlyStartedMissions_AndHidesLaterSteps()
    {
        var story = new StoryDirector(new[] { Mission(Ordered) }, Array.Empty<StoryBeat>());
        var s = new State();
        story.Update(s);
        Assert.Empty(Journal.Build(story, s));

        s.SetFlag("go");
        story.Update(s);
        var entry = Assert.Single(Journal.Build(story, s));
        Assert.Equal(JournalStatus.Active, entry.Status);
        Assert.True(entry.Tracked);
        Assert.Equal(new[] { "one" }, entry.Objectives.Select(o => o.Id));
        Assert.Equal("interior_home", entry.Current!.Target!.Map);

        s.SetFlag("x");
        story.Update(s);
        entry = Journal.Build(story, s)[0];
        Assert.Equal(new[] { "one", "two" }, entry.Objectives.Select(o => o.Id));
        Assert.Equal("two", entry.Current!.Id);
    }

    [Fact]
    public void Journal_TrackedFirst_DoneLast_UnorderedShowsAll()
    {
        var story = new StoryDirector(new[] { Mission(Ordered), Mission(Loose) }, Array.Empty<StoryBeat>());
        var s = new State();
        s.SetFlag("go");
        story.Update(s);
        story.Focus("b");
        var list = Journal.Build(story, s);
        Assert.Equal(new[] { "b", "a" }, list.Select(e => e.Id));
        Assert.Equal(2, list[0].Objectives.Count);

        foreach (var f in new[] { "x", "y", "z" })
            s.SetFlag(f);
        story.Update(s);
        list = Journal.Build(story, s);
        Assert.Equal(JournalStatus.Done, list[^1].Status);
        Assert.Null(list[^1].Current);
        Assert.All(list[^1].Objectives, o => Assert.True(o.Done));
    }

    [Fact]
    public void Target_Parse_RejectsHalfAPoint()
    {
        Assert.Throws<InvalidDataException>(() => Mission("""
            { "id": "c", "title": "C", "objectives": [ { "id": "o", "en": "O", "done": { "flag": "f" },
              "target": { "map": "town_center", "x": 3 } } ] }
            """));
        Assert.Throws<InvalidDataException>(() => Mission("""
            { "id": "c", "title": "C", "objectives": [ { "id": "o", "en": "O", "done": { "flag": "f" },
              "target": { "label": "nowhere" } } ] }
            """));
    }

    [Fact]
    public void Content_ObjectiveTargets_NameRealMapsAndNpcs()
    {
        var root = CutsceneRunnerTests.FindRepoRoot();
        var story = StoryLoader.LoadFromDirectory(Path.Combine(root, "content", "story"));
        using var npcs = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "content", "data", "npcs.json")));
        var npcIds = npcs.RootElement.EnumerateArray().Select(n => n.GetProperty("id").GetString()).ToHashSet();
        foreach (var m in story.Missions)
        foreach (var o in m.Objectives)
        {
            if (o.Target?.Map is { } map)
                Assert.True(File.Exists(Path.Combine(root, "content", "maps", $"{map}.json")), $"{m.Id}.{o.Id}: no map {map}");
            if (o.Target?.Npc is { } npc)
                Assert.Contains(npc, npcIds);
        }
    }
}
