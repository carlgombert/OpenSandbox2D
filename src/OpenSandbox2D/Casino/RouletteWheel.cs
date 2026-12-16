namespace OpenSandbox2D.Casino;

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

    /// <summary>Pocket order clockwise around a European wheel, starting at 0.</summary>
    public static IReadOnlyList<int> WheelOrder { get; } = new[]
    {
        0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10,
        5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26
    };

    public const int PocketCount = 37;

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

    /// <summary>Layout column: 1 for 1,4,7…; 2 for 2,5,8…; 3 for 3,6,9…; 0 for zero.</summary>
    public static int ColumnOf(int number) =>
        number is >= 1 and <= 36 ? (number - 1) % 3 + 1 : 0;

    /// <summary>Index of <paramref name="number"/> in <see cref="WheelOrder"/>.</summary>
    public static int PocketIndexOf(int number)
    {
        for (var i = 0; i < WheelOrder.Count; i++)
        {
            if (WheelOrder[i] == number)
                return i;
        }

        throw new ArgumentOutOfRangeException(nameof(number));
    }

    public static int Spin(Random rng) => rng.Next(0, 37);
}
