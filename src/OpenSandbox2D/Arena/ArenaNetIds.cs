using OpenSandbox2D.Net;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Converts between the two player id spaces an Arena LAN match touches. Pure.
/// <list type="bullet">
/// <item>World simulation ids: every machine's own player is <see cref="LocalWorldId"/> (0), everyone else is
/// <see cref="NetProtocol.SimIdFor"/> (100 + net id). Bullets, blasts and remote bodies use these.</item>
/// <item>Arena ids: a human combatant's <see cref="ArenaCombatant.SimId"/> is their LAN net id (host 0,
/// guests 1..3; solo 0), the same on every machine. Lobby, match state, keys and HUD use these.</item>
/// </list>
/// </summary>
public static class ArenaNetIds
{
    /// <summary>The local player's world simulation id on every machine.</summary>
    public const int LocalWorldId = 0;

    /// <summary>Arena id for a world owner id (-1 stays -1: an NPC or nobody).</summary>
    public static int FromWorld(int worldSimId, int localArenaId) =>
        worldSimId < 0 ? -1
        : NetProtocol.IsRemoteSimId(worldSimId) ? worldSimId - NetProtocol.RemoteSimIdBase
        : localArenaId;

    /// <summary>World simulation id for an arena id as this machine sees it (-1 stays -1).</summary>
    public static int ToWorld(int arenaId, int localArenaId) =>
        arenaId < 0 ? -1
        : arenaId == localArenaId ? LocalWorldId
        : NetProtocol.SimIdFor(arenaId);

    /// <summary>Combatant key for a world owner id, or "" for an NPC / nobody.</summary>
    public static string KeyFromWorld(int worldSimId, int localArenaId)
    {
        int id = FromWorld(worldSimId, localArenaId);
        return id < 0 ? "" : ArenaCombatant.PlayerKey(id);
    }
}
