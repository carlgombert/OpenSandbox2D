using OpenSandbox2D.Achievements;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Debug;
using OpenSandbox2D.Save;

namespace OpenSandbox2D;

/// <summary>
/// Achievements: definitions from content/data/achievements.json, a tracker fed by EventBus events,
/// profile-wide persistence (saves/achievements.json), the unlock toast and the debug console command.
/// Only the player at this machine (<see cref="LocalAchievementPlayer"/>) is saved and toasted.
/// </summary>
public partial class Game1
{
    private const int LocalAchievementPlayer = 0;
    private const float AchievementFlushSeconds = 4f;

    private AchievementTracker _achievements = new(AchievementCatalog.Empty);
    private AchievementListener? _achievementListener;
    private AchievementStore? _achievementStore;
    private bool _achievementsDirty;
    private float _achievementFlushTimer;
    private ArenaMatchState? _arenaResultReported;

    // ------------------------------------------------------------------ IFrontEndHost (achievements)
    public IReadOnlyList<AchievementRow> AchievementRows => _achievements.Rows(LocalAchievementPlayer);

    private void InitAchievements()
    {
        try
        {
            var catalog = AchievementCatalog.LoadFromFile(Path.Combine(_dataDir, "achievements.json"));
            _achievements = new AchievementTracker(catalog);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            _log.Error($"Achievements off: {ex.Message}");
            _achievements = new AchievementTracker(AchievementCatalog.Empty);
        }

        // The harness never touches the real profile.
        var root = _harness.RunMode == HarnessArgs.Mode.Interactive ? _savesDir : Path.Combine(_savesDir, "harness");
        _achievementStore = new AchievementStore(root);
        _achievements.Import(LocalAchievementPlayer, _achievementStore.Load());
        _achievements.Unlocked += OnAchievementUnlocked;
        _achievements.Changed += id =>
        {
            if (id == LocalAchievementPlayer)
                _achievementsDirty = true;
        };
        _achievementListener = new AchievementListener(_events, _achievements, LocalAchievementPlayer);
        _wardrobe.LookChanged += id => _events.Publish(new LookBoughtEvent(id));
        _console.OnAchievement = OnConsoleAchievement;
        _log.Info($"Achievements: {_achievements.UnlockedCount(LocalAchievementPlayer)}/{_achievements.Catalog.Count} unlocked");
    }

    private void OnAchievementUnlocked(AchievementUnlock unlock)
    {
        if (unlock.PlayerId != LocalAchievementPlayer)
            return;
        _gameHud.Toast(new HudToast($"Achievement unlocked: {unlock.Def.Title}", unlock.Def.Icon));
        _sfx?.Play(WorldSfx.PaperClose, 0.6f);
        _log.Info($"Achievement unlocked: {unlock.Def.Id}");
        FlushAchievements();   // an unlock is worth writing straight away
    }

    /// <summary>Writes progress a few seconds after it changes, so a burst of events is one write.</summary>
    private void TickAchievements(float dt)
    {
        if (!_achievementsDirty)
        {
            _achievementFlushTimer = 0f;
            return;
        }

        _achievementFlushTimer += dt;
        if (_achievementFlushTimer >= AchievementFlushSeconds)
            FlushAchievements();
    }

    private void FlushAchievements()
    {
        if (_achievementStore is null)
            return;
        _achievementsDirty = false;
        _achievementFlushTimer = 0f;
        try
        {
            _achievementStore.Save(_achievements.Export(LocalAchievementPlayer));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error($"Achievements save failed: {ex.Message}");
        }
    }

    private void DisposeAchievements()
    {
        if (_achievementsDirty)
            FlushAchievements();
        _achievements.Unlocked -= OnAchievementUnlocked;
        _achievementListener?.Dispose();
        _achievementListener = null;
    }

    /// <summary>Once per match, when it reaches the scoreboard.</summary>
    private void ReportArenaResult(ArenaMatchState match)
    {
        if (ReferenceEquals(_arenaResultReported, match))
            return;
        _arenaResultReported = match;
        var local = match.FindPlayer(LocalArenaSimId);
        _events.Publish(new ArenaMatchFinishedEvent(
            LocalAchievementPlayer,
            match.LocalWon,
            local?.Kills ?? 0,
            Rank: match.LocalRank,
            Deaths: local?.Deaths ?? 0,
            Prize: match.LocalPayout.Total,
            BattleRoyale: match.Config.IsBattleRoyale));
    }

    /// <summary><c>ach list | unlock &lt;id|all&gt; | lock &lt;id&gt; | reset | stat &lt;name&gt; [amount]</c></summary>
    private string OnConsoleAchievement(string[] args)
    {
        const string usage = "usage: ach list | unlock <id|all> | lock <id> | reset | stat <name> [amount]";
        if (args.Length == 0)
            return usage;
        var pid = LocalAchievementPlayer;
        var cat = _achievements.Catalog;
        switch (args[0].ToLowerInvariant())
        {
            case "list":
            {
                var locked = cat.All.Where(d => !_achievements.IsUnlocked(pid, d.Id)).Select(d => d.Id).ToList();
                foreach (var row in _achievements.Rows(pid))
                    _log.Info($"ach {row.Def.Id}: {(row.Unlocked ? "unlocked" : $"{row.Current}/{row.Target} {row.Def.Condition.Stat}")}");
                return $"{_achievements.UnlockedCount(pid)}/{cat.Count} unlocked; locked: {string.Join(' ', locked.Take(8))}{(locked.Count > 8 ? " ..." : "")}";
            }
            case "unlock" when args.Length >= 2 && args[1].Equals("all", StringComparison.OrdinalIgnoreCase):
            {
                var n = cat.All.Count(d => _achievements.Unlock(pid, d.Id, notify: false));
                FlushAchievements();
                return $"unlocked {n} achievement(s)";
            }
            case "unlock" when args.Length >= 2:
                if (!cat.TryGet(args[1], out var def))
                    return $"unknown achievement '{args[1]}'";
                return _achievements.Unlock(pid, def.Id) ? $"unlocked {def.Id}" : $"{def.Id} already unlocked";
            case "lock" when args.Length >= 2:
            {
                var ok = _achievements.Relock(pid, args[1]);
                FlushAchievements();
                return ok ? $"locked {args[1]}" : $"'{args[1]}' is not unlocked";
            }
            case "reset":
                _achievements.Reset(pid);
                FlushAchievements();
                return "achievements and their stats cleared";
            case "stat" when args.Length >= 2:
            {
                var amount = args.Length >= 3 && long.TryParse(args[2], out var a) ? Math.Max(1, a) : 1;
                _achievements.Add(pid, args[1], amount);
                return $"{args[1]} = {_achievements.Source.Get(pid, args[1])}";
            }
            default:
                return usage;
        }
    }
}
