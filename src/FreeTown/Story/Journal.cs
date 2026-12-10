namespace FreeTown.Story;

public enum JournalStatus
{
    Active,
    Done
}

public sealed record JournalObjective(string Id, string TextEn, bool Done, string? HintEn, ObjectiveTarget? Target);

/// <summary>One mission as the journal shows it.</summary>
public sealed record JournalEntry(MissionDef Mission, JournalStatus Status, bool Tracked, IReadOnlyList<JournalObjective> Objectives)
{
    public string Id => Mission.Id;

    /// <summary>The objective to do next, or null when the mission is done.</summary>
    public JournalObjective? Current => Status == JournalStatus.Done ? null : Objectives.FirstOrDefault(o => !o.Done);
}

/// <summary>
/// Builds the journal from mission flags. Only started missions appear. In an ordered mission the
/// player sees the steps done so far and the next one, never the ones after it.
/// </summary>
public static class Journal
{
    public static IReadOnlyList<JournalEntry> Build(StoryDirector story, IStoryState state)
    {
        var tracked = story.Tracked(state)?.Id;
        var active = new List<JournalEntry>();
        var done = new List<JournalEntry>();
        foreach (var m in story.Missions)
        {
            if (StoryDirector.IsDone(m, state))
                done.Add(Entry(m, JournalStatus.Done, false, state));
            else if (StoryDirector.IsActive(m, state))
                active.Add(Entry(m, JournalStatus.Active, m.Id == tracked, state));
        }

        // Tracked first, then the rest in content order (intro, main, side, job).
        return active.OrderByDescending(e => e.Tracked).Concat(done).ToList();
    }

    private static JournalEntry Entry(MissionDef m, JournalStatus status, bool tracked, IStoryState state)
    {
        var list = new List<JournalObjective>();
        foreach (var o in m.Objectives)
        {
            var isDone = status == JournalStatus.Done || StoryDirector.IsObjectiveDone(m, o, state);
            list.Add(new JournalObjective(o.Id, o.TextEn, isDone, o.HintEn, o.Target));
            if (!isDone && m.Ordered)
                break;
        }

        return new JournalEntry(m, status, tracked, list);
    }
}
