using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>
/// A wall keypad up close: twelve rubber keys, a green LED readout, a scrap of paper with the code on it if
/// somebody gave you one. Click the digits, then ENTER. Three wrong codes and the pad locks for a few seconds
/// (with the world, and the guards in it, still running behind). Mouse first; Esc steps away.
/// </summary>
public sealed class KeypadScreen : IMinigame
{
    private const int PanelW = 220;
    private const int PanelH = 168;
    private const int Key = 22;
    private const int Gap = 4;

    private static readonly string[] Labels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "OK" };

    private readonly UiPainter _paint;
    private readonly ISfxSink? _sfx;
    private readonly string _code;
    private readonly string _title;
    private readonly string _note;
    private readonly float _lockSeconds;
    private string _entry = "";
    private int _wrong;
    private float _lock;
    private float _flash;
    private bool _flashGood;
    private int _hover = -1;
    private bool _hoverLeave;
    private float _openDelay = -1f;

    public KeypadScreen(UiPainter paint, ISfxSink? sfx, string code, string title, string note, float lockSeconds = 4f)
    {
        _paint = paint;
        _sfx = sfx;
        _code = code;
        _title = title;
        _note = note;
        _lockSeconds = lockSeconds;
        _sfx?.Play(WorldSfx.UiOpen);
    }

    public int Score => Math.Max(0, 3 - _wrong);

    private static Rectangle PanelRect => new((HudLayout.W - PanelW) / 2, 40, PanelW, PanelH);
    private static Rectangle PadRect => new(PanelRect.X + 14, PanelRect.Y + 22, Key * 3 + Gap * 4, 26 + (Key + Gap) * 4 + Gap);
    private static Rectangle ScreenRect => new(PadRect.X + Gap, PadRect.Y + Gap, PadRect.Width - Gap * 2, 18);
    private static Rectangle NoteRect => new(PadRect.Right + 12, PanelRect.Y + 30, 98, 58);
    private static Rectangle LeaveRect => new(PanelRect.Right - 74, PanelRect.Bottom - 28, 62, 18);

    private static Rectangle KeyRect(int i) =>
        new(PadRect.X + Gap + (i % 3) * (Key + Gap), ScreenRect.Bottom + Gap + 2 + (i / 3) * (Key + Gap), Key, Key);

    public void DebugStage(float seconds)
    {
        if (seconds > 0f)
            _entry = _code[..Math.Min(_code.Length, 3)];
    }

    public MinigameOutcome Update(in PlayerIntent intent, float dt)
    {
        _flash = MathF.Max(0f, _flash - dt);
        if (_openDelay >= 0f)
        {
            _openDelay -= dt;
            return _openDelay <= 0f ? MinigameOutcome.Won : MinigameOutcome.Running;
        }

        _lock = MathF.Max(0f, _lock - dt);
        var ui = UiInput.From(intent);
        _hoverLeave = ui.Over(LeaveRect);
        _hover = -1;
        for (var i = 0; i < Labels.Length; i++)
        {
            if (ui.Over(KeyRect(i)))
                _hover = i;
        }

        if (intent.Cancel || ui.Clicked(LeaveRect))
        {
            _sfx?.Play(WorldSfx.UiClose);
            return MinigameOutcome.Quit;
        }

        if (_lock > 0f)
            return MinigameOutcome.Running;

        if (ui.Click && _hover >= 0)
            Press(Labels[_hover]);
        else if (intent.Confirm && !ui.Click)
            Press("OK");
        return _openDelay >= 0f ? MinigameOutcome.Running : MinigameOutcome.Running;
    }

    private void Press(string key)
    {
        switch (key)
        {
            case "C":
                _entry = "";
                _sfx?.Play("keypad_beep", 0.6f, -0.2f);
                break;
            case "OK":
                if (_entry == _code)
                {
                    _flash = 0.6f;
                    _flashGood = true;
                    _sfx?.Play("keypad_ok");
                    _openDelay = 0.55f;
                }
                else
                {
                    _wrong++;
                    _flash = 0.6f;
                    _flashGood = false;
                    _entry = "";
                    _sfx?.Play("keypad_error");
                    if (_wrong % 3 == 0)
                        _lock = _lockSeconds;
                }

                break;
            default:
                if (_entry.Length < 6)
                    _entry += key;
                _sfx?.Play("keypad_beep", 0.7f, (key[0] - '5') * 0.04f);
                break;
        }
    }

    public void DrawPixels(SpriteBatch sb)
    {
        var r = PanelRect;
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.35f);
        _paint.Panel(sb, r);
        _paint.Header(sb, r);

        // the steel box
        var pad = PadRect;
        _paint.Rect(sb, pad, Palette.Named("graphite"));
        _paint.Outline(sb, pad, Palette.Named("steel"));
        _paint.Rect(sb, pad.X + 1, pad.Y + 1, pad.Width - 2, 1, Palette.Named("steelight"));
        _paint.Rect(sb, ScreenRect, Palette.Named("void"));
        _paint.Outline(sb, UiPainter.Inset(ScreenRect, -1), Palette.Named("steeldark"));
        // status lamp
        var lamp = _lock > 0f ? Palette.Named("ochre")
            : _flash > 0f ? (_flashGood ? Palette.Named("neongreen") : Palette.Named("signalred"))
            : Palette.Named("signalred") * 0.6f;
        _paint.Rect(sb, ScreenRect.Right - 5, ScreenRect.Y + 3, 3, 3, lamp);

        for (var i = 0; i < Labels.Length; i++)
        {
            var k = KeyRect(i);
            var down = _hover == i;
            _paint.Rect(sb, k, Palette.Named(down ? "chrome" : "fog"));
            _paint.Rect(sb, k.X, k.Bottom - 3, k.Width, 3, Palette.Named("stone"));
            _paint.Rect(sb, k.X, k.Y, k.Width, 1, Palette.White);
            _paint.Outline(sb, UiPainter.Inset(k, -1), Palette.Named("soot"));
        }

        // the scrap of paper with the code
        if (_note.Length > 0)
        {
            var n = NoteRect;
            _paint.Rect(sb, n.X + 2, n.Y + 2, n.Width, n.Height, Palette.Black * 0.35f);
            _paint.Rect(sb, n, Palette.Named("paper"));
            for (var y = n.Y + 12; y < n.Bottom - 2; y += 8)
                _paint.Rect(sb, n.X + 3, y, n.Width - 6, 1, Palette.Named("sky") * 0.5f);
            _paint.Rect(sb, n.X + n.Width / 2 - 6, n.Y - 3, 12, 6, Palette.Named("bone") * 0.8f);
        }

        _paint.Button(sb, LeaveRect, true, _hoverLeave);
    }

    public void DrawText(in UiText t)
    {
        var r = PanelRect;
        t.Draw(_title, r.Center.X, r.Y + 5f, HudLayout.Title - 1f, Palette.Paper, TextAlign.Center);
        var shown = _lock > 0f ? $"WAIT {MathF.Ceiling(_lock):0}" : _flash > 0f && _flashGood ? "OPEN" :
            _flash > 0f ? "ERROR" : new string('*', _entry.Length).PadRight(4, '-');
        var col = _lock > 0f ? Palette.Named("ochre") : _flash > 0f && !_flashGood ? Palette.Named("signalred") : Palette.Named("neongreen");
        t.Draw(shown, ScreenRect.X + 6f, ScreenRect.Y + 5f, HudLayout.Body, col);
        for (var i = 0; i < Labels.Length; i++)
        {
            var k = KeyRect(i);
            t.Draw(Labels[i], k.Center.X, k.Y + 6f, Labels[i].Length > 1 ? HudLayout.Small : HudLayout.Body,
                Palette.Named("ink"), TextAlign.Center);
        }

        if (_note.Length > 0)
        {
            var n = NoteRect;
            var y = n.Y + 5f;
            foreach (var line in t.Wrap(_note, HudLayout.Small, n.Width - 8).Take(6))
            {
                t.Draw(line, n.X + 4f, y, HudLayout.Small, Palette.Named("navy"));
                y += 8f;
            }
        }

        if (_wrong > 0)
            t.Draw($"Wrong codes: {_wrong}", NoteRect.X, NoteRect.Bottom + 8f, HudLayout.Tiny + 0.5f, Palette.Named("coral"));
        t.Draw("STEP AWAY", LeaveRect.Center.X, LeaveRect.Y + 6f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw("Click the keys, then OK. Three wrong codes lock the pad.", r.Center.X, r.Bottom - 9f, HudLayout.Tiny,
            Palette.Named("ash"), TextAlign.Center);
    }
}
