using Microsoft.Xna.Framework.Audio;

namespace OpenSandbox2D.Audio;

/// <summary>
/// Sounds what <see cref="SoundtrackPlanner"/> decides: each voice streams its WAV from disk through a
/// <see cref="DynamicSoundEffectInstance"/>, a few short buffers ahead, at the planner's volume times
/// <see cref="MasterVolume"/>. A file that is missing or will not play is logged and skipped. Never throws into
/// the frame.
/// </summary>
public sealed class SoundtrackPlayer : IDisposable
{
    private const int FramesPerBuffer = 16384;   // ~0.37 s at 44.1 kHz
    private const int BuffersAhead = 4;

    private sealed class Channel
    {
        public required WavStreamReader Reader;
        public required DynamicSoundEffectInstance Instance;
        public required byte[][] Buffers;
        public int NextBuffer;
    }

    private readonly Dictionary<int, Channel> _streams = new();
    private readonly HashSet<int> _seen = new();
    private readonly string _contentDir;
    private readonly Action<string>? _log;

    public SoundtrackPlanner Planner { get; }
    public SoundtrackCatalog Catalog { get; }
    public float MasterVolume { get; set; } = 0.42f;
    public int PlayableTracks { get; }

    public SoundtrackPlayer(SoundtrackCatalog catalog, string contentDir, Action<string>? log, Random? rng = null)
    {
        Catalog = catalog;
        _contentDir = contentDir;
        _log = log;
        Planner = new SoundtrackPlanner(catalog, rng ?? new Random());
        var missing = new List<string>();
        foreach (var t in catalog.Tracks)
        {
            if (File.Exists(Path.Combine(contentDir, SoundtrackCatalog.PlayableFile(t.File))))
                continue;
            Planner.MarkUnavailable(t.Id);
            missing.Add(t.File);
        }

        PlayableTracks = catalog.Tracks.Count - missing.Count;
        if (missing.Count > 0)
            log?.Invoke($"Soundtrack: {missing.Count} track(s) have no playable WAV yet ({string.Join(", ", missing)}). " +
                        "Build on macOS or run scripts/convert-music.sh.");
    }

    public void Update(in SoundtrackContext ctx, float dt)
    {
        Planner.Update(in ctx, dt);
        var master = Math.Clamp(MasterVolume, 0f, 1f);
        _seen.Clear();
        foreach (var v in Planner.Voices)
        {
            _seen.Add(v.PlayId);
            if (!_streams.TryGetValue(v.PlayId, out var s))
            {
                s = TryOpen(v);
                if (s is null)
                {
                    Planner.NotifyFailed(v.PlayId);
                    continue;
                }

                _streams[v.PlayId] = s;
            }

            try
            {
                s.Instance.Volume = Math.Clamp(v.Volume * master, 0f, 1f);
                Feed(s);
                if (s.Instance.State != SoundState.Playing && s.Instance.PendingBufferCount > 0)
                    s.Instance.Play();
                if (s.Reader.AtEnd && s.Instance.PendingBufferCount == 0)
                {
                    Close(v.PlayId);
                    Planner.NotifyEnded(v.PlayId);
                }
            }
            catch (Exception ex)
            {
                _log?.Invoke($"Soundtrack '{v.TrackId}' stopped: {ex.Message}");
                Close(v.PlayId);
                Planner.NotifyFailed(v.PlayId);
            }
        }

        // Voices the planner let go of (faded out): stop their streams.
        foreach (var id in _streams.Keys.Where(id => !_seen.Contains(id)).ToList())
            Close(id);
    }

    private Channel? TryOpen(in SoundtrackVoice v)
    {
        WavStreamReader? reader = null;
        try
        {
            reader = WavStreamReader.Open(Path.Combine(_contentDir, SoundtrackCatalog.PlayableFile(v.File)));
            var f = reader.Format;
            var inst = new DynamicSoundEffectInstance(f.SampleRate, f.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono);
            var buffers = new byte[BuffersAhead + 1][];
            for (var i = 0; i < buffers.Length; i++)
                buffers[i] = new byte[FramesPerBuffer * f.BlockAlign];
            var s = new Channel { Reader = reader, Instance = inst, Buffers = buffers };
            inst.Volume = 0f;
            Feed(s);
            inst.Play();
            _log?.Invoke($"Soundtrack: playing '{v.TrackId}' ({f.DurationSeconds:0}s)");
            return s;
        }
        catch (Exception ex)
        {
            reader?.Dispose();
            _log?.Invoke($"Soundtrack '{v.TrackId}' disabled: {ex.Message}");
            return null;
        }
    }

    private static void Feed(Channel s)
    {
        while (!s.Reader.AtEnd && s.Instance.PendingBufferCount < BuffersAhead)
        {
            var buf = s.Buffers[s.NextBuffer];
            s.NextBuffer = (s.NextBuffer + 1) % s.Buffers.Length;
            var n = s.Reader.Read(buf);
            if (n <= 0)
                break;
            s.Instance.SubmitBuffer(buf, 0, n);
        }
    }

    private void Close(int playId)
    {
        if (!_streams.Remove(playId, out var s))
            return;
        try
        {
            s.Instance.Stop();
        }
        catch (Exception)
        {
        }

        s.Instance.Dispose();
        s.Reader.Dispose();
    }

    public void Dispose()
    {
        foreach (var id in _streams.Keys.ToList())
            Close(id);
    }
}
