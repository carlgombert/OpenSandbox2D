using OpenSandbox2D.Arena;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Police;

/// <summary>
/// Encodes a militia unit's open-world view (<see cref="MilitiaSense"/>) into the exact observation vector the arena
/// neural policy was trained on: layout 1 (<see cref="ArenaNeuralObs"/>, 84 floats) or layout 2
/// (<see cref="ArenaNeuralObsV2"/>, 222 floats), whichever the loaded policy uses.
/// <para>The arena observation is ego-centric with fixed scales (offsets / 260 or 320 px, wall rays capped at
/// 128 px, all clamped to ±1.5), so nothing in it depends on the size of the map: the town is "cropped" to the
/// same radius the arena bots see. The fight is presented as Team Deathmatch (militia squad against the wanted
/// players) with killstreaks off; the clock and scoreboard, which the open world does not have, are held at a
/// neutral mid-match value. Pure C#.</para>
/// </summary>
public static class MilitiaNeuralObs
{
    /// <summary>Clock reading given to layout 2 (fraction of the match left); the open world has no clock.</summary>
    public const float NeutralTimeLeft = 0.5f;

    public static int DimFor(int layout) => layout == 1 ? ArenaNeuralPolicy.ObsDimV1 : ArenaNeuralObsV2.Dim;

    /// <summary>Builds the observation for <paramref name="layout"/> into <paramref name="obs"/>.</summary>
    public static void Build(
        Span<float> obs,
        int layout,
        TileMap map,
        NavGrid nav,
        in MilitiaSense s,
        ArenaEnemyTracker tracker,
        ReadOnlySpan<float> legal)
    {
        if (layout == 1)
            BuildV1(obs, map, nav, in s);
        else
            BuildV2(obs, map, nav, in s, tracker, legal);
    }

    /// <summary>Layout-1 observation (see <see cref="ArenaNeuralObs"/> for the index map).</summary>
    public static void BuildV1(Span<float> obs, TileMap map, NavGrid nav, in MilitiaSense s)
    {
        obs = obs[..ArenaNeuralPolicy.ObsDimV1];
        obs.Clear();
        float cx = s.Cx, cy = s.Cy;
        int curTx = Math.Clamp((int)(cx / map.TileSize), 0, map.Width - 1);
        int curTy = Math.Clamp((int)(cy / map.TileSize), 0, map.Height - 1);

        WriteSelf(obs, in s);

        // [8..19] weapon (killstreak flag [19] stays 0: no streaks in town)
        WriteWeapon(obs, in s);

        // [20..26] mode: team deathmatch, no cones, not the hunter
        obs[20] = 1f;

        for (int i = 0; i < ArenaNeuralObs.RadialRays; i++)
            obs[27 + i] = ArenaNeuralObs.RadialRay(map, nav, cx, cy, i);

        byte mask = nav.CoverMask(curTx, curTy);
        obs[39] = (mask & NavGrid.CoverNorth) != 0 ? 1f : 0f;
        obs[40] = (mask & NavGrid.CoverEast) != 0 ? 1f : 0f;
        obs[41] = (mask & NavGrid.CoverSouth) != 0 ? 1f : 0f;
        obs[42] = (mask & NavGrid.CoverWest) != 0 ? 1f : 0f;
        obs[43] = !s.HasPrimary && s.LastSeenTimer > 0f && nav.HasCoverAgainst(curTx, curTy, s.LastSeenX, s.LastSeenY) ? 1f : 0f;

        if (s.HasPrimary)
        {
            var e = s.Primary;
            float dx = e.X - cx, dy = e.Y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            float angDelta = ArenaFlashlight.WrapAngle(MathF.Atan2(dy, dx) - s.AimAngle);
            obs[44] = 1f;
            obs[45] = Math.Clamp(dx / 260f, -1.5f, 1.5f);
            obs[46] = Math.Clamp(dy / 260f, -1.5f, 1.5f);
            obs[47] = Math.Clamp(dist / 320f, 0f, 1.5f);
            obs[48] = MathF.Sin(angDelta);
            obs[49] = MathF.Cos(angDelta);
            obs[50] = Math.Clamp(e.Health01, 0f, 1f);
            if (e.WeaponClass >= 0)
                obs[ArenaNeuralObs.PrimaryEnemyWeaponOffset + e.WeaponClass] = 1f;
        }

        if (s.HasSecondary)
        {
            var e = s.Secondary;
            float dx = e.X - cx, dy = e.Y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            obs[52] = 1f;
            obs[53] = Math.Clamp(dx / 260f, -1.5f, 1.5f);
            obs[54] = Math.Clamp(dy / 260f, -1.5f, 1.5f);
            obs[55] = Math.Clamp(dist / 320f, 0f, 1.5f);
            obs[56] = Math.Clamp(e.Health01, 0f, 1f);
            if (e.WeaponClass >= 0)
                obs[ArenaNeuralObs.SecondaryEnemyWeaponOffset + e.WeaponClass] = 1f;
        }

        if (s.LastSeenTimer > 0f)
        {
            obs[57] = 1f;
            obs[58] = Math.Clamp((s.LastSeenX - cx) / 320f, -1.5f, 1.5f);
            obs[59] = Math.Clamp((s.LastSeenY - cy) / 320f, -1.5f, 1.5f);
            obs[60] = Math.Clamp(s.LastSeenTimer / 4f, 0f, 1f);
        }

        if (s.HasCallout)
        {
            obs[61] = 1f;
            obs[62] = Math.Clamp((s.CalloutX - cx) / 320f, -1.5f, 1.5f);
            obs[63] = Math.Clamp((s.CalloutY - cy) / 320f, -1.5f, 1.5f);
            obs[64] = Math.Clamp(s.CalloutFreshness, 0f, 1f);
        }

        obs[65] = s.NavDirX;
        obs[66] = s.NavDirY;
        obs[67] = s.HasNav ? 1f : 0f;

        if (s.HasAlly)
        {
            float dx = s.AllyX - cx, dy = s.AllyY - cy;
            obs[68] = 1f;
            obs[69] = Math.Clamp(dx / 260f, -1.5f, 1.5f);
            obs[70] = Math.Clamp(dy / 260f, -1.5f, 1.5f);
            obs[71] = Math.Clamp(MathF.Sqrt(dx * dx + dy * dy) / 320f, 0f, 1.5f);
        }
    }

    /// <summary>Layout-2 observation (see <see cref="ArenaNeuralObsV2"/> for the index map).</summary>
    public static void BuildV2(
        Span<float> obs,
        TileMap map,
        NavGrid nav,
        in MilitiaSense s,
        ArenaEnemyTracker tracker,
        ReadOnlySpan<float> legal)
    {
        obs = obs[..ArenaNeuralObsV2.Dim];
        obs.Clear();
        float cx = s.Cx, cy = s.Cy;
        int curTx = Math.Clamp((int)(cx / map.TileSize), 0, map.Width - 1);
        int curTy = Math.Clamp((int)(cy / map.TileSize), 0, map.Height - 1);

        WriteSelf(obs, in s);
        obs[8] = Math.Clamp(s.MagRatio, 0f, 1f);
        obs[9] = s.Reloading ? 1f : 0f;
        obs[10] = s.FireReady ? 1f : 0f;
        if (s.Weapon is not null)
        {
            obs[11 + ArenaNeuralObs.WeaponClassIndex(s.Weapon)] = 1f;
            obs[17] = Math.Clamp(s.Weapon.Range / 360f, 0f, 1.5f);
            obs[18] = s.Weapon.IsSuppressed ? 1f : 0f;
        }
        obs[19] = s.OneArmed ? 1f : 0f;
        obs[20] = s.Disarmed ? 1f : 0f;
        obs[21] = s.Bleeding ? 1f : 0f;
        // [22..29] no second weapon to swap to; [30..32] no killstreaks

        // [33..40] mode: team deathmatch, not the hunter, no cones, no killstreaks
        obs[33] = 1f;

        // [41..46] clock and score: neutral (the town has neither)
        obs[41] = NeutralTimeLeft;
        obs[45] = Math.Clamp(1f - s.SinceSpawn / 3f, 0f, 1f);

        for (int i = 0; i < ArenaNeuralObs.RadialRays; i++)
            obs[47 + i] = ArenaNeuralObs.RadialRay(map, nav, cx, cy, i);

        byte mask = nav.CoverMask(curTx, curTy);
        obs[59] = (mask & NavGrid.CoverNorth) != 0 ? 1f : 0f;
        obs[60] = (mask & NavGrid.CoverEast) != 0 ? 1f : 0f;
        obs[61] = (mask & NavGrid.CoverSouth) != 0 ? 1f : 0f;
        obs[62] = (mask & NavGrid.CoverWest) != 0 ? 1f : 0f;
        if (!s.HasPrimary && ArenaNeuralObsV2.MostRecentThreat(tracker, out float tx, out float ty))
            obs[63] = nav.HasCoverAgainst(curTx, curTy, tx, ty) ? 1f : 0f;

        if (s.HasCallout)
        {
            obs[64] = 1f;
            obs[65] = Math.Clamp((s.CalloutX - cx) / 320f, -1.5f, 1.5f);
            obs[66] = Math.Clamp((s.CalloutY - cy) / 320f, -1.5f, 1.5f);
            obs[67] = Math.Clamp(s.CalloutFreshness, 0f, 1f);
        }

        obs[68] = s.NavDirX;
        obs[69] = s.NavDirY;
        obs[70] = s.HasNav ? 1f : 0f;

        if (s.HasAlly)
        {
            float dx = s.AllyX - cx, dy = s.AllyY - cy;
            obs[71] = 1f;
            obs[72] = Math.Clamp(dx / 260f, -1.5f, 1.5f);
            obs[73] = Math.Clamp(dy / 260f, -1.5f, 1.5f);
            obs[74] = Math.Clamp(MathF.Sqrt(dx * dx + dy * dy) / 320f, 0f, 1.5f);
            obs[75] = Math.Clamp(s.AllyHealth01, 0f, 1f);
        }

        legal[..ArenaNeuralObsV2.LegalCount].CopyTo(obs.Slice(ArenaNeuralObsV2.MaskMoveOffset, ArenaNeuralObsV2.LegalCount));

        string? primaryKey = s.HasPrimary ? EnemyKey(s.Primary.PlayerId) : null;
        ArenaNeuralObsV2.FillEnemySlots(obs, tracker, primaryKey, cx, cy, s.AimAngle, match: null, bot: null);
    }

    /// <summary>
    /// Layout-2 legal-action mask (1 legal, 0 masked), by the arena rules: cover needs a gun and a threat, flanking
    /// and retreating need a threat, firing needs a target in sight and in range, swapping and killstreaks do not
    /// exist in town.
    /// </summary>
    public static void FillLegal(Span<float> legal, in MilitiaSense s, bool hasThreat)
    {
        legal = legal[..ArenaNeuralObsV2.LegalCount];
        legal.Fill(1f);
        bool isMelee = s.Weapon is { IsMelee: true };
        legal[ArenaNeuralPolicy.MoveNavCover] = !isMelee && hasThreat ? 1f : 0f;
        legal[ArenaNeuralPolicy.MoveFlankLeft] = hasThreat ? 1f : 0f;
        legal[ArenaNeuralPolicy.MoveFlankRight] = hasThreat ? 1f : 0f;
        legal[ArenaNeuralPolicy.MoveRetreat] = hasThreat ? 1f : 0f;

        int c = ArenaNeuralPolicy.MoveActions + ArenaNeuralPolicy.AimActions;
        legal[c + ArenaNeuralPolicy.CombatFire] = MilitiaNeuralActions.TargetInFireRange(in s) ? 1f : 0f;
        legal[c + ArenaNeuralPolicy.CombatReload] = !isMelee && s.CanReload ? 1f : 0f;
        legal[c + ArenaNeuralPolicy.CombatSwap] = 0f;
        legal[c + ArenaNeuralPolicy.CombatKillstreak] = 0f;
    }

    /// <summary>Tracker key of a player (the arena keys combatants by string).</summary>
    public static string EnemyKey(int playerId) => playerId switch
    {
        0 => "player0",
        1 => "player1",
        2 => "player2",
        3 => "player3",
        _ => "player" + playerId
    };

    private static void WriteSelf(Span<float> obs, in MilitiaSense s)
    {
        obs[0] = Math.Clamp(s.Health01, 0f, 1f);
        obs[1] = Math.Clamp(s.Armor01, 0f, 1f);
        obs[2] = Math.Clamp(s.SpeedScale, 0f, 1.2f);
        obs[3] = Math.Clamp(s.VelX / 100f, -1.5f, 1.5f);
        obs[4] = Math.Clamp(s.VelY / 100f, -1.5f, 1.5f);
        obs[5] = MathF.Cos(s.AimAngle);
        obs[6] = MathF.Sin(s.AimAngle);
        obs[7] = Math.Clamp(s.TookDamageRecent, 0f, 1f);
    }

    private static void WriteWeapon(Span<float> obs, in MilitiaSense s)
    {
        obs[8] = Math.Clamp(s.MagRatio, 0f, 1f);
        obs[9] = s.Reloading ? 1f : 0f;
        obs[10] = s.FireReady ? 1f : 0f;
        if (s.Weapon is not null)
        {
            obs[ArenaNeuralObs.OwnWeaponClassOffset + ArenaNeuralObs.WeaponClassIndex(s.Weapon)] = 1f;
            obs[17] = Math.Clamp(s.Weapon.Range / 360f, 0f, 1.5f);
            obs[18] = s.Weapon.IsSuppressed ? 1f : 0f;
        }
    }
}
