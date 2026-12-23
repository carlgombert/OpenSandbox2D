namespace OpenSandbox2D.Core.Pad;

public enum PadStyle
{
    Xbox,
    PlayStation
}

/// <summary>Button names as printed on the controller in hand, short enough for a keycap.</summary>
public static class PadGlyphs
{
    /// <summary>Guesses the label set from the SDL controller name.</summary>
    public static PadStyle Detect(string? displayName)
    {
        if (string.IsNullOrEmpty(displayName))
            return PadStyle.Xbox;
        var n = displayName.ToLowerInvariant();
        return n.Contains("ps3") || n.Contains("ps4") || n.Contains("ps5") || n.Contains("playstation") ||
               n.Contains("dualshock") || n.Contains("dualsense") || n.Contains("sony")
            ? PadStyle.PlayStation
            : PadStyle.Xbox;
    }

    public static string Name(PadButton b, PadStyle style) => style == PadStyle.PlayStation
        ? b switch
        {
            PadButton.A => "Cross",
            PadButton.B => "Circle",
            PadButton.X => "Square",
            PadButton.Y => "Triangle",
            PadButton.LB => "L1",
            PadButton.RB => "R1",
            PadButton.LT => "L2",
            PadButton.RT => "R2",
            PadButton.Back => "Share",
            PadButton.Start => "Options",
            PadButton.LS => "L3",
            PadButton.RS => "R3",
            _ => Common(b)
        }
        : b switch
        {
            PadButton.A => "A",
            PadButton.B => "B",
            PadButton.X => "X",
            PadButton.Y => "Y",
            PadButton.LB => "LB",
            PadButton.RB => "RB",
            PadButton.LT => "LT",
            PadButton.RT => "RT",
            PadButton.Back => "View",
            PadButton.Start => "Menu",
            PadButton.LS => "LS",
            PadButton.RS => "RS",
            _ => Common(b)
        };

    private static string Common(PadButton b) => b switch
    {
        PadButton.DPadUp => "Up",
        PadButton.DPadDown => "Down",
        PadButton.DPadLeft => "Left",
        PadButton.DPadRight => "Right",
        _ => "?"
    };
}

/// <summary>
/// Rewrites keyboard keycap labels ("Space", "Esc", "E") into the bound gamepad button while the pad is
/// the device in use. UI keeps writing keyboard labels; only the drawn cap changes.
/// </summary>
public static class PromptGlyphs
{
    public static InputDevice Device { get; set; } = InputDevice.KeyboardMouse;
    public static PadStyle Style { get; set; } = PadStyle.Xbox;
    public static PadBindings Bindings { get; set; } = PadBindings.Defaults();

    /// <summary>The label to draw for <paramref name="keyLabel"/> with the current device.</summary>
    public static string Show(string keyLabel) =>
        Device == InputDevice.Gamepad ? ForPad(keyLabel, Bindings, Style) : keyLabel;

    /// <summary>Pure form of <see cref="Show"/> for tests and the controls screen.</summary>
    public static string ForPad(string keyLabel, PadBindings bindings, PadStyle style)
    {
        var button = ButtonFor(keyLabel, bindings);
        return button == PadButton.None ? keyLabel : PadGlyphs.Name(button, style);
    }

    public static PadButton ButtonFor(string keyLabel, PadBindings bindings)
    {
        var k = keyLabel.Trim().ToLowerInvariant();
        switch (k)
        {
            case "w" or "up":
                return PadButton.DPadUp;
            case "s" or "down":
                return PadButton.DPadDown;
            case "a" or "left":
                return PadButton.DPadLeft;
            case "d" or "right":
                return PadButton.DPadRight;
        }

        return ActionFor(k) is { } action ? bindings.Primary(action) : PadButton.None;
    }

    /// <summary>The pad action a keyboard key stands for in hints, or null if it has none.</summary>
    public static PadAction? ActionFor(string keyLabel) => keyLabel.Trim().ToLowerInvariant() switch
    {
        "space" or "enter" or "return" => PadAction.Confirm,
        "esc" or "escape" => PadAction.Cancel,
        "e" => PadAction.Use,
        "r" => PadAction.Reload,
        "i" => PadAction.Inventory,
        "m" => PadAction.Map,
        "j" => PadAction.Journal,
        "tab" => PadAction.MenuTab,
        "q" => PadAction.Drop,
        "f" => PadAction.Decorate,
        "shift" => PadAction.Sprint,
        "l" => PadAction.Loadout,
        "lmb" or "click" or "left mouse" => PadAction.Fire,
        "rmb" or "right click" or "right mouse" or "backspace" => PadAction.Undo,
        "h" => PadAction.Hit,
        "del" or "delete" => PadAction.Remove,
        _ => null
    };
}
