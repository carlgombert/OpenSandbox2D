using System.Text.Json;
using OpenSandbox2D.Casino;

namespace OpenSandbox2D.Factory;

/// <summary>A plan-fulfilment tier on the end-of-shift ledger.</summary>
public sealed record FactoryMedal(string Id, string En, int MinPlan, int Bonus);

/// <summary>Sorting-line job: tuning, rule pool, belt items and labels (content/data/factory.json).</summary>
public sealed class FactoryConfig
{
    public IReadOnlyList<string> Maps { get; init; } = Array.Empty<string>();
    public string StationProp { get; init; } = "switch_console";

    public float ShiftSeconds { get; init; } = 75f;
    /// <summary>Belt speed in pixels per second at the start and end of a shift.</summary>
    public float SpeedStart { get; init; } = 42f;
    public float SpeedEnd { get; init; } = 95f;
    /// <summary>Seconds between items at the start and end of a shift.</summary>
    public float SpawnStart { get; init; } = 1.7f;
    public float SpawnEnd { get; init; } = 0.75f;
    /// <summary>Distance from the hopper to the diverter, in pixels.</summary>
    public float BeltLength { get; init; } = 220f;
    /// <summary>Items never spawn closer than this to the previous one.</summary>
    public float MinGap { get; init; } = 34f;
    public int OpeningRules { get; init; } = 2;
    /// <summary>Shift fractions (0..1) at which an amendment arrives.</summary>
    public IReadOnlyList<float> Amendments { get; init; } = new[] { 0.33f, 0.66f };
    public float AmendmentPause { get; init; } = 3f;
    public int MaxStrikes { get; init; } = 5;
    /// <summary>Chance a spawned item is one the memo rules talk about.</summary>
    public float FocusChance { get; init; } = 0.55f;

    public int PayPerItem { get; init; } = 2;
    /// <summary>Correct sorts in a row per multiplier step.</summary>
    public int StreakStep { get; init; } = 5;
    public int MaxMultiplier { get; init; } = 4;
    public int Fine { get; init; } = 3;
    /// <summary>Correct sorts that make 100% of plan.</summary>
    public int Plan { get; init; } = 40;

    public IReadOnlyList<FactoryMedal> Medals { get; init; } = Array.Empty<FactoryMedal>();
    public IReadOnlyList<SortRule> Standing { get; init; } = Array.Empty<SortRule>();
    public IReadOnlyList<SortRule> Rules { get; init; } = Array.Empty<SortRule>();
    public IReadOnlyList<SortItemDef> Items { get; init; } = Array.Empty<SortItemDef>();
    public IReadOnlyList<string> MemoSubjects { get; init; } = Array.Empty<string>();
    public CasinoText Text { get; init; } = new(new Dictionary<string, string>());

    public bool OffersJob(string mapId) =>
        Maps.Any(m => string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Highest medal reached at <paramref name="planPercent"/>; null below every tier.</summary>
    public FactoryMedal? MedalFor(int planPercent) =>
        Medals.Where(m => planPercent >= m.MinPlan).OrderByDescending(m => m.MinPlan).FirstOrDefault();

    public static FactoryConfig LoadFromFile(string path) =>
        Parse(File.ReadAllText(path), Path.GetFileName(path));

    public static FactoryConfig Parse(string json, string source = "factory.json")
    {
        var dto = JsonSerializer.Deserialize<Dto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException($"{source}: empty.");

        var shift = dto.Shift ?? new ShiftDto();
        var pay = dto.Pay ?? new PayDto();
        var standing = (dto.Standing ?? new()).Select(r => ToRule(r, source)).ToList();
        if (standing.Count == 0 || standing[^1].Tags.Count != 0)
            throw new InvalidDataException($"{source}: standing orders must end with a rule that has no tags.");

        var items = (dto.Items ?? new()).Select(i => ToItem(i, source)).ToList();
        if (items.Count == 0)
            throw new InvalidDataException($"{source}: needs at least one item.");

        var config = new FactoryConfig
        {
            Maps = dto.Maps ?? new List<string>(),
            StationProp = string.IsNullOrWhiteSpace(dto.StationProp) ? "switch_console" : dto.StationProp!,
            ShiftSeconds = shift.Seconds,
            SpeedStart = shift.SpeedStart,
            SpeedEnd = shift.SpeedEnd,
            SpawnStart = shift.SpawnStart,
            SpawnEnd = shift.SpawnEnd,
            BeltLength = shift.BeltLength,
            MinGap = shift.MinGap,
            OpeningRules = shift.OpeningRules,
            Amendments = (shift.Amendments ?? new List<float> { 0.33f, 0.66f }).OrderBy(a => a).ToList(),
            AmendmentPause = shift.AmendmentPause,
            MaxStrikes = Math.Max(1, shift.MaxStrikes),
            FocusChance = Math.Clamp(shift.FocusChance, 0f, 1f),
            PayPerItem = pay.PerItem,
            StreakStep = Math.Max(1, pay.StreakStep),
            MaxMultiplier = Math.Max(1, pay.MaxMultiplier),
            Fine = Math.Max(0, pay.Fine),
            Plan = Math.Max(1, pay.Plan),
            Medals = (dto.Medals ?? new()).Select(m => new FactoryMedal(
                Require(m.Id, source, "medal id"),
                Require(m.En, source, $"medal {m.Id} en"),
                m.MinPlan,
                Math.Max(0, m.Bonus))).ToList(),
            Standing = standing,
            Rules = (dto.Rules ?? new()).Select(r => ToRule(r, source)).ToList(),
            Items = items,
            MemoSubjects = dto.MemoSubjects ?? new List<string>(),
            Text = CasinoText.Parse(json, source)
        };

        if (config.ShiftSeconds <= 0f || config.SpeedStart <= 0f || config.SpeedEnd <= 0f ||
            config.SpawnStart <= 0f || config.SpawnEnd <= 0f || config.BeltLength <= 0f)
            throw new InvalidDataException($"{source}: shift timings and speeds must be positive.");
        return config;
    }

    private static SortRule ToRule(RuleDto r, string source) =>
        new(
            Require(r.Id, source, "rule id"),
            Require(r.En, source, $"rule {r.Id} en"),
            r.Tags ?? new List<string>(),
            SortBins.Parse(r.Bin, $"{source} rule {r.Id}"));

    private static SortItemDef ToItem(ItemDto i, string source)
    {
        var id = Require(i.Id, source, "item id");
        var frames = i.Frames is { Count: > 0 } ? i.Frames : new List<string> { Require(i.Sprite, source, $"item {id} sprite") };
        return new SortItemDef(id, Require(i.En, source, $"item {id} en"), frames, i.Tags ?? new List<string>(), Math.Max(1, i.Weight));
    }

    private static string Require(string? value, string source, string what) =>
        string.IsNullOrWhiteSpace(value) ? throw new InvalidDataException($"{source}: missing {what}.") : value!;

    private sealed class Dto
    {
        public List<string>? Maps { get; set; }
        public string? StationProp { get; set; }
        public ShiftDto? Shift { get; set; }
        public PayDto? Pay { get; set; }
        public List<MedalDto>? Medals { get; set; }
        public List<RuleDto>? Standing { get; set; }
        public List<RuleDto>? Rules { get; set; }
        public List<ItemDto>? Items { get; set; }
        public List<string>? MemoSubjects { get; set; }
    }

    private sealed class ShiftDto
    {
        public float Seconds { get; set; } = 75f;
        public float SpeedStart { get; set; } = 42f;
        public float SpeedEnd { get; set; } = 95f;
        public float SpawnStart { get; set; } = 1.7f;
        public float SpawnEnd { get; set; } = 0.75f;
        public float BeltLength { get; set; } = 220f;
        public float MinGap { get; set; } = 34f;
        public int OpeningRules { get; set; } = 2;
        public List<float>? Amendments { get; set; }
        public float AmendmentPause { get; set; } = 3f;
        public int MaxStrikes { get; set; } = 5;
        public float FocusChance { get; set; } = 0.55f;
    }

    private sealed class PayDto
    {
        public int PerItem { get; set; } = 2;
        public int StreakStep { get; set; } = 5;
        public int MaxMultiplier { get; set; } = 4;
        public int Fine { get; set; } = 3;
        public int Plan { get; set; } = 40;
    }

    private sealed class MedalDto
    {
        public string? Id { get; set; }
        public string? En { get; set; }
        public int MinPlan { get; set; }
        public int Bonus { get; set; }
    }

    private sealed class RuleDto
    {
        public string? Id { get; set; }
        public string? En { get; set; }
        public List<string>? Tags { get; set; }
        public string? Bin { get; set; }
    }

    private sealed class ItemDto
    {
        public string? Id { get; set; }
        public string? En { get; set; }
        public string? Sprite { get; set; }
        public List<string>? Frames { get; set; }
        public List<string>? Tags { get; set; }
        public int Weight { get; set; } = 1;
    }
}
