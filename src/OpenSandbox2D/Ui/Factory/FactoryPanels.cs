using OpenSandbox2D.Casino;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui.Menus;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static OpenSandbox2D.Ui.Factory.FactoryLayout;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>
/// The intro, amendment and ledger windows over the belt. Same chrome as the front-end menus:
/// brass window, red header strip, paper cards, clickable buttons (Enter/arrows as backup).
/// </summary>
public sealed class FactoryPanels
{
    public const string ClockIn = "clock_in";
    public const string Back = "back";
    public const string Again = "again";
    public const string Leave = "leave";

    private const int BtnW = 98;
    private const int BtnH = 18;

    private readonly UiPainter _paint;
    private readonly CasinoText _text;

    public FactoryPanels(UiPainter paint, CasinoText text)
    {
        _paint = paint;
        _text = text;
        IntroButtons.Set(
            new[] { new MenuButton(ClockIn, text.En("btn_clock_in")), new MenuButton(Leave, text.En("btn_leave")) },
            PairRects(IntroWin));
        AmendButtons.Set(
            new[] { new MenuButton(Back, text.En("btn_back")) },
            new[] { new Rectangle(AmendWin.Center.X - BtnW / 2, AmendWin.Bottom - BtnH - 9, BtnW, BtnH) });
        LedgerButtons.Set(
            new[] { new MenuButton(Again, text.En("btn_again")), new MenuButton(Leave, text.En("btn_leave")) },
            PairRects(LedgerWin));
    }

    public ButtonSet IntroButtons { get; } = new() { Horizontal = true };
    public ButtonSet AmendButtons { get; } = new() { Horizontal = true };
    public ButtonSet LedgerButtons { get; } = new() { Horizontal = true };

    private static Rectangle[] PairRects(Rectangle win)
    {
        var y = win.Bottom - BtnH - 9;
        return new[]
        {
            new Rectangle(win.X + 14, y, BtnW, BtnH),
            new Rectangle(win.Right - 14 - BtnW, y, BtnW, BtnH)
        };
    }

    private void Window(SpriteBatch sb, Rectangle r) => MenuArt.Window(sb, _paint, r);

    private static void Title(in UiText t, Rectangle win, string title) =>
        t.Draw(title, win.X + 16, win.Y + 5f, HudLayout.Body, Palette.Named("cream"));

    // ---------------- Intro ----------------

    private static int IntroKeysY => IntroWin.Y + 46;

    public void IntroPixels(SpriteBatch sb)
    {
        var r = IntroWin;
        Window(sb, r);
        var how = new Rectangle(r.X + 12, IntroKeysY - 5, r.Width - 24, 30);
        _paint.SlotBox(sb, how, SlotLook.Normal);
        var x = FactoryKeys.Caps(sb, _paint, how.X + 8, IntroKeysY, "W", "S");
        FactoryKeys.Caps(sb, _paint, x + 6, IntroKeysY, "1", "2", "3");
        _paint.Divider(sb, r.X + 12, how.Bottom + 6, r.Width - 24);
        IntroButtons.DrawPixels(sb, _paint);
    }

    public void IntroText(in UiText t, FactoryShift shift, int bestPlan)
    {
        var r = IntroWin;
        var cx = r.Center.X;
        Title(t, r, _text.EnFormat("intro_title", shift.Number));
        Paragraph(t, _text.En("intro_body"), cx, r.Y + 22f, HudLayout.Body, Palette.Named("cream"), r.Width - 28);

        var x = FactoryKeys.Caps(t, r.X + 20, IntroKeysY, "W", "S");
        t.Draw("/", x + 2, IntroKeysY + 1, 6f, Palette.Named("tan"), TextAlign.Center);
        x = FactoryKeys.Caps(t, x + 6, IntroKeysY, "1", "2", "3");
        t.Draw(_text.En("hint_diverter"), x + 4, IntroKeysY + 1, HudLayout.Small, Palette.Named("cream"));
        t.Draw(_text.En("hint_click"), x + 4, IntroKeysY + 11, 5.5f, Palette.Named("tan"));

        var y = IntroKeysY + 34f;
        y = Paragraph(t, _text.En("intro_pay"), cx, y, HudLayout.Small, Palette.Named("tan"), r.Width - 28) + 2f;
        if (bestPlan >= 0)
            t.Draw(_text.EnFormat("intro_best", bestPlan), cx, y, HudLayout.Small, Palette.Gold, TextAlign.Center);

        IntroButtons.DrawText(t);
    }

    // ---------------- Amendment ----------------

    private static Rectangle Slip => new(AmendWin.X + 14, AmendWin.Y + 24, AmendWin.Width - 28, 50);
    private static Rectangle AmendTag => new(Slip.Right - 54, Slip.Bottom - 17, 46, 11);

    public void AmendPixels(SpriteBatch sb, FactoryShift shift)
    {
        var r = AmendWin;
        Window(sb, r);
        _paint.Panel(sb, Slip, PanelStyle.Paper);
        var rule = shift.Memo.Rules.Count > 0 ? shift.Memo.Rules[0] : null;
        if (rule is not null)
        {
            var tag = AmendTag;
            _paint.Rect(sb, tag, BinDark(rule.Bin));
            _paint.Rect(sb, UiPainter.Inset(tag, 1), BinColor(rule.Bin));
            _paint.Rect(sb, tag.X + 1, tag.Y + 1, tag.Width - 2, 1, Palette.Named("ivory") * 0.35f);
        }

        // Pause countdown: the belt restarts by itself when it runs out.
        var total = shift.AmendmentPause;
        var left = total <= 0f ? 0f : Math.Clamp(shift.PauseLeft / total, 0f, 1f);
        var bar = new Rectangle(r.X + 15, Slip.Bottom + 21, r.Width - 30, 3);
        _paint.Rect(sb, bar, Palette.Named("soot"));
        var w = (int)MathF.Round(bar.Width * left);
        _paint.Tab(sb, new Rectangle(bar.X, bar.Y, w, bar.Height), Palette.Named("crimson"), Palette.Named("signalred"), Palette.Named("oxblood"));

        AmendButtons.DrawPixels(sb, _paint);
    }

    public void AmendText(in UiText t, FactoryShift shift)
    {
        var r = AmendWin;
        Title(t, r, _text.En("amend_title"));
        var rule = shift.Memo.Rules.Count > 0 ? shift.Memo.Rules[0] : null;
        if (rule is not null)
        {
            var s = Slip;
            var y = s.Y + 7f;
            foreach (var line in MemoBoard.Wrap(t, rule.En, HudLayout.Body, s.Width - 20))
            {
                t.Draw(line, s.X + 10, y, HudLayout.Body, Palette.Named("ink"), shadow: false);
                y += HudLayout.Body * 1.3f;
            }

            var tag = AmendTag;
            t.Draw(_text.En(BinTextId(rule.Bin)), tag.Center.X, tag.Y + 1.5f, 6.5f, BinSignText(rule.Bin), TextAlign.Center, shadow: false);
        }

        t.Draw(_text.En("amend_note"), r.Center.X, Slip.Bottom + 8, 5.5f, Palette.Named("tan"), TextAlign.Center);
        AmendButtons.DrawText(t);
    }

    // ---------------- Ledger ----------------

    private static Rectangle Payslip => new(LedgerWin.X + 12, LedgerWin.Y + 32, LedgerWin.Width - 24, 136);
    private static Rectangle StampRect => new(Payslip.X + 36, Payslip.Y + 106, Payslip.Width - 72, 22);
    private const int RowStep = 10;

    private static Color StampInk(ShiftLedger ledger) =>
        ledger.Medal is { MinPlan: >= 100 } ? Palette.Named("crimson") : Palette.Named("sepia");

    public void LedgerPixels(SpriteBatch sb, ShiftLedger ledger)
    {
        var r = LedgerWin;
        Window(sb, r);
        var p = Payslip;
        _paint.Panel(sb, p, PanelStyle.Paper);
        _paint.Rect(sb, p.X + 10, p.Y + 82, p.Width - 20, 1, Palette.Named("sepia"));
        _paint.Rect(sb, p.X + 10, p.Y + 84, p.Width - 20, 1, Palette.Named("sepia"));

        if (ledger.Medal is not null)
        {
            var s = StampRect;
            var ink = StampInk(ledger);
            _paint.Outline(sb, s, ink);
            _paint.Outline(sb, UiPainter.Inset(s, 1), ink);
            _paint.Outline(sb, UiPainter.Inset(s, 3), ink * 0.8f);
        }

        LedgerButtons.DrawPixels(sb, _paint);
    }

    public void LedgerText(in UiText t, ShiftLedger ledger, float time)
    {
        var r = LedgerWin;
        Title(t, r, _text.EnFormat("ledger_title", ledger.Shift));
        if (ledger.NewRecord && (int)(time * 3f) % 2 == 0)
            t.Draw(_text.En("record"), r.Right - 10, r.Y + 5.5f, HudLayout.Small, Palette.Named("lamplight"), TextAlign.Right);

        var reason = ledger.Reason switch
        {
            ShiftEndReason.SentHome => "end_senthome",
            ShiftEndReason.WalkedOff => "end_walkedoff",
            _ => "end_timeup"
        };
        t.Draw(_text.En(reason), r.Center.X, r.Y + 20, HudLayout.Small,
            ledger.Reason == ShiftEndReason.TimeUp ? Palette.Named("tan") : Palette.Named("pinklight"), TextAlign.Center);

        var ink = Palette.Named("ink");
        var bad = Palette.Named("crimson");
        var good = Palette.Named("emerald");
        var rows = new (string Id, string Value, Color Color)[]
        {
            ("ledger_sorted", ledger.Correct.ToString(), ink),
            ("ledger_mistakes", ledger.Mistakes.ToString(), ledger.Mistakes > 0 ? bad : ink),
            ("ledger_streak", ledger.BestStreak.ToString(), ink),
            ("ledger_plan", $"{ledger.PlanPercent}%", ledger.PlanPercent >= 100 ? good : ink),
            ("ledger_wages", $"$ {ledger.Wages}", ink),
            ("ledger_fines", $"- $ {ledger.Fines}", ledger.Fines > 0 ? bad : ink),
            ("ledger_bonus", $"+ $ {ledger.Bonus}", ledger.Bonus > 0 ? good : ink)
        };
        var p = Payslip;
        var y = p.Y + 8f;
        foreach (var (id, value, color) in rows)
        {
            t.Draw(_text.En(id), p.X + 12, y, HudLayout.Small, Palette.Named("sepia"), shadow: false);
            t.Draw(value, p.Right - 12, y, HudLayout.Small, color, TextAlign.Right, shadow: false);
            y += RowStep;
        }

        t.Draw(_text.En("ledger_total"), p.X + 12, p.Y + 91, HudLayout.Body + 1, ink, shadow: false);
        t.Draw($"$ {ledger.Total}", p.Right - 12, p.Y + 88, 12f, Palette.Named("brassdark"), TextAlign.Right, shadow: false);

        var s = StampRect;
        if (ledger.Medal is not null)
            t.Draw(ledger.Medal.En.ToUpperInvariant(), s.Center.X, s.Y + 6, 9f, StampInk(ledger), TextAlign.Center, shadow: false);
        else
            t.Draw(_text.En("no_medal"), p.Center.X, s.Y + 8, 5.5f, Palette.Named("sepia"), TextAlign.Center, shadow: false);

        LedgerButtons.DrawText(t);
    }

    /// <summary>Centered wrapped text; returns the y below it.</summary>
    private static float Paragraph(in UiText t, string text, float cx, float y, float size, Color color, float width)
    {
        foreach (var line in MemoBoard.Wrap(t, text, size, width))
        {
            t.Draw(line, cx, y, size, color, TextAlign.Center);
            y += size * 1.3f;
        }

        return y;
    }
}
