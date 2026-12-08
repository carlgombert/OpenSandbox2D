namespace FreeTown.NpcAi;

/// <summary>Half-open hour range [From, To) in [0, 24). May wrap (e.g. 22→6).</summary>
public sealed class ScheduleBlock
{
    public float From { get; }
    public float To { get; }
    public string PlaceId { get; }
    public NpcActivity Activity { get; }

    public ScheduleBlock(float from, float to, string placeId, NpcActivity activity)
    {
        From = Normalize(from);
        To = Normalize(to);
        PlaceId = placeId;
        Activity = activity;
    }

    public bool Contains(float hour)
    {
        hour = Normalize(hour);
        if (From == To)
            return true; // full day
        if (From < To)
            return hour >= From && hour < To;
        // wrap across midnight
        return hour >= From || hour < To;
    }

    private static float Normalize(float hour)
    {
        hour %= 24f;
        if (hour < 0f)
            hour += 24f;
        return hour;
    }
}
