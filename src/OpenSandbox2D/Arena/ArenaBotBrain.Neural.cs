using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Neural-policy execution, per-bot self-play overrides, external RL gym hooks, and Behavioral Cloning
/// expert demonstration recording for <see cref="ArenaBotBrain"/>. Pure C#.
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

    /// <summary>External RL trainer callback receiving (botId, obs[72]) and returning (Move, Aim, Combat).</summary>
    public Func<string, float[], ArenaNeuralAction>? ExternalActionProvider { get; set; }

    /// <summary>Optional callback invoked at 20 Hz during scripted Veteran play to record Behavioral Cloning pairs.</summary>
    public Action<string, float[], ArenaNeuralAction>? OnExpertDemoStep { get; set; }

    private readonly float[] _obsScratch = new float[ArenaNeuralPolicy.ObsDim];

    private ArenaNeuralPolicy? ResolvePolicyForBot(string botId, BotDifficulty diff)
    {
        if (PerBotPolicies.TryGetValue(botId, out var overridePol))
            return overridePol;
        if (diff == BotDifficulty.Neural)
            return NeuralPolicy;
        return null;
    }

    private bool IsExternallyControlled(string botId) => ExternalBotIds.Contains(botId);

    /// <summary>
    /// Builds the exact 72-float observation for a bot and executes a neural (or external RL) action
    /// using the identical movement, LOS, Flashlight, Manhunt, weapon, and combat rules as scripted bots.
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
        float cx = npc.X + Npc.BodyWidth * 0.5f;
        float cy = npc.Y + Npc.BodyHeight;
        bot.X = cx;
        bot.Y = cy;

        string weaponId = match.ActiveWeaponIdFor(bot);
        weapons.TryGetValue(weaponId, out var activeWeapon);
        npc.ArenaWeaponId = weaponId;

        bool isManhuntHunter = match.IsHunter(bot);
        bool usesConeVision = match.Config.IsFlashlight || (match.Config.IsManhunt && !isManhuntHunter);
        float moveJumpSq = (cx - mem.LastX) * (cx - mem.LastX) + (cy - mem.LastY) * (cy - mem.LastY);
        if (!mem.Initialized || moveJumpSq > 48f * 48f)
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
            mem.LastWeaponId = weaponId;
            mem.MagShotsLeft = MagazineFor(activeWeapon);
            mem.LastHealth = bot.Health;
            mem.LastArmor = bot.ArmorHp;
            mem.TookDamageRecent = 0f;
            mem.NeuralDecisionTimer = 0f;
            Array.Clear(mem.GruHidden);
        }
        mem.LastX = cx;
        mem.LastY = cy;

        if (!string.Equals(mem.LastWeaponId, weaponId, StringComparison.OrdinalIgnoreCase))
        {
            mem.LastWeaponId = weaponId;
            mem.MagShotsLeft = MagazineFor(activeWeapon);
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
                mem.MagShotsLeft = MagazineFor(activeWeapon);
        }

        // Sense primary & secondary visible enemies (respecting Flashlight cones and Manhunt rules!)
        float sightRange = usesConeVision
            ? MathF.Min(profile.SightRange, ArenaFlashlight.Range)
            : isManhuntHunter ? MathF.Max(profile.SightRange, 480f) : profile.SightRange;
        ArenaCombatant? target = FindBestTarget(
            map, match, bot, cx, cy, sightRange, usesConeVision, isManhuntHunter, mem.AimAngle, tookDamage,
            out float targetDist, out bool hasLos);
        ArenaCombatant? secondTarget = FindSecondaryVisibleTarget(
            match, bot, target, cx, cy, sightRange, usesConeVision, isManhuntHunter, mem.AimAngle);

        if (target is not null && hasLos)
        {
            mem.LastSeenX = target.X;
            mem.LastSeenY = target.Y;
            mem.LastSeenTimer = 3.5f;
        }

        // Maintain lightweight A* macro-nav guide vector for the observation
        float navDirX = 0f, navDirY = 0f;
        bool hasNavPath = npc.PathIndex < npc.Path.Count;
        if (hasNavPath)
        {
            var (ntx, nty) = npc.Path[npc.PathIndex];
            float ndx = (ntx + 0.5f) * map.TileSize - cx;
            float ndy = (nty + 0.5f) * map.TileSize - cy;
            float nlen = MathF.Sqrt(ndx * ndx + ndy * ndy);
            if (nlen > 1f)
            {
                navDirX = ndx / nlen;
                navDirY = ndy / nlen;
            }
        }

        // Decision tick at 20 Hz (or every step when externally driven at 20 Hz by Gym)
        mem.NeuralDecisionTimer -= dt;
        if (useExternal || mem.NeuralDecisionTimer <= 0f)
        {
            mem.NeuralDecisionTimer = NeuralDecisionInterval;
            int magSize = Math.Max(1, MagazineFor(activeWeapon));
            ArenaNeuralObs.Build(
                _obsScratch,
                map, _nav!, match, npc, bot, activeWeapon,
                cx, cy, mem.AimAngle,
                magRatio: (float)mem.MagShotsLeft / magSize,
                isReloading: mem.ReloadTimer > 0f,
                fireReady: mem.FireCooldown <= 0f && mem.ReloadTimer <= 0f,
                tookDamageRecent: mem.TookDamageRecent,
                primaryTarget: target,
                primaryHasLos: hasLos,
                secondaryTarget: secondTarget,
                lastSeenX: mem.LastSeenX,
                lastSeenY: mem.LastSeenY,
                lastSeenTimer: mem.LastSeenTimer,
                navDirX: navDirX,
                navDirY: navDirY,
                hasNavPath: hasNavPath);

            if (useExternal && ExternalActionProvider is not null)
                mem.LastNeuralAction = ExternalActionProvider(npc.Id, _obsScratch);
            else if (policy is not null)
                mem.LastNeuralAction = policy.Act(_obsScratch, mem.GruHidden, _rng, NeuralTemperature);
        }

        var act = mem.LastNeuralAction;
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
                    // No cover nearby: back away laterally from threat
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
        float desiredAngle = mem.AimAngle;
        switch (act.Aim)
        {
            case ArenaNeuralPolicy.AimLockTarget:
                if (target is not null && hasLos)
                    desiredAngle = MathF.Atan2(target.Y - cy, target.X - cx);
                else if (mem.LastSeenTimer > 0f)
                    desiredAngle = MathF.Atan2(mem.LastSeenY - cy, mem.LastSeenX - cx);
                else if (vx * vx + vy * vy > 0.01f)
                    desiredAngle = MathF.Atan2(vy, vx);
                mem.AimAngle = usesConeVision
                    ? ArenaFlashlight.TurnToward(mem.AimAngle, desiredAngle, turnSpeed * 1.35f * dt)
                    : ArenaFlashlight.TurnToward(mem.AimAngle, desiredAngle, turnSpeed * 2.2f * dt);
                break;

            case ArenaNeuralPolicy.AimTurnLeftFast:
                mem.AimAngle = ArenaFlashlight.WrapAngle(mem.AimAngle - turnSpeed * 1.15f * dt);
                break;
            case ArenaNeuralPolicy.AimTurnLeftSlow:
                mem.AimAngle = ArenaFlashlight.WrapAngle(mem.AimAngle - turnSpeed * 0.45f * dt);
                break;
            case ArenaNeuralPolicy.AimTurnRightSlow:
                mem.AimAngle = ArenaFlashlight.WrapAngle(mem.AimAngle + turnSpeed * 0.45f * dt);
                break;
            case ArenaNeuralPolicy.AimTurnRightFast:
                mem.AimAngle = ArenaFlashlight.WrapAngle(mem.AimAngle + turnSpeed * 1.15f * dt);
                break;
            case ArenaNeuralPolicy.AimLookLkpOrMove:
                if (mem.LastSeenTimer > 0f)
                    desiredAngle = MathF.Atan2(mem.LastSeenY - cy, mem.LastSeenX - cx);
                else if (vx * vx + vy * vy > 0.01f)
                    desiredAngle = MathF.Atan2(vy, vx);
                mem.AimAngle = ArenaFlashlight.TurnToward(mem.AimAngle, desiredAngle, turnSpeed * 1.2f * dt);
                break;
            case ArenaNeuralPolicy.AimHold:
            default:
                break;
        }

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
                    float maxShootDist = activeWeapon is null ? sightRange : MathF.Min(sightRange, activeWeapon.Range * 0.98f);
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
    /// Builds the current 72-float observation vector for <paramref name="bot"/> into <paramref name="dest"/>.
    /// Returns false (and clears <paramref name="dest"/>) if the bot is dead or navigation isn't ready yet.
    /// </summary>
    public bool BuildCurrentObs(
        TileMap map,
        ArenaMatchState match,
        ArenaBotCatalog botCatalog,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        Span<float> dest)
    {
        dest.Clear();
        if (!bot.Alive || npc.IsDead)
            return false;

        if (_nav is null || _navMapId != map.Id)
        {
            _nav = new NavGrid(map);
            _navMapId = map.Id;
        }

        if (!_mem.TryGetValue(npc.Id, out var mem))
        {
            mem = new BotMemory();
            _mem[npc.Id] = mem;
        }

        float cx = npc.X + Npc.BodyWidth * 0.5f;
        float cy = npc.Y + Npc.BodyHeight;
        bot.X = cx;
        bot.Y = cy;

        string weaponId = match.ActiveWeaponIdFor(bot);
        weapons.TryGetValue(weaponId, out var activeWeapon);
        bool isManhuntHunter = match.IsHunter(bot);
        bool usesConeVision = match.Config.IsFlashlight || (match.Config.IsManhunt && !isManhuntHunter);
        var botDiff = PerBotDifficulty.TryGetValue(npc.Id, out var ovDiff) ? ovDiff : match.Config.BotDifficulty;
        var profile = botCatalog.Profile(botDiff);
        float sightRange = usesConeVision
            ? MathF.Min(profile.SightRange, ArenaFlashlight.Range)
            : isManhuntHunter ? MathF.Max(profile.SightRange, 480f) : profile.SightRange;

        float aimAngle = mem.Initialized
            ? mem.AimAngle
            : AngleFromFacing(npc.Facing);

        var target = FindBestTarget(map, match, bot, cx, cy, sightRange, usesConeVision, isManhuntHunter, aimAngle, false, out _, out bool hasLos);
        var second = FindSecondaryVisibleTarget(match, bot, target, cx, cy, sightRange, usesConeVision, isManhuntHunter, aimAngle);

        float navDirX = 0f, navDirY = 0f;
        bool hasNav = npc.PathIndex < npc.Path.Count;
        if (hasNav)
        {
            var (ntx, nty) = npc.Path[npc.PathIndex];
            float ndx = (ntx + 0.5f) * map.TileSize - cx;
            float ndy = (nty + 0.5f) * map.TileSize - cy;
            float nlen = MathF.Sqrt(ndx * ndx + ndy * ndy);
            if (nlen > 1f) { navDirX = ndx / nlen; navDirY = ndy / nlen; }
        }

        int magSize = Math.Max(1, MagazineFor(activeWeapon));
        float magRatio = mem.Initialized ? (float)mem.MagShotsLeft / magSize : 1f;
        ArenaNeuralObs.Build(
            dest, map, _nav, match, npc, bot, activeWeapon,
            cx, cy, aimAngle,
            magRatio,
            mem.ReloadTimer > 0f,
            mem.FireCooldown <= 0f && mem.ReloadTimer <= 0f,
            mem.TookDamageRecent,
            target, hasLos, second,
            mem.LastSeenX, mem.LastSeenY, mem.LastSeenTimer,
            navDirX, navDirY, hasNav);
        return true;
    }

    public static int CountReadyStreaks(ArenaCombatant bot)
        => (bot.UavReady ? 1 : 0) + (bot.FlakReady ? 1 : 0) + (bot.MortarReady ? 1 : 0);

    /// <summary>
    /// Helper for Stage 1 Behavioral Cloning: builds an observation for any bot currently running the scripted
    /// <see cref="StepOne"/> brain and infers the equivalent <see cref="ArenaNeuralAction"/> from its state delta.
    /// </summary>
    public void RecordExpertStepForBot(
        TileMap map,
        ArenaMatchState match,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        float prevAimAngle,
        int prevMagShots,
        bool prevActivePrimary,
        int prevReadyStreaks,
        ArenaNeuralAction? explicitOverride = null)
    {
        if (OnExpertDemoStep is null || _nav is null || !_mem.TryGetValue(npc.Id, out var mem))
            return;

        float cx = npc.X + Npc.BodyWidth * 0.5f;
        float cy = npc.Y + Npc.BodyHeight;
        string weaponId = match.ActiveWeaponIdFor(bot);
        weapons.TryGetValue(weaponId, out var activeWeapon);
        bool isManhuntHunter = match.IsHunter(bot);
        bool usesConeVision = match.Config.IsFlashlight || (match.Config.IsManhunt && !isManhuntHunter);
        float sightRange = usesConeVision ? ArenaFlashlight.Range : isManhuntHunter ? 480f : 370f;
        var target = FindBestTarget(map, match, bot, cx, cy, sightRange, usesConeVision, isManhuntHunter, mem.AimAngle, false, out _, out bool hasLos);
        var second = FindSecondaryVisibleTarget(match, bot, target, cx, cy, sightRange, usesConeVision, isManhuntHunter, mem.AimAngle);

        float navDirX = 0f, navDirY = 0f;
        bool hasNav = npc.PathIndex < npc.Path.Count;
        if (hasNav)
        {
            var (ntx, nty) = npc.Path[npc.PathIndex];
            float ndx = (ntx + 0.5f) * map.TileSize - cx;
            float ndy = (nty + 0.5f) * map.TileSize - cy;
            float nlen = MathF.Sqrt(ndx * ndx + ndy * ndy);
            if (nlen > 1f) { navDirX = ndx / nlen; navDirY = ndy / nlen; }
        }

        int magSize = Math.Max(1, MagazineFor(activeWeapon));
        ArenaNeuralObs.Build(
            _obsScratch, map, _nav, match, npc, bot, activeWeapon,
            cx, cy, prevAimAngle,
            (float)prevMagShots / magSize,
            mem.ReloadTimer > 0f,
            mem.FireCooldown <= 0f && mem.ReloadTimer <= 0f,
            mem.SuppressionTimer > 0f ? 1f : 0f,
            target, hasLos, second,
            mem.LastSeenX, mem.LastSeenY, mem.LastSeenTimer,
            navDirX, navDirY, hasNav);

        if (explicitOverride is { } ov)
        {
            OnExpertDemoStep(npc.Id, _obsScratch, ov);
            return;
        }

        // Infer expert move action
        int moveAct;
        if (mem.Phase is CombatTacticPhase.MovingToCover or CombatTacticPhase.InCover)
            moveAct = ArenaNeuralPolicy.MoveNavCover;
        else if (!hasLos && hasNav)
            moveAct = ArenaNeuralPolicy.MoveNavPursuit;
        else
            moveAct = ArenaNeuralObs.QuantizeMoveDir(npc.VelX, npc.VelY);

        // Infer expert aim action
        int aimAct;
        if (target is not null && hasLos)
        {
            aimAct = ArenaNeuralPolicy.AimLockTarget;
        }
        else
        {
            float dAng = ArenaFlashlight.WrapAngle(mem.AimAngle - prevAimAngle);
            if (dAng < -0.18f) aimAct = ArenaNeuralPolicy.AimTurnLeftFast;
            else if (dAng < -0.04f) aimAct = ArenaNeuralPolicy.AimTurnLeftSlow;
            else if (dAng > 0.18f) aimAct = ArenaNeuralPolicy.AimTurnRightFast;
            else if (dAng > 0.04f) aimAct = ArenaNeuralPolicy.AimTurnRightSlow;
            else aimAct = ArenaNeuralPolicy.AimLookLkpOrMove;
        }

        // Infer expert combat action
        int combatAct = ArenaNeuralPolicy.CombatHoldFire;
        if (CountReadyStreaks(bot) < prevReadyStreaks)
            combatAct = ArenaNeuralPolicy.CombatKillstreak;
        else if (bot.ActivePrimary != prevActivePrimary)
            combatAct = ArenaNeuralPolicy.CombatSwap;
        else if (mem.ReloadTimer > 0f && prevMagShots > 0)
            combatAct = ArenaNeuralPolicy.CombatReload;
        else if (mem.MagShotsLeft < prevMagShots || (activeWeapon is { IsMelee: true } && target is not null && hasLos && mem.FireCooldown > 0.15f))
            combatAct = ArenaNeuralPolicy.CombatFire;

        OnExpertDemoStep(npc.Id, _obsScratch, new ArenaNeuralAction(moveAct, aimAct, combatAct));
    }

    public bool TryGetBotTelemetry(string botId, out float aimAngle, out int magShots)
    {
        if (_mem.TryGetValue(botId, out var mem))
        {
            aimAngle = mem.AimAngle;
            magShots = mem.MagShotsLeft;
            return true;
        }
        aimAngle = 0f;
        magShots = 8;
        return false;
    }
}
