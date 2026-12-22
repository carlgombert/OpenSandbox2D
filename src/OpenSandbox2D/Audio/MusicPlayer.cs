using OpenSandbox2D.Story;
using Microsoft.Xna.Framework.Audio;

namespace OpenSandbox2D.Audio;

/// <summary>
/// Plays the recorded songs of <see cref="MusicCatalog"/> (WAV files under content/), looping each from its start
/// offset, at the volumes <see cref="MusicPlanner"/> sets. Files are read off the main thread; a song that is
/// missing or will not parse is logged and stays silent. Never throws into the frame.
/// </summary>
public sealed class MusicPlayer : IDisposable
{
    private const float SilenceCutoff = 0.004f;

    private sealed class Channel
    {
        public required MusicTrack Track;
        public Task<(byte[] Bytes, WavPcm Pcm)?>? Loading;
        public SoundEffect? Effect;
        public SoundEffectInstance? Instance;
        public bool Failed;
    }

    private readonly List<Channel> _channels = new();
    private readonly MusicCatalog _catalog;
    private readonly Action<string>? _log;

    public MusicPlanner Planner { get; } = new();
    public float MasterVolume { get; set; } = 0.49f;

    public MusicPlayer(MusicCatalog catalog, string contentDir, Action<string>? log)
    {
        _catalog = catalog;
        _log = log;
        foreach (var t in catalog.Tracks)
        {
            var path = Path.Combine(contentDir, t.File);
            var ch = new Channel { Track = t };
            if (!File.Exists(path))
            {
                ch.Failed = true;
                log?.Invoke($"Music '{t.Id}': {t.File} not found, the song stays silent.");
            }
            else
            {
                ch.Loading = Task.Run<(byte[] Bytes, WavPcm Pcm)?>(() =>
                {
                    var bytes = File.ReadAllBytes(path);
                    var pcm = WavPcm.Parse(bytes, t.File);
                    if (t.LowPassHz is { } cutoffHz)
                    {
                        var (offset, length) = pcm.From(t.StartSeconds);
                        pcm.ApplyLowPass(bytes.AsSpan(offset, length), cutoffHz);
                    }

                    return (bytes, pcm);
                });
            }

            _channels.Add(ch);
        }
    }

    public int Count => _channels.Count;

    public void Update(string? mapId, IStoryState? story, bool paused, float dt)
    {
        Planner.Update(_catalog.Tracks, mapId, story, paused, dt);
        var master = Math.Clamp(MasterVolume, 0f, 1f);
        foreach (var ch in _channels)
        {
            var vol = Math.Clamp(Planner.VolumeOf(ch.Track.Id) * master, 0f, 1f);
            if (vol > SilenceCutoff && ch.Instance is null && !ch.Failed)
                TryOpen(ch);
            var inst = ch.Instance;
            if (inst is null)
                continue;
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
                // Device lost or mixer full: drop the song, never the frame.
            }
        }
    }

    /// <summary>Build the sound once its file is read: on the main thread, the audio device's own.</summary>
    private void TryOpen(Channel ch)
    {
        if (ch.Loading is not { IsCompleted: true } loading)
            return;
        ch.Loading = null;
        try
        {
            if (loading.Result is not { } read)
                throw new InvalidDataException("unreadable");
            var (offset, length) = read.Pcm.From(ch.Track.StartSeconds);
            var frames = length / read.Pcm.BlockAlign;
            ch.Effect = new SoundEffect(read.Bytes, offset, length, read.Pcm.SampleRate,
                read.Pcm.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono, 0, frames);
            ch.Instance = ch.Effect.CreateInstance();
            ch.Instance.IsLooped = true;
            ch.Instance.Volume = 0f;
            _log?.Invoke($"Music '{ch.Track.Id}': {read.Pcm.DurationSeconds:0}s, looping from {ch.Track.StartSeconds:0}s");
        }
        catch (Exception ex)
        {
            ch.Failed = true;
            _log?.Invoke($"Music '{ch.Track.Id}' disabled: {(ex as AggregateException)?.InnerException?.Message ?? ex.Message}");
        }
    }

    public void Dispose()
    {
        foreach (var ch in _channels)
        {
            try
            {
                ch.Instance?.Stop();
            }
            catch (Exception)
            {
            }

            ch.Instance?.Dispose();
            ch.Effect?.Dispose();
        }

        _channels.Clear();
    }
}
