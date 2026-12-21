using OpenSandbox2D.Net;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D;

/// <summary>
/// Calendar, seasonal day length, high-fidelity seasonal art updates, and console commands.
/// Exposes <see cref="Seasons"/> (<see cref="ISeasonSource"/>) for parallel weather and music systems.
/// </summary>
public partial class Game1
{
    private GameCalendar _calendar = null!;
    private SeasonStage? _appliedSeasonStage;

    /// <summary>Read-only season view for Weather, Music, and gameplay consumers.</summary>
    public ISeasonSource Seasons => _calendar;

    private void LoadSeasons()
    {
        var cfg = CalendarConfig.LoadFromFile(Path.Combine(_dataDir, "seasons.json"));
        _calendar = new GameCalendar(cfg, () => _clock.Day, () => _clock.Hour);
        ApplyHarnessSeason();
        _log.Info($"Calendar: {_calendar.Today.Long} ({_calendar.DaysPerSeason} days/season, sun {_calendar.Sun.Sunrise:0.0}..{_calendar.Sun.Sunset:0.0})");
    }

    private void ReloadSeasons()
    {
        var prevOffset = _calendar?.Offset ?? 0;
        var cfg = CalendarConfig.LoadFromFile(Path.Combine(_dataDir, "seasons.json"));
        _calendar = new GameCalendar(cfg, () => _clock.Day, () => _clock.Hour);
        _calendar.SetOffset(prevOffset);
        ApplyHarnessSeason();
        SyncSeasonStage(force: true);
    }

    private void ApplyHarnessSeason()
    {
        if (string.IsNullOrWhiteSpace(_harness.Season))
            return;

        var parts = _harness.Season.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !SeasonNames.TryParse(parts[0], out var season))
        {
            _log.Error($"Harness: unknown season '{_harness.Season}'");
            return;
        }

        // Default to mid-season day so seasonal character (blossoms, peak fall foliage, winter snowpack) reads clearly.
        var defaultDay = Math.Max(1, _calendar.DaysPerSeason / 2);
        var day = parts.Length > 1 && int.TryParse(parts[1], out var d) ? d : defaultDay;
        _calendar.SetDate(season, day);
    }

    /// <summary>Maps real clock hour to the keyframe hour space using today's seasonal sunrise/sunset.</summary>
    private float SeasonalLightingHour(float rawHour)
    {
        if (_calendar is null)
            return rawHour;
        return DaylightCurve.ToBaseHour(rawHour, _calendar.Sun, _calendar.Config.BaseSunrise, _calendar.Config.BaseSunset);
    }

    /// <summary>
    /// Applies the current seasonal art stage to outdoor ground, props, silhouettes, decals, and sky backdrops
    /// whenever the calendar crosses into a new stage (at midnight, after sleep/save/LAN/console changes).
    /// </summary>
    private void SyncSeasonStage(bool force = false)
    {
        if (_calendar is null)
            return;

        var stage = _calendar.Stage;
        if (!force && _appliedSeasonStage == stage)
            return;
        _appliedSeasonStage = stage;

        if (_ground is not null)
            _ground.SeasonStage = stage;
        if (_props is not null)
            _props.ApplySeason(stage);
        if (_decals is not null)
            _decals.ApplySeason(stage);
        if (_backdrops is not null)
            _backdrops.CurrentSeason = stage.Season;
        if (_shadows is not null && _props is not null)
            _shadows.BakePropSilhouettes(_props.Defs.Values, _renderFx.SunDirX, _renderFx.SunDirY, _renderFx.Flatten, _props.CurrentPixels);

        if (_scenes.Current is WorldScene world)
        {
            world.RefreshSeasonVisuals();
            world.RebakeGroundFx(_renderFx);
        }
    }

    private string OnConsoleSeason(string[] args)
    {
        if (_calendar is null)
            return "season: unavailable";

        if (args.Length == 0)
        {
            var sun = _calendar.Sun;
            var cl = _calendar.Climate;
            return $"{_calendar.Today.Long} | sun {sun.Sunrise:0.0}h-{sun.Sunset:0.0}h | snow {cl.Snow:0%} rain {cl.Rain:0%}";
        }

        if (IsLanGuest)
            return "season: only the host can change the season";

        if (args[0].StartsWith("+", StringComparison.Ordinal) && int.TryParse(args[0][1..], out var deltaDays))
        {
            _calendar.SetOffset(_calendar.Offset + deltaDays);
        }
        else if (SeasonNames.TryParse(args[0], out var season))
        {
            var day = args.Length >= 2 && int.TryParse(args[1], out var d) ? d : 1;
            _calendar.SetDate(season, day);
        }
        else if (int.TryParse(args[0], out var dayInSeason))
        {
            _calendar.SetDate(_calendar.CurrentSeason, dayInSeason);
        }
        else
        {
            return "usage: season | season <spring|summer|fall|winter> [day] | date +<days>";
        }

        SyncSeasonStage(force: true);
        SyncLightingFromClock();
        if (IsLanHost && _netHost is not null)
            _netHost.Broadcast(new ClockMessage(_clock.Day, _clock.Hour, _calendar.Offset));
        return $"{_calendar.Today.Long} (sun {_calendar.Sun.Sunrise:0.0}h-{_calendar.Sun.Sunset:0.0}h)";
    }
}
