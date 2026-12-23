using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Tactical combat controller for fighting NPCs (defensive, aggressive, and police squad roles):
/// - Claims directional cover tiles (<see cref="NavGrid.HasCoverAgainst"/>) via <see cref="TacticalField.Flood"/>
///   and <see cref="TacticalReservations"/>
/// - Executes a real cover-peek cycle (duck behind LOS-breaking cover on reload, suppression, or burst completion,
///   then step to an adjacent peek tile to fire)
/// - Uses angular squad flanking and <see cref="PoliceRole"/> specialization (Interceptor / Flanker / Sweeper)
/// - Adapts range and burst rhythm to weapon class (shotgun / rifle / pistol) and limb damage
/// - Sets live <see cref="Entities.Npc.AimTargetX"/>/<see cref="Entities.Npc.AimTargetY"/> for accurate LAN gun rendering
///   and readable aim telegraphing
/// - Sidesteps allies in the line of fire and sweeps Last Known Position when LOS breaks.
/// Pure C#.
/// </summary>
public static class CombatTactics
{
    public const int TacticalFloodRadius = 9;

    public static void TickCombat(
        NpcAgent agent,
        ThreatRecord threat,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        TacticalReservations reservations,
        float dt,
        IReadOnlyList<Entities.Npc>? peersOnMap,
        List<ShotRequest> pendingShots,
        Func<string, TileMap?> mapLookup,
        NavGridCache navCache,
        WorldNavGraph worldGraph,
        List<NpcDoorEvent> doorEvents,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer = null,
        IReadOnlyList<PlayerObservation>? players = null)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var prof = agent.Combat;

        // Disarmed (weapon arm blown off) or low-HP morale break → switch to flee!
        if (npc.BodyDamage.IsDisarmed ||
            (prof.FleeHealthRatio > 0f &&
             npc.Health.Max > 0 &&
             (float)npc.Health.Current / npc.Health.Max <= prof.FleeHealthRatio))
        {
            npc.AimTargetX = null;
            npc.AimTargetY = null;
            FleeTactics.TickFlee(agent, map, nav, scratch, worldGraph, threat.LastSeenX, threat.LastSeenY, dt,
                peersOnMap, mapLookup, navCache, doorEvents, social, rng, barkPacer, players);
            return;
        }

        brain.StatusIcon = NpcStatusIcon.Exclaim;
        brain.TacticalRepathCooldown = MathF.Max(0f, brain.TacticalRepathCooldown - dt);
        brain.PhaseTimer = MathF.Max(0f, brain.PhaseTimer - dt);
        brain.CoverHoldTimer = MathF.Max(0f, brain.CoverHoldTimer - dt);
        brain.PeekWindowTimer = MathF.Max(0f, brain.PeekWindowTimer - dt);
        npc.FightCooldown = MathF.Max(0f, npc.FightCooldown - dt);

        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        var tx = threat.LastSeenX;
        var ty = threat.LastSeenY;
        var dx = tx - cx;
        var dy = ty - cy;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        var hasLos = threat.HasDirectLos && nav.HasClearSight(cx, cy, tx, ty);
        var ts = map.TileSize;
        var curTx = npc.TileX(ts);
        var curTy = npc.TileY(ts);

        var weaponKind = ClassifyWeapon(prof.WeaponId);
        var legWounded = npc.BodyDamage.MoveSpeedScale < 0.8f;
        var preferCover = prof.Style == CombatStyle.Defensive ||
                          legWounded ||
                          (brain.IsPoliceOfficer && brain.SquadRole == PoliceRole.Sweeper);

        var (rangeMin, rangeMax) = EffectiveRanges(prof, weaponKind, brain.IsPoliceOfficer ? brain.SquadRole : null, legWounded);
        var burstBeforeDuck = BurstLimitFor(prof.Style, weaponKind, brain.IsPoliceOfficer ? brain.SquadRole : null);

        // --- 1. Reload handling: duck behind directional cover while reloading ---
        if (brain.ReloadTimer > 0f)
        {
            npc.AimTargetX = null;
            npc.AimTargetY = null;
            brain.ReloadTimer = MathF.Max(0f, brain.ReloadTimer - dt);
            if (brain.ReloadTimer <= 0f)
            {
                brain.MagShotsLeft = prof.BurstMagSize;
                brain.BurstCountSinceCover = 0;
            }

            if (hasLos && npc.Path.Count == 0 && brain.TacticalRepathCooldown <= 0f)
            {
                if (TryDuckToCover(agent, map, nav, scratch, reservations, tx, ty, maxSteps: TacticalFloodRadius))
                    brain.TacticalRepathCooldown = 1.0f;
            }

            if (npc.Path.Count > 0)
            {
                var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Hurry, peersOnMap);
                if (stuck)
                    NpcMover.ClearPath(npc);
            }
            else
            {
                brain.CombatPhase = !hasLos ? CombatTacticPhase.InCover : CombatTacticPhase.Retreating;
                NpcPanic.FaceToward(npc, tx, ty);
                NpcLocomotion.StepAnim(npc, false, dt);
            }

            return;
        }

        // --- 2. Actively hunkering in cover (cover-peek cycle) ---
        if (brain.CombatPhase == CombatTacticPhase.InCover)
        {
            if (hasLos)
            {
                // Threat flanked our cover! Leave InCover and react immediately.
                brain.CoverHoldTimer = 0f;
                brain.CoverTile = null;
                brain.PeekTile = null;
                brain.CombatPhase = CombatTacticPhase.Peeking;
            }
            else if (brain.CoverHoldTimer > 0f || brain.SuppressionTimer > 0f)
            {
                npc.AimTargetX = null;
                npc.AimTargetY = null;
                NpcMover.ClearPath(npc);
                NpcPanic.FaceToward(npc, tx, ty);
                NpcLocomotion.StepAnim(npc, false, dt);
                return;
            }
            else
            {
                // Cover hold done → peek out to an adjacent LOS-clear tile!
                brain.BurstCountSinceCover = 0;
                if (nav.TryFindPeekTile(curTx, curTy, tx, ty, out var peekTx, out var peekTy))
                {
                    brain.CoverTile = (curTx, curTy);
                    brain.PeekTile = (peekTx, peekTy);
                    brain.CombatPhase = CombatTacticPhase.Peeking;
                    brain.PeekWindowTimer = prof.Style == CombatStyle.Aggressive ? 2.5f : 1.75f;
                    brain.TelegraphTimer = 0f;
                    NpcMover.SetPath(npc, [(peekTx, peekTy)]);
                }
                else
                {
                    brain.CombatPhase = CombatTacticPhase.Flanking;
                    brain.CoverTile = null;
                    brain.PeekTile = null;
                    brain.TacticalRepathCooldown = 0f;
                }
            }
        }

        // --- 3. Moving to directional cover (under suppression, after a burst, or repositioning) ---
        if (brain.CombatPhase == CombatTacticPhase.MovingToCover && brain.CoverTile is { } targetCover)
        {
            var atCover = curTx == targetCover.X && curTy == targetCover.Y;
            if (atCover && !hasLos)
            {
                NpcMover.ClearPath(npc);
                brain.CombatPhase = CombatTacticPhase.InCover;
                brain.CoverHoldTimer = MathF.Max(brain.CoverHoldTimer,
                    brain.SuppressionTimer > 0f ? 1.0f : (preferCover ? 0.95f : 0.6f));
                brain.TelegraphTimer = 0f;
                npc.AimTargetX = null;
                npc.AimTargetY = null;
                NpcPanic.FaceToward(npc, tx, ty);
                NpcLocomotion.StepAnim(npc, false, dt);
                return;
            }

            if (npc.Path.Count > 0)
            {
                npc.AimTargetX = hasLos ? tx : null;
                npc.AimTargetY = hasLos ? ty : null;
                var coverPace = prof.Style == CombatStyle.Aggressive && !legWounded ? MovePace.Sprint : MovePace.Hurry;
                var stuck = NpcLocomotion.StepPath(npc, map, dt, coverPace, peersOnMap, faceMovement: !hasLos);
                if (hasLos)
                    NpcPanic.FaceToward(npc, tx, ty);
                if (stuck)
                {
                    NpcMover.ClearPath(npc);
                    brain.CombatPhase = CombatTacticPhase.Peeking;
                    brain.CoverTile = null;
                }
                else
                {
                    return;
                }
            }
            else if (!hasLos)
            {
                brain.CombatPhase = CombatTacticPhase.InCover;
                brain.CoverHoldTimer = MathF.Max(brain.CoverHoldTimer, 0.7f);
                return;
            }
            else
            {
                brain.CombatPhase = CombatTacticPhase.Peeking;
                brain.CoverTile = null;
            }
        }

        // --- 4. Suppression / post-burst duck into nearby directional cover ---
        var wantsCoverDuck = hasLos &&
                             brain.TacticalRepathCooldown <= 0f &&
                             (brain.SuppressionTimer > 0f ||
                              brain.BurstCountSinceCover >= burstBeforeDuck ||
                              (brain.CoverTile is not null && brain.PeekWindowTimer <= 0f && brain.BurstCountSinceCover > 0));

        if (wantsCoverDuck)
        {
            var maxDuckSteps = brain.SuppressionTimer > 0f ? 6 : 4;
            if (TryDuckToCover(agent, map, nav, scratch, reservations, tx, ty, maxSteps: maxDuckSteps))
            {
                brain.CoverHoldTimer = brain.SuppressionTimer > 0f ? 1.1f : (preferCover ? 0.95f : 0.6f);
                brain.TacticalRepathCooldown = 1.2f;
                brain.BurstCountSinceCover = 0;
                return;
            }
            else if (brain.BurstCountSinceCover >= burstBeforeDuck)
            {
                // No LOS-breaking cover nearby: reset burst counter and laterally reposition instead
                brain.BurstCountSinceCover = 0;
            }
        }

        // --- 5. Clear LOS and within engagement range: telegraph, check friendly fire, shoot! ---
        var maxRange = MathF.Max(rangeMax + 24f, NpcBrain.FightRange);
        var tooClose = dist < rangeMin * 0.72f;
        var tooFar = dist > maxRange;

        if (hasLos && !tooFar)
        {
            // Slight velocity lead for aggressive shooters (clamped so we don't aim into a wall)
            var lead = prof.Style == CombatStyle.Aggressive ? 0.08f : 0f;
            var aimX = tx + threat.LastSeenVelX * lead;
            var aimY = ty + threat.LastSeenVelY * lead;
            if (lead > 0f && !nav.HasClearSight(cx, cy, aimX, aimY))
            {
                aimX = tx;
                aimY = ty;
            }

            // Publish live aim target so gun rendering tracks the real threat (essential for LAN & telegraphing)
            npc.AimTargetX = aimX;
            npc.AimTargetY = aimY;

            // Friendly-fire check: if an ally/civilian stands on the bullet line, sidestep instead of shooting them!
            if (IsAllyInLineOfFire(npc, cx, cy, tx, ty, peersOnMap))
            {
                var perpX = dist > 0.01f ? -dy / dist : 1f;
                var perpY = dist > 0.01f ? dx / dist : 0f;
                if (!NpcLocomotion.StepDirection(npc, map, perpX, perpY, dt, MovePace.Hurry, faceMovement: false))
                    NpcLocomotion.StepDirection(npc, map, -perpX, -perpY, dt, MovePace.Hurry, faceMovement: false);
                NpcPanic.FaceToward(npc, tx, ty);
                return;
            }

            // Step along active flanking/retreat/peek path while keeping weapon trained on threat
            if (npc.Path.Count > 0 &&
                (tooClose ||
                 brain.CombatPhase is CombatTacticPhase.MovingToCover or CombatTacticPhase.Flanking or CombatTacticPhase.Peeking))
            {
                var stepPace = brain.CombatPhase == CombatTacticPhase.Peeking ? MovePace.Hurry : MovePace.Hurry;
                var stuck = NpcLocomotion.StepPath(npc, map, dt, stepPace, peersOnMap, faceMovement: false);
                NpcPanic.FaceToward(npc, tx, ty);
                if (stuck)
                    NpcMover.ClearPath(npc);
            }
            else
            {
                NpcMover.ClearPath(npc);
                NpcPanic.FaceToward(npc, tx, ty);
                NpcLocomotion.StepAnim(npc, false, dt);
                brain.CombatPhase = CombatTacticPhase.Peeking;
            }

            // Aim telegraph: raise & track target cleanly for TelegraphSeconds before first shot
            if (brain.TelegraphTimer < prof.TelegraphSeconds)
            {
                brain.TelegraphTimer += dt;
                return;
            }

            if (npc.FightCooldown <= 0f)
            {
                pendingShots.Add(new ShotRequest(npc.Id, aimX, aimY, prof.WeaponId));
                npc.FightCooldown = prof.FireInterval;
                brain.MagShotsLeft--;
                brain.BurstCountSinceCover++;

                if (brain.MagShotsLeft <= 0)
                {
                    brain.ReloadTimer = prof.ReloadSeconds;
                    brain.TelegraphTimer = 0f;
                    brain.TacticalRepathCooldown = 0f;
                    brain.BurstCountSinceCover = 0;
                }
                else if (brain.BurstCountSinceCover >= burstBeforeDuck &&
                         TryDuckToCover(agent, map, nav, scratch, reservations, tx, ty, maxSteps: 5))
                {
                    brain.CoverHoldTimer = preferCover ? 0.95f : 0.6f;
                    brain.TacticalRepathCooldown = 1.1f;
                    brain.BurstCountSinceCover = 0;
                }
                else if (brain.TacticalRepathCooldown <= 0f)
                {
                    // Reposition laterally / flank / step into directional cover to avoid static standoffs
                    if (TryPlanCoverOrVantage(agent, map, nav, scratch, reservations, tx, ty,
                            preferCover: tooClose || preferCover, rangeMin, rangeMax, peersOnMap))
                    {
                        brain.TacticalRepathCooldown = prof.Style == CombatStyle.Aggressive ? 1.6f : 1.8f;
                    }
                }
            }

            return;
        }

        // --- 6. No clear LOS or out of range → reset telegraph and maneuver into a flanking angle / vantage ---
        brain.TelegraphTimer = MathF.Max(0f, brain.TelegraphTimer - dt * 2f);
        npc.AimTargetX = hasLos ? tx : null;
        npc.AimTargetY = hasLos ? ty : null;

        if (npc.Path.Count == 0 || npc.NeedsRepath || brain.TacticalRepathCooldown <= 0f)
        {
            npc.NeedsRepath = false;
            brain.TacticalRepathCooldown = 0.85f;
            if (!TryPlanCoverOrVantage(agent, map, nav, scratch, reservations, tx, ty,
                    preferCover: preferCover, rangeMin, rangeMax, peersOnMap))
            {
                // Fallback: path directly toward threat's LKP
                var (gx, gy) = nav.ResolveWalkable((int)(tx / ts), (int)(ty / ts));
                var path = scratch.PathBuffer;
                if (AStarPathfinder.FindPath(nav, scratch, curTx, curTy, gx, gy, path, useTerrainCosts: false))
                {
                    AStarPathfinder.SmoothTilePath(nav, curTx, curTy, path);
                    brain.CombatPhase = CombatTacticPhase.AdvancingLkp;
                    NpcMover.SetPath(npc, path);
                }
            }
        }

        if (npc.Path.Count > 0)
        {
            var chasePace = prof.Style == CombatStyle.Aggressive || weaponKind == WeaponClassKind.Shotgun
                ? MovePace.Sprint
                : MovePace.Hurry;
            var stuck = NpcLocomotion.StepPath(npc, map, dt, chasePace, peersOnMap);
            if (stuck)
            {
                npc.NeedsRepath = true;
                brain.TacticalRepathCooldown = 0f;
            }
        }
        else
        {
            NpcPanic.FaceToward(npc, tx, ty);
            NpcLocomotion.StepAnim(npc, false, dt);
        }
    }

    /// <summary>
    /// Active LKP pursuit &amp; sweep after losing LOS. Aggressive NPCs sprint to LKP and push further
    /// along the target's last-seen escape velocity to flush corners before pursuit eventually dies out.
    /// </summary>
    public static void TickSearch(
        NpcAgent agent,
        ThreatRecord threat,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        float dt,
        IReadOnlyList<Entities.Npc>? peersOnMap)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;
        var isAggro = agent.Combat.Style == CombatStyle.Aggressive;
        brain.StatusIcon = isAggro ? NpcStatusIcon.Exclaim : NpcStatusIcon.Question;
        brain.CombatPhase = CombatTacticPhase.AdvancingLkp;

        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        var (fx, fy) = PerceptionSystem.FacingVector(npc.Facing);
        npc.AimTargetX = cx + fx * 48f;
        npc.AimTargetY = cy + fy * 48f;

        var (gx, gy) = nav.ResolveWalkable((int)(threat.LastSeenX / ts), (int)(threat.LastSeenY / ts));
        var curTx = npc.TileX(ts);
        var curTy = npc.TileY(ts);
        var atLkp = Math.Abs(curTx - gx) + Math.Abs(curTy - gy) <= 1;

        if (atLkp)
        {
            // Aggressive pursuer reached LKP without spotting target: project along target's escape direction!
            if (isAggro && !brain.SearchExtrapolated)
            {
                brain.SearchExtrapolated = true;
                var vx = threat.LastSeenVelX;
                var vy = threat.LastSeenVelY;
                var vLen = MathF.Sqrt(vx * vx + vy * vy);
                if (vLen < 1f)
                {
                    vx = fx;
                    vy = fy;
                    vLen = 1f;
                }

                var projTx = Math.Clamp(gx + (int)MathF.Round((vx / vLen) * 6f), 0, map.Width - 1);
                var projTy = Math.Clamp(gy + (int)MathF.Round((vy / vLen) * 6f), 0, map.Height - 1);
                var (px, py) = nav.ResolveWalkable(projTx, projTy, maxRadius: 4);
                threat.LastSeenX = px * ts + ts * 0.5f;
                threat.LastSeenY = py * ts + ts * 0.5f;
                var sweepPath = scratch.PathBuffer;
                if (AStarPathfinder.FindPath(nav, scratch, curTx, curTy, px, py, sweepPath, useTerrainCosts: false))
                {
                    AStarPathfinder.SmoothTilePath(nav, curTx, curTy, sweepPath);
                    NpcMover.SetPath(npc, sweepPath);
                    return;
                }
            }

            NpcMover.ClearPath(npc);
            // Glance left/right around the corner while SearchTimer runs out
            var sweep = (int)(brain.SearchTimer * 1.4f) % 4;
            npc.Facing = (Facing)sweep;
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        if (npc.Path.Count == 0 || npc.NeedsRepath)
        {
            npc.NeedsRepath = false;
            var path = scratch.PathBuffer;
            if (AStarPathfinder.FindPath(nav, scratch, curTx, curTy, gx, gy, path, useTerrainCosts: false))
            {
                AStarPathfinder.SmoothTilePath(nav, curTx, curTy, path);
                NpcMover.SetPath(npc, path);
            }
        }

        if (npc.Path.Count > 0)
        {
            var searchPace = isAggro ? MovePace.Sprint : MovePace.Hurry;
            var stuck = NpcLocomotion.StepPath(npc, map, dt, searchPace, peersOnMap);
            if (stuck)
                NpcMover.ClearPath(npc);
        }
        else
        {
            NpcPanic.FaceToward(npc, threat.LastSeenX, threat.LastSeenY);
            NpcLocomotion.StepAnim(npc, false, dt);
        }
    }

    /// <summary>Stoic reaction for Ignore NPCs: glance toward disturbance.</summary>
    public static void TickStoicReact(
        NpcAgent agent,
        TileMap map,
        float threatX,
        float threatY,
        float dt)
    {
        var npc = agent.Entity;
        NpcMover.ClearPath(npc);
        NpcPanic.FaceToward(npc, threatX, threatY);
        NpcLocomotion.StepAnim(npc, false, dt);
        agent.Brain.StatusIcon = NpcStatusIcon.None;
    }

    internal static bool TryDuckToCover(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        TacticalReservations reservations,
        float threatX,
        float threatY,
        int maxSteps)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);

        // Reuse remembered cover tile if it is still right next to us and still breaks LOS!
        if (brain.CoverTile is { } prev &&
            Math.Abs(prev.X - sx) + Math.Abs(prev.Y - sy) <= 2 &&
            !nav.IsBlocked(prev.X, prev.Y) &&
            nav.HasCoverAgainst(prev.X, prev.Y, threatX, threatY))
        {
            var (pwx, pwy) = nav.TileCenter(prev.X, prev.Y);
            if (!nav.HasClearSight(threatX, threatY, pwx, pwy))
            {
                brain.CombatPhase = CombatTacticPhase.MovingToCover;
                if (prev.X != sx || prev.Y != sy)
                    NpcMover.SetPath(npc, [(prev.X, prev.Y)]);
                return true;
            }
        }

        return TryPlanCoverTile(agent, map, nav, scratch, reservations, threatX, threatY, maxSteps);
    }

    private static bool TryPlanCoverTile(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        TacticalReservations reservations,
        float threatX,
        float threatY,
        int maxSteps = TacticalFloodRadius)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var reachable = scratch.FloodBuffer;
        TacticalField.Flood(nav, scratch, sx, sy, Math.Min(maxSteps, TacticalFloodRadius), reachable);

        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;
        (int X, int Y)? bestPeek = null;

        for (var i = 1; i < reachable.Count; i++)
        {
            var r = reachable[i];
            if (!nav.HasCoverAgainst(r.X, r.Y, threatX, threatY))
                continue;
            if (reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;

            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            var dist = MathF.Sqrt((wx - threatX) * (wx - threatX) + (wy - threatY) * (wy - threatY));
            var score = 100f - r.Steps * 11f - MathF.Abs(dist - agent.Combat.PreferredRangeMax) * 0.22f;
            if (score + 45f <= bestScore)
                continue;

            if (nav.HasClearSight(threatX, threatY, wx, wy))
                continue; // must actually break LOS from threat

            // Strongly prefer cover corners that have a 1-step peek tile back onto the target!
            var hasPeek = nav.TryFindPeekTile(r.X, r.Y, threatX, threatY, out var ptx, out var pty);
            if (hasPeek)
                score += 45f;

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
                bestPeek = hasPeek ? (ptx, pty) : null;
            }
        }

        if (bestIdx <= 0)
            return false;

        var chosen = reachable[bestIdx];
        reservations.ReleaseAllFor(npc.Id);
        reservations.Claim(map.Id, chosen.X, chosen.Y, npc.Id);
        brain.ClaimedTile = (chosen.X, chosen.Y);
        brain.CoverTile = (chosen.X, chosen.Y);
        brain.PeekTile = bestPeek;
        brain.CombatPhase = CombatTacticPhase.MovingToCover;
        var path = scratch.PathBuffer;
        TacticalField.ReconstructPath(reachable, bestIdx, path);
        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
        NpcMover.SetPath(npc, path);
        return true;
    }

    private static bool TryPlanCoverOrVantage(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        TacticalReservations reservations,
        float threatX,
        float threatY,
        bool preferCover,
        float rangeMin,
        float rangeMax,
        IReadOnlyList<Entities.Npc>? peersOnMap)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var reachable = scratch.FloodBuffer;
        TacticalField.Flood(nav, scratch, sx, sy, TacticalFloodRadius, reachable);

        // Gather bearings of other living fighters around the threat for true angular flanking & spacing.
        Span<float> allyAngles = stackalloc float[16];
        var allyAngleCount = CollectFightingAllyAngles(npc, threatX, threatY, peersOnMap, allyAngles);
        var role = brain.IsPoliceOfficer ? brain.SquadRole : (PoliceRole?)null;

        var idealRange = (rangeMin + rangeMax) * 0.5f;
        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;
        (int X, int Y)? bestAdjacentCover = null;

        for (var i = 1; i < reachable.Count; i++)
        {
            var r = reachable[i];
            if (reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;

            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            var dist = MathF.Sqrt((wx - threatX) * (wx - threatX) + (wy - threatY) * (wy - threatY));
            if (dist < rangeMin * 0.55f || dist > rangeMax + 44f)
                continue;

            var score = 100f - MathF.Abs(dist - idealRange) * 0.55f - r.Steps * 5.2f;

            // Directional cover reward (facing threat, not merely any adjacent wall)
            if (nav.HasCoverAgainst(r.X, r.Y, threatX, threatY))
                score += preferCover ? 38f : 22f;
            else if (nav.HasAnyCover(r.X, r.Y))
                score += 6f;

            // True angular squad flanking & anti-bunching around the threat
            if (allyAngleCount > 0)
            {
                var candAngle = MathF.Atan2(wy - threatY, wx - threatX);
                var minGap = MinAngleGap(candAngle, allyAngles[..allyAngleCount]);
                if (minGap < 0.35f)
                {
                    score -= 26f * (1f - minGap / 0.35f);
                }
                else
                {
                    var flankBonus = role == PoliceRole.Flanker ? 46f : 22f;
                    var idealFlank = Math.Clamp((minGap - 0.35f) / 1.25f, 0f, 1f);
                    score += flankBonus * idealFlank;
                }
            }
            else if (r.Steps >= 2)
            {
                score += 8f;
            }

            // Police squad role tactical specialization
            if (role == PoliceRole.Interceptor)
                score += MathF.Max(0f, (rangeMax - dist) * 0.18f);

            var maxAdjCoverBonus = (preferCover ? 28f : 16f) + (role == PoliceRole.Sweeper ? 18f : 0f);
            if (score + maxAdjCoverBonus <= bestScore)
                continue;

            if (!nav.HasClearSight(wx, wy, threatX, threatY))
                continue;

            // Peek-corner reward: an adjacent tile provides full LOS-breaking directional cover!
            (int X, int Y)? adjCover = null;
            if (TryFindAdjacentCoverTile(nav, r.X, r.Y, threatX, threatY, out var covX, out var covY))
            {
                score += maxAdjCoverBonus;
                adjCover = (covX, covY);
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
                bestAdjacentCover = adjCover;
            }
        }

        if (bestIdx <= 0)
            return false;

        var chosen = reachable[bestIdx];
        reservations.ReleaseAllFor(npc.Id);
        reservations.Claim(map.Id, chosen.X, chosen.Y, npc.Id);
        brain.ClaimedTile = (chosen.X, chosen.Y);
        brain.CoverTile = bestAdjacentCover;
        brain.PeekTile = bestAdjacentCover is not null ? (chosen.X, chosen.Y) : null;
        brain.CombatPhase = preferCover && bestAdjacentCover is not null
            ? CombatTacticPhase.Peeking
            : CombatTacticPhase.Flanking;
        brain.PeekWindowTimer = agent.Combat.Style == CombatStyle.Aggressive ? 2.4f : 1.75f;

        var path = scratch.PathBuffer;
        TacticalField.ReconstructPath(reachable, bestIdx, path);
        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
        NpcMover.SetPath(npc, path);
        return true;
    }

    private static bool TryFindAdjacentCoverTile(
        NavGrid nav,
        int tx,
        int ty,
        float threatX,
        float threatY,
        out int coverX,
        out int coverY)
    {
        ReadOnlySpan<(int dx, int dy)> dirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        foreach (var (dx, dy) in dirs)
        {
            var nx = tx + dx;
            var ny = ty + dy;
            if (nav.IsBlocked(nx, ny))
                continue;
            if (!nav.HasCoverAgainst(nx, ny, threatX, threatY))
                continue;
            var (wx, wy) = nav.TileCenter(nx, ny);
            if (!nav.HasClearSight(threatX, threatY, wx, wy))
            {
                coverX = nx;
                coverY = ny;
                return true;
            }
        }

        coverX = tx;
        coverY = ty;
        return false;
    }

    private static int CollectFightingAllyAngles(
        Entities.Npc self,
        float threatX,
        float threatY,
        IReadOnlyList<Entities.Npc>? peers,
        Span<float> outAngles)
    {
        if (peers is null || peers.Count <= 1)
            return 0;

        var count = 0;
        for (var i = 0; i < peers.Count && count < outAngles.Length; i++)
        {
            var other = peers[i];
            if (ReferenceEquals(other, self) || other.IsDead || other.Panic != PanicKind.Fight || !other.Alerted)
                continue;
            var ox = other.X + Entities.Npc.BodyWidth * 0.5f;
            var oy = other.Y + Entities.Npc.BodyHeight * 0.5f;
            outAngles[count++] = MathF.Atan2(oy - threatY, ox - threatX);
        }

        return count;
    }

    private static float MinAngleGap(float angle, ReadOnlySpan<float> others)
    {
        var best = MathF.PI;
        for (var i = 0; i < others.Length; i++)
        {
            var diff = MathF.Abs(angle - others[i]);
            if (diff > MathF.PI)
                diff = MathF.Tau - diff;
            if (diff < best)
                best = diff;
        }

        return best;
    }

    private enum WeaponClassKind { Pistol, Shotgun, Rifle }

    private static WeaponClassKind ClassifyWeapon(string? weaponId)
    {
        if (string.IsNullOrWhiteSpace(weaponId))
            return WeaponClassKind.Pistol;
        if (weaponId.Contains("shotgun", StringComparison.OrdinalIgnoreCase))
            return WeaponClassKind.Shotgun;
        if (weaponId.Contains("rifle", StringComparison.OrdinalIgnoreCase) ||
            weaponId.Contains("smg", StringComparison.OrdinalIgnoreCase) ||
            weaponId.Contains("lmg", StringComparison.OrdinalIgnoreCase) ||
            weaponId.Contains("val", StringComparison.OrdinalIgnoreCase) ||
            weaponId.Contains("sniper", StringComparison.OrdinalIgnoreCase))
            return WeaponClassKind.Rifle;
        return WeaponClassKind.Pistol;
    }

    private static (float Min, float Max) EffectiveRanges(
        CombatProfile prof,
        WeaponClassKind weaponKind,
        PoliceRole? role,
        bool legWounded)
    {
        var min = prof.PreferredRangeMin;
        var max = prof.PreferredRangeMax;

        if (weaponKind == WeaponClassKind.Shotgun)
        {
            min *= 0.72f;
            max *= 0.80f;
        }
        else if (weaponKind == WeaponClassKind.Rifle)
        {
            min *= 1.08f;
            max *= 1.15f;
        }

        if (role == PoliceRole.Interceptor)
        {
            min *= 0.78f;
            max *= 0.84f;
        }
        else if (role == PoliceRole.Sweeper)
        {
            min *= 1.12f;
            max *= 1.18f;
        }

        if (legWounded)
            max *= 1.15f;

        return (MathF.Max(24f, min), MathF.Max(min + 24f, max));
    }

    private static int BurstLimitFor(CombatStyle style, WeaponClassKind weaponKind, PoliceRole? role)
    {
        var baseLimit = weaponKind switch
        {
            WeaponClassKind.Shotgun => 2,
            WeaponClassKind.Rifle => 4,
            _ => 3
        };
        if (style == CombatStyle.Defensive || role == PoliceRole.Sweeper)
            baseLimit = Math.Max(2, baseLimit - 1);
        return baseLimit;
    }

    /// <summary>True if another living NPC sits directly along the firing segment toward (targetX, targetY).</summary>
    public static bool IsAllyInLineOfFire(
        Entities.Npc shooter,
        float ox,
        float oy,
        float tx,
        float ty,
        IReadOnlyList<Entities.Npc>? peersOnMap)
    {
        if (peersOnMap is null || peersOnMap.Count <= 1)
            return false;

        for (var i = 0; i < peersOnMap.Count; i++)
        {
            var other = peersOnMap[i];
            if (ReferenceEquals(other, shooter) || other.IsDead)
                continue;
            // Expand slightly (+2px margin) so bullets with slight spread don't clip allies.
            if (BulletSweep.SegmentAabb(
                    ox, oy, tx, ty,
                    other.X - 2f, other.Y - 2f,
                    Entities.Npc.BodyWidth + 4f, Entities.Npc.BodyHeight + 4f,
                    out var t, out _, out _) && t > 0.05f && t < 0.95f)
            {
                return true;
            }
        }

        return false;
    }
}
