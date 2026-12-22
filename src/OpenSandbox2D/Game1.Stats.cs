using OpenSandbox2D.Arena;
using OpenSandbox2D.Core;
using OpenSandbox2D.Save;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Stats;

namespace OpenSandbox2D;

/// <summary>
/// Game stats glue: loads the stat catalog, feeds the recorder per-frame samples (distance, play time, cash),
/// reports wallet changes and finished Arena matches on the event bus, and moves stats in and out of saves.
/// The counting itself is <see cref="StatsRecorder"/>; the screen is <see cref="Ui.Menus.StatsScreen"/>.
/// </summary>
public partial class Game1
{
    /// <summary>The player at this keyboard. Remote LAN players are counted under their sim ids, not saved.</summary>
    private const int LocalStatsPlayer = 0;

    /// <summary>A jump bigger than this in one frame is a warp or respawn, not walking.</summary>
    private const float MaxStepPixels = 48f;

    private StatsBook _statsBook = null!;
    private StatsRecorder _statsRecorder = null!;
    private string _statsMap = "";
    private float _statsX, _statsY;
    private ArenaMatchState? _statsArenaCounted;

    /// <summary>Read-only stats for other systems (achievements) and the stats screen.</summary>
    public IStatsSource StatsSource => _statsBook;

    public StatsView StatsView => new(_statsBook.Catalog, _statsBook, LocalStatsPlayer);

    private void InitStats()
    {
        var catalog = StatCatalog.LoadFromFile(Path.Combine(_dataDir, "stats.json"));
        _statsBook = new StatsBook(catalog);
        _statsRecorder = new StatsRecorder(_statsBook, _events) { LocalPlayerId = LocalStatsPlayer };
        _wallet.Changed += delta => _events.Publish(new WalletChangedEvent(
            LocalStatsPlayer, delta, _wallet.Balance, _scenes.Current is WorldScene { IsAtCasinoGame: true }));
        _log.Info($"Stats: {catalog.Stats.Count} stats in {catalog.Categories.Count} categories");
    }

    /// <summary>Once per gameplay frame (not while paused). <paramref name="realDt"/> is unscaled, like the play clock.</summary>
    private void TickStats(float realDt)
    {
        if (_scenes.Current is not WorldScene world)
            return;

        _statsRecorder.InArenaMatch = IsArenaMatchRunning;
        var p = world.Player;
        var moved = 0.0;
        if (string.Equals(_statsMap, world.Map.Id, StringComparison.OrdinalIgnoreCase) && !_cutscene.Active && !world.IsDetained)
        {
            var dx = p.X - _statsX;
            var dy = p.Y - _statsY;
            var step = MathF.Sqrt(dx * dx + dy * dy);
            if (step <= MaxStepPixels)
                moved = step;
        }

        _statsMap = world.Map.Id;
        _statsX = p.X;
        _statsY = p.Y;
        _statsRecorder.Sample(LocalStatsPlayer, moved, _cutscene.Active ? 0 : realDt, _clock.Day, _wallet.Balance);
        CountFinishedArenaMatch();
    }

    /// <summary>The first frame an Arena match shows its results, count it once for the local player.</summary>
    private void CountFinishedArenaMatch()
    {
        if (_arenaMatch is not { Phase: ArenaMatchPhase.PostMatch } match || ReferenceEquals(match, _statsArenaCounted))
            return;
        _statsArenaCounted = match;
        if (match.FindPlayer(LocalArenaSimId) is not { } local)
            return;
        var won = match.Config.HasTeams
            ? match.WinningTeam != ArenaTeam.None && local.Team == match.WinningTeam
            : string.Equals(match.WinningCombatantKey, local.Key, StringComparison.OrdinalIgnoreCase);
        _events.Publish(new ArenaMatchFinishedEvent(LocalStatsPlayer, won, local.Kills, local.Deaths, match.LocalPayout.Total));
    }

    /// <summary>New game: everyone starts from zero.</summary>
    private void ResetStats()
    {
        _statsBook.Clear();
        _statsRecorder.Reset();
        _statsMap = "";
        _statsArenaCounted = null;
    }

    /// <summary>Loading a save. Saves from before stats existed still know how long they were played.</summary>
    private void RestoreStats(SaveData data)
    {
        ResetStats();
        _statsBook.Import(LocalStatsPlayer, StatsSeed.FromSave(data.GameStats, data.PlaySeconds, data.Day));
    }

    private Dictionary<string, double> CaptureStats() => _statsBook.Export(LocalStatsPlayer);

    /// <summary>Harness only (<c>--menu pause:stats</c>): sample numbers so the screen has something to show.</summary>
    private void SeedHarnessStats()
    {
        foreach (var (id, value) in new (string, double)[]
                 {
                     (StatIds.TimePlayed, 2 * 3600 + 13 * 60), (StatIds.DaysReached, 3), (StatIds.DistanceWalked, 16 * 4870),
                     (StatIds.TrainRides, 6), (StatIds.NightsSlept, 2), (StatIds.MoneyEarned, 1830), (StatIds.MoneySpent, 940),
                     (StatIds.CashPeak, 1240), (StatIds.ItemsBought, 17), (StatIds.ShotsFired, 212), (StatIds.HitsLanded, 64),
                     (StatIds.PeopleKilled, 9), (StatIds.HeadshotKills, 3), (StatIds.Deaths, 2), (StatIds.DamageTaken, 310)
                 })
            _statsBook.Record(LocalStatsPlayer, id, value);
    }
}
