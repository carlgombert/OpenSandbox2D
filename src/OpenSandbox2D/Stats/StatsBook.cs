namespace OpenSandbox2D.Stats;

/// <summary>
/// Every player's stat values, keyed by player id. <see cref="Record"/> adds or raises a value according to the
/// stat's <see cref="StatKind"/> in the catalog (ids the catalog does not know add up). Pure C#.
/// </summary>
public sealed class StatsBook : IStatsSource
{
    private readonly StatCatalog _catalog;
    private readonly Dictionary<int, Dictionary<string, double>> _players = new();

    public StatsBook(StatCatalog catalog)
    {
        _catalog = catalog;
    }

    public StatCatalog Catalog => _catalog;

    public event Action<StatChange>? Changed;

    public IEnumerable<int> Players => _players.Keys;

    public double Get(int playerId, string statId)
    {
        if (_catalog.Find(statId) is { Kind: StatKind.Derived } d)
        {
            var a = Stored(playerId, d.A!);
            var b = Stored(playerId, d.B!);
            return d.Op switch
            {
                StatOp.Difference => a - b,
                StatOp.Ratio => b == 0 ? 0 : a / b,
                _ => 0
            };
        }

        return Stored(playerId, statId);
    }

    /// <summary>Count something: adds <paramref name="amount"/>, or keeps the higher of the two for a Max stat.</summary>
    public void Record(int playerId, string statId, double amount = 1)
    {
        if (double.IsNaN(amount) || double.IsInfinity(amount))
            return;
        var kind = _catalog.Find(statId)?.Kind ?? StatKind.Total;
        if (kind == StatKind.Derived)
            return;
        var values = For(playerId);
        var before = values.TryGetValue(statId, out var v) ? v : 0;
        var after = kind == StatKind.Max ? Math.Max(before, amount) : before + amount;
        if (after == before)
            return;
        values[statId] = after;
        Changed?.Invoke(new StatChange(playerId, statId, before, after));
    }

    /// <summary>Forget one player (a LAN guest left) or, with no id, everyone (new game, back to the title).</summary>
    public void Clear(int? playerId = null)
    {
        if (playerId is { } id)
            _players.Remove(id);
        else
            _players.Clear();
    }

    /// <summary>One player's stored values, for the save file. Zeroes are left out.</summary>
    public Dictionary<string, double> Export(int playerId) =>
        _players.TryGetValue(playerId, out var values)
            ? values.Where(kv => kv.Value != 0).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal)
            : new Dictionary<string, double>(StringComparer.Ordinal);

    /// <summary>Replace one player's values from a save. Derived ids and broken numbers are dropped.</summary>
    public void Import(int playerId, IReadOnlyDictionary<string, double>? values)
    {
        var dict = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (values is not null)
        {
            foreach (var (id, value) in values)
            {
                if (string.IsNullOrWhiteSpace(id) || double.IsNaN(value) || double.IsInfinity(value) ||
                    _catalog.Find(id) is { Kind: StatKind.Derived })
                    continue;
                dict[id] = value;
            }
        }

        _players[playerId] = dict;
    }

    private double Stored(int playerId, string statId) =>
        _players.TryGetValue(playerId, out var values) && values.TryGetValue(statId, out var v) ? v : 0;

    private Dictionary<string, double> For(int playerId)
    {
        if (!_players.TryGetValue(playerId, out var values))
        {
            values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            _players[playerId] = values;
        }

        return values;
    }
}
