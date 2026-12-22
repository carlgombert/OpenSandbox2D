using Microsoft.Xna.Framework.Audio;

namespace OpenSandbox2D.Audio;

/// <summary>
/// Plays seamless looping ambient beds — loaded from sourced 16-bit PCM WAV files when configured or synthesized
/// via <see cref="AmbientSynth"/> — plus sparse distant night wildlife calls (owls) via <see cref="NightWildlifePlanner"/>.
/// Smoothly crossfades gains using <see cref="AmbientPlanner"/>. Disposes cleanly; silent when audio is off.
/// </summary>
public sealed class AmbientMixer : IDisposable
{
    private const float SilenceCutoff = 0.004f;
    private static readonly string[] OwlFiles =
    [
        "audio/ambient/night_owl_1.wav",
        "audio/ambient/night_owl_2.wav"
    ];

    private readonly Dictionary<string, (SoundEffect Effect, SoundEffectInstance Instance, float Gain)> _channels = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SoundEffect> _owlCalls = new();
    private readonly AmbientPlanner _planner = new();
    private NightWildlifePlanner _wildlife = new();

    public float MasterVolume { get; set; } = 0.7f;
    public int Count => _channels.Count;

    private AmbientMixer()
    {
    }

    public static AmbientMixer? TryCreate(
        IReadOnlyDictionary<string, AmbientRecipe> recipes,
        Action<string>? log = null,
        string? contentDir = null)
    {
        try
        {
            var mixer = new AmbientMixer();
            foreach (var (id, recipe) in recipes)
            {
                SoundEffect effect;
                var gain = 1f;
                if (!string.IsNullOrWhiteSpace(contentDir) &&
                    !string.IsNullOrWhiteSpace(recipe.File) &&
                    TryLoadWav(Path.Combine(contentDir, recipe.File), recipe.File, log) is { } loaded)
                {
                    effect = loaded;
                    gain = Math.Clamp(recipe.FileGain, 0f, 1f);
                }
                else
                {
                    var pcm = AmbientSynth.Render(recipe);
                    effect = new SoundEffect(SfxSynth.ToBytes(pcm), AmbientSynth.SampleRate, AudioChannels.Mono);
                }

                var inst = effect.CreateInstance();
                inst.IsLooped = true;
                inst.Volume = 0f;
                mixer._channels[id] = (effect, inst, gain);
            }

            if (!string.IsNullOrWhiteSpace(contentDir))
            {
                foreach (var rel in OwlFiles)
                {
                    if (TryLoadWav(Path.Combine(contentDir, rel), rel, log) is { } owl)
                        mixer._owlCalls.Add(owl);
                }

                if (mixer._owlCalls.Count > 0)
                    mixer._wildlife = new NightWildlifePlanner(mixer._owlCalls.Count);
            }

            return mixer;
        }
        catch (Exception ex)
        {
            log?.Invoke($"Ambient audio disabled: {ex.Message}");
            return null;
        }
    }

    public void Update(in AmbientContext context, float dt)
    {
        _planner.Update(in context, dt);
        var master = Math.Clamp(MasterVolume, 0f, 1f);
        foreach (var (id, (_, inst, gain)) in _channels)
        {
            var vol = Math.Clamp(_planner.LevelOf(id) * gain * master, 0f, 1f);
            try
            {
                if (vol <= SilenceCutoff)
                {
                    if (inst.State == SoundState.Playing)
                        inst.Pause();
                    inst.Volume = 0f;
                }
                else
                {
                    inst.Volume = vol;
                    if (inst.State != SoundState.Playing)
                        inst.Play();
                }
            }
            catch (Exception)
            {
                // Device lost or mixer full: drop smoothly, never crash the frame.
            }
        }

        if (_owlCalls.Count > 0 && master > SilenceCutoff && _wildlife.Update(in context, dt) is { } call)
        {
            var idx = Math.Clamp(call.VariantIndex, 0, _owlCalls.Count - 1);
            var vol = Math.Clamp(call.Volume * master, 0f, 1f);
            if (vol > SilenceCutoff)
            {
                try
                {
                    _owlCalls[idx].Play(vol, Math.Clamp(call.Pitch, -1f, 1f), Math.Clamp(call.Pan, -1f, 1f));
                }
                catch (Exception)
                {
                }
            }
        }
    }

    private static SoundEffect? TryLoadWav(string path, string label, Action<string>? log)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            var bytes = File.ReadAllBytes(path);
            var pcm = WavPcm.Parse(bytes, label);
            var channels = pcm.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono;
            var frames = pcm.DataLength / pcm.BlockAlign;
            return new SoundEffect(bytes, pcm.DataOffset, pcm.DataLength, pcm.SampleRate, channels, 0, frames);
        }
        catch (Exception ex)
        {
            log?.Invoke($"Ambient file '{label}' skipped: {ex.Message}");
            return null;
        }
    }

    public void Dispose()
    {
        foreach (var (_, (effect, inst, _)) in _channels)
        {
            try
            {
                inst.Stop();
            }
            catch (Exception)
            {
            }

            inst.Dispose();
            effect.Dispose();
        }

        _channels.Clear();
        foreach (var owl in _owlCalls)
            owl.Dispose();
        _owlCalls.Clear();
    }
}
