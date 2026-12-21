namespace OpenSandbox2D.Audio;

/// <summary>Everything the soundtrack needs to know this frame. Pure.</summary>
public readonly record struct SoundtrackContext(
    string Season,
    float Hour,
    string Situation,
    bool Dialogue = false,
    bool Cutscene = false,
    bool Paused = false);

/// <summary>One piece that should be sounding now, and how loud (0–1, before the player's music volume).</summary>
public readonly record struct SoundtrackVoice(int PlayId, string TrackId, string File, float Volume);

/// <summary>
/// Decides what the score plays, life-sim style. Pure, deterministic for a given <see cref="Random"/>.
/// <list type="bullet">
/// <item>One piece at a time, then a randomised silence (<see cref="SoundtrackCatalog.Gap"/>) before the next:
/// the ambience carries the gaps.</item>
/// <item>The next piece is drawn from a <see cref="ShuffleBag"/> of the tracks that fit the season, the time of
/// day and the situation; none fit (night, say) means silence.</item>
/// <item>Season and time of day are checked when a piece starts; a piece that is playing finishes.</item>
/// <item>A situation change can lower the piece (indoors), fade it out (a fight, a bar with its own music, the
/// arena) or leave it; after a silent situation the score waits a while before it comes back.</item>
/// <item>Dialogue, cutscenes, the pause menu and cutscene music cues duck it.</item>
/// </list>
/// A faded-out piece and a new one can overlap: that is the crossfade.
/// </summary>
public sealed class SoundtrackPlanner
{
    private const float SituationGainSeconds = 1.5f;

    private sealed class Voice
    {
        public required int PlayId;
        public required SoundtrackTrack Track;
        public float Envelope;
        public float Rate;
        public bool Outgoing;
    }

    private readonly SoundtrackCatalog _catalog;
    private readonly Random _rng;
    private readonly ShuffleBag _bag = new();
    private readonly List<Voice> _live = new();
    private readonly List<SoundtrackVoice> _voices = new();
    private readonly HashSet<string> _unavailable = new(StringComparer.OrdinalIgnoreCase);
    private Voice? _current;
    private string? _situation;
    private float _gap;
    private float _situationGain = 1f;
    private float _duck = 1f;
    private float _scriptDuck = 1f;
    private float _scriptDuckTarget = 1f;
    private float _scriptDuckRate;
    private int _nextPlayId = 1;

    public SoundtrackPlanner(SoundtrackCatalog catalog, Random rng)
    {
        _catalog = catalog;
        _rng = rng;
        _gap = catalog.FirstGap.Pick(rng);
    }

    /// <summary>The voices to sound this frame (a current piece and any still fading out).</summary>
    public IReadOnlyList<SoundtrackVoice> Voices => _voices;

    public string? CurrentTrackId => _current?.Track.Id;

    /// <summary>Seconds of silence left before the next piece may start.</summary>
    public float GapRemaining => _gap;

    public string? Situation => _situation;

    public float DuckLevel => _duck * _scriptDuck;

    /// <summary>Never pick this track (its file is missing or will not play).</summary>
    public void MarkUnavailable(string trackId) => _unavailable.Add(trackId);

    public void Update(in SoundtrackContext ctx, float dt)
    {
        dt = Math.Max(0f, dt);
        var rule = _catalog.Situation(ctx.Situation);
        if (_situation is null)
        {
            if (rule.Audible)
                _situationGain = rule.Volume;
        }
        else if (!string.Equals(_situation, ctx.Situation, StringComparison.OrdinalIgnoreCase))
        {
            OnSituationChanged(_catalog.Situation(_situation), rule);
        }

        _situation = ctx.Situation;
        if (rule.Audible)
            _situationGain = Approach(_situationGain, rule.Volume, dt / SituationGainSeconds);

        var duck = _catalog.Duck;
        var duckTarget = 1f;
        if (ctx.Paused)
            duckTarget = Math.Min(duckTarget, duck.Paused);
        if (ctx.Dialogue)
            duckTarget = Math.Min(duckTarget, duck.Dialogue);
        if (ctx.Cutscene)
            duckTarget = Math.Min(duckTarget, duck.Cutscene);
        _duck = Approach(_duck, duckTarget, dt / Math.Max(0.05f, duck.Seconds));
        _scriptDuck = _scriptDuckRate <= 0f ? _scriptDuckTarget : Approach(_scriptDuck, _scriptDuckTarget, _scriptDuckRate * dt);

        for (var i = _live.Count - 1; i >= 0; i--)
        {
            var v = _live[i];
            v.Envelope = Math.Clamp(v.Envelope + v.Rate * dt, 0f, 1f);
            if (v.Outgoing && v.Envelope <= 0f)
                _live.RemoveAt(i);
        }

        if (_current is null && rule.Audible && !ctx.Paused && !ctx.Cutscene)
        {
            _gap = Math.Max(0f, _gap - dt);
            if (_gap <= 0f)
                TryStart(ctx);
        }

        _voices.Clear();
        foreach (var v in _live)
        {
            var vol = v.Envelope * v.Track.Volume * _situationGain * _duck * _scriptDuck;
            _voices.Add(new SoundtrackVoice(v.PlayId, v.Track.Id, v.Track.File, Math.Clamp(vol, 0f, 1f)));
        }
    }

    /// <summary>The player reached the end of a piece: silence, then the next.</summary>
    public void NotifyEnded(int playId)
    {
        var v = _live.Find(x => x.PlayId == playId);
        if (v is null)
            return;
        _live.Remove(v);
        if (v == _current)
        {
            _current = null;
            _gap = _catalog.Gap.Pick(_rng);
        }
    }

    /// <summary>The player could not play a piece: never pick it again, and try another soon.</summary>
    public void NotifyFailed(int playId)
    {
        var v = _live.Find(x => x.PlayId == playId);
        if (v is null)
            return;
        _unavailable.Add(v.Track.Id);
        _live.Remove(v);
        if (v == _current)
        {
            _current = null;
            _gap = Math.Min(_gap, 1f);
        }
    }

    /// <summary>A cutscene cue: bring the score to <paramref name="level"/> over <paramref name="seconds"/>.</summary>
    public void ScriptDuck(float level, float seconds)
    {
        _scriptDuckTarget = Math.Clamp(level, 0f, 1f);
        _scriptDuckRate = seconds <= 0f ? 0f : Math.Abs(_scriptDuckTarget - _scriptDuck) / seconds;
        if (seconds <= 0f)
            _scriptDuck = _scriptDuckTarget;
    }

    public void ReleaseScriptDuck(float seconds) => ScriptDuck(1f, seconds);

    /// <summary>Debug: fade the current piece out; the next one follows shortly.</summary>
    public void Skip()
    {
        if (_current is not null)
            FadeOutCurrent(1.5f);
        _gap = 1f;
    }

    /// <summary>Debug: end the silence now.</summary>
    public void PlayNow() => _gap = 0f;

    /// <summary>The tracks that could start in <paramref name="ctx"/>, in catalog order.</summary>
    public IReadOnlyList<string> Eligible(in SoundtrackContext ctx)
    {
        var season = SoundtrackSeason.Normalize(ctx.Season) ?? ctx.Season;
        var daypart = _catalog.DaypartAt(ctx.Hour);
        var situation = ctx.Situation;
        return _catalog.Tracks
            .Where(t => !_unavailable.Contains(t.Id) && t.AllowsSeason(season) && t.AllowsTime(daypart) && t.AllowsSituation(situation))
            .Select(t => t.Id)
            .ToList();
    }

    private void TryStart(in SoundtrackContext ctx)
    {
        var id = _bag.Pick(Eligible(ctx), _rng);
        if (id is null)
            return;
        var track = _catalog.Tracks.First(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
        _current = new Voice { PlayId = _nextPlayId++, Track = track, Envelope = 0f, Rate = 1f / _catalog.FadeInSeconds };
        _live.Add(_current);
    }

    private void OnSituationChanged(SoundtrackSituationRule from, SoundtrackSituationRule to)
    {
        if (!from.Audible && to.Audible)
            _gap = Math.Max(_gap, (from.ResumeGapSeconds ?? _catalog.InterruptGap).Pick(_rng));

        if (_current is null)
            return;
        if (to.Audible && _current.Track.AllowsSituation(to.Id))
            return;   // same piece, just at the new situation's level
        FadeOutCurrent(to.FadeOutSeconds ?? _catalog.FadeOutSeconds);
        if (to.Audible)
            _gap = Math.Max(_gap, _catalog.InterruptGap.Pick(_rng));
    }

    private void FadeOutCurrent(float seconds)
    {
        if (_current is null)
            return;
        _current.Outgoing = true;
        _current.Rate = -1f / Math.Max(0.05f, seconds);
        _current = null;
    }

    private static float Approach(float value, float target, float step) =>
        value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
}
