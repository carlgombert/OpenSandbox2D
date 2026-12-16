using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Expressive civilian panic behavior:
/// 1. Single-flood escape scoring that breaks LOS, avoids running past the threat, and
///    actively prefers fleeing THROUGH nearby doors into safe interiors.
/// 2. Shelters briefly indoors until panic dies out, then walks back to schedule.
/// 3. Cowers in place if truly cornered with no safer tile.
/// Pure C#.
/// </summary>
public static class FleeTactics
{
    public const int FleeFloodRadius = 11;
    public const float IndoorsHideSeconds = 22.0f;
    public const float DoorEscapeBonus = 220f * 220f;

    public static void TickFlee(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        WorldNavGraph worldGraph,
        float threatX,
        float threatY,
        float dt,
        IReadOnlyList<Entities.Npc>? peersOnMap,
        Func<string, TileMap?> mapLookup,
        NavGridCache navCache,
        List<NpcDoorEvent> doorEvents,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer = null,
        IReadOnlyList<PlayerObservation>? players = null)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;

        brain.TacticalRepathCooldown = MathF.Max(0f, brain.TacticalRepathCooldown - dt);

        // If already sheltering indoors away from the threat, wait safely until panic decays.
        if (brain.EscapedIndoors)
        {
            NpcMover.ClearPath(npc);
            NpcLocomotion.StepAnim(npc, false, dt);
            brain.CombatPhase = CombatTacticPhase.InCover;
            brain.StatusIcon = NpcStatusIcon.Exclaim;
            return;
        }

        // If we are running for a door and have arrived at its apron, duck inside!
        if (brain.FleeingToDoor && !string.IsNullOrWhiteSpace(brain.FleeDoorTargetMap))
        {
            var doorDist = Math.Abs(sx - brain.FleeDoorX) + Math.Abs(sy - brain.FleeDoorY);
            if (doorDist <= 1 || (doorDist <= 2 && npc.Path.Count == 0))
            {
                DuckThroughDoor(agent, map, mapLookup, navCache, doorEvents);
                return;
            }
        }

        // Stay committed to a door sprint unless path cleared or repath forced (avoids dithering near doorway)
        var needPlan = npc.Path.Count == 0 || npc.NeedsRepath || (!brain.FleeingToDoor && brain.TacticalRepathCooldown <= 0f);
        if (needPlan)
        {
            npc.NeedsRepath = false;
            brain.TacticalRepathCooldown = 0.75f;
            PlanEscape(agent, map, nav, scratch, worldGraph, sx, sy, cx, cy, threatX, threatY, social, rng, barkPacer, players);
        }

        if (brain.CombatPhase == CombatTacticPhase.Cowering)
        {
            NpcMover.ClearPath(npc);
            NpcPanic.FaceToward(npc, threatX, threatY);
            NpcLocomotion.StepAnim(npc, false, dt);
            brain.StatusIcon = NpcStatusIcon.Cower;
            return;
        }

        brain.StatusIcon = NpcStatusIcon.Exclaim;
        var stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Sprint, peersOnMap);
        if (stuck)
        {
            npc.NeedsRepath = true;
            brain.TacticalRepathCooldown = 0f;
        }

        // Re-check door arrival after stepping
        if (brain.FleeingToDoor && !string.IsNullOrWhiteSpace(brain.FleeDoorTargetMap))
        {
            var nsx = npc.TileX(ts);
            var nsy = npc.TileY(ts);
            if (Math.Abs(nsx - brain.FleeDoorX) + Math.Abs(nsy - brain.FleeDoorY) <= 1)
                DuckThroughDoor(agent, map, mapLookup, navCache, doorEvents);
        }
    }

    private static void PlanEscape(
        NpcAgent agent,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        WorldNavGraph worldGraph,
        int sx,
        int sy,
        float cx,
        float cy,
        float threatX,
        float threatY,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer = null,
        IReadOnlyList<PlayerObservation>? players = null)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var reachable = scratch.FloodBuffer;
        TacticalField.Flood(nav, scratch, sx, sy, FleeFloodRadius, reachable);

        var curDist2 = (cx - threatX) * (cx - threatX) + (cy - threatY) * (cy - threatY);
        var curHasLos = nav.HasClearSight(threatX, threatY, cx, cy);

        // Index reachable door aprons (if this NPC can flee through doors)
        var doorByApron = new Dictionary<(int X, int Y), TravelLeg>();
        if (agent.Combat.FleeThroughDoors)
        {
            var doors = worldGraph.DoorsOn(map.Id, id => string.Equals(id, map.Id, StringComparison.OrdinalIgnoreCase) ? map : null);
            for (var i = 0; i < doors.Count; i++)
            {
                var d = doors[i];
                var doorObj = new Door(d.ExitX, d.ExitY, d.ToMap, d.ArriveX, d.ArriveY);
                if (!nav.TryGetDoorApproach(doorObj, out var ax, out var ay))
                    continue;
                doorByApron[(ax, ay)] = d;
            }
        }

        // Direction from NPC toward threat (to penalize running INTO the shooter)
        var toThreatX = threatX - cx;
        var toThreatY = threatY - cy;
        var toThreatLen = MathF.Sqrt(toThreatX * toThreatX + toThreatY * toThreatY);
        if (toThreatLen > 0.01f)
        {
            toThreatX /= toThreatLen;
            toThreatY /= toThreatLen;
        }

        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;
        TravelLeg? bestDoor = null;

        for (var i = 1; i < reachable.Count; i++)
        {
            var r = reachable[i];
            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            var ddx = wx - threatX;
            var ddy = wy - threatY;
            var dist2 = ddx * ddx + ddy * ddy;

            var score = dist2;

            // Penalize paths that start out moving toward the threat
            var mvX = wx - cx;
            var mvY = wy - cy;
            var mvLen = MathF.Sqrt(mvX * mvX + mvY * mvY);
            var towardThreatDot = mvLen > 1f ? ((mvX / mvLen) * toThreatX + (mvY / mvLen) * toThreatY) : 0f;
            if (towardThreatDot > 0.35f)
                score -= towardThreatDot * 95f * 95f;

            // Strongly prefer fleeing through nearby safe doors (especially from outdoors into an interior!)
            TravelLeg? doorHere = null;
            if (doorByApron.TryGetValue((r.X, r.Y), out var leg))
            {
                // Only use a door if it isn't directly behind the shooter (running straight at the gun).
                var doorSafe = towardThreatDot < 0.45f || dist2 >= curDist2 * 0.8f;
                if (doorSafe)
                {
                    var isInteriorDest = leg.ToMap.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
                    // Prefer escaping outdoors→indoors, or escaping an interior when the shooter is inside with you!
                    var doorBonus = isInteriorDest ? DoorEscapeBonus : DoorEscapeBonus * 0.85f;
                    // Closer reachable doors beat far-away ones
                    doorBonus -= r.Steps * 220f;
                    score += doorBonus;
                    doorHere = leg;
                }
            }

            // Prune expensive LOS raycast when even the full LOS-break bonus cannot beat bestScore
            const float losBreakBonus = 90f * 90f;
            if (score + losBreakBonus <= bestScore)
                continue;

            // Big reward for breaking line of sight behind a building/wall
            if (!nav.HasClearSight(threatX, threatY, wx, wy))
                score += losBreakBonus;

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
                bestDoor = doorHere;
            }
        }

        if (bestIdx <= 0)
        {
            EnterCower(agent, social, rng, barkPacer, players);
            return;
        }

        // Check if we're genuinely cornered: best tile isn't a door, doesn't gain distance, and doesn't break LOS.
        var picked = reachable[bestIdx];
        var (px, py) = nav.TileCenter(picked.X, picked.Y);
        var pickedDist2 = (px - threatX) * (px - threatX) + (py - threatY) * (py - threatY);
        var pickedBreaksLos = !nav.HasClearSight(threatX, threatY, px, py);
        if (bestDoor is null && pickedDist2 <= curDist2 + 12f * 12f && !(curHasLos && pickedBreaksLos))
        {
            EnterCower(agent, social, rng, barkPacer, players);
            return;
        }

        brain.CombatPhase = CombatTacticPhase.Retreating;
        if (bestDoor is { } door)
        {
            brain.FleeingToDoor = true;
            brain.FleeDoorTargetMap = door.ToMap;
            brain.FleeDoorX = door.ExitX;
            brain.FleeDoorY = door.ExitY;
            brain.FleeDoorSpawnX = door.ArriveX;
            brain.FleeDoorSpawnY = door.ArriveY;
        }
        else
        {
            brain.FleeingToDoor = false;
            brain.FleeDoorTargetMap = null;
        }

        var path = scratch.PathBuffer;
        TacticalField.ReconstructPath(reachable, bestIdx, path);
        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
        NpcMover.SetPath(npc, path);
    }

    private static void DuckThroughDoor(
        NpcAgent agent,
        TileMap fromMap,
        Func<string, TileMap?> mapLookup,
        NavGridCache navCache,
        List<NpcDoorEvent> doorEvents)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var targetMapId = brain.FleeDoorTargetMap!;

        doorEvents.Add(new NpcDoorEvent(npc.Id, fromMap.Id, brain.FleeDoorX, brain.FleeDoorY, targetMapId));
        NpcMover.ClearPath(npc);
        npc.ResetVelocity();
        npc.Anim.ResetMotion();
        npc.MapId = targetMapId;
        brain.FleeingToDoor = false;
        brain.FleeDoorTargetMap = null;

        var destMap = mapLookup(targetMapId);
        var tx = brain.FleeDoorSpawnX;
        var ty = brain.FleeDoorSpawnY;
        var ts = destMap?.TileSize ?? 16;
        if (destMap is not null)
        {
            var nav = navCache.GetOrBuild(destMap);
            // Step 3-4 walkable tiles deeper inside the safe room so fleeing civilians never bottleneck the doorway!
            (tx, ty) = nav.ResolveWalkable(tx, ty);
            var flood = navCache.Scratch.FloodBuffer;
            TacticalField.Flood(nav, navCache.Scratch, tx, ty, 4, flood);
            if (flood.Count > 1)
            {
                var bestIdx = 0;
                var bestScore = -1;
                for (var i = 1; i < flood.Count; i++)
                {
                    var r = flood[i];
                    var score = r.Steps * 10 + (nav.HasAnyCover(r.X, r.Y) ? 5 : 0);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIdx = i;
                    }
                }
                if (bestIdx > 0)
                {
                    tx = flood[bestIdx].X;
                    ty = flood[bestIdx].Y;
                }
            }
            var (wx, wy) = nav.NpcOriginForTile(tx, ty);
            npc.X = wx;
            npc.Y = wy;
        }
        else
        {
            npc.X = tx * ts + (ts - Entities.Npc.BodyWidth) * 0.5f;
            npc.Y = ty * ts + (ts - Entities.Npc.BodyHeight) * 0.5f;
        }

        // Shelter indoors briefly while panic decays quickly (unless escaping indoors→outdoors)
        var escapedIntoInterior = targetMapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        brain.EscapedIndoors = escapedIntoInterior;
        brain.IndoorsHideTimer = IndoorsHideSeconds;
        npc.NeedsRepath = true;
    }

    private static void EnterCower(
        NpcAgent agent,
        SocialCatalog? social,
        Random rng,
        BarkPacer? barkPacer,
        IReadOnlyList<PlayerObservation>? players)
    {
        var brain = agent.Brain;
        var wasCowering = brain.CombatPhase == CombatTacticPhase.Cowering;
        brain.CombatPhase = CombatTacticPhase.Cowering;
        brain.FleeingToDoor = false;
        brain.FleeDoorTargetMap = null;
        NpcMover.ClearPath(agent.Entity);
        if (!wasCowering && brain.CanSpeak(BarkKind.Panic))
        {
            var npc = agent.Entity;
            var cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
            if (barkPacer is null || barkPacer.CanSpeak(npc.MapId, cx, cy, players))
            {
                var line = social?.PickBark(npc.Id, "cower", rng);
                if (!string.IsNullOrWhiteSpace(line) && brain.SetBark(line, BarkKind.Panic))
                    barkPacer?.RecordBark(npc.MapId, cx, cy);
            }
        }
    }
}
