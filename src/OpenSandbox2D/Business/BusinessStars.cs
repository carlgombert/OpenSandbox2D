namespace OpenSandbox2D.Business;

/// <summary>
/// Star rating maths for owned businesses. Buzz only ever goes up, so a business never loses a star:
/// leaving it alone keeps its income where it is. Pure C#.
/// </summary>
public static class BusinessStars
{
    public const int MaxStars = 5;

    /// <summary>Lifetime buzz needed to reach each star (index = stars - 1).</summary>
    private static readonly int[] Thresholds = { 0, 100, 300, 650, 1200 };

    /// <summary>Daily profit multiplier per star.</summary>
    private static readonly double[] ProfitMult = { 0.6, 0.85, 1.1, 1.4, 1.8 };

    /// <summary>Share of market cap a 1.0× business earns per day.</summary>
    public const double DailyProfitRate = 0.003;

    /// <summary>The safe holds at most this many days of profit; collect now and then.</summary>
    public const int SafeDays = 10;

    public static int StarsFor(int buzz)
    {
        var stars = 1;
        for (var i = 1; i < Thresholds.Length; i++)
        {
            if (buzz >= Thresholds[i])
                stars = i + 1;
        }
        return stars;
    }

    public static double ProfitMultiplier(int stars) => ProfitMult[Math.Clamp(stars, 1, MaxStars) - 1];

    /// <summary>Buzz at the start of the current star and at the next one (equal at five stars).</summary>
    public static (int From, int To) StarBand(int buzz)
    {
        var s = StarsFor(buzz);
        var from = Thresholds[s - 1];
        var to = s >= MaxStars ? from : Thresholds[s];
        return (from, to);
    }

    /// <summary>0..1 progress toward the next star (1 at five stars).</summary>
    public static float Progress(int buzz)
    {
        var (from, to) = StarBand(buzz);
        return to <= from ? 1f : Math.Clamp((buzz - from) / (float)(to - from), 0f, 1f);
    }

    /// <summary>
    /// Customers walking in per in-game hour, for the shop camera and the day's tally. Shops are quiet at night,
    /// busy at lunch and in the early evening, and busier with every star.
    /// </summary>
    public static double CustomersPerHour(int stars, float hour)
    {
        var h = ((hour % 24f) + 24f) % 24f;
        double curve = h switch
        {
            < 7f => 0.08,
            < 9f => 0.45,
            < 11.5f => 0.7,
            < 14f => 1.25,
            < 17f => 0.8,
            < 20f => 1.1,
            < 22f => 0.55,
            _ => 0.15
        };
        return curve * (4.0 + stars * 2.5);
    }

    /// <summary>Customers so far today (whole hours plus the running one).</summary>
    public static int CustomersToday(int stars, float hour)
    {
        var total = 0.0;
        var whole = (int)Math.Floor(Math.Clamp(hour, 0f, 24f));
        for (var h = 0; h < whole; h++)
            total += CustomersPerHour(stars, h + 0.5f);
        total += CustomersPerHour(stars, whole + 0.5f) * (hour - whole);
        return (int)Math.Round(total);
    }
}
