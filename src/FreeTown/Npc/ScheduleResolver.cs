namespace FreeTown.NpcAi;

public static class ScheduleResolver
{
    public static bool TryResolve(
        IReadOnlyList<ScheduleBlock> schedule,
        float hour,
        out ScheduleBlock block)
    {
        if (schedule.Count == 0)
        {
            block = null!;
            return false;
        }

        foreach (var entry in schedule)
        {
            if (entry.Contains(hour))
            {
                block = entry;
                return true;
            }
        }

        block = null!;
        return false;
    }
}
