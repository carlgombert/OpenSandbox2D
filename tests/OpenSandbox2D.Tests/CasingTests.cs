using OpenSandbox2D.Story;
using OpenSandbox2D.World.Stacks;

namespace OpenSandbox2D.Tests;

/// <summary>
/// Casing a place: sight cones, notes taken by keeping still, suspicion, and the Walter additions (a noise turns a
/// sentry's head, a yelp is instant suspicion, a dead sentry sees nothing, free-play jobs, the job's own HUD words).
/// </summary>
public sealed class CasingTests
{
    private sealed class State : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string MapId { get; set; } = "";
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
        public int GetStat(string statId) => 0;
        public void AddStat(string statId, int delta) { }
    }

    // a sentry at (0, 0) staring due east, 6 tiles, a 60-degree cone
    private static readonly CasingSentry East = new(null, 0, 0, 0, 0, 3, 6, 60);

    private static CasingDef Job(params CasingSentry[] sentries) =>
        new("job", "map", "JOB", StoryCondition.Always, sentries,
            new[] { new CasingNote("n", 0, 10, 1.2f, 2f, "Look", "seen_n", "Done.") },
            LingerPerSecond: 0.2f, StarePerSecond: 1f, DecayPerSecond: 0.5f,
            Array.Empty<StoryEffect>(), Array.Empty<StoryEffect>());

    private static (float X, float Y)? Here(CasingSentry s) => (s.X, s.Y);

    [Fact]
    public void Sentry_SeesAlongItsAngle_WithinRangeAndCone()
    {
        Assert.True(East.SeesAlong(0f, 0, 0, 4, 0));
        Assert.True(East.SeesAlong(0f, 0, 0, 4, 2));            // 26.6 degrees off: inside a 60-degree cone
        Assert.False(East.SeesAlong(0f, 0, 0, 4, 3));           // 36.9 degrees off: outside
        Assert.False(East.SeesAlong(0f, 0, 0, 7, 0));           // out of range
        Assert.False(East.SeesAlong(MathF.PI, 0, 0, 4, 0));     // looking the other way
        Assert.True(East.Sees(0, 0, 4, 0, 0f));
    }

    [Fact]
    public void Sentry_Sweep_HoldsAtEachEnd()
    {
        var s = new CasingSentry(null, 0, 0, 0, 90, 4, 6, 40);
        Assert.Equal(0f, s.AngleAt(0f), 0.001f);
        Assert.Equal(MathF.PI / 2f, s.AngleAt(4f), 0.001f);          // the far end at one period
        Assert.Equal(MathF.PI / 2f, s.AngleAt(4.5f), 0.001f);        // ...and held there a while
        Assert.Equal(0f, s.AngleAt(8f), 0.001f);
    }

    [Fact]
    public void Glance_TurnsANearbySentryTowardTheNoise_ThenWearsOff()
    {
        var run = new CasingRun(Job(East));
        Assert.False(run.Glancing(East));
        run.Glance(0, 4, seconds: 1f, radius: 5f, Here);        // a noise to the south
        Assert.True(run.Glancing(East));
        Assert.Equal(MathF.PI / 2f, run.AngleOf(East, 0, 0), 0.001f);

        // it now sees south, where it never looked before, and not east
        run.Update(0.1f, 0, 3, moved: false, Here, _ => false);
        Assert.True(run.Seen);
        run.Update(0.1f, 4, 0, moved: false, Here, _ => false);
        Assert.False(run.Seen);

        run.Update(1f, 4, 0, moved: false, Here, _ => false);
        Assert.False(run.Glancing(East));
        Assert.Equal(0f, run.AngleOf(East, 0, 0), 0.001f);
    }

    [Fact]
    public void Glance_OutOfEarshot_OrAbsentSentry_DoesNothing()
    {
        var run = new CasingRun(Job(East));
        run.Glance(0, 20, 2f, radius: 5f, Here);
        Assert.False(run.Glancing(East));
        run.Glance(0, 4, 2f, radius: 5f, _ => null);
        Assert.False(run.Glancing(East));
    }

    [Fact]
    public void Bump_FillsTheMeter_AndCatchesYouAtTheTop()
    {
        var run = new CasingRun(Job(East));
        Assert.False(run.Bump(0.45f));
        Assert.Equal(0.45f, run.Suspicion01, 0.001f);
        Assert.False(run.Bump(0.45f));
        Assert.True(run.Bump(0.45f));                            // the third yelp gives you away
        Assert.Equal(0f, run.Suspicion01);
        Assert.Null(run.Noting);
    }

    [Fact]
    public void DeadSentry_SeesNothing()
    {
        var run = new CasingRun(Job(East));
        run.Update(0.1f, 3, 0, moved: false, _ => null, _ => false);
        Assert.False(run.Seen);
        Assert.Equal(0f, run.Suspicion01);
        run.Update(0.1f, 3, 0, moved: false, Here, _ => false);
        Assert.True(run.Seen);
    }

    [Fact]
    public void Note_KeepStillToTakeIt_MoveAndItBreaks_StaringFillsTheMeterFast()
    {
        var taken = new HashSet<string>();
        var run = new CasingRun(Job(East));
        Assert.False(run.TryStartNote(5, 5, n => taken.Contains(n.Id)));     // nowhere near
        Assert.True(run.TryStartNote(0, 10.5f, n => taken.Contains(n.Id)));
        Assert.Equal(CasingEvent.NoteBroken, run.Update(0.1f, 3, 10, moved: true, Here, n => taken.Contains(n.Id)));

        Assert.True(run.TryStartNote(0, 10, n => taken.Contains(n.Id)));
        Assert.Equal(CasingEvent.None, run.Update(1f, 0, 10, moved: false, Here, n => taken.Contains(n.Id)));
        Assert.Equal(CasingEvent.Done, run.Update(1.1f, 0, 10, moved: false, Here, n => taken.Contains(n.Id)));
        Assert.True(run.Finished);

        // in front of the sentry, taking notes: caught in about a second
        var watched = new CasingRun(new CasingDef("w", "map", "W", StoryCondition.Always, new[] { East },
            new[] { new CasingNote("n", 3, 0, 1.2f, 5f, "Look", "f", "") }, 0.2f, 1f, 0.5f,
            Array.Empty<StoryEffect>(), Array.Empty<StoryEffect>()));
        Assert.True(watched.TryStartNote(3, 0, _ => false));
        var ev = CasingEvent.None;
        for (var i = 0; i < 12 && ev != CasingEvent.Caught; i++)
            ev = watched.Update(0.1f, 3, 0, moved: false, Here, _ => false);
        Assert.Equal(CasingEvent.Caught, ev);
    }

    [Fact]
    public void LineOfSight_BlocksTheCone()
    {
        var run = new CasingRun(Job(East));
        run.Update(0.1f, 3, 0, moved: false, Here, _ => false, lineOfSight: (_, _, _, _) => false);
        Assert.False(run.Seen);
    }

    [Fact]
    public void Catalog_ParsesTextsAndFreePlay_AndFiltersOutsideStory()
    {
        const string json = """
            { "casing": [
              { "id": "story_only", "map": "lib", "title": "A" },
              { "id": "both", "map": "lib", "title": "B", "freePlay": true,
                "when": { "flag": "go" },
                "text": { "counter": "Overheard", "progress": "Listening" },
                "sentries": [ { "npc": "axo_sadie", "x": 19, "y": 4, "sweep": [65, 125] } ],
                "notes": [ { "id": "v", "x": 16.5, "y": 10.2, "flag": "axo_vent_1" } ] } ] }
            """;
        var cat = CasingCatalog.Parse(json, "test");
        var a = cat.All[0];
        var b = cat.All[1];
        Assert.False(a.FreePlay);
        Assert.Same(CasingTexts.Default, a.Text);
        Assert.True(b.FreePlay);
        Assert.Equal("Overheard", b.Text.Counter);
        Assert.Equal("Listening", b.Text.Progress);
        Assert.Equal(CasingTexts.Default.Intro, b.Text.Intro);           // unset words fall back to the defaults
        Assert.Equal(CasingTexts.Default.Broken, b.Text.Broken);
        Assert.Equal(("axo_sadie", 65f, 125f), (b.Sentries[0].Npc, b.Sentries[0].FromDeg, b.Sentries[0].ToDeg));
        Assert.Equal("axo_vent_1", b.Notes[0].Flag);

        var s = new State();
        Assert.Same(a, cat.ActiveFor("LIB", s));                          // story: the first job that runs
        Assert.Null(cat.ActiveFor("lib", s, storyMode: false));          // free play: only marked jobs, and B waits
        s.SetFlag("go");
        Assert.Same(b, cat.ActiveFor("lib", s, storyMode: false));
        Assert.Null(cat.ActiveFor("elsewhere", s));
    }

    [Fact]
    public void WalterVents_EachHasAWindowLongEnoughToListenThrough()
    {
        // playtest: at six seconds a listen with ~5 s gaps between the girls' sweeps was impossible. Every vent needs
        // a stretch with no cone on it at least a second longer than the listen, so a well-timed listen always works.
        var content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");
        var job = CasingCatalog.LoadFromFile(Path.Combine(content, "data", "casing.json")).All
            .Single(c => c.Id == "walter_listening");
        const float dt = 0.05f;
        foreach (var note in job.Notes)
        {
            float px = note.X, py = note.Y + 0.5f, run = 0f, longest = 0f;  // standing in the aisle tip below the vent
            for (var t = 0f; t < 120f; t += dt)
            {
                var seen = job.Sentries.Any(s => s.Sees(s.X, s.Y, px, py, t));
                run = seen ? 0f : run + dt;
                longest = MathF.Max(longest, run);
            }

            Assert.True(longest >= note.Seconds + 1f, $"{note.Id}: longest unseen {longest:0.0}s, listen takes {note.Seconds}s");
        }
    }

    [Fact]
    public void ItemFour_EachVentHasItsOwnObjective_NamedByTheShelvesEitherSide()
    {
        // playtest: one marker on the middle vent stayed put after it was heard, and the shut shelves hid the other
        // two. Each vent gets an objective of its own, on the vent, named by the carriage labels either side of its
        // aisle (carriage i reads i*100), done by that vent's flag.
        var content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");
        var job = CasingCatalog.LoadFromFile(Path.Combine(content, "data", "casing.json")).All
            .Single(c => c.Id == "walter_listening");
        var bank = new ShelfBank(StacksCatalog.LoadFromFile(Path.Combine(content, "data", "stacks.json"))
            .ForMap("interior_walter_3")!);
        var mission = StoryLoader.LoadFromDirectory(Path.Combine(content, "story")).Missions.Single(m => m.Id == "item_four");
        foreach (var note in job.Notes)
        {
            var slot = bank.SlotAt(note.X + 0.5f);
            var obj = mission.Objectives.Single(o => o.Target is { X: { } x } && (int)x == (int)note.X);
            Assert.Equal(job.Map, obj.Target!.Map);
            Assert.Contains($"{(slot - 1) * 100} and {slot * 100}", obj.TextEn);
            var s = new State();
            Assert.False(obj.Done.Evaluate(s));
            s.SetFlag(note.Flag);
            Assert.True(obj.Done.Evaluate(s));
        }
    }
}
