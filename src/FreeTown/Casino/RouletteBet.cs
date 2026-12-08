namespace FreeTown.Casino;

public enum RouletteBetKind
{
    Red,
    Black,
    Odd,
    Even,
    Dozen1,
    Dozen2,
    Dozen3
}

public enum RoulettePhase
{
    Betting,
    Settled
}

public static class RoulettePayout
{
    public static int Multiplier(RouletteBetKind kind) => kind switch
    {
        RouletteBetKind.Red or RouletteBetKind.Black or RouletteBetKind.Odd or RouletteBetKind.Even => 1,
        RouletteBetKind.Dozen1 or RouletteBetKind.Dozen2 or RouletteBetKind.Dozen3 => 2,
        _ => 0
    };

    public static bool Wins(RouletteBetKind kind, int number) => kind switch
    {
        RouletteBetKind.Red => RouletteWheel.ColorOf(number) == RouletteColor.Red,
        RouletteBetKind.Black => RouletteWheel.ColorOf(number) == RouletteColor.Black,
        RouletteBetKind.Odd => RouletteWheel.IsOdd(number),
        RouletteBetKind.Even => RouletteWheel.IsEven(number),
        RouletteBetKind.Dozen1 => RouletteWheel.DozenOf(number) == 1,
        RouletteBetKind.Dozen2 => RouletteWheel.DozenOf(number) == 2,
        RouletteBetKind.Dozen3 => RouletteWheel.DozenOf(number) == 3,
        _ => false
    };

    /// <summary>Total returned to wallet on a win (stake + winnings).</summary>
    public static int ReturnOnWin(int stake, RouletteBetKind kind) =>
        stake + stake * Multiplier(kind);

    public static string LabelEn(RouletteBetKind kind) => kind switch
    {
        RouletteBetKind.Red => "Red",
        RouletteBetKind.Black => "Black",
        RouletteBetKind.Odd => "Odd",
        RouletteBetKind.Even => "Even",
        RouletteBetKind.Dozen1 => "1-12",
        RouletteBetKind.Dozen2 => "13-24",
        RouletteBetKind.Dozen3 => "25-36",
        _ => "?"
    };

    public static string LabelRu(RouletteBetKind kind) => kind switch
    {
        RouletteBetKind.Red => "Красное",
        RouletteBetKind.Black => "Чёрное",
        RouletteBetKind.Odd => "Нечёт",
        RouletteBetKind.Even => "Чёт",
        RouletteBetKind.Dozen1 => "1-12",
        RouletteBetKind.Dozen2 => "13-24",
        RouletteBetKind.Dozen3 => "25-36",
        _ => "?"
    };
}
