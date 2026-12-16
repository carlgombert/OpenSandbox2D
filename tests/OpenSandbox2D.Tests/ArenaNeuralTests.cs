using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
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
        var policy = ArenaNeuralPolicy.TryLoadFromFile(Path.Combine(RepoRoot(), "content", "data", "arena_neural_policy.json"));
        Assert.NotNull(policy);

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
}
