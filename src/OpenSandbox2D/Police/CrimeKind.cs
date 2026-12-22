namespace OpenSandbox2D.Police;

/// <summary>Crimes that generate wanted heat when witnessed or detected by law enforcement.</summary>
public enum CrimeKind
{
    None = 0,
    PublicGunshot = 1,
    Brandishing = 2,
    AssaultCivilian = 3,
    MurderCivilian = 4,
    AssaultOfficer = 5,
    MurderOfficer = 6,
    ResistingArrest = 7,
    /// <summary>Unarmed fist fight / melee assault on a civilian (non-lethal response).</summary>
    Brawl = 8,
    /// <summary>Unarmed melee assault on a militia officer (subdue non-lethally while suspect is unarmed).</summary>
    BrawlOfficer = 9
}

/// <summary>Current pursuit state for one player.</summary>
public enum WantedPhase
{
    /// <summary>No active warrant.</summary>
    Clean = 0,
    /// <summary>Wanted and actively spotted by at least one officer (cooldown paused).</summary>
    Active = 1,
    /// <summary>Wanted, but no officer currently has line of sight (evasion countdown ticking).</summary>
    Evading = 2
}

/// <summary>Tactical role assigned to a dispatched militia officer.</summary>
public enum PoliceRole
{
    Interceptor,
    Flanker,
    Sweeper
}

/// <summary>Presentation/host events emitted by <see cref="PoliceSystem"/> each tick.</summary>
public enum PoliceEventKind
{
    WitnessStarted,
    CrimeReported,
    StarRaised,
    StarDropped,
    EvadeStarted,
    SpottedAgain,
    Escaped,
    OfficerDispatched,
    OfficerBreached,
    ArrestWarning,
    Arrested,
    Surrendered,
    DisguiseHelped
}

public readonly record struct PoliceEvent(
    PoliceEventKind Kind,
    int PlayerId,
    int Stars = 0,
    string MapId = "",
    float X = 0f,
    float Y = 0f,
    int Fine = 0,
    string? NpcId = null,
    string? TextEn = null);
