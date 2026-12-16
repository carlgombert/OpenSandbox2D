namespace OpenSandbox2D.Factory;

public enum ShiftEventKind
{
    /// <summary>An item reached the diverter and dropped into <see cref="ShiftEvent.Bin"/>.</summary>
    Sorted,
    /// <summary>A new rule was put on top of the memo; the belt is paused.</summary>
    Amendment,
    /// <summary>The multiplier went up.</summary>
    MultiplierUp,
    /// <summary>The shift ended (see <see cref="FactoryShift.EndReason"/>).</summary>
    Over
}

/// <summary>
/// Something the screen should react to. For <see cref="ShiftEventKind.Sorted"/>, <see cref="Rule"/>
/// is the memo line that decided the correct bin and <see cref="Pay"/> is the money earned or fined.
/// </summary>
public readonly record struct ShiftEvent(
    ShiftEventKind Kind,
    BeltItem? Item = null,
    SortBin Bin = SortBin.Press,
    SortBin Expected = SortBin.Press,
    SortRule? Rule = null,
    int Pay = 0)
{
    public bool Correct => Bin == Expected;
}
