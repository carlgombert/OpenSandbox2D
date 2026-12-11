using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.World;

namespace FreeTown.NpcAi;

/// <summary>
/// Tactical combat controller for fighting NPCs (defensive & aggressive archetypes):
/// - Claims cover tiles via <see cref="TacticalField.Flood"/> + <see cref="TacticalReservations"/>
/// - Maintains preferred engagement range and repositions laterally/flanks
/// - Readable aim telegraph before firing + magazine/reload pacing
/// - Friendly-fire ray check (sidesteps rather than shooting through allies/civilians)
/// - Searches Last Known Position when the player breaks LOS, then cleanly lets pursuit die out.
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
            FleeTactics.TickFlee(agent, map, nav, scratch, worldGraph, threat.LastSeenX, threat.LastSeenY, dt,
                peersOnMap, mapLookup, navCache, doorEvents, social, rng, barkPacer, players);
            return;
        }

        brain.StatusIcon = NpcStatusIcon.Exclaim;
        brain.TacticalRepathCooldown = MathF.Max(0f, brain.TacticalRepathCooldown - dt);
        brain.PhaseTimer = MathF.Max(0f, brain.PhaseTimer - dt);
        npc.FightCooldown = MathF.Max(0f, npc.FightCooldown - dt);

        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        var tx = threat.LastSeenX;
        var ty = threat.LastSeenY;
        var dx = tx - cx;
        var dy = ty - cy;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        var hasLos = threat.HasDirectLos && nav.HasClearSight(cx, cy, tx, ty);

        // Reload handling: duck behind cover while reloading!
        if (brain.ReloadTimer > 0f)
        {
            brain.ReloadTimer = MathF.Max(0f, brain.ReloadTimer - dt);
            if (brain.ReloadTimer <= 0f)
                brain.MagShotsLeft = prof.BurstMagSize;

            if (npc.Path.Count == 0 && brain.TacticalRepathCooldown <= 0f)
            {
                if (TryPlanCoverTile(agent, map, nav, scratch, reservations, tx, ty))
                    brain.TacticalRepathCooldown = 1.0f;
            }

            if (npc.Path.Count > 0)
                NpcLocomotion.StepPath(npc, map, dt, MovePace.Hurry, peersOnMap);
            else
            {
                NpcPanic.FaceToward(npc, tx, ty);
                NpcLocomotion.StepAnim(npc, false, dt);
            }

            return;
        }

        // If we have clear LOS and are within engagement range: telegraph, check friendly fire, shoot!
        var maxRange = MathF.Max(prof.PreferredRangeMax + 24f, NpcBrain.FightRange);
        var tooClose = dist < prof.PreferredRangeMin * 0.72f;
        var tooFar = dist > maxRange;

        if (hasLos && !tooFar)
        {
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

            // If we're actively moving into cover or backing off from point-blank, step along path while facing threat
            if (npc.Path.Count > 0 && (tooClose || brain.CombatPhase == CombatTacticPhase.MovingToCover))
            {
                var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Hurry, peersOnMap, faceMovement: false);
                NpcPanic.FaceToward(npc, tx, ty);
                if (stuck)
                    NpcMover.ClearPath(npc);
            }
            else
            {
                // Hold firing stance & telegraph before firing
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
                // Slight velocity lead for aggressive shooters
                var lead = prof.Style == CombatStyle.Aggressive ? 0.08f : 0f;
                var aimX = tx + threat.LastSeenVelX * lead;
                var aimY = ty + threat.LastSeenVelY * lead;
                pendingShots.Add(new ShotRequest(npc.Id, aimX, aimY, prof.WeaponId));
                npc.FightCooldown = prof.FireInterval;
                brain.MagShotsLeft--;

                if (brain.MagShotsLeft <= 0)
                {
                    brain.ReloadTimer = prof.ReloadSeconds;
                    brain.TelegraphTimer = 0f;
                    brain.TacticalRepathCooldown = 0f;
                }
                else if (brain.TacticalRepathCooldown <= 0f)
                {
                    // Reposition after firing to stay dynamic (seek cover or flank)
                    if (tooClose || prof.Style == CombatStyle.Defensive)
                    {
                        if (TryPlanCoverOrVantage(agent, map, nav, scratch, reservations, tx, ty, preferCover: true))
                            brain.TacticalRepathCooldown = 1.6f;
                    }
                    else if (prof.Style == CombatStyle.Aggressive)
                    {
                        if (TryPlanCoverOrVantage(agent, map, nav, scratch, reservations, tx, ty, preferCover: false))
                            brain.TacticalRepathCooldown = 1.8f;
                    }
                }
            }

            return;
        }

        // No clear LOS or out of range → reset telegraph and maneuver into a firing angle / flank!
        brain.TelegraphTimer = MathF.Max(0f, brain.TelegraphTimer - dt * 2f);

        if (npc.Path.Count == 0 || npc.NeedsRepath || brain.TacticalRepathCooldown <= 0f)
        {
            npc.NeedsRepath = false;
            brain.TacticalRepathCooldown = 0.9f;
            if (!TryPlanCoverOrVantage(agent, map, nav, scratch, reservations, tx, ty, preferCover: prof.Style == CombatStyle.Defensive))
            {
                // Fallback: path directly toward threat's LKP
                var ts = map.TileSize;
                var (gx, gy) = nav.ResolveWalkable((int)(tx / ts), (int)(ty / ts));
                var path = new List<(int X, int Y)>();
                if (AStarPathfinder.FindPath(nav, scratch, npc.TileX(ts), npc.TileY(ts), gx, gy, path, useTerrainCosts: false))
                {
                    brain.CombatPhase = CombatTacticPhase.AdvancingLkp;
                    NpcMover.SetPath(npc, path);
                }
            }
        }

        if (npc.Path.Count > 0)
        {
            var chasePace = prof.Style == CombatStyle.Aggressive ? MovePace.Sprint : MovePace.Hurry;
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

        var (gx, gy) = nav.ResolveWalkable((int)(threat.LastSeenX / ts), (int)(threat.LastSeenY / ts));
        var atLkp = Math.Abs(npc.TileX(ts) - gx) + Math.Abs(npc.TileY(ts) - gy) <= 1;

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
                    var (fx, fy) = PerceptionSystem.FacingVector(npc.Facing);
                    vx = fx;
                    vy = fy;
                    vLen = 1f;
                }

                var projTx = Math.Clamp(gx + (int)MathF.Round((vx / vLen) * 6f), 0, map.Width - 1);
                var projTy = Math.Clamp(gy + (int)MathF.Round((vy / vLen) * 6f), 0, map.Height - 1);
                var (px, py) = nav.ResolveWalkable(projTx, projTy, maxRadius: 4);
                threat.LastSeenX = px * ts + ts * 0.5f;
                threat.LastSeenY = py * ts + ts * 0.5f;
                var sweepPath = new List<(int X, int Y)>();
                if (AStarPathfinder.FindPath(nav, scratch, npc.TileX(ts), npc.TileY(ts), px, py, sweepPath, useTerrainCosts: false))
                {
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
            var path = new List<(int X, int Y)>();
            if (AStarPathfinder.FindPath(nav, scratch, npc.TileX(ts), npc.TileY(ts), gx, gy, path, useTerrainCosts: false))
                NpcMover.SetPath(npc, path);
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

    /// <summary>Stoic reaction for Ignore NPCs: glance toward disturbance, step 1 tile out of direct fire if needed.</summary>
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

    private static bool TryPlanCoverTile(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        TacticalReservations reservations,
        float threatX,
        float threatY)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var reachable = new List<ReachableTile>(TacticalFloodRadius * TacticalFloodRadius * 2);
        TacticalField.Flood(nav, scratch, sx, sy, TacticalFloodRadius, reachable);

        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;
        for (var i = 1; i < reachable.Count; i++)
        {
            var r = reachable[i];
            if (!nav.HasAnyCover(r.X, r.Y))
                continue;
            if (reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;

            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            if (nav.HasClearSight(threatX, threatY, wx, wy))
                continue; // must actually break LOS from threat

            var dist = MathF.Sqrt((wx - threatX) * (wx - threatX) + (wy - threatY) * (wy - threatY));
            var score = 100f - r.Steps * 10f - MathF.Abs(dist - agent.Combat.PreferredRangeMax) * 0.25f;
            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        if (bestIdx <= 0)
            return false;

        var chosen = reachable[bestIdx];
        reservations.ReleaseAllFor(npc.Id);
        reservations.Claim(map.Id, chosen.X, chosen.Y, npc.Id);
        brain.ClaimedTile = (chosen.X, chosen.Y);
        brain.CombatPhase = CombatTacticPhase.MovingToCover;
        var path = new List<(int X, int Y)>(chosen.Steps);
        TacticalField.ReconstructPath(reachable, bestIdx, path);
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
        bool preferCover)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var prof = agent.Combat;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var reachable = new List<ReachableTile>(TacticalFloodRadius * TacticalFloodRadius * 2);
        TacticalField.Flood(nav, scratch, sx, sy, TacticalFloodRadius, reachable);

        var idealRange = (prof.PreferredRangeMin + prof.PreferredRangeMax) * 0.5f;
        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;

        for (var i = 1; i < reachable.Count; i++)
        {
            var r = reachable[i];
            if (reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;

            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            var dist = MathF.Sqrt((wx - threatX) * (wx - threatX) + (wy - threatY) * (wy - threatY));
            if (dist < prof.PreferredRangeMin * 0.55f || dist > prof.PreferredRangeMax + 40f)
                continue;

            var clearShot = nav.HasClearSight(wx, wy, threatX, threatY);
            if (!clearShot)
                continue;

            var score = 100f - MathF.Abs(dist - idealRange) * 0.55f - r.Steps * 5.5f;
            if (nav.HasAnyCover(r.X, r.Y))
                score += preferCover ? 34f : 18f;

            // Bonus for flanking off-axis from our current position (prevents static standoffs)
            if (r.Steps >= 2)
                score += 8f;

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        if (bestIdx <= 0)
            return false;

        var chosen = reachable[bestIdx];
        reservations.ReleaseAllFor(npc.Id);
        reservations.Claim(map.Id, chosen.X, chosen.Y, npc.Id);
        brain.ClaimedTile = (chosen.X, chosen.Y);
        brain.CombatPhase = preferCover && nav.HasAnyCover(chosen.X, chosen.Y)
            ? CombatTacticPhase.MovingToCover
            : CombatTacticPhase.Flanking;

        var path = new List<(int X, int Y)>(chosen.Steps);
        TacticalField.ReconstructPath(reachable, bestIdx, path);
        NpcMover.SetPath(npc, path);
        return true;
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
