using FreeTown.Casino;
using FreeTown.Core;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>Pinned paper note for signs and posters (Read mode). Click it, or its Close button, to put it away.</summary>
public sealed class ReadPanel
{
    private const int Width = 260;
    private const float Size = 7f;
    private const float Line = 9.5f;

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private UiInput _ui;

    public ReadPanel(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _measure = measure;
    }

    private (Rectangle Rect, List<string> Lines) Layout(string text)
    {
        var lines = _measure.Wrap(text, Size, Width - 28);
        var h = Math.Max(64, 16 + (int)(lines.Count * Line) + 24);
        return (new Rectangle((HudLayout.W - Width) / 2, Math.Max(24, 120 - h / 2), Width, h), lines);
    }

    private static Rectangle CloseRect(Rectangle r) => new(r.Right - 56, r.Bottom - 19, 44, 13);

    public MenuResult Update(UiInput ui, HudState s)
    {
        _ui = ui;
        if (ui.Cancel)
            return MenuResult.Do(new MenuAction(MenuVerb.Close));
        var (r, _) = Layout(s.ReadTextEn ?? "");
        if (!ui.Over(r))
            return MenuResult.None;
        return ui.Click ? MenuResult.Do(new MenuAction(MenuVerb.Close)) : MenuResult.Eat;
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        var (r, _) = Layout(s.ReadTextEn ?? "");
        _paint.Panel(sb, r, PanelStyle.Paper);
        _paint.Rect(sb, r.X + 12, r.Bottom - 23, r.Width - 24, 1, Palette.Named("tan"));
        var c = CloseRect(r);
        var hot = _ui.Over(r);
        _paint.Rect(sb, c, hot ? Palette.Named("tan") : Palette.Named("linen"));
        _paint.Outline(sb, c, Palette.Named("sepia"));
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

        var c = CloseRect(r);
        t.Draw("Close", c.Center.X, c.Y + 3f, HudLayout.Small, Palette.Named("ink"), TextAlign.Center, shadow: false);
        t.Draw("Click to put it away", r.X + 14, c.Y + 3f, HudLayout.Tiny, Palette.Named("sepia"), shadow: false);
    }
}

/// <summary>One-armed bandit window: three reels, clickable bet chips, Spin and close.</summary>
public sealed class SlotsPanel
{
    private static readonly Rectangle Window = new(150, 40, 180, 124);
    private static readonly Rectangle Close = new(Window.Right - 15, Window.Y + 4, 11, 11);
    private static readonly Rectangle SpinButton = new(Window.Right - 70, Window.Bottom - 22, 62, 16);

    private readonly UiPainter _paint;
    private UiInput _ui;

    public SlotsPanel(UiPainter paint, UiText measure)
    {
        _paint = paint;
    }

    private static Rectangle Reel(int i) => new(Window.X + 14 + i * 52, Window.Y + 26, 48, 40);

    private static Rectangle Chip(int i) => new(Window.X + 8 + i * 30, Window.Bottom - 22, 27, 16);

    public MenuResult Update(UiInput ui, HudState s)
    {
        _ui = ui;
        if (ui.Cancel)
            return MenuResult.Do(new MenuAction(MenuVerb.Close));
        if (ui.Confirm)
            return MenuResult.Do(new MenuAction(MenuVerb.Spin));
        if (!ui.Over(Window))
            return MenuResult.None;
        if (!ui.Click)
            return MenuResult.Eat;
        if (ui.Over(Close))
            return MenuResult.Do(new MenuAction(MenuVerb.Close));
        if (ui.Over(SpinButton))
            return MenuResult.Do(new MenuAction(MenuVerb.Spin));
        for (var i = 0; i < s.SlotsBetSteps.Count; i++)
            if (ui.Over(Chip(i)))
                return MenuResult.Do(new MenuAction(MenuVerb.SetBet, Index: i));
        return MenuResult.Eat;
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);
        _paint.CloseButton(sb, Close, _ui.Over(Close));
        _paint.Sprite(sb, "ui_coin", Close.X - 13, Window.Y + 5);
        for (var i = 0; i < 3; i++)
        {
            var r = Reel(i);
            _paint.SlotBox(sb, r, SlotLook.Normal);
            _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, Palette.Named("ivory"));
            _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 6, Palette.Named("linen"));
            _paint.Rect(sb, r.X + 1, r.Bottom - 7, r.Width - 2, 6, Palette.Named("linen"));
            _paint.Rect(sb, r.X + 1, r.Center.Y, r.Width - 2, 1, Palette.Named("salmon") * 0.5f);
        }

        _paint.Divider(sb, Window.X + 6, Window.Bottom - 28, Window.Width - 12);
        for (var i = 0; i < s.SlotsBetSteps.Count; i++)
        {
            var c = Chip(i);
            var on = s.SlotsBetSteps[i] == s.SlotsBet;
            _paint.SlotBox(sb, c, on ? SlotLook.Selected : _ui.Over(c) ? SlotLook.Hover : SlotLook.Normal);
        }

        var canSpin = s.Wallet >= s.SlotsBet || s.SlotsPhase == SlotPhase.Settled;
        _paint.Button(sb, SpinButton, canSpin, canSpin && _ui.Over(SpinButton));
    }

    public void DrawText(in UiText t, HudState s)
    {
        t.Draw("Slot Machine", Window.X + 17, Window.Y + 5.5f, 8f, Palette.Gold);
        t.Draw($"{s.Wallet:N0}", Close.X - 16, Window.Y + 6f, HudLayout.Body, Palette.Paper, TextAlign.Right);
        for (var i = 0; i < 3; i++)
        {
            var r = Reel(i);
            var sym = i < s.SlotsReels.Count ? s.SlotsReels[i] : "?";
            t.Draw(sym, r.Center.X, r.Center.Y - 4.5f, 8f, SymbolColor(sym), TextAlign.Center, shadow: false);
        }

        var win = s.SlotsPhase == SlotPhase.Settled && s.SlotsStatus?.StartsWith("Win") == true;
        t.Draw(s.SlotsStatus ?? "", Window.Center.X, Window.Y + 72, HudLayout.Body,
            win ? Palette.Gold : Palette.Paper, TextAlign.Center);
        t.Draw($"Stake ${s.SlotsBet}", Window.Center.X, Window.Y + 82, HudLayout.Small, Palette.Named("fog"), TextAlign.Center);

        for (var i = 0; i < s.SlotsBetSteps.Count; i++)
        {
            var c = Chip(i);
            var on = s.SlotsBetSteps[i] == s.SlotsBet;
            t.Draw($"${s.SlotsBetSteps[i]}", c.Center.X, c.Y + 4f, HudLayout.Small, on ? Palette.Gold : Palette.Paper, TextAlign.Center);
        }

        var canSpin = s.Wallet >= s.SlotsBet || s.SlotsPhase == SlotPhase.Settled;
        t.Draw(s.SlotsPhase == SlotPhase.Settled ? "Again" : "Spin", SpinButton.Center.X, SpinButton.Y + 4f, HudLayout.Body,
            canSpin ? Palette.Paper : Palette.Named("fog"), TextAlign.Center);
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
