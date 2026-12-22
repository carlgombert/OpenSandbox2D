namespace OpenSandbox2D.Combat.Melee;

public enum MeleeEventKind : byte
{
    /// <summary>A move reached its active frames (whoosh).</summary>
    Swing,
    /// <summary>A strike or slam landed.</summary>
    Hit,
    Blocked,
    /// <summary>The move's active frames ended without contact.</summary>
    Whiff,
    /// <summary>A grab took hold: attacker holds defender.</summary>
    Grabbed,
    /// <summary>The held body broke out of the hold.</summary>
    BreakFree,
    /// <summary>The holder let go (release, time-out, or the holder got hit).</summary>
    Released,
    /// <summary>A body left the ground in a throw or suplex.</summary>
    Thrown,
    /// <summary>A thrown body hit the ground (or a wall).</summary>
    Landed,
    /// <summary>A body was knocked down (tackle, takedown, power hit, bowled over).</summary>
    KnockedDown,
    KnockedOut,
    WokeUp,
    /// <summary>A body on the ground starts getting up.</summary>
    GotUp,
    Dodged
}

/// <summary>Something presentation, AI or police should react to. X/Y = contact ground point.</summary>
public readonly record struct MeleeEvent(
    MeleeEventKind Kind,
    string ActorId,
    string? OtherId,
    MeleeMove Move,
    float X,
    float Y,
    float DirX = 0f,
    float DirY = 0f,
    float Daze = 0f,
    int Damage = 0,
    HitResult Result = HitResult.Hit,
    float Trauma = 0f);
