namespace OpenSandbox2D.Rendering;

public enum PropShadowMode
{
    Silhouette,
    Blob,
    None
}

public sealed class PropShadowSettings
{
    public PropShadowMode Mode { get; }
    public float OffsetX { get; }
    public float OffsetY { get; }
    public float Scale { get; }

    public PropShadowSettings(PropShadowMode mode, float offsetX = 0f, float offsetY = 0f, float scale = 1f)
    {
        Mode = mode;
        OffsetX = offsetX;
        OffsetY = offsetY;
        Scale = scale <= 0f ? 1f : scale;
    }

    /// <summary>
    /// Default outdoor prop shadow: shape-cast silhouette from opaque pixels.
    /// Interior draw still downgrades silhouette → blob. Explicit JSON mode wins.
    /// </summary>
    public static PropShadowSettings DefaultFor(string id, int height) =>
        new(PropShadowMode.Silhouette);
}
