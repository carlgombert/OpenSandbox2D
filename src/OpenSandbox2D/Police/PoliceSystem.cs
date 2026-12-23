using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Police;

/// <summary>
/// Host-authoritative wanted-level and Militsiya (police) response simulation.
/// Pure C# (no MonoGame types), keyed by <c>PlayerId</c> so solo and LAN co-op share one path.
/// </summary>
public sealed class PoliceSystem
{
    private readonly PoliceConfig _config;
    private readonly Dictionary<int, WantedState> _states = new();
    private readonly List<PoliceUnit> _units = new();
    private readonly Dictionary<string, PoliceUnit> _unitsById = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<PoliceEvent> _events = new();
    private readonly Random _rng;
    private int _nextUnitSeq = 1;

    /// <summary>When false (Story mode, or disabled in Free Play), no crimes, witnesses, or officers run.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// (playerId, mapId) → true when nobody reports this player's crimes on that map right now (a story job that
    /// keeps the police out, like Leg Day in the rec). Such crimes are dropped and witnesses to them stand down.
    /// </summary>
    public Func<int, string, bool>? CrimesIgnored { get; set; }

    public PoliceConfig Config => _config;
    public IReadOnlyList<PoliceUnit> Units => _units;

    public PoliceSystem(PoliceConfig? config = null, int seed = 1991)
    {
        _config = config ?? PoliceConfig.Default();
        _rng = new Random(seed);
    }

    /// <summary>
    /// Enables or disables the police simulation. Disabling immediately clears all active warrants,
    /// witness call-ins, officer alerts, and dynamically dispatched militia units.
    /// </summary>
    public void SetEnabled(bool enabled, NpcWorld npcWorld)
    {
        Enabled = enabled;
        if (!enabled)
        {
            foreach (var playerId in _states.Keys.ToList())
                CalmExistingOfficersForPlayer(playerId, npcWorld);
            ResetAll(npcWorld);
        }
    }

    public WantedState GetState(int playerId)
    {
        if (!_states.TryGetValue(playerId, out var state))
        {
            state = new WantedState(playerId);
            _states[playerId] = state;
        }

        return state;
    }

    public bool IsWanted(int playerId) =>
        _states.TryGetValue(playerId, out var state) && state.IsWanted;

    public bool IsLawEnforcement(Entities.Npc npc) =>
        npc.IsPolice ||
        _unitsById.ContainsKey(npc.Id) ||
        _config.ExistingOfficers.Contains(npc.Id);

    public bool IsLawEnforcementId(string? npcId) =>
        !string.IsNullOrWhiteSpace(npcId) &&
        (_unitsById.ContainsKey(npcId) || _config.ExistingOfficers.Contains(npcId));

    public PoliceUnit? GetUnit(string npcId) =>
        _unitsById.TryGetValue(npcId, out var u) ? u : null;

    public IReadOnlyList<PoliceEvent> DrainEvents()
    {
        if (_events.Count == 0)
            return Array.Empty<PoliceEvent>();
        var copy = _events.ToList();
        _events.Clear();
        return copy;
    }

    /// <summary>
    /// Ingests a crime committed by <paramref name="playerId"/>. Applies immediately if witnessed/heard
    /// by law enforcement or while actively chased; otherwise starts a civilian witness call-in timer.
    /// </summary>
    public bool ReportCrime(
        int playerId,
        CrimeKind kind,
        string mapId,
        float x,
        float y,
        NpcWorld npcWorld,
        Func<string, TileMap?> mapLookup,
        bool forceDirect = false,
        string? victimNpcId = null)
    {
        if (!Enabled || kind == CrimeKind.None || _config.IsMapExempt(mapId) || CrimesIgnored?.Invoke(playerId, mapId) == true)
            return false;

        var state = GetState(playerId);
        if (kind == CrimeKind.PublicGunshot && state.GunshotHeatCooldown > 0f)
        {
            // Still alert nearby officers to the gunfire location even during heat rate-limit.
            if (state.IsWanted && HasNearbyOfficer(mapId, x, y, _config.Crimes.OfficerHearingRange, npcWorld))
            {
                state.LastKnownMapId = mapId;
                state.LastKnownX = x;
                state.LastKnownY = y;
                state.TimeSinceSpotted = 0f;
            }

            return false;
        }

        var map = mapLookup(mapId);
        var nav = map is not null ? npcWorld.NavCache.GetOrBuild(map) : null;

        var officerCrime = kind is CrimeKind.AssaultOfficer or CrimeKind.MurderOfficer or CrimeKind.ResistingArrest or CrimeKind.BrawlOfficer;
        var officerWitnessed = forceDirect || officerCrime ||
                               (state.IsWanted && state.Phase == WantedPhase.Active) ||
                               HasNearbyOfficer(mapId, x, y, _config.Crimes.OfficerHearingRange, npcWorld, nav);

        if (officerWitnessed)
        {
            ApplyReportedCrime(state, kind, mapId, x, y, npcWorld);
            return true;
        }

        // Only skip dead victims (a living assault victim can call the militia themselves!)
        var witness = FindWitness(mapId, x, y, kind, npcWorld, nav);
        if (witness is null)
            return false;

        if (kind == CrimeKind.PublicGunshot)
            state.GunshotHeatCooldown = _config.Crimes.GunshotHeatCooldown;

        var wb = witness.Brain;
        if (wb.WitnessReportTimer <= 0f)
        {
            wb.WitnessReportTimer = _config.Crimes.WitnessReportSeconds;
            wb.WitnessedCrimePlayerId = playerId;
            wb.WitnessedCrimeKind = kind;
            wb.WitnessedCrimeMapId = mapId;
            wb.WitnessedCrimeX = x;
            wb.WitnessedCrimeY = y;

            var line = _config.PickBark("witness", _rng);
            if (!string.IsNullOrWhiteSpace(line))
                wb.SetBark(line, BarkKind.Alert, duration: 2.4f, force: true);

            _events.Add(new PoliceEvent(
                PoliceEventKind.WitnessStarted,
                playerId,
                state.Stars,
                mapId,
                witness.Entity.X + Entities.Npc.BodyWidth * 0.5f,
                witness.Entity.Y + Entities.Npc.BodyHeight * 0.5f,
                NpcId: witness.Entity.Id,
                TextEn: kind.ToString()));
        }
        else
        {
            // Witness sees additional crimes: upgrade severity and speed up report.
            if (kind > wb.WitnessedCrimeKind)
                wb.WitnessedCrimeKind = kind;
            wb.WitnessedCrimeX = x;
            wb.WitnessedCrimeY = y;
            wb.WitnessReportTimer = MathF.Max(0.35f, wb.WitnessReportTimer - 0.65f);
        }

        return true;
    }

    /// <summary>Record that a player used a door so pursuing officers who saw them can breach after a delay.</summary>
    public void NotifyPlayerUsedDoor(
        int playerId,
        string fromMapId,
        int doorTileX,
        int doorTileY,
        string toMapId,
        int arriveTileX,
        int arriveTileY,
        NpcWorld npcWorld)
    {
        if (!Enabled)
            return;

        var state = GetState(playerId);
        if (!state.IsWanted)
            return;

        var sawEntry = state.AnyOfficerHasLos || state.TimeSinceSpotted <= _config.DoorSightMemorySeconds;
        state.LastDoorFromMap = fromMapId;
        state.LastDoorToMap = toMapId;
        state.LastDoorEntryTileX = doorTileX;
        state.LastDoorEntryTileY = doorTileY;
        state.LastDoorExitTileX = arriveTileX;
        state.LastDoorExitTileY = arriveTileY;
        state.DoorEntryWitnessed = sawEntry;
        state.DoorEntryAge = 0f;
        state.ArrestProgress = 0f;
        state.ArrestingOfficerId = null;

        // Immediately prune dead dynamic units left behind on old maps.
        PruneDeadOffMapUnits(toMapId, npcWorld);

        var tier = _config.TierFor(state.Stars);
        if (tier is null || !sawEntry || _config.IsMapExempt(toMapId))
            return;

        // Schedule up to 2 chasing officers on the old map to breach through the door!
        var canBreach = tier.FollowThroughDoors || (state.Stars == 1 && state.TimeSinceSpotted <= 1.2f);
        if (!canBreach)
            return;

        var queued = 0;
        var maxBreachers = Math.Min(state.Stars >= 4 ? 3 : 2, tier.MaxActiveOfficers);
        for (var i = 0; i < _units.Count && queued < maxBreachers; i++)
        {
            var u = _units[i];
            if (u.TargetPlayerId != playerId || u.StandingDown || u.HasPendingBreach)
                continue;
            var npc = npcWorld.Find(u.NpcId);
            if (npc is null || npc.IsDead || !string.Equals(npc.MapId, fromMapId, StringComparison.OrdinalIgnoreCase))
                continue;

            u.HasPendingBreach = true;
            u.BreachTargetMapId = toMapId;
            u.BreachSpawnX = arriveTileX;
            u.BreachSpawnY = arriveTileY;
            u.BreachDelay = _config.DoorBreachDelaySeconds + queued * 0.9f;
            queued++;
        }
    }

    /// <summary>Changing appearance in the wardrobe while unseen confuses the militia and trims heat.</summary>
    public bool NotifyAppearanceChanged(int playerId)
    {
        if (!Enabled)
            return false;

        var state = GetState(playerId);
        if (!state.IsWanted || state.Phase != WantedPhase.Evading || state.DisguiseUsedThisChase)
            return false;

        state.DisguiseUsedThisChase = true;
        if (state.Stars > 1)
        {
            var prevStars = state.Stars;
            state.Stars--;
            state.Heat = _config.ThresholdForStar(state.Stars);
            SyncTierDerived(state);
            _events.Add(new PoliceEvent(PoliceEventKind.StarDropped, playerId, state.Stars, state.LastKnownMapId));
            if (prevStars != state.Stars && state.Stars == 1 && state.OfficersDown == 0)
                state.LethalAuthorized = false;
        }

        state.EvadeRemaining *= (1f - _config.DisguiseEvadeReduction);
        _events.Add(new PoliceEvent(
            PoliceEventKind.DisguiseHelped,
            playerId,
            state.Stars,
            state.LastKnownMapId,
            TextEn: "New look · Militia confused"));
        return true;
    }

    /// <summary>Player voluntarily surrenders to a nearby officer to pay the fine and clear heat.</summary>
    public bool TrySurrender(int playerId, NpcWorld npcWorld, out int fine)
    {
        fine = 0;
        if (!Enabled)
            return false;

        var state = GetState(playerId);
        if (!state.IsWanted || !state.CanSurrender)
            return false;

        fine = state.CurrentFine;
        var stars = state.Stars;
        var mapId = state.LastKnownMapId;
        var x = state.LastKnownX;
        var y = state.LastKnownY;

        StandDownUnitsForPlayer(playerId, npcWorld);
        CalmExistingOfficersForPlayer(playerId, npcWorld);
        ClearWitnessesForPlayer(playerId, npcWorld);
        state.Clear();

        _events.Add(new PoliceEvent(
            PoliceEventKind.Surrendered,
            playerId,
            stars,
            mapId,
            x,
            y,
            Fine: fine,
            TextEn: "SURRENDERED"));
        return true;
    }

    /// <summary>Console/test helper: set a player's wanted level directly to <paramref name="stars"/> (0..5).</summary>
    public void SetWantedStars(
        int playerId,
        int stars,
        string mapId,
        float x,
        float y,
        NpcWorld npcWorld)
    {
        stars = Math.Clamp(stars, 0, PoliceConfig.MaxStars);
        if (!Enabled && stars > 0)
            return;
        var state = GetState(playerId);

        if (stars == 0)
        {
            ClearPlayer(playerId, npcWorld, removeUnitsImmediately: false);
            return;
        }

        var prevStars = state.Stars;
        state.Heat = _config.ThresholdForStar(stars);
        state.Stars = stars;
        state.Phase = WantedPhase.Active;
        state.LastKnownMapId = mapId;
        state.LastKnownX = x;
        state.LastKnownY = y;
        state.TimeSinceSpotted = 0f;
        state.AnyOfficerHasLos = true;
        SyncTierDerived(state);
        state.EvadeDuration = _config.TierFor(stars)?.SearchDurationSeconds ?? 20f;
        state.EvadeRemaining = state.EvadeDuration;
        if (stars >= 2)
            state.LethalAuthorized = true;
        else
            state.LethalAuthorized = false;

        state.StarFlashTimer = 1.6f;
        state.ReinforceTimer = 0.25f;

        if (stars > prevStars)
            _events.Add(new PoliceEvent(PoliceEventKind.StarRaised, playerId, stars, mapId, x, y, state.CurrentFine));
        else if (stars < prevStars)
            _events.Add(new PoliceEvent(PoliceEventKind.StarDropped, playerId, stars, mapId, x, y, state.CurrentFine));
    }

    /// <summary>Console/test helper: add raw heat directly.</summary>
    public void AddHeat(int playerId, float amount, string mapId, float x, float y, NpcWorld npcWorld)
    {
        if (!Enabled || amount <= 0f || _config.IsMapExempt(mapId))
            return;
        var state = GetState(playerId);
        var prevStars = state.Stars;
        state.Heat += amount;
        state.LastKnownMapId = mapId;
        state.LastKnownX = x;
        state.LastKnownY = y;
        state.TimeSinceSpotted = 0f;
        UpdateStarsFromHeat(state, prevStars, mapId, x, y, npcWorld);
    }

    /// <summary>Clears one player's wanted state (on sleep, respawn, arrest, or console clear).</summary>
    public void ClearPlayer(int playerId, NpcWorld npcWorld, bool removeUnitsImmediately = false)
    {
        var state = GetState(playerId);
        var hadWanted = state.IsWanted;
        state.Clear();
        ClearWitnessesForPlayer(playerId, npcWorld);
        CalmExistingOfficersForPlayer(playerId, npcWorld);

        if (removeUnitsImmediately)
            RemoveUnitsForPlayer(playerId, npcWorld);
        else
            StandDownUnitsForPlayer(playerId, npcWorld);

        if (hadWanted)
            _events.Add(new PoliceEvent(PoliceEventKind.Escaped, playerId));
    }

    /// <summary>Full session reset (new game, load game, sleep): clear all wanted states and remove all dispatched officers.</summary>
    public void ResetAll(NpcWorld npcWorld)
    {
        _states.Clear();
        _events.Clear();
        for (var i = _units.Count - 1; i >= 0; i--)
            npcWorld.RemoveDynamicNpc(_units[i].NpcId);
        _units.Clear();
        _unitsById.Clear();
        foreach (var agent in npcWorld.Agents)
        {
            agent.Brain.WitnessReportTimer = 0f;
            agent.Brain.WitnessedCrimePlayerId = null;
            agent.Brain.IsPoliceOfficer = false;
            agent.Brain.PoliceArrestOnly = false;
            agent.Brain.PoliceTargetArmed = false;
            agent.Brain.PoliceStandingDown = false;
        }
    }

    /// <summary>Per-frame host simulation tick. Call right before or after <see cref="NpcWorld.TickAll"/>.</summary>
    public void Tick(
        in WorldPerceptionFrame frame,
        NpcWorld npcWorld,
        Func<string, TileMap?> mapLookup,
        float dt)
    {
        if (!Enabled || dt < 0f)
            return;

        // Tick unit-level cooldowns and pending door breaches
        TickUnits(in frame, npcWorld, mapLookup, dt);

        // Tick each observed player
        for (var i = 0; i < frame.Players.Count; i++)
        {
            TickPlayer(frame.Players[i], in frame, npcWorld, mapLookup, dt);
        }
    }

    private void TickPlayer(
        in PlayerObservation p,
        in WorldPerceptionFrame frame,
        NpcWorld npcWorld,
        Func<string, TileMap?> mapLookup,
        float dt)
    {
        var state = GetState(p.PlayerId);
        state.GunshotHeatCooldown = MathF.Max(0f, state.GunshotHeatCooldown - dt);
        state.RecentResistanceTimer = MathF.Max(0f, state.RecentResistanceTimer - dt);
        state.StarFlashTimer = MathF.Max(0f, state.StarFlashTimer - dt);
        state.SirenTimer = MathF.Max(0f, state.SirenTimer - dt);
        state.RadioChatterTimer = MathF.Max(0f, state.RadioChatterTimer - dt);
        state.DoorEntryAge += dt;

        var px = p.X + Player.BodyWidth * 0.5f;
        var py = p.Y + Player.BodyHeight * 0.5f;
        var map = mapLookup(p.MapId);
        var nav = map is not null ? npcWorld.NavCache.GetOrBuild(map) : null;

        // 1. Advance active civilian witness timers on this player's map
        TickWitnesses(state, in p, px, py, npcWorld, dt);

        // 1b. Civilians who discover a fresh corpse while a player is nearby/armed report it to the militia
        if (!_config.IsMapExempt(p.MapId) && CrimesIgnored?.Invoke(p.PlayerId, p.MapId) != true)
            CheckCorpseReports(state, in p, px, py, npcWorld, mapLookup);

        // 2. Check if player is brandishing/aiming directly at an on-duty officer
        if (p.GunDrawn && nav is not null && !_config.IsMapExempt(p.MapId))
            CheckAimingAtOfficers(state, in p, px, py, npcWorld, mapLookup);

        // 3. If clean, nothing more to pursue
        if (!state.IsWanted)
        {
            state.CanSurrender = false;
            state.ArmedStandoff = false;
            state.ArrestProgress = 0f;
            state.ArrestingOfficerId = null;
            state.ActiveUnitCount = CountLivingUnitsForPlayer(p.PlayerId, null, npcWorld);
            return;
        }

        var isArmed = p.GunDrawn || p.WeaponEquipped;
        var tier = _config.TierFor(state.Stars)!;
        var isOutdoor = !p.MapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        var nightFactor = isOutdoor ? (0.76f + 0.24f * frame.Daylight) : 1.0f;

        // 4. Evaluate direct officer line of sight on this map
        var anyLos = false;
        NpcAgent? closestOfficer = null;
        var closestOfficerDist = float.MaxValue;
        var activeOnMap = 0;

        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var agent = npcWorld.Agents[i];
            var npc = agent.Entity;
            if (npc.IsDead || npc.IsUnconscious || !IsLawEnforcement(npc))
                continue;

            var unit = GetUnit(npc.Id);
            if (unit is not null && (unit.StandingDown || unit.TargetPlayerId != p.PlayerId))
                continue;

            if (!string.Equals(npc.MapId, p.MapId, StringComparison.OrdinalIgnoreCase))
                continue;

            if (unit is not null)
                activeOnMap++;

            var ox = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var oy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = px - ox;
            var dy = py - oy;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            var sightRange = agent.Perception.SightRange * nightFactor * 1.15f;

            var hasLos = false;
            if (nav is not null && dist <= sightRange)
            {
                var wideFov = 105f * MathF.PI / 180f; // 210° search arc while actively hunting
                var inArc = dist <= 56f || PerceptionSystem.IsInsideFacingCone(npc.Facing, dx, dy, wideFov);
                if (inArc && nav.HasClearSight(ox, oy, px, py))
                    hasLos = true;
            }

            if (hasLos)
            {
                anyLos = true;
                if (dist < closestOfficerDist)
                {
                    closestOfficerDist = dist;
                    closestOfficer = agent;
                }
            }

            // Sync officer's AI blackboard with shared squad intelligence
            SyncOfficerBrain(agent, unit, state, in p, isArmed, px, py, hasLos, dt);
        }

        state.ActiveUnitCount = activeOnMap;
        state.AnyOfficerHasLos = anyLos;

        // 5. Phase transitions: Active <-> Evading -> Clean
        if (anyLos)
        {
            var wasEvading = state.Phase == WantedPhase.Evading;
            state.Phase = WantedPhase.Active;
            state.LastKnownMapId = p.MapId;
            state.LastKnownX = px;
            state.LastKnownY = py;
            state.TimeSinceSpotted = 0f;
            state.EvadeDuration = tier.SearchDurationSeconds;
            state.EvadeRemaining = tier.SearchDurationSeconds;

            if (wasEvading)
            {
                _events.Add(new PoliceEvent(PoliceEventKind.SpottedAgain, p.PlayerId, state.Stars, p.MapId, px, py));
                if (closestOfficer is not null)
                    SpeakOfficer(closestOfficer, "spot", BarkKind.Combat);
            }
        }
        else
        {
            state.TimeSinceSpotted += dt;
            if (state.Phase == WantedPhase.Active && state.TimeSinceSpotted >= 1.5f)
            {
                state.Phase = WantedPhase.Evading;
                state.EvadeDuration = tier.SearchDurationSeconds;
                state.EvadeRemaining = tier.SearchDurationSeconds;
                _events.Add(new PoliceEvent(PoliceEventKind.EvadeStarted, p.PlayerId, state.Stars, p.MapId, px, py));
            }
            else if (state.Phase == WantedPhase.Evading)
            {
                state.EvadeRemaining = MathF.Max(0f, state.EvadeRemaining - dt);
                if (state.EvadeRemaining <= 0f)
                {
                    StandDownUnitsForPlayer(p.PlayerId, npcWorld);
                    CalmExistingOfficersForPlayer(p.PlayerId, npcWorld);
                    ClearWitnessesForPlayer(p.PlayerId, npcWorld);
                    state.Clear();
                    _events.Add(new PoliceEvent(PoliceEventKind.Escaped, p.PlayerId, 0, p.MapId, px, py,
                        TextEn: "Evaded the militia"));
                    return;
                }
            }
        }

        // 6. Surrender eligibility & non-lethal arrest progress (only when unarmed!)
        var allowNonLethalDetain =
            !isArmed &&
            state.Stars <= _config.MaxSurrenderStars &&
            (!state.LethalAuthorized || state.RecentResistanceTimer <= 0f);

        state.ArmedStandoff =
            isArmed &&
            state.Stars == 1 &&
            !state.LethalAuthorized &&
            closestOfficer is not null;

        state.CanSurrender =
            allowNonLethalDetain &&
            state.RecentResistanceTimer <= 0f &&
            closestOfficer is not null &&
            closestOfficerDist <= _config.SurrenderRadius;

        // Automatic detention only happens once officers knock the suspect out (voluntary E surrender still works while conscious).
        var canAutoArrest =
            p.IsUnconscious &&
            closestOfficer is not null &&
            closestOfficerDist <= _config.ArrestRadius;

        if (canAutoArrest && closestOfficer is not null)
        {
            var prevProgress = state.ArrestProgress;
            state.ArrestProgress = MathF.Min(1f, state.ArrestProgress + dt * 1.6f / MathF.Max(0.2f, _config.ArrestHoldSeconds));
            state.ArrestingOfficerId = closestOfficer.Entity.Id;

            if (prevProgress < 0.05f && state.ArrestProgress >= 0.05f)
            {
                SpeakOfficer(closestOfficer, "arrest", BarkKind.Combat, force: true);
                _events.Add(new PoliceEvent(
                    PoliceEventKind.ArrestWarning,
                    p.PlayerId,
                    state.Stars,
                    p.MapId,
                    closestOfficer.Entity.X,
                    closestOfficer.Entity.Y,
                    state.CurrentFine,
                    closestOfficer.Entity.Id));
            }

            if (state.ArrestProgress >= 1f)
            {
                var fine = state.CurrentFine;
                var stars = state.Stars;
                var officerId = closestOfficer.Entity.Id;
                StandDownUnitsForPlayer(p.PlayerId, npcWorld);
                CalmExistingOfficersForPlayer(p.PlayerId, npcWorld);
                ClearWitnessesForPlayer(p.PlayerId, npcWorld);
                state.Clear();
                _events.Add(new PoliceEvent(
                    PoliceEventKind.Arrested,
                    p.PlayerId,
                    stars,
                    p.MapId,
                    px,
                    py,
                    Fine: fine,
                    NpcId: officerId,
                    TextEn: "DETAINED"));
                return;
            }
        }
        else
        {
            state.ArrestProgress = MathF.Max(0f, state.ArrestProgress - dt * _config.ArrestDecayRate);
            if (state.ArrestProgress <= 0f)
                state.ArrestingOfficerId = null;
        }

        // 7. Reinforcements dispatch
        state.ReinforceTimer = MathF.Max(0f, state.ReinforceTimer - dt);
        var isInterior = p.MapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        var allowInteriorDispatch = !isInterior || state.Phase == WantedPhase.Active ||
                                    (state.DoorEntryWitnessed && tier.FollowThroughDoors);
        if (map is not null && nav is not null && !_config.IsMapExempt(p.MapId) &&
            allowInteriorDispatch &&
            activeOnMap < tier.MaxActiveOfficers &&
            state.ReinforceTimer <= 0f)
        {
            var shouldSpawnNow = state.Phase == WantedPhase.Active || activeOnMap == 0;
            if (shouldSpawnNow && TryDispatchOfficer(state, tier, map, nav, px, py, isArmed, npcWorld))
            {
                activeOnMap++;
                state.ActiveUnitCount = activeOnMap;
                // First wave fills out rapidly, subsequent replacements follow tier interval
                state.ReinforceTimer = activeOnMap < Math.Min(2, tier.MaxActiveOfficers)
                    ? 2.2f
                    : tier.ReinforceIntervalSeconds;
            }
            else
            {
                state.ReinforceTimer = 2.0f;
            }
        }
    }

    private void TickWitnesses(
        WantedState state,
        in PlayerObservation p,
        float px,
        float py,
        NpcWorld npcWorld,
        float dt)
    {
        var count = 0;
        var maxProg = 0f;
        var reportDur = MathF.Max(0.25f, _config.Crimes.WitnessReportSeconds);

        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var agent = npcWorld.Agents[i];
            var brain = agent.Brain;
            if (brain.WitnessedCrimePlayerId != p.PlayerId || brain.WitnessReportTimer <= 0f)
                continue;

            if (agent.Entity.IsDead || agent.Entity.IsUnconscious)
            {
                brain.WitnessReportTimer = 0f;
                brain.WitnessedCrimePlayerId = null;
                continue;
            }

            brain.WitnessReportTimer -= dt;
            if (brain.WitnessReportTimer <= 0f)
            {
                var kind = brain.WitnessedCrimeKind;
                var crimeMap = string.IsNullOrWhiteSpace(brain.WitnessedCrimeMapId) ? p.MapId : brain.WitnessedCrimeMapId;
                var cx = string.Equals(crimeMap, p.MapId, StringComparison.OrdinalIgnoreCase) ? px : brain.WitnessedCrimeX;
                var cy = string.Equals(crimeMap, p.MapId, StringComparison.OrdinalIgnoreCase) ? py : brain.WitnessedCrimeY;
                ClearWitnessesForPlayer(p.PlayerId, npcWorld);
                if (CrimesIgnored?.Invoke(p.PlayerId, crimeMap) != true)
                    ApplyReportedCrime(state, kind, crimeMap, cx, cy, npcWorld);
                state.PendingWitnessCount = 0;
                state.WitnessProgress01 = 0f;
                return;
            }

            count++;
            var prog = Math.Clamp(1f - brain.WitnessReportTimer / reportDur, 0f, 1f);
            if (prog > maxProg)
                maxProg = prog;
        }

        state.PendingWitnessCount = count;
        state.WitnessProgress01 = maxProg;
    }

    private void CheckCorpseReports(
        WantedState state,
        in PlayerObservation p,
        float px,
        float py,
        NpcWorld npcWorld,
        Func<string, TileMap?> mapLookup)
    {
        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var agent = npcWorld.Agents[i];
            var npc = agent.Entity;
            var brain = agent.Brain;
            if (npc.IsDead || IsLawEnforcement(npc) || npc.Panic == PanicKind.Ignore ||
                brain.ReactingCorpseId is null || brain.ReportedCorpseToPolice || brain.WitnessReportTimer > 0f ||
                !string.Equals(npc.MapId, p.MapId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var dx = px - brain.InvestigateX;
            var dy = py - brain.InvestigateY;
            var nearCorpse = dx * dx + dy * dy <= 165f * 165f;
            if (!nearCorpse && !p.GunDrawn)
                continue;

            brain.ReportedCorpseToPolice = true;
            ReportCrime(p.PlayerId, CrimeKind.MurderCivilian, p.MapId, brain.InvestigateX, brain.InvestigateY,
                npcWorld, mapLookup, forceDirect: false);
            return;
        }
    }

    private void CheckAimingAtOfficers(
        WantedState state,
        in PlayerObservation p,
        float px,
        float py,
        NpcWorld npcWorld,
        Func<string, TileMap?> mapLookup)
    {
        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var agent = npcWorld.Agents[i];
            var npc = agent.Entity;
            if (npc.IsDead || !IsLawEnforcement(npc) ||
                !string.Equals(npc.MapId, p.MapId, StringComparison.OrdinalIgnoreCase))
                continue;

            if (agent.Brain.AimExposureSeconds < 0.55f)
                continue;

            if (!state.IsWanted)
            {
                ReportCrime(p.PlayerId, CrimeKind.Brandishing, p.MapId, px, py, npcWorld, mapLookup, forceDirect: true);
                agent.Brain.AimExposureSeconds = 0f;
                return;
            }

            if (state.Stars == 1 && !state.LethalAuthorized)
            {
                ReportCrime(p.PlayerId, CrimeKind.ResistingArrest, p.MapId, px, py, npcWorld, mapLookup, forceDirect: true);
                agent.Brain.AimExposureSeconds = 0f;
                return;
            }
        }
    }

    private void SyncOfficerBrain(
        NpcAgent agent,
        PoliceUnit? unit,
        WantedState state,
        in PlayerObservation p,
        bool isArmed,
        float px,
        float py,
        bool hasLos,
        float dt)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var wasTargetArmed = brain.PoliceTargetArmed;
        brain.IsPoliceOfficer = true;
        brain.PoliceStandingDown = false;
        if (unit is not null)
            brain.SquadRole = unit.Role;

        var wantsDetain = !isArmed &&
                          state.Stars <= _config.MaxSurrenderStars &&
                          (!state.LethalAuthorized || state.RecentResistanceTimer <= 0f);
        var wantsStandoff = isArmed && state.Stars == 1 && !state.LethalAuthorized;
        brain.PoliceArrestOnly = wantsDetain || wantsStandoff;
        brain.PoliceTargetArmed = wantsStandoff;
        npc.FightingUnarmed = wantsDetain;
        if (wantsDetain)
            npc.MeleeRole = OpenSandbox2D.Combat.Melee.MeleeAiRole.PoliceSubdue;

        var rec = brain.GetOrCreateThreat(p.PlayerId);
        rec.LastSeenMapId = state.LastKnownMapId;
        rec.LastSeenX = hasLos ? px : state.LastKnownX;
        rec.LastSeenY = hasLos ? py : state.LastKnownY;
        rec.LastSeenVelX = hasLos ? p.VelocityX : 0f;
        rec.LastSeenVelY = hasLos ? p.VelocityY : 0f;
        rec.TimeSinceSeen = hasLos ? 0f : state.TimeSinceSpotted;
        rec.HasDirectLos = hasLos;
        rec.ThreatScore = 1f;
        if (rec.HighestReason < ThreatReason.WitnessedViolence)
            rec.HighestReason = ThreatReason.WitnessedViolence;

        brain.PrimaryThreatPlayerId = p.PlayerId;
        npc.Alerted = true;
        npc.CalmTimer = 0f;

        if (hasLos)
        {
            brain.Alert = AlertState.Alerted;
            brain.AlertTimer = 30f;
            npc.Mode = NpcMode.Panic;
        }
        else if (string.Equals(state.LastKnownMapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
        {
            if (brain.PoliceArrestOnly)
            {
                // Non-lethal officer sprints directly to LKP
                brain.Alert = AlertState.Alerted;
                brain.AlertTimer = 25f;
            }
            else
            {
                brain.Alert = AlertState.Searching;
                brain.SearchTimer = MathF.Max(6f, state.EvadeRemaining + 2f);
            }
        }

        if (unit is not null)
        {
            unit.BarkCooldown = MathF.Max(0f, unit.BarkCooldown - dt);
            unit.WhistleCooldown = MathF.Max(0f, unit.WhistleCooldown - dt);
            unit.LightPhase += dt * 7.5f;

            if (hasLos && wantsStandoff && !wasTargetArmed)
            {
                SpeakOfficer(agent, "drop_weapon", BarkKind.Combat, force: true);
                unit.BarkCooldown = 5.5f;
            }
            else if (hasLos && unit.BarkCooldown <= 0f)
            {
                var tag = brain.PoliceArrestOnly
                    ? (brain.PoliceTargetArmed ? "drop_weapon" : "chase")
                    : "shoot";
                SpeakOfficer(agent, tag, BarkKind.Combat);
                unit.BarkCooldown = 7f + (float)_rng.NextDouble() * 6f;
            }
            else if (!hasLos && brain.Alert == AlertState.Searching && unit.BarkCooldown <= 0f)
            {
                SpeakOfficer(agent, "search", BarkKind.Alert);
                unit.BarkCooldown = 9f + (float)_rng.NextDouble() * 6f;
            }
        }
    }

    private void TickUnits(
        in WorldPerceptionFrame frame,
        NpcWorld npcWorld,
        Func<string, TileMap?> mapLookup,
        float dt)
    {
        for (var i = _units.Count - 1; i >= 0; i--)
        {
            var unit = _units[i];
            var npc = npcWorld.Find(unit.NpcId);
            if (npc is null)
            {
                _unitsById.Remove(unit.NpcId);
                _units.RemoveAt(i);
                continue;
            }

            if (npc.IsDead)
            {
                unit.HasPendingBreach = false;
                // Keep corpse visible while a player is on that map; remove once no player is there.
                if (!IsAnyPlayerOnMap(frame.Players, npc.MapId))
                {
                    npcWorld.RemoveDynamicNpc(unit.NpcId);
                    _unitsById.Remove(unit.NpcId);
                    _units.RemoveAt(i);
                }

                continue;
            }

            // Pending door breach into an interior/new map
            if (unit.HasPendingBreach && !unit.StandingDown)
            {
                unit.BreachDelay -= dt;
                if (unit.BreachDelay <= 0f)
                {
                    unit.HasPendingBreach = false;
                    ExecuteBreach(unit, npc, npcWorld, mapLookup);
                }
            }

            // Stand-down & clean off-map/timeout despawn
            if (unit.StandingDown)
            {
                unit.StandDownTimer -= dt;
                var onPlayerMap = IsAnyPlayerOnMap(frame.Players, npc.MapId);
                var farFromPlayers = !onPlayerMap || IsFarFromAllPlayers(frame.Players, npc, 260f);
                if (unit.StandDownTimer <= 0f || (!onPlayerMap) || (unit.StandDownTimer < _config.StandDownDespawnSeconds - 2f && farFromPlayers))
                {
                    npcWorld.RemoveDynamicNpc(unit.NpcId);
                    _unitsById.Remove(unit.NpcId);
                    _units.RemoveAt(i);
                }
            }
        }
    }

    private void ExecuteBreach(PoliceUnit unit, Entities.Npc npc, NpcWorld npcWorld, Func<string, TileMap?> mapLookup)
    {
        var state = GetState(unit.TargetPlayerId);
        if (!state.IsWanted)
            return;

        var destMap = mapLookup(unit.BreachTargetMapId);
        if (destMap is null)
            return;

        var nav = npcWorld.NavCache.GetOrBuild(destMap);
        var (tx, ty) = nav.ResolveWalkable(unit.BreachSpawnX, unit.BreachSpawnY);
        var (wx, wy) = nav.NpcOriginForTile(tx, ty);
        NpcMover.ClearPath(npc);
        npc.MapId = destMap.Id;
        npc.X = wx;
        npc.Y = wy;
        npc.NeedsRepath = true;

        if (npcWorld.GetAgent(npc.Id) is { } agent)
            SpeakOfficer(agent, "breach", BarkKind.Combat, force: true);

        _events.Add(new PoliceEvent(
            PoliceEventKind.OfficerBreached,
            unit.TargetPlayerId,
            state.Stars,
            destMap.Id,
            wx,
            wy,
            NpcId: npc.Id));
    }

    private void ApplyReportedCrime(
        WantedState state,
        CrimeKind kind,
        string mapId,
        float x,
        float y,
        NpcWorld npcWorld)
    {
        var prevStars = state.Stars;
        var add = _config.Crimes.HeatFor(kind);
        state.Heat += add;
        state.CrimesCommitted++;

        // Any confirmed crime report (witness finished calling or officer witnessed directly) must at least raise Star 1.
        if (prevStars == 0)
            state.Heat = MathF.Max(state.Heat, _config.ThresholdForStar(1));

        if (kind == CrimeKind.PublicGunshot)
            state.GunshotHeatCooldown = _config.Crimes.GunshotHeatCooldown;

        if (kind == CrimeKind.BrawlOfficer)
        {
            // Unarmed brawl with an officer: officers subdue non-lethally instead of drawing guns
            state.Heat = MathF.Max(state.Heat, _config.ThresholdForStar(1));
        }
        else if (kind is CrimeKind.AssaultOfficer or CrimeKind.MurderOfficer or CrimeKind.ResistingArrest)
        {
            state.LethalAuthorized = true;
            state.RecentResistanceTimer = kind switch
            {
                CrimeKind.MurderOfficer => 8f,
                CrimeKind.AssaultOfficer => 3.5f,
                _ => 2.0f
            };
            if (kind == CrimeKind.MurderOfficer)
            {
                state.OfficersDown++;
                state.Heat = MathF.Max(state.Heat, _config.ThresholdForStar(3));
            }
            else if (kind == CrimeKind.AssaultOfficer || kind == CrimeKind.ResistingArrest)
            {
                state.Heat = MathF.Max(state.Heat, _config.ThresholdForStar(2));
            }
        }

        state.LastKnownMapId = mapId;
        state.LastKnownX = x;
        state.LastKnownY = y;
        state.TimeSinceSpotted = 0f;

        _events.Add(new PoliceEvent(PoliceEventKind.CrimeReported, state.PlayerId, _config.StarsForHeat(state.Heat), mapId, x, y,
            TextEn: $"{kind} +{add:0} heat"));
        UpdateStarsFromHeat(state, prevStars, mapId, x, y, npcWorld, kind);
    }

    private void UpdateStarsFromHeat(
        WantedState state,
        int prevStars,
        string mapId,
        float x,
        float y,
        NpcWorld npcWorld,
        CrimeKind kind = CrimeKind.None)
    {
        var nextStars = _config.StarsForHeat(state.Heat);
        if (nextStars <= 0)
            return;

        state.Stars = nextStars;
        state.Phase = WantedPhase.Active;
        state.AnyOfficerHasLos = true;
        SyncTierDerived(state);
        var tier = _config.TierFor(nextStars)!;
        if (tier.LethalByDefault && nextStars >= 3)
            state.LethalAuthorized = true;
        else if (tier.LethalByDefault && kind != CrimeKind.Brawl && kind != CrimeKind.BrawlOfficer)
            state.LethalAuthorized = true;

        state.EvadeDuration = tier.SearchDurationSeconds;
        state.EvadeRemaining = tier.SearchDurationSeconds;

        if (nextStars > prevStars)
        {
            state.StarFlashTimer = 2.0f;
            if (prevStars == 0)
                state.ReinforceTimer = 0.65f; // First patrol responds promptly!
            else
                state.ReinforceTimer = MathF.Min(state.ReinforceTimer, 1.5f);

            // Re-activate any standing-down units on this map
            for (var i = 0; i < _units.Count; i++)
            {
                if (_units[i].TargetPlayerId == state.PlayerId && _units[i].StandingDown)
                    _units[i].StandingDown = false;
            }

            _events.Add(new PoliceEvent(
                PoliceEventKind.StarRaised,
                state.PlayerId,
                nextStars,
                mapId,
                x,
                y,
                state.CurrentFine,
                TextEn: state.TitleEn));
        }
    }

    private void SyncTierDerived(WantedState state)
    {
        var tier = _config.TierFor(state.Stars);
        if (tier is null)
        {
            state.TitleEn = "";
            state.CurrentFine = 0;
            return;
        }

        state.TitleEn = tier.TitleEn;
        state.CurrentFine = tier.FineAmount;
    }

    private bool TryDispatchOfficer(
        WantedState state,
        StarTierConfig tier,
        TileMap map,
        NavGrid nav,
        float playerX,
        float playerY,
        bool playerArmed,
        NpcWorld npcWorld)
    {
        var onMap = npcWorld.OnMap(map.Id).ToList();
        if (!PoliceSpawner.TryChooseSpawnTile(map, nav, playerX, playerY, onMap, _rng,
                out var spawnX, out var spawnY, out var fromDoor))
            return false;

        var archId = tier.SpawnMix[_rng.Next(tier.SpawnMix.Count)];
        var arch = _config.GetArchetype(archId);
        var id = $"police_{arch.Id}_{_nextUnitSeq++}";

        var role = (_nextUnitSeq % 3) switch
        {
            0 => PoliceRole.Interceptor,
            1 => PoliceRole.Flanker,
            _ => PoliceRole.Sweeper
        };

        var perception = new PerceptionProfile
        {
            SightRange = arch.SightRange,
            SightFovDegrees = arch.SightFovDeg,
            PeripheralRange = 40f,
            HearingScale = 1.35f,
            AimReactRange = 165f,
            AimConeDegrees = 26f
        };

        var combat = new CombatProfile
        {
            Style = CombatStyle.Aggressive,
            WeaponId = arch.WeaponId,
            PreferredRangeMin = arch.PreferredRangeMin,
            PreferredRangeMax = arch.PreferredRangeMax,
            TelegraphSeconds = arch.TelegraphSeconds,
            FireInterval = arch.FireInterval,
            BurstMagSize = arch.BurstMagSize,
            ReloadSeconds = arch.ReloadSeconds,
            FleeHealthRatio = 0f,
            FleeThroughDoors = false
        };

        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
        {
            ["spawn"] = new(map.Id, spawnX, spawnY)
        };
        var schedule = new List<ScheduleBlock>
        {
            new(0, 24, "spawn", NpcActivity.Patrol)
        };

        var npc = new Entities.Npc(
            id,
            "",
            arch.NameEn,
            map.Id,
            spawnX,
            spawnY,
            map.TileSize,
            dialogueId: "",
            colorKey: arch.ColorKey,
            panic: PanicKind.Fight,
            isBackground: false,
            maxHealth: arch.MaxHealth,
            spriteId: arch.SpriteId,
            tier: NpcTier.Regular,
            places: places,
            schedule: schedule,
            perceptionConfig: perception,
            combatConfig: combat)
        {
            IsPolice = true,
            IsDynamic = true,
            Armor = arch.Armor
        };

        var agent = npcWorld.AddDynamicNpc(npc);
        agent.Brain.IsPoliceOfficer = true;
        agent.Brain.SquadRole = role;
        agent.Brain.NeuralMilitia = arch.Neural;
        var wantsDetain = !playerArmed &&
                          state.Stars <= _config.MaxSurrenderStars &&
                          (!state.LethalAuthorized || state.RecentResistanceTimer <= 0f);
        var wantsStandoff = playerArmed && state.Stars == 1 && !state.LethalAuthorized;
        agent.Brain.PoliceArrestOnly = wantsDetain || wantsStandoff;
        agent.Brain.PoliceTargetArmed = wantsStandoff;

        var rec = agent.Brain.GetOrCreateThreat(state.PlayerId);
        var sameLkpMap = string.Equals(state.LastKnownMapId, map.Id, StringComparison.OrdinalIgnoreCase);
        rec.LastSeenMapId = map.Id;
        if (sameLkpMap)
        {
            rec.LastSeenX = state.LastKnownX;
            rec.LastSeenY = state.LastKnownY;
        }
        else if (state.DoorEntryWitnessed &&
                 string.Equals(state.LastDoorToMap, map.Id, StringComparison.OrdinalIgnoreCase))
        {
            rec.LastSeenX = state.LastDoorExitTileX * map.TileSize + map.TileSize * 0.5f;
            rec.LastSeenY = state.LastDoorExitTileY * map.TileSize + map.TileSize * 0.5f;
        }
        else
        {
            // Player changed maps unseen: sweep district landmarks/doors rather than homing onto unseen player coordinates.
            int sweepTx, sweepTy;
            if (map.Doors.Count > 0)
            {
                var door = map.Doors[_rng.Next(map.Doors.Count)];
                if (!nav.TryGetDoorApproach(door, out sweepTx, out sweepTy))
                    (sweepTx, sweepTy) = nav.ResolveWalkable(door.X, door.Y);
            }
            else
            {
                (sweepTx, sweepTy) = nav.ResolveWalkable(
                    Math.Clamp(map.SpawnX + _rng.Next(-8, 9), 1, map.Width - 2),
                    Math.Clamp(map.SpawnY + _rng.Next(-8, 9), 1, map.Height - 2));
            }
            var (swx, swy) = nav.TileCenter(sweepTx, sweepTy);
            rec.LastSeenX = swx;
            rec.LastSeenY = swy;
        }
        rec.TimeSinceSeen = 0f;
        rec.HasDirectLos = false;
        rec.ThreatScore = 1f;
        rec.HighestReason = ThreatReason.WitnessedViolence;
        agent.Brain.PrimaryThreatPlayerId = state.PlayerId;
        agent.Brain.Alert = agent.Brain.PoliceArrestOnly ? AlertState.Alerted : AlertState.Searching;
        agent.Brain.AlertTimer = 30f;
        agent.Brain.SearchTimer = MathF.Max(12f, state.EvadeRemaining + 2f);
        npc.Alerted = true;
        npc.Mode = NpcMode.Panic;

        var unit = new PoliceUnit(id, arch.Id, state.PlayerId, role, arch.SirenLights || state.Stars >= 3,
            lightPhase: (float)_rng.NextDouble() * MathF.Tau);
        _units.Add(unit);
        _unitsById[id] = unit;

        SpeakOfficer(agent, fromDoor ? "breach" : "spot", BarkKind.Combat, force: true);
        _events.Add(new PoliceEvent(
            fromDoor ? PoliceEventKind.OfficerBreached : PoliceEventKind.OfficerDispatched,
            state.PlayerId,
            state.Stars,
            map.Id,
            npc.X,
            npc.Y,
            NpcId: id));
        return true;
    }

    private bool HasNearbyOfficer(
        string mapId,
        float x,
        float y,
        float hearingRange,
        NpcWorld npcWorld,
        NavGrid? nav = null)
    {
        var r2 = hearingRange * hearingRange;
        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var agent = npcWorld.Agents[i];
            var npc = agent.Entity;
            if (npc.IsDead || !IsLawEnforcement(npc) ||
                !string.Equals(npc.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;

            var ox = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var oy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = ox - x;
            var dy = oy - y;
            var d2 = dx * dx + dy * dy;
            if (d2 <= r2)
                return true;
            if (nav is not null && d2 <= agent.Perception.SightRange * agent.Perception.SightRange &&
                nav.HasClearSight(ox, oy, x, y))
                return true;
        }

        return false;
    }

    private NpcAgent? FindWitness(
        string mapId,
        float x,
        float y,
        CrimeKind kind,
        NpcWorld npcWorld,
        NavGrid? nav)
    {
        var maxRange = _config.Crimes.WitnessRange;
        var closeHearRange = kind == CrimeKind.Brandishing ? 64f : 115f;
        NpcAgent? best = null;
        var bestDist2 = float.MaxValue;

        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var agent = npcWorld.Agents[i];
            var npc = agent.Entity;
            if (npc.IsDead || IsLawEnforcement(npc) ||
                !string.Equals(npc.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (npc.Panic == PanicKind.Ignore && kind is CrimeKind.Brandishing or CrimeKind.PublicGunshot)
                continue;

            var ox = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var oy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
            var dx = ox - x;
            var dy = oy - y;
            var d2 = dx * dx + dy * dy;
            if (d2 > maxRange * maxRange)
                continue;

            var canObserve = d2 <= closeHearRange * closeHearRange ||
                             (nav is not null && nav.HasClearSight(ox, oy, x, y));
            if (!canObserve)
                continue;

            if (d2 < bestDist2)
            {
                bestDist2 = d2;
                best = agent;
            }
        }

        return best;
    }

    private void SpeakOfficer(NpcAgent agent, string tag, BarkKind kind, bool force = false)
    {
        var line = _config.PickBark(tag, _rng);
        if (!string.IsNullOrWhiteSpace(line))
            agent.Brain.SetBark(line, kind, duration: 2.6f, force: force);
    }

    private void StandDownUnitsForPlayer(int playerId, NpcWorld npcWorld)
    {
        for (var i = 0; i < _units.Count; i++)
        {
            var u = _units[i];
            if (u.TargetPlayerId != playerId || u.StandingDown)
                continue;
            u.StandingDown = true;
            u.HasPendingBreach = false;
            u.StandDownTimer = _config.StandDownDespawnSeconds;
            if (npcWorld.GetAgent(u.NpcId) is { } agent && !agent.Entity.IsDead)
            {
                PerceptionSystem.CalmDownTo(agent, AlertState.Unaware);
                agent.Brain.PoliceArrestOnly = false;
                agent.Brain.PoliceTargetArmed = false;
                agent.Brain.PoliceStandingDown = true;
                SpeakOfficer(agent, "lost", BarkKind.Ambient, force: true);
            }
        }
    }

    private void RemoveUnitsForPlayer(int playerId, NpcWorld npcWorld)
    {
        for (var i = _units.Count - 1; i >= 0; i--)
        {
            if (_units[i].TargetPlayerId != playerId)
                continue;
            var id = _units[i].NpcId;
            npcWorld.RemoveDynamicNpc(id);
            _unitsById.Remove(id);
            _units.RemoveAt(i);
        }
    }

    private void PruneDeadOffMapUnits(string activeMapId, NpcWorld npcWorld)
    {
        for (var i = _units.Count - 1; i >= 0; i--)
        {
            var id = _units[i].NpcId;
            var npc = npcWorld.Find(id);
            if (npc is null || (npc.IsDead && !string.Equals(npc.MapId, activeMapId, StringComparison.OrdinalIgnoreCase)))
            {
                npcWorld.RemoveDynamicNpc(id);
                _unitsById.Remove(id);
                _units.RemoveAt(i);
            }
        }
    }

    private void CalmExistingOfficersForPlayer(int playerId, NpcWorld npcWorld)
    {
        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var agent = npcWorld.Agents[i];
            if (!_config.ExistingOfficers.Contains(agent.Entity.Id))
                continue;
            agent.Brain.Threats.Remove(playerId);
            if (agent.Brain.PrimaryThreatPlayerId == playerId)
                agent.Brain.PrimaryThreatPlayerId = null;
            agent.Brain.PoliceArrestOnly = false;
            agent.Brain.PoliceTargetArmed = false;
            if (agent.Brain.Threats.Count == 0 && !agent.Entity.IsDead)
                PerceptionSystem.CalmDownTo(agent, AlertState.Unaware);
        }
    }

    private static void ClearWitnessesForPlayer(int playerId, NpcWorld npcWorld)
    {
        for (var i = 0; i < npcWorld.Agents.Count; i++)
        {
            var brain = npcWorld.Agents[i].Brain;
            if (brain.WitnessedCrimePlayerId == playerId)
            {
                brain.WitnessReportTimer = 0f;
                brain.WitnessedCrimePlayerId = null;
            }
        }
    }

    private int CountLivingUnitsForPlayer(int playerId, string? mapId, NpcWorld npcWorld)
    {
        var count = 0;
        for (var i = 0; i < _units.Count; i++)
        {
            var u = _units[i];
            if (u.TargetPlayerId != playerId || u.StandingDown)
                continue;
            var npc = npcWorld.Find(u.NpcId);
            if (npc is null || npc.IsDead)
                continue;
            if (mapId is not null && !string.Equals(npc.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            count++;
        }

        return count;
    }

    private static bool IsAnyPlayerOnMap(IReadOnlyList<PlayerObservation> players, string mapId)
    {
        for (var i = 0; i < players.Count; i++)
        {
            if (string.Equals(players[i].MapId, mapId, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool IsFarFromAllPlayers(IReadOnlyList<PlayerObservation> players, Entities.Npc npc, float minDist)
    {
        var r2 = minDist * minDist;
        for (var i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (!string.Equals(p.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
                continue;
            var dx = p.X - npc.X;
            var dy = p.Y - npc.Y;
            if (dx * dx + dy * dy < r2)
                return false;
        }

        return true;
    }
}
