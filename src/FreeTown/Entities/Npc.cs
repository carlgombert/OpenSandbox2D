using FreeTown.Combat;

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
    public Health Health { get; }
    public bool IsDead => Health.IsDead;

    public Npc(
        string id,
        string nameRu,
        string nameEn,
        string mapId,
        int tileX,
        int tileY,
        string dialogueId,
        string colorKey,
        int maxHealth = 3)
    {
        Id = id;
        NameRu = nameRu;
        NameEn = nameEn;
        MapId = mapId;
        TileX = tileX;
        TileY = tileY;
        DialogueId = dialogueId;
        ColorKey = colorKey;
        Health = new Health(maxHealth);
    }

    public float PixelX(int tileSize) => TileX * tileSize + 2f;
    public float PixelY(int tileSize) => TileY * tileSize;
    public const float BodyWidth = 12f;
    public const float BodyHeight = 16f;

    public bool IsAdjacentTo(int playerTileX, int playerTileY)
    {
        if (IsDead)
            return false;
        var dx = Math.Abs(playerTileX - TileX);
        var dy = Math.Abs(playerTileY - TileY);
        return dx + dy == 1 || (dx == 0 && dy == 0);
    }
}
