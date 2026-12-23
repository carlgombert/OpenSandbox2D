namespace OpenSandbox2D.Core.Pad;

/// <summary>A controller option the settings screen shows: a stepped slider or an on/off switch.</summary>
public enum PadOption
{
    AimSensitivity,
    AimAssist,
    AimFollowsMove,
    MoveDeadzone,
    AimDeadzone,
    CursorSpeed,
    Vibration,
    VibrationStrength,
    PauseOnDisconnect
}

/// <summary>
/// The controller settings screen's rules: which options exist, their steps and limits, how they read as text,
/// and remapping one action to one button. Works on a <see cref="PadConfig"/>; saving is the host's. Pure.
/// </summary>
public static class PadSettings
{
    private static readonly PadTuning Defaults = new();

    public static readonly PadOption[] Options = Enum.GetValues<PadOption>();

    public static bool IsSwitch(PadOption o) =>
        o is PadOption.AimAssist or PadOption.AimFollowsMove or PadOption.Vibration or PadOption.PauseOnDisconnect;

    public static string Label(PadOption o) => o switch
    {
        PadOption.AimSensitivity => "Aim sensitivity",
        PadOption.AimAssist => "Aim assist",
        PadOption.AimFollowsMove => "Aim follows walking",
        PadOption.MoveDeadzone => "Walk stick deadzone",
        PadOption.AimDeadzone => "Aim stick deadzone",
        PadOption.CursorSpeed => "Menu cursor speed",
        PadOption.Vibration => "Vibration",
        PadOption.VibrationStrength => "Vibration strength",
        _ => "Pause when unplugged"
    };

    /// <summary>A switch's state.</summary>
    public static bool IsOn(PadTuning t, PadOption o) => o switch
    {
        PadOption.AimAssist => t.AimAssist,
        PadOption.AimFollowsMove => t.AimFollowsMove,
        PadOption.Vibration => t.Rumble,
        PadOption.PauseOnDisconnect => t.PauseOnDisconnect,
        _ => false
    };

    /// <summary>(min, max, step) of a slider in whole percent.</summary>
    public static (int Min, int Max, int Step) Range(PadOption o) => o switch
    {
        PadOption.AimSensitivity or PadOption.CursorSpeed => (50, 200, 10),
        PadOption.MoveDeadzone or PadOption.AimDeadzone => (4, 40, 2),
        PadOption.VibrationStrength => (10, 100, 10),
        _ => (0, 0, 0)
    };

    /// <summary>A slider's value in whole percent.</summary>
    public static int Percent(PadTuning t, PadOption o) => o switch
    {
        PadOption.AimSensitivity => Round(t.AimSensitivity * 100f),
        PadOption.CursorSpeed => Round(t.CursorSpeed / Defaults.CursorSpeed * 100f),
        PadOption.MoveDeadzone => Round(t.MoveDeadzone * 100f),
        PadOption.AimDeadzone => Round(t.AimDeadzone * 100f),
        PadOption.VibrationStrength => Round(t.RumbleStrength * 100f),
        _ => 0
    };

    /// <summary>Where a slider sits on its track, 0..1.</summary>
    public static float Fraction(PadTuning t, PadOption o)
    {
        var (min, max, _) = Range(o);
        return max <= min ? 0f : Math.Clamp((Percent(t, o) - min) / (float)(max - min), 0f, 1f);
    }

    /// <summary>Text beside the control.</summary>
    public static string ValueText(PadTuning t, PadOption o) => IsSwitch(o)
        ? IsOn(t, o) ? "On" : "Off"
        : $"{Percent(t, o)}%";

    /// <summary>Flips a switch or moves a slider one step (<paramref name="dir"/> is -1 or +1). True when it changed.</summary>
    public static bool Step(PadTuning t, PadOption o, int dir)
    {
        if (IsSwitch(o))
        {
            Set(t, o, !IsOn(t, o));
            return true;
        }

        var (min, max, step) = Range(o);
        var now = Percent(t, o);
        // Snap an off-grid value from a hand-edited file onto the grid first.
        var snapped = min + (int)MathF.Round((now - min) / (float)step) * step;
        var next = Math.Clamp(snapped + Math.Sign(dir) * step, min, max);
        if (next == now)
            return false;
        SetPercent(t, o, next);
        return true;
    }

    /// <summary>Sets a slider from a point on its track (0..1), snapped to its steps. True when it changed.</summary>
    public static bool SetFraction(PadTuning t, PadOption o, float fraction)
    {
        if (IsSwitch(o))
            return false;
        var (min, max, step) = Range(o);
        var raw = min + Math.Clamp(fraction, 0f, 1f) * (max - min);
        var next = Math.Clamp(min + (int)MathF.Round((raw - min) / step) * step, min, max);
        if (next == Percent(t, o))
            return false;
        SetPercent(t, o, next);
        return true;
    }

    private static void Set(PadTuning t, PadOption o, bool on)
    {
        switch (o)
        {
            case PadOption.AimAssist: t.AimAssist = on; break;
            case PadOption.AimFollowsMove: t.AimFollowsMove = on; break;
            case PadOption.Vibration: t.Rumble = on; break;
            case PadOption.PauseOnDisconnect: t.PauseOnDisconnect = on; break;
        }
    }

    private static void SetPercent(PadTuning t, PadOption o, int pct)
    {
        switch (o)
        {
            case PadOption.AimSensitivity: t.AimSensitivity = pct / 100f; break;
            case PadOption.CursorSpeed: t.CursorSpeed = Defaults.CursorSpeed * pct / 100f; break;
            case PadOption.MoveDeadzone: t.MoveDeadzone = pct / 100f; break;
            case PadOption.AimDeadzone: t.AimDeadzone = pct / 100f; break;
            case PadOption.VibrationStrength: t.RumbleStrength = pct / 100f; break;
        }
    }

    private static int Round(float v) => (int)MathF.Round(v);

    // ------------------------------------------------------------------ remapping

    /// <summary>Short English name for the remap screen.</summary>
    public static string ShortName(PadAction a) => a switch
    {
        PadAction.Confirm => "Interact / accept",
        PadAction.Cancel => "Back / close",
        PadAction.Pause => "Pause menu",
        PadAction.Inventory => "Bag",
        PadAction.Map => "Map",
        PadAction.Journal => "Journal",
        PadAction.Fire => "Shoot / attack",
        PadAction.Reload => "Reload",
        PadAction.HotbarPrev => "Hotbar left",
        PadAction.HotbarNext => "Hotbar right",
        PadAction.Sprint => "Sprint",
        PadAction.Use => "Use / pick up",
        PadAction.QuickMelee => "Quick melee",
        PadAction.Scoreboard => "Arena scoreboard",
        PadAction.Decorate => "Decorate / shop",
        PadAction.Drop => "Drop held item",
        PadAction.Loadout => "Arena loadouts",
        PadAction.Killstreak => "Arena killstreak",
        PadAction.Undo => "Menus: right click",
        PadAction.MenuTab => "Menus: next tab",
        PadAction.QuickMove => "Menus: move stack",
        PadAction.Remove => "Menus: remove",
        PadAction.Rotate => "Menus: spin / rotate",
        PadAction.Hit => "Blackjack: hit",
        PadAction.Double => "Blackjack: double",
        _ => a.ToString()
    };

    /// <summary>The actions the remap screen lists, in its order.</summary>
    public static readonly PadAction[] Remappable = PadActions.All;

    /// <summary>
    /// Binds <paramref name="action"/> to <paramref name="button"/> alone. Another action in a scope that overlaps
    /// (both read on foot, both in menus) and bound to that button gives it up and takes this action's old button,
    /// so no button ever does two things at once and nothing is left unbound by the swap. Returns the action that
    /// was swapped, if any.
    /// </summary>
    public static PadAction? Rebind(PadBindings b, PadAction action, PadButton button)
    {
        if (button == PadButton.None || BitCount(button) != 1)
            return null;
        var old = b.Primary(action);
        PadAction? swapped = null;
        foreach (var other in PadActions.All)
        {
            if (other == action || (b[other] & button) == 0 || !Overlaps(PadActions.ScopeOf(action), PadActions.ScopeOf(other)))
                continue;
            b.Set(other, (b[other] & ~button) | (old != button ? old : PadButton.None));
            swapped ??= other;
        }
        b.Set(action, button);
        return swapped;
    }

    private static bool Overlaps(PadScope a, PadScope b) => a == PadScope.Both || b == PadScope.Both || a == b;

    private static int BitCount(PadButton b)
    {
        var v = (int)b;
        var n = 0;
        while (v != 0)
        {
            v &= v - 1;
            n++;
        }
        return n;
    }

    /// <summary>The newly pressed single button with the lowest bit, for "press a button" capture.</summary>
    public static PadButton FirstPressed(PadButton current, PadButton previous)
    {
        var fresh = current & ~previous;
        foreach (var b in PadButtons.All)
        {
            if ((fresh & b) != 0)
                return b;
        }
        return PadButton.None;
    }
}
