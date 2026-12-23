namespace OpenSandbox2D.Core.Pad;

public readonly record struct AimTarget(float X, float Y);

/// <summary>
/// Modest, fair aim assist: when the stick already points within a small cone of a hostile, the aim
/// bends a few degrees toward it. It never locks on, never turns the player toward someone they are not
/// already aiming at, and never helps beyond <see cref="PadTuning.AimAssistRange"/>.
/// </summary>
public static class AimAssist
{
    public static (float X, float Y) Bend(
        float originX,
        float originY,
        float dirX,
        float dirY,
        IReadOnlyList<AimTarget> targets,
        PadTuning t)
    {
        if (!t.AimAssist || targets.Count == 0)
            return (dirX, dirY);

        var cone = t.AimAssistConeDegrees * MathF.PI / 180f;
        var best = float.MaxValue;
        var bestSign = 0f;
        foreach (var tg in targets)
        {
            var tx = tg.X - originX;
            var ty = tg.Y - originY;
            var dist = MathF.Sqrt(tx * tx + ty * ty);
            if (dist < 4f || dist > t.AimAssistRange)
                continue;
            tx /= dist;
            ty /= dist;
            var dot = Math.Clamp(dirX * tx + dirY * ty, -1f, 1f);
            var angle = MathF.Acos(dot);
            if (angle > cone || angle >= best)
                continue;
            best = angle;
            bestSign = MathF.Sign(dirX * ty - dirY * tx);
        }

        if (bestSign == 0f)
            return (dirX, dirY);

        var maxBend = t.AimAssistMaxBendDegrees * MathF.PI / 180f;
        var bend = MathF.Min(best * Math.Clamp(t.AimAssistStrength, 0f, 1f), maxBend) * bestSign;
        var c = MathF.Cos(bend);
        var s = MathF.Sin(bend);
        return (dirX * c - dirY * s, dirX * s + dirY * c);
    }
}
