using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Combat.Encounters;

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
        public float TelegraphTimer { get; set; }
        public int MagShotsLeft { get; set; } = 6;
        public float ReloadTimer { get; set; }
        public int BurstCount { get; set; }
        public float CoverHoldTimer { get; set; }
        public float SuppressionTimer { get; set; }
        public (int X, int Y)? CoverTile { get; set; }
        public CombatTacticPhase Phase { get; set; } = CombatTacticPhase.None;
        public float StrafeSign { get; set; } = 1f;
        public float StrafeTimer { get; set; }
        public bool Roused { get; set; }
        /// <summary>Standing quietly at the post: the group's <c>calmUntil</c> does not hold yet and nobody was hit.</summary>
        public bool Calm { get; set; }
        public float RepathTimer { get; set; }
        public bool Counted { get; set; }
    }

    private sealed class AllyRun
    {
        public required Npc Npc { get; init; }
        public required EncounterAlly Def { get; init; }
        public float FireCooldown { get; set; }
        public float RepathTimer { get; set; }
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
    private readonly TacticalReservations _reservations = new();
    private readonly List<Npc> _livingFightersScratch = new(16);
    private readonly List<Npc> _livingAlliesScratch = new(6);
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
        _reservations.Clear();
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
            {
                foreach (var f in g.Fighters)
                {
                    f.Roused = true;
                    if (string.Equals(f.Npc.Id, npcId, StringComparison.OrdinalIgnoreCase))
                        f.SuppressionTimer = MathF.Max(f.SuppressionTimer, 0.9f);
                }
            }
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
        UpdateAllies(dt, map, player, npcs);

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
        var isShotgun = m.Weapon.Contains("shotgun", StringComparison.OrdinalIgnoreCase);
        g.Fighters.Add(new Fighter
        {
            Npc = npc,
            Def = m,
            Calm = g.Def.CalmUntil is not null,
            MagShotsLeft = isShotgun ? 4 : 6,
            FireCooldown = 0.55f + (float)_rng.NextDouble() * m.FireInterval,
            StrafeSign = _seq % 2 == 0 ? 1f : -1f,
            StrafeTimer = 1f + (float)_rng.NextDouble()
        });
    }

    // ------------------------------------------------------------------ AI (shared NpcAi stack)

    private void UpdateFighters(float dt, TileMap map, Player player, NpcWorld npcs)
    {
        var nav = npcs.NavCache.GetOrBuild(map);
        var scratch = npcs.NavCache.Scratch;
        var ts = map.TileSize;
        var playerX = player.X + Player.BodyWidth * 0.5f;
        var playerY = player.Y + Player.BodyHeight * 0.5f;
        var playerDown = player.Health.IsDead || _respawnTimer > 0f;

        _livingFightersScratch.Clear();
        foreach (var g in _groups)
        {
            foreach (var f in g.Fighters)
            {
                if (f.Npc.IsDead)
                    _reservations.ReleaseAllFor(f.Npc.Id);
                else
                    _livingFightersScratch.Add(f.Npc);
            }
        }

        foreach (var g in _groups)
        {
            foreach (var f in g.Fighters)
            {
                var npc = f.Npc;
                if (npc.IsDead)
                    continue;
                if (f.Calm)
                {
                    NpcMover.ClearPath(npc);
                    NpcLocomotion.StepStop(npc, map, dt);
                    NpcLocomotion.StepAnim(npc, false, dt);
                    if (FacingFrom(f.Def.Facing) is { } post)
                        npc.Facing = post;
                    continue;
                }

                f.FireCooldown = MathF.Max(0f, f.FireCooldown - dt);
                f.RepathTimer = MathF.Max(0f, f.RepathTimer - dt);
                f.CoverHoldTimer = MathF.Max(0f, f.CoverHoldTimer - dt);
                f.SuppressionTimer = MathF.Max(0f, f.SuppressionTimer - dt);
                f.StrafeTimer -= dt;
                if (f.StrafeTimer <= 0f)
                {
                    f.StrafeSign = -f.StrafeSign;
                    f.StrafeTimer = 1.2f + (float)_rng.NextDouble() * 1.6f;
                }

                var cx = npc.X + Npc.BodyWidth * 0.5f;
                var cy = npc.Y + Npc.BodyHeight * 0.5f;
                var curTx = npc.TileX(ts);
                var curTy = npc.TileY(ts);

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
                    NpcLocomotion.StepStop(npc, map, dt);
                    NpcLocomotion.StepAnim(npc, false, dt);
                    continue;
                }

                var los = nav.HasClearSight(cx, cy, tx, ty);
                if (!f.Roused && (dist <= f.Def.AggroTiles * ts || (los && dist <= f.Def.Range * 0.7f)))
                    f.Roused = true;

                var isShotgun = f.Def.Weapon.Contains("shotgun", StringComparison.OrdinalIgnoreCase);
                var magSize = isShotgun ? 4 : 6;
                var burstLimit = isShotgun ? 2 : 3;
                var pace = PaceFromSpeed(f.Def.Speed);

                // 1. Reload handling: duck behind directional cover while reloading
                if (f.ReloadTimer > 0f)
                {
                    f.ReloadTimer = MathF.Max(0f, f.ReloadTimer - dt);
                    npc.AimTargetX = null;
                    npc.AimTargetY = null;
                    if (f.ReloadTimer <= 0f)
                    {
                        f.MagShotsLeft = magSize;
                        f.BurstCount = 0;
                    }

                    if (!f.Def.Hold && los && npc.Path.Count == 0 && f.RepathTimer <= 0f)
                    {
                        if (TryPlanFighterCover(f, map, nav, scratch, tx, ty, maxSteps: 6))
                            f.RepathTimer = 1.0f;
                    }

                    if (npc.Path.Count > 0)
                    {
                        if (NpcLocomotion.StepPath(npc, map, dt, pace, _livingFightersScratch))
                            NpcMover.ClearPath(npc);
                    }
                    else
                    {
                        NpcLocomotion.StepStop(npc, map, dt);
                        NpcPanic.FaceToward(npc, tx, ty);
                        NpcLocomotion.StepAnim(npc, false, dt);
                    }

                    continue;
                }

                // 2. Cover-peek cycle for mobile fighters
                if (!f.Def.Hold && f.Phase == CombatTacticPhase.InCover)
                {
                    if (los)
                    {
                        f.Phase = CombatTacticPhase.Peeking;
                        f.CoverHoldTimer = 0f;
                    }
                    else if (f.CoverHoldTimer > 0f || f.SuppressionTimer > 0f)
                    {
                        npc.AimTargetX = null;
                        npc.AimTargetY = null;
                        NpcMover.ClearPath(npc);
                        NpcLocomotion.StepStop(npc, map, dt);
                        NpcPanic.FaceToward(npc, tx, ty);
                        NpcLocomotion.StepAnim(npc, false, dt);
                        continue;
                    }
                    else
                    {
                        f.BurstCount = 0;
                        if (nav.TryFindPeekTile(curTx, curTy, tx, ty, out var peekTx, out var peekTy))
                        {
                            f.CoverTile = (curTx, curTy);
                            f.Phase = CombatTacticPhase.Peeking;
                            f.TelegraphTimer = 0f;
                            NpcMover.SetPath(npc, [(peekTx, peekTy)]);
                        }
                        else
                        {
                            f.Phase = CombatTacticPhase.Flanking;
                            f.CoverTile = null;
                            f.RepathTimer = 0f;
                        }
                    }
                }

                if (!f.Def.Hold && f.Phase == CombatTacticPhase.MovingToCover && f.CoverTile is { } cov)
                {
                    if (curTx == cov.X && curTy == cov.Y && !los)
                    {
                        NpcMover.ClearPath(npc);
                        NpcLocomotion.StepStop(npc, map, dt);
                        f.Phase = CombatTacticPhase.InCover;
                        f.CoverHoldTimer = MathF.Max(f.CoverHoldTimer, f.SuppressionTimer > 0f ? 0.9f : 0.65f);
                        npc.AimTargetX = null;
                        npc.AimTargetY = null;
                        NpcPanic.FaceToward(npc, tx, ty);
                        NpcLocomotion.StepAnim(npc, false, dt);
                        continue;
                    }

                    if (npc.Path.Count > 0)
                    {
                        npc.AimTargetX = los ? tx : null;
                        npc.AimTargetY = los ? ty : null;
                        var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, _livingFightersScratch, faceMovement: !los);
                        if (los)
                            NpcPanic.FaceToward(npc, tx, ty);
                        if (!stuck)
                            continue;
                        NpcMover.ClearPath(npc);
                    }

                    f.Phase = CombatTacticPhase.Peeking;
                }

                // 3. Duck to directional cover after a burst or when suppressed by incoming fire
                if (!f.Def.Hold && f.Roused && los && f.RepathTimer <= 0f &&
                    (f.BurstCount >= burstLimit || (f.SuppressionTimer > 0f && npc.Health.Current < npc.Health.Max * 0.7f)))
                {
                    if (TryPlanFighterCover(f, map, nav, scratch, tx, ty, maxSteps: 5))
                    {
                        f.CoverHoldTimer = f.SuppressionTimer > 0f ? 0.9f : 0.65f;
                        f.RepathTimer = 1.1f;
                        f.BurstCount = 0;
                        continue;
                    }
                    f.BurstCount = 0;
                }

                npc.AimTargetX = tx;
                npc.AimTargetY = ty;
                if (f.Roused || los)
                    NpcPanic.FaceToward(npc, tx, ty);

                // 4. Movement: holders keep post; mobile fighters take directional cover/flanks or advance via smoothed A*
                if (f.Roused && (!f.Def.Hold || !los))
                {
                    var desiredMin = isShotgun ? 34f : 56f;
                    var desiredMax = isShotgun ? MathF.Min(f.Def.Range, 110f) : MathF.Min(f.Def.Range, 160f);

                    if (npc.Path.Count == 0 || f.RepathTimer <= 0f)
                    {
                        if (!los || dist > desiredMax || dist < desiredMin)
                        {
                            f.RepathTimer = 0.75f + (float)_rng.NextDouble() * 0.35f;
                            if (!TryPlanFighterVantage(f, map, nav, scratch, tx, ty, desiredMin, desiredMax))
                            {
                                var (gx, gy) = nav.ResolveWalkable((int)(tx / ts), (int)(ty / ts));
                                var path = scratch.PathBuffer;
                                if (AStarPathfinder.FindPath(nav, scratch, curTx, curTy, gx, gy, path, useTerrainCosts: false))
                                {
                                    AStarPathfinder.SmoothTilePath(nav, curTx, curTy, path);
                                    NpcMover.SetPath(npc, path);
                                }
                            }
                        }
                    }

                    if (npc.Path.Count > 0)
                    {
                        var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, _livingFightersScratch, faceMovement: !los);
                        if (los)
                            NpcPanic.FaceToward(npc, tx, ty);
                        if (stuck)
                        {
                            NpcMover.ClearPath(npc);
                            f.RepathTimer = 0f;
                        }
                    }
                    else if (los && dist < desiredMin)
                    {
                        var ux = (tx - cx) / MathF.Max(1f, dist);
                        var uy = (ty - cy) / MathF.Max(1f, dist);
                        NpcLocomotion.StepDirection(npc, map, -ux * 0.7f - uy * f.StrafeSign * 0.6f,
                            -uy * 0.7f + ux * f.StrafeSign * 0.6f, dt, pace, faceMovement: false);
                        NpcPanic.FaceToward(npc, tx, ty);
                    }
                    else
                    {
                        NpcLocomotion.StepStop(npc, map, dt);
                        NpcLocomotion.StepAnim(npc, false, dt);
                    }
                }
                else
                {
                    NpcMover.ClearPath(npc);
                    NpcLocomotion.StepStop(npc, map, dt);
                    NpcLocomotion.StepAnim(npc, false, dt);
                }

                // 5. Telegraph + fire with magazine pacing
                if (!npc.BodyDamage.IsDisarmed && los && dist <= f.Def.Range && (f.Roused || dist <= f.Def.Range * 0.8f))
                {
                    f.Roused = true;
                    if (f.TelegraphTimer < 0.2f)
                    {
                        f.TelegraphTimer += dt;
                    }
                    else if (f.FireCooldown <= 0f)
                    {
                        _shots.Add(new ShotRequest(npc.Id, tx + Jitter(6f), ty + Jitter(6f), f.Def.Weapon));
                        f.FireCooldown = f.Def.FireInterval * (0.85f + (float)_rng.NextDouble() * 0.4f);
                        f.MagShotsLeft--;
                        f.BurstCount++;
                        if (f.MagShotsLeft <= 0)
                        {
                            f.ReloadTimer = isShotgun ? 1.6f : 1.35f;
                            f.TelegraphTimer = 0f;
                            f.RepathTimer = 0f;
                        }
                    }
                }
                else
                {
                    f.TelegraphTimer = MathF.Max(0f, f.TelegraphTimer - dt * 2f);
                }
            }
        }
    }

    private bool TryPlanFighterCover(Fighter f, TileMap map, NavGrid nav, NavScratch scratch, float tx, float ty, int maxSteps)
    {
        var npc = f.Npc;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);

        if (f.CoverTile is { } prev &&
            Math.Abs(prev.X - sx) + Math.Abs(prev.Y - sy) <= 2 &&
            !nav.IsBlocked(prev.X, prev.Y) &&
            nav.HasCoverAgainst(prev.X, prev.Y, tx, ty))
        {
            var (pwx, pwy) = nav.TileCenter(prev.X, prev.Y);
            if (!nav.HasClearSight(tx, ty, pwx, pwy))
            {
                f.Phase = CombatTacticPhase.MovingToCover;
                if (prev.X != sx || prev.Y != sy)
                    NpcMover.SetPath(npc, [(prev.X, prev.Y)]);
                return true;
            }
        }

        var reachable = scratch.FloodBuffer;
        TacticalField.Flood(nav, scratch, sx, sy, maxSteps, reachable);

        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;
        for (var i = 1; i < reachable.Count; i++)
        {
            var r = reachable[i];
            if (!nav.HasCoverAgainst(r.X, r.Y, tx, ty))
                continue;
            if (_reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;
            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            if (nav.HasClearSight(tx, ty, wx, wy))
                continue;

            var score = 100f - r.Steps * 12f;
            if (nav.TryFindPeekTile(r.X, r.Y, tx, ty, out _, out _))
                score += 40f;
            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        if (bestIdx <= 0)
            return false;

        var chosen = reachable[bestIdx];
        _reservations.ReleaseAllFor(npc.Id);
        _reservations.Claim(map.Id, chosen.X, chosen.Y, npc.Id);
        f.CoverTile = (chosen.X, chosen.Y);
        f.Phase = CombatTacticPhase.MovingToCover;
        var path = scratch.PathBuffer;
        TacticalField.ReconstructPath(reachable, bestIdx, path);
        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
        NpcMover.SetPath(npc, path);
        return true;
    }

    private bool TryPlanFighterVantage(
        Fighter f,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        float tx,
        float ty,
        float desiredMin,
        float desiredMax)
    {
        var npc = f.Npc;
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var reachable = scratch.FloodBuffer;
        TacticalField.Flood(nav, scratch, sx, sy, 8, reachable);

        Span<float> allyAngles = stackalloc float[16];
        var angleCount = 0;
        for (var i = 0; i < _livingFightersScratch.Count && angleCount < allyAngles.Length; i++)
        {
            var other = _livingFightersScratch[i];
            if (ReferenceEquals(other, npc))
                continue;
            allyAngles[angleCount++] = MathF.Atan2(other.Y + Npc.BodyHeight * 0.5f - ty, other.X + Npc.BodyWidth * 0.5f - tx);
        }

        var ideal = (desiredMin + desiredMax) * 0.5f;
        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;
        for (var i = 1; i < reachable.Count; i++)
        {
            var r = reachable[i];
            if (_reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;
            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            var d = Hypot(wx - tx, wy - ty);
            if (d < desiredMin * 0.6f || d > f.Def.Range)
                continue;
            if (!nav.HasClearSight(wx, wy, tx, ty))
                continue;

            var score = 100f - MathF.Abs(d - ideal) * 0.5f - r.Steps * 5.5f;
            if (nav.HasCoverAgainst(r.X, r.Y, tx, ty))
                score += 28f;

            if (angleCount > 0)
            {
                var candAngle = MathF.Atan2(wy - ty, wx - tx);
                var minGap = MathF.PI;
                for (var a = 0; a < angleCount; a++)
                {
                    var diff = MathF.Abs(candAngle - allyAngles[a]);
                    if (diff > MathF.PI) diff = MathF.Tau - diff;
                    if (diff < minGap) minGap = diff;
                }
                score += minGap < 0.35f ? -20f : MathF.Min(24f, minGap * 16f);
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        if (bestIdx <= 0)
            return false;

        var chosen = reachable[bestIdx];
        _reservations.ReleaseAllFor(npc.Id);
        _reservations.Claim(map.Id, chosen.X, chosen.Y, npc.Id);
        f.Phase = CombatTacticPhase.Flanking;
        var path = scratch.PathBuffer;
        TacticalField.ReconstructPath(reachable, bestIdx, path);
        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
        NpcMover.SetPath(npc, path);
        return true;
    }

    private static MovePace PaceFromSpeed(float speed) => speed switch
    {
        >= 64f => MovePace.Sprint,
        >= 52f => MovePace.Hurry,
        >= 38f => MovePace.Walk,
        _ => MovePace.Stroll
    };

    /// <summary>Where friend <paramref name="index"/> stands relative to the player, in tiles.</summary>
    private static (float X, float Y) AllySlot(int index) => (index % 4) switch
    {
        0 => (-1.6f, 0.9f),
        1 => (1.6f, 0.9f),
        2 => (0f, 1.8f),
        _ => (-1.8f, -0.6f)
    };

    private void UpdateAllies(float dt, TileMap map, Player player, NpcWorld npcs)
    {
        var nav = npcs.NavCache.GetOrBuild(map);
        var scratch = npcs.NavCache.Scratch;
        var ts = map.TileSize;
        var playerX = player.X + Player.BodyWidth * 0.5f;
        var playerY = player.Y + Player.BodyHeight * 0.5f;
        var holster = AlliesHolstered();

        _livingAlliesScratch.Clear();
        for (var i = 0; i < _allies.Count; i++)
            _livingAlliesScratch.Add(_allies[i].Npc);

        for (var ai = 0; ai < _allies.Count; ai++)
        {
            var a = _allies[ai];
            var npc = a.Npc;
            var slot = AllySlot(ai);
            var (slotX, slotY) = (slot.X * ts, slot.Y * ts);
            if (holster is { } h)
                npc.WeaponHolstered = h;
            a.FireCooldown = MathF.Max(0f, a.FireCooldown - dt);
            a.RepathTimer = MathF.Max(0f, a.RepathTimer - dt);
            a.BarkTimer -= dt;

            // never dies: at a fifth of their health they duck for a few seconds and get up again
            if (npc.IsDead || npc.Health.Current <= npc.Health.Max / 5)
            {
                npc.Health.ReviveFull();
                a.DownTimer = 3.5f;
                NpcMover.ClearPath(npc);
                _barks.Enqueue((npc.Id, "I'm hit — I'm fine, I'm fine!"));
            }

            var cx = npc.X + Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Npc.BodyHeight * 0.5f;
            var dp = Hypot(playerX - cx, playerY - cy);
            if (dp > ts * 14f)
            {
                // fell too far behind: catch up out of sight
                var (rx, ry) = nav.ResolveWalkable((int)((playerX + slotX) / ts), (int)((playerY + slotY) / ts));
                var (wx, wy) = nav.NpcOriginForTile(rx, ry);
                npc.X = wx;
                npc.Y = wy;
                NpcMover.ClearPath(npc);
                npc.ResetVelocity();
                npc.Anim.ResetMotion();
                continue;
            }

            if (a.DownTimer > 0f)
            {
                a.DownTimer -= dt;
                NpcLocomotion.StepStop(npc, map, dt);
                NpcLocomotion.StepAnim(npc, false, dt);
                continue;
            }

            // nearest visible enemy (unified NavGrid LOS)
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
                    if (d < best && nav.HasClearSight(cx, cy, ex, ey))
                    {
                        best = d;
                        target = f.Npc;
                    }
                }
            }

            // Navigate to shoulder slot (or nearby directional cover when fighting) using smoothed A* + NpcLocomotion!
            var desiredWorldX = playerX + slotX;
            var desiredWorldY = playerY + slotY;
            var distToGoal = Hypot(desiredWorldX - cx, desiredWorldY - cy);
            var pace = dp > ts * 5f ? MovePace.Sprint : MovePace.Hurry;

            if (a.RepathTimer <= 0f && (distToGoal > ts * (1.1f + 0.2f * ai) || (target is not null && !nav.HasCoverAgainst(npc.TileX(ts), npc.TileY(ts), target.X + Npc.BodyWidth * 0.5f, target.Y + Npc.BodyHeight * 0.5f))))
            {
                a.RepathTimer = 0.7f;
                var (goalTx, goalTy) = nav.ResolveWalkable((int)(desiredWorldX / ts), (int)(desiredWorldY / ts));

                if (target is not null && dp <= ts * 5.5f)
                {
                    var ex = target.X + Npc.BodyWidth * 0.5f;
                    var ey = target.Y + Npc.BodyHeight * 0.5f;
                    var flood = scratch.FloodBuffer;
                    TacticalField.Flood(nav, scratch, goalTx, goalTy, 3, flood);
                    var bestCovScore = float.NegativeInfinity;
                    for (var fi = 0; fi < flood.Count; fi++)
                    {
                        var r = flood[fi];
                        if (_reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                            continue;
                        var (fwx, fwy) = nav.TileCenter(r.X, r.Y);
                        if (!nav.HasClearSight(fwx, fwy, ex, ey))
                            continue;
                        var sc = 20f - r.Steps * 4f + (nav.HasCoverAgainst(r.X, r.Y, ex, ey) ? 24f : 0f);
                        if (sc > bestCovScore)
                        {
                            bestCovScore = sc;
                            goalTx = r.X;
                            goalTy = r.Y;
                        }
                    }
                }

                var sx = npc.TileX(ts);
                var sy = npc.TileY(ts);
                if (sx != goalTx || sy != goalTy)
                {
                    var path = scratch.PathBuffer;
                    if (AStarPathfinder.FindPath(nav, scratch, sx, sy, goalTx, goalTy, path, useTerrainCosts: false))
                    {
                        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
                        _reservations.ReleaseAllFor(npc.Id);
                        _reservations.Claim(map.Id, goalTx, goalTy, npc.Id);
                        NpcMover.SetPath(npc, path);
                    }
                }
            }

            if (npc.Path.Count > 0)
            {
                var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, _livingAlliesScratch, (playerX, playerY), faceMovement: target is null);
                if (stuck)
                {
                    NpcMover.ClearPath(npc);
                    a.RepathTimer = 0f;
                }
            }
            else
            {
                NpcLocomotion.StepStop(npc, map, dt);
                NpcLocomotion.StepAnim(npc, false, dt);
            }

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
                var (fx, fy) = PerceptionSystem.FacingVector(npc.Facing);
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

    private float Jitter(float r) => ((float)_rng.NextDouble() * 2f - 1f) * r;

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
