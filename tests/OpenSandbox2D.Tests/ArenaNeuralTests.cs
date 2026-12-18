using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaNeuralTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "weapons.json")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root");
    }

    private static (ArenaCatalog Catalog, IReadOnlyDictionary<string, Weapon> Weapons, CombatConfig CombatCfg, TileMap Map) LoadFixture(string mapId = "arena_pitch")
    {
        var root = RepoRoot();
        var data = Path.Combine(root, "content", "data");
        return (
            ArenaCatalog.LoadFromDataDir(data),
            WeaponCatalog.LoadFromFile(Path.Combine(data, "weapons.json")),
            CombatConfig.LoadFromFile(Path.Combine(data, "combat.json")),
            MapLoader.LoadFromFile(Path.Combine(root, "content", "maps", mapId + ".json"),
                PropAtlas.LoadDefMap(Path.Combine(root, "content", "props"))));
    }

    [Theory]
    [InlineData("arena_killhouse")]
    [InlineData("arena_yard")]
    [InlineData("arena_pitch")]
    public void ArenaMaps_EverySolidPropHasItsRealHitbox(string mapId)
    {
        // Training once loaded the maps without prop definitions: every crate and container became a 16-px stub,
        // and the bots learned cover on a map that does not exist in the game.
        var root = RepoRoot();
        var defs = PropAtlas.LoadDefMap(Path.Combine(root, "content", "props"));
        var path = Path.Combine(root, "content", "maps", mapId + ".json");
        var map = MapLoader.LoadFromFile(path, defs);
        var missing = map.Objects.Where(o => o.Solid && !defs.ContainsKey(o.PropId)).Select(o => o.PropId).Distinct().ToList();
        Assert.True(missing.Count == 0, $"solid props without a definition: {string.Join(", ", missing)}");

        var stub = MapLoader.LoadFromFile(path);
        double real = map.SolidBoxes.Sum(b => (double)b.W * b.H), stubbed = stub.SolidBoxes.Sum(b => (double)b.W * b.H);
        Assert.True(real > 5 * stubbed, $"{mapId}: prop area {real} vs stub {stubbed}");
    }

    [Fact]
    public void Bots_NeverWalkFasterThanThePlayer()
    {
        var (catalog, weapons, _, map) = LoadFixture("arena_pitch");
        var (match, npcs) = StartMatch(catalog, weapons, map, ArenaModeKind.FreeForAll, 2, seed: 3);
        var bot = match.FindBot("arena_bot_1")!;
        foreach (var diff in Enum.GetValues<BotDifficulty>())
        {
            float speed = ArenaBotBrain.BotWalkSpeed(match, catalog.Bots.Profile(diff), bot, npcs[0], isManhuntHunter: false);
            Assert.True(speed <= Player.Speed * bot.Perk.MoveSpeedScale + 1e-3f, $"{diff} walks at {speed}");
        }
        Assert.Equal(Player.Speed * bot.Perk.MoveSpeedScale,
            ArenaBotBrain.BotWalkSpeed(match, catalog.Bots.Profile(BotDifficulty.Veteran), bot, npcs[0], false), 1e-3f);
    }

    /// <summary>Deterministic small random weights: exercises the full forward pass without the shipped file.</summary>
    private static ArenaNeuralPolicy RandomPolicy(int seed, int layout = 2)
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

    private static (ArenaMatchState Match, List<Npc> Npcs) StartMatch(
        ArenaCatalog catalog, IReadOnlyDictionary<string, Weapon> weapons, TileMap map, ArenaModeKind mode, int bots, int seed)
    {
        var cfg = new ArenaMatchConfig(
            Mode: mode,
            MapId: map.Id,
            BotCount: bots,
            BotDifficulty: BotDifficulty.Veteran,
            Lighting: mode is ArenaModeKind.Flashlight or ArenaModeKind.Manhunt ? ArenaLightingPreset.Flashlight : ArenaLightingPreset.Night,
            ManhuntHunterKey: mode == ArenaModeKind.Manhunt ? ArenaCombatant.BotKey("arena_bot_2") : "");
        var match = new ArenaMatchState(cfg, catalog, weapons, seed: seed);
        match.InitializeFromLobby(new ArenaLobbyState { Config = cfg }, map);
        for (int i = 0; i < 35 && match.Phase == ArenaMatchPhase.Warmup; i++)
            match.Step(0.1f, map);

        var npcs = new List<Npc>();
        foreach (var c in match.Combatants)
        {
            int tx = Math.Clamp((int)(c.X / map.TileSize), 1, map.Width - 2);
            int ty = Math.Clamp((int)(c.Y / map.TileSize), 1, map.Height - 2);
            npcs.Add(new Npc(c.BotId!, c.Name, c.Name, map.Id, tx, ty, map.TileSize, "", "sky", PanicKind.Fight, false, c.MaxHealth, c.BotId!)
            {
                IsDynamic = true,
                ArenaTeam = (int)c.Team,
                ArenaWeaponId = match.ActiveWeaponIdFor(c),
                X = c.X - Npc.BodyWidth * 0.5f,
                Y = c.Y - Npc.BodyHeight
            });
        }
        return (match, npcs);
    }

    private static void StepWorld(ArenaBotBrain brain, ArenaCatalog catalog, IReadOnlyDictionary<string, Weapon> weapons,
        TileMap map, ArenaMatchState match, List<Npc> npcs, CombatSystem combat, Player dummy, float dt)
    {
        brain.StepAll(dt, map, match, catalog.Bots, weapons, npcs, combat);
        combat.Step(dt, map, npcs, dummy);
        combat.ClearEvents();
        foreach (var npc in npcs)
            if (match.FindBot(npc.Id) is { Alive: true } bc)
                ArenaVitalsSync.PullDamage(bc, npc.Health.Current, npc.ArenaArmorHp);
        match.Step(dt, map);
        match.ClearEvents();
    }

    [Fact]
    public void ShippedNeuralPolicy_LoadsCleanlyAndProducesValidFiniteOutputs()
    {
        var path = Path.Combine(RepoRoot(), "content", "data", "arena_neural_policy.json");
        Assert.True(File.Exists(path), $"Expected trained neural policy at {path}");

        var policy = ArenaNeuralPolicy.TryLoadFromFile(path);
        Assert.NotNull(policy);
        Assert.True(policy!.Generation >= 1, $"Expected trained generation >= 1, got {policy.Generation}");

        var obs = new float[policy!.ObsSize];
        for (int i = 0; i < obs.Length; i++)
            obs[i] = MathF.Sin(i * 0.27f) * 0.5f;
        if (policy.Layout == 2)
            obs.AsSpan(ArenaNeuralObsV2.MaskMoveOffset, ArenaNeuralObsV2.LegalCount).Fill(1f);

        var h = new float[policy.Hidden];
        var moveLogits = new float[policy.MoveCount];
        var aimLogits = new float[ArenaNeuralPolicy.AimActions];
        var combatLogits = new float[ArenaNeuralPolicy.CombatActions];

        policy.Forward(obs, h, moveLogits, aimLogits, combatLogits);
        float firstMove0 = moveLogits[0];
        foreach (float v in moveLogits) Assert.True(float.IsFinite(v));
        foreach (float v in aimLogits) Assert.True(float.IsFinite(v));
        foreach (float v in combatLogits) Assert.True(float.IsFinite(v));

        // Second step on same obs should evolve via GRU hidden state
        policy.Forward(obs, h, moveLogits, aimLogits, combatLogits);
        Assert.NotEqual(firstMove0, moveLogits[0]);

        // Both deterministic and temperature-sampled actions stay strictly in bounds
        var rng = new Random(123);
        for (int step = 0; step < 20; step++)
        {
            var det = policy.Act(obs, h, rng: null, temperature: 0f);
            Assert.InRange(det.Move, 0, policy.MoveCount - 1);
            Assert.InRange(det.Aim, 0, ArenaNeuralPolicy.AimActions - 1);
            Assert.InRange(det.Combat, 0, ArenaNeuralPolicy.CombatActions - 1);

            var samp = policy.Act(obs, h, rng: rng, temperature: 0.40f);
            Assert.InRange(samp.Move, 0, policy.MoveCount - 1);
            Assert.InRange(samp.Aim, 0, ArenaNeuralPolicy.AimActions - 1);
            Assert.InRange(samp.Combat, 0, ArenaNeuralPolicy.CombatActions - 1);
        }
    }

    [Theory]
    [InlineData(ArenaModeKind.FreeForAll, false)]
    [InlineData(ArenaModeKind.Flashlight, false)]
    [InlineData(ArenaModeKind.Manhunt, true)]
    [InlineData(ArenaModeKind.Manhunt, false)]
    public void NeuralObsAndBotBrain_RunCleanlyAcrossModes(ArenaModeKind mode, bool firstBotIsHunter)
    {
        var (catalog, weapons, combatCfg, map) = LoadFixture("arena_killhouse");
        var policy = RandomPolicy(7);

        string hunterKey = mode == ArenaModeKind.Manhunt
            ? (firstBotIsHunter ? ArenaCombatant.BotKey("arena_bot_1") : ArenaCombatant.BotKey("arena_bot_2"))
            : "";

        var cfg = new ArenaMatchConfig(
            Mode: mode,
            MapId: "arena_killhouse",
            BotCount: 4,
            BotDifficulty: BotDifficulty.Neural,
            Lighting: mode is ArenaModeKind.Flashlight or ArenaModeKind.Manhunt
                ? ArenaLightingPreset.Flashlight
                : ArenaLightingPreset.Night,
            ManhuntHunterKey: hunterKey);

        var lobby = new ArenaLobbyState { Config = cfg };
        var match = new ArenaMatchState(cfg, catalog, weapons, seed: 77);
        match.InitializeFromLobby(lobby, map);
        for (int i = 0; i < 35 && match.Phase == ArenaMatchPhase.Warmup; i++)
            match.Step(0.1f, map);

        var npcs = new List<Npc>();
        foreach (var c in match.Combatants)
        {
            int tx = Math.Clamp((int)(c.X / map.TileSize), 1, map.Width - 2);
            int ty = Math.Clamp((int)(c.Y / map.TileSize), 1, map.Height - 2);
            npcs.Add(new Npc(c.BotId!, c.Name, c.Name, map.Id, tx, ty, map.TileSize, "", "sky", PanicKind.Fight, false, c.MaxHealth, c.BotId!)
            {
                IsDynamic = true,
                ArenaTeam = (int)c.Team,
                ArenaWeaponId = match.ActiveWeaponIdFor(c),
                X = c.X - Npc.BodyWidth * 0.5f,
                Y = c.Y - Npc.BodyHeight
            });
        }

        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 11);
        var brain = new ArenaBotBrain(seed: 19)
        {
            NeuralPolicy = policy,
            NeuralTemperature = 0.30f
        };

        var obs = new float[ArenaNeuralPolicy.ObsDim];
        var bot1 = match.FindBot("arena_bot_1")!;
        Assert.True(brain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], bot1, obs));
        foreach (float v in obs) Assert.True(float.IsFinite(v));

        // Verify mode flags in observation match exact mode/role semantics
        Assert.Equal(mode == ArenaModeKind.Flashlight ? 1f : 0f, obs[36]);
        Assert.Equal(mode == ArenaModeKind.Manhunt ? 1f : 0f, obs[37]);
        Assert.Equal(mode == ArenaModeKind.Manhunt && firstBotIsHunter ? 1f : 0f, obs[38]);
        bool expectCone = mode == ArenaModeKind.Flashlight || (mode == ArenaModeKind.Manhunt && !firstBotIsHunter);
        Assert.Equal(expectCone ? 1f : 0f, obs[39]);
        // Hold fire is always legal; a killstreak is never ready at the start of a match
        Assert.Equal(1f, obs[ArenaNeuralObsV2.MaskCombatOffset + ArenaNeuralPolicy.CombatHoldFire]);
        Assert.Equal(0f, obs[ArenaNeuralObsV2.MaskCombatOffset + ArenaNeuralPolicy.CombatKillstreak]);

        // Step 2 seconds of live Neural vs Neural combat
        var dummyPlayer = new Player(-99, -9999f, -9999f);
        for (int t = 0; t < 40; t++)
        {
            brain.StepAll(0.05f, map, match, catalog.Bots, weapons, npcs, combat);
            combat.Step(0.05f, map, npcs, dummyPlayer);
            combat.ClearEvents();
            match.Step(0.05f, map);
            match.ClearEvents();
        }

        foreach (var npc in npcs)
        {
            Assert.True(float.IsFinite(npc.X) && float.IsFinite(npc.Y));
            Assert.InRange(npc.X, 0f, map.Width * map.TileSize);
            Assert.InRange(npc.Y, 0f, map.Height * map.TileSize);
        }
    }

    [Fact]
    public void NeuralDifficulty_ProfilePayoutAndFallbackWithoutPolicyWork()
    {
        var (catalog, weapons, combatCfg, map) = LoadFixture("arena_pitch");
        var neuralProfile = catalog.Bots.Profile(BotDifficulty.Neural);
        Assert.Equal(BotDifficulty.Neural, neuralProfile.Difficulty);
        Assert.True(neuralProfile.UsesKillstreaks);

        // Payout for Neural difficulty exceeds Veteran
        var vetConfig = new ArenaMatchConfig(Mode: ArenaModeKind.FreeForAll, BotCount: 4, BotDifficulty: BotDifficulty.Veteran);
        var neuConfig = vetConfig with { BotDifficulty = BotDifficulty.Neural };
        var c = new ArenaCombatant("p:0", 0, null, "Hero", ArenaTeam.None, new LoadoutDef("d", "D", "rifle", "pistol", "flak", "mil_woodland", "helmet_steel"))
        {
            Kills = 10,
            Deaths = 4
        };
        var vetPay = ArenaPayout.Calculate(c, won: true, placementRank: 1, BotDifficulty.Veteran);
        var neuPay = ArenaPayout.Calculate(c, won: true, placementRank: 1, BotDifficulty.Neural);
        Assert.True(neuPay.Total > vetPay.Total, $"Expected Neural payout ({neuPay.Total}) > Veteran ({vetPay.Total})");

        // Graceful fallback when NeuralPolicy is null
        var lobby = new ArenaLobbyState { Config = neuConfig };
        var match = new ArenaMatchState(neuConfig, catalog, weapons, seed: 5);
        match.InitializeFromLobby(lobby, map);
        for (int i = 0; i < 35 && match.Phase == ArenaMatchPhase.Warmup; i++) match.Step(0.1f, map);
        var npcs = match.Combatants.Select(b => new Npc(b.BotId!, b.Name, b.Name, map.Id, 4, 4, map.TileSize, "", "sky", PanicKind.Fight, false, b.MaxHealth, b.BotId!)
        {
            IsDynamic = true,
            X = b.X - Npc.BodyWidth * 0.5f,
            Y = b.Y - Npc.BodyHeight
        }).ToList();
        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 5);
        var brain = new ArenaBotBrain(seed: 5) { NeuralPolicy = null };
        brain.StepAll(0.05f, map, match, catalog.Bots, weapons, npcs, combat);
    }

    [Fact]
    public void PolicyFileForOldObservationSize_IsRejectedWithoutThrowing()
    {
        var path = Path.Combine(Path.GetTempPath(), $"arena_policy_old_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{"version":1,"generation":9,"obsDim":72,"hiddenDim":128,"encW":"","encB":""}""");
            var policy = ArenaNeuralPolicy.TryLoadFromFile(path, out string? error);
            Assert.Null(policy);
            Assert.Contains("72", error);

            File.WriteAllText(path, "{ not json");
            Assert.Null(ArenaNeuralPolicy.TryLoadFromFile(path));
            Assert.Null(ArenaNeuralPolicy.TryLoadFromFile(path + ".missing"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EnemyWeaponClass_AppearsInObservationWhenEnemyIsVisible()
    {
        var (catalog, weapons, combatCfg, map) = LoadFixture("arena_pitch");
        var (match, npcs) = StartMatch(catalog, weapons, map, ArenaModeKind.FreeForAll, 2, seed: 3);
        var me = match.FindBot("arena_bot_1")!;
        var foe = match.FindBot("arena_bot_2")!;
        // Stand the enemy a short distance away in open ground, in front of us.
        npcs[1].X = npcs[0].X + 40f;
        npcs[1].Y = npcs[0].Y;
        foe.X = npcs[1].X + Npc.BodyWidth * 0.5f;
        foe.Y = npcs[1].Y + Npc.BodyHeight;
        npcs[0].Facing = Facing.East;

        var brain = new ArenaBotBrain(seed: 1);
        var obs = new float[ArenaNeuralPolicy.ObsDim];
        Assert.True(brain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], me, obs));
        const int slot0 = ArenaNeuralObsV2.GlobalDim;
        Assert.Equal(1f, obs[slot0]);       // present
        Assert.Equal(1f, obs[slot0 + 1]);   // in sight
        Assert.Equal(1f, obs[slot0 + 20]);  // current target

        weapons.TryGetValue(match.ActiveWeaponIdFor(foe), out var foeWeapon);
        int cls = ArenaNeuralObs.WeaponClassIndex(foeWeapon);
        for (int i = 0; i < ArenaNeuralObs.WeaponClassCount; i++)
            Assert.Equal(i == cls ? 1f : 0f, obs[slot0 + 12 + i]);
        Assert.Equal(0f, obs[slot0 + ArenaNeuralObsV2.SlotDim]); // no second enemy in a 1v1

        // Injuries the enemy shows are part of what the bot sees (here a human player, synced onto the combatant)
        foe.OneArmed = true;
        foe.BodySpeedScale = 0.42f;
        Assert.True(brain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], me, obs));
        Assert.Equal(1f, obs[slot0 + 22]);
        Assert.Equal(0.42f, obs[slot0 + 21], 1e-3f);
    }

    [Theory]
    [InlineData(ArenaModeKind.FreeForAll, "arena_killhouse", 2)]
    [InlineData(ArenaModeKind.Flashlight, "arena_yard", 2)]
    [InlineData(ArenaModeKind.TeamDeathmatch, "arena_pitch", 2)]
    [InlineData(ArenaModeKind.FreeForAll, "arena_killhouse", 1)]
    public void BuildCurrentObs_PredictsExactlyWhatLiveInferenceSees(ArenaModeKind mode, string mapId, int layout)
    {
        var (catalog, weapons, combatCfg, map) = LoadFixture(mapId);
        var (match, npcs) = StartMatch(catalog, weapons, map, mode, mode == ArenaModeKind.TeamDeathmatch ? 4 : 4, seed: 21);
        var policy = RandomPolicy(11, layout);
        var brain = new ArenaBotBrain(seed: 4) { NeuralPolicy = policy, NeuralTemperature = 0.4f };
        brain.AttachBotBodies(npcs);
        foreach (var npc in npcs)
            brain.PerBotDifficulty[npc.Id] = BotDifficulty.Neural;

        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 9);
        var dummy = new Player(-99, -9999f, -9999f);
        float dt = policy.DecisionInterval; // one decision per tick
        var predicted = new float[ArenaNeuralPolicy.ObsDim];
        float[]? live = null;
        brain.DecisionTap = (id, o, _) =>
        {
            if (id == "arena_bot_1") live = (float[])o.Clone();
        };

        int compared = 0;
        for (int t = 0; t < 160; t++)
        {
            var me = match.FindBot("arena_bot_1")!;
            bool alive = brain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], me, predicted, dt);
            live = null;
            StepWorld(brain, catalog, weapons, map, match, npcs, combat, dummy, dt);
            if (!alive || live is null) continue;
            for (int i = 0; i < predicted.Length; i++)
                Assert.True(predicted[i] == live[i], $"tick {t}, obs[{i}]: predicted {predicted[i]} vs live {live[i]}");
            compared++;
        }
        Assert.True(compared > 100, $"only {compared} ticks compared");
    }

    [Fact]
    public void ExpertProbe_LabelsWithoutTouchingTheMatch()
    {
        var (catalog, weapons, combatCfg, map) = LoadFixture("arena_pitch");
        var (match, npcs) = StartMatch(catalog, weapons, map, ArenaModeKind.FreeForAll, 3, seed: 5);
        var learnerBrain = new ArenaBotBrain(seed: 2);
        learnerBrain.PerBotDifficulty["arena_bot_1"] = BotDifficulty.Neural;
        learnerBrain.ExternalBotIds.Add("arena_bot_1");
        // Closed loop: the learner body executes the expert's own projected labels.
        var label = new ArenaNeuralAction(ArenaNeuralPolicy.MoveNavPursuit, ArenaNeuralPolicy.AimLookLkpOrMove, ArenaNeuralPolicy.CombatHoldFire);
        learnerBrain.ExternalActionProvider = _ => label;
        var expert = new ArenaBotBrain(seed: 8);
        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 4);
        var dummy = new Player(-99, -9999f, -9999f);
        var obs = new float[ArenaNeuralPolicy.ObsDim];
        var combatCounts = new int[ArenaNeuralPolicy.CombatActions];
        int labelled = 0, seen = 0;

        for (int t = 0; t < 600; t++)
        {
            var me = match.FindBot("arena_bot_1")!;
            if (learnerBrain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], me, obs, 0.05f))
            {
                var before = match.Combatants.Select(c => (c.X, c.Y, c.Health, c.ArmorHp, c.ActivePrimary, c.UavReady, c.FlakReady, c.MortarReady, c.AimAngle)).ToList();
                var npcBefore = npcs.Select(n => (n.X, n.Y, n.VelX, n.VelY, n.Path.Count, n.PathIndex)).ToList();
                int pings = match.Radar.Pings.Count;

                bool ok = expert.TryLabelExpertAction(0.05f, map, match, catalog.Bots, weapons, npcs[0], me, npcs, learnerBrain, BotDifficulty.Veteran, out var act);
                Assert.True(ok, $"tick {t}: phase {match.Phase}");
                Assert.InRange(act.Move, 0, ArenaNeuralPolicy.MoveActions - 1);
                Assert.InRange(act.Aim, 0, ArenaNeuralPolicy.AimActions - 1);
                Assert.InRange(act.Combat, 0, ArenaNeuralPolicy.CombatActions - 1);
                combatCounts[act.Combat]++;
                labelled++;
                if (obs[ArenaNeuralObsV2.Slot0VisibleIndex] > 0.5f) seen++;
                label = act;

                Assert.Equal(before, match.Combatants.Select(c => (c.X, c.Y, c.Health, c.ArmorHp, c.ActivePrimary, c.UavReady, c.FlakReady, c.MortarReady, c.AimAngle)).ToList());
                Assert.Equal(npcBefore, npcs.Select(n => (n.X, n.Y, n.VelX, n.VelY, n.Path.Count, n.PathIndex)).ToList());
                Assert.Equal(pings, match.Radar.Pings.Count);
            }
            StepWorld(learnerBrain, catalog, weapons, map, match, npcs, combat, dummy, 0.05f);
        }

        Assert.True(labelled > 300, $"only {labelled} labelled ticks");
        Assert.True(seen > 0, "the expert-driven learner never saw an enemy in 30 s");
        Assert.True(combatCounts[ArenaNeuralPolicy.CombatFire] > 0,
            $"expert never wanted to fire (enemy visible {seen} ticks, combat labels {string.Join(",", combatCounts)})");
    }

    [Fact]
    public void SwappingWeaponsTwice_DoesNotRefillTheMagazine()
    {
        var (catalog, weapons, combatCfg, map) = LoadFixture("arena_pitch");
        var (match, npcs) = StartMatch(catalog, weapons, map, ArenaModeKind.FreeForAll, 2, seed: 3);
        var me = match.FindBot("arena_bot_1")!;
        var foe = match.FindBot("arena_bot_2")!;
        // Stand the enemy within knife-free pistol range on open ground, in clear sight.
        var nav = new OpenSandbox2D.NpcAi.NavGrid(map);
        float mx = me.X, my = me.Y;
        var spot = new[] { (60f, 0f), (-60f, 0f), (0f, 60f), (0f, -60f), (44f, 44f), (-44f, 44f), (44f, -44f), (-44f, -44f) }
            .First(o =>
            {
                float fx = mx + o.Item1, fy = my + o.Item2;
                int tx = (int)(fx / map.TileSize), ty = (int)(fy / map.TileSize);
                return !nav.IsBlocked(tx, ty) && nav.HasClearWalkSegment(mx, my - 8f, fx, fy - 8f) && nav.HasClearSight(mx, my, fx, fy);
            });
        npcs[1].X = npcs[0].X + spot.Item1;
        npcs[1].Y = npcs[0].Y + spot.Item2;
        foe.X = npcs[1].X + Npc.BodyWidth * 0.5f;
        foe.Y = npcs[1].Y + Npc.BodyHeight;
        npcs[0].Facing = spot.Item1 > 0 ? Facing.East : spot.Item1 < 0 ? Facing.West : spot.Item2 > 0 ? Facing.South : Facing.North;

        var brain = new ArenaBotBrain(seed: 2);
        brain.PerBotDifficulty["arena_bot_1"] = BotDifficulty.Neural;
        brain.PerBotDifficulty["arena_bot_2"] = BotDifficulty.Recruit;
        brain.ExternalBotIds.Add("arena_bot_1");
        var action = new ArenaNeuralAction(ArenaNeuralPolicy.MoveStop, ArenaNeuralPolicy.AimLockTarget, ArenaNeuralPolicy.CombatFire);
        brain.ExternalActionProvider = _ => action;
        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 4);
        var dummy = new Player(-99, -9999f, -9999f);
        var obs = new float[ArenaNeuralPolicy.ObsDim];

        float mag = 1f;
        for (int t = 0; t < 40 && mag >= 1f; t++)
        {
            StepWorld(brain, catalog, weapons, map, match, npcs, combat, dummy, 0.025f);
            Assert.True(brain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], me, obs));
            mag = obs[8];
        }
        Assert.True(mag is > 0f and < 1f,
            $"expected a partly used magazine, got {mag}; weapon {match.ActiveWeaponIdFor(me)} visible {obs[ArenaNeuralObsV2.Slot0VisibleIndex]} " +
            $"fireLegal {obs[ArenaNeuralObsV2.MaskCombatOffset + 1]} ready {obs[10]} dist {obs[ArenaNeuralObsV2.GlobalDim + 4] * 320f} spawnProt {me.SpawnProtection} me ({me.X},{me.Y}) foe ({foe.X},{foe.Y}) alive {foe.Alive} phase {match.Phase} npc0 ({npcs[0].X},{npcs[0].Y}) id0 {npcs[0].Id}");
        Assert.Equal(0f, obs[9]); // not reloading

        action = action with { Combat = ArenaNeuralPolicy.CombatSwap };
        StepWorld(brain, catalog, weapons, map, match, npcs, combat, dummy, 0.025f);
        action = action with { Combat = ArenaNeuralPolicy.CombatHoldFire };
        StepWorld(brain, catalog, weapons, map, match, npcs, combat, dummy, 0.025f);
        Assert.True(brain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], me, obs));
        Assert.Equal(mag, obs[29], 1e-4f); // the holstered weapon kept its rounds

        action = action with { Combat = ArenaNeuralPolicy.CombatSwap };
        StepWorld(brain, catalog, weapons, map, match, npcs, combat, dummy, 0.025f);
        action = action with { Combat = ArenaNeuralPolicy.CombatHoldFire };
        StepWorld(brain, catalog, weapons, map, match, npcs, combat, dummy, 0.025f);
        Assert.True(brain.BuildCurrentObs(map, match, catalog.Bots, weapons, npcs[0], me, obs));
        Assert.Equal(mag, obs[8], 1e-4f);
        Assert.Equal(0f, obs[10]); // drawing the weapon takes time
    }

    [Fact]
    public void MaskedActions_GetTheMaskedLogitAndAreNeverChosen()
    {
        var policy = RandomPolicy(5);
        var obs = new float[policy.ObsSize];
        for (int i = 0; i < obs.Length; i++)
            obs[i] = MathF.Sin(i * 0.31f) * 0.5f;
        obs.AsSpan(ArenaNeuralObsV2.MaskMoveOffset, ArenaNeuralObsV2.LegalCount).Fill(1f);
        obs[ArenaNeuralObsV2.MaskCombatOffset + ArenaNeuralPolicy.CombatFire] = 0f;
        obs[ArenaNeuralObsV2.MaskCombatOffset + ArenaNeuralPolicy.CombatSwap] = 0f;
        obs[ArenaNeuralObsV2.MaskMoveOffset + ArenaNeuralPolicy.MoveRetreat] = 0f;

        var h = new float[policy.Hidden];
        var move = new float[policy.MoveCount];
        var aim = new float[ArenaNeuralPolicy.AimActions];
        var combat = new float[ArenaNeuralPolicy.CombatActions];
        policy.Forward(obs, h, move, aim, combat);
        Assert.Equal(ArenaNeuralPolicy.MaskedLogit, combat[ArenaNeuralPolicy.CombatFire]);
        Assert.Equal(ArenaNeuralPolicy.MaskedLogit, move[ArenaNeuralPolicy.MoveRetreat]);

        var rng = new Random(9);
        for (int i = 0; i < 500; i++)
        {
            var act = policy.Act(obs, h, rng, temperature: 1.5f);
            Assert.NotEqual(ArenaNeuralPolicy.CombatFire, act.Combat);
            Assert.NotEqual(ArenaNeuralPolicy.CombatSwap, act.Combat);
            Assert.NotEqual(ArenaNeuralPolicy.MoveRetreat, act.Move);
        }
    }

    [Fact]
    public void EnemyTracker_RemembersSightingsFadesThemAndPrefersFreshNews()
    {
        var tracker = new ArenaEnemyTracker();
        var t = tracker.Get("b:foe");
        tracker.BeginTick(0.1f);
        ArenaEnemyTracker.See(t, 100f, 50f);
        tracker.BeginTick(0.1f);
        ArenaEnemyTracker.See(t, 110f, 50f);
        Assert.True(t.Visible && t.Known);
        Assert.InRange(t.VelX, 1f, 100f); // moving east

        tracker.BeginTick(2f);
        Assert.False(t.Visible);
        Assert.True(t.Known);
        Assert.Equal(2f, t.SinceSeen, 1e-3f);

        // An older sound does not overwrite a newer sighting; a newer one does.
        ArenaEnemyTracker.Hear(t, 0f, 0f, age: 3f);
        Assert.Equal(110f, t.X);
        ArenaEnemyTracker.Hear(t, 0f, 0f, age: 0.5f);
        Assert.Equal(0f, t.X);
        Assert.True(t.Heard);

        tracker.BeginTick(ArenaEnemyTracker.ForgetAfterSeconds);
        Assert.False(t.Known);
        Assert.Same(t, tracker.Find("B:FOE"));
    }
}
