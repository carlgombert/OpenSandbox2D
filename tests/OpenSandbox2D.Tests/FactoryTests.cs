using OpenSandbox2D.Economy;
using OpenSandbox2D.Factory;

namespace OpenSandbox2D.Tests;

public class FactoryTests
{
    private static readonly SortRule CansToPress = new("std_cans", "Cans go to the PRESS.", new[] { "can" }, SortBin.Press);
    private static readonly SortRule RestToScrap = new("std_rest", "Everything else goes to SCRAP.", Array.Empty<string>(), SortBin.Scrap);
    private static readonly SortRule BlueExport = new("blue_export", "Blue to export.", new[] { "blue" }, SortBin.Export);
    private static readonly SortRule BlueDentedScrap = new("blue_dented_scrap", "Dented blue to scrap.", new[] { "blue", "dented" }, SortBin.Scrap);
    private static readonly SortRule RatScrap = new("rat_scrap", "Rats to scrap.", new[] { "rat" }, SortBin.Scrap);

    private static readonly SortItemDef RedCan = new("can_red", "red can", new[] { "factory_can_red" }, new[] { "can", "red" }, 1);
    private static readonly SortItemDef BlueCan = new("can_blue", "blue can", new[] { "factory_can_blue" }, new[] { "can", "blue" }, 1);
    private static readonly SortItemDef BlueDented = new("can_blue_dented", "dented blue can", new[] { "x" }, new[] { "can", "blue", "dented" }, 1);
    private static readonly SortItemDef Rat = new("rat", "rat", new[] { "factory_rat" }, new[] { "rat", "moving" }, 1);
    private static readonly SortItemDef Boot = new("boot", "boot", new[] { "factory_boot" }, new[] { "boot" }, 1);

    private static FactoryConfig Config(
        IReadOnlyList<SortItemDef>? items = null,
        IReadOnlyList<SortRule>? rules = null,
        IReadOnlyList<float>? amendments = null,
        int openingRules = 0,
        float seconds = 60f) => new()
    {
        ShiftSeconds = seconds,
        SpeedStart = 100f,
        SpeedEnd = 200f,
        SpawnStart = 0.5f,
        SpawnEnd = 0.25f,
        BeltLength = 50f,
        MinGap = 10f,
        OpeningRules = openingRules,
        Amendments = amendments ?? Array.Empty<float>(),
        AmendmentPause = 2f,
        MaxStrikes = 3,
        FocusChance = 0f,
        PayPerItem = 2,
        StreakStep = 5,
        MaxMultiplier = 4,
        Fine = 3,
        Plan = 10,
        Medals = new[]
        {
            new FactoryMedal("loafer", "Loafer", 0, 0),
            new FactoryMedal("worker", "Worker", 100, 15),
            new FactoryMedal("hero", "Hero of Labour", 150, 100)
        },
        Standing = new[] { CansToPress, RestToScrap },
        Rules = rules ?? Array.Empty<SortRule>(),
        Items = items ?? new[] { RedCan }
    };

    private static SortMemo Memo() => new(new[] { CansToPress, RestToScrap }, 1, "Quality");

    /// <summary>Step the shift, pointing the diverter at whatever the front item needs.</summary>
    private static List<ShiftEvent> RunPerfect(FactoryShift shift, float seconds, float dt = 1f / 60f)
    {
        var all = new List<ShiftEvent>();
        for (var t = 0f; t < seconds && shift.Phase != ShiftPhase.Over; t += dt)
        {
            if (shift.Items.Count > 0)
                shift.Gate = shift.Memo.Resolve(shift.Items[0].Def.Tags);
            all.AddRange(shift.Update(dt));
        }

        return all;
    }

    private static List<ShiftEvent> RunWithGate(FactoryShift shift, SortBin gate, float seconds, float dt = 1f / 60f)
    {
        var all = new List<ShiftEvent>();
        shift.Gate = gate;
        for (var t = 0f; t < seconds && shift.Phase != ShiftPhase.Over; t += dt)
            all.AddRange(shift.Update(dt));
        return all;
    }

    // ---------- Memo ----------

    [Fact]
    public void Memo_StandingOrders_ApplyWithNoRules()
    {
        var memo = Memo();
        Assert.Equal(SortBin.Press, memo.Resolve(RedCan.Tags));
        Assert.Equal(SortBin.Scrap, memo.Resolve(Boot.Tags));
    }

    [Fact]
    public void Memo_FirstMatchingRuleFromTheTopWins()
    {
        var memo = Memo();
        memo.AddTop(BlueExport);
        memo.AddTop(BlueDentedScrap);

        Assert.Equal(SortBin.Scrap, memo.Resolve(BlueDented.Tags));
        Assert.Equal(SortBin.Export, memo.Resolve(BlueCan.Tags));
        Assert.Equal(SortBin.Press, memo.Resolve(RedCan.Tags));
        Assert.Same(BlueDentedScrap, memo.ResolveRule(BlueDented.Tags));
        Assert.Same(CansToPress, memo.ResolveRule(RedCan.Tags));
    }

    [Fact]
    public void Memo_AmendmentGoesOnTopAndOverrides()
    {
        var memo = Memo();
        memo.AddTop(BlueDentedScrap);
        Assert.Equal(-1, memo.AmendedIndex);

        var dentedPress = new SortRule("dented_press", "Dented to press.", new[] { "dented" }, SortBin.Press);
        memo.Amend(dentedPress);

        Assert.Equal(0, memo.AmendedIndex);
        Assert.Same(dentedPress, memo.Rules[0]);
        Assert.Equal(SortBin.Press, memo.Resolve(BlueDented.Tags));
    }

    [Fact]
    public void Memo_RequiresCatchAllStandingOrder()
    {
        Assert.Throws<ArgumentException>(() => new SortMemo(new[] { CansToPress }, 1, ""));
    }

    [Fact]
    public void Rule_TagsMatchCaseInsensitively()
    {
        Assert.True(BlueExport.Matches(new[] { "CAN", "Blue" }));
        Assert.False(BlueDentedScrap.Matches(new[] { "can", "blue" }));
        Assert.True(RestToScrap.Matches(Array.Empty<string>()));
    }

    // ---------- Memo builder ----------

    [Fact]
    public void Builder_SkipsRulesThatChangeNothing()
    {
        // Rats already go to scrap under the standing orders, so that rule is dead weight.
        var config = Config(items: new[] { RedCan, BlueCan, Rat }, rules: new[] { RatScrap, BlueExport });
        for (var seed = 0; seed < 20; seed++)
        {
            var memo = MemoBuilder.Build(config, 2, 1, new Random(seed));
            Assert.Single(memo.Rules);
            Assert.Same(BlueExport, memo.Rules[0]);
        }
    }

    [Fact]
    public void Builder_EveryOpeningRuleStillMattersOnTheFinishedMemo()
    {
        var config = FactoryConfig.LoadFromFile(FactoryJsonPath());
        for (var seed = 0; seed < 50; seed++)
        {
            var memo = MemoBuilder.Build(config, config.OpeningRules, 1, new Random(seed));
            Assert.Equal(config.OpeningRules, memo.Rules.Count);
            foreach (var rule in memo.Rules)
                Assert.Contains(config.Items, i => ReferenceEquals(memo.ResolveRule(i.Tags), rule));
        }
    }

    // ---------- Shift ----------

    [Fact]
    public void Shift_CorrectSorts_PayAndBuildTheMultiplier()
    {
        var shift = new FactoryShift(Config(), Memo(), 1, new Random(1));
        var events = RunWithGate(shift, SortBin.Press, 6f);
        var sorted = events.Where(e => e.Kind == ShiftEventKind.Sorted).Take(6).ToList();

        Assert.All(sorted, e => Assert.True(e.Correct));
        // Four at x1, then the fifth in a row lifts it to x2.
        Assert.Equal(new[] { 2, 2, 2, 2, 4, 4 }, sorted.Select(e => e.Pay));
        Assert.Contains(events, e => e.Kind == ShiftEventKind.MultiplierUp);
        Assert.Equal(0, shift.Mistakes);
        Assert.Equal(shift.Correct, shift.Streak);
    }

    [Fact]
    public void Shift_MultiplierIsCapped()
    {
        var shift = new FactoryShift(Config(), Memo(), 1, new Random(1));
        Assert.Equal(1, shift.MultiplierFor(4));
        Assert.Equal(2, shift.MultiplierFor(5));
        Assert.Equal(4, shift.MultiplierFor(15));
        Assert.Equal(4, shift.MultiplierFor(500));
    }

    [Fact]
    public void Shift_WrongChute_FinesResetsStreakAndSendsYouHome()
    {
        var shift = new FactoryShift(Config(), Memo(), 1, new Random(1));
        var events = RunWithGate(shift, SortBin.Export, 30f);

        var sorted = events.Where(e => e.Kind == ShiftEventKind.Sorted).ToList();
        Assert.Equal(3, sorted.Count);
        Assert.All(sorted, e =>
        {
            Assert.False(e.Correct);
            Assert.Equal(SortBin.Press, e.Expected);
            Assert.Equal(-3, e.Pay);
            Assert.Same(CansToPress, e.Rule);
        });
        Assert.Equal(ShiftPhase.Over, shift.Phase);
        Assert.Equal(ShiftEndReason.SentHome, shift.EndReason);
        Assert.Equal(9, shift.Fines);
        Assert.Equal(0, shift.Streak);
    }

    [Fact]
    public void Shift_EndsWhenTheBellRings()
    {
        var shift = new FactoryShift(Config(seconds: 5f), Memo(), 1, new Random(1));
        var events = RunPerfect(shift, 10f);

        Assert.Equal(ShiftPhase.Over, shift.Phase);
        Assert.Equal(ShiftEndReason.TimeUp, shift.EndReason);
        Assert.Single(events, e => e.Kind == ShiftEventKind.Over);
        Assert.Empty(shift.Items);
        Assert.Equal(5f, shift.Elapsed, 0.001f);
    }

    [Fact]
    public void Shift_BeltSpeedsUpOverTheShift()
    {
        var shift = new FactoryShift(Config(seconds: 10f), Memo(), 1, new Random(1));
        Assert.Equal(100f, shift.Speed, 0.001f);
        Assert.Equal(0.5f, shift.SpawnInterval, 0.001f);
        RunPerfect(shift, 5f);
        Assert.Equal(150f, shift.Speed, 0.5f);
        Assert.True(shift.SpawnInterval < 0.5f);
    }

    [Fact]
    public void Shift_ItemsKeepTheirSpacing()
    {
        var shift = new FactoryShift(Config(), Memo(), 1, new Random(3));
        for (var i = 0; i < 600 && shift.Phase != ShiftPhase.Over; i++)
        {
            shift.Gate = shift.Items.Count > 0 ? shift.Memo.Resolve(shift.Items[0].Def.Tags) : shift.Gate;
            shift.Update(1f / 60f);
            for (var k = 1; k < shift.Items.Count; k++)
                Assert.True(shift.Items[k - 1].X - shift.Items[k].X >= 10f - 0.001f);
        }
    }

    [Fact]
    public void Shift_AmendmentPausesTheBeltThenResumes()
    {
        var config = Config(items: new[] { RedCan, BlueCan }, rules: new[] { BlueExport }, amendments: new[] { 0.1f }, seconds: 20f);
        var shift = new FactoryShift(config, Memo(), 1, new Random(1));

        var events = RunPerfect(shift, 2.5f);
        var amendment = Assert.Single(events, e => e.Kind == ShiftEventKind.Amendment);
        Assert.Same(BlueExport, amendment.Rule);
        Assert.Equal(ShiftPhase.Amendment, shift.Phase);
        Assert.Same(BlueExport, shift.Memo.Rules[0]);

        var positions = shift.Items.Select(i => i.X).ToList();
        var elapsed = shift.Elapsed;
        shift.Update(0.5f);
        Assert.Equal(positions, shift.Items.Select(i => i.X).ToList());
        Assert.Equal(elapsed, shift.Elapsed);

        shift.SkipAmendment();
        Assert.Equal(ShiftPhase.Running, shift.Phase);
        shift.Update(0.1f);
        Assert.True(shift.Elapsed > elapsed);
    }

    [Fact]
    public void Shift_AmendmentPauseRunsOutOnItsOwn()
    {
        var config = Config(items: new[] { RedCan, BlueCan }, rules: new[] { BlueExport }, amendments: new[] { 0.1f }, seconds: 20f);
        var shift = new FactoryShift(config, Memo(), 1, new Random(1));
        RunPerfect(shift, 2.5f);
        Assert.Equal(ShiftPhase.Amendment, shift.Phase);
        RunPerfect(shift, 2.1f, 0.1f);
        Assert.Equal(ShiftPhase.Running, shift.Phase);
    }

    [Fact]
    public void Shift_NoAmendmentWhenNothingWouldChange()
    {
        var config = Config(items: new[] { RedCan, Rat }, rules: new[] { RatScrap }, amendments: new[] { 0.1f }, seconds: 5f);
        var shift = new FactoryShift(config, Memo(), 1, new Random(1));
        var events = RunPerfect(shift, 6f);
        Assert.DoesNotContain(events, e => e.Kind == ShiftEventKind.Amendment);
        Assert.Equal(ShiftEndReason.TimeUp, shift.EndReason);
    }

    // ---------- Ledger and job ----------

    [Fact]
    public void Job_PaysTheWalletOnceAndAwardsTheMedal()
    {
        var job = new FactoryJob(Config(seconds: 8f), new Random(5));
        var shift = job.StartShift();
        var wallet = new Wallet(100);

        Assert.Null(job.Settle(shift, wallet));
        RunPerfect(shift, 10f);
        var ledger = job.Settle(shift, wallet)!;

        Assert.Equal(ShiftEndReason.TimeUp, ledger.Reason);
        Assert.True(ledger.PlanPercent >= 150, $"plan {ledger.PlanPercent}%");
        Assert.Equal("hero", ledger.Medal!.Id);
        Assert.Equal(100, ledger.Bonus);
        Assert.Equal(shift.Wages + 100, ledger.Total);
        Assert.Equal(100 + ledger.Total, wallet.Balance);

        job.Settle(shift, wallet);
        Assert.Equal(100 + ledger.Total, wallet.Balance);
        Assert.Equal(1, job.ShiftsWorked);
        Assert.Equal(ledger.PlanPercent, job.BestPlan);
    }

    [Fact]
    public void Job_WalkingOffForfeitsTheBonusButPaysWages()
    {
        var job = new FactoryJob(Config(seconds: 30f), new Random(5));
        var shift = job.StartShift();
        RunPerfect(shift, 5f);
        shift.WalkOff();
        var wallet = new Wallet();
        var ledger = job.Settle(shift, wallet)!;

        Assert.Equal(ShiftEndReason.WalkedOff, ledger.Reason);
        Assert.Null(ledger.Medal);
        Assert.Equal(0, ledger.Bonus);
        Assert.Equal(shift.Wages, wallet.Balance);
        Assert.Equal(-1, job.BestPlan);
    }

    [Fact]
    public void Ledger_TotalNeverGoesNegative()
    {
        var job = new FactoryJob(Config(), new Random(5));
        var shift = job.StartShift();
        RunWithGate(shift, SortBin.Export, 30f);
        var wallet = new Wallet(50);
        var ledger = job.Settle(shift, wallet)!;

        Assert.Equal(ShiftEndReason.SentHome, ledger.Reason);
        Assert.Equal(0, ledger.Total);
        Assert.Equal(50, wallet.Balance);
    }

    [Fact]
    public void Job_MemoNumbersCountUp()
    {
        var job = new FactoryJob(Config(seconds: 1f), new Random(5));
        var first = job.StartShift();
        RunPerfect(first, 2f);
        job.Settle(first, new Wallet());
        var second = job.StartShift();

        Assert.Equal(2, second.Number);
        Assert.Equal(first.Memo.Number + 1, second.Memo.Number);
    }

    // ---------- Content ----------

    [Fact]
    public void FactoryJson_LoadsWithSpritesTextAndLiveRules()
    {
        var config = FactoryConfig.LoadFromFile(FactoryJsonPath());
        var sprites = Path.Combine(Path.GetDirectoryName(FactoryJsonPath())!, "..", "sprites");

        Assert.True(config.OffersJob("interior_pressworks_factory"));
        Assert.Equal("switch_console", config.StationProp);
        foreach (var item in config.Items)
        {
            foreach (var frame in item.Frames)
                Assert.True(File.Exists(Path.Combine(sprites, frame + ".sprite.json")), $"missing sprite {frame}");
        }

        // Every rule must be able to apply to something on the belt.
        foreach (var rule in config.Rules)
            Assert.Contains(config.Items, i => rule.Matches(i.Tags));

        var ids = new[]
        {
            "leave", "title", "memo_header", "memo_to", "memo_re", "memo_priority", "standing", "signed", "bank",
            "bin_export", "bin_press", "bin_scrap", "time", "plan", "wages", "multiplier", "reprimands",
            "intro_title", "intro_body", "hint_diverter", "hint_click", "intro_pay", "btn_clock_in", "intro_best",
            "amend_title", "amend_note", "btn_back", "reprimand", "productivity", "ledger_title",
            "ledger_sorted", "ledger_mistakes", "ledger_streak", "ledger_plan", "ledger_wages", "ledger_fines",
            "ledger_bonus", "ledger_total", "end_timeup", "end_senthome", "end_walkedoff", "no_medal", "record",
            "btn_again", "btn_leave", "walk_off"
        };
        foreach (var id in ids)
            Assert.True(config.Text.Has(id), $"factory.json text.{id} missing");
        Assert.Equal("Reprimand: the boot goes to EXPORT.", config.Text.EnFormat("reprimand", "boot", "EXPORT"));
    }

    [Fact]
    public void FactoryJson_PerfectPlayCanReachHeroOfLabour()
    {
        var config = FactoryConfig.LoadFromFile(FactoryJsonPath());
        for (var seed = 0; seed < 5; seed++)
        {
            var job = new FactoryJob(config, new Random(seed));
            var shift = job.StartShift();
            var events = RunPerfect(shift, config.ShiftSeconds + 30f);
            var ledger = job.Settle(shift, new Wallet())!;

            Assert.Equal(ShiftEndReason.TimeUp, ledger.Reason);
            Assert.Equal(0, ledger.Mistakes);
            Assert.Equal(2, events.Count(e => e.Kind == ShiftEventKind.Amendment));
            Assert.True(ledger.PlanPercent >= 150, $"seed {seed}: perfect play only reached {ledger.PlanPercent}%");
            Assert.True(ledger.PlanPercent < 200, $"seed {seed}: plan too easy at {ledger.PlanPercent}%");
        }
    }

    private static string FactoryJsonPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var path = Path.Combine(dir.FullName, "content", "data", "factory.json");
            if (File.Exists(path))
                return path;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("repo root");
    }
}
