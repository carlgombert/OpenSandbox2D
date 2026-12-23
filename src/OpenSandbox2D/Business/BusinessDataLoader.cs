using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Business;

/// <summary>Loads <see cref="BusinessConfig"/> from content/data/business/*.json. Pure C#.</summary>
public static class BusinessDataLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private static readonly BusinessBrand DefaultBrand = new("navy", "brass", "cream");

    public static BusinessConfig LoadFromDirectory(string dir)
    {
        if (!Directory.Exists(dir))
            return new BusinessConfig();

        var companies = ReadOptionalList<CompanyDto>(Path.Combine(dir, "companies.json"))
            .Select(ToCompany)
            .ToList();

        var upgradeDtos = ReadOptionalList<UpgradeDto>(Path.Combine(dir, "upgrades.json"));
        var perTicker = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var upgrades = new List<BusinessUpgradeDef>();
        foreach (var u in upgradeDtos)
        {
            var ticker = u.Ticker.Trim().ToUpperInvariant();
            var index = perTicker.TryGetValue(ticker, out var n) ? n : 0;
            perTicker[ticker] = index + 1;
            upgrades.Add(new BusinessUpgradeDef(
                u.Id.Trim(),
                ticker,
                u.NameEn.Trim(),
                u.DescriptionEn?.Trim() ?? "",
                Math.Max(50, u.Cost),
                // Without an explicit requirement, a company's projects open one per star.
                Math.Clamp(u.MinStars ?? index + 1, 1, BusinessStars.MaxStars),
                (u.WorldProps ?? new List<WorldPropDto>())
                    .Select(p => new BusinessWorldProp(
                        p.MapId.Trim(), p.X, p.Y, p.PropId.Trim(), p.Solid ?? true,
                        string.IsNullOrWhiteSpace(p.SwapTarget) ? null : p.SwapTarget.Trim()))
                    .ToList()));
        }

        var memos = ReadOptionalList<MemoDto>(Path.Combine(dir, "memos.json"))
            .Select(m => new BusinessMemoDef(
                m.Id.Trim(),
                string.IsNullOrWhiteSpace(m.Ticker) ? null : m.Ticker.Trim().ToUpperInvariant(),
                string.IsNullOrWhiteSpace(m.SectorId) ? null : m.SectorId.Trim().ToLowerInvariant(),
                string.IsNullOrWhiteSpace(m.SenderNameEn) ? "The manager" : m.SenderNameEn.Trim(),
                m.TitleEn.Trim(),
                m.BodyEn.Trim(),
                (m.Choices ?? new List<MemoChoiceDto>()).Select(ToChoice).ToList()))
            .ToList();

        var jobs = ReadOptionalList<JobDto>(Path.Combine(dir, "jobs.json"))
            .Select(j => new BusinessJobDef(
                j.Id.Trim(),
                j.Ticker.Trim().ToUpperInvariant(),
                j.Mission.Trim(),
                j.Kind,
                j.TitleEn.Trim(),
                j.PitchEn?.Trim() ?? "",
                j.WhereEn?.Trim() ?? "",
                Math.Max(0, j.Pay),
                Math.Max(1, j.Buzz),
                Math.Clamp(j.MinStars <= 0 ? 1 : j.MinStars, 1, BusinessStars.MaxStars),
                string.IsNullOrWhiteSpace(j.Icon) ? "ui_coin" : j.Icon.Trim()))
            .ToList();

        var moments = ReadOptionalList<MomentDto>(Path.Combine(dir, "moments.json"))
            .Select(m => new BusinessMomentDef(
                m.Id.Trim(),
                m.TextEn.Trim(),
                Math.Max(0, m.Buzz),
                Math.Max(0, m.Cash),
                (IReadOnlyList<string>)(m.Sectors ?? new List<string>())))
            .ToList();

        return new BusinessConfig
        {
            Companies = companies,
            Upgrades = upgrades,
            Memos = memos,
            Jobs = jobs,
            Moments = moments
        };
    }

    private static BusinessCompanyDef ToCompany(CompanyDto c) => new(
        c.Ticker.Trim().ToUpperInvariant(),
        c.OfficeMapId?.Trim() ?? "office_holdings",
        string.IsNullOrWhiteSpace(c.SourceMapId) ? null : c.SourceMapId.Trim(),
        c.DoorTileX,
        c.DoorTileY,
        c.OfficeSpawnX > 0 ? c.OfficeSpawnX : 7,
        c.OfficeSpawnY > 0 ? c.OfficeSpawnY : 8,
        c.ReturnSpawnX,
        c.ReturnSpawnY,
        string.IsNullOrWhiteSpace(c.SecondarySourceMapId) ? null : c.SecondarySourceMapId.Trim(),
        c.SecondaryDoorX,
        c.SecondaryDoorY,
        c.SecondaryReturnX,
        c.SecondaryReturnY,
        string.IsNullOrWhiteSpace(c.ManagerNpcId) ? null : c.ManagerNpcId.Trim(),
        string.IsNullOrWhiteSpace(c.ManagerNameEn) ? "Site Manager" : c.ManagerNameEn.Trim(),
        string.IsNullOrWhiteSpace(c.ManagerPortrait) ? null : c.ManagerPortrait.Trim(),
        string.IsNullOrWhiteSpace(c.ManagerTraitTitleEn) ? "Steady Hand" : c.ManagerTraitTitleEn.Trim(),
        c.ManagerTraitDescEn?.Trim() ?? "Keeps the place running.",
        // Old files carry three bonuses; the manager now adds one modest profit bonus.
        Math.Clamp(c.ManagerProfitBonus ?? (c.ManagerMarginBonus + c.ManagerDemandBonus + c.ManagerSatisfactionBonus) / 100.0, 0.0, 0.15),
        c.OwnerPerkSummaryEn?.Trim() ?? "",
        string.IsNullOrWhiteSpace(c.Venue) ? "shop" : c.Venue.Trim().ToLowerInvariant(),
        c.Brand is { } b
            ? new BusinessBrand(b.Primary ?? DefaultBrand.Primary, b.Accent ?? DefaultBrand.Accent, b.Paper ?? DefaultBrand.Paper)
            : DefaultBrand,
        (c.Products ?? new List<ProductDto>())
            .Where(p => !string.IsNullOrWhiteSpace(p.NameEn))
            .Select(p => new BusinessProductDef(p.NameEn!.Trim(), string.IsNullOrWhiteSpace(p.Icon) ? "glyph:box" : p.Icon.Trim()))
            .ToList(),
        c.IsRegional);

    private static BusinessMemoChoiceDef ToChoice(MemoChoiceDto ch)
    {
        // Older memo files score choices on four pillars; turn the good side of that into buzz.
        var legacy = Math.Max(0, ch.DemandDelta) + Math.Max(0, ch.MarginDelta) +
                     Math.Max(0, ch.SatisfactionDelta) + Math.Max(0, ch.MoraleDelta);
        var buzz = ch.Buzz ?? (int)Math.Clamp(Math.Round(8 + legacy / 3.0), 5, 25);
        return new BusinessMemoChoiceDef(
            ch.Id.Trim(),
            ch.LabelEn.Trim(),
            ch.OutcomeEn?.Trim() ?? "",
            Math.Max(0, ch.Cost),
            Math.Max(0, ch.MinPrestige),
            Math.Max(1, buzz),
            string.IsNullOrWhiteSpace(ch.HeadlineEn) ? null : ch.HeadlineEn.Trim(),
            string.IsNullOrWhiteSpace(ch.SynergyTicker) ? null : ch.SynergyTicker.Trim().ToUpperInvariant());
    }

    private static List<T> ReadOptionalList<T>(string path)
    {
        if (!File.Exists(path))
            return new List<T>();
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<List<T>>(json, Options) ?? new List<T>();
    }

    private sealed class BrandDto
    {
        public string? Primary { get; set; }
        public string? Accent { get; set; }
        public string? Paper { get; set; }
    }

    private sealed class ProductDto
    {
        public string? NameEn { get; set; }
        public string? Icon { get; set; }
    }

    private sealed class CompanyDto
    {
        public string Ticker { get; set; } = "";
        public string? OfficeMapId { get; set; }
        public string? SourceMapId { get; set; }
        public int DoorTileX { get; set; }
        public int DoorTileY { get; set; }
        public int OfficeSpawnX { get; set; }
        public int OfficeSpawnY { get; set; }
        public int ReturnSpawnX { get; set; }
        public int ReturnSpawnY { get; set; }
        public string? SecondarySourceMapId { get; set; }
        public int SecondaryDoorX { get; set; }
        public int SecondaryDoorY { get; set; }
        public int SecondaryReturnX { get; set; }
        public int SecondaryReturnY { get; set; }
        public string? ManagerNpcId { get; set; }
        public string? ManagerNameEn { get; set; }
        public string? ManagerPortrait { get; set; }
        public string? ManagerTraitTitleEn { get; set; }
        public string? ManagerTraitDescEn { get; set; }
        public double? ManagerProfitBonus { get; set; }
        public double ManagerMarginBonus { get; set; }
        public double ManagerDemandBonus { get; set; }
        public double ManagerSatisfactionBonus { get; set; }
        public string? OwnerPerkSummaryEn { get; set; }
        public string? Venue { get; set; }
        public BrandDto? Brand { get; set; }
        public List<ProductDto>? Products { get; set; }
        public bool IsRegional { get; set; }
    }

    private sealed class WorldPropDto
    {
        public string MapId { get; set; } = "";
        public float X { get; set; }
        public float Y { get; set; }
        public string PropId { get; set; } = "";
        public bool? Solid { get; set; }
        public string? SwapTarget { get; set; }
    }

    private sealed class UpgradeDto
    {
        public string Id { get; set; } = "";
        public string Ticker { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string? DescriptionEn { get; set; }
        public int Cost { get; set; }
        public int? MinStars { get; set; }
        public List<WorldPropDto>? WorldProps { get; set; }
    }

    private sealed class MemoChoiceDto
    {
        public string Id { get; set; } = "";
        public string LabelEn { get; set; } = "";
        public string? OutcomeEn { get; set; }
        public int Cost { get; set; }
        public int MinPrestige { get; set; }
        public int? Buzz { get; set; }
        public double DemandDelta { get; set; }
        public double MarginDelta { get; set; }
        public double SatisfactionDelta { get; set; }
        public double MoraleDelta { get; set; }
        public string? HeadlineEn { get; set; }
        public string? SynergyTicker { get; set; }
    }

    private sealed class MemoDto
    {
        public string Id { get; set; } = "";
        public string? Ticker { get; set; }
        public string? SectorId { get; set; }
        public string? SenderNameEn { get; set; }
        public string TitleEn { get; set; } = "";
        public string BodyEn { get; set; } = "";
        public List<MemoChoiceDto>? Choices { get; set; }
    }

    private sealed class JobDto
    {
        public string Id { get; set; } = "";
        public string Ticker { get; set; } = "";
        public string Mission { get; set; } = "";
        public BusinessJobKind Kind { get; set; } = BusinessJobKind.Errand;
        public string TitleEn { get; set; } = "";
        public string? PitchEn { get; set; }
        public string? WhereEn { get; set; }
        public int Pay { get; set; }
        public int Buzz { get; set; }
        public int MinStars { get; set; }
        public string? Icon { get; set; }
    }

    private sealed class MomentDto
    {
        public string Id { get; set; } = "";
        public string TextEn { get; set; } = "";
        public int Buzz { get; set; }
        public int Cash { get; set; }
        public List<string>? Sectors { get; set; }
    }
}
