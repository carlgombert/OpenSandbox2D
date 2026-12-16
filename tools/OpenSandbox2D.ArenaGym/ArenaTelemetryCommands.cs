using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Entities;
using OpenSandbox2D.World;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// Telemetry &amp; visualization capture commands for <see cref="Program"/>:
/// structured evaluation JSON, round-robin league Elo + payoff matrix, spatial map heatmaps
/// (occupancy + kills + deaths), and full neural-brain 2D match replays.
/// </summary>
public static class ArenaTelemetryCommands
{
    public static int RunEvalStructured(string repoRoot, string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Missing policy JSON path for --eval");
            return 1;
        }

        string policyPath = args[1];
        int episodes = ParseIntArg(args, "--episodes", 6);
        int seedBase = ParseIntArg(args, "--seed", 5000);
        float temp = ParseFloatArg(args, "--temp", 0.0f);
        string? jsonOut = ParseStringArg(args, "--json-out", null);

        var policy = ArenaNeuralPolicy.TryLoadFromFile(policyPath);
        if (policy is null)
        {
            Console.Error.WriteLine($"Failed to load neural policy: {policyPath}");
            return 2;
        }

        var sim = new ArenaHeadlessSim(repoRoot);
        Console.WriteLine($"=== Evaluating Neural Policy (gen={policy.Generation}, temp={temp:0.00}) ===");
        Console.WriteLine($"{"Suite",-34} | {"Win%",6} | {"Kills",6} | {"Deaths",6} | {"K/D",6} | {"DmgRatio",8}");
        Console.WriteLine(new string('-', 80));

        var suites = new (string Name, ArenaModeKind Mode, ArenaWeaponRule Rule, bool Hunter, BotDifficulty Opp, int Bots)[]
        {
            ("FFA vs Recruit", ArenaModeKind.FreeForAll, ArenaWeaponRule.Standard, false, BotDifficulty.Recruit, 4),
            ("FFA vs Regular", ArenaModeKind.FreeForAll, ArenaWeaponRule.Standard, false, BotDifficulty.Regular, 4),
            ("FFA vs Hardened", ArenaModeKind.FreeForAll, ArenaWeaponRule.Standard, false, BotDifficulty.Hardened, 4),
            ("FFA vs Veteran", ArenaModeKind.FreeForAll, ArenaWeaponRule.Standard, false, BotDifficulty.Veteran, 4),
            ("TDM vs Veteran", ArenaModeKind.TeamDeathmatch, ArenaWeaponRule.Standard, false, BotDifficulty.Veteran, 6),
            ("Gun Game vs Veteran", ArenaModeKind.GunGame, ArenaWeaponRule.Standard, false, BotDifficulty.Veteran, 4),
            ("Flashlight vs Veteran", ArenaModeKind.Flashlight, ArenaWeaponRule.Standard, false, BotDifficulty.Veteran, 4),
            ("Manhunt (Hunter) vs Veteran", ArenaModeKind.Manhunt, ArenaWeaponRule.Standard, true, BotDifficulty.Veteran, 5),
            ("Manhunt (Hunted) vs Veteran", ArenaModeKind.Manhunt, ArenaWeaponRule.Standard, false, BotDifficulty.Veteran, 5),
            ("SnipersOnly vs Veteran", ArenaModeKind.FreeForAll, ArenaWeaponRule.SnipersOnly, false, BotDifficulty.Veteran, 4),
            ("ShotgunsOnly vs Veteran", ArenaModeKind.FreeForAll, ArenaWeaponRule.ShotgunsOnly, false, BotDifficulty.Veteran, 4),
            ("Knives+Crossbow vs Veteran", ArenaModeKind.FreeForAll, ArenaWeaponRule.KnivesAndCrossbows, false, BotDifficulty.Veteran, 4),
            ("RpgMayhem vs Veteran", ArenaModeKind.FreeForAll, ArenaWeaponRule.RpgMayhem, false, BotDifficulty.Veteran, 4),
        };

        int totalWins = 0, totalEps = 0;
        int totalKills = 0, totalDeaths = 0;
        float totalDealt = 0f, totalTaken = 0f;
        var jsonSuites = new List<object>();

        for (int s = 0; s < suites.Length; s++)
        {
            var suite = suites[s];
            int wins = 0, kills = 0, deaths = 0;
            float dealt = 0f, taken = 0f;
            var moveHist = new int[ArenaNeuralPolicy.MoveActions];
            var aimHist = new int[ArenaNeuralPolicy.AimActions];
            var combatHist = new int[ArenaNeuralPolicy.CombatActions];
            var h = new float[ArenaNeuralPolicy.HiddenDim];
            var rng = new Random(seedBase + s * 97);

            for (int ep = 0; ep < episodes; ep++)
            {
                Array.Clear(h);
                sim.Reset(
                    seed: seedBase + s * 1000 + ep * 37,
                    mode: suite.Mode,
                    mapIdx: ep % sim.Maps.Length,
                    weaponRule: suite.Rule,
                    learnerIsHunter: suite.Hunter,
                    botCount: suite.Bots,
                    opponentDifficulty: suite.Opp,
                    opponentPolicy: null,
                    learnerPolicy: null,
                    externalLearner: true,
                    episodeSeconds: 75,
                    forcedWeaponIdx: -1,
                    neuralTemp: temp);

                while (!sim.IsDone)
                {
                    var act = policy.Act(sim.CurrentObs, h, rng, temp);
                    moveHist[act.Move]++;
                    aimHist[act.Aim]++;
                    combatHist[act.Combat]++;
                    var res = sim.StepExternal(act);
                    if (res.Respawned)
                        Array.Clear(h);
                }

                if (sim.LearnerWon) wins++;
                kills += sim.LearnerKills;
                deaths += sim.LearnerDeaths;
                dealt += sim.LearnerDmgDealt;
                taken += sim.LearnerDmgTaken;
            }

            float winPct = 100f * wins / episodes;
            float avgK = (float)kills / episodes;
            float avgD = (float)deaths / episodes;
            float kd = deaths == 0 ? kills : (float)kills / deaths;
            float dmgRatio = taken < 1f ? dealt : dealt / taken;
            Console.WriteLine($"{suite.Name,-34} | {winPct,5:0.0}% | {avgK,6:0.00} | {avgD,6:0.00} | {kd,6:0.00} | {dmgRatio,8:0.00}");

            jsonSuites.Add(new
            {
                name = suite.Name,
                mode = suite.Mode.ToString(),
                rule = suite.Rule.ToString(),
                hunter = suite.Hunter,
                oppDiff = suite.Opp.ToString(),
                winPct = MathF.Round(winPct, 2),
                avgKills = MathF.Round(avgK, 2),
                avgDeaths = MathF.Round(avgD, 2),
                kd = MathF.Round(kd, 2),
                dmgRatio = MathF.Round(dmgRatio, 2),
                moveHist,
                aimHist,
                combatHist
            });

            totalWins += wins;
            totalEps += episodes;
            totalKills += kills;
            totalDeaths += deaths;
            totalDealt += dealt;
            totalTaken += taken;
        }

        Console.WriteLine(new string('-', 80));
        float oWin = 100f * totalWins / Math.Max(1, totalEps);
        float oKd = totalDeaths == 0 ? totalKills : (float)totalKills / totalDeaths;
        float oDmg = totalTaken < 1f ? totalDealt : totalDealt / totalTaken;
        Console.WriteLine($"{"OVERALL",-34} | {oWin,5:0.0}% | {(float)totalKills / totalEps,6:0.00} | {(float)totalDeaths / totalEps,6:0.00} | {oKd,6:0.00} | {oDmg,8:0.00}");

        if (!string.IsNullOrEmpty(jsonOut))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(jsonOut));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var payload = new
            {
                generation = policy.Generation,
                notes = policy.Notes,
                temp,
                episodesPerSuite = episodes,
                overall = new
                {
                    winPct = MathF.Round(oWin, 2),
                    avgKills = MathF.Round((float)totalKills / totalEps, 2),
                    avgDeaths = MathF.Round((float)totalDeaths / totalEps, 2),
                    kd = MathF.Round(oKd, 2),
                    dmgRatio = MathF.Round(oDmg, 2)
                },
                suites = jsonSuites
            };
            File.WriteAllText(jsonOut, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = false }));
        }

        return 0;
    }

    /// <summary>
    /// Round-robin tournament across scripted anchors + neural generations producing a
    /// pairwise win-rate &amp; K/D payoff matrix and Bradley-Terry Elo ratings.
    /// Format for --contenders: "Label=scripted:0,Label2=path/to/gen.json,..."
    /// </summary>
    public static int RunLeague(string repoRoot, string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Missing output JSON path for --league");
            return 1;
        }
        string outPath = args[1];
        string contendersRaw = ParseStringArg(args, "--contenders", "") ?? "";
        int episodesPerPair = ParseIntArg(args, "--episodes", 4);
        int seedBase = ParseIntArg(args, "--seed", 9000);

        var contenders = new List<(string Name, bool IsNeural, BotDifficulty Diff, ArenaNeuralPolicy? Policy)>();
        foreach (var entry in contendersRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int eq = entry.IndexOf('=');
            if (eq <= 0) continue;
            string label = entry[..eq].Trim();
            string spec = entry[(eq + 1)..].Trim();
            if (spec.StartsWith("scripted:", StringComparison.OrdinalIgnoreCase))
            {
                int d = int.Parse(spec["scripted:".Length..], CultureInfo.InvariantCulture);
                contenders.Add((label, false, (BotDifficulty)Math.Clamp(d, 0, 3), null));
            }
            else
            {
                var pol = ArenaNeuralPolicy.TryLoadFromFile(spec);
                if (pol is null)
                {
                    Console.Error.WriteLine($"Skipping missing league policy: {spec}");
                    continue;
                }
                contenders.Add((label, true, BotDifficulty.Neural, pol));
            }
        }

        int n = contenders.Count;
        var winMatrix = new float[n][];
        var kdMatrix = new float[n][];
        for (int i = 0; i < n; i++)
        {
            winMatrix[i] = new float[n];
            kdMatrix[i] = new float[n];
        }

        var sim = new ArenaHeadlessSim(repoRoot);
        var modes = new[] { ArenaModeKind.FreeForAll, ArenaModeKind.Flashlight, ArenaModeKind.TeamDeathmatch, ArenaModeKind.GunGame };

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (i == j)
                {
                    winMatrix[i][j] = 50f;
                    kdMatrix[i][j] = 1.0f;
                    continue;
                }

                var row = contenders[i];
                var col = contenders[j];
                int wins = 0, kills = 0, deaths = 0;

                for (int ep = 0; ep < episodesPerPair; ep++)
                {
                    var mode = modes[ep % modes.Length];
                    int bots = mode == ArenaModeKind.TeamDeathmatch ? 6 : 4;
                    sim.Reset(
                        seed: seedBase + i * 503 + j * 97 + ep * 19,
                        mode: mode,
                        mapIdx: ep % sim.Maps.Length,
                        weaponRule: ArenaWeaponRule.Standard,
                        learnerIsHunter: false,
                        botCount: bots,
                        opponentDifficulty: col.IsNeural ? BotDifficulty.Veteran : col.Diff,
                        opponentPolicy: col.Policy,
                        learnerPolicy: row.Policy,
                        externalLearner: false,
                        episodeSeconds: 55,
                        forcedWeaponIdx: -1,
                        neuralTemp: 0.25f);

                    if (!row.IsNeural)
                        sim.Brain.PerBotDifficulty[ArenaHeadlessSim.LearnerBotId] = row.Diff;

                    while (sim.StepAutonomous()) { }
                    if (sim.LearnerWon) wins++;
                    kills += sim.LearnerKills;
                    deaths += sim.LearnerDeaths;
                }

                winMatrix[i][j] = MathF.Round(100f * wins / episodesPerPair, 1);
                kdMatrix[i][j] = MathF.Round(deaths == 0 ? kills : (float)kills / deaths, 2);
            }
        }

        // Compute Elo ratings from pairwise win rates (anchored at first contender = 1000)
        var elo = new double[n];
        Array.Fill(elo, 1200.0);
        for (int iter = 0; iter < 80; iter++)
        {
            var next = (double[])elo.Clone();
            for (int i = 0; i < n; i++)
            {
                double delta = 0.0;
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    // Symmetrize head-to-head score using win rate + K/D signal
                    double sWin = winMatrix[i][j] / 100.0;
                    double sOpp = winMatrix[j][i] / 100.0;
                    double actual = (sWin + (1.0 - sOpp)) * 0.5;
                    double expected = 1.0 / (1.0 + Math.Pow(10.0, (elo[j] - elo[i]) / 400.0));
                    delta += 24.0 * (actual - expected);
                }
                next[i] = elo[i] + delta / Math.Max(1, n - 1);
            }
            elo = next;
        }
        double offset = n > 0 ? 1000.0 - elo[0] : 0.0;
        var finalElo = elo.Select(e => Math.Round(e + offset, 1)).ToArray();

        var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var payload = new
        {
            contenders = contenders.Select((c, idx) => new { name = c.Name, isNeural = c.IsNeural, elo = finalElo[idx] }).ToArray(),
            winMatrix,
            kdMatrix,
            episodesPerPair
        };
        File.WriteAllText(outPath, JsonSerializer.Serialize(payload));
        Console.WriteLine($"League tournament complete ({n} contenders, {episodesPerPair} eps/pair) -> {outPath}");
        for (int i = 0; i < n; i++)
            Console.WriteLine($"  {contenders[i].Name,-18} Elo={finalElo[i],6:0.0}");
        return 0;
    }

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
                    episodeSeconds: 65,
                    neuralTemp: 0.25f);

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
    /// Records a compact 20 Hz interactive match replay with full neural brain internals
    /// (12 radial wall-sensor rays, Move/Aim/Combat softmax probabilities, chosen actions,
    /// 128-neuron GRU hidden activations, and full obs for Python Critic V(s) scoring).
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
        if (policy is null)
        {
            Console.Error.WriteLine($"Failed to load policy: {policyPath}");
            return 2;
        }
        ArenaNeuralPolicy? oppPolicy = string.IsNullOrWhiteSpace(oppPolicyPath) ? null : ArenaNeuralPolicy.TryLoadFromFile(oppPolicyPath);

        var mode = (ArenaModeKind)Math.Clamp(modeInt, 0, 4);
        int bots = mode == ArenaModeKind.Manhunt ? 5 : mode == ArenaModeKind.TeamDeathmatch ? 6 : 4;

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
            episodeSeconds: seconds,
            neuralTemp: 0.20f);

        var map = sim.CurrentMap;
        var h = new float[ArenaNeuralPolicy.HiddenDim];
        var moveLogits = new float[ArenaNeuralPolicy.MoveActions];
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
        int maxFrames = seconds * 20;

        for (int f = 0; f < maxFrames && !sim.IsDone; f++)
        {
            var obs = sim.CurrentObs.ToArray();
            policy.Forward(obs, h, moveLogits, aimLogits, combatLogits);
            float[] mProbs = Softmax(moveLogits, 0.25f);
            float[] aProbs = Softmax(aimLogits, 0.25f);
            float[] cProbs = Softmax(combatLogits, 0.25f);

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
            for (int r = 0; r < 12; r++) rays12[r] = MathF.Round(obs[27 + r], 3);

            var hQuant = new int[ArenaNeuralPolicy.HiddenDim];
            for (int i = 0; i < h.Length; i++)
                hQuant[i] = Math.Clamp((int)MathF.Round(h[i] * 100f), -100, 100);

            frames.Add(new
            {
                t = MathF.Round(f * 0.05f, 2),
                bots = botsFrame,
                shots,
                kills,
                rays = rays12,
                flags = new[]
                {
                    obs[26] > 0.5f ? 1 : 0, // usesConeVision
                    obs[44] > 0.5f ? 1 : 0, // hasVisibleEnemy
                    obs[43] > 0.5f ? 1 : 0, // inCover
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
                obs = obs.Select(v => MathF.Round(v, 3)).ToArray()
            });

            if (res.Respawned)
                Array.Clear(h);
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

    private static float ParseFloatArg(string[] args, string flag, float fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == flag && float.TryParse(args[i + 1], CultureInfo.InvariantCulture, out float v)) return v;
        return fallback;
    }

    private static string? ParseStringArg(string[] args, string flag, string? fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == flag) return args[i + 1];
        return fallback;
    }
}
