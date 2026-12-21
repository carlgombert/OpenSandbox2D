namespace OpenSandbox2D.Seasons;

/// <summary>
/// Turns the world clock's day counter into a date (year, season, day of season), seasonal sun times and the art
/// stage. The date is <c>start + (clock day - 1) + Offset</c>: the offset is what the console and saves move, so the
/// clock's own day count (which story and schedules read) never jumps. Pure C#; host-authoritative over LAN.
/// </summary>
public sealed class GameCalendar : ISeasonSource
{
    /// <summary>Art changes in this many steps per season (early → late), at midnight.</summary>
    public const int ArtSteps = 4;

    private readonly Func<int> _clockDay;
    private readonly Func<float> _clockHour;

    public GameCalendar(CalendarConfig config, Func<int> clockDay, Func<float> clockHour)
    {
        Config = config;
        _clockDay = clockDay;
        _clockHour = clockHour;
    }

    public CalendarConfig Config { get; }

    /// <summary>Days added to the clock's day to get the calendar day. Saved and sent to LAN guests.</summary>
    public int Offset { get; private set; }

    public int DaysPerSeason => Config.DaysPerSeason;
    public int DaysPerYear => Config.DaysPerSeason * 4;

    /// <summary>Calendar days since spring 1 of year 1 (0-based).</summary>
    public int AbsoluteDay => AbsoluteFor(_clockDay());

    public CalendarDate Today => DateOf(AbsoluteDay);
    public Season CurrentSeason => Today.Season;
    public int DayOfSeason => Today.DayOfSeason;

    public float SeasonProgress
    {
        get
        {
            var hour = Math.Clamp(_clockHour(), 0f, 24f) / 24f;
            return Math.Clamp((DayOfSeason - 1 + hour) / DaysPerSeason, 0f, 0.9999f);
        }
    }

    public ClimateOdds Climate => Config.ClimateFor(CurrentSeason);

    /// <summary>What the seasonal art shows today; changes only at midnight.</summary>
    public SeasonStage Stage => StageOf(Today, DaysPerSeason);

    public SunTimes Sun => SunFor(AbsoluteDay);

    public void SetOffset(int offset) => Offset = offset;

    /// <summary>Move the calendar forward to the next <paramref name="season"/> day <paramref name="day"/> (today if it already is).</summary>
    public void SetDate(Season season, int day)
    {
        day = Math.Clamp(day, 1, DaysPerSeason);
        var target = (int)season * DaysPerSeason + day - 1;
        var now = Mod(AbsoluteDay, DaysPerYear);
        Offset += Mod(target - now, DaysPerYear);
    }

    public int AbsoluteFor(int clockDay)
    {
        var start = (int)Config.StartSeason * DaysPerSeason + Math.Clamp(Config.StartDayOfSeason, 1, DaysPerSeason) - 1;
        return Math.Max(0, start + Math.Max(1, clockDay) - 1 + Offset);
    }

    public CalendarDate DateOf(int absoluteDay)
    {
        absoluteDay = Math.Max(0, absoluteDay);
        var year = absoluteDay / DaysPerYear + 1;
        var inYear = absoluteDay % DaysPerYear;
        return new CalendarDate(year, (Season)(inYear / DaysPerSeason), inYear % DaysPerSeason + 1);
    }

    public static SeasonStage StageOf(CalendarDate date, int daysPerSeason)
    {
        var step = Math.Clamp((date.DayOfSeason - 1) * ArtSteps / Math.Max(1, daysPerSeason), 0, ArtSteps - 1);
        return new SeasonStage(date.Season, step);
    }

    /// <summary>Sunrise/sunset for a calendar day: a cosine through the year, longest at <see cref="CalendarConfig.LongestDay"/>.</summary>
    public SunTimes SunFor(int absoluteDay)
    {
        var c = Config;
        var f = (Mod(absoluteDay, DaysPerYear) + 0.5f) / DaysPerYear;
        var summer = (MathF.Cos(2f * MathF.PI * (f - c.LongestDay)) + 1f) * 0.5f;   // 1 longest day, 0 shortest
        var rise = c.SunriseLatest + (c.SunriseEarliest - c.SunriseLatest) * summer;
        var set = c.SunsetEarliest + (c.SunsetLatest - c.SunsetEarliest) * summer;
        return new SunTimes(rise, set);
    }

    private static int Mod(int a, int m) => ((a % m) + m) % m;
}

/// <summary>The season plus how far into it (0 early … <see cref="GameCalendar.ArtSteps"/>-1 late). Drives the art.</summary>
public readonly record struct SeasonStage(Season Season, int Step)
{
    /// <summary>0..1 through the season, at the middle of this step.</summary>
    public float T => (Step + 0.5f) / GameCalendar.ArtSteps;
}
