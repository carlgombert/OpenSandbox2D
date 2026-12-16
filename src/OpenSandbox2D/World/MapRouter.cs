using System.Text.Json;

namespace OpenSandbox2D.World;

public enum MapLinkKind
{
    Door,
    Train
}

/// <summary>A way from one map to another: a door tile, or a ticket kiosk (train).</summary>
public sealed record MapLink(string FromMap, int X, int Y, string ToMap, MapLinkKind Kind, string? LabelEn = null);

/// <summary>
/// The world as a graph of maps joined by doors and the railway. Answers "I am on map A and want
/// map B: where on A do I go first?" for objective markers. Pure C#: built from map JSON and stations.
/// </summary>
public sealed class MapRouter
{
    private readonly Dictionary<string, List<MapLink>> _from = new(StringComparer.OrdinalIgnoreCase);

    public MapRouter(IEnumerable<MapLink> links)
    {
        foreach (var l in links)
        {
            if (!_from.TryGetValue(l.FromMap, out var list))
                _from[l.FromMap] = list = new List<MapLink>();
            list.Add(l);
        }
    }

    public IReadOnlyList<MapLink> LinksFrom(string map) =>
        _from.TryGetValue(map, out var list) ? list : Array.Empty<MapLink>();

    /// <summary>
    /// The first link to take from <paramref name="fromMap"/> toward <paramref name="toMap"/>, or null when
    /// already there or there is no way. Walking is preferred: trains are used only if no door route exists.
    /// </summary>
    public MapLink? FirstStep(string fromMap, string toMap, bool allowTrains)
    {
        if (string.Equals(fromMap, toMap, StringComparison.OrdinalIgnoreCase))
            return null;
        return Search(fromMap, toMap, trains: false) ?? (allowTrains ? Search(fromMap, toMap, trains: true) : null);
    }

    private MapLink? Search(string fromMap, string toMap, bool trains)
    {
        // BFS; remember the first link of the path that reached each map.
        var first = new Dictionary<string, MapLink>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { fromMap };
        var queue = new Queue<string>();
        queue.Enqueue(fromMap);
        while (queue.Count > 0)
        {
            var map = queue.Dequeue();
            foreach (var link in LinksFrom(map))
            {
                if (link.Kind == MapLinkKind.Train && !trains)
                    continue;
                if (!seen.Add(link.ToMap))
                    continue;
                var head = map.Equals(fromMap, StringComparison.OrdinalIgnoreCase) ? link : first[map];
                if (link.ToMap.Equals(toMap, StringComparison.OrdinalIgnoreCase))
                    return head;
                first[link.ToMap] = head;
                queue.Enqueue(link.ToMap);
            }
        }

        return null;
    }

    /// <summary>Every door in content/maps (cutscene sets excluded) plus a train link between every pair of stations.</summary>
    public static MapRouter Load(string mapsDir, IEnumerable<OpenSandbox2D.Travel.StationDef> stations)
    {
        var links = new List<MapLink>();
        foreach (var path in Directory.EnumerateFiles(mapsDir, "*.json"))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            if (id.StartsWith("set_", StringComparison.Ordinal))
                continue;
            links.AddRange(DoorsFromMapJson(id, File.ReadAllText(path)));
        }

        links.AddRange(TrainLinks(stations));
        return new MapRouter(links);
    }

    /// <summary>From each ticket kiosk to every other station's arrival map.</summary>
    public static IEnumerable<MapLink> TrainLinks(IEnumerable<OpenSandbox2D.Travel.StationDef> stations)
    {
        var list = stations.ToList();
        foreach (var from in list)
        foreach (var to in list)
        {
            if (!ReferenceEquals(from, to) && !string.Equals(from.ArriveMapId, to.ArriveMapId, StringComparison.OrdinalIgnoreCase))
                yield return new MapLink(from.MapId, from.TileX, from.TileY, to.ArriveMapId, MapLinkKind.Train, to.NameEn);
        }
    }

    /// <summary>Door links from a map file's <c>doors</c> array.</summary>
    public static IEnumerable<MapLink> DoorsFromMapJson(string mapId, string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("doors", out var doors) || doors.ValueKind != JsonValueKind.Array)
            return Array.Empty<MapLink>();
        var list = new List<MapLink>();
        foreach (var d in doors.EnumerateArray())
        {
            if (d.TryGetProperty("target", out var t) && t.GetString() is { Length: > 0 } target &&
                d.TryGetProperty("x", out var x) && d.TryGetProperty("y", out var y))
                list.Add(new MapLink(mapId, x.GetInt32(), y.GetInt32(), target, MapLinkKind.Door));
        }

        return list;
    }
}
