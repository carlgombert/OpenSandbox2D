using System.Text.Json;
using FreeTown.Combat;
using FreeTown.NpcAi;

namespace FreeTown.Entities;

public static class NpcCatalog
{
    public const int DefaultTileSize = 16;

    public static IReadOnlyList<Npc> LoadFromFile(string path, int tileSize = DefaultTileSize)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"NPC data not found: {path}", path);

        var json = File.ReadAllText(path);
        var dtos = JsonSerializer.Deserialize<List<NpcDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("npcs.json deserialized to null.");

        var list = new List<Npc>();
        foreach (var d in dtos)
        {
            if (string.IsNullOrWhiteSpace(d.Id))
                throw new InvalidDataException("NPC id is required.");
            if (d.Name is null || string.IsNullOrWhiteSpace(d.Name.Ru) || string.IsNullOrWhiteSpace(d.Name.En))
                throw new InvalidDataException($"NPC {d.Id}: name.ru and name.en required.");

            var places = ParsePlaces(d.Id, d.Places);
            var schedule = ParseSchedule(d.Id, d.Schedule);
            var tier = NpcTierParser.Parse(d.Tier);
            if (string.Equals(d.Tier, "background", StringComparison.OrdinalIgnoreCase))
                tier = NpcTier.Background;

            list.Add(new Npc(
                d.Id,
                d.Name.Ru,
                d.Name.En,
                d.Map ?? "",
                d.X,
                d.Y,
                tileSize,
                d.Dialogue ?? "",
                string.IsNullOrWhiteSpace(d.Color) ? "pink" : d.Color,
                PanicKindParser.Parse(d.Panic),
                isBackground: tier == NpcTier.Background,
                spriteId: d.Sprite,
                portraitStem: d.Portrait,
                tier: tier,
                places: places,
                schedule: schedule));
        }

        return list;
    }

    public static List<Npc> SpawnStressCrowd(
        TileMapLike map,
        IReadOnlyList<Npc> existing,
        int targetCount,
        int tileSize = DefaultTileSize)
    {
        var result = existing.Where(n => n.MapId == map.Id).ToList();
        if (result.Count >= targetCount)
            return result;

        var occupied = new HashSet<(int x, int y)>();
        foreach (var n in result)
            occupied.Add((n.TileX(tileSize), n.TileY(tileSize)));

        occupied.Add((map.SpawnX, map.SpawnY));
        var walkable = new List<(int x, int y)>();
        for (var y = 1; y < map.Height - 1; y++)
        {
            for (var x = 1; x < map.Width - 1; x++)
            {
                if (map.IsBlocked(x, y) || occupied.Contains((x, y)))
                    continue;
                walkable.Add((x, y));
            }
        }

        var rng = new Random(42);
        var panics = new[] { PanicKind.Flee, PanicKind.Fight, PanicKind.Ignore, PanicKind.Flee };
        var colors = new[] { "fog", "slate", "moss", "sky", "teal" };
        var sprites = new[] { "civilian_a", "civilian_b", "civilian_c" };
        var i = 0;
        while (result.Count < targetCount && walkable.Count > 0)
        {
            var idx = rng.Next(walkable.Count);
            var (x, y) = walkable[idx];
            walkable.RemoveAt(idx);
            var place = new NpcPlace(map.Id, x, y);
            var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase)
            {
                ["home"] = place
            };
            var schedule = new List<ScheduleBlock>
            {
                new(0, 24, "home", NpcActivity.Wander)
            };
            result.Add(new Npc(
                $"crowd_{i}",
                "Житель",
                "Local",
                map.Id,
                x,
                y,
                tileSize,
                dialogueId: "",
                colorKey: colors[i % colors.Length],
                panic: panics[i % panics.Length],
                isBackground: true,
                maxHealth: 2,
                spriteId: sprites[i % sprites.Length],
                tier: NpcTier.Background,
                places: places,
                schedule: schedule));
            i++;
        }

        return result;
    }

    private static Dictionary<string, NpcPlace> ParsePlaces(string npcId, Dictionary<string, PlaceDto>? raw)
    {
        var places = new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase);
        if (raw is null)
            return places;

        foreach (var (key, dto) in raw)
        {
            if (string.IsNullOrWhiteSpace(dto.Map))
                throw new InvalidDataException($"NPC {npcId} place '{key}' missing map.");
            places[key] = new NpcPlace(dto.Map, dto.X, dto.Y);
        }

        return places;
    }

    private static List<ScheduleBlock> ParseSchedule(string npcId, List<ScheduleDto>? raw)
    {
        var list = new List<ScheduleBlock>();
        if (raw is null)
            return list;

        foreach (var d in raw)
        {
            if (string.IsNullOrWhiteSpace(d.Place))
                throw new InvalidDataException($"NPC {npcId} schedule entry missing place.");
            list.Add(new ScheduleBlock(d.From, d.To, d.Place, NpcActivityParser.Parse(d.Do)));
        }

        return list;
    }

    private sealed class NpcDto
    {
        public string Id { get; set; } = "";
        public NameDto? Name { get; set; }
        public string? Map { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public string? Dialogue { get; set; }
        public string? Color { get; set; }
        public string? Panic { get; set; }
        public string? Sprite { get; set; }
        public string? Portrait { get; set; }
        public string? Tier { get; set; }
        public Dictionary<string, PlaceDto>? Places { get; set; }
        public List<ScheduleDto>? Schedule { get; set; }
    }

    private sealed class PlaceDto
    {
        public string? Map { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    private sealed class ScheduleDto
    {
        public float From { get; set; }
        public float To { get; set; }
        public string? Place { get; set; }
        public string? Do { get; set; }
    }

    private sealed class NameDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }
}

/// <summary>Minimal map surface for stress spawning without MonoGame coupling in catalog helpers.</summary>
public interface TileMapLike
{
    string Id { get; }
    int Width { get; }
    int Height { get; }
    int SpawnX { get; }
    int SpawnY { get; }
    bool IsBlocked(int tx, int ty);
}
