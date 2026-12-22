using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Police;

namespace OpenSandbox2D.Stats;

/// <summary>
/// Listens to game events on the <see cref="EventBus"/> and counts them into a <see cref="StatsBook"/>, keyed by
/// the player each event is about. Events that name no player count for <see cref="LocalPlayerId"/>. Pure C#.
/// </summary>
public sealed class StatsRecorder
{
    private readonly StatsBook _book;
    private readonly Dictionary<int, int> _stars = new();

    public StatsRecorder(StatsBook book, EventBus events)
    {
        _book = book;
        events.Subscribe<CombatEvent>(OnCombat);
        events.Subscribe<PoliceEvent>(OnPolice);
        events.Subscribe<DetentionRequest>(OnDetention);
        events.Subscribe<StartRideRequest>(_ => _book.Record(LocalPlayerId, StatIds.TrainRides));
        events.Subscribe<SleepRequest>(e => _book.Record(e.PlayerId, StatIds.NightsSlept));
        events.Subscribe<FishCaughtEvent>(e => _book.Record(LocalPlayerId, e.Junk ? StatIds.JunkCaught : StatIds.FishCaught));
        events.Subscribe<FishSoldEvent>(OnFishSold);
        events.Subscribe<FactoryShiftSettledEvent>(OnShift);
        events.Subscribe<WalletChangedEvent>(OnWallet);
        events.Subscribe<ItemBoughtEvent>(e => _book.Record(e.PlayerId, StatIds.ItemsBought, Math.Max(1, e.Count)));
        events.Subscribe<PlayerDownedEvent>(e => _book.Record(e.PlayerId, StatIds.Deaths));
        events.Subscribe<ArenaMatchFinishedEvent>(OnArena);
    }

    /// <summary>The player at this machine's keyboard.</summary>
    public int LocalPlayerId { get; set; }

    /// <summary>While an Arena match runs its gunfire is the match's score, not the town's.</summary>
    public bool InArenaMatch { get; set; }

    /// <summary>Per frame: how far the player moved on foot, how long they played, the day and their cash.</summary>
    public void Sample(int playerId, double movedPixels, double playedSeconds, int day, int cash)
    {
        if (movedPixels > 0)
            _book.Record(playerId, StatIds.DistanceWalked, movedPixels);
        if (playedSeconds > 0)
            _book.Record(playerId, StatIds.TimePlayed, playedSeconds);
        _book.Record(playerId, StatIds.DaysReached, day);
        _book.Record(playerId, StatIds.CashPeak, cash);
    }

    /// <summary>New game or load: forget the wanted levels last seen.</summary>
    public void Reset() => _stars.Clear();

    private void OnCombat(CombatEvent e)
    {
        if (e.Remote || InArenaMatch || e.Npc is { IsArenaBot: true })
            return;

        if (e.Kind is CombatEventKind.PlayerHit or CombatEventKind.PlayerKilled)
        {
            if (e.Player is { } victim && !e.Deferred && e.Damage > 0)
                _book.Record(victim.PlayerId, StatIds.DamageTaken, e.Damage);
            return;
        }

        var owner = e.OwnerPlayerId >= 0 ? e.OwnerPlayerId : e.FromPlayer ? LocalPlayerId : -1;
        if (owner < 0)
            return;

        switch (e.Kind)
        {
            case CombatEventKind.Shot:
                _book.Record(owner, StatIds.ShotsFired);
                break;
            case CombatEventKind.MeleeSlash:
                _book.Record(owner, StatIds.MeleeSwings);
                break;
            case CombatEventKind.SoftTargetHit:
                _book.Record(owner, StatIds.AnimalsHit);
                break;
            case CombatEventKind.NpcHit when !e.PostMortem:
                _book.Record(owner, StatIds.HitsLanded);
                break;
            case CombatEventKind.NpcKilled when !e.PostMortem:
                _book.Record(owner, StatIds.HitsLanded);
                _book.Record(owner, StatIds.PeopleKilled);
                if (e.HitZone == HitZone.Head)
                    _book.Record(owner, StatIds.HeadshotKills);
                if (e.Npc is { IsPolice: true })
                    _book.Record(owner, StatIds.OfficersKilled);
                break;
        }
    }

    private void OnPolice(PoliceEvent e)
    {
        var before = _stars.TryGetValue(e.PlayerId, out var s) ? s : 0;
        switch (e.Kind)
        {
            case PoliceEventKind.StarRaised:
                if (before == 0 && e.Stars > 0)
                    _book.Record(e.PlayerId, StatIds.TimesWanted);
                _book.Record(e.PlayerId, StatIds.PeakWanted, e.Stars);
                _stars[e.PlayerId] = e.Stars;
                break;
            case PoliceEventKind.StarDropped:
                _stars[e.PlayerId] = e.Stars;
                break;
            case PoliceEventKind.Escaped:
                if (before > 0)
                    _book.Record(e.PlayerId, StatIds.Escapes);
                _stars[e.PlayerId] = 0;
                break;
            case PoliceEventKind.Arrested:
            case PoliceEventKind.Surrendered:
                _stars[e.PlayerId] = 0;
                break;
        }
    }

    private void OnDetention(DetentionRequest e)
    {
        _book.Record(e.PlayerId, e.Surrendered ? StatIds.Surrenders : StatIds.Arrests);
        if (e.Fine > 0)
            _book.Record(e.PlayerId, StatIds.FinesPaid, e.Fine);
        _stars[e.PlayerId] = 0;
    }

    private void OnFishSold(FishSoldEvent e)
    {
        _book.Record(LocalPlayerId, StatIds.FishSold, e.FishCount);
        _book.Record(LocalPlayerId, StatIds.FishIncome, e.TotalPaid);
    }

    private void OnShift(FactoryShiftSettledEvent e)
    {
        _book.Record(LocalPlayerId, StatIds.ShiftsWorked);
        _book.Record(LocalPlayerId, StatIds.FactoryWages, e.TotalPaid);
    }

    private void OnWallet(WalletChangedEvent e)
    {
        if (e.Delta == 0)
            return;
        if (e.AtCasino)
        {
            if (e.Delta < 0)
            {
                _book.Record(e.PlayerId, StatIds.CasinoBets);
                _book.Record(e.PlayerId, StatIds.CasinoWagered, -e.Delta);
            }
            else
            {
                _book.Record(e.PlayerId, StatIds.CasinoPaidOut, e.Delta);
                _book.Record(e.PlayerId, StatIds.CasinoBiggestPayout, e.Delta);
            }
            return;
        }

        _book.Record(e.PlayerId, e.Delta > 0 ? StatIds.MoneyEarned : StatIds.MoneySpent, Math.Abs(e.Delta));
    }

    private void OnArena(ArenaMatchFinishedEvent e)
    {
        _book.Record(e.PlayerId, StatIds.ArenaMatches);
        if (e.Won)
            _book.Record(e.PlayerId, StatIds.ArenaWins);
        _book.Record(e.PlayerId, StatIds.ArenaKills, e.Kills);
        _book.Record(e.PlayerId, StatIds.ArenaDeaths, e.Deaths);
        _book.Record(e.PlayerId, StatIds.ArenaBestKills, e.Kills);
        _book.Record(e.PlayerId, StatIds.ArenaPrize, e.Prize);
    }
}
