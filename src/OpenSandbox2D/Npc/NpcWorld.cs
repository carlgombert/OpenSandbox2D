using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Travel;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Host-authoritative NPC simulation. Owns <see cref="NpcAgent"/> blackboards, cached <see cref="NavGrid"/>s,
/// cross-map <see cref="WorldNavGraph"/>, tactical cover/flank reservations, POI reservations, and social links.
/// Pure C# (no MonoGame types); keyed by <c>PlayerId</c> so solo and LAN share one simulation path.
/// </summary>
public sealed class NpcWorld
{
    private const float OffMapLodStep = 0.25f;

    /// <summary>Default respawn delay (seconds) for killed cast characters in Free Play.</summary>
    public const float DefaultCastRespawnSeconds = 10f;

    private readonly List<Entities.Npc> _npcs;
    private readonly List<NpcAgent> _agents;
    private readonly Dictionary<string, NpcAgent> _agentsById;
    private readonly List<ShotRequest> _pendingShots = new();
    private readonly List<NpcDoorEvent> _doorEvents = new();
    private readonly List<WorldStimulus> _queuedStimuli = new();
    private readonly List<WorldStimulus> _frameStimuli = new();
    private readonly List<WorldStimulus> _contagionNext = new();
    private readonly Random _rng = new(7);
    private readonly Func<string, TileMap?> _mapLookup;
    private readonly NavGridCache _navCache = new();
    private readonly NavScratch _cutsceneScratch = new();
    private readonly WorldNavGraph _worldGraph;
    private readonly TacticalReservations _reservations = new();
    private readonly PoiRegistry _pois = new();
    private readonly SocialCatalog _social;
    private readonly SocialDirector _socialDirector = new();
    private readonly BarkPacer _barkPacer = new();
    private readonly Dictionary<string, List<Entities.Npc>> _livingByMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<Entities.Npc>> _allByMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _activePlayerMaps = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _castRespawnTimers = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Entities.Npc> All => _npcs;
    public IReadOnlyList<NpcAgent> Agents => _agents;
    public NavGridCache NavCache => _navCache;
    public WorldNavGraph WorldGraph => _worldGraph;
    public PoiRegistry Pois => _pois;
    public SocialCatalog Social => _social;

    /// <summary>
    /// Arena neural policy for 5-star militia (<see cref="NpcBlackboard.NeuralMilitia"/>). Null (no policy file) or
    /// disabled: those units fight with the scripted <see cref="CombatTactics"/>.
    /// </summary>
    public Police.MilitiaNeuralController? NeuralMilitia { get; set; }

    /// <summary>
    /// When &gt; 0 (Free Play), killed cast characters respawn after this many seconds.
    /// Zero (Story mode) disables cast respawning.
    /// </summary>
    public float CastRespawnSeconds { get; set; }

    /// <summary>
    /// The story keeps this person dead for now (content/story/deaths.json): no free-play respawn timer, and a
    /// schedule snap does not wake them. Null: nobody is held.
    /// </summary>
    public Func<string, bool>? KeepDead { get; set; }

    /// <summary>Remaining respawn seconds for a dead cast character, or null if not awaiting respawn.</summary>
    public float? GetRespawnRemaining(string npcId) =>
        _castRespawnTimers.TryGetValue(npcId, out var remaining) ? remaining : null;

    public NpcWorld(
        IEnumerable<Entities.Npc> npcs,
        Func<string, TileMap?> mapLookup,
        StationCatalog? stations = null,
        SocialCatalog? social = null)
    {
        _npcs = npcs.ToList();
        _mapLookup = mapLookup;
        _worldGraph = new WorldNavGraph(stations);
        _social = social ?? SocialCatalog.Empty;
        _agents = new List<NpcAgent>(_npcs.Count);
        _agentsById = new Dictionary<string, NpcAgent>(_npcs.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var npc in _npcs)
        {
            var agent = new NpcAgent(npc, npc.PerceptionConfig, npc.CombatConfig);
            _agents.Add(agent);
            _agentsById[npc.Id] = agent;
        }
    }

    public NpcAgent? GetAgent(string npcId) =>
        _agentsById.TryGetValue(npcId, out var agent) ? agent : null;

    public IEnumerable<Entities.Npc> OnMap(string mapId) =>
        _npcs.Where(n => string.Equals(n.MapId, mapId, StringComparison.OrdinalIgnoreCase));

    public Entities.Npc? Find(string id) =>
        _agentsById.TryGetValue(id, out var agent) ? agent.Entity : null;

    /// <summary>Adds a dynamically spawned NPC (e.g. dispatched militia officer) into host simulation.</summary>
    public NpcAgent AddDynamicNpc(Entities.Npc npc)
    {
        if (_agentsById.TryGetValue(npc.Id, out var existing))
            return existing;

        var agent = new NpcAgent(npc, npc.PerceptionConfig, npc.CombatConfig);
        _npcs.Add(npc);
        _agents.Add(agent);
        _agentsById[npc.Id] = agent;
        return agent;
    }

    /// <summary>Removes a dynamically spawned NPC cleanly, releasing all reservations and POIs.</summary>
    public bool RemoveDynamicNpc(string npcId)
    {
        if (!_agentsById.TryGetValue(npcId, out var agent))
            return false;

        _reservations.ReleaseAllFor(npcId);
        _pois.ReleaseAllFor(npcId);
        _agentsById.Remove(npcId);
        _agents.Remove(agent);
        _npcs.Remove(agent.Entity);
        return true;
    }

    public bool IsBusyWithOtherPlayer(string npcId, int playerId) =>
        _agentsById.TryGetValue(npcId, out var a) &&
        a.Brain.BusyWithPlayerId is { } holder &&
        holder != playerId;

    /// <summary>Invalidates cached navigation grid and POIs for <paramref name="mapId"/> (e.g. after decor edits).</summary>
    public void InvalidateMapNav(string mapId)
    {
        _navCache.Invalidate(mapId);
        _pois.Invalidate(mapId);
        foreach (var npc in _npcs)
        {
            if (string.Equals(npc.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                npc.NeedsRepath = true;
        }
    }

    /// <summary>
    /// Computes an obstacle-avoiding A* + smoothed tile path on <paramref name="mapId"/> for cutscene walkers,
    /// using the exact same cached <see cref="NavGrid"/> as live NPCs.
    /// </summary>
    public IReadOnlyList<(float X, float Y)>? FindCutscenePath(
        string mapId,
        float fromTileX,
        float fromTileY,
        float toTileX,
        float toTileY,
        bool allowBlockedGoal = false)
    {
        if (string.IsNullOrWhiteSpace(mapId))
            return null;
        var map = _mapLookup(mapId);
        if (map is null)
            return null;
        var nav = _navCache.GetOrBuild(map);
        return CutsceneNavigator.FindPath(nav, _cutsceneScratch, fromTileX, fromTileY, toTileX, toTileY, allowBlockedGoal);
    }

    /// <summary>Queues a sensory event (gunshot, near miss, witness, door) to be processed on the next tick.</summary>
    public void PushStimulus(in WorldStimulus stimulus) => _queuedStimuli.Add(stimulus);

    /// <summary>Directly alerts the hit NPC and logs a witness stimulus on that map.</summary>
    public void NotifyDirectHit(string npcId, int attackerPlayerId, float threatX, float threatY, string mapId)
    {
        if (_agentsById.TryGetValue(npcId, out var agent))
            PerceptionSystem.NotifyDirectHit(agent, attackerPlayerId, threatX, threatY, mapId, _social, _rng, _barkPacer);
    }

    /// <summary>
    /// Unarmed melee hit: alerts the victim to fight back unarmed (or flee if coward), keeping weapons
    /// holstered so conflicts stay non-lethal until someone pulls a gun. Bar brawls can also draw nearby
    /// fighting patrons into the scuffle unarmed.
    /// </summary>
    public void NotifyMeleeHit(string npcId, int attackerPlayerId, float threatX, float threatY, string mapId, bool attackerArmed)
    {
        if (!_agentsById.TryGetValue(npcId, out var agent))
            return;
        var npc = agent.Entity;
        if (npc.IsDead)
            return;

        if (!attackerArmed && (npc.Panic == PanicKind.Fight || npc.IsSparring ||
                               string.Equals(mapId, "interior_bar", StringComparison.OrdinalIgnoreCase)))
        {
            npc.FightingUnarmed = true;
            npc.WeaponHolstered = true;
            if (!npc.IsPolice && !npc.IsSparring)
                npc.MeleeRole = OpenSandbox2D.Combat.Melee.MeleeAiRole.Brawler;
        }
        else if (attackerArmed)
        {
            npc.FightingUnarmed = false;
        }

        PerceptionSystem.NotifyDirectHit(agent, attackerPlayerId, threatX, threatY, mapId, _social, _rng, _barkPacer);

        // Bar brawl: nearby fighting patrons inside the bar jump in unarmed instead of shooting.
        if (!attackerArmed && string.Equals(mapId, "interior_bar", StringComparison.OrdinalIgnoreCase))
        {
            for (var i = 0; i < _agents.Count; i++)
            {
                var other = _agents[i];
                var on = other.Entity;
                if (ReferenceEquals(other, agent) || on.IsDead || on.IsUnconscious || on.Panic != PanicKind.Fight)
                    continue;
                if (!string.Equals(on.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var dx = (on.X + Entities.Npc.BodyWidth * 0.5f) - threatX;
                var dy = (on.Y + Entities.Npc.BodyHeight * 0.5f) - threatY;
                if (dx * dx + dy * dy > 110f * 110f)
                    continue;
                on.FightingUnarmed = true;
                on.WeaponHolstered = true;
                on.MeleeRole = OpenSandbox2D.Combat.Melee.MeleeAiRole.Brawler;
                PerceptionSystem.NotifyDirectHit(other, attackerPlayerId, threatX, threatY, mapId, _social, _rng, _barkPacer);
            }
        }
    }

    /// <summary>Legacy single-player overload kept for compatibility with existing callers and tests.</summary>
    public void TickAll(
        float hour,
        float dt,
        float? threatX,
        float? threatY,
        string? threatMapId)
    {
        PlayerObservation[] players;
        if (threatMapId is not null && threatX is not null && threatY is not null)
        {
            players =
            [
                new PlayerObservation(
                    PlayerId: 0,
                    MapId: threatMapId,
                    X: threatX.Value - Player.BodyWidth * 0.5f,
                    Y: threatY.Value - Player.BodyHeight * 0.5f)
            ];
        }
        else
        {
            players = Array.Empty<PlayerObservation>();
        }

        var frame = WorldPerceptionFrame.Create(hour, players);
        TickAll(in frame, dt);
    }

    /// <summary>Full multi-player, sensory, tactical, commuting, POI, and social host simulation step.</summary>
    public void TickAll(in WorldPerceptionFrame frame, float dt)
    {
        _pendingShots.Clear();
        _doorEvents.Clear();

        // Combine caller-supplied frame stimuli, queued scene stimuli, and previous-frame contagion shouts.
        _frameStimuli.Clear();
        if (frame.Stimuli is not null)
            _frameStimuli.AddRange(frame.Stimuli);
        if (_queuedStimuli.Count > 0)
        {
            _frameStimuli.AddRange(_queuedStimuli);
            _queuedStimuli.Clear();
        }
        if (_contagionNext.Count > 0)
        {
            _frameStimuli.AddRange(_contagionNext);
            _contagionNext.Clear();
        }

        var combinedFrame = new WorldPerceptionFrame
        {
            Hour = frame.Hour,
            Day = frame.Day,
            Daylight = frame.Daylight,
            TrainsRunning = frame.TrainsRunning,
            Players = frame.Players ?? Array.Empty<PlayerObservation>(),
            Stimuli = _frameStimuli,
            Story = frame.Story
        };

        RebuildBuckets(combinedFrame.Players);

        // Social exchanges run on active player maps before goal selection
        if (dt > 0f)
        {
            _barkPacer.Update(dt);
            _socialDirector.Update(_agents, _social, combinedFrame.Story, dt, _activePlayerMaps,
                combinedFrame.Players, _barkPacer, _rng);
        }

        NeuralMilitia?.BeginFrame();
        for (var i = 0; i < _agents.Count; i++)
        {
            TickAgent(_agents[i], in combinedFrame, dt);
        }
        NeuralMilitia?.EndFrame(_agentsById.ContainsKey);
    }

    private void TickAgent(NpcAgent agent, in WorldPerceptionFrame frame, float dt)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;

        if (npc.IsDead)
        {
            if (npc.Mode != NpcMode.Dead)
            {
                npc.Mode = NpcMode.Dead;
                npc.Alerted = false;
                npc.InBed = false;
                npc.IsMoving = false;
                npc.ResetVelocity();
                NpcMover.ClearPath(npc);
                _reservations.ReleaseAllFor(npc.Id);
                _pois.ReleaseAllFor(npc.Id);
                brain.ResetTransientMemory();
                brain.ActiveGoal = NpcGoalKind.Dead;
                brain.DebugReason = "dead";
                if (CastRespawnSeconds > 0f && npc.IsCastCharacter)
                    _castRespawnTimers[npc.Id] = CastRespawnSeconds;
            }

            if (KeepDead?.Invoke(npc.Id) == true)
            {
                _castRespawnTimers.Remove(npc.Id);
                return;
            }

            if (CastRespawnSeconds > 0f && npc.IsCastCharacter)
            {
                if (!_castRespawnTimers.TryGetValue(npc.Id, out var remaining))
                    remaining = CastRespawnSeconds;
                if (dt > 0f)
                    remaining -= dt;
                if (remaining <= 0f)
                    RespawnCastNpc(agent, frame.Hour, frame.Story);
                else
                    _castRespawnTimers[npc.Id] = remaining;
            }

            return;
        }

        _castRespawnTimers.Remove(npc.Id);

        // Someone is standing in for them (an encounter friend): they wait, calm, until the stand-in hands back.
        if (npc.OffStage)
        {
            npc.IsMoving = false;
            npc.ResetVelocity();
            npc.Alerted = false;
            return;
        }

        // Carried, knocked flat, or unconscious: pause AI until set down and recovered.
        if (npc.BeingCarried || npc.IsUnconscious || npc.KnockdownTimer > 0f)
        {
            npc.IsMoving = false;
            npc.ResetVelocity();
            NpcMover.ClearPath(npc);
            npc.AimTargetX = null;
            npc.AimTargetY = null;
            if (npc.IsUnconscious)
            {
                brain.ActiveGoal = NpcGoalKind.Unconscious;
                brain.DebugReason = "unconscious";
                brain.StatusIcon = NpcStatusIcon.None;
            }

            if (!npc.BeingCarried && !npc.IsUnconscious && npc.KnockdownTimer > 0f && dt > 0f)
            {
                npc.KnockdownTimer = MathF.Max(0f, npc.KnockdownTimer - dt);
                if (npc.KnockdownTimer <= 0f)
                    npc.Anim.GetUp();
            }

            if (agent.Brain.ActiveBark is { } downedBark && (downedBark.Remaining -= dt) <= 0f)
                agent.Brain.ActiveBark = null;
            return;
        }

        if (npc.MeleeMovementLocked || npc.Anim.IsGettingUp)
        {
            npc.IsMoving = false;
            npc.ResetVelocity();
            NpcMover.ClearPath(npc);
            npc.AimTargetX = null;
            npc.AimTargetY = null;
            return;
        }

        // Dedicated mission encounters (e.g. #PROTECTPETER) drive their own combatants and VIP allies.
        if (npc.IsMissionEnemy || npc.IsMissionAlly)
        {
            // ...but what they say still runs out (perception, which times barks, is theirs to skip)
            if (agent.Brain.ActiveBark is { } said && (said.Remaining -= dt) <= 0f)
                agent.Brain.ActiveBark = null;
            return;
        }

        // Sync dialogue lock from any player currently talking to this NPC
        int? talkingPlayer = null;
        PlayerObservation? speakerObs = null;
        for (var i = 0; i < frame.Players.Count; i++)
        {
            var p = frame.Players[i];
            if (string.Equals(p.TalkingToNpcId, npc.Id, StringComparison.OrdinalIgnoreCase))
            {
                talkingPlayer = p.PlayerId;
                speakerObs = p;
                break;
            }
        }
        brain.BusyWithPlayerId = talkingPlayer;

        var onActiveMap = _activePlayerMaps.Contains(npc.MapId);
        // Off-map Abstract LOD: accumulate small dt ticks into 4Hz coarse steps (except on dt == 0 snap-syncs)
        var stepDt = dt;
        if (!onActiveMap && dt > 0f && brain.Alert == AlertState.Unaware)
        {
            brain.LodAccumDt += dt;
            if (brain.LodAccumDt < OffMapLodStep)
                return;
            stepDt = brain.LodAccumDt;
            brain.LodAccumDt = 0f;
        }
        else
        {
            brain.LodAccumDt = 0f;
        }

        var map = _mapLookup(npc.MapId);
        var nav = map is not null ? _navCache.GetOrBuild(map) : null;
        _livingByMap.TryGetValue(npc.MapId, out var livingPeers);
        _allByMap.TryGetValue(npc.MapId, out var allPeers);

        // 1. Perception & fast-decay memory update
        if (stepDt > 0f || npc.Alerted)
        {
            PerceptionSystem.Update(agent, in frame, stepDt, nav, livingPeers, allPeers, _contagionNext, _social, _rng, _barkPacer);
        }

        // 2. Resolve schedule block (supports StoryCondition, with optional console `npc walk` override)
        var manualWalk = !string.IsNullOrWhiteSpace(brain.ManualWalkPlaceId) &&
                         npc.Places.TryGetValue(brain.ManualWalkPlaceId, out _);
        ScheduleBlock block = null!;
        NpcPlace scheduledPlace = default;
        var hasSchedule = false;
        if (manualWalk)
        {
            scheduledPlace = npc.Places[brain.ManualWalkPlaceId!];
            block = new ScheduleBlock(0, 24, brain.ManualWalkPlaceId!, NpcActivity.Idle, facing: scheduledPlace.Facing);
            hasSchedule = true;
        }
        else if (ScheduleResolver.TryResolve(npc.Schedule, frame.Hour, out block, frame.Story) &&
                 npc.Places.TryGetValue(block.PlaceId, out scheduledPlace))
        {
            hasSchedule = true;
        }

        var atScheduledPlace = false;
        if (hasSchedule)
        {
            var placeOrActChanged =
                !string.Equals(npc.SchedulePlaceId, block.PlaceId, StringComparison.OrdinalIgnoreCase) ||
                npc.Activity != block.Activity;
            npc.SchedulePlaceId = block.PlaceId;
            npc.Activity = block.Activity;
            brain.DesiredIdleFacing = block.Facing ?? scheduledPlace.Facing;

            if (placeOrActChanged)
            {
                ReleasePoi(agent);
                npc.NeedsRepath = true;
            }

            if (string.Equals(npc.MapId, scheduledPlace.MapId, StringComparison.OrdinalIgnoreCase) && map is not null && nav is not null)
            {
                var (gx, gy) = nav.ResolveWalkable(scheduledPlace.X, scheduledPlace.Y);
                var ts = map.TileSize;
                var distTiles = Math.Abs(npc.RestTileX(ts) - gx) + Math.Abs(npc.RestTileY(ts) - gy);
                if (!manualWalk && block.Activity == NpcActivity.Patrol && block.PatrolPlaces.Count >= 2)
                {
                    // Multi-stop patrols can span an entire city (e.g. Moscow avenues/plazas)
                    atScheduledPlace = true;
                }
                else
                {
                    atScheduledPlace = !manualWalk &&
                        (block.Activity is NpcActivity.Wander or NpcActivity.Socialize or NpcActivity.Patrol
                            ? distTiles <= NpcBrain.WanderRadius + 2
                            : (distTiles == 0 || (brain.ActivePoiId is not null && distTiles <= 12)));
                }
                if (manualWalk && atScheduledPlace)
                    brain.ManualWalkPlaceId = null;
            }
            else if (!manualWalk && block.Activity == NpcActivity.Patrol && block.PatrolPlaces.Count >= 2)
            {
                // Keep patrol active when crossing doors between patrol stops on different maps
                foreach (var pk in block.PatrolPlaces)
                {
                    if (npc.Places.TryGetValue(pk, out var pp) &&
                        string.Equals(pp.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
                    {
                        atScheduledPlace = true;
                        break;
                    }
                }
            }
        }

        // 3. Goal Arbitration
        var decision = GoalSelector.Select(agent, hasSchedule, atScheduledPlace,
            hasSchedule ? block.Activity : NpcActivity.Idle);

        if (decision.Goal != brain.ActiveGoal)
        {
            OnGoalExit(agent, brain.ActiveGoal, decision.Goal);
            brain.ActiveGoal = decision.Goal;
            brain.GoalAge = 0f;
        }
        else
        {
            brain.GoalAge += stepDt;
        }

        brain.ActiveGoalScore = decision.Score;
        brain.DebugReason = decision.Reason;

        // Mirror high-level NpcMode for HUD / ShopHours / VendorPurchase / existing tests
        npc.Mode = decision.Goal switch
        {
            NpcGoalKind.Dead => NpcMode.Dead,
            NpcGoalKind.Flee or NpcGoalKind.WitnessFlee or NpcGoalKind.Cower or NpcGoalKind.Combat or NpcGoalKind.PoliceArrest => NpcMode.Panic,
            _ => NpcMode.Schedule
        };

        if (brain.IsPoliceOfficer)
            npc.WeaponHolstered = decision.Goal == NpcGoalKind.PoliceLeave ||
                                  ((decision.Goal == NpcGoalKind.PoliceArrest || brain.PoliceArrestOnly) && !brain.PoliceTargetArmed);
        else if (npc.FightingUnarmed)
        {
            // If the threat draws a firearm, armed fighters escalate back to their weapon
            var targetArmed = false;
            if (brain.PrimaryThreatPlayerId is { } tid)
            {
                for (var pi = 0; pi < frame.Players.Count; pi++)
                {
                    if (frame.Players[pi].PlayerId == tid && (frame.Players[pi].GunDrawn || frame.Players[pi].WeaponEquipped))
                    {
                        targetArmed = true;
                        break;
                    }
                }
            }

            if (targetArmed && !npc.IsSparring)
            {
                npc.FightingUnarmed = false;
                npc.WeaponHolstered = false;
            }
            else
            {
                npc.WeaponHolstered = true;
            }
        }

        // Nearest player or socially avoided NPC on same map for polite/nervous steering during calm movement
        var avoidPoint = FindAvoidPoint(agent, frame.Players);

        // 4. Execute chosen goal
        npc.SteppedThisTick = false;
        switch (decision.Goal)
        {
            case NpcGoalKind.DialogueLock:
                NpcMover.ClearPath(npc);
                brain.StatusIcon = NpcStatusIcon.None;
                if (speakerObs is { } sp)
                    NpcPanic.FaceToward(npc, sp.X + Player.BodyWidth * 0.5f, sp.Y + Player.BodyHeight * 0.5f);
                NpcLocomotion.StepAnim(npc, false, stepDt);
                break;

            case NpcGoalKind.Flee:
            case NpcGoalKind.WitnessFlee:
            case NpcGoalKind.Cower:
                if (map is not null && nav is not null)
                {
                    var threat = brain.PrimaryThreat;
                    var tx = decision.Goal == NpcGoalKind.WitnessFlee && brain.WitnessReportTimer > 0f
                        ? brain.WitnessedCrimeX
                        : (threat?.LastSeenX ?? (npc.X + 32f));
                    var ty = decision.Goal == NpcGoalKind.WitnessFlee && brain.WitnessReportTimer > 0f
                        ? brain.WitnessedCrimeY
                        : (threat?.LastSeenY ?? npc.Y);
                    FleeTactics.TickFlee(agent, map, nav, _navCache.Scratch, _worldGraph, tx, ty, stepDt,
                        livingPeers, _mapLookup, _navCache, _doorEvents, _social, _rng, _barkPacer, frame.Players);
                }
                break;

            case NpcGoalKind.Combat:
                if (map is not null && nav is not null && brain.PrimaryThreat is not null &&
                    NeuralMilitiaTactics.CanDrive(agent, NeuralMilitia))
                {
                    NeuralMilitiaTactics.Tick(agent, NeuralMilitia!, in frame, map, nav, _navCache.Scratch, _reservations,
                        stepDt, livingPeers, _pendingShots);
                }
                else if (map is not null && nav is not null && brain.PrimaryThreat is { } ct)
                {
                    if (npc.FightingUnarmed)
                    {
                        TickMeleeCloseIn(agent, ct, map, nav, stepDt, livingPeers);
                    }
                    else
                    {
                        CombatTactics.TickCombat(agent, ct, map, nav, _navCache.Scratch, _reservations, stepDt,
                            livingPeers, _pendingShots, _mapLookup, _navCache, _worldGraph, _doorEvents, _social, _rng, _barkPacer, frame.Players);
                    }
                    if (brain.IsPoliceOfficer)
                        brain.StatusIcon = NpcStatusIcon.PoliceAlert;
                }
                else
                {
                    NpcLocomotion.StepAnim(npc, false, stepDt);
                }
                break;

            case NpcGoalKind.PoliceArrest:
                if (map is not null && nav is not null && brain.PrimaryThreat is { } at)
                {
                    TickPoliceArrest(agent, at, map, nav, stepDt, livingPeers);
                }
                else
                {
                    NpcLocomotion.StepAnim(npc, false, stepDt);
                }
                break;

            case NpcGoalKind.PoliceLeave:
                if (map is not null && nav is not null)
                    TickPoliceLeave(agent, map, nav, stepDt, livingPeers);
                else
                    NpcLocomotion.StepAnim(npc, false, stepDt);
                break;

            case NpcGoalKind.SearchLkp:
                if (map is not null && nav is not null && brain.PrimaryThreat is not null &&
                    NeuralMilitiaTactics.CanDrive(agent, NeuralMilitia))
                {
                    // The policy searches too: it pursues the last known position and sweeps with its aim.
                    NeuralMilitiaTactics.Tick(agent, NeuralMilitia!, in frame, map, nav, _navCache.Scratch, _reservations,
                        stepDt, livingPeers, _pendingShots);
                }
                else if (map is not null && nav is not null && brain.PrimaryThreat is { } st)
                {
                    CombatTactics.TickSearch(agent, st, map, nav, _navCache.Scratch, stepDt, livingPeers);
                    if (brain.IsPoliceOfficer)
                        brain.StatusIcon = NpcStatusIcon.PoliceAlert;
                }
                else
                {
                    NpcLocomotion.StepAnim(npc, false, stepDt);
                }
                break;

            case NpcGoalKind.StoicReact:
                if (map is not null)
                {
                    var sx = brain.HasInvestigateTarget ? brain.InvestigateX : (brain.PrimaryThreat?.LastSeenX ?? npc.X);
                    var sy = brain.HasInvestigateTarget ? brain.InvestigateY : (brain.PrimaryThreat?.LastSeenY ?? npc.Y);
                    CombatTactics.TickStoicReact(agent, map, sx, sy, stepDt);
                }
                break;

            case NpcGoalKind.WarnAim:
                brain.StatusIcon = NpcStatusIcon.Question;
                NpcMover.ClearPath(npc);
                if (brain.PrimaryThreat is { } aimT)
                {
                    // Cowards step slightly back while nervously facing the gun; fighters stand their ground facing it.
                    if (agent.Combat.Style == CombatStyle.Coward && map is not null)
                    {
                        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
                        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
                        NpcLocomotion.StepDirection(npc, map, cx - aimT.LastSeenX, cy - aimT.LastSeenY,
                            stepDt, MovePace.Stroll, faceMovement: false);
                    }
                    NpcPanic.FaceToward(npc, aimT.LastSeenX, aimT.LastSeenY);
                }
                NpcLocomotion.StepAnim(npc, false, stepDt);
                break;

            case NpcGoalKind.ReactToCorpse:
            case NpcGoalKind.Investigate:
                TickInvestigate(agent, map, nav, stepDt, livingPeers);
                break;

            case NpcGoalKind.SocialChat:
                TickSocialChat(agent, map, nav, stepDt, livingPeers, avoidPoint);
                break;

            case NpcGoalKind.Commute:
                brain.StatusIcon = brain.Alert == AlertState.Cautious ? NpcStatusIcon.Question : NpcStatusIcon.None;
                if (hasSchedule)
                {
                    var pace = _socialDirector.ShouldHurryPast(agent, _agents, _social)
                        ? MovePace.Hurry
                        : MovePace.Walk;
                    var arrived = CommutePlanner.StepToward(agent, scheduledPlace, block.PlaceId, stepDt, onActiveMap,
                        frame.TrainsRunning, _mapLookup, _navCache, _worldGraph, livingPeers, avoidPoint, _doorEvents, pace);
                    if (arrived && brain.DesiredIdleFacing is { } f)
                        npc.Facing = f;
                }
                break;

            case NpcGoalKind.Sleep:
                NpcMover.ClearPath(npc);
                if (!npc.InBed && map is not null)
                    TryGetIntoBed(npc, map);
                if (npc.InBed)
                    npc.Facing = Facing.South;
                else if (brain.DesiredIdleFacing is { } sf)
                    npc.Facing = sf;
                brain.StatusIcon = NpcStatusIcon.Sleep;
                NpcLocomotion.StepAnim(npc, false, stepDt);
                break;

            case NpcGoalKind.Work:
                TickWork(agent, map, frame.Players, stepDt, onActiveMap);
                break;

            case NpcGoalKind.Observe:
                TickObserve(agent, map, livingPeers, frame.Players, stepDt);
                break;

            case NpcGoalKind.Idle:
                TickIdle(agent, map, nav, frame.Hour, frame.Players, stepDt, onActiveMap);
                break;

            case NpcGoalKind.Patrol:
                brain.StatusIcon = NpcStatusIcon.None;
                if (hasSchedule && map is not null && nav is not null)
                    TickPatrol(agent, block, scheduledPlace, map, nav, stepDt, onActiveMap, frame.TrainsRunning, livingPeers, avoidPoint);
                break;

            case NpcGoalKind.UsePoi:
                brain.StatusIcon = NpcStatusIcon.None;
                if (map is not null && nav is not null)
                    TickUsePoi(agent, map, nav, stepDt, livingPeers, avoidPoint, frame.Players);
                break;

            case NpcGoalKind.Wander:
                brain.StatusIcon = NpcStatusIcon.None;
                if (map is not null && nav is not null)
                    TickWander(agent, map, nav, frame.Hour, stepDt, onActiveMap, livingPeers, allPeers, avoidPoint);
                break;
        }

        // Yield 1-tile doorways when a stationary calm NPC stands right in front of a player trying to pass
        if (onActiveMap && map is not null && nav is not null && !npc.IsMoving && !npc.InBed &&
            brain.Alert == AlertState.Unaware && brain.BusyWithPlayerId is null && brain.DoorYieldCooldown <= 0f &&
            decision.Goal is NpcGoalKind.Idle or NpcGoalKind.Observe or NpcGoalKind.UsePoi or NpcGoalKind.Wander or NpcGoalKind.SocialChat)
        {
            TryYieldDoorwayToPlayer(agent, map, nav, frame.Players, stepDt);
        }

        // Gradually brake any carried velocity when an NPC stops mid-stride or reaches its goal.
        if (!npc.SteppedThisTick && !npc.InBed && map is not null)
            NpcLocomotion.StepStop(npc, map, stepDt);

        // Civilian witness actively calling the militia gets a distinct overhead indicator
        if (brain.WitnessReportTimer > 0f && !npc.IsDead)
            brain.StatusIcon = NpcStatusIcon.Witness;
    }

    private static void TryYieldDoorwayToPlayer(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        IReadOnlyList<PlayerObservation> players,
        float dt)
    {
        if (map.Doors.Count == 0 || players.Count == 0)
            return;
        var npc = agent.Entity;
        var ts = map.TileSize;
        var ntx = npc.TileX(ts);
        var nty = npc.TileY(ts);

        // Only yield if standing right on a door apron (within 1 tile of a door)
        Door? nearDoor = null;
        for (var i = 0; i < map.Doors.Count; i++)
        {
            var d = map.Doors[i];
            if (Math.Abs(d.X - ntx) + Math.Abs(d.Y - nty) <= 1)
            {
                nearDoor = d;
                break;
            }
        }
        if (nearDoor is null)
            return;

        var closePlayer = FindClosePlayerCenter(players, npc.MapId, npc.X, npc.Y, maxDist: 20f);
        if (closePlayer is not { } cp)
            return;

        // Step laterally away from the door apron onto a free walkable neighbor
        ReadOnlySpan<(int dx, int dy)> dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        var bestDist = -1f;
        int bx = ntx, by = nty;
        foreach (var (dx, dy) in dirs)
        {
            var nx = ntx + dx;
            var ny = nty + dy;
            if (nav.IsBlocked(nx, ny))
                continue;
            var doorGap = Math.Abs(nx - nearDoor.Value.X) + Math.Abs(ny - nearDoor.Value.Y);
            var (wx, wy) = nav.TileCenter(nx, ny);
            var pDist = (wx - cp.X) * (wx - cp.X) + (wy - cp.Y) * (wy - cp.Y);
            var score = doorGap * 200f + pDist;
            if (score > bestDist)
            {
                bestDist = score;
                bx = nx;
                by = ny;
            }
        }

        if (bx != ntx || by != nty)
        {
            NpcMover.SetPath(npc, [(bx, by)]);
            NpcLocomotion.StepPath(npc, map, dt, MovePace.Walk);
            agent.Brain.DoorYieldCooldown = 2.0f;
        }
    }

    private void TickMeleeCloseIn(
        NpcAgent agent,
        ThreatRecord threat,
        TileMap map,
        NavGrid nav,
        float dt,
        IReadOnlyList<Entities.Npc>? peers)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        brain.StatusIcon = brain.IsPoliceOfficer ? NpcStatusIcon.PoliceAlert : NpcStatusIcon.Exclaim;
        brain.TacticalRepathCooldown = MathF.Max(0f, brain.TacticalRepathCooldown - dt);
        npc.AimTargetX = null;
        npc.AimTargetY = null;

        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        var dx = threat.LastSeenX - cx;
        var dy = threat.LastSeenY - cy;
        var dist = MathF.Sqrt(dx * dx + dy * dy);

        // Once close enough, MeleeSim + MeleeAi drives spacing, strafing, strikes and grapples
        if (dist <= 22f && threat.HasDirectLos)
        {
            NpcMover.ClearPath(npc);
            NpcPanic.FaceToward(npc, threat.LastSeenX, threat.LastSeenY);
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        if (dist <= 44f && threat.HasDirectLos)
        {
            NpcMover.ClearPath(npc);
            var pace = dist > 30f ? MovePace.Hurry : MovePace.Walk;
            NpcLocomotion.StepDirection(npc, map, dx, dy, dt, pace, faceMovement: false);
            NpcPanic.FaceToward(npc, threat.LastSeenX, threat.LastSeenY);
            return;
        }

        var ts = map.TileSize;
        if (npc.Path.Count == 0 || npc.NeedsRepath || brain.TacticalRepathCooldown <= 0f)
        {
            npc.NeedsRepath = false;
            brain.TacticalRepathCooldown = 0.5f;
            var (gx, gy) = nav.ResolveWalkable((int)(threat.LastSeenX / ts), (int)(threat.LastSeenY / ts));
            var path = _navCache.Scratch.PathBuffer;
            if (AStarPathfinder.FindPath(nav, _navCache.Scratch, npc.TileX(ts), npc.TileY(ts), gx, gy, path, useTerrainCosts: false))
            {
                AStarPathfinder.SmoothTilePath(nav, npc.TileX(ts), npc.TileY(ts), path);
                NpcMover.SetPath(npc, path);
            }
        }

        if (npc.Path.Count > 0)
        {
            var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Hurry, peers);
            if (stuck)
                NpcMover.ClearPath(npc);
        }
        else
        {
            NpcLocomotion.StepDirection(npc, map, dx, dy, dt, MovePace.Hurry);
        }
    }

    private void TickPoliceArrest(
        NpcAgent agent,
        ThreatRecord threat,
        TileMap map,
        NavGrid nav,
        float dt,
        IReadOnlyList<Entities.Npc>? peers)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        brain.StatusIcon = NpcStatusIcon.PoliceAlert;
        brain.TacticalRepathCooldown = MathF.Max(0f, brain.TacticalRepathCooldown - dt);

        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        var dx = threat.LastSeenX - cx;
        var dy = threat.LastSeenY - cy;
        var dist = MathF.Sqrt(dx * dx + dy * dy);

        if (brain.PoliceTargetArmed)
        {
            npc.AimTargetX = threat.HasDirectLos ? threat.LastSeenX : null;
            npc.AimTargetY = threat.HasDirectLos ? threat.LastSeenY : null;

            // Star 1 armed suspect standoff: keep weapon trained at safe distance (44..92px), sliding laterally if cornered.
            if (threat.HasDirectLos)
            {
                if (dist < 44f)
                {
                    NpcMover.ClearPath(npc);
                    var backed = NpcLocomotion.StepDirection(npc, map, -dx, -dy, dt, MovePace.Walk, faceMovement: false);
                    if (!backed && dist > 0.01f)
                    {
                        // Back against a wall/corner: sidestep laterally to keep standoff angle without getting pinned.
                        var px = -dy / dist;
                        var py = dx / dist;
                        if (!NpcLocomotion.StepDirection(npc, map, px, py, dt, MovePace.Walk, faceMovement: false))
                            NpcLocomotion.StepDirection(npc, map, -px, -py, dt, MovePace.Walk, faceMovement: false);
                    }
                    NpcPanic.FaceToward(npc, threat.LastSeenX, threat.LastSeenY);
                    return;
                }

                if (dist <= 92f)
                {
                    NpcMover.ClearPath(npc);
                    NpcPanic.FaceToward(npc, threat.LastSeenX, threat.LastSeenY);
                    NpcLocomotion.StepAnim(npc, false, dt);
                    return;
                }
            }
        }
        else
        {
            npc.AimTargetX = null;
            npc.AimTargetY = null;
            // Unarmed suspect: close right into melee/grapple range to subdue and knock them out
            if (dist <= 15f && threat.HasDirectLos)
            {
                NpcMover.ClearPath(npc);
                NpcPanic.FaceToward(npc, threat.LastSeenX, threat.LastSeenY);
                NpcLocomotion.StepAnim(npc, false, dt);
                return;
            }
        }

        var ts = map.TileSize;
        if (npc.Path.Count == 0 || npc.NeedsRepath || brain.TacticalRepathCooldown <= 0f)
        {
            npc.NeedsRepath = false;
            brain.TacticalRepathCooldown = 0.55f;
            var (gx, gy) = nav.ResolveWalkable((int)(threat.LastSeenX / ts), (int)(threat.LastSeenY / ts));
            var path = _navCache.Scratch.PathBuffer;
            if (AStarPathfinder.FindPath(nav, _navCache.Scratch, npc.TileX(ts), npc.TileY(ts), gx, gy, path, useTerrainCosts: false))
            {
                AStarPathfinder.SmoothTilePath(nav, npc.TileX(ts), npc.TileY(ts), path);
                NpcMover.SetPath(npc, path);
            }
        }

        var pace = brain.PoliceTargetArmed ? MovePace.Hurry : MovePace.Sprint;
        if (npc.Path.Count > 0)
        {
            var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, peers);
            if (stuck)
            {
                npc.NeedsRepath = true;
                brain.TacticalRepathCooldown = 0f;
            }
        }
        else
        {
            NpcLocomotion.StepDirection(npc, map, dx, dy, dt, pace);
        }
    }

    private void TickPoliceLeave(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        float dt,
        IReadOnlyList<Entities.Npc>? peers)
    {
        var npc = agent.Entity;
        agent.Brain.StatusIcon = NpcStatusIcon.None;
        var ts = map.TileSize;

        if (npc.Path.Count == 0)
        {
            // Head toward a door (indoors) or map edge/spawn point (outdoors) so stand-down looks natural
            int gx, gy;
            if (map.Doors.Count > 0 && map.Id.StartsWith("interior", StringComparison.OrdinalIgnoreCase))
            {
                var d = map.Doors[0];
                if (!nav.TryGetDoorApproach(d, out gx, out gy))
                    (gx, gy) = nav.ResolveWalkable(d.X, d.Y);
            }
            else if (npc.Places.TryGetValue("spawn", out var sp))
            {
                (gx, gy) = nav.ResolveWalkable(sp.X, sp.Y);
            }
            else
            {
                (gx, gy) = nav.ResolveWalkable(map.SpawnX, map.SpawnY);
            }

            var sx = npc.TileX(ts);
            var sy = npc.TileY(ts);
            if (Math.Abs(sx - gx) + Math.Abs(sy - gy) > 1)
            {
                var path = new List<(int X, int Y)>();
                if (AStarPathfinder.FindPath(nav, _navCache.Scratch, sx, sy, gx, gy, path, useTerrainCosts: true))
                    NpcMover.SetPath(npc, path);
            }
        }

        if (npc.Path.Count > 0)
        {
            var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Walk, peers);
            if (stuck)
                NpcMover.ClearPath(npc);
        }
        else
        {
            NpcLocomotion.StepAnim(npc, false, dt);
        }
    }

    /// <summary>Lies a sleeping NPC down in the nearest free bed beside them, if there is one.</summary>
    private void TryGetIntoBed(Entities.Npc npc, TileMap map)
    {
        var cx = npc.X + Entities.Npc.BodyWidth / 2f;
        var cy = npc.Y + Entities.Npc.BodyHeight / 2f;
        var props = map.Objects.Select(o => (o.PropId, o.X, o.Y));
        if (!BedRest.TryFindBed(props, cx, cy, bed => IsBedTaken(npc, map.Id, bed), out var spot))
            return;
        npc.BedsideX = npc.X;
        npc.BedsideY = npc.Y;
        (npc.X, npc.Y) = BedRest.BodyPosition(spot);
        npc.InBed = true;
        npc.IsMoving = false;
        npc.ResetVelocity();
        npc.Anim.ResetMotion();
    }

    private bool IsBedTaken(Entities.Npc self, string mapId, BedSpot bed)
    {
        foreach (var other in _npcs)
        {
            if (ReferenceEquals(other, self) || !other.InBed ||
                !string.Equals(other.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var taken = BedRest.BedFromBody(other.X, other.Y);
            if (MathF.Abs(taken.PropX - bed.PropX) < 1f && MathF.Abs(taken.PropY - bed.PropY) < 1f)
                return true;
        }

        return false;
    }

    /// <summary>Puts a sleeper back on their bedside tile.</summary>
    private static void GetOutOfBed(Entities.Npc npc)
    {
        if (!npc.InBed)
            return;
        npc.X = npc.BedsideX;
        npc.Y = npc.BedsideY;
        npc.InBed = false;
        npc.ResetVelocity();
        npc.Anim.ResetMotion();
        npc.NeedsRepath = true;
    }

    private void OnGoalExit(NpcAgent agent, NpcGoalKind oldGoal, NpcGoalKind newGoal)
    {
        if (oldGoal == NpcGoalKind.Sleep && newGoal != NpcGoalKind.Sleep)
            GetOutOfBed(agent.Entity);
        if (oldGoal == NpcGoalKind.UsePoi && newGoal != NpcGoalKind.UsePoi)
            ReleasePoi(agent);
        if (oldGoal == NpcGoalKind.Combat && newGoal != NpcGoalKind.Combat)
        {
            _reservations.ReleaseAllFor(agent.Entity.Id);
            agent.Brain.ClaimedTile = null;
            agent.Brain.CoverTile = null;
            agent.Brain.PeekTile = null;
            agent.Brain.BurstCountSinceCover = 0;
            agent.Entity.AimTargetX = null;
            agent.Entity.AimTargetY = null;
        }
        if (oldGoal == NpcGoalKind.PoliceArrest && newGoal != NpcGoalKind.PoliceArrest)
        {
            agent.Entity.AimTargetX = null;
            agent.Entity.AimTargetY = null;
        }
    }

    private void TickInvestigate(
        NpcAgent agent,
        TileMap? map,
        NavGrid? nav,
        float dt,
        IReadOnlyList<Entities.Npc>? peers)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        brain.StatusIcon = NpcStatusIcon.Question;

        if (!brain.HasInvestigateTarget || map is null || nav is null ||
            !string.Equals(brain.InvestigateMapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
        {
            NpcMover.ClearPath(npc);
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        var dist = MathF.Sqrt((brain.InvestigateX - cx) * (brain.InvestigateX - cx) +
                              (brain.InvestigateY - cy) * (brain.InvestigateY - cy));

        // Cowards & corpse-reactors freeze and stare rather than walking into danger; fighters step closer to peek.
        var shouldApproach = agent.Combat.Style is CombatStyle.Defensive or CombatStyle.Aggressive &&
                             brain.ReactingCorpseId is null &&
                             dist > 48f &&
                             !nav.HasClearSight(cx, cy, brain.InvestigateX, brain.InvestigateY);

        if (!shouldApproach)
        {
            NpcMover.ClearPath(npc);
            NpcPanic.FaceToward(npc, brain.InvestigateX, brain.InvestigateY);
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        var ts = map.TileSize;
        if (npc.Path.Count == 0)
        {
            var (gx, gy) = nav.ResolveWalkable((int)(brain.InvestigateX / ts), (int)(brain.InvestigateY / ts));
            var path = _navCache.Scratch.PathBuffer;
            if (AStarPathfinder.FindPath(nav, _navCache.Scratch, npc.TileX(ts), npc.TileY(ts), gx, gy, path))
            {
                // Walk at most 4 tiles to peek — don't march across the map over a distant noise
                if (path.Count > 4)
                    path.RemoveRange(4, path.Count - 4);
                NpcMover.SetPath(npc, path);
            }
        }

        if (npc.Path.Count > 0)
            NpcLocomotion.StepPath(npc, map, dt, MovePace.Walk, peers);
        else
        {
            NpcPanic.FaceToward(npc, brain.InvestigateX, brain.InvestigateY);
            NpcLocomotion.StepAnim(npc, false, dt);
        }
    }

    private void TickWork(
        NpcAgent agent,
        TileMap? map,
        IReadOnlyList<PlayerObservation> players,
        float dt,
        bool onActiveMap)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        NpcMover.ClearPath(npc);
        brain.StatusIcon = brain.Alert == AlertState.Cautious ? NpcStatusIcon.Question : NpcStatusIcon.None;

        if (brain.WatchOverrideTimer <= 0f)
        {
            // Glance politely toward a player standing directly in front of the counter/workstation
            var closePlayer = FindClosePlayerCenter(players, npc.MapId, npc.X, npc.Y, maxDist: 44f);
            if (closePlayer is { } cp)
                NpcPanic.FaceToward(npc, cp.X, cp.Y);
            else if (brain.DesiredIdleFacing is { } wf)
                npc.Facing = wf;
        }

        // Occasional subtle ambient work bark when a player is nearby
        if (onActiveMap && brain.Alert == AlertState.Unaware)
        {
            brain.IdleGlanceTimer -= dt;
            if (brain.IdleGlanceTimer <= 0f)
            {
                brain.IdleGlanceTimer = 14f + (float)_rng.NextDouble() * 14f;
                if (_rng.NextDouble() < 0.22)
                {
                    var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
                    var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
                    if (_barkPacer.CanSpeak(npc.MapId, cx, cy, players))
                    {
                        var line = _social.PickBark(npc.Id, "work", _rng);
                        if (!string.IsNullOrWhiteSpace(line) && brain.SetBark(line, BarkKind.Ambient, 2.4f))
                            _barkPacer.RecordBark(npc.MapId, cx, cy, 3.5f);
                    }
                }
            }
        }

        NpcLocomotion.StepAnim(npc, false, dt);
    }

    private void TickObserve(
        NpcAgent agent,
        TileMap? map,
        IReadOnlyList<Entities.Npc>? peers,
        IReadOnlyList<PlayerObservation> players,
        float dt)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        NpcMover.ClearPath(npc);
        brain.StatusIcon = brain.Alert == AlertState.Cautious ? NpcStatusIcon.Question : NpcStatusIcon.None;

        if (brain.WatchOverrideTimer <= 0f)
        {
            var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;

            // Track the nearest moving passerby (player or peer) within 96px; otherwise pan slowly around post
            float bestD2 = 96f * 96f;
            (float X, float Y)? lookAt = null;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (!string.Equals(p.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (p.VelocityX * p.VelocityX + p.VelocityY * p.VelocityY < 4f)
                    continue;
                var px = p.X + Player.BodyWidth * 0.5f;
                var py = p.Y + Player.BodyHeight * 0.5f;
                var d2 = (px - cx) * (px - cx) + (py - cy) * (py - cy);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    lookAt = (px, py);
                }
            }

            if (lookAt is null && peers is not null)
            {
                for (var i = 0; i < peers.Count; i++)
                {
                    var peer = peers[i];
                    if (ReferenceEquals(peer, npc) || !peer.IsMoving)
                        continue;
                    var ox = peer.X + Entities.Npc.BodyWidth * 0.5f;
                    var oy = peer.Y + Entities.Npc.BodyHeight * 0.5f;
                    var d2 = (ox - cx) * (ox - cx) + (oy - cy) * (oy - cy);
                    if (d2 < bestD2)
                    {
                        bestD2 = d2;
                        lookAt = (ox, oy);
                    }
                }
            }

            if (lookAt is { } target)
            {
                NpcPanic.FaceToward(npc, target.X, target.Y);
            }
            else
            {
                brain.IdleGlanceTimer -= dt;
                if (brain.IdleGlanceTimer <= 0f)
                {
                    brain.IdleGlanceTimer = 2.6f + (float)_rng.NextDouble() * 2.2f;
                    var baseFacing = (int)(brain.DesiredIdleFacing ?? Facing.South);
                    var offset = _rng.Next(3) - 1; // left, center, or right of base post
                    npc.Facing = (Facing)((baseFacing + offset + 4) % 4);
                }
            }
        }

        NpcLocomotion.StepAnim(npc, false, dt);
    }

    private void TickIdle(
        NpcAgent agent,
        TileMap? map,
        NavGrid? nav,
        float hour,
        IReadOnlyList<PlayerObservation> players,
        float dt,
        bool onActiveMap)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        NpcMover.ClearPath(npc);
        brain.StatusIcon = brain.Alert == AlertState.Cautious ? NpcStatusIcon.Question : NpcStatusIcon.None;
        brain.PoiCooldown = MathF.Max(0f, brain.PoiCooldown - dt);

        if (brain.WatchOverrideTimer <= 0f)
        {
            var closePlayer = FindClosePlayerCenter(players, npc.MapId, npc.X, npc.Y, maxDist: 36f);
            if (closePlayer is { } cp)
                NpcPanic.FaceToward(npc, cp.X, cp.Y);
            else if (brain.DesiredIdleFacing is { } wf)
                npc.Facing = wf;
        }

        // Idle NPCs can now opportunistically visit a nearby free POI (bench, kiosk, notice board) on active maps!
        if (onActiveMap && map is not null && nav is not null && brain.Alert == AlertState.Unaware &&
            brain.PoiCooldown <= 0f && brain.WatchOverrideTimer <= 0f && !npc.IsDynamic)
        {
            brain.IdleGlanceTimer -= dt;
            if (brain.IdleGlanceTimer <= 0f)
            {
                brain.IdleGlanceTimer = 4.0f + (float)_rng.NextDouble() * 4.0f;
                var ts = map.TileSize;
                if (_rng.NextDouble() < 0.35 &&
                    _pois.TryReserveNearby(npc.Id, map, nav, npc.TileX(ts), npc.TileY(ts), hour,
                        maxTileDist: 7, _rng, out var poi, NpcActivity.Idle) && poi is not null)
                {
                    brain.ActivePoiId = poi.Id;
                    brain.PoiTimer = PoiRegistry.DurationFor(poi.Kind, _rng);
                    brain.PoiSpokeThisVisit = false;
                    return;
                }
            }
        }

        NpcLocomotion.StepAnim(npc, false, dt);
    }

    private void TickSocialChat(
        NpcAgent agent,
        TileMap? map,
        NavGrid? nav,
        float dt,
        IReadOnlyList<Entities.Npc>? peers,
        (float X, float Y)? avoidPoint)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        brain.StatusIcon = NpcStatusIcon.Chat;

        if (brain.SocialPartnerId is not null && _agentsById.TryGetValue(brain.SocialPartnerId, out var partner))
        {
            var px = partner.Entity.X + Entities.Npc.BodyWidth * 0.5f;
            var py = partner.Entity.Y + Entities.Npc.BodyHeight * 0.5f;
            var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
            var dist = MathF.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));

            // If we started a chat from across the plaza/room and can walk closer, close to ~36px before talking
            if (brain.SocialApproaching && map is not null && nav is not null)
            {
                if (dist <= 38f)
                {
                    brain.SocialApproaching = false;
                    NpcMover.ClearPath(npc);
                }
                else
                {
                    var ts = map.TileSize;
                    if (npc.Path.Count == 0)
                    {
                        var (gx, gy) = nav.ResolveWalkable(partner.Entity.TileX(ts), partner.Entity.TileY(ts), maxRadius: 2);
                        var path = _navCache.Scratch.PathBuffer;
                        if (AStarPathfinder.FindPath(nav, _navCache.Scratch, npc.TileX(ts), npc.TileY(ts), gx, gy, path,
                                useTerrainCosts: true) && path.Count <= 8)
                        {
                            // Stop 1 tile short of standing directly on the partner
                            if (path.Count > 1)
                                path.RemoveAt(path.Count - 1);
                            AStarPathfinder.SmoothTilePath(nav, npc.TileX(ts), npc.TileY(ts), path);
                            NpcMover.SetPath(npc, path);
                        }
                        else
                        {
                            // Blocked by a counter/table (e.g. Olga & Boris in bar): chat right from here!
                            brain.SocialApproaching = false;
                        }
                    }

                    if (brain.SocialApproaching && npc.Path.Count > 0)
                    {
                        var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Walk, peers, avoidPoint);
                        if (stuck)
                        {
                            brain.SocialApproaching = false;
                            NpcMover.ClearPath(npc);
                        }
                        else
                        {
                            return;
                        }
                    }
                }
            }

            NpcMover.ClearPath(npc);
            NpcPanic.FaceToward(npc, px, py);
        }
        else
        {
            NpcMover.ClearPath(npc);
        }

        NpcLocomotion.StepAnim(npc, false, dt);
    }

    private void TickPatrol(
        NpcAgent agent,
        ScheduleBlock block,
        NpcPlace anchorPlace,
        TileMap map,
        NavGrid nav,
        float dt,
        bool onActiveMap,
        bool trainsRunning,
        IReadOnlyList<Entities.Npc>? peers,
        (float X, float Y)? avoidPlayer)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;

        if (block.PatrolPlaces.Count >= 2)
        {
            if (brain.PatrolPauseTimer > 0f)
            {
                brain.PatrolPauseTimer -= dt;
                NpcLocomotion.StepAnim(npc, false, dt);
                return;
            }

            var targetKey = block.PatrolPlaces[brain.PatrolIndex % block.PatrolPlaces.Count];
            if (!npc.Places.TryGetValue(targetKey, out var targetPlace))
                targetPlace = anchorPlace;

            var pace = _socialDirector.ShouldHurryPast(agent, _agents, _social) ? MovePace.Hurry : MovePace.Walk;
            var arrived = CommutePlanner.StepToward(
                agent, targetPlace, targetKey, dt, onActiveMap, trainsRunning,
                _mapLookup, _navCache, _worldGraph, peers, avoidPlayer, _doorEvents, pace);

            if (arrived)
            {
                if (targetPlace.Facing is { } f)
                    npc.Facing = f;
                brain.PatrolIndex = (brain.PatrolIndex + 1) % block.PatrolPlaces.Count;
                brain.PatrolPauseTimer = 1.6f + (float)_rng.NextDouble() * 3.2f;
            }

            return;
        }

        if (npc.Path.Count > 0)
        {
            var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Walk, peers, avoidPlayer);
            if (stuck)
                NpcMover.ClearPath(npc);
            return;
        }

        brain.PatrolPauseTimer -= dt;
        if (brain.PatrolPauseTimer > 0f)
        {
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        // Small deterministic back-and-forth patrol around single anchor tile
        brain.PatrolIndex = (brain.PatrolIndex + 1) % 3;
        var offset = brain.PatrolIndex switch { 0 => (-3, 0), 1 => (3, 0), _ => (0, 2) };
        var (gx, gy) = nav.ResolveWalkable(anchorPlace.X + offset.Item1, anchorPlace.Y + offset.Item2);

        var path = _navCache.Scratch.PathBuffer;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        if (AStarPathfinder.FindPath(nav, _navCache.Scratch, sx, sy, gx, gy, path, useTerrainCosts: true))
        {
            AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
            NpcMover.SetPath(npc, path);
        }

        brain.PatrolPauseTimer = 2.2f + (float)_rng.NextDouble() * 2.0f;
    }

    private void TickUsePoi(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        float dt,
        IReadOnlyList<Entities.Npc>? peers,
        (float X, float Y)? avoidPoint,
        IReadOnlyList<PlayerObservation> players)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var poi = brain.ActivePoiId is not null ? _pois.FindById(brain.ActivePoiId) : null;
        if (poi is null || !string.Equals(poi.MapId, map.Id, StringComparison.OrdinalIgnoreCase))
        {
            ReleasePoi(agent);
            return;
        }

        var ts = map.TileSize;
        var atPoi = npc.TileX(ts) == poi.StandX && npc.TileY(ts) == poi.StandY;
        if (!atPoi)
        {
            if (npc.Path.Count == 0)
            {
                var path = _navCache.Scratch.PathBuffer;
                if (AStarPathfinder.FindPath(nav, _navCache.Scratch, npc.TileX(ts), npc.TileY(ts),
                        poi.StandX, poi.StandY, path, useTerrainCosts: true))
                {
                    AStarPathfinder.SmoothTilePath(nav, npc.TileX(ts), npc.TileY(ts), path);
                    NpcMover.SetPath(npc, path);
                }
                else
                {
                    ReleasePoi(agent);
                    return;
                }
            }

            var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Stroll, peers, avoidPoint);
            if (stuck)
                ReleasePoi(agent);
            return;
        }

        NpcMover.ClearPath(npc);
        npc.Facing = poi.FaceProp;
        NpcLocomotion.StepAnim(npc, false, dt);

        // Emit a contextual POI bark once per visit (~28% chance, paced by BarkPacer)
        if (!brain.PoiSpokeThisVisit)
        {
            brain.PoiSpokeThisVisit = true;
            if (_rng.NextDouble() < 0.28)
            {
                var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
                var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
                if (_barkPacer.CanSpeak(npc.MapId, cx, cy, players))
                {
                    var line = _social.PickBark(npc.Id, PoiRegistry.BarkTagFor(poi.Kind), _rng);
                    if (!string.IsNullOrWhiteSpace(line) && brain.SetBark(line, BarkKind.Ambient, 2.4f))
                        _barkPacer.RecordBark(npc.MapId, cx, cy, 3.0f);
                }
            }
        }

        brain.PoiTimer -= dt;
        if (brain.PoiTimer <= 0f)
        {
            ReleasePoi(agent);
            brain.PoiCooldown = 8f + (float)_rng.NextDouble() * 8f;
        }
    }

    private void TickWander(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        float hour,
        float dt,
        bool onActiveMap,
        IReadOnlyList<Entities.Npc>? peers,
        IReadOnlyList<Entities.Npc>? allPeers,
        (float X, float Y)? avoidPoint)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;

        brain.PoiCooldown = MathF.Max(0f, brain.PoiCooldown - dt);

        if (npc.Path.Count > 0)
        {
            var pace = _socialDirector.ShouldHurryPast(agent, _agents, _social) ? MovePace.Hurry : MovePace.Stroll;
            var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, peers, avoidPoint);
            if (stuck)
                NpcMover.ClearPath(npc);
            return;
        }

        npc.WanderCooldown = MathF.Max(0f, npc.WanderCooldown - dt);
        if (npc.WanderCooldown > 0f)
        {
            npc.IsMoving = false;
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);

        // Socializing NPCs actively stroll toward a nearby calm peer (~45% chance) so they naturally congregate
        if (onActiveMap && npc.Activity == NpcActivity.Socialize && peers is { Count: > 1 } && _rng.NextDouble() < 0.45)
        {
            Entities.Npc? bestPeer = null;
            var bestDist = 160f;
            var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
            for (var i = 0; i < peers.Count; i++)
            {
                var p = peers[i];
                if (ReferenceEquals(p, npc) || p.IsDead || p.Mode != NpcMode.Schedule || p.InBed)
                    continue;
                var d = MathF.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy));
                if (d > 42f && d < bestDist)
                {
                    bestDist = d;
                    bestPeer = p;
                }
            }

            if (bestPeer is not null)
            {
                var (gx, gy) = nav.ResolveWalkable(bestPeer.TileX(ts), bestPeer.TileY(ts), maxRadius: 2);
                var peerPath = _navCache.Scratch.PathBuffer;
                if (AStarPathfinder.FindPath(nav, _navCache.Scratch, sx, sy, gx, gy, peerPath, useTerrainCosts: true) &&
                    peerPath.Count > 1)
                {
                    peerPath.RemoveAt(peerPath.Count - 1);
                    AStarPathfinder.SmoothTilePath(nav, sx, sy, peerPath);
                    NpcMover.SetPath(npc, peerPath);
                    npc.WanderCooldown = NpcBrain.WanderPauseMin + (float)_rng.NextDouble() * 2.0f;
                    return;
                }
            }
        }

        // Opportunistically visit a nearby free POI (bench, kiosk, notice board, slot machine, grave)
        var poiChance = npc.Activity == NpcActivity.Socialize ? 0.65 : 0.55;
        if (onActiveMap && brain.PoiCooldown <= 0f && _rng.NextDouble() < poiChance &&
            _pois.TryReserveNearby(npc.Id, map, nav, sx, sy, hour, maxTileDist: 10, _rng, out var poi, npc.Activity) && poi is not null)
        {
            brain.ActivePoiId = poi.Id;
            brain.PoiTimer = PoiRegistry.DurationFor(poi.Kind, _rng);
            brain.PoiSpokeThisVisit = false;
            npc.WanderCooldown = NpcBrain.WanderPauseMin;
            return;
        }

        var reachable = _navCache.Scratch.FloodBuffer;
        TacticalField.Flood(nav, _navCache.Scratch, sx, sy, NpcBrain.WanderRadius, reachable);
        if (reachable.Count <= 1)
        {
            npc.WanderCooldown = NpcBrain.WanderPauseMin;
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        // Prefer low-cost walking tiles (sidewalks/plazas) and avoid stepping directly onto corpses
        var bestIdx = 1 + _rng.Next(reachable.Count - 1);
        var bestCost = WanderTileScore(nav, reachable[bestIdx].X, reachable[bestIdx].Y, allPeers, ts);
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var cand = 1 + _rng.Next(reachable.Count - 1);
            var candCost = WanderTileScore(nav, reachable[cand].X, reachable[cand].Y, allPeers, ts);
            if (candCost < bestCost)
            {
                bestIdx = cand;
                bestCost = candCost;
            }
        }

        var path = _navCache.Scratch.PathBuffer;
        TacticalField.ReconstructPath(reachable, bestIdx, path);
        if (path.Count > 0)
        {
            AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
            NpcMover.SetPath(npc, path);
        }

        npc.WanderCooldown = NpcBrain.WanderPauseMin + (float)_rng.NextDouble() * (NpcBrain.WanderPauseMax - NpcBrain.WanderPauseMin);
    }

    private static float WanderTileScore(NavGrid nav, int tx, int ty, IReadOnlyList<Entities.Npc>? allPeers, int ts)
    {
        var cost = nav.MoveCost(tx, ty);
        if (allPeers is null)
            return cost;
        var (wx, wy) = nav.TileCenter(tx, ty);
        for (var i = 0; i < allPeers.Count; i++)
        {
            var other = allPeers[i];
            if (!other.IsDead)
                continue;
            var dx = other.X + Entities.Npc.BodyWidth * 0.5f - wx;
            var dy = other.Y + Entities.Npc.BodyHeight * 0.5f - wy;
            if (dx * dx + dy * dy < 36f * 36f)
                cost += 20f;
        }
        return cost;
    }

    private void ReleasePoi(NpcAgent agent)
    {
        if (agent.Brain.ActivePoiId is not null)
        {
            _pois.ReleaseAllFor(agent.Entity.Id);
            agent.Brain.ActivePoiId = null;
            agent.Brain.PoiTimer = 0f;
        }
    }

    private void RebuildBuckets(IReadOnlyList<PlayerObservation> players)
    {
        _activePlayerMaps.Clear();
        for (var i = 0; i < players.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(players[i].MapId))
                _activePlayerMaps.Add(players[i].MapId);
        }

        foreach (var list in _livingByMap.Values)
            list.Clear();
        foreach (var list in _allByMap.Values)
            list.Clear();

        for (var i = 0; i < _npcs.Count; i++)
        {
            var npc = _npcs[i];
            if (string.IsNullOrEmpty(npc.MapId))
                continue;

            if (!_allByMap.TryGetValue(npc.MapId, out var allList))
            {
                allList = new List<Entities.Npc>(8);
                _allByMap[npc.MapId] = allList;
            }
            allList.Add(npc);

            if (npc.IsDead)
                continue;

            if (!_livingByMap.TryGetValue(npc.MapId, out var liveList))
            {
                liveList = new List<Entities.Npc>(8);
                _livingByMap[npc.MapId] = liveList;
            }
            liveList.Add(npc);
        }
    }

    private (float X, float Y)? FindAvoidPoint(NpcAgent agent, IReadOnlyList<PlayerObservation> players)
    {
        var npc = agent.Entity;
        if (agent.Brain.AvoidTimer > 0f &&
            agent.Brain.AvoidingNpcId is not null &&
            _agentsById.TryGetValue(agent.Brain.AvoidingNpcId, out var avoided) &&
            !avoided.Entity.IsDead &&
            string.Equals(avoided.Entity.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
        {
            return (avoided.Entity.X + Entities.Npc.BodyWidth * 0.5f,
                    avoided.Entity.Y + Entities.Npc.BodyHeight * 0.5f);
        }

        return FindNearestPlayerCenter(players, npc.MapId, npc.X, npc.Y);
    }

    private static (float X, float Y)? FindClosePlayerCenter(
        IReadOnlyList<PlayerObservation> players,
        string mapId,
        float npcX,
        float npcY,
        float maxDist)
    {
        var bestD2 = maxDist * maxDist;
        (float X, float Y)? best = null;
        var ncx = npcX + Entities.Npc.BodyWidth * 0.5f;
        var ncy = npcY + Entities.Npc.BodyHeight * 0.5f;
        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (!string.Equals(p.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var px = p.X + Player.BodyWidth * 0.5f;
            var py = p.Y + Player.BodyHeight * 0.5f;
            var d2 = (px - ncx) * (px - ncx) + (py - ncy) * (py - ncy);
            if (d2 < bestD2)
            {
                bestD2 = d2;
                best = (px, py);
            }
        }

        return best;
    }

    private static (float X, float Y)? FindNearestPlayerCenter(
        IReadOnlyList<PlayerObservation> players,
        string mapId,
        float npcX,
        float npcY)
    {
        float bestD2 = float.MaxValue;
        (float X, float Y)? best = null;
        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (!string.Equals(p.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var px = p.X + Player.BodyWidth * 0.5f;
            var py = p.Y + Player.BodyHeight * 0.5f;
            var d2 = (px - npcX) * (px - npcX) + (py - npcY) * (py - npcY);
            if (d2 < bestD2)
            {
                bestD2 = d2;
                best = (px, py);
            }
        }

        return best;
    }

    /// <summary>
    /// After a time skip (sleep / clock jump / load): reset transient alertness, resolve each living
    /// NPC's schedule for <paramref name="hour"/>, and snap them cleanly into place with proper facing.
    /// </summary>
    public void SnapToSchedules(float hour, Story.IStoryState? story = null)
    {
        _reservations.Clear();
        _queuedStimuli.Clear();
        _contagionNext.Clear();
        _pendingShots.Clear();
        _doorEvents.Clear();
        _castRespawnTimers.Clear();

        for (var i = 0; i < _agents.Count; i++)
        {
            var agent = _agents[i];
            var npc = agent.Entity;
            agent.Brain.ResetTransientMemory();
            ReleasePoi(agent);
            if (npc.IsDead)
            {
                if (CastRespawnSeconds > 0f && npc.IsCastCharacter && KeepDead?.Invoke(npc.Id) != true)
                {
                    npc.Health.ReviveFull();
                    npc.InBed = false;
                    npc.IsMoving = false;
                    npc.WeaponHolstered = false;
                    npc.AimTargetX = null;
                    npc.AimTargetY = null;
                    agent.Brain.MagShotsLeft = agent.Combat.BurstMagSize;
                }
                else
                {
                    continue;
                }
            }
            if (!npc.CanBeKilled)
                npc.Health.ReviveFull();

            npc.Alerted = false;
            npc.CalmTimer = 0f;
            npc.Mode = NpcMode.Schedule;

            if (ScheduleResolver.TryResolve(npc.Schedule, hour, out var block, story) &&
                npc.Places.TryGetValue(block.PlaceId, out var place))
            {
                npc.SchedulePlaceId = block.PlaceId;
                npc.Activity = block.Activity;
                var map = _mapLookup(place.MapId);
                CommutePlanner.SnapToPlace(agent, place, map, _navCache);
                if (block.Facing is { } bf)
                    npc.Facing = bf;
                agent.Brain.DesiredIdleFacing = block.Facing ?? place.Facing;
                agent.Brain.CommuteTargetPlaceId = block.PlaceId;
                agent.Brain.CommuteTargetMapId = place.MapId;
                agent.Brain.CommuteTargetX = place.X;
                agent.Brain.CommuteTargetY = place.Y;
            }
        }
    }

    /// <summary>
    /// Snap living NPCs whose active conditional story schedule points to a different map
    /// (so chapter handoffs move Peter/Pavel/Tamara/Gruzin into place immediately).
    /// </summary>
    public void SyncStoryScheduleMaps(float hour, Story.IStoryState? story)
    {
        if (story is null)
            return;
        for (var i = 0; i < _agents.Count; i++)
        {
            var agent = _agents[i];
            var npc = agent.Entity;
            if (npc.IsDead || npc.IsDynamic || npc.IsMissionEnemy || npc.IsMissionAlly)
                continue;
            if (!ScheduleResolver.TryResolve(npc.Schedule, hour, out var block, story) ||
                block.When is null ||
                !npc.Places.TryGetValue(block.PlaceId, out var place))
            {
                continue;
            }

            if (string.Equals(npc.MapId, place.MapId, StringComparison.OrdinalIgnoreCase))
                continue;

            ReleasePoi(agent);
            npc.SchedulePlaceId = block.PlaceId;
            npc.Activity = block.Activity;
            npc.Mode = NpcMode.Schedule;
            var map = _mapLookup(place.MapId);
            CommutePlanner.SnapToPlace(agent, place, map, _navCache);
            if (block.Facing is { } bf)
                npc.Facing = bf;
            agent.Brain.DesiredIdleFacing = block.Facing ?? place.Facing;
            agent.Brain.CommuteTargetPlaceId = block.PlaceId;
            agent.Brain.CommuteTargetMapId = place.MapId;
            agent.Brain.CommuteTargetX = place.X;
            agent.Brain.CommuteTargetY = place.Y;
        }
    }

    public IReadOnlyList<ShotRequest> DrainPendingShots()
    {
        if (_pendingShots.Count == 0)
            return Array.Empty<ShotRequest>();
        var copy = _pendingShots.ToList();
        _pendingShots.Clear();
        return copy;
    }

    public IReadOnlyList<NpcDoorEvent> DrainDoorEvents()
    {
        if (_doorEvents.Count == 0)
            return Array.Empty<NpcDoorEvent>();
        var copy = _doorEvents.ToList();
        _doorEvents.Clear();
        return copy;
    }

    public bool TryGotoPlace(string npcId, string placeId)
    {
        if (!_agentsById.TryGetValue(npcId, out var agent))
            return false;
        var npc = agent.Entity;
        if (!npc.Places.TryGetValue(placeId, out var place))
            return false;
        var map = _mapLookup(place.MapId);
        CommutePlanner.SnapToPlace(agent, place, map, _navCache);
        npc.SchedulePlaceId = placeId;
        npc.NeedsRepath = false;
        return true;
    }

    /// <summary>Console helper: trigger a real walk/cross-map commute toward a named place.</summary>
    public bool TryWalkToPlace(string npcId, string placeId)
    {
        if (!_agentsById.TryGetValue(npcId, out var agent))
            return false;
        var npc = agent.Entity;
        if (npc.IsDead || !npc.Places.TryGetValue(placeId, out var place))
            return false;
        agent.Brain.ClearRoute();
        agent.Brain.ManualWalkPlaceId = placeId;
        agent.Brain.CommuteTargetPlaceId = placeId;
        agent.Brain.CommuteTargetMapId = place.MapId;
        agent.Brain.CommuteTargetX = place.X;
        agent.Brain.CommuteTargetY = place.Y;
        npc.SchedulePlaceId = placeId;
        npc.NeedsRepath = true;
        return true;
    }

    /// <summary>Console helper: force an NPC into alert/panic toward a point.</summary>
    public bool ForceAlert(string npcId, int playerId, float threatX, float threatY, string mapId)
    {
        if (!_agentsById.TryGetValue(npcId, out var agent) || agent.Entity.IsDead)
            return false;
        PerceptionSystem.NotifyDirectHit(agent, playerId, threatX, threatY, mapId, _social, _rng, _barkPacer);
        return true;
    }

    /// <summary>Console helper: clear alertness/memory for all NPCs immediately.</summary>
    public void CalmAll()
    {
        _reservations.Clear();
        _queuedStimuli.Clear();
        _contagionNext.Clear();
        _barkPacer.Clear();
        foreach (var agent in _agents)
        {
            if (!agent.Entity.IsDead)
                PerceptionSystem.CalmDownTo(agent, AlertState.Unaware);
        }
    }

    public void AlertNearbyOnMap(
        string mapId,
        float worldX,
        float worldY,
        float radius = NpcPanic.AlertRadius,
        int sourcePlayerId = 0,
        WorldStimulusKind kind = WorldStimulusKind.Gunshot)
    {
        // Queue a proper sensory stimulus AND immediately alert close witnesses for instant responsiveness
        PushStimulus(new WorldStimulus(kind, mapId, worldX, worldY, radius, SourcePlayerId: sourcePlayerId));
        var r2 = radius * radius;
        foreach (var agent in _agents)
        {
            var npc = agent.Entity;
            if (npc.IsDead || npc.Panic == PanicKind.Ignore ||
                !string.Equals(npc.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = cx - worldX;
            var dy = cy - worldY;
            if (dx * dx + dy * dy <= r2)
            {
                var rec = agent.Brain.GetOrCreateThreat(sourcePlayerId);
                rec.LastSeenMapId = mapId;
                rec.LastSeenX = worldX;
                rec.LastSeenY = worldY;
                rec.TimeSinceSeen = 0f;
                rec.ThreatScore = MathF.Max(rec.ThreatScore, 0.9f);
                agent.Brain.Alert = AlertState.Alerted;
                agent.Brain.AlertTimer = PerceptionSystem.MaxAlertFor(agent);
                agent.Brain.PrimaryThreatPlayerId = sourcePlayerId;
                npc.Alerted = true;
                npc.Mode = NpcMode.Panic;
                npc.CalmTimer = 0f;
                npc.NeedsRepath = true;
            }
        }
    }

    /// <summary>
    /// Revives and resets every non-dynamic NPC currently on or homed in <paramref name="mapId"/> back to full
    /// health, calm state, and scheduled/home position, and removes any dead dynamic NPCs left on that map.
    /// Returns the number of persistent NPCs reset.
    /// </summary>
    /// <summary>Brings a dead person back on their schedule, healed (the story let go of them: Morrie, cloned).</summary>
    public bool ReviveNpc(string npcId, float hour, Story.IStoryState? story = null)
    {
        if (!_agentsById.TryGetValue(npcId, out var agent) || !agent.Entity.IsDead)
            return false;
        RespawnCastNpc(agent, hour, story, "story-revive");
        return true;
    }

    /// <summary>
    /// The story says this person lies dead at a tile (a save loaded after the scene, a respawn that must not
    /// happen): put the body there, dead, missing <paramref name="severed"/>. Fully fallen, no animation.
    /// </summary>
    public bool LayDead(string npcId, string mapId, float tileX, float tileY, Combat.DismemberedParts severed)
    {
        if (!_agentsById.TryGetValue(npcId, out var agent))
            return false;
        var npc = agent.Entity;
        if (!npc.IsDead)
        {
            var ts = _mapLookup(mapId)?.TileSize ?? 16;
            ReleasePoi(agent);
            NpcMover.ClearPath(npc);
            npc.MapId = mapId;
            npc.X = tileX * ts + (ts - Entities.Npc.BodyWidth) / 2f;
            npc.Y = tileY * ts + (ts - Entities.Npc.BodyHeight) / 2f;
            npc.InBed = false;
            npc.IsMoving = false;
            npc.Alerted = false;
            npc.Health.Damage(npc.Health.Max);
            npc.BodyDamage.TimeSinceDeath = 30f;
        }

        foreach (var part in new[]
                 {
                     Combat.DismemberedParts.Head, Combat.DismemberedParts.LeftArm, Combat.DismemberedParts.RightArm,
                     Combat.DismemberedParts.LeftLeg, Combat.DismemberedParts.RightLeg, Combat.DismemberedParts.TorsoShredded
                 })
        {
            if ((severed & part) != 0 && (npc.BodyDamage.Severed & part) == 0)
                npc.BodyDamage.Sever(part);
        }

        _castRespawnTimers.Remove(npc.Id);
        return true;
    }

    public int ResetMapNpcs(string mapId, float hour, Story.IStoryState? story = null)
    {
        if (string.IsNullOrWhiteSpace(mapId))
            return 0;

        // Clear any dead dynamic corpses (e.g. previous militia or encounter bodies) left in the building.
        var deadDynamic = _npcs
            .Where(n => n.IsDynamic && n.IsDead && string.Equals(n.MapId, mapId, StringComparison.OrdinalIgnoreCase))
            .Select(n => n.Id)
            .ToList();
        foreach (var id in deadDynamic)
            RemoveDynamicNpc(id);

        var count = 0;
        for (var i = 0; i < _agents.Count; i++)
        {
            var agent = _agents[i];
            var npc = agent.Entity;
            if (npc.IsDynamic)
                continue;
            var onMap = string.Equals(npc.MapId, mapId, StringComparison.OrdinalIgnoreCase);
            var homedHere = string.Equals(npc.HomeMapId, mapId, StringComparison.OrdinalIgnoreCase);
            if (!onMap && !homedHere)
                continue;
            RespawnCastNpc(agent, hour, story, "map-reset");
            count++;
        }

        return count;
    }

    private void RespawnCastNpc(NpcAgent agent, float hour, Story.IStoryState? story, string reason = "respawned")
    {
        var npc = agent.Entity;
        _castRespawnTimers.Remove(npc.Id);
        npc.Health.ReviveFull();
        npc.Alerted = false;
        npc.CalmTimer = 0f;
        npc.FightCooldown = 0f;
        npc.InBed = false;
        npc.IsMoving = false;
        npc.WeaponHolstered = false;
        npc.AimTargetX = null;
        npc.AimTargetY = null;
        npc.Mode = NpcMode.Schedule;
        NpcMover.ClearPath(npc);
        agent.Brain.ResetTransientMemory();
        agent.Brain.MagShotsLeft = agent.Combat.BurstMagSize;
        agent.Brain.ActiveGoal = NpcGoalKind.Idle;
        agent.Brain.DebugReason = reason;

        for (var i = 0; i < _agents.Count; i++)
        {
            var b = _agents[i].Brain;
            b.SeenCorpseIds.Remove(npc.Id);
            if (string.Equals(b.ReactingCorpseId, npc.Id, StringComparison.OrdinalIgnoreCase))
                b.ReactingCorpseId = null;
        }

        if (ScheduleResolver.TryResolve(npc.Schedule, hour, out var block, story) &&
            npc.Places.TryGetValue(block.PlaceId, out var place))
        {
            npc.SchedulePlaceId = block.PlaceId;
            npc.Activity = block.Activity;
            var map = _mapLookup(place.MapId);
            CommutePlanner.SnapToPlace(agent, place, map, _navCache);
            if (block.Facing is { } bf)
                npc.Facing = bf;
            agent.Brain.DesiredIdleFacing = block.Facing ?? place.Facing;
            agent.Brain.CommuteTargetPlaceId = block.PlaceId;
            agent.Brain.CommuteTargetMapId = place.MapId;
            agent.Brain.CommuteTargetX = place.X;
            agent.Brain.CommuteTargetY = place.Y;
        }
        else
        {
            var home = new NpcPlace(npc.HomeMapId, npc.HomeTileX, npc.HomeTileY);
            CommutePlanner.SnapToPlace(agent, home, _mapLookup(npc.HomeMapId), _navCache);
        }
    }
}
