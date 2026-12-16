namespace OpenSandbox2D.Arena;

public sealed record ArenaMedalPopup(
    string Id,
    string Title,
    string Subtitle,
    string ColorKey,
    float Remaining,
    float Duration);

public sealed record ArenaCalloutAward(
    string Title,
    string WinnerName,
    string Detail);

/// <summary>
/// Arcade medal popup queue during matches + end-of-match Callout Awards.
/// Pure C# so medal logic is unit-testable and deterministic.
/// </summary>
public sealed class ArenaMedalTracker
{
    public const float PopupDuration = 2.3f;
    public const float MultiKillWindow = 4.0f;

    private readonly Queue<ArenaMedalPopup> _queue = new();
    private ArenaMedalPopup? _active;
    private bool _firstBloodClaimed;

    public ArenaMedalPopup? Active => _active;
    public int QueuedCount => _queue.Count;

    public void Reset()
    {
        _queue.Clear();
        _active = null;
        _firstBloodClaimed = false;
    }

    public void Step(float dt)
    {
        if (_active is not null)
        {
            var next = _active with { Remaining = _active.Remaining - dt };
            _active = next.Remaining > 0f ? next : null;
        }
        if (_active is null && _queue.Count > 0)
            _active = _queue.Dequeue();
    }

    public void Enqueue(string id, string title, string subtitle, string colorKey = "gold")
    {
        var popup = new ArenaMedalPopup(id, title, subtitle, colorKey, PopupDuration, PopupDuration);
        if (_active is null)
            _active = popup;
        else if (_queue.Count < 8)
            _queue.Enqueue(popup);
    }

    /// <summary>
    /// Evaluate medals earned by <paramref name="killer"/> on a kill. Only pushes popups when
    /// <paramref name="isLocalViewer"/> is true (still tracks First Blood globally).
    /// </summary>
    public void RecordKill(
        ArenaCombatant killer,
        ArenaCombatant victim,
        bool headshot,
        bool melee,
        bool directImpact,
        int victimPreviousStreak,
        bool gunGameDemotion,
        bool isLocalViewer)
    {
        bool firstBlood = !_firstBloodClaimed;
        _firstBloodClaimed = true;

        if (!isLocalViewer)
            return;

        if (firstBlood)
            Enqueue("first_blood", "FIRST BLOOD", "Opening elimination", "coral");

        if (gunGameDemotion || melee)
            Enqueue("humiliation", gunGameDemotion ? "HUMILIATION" : "EXECUTION",
                gunGameDemotion ? $"{victim.Name} demoted a tier!" : $"Melee takedown on {victim.Name}", "coral");

        if (directImpact)
            Enqueue("direct_impact", "DIRECT IMPACT", "Bullseye hit!", "gold");
        else if (headshot)
            Enqueue("headshot", "HEADSHOT", "Precision kill", "gold");

        if (killer.RapidKillCount == 2)
            Enqueue("double_kill", "DOUBLE KILL", "2 rapid kills", "sky");
        else if (killer.RapidKillCount == 3)
            Enqueue("triple_kill", "TRIPLE KILL", "3 rapid kills", "sky");
        else if (killer.RapidKillCount >= 4)
            Enqueue("multi_kill", "MULTI-KILL", $"{killer.RapidKillCount}x rapid kills!", "gold");

        if (killer.CurrentStreak == 5)
            Enqueue("killing_spree", "KILLING SPREE", "5 kills without dying", "gold");
        else if (killer.CurrentStreak == 10)
            Enqueue("ruthless", "RUTHLESS", "10 kill streak!", "coral");

        if (victimPreviousStreak >= 4)
            Enqueue("buzzkill", "BUZZKILL", $"Ended {victim.Name}'s {victimPreviousStreak}-streak", "sky");

        if (string.Equals(killer.LastKillerKey, victim.Key, StringComparison.OrdinalIgnoreCase))
        {
            Enqueue("revenge", "REVENGE", $"Paid back {victim.Name}", "olive");
            killer.LastKillerKey = null;
        }
    }

    /// <summary>Compute post-match Callout Awards from final scoreboard standings.</summary>
    public static IReadOnlyList<ArenaCalloutAward> BuildPostMatchAwards(
        IReadOnlyList<ArenaCombatant> combatants,
        ArenaModeKind mode)
    {
        if (combatants.Count == 0)
            return Array.Empty<ArenaCalloutAward>();

        var awards = new List<ArenaCalloutAward>();

        var mvp = mode == ArenaModeKind.GunGame
            ? combatants.OrderByDescending(c => c.GunGameTier).ThenByDescending(c => c.Kills).ThenBy(c => c.Deaths).First()
            : combatants.OrderByDescending(c => c.Kills).ThenBy(c => c.Deaths).First();
        awards.Add(new ArenaCalloutAward("MVP", mvp.Name,
            mode == ArenaModeKind.GunGame ? $"Tier {mvp.GunGameTier} · {mvp.Kills} kills" : $"{mvp.Kills} kills · {mvp.Deaths} deaths"));

        var sharpshooter = combatants.OrderByDescending(c => c.Headshots).ThenByDescending(c => c.Kills).First();
        if (sharpshooter.Headshots > 0)
            awards.Add(new ArenaCalloutAward("SHARPSHOOTER", sharpshooter.Name, $"{sharpshooter.Headshots} headshots"));

        var unstoppable = combatants.OrderByDescending(c => c.BestStreak).First();
        if (unstoppable.BestStreak >= 3)
            awards.Add(new ArenaCalloutAward("UNSTOPPABLE", unstoppable.Name, $"{unstoppable.BestStreak} best streak"));

        var demo = combatants.OrderByDescending(c => c.ExplosiveKills + c.MeleeKills).First();
        if (demo.ExplosiveKills > 0 || demo.MeleeKills > 0)
        {
            string title = demo.MeleeKills >= demo.ExplosiveKills ? "EXECUTIONER" : "DEMOLITION";
            string detail = demo.MeleeKills >= demo.ExplosiveKills
                ? $"{demo.MeleeKills} melee kills"
                : $"{demo.ExplosiveKills} explosive kills";
            awards.Add(new ArenaCalloutAward(title, demo.Name, detail));
        }

        var bestKd = combatants.OrderByDescending(c => c.KdRatio).ThenByDescending(c => c.Kills).First();
        if (bestKd.Kills > 0)
            awards.Add(new ArenaCalloutAward("BEST K/D", bestKd.Name, $"{bestKd.KdRatio:0.00} K/D"));

        return awards;
    }
}
