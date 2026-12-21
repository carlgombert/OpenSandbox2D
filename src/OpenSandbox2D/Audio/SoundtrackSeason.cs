namespace OpenSandbox2D.Audio;

/// <summary>
/// Season names as the soundtrack uses them: spring, summer, autumn, winter. Pure. "Fall" is accepted anywhere
/// (JSON, the season system, the console) and means autumn, so either name works on both sides.
/// </summary>
public static class SoundtrackSeason
{
    public const string Spring = "spring";
    public const string Summer = "summer";
    public const string Autumn = "autumn";
    public const string Winter = "winter";

    public static readonly IReadOnlyList<string> All = [Spring, Summer, Autumn, Winter];

    /// <summary>The canonical name for <paramref name="name"/> (any case; "fall" is autumn), or null if unknown.</summary>
    public static string? Normalize(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "spring" => Spring,
        "summer" => Summer,
        "autumn" or "fall" => Autumn,
        "winter" => Winter,
        _ => null
    };

    /// <summary>
    /// Stand-in until the world has a real season: day 1 starts spring and each season lasts
    /// <paramref name="daysPerSeason"/> days, cycling.
    /// </summary>
    public static string FromDay(int day, int daysPerSeason)
    {
        var per = Math.Max(1, daysPerSeason);
        var index = (Math.Max(1, day) - 1) / per % All.Count;
        return All[index];
    }
}
