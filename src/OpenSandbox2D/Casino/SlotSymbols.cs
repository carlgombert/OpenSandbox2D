namespace OpenSandbox2D.Casino;

public enum SlotSymbol
{
    Cherry = 0,
    Lemon = 1,
    Bell = 2,
    Bar = 3,
    Seven = 4,
    Plum = 5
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
        SlotSymbol.Plum => "PLUM",
        SlotSymbol.Bell => "BELL",
        SlotSymbol.Bar => "BAR",
        SlotSymbol.Seven => "SEVEN",
        _ => "?"
    };

    /// <summary>casino.json text id naming a winning combination ("Three Bells", "Two Cherries").</summary>
    public static string ComboTextId(SlotSymbol s, int count) => s switch
    {
        SlotSymbol.Cherry when count == 1 => "sl_combo_cherry1",
        SlotSymbol.Cherry when count == 2 => "sl_combo_cherry2",
        SlotSymbol.Cherry => "sl_combo_cherry3",
        SlotSymbol.Lemon => "sl_combo_lemon",
        SlotSymbol.Plum => "sl_combo_plum",
        SlotSymbol.Bell => "sl_combo_bell",
        SlotSymbol.Bar => "sl_combo_bar",
        _ => "sl_combo_seven"
    };
}
