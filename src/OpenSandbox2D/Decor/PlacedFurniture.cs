namespace OpenSandbox2D.Decor;

public sealed class PlacedFurniture
{
    public string FurnitureId { get; }
    public int TileX { get; }
    public int TileY { get; }
    public int Rotation { get; }

    public PlacedFurniture(string furnitureId, int tileX, int tileY, int rotation = 0)
    {
        if (string.IsNullOrWhiteSpace(furnitureId))
            throw new ArgumentException("Furniture id required.", nameof(furnitureId));

        FurnitureId = furnitureId;
        TileX = tileX;
        TileY = tileY;
        Rotation = FurnitureDef.NormalizeRotation(rotation);
    }

    public PlacedFurniture WithRotation(int rotation) =>
        new(FurnitureId, TileX, TileY, rotation);
}
