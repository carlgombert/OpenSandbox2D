using System.Text.Json;

namespace FreeTown.Travel;

public sealed class StationCatalog
{
    private readonly Dictionary<string, StationDef> _byId;

    public int TicketPrice { get; }
    public float RideSeconds { get; }
    public IReadOnlyList<StationDef> Stations { get; }

    public StationCatalog(
        IReadOnlyList<StationDef> stations,
        int ticketPrice,
        float rideSeconds)
    {
        if (stations.Count < 2)
            throw new ArgumentException("Need at least 2 stations.", nameof(stations));
        Stations = stations;
        TicketPrice = ticketPrice < 1 ? 1 : ticketPrice;
        RideSeconds = rideSeconds <= 0 ? 2f : rideSeconds;
        _byId = new Dictionary<string, StationDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in stations)
            _byId[s.Id] = s;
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

    public IReadOnlyList<StationDef> DestinationsFrom(string fromId) =>
        Stations.Where(s => !string.Equals(s.Id, fromId, StringComparison.OrdinalIgnoreCase)).ToList();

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
                d.LineOrder ?? i));
        }

        return new StationCatalog(
            list,
            dto.TicketPrice <= 0 ? 15 : dto.TicketPrice,
            dto.RideSeconds <= 0 ? 2.5f : dto.RideSeconds);
    }

    private sealed class RootDto
    {
        public int TicketPrice { get; set; }
        public float RideSeconds { get; set; }
        public List<StationDto>? Stations { get; set; }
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
    }

    private sealed class NameDto
    {
        public string? Ru { get; set; }
        public string? En { get; set; }
    }
}
