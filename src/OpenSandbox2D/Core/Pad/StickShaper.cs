namespace OpenSandbox2D.Core.Pad;

/// <summary>Radial deadzone, outer saturation, anti-deadzone and response curve for one thumbstick.</summary>
public static class StickShaper
{
    /// <summary>
    /// Shapes a raw stick vector. Inside <paramref name="inner"/> the result is zero; at or past
    /// <paramref name="outer"/> it has length 1. Between them the live range is rescaled to
    /// [<paramref name="antiDeadzone"/>, 1] after raising it to <paramref name="curve"/>, so the first
    /// movement past the deadzone already registers and small deflections stay precise. Direction is kept.
    /// </summary>
    public static (float X, float Y) Shape(float x, float y, float inner, float outer, float antiDeadzone = 0f, float curve = 1f)
    {
        var mag = MathF.Sqrt(x * x + y * y);
        if (mag <= inner || mag <= 1e-6f)
            return (0f, 0f);

        var span = MathF.Max(1e-4f, outer - inner);
        var t = Math.Clamp((mag - inner) / span, 0f, 1f);
        if (curve > 0f && MathF.Abs(curve - 1f) > 1e-4f)
            t = MathF.Pow(t, curve);
        var anti = Math.Clamp(antiDeadzone, 0f, 0.95f);
        var outMag = anti + (1f - anti) * t;
        return (x / mag * outMag, y / mag * outMag);
    }

    public static float Length(float x, float y) => MathF.Sqrt(x * x + y * y);
}
