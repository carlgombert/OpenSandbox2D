using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Market;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Ui.Desktop;

public enum StockAppTab
{
    Market = 0,
    Rivals = 1,
    Portfolio = 2,
    News = 3,
    Economy = 4
}

public enum ChartRange
{
    Intraday = 0,
    Days10 = 1,
    Days30 = 2,
    Days60 = 3
}

/// <summary>
/// Approachable, tactile regional stock exchange app running inside <see cref="Scenes.DesktopScene"/>.
/// Mouse-first (hover/click/wheel, no 1-9 menus), plain everyday English, Palette colors + FontStashSharp text.
/// </summary>
public sealed class StockMarketApp : IDesktopApp
{
    private readonly MarketEngine _market;
    private readonly Func<int> _getPlayerId;
    private readonly Func<int> _getCash;
    private readonly Func<string, bool, int, TradeResult> _executeTrade;
    private readonly Action<string>? _onManageBusiness;
    private readonly ISfxSink? _sfx;

    private StockAppTab _tab = StockAppTab.Market;
    private string _selectedTicker;
    private string _filter = "all";
    private int _listScroll;
    private int _rivalsScroll;
    private int _portfolioScroll;
    private int _newsScroll;
    private string _newsFilter = "all";

    private ChartRange _chartRange = ChartRange.Days30;
    private bool _candleMode; // Line chart with shaded fill by default (friendlier); Candles one click away
    private int _orderQty = 5;

    private string? _bannerMsg;
    private bool _bannerIsError;
    private bool _bannerIsBuy;
    private float _bannerTimer;
    private float _animClock;
    private Point _mouse;
    private bool _pointerActive;

    private static readonly (string Id, string Label)[] CompanyFilters =
    {
        ("all", "All"),
        ("local", "In Town"),
        ("heavy", "Industry"),
        ("food", "Food"),
        ("owned", "Owned")
    };

    private static readonly int[] QtyPresets = { 1, 5, 10, 25 };

    public StockMarketApp(
        MarketEngine market,
        Func<int> getPlayerId,
        Func<int> getCash,
        Func<string, bool, int, TradeResult> executeTrade,
        ISfxSink? sfx = null,
        Action<string>? onManageBusiness = null)
    {
        _market = market;
        _getPlayerId = getPlayerId;
        _getCash = getCash;
        _executeTrade = executeTrade;
        _onManageBusiness = onManageBusiness;
        _sfx = sfx;
        _selectedTicker = market.Config.Stocks.FirstOrDefault()?.Ticker ?? "RMZ";
    }

    public string Id => "stocks";
    public string TitleEn => _market.Config.Exchange.NameEn;
    public string ShortLabelEn => "Exchange";
    public string IconKind => "stocks";
    public Rectangle DefaultBounds => new(12, 8, 456, 238);

    public StockAppTab ActiveTab => _tab;
    public string SelectedTicker => _selectedTicker;

    public void SelectTab(StockAppTab tab) => _tab = tab;

    public void SelectTicker(string ticker)
    {
        if (_market.Config.Stock(ticker) is { } s)
            _selectedTicker = s.Ticker;
    }

    public void SetChartMode(bool candles, ChartRange range = ChartRange.Days30)
    {
        _candleMode = candles;
        _chartRange = range;
    }

    public void NotifyTradeResult(TradeResult res)
    {
        _bannerIsError = !res.Ok;
        _bannerIsBuy = res.IsBuy;
        if (!res.Ok)
        {
            _bannerMsg = res.MessageEn;
        }
        else if (res.IsBuy)
        {
            _bannerMsg = $"Bought {res.Shares} {ShortCompanyName(res.Ticker)}!";
        }
        else
        {
            var pnlText = res.RealisedPnL >= 0.5
                ? $" (+${res.RealisedPnL:0} profit)"
                : res.RealisedPnL <= -0.5
                    ? $" (-${Math.Abs(res.RealisedPnL):0})"
                    : "";
            _bannerMsg = $"Sold {res.Shares} {ShortCompanyName(res.Ticker)}{pnlText}";
        }
        _bannerTimer = 3.8f;
        _sfx?.Play(res.Ok ? WorldSfx.CoinPickup : WorldSfx.UiError);
    }

    public void OnOpen()
    {
        _bannerTimer = 0f;
        _bannerMsg = null;
    }

    public void Update(in PlayerIntent intent, Rectangle client, float dt)
    {
        _animClock += dt;
        if (_bannerTimer > 0f)
            _bannerTimer = Math.Max(0f, _bannerTimer - dt);

        _pointerActive = intent.PointerActive;
        _mouse = new Point((int)MathF.Round(intent.PointerX), (int)MathF.Round(intent.PointerY));
        var click = intent.Click && _pointerActive;
        var wheel = intent.HotbarScroll;

        // Top tabs
        var tabRects = GetTabRects(client);
        for (var i = 0; i < tabRects.Length; i++)
        {
            if (click && tabRects[i].Contains(_mouse))
            {
                _tab = (StockAppTab)i;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }

        // Bottom ticker click -> News tab
        var tickerRect = GetTickerRect(client);
        if (click && tickerRect.Contains(_mouse))
        {
            _tab = StockAppTab.News;
            _sfx?.Play(WorldSfx.UiClick);
            return;
        }

        var content = GetContentRect(client);
        switch (_tab)
        {
            case StockAppTab.Market:
                UpdateMarketTab(content, click, wheel);
                break;
            case StockAppTab.Rivals:
                UpdateRivalsTab(content, click, wheel);
                break;
            case StockAppTab.Portfolio:
                UpdatePortfolioTab(content, click, wheel);
                break;
            case StockAppTab.News:
                UpdateNewsTab(content, click, wheel);
                break;
            case StockAppTab.Economy:
                UpdateEconomyTab(content, click);
                break;
        }
    }

    private void UpdateMarketTab(Rectangle content, bool click, int wheel)
    {
        var left = new Rectangle(content.X, content.Y, 190, content.Height);
        var right = new Rectangle(left.Right + 4, content.Y, content.Width - left.Width - 4, content.Height);

        var filterRects = GetFilterRects(left);
        for (var i = 0; i < filterRects.Length; i++)
        {
            if (click && filterRects[i].Contains(_mouse))
            {
                _filter = CompanyFilters[i].Id;
                _listScroll = 0;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }

        var listBox = new Rectangle(left.X, left.Y + 15, left.Width, left.Height - 15);
        var filtered = FilteredQuotes();
        const int visibleRows = 9;
        var maxScroll = Math.Max(0, filtered.Count - visibleRows);
        if (wheel != 0 && listBox.Contains(_mouse))
            _listScroll = Math.Clamp(_listScroll + Math.Sign(wheel), 0, maxScroll);
        else
            _listScroll = Math.Clamp(_listScroll, 0, maxScroll);

        var rowY = listBox.Y + 3;
        for (var i = 0; i < visibleRows && i + _listScroll < filtered.Count; i++)
        {
            var rowRect = new Rectangle(listBox.X + 2, rowY + i * 17, listBox.Width - 9, 17);
            if (click && rowRect.Contains(_mouse))
            {
                _selectedTicker = filtered[i + _listScroll].Def.Ticker;
                _sfx?.Play(WorldSfx.UiMove);
                return;
            }
        }

        // Chart timeframe & mode
        var rangeRects = GetChartRangeRects(right);
        for (var i = 0; i < rangeRects.Length; i++)
        {
            if (click && rangeRects[i].Contains(_mouse))
            {
                _chartRange = (ChartRange)i;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }

        GetChartModeRects(right, out var rivalsJumpBtn, out var lineBtn, out var candleBtn);
        if (click && rivalsJumpBtn.Contains(_mouse))
        {
            _tab = StockAppTab.Rivals;
            _sfx?.Play(WorldSfx.UiClick);
            return;
        }
        if (click && lineBtn.Contains(_mouse))
        {
            _candleMode = false;
            _sfx?.Play(WorldSfx.UiClick);
            return;
        }
        if (click && candleBtn.Contains(_mouse))
        {
            _candleMode = true;
            _sfx?.Play(WorldSfx.UiClick);
            return;
        }

        // One-click trade ticket
        var ticket = GetTicketRect(right);
        GetTradeButtons(ticket, out var qtyRects, out var maxBtn, out var ctrlBtn, out var buyExecBtn, out var sellExecBtn);

        for (var i = 0; i < qtyRects.Length; i++)
        {
            if (click && qtyRects[i].Contains(_mouse))
            {
                _orderQty = QtyPresets[i];
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }

        if (click && maxBtn.Contains(_mouse))
        {
            _orderQty = ComputeMaxBuyShares();
            _sfx?.Play(WorldSfx.UiClick);
            return;
        }

        if (click && ctrlBtn.Contains(_mouse))
        {
            var pid = _getPlayerId();
            if (_market.IsMajorityOwner(pid, _selectedTicker))
            {
                _onManageBusiness?.Invoke(_selectedTicker);
                _sfx?.Play(WorldSfx.UiOpen);
            }
            else
            {
                var needed = _market.SharesNeededForMajority(pid, _selectedTicker);
                var avail = _market.AvailableFloat(_selectedTicker);
                _orderQty = Math.Max(1, avail > 0 ? Math.Min(needed, avail) : needed);
                _sfx?.Play(WorldSfx.UiClick);
            }
            return;
        }

        if (click && buyExecBtn.Contains(_mouse))
        {
            var res = _executeTrade(_selectedTicker, true, _orderQty);
            NotifyTradeResult(res);
            return;
        }

        if (click && sellExecBtn.Contains(_mouse))
        {
            var owned = _market.GetPortfolio(_getPlayerId()).SharesOf(_selectedTicker);
            var sellQty = owned > 0 ? Math.Min(_orderQty, owned) : _orderQty;
            var res = _executeTrade(_selectedTicker, false, sellQty);
            NotifyTradeResult(res);
        }
    }

    private void UpdateRivalsTab(Rectangle content, bool click, int wheel)
    {
        var left = new Rectangle(content.X, content.Y, 150, content.Height);
        var right = new Rectangle(left.Right + 4, content.Y, content.Width - left.Width - 4, content.Height);
        var all = _market.GetAllQuotes();
        const int visibleRows = 11;
        var maxScroll = Math.Max(0, all.Count - visibleRows);
        if (wheel != 0 && left.Contains(_mouse))
            _rivalsScroll = Math.Clamp(_rivalsScroll + Math.Sign(wheel), 0, maxScroll);
        else
            _rivalsScroll = Math.Clamp(_rivalsScroll, 0, maxScroll);

        var rowY = left.Y + 14;
        for (var i = 0; i < visibleRows && i + _rivalsScroll < all.Count; i++)
        {
            var r = new Rectangle(left.X + 2, rowY + i * 14, left.Width - 9, 14);
            if (click && r.Contains(_mouse))
            {
                _selectedTicker = all[i + _rivalsScroll].Def.Ticker;
                _sfx?.Play(WorldSfx.UiMove);
                return;
            }
        }

        if (!click)
            return;

        // Side-by-side cards: left = selected company, right = direct rival(s)
        var cardsArea = new Rectangle(right.X, right.Y + 102, right.Width, right.Height - 102);
        var selfCard = new Rectangle(cardsArea.X, cardsArea.Y, 134, cardsArea.Height);
        var selfBuyBtn = new Rectangle(selfCard.X + 5, selfCard.Bottom - 19, 60, 14);
        var selfViewBtn = new Rectangle(selfBuyBtn.Right + 4, selfCard.Bottom - 19, 60, 14);

        if (selfBuyBtn.Contains(_mouse))
        {
            NotifyTradeResult(_executeTrade(_selectedTicker, true, 5));
            return;
        }
        if (selfViewBtn.Contains(_mouse))
        {
            _tab = StockAppTab.Market;
            _sfx?.Play(WorldSfx.UiClick);
            return;
        }

        var rivals = _market.GetCompetitors(_selectedTicker);
        var rivalCol = new Rectangle(selfCard.Right + 4, cardsArea.Y, cardsArea.Width - selfCard.Width - 4, cardsArea.Height);
        var count = Math.Min(2, rivals.Count);
        for (var i = 0; i < count; i++)
        {
            var card = count == 1
                ? rivalCol
                : new Rectangle(rivalCol.X, rivalCol.Y + i * ((rivalCol.Height - 3) / 2 + 3), rivalCol.Width, (rivalCol.Height - 3) / 2);
            var buyBtn = new Rectangle(card.X + 5, card.Bottom - 17, 66, 13);
            var focusBtn = new Rectangle(buyBtn.Right + 4, card.Bottom - 17, 68, 13);

            if (buyBtn.Contains(_mouse))
            {
                NotifyTradeResult(_executeTrade(rivals[i].Def.Ticker, true, 5));
                return;
            }
            if (focusBtn.Contains(_mouse))
            {
                _selectedTicker = rivals[i].Def.Ticker;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }
    }

    private void UpdatePortfolioTab(Rectangle content, bool click, int wheel)
    {
        var table = new Rectangle(content.X, content.Y + 30, content.Width, 94);
        var holdings = _market.GetPortfolio(_getPlayerId()).Holdings
            .OrderByDescending(h => h.Shares * _market.GetPrice(h.Ticker))
            .ToList();
        const int visible = 4;
        var maxScroll = Math.Max(0, holdings.Count - visible);
        if (wheel != 0 && table.Contains(_mouse))
            _portfolioScroll = Math.Clamp(_portfolioScroll + Math.Sign(wheel), 0, maxScroll);
        else
            _portfolioScroll = Math.Clamp(_portfolioScroll, 0, maxScroll);

        var rowY = table.Y + 15;
        for (var i = 0; i < visible && i + _portfolioScroll < holdings.Count; i++)
        {
            var h = holdings[i + _portfolioScroll];
            var rowRect = new Rectangle(table.X + 2, rowY + i * 19, table.Width - 10, 18);
            var sellAllBtn = new Rectangle(rowRect.Right - 46, rowRect.Y + 2, 44, 14);

            if (click && sellAllBtn.Contains(_mouse))
            {
                var res = _executeTrade(h.Ticker, false, h.Shares);
                NotifyTradeResult(res);
                return;
            }

            if (click && rowRect.Contains(_mouse))
            {
                _selectedTicker = h.Ticker;
                _tab = StockAppTab.Market;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }
    }

    private void UpdateNewsTab(Rectangle content, bool click, int wheel)
    {
        var filters = GetNewsFilterRects(content);
        string[] ids = { "all", "event", "macro", "company" };
        for (var i = 0; i < filters.Length; i++)
        {
            if (click && filters[i].Contains(_mouse))
            {
                _newsFilter = ids[i];
                _newsScroll = 0;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }

        var box = new Rectangle(content.X, content.Y + 17, content.Width, content.Height - 17);
        var items = FilteredNews();
        const int visible = 10;
        var maxScroll = Math.Max(0, items.Count - visible);
        if (wheel != 0 && box.Contains(_mouse))
            _newsScroll = Math.Clamp(_newsScroll + Math.Sign(wheel), 0, maxScroll);
        else
            _newsScroll = Math.Clamp(_newsScroll, 0, maxScroll);

        for (var i = 0; i < visible && i + _newsScroll < items.Count; i++)
        {
            var item = items[i + _newsScroll];
            var r = new Rectangle(box.X + 2, box.Y + 3 + i * 15, box.Width - 10, 15);
            if (click && r.Contains(_mouse) && item.Ticker is not null)
            {
                _selectedTicker = item.Ticker;
                _tab = StockAppTab.Market;
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }
    }

    private void UpdateEconomyTab(Rectangle content, bool click)
    {
        if (!click)
            return;

        GetMoverCards(content, out var gainerCard, out var dropperCard);
        var quotes = _market.GetAllQuotes();
        if (quotes.Count == 0)
            return;

        var top = quotes.OrderByDescending(q => q.DayChangePct).First();
        var bot = quotes.OrderBy(q => q.DayChangePct).First();

        if (gainerCard.Contains(_mouse))
        {
            _selectedTicker = top.Def.Ticker;
            _tab = StockAppTab.Market;
            _sfx?.Play(WorldSfx.UiClick);
        }
        else if (dropperCard.Contains(_mouse))
        {
            _selectedTicker = bot.Def.Ticker;
            _tab = StockAppTab.Market;
            _sfx?.Play(WorldSfx.UiClick);
        }
    }

    // ------------------------------------------------------------------ draw pixels

    public void DrawPixels(SpriteBatch sb, OsChrome chrome, Rectangle client)
    {
        // Top navigation tabs
        var tabRects = GetTabRects(client);
        for (var i = 0; i < tabRects.Length; i++)
        {
            var active = (int)_tab == i;
            var hover = _pointerActive && tabRects[i].Contains(_mouse);
            chrome.Button(sb, tabRects[i], hover, active, enabled: true, activeFill: chrome.FieldBg);
        }

        // Open / Closed pill
        var statusRect = new Rectangle(client.X + 252, client.Y + 3, 36, 13);
        chrome.Sunken(sb, statusRect, _market.IsOpen ? chrome.UpColor : Palette.Named("slate"));

        // Cash + Net Worth tray
        var cashRect = new Rectangle(client.Right - 150, client.Y + 3, 147, 13);
        chrome.Sunken(sb, cashRect, chrome.FieldBg);

        // Main content
        var content = GetContentRect(client);
        switch (_tab)
        {
            case StockAppTab.Market:
                DrawMarketPixels(sb, chrome, content);
                break;
            case StockAppTab.Rivals:
                DrawRivalsPixels(sb, chrome, content);
                break;
            case StockAppTab.Portfolio:
                DrawPortfolioPixels(sb, chrome, content);
                break;
            case StockAppTab.News:
                DrawNewsPixels(sb, chrome, content);
                break;
            case StockAppTab.Economy:
                DrawEconomyPixels(sb, chrome, content);
                break;
        }

        // Bottom live wire strip
        var tickerRect = GetTickerRect(client);
        chrome.Sunken(sb, tickerRect, chrome.TerminalBg);
        var latest = CurrentTickerItem();
        var badgeCol = latest is { IsGameEvent: true } ? chrome.DownColor : chrome.TitleActiveLeft;
        chrome.Painter.Rect(sb, tickerRect.X + 2, tickerRect.Y + 2, 30, tickerRect.Height - 4, badgeCol);
    }

    private void DrawMarketPixels(SpriteBatch sb, OsChrome chrome, Rectangle content)
    {
        var left = new Rectangle(content.X, content.Y, 190, content.Height);
        var right = new Rectangle(left.Right + 4, content.Y, content.Width - left.Width - 4, content.Height);

        // Filter pills
        var filterRects = GetFilterRects(left);
        for (var i = 0; i < filterRects.Length; i++)
        {
            var active = string.Equals(_filter, CompanyFilters[i].Id, StringComparison.OrdinalIgnoreCase);
            chrome.Button(sb, filterRects[i], _pointerActive && filterRects[i].Contains(_mouse), active, true, chrome.SoftHighlight);
        }

        // Company list with sector icons & inline sparklines
        var listBox = new Rectangle(left.X, left.Y + 15, left.Width, left.Height - 15);
        chrome.Sunken(sb, listBox, chrome.FieldBg);

        var portfolio = _market.GetPortfolio(_getPlayerId());
        var filtered = FilteredQuotes();
        const int visibleRows = 9;
        var rowY = listBox.Y + 3;
        for (var i = 0; i < visibleRows && i + _listScroll < filtered.Count; i++)
        {
            var q = filtered[i + _listScroll];
            var rowRect = new Rectangle(listBox.X + 2, rowY + i * 17, listBox.Width - 9, 17);
            var selected = string.Equals(q.Def.Ticker, _selectedTicker, StringComparison.OrdinalIgnoreCase);
            var hover = _pointerActive && rowRect.Contains(_mouse);

            if (selected)
                chrome.Painter.Rect(sb, rowRect, chrome.TitleActiveLeft);
            else if (hover)
                chrome.Painter.Rect(sb, rowRect, Palette.Named("linen"));
            else if ((i & 1) == 1)
                chrome.Painter.Rect(sb, rowRect, Palette.Named("paper"));

            // Sector pixel icon
            chrome.DrawSectorIcon(sb, q.Def.SectorId, rowRect.X + 3, rowRect.Y + 5);

            // Mini inline 10-day sparkline
            var spark = new Rectangle(rowRect.X + 94, rowRect.Y + 4, 24, 9);
            DrawMiniSparkline(sb, chrome, spark, q, selected);

            // Owned marker bar (thick bright gold if majority owner!)
            var isBoss = _market.IsMajorityOwner(_getPlayerId(), q.Def.Ticker);
            if (isBoss)
                chrome.Painter.Rect(sb, rowRect.X + 1, rowRect.Y + 1, 2, 15, chrome.AccentGold);
            else if (portfolio.SharesOf(q.Def.Ticker) > 0)
                chrome.Painter.Rect(sb, rowRect.X + 1, rowRect.Y + 2, 1, 13, chrome.AccentHoney);
        }

        DrawMiniScrollbar(sb, chrome, new Rectangle(listBox.Right - 6, listBox.Y + 3, 4, listBox.Height - 6), _listScroll, visibleRows, filtered.Count);

        // Right panel: Company header card
        var headerRect = new Rectangle(right.X, right.Y, right.Width, 28);
        chrome.Raised(sb, headerRect, chrome.Face);

        if (_market.GetQuote(_selectedTicker) is { } quote)
        {
            chrome.DrawSectorIcon(sb, quote.Def.SectorId, headerRect.X + 5, headerRect.Y + 5);
            // Mood / Local / Majority Owner pill
            var isOwner = _market.IsMajorityOwner(_getPlayerId(), quote.Def.Ticker);
            var (_, moodCol) = isOwner ? ("OWNER", Palette.Named("brassdark")) : MoodBadge(quote);
            var moodPill = new Rectangle(headerRect.X + 150, headerRect.Y + 4, 42, 10);
            chrome.Painter.Rect(sb, moodPill, moodCol);
            if (isOwner)
                chrome.Painter.Outline(sb, moodPill, chrome.AccentGold);
        }

        // Chart controls
        var rangeRects = GetChartRangeRects(right);
        for (var i = 0; i < rangeRects.Length; i++)
            chrome.Button(sb, rangeRects[i], _pointerActive && rangeRects[i].Contains(_mouse), (int)_chartRange == i, true, chrome.SoftHighlight);

        GetChartModeRects(right, out var rivalsJumpBtn, out var lineBtn, out var candleBtn);
        chrome.Button(sb, rivalsJumpBtn, _pointerActive && rivalsJumpBtn.Contains(_mouse), false, true);
        chrome.Button(sb, lineBtn, _pointerActive && lineBtn.Contains(_mouse), !_candleMode, true, chrome.SoftHighlight);
        chrome.Button(sb, candleBtn, _pointerActive && candleBtn.Contains(_mouse), _candleMode, true, chrome.SoftHighlight);

        // Chart box
        var chartRect = GetChartRect(right);
        chrome.Sunken(sb, chartRect, chrome.TerminalBg);
        if (_market.GetQuote(_selectedTicker) is { } chartQuote)
            DrawPriceChart(sb, chrome, chartRect, chartQuote);

        // Animated trade banner overlaid cleanly at top-left of chart when a trade just executed
        if (_bannerTimer > 0f && !string.IsNullOrWhiteSpace(_bannerMsg))
        {
            var banBg = _bannerIsError ? chrome.DownColor : (_bannerIsBuy ? chrome.UpColor : Palette.Named("navy"));
            var banRect = new Rectangle(chartRect.X + 4, chartRect.Y + 4, 152, 13);
            chrome.Painter.Rect(sb, banRect, banBg);
            chrome.Painter.Outline(sb, banRect, _bannerIsError ? chrome.DownTint : chrome.AccentGold);
        }

        // One-click Trade Bar
        var ticket = GetTicketRect(right);
        chrome.Raised(sb, ticket, chrome.Face);
        GetTradeButtons(ticket, out var qtyRects, out var maxBtn, out var ctrlBtn, out var buyExecBtn, out var sellExecBtn);

        for (var i = 0; i < qtyRects.Length; i++)
            chrome.Button(sb, qtyRects[i], _pointerActive && qtyRects[i].Contains(_mouse), _orderQty == QtyPresets[i], true, chrome.SoftHighlight);
        chrome.Button(sb, maxBtn, _pointerActive && maxBtn.Contains(_mouse), false, true);

        var pid = _getPlayerId();
        var isMajority = _market.IsMajorityOwner(pid, _selectedTicker);
        var ctrlHover = _pointerActive && ctrlBtn.Contains(_mouse);
        if (isMajority)
        {
            chrome.ActionButton(sb, ctrlBtn, ctrlHover ? chrome.AccentGold : Palette.Named("brassdark"),
                chrome.AccentHoney, Palette.Named("coal"), _onManageBusiness is not null);
        }
        else
        {
            chrome.Button(sb, ctrlBtn, ctrlHover, false, true);
        }

        // Ownership progress bar toward >50% control
        var barRect = new Rectangle(ticket.X + 5, ticket.Y + 18, ticket.Width - 10, 5);
        chrome.Sunken(sb, barRect, chrome.TerminalBg);
        var ownPct = Math.Clamp(_market.OwnershipPct(pid, _selectedTicker) / 100.0, 0.0, 1.0);
        var fillW = (int)Math.Round(ownPct * (barRect.Width - 2));
        if (fillW > 0)
            chrome.Painter.Rect(sb, barRect.X + 1, barRect.Y + 1, fillW, barRect.Height - 2, isMajority ? chrome.AccentGold : chrome.AccentCyan);
        // 50% threshold tick mark in center
        var halfX = barRect.X + barRect.Width / 2;
        chrome.Painter.Rect(sb, halfX, barRect.Y, 1, barRect.Height, chrome.Highlight);

        var owned = portfolio.SharesOf(_selectedTicker);
        var buyEst = _market.EstimateTrade(pid, _selectedTicker, true, _orderQty, _getCash());
        var sellQty = owned > 0 ? Math.Min(_orderQty, owned) : _orderQty;
        var sellEst = _market.EstimateTrade(pid, _selectedTicker, false, sellQty, _getCash());

        var buyHover = _pointerActive && buyExecBtn.Contains(_mouse);
        var sellHover = _pointerActive && sellExecBtn.Contains(_mouse);

        chrome.ActionButton(
            sb,
            buyExecBtn,
            buyHover ? chrome.UpBright : chrome.UpColor,
            Palette.Named("mint"),
            Palette.Named("mossdark"),
            buyEst.CanExecute);

        chrome.ActionButton(
            sb,
            sellExecBtn,
            sellHover ? chrome.DownBright : chrome.DownColor,
            chrome.DownTint,
            Palette.Named("oxblood"),
            sellEst.CanExecute);
    }

    private void DrawMiniSparkline(SpriteBatch sb, OsChrome chrome, Rectangle box, StockQuote q, bool selected)
    {
        var pts = new List<double>(10);
        var take = Math.Min(9, q.DailyCandles.Count);
        for (var i = q.DailyCandles.Count - take; i < q.DailyCandles.Count; i++)
            pts.Add(q.DailyCandles[i].Close);
        pts.Add(q.Price);
        if (pts.Count < 2)
            return;

        var min = pts.Min();
        var max = pts.Max();
        var span = Math.Max(0.01, max - min);
        var up = pts[^1] >= pts[0];
        var col = selected
            ? (up ? Palette.Named("neongreen") : chrome.DownTint)
            : (up ? chrome.UpColor : chrome.DownColor);

        for (var i = 0; i < pts.Count - 1; i++)
        {
            var x0 = box.X + i * (box.Width - 1) / (pts.Count - 1);
            var x1 = box.X + (i + 1) * (box.Width - 1) / (pts.Count - 1);
            var y0 = box.Bottom - 1 - (int)Math.Round((pts[i] - min) / span * (box.Height - 1));
            var y1 = box.Bottom - 1 - (int)Math.Round((pts[i + 1] - min) / span * (box.Height - 1));
            chrome.DrawLine(sb, x0, y0, x1, y1, col);
        }
    }

    private void DrawPriceChart(SpriteBatch sb, OsChrome chrome, Rectangle box, StockQuote quote)
    {
        var candles = GetChartCandles(quote);
        var plot = new Rectangle(box.X + 4, box.Y + 4, box.Width - 44, box.Height - 8);

        for (var g = 0; g <= 2; g++)
        {
            var gy = plot.Y + g * (plot.Height - 1) / 2;
            chrome.Painter.Rect(sb, plot.X, gy, plot.Width, 1, chrome.TerminalGrid);
        }
        chrome.Painter.Rect(sb, plot.Right + 2, plot.Y, 1, plot.Height, chrome.TerminalGrid);

        if (candles.Count == 0)
            return;

        var holding = _market.GetPortfolio(_getPlayerId()).GetHolding(quote.Def.Ticker);
        ComputeMinMax(candles, holding?.AvgCost, out var minP, out var maxP);
        int MapY(double price)
        {
            var t = (price - minP) / Math.Max(0.0001, maxP - minP);
            return plot.Bottom - 1 - (int)Math.Round(Math.Clamp(t, 0.0, 1.0) * (plot.Height - 2));
        }

        if (_candleMode)
        {
            var n = candles.Count;
            var pitch = Math.Max(2, plot.Width / Math.Max(1, n));
            var bodyW = Math.Clamp(pitch - 2, 1, 7);
            var startX = Math.Max(plot.X, plot.Right - n * pitch);

            for (var i = 0; i < n; i++)
            {
                var c = candles[i];
                var cx = startX + i * pitch + pitch / 2;
                if (cx < plot.X || cx >= plot.Right)
                    continue;
                var yHigh = MapY(c.High);
                var yLow = MapY(c.Low);
                var yOpen = MapY(c.Open);
                var yClose = MapY(c.Close);
                var col = c.Close >= c.Open ? chrome.UpBright : chrome.DownBright;

                chrome.Painter.Rect(sb, cx, yHigh, 1, Math.Max(1, yLow - yHigh + 1), Palette.Named("fog"));
                var top = Math.Min(yOpen, yClose);
                var h = Math.Max(1, Math.Abs(yClose - yOpen) + 1);
                chrome.Painter.Rect(sb, cx - bodyW / 2, top, bodyW, h, col);
            }
        }
        else
        {
            var n = candles.Count;
            var upTrend = candles[^1].Close >= candles[0].Open;
            var lineCol = upTrend ? Palette.Named("neongreen") : chrome.DownTint;
            var fillCol = (upTrend ? chrome.UpColor : chrome.DownColor) * 0.28f;

            for (var i = 0; i < n - 1; i++)
            {
                var x0 = plot.X + (int)Math.Round(i * (plot.Width - 2.0) / Math.Max(1, n - 1));
                var x1 = plot.X + (int)Math.Round((i + 1) * (plot.Width - 2.0) / Math.Max(1, n - 1));
                var y0 = MapY(candles[i].Close);
                var y1 = MapY(candles[i + 1].Close);
                chrome.DrawAreaSegment(sb, x0, y0, x1, y1, plot.Bottom - 1, fillCol);
                chrome.DrawLine(sb, x0, y0, x1, y1, lineCol);
            }

            // Live pulsing tip dot
            var lx = plot.Right - 2;
            var ly = MapY(candles[^1].Close);
            var pulse = MathF.Sin(_animClock * 5f) > 0f;
            if (pulse)
                chrome.Painter.Rect(sb, lx - 2, ly - 2, 5, 5, lineCol * 0.45f);
            chrome.Painter.Rect(sb, lx - 1, ly - 1, 3, 3, chrome.Highlight);
        }

        // Dashed gold "Your buy price" line so you can literally SEE if you're above or below cost!
        if (holding is not null && holding.AvgCost >= minP && holding.AvgCost <= maxP)
        {
            var avgY = MapY(holding.AvgCost);
            chrome.DrawDashedHLine(sb, plot.X, plot.Right, avgY, chrome.AccentGold);
            chrome.Painter.Rect(sb, plot.X + 2, Math.Max(plot.Y + 1, avgY - 10), 66, 9, chrome.TerminalBg * 0.85f);
        }
    }

    private void DrawRivalsPixels(SpriteBatch sb, OsChrome chrome, Rectangle content)
    {
        var left = new Rectangle(content.X, content.Y, 150, content.Height);
        var right = new Rectangle(left.Right + 4, content.Y, content.Width - left.Width - 4, content.Height);

        chrome.Sunken(sb, left, chrome.FieldBg);
        chrome.Painter.Rect(sb, left.X + 2, left.Y + 2, left.Width - 4, 11, chrome.Face);
        chrome.Painter.Rect(sb, left.X + 2, left.Y + 13, left.Width - 4, 1, chrome.Shadow);

        var all = _market.GetAllQuotes();
        const int visibleRows = 11;
        var rowY = left.Y + 14;
        for (var i = 0; i < visibleRows && i + _rivalsScroll < all.Count; i++)
        {
            var q = all[i + _rivalsScroll];
            var r = new Rectangle(left.X + 2, rowY + i * 14, left.Width - 9, 14);
            var selected = string.Equals(q.Def.Ticker, _selectedTicker, StringComparison.OrdinalIgnoreCase);
            var isRival = _market.Config.Stock(_selectedTicker)?.CompetitorTickers.Contains(q.Def.Ticker, StringComparer.OrdinalIgnoreCase) ?? false;
            var hover = _pointerActive && r.Contains(_mouse);

            if (selected)
                chrome.Painter.Rect(sb, r, chrome.TitleActiveLeft);
            else if (isRival)
                chrome.Painter.Rect(sb, r, Palette.Named("cream"));
            else if (hover)
                chrome.Painter.Rect(sb, r, Palette.Named("linen"));
            else if ((i & 1) == 1)
                chrome.Painter.Rect(sb, r, Palette.Named("paper"));

            chrome.DrawSectorIcon(sb, q.Def.SectorId, r.X + 3, r.Y + 3);
            if (isRival)
                chrome.Painter.Rect(sb, r.X + 1, r.Y + 1, 1, 12, chrome.AccentGold);
        }

        DrawMiniScrollbar(sb, chrome, new Rectangle(left.Right - 6, left.Y + 14, 4, left.Height - 16), _rivalsScroll, visibleRows, all.Count);

        // Header banner
        var header = new Rectangle(right.X, right.Y, right.Width, 24);
        chrome.Raised(sb, header, chrome.Face);

        // Dual-line normalized chart
        var chart = new Rectangle(right.X, right.Y + 26, right.Width, 74);
        chrome.Sunken(sb, chart, chrome.TerminalBg);
        var selfQuote = _market.GetQuote(_selectedTicker);
        var rivals = _market.GetCompetitors(_selectedTicker);
        if (selfQuote is not null && rivals.Count > 0)
            DrawDualRivalChart(sb, chrome, chart, selfQuote, rivals[0]);

        // Legend swatches inside chart top-left
        chrome.Painter.Rect(sb, chart.X + 6, chart.Y + 6, 7, 3, chrome.AccentCyan);
        chrome.Painter.Rect(sb, chart.X + 106, chart.Y + 6, 7, 3, chrome.AccentGold);

        // Trade feedback banner over chart if recent trade happened
        if (_bannerTimer > 0f && !string.IsNullOrWhiteSpace(_bannerMsg))
        {
            var banBg = _bannerIsError ? chrome.DownColor : chrome.UpColor;
            var banRect = new Rectangle(chart.X + 4, chart.Bottom - 16, 165, 12);
            chrome.Painter.Rect(sb, banRect, banBg);
            chrome.Painter.Outline(sb, banRect, chrome.AccentGold);
        }

        // Side-by-side comparison cards
        var cardsArea = new Rectangle(right.X, right.Y + 102, right.Width, right.Height - 102);
        var selfCard = new Rectangle(cardsArea.X, cardsArea.Y, 134, cardsArea.Height);
        chrome.Raised(sb, selfCard, chrome.FieldBg);
        chrome.Painter.Rect(sb, selfCard.X + 2, selfCard.Y + 2, selfCard.Width - 4, 2, chrome.AccentCyan);
        if (selfQuote is not null)
            chrome.DrawSectorIcon(sb, selfQuote.Def.SectorId, selfCard.X + 6, selfCard.Y + 8);

        var selfBuyBtn = new Rectangle(selfCard.X + 5, selfCard.Bottom - 19, 60, 14);
        var selfViewBtn = new Rectangle(selfBuyBtn.Right + 4, selfCard.Bottom - 19, 60, 14);
        var selfEst = _market.EstimateTrade(_getPlayerId(), _selectedTicker, true, 5, _getCash());
        chrome.ActionButton(sb, selfBuyBtn, _pointerActive && selfBuyBtn.Contains(_mouse) ? chrome.UpBright : chrome.UpColor, chrome.UpTint, Palette.Named("mossdark"), selfEst.CanExecute);
        chrome.Button(sb, selfViewBtn, _pointerActive && selfViewBtn.Contains(_mouse), false, true);

        var rivalCol = new Rectangle(selfCard.Right + 4, cardsArea.Y, cardsArea.Width - selfCard.Width - 4, cardsArea.Height);
        var count = Math.Min(2, rivals.Count);
        for (var i = 0; i < count; i++)
        {
            var rQuote = rivals[i];
            var card = count == 1
                ? rivalCol
                : new Rectangle(rivalCol.X, rivalCol.Y + i * ((rivalCol.Height - 3) / 2 + 3), rivalCol.Width, (rivalCol.Height - 3) / 2);
            chrome.Raised(sb, card, chrome.FieldBg);
            chrome.Painter.Rect(sb, card.X + 2, card.Y + 2, card.Width - 4, 2, chrome.AccentGold);
            chrome.DrawSectorIcon(sb, rQuote.Def.SectorId, card.X + 6, card.Y + 7);

            var buyBtn = new Rectangle(card.X + 5, card.Bottom - 17, 66, 13);
            var focusBtn = new Rectangle(buyBtn.Right + 4, card.Bottom - 17, 68, 13);
            var rEst = _market.EstimateTrade(_getPlayerId(), rQuote.Def.Ticker, true, 5, _getCash());
            chrome.ActionButton(sb, buyBtn, _pointerActive && buyBtn.Contains(_mouse) ? chrome.UpBright : chrome.UpColor, chrome.UpTint, Palette.Named("mossdark"), rEst.CanExecute);
            chrome.Button(sb, focusBtn, _pointerActive && focusBtn.Contains(_mouse), false, true);
        }
    }

    private void DrawDualRivalChart(SpriteBatch sb, OsChrome chrome, Rectangle box, StockQuote primary, StockQuote rival)
    {
        var plot = new Rectangle(box.X + 4, box.Y + 14, box.Width - 42, box.Height - 18);
        var aPts = BuildPctSeries(primary, 30);
        var bPts = BuildPctSeries(rival, 30);
        if (aPts.Count < 2 || bPts.Count < 2)
            return;

        var minV = Math.Min(aPts.Min(), bPts.Min());
        var maxV = Math.Max(aPts.Max(), bPts.Max());
        minV = Math.Min(minV, -2.0);
        maxV = Math.Max(maxV, 2.0);
        var pad = Math.Max(1.0, (maxV - minV) * 0.12);
        minV -= pad;
        maxV += pad;

        int MapY(double pct)
        {
            var t = (pct - minV) / Math.Max(0.01, maxV - minV);
            return plot.Bottom - 1 - (int)Math.Round(Math.Clamp(t, 0.0, 1.0) * (plot.Height - 2));
        }

        // Grid + 0% baseline
        chrome.Painter.Rect(sb, plot.Right + 2, plot.Y, 1, plot.Height, chrome.TerminalGrid);
        var zeroY = MapY(0.0);
        chrome.DrawDashedHLine(sb, plot.X, plot.Right, zeroY, chrome.Shadow, 2, 2);

        void PlotSeries(List<double> pts, Color col)
        {
            var n = pts.Count;
            for (var i = 0; i < n - 1; i++)
            {
                var x0 = plot.X + (int)Math.Round(i * (plot.Width - 2.0) / Math.Max(1, n - 1));
                var x1 = plot.X + (int)Math.Round((i + 1) * (plot.Width - 2.0) / Math.Max(1, n - 1));
                chrome.DrawLine(sb, x0, MapY(pts[i]), x1, MapY(pts[i + 1]), col);
            }
            var lx = plot.Right - 2;
            var ly = MapY(pts[^1]);
            chrome.Painter.Rect(sb, lx - 1, ly - 1, 3, 3, col);
        }

        PlotSeries(bPts, chrome.AccentGold);
        PlotSeries(aPts, chrome.AccentCyan);
    }

    private void DrawPortfolioPixels(SpriteBatch sb, OsChrome chrome, Rectangle content)
    {
        var kpiW = (content.Width - 9) / 4;
        for (var i = 0; i < 4; i++)
            chrome.Sunken(sb, new Rectangle(content.X + i * (kpiW + 3), content.Y, kpiW, 26), chrome.FieldBg);

        var table = new Rectangle(content.X, content.Y + 30, content.Width, 94);
        chrome.Sunken(sb, table, chrome.FieldBg);
        chrome.Painter.Rect(sb, table.X + 2, table.Y + 2, table.Width - 4, 12, chrome.Face);
        chrome.Painter.Rect(sb, table.X + 2, table.Y + 13, table.Width - 4, 1, chrome.Shadow);

        var holdings = _market.GetPortfolio(_getPlayerId()).Holdings
            .OrderByDescending(h => h.Shares * _market.GetPrice(h.Ticker))
            .ToList();
        const int visible = 4;
        var rowY = table.Y + 15;
        for (var i = 0; i < visible && i + _portfolioScroll < holdings.Count; i++)
        {
            var h = holdings[i + _portfolioScroll];
            var r = new Rectangle(table.X + 2, rowY + i * 19, table.Width - 10, 18);
            var sellBtn = new Rectangle(r.Right - 46, r.Y + 2, 44, 14);
            var hoverRow = _pointerActive && r.Contains(_mouse) && !sellBtn.Contains(_mouse);

            if (hoverRow)
                chrome.Painter.Rect(sb, r, Palette.Named("linen"));
            else if ((i & 1) == 1)
                chrome.Painter.Rect(sb, r, Palette.Named("paper"));

            var def = _market.Config.Stock(h.Ticker);
            if (def is not null)
                chrome.DrawSectorIcon(sb, def.SectorId, r.X + 4, r.Y + 5);

            // Visual profit/loss bar centered in middle-right
            var price = _market.GetPrice(h.Ticker);
            var pct = h.AvgCost > 0.01 ? (price - h.AvgCost) / h.AvgCost : 0.0;
            var barTrack = new Rectangle(r.X + 240, r.Y + 6, 48, 6);
            chrome.Painter.Rect(sb, barTrack, chrome.FacePressed);
            var midX = barTrack.X + barTrack.Width / 2;
            chrome.Painter.Rect(sb, midX, barTrack.Y, 1, barTrack.Height, chrome.Shadow);
            var mag = Math.Clamp((int)Math.Round(Math.Abs(pct) * 140.0), 2, barTrack.Width / 2 - 1);
            if (pct >= 0)
                chrome.Painter.Rect(sb, midX + 1, barTrack.Y + 1, mag, barTrack.Height - 2, chrome.UpBright);
            else
                chrome.Painter.Rect(sb, midX - mag, barTrack.Y + 1, mag, barTrack.Height - 2, chrome.DownBright);

            // One-click Sell All button
            var sellHover = _pointerActive && sellBtn.Contains(_mouse);
            chrome.ActionButton(sb, sellBtn, sellHover ? chrome.DownBright : chrome.DownColor, chrome.DownTint, Palette.Named("oxblood"), _market.IsOpen);
        }

        DrawMiniScrollbar(sb, chrome, new Rectangle(table.Right - 6, table.Y + 15, 4, table.Height - 17), _portfolioScroll, visible, holdings.Count);

        var tradesBox = new Rectangle(content.X, table.Bottom + 4, content.Width, content.Bottom - table.Bottom - 4);
        chrome.Sunken(sb, tradesBox, chrome.FieldBg);
        chrome.Painter.Rect(sb, tradesBox.X + 2, tradesBox.Y + 2, tradesBox.Width - 4, 11, chrome.Face);
    }

    private void DrawNewsPixels(SpriteBatch sb, OsChrome chrome, Rectangle content)
    {
        var filters = GetNewsFilterRects(content);
        string[] ids = { "all", "event", "macro", "company" };
        for (var i = 0; i < filters.Length; i++)
        {
            var active = string.Equals(_newsFilter, ids[i], StringComparison.OrdinalIgnoreCase);
            chrome.Button(sb, filters[i], _pointerActive && filters[i].Contains(_mouse), active, true, chrome.SoftHighlight);
        }

        var box = new Rectangle(content.X, content.Y + 17, content.Width, content.Height - 17);
        chrome.Sunken(sb, box, chrome.FieldBg);

        var items = FilteredNews();
        const int visible = 10;
        for (var i = 0; i < visible && i + _newsScroll < items.Count; i++)
        {
            var item = items[i + _newsScroll];
            var r = new Rectangle(box.X + 2, box.Y + 3 + i * 15, box.Width - 10, 15);
            if (_pointerActive && r.Contains(_mouse) && item.Ticker is not null)
                chrome.Painter.Rect(sb, r, Palette.Named("linen"));
            else if ((i & 1) == 1)
                chrome.Painter.Rect(sb, r, Palette.Named("paper"));

            var tagColor = item.Category == "ownership" ? Palette.Named("brassdark")
                : item.IsGameEvent ? chrome.DownColor
                : item.Category == "macro" ? chrome.TitleActiveLeft
                : item.Category == "earnings" || item.Category == "dividend" ? chrome.UpColor
                : item.Category == "rumour" ? Palette.Named("rust")
                : chrome.Shadow;
            chrome.Painter.Rect(sb, r.X + 38, r.Y + 2, 32, 10, tagColor);

            // Live ticker reaction pill on right
            if (item.Ticker is not null && _market.GetQuote(item.Ticker) is { } q)
            {
                var pill = new Rectangle(r.Right - 58, r.Y + 2, 54, 10);
                var pillCol = q.DayChangePct >= 0 ? chrome.UpColor : chrome.DownColor;
                chrome.Painter.Rect(sb, pill, pillCol);
            }
        }

        DrawMiniScrollbar(sb, chrome, new Rectangle(box.Right - 6, box.Y + 3, 4, box.Height - 6), _newsScroll, visible, items.Count);
    }

    private void DrawEconomyPixels(SpriteBatch sb, OsChrome chrome, Rectangle content)
    {
        var banner = new Rectangle(content.X, content.Y, content.Width, 18);
        chrome.Sunken(sb, banner, chrome.FieldBg);

        GetMoverCards(content, out var gainerCard, out var dropperCard);
        var leftColW = gainerCard.Width;
        var seasonCard = new Rectangle(content.X, dropperCard.Bottom + 5, leftColW, content.Bottom - dropperCard.Bottom - 5);
        var rightCol = new Rectangle(gainerCard.Right + 6, banner.Bottom + 4, content.Width - leftColW - 6, content.Height - 22);

        chrome.Raised(sb, gainerCard, _pointerActive && gainerCard.Contains(_mouse) ? chrome.FaceHover : chrome.FieldBg);
        chrome.Painter.Rect(sb, gainerCard.X + 2, gainerCard.Y + 2, 3, gainerCard.Height - 4, chrome.UpBright);

        chrome.Raised(sb, dropperCard, _pointerActive && dropperCard.Contains(_mouse) ? chrome.FaceHover : chrome.FieldBg);
        chrome.Painter.Rect(sb, dropperCard.X + 2, dropperCard.Y + 2, 3, dropperCard.Height - 4, chrome.DownBright);

        chrome.Sunken(sb, seasonCard, chrome.FieldBg);
        chrome.Painter.Rect(sb, seasonCard.X + 2, seasonCard.Y + 2, seasonCard.Width - 4, 11, chrome.Face);

        chrome.Sunken(sb, rightCol, chrome.FieldBg);
        chrome.Painter.Rect(sb, rightCol.X + 2, rightCol.Y + 2, rightCol.Width - 4, 12, chrome.Face);

        // Sector icons on mover cards
        var quotes = _market.GetAllQuotes();
        if (quotes.Count > 0)
        {
            var top = quotes.OrderByDescending(q => q.DayChangePct).First();
            var bot = quotes.OrderBy(q => q.DayChangePct).First();
            chrome.DrawSectorIcon(sb, top.Def.SectorId, gainerCard.X + 9, gainerCard.Y + 17);
            chrome.DrawSectorIcon(sb, bot.Def.SectorId, dropperCard.X + 9, dropperCard.Y + 17);
        }

        // Macro indicator rows with simple visual status badges
        for (var i = 0; i < _market.Config.Factors.Count; i++)
        {
            var row = new Rectangle(rightCol.X + 2, rightCol.Y + 15 + i * 27, rightCol.Width - 4, 26);
            if ((i & 1) == 1)
                chrome.Painter.Rect(sb, row, Palette.Named("paper"));

            var f = _market.Config.Factors[i];
            var (_, badgeCol, _) = DescribeFactorPlain(f, _market.GetFactor(f.Id));
            chrome.Painter.Rect(sb, row.Right - 58, row.Y + 3, 53, 10, badgeCol);
        }
    }

    // ------------------------------------------------------------------ draw text (screen-space TTF)

    public void DrawText(in UiText text, OsChrome chrome, Rectangle client)
    {
        string[] labels = { "Stocks", "Rivals", "My Shares", "News", "Town Pulse" };
        var tabRects = GetTabRects(client);
        for (var i = 0; i < tabRects.Length; i++)
        {
            var col = (int)_tab == i ? chrome.TitleActiveLeft : chrome.InkText;
            text.Draw(labels[i], tabRects[i].Center.X, tabRects[i].Y + 3, 5.1f, col, TextAlign.Center, shadow: false);
        }

        var statusRect = new Rectangle(client.X + 252, client.Y + 3, 36, 13);
        text.Draw(_market.IsOpen ? "OPEN" : "CLOSED", statusRect.Center.X, statusRect.Y + 3, 4.9f, chrome.Highlight, TextAlign.Center, shadow: false);

        var cash = _getCash();
        var stockVal = (int)Math.Round(_market.GetPortfolio(_getPlayerId()).MarketValue(_market.GetPrice));
        text.Draw($"Cash ${cash} · Shares ${stockVal}", client.Right - 6, client.Y + 6, 4.9f, chrome.InkText, TextAlign.Right, shadow: false);

        var content = GetContentRect(client);
        switch (_tab)
        {
            case StockAppTab.Market:
                DrawMarketText(in text, chrome, content);
                break;
            case StockAppTab.Rivals:
                DrawRivalsText(in text, chrome, content);
                break;
            case StockAppTab.Portfolio:
                DrawPortfolioText(in text, chrome, content);
                break;
            case StockAppTab.News:
                DrawNewsText(in text, chrome, content);
                break;
            case StockAppTab.Economy:
                DrawEconomyText(in text, chrome, content);
                break;
        }

        // Bottom ticker
        var tickerRect = GetTickerRect(client);
        var latest = CurrentTickerItem();
        var tag = latest is { IsGameEvent: true } ? "TOWN" : "WIRE";
        text.Draw(tag, tickerRect.X + 17, tickerRect.Y + 3.5f, 4.7f, chrome.AccentGold, TextAlign.Center, shadow: false);
        var line = latest is not null
            ? $"[Day {latest.Day}] {latest.HeadlineEn}"
            : $"{_market.Config.Exchange.NameEn} · Open Mon-Fri {_market.Config.Exchange.OpenHour:00}:00-{_market.Config.Exchange.CloseHour:00}:00";
        text.Draw(Truncate(line, 76), tickerRect.X + 36, tickerRect.Y + 3.5f, 5.0f, Palette.Named("cream"), shadow: false);
    }

    private void DrawMarketText(in UiText text, OsChrome chrome, Rectangle content)
    {
        var left = new Rectangle(content.X, content.Y, 190, content.Height);
        var right = new Rectangle(left.Right + 4, content.Y, content.Width - left.Width - 4, content.Height);

        var filterRects = GetFilterRects(left);
        for (var i = 0; i < filterRects.Length; i++)
        {
            var active = string.Equals(_filter, CompanyFilters[i].Id, StringComparison.OrdinalIgnoreCase);
            text.Draw(CompanyFilters[i].Label, filterRects[i].Center.X, filterRects[i].Y + 2.5f, 4.7f, active ? chrome.TitleActiveLeft : chrome.InkText, TextAlign.Center, shadow: false);
        }

        var listBox = new Rectangle(left.X, left.Y + 15, left.Width, left.Height - 15);
        var portfolio = _market.GetPortfolio(_getPlayerId());
        var filtered = FilteredQuotes();
        if (filtered.Count == 0)
        {
            text.Draw("No shares owned yet.", listBox.Center.X, listBox.Y + 46, 5.2f, chrome.MutedText, TextAlign.Center, shadow: false);
        }
        else
        {
            const int visibleRows = 9;
            var rowY = listBox.Y + 3;
            for (var i = 0; i < visibleRows && i + _listScroll < filtered.Count; i++)
            {
                var q = filtered[i + _listScroll];
                var selected = string.Equals(q.Def.Ticker, _selectedTicker, StringComparison.OrdinalIgnoreCase);
                var y = rowY + i * 17;
                var nameCol = selected ? chrome.Highlight : chrome.InkText;
                var subCol = selected ? Palette.Named("cream") : chrome.MutedText;
                var chgCol = selected
                    ? (q.DayChangePct >= 0 ? Palette.Named("neongreen") : chrome.DownTint)
                    : (q.DayChangePct >= 0 ? chrome.UpColor : chrome.DownColor);
                var own = portfolio.SharesOf(q.Def.Ticker);
                var isBoss = _market.IsMajorityOwner(_getPlayerId(), q.Def.Ticker);

                text.Draw(ShortCompanyName(q.Def.Ticker), listBox.X + 15, y + 2, 5.1f, nameCol, shadow: false);
                var sub = isBoss
                    ? $"{q.Def.Ticker} · OWNER {_market.OwnershipPct(_getPlayerId(), q.Def.Ticker):0}%"
                    : own > 0 ? $"{q.Def.Ticker} · own {own}" : q.Def.Ticker;
                text.Draw(sub, listBox.X + 15, y + 9.5f, 4.2f, isBoss ? chrome.AccentGold : (own > 0 && selected ? chrome.AccentGold : subCol), shadow: false);

                text.Draw($"${q.Price:0.00}", listBox.X + 178, y + 2, 5.0f, nameCol, TextAlign.Right, shadow: false);
                var sign = q.DayChangePct >= 0 ? "+" : "-";
                text.Draw($"{sign}{Math.Abs(q.DayChangePct):0.0}%", listBox.X + 178, y + 9.5f, 4.3f, chgCol, TextAlign.Right, shadow: false);
            }
        }

        // Right panel: selected company
        if (_market.GetQuote(_selectedTicker) is not { } quote)
            return;

        text.Draw(quote.Def.NameEn, right.X + 16, right.Y + 3.5f, 6.2f, chrome.TitleActiveLeft, shadow: false);
        var headerIsOwner = _market.IsMajorityOwner(_getPlayerId(), quote.Def.Ticker);
        var (moodText, _) = headerIsOwner ? ("OWNER", Palette.Named("brassdark")) : MoodBadge(quote);
        text.Draw(moodText, right.X + 171, right.Y + 5.5f, 4.4f, headerIsOwner ? chrome.AccentGold : chrome.Highlight, TextAlign.Center, shadow: false);

        var pCol = quote.DayChangePct >= 0 ? chrome.UpColor : chrome.DownColor;
        text.Draw($"${quote.Price:0.00}", right.Right - 5, right.Y + 3, 6.8f, chrome.InkText, TextAlign.Right, shadow: false);
        var pSign = quote.DayChangePct >= 0 ? "+" : "-";
        text.Draw($"{pSign}{Math.Abs(quote.DayChangePct):0.0}% today", right.Right - 5, right.Y + 15, 4.7f, pCol, TextAlign.Right, shadow: false);

        text.Draw(WhatMovesItHint(quote.Def), right.X + 5, right.Y + 16.5f, 4.5f, chrome.MutedText, shadow: false);

        // Chart controls
        string[] rangeLabels = { "Today", "10D", "30D", "60D" };
        var rangeRects = GetChartRangeRects(right);
        for (var i = 0; i < rangeRects.Length; i++)
            text.Draw(rangeLabels[i], rangeRects[i].Center.X, rangeRects[i].Y + 3, 4.7f, (int)_chartRange == i ? chrome.TitleActiveLeft : chrome.InkText, TextAlign.Center, shadow: false);

        GetChartModeRects(right, out var rivalsJumpBtn, out var lineBtn, out var candleBtn);
        text.Draw("Rivals", rivalsJumpBtn.Center.X, rivalsJumpBtn.Y + 3, 4.7f, chrome.TitleActiveLeft, TextAlign.Center, shadow: false);
        text.Draw("Line", lineBtn.Center.X, lineBtn.Y + 3, 4.7f, !_candleMode ? chrome.TitleActiveLeft : chrome.InkText, TextAlign.Center, shadow: false);
        text.Draw("Candles", candleBtn.Center.X, candleBtn.Y + 3, 4.7f, _candleMode ? chrome.TitleActiveLeft : chrome.InkText, TextAlign.Center, shadow: false);

        // Chart labels + "Your buy" gold line tag + trade feedback banner
        var chartRect = GetChartRect(right);
        var candles = GetChartCandles(quote);
        var holding = portfolio.GetHolding(quote.Def.Ticker);
        if (candles.Count > 0)
        {
            ComputeMinMax(candles, holding?.AvgCost, out var minP, out var maxP);
            var midP = (minP + maxP) * 0.5;
            var lx = chartRect.Right - 4;
            text.Draw($"${maxP:0.0}", lx, chartRect.Y + 3, 4.5f, Palette.Named("fog"), TextAlign.Right, shadow: false);
            text.Draw($"${midP:0.0}", lx, chartRect.Y + chartRect.Height / 2 - 3, 4.5f, Palette.Named("fog"), TextAlign.Right, shadow: false);
            text.Draw($"${minP:0.0}", lx, chartRect.Bottom - 10, 4.5f, Palette.Named("fog"), TextAlign.Right, shadow: false);

            if (holding is not null && holding.AvgCost >= minP && holding.AvgCost <= maxP)
            {
                var plotTop = chartRect.Y + 4;
                var plotH = chartRect.Height - 8;
                var t = (holding.AvgCost - minP) / Math.Max(0.0001, maxP - minP);
                var avgY = plotTop + plotH - 1 - (int)Math.Round(Math.Clamp(t, 0.0, 1.0) * (plotH - 2));
                var labelY = Math.Max(plotTop + 1, avgY - 9);
                text.Draw($"Your buy ${holding.AvgCost:0.00}", chartRect.X + 7, labelY, 4.4f, chrome.AccentGold, shadow: false);
            }
        }
        else
        {
            text.Draw("Waiting for morning bell (09:00)...", chartRect.Center.X - 18, chartRect.Center.Y - 3, 5.0f, Palette.Named("fog"), TextAlign.Center, shadow: false);
        }

        if (_bannerTimer > 0f && !string.IsNullOrWhiteSpace(_bannerMsg))
            text.Draw(_bannerMsg, chartRect.X + 9, chartRect.Y + 6.5f, 4.8f, chrome.Highlight, shadow: false);

        // One-click Trade Bar
        var ticket = GetTicketRect(right);
        GetTradeButtons(ticket, out var qtyRects, out var maxBtn, out var ctrlBtn, out var buyExecBtn, out var sellExecBtn);

        text.Draw("Qty:", ticket.X + 6, ticket.Y + 6, 4.8f, chrome.InkText, shadow: false);
        for (var i = 0; i < qtyRects.Length; i++)
            text.Draw(QtyPresets[i].ToString(), qtyRects[i].Center.X, qtyRects[i].Y + 2.5f, 4.7f, _orderQty == QtyPresets[i] ? chrome.TitleActiveLeft : chrome.InkText, TextAlign.Center, shadow: false);
        text.Draw("Max", maxBtn.Center.X, maxBtn.Y + 2.5f, 4.6f, chrome.InkText, TextAlign.Center, shadow: false);

        var pid = _getPlayerId();
        var isMajority = _market.IsMajorityOwner(pid, _selectedTicker);
        text.Draw(isMajority ? "Office" : "To 51%", ctrlBtn.Center.X, ctrlBtn.Y + 2.5f, 4.6f,
            isMajority ? chrome.Highlight : chrome.TitleActiveLeft, TextAlign.Center, shadow: false);

        var owned = holding?.Shares ?? 0;
        var buyEst = _market.EstimateTrade(pid, _selectedTicker, true, _orderQty, _getCash());
        var sellQty = owned > 0 ? Math.Min(_orderQty, owned) : _orderQty;
        var sellEst = _market.EstimateTrade(pid, _selectedTicker, false, sellQty, _getCash());

        // BUY button text
        var buyMain = $"BUY {_orderQty}  (-${buyEst.TotalCostOrProceeds})";
        text.Draw(buyMain, buyExecBtn.Center.X, buyExecBtn.Y + 4, 5.2f, buyEst.CanExecute ? chrome.Highlight : chrome.MutedText, TextAlign.Center, shadow: false);

        // SELL button text
        var sellMain = owned > 0
            ? $"SELL {sellQty}  (+${sellEst.TotalCostOrProceeds})"
            : "SELL (Own 0)";
        text.Draw(sellMain, sellExecBtn.Center.X, sellExecBtn.Y + 4, 5.2f, sellEst.CanExecute ? chrome.Highlight : chrome.MutedText, TextAlign.Center, shadow: false);

        // Helpful bottom status line (stake + control threshold / P&L / float)
        var footerY = buyExecBtn.Bottom + 3f;
        var maj = _market.MajorityThreshold(_selectedTicker);
        var stakePct = _market.OwnershipPct(pid, _selectedTicker);
        if (!_market.IsOpen)
        {
            text.Draw($"Closed (Mon-Fri {_market.Config.Exchange.OpenHour:00}:00) · Stake {owned}/{maj} ({stakePct:0.0}%)", ticket.X + 6, footerY, 4.5f, chrome.DownColor, shadow: false);
        }
        else if (isMajority)
        {
            var pnl = holding is not null ? holding.Shares * (quote.Price - holding.AvgCost) : 0;
            var pnlStr = pnl >= 0 ? $"+${pnl:0}" : $"-${Math.Abs(pnl):0}";
            text.Draw($"OWNER ({stakePct:0.1}%) · {pnlStr} · Float {_market.AvailableFloat(_selectedTicker)}", ticket.X + 6, footerY, 4.6f, Palette.Named("brassdark"), shadow: false);
        }
        else if (!buyEst.CanExecute && !string.IsNullOrWhiteSpace(buyEst.ReasonEn))
        {
            text.Draw($"{buyEst.ReasonEn} · Stake {owned}/{maj} ({stakePct:0.0}%)", ticket.X + 6, footerY, 4.5f, chrome.DownColor, shadow: false);
        }
        else
        {
            var note = $"Stake {owned}/{maj} ({stakePct:0.1}%) · Float {_market.AvailableFloat(_selectedTicker)} · Fee ${buyEst.Fee}";
            text.Draw(note, ticket.X + 6, footerY, 4.5f, chrome.MutedText, shadow: false);
        }
    }

    private void DrawRivalsText(in UiText text, OsChrome chrome, Rectangle content)
    {
        var left = new Rectangle(content.X, content.Y, 150, content.Height);
        var right = new Rectangle(left.Right + 4, content.Y, content.Width - left.Width - 4, content.Height);

        text.Draw("PICK A BUSINESS", left.X + 5, left.Y + 3.5f, 4.6f, chrome.MutedText, shadow: false);
        var all = _market.GetAllQuotes();
        const int visibleRows = 11;
        var rowY = left.Y + 14;
        for (var i = 0; i < visibleRows && i + _rivalsScroll < all.Count; i++)
        {
            var q = all[i + _rivalsScroll];
            var selected = string.Equals(q.Def.Ticker, _selectedTicker, StringComparison.OrdinalIgnoreCase);
            var y = rowY + i * 14 + 3.5f;
            var nameCol = selected ? chrome.Highlight : chrome.InkText;
            var chgCol = selected
                ? (q.DayChangePct >= 0 ? Palette.Named("neongreen") : chrome.DownTint)
                : (q.DayChangePct >= 0 ? chrome.UpColor : chrome.DownColor);
            var sign = q.DayChangePct >= 0 ? "+" : "-";
            text.Draw(Truncate(ShortCompanyName(q.Def.Ticker), 18), left.X + 14, y, 4.7f, nameCol, shadow: false);
            text.Draw($"{sign}{Math.Abs(q.DayChangePct):0.0}%", left.Right - 9, y, 4.5f, chgCol, TextAlign.Right, shadow: false);
        }

        var selfQuote = _market.GetQuote(_selectedTicker);
        var rivals = _market.GetCompetitors(_selectedTicker);
        if (selfQuote is null)
            return;

        // Header
        var rivalHeadline = rivals.Count > 0
            ? $"{selfQuote.Def.DisplayShortName}  vs  {string.Join(" & ", rivals.Select(r => r.Def.DisplayShortName))}"
            : selfQuote.Def.NameEn;
        text.Draw(Truncate(rivalHeadline, 52), right.X + 6, right.Y + 3, 5.7f, chrome.TitleActiveLeft, shadow: false);
        var why = !string.IsNullOrWhiteSpace(selfQuote.Def.RivalryNoteEn)
            ? selfQuote.Def.RivalryNoteEn
            : "When trouble hits one business, customers move to its rivals.";
        text.Draw(Truncate(why, 86), right.X + 6, right.Y + 13.5f, 4.4f, chrome.MutedText, shadow: false);

        // Dual chart legend + axis labels
        var chart = new Rectangle(right.X, right.Y + 26, right.Width, 74);
        text.Draw(Truncate(selfQuote.Def.DisplayShortName, 16), chart.X + 16, chart.Y + 4, 4.6f, chrome.AccentCyan, shadow: false);
        if (rivals.Count > 0)
        {
            text.Draw(Truncate(rivals[0].Def.DisplayShortName, 18), chart.X + 116, chart.Y + 4, 4.6f, chrome.AccentGold, shadow: false);
            var aPts = BuildPctSeries(selfQuote, 30);
            var bPts = BuildPctSeries(rivals[0], 30);
            if (aPts.Count >= 2 && bPts.Count >= 2)
            {
                var minV = Math.Min(Math.Min(aPts.Min(), bPts.Min()), -2.0);
                var maxV = Math.Max(Math.Max(aPts.Max(), bPts.Max()), 2.0);
                var pad = Math.Max(1.0, (maxV - minV) * 0.12);
                minV -= pad;
                maxV += pad;
                var lx = chart.Right - 4;
                text.Draw($"+{maxV:0}%", lx, chart.Y + 14, 4.4f, Palette.Named("fog"), TextAlign.Right, shadow: false);
                text.Draw("0%", lx, chart.Y + 14 + (chart.Height - 24) / 2, 4.4f, Palette.Named("fog"), TextAlign.Right, shadow: false);
                text.Draw($"{minV:0}%", lx, chart.Bottom - 9, 4.4f, Palette.Named("fog"), TextAlign.Right, shadow: false);
            }
        }

        if (_bannerTimer > 0f && !string.IsNullOrWhiteSpace(_bannerMsg))
            text.Draw(_bannerMsg, chart.X + 8, chart.Bottom - 13.5f, 4.6f, chrome.Highlight, shadow: false);

        // Side-by-side comparison cards
        var portfolio = _market.GetPortfolio(_getPlayerId());
        var cardsArea = new Rectangle(right.X, right.Y + 102, right.Width, right.Height - 102);
        var selfCard = new Rectangle(cardsArea.X, cardsArea.Y, 134, cardsArea.Height);
        var selfSign = selfQuote.DayChangePct >= 0 ? "+" : "-";
        var selfOwn = portfolio.SharesOf(selfQuote.Def.Ticker);

        text.Draw(Truncate(selfQuote.Def.DisplayShortName, 18), selfCard.X + 16, selfCard.Y + 7.5f, 5.2f, chrome.TitleActiveLeft, shadow: false);
        text.Draw($"${selfQuote.Price:0.00}", selfCard.X + 7, selfCard.Y + 21, 6.4f, chrome.InkText, shadow: false);
        text.Draw($"{selfSign}{Math.Abs(selfQuote.DayChangePct):0.0}% today", selfCard.Right - 6, selfCard.Y + 23, 4.7f, selfQuote.DayChangePct >= 0 ? chrome.UpColor : chrome.DownColor, TextAlign.Right, shadow: false);
        text.Draw(selfOwn > 0 ? $"You own {selfOwn} shares" : "You own 0 shares", selfCard.X + 7, selfCard.Y + 37, 4.6f, chrome.MutedText, shadow: false);
        text.Draw(selfQuote.Def.InTown ? "In Rîbniţa / Visit in world" : "Regional company", selfCard.X + 7, selfCard.Y + 46, 4.4f, chrome.MutedText, shadow: false);

        var selfBuyBtn = new Rectangle(selfCard.X + 5, selfCard.Bottom - 19, 60, 14);
        var selfViewBtn = new Rectangle(selfBuyBtn.Right + 4, selfCard.Bottom - 19, 60, 14);
        var selfEst = _market.EstimateTrade(_getPlayerId(), _selectedTicker, true, 5, _getCash());
        text.Draw("Buy 5", selfBuyBtn.Center.X, selfBuyBtn.Y + 3, 4.8f, selfEst.CanExecute ? chrome.Highlight : chrome.MutedText, TextAlign.Center, shadow: false);
        text.Draw("Chart", selfViewBtn.Center.X, selfViewBtn.Y + 3, 4.8f, chrome.InkText, TextAlign.Center, shadow: false);

        var rivalCol = new Rectangle(selfCard.Right + 4, cardsArea.Y, cardsArea.Width - selfCard.Width - 4, cardsArea.Height);
        var count = Math.Min(2, rivals.Count);
        for (var i = 0; i < count; i++)
        {
            var rq = rivals[i];
            var card = count == 1
                ? rivalCol
                : new Rectangle(rivalCol.X, rivalCol.Y + i * ((rivalCol.Height - 3) / 2 + 3), rivalCol.Width, (rivalCol.Height - 3) / 2);
            var rSign = rq.DayChangePct >= 0 ? "+" : "-";
            var rOwn = portfolio.SharesOf(rq.Def.Ticker);

            text.Draw($"RIVAL: {Truncate(rq.Def.DisplayShortName, 17)}", card.X + 16, card.Y + 6.5f, 4.9f, Palette.Named("brassdark"), shadow: false);
            text.Draw($"${rq.Price:0.00}  ({rSign}{Math.Abs(rq.DayChangePct):0.0}%)", card.Right - 6, count == 1 ? card.Y + 21 : card.Y + 15.5f, 4.9f, rq.DayChangePct >= 0 ? chrome.UpColor : chrome.DownColor, TextAlign.Right, shadow: false);
            if (count == 1)
            {
                text.Draw(rOwn > 0 ? $"You own {rOwn} shares" : "Gains if rival takes a hit", card.X + 7, card.Y + 22, 4.7f, chrome.MutedText, shadow: false);
                text.Draw(Truncate(rq.Def.AboutEn, 44), card.X + 7, card.Y + 34, 4.4f, chrome.MutedText, shadow: false);
                text.Draw(rq.Def.InTown ? "In-world venue" : "Regional rival", card.X + 7, card.Y + 44, 4.4f, chrome.MutedText, shadow: false);
            }
            else
            {
                text.Draw(rOwn > 0 ? $"Own {rOwn}" : rq.Def.Ticker, card.X + 7, card.Y + 15.5f, 4.4f, chrome.MutedText, shadow: false);
            }

            var buyBtn = new Rectangle(card.X + 5, card.Bottom - 17, 66, 13);
            var focusBtn = new Rectangle(buyBtn.Right + 4, card.Bottom - 17, 68, 13);
            var rEst = _market.EstimateTrade(_getPlayerId(), rq.Def.Ticker, true, 5, _getCash());
            text.Draw("Buy 5 Rival", buyBtn.Center.X, buyBtn.Y + 2.5f, 4.6f, rEst.CanExecute ? chrome.Highlight : chrome.MutedText, TextAlign.Center, shadow: false);
            text.Draw("Focus", focusBtn.Center.X, focusBtn.Y + 2.5f, 4.6f, chrome.InkText, TextAlign.Center, shadow: false);
        }
    }

    private void DrawPortfolioText(in UiText text, OsChrome chrome, Rectangle content)
    {
        var p = _market.GetPortfolio(_getPlayerId());
        var cash = _getCash();
        var mv = p.MarketValue(_market.GetPrice);
        var uPnl = p.UnrealisedPnL(_market.GetPrice);
        var totalProfit = uPnl + p.RealisedPnL + p.DividendsReceived;
        var netWorth = cash + mv;

        var kpiW = (content.Width - 9) / 4;
        DrawKpi(in text, chrome, new Rectangle(content.X, content.Y, kpiW, 26), "Cash on Hand", $"${cash}", chrome.InkText);
        DrawKpi(in text, chrome, new Rectangle(content.X + (kpiW + 3), content.Y, kpiW, 26), "In Stocks", $"${mv:0.00}", chrome.TitleActiveLeft);
        DrawKpi(in text, chrome, new Rectangle(content.X + 2 * (kpiW + 3), content.Y, kpiW, 26), "Total Profit", FormatSignedMoney(totalProfit, "0.00"), totalProfit >= 0 ? chrome.UpColor : chrome.DownColor);
        DrawKpi(in text, chrome, new Rectangle(content.X + 3 * (kpiW + 3), content.Y, kpiW, 26), "Net Worth", $"${netWorth:0.00}", chrome.TitleActiveLeft);

        var table = new Rectangle(content.X, content.Y + 30, content.Width, 94);
        var hy = table.Y + 4;
        text.Draw("COMPANY", table.X + 6, hy, 4.7f, chrome.MutedText, shadow: false);
        text.Draw("SHARES", table.X + 148, hy, 4.7f, chrome.MutedText, TextAlign.Right, shadow: false);
        text.Draw("PAID -> NOW", table.X + 228, hy, 4.7f, chrome.MutedText, TextAlign.Right, shadow: false);
        text.Draw("GAIN / LOSS", table.X + 346, hy, 4.7f, chrome.MutedText, TextAlign.Right, shadow: false);
        text.Draw("ACTION", table.X + 414, hy, 4.7f, chrome.MutedText, TextAlign.Center, shadow: false);

        var holdings = p.Holdings.OrderByDescending(h => h.Shares * _market.GetPrice(h.Ticker)).ToList();
        if (holdings.Count == 0)
        {
            text.Draw("You don't own any shares yet. Pick a company on the Stocks tab to get started!", table.Center.X, table.Y + 46, 5.3f, chrome.MutedText, TextAlign.Center, shadow: false);
        }
        else
        {
            const int visible = 4;
            for (var i = 0; i < visible && i + _portfolioScroll < holdings.Count; i++)
            {
                var h = holdings[i + _portfolioScroll];
                var price = _market.GetPrice(h.Ticker);
                var val = h.Shares * price;
                var pnl = val - h.TotalCost;
                var y = table.Y + 18 + i * 19;

                var isBoss = _market.IsMajorityOwner(_getPlayerId(), h.Ticker);
                var pct = _market.OwnershipPct(_getPlayerId(), h.Ticker);
                text.Draw(ShortCompanyName(h.Ticker), table.X + 16, y, 5.2f, isBoss ? Palette.Named("brassdark") : chrome.TitleActiveLeft, shadow: false);
                text.Draw(isBoss ? $"{h.Shares} ({pct:0}% ★)" : $"{h.Shares} ({pct:0}%)", table.X + 148, y, 4.7f, isBoss ? Palette.Named("brassdark") : chrome.InkText, TextAlign.Right, shadow: false);
                text.Draw($"${h.AvgCost:0.0} -> ${price:0.0}", table.X + 228, y, 4.9f, chrome.InkText, TextAlign.Right, shadow: false);
                text.Draw(FormatSignedMoney(pnl, "0.0"), table.X + 346, y, 5.1f, pnl >= 0 ? chrome.UpColor : chrome.DownColor, TextAlign.Right, shadow: false);

                var sellBtn = new Rectangle(table.X + table.Width - 54, table.Y + 17 + i * 19, 44, 14);
                text.Draw("Sell All", sellBtn.Center.X, sellBtn.Y + 3, 4.6f, _market.IsOpen ? chrome.Highlight : chrome.MutedText, TextAlign.Center, shadow: false);
            }
        }

        // Recent orders & dividends
        var tradesBox = new Rectangle(content.X, table.Bottom + 4, content.Width, content.Bottom - table.Bottom - 4);
        text.Draw("RECENT ACTIVITY", tradesBox.X + 6, tradesBox.Y + 3.5f, 4.7f, chrome.MutedText, shadow: false);
        text.Draw($"Cashed out: {FormatSignedMoney(p.RealisedPnL, "0.00")}  ·  Dividends: +${p.DividendsReceived:0.00}", tradesBox.Right - 8, tradesBox.Y + 3.5f, 4.7f, chrome.UpColor, TextAlign.Right, shadow: false);

        var recent = p.Trades.Reverse().Take(3).ToList();
        if (recent.Count == 0)
        {
            text.Draw("Your recent buys and sells will show up here.", tradesBox.X + 6, tradesBox.Y + 20, 5.0f, chrome.MutedText, shadow: false);
        }
        else
        {
            for (var i = 0; i < recent.Count; i++)
            {
                var t = recent[i];
                var y = tradesBox.Y + 15 + i * 11;
                var verb = t.IsBuy ? "Bought" : "Sold";
                var col = t.IsBuy ? chrome.UpColor : chrome.DownColor;
                text.Draw($"Day {t.Day} {FormatClock(t.Hour)}", tradesBox.X + 6, y, 4.6f, chrome.MutedText, shadow: false);
                text.Draw(verb, tradesBox.X + 58, y, 4.8f, col, shadow: false);
                text.Draw($"{t.Shares} {ShortCompanyName(t.Ticker)} at ${t.FillPrice:0.00}", tradesBox.X + 94, y, 4.8f, chrome.InkText, shadow: false);
                if (!t.IsBuy)
                    text.Draw(FormatSignedMoney(t.RealisedPnL, "0.00"), tradesBox.Right - 8, y, 4.8f, t.RealisedPnL >= 0 ? chrome.UpColor : chrome.DownColor, TextAlign.Right, shadow: false);
            }
        }
    }

    private void DrawNewsText(in UiText text, OsChrome chrome, Rectangle content)
    {
        var filters = GetNewsFilterRects(content);
        string[] labels = { "All News", "In Rîbniţa", "Region", "Companies" };
        string[] ids = { "all", "event", "macro", "company" };
        for (var i = 0; i < filters.Length; i++)
        {
            var active = string.Equals(_newsFilter, ids[i], StringComparison.OrdinalIgnoreCase);
            text.Draw(labels[i], filters[i].Center.X, filters[i].Y + 3, 4.9f, active ? chrome.TitleActiveLeft : chrome.InkText, TextAlign.Center, shadow: false);
        }

        var box = new Rectangle(content.X, content.Y + 17, content.Width, content.Height - 17);
        var items = FilteredNews();
        if (items.Count == 0)
        {
            text.Draw("Quiet day on the wire. Check back after town events or news.", box.Center.X, box.Y + 40, 5.2f, chrome.MutedText, TextAlign.Center, shadow: false);
            return;
        }

        const int visible = 10;
        for (var i = 0; i < visible && i + _newsScroll < items.Count; i++)
        {
            var item = items[i + _newsScroll];
            var y = box.Y + 6 + i * 15;
            text.Draw($"D{item.Day} {FormatClock(item.Hour)}", box.X + 5, y, 4.5f, chrome.MutedText, shadow: false);
            var tag = item.Category == "ownership" ? "BOARD"
                : item.IsGameEvent ? "TOWN"
                : item.Category == "macro" ? "REGION"
                : item.Category == "earnings" ? "PROFIT"
                : item.Category == "dividend" ? "PAYOUT"
                : item.Category == "rumour" ? "RUMOUR"
                : "NEWS";
            text.Draw(tag, box.X + 56, y, 4.4f, chrome.Highlight, TextAlign.Center, shadow: false);
            text.Draw(Truncate(item.HeadlineEn, 64), box.X + 76, y, 5.0f, chrome.InkText, shadow: false);

            if (item.Ticker is not null && _market.GetQuote(item.Ticker) is { } q)
            {
                var sign = q.DayChangePct >= 0 ? "+" : "-";
                var pillCenterX = box.Right - 39;
                text.Draw($"{item.Ticker} {sign}{Math.Abs(q.DayChangePct):0.0}%", pillCenterX, y, 4.4f, chrome.Highlight, TextAlign.Center, shadow: false);
            }
        }
    }

    private void DrawEconomyText(in UiText text, OsChrome chrome, Rectangle content)
    {
        var banner = new Rectangle(content.X, content.Y, content.Width, 18);
        var season = MarketEngine.SeasonName(_market.CurrentSeason);
        var wd = MarketEngine.WeekdayName(_market.Weekday);
        var moodWord = _market.MarketMood > 0.25 ? "Upbeat"
            : _market.MarketMood < -0.25 ? "Nervous"
            : "Calm & Steady";
        text.Draw($"{season}  ·  {wd}, Day {_market.CurrentDay} ({FormatClock(_market.CurrentHour)})  ·  Overall Mood: {moodWord}", banner.X + 7, banner.Y + 5, 5.2f, chrome.InkText, shadow: false);

        GetMoverCards(content, out var gainerCard, out var dropperCard);
        var leftColW = gainerCard.Width;
        var seasonCard = new Rectangle(content.X, dropperCard.Bottom + 5, leftColW, content.Bottom - dropperCard.Bottom - 5);
        var rightCol = new Rectangle(gainerCard.Right + 6, banner.Bottom + 4, content.Width - leftColW - 6, content.Height - 22);

        var quotes = _market.GetAllQuotes();
        if (quotes.Count > 0)
        {
            var top = quotes.OrderByDescending(q => q.DayChangePct).First();
            var bot = quotes.OrderBy(q => q.DayChangePct).First();

            text.Draw("BIGGEST GAINER TODAY  (click to view)", gainerCard.X + 9, gainerCard.Y + 4, 4.4f, chrome.UpColor, shadow: false);
            text.Draw(ShortCompanyName(top.Def.Ticker), gainerCard.X + 20, gainerCard.Y + 17, 5.6f, chrome.InkText, shadow: false);
            text.Draw($"${top.Price:0.00}  +{Math.Max(0, top.DayChangePct):0.0}%", gainerCard.Right - 6, gainerCard.Y + 17, 5.4f, chrome.UpColor, TextAlign.Right, shadow: false);

            text.Draw("BIGGEST DROP TODAY  (click to view)", dropperCard.X + 9, dropperCard.Y + 4, 4.4f, chrome.DownColor, shadow: false);
            text.Draw(ShortCompanyName(bot.Def.Ticker), dropperCard.X + 20, dropperCard.Y + 17, 5.6f, chrome.InkText, shadow: false);
            text.Draw($"${bot.Price:0.00}  {bot.DayChangePct:0.0}%", dropperCard.Right - 6, dropperCard.Y + 17, 5.4f, chrome.DownColor, TextAlign.Right, shadow: false);
        }

        // Season tip box
        text.Draw($"{season.ToUpperInvariant()} OUTLOOK", seasonCard.X + 6, seasonCard.Y + 3.5f, 4.6f, chrome.TitleActiveLeft, shadow: false);
        var lines = SeasonOutlookLines(_market.CurrentSeason);
        for (var i = 0; i < lines.Length; i++)
            text.Draw(lines[i], seasonCard.X + 6, seasonCard.Y + 17 + i * 11, 4.7f, chrome.InkText, shadow: false);

        // Right column: plain-English regional pulse
        text.Draw("WHAT IS MOVING REGIONAL PRICES", rightCol.X + 6, rightCol.Y + 4, 4.8f, chrome.TitleActiveLeft, shadow: false);
        for (var i = 0; i < _market.Config.Factors.Count; i++)
        {
            var f = _market.Config.Factors[i];
            var (statusLabel, _, effectHint) = DescribeFactorPlain(f, _market.GetFactor(f.Id));
            var y = rightCol.Y + 18 + i * 27;
            text.Draw(PlainFactorTitle(f.Id), rightCol.X + 7, y, 5.2f, chrome.InkText, shadow: false);
            text.Draw(statusLabel, rightCol.Right - 34, y + 1, 4.5f, chrome.Highlight, TextAlign.Center, shadow: false);
            text.Draw(effectHint, rightCol.X + 7, y + 11, 4.5f, chrome.MutedText, shadow: false);
        }
    }

    // ------------------------------------------------------------------ friendly text helpers

    private string ShortCompanyName(string ticker) =>
        _market.Config.Stock(ticker)?.DisplayShortName ?? ticker;

    private static string WhatMovesItHint(StockDef def) =>
        !string.IsNullOrWhiteSpace(def.RivalryNoteEn) ? def.RivalryNoteEn : def.AboutEn;

    private static (string Label, Color Bg) MoodBadge(StockQuote q)
    {
        if (q.Def.InTown)
            return ("IN TOWN", Palette.Named("amber"));
        if (q.DayChangePct >= 2.0)
            return ("CLIMBING", Palette.Named("emerald"));
        if (q.DayChangePct <= -2.0)
            return ("SLIDING", Palette.Named("crimson"));
        if (q.VolMultiplier >= 1.5 || q.Def.DailyVol >= 0.032)
            return ("BUMPY", Palette.Named("rust"));
        return ("STEADY", Palette.Named("river"));
    }

    private static string PlainFactorTitle(string factorId) => factorId.ToLowerInvariant() switch
    {
        "gas_energy" => "Power & Gas Bills",
        "fx_rate" => "Local Currency",
        "inflation" => "Everyday Prices",
        "base_rate" => "Bank Interest Rate",
        "customs" => "Border & Customs",
        _ => factorId
    };

    private static (string Label, Color Bg, string Hint) DescribeFactorPlain(FactorDef f, double val)
    {
        var diff = val - f.Mean;
        return f.Id.ToLowerInvariant() switch
        {
            "gas_energy" when diff > 3.0 => ("High", Palette.Named("crimson"), "Costs more to run steel mills; helps power plants."),
            "gas_energy" when diff < -3.0 => ("Cheap", Palette.Named("emerald"), "Cheaper electricity boosts steel & textile profits."),
            "gas_energy" => ("Normal", Palette.Named("river"), "Power and gas costs are near their usual level."),

            "fx_rate" when diff > 2.5 => ("Weak Ruble", Palette.Named("amber"), "Helps exporters (steel, brandy, textiles)."),
            "fx_rate" when diff < -2.5 => ("Strong", Palette.Named("teal"), "Helps local shops & banks; tighter for exporters."),
            "fx_rate" => ("Steady", Palette.Named("river"), "Exchange rate is calm for regional trade."),

            "inflation" when diff > 0.8 => ($"Rising {val:0.0}%", Palette.Named("rust"), "Prices climbing; bank may raise interest rates."),
            "inflation" when diff < -0.8 => ($"Cool {val:0.0}%", Palette.Named("emerald"), "Mild inflation supports banks & local shops."),
            "inflation" => ($"Calm {val:0.0}%", Palette.Named("river"), "Everyday prices moving at a normal pace."),

            "base_rate" when diff > 0.4 => ($"Tight {val:0.0}%", Palette.Named("amber"), "Higher loan rates help banks, slow factories."),
            "base_rate" when diff < -0.4 => ($"Low {val:0.0}%", Palette.Named("emerald"), "Cheaper credit helps industry and shops grow."),
            "base_rate" => ($"{val:0.00}%", Palette.Named("navy"), "Central bank meets every two weeks to review."),

            "customs" when diff > 3.0 => ("Slow", Palette.Named("crimson"), "Border delays hurt rail, steel, brandy & textiles."),
            "customs" when diff < -3.0 => ("Smooth", Palette.Named("emerald"), "Fast border clearance boosts rail & exporters."),
            _ => ("Normal", Palette.Named("river"), "Cross-border freight moving on schedule.")
        };
    }

    private static string[] SeasonOutlookLines(MarketSeason season) => season switch
    {
        MarketSeason.Spring => new[]
        {
            "Building & farm planting start up.",
            "Watch cement, steel, and grain.",
            "Energy bills begin to ease."
        },
        MarketSeason.Summer => new[]
        {
            "Peak construction & tourist traffic.",
            "Local shops, rail, and mills stay busy.",
            "Dry spells can rattle farm stocks."
        },
        MarketSeason.Autumn => new[]
        {
            "Harvest report moves grain & brandy.",
            "Freight trains run heavy cargo.",
            "Heating demand begins climbing."
        },
        _ => new[]
        {
            "Cold weather lifts power & gas.",
            "Outdoor construction slows down.",
            "Higher utility bills squeeze steel."
        }
    };

    // ------------------------------------------------------------------ layout & math helpers

    private static Rectangle[] GetTabRects(Rectangle client)
    {
        var y = client.Y + 2;
        return new[]
        {
            new Rectangle(client.X + 3, y, 42, 15),
            new Rectangle(client.X + 47, y, 42, 15),
            new Rectangle(client.X + 91, y, 54, 15),
            new Rectangle(client.X + 147, y, 38, 15),
            new Rectangle(client.X + 187, y, 58, 15)
        };
    }

    private static Rectangle GetContentRect(Rectangle client) =>
        new(client.X + 3, client.Y + 20, client.Width - 6, client.Height - 38);

    private static Rectangle GetTickerRect(Rectangle client) =>
        new(client.X + 3, client.Bottom - 16, client.Width - 6, 14);

    private static Rectangle[] GetFilterRects(Rectangle left)
    {
        var rects = new Rectangle[CompanyFilters.Length];
        var w = (left.Width - (CompanyFilters.Length - 1) * 2) / CompanyFilters.Length;
        for (var i = 0; i < rects.Length; i++)
            rects[i] = new Rectangle(left.X + i * (w + 2), left.Y, w, 13);
        return rects;
    }

    private static Rectangle[] GetChartRangeRects(Rectangle right)
    {
        var y = right.Y + 30;
        return new[]
        {
            new Rectangle(right.X, y, 32, 13),
            new Rectangle(right.X + 34, y, 25, 13),
            new Rectangle(right.X + 61, y, 25, 13),
            new Rectangle(right.X + 88, y, 25, 13)
        };
    }

    private static void GetChartModeRects(Rectangle right, out Rectangle rivalsJumpBtn, out Rectangle lineBtn, out Rectangle candleBtn)
    {
        var y = right.Y + 30;
        candleBtn = new Rectangle(right.Right - 42, y, 42, 13);
        lineBtn = new Rectangle(candleBtn.X - 30, y, 28, 13);
        rivalsJumpBtn = new Rectangle(lineBtn.X - 38, y, 36, 13);
    }

    private static Rectangle GetChartRect(Rectangle right) =>
        new(right.X, right.Y + 45, right.Width, 76);

    private static Rectangle GetTicketRect(Rectangle right) =>
        new(right.X, right.Y + 123, right.Width, right.Height - 123);

    private static void GetTradeButtons(
        Rectangle ticket,
        out Rectangle[] qtyRects,
        out Rectangle maxBtn,
        out Rectangle ctrlBtn,
        out Rectangle buyExecBtn,
        out Rectangle sellExecBtn)
    {
        var r1Y = ticket.Y + 3;
        qtyRects = new Rectangle[QtyPresets.Length];
        var qx = ticket.X + 26;
        for (var i = 0; i < QtyPresets.Length; i++)
        {
            qtyRects[i] = new Rectangle(qx, r1Y, 27, 13);
            qx += 29;
        }
        maxBtn = new Rectangle(qx, r1Y, 32, 13);
        ctrlBtn = new Rectangle(maxBtn.Right + 3, r1Y, ticket.Right - (maxBtn.Right + 3) - 5, 13);

        var btnY = ticket.Y + 25;
        var halfW = (ticket.Width - 15) / 2;
        buyExecBtn = new Rectangle(ticket.X + 5, btnY, halfW, 17);
        sellExecBtn = new Rectangle(buyExecBtn.Right + 5, btnY, halfW, 17);
    }

    private static Rectangle[] GetNewsFilterRects(Rectangle content)
    {
        var y = content.Y;
        return new[]
        {
            new Rectangle(content.X, y, 58, 14),
            new Rectangle(content.X + 61, y, 64, 14),
            new Rectangle(content.X + 128, y, 54, 14),
            new Rectangle(content.X + 185, y, 66, 14)
        };
    }

    private static void GetMoverCards(Rectangle content, out Rectangle gainerCard, out Rectangle dropperCard)
    {
        var topY = content.Y + 22;
        const int w = 182;
        gainerCard = new Rectangle(content.X, topY, w, 34);
        dropperCard = new Rectangle(content.X, gainerCard.Bottom + 5, w, 34);
    }

    private IReadOnlyList<StockQuote> FilteredQuotes()
    {
        var all = _market.GetAllQuotes();
        var portfolio = _market.GetPortfolio(_getPlayerId());
        return _filter switch
        {
            "local" => all.Where(q => q.Def.InTown).ToList(),
            "heavy" => all.Where(q => q.Def.SectorId is "steel" or "energy" or "logistics" or "textiles").ToList(),
            "food" => all.Where(q => q.Def.SectorId is "agriculture" or "spirits" or "commerce").ToList(),
            "owned" => all.Where(q => portfolio.SharesOf(q.Def.Ticker) > 0).ToList(),
            _ => all
        };
    }

    private IReadOnlyList<MarketNewsItem> FilteredNews()
    {
        var all = _market.News.Reverse();
        return _newsFilter switch
        {
            "event" => all.Where(n => n.IsGameEvent).ToList(),
            "macro" => all.Where(n => n.Category is "macro" or "regional").ToList(),
            "company" => all.Where(n => n.Category is "earnings" or "dividend" or "rumour").ToList(),
            _ => all.ToList()
        };
    }

    private List<double> BuildPctSeries(StockQuote quote, int days)
    {
        var candles = quote.DailyCandles;
        var raw = new List<double>(days + 1);
        var start = Math.Max(0, candles.Count - days);
        for (var i = start; i < candles.Count; i++)
            raw.Add(candles[i].Close);
        raw.Add(quote.Price);
        if (raw.Count == 0)
            return raw;
        var basePrice = Math.Max(0.01, raw[0]);
        var pcts = new List<double>(raw.Count);
        foreach (var p in raw)
            pcts.Add((p - basePrice) / basePrice * 100.0);
        return pcts;
    }

    private List<PriceCandle> GetChartCandles(StockQuote quote)
    {
        if (_chartRange == ChartRange.Intraday)
            return quote.IntradayCandles.ToList();

        var list = quote.DailyCandles.ToList();
        if (quote.DayVolume > 0 || list.Count == 0)
        {
            list.Add(new PriceCandle(
                _market.CurrentDay,
                _market.CurrentHour,
                quote.DayOpen,
                Math.Max(quote.DayHigh, quote.Price),
                Math.Min(quote.DayLow, quote.Price),
                quote.Price,
                quote.DayVolume));
        }

        var take = _chartRange switch
        {
            ChartRange.Days10 => 10,
            ChartRange.Days30 => 30,
            _ => 60
        };
        return list.Count > take ? list.GetRange(list.Count - take, take) : list;
    }

    private int ComputeMaxBuyShares()
    {
        var cash = _getCash();
        var q = _market.GetQuote(_selectedTicker);
        if (q is null || q.Ask <= 0)
            return 1;
        var avail = _market.AvailableFloat(_selectedTicker);
        var approx = (int)Math.Floor((cash - _market.Config.Exchange.MinFee) / (q.Ask * (1.0 + _market.Config.Exchange.FeeRate)));
        var upper = avail > 0 ? Math.Min(approx, avail) : 1;
        for (var n = Math.Max(1, upper); n >= 1; n--)
        {
            if (_market.EstimateTrade(_getPlayerId(), _selectedTicker, true, n, cash).CanExecute)
                return n;
        }
        return 1;
    }

    private MarketNewsItem? CurrentTickerItem()
    {
        var news = _market.News;
        if (news.Count == 0)
            return null;
        var count = Math.Min(6, news.Count);
        var idx = ((int)(_animClock / 6.0f)) % count;
        return news[news.Count - 1 - idx];
    }

    private static void ComputeMinMax(IReadOnlyList<PriceCandle> candles, double? includePrice, out double minP, out double maxP)
    {
        minP = double.MaxValue;
        maxP = double.MinValue;
        foreach (var c in candles)
        {
            if (c.Low < minP) minP = c.Low;
            if (c.High > maxP) maxP = c.High;
        }
        if (includePrice is { } extra)
        {
            if (extra < minP) minP = extra;
            if (extra > maxP) maxP = extra;
        }
        var pad = Math.Max(0.25, (maxP - minP) * 0.10);
        minP = Math.Max(0.1, minP - pad);
        maxP += pad;
    }

    private static void DrawKpi(in UiText text, OsChrome chrome, Rectangle box, string label, string value, Color valueColor)
    {
        text.Draw(label, box.X + 6, box.Y + 4, 4.6f, chrome.MutedText, shadow: false);
        text.Draw(value, box.X + 6, box.Y + 13, 6.1f, valueColor, shadow: false);
    }

    private static void DrawMiniScrollbar(SpriteBatch sb, OsChrome chrome, Rectangle track, int scroll, int visible, int total)
    {
        chrome.Painter.Rect(sb, track, chrome.FacePressed);
        if (total <= visible)
            return;
        var thumbH = Math.Max(12, track.Height * visible / total);
        var maxOffset = Math.Max(1, total - visible);
        var thumbY = track.Y + (track.Height - thumbH) * scroll / maxOffset;
        chrome.Raised(sb, new Rectangle(track.X, thumbY, track.Width, thumbH), chrome.Face);
    }

    private static string FormatClock(float hour)
    {
        var h = (int)MathF.Floor(hour);
        var m = (int)MathF.Floor((hour - h) * 60f);
        return $"{h:00}:{m:00}";
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..(max - 1)] + "…";

    private static string FormatSignedMoney(double amount, string fmt)
    {
        var sign = amount < 0 ? "-" : "+";
        return $"{sign}${Math.Abs(amount).ToString(fmt)}";
    }
}
