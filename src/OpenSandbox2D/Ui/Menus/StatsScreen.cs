using OpenSandbox2D.Rendering;
using OpenSandbox2D.Stats;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>
/// Pause menu → Stats: category buttons down the left, the chosen category's stats on a paper card.
/// Hover and click a category; the wheel scrolls a long page. Labels and formats come from content/data/stats.json.
/// </summary>
public sealed class StatsScreen : IMenuScreen
{
    private const int W = 360, H = 226;
    private const int RowH = 13;
    private const int CatW = 82, CatH = 17, CatPitch = 19;

    private readonly Rectangle _win = MenuArt.Centered(W, H);
    private readonly FrontEnd _fe;
    private readonly ButtonSet _cats = new();
    private readonly ButtonSet _back = new();
    private IReadOnlyList<StatPage> _pages;
    private int _page;
    private int _scroll;

    public StatsScreen(FrontEnd fe)
    {
        _fe = fe;
        _pages = StatSheet.Build(fe.Host.StatsView);
        var x = _win.X + 10;
        var y0 = _win.Y + 24;
        _cats.Set(_pages.Select(p => new MenuButton(p.CategoryId, p.TitleEn)),
            _pages.Select((_, i) => new Rectangle(x, y0 + i * CatPitch, CatW, CatH)));
        _back.Set(new[] { new MenuButton("back", "Back") },
            new[] { new Rectangle(x, _win.Bottom - 26, CatW, CatH) });
    }

    public bool Dims => true;

    private Rectangle Card => new(_win.X + CatW + 22, _win.Y + 24, W - CatW - 34, H - 36);

    private Rectangle RowsArea
    {
        get
        {
            var c = Card;
            return new Rectangle(c.X + 6, c.Y + 24, c.Width - 12, c.Height - 30);
        }
    }

    private int VisibleRows => RowsArea.Height / RowH;

    private StatPage? Current => _page >= 0 && _page < _pages.Count ? _pages[_page] : null;

    public void Update(in UiInput ui, FrontEnd fe)
    {
        // Back answers the pointer only; Enter and the arrows belong to the category list.
        var pointer = ui with { NavX = 0, NavY = 0, Confirm = false };
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)) || _back.Update(in pointer) == "back")
        {
            fe.Pop();
            return;
        }

        // Values move while a LAN game keeps running under the menu.
        _pages = StatSheet.Build(fe.Host.StatsView);

        if (_cats.Update(in ui) is { } id)
        {
            var i = _pages.ToList().FindIndex(p => p.CategoryId == id);
            if (i >= 0 && i != _page)
            {
                _page = i;
                _scroll = 0;
            }
        }

        var lines = Current?.Lines.Count ?? 0;
        var maxScroll = Math.Max(0, lines - VisibleRows);
        if (ui.Wheel != 0 && ui.Over(Card))
            _scroll = Math.Clamp(_scroll - ui.Wheel, 0, maxScroll);
        _scroll = Math.Clamp(_scroll, 0, maxScroll);
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        _cats.DrawPixels(sb, p);
        _back.DrawPixels(sb, p);

        // the open category: a lamp-coloured bar beside its button
        if (_page < _cats.Rects.Count)
        {
            var r = _cats.Rects[_page];
            p.Rect(sb, r.Right + 3, r.Y + 2, 2, r.Height - 4, Palette.Named("lamplight"));
        }

        var c = Card;
        p.Panel(sb, c, PanelStyle.Paper);
        p.Rect(sb, c.X + 8, c.Y + 19, c.Width - 16, 1, Palette.Named("sepia"));
        var rows = RowsArea;
        if (Current is not { } page)
            return;
        for (var i = 0; i < VisibleRows && _scroll + i < page.Lines.Count; i++)
        {
            if ((_scroll + i) % 2 == 0)
                p.Rect(sb, rows.X, rows.Y + i * RowH, rows.Width, RowH, Palette.Named("linen"));
        }

        if (page.Lines.Count > VisibleRows)
        {
            var track = new Rectangle(c.Right - 6, rows.Y, 3, VisibleRows * RowH);
            p.Scrollbar(sb, track, _scroll / (float)Math.Max(1, page.Lines.Count - VisibleRows), VisibleRows / (float)page.Lines.Count);
        }
    }

    public void DrawText(in UiText t)
    {
        t.Draw("Stats", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        for (var i = 0; i < _cats.Buttons.Count; i++)
        {
            var r = _cats.Rects[i];
            var color = i == _page ? Palette.Gold : i == _cats.Focus ? Palette.Named("ivory") : Palette.Named("cream");
            t.Draw(_cats.Buttons[i].Label, r.X + r.Width / 2f, r.Y + (r.Height - HudLayout.Body) / 2f - 0.5f, HudLayout.Body, color, TextAlign.Center);
        }

        _back.DrawText(in t);

        var c = Card;
        var ink = Palette.Named("ink");
        if (Current is not { } page)
        {
            t.Draw("No stats to show.", c.X + 10, c.Y + 8f, HudLayout.Body, ink, shadow: false);
            return;
        }

        t.Draw(page.TitleEn, c.X + 10, c.Y + 6f, HudLayout.Title, ink, shadow: false);
        if (_fe.Host.IsLanGuest)
            t.Draw("Not saved as a LAN guest", c.Right - 10, c.Y + 8f, HudLayout.Small, Palette.Named("sepia"), TextAlign.Right, shadow: false);

        var rows = RowsArea;
        var valueX = rows.Right - (page.Lines.Count > VisibleRows ? 8 : 4);
        for (var i = 0; i < VisibleRows && _scroll + i < page.Lines.Count; i++)
        {
            var line = page.Lines[_scroll + i];
            var y = rows.Y + i * RowH + (RowH - HudLayout.Small) / 2f - 1f;
            t.Draw(line.LabelEn, rows.X + 4, y, HudLayout.Small + 0.5f, ink, shadow: false);
            t.Draw(line.ValueText, valueX, y, HudLayout.Small + 0.5f, Palette.Named("brassdark"), TextAlign.Right, shadow: false);
        }
    }
}
