namespace OpenSandbox2D.Fishing;

/// <summary>The player's bar in the catch track: rises while held, falls and bounces when released. Pure.</summary>
public sealed class CatchBar
{
    private readonly FishingTuning _t;

    /// <summary>Bottom edge, 0..1-Size.</summary>
    public float Position { get; private set; }
    public float Velocity { get; private set; }
    public float Size => _t.BarSize;
    public float Top => Position + Size;

    public CatchBar(FishingTuning tuning) => _t = tuning;

    public void Update(float dt, bool held)
    {
        if (dt <= 0f)
            return;
        Velocity += (held ? _t.BarLift : -_t.BarGravity) * dt;
        Position += Velocity * dt;
        var max = 1f - Size;
        if (Position < 0f)
        {
            Position = 0f;
            Velocity = Velocity < -0.15f ? -Velocity * _t.BarBounce : 0f;
        }
        else if (Position > max)
        {
            Position = max;
            Velocity = 0f;
        }
    }

    public bool Holds(float fishPosition) => fishPosition >= Position && fishPosition <= Top;
}
