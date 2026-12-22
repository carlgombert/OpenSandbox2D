namespace OpenSandbox2D.Stats;

/// <summary>Builds a player's starting stats from a save. Pure C#.</summary>
public static class StatsSeed
{
    /// <summary>
    /// The saved stats, with time played and the furthest day never behind what the save itself records
    /// (saves from before stats existed have none).
    /// </summary>
    public static Dictionary<string, double> FromSave(IReadOnlyDictionary<string, double>? saved, double playSeconds, int day)
    {
        var values = saved is null
            ? new Dictionary<string, double>(StringComparer.Ordinal)
            : new Dictionary<string, double>(saved, StringComparer.Ordinal);
        values[StatIds.TimePlayed] = Math.Max(values.GetValueOrDefault(StatIds.TimePlayed), Math.Max(0, playSeconds));
        values[StatIds.DaysReached] = Math.Max(values.GetValueOrDefault(StatIds.DaysReached), Math.Max(0, day));
        return values;
    }
}
