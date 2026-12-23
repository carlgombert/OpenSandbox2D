using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Observation of layout-2 neural bots (<see cref="Dim"/> floats): a global block about the bot itself, the
/// match and the actions that are legal right now, followed by <see cref="SlotCount"/> enemy slots built from
/// the bot's <see cref="ArenaEnemyTracker"/>. Everything is something a player could see on screen, hear, or
/// read off the scoreboard. Consumed identically by live inference and by headless training. Pure C#.
/// <para>Global block (<see cref="GlobalDim"/>):
/// [0..7] health, armour, leg speed multiplier, velocity x/y, aim cos/sin, recent damage;
/// [8..18] magazine, reloading, ready to fire, weapon class one-hot ×6, range, suppressed;
/// [19..21] one arm lost, both arms lost, bleeding;
/// [22..29] has another weapon, its class one-hot ×6, its magazine;
/// [30..32] UAV / Flak / Mortar ready;
/// [33..40] mode one-hot ×5, is hunter, cone vision, killstreaks allowed;
/// [41..46] time left, own score, best rival score, score gap, just spawned, own deaths/10;
/// [47..58] 12 wall rays; [59..63] cover N/E/S/W, in cover from the known threat;
/// [64..67] radar ping; [68..70] A* guide; [71..75] nearest ally (present, dx, dy, distance, health);
/// [76..101] legal actions: move ×14, aim ×7, combat ×5 (1 legal, 0 masked).</para>
/// <para>Enemy slot (<see cref="SlotDim"/>): [0] present, [1] in sight, [2..4] dx, dy, distance (current or
/// last known), [5..6] sin/cos of its bearing relative to the aim, [7..8] velocity, [9] time since seen/12 s,
/// [10] health, [11] armour, [12..17] weapon class one-hot, [18] reloading, [19] facing me, [20] current target,
/// [21] leg speed multiplier, [22] one arm lost, [23] both arms lost, [24] bleeding, [25] is the hunter,
/// [26] its kills on me/5, [27] my kills on it/5, [28] position heard rather than seen, [29] spawn protected.
/// Slot 0 is the current target when it is in sight; the rest are ordered in sight first, then most recent.</para>
/// </summary>
public static class ArenaNeuralObsV2
{
    public const int SlotCount = 4;
    public const int SlotDim = 30;
    public const int GlobalDim = 102;
    public const int Dim = GlobalDim + SlotCount * SlotDim;

    public const int MaskMoveOffset = 76;
    public const int MaskAimOffset = MaskMoveOffset + ArenaNeuralPolicy.MoveActions;
    public const int MaskCombatOffset = MaskAimOffset + ArenaNeuralPolicy.AimActions;
    public const int LegalCount = ArenaNeuralPolicy.MoveActions + ArenaNeuralPolicy.AimActions + ArenaNeuralPolicy.CombatActions;

    /// <summary>Index of "slot 0 is in sight" (an enemy is visible this decision).</summary>
    public const int Slot0VisibleIndex = GlobalDim + 1;

    private const int OwnWeaponOffset = 11;
    private const int OtherWeaponOffset = 23;
    private const int ModeOffset = 33;
    private const int RayOffset = 47;
    private const int AllyOffset = 71;

    public static void Build(
        Span<float> obs,
        TileMap map,
        NavGrid nav,
        ArenaMatchState match,
        Npc npc,
        ArenaCombatant bot,
        Weapon? activeWeapon,
        Weapon? otherWeapon,
        float otherMagRatio,
        float cx,
        float cy,
        float aimAngle,
        float magRatio,
        bool isReloading,
        bool fireReady,
        float tookDamageRecent,
        float sinceSpawn,
        ArenaCombatant? primaryTarget,
        bool primaryHasLos,
        ArenaEnemyTracker tracker,
        float navDirX,
        float navDirY,
        bool hasNavPath,
        ReadOnlySpan<float> legal)
    {
        obs = obs[..Dim];
        obs.Clear();
        var cfg = match.Config;
        bool isHunter = match.IsHunter(bot);
        bool usesCone = cfg.IsFlashlight || (cfg.IsManhunt && !isHunter);
        int curTx = Math.Clamp((int)(cx / map.TileSize), 0, map.Width - 1);
        int curTy = Math.Clamp((int)(cy / map.TileSize), 0, map.Height - 1);

        // [0..7] self
        obs[0] = bot.MaxHealth > 0 ? Math.Clamp((float)bot.Health / bot.MaxHealth, 0f, 1f) : 0f;
        obs[1] = Math.Clamp(bot.ArmorHp / 100f, 0f, 1f);
        obs[2] = Math.Clamp(npc.BodyDamage.MoveSpeedScale, 0f, 1.2f);
        obs[3] = Math.Clamp(npc.VelX / 100f, -1.5f, 1.5f);
        obs[4] = Math.Clamp(npc.VelY / 100f, -1.5f, 1.5f);
        obs[5] = MathF.Cos(aimAngle);
        obs[6] = MathF.Sin(aimAngle);
        obs[7] = Math.Clamp(tookDamageRecent, 0f, 1f);

        // [8..18] active weapon
        obs[8] = Math.Clamp(magRatio, 0f, 1f);
        obs[9] = isReloading ? 1f : 0f;
        obs[10] = fireReady ? 1f : 0f;
        if (activeWeapon is not null)
        {
            obs[OwnWeaponOffset + ArenaNeuralObs.WeaponClassIndex(activeWeapon)] = 1f;
            obs[17] = Math.Clamp(activeWeapon.Range / 360f, 0f, 1.5f);
            obs[18] = activeWeapon.IsSuppressed ? 1f : 0f;
        }

        // [19..21] own body
        obs[19] = npc.BodyDamage.IsOneArmed ? 1f : 0f;
        obs[20] = npc.BodyDamage.IsDisarmed ? 1f : 0f;
        obs[21] = npc.BodyDamage.IsBleeding ? 1f : 0f;

        // [22..29] the weapon a swap would bring out
        if (otherWeapon is not null)
        {
            obs[22] = 1f;
            obs[OtherWeaponOffset + ArenaNeuralObs.WeaponClassIndex(otherWeapon)] = 1f;
            obs[29] = Math.Clamp(otherMagRatio, 0f, 1f);
        }

        // [30..32] killstreaks
        if (cfg.AllowsKillstreaks)
        {
            obs[30] = bot.UavReady ? 1f : 0f;
            obs[31] = bot.FlakReady ? 1f : 0f;
            obs[32] = bot.MortarReady ? 1f : 0f;
        }

        // [33..40] mode and role
        obs[ModeOffset + 0] = cfg.Mode == ArenaModeKind.TeamDeathmatch ? 1f : 0f;
        obs[ModeOffset + 1] = cfg.Mode is ArenaModeKind.FreeForAll or ArenaModeKind.BattleRoyale ? 1f : 0f;
        obs[ModeOffset + 2] = cfg.Mode == ArenaModeKind.GunGame ? 1f : 0f;
        obs[ModeOffset + 3] = cfg.IsFlashlight ? 1f : 0f;
        obs[ModeOffset + 4] = cfg.IsManhunt ? 1f : 0f;
        obs[38] = isHunter ? 1f : 0f;
        obs[39] = usesCone ? 1f : 0f;
        obs[40] = cfg.AllowsKillstreaks ? 1f : 0f;

        // [41..46] clock and scoreboard (both on the HUD)
        obs[41] = Math.Clamp(match.TimeRemaining / MathF.Max(1f, cfg.TimeLimitSeconds), 0f, 1f);
        ScoreLine(match, bot, out float own, out float rival, out float scale);
        obs[42] = Math.Clamp(own / scale, 0f, 1.5f);
        obs[43] = Math.Clamp(rival / scale, 0f, 1.5f);
        obs[44] = Math.Clamp((own - rival) / scale, -1f, 1f);
        obs[45] = Math.Clamp(1f - sinceSpawn / 3f, 0f, 1f);
        obs[46] = Math.Clamp(bot.Deaths / 10f, 0f, 2f);

        // [47..58] wall rays
        for (int i = 0; i < ArenaNeuralObs.RadialRays; i++)
            obs[RayOffset + i] = ArenaNeuralObs.RadialRay(map, nav, cx, cy, i);

        // [59..63] cover
        byte mask = nav.CoverMask(curTx, curTy);
        obs[59] = (mask & NavGrid.CoverNorth) != 0 ? 1f : 0f;
        obs[60] = (mask & NavGrid.CoverEast) != 0 ? 1f : 0f;
        obs[61] = (mask & NavGrid.CoverSouth) != 0 ? 1f : 0f;
        obs[62] = (mask & NavGrid.CoverWest) != 0 ? 1f : 0f;
        if (!primaryHasLos && MostRecentThreat(tracker, out float tx, out float ty))
            obs[63] = nav.HasCoverAgainst(curTx, curTy, tx, ty) ? 1f : 0f;

        // [64..67] nearest enemy radar ping (none in the dark modes)
        if (!cfg.UsesBlackoutDarkness)
        {
            RadarPing? best = null;
            float bestD2 = float.MaxValue;
            var pings = match.Radar.Pings;
            for (int i = 0; i < pings.Count; i++)
            {
                var p = pings[i];
                if (string.Equals(p.ShooterKey, bot.Key, StringComparison.OrdinalIgnoreCase))
                    continue;
                var shooter = match.Find(p.ShooterKey);
                if (shooter is null || !shooter.Alive)
                    continue;
                if (cfg.HasTeams && bot.Team != ArenaTeam.None && shooter.Team == bot.Team)
                    continue;
                float d2 = (p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    best = p;
                }
            }
            if (best is not null)
            {
                obs[64] = 1f;
                obs[65] = Math.Clamp((best.X - cx) / 320f, -1.5f, 1.5f);
                obs[66] = Math.Clamp((best.Y - cy) / 320f, -1.5f, 1.5f);
                obs[67] = Math.Clamp(1f - best.Age / MathF.Max(0.1f, best.Duration), 0f, 1f);
            }
        }

        // [68..70] A* guide
        obs[68] = navDirX;
        obs[69] = navDirY;
        obs[70] = hasNavPath ? 1f : 0f;

        // [71..75] nearest living ally
        if (cfg.HasTeams && bot.Team != ArenaTeam.None)
        {
            ArenaCombatant? ally = null;
            float bestD2 = float.MaxValue;
            foreach (var c in match.Combatants)
            {
                if (!c.Alive || c.Team != bot.Team || string.Equals(c.Key, bot.Key, StringComparison.OrdinalIgnoreCase))
                    continue;
                float d2 = (c.X - cx) * (c.X - cx) + (c.Y - cy) * (c.Y - cy);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    ally = c;
                }
            }
            if (ally is not null)
            {
                obs[AllyOffset] = 1f;
                obs[AllyOffset + 1] = Math.Clamp((ally.X - cx) / 260f, -1.5f, 1.5f);
                obs[AllyOffset + 2] = Math.Clamp((ally.Y - cy) / 260f, -1.5f, 1.5f);
                obs[AllyOffset + 3] = Math.Clamp(MathF.Sqrt(bestD2) / 320f, 0f, 1.5f);
                obs[AllyOffset + 4] = ally.MaxHealth > 0 ? Math.Clamp((float)ally.Health / ally.MaxHealth, 0f, 1f) : 0f;
            }
        }

        // [76..101] legal actions
        legal[..LegalCount].CopyTo(obs.Slice(MaskMoveOffset, LegalCount));

        // Enemy slots
        FillEnemySlots(obs, tracker, primaryTarget is not null && primaryHasLos ? primaryTarget.Key : null, cx, cy, aimAngle, match, bot);
    }

    /// <summary>
    /// Writes the <see cref="SlotCount"/> enemy slots from <paramref name="tracker"/>: slot 0 is the track keyed
    /// <paramref name="primaryKey"/> when it is in sight, the rest in sight first, then most recent, then nearest.
    /// Kill counts come from <paramref name="match"/> when given (zero otherwise, as in the open world).
    /// </summary>
    internal static void FillEnemySlots(
        Span<float> obs,
        ArenaEnemyTracker tracker,
        string? primaryKey,
        float cx,
        float cy,
        float aimAngle,
        ArenaMatchState? match,
        ArenaCombatant? bot)
    {
        var tracks = tracker.Tracks;
        Span<int> order = stackalloc int[Math.Max(1, tracks.Count)];
        int n = 0;
        int primaryIdx = -1;
        for (int i = 0; i < tracks.Count; i++)
        {
            var t = tracks[i];
            if (!t.Known)
                continue;
            if (primaryKey is not null && t.Visible
                && string.Equals(t.Key, primaryKey, StringComparison.OrdinalIgnoreCase))
            {
                primaryIdx = i;
                continue;
            }
            order[n++] = i;
        }
        // Insertion sort: in sight first, then most recently updated, then nearest.
        for (int i = 1; i < n; i++)
        {
            int cur = order[i];
            int j = i - 1;
            while (j >= 0 && SlotBefore(tracks[cur], tracks[order[j]], cx, cy))
            {
                order[j + 1] = order[j];
                j--;
            }
            order[j + 1] = cur;
        }

        int slot = 0;
        if (primaryIdx >= 0)
            FillSlot(obs.Slice(GlobalDim, SlotDim), tracks[primaryIdx], match, bot, cx, cy, aimAngle, isPrimary: true);
        else
            slot = -1;
        for (int i = 0; i < n && slot + 1 < SlotCount; i++)
        {
            slot++;
            FillSlot(obs.Slice(GlobalDim + slot * SlotDim, SlotDim), tracks[order[i]], match, bot, cx, cy, aimAngle, isPrimary: false);
        }
    }

    private static bool SlotBefore(ArenaEnemyTrack a, ArenaEnemyTrack b, float cx, float cy)
    {
        if (a.Visible != b.Visible)
            return a.Visible;
        if (MathF.Abs(a.SinceSeen - b.SinceSeen) > 1e-3f)
            return a.SinceSeen < b.SinceSeen;
        float da = (a.X - cx) * (a.X - cx) + (a.Y - cy) * (a.Y - cy);
        float db = (b.X - cx) * (b.X - cx) + (b.Y - cy) * (b.Y - cy);
        return da < db;
    }

    private static void FillSlot(
        Span<float> s,
        ArenaEnemyTrack t,
        ArenaMatchState? match,
        ArenaCombatant? bot,
        float cx,
        float cy,
        float aimAngle,
        bool isPrimary)
    {
        float dx = t.X - cx;
        float dy = t.Y - cy;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float angDelta = ArenaFlashlight.WrapAngle(MathF.Atan2(dy, dx) - aimAngle);
        s[0] = 1f;
        s[1] = t.Visible ? 1f : 0f;
        s[2] = Math.Clamp(dx / 320f, -1.5f, 1.5f);
        s[3] = Math.Clamp(dy / 320f, -1.5f, 1.5f);
        s[4] = Math.Clamp(dist / 320f, 0f, 1.5f);
        s[5] = MathF.Sin(angDelta);
        s[6] = MathF.Cos(angDelta);
        if (t.Visible)
        {
            s[7] = Math.Clamp(t.VelX / 100f, -1.5f, 1.5f);
            s[8] = Math.Clamp(t.VelY / 100f, -1.5f, 1.5f);
            s[18] = t.Reloading ? 1f : 0f;
            s[19] = t.FacingMe;
            s[29] = t.SpawnProtected ? 1f : 0f;
        }
        s[9] = Math.Clamp(t.SinceSeen / ArenaEnemyTracker.ForgetAfterSeconds, 0f, 1f);
        s[10] = Math.Clamp(t.Health, 0f, 1f);
        s[11] = Math.Clamp(t.Armor, 0f, 1f);
        if (t.WeaponClass >= 0)
            s[12 + t.WeaponClass] = 1f;
        s[20] = isPrimary ? 1f : 0f;
        s[21] = Math.Clamp(t.SpeedScale, 0f, 1.2f);
        s[22] = t.OneArmed ? 1f : 0f;
        s[23] = t.Disarmed ? 1f : 0f;
        s[24] = t.Bleeding ? 1f : 0f;
        s[25] = t.IsHunter ? 1f : 0f;
        if (match is not null && bot is not null)
        {
            var enemy = match.Find(t.Key);
            if (enemy is not null)
                s[26] = Math.Clamp(enemy.KillsOn(bot.Key) / 5f, 0f, 2f);
            s[27] = Math.Clamp(bot.KillsOn(t.Key) / 5f, 0f, 2f);
        }
        s[28] = t.Heard ? 1f : 0f;
    }

    /// <summary>Position of the most recently seen or heard enemy, if any.</summary>
    public static bool MostRecentThreat(ArenaEnemyTracker tracker, out float x, out float y)
    {
        x = y = 0f;
        float best = float.MaxValue;
        foreach (var t in tracker.Tracks)
        {
            if (t.Known && t.SinceSeen < best)
            {
                best = t.SinceSeen;
                x = t.X;
                y = t.Y;
            }
        }
        return best < float.MaxValue;
    }

    /// <summary>Own score, best rival score and the scale both are measured on (as the HUD shows them).</summary>
    public static void ScoreLine(ArenaMatchState match, ArenaCombatant bot, out float own, out float rival, out float scale)
    {
        var cfg = match.Config;
        if (cfg.HasTeams)
        {
            bool alpha = bot.Team == ArenaTeam.Alpha;
            own = alpha ? match.AlphaScore : match.BravoScore;
            rival = alpha ? match.BravoScore : match.AlphaScore;
            scale = cfg.IsManhunt ? ArenaMatchConfig.ManhuntRoundsToWin : MathF.Max(1f, cfg.ScoreLimit);
            return;
        }
        bool gunGame = cfg.Mode == ArenaModeKind.GunGame;
        own = gunGame ? bot.GunGameTier : bot.Kills;
        rival = 0f;
        foreach (var c in match.Combatants)
            if (!string.Equals(c.Key, bot.Key, StringComparison.OrdinalIgnoreCase))
                rival = MathF.Max(rival, gunGame ? c.GunGameTier : c.Kills);
        scale = gunGame ? MathF.Max(1f, match.GunGameTierCount) : MathF.Max(1f, cfg.ScoreLimit);
    }
}
