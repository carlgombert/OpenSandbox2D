using System.Text.Json;

namespace OpenSandbox2D.Casino;

public sealed class CasinoConfig
{
    public IReadOnlyList<string> BlackjackMaps { get; }
    public int MinBet { get; }
    public int MaxBet { get; }
    public float BlackjackPayout { get; }
    public int Decks { get; }
    public IReadOnlyList<int> BetSteps { get; }

    public IReadOnlyList<string> RouletteMaps { get; }
    public int RouletteMinBet { get; }
    public int RouletteMaxBet { get; }
    public IReadOnlyList<int> RouletteBetSteps { get; }

    public IReadOnlyList<string> SlotsMaps { get; }
    public int SlotsMinBet { get; }
    public int SlotsMaxBet { get; }
    public IReadOnlyList<int> SlotsBetSteps { get; }

    /// <summary>Chip denominations on the blackjack rack (bet is built from chips).</summary>
    public IReadOnlyList<int> BlackjackChips { get; init; } = new[] { 10, 25, 50, 100 };

    /// <summary>Chip denominations on the roulette rack.</summary>
    public IReadOnlyList<int> RouletteChips { get; init; } = new[] { 5, 10, 25, 50 };

    /// <summary>Coin sizes on the slot machine rack (bet = coin × lines).</summary>
    public IReadOnlyList<int> SlotsChips { get; init; } = new[] { 5, 10, 25, 50 };

    /// <summary>Table labels (casino.json "text").</summary>
    public CasinoText Text { get; init; } = new(new Dictionary<string, string>());

    public CasinoConfig(
        IReadOnlyList<string> blackjackMaps,
        int minBet,
        int maxBet,
        float blackjackPayout,
        int decks,
        IReadOnlyList<int> betSteps,
        IReadOnlyList<string>? rouletteMaps = null,
        int rouletteMinBet = 10,
        int rouletteMaxBet = 100,
        IReadOnlyList<int>? rouletteBetSteps = null,
        IReadOnlyList<string>? slotsMaps = null,
        int slotsMinBet = 5,
        int slotsMaxBet = 50,
        IReadOnlyList<int>? slotsBetSteps = null)
    {
        BlackjackMaps = blackjackMaps;
        MinBet = minBet;
        MaxBet = maxBet;
        BlackjackPayout = blackjackPayout;
        Decks = decks;
        BetSteps = betSteps;
        RouletteMaps = rouletteMaps ?? Array.Empty<string>();
        RouletteMinBet = rouletteMinBet;
        RouletteMaxBet = rouletteMaxBet;
        RouletteBetSteps = rouletteBetSteps is { Count: > 0 } ? rouletteBetSteps : betSteps;
        SlotsMaps = slotsMaps ?? Array.Empty<string>();
        SlotsMinBet = slotsMinBet;
        SlotsMaxBet = slotsMaxBet;
        SlotsBetSteps = slotsBetSteps is { Count: > 0 }
            ? slotsBetSteps
            : new[] { 5, 10, 25 };
    }

    public bool OffersBlackjack(string mapId) =>
        BlackjackMaps.Any(m => string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

    public bool OffersRoulette(string mapId) =>
        RouletteMaps.Any(m => string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

    public bool OffersSlots(string mapId) =>
        SlotsMaps.Any(m => string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

    public static CasinoConfig LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Casino config not found: {path}", path);

        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<RootDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("casino.json null.");

        var bj = dto.Blackjack ?? throw new InvalidDataException("casino.json missing blackjack.");
        var steps = bj.BetSteps is { Count: > 0 } ? bj.BetSteps : new List<int> { 10, 25, 50 };
        var rou = dto.Roulette;
        var rouSteps = rou?.BetSteps is { Count: > 0 } ? rou.BetSteps : steps;
        var slots = dto.Slots;
        var slotSteps = slots?.BetSteps is { Count: > 0 } ? slots.BetSteps : new List<int> { 5, 10, 25 };

        return new CasinoConfig(
            bj.Maps ?? new List<string>(),
            bj.MinBet <= 0 ? 10 : bj.MinBet,
            bj.MaxBet <= 0 ? 100 : bj.MaxBet,
            bj.BlackjackPayout <= 0 ? 1.5f : bj.BlackjackPayout,
            bj.Decks <= 0 ? 4 : bj.Decks,
            steps,
            rou?.Maps ?? new List<string>(),
            rou is null || rou.MinBet <= 0 ? 10 : rou.MinBet,
            rou is null || rou.MaxBet <= 0 ? 100 : rou.MaxBet,
            rouSteps,
            slots?.Maps ?? new List<string>(),
            slots is null || slots.MinBet <= 0 ? 5 : slots.MinBet,
            slots is null || slots.MaxBet <= 0 ? 50 : slots.MaxBet,
            slotSteps)
        {
            BlackjackChips = bj.Chips is { Count: > 0 } ? bj.Chips : steps,
            RouletteChips = rou?.Chips is { Count: > 0 } ? rou.Chips : rouSteps,
            SlotsChips = slots?.Chips is { Count: > 0 } ? slots.Chips : slotSteps,
            Text = CasinoText.Parse(json, Path.GetFileName(path))
        };
    }

    private sealed class RootDto
    {
        public BlackjackDto? Blackjack { get; set; }
        public RouletteDto? Roulette { get; set; }
        public SlotsDto? Slots { get; set; }
    }

    private sealed class BlackjackDto
    {
        public List<string>? Maps { get; set; }
        public int MinBet { get; set; }
        public int MaxBet { get; set; }
        public float BlackjackPayout { get; set; }
        public int Decks { get; set; }
        public List<int>? BetSteps { get; set; }
        public List<int>? Chips { get; set; }
    }

    private sealed class RouletteDto
    {
        public List<string>? Maps { get; set; }
        public int MinBet { get; set; }
        public int MaxBet { get; set; }
        public List<int>? BetSteps { get; set; }
        public List<int>? Chips { get; set; }
    }

    private sealed class SlotsDto
    {
        public List<string>? Maps { get; set; }
        public int MinBet { get; set; }
        public int MaxBet { get; set; }
        public List<int>? BetSteps { get; set; }
        public List<int>? Chips { get; set; }
    }
}
