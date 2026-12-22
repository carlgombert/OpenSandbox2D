using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Melee;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public sealed class MeleeTests
{
    private static readonly MeleeConfig DefaultConfig = new();

    private sealed class TestWorld : IMeleeWorld
    {
        public bool WallBetween { get; set; }
        public float? MaxX { get; set; }

        public float Move(MeleeActor actor, float dx, float dy)
        {
            var nx = actor.X + dx;
            if (MaxX is { } max && nx > max)
                nx = max;
            var mx = nx - actor.X;
            var my = dy;
            actor.X = nx;
            actor.Y += dy;
            return MathF.Sqrt(mx * mx + my * my);
        }

        public bool Blocked(float x0, float y0, float x1, float y1) => WallBetween;
        public bool CanHit(MeleeActor attacker, MeleeActor target) => true;
    }

    private static string RepoContentPath(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "content")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "content", relative);
    }

    [Fact]
    public void Config_LoadsFromMeleeJson_AllMovesPresent()
    {
        var path = RepoContentPath(Path.Combine("data", "melee.json"));
        Assert.True(File.Exists(path), $"Expected {path}");

        var cfg = MeleeConfig.LoadFromFile(path);
        Assert.False(cfg.Lethal);
        Assert.True(cfg.Daze.Max > 0f);
        foreach (MeleeMove move in Enum.GetValues<MeleeMove>())
        {
            if (move == MeleeMove.None)
                continue;
            Assert.True(cfg.Moves.ContainsKey(MeleeMoves.Key(move)), $"Missing move key '{MeleeMoves.Key(move)}' in melee.json");
            var data = cfg.Move(move);
            Assert.True(data.Active > 0f, $"Move {move} should have positive active time");
        }
    }

    [Fact]
    public void Consciousness_BuildsDaze_KnocksOut_AndWakesGroggy()
    {
        var rules = new DazeRules { Max = 100f, RecoverDelay = 1.5f, RecoverRate = 20f, KnockoutSeconds = 8f, WakeDaze = 40f, GroggySeconds = 5f, GroggyDazeScale = 1.25f, GroggySpeed = 0.7f };
        var mind = new Consciousness();

        Assert.False(mind.AddDaze(60f, rules));
        Assert.False(mind.IsUnconscious);
        Assert.Equal(0.6f, mind.DazeFraction(rules), 0.01f);

        // Before recover delay, daze stays put
        mind.Tick(1.0f, rules);
        Assert.Equal(60f, mind.Daze, 0.01f);

        // After recover delay, daze fades
        mind.Tick(1.5f, rules);
        Assert.True(mind.Daze < 60f);

        // Overflowing daze knocks out and increments counter
        Assert.True(mind.AddDaze(80f, rules));
        Assert.True(mind.IsUnconscious);
        Assert.Equal(1, mind.Knockouts);
        Assert.True(mind.KnockoutTimer >= 8f);

        // Additional hit while unconscious extends timer slightly without double-KO
        var before = mind.KnockoutTimer;
        Assert.False(mind.AddDaze(20f, rules));
        Assert.True(mind.KnockoutTimer > before);

        // Tick past knockout -> wakes up groggy with wake daze and reduced speed
        var change = ConsciousnessChange.None;
        for (var i = 0; i < 200 && change == ConsciousnessChange.None; i++)
            change = mind.Tick(0.1f, rules);

        Assert.Equal(ConsciousnessChange.WokeUp, change);
        Assert.False(mind.IsUnconscious);
        Assert.True(mind.IsGroggy);
        Assert.Equal(rules.WakeDaze, mind.Daze, 0.01f);
        Assert.Equal(rules.GroggySpeed, mind.SpeedScale(rules), 0.01f);

        // Groggy amplifies incoming daze
        mind.AddDaze(20f, rules);
        Assert.Equal(40f + 25f, mind.Daze, 0.01f);
    }

    [Fact]
    public void MoveSelector_CoversContextualMoveset()
    {
        var cfg = DefaultConfig;

        // 3-hit punch combo
        Assert.Equal(MeleeMove.Jab, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { HasTarget = true, Distance = 14f, ComboStep = 0 }, cfg));
        Assert.Equal(MeleeMove.Cross, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { HasTarget = true, Distance = 14f, ComboStep = 1 }, cfg));
        Assert.Equal(MeleeMove.Hook, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { HasTarget = true, Distance = 14f, ComboStep = 2 }, cfg));

        // Moving toward -> Kick; moving away -> Shove; over downed target -> GroundPound
        Assert.Equal(MeleeMove.Kick, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { HasTarget = true, Distance = 20f, MovingToward = true, ComboStep = 0 }, cfg));
        Assert.Equal(MeleeMove.Shove, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { HasTarget = true, Distance = 14f, MovingAway = true }, cfg));
        Assert.Equal(MeleeMove.GroundPound, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { HasTarget = true, Distance = 12f, TargetDown = true }, cfg));

        // Grabs: normal grab, sprinting tackle, ignored on downed target (carry belongs to parallel agent)
        Assert.Equal(MeleeMove.Grab, MoveSelector.Select(MeleeButton.Grab, new MeleeContext { HasTarget = true, Distance = 14f }, cfg));
        Assert.Equal(MeleeMove.Tackle, MoveSelector.Select(MeleeButton.Grab, new MeleeContext { HasTarget = true, Distance = 24f, Sprinting = true, MovingToward = true }, cfg));
        Assert.Equal(MeleeMove.None, MoveSelector.Select(MeleeButton.Grab, new MeleeContext { HasTarget = true, Distance = 12f, TargetDown = true }, cfg));

        // Clinch options: Knee, Suplex (still), Takedown (moving toward), Throw (moving away), Release (Guard)
        Assert.Equal(MeleeMove.Knee, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { Holding = true }, cfg));
        Assert.Equal(MeleeMove.Suplex, MoveSelector.Select(MeleeButton.Grab, new MeleeContext { Holding = true, Moving = false }, cfg));
        Assert.Equal(MeleeMove.Takedown, MoveSelector.Select(MeleeButton.Grab, new MeleeContext { Holding = true, Moving = true, MovingToward = true }, cfg));
        Assert.Equal(MeleeMove.Throw, MoveSelector.Select(MeleeButton.Grab, new MeleeContext { Holding = true, Moving = true, MovingAway = true }, cfg));
        Assert.Equal(MeleeMove.Release, MoveSelector.Select(MeleeButton.Guard, new MeleeContext { Holding = true }, cfg));

        // Guard / Dodge / Held
        Assert.Equal(MeleeMove.Dodge, MoveSelector.Select(MeleeButton.Guard, new MeleeContext { Moving = true, DodgeReady = true }, cfg));
        Assert.Equal(MeleeMove.None, MoveSelector.Select(MeleeButton.Guard, new MeleeContext { Moving = false, DodgeReady = true }, cfg));
        Assert.Equal(MeleeMove.None, MoveSelector.Select(MeleeButton.Attack, new MeleeContext { Held = true }, cfg));
    }

    [Fact]
    public void Resolver_RockPaperScissors_AndModifiers()
    {
        var cfg = DefaultConfig;
        var jab = cfg.Move(MeleeMove.Jab);
        var shove = cfg.Move(MeleeMove.Shove);
        var grab = cfg.Move(MeleeMove.Grab);
        var hook = cfg.Move(MeleeMove.Hook);

        // Guard blocks front strikes (chip daze, 0 damage)
        var guardFront = new DefenderView(FighterState.Guard, -1f, 0f, false, 0f);
        var blocked = MeleeResolver.Resolve(MeleeMove.Jab, jab, 1f, 0f, in guardFront, cfg);
        Assert.Equal(HitResult.Blocked, blocked.Result);
        Assert.Equal(0, blocked.Damage);
        Assert.Equal(jab.Daze * cfg.GuardChip, blocked.Daze, 0.01f);

        // Grab beats Guard
        var grabbed = MeleeResolver.Resolve(MeleeMove.Grab, grab, 1f, 0f, in guardFront, cfg);
        Assert.Equal(HitResult.Grabbed, grabbed.Result);

        // Shove is unblockable
        var shoved = MeleeResolver.Resolve(MeleeMove.Shove, shove, 1f, 0f, in guardFront, cfg);
        Assert.Equal(HitResult.Hit, shoved.Result);

        // Hit from behind bypasses guard and scales daze
        var guardSameDir = new DefenderView(FighterState.Guard, 1f, 0f, false, 0f);
        var backHit = MeleeResolver.Resolve(MeleeMove.Jab, jab, 1f, 0f, in guardSameDir, cfg);
        Assert.Equal(HitResult.Hit, backHit.Result);
        Assert.Equal(jab.Daze * cfg.BehindScale, backHit.Daze, 0.01f);

        // Counter interrupts windup with extra daze
        var winding = new DefenderView(FighterState.Windup, -1f, 0f, false, 0f);
        var counter = MeleeResolver.Resolve(MeleeMove.Jab, jab, 1f, 0f, in winding, cfg);
        Assert.Equal(HitResult.Counter, counter.Result);
        Assert.Equal(jab.Daze * cfg.CounterScale, counter.Daze, 0.01f);

        // Dodge evades
        var dodging = new DefenderView(FighterState.Dodge, -1f, 0f, true, 0f);
        Assert.Equal(HitResult.Evaded, MeleeResolver.Resolve(MeleeMove.Hook, hook, 1f, 0f, in dodging, cfg).Result);

        // Power hit on heavily dazed defender triggers knockdown
        var dazed = new DefenderView(FighterState.Idle, -1f, 0f, false, 0.65f);
        var powerHit = MeleeResolver.Resolve(MeleeMove.Hook, hook, 1f, 0f, in dazed, cfg);
        Assert.True(powerHit.KnockdownSeconds >= cfg.PowerKnockdownSeconds);
    }

    [Fact]
    public void Sim_Combo_IsNonLethal_AndKnocksOut()
    {
        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld();
        var pMind = new Consciousness();
        var pHp = new Health(100);
        var nMind = new Consciousness();
        var nHp = new Health(5); // Very low HP: non-lethal melee must leave at 1 HP, never kill

        var gotKo = false;
        const float dt = 1f / 60f;
        for (var frame = 0; frame < 260 && !gotKo; frame++)
        {
            var press = frame % 12 == 0;
            sim.BeginFrame();
            sim.SyncActor("p0", pMind, pHp, 0f, 0f, 1f, 0f, new MeleeInput(Attack: press, AimX: 1f), playerId: 0);
            sim.SyncActor("npc1", nMind, nHp, 13f, 0f, -1f, 0f, default);
            sim.Step(dt, world);
            if (sim.Events.Any(e => e.Kind == MeleeEventKind.KnockedOut && e.ActorId == "npc1"))
                gotKo = true;
            sim.ClearEvents();
        }

        Assert.True(gotKo, "Repeated strikes should knock out the opponent");
        Assert.True(nMind.IsUnconscious);
        Assert.False(nHp.IsDead, "Non-lethal melee must never kill");
        Assert.Equal(1, nHp.Current);
        Assert.Equal(FighterState.Unconscious, sim.Get("npc1")!.Fighter.State);
    }

    [Fact]
    public void Sim_WallBlocksStrike()
    {
        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld { WallBetween = true };
        var pMind = new Consciousness();
        var pHp = new Health(100);
        var nMind = new Consciousness();
        var nHp = new Health(60);

        var anyHit = false;
        const float dt = 1f / 60f;
        for (var i = 0; i < 30; i++)
        {
            sim.BeginFrame();
            sim.SyncActor("p0", pMind, pHp, 0f, 0f, 1f, 0f, new MeleeInput(Attack: i == 0, AimX: 1f), playerId: 0);
            sim.SyncActor("npc1", nMind, nHp, 12f, 0f, -1f, 0f, default);
            sim.Step(dt, world);
            if (sim.Events.Any(e => e.Kind == MeleeEventKind.Hit))
                anyHit = true;
            sim.ClearEvents();
        }

        Assert.False(anyHit);
        Assert.Equal(0f, nMind.Daze);
    }

    [Fact]
    public void Sim_Grab_Knee_AndSuplex_Lifecycle()
    {
        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld();
        var pMind = new Consciousness();
        var pHp = new Health(100);
        var nMind = new Consciousness();
        var nHp = new Health(100);

        var grabbed = false;
        var kneed = false;
        var thrown = false;
        var landed = false;
        float maxZ = 0f;

        const float dt = 1f / 60f;
        for (var i = 0; i < 160; i++)
        {
            var grabPress = i == 0 || (kneed && !thrown && sim.Get("p0")?.Fighter.State == FighterState.Clinch);
            var attackPress = grabbed && !kneed && sim.Get("p0")?.Fighter.State == FighterState.Clinch;

            sim.BeginFrame();
            var p = sim.SyncActor("p0", pMind, pHp, sim.Get("p0")?.X ?? 0f, 0f, 1f, 0f,
                new MeleeInput(Attack: attackPress, Grab: grabPress, AimX: 1f), playerId: 0);
            var n = sim.SyncActor("npc1", nMind, nHp, sim.Get("npc1")?.X ?? 12f, 0f, -1f, 0f, default);
            sim.Step(dt, world);

            maxZ = MathF.Max(maxZ, n.Fighter.Z);
            foreach (var e in sim.Events)
            {
                if (e.Kind == MeleeEventKind.Grabbed) grabbed = true;
                if (e.Kind == MeleeEventKind.Hit && e.Move == MeleeMove.Knee) kneed = true;
                if (e.Kind == MeleeEventKind.Thrown && e.Move == MeleeMove.Suplex) thrown = true;
                if (e.Kind == MeleeEventKind.Landed && e.Move == MeleeMove.Suplex) landed = true;
            }
            sim.ClearEvents();
        }

        Assert.True(grabbed);
        Assert.True(kneed);
        Assert.True(thrown);
        Assert.True(landed);
        Assert.True(maxZ >= 12f, $"Suplex should arch overhead (maxZ={maxZ})");
        Assert.True(nMind.Daze > 50f);
    }

    [Fact]
    public void Sim_ThrowIntoWall_AppliesWallSlamBonus_AndBowlsBystander()
    {
        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld { MaxX = 28f };
        var pMind = new Consciousness();
        var pHp = new Health(100);
        var nMind = new Consciousness();
        var nHp = new Health(100);
        var bMind = new Consciousness();
        var bHp = new Health(100);

        var grabbed = false;
        var threw = false;
        var bystanderDown = false;
        const float dt = 1f / 60f;
        for (var i = 0; i < 120; i++)
        {
            var grabPress = i == 0 || (grabbed && !threw && sim.Get("p0")?.Fighter.State == FighterState.Clinch);
            var moveX = grabbed && !threw ? -1f : 0f; // moving away triggers Throw instead of Suplex
            // Throw forward by aiming/moving +X while holding: MovingAway is opposite to held target, wait:
            // let's move sideways (0, 1) which is Moving && !MovingToward -> Throw in direction (0, 1), or wait:
            // let's grab facing West from X=0 to npc at X=-12, then move +X (away from -12) -> Throw +X into wall at X=28 and bystander at X=18!
            sim.BeginFrame();
            sim.SyncActor("p0", pMind, pHp, sim.Get("p0")?.X ?? 0f, 0f, -1f, 0f,
                new MeleeInput(Grab: grabPress, MoveX: grabbed && !threw ? 1f : 0f, AimX: -1f), playerId: 0);
            sim.SyncActor("npc1", nMind, nHp, sim.Get("npc1")?.X ?? -12f, 0f, 1f, 0f, default);
            sim.SyncActor("bystander", bMind, bHp, sim.Get("bystander")?.X ?? 16f, 0f, -1f, 0f, default);
            sim.Step(dt, world);

            foreach (var e in sim.Events)
            {
                if (e.Kind == MeleeEventKind.Grabbed) grabbed = true;
                if (e.Kind == MeleeEventKind.Thrown && e.Move == MeleeMove.Throw) threw = true;
                if (e.Kind == MeleeEventKind.KnockedDown && e.ActorId == "bystander") bystanderDown = true;
            }
            sim.ClearEvents();
        }

        Assert.True(grabbed);
        Assert.True(threw);
        Assert.True(bystanderDown, "Thrown body should bowl over bystander in its path");
        Assert.True(nMind.Daze >= DefaultConfig.Move(MeleeMove.Throw).Daze + DefaultConfig.WallSlamDaze - 1f,
            $"Wall slam should add bonus daze (got {nMind.Daze})");
    }

    [Fact]
    public void Sim_HeldFighter_StrugglesFree_StaggersHolder()
    {
        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld();
        var pMind = new Consciousness();
        var pHp = new Health(100);
        var nMind = new Consciousness();
        var nHp = new Health(100);

        var grabbed = false;
        var brokeFree = false;
        const float dt = 1f / 60f;
        for (var i = 0; i < 120 && !brokeFree; i++)
        {
            sim.BeginFrame();
            sim.SyncActor("p0", pMind, pHp, 0f, 0f, 1f, 0f, new MeleeInput(Grab: i == 0, AimX: 1f), playerId: 0);
            sim.SyncActor("npc1", nMind, nHp, sim.Get("npc1")?.X ?? 12f, 0f, -1f, 0f,
                new MeleeInput(Attack: grabbed && i % 4 == 0));
            sim.Step(dt, world);
            if (sim.Events.Any(e => e.Kind == MeleeEventKind.Grabbed)) grabbed = true;
            if (sim.Events.Any(e => e.Kind == MeleeEventKind.BreakFree)) brokeFree = true;
            sim.ClearEvents();
        }

        Assert.True(grabbed);
        Assert.True(brokeFree);
        Assert.Equal(FighterState.Stagger, sim.Get("p0")!.Fighter.State);
    }

    [Fact]
    public void MeleePose_ProducesReadable3QuarterCues()
    {
        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld();
        var pMind = new Consciousness();
        var pHp = new Health(100);
        var nMind = new Consciousness();
        var nHp = new Health(100);
        const float dt = 1f / 60f;

        // Kick (heavy move) enters windup -> active
        MeleeBodyPose windupPose = default;
        MeleeBodyPose activePose = default;
        for (var i = 0; i < 25; i++)
        {
            sim.BeginFrame();
            var p = sim.SyncActor("p0", pMind, pHp, 0f, 0f, 1f, 0f,
                new MeleeInput(Attack: i == 0, MoveX: 1f, AimX: 1f), playerId: 0);
            sim.SyncActor("npc1", nMind, nHp, 20f, 0f, -1f, 0f, default);
            sim.Step(dt, world);
            if (p.Fighter.State == FighterState.Windup && p.Fighter.Progress >= 0.5f)
                windupPose = MeleePose.Compute(p.Fighter, pMind, DefaultConfig.Daze, Facing.East, 1f);
            if (p.Fighter.State == FighterState.Active)
                activePose = MeleePose.Compute(p.Fighter, pMind, DefaultConfig.Daze, Facing.East, 1f);
            sim.ClearEvents();
        }

        Assert.True(windupPose.Active);
        Assert.True(windupPose.OffsetX < 0f, "Windup should coil backward");
        Assert.True(windupPose.ShowTelegraph, "Heavy move late windup should show telegraph");
        Assert.True(activePose.OffsetX > 0f, "Active strike should lunge forward");
        Assert.Equal(MeleeMove.Kick, activePose.ActiveLimbMove);

        // Knocked out pose lies flat with orbiting stars
        nMind.KnockOut(10f, DefaultConfig.Daze);
        sim.BeginFrame();
        var n = sim.SyncActor("npc1", nMind, nHp, 20f, 0f, -1f, 0f, default);
        sim.Step(dt, world);
        var ko = MeleePose.Compute(n.Fighter, nMind, DefaultConfig.Daze, Facing.South, 1f);
        Assert.True(ko.Lying);
        Assert.True(ko.ShowKoStars);
        Assert.True(MathF.Abs(ko.Rotation) > 1.4f);
    }

    [Fact]
    public void MeleeAi_PoliceSubdue_AndHeldStruggle()
    {
        var rng = new Random(42);
        var brain = new MeleeAiBrain();
        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld();
        var cMind = new Consciousness();
        var cHp = new Health(80);
        var pMind = new Consciousness();
        var pHp = new Health(100);
        const float dt = 1f / 60f;

        // Drive officer grabbing player into clinch
        for (var i = 0; i < 20; i++)
        {
            sim.BeginFrame();
            sim.SyncActor("cop", cMind, cHp, sim.Get("cop")?.X ?? 0f, 0f, 1f, 0f,
                new MeleeInput(Grab: i == 0, AimX: 1f));
            sim.SyncActor("p0", pMind, pHp, sim.Get("p0")?.X ?? 12f, 0f, -1f, 0f, default, playerId: 0);
            sim.Step(dt, world);
            sim.ClearEvents();
        }

        var officer = sim.Get("cop")!;
        var player = sim.Get("p0")!;
        Assert.Equal(FighterState.Clinch, officer.Fighter.State);
        Assert.Equal(FighterState.Held, player.Fighter.State);

        // PoliceSubdue in clinch performs Takedown (Grab + MoveToward)
        var clinchInput = MeleeAi.Decide(officer, player, brain, MeleeAiRole.PoliceSubdue, DefaultConfig, dt, rng);
        Assert.True(clinchInput.Grab);
        Assert.True(clinchInput.MoveX > 0.5f);

        // Held target struggles back
        var struggleBrain = new MeleeAiBrain();
        var struggleInput = MeleeAi.Decide(player, officer, struggleBrain, MeleeAiRole.Brawler, DefaultConfig, dt, rng);
        Assert.True(struggleInput.Attack);
    }

    [Fact]
    public void Police_UnarmedBrawlOnOfficer_StaysNonLethalAndSubdues()
    {
        var map = new TileMap("town_center", 20, 20, 16, new int[400], new bool[400], 5, 5, Array.Empty<Door>());
        var officer = new Npc("officer_1", "", "Officer", "town_center", 7, 5, 16, "", "steel", panic: PanicKind.Fight)
        {
            IsPolice = true
        };
        var npcWorld = new NpcWorld([officer], id => id == "town_center" ? map : null);
        var police = new PoliceSystem(PoliceConfig.Default());

        // Report unarmed brawl on officer
        var reported = police.ReportCrime(0, CrimeKind.BrawlOfficer, "town_center", 112f, 80f, npcWorld, id => id == "town_center" ? map : null);
        Assert.True(reported);

        var st = police.GetState(0);
        Assert.True(st.IsWanted);
        Assert.False(st.LethalAuthorized, "Unarmed brawl on officer must not authorize lethal gunfire");

        // Tick police while player is unarmed: officer stays in non-lethal arrest/subdue mode
        var frame = WorldPerceptionFrame.Create(12f, [new PlayerObservation(0, "town_center", 80f, 80f, GunDrawn: false, WeaponEquipped: false)]);
        police.Tick(in frame, npcWorld, id => id == "town_center" ? map : null, 0.05f);

        var agent = npcWorld.GetAgent("officer_1")!;
        Assert.True(agent.Brain.PoliceArrestOnly);
        Assert.True(officer.FightingUnarmed);
        Assert.Equal(MeleeAiRole.PoliceSubdue, officer.MeleeRole);
    }

    [Fact]
    public void Npc_CannotRunOrMove_WhileDown_OrGettingUp()
    {
        var map = new TileMap("town_center", 20, 20, 16, new int[400], new bool[400], 5, 5, Array.Empty<Door>());
        var npc = new Npc("civ_1", "", "Civilian", "town_center", 7, 5, 16, "", "fog", panic: PanicKind.Flee);
        var npcWorld = new NpcWorld([npc], id => id == "town_center" ? map : null);
        npcWorld.NotifyDirectHit("civ_1", 0, 80f, 80f, "town_center");

        var sim = new MeleeSim(DefaultConfig);
        var world = new TestWorld();
        var pMind = new Consciousness();
        var pHp = new Health(100);
        const float dt = 1f / 60f;

        // Tackle knocks the fleeing NPC Down
        var knockedDown = false;
        for (var i = 0; i < 40 && !knockedDown; i++)
        {
            sim.BeginFrame();
            sim.SyncActor("p0", pMind, pHp, 0f, 0f, 1f, 0f,
                new MeleeInput(Grab: i == 0, MoveX: 1f, AimX: 1f, Sprint: true), playerId: 0);
            sim.SyncActor(npc.Id, npc.Consciousness, npc.Health, 16f, 0f, -1f, 0f, default);
            sim.Step(dt, world);
            if (sim.Events.Any(e => e.Kind == MeleeEventKind.KnockedDown && e.ActorId == npc.Id))
                knockedDown = true;
            sim.ClearEvents();
        }

        Assert.True(knockedDown);
        Assert.Equal(FighterState.Down, sim.Get(npc.Id)!.Fighter.State);
        Assert.True(sim.ControlsMovement(npc.Id));

        // While Down AND during GetUp, NpcWorld must keep the fleeing NPC stationary
        var startX = npc.X;
        var startY = npc.Y;
        var frame = WorldPerceptionFrame.Create(12f, [new PlayerObservation(0, "town_center", 80f, 80f)]);
        var sawGetUp = false;
        for (var i = 0; i < 200; i++)
        {
            sim.BeginFrame();
            sim.SyncActor("p0", pMind, pHp, 0f, 0f, 1f, 0f, default, playerId: 0);
            sim.SyncActor(npc.Id, npc.Consciousness, npc.Health, 16f, 0f, -1f, 0f, default);
            sim.Step(dt, world);
            if (sim.Events.Any(e => e.Kind == MeleeEventKind.GotUp && e.ActorId == npc.Id))
            {
                sawGetUp = true;
                npc.Anim.GetUp();
            }
            sim.ClearEvents();

            var locked = sim.ControlsMovement(npc.Id) || npc.Anim.IsGettingUp;
            npc.MeleeMovementLocked = locked;
            npc.Anim.Tick(dt, npc.AnimInput);
            npcWorld.TickAll(in frame, dt);

            if (locked)
            {
                Assert.Equal(startX, npc.X, 0.01f);
                Assert.Equal(startY, npc.Y, 0.01f);
                Assert.False(npc.IsMoving);
            }
            else if (sawGetUp)
            {
                break;
            }
        }

        Assert.True(sawGetUp, "NPC should eventually finish Down and enter GetUp");
        Assert.False(sim.ControlsMovement(npc.Id), "NPC should be free after GetUp completes");

        // Once fully back up, fleeing NPC can run away again
        for (var i = 0; i < 20; i++)
            npcWorld.TickAll(in frame, dt);
        Assert.True(MathF.Abs(npc.X - startX) + MathF.Abs(npc.Y - startY) > 1f,
            "NPC should resume fleeing after finishing get-up");
    }
}
