namespace OpenSandbox2D.Core;

// Things a player did, published on the EventBus for systems that keep score (achievements, stats).
// Pure records keyed by simulation player id; publishers send them once per real occurrence.

/// <summary>A player's attack killed an NPC (town resident, police officer or Arena bot).</summary>
public readonly record struct NpcKilledEvent(int PlayerId, string NpcId, string WeaponId, bool IsArenaBot, bool IsPolice);

/// <summary>A casino round settled and its result was shown. <see cref="Game"/> is "blackjack", "roulette" or "slots".</summary>
public readonly record struct CasinoRoundEvent(
    int PlayerId,
    string Game,
    int Bet,
    int Payout,
    bool NaturalBlackjack = false,
    bool ThreeSevens = false)
{
    /// <summary>Money gained on top of the stake; zero or negative for a push or a loss.</summary>
    public int Net => Payout - Bet;
}

/// <summary>What a purchase was bought from.</summary>
public enum PurchaseSource
{
    FurnitureShop,
    Stall
}

/// <summary>A player paid for an item at a shop counter or a market stall.</summary>
public readonly record struct PurchaseEvent(int PlayerId, string ItemId, int Price, PurchaseSource Source, int Count = 1);

/// <summary>
/// An Arena match reached its results screen with this player in it, published once per match.
/// <see cref="Rank"/> is 1 for first place; <see cref="Prize"/> is the payout total.
/// </summary>
public readonly record struct ArenaMatchFinishedEvent(
    int PlayerId,
    bool Won,
    int Kills,
    int Rank = 0,
    int Deaths = 0,
    int Prize = 0,
    bool BattleRoyale = false);

/// <summary>A story or free-play task was completed.</summary>
public readonly record struct MissionCompletedEvent(string MissionId);

/// <summary>A player confirmed a new haircut or outfit at a look shop.</summary>
public readonly record struct LookBoughtEvent(int PlayerId);

/// <summary>A player caught a critter (a chicken) by hand.</summary>
public readonly record struct CritterCaughtEvent(int PlayerId, string ItemId);
