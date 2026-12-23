namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Physical gamepad buttons by position (Xbox names: A is the bottom face button). Triggers count as
/// buttons once pulled past <see cref="PadTuning.TriggerPress"/>.
/// </summary>
[Flags]
public enum PadButton
{
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    X = 1 << 2,
    Y = 1 << 3,
    LB = 1 << 4,
    RB = 1 << 5,
    LT = 1 << 6,
    RT = 1 << 7,
    Back = 1 << 8,
    Start = 1 << 9,
    LS = 1 << 10,
    RS = 1 << 11,
    DPadUp = 1 << 12,
    DPadDown = 1 << 13,
    DPadLeft = 1 << 14,
    DPadRight = 1 << 15
}

public static class PadButtons
{
    /// <summary>Every single button, in the order the controls screen lists them.</summary>
    public static readonly PadButton[] All =
    {
        PadButton.A, PadButton.B, PadButton.X, PadButton.Y,
        PadButton.LB, PadButton.RB, PadButton.LT, PadButton.RT,
        PadButton.Back, PadButton.Start, PadButton.LS, PadButton.RS,
        PadButton.DPadUp, PadButton.DPadDown, PadButton.DPadLeft, PadButton.DPadRight
    };

    /// <summary>
    /// Parses a button name from the binding table. Accepts Xbox names, PlayStation names and a few
    /// common aliases ("L3", "View", "Cross"), case-insensitive.
    /// </summary>
    public static bool TryParse(string? name, out PadButton button)
    {
        button = PadButton.None;
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var n = name.Trim().Replace("-", "").Replace("_", "").Replace(" ", "").ToLowerInvariant();
        button = n switch
        {
            "a" or "cross" or "south" => PadButton.A,
            "b" or "circle" or "east" => PadButton.B,
            "x" or "square" or "west" => PadButton.X,
            "y" or "triangle" or "north" => PadButton.Y,
            "lb" or "l1" or "leftshoulder" or "leftbumper" => PadButton.LB,
            "rb" or "r1" or "rightshoulder" or "rightbumper" => PadButton.RB,
            "lt" or "l2" or "lefttrigger" => PadButton.LT,
            "rt" or "r2" or "righttrigger" => PadButton.RT,
            "back" or "view" or "select" or "share" or "create" => PadButton.Back,
            "start" or "menu" or "options" => PadButton.Start,
            "ls" or "l3" or "leftstick" => PadButton.LS,
            "rs" or "r3" or "rightstick" => PadButton.RS,
            "dpadup" or "up" => PadButton.DPadUp,
            "dpaddown" or "down" => PadButton.DPadDown,
            "dpadleft" or "left" => PadButton.DPadLeft,
            "dpadright" or "right" => PadButton.DPadRight,
            _ => PadButton.None
        };
        return button != PadButton.None;
    }
}
