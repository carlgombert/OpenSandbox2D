using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Minigames;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>
/// The dial, up close: a combination safe played by ear. Drag the dial round (or use the wheel, A/D, arrows),
/// watch the stethoscope trace and listen to the ticks get louder, then press <b>Set</b> when it peaks.
/// Mouse first; Space/Enter sets, Esc steps away. The world keeps running behind it (in the bank the police
/// do not wait), so <see cref="Noise"/> lets gunfire muddy the trace.
/// </summary>
public sealed class SafeScreen : IMinigame
{
    private const int PanelW = 300;
    private const int PanelH = 172;
    private const int DialR = 54;
    private const float KeyTurnSpeed = 16f;
    private const float FineTurnSpeed = 4f;

    private readonly UiPainter _paint;
    private readonly ISfxSink? _sfx;
    private readonly Random _rng = new(640);
    private Texture2D? _face;
    private SafeLock? _lock;
    private string _title = "";
    private string _hint = "";
    private bool _dragging;
    private float _dragAngle;
    private float _clock;
    private float _setFlash;
    private float _jamFlash;
    private float _wavePhase;
    private bool _wasOnTarget;
    private bool _hoverSet;
    private bool _hoverLeave;

    public SafeScreen(UiPainter paint, ISfxSink? sfx)
    {
        _paint = paint;
        _sfx = sfx;
    }

    public bool IsOpen => _lock is not null;
    public int Score => 0;
    public SafeLock? Lock => _lock;

    /// <summary>0..1 of outside noise (gunfire, alarms) that muddies the trace.</summary>
    public float Noise { get; set; }

    /// <summary>Extra line under the hint (the police clock in the bank).</summary>
    public string? StatusEn { get; set; }

    private static Rectangle PanelRect => new((HudLayout.W - PanelW) / 2, 34, PanelW, PanelH);
    private static Point DialCenter => new(PanelRect.X + 18 + DialR, PanelRect.Y + 26 + DialR);
    private static Rectangle ScopeRect => new(PanelRect.X + 150, PanelRect.Y + 28, 136, 44);
    private static Rectangle SetRect => new(PanelRect.X + 150, PanelRect.Bottom - 30, 72, 20);
    private static Rectangle LeaveRect => new(PanelRect.X + 228, PanelRect.Bottom - 30, 58, 20);

    public void Open(SafeLock safeLock, string title, string hint)
    {
        _lock = safeLock;
        _title = title;
        _hint = hint;
        _dragging = false;
        _setFlash = 0f;
        _jamFlash = 0f;
        _wasOnTarget = safeLock.OnTarget;
        _sfx?.Play(WorldSfx.UiOpen);
    }

    public void Close() => _lock = null;

    public void DebugStage(float seconds)
    {
        if (_lock is not { } safe || seconds <= 0f)
            return;
        // set the first wheel, then park the dial a couple of numbers short of the second so the trace is hot
        safe.Preset(1);
        var target = safe.Combination[Math.Min(1, safe.WheelCount - 1)];
        safe.Turn(((target - 2 - safe.Value) % safe.DialSize + safe.DialSize) % safe.DialSize);
        _clock = seconds;
        _wavePhase = seconds * 12f;
    }

    public MinigameOutcome Update(in PlayerIntent intent, float dt)
    {
        if (_lock is not { } safe)
            return MinigameOutcome.Quit;
        _clock += dt;
        _setFlash = MathF.Max(0f, _setFlash - dt);
        _jamFlash = MathF.Max(0f, _jamFlash - dt);
        _wavePhase += dt * (6f + safe.Signal * 18f);
        safe.Update(dt);

        var ui = UiInput.From(intent);
        _hoverSet = ui.Over(SetRect);
        _hoverLeave = ui.Over(LeaveRect);

        if (intent.Cancel || ui.Clicked(LeaveRect))
        {
            _sfx?.Play(WorldSfx.UiClose);
            _lock = null;
            return MinigameOutcome.Quit;
        }

        // --- turning: drag round the centre, the wheel, or keys (Shift for fine)
        var turn = 0f;
        var c = DialCenter;
        if (ui.Active && ui.Click && Hypot(ui.X - c.X, ui.Y - c.Y) <= DialR + 6)
        {
            _dragging = true;
            _dragAngle = MathF.Atan2(ui.Y - c.Y, ui.X - c.X);
        }

        if (_dragging && (!intent.Hold || !ui.Active))
            _dragging = false;
        if (_dragging)
        {
            var a = MathF.Atan2(ui.Y - c.Y, ui.X - c.X);
            var d = a - _dragAngle;
            if (d > MathF.PI) d -= MathF.Tau;
            if (d < -MathF.PI) d += MathF.Tau;
            _dragAngle = a;
            turn -= d / MathF.Tau * safe.DialSize;
        }

        turn -= ui.Wheel;
        var keys = intent.MoveX != 0 ? intent.MoveX : intent.NavX;
        if (keys != 0)
            turn += keys * (intent.Sprint ? FineTurnSpeed : KeyTurnSpeed) * dt;

        if (turn != 0f)
        {
            var ticks = safe.Turn(turn);
            if (ticks > 0)
                Tick(safe);
        }

        if (safe.OnTarget && !_wasOnTarget)
            _sfx?.Play("safe_click", 0.55f + 0.35f * (1f - Noise), -0.1f);
        _wasOnTarget = safe.OnTarget;

        // --- setting
        var setPressed = ui.Clicked(SetRect) || (intent.Confirm && !ui.Click);
        if (setPressed)
        {
            switch (safe.TrySet())
            {
                case SafeSetResult.WheelSet:
                    _setFlash = 0.5f;
                    _sfx?.Play("safe_set");
                    break;
                case SafeSetResult.Jammed:
                    _jamFlash = safe.JamSeconds;
                    _sfx?.Play("safe_jam");
                    break;
                case SafeSetResult.Opened:
                    _sfx?.Play("safe_set");
                    _sfx?.Play("safe_open");
                    _lock = null;
                    return MinigameOutcome.Won;
            }
        }

        return MinigameOutcome.Running;
    }

    private void Tick(SafeLock safe)
    {
        var s = Math.Clamp(safe.Signal - Noise * 0.25f * (float)_rng.NextDouble(), 0f, 1f);
        _sfx?.Play("safe_tick", 0.18f + s * 0.55f, -0.35f + s * 0.55f);
    }

    // ------------------------------------------------------------------ drawing

    public void DrawPixels(SpriteBatch sb)
    {
        if (_lock is not { } safe)
            return;
        var r = PanelRect;
        // dim the world a little; the safe is what matters now
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.35f);
        _paint.Panel(sb, r);
        _paint.Header(sb, r);

        DrawDial(sb, safe);
        DrawScope(sb, safe);
        DrawWheels(sb, safe);
        _paint.Button(sb, SetRect, !safe.IsJammed, _hoverSet);
        _paint.Button(sb, LeaveRect, true, _hoverLeave);
    }

    private void DrawDial(SpriteBatch sb, SafeLock safe)
    {
        var c = DialCenter;
        _face ??= BuildFace(sb.GraphicsDevice);
        sb.Draw(_face, new Vector2(c.X - _face.Width / 2, c.Y - _face.Height / 2), Color.White);

        var steelLight = Palette.Named("steelight");
        var steelDark = Palette.Named("steeldark");
        var chrome = Palette.Named("chrome");
        // ticks round the ring: they rotate with the dial, the index mark stays at the top
        for (var i = 0; i < safe.DialSize; i++)
        {
            var a = (i - safe.Value) / safe.DialSize * MathF.Tau;
            var major = i % 10 == 0;
            var mid = i % 5 == 0;
            var len = major ? 7 : mid ? 5 : 3;
            var (sx, sy) = (MathF.Sin(a), -MathF.Cos(a));
            for (var k = 0; k < len; k++)
            {
                var rr = DialR - 6 - k;
                var px = (int)MathF.Round(c.X + sx * rr);
                var py = (int)MathF.Round(c.Y + sy * rr);
                _paint.Rect(sb, px, py, 1, 1, major ? chrome : mid ? steelLight : steelDark);
            }
        }

        // the knob's grip notches turn with it
        for (var n = 0; n < 12; n++)
        {
            var a = (n / 12f - safe.Value / safe.DialSize) * MathF.Tau;
            var px = (int)MathF.Round(c.X + MathF.Sin(a) * 17);
            var py = (int)MathF.Round(c.Y - MathF.Cos(a) * 17);
            _paint.Rect(sb, px - 1, py - 1, 2, 2, Palette.Named("soot"));
        }

        // a small dark window in the knob for the reading
        _paint.Rect(sb, c.X - 9, c.Y - 5, 19, 11, Palette.Named("steeldark"));
        _paint.Rect(sb, c.X - 8, c.Y - 4, 17, 9, Palette.Named("void"));

        // index mark at the top: red, white when the wheel catches
        var hot = safe.OnTarget;
        var mark = _jamFlash > 0f ? Palette.Named("ochre") : hot ? Palette.White : Palette.Named("signalred");
        _paint.Rect(sb, c.X - 2, c.Y - DialR - 5, 5, 2, mark);
        _paint.Rect(sb, c.X - 1, c.Y - DialR - 3, 3, 2, mark);
        _paint.Rect(sb, c.X, c.Y - DialR - 1, 1, 2, mark);
    }

    private void DrawScope(SpriteBatch sb, SafeLock safe)
    {
        var s = ScopeRect;
        _paint.Rect(sb, s, Palette.Named("void"));
        _paint.Outline(sb, UiPainter.Inset(s, -1), Palette.Named("gunmetal"));
        // grid
        var grid = Palette.Named("abyss");
        for (var x = s.X + 8; x < s.Right; x += 12)
            _paint.Rect(sb, x, s.Y + 1, 1, s.Height - 2, grid);
        _paint.Rect(sb, s.X + 1, s.Center.Y, s.Width - 2, 1, grid);

        // the trace: amplitude is the wheel pack's noise, sharper and taller near the number
        var sig = safe.Signal;
        var amp = 2f + sig * sig * (s.Height / 2f - 4f);
        var green = safe.OnTarget ? Palette.Named("neongreen") : Palette.Named("signalgreen");
        if (_jamFlash > 0f)
            green = Palette.Named("ochre");
        var prevY = s.Center.Y;
        for (var x = 1; x < s.Width - 1; x++)
        {
            var t = x * (0.25f + sig * 0.35f) + _wavePhase;
            var y = MathF.Sin(t) * amp * (0.6f + 0.4f * MathF.Sin(t * 0.37f));
            y += ((float)_rng.NextDouble() - 0.5f) * (1.5f + Noise * 10f);
            var py = (int)Math.Clamp(s.Center.Y + y, s.Y + 1, s.Bottom - 2);
            var top = Math.Min(prevY, py);
            var h = Math.Abs(prevY - py) + 1;
            _paint.Rect(sb, s.X + x, top, 1, h, green);
            prevY = py;
        }
    }

    private void DrawWheels(SpriteBatch sb, SafeLock safe)
    {
        var x0 = ScopeRect.X;
        var y0 = ScopeRect.Bottom + 16;
        for (var i = 0; i < safe.WheelCount; i++)
        {
            var box = new Rectangle(x0 + i * 22, y0, 18, 18);
            var set = safe.IsWheelSet(i);
            var current = i == safe.CurrentWheel;
            _paint.SlotBox(sb, box, set ? SlotLook.Selected : SlotLook.Normal);
            if (set)
            {
                _paint.Rect(sb, box.X + 4, box.Y + 8, 3, 3, Palette.Named("emerald"));
                _paint.Rect(sb, box.X + 7, box.Y + 6, 3, 3, Palette.Named("emerald"));
                _paint.Rect(sb, box.X + 10, box.Y + 4, 3, 3, Palette.Named("emerald"));
            }
            else if (current && ((int)(_clock * 3f) & 1) == 0)
            {
                _paint.Outline(sb, UiPainter.Inset(box, 2), Palette.Named("signalyellow"));
            }
        }
    }

    public void DrawText(in UiText t)
    {
        if (_lock is not { } safe)
            return;
        var r = PanelRect;
        t.Draw(_title, r.Center.X, r.Y + 5f, HudLayout.Title - 1f, Palette.Paper, TextAlign.Center);

        // numbers on the ring every ten, rotating with the dial
        var c = DialCenter;
        for (var i = 0; i < safe.DialSize; i += 10)
        {
            var a = (i - safe.Value) / safe.DialSize * MathF.Tau;
            var rr = DialR - 20;
            var x = c.X + MathF.Sin(a) * rr;
            var y = c.Y - MathF.Cos(a) * rr - 3.5f;
            var top = MathF.Cos(a) > 0.96f;
            t.Draw(i.ToString(), x, y, HudLayout.Small, top ? Palette.White : Palette.Named("silver"), TextAlign.Center);
        }

        t.Draw(safe.Reading.ToString("00"), c.X + 0.5f, c.Y - 3.5f, HudLayout.Small, Palette.Named("lamplight"), TextAlign.Center);

        var s = ScopeRect;
        t.Draw("LISTEN", s.X, s.Y - 9f, HudLayout.Tiny, Palette.Named("silver"));
        var state = safe.IsJammed ? "JAMMED" : safe.OnTarget ? "IT CAUGHT" : safe.Signal > 0.55f ? "close" : "";
        var stateCol = safe.IsJammed ? Palette.Named("ochre") : safe.OnTarget ? Palette.Named("neongreen") : Palette.Named("silver");
        t.Draw(state, s.Right, s.Y - 9f, HudLayout.Tiny, stateCol, TextAlign.Right);
        t.Draw($"WHEELS {Math.Min(safe.CurrentWheel, safe.WheelCount)}/{safe.WheelCount}", s.X, s.Bottom + 6f, HudLayout.Tiny, Palette.Named("silver"));

        var lines = t.Wrap(_hint, HudLayout.Tiny + 0.5f, s.Width);
        var hy = s.Bottom + 40f;
        foreach (var line in lines.Take(3))
        {
            t.Draw(line, s.X, hy, HudLayout.Tiny + 0.5f, Palette.Named("cream"));
            hy += 7f;
        }

        if (!string.IsNullOrEmpty(StatusEn))
            t.Draw(StatusEn, s.X, hy + 1f, HudLayout.Tiny + 0.5f, Palette.Named("coral"));

        t.Draw("SET", SetRect.Center.X, SetRect.Y + 6f, HudLayout.Body, safe.IsJammed ? Palette.Named("ash") : Palette.Paper, TextAlign.Center);
        t.Draw("STEP AWAY", LeaveRect.Center.X, LeaveRect.Y + 7f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("Drag the dial or use the wheel, A/D (Shift: fine). Set when it catches.", r.Center.X, r.Bottom - 9f,
            HudLayout.Tiny, Palette.Named("ash"), TextAlign.Center);
    }

    /// <summary>The still part of the dial: bezel, ring band, face and knob, shaded from the upper left.</summary>
    private static Texture2D BuildFace(GraphicsDevice gd)
    {
        var size = DialR * 2 + 9;
        var data = new Color[size * size];
        var ctr = size / 2f;
        Color P(string n) => Palette.Named(n);
        var bezel = new[] { P("coal"), P("steeldark"), P("steel"), P("steelight") };
        var ring = new[] { P("soot"), P("graphite"), P("gunsmoke"), P("gunmetal") };
        var face = new[] { P("void"), P("coal"), P("soot"), P("graphite") };
        var knob = new[] { P("steeldark"), P("steel"), P("steelight"), P("chrome") };
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = x + 0.5f - ctr;
                var dy = y + 0.5f - ctr;
                var d = MathF.Sqrt(dx * dx + dy * dy);
                // light from the upper left
                var lit = Math.Clamp(0.5f - (dx + dy) / (DialR * 2.6f), 0f, 1f);
                Color[]? ramp = d <= 15 ? knob : d <= 22 ? face : d <= DialR - 3 ? ring : d <= DialR + 3 ? bezel : null;
                if (ramp is null)
                {
                    data[y * size + x] = Color.Transparent;
                    continue;
                }

                // bevel edges catch the light
                if (ramp == bezel)
                    lit = Math.Clamp(lit + (d > DialR + 1 ? -0.25f : 0.2f), 0f, 1f);
                if (ramp == knob && d > 13)
                    lit = Math.Clamp(lit - 0.3f, 0f, 1f);
                var dither = ((x + y) & 1) == 0 ? 0.08f : -0.08f;
                var idx = (int)Math.Clamp((lit + dither) * ramp.Length, 0, ramp.Length - 1);
                data[y * size + x] = ramp[idx];
            }
        }

        var tex = new Texture2D(gd, size, size);
        tex.SetData(data);
        return tex;
    }

    private static float Hypot(float x, float y) => MathF.Sqrt(x * x + y * y);
}
