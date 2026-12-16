namespace OpenSandbox2D.Police;

/// <summary>
/// Host-authoritative wanted state for one player id (solo = 0, LAN = 0..3). Pure C#.
/// </summary>
public sealed class WantedState
{
    public int PlayerId { get; }
    public float Heat { get; set; }
    public int Stars { get; set; }
    public WantedPhase Phase { get; set; } = WantedPhase.Clean;
    public string TitleEn { get; set; } = "";
    /// <summary>True once Star 2+ is reached OR the player resisted/attacked an officer at Star 1.</summary>
    public bool LethalAuthorized { get; set; }

    // Last Known Position shared across the police squad
    public string LastKnownMapId { get; set; } = "";
    public float LastKnownX { get; set; }
    public float LastKnownY { get; set; }
    public float TimeSinceSpotted { get; set; }
    public bool AnyOfficerHasLos { get; set; }

    // Evasion cooldown
    public float EvadeRemaining { get; set; }
    public float EvadeDuration { get; set; }
    public float EvadeProgress01 => EvadeDuration > 0.01f ? Math.Clamp(1f - EvadeRemaining / EvadeDuration, 0f, 1f) : 0f;

    // Non-lethal arrest & surrender
    public float ArrestProgress { get; set; }
    public string? ArrestingOfficerId { get; set; }
    public bool CanSurrender { get; set; }
    public bool ArmedStandoff { get; set; }
    public int CurrentFine { get; set; }

    // Pending civilian witness call-in (before stars jump)
    public int PendingWitnessCount { get; set; }
    public float WitnessProgress01 { get; set; }

    // Dispatch cadence & anti-spam cooldowns
    public float ReinforceTimer { get; set; }
    public float GunshotHeatCooldown { get; set; }
    public float RecentResistanceTimer { get; set; }
    public float StarFlashTimer { get; set; }
    public float SirenTimer { get; set; }
    public float RadioChatterTimer { get; set; }
    public bool DisguiseUsedThisChase { get; set; }

    // Door tracking (allows officers who saw you duck inside to breach after a delay)
    public string LastDoorFromMap { get; set; } = "";
    public string LastDoorToMap { get; set; } = "";
    public int LastDoorEntryTileX { get; set; }
    public int LastDoorEntryTileY { get; set; }
    public int LastDoorExitTileX { get; set; }
    public int LastDoorExitTileY { get; set; }
    public bool DoorEntryWitnessed { get; set; }
    public float DoorEntryAge { get; set; } = 999f;

    // Stats for the current chase
    public int ActiveUnitCount { get; set; }
    public int OfficersDown { get; set; }
    public int CrimesCommitted { get; set; }

    public bool IsWanted => Stars > 0;

    public WantedState(int playerId) => PlayerId = playerId;

    public void Clear()
    {
        Heat = 0f;
        Stars = 0;
        Phase = WantedPhase.Clean;
        TitleEn = "";
        LethalAuthorized = false;
        LastKnownMapId = "";
        TimeSinceSpotted = 0f;
        AnyOfficerHasLos = false;
        EvadeRemaining = 0f;
        EvadeDuration = 0f;
        ArrestProgress = 0f;
        ArrestingOfficerId = null;
        CanSurrender = false;
        ArmedStandoff = false;
        CurrentFine = 0;
        PendingWitnessCount = 0;
        WitnessProgress01 = 0f;
        ReinforceTimer = 0f;
        GunshotHeatCooldown = 0f;
        RecentResistanceTimer = 0f;
        StarFlashTimer = 0f;
        SirenTimer = 0f;
        RadioChatterTimer = 0f;
        DisguiseUsedThisChase = false;
        DoorEntryWitnessed = false;
        DoorEntryAge = 999f;
        ActiveUnitCount = 0;
        OfficersDown = 0;
        CrimesCommitted = 0;
    }
}
