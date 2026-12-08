namespace FreeTown.World;

public sealed class Camera
{
    /// <summary>Simulation / follow position (float). Snap only when building the draw transform.</summary>
    public float X { get; private set; }
    public float Y { get; private set; }

    public void Follow(
        float targetCenterX,
        float targetCenterY,
        int viewWidth,
        int viewHeight,
        int worldWidth,
        int worldHeight)
    {
        var x = targetCenterX - viewWidth / 2f;
        var y = targetCenterY - viewHeight / 2f;

        var maxX = Math.Max(0, worldWidth - viewWidth);
        var maxY = Math.Max(0, worldHeight - viewHeight);
        X = Math.Clamp(x, 0, maxX);
        Y = Math.Clamp(y, 0, maxY);
    }

    /// <summary>Harness / tests: set top-left without clamping to map bounds.</summary>
    public void SetTopLeft(float x, float y)
    {
        X = x;
        Y = y;
    }

    /// <summary>Center the view on a world point, clamped to map bounds. Keeps float precision.</summary>
    public void CenterOn(
        float worldX,
        float worldY,
        int viewWidth,
        int viewHeight,
        int worldWidth,
        int worldHeight)
    {
        Follow(worldX, worldY, viewWidth, viewHeight, worldWidth, worldHeight);
    }
}
