using OpenSandbox2D.Save;

namespace OpenSandbox2D.Achievements;

/// <summary>
/// Unlocks achievements per player id as stats change. Records stats into its own
/// <see cref="AchievementStatBook"/>; conditions read from <see cref="Source"/>, which is that book
/// unless another <see cref="IAchievementStatSource"/> (a game-wide stats system) is passed in. Pure.
/// </summary>
public sealed class AchievementTracker
{
    private readonly Dictionary<int, Dictionary<string, DateTime>> _unlocked = new();
    private readonly Func<DateTime> _utcNow;

    public AchievementTracker(AchievementCatalog catalog, IAchievementStatSource? source = null, Func<DateTime>? utcNow = null)
    {
        Catalog = catalog;
        Stats = new AchievementStatBook();
        Source = source ?? Stats;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public AchievementCatalog Catalog { get; }
    public AchievementStatBook Stats { get; }
    public IAchievementStatSource Source { get; }

    /// <summary>A player earned an achievement (not raised for unlocks restored from a save).</summary>
    public event Action<AchievementUnlock>? Unlocked;

    /// <summary>A player's stats or unlocks changed: time to persist.</summary>
    public event Action<int>? Changed;

    // ------------------------------------------------------------------ recording
    public void Add(int playerId, string stat, long amount = 1)
    {
        if (Stats.Add(playerId, stat, amount))
            AfterStat(playerId, stat);
    }

    public void RaiseTo(int playerId, string stat, long value)
    {
        if (Stats.RaiseTo(playerId, stat, value))
            AfterStat(playerId, stat);
    }

    public void AddDistinct(int playerId, string stat, string value)
    {
        if (Stats.AddDistinct(playerId, stat, value))
            AfterStat(playerId, stat);
    }

    private void AfterStat(int playerId, string stat)
    {
        Changed?.Invoke(playerId);
        foreach (var def in Catalog.UsingStat(stat))
            TryUnlockIfMet(playerId, def, notify: true);
    }

    /// <summary>Checks every achievement for a player, e.g. after an outside stat source changed.</summary>
    public IReadOnlyList<AchievementDef> Evaluate(int playerId, bool notify = true)
    {
        var earned = new List<AchievementDef>();
        foreach (var def in Catalog.All)
        {
            if (TryUnlockIfMet(playerId, def, notify))
                earned.Add(def);
        }

        return earned;
    }

    private bool TryUnlockIfMet(int playerId, AchievementDef def, bool notify) =>
        !IsUnlocked(playerId, def.Id) && def.Condition.IsMet(Source, playerId) && Grant(playerId, def, _utcNow(), notify);

    // ------------------------------------------------------------------ unlocks
    public bool IsUnlocked(int playerId, string id) =>
        _unlocked.TryGetValue(playerId, out var set) && set.ContainsKey(id);

    public int UnlockedCount(int playerId) =>
        _unlocked.TryGetValue(playerId, out var set) ? set.Keys.Count(k => Catalog.TryGet(k, out _)) : 0;

    /// <summary>Grants an achievement outright (debug console). False when unknown or already earned.</summary>
    public bool Unlock(int playerId, string id, bool notify = true) =>
        Catalog.TryGet(id, out var def) && !IsUnlocked(playerId, def.Id) && Grant(playerId, def, _utcNow(), notify);

    /// <summary>Takes one achievement back without touching stats (it may unlock again on the next matching event).</summary>
    public bool Relock(int playerId, string id)
    {
        if (!_unlocked.TryGetValue(playerId, out var set) || !Catalog.TryGet(id, out var def) || !set.Remove(def.Id))
            return false;
        Changed?.Invoke(playerId);
        return true;
    }

    /// <summary>Clears every unlock and stat for a player.</summary>
    public void Reset(int playerId)
    {
        _unlocked.Remove(playerId);
        Stats.Reset(playerId);
        Changed?.Invoke(playerId);
    }

    private bool Grant(int playerId, AchievementDef def, DateTime atUtc, bool notify)
    {
        if (!_unlocked.TryGetValue(playerId, out var set))
            _unlocked[playerId] = set = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        if (!set.TryAdd(def.Id, atUtc))
            return false;
        Changed?.Invoke(playerId);
        if (notify)
            Unlocked?.Invoke(new AchievementUnlock(playerId, def, atUtc));
        return true;
    }

    // ------------------------------------------------------------------ panel
    public IReadOnlyList<AchievementRow> Rows(int playerId)
    {
        _unlocked.TryGetValue(playerId, out var set);
        var rows = new List<AchievementRow>(Catalog.Count);
        foreach (var def in Catalog.All)
        {
            var target = def.Condition.AtLeast;
            var current = Math.Min(def.Condition.Current(Source, playerId), target);
            if (set is not null && set.TryGetValue(def.Id, out var at))
                rows.Add(new AchievementRow(def, true, at, target, target));
            else
                rows.Add(new AchievementRow(def, false, null, current, target));
        }

        return rows;
    }

    // ------------------------------------------------------------------ persistence
    public SavedAchievements Export(int playerId)
    {
        var data = new SavedAchievements
        {
            Stats = new Dictionary<string, long>(Stats.Values(playerId)),
            Distinct = new Dictionary<string, List<string>>(Stats.Sets(playerId))
        };
        if (_unlocked.TryGetValue(playerId, out var set))
        {
            data.Unlocked = set
                .OrderBy(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new SavedUnlock { Id = kv.Key, AtUtc = kv.Value })
                .ToList();
        }

        return data;
    }

    /// <summary>
    /// Restores a player from disk. Unknown ids are kept (an achievement may come back in a later build).
    /// Achievements the saved stats already satisfy unlock quietly.
    /// </summary>
    public void Import(int playerId, SavedAchievements data)
    {
        _unlocked.Remove(playerId);
        Stats.Restore(playerId, data.Stats, data.Distinct);
        var set = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var u in data.Unlocked)
        {
            if (!string.IsNullOrWhiteSpace(u.Id))
                set.TryAdd(u.Id.Trim(), u.AtUtc);
        }

        _unlocked[playerId] = set;
        Evaluate(playerId, notify: false);
    }
}
