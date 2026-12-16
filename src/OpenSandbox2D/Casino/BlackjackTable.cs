using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Casino;

/// <summary>Host-side blackjack. Pure C# — no MonoGame types.</summary>
public sealed class BlackjackTable
{
    private readonly Shoe _shoe;
    private readonly float _blackjackPayout;

    public int MinBet { get; }
    public int MaxBet { get; }
    public int Bet { get; private set; }
    public BlackjackPhase Phase { get; private set; } = BlackjackPhase.Betting;
    public BlackjackOutcome Outcome { get; private set; }
    public int LastPayout { get; private set; }
    public BlackjackHand Player { get; } = new();
    public BlackjackHand Dealer { get; } = new();
    public bool DealerHoleRevealed { get; private set; }
    /// <summary>Increments on every deal so views can restart their dealing animation.</summary>
    public int Round { get; private set; }
    public bool Doubled { get; private set; }

    public BlackjackTable(int minBet, int maxBet, float blackjackPayout = 1.5f, int decks = 4, Random? rng = null)
    {
        if (minBet < 1)
            throw new ArgumentOutOfRangeException(nameof(minBet));
        if (maxBet < minBet)
            throw new ArgumentOutOfRangeException(nameof(maxBet));
        MinBet = minBet;
        MaxBet = maxBet;
        _blackjackPayout = blackjackPayout;
        _shoe = new Shoe(decks, rng);
    }

    /// <summary>Test constructor with a scripted shoe.</summary>
    public BlackjackTable(int minBet, int maxBet, Shoe shoe, float blackjackPayout = 1.5f)
    {
        MinBet = minBet;
        MaxBet = maxBet;
        _blackjackPayout = blackjackPayout;
        _shoe = shoe;
    }

    public bool TryDeal(Wallet wallet, int bet)
    {
        if (Phase is not BlackjackPhase.Betting and not BlackjackPhase.Settled)
            return false;
        if (bet < MinBet || bet > MaxBet)
            return false;
        if (!wallet.TrySpend(bet))
            return false;

        Round++;
        Doubled = false;
        Bet = bet;
        Outcome = BlackjackOutcome.None;
        LastPayout = 0;
        DealerHoleRevealed = false;
        Player.Clear();
        Dealer.Clear();

        Player.Add(_shoe.Draw());
        Dealer.Add(_shoe.Draw());
        Player.Add(_shoe.Draw());
        Dealer.Add(_shoe.Draw());

        if (Player.IsBlackjack || Dealer.IsBlackjack)
        {
            DealerHoleRevealed = true;
            SettleNatural(wallet);
            return true;
        }

        Phase = BlackjackPhase.PlayerTurn;
        return true;
    }

    public bool TryHit(Wallet wallet)
    {
        if (Phase != BlackjackPhase.PlayerTurn)
            return false;

        Player.Add(_shoe.Draw());
        if (!Player.IsBust)
            return true;

        Outcome = BlackjackOutcome.PlayerBust;
        LastPayout = 0;
        DealerHoleRevealed = true;
        Phase = BlackjackPhase.Settled;
        return true;
    }

    public bool TryStand(Wallet wallet)
    {
        if (Phase != BlackjackPhase.PlayerTurn)
            return false;

        Phase = BlackjackPhase.DealerTurn;
        DealerHoleRevealed = true;
        while (Dealer.SoftTotal < 17)
            Dealer.Add(_shoe.Draw());

        SettleVsDealer(wallet);
        return true;
    }

    /// <summary>Double down: only on the first two cards, and only if the wallet covers the bet again.</summary>
    public bool CanDouble(Wallet wallet) =>
        Phase == BlackjackPhase.PlayerTurn && Player.Cards.Count == 2 && wallet.Balance >= Bet;

    /// <summary>Doubles the stake, draws exactly one card, then stands (or busts).</summary>
    public bool TryDouble(Wallet wallet)
    {
        if (!CanDouble(wallet) || !wallet.TrySpend(Bet))
            return false;

        Bet *= 2;
        Doubled = true;
        Player.Add(_shoe.Draw());
        if (Player.IsBust)
        {
            Outcome = BlackjackOutcome.PlayerBust;
            LastPayout = 0;
            DealerHoleRevealed = true;
            Phase = BlackjackPhase.Settled;
            return true;
        }

        return TryStand(wallet);
    }

    public void Acknowledge()
    {
        if (Phase == BlackjackPhase.Settled)
            Phase = BlackjackPhase.Betting;
    }

    private void SettleNatural(Wallet wallet)
    {
        if (Player.IsBlackjack && Dealer.IsBlackjack)
        {
            Outcome = BlackjackOutcome.Push;
            LastPayout = Bet;
            wallet.Add(Bet);
        }
        else if (Player.IsBlackjack)
        {
            Outcome = BlackjackOutcome.PlayerBlackjack;
            LastPayout = Bet + (int)MathF.Floor(Bet * _blackjackPayout);
            wallet.Add(LastPayout);
        }
        else
        {
            Outcome = BlackjackOutcome.DealerBlackjack;
            LastPayout = 0;
        }

        Phase = BlackjackPhase.Settled;
    }

    private void SettleVsDealer(Wallet wallet)
    {
        if (Dealer.IsBust)
        {
            Outcome = BlackjackOutcome.DealerBust;
            LastPayout = Bet * 2;
            wallet.Add(LastPayout);
        }
        else if (Player.SoftTotal > Dealer.SoftTotal)
        {
            Outcome = BlackjackOutcome.PlayerWin;
            LastPayout = Bet * 2;
            wallet.Add(LastPayout);
        }
        else if (Player.SoftTotal < Dealer.SoftTotal)
        {
            Outcome = BlackjackOutcome.DealerWin;
            LastPayout = 0;
        }
        else
        {
            Outcome = BlackjackOutcome.Push;
            LastPayout = Bet;
            wallet.Add(Bet);
        }

        Phase = BlackjackPhase.Settled;
    }
}
