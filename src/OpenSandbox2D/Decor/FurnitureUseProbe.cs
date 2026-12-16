namespace OpenSandbox2D.Decor;

/// <summary>Finds placed furniture the player can use (a bed to sleep in). Pure C#.</summary>
public static class FurnitureUseProbe
{
    /// <summary>
    /// First placed piece with the given use whose footprint touches the player's tile
    /// or one of its 8 neighbours (solid furniture is never stood on, only beside).
    /// </summary>
    public static PlacedFurniture? FindAdjacent(
        DecorLayout layout,
        FurnitureCatalog catalog,
        int tileX,
        int tileY,
        string use)
    {
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (!layout.TryGetAt(tileX + dx, tileY + dy, out var placed, out _))
                continue;
            if (catalog.TryGet(placed.FurnitureId, out var def) &&
                string.Equals(def.Use, use, StringComparison.OrdinalIgnoreCase))
                return placed;
        }

        return null;
    }
}
