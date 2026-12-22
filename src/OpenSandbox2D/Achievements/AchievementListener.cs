using OpenSandbox2D.Core;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Police;

namespace OpenSandbox2D.Achievements;

/// <summary>
/// Turns game events on the <see cref="EventBus"/> into achievement stats. Events that carry a player id
/// are recorded for that player; the rest (fishing, rides, story) happen to the player at this machine,
/// <see cref="LocalPlayerId"/>. Pure.
/// </summary>
public sealed class AchievementListener : IDisposable
{
    private readonly EventBus _bus;
    private readonly AchievementTracker _tracker;
    private readonly List<Action> _unsubscribe = new();

    public AchievementListener(EventBus bus, AchievementTracker tracker, int localPlayerId = 0)
    {
        _bus = bus;
        _tracker = tracker;
        LocalPlayerId = localPlayerId;

        On<StartRideRequest>(OnRide);
        On<FishCaughtEvent>(OnFishCaught);
        On<FishSoldEvent>(e => _tracker.Add(LocalPlayerId, AchievementStats.FishSold, e.FishCount));
        On<FactoryShiftSettledEvent>(OnShift);
        On<AquariumDefenseCompletedEvent>(_ => _tracker.Add(LocalPlayerId, AchievementStats.AquariumDefenses));
        On<NpcKilledEvent>(OnNpcKilled);
        On<CasinoRoundEvent>(OnCasinoRound);
        On<PurchaseEvent>(OnPurchase);
        On<ArenaMatchFinishedEvent>(OnArenaMatch);
        On<PoliceEvent>(OnPolice);
        On<MissionCompletedEvent>(_ => _tracker.Add(LocalPlayerId, AchievementStats.MissionsCompleted));
        On<LookBoughtEvent>(e => _tracker.Add(e.PlayerId, AchievementStats.LooksBought));
        On<CritterCaughtEvent>(e => _tracker.Add(e.PlayerId, AchievementStats.CrittersCaught));
    }

    public int LocalPlayerId { get; }

    private void On<T>(Action<T> handler)
    {
        _bus.Subscribe(handler);
        _unsubscribe.Add(() => _bus.Unsubscribe(handler));
    }

    private void OnRide(StartRideRequest e)
    {
        _tracker.Add(LocalPlayerId, AchievementStats.TrainRides);
        _tracker.AddDistinct(LocalPlayerId, AchievementStats.StationsVisited, e.ToStationId);
    }

    private void OnFishCaught(FishCaughtEvent e)
    {
        if (!e.Junk)
            _tracker.Add(LocalPlayerId, AchievementStats.FishCaught);
    }

    private void OnShift(FactoryShiftSettledEvent e)
    {
        // Sent home or walked off: the shift was not finished.
        if (e.Reason == ShiftEndReason.TimeUp)
            _tracker.Add(LocalPlayerId, AchievementStats.FactoryShifts);
    }

    private void OnNpcKilled(NpcKilledEvent e)
    {
        if (e.IsArenaBot)
            return;   // Arena kills are counted from the match result
        _tracker.Add(e.PlayerId, AchievementStats.TownKills);
    }

    private void OnCasinoRound(CasinoRoundEvent e)
    {
        _tracker.Add(e.PlayerId, AchievementStats.CasinoRounds);
        if (e.Net > 0)
        {
            _tracker.Add(e.PlayerId, AchievementStats.CasinoWins);
            _tracker.RaiseTo(e.PlayerId, AchievementStats.CasinoBestWin, e.Net);
        }

        if (e.NaturalBlackjack)
            _tracker.Add(e.PlayerId, AchievementStats.BlackjackNaturals);
        if (e.ThreeSevens)
            _tracker.Add(e.PlayerId, AchievementStats.SlotsThreeSevens);
    }

    private void OnPurchase(PurchaseEvent e)
    {
        _tracker.Add(e.PlayerId, AchievementStats.Purchases);
        if (e.Source == PurchaseSource.FurnitureShop)
            _tracker.Add(e.PlayerId, AchievementStats.FurnitureBought);
    }

    private void OnArenaMatch(ArenaMatchFinishedEvent e)
    {
        _tracker.Add(e.PlayerId, AchievementStats.ArenaMatches);
        _tracker.Add(e.PlayerId, AchievementStats.ArenaKills, e.Kills);
        if (!e.Won)
            return;
        _tracker.Add(e.PlayerId, AchievementStats.ArenaWins);
        if (e.BattleRoyale)
            _tracker.Add(e.PlayerId, AchievementStats.RoyaleWins);
    }

    private void OnPolice(PoliceEvent e)
    {
        switch (e.Kind)
        {
            case PoliceEventKind.StarRaised:
                _tracker.RaiseTo(e.PlayerId, AchievementStats.WantedStars, e.Stars);
                break;
            case PoliceEventKind.Escaped:
                _tracker.Add(e.PlayerId, AchievementStats.PoliceEscapes);
                break;
            case PoliceEventKind.Arrested:
            case PoliceEventKind.Surrendered:
                _tracker.Add(e.PlayerId, AchievementStats.PoliceArrests);
                break;
        }
    }

    public void Dispose()
    {
        foreach (var u in _unsubscribe)
            u();
        _unsubscribe.Clear();
    }
}
