namespace OpenSandbox2D.Rendering;

/// <summary>
/// Low-frequency deterministic value noise over world tile coords.
/// Returns tint level 0..levels-1 (0 = none). Max darken is applied by the renderer.
/// </summary>
public static class TintNoise
{
    public static int Level(
        string mapId,
        int tileX,
        int tileY,
        float featureTiles,
        int levels)
    {
        if (levels <= 1)
            return 0;

        featureTiles = Math.Clamp(featureTiles, 6f, 10f);
        var fx = tileX / featureTiles;
        var fy = tileY / featureTiles;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var tx = fx - x0;
        var ty = fy - y0;

        // Smoothstep
        var sx = tx * tx * (3f - 2f * tx);
        var sy = ty * ty * (3f - 2f * ty);

        var n00 = Corner(mapId, x0, y0);
        var n10 = Corner(mapId, x0 + 1, y0);
        var n01 = Corner(mapId, x0, y0 + 1);
        var n11 = Corner(mapId, x0 + 1, y0 + 1);

        var nx0 = n00 + (n10 - n00) * sx;
        var nx1 = n01 + (n11 - n01) * sx;
        var n = nx0 + (nx1 - nx0) * sy; // 0..1

        var quantized = (int)MathF.Floor(n * levels);
        return Math.Clamp(quantized, 0, levels - 1);
    }

    /// <summary>Multiply factor for SpriteBatch tint (1 = unchanged). Level 0..levels-1.</summary>
    public static float DarkenFactor(int level, int levels, float maxDarken)
    {
        if (level <= 0 || levels <= 1)
            return 1f;
        maxDarken = Math.Clamp(maxDarken, 0f, 0.10f);
        var t = level / (float)(levels - 1);
        return 1f - maxDarken * t;
    }

    private static float Corner(string mapId, int cx, int cy)
    {
        var h = StableHash.Of(mapId, cx, cy, salt: 0x71EEu);
        return (h & 0xFFFFu) / 65535f;
    }
}
