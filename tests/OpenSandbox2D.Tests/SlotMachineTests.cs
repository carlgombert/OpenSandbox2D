using OpenSandbox2D.Casino;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Tests;

public class SlotMachineTests
{
    /// <summary>Stop on reel <paramref name="reel"/> that puts <paramref name="symbol"/> on the middle row.</summary>
    private static int StopOf(int reel, SlotSymbol symbol, int nth = 0)
    {
        var strip = SlotReels.Strip(reel);
        for (var i = 0; i < strip.Count; i++)
        {
            if (strip[i] == symbol && nth-- == 0)
                return i;
        }

        throw new InvalidOperationException($"{symbol} not on reel {reel}");
    }

    [Fact]
    public void ReturnToPlayer_IsFairButHouseFavoured()
    {
        var rtp = SlotPaytable.ReturnToPlayer();
        Assert.InRange(rtp, 0.90, 0.96);
    }

    [Fact]
    public void Strips_HaveEverySymbol_AndNoAdjacentRepeats()
    {
        for (var r = 0; r < SlotReels.Count; r++)
        {
            var strip = SlotReels.Strip(r);
            foreach (var s in Enum.GetValues<SlotSymbol>())
                Assert.Contains(s, strip);
            for (var i = 0; i < strip.Count; i++)
                Assert.NotEqual(strip[i], strip[(i + 1) % strip.Count]);
        }
    }

    [Theory]
    [InlineData(SlotSymbol.Seven, SlotSymbol.Seven, SlotSymbol.Seven, 100, 3)]
    [InlineData(SlotSymbol.Bar, SlotSymbol.Bar, SlotSymbol.Bar, 50, 3)]
    [InlineData(SlotSymbol.Bell, SlotSymbol.Bell, SlotSymbol.Bell, 25, 3)]
    [InlineData(SlotSymbol.Plum, SlotSymbol.Plum, SlotSymbol.Plum, 20, 3)]
    [InlineData(SlotSymbol.Lemon, SlotSymbol.Lemon, SlotSymbol.Lemon, 10, 3)]
    [InlineData(SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Cherry, 10, 3)]
    [InlineData(SlotSymbol.Cherry, SlotSymbol.Cherry, SlotSymbol.Bell, 3, 2)]
    [InlineData(SlotSymbol.Cherry, SlotSymbol.Bar, SlotSymbol.Cherry, 1, 1)]
    [InlineData(SlotSymbol.Bell, SlotSymbol.Cherry, SlotSymbol.Cherry, 0, 0)]
    [InlineData(SlotSymbol.Seven, SlotSymbol.Seven, SlotSymbol.Bar, 0, 0)]
    public void Evaluate_ReadsLeftToRight(SlotSymbol a, SlotSymbol b, SlotSymbol c, int mult, int count)
    {
        Assert.Equal((mult, count), SlotPaytable.Evaluate(a, b, c));
    }

    [Fact]
    public void ThreeSevensOnMiddleLine_PaysHundredTimesCoin()
    {
        var machine = new SlotMachine(5, 250, new Random(1));
        var wallet = new Wallet(100);
        machine.ForceStops(wallet, 10, 1,
            StopOf(0, SlotSymbol.Seven), StopOf(1, SlotSymbol.Seven), StopOf(2, SlotSymbol.Seven));

        var win = Assert.Single(machine.Wins);
        Assert.Equal(0, win.Line);
        Assert.Equal(SlotSymbol.Seven, win.Symbol);
        Assert.Equal(1000, machine.LastPayout);
        Assert.Equal(100 - 10 + 1000, wallet.Balance);
        Assert.Equal(SlotPhase.Settled, machine.Phase);
    }

    [Fact]
    public void InactiveLines_DoNotPay()
    {
        // Three sevens sit on the top row (line 2) when each reel stops one below its seven.
        var stops = new[]
        {
            StopOf(0, SlotSymbol.Seven) + 1, StopOf(1, SlotSymbol.Seven) + 1, StopOf(2, SlotSymbol.Seven) + 1
        };
        var oneLine = new SlotMachine(5, 250, new Random(1));
        var wallet = new Wallet(500);
        oneLine.ForceStops(wallet, 5, 1, stops[0], stops[1], stops[2]);
        Assert.DoesNotContain(oneLine.Wins, w => w.Symbol == SlotSymbol.Seven);

        var threeLines = new SlotMachine(5, 250, new Random(1));
        threeLines.ForceStops(wallet, 5, 3, stops[0], stops[1], stops[2]);
        var sevens = Assert.Single(threeLines.Wins, w => w.Symbol == SlotSymbol.Seven);
        Assert.Equal(1, sevens.Line);
        Assert.Equal(500, sevens.Payout);
    }

    [Fact]
    public void Payout_SumsEveryWinningLine()
    {
        var machine = new SlotMachine(5, 250, new Random(3));
        var wallet = new Wallet(1000);
        for (var i = 0; i < 200; i++)
        {
            var before = wallet.Balance;
            Assert.True(machine.TrySpin(wallet, 5, 5));
            Assert.Equal(machine.Wins.Sum(w => w.Payout), machine.LastPayout);
            Assert.All(machine.Wins, w => Assert.Equal(5 * w.Multiplier, w.Payout));
            Assert.Equal(before - 25 + machine.LastPayout, wallet.Balance);
            foreach (var w in machine.Wins)
            {
                var a = machine.SymbolAt(0, SlotReels.RowOf(w.Line, 0));
                var b = machine.SymbolAt(1, SlotReels.RowOf(w.Line, 1));
                var c = machine.SymbolAt(2, SlotReels.RowOf(w.Line, 2));
                Assert.Equal((w.Multiplier, w.Count), SlotPaytable.Evaluate(a, b, c));
            }
        }

        Assert.Equal(200, machine.Round);
    }

    [Fact]
    public void Validate_EnforcesLimitsAndBalance()
    {
        var machine = new SlotMachine(5, 250, new Random(1));
        Assert.Equal(SlotSpinError.NoMoney, machine.Validate(new Wallet(20), 5, 5));
        Assert.Equal(SlotSpinError.AboveMax, machine.Validate(new Wallet(9999), 100, 5));
        Assert.Equal(SlotSpinError.BelowMin, machine.Validate(new Wallet(100), 1, 1));
        Assert.Equal(SlotSpinError.InvalidBet, machine.Validate(new Wallet(100), 5, 2));
        Assert.Null(machine.Validate(new Wallet(25), 5, 5));
    }

    [Fact]
    public void TrySpin_RejectsWhenBroke_AndKeepsState()
    {
        var machine = new SlotMachine(5, 250, new Random(1));
        var wallet = new Wallet(3);
        Assert.False(machine.TrySpin(wallet, 5, 1));
        Assert.Equal(SlotPhase.Betting, machine.Phase);
        Assert.Equal(0, machine.Round);
        Assert.Equal(3, wallet.Balance);
    }

    [Fact]
    public void StepLines_CyclesThroughChoices()
    {
        Assert.Equal(3, SlotReels.StepLines(1, 1));
        Assert.Equal(5, SlotReels.StepLines(3, 1));
        Assert.Equal(1, SlotReels.StepLines(5, 1));
        Assert.Equal(5, SlotReels.StepLines(1, -1));
    }

    [Fact]
    public void SymbolAt_WrapsAroundTheStrip()
    {
        var len = SlotReels.StripLength(0);
        Assert.Equal(SlotReels.Strip(0)[len - 1], SlotReels.SymbolAt(0, 0, -1));
        Assert.Equal(SlotReels.Strip(0)[0], SlotReels.SymbolAt(0, len - 1, 1));
    }

    [Fact]
    public void LoadFromFile_OffersSlotsOnBar()
    {
        var repo = FindRepoRoot();
        var cfg = CasinoConfig.LoadFromFile(Path.Combine(repo, "content", "data", "casino.json"));
        Assert.True(cfg.OffersSlots("interior_bar"));
        Assert.Equal(5, cfg.SlotsMinBet);
        Assert.Equal(250, cfg.SlotsMaxBet);
        Assert.Equal(new[] { 5, 10, 25, 50 }, cfg.SlotsChips);
        foreach (var s in Enum.GetValues<SlotSymbol>())
        {
            for (var n = 1; n <= 3; n++)
                Assert.True(cfg.Text.Has(SlotLabels.ComboTextId(s, n)));
        }

        foreach (var id in new[] { "sl_title", "sl_lines", "sl_spin", "sl_max", "sl_pays", "sl_paylines", "sl_win_one", "sl_win_many", "sl_no_win", "sl_hint_idle", "sl_hint_spin" })
            Assert.True(cfg.Text.Has(id), $"casino.json text.{id} missing");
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
