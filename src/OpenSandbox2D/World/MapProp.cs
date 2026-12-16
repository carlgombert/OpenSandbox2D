namespace OpenSandbox2D.World;

/// <summary>World-space decorative/solid prop instance (not locked to a 16×16 cell).</summary>
public sealed class MapProp
{
    public string PropId { get; }
    public float X { get; }
    public float Y { get; }
    public bool Solid { get; }
    /// <summary>Quarter turns clockwise (0–3).</summary>
    public int Rotation { get; }
    public bool Readable { get; }
    public string TextRu { get; }
    public string TextEn { get; }
    /// <summary>Draw mirrored left-right (furniture turned to face west).</summary>
    public bool FlipX { get; init; }
    /// <summary>Lies flat on the floor (rugs): drawn under shadows and actors, not Y-sorted.</summary>
    public bool Flat { get; init; }
    /// <summary>Optional built-in interaction for static map props (e.g. "sleep" on a hotel bed).</summary>
    public string? Use { get; init; }

    public MapProp(
        string propId,
        float x,
        float y,
        bool solid = false,
        int rotation = 0,
        bool readable = false,
        string textRu = "",
        string textEn = "")
    {
        PropId = propId;
        X = x;
        Y = y;
        Solid = solid;
        Rotation = ((rotation % 4) + 4) % 4;
        Readable = readable;
        TextRu = textRu ?? "";
        TextEn = textEn ?? "";
    }

    public bool HasReadText =>
        Readable && (!string.IsNullOrWhiteSpace(TextRu) || !string.IsNullOrWhiteSpace(TextEn));
}
