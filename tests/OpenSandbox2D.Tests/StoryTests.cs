using System.Text.Json;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Tests;

public class StoryTests
{
    private sealed class FakeState : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Items { get; } = new();
        public HashSet<string> Dead { get; } = new();
        public string MapId { get; set; } = "town_center";
        public int Day { get; set; } = 1;
        public float Hour { get; set; } = 8f;

        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => Items.TryGetValue(itemId, out var n) && n >= minCount;
        public bool IsNpcDead(string npcId) => Dead.Contains(npcId);
    }

    private static StoryCondition Cond(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return StoryCondition.Parse(doc.RootElement, "test");
    }

    private static MissionDef Mission(string json) => MissionDef.Parse(json, "test.json");

    // ------------------------------------------------------------------ conditions

    [Fact]
    public void Condition_AllKeysMustHold()
    {
        var s = new FakeState { MapId = "interior_admin" };
        var c = Cond("""{ "flag": "a", "notFlag": ["b"], "map": "interior_admin" }""");
        Assert.False(c.Evaluate(s));
        s.SetFlag("a");
        Assert.True(c.Evaluate(s));
        s.SetFlag("b");
        Assert.False(c.Evaluate(s));
    }

    [Fact]
    public void Condition_HoursWrapPastMidnight_AndAnyNot()
    {
        var night = Cond("""{ "hourFrom": 22, "hourTo": 5 }""");
        Assert.True(night.Evaluate(new FakeState { Hour = 23f }));
        Assert.True(night.Evaluate(new FakeState { Hour = 2f }));
        Assert.False(night.Evaluate(new FakeState { Hour = 12f }));

        var c = Cond("""{ "any": [ { "flag": "x" }, { "npcDead": "nina" } ], "not": { "item": "bread", "min": 2 } }""");
        var s = new FakeState();
        Assert.False(c.Evaluate(s));
        s.Dead.Add("nina");
        Assert.True(c.Evaluate(s));
        s.Items["bread"] = 2;
        Assert.False(c.Evaluate(s));
    }

    [Fact]
    public void Condition_UnknownKeyIsAnError()
    {
        Assert.Throws<InvalidDataException>(() => Cond("""{ "flags": "typo" }"""));
    }

    // ------------------------------------------------------------------ missions

    private const string Ordered = """
        {
          "id": "flat", "title": "Flat", "group": "intro",
          "start": { "flag": "go" },
          "objectives": [
            { "id": "find", "en": "Find it.", "done": { "map": "interior_home" } },
            { "id": "meet", "en": "Meet her.", "done": { "flag": "met" } }
          ],
          "onComplete": [ { "setFlag": "flat_reward" }, { "giveItem": "bread", "count": 2 } ]
        }
        """;

    [Fact]
    public void Mission_StartsLatchesInOrderAndCompletes()
    {
        var m = Mission(Ordered);
        var story = new StoryDirector(new[] { m }, Array.Empty<StoryBeat>());
        var s = new FakeState();

        Assert.True(story.Update(s).IsEmpty);
        Assert.False(StoryDirector.IsActive(m, s));

        s.SetFlag("go");
        s.SetFlag("met");                       // second objective holds early: ordered, so it waits
        var started = story.Update(s);
        Assert.Contains(started.Notices, n => n is MissionStartedNotice);
        Assert.True(StoryDirector.IsActive(m, s));
        Assert.Equal("find", StoryDirector.OpenObjectives(m, s).Single().Id);
        Assert.Same(m, story.Tracked(s));

        s.MapId = "interior_home";
        var done = story.Update(s);
        Assert.Equal(2, done.Notices.OfType<ObjectiveDoneNotice>().Count());
        Assert.Contains(done.Notices, n => n is MissionCompletedNotice);
        Assert.True(StoryDirector.IsDone(m, s));
        Assert.False(s.HasFlag(m.ActiveFlag));
        Assert.True(s.HasFlag("flat_reward"));                   // flag effects applied directly
        Assert.Contains(done.HostEffects, e => e is GiveItemEffect { ItemId: "bread", Count: 2 });
        Assert.Null(story.Tracked(s));
    }

    [Fact]
    public void Mission_ObjectivesLatch_EvenIfConditionLaterFails()
    {
        var m = Mission(Ordered);
        var story = new StoryDirector(new[] { m }, Array.Empty<StoryBeat>());
        var s = new FakeState { MapId = "interior_home" };
        s.SetFlag("go");
        story.Update(s);
        s.MapId = "town_center";                // walked back out
        story.Update(s);
        Assert.True(StoryDirector.IsObjectiveDone(m, m.Objectives[0], s));
        Assert.Equal("meet", StoryDirector.OpenObjectives(m, s).Single().Id);
    }

    [Fact]
    public void Mission_Unordered_ShowsAllOpen_AndChainsIntoNextMission()
    {
        var fix = Mission("""
            {
              "id": "fix", "title": "Fix", "group": "main", "ordered": false,
              "objectives": [
                { "id": "valve", "en": "Valve.", "done": { "flag": "valve" } },
                { "id": "lamp", "en": "Lamp.", "done": { "flag": "lamp" } }
              ]
            }
            """);
        var after = Mission("""
            { "id": "after", "title": "After", "start": { "flag": "mission_fix_done" },
              "objectives": [ { "id": "x", "en": "X.", "done": { "flag": "never" } } ] }
            """);
        var story = new StoryDirector(new[] { fix, after }, Array.Empty<StoryBeat>());
        var s = new FakeState();
        story.Update(s);
        Assert.Equal(2, StoryDirector.OpenObjectives(fix, s).Count);

        s.SetFlag("lamp");
        story.Update(s);
        Assert.Equal("valve", StoryDirector.OpenObjectives(fix, s).Single().Id);

        s.SetFlag("valve");
        var u = story.Update(s);                // completing fix starts "after" in the same update
        Assert.True(StoryDirector.IsDone(fix, s));
        Assert.True(StoryDirector.IsActive(after, s));
        Assert.Contains(u.Notices, n => n is MissionStartedNotice { Mission.Id: "after" });
    }

    // ------------------------------------------------------------------ beats

    [Fact]
    public void Beat_FiresOnceInFileOrder()
    {
        var beats = StoryBeat.ParseList("""
            { "beats": [
              { "id": "a", "when": { "map": "interior_home" }, "cutscene": "cut_a", "effects": [ { "setFlag": "x" }, { "toast": "hi" } ] },
              { "id": "b", "when": {}, "cutscene": "cut_b" }
            ] }
            """, "beats.json");
        var story = new StoryDirector(Array.Empty<MissionDef>(), beats);
        var s = new FakeState { MapId = "interior_home" };

        var first = story.NextBeat(s, out var effects);
        Assert.Equal("a", first!.Id);
        Assert.True(s.HasFlag("beat_a"));
        Assert.True(s.HasFlag("x"));
        Assert.Contains(effects, e => e is ToastEffect);

        Assert.Equal("b", story.NextBeat(s, out _)!.Id);
        Assert.Null(story.NextBeat(s, out _));
    }

    // ------------------------------------------------------------------ cutscene steps used by the story

    [Fact]
    public void Actors_SpawnWalkAndVanishAtEnd()
    {
        var runner = new CutsceneRunner();
        runner.Start(new CutsceneScript("t", new CutsceneStep[]
        {
            new SpawnActorStep("barbu", "npc_barbu", 2f, 2f, "north"),
            new MoveActorStep("barbu", 6f, 2f, 1f),
            new WaitStep(0.2f)
        }));
        runner.AdvanceFixed(0.5f);
        var a = Assert.Single(runner.Actors);
        Assert.True(a.Moving);
        Assert.Equal("east", a.Facing);
        Assert.InRange(a.TileX, 3.8f, 4.2f);

        runner.AdvanceFixed(0.6f);
        Assert.False(runner.Actors[0].Moving);
        Assert.InRange(runner.Actors[0].TileX, 5.999f, 6.001f);

        runner.AdvanceFixed(1f);
        Assert.False(runner.Active);
        Assert.Empty(runner.Actors);
    }

    [Fact]
    public void DialogueStep_WaitsForTheHostToCloseIt()
    {
        var open = false;
        var runner = new CutsceneRunner { IsDialogueOpen = () => open };
        runner.Start(new CutsceneScript("t", new CutsceneStep[]
        {
            new DialogueStep("reading_gruzin", "notary_gruzin"),
            new SetFlagStep("after")
        }));
        runner.Advance(0.016f);
        Assert.Contains(runner.DrainEvents(), e => e is CutsceneDialogueEvent { DialogueId: "reading_gruzin" });
        open = true;

        runner.AdvanceFixed(2f);
        Assert.True(runner.Active);
        Assert.Empty(runner.DrainEvents());

        open = false;
        runner.Advance(0.016f);
        Assert.Contains(runner.DrainEvents(), e => e is CutsceneFlagEvent { Flag: "after" });
    }

    [Fact]
    public void Skip_AppliesLastTimeMapAndFlags()
    {
        var repo = CutsceneRunnerTests.FindRepoRoot();
        var catalog = CutsceneCatalog.LoadFromDirectory(Path.Combine(repo, "content", "cutscenes"));
        Assert.True(catalog.TryGet("prologue", out var prologue));

        var runner = new CutsceneRunner();
        runner.Start(prologue);
        runner.AdvanceFixed(1f);
        runner.DrainEvents();
        runner.Skip();
        var events = runner.DrainEvents();
        Assert.Contains(events, e => e is CutsceneMapEvent { MapId: "interior_admin" });
        Assert.Contains(events, e => e is CutsceneTimeEvent { Hour: 8f });
        Assert.Contains(events, e => e is CutsceneFlagEvent { Flag: "prologue_done", Value: true });
        Assert.Contains(events, e => e is CutsceneFlagEvent { Flag: "prologue_pending", Value: false });
    }

    [Fact]
    public void SeamlessStart_KeepsTheLetterboxIn()
    {
        var runner = new CutsceneRunner();
        runner.Start(new CutsceneScript("t", new CutsceneStep[] { new WaitStep(1f) }), seamless: true);
        Assert.Equal(1f, runner.LetterboxProgress);
    }

    // ------------------------------------------------------------------ content integrity

    /// <summary>
    /// Plays Chapter 1's gate on the real content: dialogue choices become flags and items here, spots are
    /// used through <see cref="StoryWorld.Use"/>. It must end with the First Departure beat.
    /// </summary>
    [Fact]
    public void Content_FixThe640_PlaysThroughToFirstDeparture()
    {
        var storyDir = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "story");
        var story = StoryLoader.LoadFromDirectory(storyDir);
        var world = StoryWorld.LoadFromDirectory(storyDir);
        var s = new FakeState();
        void Give(string id) => s.Items[id] = s.Items.GetValueOrDefault(id) + 1;
        void Take(string id) => s.Items[id] = Math.Max(0, s.Items.GetValueOrDefault(id) - 1);
        void Use(string spotId, string map, float hour)
        {
            s.MapId = map;
            s.Hour = hour;
            var spot = world.Shown(s).SingleOrDefault(x => x.Id == spotId);
            Assert.True(spot is not null, $"spot {spotId} not shown");
            Assert.Null(StoryWorld.Use(spot!, s, out var effects));
            foreach (var e in effects)
            {
                if (e is GiveItemEffect g) Give(g.ItemId);
                if (e is TakeItemEffect t) Take(t.ItemId);
            }

            story.Update(s);
        }

        void Say(params string[] flags)
        {
            foreach (var f in flags) s.SetFlag(f);
            story.Update(s);
        }

        Give("ticket_640");
        Give("bread");
        Say("prologue_done", "reading_done", "asked_pavel_train", "pavel_list");
        var fix = story.Find("fix_the_640")!;
        Assert.True(StoryDirector.IsActive(fix, s));

        // Valve: Ivan, Gruzin, the tractor (refused by day), Pavel.
        Say("ivan_valve_tip"); Give("wrench");
        Say("deed_drafted"); Give("deed_donation");
        Use("tractor_sign", "town_center", 12f);
        s.Hour = 12f;
        var valve = world.Shown(s).Single(x => x.Id == "tractor_valve");
        Assert.NotNull(StoryWorld.Use(valve, s, out _));      // Dusya is watching
        Use("tractor_valve", "town_center", 23f);
        Assert.True(s.HasItem("governor_valve"));
        Take("governor_valve"); Say("valve_fitted");

        // Lantern: Lena, her coat rack after her shift, the locked door, shelf six, Nina.
        Say("lena_key_promised");
        Assert.NotNull(world.LockedText("town_center", 123, 15, s));
        Use("lena_key", "interior_lena", 15f);
        Assert.Null(world.LockedText("town_center", 123, 15, s));
        Use("shelf_six", "interior_lost_property", 15f);
        Assert.True(s.HasItem("signal_lantern"));
        Take("bread"); Take("signal_lantern"); Give("signal_lantern_full"); Say("lantern_filled");
        Take("signal_lantern_full"); Say("lantern_fitted");

        // Timetable: Barbu, her safe at night, Boris, Olga, Boris, Pavel.
        Say("barbu_refused_timetable");
        Use("barbu_safe", "interior_bar", 21f);          // opens the dial; the safe's onOpen gives the timetable
        Give("timetable"); Say("took_timetable");
        Assert.True(s.HasItem("timetable"));
        Say("tea_debt_active");
        Say("got_stamp");
        Say("timetable_stamped");
        Say("timetable_filed");

        Assert.True(StoryDirector.IsDone(fix, s));
        foreach (var id in new[] { "the_640", "governor_valve", "signal_lantern", "stamped_timetable" })
            Assert.True(StoryDirector.IsDone(story.Find(id)!, s), id);
        Assert.Equal("first_departure", story.NextBeat(s, out _)?.Id);
    }

    [Fact]
    public void Content_StoryReferencesResolve()
    {
        var repo = CutsceneRunnerTests.FindRepoRoot();
        var content = Path.Combine(repo, "content");
        var story = StoryLoader.LoadFromDirectory(Path.Combine(content, "story"));
        var cutscenes = CutsceneCatalog.LoadFromDirectory(Path.Combine(content, "cutscenes"));
        using var itemsDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "data", "items.json")));
        var items = itemsDoc.RootElement.EnumerateArray().Select(i => i.GetProperty("id").GetString()!).ToHashSet();
        // furniture is carried in the bag too (ItemCatalog.AddFurniture): keepsakes are given as items
        using var furnitureDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "data", "furniture.json")));
        items.UnionWith(furnitureDoc.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()!));

        Assert.NotEmpty(story.Missions);
        Assert.Contains(story.Beats, b => b.Id == "prologue");
        foreach (var beat in story.Beats)
        {
            if (beat.Cutscene is { } id)
                Assert.True(cutscenes.TryGet(id, out _), $"beat {beat.Id}: missing cutscene {id}");
        }

        var problems = new List<string>();
        foreach (var (id, script) in cutscenes.All)
        {
            foreach (var step in Flatten(script.Steps))
            {
                switch (step)
                {
                    case LoadMapStep map when !File.Exists(Path.Combine(content, "maps", $"{map.MapId}.json")):
                        problems.Add($"{id}: map {map.MapId}");
                        break;
                    case GiveItemStep give when !items.Contains(give.ItemId):
                        problems.Add($"{id}: item {give.ItemId}");
                        break;
                    case SpawnActorStep actor when !File.Exists(Path.Combine(content, "sprites", $"{actor.SpriteId}.character.json")):
                        problems.Add($"{id}: actor sprite {actor.SpriteId}");
                        break;
                    case DialogueStep talk when !File.Exists(Path.Combine(content, "dialogue", $"{talk.DialogueId}.json")):
                        problems.Add($"{id}: dialogue {talk.DialogueId}");
                        break;
                    case SayStep say:
                        foreach (var p in new[] { say.Portrait, say.FallbackPortrait })
                        {
                            if (p is not null && !File.Exists(Path.Combine(content, "portraits", $"{p}.portrait.json")))
                                problems.Add($"{id}: portrait {p}");
                        }

                        break;
                }
            }
        }

        foreach (var item in items.Where(i => i is "key_apartment_14" or "spoon" or "ticket_640"))
        {
            if (!File.Exists(Path.Combine(content, "icons", $"icon_{item}.sprite.json")))
                problems.Add($"icon for {item}");
        }

        Assert.Empty(problems);
    }

    private static IEnumerable<CutsceneStep> Flatten(IEnumerable<CutsceneStep> steps)
    {
        foreach (var s in steps)
        {
            if (s is SequenceStep seq)
            {
                foreach (var x in Flatten(seq.Steps))
                    yield return x;
            }
            else if (s is ParallelStep par)
            {
                foreach (var x in Flatten(par.Branches))
                    yield return x;
            }
            else if (s is IfFlagStep cond)
            {
                foreach (var x in Flatten(cond.Steps.Concat(cond.Else)))
                    yield return x;
            }
            else
            {
                yield return s;
            }
        }
    }
}
