namespace OpenSandbox2D.Combat.Melee;

/// <summary>The situation a melee button is pressed in. Built by <see cref="MeleeSim"/> each press. Pure.</summary>
public readonly record struct MeleeContext
{
    /// <summary>A target was found in front of the attacker.</summary>
    public bool HasTarget { get; init; }
    /// <summary>Feet-to-feet distance to the target.</summary>
    public float Distance { get; init; }
    /// <summary>The attacker is holding the target in a clinch.</summary>
    public bool Holding { get; init; }
    /// <summary>The attacker is held by someone.</summary>
    public bool Held { get; init; }
    /// <summary>The target lies on the ground (knocked down or out).</summary>
    public bool TargetDown { get; init; }
    /// <summary>The target is out cold.</summary>
    public bool TargetUnconscious { get; init; }
    /// <summary>The attacker stands behind the target.</summary>
    public bool Behind { get; init; }
    /// <summary>Movement input points at the target.</summary>
    public bool MovingToward { get; init; }
    /// <summary>Movement input points away from the target.</summary>
    public bool MovingAway { get; init; }
    /// <summary>Any movement input at all.</summary>
    public bool Moving { get; init; }
    public bool Sprinting { get; init; }
    /// <summary>0 = next punch is the jab, 1 = cross, 2 = hook.</summary>
    public int ComboStep { get; init; }
    public bool DodgeReady { get; init; }
}

/// <summary>
/// Turns one of three buttons into a move from context: facing, distance, target state, an existing hold and
/// movement direction. Pure: unit tested.
/// </summary>
public static class MoveSelector
{
    /// <summary>Extra distance past a kick's reach that a moving-in Attack still picks the kick for.</summary>
    public const float KickStepIn = 10f;

    public static MeleeMove Select(MeleeButton button, in MeleeContext c, MeleeConfig config)
    {
        if (c.Held)
            return MeleeMove.None;   // a held body can only struggle (the sim counts presses)

        return button switch
        {
            MeleeButton.Attack => SelectAttack(in c, config),
            MeleeButton.Grab => SelectGrab(in c, config),
            MeleeButton.Guard => SelectGuard(in c),
            _ => MeleeMove.None
        };
    }

    private static MeleeMove SelectAttack(in MeleeContext c, MeleeConfig config)
    {
        if (c.Holding)
            return MeleeMove.Knee;

        if (c.HasTarget && c.TargetDown)
        {
            // stand over a body on the ground: hit down at it; out of reach, step in with a normal punch
            return c.Distance <= config.Move(MeleeMove.GroundPound).Reach ? MeleeMove.GroundPound : Punch(c.ComboStep);
        }

        if (c.HasTarget && c.MovingAway && c.Distance <= config.Move(MeleeMove.Shove).Reach + 4f)
            return MeleeMove.Shove;

        if (c.HasTarget && c.MovingToward && c.ComboStep == 0 &&
            c.Distance <= config.Move(MeleeMove.Kick).Reach + KickStepIn)
            return MeleeMove.Kick;

        return Punch(c.ComboStep);
    }

    private static MeleeMove Punch(int comboStep) => comboStep switch
    {
        <= 0 => MeleeMove.Jab,
        1 => MeleeMove.Cross,
        _ => MeleeMove.Hook
    };

    private static MeleeMove SelectGrab(in MeleeContext c, MeleeConfig config)
    {
        if (c.Holding)
        {
            if (!c.Moving)
                return MeleeMove.Suplex;
            return c.MovingToward ? MeleeMove.Takedown : MeleeMove.Throw;
        }

        // a body on the ground is not grappled; carrying it belongs to the carry system
        if (c.HasTarget && c.TargetDown)
            return MeleeMove.None;

        if (c.HasTarget && c.Sprinting && c.MovingToward && c.Distance <= config.TackleRange)
            return MeleeMove.Tackle;

        return MeleeMove.Grab;
    }

    private static MeleeMove SelectGuard(in MeleeContext c)
    {
        if (c.Holding)
            return MeleeMove.Release;
        if (c.Moving && c.DodgeReady)
            return MeleeMove.Dodge;
        return MeleeMove.None;   // plain guard: the sim holds the guard while the button is down
    }
}
