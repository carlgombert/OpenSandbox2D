using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>
/// "Sleep until": pick the hour to wake up before lying down. A big clock readout with arrows, and the whole day as
/// a strip of sky colours: click an hour on it, and the stretch you'll sleep through lights up between the "now" and
/// "wake" marks. Scroll or the arrow keys step an hour; Enter sleeps; Esc gets back up. Hosted like a minigame, so
/// the world waits while you choose. <see cref="MinigameOutcome.Won"/> means sleep until <see cref="WakeHour"/>.
/// </summary>
public sealed class SleepScreen : IMinigame
{
    private const int PanelW = 236;
    private const int PanelH = 138;
    private const int Cell = 9;

    private readonly UiPainter _paint;
    private readonly ISfxSink? _sfx;
    private readonly float _now;
    private int _hoverCell = -1;
    private bool _hoverLeft, _hoverRight, _hoverSleep, _hoverCancel;

    public SleepScreen(UiPainter paint, ISfxSink? sfx, float nowHour, int wakeHour)
    {
        _paint = paint;
        _sfx = sfx;
        _now = ((nowHour % 24f) + 24f) % 24f;
        WakeHour = SleepPlan.Wrap(wakeHour);
        _sfx?.Play(WorldSfx.UiOpen);
    }

    /// <summary>The hour picked (0..23).</summary>
    public int WakeHour { get; private set; }

    public int Score => 0;

    private static Rectangle PanelRect => new((HudLayout.W - PanelW) / 2, (HudLayout.H - PanelH) / 2 - 12, PanelW, PanelH);
    private static Rectangle ReadoutRect => new(PanelRect.Center.X - 38, PanelRect.Y + 20, 76, 24);
    private static Rectangle LeftRect => new(ReadoutRect.X - 22, ReadoutRect.Y + 3, 16, 18);
    private static Rectangle RightRect => new(ReadoutRect.Right + 6, ReadoutRect.Y + 3, 16, 18);
    private static Rectangle StripRect => new(PanelRect.Center.X - Cell * 12, PanelRect.Y + 70, Cell * 24, 14);
    private static Rectangle CancelRect => new(PanelRect.X + 12, PanelRect.Bottom - 26, 72, 18);
    private static Rectangle SleepRect => new(PanelRect.Right - 84, PanelRect.Bottom - 26, 72, 18);

    private static Rectangle CellRect(int hour) => new(StripRect.X + hour * Cell, StripRect.Y, Cell, StripRect.Height);

    public MinigameOutcome Update(in PlayerIntent intent, float dt)
    {
        var ui = UiInput.From(intent);
        _hoverLeft = ui.Over(LeftRect);
        _hoverRight = ui.Over(RightRect);
        _hoverSleep = ui.Over(SleepRect);
        _hoverCancel = ui.Over(CancelRect);
        _hoverCell = -1;
        for (var h = 0; h < 24; h++)
        {
            if (ui.Over(CellRect(h)))
                _hoverCell = h;
        }

        if (intent.Cancel || ui.Clicked(CancelRect))
        {
            _sfx?.Play(WorldSfx.UiClose);
            return MinigameOutcome.Quit;
        }

        if (ui.Clicked(SleepRect) || (intent.Confirm && !ui.Click))
            return MinigameOutcome.Won;

        var step = 0;
        if (ui.Clicked(LeftRect))
            step = -1;
        else if (ui.Clicked(RightRect))
            step = 1;
        else if (ui.Wheel != 0)
            step = Math.Sign(ui.Wheel);
        else if (intent.NavX != 0)
            step = Math.Sign(intent.NavX);
        else if (intent.NavY != 0)
            step = -Math.Sign(intent.NavY);

        if (step != 0)
            SetWake(WakeHour + step);
        else if (ui.Click && _hoverCell >= 0)
            SetWake(_hoverCell);
        return MinigameOutcome.Running;
    }

    private void SetWake(int hour)
    {
        var h = SleepPlan.Wrap(hour);
        if (h == WakeHour)
            return;
        WakeHour = h;
        _sfx?.Play(WorldSfx.UiClick, 0.6f);
    }

    /// <summary>The sky at each hour of the day.</summary>
    private static Color Sky(int hour) => Palette.Named(hour switch
    {
        <= 4 => "night",
        5 => "twilight",
        6 => "dawn",
        7 => "afterglow",
        <= 16 => "sky",
        17 => "skymid",
        18 => "sunset",
        19 => "dusk",
        20 => "twilight",
        _ => "night"
    });

    /// <summary>Is <paramref name="hour"/> slept through (after now, up to and including the wake hour)?</summary>
    private bool Asleep(int hour)
    {
        var start = (int)MathF.Floor(_now);
        var span = (int)MathF.Ceiling(SleepPlan.HoursOfSleep(_now, WakeHour));
        for (var i = 1; i <= span; i++)
        {
            if (SleepPlan.Wrap(start + i) == hour)
                return true;
        }

        return false;
    }

    public void DrawPixels(SpriteBatch sb)
    {
        var r = PanelRect;
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.45f);
        _paint.Panel(sb, r);
        _paint.Header(sb, r);

        // the readout: a bedside clock
        var ro = ReadoutRect;
        _paint.Rect(sb, ro, Palette.Named("void"));
        _paint.Outline(sb, UiPainter.Inset(ro, -1), Palette.Named("steeldark"));
        _paint.Rect(sb, ro.X + 1, ro.Y + 1, ro.Width - 2, 1, Palette.Named("graphite"));
        _paint.ArrowButton(sb, LeftRect, true, true, _hoverLeft);
        _paint.ArrowButton(sb, RightRect, false, true, _hoverRight);

        // the day strip
        var strip = StripRect;
        _paint.Rect(sb, UiPainter.Inset(strip, -2), Palette.Named("soot"));
        for (var h = 0; h < 24; h++)
        {
            var c = CellRect(h);
            _paint.Rect(sb, c, Sky(h));
            if (Asleep(h))
            {
                _paint.Rect(sb, c, Palette.Named("void") * 0.45f);
                _paint.Rect(sb, c.X, c.Y, c.Width, 2, Palette.Gold);
            }

            if (h % 6 == 0 && h > 0)
                _paint.Rect(sb, c.X, c.Bottom, 1, 2, Palette.Named("ash"));
        }

        if (_hoverCell >= 0)
            _paint.Outline(sb, CellRect(_hoverCell), Palette.Paper);
        var wake = CellRect(WakeHour);
        _paint.Outline(sb, UiPainter.Inset(wake, -1), Palette.Gold);
        // wake marker: a little gold pin under the strip
        _paint.Rect(sb, wake.Center.X - 1, strip.Bottom + 2, 3, 1, Palette.Gold);
        _paint.Rect(sb, wake.Center.X, strip.Bottom + 3, 1, 2, Palette.Gold);
        // now marker: a pale tick above the strip, at the exact minute
        var nowX = strip.X + (int)MathF.Round(_now * Cell);
        _paint.Rect(sb, nowX, strip.Y - 4, 1, 4, Palette.Paper);
        _paint.Rect(sb, nowX - 1, strip.Y - 5, 3, 1, Palette.Paper);

        _paint.Button(sb, CancelRect, true, _hoverCancel);
        _paint.Button(sb, SleepRect, true, _hoverSleep);
    }

    public void DrawText(in UiText t)
    {
        var r = PanelRect;
        t.Draw("SLEEP UNTIL", r.Center.X, r.Y + 5f, HudLayout.Title - 1f, Palette.Paper, TextAlign.Center);
        var ro = ReadoutRect;
        t.Draw(SleepPlan.Clock(WakeHour), ro.Center.X, ro.Y + 6f, HudLayout.Title + 3f, Palette.Named("neongreen"), TextAlign.Center);
        t.Draw($"{SleepPlan.DurationLabel(_now, WakeHour)}, waking {SleepPlan.WhenLabel(_now, WakeHour)}",
            r.Center.X, ro.Bottom + 6f, HudLayout.Small, Palette.Named("fog"), TextAlign.Center);

        var strip = StripRect;
        var nowX = strip.X + _now * Cell;
        t.Draw("now", nowX, strip.Y - 12f, HudLayout.Tiny, Palette.Paper, TextAlign.Center);
        foreach (var h in new[] { 0, 6, 12, 18 })
            t.Draw($"{h:00}", strip.X + h * Cell + (h == 0 ? 4f : 0f), strip.Bottom + 6f, HudLayout.Tiny, Palette.Named("ash"), TextAlign.Center);
        t.Draw("24", strip.Right - 4f, strip.Bottom + 6f, HudLayout.Tiny, Palette.Named("ash"), TextAlign.Center);

        t.Draw("STAY UP", CancelRect.Center.X, CancelRect.Y + 6f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("SLEEP", SleepRect.Center.X, SleepRect.Y + 6f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("Click an hour, or scroll. Enter to sleep.", r.Center.X, StripRect.Bottom + 15f, HudLayout.Tiny,
            Palette.Named("ash"), TextAlign.Center);
    }
}
