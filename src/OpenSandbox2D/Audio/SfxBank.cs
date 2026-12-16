using Microsoft.Xna.Framework.Audio;

namespace OpenSandbox2D.Audio;

/// <summary>Bakes synth recipes into MonoGame sound effects once, then plays them with slight pitch variation.</summary>
public sealed class SfxBank : ISfxSink, IDisposable
{
    private const float PitchVariation = 0.06f;
    /// <summary>Same sound retriggered faster than this is skipped (full-auto casings, pellet impacts).</summary>
    private const float MinRetrigger = 0.03f;

    private readonly Dictionary<string, SoundEffect[]> _effects = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _lastVariant = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _lastPlayed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _rng = new(11);
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    public float MasterVolume { get; set; } = 0.7f;
    public int Count => _effects.Count;

    private SfxBank()
    {
    }

    /// <summary>Returns null when audio is unavailable; the game stays silent instead of failing.</summary>
    public static SfxBank? TryCreate(IReadOnlyDictionary<string, SfxRecipe> recipes, Action<string>? log = null)
    {
        try
        {
            var bank = new SfxBank();
            foreach (var (id, recipe) in recipes)
            {
                var count = Math.Clamp(recipe.Variants, 1, 8);
                var list = new SoundEffect[count];
                for (var v = 0; v < count; v++)
                {
                    var variant = v == 0 ? recipe : recipe.WithSeed(recipe.Seed + v * 131);
                    var pcm = SfxSynth.Render(variant);
                    list[v] = new SoundEffect(SfxSynth.ToBytes(pcm), SfxSynth.SampleRate, AudioChannels.Mono);
                }

                bank._effects[id] = list;
            }

            return bank;
        }
        catch (Exception ex)
        {
            log?.Invoke($"Audio disabled: {ex.Message}");
            return null;
        }
    }

    public void Play(string id, float volume = 1f, float pan = 0f, float pitch = 0f)
    {
        if (string.IsNullOrEmpty(id) || !_effects.TryGetValue(id, out var variants) || variants.Length == 0)
            return;

        var now = _clock.Elapsed.TotalSeconds;
        if (_lastPlayed.TryGetValue(id, out var last) && now - last < MinRetrigger)
            return;
        _lastPlayed[id] = now;

        var v = Math.Clamp(volume * MasterVolume, 0f, 1f);
        if (v <= 0.005f)
            return;
        var idx = PickVariant(id, variants.Length);
        var p = Math.Clamp(pitch + ((float)_rng.NextDouble() * 2f - 1f) * PitchVariation, -1f, 1f);
        try
        {
            variants[idx].Play(v, p, Math.Clamp(pan, -1f, 1f));
        }
        catch (Exception)
        {
            // Out of voices or device lost: drop the sound, never the frame.
        }
    }

    private int PickVariant(string id, int count)
    {
        if (count <= 1)
            return 0;
        var prev = _lastVariant.TryGetValue(id, out var last) ? last : -1;
        var pick = _rng.Next(count - 1);
        if (pick >= prev && prev >= 0)
            pick++;
        _lastVariant[id] = pick;
        return pick;
    }

    public void Dispose()
    {
        foreach (var list in _effects.Values)
            foreach (var e in list)
                e.Dispose();
        _effects.Clear();
    }
}
