using Microsoft.Xna.Framework;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Business;
using OpenSandbox2D.Core;
using OpenSandbox2D.Market;
using OpenSandbox2D.Ui.Desktop;
using static OpenSandbox2D.Ui.Business.OwnerLayout;

namespace OpenSandbox2D.Ui.Business;

public enum OwnerTab
{
    Jobs = 0,
    Projects = 1,
    Partners = 2
}

/// <summary>
/// The owner's office software: a full-screen app in each company's own colours. It shows the shop on camera,
/// the safe, the manager's messages, and the jobs board. Taking a job logs off and sends the owner out into
/// the world (a counter shift, an errand). Nothing here needs regular attention: the safe fills on its own.
/// </summary>
public sealed partial class OwnerApp : IFullScreenDesktopApp
{
    private readonly BusinessEngine _business;
    private readonly MarketEngine _market;
    private readonly Func<int> _getPlayerId;
    private readonly Func<int> _getCash;
    private readonly Func<string, BusinessActionKind, string?, int, BusinessActionResult> _execute;
    private readonly Func<string, string, BusinessActionResult> _startJob;
    private readonly Func<bool> _jobsRun;
    private readonly Action<string>? _onJumpToStock;
    private readonly ISfxSink? _sfx;
    private readonly ShopCam _cam = new();

    private OwnerTab _tab = OwnerTab.Jobs;
    private string? _ticker;
    private bool _messageOpen;
    private string? _banner;
    private bool _bannerBad;
    private float _bannerTime;
    private float _time;
    private Point _mouse;
    private bool _pointer;
    private readonly List<(string Text, float Age)> _camPops = new();

    public OwnerApp(
        BusinessEngine business,
        MarketEngine market,
        Func<int> getPlayerId,
        Func<int> getCash,
        Func<string, BusinessActionKind, string?, int, BusinessActionResult> execute,
        Func<string, string, BusinessActionResult> startJob,
        Func<bool> jobsRun,
        Action<string>? onJumpToStock = null,
        ISfxSink? sfx = null)
    {
        _business = business;
        _market = market;
        _getPlayerId = getPlayerId;
        _getCash = getCash;
        _execute = execute;
        _startJob = startJob;
        _jobsRun = jobsRun;
        _onJumpToStock = onJumpToStock;
        _sfx = sfx;
    }

    public string Id => "business";
    public string TitleEn => "Owner's Office";
    public string ShortLabelEn => "My Business";
    public string IconKind => "business";
    public Rectangle DefaultBounds => new(0, 0, Game1.VirtualWidth, Game1.VirtualHeight);
    public bool WantsClose { get; set; }
    public bool WantsLogOff { get; set; }

    public OwnerTab ActiveTab => _tab;
    public string? SelectedTicker => _ticker;

    public void FocusTicker(string ticker)
    {
        if (!string.IsNullOrWhiteSpace(ticker))
            _ticker = ticker.Trim().ToUpperInvariant();
    }

    public void SelectTab(OwnerTab tab) => _tab = tab;

    /// <summary>Screenshot harness: open the manager's message.</summary>
    public void OpenMessage() => _messageOpen = Ops?.ActiveMemoId is not null;

    public void OnOpen()
    {
        _banner = null;
        _bannerTime = 0f;
        _messageOpen = false;
        EnsureSelection();
    }

    public void NotifyActionResult(BusinessActionResult res)
    {
        _banner = res.MessageEn;
        _bannerBad = !res.Ok;
        _bannerTime = 3.5f;
        _sfx?.Play(res.Ok ? WorldSfx.CoinPickup : WorldSfx.UiError);
    }

    private int Pid => _getPlayerId();
    private IReadOnlyList<CompanyOpsState> Owned => _business.OwnedBy(Pid);
    private CompanyOpsState? Ops => _ticker is null ? null : _business.GetOps(_ticker);
    private BusinessCompanyDef? Company => _ticker is null ? null : _business.Config.Company(_ticker);
    private StockDef? Stock => _ticker is null ? null : _market.Config.Stock(_ticker);

    private void EnsureSelection()
    {
        var owned = Owned;
        if (owned.Count == 0)
        {
            _ticker = null;
            return;
        }
        if (_ticker is null || !owned.Any(o => string.Equals(o.Ticker, _ticker, StringComparison.OrdinalIgnoreCase)))
            _ticker = owned[0].Ticker;
        _cam.Reset(_ticker);
    }

    public void Update(in PlayerIntent intent, Rectangle client, float dt)
    {
        _time += dt;
        _bannerTime = Math.Max(0f, _bannerTime - dt);
        for (var i = _camPops.Count - 1; i >= 0; i--)
        {
            _camPops[i] = (_camPops[i].Text, _camPops[i].Age + dt);
            if (_camPops[i].Age > 1.6f)
                _camPops.RemoveAt(i);
        }

        _pointer = intent.PointerActive;
        _mouse = new Point((int)MathF.Round(intent.PointerX), (int)MathF.Round(intent.PointerY));
        var ui = UiInput.From(intent);
        EnsureSelection();

        if (_messageOpen)
        {
            UpdateMessage(in ui, intent.Cancel);
            return;
        }

        if (intent.Cancel)
        {
            WantsClose = true;
            return;
        }

        if (UpdateFooter(in ui))
            return;

        if (Ops is not { } ops)
        {
            UpdateEmpty(in ui);
            return;
        }

        var stock = Stock;
        _cam.Update(dt, ops.Stars, _market.CurrentHour,
            _business.Config.MomentsForSector(stock?.SectorId), _business.MomentsLeftToday(ops.Ticker) > 0);

        if (ui.Click && _cam.TryClaim(_mouse, CamInner, MomentCaption) is { } momentId)
        {
            var res = _execute(ops.Ticker, BusinessActionKind.ClaimMoment, momentId, 0);
            _sfx?.Play(res.Ok ? WorldSfx.CoinPickup : WorldSfx.UiError);
            _camPops.Add((res.MessageEn, 0f));
            return;
        }

        if (ui.Clicked(CollectBtn) && ops.Treasury > 0)
        {
            NotifyActionResult(_execute(ops.Ticker, BusinessActionKind.CollectSafe, null, 0));
            return;
        }

        if (ui.Clicked(MessageBtn) && ops.ActiveMemoId is not null)
        {
            _messageOpen = true;
            _sfx?.Play(WorldSfx.UiOpen);
            return;
        }

        for (var i = 0; i < Tabs.Length; i++)
        {
            if (ui.Clicked(Tabs[i]))
            {
                _tab = (OwnerTab)i;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }

        switch (_tab)
        {
            case OwnerTab.Jobs:
                UpdateJobs(in ui, ops);
                break;
            case OwnerTab.Projects:
                UpdateProjects(in ui, ops);
                break;
            case OwnerTab.Partners:
                UpdatePartners(in ui, ops);
                break;
        }
    }

    /// <summary>Company chips and the Exchange / Desktop / Log off buttons. True when a click was used.</summary>
    private bool UpdateFooter(in UiInput ui)
    {
        var owned = Owned;
        for (var i = 0; i < owned.Count && i < MaxChips; i++)
        {
            if (ui.Clicked(Chip(i)))
            {
                _ticker = owned[i].Ticker;
                _cam.Reset(_ticker);
                _messageOpen = false;
                _sfx?.Play(WorldSfx.UiMove);
                return true;
            }
        }

        if (ui.Clicked(ExchangeBtn))
        {
            WantsClose = true;
            _onJumpToStock?.Invoke(_ticker ?? "");
            return true;
        }
        if (ui.Clicked(DesktopBtn))
        {
            WantsClose = true;
            return true;
        }
        if (ui.Clicked(LogOffBtn))
        {
            WantsLogOff = true;
            _sfx?.Play(WorldSfx.UiClose);
            return true;
        }
        return false;
    }

    private const int MaxChips = 6;

    private static readonly Rectangle MomentCaption = new(Cam.X + 4, Cam.Bottom - 14, Cam.Width - 8, 11);

    private bool Over(Rectangle r) => _pointer && r.Contains(_mouse);
}
