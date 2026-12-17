using System.Globalization;
using System.Text;
using OpenSandbox2D.Arena;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// CLI entrypoint for the headless OpenSandbox2D Arena RL gym, the parallel match runner used for evaluation,
/// telemetry capture, and the PyTorch-to-C# numerical parity check.
/// </summary>
public static class Program
{
    /// <summary>Bumped whenever the stdio protocol or a vector layout changes; checked by the Python trainer.</summary>
    public const int GymProtocolVersion = 3;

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
            "--matches" => ArenaMatchRunner.Run(repoRoot, args),
            "--heatmap" => ArenaTelemetryCommands.RunHeatmap(repoRoot, args),
            "--replay" => ArenaTelemetryCommands.RunReplay(repoRoot, args),
            "--verify-parity" => RunVerifyParity(args),
            "--list-weapons" => RunListWeapons(repoRoot),
            "--convert-recordings" => ArenaRecordingConverter.Run(repoRoot, args),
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
        Console.Error.WriteLine("  --matches <jobs.jsonl> <results.jsonl>      Play a list of matches, one result line each");
        Console.Error.WriteLine("  --heatmap <policy.json> <out.json> [--episodes N]");
        Console.Error.WriteLine("  --replay <policy.json> <out.json> [--mode M] [--map I] [--hunter 0|1]");
        Console.Error.WriteLine("  --convert-recordings <recordingsDir> <outDir>   (human recordings -> layout-2 imitation data)");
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
    /// Binary stdio protocol (little-endian) for the Python vectorised trainer.
    /// Ops:
    ///   0 = QUIT
    ///   1 = RESET(i32 seed, mode, mapIdx, weaponRule, learnerIsHunter, botCount, oppDiff, oppPolicySlot,
    ///             matchSeconds, forcedWeaponIdx, flags; f32 neuralTemp) -> OBSERVATION
    ///       flags bit 0: attach scripted-Veteran expert labels to every observation
    ///   2 = STEP(i32 move, aim, combat) -> OBSERVATION, f32 reward, u8 terminated, u8 truncated, u8 respawned,
    ///             i32 kills, i32 deaths, f32 dmgDealt, f32 dmgTaken, u8 won
    ///   3 = LOAD_POLICY(i32 slot, i32 pathLen, utf8 path) -> u8 ok
    ///   4 = HELLO -> i32 protocolVersion, i32 obsDim, i32 privDim, i32 hiddenDim, i32 moveActions
    /// OBSERVATION = f32[obsDim] obs, f32[privDim] privileged, u8 expertMove, u8 expertAim, u8 expertCombat, u8 expertValid
    /// </summary>
    private static int RunGymServer(string repoRoot)
    {
        var sim = new ArenaHeadlessSim(repoRoot);
        var policyCache = new Dictionary<int, ArenaNeuralPolicy>();

        using var input = new BinaryReader(Console.OpenStandardInput(), Encoding.UTF8, leaveOpen: true);
        using var output = new BinaryWriter(Console.OpenStandardOutput(), Encoding.UTF8, leaveOpen: true);

        void WriteObservation()
        {
            var obs = sim.CurrentObs;
            for (int i = 0; i < ArenaNeuralPolicy.ObsDim; i++)
                output.Write(obs[i]);
            var priv = sim.CurrentPrivileged;
            for (int i = 0; i < ArenaHeadlessSim.PrivDim; i++)
                output.Write(priv[i]);
            var ex = sim.ExpertAction;
            output.Write((byte)ex.Move);
            output.Write((byte)ex.Aim);
            output.Write((byte)ex.Combat);
            output.Write((byte)(sim.ExpertValid ? 1 : 0));
        }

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
                int matchSecs = input.ReadInt32();
                int forcedWeaponIdx = input.ReadInt32();
                int flags = input.ReadInt32();
                float neuralTemp = input.ReadSingle();

                policyCache.TryGetValue(oppPolicySlot, out var oppPol);
                sim.Reset(
                    seed: seed,
                    mode: mode,
                    mapIdx: mapIdx,
                    weaponRule: rule,
                    learnerIsHunter: learnerIsHunter,
                    botCount: botCount,
                    opponentDifficulty: oppDiff,
                    opponentPolicy: oppPol,
                    externalLearner: true,
                    matchSeconds: matchSecs,
                    forcedWeaponIdx: forcedWeaponIdx,
                    neuralTemp: neuralTemp,
                    expertLabels: (flags & 1) != 0);

                WriteObservation();
                output.Flush();
            }
            else if (op == 2) // STEP
            {
                int move = Math.Clamp(input.ReadInt32(), 0, ArenaNeuralPolicy.MoveActions - 1);
                int aim = Math.Clamp(input.ReadInt32(), 0, ArenaNeuralPolicy.AimActions - 1);
                int combat = Math.Clamp(input.ReadInt32(), 0, ArenaNeuralPolicy.CombatActions - 1);

                var res = sim.StepExternal(new ArenaNeuralAction(move, aim, combat));
                WriteObservation();
                output.Write(res.Reward);
                output.Write((byte)(res.Terminated ? 1 : 0));
                output.Write((byte)(res.Truncated ? 1 : 0));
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
                var pol = ArenaNeuralPolicy.TryLoadFromFile(path, out string? err);
                if (pol is not null)
                {
                    policyCache[slot] = pol;
                    output.Write((byte)1);
                }
                else
                {
                    Console.Error.WriteLine(err);
                    output.Write((byte)0);
                }
                output.Flush();
            }
            else if (op == 4) // HELLO
            {
                output.Write(GymProtocolVersion);
                output.Write(ArenaNeuralPolicy.ObsDim);
                output.Write(ArenaHeadlessSim.PrivDim);
                output.Write(ArenaNeuralPolicy.HiddenDim);
                output.Write(ArenaNeuralPolicy.MoveActions);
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

    private static int RunVerifyParity(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Missing policy JSON path for --verify-parity");
            return 1;
        }

        var policy = ArenaNeuralPolicy.TryLoadFromFile(args[1], out string? err);
        if (policy is null)
        {
            Console.Error.WriteLine(err);
            return 2;
        }

        var h = new float[policy.Hidden];
        var obs = new float[policy.ObsSize];
        var move = new float[policy.MoveCount];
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
}
