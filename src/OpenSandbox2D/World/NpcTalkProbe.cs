using OpenSandbox2D.Entities;

namespace OpenSandbox2D.World;

/// <summary>
/// Finds the talkable NPC the player can address from their tile: directly adjacent first,
/// otherwise straight across a one-tile solid prop (counter, reception desk) on a non-wall tile.
/// Pure C# (no MonoGame types).
/// </summary>
public static class NpcTalkProbe
{
    public static Npc? FindTalkTarget(
        IEnumerable<Npc> npcs,
        TileMap map,
        int playerTileX,
        int playerTileY,
        Func<string, bool>? isHidden = null)
    {
        var ts = map.TileSize;
        Npc? acrossBest = null;
        var acrossBestDistSq = int.MaxValue;

        foreach (var npc in npcs)
        {
            if (isHidden is not null && isHidden(npc.Id))
                continue;
            if (!npc.CanTalk)
                continue;

            if (npc.IsAdjacentTo(playerTileX, playerTileY, ts))
                return npc;

            if (!CanTalkAcrossCounter(npc, map, playerTileX, playerTileY))
                continue;

            var dx = npc.TileX(ts) - playerTileX;
            var dy = npc.TileY(ts) - playerTileY;
            var distSq = dx * dx + dy * dy;
            if (distSq < acrossBestDistSq)
            {
                acrossBestDistSq = distSq;
                acrossBest = npc;
            }
        }

        return acrossBest;
    }

    public static bool CanTalkAcrossCounter(Npc npc, TileMap map, int playerTileX, int playerTileY)
    {
        if (!npc.CanTalk)
            return false;

        var ts = map.TileSize;
        var nx = npc.TileX(ts);
        var ny = npc.TileY(ts);
        var dx = nx - playerTileX;
        var dy = ny - playerTileY;

        if (Math.Abs(dy) == 2 && Math.Abs(dx) <= 1)
        {
            var midY = (playerTileY + ny) / 2;
            if (map.IsBlocked(playerTileX, midY) || map.IsBlocked(nx, midY))
                return false;
            return HasSolidPropOnTile(map, playerTileX, midY) || HasSolidPropOnTile(map, nx, midY);
        }

        if (Math.Abs(dx) == 2 && Math.Abs(dy) <= 1)
        {
            var midX = (playerTileX + nx) / 2;
            if (map.IsBlocked(midX, playerTileY) || map.IsBlocked(midX, ny))
                return false;
            return HasSolidPropOnTile(map, midX, playerTileY) || HasSolidPropOnTile(map, midX, ny);
        }

        return false;
    }

    private static bool HasSolidPropOnTile(TileMap map, int tx, int ty)
    {
        var ts = map.TileSize;
        var x = tx * ts;
        var y = ty * ts;
        foreach (var box in map.SolidBoxes)
        {
            if (box.Intersects(x, y, ts, ts))
                return true;
        }

        return false;
    }
}
