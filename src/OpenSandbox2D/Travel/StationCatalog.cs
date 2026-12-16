using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Travel;

public sealed class StationCatalog
{
    private readonly Dictionary<string, StationDef> _byId;
    private readonly Dictionary<string, TrainLine> _lines;
    private readonly Dictionary<string, TrainDef> _trains;

    /// <summary>Default fare, used by lines that do not set their own.</summary>
    public int TicketPrice { get; }
    public float RideSeconds { get; }
    public IReadOnlyList<StationDef> Stations { get; }
    public IReadOnlyCollection<TrainLine> Lines => _lines.Values;

    public StationCatalog(
        IReadOnlyList<StationDef> stations,
        int ticketPrice,
        float rideSeconds,
        IReadOnlyList<TrainLine>? lines = null,
        IReadOnlyList<TrainDef>? trains = null)
    {
        if (stations.Count < 2)
            throw new ArgumentException("Need at least 2 stations.", nameof(stations));
        Stations = stations;
        TicketPrice = ticketPrice < 1 ? 1 : ticketPrice;
        RideSeconds = rideSeconds <= 0 ? 2f : rideSeconds;
        _byId = new Dictionary<string, StationDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in stations)
            _byId[s.Id] = s;

        _trains = new Dictionary<string, TrainDef>(StringComparer.OrdinalIgnoreCase)
        {
            [TrainDef.Local.Id] = TrainDef.Local
        };
        foreach (var t in trains ?? Array.Empty<TrainDef>())
            _trains[t.Id] = t;

        _lines = new Dictionary<string, TrainLine>(StringComparer.OrdinalIgnoreCase)
        {
            [TrainLine.Local.Id] = TrainLine.Local
        };
        foreach (var l in lines ?? Array.Empty<TrainLine>())
            _lines[l.Id] = l;
    }

    public bool TryGet(string id, out StationDef station) => _byId.TryGetValue(id, out station!);

    public StationDef? FindAdjacent(string mapId, int tileX, int tileY)
    {
        foreach (var s in Stations)
        {
            if (!string.Equals(s.MapId, mapId, StringComparison.OrdinalIgnoreCase))
                continue;
            if (s.IsAdjacentTo(tileX, tileY))
                return s;
        }

        return null;
    }

    /// <summary>
    /// Every other station that shares a line with <paramref name="fromId"/>, in catalog order.
    /// With <paramref name="lineOpen"/> and <paramref name="stationOpen"/>, only open lines and destinations count (story gating).
    /// </summary>
    public IReadOnlyList<StationDef> DestinationsFrom(
        string fromId,
        Func<TrainLine, bool>? lineOpen = null,
        Func<StationDef, bool>? stationOpen = null)
    {
        if (!TryGet(fromId, out var from))
            return Array.Empty<StationDef>();
        return Stations
            .Where(s => !string.Equals(s.Id, from.Id, StringComparison.OrdinalIgnoreCase) &&
                        (stationOpen is null || stationOpen(s)) &&
                        LineBetween(from, s, lineOpen) is not null)
            .ToList();
    }

    /// <summary>The first line (in the origin's order) that calls at both stations and is open, or null.</summary>
    public TrainLine? LineBetween(StationDef from, StationDef to, Func<TrainLine, bool>? lineOpen = null)
    {
        foreach (var id in from.Lines)
        {
            if (!to.Serves(id))
                continue;
            var line = _lines.TryGetValue(id, out var known) ? known : new TrainLine(id, id, TrainDef.Local.Id);
            if (lineOpen is null || lineOpen(line))
                return line;
        }

        return null;
    }

    /// <summary>Ticket price between two connected stations (the line's fare or the default).</summary>
    public int FareBetween(StationDef from, StationDef to) =>
        LineBetween(from, to)?.Fare ?? TicketPrice;

    /// <summary>The consist that runs between two stations (the local train when unknown).</summary>
    public TrainDef TrainBetween(StationDef from, StationDef to)
    {
        var line = LineBetween(from, to);
        return line is not null && _trains.TryGetValue(line.TrainId, out var train) ? train : TrainDef.Local;
    }

    public static StationCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Stations not found: {path}", path);

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<RootDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("stations.json null.");

        if (dto.Stations is null || dto.Stations.Count < 2)
            throw new InvalidDataException("stations.json needs at least 2 stations.");

        var list = new List<StationDef>(dto.Stations.Count);
        for (var i = 0; i < dto.Stations.Count; i++)
        {
            var d = dto.Stations[i];
            if (d.Name is null)
                throw new InvalidDataException($"Station '{d.Id}' missing name.");
            list.Add(new StationDef(
                d.Id,
                d.Name.Ru ?? "",
                d.Name.En ?? "",
                d.Map ?? "town_center",
                d.TileX,
                d.TileY,
                d.SpawnX,
                d.SpawnY,
                d.CutsceneMap,
                d.PlatformX,
                d.RailY,
                d.ArriveMap,
                d.ArriveX,
                d.ArriveY,
                d.LineOrder ?? i,
                d.Lines,
                d.Requires is { } req ? StoryCondition.Parse(req, $"station '{d.Id}'") : null));
        }

        var trains = (dto.Trains ?? new List<TrainDto>()).Select(t => new TrainDef(
            t.Id,
            t.Name ?? t.Id,
            t.LocoEast ?? TrainDef.Local.LocoEastSprite,
            t.LocoWest ?? TrainDef.Local.LocoWestSprite,
            t.Coach ?? TrainDef.Local.CoachSprite,
            t.Coaches ?? TrainDef.Local.CoachCount,
            t.LocoWidth ?? TrainDef.Local.LocoWidthPx,
            t.CoachWidth ?? TrainDef.Local.CoachWidthPx,
            t.SmokeX ?? TrainDef.Local.SmokeOffsetX,
            t.SmokeY ?? TrainDef.Local.SmokeOffsetY,
            t.HornPitch ?? 0f)).ToList();

        var lines = (dto.Lines ?? new List<LineDto>())
            .Select(l => new TrainLine(l.Id, l.Name ?? l.Id, l.Train ?? TrainDef.Local.Id, l.Fare,
                l.Requires is { } req ? StoryCondition.Parse(req, $"line '{l.Id}'") : null))
            .ToList();

        foreach (var line in lines)
        {
            if (!trains.Any(t => string.Equals(t.Id, line.TrainId, StringComparison.OrdinalIgnoreCase)) &&
                !string.Equals(line.TrainId, TrainDef.Local.Id, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Line '{line.Id}' runs unknown train '{line.TrainId}'.");
        }

        return new StationCatalog(
            list,
            dto.TicketPrice <= 0 ? 15 : dto.TicketPrice,
            dto.RideSeconds <= 0 ? 2.5f : dto.RideSeconds,
            lines,
            trains);
    }

    private sealed class RootDto
    {
        public int TicketPrice { get; set; }
        public float RideSeconds { get; set; }
        public List<TrainDto>? Trains { get; set; }
        public List<LineDto>? Lines { get; set; }
        public List<StationDto>? Stations { get; set; }
    }

    private sealed class TrainDto
    {
        public string Id { get; set; } = "";
        public string? Name { get; set; }
        public string? LocoEast { get; set; }
        public string? LocoWest { get; set; }
        public string? Coach { get; set; }
        public int? Coaches { get; set; }
        public int? LocoWidth { get; set; }
        public int? CoachWidth { get; set; }
        public float? SmokeX { get; set; }
        public float? SmokeY { get; set; }
        public float? HornPitch { get; set; }
    }

    private sealed class LineDto
    {
        public string Id { get; set; } = "";
        public string? Name { get; set; }
        public string? Train { get; set; }
        public int? Fare { get; set; }
        public JsonElement? Requires { get; set; }
    }

    private sealed class StationDto
    {
        public string Id { get; set; } = "";
        public NameDto? Name { get; set; }
        public string? Map { get; set; }
        public int TileX { get; set; }
        public int TileY { get; set; }
        public int SpawnX { get; set; }
        public int SpawnY { get; set; }
        public string? CutsceneMap { get; set; }
        public float? PlatformX { get; set; }
        public float? RailY { get; set; }
        public string? ArriveMap { get; set; }
        public int? ArriveX { get; set; }
        public int? ArriveY { get; set; }
        public int? LineOrder { get; set; }
        public List<string>? Lines { get; set; }
        public JsonElement? Requires { get; set; }
    }

    private sealed class NameDto
    {
        public string? Ru { get; set; }
        public string? En { get; set; }
    }
}
