using OpenSandbox2D.Arena;

namespace OpenSandbox2D.Police;

/// <summary>
/// What one neural militia unit remembers between ticks: the policy's recurrent state (kept for the unit's whole
/// life, like a layout-2 arena bot within a match), its enemy tracker, the action being held between decisions,
/// and its own weapon and movement timers. Pure C#.
/// </summary>
public sealed class MilitiaNeuralMemory
{
    public float[] Hidden { get; } = new float[ArenaNeuralPolicy.HiddenDim];
    public ArenaEnemyTracker Tracker { get; } = new();

    public ArenaNeuralAction LastAction { get; set; } =
        new(ArenaNeuralPolicy.MoveNavPursuit, ArenaNeuralPolicy.AimLookLkpOrMove, ArenaNeuralPolicy.CombatHoldFire);

    public float DecisionTimer { get; set; }
    public int Decisions { get; set; }

    public bool Initialized { get; set; }
    public string MapId { get; set; } = "";
    public float AimAngle { get; set; }
    public float LastSeenX { get; set; }
    public float LastSeenY { get; set; }
    public float LastSeenTimer { get; set; }
    public int LastHealth { get; set; }
    public float TookDamageRecent { get; set; }
    public float SinceSpawn { get; set; }

    public int MagShotsLeft { get; set; }
    public float FireCooldown { get; set; }
    public float ReloadTimer { get; set; }
    /// <summary>Seconds the current target has been in sight; the first shot waits for the unit's telegraph time.</summary>
    public float SightContact { get; set; }

    /// <summary>Navigation move being followed (arena move index), -1 for none; a new plan drops the old route.</summary>
    public int NavKind { get; set; } = -1;
    public float RepathTimer { get; set; }
    public float CoverRepathCooldown { get; set; }

    /// <summary>Forgets where things were (new map): keeps the recurrent state and what it learned about enemies.</summary>
    public void ForgetPositions()
    {
        LastSeenTimer = 0f;
        NavKind = -1;
        RepathTimer = 0f;
        CoverRepathCooldown = 0f;
        SightContact = 0f;
        Tracker.ForgetPositions();
    }
}
