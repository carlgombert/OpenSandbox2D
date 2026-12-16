namespace OpenSandbox2D.Rendering.Fx;

/// <summary>
/// Camera offset from combat: trauma shake (squared falloff, smooth pseudo-noise), a sprung kick
/// opposite the shot, and a lean toward the crosshair. Pure floats; delta-timed.
/// </summary>
public sealed class CameraFeel
{
    private const float KickStiffness = 260f;
    private const float KickDamping = 26f;
    private const float LeanRate = 7f;

    private float _time;
    private float _kickX;
    private float _kickY;
    private float _kickVx;
    private float _kickVy;
    private float _leanX;
    private float _leanY;

    public float Trauma { get; private set; }
    public float MaxShake { get; set; } = 5f;
    public float TraumaDecay { get; set; } = 1.7f;

    public float OffsetX { get; private set; }
    public float OffsetY { get; private set; }

    public void AddTrauma(float amount) => Trauma = MathF.Min(1f, Trauma + MathF.Max(0f, amount));

    /// <summary>Instant camera shove, px/s worth of velocity along (dirX, dirY).</summary>
    public void Kick(float dirX, float dirY, float pixels)
    {
        // Velocity that peaks near `pixels` of displacement for this spring.
        var v = pixels * 22f;
        _kickVx += dirX * v;
        _kickVy += dirY * v;
    }

    /// <param name="leanX">Desired lean offset in px (0 when holstered).</param>
    public void Update(float dt, float leanX, float leanY)
    {
        if (dt <= 0f)
            return;
        _time += dt;
        Trauma = MathF.Max(0f, Trauma - TraumaDecay * dt);

        // Semi-implicit spring back to rest.
        _kickVx += (-KickStiffness * _kickX - KickDamping * _kickVx) * dt;
        _kickVy += (-KickStiffness * _kickY - KickDamping * _kickVy) * dt;
        _kickX += _kickVx * dt;
        _kickY += _kickVy * dt;

        var k = 1f - MathF.Exp(-LeanRate * dt);
        _leanX += (leanX - _leanX) * k;
        _leanY += (leanY - _leanY) * k;

        var shake = Trauma * Trauma * MaxShake;
        OffsetX = _leanX + _kickX + shake * Noise(_time * 31f, 0.3f);
        OffsetY = _leanY + _kickY + shake * Noise(_time * 29f, 5.1f);
    }

    public void Reset()
    {
        Trauma = 0f;
        _kickX = _kickY = _kickVx = _kickVy = 0f;
        OffsetX = OffsetY = 0f;
    }

    /// <summary>Smooth noise in [-1, 1] from incommensurate sines (no allocation, no RNG).</summary>
    public static float Noise(float t, float seed) =>
        (MathF.Sin(t + seed) * 0.5f +
         MathF.Sin(t * 2.31f + seed * 1.7f) * 0.3f +
         MathF.Sin(t * 4.97f + seed * 3.1f) * 0.2f);
}
