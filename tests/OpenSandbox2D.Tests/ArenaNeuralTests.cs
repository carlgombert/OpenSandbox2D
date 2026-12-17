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
            MapLoader.LoadFromFile(Path.Combine(root, "content", "maps", mapId + ".json")));
    }

    /// <summary>Deterministic small random weights: exercises the full forward pass without the shipped file.</summary>
    private static ArenaNeuralPolicy RandomPolicy(int seed)
    {
        var rng = new Random(seed);
        float[] R(int n, float scale)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = ((float)rng.NextDouble() * 2f - 1f) * scale;
            return a;
        }
        const int H = ArenaNeuralPolicy.HiddenDim;
        return new ArenaNeuralPolicy(1, 1, "test",
            R(H * ArenaNeuralPolicy.ObsDim, 0.2f), R(H, 0.1f),
            R(3 * H * H, 0.1f), R(3 * H, 0.1f),
            R(3 * H * H, 0.1f), R(3 * H, 0.1f),
            R(ArenaNeuralPolicy.MoveActions * H, 0.3f), R(ArenaNeuralPolicy.MoveActions, 0.1f),
            R(ArenaNeuralPolicy.AimActions * H, 0.3f), R(ArenaNeuralPolicy.AimActions, 0.1f),
            R(ArenaNeuralPolicy.CombatActions * H, 0.3f), R(ArenaNeuralPolicy.CombatActions, 0.1f));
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

        var obs = new float[ArenaNeuralPolicy.ObsDim];
        for (int i = 0; i < obs.Length; i++)
            obs[i] = MathF.Sin(i * 0.27f) * 0.5f;

        var h = new float[ArenaNeuralPolicy.HiddenDim];
        var moveLogits = new float[ArenaNeuralPolicy.MoveActions];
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
            Assert.InRange(det.Move, 0, ArenaNeuralPolicy.MoveActions - 1);
            Assert.InRange(det.Aim, 0, ArenaNeuralPolicy.AimActions - 1);
            Assert.InRange(det.Combat, 0, ArenaNeuralPolicy.CombatActions - 1);

            var samp = policy.Act(obs, h, rng: rng, temperature: 0.40f);
            Assert.InRange(samp.Move, 0, ArenaNeuralPolicy.MoveActions - 1);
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
        Assert.Equal(mode == ArenaModeKind.Flashlight ? 1f : 0f, obs[23]);
        Assert.Equal(mode == ArenaModeKind.Manhunt ? 1f : 0f, obs[24]);
        Assert.Equal(mode == ArenaModeKind.Manhunt && firstBotIsHunter ? 1f : 0f, obs[25]);
        bool expectCone = mode == ArenaModeKind.Flashlight || (mode == ArenaModeKind.Manhunt && !firstBotIsHunter);
        Assert.Equal(expectCone ? 1f : 0f, obs[26]);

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
        Assert.Equal(1f, obs[44]);

        weapons.TryGetValue(match.ActiveWeaponIdFor(foe), out var foeWeapon);
        int cls = ArenaNeuralObs.WeaponClassIndex(foeWeapon);
        for (int i = 0; i < ArenaNeuralObs.WeaponClassCount; i++)
            Assert.Equal(i == cls ? 1f : 0f, obs[ArenaNeuralObs.PrimaryEnemyWeaponOffset + i]);
        for (int i = 0; i < ArenaNeuralObs.WeaponClassCount; i++)
            Assert.Equal(0f, obs[ArenaNeuralObs.SecondaryEnemyWeaponOffset + i]);
    }

    [Theory]
    [InlineData(ArenaModeKind.FreeForAll, "arena_killhouse")]
    [InlineData(ArenaModeKind.Flashlight, "arena_yard")]
    [InlineData(ArenaModeKind.TeamDeathmatch, "arena_pitch")]
    public void BuildCurrentObs_PredictsExactlyWhatLiveInferenceSees(ArenaModeKind mode, string mapId)
    {
        var (catalog, weapons, combatCfg, map) = LoadFixture(mapId);
        var (match, npcs) = StartMatch(catalog, weapons, map, mode, mode == ArenaModeKind.TeamDeathmatch ? 4 : 4, seed: 21);
        var brain = new ArenaBotBrain(seed: 4) { NeuralPolicy = RandomPolicy(11), NeuralTemperature = 0.4f };
        foreach (var npc in npcs)
            brain.PerBotDifficulty[npc.Id] = BotDifficulty.Neural;

        var combat = new CombatSystem(combatCfg, weapons, (tx, ty) => map.IsBlocked(tx, ty), seed: 9);
        var dummy = new Player(-99, -9999f, -9999f);
        const float dt = 0.05f; // one decision per tick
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
                if (obs[44] > 0.5f) seen++;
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
}
