namespace OpenSandbox2D.Story;

public enum JournalStatus
{
    Active,
    Done,

    /// <summary>Free play only: a replayable mission not started yet.</summary>
    Available
}

public sealed record JournalObjective(string Id, string TextEn, bool Done, string? HintEn, ObjectiveTarget? Target);

/// <summary>One mission as the journal shows it.</summary>
public sealed record JournalEntry(MissionDef Mission, JournalStatus Status, bool Tracked, IReadOnlyList<JournalObjective> Objectives)
{
    /// <summary>Free play: the journal offers to play this mission (again). Not started yet shows as <see cref="JournalStatus.Available"/>.</summary>
    public bool CanReplay { get; init; }

    public string Id => Mission.Id;

    /// <summary>The objective to do next, or null when the mission is done.</summary>
    public JournalObjective? Current => Status != JournalStatus.Active ? null : Objectives.FirstOrDefault(o => !o.Done);
}

/// <summary>
/// Builds the journal from mission flags. Only started missions appear. In an ordered mission the
/// player sees the steps done so far and the next one, never the ones after it.
/// </summary>
public static class Journal
{
    /// <param name="replays">Free play outside LAN: list missions with a <c>replay</c> even before they start,
    /// and mark finished ones as playable again.</param>
    public static IReadOnlyList<JournalEntry> Build(StoryDirector story, IStoryState state, bool replays = false)
    {
        var tracked = story.Tracked(state)?.Id;
        var active = new List<JournalEntry>();
        var available = new List<JournalEntry>();
        var done = new List<JournalEntry>();
        foreach (var m in story.Missions)
        {
            // Business jobs come from the owner's office and repeat daily: list them only while running.
            if (m.Group == MissionGroup.Business)
            {
                if (StoryDirector.IsActive(m, state))
                    active.Add(Entry(m, JournalStatus.Active, m.Id == tracked, state));
                continue;
            }

            var canReplay = replays && StoryDirector.CanReplay(m, state);
            if (StoryDirector.IsDone(m, state))
                done.Add(Entry(m, JournalStatus.Done, false, state) with { CanReplay = canReplay });
            else if (StoryDirector.IsActive(m, state))
                active.Add(Entry(m, JournalStatus.Active, m.Id == tracked, state));
            else if (canReplay)
                available.Add(Entry(m, JournalStatus.Available, false, state) with { CanReplay = true });
        }

        // Tracked first, then the rest in content order (intro, main, side, job).
        return active.OrderByDescending(e => e.Tracked).Concat(available).Concat(done).ToList();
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
