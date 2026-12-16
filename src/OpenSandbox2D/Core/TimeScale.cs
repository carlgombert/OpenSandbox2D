namespace OpenSandbox2D.Core;

public sealed class TimeScale
{
    public float Scale { get; private set; } = 1f;

    public void Set(float scale) => Scale = Math.Clamp(scale, 0f, 4f);

    public float ScaleDelta(float deltaSeconds) => deltaSeconds * Scale;
}
