using OpenSandbox2D.Story;

namespace OpenSandbox2D.Travel;

public sealed class StationDef
{
    public const float DefaultRailY = 5.75f;

    public string Id { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public string MapId { get; }
    public int TileX { get; }
    public int TileY { get; }
    public int SpawnX { get; }
    public int SpawnY { get; }
    /// <summary>Outdoor map used for the train departure/arrival cutscene (defaults to <see cref="MapId"/>).</summary>
    public string CutsceneMapId { get; }
    /// <summary>Horizontal platform center tile for camera &amp; train stop alignment.</summary>
    public float PlatformX { get; }
    /// <summary>Track vertical anchor tile where train bogies sit on the rails.</summary>
    public float RailY { get; }
    /// <summary>Map where the player disembarks after arriving (defaults to <see cref="MapId"/>).</summary>
    public string ArriveMapId { get; }
    public int ArriveX { get; }
    public int ArriveY { get; }
    /// <summary>Order along the west-to-east rail line (determines train travel direction).</summary>
    public int LineOrder { get; }
    /// <summary>Lines that call here; two stations are connected when they share one.</summary>
    public IReadOnlyList<string> Lines { get; }
    /// <summary>Optional story condition gating this stop as a ticket destination (always open in Free Play).</summary>
    public StoryCondition Requires { get; }

    public StationDef(
        string id,
        string nameRu,
        string nameEn,
        string mapId,
        int tileX,
        int tileY,
        int spawnX,
        int spawnY,
        string? cutsceneMapId = null,
        float? platformX = null,
        float? railY = null,
        string? arriveMapId = null,
        int? arriveX = null,
        int? arriveY = null,
        int lineOrder = 0,
        IReadOnlyList<string>? lines = null,
        StoryCondition? requires = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Station id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Station needs an English name.");
        if (string.IsNullOrWhiteSpace(mapId))
            throw new ArgumentException("Station map id required.", nameof(mapId));

        Id = id;
        NameRu = nameRu ?? "";
        NameEn = nameEn;
        MapId = mapId;
        TileX = tileX;
        TileY = tileY;
        SpawnX = spawnX;
        SpawnY = spawnY;
        CutsceneMapId = string.IsNullOrWhiteSpace(cutsceneMapId) ? mapId : cutsceneMapId;
        PlatformX = platformX ?? spawnX;
        RailY = railY ?? DefaultRailY;
        ArriveMapId = string.IsNullOrWhiteSpace(arriveMapId) ? mapId : arriveMapId;
        ArriveX = arriveX ?? spawnX;
        ArriveY = arriveY ?? spawnY;
        LineOrder = lineOrder;
        Lines = lines is { Count: > 0 } ? lines : new[] { TrainLine.DefaultId };
        Requires = requires ?? StoryCondition.Always;
    }

    public bool Serves(string lineId) => Lines.Contains(lineId, StringComparer.OrdinalIgnoreCase);

    public bool IsAdjacentTo(int tileX, int tileY) =>
        Math.Abs(tileX - TileX) + Math.Abs(tileY - TileY) <= 1;
}
