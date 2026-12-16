using OpenSandbox2D.Story;

namespace OpenSandbox2D.Travel;

/// <summary>
/// A service between stations: which train runs it, what a ticket costs, and when it runs at all
/// (<see cref="Requires"/>, a story condition; the Moscow Express waits for the Wake).
/// </summary>
public sealed class TrainLine
{
    public const string DefaultId = "local";

    public string Id { get; }
    public string NameEn { get; }
    public string TrainId { get; }
    /// <summary>Ticket price on this line; null means the catalog's default price.</summary>
    public int? Fare { get; }
    /// <summary>The line sells tickets only while this holds.</summary>
    public StoryCondition Requires { get; }

    public TrainLine(string id, string nameEn, string trainId, int? fare = null, StoryCondition? requires = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Line id required.", nameof(id));
        Id = id;
        NameEn = string.IsNullOrWhiteSpace(nameEn) ? id : nameEn;
        TrainId = string.IsNullOrWhiteSpace(trainId) ? TrainDef.Local.Id : trainId;
        Fare = fare is > 0 ? fare : null;
        Requires = requires ?? StoryCondition.Always;
    }

    public static TrainLine Local { get; } = new(DefaultId, "Local line", TrainDef.Local.Id);
}
