namespace FreeTown.Casino;

public enum RouletteColor
{
    Green,
    Red,
    Black
}

/// <summary>European single-zero wheel helpers (0–36).</summary>
public static class RouletteWheel
{
    private static readonly HashSet<int> RedNumbers = new()
    {
        1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36
    };

    public static RouletteColor ColorOf(int number)
    {
        if (number is < 0 or > 36)
            throw new ArgumentOutOfRangeException(nameof(number));
        if (number == 0)
            return RouletteColor.Green;
        return RedNumbers.Contains(number) ? RouletteColor.Red : RouletteColor.Black;
    }

    public static bool IsOdd(int number) => number is >= 1 and <= 36 && number % 2 == 1;

    public static bool IsEven(int number) => number is >= 1 and <= 36 && number % 2 == 0;

    public static int DozenOf(int number)
    {
        if (number is >= 1 and <= 12)
            return 1;
        if (number is >= 13 and <= 24)
            return 2;
        if (number is >= 25 and <= 36)
            return 3;
        return 0;
    }

    public static int Spin(Random rng) => rng.Next(0, 37);
}
