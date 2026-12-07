using FreeTown.Core;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FreeTown.Debug;

public sealed class DebugConsole
{
    private readonly PixelFont _font;
    private readonly Texture2D _pixel;
    private readonly GameLog _log;
    private readonly TimeScale _timeScale;
    private readonly List<string> _history = new();
    private string _buffer = string.Empty;

    public bool IsOpen { get; private set; }

    public DebugConsole(PixelFont font, Texture2D pixel, GameLog log, TimeScale timeScale)
    {
        _font = font;
        _pixel = pixel;
        _log = log;
        _timeScale = timeScale;
        _history.Add("Type help then Enter.");
    }

    public void Toggle()
    {
        IsOpen = !IsOpen;
        if (!IsOpen)
            _buffer = string.Empty;
    }

    public void HandleTextInput(TextInputEventArgs args)
    {
        if (!IsOpen)
            return;

        var c = args.Character;
        if (c == '\b')
        {
            if (_buffer.Length > 0)
                _buffer = _buffer[..^1];
            return;
        }

        if (c == '\n' || c == '\r')
        {
            Execute(_buffer);
            _buffer = string.Empty;
            return;
        }

        if (!char.IsControl(c) && _buffer.Length < 80)
            _buffer += c;
    }

    public void Update(Input input)
    {
        if (!IsOpen)
            return;

        if (input.WasPressed(Keys.Enter))
        {
            Execute(_buffer);
            _buffer = string.Empty;
        }
        else if (input.WasPressed(Keys.Back) && _buffer.Length > 0)
        {
            _buffer = _buffer[..^1];
        }
        else if (input.WasPressed(Keys.Escape))
        {
            Toggle();
        }
    }

    public void Draw(SpriteBatch spriteBatch, int virtualWidth, int virtualHeight)
    {
        if (!IsOpen)
            return;

        var panelHeight = 56;
        var y = virtualHeight - panelHeight;
        spriteBatch.Draw(_pixel, new Rectangle(0, y, virtualWidth, panelHeight), Palette.Ink * 0.85f);

        var lineY = y + 4;
        var start = Math.Max(0, _history.Count - 4);
        for (var i = start; i < _history.Count; i++)
        {
            _font.Draw(spriteBatch, _history[i], 4, lineY, Palette.Paper, 1);
            lineY += PixelFont.GlyphHeight + 2;
        }

        _font.Draw(spriteBatch, $"> {_buffer}_", 4, virtualHeight - PixelFont.GlyphHeight - 4, Palette.Gold, 1);
    }

    private void Execute(string raw)
    {
        var line = raw.Trim();
        if (line.Length == 0)
            return;

        _history.Add($"> {line}");
        _log.Info($"console: {line}");

        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var cmd = parts[0].ToLowerInvariant();

        switch (cmd)
        {
            case "help":
                _history.Add("help echo set_time");
                break;
            case "echo":
                var msg = parts.Length > 1 ? string.Join(' ', parts.Skip(1)) : string.Empty;
                _history.Add(msg.Length == 0 ? "(empty)" : msg);
                break;
            case "set_time":
                if (parts.Length < 2 || !float.TryParse(parts[1], out var scale))
                    _history.Add("usage: set_time 0.25|1|2");
                else
                {
                    _timeScale.Set(scale);
                    _history.Add($"time scale {_timeScale.Scale}");
                }
                break;
            default:
                _history.Add($"unknown: {cmd}");
                break;
        }

        while (_history.Count > 40)
            _history.RemoveAt(0);
    }
}
