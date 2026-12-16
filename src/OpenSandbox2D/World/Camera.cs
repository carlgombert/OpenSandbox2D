namespace OpenSandbox2D.World;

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

        X = Axis(x, viewWidth, worldWidth);
        Y = Axis(y, viewHeight, worldHeight);
    }

    /// <summary>Clamp to the map; a map smaller than the view is centred in it.</summary>
    private static float Axis(float pos, int view, int world) =>
        world <= view ? (world - view) / 2f : Math.Clamp(pos, 0, world - view);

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
