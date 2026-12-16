using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Minigames;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>
/// Leg day at the RecWell squat rack. The lifting corner seen from the mirror (you under the bar, eight drawn
/// depths), a framed depth gauge with the green window at the bottom, rep plates and strike sockets, and Carl
/// spotting in the corner. The bar sinks and rises by itself; Space / Enter / a click drives it up. Hit it while
/// the gauge's barbell is in the green. Rules live in <see cref="SquatSet"/>; art in tools/artgen/sprites_squat.py.
/// </summary>
public sealed class SquatScreen : IMinigame
{
    private const int PanelW = 300;
    private const int PanelH = 184;
    private const float EndHold = 1.6f;
    private const int Depths = 8;               // mg_squat_lift_0..7
    private const int LiftX = 24;               // a lift frame's top-left inside the stage (see sprites_squat.py)
    private const int LiftY = 17;
    private const int BarStandY = 37;           // stage row of the bar's top edge standing / at the bottom
    private const int BarBottomY = 64;
    private const int GripDx = 18;              // hands either side of the stage's centre line
    private const int StageMid = 84;
    private static readonly Rectangle FaceCrop = new(10, 4, 44, 44);

    private static readonly string[] GoodBarks =
        { "Depth bro! DEPTH!", "Light weight bro!", "Bet bro, bet!", "That's ass to grass bro!", "Drive! Drive!" };
    private static readonly string[] ShallowBarks =
        { "That's a quarter squat bro.", "Lower bro, that's not a rep.", "Bro. Hit depth." };
    private static readonly string[] MissedBarks = { "Bro you gotta drive!", "Come on bro, push!", "Don't just sit there!" };

    private readonly UiPainter _paint;
    private readonly ISfxSink? _sfx;
    private readonly SquatSet _set;
    private readonly string _title;
    private readonly string _hint;
    private readonly Random _rng;
    private readonly List<Mote> _motes = new();
    private string _bark = "Alright bro, leg day. Get under it. I got you.";
    private string _mood = "carl_neutral";
    private float _barkFlash;
    private float _clock;
    private float _shown;                       // drawn depth: follows the set, but drives up instead of snapping
    private float _shake;
    private float _repFlash;
    private string _pop = "";
    private Color _popColor;
    private float _popTime;
    private float _endTimer = -1f;
    private bool _hoverLeave;

    public SquatScreen(UiPainter paint, ISfxSink? sfx, SquatSet set, string title, string hint, int seed)
    {
        _paint = paint;
        _sfx = sfx;
        _set = set;
        _title = title;
        _hint = hint;
        _rng = new Random(seed);
        _sfx?.Play(WorldSfx.UiOpen);
    }

    public int Score => _set.Score;

    private static Rectangle PanelRect => new((HudLayout.W - PanelW) / 2, 34, PanelW, PanelH);
    private static Rectangle StageRect => new(PanelRect.X + 10, PanelRect.Y + 20, 168, 112);
    private static Rectangle MeterRect => new(PanelRect.X + 191, PanelRect.Y + 25, 10, 102);
    private static int ColumnX => PanelRect.X + 213;
    private static Rectangle FaceRect => new(ColumnX, PanelRect.Y + 85, FaceCrop.Width, FaceCrop.Height);
    private static Rectangle BubbleRect => new(PanelRect.X + 10, PanelRect.Y + 139, PanelW - 20, 17);
    private static Rectangle LeaveRect => new(PanelRect.Right - 74, PanelRect.Bottom - 23, 62, 16);

    public void DebugStage(float seconds)
    {
        // play a few clean reps so the screenshot shows progress, then catch the bar on its way down
        const float step = 1f / 30f;
        var t = 0f;
        while (t < seconds && !_set.Done)
        {
            Tick(step);
            _set.Update(step);
            if (_set.InWindow && _set.Reps < 3)
                OnResult(_set.Press());
            t += step;
        }
    }

    public MinigameOutcome Update(in PlayerIntent intent, float dt)
    {
        Tick(dt);
        if (_endTimer >= 0f)
        {
            _endTimer -= dt;
            if (_endTimer > 0f)
                return MinigameOutcome.Running;
            return _set.Won ? MinigameOutcome.Won : MinigameOutcome.Lost;
        }

        var ui = UiInput.From(intent);
        _hoverLeave = ui.Over(LeaveRect);
        if (intent.Cancel || ui.Clicked(LeaveRect))
        {
            _sfx?.Play(WorldSfx.UiClose);
            return MinigameOutcome.Quit;
        }

        if (intent.Confirm || (ui.Click && !_hoverLeave))
            OnResult(_set.Press());
        OnResult(_set.Update(dt));

        if (_set.Done && _endTimer < 0f)
        {
            _endTimer = EndHold;
            if (_set.Won)
            {
                Say("BRO. That's a leg day. That's a LEG DAY.", "carl_happy");
                Pop("LEG DAY!", "gold", 1.6f);
                _sfx?.Play("keypad_ok");
            }
            else
            {
                Say("Rack it, rack it. Breathe bro. We go again.", "carl_worried");
                Pop("RACKED", "coral", 1.6f);
                _sfx?.Play("impact", 0.8f, -0.6f);
            }
        }

        return MinigameOutcome.Running;
    }

    /// <summary>Timers and the drawn depth. Sinking follows the set exactly; after a good press it drives up fast.</summary>
    private void Tick(float dt)
    {
        _clock += dt;
        _barkFlash = MathF.Max(0f, _barkFlash - dt);
        _shake = MathF.Max(0f, _shake - dt);
        _repFlash = MathF.Max(0f, _repFlash - dt);
        _popTime = MathF.Max(0f, _popTime - dt);
        var target = _set.Depth01;
        _shown = target >= _shown ? target : MathF.Max(target, _shown - 5f * dt);

        for (var i = _motes.Count - 1; i >= 0; i--)
        {
            var m = _motes[i];
            m.Life -= dt;
            if (m.Life <= 0f)
            {
                _motes.RemoveAt(i);
                continue;
            }

            m.Vy += m.Gravity * dt;
            m.X += m.Vx * dt;
            m.Y += m.Vy * dt;
            _motes[i] = m;
        }

        // the legs are going: sweat starts to fly in the hole late in the set
        if (_set.Reps >= 3 && _shown > 0.7f && _rng.NextDouble() < dt * (0.8 + _set.Reps * 0.25))
            Sweat();
    }

    private void OnResult(RepResult r)
    {
        switch (r)
        {
            case RepResult.Good:
                Say(GoodBarks[_rng.Next(GoodBarks.Length)], "carl_happy");
                Pop("GOOD!", "neongreen", 0.8f);
                Chalk();
                _repFlash = 0.35f;
                _sfx?.Play("impact", 0.55f, 0.3f);
                break;
            case RepResult.Shallow:
                Say(ShallowBarks[_rng.Next(ShallowBarks.Length)], "carl_worried");
                Pop("TOO HIGH", "signalyellow", 0.8f);
                _shake = 0.25f;
                _sfx?.Play("keypad_error", 0.6f);
                break;
            case RepResult.Missed:
                Say(MissedBarks[_rng.Next(MissedBarks.Length)], "carl_worried");
                Pop("MISSED", "signalred", 0.8f);
                _shake = 0.3f;
                _sfx?.Play("keypad_error", 0.6f, -0.2f);
                break;
        }
    }

    private void Say(string line, string mood)
    {
        _bark = line;
        _mood = mood;
        _barkFlash = 0.35f;
    }

    private void Pop(string text, string color, float seconds)
    {
        _pop = text;
        _popColor = Palette.Named(color);
        _popTime = seconds;
    }

    /// <summary>A puff of chalk off both hands as the bar drives up.</summary>
    private void Chalk()
    {
        var y = BarY(_shown);
        foreach (var side in new[] { -1, 1 })
        {
            for (var i = 0; i < 7; i++)
            {
                var a = (float)(_rng.NextDouble() * MathF.Tau);
                var sp = 10f + (float)_rng.NextDouble() * 16f;
                var col = i % 3 == 0 ? "bone" : i % 3 == 1 ? "white" : "mist";
                _motes.Add(new Mote(StageMid + side * GripDx, y, MathF.Cos(a) * sp, MathF.Sin(a) * sp - 8f, -14f,
                    0.45f + (float)_rng.NextDouble() * 0.3f, Palette.Named(col)));
            }
        }
    }

    private void Sweat()
    {
        var headY = BarY(_shown) - 8;
        var side = _rng.Next(2) == 0 ? -1 : 1;
        _motes.Add(new Mote(StageMid + side * 5, headY, side * (12f + (float)_rng.NextDouble() * 10f), -18f, 120f,
            0.6f, Palette.Named(_rng.Next(2) == 0 ? "sky" : "frost")));
    }

    private static int BarY(float d) => BarStandY + (int)MathF.Round((BarBottomY - BarStandY) * d);

    private Point Shake => _shake > 0f ? new Point(((int)(_clock * 40f) & 1) == 0 ? 1 : -1, 0) : Point.Zero;

    // ------------------------------------------------------------------ pixels

    public void DrawPixels(SpriteBatch sb)
    {
        var r = PanelRect;
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.35f);
        _paint.Panel(sb, r);
        _paint.Header(sb, r);
        DrawStage(sb);
        DrawMeter(sb);
        DrawTally(sb);
        DrawCarl(sb);
        DrawBubble(sb);
        _paint.Button(sb, LeaveRect, true, _hoverLeave);
    }

    private void DrawStage(SpriteBatch sb)
    {
        var s = StageRect;
        Bevel(sb, s);
        var o = Shake;
        _paint.Sprite(sb, "mg_squat_stage", s.X, s.Y);

        // fatigue: the bottom of a late rep shakes
        var tremble = _set.Reps >= 3 && _shown > 0.6f && ((int)(_clock * 22f) & 1) == 1 ? 1 : 0;
        var frame = Math.Clamp((int)MathF.Round(_shown * (Depths - 1)), 0, Depths - 1);
        _paint.Sprite(sb, $"mg_squat_lift_{frame}", s.X + LiftX + o.X + tremble, s.Y + LiftY);

        foreach (var m in _motes)
        {
            var a = Math.Clamp(m.Life / m.Max, 0f, 1f);
            var x = s.X + (int)MathF.Round(m.X) + o.X;
            var y = s.Y + (int)MathF.Round(m.Y);
            if (s.Contains(x, y))
                _paint.Rect(sb, x, y, 1, m.Gravity > 0f ? 2 : 1, m.Color * a);
        }

        if (_set.Done)
            _paint.Rect(sb, s, (_set.Won ? Palette.Named("gold") : Palette.Named("oxblood")) * 0.18f);
    }

    /// <summary>The depth gauge: a riveted steel frame, a dark track that deepens toward the floor, the green
    /// window at the bottom, and a little barbell riding the bar's depth.</summary>
    private void DrawMeter(SpriteBatch sb)
    {
        var m = MeterRect;
        var ink = Palette.Named("ink");
        var f = UiPainter.Inset(m, -4);
        _paint.Rect(sb, f, ink);
        var steel = UiPainter.Inset(f, 1);
        _paint.Rect(sb, steel, Palette.Named("steel"));
        _paint.Rect(sb, steel.X, steel.Y, steel.Width, 1, Palette.Named("steelight"));
        _paint.Rect(sb, steel.X, steel.Y, 1, steel.Height, Palette.Named("steelight"));
        _paint.Rect(sb, steel.X, steel.Bottom - 1, steel.Width, 1, Palette.Named("irondark"));
        _paint.Rect(sb, steel.Right - 1, steel.Y, 1, steel.Height, Palette.Named("irondark"));
        foreach (var (rx, ry) in new[] { (steel.X + 1, steel.Y + 1), (steel.Right - 2, steel.Y + 1),
                     (steel.X + 1, steel.Bottom - 2), (steel.Right - 2, steel.Bottom - 2) })
            _paint.Rect(sb, rx, ry, 1, 1, Palette.Named("chrome"));
        _paint.Rect(sb, UiPainter.Inset(m, -1), ink);

        // track: four bands, each seam dithered into the one above
        string[] bands = { "gunmetal", "graphite", "soot", "coal" };
        var bandH = m.Height / bands.Length;
        for (var b = 0; b < bands.Length; b++)
        {
            var y = m.Y + b * bandH;
            var h = b == bands.Length - 1 ? m.Bottom - y : bandH;
            _paint.Rect(sb, m.X, y, m.Width, h, Palette.Named(bands[b]));
            if (b > 0)
            {
                for (var i = 0; i < m.Width; i += 2)
                    _paint.Rect(sb, m.X + i + (b % 2), y, 1, 1, Palette.Named(bands[b - 1]));
            }
        }

        for (var i = 1; i < 10; i++)                                                 // depth ticks
            _paint.Rect(sb, m.X, m.Y + i * m.Height / 10, i % 5 == 0 ? 3 : 2, 1, Palette.Named("lead"));

        // the window: glows while the bar is in it
        var zoneH = Math.Max(3, (int)MathF.Round(m.Height * _set.Window01));
        var zone = new Rectangle(m.X, m.Bottom - zoneH, m.Width, zoneH);
        var live = _set.InWindow;
        var pulse = live && ((int)(_clock * 12f) & 1) == 0;
        _paint.Rect(sb, zone, live ? Palette.Named("signalgreen") * 0.85f : Palette.Named("jade") * 0.6f);
        _paint.Rect(sb, zone.X, zone.Y, zone.Width, 1, live ? Palette.Named("neongreen") : Palette.Named("emerald"));
        _paint.Rect(sb, zone.X, zone.Y + 1, 1, zone.Height - 1, Palette.Named(live ? "neongreen" : "emerald") * 0.6f);
        if (pulse)
            _paint.Outline(sb, UiPainter.Inset(zone, -1), Palette.Named("neongreen") * 0.7f);
        // a notch on the frame where depth starts
        var ny = zone.Y;
        _paint.Rect(sb, f.Right, ny - 2, 1, 5, ink);
        _paint.Rect(sb, f.Right + 1, ny - 1, 1, 3, ink);
        _paint.Rect(sb, f.Right, ny - 1, 1, 3, Palette.Named(live ? "neongreen" : "emerald"));
        _paint.Rect(sb, f.Right + 1, ny, 1, 1, Palette.Named(live ? "neongreen" : "emerald"));

        // the marker: a tiny barbell, grey once this rep's press is spent
        var my = m.Y + (int)MathF.Round(_shown * (m.Height - 3));
        var spent = _set.PressedThisRep || _set.Resting;
        var bar = spent ? Palette.Named("ash") : Palette.Named("chrome");
        var plate = spent ? Palette.Named("gunsmoke") : Palette.Named("crimson");
        var bx = m.X - 4 + (_shake > 0f ? Shake.X : 0);
        var bw = m.Width + 8;
        _paint.Rect(sb, bx - 1, my - 1, bw + 2, 4, ink);
        _paint.Rect(sb, bx, my, bw, 2, bar);
        _paint.Rect(sb, bx, my + 1, bw, 1, Palette.Named("steel") * (spent ? 0.5f : 1f));
        foreach (var px in new[] { bx + 1, bx + bw - 3 })
        {
            _paint.Rect(sb, px - 1, my - 3, 4, 8, ink);
            _paint.Rect(sb, px, my - 2, 2, 6, plate);
            _paint.Rect(sb, px, my - 2, 1, 6, spent ? Palette.Named("ash") : Palette.Named("signalred"));
        }
    }

    /// <summary>Reps as bumper plates (two rows of four for the default set), strikes as red X sockets.</summary>
    private void DrawTally(SpriteBatch sb)
    {
        var r = PanelRect;
        var perRow = Math.Max(1, (int)MathF.Ceiling(_set.Target / 2f));
        var pitch = Math.Min(14, 78 / perRow);
        for (var i = 0; i < _set.Target; i++)
        {
            var x = ColumnX + (i % perRow) * pitch;
            var y = r.Y + 30 + (i / perRow) * 13;
            var lit = i < _set.Reps;
            var pop = lit && i == _set.Reps - 1 && _repFlash > 0f ? -1 : 0;
            _paint.Sprite(sb, lit ? "mg_squat_rep_on" : "mg_squat_rep_off", x, y + pop);
            if (_set.Won && ((int)(_clock * 8f) + i) % 4 == 0)
                _paint.Rect(sb, x + 2, y + 2, 2, 1, Palette.Named("cream"));
        }

        for (var i = 0; i < _set.MaxStrikes; i++)
            _paint.Sprite(sb, i < _set.Strikes ? "mg_squat_strike_on" : "mg_squat_strike_off", ColumnX + i * 12, r.Y + 68);
    }

    private void DrawCarl(SpriteBatch sb)
    {
        var face = FaceRect;
        var bob = _barkFlash > 0.2f ? -1 : 0;
        _paint.Rect(sb, UiPainter.Inset(face, -2), Palette.Named("ink"));
        _paint.Rect(sb, UiPainter.Inset(face, -1), Palette.Named("brassdark"));
        _paint.Rect(sb, face.X - 1, face.Y - 1, face.Width + 1, 1, Palette.Named("gold"));
        _paint.Rect(sb, face, Palette.Named("soot"));
        _paint.SpriteRegion(sb, _mood, new Rectangle(FaceCrop.X, FaceCrop.Y - bob, FaceCrop.Width, FaceCrop.Height),
            face.X, face.Y, Color.White);
    }

    /// <summary>Carl's speech bubble, its tail pointing up at his face.</summary>
    private void DrawBubble(SpriteBatch sb)
    {
        var b = BubbleRect;
        var ink = Palette.Named("ink");
        var fill = _barkFlash > 0f ? Palette.Named("white") : Palette.Named("paper");
        _paint.Rect(sb, b.X + 2, b.Bottom, b.Width - 2, 1, Palette.Black * 0.4f);
        _paint.Rect(sb, b.X + 1, b.Y, b.Width - 2, b.Height, ink);
        _paint.Rect(sb, b.X, b.Y + 1, b.Width, b.Height - 2, ink);
        _paint.Rect(sb, b.X + 1, b.Y + 1, b.Width - 2, b.Height - 2, fill);
        _paint.Rect(sb, b.X + 1, b.Bottom - 2, b.Width - 2, 1, Palette.Named("linen"));
        // the tail runs from just under the face frame down into the bubble
        var tx = FaceRect.Center.X;
        var top = FaceRect.Bottom + 3;
        var rows = b.Y - top;
        for (var k = 0; k < rows; k++)
        {
            var half = k / 2;
            _paint.Rect(sb, tx - half - 1, top + k, 2 * half + 3, 1, ink);
            if (k > 0)
                _paint.Rect(sb, tx - half, top + k, 2 * half + 1, 1, fill);
        }

        _paint.Rect(sb, tx - rows / 2, b.Y, 2 * (rows / 2) + 1, 1, fill);
    }

    /// <summary>An ink line and a steel bevel round the stage picture.</summary>
    private void Bevel(SpriteBatch sb, Rectangle s)
    {
        var f = UiPainter.Inset(s, -2);
        _paint.Rect(sb, f, Palette.Named("ink"));
        _paint.Rect(sb, f.X + 1, f.Y + 1, f.Width - 2, 1, Palette.Named("steel"));
        _paint.Rect(sb, f.X + 1, f.Y + 1, 1, f.Height - 2, Palette.Named("steel"));
        _paint.Rect(sb, f.X + 1, f.Bottom - 2, f.Width - 2, 1, Palette.Named("irondark"));
        _paint.Rect(sb, f.Right - 2, f.Y + 1, 1, f.Height - 2, Palette.Named("irondark"));
    }

    // ------------------------------------------------------------------ text

    public void DrawText(in UiText t)
    {
        var r = PanelRect;
        t.Draw(_title, r.Center.X, r.Y + 5f, HudLayout.Title - 1f, Palette.Paper, TextAlign.Center);

        var shownRep = Math.Min(_set.Reps + (_set.Done ? 0 : 1), _set.Target);
        t.Draw("REPS", ColumnX, r.Y + 21f, HudLayout.Tiny, Palette.Named("silver"));
        t.Draw($"{_set.Reps}/{_set.Target}", r.Right - 10f, r.Y + 20f, HudLayout.Small, Palette.Named("gold"), TextAlign.Right);
        t.Draw("STRIKES", ColumnX, r.Y + 59f, HudLayout.Tiny, Palette.Named("silver"));
        t.Draw("CARL", FaceRect.Right + 5f, FaceRect.Y + 1f, HudLayout.Small, Palette.Named("gold"));
        t.Draw("spotting", FaceRect.Right + 5f, FaceRect.Y + 9f, HudLayout.Tiny, Palette.Named("ash"));
        if (!_set.Done)
            t.Draw($"rep {shownRep}", FaceRect.Right + 5f, FaceRect.Bottom - 7f, HudLayout.Tiny, Palette.Named("silver"));

        var m = MeterRect;
        t.Draw("DEPTH", m.Center.X + 0.5f, m.Bottom + 6f, HudLayout.Tiny, Palette.Named("silver"), TextAlign.Center);

        var b = BubbleRect;
        t.Draw(_bark, b.X + 6f, b.Y + 5f, HudLayout.Body - 0.5f, Palette.Named("ink"), shadow: false);
        t.Draw(_hint, r.X + 12f, LeaveRect.Y + 5f, HudLayout.Tiny, Palette.Named("ash"));
        t.Draw("RACK IT", LeaveRect.Center.X, LeaveRect.Y + 5f, HudLayout.Small, Palette.Paper, TextAlign.Center);

        if (_popTime > 0f)
        {
            // pops rise off the lifter's head; the end stamp sits big in the middle of the mirror
            var s = StageRect;
            var big = _set.Done;
            var life = big ? 1f : Math.Clamp(_popTime / 0.8f, 0f, 1f);
            var y = big ? s.Y + 14f : s.Y + BarY(_shown) - 22f - (1f - life) * 10f;
            var size = big ? HudLayout.Title + 3f : HudLayout.Body;
            t.Draw(_pop, s.X + StageMid + 1f, y + 1f, size, Palette.Named("ink") * life, TextAlign.Center);
            t.Draw(_pop, s.X + StageMid, y, size, _popColor * MathF.Min(1f, life * 2f), TextAlign.Center);
        }
    }

    private record struct Mote(float X, float Y, float Vx, float Vy, float Gravity, float Life, Color Color)
    {
        public float Max { get; } = Life;
    }
}
