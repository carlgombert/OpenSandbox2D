using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>
/// Holding a place in the Registry queue for somebody who pays by the hour. The line shuffles toward the window;
/// every few seconds somebody drifts up to the gap in front of you. Folder under the arm: a queue-jumper, so
/// STEP UP and close the gap. A question mark: a pensioner asking if this is the line for Window 7, and stepping
/// up on her makes the whole queue turn on you. Reach the window before the lunch shutter comes down.
/// </summary>
public sealed class QueueScreen : IMinigame
{
    private const int PanelW = 320;
    private const int PanelH = 170;
    private const int Pitch = 22;

    private enum Kind { Cutter, Asker }

    private sealed class Walker
    {
        public Kind Kind;
        public float T;          // 0..1 walk-up progress; at 1 they act
        public float Leave = -1; // seconds left walking off
        public int Coat;
        public bool Blocked;
    }

    private readonly UiPainter _paint;
    private readonly ISfxSink? _sfx;
    private readonly Random _rng;
    private readonly string _title;
    private readonly string _window;
    private readonly float _limit;
    private readonly float _serveEvery;
    private int _place;
    private float _clock;
    private float _serveTimer;
    private float _spawnTimer = 2.2f;
    private float _stun;
    private float _shuffle;
    private Walker? _walker;
    private string _bark = "";
    private float _barkTimer;
    private bool _hoverStep;
    private bool _hoverLeave;
    private float _end = -1f;
    private bool _won;
    private int _score;
    private readonly int[] _coats;

    private static readonly string[] CoatColors = { "navy", "oxblood", "olive", "umber", "slate", "wine", "storm", "sepia", "mossdark" };
    private static readonly string[] CutLines = { "I was here before.", "I only need a stamp.", "My friend is in front." };
    private static readonly string[] AskLines = { "Is this the line for 7?", "Who is last, dear?", "Does 7 do pensions?" };

    public QueueScreen(UiPainter paint, ISfxSink? sfx, string title, string window, int startPlace, float seconds,
        float serveEvery, int seed)
    {
        _paint = paint;
        _sfx = sfx;
        _title = title;
        _window = window;
        _place = Math.Max(2, startPlace);
        _limit = seconds;
        _serveEvery = serveEvery;
        _serveTimer = serveEvery;
        _rng = new Random(seed);
        _coats = Enumerable.Range(0, 16).Select(_ => _rng.Next(CoatColors.Length)).ToArray();
        _sfx?.Play(WorldSfx.UiOpen);
    }

    public int Score => _score;

    private static Rectangle PanelRect => new((HudLayout.W - PanelW) / 2, 36, PanelW, PanelH);
    private static Rectangle Stage => new(PanelRect.X + 10, PanelRect.Y + 18, PanelW - 20, 100);
    private static Rectangle StepRect => new(PanelRect.X + 10, PanelRect.Bottom - 32, 96, 22);
    private static Rectangle LeaveRect => new(PanelRect.Right - 74, PanelRect.Bottom - 30, 64, 18);
    private int FloorY => Stage.Bottom - 26;
    private int WindowX => Stage.X + 30;
    private float SlotX(int place) => WindowX + 20 + place * Pitch - _shuffle * Pitch;

    public void DebugStage(float seconds)
    {
        if (seconds <= 0f)
            return;
        _clock = MathF.Min(seconds, _limit * 0.5f);
        _walker = new Walker { Kind = Kind.Cutter, T = 0.7f, Coat = 2 };
    }

    public MinigameOutcome Update(in PlayerIntent intent, float dt)
    {
        var ui = UiInput.From(intent);
        _hoverStep = ui.Over(StepRect);
        _hoverLeave = ui.Over(LeaveRect);
        if (_end >= 0f)
        {
            _end -= dt;
            return _end <= 0f ? (_won ? MinigameOutcome.Won : MinigameOutcome.Lost) : MinigameOutcome.Running;
        }

        if (intent.Cancel || ui.Clicked(LeaveRect))
        {
            _sfx?.Play(WorldSfx.UiClose);
            return MinigameOutcome.Quit;
        }

        _clock += dt;
        _stun = MathF.Max(0f, _stun - dt);
        _barkTimer = MathF.Max(0f, _barkTimer - dt);
        _shuffle = MathF.Max(0f, _shuffle - dt * 2.5f);

        // the window serves: everybody moves up a place
        _serveTimer -= dt;
        if (_serveTimer <= 0f)
        {
            _serveTimer = _serveEvery * (0.75f + (float)_rng.NextDouble() * 0.6f);
            _place--;
            _shuffle = 1f;
            _sfx?.Play("keypad_beep", 0.35f, -0.4f);
            if (_place <= 0)
            {
                _won = true;
                _end = 1.2f;
                Bark("Next! Window 7.");
                _sfx?.Play("keypad_ok");
                return MinigameOutcome.Running;
            }
        }

        if (_clock >= _limit)
        {
            _won = false;
            _end = 1.4f;
            Bark("LUNCH. 13:00 to 14:00.");
            _sfx?.Play("roller_door");
            return MinigameOutcome.Running;
        }

        // somebody drifts up to the gap in front of you
        if (_walker is null)
        {
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f && _place > 1)
            {
                _walker = new Walker
                {
                    Kind = _rng.NextDouble() < 0.62 ? Kind.Cutter : Kind.Asker,
                    Coat = _rng.Next(CoatColors.Length)
                };
                _spawnTimer = 2.4f + (float)_rng.NextDouble() * 2.4f;
            }
        }

        var step = (ui.Clicked(StepRect) || (intent.Confirm && !ui.Click)) && _stun <= 0f;
        if (_walker is { } w)
        {
            if (w.Leave >= 0f)
            {
                w.Leave -= dt;
                if (w.Leave <= 0f)
                    _walker = null;
            }
            else
            {
                w.T += dt / (w.Kind == Kind.Cutter ? 1.5f : 1.8f);
                if (step)
                {
                    step = false;
                    if (w.Kind == Kind.Cutter)
                    {
                        w.Blocked = true;
                        w.Leave = 0.8f;
                        _score++;
                        Bark("Hm. Fine.");
                        _sfx?.Play("safe_set", 0.7f);
                    }
                    else
                    {
                        w.Leave = 0.9f;
                        _stun = 1.6f;
                        _score = Math.Max(0, _score - 1);
                        _serveTimer += 1.5f;
                        Bark("She only asked! Shame on you.");
                        _sfx?.Play("keypad_error");
                    }
                }
                else if (w.T >= 1f)
                {
                    if (w.Kind == Kind.Cutter)
                    {
                        _place++;
                        _shuffle = -0.6f;
                        Bark(CutLines[_rng.Next(CutLines.Length)]);
                        _sfx?.Play("keypad_error", 0.6f, -0.3f);
                        _walker = null;
                    }
                    else
                    {
                        Bark(AskLines[_rng.Next(AskLines.Length)]);
                        w.Leave = 1.0f;
                    }
                }
            }
        }

        if (step)
        {
            // stepping up on nobody: you just bump the man in front
            _stun = 0.6f;
            Bark("Watch it.");
        }

        return MinigameOutcome.Running;
    }

    private void Bark(string line)
    {
        _bark = line;
        _barkTimer = 1.8f;
    }

    // ------------------------------------------------------------------ drawing

    public void DrawPixels(SpriteBatch sb)
    {
        var r = PanelRect;
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.35f);
        _paint.Panel(sb, r);
        _paint.Header(sb, r);

        var s = Stage;
        // wall and floor
        _paint.Rect(sb, s.X, s.Y, s.Width, FloorY - s.Y - 10, Palette.Named("slategreen"));
        _paint.Rect(sb, s.X, FloorY - 10, s.Width, 2, Palette.Named("oxidized"));
        for (var x = s.X; x < s.Right; x += 12)
            _paint.Rect(sb, x, FloorY - 8, 11, s.Bottom - FloorY + 8, Palette.Named(((x - s.X) / 12) % 2 == 0 ? "stone" : "coolgrey"));
        // the window: a frame with a shutter that comes down as lunch nears
        var wx = WindowX - 22;
        _paint.Rect(sb, wx, s.Y + 12, 34, 40, Palette.Named("putty"));
        _paint.Rect(sb, wx + 3, s.Y + 15, 28, 30, Palette.Named("windowdark"));
        var shut = Math.Clamp((_clock - (_limit - 8f)) / 8f, 0f, 1f);
        if (_end >= 0f && !_won)
            shut = 1f;
        _paint.Rect(sb, wx + 3, s.Y + 15, 28, (int)(30 * shut), Palette.Named("gunsmoke"));
        for (var y = s.Y + 15; y < s.Y + 15 + (int)(30 * shut); y += 3)
            _paint.Rect(sb, wx + 3, y, 28, 1, Palette.Named("graphite"));
        _paint.Rect(sb, wx, s.Y + 44, 34, 6, Palette.Named("bark"));
        // the clerk behind the glass
        if (shut < 0.9f)
            Figure(sb, wx + 13, s.Y + 44, "sage", "hairgrey", false, 0.8f);
        // wall clock
        var cx = s.Right - 24;
        _paint.Rect(sb, cx - 8, s.Y + 6, 17, 17, Palette.Named("ivory"));
        _paint.Outline(sb, new Rectangle(cx - 8, s.Y + 6, 17, 17), Palette.Named("ink"));
        var frac = Math.Clamp(_clock / _limit, 0f, 1f);
        var a = (-0.25f + frac * 0.25f) * MathF.Tau;
        for (var k = 1; k < 7; k++)
            _paint.Rect(sb, cx + (int)(MathF.Sin(a + MathF.PI / 2) * -k), s.Y + 14 + (int)(MathF.Cos(a + MathF.PI / 2) * k), 1, 1, Palette.Named("ink"));
        _paint.Rect(sb, cx, s.Y + 9, 1, 6, Palette.Named("ink"));

        // the queue, nearest the window first; you are the one in the red scarf
        var n = Math.Min(_place + 5, 13);
        for (var i = 0; i < n; i++)
        {
            var x = SlotX(i);
            if (x > s.Right - 8)
                break;
            if (i == _place)
                Figure(sb, (int)x, FloorY, "denim", "hairdark", true, 1f, you: true);
            else
                Figure(sb, (int)x, FloorY, CoatColors[_coats[i % _coats.Length]], i % 3 == 0 ? "hairgrey" : "hair", false, 1f);
        }

        // the one walking up to the gap in front of you
        if (_walker is { } w)
        {
            var gapX = SlotX(_place) - Pitch * 0.5f;
            var t = w.Leave >= 0f ? Math.Clamp(w.T, 0f, 1f) * (w.Leave / 1f) : Math.Clamp(w.T, 0f, 1f);
            var y = s.Bottom + 6 - (s.Bottom + 6 - FloorY) * t;
            var x = gapX + (1f - t) * 30f;
            Figure(sb, (int)x, (int)y, CoatColors[w.Coat], w.Kind == Kind.Asker ? "hairwhite" : "hairdark", false, 1f);
            if (w.Kind == Kind.Cutter)
            {
                _paint.Rect(sb, (int)x + 3, (int)y - 9, 5, 6, Palette.Named("ochre"));
                _paint.Rect(sb, (int)x + 3, (int)y - 9, 5, 1, Palette.Named("mustard"));
            }
            else if (w.Leave < 0f)
            {
                _paint.Rect(sb, (int)x - 3, (int)y - 26, 7, 8, Palette.Named("white"));
                _paint.Outline(sb, new Rectangle((int)x - 3, (int)y - 26, 7, 8), Palette.Named("ink"));
            }

            // the telegraph: the gap glows as they close in
            if (w.Leave < 0f)
                _paint.Rect(sb, (int)gapX - 4, FloorY + 1, 9, 2, (w.Kind == Kind.Cutter ? Palette.Named("signalred") : Palette.Named("sky")) * (0.3f + 0.7f * t));
        }

        _paint.Button(sb, StepRect, _stun <= 0f && _end < 0f, _hoverStep);
        _paint.Button(sb, LeaveRect, true, _hoverLeave);
        // time bar
        var bar = new Rectangle(StepRect.Right + 10, StepRect.Y + 14, LeaveRect.X - StepRect.Right - 20, 4);
        _paint.Rect(sb, bar, Palette.Named("void"));
        _paint.Rect(sb, bar.X, bar.Y, (int)(bar.Width * (1f - frac)), bar.Height, frac > 0.8f ? Palette.Named("coral") : Palette.Named("lamplight"));
    }

    private void Figure(SpriteBatch sb, int x, int footY, string coat, string hair, bool facingLeft, float a, bool you = false)
    {
        // a 7x16 person seen from the side, facing the window
        var c = Palette.Named(coat) * a;
        _paint.Rect(sb, x - 2, footY - 3, 2, 3, Palette.Named("soot") * a);
        _paint.Rect(sb, x + 1, footY - 3, 2, 3, Palette.Named("soot") * a);
        _paint.Rect(sb, x - 3, footY - 11, 7, 8, c);
        _paint.Rect(sb, x - 3, footY - 11, 1, 8, Palette.Black * 0.25f);
        _paint.Rect(sb, x - 2, footY - 16, 5, 5, Palette.Named("skin") * a);
        _paint.Rect(sb, x - 2, footY - 17, 5, 2, Palette.Named(hair) * a);
        _paint.Rect(sb, x - 3, footY - 16, 1, 2, Palette.Named(hair) * a);
        if (you)
        {
            _paint.Rect(sb, x - 3, footY - 11, 7, 2, Palette.Named("signalred"));
            _paint.Rect(sb, x - 1, footY - 22, 3, 3, Palette.Named("signalyellow"));
        }
    }

    public void DrawText(in UiText t)
    {
        var r = PanelRect;
        t.Draw(_title, r.Center.X, r.Y + 5f, HudLayout.Title - 1f, Palette.Paper, TextAlign.Center);
        t.Draw(_window, WindowX - 5, Stage.Y + 4f, HudLayout.Tiny + 0.5f, Palette.Named("ivory"), TextAlign.Center);
        t.Draw($"Places ahead: {Math.Max(0, _place)}", Stage.X + 2f, Stage.Bottom + 2f, HudLayout.Small, Palette.Named("cream"));
        if (_barkTimer > 0f && _bark.Length > 0)
            t.Draw(_bark, Stage.Center.X + 20f, Stage.Y + 58f, HudLayout.Small, Palette.White, TextAlign.Center);
        t.Draw(_stun > 0f ? "..." : "STEP UP", StepRect.Center.X, StepRect.Y + 7f, HudLayout.Body, Palette.Paper, TextAlign.Center);
        t.Draw("STEP AWAY", LeaveRect.Center.X, LeaveRect.Y + 6f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("LUNCH", StepRect.Right + 10f, StepRect.Y + 4f, HudLayout.Tiny, Palette.Named("ash"));
        t.Draw("Folder: a queue-jumper, step up. Question mark: just asking, leave her be.", r.Center.X, r.Bottom - 9f,
            HudLayout.Tiny, Palette.Named("ash"), TextAlign.Center);
    }
}
