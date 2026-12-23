namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// A stick-driven pointer in virtual pixels. Every mouse-first panel already hit-tests the pointer, so
/// moving this and pressing A reaches every button without per-screen focus code.
/// </summary>
public sealed class VirtualCursor
{
    private float _boostHold;

    public float X { get; private set; }
    public float Y { get; private set; }
    public float Width { get; }
    public float Height { get; }

    public VirtualCursor(float width, float height)
    {
        Width = width;
        Height = height;
        X = width / 2f;
        Y = height / 2f;
    }

    public void Warp(float x, float y)
    {
        X = Math.Clamp(x, 0f, Width - 1f);
        Y = Math.Clamp(y, 0f, Height - 1f);
        _boostHold = 0f;
    }

    /// <summary>Moves by a shaped stick vector. Returns true when the cursor moved.</summary>
    public bool Update(float sx, float sy, float speed, float boost, float dt)
    {
        var mag = MathF.Sqrt(sx * sx + sy * sy);
        if (mag <= 1e-4f)
        {
            _boostHold = 0f;
            return false;
        }

        // Full deflection for a moment ramps up to the boost speed for crossing the screen.
        _boostHold = mag > 0.92f ? _boostHold + dt : 0f;
        var ramp = Math.Clamp((_boostHold - 0.25f) / 0.45f, 0f, 1f);
        var v = speed * (1f + (MathF.Max(1f, boost) - 1f) * ramp);
        var ox = X;
        var oy = Y;
        X = Math.Clamp(X + sx * v * dt, 0f, Width - 1f);
        Y = Math.Clamp(Y + sy * v * dt, 0f, Height - 1f);
        return X != ox || Y != oy;
    }
}
