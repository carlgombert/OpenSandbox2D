using OpenSandbox2D.Travel;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Multi-map route planner for NPCs, built lazily from loaded <see cref="TileMap"/> doors and
/// optional <see cref="StationCatalog"/> train stations. Pure C#.
/// </summary>
public sealed class WorldNavGraph
{
    private readonly StationCatalog? _stations;
    private readonly Dictionary<string, List<TravelLeg>> _doorCache = new(StringComparer.OrdinalIgnoreCase);

    public WorldNavGraph(StationCatalog? stations = null)
    {
        _stations = stations;
    }

    /// <summary>
    /// Computes the shortest sequence of <see cref="TravelLeg"/> transitions from <paramref name="fromMap"/>
    /// to <paramref name="toMap"/>. Prefers door routes over train hops (matching <see cref="MapRouter"/>).
    /// Returns true if a route exists (empty output when already on <paramref name="toMap"/>).
    /// </summary>
    public bool FindRoute(
        string fromMap,
        string toMap,
        bool allowTrains,
        Func<string, TileMap?> mapLookup,
        List<TravelLeg> outRoute)
    {
        outRoute.Clear();
        if (string.IsNullOrWhiteSpace(fromMap) || string.IsNullOrWhiteSpace(toMap))
            return false;
        if (string.Equals(fromMap, toMap, StringComparison.OrdinalIgnoreCase))
            return true;

        if (Search(fromMap, toMap, includeTrains: false, mapLookup, outRoute))
            return true;
        if (allowTrains && Search(fromMap, toMap, includeTrains: true, mapLookup, outRoute))
            return true;
        return false;
    }

    public IReadOnlyList<TravelLeg> DoorsOn(string mapId, Func<string, TileMap?> mapLookup)
    {
        if (_doorCache.TryGetValue(mapId, out var cached))
            return cached;

        var map = mapLookup(mapId);
        if (map is null)
            return Array.Empty<TravelLeg>();

        var list = new List<TravelLeg>(map.Doors.Count);
        var seenTargets = new HashSet<(string Target, int X, int Y)>();
        foreach (var d in map.Doors)
        {
            // MapLoader duplicates multi-tile vertical doors; pick the lowest-Y (southernmost/bottom) tile per door column.
            if (!seenTargets.Add((d.Target.ToLowerInvariant(), d.X, d.Y)))
                continue;
            list.Add(new TravelLeg(TravelLegKind.Door, map.Id, d.X, d.Y, d.Target, d.SpawnX, d.SpawnY, 0.25f));
        }

        // Deduplicate vertically-stacked door tiles pointing to the same target on the same X column (keep bottom-most tile).
        var dedup = new List<TravelLeg>(list.Count);
        for (var i = 0; i < list.Count; i++)
        {
            var leg = list[i];
            var dominated = false;
            for (var j = 0; j < list.Count; j++)
            {
                if (i == j) continue;
                var other = list[j];
                if (other.ExitX == leg.ExitX &&
                    Math.Abs(other.ExitY - leg.ExitY) <= 2 &&
                    string.Equals(other.ToMap, leg.ToMap, StringComparison.OrdinalIgnoreCase) &&
                    other.ExitY > leg.ExitY)
                {
                    dominated = true;
                    break;
                }
            }

            if (!dominated)
                dedup.Add(leg);
        }

        _doorCache[mapId] = dedup;
        return dedup;
    }

    private IEnumerable<TravelLeg> OutgoingLegs(string mapId, bool includeTrains, Func<string, TileMap?> mapLookup)
    {
        foreach (var door in DoorsOn(mapId, mapLookup))
            yield return door;

        if (!includeTrains || _stations is null)
            yield break;

        foreach (var from in _stations.Stations)
        {
            if (!string.Equals(from.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var to in _stations.Stations)
            {
                if (string.Equals(from.Id, to.Id, StringComparison.OrdinalIgnoreCase))
                    continue;
                var destMap = to.ArriveMapId;
                var destX = to.ArriveX;
                var destY = to.ArriveY;
                yield return new TravelLeg(
                    TravelLegKind.Train,
                    mapId,
                    from.TileX,
                    from.TileY,
                    destMap,
                    destX,
                    destY,
                    Math.Max(2.5f, _stations.RideSeconds));
            }
        }
    }

    private bool Search(
        string fromMap,
        string toMap,
        bool includeTrains,
        Func<string, TileMap?> mapLookup,
        List<TravelLeg> outRoute)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { fromMap };
        var prev = new Dictionary<string, (string ParentMap, TravelLeg Leg)>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        queue.Enqueue(fromMap);

        var found = false;
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var leg in OutgoingLegs(cur, includeTrains, mapLookup))
            {
                if (!seen.Add(leg.ToMap))
                    continue;
                prev[leg.ToMap] = (cur, leg);
                if (string.Equals(leg.ToMap, toMap, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }

                queue.Enqueue(leg.ToMap);
            }

            if (found)
                break;
        }

        if (!found)
            return false;

        var cursor = toMap;
        while (!string.Equals(cursor, fromMap, StringComparison.OrdinalIgnoreCase))
        {
            var (parent, leg) = prev[cursor];
            outRoute.Add(leg);
            cursor = parent;
        }

        outRoute.Reverse();
        return true;
    }

    public void ClearCache() => _doorCache.Clear();
}
