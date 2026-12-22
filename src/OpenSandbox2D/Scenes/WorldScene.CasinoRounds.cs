using OpenSandbox2D.Casino;
using OpenSandbox2D.Core;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Publishes a <see cref="CasinoRoundEvent"/> once per settled round, when its result is on screen
/// (or the table was left mid-animation), so nothing announces a win before the reels or cards show it.
/// </summary>
public sealed partial class WorldScene
{
    private int _reportedBlackjackRound;
    private int _reportedRouletteRound;
    private int _reportedSlotsRound;

    private void ReportCasinoRounds()
    {
        if (_blackjack is { Phase: BlackjackPhase.Settled } bj && bj.Round != _reportedBlackjackRound &&
            (!_blackjackMode || _blackjackScreen is not { ResultShown: false }))
        {
            _reportedBlackjackRound = bj.Round;
            _events.Publish(new CasinoRoundEvent(_player.PlayerId, "blackjack", bj.Bet, bj.LastPayout,
                NaturalBlackjack: bj.Outcome == BlackjackOutcome.PlayerBlackjack));
        }

        if (_roulette is { Phase: RoulettePhase.Settled } ro && ro.Round != _reportedRouletteRound &&
            (!_rouletteMode || _rouletteScreen is not { ResultShown: false }))
        {
            _reportedRouletteRound = ro.Round;
            _events.Publish(new CasinoRoundEvent(_player.PlayerId, "roulette", ro.Bet, ro.LastPayout));
        }

        if (_slots is { Phase: SlotPhase.Settled } sl && sl.Round != _reportedSlotsRound &&
            (!_slotsMode || _slotScreen is not { ResultShown: false }))
        {
            _reportedSlotsRound = sl.Round;
            var sevens = sl.Wins.Any(w => w.Symbol == SlotSymbol.Seven && w.Count == 3);
            _events.Publish(new CasinoRoundEvent(_player.PlayerId, "slots", sl.Bet, sl.LastPayout, ThreeSevens: sevens));
        }
    }
}
