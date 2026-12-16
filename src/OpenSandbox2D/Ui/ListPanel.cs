using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>What a list window shows (stall stock, ticket destinations) and what its button does.</summary>
public sealed record ListSpec(
    string Title,
    string? Subtitle,
    IReadOnlyList<HudShopLine> Lines,
    bool Icons,
    bool Prices,
    bool Owned,
    int X,
    int Y,
    int Width,
    bool ShowWallet,
    string ActionLabel,
    MenuVerb ActionVerb,
    bool IsSell = false);

/// <summary>
/// Small window with clickable rows and one action button (Buy, Buy ticket).
/// Click a row to pick it, click the button (or double-click the row) to act;
/// arrows + Space and Esc work too.
/// </summary>
public sealed class ListPanel
{
    private const int RowH = 22;
    private const int HeaderH = 13;
    private const int FooterH = 24;
    private const int MaxVisibleRows = 7;
    private const int ScrollbarW = 8;

    private readonly UiPainter _paint;
    private readonly ItemCatalog _items;
    private int _selected;
    private int _scroll;
    private int _lastClickRow = -1;
    private float _sinceClick = 9f;
    private UiInput _ui;

    public ListPanel(UiPainter paint, ItemCatalog items)
    {
        _paint = paint;
        _items = items;
    }

    public void Reset()
    {
        _selected = 0;
        _scroll = 0;
        _lastClickRow = -1;
    }

    public void Tick(float dt) => _sinceClick += dt;

    private static int VisibleCount(ListSpec s) => Math.Clamp(s.Lines.Count, 1, MaxVisibleRows);

    private static bool NeedsScroll(ListSpec s) => s.Lines.Count > MaxVisibleRows;

    private static Rectangle WindowRect(ListSpec s)
    {
        var sub = s.Subtitle is null ? 0 : 10;
        var h = 3 + HeaderH + 6 + sub + VisibleCount(s) * RowH + 4 + FooterH + 3;
        var y = s.Y + h > HudLayout.H - 12 ? Math.Max(10, (HudLayout.H - h) / 2) : s.Y;
        return new Rectangle(s.X, y, s.Width, h);
    }

    private static Rectangle CloseRect(ListSpec s)
    {
        var w = WindowRect(s);
        return new Rectangle(w.Right - 15, w.Y + 4, 11, 11);
    }

    private static Rectangle RowRect(ListSpec s, int visIndex)
    {
        var w = WindowRect(s);
        var sub = s.Subtitle is null ? 0 : 10;
        var sbPad = NeedsScroll(s) ? ScrollbarW + 3 : 0;
        return new Rectangle(w.X + 6, w.Y + 3 + HeaderH + 6 + sub + visIndex * RowH, w.Width - 12 - sbPad, RowH - 2);
    }

    private static Rectangle ScrollTrackRect(ListSpec s)
    {
        var w = WindowRect(s);
        var sub = s.Subtitle is null ? 0 : 10;
        var top = w.Y + 3 + HeaderH + 6 + sub;
        var h = VisibleCount(s) * RowH - 2;
        return new Rectangle(w.Right - 6 - ScrollbarW, top, ScrollbarW, h);
    }

    private static Rectangle ActionRect(ListSpec s)
    {
        var w = WindowRect(s);
        return new Rectangle(w.Right - 92, w.Bottom - FooterH + 1, 84, 17);
    }

    private int Selected(ListSpec s) => Math.Clamp(_selected, 0, Math.Max(0, s.Lines.Count - 1));

    private int MaxScroll(ListSpec s) => Math.Max(0, s.Lines.Count - MaxVisibleRows);

    private int ClampScroll(ListSpec s)
    {
        _scroll = Math.Clamp(_scroll, 0, MaxScroll(s));
        return _scroll;
    }

    private void EnsureSelectedVisible(ListSpec s)
    {
        var sel = Selected(s);
        if (sel < _scroll)
            _scroll = sel;
        else if (sel >= _scroll + MaxVisibleRows)
            _scroll = sel - MaxVisibleRows + 1;
        ClampScroll(s);
    }

    private static bool CanAct(ListSpec s, HudShopLine line, int wallet) =>
        s.IsSell ? line.Owned > 0 : (!s.Prices || wallet >= line.Price);

    public MenuResult Update(UiInput ui, ListSpec s, int wallet)
    {
        _ui = ui;
        if (ui.Cancel)
            return MenuResult.Do(new MenuAction(MenuVerb.Close));
        if (s.Lines.Count == 0)
            return ui.Over(WindowRect(s)) && ui.Click ? MenuResult.Eat : MenuResult.None;

        ClampScroll(s);

        if (ui.NavY != 0)
        {
            _selected = (Selected(s) + ui.NavY + s.Lines.Count) % s.Lines.Count;
            EnsureSelectedVisible(s);
        }

        if (ui.Wheel != 0 && NeedsScroll(s) && ui.Over(WindowRect(s)))
        {
            _scroll = Math.Clamp(_scroll + ui.Wheel, 0, MaxScroll(s));
        }

        var act = new MenuAction(s.ActionVerb, s.Lines[Selected(s)].Key);
        if (ui.Confirm)
            return MenuResult.Do(act);

        if (!ui.Over(WindowRect(s)))
            return MenuResult.None;
        if (!ui.Click)
            return MenuResult.Eat;

        if (ui.Over(CloseRect(s)))
            return MenuResult.Do(new MenuAction(MenuVerb.Close));
        if (ui.Over(ActionRect(s)))
            return CanAct(s, s.Lines[Selected(s)], wallet) ? MenuResult.Do(act) : MenuResult.Eat;

        if (NeedsScroll(s) && ui.Over(ScrollTrackRect(s)))
        {
            var track = ScrollTrackRect(s);
            var frac = Math.Clamp((ui.Y - track.Y) / Math.Max(1f, track.Height), 0f, 1f);
            _scroll = Math.Clamp((int)MathF.Round(frac * MaxScroll(s)), 0, MaxScroll(s));
            return MenuResult.Eat;
        }

        var vis = VisibleCount(s);
        for (var vi = 0; vi < vis; vi++)
        {
            var i = _scroll + vi;
            if (i >= s.Lines.Count || !ui.Over(RowRect(s, vi)))
                continue;
            var twice = i == _lastClickRow && _sinceClick < 0.35f;
            _selected = i;
            _lastClickRow = i;
            _sinceClick = 0f;
            return twice ? MenuResult.Do(new MenuAction(s.ActionVerb, s.Lines[i].Key)) : MenuResult.Eat;
        }

        return MenuResult.Eat;
    }

    public void DrawPixels(SpriteBatch sb, ListSpec s, int wallet)
    {
        var w = WindowRect(s);
        _paint.Panel(sb, w);
        _paint.Header(sb, w);
        _paint.CloseButton(sb, CloseRect(s), _ui.Over(CloseRect(s)));
        if (s.ShowWallet)
            _paint.Sprite(sb, "ui_coin", w.Right - 30, w.Y + 5);

        var sel = Selected(s);
        var scroll = ClampScroll(s);
        var vis = VisibleCount(s);
        for (var vi = 0; vi < vis; vi++)
        {
            var i = scroll + vi;
            if (i >= s.Lines.Count)
                break;
            var line = s.Lines[i];
            var r = RowRect(s, vi);
            if (i == sel)
            {
                _paint.Rect(sb, r, Palette.Named("wine") * 0.55f);
                _paint.Rect(sb, r.X, r.Y, 2, r.Height, Palette.Gold);
            }
            else if (_ui.Over(r))
            {
                _paint.Rect(sb, r, Palette.Named("gunmetal") * 0.55f);
            }
            else if (i % 2 == 1)
            {
                _paint.Rect(sb, r, Palette.Named("night") * 0.6f);
            }

            if (s.Icons)
            {
                var slot = new Rectangle(r.X + 5, r.Y, UiPainter.Slot, UiPainter.Slot);
                _paint.SlotBox(sb, slot, i == sel ? SlotLook.Selected : SlotLook.Normal);
                _paint.Icon(sb, _items.GetOrFallback(line.ItemId).Icon, slot);
            }

            if (s.Prices)
                _paint.Sprite(sb, "ui_coin", r.Right - 12, r.Y + 6);
        }

        if (NeedsScroll(s))
        {
            var track = ScrollTrackRect(s);
            _paint.Rect(sb, track, Palette.Named("night"));
            _paint.Outline(sb, track, Palette.Named("coal"));
            var max = MaxScroll(s);
            var thumbH = Math.Max(14, (int)MathF.Round(track.Height * (MaxVisibleRows / (float)s.Lines.Count)));
            var thumbY = track.Y + 1 + (max > 0 ? (int)MathF.Round((track.Height - 2 - thumbH) * (scroll / (float)max)) : 0);
            var thumb = new Rectangle(track.X + 1, thumbY, track.Width - 2, thumbH);
            _paint.Rect(sb, thumb, _ui.Over(track) ? Palette.Gold : Palette.Named("brass"));
            _paint.Rect(sb, thumb.X, thumb.Y, thumb.Width, 1, Palette.Named("lamplight"));
        }

        _paint.Divider(sb, w.X + 6, w.Bottom - FooterH - 3, w.Width - 12);
        var canAct = s.Lines.Count > 0 && CanAct(s, s.Lines[sel], wallet);
        _paint.Button(sb, ActionRect(s), canAct, canAct && _ui.Over(ActionRect(s)));
    }

    public void DrawText(in UiText t, ListSpec s, int wallet)
    {
        var w = WindowRect(s);
        t.Draw(s.Title, w.X + 17, w.Y + 5.5f, 8f, Palette.Gold);
        if (s.ShowWallet)
            t.Draw($"{wallet:N0}", w.Right - 33, w.Y + 6f, HudLayout.Body, Palette.Paper, TextAlign.Right);
        if (s.Subtitle is { } sub)
            t.Draw(sub, w.X + 9, w.Y + 3 + HeaderH + 4, HudLayout.Small, Palette.Named("tan"));

        var sel = Selected(s);
        var scroll = ClampScroll(s);
        var vis = VisibleCount(s);
        for (var vi = 0; vi < vis; vi++)
        {
            var i = scroll + vi;
            if (i >= s.Lines.Count)
                break;
            var line = s.Lines[i];
            var r = RowRect(s, vi);
            var x = r.X + (s.Icons ? 5 + UiPainter.Slot + 6 : 8);
            var nameColor = i == sel ? Palette.Gold : Palette.Paper;
            if (s.Owned)
            {
                t.Draw(line.NameEn, x, r.Y + 2.5f, HudLayout.Body, nameColor);
                var owned = line.Owned > 0 ? $"{line.Owned} in bag" : "none in bag";
                t.Draw(owned, x, r.Y + 11f, HudLayout.Tiny, line.Owned > 0 ? Palette.Named("sage") : Palette.Named("fog"));
            }
            else
            {
                t.Draw(line.NameEn, x, r.Y + 6f, HudLayout.Body, nameColor);
            }

            if (s.Prices)
            {
                var afford = s.IsSell ? line.Owned > 0 : wallet >= line.Price;
                var label = s.IsSell ? $"+{line.Price:N0}" : line.Price.ToString("N0");
                t.Draw(label, r.Right - 15, r.Y + 6f, HudLayout.Body,
                    afford ? (s.IsSell ? Palette.Gold : Palette.Paper) : Palette.Named("salmon"), TextAlign.Right);
            }
        }

        var a = ActionRect(s);
        var canAct = s.Lines.Count > 0 && CanAct(s, s.Lines[sel], wallet);
        t.Draw(s.ActionLabel, a.Center.X, a.Y + 4.5f, HudLayout.Body, canAct ? Palette.Paper : Palette.Named("fog"), TextAlign.Center);
        var hint = s.Lines.Count == 0
            ? (s.IsSell ? "Catch fish at the Beach first." : "Nothing here.")
            : !canAct
                ? (s.IsSell ? "None in your bag." : $"Need ${s.Lines[sel].Price - wallet} more.")
                : NeedsScroll(s)
                    ? $"{scroll + 1}-{Math.Min(s.Lines.Count, scroll + vis)} of {s.Lines.Count} · scroll"
                    : "Click a row, then the button.";
        t.Draw(hint, w.X + 10, a.Y + 5f, HudLayout.Small, canAct ? Palette.Named("fog") : Palette.Named("salmon"));
    }
}
