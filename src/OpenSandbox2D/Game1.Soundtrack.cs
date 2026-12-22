using OpenSandbox2D.Audio;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D;

/// <summary>
/// Host glue for the soundtrack (content/data/soundtrack.json): builds the situation and season each frame for
/// <see cref="SoundtrackPlayer"/>, forwards cutscene music cues, and handles the <c>music</c> debug command.
/// </summary>
public partial class Game1
{
    private SoundtrackPlayer? _soundtrack;
    private int _violenceSeen;
    private WorldScene? _violenceWorld;
    private float _secondsSinceViolence = float.MaxValue;
    private string? _soundtrackSeasonOverride;
    private SoundtrackContext _soundtrackCtx;

    private void LoadSoundtrack()
    {
        try
        {
            var catalog = SoundtrackCatalog.LoadFromFile(Path.Combine(_dataDir, "soundtrack.json"));
            _soundtrack = new SoundtrackPlayer(catalog, Path.Combine(_repoRoot, "content"), _log.Info);
            _log.Info($"Soundtrack: {_soundtrack.PlayableTracks}/{catalog.Tracks.Count} tracks playable");
        }
        catch (Exception ex)
        {
            _log.Error($"Soundtrack disabled: {ex.Message}");
            _soundtrack = null;
        }
    }

    /// <summary>
    /// The season the score follows: reads the live <see cref="Seasons"/> calendar (unless overridden by
    /// <c>music season</c>). Both "fall" and "autumn" normalize cleanly inside <see cref="SoundtrackPlanner"/>.
    /// </summary>
    private string SoundtrackSeasonNow() =>
        _soundtrackSeasonOverride
        ?? (_calendar is not null
            ? SeasonNames.Id(_calendar.CurrentSeason)
            : SoundtrackSeason.FromDay(_clock.Day, _soundtrack?.Catalog.FallbackDaysPerSeason ?? 28));

    private void ResetSoundtrackSession()
    {
        _violenceWorld = null;
        _violenceSeen = 0;
        _secondsSinceViolence = float.MaxValue;
    }

    private void UpdateSoundtrack(float dt, bool paused)
    {
        if (_soundtrack is null)
            return;

        var world = _scenes.Current as WorldScene;
        if (!ReferenceEquals(world, _violenceWorld))
        {
            _violenceWorld = world;   // another map: its count starts afresh, that is not a fight
            _violenceSeen = world?.ViolenceCount ?? 0;
        }

        if (world is not null && world.ViolenceCount != _violenceSeen)
        {
            _violenceSeen = world.ViolenceCount;
            _secondsSinceViolence = 0f;
        }
        else if (_secondsSinceViolence < float.MaxValue)
        {
            _secondsSinceViolence += dt;
        }

        var cutsceneId = _cutscene.Active ? _cutscene.Script?.Id : null;
        var input = new SoundtrackSituationInput(
            InTitle: _scenes.Current is TitleScene,
            MapId: world?.Map.Id,
            CutsceneId: cutsceneId,
            ArenaRunning: world is not null ? InArenaForAudio(world.Map.Id) : IsArenaMatchRunning,
            CasinoTableOpen: world?.IsCasinoOpen ?? false,
            WantedStars: world is not null && _police.Enabled ? _police.GetState(world.Player.PlayerId).Stars : 0,
            SecondsSinceViolence: _secondsSinceViolence);
        var catalog = _soundtrack.Catalog;
        var situation = SoundtrackSituation.Resolve(in input, catalog);
        var mappedCutscene = SoundtrackSituation.Lookup(catalog.Cutscenes, cutsceneId) is not null;
        _soundtrackCtx = new SoundtrackContext(
            SoundtrackSeasonNow(),
            SeasonalLightingHour(_clock.Hour),
            situation,
            Dialogue: _dialogue.IsActive,
            Cutscene: _cutscene.Active && !mappedCutscene,
            Paused: paused);
        _soundtrack.Update(in _soundtrackCtx, dt);
    }

    /// <summary><c>music [status|skip|now|season &lt;name|auto&gt;]</c></summary>
    private string OnConsoleMusic(string[] args)
    {
        if (_soundtrack is not { } st)
            return "music: soundtrack is off";
        var p = st.Planner;
        switch (args.Length == 0 ? "status" : args[0].ToLowerInvariant())
        {
            case "skip":
                p.Skip();
                return "music: skipping to the next piece";
            case "now":
                p.PlayNow();
                return "music: ending the silence";
            case "season" when args.Length > 1:
                if (args[1].Equals("auto", StringComparison.OrdinalIgnoreCase))
                {
                    _soundtrackSeasonOverride = null;
                    return $"music: season follows the world ({SoundtrackSeasonNow()})";
                }

                if (SoundtrackSeason.Normalize(args[1]) is not { } season)
                    return "usage: music season spring|summer|autumn|fall|winter|auto";
                _soundtrackSeasonOverride = season;
                return $"music: season {season}";
            case "status":
                var eligible = p.Eligible(in _soundtrackCtx);
                return $"music: {p.CurrentTrackId ?? "silence"} gap={p.GapRemaining:0}s season={_soundtrackCtx.Season} " +
                       $"time={st.Catalog.DaypartAt(_soundtrackCtx.Hour)} at={_soundtrackCtx.Situation} " +
                       $"duck={p.DuckLevel:0.00} fits={eligible.Count}";
            default:
                return "usage: music [status|skip|now|season <name|auto>]";
        }
    }
}
