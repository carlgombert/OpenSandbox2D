using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Battle Royale hooks for both brains: magazines come out of the kit's carried ammo, and when there is nothing to
/// fight the strategy goal set by <see cref="RoyaleBotPlanner"/> (storm, loot, safe zone) decides where to walk.
/// </summary>
public sealed partial class ArenaBotBrain
{
    /// <summary>True unless this is a Battle Royale bot with no rounds left for the gun outside its magazine.</summary>
    private static bool CanReload(ArenaMatchState match, ArenaCombatant bot, string weaponId)
    {
        if (bot.Royale is not { } kit || match.RoyaleCatalog is not { } cat)
            return true;
        return RoyaleInventory.Reserve(kit, cat, weaponId) > 0;
    }

    /// <summary>Rounds in the magazine after a reload: full outside Battle Royale, else what the bag could give.</summary>
    private static int ReloadFill(ArenaMatchState match, ArenaCombatant bot, BotMemory mem, string weaponId, Weapon? weapon)
    {
        int full = MagazineFor(weapon);
        if (bot.Royale is not { } kit || match.RoyaleCatalog is not { } cat || weapon is null || weapon.IsMelee)
            return full;
        int need = Math.Max(0, full - Math.Max(0, mem.MagShotsLeft));
        int got = RoyaleInventory.DrawAmmo(kit, cat, weaponId, need);
        int mag = Math.Max(0, mem.MagShotsLeft) + got;
        NoteMagazine(bot, weaponId, mag);
        return mag;
    }

    private static void NoteMagazine(ArenaCombatant bot, string weaponId, int rounds)
    {
        if (bot.Royale is { } kit && !string.IsNullOrEmpty(weaponId) && weaponId != "combat_knife")
            kit.Loaded[weaponId] = Math.Max(0, rounds);
    }

    /// <summary>A neural bot's move head yields to the strategy layer when nothing threatens it (or the storm is on it).</summary>
    private static bool RoyaleOverridesMove(ArenaMatchState match, ArenaCombatant bot, bool hasThreat, bool targetInSight)
    {
        if (!match.Config.IsBattleRoyale || bot.Royale is not { } kit)
            return false;
        if (kit.BotGoalUrgent)
            return !targetInSight;
        return !hasThreat && !targetInSight;
    }

    /// <summary>Forces a new route when the planner changed its goal; a busy bot (healing, opening) stands still.</summary>
    private static bool RoyaleRepath(ArenaCombatant bot, Npc npc)
    {
        if (bot.Royale is not { } kit)
            return false;
        if (kit.BotBusy)
        {
            npc.Path.Clear();
            npc.PathIndex = 0;
        }
        if (!kit.BotGoalChanged)
            return false;
        kit.BotGoalChanged = false;
        return true;
    }

    private TileCoord? RoyaleGoalTile(TileMap map, ArenaCombatant self, BotMemory mem)
    {
        if (self.Royale is not { HasBotGoal: true } kit)
            return null;
        // Fresh contact beats looting for an armed bot, but never beats outrunning the storm.
        if (!kit.BotGoalUrgent && !kit.BotBusy && mem.LastSeenTimer > 0f && kit.BotArmed)
            return null;
        float gx = kit.BotBusy ? self.X : kit.BotGoalX;
        float gy = kit.BotBusy ? self.Y : kit.BotGoalY;
        int tx = Math.Clamp((int)(gx / map.TileSize), 1, map.Width - 2);
        int ty = Math.Clamp((int)(gy / map.TileSize), 1, map.Height - 2);
        var (rx, ry) = _nav!.ResolveWalkable(tx, ty);
        return new TileCoord(rx, ry);
    }
}
