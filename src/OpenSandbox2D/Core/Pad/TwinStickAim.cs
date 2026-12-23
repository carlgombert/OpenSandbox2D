namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Twin-stick crosshair: the right stick's direction picks the aim direction and its deflection the
/// crosshair's distance from the shoulder. Released, the aim stays put; after a short delay with the
/// player walking it swings round to the walking direction.
/// </summary>
public sealed class TwinStickAim
{
    private float _idle;

    public float DirX { get; private set; } = 1f;
    public float DirY { get; private set; }
    public float Radius { get; private set; } = 40f;
    /// <summary>The stick is pushed this frame (aim assist only helps an active aim).</summary>
    public bool Aiming { get; private set; }

    public float OffsetX => DirX * Radius;
    public float OffsetY => DirY * Radius;

    public void Reset(float dirX, float dirY, float radius)
    {
        var len = MathF.Sqrt(dirX * dirX + dirY * dirY);
        if (len > 1e-4f)
        {
            DirX = dirX / len;
            DirY = dirY / len;
        }

        Radius = radius;
        _idle = 0f;
    }

    public void Update(float aimX, float aimY, float walkX, float walkY, PadTuning t, float dt)
    {
        var mag = MathF.Min(1f, MathF.Sqrt(aimX * aimX + aimY * aimY));
        var k = 1f - MathF.Exp(-MathF.Max(1f, t.AimSmoothing) * dt);
        Aiming = mag > 1e-4f;
        if (Aiming)
        {
            _idle = 0f;
            Turn(aimX / mag, aimY / mag, k);
            var target = (t.AimRadiusMin + (t.AimRadiusMax - t.AimRadiusMin) * mag) * MathF.Max(0.1f, t.AimSensitivity);
            Radius += (target - Radius) * k;
            return;
        }

        _idle += dt;
        var walk = MathF.Sqrt(walkX * walkX + walkY * walkY);
        if (t.AimFollowsMove && walk > 1e-4f && _idle >= t.AimFollowDelay)
        {
            var slow = 1f - MathF.Exp(-10f * dt);
            Turn(walkX / walk, walkY / walk, slow);
            var rest = (t.AimRadiusMin + t.AimRadiusMax) * 0.4f * MathF.Max(0.1f, t.AimSensitivity);
            Radius += (rest - Radius) * slow;
        }
    }

    private void Turn(float tx, float ty, float k)
    {
        // Lerp then renormalise; a near-opposite flick snaps instead of passing through zero length.
        var nx = DirX + (tx - DirX) * k;
        var ny = DirY + (ty - DirY) * k;
        var len = MathF.Sqrt(nx * nx + ny * ny);
        if (len < 0.2f)
        {
            DirX = tx;
            DirY = ty;
            return;
        }

        DirX = nx / len;
        DirY = ny / len;
    }
}
