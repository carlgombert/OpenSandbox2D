namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// One gamepad read, free of MonoGame types. Sticks are -1..1 in screen space (Y grows downward);
/// triggers are 0..1. <see cref="Buttons"/> holds digital buttons only; triggers become
/// <see cref="PadButton.LT"/>/<see cref="PadButton.RT"/> in <see cref="PadTriggers.Digitize"/>.
/// </summary>
public readonly record struct PadSnapshot(
    bool Connected,
    PadButton Buttons,
    float LeftX,
    float LeftY,
    float RightX,
    float RightY,
    float LeftTrigger,
    float RightTrigger)
{
    public static PadSnapshot Disconnected => default;

    /// <summary>A connected pad with nothing pressed (sticks centred).</summary>
    public static PadSnapshot Neutral => new(true, PadButton.None, 0f, 0f, 0f, 0f, 0f, 0f);

    public bool Down(PadButton b) => (Buttons & b) != 0;

    public PadSnapshot With(PadButton add) => this with { Buttons = Buttons | add };
}

public static class PadTriggers
{
    /// <summary>
    /// Turns analog trigger travel into LT/RT button bits with hysteresis: a trigger reads as pressed
    /// past <paramref name="press"/> and stays pressed until it falls under <paramref name="release"/>.
    /// </summary>
    public static PadSnapshot Digitize(in PadSnapshot raw, PadButton previousButtons, float press, float release)
    {
        var buttons = raw.Buttons & ~(PadButton.LT | PadButton.RT);
        if (Pulled(raw.LeftTrigger, (previousButtons & PadButton.LT) != 0, press, release))
            buttons |= PadButton.LT;
        if (Pulled(raw.RightTrigger, (previousButtons & PadButton.RT) != 0, press, release))
            buttons |= PadButton.RT;
        // Synthetic pads may set LT/RT bits directly without analog travel.
        buttons |= raw.Buttons & (PadButton.LT | PadButton.RT);
        return raw with { Buttons = buttons };
    }

    private static bool Pulled(float value, bool wasDown, float press, float release) =>
        wasDown ? value > release : value >= press;
}
