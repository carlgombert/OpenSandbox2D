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
/// Architecture matches <c>tools/arena_rl/model.py</c> bit-for-bit:
/// <c>Obs(84) → Linear(128) + Tanh → GRUCell(128) → Move(11) + Aim(7) + Combat(5)</c>.
/// Weights load from compact base64-float32 JSON (<c>content/data/arena_neural_policy.json</c>).
/// </summary>
public sealed class ArenaNeuralPolicy
{
    public const int ObsDim = 84;
    public const int HiddenDim = 128;
    public const int MoveActions = 11;
    public const int AimActions = 7;
    public const int CombatActions = 5;

    public const int MoveStop = 8;
    public const int MoveNavPursuit = 9;
    public const int MoveNavCover = 10;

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

    // Layer weights (row-major [outDim * inDim])
    private readonly float[] _encW;      // [128 * 84]
    private readonly float[] _encB;      // [128]
    private readonly float[] _gruIhW;    // [384 * 128]  (PyTorch order: r, z, n)
    private readonly float[] _gruIhB;    // [384]
    private readonly float[] _gruHhW;    // [384 * 128]
    private readonly float[] _gruHhB;    // [384]
    private readonly float[] _moveW;     // [11 * 128]
    private readonly float[] _moveB;     // [11]
    private readonly float[] _aimW;      // [7 * 128]
    private readonly float[] _aimB;      // [7]
    private readonly float[] _combatW;   // [5 * 128]
    private readonly float[] _combatB;   // [5]

    public ArenaNeuralPolicy(
        int version,
        int generation,
        string notes,
        float[] encW, float[] encB,
        float[] gruIhW, float[] gruIhB,
        float[] gruHhW, float[] gruHhB,
        float[] moveW, float[] moveB,
        float[] aimW, float[] aimB,
        float[] combatW, float[] combatB)
    {
        if (encW.Length != HiddenDim * ObsDim || encB.Length != HiddenDim)
            throw new InvalidDataException("Invalid encoder weight dimensions.");
        if (gruIhW.Length != 3 * HiddenDim * HiddenDim || gruIhB.Length != 3 * HiddenDim ||
            gruHhW.Length != 3 * HiddenDim * HiddenDim || gruHhB.Length != 3 * HiddenDim)
            throw new InvalidDataException("Invalid GRU weight dimensions.");
        if (moveW.Length != MoveActions * HiddenDim || moveB.Length != MoveActions ||
            aimW.Length != AimActions * HiddenDim || aimB.Length != AimActions ||
            combatW.Length != CombatActions * HiddenDim || combatB.Length != CombatActions)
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
    /// Zero heap allocations.
    /// </summary>
    public ArenaNeuralAction Act(
        ReadOnlySpan<float> obs,
        Span<float> hidden,
        Random? rng = null,
        float temperature = 0f)
    {
        Span<float> moveLogits = stackalloc float[MoveActions];
        Span<float> aimLogits = stackalloc float[AimActions];
        Span<float> combatLogits = stackalloc float[CombatActions];
        Forward(obs, hidden, moveLogits, aimLogits, combatLogits);

        int move = Select(moveLogits, rng, temperature);
        int aim = Select(aimLogits, rng, temperature);
        int combat = Select(combatLogits, rng, temperature);
        return new ArenaNeuralAction(move, aim, combat);
    }

    /// <summary>Exact forward pass producing raw logits for all three heads and updating <paramref name="hidden"/>.</summary>
    public void Forward(
        ReadOnlySpan<float> obs,
        Span<float> hidden,
        Span<float> moveLogits,
        Span<float> aimLogits,
        Span<float> combatLogits)
    {
        Span<float> enc = stackalloc float[HiddenDim];
        LinearTanh(_encW, _encB, obs, enc);

        Span<float> gx = stackalloc float[3 * HiddenDim];
        Span<float> gh = stackalloc float[3 * HiddenDim];
        Linear(_gruIhW, _gruIhB, enc, gx);
        Linear(_gruHhW, _gruHhB, hidden, gh);

        // PyTorch GRUCell gate order: [0..H) = reset r, [H..2H) = update z, [2H..3H) = new n
        for (int i = 0; i < HiddenDim; i++)
        {
            float r = Sigmoid(gx[i] + gh[i]);
            float z = Sigmoid(gx[HiddenDim + i] + gh[HiddenDim + i]);
            float n = MathF.Tanh(gx[2 * HiddenDim + i] + r * gh[2 * HiddenDim + i]);
            hidden[i] = (1f - z) * n + z * hidden[i];
        }

        Linear(_moveW, _moveB, hidden, moveLogits);
        Linear(_aimW, _aimB, hidden, aimLogits);
        Linear(_combatW, _combatB, hidden, combatLogits);
    }

    /// <summary>
    /// Loads a policy file, or returns null when it is missing, corrupt, or was trained for a different
    /// observation size (for example a file exported before the observation vector grew). Callers fall back
    /// to the scripted brain on null.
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
        if (dto.ObsDim != ObsDim || dto.HiddenDim != HiddenDim)
            throw new InvalidDataException($"Policy dims mismatch: expected {ObsDim}/{HiddenDim}, got {dto.ObsDim}/{dto.HiddenDim}.");

        return new ArenaNeuralPolicy(
            dto.Version,
            dto.Generation,
            dto.Notes ?? "",
            DecodeF32(dto.EncW), DecodeF32(dto.EncB),
            DecodeF32(dto.GruIhW), DecodeF32(dto.GruIhB),
            DecodeF32(dto.GruHhW), DecodeF32(dto.GruHhB),
            DecodeF32(dto.MoveW), DecodeF32(dto.MoveB),
            DecodeF32(dto.AimW), DecodeF32(dto.AimB),
            DecodeF32(dto.CombatW), DecodeF32(dto.CombatB));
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

    /// <summary>SIMD dot product (every neural bot runs ~110k multiply-adds per decision).</summary>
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

        float max = logits[0];
        for (int i = 1; i < logits.Length; i++)
            if (logits[i] > max) max = logits[i];

        Span<float> probs = stackalloc float[logits.Length];
        float sum = 0f;
        float invT = 1f / temperature;
        for (int i = 0; i < logits.Length; i++)
        {
            float e = MathF.Exp(Math.Clamp((logits[i] - max) * invT, -20f, 0f));
            probs[i] = e;
            sum += e;
        }

        float roll = (float)rng.NextDouble() * sum;
        float acc = 0f;
        for (int i = 0; i < probs.Length; i++)
        {
            acc += probs[i];
            if (roll <= acc)
                return i;
        }
        return probs.Length - 1;
    }

    private sealed class PolicyDto
    {
        public int Version { get; set; } = 1;
        public int Generation { get; set; }
        public int ObsDim { get; set; }
        public int HiddenDim { get; set; }
        public string? Notes { get; set; }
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
