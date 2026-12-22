namespace OpenSandbox2D.Core;

/// <summary>A player's cash went up or down. <paramref name="AtCasino"/> while a casino table or slot screen is open.</summary>
public readonly record struct WalletChangedEvent(int PlayerId, int Delta, int Balance, bool AtCasino);

/// <summary>A player's health reached zero (outside Arena matches, which keep their own score).</summary>
public readonly record struct PlayerDownedEvent(int PlayerId);
