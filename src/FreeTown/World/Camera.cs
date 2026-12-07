namespace FreeTown.World;

public sealed class Camera
{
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

        // Integer pixels keep tiles crisp.
        X = MathF.Floor(X);
        Y = MathF.Floor(Y);
    }
}
