namespace OpenSandbox2D.Combat.Melee;

/// <summary>The three melee inputs. Which move comes out depends on the situation (<see cref="MoveSelector"/>).</summary>
public enum MeleeButton : byte
{
    None = 0,
    /// <summary>Strike: punches, kick, shove, knee from the clinch, ground-and-pound.</summary>
    Attack = 1,
    /// <summary>Grapple: grab, tackle, and from a hold the throw, suplex or takedown.</summary>
    Grab = 2,
    /// <summary>Guard (held). Tapped while moving it is a dodge step; while holding someone it lets go.</summary>
    Guard = 3
}

/// <summary>Every move in the unarmed moveset. Frame data lives in <c>content/data/melee.json</c>.</summary>
public enum MeleeMove : byte
{
    None = 0,
    Jab,
    Cross,
    Hook,
    Kick,
    Shove,
    Grab,
    Tackle,
    Knee,
    Throw,
    Suplex,
    Takedown,
    GroundPound,
    Release,
    Dodge
}

/// <summary>What a fighter's body is doing right now.</summary>
public enum FighterState : byte
{
    Idle = 0,
    /// <summary>Telegraph before the active frames (cancelled if hit).</summary>
    Windup,
    /// <summary>The move can connect.</summary>
    Active,
    /// <summary>After the move: open to punishment.</summary>
    Recovery,
    Guard,
    Dodge,
    /// <summary>Reeling from a hit: cannot act.</summary>
    Stagger,
    /// <summary>Holding someone in a clinch.</summary>
    Clinch,
    /// <summary>Held in someone else's clinch: can only struggle.</summary>
    Held,
    /// <summary>Thrown through the air.</summary>
    Airborne,
    /// <summary>Knocked down, conscious, about to get up.</summary>
    Down,
    /// <summary>Knocked out cold.</summary>
    Unconscious
}

/// <summary>How a hit was resolved against the defender.</summary>
public enum HitResult : byte
{
    Whiff = 0,
    Hit,
    Blocked,
    /// <summary>Hit during the defender's wind-up: interrupts it and lands harder.</summary>
    Counter,
    /// <summary>A grab that caught the defender.</summary>
    Grabbed,
    /// <summary>The defender was mid-dodge.</summary>
    Evaded
}

public static class MeleeMoves
{
    public static bool IsStrike(MeleeMove m) =>
        m is MeleeMove.Jab or MeleeMove.Cross or MeleeMove.Hook or MeleeMove.Kick or MeleeMove.Knee or MeleeMove.GroundPound;

    public static bool IsGrabAttempt(MeleeMove m) => m is MeleeMove.Grab or MeleeMove.Tackle;

    /// <summary>Moves that start from a clinch and send the held body to the ground.</summary>
    public static bool IsSlam(MeleeMove m) => m is MeleeMove.Throw or MeleeMove.Suplex or MeleeMove.Takedown;

    /// <summary>Content key in melee.json ("ground_pound" for <see cref="MeleeMove.GroundPound"/>).</summary>
    public static string Key(MeleeMove m) => m switch
    {
        MeleeMove.GroundPound => "ground_pound",
        _ => m.ToString().ToLowerInvariant()
    };
}
