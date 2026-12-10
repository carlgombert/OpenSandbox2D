using FreeTown.Rendering;

namespace FreeTown.NpcAi;

public enum AlertState
{
    Unaware,
    Suspicious,
    Alerted,
    Searching,
    Cautious
}

public enum ThreatReason
{
    None = 0,
    AimedAt = 1,
    HeardShot = 2,
    SawCorpse = 3,
    PanicContagion = 4,
    WitnessedViolence = 5,
    ShotAtMe = 6,
    HitMe = 7
}

public enum NpcGoalKind
{
    Dead,
    DialogueLock,
    Flee,
    Cower,
    Combat,
    SearchLkp,
    StoicReact,
    Investigate,
    ReactToCorpse,
    WarnAim,
    Commute,
    Work,
    Sleep,
    Patrol,
    Observe,
    SocialChat,
    UsePoi,
    Wander,
    Idle
}

public enum CombatTacticPhase
{
    None,
    MovingToCover,
    InCover,
    Peeking,
    Flanking,
    AdvancingLkp,
    Retreating,
    Cowering
}

public enum NpcStatusIcon
{
    None,
    Question,
    Exclaim,
    Sleep,
    Chat,
    Cower
}

public enum BarkKind
{
    Ambient,
    Suspicious,
    Alert,
    Panic,
    Combat,
    Social
}

/// <summary>Short English overhead line emitted by an NPC.</summary>
public sealed class NpcBark
{
    public string TextEn { get; }
    public BarkKind Kind { get; }
    public float Remaining { get; set; }
    public float Duration { get; }

    public NpcBark(string textEn, BarkKind kind, float duration = 2.6f)
    {
        TextEn = textEn;
        Kind = kind;
        Duration = duration;
        Remaining = duration;
    }
}

/// <summary>Short-term memory of one player threat. Decays quickly so sandbox play stays lively and forgiving.</summary>
public sealed class ThreatRecord
{
    public int PlayerId { get; }
    public string LastSeenMapId { get; set; } = "";
    public float LastSeenX { get; set; }
    public float LastSeenY { get; set; }
    public float LastSeenVelX { get; set; }
    public float LastSeenVelY { get; set; }
    public float TimeSinceSeen { get; set; }
    public bool HasDirectLos { get; set; }
    public float ThreatScore { get; set; }
    public ThreatReason HighestReason { get; set; }

    public ThreatRecord(int playerId) => PlayerId = playerId;
}

public enum TravelLegKind
{
    Door,
    Train
}

public readonly record struct TravelLeg(
    TravelLegKind Kind,
    string FromMap,
    int ExitX,
    int ExitY,
    string ToMap,
    int ArriveX,
    int ArriveY,
    float EstimatedSeconds = 0.25f);

/// <summary>Host-owned mutable brain state for one NPC (separated from entity rendering transform).</summary>
public sealed class NpcBlackboard
{
    // --- Alertness & short-term memory ---
    public AlertState Alert { get; set; } = AlertState.Unaware;
    public float AlertTimer { get; set; }
    public float SuspiciousTimer { get; set; }
    public float SearchTimer { get; set; }
    public float CautiousTimer { get; set; }
    public float AimExposureSeconds { get; set; }
    public int? PrimaryThreatPlayerId { get; set; }
    public Dictionary<int, ThreatRecord> Threats { get; } = new();
    public HashSet<string> SeenCorpseIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    // --- Investigate / stimulus target ---
    public bool HasInvestigateTarget { get; set; }
    public string InvestigateMapId { get; set; } = "";
    public float InvestigateX { get; set; }
    public float InvestigateY { get; set; }
    public float InvestigateTimer { get; set; }
    public string? ReactingCorpseId { get; set; }

    // --- Goal arbitration ---
    public NpcGoalKind ActiveGoal { get; set; } = NpcGoalKind.Idle;
    public float ActiveGoalScore { get; set; }
    public float GoalAge { get; set; }
    public string DebugReason { get; set; } = "";

    // --- Cross-map commuting ---
    public List<TravelLeg> Route { get; } = new();
    public int RouteIndex { get; set; }
    public string? ManualWalkPlaceId { get; set; }
    public string? CommuteTargetPlaceId { get; set; }
    public string? CommuteTargetMapId { get; set; }
    public int CommuteTargetX { get; set; }
    public int CommuteTargetY { get; set; }
    public float DoorPauseTimer { get; set; }
    public float OffMapTravelTimer { get; set; }
    public float OffMapTravelTotal { get; set; }
    public float OffMapStartX { get; set; }
    public float OffMapStartY { get; set; }
    public bool HasOffMapStart { get; set; }

    // --- Tactical combat & panic ---
    public CombatTacticPhase CombatPhase { get; set; } = CombatTacticPhase.None;
    public float TelegraphTimer { get; set; }
    public float PhaseTimer { get; set; }
    public int MagShotsLeft { get; set; } = 6;
    public float ReloadTimer { get; set; }
    public float TacticalRepathCooldown { get; set; }
    public float PanicShoutCooldown { get; set; }
    public (int X, int Y)? ClaimedTile { get; set; }
    public (int X, int Y)? PenalizedTile { get; set; }
    public float PenaltyTimer { get; set; }
    public string? FleeDoorTargetMap { get; set; }
    public int FleeDoorX { get; set; }
    public int FleeDoorY { get; set; }
    public int FleeDoorSpawnX { get; set; }
    public int FleeDoorSpawnY { get; set; }
    public bool FleeingToDoor { get; set; }
    public bool EscapedIndoors { get; set; }
    public float IndoorsHideTimer { get; set; }
    public float StoicFlinchTimer { get; set; }

    // --- Dialogue, social & POIs ---
    public int? BusyWithPlayerId { get; set; }
    public Facing? DesiredIdleFacing { get; set; }
    public int PatrolIndex { get; set; }
    public float PatrolPauseTimer { get; set; }
    public string? ActivePoiId { get; set; }
    public float PoiTimer { get; set; }
    public float PoiCooldown { get; set; }
    public string? SocialPartnerId { get; set; }
    public string? SocialLinkId { get; set; }
    public int SocialLineIndex { get; set; }
    public float SocialLineTimer { get; set; }
    public float SocialCooldown { get; set; }
    public float BarkCooldown { get; set; }

    // --- Presentation ---
    public NpcBark? ActiveBark { get; set; }
    public NpcStatusIcon StatusIcon { get; set; } = NpcStatusIcon.None;

    // --- LOD & Diagnostics ---
    public float LodAccumDt { get; set; }
    public bool LastLosClear { get; set; }
    public float LastThreatDist { get; set; } = -1f;

    public ThreatRecord GetOrCreateThreat(int playerId)
    {
        if (!Threats.TryGetValue(playerId, out var rec))
        {
            rec = new ThreatRecord(playerId);
            Threats[playerId] = rec;
        }

        return rec;
    }

    public ThreatRecord? PrimaryThreat =>
        PrimaryThreatPlayerId is { } pid && Threats.TryGetValue(pid, out var rec) ? rec : null;

    public void ClearRoute()
    {
        Route.Clear();
        RouteIndex = 0;
        DoorPauseTimer = 0f;
        OffMapTravelTimer = 0f;
        OffMapTravelTotal = 0f;
        HasOffMapStart = false;
    }

    public void ResetTransientMemory()
    {
        Alert = AlertState.Unaware;
        AlertTimer = 0f;
        SuspiciousTimer = 0f;
        SearchTimer = 0f;
        CautiousTimer = 0f;
        AimExposureSeconds = 0f;
        PrimaryThreatPlayerId = null;
        Threats.Clear();
        HasInvestigateTarget = false;
        InvestigateTimer = 0f;
        ReactingCorpseId = null;
        CombatPhase = CombatTacticPhase.None;
        TelegraphTimer = 0f;
        FleeingToDoor = false;
        EscapedIndoors = false;
        IndoorsHideTimer = 0f;
        StoicFlinchTimer = 0f;
        ClaimedTile = null;
        ActiveBark = null;
        StatusIcon = NpcStatusIcon.None;
    }

    public void SetBark(string textEn, BarkKind kind, float duration = 2.6f, bool force = false)
    {
        if (string.IsNullOrWhiteSpace(textEn))
            return;
        if (!force && BarkCooldown > 0f && kind == BarkKind.Ambient)
            return;
        if (!force && ActiveBark is not null && ActiveBark.Kind > kind)
            return;
        ActiveBark = new NpcBark(textEn, kind, duration);
        BarkCooldown = kind == BarkKind.Ambient ? 8f : 2.5f;
    }
}
