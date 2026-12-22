namespace OpenSandbox2D.Throwing;

/// <summary>Starting velocity of a throw: ground velocity, upward speed, and where and when it comes down.</summary>
public readonly record struct ThrowLaunch(float Vx, float Vy, float Vz, float Range, float FlightTime, float LandX, float LandY);

/// <summary>
/// Someone a thrown thing can strike: feet at (<see cref="FootX"/>, <see cref="FootY"/>), a body
/// <see cref="Radius"/> px wide each side. <see cref="PlayerId"/> is -1 for NPCs.
/// </summary>
public readonly record struct ThrowTarget(string Id, float FootX, float FootY, float Radius, int PlayerId = -1);

public enum ThrowImpactKind
{
    /// <summary>Struck a person.</summary>
    Target,
    /// <summary>Struck a wall or solid prop.</summary>
    Wall,
    /// <summary>Came down on the floor.</summary>
    Ground
}

/// <summary>What happened to a thrown thing this step. <see cref="Broke"/>: it broke on this impact.</summary>
public readonly record struct ThrowImpact(
    ThrowImpactKind Kind,
    string? TargetId,
    int TargetPlayerId,
    float X,
    float Y,
    float Speed,
    float DirX,
    float DirY,
    bool Broke);

/// <summary>
/// Pseudo-3D ballistics for thrown things: an arc with height and gravity, walls that bounce it back, people it
/// strikes on the way, landings that bounce then skid to rest, and breaking on a hard enough impact. Pure.
/// </summary>
public static class ThrowPhysics
{
    /// <summary>Longest throw for a thing of <paramref name="weight"/> kg.</summary>
    public static float MaxRange(float weight, ThrowTuning t) =>
        MathF.Max(t.MinRange, t.MaxRange / (1f + MathF.Max(0f, weight) / t.RangeFalloff));

    /// <summary>Ground speed a thing of <paramref name="weight"/> kg leaves the hands at.</summary>
    public static float Speed(float weight, ThrowTuning t) =>
        MathF.Max(t.MinSpeed, t.ThrowSpeed / (1f + MathF.Max(0f, weight) / t.SpeedFalloff));

    /// <summary>
    /// Aim a throw from (fromX, fromY) at height <paramref name="fromZ"/> to land on (toX, toY), cut short at the
    /// weight's <see cref="MaxRange"/>. With no direction (target on top of the thrower) it goes <paramref name="fallbackDirX"/>/Y.
    /// </summary>
    public static ThrowLaunch Aim(
        float fromX, float fromY, float fromZ, float toX, float toY, float weight, ThrowTuning t,
        float fallbackDirX = 0f, float fallbackDirY = 1f)
    {
        var dx = toX - fromX;
        var dy = toY - fromY;
        var d = MathF.Sqrt(dx * dx + dy * dy);
        float dirX, dirY;
        if (d < 0.5f)
        {
            var fl = MathF.Sqrt(fallbackDirX * fallbackDirX + fallbackDirY * fallbackDirY);
            (dirX, dirY) = fl > 0.001f ? (fallbackDirX / fl, fallbackDirY / fl) : (0f, 1f);
            d = 0f;
        }
        else
        {
            dirX = dx / d;
            dirY = dy / d;
        }

        var range = MathF.Min(d, MaxRange(weight, t));
        var flight = MathF.Max(t.MinFlight, range / Speed(weight, t));
        var ground = range / flight;
        // z(T) = z0 + vz*T - g*T²/2 = 0
        var vz = (0.5f * t.Gravity * flight * flight - fromZ) / flight;
        return new ThrowLaunch(dirX * ground, dirY * ground, vz, range, flight,
            fromX + dirX * range, fromY + dirY * range);
    }

    /// <summary>Where a launch is after <paramref name="seconds"/> with nothing in the way: ground point and height.</summary>
    public static (float X, float Y, float Z) PointAt(float fromX, float fromY, float fromZ, in ThrowLaunch l, float seconds, ThrowTuning t) =>
        (fromX + l.Vx * seconds, fromY + l.Vy * seconds,
         MathF.Max(0f, fromZ + l.Vz * seconds - 0.5f * t.Gravity * seconds * seconds));

    /// <summary>
    /// Advance a flying or sliding thing by <paramref name="dt"/>. <paramref name="solid"/> says whether a ground point is
    /// inside a wall or solid prop. What it hits is added to <paramref name="impacts"/>; a break ends it
    /// (<see cref="ThrowPhase.Gone"/>), and a slide that slows enough comes to rest.
    /// </summary>
    public static void Step(
        ThrownObject o, float dt, ThrowTuning t, Func<float, float, bool> solid,
        IReadOnlyList<ThrowTarget> targets, List<ThrowImpact> impacts)
    {
        if (dt <= 0f || !o.Moving)
            return;
        o.Age += dt;

        var travel = (MathF.Abs(o.Vx) + MathF.Abs(o.Vy) + MathF.Abs(o.Vz)) * dt;
        var steps = Math.Clamp((int)MathF.Ceiling(travel / 2f), 1, 12);
        var h = dt / steps;
        for (var s = 0; s < steps && o.Moving; s++)
        {
            if (o.Phase == ThrowPhase.Flying)
                StepAir(o, h, t, solid, targets, impacts);
            else
                StepSlide(o, h, t, solid, impacts);
        }
    }

    private static void StepAir(
        ThrownObject o, float h, ThrowTuning t, Func<float, float, bool> solid,
        IReadOnlyList<ThrowTarget> targets, List<ThrowImpact> impacts)
    {
        o.Vz -= t.Gravity * h;
        o.Z += o.Vz * h;
        o.Angle += o.Spin * h;
        if (MoveThroughWalls(o, h, t, solid, impacts) && o.Phase == ThrowPhase.Gone)
            return;

        if (o.Z < t.TargetHeight)
        {
            foreach (var target in targets)
            {
                if (o.Struck.Contains(target.Id) || IsThrower(o, target))
                    continue;
                var ex = (o.X - target.FootX) / target.Radius;
                var ey = (o.Y - (target.FootY - 2f)) / (target.Radius * 0.6f);
                if (ex * ex + ey * ey > 1f)
                    continue;
                o.Struck.Add(target.Id);
                var speed = MathF.Sqrt(o.Vx * o.Vx + o.Vy * o.Vy + o.Vz * o.Vz);
                var (dirX, dirY) = Dir(o.Vx, o.Vy);
                var broke = ThrowRules.Breaks(o.Def, speed);
                impacts.Add(new ThrowImpact(ThrowImpactKind.Target, target.Id, target.PlayerId, o.X, o.Y, speed, dirX, dirY, broke));
                if (broke)
                {
                    o.Phase = ThrowPhase.Gone;
                    return;
                }

                // it glances off and drops
                o.Vx *= -t.HitDamping;
                o.Vy *= -t.HitDamping;
                o.Vz = MathF.Max(o.Vz * 0.3f, 30f);
                o.Spin *= -0.6f;
                break;
            }
        }

        if (o.Z > 0f)
            return;

        o.Z = 0f;
        var down = -o.Vz;
        var ground = o.GroundSpeed;
        var impact = MathF.Sqrt(down * down + ground * ground) * t.GroundImpactScale;
        var (dx, dy) = Dir(o.Vx, o.Vy);
        if (down > t.BounceMinSpeed)
        {
            var breaks = ThrowRules.Breaks(o.Def, impact);
            impacts.Add(new ThrowImpact(ThrowImpactKind.Ground, null, -1, o.X, o.Y, impact, dx, dy, breaks));
            if (breaks)
            {
                o.Phase = ThrowPhase.Gone;
                return;
            }
        }

        if (down > t.BounceMinSpeed && o.Def.Bounce > 0.01f)
        {
            o.Vz = down * o.Def.Bounce;
            o.Vx *= 0.6f;
            o.Vy *= 0.6f;
            o.Spin *= 0.5f;
            return;
        }

        o.Vz = 0f;
        o.Spin = 0f;
        o.Phase = ThrowPhase.Sliding;
        o.Age = 0f;
    }

    private static void StepSlide(ThrownObject o, float h, ThrowTuning t, Func<float, float, bool> solid, List<ThrowImpact> impacts)
    {
        var drag = MathF.Exp(-t.Friction * h);
        o.Vx *= drag;
        o.Vy *= drag;
        MoveThroughWalls(o, h, t, solid, impacts);
        if (o.Phase == ThrowPhase.Sliding && o.GroundSpeed < t.SettleSpeed)
        {
            o.Vx = o.Vy = 0f;
            o.Phase = ThrowPhase.Resting;
            o.Age = 0f;
        }
    }

    /// <summary>Move along the ground, axis by axis, bouncing back off solids. True when it struck one.</summary>
    private static bool MoveThroughWalls(ThrownObject o, float h, ThrowTuning t, Func<float, float, bool> solid, List<ThrowImpact> impacts)
    {
        var struck = false;
        var nx = o.X + o.Vx * h;
        if (solid(nx, o.Y))
        {
            struck = true;
            if (WallImpact(o, t, impacts, MathF.Abs(o.Vx), MathF.Sign(o.Vx), 0f))
                return true;
            o.Vx = -o.Vx * MathF.Max(0.15f, o.Def.Bounce);
        }
        else
        {
            o.X = nx;
        }

        var ny = o.Y + o.Vy * h;
        if (solid(o.X, ny))
        {
            struck = true;
            if (WallImpact(o, t, impacts, MathF.Abs(o.Vy), 0f, MathF.Sign(o.Vy)))
                return true;
            o.Vy = -o.Vy * MathF.Max(0.15f, o.Def.Bounce);
        }
        else
        {
            o.Y = ny;
        }

        return struck;
    }

    /// <summary>A wall struck head-on at <paramref name="speed"/>. True when it broke.</summary>
    private static bool WallImpact(ThrownObject o, ThrowTuning t, List<ThrowImpact> impacts, float speed, float dirX, float dirY)
    {
        if (speed < t.SettleSpeed * 2f)
            return false;
        var broke = ThrowRules.Breaks(o.Def, speed);
        impacts.Add(new ThrowImpact(ThrowImpactKind.Wall, null, -1, o.X, o.Y, speed, dirX, dirY, broke));
        if (broke)
            o.Phase = ThrowPhase.Gone;
        return broke;
    }

    private static bool IsThrower(ThrownObject o, in ThrowTarget target) =>
        (target.PlayerId >= 0 && target.PlayerId == o.ThrowerPlayerId) ||
        (target.PlayerId < 0 && o.ThrownBy(target.Id)) ||
        (o.Source == ThrowSource.Body && string.Equals(o.Key, target.Id, StringComparison.OrdinalIgnoreCase));

    private static (float X, float Y) Dir(float x, float y)
    {
        var l = MathF.Sqrt(x * x + y * y);
        return l > 0.001f ? (x / l, y / l) : (0f, 0f);
    }
}
