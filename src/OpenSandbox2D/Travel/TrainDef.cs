namespace OpenSandbox2D.Travel;

/// <summary>
/// One train consist for the ride cutscene: locomotive + coaches, sprite ids and their widths.
/// Pure data: the cutscene builder lays the cars out from these numbers.
/// </summary>
public sealed class TrainDef
{
    public const int TileSize = 16;
    /// <summary>Couplers overlap by this many pixels between neighbouring cars.</summary>
    public const int CouplerOverlapPx = 2;
    /// <summary>Half the 30-tile viewport plus a margin: how far past the camera a car must be to be off screen.</summary>
    public const float ViewportHalfTiles = 16f;

    public string Id { get; }
    public string NameEn { get; }
    public string LocoEastSprite { get; }
    public string LocoWestSprite { get; }
    public string CoachSprite { get; }
    public int CoachCount { get; }
    public int LocoWidthPx { get; }
    public int CoachWidthPx { get; }
    /// <summary>Exhaust position relative to the locomotive's centre when it faces east (pixels).</summary>
    public float SmokeOffsetX { get; }
    public float SmokeOffsetY { get; }
    public float HornPitch { get; }

    public TrainDef(
        string id,
        string nameEn,
        string locoEastSprite,
        string locoWestSprite,
        string coachSprite,
        int coachCount,
        int locoWidthPx,
        int coachWidthPx,
        float smokeOffsetX,
        float smokeOffsetY,
        float hornPitch = 0f)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Train id required.", nameof(id));
        if (coachCount < 1)
            throw new ArgumentOutOfRangeException(nameof(coachCount), "A train needs at least one coach.");
        if (locoWidthPx <= CouplerOverlapPx || coachWidthPx <= CouplerOverlapPx)
            throw new ArgumentOutOfRangeException(nameof(locoWidthPx), "Car widths must be positive.");

        Id = id;
        NameEn = string.IsNullOrWhiteSpace(nameEn) ? id : nameEn;
        LocoEastSprite = locoEastSprite;
        LocoWestSprite = locoWestSprite;
        CoachSprite = coachSprite;
        CoachCount = coachCount;
        LocoWidthPx = locoWidthPx;
        CoachWidthPx = coachWidthPx;
        SmokeOffsetX = smokeOffsetX;
        SmokeOffsetY = smokeOffsetY;
        HornPitch = hornPitch;
    }

    /// <summary>The town's diesel local, "The 6:40": one locomotive and two coaches.</summary>
    public static TrainDef Local { get; } = new(
        "local",
        "The 6:40",
        "train_loco_east",
        "train_loco_west",
        "train_coach",
        coachCount: 2,
        locoWidthPx: 112,
        coachWidthPx: 104,
        smokeOffsetX: -12f,
        smokeOffsetY: -44f);

    /// <summary>Centre-to-centre tiles between the locomotive and the first coach.</summary>
    public float LocoToCoachTiles => (LocoWidthPx / 2f + CoachWidthPx / 2f - CouplerOverlapPx) / TileSize;

    /// <summary>Centre-to-centre tiles between consecutive coaches.</summary>
    public float CoachToCoachTiles => (CoachWidthPx - CouplerOverlapPx) / (float)TileSize;

    /// <summary>
    /// Tiles the consist must travel to clear the screen when it stops with the first coach at the
    /// camera centre: the farther of the locomotive's nose and the last coach's tail, plus half a viewport.
    /// </summary>
    public float OffscreenRunTiles
    {
        get
        {
            var nose = LocoToCoachTiles + LocoWidthPx / 2f / TileSize;
            var tail = (CoachCount - 1) * CoachToCoachTiles + CoachWidthPx / 2f / TileSize;
            return MathF.Max(26f, ViewportHalfTiles + MathF.Max(nose, tail));
        }
    }

    /// <summary>Coach actor ids, front to back.</summary>
    public string CoachActorId(int index) => $"train_coach_{index + 1}";
}
