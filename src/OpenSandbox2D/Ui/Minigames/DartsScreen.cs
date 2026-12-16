using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Minigames;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>
/// Bar darts at Como Tap, against Peter. The board on the dartboard wall under the string lights, a chalk
/// scoreboard, and Peter talking. Hold Space / Enter / the mouse to steady the drifting crosshair, let go to throw.
/// Rules live in <see cref="DartsMatch"/>; art in tools/artgen/sprites_darts.py.
/// </summary>
public sealed class DartsScreen : IMinigame
{
    private const int PanelW = 300;
    private const int PanelH = 184;
    private const float EndHold = 2.2f;
    private const float FlightSeconds = 0.13f;
    /// <summary>Pixels per board unit (the outside of the double ring) in the stage art: keep in step with sprites_darts.py.</summary>
    private const float BoardScale = 37f;
    private const int BoardCx = 84;
    private const int BoardCy = 57;
    private const int DartTipX = 1;                 // the dart sprite's tip pixel (sprites_darts.py)
    private const int DartTipY = 9;
    private static readonly Rectangle FaceCrop = new(10, 4, 44, 44);

    private static readonly string[] PeterGood =
    {
        "Lowkey I think I could go pro.", "Like the worst woman on the pro tour? I'd beat her.", "That's a pub dart, baby.",
        "Morrie's door is paying off."
    };
    private static readonly string[] YouBig = { "Okay. Okay that's lucky.", "Bro what. Sit down.", "That's the glare. That's the glare helping you." };
    private static readonly string[] YouBad = { "Unlucky dude.", "Hold your breath, it helps.", "That's okay, it's a marathon." };
    private static readonly string[] YouWall = { "Bro that's the wall.", "Olga's gonna kill you.", "You hit the WALL dude." };

    private readonly UiPainter _paint;
    private readonly ISfxSink? _sfx;
    private readonly DartsMatch _match;
    private readonly string _title;
    private readonly string _hint;
    private readonly Random _rng;
    private string _bark = "Darts. You and me. Loser buys the next round.";
    private string _mood = "peter_happy";
    private float _barkFlash;
    private float _clock;
    private float _endTimer = -1f;
    private bool _hoverLeave;
    private bool _held;
    private float _flight = -1f;                    // seconds into the newest dart's flight, -1 when none
    private bool _flightPeter;
    private string _pop = "";
    private Color _popColor;
    private float _popTime;
    private Vector2 _popAt;
    private DartsTurn _shownTurn = DartsTurn.Player;
    private int _shownRound;

    public DartsScreen(UiPainter paint, ISfxSink? sfx, DartsMatch match, string title, string hint, int seed)
    {
        _paint = paint;
        _sfx = sfx;
        _match = match;
        _title = title;
        _hint = hint;
        _rng = new Random(seed);
        _sfx?.Play(WorldSfx.UiOpen);
    }

    public int Score => _match.Score;

    private static Rectangle PanelRect => new((HudLayout.W - PanelW) / 2, 34, PanelW, PanelH);
    private static Rectangle StageRect => new(PanelRect.X + 10, PanelRect.Y + 20, 168, 112);
    private static int ColumnX => PanelRect.X + 188;
    private static Rectangle BoardRect => new(ColumnX, PanelRect.Y + 22, PanelRect.Right - 10 - ColumnX, 58);
    private static Rectangle FaceRect => new(ColumnX, PanelRect.Y + 88, FaceCrop.Width, FaceCrop.Height);
    private static Rectangle BubbleRect => new(PanelRect.X + 10, PanelRect.Y + 139, PanelW - 20, 17);
    private static Rectangle LeaveRect => new(PanelRect.Right - 74, PanelRect.Bottom - 23, 62, 16);
    private static Rectangle BreathRect => new(StageRect.X + 6, StageRect.Bottom - 7, 40, 3);

    private Vector2 ToStage(float bx, float by) =>
        new(StageRect.X + BoardCx + bx * BoardScale, StageRect.Y + BoardCy + by * BoardScale);

    public void DebugStage(float seconds)
    {
        // throw a round: steady on each pass near the top of the loop, so the shot shows darts in the board
        const float step = 1f / 30f;
        var t = 0f;
        var hold = 0f;
        while (t < seconds && !_match.Done)
        {
            var wantHold = _match.Turn == DartsTurn.Player && !_match.Pausing && (_match.Aim.Y < -0.3f || hold > 0f) && hold < 0.5f;
            hold = wantHold ? hold + step : 0f;
            React(_match.Update(wantHold, step));
            Tick(step);
            t += step;
        }

        _held = _match.Turn == DartsTurn.Player && hold > 0f;
    }

    public MinigameOutcome Update(in PlayerIntent intent, float dt)
    {
        Tick(dt);
        if (_endTimer >= 0f)
        {
            _endTimer -= dt;
            if (_endTimer > 0f)
                return MinigameOutcome.Running;
            return _match.Won ? MinigameOutcome.Won : MinigameOutcome.Lost;
        }

        var ui = UiInput.From(intent);
        _hoverLeave = ui.Over(LeaveRect);
        if (intent.Cancel || ui.Clicked(LeaveRect))
        {
            _sfx?.Play(WorldSfx.UiClose);
            return MinigameOutcome.Quit;
        }

        // the mouse over the leave button never throws
        _held = intent.Hold && !_hoverLeave;
        React(_match.Update(_held, dt));

        if (_match.Done && _endTimer < 0f)
        {
            _endTimer = EndHold;
            if (_match.Won)
            {
                Say("No way. Best of five. No. Rematch later.", "peter_worried");
                Pop("YOU WIN", "gold", EndHold, ToStage(0f, -0.2f));
                _sfx?.Play("keypad_ok");
            }
            else
            {
                Say("Pro tour baby. You're buying.", "peter_happy");
                Pop(_match.PlayerTotal == _match.PeterTotal ? "TIE: PETER'S" : "PETER WINS", "coral", EndHold, ToStage(0f, -0.2f));
                _sfx?.Play("impact", 0.7f, -0.6f);
            }
        }

        return MinigameOutcome.Running;
    }

    private void Tick(float dt)
    {
        _clock += dt;
        _barkFlash = MathF.Max(0f, _barkFlash - dt);
        _popTime = MathF.Max(0f, _popTime - dt);
        if (_flight >= 0f)
        {
            _flight += dt;
            if (_flight >= FlightSeconds)
            {
                _flight = -1f;
                if (_match.OnBoard.Count > 0)
                    Landed(_match.OnBoard[^1]);
            }
        }

        if (_match.Turn != _shownTurn || _match.Round != _shownRound)
        {
            if (_match.Turn == DartsTurn.Peter && _shownTurn == DartsTurn.Player)
                Say(_match.Round == DartsMatch.Rounds - 1 ? "Okay. Final round. Watch this." : "My turn. Move.", "peter_neutral");
            else if (_match.Turn == DartsTurn.Player && _match.Round > 0)
                Say(_match.Round == DartsMatch.Rounds - 1 ? "Last round. Don't choke." : "Your throw. It moves more now, I think.", "peter_happy");
            _shownTurn = _match.Turn;
            _shownRound = _match.Round;
        }
    }

    private void React(DartHit? thrown)
    {
        if (thrown is null)
            return;
        _flight = 0f;
        _flightPeter = _match.LastWasPeter;
        _sfx?.Play("dart_throw", 0.6f, (float)(_rng.NextDouble() * 0.2 - 0.1));
    }

    /// <summary>The dart hit the cork (or the wall): the thunk, the score popping off it, Peter's two cents.</summary>
    private void Landed(DartHit d)
    {
        var at = ToStage(d.X, d.Y);
        _sfx?.Play(d.Wall ? "impact" : "dart_thunk", d.Wall ? 0.55f : 0.8f, d.Wall ? 0.4f : (float)(_rng.NextDouble() * 0.2 - 0.1));
        var color = d.Points >= 40 ? "gold" : d.Points >= 15 ? "neongreen" : d.Points > 0 ? "paper" : "signalred";
        Pop(d.Label, color, 0.9f, at);
        if (_flightPeter)
        {
            if (d.Wall)
                Say("That one doesn't count. My hand slipped.", "peter_worried");
            else if (d.Points >= 18 && _rng.Next(2) == 0)
                Say(PeterGood[_rng.Next(PeterGood.Length)], "peter_happy");
        }
        else if (d.Wall)
        {
            Say(YouWall[_rng.Next(YouWall.Length)], "peter_happy");
        }
        else if (d.Points >= 40)
        {
            Say(YouBig[_rng.Next(YouBig.Length)], "peter_worried");
        }
        else if (d.Points <= 3 && _rng.Next(2) == 0)
        {
            Say(YouBad[_rng.Next(YouBad.Length)], "peter_happy");
        }
    }

    private void Say(string line, string mood)
    {
        _bark = line;
        _mood = mood;
        _barkFlash = 0.35f;
    }

    private void Pop(string text, string color, float seconds, Vector2 at)
    {
        _pop = text;
        _popColor = Palette.Named(color);
        _popTime = seconds;
        _popAt = at;
    }

    // ------------------------------------------------------------------ pixels

    public void DrawPixels(SpriteBatch sb)
    {
        var r = PanelRect;
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.35f);
        _paint.Panel(sb, r);
        _paint.Header(sb, r);
        DrawStage(sb);
        DrawScoreboard(sb);
        DrawPeter(sb);
        DrawBubble(sb);
        _paint.Button(sb, LeaveRect, true, _hoverLeave);
    }

    private void DrawStage(SpriteBatch sb)
    {
        var s = StageRect;
        Bevel(sb, s);
        _paint.Sprite(sb, "mg_darts_stage", s.X, s.Y);

        var darts = _match.OnBoard;
        var flying = _flight >= 0f && darts.Count > 0 ? darts.Count - 1 : -1;
        for (var i = 0; i < darts.Count; i++)
        {
            if (i == flying)
                continue;
            var peter = _match.Turn == DartsTurn.Peter || (_match.Done && _shownTurn != DartsTurn.Player)
                ? true
                : false;
            DrawDart(sb, ToStage(darts[i].X, darts[i].Y), peter, 0f);
        }

        if (flying >= 0)
        {
            // in from below (you) or from the right (Peter), shrinking toward the board
            var to = ToStage(darts[flying].X, darts[flying].Y);
            var from = _flightPeter ? new Vector2(s.Right + 10, s.Y + 80) : new Vector2(s.X + s.Width / 2f, s.Bottom + 20);
            var k = Math.Clamp(_flight / FlightSeconds, 0f, 1f);
            var p = Vector2.Lerp(from, to, k * k * (3f - 2f * k));
            DrawDart(sb, p, _flightPeter, 1f - k);
        }

        if (_match.Turn == DartsTurn.Player && !_match.Done && _endTimer < 0f)
            DrawCrosshair(sb);
        DrawBreath(sb);

        if (_match.Done)
            _paint.Rect(sb, s, (_match.Won ? Palette.Named("gold") : Palette.Named("oxblood")) * 0.16f);
    }

    private void DrawDart(SpriteBatch sb, Vector2 tip, bool peter, float lift)
    {
        var x = (int)MathF.Round(tip.X) - DartTipX;
        var y = (int)MathF.Round(tip.Y - lift * 6f) - DartTipY;
        if (lift <= 0f)
            _paint.Rect(sb, (int)MathF.Round(tip.X), (int)MathF.Round(tip.Y) + 1, 2, 1, Palette.Black * 0.35f);   // shadow on the cork
        _paint.Sprite(sb, peter ? "mg_darts_dart_peter" : "mg_darts_dart", x, y);
    }

    /// <summary>A ring and a cross: yellow drifting, green steady, red when the hand has started to shake.</summary>
    private void DrawCrosshair(SpriteBatch sb)
    {
        var p = ToStage(_match.Aim.X, _match.Aim.Y);
        var cx = (int)MathF.Round(p.X);
        var cy = (int)MathF.Round(p.Y);
        var waiting = _match.Pausing;
        var col = waiting ? Palette.Named("ash")
            : _match.Shaking ? Palette.Named("signalred")
            : _match.Steadiness > 0.9f ? Palette.Named("neongreen")
            : Palette.Named("signalyellow");
        var ink = Palette.Named("ink");
        var gap = _match.Steadiness > 0.9f ? 2 : 3;
        foreach (var (dx, dy, w, h) in new[] { (-gap - 4, 0, 4, 1), (gap + 1, 0, 4, 1), (0, -gap - 4, 1, 4), (0, gap + 1, 1, 4) })
        {
            _paint.Rect(sb, cx + dx - (w > 1 ? 0 : 1), cy + dy - (h > 1 ? 0 : 1), w + (w > 1 ? 0 : 2), h + (h > 1 ? 0 : 2), ink * 0.8f);
            _paint.Rect(sb, cx + dx, cy + dy, w, h, col);
        }

        _paint.Rect(sb, cx, cy, 1, 1, col);
    }

    /// <summary>A small breath gauge under the board: fills as you steady, flashes red once the hand goes.</summary>
    private void DrawBreath(SpriteBatch sb)
    {
        if (_match.Turn != DartsTurn.Player || _match.Done)
            return;
        var b = BreathRect;
        _paint.Rect(sb, UiPainter.Inset(b, -1), Palette.Named("ink"));
        _paint.Rect(sb, b, Palette.Named("soot"));
        if (_match.Shaking)
        {
            if (((int)(_clock * 10f) & 1) == 0)
                _paint.Rect(sb, b, Palette.Named("signalred"));
            return;
        }

        var w = (int)MathF.Round(b.Width * _match.Steadiness);
        if (w > 0)
            _paint.Rect(sb, b.X, b.Y, w, b.Height, Palette.Named(_match.Steadiness > 0.9f ? "neongreen" : "jade"));
    }

    /// <summary>The chalkboard: rounds down the side, you and Peter across, totals under a chalk line.</summary>
    private void DrawScoreboard(SpriteBatch sb)
    {
        var b = BoardRect;
        _paint.Rect(sb, UiPainter.Inset(b, -2), Palette.Named("ink"));
        _paint.Rect(sb, UiPainter.Inset(b, -1), Palette.Named("bark"));
        _paint.Rect(sb, b, Palette.Named("slate"));
        // chalk dust smudges
        for (var i = 0; i < 9; i++)
            _paint.Rect(sb, b.X + 4 + (i * 23) % (b.Width - 8), b.Y + 6 + (i * 17) % (b.Height - 10), 3, 1, Palette.Named("fog") * 0.18f);
        _paint.Rect(sb, b.X + 3, b.Y + 11, b.Width - 6, 1, Palette.Named("bone") * 0.7f);
        _paint.Rect(sb, b.X + 3, b.Bottom - 13, b.Width - 6, 1, Palette.Named("bone") * 0.7f);
        // whose throw it is: a chalk tick by their name
        if (!_match.Done)
        {
            var x = _match.Turn == DartsTurn.Player ? b.X + 33 : b.X + 66;
            _paint.Rect(sb, x, b.Y + 9, 12, 1, Palette.Named("signalyellow") * 0.8f);
        }
    }

    private void DrawPeter(SpriteBatch sb)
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

        var b = BoardRect;
        var chalk = Palette.Named("bone");
        t.Draw("YOU", b.X + 39f, b.Y + 2f, HudLayout.Tiny, chalk, TextAlign.Center, shadow: false);
        t.Draw("PETER", b.X + 72f, b.Y + 2f, HudLayout.Tiny, chalk, TextAlign.Center, shadow: false);
        for (var i = 0; i < DartsMatch.Rounds; i++)
        {
            var y = b.Y + 14f + i * 10f;
            var current = i == _match.Round && !_match.Done;
            t.Draw($"R{i + 1}", b.X + 5f, y, HudLayout.Tiny, current ? Palette.Named("signalyellow") : Palette.Named("fog"), shadow: false);
            var playerShown = i < _match.Round || (i == _match.Round && (_match.Turn != DartsTurn.Player || _match.Thrown > 0)) || _match.Done;
            var peterShown = i < _match.Round || (i == _match.Round && _match.Turn == DartsTurn.Peter && _match.Thrown > 0) || _match.Done;
            if (playerShown)
                t.Draw(_match.PlayerRounds[i].ToString(), b.X + 39f, y, HudLayout.Small, chalk, TextAlign.Center, shadow: false);
            if (peterShown)
                t.Draw(_match.PeterRounds[i].ToString(), b.X + 72f, y, HudLayout.Small, chalk, TextAlign.Center, shadow: false);
        }

        var ty = b.Bottom - 10f;
        var lead = _match.PlayerTotal > _match.PeterTotal;
        t.Draw(_match.PlayerTotal.ToString(), b.X + 39f, ty, HudLayout.Body, lead ? Palette.Named("gold") : chalk, TextAlign.Center, shadow: false);
        t.Draw(_match.PeterTotal.ToString(), b.X + 72f, ty, HudLayout.Body, !lead && _match.PeterTotal > 0 ? Palette.Named("gold") : chalk, TextAlign.Center, shadow: false);

        t.Draw("PETER", FaceRect.Right + 5f, FaceRect.Y + 1f, HudLayout.Small, Palette.Named("gold"));
        var status = _match.Done ? "" : _match.Turn == DartsTurn.Peter ? "throwing" : $"dart {Math.Min(_match.Thrown + 1, DartsMatch.DartsPerRound)} of 3";
        t.Draw(status, FaceRect.Right + 5f, FaceRect.Y + 9f, HudLayout.Tiny, Palette.Named("ash"));
        if (_match.Turn == DartsTurn.Player && !_match.Done)
            t.Draw(_match.Shaking ? "let go!" : _held ? "steady..." : "hold", FaceRect.Right + 5f, FaceRect.Bottom - 7f, HudLayout.Tiny,
                _match.Shaking ? Palette.Named("signalred") : Palette.Named("silver"));

        var bb = BubbleRect;
        t.Draw(_bark, bb.X + 6f, bb.Y + 5f, HudLayout.Body - 0.5f, Palette.Named("ink"), shadow: false);
        t.Draw(_hint, r.X + 12f, LeaveRect.Y + 5f, HudLayout.Tiny, Palette.Named("ash"));
        t.Draw("LEAVE", LeaveRect.Center.X, LeaveRect.Y + 5f, HudLayout.Small, Palette.Paper, TextAlign.Center);

        if (_popTime > 0f)
        {
            var big = _match.Done;
            var life = big ? 1f : Math.Clamp(_popTime / 0.9f, 0f, 1f);
            var y = big ? _popAt.Y - 6f : _popAt.Y - 16f - (1f - life) * 8f;
            var size = big ? HudLayout.Title + 3f : HudLayout.Small;
            t.Draw(_pop, _popAt.X + 1f, y + 1f, size, Palette.Named("ink") * life, TextAlign.Center);
            t.Draw(_pop, _popAt.X, y, size, _popColor * MathF.Min(1f, life * 2f), TextAlign.Center);
        }
    }
}
