using OpenSandbox2D.Casino;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static OpenSandbox2D.Ui.Factory.FactoryLayout;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>
/// Always-on chrome of the sorting line: the stat plaques along the top, keycaps on the chute signs
/// and the key hints on the control desk. Same plaques and keycaps as the world HUD.
/// </summary>
public sealed class FactoryChrome
{
    private const int PlanBarMax = 150;
    private const string Esc = "Esc";
    private static readonly string[] DiverterKeys = { "W", "S" };
    private static readonly string[] BinKeys = { "1", "2", "3" };

    private readonly UiPainter _paint;
    private readonly CasinoText _text;

    public FactoryChrome(UiPainter paint, CasinoText text)
    {
        _paint = paint;
        _text = text;
    }

    private static Rectangle PlanBar => new(PlanBox.X + 4, PlanBox.Y + 13, PlanBox.Width - 8, 6);
    private static int HintY => Desk.Y + 4;
    private static int HintX => Desk.X + 26;
    private static int EscX => Desk.Right - 96;

    // ---------------- Pixels ----------------

    public void DrawPixels(SpriteBatch sb, FactoryShift shift, SortFx fx, bool hoverLeave, bool working)
    {
        _paint.Button(sb, LeaveRect, true, hoverLeave);

        foreach (var box in new[] { TimeBox, PlanBox, WagesBox, StrikeBox, BankBox })
            _paint.Panel(sb, box, PanelStyle.Plaque);

        PlanPixels(sb, shift);
        BadgePixels(sb, shift, fx);
        StrikePixels(sb, shift);

        for (var b = 0; b < SortBins.Count; b++)
            _paint.KeyCap(sb, BinKeyRect((SortBin)b));

        var x = FactoryKeys.Caps(sb, _paint, HintX, HintY, DiverterKeys);
        FactoryKeys.Caps(sb, _paint, x + 6, HintY, BinKeys);
        if (working)
            FactoryKeys.Caps(sb, _paint, EscX, HintY, Esc);
    }

    private void PlanPixels(SpriteBatch sb, FactoryShift shift)
    {
        var bar = PlanBar;
        _paint.Rect(sb, bar, Palette.Named("soot"));
        _paint.Outline(sb, bar, Palette.Named("coal"));
        var inner = UiPainter.Inset(bar, 1);
        var pct = Math.Min(shift.PlanPercent, PlanBarMax);
        var fill = (int)MathF.Round(inner.Width * pct / (float)PlanBarMax);
        var (body, light) = shift.PlanPercent >= 150 ? (Palette.Named("lamplight"), Palette.Named("ivory"))
            : shift.PlanPercent >= 100 ? (Palette.Named("signalgreen"), Palette.Named("mint"))
            : (Palette.Named("amber"), Palette.Named("honey"));
        _paint.Rect(sb, inner.X, inner.Y, fill, inner.Height, body);
        _paint.Rect(sb, inner.X, inner.Y, fill, 1, light);

        // Notches at 100% (plan) and 125% (bonus).
        foreach (var mark in new[] { 100, 125 })
        {
            var mx = inner.X + (int)MathF.Round(inner.Width * mark / (float)PlanBarMax);
            _paint.Rect(sb, mx, bar.Y - 1, 1, bar.Height + 2, Palette.Named("cream"));
        }
    }

    private void BadgePixels(SpriteBatch sb, FactoryShift shift, SortFx fx)
    {
        var (body, light, dark) = shift.Multiplier switch
        {
            1 => (Palette.Named("graphite"), Palette.Named("gunsmoke"), Palette.Named("soot")),
            2 => (Palette.Named("jade"), Palette.Named("mint"), Palette.Named("thicket")),
            3 => (Palette.Named("amber"), Palette.Named("honey"), Palette.Named("burntorange")),
            _ => (Palette.Named("crimson"), Palette.Named("signalred"), Palette.Named("oxblood"))
        };
        var flash = fx.MultiplierPulse > 0f && (int)(fx.MultiplierPulse * 12f) % 2 == 0;
        var frame = flash ? Palette.Named("white") : shift.Multiplier > 1 ? Palette.Named("lamplight") : Palette.Named("brass");
        _paint.Tab(sb, UiPainter.Inset(Badge, 1), body, light, dark);
        _paint.Outline(sb, Badge, frame);

        if (shift.Multiplier >= shift.MaxMultiplier)
            return;
        var step = Math.Max(1, shift.StreakStepSize);
        var pips = shift.Streak % step;
        var w = step * 5 - 1;
        var x0 = Badge.Center.X - w / 2;
        for (var i = 0; i < step; i++)
            _paint.Rect(sb, x0 + i * 5, Badge.Bottom - 5, 4, 2, i < pips ? Palette.Named("white") : Palette.Black * 0.5f);
    }

    private void StrikePixels(SpriteBatch sb, FactoryShift shift)
    {
        for (var i = 0; i < shift.MaxStrikes; i++)
        {
            var r = StrikeRect(i);
            if (i < shift.Mistakes)
            {
                _paint.Rect(sb, r, Palette.Named("oxblood"));
                _paint.Rect(sb, UiPainter.Inset(r, 1), Palette.Named("signalred"));
                for (var k = 2; k < 7; k++)
                {
                    _paint.Rect(sb, r.X + k, r.Y + k, 1, 1, Palette.Named("white"));
                    _paint.Rect(sb, r.X + 8 - k, r.Y + k, 1, 1, Palette.Named("white"));
                }
            }
            else
            {
                _paint.Rect(sb, r, Palette.Named("gunsmoke"));
                _paint.Rect(sb, UiPainter.Inset(r, 1), Palette.Named("soot"));
                _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 1, Palette.Named("coal"));
            }
        }
    }

    private static Rectangle StrikeRect(int i) => new(StrikeBox.X + 5 + i * 11, StrikeBox.Y + 11, 9, 9);

    // ---------------- Text ----------------

    public void DrawText(in UiText t, FactoryShift shift, int bank, SortFx fx, bool working)
    {
        var label = Palette.Named("tan");
        var value = Palette.Named("cream");
        t.Draw($"{_text.En("leave")} · Esc", LeaveRect.Center.X, LeaveRect.Y + 5, 6.5f, value, TextAlign.Center);

        var remaining = (int)MathF.Ceiling(shift.Remaining);
        var hurry = remaining <= 10 && shift.Phase != ShiftPhase.Over;
        t.Draw(_text.En("time"), TimeBox.X + 5, TimeBox.Y + 3, 5f, label);
        t.Draw($"{remaining / 60}:{remaining % 60:00}", TimeBox.X + 5, TimeBox.Y + 9, 10f, hurry ? Palette.Named("signalred") : value);

        t.Draw(_text.En("plan"), PlanBox.X + 5, PlanBox.Y + 3, 5f, label);
        t.Draw($"{shift.Correct}/{shift.Plan} · {shift.PlanPercent}%", PlanBox.Right - 5, PlanBox.Y + 3, 5f, value, TextAlign.Right);

        t.Draw(_text.En("wages"), WagesBox.X + 5, WagesBox.Y + 3, 5f, label);
        t.Draw($"$ {Math.Max(0, shift.Wages - shift.Fines)}", WagesBox.X + 5, WagesBox.Y + 9, 10f, Palette.Gold);

        t.Draw(_text.EnFormat("multiplier", shift.Multiplier), Badge.Center.X, Badge.Y + 3, 10f, Palette.Named("white"), TextAlign.Center);

        t.Draw(_text.En("reprimands"), StrikeBox.X + 5, StrikeBox.Y + 3, 5f, label);

        t.Draw(_text.En("bank"), BankBox.Right - 5, BankBox.Y + 3, 5f, label, TextAlign.Right);
        t.Draw($"$ {bank}", BankBox.Right - 5, BankBox.Y + 9, 10f, Palette.Gold, TextAlign.Right);

        for (var b = 0; b < SortBins.Count; b++)
        {
            var bin = (SortBin)b;
            var r = BinRect(bin);
            var key = BinKeyRect(bin);
            t.Draw((b + 1).ToString(), key.Center.X, key.Y + 0.8f, 5.5f, Palette.Named("ink"), TextAlign.Center, shadow: false);
            t.Draw(_text.En(BinTextId(bin)), (key.Right + r.Right) / 2f, r.Y + 1.5f, 6.5f, BinSignText(bin), TextAlign.Center, shadow: false);
        }

        DeskText(t, fx, working);
    }

    private void DeskText(in UiText t, SortFx fx, bool working)
    {
        var x = FactoryKeys.Caps(t, HintX, HintY, DiverterKeys);
        x = FactoryKeys.Caps(t, x + 6, HintY, BinKeys);
        t.Draw(_text.En("hint_diverter"), x + 2, HintY + 1, 6f, Palette.Named("cream"));
        t.Draw(_text.En("hint_click"), x + 2, HintY + 11, 5.5f, Palette.Named("tan"));
        t.Draw("/", HintX + 25, HintY + 1, 6f, Palette.Named("tan"), TextAlign.Center);

        if (working)
        {
            var ex = FactoryKeys.Caps(t, EscX, HintY, Esc);
            t.Draw(_text.En("walk_off"), ex + 2, HintY + 1, 6f, Palette.Named("tan"));
        }

        if (fx.MessageTime > 0f && fx.Message is not null)
        {
            var a = Math.Clamp(fx.MessageTime / 0.3f, 0f, 1f);
            t.Draw(fx.Message, Desk.Right - 6, Desk.Bottom - 10, 6f, Palette.Named("pinklight") * a, TextAlign.Right);
        }
    }
}
