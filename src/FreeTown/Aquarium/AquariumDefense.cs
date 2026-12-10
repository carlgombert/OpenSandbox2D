using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.NpcAi;
using FreeTown.Rendering;
using FreeTown.World;

namespace FreeTown.Aquarium;

public enum DefensePhase
{
    Inactive,
    Fighting,
    WavePause,
    Restarting,
    Victory
}

public readonly record struct FishmanSpec(
    string SpriteId,
    string WeaponId,
    int MaxHp,
    float MoveSpeed,
    float FireInterval,
    bool PreferPeter);

/// <summary>
/// Pure C# host-authoritative wave defense encounter inside <c>interior_aquarium</c> ("#PROTECTPETER").
/// Armed fish people pour out of Exhibit 7 in escalating waves and target both Peter and the player.
/// Peter has a large health pool; if Peter dies, the entire encounter restarts from Wave 1.
/// If the player dies, the scene respawns the player at the aquarium front door without resetting progress.
/// </summary>
public sealed class AquariumDefense
{
    public const string AquariumMapId = "interior_aquarium";
    public const string PeterVipId = "peter_aquarium_vip";
    public const string HeaderLabel = "#PROTECTPETER";

    public const int RespawnTileX = 4;
    public const int RespawnTileY = 21;
    public const int PlayerRetryTileX = 22;
    public const int PlayerRetryTileY = 17;
    public const int PeterStartTileX = 16;
    public const int PeterStartTileY = 13;
    public const int TankBreachTileX = 31;
    public const int TankBreachTileY = 18;
    public const int PeterMaxHp = 45;
    public const float PlayerRespawnCooldownSeconds = 3.0f;

    private const float WavePauseSeconds = 2.1f;
    private const float RestartPauseSeconds = 1.8f;
    private const float AggroPeelSeconds = 3.2f;
    private const float PeterSpeed = 48f;

    private static readonly float[] WaveStaggers = [0.75f, 0.70f, 0.65f, 0.60f, 0.52f];

    private static readonly (int X, int Y)[] PeterCoverSpots =
    [
        (16, 13),
        (15, 15),
        (22, 13),
        (14, 18),
        (23, 18)
    ];

    private static readonly (int X, int Y)[] BreachSpawns =
    [
        (31, 18),
        (29, 18),
        (33, 18),
        (31, 19),
        (28, 17),
        (34, 17),
        (27, 15),
        (35, 15)
    ];

    private static readonly FishmanSpec[][] DefaultWaves =
    [
        // Wave 1 (4): opening breach — pistols + first shotgun breacher
        [
            new("npc_fishman", "npc_pistol", 4, 48f, 1.25f, true),
            new("npc_fishman_b", "npc_pistol", 4, 50f, 1.20f, false),
            new("npc_fishman", "militia_shotgun", 5, 48f, 1.55f, false),
            new("npc_fishman_b", "npc_pistol", 4, 50f, 1.25f, true)
        ],
        // Wave 2 (5): heavier fire — dual shotguns + first carbine
        [
            new("npc_fishman", "npc_pistol", 4, 50f, 1.15f, true),
            new("npc_fishman_b", "militia_shotgun", 5, 50f, 1.45f, false),
            new("npc_fishman", "militia_rifle", 5, 48f, 1.15f, true),
            new("npc_fishman_b", "npc_pistol", 5, 52f, 1.10f, false),
            new("npc_fishman", "militia_shotgun", 5, 50f, 1.50f, true)
        ],
        // Wave 3 (6): sustained crossfire on Peter and the player
        [
            new("npc_fishman_b", "militia_rifle", 5, 52f, 1.05f, true),
            new("npc_fishman", "militia_shotgun", 5, 52f, 1.40f, false),
            new("npc_fishman_b", "npc_pistol", 5, 54f, 1.05f, true),
            new("npc_fishman", "militia_rifle", 5, 50f, 1.10f, false),
            new("npc_fishman_b", "militia_shotgun", 6, 52f, 1.40f, true),
            new("npc_fishman", "npc_pistol", 5, 54f, 1.05f, false)
        ],
        // Wave 4 (6): fast breach squad with carbines and shotguns
        [
            new("npc_fishman", "militia_rifle", 6, 54f, 1.00f, true),
            new("npc_fishman_b", "militia_shotgun", 6, 54f, 1.30f, false),
            new("npc_fishman", "militia_rifle", 5, 54f, 0.95f, true),
            new("npc_fishman_b", "militia_rifle", 6, 52f, 1.00f, false),
            new("npc_fishman", "militia_shotgun", 6, 56f, 1.25f, true),
            new("npc_fishman_b", "npc_pistol", 5, 58f, 0.95f, true)
        ],
        // Wave 5 (7): final swarm — toughest carp & catfish bruisers
        [
            new("npc_fishman_b", "militia_rifle", 6, 56f, 0.92f, true),
            new("npc_fishman", "militia_shotgun", 7, 56f, 1.22f, false),
            new("npc_fishman_b", "militia_rifle", 6, 56f, 0.95f, true),
            new("npc_fishman", "militia_shotgun", 7, 58f, 1.20f, true),
            new("npc_fishman_b", "militia_rifle", 6, 54f, 0.92f, false),
            new("npc_fishman", "militia_rifle", 7, 58f, 0.90f, true),
            new("npc_fishman_b", "militia_shotgun", 7, 58f, 1.18f, false)
        ]
    ];

    private static readonly string[] PeterBarks =
    [
        "BRO, SHOOT THEM!",
        "WHY DO THEY HAVE GUNS?!",
        "WATCH THE COLUMN!",
        "THEY'RE SHOOTING AT ME!",
        "NOT THE FEZ!"
    ];

    private sealed class FishmanState
    {
        public Npc Npc { get; }
        public FishmanSpec Spec { get; }
        public float FireCooldown { get; set; }
        public float AggroPlayerTimer { get; set; }
        public float StrafeSign { get; set; }
        public float StrafeTimer { get; set; }
        public bool CountedDead { get; set; }

        public FishmanState(Npc npc, FishmanSpec spec, float strafeSign)
        {
            Npc = npc;
            Spec = spec;
            FireCooldown = 0.45f;
            StrafeSign = strafeSign;
            StrafeTimer = 1.2f;
        }
    }

    private readonly FishmanSpec[][] _waves;
    private readonly List<FishmanState> _enemies = new();
    private readonly List<ShotRequest> _shots = new();
    private readonly Random _rng;
    private Npc? _peter;
    private int _peterPrevHp;
    private int _peterCoverIdx;
    private float _peterMoveCooldown;
    private float _peterBarkTimer;
    private int _waveIndex;
    private int _spawnedInWave;
    private int _enemySeq;
    private float _spawnTimer;
    private float _phaseTimer;
    private float _playerRespawnTimer;
    private bool _playerRespawnReady;
    private bool _needsRestartApply;
    private bool _victoryJustFired;

    public DefensePhase Phase { get; private set; } = DefensePhase.Inactive;
    public bool Active => Phase is DefensePhase.Fighting or DefensePhase.WavePause or DefensePhase.Restarting;
    public int WaveNumber => Math.Min(_waveIndex + 1, _waves.Length);
    public int WaveCount => _waves.Length;
    public int TotalEnemies { get; }
    public int TotalKilled { get; private set; }
    public float Progress01 => TotalEnemies <= 0 ? 1f : Math.Clamp((float)TotalKilled / TotalEnemies, 0f, 1f);
    public int PeterHp => _peter?.Health.Current ?? 0;
    public int PeterHpMax => _peter?.Health.Max ?? PeterMaxHp;
    public float PeterHitFlash { get; private set; }
    public bool IsPlayerRespawning => _playerRespawnTimer > 0f;
    public float PlayerRespawnTimer => _playerRespawnTimer;
    public (float X, float Y)? PeterWorldCenter =>
        _peter is { IsDead: false } ? (_peter.X + Npc.BodyWidth * 0.5f, _peter.Y + Npc.BodyHeight * 0.5f) : null;
    public string? PendingBannerToast { get; private set; }
    public string? ActiveNotice => Phase switch
    {
        DefensePhase.Restarting => "PETER DIED — RESTARTING...",
        _ when IsPlayerRespawning => $"DOWNED — RESPAWNING IN {(int)MathF.Ceiling(_playerRespawnTimer)}...",
        DefensePhase.WavePause => $"WAVE {Math.Min(_waveIndex + 2, _waves.Length)} INCOMING!",
        _ => null
    };

    public AquariumDefense(FishmanSpec[][]? waves = null, int seed = 1993)
    {
        _waves = waves is { Length: > 0 } ? waves : DefaultWaves;
        _rng = new Random(seed);
        TotalEnemies = _waves.Sum(w => w.Length);
    }

    public string? TakeToast()
    {
        var t = PendingBannerToast;
        PendingBannerToast = null;
        return t;
    }

    public bool TakeVictory()
    {
        if (!_victoryJustFired)
            return false;
        _victoryJustFired = false;
        return true;
    }

    public bool TakeRestartPlayerReset()
    {
        if (!_needsRestartApply)
            return false;
        _needsRestartApply = false;
        return true;
    }

    /// <summary>Begin the short respawn cooldown after the player is knocked down during the fight.</summary>
    public void StartPlayerRespawn()
    {
        if (!Active || Phase == DefensePhase.Restarting || IsPlayerRespawning)
            return;
        _playerRespawnTimer = PlayerRespawnCooldownSeconds;
        _playerRespawnReady = false;
    }

    public bool TakePlayerRespawnReady()
    {
        if (!_playerRespawnReady)
            return false;
        _playerRespawnReady = false;
        return true;
    }

    /// <summary>Begin Wave 1 inside <c>interior_aquarium</c>, spawning high-HP Peter behind the column.</summary>
    public void Start(TileMap map, NpcWorld npcWorld)
    {
        Cleanup(npcWorld);
        _waveIndex = 0;
        _spawnedInWave = 0;
        TotalKilled = 0;
        _spawnTimer = 0.25f;
        _phaseTimer = 0f;
        _peterCoverIdx = 0;
        _peterMoveCooldown = 2.0f;
        _peterBarkTimer = 2.5f;
        PeterHitFlash = 0f;
        _playerRespawnTimer = 0f;
        _playerRespawnReady = false;
        _victoryJustFired = false;
        _needsRestartApply = false;

        var (px, py) = Collision.ResolveWalkableSpawn(map, PeterStartTileX, PeterStartTileY);
        _peter = new Npc(
            PeterVipId,
            "",
            "Peter",
            AquariumMapId,
            px,
            py,
            map.TileSize,
            dialogueId: "",
            colorKey: "crimson",
            panic: PanicKind.Flee,
            maxHealth: PeterMaxHp,
            spriteId: "npc_peter",
            portraitStem: "peter",
            tier: NpcTier.Key)
        {
            IsDynamic = true,
            IsMissionAlly = true
        };
        _peterPrevHp = PeterMaxHp;
        npcWorld.AddDynamicNpc(_peter);

        Phase = DefensePhase.Fighting;
        PendingBannerToast = "WAVE 1 / " + _waves.Length + " — #PROTECTPETER!";
    }

    /// <summary>Remove all dynamic encounter NPCs from <paramref name="npcWorld"/>.</summary>
    public void Cleanup(NpcWorld npcWorld)
    {
        foreach (var e in _enemies)
            npcWorld.RemoveDynamicNpc(e.Npc.Id);
        _enemies.Clear();
        if (_peter is not null)
        {
            npcWorld.RemoveDynamicNpc(_peter.Id);
            _peter = null;
        }

        _shots.Clear();
        _playerRespawnTimer = 0f;
        _playerRespawnReady = false;
        Phase = DefensePhase.Inactive;
    }

    /// <summary>Called when the player damages a fishman so it briefly peels its aggro toward the player.</summary>
    public void NotifyEnemyHitByPlayer(string npcId)
    {
        foreach (var e in _enemies)
        {
            if (string.Equals(e.Npc.Id, npcId, StringComparison.OrdinalIgnoreCase))
            {
                e.AggroPlayerTimer = AggroPeelSeconds;
                break;
            }
        }
    }

    /// <summary>Step waves, spawns, Peter cover movement, and fish-people combat; returns shots fired this frame.</summary>
    public IReadOnlyList<ShotRequest> Update(float dt, TileMap map, Player player, NpcWorld npcWorld)
    {
        _shots.Clear();
        if (!Active)
            return _shots;

        PeterHitFlash = MathF.Max(0f, PeterHitFlash - dt);

        if (Phase == DefensePhase.Restarting)
        {
            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                Start(map, npcWorld);
                _needsRestartApply = true;
            }

            return _shots;
        }

        if (_peter is null || _peter.IsDead)
        {
            Phase = DefensePhase.Restarting;
            _phaseTimer = RestartPauseSeconds;
            _playerRespawnTimer = 0f;
            _playerRespawnReady = false;
            PendingBannerToast = "Peter died! Restarting from Wave 1...";
            return _shots;
        }

        if (_playerRespawnTimer > 0f)
        {
            _playerRespawnTimer = MathF.Max(0f, _playerRespawnTimer - dt);
            if (_playerRespawnTimer <= 0f)
                _playerRespawnReady = true;
        }

        if (_peter.Health.Current < _peterPrevHp)
        {
            PeterHitFlash = 0.5f;
            _peterPrevHp = _peter.Health.Current;
        }

        // Count newly killed fish people
        var livingCount = 0;
        foreach (var e in _enemies)
        {
            if (e.Npc.IsDead)
            {
                if (!e.CountedDead)
                {
                    e.CountedDead = true;
                    TotalKilled++;
                }
            }
            else
            {
                livingCount++;
            }
        }

        if (Phase == DefensePhase.WavePause)
        {
            UpdatePeter(dt, map, npcWorld);
            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                _waveIndex++;
                _spawnedInWave = 0;
                _spawnTimer = 0.2f;
                Phase = DefensePhase.Fighting;
                PendingBannerToast = $"WAVE {WaveNumber} / {_waves.Length}!";
            }

            return _shots;
        }

        // Spawn queued fishmen for the current wave
        var wave = _waves[_waveIndex];
        if (_spawnedInWave < wave.Length)
        {
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                SpawnFishman(wave[_spawnedInWave], map, npcWorld);
                _spawnedInWave++;
                livingCount++;
                _spawnTimer = WaveStaggers[Math.Min(_waveIndex, WaveStaggers.Length - 1)];
            }
        }

        // Check wave completion / overall victory
        if (_spawnedInWave >= wave.Length && livingCount == 0)
        {
            if (_waveIndex + 1 >= _waves.Length)
            {
                var killed = TotalKilled;
                Cleanup(npcWorld);
                TotalKilled = killed;
                Phase = DefensePhase.Victory;
                _victoryJustFired = true;
                return _shots;
            }

            // Clear corpses from previous wave to keep the floor tidy, then brief wave break
            foreach (var e in _enemies)
                npcWorld.RemoveDynamicNpc(e.Npc.Id);
            _enemies.Clear();
            Phase = DefensePhase.WavePause;
            _phaseTimer = WavePauseSeconds;
            return _shots;
        }

        UpdatePeter(dt, map, npcWorld);
        UpdateFishmen(dt, map, player);
        return _shots;
    }

    private void SpawnFishman(FishmanSpec spec, TileMap map, NpcWorld npcWorld)
    {
        var spot = BreachSpawns[(_enemySeq++) % BreachSpawns.Length];
        var (tx, ty) = Collision.ResolveWalkableSpawn(map, spot.X, spot.Y);
        var profile = new CombatProfile
        {
            Style = CombatStyle.Aggressive,
            WeaponId = spec.WeaponId,
            FireInterval = spec.FireInterval
        };
        var npc = new Npc(
            $"fishman_{_enemySeq}",
            "",
            "Fish Person",
            AquariumMapId,
            tx,
            ty,
            map.TileSize,
            dialogueId: "",
            colorKey: "moss",
            panic: PanicKind.Fight,
            maxHealth: spec.MaxHp,
            spriteId: spec.SpriteId,
            tier: NpcTier.Regular,
            combatConfig: profile)
        {
            IsDynamic = true,
            IsMissionEnemy = true,
            Alerted = true
        };
        npcWorld.AddDynamicNpc(npc);
        var sign = (_enemySeq % 2 == 0) ? 1f : -1f;
        _enemies.Add(new FishmanState(npc, spec, sign));
    }

    private void UpdatePeter(float dt, TileMap map, NpcWorld npcWorld)
    {
        if (_peter is null || _peter.IsDead)
            return;

        _peterMoveCooldown -= dt;
        _peterBarkTimer -= dt;

        // Find nearest living fishman
        FishmanState? nearest = null;
        var nearestDistSq = float.MaxValue;
        var pcx = _peter.X + Npc.BodyWidth * 0.5f;
        var pcy = _peter.Y + Npc.BodyHeight * 0.5f;
        foreach (var e in _enemies)
        {
            if (e.Npc.IsDead)
                continue;
            var dx = (e.Npc.X + Npc.BodyWidth * 0.5f) - pcx;
            var dy = (e.Npc.Y + Npc.BodyHeight * 0.5f) - pcy;
            var d2 = dx * dx + dy * dy;
            if (d2 < nearestDistSq)
            {
                nearestDistSq = d2;
                nearest = e;
            }
        }

        // If a fishman gets too close (< 64px), Peter scrambles to the farthest cover column spot
        if (nearest is not null && nearestDistSq < 64f * 64f && _peterMoveCooldown <= 0f)
        {
            var ex = nearest.Npc.X + Npc.BodyWidth * 0.5f;
            var ey = nearest.Npc.Y + Npc.BodyHeight * 0.5f;
            var bestIdx = _peterCoverIdx;
            var bestDist = -1f;
            for (var i = 0; i < PeterCoverSpots.Length; i++)
            {
                var wx = PeterCoverSpots[i].X * map.TileSize + 8f;
                var wy = PeterCoverSpots[i].Y * map.TileSize + 8f;
                var d = (wx - ex) * (wx - ex) + (wy - ey) * (wy - ey);
                if (d > bestDist)
                {
                    bestDist = d;
                    bestIdx = i;
                }
            }

            _peterCoverIdx = bestIdx;
            _peterMoveCooldown = 2.6f;
        }

        var goal = PeterCoverSpots[_peterCoverIdx];
        var gx = goal.X * map.TileSize + (map.TileSize - Npc.BodyWidth) * 0.5f;
        var gy = goal.Y * map.TileSize + (map.TileSize - Npc.BodyHeight) * 0.5f;
        var mdx = gx - _peter.X;
        var mdy = gy - _peter.Y;
        var dist = MathF.Sqrt(mdx * mdx + mdy * mdy);

        if (dist > 3f)
        {
            var step = MathF.Min(dist, PeterSpeed * dt);
            var nx = _peter.X;
            var ny = _peter.Y;
            Collision.Move(map, ref nx, ref ny, Npc.BodyWidth, Npc.BodyHeight, mdx / dist * step, mdy / dist * step);
            var moved = MathF.Abs(nx - _peter.X) + MathF.Abs(ny - _peter.Y) > 0.05f;
            _peter.X = nx;
            _peter.Y = ny;
            _peter.Facing = WalkAnim.FromDelta(mdx, mdy, _peter.Facing);
            NpcLocomotion.StepAnim(_peter, moved, dt);
        }
        else
        {
            if (nearest is not null)
                NpcPanic.FaceToward(_peter, nearest.Npc.X + Npc.BodyWidth * 0.5f, nearest.Npc.Y + Npc.BodyHeight * 0.5f);
            NpcLocomotion.StepAnim(_peter, false, dt);
        }

        // Occasional panicked Peter bark overhead
        if (_peterBarkTimer <= 0f && nearest is not null && npcWorld.GetAgent(PeterVipId) is { } peterAgent)
        {
            peterAgent.Brain.ActiveBark = new NpcBark(PeterBarks[_rng.Next(PeterBarks.Length)], BarkKind.Panic, 2.2f);
            peterAgent.Brain.StatusIcon = NpcStatusIcon.Exclaim;
            _peterBarkTimer = 5.5f + (float)_rng.NextDouble() * 3.0f;
        }
    }

    private void UpdateFishmen(float dt, TileMap map, Player player)
    {
        var playerX = player.X + Player.BodyWidth * 0.5f;
        var playerY = player.Y + Player.BodyHeight * 0.5f;
        var peterX = _peter is not null ? _peter.X + Npc.BodyWidth * 0.5f : playerX;
        var peterY = _peter is not null ? _peter.Y + Npc.BodyHeight * 0.5f : playerY;

        foreach (var e in _enemies)
        {
            var npc = e.Npc;
            if (npc.IsDead)
                continue;

            e.FireCooldown = MathF.Max(0f, e.FireCooldown - dt);
            e.AggroPlayerTimer = MathF.Max(0f, e.AggroPlayerTimer - dt);
            e.StrafeTimer -= dt;
            if (e.StrafeTimer <= 0f)
            {
                e.StrafeSign = -e.StrafeSign;
                e.StrafeTimer = 1.4f + (float)_rng.NextDouble() * 1.4f;
            }

            var cx = npc.X + Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Npc.BodyHeight * 0.5f;
            var dPlayer = Hypot(playerX - cx, playerY - cy);
            var dPeter = Hypot(peterX - cx, peterY - cy);

            // Pick target: when the player is downed waiting to respawn, all fishmen focus Peter!
            var targetPeter = _peter is not null && !_peter.IsDead &&
                              (player.Health.IsDead ||
                               (e.AggroPlayerTimer <= 0f &&
                                (e.Spec.PreferPeter ? dPlayer > 48f : dPeter < dPlayer * 0.6f)));
            var tx = targetPeter ? peterX : playerX;
            var ty = targetPeter ? peterY : playerY;
            var dist = targetPeter ? dPeter : dPlayer;

            npc.AimTargetX = tx;
            npc.AimTargetY = ty;
            NpcPanic.FaceToward(npc, tx, ty);

            var hasLos = HasLineOfSight(map, cx, cy, tx, ty);
            var moveX = 0f;
            var moveY = 0f;
            if (dist > 0.01f)
            {
                var ux = (tx - cx) / dist;
                var uy = (ty - cy) / dist;
                if (!hasLos || dist > 96f)
                {
                    moveX = ux;
                    moveY = uy;
                }
                else if (dist < 44f)
                {
                    moveX = -ux * 0.7f + (-uy) * e.StrafeSign * 0.7f;
                    moveY = -uy * 0.7f + ux * e.StrafeSign * 0.7f;
                }
                else
                {
                    moveX = -uy * e.StrafeSign * 0.65f + ux * 0.25f;
                    moveY = ux * e.StrafeSign * 0.65f + uy * 0.25f;
                }
            }

            var mlen = Hypot(moveX, moveY);
            if (mlen > 0.01f)
            {
                var step = e.Spec.MoveSpeed * dt;
                var nx = npc.X;
                var ny = npc.Y;
                Collision.Move(map, ref nx, ref ny, Npc.BodyWidth, Npc.BodyHeight, moveX / mlen * step, moveY / mlen * step);
                // If blocked by a tank or column while advancing, slide laterally around it!
                if (MathF.Abs(nx - npc.X) + MathF.Abs(ny - npc.Y) < step * 0.2f)
                {
                    Collision.Move(map, ref nx, ref ny, Npc.BodyWidth, Npc.BodyHeight, -moveY / mlen * e.StrafeSign * step, moveX / mlen * e.StrafeSign * step);
                }
                var moved = MathF.Abs(nx - npc.X) + MathF.Abs(ny - npc.Y) > 0.05f;
                npc.X = nx;
                npc.Y = ny;
                NpcLocomotion.StepAnim(npc, moved, dt);
            }
            else
            {
                NpcLocomotion.StepAnim(npc, false, dt);
            }

            if (hasLos && dist <= 260f && e.FireCooldown <= 0f)
            {
                _shots.Add(new ShotRequest(npc.Id, tx, ty, e.Spec.WeaponId));
                e.FireCooldown = e.Spec.FireInterval * (0.85f + (float)_rng.NextDouble() * 0.35f);
            }
        }
    }

    private static bool HasLineOfSight(TileMap map, float x0, float y0, float x1, float y1)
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
            var tx = (int)(px / ts);
            var ty = (int)(py / ts);
            if (map.IsBlocked(tx, ty))
                return false;
            foreach (var box in map.SolidBoxes)
            {
                if (px >= box.X && px <= box.X + box.W && py >= box.Y && py <= box.Y + box.H)
                    return false;
            }
        }

        return true;
    }

    private static float Hypot(float dx, float dy) => MathF.Sqrt(dx * dx + dy * dy);
}
