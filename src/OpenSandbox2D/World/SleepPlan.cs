namespace OpenSandbox2D.World;

/// <summary>
/// Choosing when to wake up in bed. Pure: whole hours on a 24-hour clock, and how the choice reads to the player
/// ("8 h of sleep, tomorrow morning"). The world clock wakes you at the next time it reads the chosen hour.
/// </summary>
public static class SleepPlan
{
    public const int DefaultWakeHour = (int)SleepTransition.WakeHour;

    public static int Wrap(int hour) => ((hour % 24) + 24) % 24;

    public static string Clock(int hour) => $"{Wrap(hour):00}:00";

    /// <summary>Hours of sleep from <paramref name="now"/> to the next <paramref name="wakeHour"/> (never zero).</summary>
    public static float HoursOfSleep(float now, int wakeHour) => SleepTransition.HoursUntilWake(now, Wrap(wakeHour));

    /// <summary>True when waking at <paramref name="wakeHour"/> means the clock passes midnight first.</summary>
    public static bool NextDay(float now, int wakeHour)
    {
        var h = now % 24f;
        if (h < 0f)
            h += 24f;
        return Wrap(wakeHour) <= h;
    }

    /// <summary>"this evening", "tonight", "tomorrow morning"...</summary>
    public static string WhenLabel(float now, int wakeHour)
    {
        var h = Wrap(wakeHour);
        var part = PartOfDay(h);
        if (!NextDay(now, h))
            return part switch
            {
                "morning" => "this morning",
                "afternoon" => "this afternoon",
                "evening" => "this evening",
                _ => "tonight"
            };
        // small hours after an evening: still the same night
        if (part == "night" && h < 5 && now % 24f >= 12f)
            return "tonight";
        return "tomorrow " + part;
    }

    /// <summary>"8 h of sleep" (or "8 h 30 min" when the clock is between hours).</summary>
    public static string DurationLabel(float now, int wakeHour)
    {
        var minutes = (int)MathF.Round(HoursOfSleep(now, wakeHour) * 60f);
        var (hh, mm) = (minutes / 60, minutes % 60);
        if (hh == 0)
            return $"{mm} min of sleep";
        return mm == 0 ? $"{hh} h of sleep" : $"{hh} h {mm} min of sleep";
    }

    public static string PartOfDay(int hour) => Wrap(hour) switch
    {
        >= 5 and < 12 => "morning",
        >= 12 and < 17 => "afternoon",
        >= 17 and < 21 => "evening",
        _ => "night"
    };
}
