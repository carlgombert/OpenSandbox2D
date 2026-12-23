using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace OpenSandbox2D.Debug;

public sealed class DebugConsole
{
    private readonly PixelFont _font;
    private readonly Texture2D _pixel;
    private readonly GameLog _log;
    private readonly TimeScale _timeScale;
    private readonly WorldClock _clock;
    private readonly Action? _onFxChanged;
    private readonly Func<string, string, string>? _onNpcGoto;
    private readonly Func<string[], string>? _onNpc;
    private readonly Func<string[], string>? _onWanted;
    private readonly Func<string[], string>? _onCutscene;
    private readonly Func<string[], string>? _onStory;
    private readonly List<string> _history = new();

    /// <summary><c>lan host | lan join &lt;address&gt; | lan leave | lan status</c>; set by the game.</summary>
    public Func<string[], string>? OnLan { get; set; }
    public Func<string[], string>? OnArena { get; set; }
    /// <summary><c>music [status|skip|now|season &lt;name|auto&gt;]</c>; set by the game.</summary>
    public Func<string[], string>? OnMusic { get; set; }
    /// <summary><c>pad status | pad run &lt;steps&gt; | pad bind ...</c>; set by the game.</summary>
    public Func<string[], string>? OnPad { get; set; }
    /// <summary><c>give &lt;itemId|guns&gt; [count]</c>; set by the game.</summary>
    public Func<string[], string>? OnGive { get; set; }
    /// <summary><c>season [spring|summer|fall|winter] [day]</c> or <c>date ...</c>; set by the game.</summary>
    public Func<string[], string>? OnSeason { get; set; }
    /// <summary><c>weather [clear|overcast|rain|heavy|storm|fog|snow|auto|strike|ground]</c>; set by the game.</summary>
    public Func<string[], string>? OnWeather { get; set; }
    /// <summary><c>ach list | unlock &lt;id|all&gt; | lock &lt;id&gt; | reset | stat &lt;name&gt; [amount]</c>; set by the game.</summary>
    public Func<string[], string>? OnAchievement { get; set; }
    /// <summary><c>spar [brawler|passive|police|clear]</c>; set by the game.</summary>
    public Func<string[], string>? OnSpar { get; set; }
    /// <summary><c>throw spawn &lt;kind|all&gt; | ko [npc] | npcthrow | list | clear</c>; set by the game.</summary>
    public Func<string[], string>? OnThrow { get; set; }
    /// <summary><c>militia [5 | nn on | nn off]</c>: neural 5-star militia; set by the game.</summary>
    public Func<string[], string>? OnMilitia { get; set; }
    private string _buffer = string.Empty;
    private RenderFxConfig _fx;

    public bool IsOpen { get; private set; }

    public DebugConsole(
        PixelFont font,
        Texture2D pixel,
        GameLog log,
        TimeScale timeScale,
        RenderFxConfig fx,
        WorldClock clock,
        Action? onFxChanged = null,
        Func<string, string, string>? onNpcGoto = null,
        Func<string[], string>? onCutscene = null,
        Func<string[], string>? onStory = null,
        Func<string[], string>? onNpc = null,
        Func<string[], string>? onWanted = null)
    {
        _onStory = onStory;
        _onNpc = onNpc;
        _onWanted = onWanted;
        _font = font;
        _pixel = pixel;
        _log = log;
        _timeScale = timeScale;
        _fx = fx;
        _clock = clock;
        _onFxChanged = onFxChanged;
        _onNpcGoto = onNpcGoto;
        _onCutscene = onCutscene;
        _history.Add("Type help then Enter.");
    }

    public void BindRenderFx(RenderFxConfig fx) => _fx = fx;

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
                _history.Add("help echo set_time fx season date weather give npc wanted npc_goto cutscene story lan music ach spar throw militia pad");
                break;
            case "weather":
                _history.Add(OnWeather is null ? "weather: unavailable" : OnWeather(parts[1..]));
                break;
            case "season":
            case "date":
                _history.Add(OnSeason is null ? "season: unavailable" : OnSeason(parts[1..]));
                break;
            case "spar":
                _history.Add(OnSpar is null ? "spar: unavailable" : OnSpar(parts[1..]));
                break;
            case "give":
                _history.Add(OnGive is null ? "give: unavailable" : OnGive(parts[1..]));
                break;
            case "throw":
                _history.Add(OnThrow is null ? "throw: unavailable" : OnThrow(parts[1..]));
                break;
            case "wanted":
                _history.Add(_onWanted is null ? "wanted: unavailable" : _onWanted(parts[1..]));
                break;
            case "militia":
                _history.Add(OnMilitia is null ? "militia: unavailable" : OnMilitia(parts[1..]));
                break;
            case "npc":
                _history.Add(_onNpc is null ? "npc: unavailable" : _onNpc(parts[1..]));
                break;
            case "lan":
                _history.Add(OnLan is null ? "lan: unavailable" : OnLan(parts[1..]));
                break;
            case "arena":
                _history.Add(OnArena is null ? "arena: unavailable" : OnArena(parts[1..]));
                break;
            case "music":
                _history.Add(OnMusic is null ? "music: unavailable" : OnMusic(parts[1..]));
                break;
            case "ach":
            case "achievements":
                _history.Add(OnAchievement is null ? "ach: unavailable" : OnAchievement(parts[1..]));
                break;
            case "pad":
                _history.Add(OnPad is null ? "pad: unavailable" : OnPad(parts[1..]));
                break;
            case "story":
                _history.Add(_onStory is null ? "story: unavailable" : _onStory(parts[1..]));
                break;
            case "cutscene":
                if (parts.Length < 2 || _onCutscene is null)
                    _history.Add("usage: cutscene <id> | cutscene train <from> <to>");
                else
                    _history.Add(_onCutscene(parts[1..]));
                break;
            case "npc_goto":
                if (parts.Length < 3 || _onNpcGoto is null)
                    _history.Add("usage: npc_goto <id> <place>");
                else
                    _history.Add(_onNpcGoto(parts[1], parts[2]));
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
            case "fx":
                HandleFx(parts);
                break;
            default:
                _history.Add($"unknown: {cmd}");
                break;
        }

        while (_history.Count > 40)
            _history.RemoveAt(0);
    }

    private void HandleFx(string[] parts)
    {
        if (parts.Length == 1)
        {
            _history.Add(
                $"variants={OnOff(_fx.Variants)} decals={OnOff(_fx.Decals)} tint={OnOff(_fx.TintNoise)} " +
                $"shadows={OnOff(_fx.Shadows)} lights={OnOff(_fx.Lights)} grade={OnOff(_fx.Grade)} " +
                $"motion={OnOff(_fx.Motion)} hour={_clock.Hour:0.#} daylight={_fx.Daylight:0.##}");
            return;
        }

        if (parts.Length >= 2 &&
            string.Equals(parts[1], "hour", StringComparison.OrdinalIgnoreCase))
        {
            if (parts.Length < 3 || !float.TryParse(parts[2], out var h))
            {
                _history.Add("usage: fx hour <0..24>");
                return;
            }

            _clock.SetHour(h);
            _onFxChanged?.Invoke();
            _history.Add($"fx hour {_clock.Hour:0.##}");
            return;
        }

        if (parts.Length >= 2 &&
            string.Equals(parts[1], "daylight", StringComparison.OrdinalIgnoreCase))
        {
            if (parts.Length < 3 || !float.TryParse(parts[2], out var d))
            {
                _history.Add("usage: fx daylight <0..1>");
                return;
            }

            _clock.SetDaylightOverride(d);
            _onFxChanged?.Invoke();
            _history.Add($"fx daylight {_clock.DaylightOverride:0.##}");
            return;
        }

        if (parts.Length < 3 ||
            !(string.Equals(parts[2], "on", StringComparison.OrdinalIgnoreCase) ||
              string.Equals(parts[2], "off", StringComparison.OrdinalIgnoreCase)))
        {
            _history.Add("usage: fx <flag> on|off | fx hour <0..24> | fx daylight <0..1>");
            return;
        }

        var enabled = string.Equals(parts[2], "on", StringComparison.OrdinalIgnoreCase);
        try
        {
            _fx.ApplyOverride(parts[1], enabled);
            _onFxChanged?.Invoke();
            _history.Add($"fx {parts[1].ToLowerInvariant()} {OnOff(enabled)}");
        }
        catch (ArgumentException ex)
        {
            _history.Add(ex.Message);
        }
    }

    private static string OnOff(bool v) => v ? "on" : "off";
}
