namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Turns combat feedback into motor levels. It watches the player's gun recoil and hurt vignette (both
/// jump when something happens and then decay) and starts a short pulse on each rise, so combat code needs
/// no rumble calls. Low = heavy left motor, High = light right motor.
/// </summary>
public sealed class RumbleMixer
{
    private float _lastRecoil;
    private float _lastHurt;
    private float _low;
    private float _high;
    private float _lowTime;
    private float _highTime;

    public float Low => _lowTime > 0f ? _low : 0f;
    public float High => _highTime > 0f ? _high : 0f;

    /// <summary>
    /// Feed this frame's absolute gun recoil (pixels; melee lunges read negative upstream, pass |value|)
    /// and hurt vignette (0..1).
    /// </summary>
    public void Observe(float recoil, float hurt, float dt, float strength = 1f)
    {
        recoil = MathF.Abs(recoil);
        if (recoil > _lastRecoil + 0.5f)
        {
            // Pistol recoil is ~2 px, shotgun ~6: a heavier gun kicks harder and a little longer.
            var k = Math.Clamp(recoil / 6f, 0.25f, 1f);
            Pulse(0.25f * k, 0.55f * k + 0.15f, 0.06f + 0.06f * k, strength);
        }

        if (hurt > _lastHurt + 0.3f)
            Pulse(0.85f, 0.45f, 0.22f, strength);

        _lastRecoil = recoil;
        _lastHurt = hurt;
        _lowTime = MathF.Max(0f, _lowTime - dt);
        _highTime = MathF.Max(0f, _highTime - dt);
    }

    public void Pulse(float low, float high, float seconds, float strength = 1f)
    {
        var s = Math.Clamp(strength, 0f, 1f);
        if (low * s >= Low)
        {
            _low = Math.Clamp(low * s, 0f, 1f);
            _lowTime = MathF.Max(_lowTime, seconds);
        }

        if (high * s >= High)
        {
            _high = Math.Clamp(high * s, 0f, 1f);
            _highTime = MathF.Max(_highTime, seconds);
        }
    }

    public void Stop()
    {
        _lowTime = 0f;
        _highTime = 0f;
    }
}
