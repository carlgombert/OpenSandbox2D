namespace FreeTown.Entities;

public sealed class Npc
{
    public string Id { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public string MapId { get; }
    public int TileX { get; }
    public int TileY { get; }
    public string DialogueId { get; }
    public string ColorKey { get; }

    public Npc(
        string id,
        string nameRu,
        string nameEn,
        string mapId,
        int tileX,
        int tileY,
        string dialogueId,
        string colorKey)
    {
        Id = id;
        NameRu = nameRu;
        NameEn = nameEn;
        MapId = mapId;
        TileX = tileX;
        TileY = tileY;
        DialogueId = dialogueId;
        ColorKey = colorKey;
    }

    public bool IsAdjacentTo(int playerTileX, int playerTileY)
    {
        var dx = Math.Abs(playerTileX - TileX);
        var dy = Math.Abs(playerTileY - TileY);
        return dx + dy == 1 || (dx == 0 && dy == 0);
    }
}
