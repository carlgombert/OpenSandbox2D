namespace OpenSandbox2D.Rendering;

/// <summary>Pure placement math for scaled prop silhouette shadows.</summary>
public static class PropShadowDraw
{
    /// <summary>
    /// World top-left of the scaled silhouette quad so feet stay at (propX, propY).
    /// </summary>
    public static void ScaledTopLeft(
        float propX,
        float propY,
        int anchorX,
        int anchorY,
        int originX,
        int originY,
        float scale,
        float offsetX,
        float offsetY,
        out float worldX,
        out float worldY)
    {
        if (scale <= 0f)
            scale = 1f;
        var feetLocalX = anchorX - originX;
        var feetLocalY = anchorY - originY;
        worldX = propX + offsetX - feetLocalX * scale;
        worldY = propY + offsetY - feetLocalY * scale;
    }
}
