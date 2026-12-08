namespace FreeTown.Casino;

public enum BlackjackPhase
{
    Betting,
    PlayerTurn,
    DealerTurn,
    Settled
}

public enum BlackjackOutcome
{
    None,
    PlayerBlackjack,
    DealerBlackjack,
    PlayerWin,
    DealerWin,
    Push,
    PlayerBust,
    DealerBust
}
