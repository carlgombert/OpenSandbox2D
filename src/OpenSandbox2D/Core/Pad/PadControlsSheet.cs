namespace OpenSandbox2D.Core.Pad;

/// <summary>The controls screen's rows for a controller, built from the live binding table.</summary>
public static class PadControlsSheet
{
    /// <summary>Same row count as the keyboard sheet, so the window keeps its size.</summary>
    public const int RowCount = 15;

    public static IReadOnlyList<(string Key, string What)> Rows(PadBindings b, PadStyle style)
    {
        string G(PadAction a)
        {
            var p = b.Primary(a);
            return p == PadButton.None ? "-" : PadGlyphs.Name(p, style);
        }

        string Pair(PadAction x, PadAction y)
        {
            var gx = G(x);
            var gy = G(y);
            var pair = gx == gy ? gx : $"{gx} / {gy}";
            return IsDpad(b.Primary(x)) && IsDpad(b.Primary(y)) ? "D-pad " + pair : pair;
        }

        static bool IsDpad(PadButton p) =>
            p is PadButton.DPadUp or PadButton.DPadDown or PadButton.DPadLeft or PadButton.DPadRight;

        return new (string, string)[]
        {
            ("Left stick", "Walk · Menus: move cursor"),
            ("Right stick", "Aim · Menus: scroll"),
            (G(PadAction.Confirm), "Talk, use, open doors, click"),
            (G(PadAction.Cancel), "Back · Close"),
            (G(PadAction.Fire), "Shoot, attack, use item"),
            (Pair(PadAction.Reload, PadAction.Undo), "Reload · Menus: right click"),
            (Pair(PadAction.HotbarPrev, PadAction.HotbarNext), "Hotbar (Arena: swap weapon)"),
            (Pair(PadAction.Inventory, PadAction.Map), "Bag · Map (next tab: " + G(PadAction.MenuTab) + ")"),
            (G(PadAction.Sprint), "Sprint (click once)"),
            (G(PadAction.Use), "Surrender, pick up · Menus: whole stack"),
            (G(PadAction.QuickMelee), "Quick melee"),
            (Pair(PadAction.Decorate, PadAction.Drop), "Decorate / Shop · Drop held item"),
            (Pair(PadAction.Loadout, PadAction.Killstreak), "Arena: loadouts · Killstreak"),
            (G(PadAction.Scoreboard), "Hold for Arena scoreboard"),
            (G(PadAction.Pause), "Pause menu · Skip cutscene")
        };
    }
}
