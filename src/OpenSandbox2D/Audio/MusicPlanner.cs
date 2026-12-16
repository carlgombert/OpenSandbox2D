using OpenSandbox2D.Story;

namespace OpenSandbox2D.Audio;

/// <summary>
/// How loud each <see cref="MusicTrack"/> should be this frame. Pure. A track fades in on its map and out off it;
/// a cutscene can duck everything (<see cref="Duck"/>) or cut it dead (<see cref="Cut"/>), and a track whose
/// <see cref="MusicTrack.SilentWhen"/> holds stops at once, no fade: the shot in Como Tap kills the song.
/// </summary>
public sealed class MusicPlanner
{
    private readonly Dictionary<string, float> _level = new(StringComparer.OrdinalIgnoreCase);
    private float _duck = 1f;
    private float _duckTarget = 1f;
    private float _duckRate;

    public float DuckLevel => _duck;

    public float LevelOf(string trackId) => _level.TryGetValue(trackId, out var v) ? v : 0f;

    /// <summary>Move the duck toward <paramref name="level"/> (0–1) over <paramref name="seconds"/>.</summary>
    public void Duck(float level, float seconds)
    {
        _duckTarget = Math.Clamp(level, 0f, 1f);
        if (seconds <= 0f)
        {
            _duck = _duckTarget;
            _duckRate = 0f;
        }
        else
        {
            _duckRate = Math.Abs(_duckTarget - _duck) / seconds;
        }
    }

    /// <summary>Silence everything now, no fade, until <see cref="Duck"/> lifts it.</summary>
    public void Cut()
    {
        Duck(0f, 0f);
        foreach (var k in _level.Keys.ToArray())
            _level[k] = 0f;
    }

    /// <summary>Back to full: the end of a cutscene.</summary>
    public void ReleaseDuck(float seconds) => Duck(1f, seconds);

    public void Update(IReadOnlyList<MusicTrack> tracks, string? mapId, IStoryState? story, bool paused, float dt)
    {
        if (_duck != _duckTarget)
        {
            var step = _duckRate <= 0f ? 1f : _duckRate * dt;
            _duck = _duck < _duckTarget ? Math.Min(_duckTarget, _duck + step) : Math.Max(_duckTarget, _duck - step);
        }

        foreach (var t in tracks)
        {
            var silenced = t.SilentWhen is not null && story is not null && t.SilentWhen.Evaluate(story);
            var current = LevelOf(t.Id);
            if (silenced)
            {
                _level[t.Id] = 0f;
                continue;
            }

            var onMap = mapId is not null && string.Equals(mapId, t.Map, StringComparison.OrdinalIgnoreCase);
            var target = onMap ? t.Volume * (paused ? 0.35f : 1f) : 0f;
            var rate = t.Volume / t.FadeSeconds * dt;
            _level[t.Id] = current < target ? Math.Min(target, current + rate) : Math.Max(target, current - rate);
        }
    }

    /// <summary>The volume to play <paramref name="trackId"/> at: its level under the duck.</summary>
    public float VolumeOf(string trackId) => LevelOf(trackId) * _duck;
}
