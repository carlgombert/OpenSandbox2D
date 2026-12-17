using System.Globalization;
using System.Text.Json;
using OpenSandbox2D.Arena;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// <c>--matches &lt;jobs.jsonl&gt; &lt;results.jsonl&gt;</c>: plays a list of complete matches between two sides and
/// writes one result line per match. Every bot runs through the same <see cref="ArenaBotBrain.StepAll"/> path
/// the game uses (neural bots sample at the job's temperature). The Python evaluator generates the jobs,
/// shards them across processes and does all statistics.
/// <para>Job fields: id, a, b (side specs: "scripted:0..3", a policy JSON path, or, for side A with assign
/// "learner" only, "expert" = the learner body driven by projected scripted-Veteran labels), assign, mode, map, rule,
/// hunter, bots, seconds, seed, temp, weapon. <c>assign</c> decides which bots belong to side A:
/// "learner" (only arena_bot_1), "team" (arena_bot_1 and its teammates) or "half" (odd-numbered bots).</para>
/// </summary>
public static class ArenaMatchRunner
{
    private sealed class Job
    {
        public string Id { get; set; } = "";
        public string A { get; set; } = "";
        public string B { get; set; } = "";
        public string Assign { get; set; } = "learner";
        public int Mode { get; set; }
        public int Map { get; set; }
        public int Rule { get; set; }
        public bool Hunter { get; set; }
        public int Bots { get; set; } = 4;
        public int Seconds { get; set; } = 60;
        public int Seed { get; set; }
        public float Temp { get; set; } = 0.40f;
        public int Weapon { get; set; } = -1;
    }

    private readonly record struct Side(bool IsNeural, BotDifficulty Difficulty, ArenaNeuralPolicy? Policy, bool IsExpert = false);

    public static int Run(string repoRoot, string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: --matches <jobs.jsonl> <results.jsonl>");
            return 1;
        }

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var jobs = File.ReadAllLines(args[1])
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => JsonSerializer.Deserialize<Job>(l, opts)!)
            .ToList();

        var sim = new ArenaHeadlessSim(repoRoot);
        var policies = new Dictionary<string, ArenaNeuralPolicy>(StringComparer.Ordinal);
        Side Resolve(string spec)
        {
            if (spec == "expert")
                return new Side(false, BotDifficulty.Neural, null, IsExpert: true);
            if (spec.StartsWith("scripted:", StringComparison.OrdinalIgnoreCase))
            {
                int d = int.Parse(spec["scripted:".Length..], CultureInfo.InvariantCulture);
                return new Side(false, (BotDifficulty)Math.Clamp(d, 0, 3), null);
            }
            if (!policies.TryGetValue(spec, out var pol))
            {
                pol = ArenaNeuralPolicy.TryLoadFromFile(spec, out string? err)
                      ?? throw new InvalidDataException(err ?? $"Cannot load policy {spec}");
                policies[spec] = pol;
            }
            return new Side(true, BotDifficulty.Neural, pol);
        }

        var outDir = Path.GetDirectoryName(Path.GetFullPath(args[2]));
        if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
        using var writer = new StreamWriter(args[2], append: false);

        var moveHist = new int[ArenaNeuralPolicy.MoveActions];
        var aimHist = new int[ArenaNeuralPolicy.AimActions];
        var combatHist = new int[ArenaNeuralPolicy.CombatActions];

        foreach (var job in jobs)
        {
            var a = Resolve(job.A);
            var b = Resolve(job.B);
            if (b.IsExpert || (a.IsExpert && job.Assign != "learner"))
                throw new InvalidDataException("\"expert\" is only valid as side A with assign \"learner\".");
            var mode = (ArenaModeKind)Math.Clamp(job.Mode, 0, 4);

            sim.Reset(
                seed: job.Seed,
                mode: mode,
                mapIdx: job.Map,
                weaponRule: (ArenaWeaponRule)Math.Clamp(job.Rule, 0, 5),
                learnerIsHunter: job.Hunter,
                botCount: job.Bots,
                opponentDifficulty: b.IsNeural ? BotDifficulty.Veteran : b.Difficulty,
                externalLearner: a.IsExpert,
                matchSeconds: job.Seconds,
                forcedWeaponIdx: job.Weapon,
                neuralTemp: job.Temp,
                expertLabels: a.IsExpert);

            var learner = sim.Match.FindBot(ArenaHeadlessSim.LearnerBotId)!;
            bool IsSideA(ArenaCombatant c)
            {
                if (c.Key == learner.Key) return true;
                return job.Assign switch
                {
                    "team" => sim.Match.Config.HasTeams && c.Team == learner.Team,
                    "half" => c.BotId is { } id && int.TryParse(id[(id.LastIndexOf('_') + 1)..], out int n) && n % 2 == 1,
                    _ => false
                };
            }

            foreach (var c in sim.Match.Combatants)
            {
                if (!c.IsBot) continue;
                if (a.IsExpert && c.Key == learner.Key) continue;
                var side = IsSideA(c) ? a : b;
                sim.Brain.PerBotDifficulty[c.BotId!] = side.Difficulty;
                if (side.Policy is not null)
                    sim.Brain.PerBotPolicies[c.BotId!] = side.Policy;
            }

            Array.Clear(moveHist);
            Array.Clear(aimHist);
            Array.Clear(combatHist);
            sim.Brain.DecisionTap = (id, _, act) =>
            {
                if (!string.Equals(id, ArenaHeadlessSim.LearnerBotId, StringComparison.OrdinalIgnoreCase)) return;
                moveHist[act.Move]++;
                aimHist[act.Aim]++;
                combatHist[act.Combat]++;
            };

            int steps = 0;
            if (a.IsExpert)
            {
                var fallback = new ArenaNeuralAction(ArenaNeuralPolicy.MoveNavPursuit, ArenaNeuralPolicy.AimLookLkpOrMove, ArenaNeuralPolicy.CombatHoldFire);
                while (!sim.IsDone)
                {
                    var act = sim.ExpertValid ? sim.ExpertAction : fallback;
                    moveHist[act.Move]++;
                    aimHist[act.Aim]++;
                    combatHist[act.Combat]++;
                    sim.StepExternal(act);
                    steps++;
                }
            }
            else
            {
                while (sim.StepAutonomous())
                    steps++;
            }

            int aKills = 0, aDeaths = 0, bKills = 0, bDeaths = 0;
            foreach (var c in sim.Match.Combatants)
            {
                if (IsSideA(c)) { aKills += c.Kills; aDeaths += c.Deaths; }
                else { bKills += c.Kills; bDeaths += c.Deaths; }
            }

            var result = new
            {
                id = job.Id,
                outcome = sim.SideOutcome(IsSideA),
                terminated = sim.IsTerminated,
                kills = sim.LearnerKills,
                deaths = sim.LearnerDeaths,
                dmgDealt = MathF.Round(sim.LearnerDmgDealt, 1),
                dmgTaken = MathF.Round(sim.LearnerDmgTaken, 1),
                aKills,
                aDeaths,
                bKills,
                bDeaths,
                simSeconds = MathF.Round((steps + 1) * ArenaHeadlessSim.DecisionDt, 2),
                moveHist,
                aimHist,
                combatHist
            };
            writer.WriteLine(JsonSerializer.Serialize(result));
            writer.Flush();
        }
        return 0;
    }
}
