namespace OpenSandbox2D.NpcAi;

/// <summary>A bed prop instance: its feet anchor in world pixels (the map object's X/Y).</summary>
public readonly record struct BedSpot(float PropX, float PropY);

/// <summary>
/// Where a sleeping NPC lies in a bed. Pure geometry over the "bed" prop (34×38, anchor 17,37,
/// pillows at rows 12–16, blanket from row 17): the body box goes on the west pillow and the
/// blanket covers it below the head. An NPC climbs in from a bedside tile next to the bed.
/// </summary>
public static class BedRest
{
    public const string BedPropId = "bed";

    /// <summary>Farthest an NPC's centre may be from a bed's edge to climb into it.</summary>
    public const float ReachPx = 32f;

    private const int AnchorX = 17;
    private const int AnchorY = 37;
    private const int Width = 34;
    private const int Height = 38;

    /// <summary>Bed-local pixel of the west pillow's centre (the head goes here).</summary>
    public const int PillowX = 10;
    public const int PillowY = 14;

    /// <summary>First bed row of the blanket; drawn again over the sleeper's body.</summary>
    public const int BlanketTop = 17;
    public const int BlanketBottom = 31;

    private const float BodyOffsetX = -AnchorX + PillowX - 6f;   // 12-px body centred on the pillow
    private const float BodyOffsetY = -AnchorY + 10f;             // body box from the headboard down

    public static bool IsBed(string propId) =>
        string.Equals(propId, BedPropId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Top-left of the NPC body box while lying in <paramref name="bed"/>.</summary>
    public static (float X, float Y) BodyPosition(BedSpot bed) => (bed.PropX + BodyOffsetX, bed.PropY + BodyOffsetY);

    /// <summary>The bed a lying NPC's body box (at <paramref name="bodyX"/>, <paramref name="bodyY"/>) is in.</summary>
    public static BedSpot BedFromBody(float bodyX, float bodyY) => new(bodyX - BodyOffsetX, bodyY - BodyOffsetY);

    /// <summary>Top-left of the bed sprite in world pixels.</summary>
    public static (float X, float Y) SpriteTopLeft(BedSpot bed) => (bed.PropX - AnchorX, bed.PropY - AnchorY);

    /// <summary>
    /// Nearest bed within <see cref="ReachPx"/> of a body centre, skipping beds <paramref name="isTaken"/> rejects.
    /// </summary>
    public static bool TryFindBed(
        IEnumerable<(string PropId, float X, float Y)> props,
        float centerX,
        float centerY,
        Func<BedSpot, bool>? isTaken,
        out BedSpot bed)
    {
        bed = default;
        var best = float.MaxValue;
        foreach (var (id, x, y) in props)
        {
            if (!IsBed(id))
                continue;
            var spot = new BedSpot(x, y);
            var left = x - AnchorX;
            var top = y - AnchorY;
            var dx = MathF.Max(0f, MathF.Max(left - centerX, centerX - (left + Width)));
            var dy = MathF.Max(0f, MathF.Max(top - centerY, centerY - (top + Height)));
            var d = MathF.Sqrt(dx * dx + dy * dy);
            if (d > ReachPx || d >= best || (isTaken?.Invoke(spot) ?? false))
                continue;
            best = d;
            bed = spot;
        }

        return best < float.MaxValue;
    }
}
