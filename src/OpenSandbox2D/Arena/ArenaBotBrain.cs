using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Tactical weapon-aware AI controller for Arena bot fighters across 4 difficulty tiers
/// (Recruit, Regular, Hardened, Veteran). Reuses OpenSandbox2D's <see cref="NavGrid"/>,
/// <see cref="TacticalField"/>, <see cref="AStarPathfinder"/>, and <see cref="TacticalReservations"/>
/// for directional cover, cover-peek rhythms, reloads, low-HP retreats, gunfire radar investigation,
/// and smooth crowd-separated movement.
/// </summary>
public sealed partial class ArenaBotBrain
{
    /// <summary>Speed bonus of the Manhunt hunter, the same for bots and players.</summary>
    public const float ManhuntHunterSpeedScale = 1.18f;
    private const float WaypointReachDist = 14f;
    private const float BotSeparationRadius = 15f;
    private const float BotSeparationWeight = 0.42f;
    // Enough to cross the largest battleground (88x60) around its cover; a failed search leaves the bot standing.
    private const int MaxPathExpanded = 6000;
    // Battle Royale maps are about three times the size of the largest battleground.
    private const int MaxPathExpandedRoyale = 20000;
    private int PathBudget => _navLarge ? MaxPathExpandedRoyale : MaxPathExpanded;
    private bool _navLarge;

    private readonly Dictionary<string, BotMemory> _mem = new(StringComparer.OrdinalIgnoreCase);
    private readonly NavScratch _scratch = new();
    private readonly TacticalReservations _reservations = new();
    private readonly Random _rng;
    private NavGrid? _nav;
    private string _navMapId = "";
    /// <summary>The bot bodies of the current match, so a bot can read another bot's visible injuries.</summary>
    private IReadOnlyList<Npc>? _botBodies;

    /// <summary>
    /// Gives the brain the bot bodies before its first <see cref="StepAll"/> (which also sets them), so an
    /// observation built ahead of the first tick sees the same injuries the first live decision will.
    /// </summary>
    public void AttachBotBodies(IReadOnlyList<Npc> botNpcs) => _botBodies = botNpcs;

    public ArenaBotBrain(int seed = 313)
    {
        _rng = new Random(seed);
    }

    public void Reset()
    {
        _mem.Clear();
        _reservations.Clear();
        _shadowNpcs.Clear();
        _nav = null;
        _navMapId = "";
    }

    /// <summary>
    /// Start of a new round inside the same match (Manhunt). Every bot starts a fresh life, but layout-2 neural
    /// bots keep their recurrent memory and what they learned about each enemy, so they can adapt across rounds.
    /// </summary>
    public void ResetForNewRound()
    {
        foreach (var mem in _mem.Values)
        {
            mem.Initialized = false;
            mem.NeuralDecisionTimer = 0f;
        }
        _reservations.Clear();
        _shadowNpcs.Clear();
        _nav = null;
        _navMapId = "";
    }

    public void StepAll(
        float dt,
        TileMap map,
        ArenaMatchState match,
        ArenaBotCatalog botCatalog,
        IReadOnlyDictionary<string, Weapon> weapons,
        IReadOnlyList<Npc> botNpcs,
        CombatSystem combat)
    {
        if (match.Phase != ArenaMatchPhase.Playing)
            return;

        if (_nav is null || !string.Equals(_navMapId, map.Id, StringComparison.OrdinalIgnoreCase))
        {
            _nav = new NavGrid(map);
            _navMapId = map.Id;
            _navLarge = map.Width * map.Height > 12000;
            _reservations.Clear();
        }

        var defaultProfile = botCatalog.Profile(match.Config.BotDifficulty);

        _botBodies = botNpcs;

        foreach (var npc in botNpcs)
        {
            if (!npc.IsArenaBot)
                continue;
            var bot = match.FindBot(npc.Id);
            if (npc.IsDead || bot is null || !bot.Alive)
            {
                _reservations.ReleaseAllFor(npc.Id);
                if (_mem.TryGetValue(npc.Id, out var deadMem))
                {
                    if (!KeepsMemoryAcrossLives(npc.Id, match))
                        Array.Clear(deadMem.GruHidden);
                    deadMem.Initialized = false;
                }
                continue;
            }

            if (!_mem.TryGetValue(npc.Id, out var mem))
            {
                mem = new BotMemory();
                _mem[npc.Id] = mem;
            }

            var botDiff = PerBotDifficulty.TryGetValue(npc.Id, out var ovDiff)
                ? ovDiff
                : match.Config.BotDifficulty;
            var profile = botDiff == match.Config.BotDifficulty ? defaultProfile : botCatalog.Profile(botDiff);

            // Route to Neural policy / External RL trainer when configured for this bot
            var policy = ResolvePolicyForBot(npc.Id, botDiff);
            if (ExternalActionProvider is not null && IsExternallyControlled(npc.Id))
            {
                StepNeural(dt, map, match, profile, weapons, npc, bot, mem, botNpcs, combat, policy: null, useExternal: true);
                continue;
            }
            if (policy is not null)
            {
                StepNeural(dt, map, match, profile, weapons, npc, bot, mem, botNpcs, combat, policy, useExternal: false);
                continue;
            }

            StepOne(dt, map, match, profile, weapons, npc, bot, mem, botNpcs, combat);
        }
    }

    private void StepOne(
        float dt,
        TileMap map,
        ArenaMatchState match,
        BotDifficultyProfile profile,
        IReadOnlyDictionary<string, Weapon> weapons,
        Npc npc,
        ArenaCombatant bot,
        BotMemory mem,
        IReadOnlyList<Npc> botNpcs,
        CombatSystem? combat)
    {
        float cx = npc.X + Npc.BodyWidth * 0.5f;
        float cy = npc.Y + Npc.BodyHeight;
        bot.X = cx;
        bot.Y = cy;

        // Select active weapon early so magazine tracking matches current weapon
        string weaponId = match.ActiveWeaponIdFor(bot);
        weapons.TryGetValue(weaponId, out var activeWeapon);
        npc.ArenaWeaponId = weaponId;

        bool isManhuntHunter = match.IsHunter(bot);
        bool usesConeVision = match.Config.IsFlashlight || (match.Config.IsManhunt && !isManhuntHunter);
        if (NeedsLifeReset(mem, cx, cy))
            ResetScriptedMemoryForLife(mem, npc, bot, cx, cy, weaponId, activeWeapon);
        mem.LastX = cx;
        mem.LastY = cy;

        if (!string.Equals(mem.LastWeaponId, weaponId, StringComparison.OrdinalIgnoreCase))
        {
            SwitchMagazine(mem, bot, weaponId, activeWeapon);
            mem.BurstCount = 0;
        }

        bool tookDamage = bot.Health < mem.LastHealth || bot.ArmorHp < mem.LastArmor;
        mem.LastHealth = bot.Health;
        mem.LastArmor = bot.ArmorHp;
        // Same decaying hit signal the neural brain keeps (observation slot 7), so expert and learner memories agree.
        mem.TookDamageRecent = tookDamage ? 1f : MathF.Max(0f, mem.TookDamageRecent - dt * 1.5f);

        if (tookDamage)
        {
            var attacker = match.Find(bot.LastDamagedByKey);
            if (attacker is not null && attacker.Alive)
            {
                mem.LastSeenX = attacker.X;
                mem.LastSeenY = attacker.Y;
                mem.LastSeenTimer = 4.0f;
                float toAttacker = MathF.Atan2(attacker.Y - cy, attacker.X - cx);
                if (usesConeVision)
                {
                    float noise = ((float)_rng.NextDouble() * 2f - 1f) * 0.65f;
                    mem.SearchAngle = ArenaFlashlight.WrapAngle(toAttacker + noise);
                    mem.SearchTimer = 1.5f;
                }
                else
                {
                    // React immediately to incoming fire from outside our forward arc
                    mem.AimAngle = toAttacker;
                }
            }
            else if (usesConeVision)
            {
                mem.SearchAngle = ArenaFlashlight.WrapAngle(mem.AimAngle + MathF.PI);
                mem.SearchTimer = 1.5f;
            }

            if (bot.Health <= 48 && bot.ArmorHp <= 0)
                mem.SuppressionTimer = MathF.Max(mem.SuppressionTimer, 1.35f);
            else if (profile.Difficulty >= BotDifficulty.Regular)
                mem.SuppressionTimer = MathF.Max(mem.SuppressionTimer, 0.7f);
        }

        mem.FireCooldown = MathF.Max(0f, mem.FireCooldown - dt);
        mem.RepathTimer = MathF.Max(0f, mem.RepathTimer - dt);
        mem.LastSeenTimer = MathF.Max(0f, mem.LastSeenTimer - dt);
        mem.SearchTimer = MathF.Max(0f, mem.SearchTimer - dt);
        mem.SuppressionTimer = MathF.Max(0f, mem.SuppressionTimer - dt);
        mem.CoverHoldTimer = MathF.Max(0f, mem.CoverHoldTimer - dt);
        mem.CoverRepathCooldown = MathF.Max(0f, mem.CoverRepathCooldown - dt);
        mem.SweepPhase += dt * 1.7f;
        mem.StrafeTimer -= dt;
        if (mem.StrafeTimer <= 0f)
        {
            mem.StrafeTimer = 0.65f + (float)_rng.NextDouble() * 0.9f;
            mem.StrafeDir = _rng.NextDouble() < profile.StrafeChance ? (_rng.Next(2) == 0 ? -1 : 1) : 0;
        }

        // Find nearest visible enemy combatant (human or enemy bot)
        float sightRange = usesConeVision
            ? MathF.Min(profile.SightRange, ArenaFlashlight.Range)
            : isManhuntHunter ? MathF.Max(profile.SightRange, 480f) : profile.SightRange;
        ArenaCombatant? target = FindBestTarget(
            map, match, bot, cx, cy, sightRange, usesConeVision, isManhuntHunter, mem.AimAngle, tookDamage,
            out float targetDist, out bool hasLos);

        // Hardened / Veteran bots actively call in killstreaks!
        if (profile.UsesKillstreaks && ArenaStreakSystem.HighestReady(bot) != ArenaStreakKind.None)
        {
            float sx = target?.X ?? (mem.LastSeenTimer > 0f ? mem.LastSeenX : cx);
            float sy = target?.Y ?? (mem.LastSeenTimer > 0f ? mem.LastSeenY : cy);
            if (ArenaStreakSystem.HighestReady(bot) != ArenaStreakKind.MortarStrike || target is not null || mem.LastSeenTimer > 0f)
            {
                if (_probe is null) match.TryActivateStreak(bot.Key, sx, sy);
                else _probe.Streak = true;
            }
        }

        // Standard mode: swap to secondary when enemy is inside close range and holding RPG or sniper
        if (match.Config.Mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt) && target is not null && activeWeapon is not null)
        {
            var (priId, secId) = match.EffectiveWeaponsFor(bot);
            if ((activeWeapon.IsExplosive && targetDist < 72f ||
                 string.Equals(activeWeapon.WeaponClass, "sniper", StringComparison.OrdinalIgnoreCase) && targetDist < 58f) &&
                weapons.TryGetValue(secId, out var secW) && !secW.IsExplosive)
            {
                if (_probe is null) bot.ActivePrimary = false;
                else _probe.Swap = true;
                weaponId = secId;
                activeWeapon = secW;
                npc.ArenaWeaponId = weaponId;
                SwitchMagazine(mem, bot, weaponId, activeWeapon);
            }
            else if (!bot.ActivePrimary && targetDist > 110f && weapons.TryGetValue(priId, out var priW) && !priW.IsMelee)
            {
                if (_probe is null) bot.ActivePrimary = true;
                else _probe.Swap = true;
                weaponId = priId;
                activeWeapon = priW;
                npc.ArenaWeaponId = weaponId;
                SwitchMagazine(mem, bot, weaponId, activeWeapon);
            }
        }

        float moveSpeed = BotWalkSpeed(match, profile, bot, npc, isManhuntHunter);
        float vx = 0f, vy = 0f;
        float turnSpeed = TurnSpeedFor(profile.Difficulty);
        bool isMelee = activeWeapon is { IsMelee: true };
        int curTx = Math.Clamp((int)(cx / map.TileSize), 0, map.Width - 1);
        int curTy = Math.Clamp((int)(cy / map.TileSize), 0, map.Height - 1);

        // --- 1. Reloading: duck behind directional cover while reloading ---
        if (!isMelee && mem.ReloadTimer > 0f)
        {
            mem.ReloadTimer = MathF.Max(0f, mem.ReloadTimer - dt);
            if (mem.ReloadTimer <= 0f)
            {
                mem.MagShotsLeft = ReloadFill(match, bot, mem, weaponId, activeWeapon);
                mem.BurstCount = 0;
            }

            float threatX = target?.X ?? mem.LastSeenX;
            float threatY = target?.Y ?? mem.LastSeenY;
            if (hasLos && npc.PathIndex >= npc.Path.Count && mem.CoverRepathCooldown <= 0f)
            {
                if (TryPlanCoverTile(npc, map, curTx, curTy, threatX, threatY, mem, maxSteps: 7))
                    mem.CoverRepathCooldown = 1.0f;
            }

            FollowPath(npc, map, cx, cy, out vx, out vy);
            if (target is not null && hasLos)
                npc.Facing = FacingFromDir(target.X - cx, target.Y - cy);
            else if (vx * vx + vy * vy > 0.01f)
                npc.Facing = FacingFromDir(vx, vy);

            if (!usesConeVision)
            {
                npc.AimTargetX = null;
                npc.AimTargetY = null;
            }

            ApplyBotMovement(dt, map, npc, bot, mem, botNpcs, vx, vy, moveSpeed);
            return;
        }

        // --- 2. Cover-peek cycle (directional cover hold -> peek out to adjacent LOS tile) ---
        bool canUseCover = !isMelee && profile.Difficulty >= BotDifficulty.Regular;
        if (canUseCover && mem.Phase == CombatTacticPhase.InCover)
        {
            float threatX = target?.X ?? mem.LastSeenX;
            float threatY = target?.Y ?? mem.LastSeenY;
            bool threatKnown = target is not null || mem.LastSeenTimer > 0f;

            if (!threatKnown || hasLos)
            {
                mem.Phase = CombatTacticPhase.None;
                mem.CoverHoldTimer = 0f;
                mem.CoverTile = null;
            }
            else if (mem.CoverHoldTimer > 0f || (bot.Health <= 38 && mem.SuppressionTimer > 0f))
            {
                npc.Facing = FacingFromDir(threatX - cx, threatY - cy);
                if (usesConeVision)
                {
                    float wantAngle = MathF.Atan2(threatY - cy, threatX - cx);
                    mem.AimAngle = ArenaFlashlight.TurnToward(mem.AimAngle, wantAngle, turnSpeed * dt);
                    npc.AimTargetX = cx + MathF.Cos(mem.AimAngle) * 64f;
                    npc.AimTargetY = cy + MathF.Sin(mem.AimAngle) * 64f;
                }
                ApplyBotMovement(dt, map, npc, bot, mem, botNpcs, 0f, 0f, moveSpeed);
                return;
            }
            else
            {
                // Hold complete: step out to adjacent peek tile!
                mem.BurstCount = 0;
                if (_nav is not null && _nav.TryFindPeekTile(curTx, curTy, threatX, threatY, out int ptx, out int pty))
                {
                    mem.CoverTile = (curTx, curTy);
                    mem.Phase = CombatTacticPhase.Peeking;
                    npc.Path.Clear();
                    npc.Path.Add((ptx, pty));
                    npc.PathIndex = 0;
                }
                else
                {
                    mem.Phase = CombatTacticPhase.None;
                    mem.CoverTile = null;
                    mem.RepathTimer = 0f;
                }
            }
        }

        if (canUseCover && mem.Phase == CombatTacticPhase.MovingToCover && mem.CoverTile is { } cov)
        {
            float threatX = target?.X ?? mem.LastSeenX;
            float threatY = target?.Y ?? mem.LastSeenY;
            if (curTx == cov.X && curTy == cov.Y && !hasLos)
            {
                npc.Path.Clear();
                npc.PathIndex = 0;
                mem.Phase = CombatTacticPhase.InCover;
                mem.CoverHoldTimer = MathF.Max(mem.CoverHoldTimer, CoverHoldFor(profile.Difficulty, bot.Health <= 45));
                ApplyBotMovement(dt, map, npc, bot, mem, botNpcs, 0f, 0f, moveSpeed);
                return;
            }

            if (npc.PathIndex < npc.Path.Count)
            {
                FollowPath(npc, map, cx, cy, out vx, out vy);
                if (target is not null && hasLos)
                {
                    npc.AimTargetX = target.X;
                    npc.AimTargetY = target.Y;
                    npc.Facing = FacingFromDir(target.X - cx, target.Y - cy);
                }
                else if (vx * vx + vy * vy > 0.01f)
                {
                    npc.Facing = FacingFromDir(vx, vy);
                }
                ApplyBotMovement(dt, map, npc, bot, mem, botNpcs, vx, vy, moveSpeed);
                return;
            }

            mem.Phase = CombatTacticPhase.None;
            mem.CoverTile = null;
        }

        // --- 3. Active engagement with LOS ---
        if (target is not null && hasLos)
        {
            mem.ReactionTimer += dt;
            mem.LastSeenX = target.X;
            mem.LastSeenY = target.Y;
            mem.LastSeenTimer = 3.5f;
            mem.SearchTimer = 0f;

            float dx = target.X - cx;
            float dy = target.Y - cy;
            float len = MathF.Max(0.01f, targetDist);
            float dirX = dx / len;
            float dirY = dy / len;
            float targetAngle = MathF.Atan2(dy, dx);

            bool alignedToFire = true;
            if (usesConeVision)
            {
                mem.AimAngle = ArenaFlashlight.TurnToward(mem.AimAngle, targetAngle, turnSpeed * 1.25f * dt);
                alignedToFire = MathF.Abs(ArenaFlashlight.WrapAngle(targetAngle - mem.AimAngle)) <= 0.25f;
                float aimCos = MathF.Cos(mem.AimAngle);
                float aimSin = MathF.Sin(mem.AimAngle);
                npc.AimTargetX = cx + aimCos * MathF.Max(32f, targetDist);
                npc.AimTargetY = cy + aimSin * MathF.Max(32f, targetDist);
                npc.Facing = FacingFromDir(aimCos, aimSin);
            }
            else
            {
                mem.AimAngle = targetAngle;
                npc.AimTargetX = target.X;
                npc.AimTargetY = target.Y;
                npc.Facing = FacingFromDir(dirX, dirY);
            }

            // Duck to nearby directional cover when low HP/suppressed or after a burst
            int burstLimit = BurstLimitFor(activeWeapon);
            bool lowHpRetreat = canUseCover && bot.Health <= 45 && bot.ArmorHp <= 0 && mem.SuppressionTimer > 0f;
            bool postBurstDuck = canUseCover && mem.BurstCount >= burstLimit;
            if ((lowHpRetreat || postBurstDuck) && mem.CoverRepathCooldown <= 0f)
            {
                if (TryPlanCoverTile(npc, map, curTx, curTy, target.X, target.Y, mem, maxSteps: lowHpRetreat ? 7 : 4))
                {
                    mem.CoverHoldTimer = CoverHoldFor(profile.Difficulty, lowHpRetreat);
                    mem.CoverRepathCooldown = 1.4f;
                    mem.BurstCount = 0;
                    FollowPath(npc, map, cx, cy, out vx, out vy);
                    ApplyBotMovement(dt, map, npc, bot, mem, botNpcs, vx, vy, moveSpeed);
                    return;
                }
                mem.BurstCount = 0;
            }

            // Weapon-aware engagement distance
            float desiredMin = 55f;
            float desiredMax = 165f;
            if (activeWeapon is not null)
            {
                if (activeWeapon.IsMelee) { desiredMin = 0f; desiredMax = 14f; }
                else if (activeWeapon.IsExplosive) { desiredMin = 85f; desiredMax = 210f; }
                else if (activeWeapon.PelletCount > 1) { desiredMin = 24f; desiredMax = 80f; }
                else if (string.Equals(activeWeapon.WeaponClass, "sniper", StringComparison.OrdinalIgnoreCase)) { desiredMin = 135f; desiredMax = usesConeVision ? 200f : 280f; }
            }
            if (match.Config.IsManhunt && !isManhuntHunter)
            {
                // Hunted survivors keep distance and kite Piggy with their pistol
                desiredMin = 95f;
                desiredMax = 175f;
            }

            if (mem.Phase == CombatTacticPhase.Peeking && npc.PathIndex < npc.Path.Count)
            {
                FollowPath(npc, map, cx, cy, out vx, out vy);
            }
            else if (isManhuntHunter && targetDist > 34f && _nav is not null &&
                     !_nav.HasClearWalkSegment(cx, cy - Npc.BodyHeight * 0.5f, target.X, target.Y - Npc.BodyHeight * 0.5f))
            {
                // Path cleanly around fences/crates while Piggy has visual lock on prey
                if (mem.RepathTimer <= 0f || npc.PathIndex >= npc.Path.Count)
                {
                    mem.RepathTimer = 0.45f;
                    int tx = Math.Clamp((int)(target.X / map.TileSize), 1, map.Width - 2);
                    int ty = Math.Clamp((int)(target.Y / map.TileSize), 1, map.Height - 2);
                    var (gx, gy) = _nav.ResolveWalkable(tx, ty);
                    if (AStarPathfinder.FindPath(_nav, _scratch, curTx, curTy, gx, gy, npc.Path, useTerrainCosts: false, maxExpanded: PathBudget))
                    {
                        AStarPathfinder.SmoothTilePath(_nav, curTx, curTy, npc.Path);
                        npc.PathIndex = 0;
                    }
                }
                FollowPath(npc, map, cx, cy, out vx, out vy);
                if (_probe is not null) _probe.UsedPathing = true;
            }
            else
            {
                if (targetDist > desiredMax)
                {
                    vx += dirX;
                    vy += dirY;
                }
                else if (targetDist < desiredMin)
                {
                    vx -= dirX;
                    vy -= dirY;
                }

                if (mem.StrafeDir != 0)
                {
                    if (!isMelee)
                    {
                        vx += -dirY * mem.StrafeDir * 0.72f;
                        vy += dirX * mem.StrafeDir * 0.72f;
                    }
                    else if (isManhuntHunter && targetDist > 42f)
                    {
                        vx += -dirY * mem.StrafeDir * 0.30f;
                        vy += dirX * mem.StrafeDir * 0.30f;
                    }
                }
            }

            // Fire once reaction delay elapsed and target is within weapon range & safe RPG standoff
            float maxShootDist = activeWeapon is null
                ? sightRange
                : activeWeapon.IsMelee
                    ? MathF.Min(sightRange, activeWeapon.Range + 4f)
                    : MathF.Min(sightRange, activeWeapon.Range * 0.96f);
            bool safeToShoot = activeWeapon is null || !activeWeapon.IsExplosive || targetDist >= 64f;
            float effectiveReaction = isManhuntHunter ? MathF.Min(profile.ReactionSeconds, 0.14f) : profile.ReactionSeconds;
            bool wantsToShoot = alignedToFire && mem.ReactionTimer >= effectiveReaction && targetDist <= maxShootDist && safeToShoot;
            if (_probe is not null)
            {
                // Expert labelling: the intent to shoot, independent of the cooldown (Fire during cooldown is a no-op).
                _probe.WantsFire = wantsToShoot;
            }
            else if (wantsToShoot && mem.FireCooldown <= 0f)
            {
                float errRad = Weapon.DegToRad(((float)_rng.NextDouble() * 2f - 1f) * profile.AimErrorDegrees);
                float cos = MathF.Cos(errRad);
                float sin = MathF.Sin(errRad);
                float aimDx = dirX * cos - dirY * sin;
                float aimDy = dirX * sin + dirY * cos;

                combat?.FireNpc(npc, cx + aimDx * MathF.Max(32f, targetDist), cy + aimDy * MathF.Max(32f, targetDist), map, weaponId);
                match.RecordShotForRadar(bot.Key, cx, cy, weaponId);

                float baseInterval = activeWeapon?.FireInterval ?? 0.35f;
                mem.FireCooldown = MathF.Max(0.10f, baseInterval * profile.FireCadenceScale * (0.85f + (float)_rng.NextDouble() * 0.35f));

                if (!isMelee)
                {
                    mem.MagShotsLeft--;
                    mem.BurstCount++;
                    NoteMagazine(bot, weaponId, mem.MagShotsLeft);
                    if (mem.MagShotsLeft <= 0 && CanReload(match, bot, weaponId))
                    {
                        float reload = activeWeapon?.ReloadTime > 0.1f ? activeWeapon.ReloadTime * 0.85f : 1.35f;
                        mem.ReloadTimer = MathF.Max(0.8f, reload);
                        mem.CoverRepathCooldown = 0f;
                    }
                }
            }
        }
        else
        {
            mem.ReactionTimer = 0f;
            mem.Phase = CombatTacticPhase.None;

            if (mem.LastSeenTimer > 0f)
            {
                float ldx = mem.LastSeenX - cx;
                float ldy = mem.LastSeenY - cy;
                if (ldx * ldx + ldy * ldy <= 22f * 22f)
                {
                    mem.LastSeenTimer = 0f;
                    if (usesConeVision)
                    {
                        mem.SearchAngle = mem.AimAngle;
                        mem.SearchTimer = MathF.Max(mem.SearchTimer, 1.0f);
                    }
                }
            }

            // Navigate toward LKP / radar gunshot ping / flank vantage / patrol waypoint (using smoothed A*!)
            if (RoyaleRepath(bot, npc) || mem.RepathTimer <= 0f || npc.PathIndex >= npc.Path.Count)
            {
                mem.RepathTimer = isManhuntHunter
                    ? 0.45f + (float)_rng.NextDouble() * 0.35f
                    : 1.05f + (float)_rng.NextDouble() * 0.85f;
                TileCoord goal = PickGoalTile(map, match, bot, cx, cy, target, usesConeVision, mem);
                var (gx, gy) = _nav!.ResolveWalkable(goal.X, goal.Y);
                if (AStarPathfinder.FindPath(_nav, _scratch, curTx, curTy, gx, gy, npc.Path, useTerrainCosts: false, maxExpanded: PathBudget))
                {
                    AStarPathfinder.SmoothTilePath(_nav, curTx, curTy, npc.Path);
                    npc.PathIndex = 0;
                }
            }

            FollowPath(npc, map, cx, cy, out vx, out vy);
            if (_probe is not null) _probe.UsedPathing = true;
            if (!usesConeVision && vx * vx + vy * vy > 0.01f)
                npc.Facing = FacingFromDir(vx, vy);

            if (usesConeVision)
            {
                float desiredLook;
                if (mem.SearchTimer > 0f)
                {
                    desiredLook = ArenaFlashlight.WrapAngle(mem.SearchAngle + MathF.Sin(mem.SweepPhase * 2.2f) * 0.55f);
                }
                else if (vx * vx + vy * vy > 0.01f)
                {
                    float moveAngle = MathF.Atan2(vy, vx);
                    desiredLook = ArenaFlashlight.WrapAngle(moveAngle + MathF.Sin(mem.SweepPhase) * 0.36f);
                }
                else
                {
                    desiredLook = ArenaFlashlight.WrapAngle(mem.AimAngle + 1.2f * dt);
                }

                mem.AimAngle = ArenaFlashlight.TurnToward(mem.AimAngle, desiredLook, turnSpeed * dt);
                float aimCos = MathF.Cos(mem.AimAngle);
                float aimSin = MathF.Sin(mem.AimAngle);
                npc.AimTargetX = cx + aimCos * 64f;
                npc.AimTargetY = cy + aimSin * 64f;
                npc.Facing = FacingFromDir(aimCos, aimSin);
            }
            else
            {
                npc.AimTargetX = null;
                npc.AimTargetY = null;
                if (vx * vx + vy * vy > 0.01f)
                    mem.AimAngle = MathF.Atan2(vy, vx);
            }
        }

        ApplyBotMovement(dt, map, npc, bot, mem, botNpcs, vx, vy, moveSpeed);
    }

    private void FollowPath(Npc npc, TileMap map, float cx, float cy, out float vx, out float vy)
    {
        vx = 0f;
        vy = 0f;
        while (npc.PathIndex < npc.Path.Count)
        {
            var (tx, ty) = npc.Path[npc.PathIndex];
            float gx = (tx + 0.5f) * map.TileSize;
            float gy = (ty + 0.5f) * map.TileSize;
            float dx = gx - cx;
            float dy = gy - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist <= WaypointReachDist)
            {
                npc.PathIndex++;
                continue;
            }

            vx = dx / dist;
            vy = dy / dist;
            return;
        }
    }

    private void ApplyBotMovement(
        float dt,
        TileMap map,
        Npc npc,
        ArenaCombatant bot,
        BotMemory mem,
        IReadOnlyList<Npc> botNpcs,
        float vx,
        float vy,
        float moveSpeed)
    {
        if (_probe is not null)
        {
            // Expert labelling: record the intended direction, never move the shadow body.
            _probe.Vx = vx;
            _probe.Vy = vy;
            return;
        }

        // Soft separation from other living bots so bots don't stack in doorways/corridors
        if (vx * vx + vy * vy > 0.0001f && botNpcs.Count > 1)
        {
            float sepX = 0f, sepY = 0f;
            float sx = npc.X + Npc.BodyWidth * 0.5f;
            float sy = npc.Y + Npc.BodyHeight * 0.5f;
            float r2 = BotSeparationRadius * BotSeparationRadius;
            for (int i = 0; i < botNpcs.Count; i++)
            {
                var other = botNpcs[i];
                if (ReferenceEquals(other, npc) || other.IsDead)
                    continue;
                float dx = sx - (other.X + Npc.BodyWidth * 0.5f);
                float dy = sy - (other.Y + Npc.BodyHeight * 0.5f);
                float d2 = dx * dx + dy * dy;
                if (d2 <= 0.01f || d2 >= r2)
                    continue;
                float d = MathF.Sqrt(d2);
                float w = (BotSeparationRadius - d) / BotSeparationRadius;
                sepX += (dx / d) * w;
                sepY += (dy / d) * w;
            }

            vx += sepX * BotSeparationWeight;
            vy += sepY * BotSeparationWeight;
        }

        // Apply collision-safe movement with gradual acceleration/deceleration
        float vlen = MathF.Sqrt(vx * vx + vy * vy);
        if (vlen > 0.01f)
        {
            NpcLocomotion.StepVelocity(npc, (vx / vlen) * moveSpeed, (vy / vlen) * moveSpeed, moveSpeed, dt);
            float mx = npc.VelX * dt;
            float my = npc.VelY * dt;
            float beforeX = npc.X;
            float beforeY = npc.Y;
            float nx = npc.X;
            float ny = npc.Y;
            Collision.Move(map, ref nx, ref ny, Npc.BodyWidth, Npc.BodyHeight, mx, my);
            float moved = MathF.Abs(nx - beforeX) + MathF.Abs(ny - beforeY);
            npc.X = nx;
            npc.Y = ny;
            NpcLocomotion.SoakBlockedVelocity(npc, beforeX, beforeY, mx, my);
            npc.IsMoving = moved > 0.001f;
            if (npc.IsMoving)
            {
                npc.AnimTime += dt;
                if (npc.AnimTime >= 0.16f)
                {
                    npc.AnimTime = 0f;
                    npc.AnimFrame = (npc.AnimFrame + 1) % 4;
                }
            }
            if (moved < 0.02f)
                mem.RepathTimer = 0f;
        }
        else
        {
            NpcLocomotion.StepStop(npc, map, dt);
            npc.AnimFrame = 0;
        }

        bot.X = npc.X + Npc.BodyWidth * 0.5f;
        bot.Y = npc.Y + Npc.BodyHeight;
        bot.AimAngle = mem.AimAngle;
        mem.LastX = bot.X;
        mem.LastY = bot.Y;
    }

    private bool TryPlanCoverTile(
        Npc npc,
        TileMap map,
        int sx,
        int sy,
        float threatX,
        float threatY,
        BotMemory mem,
        int maxSteps)
    {
        if (_nav is null)
            return false;

        if (mem.CoverTile is { } prev &&
            Math.Abs(prev.X - sx) + Math.Abs(prev.Y - sy) <= 2 &&
            !_nav.IsBlocked(prev.X, prev.Y) &&
            _nav.HasCoverAgainst(prev.X, prev.Y, threatX, threatY))
        {
            var (pwx, pwy) = _nav.TileCenter(prev.X, prev.Y);
            if (!_nav.HasClearSight(threatX, threatY, pwx, pwy))
            {
                mem.Phase = CombatTacticPhase.MovingToCover;
                npc.Path.Clear();
                if (prev.X != sx || prev.Y != sy)
                    npc.Path.Add((prev.X, prev.Y));
                npc.PathIndex = 0;
                return true;
            }
        }

        var flood = _scratch.FloodBuffer;
        TacticalField.Flood(_nav, _scratch, sx, sy, maxSteps, flood);

        int bestIdx = -1;
        float bestScore = float.NegativeInfinity;
        for (int i = 1; i < flood.Count; i++)
        {
            var r = flood[i];
            if (!_nav.HasCoverAgainst(r.X, r.Y, threatX, threatY))
                continue;
            if (_reservations.IsClaimedByOther(map.Id, r.X, r.Y, npc.Id))
                continue;

            var (wx, wy) = _nav.TileCenter(r.X, r.Y);
            if (_nav.HasClearSight(threatX, threatY, wx, wy))
                continue;

            float score = 100f - r.Steps * 13f;
            if (_nav.TryFindPeekTile(r.X, r.Y, threatX, threatY, out _, out _))
                score += 42f;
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
        mem.CoverTile = (chosen.X, chosen.Y);
        mem.Phase = CombatTacticPhase.MovingToCover;
        TacticalField.ReconstructPath(flood, bestIdx, npc.Path);
        AStarPathfinder.SmoothTilePath(_nav, sx, sy, npc.Path);
        npc.PathIndex = 0;
        return true;
    }

    private ArenaCombatant? FindBestTarget(
        TileMap map,
        ArenaMatchState match,
        ArenaCombatant self,
        float cx,
        float cy,
        float sightRange,
        bool usesConeVision,
        bool fullDarkSight,
        float aimAngle,
        bool tookDamage,
        out float bestDist,
        out bool bestHasLos)
    {
        ArenaCombatant? best = null;
        bestDist = float.MaxValue;
        bestHasLos = false;

        foreach (var c in match.Combatants)
        {
            if (!c.Alive || string.Equals(c.Key, self.Key, StringComparison.OrdinalIgnoreCase))
                continue;
            if (match.Config.HasTeams && self.Team != ArenaTeam.None && c.Team == self.Team)
                continue;

            bool los = CanSenseEnemy(match, self, c, cx, cy, sightRange, usesConeVision, fullDarkSight, aimAngle, tookDamage, out float dist);

            if (los && (!bestHasLos || dist < bestDist))
            {
                best = c;
                bestDist = dist;
                bestHasLos = true;
            }
            else if (!usesConeVision && !bestHasLos && dist < bestDist)
            {
                best = c;
                bestDist = dist;
            }
        }

        return best;
    }

    /// <summary>
    /// Whether <paramref name="self"/> can see enemy <paramref name="c"/> this tick: the flashlight cone in the dark
    /// modes, plain line of sight for the Manhunt hunter, otherwise line of sight within sight range and a wide
    /// awareness arc (or close by, or the attacker who just hit us, or a recent gunshot ping).
    /// </summary>
    private bool CanSenseEnemy(
        ArenaMatchState match,
        ArenaCombatant self,
        ArenaCombatant c,
        float cx,
        float cy,
        float sightRange,
        bool usesConeVision,
        bool fullDarkSight,
        float aimAngle,
        bool tookDamage,
        out float dist)
    {
        float dx = c.X - cx;
        float dy = c.Y - cy;
        dist = MathF.Sqrt(dx * dx + dy * dy);
        if (_nav is null)
            return false;
        if (usesConeVision)
        {
            float sightY = cy - ArenaFlashlight.SightOffsetAboveFeet;
            return ArenaFlashlight.CanSee(_nav, cx, sightY, aimAngle, c.X, c.Y - ArenaFlashlight.SightOffsetAboveFeet, sightRange);
        }
        if (fullDarkSight)
            return _nav.HasClearSight(cx, cy, c.X, c.Y);
        bool inArc = dist <= 84f ||
                     (tookDamage && string.Equals(c.Key, self.LastDamagedByKey, StringComparison.OrdinalIgnoreCase)) ||
                     MathF.Abs(ArenaFlashlight.WrapAngle(MathF.Atan2(dy, dx) - aimAngle)) <= 2.0f || // ~230° tactical awareness arc
                     HasActiveRadarPing(match, c.Key);
        return inArc && dist <= sightRange && _nav.HasClearSight(cx, cy, c.X, c.Y);
    }

    /// <summary>
    /// Changes the weapon in hand, keeping each weapon's magazine: swapping back returns the rounds it had,
    /// so swapping is never a free reload.
    /// </summary>
    private static void SwitchMagazine(BotMemory mem, ArenaCombatant bot, string newWeaponId, Weapon? newWeapon)
    {
        string oldId = mem.LastWeaponId;
        int oldMag = mem.MagShotsLeft;
        if (bot.Royale is { } kit)
        {
            // Battle Royale: every carried gun keeps its own magazine in the kit.
            NoteMagazine(bot, oldId, oldMag);
            mem.MagShotsLeft = kit.LoadedFor(newWeapon);
        }
        else
        {
            mem.MagShotsLeft = string.Equals(newWeaponId, mem.StashWeaponId, StringComparison.OrdinalIgnoreCase) && mem.StashMag >= 0
                ? mem.StashMag
                : MagazineFor(newWeapon);
        }
        mem.StashWeaponId = oldId;
        mem.StashMag = oldMag;
        mem.LastWeaponId = newWeaponId;
        mem.ReloadTimer = 0f;
    }

    private static bool HasActiveRadarPing(ArenaMatchState match, string shooterKey)
    {
        var pings = match.Radar.Pings;
        for (int i = 0; i < pings.Count; i++)
        {
            if (string.Equals(pings[i].ShooterKey, shooterKey, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private TileCoord PickGoalTile(
        TileMap map,
        ArenaMatchState match,
        ArenaCombatant self,
        float cx,
        float cy,
        ArenaCombatant? nearestEnemy,
        bool usesConeVision,
        BotMemory mem)
    {
        // Battle Royale: the strategy layer's goal (storm, loot, the safe zone) unless chasing a fight.
        if (RoyaleGoalTile(map, self, mem) is { } royaleGoal)
            return royaleGoal;

        // 0. Manhunt Piggy can see every living Hunted in the dark: always stalk the nearest prey.
        if (match.IsHunter(self) && nearestEnemy is not null)
        {
            int tx = Math.Clamp((int)(nearestEnemy.X / map.TileSize), 1, map.Width - 2);
            int ty = Math.Clamp((int)(nearestEnemy.Y / map.TileSize), 1, map.Height - 2);
            var (rx, ry) = _nav!.ResolveWalkable(tx, ty);
            return new TileCoord(rx, ry);
        }

        // 1. Both modes: pursue recent LastSeen position if we just lost contact
        if (mem.LastSeenTimer > 0f)
        {
            int lx = Math.Clamp((int)(mem.LastSeenX / map.TileSize), 1, map.Width - 2);
            int ly = Math.Clamp((int)(mem.LastSeenY / map.TileSize), 1, map.Height - 2);
            var (rx, ry) = _nav!.ResolveWalkable(lx, ly);
            return new TileCoord(rx, ry);
        }

        if (usesConeVision)
        {
            var flWps = match.MapDef.Waypoints;
            if (flWps.Count > 0)
            {
                // Patrol actively across the arena without cheating toward unseen enemies.
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    var wp = flWps[_rng.Next(flWps.Count)];
                    float wx = (wp.X + 0.5f) * map.TileSize;
                    float wy = (wp.Y + 0.5f) * map.TileSize;
                    float dx = wx - cx;
                    float dy = wy - cy;
                    if (dx * dx + dy * dy >= 80f * 80f)
                        return wp;
                }
                return flWps[_rng.Next(flWps.Count)];
            }

            return new TileCoord(map.Width / 2, map.Height / 2);
        }

        // 2. Standard mode: investigate nearest recent enemy gunfire/UAV radar ping!
        RadarPing? nearestPing = null;
        float bestPingDistSq = float.MaxValue;
        var pings = match.Radar.Pings;
        for (int i = 0; i < pings.Count; i++)
        {
            var ping = pings[i];
            if (string.Equals(ping.ShooterKey, self.Key, StringComparison.OrdinalIgnoreCase))
                continue;
            var shooter = match.Find(ping.ShooterKey);
            if (shooter is null || !shooter.Alive)
                continue;
            if (match.Config.HasTeams && self.Team != ArenaTeam.None && shooter.Team == self.Team)
                continue;
            float d2 = (ping.X - cx) * (ping.X - cx) + (ping.Y - cy) * (ping.Y - cy);
            if (d2 < bestPingDistSq)
            {
                bestPingDistSq = d2;
                nearestPing = ping;
            }
        }

        if (nearestPing is not null)
        {
            int px = Math.Clamp((int)(nearestPing.X / map.TileSize), 1, map.Width - 2);
            int py = Math.Clamp((int)(nearestPing.Y / map.TileSize), 1, map.Height - 2);
            var (rx, ry) = _nav!.ResolveWalkable(px, py);
            return new TileCoord(rx, ry);
        }

        // 3. Patrol map waypoints (with occasional pressure toward active combat zones so matches stay brisk)
        if (nearestEnemy is not null && _rng.NextDouble() < 0.30)
        {
            int tx = Math.Clamp((int)(nearestEnemy.X / map.TileSize), 1, map.Width - 2);
            int ty = Math.Clamp((int)(nearestEnemy.Y / map.TileSize), 1, map.Height - 2);
            var (rx, ry) = _nav!.ResolveWalkable(tx, ty);
            return new TileCoord(rx, ry);
        }

        var wps = match.MapDef.Waypoints;
        if (wps.Count > 0)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var wp = wps[_rng.Next(wps.Count)];
                float wx = (wp.X + 0.5f) * map.TileSize;
                float wy = (wp.Y + 0.5f) * map.TileSize;
                if ((wx - cx) * (wx - cx) + (wy - cy) * (wy - cy) >= 64f * 64f)
                    return wp;
            }
            return wps[_rng.Next(wps.Count)];
        }

        return new TileCoord(map.Width / 2, map.Height / 2);
    }

    private static bool NeedsLifeReset(BotMemory mem, float cx, float cy)
    {
        float jumpSq = (cx - mem.LastX) * (cx - mem.LastX) + (cy - mem.LastY) * (cy - mem.LastY);
        return !mem.Initialized || jumpSq > 48f * 48f;
    }

    /// <summary>Fresh per-life tactical memory for the scripted brain (spawn, respawn or teleport).</summary>
    private void ResetScriptedMemoryForLife(BotMemory mem, Npc npc, ArenaCombatant bot, float cx, float cy, string weaponId, Weapon? activeWeapon)
    {
        mem.Initialized = true;
        mem.AimAngle = npc.AimTargetX is { } ax && npc.AimTargetY is { } ay
            ? MathF.Atan2(ay - cy, ax - cx)
            : AngleFromFacing(npc.Facing);
        mem.SweepPhase = (float)(_rng.NextDouble() * MathF.Tau);
        mem.LastSeenTimer = 0f;
        mem.SearchTimer = 0f;
        mem.SuppressionTimer = 0f;
        mem.CoverHoldTimer = 0f;
        mem.ReloadTimer = 0f;
        mem.BurstCount = 0;
        mem.CoverTile = null;
        mem.Phase = CombatTacticPhase.None;
        mem.LastWeaponId = weaponId;
        mem.MagShotsLeft = bot.Royale?.LoadedFor(activeWeapon) ?? MagazineFor(activeWeapon);
        mem.StashWeaponId = "";
        mem.StashMag = -1;
        mem.LastHealth = bot.Health;
        mem.LastArmor = bot.ArmorHp;
        mem.TookDamageRecent = 0f;
        mem.LastX = cx;
        mem.LastY = cy;
    }

    private static int MagazineFor(Weapon? w)
    {
        if (w is null) return 8;
        if (w.IsMelee) return 99;
        if (w.MagazineSize > 0) return w.MagazineSize;
        return 8;
    }

    private static int BurstLimitFor(Weapon? w)
    {
        if (w is null) return 4;
        if (w.IsExplosive) return 1;
        if (w.PelletCount > 1) return 2;
        if (string.Equals(w.WeaponClass, "sniper", StringComparison.OrdinalIgnoreCase)) return 2;
        if (w.FireInterval <= 0.16f) return 6;
        return 4;
    }

    private static float CoverHoldFor(BotDifficulty diff, bool lowHp)
    {
        float baseHold = diff switch
        {
            BotDifficulty.Veteran => 0.55f,
            BotDifficulty.Neural => 0.50f,
            BotDifficulty.Hardened => 0.70f,
            _ => 0.90f
        };
        return lowHp ? baseHold + 0.45f : baseHold;
    }

    /// <summary>
    /// A bot's top walking speed, by the player's own rule: <see cref="Player.Speed"/> times the Manhunt hunter
    /// bonus (Manhunt) or the perk (other modes), times what its legs allow. An easier difficulty may walk slower
    /// (<see cref="BotDifficultyProfile.MoveSpeedScale"/> below 1); no bot walks faster than a player would.
    /// </summary>
    public static float BotWalkSpeed(ArenaMatchState match, BotDifficultyProfile profile, ArenaCombatant bot, Npc npc, bool isManhuntHunter)
    {
        float mode = match.Config.IsManhunt ? (isManhuntHunter ? ManhuntHunterSpeedScale : 1f) : bot.Perk.MoveSpeedScale;
        return Player.Speed * MathF.Min(1f, profile.MoveSpeedScale) * mode * npc.BodyDamage.MoveSpeedScale;
    }

    private static float TurnSpeedFor(BotDifficulty diff) => diff switch
    {
        BotDifficulty.Recruit => 3.4f,
        BotDifficulty.Regular => 4.6f,
        BotDifficulty.Hardened => 6.0f,
        BotDifficulty.Veteran => 7.4f,
        BotDifficulty.Neural => 7.8f,
        _ => 4.6f
    };

    private static float AngleFromFacing(Facing f) => f switch
    {
        Facing.East => 0f,
        Facing.South => MathF.PI * 0.5f,
        Facing.West => MathF.PI,
        Facing.North => -MathF.PI * 0.5f,
        _ => 0f
    };

    private static Facing FacingFromDir(float dx, float dy) =>
        MathF.Abs(dx) > MathF.Abs(dy)
            ? (dx >= 0f ? Facing.East : Facing.West)
            : (dy >= 0f ? Facing.South : Facing.North);

    private sealed class BotMemory
    {
        public bool Initialized;
        public float AimAngle;
        public float SweepPhase;
        public float LastSeenX;
        public float LastSeenY;
        public float LastSeenTimer;
        public float SearchAngle;
        public float SearchTimer;
        public float SuppressionTimer;
        public float CoverHoldTimer;
        public float CoverRepathCooldown;
        public (int X, int Y)? CoverTile;
        public CombatTacticPhase Phase = CombatTacticPhase.None;
        public string LastWeaponId = "";
        public int MagShotsLeft = 8;
        /// <summary>The holstered weapon and the rounds left in its magazine (-1 = full, never drawn).</summary>
        public string StashWeaponId = "";
        public int StashMag = -1;
        /// <summary>Seconds since this life started (neural bots).</summary>
        public float SinceSpawn;
        /// <summary>Navigation move action executed last tick (layout 2 forces a re-plan when it changes).</summary>
        public int NavKind = -1;
        /// <summary>What a layout-2 neural bot remembers about each enemy.</summary>
        public readonly ArenaEnemyTracker Tracker = new();
        public float ReloadTimer;
        public int BurstCount;
        public int LastHealth;
        public int LastArmor;
        public float LastX;
        public float LastY;
        public float FireCooldown;
        public float ReactionTimer;
        public float RepathTimer;
        public float StrafeTimer;
        public int StrafeDir;
        public float TookDamageRecent;
        public float NeuralDecisionTimer;
        public ArenaNeuralAction LastNeuralAction = new(ArenaNeuralPolicy.MoveNavPursuit, ArenaNeuralPolicy.AimLookLkpOrMove, ArenaNeuralPolicy.CombatHoldFire);
        public float[] GruHidden = new float[ArenaNeuralPolicy.HiddenDim];

        /// <summary>Copies every field except the GRU hidden state, so a prediction can run on a scratch copy.</summary>
        public void CopyScalarsFrom(BotMemory o)
        {
            Initialized = o.Initialized;
            AimAngle = o.AimAngle;
            SweepPhase = o.SweepPhase;
            LastSeenX = o.LastSeenX;
            LastSeenY = o.LastSeenY;
            LastSeenTimer = o.LastSeenTimer;
            SearchAngle = o.SearchAngle;
            SearchTimer = o.SearchTimer;
            SuppressionTimer = o.SuppressionTimer;
            CoverHoldTimer = o.CoverHoldTimer;
            CoverRepathCooldown = o.CoverRepathCooldown;
            CoverTile = o.CoverTile;
            Phase = o.Phase;
            LastWeaponId = o.LastWeaponId;
            MagShotsLeft = o.MagShotsLeft;
            StashWeaponId = o.StashWeaponId;
            StashMag = o.StashMag;
            SinceSpawn = o.SinceSpawn;
            NavKind = o.NavKind;
            Tracker.CopyFrom(o.Tracker);
            ReloadTimer = o.ReloadTimer;
            BurstCount = o.BurstCount;
            LastHealth = o.LastHealth;
            LastArmor = o.LastArmor;
            LastX = o.LastX;
            LastY = o.LastY;
            FireCooldown = o.FireCooldown;
            ReactionTimer = o.ReactionTimer;
            RepathTimer = o.RepathTimer;
            StrafeTimer = o.StrafeTimer;
            StrafeDir = o.StrafeDir;
            TookDamageRecent = o.TookDamageRecent;
            NeuralDecisionTimer = o.NeuralDecisionTimer;
            LastNeuralAction = o.LastNeuralAction;
        }
    }
}
