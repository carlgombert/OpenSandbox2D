using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.NpcAi;
using FreeTown.Rendering;
using FreeTown.World;

namespace FreeTown.Arena;

/// <summary>
/// Tactical weapon-aware AI controller for Arena bot fighters across 4 difficulty tiers
/// (Recruit, Regular, Hardened, Veteran). Reuses Free Town's <see cref="NavGrid"/>,
/// <see cref="AStarPathfinder"/>, and <see cref="TileLos"/>.
/// </summary>
public sealed class ArenaBotBrain
{
    private const float BaseBotSpeed = 82f;
    private const float WaypointReachDist = 14f;
    // Enough to cross the largest battleground (88x60) around its cover; a failed search leaves the bot standing.
    private const int MaxPathExpanded = 6000;

    private readonly Dictionary<string, BotMemory> _mem = new(StringComparer.OrdinalIgnoreCase);
    private readonly NavScratch _scratch = new();
    private readonly Random _rng;
    private NavGrid? _nav;
    private string _navMapId = "";

    public ArenaBotBrain(int seed = 313)
    {
        _rng = new Random(seed);
    }

    public void Reset()
    {
        _mem.Clear();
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
        }

        var profile = botCatalog.Profile(match.Config.BotDifficulty);

        foreach (var npc in botNpcs)
        {
            if (!npc.IsArenaBot || npc.IsDead)
                continue;
            var bot = match.FindBot(npc.Id);
            if (bot is null || !bot.Alive)
                continue;

            if (!_mem.TryGetValue(npc.Id, out var mem))
            {
                mem = new BotMemory();
                _mem[npc.Id] = mem;
            }

            StepOne(dt, map, match, profile, weapons, npc, bot, mem, combat);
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
        CombatSystem combat)
    {
        float cx = npc.X + Npc.BodyWidth * 0.5f;
        float cy = npc.Y + Npc.BodyHeight;
        bot.X = cx;
        bot.Y = cy;

        mem.FireCooldown = MathF.Max(0f, mem.FireCooldown - dt);
        mem.RepathTimer = MathF.Max(0f, mem.RepathTimer - dt);
        mem.StrafeTimer -= dt;
        if (mem.StrafeTimer <= 0f)
        {
            mem.StrafeTimer = 0.65f + (float)_rng.NextDouble() * 0.9f;
            mem.StrafeDir = _rng.NextDouble() < profile.StrafeChance ? (_rng.Next(2) == 0 ? -1 : 1) : 0;
        }

        // Select active weapon (Gun Game forces tier weapon; standard may swap to secondary at very close range)
        string weaponId = match.ActiveWeaponIdFor(bot);
        weapons.TryGetValue(weaponId, out var activeWeapon);
        npc.ArenaWeaponId = weaponId;

        // Find nearest visible enemy combatant (human or enemy bot)
        ArenaCombatant? target = FindBestTarget(map, match, bot, cx, cy, profile.SightRange, out float targetDist, out bool hasLos);

        // Hardened / Veteran bots actively call in killstreaks!
        if (profile.UsesKillstreaks && ArenaStreakSystem.HighestReady(bot) != ArenaStreakKind.None)
        {
            float sx = target?.X ?? cx;
            float sy = target?.Y ?? cy;
            if (ArenaStreakSystem.HighestReady(bot) != ArenaStreakKind.MortarStrike || target is not null)
                match.TryActivateStreak(bot.Key, sx, sy);
        }

        // Standard mode: swap to secondary when enemy is inside melee range and holding RPG or sniper
        if (match.Config.Mode != ArenaModeKind.GunGame && target is not null && activeWeapon is not null)
        {
            var (priId, secId) = match.EffectiveWeaponsFor(bot);
            if (activeWeapon.IsExplosive && targetDist < 72f && weapons.TryGetValue(secId, out var secW) && !secW.IsExplosive)
            {
                bot.ActivePrimary = false;
                weaponId = secId;
                activeWeapon = secW;
                npc.ArenaWeaponId = weaponId;
            }
            else if (!bot.ActivePrimary && targetDist > 110f && weapons.TryGetValue(priId, out var priW) && !priW.IsMelee)
            {
                bot.ActivePrimary = true;
                weaponId = priId;
                activeWeapon = priW;
                npc.ArenaWeaponId = weaponId;
            }
        }

        float moveSpeed = BaseBotSpeed * profile.MoveSpeedScale * bot.Perk.MoveSpeedScale * npc.BodyDamage.MoveSpeedScale;
        float vx = 0f, vy = 0f;

        if (target is not null && hasLos)
        {
            npc.AimTargetX = target.X;
            npc.AimTargetY = target.Y;
            mem.ReactionTimer += dt;

            float dx = target.X - cx;
            float dy = target.Y - cy;
            float len = MathF.Max(0.01f, targetDist);
            float dirX = dx / len;
            float dirY = dy / len;
            npc.Facing = FacingFromDir(dirX, dirY);

            // Weapon-aware engagement distance
            float desiredMin = 55f;
            float desiredMax = 165f;
            if (activeWeapon is not null)
            {
                if (activeWeapon.IsMelee) { desiredMin = 0f; desiredMax = 14f; }
                else if (activeWeapon.IsExplosive) { desiredMin = 85f; desiredMax = 210f; }
                else if (activeWeapon.PelletCount > 1) { desiredMin = 24f; desiredMax = 80f; }
                else if (string.Equals(activeWeapon.WeaponClass, "sniper", StringComparison.OrdinalIgnoreCase)) { desiredMin = 135f; desiredMax = 280f; }
            }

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

            if (mem.StrafeDir != 0 && activeWeapon is not { IsMelee: true })
            {
                vx += -dirY * mem.StrafeDir * 0.72f;
                vy += dirX * mem.StrafeDir * 0.72f;
            }

            // Fire once reaction delay elapsed and target is within weapon range & safe RPG standoff
            float maxShootDist = activeWeapon is null ? 240f : MathF.Min(profile.SightRange, activeWeapon.Range * 0.96f);
            bool safeToShoot = activeWeapon is null || !activeWeapon.IsExplosive || targetDist >= 64f;

            if (mem.ReactionTimer >= profile.ReactionSeconds && mem.FireCooldown <= 0f && targetDist <= maxShootDist && safeToShoot)
            {
                float errRad = Weapon.DegToRad(((float)_rng.NextDouble() * 2f - 1f) * profile.AimErrorDegrees);
                float cos = MathF.Cos(errRad);
                float sin = MathF.Sin(errRad);
                float aimDx = dirX * cos - dirY * sin;
                float aimDy = dirX * sin + dirY * cos;

                combat.FireNpc(npc, cx + aimDx * MathF.Max(32f, targetDist), cy + aimDy * MathF.Max(32f, targetDist), map, weaponId);
                match.RecordShotForRadar(bot.Key, cx, cy, weaponId);

                float baseInterval = activeWeapon?.FireInterval ?? 0.35f;
                mem.FireCooldown = MathF.Max(0.10f, baseInterval * profile.FireCadenceScale * (0.85f + (float)_rng.NextDouble() * 0.35f));
            }
        }
        else
        {
            mem.ReactionTimer = 0f;
            npc.AimTargetX = null;
            npc.AimTargetY = null;

            // Navigate toward nearest enemy or a map patrol waypoint
            if (mem.RepathTimer <= 0f || npc.PathIndex >= npc.Path.Count)
            {
                mem.RepathTimer = 1.1f + (float)_rng.NextDouble() * 0.9f;
                TileCoord goal = PickGoalTile(map, match, bot, target);
                int sx = (int)(cx / map.TileSize);
                int sy = (int)(cy / map.TileSize);
                AStarPathfinder.FindPath(_nav!, _scratch, sx, sy, goal.X, goal.Y, npc.Path, maxExpanded: MaxPathExpanded);
                npc.PathIndex = 0;
            }

            if (npc.PathIndex < npc.Path.Count)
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
                }
                else
                {
                    vx = dx / dist;
                    vy = dy / dist;
                    npc.Facing = FacingFromDir(vx, vy);
                }
            }
        }

        // Apply collision-safe movement
        float vlen = MathF.Sqrt(vx * vx + vy * vy);
        if (vlen > 0.01f)
        {
            float mx = (vx / vlen) * moveSpeed * dt;
            float my = (vy / vlen) * moveSpeed * dt;
            float nx = npc.X;
            float ny = npc.Y;
            Collision.Move(map, ref nx, ref ny, Npc.BodyWidth, Npc.BodyHeight, mx, my);
            float moved = MathF.Abs(nx - npc.X) + MathF.Abs(ny - npc.Y);
            npc.X = nx;
            npc.Y = ny;
            npc.IsMoving = moved > 0.05f;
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
            npc.IsMoving = false;
            npc.AnimFrame = 0;
        }

        bot.X = npc.X + Npc.BodyWidth * 0.5f;
        bot.Y = npc.Y + Npc.BodyHeight;
    }

    private ArenaCombatant? FindBestTarget(
        TileMap map,
        ArenaMatchState match,
        ArenaCombatant self,
        float cx,
        float cy,
        float sightRange,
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
            if (match.Config.IsTeamMode && self.Team != ArenaTeam.None && c.Team == self.Team)
                continue;

            float dx = c.X - cx;
            float dy = c.Y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            bool los = dist <= sightRange && _nav is not null && _nav.HasClearSight(cx, cy, c.X, c.Y);

            if (los && (!bestHasLos || dist < bestDist))
            {
                best = c;
                bestDist = dist;
                bestHasLos = true;
            }
            else if (!bestHasLos && dist < bestDist)
            {
                best = c;
                bestDist = dist;
            }
        }

        return best;
    }

    private TileCoord PickGoalTile(TileMap map, ArenaMatchState match, ArenaCombatant self, ArenaCombatant? nearestEnemy)
    {
        if (nearestEnemy is not null && _rng.NextDouble() < 0.65)
        {
            int tx = Math.Clamp((int)(nearestEnemy.X / map.TileSize), 1, map.Width - 2);
            int ty = Math.Clamp((int)(nearestEnemy.Y / map.TileSize), 1, map.Height - 2);
            if (!map.IsBlocked(tx, ty))
                return new TileCoord(tx, ty);
        }

        var wps = match.MapDef.Waypoints;
        if (wps.Count > 0)
            return wps[_rng.Next(wps.Count)];

        return new TileCoord(map.Width / 2, map.Height / 2);
    }

    private static Facing FacingFromDir(float dx, float dy) =>
        MathF.Abs(dx) > MathF.Abs(dy)
            ? (dx >= 0f ? Facing.East : Facing.West)
            : (dy >= 0f ? Facing.South : Facing.North);

    private sealed class BotMemory
    {
        public float FireCooldown;
        public float ReactionTimer;
        public float RepathTimer;
        public float StrafeTimer;
        public int StrafeDir;
    }
}
