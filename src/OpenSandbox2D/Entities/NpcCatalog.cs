using System.Text.Json;
using OpenSandbox2D.Combat;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.Entities;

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
            if (d.Name is null || string.IsNullOrWhiteSpace(d.Name.En))
                throw new InvalidDataException($"NPC {d.Id}: name.en required.");

            var places = ParsePlaces(d.Id, d.Places);
            var schedule = ParseSchedule(d.Id, d.Schedule);
            var tier = NpcTierParser.Parse(d.Tier);
            if (string.Equals(d.Tier, "background", StringComparison.OrdinalIgnoreCase))
                tier = NpcTier.Background;

            var panic = PanicKindParser.Parse(d.Panic);
            var perception = ParsePerception(d.Perception, tier, panic);
            var combat = ParseCombat(d.Combat, panic, d.Id);

            var maxHp = d.MaxHealth.HasValue && d.MaxHealth.Value > 0
                ? d.MaxHealth.Value
                : (panic == PanicKind.Fight ? 85 : Npc.DefaultMaxHealth);
            var armor = d.Armor.HasValue ? Math.Clamp(d.Armor.Value, 0f, 0.75f) : 0f;

            list.Add(new Npc(
                d.Id,
                d.Name.Ru ?? "",
                d.Name.En,
                d.Map ?? "",
                d.X,
                d.Y,
                tileSize,
                d.Dialogue ?? "",
                string.IsNullOrWhiteSpace(d.Color) ? "pink" : d.Color,
                panic,
                isBackground: tier == NpcTier.Background,
                maxHealth: maxHp,
                spriteId: d.Sprite,
                portraitStem: d.Portrait,
                tier: tier,
                places: places,
                schedule: schedule,
                perceptionConfig: perception,
                combatConfig: combat)
            {
                Armor = armor
            });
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
                "",
                "Local",
                map.Id,
                x,
                y,
                tileSize,
                dialogueId: "",
                colorKey: colors[i % colors.Length],
                panic: panics[i % panics.Length],
                isBackground: true,
                maxHealth: 50,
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
            places[key] = new NpcPlace(dto.Map, dto.X, dto.Y, ParseFacing(dto.Facing));
        }

        return places;
    }

    private static List<ScheduleBlock> ParseSchedule(string npcId, List<ScheduleDto>? raw)
    {
        var list = new List<ScheduleBlock>();
        if (raw is null)
            return list;

        for (var i = 0; i < raw.Count; i++)
        {
            var d = raw[i];
            if (string.IsNullOrWhiteSpace(d.Place))
                throw new InvalidDataException($"NPC {npcId} schedule entry missing place.");
            StoryCondition? when = d.When is { ValueKind: JsonValueKind.Object } el
                ? StoryCondition.Parse(el, $"npcs.json:{npcId}.schedule[{i}].when")
                : null;
            list.Add(new ScheduleBlock(
                d.From,
                d.To,
                d.Place,
                NpcActivityParser.Parse(d.Do),
                when: when,
                facing: ParseFacing(d.Facing),
                priority: d.Priority,
                patrolPlaces: d.PatrolPlaces));
        }

        return list;
    }

    private static PerceptionProfile? ParsePerception(PerceptionDto? dto, NpcTier tier, PanicKind panic)
    {
        if (dto is null)
            return null;
        var def = PerceptionProfile.DefaultFor(tier, panic);
        return new PerceptionProfile
        {
            SightRange = dto.SightRange ?? def.SightRange,
            SightFovDegrees = dto.SightFovDeg ?? def.SightFovDegrees,
            PeripheralRange = dto.PeripheralRange ?? def.PeripheralRange,
            HearingScale = dto.HearingScale ?? def.HearingScale,
            AimReactRange = dto.AimReactRange ?? def.AimReactRange,
            AimConeDegrees = dto.AimConeDeg ?? def.AimConeDegrees
        };
    }

    private static CombatProfile? ParseCombat(CombatDto? dto, PanicKind panic, string npcId)
    {
        if (dto is null)
            return null;
        var def = CombatProfile.DefaultFor(panic, npcId);
        return new CombatProfile
        {
            Style = string.IsNullOrWhiteSpace(dto.Style) ? def.Style : CombatProfile.ParseStyle(dto.Style, panic),
            WeaponId = string.IsNullOrWhiteSpace(dto.Weapon) ? def.WeaponId : dto.Weapon.Trim(),
            PreferredRangeMin = dto.PreferredRangeMin ?? def.PreferredRangeMin,
            PreferredRangeMax = dto.PreferredRangeMax ?? def.PreferredRangeMax,
            TelegraphSeconds = dto.TelegraphSeconds ?? def.TelegraphSeconds,
            FireInterval = dto.FireInterval ?? def.FireInterval,
            BurstMagSize = dto.BurstMagSize ?? def.BurstMagSize,
            ReloadSeconds = dto.ReloadSeconds ?? def.ReloadSeconds,
            FleeHealthRatio = dto.FleeHealthRatio ?? def.FleeHealthRatio,
            FleeThroughDoors = dto.FleeThroughDoors ?? def.FleeThroughDoors
        };
    }

    private static Facing? ParseFacing(string? raw) => (raw ?? "").Trim().ToLowerInvariant() switch
    {
        "north" or "up" => Facing.North,
        "south" or "down" => Facing.South,
        "east" or "right" => Facing.East,
        "west" or "left" => Facing.West,
        _ => null
    };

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
        public int? MaxHealth { get; set; }
        public float? Armor { get; set; }
        public Dictionary<string, PlaceDto>? Places { get; set; }
        public List<ScheduleDto>? Schedule { get; set; }
        public PerceptionDto? Perception { get; set; }
        public CombatDto? Combat { get; set; }
    }

    private sealed class PlaceDto
    {
        public string? Map { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public string? Facing { get; set; }
    }

    private sealed class ScheduleDto
    {
        public float From { get; set; }
        public float To { get; set; }
        public string? Place { get; set; }
        public string? Do { get; set; }
        public JsonElement? When { get; set; }
        public string? Facing { get; set; }
        public int Priority { get; set; }
        public List<string>? PatrolPlaces { get; set; }
    }

    private sealed class PerceptionDto
    {
        public float? SightRange { get; set; }
        public float? SightFovDeg { get; set; }
        public float? PeripheralRange { get; set; }
        public float? HearingScale { get; set; }
        public float? AimReactRange { get; set; }
        public float? AimConeDeg { get; set; }
    }

    private sealed class CombatDto
    {
        public string? Style { get; set; }
        public string? Weapon { get; set; }
        public float? PreferredRangeMin { get; set; }
        public float? PreferredRangeMax { get; set; }
        public float? TelegraphSeconds { get; set; }
        public float? FireInterval { get; set; }
        public int? BurstMagSize { get; set; }
        public float? ReloadSeconds { get; set; }
        public float? FleeHealthRatio { get; set; }
        public bool? FleeThroughDoors { get; set; }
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
