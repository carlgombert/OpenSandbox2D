using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Aquarium;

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
    public const int PeterMaxHp = 650;
    public const float PlayerRespawnCooldownSeconds = 3.0f;

    private const float WavePauseSeconds = 2.1f;
    private const float RestartPauseSeconds = 1.8f;
    private const float AggroPeelSeconds = 3.2f;
    private const float PeterSpeed = 48f;

    private static readonly float[] WaveStaggers = [0.75f, 0.65f, 0.55f];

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
            new("npc_fishman", "npc_pistol", 75, 48f, 1.25f, true),
            new("npc_fishman_b", "npc_pistol", 75, 50f, 1.20f, false),
            new("npc_fishman", "militia_shotgun", 95, 48f, 1.55f, false),
            new("npc_fishman_b", "npc_pistol", 75, 50f, 1.25f, true)
        ],
        // Wave 2 (5): heavier fire — dual shotguns + first carbine
        [
            new("npc_fishman", "npc_pistol", 80, 50f, 1.15f, true),
            new("npc_fishman_b", "militia_shotgun", 100, 50f, 1.45f, false),
            new("npc_fishman", "militia_rifle", 100, 48f, 1.15f, true),
            new("npc_fishman_b", "npc_pistol", 90, 52f, 1.10f, false),
            new("npc_fishman", "militia_shotgun", 100, 50f, 1.50f, true)
        ],
        // Wave 3 (5): final breach squad — carbines & shotguns
        [
            new("npc_fishman_b", "militia_rifle", 115, 54f, 0.98f, true),
            new("npc_fishman", "militia_shotgun", 115, 54f, 1.28f, false),
            new("npc_fishman_b", "militia_rifle", 115, 54f, 0.98f, true),
            new("npc_fishman", "militia_shotgun", 115, 56f, 1.25f, true),
            new("npc_fishman_b", "militia_rifle", 120, 56f, 0.95f, false)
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
        public float RepathTimer { get; set; }
        public int MagShotsLeft { get; set; }
        public float ReloadTimer { get; set; }
        public float StrafeSign { get; set; }
        public float StrafeTimer { get; set; }
        public bool CountedDead { get; set; }

        public FishmanState(Npc npc, FishmanSpec spec, float strafeSign)
        {
            Npc = npc;
            Spec = spec;
            FireCooldown = 0.45f;
            MagShotsLeft = spec.WeaponId.Contains("shotgun", StringComparison.OrdinalIgnoreCase) ? 4 : 6;
            StrafeSign = strafeSign;
            StrafeTimer = 1.2f;
        }
    }

    private readonly FishmanSpec[][] _waves;
    private readonly List<FishmanState> _enemies = new();
    private readonly List<Npc> _livingEnemiesScratch = new(10);
    private readonly TacticalReservations _reservations = new();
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
        _reservations.Clear();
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
        UpdateFishmen(dt, map, player, npcWorld);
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

        var nav = npcWorld.NavCache.GetOrBuild(map);
        var scratch = npcWorld.NavCache.Scratch;
        var ts = map.TileSize;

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

        // If exposed or a fishman closes in, scramble via smoothed A* to the safest LOS-broken cover spot!
        var exposed = nearest is not null &&
                      nav.HasClearSight(
                          nearest.Npc.X + Npc.BodyWidth * 0.5f,
                          nearest.Npc.Y + Npc.BodyHeight * 0.5f,
                          pcx,
                          pcy);
        if (nearest is not null && (nearestDistSq < 84f * 84f || exposed) && _peterMoveCooldown <= 0f)
        {
            var ex = nearest.Npc.X + Npc.BodyWidth * 0.5f;
            var ey = nearest.Npc.Y + Npc.BodyHeight * 0.5f;
            var bestIdx = _peterCoverIdx;
            var bestScore = float.NegativeInfinity;
            for (var i = 0; i < PeterCoverSpots.Length; i++)
            {
                var (sx, sy) = nav.ResolveWalkable(PeterCoverSpots[i].X, PeterCoverSpots[i].Y);
                var (wx, wy) = nav.TileCenter(sx, sy);
                var d = Hypot(wx - ex, wy - ey);
                var score = d;
                if (!nav.HasClearSight(ex, ey, wx, wy))
                    score += 120f;
                if (nav.HasCoverAgainst(sx, sy, ex, ey))
                    score += 45f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            _peterCoverIdx = bestIdx;
            _peterMoveCooldown = 2.4f;
            var (goalX, goalY) = nav.ResolveWalkable(PeterCoverSpots[_peterCoverIdx].X, PeterCoverSpots[_peterCoverIdx].Y);
            var curTx = _peter.TileX(ts);
            var curTy = _peter.TileY(ts);
            if (curTx != goalX || curTy != goalY)
            {
                var path = scratch.PathBuffer;
                if (AStarPathfinder.FindPath(nav, scratch, curTx, curTy, goalX, goalY, path, useTerrainCosts: false))
                {
                    AStarPathfinder.SmoothTilePath(nav, curTx, curTy, path);
                    NpcMover.SetPath(_peter, path);
                }
            }
        }

        if (_peter.Path.Count > 0)
        {
            var stuck = NpcLocomotion.StepPath(_peter, map, dt, MovePace.Walk);
            if (stuck)
                NpcMover.ClearPath(_peter);
        }
        else
        {
            NpcLocomotion.StepStop(_peter, map, dt);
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

    private void UpdateFishmen(float dt, TileMap map, Player player, NpcWorld npcWorld)
    {
        var nav = npcWorld.NavCache.GetOrBuild(map);
        var scratch = npcWorld.NavCache.Scratch;
        var ts = map.TileSize;
        var playerX = player.X + Player.BodyWidth * 0.5f;
        var playerY = player.Y + Player.BodyHeight * 0.5f;
        var peterX = _peter is not null ? _peter.X + Npc.BodyWidth * 0.5f : playerX;
        var peterY = _peter is not null ? _peter.Y + Npc.BodyHeight * 0.5f : playerY;

        _livingEnemiesScratch.Clear();
        for (var i = 0; i < _enemies.Count; i++)
        {
            if (_enemies[i].Npc.IsDead)
                _reservations.ReleaseAllFor(_enemies[i].Npc.Id);
            else
                _livingEnemiesScratch.Add(_enemies[i].Npc);
        }

        foreach (var e in _enemies)
        {
            var npc = e.Npc;
            if (npc.IsDead)
                continue;

            e.FireCooldown = MathF.Max(0f, e.FireCooldown - dt);
            e.AggroPlayerTimer = MathF.Max(0f, e.AggroPlayerTimer - dt);
            e.RepathTimer = MathF.Max(0f, e.RepathTimer - dt);
            e.StrafeTimer -= dt;
            if (e.StrafeTimer <= 0f)
            {
                e.StrafeSign = -e.StrafeSign;
                e.StrafeTimer = 1.4f + (float)_rng.NextDouble() * 1.4f;
            }

            var cx = npc.X + Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Npc.BodyHeight * 0.5f;
            var curTx = npc.TileX(ts);
            var curTy = npc.TileY(ts);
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

            var hasLos = nav.HasClearSight(cx, cy, tx, ty);
            var isShotgun = e.Spec.WeaponId.Contains("shotgun", StringComparison.OrdinalIgnoreCase);
            var pace = e.Spec.MoveSpeed >= 54f ? MovePace.Hurry : MovePace.Walk;

            // Reload behind directional cover when magazine empties
            if (e.ReloadTimer > 0f)
            {
                e.ReloadTimer = MathF.Max(0f, e.ReloadTimer - dt);
                npc.AimTargetX = null;
                npc.AimTargetY = null;
                if (e.ReloadTimer <= 0f)
                    e.MagShotsLeft = isShotgun ? 4 : 6;

                if (hasLos && npc.Path.Count == 0 && e.RepathTimer <= 0f)
                {
                    e.RepathTimer = 1.0f;
                    var flood = scratch.FloodBuffer;
                    TacticalField.Flood(nav, scratch, curTx, curTy, 6, flood);
                    var bestCov = -1;
                    var bestCovScore = float.NegativeInfinity;
                    for (var fi = 1; fi < flood.Count; fi++)
                    {
                        var r = flood[fi];
                        if (!nav.HasCoverAgainst(r.X, r.Y, tx, ty) || _reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                            continue;
                        var (wx, wy) = nav.TileCenter(r.X, r.Y);
                        if (nav.HasClearSight(tx, ty, wx, wy))
                            continue;
                        var sc = 100f - r.Steps * 10f;
                        if (sc > bestCovScore)
                        {
                            bestCovScore = sc;
                            bestCov = fi;
                        }
                    }

                    if (bestCov > 0)
                    {
                        var path = scratch.PathBuffer;
                        TacticalField.ReconstructPath(flood, bestCov, path);
                        AStarPathfinder.SmoothTilePath(nav, curTx, curTy, path);
                        _reservations.ReleaseAllFor(npc.Id);
                        _reservations.Claim(map.Id, flood[bestCov].X, flood[bestCov].Y, npc.Id);
                        NpcMover.SetPath(npc, path);
                    }
                }

                if (npc.Path.Count > 0)
                {
                    if (NpcLocomotion.StepPath(npc, map, dt, pace, _livingEnemiesScratch))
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

            npc.AimTargetX = tx;
            npc.AimTargetY = ty;
            NpcPanic.FaceToward(npc, tx, ty);

            var desiredMin = isShotgun ? 34f : 56f;
            var desiredMax = isShotgun ? 96f : 152f;

            if (npc.Path.Count == 0 || e.RepathTimer <= 0f)
            {
                if (!hasLos || dist > desiredMax || dist < desiredMin)
                {
                    e.RepathTimer = 0.85f + (float)_rng.NextDouble() * 0.4f;
                    var planned = TryPlanFishmanVantage(npc, map, nav, scratch, tx, ty, desiredMin, desiredMax);
                    if (!planned)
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
                var stuck = NpcLocomotion.StepPath(npc, map, dt, pace, _livingEnemiesScratch, faceMovement: !hasLos);
                if (hasLos)
                    NpcPanic.FaceToward(npc, tx, ty);
                if (stuck)
                {
                    NpcMover.ClearPath(npc);
                    e.RepathTimer = 0f;
                }
            }
            else if (hasLos && dist < desiredMin && dist > 0.01f)
            {
                var ux = (tx - cx) / dist;
                var uy = (ty - cy) / dist;
                NpcLocomotion.StepDirection(npc, map, -ux * 0.7f - uy * e.StrafeSign * 0.7f,
                    -uy * 0.7f + ux * e.StrafeSign * 0.7f, dt, pace, faceMovement: false);
                NpcPanic.FaceToward(npc, tx, ty);
            }
            else
            {
                NpcLocomotion.StepStop(npc, map, dt);
                NpcLocomotion.StepAnim(npc, false, dt);
            }

            if (!npc.BodyDamage.IsDisarmed && hasLos && dist <= 260f && e.FireCooldown <= 0f)
            {
                _shots.Add(new ShotRequest(npc.Id, tx, ty, e.Spec.WeaponId));
                e.FireCooldown = e.Spec.FireInterval * (0.85f + (float)_rng.NextDouble() * 0.35f);
                e.MagShotsLeft--;
                if (e.MagShotsLeft <= 0)
                {
                    e.ReloadTimer = isShotgun ? 1.55f : 1.35f;
                    e.RepathTimer = 0f;
                }
            }
        }
    }

    private bool TryPlanFishmanVantage(
        Npc npc,
        TileMap map,
        NavGrid nav,
        NavScratch scratch,
        float tx,
        float ty,
        float desiredMin,
        float desiredMax)
    {
        var ts = map.TileSize;
        var sx = npc.TileX(ts);
        var sy = npc.TileY(ts);
        var flood = scratch.FloodBuffer;
        TacticalField.Flood(nav, scratch, sx, sy, 8, flood);

        Span<float> allyAngles = stackalloc float[10];
        var angleCount = 0;
        for (var i = 0; i < _livingEnemiesScratch.Count && angleCount < allyAngles.Length; i++)
        {
            var other = _livingEnemiesScratch[i];
            if (ReferenceEquals(other, npc))
                continue;
            allyAngles[angleCount++] = MathF.Atan2(other.Y + Npc.BodyHeight * 0.5f - ty, other.X + Npc.BodyWidth * 0.5f - tx);
        }

        var ideal = (desiredMin + desiredMax) * 0.5f;
        var bestIdx = -1;
        var bestScore = float.NegativeInfinity;
        for (var i = 1; i < flood.Count; i++)
        {
            var r = flood[i];
            if (_reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;
            var (wx, wy) = nav.TileCenter(r.X, r.Y);
            var d = Hypot(wx - tx, wy - ty);
            if (d < desiredMin * 0.6f || d > 240f)
                continue;
            if (!nav.HasClearSight(wx, wy, tx, ty))
                continue;

            var score = 100f - MathF.Abs(d - ideal) * 0.5f - r.Steps * 5f;
            if (nav.HasCoverAgainst(r.X, r.Y, tx, ty))
                score += 24f;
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
                score += minGap < 0.35f ? -18f : MathF.Min(22f, minGap * 15f);
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        if (bestIdx <= 0)
            return false;

        var chosen = flood[bestIdx];
        _reservations.ReleaseAllFor(npc.Id);
        _reservations.Claim(map.Id, chosen.X, chosen.Y, npc.Id);
        var path = scratch.PathBuffer;
        TacticalField.ReconstructPath(flood, bestIdx, path);
        AStarPathfinder.SmoothTilePath(nav, sx, sy, path);
        NpcMover.SetPath(npc, path);
        return true;
    }

    private static float Hypot(float dx, float dy) => MathF.Sqrt(dx * dx + dy * dy);
}
