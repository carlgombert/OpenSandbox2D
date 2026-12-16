using Microsoft.Xna.Framework.Audio;

namespace OpenSandbox2D.Audio;

/// <summary>
/// Plays seamless looping ambient beds baked from <see cref="AmbientRecipe"/>s and smoothly
/// crossfades their volumes using <see cref="AmbientPlanner"/>. Disposes cleanly; silent when audio is off.
/// </summary>
public sealed class AmbientMixer : IDisposable
{
    private const float SilenceCutoff = 0.004f;

    private readonly Dictionary<string, (SoundEffect Effect, SoundEffectInstance Instance)> _channels = new(StringComparer.OrdinalIgnoreCase);
    private readonly AmbientPlanner _planner = new();

    public float MasterVolume { get; set; } = 0.7f;
    public int Count => _channels.Count;

    private AmbientMixer()
    {
    }

    public static AmbientMixer? TryCreate(IReadOnlyDictionary<string, AmbientRecipe> recipes, Action<string>? log = null)
    {
        try
        {
            var mixer = new AmbientMixer();
            foreach (var (id, recipe) in recipes)
            {
                var pcm = AmbientSynth.Render(recipe);
                var effect = new SoundEffect(SfxSynth.ToBytes(pcm), AmbientSynth.SampleRate, AudioChannels.Mono);
                var inst = effect.CreateInstance();
                inst.IsLooped = true;
                inst.Volume = 0f;
                mixer._channels[id] = (effect, inst);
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
        foreach (var (id, (_, inst)) in _channels)
        {
            var vol = Math.Clamp(_planner.LevelOf(id) * master, 0f, 1f);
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
    }

    public void Dispose()
    {
        foreach (var (_, (effect, inst)) in _channels)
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
    }
}
