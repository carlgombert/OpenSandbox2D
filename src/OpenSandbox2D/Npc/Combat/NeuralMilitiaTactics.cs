using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Combat for 5-star militia units driven by the arena neural policy (<see cref="NpcBlackboard.NeuralMilitia"/>).
/// Senses the town by the arena bots' rules (line of sight through the nav grid, sight range, awareness arc),
/// asks <see cref="MilitiaNeuralController"/> for an action at the policy's tick rate, and carries it out through
/// the same path the scripted police use: <see cref="NpcLocomotion"/> for movement, cover from
/// <see cref="CombatTactics"/>, live aim on <see cref="Entities.Npc.AimTargetX"/> and gunfire as
/// <see cref="ShotRequest"/>s. Goal choice (arrest, search, stand-down, leaving) stays with the scripted brain.
/// Pure C#.
/// </summary>
public static class NeuralMilitiaTactics
{
    /// <summary>How long the squad's shared sighting counts as a call-out (the arena's gunshot ping lifetime).</summary>
    public const float CalloutSeconds = ArenaRadar.GunshotPingDuration;
    /// <summary>A* expansion cap per plan (the town is far larger than an arena).</summary>
    public const int PathBudget = 8192;
    private const float LastSeenHoldSeconds = 3.5f;
    private const float HitMemorySeconds = 4.0f;

    /// <summary>Whether this unit fights with the policy right now (else the scripted tactics run).</summary>
    public static bool CanDrive(NpcAgent agent, MilitiaNeuralController? controller) =>
        controller is { Enabled: true } &&
        agent.Brain.NeuralMilitia &&
        !agent.Entity.BodyDamage.IsDisarmed;

    public static void Tick(
        NpcAgent agent,
        MilitiaNeuralController ctl,
        in WorldPerceptionFrame frame,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        TacticalReservations reservations,
        float dt,
        IReadOnlyList<Entities.Npc>? peersOnMap,
        List<ShotRequest> pendingShots)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var prof = agent.Combat;
        var mem = ctl.MemoryFor(npc.Id);
        ctl.Weapons.TryGetValue(prof.WeaponId, out var weapon);

        float cx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        float cy = npc.Y + Entities.Npc.BodyHeight;
        StartOfTick(agent, mem, map, cx, cy, dt, out bool tookDamage);

        var s = Sense(agent, mem, in frame, nav, ctl.Weapons, weapon, cx, cy, dt, tookDamage, peersOnMap);
        int layout = ctl.Layout;
        bool hasThreat = MilitiaNeuralActions.TryGetThreat(layout, in s, mem.Tracker, out float threatX, out float threatY);

        if (dt > 0f)
            ctl.Decide(npc.Id, mem, dt, map, nav, in s, hasThreat);

        bool isMelee = weapon is { IsMelee: true };
        var intent = MilitiaNeuralActions.Decode(mem.LastAction, layout, hasThreat, isMelee);
        Execute(agent, ctl, mem, in s, intent, weapon, map, nav, scratch, reservations, dt, peersOnMap, pendingShots,
            layout, hasThreat, threatX, threatY);

        brain.StatusIcon = NpcStatusIcon.PoliceAlert;
        brain.MagShotsLeft = mem.MagShotsLeft;
        brain.ReloadTimer = mem.ReloadTimer;
    }

    /// <summary>Per-life setup, map changes, damage memory and timers.</summary>
    private static void StartOfTick(NpcAgent agent, MilitiaNeuralMemory mem, TileMap map, float cx, float cy, float dt, out bool tookDamage)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        if (!mem.Initialized)
        {
            mem.Initialized = true;
            mem.MapId = npc.MapId;
            var (fx, fy) = PerceptionSystem.FacingVector(npc.Facing);
            mem.AimAngle = MathF.Atan2(fy, fx);
            mem.MagShotsLeft = Math.Max(1, brain.MagShotsLeft > 0 ? brain.MagShotsLeft : agent.Combat.BurstMagSize);
            mem.LastHealth = npc.Health.Current;
            mem.SinceSpawn = 0f;
            Array.Clear(mem.Hidden);
        }
        else if (!string.Equals(mem.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
        {
            // Breached into another map: old positions mean nothing here.
            mem.MapId = npc.MapId;
            mem.ForgetPositions();
            NpcMover.ClearPath(npc);
        }

        tookDamage = npc.Health.Current < mem.LastHealth;
        mem.LastHealth = npc.Health.Current;
        if (tookDamage)
        {
            mem.TookDamageRecent = 1f;
            // The hit tells the unit where the shooter stood (perception records it on the threat).
            if (brain.PrimaryThreat is { } rec && string.Equals(rec.LastSeenMapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
            {
                mem.LastSeenX = rec.LastSeenX;
                mem.LastSeenY = rec.LastSeenY + Player.BodyHeight * 0.5f;
                mem.LastSeenTimer = HitMemorySeconds;
            }
        }
        else
        {
            mem.TookDamageRecent = MathF.Max(0f, mem.TookDamageRecent - dt * 1.5f);
        }

        mem.SinceSpawn += dt;
        mem.FireCooldown = MathF.Max(0f, mem.FireCooldown - dt);
        mem.LastSeenTimer = MathF.Max(0f, mem.LastSeenTimer - dt);
        mem.RepathTimer = MathF.Max(0f, mem.RepathTimer - dt);
        mem.CoverRepathCooldown = MathF.Max(0f, mem.CoverRepathCooldown - dt);
        if (mem.ReloadTimer > 0f)
        {
            mem.ReloadTimer = MathF.Max(0f, mem.ReloadTimer - dt);
            if (mem.ReloadTimer <= 0f)
                mem.MagShotsLeft = agent.Combat.BurstMagSize;
        }
    }

    /// <summary>
    /// Builds the unit's view. Enemies are the players this unit is hunting (a violent-crime threat record) on its
    /// map; one counts as seen only with clear line of sight through the nav grid, inside sight range, and either
    /// close, inside the awareness arc, or the one who just hit it. Nothing behind a wall leaks in.
    /// </summary>
    private static MilitiaSense Sense(
        NpcAgent agent,
        MilitiaNeuralMemory mem,
        in WorldPerceptionFrame frame,
        NavGrid nav,
        IReadOnlyDictionary<string, Weapon> weapons,
        Weapon? weapon,
        float cx,
        float cy,
        float dt,
        bool tookDamage,
        IReadOnlyList<Entities.Npc>? peersOnMap)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var body = npc.BodyDamage;
        var isOutdoor = !npc.MapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        // Same reach as the scripted officers' hunting sight (PoliceSystem): night shortens it outdoors.
        float sightRange = agent.Perception.SightRange * (isOutdoor ? 0.76f + 0.24f * frame.Daylight : 1f) * 1.15f;
        int mag = Math.Max(1, agent.Combat.BurstMagSize);

        var s = new MilitiaSense
        {
            Cx = cx,
            Cy = cy,
            VelX = npc.VelX,
            VelY = npc.VelY,
            AimAngle = mem.AimAngle,
            Health01 = npc.Health.Max > 0 ? (float)npc.Health.Current / npc.Health.Max : 0f,
            Armor01 = npc.Armor,
            SpeedScale = body.MoveSpeedScale,
            OneArmed = body.IsOneArmed,
            Disarmed = body.IsDisarmed,
            Bleeding = body.IsBleeding,
            TookDamageRecent = mem.TookDamageRecent,
            SinceSpawn = mem.SinceSpawn,
            Weapon = weapon,
            MagRatio = (float)mem.MagShotsLeft / mag,
            Reloading = mem.ReloadTimer > 0f,
            FireReady = mem.FireCooldown <= 0f && mem.ReloadTimer <= 0f,
            SightRange = sightRange,
            CanReload = mem.ReloadTimer <= 0f && mem.MagShotsLeft < mag
        };

        var tracker = mem.Tracker;
        tracker.BeginTick(dt);
        float bestDist = float.MaxValue, secondDist = float.MaxValue;
        for (int i = 0; i < frame.Players.Count; i++)
        {
            var p = frame.Players[i];
            var track = tracker.Get(MilitiaNeuralObs.EnemyKey(p.PlayerId));
            if (!string.Equals(p.MapId, npc.MapId, StringComparison.OrdinalIgnoreCase) ||
                !brain.Threats.TryGetValue(p.PlayerId, out var rec) ||
                rec.HighestReason < ThreatReason.WitnessedViolence)
            {
                track.Forget();
                continue;
            }

            float px = p.X + Player.BodyWidth * 0.5f;
            float py = p.Y + Player.BodyHeight;
            float dx = px - cx, dy = py - cy;
            bool justHitMe = tookDamage && brain.PrimaryThreatPlayerId == p.PlayerId;
            bool seen = MilitiaNeuralActions.InSenseArc(dx, dy, mem.AimAngle, sightRange, justHitMe) &&
                        nav.HasClearSight(cx, cy, px, py);
            if (seen)
            {
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                var view = new MilitiaEnemyView
                {
                    PlayerId = p.PlayerId,
                    X = px,
                    Y = py,
                    Health01 = Math.Clamp(p.HealthRatio, 0f, 1f),
                    WeaponClass = p.WeaponId is { Length: > 0 } wid && weapons.TryGetValue(wid, out var held)
                        ? ArenaNeuralObs.WeaponClassIndex(held)
                        : -1
                };
                if (dist < bestDist)
                {
                    if (s.HasPrimary)
                    {
                        s.Secondary = s.Primary;
                        s.HasSecondary = true;
                        secondDist = bestDist;
                    }
                    s.Primary = view;
                    s.HasPrimary = true;
                    s.PrimaryDist = dist;
                    bestDist = dist;
                }
                else if (dist < secondDist)
                {
                    s.Secondary = view;
                    s.HasSecondary = true;
                    secondDist = dist;
                }

                ArenaEnemyTracker.See(track, px, py);
                track.Health = view.Health01;
                track.WeaponClass = view.WeaponClass;
                float theirAim = p.GunDrawn
                    ? MathF.Atan2(p.AimY - (p.Y + Player.BodyHeight * 0.5f), p.AimX - px)
                    : FacingAngle(p.Facing);
                track.FacingMe = MathF.Cos(ArenaFlashlight.WrapAngle(theirAim - MathF.Atan2(cy - py, cx - px)));
                continue;
            }

            // Not in sight: the shot that just hit us, or the squad's radio call-out of a fresh sighting.
            if (string.Equals(rec.LastSeenMapId, npc.MapId, StringComparison.OrdinalIgnoreCase))
            {
                float rx = rec.LastSeenX, ry = rec.LastSeenY + Player.BodyHeight * 0.5f;
                if (justHitMe)
                    ArenaEnemyTracker.Hear(track, rx, ry, 0f);
                else if (rec.TimeSinceSeen <= CalloutSeconds)
                    ArenaEnemyTracker.Hear(track, rx, ry, rec.TimeSinceSeen);
            }
        }

        if (s.HasPrimary)
        {
            mem.LastSeenX = s.Primary.X;
            mem.LastSeenY = s.Primary.Y;
            mem.LastSeenTimer = LastSeenHoldSeconds;
        }
        s.LastSeenX = mem.LastSeenX;
        s.LastSeenY = mem.LastSeenY;
        s.LastSeenTimer = mem.LastSeenTimer;

        // Squad call-out: the shared last sighting while it is fresh and this unit cannot see the target itself.
        if (!s.HasPrimary && brain.PrimaryThreat is { } shared &&
            string.Equals(shared.LastSeenMapId, npc.MapId, StringComparison.OrdinalIgnoreCase) &&
            shared.TimeSinceSeen <= CalloutSeconds)
        {
            s.HasCallout = true;
            s.CalloutX = shared.LastSeenX;
            s.CalloutY = shared.LastSeenY + Player.BodyHeight * 0.5f;
            s.CalloutFreshness = 1f - shared.TimeSinceSeen / CalloutSeconds;
        }

        // A* guide: direction to the next waypoint of the current route.
        if (npc.PathIndex < npc.Path.Count)
        {
            var (ntx, nty) = npc.Path[npc.PathIndex];
            float ndx = (ntx + 0.5f) * nav.TileSize - cx;
            float ndy = (nty + 0.5f) * nav.TileSize - cy;
            float nlen = MathF.Sqrt(ndx * ndx + ndy * ndy);
            s.HasNav = true;
            if (nlen > 1f)
            {
                s.NavDirX = ndx / nlen;
                s.NavDirY = ndy / nlen;
            }
        }

        // Nearest living militia on the map is the teammate.
        if (peersOnMap is not null)
        {
            float bestAlly = float.MaxValue;
            for (int i = 0; i < peersOnMap.Count; i++)
            {
                var o = peersOnMap[i];
                if (ReferenceEquals(o, npc) || o.IsDead || !o.IsPolice)
                    continue;
                float ax = o.X + Entities.Npc.BodyWidth * 0.5f, ay = o.Y + Entities.Npc.BodyHeight;
                float d2 = (ax - cx) * (ax - cx) + (ay - cy) * (ay - cy);
                if (d2 >= bestAlly)
                    continue;
                bestAlly = d2;
                s.HasAlly = true;
                s.AllyX = ax;
                s.AllyY = ay;
                s.AllyHealth01 = o.Health.Max > 0 ? (float)o.Health.Current / o.Health.Max : 0f;
            }
        }
        return s;
    }

    private static void Execute(
        NpcAgent agent,
        MilitiaNeuralController ctl,
        MilitiaNeuralMemory mem,
        in MilitiaSense s,
        MilitiaIntent intent,
        Weapon? weapon,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        TacticalReservations reservations,
        float dt,
        IReadOnlyList<Entities.Npc>? peersOnMap,
        List<ShotRequest> pendingShots,
        int layout,
        bool hasThreat,
        float threatX,
        float threatY)
    {
        var npc = agent.Entity;
        var brain = agent.Brain;
        var prof = agent.Combat;
        float cx = s.Cx, cy = s.Cy;
        int ts = map.TileSize;
        int curTx = Math.Clamp((int)(cx / ts), 0, map.Width - 1);
        int curTy = Math.Clamp((int)(cy / ts), 0, map.Height - 1);
        float speed = MilitiaNeuralActions.WalkSpeed;

        // --- Move ---
        int moveIndex = mem.LastAction.Move;
        bool isNav = intent.Move is MilitiaMove.Pursue or MilitiaMove.Cover or MilitiaMove.FlankLeft
            or MilitiaMove.FlankRight or MilitiaMove.Retreat;
        if (isNav && moveIndex != mem.NavKind)
        {
            // A different plan: drop the old route instead of finishing it.
            mem.RepathTimer = 0f;
            mem.CoverRepathCooldown = 0f;
            NpcMover.ClearPath(npc);
        }
        mem.NavKind = isNav ? moveIndex : -1;

        float vx = 0f, vy = 0f;
        bool followPath = false;
        switch (intent.Move)
        {
            case MilitiaMove.Cover:
                if (mem.CoverRepathCooldown <= 0f || npc.Path.Count == 0)
                {
                    mem.CoverRepathCooldown = 0.65f;
                    if (!CombatTactics.TryDuckToCover(agent, map, nav, scratch, reservations, threatX, threatY, maxSteps: 6))
                        AwayFrom(cx, cy, threatX, threatY, out vx, out vy);
                }
                followPath = npc.Path.Count > 0;
                break;

            case MilitiaMove.Pursue:
                if (mem.RepathTimer <= 0f || npc.Path.Count == 0)
                {
                    mem.RepathTimer = 0.85f;
                    if (PursuitGoal(in s, mem, brain, npc.MapId, out float gx, out float gy))
                        PlanPathTo(npc, map, nav, scratch, curTx, curTy, gx, gy);
                }
                followPath = npc.Path.Count > 0;
                break;

            case MilitiaMove.FlankLeft:
            case MilitiaMove.FlankRight:
            case MilitiaMove.Retreat:
                if (mem.RepathTimer <= 0f || npc.Path.Count == 0)
                {
                    mem.RepathTimer = 0.6f;
                    var (gx, gy) = intent.Move == MilitiaMove.Retreat
                        ? ArenaBotBrain.RetreatPoint(cx, cy, threatX, threatY)
                        : ArenaBotBrain.FlankPoint(cx, cy, threatX, threatY, intent.Move == MilitiaMove.FlankLeft ? 1f : -1f);
                    if (!PlanPathTo(npc, map, nav, scratch, curTx, curTy, gx, gy) && intent.Move == MilitiaMove.Retreat)
                        AwayFrom(cx, cy, threatX, threatY, out vx, out vy);
                }
                followPath = npc.Path.Count > 0;
                break;

            case MilitiaMove.Step:
                vx = intent.DirX;
                vy = intent.DirY;
                break;
        }

        float beforeX = npc.X, beforeY = npc.Y;
        if (dt > 0f)
        {
            if (followPath)
            {
                bool stuck = NpcLocomotion.StepPath(npc, map, dt, MovePace.Hurry, peersOnMap, faceMovement: false, topSpeed: speed);
                if (stuck)
                {
                    NpcMover.ClearPath(npc);
                    mem.RepathTimer = 0f;
                }
            }
            else if (vx * vx + vy * vy > 0.01f)
            {
                if (npc.Path.Count > 0 && intent.Move == MilitiaMove.Step)
                    NpcMover.ClearPath(npc);
                NpcLocomotion.StepDirection(npc, map, vx, vy, dt, MovePace.Hurry, faceMovement: false, topSpeed: speed);
            }
            else
            {
                NpcLocomotion.StepStop(npc, map, dt);
                NpcLocomotion.StepAnim(npc, false, dt);
            }
        }
        float movedX = npc.X - beforeX, movedY = npc.Y - beforeY;
        if (followPath && (movedX * movedX + movedY * movedY) > 1e-6f)
        {
            vx = movedX;
            vy = movedY;
        }

        // --- Aim ---
        mem.AimAngle = MilitiaNeuralActions.NextAim(intent.Aim, in s, vx, vy, dt);
        float aimCos = MathF.Cos(mem.AimAngle), aimSin = MathF.Sin(mem.AimAngle);
        float bodyCx = npc.X + Entities.Npc.BodyWidth * 0.5f;
        float bodyCy = npc.Y + Entities.Npc.BodyHeight * 0.5f;
        if (s.HasPrimary)
        {
            float reach = MathF.Max(32f, s.PrimaryDist);
            npc.AimTargetX = bodyCx + aimCos * reach;
            npc.AimTargetY = bodyCy + aimSin * reach;
            npc.Facing = WalkAnim.FromDelta(aimCos, aimSin, npc.Facing);
            mem.SightContact += dt;
        }
        else
        {
            npc.AimTargetX = null;
            npc.AimTargetY = null;
            npc.Facing = vx * vx + vy * vy > 0.0001f
                ? WalkAnim.FromDelta(vx, vy, npc.Facing)
                : WalkAnim.FromDelta(aimCos, aimSin, npc.Facing);
            mem.SightContact = 0f;
        }

        // --- Combat ---
        if (intent.Reload && s.CanReload)
            mem.ReloadTimer = MathF.Max(0.8f, prof.ReloadSeconds);

        if (intent.Fire && dt > 0f &&
            mem.FireCooldown <= 0f && mem.ReloadTimer <= 0f &&
            mem.SightContact >= prof.TelegraphSeconds &&
            MilitiaNeuralActions.TargetInFireRange(in s))
        {
            float tcx = s.Primary.X, tcy = s.Primary.Y - Player.BodyHeight * 0.5f;
            // Never through a fellow officer or a bystander standing on the line of fire.
            if (!CombatTactics.IsAllyInLineOfFire(npc, bodyCx, bodyCy, tcx, tcy, peersOnMap))
            {
                float fireAngle = MilitiaNeuralActions.FireAngle(mem.AimAngle, ctl.Roll());
                float reach = MathF.Max(32f, s.PrimaryDist);
                pendingShots.Add(new ShotRequest(npc.Id,
                    bodyCx + MathF.Cos(fireAngle) * reach,
                    bodyCy + MathF.Sin(fireAngle) * reach,
                    prof.WeaponId));
                mem.FireCooldown = MilitiaNeuralActions.NextFireCooldown(prof.FireInterval, ctl.Roll());
                if (weapon is not { IsMelee: true })
                {
                    mem.MagShotsLeft--;
                    if (mem.MagShotsLeft <= 0)
                        mem.ReloadTimer = MathF.Max(0.8f, prof.ReloadSeconds);
                }
            }
        }
    }

    /// <summary>
    /// Where pursuit heads: the target in sight, else the freshest tracked or remembered position, else the squad's
    /// last known position of the wanted player on this map.
    /// </summary>
    private static bool PursuitGoal(in MilitiaSense s, MilitiaNeuralMemory mem, NpcBlackboard brain, string mapId, out float x, out float y)
    {
        if (s.HasPrimary)
        {
            x = s.Primary.X;
            y = s.Primary.Y;
            return true;
        }
        if (ArenaNeuralObsV2.MostRecentThreat(mem.Tracker, out x, out y))
            return true;
        if (s.LastSeenTimer > 0f)
        {
            x = s.LastSeenX;
            y = s.LastSeenY;
            return true;
        }
        if (brain.PrimaryThreat is { } rec && string.Equals(rec.LastSeenMapId, mapId, StringComparison.OrdinalIgnoreCase))
        {
            x = rec.LastSeenX;
            y = rec.LastSeenY + Player.BodyHeight * 0.5f;
            return true;
        }
        x = y = 0f;
        return false;
    }

    private static bool PlanPathTo(Entities.Npc npc, TileMap map, NavGrid nav, NavScratch scratch, int curTx, int curTy, float gx, float gy)
    {
        int tx = Math.Clamp((int)(gx / map.TileSize), 1, map.Width - 2);
        int ty = Math.Clamp((int)(gy / map.TileSize), 1, map.Height - 2);
        var (rx, ry) = nav.ResolveWalkable(tx, ty);
        if (rx == curTx && ry == curTy)
            return false;
        var path = scratch.PathBuffer;
        if (!AStarPathfinder.FindPath(nav, scratch, curTx, curTy, rx, ry, path, useTerrainCosts: false, maxExpanded: PathBudget))
            return false;
        AStarPathfinder.SmoothTilePath(nav, curTx, curTy, path);
        NpcMover.SetPath(npc, path);
        return true;
    }

    private static void AwayFrom(float cx, float cy, float threatX, float threatY, out float vx, out float vy)
    {
        float dx = cx - threatX, dy = cy - threatY;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        vx = len > 1f ? dx / len : 0f;
        vy = len > 1f ? dy / len : 0f;
    }

    private static float FacingAngle(Facing f) => f switch
    {
        Facing.East => 0f,
        Facing.South => MathF.PI * 0.5f,
        Facing.West => MathF.PI,
        _ => -MathF.PI * 0.5f
    };
}
