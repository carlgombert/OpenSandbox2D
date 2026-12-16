namespace OpenSandbox2D.Factory;

/// <summary>An item on the belt. <see cref="X"/> runs from 0 (hopper) to the belt length (diverter).</summary>
public sealed class BeltItem
{
    public BeltItem(int serial, SortItemDef def)
    {
        Serial = serial;
        Def = def;
    }

    public int Serial { get; }
    public SortItemDef Def { get; }
    public float X { get; internal set; }
    /// <summary>Seconds on the belt (drives wriggle animation).</summary>
    public float Age { get; internal set; }
}
