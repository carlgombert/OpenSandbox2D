namespace FreeTown.Travel;

public sealed class StationDef
{
    public string Id { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public string MapId { get; }
    public int TileX { get; }
    public int TileY { get; }
    public int SpawnX { get; }
    public int SpawnY { get; }

    public StationDef(
        string id,
        string nameRu,
        string nameEn,
        string mapId,
        int tileX,
        int tileY,
        int spawnX,
        int spawnY)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Station id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(nameRu) || string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Station needs ru and en names.");
        if (string.IsNullOrWhiteSpace(mapId))
            throw new ArgumentException("Station map id required.", nameof(mapId));

        Id = id;
        NameRu = nameRu;
        NameEn = nameEn;
        MapId = mapId;
        TileX = tileX;
        TileY = tileY;
        SpawnX = spawnX;
        SpawnY = spawnY;
    }

    public bool IsAdjacentTo(int tileX, int tileY) =>
        Math.Abs(tileX - TileX) + Math.Abs(tileY - TileY) <= 1;
}
