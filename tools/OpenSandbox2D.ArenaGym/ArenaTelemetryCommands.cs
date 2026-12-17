using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Entities;
using OpenSandbox2D.World;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// Telemetry capture commands for <see cref="Program"/>: spatial map heatmaps (occupancy, kills, deaths)
/// and neural-brain 2D match replays. Win rates and ratings come from <see cref="ArenaMatchRunner"/>.
/// </summary>
public static class ArenaTelemetryCommands
{
    /// <summary>Replays sample at the in-game temperature so they show deployed behaviour.</summary>
    private const float ReplayTemperature = 0.40f;

    /// <summary>
    /// Captures spatial occupancy heatmaps + kill/death scatter coordinates across all 3 Arena maps
    /// for a given neural policy snapshot.
    /// </summary>
    public static int RunHeatmap(string repoRoot, string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: --heatmap <policy.json> <out.json> [--episodes N] [--seed S]");
            return 1;
        }
        string policyPath = args[1];
        string outPath = args[2];
        int episodesPerMap = ParseIntArg(args, "--episodes", 4);
        int seedBase = ParseIntArg(args, "--seed", 7000);

        var policy = ArenaNeuralPolicy.TryLoadFromFile(policyPath);
        if (policy is null)
        {
            Console.Error.WriteLine($"Failed to load policy: {policyPath}");
            return 2;
        }

        var sim = new ArenaHeadlessSim(repoRoot) { RecordFrameEvents = true };
        var mapReports = new List<object>();

        for (int m = 0; m < sim.Maps.Length; m++)
        {
            var map = sim.Maps[m];
            int w = map.Width;
            int h = map.Height;
            var occ = new int[w * h];
            var kills = new List<float[]>();
            var deaths = new List<float[]>();

            for (int ep = 0; ep < episodesPerMap; ep++)
            {
                var mode = ep % 3 == 0 ? ArenaModeKind.FreeForAll : ep % 3 == 1 ? ArenaModeKind.Flashlight : ArenaModeKind.TeamDeathmatch;
                sim.Reset(
                    seed: seedBase + m * 100 + ep * 23,
                    mode: mode,
                    mapIdx: m,
                    weaponRule: ArenaWeaponRule.Standard,
                    learnerIsHunter: false,
                    botCount: mode == ArenaModeKind.TeamDeathmatch ? 6 : 4,
                    opponentDifficulty: BotDifficulty.Veteran,
                    opponentPolicy: null,
                    learnerPolicy: policy,
                    externalLearner: false,
                    matchSeconds: 60,
                    neuralTemp: 0.40f);

                while (sim.StepAutonomous())
                {
                    var learner = sim.Match.FindBot(ArenaHeadlessSim.LearnerBotId);
                    if (learner is { Alive: true })
                    {
                        int tx = Math.Clamp((int)(learner.X / map.TileSize), 0, w - 1);
                        int ty = Math.Clamp((int)(learner.Y / map.TileSize), 0, h - 1);
                        occ[ty * w + tx]++;
                    }

                    foreach (var k in sim.FrameKills)
                    {
                        if (string.Equals(k.KillerId, ArenaHeadlessSim.LearnerBotId, StringComparison.OrdinalIgnoreCase))
                            kills.Add(new[] { MathF.Round(k.X / map.TileSize, 2), MathF.Round(k.Y / map.TileSize, 2) });
                        if (string.Equals(k.VictimId, ArenaHeadlessSim.LearnerBotId, StringComparison.OrdinalIgnoreCase))
                            deaths.Add(new[] { MathF.Round(k.X / map.TileSize, 2), MathF.Round(k.Y / map.TileSize, 2) });
                    }
                }
            }

            mapReports.Add(new
            {
                mapId = sim.Catalog.Maps[m].Id,
                mapName = sim.Catalog.Maps[m].NameEn,
                width = w,
                height = h,
                tileSize = map.TileSize,
                walls = EncodeWalls(map),
                occupancy = occ,
                kills,
                deaths
            });
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(outPath, JsonSerializer.Serialize(new
        {
            generation = policy.Generation,
            maps = mapReports
        }));
        Console.WriteLine($"Captured spatial heatmaps across {sim.Maps.Length} maps (gen={policy.Generation}) -> {outPath}");
        return 0;
    }

    /// <summary>
    /// Records a compact interactive match replay, one frame per decision, with full neural brain internals
    /// (12 radial wall-sensor rays, Move/Aim/Combat softmax probabilities, chosen actions,
    /// GRU hidden activations, and full obs for Python Critic V(s) scoring). Layout-2 policies only.
    /// </summary>
    public static int RunReplay(string repoRoot, string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: --replay <policy.json> <out.json> [--mode M] [--map IDX] [--hunter 0|1] [--opp-policy path] [--seconds 30] [--seed S]");
            return 1;
        }
        string policyPath = args[1];
        string outPath = args[2];
        int modeInt = ParseIntArg(args, "--mode", (int)ArenaModeKind.FreeForAll);
        int mapIdx = ParseIntArg(args, "--map", 1); // arena_killhouse default (great CQB!)
        bool isHunter = ParseIntArg(args, "--hunter", 0) != 0;
        int seconds = ParseIntArg(args, "--seconds", 30);
        int seed = ParseIntArg(args, "--seed", 4242);
        string? oppPolicyPath = ParseStringArg(args, "--opp-policy", null);
        string title = ParseStringArg(args, "--title", "") ?? "";

        var policy = ArenaNeuralPolicy.TryLoadFromFile(policyPath);
        if (policy is null || policy.Layout != ArenaBotBrain.ExternalLayout)
        {
            Console.Error.WriteLine($"Failed to load a layout-{ArenaBotBrain.ExternalLayout} policy: {policyPath}");
            return 2;
        }
        ArenaNeuralPolicy? oppPolicy = string.IsNullOrWhiteSpace(oppPolicyPath) ? null : ArenaNeuralPolicy.TryLoadFromFile(oppPolicyPath);

        var mode = (ArenaModeKind)Math.Clamp(modeInt, 0, 4);
        int bots = mode == ArenaModeKind.Manhunt ? 2 : mode == ArenaModeKind.TeamDeathmatch ? 6 : 4;

        var sim = new ArenaHeadlessSim(repoRoot) { RecordFrameEvents = true };
        sim.Reset(
            seed: seed,
            mode: mode,
            mapIdx: mapIdx,
            weaponRule: ArenaWeaponRule.Standard,
            learnerIsHunter: isHunter,
            botCount: bots,
            opponentDifficulty: BotDifficulty.Veteran,
            opponentPolicy: oppPolicy,
            learnerPolicy: null,
            externalLearner: true,
            matchSeconds: 60,
            neuralTemp: 0.40f);

        var map = sim.CurrentMap;
        var h = new float[policy.Hidden];
        var moveLogits = new float[policy.MoveCount];
        var aimLogits = new float[ArenaNeuralPolicy.AimActions];
        var combatLogits = new float[ArenaNeuralPolicy.CombatActions];
        var rng = new Random(seed + 13);

        var botIndexById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var botMeta = new List<object>();
        for (int i = 0; i < sim.BotNpcs.Count; i++)
        {
            var npc = sim.BotNpcs[i];
            var c = sim.Match.FindBot(npc.Id)!;
            botIndexById[npc.Id] = i;
            botMeta.Add(new
            {
                id = npc.Id,
                name = c.Name,
                team = (int)c.Team,
                isLearner = string.Equals(npc.Id, ArenaHeadlessSim.LearnerBotId, StringComparison.OrdinalIgnoreCase),
                isHunter = c.IsManhuntHunter
            });
        }

        var frames = new List<object>();
        int maxFrames = (int)(seconds / ArenaHeadlessSim.DecisionDt);

        for (int f = 0; f < maxFrames && !sim.IsDone; f++)
        {
            var obs = sim.CurrentObs.ToArray();
            var priv = sim.CurrentPrivileged.ToArray();
            policy.Forward(obs, h, moveLogits, aimLogits, combatLogits);
            float[] mProbs = Softmax(moveLogits, ReplayTemperature);
            float[] aProbs = Softmax(aimLogits, ReplayTemperature);
            float[] cProbs = Softmax(combatLogits, ReplayTemperature);

            int mAct = SampleProbs(mProbs, rng);
            int aAct = SampleProbs(aProbs, rng);
            int cAct = SampleProbs(cProbs, rng);
            var act = new ArenaNeuralAction(mAct, aAct, cAct);

            var res = sim.StepExternal(act);

            // Capture snapshot of all bots
            var botsFrame = new List<object>(sim.BotNpcs.Count);
            for (int i = 0; i < sim.BotNpcs.Count; i++)
            {
                var npc = sim.BotNpcs[i];
                var c = sim.Match.FindBot(npc.Id)!;
                botsFrame.Add(new object[]
                {
                    MathF.Round(c.X, 1),
                    MathF.Round(c.Y, 1),
                    MathF.Round(c.AimAngle, 2),
                    c.Alive ? 1 : 0,
                    c.Health,
                    c.MaxHealth,
                    c.ArmorHp,
                    sim.Match.ActiveWeaponIdFor(c)
                });
            }

            var shots = sim.FrameShots.Select(s => new object[]
            {
                botIndexById.GetValueOrDefault(s.ShooterId, -1),
                MathF.Round(s.X, 1),
                MathF.Round(s.Y, 1),
                MathF.Round(s.AimAngle, 2),
                s.WeaponId
            }).ToArray();

            var kills = sim.FrameKills.Select(k => new object[]
            {
                botIndexById.GetValueOrDefault(k.KillerId, -1),
                botIndexById.GetValueOrDefault(k.VictimId, -1),
                MathF.Round(k.X, 1),
                MathF.Round(k.Y, 1),
                k.WeaponId
            }).ToArray();

            var rays12 = new float[12];
            for (int r = 0; r < 12; r++) rays12[r] = MathF.Round(obs[47 + r], 3);

            var hQuant = new int[policy.Hidden];
            for (int i = 0; i < h.Length; i++)
                hQuant[i] = Math.Clamp((int)MathF.Round(h[i] * 100f), -100, 100);

            frames.Add(new
            {
                t = MathF.Round(f * ArenaHeadlessSim.DecisionDt, 2),
                bots = botsFrame,
                shots,
                kills,
                rays = rays12,
                flags = new[]
                {
                    obs[39] > 0.5f ? 1 : 0, // usesConeVision
                    obs[ArenaNeuralObsV2.Slot0VisibleIndex] > 0.5f ? 1 : 0, // hasVisibleEnemy
                    obs[63] > 0.5f ? 1 : 0, // inCover
                    obs[7] > 0.1f ? 1 : 0,  // tookDamage
                    obs[9] > 0.5f ? 1 : 0,  // reloading
                    (int)MathF.Round(obs[8] * 100f) // magPct
                },
                act = new[] { mAct, aAct, cAct },
                moveP = mProbs.Select(p => MathF.Round(p, 3)).ToArray(),
                aimP = aProbs.Select(p => MathF.Round(p, 3)).ToArray(),
                combatP = cProbs.Select(p => MathF.Round(p, 3)).ToArray(),
                h = hQuant,
                rew = MathF.Round(res.Reward, 3),
                score = new[] { sim.LearnerKills, sim.LearnerDeaths },
                resp = res.Respawned ? 1 : 0,
                obs = obs.Select(v => MathF.Round(v, 4)).ToArray(),
                priv = priv.Select(v => MathF.Round(v, 4)).ToArray()
            });

            // Layout-2 memory lasts the whole match (it is not cleared on respawn).
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(outPath, JsonSerializer.Serialize(new
        {
            title = string.IsNullOrEmpty(title) ? $"{mode} ({map.Id})" : title,
            generation = policy.Generation,
            mode = mode.ToString(),
            isFlashlight = mode == ArenaModeKind.Flashlight,
            isManhunt = mode == ArenaModeKind.Manhunt,
            learnerIsHunter = isHunter,
            mapId = map.Id,
            width = map.Width,
            height = map.Height,
            tileSize = map.TileSize,
            walls = EncodeWalls(map),
            bots = botMeta,
            kills = sim.LearnerKills,
            deaths = sim.LearnerDeaths,
            won = sim.LearnerWon,
            frames
        }));
        Console.WriteLine($"Recorded replay ({frames.Count} frames, {sim.LearnerKills}K/{sim.LearnerDeaths}D) -> {outPath}");
        return 0;
    }

    private static string EncodeWalls(TileMap map)
    {
        var sb = new StringBuilder(map.Width * map.Height);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                sb.Append(map.IsBlocked(x, y) ? '1' : '0');
        return sb.ToString();
    }

    private static float[] Softmax(float[] logits, float temp)
    {
        float invT = 1f / MathF.Max(0.05f, temp);
        float max = logits[0];
        for (int i = 1; i < logits.Length; i++)
            if (logits[i] > max) max = logits[i];
        var probs = new float[logits.Length];
        float sum = 0f;
        for (int i = 0; i < logits.Length; i++)
        {
            float e = MathF.Exp(Math.Clamp((logits[i] - max) * invT, -20f, 0f));
            probs[i] = e;
            sum += e;
        }
        for (int i = 0; i < probs.Length; i++) probs[i] /= MathF.Max(1e-8f, sum);
        return probs;
    }

    private static int SampleProbs(float[] probs, Random rng)
    {
        float roll = (float)rng.NextDouble();
        float acc = 0f;
        for (int i = 0; i < probs.Length; i++)
        {
            acc += probs[i];
            if (roll <= acc) return i;
        }
        return probs.Length - 1;
    }

    private static int ParseIntArg(string[] args, string flag, int fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == flag && int.TryParse(args[i + 1], out int v)) return v;
        return fallback;
    }

    private static string? ParseStringArg(string[] args, string flag, string? fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == flag) return args[i + 1];
        return fallback;
    }
}
