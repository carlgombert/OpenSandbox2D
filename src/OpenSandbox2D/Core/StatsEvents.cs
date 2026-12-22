namespace OpenSandbox2D.Core;

/// <summary>A player's cash went up or down. <paramref name="AtCasino"/> while a casino table or slot screen is open.</summary>
public readonly record struct WalletChangedEvent(int PlayerId, int Delta, int Balance, bool AtCasino);

/// <summary>A player bought something at a shop counter or street stall.</summary>
public readonly record struct ItemBoughtEvent(int PlayerId, string ItemId, int Count);

/// <summary>A player's health reached zero (outside Arena matches, which keep their own score).</summary>
public readonly record struct PlayerDownedEvent(int PlayerId);

/// <summary>An Arena match reached its results screen for this player.</summary>
public readonly record struct ArenaMatchFinishedEvent(int PlayerId, bool Won, int Kills, int Deaths, int Prize);
