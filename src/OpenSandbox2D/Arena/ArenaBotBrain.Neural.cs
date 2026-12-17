using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Neural-policy execution, per-bot self-play overrides and external RL gym hooks for <see cref="ArenaBotBrain"/>.
/// Pure C#.
/// </summary>
public sealed partial class ArenaBotBrain
{
    private const float NeuralDecisionInterval = 0.05f; // 20 Hz recurrent ticks

    /// <summary>Loaded neural policy used by <see cref="BotDifficulty.Neural"/> bots.</summary>
    public ArenaNeuralPolicy? NeuralPolicy { get; set; }

    /// <summary>Sampling temperature for live gameplay (0 = deterministic argmax; ~0.40 = lively varied play).</summary>
    public float NeuralTemperature { get; set; } = 0.40f;

    /// <summary>Optional per-bot frozen policy overrides for self-play league evaluation and training.</summary>
    public Dictionary<string, ArenaNeuralPolicy> PerBotPolicies { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Optional per-bot difficulty overrides for mixed-difficulty training and evaluation.</summary>
    public Dictionary<string, BotDifficulty> PerBotDifficulty { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Set of bot ids driven externally by <see cref="ExternalActionProvider"/> during RL training.</summary>
    public HashSet<string> ExternalBotIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// External RL trainer callback returning the (Move, Aim, Combat) action for a bot id. The trainer reads the
    /// observation through <see cref="BuildCurrentObs"/> before choosing the action.
    /// </summary>
    public Func<string, ArenaNeuralAction>? ExternalActionProvider { get; set; }

    /// <summary>
    /// Optional observer called whenever a brain-driven neural bot makes a decision, with the bot id, the exact
    /// observation the policy saw, and the chosen action. Used by evaluation tooling and tests; null in the game.
    /// </summary>
    public Action<string, float[], ArenaNeuralAction>? DecisionTap { get; set; }

    private readonly float[] _obsScratch = new float[ArenaNeuralPolicy.ObsDim];
    private readonly BotMemory _predictMem = new();
    private string _predictBotId = "";

    /// <summary>Everything a neural bot senses at the start of a tick, before it acts.</summary>
    private struct NeuralSense
    {
        public float Cx, Cy;
        public string WeaponId;
        public Weapon? Weapon;
        public bool IsHunter, UsesCone;
        public float SightRange;
        public ArenaCombatant? Target;
        public float TargetDist;
        public bool HasLos;
        public ArenaCombatant? Second;
        public float NavDirX, NavDirY;
        public bool HasNav;
    }

    private ArenaNeuralPolicy? ResolvePolicyForBot(string botId, BotDifficulty diff)
    {
        if (PerBotPolicies.TryGetValue(botId, out var overridePol))
            return overridePol;
        if (diff == BotDifficulty.Neural)
            return NeuralPolicy;
        return null;
    }

    private bool IsExternallyControlled(string botId) => ExternalBotIds.Contains(botId);

    private void EnsureNav(TileMap map)
    {
        if (_nav is null || !string.Equals(_navMapId, map.Id, StringComparison.OrdinalIgnoreCase))
        {
            _nav = new NavGrid(map);
            _navMapId = map.Id;
            _reservations.Clear();
        }
    }

    private BotMemory GetOrCreateMemory(string botId)
    {
        if (!_mem.TryGetValue(botId, out var mem))
        {
            mem = new BotMemory();
            _mem[botId] = mem;
        }
        return mem;
    }

    private BotDifficultyProfile ProfileFor(string botId, ArenaMatchState match, ArenaBotCatalog botCatalog)
    {
        var diff = PerBotDifficulty.TryGetValue(botId, out var ov) ? ov : match.Config.BotDifficulty;
        return botCatalog.Profile(diff);
    }

    /// <summary>
    /// Start-of-tick bookkeeping for a neural bot: per-life reset, weapon change, damage memory, timers,
    /// target sensing, last-known-position update and the A* guide vector. Mutates <paramref name="mem"/>.
    /// </summary>
    private NeuralSense SenseNeural(
        float dt,
        TileMap map,
        ArenaMatchState match,
        BotDifficultyProfile profile,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        BotMemory mem)
    {
        var s = new NeuralSense
        {
            Cx = npc.X + Npc.BodyWidth * 0.5f,
            Cy = npc.Y + Npc.BodyHeight
        };
        float cx = s.Cx, cy = s.Cy;
        bot.X = cx;
        bot.Y = cy;

        s.WeaponId = match.ActiveWeaponIdFor(bot);
        weapons.TryGetValue(s.WeaponId, out s.Weapon);
        npc.ArenaWeaponId = s.WeaponId;

        s.IsHunter = match.IsHunter(bot);
        s.UsesCone = match.Config.IsFlashlight || (match.Config.IsManhunt && !s.IsHunter);
        if (NeedsLifeReset(mem, cx, cy))
        {
            mem.Initialized = true;
            mem.AimAngle = npc.AimTargetX is { } ax && npc.AimTargetY is { } ay
                ? MathF.Atan2(ay - cy, ax - cx)
                : AngleFromFacing(npc.Facing);
            mem.LastSeenTimer = 0f;
            mem.SearchTimer = 0f;
            mem.SuppressionTimer = 0f;
            mem.CoverHoldTimer = 0f;
            mem.ReloadTimer = 0f;
            mem.BurstCount = 0;
            mem.CoverTile = null;
            mem.Phase = CombatTacticPhase.None;
            mem.LastWeaponId = s.WeaponId;
            mem.MagShotsLeft = MagazineFor(s.Weapon);
            mem.LastHealth = bot.Health;
            mem.LastArmor = bot.ArmorHp;
            mem.TookDamageRecent = 0f;
            mem.NeuralDecisionTimer = 0f;
            Array.Clear(mem.GruHidden);
        }
        mem.LastX = cx;
        mem.LastY = cy;

        if (!string.Equals(mem.LastWeaponId, s.WeaponId, StringComparison.OrdinalIgnoreCase))
        {
            mem.LastWeaponId = s.WeaponId;
            mem.MagShotsLeft = MagazineFor(s.Weapon);
            mem.ReloadTimer = 0f;
        }

        bool tookDamage = bot.Health < mem.LastHealth || bot.ArmorHp < mem.LastArmor;
        mem.LastHealth = bot.Health;
        mem.LastArmor = bot.ArmorHp;
        if (tookDamage)
        {
            mem.TookDamageRecent = 1f;
            var attacker = match.Find(bot.LastDamagedByKey);
            if (attacker is not null && attacker.Alive)
            {
                mem.LastSeenX = attacker.X;
                mem.LastSeenY = attacker.Y;
                mem.LastSeenTimer = 4.0f;
            }
        }
        else
        {
            mem.TookDamageRecent = MathF.Max(0f, mem.TookDamageRecent - dt * 1.5f);
        }

        mem.FireCooldown = MathF.Max(0f, mem.FireCooldown - dt);
        mem.RepathTimer = MathF.Max(0f, mem.RepathTimer - dt);
        mem.LastSeenTimer = MathF.Max(0f, mem.LastSeenTimer - dt);
        mem.CoverRepathCooldown = MathF.Max(0f, mem.CoverRepathCooldown - dt);
        if (mem.ReloadTimer > 0f)
        {
            mem.ReloadTimer = MathF.Max(0f, mem.ReloadTimer - dt);
            if (mem.ReloadTimer <= 0f)
                mem.MagShotsLeft = MagazineFor(s.Weapon);
        }

        // Sense primary & secondary visible enemies (respecting Flashlight cones and Manhunt rules)
        s.SightRange = s.UsesCone
            ? MathF.Min(profile.SightRange, ArenaFlashlight.Range)
            : s.IsHunter ? MathF.Max(profile.SightRange, 480f) : profile.SightRange;
        s.Target = FindBestTarget(
            map, match, bot, cx, cy, s.SightRange, s.UsesCone, s.IsHunter, mem.AimAngle, tookDamage,
            out s.TargetDist, out s.HasLos);
        s.Second = FindSecondaryVisibleTarget(
            match, bot, s.Target, cx, cy, s.SightRange, s.UsesCone, s.IsHunter, mem.AimAngle);

        if (s.Target is not null && s.HasLos)
        {
            mem.LastSeenX = s.Target.X;
            mem.LastSeenY = s.Target.Y;
            mem.LastSeenTimer = 3.5f;
        }

        // Lightweight A* macro-nav guide vector for the observation
        s.HasNav = npc.PathIndex < npc.Path.Count;
        if (s.HasNav)
        {
            var (ntx, nty) = npc.Path[npc.PathIndex];
            float ndx = (ntx + 0.5f) * map.TileSize - cx;
            float ndy = (nty + 0.5f) * map.TileSize - cy;
            float nlen = MathF.Sqrt(ndx * ndx + ndy * ndy);
            if (nlen > 1f)
            {
                s.NavDirX = ndx / nlen;
                s.NavDirY = ndy / nlen;
            }
        }
        return s;
    }

    private void BuildNeuralObs(
        Span<float> dest,
        TileMap map,
        ArenaMatchState match,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        BotMemory mem,
        in NeuralSense s)
    {
        int magSize = Math.Max(1, MagazineFor(s.Weapon));
        ArenaNeuralObs.Build(
            dest,
            map, _nav!, match, npc, bot, weapons, s.Weapon,
            s.Cx, s.Cy, mem.AimAngle,
            magRatio: (float)mem.MagShotsLeft / magSize,
            isReloading: mem.ReloadTimer > 0f,
            fireReady: mem.FireCooldown <= 0f && mem.ReloadTimer <= 0f,
            tookDamageRecent: mem.TookDamageRecent,
            primaryTarget: s.Target,
            primaryHasLos: s.HasLos,
            secondaryTarget: s.Second,
            lastSeenX: mem.LastSeenX,
            lastSeenY: mem.LastSeenY,
            lastSeenTimer: mem.LastSeenTimer,
            navDirX: s.NavDirX,
            navDirY: s.NavDirY,
            hasNavPath: s.HasNav);
    }

    /// <summary>
    /// Builds the observation for a bot and executes a neural (or external RL) action using the same
    /// movement, LOS, Flashlight, Manhunt, weapon and combat rules as scripted bots.
    /// </summary>
    private void StepNeural(
        float dt,
        TileMap map,
        ArenaMatchState match,
        BotDifficultyProfile profile,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        BotMemory mem,
        IReadOnlyList<Npc> botNpcs,
        CombatSystem combat,
        ArenaNeuralPolicy? policy,
        bool useExternal)
    {
        var s = SenseNeural(dt, map, match, profile, weapons, npc, bot, mem);

        // Decision tick at 20 Hz (or every step when externally driven at 20 Hz by Gym)
        mem.NeuralDecisionTimer -= dt;
        if (useExternal && ExternalActionProvider is not null)
        {
            mem.NeuralDecisionTimer = NeuralDecisionInterval;
            mem.LastNeuralAction = ExternalActionProvider(npc.Id);
        }
        else if (mem.NeuralDecisionTimer <= 0f)
        {
            mem.NeuralDecisionTimer = NeuralDecisionInterval;
            if (policy is not null)
            {
                BuildNeuralObs(_obsScratch, map, match, weapons, npc, bot, mem, s);
                mem.LastNeuralAction = policy.Act(_obsScratch, mem.GruHidden, _rng, NeuralTemperature);
                DecisionTap?.Invoke(npc.Id, _obsScratch, mem.LastNeuralAction);
            }
        }

        ExecuteNeuralAction(dt, map, match, profile, weapons, npc, bot, mem, botNpcs, combat, ref s, mem.LastNeuralAction);
    }

    private void ExecuteNeuralAction(
        float dt,
        TileMap map,
        ArenaMatchState match,
        BotDifficultyProfile profile,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        BotMemory mem,
        IReadOnlyList<Npc> botNpcs,
        CombatSystem combat,
        ref NeuralSense s,
        ArenaNeuralAction act)
    {
        float cx = s.Cx, cy = s.Cy;
        var target = s.Target;
        bool hasLos = s.HasLos;
        float targetDist = s.TargetDist;
        string weaponId = s.WeaponId;
        var activeWeapon = s.Weapon;
        bool isManhuntHunter = s.IsHunter;
        bool usesConeVision = s.UsesCone;

        float moveSpeed = BaseBotSpeed * profile.MoveSpeedScale * bot.Perk.MoveSpeedScale * npc.BodyDamage.MoveSpeedScale;
        if (isManhuntHunter)
            moveSpeed *= 1.15f;
        float turnSpeed = TurnSpeedFor(profile.Difficulty);
        bool isMelee = activeWeapon is { IsMelee: true };
        int curTx = Math.Clamp((int)(cx / map.TileSize), 0, map.Width - 1);
        int curTy = Math.Clamp((int)(cy / map.TileSize), 0, map.Height - 1);

        // --- Execute Move head (0..7 compass, 8=stop, 9=A* pursuit/patrol, 10=directional cover) ---
        float vx = 0f, vy = 0f;
        if (act.Move == ArenaNeuralPolicy.MoveNavCover && !isMelee && (target is not null || mem.LastSeenTimer > 0f))
        {
            float threatX = target?.X ?? mem.LastSeenX;
            float threatY = target?.Y ?? mem.LastSeenY;
            if (mem.CoverRepathCooldown <= 0f || npc.PathIndex >= npc.Path.Count)
            {
                mem.CoverRepathCooldown = 0.65f;
                if (!TryPlanCoverTile(npc, map, curTx, curTy, threatX, threatY, mem, maxSteps: 6))
                {
                    // No cover nearby: back away from threat
                    float bdx = cx - threatX;
                    float bdy = cy - threatY;
                    float blen = MathF.Sqrt(bdx * bdx + bdy * bdy);
                    if (blen > 1f) { vx = bdx / blen; vy = bdy / blen; }
                }
            }
            if (npc.PathIndex < npc.Path.Count)
                FollowPath(npc, map, cx, cy, out vx, out vy);
        }
        else if (act.Move == ArenaNeuralPolicy.MoveNavPursuit)
        {
            if (mem.RepathTimer <= 0f || npc.PathIndex >= npc.Path.Count)
            {
                mem.RepathTimer = isManhuntHunter ? 0.50f : 0.85f;
                TileCoord goal = PickGoalTile(map, match, bot, cx, cy, target, usesConeVision, mem);
                var (gx, gy) = _nav!.ResolveWalkable(goal.X, goal.Y);
                if (AStarPathfinder.FindPath(_nav, _scratch, curTx, curTy, gx, gy, npc.Path, useTerrainCosts: false, maxExpanded: MaxPathExpanded))
                {
                    AStarPathfinder.SmoothTilePath(_nav, curTx, curTy, npc.Path);
                    npc.PathIndex = 0;
                }
            }
            FollowPath(npc, map, cx, cy, out vx, out vy);
        }
        else if (act.Move >= 0 && act.Move < 8)
        {
            (vx, vy) = ArenaNeuralObs.MoveActionVector(act.Move);
        }

        // --- Execute Aim head ---
        mem.AimAngle = NeuralAimOutcome(
            act.Aim, mem.AimAngle,
            target is not null && hasLos, target?.X ?? 0f, target?.Y ?? 0f,
            mem.LastSeenTimer, mem.LastSeenX, mem.LastSeenY,
            vx, vy, cx, cy, usesConeVision, turnSpeed, dt);

        float aimCos = MathF.Cos(mem.AimAngle);
        float aimSin = MathF.Sin(mem.AimAngle);
        if (target is not null && hasLos)
        {
            npc.AimTargetX = cx + aimCos * MathF.Max(32f, targetDist);
            npc.AimTargetY = cy + aimSin * MathF.Max(32f, targetDist);
            npc.Facing = FacingFromDir(aimCos, aimSin);
        }
        else if (usesConeVision)
        {
            npc.AimTargetX = cx + aimCos * 64f;
            npc.AimTargetY = cy + aimSin * 64f;
            npc.Facing = FacingFromDir(aimCos, aimSin);
        }
        else
        {
            npc.AimTargetX = null;
            npc.AimTargetY = null;
            npc.Facing = vx * vx + vy * vy > 0.01f ? FacingFromDir(vx, vy) : FacingFromDir(aimCos, aimSin);
        }

        // --- Execute Combat head ---
        switch (act.Combat)
        {
            case ArenaNeuralPolicy.CombatKillstreak:
                if (match.Config.AllowsKillstreaks && ArenaStreakSystem.HighestReady(bot) != ArenaStreakKind.None)
                {
                    float sx = target?.X ?? (mem.LastSeenTimer > 0f ? mem.LastSeenX : cx);
                    float sy = target?.Y ?? (mem.LastSeenTimer > 0f ? mem.LastSeenY : cy);
                    if (ArenaStreakSystem.HighestReady(bot) != ArenaStreakKind.MortarStrike || target is not null || mem.LastSeenTimer > 0f)
                        match.TryActivateStreak(bot.Key, sx, sy);
                }
                break;

            case ArenaNeuralPolicy.CombatSwap:
                if (match.Config.Mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt) && mem.ReloadTimer <= 0f)
                {
                    bot.ActivePrimary = !bot.ActivePrimary;
                    weaponId = match.ActiveWeaponIdFor(bot);
                    weapons.TryGetValue(weaponId, out activeWeapon);
                    npc.ArenaWeaponId = weaponId;
                    mem.LastWeaponId = weaponId;
                    mem.MagShotsLeft = MagazineFor(activeWeapon);
                    mem.FireCooldown = MathF.Max(mem.FireCooldown, 0.22f);
                }
                break;

            case ArenaNeuralPolicy.CombatReload:
                if (!isMelee && mem.ReloadTimer <= 0f && mem.MagShotsLeft < MagazineFor(activeWeapon))
                {
                    float reload = activeWeapon?.ReloadTime > 0.1f ? activeWeapon.ReloadTime * 0.85f : 1.35f;
                    mem.ReloadTimer = MathF.Max(0.8f, reload);
                }
                break;

            case ArenaNeuralPolicy.CombatFire:
                if (mem.FireCooldown <= 0f && mem.ReloadTimer <= 0f)
                {
                    bool safeRpg = activeWeapon is null || !activeWeapon.IsExplosive ||
                                   (target is null || !hasLos || targetDist >= 62f);
                    float maxShootDist = activeWeapon is null ? s.SightRange : MathF.Min(s.SightRange, activeWeapon.Range * 0.98f);
                    bool inRange = target is not null && hasLos && targetDist <= maxShootDist;
                    // Only pull trigger when target is visible in range (prevents blind wall-shooting spam)
                    if (inRange && safeRpg)
                    {
                        float errRad = Weapon.DegToRad(((float)_rng.NextDouble() * 2f - 1f) * profile.AimErrorDegrees);
                        float fireAngle = mem.AimAngle + errRad;
                        float fx = MathF.Cos(fireAngle);
                        float fy = MathF.Sin(fireAngle);
                        combat.FireNpc(npc, cx + fx * MathF.Max(32f, targetDist), cy + fy * MathF.Max(32f, targetDist), map, weaponId);
                        match.RecordShotForRadar(bot.Key, cx, cy, weaponId);

                        float baseInterval = activeWeapon?.FireInterval ?? 0.35f;
                        mem.FireCooldown = MathF.Max(0.10f, baseInterval * profile.FireCadenceScale * (0.85f + (float)_rng.NextDouble() * 0.35f));

                        if (!isMelee)
                        {
                            mem.MagShotsLeft--;
                            if (mem.MagShotsLeft <= 0)
                            {
                                float reload = activeWeapon?.ReloadTime > 0.1f ? activeWeapon.ReloadTime * 0.85f : 1.35f;
                                mem.ReloadTimer = MathF.Max(0.8f, reload);
                            }
                        }
                    }
                }
                break;
        }

        ApplyBotMovement(dt, map, npc, bot, mem, botNpcs, vx, vy, moveSpeed);
    }

    /// <summary>
    /// Aim angle a neural bot ends up with after one tick of aim action <paramref name="aim"/>.
    /// Shared by live execution and by expert-label projection so both use the same actuator.
    /// </summary>
    private static float NeuralAimOutcome(
        int aim,
        float aimAngle,
        bool hasVisibleTarget,
        float targetX,
        float targetY,
        float lastSeenTimer,
        float lastSeenX,
        float lastSeenY,
        float vx,
        float vy,
        float cx,
        float cy,
        bool usesConeVision,
        float turnSpeed,
        float dt)
    {
        float desiredAngle = aimAngle;
        switch (aim)
        {
            case ArenaNeuralPolicy.AimLockTarget:
                if (hasVisibleTarget)
                    desiredAngle = MathF.Atan2(targetY - cy, targetX - cx);
                else if (lastSeenTimer > 0f)
                    desiredAngle = MathF.Atan2(lastSeenY - cy, lastSeenX - cx);
                else if (vx * vx + vy * vy > 0.01f)
                    desiredAngle = MathF.Atan2(vy, vx);
                return usesConeVision
                    ? ArenaFlashlight.TurnToward(aimAngle, desiredAngle, turnSpeed * 1.35f * dt)
                    : ArenaFlashlight.TurnToward(aimAngle, desiredAngle, turnSpeed * 2.2f * dt);

            case ArenaNeuralPolicy.AimTurnLeftFast:
                return ArenaFlashlight.WrapAngle(aimAngle - turnSpeed * 1.15f * dt);
            case ArenaNeuralPolicy.AimTurnLeftSlow:
                return ArenaFlashlight.WrapAngle(aimAngle - turnSpeed * 0.45f * dt);
            case ArenaNeuralPolicy.AimTurnRightSlow:
                return ArenaFlashlight.WrapAngle(aimAngle + turnSpeed * 0.45f * dt);
            case ArenaNeuralPolicy.AimTurnRightFast:
                return ArenaFlashlight.WrapAngle(aimAngle + turnSpeed * 1.15f * dt);

            case ArenaNeuralPolicy.AimLookLkpOrMove:
                if (lastSeenTimer > 0f)
                    desiredAngle = MathF.Atan2(lastSeenY - cy, lastSeenX - cx);
                else if (vx * vx + vy * vy > 0.01f)
                    desiredAngle = MathF.Atan2(vy, vx);
                return ArenaFlashlight.TurnToward(aimAngle, desiredAngle, turnSpeed * 1.2f * dt);

            case ArenaNeuralPolicy.AimHold:
            default:
                return aimAngle;
        }
    }

    private ArenaCombatant? FindSecondaryVisibleTarget(
        ArenaMatchState match,
        ArenaCombatant self,
        ArenaCombatant? primary,
        float cx,
        float cy,
        float sightRange,
        bool usesConeVision,
        bool isManhuntHunter,
        float aimAngle)
    {
        if (primary is null || _nav is null)
            return null;
        ArenaCombatant? best = null;
        float bestDist = float.MaxValue;
        float sightY = cy - ArenaFlashlight.SightOffsetAboveFeet;
        foreach (var c in match.Combatants)
        {
            if (!c.Alive || ReferenceEquals(c, primary) || string.Equals(c.Key, self.Key, StringComparison.OrdinalIgnoreCase))
                continue;
            if (match.Config.HasTeams && self.Team != ArenaTeam.None && c.Team == self.Team)
                continue;
            float dx = c.X - cx;
            float dy = c.Y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist >= bestDist || dist > sightRange)
                continue;
            bool los = usesConeVision
                ? ArenaFlashlight.CanSee(_nav, cx, sightY, aimAngle, c.X, c.Y - ArenaFlashlight.SightOffsetAboveFeet, sightRange)
                : _nav.HasClearSight(cx, cy, c.X, c.Y);
            if (los)
            {
                best = c;
                bestDist = dist;
            }
        }
        return best;
    }

    /// <summary>
    /// Builds the observation the bot's next <see cref="StepAll"/> tick will compute, given that tick's
    /// <paramref name="dt"/>, without changing the bot's memory: the start-of-tick bookkeeping runs on a scratch
    /// copy. An external trainer that acts on this vector therefore sees exactly what live inference would see.
    /// Returns false (and clears <paramref name="dest"/>) if the bot is dead.
    /// </summary>
    public bool BuildCurrentObs(
        TileMap map,
        ArenaMatchState match,
        ArenaBotCatalog botCatalog,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        Span<float> dest,
        float dt = 0.025f)
    {
        dest.Clear();
        _predictBotId = "";
        if (!bot.Alive || npc.IsDead)
            return false;

        EnsureNav(map);
        var mem = GetOrCreateMemory(npc.Id);
        var profile = ProfileFor(npc.Id, match, botCatalog);
        _predictMem.CopyScalarsFrom(mem);
        var s = SenseNeural(dt, map, match, profile, weapons, npc, bot, _predictMem);
        BuildNeuralObs(dest, map, match, weapons, npc, bot, _predictMem, s);
        _predictSense = s;
        _predictBotId = npc.Id;
        return true;
    }
}
