using FreeTown.Casino;
using FreeTown.Factory;
using FreeTown.Rendering;
using FreeTown.Ui.Casino;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static FreeTown.Ui.Factory.FactoryLayout;

namespace FreeTown.Ui.Factory;

/// <summary>Top status bar and the intro / amendment / ledger panels over the belt.</summary>
public sealed class FactoryPanels
{
    private const int PlanBarX = 116;
    private const int PlanBarW = 90;
    private const int PlanBarMax = 150;
    private const int StrikeX = 306;
    private static readonly Rectangle Badge = new(262, 5, 34, 19);
    private static readonly Rectangle IntroRect = new(184, 56, 232, 122);
    private static readonly Rectangle AmendRect = new(184, 62, 232, 96);
    private static readonly Rectangle LedgerRect = new(184, 36, 232, 194);

    private readonly CasinoPainter _paint;
    private readonly CasinoText _text;

    public FactoryPanels(CasinoPainter paint, CasinoText text)
    {
        _paint = paint;
        _text = text;
    }

    // ---------------- Top bar ----------------

    public void TopBarPixels(SpriteBatch sb, FactoryShift shift, SortFx fx, bool hoverLeave)
    {
        _paint.Button(sb, LeaveRect, true, hoverLeave);

        var bar = new Rectangle(PlanBarX, 13, PlanBarW, 8);
        _paint.Rect(sb, bar.X, bar.Y, bar.Width, bar.Height, Palette.Named("coal"));
        _paint.Outline(sb, bar, Palette.Named("steeldark"));
        var pct = Math.Min(shift.PlanPercent, PlanBarMax);
        var fill = (int)MathF.Round((bar.Width - 2) * pct / (float)PlanBarMax);
        var color = shift.PlanPercent >= 150 ? Palette.Named("lamplight")
            : shift.PlanPercent >= 100 ? Palette.Named("signalgreen")
            : Palette.Named("amber");
        if (fill > 0)
        {
            _paint.Rect(sb, bar.X + 1, bar.Y + 1, fill, bar.Height - 2, color);
            _paint.Rect(sb, bar.X + 1, bar.Y + 1, fill, 1, Palette.Named("ivory") * 0.4f);
        }

        foreach (var mark in new[] { 100, 125 })
        {
            var mx = bar.X + 1 + (int)MathF.Round((bar.Width - 2) * mark / (float)PlanBarMax);
            _paint.Rect(sb, mx, bar.Y - 1, 1, bar.Height + 2, Palette.Named("paper"));
        }

        var mult = shift.Multiplier;
        var badgeColor = mult switch
        {
            1 => Palette.Named("graphite"),
            2 => Palette.Named("jade"),
            3 => Palette.Named("amber"),
            _ => Palette.Named("signalred")
        };
        var frame = fx.MultiplierPulse > 0f && (int)(fx.MultiplierPulse * 12f) % 2 == 0
            ? Palette.Named("white")
            : Palette.Named("lamplight");
        _paint.Rect(sb, Badge.X, Badge.Y, Badge.Width, Badge.Height, badgeColor);
        _paint.Outline(sb, Badge, frame);
        if (mult < MaxMultiplier(shift))
        {
            var pips = shift.Streak % StreakStep(shift);
            var step = StreakStep(shift);
            for (var i = 0; i < step; i++)
                _paint.Rect(sb, Badge.X + 4 + i * 6, Badge.Bottom - 4, 4, 2, i < pips ? Palette.Named("white") : Palette.Black * 0.5f);
        }

        for (var i = 0; i < shift.MaxStrikes; i++)
        {
            var r = new Rectangle(StrikeX + i * 11, 12, 9, 9);
            if (i < shift.Mistakes)
            {
                _paint.Rect(sb, r.X, r.Y, r.Width, r.Height, Palette.Named("signalred"));
                for (var k = 1; k < 8; k++)
                {
                    _paint.Rect(sb, r.X + k, r.Y + k, 1, 1, Palette.Named("ink"));
                    _paint.Rect(sb, r.X + 8 - k, r.Y + k, 1, 1, Palette.Named("ink"));
                }
            }
            else
            {
                _paint.Outline(sb, r, Palette.Named("gunsmoke"));
            }
        }
    }

    public void TopBarText(in UiText t, FactoryShift shift, int bank)
    {
        var label = Palette.Named("tan");
        t.Draw($"{_text.En("leave")} · Esc", LeaveRect.Center.X, LeaveRect.Y + 4, 7f, Palette.Paper, TextAlign.Center);

        var remaining = (int)MathF.Ceiling(shift.Remaining);
        t.Draw(_text.En("time"), 74, 3, 5f, label);
        t.Draw($"{remaining / 60}:{remaining % 60:00}", 74, 10, 10f,
            remaining <= 10 && shift.Phase != ShiftPhase.Over ? Palette.Named("signalred") : Palette.Paper);

        t.Draw(_text.En("plan"), PlanBarX, 3, 5f, label);
        t.Draw($"{shift.Correct}/{shift.Plan} · {shift.PlanPercent}%", PlanBarX + PlanBarW, 3, 5f, Palette.Paper, TextAlign.Right);

        t.Draw(_text.En("wages"), 218, 3, 5f, label);
        t.Draw($"$ {Math.Max(0, shift.Wages - shift.Fines)}", 218, 10, 10f, Palette.Gold);

        t.Draw(_text.EnFormat("multiplier", shift.Multiplier), Badge.Center.X, Badge.Y + 2, 9f, Palette.Named("white"), TextAlign.Center);

        t.Draw(_text.En("reprimands"), StrikeX, 3, 5f, label);

        t.Draw(_text.En("bank"), 474, 3, 5f, label, TextAlign.Right);
        t.Draw($"$ {bank}", 474, 10, 10f, Palette.Gold, TextAlign.Right);
    }

    // ---------------- Intro ----------------

    public void IntroPixels(SpriteBatch sb) => _paint.Panel(sb, IntroRect, Palette.Named("lamplight"), 0.94f);

    public void IntroText(in UiText t, FactoryShift shift, int bestPlan, float time)
    {
        var r = IntroRect;
        var cx = r.Center.X;
        t.Draw(_text.EnFormat("intro_title", shift.Number), cx, r.Y + 8, 13f, Palette.Named("lamplight"), TextAlign.Center);
        var y = r.Y + 30f;
        y = Paragraph(t, _text.En("intro_body"), cx, y, 7f, Palette.Paper, r.Width - 24) + 6f;
        y = Paragraph(t, _text.En("intro_controls"), cx, y, 6f, Palette.Named("tan"), r.Width - 24) + 4f;
        y = Paragraph(t, _text.En("intro_pay"), cx, y, 6f, Palette.Named("tan"), r.Width - 24) + 6f;
        if (bestPlan >= 0)
            t.Draw(_text.EnFormat("intro_best", bestPlan), cx, y, 6.5f, Palette.Gold, TextAlign.Center);

        var blink = 0.65f + 0.35f * MathF.Sin(time * 5f);
        t.Draw(_text.En("intro_start"), cx, r.Bottom - 17, 8.5f, Palette.Named("lamplight") * blink, TextAlign.Center);
    }

    // ---------------- Amendment ----------------

    public void AmendPixels(SpriteBatch sb, FactoryShift shift, float pauseTotal)
    {
        _paint.Panel(sb, AmendRect, Palette.Named("signalred"), 0.95f);
        var r = AmendRect;
        var left = pauseTotal <= 0f ? 0f : Math.Clamp(shift.PauseLeft / pauseTotal, 0f, 1f);
        var w = r.Width - 20;
        _paint.Rect(sb, r.X + 10, r.Bottom - 8, w, 3, Palette.Named("coal"));
        _paint.Rect(sb, r.X + 10, r.Bottom - 8, (int)MathF.Round(w * left), 3, Palette.Named("signalred"));
    }

    public void AmendText(in UiText t, FactoryShift shift)
    {
        var r = AmendRect;
        var cx = r.Center.X;
        var rule = shift.Memo.Rules.Count > 0 ? shift.Memo.Rules[0] : null;
        t.Draw(_text.En("amend_title"), cx, r.Y + 6, 11f, Palette.Named("signalred"), TextAlign.Center);
        if (rule is null)
            return;

        var y = Paragraph(t, rule.En, cx, r.Y + 24f, 7.5f, Palette.Paper, r.Width - 24) + 2f;
        t.Draw(_text.En(BinTextId(rule.Bin)), cx, y, 9f, BinColor(rule.Bin), TextAlign.Center);
        y += 13f;
        t.Draw(_text.En("amend_note"), cx, y, 5.5f, Palette.Named("tan"), TextAlign.Center);
        t.Draw(_text.En("amend_continue"), cx, r.Bottom - 19, 6.5f, Palette.Named("lamplight"), TextAlign.Center);
    }

    // ---------------- Ledger ----------------

    private static Rectangle StampRect => new(LedgerRect.X + 40, LedgerRect.Y + 140, LedgerRect.Width - 80, 24);

    public void LedgerPixels(SpriteBatch sb, ShiftLedger ledger)
    {
        _paint.Panel(sb, LedgerRect, Palette.Named("lamplight"), 0.95f);
        var r = LedgerRect;
        _paint.Rect(sb, r.X + 12, r.Y + 114, r.Width - 24, 1, Palette.Named("steeldark"));

        if (ledger.Medal is not null)
        {
            var s = StampRect;
            var ink = ledger.Medal.MinPlan >= 100 ? Palette.Named("crimson") : Palette.Named("ash");
            _paint.Rect(sb, s.X, s.Y, s.Width, s.Height, Palette.Named("paper"));
            _paint.Outline(sb, s, ink, 2);
            _paint.Outline(sb, new Rectangle(s.X + 3, s.Y + 3, s.Width - 6, s.Height - 6), ink);
        }
    }

    public void LedgerText(in UiText t, ShiftLedger ledger, float time)
    {
        var r = LedgerRect;
        var cx = r.Center.X;
        t.Draw(_text.EnFormat("ledger_title", ledger.Shift), cx, r.Y + 6, 10f, Palette.Named("lamplight"), TextAlign.Center);
        var reason = ledger.Reason switch
        {
            ShiftEndReason.SentHome => "end_senthome",
            ShiftEndReason.WalkedOff => "end_walkedoff",
            _ => "end_timeup"
        };
        t.Draw(_text.En(reason), cx, r.Y + 20, 6f, ledger.Reason == ShiftEndReason.TimeUp ? Palette.Named("tan") : Palette.Named("pinklight"), TextAlign.Center);

        var rows = new (string Id, string Value, Color Color)[]
        {
            ("ledger_sorted", ledger.Correct.ToString(), Palette.Paper),
            ("ledger_mistakes", ledger.Mistakes.ToString(), ledger.Mistakes > 0 ? Palette.Named("pinklight") : Palette.Paper),
            ("ledger_streak", ledger.BestStreak.ToString(), Palette.Paper),
            ("ledger_plan", $"{ledger.PlanPercent}%", ledger.PlanPercent >= 100 ? Palette.Named("signalgreen") : Palette.Paper),
            ("ledger_wages", $"$ {ledger.Wages}", Palette.Paper),
            ("ledger_fines", $"- $ {ledger.Fines}", ledger.Fines > 0 ? Palette.Named("pinklight") : Palette.Paper),
            ("ledger_bonus", $"+ $ {ledger.Bonus}", ledger.Bonus > 0 ? Palette.Named("signalgreen") : Palette.Paper)
        };
        var y = r.Y + 34f;
        foreach (var (id, value, color) in rows)
        {
            t.Draw(_text.En(id), r.X + 16, y, 6.5f, Palette.Named("tan"));
            t.Draw(value, r.Right - 16, y, 7f, color, TextAlign.Right);
            y += 11f;
        }

        t.Draw(_text.En("ledger_total"), r.X + 16, r.Y + 120, 8f, Palette.Paper);
        t.Draw($"$ {ledger.Total}", r.Right - 16, r.Y + 117, 12f, Palette.Gold, TextAlign.Right);

        if (ledger.Medal is not null)
        {
            var s = StampRect;
            var ink = ledger.Medal.MinPlan >= 100 ? Palette.Named("crimson") : Palette.Named("ash");
            t.Draw(ledger.Medal.En.ToUpperInvariant(), s.Center.X, s.Y + 6, 9f, ink, TextAlign.Center, shadow: false);
        }
        else
        {
            t.Draw(_text.En("no_medal"), cx, StampRect.Y + 8, 6f, Palette.Named("ash"), TextAlign.Center);
        }

        if (ledger.NewRecord && (int)(time * 3f) % 2 == 0)
            t.Draw(_text.En("record"), cx, StampRect.Bottom + 3, 6.5f, Palette.Named("lamplight"), TextAlign.Center);

        t.Draw($"{_text.En("ledger_again")}   ·   {_text.En("ledger_leave")}", cx, r.Bottom - 13, 6f, Palette.Named("lamplight"), TextAlign.Center);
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

    private static int StreakStep(FactoryShift shift) => Math.Max(1, shift.StreakStepSize);
    private static int MaxMultiplier(FactoryShift shift) => shift.MaxMultiplier;
}
