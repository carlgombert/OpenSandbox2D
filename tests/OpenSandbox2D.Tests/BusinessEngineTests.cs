using OpenSandbox2D.Business;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Market;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class BusinessEngineTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "data", "business")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root not found");
    }

    private static (MarketEngine Market, BusinessEngine Biz) Make(ulong seed = 7UL)
    {
        var root = RepoRoot();
        var mcfg = MarketDataLoader.LoadFromDirectory(Path.Combine(root, "content", "data", "market"));
        var bcfg = BusinessDataLoader.LoadFromDirectory(Path.Combine(root, "content", "data", "business"));
        var market = new MarketEngine(mcfg, seed, seedHistory: false, startDay: 2, startHour: 10f);
        return (market, new BusinessEngine(bcfg, market, seed));
    }

    private static void TakeOver(MarketEngine m, string ticker, int player = 0)
    {
        var w = new Wallet(10_000_000);
        Assert.True(m.ExecuteTrade(player, ticker, true, m.MajorityThreshold(ticker), w).Ok);
    }

    [Fact]
    public void OfficeDoorDoesNotExistUntilTheBusinessIsOwned()
    {
        var (m, biz) = Make();
        Assert.Empty(biz.GetActiveOfficeDoors("interior_recwell", 0));
        Assert.Empty(biz.GetActiveOfficeDoors("interior_shop", 0));

        // 50% exactly is not control
        var w = new Wallet(10_000_000);
        Assert.True(m.ExecuteTrade(0, "RECW", true, m.TotalSharesOf("RECW") / 2, w).Ok);
        Assert.Empty(biz.GetActiveOfficeDoors("interior_recwell", 0));

        Assert.True(m.ExecuteTrade(0, "RECW", true, 1, w).Ok);
        var doors = biz.GetActiveOfficeDoors("interior_recwell", 0);
        var door = Assert.Single(doors);
        Assert.Equal("office_recw", door.TargetOfficeMapId);
        // other buildings and other players still see nothing
        Assert.Empty(biz.GetActiveOfficeDoors("interior_shop", 0));
        Assert.Empty(biz.GetActiveOfficeDoors("interior_bar", 0));

        // selling back below control removes the door again
        Assert.True(m.ExecuteTrade(0, "RECW", false, 1, w).Ok);
        Assert.Empty(biz.GetActiveOfficeDoors("interior_recwell", 0));
    }

    [Fact]
    public void RegionalHoldingsDoorNeedsARegionalMajority()
    {
        var (m, biz) = Make();
        TakeOver(m, "IVNF");
        Assert.Empty(biz.GetActiveOfficeDoors("interior_admin", 0));
        TakeOver(m, "DNFT");
        Assert.Single(biz.GetActiveOfficeDoors("interior_admin", 0));
        Assert.Single(biz.GetActiveOfficeDoors("interior_moscow_registry", 0));
    }

    [Fact]
    public void CoopVisitorsSeeDoorOnlyWhenOwnerAllowsIt()
    {
        var (m, biz) = Make();
        TakeOver(m, "RHT", player: 0);
        Assert.Single(biz.GetActiveOfficeDoors("interior_bar", 1));
        var w = new Wallet(1000);
        Assert.True(biz.ExecuteAction(0, "RHT", BusinessActionKind.ToggleAllowVisitors, null, 0, w).Ok);
        Assert.Empty(biz.GetActiveOfficeDoors("interior_bar", 1));
        Assert.Single(biz.GetActiveOfficeDoors("interior_bar", 0));
    }

    [Fact]
    public void OnlyTheMajorityOwnerCanActOnTheBusiness()
    {
        var (m, biz) = Make();
        TakeOver(m, "IVNF");
        var w = new Wallet(5000);
        Assert.False(biz.ExecuteAction(1, "IVNF", BusinessActionKind.ToggleAllowVisitors, null, 0, w).Ok);
        Assert.True(biz.ExecuteAction(0, "IVNF", BusinessActionKind.ToggleAllowVisitors, null, 0, w).Ok);
    }

    [Fact]
    public void ProjectsOpenWithStarsSpendTheSafeThenCashAndAddFloorProps()
    {
        var (m, biz) = Make();
        TakeOver(m, "RECW");
        var ops = biz.GetOps("RECW")!;
        var up = biz.Config.UpgradesFor("RECW").Where(u => u.WorldProps.Count > 0).OrderBy(u => u.MinStars).First();
        var w = new Wallet(1_000_000);

        ops.Buzz = 0;
        if (up.MinStars > 1)
            Assert.False(biz.ExecuteAction(0, "RECW", BusinessActionKind.BuyProject, up.Id, 0, w).Ok);
        ops.Buzz = 5000;

        var cost = biz.EffectiveUpgradeCost(0, up.Cost);
        ops.Treasury = cost / 2;
        var broke = new Wallet(0);
        Assert.False(biz.ExecuteAction(0, "RECW", BusinessActionKind.BuyProject, up.Id, 0, broke).Ok);
        Assert.Equal(cost / 2, ops.Treasury);   // nothing taken on failure

        var before = w.Balance;
        var res = biz.ExecuteAction(0, "RECW", BusinessActionKind.BuyProject, up.Id, 0, w);
        Assert.True(res.Ok);
        Assert.Equal(0, ops.Treasury);
        Assert.Equal(before - (cost - cost / 2), w.Balance);
        Assert.False(biz.ExecuteAction(0, "RECW", BusinessActionKind.BuyProject, up.Id, 0, w).Ok);

        var objects = biz.ApplyWorldProps("interior_recwell", Array.Empty<MapProp>(), 0);
        Assert.Equal(up.WorldProps.Count(p => p.MapId == "interior_recwell"), objects.Count(o => o.PropId != "office_exec_door"));
        Assert.Contains(objects, o => o.PropId == "office_exec_door");
    }

    [Fact]
    public void TheSafeFillsEachDayUpToItsCapacityAndCollectPaysOnlyTheOwnersShare()
    {
        var (m, biz) = Make();
        TakeOver(m, "CHPT");
        var ops = biz.GetOps("CHPT")!;
        biz.AdvanceToDay(m.CurrentDay);
        Assert.Equal(0, ops.Treasury);

        biz.AdvanceToDay(m.CurrentDay + 1);
        Assert.True(ops.Treasury > 0);
        Assert.Equal(ops.LastProfit, ops.Treasury);

        biz.AdvanceToDay(m.CurrentDay + 40);
        Assert.Equal(biz.SafeCapacity("CHPT"), ops.Treasury);

        var share = biz.OwnerShareOfSafe(0, "CHPT");
        Assert.InRange(share, 1, ops.Treasury - 1);   // more than half, less than all
        var w = new Wallet(0);
        var res = biz.ExecuteAction(0, "CHPT", BusinessActionKind.CollectSafe, null, 0, w);
        Assert.True(res.Ok);
        Assert.Equal(share, w.Balance);
        Assert.Equal(0, ops.Treasury);
        Assert.False(biz.ExecuteAction(0, "CHPT", BusinessActionKind.CollectSafe, null, 0, w).Ok);
    }

    [Fact]
    public void StarsRaiseDailyProfitAndNeverDropWhenTheBusinessIsLeftAlone()
    {
        var (m, biz) = Make();
        TakeOver(m, "CHPT");
        var ops = biz.GetOps("CHPT")!;
        ops.Buzz = 0;
        var one = biz.DailyProfit("CHPT");
        ops.Buzz = 1200;
        Assert.Equal(5, ops.Stars);
        Assert.True(biz.DailyProfit("CHPT") > one * 2);

        biz.AdvanceToDay(m.CurrentDay + 60);
        Assert.Equal(1200, ops.Buzz);
        Assert.Equal(5, ops.Stars);
    }

    [Fact]
    public void OneJobAtATimeAndAShiftPaysMoreTheBetterItWent()
    {
        var (m, biz) = Make();
        TakeOver(m, "CHPT");
        TakeOver(m, "RHT");
        biz.AdvanceToDay(m.CurrentDay);
        var w = new Wallet(0);

        var shift = biz.JobOffers("CHPT").First(j => j.Kind == BusinessJobKind.Shift);
        var accept = biz.ExecuteAction(0, "CHPT", BusinessActionKind.AcceptJob, shift.Id, 0, w);
        Assert.True(accept.Ok);
        Assert.Equal(shift.MissionId, accept.MissionId);
        Assert.Equal(shift.Id, biz.ActiveJobOf(0)!.Value.Job.Id);

        // Taking the same job again just points the way; another job has to wait.
        Assert.True(biz.ExecuteAction(0, "CHPT", BusinessActionKind.AcceptJob, shift.Id, 0, w).Ok);
        var other = biz.JobOffers("RHT").First();
        Assert.False(biz.ExecuteAction(0, "RHT", BusinessActionKind.AcceptJob, other.Id, 0, w).Ok);

        var done = biz.ExecuteAction(0, "CHPT", BusinessActionKind.CompleteJob, shift.Id, 100, w);
        Assert.True(done.Ok);
        Assert.Equal(shift.Pay, w.Balance);
        Assert.True(biz.IsJobDoneToday("CHPT", shift.Id));
        Assert.Null(biz.ActiveJobOf(0));
        Assert.False(biz.ExecuteAction(0, "CHPT", BusinessActionKind.AcceptJob, shift.Id, 0, w).Ok);

        // A rough shift still pays half.
        Assert.True(biz.ExecuteAction(0, "RHT", BusinessActionKind.AcceptJob, other.Id, 0, w).Ok);
        var before = w.Balance;
        Assert.True(biz.ExecuteAction(0, "RHT", BusinessActionKind.CompleteJob, other.Id, 0, w).Ok);
        var expected = other.Kind == BusinessJobKind.Shift ? (int)Math.Round(other.Pay * 0.5) : other.Pay;
        Assert.Equal(before + expected, w.Balance);

        // The next morning the board is fresh.
        biz.AdvanceToDay(m.CurrentDay + 1);
        m.AdvanceTo(m.CurrentDay + 1, 10f);
        Assert.False(biz.IsJobDoneToday("CHPT", shift.Id));
    }

    [Fact]
    public void DroppingAJobCostsNothing()
    {
        var (m, biz) = Make();
        TakeOver(m, "CHPT");
        var w = new Wallet(100);
        var job = biz.JobOffers("CHPT").First();
        Assert.True(biz.ExecuteAction(0, "CHPT", BusinessActionKind.AcceptJob, job.Id, 0, w).Ok);
        Assert.True(biz.ExecuteAction(0, "CHPT", BusinessActionKind.CancelJob, null, 0, w).Ok);
        Assert.Null(biz.ActiveJobOf(0));
        Assert.Equal(100, w.Balance);
        Assert.False(biz.IsJobDoneToday("CHPT", job.Id));
    }

    [Fact]
    public void CameraMomentsPayBuzzButOnlyAFewTimesADay()
    {
        var (m, biz) = Make();
        TakeOver(m, "CHPT");
        var ops = biz.GetOps("CHPT")!;
        var w = new Wallet(0);
        var moment = biz.Config.Moments.First();
        for (var i = 0; i < BusinessEngine.MomentsPerDay; i++)
            Assert.True(biz.ExecuteAction(0, "CHPT", BusinessActionKind.ClaimMoment, moment.Id, 0, w).BuzzGained > 0);
        var buzz = ops.Buzz;
        Assert.Equal(0, biz.ExecuteAction(0, "CHPT", BusinessActionKind.ClaimMoment, moment.Id, 0, w).BuzzGained);
        Assert.Equal(buzz, ops.Buzz);
        Assert.Equal(0, biz.MomentsLeftToday("CHPT"));
    }

    [Fact]
    public void MessagesHaveNoWrongAnswersAndExpireQuietly()
    {
        var (m, biz) = Make();
        TakeOver(m, "CHPT");
        var ops = biz.GetOps("CHPT")!;
        var memo = biz.Config.Memos.First(x => x.Ticker == "CHPT");
        var w = new Wallet(10_000);

        ops.ActiveMemoId = memo.Id;
        var res = biz.ExecuteAction(0, "CHPT", BusinessActionKind.ResolveMessage, memo.Choices[0].Id, 0, w);
        Assert.True(res.Ok);
        Assert.True(res.BuzzGained > 0);
        Assert.Null(ops.ActiveMemoId);
        Assert.All(biz.Config.Memos.SelectMany(x => x.Choices), c => Assert.True(c.Buzz > 0, c.Id));

        biz.AdvanceToDay(m.CurrentDay);
        ops.ActiveMemoId = memo.Id;
        ops.MemoArrivedDay = m.CurrentDay;
        var buzz = ops.Buzz;
        biz.AdvanceToDay(m.CurrentDay + BusinessEngine.MemoExpireDays);
        Assert.NotEqual(memo.Id, ops.ActiveMemoId);
        Assert.Equal(buzz, ops.Buzz);
    }

    [Fact]
    public void EarningsNeedFiveDaysOfTenureAndAQuietQuarterIsNeverAMiss()
    {
        var (m, biz) = Make();
        TakeOver(m, "IVNF");
        var ops = biz.GetOps("IVNF")!;
        var cap = m.MarketCap("IVNF");
        Assert.Null(m.OnCompanyEarnings!("IVNF", m.CurrentDay + 1, cap));

        var day = m.CurrentDay + BusinessEngine.MinTenureDaysForEarnings;
        ops.QuarterBuzz = 0;
        var quiet = m.OnCompanyEarnings!("IVNF", day, cap)!.Value;
        Assert.False(quiet.IsMiss);
        Assert.False(quiet.IsBeat);
        Assert.True(quiet.SurpriseMove > 0);

        ops.QuarterBuzz = BusinessEngine.QuarterBeatBuzz;
        var beat = m.OnCompanyEarnings!("IVNF", day, cap)!.Value;
        Assert.True(beat.IsBeat);
        Assert.True(beat.SurpriseMove >= 0.03);
        Assert.Equal(0, ops.QuarterBuzz);
    }

    [Fact]
    public void SaveLoadRoundTripsTheOwnersBusiness()
    {
        var (m, biz) = Make();
        TakeOver(m, "IVNF");
        var ops = biz.GetOps("IVNF")!;
        Assert.Equal(m.CurrentDay, ops.ControlSinceDay);
        ops.Treasury = 321;
        ops.Buzz = 444;
        var job = biz.JobOffers("IVNF").First();
        Assert.True(biz.ExecuteAction(0, "IVNF", BusinessActionKind.AcceptJob, job.Id, 0, new Wallet(0)).Ok);

        var saved = biz.SaveState();
        var (m2, biz2) = Make(99UL);
        m2.LoadState(m.SaveState());
        biz2.LoadState(saved);
        var back = biz2.GetOps("IVNF")!;
        Assert.Equal(m.ControllingOwnerOf("IVNF"), back.OwnerPlayerId);
        Assert.Equal(321, back.Treasury);
        Assert.Equal(444, back.Buzz);
        Assert.Equal(job.Id, back.ActiveJobId);
    }

    [Fact]
    public void EveryJobHasAMissionAndEveryShiftHasACounterMinigame()
    {
        var root = RepoRoot();
        var (m, biz) = Make();
        var story = OpenSandbox2D.Story.StoryLoader.LoadFromDirectory(Path.Combine(root, "content", "story"));
        var games = OpenSandbox2D.Minigames.MinigameCatalog.LoadFromFile(Path.Combine(root, "content", "data", "business", "minigames.json"));
        foreach (var job in biz.Config.Jobs)
        {
            Assert.NotNull(biz.Config.Company(job.Ticker));
            var mission = story.Find(job.MissionId);
            Assert.True(mission is not null, job.MissionId);
            Assert.True(mission!.Replay is not null, job.MissionId);
            if (job.Kind == BusinessJobKind.Shift)
                Assert.True(games.TryGet($"biz_{job.Id}", out _), job.Id);
        }
        foreach (var c in biz.Config.Companies.Where(c => !c.IsRegional))
        {
            Assert.Contains(biz.Config.Jobs, j => j.Ticker == c.Ticker && j.Kind == BusinessJobKind.Shift);
            Assert.NotEmpty(c.Products);
            foreach (var col in new[] { c.Brand.Primary, c.Brand.Accent, c.Brand.Paper })
                Assert.True(OpenSandbox2D.Rendering.Palette.TryNamed(col, out _), $"{c.Ticker} colour {col}");
        }
    }

    [Fact]
    public void EveryCompanyAndOfficeMapInContentResolves()
    {
        var root = RepoRoot();
        var (m, biz) = Make();
        foreach (var c in biz.Config.Companies)
        {
            Assert.NotNull(m.Config.Stock(c.Ticker));
            if (c.IsRegional)
                continue;
            Assert.True(File.Exists(Path.Combine(root, "content", "maps", c.OfficeMapId + ".json")), c.OfficeMapId);
            Assert.True(File.Exists(Path.Combine(root, "content", "maps", c.SourceMapId + ".json")), c.SourceMapId!);
        }
        foreach (var s in m.Config.Stocks.Where(s => s.InTown))
            Assert.NotNull(biz.Config.Company(s.Ticker));
        foreach (var u in biz.Config.Upgrades)
        {
            Assert.NotNull(m.Config.Stock(u.Ticker));
            foreach (var p in u.WorldProps)
            {
                Assert.True(File.Exists(Path.Combine(root, "content", "maps", p.MapId + ".json")), p.MapId);
                Assert.True(File.Exists(Path.Combine(root, "content", "props", p.PropId + ".prop.json")), p.PropId);
            }
        }
    }
}
