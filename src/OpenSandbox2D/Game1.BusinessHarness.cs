using OpenSandbox2D.Business;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Market;
using OpenSandbox2D.Core;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Ui.Business;

namespace OpenSandbox2D;

/// <summary>
/// Screenshot harness: <c>--ui business[:projects|:partners|:message|:empty|:job]</c> opens the owner's office
/// software on a seeded game where player 0 runs Chipotle (and the farm, so the Partners page has a pair).
/// </summary>
public partial class Game1
{
    private bool StageHarnessBusiness(string ui)
    {
        var view = ui.Contains(':') ? ui[(ui.IndexOf(':') + 1)..].ToLowerInvariant() : "jobs";
        var world = _scenes.Current as WorldScene;

        _clock.Restore(3, 12.5f);
        _market = new MarketEngine(_marketConfig, seed: 20030914UL, seedHistory: true, startDay: 3, startHour: 12.5f);
        ResetBusiness(20030914UL);
        _wallet.Set(2400);

        const string ticker = "CHPT";
        if (view != "empty")
        {
            var rich = new Wallet(50_000_000);
            _market.ExecuteTrade(0, ticker, true, _market.MajorityThreshold(ticker) + 40, rich);
            _market.ExecuteTrade(0, "RFM", true, _market.MajorityThreshold("RFM"), rich);
            _business.AdvanceToDay(_clock.Day);

            var dto = _business.SaveState();
            foreach (var c in dto.Companies)
            {
                c.ControlSinceDay = 1;
                if (c.Ticker != ticker)
                    continue;
                c.Buzz = 470;
                c.Treasury = (int)(_business.SafeCapacity(ticker) * 0.7);
                c.LastProfit = _business.DailyProfit(ticker);
                var first = _businessConfig.UpgradesFor(ticker).OrderBy(u => u.MinStars).FirstOrDefault();
                if (first is not null)
                    c.BoughtUpgradeIds = new List<string> { first.Id };
                c.ActiveMemoId = _businessConfig.Memos.FirstOrDefault(m => m.Ticker == ticker)?.Id
                                 ?? _businessConfig.Memos.FirstOrDefault(m => m.Ticker is null)?.Id;
            }
            _business.LoadState(dto);
        }

        if (view == "job")
        {
            // Log on from the world like a player, take the first shift, and land back in the world with its marker.
            if (world is null)
                return false;
            OnOpenComputer(new OpenComputerRequest(0, world.Map.Id, "Harness"));
            var job = _business.JobOffers(ticker).First(j => j.Kind == BusinessJobKind.Shift);
            var res = StartBusinessJobFromDesk(ticker, job.Id);
            _log.Info($"Harness business job: {res.Ok} {res.MessageEn}");
            // One story tick, as the next frame in the world would do: the mission starts and its marker shows.
            foreach (var notice in Director.Update(_storyState).Notices)
                ShowStoryNotice(notice);
            return true;
        }

        var desktop = CreateDesktopScene(0, "Chipotle office", openStocksOnStart: false, focusBusinessTicker: view == "empty" ? null : ticker);
        desktop.CloseAllWindows();
        desktop.OpenApp("business");
        if (desktop.BusinessApp is { } app)
        {
            switch (view)
            {
                case "projects": app.SelectTab(OwnerTab.Projects); break;
                case "partners": app.SelectTab(OwnerTab.Partners); break;
                case "message": app.OpenMessage(); break;
            }
        }

        _scenes.ChangeScene(desktop);
        _scenes.ApplyPending();
        return true;
    }
}
