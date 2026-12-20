using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Builds the ego-centric, mode- and weapon-aware observation vector (<see cref="ArenaNeuralPolicy.ObsDim"/> floats)
/// consumed identically by live <see cref="ArenaBotBrain"/> neural inference and by headless RL training.
/// Pure C#, zero heap allocations.
/// <para>Layout:
/// [0..7] self vitals and kinematics, [8..19] own weapon state and class, [20..26] mode and role,
/// [27..38] 12 radial wall rays, [39..43] cover mask, [44..51] primary visible enemy, [52..56] secondary
/// visible enemy, [57..60] last-known enemy position, [61..64] radar ping, [65..67] A* guide direction,
/// [68..71] nearest ally, [72..77] primary enemy weapon class, [78..83] secondary enemy weapon class.</para>
/// </summary>
public static class ArenaNeuralObs
{
    public const float MaxRaycastDist = 128f;
    private const int RadialRayCount = 12;

    /// <summary>Number of weapon classes in every weapon one-hot block.</summary>
    public const int WeaponClassCount = 6;
    public const int OwnWeaponClassOffset = 11;
    public const int PrimaryEnemyWeaponOffset = 72;
    public const int SecondaryEnemyWeaponOffset = 78;

    /// <summary>
    /// Weapon class used by all one-hot weapon blocks: 0 melee, 1 pistol, 2 shotgun, 3 rifle/SMG/LMG/crossbow,
    /// 4 sniper, 5 explosive. Returns -1 when there is no weapon.
    /// </summary>
    public static int WeaponClassIndex(Weapon? w)
    {
        if (w is null) return -1;
        if (w.IsMelee) return 0;
        if (w.IsExplosive) return 5;
        if (w.PelletCount > 1) return 2;
        if (string.Equals(w.WeaponClass, "sniper", StringComparison.OrdinalIgnoreCase)) return 4;
        if (string.Equals(w.WeaponClass, "pistol", StringComparison.OrdinalIgnoreCase)) return 1;
        return 3;
    }

    internal static Weapon? ActiveWeaponOf(ArenaMatchState match, IReadOnlyDictionary<string, Weapon> weapons, ArenaCombatant c)
        => weapons.TryGetValue(match.ActiveWeaponIdFor(c), out var w) ? w : null;

    private static readonly (float Cos, float Sin)[] RayDirs = BuildRayDirs();

    private static (float Cos, float Sin)[] BuildRayDirs()
    {
        var dirs = new (float, float)[RadialRayCount];
        for (int i = 0; i < RadialRayCount; i++)
        {
            float a = i * (MathF.Tau / RadialRayCount);
            dirs[i] = (MathF.Cos(a), MathF.Sin(a));
        }
        return dirs;
    }

    public static void Build(
        Span<float> obs,
        TileMap map,
        NavGrid nav,
        ArenaMatchState match,
        Npc npc,
        ArenaCombatant bot,
        IReadOnlyDictionary<string, Weapon> weapons,
        Weapon? activeWeapon,
        float cx,
        float cy,
        float aimAngle,
        float magRatio,
        bool isReloading,
        bool fireReady,
        float tookDamageRecent,
        ArenaCombatant? primaryTarget,
        bool primaryHasLos,
        ArenaCombatant? secondaryTarget,
        float lastSeenX,
        float lastSeenY,
        float lastSeenTimer,
        float navDirX,
        float navDirY,
        bool hasNavPath)
    {
        obs.Clear();
        bool isManhuntHunter = match.IsHunter(bot);
        bool usesConeVision = match.Config.IsFlashlight || (match.Config.IsManhunt && !isManhuntHunter);
        int curTx = Math.Clamp((int)(cx / map.TileSize), 0, map.Width - 1);
        int curTy = Math.Clamp((int)(cy / map.TileSize), 0, map.Height - 1);

        // [0..7] Self vitals & kinematics
        obs[0] = bot.MaxHealth > 0 ? Math.Clamp((float)bot.Health / bot.MaxHealth, 0f, 1f) : 0f;
        obs[1] = Math.Clamp(bot.ArmorHp / 100f, 0f, 1f);
        obs[2] = Math.Clamp(npc.BodyDamage.MoveSpeedScale, 0f, 1.2f);
        obs[3] = Math.Clamp(npc.VelX / 100f, -1.5f, 1.5f);
        obs[4] = Math.Clamp(npc.VelY / 100f, -1.5f, 1.5f);
        obs[5] = MathF.Cos(aimAngle);
        obs[6] = MathF.Sin(aimAngle);
        obs[7] = Math.Clamp(tookDamageRecent, 0f, 1f);

        // [8..19] Weapon & combat state
        obs[8] = Math.Clamp(magRatio, 0f, 1f);
        obs[9] = isReloading ? 1f : 0f;
        obs[10] = fireReady ? 1f : 0f;
        if (activeWeapon is not null)
        {
            obs[OwnWeaponClassOffset + WeaponClassIndex(activeWeapon)] = 1f;
            obs[17] = Math.Clamp(activeWeapon.Range / 360f, 0f, 1.5f);
            obs[18] = activeWeapon.IsSuppressed ? 1f : 0f;
        }
        obs[19] = match.Config.AllowsKillstreaks && ArenaStreakSystem.HighestReady(bot) != ArenaStreakKind.None ? 1f : 0f;

        // [20..26] Mode & role context
        obs[20] = match.Config.Mode == ArenaModeKind.TeamDeathmatch ? 1f : 0f;
        obs[21] = match.Config.Mode is ArenaModeKind.FreeForAll or ArenaModeKind.BattleRoyale ? 1f : 0f;
        obs[22] = match.Config.Mode == ArenaModeKind.GunGame ? 1f : 0f;
        obs[23] = match.Config.IsFlashlight ? 1f : 0f;
        obs[24] = match.Config.IsManhunt ? 1f : 0f;
        obs[25] = isManhuntHunter ? 1f : 0f;
        obs[26] = usesConeVision ? 1f : 0f;

        // [27..38] 12-direction radial wall/cover raycasts around bot
        for (int i = 0; i < RadialRayCount; i++)
            obs[27 + i] = CastRadialRay(map, nav, cx, cy, RayDirs[i].Cos, RayDirs[i].Sin);

        // [39..43] Local directional cover mask + whether currently in cover from threat
        byte mask = nav.CoverMask(curTx, curTy);
        obs[39] = (mask & NavGrid.CoverNorth) != 0 ? 1f : 0f;
        obs[40] = (mask & NavGrid.CoverEast) != 0 ? 1f : 0f;
        obs[41] = (mask & NavGrid.CoverSouth) != 0 ? 1f : 0f;
        obs[42] = (mask & NavGrid.CoverWest) != 0 ? 1f : 0f;
        obs[43] = (!primaryHasLos && lastSeenTimer > 0f && nav.HasCoverAgainst(curTx, curTy, lastSeenX, lastSeenY)) ? 1f : 0f;

        // [44..51] Primary visible enemy
        if (primaryTarget is not null && primaryHasLos)
        {
            float dx = primaryTarget.X - cx;
            float dy = primaryTarget.Y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            float angDelta = ArenaFlashlight.WrapAngle(MathF.Atan2(dy, dx) - aimAngle);
            obs[44] = 1f;
            obs[45] = Math.Clamp(dx / 260f, -1.5f, 1.5f);
            obs[46] = Math.Clamp(dy / 260f, -1.5f, 1.5f);
            obs[47] = Math.Clamp(dist / 320f, 0f, 1.5f);
            obs[48] = MathF.Sin(angDelta);
            obs[49] = MathF.Cos(angDelta);
            obs[50] = primaryTarget.MaxHealth > 0 ? Math.Clamp((float)primaryTarget.Health / primaryTarget.MaxHealth, 0f, 1f) : 0f;
            obs[51] = match.IsHunter(primaryTarget) ? 1f : 0f;

            // [72..77] Weapon class the primary enemy is holding
            int cls = WeaponClassIndex(ActiveWeaponOf(match, weapons, primaryTarget));
            if (cls >= 0) obs[PrimaryEnemyWeaponOffset + cls] = 1f;
        }

        // [52..56] Secondary visible enemy
        if (secondaryTarget is not null)
        {
            float dx = secondaryTarget.X - cx;
            float dy = secondaryTarget.Y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            obs[52] = 1f;
            obs[53] = Math.Clamp(dx / 260f, -1.5f, 1.5f);
            obs[54] = Math.Clamp(dy / 260f, -1.5f, 1.5f);
            obs[55] = Math.Clamp(dist / 320f, 0f, 1.5f);
            obs[56] = secondaryTarget.MaxHealth > 0 ? Math.Clamp((float)secondaryTarget.Health / secondaryTarget.MaxHealth, 0f, 1f) : 0f;

            // [78..83] Weapon class the secondary enemy is holding
            int cls = WeaponClassIndex(ActiveWeaponOf(match, weapons, secondaryTarget));
            if (cls >= 0) obs[SecondaryEnemyWeaponOffset + cls] = 1f;
        }

        // [57..60] Last-known-position memory
        if (lastSeenTimer > 0f)
        {
            obs[57] = 1f;
            obs[58] = Math.Clamp((lastSeenX - cx) / 320f, -1.5f, 1.5f);
            obs[59] = Math.Clamp((lastSeenY - cy) / 320f, -1.5f, 1.5f);
            obs[60] = Math.Clamp(lastSeenTimer / 4f, 0f, 1f);
        }

        // [61..64] Nearest enemy radar gunshot / UAV ping (zeroed in Flashlight/Manhunt blackout modes)
        if (!match.Config.UsesBlackoutDarkness)
        {
            var pings = match.Radar.Pings;
            float bestD2 = float.MaxValue;
            RadarPing? bestPing = null;
            for (int i = 0; i < pings.Count; i++)
            {
                var p = pings[i];
                if (string.Equals(p.ShooterKey, bot.Key, StringComparison.OrdinalIgnoreCase))
                    continue;
                var shooter = match.Find(p.ShooterKey);
                if (shooter is null || !shooter.Alive)
                    continue;
                if (match.Config.HasTeams && bot.Team != ArenaTeam.None && shooter.Team == bot.Team)
                    continue;
                float d2 = (p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    bestPing = p;
                }
            }
            if (bestPing is not null)
            {
                obs[61] = 1f;
                obs[62] = Math.Clamp((bestPing.X - cx) / 320f, -1.5f, 1.5f);
                obs[63] = Math.Clamp((bestPing.Y - cy) / 320f, -1.5f, 1.5f);
                obs[64] = Math.Clamp(1f - bestPing.Age / MathF.Max(0.1f, bestPing.Duration), 0f, 1f);
            }
        }

        // [65..67] Macro-navigation direction from A* path
        obs[65] = navDirX;
        obs[66] = navDirY;
        obs[67] = hasNavPath ? 1f : 0f;

        // [68..71] Nearest living ally (for TDM & Manhunt Hunted squad awareness)
        if (match.Config.HasTeams && bot.Team != ArenaTeam.None)
        {
            float bestAllyD2 = float.MaxValue;
            ArenaCombatant? bestAlly = null;
            foreach (var c in match.Combatants)
            {
                if (!c.Alive || c.Team != bot.Team || string.Equals(c.Key, bot.Key, StringComparison.OrdinalIgnoreCase))
                    continue;
                float d2 = (c.X - cx) * (c.X - cx) + (c.Y - cy) * (c.Y - cy);
                if (d2 < bestAllyD2)
                {
                    bestAllyD2 = d2;
                    bestAlly = c;
                }
            }
            if (bestAlly is not null)
            {
                float dx = bestAlly.X - cx;
                float dy = bestAlly.Y - cy;
                obs[68] = 1f;
                obs[69] = Math.Clamp(dx / 260f, -1.5f, 1.5f);
                obs[70] = Math.Clamp(dy / 260f, -1.5f, 1.5f);
                obs[71] = Math.Clamp(MathF.Sqrt(bestAllyD2) / 320f, 0f, 1.5f);
            }
        }
    }

    /// <summary>Converts an 8-way move vector into discrete move action 0..7 (or MoveStop=8).</summary>
    public static int QuantizeMoveDir(float vx, float vy)
    {
        float len2 = vx * vx + vy * vy;
        if (len2 < 0.04f)
            return ArenaNeuralPolicy.MoveStop;
        float angle = MathF.Atan2(vy, vx);
        if (angle < 0f) angle += MathF.Tau;
        return (int)MathF.Round(angle / (MathF.Tau / 8f)) & 7;
    }

    public static (float Vx, float Vy) MoveActionVector(int moveAction)
    {
        if ((uint)moveAction >= 8u)
            return (0f, 0f);
        float angle = moveAction * (MathF.Tau / 8f);
        return (MathF.Cos(angle), MathF.Sin(angle));
    }

    /// <summary>Wall distance along evenly spaced ray <paramref name="i"/> of 12, as a fraction of <see cref="MaxRaycastDist"/>.</summary>
    internal static float RadialRay(TileMap map, NavGrid nav, float cx, float cy, int i)
        => CastRadialRay(map, nav, cx, cy, RayDirs[i].Cos, RayDirs[i].Sin);

    internal const int RadialRays = RadialRayCount;

    private static float CastRadialRay(TileMap map, NavGrid nav, float ox, float oy, float dx, float dy)
    {
        float x1 = ox + dx * MaxRaycastDist;
        float y1 = oy + dy * MaxRaycastDist;
        float bestT = 1f;
        if (BulletSweep.SegmentTiles(map, nav.IsBulletBlockedTile, ox, oy, x1, y1, out float tileT, out _, out _, out _, out _))
            bestT = MathF.Min(bestT, tileT);

        var boxes = map.SolidBoxes;
        if (boxes.Count > 0)
        {
            float minX = ox < x1 ? ox : x1;
            float maxX = ox > x1 ? ox : x1;
            float minY = oy < y1 ? oy : y1;
            float maxY = oy > y1 ? oy : y1;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (b.X > maxX || b.X + b.W < minX || b.Y > maxY || b.Y + b.H < minY)
                    continue;
                if (BulletSweep.SegmentAabb(ox, oy, x1, y1, b.X, b.Y, b.W, b.H, out float boxT, out _, out _) && boxT < bestT)
                    bestT = boxT;
            }
        }

        return Math.Clamp(bestT, 0f, 1f);
    }
}
