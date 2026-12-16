using System.Globalization;
using System.Text;
using OpenSandbox2D.Arena;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// CLI entrypoint for the headless OpenSandbox2D Arena RL Gym, Behavioral Cloning collector,
/// evaluator, and PyTorch↔C# numerical parity verifier.
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        string repoRoot = ArenaHeadlessSim.FindRepoRoot();
        string cmd = args[0];

        return cmd switch
        {
            "--gym" => RunGymServer(repoRoot),
            "--collect-bc" => RunCollectBc(repoRoot, args),
            "--eval" => ArenaTelemetryCommands.RunEvalStructured(repoRoot, args),
            "--league" => ArenaTelemetryCommands.RunLeague(repoRoot, args),
            "--heatmap" => ArenaTelemetryCommands.RunHeatmap(repoRoot, args),
            "--replay" => ArenaTelemetryCommands.RunReplay(repoRoot, args),
            "--verify-parity" => RunVerifyParity(args),
            "--list-weapons" => RunListWeapons(repoRoot),
            _ => InvalidCommand(cmd)
        };
    }

    private static int InvalidCommand(string cmd)
    {
        Console.Error.WriteLine($"Unknown command: {cmd}");
        PrintUsage();
        return 1;
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("OpenSandbox2D.ArenaGym usage:");
        Console.Error.WriteLine("  --gym                                       Binary stdio RL environment worker");
        Console.Error.WriteLine("  --collect-bc <out.bin> [--episodes N] [--seed S]");
        Console.Error.WriteLine("  --eval <policy.json> [--episodes N] [--temp T] [--seed S] [--json-out f]");
        Console.Error.WriteLine("  --league <out.json> --contenders <spec> [--episodes N]");
        Console.Error.WriteLine("  --heatmap <policy.json> <out.json> [--episodes N]");
        Console.Error.WriteLine("  --replay <policy.json> <out.json> [--mode M] [--map I] [--hunter 0|1]");
        Console.Error.WriteLine("  --verify-parity <policy.json>               Print deterministic forward logits");
        Console.Error.WriteLine("  --list-weapons                              List trainable Arena weapon ids");
    }

    private static int RunListWeapons(string repoRoot)
    {
        var sim = new ArenaHeadlessSim(repoRoot);
        for (int i = 0; i < sim.AllTrainableWeapons.Length; i++)
            Console.WriteLine($"{i}:{sim.AllTrainableWeapons[i]}");
        return 0;
    }

    /// <summary>
    /// High-throughput binary stdio protocol for Python vectorized PPO + PFSP self-play.
    /// Ops:
    ///   0 = QUIT
    ///   1 = RESET(seed, mode, mapIdx, weaponRule, learnerIsHunter, botCount, oppDiff, oppPolicySlot, epSecs, forcedWeaponIdx) -> float[72]
    ///   2 = STEP(move, aim, combat) -> float[72] obs, float reward, byte done, byte respawned, int kills, int deaths, float dmgDealt, float dmgTaken, byte won
    ///   3 = LOAD_POLICY(slot, pathLen, utf8Bytes) -> byte ok
    /// </summary>
    private static int RunGymServer(string repoRoot)
    {
        var sim = new ArenaHeadlessSim(repoRoot);
        var policyCache = new Dictionary<int, ArenaNeuralPolicy>();

        using var input = new BinaryReader(Console.OpenStandardInput(), Encoding.UTF8, leaveOpen: true);
        using var output = new BinaryWriter(Console.OpenStandardOutput(), Encoding.UTF8, leaveOpen: true);

        while (true)
        {
            int op;
            try
            {
                op = input.ReadByte();
            }
            catch (EndOfStreamException)
            {
                break;
            }

            if (op == 0)
                break;

            if (op == 1) // RESET
            {
                int seed = input.ReadInt32();
                var mode = (ArenaModeKind)Math.Clamp(input.ReadInt32(), 0, 4);
                int mapIdx = input.ReadInt32();
                var rule = (ArenaWeaponRule)Math.Clamp(input.ReadInt32(), 0, 5);
                bool learnerIsHunter = input.ReadInt32() != 0;
                int botCount = input.ReadInt32();
                var oppDiff = (BotDifficulty)Math.Clamp(input.ReadInt32(), 0, 3);
                int oppPolicySlot = input.ReadInt32();
                int epSecs = input.ReadInt32();
                int forcedWeaponIdx = input.ReadInt32();

                policyCache.TryGetValue(oppPolicySlot, out var oppPol);
                var obs = sim.Reset(
                    seed: seed,
                    mode: mode,
                    mapIdx: mapIdx,
                    weaponRule: rule,
                    learnerIsHunter: learnerIsHunter,
                    botCount: botCount,
                    opponentDifficulty: oppDiff,
                    opponentPolicy: oppPol,
                    externalLearner: true,
                    episodeSeconds: epSecs,
                    forcedWeaponIdx: forcedWeaponIdx,
                    neuralTemp: 0.35f);

                for (int i = 0; i < ArenaNeuralPolicy.ObsDim; i++)
                    output.Write(obs[i]);
                output.Flush();
            }
            else if (op == 2) // STEP
            {
                int move = input.ReadInt32();
                int aim = input.ReadInt32();
                int combat = input.ReadInt32();

                var res = sim.StepExternal(new ArenaNeuralAction(move, aim, combat));
                var obs = sim.CurrentObs;
                for (int i = 0; i < ArenaNeuralPolicy.ObsDim; i++)
                    output.Write(obs[i]);
                output.Write(res.Reward);
                output.Write((byte)(res.Done ? 1 : 0));
                output.Write((byte)(res.Respawned ? 1 : 0));
                output.Write(res.Kills);
                output.Write(res.Deaths);
                output.Write(res.DmgDealt);
                output.Write(res.DmgTaken);
                output.Write((byte)(res.Won ? 1 : 0));
                output.Flush();
            }
            else if (op == 3) // LOAD_POLICY
            {
                int slot = input.ReadInt32();
                int pathLen = input.ReadInt32();
                byte[] pathBytes = input.ReadBytes(pathLen);
                string path = Encoding.UTF8.GetString(pathBytes);
                var pol = ArenaNeuralPolicy.TryLoadFromFile(path);
                if (pol is not null)
                {
                    policyCache[slot] = pol;
                    output.Write((byte)1);
                }
                else
                {
                    output.Write((byte)0);
                }
                output.Flush();
            }
            else
            {
                Console.Error.WriteLine($"Unknown gym op: {op}");
                return 2;
            }
        }

        return 0;
    }

    /// <summary>
    /// Stage 1 Behavioral Cloning collector: runs scripted Veteran bots across all modes
    /// (TDM, FFA, GunGame, Flashlight, Manhunt Hunter &amp; Hunted), all weapon rules, individual
    /// weapon sweeps, and all 3 Arena maps, saving per-bot-life recurrent sequences to binary.
    ///
    /// Binary format:
    ///   Header: int32 magic(0x46544243 'FTBC'), int32 obsDim(72), int32 seqCount
    ///   Per sequence:
    ///     int32 length
    ///     float32[length * 72] obs
    ///     uint8[length] move
    ///     uint8[length] aim
    ///     uint8[length] combat
    /// </summary>
    private static int RunCollectBc(string repoRoot, string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Missing output path for --collect-bc");
            return 1;
        }

        string outPath = args[1];
        int episodes = ParseIntArg(args, "--episodes", 60);
        int seedBase = ParseIntArg(args, "--seed", 1000);
        int epSeconds = ParseIntArg(args, "--seconds", 45);

        var sim = new ArenaHeadlessSim(repoRoot);
        var sequences = new List<(List<float> Obs, List<byte> Move, List<byte> Aim, List<byte> Combat)>();
        var activeSeqs = new Dictionary<string, (List<float> Obs, List<byte> Move, List<byte> Aim, List<byte> Combat)>(StringComparer.OrdinalIgnoreCase);

        void FlushSeq(string botId)
        {
            if (activeSeqs.Remove(botId, out var seq) && seq.Move.Count >= 16)
                sequences.Add(seq);
        }

        var rng = new Random(seedBase);
        var allRules = Enum.GetValues<ArenaWeaponRule>();

        long totalSteps = 0;
        for (int ep = 0; ep < episodes; ep++)
        {
            // Balanced coverage of all modes (including Flashlight & Manhunt both roles) and all weapons
            int bucket = ep % 10;
            ArenaModeKind mode;
            ArenaWeaponRule rule = ArenaWeaponRule.Standard;
            bool hunter = false;
            int botCount = 4;
            int forcedWeapon = -1;

            switch (bucket)
            {
                case 0:
                    mode = ArenaModeKind.TeamDeathmatch;
                    botCount = 6;
                    forcedWeapon = ep % sim.AllTrainableWeapons.Length;
                    break;
                case 1:
                    mode = ArenaModeKind.FreeForAll;
                    botCount = 4;
                    forcedWeapon = (ep * 3) % sim.AllTrainableWeapons.Length;
                    break;
                case 2:
                    mode = ArenaModeKind.GunGame;
                    botCount = 4;
                    break;
                case 3:
                case 4:
                    mode = ArenaModeKind.Flashlight;
                    botCount = 4;
                    rule = bucket == 4 ? allRules[(ep / 10) % allRules.Length] : ArenaWeaponRule.Standard;
                    break;
                case 5:
                    mode = ArenaModeKind.Manhunt;
                    hunter = true;
                    botCount = 5;
                    break;
                case 6:
                    mode = ArenaModeKind.Manhunt;
                    hunter = false;
                    botCount = 5;
                    break;
                default:
                    // Weapon rule specialization (Pistols, Snipers, Shotguns, Crossbow/Knife, RPG)
                    mode = (ep % 2 == 0) ? ArenaModeKind.FreeForAll : ArenaModeKind.TeamDeathmatch;
                    botCount = mode == ArenaModeKind.TeamDeathmatch ? 6 : 4;
                    rule = allRules[1 + ((ep + bucket) % (allRules.Length - 1))];
                    break;
            }

            int mapIdx = ep % sim.Maps.Length;
            sim.Reset(
                seed: seedBase + ep * 17,
                mode: mode,
                mapIdx: mapIdx,
                weaponRule: rule,
                learnerIsHunter: hunter,
                botCount: botCount,
                opponentDifficulty: BotDifficulty.Veteran,
                opponentPolicy: null,
                learnerPolicy: null,
                externalLearner: false,
                episodeSeconds: epSeconds,
                forcedWeaponIdx: forcedWeapon);

            activeSeqs.Clear();
            sim.Brain.OnExpertDemoStep = (botId, obs, act) =>
            {
                if (!activeSeqs.TryGetValue(botId, out var seq))
                {
                    seq = (new List<float>(72 * 128), new List<byte>(128), new List<byte>(128), new List<byte>(128));
                    activeSeqs[botId] = seq;
                }
                for (int i = 0; i < ArenaNeuralPolicy.ObsDim; i++)
                    seq.Obs.Add(obs[i]);
                seq.Move.Add((byte)act.Move);
                seq.Aim.Add((byte)act.Aim);
                seq.Combat.Add((byte)act.Combat);
                totalSteps++;
            };

            var prevAim = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            var prevMag = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var prevPri = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            var prevStreaks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var wasAlive = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            while (sim.StepAutonomous())
            {
                foreach (var npc in sim.BotNpcs)
                {
                    var bot = sim.Match.FindBot(npc.Id);
                    if (bot is null) continue;
                    bool aliveNow = bot.Alive && !npc.IsDead;
                    if (!aliveNow)
                    {
                        if (wasAlive.GetValueOrDefault(npc.Id))
                            FlushSeq(npc.Id);
                        wasAlive[npc.Id] = false;
                        continue;
                    }

                    if (wasAlive.GetValueOrDefault(npc.Id))
                    {
                        sim.Brain.RecordExpertStepForBot(
                            sim.CurrentMap, sim.Match, sim.Weapons, npc, bot,
                            prevAim.GetValueOrDefault(npc.Id),
                            prevMag.GetValueOrDefault(npc.Id, 8),
                            prevPri.GetValueOrDefault(npc.Id, true),
                            prevStreaks.GetValueOrDefault(npc.Id, 0));
                    }

                    sim.Brain.TryGetBotTelemetry(npc.Id, out float aim, out int mag);
                    prevAim[npc.Id] = aim;
                    prevMag[npc.Id] = mag;
                    prevPri[npc.Id] = bot.ActivePrimary;
                    prevStreaks[npc.Id] = ArenaBotBrain.CountReadyStreaks(bot);
                    wasAlive[npc.Id] = true;
                }
            }

            foreach (var key in activeSeqs.Keys.ToList())
                FlushSeq(key);
        }

        // Write binary file
        var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var fs = File.Create(outPath);
        using var bw = new BinaryWriter(fs);
        bw.Write(0x46544243); // 'FTBC'
        bw.Write(ArenaNeuralPolicy.ObsDim);
        bw.Write(sequences.Count);
        foreach (var seq in sequences)
        {
            int len = seq.Move.Count;
            bw.Write(len);
            for (int i = 0; i < seq.Obs.Count; i++)
                bw.Write(seq.Obs[i]);
            for (int i = 0; i < len; i++) bw.Write(seq.Move[i]);
            for (int i = 0; i < len; i++) bw.Write(seq.Aim[i]);
            for (int i = 0; i < len; i++) bw.Write(seq.Combat[i]);
        }

        Console.WriteLine($"Collected {sequences.Count} expert trajectories ({totalSteps:N0} steps) across {episodes} episodes -> {outPath}");
        return 0;
    }

    private static int RunVerifyParity(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Missing policy JSON path for --verify-parity");
            return 1;
        }

        var policy = ArenaNeuralPolicy.TryLoadFromFile(args[1]);
        if (policy is null)
        {
            Console.Error.WriteLine($"Failed to load policy: {args[1]}");
            return 2;
        }

        var h = new float[ArenaNeuralPolicy.HiddenDim];
        var obs = new float[ArenaNeuralPolicy.ObsDim];
        var move = new float[ArenaNeuralPolicy.MoveActions];
        var aim = new float[ArenaNeuralPolicy.AimActions];
        var combat = new float[ArenaNeuralPolicy.CombatActions];

        for (int t = 0; t < 4; t++)
        {
            for (int i = 0; i < obs.Length; i++)
                obs[i] = MathF.Sin((t + 1) * 0.37f + i * 0.13f);

            policy.Forward(obs, h, move, aim, combat);
            var parts = new List<string>(move.Length + aim.Length + combat.Length);
            foreach (float v in move) parts.Add(v.ToString("R", CultureInfo.InvariantCulture));
            foreach (float v in aim) parts.Add(v.ToString("R", CultureInfo.InvariantCulture));
            foreach (float v in combat) parts.Add(v.ToString("R", CultureInfo.InvariantCulture));
            Console.WriteLine(string.Join(",", parts));
        }

        return 0;
    }

    private static int ParseIntArg(string[] args, string flag, int fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == flag && int.TryParse(args[i + 1], out int v))
                return v;
        }
        return fallback;
    }
}
