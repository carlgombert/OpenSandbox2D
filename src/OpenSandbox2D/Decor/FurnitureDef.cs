namespace OpenSandbox2D.Decor;

/// <summary>Where a piece goes: on the floor (furniture), on the back wall, or flat under everything (rugs).</summary>
public enum FurniturePlacement
{
    Floor,
    Wall,
    Rug
}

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
    /// <summary>Shop/tray grouping ("bed", "seating", "table", "storage", "kitchen", "light", "plant", "decor", "wall", "rug").</summary>
    public string Category { get; }
    public string DescriptionEn { get; }
    public FurniturePlacement Placement { get; }
    /// <summary>Sprite per turn: [front] or [front, side] or [front, side, back, other side]. ":flip" mirrors a sprite.</summary>
    public IReadOnlyList<string> Rotations { get; }

    public int RotationCount => Rotations.Count;
    public bool CanRotate => Rotations.Count > 1;

    public FurnitureDef(
        string id,
        string nameRu,
        string nameEn,
        string propId,
        int widthTiles,
        int heightTiles,
        bool solid,
        int price,
        string? use = null,
        string? category = null,
        string? descriptionEn = null,
        FurniturePlacement placement = FurniturePlacement.Floor,
        IReadOnlyList<string>? rotations = null)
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
        Placement = placement;
        Category = string.IsNullOrWhiteSpace(category)
            ? placement switch { FurniturePlacement.Wall => "wall", FurniturePlacement.Rug => "rug", _ => "decor" }
            : category.Trim().ToLowerInvariant();
        DescriptionEn = descriptionEn ?? "";
        Rotations = rotations is { Count: > 0 } ? rotations : new[] { propId };
    }

    /// <summary>Next turn for this piece (stays 0 when it has a single view).</summary>
    public int NextRotation(int rotation) => (NormalizeRotation(rotation) + 1) % Rotations.Count;

    /// <summary>Prop id and mirroring for a turn.</summary>
    public (string PropId, bool Flip) ViewFor(int rotation)
    {
        var entry = Rotations[NormalizeRotation(rotation) % Rotations.Count];
        return entry.EndsWith(":flip", StringComparison.Ordinal)
            ? (entry[..^5], true)
            : (entry, false);
    }

    public void Footprint(int rotation, out int width, out int height)
    {
        var r = NormalizeRotation(rotation);
        if ((r & 1) == 1 && Placement != FurniturePlacement.Wall)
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
