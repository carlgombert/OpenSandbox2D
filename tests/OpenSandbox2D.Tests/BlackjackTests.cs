using OpenSandbox2D.Casino;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class BlackjackTests
{
    private static Card C(int rank, int suit = 0) => new(rank, suit);

    [Fact]
    public void Hand_AceCountsElevenWhenSafe()
    {
        var hand = new BlackjackHand();
        hand.Add(C(1));
        hand.Add(C(9));
        Assert.Equal(20, hand.SoftTotal);
        Assert.False(hand.IsBlackjack);
    }

    [Fact]
    public void Hand_BlackjackDetected()
    {
        var hand = new BlackjackHand();
        hand.Add(C(1));
        hand.Add(C(13));
        Assert.True(hand.IsBlackjack);
        Assert.Equal(21, hand.SoftTotal);
    }

    [Fact]
    public void Hand_AceSoftensOnBustThreat()
    {
        var hand = new BlackjackHand();
        hand.Add(C(1));
        hand.Add(C(6));
        hand.Add(C(7));
        Assert.Equal(14, hand.SoftTotal);
    }

    [Fact]
    public void TryDeal_PlayerBlackjack_PaysThreeToTwo()
    {
        // Deal order: P, D, P, D
        var shoe = Shoe.FromCards(new[]
        {
            C(1), C(9), C(13), C(8)
        });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(100);
        Assert.True(table.TryDeal(wallet, 20));
        Assert.Equal(BlackjackPhase.Settled, table.Phase);
        Assert.Equal(BlackjackOutcome.PlayerBlackjack, table.Outcome);
        // stake 20 returned + 30 winnings = +30 net from 100-20+50
        Assert.Equal(130, wallet.Balance);
        Assert.Equal(50, table.LastPayout);
    }

    [Fact]
    public void TryDeal_BothBlackjack_Push()
    {
        var shoe = Shoe.FromCards(new[]
        {
            C(1), C(1), C(10), C(13)
        });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(50);
        Assert.True(table.TryDeal(wallet, 10));
        Assert.Equal(BlackjackOutcome.Push, table.Outcome);
        Assert.Equal(50, wallet.Balance);
    }

    [Fact]
    public void TryHit_Bust_LosesBet()
    {
        var shoe = Shoe.FromCards(new[]
        {
            C(10), C(9), C(5), C(8), // deal
            C(10) // hit busts 25
        });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(40);
        Assert.True(table.TryDeal(wallet, 10));
        Assert.Equal(BlackjackPhase.PlayerTurn, table.Phase);
        Assert.True(table.TryHit(wallet));
        Assert.Equal(BlackjackOutcome.PlayerBust, table.Outcome);
        Assert.Equal(30, wallet.Balance);
    }

    [Fact]
    public void TryStand_DealerBust_PaysEven()
    {
        var shoe = Shoe.FromCards(new[]
        {
            C(10), C(6), C(7), C(10), // player 17, dealer 16
            C(10) // dealer hits to 26
        });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(50);
        Assert.True(table.TryDeal(wallet, 10));
        Assert.True(table.TryStand(wallet));
        Assert.Equal(BlackjackOutcome.DealerBust, table.Outcome);
        Assert.Equal(60, wallet.Balance);
    }

    [Fact]
    public void TryStand_HigherPlayerTotal_Wins()
    {
        var shoe = Shoe.FromCards(new[]
        {
            C(10), C(10), C(9), C(7) // player 19, dealer 17 — no hit
        });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(50);
        Assert.True(table.TryDeal(wallet, 10));
        Assert.True(table.TryStand(wallet));
        Assert.Equal(BlackjackOutcome.PlayerWin, table.Outcome);
        Assert.Equal(60, wallet.Balance);
    }

    [Fact]
    public void TryDeal_RejectsWhenBroke()
    {
        var table = new BlackjackTable(10, 100, rng: new Random(1));
        var wallet = new Wallet(5);
        Assert.False(table.TryDeal(wallet, 10));
        Assert.Equal(BlackjackPhase.Betting, table.Phase);
    }

    [Fact]
    public void LoadFromFile_ReadsBarTable()
    {
        var repo = FindRepoRoot();
        var cfg = CasinoConfig.LoadFromFile(Path.Combine(repo, "content", "data", "casino.json"));
        Assert.True(cfg.OffersBlackjack("interior_bar"));
        Assert.Equal(10, cfg.MinBet);
        Assert.Contains(25, cfg.BetSteps);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "casino.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root with casino.json not found.");
    }
}
