using OpenSandbox2D.Net;

namespace OpenSandbox2D.Throwing;

/// <summary>Host-side sanity limits for what a guest says its throw did. Pure.</summary>
public static class ThrowNetRules
{
    /// <summary>Above the heaviest throwable's hardest hit.</summary>
    public const int MaxDamage = 40;
    public const float MaxKnockback = 400f;
    public const float MaxKnockdownSeconds = 4f;

    public static ThrowHitMessage ClampHit(ThrowHitMessage hit)
    {
        var len = MathF.Sqrt(hit.DirX * hit.DirX + hit.DirY * hit.DirY);
        var (dx, dy) = len > 0.001f && float.IsFinite(len) ? (hit.DirX / len, hit.DirY / len) : (0f, 1f);
        return hit with
        {
            Damage = Math.Clamp(hit.Damage, 0, MaxDamage),
            Knockback = float.IsFinite(hit.Knockback) ? Math.Clamp(hit.Knockback, 0f, MaxKnockback) : 0f,
            Knockdown = float.IsFinite(hit.Knockdown) ? Math.Clamp(hit.Knockdown, 0f, MaxKnockdownSeconds) : 0f,
            DirX = dx,
            DirY = dy
        };
    }
}
