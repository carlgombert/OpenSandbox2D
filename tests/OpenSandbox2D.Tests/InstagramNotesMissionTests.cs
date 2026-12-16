using OpenSandbox2D.Combat.Encounters;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Minigames;
using OpenSandbox2D.Story;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>The Instagram Notes side mission: darts rules, lead walks, story deaths, and the shipped content.</summary>
public class InstagramNotesMissionTests
{
    private static readonly string Content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");

    private sealed class State : IStoryState
    {
        public HashSet<string> FlagSet { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string MapId { get; set; } = "town_center";
        public int Day => 1;
        public float Hour => 21f;
        public bool HasFlag(string flag) => FlagSet.Contains(flag);
        public void SetFlag(string flag) => FlagSet.Add(flag);
        public void ClearFlag(string flag) => FlagSet.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public bool IsNpcDead(string npcId) => false;
    }

    // ---- the board

    [Fact]
    public void Board_ScoresRingsAndSegments()
    {
        Assert.Equal(50, DartBoard.Score(0f, 0f).Points);
        Assert.Equal(25, DartBoard.Score(0.06f, 0f).Points);
        Assert.Equal(20, DartBoard.Score(0f, -0.4f).Points);              // 20 is at the top (y down)
        Assert.Equal(60, DartBoard.Score(0f, -0.6f).Points);              // treble ring
        Assert.Equal(40, DartBoard.Score(0f, -0.98f).Points);             // double ring
        Assert.Equal(6, DartBoard.Score(0.4f, 0f).Points);                // 6 is at three o'clock
        Assert.Equal(3, DartBoard.Score(0f, 0.4f).Points);                // 3 at the bottom
        Assert.Equal("MISS", DartBoard.Score(0f, -1.1f).Label);
        Assert.True(DartBoard.Score(0f, -1.5f).Wall);
        Assert.Equal(0, DartBoard.Score(0f, -1.5f).Points);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(5)]
    [InlineData(17)]
    [InlineData(11)]
    public void Board_PointInLandsInItsSegment(int number)
    {
        var (x, y) = DartBoard.PointIn(number, 0.4f);
        Assert.Equal(number, DartBoard.Score(x, y).Points);
    }

    // ---- the match

    [Fact]
    public void Peter_ThrowsTwoDecentRoundsThenTheWall()
    {
        Assert.Equal(110, DartsMatch.PeterScriptTotal());
        var m = new DartsMatch(7);
        var peterDarts = new List<DartHit>();
        // never hold: the player throws on the first released frame after a hold... so tap every other frame
        var t = 0;
        while (!m.Done && t++ < 20000)
        {
            var hit = m.Update(held: t % 2 == 0, dt: 1f / 60f);
            if (hit is { } h && m.LastWasPeter)
                peterDarts.Add(h);
        }

        Assert.True(m.Done);
        Assert.Equal(9, peterDarts.Count);
        Assert.Equal(new[] { 45, 39, 26 }, m.PeterRounds);
        Assert.Equal(110, m.PeterTotal);
        Assert.True(peterDarts[7].Wall);                                   // round 3, dart 2
        Assert.Equal(m.PlayerRounds.Sum(), m.PlayerTotal);
        Assert.Equal(m.PlayerTotal > m.PeterTotal, m.Won);
    }

    [Fact]
    public void Hold_SteadiesThenShakes()
    {
        var m = new DartsMatch(3, steadySeconds: 1f);
        // let the opening pause pass
        for (var i = 0; i < 60; i++)
            m.Update(false, 1f / 60f);
        for (var i = 0; i < 30; i++)
            m.Update(true, 1f / 60f);
        Assert.False(m.Shaking);
        Assert.True(m.Steadiness > 0.9f);
        for (var i = 0; i < 60; i++)
            m.Update(true, 1f / 60f);
        Assert.True(m.Shaking);
        Assert.Equal(0f, m.Steadiness);
        var hit = m.Update(false, 1f / 60f);
        Assert.NotNull(hit);                                               // release throws
        Assert.Equal(1, m.Thrown);
    }

    [Fact]
    public void Drift_WidensEachRound()
    {
        var m = new DartsMatch(1, drift: 0.4f, driftGrow: 0.1f);
        var r0 = m.Drift;
        var t = 0;
        while (m.Round == 0 && t++ < 20000)
            m.Update(t % 2 == 0, 1f / 60f);
        Assert.Equal(1, m.Round);
        Assert.True(m.Drift > r0);
    }

    [Fact]
    public void Tie_GoesToPeter()
    {
        // a match is won only by beating Peter's total
        var m = new DartsMatch(5);
        Assert.False(m.Won);
    }

    // ---- lead walks

    private static WalkDef Walk(params WalkBark[] walkBarks) => new(
        "w", "town_center", StoryCondition.Always, false,
        new[] { new WalkerDef("a", "npc_a", "A") }, (0, 0), new[] { (5, 0) },
        WaitDistance: 8f, ResumeDistance: 4f, BarkEvery: 10f,
        walkBarks, new[] { new WalkBark("a", "wait up") }, new[] { new WalkBark("a", "here") });

    [Fact]
    public void Pacer_WaitsForAStragglerAndResumes()
    {
        var p = new WalkPacer(Walk(new WalkBark("a", "one")));
        p.Update(2f, false, 0.1f);
        Assert.Equal(WalkPhase.Leading, p.Phase);
        p.Update(9f, false, 0.1f);
        Assert.Equal(WalkPhase.Waiting, p.Phase);
        // the wait line comes out shortly after stopping
        WalkBark? said = null;
        for (var i = 0; i < 20 && said is null; i++)
            said = p.Update(9f, false, 0.1f);
        Assert.Equal("wait up", said?.Text);
        p.Update(6f, false, 0.1f);
        Assert.Equal(WalkPhase.Waiting, p.Phase);                          // still too far
        p.Update(3f, false, 0.1f);
        Assert.Equal(WalkPhase.Leading, p.Phase);
        p.Update(3f, true, 0.1f);
        Assert.Equal(WalkPhase.Arrived, p.Phase);
    }

    [Fact]
    public void Pacer_WalkBarksGoInOrderAndRepliesFollowQuickly()
    {
        var p = new WalkPacer(Walk(new WalkBark("a", "is the clone gonna be natty?"), new WalkBark("b", "...No.", 1.8f),
            new WalkBark("a", "third")));
        var said = new List<(string Text, float At)>();
        var t = 0f;
        for (var i = 0; i < 600; i++)
        {
            t += 0.1f;
            if (p.Update(1f, false, 0.1f) is { } b)
                said.Add((b.Text, t));
        }

        Assert.Equal(new[] { "is the clone gonna be natty?", "...No.", "third" }, said.Take(3).Select(s => s.Text));
        Assert.InRange(said[1].At - said[0].At, 1.7f, 1.95f);
        Assert.True(said[2].At - said[1].At > 9f);
    }

    [Fact]
    public void Walks_ShippedFileParsesAndGatesOnFlags()
    {
        var walks = StoryWalks.LoadFromFile(Path.Combine(Content, "story", "walks.json"),
            id => ("npc_" + id, id));
        var como = walks.All.Single(w => w.Id == "como_walk");
        Assert.Equal(3, como.Walkers.Count);
        Assert.Contains(como.WalkBarks, b => b.Text.Contains("Hinge Premium"));
        Assert.Contains(como.WaitBarks, b => b.Text == "Bro come on.");

        var s = new State();
        Assert.Null(walks.ActiveFor("town_center", s, story: true));
        s.SetFlag("como_pregame_done");
        Assert.Equal("como_walk", walks.ActiveFor("town_center", s, story: true)?.Id);
        Assert.Equal("como_walk", walks.ActiveFor("town_center", s, story: false)?.Id);  // freePlay
        s.SetFlag("como_arrived");
        Assert.Null(walks.ActiveFor("town_center", s, story: true));

        var clinic = walks.All.Single(w => w.Id == "clinic_walk");
        Assert.Contains(clinic.WalkBarks, b => b.Text == "...No." && b.After is > 0f);
    }

    // ---- story deaths and props

    [Fact]
    public void Morrie_StaysDeadUntilCloned_InBothModes()
    {
        var deaths = StoryDeaths.LoadFromFile(Path.Combine(Content, "story", "deaths.json"));
        var s = new State();
        Assert.False(deaths.KeepsDead("roommate_morrie", s, story: true));
        s.SetFlag("como_morrie_shot");
        Assert.True(deaths.KeepsDead("roommate_morrie", s, story: true));
        Assert.True(deaths.KeepsDead("roommate_morrie", s, story: false));
        s.SetFlag("morrie_cloned");
        Assert.False(deaths.KeepsDead("roommate_morrie", s, story: true));
    }

    [Fact]
    public void Picket_PropsShowInFreePlayOnlyWhileTheMissionNeedsThem()
    {
        var props = StoryProps.LoadFromFile(Path.Combine(Content, "story", "props.json"));
        var s = new State();
        var before = props.Signature("town_center", s, story: false);
        s.SetFlag("morrie_dna_taken");
        Assert.NotEqual(before, props.Signature("town_center", s, story: false));
        s.SetFlag("instagram_notes_done");
        Assert.Equal(before, props.Signature("town_center", s, story: false));
    }

    // ---- the fights

    [Fact]
    public void ComoFight_LateGroupBarksThroughPeter_AndCarlOpensOnTheBangs()
    {
        var enc = EncounterCatalog.LoadFromFile(Path.Combine(Content, "data", "encounters.json")).Find("como_tap")!;
        var late = enc.Groups.Single(g => g.Id == "vivian_late");
        Assert.Equal("There's MORE of them??", late.BarkEn);
        Assert.Equal("peter_ally", late.BarkBy);
        Assert.Equal(4, late.Members.Count);
        Assert.InRange(late.Delay, 5f, 7f);
        Assert.Equal(4, enc.Groups.Single(g => g.Id == "vivian_table").Members.Count);   // Vivian + three friends
        var carl = enc.Allies.Single(a => a.Id == "carl_ally");
        Assert.Equal("They all have the same bangs.", carl.Barks[0]);
        Assert.Equal(8, EncounterCatalog.LoadFromFile(Path.Combine(Content, "data", "encounters.json"))
            .Find("clinic_picket")!.Groups.Sum(g => g.Members.Count));
    }

    [Fact]
    public void ComoFight_CalmTableIsInPlaceTheFrameTheFightStarts()
    {
        // the darts cutscene, the minigame and Vivian's scene run back to back: her table must not wait for frames
        const int w = 42, h = 22;
        var collision = new bool[w * h];
        var map = new TileMap("interior_como_tap", w, h, 16, new int[w * h], collision, 14, 19, Array.Empty<Door>());
        var npcs = new NpcWorld(Array.Empty<Npc>(), id => id == map.Id ? map : null);
        var def = EncounterCatalog.LoadFromFile(Path.Combine(Content, "data", "encounters.json")).Find("como_tap")!;
        var s = new State { MapId = map.Id };
        s.SetFlag("como_arrived");
        var run = new EncounterRun(def, seed: 1);
        run.Start(map, npcs, 14 * 16f, 19 * 16f);
        run.PlaceCalmGroups(map, npcs, 14 * 16f, 19 * 16f, c => c.Evaluate(s));
        Assert.Equal(4, run.LivingEnemies);
        Assert.Contains(npcs.OnMap(map.Id), n => n.Id == "vivian");
        Assert.All(npcs.OnMap(map.Id).Where(n => n.Id.StartsWith("vivian")), n => Assert.True(n.WeaponHolstered));
    }

    // ---- cutscenes

    private static IEnumerable<CutsceneStep> Flatten(IEnumerable<CutsceneStep> steps)
    {
        foreach (var s in steps)
        {
            yield return s;
            var children = s switch
            {
                SequenceStep q => q.Steps,
                ParallelStep p => p.Branches,
                IfFlagStep f => f.Steps.Concat(f.Else).ToList(),
                _ => (IReadOnlyList<CutsceneStep>)Array.Empty<CutsceneStep>()
            };
            foreach (var c in Flatten(children))
                yield return c;
        }
    }

    [Theory]
    [InlineData("como_pregame")]
    [InlineData("como_darts")]
    [InlineData("como_vivian")]
    [InlineData("como_aftermath")]
    [InlineData("clinic_picket")]
    [InlineData("clinic_back_room")]
    [InlineData("morrie_reborn")]
    public void Cutscenes_LoadAndEveryPeterOrCarlLineHasAFallback(string id)
    {
        var script = CutsceneLoader.LoadFromFile(Path.Combine(Content, "cutscenes", id + ".json"));
        var says = Flatten(script.Steps).OfType<SayStep>().ToList();
        Assert.NotEmpty(says);
        foreach (var say in says.Where(s => s.SpeakerId is "receptionist_peter" or "friend_carl"))
            Assert.False(string.IsNullOrEmpty(say.FallbackSpeakerId), $"{id}: '{say.TextEn}' has no fallback");
        Assert.DoesNotContain(says, s => s.TextEn.Contains("Vika", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Vivian_ShootsBeforeTheFlag_AndGatingStepsAreTopLevel()
    {
        var vivian = CutsceneLoader.LoadFromFile(Path.Combine(Content, "cutscenes", "como_vivian.json")).Steps;
        var shot = vivian.ToList().FindIndex(s => s is ShootStep { FromNpc: "vivian", TargetNpc: "roommate_morrie" });
        var flag = vivian.ToList().FindIndex(s => s is SetFlagStep { Flag: "como_morrie_shot" });
        Assert.InRange(shot, 0, flag - 1);

        var after = CutsceneLoader.LoadFromFile(Path.Combine(Content, "cutscenes", "como_aftermath.json")).Steps;
        Assert.Contains(after, s => s is GiveItemStep { ItemId: "dna_vial_empty" });
        Assert.Contains(after, s => s is SetFlagStep { Flag: "como_fight_done" });

        var reborn = CutsceneLoader.LoadFromFile(Path.Combine(Content, "cutscenes", "morrie_reborn.json")).Steps;
        Assert.Contains(reborn, s => s is SetFlagStep { Flag: "morrie_cloned" });
        Assert.Contains(reborn, s => s is SetFlagStep { Flag: "instagram_notes_done" });
    }

    [Fact]
    public void ClinicBackRoomCutscene_LeavesPlayerInsideWalkableRoom()
    {
        var steps = CutsceneLoader.LoadFromFile(Path.Combine(Content, "cutscenes", "clinic_back_room.json")).Steps;
        var mapLoadIndex = steps
            .Select((step, index) => (step, index))
            .Last(entry => entry.step is LoadMapStep { MapId: "interior_clinic_back" })
            .index;
        var move = steps.Skip(mapLoadIndex + 1).OfType<MovePlayerStep>().First();
        var map = MapLoader.LoadFromFile(Path.Combine(Content, "maps", "interior_clinic_back.json"));
        var x = move.ToTileX * map.TileSize + (map.TileSize - Player.BodyWidth) / 2f;
        var y = move.ToTileY * map.TileSize + (map.TileSize - Player.BodyHeight) / 2f;

        Assert.False(Collision.OverlapsSolid(map, x, y, Player.BodyWidth, Player.BodyHeight),
            "The cutscene must not leave the player overlapping the room's blocked boundary.");
    }
}
