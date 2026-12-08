namespace FreeTown.Casino;

public enum SlotSymbol
{
    Cherry = 0,
    Lemon = 1,
    Bell = 2,
    Bar = 3,
    Seven = 4
}

public enum SlotPhase
{
    Betting,
    Settled
}

public static class SlotLabels
{
    public static string En(SlotSymbol s) => s switch
    {
        SlotSymbol.Cherry => "CHERRY",
        SlotSymbol.Lemon => "LEMON",
        SlotSymbol.Bell => "BELL",
        SlotSymbol.Bar => "BAR",
        SlotSymbol.Seven => "SEVEN",
        _ => "?"
    };

    public static string Ru(SlotSymbol s) => s switch
    {
        SlotSymbol.Cherry => "ВИШНЯ",
        SlotSymbol.Lemon => "ЛИМОН",
        SlotSymbol.Bell => "КОЛОКОЛ",
        SlotSymbol.Bar => "БАР",
        SlotSymbol.Seven => "СЕМЁРКА",
        _ => "?"
    };

    public static string Short(SlotSymbol s) => s switch
    {
        SlotSymbol.Cherry => "C",
        SlotSymbol.Lemon => "L",
        SlotSymbol.Bell => "B",
        SlotSymbol.Bar => "R",
        SlotSymbol.Seven => "7",
        _ => "?"
    };
}
