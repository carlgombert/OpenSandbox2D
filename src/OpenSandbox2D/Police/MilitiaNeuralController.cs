using System.Diagnostics;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Police;

/// <summary>
/// Host-side owner of the arena neural policy for 5-star militia. Keeps one <see cref="MilitiaNeuralMemory"/> per
/// unit and runs inference at the policy's own decision rate (10 Hz for layout 2, 20 Hz for layout 1), holding the
/// last action in between like an arena bot. Units start on staggered phases so their decisions spread across
/// frames, and at most <see cref="MaxDecisionsPerFrame"/> run in any one frame (the rest decide a frame later).
/// Only the host ticks NPCs, so only the host runs inference; guests see the result through NPC snapshots and
/// NPC shot messages. Pure C#.
/// </summary>
public sealed class MilitiaNeuralController
{
    private readonly Dictionary<string, MilitiaNeuralMemory> _memories = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _pruneScratch = new();
    private readonly float[] _obs = new float[Math.Max(ArenaNeuralObsV2.Dim, ArenaNeuralPolicy.ObsDimV1)];
    private readonly float[] _legal = new float[ArenaNeuralObsV2.LegalCount];
    private readonly Random _rng;
    private int _decisionsThisFrame;
    private int _framesSincePrune;

    public ArenaNeuralPolicy Policy { get; }
    public IReadOnlyDictionary<string, Weapon> Weapons { get; }
    public int Layout => Policy.Layout;

    /// <summary>When false, neural units fight with the scripted tactics (console A/B switch).</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Sampling temperature; the arena's live default.</summary>
    public float Temperature { get; set; } = 0.40f;
    /// <summary>Cap on inferences per frame (~1 ms each for layout 2); 7 units at 10 Hz need ~1.2 per 60 fps frame.</summary>
    public int MaxDecisionsPerFrame { get; set; } = 2;

    public long TotalDecisions { get; private set; }
    public long DeferredDecisions { get; private set; }
    public double TotalInferenceMs { get; private set; }
    public int UnitsTickedLastFrame { get; private set; }
    private int _unitsThisFrame;

    /// <summary>Optional observer of every decision (npc id, observation, action), for tests and tooling.</summary>
    public Action<string, float[], ArenaNeuralAction>? DecisionTap { get; set; }

    public MilitiaNeuralController(ArenaNeuralPolicy policy, IReadOnlyDictionary<string, Weapon> weapons, int seed = 1995)
    {
        Policy = policy;
        Weapons = weapons;
        _rng = new Random(seed);
    }

    public int MemoryCount => _memories.Count;

    /// <summary>Uniform roll used for aim error and cadence jitter.</summary>
    public double Roll() => _rng.NextDouble();

    public MilitiaNeuralMemory MemoryFor(string npcId)
    {
        if (!_memories.TryGetValue(npcId, out var mem))
        {
            mem = new MilitiaNeuralMemory { DecisionTimer = StaggerPhase(npcId) * Policy.DecisionInterval };
            _memories[npcId] = mem;
        }
        return mem;
    }

    /// <summary>Deterministic 0..1 phase from an id, so units dispatched together do not all decide on one frame.</summary>
    public static float StaggerPhase(string id)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (char ch in id)
                h = (h ^ char.ToLowerInvariant(ch)) * 16777619;
            return (h % 1000u) / 1000f;
        }
    }

    public void BeginFrame()
    {
        UnitsTickedLastFrame = _unitsThisFrame;
        _unitsThisFrame = 0;
        _decisionsThisFrame = 0;
    }

    /// <summary>Drops memories of units that no longer exist (checked every couple of seconds).</summary>
    public void EndFrame(Func<string, bool> stillExists)
    {
        if (++_framesSincePrune < 120 || _memories.Count == 0)
            return;
        _framesSincePrune = 0;
        _pruneScratch.Clear();
        foreach (var id in _memories.Keys)
            if (!stillExists(id))
                _pruneScratch.Add(id);
        foreach (var id in _pruneScratch)
            _memories.Remove(id);
    }

    public void Forget(string npcId) => _memories.Remove(npcId);

    public void ForgetAll() => _memories.Clear();

    /// <summary>
    /// Counts down the unit's decision timer and, when it runs out and the frame's budget allows, builds the
    /// observation and asks the policy for a new action (stored in <see cref="MilitiaNeuralMemory.LastAction"/>).
    /// Returns true when a fresh decision was made.
    /// </summary>
    public bool Decide(
        string npcId,
        MilitiaNeuralMemory mem,
        float dt,
        TileMap map,
        NavGrid nav,
        in MilitiaSense s,
        bool hasThreat)
    {
        _unitsThisFrame++;
        mem.DecisionTimer -= dt;
        if (mem.DecisionTimer > 0f)
            return false;
        if (_decisionsThisFrame >= MaxDecisionsPerFrame)
        {
            DeferredDecisions++;
            return false;
        }

        _decisionsThisFrame++;
        mem.DecisionTimer = Policy.DecisionInterval;
        long t0 = Stopwatch.GetTimestamp();
        var obs = _obs.AsSpan(0, Policy.ObsSize);
        if (Layout == 2)
            MilitiaNeuralObs.FillLegal(_legal, in s, hasThreat);
        MilitiaNeuralObs.Build(obs, Layout, map, nav, in s, mem.Tracker, _legal);
        mem.LastAction = Policy.Act(obs, mem.Hidden, _rng, Temperature);
        TotalInferenceMs += Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        TotalDecisions++;
        mem.Decisions++;
        DecisionTap?.Invoke(npcId, _obs, mem.LastAction);
        return true;
    }

    /// <summary>One-line status for the console.</summary>
    public string Describe()
    {
        double avg = TotalDecisions > 0 ? TotalInferenceMs / TotalDecisions : 0;
        return $"policy layout {Layout} gen {Policy.Generation} ({1f / Policy.DecisionInterval:0} Hz), " +
               $"{(Enabled ? "on" : "off")}, units {UnitsTickedLastFrame}, decisions {TotalDecisions}, " +
               $"deferred {DeferredDecisions}, avg {avg:0.000} ms/decision";
    }
}
