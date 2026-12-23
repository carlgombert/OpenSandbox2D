namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Remappable table from <see cref="PadAction"/> to buttons. Several actions may share a button when
/// their scopes differ (X reloads on foot and right-clicks in menus).
/// </summary>
public sealed class PadBindings
{
    private readonly Dictionary<PadAction, PadButton> _map = new();

    public static PadBindings Defaults()
    {
        var b = new PadBindings();
        b.Set(PadAction.Confirm, PadButton.A);
        b.Set(PadAction.Cancel, PadButton.B);
        b.Set(PadAction.Pause, PadButton.Start);
        b.Set(PadAction.Inventory, PadButton.Y);
        b.Set(PadAction.Map, PadButton.Back);
        b.Set(PadAction.Journal, PadButton.None);

        b.Set(PadAction.Fire, PadButton.RT);
        b.Set(PadAction.Reload, PadButton.X);
        b.Set(PadAction.HotbarPrev, PadButton.LB);
        b.Set(PadAction.HotbarNext, PadButton.RB);
        b.Set(PadAction.Sprint, PadButton.LS);
        b.Set(PadAction.Use, PadButton.LT);
        b.Set(PadAction.QuickMelee, PadButton.RS);
        b.Set(PadAction.Scoreboard, PadButton.Back);
        b.Set(PadAction.Decorate, PadButton.DPadUp);
        b.Set(PadAction.Drop, PadButton.DPadDown);
        b.Set(PadAction.Loadout, PadButton.DPadLeft);
        b.Set(PadAction.Killstreak, PadButton.DPadRight);

        b.Set(PadAction.Undo, PadButton.X);
        b.Set(PadAction.MenuTab, PadButton.RB);
        b.Set(PadAction.QuickMove, PadButton.LT);
        b.Set(PadAction.Remove, PadButton.LB);
        b.Set(PadAction.Rotate, PadButton.None);
        b.Set(PadAction.Hit, PadButton.None);
        b.Set(PadAction.Double, PadButton.None);
        return b;
    }

    public PadButton this[PadAction a] => _map.TryGetValue(a, out var b) ? b : PadButton.None;

    public void Set(PadAction a, PadButton buttons) => _map[a] = buttons;

    public bool Down(PadAction a, in PadSnapshot s) => (s.Buttons & this[a]) != 0;

    /// <summary>A bound button went down this frame.</summary>
    public bool Pressed(PadAction a, in PadSnapshot cur, in PadSnapshot prev)
    {
        var bound = this[a];
        return (cur.Buttons & bound & ~prev.Buttons) != 0;
    }

    /// <summary>The first button bound to <paramref name="a"/> (for prompts), or None.</summary>
    public PadButton Primary(PadAction a)
    {
        var bound = this[a];
        foreach (var b in PadButtons.All)
        {
            if ((bound & b) != 0)
                return b;
        }

        return PadButton.None;
    }

    public PadBindings Clone()
    {
        var c = new PadBindings();
        foreach (var (k, v) in _map)
            c._map[k] = v;
        return c;
    }

    /// <summary>
    /// Builds bindings from the JSON table ("Fire": ["RT"]). Actions not listed keep their default;
    /// an empty list unbinds. Unknown names are reported in <paramref name="errors"/> and skipped.
    /// </summary>
    public static PadBindings FromTable(IReadOnlyDictionary<string, string[]>? table, List<string> errors)
    {
        var b = Defaults();
        if (table is null)
            return b;
        foreach (var (actionName, buttons) in table)
        {
            if (!Enum.TryParse<PadAction>(actionName, ignoreCase: true, out var action))
            {
                errors.Add($"unknown action '{actionName}'");
                continue;
            }

            var mask = PadButton.None;
            foreach (var name in buttons ?? Array.Empty<string>())
            {
                if (PadButtons.TryParse(name, out var button))
                    mask |= button;
                else
                    errors.Add($"unknown button '{name}' for {action}");
            }

            b.Set(action, mask);
        }

        return b;
    }

    public Dictionary<string, string[]> ToTable()
    {
        var table = new Dictionary<string, string[]>();
        foreach (var a in PadActions.All)
        {
            var bound = this[a];
            table[a.ToString()] = PadButtons.All.Where(b => (bound & b) != 0).Select(b => b.ToString()).ToArray();
        }

        return table;
    }
}
