namespace OpenSandbox2D.Audio;

/// <summary>
/// Picks the next soundtrack piece the way a shuffled playlist does: every eligible track plays once before any
/// plays twice, and the same track never plays twice in a row (unless it is the only one). Pure.
/// The eligible set may change between picks (a new season, another time of day); the bag copes.
/// </summary>
public sealed class ShuffleBag
{
    private readonly HashSet<string> _played = new(StringComparer.OrdinalIgnoreCase);

    public string? Last { get; private set; }

    public string? Pick(IReadOnlyList<string> eligible, Random rng)
    {
        if (eligible.Count == 0)
            return null;
        var fresh = eligible.Where(id => !_played.Contains(id)).ToList();
        if (fresh.Count == 0)
        {
            // This round is spent: start a new one, but not with the track that just played.
            foreach (var id in eligible)
                _played.Remove(id);
            fresh = eligible.Where(id => !string.Equals(id, Last, StringComparison.OrdinalIgnoreCase)).ToList();
            if (fresh.Count == 0)
                fresh = eligible.ToList();
        }

        var pick = fresh[rng.Next(fresh.Count)];
        _played.Add(pick);
        Last = pick;
        return pick;
    }
}
