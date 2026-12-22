using OpenSandbox2D.Core;

namespace OpenSandbox2D.Scenes;

/// <summary>What the game stats need from the world: where money changes hands, and purchases.</summary>
public sealed partial class WorldScene
{
    /// <summary>A blackjack, roulette or slot screen is open: cash moving now is a bet or a payout.</summary>
    public bool IsAtCasinoGame =>
        (_blackjackMode && _blackjackScreen is not null) ||
        (_rouletteMode && _rouletteScreen is not null) ||
        (_slotsMode && _slotScreen is not null);

    private bool _statsWasDead;

    private void PublishBought(string itemId) => _events.Publish(new ItemBoughtEvent(_player.PlayerId, itemId, 1));

    /// <summary>
    /// Called before a dead player is respawned: counts the moment health reaches zero once, including the
    /// "downed" states that keep the player on the floor for a while. Arena matches keep their own deaths.
    /// </summary>
    private void NoteDeathForStats()
    {
        var dead = _player.Health.IsDead;
        if (dead && !_statsWasDead && !IsArenaMatchActive)
            _events.Publish(new PlayerDownedEvent(_player.PlayerId));
        _statsWasDead = dead;
    }
}
