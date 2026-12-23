namespace OpenSandbox2D.Combat.Melee;

/// <summary>One body's melee state machine. Owned and stepped by <see cref="MeleeSim"/>. Pure.</summary>
public sealed class MeleeFighter
{
    public FighterState State { get; internal set; }
    /// <summary>The move being played (Windup, Active, Recovery), or None.</summary>
    public MeleeMove Move { get; internal set; }
    /// <summary>Seconds left in the current state.</summary>
    public float Timer { get; internal set; }
    /// <summary>Length of the current state (for animation progress).</summary>
    public float Length { get; internal set; }
    /// <summary>Unit direction of the current move (or the last one).</summary>
    public float DirX { get; internal set; }
    public float DirY { get; internal set; } = 1f;

    /// <summary>Id of the body this fighter holds in a clinch.</summary>
    public string? HoldingId { get; internal set; }
    /// <summary>Id of the body holding this fighter.</summary>
    public string? HeldById { get; internal set; }
    /// <summary>The hold was taken from behind (the held body faces away from the holder).</summary>
    public bool RearHold { get; internal set; }
    /// <summary>Seconds into the current clinch (holder side).</summary>
    public float ClinchTime { get; internal set; }
    /// <summary>0..1 struggle progress while held.</summary>
    public float Escape { get; internal set; }
    /// <summary>Held by a remote body whose own pose has not shown it holding anyone for this long (LAN).</summary>
    internal float RemoteHoldLost { get; set; }

    /// <summary>Preferred target id for the current move (AI) and the body the move connected with.</summary>
    internal string? TargetId { get; set; }
    internal bool Connected { get; set; }
    internal float LungeLeft { get; set; }

    public int ComboStep { get; internal set; }
    internal float ComboTimer { get; set; }

    internal MeleeButton Buffered { get; set; }
    internal float BufferTimer { get; set; }
    internal bool GuardWasDown { get; set; }

    /// <summary>Contact freeze; timers pause while it runs.</summary>
    public float HitStop { get; internal set; }
    /// <summary>Seconds left standing back up after a knockdown or knockout.</summary>
    public float GetUpTimer { get; internal set; }
    public bool IsGettingUp => GetUpTimer > 0f;
    internal float Invulnerable { get; set; }
    internal float DodgeCooldown { get; set; }
    internal float KnockVx { get; set; }
    internal float KnockVy { get; set; }

    // airborne (thrown or suplexed)
    internal float AirTime { get; set; }
    internal float AirDuration { get; set; }
    internal float AirFromX { get; set; }
    internal float AirFromY { get; set; }
    internal float AirToX { get; set; }
    internal float AirToY { get; set; }
    internal float AirPeak { get; set; }
    internal float AirSpin { get; set; }
    internal string? ThrownById { get; set; }
    internal MeleeMove ThrownBy { get; set; }
    internal HitOutcome Landing { get; set; }

    /// <summary>Height above the ground while airborne (px).</summary>
    public float Z { get; internal set; }
    /// <summary>Body rotation while airborne or lying (radians, 0 = upright).</summary>
    public float Angle { get; internal set; }
    /// <summary>+1 the body lies with its head east, -1 west.</summary>
    public int LieDir { get; internal set; } = 1;

    /// <summary>Progress 0..1 through the current state.</summary>
    public float Progress => Length <= 0f ? 1f : Math.Clamp(1f - Timer / Length, 0f, 1f);

    public bool OnGround => State is FighterState.Down or FighterState.Unconscious;

    /// <summary>Free to start a new move.</summary>
    internal bool Ready => !IsGettingUp && State is FighterState.Idle or FighterState.Guard or FighterState.Clinch;

    internal void Enter(FighterState state, float seconds)
    {
        State = state;
        Timer = MathF.Max(0f, seconds);
        Length = Timer;
    }

    internal void ClearMove()
    {
        Move = MeleeMove.None;
        TargetId = null;
        Connected = false;
        LungeLeft = 0f;
    }
}
