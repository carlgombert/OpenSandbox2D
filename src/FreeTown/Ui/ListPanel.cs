using FreeTown.Core;
using FreeTown.Economy;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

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

    private readonly UiPainter _paint;
    private readonly ItemCatalog _items;
    private int _selected;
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
        _lastClickRow = -1;
    }

    public void Tick(float dt) => _sinceClick += dt;

    private static Rectangle WindowRect(ListSpec s)
    {
        var sub = s.Subtitle is null ? 0 : 10;
        var h = 3 + HeaderH + 6 + sub + Math.Max(1, s.Lines.Count) * RowH + 4 + FooterH + 3;
        return new Rectangle(s.X, s.Y, s.Width, h);
    }

    private static Rectangle CloseRect(ListSpec s)
    {
        var w = WindowRect(s);
        return new Rectangle(w.Right - 15, w.Y + 4, 11, 11);
    }

    private static Rectangle RowRect(ListSpec s, int i)
    {
        var w = WindowRect(s);
        var sub = s.Subtitle is null ? 0 : 10;
        return new Rectangle(w.X + 6, w.Y + 3 + HeaderH + 6 + sub + i * RowH, w.Width - 12, RowH - 2);
    }

    private static Rectangle ActionRect(ListSpec s)
    {
        var w = WindowRect(s);
        return new Rectangle(w.Right - 92, w.Bottom - FooterH + 1, 84, 17);
    }

    private int Selected(ListSpec s) => Math.Clamp(_selected, 0, Math.Max(0, s.Lines.Count - 1));

    private static bool CanAct(ListSpec s, HudShopLine line, int wallet) =>
        s.IsSell ? line.Owned > 0 : (!s.Prices || wallet >= line.Price);

    public MenuResult Update(UiInput ui, ListSpec s, int wallet)
    {
        _ui = ui;
        if (ui.Cancel)
            return MenuResult.Do(new MenuAction(MenuVerb.Close));
        if (s.Lines.Count == 0)
            return ui.Over(WindowRect(s)) && ui.Click ? MenuResult.Eat : MenuResult.None;

        if (ui.NavY != 0)
            _selected = (Selected(s) + ui.NavY + s.Lines.Count) % s.Lines.Count;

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

        for (var i = 0; i < s.Lines.Count; i++)
        {
            if (!ui.Over(RowRect(s, i)))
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
        for (var i = 0; i < s.Lines.Count; i++)
        {
            var line = s.Lines[i];
            var r = RowRect(s, i);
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
        for (var i = 0; i < s.Lines.Count; i++)
        {
            var line = s.Lines[i];
            var r = RowRect(s, i);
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
            : canAct ? "Click a row, then the button."
            : s.IsSell ? "None in your bag." : $"Need ${s.Lines[sel].Price - wallet} more.";
        t.Draw(hint, w.X + 10, a.Y + 5f, HudLayout.Small, canAct ? Palette.Named("fog") : Palette.Named("salmon"));
    }
}
