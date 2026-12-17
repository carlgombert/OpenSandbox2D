using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Discrete multi-head action output produced by <see cref="ArenaNeuralPolicy"/> (or an external RL trainer).
/// </summary>
public readonly record struct ArenaNeuralAction(int Move, int Aim, int Combat);

/// <summary>
/// Zero-dependency pure-C# recurrent neural policy for Arena bots (<see cref="BotDifficulty.Neural"/>).
/// Two layouts are supported, both matching <c>tools/arena_rl/model.py</c> bit-for-bit:
/// <list type="bullet">
/// <item>Layout 1 (legacy): <c>Obs(84) → Linear(128) + Tanh → GRUCell(128) → Move(11) + Aim(7) + Combat(5)</c>,
/// observation from <see cref="ArenaNeuralObs"/>, 20 decisions per second, memory reset every life.</item>
/// <item>Layout 2: observation from <see cref="ArenaNeuralObsV2"/> (a global block and four enemy slots).
/// Every present slot passes through a shared <c>Linear(30→64) + Tanh</c>; the results are max-pooled.
/// <c>[global, slot 0, pooled] → Linear(192) + Tanh → GRUCell(192) → Move(14) + Aim(7) + Combat(5)</c>,
/// with illegal actions masked to <see cref="MaskedLogit"/> from the legal-action block of the observation.
/// 10 decisions per second; the memory lasts the whole match.</item>
/// </list>
/// Weights load from compact base64-float32 JSON (<c>content/data/arena_neural_policy.json</c>).
/// </summary>
public sealed class ArenaNeuralPolicy
{
    /// <summary>Observation size of the current layout (2).</summary>
    public const int ObsDim = ArenaNeuralObsV2.Dim;
    /// <summary>Largest recurrent state of any layout; per-bot memory buffers use this size.</summary>
    public const int HiddenDim = 192;
    /// <summary>Move actions of the current layout; layout 1 uses the first <see cref="MoveActionsV1"/>.</summary>
    public const int MoveActions = 14;
    public const int AimActions = 7;
    public const int CombatActions = 5;

    public const int ObsDimV1 = 84;
    public const int HiddenDimV1 = 128;
    public const int MoveActionsV1 = 11;
    public const int EntityHidden = 64;

    /// <summary>Logit given to an illegal action (layout 2). Sampling and argmax never pick it.</summary>
    public const float MaskedLogit = -1e9f;

    public const int MoveStop = 8;
    public const int MoveNavPursuit = 9;
    public const int MoveNavCover = 10;
    /// <summary>Path to a point beside the threat, circling it counter-clockwise (layout 2).</summary>
    public const int MoveFlankLeft = 11;
    /// <summary>Path to a point beside the threat, circling it clockwise (layout 2).</summary>
    public const int MoveFlankRight = 12;
    /// <summary>Path away from the threat to break contact (layout 2).</summary>
    public const int MoveRetreat = 13;

    public const int AimLockTarget = 0;
    public const int AimTurnLeftFast = 1;
    public const int AimTurnLeftSlow = 2;
    public const int AimHold = 3;
    public const int AimTurnRightSlow = 4;
    public const int AimTurnRightFast = 5;
    public const int AimLookLkpOrMove = 6;

    public const int CombatHoldFire = 0;
    public const int CombatFire = 1;
    public const int CombatReload = 2;
    public const int CombatSwap = 3;
    public const int CombatKillstreak = 4;

    public int Version { get; }
    public int Generation { get; }
    public string Notes { get; }
    /// <summary>1 = legacy 84-input network, 2 = entity-slot network with action masks.</summary>
    public int Layout { get; }
    public int ObsSize { get; }
    public int Hidden { get; }
    public int MoveCount { get; }
    /// <summary>Seconds between decisions: 0.05 for layout 1, 0.10 for layout 2.</summary>
    public float DecisionInterval => Layout == 1 ? 0.05f : 0.10f;
    /// <summary>Whether the recurrent memory is cleared when the bot respawns (layout 1 only).</summary>
    public bool ResetsMemoryEachLife => Layout == 1;

    // Layer weights (row-major [outDim * inDim])
    private readonly float[] _entW;      // layout 2: [64 * 30]
    private readonly float[] _entB;      // layout 2: [64]
    private readonly float[] _encW;      // [H * trunkIn]
    private readonly float[] _encB;      // [H]
    private readonly float[] _gruIhW;    // [3H * H]  (PyTorch order: r, z, n)
    private readonly float[] _gruIhB;    // [3H]
    private readonly float[] _gruHhW;    // [3H * H]
    private readonly float[] _gruHhB;    // [3H]
    private readonly float[] _moveW;
    private readonly float[] _moveB;
    private readonly float[] _aimW;
    private readonly float[] _aimB;
    private readonly float[] _combatW;
    private readonly float[] _combatB;

    private int TrunkIn => Layout == 1
        ? ObsDimV1
        : ArenaNeuralObsV2.GlobalDim + ArenaNeuralObsV2.SlotDim + EntityHidden;

    public ArenaNeuralPolicy(
        int version,
        int generation,
        string notes,
        float[] encW, float[] encB,
        float[] gruIhW, float[] gruIhB,
        float[] gruHhW, float[] gruHhB,
        float[] moveW, float[] moveB,
        float[] aimW, float[] aimB,
        float[] combatW, float[] combatB,
        int layout = 1,
        float[]? entW = null,
        float[]? entB = null)
    {
        if (layout is not (1 or 2))
            throw new InvalidDataException($"Unknown policy layout {layout}.");
        Layout = layout;
        ObsSize = layout == 1 ? ObsDimV1 : ArenaNeuralObsV2.Dim;
        Hidden = layout == 1 ? HiddenDimV1 : HiddenDim;
        MoveCount = layout == 1 ? MoveActionsV1 : MoveActions;
        int h = Hidden;

        _entW = entW ?? Array.Empty<float>();
        _entB = entB ?? Array.Empty<float>();
        if (layout == 2 && (_entW.Length != EntityHidden * ArenaNeuralObsV2.SlotDim || _entB.Length != EntityHidden))
            throw new InvalidDataException("Invalid entity encoder weight dimensions.");
        if (encW.Length != h * TrunkIn || encB.Length != h)
            throw new InvalidDataException("Invalid encoder weight dimensions.");
        if (gruIhW.Length != 3 * h * h || gruIhB.Length != 3 * h ||
            gruHhW.Length != 3 * h * h || gruHhB.Length != 3 * h)
            throw new InvalidDataException("Invalid GRU weight dimensions.");
        if (moveW.Length != MoveCount * h || moveB.Length != MoveCount ||
            aimW.Length != AimActions * h || aimB.Length != AimActions ||
            combatW.Length != CombatActions * h || combatB.Length != CombatActions)
            throw new InvalidDataException("Invalid policy head weight dimensions.");

        Version = version;
        Generation = generation;
        Notes = notes;
        _encW = encW;
        _encB = encB;
        _gruIhW = gruIhW;
        _gruIhB = gruIhB;
        _gruHhW = gruHhW;
        _gruHhB = gruHhB;
        _moveW = moveW;
        _moveB = moveB;
        _aimW = aimW;
        _aimB = aimB;
        _combatW = combatW;
        _combatB = combatB;
    }

    /// <summary>
    /// Runs one recurrent forward step, updating <paramref name="hidden"/> in-place and selecting
    /// (Move, Aim, Combat) via argmax (temperature &lt;= 0) or softmax sampling (temperature &gt; 0).
    /// <paramref name="obs"/> must hold <see cref="ObsSize"/> floats and <paramref name="hidden"/> at least
    /// <see cref="Hidden"/>. Zero heap allocations.
    /// </summary>
    public ArenaNeuralAction Act(
        ReadOnlySpan<float> obs,
        Span<float> hidden,
        Random? rng = null,
        float temperature = 0f)
    {
        Span<float> moveLogits = stackalloc float[MoveCount];
        Span<float> aimLogits = stackalloc float[AimActions];
        Span<float> combatLogits = stackalloc float[CombatActions];
        Forward(obs, hidden, moveLogits, aimLogits, combatLogits);

        int move = Select(moveLogits, rng, temperature);
        int aim = Select(aimLogits, rng, temperature);
        int combat = Select(combatLogits, rng, temperature);
        return new ArenaNeuralAction(move, aim, combat);
    }

    /// <summary>Exact forward pass producing raw (masked, for layout 2) logits and updating <paramref name="hidden"/>.</summary>
    public void Forward(
        ReadOnlySpan<float> obs,
        Span<float> hidden,
        Span<float> moveLogits,
        Span<float> aimLogits,
        Span<float> combatLogits)
    {
        int h = Hidden;
        obs = obs[..ObsSize];
        hidden = hidden[..h];
        Span<float> enc = stackalloc float[h];
        if (Layout == 1)
        {
            LinearTanh(_encW, _encB, obs, enc);
        }
        else
        {
            const int g = ArenaNeuralObsV2.GlobalDim;
            const int e = ArenaNeuralObsV2.SlotDim;
            Span<float> trunkIn = stackalloc float[g + e + EntityHidden];
            obs[..g].CopyTo(trunkIn);
            obs.Slice(g, e).CopyTo(trunkIn.Slice(g, e));
            var pooled = trunkIn.Slice(g + e, EntityHidden);
            pooled.Clear();
            Span<float> ent = stackalloc float[EntityHidden];
            bool any = false;
            for (int k = 0; k < ArenaNeuralObsV2.SlotCount; k++)
            {
                var slot = obs.Slice(g + k * e, e);
                if (slot[0] <= 0.5f)
                    continue;
                LinearTanh(_entW, _entB, slot, ent);
                if (!any)
                {
                    ent.CopyTo(pooled);
                    any = true;
                }
                else
                {
                    for (int j = 0; j < EntityHidden; j++)
                        if (ent[j] > pooled[j]) pooled[j] = ent[j];
                }
            }
            LinearTanh(_encW, _encB, trunkIn, enc);
        }

        Span<float> gx = stackalloc float[3 * h];
        Span<float> gh = stackalloc float[3 * h];
        Linear(_gruIhW, _gruIhB, enc, gx);
        Linear(_gruHhW, _gruHhB, hidden, gh);

        // PyTorch GRUCell gate order: [0..H) = reset r, [H..2H) = update z, [2H..3H) = new n
        for (int i = 0; i < h; i++)
        {
            float r = Sigmoid(gx[i] + gh[i]);
            float z = Sigmoid(gx[h + i] + gh[h + i]);
            float n = MathF.Tanh(gx[2 * h + i] + r * gh[2 * h + i]);
            hidden[i] = (1f - z) * n + z * hidden[i];
        }

        moveLogits = moveLogits[..MoveCount];
        Linear(_moveW, _moveB, hidden, moveLogits);
        Linear(_aimW, _aimB, hidden, aimLogits);
        Linear(_combatW, _combatB, hidden, combatLogits);

        if (Layout == 2)
        {
            ApplyMask(obs, ArenaNeuralObsV2.MaskMoveOffset, moveLogits);
            ApplyMask(obs, ArenaNeuralObsV2.MaskAimOffset, aimLogits);
            ApplyMask(obs, ArenaNeuralObsV2.MaskCombatOffset, combatLogits);
        }
    }

    private static void ApplyMask(ReadOnlySpan<float> obs, int offset, Span<float> logits)
    {
        for (int i = 0; i < logits.Length; i++)
            if (obs[offset + i] <= 0.5f)
                logits[i] = MaskedLogit;
    }

    /// <summary>
    /// Loads a policy file, or returns null when it is missing, corrupt, or has dimensions no layout accepts.
    /// Callers fall back to the scripted brain on null.
    /// </summary>
    public static ArenaNeuralPolicy? TryLoadFromFile(string path) => TryLoadFromFile(path, out _);

    /// <inheritdoc cref="TryLoadFromFile(string)"/>
    public static ArenaNeuralPolicy? TryLoadFromFile(string path, out string? error)
    {
        error = null;
        if (!File.Exists(path))
        {
            error = $"Policy file not found: {path}";
            return null;
        }
        try
        {
            return LoadFromJson(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or FormatException or IOException)
        {
            error = $"Policy file {path} rejected: {ex.Message}";
            return null;
        }
    }

    public static ArenaNeuralPolicy LoadFromJson(string json)
    {
        var dto = JsonSerializer.Deserialize<PolicyDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("arena_neural_policy.json is empty.");
        int layout = dto.Layout > 0 ? dto.Layout : 1;
        int expectObs = layout == 1 ? ObsDimV1 : ArenaNeuralObsV2.Dim;
        int expectHidden = layout == 1 ? HiddenDimV1 : HiddenDim;
        if (dto.ObsDim != expectObs || dto.HiddenDim != expectHidden)
            throw new InvalidDataException(
                $"Policy dims mismatch for layout {layout}: expected {expectObs}/{expectHidden}, got {dto.ObsDim}/{dto.HiddenDim}.");

        return new ArenaNeuralPolicy(
            dto.Version,
            dto.Generation,
            dto.Notes ?? "",
            DecodeF32(dto.EncW), DecodeF32(dto.EncB),
            DecodeF32(dto.GruIhW), DecodeF32(dto.GruIhB),
            DecodeF32(dto.GruHhW), DecodeF32(dto.GruHhB),
            DecodeF32(dto.MoveW), DecodeF32(dto.MoveB),
            DecodeF32(dto.AimW), DecodeF32(dto.AimB),
            DecodeF32(dto.CombatW), DecodeF32(dto.CombatB),
            layout,
            layout == 2 ? DecodeF32(dto.EntW) : null,
            layout == 2 ? DecodeF32(dto.EntB) : null);
    }

    private static float[] DecodeF32(string? b64)
    {
        if (string.IsNullOrWhiteSpace(b64))
            return Array.Empty<float>();
        byte[] bytes = Convert.FromBase64String(b64);
        if ((bytes.Length & 3) != 0)
            throw new InvalidDataException("Float32 base64 payload length is not a multiple of 4.");
        var result = new float[bytes.Length / 4];
        MemoryMarshal.Cast<byte, float>(bytes.AsSpan()).CopyTo(result);
        return result;
    }

    private static void Linear(float[] w, float[] b, ReadOnlySpan<float> x, Span<float> y)
    {
        int inDim = x.Length;
        for (int o = 0; o < b.Length; o++)
            y[o] = b[o] + Dot(w.AsSpan(o * inDim, inDim), x);
    }

    private static void LinearTanh(float[] w, float[] b, ReadOnlySpan<float> x, Span<float> y)
    {
        int inDim = x.Length;
        for (int o = 0; o < b.Length; o++)
            y[o] = MathF.Tanh(b[o] + Dot(w.AsSpan(o * inDim, inDim), x));
    }

    /// <summary>SIMD dot product (every neural bot runs a few hundred thousand multiply-adds per decision).</summary>
    private static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        int i = 0;
        float sum = 0f;
        if (Vector.IsHardwareAccelerated && a.Length >= Vector<float>.Count)
        {
            var va = MemoryMarshal.Cast<float, Vector<float>>(a);
            var vb = MemoryMarshal.Cast<float, Vector<float>>(b);
            var acc = Vector<float>.Zero;
            for (int k = 0; k < va.Length; k++)
                acc += va[k] * vb[k];
            sum = Vector.Sum(acc);
            i = va.Length * Vector<float>.Count;
        }
        for (; i < a.Length; i++)
            sum += a[i] * b[i];
        return sum;
    }

    private static float Sigmoid(float x) => 1f / (1f + MathF.Exp(-Math.Clamp(x, -20f, 20f)));

    private static bool IsMasked(float logit) => logit <= MaskedLogit * 0.5f;

    private static int Select(ReadOnlySpan<float> logits, Random? rng, float temperature)
    {
        if (rng is null || temperature <= 0.01f)
        {
            int best = 0;
            float bestVal = logits[0];
            for (int i = 1; i < logits.Length; i++)
            {
                if (logits[i] > bestVal)
                {
                    bestVal = logits[i];
                    best = i;
                }
            }
            return best;
        }

        float max = float.NegativeInfinity;
        for (int i = 0; i < logits.Length; i++)
            if (!IsMasked(logits[i]) && logits[i] > max) max = logits[i];
        if (float.IsNegativeInfinity(max))
            return 0;

        Span<float> probs = stackalloc float[logits.Length];
        float sum = 0f;
        float invT = 1f / temperature;
        for (int i = 0; i < logits.Length; i++)
        {
            float e = IsMasked(logits[i]) ? 0f : MathF.Exp(Math.Clamp((logits[i] - max) * invT, -20f, 0f));
            probs[i] = e;
            sum += e;
        }

        float roll = (float)rng.NextDouble() * sum;
        float acc = 0f;
        int last = 0;
        for (int i = 0; i < probs.Length; i++)
        {
            if (probs[i] <= 0f)
                continue;
            last = i;
            acc += probs[i];
            if (roll <= acc)
                return i;
        }
        return last;
    }

    private sealed class PolicyDto
    {
        public int Version { get; set; } = 1;
        public int Layout { get; set; }
        public int Generation { get; set; }
        public int ObsDim { get; set; }
        public int HiddenDim { get; set; }
        public string? Notes { get; set; }
        public string? EntW { get; set; }
        public string? EntB { get; set; }
        public string? EncW { get; set; }
        public string? EncB { get; set; }
        public string? GruIhW { get; set; }
        public string? GruIhB { get; set; }
        public string? GruHhW { get; set; }
        public string? GruHhB { get; set; }
        public string? MoveW { get; set; }
        public string? MoveB { get; set; }
        public string? AimW { get; set; }
        public string? AimB { get; set; }
        public string? CombatW { get; set; }
        public string? CombatB { get; set; }
    }
}
