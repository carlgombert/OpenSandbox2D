using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.NpcAi;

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
    Unconscious,
    DialogueLock,
    Flee,
    WitnessFlee,
    Cower,
    Combat,
    PoliceArrest,
    PoliceLeave,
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
    Cower,
    Witness,
    PoliceAlert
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
    public (int X, int Y)? CoverTile { get; set; }
    public (int X, int Y)? PeekTile { get; set; }
    public float SuppressionTimer { get; set; }
    public float CoverHoldTimer { get; set; }
    public float PeekWindowTimer { get; set; }
    public int BurstCountSinceCover { get; set; }
    public PoliceRole SquadRole { get; set; } = PoliceRole.Interceptor;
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
    public bool SearchExtrapolated { get; set; }

    // --- Dialogue, social & POIs ---
    public int? BusyWithPlayerId { get; set; }
    public Facing? DesiredIdleFacing { get; set; }
    public int PatrolIndex { get; set; }
    public float PatrolPauseTimer { get; set; }
    public string? ActivePoiId { get; set; }
    public float PoiTimer { get; set; }
    public float PoiCooldown { get; set; }
    public bool PoiSpokeThisVisit { get; set; }
    public string? SocialPartnerId { get; set; }
    public string? SocialLinkId { get; set; }
    public bool SocialApproaching { get; set; }
    public string? EmergentReplyText { get; set; }
    public int SocialLineIndex { get; set; }
    public float SocialLineTimer { get; set; }
    public float WatchOverrideTimer { get; set; }
    public float IdleGlanceTimer { get; set; }
    public string? AvoidingNpcId { get; set; }
    public float AvoidTimer { get; set; }
    public float GreetingCooldown { get; set; }
    public float DoorYieldCooldown { get; set; }
    public bool ReportedCorpseToPolice { get; set; }
    public const float AmbientBarkGapSeconds = 6.0f;
    public const float ReactiveBarkGapSeconds = 4.0f;
    public const float SocialBarkGapSeconds = 0.35f;

    public float SocialCooldown { get; set; }
    public float BarkCooldown { get; set; }
    public BarkKind LastBarkKind { get; private set; } = BarkKind.Ambient;

    // --- Presentation ---
    public NpcBark? ActiveBark { get; set; }
    public NpcStatusIcon StatusIcon { get; set; } = NpcStatusIcon.None;

    // --- Police & Witness state ---
    public bool IsPoliceOfficer { get; set; }
    public bool PoliceArrestOnly { get; set; }
    public bool PoliceTargetArmed { get; set; }
    public bool PoliceStandingDown { get; set; }
    /// <summary>5-star militia unit fought by the arena neural policy (see <see cref="NeuralMilitiaTactics"/>).</summary>
    public bool NeuralMilitia { get; set; }
    public float WitnessReportTimer { get; set; }
    public int? WitnessedCrimePlayerId { get; set; }
    public CrimeKind WitnessedCrimeKind { get; set; }
    public string WitnessedCrimeMapId { get; set; } = "";
    public float WitnessedCrimeX { get; set; }
    public float WitnessedCrimeY { get; set; }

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
        CoverTile = null;
        PeekTile = null;
        SuppressionTimer = 0f;
        CoverHoldTimer = 0f;
        PeekWindowTimer = 0f;
        BurstCountSinceCover = 0;
        ActiveBark = null;
        BarkCooldown = 0f;
        LastBarkKind = BarkKind.Ambient;
        StatusIcon = NpcStatusIcon.None;
        PoliceArrestOnly = false;
        PoliceTargetArmed = false;
        PoliceStandingDown = false;
        WitnessReportTimer = 0f;
        WitnessedCrimePlayerId = null;
        WitnessedCrimeKind = CrimeKind.None;
        WatchOverrideTimer = 0f;
        AvoidingNpcId = null;
        AvoidTimer = 0f;
        SocialApproaching = false;
        EmergentReplyText = null;
        PoiSpokeThisVisit = false;
    }

    public bool CanSpeak(BarkKind kind, bool force = false)
    {
        if (force)
            return true;

        // Allow a sudden urgent threat to interrupt calm Ambient/Social chatter once,
        // but never overwrite an active reactive bark or speak again before BarkCooldown expires.
        var calmToUrgent = LastBarkKind is BarkKind.Ambient or BarkKind.Social &&
                           kind is BarkKind.Alert or BarkKind.Panic or BarkKind.Combat;

        if (ActiveBark is not null && !calmToUrgent)
            return false;

        if (BarkCooldown > 0f && !calmToUrgent)
            return false;

        return true;
    }

    public bool SetBark(string textEn, BarkKind kind, float duration = 2.6f, bool force = false)
    {
        if (string.IsNullOrWhiteSpace(textEn) || !CanSpeak(kind, force))
            return false;

        ActiveBark = new NpcBark(textEn, kind, duration);
        LastBarkKind = kind;
        var gap = kind switch
        {
            BarkKind.Ambient => AmbientBarkGapSeconds,
            BarkKind.Social => SocialBarkGapSeconds,
            _ => ReactiveBarkGapSeconds
        };
        BarkCooldown = duration + gap;
        return true;
    }
}
