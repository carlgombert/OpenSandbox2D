using FreeTown.Casino;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>Pinned paper note for signs and posters (Read mode).</summary>
public sealed class ReadPanel
{
    private const int Width = 260;
    private const float Size = 7f;
    private const float Line = 9.5f;

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private readonly KeyHint _close;

    public ReadPanel(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _measure = measure;
        _close = new KeyHint(measure, "Space", "Close");
    }

    private (Rectangle Rect, List<string> Lines) Layout(string text)
    {
        var lines = _measure.Wrap(text, Size, Width - 28);
        var h = Math.Max(64, 16 + (int)(lines.Count * Line) + 22);
        return (new Rectangle((HudLayout.W - Width) / 2, Math.Max(24, 120 - h / 2), Width, h), lines);
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        var (r, _) = Layout(s.ReadTextEn ?? "");
        _paint.Panel(sb, r, PanelStyle.Paper);
        _paint.Rect(sb, r.X + 12, r.Bottom - 19, r.Width - 24, 1, Palette.Named("tan"));
        _close.DrawPixels(sb, _paint, r.Right - 14 - _close.Width, r.Bottom - 15);
    }

    public void DrawText(in UiText t, HudState s)
    {
        var (r, lines) = Layout(s.ReadTextEn ?? "");
        var y = r.Y + 12f;
        foreach (var line in lines)
        {
            t.Draw(line, r.X + 14, y, Size, Palette.Named("ink"), shadow: false);
            y += Line;
        }

        _close.DrawText(t, r.Right - 14 - _close.Width, r.Bottom - 15, Palette.Named("sepia"), shadow: false);
    }
}

/// <summary>One-armed bandit window: three reels, bet and result.</summary>
public sealed class SlotsPanel
{
    private static readonly Rectangle Window = new(150, 40, 180, 118);

    private readonly UiPainter _paint;
    private readonly KeyHint[] _keys;

    public SlotsPanel(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _keys = new[]
        {
            new KeyHint(measure, "1-3", "Bet"),
            new KeyHint(measure, "Space", "Spin"),
            new KeyHint(measure, "V", "Leave")
        };
    }

    private static Rectangle Reel(int i) => new(Window.X + 14 + i * 52, Window.Y + 26, 48, 40);

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);
        _paint.Sprite(sb, "ui_coin", Window.Right - 16, Window.Y + 5);
        for (var i = 0; i < 3; i++)
        {
            var r = Reel(i);
            _paint.SlotBox(sb, r, SlotLook.Normal);
            _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, Palette.Named("ivory"));
            _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 6, Palette.Named("linen"));
            _paint.Rect(sb, r.X + 1, r.Bottom - 7, r.Width - 2, 6, Palette.Named("linen"));
            _paint.Rect(sb, r.X + 1, r.Center.Y, r.Width - 2, 1, Palette.Named("salmon") * 0.5f);
        }

        var x = Window.X + 8;
        var y = Window.Bottom - KeyHint.CapH - 7;
        _paint.Divider(sb, Window.X + 6, y - 5, Window.Width - 12);
        foreach (var k in _keys)
        {
            k.DrawPixels(sb, _paint, x, y);
            x += k.Width + 8;
        }
    }

    public void DrawText(in UiText t, HudState s)
    {
        t.Draw("Slot Machine", Window.X + 17, Window.Y + 5.5f, 8f, Palette.Gold);
        t.Draw($"{s.Wallet:N0}", Window.Right - 19, Window.Y + 6f, HudLayout.Body, Palette.Paper, TextAlign.Right);
        for (var i = 0; i < 3; i++)
        {
            var r = Reel(i);
            var sym = i < s.SlotsReels.Count ? s.SlotsReels[i] : "?";
            t.Draw(sym, r.Center.X, r.Center.Y - 4.5f, 8f, SymbolColor(sym), TextAlign.Center, shadow: false);
        }

        var win = s.SlotsPhase == SlotPhase.Settled && s.SlotsStatus?.StartsWith("Win") == true;
        t.Draw(s.SlotsStatus ?? "", Window.Center.X, Window.Y + 72, HudLayout.Body,
            win ? Palette.Gold : Palette.Paper, TextAlign.Center);
        t.Draw(s.SlotsPhase == SlotPhase.Settled ? "Space to play again" : $"Stake ${s.SlotsBet}",
            Window.Center.X, Window.Y + 82, HudLayout.Small, Palette.Named("fog"), TextAlign.Center);

        var x = Window.X + 8;
        var y = Window.Bottom - KeyHint.CapH - 7;
        foreach (var k in _keys)
        {
            k.DrawText(t, x, y, Palette.Named("fog"));
            x += k.Width + 8;
        }
    }

    private static Color SymbolColor(string sym) => Palette.Named(sym switch
    {
        "SEVEN" => "signalred",
        "BELL" => "golddark",
        "CHERRY" => "crimson",
        "LEMON" => "ochre",
        "BAR" => "ink",
        _ => "slate"
    });
}
