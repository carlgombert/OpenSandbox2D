namespace FreeTown.World;

/// <summary>World-space decorative/solid prop instance (not locked to a 16×16 cell).</summary>
public sealed class MapProp
{
    public string PropId { get; }
    public float X { get; }
    public float Y { get; }
    public bool Solid { get; }
    /// <summary>Quarter turns clockwise (0–3).</summary>
    public int Rotation { get; }

    public MapProp(string propId, float x, float y, bool solid = false, int rotation = 0)
    {
        PropId = propId;
        X = x;
        Y = y;
        Solid = solid;
        Rotation = ((rotation % 4) + 4) % 4;
    }
}
