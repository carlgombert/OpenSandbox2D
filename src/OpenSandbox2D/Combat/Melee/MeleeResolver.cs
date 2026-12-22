namespace OpenSandbox2D.Combat.Melee;

/// <summary>What the resolver needs to know about the body being hit.</summary>
public readonly record struct DefenderView(
    FighterState State,
    float FaceX,
    float FaceY,
    bool Invulnerable,
    float DazeFraction);

/// <summary>Result of one move connecting (or not) with one body.</summary>
public readonly record struct HitOutcome(
    HitResult Result,
    float Daze,
    int Damage,
    float Knockback,
    float Stagger,
    float HitStop,
    float KnockdownSeconds)
{
    public bool Landed => Result is HitResult.Hit or HitResult.Counter or HitResult.Grabbed;
    public static HitOutcome Miss(HitResult result = HitResult.Whiff) => new(result, 0f, 0, 0f, 0f, 0f, 0f);
}

/// <summary>
/// Rock-paper-scissors core: guard stops strikes, grabs go through guard, strikes interrupt grabs and wind-ups.
/// Hits from behind and on a reeling body land harder; a power hit on a heavily dazed body knocks it down.
/// Pure: unit tested.
/// </summary>
public static class MeleeResolver
{
    /// <summary>Behind = the defender faces along the attack, within about 60 degrees.</summary>
    public const float BehindDot = 0.5f;

    /// <param name="dirX">Unit direction from attacker to defender.</param>
    public static HitOutcome Resolve(MeleeMove move, MoveData data, float dirX, float dirY, in DefenderView d, MeleeConfig config)
    {
        var onGround = d.State is FighterState.Down or FighterState.Unconscious;
        if (d.State == FighterState.Airborne)
            return HitOutcome.Miss();
        if (d.Invulnerable || d.State == FighterState.Dodge)
            return HitOutcome.Miss(HitResult.Evaded);
        if (data.GroundOnly != onGround)
            return HitOutcome.Miss();

        if (MeleeMoves.IsGrabAttempt(move))
        {
            // somebody already in a clinch (either side of it) cannot be grabbed by a third body
            if (d.State is FighterState.Clinch or FighterState.Held)
                return HitOutcome.Miss();
            if (move == MeleeMove.Tackle)
                return new HitOutcome(HitResult.Hit, data.Daze, data.Damage, data.Knockback, 0f, data.HitStop, MathF.Max(0.3f, data.Knockdown));
            return new HitOutcome(HitResult.Grabbed, 0f, 0, 0f, 0f, data.HitStop, 0f);
        }

        var behind = IsBehind(d.FaceX, d.FaceY, dirX, dirY);
        if (d.State == FighterState.Guard && !data.Unblockable && !behind && GuardCovers(d.FaceX, d.FaceY, dirX, dirY, config.GuardArc))
        {
            return new HitOutcome(HitResult.Blocked,
                data.Daze * config.GuardChip, 0,
                data.Knockback * config.GuardPush, 0f,
                data.HitStop * 0.6f, 0f);
        }

        var result = d.State == FighterState.Windup ? HitResult.Counter : HitResult.Hit;
        var scale = 1f;
        if (result == HitResult.Counter)
            scale *= config.CounterScale;
        if (behind)
            scale *= config.BehindScale;
        if (d.State is FighterState.Stagger or FighterState.Held)
            scale *= config.OpenScale;

        var daze = data.Daze * scale;
        var knockdown = data.Knockdown;
        var power = move is MeleeMove.Hook or MeleeMove.Kick;
        if (knockdown <= 0f && power && !onGround)
        {
            var after = d.DazeFraction + daze / MathF.Max(1f, config.Daze.Max);
            if (after >= config.KnockdownDazeFraction)
                knockdown = config.PowerKnockdownSeconds;
        }

        var hitStop = data.HitStop * (result == HitResult.Counter ? 1.3f : 1f);
        return new HitOutcome(result, daze, data.Damage, data.Knockback, data.Stagger, hitStop, knockdown);
    }

    public static bool IsBehind(float faceX, float faceY, float dirX, float dirY) =>
        faceX * dirX + faceY * dirY >= BehindDot;

    /// <summary>The guard covers attacks coming at the defender's front within <paramref name="arcDegrees"/>.</summary>
    public static bool GuardCovers(float faceX, float faceY, float dirX, float dirY, float arcDegrees)
    {
        // the attack travels along dir; it arrives from -dir
        var dot = -(faceX * dirX + faceY * dirY);
        return dot >= MathF.Cos(arcDegrees * 0.5f * MathF.PI / 180f);
    }
}
