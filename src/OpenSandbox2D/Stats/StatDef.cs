namespace OpenSandbox2D.Stats;

/// <summary>How a recorded value combines with what is already stored.</summary>
public enum StatKind
{
    /// <summary>Recorded amounts add up (shots fired, money earned, seconds played).</summary>
    Total,
    /// <summary>Only the highest value recorded is kept (peak wanted level, most cash held).</summary>
    Max,
    /// <summary>Not stored: worked out from two other stats when read.</summary>
    Derived
}

/// <summary>How a value is written on the stats screen.</summary>
public enum StatFormat
{
    Count,
    Money,
    /// <summary>Money with a leading + or - (casino net).</summary>
    SignedMoney,
    /// <summary>World pixels, shown in metres or kilometres.</summary>
    Distance,
    /// <summary>Seconds, shown as hours and minutes.</summary>
    Duration,
    Stars,
    Percent,
    Day
}

/// <summary>What a derived stat does with its two inputs.</summary>
public enum StatOp
{
    None,
    /// <summary>A minus B.</summary>
    Difference,
    /// <summary>A divided by B, as a fraction (0 when B is 0).</summary>
    Ratio
}

/// <summary>One stat from content/data/stats.json. Pure C#.</summary>
public sealed record StatDef(
    string Id,
    string LabelEn,
    string Category,
    StatKind Kind,
    StatFormat Format,
    StatOp Op = StatOp.None,
    string? A = null,
    string? B = null);

/// <summary>A heading on the stats screen.</summary>
public sealed record StatCategory(string Id, string LabelEn);
