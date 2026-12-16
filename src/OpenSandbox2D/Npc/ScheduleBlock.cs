using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Half-open hour range [From, To) in [0, 24). May wrap (e.g. 22→6).
/// Supports optional <see cref="When"/> (<see cref="StoryCondition"/>), <see cref="Facing"/>,
/// <see cref="Priority"/>, and <see cref="PatrolPlaces"/> for richer routines.
/// </summary>
public sealed class ScheduleBlock
{
    public float From { get; }
    public float To { get; }
    public string PlaceId { get; }
    public NpcActivity Activity { get; }
    public StoryCondition? When { get; }
    public Facing? Facing { get; }
    public int Priority { get; }
    public IReadOnlyList<string> PatrolPlaces { get; }

    public ScheduleBlock(
        float from,
        float to,
        string placeId,
        NpcActivity activity,
        StoryCondition? when = null,
        Facing? facing = null,
        int priority = 0,
        IReadOnlyList<string>? patrolPlaces = null)
    {
        From = Normalize(from);
        To = Normalize(to);
        PlaceId = placeId;
        Activity = activity;
        When = when;
        Facing = facing;
        Priority = priority;
        PatrolPlaces = patrolPlaces ?? Array.Empty<string>();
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

    public bool Matches(float hour, IStoryState? story)
    {
        if (!Contains(hour))
            return false;
        if (When is null)
            return true;
        return story is not null && When.Evaluate(story);
    }

    private static float Normalize(float hour)
    {
        hour %= 24f;
        if (hour < 0f)
            hour += 24f;
        return hour;
    }
}
