using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.NpcAi;

public enum PoiKind
{
    Bench,
    Shop,
    Drink,
    Casino,
    Browse,
    Mourn
}

public sealed record MapPoi(
    string Id,
    string MapId,
    PoiKind Kind,
    int StandX,
    int StandY,
    Facing FaceProp,
    float OpenHour,
    float CloseHour);

/// <summary>
/// Auto-discovers usable Points of Interest (benches, kiosks, notice boards, slot machines, graves)
/// from each <see cref="TileMap"/>'s props and manages exclusive slot reservations so wandering
/// NPCs interact with the town instead of idling in random corners. Pure C#.
/// </summary>
public sealed class PoiRegistry
{
    private readonly Dictionary<string, List<MapPoi>> _byMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _occupied = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<MapPoi> ForMap(TileMap map, NavGrid nav)
    {
        if (_byMap.TryGetValue(map.Id, out var cached))
            return cached;

        var list = new List<MapPoi>();
        var ts = map.TileSize;
        var usedStandTiles = new HashSet<(int, int)>();

        for (var i = 0; i < map.Objects.Count; i++)
        {
            var obj = map.Objects[i];
            if (!TryClassify(obj.PropId, out var kind, out var open, out var close))
                continue;

            var propTx = (int)MathF.Floor(obj.X / ts);
            var propTy = (int)MathF.Floor((obj.Y - 2f) / ts);
            if (!TryFindStandTile(nav, propTx, propTy, kind, out var sx, out var sy, out var face))
                continue;
            if (!usedStandTiles.Add((sx, sy)))
                continue;

            list.Add(new MapPoi($"{map.Id}:{obj.PropId}:{i}", map.Id, kind, sx, sy, face, open, close));
        }

        _byMap[map.Id] = list;
        return list;
    }

    public MapPoi? FindById(string poiId)
    {
        foreach (var list in _byMap.Values)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Id, poiId, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
        }

        return null;
    }

    public bool TryReserveNearby(
        string npcId,
        TileMap map,
        NavGrid nav,
        int originTx,
        int originTy,
        float hour,
        int maxTileDist,
        Random rng,
        out MapPoi? picked,
        NpcActivity activity = NpcActivity.Wander)
    {
        picked = null;
        var pois = ForMap(map, nav);
        if (pois.Count == 0)
            return false;

        var candidates = new List<(MapPoi Poi, int Weight)>(8);
        var totalWeight = 0;
        for (var i = 0; i < pois.Count; i++)
        {
            var poi = pois[i];
            if (!InHours(hour, poi.OpenHour, poi.CloseHour))
                continue;
            var dist = Math.Abs(poi.StandX - originTx) + Math.Abs(poi.StandY - originTy);
            if (dist == 0 || dist > maxTileDist)
                continue;
            if (_occupied.TryGetValue(poi.Id, out var holder) &&
                !string.Equals(holder, npcId, StringComparison.OrdinalIgnoreCase))
                continue;
            var w = WeightFor(poi.Kind, activity);
            candidates.Add((poi, w));
            totalWeight += w;
        }

        if (candidates.Count == 0 || totalWeight <= 0)
            return false;

        var roll = rng.Next(totalWeight);
        picked = candidates[candidates.Count - 1].Poi;
        var acc = 0;
        for (var i = 0; i < candidates.Count; i++)
        {
            acc += candidates[i].Weight;
            if (roll < acc)
            {
                picked = candidates[i].Poi;
                break;
            }
        }

        ReleaseAllFor(npcId);
        _occupied[picked.Id] = npcId;
        return true;
    }

    public static float DurationFor(PoiKind kind, Random rng) => kind switch
    {
        PoiKind.Bench => 7.0f + (float)rng.NextDouble() * 5.0f,
        PoiKind.Drink or PoiKind.Casino => 6.0f + (float)rng.NextDouble() * 4.5f,
        PoiKind.Mourn => 6.0f + (float)rng.NextDouble() * 3.5f,
        PoiKind.Shop => 3.5f + (float)rng.NextDouble() * 2.5f,
        _ => 4.5f + (float)rng.NextDouble() * 3.5f
    };

    public static string BarkTagFor(PoiKind kind) => kind switch
    {
        PoiKind.Bench => "poi_bench",
        PoiKind.Shop => "poi_shop",
        PoiKind.Drink => "poi_drink",
        PoiKind.Casino => "poi_casino",
        PoiKind.Mourn => "poi_mourn",
        _ => "poi_browse"
    };

    private static int WeightFor(PoiKind kind, NpcActivity activity) => (activity, kind) switch
    {
        (NpcActivity.Socialize, PoiKind.Drink or PoiKind.Casino) => 5,
        (NpcActivity.Socialize, PoiKind.Bench or PoiKind.Shop) => 3,
        (NpcActivity.Socialize, PoiKind.Mourn) => 1,
        (NpcActivity.Idle, PoiKind.Bench or PoiKind.Browse) => 4,
        (NpcActivity.Idle, PoiKind.Drink or PoiKind.Shop) => 3,
        _ => 2
    };

    public void ReleaseAllFor(string npcId)
    {
        List<string>? toRemove = null;
        foreach (var (poiId, owner) in _occupied)
        {
            if (string.Equals(owner, npcId, StringComparison.OrdinalIgnoreCase))
            {
                toRemove ??= new List<string>(1);
                toRemove.Add(poiId);
            }
        }

        if (toRemove is not null)
        {
            for (var i = 0; i < toRemove.Count; i++)
                _occupied.Remove(toRemove[i]);
        }
    }

    public void Invalidate(string mapId) => _byMap.Remove(mapId);

    private static bool TryClassify(string propId, out PoiKind kind, out float open, out float close)
    {
        var p = propId.ToLowerInvariant();
        if (p.Contains("bench"))
        {
            kind = PoiKind.Bench; open = 6f; close = 23f; return true;
        }
        if (p.Contains("kiosk_bread"))
        {
            kind = PoiKind.Shop; open = 6f; close = 19f; return true;
        }
        if (p.Contains("kvass") || p == "bar")
        {
            kind = PoiKind.Drink; open = 9f; close = 23f; return true;
        }
        if (p.Contains("slot_machine") || p.Contains("blackjack") || p.Contains("roulette"))
        {
            kind = PoiKind.Casino; open = 11f; close = 24f; return true;
        }
        if (p.Contains("notice") || p.Contains("board") || p.Contains("monument") || p.Contains("sign") || p.Contains("bulletin"))
        {
            kind = PoiKind.Browse; open = 7f; close = 21f; return true;
        }
        if (p.Contains("grave") || p.Contains("headstone"))
        {
            kind = PoiKind.Mourn; open = 8f; close = 19f; return true;
        }

        kind = default;
        open = 0f;
        close = 24f;
        return false;
    }

    private static bool TryFindStandTile(
        NavGrid nav,
        int propTx,
        int propTy,
        PoiKind kind,
        out int sx,
        out int sy,
        out Facing face)
    {
        // Benches read best in 3/4 view when resting in front facing outward (South); other props face toward the prop.
        ReadOnlySpan<(int dx, int dy, Facing f)> checks = kind == PoiKind.Bench
            ? [
                (0, 1, Facing.South),
                (-1, 1, Facing.South),
                (1, 1, Facing.South),
                (0, 2, Facing.South),
                (-1, 0, Facing.South),
                (1, 0, Facing.South)
            ]
            : [
                (0, 1, Facing.North),
                (0, 2, Facing.North),
                (-1, 1, Facing.North),
                (1, 1, Facing.North),
                (-1, 0, Facing.East),
                (1, 0, Facing.West),
                (0, -1, Facing.South)
            ];
        foreach (var (dx, dy, f) in checks)
        {
            var nx = propTx + dx;
            var ny = propTy + dy;
            if (!nav.IsBlocked(nx, ny))
            {
                sx = nx;
                sy = ny;
                face = f;
                return true;
            }
        }

        sx = propTx;
        sy = propTy;
        face = Facing.South;
        return false;
    }

    private static bool InHours(float hour, float open, float close) =>
        open <= close ? (hour >= open && hour < close) : (hour >= open || hour < close);
}
