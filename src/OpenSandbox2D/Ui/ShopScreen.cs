using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Furniture shop window: category tabs on the left, a scrolling grid of item cards, and a
/// details pane with the real piece, its size, what you own, and a Buy button. Any number of
/// items. Mouse first (click, double-click, wheel); arrows + Space and Esc also work.
/// </summary>
public sealed class ShopScreen
{
    private static readonly Rectangle Window = new(20, 12, 440, 246);
    private static readonly Rectangle Close = new(Window.Right - 15, Window.Y + 4, 11, 11);
    private const int BodyY = 34;
    private const int TabX = 26;
    private const int TabW = 66;
    private const int TabH = 14;
    private const int GridX = 98;
    private const int Cols = 5;
    private const int VisibleRows = 4;
    private const int CardW = 44;
    private const int CardH = 52;
    private const int Gap = 3;
    private static readonly Rectangle Grid = new(GridX, BodyY, Cols * (CardW + Gap) - Gap, VisibleRows * (CardH + Gap) - Gap);
    private static readonly Rectangle Track = new(Grid.Right + 3, BodyY, 4, Grid.Height);
    private static readonly Rectangle Details = new(342, BodyY, 112, Grid.Height);
    private static readonly Rectangle Stage = new(Details.X, Details.Y, Details.Width, 74);
    private static readonly Rectangle BuyButton = new(Details.X + 6, Details.Bottom - 19, Details.Width - 12, 17);

    private static readonly (string Id, string Label)[] CategoryOrder =
    {
        ("bed", "Beds"), ("seating", "Seating"), ("table", "Tables"), ("storage", "Storage"),
        ("kitchen", "Kitchen"), ("light", "Lighting"), ("plant", "Plants"), ("decor", "Decor"),
        ("wall", "Wall art"), ("rug", "Rugs")
    };

    private readonly UiPainter _paint;
    private readonly ItemCatalog _items;
    private readonly PropAtlas _props;
    private readonly UiText _measure;
    private string _tab = "";
    private string? _selectedId;
    private int _scrollRow;
    private string? _lastClickId;
    private float _sinceClick = 9f;
    private UiInput _ui;

    public ShopScreen(UiPainter paint, ItemCatalog items, PropAtlas props, UiText measure)
    {
        _paint = paint;
        _items = items;
        _props = props;
        _measure = measure;
    }

    public void Reset()
    {
        _tab = "";
        _selectedId = null;
        _scrollRow = 0;
        _lastClickId = null;
    }

    public void Tick(float dt) => _sinceClick += dt;

    // ------------------------------------------------------------------ model helpers

    private static List<(string Id, string Label)> Tabs(HudState s)
    {
        var tabs = new List<(string, string)> { ("", "All") };
        foreach (var c in CategoryOrder)
            if (s.ShopLines.Any(l => l.Category == c.Id))
                tabs.Add(c);
        foreach (var extra in s.ShopLines.Select(l => l.Category).Distinct())
            if (tabs.All(t => t.Item1 != extra))
                tabs.Add((extra, char.ToUpperInvariant(extra[0]) + extra[1..]));
        return tabs;
    }

    private List<HudShopLine> Visible(HudState s) =>
        s.ShopLines.Where(l => _tab.Length == 0 || l.Category == _tab).ToList();

    private HudShopLine? Selected(List<HudShopLine> lines) =>
        lines.FirstOrDefault(l => l.Key == _selectedId) ?? lines.FirstOrDefault();

    private static int Rows(int count) => (count + Cols - 1) / Cols;

    private static Rectangle TabRect(int i) => new(TabX, BodyY + i * (TabH + 2), TabW, TabH);

    private Rectangle CardRect(int index)
    {
        var row = index / Cols - _scrollRow;
        var col = index % Cols;
        return new Rectangle(GridX + col * (CardW + Gap), BodyY + row * (CardH + Gap), CardW, CardH);
    }

    private bool CardVisible(int index)
    {
        var row = index / Cols - _scrollRow;
        return row >= 0 && row < VisibleRows;
    }

    private void ClampScroll(int count) =>
        _scrollRow = Math.Clamp(_scrollRow, 0, Math.Max(0, Rows(count) - VisibleRows));

    private void ScrollTo(int index)
    {
        var row = index / Cols;
        if (row < _scrollRow)
            _scrollRow = row;
        else if (row >= _scrollRow + VisibleRows)
            _scrollRow = row - VisibleRows + 1;
    }

    private static bool CanBuy(HudShopLine line, int wallet) => wallet >= line.Price && !line.NoRoom;

    // ------------------------------------------------------------------ input

    public MenuResult Update(UiInput ui, HudState s)
    {
        _ui = ui;
        if (ui.Cancel)
            return MenuResult.Do(new MenuAction(MenuVerb.Close));

        var lines = Visible(s);
        ClampScroll(lines.Count);
        var sel = Selected(lines);
        var selIndex = sel is null ? -1 : lines.IndexOf(sel);

        if ((ui.NavX != 0 || ui.NavY != 0) && lines.Count > 0)
        {
            var next = Math.Clamp(Math.Max(0, selIndex) + ui.NavX + ui.NavY * Cols, 0, lines.Count - 1);
            _selectedId = lines[next].Key;
            ScrollTo(next);
            return MenuResult.Eat;
        }

        if (ui.Confirm && sel is not null)
            return MenuResult.Do(new MenuAction(MenuVerb.Buy, sel.Key));

        if (ui.Wheel != 0 && ui.Over(Window))
        {
            _scrollRow += ui.Wheel;
            ClampScroll(lines.Count);
        }

        if (!ui.Click)
            return ui.Over(Window) ? MenuResult.Eat : MenuResult.None;
        if (!ui.Over(Window))
            return MenuResult.None;

        if (ui.Over(Close))
            return MenuResult.Do(new MenuAction(MenuVerb.Close));

        var tabs = Tabs(s);
        for (var i = 0; i < tabs.Count; i++)
        {
            if (!ui.Over(TabRect(i)))
                continue;
            _tab = tabs[i].Id;
            _scrollRow = 0;
            _selectedId = Visible(s).FirstOrDefault()?.Key;
            return MenuResult.Eat;
        }

        if (ui.Over(Track) && Rows(lines.Count) > VisibleRows)
        {
            var t = (ui.Y - Track.Y) / Track.Height;
            _scrollRow = (int)MathF.Round(t * (Rows(lines.Count) - VisibleRows));
            ClampScroll(lines.Count);
            return MenuResult.Eat;
        }

        for (var i = 0; i < lines.Count; i++)
        {
            if (!CardVisible(i) || !ui.Over(CardRect(i)))
                continue;
            var twice = lines[i].Key == _lastClickId && _sinceClick < 0.35f;
            _selectedId = lines[i].Key;
            _lastClickId = lines[i].Key;
            _sinceClick = 0f;
            return twice ? MenuResult.Do(new MenuAction(MenuVerb.Buy, lines[i].Key)) : MenuResult.Eat;
        }

        if (ui.Over(BuyButton) && sel is not null)
            return CanBuy(sel, s.Wallet)
                ? MenuResult.Do(new MenuAction(MenuVerb.Buy, sel.Key))
                : MenuResult.Eat;

        return MenuResult.Eat;
    }

    // ------------------------------------------------------------------ pixels

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.45f);
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);
        _paint.CloseButton(sb, Close, _ui.Over(Close));
        _paint.Sprite(sb, "ui_coin", Close.X - 13, Window.Y + 5);

        var tabs = Tabs(s);
        for (var i = 0; i < tabs.Count; i++)
        {
            var r = TabRect(i);
            var on = tabs[i].Id == _tab;
            _paint.Rect(sb, r, on ? Palette.Named("wine") : _ui.Over(r) ? Palette.Named("gunmetal") : Palette.Named("soot"));
            _paint.Rect(sb, r.X, r.Y, r.Width, 1, on ? Palette.Named("crimson") : Palette.Named("coal"));
            if (on)
                _paint.Rect(sb, r.X, r.Y, 2, r.Height, Palette.Gold);
        }

        var lines = Visible(s);
        ClampScroll(lines.Count);
        var sel = Selected(lines);
        for (var i = 0; i < lines.Count; i++)
        {
            if (!CardVisible(i))
                continue;
            var r = CardRect(i);
            var look = lines[i] == sel ? SlotLook.Selected : _ui.Over(r) ? SlotLook.Hover : SlotLook.Normal;
            _paint.SlotBox(sb, r, look);
            var iconBox = new Rectangle(r.X, r.Y + 2, r.Width, 34);
            _paint.Icon(sb, _items.GetOrFallback(lines[i].ItemId).Icon, iconBox, 1f, 2);
            _paint.Sprite(sb, "ui_coin", r.X + 4, r.Bottom - 11);
            if (lines[i].Owned + lines[i].Placed > 0)
                _paint.Rect(sb, r.Right - 5, r.Y + 3, 2, 2, Palette.Named("sage"));
        }

        if (Rows(lines.Count) > VisibleRows)
        {
            var rows = Rows(lines.Count);
            _paint.Scrollbar(sb, Track, _scrollRow / (float)Math.Max(1, rows - VisibleRows), VisibleRows / (float)rows);
        }

        DrawDetailsPixels(sb, s, sel);
    }

    private void DrawDetailsPixels(SpriteBatch sb, HudState s, HudShopLine? sel)
    {
        _paint.Rect(sb, Details, Palette.Named("soot"));
        _paint.Outline(sb, Details, Palette.Named("coal"));
        // a little room to stand the piece in: wallpaper above, floorboards below
        _paint.Rect(sb, Stage.X + 1, Stage.Y + 1, Stage.Width - 2, Stage.Height - 16, Palette.Named("plaster") * 0.35f);
        _paint.Rect(sb, Stage.X + 1, Stage.Bottom - 15, Stage.Width - 2, 14, Palette.Named("woodmid") * 0.55f);
        _paint.Rect(sb, Stage.X + 1, Stage.Bottom - 15, Stage.Width - 2, 1, Palette.Named("bark"));
        _paint.Rect(sb, Stage.X, Stage.Bottom, Stage.Width, 1, Palette.Named("coal"));
        if (sel is null)
            return;

        if (_props.TryGet(sel.PropId, out var def, out var tex))
        {
            var scale = def.Width * 2 <= Stage.Width - 8 && def.Height * 2 <= Stage.Height - 6 ? 2 : 1;
            var w = def.Width * scale;
            var h = def.Height * scale;
            var x = Stage.Center.X - w / 2;
            var feet = sel.Category == "wall" ? Stage.Bottom - 22 : Stage.Bottom - 6;
            var y = sel.Category == "wall"
                ? feet - h
                : Math.Max(Stage.Y + 2, feet - def.AnchorY * scale);
            _paint.Rect(sb, Stage.Center.X - w / 3, feet - 1, w * 2 / 3, 2, Palette.Black * 0.25f);
            sb.Draw(tex, new Rectangle(x, y, w, h), Color.White);
        }

        var canBuy = CanBuy(sel, s.Wallet);
        _paint.Sprite(sb, "ui_coin", Details.X + 7, BuyButton.Y - 14);
        _paint.Button(sb, BuyButton, canBuy, canBuy && _ui.Over(BuyButton));
    }

    // ------------------------------------------------------------------ text

    public void DrawText(in UiText t, HudState s)
    {
        t.Draw($"{s.ShopTitleEn} Shop", Window.X + 17, Window.Y + 5.5f, 8f, Palette.Gold);
        t.Draw($"{s.Wallet:N0}", Close.X - 16, Window.Y + 6f, HudLayout.Body, Palette.Paper, TextAlign.Right);

        var tabs = Tabs(s);
        for (var i = 0; i < tabs.Count; i++)
        {
            var r = TabRect(i);
            var on = tabs[i].Id == _tab;
            var count = tabs[i].Id.Length == 0 ? s.ShopLines.Count : s.ShopLines.Count(l => l.Category == tabs[i].Id);
            t.Draw(tabs[i].Label, r.X + 6, r.Y + 3.5f, HudLayout.Small, on ? Palette.Gold : Palette.Paper);
            t.Draw(count.ToString(), r.Right - 4, r.Y + 4f, HudLayout.Tiny, Palette.Named("tan"), TextAlign.Right);
        }

        var lines = Visible(s);
        var sel = Selected(lines);
        for (var i = 0; i < lines.Count; i++)
        {
            if (!CardVisible(i))
                continue;
            var r = CardRect(i);
            t.Draw(Fit(lines[i].NameEn, HudLayout.Tiny, r.Width - 4), r.Center.X, r.Y + 35.5f, HudLayout.Tiny,
                lines[i] == sel ? Palette.Gold : Palette.Paper, TextAlign.Center);
            var afford = s.Wallet >= lines[i].Price;
            t.Draw(lines[i].Price.ToString("N0"), r.X + 14, r.Bottom - 10.5f, HudLayout.Small,
                afford ? Palette.Paper : Palette.Named("salmon"));
        }

        if (lines.Count == 0)
            t.Draw("Nothing in this section.", Grid.X + 4, Grid.Y + 6, HudLayout.Body, Palette.Named("fog"));

        DrawDetailsText(t, s, sel);
    }

    private void DrawDetailsText(in UiText t, HudState s, HudShopLine? sel)
    {
        if (sel is null)
            return;
        var x = Details.X + 6;
        var y = Stage.Bottom + 4f;
        t.Draw(Fit(sel.NameEn, HudLayout.Title, Details.Width - 10), x, y, HudLayout.Title, Palette.Gold);
        y += 11f;
        t.Draw(sel.SizeEn, x, y, HudLayout.Tiny, Palette.Named("tan"));
        y += 8f;
        foreach (var line in t.Wrap(sel.DescriptionEn, HudLayout.Small, Details.Width - 12).Take(6))
        {
            t.Draw(line, x, y, HudLayout.Small, Palette.Paper);
            y += 7.5f;
        }

        var own = (sel.Owned, sel.Placed) switch
        {
            (0, 0) => "You have none yet.",
            (var b, 0) => $"{b} in your bag.",
            (0, var p) => $"{p} at home.",
            var (b, p) => $"{b} in bag · {p} at home."
        };
        t.Draw(own, x, BuyButton.Y - 25f, HudLayout.Tiny, sel.Owned + sel.Placed > 0 ? Palette.Named("sage") : Palette.Named("fog"));

        var canBuy = CanBuy(sel, s.Wallet);
        t.Draw(sel.Price.ToString("N0"), Details.X + 18, BuyButton.Y - 14.5f, HudLayout.Body,
            s.Wallet >= sel.Price ? Palette.Paper : Palette.Named("salmon"));
        var note = sel.NoRoom ? "Bag is full" : s.Wallet < sel.Price ? $"Need ${sel.Price - s.Wallet} more" : "";
        if (note.Length > 0)
            t.Draw(note, Details.Right - 6, BuyButton.Y - 14f, HudLayout.Tiny, Palette.Named("salmon"), TextAlign.Right);
        t.Draw("Buy", BuyButton.Center.X, BuyButton.Y + 4.5f, HudLayout.Body, canBuy ? Palette.Paper : Palette.Named("fog"), TextAlign.Center);
    }

    private string Fit(string text, float size, float maxWidth)
    {
        if (_measure.Measure(text, size) <= maxWidth)
            return text;
        while (text.Length > 1 && _measure.Measure(text + "…", size) > maxWidth)
            text = text[..^1];
        return text.TrimEnd() + "…";
    }
}
