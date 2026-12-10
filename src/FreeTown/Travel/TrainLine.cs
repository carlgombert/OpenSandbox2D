namespace FreeTown.Travel;

/// <summary>A service between stations: which train runs it and what a ticket costs.</summary>
public sealed class TrainLine
{
    public const string DefaultId = "local";

    public string Id { get; }
    public string NameEn { get; }
    public string TrainId { get; }
    /// <summary>Ticket price on this line; null means the catalog's default price.</summary>
    public int? Fare { get; }

    public TrainLine(string id, string nameEn, string trainId, int? fare = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Line id required.", nameof(id));
        Id = id;
        NameEn = string.IsNullOrWhiteSpace(nameEn) ? id : nameEn;
        TrainId = string.IsNullOrWhiteSpace(trainId) ? TrainDef.Local.Id : trainId;
        Fare = fare is > 0 ? fare : null;
    }

    public static TrainLine Local { get; } = new(DefaultId, "Local line", TrainDef.Local.Id);
}
