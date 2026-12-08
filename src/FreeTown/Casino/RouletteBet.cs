namespace FreeTown.Casino;

public enum RouletteBetKind
{
    Red,
    Black,
    Odd,
    Even,
    Dozen1,
    Dozen2,
    Dozen3,
    /// <summary>Single number 0–36 (see <see cref="RouletteWager.Number"/>).</summary>
    Straight,
    /// <summary>1, 4, 7 … 34.</summary>
    Column1,
    /// <summary>2, 5, 8 … 35.</summary>
    Column2,
    /// <summary>3, 6, 9 … 36.</summary>
    Column3,
    /// <summary>1–18.</summary>
    Low,
    /// <summary>19–36.</summary>
    High
}

public enum RoulettePhase
{
    Betting,
    Settled
}

/// <summary>One chip stack on the layout. <see cref="Number"/> is used only by straight bets.</summary>
public readonly record struct RouletteWager(RouletteBetKind Kind, int Number, int Amount)
{
    public static RouletteWager Outside(RouletteBetKind kind, int amount) => new(kind, -1, amount);
    public static RouletteWager StraightUp(int number, int amount) => new(RouletteBetKind.Straight, number, amount);
}

public static class RoulettePayout
{
    public static int Multiplier(RouletteBetKind kind) => kind switch
    {
        RouletteBetKind.Red or RouletteBetKind.Black or RouletteBetKind.Odd or RouletteBetKind.Even
            or RouletteBetKind.Low or RouletteBetKind.High => 1,
        RouletteBetKind.Dozen1 or RouletteBetKind.Dozen2 or RouletteBetKind.Dozen3
            or RouletteBetKind.Column1 or RouletteBetKind.Column2 or RouletteBetKind.Column3 => 2,
        RouletteBetKind.Straight => 35,
        _ => 0
    };

    public static bool Wins(RouletteBetKind kind, int number) => Wins(kind, -1, number);

    public static bool Wins(RouletteBetKind kind, int betNumber, int number) => kind switch
    {
        RouletteBetKind.Red => RouletteWheel.ColorOf(number) == RouletteColor.Red,
        RouletteBetKind.Black => RouletteWheel.ColorOf(number) == RouletteColor.Black,
        RouletteBetKind.Odd => RouletteWheel.IsOdd(number),
        RouletteBetKind.Even => RouletteWheel.IsEven(number),
        RouletteBetKind.Dozen1 => RouletteWheel.DozenOf(number) == 1,
        RouletteBetKind.Dozen2 => RouletteWheel.DozenOf(number) == 2,
        RouletteBetKind.Dozen3 => RouletteWheel.DozenOf(number) == 3,
        RouletteBetKind.Column1 => RouletteWheel.ColumnOf(number) == 1,
        RouletteBetKind.Column2 => RouletteWheel.ColumnOf(number) == 2,
        RouletteBetKind.Column3 => RouletteWheel.ColumnOf(number) == 3,
        RouletteBetKind.Low => number is >= 1 and <= 18,
        RouletteBetKind.High => number is >= 19 and <= 36,
        RouletteBetKind.Straight => betNumber == number,
        _ => false
    };

    public static bool Wins(in RouletteWager wager, int number) => Wins(wager.Kind, wager.Number, number);

    /// <summary>Total returned to wallet on a win (stake + winnings).</summary>
    public static int ReturnOnWin(int stake, RouletteBetKind kind) =>
        stake + stake * Multiplier(kind);

    public static string LabelEn(RouletteBetKind kind) => kind switch
    {
        RouletteBetKind.Red => "Red",
        RouletteBetKind.Black => "Black",
        RouletteBetKind.Odd => "Odd",
        RouletteBetKind.Even => "Even",
        RouletteBetKind.Dozen1 => "1st 12",
        RouletteBetKind.Dozen2 => "2nd 12",
        RouletteBetKind.Dozen3 => "3rd 12",
        RouletteBetKind.Column1 or RouletteBetKind.Column2 or RouletteBetKind.Column3 => "2 to 1",
        RouletteBetKind.Low => "1-18",
        RouletteBetKind.High => "19-36",
        RouletteBetKind.Straight => "Number",
        _ => "?"
    };

    public static string LabelRu(RouletteBetKind kind) => kind switch
    {
        RouletteBetKind.Red => "Красное",
        RouletteBetKind.Black => "Чёрное",
        RouletteBetKind.Odd => "Нечёт",
        RouletteBetKind.Even => "Чёт",
        RouletteBetKind.Dozen1 => "1-я 12",
        RouletteBetKind.Dozen2 => "2-я 12",
        RouletteBetKind.Dozen3 => "3-я 12",
        RouletteBetKind.Column1 or RouletteBetKind.Column2 or RouletteBetKind.Column3 => "2 к 1",
        RouletteBetKind.Low => "1-18",
        RouletteBetKind.High => "19-36",
        RouletteBetKind.Straight => "Число",
        _ => "?"
    };
}
