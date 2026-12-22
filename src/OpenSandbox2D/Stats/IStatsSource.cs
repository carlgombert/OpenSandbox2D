namespace OpenSandbox2D.Stats;

/// <summary>A stored stat moved for one player.</summary>
public readonly record struct StatChange(int PlayerId, string StatId, double Before, double After);

/// <summary>
/// Read-only view of the game stats, for anything that wants to react to them (achievements, the stats screen).
/// Values are keyed by player id; a stat never recorded reads 0.
/// </summary>
public interface IStatsSource
{
    /// <summary>The value of <paramref name="statId"/> for one player; derived stats are worked out on read.</summary>
    double Get(int playerId, string statId);

    /// <summary>Raised after a stored value changes (not on load or reset).</summary>
    event Action<StatChange>? Changed;
}
