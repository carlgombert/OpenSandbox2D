using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>The open-world adapter that lets the arena neural policy drive 5-star militia.</summary>
public sealed class MilitiaNeuralTests
{
    private const int Ts = 16;

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("OpenSandbox2D.sln");
    }

    private static IReadOnlyDictionary<string, Weapon> Weapons() =>
        WeaponCatalog.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "weapons.json"));

    /// <summary>Open map with a border; <paramref name="wallColumn"/> &gt;= 0 adds a full-height wall at that column.</summary>
    private static TileMap MakeMap(int w, int h, int wallColumn = -1, string id = "town_center")
    {
        var tiles = new int[w * h];
        var collision = new bool[w * h];
        Array.Fill(tiles, 11);
        for (var x = 0; x < w; x++)
        {
            collision[x] = true;
            collision[(h - 1) * w + x] = true;
        }
        for (var y = 0; y < h; y++)
        {
            collision[y * w] = true;
            collision[y * w + (w - 1)] = true;
            if (wallColumn >= 0)
                collision[y * w + wallColumn] = true;
        }
        return new TileMap(id, w, h, Ts, tiles, collision, w / 2, h / 2);
    }

    /// <summary>Deterministic small random weights (same shape as the shipped file of that layout).</summary>
    private static ArenaNeuralPolicy RandomPolicy(int seed, int layout)
    {
        var rng = new Random(seed);
        float[] R(int n, float scale)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = ((float)rng.NextDouble() * 2f - 1f) * scale;
            return a;
        }
        int h = layout == 1 ? ArenaNeuralPolicy.HiddenDimV1 : ArenaNeuralPolicy.HiddenDim;
        int moves = layout == 1 ? ArenaNeuralPolicy.MoveActionsV1 : ArenaNeuralPolicy.MoveActions;
        int trunkIn = layout == 1
            ? ArenaNeuralPolicy.ObsDimV1
            : ArenaNeuralObsV2.GlobalDim + ArenaNeuralObsV2.SlotDim + ArenaNeuralPolicy.EntityHidden;
        return new ArenaNeuralPolicy(1, 1, "test",
            R(h * trunkIn, 0.2f), R(h, 0.1f),
            R(3 * h * h, 0.1f), R(3 * h, 0.1f),
            R(3 * h * h, 0.1f), R(3 * h, 0.1f),
            R(moves * h, 0.3f), R(moves, 0.1f),
            R(ArenaNeuralPolicy.AimActions * h, 0.3f), R(ArenaNeuralPolicy.AimActions, 0.1f),
            R(ArenaNeuralPolicy.CombatActions * h, 0.3f), R(ArenaNeuralPolicy.CombatActions, 0.1f),
            layout,
            layout == 2 ? R(ArenaNeuralPolicy.EntityHidden * ArenaNeuralObsV2.SlotDim, 0.3f) : null,
            layout == 2 ? R(ArenaNeuralPolicy.EntityHidden, 0.1f) : null);
    }

    /// <summary>Zero weights and one-hot head biases: always picks (move, aim, combat) unless the mask forbids it.</summary>
    private static ArenaNeuralPolicy ConstPolicy(int move, int aim, int combat)
    {
        int h = ArenaNeuralPolicy.HiddenDim;
        int trunkIn = ArenaNeuralObsV2.GlobalDim + ArenaNeuralObsV2.SlotDim + ArenaNeuralPolicy.EntityHidden;
        float[] Z(int n) => new float[n];
        float[] OneHot(int n, int k) { var a = new float[n]; a[k] = 10f; return a; }
        return new ArenaNeuralPolicy(1, 1, "const",
            Z(h * trunkIn), Z(h), Z(3 * h * h), Z(3 * h), Z(3 * h * h), Z(3 * h),
            Z(ArenaNeuralPolicy.MoveActions * h), OneHot(ArenaNeuralPolicy.MoveActions, move),
            Z(ArenaNeuralPolicy.AimActions * h), OneHot(ArenaNeuralPolicy.AimActions, aim),
            Z(ArenaNeuralPolicy.CombatActions * h), OneHot(ArenaNeuralPolicy.CombatActions, combat),
            2, Z(ArenaNeuralPolicy.EntityHidden * ArenaNeuralObsV2.SlotDim), Z(ArenaNeuralPolicy.EntityHidden));
    }

    private static MilitiaSense SenseAt(float cx, float cy, Weapon? weapon)
    {
        return new MilitiaSense
        {
            Cx = cx,
            Cy = cy,
            AimAngle = 0f,
            Health01 = 1f,
            Armor01 = 0.35f,
            SpeedScale = 1f,
            Weapon = weapon,
            MagRatio = 1f,
            FireReady = true,
            SightRange = 260f,
            SinceSpawn = 10f
        };
    }

    private static MilitiaSense WithTarget(MilitiaSense s, float dx, float dy, int weaponClass = 1)
    {
        s.HasPrimary = true;
        s.Primary = new MilitiaEnemyView { PlayerId = 0, X = s.Cx + dx, Y = s.Cy + dy, Health01 = 0.5f, WeaponClass = weaponClass };
        s.PrimaryDist = MathF.Sqrt(dx * dx + dy * dy);
        return s;
    }

    // ------------------------------------------------------------------ observation

    [Fact]
    public void Layout1_Observation_PutsEachFactAtTheArenaIndex()
    {
        var map = MakeMap(40, 30);
        var nav = new NavGrid(map);
        var rifle = Weapons()["militia_rifle"];
        var s = WithTarget(SenseAt(20 * Ts, 15 * Ts, rifle), 100f, 0f, weaponClass: 1);
        s.HasCallout = true;
        s.CalloutX = s.Cx - 64f;
        s.CalloutY = s.Cy;
        s.CalloutFreshness = 0.75f;
        s.HasAlly = true;
        s.AllyX = s.Cx;
        s.AllyY = s.Cy + 52f;
        var obs = new float[ArenaNeuralPolicy.ObsDimV1];

        MilitiaNeuralObs.BuildV1(obs, map, nav, in s);

        Assert.Equal(1f, obs[0]);
        Assert.Equal(0.35f, obs[1], 1e-4f);
        Assert.Equal(1f, obs[5], 1e-4f);                                     // aim cos
        Assert.Equal(1f, obs[ArenaNeuralObs.OwnWeaponClassOffset + ArenaNeuralObs.WeaponClassIndex(rifle)]);
        Assert.Equal(1f, obs[20]);                                       // team deathmatch
        Assert.Equal(0f, obs[19]);                                       // no killstreaks in town
        for (int i = 0; i < 12; i++)
            Assert.InRange(obs[27 + i], 0.01f, 1f);                       // wall rays
        Assert.Equal(1f, obs[44]);
        Assert.Equal(100f / 260f, obs[45], 1e-4f);
        Assert.Equal(100f / 320f, obs[47], 1e-4f);
        Assert.Equal(1f, obs[49], 1e-4f);                                    // straight ahead
        Assert.Equal(0.5f, obs[50], 1e-4f);
        Assert.Equal(1f, obs[ArenaNeuralObs.PrimaryEnemyWeaponOffset + 1]);
        Assert.Equal(1f, obs[61]);                                       // call-out in the radar-ping slot
        Assert.Equal(-64f / 320f, obs[62], 1e-4f);
        Assert.Equal(0.75f, obs[64], 1e-4f);
        Assert.Equal(1f, obs[68]);
        Assert.Equal(52f / 260f, obs[70], 1e-4f);
    }

    [Fact]
    public void Observation_IsEgoCentricAndClamped_SoTownSizeDoesNotMatter()
    {
        // The same situation in a small and a huge map gives the same vector; a far target is clamped like the arena.
        var rifle = Weapons()["militia_rifle"];
        var small = MakeMap(30, 20);
        var huge = MakeMap(300, 200);
        var a = new float[ArenaNeuralPolicy.ObsDimV1];
        var b = new float[ArenaNeuralPolicy.ObsDimV1];
        var sa = WithTarget(SenseAt(15 * Ts, 10 * Ts, rifle), 60f, -30f);
        var sb = WithTarget(SenseAt(150 * Ts, 100 * Ts, rifle), 60f, -30f);
        MilitiaNeuralObs.BuildV1(a, small, new NavGrid(small), in sa);
        MilitiaNeuralObs.BuildV1(b, huge, new NavGrid(huge), in sb);
        Assert.Equal(a, b);

        var far = WithTarget(SenseAt(150 * Ts, 100 * Ts, rifle), 5000f, 0f);
        MilitiaNeuralObs.BuildV1(b, huge, new NavGrid(huge), in far);
        Assert.Equal(1.5f, b[45]);
        Assert.Equal(1.5f, b[47]);
    }

    [Fact]
    public void WallRays_SeeTheTownWalls()
    {
        var map = MakeMap(40, 30, wallColumn: 23);
        var nav = new NavGrid(map);
        var s = SenseAt(20 * Ts + 8, 15 * Ts + 8, null);
        var obs = new float[ArenaNeuralPolicy.ObsDimV1];
        MilitiaNeuralObs.BuildV1(obs, map, nav, in s);
        Assert.True(obs[27] < 0.5f, $"east ray should hit the wall 3 tiles away, got {obs[27]}");
        Assert.Equal(1f, obs[27 + 6]);                                   // west is open for 128 px
    }

    [Fact]
    public void Layout2_Observation_FillsSlotsFromTheTracker_AndCopiesTheMask()
    {
        var map = MakeMap(40, 30);
        var nav = new NavGrid(map);
        var rifle = Weapons()["militia_rifle"];
        var s = WithTarget(SenseAt(20 * Ts, 15 * Ts, rifle), 80f, 40f);
        var tracker = new ArenaEnemyTracker();
        tracker.BeginTick(0.1f);
        var seen = tracker.Get(MilitiaNeuralObs.EnemyKey(0));
        ArenaEnemyTracker.See(seen, s.Primary.X, s.Primary.Y);
        seen.Health = 0.5f;
        var heard = tracker.Get(MilitiaNeuralObs.EnemyKey(1));
        ArenaEnemyTracker.Hear(heard, s.Cx - 200f, s.Cy, 1.5f);

        var legal = new float[ArenaNeuralObsV2.LegalCount];
        MilitiaNeuralObs.FillLegal(legal, in s, hasThreat: true);
        var obs = new float[ArenaNeuralObsV2.Dim];
        MilitiaNeuralObs.BuildV2(obs, map, nav, in s, tracker, legal);

        Assert.Equal(1f, obs[33]);                                       // team deathmatch
        Assert.Equal(MilitiaNeuralObs.NeutralTimeLeft, obs[41]);
        int g = ArenaNeuralObsV2.GlobalDim, e = ArenaNeuralObsV2.SlotDim;
        Assert.Equal(1f, obs[g + 0]);                                    // slot 0: the target in sight
        Assert.Equal(1f, obs[g + 1]);
        Assert.Equal(80f / 320f, obs[g + 2], 1e-4f);
        Assert.Equal(1f, obs[g + 20]);                                   // current target
        Assert.Equal(1f, obs[g + e + 0]);                                // slot 1: the heard one
        Assert.Equal(0f, obs[g + e + 1]);
        Assert.Equal(1f, obs[g + e + 28]);                               // heard, not seen
        Assert.Equal(0f, obs[g + 2 * e]);                                // slot 2 empty
        for (int i = 0; i < ArenaNeuralObsV2.LegalCount; i++)
            Assert.Equal(legal[i], obs[ArenaNeuralObsV2.MaskMoveOffset + i]);
    }

    [Fact]
    public void LegalMask_FollowsTheArenaRules()
    {
        var rifle = Weapons()["militia_rifle"];
        var legal = new float[ArenaNeuralObsV2.LegalCount];
        int c = ArenaNeuralPolicy.MoveActions + ArenaNeuralPolicy.AimActions;

        var noTarget = SenseAt(100, 100, rifle);
        MilitiaNeuralObs.FillLegal(legal, in noTarget, hasThreat: false);
        Assert.Equal(0f, legal[ArenaNeuralPolicy.MoveNavCover]);
        Assert.Equal(0f, legal[ArenaNeuralPolicy.MoveRetreat]);
        Assert.Equal(0f, legal[c + ArenaNeuralPolicy.CombatFire]);
        Assert.Equal(0f, legal[c + ArenaNeuralPolicy.CombatSwap]);
        Assert.Equal(0f, legal[c + ArenaNeuralPolicy.CombatKillstreak]);
        Assert.Equal(1f, legal[c + ArenaNeuralPolicy.CombatHoldFire]);
        Assert.Equal(1f, legal[ArenaNeuralPolicy.MoveNavPursuit]);

        var inRange = WithTarget(SenseAt(100, 100, rifle), 120f, 0f);
        MilitiaNeuralObs.FillLegal(legal, in inRange, hasThreat: true);
        Assert.Equal(1f, legal[c + ArenaNeuralPolicy.CombatFire]);
        Assert.Equal(1f, legal[ArenaNeuralPolicy.MoveFlankLeft]);

        var outOfRange = WithTarget(SenseAt(100, 100, rifle), 300f, 0f);   // beyond sight 260
        MilitiaNeuralObs.FillLegal(legal, in outOfRange, hasThreat: true);
        Assert.Equal(0f, legal[c + ArenaNeuralPolicy.CombatFire]);
    }

    // ------------------------------------------------------------------ actions

    [Fact]
    public void Decode_MapsEveryArenaActionOntoAMilitiaIntent()
    {
        for (int m = 0; m < 8; m++)
        {
            var i = MilitiaNeuralActions.Decode(new ArenaNeuralAction(m, 3, 0), 2, true, false);
            Assert.Equal(MilitiaMove.Step, i.Move);
            var (vx, vy) = ArenaNeuralObs.MoveActionVector(m);
            Assert.Equal(vx, i.DirX, 1e-5f);
            Assert.Equal(vy, i.DirY, 1e-5f);
        }
        Assert.Equal(MilitiaMove.Stop, Decode(ArenaNeuralPolicy.MoveStop, 2, true).Move);
        Assert.Equal(MilitiaMove.Pursue, Decode(ArenaNeuralPolicy.MoveNavPursuit, 1, false).Move);
        Assert.Equal(MilitiaMove.Cover, Decode(ArenaNeuralPolicy.MoveNavCover, 1, true).Move);
        Assert.Equal(MilitiaMove.Stop, Decode(ArenaNeuralPolicy.MoveNavCover, 1, false).Move);
        Assert.Equal(MilitiaMove.Stop, MilitiaNeuralActions.Decode(new ArenaNeuralAction(ArenaNeuralPolicy.MoveNavCover, 3, 0), 2, true, isMelee: true).Move);
        Assert.Equal(MilitiaMove.FlankLeft, Decode(ArenaNeuralPolicy.MoveFlankLeft, 2, true).Move);
        Assert.Equal(MilitiaMove.FlankRight, Decode(ArenaNeuralPolicy.MoveFlankRight, 2, true).Move);
        Assert.Equal(MilitiaMove.Retreat, Decode(ArenaNeuralPolicy.MoveRetreat, 2, true).Move);
        Assert.Equal(MilitiaMove.Stop, Decode(ArenaNeuralPolicy.MoveRetreat, 2, false).Move);
        Assert.Equal(MilitiaMove.Stop, Decode(ArenaNeuralPolicy.MoveFlankLeft, 1, true).Move);

        Assert.True(MilitiaNeuralActions.Decode(new ArenaNeuralAction(8, 0, ArenaNeuralPolicy.CombatFire), 2, true, false).Fire);
        Assert.True(MilitiaNeuralActions.Decode(new ArenaNeuralAction(8, 0, ArenaNeuralPolicy.CombatReload), 2, true, false).Reload);
        foreach (var combat in new[] { ArenaNeuralPolicy.CombatSwap, ArenaNeuralPolicy.CombatKillstreak, ArenaNeuralPolicy.CombatHoldFire })
        {
            var i = MilitiaNeuralActions.Decode(new ArenaNeuralAction(8, 0, combat), 2, true, false);
            Assert.False(i.Fire);
            Assert.False(i.Reload);
        }

        static MilitiaIntent Decode(int move, int layout, bool threat) =>
            MilitiaNeuralActions.Decode(new ArenaNeuralAction(move, ArenaNeuralPolicy.AimHold, 0), layout, threat, isMelee: false);
    }

    [Fact]
    public void Aim_LocksOntoTheTargetAtTheArenaTurnRate()
    {
        var s = WithTarget(SenseAt(0, 0, null), 0f, 100f);                 // target due south, aiming east
        float a = MilitiaNeuralActions.NextAim(ArenaNeuralPolicy.AimLockTarget, in s, 0f, 0f, 0.05f);
        Assert.True(a > 0f && a < MathF.PI * 0.5f, $"turns toward the target, not past it: {a}");
        Assert.True(a <= MilitiaNeuralActions.TurnSpeed * 2.2f * 0.05f + 1e-4f);
        Assert.Equal(0f, MilitiaNeuralActions.NextAim(ArenaNeuralPolicy.AimHold, in s, 0f, 0f, 0.05f));
    }

    [Fact]
    public void FairRules_SpeedSightAndCadence()
    {
        Assert.True(MilitiaNeuralActions.WalkSpeed <= Player.Speed);
        Assert.True(MilitiaNeuralActions.InSenseArc(60f, 0f, MathF.PI, 260f, false));      // close: any direction
        Assert.False(MilitiaNeuralActions.InSenseArc(200f, 0f, MathF.PI, 260f, false));    // far behind
        Assert.True(MilitiaNeuralActions.InSenseArc(200f, 0f, MathF.PI, 260f, true));      // the one who hit me
        Assert.True(MilitiaNeuralActions.InSenseArc(200f, 0f, 0f, 260f, false));
        Assert.False(MilitiaNeuralActions.InSenseArc(300f, 0f, 0f, 260f, false));          // out of range
        Assert.True(MilitiaNeuralActions.NextFireCooldown(0.42f, 0.0) >= 0.10f);
        Assert.Equal(0.42f * 0.88f * 1.2f, MilitiaNeuralActions.NextFireCooldown(0.42f, 1.0), 1e-4f);
        Assert.InRange(MilitiaNeuralActions.FireAngle(0f, 1.0), 0f, Weapon.DegToRad(2.21f));
    }

    // ------------------------------------------------------------------ controller

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Controller_DecidesAtThePolicyRate_WithinTheFrameBudget(int layout)
    {
        var map = MakeMap(40, 30);
        var nav = new NavGrid(map);
        var ctl = new MilitiaNeuralController(RandomPolicy(5, layout), Weapons()) { MaxDecisionsPerFrame = 2 };
        var s = WithTarget(SenseAt(20 * Ts, 15 * Ts, Weapons()["militia_rifle"]), 90f, 0f);
        var mems = Enumerable.Range(0, 6).Select(i => ctl.MemoryFor($"police_spetsnaz_{i}")).ToList();
        int decisions = 0, maxInFrame = 0;
        const float dt = 1f / 60f;
        for (int frame = 0; frame < 60; frame++)
        {
            ctl.BeginFrame();
            int thisFrame = 0;
            for (int i = 0; i < mems.Count; i++)
                if (ctl.Decide($"police_spetsnaz_{i}", mems[i], dt, map, nav, in s, hasThreat: true))
                    thisFrame++;
            decisions += thisFrame;
            maxInFrame = Math.Max(maxInFrame, thisFrame);
        }
        Assert.True(maxInFrame <= 2);
        float perUnitPerSecond = decisions / 6f;
        Assert.InRange(perUnitPerSecond, 0.5f / ctl.Policy.DecisionInterval, 1.05f / ctl.Policy.DecisionInterval);
        Assert.NotEqual(MilitiaNeuralController.StaggerPhase("police_spetsnaz_1"), MilitiaNeuralController.StaggerPhase("police_spetsnaz_2"));
    }

    [Fact]
    public void Layout2_NeverChoosesAMaskedAction()
    {
        var map = MakeMap(40, 30);
        var nav = new NavGrid(map);
        var ctl = new MilitiaNeuralController(RandomPolicy(9, 2), Weapons()) { Temperature = 1f };
        var s = SenseAt(20 * Ts, 15 * Ts, Weapons()["militia_rifle"]);   // nothing known: no fire, cover, flank
        var mem = ctl.MemoryFor("u");
        for (int i = 0; i < 200; i++)
        {
            ctl.BeginFrame();
            ctl.Decide("u", mem, 1f, map, nav, in s, hasThreat: false);
            var a = mem.LastAction;
            Assert.NotEqual(ArenaNeuralPolicy.CombatFire, a.Combat);
            Assert.NotEqual(ArenaNeuralPolicy.CombatSwap, a.Combat);
            Assert.NotEqual(ArenaNeuralPolicy.CombatKillstreak, a.Combat);
            Assert.True(a.Move is not (ArenaNeuralPolicy.MoveNavCover or ArenaNeuralPolicy.MoveFlankLeft
                or ArenaNeuralPolicy.MoveFlankRight or ArenaNeuralPolicy.MoveRetreat), $"move {a.Move}");
        }
    }

    [Fact]
    public void ShippedPolicy_LoadsAndRunsOnAMilitiaObservation()
    {
        var policy = ArenaNeuralPolicy.TryLoadFromFile(Path.Combine(RepoRoot(), "content", "data", "arena_neural_policy.json"));
        Assert.NotNull(policy);
        var map = MakeMap(40, 30);
        var ctl = new MilitiaNeuralController(policy!, Weapons());
        var s = WithTarget(SenseAt(20 * Ts, 15 * Ts, Weapons()["militia_rifle"]), 90f, 0f);
        var mem = ctl.MemoryFor("u");
        mem.DecisionTimer = 0f;
        ctl.BeginFrame();
        Assert.True(ctl.Decide("u", mem, 0.01f, map, new NavGrid(map), in s, hasThreat: true));
        Assert.InRange(mem.LastAction.Move, 0, policy!.MoveCount - 1);
    }

    // ------------------------------------------------------------------ config

    [Fact]
    public void FiveStarSpawns_AreNeuralUnits_WithTheirOwnLook()
    {
        var cfg = PoliceConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "police.json"));
        Assert.All(cfg.TierFor(5)!.SpawnMix, id => Assert.True(cfg.GetArchetype(id).Neural, id));
        Assert.All(cfg.TierFor(4)!.SpawnMix, id => Assert.False(cfg.GetArchetype(id).Neural, id));
        Assert.Equal("militia_spetsnaz", cfg.GetArchetype("spetsnaz").SpriteId);
        Assert.True(PoliceConfig.Default().GetArchetype("spetsnaz").Neural);
    }

    // ------------------------------------------------------------------ in the world

    private static (NpcWorld World, PoliceSystem Police, NpcAgent Cop) NeuralCop(TileMap map, int copTx, int copTy, MilitiaNeuralController? ctl)
    {
        var cfg = PoliceConfig.LoadFromFile(Path.Combine(RepoRoot(), "content", "data", "police.json"));
        var combat = new CombatProfile
        {
            Style = CombatStyle.Aggressive, WeaponId = "militia_rifle", TelegraphSeconds = 0.22f,
            FireInterval = 0.42f, BurstMagSize = 10, ReloadSeconds = 1.6f
        };
        var perception = new PerceptionProfile { SightRange = 230f, SightFovDegrees = 165f };
        var cop = new Npc("police_spetsnaz_test", "", "Spetsnaz Operator", map.Id, copTx, copTy, Ts, "", "graphite",
            PanicKind.Fight, maxHealth: 140, spriteId: "militia_spetsnaz", perceptionConfig: perception, combatConfig: combat)
        { IsPolice = true, IsDynamic = true };
        var world = new NpcWorld([cop], _ => map) { NeuralMilitia = ctl };
        var agent = world.GetAgent(cop.Id)!;
        agent.Brain.NeuralMilitia = true;
        var police = new PoliceSystem(cfg);
        police.SetEnabled(true, world);
        return (world, police, agent);
    }

    [Fact]
    public void NeuralCop_InTown_ShootsAVisibleArmedPlayer()
    {
        var map = MakeMap(40, 24);
        var ctl = new MilitiaNeuralController(
            ConstPolicy(ArenaNeuralPolicy.MoveStop, ArenaNeuralPolicy.AimLockTarget, ArenaNeuralPolicy.CombatFire),
            Weapons()) { Temperature = 0f };
        var (world, police, cop) = NeuralCop(map, 16, 10, ctl);
        float px = 10 * Ts, py = 10 * Ts;
        police.SetWantedStars(0, 5, map.Id, px, py, world);
        var players = new[] { new PlayerObservation(0, map.Id, px, py, GunDrawn: true, WeaponEquipped: true, WeaponId: "pistol") };

        var shots = new List<ShotRequest>();
        for (int i = 0; i < 80; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, world, _ => map, 0.05f);
            world.TickAll(in f, 0.05f);
            shots.AddRange(world.DrainPendingShots().Where(sh => sh.NpcId == cop.Entity.Id));
        }

        Assert.True(ctl.TotalDecisions > 0);
        Assert.NotEmpty(shots);
        Assert.True(shots.Count <= 80 * 0.05f / (0.42f * 0.88f * 0.85f) + 1, $"{shots.Count} shots is faster than the cadence");
        var copCx = cop.Entity.X + Npc.BodyWidth * 0.5f;
        Assert.All(shots, sh => Assert.True(sh.TargetX < copCx, "shots go toward the player in the west"));
        Assert.All(shots, sh => Assert.Equal("militia_rifle", sh.WeaponId));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void NeuralCop_NeverWalksFasterThanThePlayer(int layout)
    {
        var map = MakeMap(60, 30);
        var ctl = new MilitiaNeuralController(RandomPolicy(11 + layout, layout), Weapons()) { Temperature = 1f };
        var (world, police, cop) = NeuralCop(map, 45, 15, ctl);
        float px = 10 * Ts, py = 15 * Ts;
        police.SetWantedStars(0, 5, map.Id, px, py, world);
        var players = new[] { new PlayerObservation(0, map.Id, px, py, GunDrawn: true, WeaponEquipped: true) };
        float maxSpeed = 0f;
        const float dt = 0.05f;
        for (int i = 0; i < 200; i++)
        {
            float bx = cop.Entity.X, by = cop.Entity.Y;
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, world, _ => map, dt);
            world.TickAll(in f, dt);
            world.DrainPendingShots();
            float dx = cop.Entity.X - bx, dy = cop.Entity.Y - by;
            maxSpeed = MathF.Max(maxSpeed, MathF.Sqrt(dx * dx + dy * dy) / dt);
        }
        Assert.True(ctl.TotalDecisions > 0);
        Assert.True(maxSpeed > 1f, "the unit should move at some point");
        Assert.True(maxSpeed <= Player.Speed + 0.5f, $"moved at {maxSpeed} px/s, player walks at {Player.Speed}");
    }

    [Fact]
    public void NeuralCop_NeverShootsThroughAWall()
    {
        var map = MakeMap(40, 24, wallColumn: 20);
        var ctl = new MilitiaNeuralController(
            ConstPolicy(ArenaNeuralPolicy.MoveStop, ArenaNeuralPolicy.AimLockTarget, ArenaNeuralPolicy.CombatFire),
            Weapons()) { Temperature = 0f };
        var (world, police, cop) = NeuralCop(map, 26, 10, ctl);
        float px = 12 * Ts, py = 10 * Ts;
        police.SetWantedStars(0, 5, map.Id, px, py, world);
        var players = new[] { new PlayerObservation(0, map.Id, px, py, GunDrawn: true, WeaponEquipped: true) };
        var obs = new List<float[]>();
        ctl.DecisionTap = (id, o, _) => { if (id == cop.Entity.Id) obs.Add((float[])o.Clone()); };

        int shots = 0;
        for (int i = 0; i < 160; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, world, _ => map, 0.05f);
            world.TickAll(in f, 0.05f);
            shots += world.DrainPendingShots().Count(sh => sh.NpcId == cop.Entity.Id);
        }

        Assert.Equal(0, shots);
        Assert.NotEmpty(obs);
        Assert.All(obs, o => Assert.Equal(0f, o[ArenaNeuralObsV2.Slot0VisibleIndex]));
    }

    [Fact]
    public void WithoutAController_NeuralCopFallsBackToScriptedTactics()
    {
        var map = MakeMap(32, 24);
        var (world, police, cop) = NeuralCop(map, 11, 10, ctl: null);
        float px = 10 * Ts, py = 10 * Ts;
        police.SetWantedStars(0, 5, map.Id, px, py, world);
        var armed = new[] { new PlayerObservation(0, map.Id, px, py, GunDrawn: true, WeaponEquipped: true) };
        int shots = 0;
        for (int i = 0; i < 40; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, armed);
            police.Tick(in f, world, _ => map, 0.05f);
            world.TickAll(in f, 0.05f);
            shots += world.DrainPendingShots().Count(sh => sh.NpcId == cop.Entity.Id);
        }
        Assert.True(shots > 0, "scripted tactics should engage when no policy is loaded");
    }

    // ------------------------------------------------------------------ LAN

    [Fact]
    public void NeuralCop_InCoop_ShootsOnlyTheWantedPlayer_NotTheCloserPartner()
    {
        var map = MakeMap(48, 24);
        var ctl = new MilitiaNeuralController(
            ConstPolicy(ArenaNeuralPolicy.MoveStop, ArenaNeuralPolicy.AimLockTarget, ArenaNeuralPolicy.CombatFire),
            Weapons()) { Temperature = 0f };
        var (world, police, cop) = NeuralCop(map, 24, 10, ctl);
        float innocentX = 20 * Ts, wantedX = 31 * Ts, py = 10 * Ts;
        police.SetWantedStars(1, 5, map.Id, wantedX, py, world);
        var players = new[]
        {
            new PlayerObservation(0, map.Id, innocentX, py),
            new PlayerObservation(1, map.Id, wantedX, py, GunDrawn: true, WeaponEquipped: true, WeaponId: "pistol")
        };

        var shots = new List<ShotRequest>();
        for (int i = 0; i < 80; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, world, _ => map, 0.05f);
            world.TickAll(in f, 0.05f);
            shots.AddRange(world.DrainPendingShots().Where(sh => sh.NpcId == cop.Entity.Id));
        }

        Assert.NotEmpty(shots);
        var copCx = cop.Entity.X + Npc.BodyWidth * 0.5f;
        Assert.All(shots, sh => Assert.True(sh.TargetX > copCx, "every shot goes east, at the wanted player"));
    }

    [Fact]
    public void Guest_ReplaysNeuralMilitia_WithTheirLook_ButRunsNoInference()
    {
        // Host: a neural unit that has been fighting.
        var map = MakeMap(40, 24);
        var hostCtl = new MilitiaNeuralController(
            ConstPolicy(ArenaNeuralPolicy.MoveStop, ArenaNeuralPolicy.AimLockTarget, ArenaNeuralPolicy.CombatFire),
            Weapons()) { Temperature = 0f };
        var (hostWorld, police, cop) = NeuralCop(map, 16, 10, hostCtl);
        police.SetWantedStars(0, 5, map.Id, 10 * Ts, 10 * Ts, hostWorld);
        var players = new[] { new PlayerObservation(0, map.Id, 10 * Ts, 10 * Ts, GunDrawn: true, WeaponEquipped: true) };
        var hostShots = new List<ShotRequest>();
        for (int i = 0; i < 40; i++)
        {
            var f = WorldPerceptionFrame.Create(12f, players);
            police.Tick(in f, hostWorld, _ => map, 0.05f);
            hostWorld.TickAll(in f, 0.05f);
            hostShots.AddRange(hostWorld.DrainPendingShots());
        }
        Assert.NotEmpty(hostShots);

        // Guest: the same controller type is attached (Game1 attaches it everywhere), but the guest never ticks NPCs.
        var guestCtl = new MilitiaNeuralController(RandomPolicy(3, 2), Weapons());
        var guestWorld = new NpcWorld(Array.Empty<Npc>(), _ => map) { NeuralMilitia = guestCtl };
        var roster = new NpcWorldRoster(guestWorld);
        var sync = new NpcSync();
        var snap = Assert.IsType<NpcSnapshotMessage>(NetCodec.Decode(NetCodec.Encode(NpcSync.Capture(hostWorld.All))));
        sync.Apply(snap, roster);
        var shot = hostShots[^1];
        var wire = Assert.IsType<NpcShotMessage>(NetCodec.Decode(NetCodec.Encode(
            new NpcShotMessage(shot.NpcId, shot.TargetX, shot.TargetY, shot.WeaponId ?? ""))));
        NpcSync.AimAtShot(roster, wire.NpcId, wire.TargetX, wire.TargetY);
        sync.Update(guestWorld.All, 0.05f);

        var copy = guestWorld.Find(cop.Entity.Id);
        Assert.NotNull(copy);
        Assert.Equal("militia_spetsnaz", copy!.SpriteId);
        Assert.Equal("militia_rifle", copy.CombatConfig?.WeaponId);
        Assert.True(copy.IsPolice);
        Assert.False(guestWorld.GetAgent(copy.Id)!.Brain.NeuralMilitia);
        Assert.Equal(0, guestCtl.TotalDecisions);
        // The gun points where the host's unit fired, not at whoever watches on the guest.
        Assert.Equal(shot.TargetX, copy.AimTargetX);
        Assert.Equal(shot.TargetY, copy.AimTargetY);
    }
}
