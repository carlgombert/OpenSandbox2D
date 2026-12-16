namespace OpenSandbox2D.Rendering;

/// <summary>
/// Solid AABB in prop sprite pixels (origin = top-left of the sprite).
/// World box = (propX - anchorX + X, propY - anchorY + Y, W, H).
/// </summary>
public readonly struct PropHitbox
{
    public int X { get; }
    public int Y { get; }
    public int W { get; }
    public int H { get; }

    public PropHitbox(int x, int y, int w, int h)
    {
        if (w <= 0 || h <= 0)
            throw new ArgumentOutOfRangeException(nameof(w), "Hitbox size must be > 0.");
        X = x;
        Y = y;
        W = w;
        H = h;
    }

    public void ToWorld(float propX, float propY, int anchorX, int anchorY, out float x, out float y)
    {
        x = propX - anchorX + X;
        y = propY - anchorY + Y;
    }

    /// <summary>Small feet box — used when a solid prop has no authored hitbox.</summary>
    public static PropHitbox DefaultFor(int width, int height, int anchorX, int anchorY)
    {
        var w = Math.Clamp((int)MathF.Round(width * 0.45f), 4, Math.Max(4, width));
        var h = Math.Clamp(Math.Max(3, height / 6), 3, Math.Min(8, Math.Max(3, height)));
        var x = anchorX - w / 2;
        var y = anchorY - h;
        x = Math.Clamp(x, 0, Math.Max(0, width - w));
        y = Math.Clamp(y, 0, Math.Max(0, height - h));
        return new PropHitbox(x, y, w, h);
    }
}
