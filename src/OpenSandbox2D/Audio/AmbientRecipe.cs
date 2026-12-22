using System.Text.Json;

namespace OpenSandbox2D.Audio;

/// <summary>
/// Seamless procedural loop recipe for an ambient bed (content/data/ambient.json). Pure data.
/// </summary>
public sealed class AmbientRecipe
{
    public string Id { get; init; } = "";
    /// <summary>Optional sourced 16-bit PCM WAV file (relative to content/) used instead of synthesis when present.</summary>
    public string? File { get; init; }
    /// <summary>Playback balance multiplier (0..1) applied when <see cref="File"/> is loaded.</summary>
    public float FileGain { get; init; } = 1.0f;
    public float Duration { get; init; } = 4.0f;
    /// <summary>Peak level after normalization, 0..1.</summary>
    public float Volume { get; init; } = 0.16f;
    public int Seed { get; init; } = 1;

    /// <summary>Filtered air/wind/water noise amplitude.</summary>
    public float NoiseAmp { get; init; } = 1.0f;
    public float NoiseCutoffMin { get; init; } = 180f;
    public float NoiseCutoffMax { get; init; } = 520f;
    public float NoiseHighpass { get; init; } = 70f;
    /// <summary>Integer number of LFO swell cycles over Duration (guarantees seamless looping).</summary>
    public int LfoCycles { get; init; } = 1;
    /// <summary>0..1 amplitude modulation depth synced with LfoCycles.</summary>
    public float NoiseDepth { get; init; } = 0.2f;

    /// <summary>Warm continuous harmonic hum (mains/ventilation/room tone), snapped to exact loop cycles.</summary>
    public float HumAmp { get; init; }
    public float HumFreq { get; init; } = 50f;
    public float HumFreq2 { get; init; } = 100f;

    /// <summary>Subtle periodic texture pulse (distant night crickets, slow machinery shimmer).</summary>
    public float PulseAmp { get; init; }
    public float PulseFreq { get; init; } = 3900f;
    public float PulseFreq2 { get; init; } = 4080f;
    public int PulseCycles { get; init; } = 6;
    /// <summary>Exponent shaping the pulse envelope (higher = shorter bursts).</summary>
    public float PulseSharpness { get; init; } = 4f;

    public static IReadOnlyDictionary<string, AmbientRecipe> LoadFromFile(string path)
    {
        if (!System.IO.File.Exists(path))
            return new Dictionary<string, AmbientRecipe>();
        return Parse(System.IO.File.ReadAllText(path));
    }

    public static IReadOnlyDictionary<string, AmbientRecipe> Parse(string json)
    {
        var list = JsonSerializer.Deserialize<List<AmbientRecipe>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? new List<AmbientRecipe>();
        var map = new Dictionary<string, AmbientRecipe>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in list)
        {
            if (!string.IsNullOrWhiteSpace(r.Id))
                map[r.Id] = r;
        }

        return map;
    }
}
