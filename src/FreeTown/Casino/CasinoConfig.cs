using System.Text.Json;

namespace FreeTown.Casino;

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
        IReadOnlyList<int>? rouletteBetSteps = null)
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
    }

    public bool OffersBlackjack(string mapId) =>
        BlackjackMaps.Any(m => string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

    public bool OffersRoulette(string mapId) =>
        RouletteMaps.Any(m => string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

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
            rouSteps);
    }

    private sealed class RootDto
    {
        public BlackjackDto? Blackjack { get; set; }
        public RouletteDto? Roulette { get; set; }
    }

    private sealed class BlackjackDto
    {
        public List<string>? Maps { get; set; }
        public int MinBet { get; set; }
        public int MaxBet { get; set; }
        public float BlackjackPayout { get; set; }
        public int Decks { get; set; }
        public List<int>? BetSteps { get; set; }
    }

    private sealed class RouletteDto
    {
        public List<string>? Maps { get; set; }
        public int MinBet { get; set; }
        public int MaxBet { get; set; }
        public List<int>? BetSteps { get; set; }
    }
}
