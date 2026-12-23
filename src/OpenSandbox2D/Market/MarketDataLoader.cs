using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Market;

/// <summary>Loads <see cref="MarketConfig"/> from content/data/market/*.json. Pure C#.</summary>
public static class MarketDataLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static MarketConfig LoadFromDirectory(string dir)
    {
        if (!Directory.Exists(dir))
            throw new DirectoryNotFoundException($"Market data directory not found: {dir}");

        var exchange = ReadRequired<ExchangeDto>(Path.Combine(dir, "exchange.json"));
        var factors = ReadList<FactorDto>(Path.Combine(dir, "factors.json"));
        var sectors = ReadList<SectorDto>(Path.Combine(dir, "sectors.json"));
        var links = ReadList<LinkDto>(Path.Combine(dir, "links.json"));
        var stocks = ReadList<StockDto>(Path.Combine(dir, "stocks.json"));
        var news = ReadOptionalList<NewsDto>(Path.Combine(dir, "news.json"));
        var rumours = ReadOptionalList<RumourDto>(Path.Combine(dir, "rumours.json"));
        var events = ReadOptionalList<GameEventDto>(Path.Combine(dir, "events.json"));

        var rules = new ExchangeRules
        {
            NameEn = string.IsNullOrWhiteSpace(exchange.NameEn) ? "Dniester Regional Exchange" : exchange.NameEn.Trim(),
            OpenHour = exchange.OpenHour ?? 9f,
            CloseHour = exchange.CloseHour ?? 17f,
            TickHours = Math.Max(0.05, exchange.TickHours ?? 0.25),
            ClosedWeekdays = exchange.ClosedWeekdays ?? new List<int> { 6, 7 },
            FeeRate = Math.Max(0, exchange.FeeRate ?? 0.01),
            MinFee = Math.Max(0, exchange.MinFee ?? 1),
            HistoryDays = Math.Max(10, exchange.HistoryDays ?? 60),
            SeedDays = Math.Max(0, exchange.SeedDays ?? 40),
            MaxNews = Math.Max(10, exchange.MaxNews ?? 60),
            DaysPerSeason = Math.Max(1, exchange.DaysPerSeason ?? 14),
            QuarterDays = Math.Max(4, exchange.QuarterDays ?? 21),
            RateMeetingDays = Math.Max(2, exchange.RateMeetingDays ?? 14),
            PermanentNoise = Math.Clamp(exchange.PermanentNoise ?? 0.7, 0.0, 1.0),
            VolReaction = Math.Max(0, exchange.VolReaction ?? 0.05),
            VolPersistence = Math.Clamp(exchange.VolPersistence ?? 0.93, 0.0, 0.995),
            VolCap = Math.Max(1.0, exchange.VolCap ?? 9.0),
            JumpsPerDay = Math.Max(0, exchange.JumpsPerDay ?? 0.03),
            JumpScale = Math.Max(0, exchange.JumpScale ?? 2.5),
            Momentum = Math.Clamp(exchange.Momentum ?? 0.08, 0.0, 0.5),
            MoodDecay = Math.Clamp(exchange.MoodDecay ?? 0.97, 0.0, 0.999),
            ReactionMin = Math.Max(0.1, exchange.ReactionMin ?? 0.45),
            ReactionMax = Math.Max(0.1, exchange.ReactionMax ?? 1.35),
            ReferenceTurnover = Math.Max(100, exchange.ReferenceTurnover ?? 20000),
            BaseSpread = Math.Max(0, exchange.BaseSpread ?? 0.002),
            SpreadPerThinness = Math.Max(0, exchange.SpreadPerThinness ?? 0.03),
            ImpactCoefficient = Math.Max(0, exchange.ImpactCoefficient ?? 0.8),
            ImpactHalfLife = Math.Max(0.5, exchange.ImpactHalfLife ?? 10.0),
            GameEventImpactScale = Math.Max(0.1, exchange.GameEventImpactScale ?? 2.2),
            CompetitorShift = Math.Clamp(exchange.CompetitorShift ?? 0.55, 0.0, 1.5),
            EventPersistence = (exchange.EventPersistence ?? new Dictionary<string, PersistenceDto>())
                .ToDictionary(kv => kv.Key.Trim().ToLowerInvariant(), kv => ToPersistence(kv.Value, DefaultPersistence),
                    StringComparer.OrdinalIgnoreCase),
            DefaultEventPersistence = ToPersistence(exchange.DefaultEventPersistence, DefaultPersistence),
            PermanentShareSpread = Math.Clamp(exchange.PermanentShareSpread ?? 0.12, 0.0, 0.5),
            RepeatWindowHours = Math.Max(0, exchange.RepeatWindowHours ?? 96),
            RepeatPermanentStep = Math.Clamp(exchange.RepeatPermanentStep ?? 0.15, 0.0, 1.0),
            MaxPermanentShare = Math.Clamp(exchange.MaxPermanentShare ?? 0.92, 0.0, 1.0),
            FollowUpMinHours = Math.Max(1, exchange.FollowUpMinHours ?? 18),
            FollowUpMaxHours = Math.Max(Math.Max(1, exchange.FollowUpMinHours ?? 18), exchange.FollowUpMaxHours ?? 48),
            FollowUpScale = Math.Clamp(exchange.FollowUpScale ?? 0.45, 0.0, 2.0)
        };

        var text = exchange.Text is null
            ? new EconomyText()
            : new EconomyText
            {
                EarningsBeat = exchange.Text.EarningsBeat is { Count: > 0 } eb ? eb : new[] { "{name} profit beats forecasts" },
                EarningsMiss = exchange.Text.EarningsMiss is { Count: > 0 } em ? em : new[] { "{name} profit falls short of forecasts" },
                EarningsInline = exchange.Text.EarningsInline is { Count: > 0 } ei ? ei : new[] { "{name} reports results in line with forecasts" },
                Dividend = string.IsNullOrWhiteSpace(exchange.Text.Dividend) ? "{name} pays a dividend of {amount} a share" : exchange.Text.Dividend,
                RateUp = string.IsNullOrWhiteSpace(exchange.Text.RateUp) ? "Central bank raises its rate to {rate}" : exchange.Text.RateUp,
                RateDown = string.IsNullOrWhiteSpace(exchange.Text.RateDown) ? "Central bank cuts its rate to {rate}" : exchange.Text.RateDown,
                RateHold = string.IsNullOrWhiteSpace(exchange.Text.RateHold) ? "Central bank holds its rate at {rate}" : exchange.Text.RateHold,
                HarvestGood = string.IsNullOrWhiteSpace(exchange.Text.HarvestGood) ? "Harvest comes in well above last year" : exchange.Text.HarvestGood,
                HarvestPoor = string.IsNullOrWhiteSpace(exchange.Text.HarvestPoor) ? "Harvest comes in poor; grain and grape buyers pay more" : exchange.Text.HarvestPoor,
                HarvestAverage = string.IsNullOrWhiteSpace(exchange.Text.HarvestAverage) ? "Harvest comes in about average" : exchange.Text.HarvestAverage,
                SeasonStart = exchange.Text.SeasonStart ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                FollowUp = exchange.Text.FollowUp is { Count: > 0 } fu ? fu : new EconomyText().FollowUp
            };

        var factorDefs = factors.Select(f => new FactorDef(
            f.Id.Trim(),
            f.NameEn.Trim(),
            f.Kind,
            f.Start,
            f.Mean,
            Math.Max(0, f.DailyVol),
            Math.Clamp(f.Reversion, 0, 1),
            Math.Max(0, f.JumpsPerDay),
            f.JumpMean,
            Math.Max(0, f.JumpVol),
            ToCaseInsensitive(f.SeasonalDrift),
            f.UnitEn ?? "")).ToList();

        var sectorDefs = sectors.Select(s => new SectorDef(
            s.Id.Trim(),
            s.NameEn.Trim(),
            ToCaseInsensitive(s.Exposures),
            ToCaseInsensitive(s.SeasonalDrift),
            s.AboutEn ?? "")).ToList();

        var linkDefs = links.Select(l => new SectorLink(
            l.From.Trim(),
            l.To.Trim(),
            l.Weight,
            l.WhyEn ?? "")).ToList();

        var stockDefs = stocks.Select(s =>
        {
            if (string.IsNullOrWhiteSpace(s.Ticker))
                throw new InvalidDataException("Stock ticker is required.");
            if (s.StartPrice <= 0)
                throw new InvalidDataException($"Stock {s.Ticker}: startPrice must be positive.");
            if (s.Turnover <= 0)
                throw new InvalidDataException($"Stock {s.Ticker}: turnover must be positive.");
            var comps = (s.Competitors ?? new List<string>())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new StockDef(
                s.Ticker.Trim().ToUpperInvariant(),
                s.NameEn.Trim(),
                s.SectorId.Trim(),
                s.StartPrice,
                Math.Max(0.001, s.DailyVol),
                s.DailyDrift,
                s.MarketBeta,
                s.SectorBeta,
                Math.Clamp(s.Reversion, 0.001, 1.0),
                s.Turnover,
                Math.Max(0, s.DividendYield),
                s.InTown,
                s.AboutEn ?? "",
                comps,
                string.IsNullOrWhiteSpace(s.ShortNameEn) ? null : s.ShortNameEn.Trim(),
                string.IsNullOrWhiteSpace(s.RivalryNoteEn) ? null : s.RivalryNoteEn.Trim(),
                s.SharesOutstanding > 0 ? s.SharesOutstanding : 1000);
        }).ToList();

        var sectorIds = new HashSet<string>(sectorDefs.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);
        var tickerIds = new HashSet<string>(stockDefs.Select(s => s.Ticker), StringComparer.OrdinalIgnoreCase);
        foreach (var st in stockDefs)
        {
            if (!sectorIds.Contains(st.SectorId))
                throw new InvalidDataException($"Stock {st.Ticker} references unknown sector '{st.SectorId}'.");
            foreach (var c in st.CompetitorTickers)
            {
                if (!tickerIds.Contains(c))
                    throw new InvalidDataException($"Stock {st.Ticker} references unknown competitor '{c}'.");
            }
        }

        var newsDefs = news.Select(n => new NewsTemplate(
            n.Id.Trim(),
            Math.Max(0, n.ChancePerDay),
            (n.Targets ?? new()).Select(ToTarget).ToList(),
            Math.Max(1.0, n.HalfLifeHours ?? 36.0),
            n.HeadlinesEn ?? new List<string>(),
            string.IsNullOrWhiteSpace(n.Season) ? null : n.Season.Trim().ToLowerInvariant())).ToList();

        var rumourDefs = rumours.Select(r => new RumourTemplate(
            r.Id.Trim(),
            Math.Max(0, r.ChancePerDay),
            r.Move,
            Math.Clamp(r.TrueChance, 0, 1),
            r.Sectors ?? new List<string>(),
            r.RumourEn ?? "",
            r.ConfirmEn ?? "",
            r.DenyEn ?? "")).ToList();

        var eventDefs = events.Select(e => new GameEventRule(
            e.Id.Trim(),
            e.EventType.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(e.MapId) ? null : e.MapId.Trim(),
            string.IsNullOrWhiteSpace(e.SubjectId) ? null : e.SubjectId.Trim(),
            Math.Max(0, e.CooldownHours ?? 4.0),
            Math.Max(1.0, e.HalfLifeHours ?? 36.0),
            (e.Targets ?? new()).Select(ToTarget).ToList(),
            e.HeadlinesEn ?? new List<string>(),
            e.PermanentShare is { } ps ? Math.Clamp(ps, 0, 1) : null,
            e.RecoveryHalfLifeHours is { } rh ? Math.Max(1, rh) : null,
            e.FollowUpChance is { } fc ? Math.Clamp(fc, 0, 1) : null,
            e.RepeatFade is { } rf ? Math.Clamp(rf, 0, 1) : null)).ToList();

        return new MarketConfig
        {
            Exchange = rules,
            Factors = factorDefs,
            Sectors = sectorDefs,
            Links = linkDefs,
            Stocks = stockDefs,
            Ambient = newsDefs,
            Rumours = rumourDefs,
            GameEvents = eventDefs,
            Text = text
        };
    }

    private static readonly EventPersistence DefaultPersistence = new(0.35, 72, 0.08);

    private static EventPersistence ToPersistence(PersistenceDto? p, EventPersistence fallback) =>
        p is null
            ? fallback
            : new EventPersistence(
                Math.Clamp(p.PermanentShare ?? fallback.PermanentShare, 0, 1),
                Math.Max(1, p.RecoveryHalfLifeHours ?? fallback.RecoveryHalfLifeHours),
                Math.Clamp(p.FollowUpChance ?? fallback.FollowUpChance, 0, 1),
                Math.Clamp(p.RepeatFade ?? fallback.RepeatFade, 0, 1));

    private static ShockTarget ToTarget(TargetDto t) =>
        new(
            string.IsNullOrWhiteSpace(t.Ticker) ? null : t.Ticker.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(t.Sector) ? null : t.Sector.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(t.Factor) ? null : t.Factor.Trim().ToLowerInvariant(),
            t.Move);

    private static Dictionary<string, double> ToCaseInsensitive(Dictionary<string, double>? map) =>
        map is null
            ? new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, double>(map, StringComparer.OrdinalIgnoreCase);

    private static T ReadRequired<T>(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Required market file missing: {path}", path);
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<T>(json, Options)
            ?? throw new InvalidDataException($"Failed to parse {path}");
    }

    private static List<T> ReadList<T>(string path) => ReadRequired<List<T>>(path);

    private static List<T> ReadOptionalList<T>(string path) =>
        File.Exists(path) ? ReadRequired<List<T>>(path) : new List<T>();

    // DTOs
    private sealed class ExchangeDto
    {
        public string? NameEn { get; set; }
        public float? OpenHour { get; set; }
        public float? CloseHour { get; set; }
        public double? TickHours { get; set; }
        public List<int>? ClosedWeekdays { get; set; }
        public double? FeeRate { get; set; }
        public int? MinFee { get; set; }
        public int? HistoryDays { get; set; }
        public int? SeedDays { get; set; }
        public int? MaxNews { get; set; }
        public int? DaysPerSeason { get; set; }
        public int? QuarterDays { get; set; }
        public int? RateMeetingDays { get; set; }
        public double? PermanentNoise { get; set; }
        public double? VolReaction { get; set; }
        public double? VolPersistence { get; set; }
        public double? VolCap { get; set; }
        public double? JumpsPerDay { get; set; }
        public double? JumpScale { get; set; }
        public double? Momentum { get; set; }
        public double? MoodDecay { get; set; }
        public double? ReactionMin { get; set; }
        public double? ReactionMax { get; set; }
        public double? ReferenceTurnover { get; set; }
        public double? BaseSpread { get; set; }
        public double? SpreadPerThinness { get; set; }
        public double? ImpactCoefficient { get; set; }
        public double? ImpactHalfLife { get; set; }
        public double? GameEventImpactScale { get; set; }
        public double? CompetitorShift { get; set; }
        public Dictionary<string, PersistenceDto>? EventPersistence { get; set; }
        public PersistenceDto? DefaultEventPersistence { get; set; }
        public double? PermanentShareSpread { get; set; }
        public double? RepeatWindowHours { get; set; }
        public double? RepeatPermanentStep { get; set; }
        public double? MaxPermanentShare { get; set; }
        public double? FollowUpMinHours { get; set; }
        public double? FollowUpMaxHours { get; set; }
        public double? FollowUpScale { get; set; }
        public EconomyTextDto? Text { get; set; }
    }

    private sealed class PersistenceDto
    {
        public double? PermanentShare { get; set; }
        public double? RecoveryHalfLifeHours { get; set; }
        public double? FollowUpChance { get; set; }
        public double? RepeatFade { get; set; }
    }

    private sealed class EconomyTextDto
    {
        public List<string>? EarningsBeat { get; set; }
        public List<string>? EarningsMiss { get; set; }
        public List<string>? EarningsInline { get; set; }
        public string? Dividend { get; set; }
        public string? RateUp { get; set; }
        public string? RateDown { get; set; }
        public string? RateHold { get; set; }
        public string? HarvestGood { get; set; }
        public string? HarvestPoor { get; set; }
        public string? HarvestAverage { get; set; }
        public Dictionary<string, string>? SeasonStart { get; set; }
        public List<string>? FollowUp { get; set; }
    }

    private sealed class FactorDto
    {
        public string Id { get; set; } = "";
        public string NameEn { get; set; } = "";
        public FactorKind Kind { get; set; } = FactorKind.Index;
        public double Start { get; set; }
        public double Mean { get; set; }
        public double DailyVol { get; set; }
        public double Reversion { get; set; }
        public double JumpsPerDay { get; set; }
        public double JumpMean { get; set; }
        public double JumpVol { get; set; }
        public Dictionary<string, double>? SeasonalDrift { get; set; }
        public string? UnitEn { get; set; }
    }

    private sealed class SectorDto
    {
        public string Id { get; set; } = "";
        public string NameEn { get; set; } = "";
        public Dictionary<string, double>? Exposures { get; set; }
        public Dictionary<string, double>? SeasonalDrift { get; set; }
        public string? AboutEn { get; set; }
    }

    private sealed class LinkDto
    {
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public double Weight { get; set; }
        public string? WhyEn { get; set; }
    }

    private sealed class StockDto
    {
        public string Ticker { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string SectorId { get; set; } = "";
        public double StartPrice { get; set; }
        public double DailyVol { get; set; }
        public double DailyDrift { get; set; }
        public double MarketBeta { get; set; }
        public double SectorBeta { get; set; }
        public double Reversion { get; set; }
        public double Turnover { get; set; }
        public double DividendYield { get; set; }
        public bool InTown { get; set; }
        public string? AboutEn { get; set; }
        public List<string>? Competitors { get; set; }
        public string? ShortNameEn { get; set; }
        public string? RivalryNoteEn { get; set; }
        public int SharesOutstanding { get; set; }
    }

    private sealed class TargetDto
    {
        public string? Ticker { get; set; }
        public string? Sector { get; set; }
        public string? Factor { get; set; }
        public double Move { get; set; }
    }

    private sealed class NewsDto
    {
        public string Id { get; set; } = "";
        public double ChancePerDay { get; set; }
        public List<TargetDto>? Targets { get; set; }
        public double? HalfLifeHours { get; set; }
        public List<string>? HeadlinesEn { get; set; }
        public string? Season { get; set; }
    }

    private sealed class RumourDto
    {
        public string Id { get; set; } = "";
        public double ChancePerDay { get; set; }
        public double Move { get; set; }
        public double TrueChance { get; set; }
        public List<string>? Sectors { get; set; }
        public string? RumourEn { get; set; }
        public string? ConfirmEn { get; set; }
        public string? DenyEn { get; set; }
    }

    private sealed class GameEventDto
    {
        public string Id { get; set; } = "";
        public string EventType { get; set; } = "";
        public string? MapId { get; set; }
        public string? SubjectId { get; set; }
        public double? CooldownHours { get; set; }
        public double? HalfLifeHours { get; set; }
        public List<TargetDto>? Targets { get; set; }
        public List<string>? HeadlinesEn { get; set; }
        public double? PermanentShare { get; set; }
        public double? RecoveryHalfLifeHours { get; set; }
        public double? FollowUpChance { get; set; }
        public double? RepeatFade { get; set; }
    }
}
