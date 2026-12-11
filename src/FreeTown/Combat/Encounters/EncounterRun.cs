using FreeTown.Entities;
using FreeTown.NpcAi;
using FreeTown.Rendering;
using FreeTown.Story;
using FreeTown.World;

namespace FreeTown.Combat.Encounters;

/// <summary>
/// One live encounter on the current map: groups of armed people who join as the player pushes on, a friend who
/// fights alongside, an optional drill to keep alive, and checkpoints to come back to after going down.
/// Host-authoritative; the scene turns <see cref="Update"/>'s shots into bullets and reads the queues.
/// </summary>
public sealed class EncounterRun
{
    public const float RespawnSeconds = 2.6f;

    private enum GroupState { Waiting, Armed, Spawning, Fighting, Cleared }

    private sealed class GroupRun
    {
        public required EncounterGroup Def { get; init; }
        public GroupState State { get; set; }
        public float Timer { get; set; }
        public int Spawned { get; set; }
        public List<Fighter> Fighters { get; } = new();
    }

    private sealed class Fighter
    {
        public required Npc Npc { get; init; }
        public required EncounterMember Def { get; init; }
        public float FireCooldown { get; set; }
        public float StrafeSign { get; set; } = 1f;
        public float StrafeTimer { get; set; }
        public bool Roused { get; set; }
        /// <summary>Standing quietly at the post: the group's <c>calmUntil</c> does not hold yet and nobody was hit.</summary>
        public bool Calm { get; set; }
        public List<(int X, int Y)> Path { get; set; } = new();
        public float RepathTimer { get; set; }
        public bool Counted { get; set; }
    }

    private sealed class AllyRun
    {
        public required Npc Npc { get; init; }
        public required EncounterAlly Def { get; init; }
        public float FireCooldown { get; set; }
        public float BarkTimer { get; set; } = 4f;
        /// <summary>Next line of <see cref="EncounterAlly.Barks"/>: they go in order, then round again.</summary>
        public int NextBark { get; set; }
        public float DownTimer { get; set; }
        /// <summary>The real person this friend replaces (off stage while the friend fights).</summary>
        public Npc? Real { get; init; }
    }

    private readonly List<GroupRun> _groups;
    private readonly List<AllyRun> _allies = new();
    private readonly List<EncounterAlly> _pendingAllies = new();
    private readonly List<ShotRequest> _shots = new();
    private readonly Queue<string> _toasts = new();
    private readonly Queue<(string NpcId, string Text)> _barks = new();
    private readonly Queue<string> _clearedGroups = new();
    private readonly Queue<string> _rousedGroups = new();
    private readonly Random _rng;
    private int _seq;
    private float _respawnTimer;
    private bool _respawnReady;
    private bool _victory;

    public EncounterRun(EncounterDef def, int seed = 7)
    {
        Def = def;
        _rng = new Random(seed);
        _groups = def.Groups.Select(g => new GroupRun { Def = g }).ToList();
        Checkpoint = def.Respawn;
    }

    public EncounterDef Def { get; }
    public bool Active { get; private set; }
    public (float X, float Y) Checkpoint { get; private set; }
    public int Killed { get; private set; }
    public int Total => _groups.Sum(g => g.Def.Members.Count);
    public int LivingEnemies => _groups.Sum(g => g.Fighters.Count(f => !f.Npc.IsDead));
    public bool IsPlayerDown => _respawnTimer > 0f;
    public float RespawnTimer => _respawnTimer;

    // ---- drill
    public bool DrillMounted { get; private set; }
    public bool DrillDone { get; private set; }
    public bool DrillSnapped { get; private set; }
    public float DrillProgress01 { get; private set; }
    public float DrillHeat01 { get; private set; }
    public float DrillRefit01 { get; private set; }
    private bool _drillDoneFired;

    public IEnumerable<Npc> Allies => _allies.Select(a => a.Npc);

    public void Start(TileMap map, NpcWorld npcs, float playerX, float playerY)
    {
        Stop(npcs);
        Active = true;
        _victory = false;
        _pendingAllies.Clear();
        foreach (var a in Def.Allies)
        {
            if (a.JoinWhen is null)
                SpawnAlly(a, map, npcs, playerX, playerY);
            else
                _pendingAllies.Add(a);
        }
    }

    /// <summary>True while this encounter keeps <paramref name="npcId"/> off stage: listed in <c>hideNpcs</c>, or a
    /// friend is fighting in their place.</summary>
    public bool Hides(string npcId)
    {
        if (Def.Hides(npcId))
            return true;
        foreach (var a in _allies)
        {
            if (a.Def.StandsIn is { } s && string.Equals(s, npcId, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private void SpawnAlly(EncounterAlly a, TileMap map, NpcWorld npcs, float playerX, float playerY)
    {
        var real = a.StandsIn is { } sid ? npcs.Find(sid) : null;
        if (real is not null && (real.IsDead || !string.Equals(real.MapId, map.Id, StringComparison.OrdinalIgnoreCase)))
            real = null;
        int tx, ty;
        if (a.HasAt && (a.X > 0f || a.Y > 0f))
            (tx, ty) = Collision.ResolveWalkableSpawn(map, (int)a.X, (int)a.Y);
        else if (real is not null)
            (tx, ty) = (real.TileX(map.TileSize), real.TileY(map.TileSize));
        else
            (tx, ty) = Collision.ResolveWalkableSpawn(map, (int)(playerX / map.TileSize), (int)(playerY / map.TileSize) + 1);
        var npc = new Npc($"{a.Id}_{++_seq}", "", a.NameEn, map.Id, tx, ty, map.TileSize, dialogueId: "", colorKey: "steel",
            panic: PanicKind.Fight, maxHealth: 600, spriteId: a.Sprite, tier: NpcTier.Key,
            combatConfig: new CombatProfile { Style = CombatStyle.Aggressive, WeaponId = a.Weapon, FireInterval = a.FireInterval })
        {
            IsDynamic = true,
            IsMissionAlly = true,
            Alerted = true,                 // gun out from the start, like the fighters...
            WeaponHolstered = a.JoinWhen is null && Def.Groups.Any(g => g.CalmUntil is not null)   // ...unless the fight starts calm
        };
        if (real is not null && !(a.HasAt && (a.X > 0f || a.Y > 0f)))
        {
            // step out of the real person's shoes exactly: same spot, same way round
            npc.X = real.X;
            npc.Y = real.Y;
            npc.Facing = real.Facing;
        }

        npcs.AddDynamicNpc(npc);
        if (real is not null)
        {
            real.OffStage = true;
            real.IsMoving = false;
            NpcMover.ClearPath(real);
        }

        _allies.Add(new AllyRun { Npc = npc, Def = a, Real = real });
    }

    public void Stop(NpcWorld npcs)
    {
        foreach (var g in _groups)
        {
            foreach (var f in g.Fighters)
                npcs.RemoveDynamicNpc(f.Npc.Id);
            g.Fighters.Clear();
            g.State = GroupState.Waiting;
            g.Spawned = 0;
        }

        foreach (var a in _allies)
        {
            if (a.Real is not null)
                a.Real.OffStage = false;
            npcs.RemoveDynamicNpc(a.Npc.Id);
        }

        _allies.Clear();
        _pendingAllies.Clear();
        Active = false;
        _respawnTimer = 0f;
    }

    /// <summary>After a win the friends go (the next fight brings its own); the fallen stay where they fell.</summary>
    public void ReleaseAllies(NpcWorld npcs)
    {
        foreach (var a in _allies)
        {
            // the person the friend stood in for picks up right where the friend finished
            if (a.Real is { } real)
            {
                real.OffStage = false;
                if (!real.IsDead && string.Equals(real.MapId, a.Npc.MapId, StringComparison.OrdinalIgnoreCase))
                {
                    real.X = a.Npc.X;
                    real.Y = a.Npc.Y;
                    real.Facing = a.Npc.Facing;
                    NpcMover.ClearPath(real);
                    real.NeedsRepath = true;
                }
            }

            npcs.RemoveDynamicNpc(a.Npc.Id);
        }

        _allies.Clear();
        _pendingAllies.Clear();
    }

    public string? TakeToast() => _toasts.Count > 0 ? _toasts.Dequeue() : null;

    /// <summary>Id of a group that has just been cleared, once each.</summary>
    public string? TakeClearedGroup() => _clearedGroups.Count > 0 ? _clearedGroups.Dequeue() : null;

    /// <summary>A calm group that just stopped being calm (its condition held, or someone hurt one of them).</summary>
    public string? TakeRousedGroup() => _rousedGroups.Count > 0 ? _rousedGroups.Dequeue() : null;

    /// <summary>A group's line, said by the friend it names (<c>barkBy</c>) or the first friend in the fight.</summary>
    private void GroupBark(GroupRun g)
    {
        if (g.Def.BarkEn is not { Length: > 0 } bark || _allies.Count == 0)
            return;
        var by = _allies.FirstOrDefault(a => string.Equals(a.Def.Id, g.Def.BarkBy, StringComparison.OrdinalIgnoreCase)) ?? _allies[0];
        _barks.Enqueue((by.Npc.Id, bark));
        by.BarkTimer = Math.Max(by.BarkTimer, 4f);   // and they don't talk over it
    }

    public (string NpcId, string Text)? TakeBark() => _barks.Count > 0 ? _barks.Dequeue() : null;

    public bool TakeVictory()
    {
        if (!_victory)
            return false;
        _victory = false;
        return true;
    }

    public bool TakeDrillDone()
    {
        if (!DrillDone || _drillDoneFired)
            return false;
        _drillDoneFired = true;
        return true;
    }

    public void StartPlayerRespawn()
    {
        if (_respawnTimer > 0f)
            return;
        _respawnTimer = RespawnSeconds;
        _respawnReady = false;
    }

    public bool TakeRespawnReady()
    {
        if (!_respawnReady)
            return false;
        _respawnReady = false;
        return true;
    }

    /// <summary>The player shot someone: they and their group stop holding their posts.</summary>
    public void NotifyHit(string npcId)
    {
        foreach (var g in _groups)
        {
            if (g.Fighters.Any(f => f.Npc.Id == npcId))
                foreach (var f in g.Fighters)
                    f.Roused = true;
        }
    }

    // ------------------------------------------------------------------ drill controls

    /// <summary>Player at the drill pressed the action key: wet the bit (or start refitting a snapped one).</summary>
    public bool WetDrill()
    {
        if (!DrillMounted || DrillDone || DrillSnapped)
            return false;
        DrillHeat01 = MathF.Max(0f, DrillHeat01 - Def.Drill!.WetCool);
        return true;
    }

    /// <summary>Player taps the action key at a snapped drill. Returns true when the new bit is in.</summary>
    public bool RefitDrillTap()
    {
        if (!DrillSnapped)
            return false;
        DrillRefit01 += 1f / MathF.Max(1f, Def.Drill!.RefitTaps);
        if (DrillRefit01 < 0.999f)
            return false;
        DrillSnapped = false;
        DrillRefit01 = 0f;
        DrillHeat01 = 0.15f;
        return true;
    }

    /// <summary>
    /// Calm groups that can wake now are people already in the room (Vivian's table, the picket on the steps):
    /// put every one of them in place at once, without the stagger a fight's arrivals get. A cutscene that starts
    /// on the same frame the fight does (the story chains them) can then talk to them, turn them and arm them.
    /// </summary>
    public void PlaceCalmGroups(TileMap map, NpcWorld npcs, float playerX, float playerY, Func<StoryCondition, bool> holds)
    {
        if (!Active)
            return;
        var ts = map.TileSize;
        var ptx = (playerX + Player.BodyWidth * 0.5f) / ts;
        var pty = (playerY + Player.BodyHeight * 0.5f) / ts;
        foreach (var g in _groups)
        {
            if (g.State != GroupState.Waiting || g.Def.CalmUntil is null || g.Def.Delay > 0f || !ShouldWake(g, ptx, pty, holds))
                continue;
            if (g.Def.Checkpoint is { } cp)
                Checkpoint = cp;
            if (g.Def.ToastEn is { Length: > 0 } toast)
                _toasts.Enqueue(toast);
            GroupBark(g);
            while (g.Spawned < g.Def.Members.Count)
                Spawn(g, g.Def.Members[g.Spawned++], map, npcs);
            g.State = GroupState.Fighting;
        }
    }

    // ------------------------------------------------------------------ update

    public IReadOnlyList<ShotRequest> Update(float dt, TileMap map, Player player, NpcWorld npcs, Func<StoryCondition, bool> holds,
        out DrillEvent drillEvent)
    {
        _shots.Clear();
        drillEvent = DrillEvent.None;
        if (!Active)
            return _shots;

        var ts = map.TileSize;
        var px = player.X + Player.BodyWidth * 0.5f;
        var py = player.Y + Player.BodyHeight * 0.5f;

        if (_respawnTimer > 0f)
        {
            _respawnTimer -= dt;
            if (_respawnTimer <= 0f)
            {
                _respawnTimer = 0f;
                _respawnReady = true;
            }
        }

        drillEvent = UpdateDrill(dt, holds);

        for (var i = _pendingAllies.Count - 1; i >= 0; i--)
        {
            var a = _pendingAllies[i];
            if (a.JoinWhen is not { } join || !holds(join))
                continue;
            _pendingAllies.RemoveAt(i);
            SpawnAlly(a, map, npcs, px, py);
        }

        // --- groups: wake, arm, spawn, count
        foreach (var g in _groups)
        {
            switch (g.State)
            {
                case GroupState.Waiting:
                    if (ShouldWake(g, px / ts, py / ts, holds))
                    {
                        g.State = GroupState.Armed;
                        g.Timer = g.Def.Delay;
                        if (g.Def.Checkpoint is { } cp)
                            Checkpoint = cp;
                        if (g.Def.ToastEn is { Length: > 0 } toast)
                            _toasts.Enqueue(toast);
                        if (g.Def.Delay <= 0f)
                            GroupBark(g);   // a delayed group's line waits for them to walk in
                    }

                    break;
                case GroupState.Armed:
                    g.Timer -= dt;
                    if (g.Timer <= 0f)
                    {
                        g.State = GroupState.Spawning;
                        g.Timer = 0f;
                        if (g.Def.Delay > 0f)
                            GroupBark(g);
                    }

                    break;
                case GroupState.Spawning:
                    g.Timer -= dt;
                    if (g.Timer <= 0f && g.Spawned < g.Def.Members.Count)
                    {
                        Spawn(g, g.Def.Members[g.Spawned++], map, npcs);
                        g.Timer = g.Def.Stagger;
                    }

                    if (g.Spawned >= g.Def.Members.Count)
                        g.State = GroupState.Fighting;
                    break;
                case GroupState.Fighting:
                    if (g.Fighters.All(f => f.Npc.IsDead))
                    {
                        g.State = GroupState.Cleared;
                        _clearedGroups.Enqueue(g.Def.Id);
                    }
                    break;
            }

            foreach (var f in g.Fighters)
            {
                if (f.Npc.IsDead && !f.Counted)
                {
                    f.Counted = true;
                    Killed++;
                }
            }
        }

        UpdateCalm(holds);
        UpdateFighters(dt, map, player, npcs);
        UpdateAllies(dt, map, player);

        if (Def.EndWhen is null && _groups.All(g => g.State == GroupState.Cleared) && (Def.Drill is null || DrillDone))
        {
            _victory = true;
            Active = false;
        }

        return _shots;
    }

    private bool ShouldWake(GroupRun g, float ptx, float pty, Func<StoryCondition, bool> holds) => g.Def.Start switch
    {
        GroupStartKind.Begin => true,
        GroupStartKind.After => _groups.FirstOrDefault(o => o.Def.Id == g.Def.AfterGroup)?.State == GroupState.Cleared,
        GroupStartKind.Near => g.Def.Near is { } n && (ptx - n.X - 0.5f) * (ptx - n.X - 0.5f) + (pty - n.Y - 0.5f) * (pty - n.Y - 0.5f) <= n.R * n.R,
        GroupStartKind.When => holds(g.Def.When),
        _ => false
    };

    private DrillEvent UpdateDrill(float dt, Func<StoryCondition, bool> holds)
    {
        if (Def.Drill is not { } d || DrillDone)
            return DrillEvent.None;
        if (!DrillMounted)
        {
            if (!holds(d.Start))
                return DrillEvent.None;
            DrillMounted = true;
            _toasts.Enqueue("DRILL RUNNING — keep the bit wet [E]");
            return DrillEvent.Mounted;
        }

        if (DrillSnapped)
            return DrillEvent.None;

        // heat climbs faster the hotter it is; wet bits bore a little slower but never snap
        DrillHeat01 = MathF.Min(1f, DrillHeat01 + d.HeatPerSecond * dt * (1f + DrillHeat01 * 0.6f));
        var speed = DrillHeat01 > 0.75f ? 1.15f : 1f;
        DrillProgress01 = MathF.Min(1f, DrillProgress01 + dt / MathF.Max(1f, d.Seconds) * speed);
        if (DrillHeat01 >= 1f)
        {
            DrillSnapped = true;
            DrillRefit01 = 0f;
            DrillProgress01 = MathF.Max(0f, DrillProgress01 - 0.06f);
            _toasts.Enqueue("THE BIT SNAPPED — tap [E] at the drill to thread a new one");
            return DrillEvent.Snapped;
        }

        if (DrillProgress01 >= 1f)
        {
            DrillDone = true;
            return DrillEvent.Through;
        }

        return DrillHeat01 > 0.8f ? DrillEvent.Hot : DrillEvent.Running;
    }

    /// <summary>
    /// A calm group wakes all at once: when its <c>calmUntil</c> holds, or when one of them was hit
    /// (<see cref="NotifyHit"/> rouses the whole group) or dropped outright by a single blast.
    /// </summary>
    private void UpdateCalm(Func<StoryCondition, bool> holds)
    {
        foreach (var g in _groups)
        {
            if (g.Def.CalmUntil is not { } until)
                continue;
            var over = holds(until) || g.Fighters.Any(f => f.Roused || f.Npc.IsDead);
            if (over && g.Fighters.Any(f => f.Calm))
                _rousedGroups.Enqueue(g.Def.Id);
            foreach (var f in g.Fighters)
            {
                if (over)
                    f.Roused = true;
                f.Calm = !over;
                f.Npc.WeaponHolstered = f.Calm;     // just lifting: the gun comes out when it kicks off
            }
        }
    }

    /// <summary>
    /// Allies keep the gun away while every standing fighter is still calm: nobody has started anything yet.
    /// Null while nobody is out on the floor, so the allies keep what they had.
    /// </summary>
    private bool? AlliesHolstered()
    {
        var anyCalm = false;
        foreach (var g in _groups)
        {
            foreach (var f in g.Fighters)
            {
                if (f.Npc.IsDead)
                    continue;
                if (!f.Calm)
                    return false;
                anyCalm = true;
            }
        }

        return anyCalm ? true : null;
    }

    /// <summary>True while this group stands calm at its posts (see <see cref="EncounterGroup.CalmUntil"/>).</summary>
    public bool IsGroupCalm(string groupId) =>
        _groups.FirstOrDefault(g => g.Def.Id == groupId) is { } g && g.Fighters.Count > 0 && g.Fighters.All(f => f.Calm);

    private void Spawn(GroupRun g, EncounterMember m, TileMap map, NpcWorld npcs)
    {
        var (tx, ty) = Collision.ResolveWalkableSpawn(map, (int)m.X, (int)m.Y);
        var profile = new CombatProfile { Style = CombatStyle.Aggressive, WeaponId = m.Weapon, FireInterval = m.FireInterval };
        var id = m.Id ?? $"enc_{Def.Id}_{++_seq}";
        if (m.Id is not null)
            ++_seq;
        var npc = new Npc(id, "", m.NameEn, map.Id, tx, ty, map.TileSize, dialogueId: "", colorKey: "steel",
            panic: PanicKind.Fight, maxHealth: m.Hp, spriteId: m.Sprite, tier: NpcTier.Regular, combatConfig: profile)
        {
            IsDynamic = true,
            IsMissionEnemy = true,
            Alerted = true,
            WeaponHolstered = g.Def.CalmUntil is not null
        };
        if (tx == (int)m.X && ty == (int)m.Y)
        {
            npc.X += (m.X - (int)m.X) * map.TileSize;
            npc.Y += (m.Y - (int)m.Y) * map.TileSize;
        }

        if (FacingFrom(m.Facing) is { } facing)
            npc.Facing = facing;
        npcs.AddDynamicNpc(npc);
        g.Fighters.Add(new Fighter
        {
            Npc = npc,
            Def = m,
            Calm = g.Def.CalmUntil is not null,
            FireCooldown = 0.6f + (float)_rng.NextDouble() * m.FireInterval,
            StrafeSign = _seq % 2 == 0 ? 1f : -1f,
            StrafeTimer = 1f + (float)_rng.NextDouble()
        });
    }

    // ------------------------------------------------------------------ AI

    private void UpdateFighters(float dt, TileMap map, Player player, NpcWorld npcs)
    {
        var ts = map.TileSize;
        var playerX = player.X + Player.BodyWidth * 0.5f;
        var playerY = player.Y + Player.BodyHeight * 0.5f;
        var playerDown = player.Health.IsDead || _respawnTimer > 0f;
        foreach (var g in _groups)
        {
            foreach (var f in g.Fighters)
            {
                var npc = f.Npc;
                if (npc.IsDead)
                    continue;
                if (f.Calm)
                {
                    // on the machine: no aiming, no shooting, feet planted, facing their post
                    NpcLocomotion.StepAnim(npc, false, dt);
                    if (FacingFrom(f.Def.Facing) is { } post)
                        npc.Facing = post;
                    continue;
                }

                f.FireCooldown = MathF.Max(0f, f.FireCooldown - dt);
                f.RepathTimer -= dt;
                f.StrafeTimer -= dt;
                if (f.StrafeTimer <= 0f)
                {
                    f.StrafeSign = -f.StrafeSign;
                    f.StrafeTimer = 1.2f + (float)_rng.NextDouble() * 1.6f;
                }

                var cx = npc.X + Npc.BodyWidth * 0.5f;
                var cy = npc.Y + Npc.BodyHeight * 0.5f;

                // target: the player, or the nearest ally if the player is down or the ally is much closer
                var tx = playerX;
                var ty = playerY;
                var dist = Hypot(tx - cx, ty - cy);
                foreach (var a in _allies)
                {
                    if (a.DownTimer > 0f)
                        continue;
                    var ax = a.Npc.X + Npc.BodyWidth * 0.5f;
                    var ay = a.Npc.Y + Npc.BodyHeight * 0.5f;
                    var ad = Hypot(ax - cx, ay - cy);
                    if (playerDown || ad < dist * 0.55f)
                    {
                        tx = ax;
                        ty = ay;
                        dist = ad;
                    }
                }

                if (playerDown && _allies.Count == 0)
                {
                    NpcLocomotion.StepAnim(npc, false, dt);
                    continue;
                }

                var los = Los(map, cx, cy, tx, ty);
                if (!f.Roused && (dist <= f.Def.AggroTiles * ts || (los && dist <= f.Def.Range * 0.7f)))
                    f.Roused = true;

                npc.AimTargetX = tx;
                npc.AimTargetY = ty;
                if (f.Roused || los)
                    NpcPanic.FaceToward(npc, tx, ty);

                // movement: holders keep their post; the rest advance, strafe, back off when close
                float mx = 0f, my = 0f;
                if (f.Roused && (!f.Def.Hold || !los))
                {
                    if (!los || dist > 150f)
                    {
                        if (!los && f.RepathTimer <= 0f)
                        {
                            f.RepathTimer = 0.7f + (float)_rng.NextDouble() * 0.3f;
                            var nav = npcs.NavCache.GetOrBuild(map);
                            f.Path = GridPathfinder.FindPath(nav, (int)(cx / ts), (int)(cy / ts), (int)(tx / ts), (int)(ty / ts));
                        }

                        if (!los && f.Path.Count > 1)
                        {
                            var next = f.Path[1];
                            var nx = next.X * ts + ts * 0.5f;
                            var ny = next.Y * ts + ts * 0.5f;
                            if (Hypot(nx - cx, ny - cy) < 5f)
                                f.Path.RemoveAt(0);
                            mx = nx - cx;
                            my = ny - cy;
                        }
                        else
                        {
                            mx = tx - cx;
                            my = ty - cy;
                        }
                    }
                    else if (dist < 48f)
                    {
                        var ux = (tx - cx) / dist;
                        var uy = (ty - cy) / dist;
                        mx = -ux * 0.7f - uy * f.StrafeSign * 0.7f;
                        my = -uy * 0.7f + ux * f.StrafeSign * 0.7f;
                    }
                    else
                    {
                        var ux = (tx - cx) / dist;
                        var uy = (ty - cy) / dist;
                        mx = -uy * f.StrafeSign * 0.7f + ux * 0.2f;
                        my = ux * f.StrafeSign * 0.7f + uy * 0.2f;
                    }
                }

                Step(npc, map, mx, my, f.Def.Speed * npc.BodyDamage.MoveSpeedScale * dt, f.StrafeSign, dt);

                if (!npc.BodyDamage.IsDisarmed && los && dist <= f.Def.Range && f.FireCooldown <= 0f && (f.Roused || dist <= f.Def.Range * 0.8f))
                {
                    f.Roused = true;
                    _shots.Add(new ShotRequest(npc.Id, tx + Jitter(6f), ty + Jitter(6f), f.Def.Weapon));
                    f.FireCooldown = f.Def.FireInterval * (0.85f + (float)_rng.NextDouble() * 0.4f);
                }
            }
        }
    }

    /// <summary>Where friend <paramref name="index"/> stands relative to the player, in tiles.</summary>
    private static (float X, float Y) AllySlot(int index) => (index % 4) switch
    {
        0 => (-1.6f, 0.9f),
        1 => (1.6f, 0.9f),
        2 => (0f, 1.8f),
        _ => (-1.8f, -0.6f)
    };

    private void UpdateAllies(float dt, TileMap map, Player player)
    {
        var ts = map.TileSize;
        var playerX = player.X + Player.BodyWidth * 0.5f;
        var playerY = player.Y + Player.BodyHeight * 0.5f;
        var holster = AlliesHolstered();
        for (var ai = 0; ai < _allies.Count; ai++)
        {
            var a = _allies[ai];
            var npc = a.Npc;
            // each friend keeps their own spot at the player's shoulder (back-left, back-right, behind...) and their
            // own pace, so two friends never walk as one
            var slot = AllySlot(ai);
            var (slotX, slotY) = (slot.X * ts, slot.Y * ts);
            var pace = 1f + 0.12f * (ai % 3) - 0.06f;
            if (holster is { } h)
                npc.WeaponHolstered = h;
            a.FireCooldown = MathF.Max(0f, a.FireCooldown - dt);
            a.BarkTimer -= dt;

            // never dies: at a fifth of their health they duck for a few seconds and get up again
            if (npc.IsDead || npc.Health.Current <= npc.Health.Max / 5)
            {
                npc.Health.ReviveFull();
                a.DownTimer = 3.5f;
                _barks.Enqueue((npc.Id, "I'm hit — I'm fine, I'm fine!"));
            }

            var cx = npc.X + Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Npc.BodyHeight * 0.5f;
            var dp = Hypot(playerX - cx, playerY - cy);
            if (dp > ts * 14f)
            {
                // fell too far behind: catch up out of sight
                var (rx, ry) = Collision.ResolveWalkableSpawn(map, (int)((playerX + slotX) / ts), (int)((playerY + slotY) / ts));
                npc.X = rx * ts + (ts - Npc.BodyWidth) * 0.5f;
                npc.Y = ry * ts + (ts - Npc.BodyHeight) * 0.5f;
                continue;
            }

            if (a.DownTimer > 0f)
            {
                a.DownTimer -= dt;
                NpcLocomotion.StepAnim(npc, false, dt);
                continue;
            }

            // nearest visible enemy
            Npc? target = null;
            var best = 230f;
            foreach (var g in _groups)
            {
                foreach (var f in g.Fighters)
                {
                    if (f.Npc.IsDead || f.Calm)
                        continue;
                    var ex = f.Npc.X + Npc.BodyWidth * 0.5f;
                    var ey = f.Npc.Y + Npc.BodyHeight * 0.5f;
                    var d = Hypot(ex - cx, ey - cy);
                    if (d < best && Los(map, cx, cy, ex, ey))
                    {
                        best = d;
                        target = f.Npc;
                    }
                }
            }

            // keep to their spot behind the player's shoulder
            float mx = 0f, my = 0f;
            var gx = playerX + slotX - cx;
            var gy = playerY + slotY - cy;
            if (Hypot(gx, gy) > ts * (0.9f + 0.25f * ai))
            {
                mx = gx;
                my = gy;
            }

            // and step apart if they bump into another friend
            for (var oi = 0; oi < _allies.Count; oi++)
            {
                if (oi == ai)
                    continue;
                var o = _allies[oi].Npc;
                var sx = cx - (o.X + Npc.BodyWidth * 0.5f);
                var sy = cy - (o.Y + Npc.BodyHeight * 0.5f);
                var sd = Hypot(sx, sy);
                if (sd < ts * 1.1f)
                {
                    var push = sd < 0.01f ? (ai < oi ? -1f : 1f) : 1f / sd;
                    mx += (sd < 0.01f ? push : sx * push) * ts;
                    my += sd < 0.01f ? 0f : sy * push * ts * 0.5f;
                }
            }

            Step(npc, map, mx, my, (dp > ts * 5f ? 80f : 60f) * pace * dt, 1f, dt);

            if (target is not null)
            {
                var ex = target.X + Npc.BodyWidth * 0.5f;
                var ey = target.Y + Npc.BodyHeight * 0.5f;
                npc.AimTargetX = ex;
                npc.AimTargetY = ey;
                NpcPanic.FaceToward(npc, ex, ey);
                if (a.FireCooldown <= 0f)
                {
                    _shots.Add(new ShotRequest(npc.Id, ex + Jitter(8f), ey + Jitter(8f), a.Def.Weapon));
                    a.FireCooldown = a.Def.FireInterval * (0.9f + (float)_rng.NextDouble() * 0.5f);
                }

                if (a.BarkTimer <= 0f && a.Def.Barks.Count > 0)
                {
                    _barks.Enqueue((npc.Id, a.Def.Barks[a.NextBark++ % a.Def.Barks.Count]));
                    a.BarkTimer = 6f + (float)_rng.NextDouble() * 5f;
                }
            }
            else
            {
                if (mx != 0f || my != 0f)
                    npc.Facing = WalkAnim.FromDelta(mx, my, npc.Facing);
                // nothing to shoot: the gun points where they're facing (never at the player)
                var (fx, fy) = npc.Facing switch
                {
                    Facing.North => (0f, -1f),
                    Facing.East => (1f, 0f),
                    Facing.West => (-1f, 0f),
                    _ => (0f, 1f)
                };
                npc.AimTargetX = cx + fx * ts * 3f;
                npc.AimTargetY = npc.Y + Npc.BodyHeight + fy * ts * 3f;
            }
        }
    }

    private static Facing? FacingFrom(string? raw) => (raw ?? "").Trim().ToLowerInvariant() switch
    {
        "north" => Facing.North,
        "south" => Facing.South,
        "east" => Facing.East,
        "west" => Facing.West,
        _ => null
    };

    private static void Step(Npc npc, TileMap map, float mx, float my, float step, float slideSign, float dt)
    {
        var len = Hypot(mx, my);
        if (len < 0.01f)
        {
            NpcLocomotion.StepAnim(npc, false, dt);
            return;
        }

        var nx = npc.X;
        var ny = npc.Y;
        Collision.Move(map, ref nx, ref ny, Npc.BodyWidth, Npc.BodyHeight, mx / len * step, my / len * step);
        if (MathF.Abs(nx - npc.X) + MathF.Abs(ny - npc.Y) < step * 0.2f)
            Collision.Move(map, ref nx, ref ny, Npc.BodyWidth, Npc.BodyHeight, -my / len * slideSign * step, mx / len * slideSign * step);
        var moved = MathF.Abs(nx - npc.X) + MathF.Abs(ny - npc.Y) > 0.05f;
        npc.X = nx;
        npc.Y = ny;
        NpcLocomotion.StepAnim(npc, moved, dt);
    }

    private float Jitter(float r) => ((float)_rng.NextDouble() * 2f - 1f) * r;

    private static bool Los(TileMap map, float x0, float y0, float x1, float y1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var len = Hypot(dx, dy);
        if (len < 1f)
            return true;
        var steps = (int)MathF.Ceiling(len / 8f);
        var ts = map.TileSize;
        for (var i = 1; i < steps; i++)
        {
            var t = (float)i / steps;
            var px = x0 + dx * t;
            var py = y0 + dy * t;
            if (map.IsBlocked((int)(px / ts), (int)(py / ts)))
                return false;
            foreach (var box in map.SolidBoxes)
            {
                if (px >= box.X && px <= box.X + box.W && py >= box.Y && py <= box.Y + box.H)
                    return false;
            }
        }

        return true;
    }

    private static float Hypot(float x, float y) => MathF.Sqrt(x * x + y * y);
}

public enum DrillEvent
{
    None,
    Mounted,
    Running,
    Hot,
    Snapped,
    Through
}
