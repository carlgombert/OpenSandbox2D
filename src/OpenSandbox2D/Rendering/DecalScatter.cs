namespace OpenSandbox2D.Rendering;

/// <summary>Deterministic per-cell decal pick. Returns index into the terrain's decal id list, or -1.</summary>
public static class DecalScatter
{
    public static int PickIndex(
        string mapId,
        int tileX,
        int tileY,
        float density,
        int decalCount)
    {
        if (decalCount <= 0 || density <= 0f)
            return -1;

        density = Math.Clamp(density, 0f, 1f);
        var h = StableHash.Of(mapId, tileX, tileY, salt: 0xDECAu);
        var unit = (h & 0xFFFFu) / 65535f;
        if (unit >= density)
            return -1;

        var pick = StableHash.Of(mapId, tileX, tileY, salt: 0xDECBu);
        return (int)(pick % (uint)decalCount);
    }

    /// <summary>Sub-tile pixel offset so decals are not glued to cell corners.</summary>
    public static void Offset(string mapId, int tileX, int tileY, int tileSize, int decalW, int decalH, out int ox, out int oy)
    {
        var maxX = Math.Max(0, tileSize - decalW);
        var maxY = Math.Max(0, tileSize - decalH);
        var h = StableHash.Of(mapId, tileX, tileY, salt: 0xDECCu);
        ox = maxX == 0 ? 0 : (int)(h % (uint)(maxX + 1));
        oy = maxY == 0 ? 0 : (int)((h / 17u) % (uint)(maxY + 1));
    }
}
