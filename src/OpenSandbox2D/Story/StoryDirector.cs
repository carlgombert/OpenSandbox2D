namespace OpenSandbox2D.Story;

public abstract record StoryNotice;

public sealed record MissionStartedNotice(MissionDef Mission) : StoryNotice;

public sealed record ObjectiveDoneNotice(MissionDef Mission, MissionObjective Objective) : StoryNotice;

public sealed record MissionCompletedNotice(MissionDef Mission) : StoryNotice;

/// <summary>What one <see cref="StoryDirector.Update"/> changed: journal notices and effects the host must apply.</summary>
public sealed class StoryUpdate
{
    public List<StoryNotice> Notices { get; } = new();

    /// <summary>Non-flag effects (items, cutscenes, toasts). Flag effects are already applied.</summary>
    public List<StoryEffect> HostEffects { get; } = new();

    public bool IsEmpty => Notices.Count == 0 && HostEffects.Count == 0;
}

/// <summary>
/// Pure story logic. Missions observe the world through conditions and latch progress into flags;
/// beats decide which cutscene the world plays next. The host calls <see cref="Update"/> and
/// <see cref="NextBeat"/> only while the player is free (no cutscene, dialogue or menu), so a
/// story event never interrupts another one.
/// </summary>
public sealed class StoryDirector
{
    private const int MaxPasses = 8;

    private readonly List<MissionDef> _missions;
    private readonly List<StoryBeat> _beats;
    private string? _focusId;

    public StoryDirector(IEnumerable<MissionDef> missions, IEnumerable<StoryBeat> beats)
    {
        _missions = missions.ToList();
        _beats = beats.ToList();
        var dup = _missions.GroupBy(m => m.Id, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null)
            throw new InvalidDataException($"Duplicate mission id '{dup.Key}'.");
    }

    public IReadOnlyList<MissionDef> Missions => _missions;
    public IReadOnlyList<StoryBeat> Beats => _beats;

    /// <summary>What runs in a free-play save: only the missions and beats marked <c>"freePlay": true</c>.</summary>
    public StoryDirector FreePlayOnly() => new(_missions.Where(m => m.FreePlay), _beats.Where(b => b.FreePlay));

    /// <summary>Forget the journal focus (new game, load).</summary>
    public void ResetFocus() => _focusId = null;

    public MissionDef? Find(string id) => _missions.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal));

    public static bool IsActive(MissionDef m, IStoryState s) => s.HasFlag(m.ActiveFlag) && !s.HasFlag(m.DoneFlag);

    public static bool IsDone(MissionDef m, IStoryState s) => s.HasFlag(m.DoneFlag);

    public static bool IsObjectiveDone(MissionDef m, MissionObjective o, IStoryState s) => s.HasFlag(m.ObjectiveFlag(o.Id));

    /// <summary>Objectives the journal shows now: the next one if ordered, every open one if not.</summary>
    public static IReadOnlyList<MissionObjective> OpenObjectives(MissionDef m, IStoryState s)
    {
        var open = m.Objectives.Where(o => !IsObjectiveDone(m, o, s));
        return m.Ordered ? open.Take(1).ToList() : open.ToList();
    }

    /// <summary>The mission the HUD tracks: the one that last started or moved, else the first active one.</summary>
    public MissionDef? Tracked(IStoryState s)
    {
        if (_focusId is not null && Find(_focusId) is { } focus && IsActive(focus, s))
            return focus;
        return _missions
            .Where(m => IsActive(m, s))
            .OrderBy(m => m.Group)
            .FirstOrDefault();
    }

    public void Focus(string missionId) => _focusId = missionId;

    /// <summary>The journal may offer to (re)play <paramref name="m"/>: it has a replay and is not running now.</summary>
    public static bool CanReplay(MissionDef m, IStoryState s) => m.Replay is not null && !IsActive(m, s);

    /// <summary>
    /// Puts <paramref name="m"/> back to before it started: clears its own flags and its replay's
    /// <see cref="MissionReplay.Clear"/> list, then runs the replay's start effects. Flag effects are applied
    /// here; the host applies the returned ones. The next <see cref="Update"/> starts the mission again.
    /// </summary>
    public StoryUpdate Replay(MissionDef m, IStoryState s)
    {
        var result = new StoryUpdate();
        if (m.Replay is not { } replay)
            return result;

        s.ClearFlag(m.ActiveFlag);
        s.ClearFlag(m.DoneFlag);
        foreach (var o in m.Objectives)
            s.ClearFlag(m.ObjectiveFlag(o.Id));
        foreach (var flag in replay.Clear.Where(f => !f.EndsWith('*')))
            s.ClearFlag(flag);
        foreach (var flag in s.Flags.Where(replay.Clears).ToList())
            s.ClearFlag(flag);

        _focusId = m.Id;
        Apply(replay.Start, s, result);
        return result;
    }

    /// <summary>Starts missions whose start holds, latches objectives, completes missions. Repeats until stable.</summary>
    public StoryUpdate Update(IStoryState s)
    {
        var result = new StoryUpdate();
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            var changed = false;
            foreach (var m in _missions)
            {
                if (IsDone(m, s))
                    continue;

                if (!s.HasFlag(m.ActiveFlag))
                {
                    if (!m.Start.Evaluate(s))
                        continue;
                    s.SetFlag(m.ActiveFlag);
                    _focusId = m.Id;
                    result.Notices.Add(new MissionStartedNotice(m));
                    Apply(m.OnStart, s, result);
                    changed = true;
                }

                foreach (var o in m.Objectives)
                {
                    if (IsObjectiveDone(m, o, s))
                        continue;
                    if (!o.Done.Evaluate(s))
                    {
                        if (m.Ordered)
                            break;
                        continue;
                    }

                    s.SetFlag(m.ObjectiveFlag(o.Id));
                    _focusId = m.Id;
                    result.Notices.Add(new ObjectiveDoneNotice(m, o));
                    changed = true;
                }

                if (m.Objectives.All(o => IsObjectiveDone(m, o, s)))
                {
                    s.SetFlag(m.DoneFlag);
                    s.ClearFlag(m.ActiveFlag);
                    if (_focusId == m.Id)
                        _focusId = null;
                    result.Notices.Add(new MissionCompletedNotice(m));
                    Apply(m.OnComplete, s, result);
                    changed = true;
                }
            }

            if (!changed)
                break;
        }

        return result;
    }

    /// <summary>
    /// The first beat that may fire now, in file order. Marks it fired and applies its flag effects;
    /// the host plays <see cref="StoryBeat.Cutscene"/> and the returned host effects.
    /// </summary>
    public StoryBeat? NextBeat(IStoryState s, out IReadOnlyList<StoryEffect> hostEffects)
    {
        hostEffects = Array.Empty<StoryEffect>();
        foreach (var b in _beats)
        {
            if (!b.Repeat && s.HasFlag(b.FiredFlag))
                continue;
            if (!b.When.Evaluate(s))
                continue;

            s.SetFlag(b.FiredFlag);
            var update = new StoryUpdate();
            Apply(b.Effects, s, update);
            hostEffects = update.HostEffects;
            return b;
        }

        return null;
    }

    private static void Apply(IEnumerable<StoryEffect> effects, IStoryState s, StoryUpdate into)
    {
        foreach (var e in effects)
        {
            switch (e)
            {
                case SetFlagEffect set:
                    s.SetFlag(set.Flag);
                    break;
                case ClearFlagEffect clear:
                    s.ClearFlag(clear.Flag);
                    break;
                case AddStatEffect stat:
                    s.AddStat(stat.StatId, stat.Delta);
                    break;
                default:
                    into.HostEffects.Add(e);
                    break;
            }
        }
    }
}
