using FreeTown.Economy;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>What a list window shows (shop stock, ticket destinations, furniture to place).</summary>
public sealed record ListSpec(
    string Title,
    string? Subtitle,
    IReadOnlyList<HudShopLine> Lines,
    IReadOnlyList<KeyHint> Footer,
    bool Icons,
    bool Prices,
    bool Owned,
    int X,
    int Y,
    int Width,
    bool ShowWallet);

/// <summary>Window with a header, selectable rows and a keycap footer.</summary>
public sealed class ListPanel
{
    private const int RowH = 22;
    private const int HeaderH = 13;

    private readonly UiPainter _paint;
    private readonly ItemCatalog _items;

    public ListPanel(UiPainter paint, ItemCatalog items)
    {
        _paint = paint;
        _items = items;
    }

    private static Rectangle WindowRect(ListSpec s)
    {
        var sub = s.Subtitle is null ? 0 : 10;
        var h = 3 + HeaderH + 6 + sub + s.Lines.Count * RowH + 6 + KeyHint.CapH + 9;
        return new Rectangle(s.X, s.Y, s.Width, h);
    }

    private static Rectangle RowRect(ListSpec s, int i)
    {
        var w = WindowRect(s);
        var sub = s.Subtitle is null ? 0 : 10;
        return new Rectangle(w.X + 6, w.Y + 3 + HeaderH + 6 + sub + i * RowH, w.Width - 12, RowH - 2);
    }

    public void DrawPixels(SpriteBatch sb, ListSpec s)
    {
        var w = WindowRect(s);
        _paint.Panel(sb, w);
        _paint.Header(sb, w);
        if (s.ShowWallet)
            _paint.Sprite(sb, "ui_coin", w.Right - 16, w.Y + 5);

        for (var i = 0; i < s.Lines.Count; i++)
        {
            var line = s.Lines[i];
            var r = RowRect(s, i);
            if (line.Selected)
            {
                _paint.Rect(sb, r, Palette.Named("wine") * 0.55f);
                _paint.Rect(sb, r.X, r.Y, 2, r.Height, Palette.Gold);
            }
            else if (i % 2 == 1)
            {
                _paint.Rect(sb, r, Palette.Named("night") * 0.6f);
            }

            var x = r.X + 5;
            _paint.KeyCap(sb, new Rectangle(x, r.Y + 5, KeyHint.CapH, KeyHint.CapH));
            x += KeyHint.CapH + 4;
            if (s.Icons)
            {
                var slot = new Rectangle(x, r.Y, UiPainter.Slot, UiPainter.Slot);
                _paint.SlotBox(sb, slot, line.Selected ? SlotLook.Selected : SlotLook.Normal);
                _paint.Icon(sb, _items.GetOrFallback(line.ItemId).Icon, slot, line.Owned > 0 || !s.Owned ? 1f : 0.45f);
            }

            if (s.Prices)
                _paint.Sprite(sb, "ui_coin", r.Right - 12, r.Y + 6);
        }

        var fx = w.X + 8;
        var fy = w.Bottom - KeyHint.CapH - 7;
        _paint.Divider(sb, w.X + 6, fy - 5, w.Width - 12);
        foreach (var h in s.Footer)
        {
            h.DrawPixels(sb, _paint, fx, fy);
            fx += h.Width + 8;
        }
    }

    public void DrawText(in UiText t, ListSpec s, int wallet)
    {
        var w = WindowRect(s);
        t.Draw(s.Title, w.X + 17, w.Y + 5.5f, 8f, Palette.Gold);
        if (s.ShowWallet)
            t.Draw($"{wallet:N0}", w.Right - 19, w.Y + 6f, HudLayout.Body, Palette.Paper, TextAlign.Right);
        if (s.Subtitle is { } sub)
            t.Draw(sub, w.X + 9, w.Y + 3 + HeaderH + 4, HudLayout.Small, Palette.Named("tan"));

        for (var i = 0; i < s.Lines.Count; i++)
        {
            var line = s.Lines[i];
            var r = RowRect(s, i);
            var x = r.X + 5;
            t.Draw(line.Index.ToString(), x + KeyHint.CapH / 2f, r.Y + 6.2f, 5.5f, Palette.Named("ink"), TextAlign.Center, shadow: false);
            x += KeyHint.CapH + 4 + (s.Icons ? UiPainter.Slot + 5 : 2);

            var nameColor = line.Selected ? Palette.Gold : Palette.Paper;
            if (s.Owned)
            {
                t.Draw(line.NameEn, x, r.Y + 2.5f, HudLayout.Body, nameColor);
                var owned = line.Owned > 0 ? $"{line.Owned} owned" : "none owned";
                t.Draw(owned, x, r.Y + 11f, HudLayout.Tiny, line.Owned > 0 ? Palette.Named("sage") : Palette.Named("fog"));
            }
            else
            {
                t.Draw(line.NameEn, x, r.Y + 6f, HudLayout.Body, nameColor);
            }

            if (s.Prices)
            {
                var afford = wallet >= line.Price;
                t.Draw(line.Price.ToString("N0"), r.Right - 15, r.Y + 6f, HudLayout.Body,
                    afford ? Palette.Paper : Palette.Named("salmon"), TextAlign.Right);
            }
        }

        var fx = w.X + 8;
        var fy = w.Bottom - KeyHint.CapH - 7;
        foreach (var h in s.Footer)
        {
            h.DrawText(t, fx, fy, Palette.Named("fog"));
            fx += h.Width + 8;
        }
    }
}
