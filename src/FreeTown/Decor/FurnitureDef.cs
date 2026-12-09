namespace FreeTown.Decor;

/// <summary>Catalog entry for placeable apartment furniture (grid footprint in tiles).</summary>
public sealed class FurnitureDef
{
    public string Id { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public string PropId { get; }
    public int WidthTiles { get; }
    public int HeightTiles { get; }
    public bool Solid { get; }
    public int Price { get; }
    /// <summary>What the player can do with it once placed ("sleep"); null for pure decor.</summary>
    public string? Use { get; }

    public FurnitureDef(
        string id,
        string nameRu,
        string nameEn,
        string propId,
        int widthTiles,
        int heightTiles,
        bool solid,
        int price,
        string? use = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Furniture id required.", nameof(id));
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Furniture needs an English name.");
        if (string.IsNullOrWhiteSpace(propId))
            throw new ArgumentException("Furniture prop id required.", nameof(propId));
        if (widthTiles < 1 || heightTiles < 1)
            throw new ArgumentOutOfRangeException(nameof(widthTiles), "Footprint must be >= 1 tile.");

        Id = id;
        NameRu = nameRu ?? "";
        NameEn = nameEn;
        PropId = propId;
        WidthTiles = widthTiles;
        HeightTiles = heightTiles;
        Solid = solid;
        Price = price;
        Use = string.IsNullOrWhiteSpace(use) ? null : use.Trim().ToLowerInvariant();
    }

    public void Footprint(int rotation, out int width, out int height)
    {
        var r = NormalizeRotation(rotation);
        if ((r & 1) == 1)
        {
            width = HeightTiles;
            height = WidthTiles;
        }
        else
        {
            width = WidthTiles;
            height = HeightTiles;
        }
    }

    public static int NormalizeRotation(int rotation)
    {
        var r = rotation % 4;
        return r < 0 ? r + 4 : r;
    }
}
