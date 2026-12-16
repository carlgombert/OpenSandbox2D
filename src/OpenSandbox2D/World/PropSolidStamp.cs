using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.World;

/// <summary>
/// Helpers for marking tiles that overlap a prop hitbox (decals / masks only).
/// Runtime player/NPC collision uses <see cref="WorldSolidBox"/> AABBs, not tile stamps.
/// </summary>
public static class PropSolidStamp
{
    public static void StampHitbox(
        bool[] mask,
        int mapWidth,
        int mapHeight,
        int tileSize,
        float propX,
        float propY,
        int anchorX,
        int anchorY,
        in PropHitbox hitbox)
    {
        if (tileSize <= 0)
            return;

        hitbox.ToWorld(propX, propY, anchorX, anchorY, out var bx, out var by);
        var left = (int)MathF.Floor(bx / tileSize);
        var right = (int)MathF.Floor((bx + hitbox.W - 0.001f) / tileSize);
        var top = (int)MathF.Floor(by / tileSize);
        var bottom = (int)MathF.Floor((by + hitbox.H - 0.001f) / tileSize);

        for (var ty = top; ty <= bottom; ty++)
        {
            if (ty < 0 || ty >= mapHeight)
                continue;
            for (var tx = left; tx <= right; tx++)
            {
                if (tx < 0 || tx >= mapWidth)
                    continue;
                mask[ty * mapWidth + tx] = true;
            }
        }
    }

    /// <summary>Fallback when prop art is unknown: single tile under the feet.</summary>
    public static void StampPoint(
        bool[] collision,
        int mapWidth,
        int mapHeight,
        int tileSize,
        float x,
        float y)
    {
        var tx = (int)(x / tileSize);
        var ty = (int)((y - 1) / tileSize);
        if (tx < 0 || ty < 0 || tx >= mapWidth || ty >= mapHeight)
            return;
        collision[ty * mapWidth + tx] = true;
    }
}
