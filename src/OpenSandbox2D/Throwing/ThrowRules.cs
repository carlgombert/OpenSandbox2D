namespace OpenSandbox2D.Throwing;

/// <summary>A thing someone could lift: what it is and where it lies (ground point, world px).</summary>
public readonly record struct LiftCandidate<T>(T Thing, float X, float Y);

/// <summary>Damage, breaking and what to lift: the rules around a throw. Pure.</summary>
public static class ThrowRules
{
    /// <summary>A breakable thing breaks on an impact at or above its break speed.</summary>
    public static bool Breaks(ThrowableDef def, float impactSpeed) =>
        def.Breaks && impactSpeed >= def.BreakSpeed;

    /// <summary>
    /// Damage to a person struck at <paramref name="impactSpeed"/>: the listed damage at the reference speed, less
    /// for a soft lob, a little more for a hard throw. A thing with damage at all always does at least 1.
    /// </summary>
    public static int Damage(ThrowableDef def, float impactSpeed, ThrowTuning t)
    {
        if (def.Damage <= 0)
            return 0;
        var scale = Math.Clamp(impactSpeed / t.DamageRefSpeed, 0.35f, 1.25f);
        return Math.Max(1, (int)MathF.Round(def.Damage * scale));
    }

    /// <summary>Shove a struck person gets, scaled like the damage.</summary>
    public static float Knockback(ThrowableDef def, float impactSpeed, ThrowTuning t) =>
        def.Knockback * Math.Clamp(impactSpeed / t.DamageRefSpeed, 0.35f, 1.25f);

    /// <summary>Seconds a struck person goes down for: only a solid hit with something that floors people.</summary>
    public static float KnockdownSeconds(ThrowableDef def, float impactSpeed, ThrowTuning t) =>
        def.Knockdown > 0f && impactSpeed >= t.DamageRefSpeed * 0.5f ? def.Knockdown : 0f;

    /// <summary>
    /// The thing to lift from (px, py) facing (faceX, faceY): the nearest within <paramref name="reach"/>, things in
    /// front counting as nearer than things behind. Null when nothing is in reach.
    /// </summary>
    public static LiftCandidate<T>? PickNearest<T>(
        IEnumerable<LiftCandidate<T>> candidates, float px, float py, float faceX, float faceY, float reach)
    {
        LiftCandidate<T>? best = null;
        var bestScore = float.MaxValue;
        foreach (var c in candidates)
        {
            var dx = c.X - px;
            var dy = c.Y - py;
            var d = MathF.Sqrt(dx * dx + dy * dy);
            if (d > reach)
                continue;
            var ahead = d > 0.01f ? (dx * faceX + dy * faceY) / d : 1f;   // -1 behind .. 1 in front
            var score = d * (1.25f - 0.35f * ahead);
            if (score >= bestScore)
                continue;
            bestScore = score;
            best = c;
        }

        return best;
    }

    /// <summary>
    /// Whether an NPC wants to throw: it is fighting someone it can reach with a throw, does not have a gun in hand,
    /// and its cooldown is over.
    /// </summary>
    public static bool NpcWantsToThrow(bool alerted, bool armed, float cooldown, float distanceToTarget, float maxRange) =>
        alerted && !armed && cooldown <= 0f && distanceToTarget > 24f && distanceToTarget <= maxRange;
}
