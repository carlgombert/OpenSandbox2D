using System.Text.Json;

namespace FreeTown.Audio;

/// <summary>
/// Layered synth recipe for one sound (content/data/sfx.json). Layers: filtered noise burst, pitch-dropping
/// body tone, click transient, metallic ring, and a long low tail. Times in seconds, frequencies in Hz,
/// decays in 1/s. Pure data.
/// </summary>
public sealed class SfxRecipe
{
    public string Id { get; init; } = "";
    public float Duration { get; init; } = 0.4f;
    /// <summary>Peak level after normalization, 0..1.</summary>
    public float Volume { get; init; } = 0.8f;
    public int Seed { get; init; } = 1;
    /// <summary>Soft-clip drive; higher = punchier and more compressed.</summary>
    public float Drive { get; init; } = 1.5f;
    /// <summary>Fade-in time per hit, seconds. Longer values soften rustles and swells.</summary>
    public float Attack { get; init; } = 0.0008f;

    public float NoiseAmp { get; init; }
    public float NoiseDecay { get; init; } = 25f;
    public float NoiseCutoffStart { get; init; } = 8000f;
    public float NoiseCutoffEnd { get; init; } = 800f;
    public float NoiseSweep { get; init; } = 20f;
    /// <summary>Highpass on the noise layer (removes mud), Hz. 0 = off.</summary>
    public float NoiseHighpass { get; init; }

    public float ToneAmp { get; init; }
    public float ToneStart { get; init; } = 160f;
    public float ToneEnd { get; init; } = 50f;
    public float ToneSweep { get; init; } = 30f;
    public float ToneDecay { get; init; } = 20f;

    public float ClickAmp { get; init; }
    public float ClickTime { get; init; } = 0.0025f;

    public float RingAmp { get; init; }
    public float RingFreq { get; init; } = 2000f;
    public float RingFreq2 { get; init; }
    public float RingDecay { get; init; } = 60f;

    public float TailAmp { get; init; }
    public float TailDecay { get; init; } = 6f;
    public float TailCutoff { get; init; } = 900f;

    /// <summary>Replays the whole recipe this many extra times (pump-action clack-clack).</summary>
    public int Repeats { get; init; }
    public float RepeatDelay { get; init; } = 0.1f;
    public float RepeatGain { get; init; } = 0.8f;
    /// <summary>Frequency multiplier applied to tone and ring layers on each repeat (1 = unchanged).</summary>
    public float RepeatPitchStep { get; init; } = 1f;
    /// <summary>Delay before the first hit, seconds.</summary>
    public float Delay { get; init; }

    public static IReadOnlyDictionary<string, SfxRecipe> LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return new Dictionary<string, SfxRecipe>();
        return Parse(File.ReadAllText(path));
    }

    public static IReadOnlyDictionary<string, SfxRecipe> Parse(string json)
    {
        var list = JsonSerializer.Deserialize<List<SfxRecipe>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? new List<SfxRecipe>();
        var map = new Dictionary<string, SfxRecipe>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in list)
        {
            if (!string.IsNullOrWhiteSpace(r.Id))
                map[r.Id] = r;
        }

        return map;
    }
}
