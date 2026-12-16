using OpenSandbox2D.Story;

namespace OpenSandbox2D.NpcAi;

public static class ScheduleResolver
{
    public static bool TryResolve(
        IReadOnlyList<ScheduleBlock> schedule,
        float hour,
        out ScheduleBlock block,
        IStoryState? story = null)
    {
        if (schedule.Count == 0)
        {
            block = null!;
            return false;
        }

        ScheduleBlock? best = null;
        var bestRank = int.MinValue;

        for (var i = 0; i < schedule.Count; i++)
        {
            var entry = schedule[i];
            if (!entry.Matches(hour, story))
                continue;

            // Conditional blocks beat unconditional defaults at equal priority.
            var rank = entry.Priority * 2 + (entry.When is not null ? 1 : 0);
            if (best is null || rank > bestRank)
            {
                best = entry;
                bestRank = rank;
            }
        }

        if (best is not null)
        {
            block = best;
            return true;
        }

        block = null!;
        return false;
    }
}
