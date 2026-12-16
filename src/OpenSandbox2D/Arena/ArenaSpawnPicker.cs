using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

public readonly record struct CombatantPosition(string Key, ArenaTeam Team, float X, float Y, bool Alive);

/// <summary>
/// COD-style tactical spawn picker: maximizes distance from living enemies, strongly penalizes
/// spawn tiles inside direct enemy line of sight, and softly prefers spawns near living teammates in TDM.
/// </summary>
public static class ArenaSpawnPicker
{
    public static TileCoord PickSpawn(
        ArenaMapDef mapDef,
        TileMap? tileMap,
        ArenaModeKind mode,
        ArenaTeam team,
        string selfKey,
        IReadOnlyList<CombatantPosition> actors,
        Random rng)
    {
        bool teamSpawns = mode is ArenaModeKind.TeamDeathmatch or ArenaModeKind.Manhunt;
        IReadOnlyList<TileCoord> pool = teamSpawns
            ? (team == ArenaTeam.Bravo ? mapDef.BravoSpawns : mapDef.AlphaSpawns)
            : mapDef.FfaSpawns;
        if (pool.Count == 0)
            pool = mapDef.FfaSpawns.Count > 0 ? mapDef.FfaSpawns : mapDef.AlphaSpawns;
        if (pool.Count == 0)
            return new TileCoord(4, 4);

        int ts = tileMap?.TileSize ?? 16;
        NavGrid? nav = tileMap is not null ? new NavGrid(tileMap) : null;
        TileCoord best = pool[0];
        float bestScore = float.NegativeInfinity;

        foreach (var candidate in pool)
        {
            if (tileMap is not null && tileMap.IsBlocked(candidate.X, candidate.Y))
                continue;

            float cx = (candidate.X + 0.5f) * ts;
            float cy = (candidate.Y + 0.5f) * ts;

            float minEnemyDist = 1000f;
            int enemyLosCount = 0;
            float allyBonus = 0f;

            foreach (var a in actors)
            {
                if (!a.Alive || string.Equals(a.Key, selfKey, StringComparison.OrdinalIgnoreCase))
                    continue;
                float dx = a.X - cx;
                float dy = a.Y - cy;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                bool isEnemy = !teamSpawns || team == ArenaTeam.None || a.Team != team;

                if (isEnemy)
                {
                    if (dist < minEnemyDist)
                        minEnemyDist = dist;
                    if (nav is not null && dist < 340f &&
                        nav.HasClearSight(cx, cy, a.X, a.Y))
                    {
                        enemyLosCount++;
                    }
                }
                else
                {
                    // Mild preference for spawning near teammates (but not stacked directly on top of them)
                    if (dist >= 32f && dist <= 180f)
                        allyBonus += 24f;
                    else if (dist < 24f)
                        allyBonus -= 40f;
                }
            }

            // Cap distance reward so far-corner spawns don't completely override cover
            float score = MathF.Min(minEnemyDist, 320f) - enemyLosCount * 220f + allyBonus + (float)rng.NextDouble() * 18f;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }
}
