using OpenSandbox2D.Core.Pad;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>
/// Settings → Controller: aim, sticks, cursor and vibration (<see cref="PadSettings"/>), the button map, and a
/// reset. Changes apply at once and are written to saves/gamepad.json by the host.
/// </summary>
public sealed class ControllerScreen : IMenuScreen
{
    private const int W = 300, RowH = 17, Top = 34;
    private static readonly string[] Extra = { "bindings", "reset", "back" };
    private readonly FrontEnd _fe;
    private readonly ButtonSet _rows = new();
    private readonly Rectangle _win;
    private PadOption? _dragging;
    private bool _confirmReset;

    public ControllerScreen(FrontEnd fe)
    {
        _fe = fe;
        _win = MenuArt.Centered(W, Top + RowCount * RowH + 10);
        _rows.Set(Ids.Select(id => new MenuButton(id, "")), Ids.Select((_, i) => RowRect(i)));
    }

    public bool Dims => true;

    private static int RowCount => PadSettings.Options.Length + Extra.Length;
    private static IEnumerable<string> Ids => PadSettings.Options.Select(o => o.ToString()).Concat(Extra);
    private PadTuning T => _fe.Host.PadConfig.Tuning;

    private Rectangle RowRect(int i) => new(_win.X + 10, _win.Y + Top + i * RowH, W - 20, RowH - 3);
    private Rectangle Control(int i) { var r = RowRect(i); return new Rectangle(r.Right - 124, r.Y + 1, 120, r.Height - 2); }
    private Rectangle SliderControl(int i) { var c = Control(i); return new Rectangle(c.X, c.Y, c.Width - 30, c.Height); }
    private Rectangle LeftArrow(int i) { var c = SliderControl(i); return new Rectangle(c.X, c.Y, 12, c.Height); }
    private Rectangle RightArrow(int i) { var c = SliderControl(i); return new Rectangle(c.Right - 12, c.Y, 12, c.Height); }
    private Rectangle Track(int i) { var c = SliderControl(i); return new Rectangle(c.X + 15, c.Y + c.Height / 2 - 2, c.Width - 30, 5); }
    private Rectangle TrackHit(int i) { var t = Track(i); return new Rectangle(t.X - 2, t.Y - 4, t.Width + 4, t.Height + 8); }
    private static PadOption? OptionAt(int i) => i < PadSettings.Options.Length ? PadSettings.Options[i] : null;

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Pop();
            return;
        }

        if (!ui.MouseDown)
            _dragging = null;

        for (var i = 0; i < PadSettings.Options.Length; i++)
        {
            var o = PadSettings.Options[i];
            if (PadSettings.IsSwitch(o))
                continue;
            if (ui.Clicked(LeftArrow(i))) { _rows.Focus = i; Apply(PadSettings.Step(T, o, -1)); return; }
            if (ui.Clicked(RightArrow(i))) { _rows.Focus = i; Apply(PadSettings.Step(T, o, +1)); return; }
            if (ui.Clicked(TrackHit(i)) || (_dragging == o && ui.MouseDown))
            {
                _rows.Focus = i;
                _dragging = o;
                var t = Track(i);
                Apply(PadSettings.SetFraction(T, o, (ui.X - t.X) / Math.Max(1f, t.Width)));
                return;
            }
        }

        if (ui.NavX != 0 && OptionAt(_rows.Focus) is { } focused)
            Apply(PadSettings.Step(T, focused, ui.NavX));

        var picked = _rows.Update(in ui);
        if (picked is null)
            return;
        if (picked != "reset")
            _confirmReset = false;
        switch (picked)
        {
            case "bindings":
                fe.Push(new ControllerBindingsScreen(_fe));
                break;
            case "reset":
                if (_confirmReset)
                {
                    _fe.Host.ResetPadConfig();
                    _fe.Sfx?.Play(Audio.WorldSfx.UiClick, 0.65f);
                    _confirmReset = false;
                }
                else
                {
                    _confirmReset = true;   // a second press resets
                }
                break;
            case "back":
                fe.Pop();
                break;
            default:
                if (Enum.TryParse<PadOption>(picked, out var o) && PadSettings.IsSwitch(o))
                    Apply(PadSettings.Step(T, o, 1));
                break;
        }
    }

    private void Apply(bool changed)
    {
        if (!changed)
            return;
        _fe.Sfx?.Play(Audio.WorldSfx.UiClick, 0.65f);
        _fe.Host.PadConfigChanged();
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        p.Divider(sb, _win.X + 10, _win.Y + Top - 4, W - 20);
        for (var i = 0; i < RowCount; i++)
        {
            var r = RowRect(i);
            var focused = _rows.Focus == i;
            if (OptionAt(i) is not { } o)
            {
                var b = new Rectangle(r.X + (r.Width - 130) / 2, r.Y, 130, r.Height);
                p.Button(sb, b, true, focused);
                if (focused)
                    MenuArt.FocusTicks(sb, p, b);
                continue;
            }

            if (focused)
                p.Rect(sb, r, Palette.Named("soot"));
            p.Divider(sb, r.X, r.Bottom + 1, r.Width);
            var c = Control(i);
            if (PadSettings.IsSwitch(o))
            {
                SettingsScreen.Switch(sb, p, new Rectangle(c.Right - 30, c.Y + 2, 30, c.Height - 4), PadSettings.IsOn(T, o));
                continue;
            }

            p.ArrowButton(sb, LeftArrow(i), true, true, false);
            p.ArrowButton(sb, RightArrow(i), false, true, false);
            var bar = Track(i);
            p.Rect(sb, bar, Palette.Named("void"));
            p.Rect(sb, bar.X + 1, bar.Y + 1, bar.Width - 2, bar.Height - 2, Palette.Named("graphite"));
            var fill = (int)MathF.Round((bar.Width - 2) * PadSettings.Fraction(T, o));
            if (fill > 0)
            {
                p.Rect(sb, bar.X + 1, bar.Y + 1, fill, 3, Palette.Named("gold"));
                p.Rect(sb, bar.X + 1, bar.Y + 1, fill, 1, Palette.Named("lamplight"));
            }
            var knob = new Rectangle(Math.Clamp(bar.X + 1 + fill - 2, bar.X, bar.Right - 5), bar.Y - 2, 5, 9);
            p.Rect(sb, knob, Palette.Named("void"));
            p.Rect(sb, knob.X + 1, knob.Y + 1, knob.Width - 2, knob.Height - 2,
                focused || _dragging == o ? Palette.Named("ivory") : Palette.Named("cream"));
            p.Rect(sb, knob.X + 1, knob.Bottom - 2, knob.Width - 2, 1, Palette.Named("tan"));
        }
    }

    public void DrawText(in UiText t)
    {
        t.Draw("Controller", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        var name = _fe.Host.ControllerName;
        var status = name is null
            ? "No controller connected. Plug one in at any time."
            : $"{name} ({(_fe.Host.PadStyle == PadStyle.PlayStation ? "PlayStation" : "Xbox")} buttons)";
        t.Draw(status, _win.X + 16, _win.Y + 19f, HudLayout.Small, name is null ? Palette.Named("pebble") : Palette.Named("tan"));

        for (var i = 0; i < RowCount; i++)
        {
            var r = RowRect(i);
            var ty = r.Y + (r.Height - HudLayout.Body) / 2f - 0.5f;
            var focused = _rows.Focus == i;
            if (OptionAt(i) is not { } o)
            {
                var label = Extra[i - PadSettings.Options.Length] switch
                {
                    "bindings" => "Button mapping",
                    "reset" => _confirmReset ? "Press again to reset" : "Reset to defaults",
                    _ => "Back"
                };
                t.Draw(label, r.Center.X, ty, HudLayout.Body, focused ? Palette.Named("ivory") : Palette.Named("cream"), TextAlign.Center);
                continue;
            }

            t.Draw(PadSettings.Label(o), r.X + 6, ty, HudLayout.Body, Palette.Named("paper"));
            var c = Control(i);
            if (PadSettings.IsSwitch(o))
                t.Draw(PadSettings.ValueText(T, o), c.Right - 36, ty, HudLayout.Small, Palette.Named("tan"), TextAlign.Right);
            else
                t.Draw(PadSettings.ValueText(T, o), c.Right, ty, HudLayout.Small, Palette.Named("gold"), TextAlign.Right);
        }
    }
}

/// <summary>
/// Settings → Controller → Button mapping: every action and its button. Pick one, then press the button for it on
/// the controller; a button already doing something there swaps over (<see cref="PadSettings.Rebind"/>).
/// </summary>
public sealed class ControllerBindingsScreen : IMenuScreen
{
    private const int W = 440, RowH = 14, Top = 34, ColW = 206;
    private static readonly int PerColumn = (PadSettings.Remappable.Length + 1) / 2;
    private readonly FrontEnd _fe;
    private readonly ButtonSet _cells = new();   // every action, then Back
    private readonly Rectangle _win;
    private PadAction? _listening;
    private string? _note;

    public ControllerBindingsScreen(FrontEnd fe)
    {
        _fe = fe;
        _win = MenuArt.Centered(W, Top + PerColumn * RowH + 40);
        _cells.Set(PadSettings.Remappable.Select(a => new MenuButton(a.ToString(), "")).Append(new MenuButton("back", "Back")),
            PadSettings.Remappable.Select((_, i) => CellRect(i)).Append(BackRect));
    }

    private Rectangle BackRect => new(_win.X + (W - 110) / 2, _win.Bottom - 24, 110, 16);

    public bool Dims => true;

    private Rectangle CellRect(int i)
    {
        var col = i / PerColumn;
        var row = i % PerColumn;
        return new Rectangle(_win.X + 12 + col * (ColW + 4), _win.Y + Top + row * RowH, ColW, RowH - 2);
    }

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (_listening is { } action)
        {
            // Read the pad before anything else, so B or Start can be bound like any other button.
            var pressed = _fe.Host.PadButtonsPressed;
            if (pressed != PadButton.None)
            {
                var swapped = PadSettings.Rebind(_fe.Host.PadConfig.Bindings, action, pressed);
                _fe.Host.PadConfigChanged();
                _fe.Sfx?.Play(Audio.WorldSfx.UiClick, 0.65f);
                _note = swapped is { } s
                    ? $"{PadSettings.ShortName(s)} moved to {Glyph(_fe.Host.PadConfig.Bindings.Primary(s))}."
                    : null;
                _listening = null;
            }
            else if (ui.Cancel || ui.Click)
            {
                _listening = null;   // Esc or a mouse click: leave it as it was
                _note = null;
            }
            return;
        }

        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Pop();
            return;
        }

        var id = _cells.Update(in ui);
        if (id == "back")
        {
            fe.Pop();
            return;
        }
        if (id is not null && Enum.TryParse<PadAction>(id, out var a))
        {
            _listening = a;
            _note = null;
        }
    }

    private string Glyph(PadButton b) => b == PadButton.None ? "-" : PadGlyphs.Name(b, _fe.Host.PadStyle);

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        p.Divider(sb, _win.X + 10, _win.Y + Top - 4, W - 20);
        for (var i = 0; i < PadSettings.Remappable.Length; i++)
        {
            var r = CellRect(i);
            var a = PadSettings.Remappable[i];
            if (_listening == a)
                p.Rect(sb, r, Palette.Named("rust"));
            else if (_cells.Focus == i)
                p.Rect(sb, r, Palette.Named("soot"));
            var chip = new Rectangle(r.Right - 58, r.Y + 1, 56, r.Height - 2);
            p.Rect(sb, chip, Palette.Named("void"));
            p.Rect(sb, UiPainter.Inset(chip, 1), Palette.Named("graphite"));
        }

        var backFocused = _cells.Focus == PadSettings.Remappable.Length;
        p.Button(sb, BackRect, true, backFocused);
        if (backFocused)
            MenuArt.FocusTicks(sb, p, BackRect);
    }

    public void DrawText(in UiText t)
    {
        t.Draw("Button mapping", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        var hint = _listening is { } l
            ? $"Press a controller button for \"{PadSettings.ShortName(l)}\". Esc leaves it as it is."
            : _note ?? "Pick an action, then press its new button on the controller.";
        t.Draw(hint, _win.X + 16, _win.Y + 19f, HudLayout.Small,
            _listening is not null ? Palette.Named("lamplight") : Palette.Named("tan"));

        var b = _fe.Host.PadConfig.Bindings;
        for (var i = 0; i < PadSettings.Remappable.Length; i++)
        {
            var r = CellRect(i);
            var a = PadSettings.Remappable[i];
            var ty = r.Y + (r.Height - HudLayout.Small) / 2f - 0.5f;
            t.Draw(PadSettings.ShortName(a), r.X + 4, ty, HudLayout.Small,
                _cells.Focus == i || _listening == a ? Palette.Named("ivory") : Palette.Named("paper"));
            var glyph = _listening == a ? "..." : Glyph(b.Primary(a));
            t.Draw(glyph, r.Right - 30, ty, HudLayout.Small, glyph == "-" ? Palette.Named("pebble") : Palette.Named("gold"), TextAlign.Center);
        }

        var back = BackRect;
        t.Draw("Back", back.Center.X, back.Y + (back.Height - HudLayout.Body) / 2f - 0.5f, HudLayout.Body,
            Palette.Named("cream"), TextAlign.Center);
    }
}
