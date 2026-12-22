namespace OpenSandbox2D.Achievements;

/// <summary>
/// Where achievement conditions read their numbers. The tracker's own <see cref="AchievementStatBook"/>
/// implements it; a game-wide stats system can implement it too and be handed to the tracker instead.
/// </summary>
public interface IAchievementStatSource
{
    /// <summary>Current value of <paramref name="stat"/> for a player; 0 when never recorded.</summary>
    long Get(int playerId, string stat);
}

/// <summary>Stat names the achievement listener records. Conditions in achievements.json use these.</summary>
public static class AchievementStats
{
    public const string TrainRides = "train_rides";
    /// <summary>Distinct: stations ridden to.</summary>
    public const string StationsVisited = "stations_visited";
    public const string FishCaught = "fish_caught";
    public const string FishSold = "fish_sold";
    public const string CasinoRounds = "casino_rounds";
    public const string CasinoWins = "casino_wins";
    /// <summary>Best: largest net win in one casino round.</summary>
    public const string CasinoBestWin = "casino_best_win";
    public const string BlackjackNaturals = "blackjack_naturals";
    public const string SlotsThreeSevens = "slots_three_sevens";
    public const string Purchases = "purchases";
    public const string FurnitureBought = "furniture_bought";
    public const string LooksBought = "looks_bought";
    public const string FactoryShifts = "factory_shifts";
    public const string ArenaMatches = "arena_matches";
    public const string ArenaWins = "arena_wins";
    public const string RoyaleWins = "royale_wins";
    public const string ArenaKills = "arena_kills";
    public const string TownKills = "town_kills";
    /// <summary>Best: most wanted stars reached.</summary>
    public const string WantedStars = "wanted_stars";
    public const string PoliceEscapes = "police_escapes";
    public const string PoliceArrests = "police_arrests";
    public const string AquariumDefenses = "aquarium_defenses";
    public const string MissionsCompleted = "missions_completed";
    public const string CrittersCaught = "critters_caught";
}

/// <summary>Per-player counters, bests and distinct sets. Pure.</summary>
public sealed class AchievementStatBook : IAchievementStatSource
{
    private sealed class PlayerStats
    {
        public readonly Dictionary<string, long> Values = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, HashSet<string>> Sets = new(StringComparer.OrdinalIgnoreCase);
    }

    private readonly Dictionary<int, PlayerStats> _players = new();

    public long Get(int playerId, string stat)
    {
        if (!_players.TryGetValue(playerId, out var p))
            return 0;
        if (p.Sets.TryGetValue(stat, out var set))
            return set.Count;
        return p.Values.TryGetValue(stat, out var v) ? v : 0;
    }

    /// <summary>Adds to a counter. Returns false when nothing changed.</summary>
    public bool Add(int playerId, string stat, long amount = 1)
    {
        if (amount <= 0)
            return false;
        var p = For(playerId);
        p.Values[stat] = (p.Values.TryGetValue(stat, out var v) ? v : 0) + amount;
        return true;
    }

    /// <summary>Keeps the highest value seen. Returns true when it went up.</summary>
    public bool RaiseTo(int playerId, string stat, long value)
    {
        var p = For(playerId);
        if (p.Values.TryGetValue(stat, out var v) && v >= value)
            return false;
        if (value <= 0)
            return false;
        p.Values[stat] = value;
        return true;
    }

    /// <summary>Adds a value to a distinct set (its stat is the set size). Returns true when it was new.</summary>
    public bool AddDistinct(int playerId, string stat, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var p = For(playerId);
        if (!p.Sets.TryGetValue(stat, out var set))
            p.Sets[stat] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return set.Add(value.Trim());
    }

    public void Reset(int playerId) => _players.Remove(playerId);

    public IReadOnlyDictionary<string, long> Values(int playerId) =>
        _players.TryGetValue(playerId, out var p) ? p.Values : new Dictionary<string, long>();

    public IReadOnlyDictionary<string, List<string>> Sets(int playerId) =>
        _players.TryGetValue(playerId, out var p)
            ? p.Sets.ToDictionary(kv => kv.Key, kv => kv.Value.OrderBy(s => s, StringComparer.Ordinal).ToList())
            : new Dictionary<string, List<string>>();

    /// <summary>Replaces a player's numbers with saved ones.</summary>
    public void Restore(int playerId, IReadOnlyDictionary<string, long>? values, IReadOnlyDictionary<string, List<string>>? sets)
    {
        Reset(playerId);
        var p = For(playerId);
        if (values is not null)
        {
            foreach (var (k, v) in values)
            {
                if (!string.IsNullOrWhiteSpace(k) && v > 0)
                    p.Values[k] = v;
            }
        }

        if (sets is not null)
        {
            foreach (var (k, list) in sets)
            {
                if (string.IsNullOrWhiteSpace(k) || list is null)
                    continue;
                foreach (var item in list)
                    AddDistinct(playerId, k, item);
            }
        }
    }

    private PlayerStats For(int playerId)
    {
        if (!_players.TryGetValue(playerId, out var p))
            _players[playerId] = p = new PlayerStats();
        return p;
    }
}
