using FreeTown.Casino;
using FreeTown.Economy;

namespace FreeTown.Tests;

/// <summary>Double down, multi-bet roulette, board layout, chip stacks, and table text.</summary>
public class CasinoTableTests
{
    private static Card C(int rank, int suit = 0) => new(rank, suit);

    // ---------- Blackjack: double down ----------

    [Fact]
    public void Double_Win_PaysDoubledStake()
    {
        // P 6, D 10, P 5, D 7 → player 11, dealer 17. Double draws a 10 → 21.
        var shoe = Shoe.FromCards(new[] { C(6), C(10), C(5), C(7), C(10) });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(100);
        Assert.True(table.TryDeal(wallet, 20));
        Assert.True(table.CanDouble(wallet));
        Assert.True(table.TryDouble(wallet));

        Assert.True(table.Doubled);
        Assert.Equal(40, table.Bet);
        Assert.Equal(3, table.Player.Cards.Count);
        Assert.Equal(BlackjackOutcome.PlayerWin, table.Outcome);
        Assert.Equal(80, table.LastPayout);
        Assert.Equal(140, wallet.Balance); // 100 - 40 + 80
    }

    [Fact]
    public void Double_Bust_LosesDoubledStake()
    {
        // Player 12 (10+2), double draws 10 → 22.
        var shoe = Shoe.FromCards(new[] { C(10), C(9), C(2), C(8), C(10) });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(100);
        Assert.True(table.TryDeal(wallet, 25));
        Assert.True(table.TryDouble(wallet));
        Assert.Equal(BlackjackOutcome.PlayerBust, table.Outcome);
        Assert.Equal(50, wallet.Balance);
    }

    [Fact]
    public void Double_RequiresFundsAndTwoCards()
    {
        var shoe = Shoe.FromCards(new[] { C(6), C(10), C(5), C(7), C(2), C(3) });
        var table = new BlackjackTable(10, 100, shoe);
        var wallet = new Wallet(30);
        Assert.True(table.TryDeal(wallet, 20));
        Assert.False(table.CanDouble(wallet)); // only 10 left
        Assert.False(table.TryDouble(wallet));
        Assert.Equal(10, wallet.Balance);

        wallet.Add(100);
        Assert.True(table.TryHit(wallet));
        Assert.False(table.CanDouble(wallet)); // three cards
    }

    [Fact]
    public void Round_IncrementsOnEveryDeal()
    {
        var table = new BlackjackTable(10, 100, decks: 1, rng: new Random(3));
        var wallet = new Wallet(1000);
        Assert.Equal(0, table.Round);
        table.TryDeal(wallet, 10);
        if (table.Phase == BlackjackPhase.PlayerTurn)
            table.TryStand(wallet);
        table.Acknowledge();
        table.TryDeal(wallet, 10);
        Assert.Equal(2, table.Round);
    }

    [Fact]
    public void Hand_TotalOf_CountsOnlyRevealedCards()
    {
        var hand = new BlackjackHand();
        hand.Add(C(1));
        hand.Add(C(9));
        hand.Add(C(5));
        Assert.Equal(11, hand.TotalOf(1));
        Assert.Equal(20, hand.TotalOf(2));
        Assert.Equal(15, hand.TotalOf(3)); // ace drops to 1
        Assert.Equal(15, hand.TotalOf(99));
        Assert.Equal(0, hand.TotalOf(0));
    }

    // ---------- Roulette: payouts ----------

    [Theory]
    [InlineData(RouletteBetKind.Straight, 35)]
    [InlineData(RouletteBetKind.Column1, 2)]
    [InlineData(RouletteBetKind.Dozen3, 2)]
    [InlineData(RouletteBetKind.Low, 1)]
    [InlineData(RouletteBetKind.High, 1)]
    public void Multiplier_MatchesEuropeanTable(RouletteBetKind kind, int expected) =>
        Assert.Equal(expected, RoulettePayout.Multiplier(kind));

    [Theory]
    [InlineData(RouletteBetKind.Column1, 34, true)]
    [InlineData(RouletteBetKind.Column2, 35, true)]
    [InlineData(RouletteBetKind.Column3, 36, true)]
    [InlineData(RouletteBetKind.Column1, 36, false)]
    [InlineData(RouletteBetKind.Low, 18, true)]
    [InlineData(RouletteBetKind.Low, 19, false)]
    [InlineData(RouletteBetKind.High, 19, true)]
    [InlineData(RouletteBetKind.High, 0, false)]
    [InlineData(RouletteBetKind.Column1, 0, false)]
    public void Wins_ColumnsAndHalves(RouletteBetKind kind, int number, bool expected) =>
        Assert.Equal(expected, RoulettePayout.Wins(kind, number));

    [Fact]
    public void MultiBet_PaysEveryWinningWager()
    {
        var table = new RouletteTable(5, 250, new ScriptedRandom(17));
        var wallet = new Wallet(200);
        var wagers = new[]
        {
            RouletteWager.StraightUp(17, 10), // wins 10 + 350
            RouletteWager.Outside(RouletteBetKind.Black, 20), // 17 is black: 20 + 20
            RouletteWager.Outside(RouletteBetKind.Even, 15), // loses
            RouletteWager.Outside(RouletteBetKind.Column2, 5) // 17 → column 2: 5 + 10
        };

        Assert.True(table.TrySpin(wallet, wagers));
        Assert.Equal(50, table.Bet);
        Assert.Equal(360 + 40 + 15, table.LastPayout);
        Assert.True(table.LastWon);
        Assert.Equal(200 - 50 + 415, wallet.Balance);
        Assert.Equal(17, table.History[0]);
        Assert.Equal(1, table.Round);
    }

    [Fact]
    public void Zero_LosesAllOutsideBets_PaysStraightZero()
    {
        var table = new RouletteTable(5, 250, new ScriptedRandom(0));
        var wallet = new Wallet(100);
        Assert.True(table.TrySpin(wallet, new[]
        {
            RouletteWager.Outside(RouletteBetKind.Red, 10),
            RouletteWager.Outside(RouletteBetKind.Low, 10),
            RouletteWager.StraightUp(0, 5)
        }));
        Assert.Equal(180, table.LastPayout);
        Assert.Equal(100 - 25 + 180, wallet.Balance);
    }

    [Fact]
    public void MultiBet_RejectsOverLimitAndUnaffordable()
    {
        var table = new RouletteTable(5, 50, new ScriptedRandom(1, 1));
        var wallet = new Wallet(40);
        var over = new[] { RouletteWager.Outside(RouletteBetKind.Red, 30), RouletteWager.Outside(RouletteBetKind.Odd, 30) };
        Assert.False(table.TrySpin(wallet, over));
        var unaffordable = new[] { RouletteWager.Outside(RouletteBetKind.Red, 45) };
        Assert.False(table.TrySpin(wallet, unaffordable));
        Assert.False(table.TrySpin(wallet, new[] { RouletteWager.StraightUp(37, 5) }));
        Assert.Equal(40, wallet.Balance);
        Assert.Equal(RoulettePhase.Betting, table.Phase);
    }

    [Fact]
    public void History_KeepsNewestFirstAndCaps()
    {
        var values = Enumerable.Range(0, 15).ToArray();
        var table = new RouletteTable(5, 250, new ScriptedRandom(values));
        var wallet = new Wallet(10_000);
        for (var i = 0; i < 15; i++)
        {
            table.TrySpin(wallet, 5, RouletteBetKind.Red);
            table.Acknowledge();
        }

        Assert.Equal(12, table.History.Count);
        Assert.Equal(14, table.History[0]);
    }

    // ---------- Wheel ----------

    [Fact]
    public void WheelOrder_HasEveryNumberOnceAndAlternatesColors()
    {
        var order = RouletteWheel.WheelOrder;
        Assert.Equal(37, order.Count);
        Assert.Equal(37, order.Distinct().Count());
        Assert.Equal(0, order[0]);
        for (var i = 1; i < order.Count - 1; i++)
            Assert.NotEqual(RouletteWheel.ColorOf(order[i]), RouletteWheel.ColorOf(order[i + 1]));
        Assert.Equal(13, RouletteWheel.PocketIndexOf(36));
    }

    // ---------- Board layout ----------

    [Fact]
    public void Board_HasAllSpotsAndClassicNumberGrid()
    {
        var b = new RouletteBoardLayout();
        Assert.Equal(1 + 36 + 3 + 3 + 6, b.Spots.Count);
        var three = b.Spots[b.IndexOfStraight(3)];
        var one = b.Spots[b.IndexOfStraight(1)];
        Assert.Equal(0, three.Y); // top row 3, 6, 9 …
        Assert.True(one.Y > three.Y);
        Assert.Equal(three.X, one.X);
        Assert.Equal(b.IndexOfStraight(36), b.HitTest(b.Spots[b.IndexOfStraight(36)].CenterX, 1));
        Assert.Equal(-1, b.HitTest(-5, -5));
    }

    [Fact]
    public void Board_SpotCoversMatchPayoutRules()
    {
        var b = new RouletteBoardLayout();
        foreach (var spot in b.Spots)
        {
            for (var n = 0; n <= 36; n++)
                Assert.Equal(RoulettePayout.Wins(spot.Kind, spot.Number, n), spot.Covers(n));
        }

        var colTop = b.Spots.Single(s => s.Kind == RouletteBetKind.Column3);
        Assert.Equal(b.Spots[b.IndexOfStraight(36)].Y, colTop.Y); // column 3 sits on the 3…36 row
    }

    [Fact]
    public void Board_KeyboardNavigationWalksTheGrid()
    {
        var b = new RouletteBoardLayout();
        var five = b.IndexOfStraight(5);
        Assert.Equal(b.IndexOfStraight(8), b.Neighbor(five, 1, 0));
        Assert.Equal(b.IndexOfStraight(2), b.Neighbor(five, -1, 0));
        Assert.Equal(b.IndexOfStraight(6), b.Neighbor(five, 0, -1));
        Assert.Equal(b.IndexOfStraight(4), b.Neighbor(five, 0, 1));
        Assert.Equal(b.IndexOfStraight(0), b.Neighbor(b.IndexOfStraight(2), -1, 0));

        var below = b.Spots[b.Neighbor(b.IndexOfStraight(1), 0, 1)];
        Assert.Equal(RouletteBetKind.Dozen1, below.Kind);
        var top = b.IndexOfStraight(36);
        Assert.Equal(top, b.Neighbor(top, 0, -1)); // nothing above: stays
    }

    // ---------- Chips ----------

    [Fact]
    public void ChipStack_SplitsGreedyLargestFirst()
    {
        Assert.Equal(new[] { 100, 50, 25, 10 }, ChipStack.Split(185, new[] { 10, 25, 50, 100 }));
        Assert.Equal(new[] { 50, 50 }, ChipStack.Split(100, new[] { 5, 10, 25, 50 }));
        Assert.Empty(ChipStack.Split(0, new[] { 5 }));
        Assert.Equal(3, ChipStack.Split(1000, new[] { 5 }, maxChips: 3).Count);
    }

    // ---------- Text ----------

    [Fact]
    public void CasinoText_RequiresBothLanguages()
    {
        const string bad = """{ "text": { "deal": { "ru": "Раздать", "en": "" } } }""";
        Assert.Throws<InvalidDataException>(() => CasinoText.Parse(bad));
    }

    [Fact]
    public void CasinoJson_HasEveryTableLabelInBothLanguages()
    {
        var config = CasinoConfig.LoadFromFile(Path.Combine(FindRepoRoot(), "content", "data", "casino.json"));
        var ids = new[]
        {
            "leave", "bank", "bet", "clear", "next", "place_bet", "no_money", "min_bet", "max_bet", "dealer", "you",
            "deal", "hit", "stand", "double", "bj_pays", "bj_stands", "bj_hint_bet", "bj_hint_play", "bj_hint_done",
            "bj_out_blackjack", "bj_out_win", "bj_out_dealer_bust", "bj_out_push", "bj_out_bust", "bj_out_lose",
            "bj_out_dealer_blackjack", "spin", "rebet", "ro_title", "ro_last", "ro_number", "ro_column", "ro_pays",
            "ro_no_more", "ro_red", "ro_black", "ro_zero", "ro_win", "ro_lose", "ro_hint_bet", "ro_hint_spin",
            "ro_hint_done"
        };
        foreach (var id in ids)
            Assert.True(config.Text.Has(id), $"casino.json text.{id} missing");

        Assert.Equal(new[] { 10, 25, 50, 100 }, config.BlackjackChips);
        Assert.Equal(new[] { 5, 10, 25, 50 }, config.RouletteChips);
        Assert.Equal("Минимальная ставка $10 / Minimum bet $10", config.Text.BothFormat("min_bet", 10));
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

        throw new DirectoryNotFoundException("repo root");
    }

    private sealed class ScriptedRandom : Random
    {
        private readonly Queue<int> _values;

        public ScriptedRandom(params int[] values) => _values = new Queue<int>(values);

        public override int Next(int maxValue) =>
            _values.Count > 0 ? _values.Dequeue() : base.Next(maxValue);

        public override int Next(int minValue, int maxValue) =>
            _values.Count > 0 ? _values.Dequeue() : base.Next(minValue, maxValue);
    }
}
