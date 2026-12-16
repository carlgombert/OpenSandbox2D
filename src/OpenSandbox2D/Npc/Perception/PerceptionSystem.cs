using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Evaluates NPC senses (vision cone, peripheral awareness, aimed-weapon detection, corpse discovery,
/// gunfire/ricochet hearing, and bounded panic contagion) and updates fast-decaying per-player threat
/// memory on <see cref="NpcBlackboard"/>. Pure C#.
/// </summary>
public static class PerceptionSystem
{
    public const float SuspiciousDuration = 5.0f;
    public const float DefensiveSearchDuration = 10.0f;
    public const float AggressiveSearchDuration = 16.0f;
    public const float SearchDuration = DefensiveSearchDuration;
    public const float CautiousDuration = 9.0f;
    public const float PanicCalmSeconds = 18.0f;
    public const float AggressiveCalmSeconds = 28.0f;
    public const float MaxAlertWithoutRefresh = 32.0f;
    public const float AggressiveMaxAlert = 48.0f;
    public const float AimTriggerSeconds = 0.28f;
    public const float AimEscalateSeconds = 1.45f;
    public const float AimEscalateRange = 84f;
    public const float CorpseSightRange = 110f;
    public const int MaxContagionDepth = 2;

    public static void Update(
        NpcAgent agent,
        in WorldPerceptionFrame frame,
        float dt,
        NavGrid? nav,
        IReadOnlyList<Entities.Npc>? peersOnMap,
        IReadOnlyList<Entities.Npc>? allNpcsOnMap,
        List<WorldStimulus> nextFrameContagion,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer = null)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var prof = agent.Perception;

        if (npc.IsDead)
            return;

        // Tick presentation & cooldown timers
        brain.BarkCooldown = MathF.Max(0f, brain.BarkCooldown - dt);
        brain.PanicShoutCooldown = MathF.Max(0f, brain.PanicShoutCooldown - dt);
        brain.StoicFlinchTimer = MathF.Max(0f, brain.StoicFlinchTimer - dt);
        brain.SuppressionTimer = MathF.Max(0f, brain.SuppressionTimer - dt);
        if (brain.PenaltyTimer > 0f)
        {
            brain.PenaltyTimer = MathF.Max(0f, brain.PenaltyTimer - dt);
            if (brain.PenaltyTimer <= 0f)
                brain.PenalizedTile = null;
        }

        if (brain.ActiveBark is not null)
        {
            brain.ActiveBark.Remaining -= dt;
            if (brain.ActiveBark.Remaining <= 0f)
                brain.ActiveBark = null;
        }

        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;

        // 1. Decay existing player threat memories (aggressive fighters hold grudges much longer)
        DecayThreats(agent, dt);

        // 2. Process discrete stimuli on this map (gunshots, hits, kills, ricochets, panic contagion)
        ProcessStimuli(agent, in frame, cx, cy, nav, social, rng, barkPacer);

        // 3. Evaluate visual perception of players on this map (LOS, aim-at-me, re-acquiring threats)
        var anyAimedAtMe = false;
        if (nav is not null)
        {
            var isOutdoor = !npc.MapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
            var nightFactor = isOutdoor ? (0.72f + 0.28f * frame.Daylight) : 1.0f;
            var alertBonus = brain.Alert is AlertState.Alerted or AlertState.Searching or AlertState.Cautious
                ? (agent.Combat.Style == CombatStyle.Aggressive ? 1.38f : 1.2f)
                : 1.0f;
            var sightRange = prof.SightRange * nightFactor * alertBonus;
            var fovHalfRad = (prof.SightFovDegrees * (brain.Alert >= AlertState.Suspicious ? 1.25f : 1.0f)) * 0.5f * MathF.PI / 180f;

            for (var i = 0; i < frame.Players.Count; i++)
            {
                var p = frame.Players[i];
                if (!string.Equals(p.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
                    continue;

                var px = p.X + Player.BodyWidth * 0.5f;
                var py = p.Y + Player.BodyHeight * 0.5f;
                var dx = px - cx;
                var dy = py - cy;
                var dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > sightRange)
                    continue;

                var inPeripheral = dist <= prof.PeripheralRange;
                var inCone = inPeripheral || IsInsideFacingCone(npc.Facing, dx, dy, fovHalfRad);
                var hasExistingThreat = brain.Threats.ContainsKey(p.PlayerId);
                if (!inCone && !hasExistingThreat)
                    continue;

                if (!nav.HasClearSight(cx, cy, px, py))
                    continue;

                // Update existing tracked threat when visible
                if (brain.Threats.TryGetValue(p.PlayerId, out var rec))
                {
                    rec.LastSeenMapId = p.MapId;
                    rec.LastSeenX = px;
                    rec.LastSeenY = py;
                    rec.LastSeenVelX = p.VelocityX;
                    rec.LastSeenVelY = p.VelocityY;
                    rec.TimeSinceSeen = 0f;
                    rec.HasDirectLos = true;

                    // Refresh alert slightly only if the player is still visibly hostile/close with weapon drawn
                    if (p.GunDrawn && dist <= sightRange * 0.9f && rec.ThreatScore >= 0.45f)
                        rec.ThreatScore = MathF.Min(1f, rec.ThreatScore + dt * 0.22f);
                }

                // Weapon aiming detection: ONLY when GunDrawn AND aimed directly at this NPC!
                if (p.GunDrawn && dist <= prof.AimReactRange && IsAimedAt(p, px, py, cx, cy, prof.AimConeDegrees))
                {
                    anyAimedAtMe = true;
                    brain.AimExposureSeconds += dt;
                    if (brain.AimExposureSeconds >= AimTriggerSeconds)
                    {
                        HandleAimedAt(agent, p, px, py, dist, frame.Players, social, rng, barkPacer);
                    }
                }
                else if (p.GunDrawn &&
                         !isOutdoor &&
                         dist <= 96f &&
                         inCone &&
                         brain.Alert == AlertState.Unaware &&
                         brain.GreetingCooldown <= 0f &&
                         !npc.IsDynamic)
                {
                    // Ambient uneasiness when a player walks around indoors with a drawn firearm (without false-alerting)
                    brain.WatchOverrideTimer = MathF.Max(brain.WatchOverrideTimer, 2.2f);
                    brain.GreetingCooldown = 16f;
                    NpcPanic.FaceToward(npc, px, py);
                    TrySpeak(agent, social, "gun_indoors", BarkKind.Ambient, rng, frame.Players, barkPacer);
                }
            }

            // 4. Corpse discovery (once per corpse id)
            if (allNpcsOnMap is not null && brain.Alert != AlertState.Alerted)
            {
                CheckCorpses(agent, allNpcsOnMap, cx, cy, nav, sightRange, fovHalfRad, frame.Players, social, rng, barkPacer);
            }

            // 5. Visual panic contagion: seeing a panicked neighbor bolt right past you
            if (peersOnMap is not null && brain.Alert == AlertState.Unaware && npc.Panic != PanicKind.Ignore)
            {
                CheckVisiblePanickedPeers(agent, peersOnMap, cx, cy, nav);
            }
        }

        if (!anyAimedAtMe)
            brain.AimExposureSeconds = MathF.Max(0f, brain.AimExposureSeconds - dt * 2.5f);

        // 6. Select primary threat & advance AlertState transitions with fast decay
        UpdateAlertStateMachine(agent, in frame, cx, cy, dt, nextFrameContagion, social, rng);
    }

    private static void DecayThreats(NpcAgent agent, float dt)
    {
        var brain = agent.Brain;
        var aggressive = agent.Combat.Style == CombatStyle.Aggressive;
        var losDecay = aggressive ? 0.018f : 0.032f;
        var unseenDecay = aggressive ? 0.032f : 0.052f;

        List<int>? expired = null;
        foreach (var (pid, rec) in brain.Threats)
        {
            rec.TimeSinceSeen += dt;
            var decayRate = rec.HasDirectLos ? losDecay : unseenDecay;
            rec.HasDirectLos = false;
            rec.ThreatScore = MathF.Max(0f, rec.ThreatScore - decayRate * dt);
            if (rec.ThreatScore <= 0.01f && rec.TimeSinceSeen >= 4.0f)
            {
                expired ??= new List<int>(2);
                expired.Add(pid);
            }
        }

        if (expired is not null)
        {
            for (var i = 0; i < expired.Count; i++)
            {
                brain.Threats.Remove(expired[i]);
                if (brain.PrimaryThreatPlayerId == expired[i])
                    brain.PrimaryThreatPlayerId = null;
            }
        }
    }

    private static void ProcessStimuli(
        NpcAgent agent,
        in WorldPerceptionFrame frame,
        float cx,
        float cy,
        NavGrid? nav,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var hearScale = agent.Perception.HearingScale;

        for (var i = 0; i < frame.Stimuli.Count; i++)
        {
            var s = frame.Stimuli[i];
            if (!string.Equals(s.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(s.SourceNpcId, npc.Id, StringComparison.OrdinalIgnoreCase))
                continue;

            var dx = s.X - cx;
            var dy = s.Y - cy;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            var effectiveRadius = s.Radius * hearScale;
            if (dist > effectiveRadius)
                continue;

            switch (s.Kind)
            {
                case WorldStimulusKind.NpcDamaged when string.Equals(s.SourceNpcId, npc.Id, StringComparison.OrdinalIgnoreCase):
                case WorldStimulusKind.NpcDamaged when dist < 12f:
                    // Directly hit (also handled via ExplicitDirectHit when SourceNpcId == npc.Id below)
                    break;
            }

            if (s.Kind == WorldStimulusKind.Gunshot)
            {
                var closeOrVisible = dist <= effectiveRadius * 0.55f ||
                                     (nav is not null && nav.HasClearSight(cx, cy, s.X, s.Y));
                if (npc.Panic == PanicKind.Ignore)
                {
                    if (closeOrVisible)
                    {
                        brain.StoicFlinchTimer = MathF.Max(brain.StoicFlinchTimer, 1.8f);
                        brain.HasInvestigateTarget = true;
                        brain.InvestigateMapId = s.MapId;
                        brain.InvestigateX = s.X;
                        brain.InvestigateY = s.Y;
                        brain.InvestigateTimer = 2.0f;
                        TrySpeak(agent, social, "stoicShot", BarkKind.Alert, rng, frame.Players, barkPacer);
                    }

                    continue;
                }

                if (s.SourcePlayerId >= 0)
                {
                    var rec = brain.GetOrCreateThreat(s.SourcePlayerId);
                    rec.LastSeenMapId = s.MapId;
                    rec.LastSeenX = s.X;
                    rec.LastSeenY = s.Y;
                    rec.TimeSinceSeen = 0f;
                    rec.HasDirectLos = nav is not null && nav.HasClearSight(cx, cy, s.X, s.Y);
                    if (closeOrVisible)
                    {
                        rec.ThreatScore = MathF.Max(rec.ThreatScore, 0.92f);
                        if (rec.HighestReason < ThreatReason.HeardShot)
                            rec.HighestReason = ThreatReason.HeardShot;
                        RaiseAlert(agent, s.SourcePlayerId, social, rng, frame.Players, barkPacer);
                    }
                    else
                    {
                        rec.ThreatScore = MathF.Max(rec.ThreatScore, 0.45f);
                        RaiseSuspicious(agent, s.MapId, s.X, s.Y, social, rng, frame.Players, barkPacer);
                    }
                }
                else
                {
                    RaiseSuspicious(agent, s.MapId, s.X, s.Y, social, rng, frame.Players, barkPacer);
                }
            }
            else if (s.Kind == WorldStimulusKind.BulletNearMiss)
            {
                if (npc.Panic == PanicKind.Ignore)
                {
                    brain.StoicFlinchTimer = 2.0f;
                    brain.HasInvestigateTarget = true;
                    brain.InvestigateMapId = s.MapId;
                    brain.InvestigateX = s.X;
                    brain.InvestigateY = s.Y;
                    brain.InvestigateTimer = 2.0f;
                    TrySpeak(agent, social, "stoicShot", BarkKind.Alert, rng, frame.Players, barkPacer);
                }
                else if (s.SourcePlayerId >= 0)
                {
                    var rec = brain.GetOrCreateThreat(s.SourcePlayerId);
                    rec.LastSeenMapId = s.MapId;
                    rec.LastSeenX = s.X;
                    rec.LastSeenY = s.Y;
                    rec.TimeSinceSeen = 0f;
                    rec.ThreatScore = 1f;
                    rec.HighestReason = ThreatReason.ShotAtMe;
                    if (npc.Panic == PanicKind.Fight)
                        brain.SuppressionTimer = MathF.Max(brain.SuppressionTimer,
                            agent.Combat.Style == CombatStyle.Defensive ? 1.5f : 0.85f);
                    RaiseAlert(agent, s.SourcePlayerId, social, rng, frame.Players, barkPacer);
                }
            }
            else if (s.Kind is WorldStimulusKind.NpcDamaged or WorldStimulusKind.NpcKilled)
            {
                if (npc.Panic == PanicKind.Ignore)
                {
                    brain.StoicFlinchTimer = 1.6f;
                    continue;
                }

                var saw = dist <= 64f || (nav is not null && nav.HasClearSight(cx, cy, s.X, s.Y));
                if (!saw)
                {
                    RaiseSuspicious(agent, s.MapId, s.X, s.Y, social, rng, frame.Players, barkPacer);
                    continue;
                }

                if (s.SourcePlayerId >= 0)
                {
                    var rec = brain.GetOrCreateThreat(s.SourcePlayerId);
                    rec.LastSeenMapId = s.MapId;
                    rec.LastSeenX = s.X;
                    rec.LastSeenY = s.Y;
                    rec.TimeSinceSeen = 0f;
                    rec.ThreatScore = 1f;
                    rec.HighestReason = ThreatReason.WitnessedViolence;
                    RaiseAlert(agent, s.SourcePlayerId, social, rng, frame.Players, barkPacer);
                }
            }
            else if (s.Kind == WorldStimulusKind.DoorUsed)
            {
                if (brain.Alert is AlertState.Searching or AlertState.Cautious && npc.Panic == PanicKind.Fight)
                {
                    // Searching or cautious guard/officer hears a nearby door open and pivots toward it!
                    if (s.SourcePlayerId >= 0 && brain.Threats.TryGetValue(s.SourcePlayerId, out var trec))
                    {
                        trec.LastSeenMapId = s.MapId;
                        trec.LastSeenX = s.X;
                        trec.LastSeenY = s.Y;
                        trec.TimeSinceSeen = 0f;
                        brain.SearchExtrapolated = false;
                        brain.SearchTimer = MathF.Max(brain.SearchTimer, 6.0f);
                        npc.NeedsRepath = true;
                    }
                    else
                    {
                        RaiseSuspicious(agent, s.MapId, s.X, s.Y, social, rng, frame.Players, barkPacer);
                    }
                }
                else if (brain.Alert == AlertState.Unaware &&
                         brain.BusyWithPlayerId is null &&
                         brain.GreetingCooldown <= 0f &&
                         npc.Activity == NpcActivity.Work &&
                         npc.MapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase))
                {
                    // Shopkeeper / clerk / bartender glances toward the entrance and greets arriving customer
                    NpcPanic.FaceToward(npc, s.X, s.Y);
                    brain.WatchOverrideTimer = MathF.Max(brain.WatchOverrideTimer, 2.4f);
                    brain.GreetingCooldown = 18f;
                    TrySpeak(agent, social, "door_welcome", BarkKind.Ambient, rng, frame.Players, barkPacer);
                }
            }
            else if (s.Kind == WorldStimulusKind.PanicShout && s.ContagionDepth < MaxContagionDepth)
            {
                if (npc.Panic == PanicKind.Ignore || brain.Alert == AlertState.Alerted)
                    continue;

                if (s.SourcePlayerId >= 0)
                {
                    var rec = brain.GetOrCreateThreat(s.SourcePlayerId);
                    rec.LastSeenMapId = s.MapId;
                    rec.LastSeenX = s.X;
                    rec.LastSeenY = s.Y;
                    rec.TimeSinceSeen = 0.5f;
                    if (npc.Panic == PanicKind.Flee && dist <= effectiveRadius * 0.75f)
                    {
                        rec.ThreatScore = MathF.Max(rec.ThreatScore, 0.78f);
                        if (rec.HighestReason < ThreatReason.PanicContagion)
                            rec.HighestReason = ThreatReason.PanicContagion;
                        RaiseAlert(agent, s.SourcePlayerId, social, rng, frame.Players, barkPacer);
                    }
                    else
                    {
                        rec.ThreatScore = MathF.Max(rec.ThreatScore, 0.4f);
                        RaiseSuspicious(agent, s.MapId, s.X, s.Y, social, rng, frame.Players, barkPacer);
                    }
                }
            }
        }
    }

    /// <summary>Called directly when this specific NPC is struck by a bullet.</summary>
    public static void NotifyDirectHit(
        NpcAgent agent,
        int attackerPlayerId,
        float threatX,
        float threatY,
        string mapId,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer = null)
    {
        if (agent.Entity.IsDead)
            return;
        var brain = agent.Brain;
        if (agent.Entity.Panic == PanicKind.Ignore)
        {
            brain.StoicFlinchTimer = 2.0f;
            TrySpeak(agent, social, "stoicHit", BarkKind.Alert, rng, null, barkPacer);
            return;
        }

        if (attackerPlayerId >= 0)
        {
            var rec = brain.GetOrCreateThreat(attackerPlayerId);
            rec.LastSeenMapId = mapId;
            rec.LastSeenX = threatX;
            rec.LastSeenY = threatY;
            rec.TimeSinceSeen = 0f;
            rec.HasDirectLos = true;
            rec.ThreatScore = 1f;
            rec.HighestReason = ThreatReason.HitMe;
            if (agent.Entity.Panic == PanicKind.Fight)
            {
                var lowHp = agent.Entity.Health.Max > 0 &&
                            (float)agent.Entity.Health.Current / agent.Entity.Health.Max <= 0.65f;
                if (agent.Combat.Style == CombatStyle.Defensive || lowHp)
                    brain.SuppressionTimer = MathF.Max(brain.SuppressionTimer, 1.25f);
            }
            RaiseAlert(agent, attackerPlayerId, social, rng, null, barkPacer);
        }
    }

    private static void HandleAimedAt(
        NpcAgent agent,
        in PlayerObservation p,
        float px,
        float py,
        float dist,
        IReadOnlyList<PlayerObservation>? players,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;

        if (npc.Panic == PanicKind.Ignore)
        {
            brain.StoicFlinchTimer = MathF.Max(brain.StoicFlinchTimer, 1.5f);
            brain.HasInvestigateTarget = true;
            brain.InvestigateMapId = p.MapId;
            brain.InvestigateX = px;
            brain.InvestigateY = py;
            brain.InvestigateTimer = 1.5f;
            TrySpeak(agent, social, "aimedAt", BarkKind.Suspicious, rng, players, barkPacer);
            return;
        }

        var rec = brain.GetOrCreateThreat(p.PlayerId);
        rec.LastSeenMapId = p.MapId;
        rec.LastSeenX = px;
        rec.LastSeenY = py;
        rec.LastSeenVelX = p.VelocityX;
        rec.LastSeenVelY = p.VelocityY;
        rec.TimeSinceSeen = 0f;
        rec.HasDirectLos = true;
        if (rec.HighestReason < ThreatReason.AimedAt)
            rec.HighestReason = ThreatReason.AimedAt;

        var escalate = brain.AimExposureSeconds >= AimEscalateSeconds && dist <= AimEscalateRange;
        if (escalate && (agent.Combat.Style == CombatStyle.Coward || agent.Combat.Style == CombatStyle.Aggressive))
        {
            rec.ThreatScore = MathF.Max(rec.ThreatScore, 0.85f);
            RaiseAlert(agent, p.PlayerId, social, rng, players, barkPacer);
            return;
        }

        rec.ThreatScore = MathF.Max(rec.ThreatScore, 0.45f);
        if (brain.Alert == AlertState.Unaware || brain.Alert == AlertState.Cautious)
        {
            brain.Alert = AlertState.Suspicious;
            brain.SuspiciousTimer = SuspiciousDuration;
            brain.PrimaryThreatPlayerId = p.PlayerId;
            brain.HasInvestigateTarget = true;
            brain.InvestigateMapId = p.MapId;
            brain.InvestigateX = px;
            brain.InvestigateY = py;
            brain.InvestigateTimer = SuspiciousDuration;
            TrySpeak(agent, social, "aimedAt", BarkKind.Suspicious, rng, players, barkPacer);
        }
        else if (brain.Alert == AlertState.Suspicious)
        {
            brain.SuspiciousTimer = MathF.Max(brain.SuspiciousTimer, 2.2f);
            brain.InvestigateX = px;
            brain.InvestigateY = py;
        }
    }

    private static void CheckCorpses(
        NpcAgent agent,
        IReadOnlyList<Entities.Npc> allNpcsOnMap,
        float cx,
        float cy,
        NavGrid nav,
        float sightRange,
        float fovHalfRad,
        IReadOnlyList<PlayerObservation>? players,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var range = MathF.Min(sightRange, CorpseSightRange);

        for (var i = 0; i < allNpcsOnMap.Count; i++)
        {
            var other = allNpcsOnMap[i];
            if (!other.IsDead || ReferenceEquals(other, npc))
                continue;
            if (brain.SeenCorpseIds.Contains(other.Id))
                continue;

            var ox = other.X + Entities.Npc.BodyWidth * 0.5f;
            var oy = other.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = ox - cx;
            var dy = oy - cy;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist > range)
                continue;
            if (dist > agent.Perception.PeripheralRange && !IsInsideFacingCone(npc.Facing, dx, dy, fovHalfRad))
                continue;
            if (!nav.HasClearSight(cx, cy, ox, oy))
                continue;

            brain.SeenCorpseIds.Add(other.Id);
            brain.ReactingCorpseId = other.Id;
            brain.ReportedCorpseToPolice = false;
            brain.HasInvestigateTarget = true;
            brain.InvestigateMapId = npc.MapId;
            brain.InvestigateX = ox;
            brain.InvestigateY = oy;
            brain.InvestigateTimer = 3.0f;

            if (npc.Panic != PanicKind.Ignore && brain.Alert == AlertState.Unaware)
            {
                brain.Alert = AlertState.Suspicious;
                brain.SuspiciousTimer = SuspiciousDuration;
            }

            TrySpeak(agent, social, "corpse", BarkKind.Alert, rng, players, barkPacer);
            break;
        }
    }

    private static void CheckVisiblePanickedPeers(
        NpcAgent agent,
        IReadOnlyList<Entities.Npc> peersOnMap,
        float cx,
        float cy,
        NavGrid nav)
    {
        var npc = agent.Entity;
        for (var i = 0; i < peersOnMap.Count; i++)
        {
            var peer = peersOnMap[i];
            if (ReferenceEquals(peer, npc) || peer.IsDead || peer.Mode != NpcMode.Panic)
                continue;

            var ox = peer.X + Entities.Npc.BodyWidth * 0.5f;
            var oy = peer.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = ox - cx;
            var dy = oy - cy;
            if (dx * dx + dy * dy > 72f * 72f)
                continue;
            if (!nav.HasClearSight(cx, cy, ox, oy))
                continue;

            agent.Brain.Alert = AlertState.Suspicious;
            agent.Brain.SuspiciousTimer = 2.8f;
            agent.Brain.HasInvestigateTarget = true;
            agent.Brain.InvestigateMapId = npc.MapId;
            agent.Brain.InvestigateX = ox;
            agent.Brain.InvestigateY = oy;
            agent.Brain.InvestigateTimer = 2.5f;
            break;
        }
    }

    private static void UpdateAlertStateMachine(
        NpcAgent agent,
        in WorldPerceptionFrame frame,
        float cx,
        float cy,
        float dt,
        List<WorldStimulus> nextFrameContagion,
        SocialCatalog? social,
        Random rng)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;

        // Reconcile manual external Alerted flag (e.g. unit tests or console commands) without overriding Searching
        if (npc.Alerted && npc.Panic != PanicKind.Ignore &&
            brain.Alert is AlertState.Unaware or AlertState.Suspicious or AlertState.Cautious)
        {
            brain.Alert = AlertState.Alerted;
            brain.AlertTimer = MaxAlertWithoutRefresh * 0.65f;
            if (brain.PrimaryThreatPlayerId is null && frame.Players.Count > 0)
            {
                var p0 = frame.Players[0];
                if (string.Equals(p0.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
                {
                    var rec = brain.GetOrCreateThreat(p0.PlayerId);
                    rec.LastSeenMapId = p0.MapId;
                    rec.LastSeenX = p0.X + Player.BodyWidth * 0.5f;
                    rec.LastSeenY = p0.Y + Player.BodyHeight * 0.5f;
                    rec.TimeSinceSeen = 0f;
                    rec.HasDirectLos = true;
                    rec.ThreatScore = 0.9f;
                    brain.PrimaryThreatPlayerId = p0.PlayerId;
                }
            }
        }

        // Pick highest-scoring active threat
        ThreatRecord? best = null;
        foreach (var rec in brain.Threats.Values)
        {
            if (best is null || rec.ThreatScore > best.ThreatScore)
                best = rec;
        }
        brain.PrimaryThreatPlayerId = best?.PlayerId;

        if (brain.HasInvestigateTarget)
        {
            brain.InvestigateTimer -= dt;
            if (brain.InvestigateTimer <= 0f)
            {
                brain.HasInvestigateTarget = false;
                brain.ReactingCorpseId = null;
            }
        }

        switch (brain.Alert)
        {
            case AlertState.Alerted:
            {
                var sameMapThreat = best is not null &&
                                    string.Equals(best.LastSeenMapId, npc.MapId, StringComparison.OrdinalIgnoreCase);
                var distToThreat = sameMapThreat
                    ? MathF.Sqrt((best!.LastSeenX - cx) * (best.LastSeenX - cx) + (best.LastSeenY - cy) * (best.LastSeenY - cy))
                    : float.MaxValue;
                brain.LastThreatDist = sameMapThreat ? distToThreat : -1f;
                brain.LastLosClear = sameMapThreat && best!.HasDirectLos;

                // Emit periodic bounded panic shout so immediate neighbors react
                if (npc.Panic == PanicKind.Flee && brain.PanicShoutCooldown <= 0f && sameMapThreat)
                {
                    brain.PanicShoutCooldown = 2.8f;
                    nextFrameContagion.Add(new WorldStimulus(
                        WorldStimulusKind.PanicShout,
                        npc.MapId,
                        best!.LastSeenX,
                        best.LastSeenY,
                        Radius: 88f,
                        SourcePlayerId: best.PlayerId,
                        SourceNpcId: npc.Id,
                        ContagionDepth: 1));
                }

                // Escaped safely indoors → stay sheltered until IndoorsHideTimer elapses unless threat follows inside
                if (brain.EscapedIndoors)
                {
                    if (sameMapThreat && best!.HasDirectLos)
                    {
                        // Threat followed them inside! Resume fleeing/cowering.
                        brain.EscapedIndoors = false;
                        brain.AlertTimer = MaxAlertWithoutRefresh;
                    }
                    else
                    {
                        brain.IndoorsHideTimer -= dt;
                        if (brain.IndoorsHideTimer <= 0f)
                            CalmDownTo(agent, AlertState.Cautious);
                        break;
                    }
                }

                // Fighter loses LOS → pursue LKP (aggressive fighters sweep much longer!)
                if (npc.Panic == PanicKind.Fight && (!sameMapThreat || !best!.HasDirectLos))
                {
                    if (best is null || !sameMapThreat || best.TimeSinceSeen > 1.0f)
                    {
                        var isAggro = agent.Combat.Style == CombatStyle.Aggressive;
                        brain.Alert = AlertState.Searching;
                        brain.SearchExtrapolated = false;
                        brain.SearchTimer = sameMapThreat
                            ? (isAggro ? AggressiveSearchDuration : DefensiveSearchDuration)
                            : (isAggro ? 5.0f : 2.5f);
                        brain.CombatPhase = CombatTacticPhase.AdvancingLkp;
                        break;
                    }
                }

                // Calm down gradually once the threat is far, unseen, or threat memory has decayed
                var calmLimit = agent.Combat.Style == CombatStyle.Aggressive ? AggressiveCalmSeconds : PanicCalmSeconds;
                var calmDown = !sameMapThreat || distToThreat > NpcBrain.CalmRadius || best!.ThreatScore < 0.2f;
                if (calmDown)
                    npc.CalmTimer += dt;
                else
                    npc.CalmTimer = MathF.Max(0f, npc.CalmTimer - dt * 0.35f);

                brain.AlertTimer -= dt;
                if (npc.CalmTimer >= calmLimit || brain.AlertTimer <= 0f || best is null)
                {
                    CalmDownTo(agent, AlertState.Cautious);
                }

                break;
            }

            case AlertState.Searching:
            {
                // Re-acquired target visually? Jump back into combat!
                if (best is not null &&
                    best.HasDirectLos &&
                    string.Equals(best.LastSeenMapId, npc.MapId, StringComparison.OrdinalIgnoreCase) &&
                    best.ThreatScore >= 0.3f)
                {
                    brain.Alert = AlertState.Alerted;
                    brain.AlertTimer = MaxAlertFor(agent);
                    brain.SearchExtrapolated = false;
                    npc.Alerted = true;
                    npc.CalmTimer = 0f;
                    break;
                }

                brain.SearchTimer -= dt;
                if (brain.SearchTimer <= 0f || best is null ||
                    !string.Equals(best.LastSeenMapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
                {
                    CalmDownTo(agent, AlertState.Cautious);
                }

                break;
            }

            case AlertState.Suspicious:
            {
                brain.SuspiciousTimer -= dt;
                if (brain.SuspiciousTimer <= 0f)
                {
                    brain.Alert = AlertState.Unaware;
                    brain.HasInvestigateTarget = false;
                    brain.ReactingCorpseId = null;
                }

                break;
            }

            case AlertState.Cautious:
            {
                brain.CautiousTimer -= dt;
                if (brain.CautiousTimer <= 0f)
                {
                    brain.Alert = AlertState.Unaware;
                    if (!npc.CanBeKilled && !npc.IsDead)
                        npc.Health.ReviveFull();
                }
                break;
            }
        }
    }

    private static void RaiseAlert(
        NpcAgent agent,
        int threatPlayerId,
        SocialCatalog? social,
        Random rng,
        IReadOnlyList<PlayerObservation>? players,
        BarkPacer? barkPacer)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var wasAlerted = brain.Alert == AlertState.Alerted;
        brain.Alert = AlertState.Alerted;
        brain.AlertTimer = MaxAlertFor(agent);
        brain.SearchExtrapolated = false;
        brain.PrimaryThreatPlayerId = threatPlayerId;
        brain.EscapedIndoors = false;
        brain.FleeingToDoor = false;
        npc.Alerted = true;
        npc.Mode = NpcMode.Panic;
        npc.CalmTimer = 0f;
        npc.NeedsRepath = true;

        if (!wasAlerted)
        {
            var tag = npc.Panic == PanicKind.Fight ? "combat" : "flee";
            var kind = npc.Panic == PanicKind.Fight ? BarkKind.Combat : BarkKind.Panic;
            TrySpeak(agent, social, tag, kind, rng, players, barkPacer);
        }
    }

    private static void RaiseSuspicious(
        NpcAgent agent,
        string mapId,
        float x,
        float y,
        SocialCatalog? social,
        Random rng,
        IReadOnlyList<PlayerObservation>? players,
        BarkPacer? barkPacer)
    {
        var brain = agent.Brain;
        if (brain.Alert is AlertState.Alerted or AlertState.Searching)
            return;

        var wasUnaware = brain.Alert == AlertState.Unaware;
        brain.Alert = AlertState.Suspicious;
        brain.SuspiciousTimer = SuspiciousDuration;
        brain.HasInvestigateTarget = true;
        brain.InvestigateMapId = mapId;
        brain.InvestigateX = x;
        brain.InvestigateY = y;
        brain.InvestigateTimer = SuspiciousDuration;
        if (wasUnaware)
            TrySpeak(agent, social, "suspicious", BarkKind.Suspicious, rng, players, barkPacer);
    }

    public static void CalmDownTo(NpcAgent agent, AlertState nextState)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        npc.Alerted = false;
        npc.CalmTimer = 0f;
        npc.Mode = NpcMode.Schedule;
        npc.NeedsRepath = true;
        NpcMover.ClearPath(npc);

        brain.Alert = nextState;
        brain.CautiousTimer = nextState == AlertState.Cautious ? CautiousDuration : 0f;
        brain.SearchExtrapolated = false;
        brain.CombatPhase = CombatTacticPhase.None;
        brain.TelegraphTimer = 0f;
        brain.SuppressionTimer = 0f;
        brain.CoverHoldTimer = 0f;
        brain.PeekWindowTimer = 0f;
        brain.BurstCountSinceCover = 0;
        brain.CoverTile = null;
        brain.PeekTile = null;
        brain.FleeingToDoor = false;
        brain.EscapedIndoors = false;
        brain.ClaimedTile = null;
        brain.HasInvestigateTarget = false;
        npc.AimTargetX = null;
        npc.AimTargetY = null;
    }

    public static float MaxAlertFor(NpcAgent agent) =>
        agent.Combat.Style == CombatStyle.Aggressive ? AggressiveMaxAlert : MaxAlertWithoutRefresh;

    public static bool IsInsideFacingCone(Facing facing, float dx, float dy, float halfAngleRad)
    {
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f)
            return true;
        var (fx, fy) = FacingVector(facing);
        var dot = (dx / len) * fx + (dy / len) * fy;
        return dot >= MathF.Cos(halfAngleRad);
    }

    /// <summary>True when a player's aim ray points tightly toward (targetX, targetY) within <paramref name="coneDegrees"/>.</summary>
    public static bool IsAimedAt(
        in PlayerObservation p,
        float playerCenterX,
        float playerCenterY,
        float targetX,
        float targetY,
        float coneDegrees)
    {
        var adx = p.AimX - playerCenterX;
        var ady = p.AimY - playerCenterY;
        var aLen = MathF.Sqrt(adx * adx + ady * ady);
        if (aLen < 1f)
            return false;

        var tdx = targetX - playerCenterX;
        var tdy = targetY - playerCenterY;
        var tLen = MathF.Sqrt(tdx * tdx + tdy * tdy);
        if (tLen < 1f)
            return true;

        var dot = (adx / aLen) * (tdx / tLen) + (ady / aLen) * (tdy / tLen);
        var halfRad = coneDegrees * 0.5f * MathF.PI / 180f;
        return dot >= MathF.Cos(halfRad);
    }

    public static (float X, float Y) FacingVector(Facing facing) => facing switch
    {
        Facing.North => (0f, -1f),
        Facing.South => (0f, 1f),
        Facing.East => (1f, 0f),
        Facing.West => (-1f, 0f),
        _ => (0f, 1f)
    };

    private static void TrySpeak(
        NpcAgent agent,
        SocialCatalog? social,
        string tag,
        BarkKind kind,
        Random rng,
        IReadOnlyList<PlayerObservation>? players,
        BarkPacer? barkPacer)
    {
        if (!agent.Brain.CanSpeak(kind))
            return;

        var npc = agent.Entity;
        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        if (barkPacer is not null && !barkPacer.CanSpeak(npc.MapId, cx, cy, players))
            return;

        var line = social?.PickBark(npc.Id, tag, rng);
        if (!string.IsNullOrWhiteSpace(line) && agent.Brain.SetBark(line, kind))
            barkPacer?.RecordBark(npc.MapId, cx, cy);
    }
}
