using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Business;
using OpenSandbox2D.Ui.Business;
using OpenSandbox2D.Core;
using OpenSandbox2D.Market;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Desktop;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Full-screen early-2000s desktop OS scene opened by interacting with any in-game computer.
/// Communicates with Game1 strictly through <see cref="EventBus"/> (<see cref="CloseComputerRequest"/>).
/// Supports multiple windowed apps via <see cref="IDesktopApp"/>.
/// </summary>
public sealed class DesktopScene : IScene
{
    private const int TaskbarHeight = 18;
    private const int IconW = 46;
    private const int IconH = 34;

    private readonly EventBus _events;
    private readonly MarketEngine _market;
    private readonly OsChrome _chrome;
    private readonly ISfxSink? _sfx;
    private readonly int _playerId;
    private readonly string _terminalName;
    private readonly List<DesktopWindow> _windows = new();

    private bool _startMenuOpen;
    private Point _mouse;
    private bool _pointerActive;

    public string Name => "Desktop";
    public StockMarketApp StockApp { get; }
    public OwnerApp? BusinessApp { get; }

    public DesktopScene(
        EventBus events,
        MarketEngine market,
        UiPainter painter,
        int playerId,
        string terminalName,
        Func<int> getPlayerId,
        Func<int> getCash,
        Func<string, bool, int, TradeResult> executeTrade,
        Func<bool> isLanGuest,
        ISfxSink? sfx = null,
        bool openStocksOnStart = true,
        BusinessEngine? business = null,
        Func<string, BusinessActionKind, string?, int, BusinessActionResult>? executeBusinessAction = null,
        string? focusBusinessTicker = null,
        Func<string, string, BusinessActionResult>? startBusinessJob = null,
        Func<bool>? businessJobsRun = null)
    {
        _events = events;
        _market = market;
        _chrome = new OsChrome(painter);
        _sfx = sfx;
        _playerId = playerId;
        _terminalName = string.IsNullOrWhiteSpace(terminalName) ? "Workstation" : terminalName;

        Action<string>? onManage = business is not null
            ? ticker =>
            {
                BusinessApp?.FocusTicker(ticker);
                OpenApp("business");
            }
            : null;

        StockApp = new StockMarketApp(market, getPlayerId, getCash, executeTrade, sfx, onManage);
        var openBizOnStart = business is not null && !string.IsNullOrWhiteSpace(focusBusinessTicker);
        RegisterApp(StockApp, open: openStocksOnStart && !openBizOnStart);

        if (business is not null && executeBusinessAction is not null)
        {
            BusinessApp = new OwnerApp(
                business,
                market,
                getPlayerId,
                getCash,
                executeBusinessAction,
                startBusinessJob ?? ((_, _) => new BusinessActionResult(false, "Jobs aren't available here.")),
                businessJobsRun ?? (() => false),
                onJumpToStock: ticker =>
                {
                    StockApp.SelectTicker(ticker);
                    StockApp.SelectTab(StockAppTab.Market);
                    OpenApp("stocks");
                },
                sfx: sfx);
            if (!string.IsNullOrWhiteSpace(focusBusinessTicker))
                BusinessApp.FocusTicker(focusBusinessTicker);
            RegisterApp(BusinessApp, open: openBizOnStart);
        }

        RegisterApp(new SystemNotesApp(market, _terminalName, isLanGuest), open: false);
    }

    public void RegisterApp(IDesktopApp app, bool open = false)
    {
        var w = new DesktopWindow(app) { IsOpen = open, IsMinimized = false };
        _windows.Add(w);
        if (open)
            app.OnOpen();
    }

    public void OpenApp(string appId)
    {
        var idx = _windows.FindIndex(w => string.Equals(w.App.Id, appId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            return;
        var win = _windows[idx];
        win.IsOpen = true;
        win.IsMinimized = false;
        BringToFront(idx);
        win.App.OnOpen();
    }

    public void CloseAllWindows()
    {
        foreach (var w in _windows)
        {
            w.IsOpen = false;
            w.IsMinimized = false;
        }
        _startMenuOpen = false;
    }

    public void Enter() { }

    public void Exit() => _startMenuOpen = false;

    public void Update(GameTime gameTime, in FrameInput input)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        var intent = input.LocalPlayer;
        _pointerActive = intent.PointerActive;
        _mouse = new Point((int)MathF.Round(intent.PointerX), (int)MathF.Round(intent.PointerY));
        var click = intent.Click && _pointerActive;

        if (TopFullScreenApp() is { } full)
        {
            full.App.Update(in intent, FullScreenRect, dt);
            var app = (IFullScreenDesktopApp)full.App;
            if (app.WantsLogOff)
            {
                app.WantsLogOff = false;
                full.IsOpen = false;
                _events.Publish(new CloseComputerRequest(_playerId));
            }
            else if (app.WantsClose)
            {
                app.WantsClose = false;
                full.IsOpen = false;
                _sfx?.Play(WorldSfx.UiClose);
            }
            return;
        }

        // Escape: close Start menu -> close top window -> exit desktop
        if (intent.Cancel)
        {
            if (_startMenuOpen)
            {
                _startMenuOpen = false;
                _sfx?.Play(WorldSfx.UiClose);
                return;
            }

            var top = TopVisibleWindowIndex();
            if (top >= 0)
            {
                _windows[top].IsOpen = false;
                _sfx?.Play(WorldSfx.UiClose);
                return;
            }

            _sfx?.Play(WorldSfx.UiClose);
            _events.Publish(new CloseComputerRequest(_playerId));
            return;
        }

        // Start menu clicks
        if (_startMenuOpen)
        {
            var menuRect = GetStartMenuRect();
            if (click)
            {
                if (menuRect.Contains(_mouse))
                {
                    var y = menuRect.Y + 4;
                    for (var i = 0; i < _windows.Count; i++)
                    {
                        var itemRect = new Rectangle(menuRect.X + 18, y, menuRect.Width - 22, 16);
                        if (itemRect.Contains(_mouse))
                        {
                            _startMenuOpen = false;
                            OpenApp(_windows[i].App.Id);
                            _sfx?.Play(WorldSfx.UiClick);
                            return;
                        }
                        y += 17;
                    }

                    var shutRect = new Rectangle(menuRect.X + 18, menuRect.Bottom - 20, menuRect.Width - 22, 16);
                    if (shutRect.Contains(_mouse))
                    {
                        _startMenuOpen = false;
                        _sfx?.Play(WorldSfx.UiClose);
                        _events.Publish(new CloseComputerRequest(_playerId));
                        return;
                    }
                    return;
                }
                else
                {
                    _startMenuOpen = false;
                }
            }
        }

        // Taskbar clicks
        var taskbar = new Rectangle(0, Game1.VirtualHeight - TaskbarHeight, Game1.VirtualWidth, TaskbarHeight);
        var startBtn = new Rectangle(3, taskbar.Y + 2, 42, 14);
        var logOffBtn = new Rectangle(Game1.VirtualWidth - 46, taskbar.Y + 2, 43, 14);

        if (click && startBtn.Contains(_mouse))
        {
            _startMenuOpen = !_startMenuOpen;
            _sfx?.Play(WorldSfx.UiClick);
            return;
        }

        if (click && logOffBtn.Contains(_mouse))
        {
            _sfx?.Play(WorldSfx.UiClose);
            _events.Publish(new CloseComputerRequest(_playerId));
            return;
        }

        // Open-window buttons on taskbar
        var bx = startBtn.Right + 4;
        for (var i = 0; i < _windows.Count; i++)
        {
            var w = _windows[i];
            if (!w.IsOpen)
                continue;
            var btn = new Rectangle(bx, taskbar.Y + 2, 74, 14);
            bx += 77;
            if (click && btn.Contains(_mouse))
            {
                if (w.IsMinimized || i != TopVisibleWindowIndex())
                {
                    w.IsMinimized = false;
                    BringToFront(i);
                }
                else
                {
                    w.IsMinimized = true;
                }
                _sfx?.Play(WorldSfx.UiClick);
                return;
            }
        }

        // Window interactions (top-most first)
        for (var i = _windows.Count - 1; i >= 0; i--)
        {
            var w = _windows[i];
            if (!w.IsOpen || w.IsMinimized)
                continue;

            var bounds = w.Bounds;
            var titleBar = new Rectangle(bounds.X + 3, bounds.Y + 3, bounds.Width - 6, 13);
            var closeBtn = new Rectangle(titleBar.Right - 11, titleBar.Y + 2, 9, 9);
            var minBtn = new Rectangle(closeBtn.X - 11, titleBar.Y + 2, 9, 9);
            var client = new Rectangle(bounds.X + 3, titleBar.Bottom + 2, bounds.Width - 6, bounds.Bottom - titleBar.Bottom - 5);

            if (click && bounds.Contains(_mouse))
            {
                if (i != _windows.Count - 1)
                    BringToFront(i);

                if (closeBtn.Contains(_mouse))
                {
                    w.IsOpen = false;
                    _sfx?.Play(WorldSfx.UiClose);
                    return;
                }
                if (minBtn.Contains(_mouse))
                {
                    w.IsMinimized = true;
                    _sfx?.Play(WorldSfx.UiClick);
                    return;
                }
            }

            if (i == TopVisibleWindowIndex())
            {
                w.App.Update(in intent, client, dt);
                if (click && bounds.Contains(_mouse))
                    return;
            }
        }

        // Desktop icons (only if click wasn't absorbed by a window)
        for (var i = 0; i < _windows.Count; i++)
        {
            var iconRect = GetDesktopIconRect(i);
            if (click && iconRect.Contains(_mouse))
            {
                OpenApp(_windows[i].App.Id);
                _sfx?.Play(WorldSfx.UiOpen);
                return;
            }
        }
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        if (TopFullScreenApp() is { } fullApp)
        {
            fullApp.App.DrawPixels(spriteBatch, _chrome, FullScreenRect);
            return;
        }

        // Classic teal early-2000s wallpaper
        var full = new Rectangle(0, 0, Game1.VirtualWidth, Game1.VirtualHeight - TaskbarHeight);
        _chrome.Painter.Rect(spriteBatch, full, _chrome.Wallpaper);
        // Subtle workstation grid lines in top-right corner
        for (var x = 16; x < Game1.VirtualWidth; x += 32)
            _chrome.Painter.Rect(spriteBatch, x, 0, 1, full.Height, _chrome.WallpaperGrid * 0.25f);
        for (var y = 16; y < full.Height; y += 32)
            _chrome.Painter.Rect(spriteBatch, 0, y, Game1.VirtualWidth, 1, _chrome.WallpaperGrid * 0.25f);

        // Desktop icons
        for (var i = 0; i < _windows.Count; i++)
        {
            var r = GetDesktopIconRect(i);
            var hovered = _pointerActive && r.Contains(_mouse) && !IsCoveredByWindow(_mouse);
            if (hovered)
            {
                _chrome.Painter.Rect(spriteBatch, r, _chrome.TitleActiveLeft * 0.55f);
                _chrome.Painter.Outline(spriteBatch, r, _chrome.SoftHighlight * 0.8f);
            }

            _chrome.DrawAppIcon(spriteBatch, _windows[i].App.IconKind, r.X + (r.Width - 16) / 2, r.Y + 3);
        }

        // Open windows (back to front)
        var topIdx = TopVisibleWindowIndex();
        for (var i = 0; i < _windows.Count; i++)
        {
            var w = _windows[i];
            if (!w.IsOpen || w.IsMinimized)
                continue;

            var active = i == topIdx;
            _chrome.WindowFrame(spriteBatch, w.Bounds, active, out _, out var minBtn, out var closeBtn, out var client);
            _chrome.WindowControls(
                spriteBatch,
                minBtn,
                active && _pointerActive && minBtn.Contains(_mouse),
                closeBtn,
                active && _pointerActive && closeBtn.Contains(_mouse));
            w.App.DrawPixels(spriteBatch, _chrome, client);
        }

        // Taskbar
        var taskbar = new Rectangle(0, Game1.VirtualHeight - TaskbarHeight, Game1.VirtualWidth, TaskbarHeight);
        _chrome.Raised(spriteBatch, taskbar, _chrome.Face);

        var startBtn = new Rectangle(3, taskbar.Y + 2, 42, 14);
        _chrome.Button(spriteBatch, startBtn, _pointerActive && startBtn.Contains(_mouse), _startMenuOpen);
        _chrome.DrawStartEmblem(spriteBatch, startBtn.X + 4, startBtn.Y + 3);

        var bx = startBtn.Right + 4;
        for (var i = 0; i < _windows.Count; i++)
        {
            var w = _windows[i];
            if (!w.IsOpen)
                continue;
            var btn = new Rectangle(bx, taskbar.Y + 2, 74, 14);
            var active = !w.IsMinimized && i == topIdx;
            _chrome.Button(spriteBatch, btn, _pointerActive && btn.Contains(_mouse), active, true, _chrome.SoftHighlight);
            bx += 77;
        }

        var logOffBtn = new Rectangle(Game1.VirtualWidth - 46, taskbar.Y + 2, 43, 14);
        _chrome.Button(spriteBatch, logOffBtn, _pointerActive && logOffBtn.Contains(_mouse), false);

        var clockTray = new Rectangle(logOffBtn.X - 88, taskbar.Y + 2, 84, 14);
        _chrome.Sunken(spriteBatch, clockTray, _chrome.Face);

        // Start menu popup
        if (_startMenuOpen)
        {
            var menu = GetStartMenuRect();
            _chrome.Painter.Rect(spriteBatch, new Rectangle(menu.X + 2, menu.Y + 2, menu.Width, menu.Height), Palette.Black * 0.4f);
            _chrome.Raised(spriteBatch, menu, _chrome.Face);
            // Left vertical navy sidebar stripe (classic Win98/2000 Start menu)
            _chrome.Painter.Rect(spriteBatch, menu.X + 2, menu.Y + 2, 14, menu.Height - 4, _chrome.TitleActiveLeft);

            var y = menu.Y + 4;
            for (var i = 0; i < _windows.Count; i++)
            {
                var itemRect = new Rectangle(menu.X + 18, y, menu.Width - 22, 16);
                if (_pointerActive && itemRect.Contains(_mouse))
                    _chrome.Painter.Rect(spriteBatch, itemRect, _chrome.TitleActiveLeft);
                y += 17;
            }

            _chrome.Painter.Rect(spriteBatch, menu.X + 18, menu.Bottom - 23, menu.Width - 22, 1, _chrome.Shadow);
            var shutRect = new Rectangle(menu.X + 18, menu.Bottom - 20, menu.Width - 22, 16);
            if (_pointerActive && shutRect.Contains(_mouse))
                _chrome.Painter.Rect(spriteBatch, shutRect, _chrome.DownColor);
        }
    }

    public void DrawText(in UiText text)
    {
        if (TopFullScreenApp() is { } full)
        {
            full.App.DrawText(in text, _chrome, FullScreenRect);
            return;
        }

        // Subtle workstation watermark on desktop (only when top-right isn't covered by an open window)
        if (!IsCoveredByWindow(new Point(Game1.VirtualWidth - 40, 10)))
            text.Draw($"DNIESTER OS 2000 · {_terminalName}", Game1.VirtualWidth - 8, 6, 4.8f, Palette.Named("foam") * 0.75f, TextAlign.Right, shadow: true);

        // Desktop icon labels (skip any icon covered by an open window)
        for (var i = 0; i < _windows.Count; i++)
        {
            var r = GetDesktopIconRect(i);
            if (!IsCoveredByWindow(new Point(r.Center.X, r.Y + 24)))
                text.Draw(_windows[i].App.ShortLabelEn, r.Center.X, r.Y + 22, 5.0f, _chrome.Highlight, TextAlign.Center, shadow: true);
        }

        // Windows text (back to front)
        var topIdx = TopVisibleWindowIndex();
        for (var i = 0; i < _windows.Count; i++)
        {
            var w = _windows[i];
            if (!w.IsOpen || w.IsMinimized)
                continue;

            var b = w.Bounds;
            var titleBar = new Rectangle(b.X + 3, b.Y + 3, b.Width - 6, 13);
            var client = new Rectangle(b.X + 3, titleBar.Bottom + 2, b.Width - 6, b.Bottom - titleBar.Bottom - 5);
            var titleCol = i == topIdx ? _chrome.Highlight : Palette.Named("paper");
            text.Draw(w.App.TitleEn, titleBar.X + 4, titleBar.Y + 3, 5.5f, titleCol, shadow: false);
            w.App.DrawText(in text, _chrome, client);
        }

        // Taskbar labels
        var taskbarY = Game1.VirtualHeight - TaskbarHeight;
        text.Draw("Start", 17, taskbarY + 5, 5.3f, _chrome.InkText, shadow: false);

        var bx = 49;
        for (var i = 0; i < _windows.Count; i++)
        {
            var w = _windows[i];
            if (!w.IsOpen)
                continue;
            var col = !w.IsMinimized && i == topIdx ? _chrome.TitleActiveLeft : _chrome.InkText;
            text.Draw(w.App.ShortLabelEn, bx + 5, taskbarY + 5, 5.1f, col, shadow: false);
            bx += 77;
        }

        var wd = MarketEngine.WeekdayName(_market.Weekday);
        var h = (int)MathF.Floor(_market.CurrentHour);
        var m = (int)MathF.Floor((_market.CurrentHour - h) * 60f);
        var clockStr = $"{wd} D{_market.CurrentDay}  {h:00}:{m:00}";
        text.Draw(clockStr, Game1.VirtualWidth - 52, taskbarY + 5, 4.9f, _chrome.InkText, TextAlign.Right, shadow: false);
        text.Draw("Log Off", Game1.VirtualWidth - 24, taskbarY + 5, 5.0f, _chrome.InkText, TextAlign.Center, shadow: false);

        // Start menu labels
        if (_startMenuOpen)
        {
            var menu = GetStartMenuRect();
            var y = menu.Y + 4;
            for (var i = 0; i < _windows.Count; i++)
            {
                var itemRect = new Rectangle(menu.X + 18, y, menu.Width - 22, 16);
                var hover = _pointerActive && itemRect.Contains(_mouse);
                text.Draw(_windows[i].App.TitleEn, itemRect.X + 4, itemRect.Y + 4, 5.0f, hover ? _chrome.Highlight : _chrome.InkText, shadow: false);
                y += 17;
            }

            var shutRect = new Rectangle(menu.X + 18, menu.Bottom - 20, menu.Width - 22, 16);
            var shutHover = _pointerActive && shutRect.Contains(_mouse);
            text.Draw("Shut Down...", shutRect.X + 4, shutRect.Y + 4, 5.0f, shutHover ? _chrome.Highlight : _chrome.InkText, shadow: false);
        }
    }

    // ------------------------------------------------------------------ helpers

    private static Rectangle FullScreenRect => new(0, 0, Game1.VirtualWidth, Game1.VirtualHeight);

    /// <summary>The top window, when it is a full-screen app.</summary>
    private DesktopWindow? TopFullScreenApp()
    {
        var top = TopVisibleWindowIndex();
        return top >= 0 && _windows[top].App is IFullScreenDesktopApp ? _windows[top] : null;
    }

    private static Rectangle GetDesktopIconRect(int index) =>
        new(10, 12 + index * (IconH + 8), IconW, IconH);

    private Rectangle GetStartMenuRect()
    {
        var h = 30 + _windows.Count * 17;
        return new Rectangle(3, Game1.VirtualHeight - TaskbarHeight - h - 1, 148, h);
    }

    private int TopVisibleWindowIndex()
    {
        for (var i = _windows.Count - 1; i >= 0; i--)
            if (_windows[i].IsOpen && !_windows[i].IsMinimized)
                return i;
        return -1;
    }

    private bool IsCoveredByWindow(Point pt)
    {
        foreach (var w in _windows)
            if (w.IsOpen && !w.IsMinimized && w.Bounds.Contains(pt))
                return true;
        return false;
    }

    private void BringToFront(int index)
    {
        if (index < 0 || index >= _windows.Count - 1)
            return;
        var win = _windows[index];
        _windows.RemoveAt(index);
        _windows.Add(win);
    }
}
