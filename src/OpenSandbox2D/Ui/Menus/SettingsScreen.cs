using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>Options that apply at once and are kept in settings.json: display, sound, autosave; plus a controls page.</summary>
public sealed class SettingsScreen : IMenuScreen
{
    private const int W = 286, RowH = 20;
    private static readonly string[] Rows = { "fullscreen", "scale", "volume", "music", "autosave", "police", "controller", "controls", "back" };
    private readonly FrontEnd _fe;
    private readonly ButtonSet _rows = new();
    private readonly Rectangle _win = MenuArt.Centered(W, 24 + Rows.Length * RowH + 14);
    private string? _draggingSlider;
    private string? _hoveredSlider;

    public SettingsScreen(FrontEnd fe)
    {
        _fe = fe;
        Layout();
    }

    public bool Dims => true;

    private GameSettings S => _fe.Host.Settings;

    private bool PoliceValue => _fe.Host.CanTogglePolice || _fe.Host.IsLanGuest ? _fe.Host.PoliceEnabled : S.FreePlayPolice;

    private Rectangle RowRect(int i) => new(_win.X + 10, _win.Y + 22 + i * RowH, W - 20, RowH - 3);
    private Rectangle Control(int i) { var r = RowRect(i); return new Rectangle(r.Right - 122, r.Y + 1, 118, r.Height - 2); }
    private Rectangle SliderControl(int i) { var c = Control(i); return new Rectangle(c.X, c.Y, c.Width - 26, c.Height); }
    private Rectangle LeftArrow(int i) { var c = IsSliderRow(Rows[i]) ? SliderControl(i) : Control(i); return new Rectangle(c.X, c.Y, 13, c.Height); }
    private Rectangle RightArrow(int i) { var c = IsSliderRow(Rows[i]) ? SliderControl(i) : Control(i); return new Rectangle(c.Right - 13, c.Y, 13, c.Height); }
    private Rectangle SliderTrack(int i) { var c = SliderControl(i); return new Rectangle(c.X + 17, c.Y + c.Height / 2 - 2, c.Width - 34, 5); }
    private Rectangle SliderHitRect(int i) { var t = SliderTrack(i); return new Rectangle(t.X - 2, t.Y - 5, t.Width + 4, t.Height + 10); }
    private static bool IsSliderRow(string id) => id is "volume" or "music";

    private void Layout()
    {
        var buttons = Rows.Select(id => new MenuButton(id, "",
            id == "scale" ? !S.Fullscreen
            : id == "police" ? !_fe.Host.IsLanGuest
            : true));
        _rows.Set(buttons, Rows.Select((_, i) => RowRect(i)));
    }

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            _draggingSlider = null;
            Close(fe);
            return;
        }

        _hoveredSlider = null;
        if (!ui.MouseDown)
            _draggingSlider = null;

        // Click or drag directly on the volume/music slider track for live tactile scrubbing.
        for (var i = 0; i < Rows.Length; i++)
        {
            var id = Rows[i];
            if (!IsSliderRow(id) || !_rows.Buttons[i].Enabled)
                continue;
            if (ui.Over(SliderHitRect(i)))
                _hoveredSlider = id;
            if (ui.Clicked(SliderHitRect(i)))
            {
                _rows.Focus = i;
                _draggingSlider = id;
                SetSliderFromX(id, SliderTrack(i), ui.X, playClick: true);
                return;
            }
            if (_draggingSlider == id && ui.MouseDown)
            {
                _rows.Focus = i;
                SetSliderFromX(id, SliderTrack(i), ui.X, playClick: true);
                return;
            }
        }

        // arrows (mouse) and left/right (keys) adjust stepped values
        for (var i = 0; i < Rows.Length; i++)
        {
            if (Rows[i] is not ("scale" or "volume" or "music") || !_rows.Buttons[i].Enabled)
                continue;
            if (ui.Clicked(LeftArrow(i))) { _rows.Focus = i; Adjust(Rows[i], -1); return; }
            if (ui.Clicked(RightArrow(i))) { _rows.Focus = i; Adjust(Rows[i], +1); return; }
        }

        if (ui.NavX != 0 && _rows.Focused is { Enabled: true } f)
        {
            if (f.Id is "scale" or "volume" or "music")
                Adjust(f.Id, ui.NavX);
            else if (f.Id is "fullscreen" or "autosave" or "police")
                Toggle(f.Id);
        }

        switch (_rows.Update(in ui))
        {
            case "fullscreen":
            case "autosave":
            case "police":
                Toggle(_rows.Focused!.Id);
                break;
            case "controller":
                fe.Push(new ControllerScreen(_fe));
                break;
            case "controls":
                fe.Push(new ControlsScreen());
                break;
            case "back":
                Close(fe);
                break;
        }
    }

    private void Toggle(string id)
    {
        if (id == "fullscreen")
        {
            S.Fullscreen = !S.Fullscreen;
            Changed();
        }
        else if (id == "autosave")
        {
            S.AutosaveOnSleep = !S.AutosaveOnSleep;
            Changed();
        }
        else if (id == "police")
        {
            if (_fe.Host.CanTogglePolice)
            {
                _fe.Host.SetFreePlayPolice(!_fe.Host.PoliceEnabled);
                var focus = _rows.Focus;
                Layout();
                _rows.Focus = focus;
            }
            else if (!_fe.Host.IsLanGuest)
            {
                S.FreePlayPolice = !S.FreePlayPolice;
                Changed();
            }
        }
    }

    private void SetSliderFromX(string id, Rectangle track, float pointerX, bool playClick)
    {
        var usable = Math.Max(1f, track.Width - 2f);
        var frac = Math.Clamp((pointerX - (track.X + 1f)) / usable, 0f, 1f);
        var value = Math.Clamp((int)MathF.Round(frac * 10f), 0, 10);
        var prev = id == "music" ? S.MusicVolume : S.Volume;
        if (value == prev)
            return;
        if (id == "music")
            S.MusicVolume = value;
        else
            S.Volume = value;
        if (playClick)
            _fe.Sfx?.Play(Audio.WorldSfx.UiClick, 0.65f);
        Changed();
    }

    private void Adjust(string id, int d)
    {
        if (id == "scale")
            S.WindowScale = Math.Clamp(S.WindowScale + d, GameSettings.MinScale, GameSettings.MaxScale);
        else if (id == "music")
            S.MusicVolume = Math.Clamp(S.MusicVolume + d, 0, 10);
        else
            S.Volume = Math.Clamp(S.Volume + d, 0, 10);
        _fe.Sfx?.Play(Audio.WorldSfx.UiClick, 0.65f);
        Changed();
    }

    private void Changed()
    {
        _fe.Host.SettingsChanged();
        var focus = _rows.Focus;
        Layout();
        _rows.Focus = focus;
    }

    private static void Close(FrontEnd fe) => fe.Pop();

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        for (var i = 0; i < Rows.Length; i++)
        {
            var r = RowRect(i);
            var id = Rows[i];
            var focused = _rows.Focus == i;
            if (id is "controller" or "controls" or "back")
            {
                var b = new Rectangle(r.X + (r.Width - 110) / 2, r.Y, 110, r.Height);
                p.Button(sb, b, true, focused);
                if (focused)
                    MenuArt.FocusTicks(sb, p, b);
                continue;
            }

            if (focused)
                p.Rect(sb, r, Palette.Named("soot"));
            p.Divider(sb, r.X, r.Bottom + 1, r.Width);
            var enabled = _rows.Buttons[i].Enabled;
            var c = Control(i);
            switch (id)
            {
                case "fullscreen":
                case "autosave":
                case "police":
                    var on = id == "fullscreen" ? S.Fullscreen : id == "autosave" ? S.AutosaveOnSleep : PoliceValue;
                    Switch(sb, p, new Rectangle(c.Right - 30, c.Y + 2, 30, c.Height - 4), on, enabled);
                    break;
                case "scale":
                case "volume":
                case "music":
                    p.ArrowButton(sb, LeftArrow(i), true, enabled, false);
                    p.ArrowButton(sb, RightArrow(i), false, enabled, false);
                    if (IsSliderRow(id))
                    {
                        var bar = SliderTrack(i);
                        var val = id == "music" ? S.MusicVolume : S.Volume;
                        var active = _draggingSlider == id || _hoveredSlider == id || focused;
                        p.Rect(sb, bar, Palette.Named("void"));
                        p.Rect(sb, bar.X + 1, bar.Y + 1, bar.Width - 2, bar.Height - 2, Palette.Named("graphite"));
                        var fill = (bar.Width - 2) * val / 10;
                        if (fill > 0)
                        {
                            p.Rect(sb, bar.X + 1, bar.Y + 1, fill, 3, Palette.Named("gold"));
                            p.Rect(sb, bar.X + 1, bar.Y + 1, fill, 1, Palette.Named("lamplight"));
                        }

                        // Pixel-art slider thumb knob centered on the current notch.
                        var knobX = bar.X + 1 + fill - 2;
                        var knob = new Rectangle(Math.Clamp(knobX, bar.X, bar.Right - 5), bar.Y - 2, 5, 9);
                        p.Rect(sb, knob, Palette.Named("void"));
                        p.Rect(sb, knob.X + 1, knob.Y + 1, knob.Width - 2, knob.Height - 2,
                            active ? Palette.Named("ivory") : Palette.Named("cream"));
                        p.Rect(sb, knob.X + 1, knob.Bottom - 2, knob.Width - 2, 1, Palette.Named("tan"));
                    }

                    break;
            }
        }
    }

    internal static void Switch(SpriteBatch sb, UiPainter p, Rectangle r, bool on, bool enabled = true)
    {
        p.Rect(sb, r, Palette.Named("void"));
        var inner = UiPainter.Inset(r, 1);
        var track = !enabled ? Palette.Named("soot") : on ? Palette.Named("emerald") : Palette.Named("graphite");
        p.Rect(sb, inner, track);
        var knob = new Rectangle(on ? inner.Right - inner.Height : inner.X, inner.Y, inner.Height, inner.Height);
        p.Rect(sb, knob, enabled ? Palette.Named("cream") : Palette.Named("pebble"));
        p.Rect(sb, knob.X, knob.Y, knob.Width, 1, enabled ? Palette.Named("ivory") : Palette.Named("fog"));
        p.Rect(sb, knob.X, knob.Bottom - 1, knob.Width, 1, enabled ? Palette.Named("tan") : Palette.Named("slate"));
    }

    public void DrawText(in UiText t)
    {
        t.Draw("Settings", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        for (var i = 0; i < Rows.Length; i++)
        {
            var r = RowRect(i);
            var id = Rows[i];
            var ty = r.Y + (r.Height - HudLayout.Body) / 2f - 0.5f;
            if (id is "controller" or "controls" or "back")
            {
                t.Draw(id switch { "controller" => "Controller", "controls" => "Controls", _ => "Back" }, r.Center.X, ty, HudLayout.Body,
                    _rows.Focus == i ? Palette.Named("ivory") : Palette.Named("cream"), TextAlign.Center);
                continue;
            }

            var enabled = _rows.Buttons[i].Enabled;
            var label = id switch
            {
                "fullscreen" => "Fullscreen",
                "scale" => "Window size",
                "volume" => "Sound volume",
                "music" => "Music volume",
                "autosave" => "Autosave when sleeping",
                _ => "Free play police"
            };
            t.Draw(label, r.X + 6, ty, HudLayout.Body, enabled ? Palette.Named("paper") : Palette.Named("pebble"));
            var c = Control(i);
            if (id == "scale")
                t.Draw(S.Fullscreen ? "Fullscreen" : $"{S.WindowScale}x", c.Center.X, ty, HudLayout.Body,
                    enabled ? Palette.Named("gold") : Palette.Named("pebble"), TextAlign.Center);
            else if (IsSliderRow(id))
            {
                var pct = (id == "music" ? S.MusicVolume : S.Volume) * 10;
                t.Draw($"{pct}%", c.Right, ty, HudLayout.Small,
                    pct == 0 ? Palette.Named("pebble") : Palette.Named("gold"), TextAlign.Right);
            }
            else if (id is "fullscreen" or "autosave" or "police")
            {
                var on = id == "fullscreen" ? S.Fullscreen : id == "autosave" ? S.AutosaveOnSleep : PoliceValue;
                t.Draw(on ? "On" : "Off", c.Right - 36, ty, HudLayout.Small,
                    enabled ? Palette.Named("tan") : Palette.Named("pebble"), TextAlign.Right);
            }
        }
    }
}

/// <summary>Read-only list of all game, UI, and Arena controls.</summary>
public sealed class ControlsScreen : IMenuScreen
{
    private static readonly (string Key, string What)[] Keys =
    {
        ("WASD / Arrows", "Walk"),
        ("Shift", "Sprint"),
        ("E / Space / Enter", "Talk, use, open doors"),
        ("Left mouse", "Shoot, strike (unarmed), click UI"),
        ("Right mouse", "Grab, throw / suplex (clinch)"),
        ("C / Ctrl", "Guard (hold), dodge, release"),
        ("1 - 9 / Wheel", "Hotbar (Arena: 1 swaps weapon)"),
        ("R", "Reload weapon"),
        ("I / J / M", "Bag · Journal · Map"),
        ("Q", "Drop held item"),
        ("F", "Decorate / Shop / Blackjack"),
        ("G / V", "Roulette / Slots · Quick Melee"),
        ("Tab (Arena)", "Hold for Match Scoreboard"),
        ("X (Arena)", "Activate Killstreak"),
        ("L (Arena)", "Loadouts / Switch Class"),
        ("Esc", "Close menu / Pause"),
        ("F2", "Screenshot")
    };

    private const int W = 286;
    private readonly Rectangle _win = MenuArt.Centered(W, 28 + Keys.Length * 11 + 26);
    private readonly ButtonSet _back = new();

    public ControlsScreen()
    {
        _back.Set(new[] { new MenuButton("back", "Back") },
            new[] { new Rectangle(_win.X + (W - 80) / 2, _win.Bottom - 22, 80, 17) });
    }

    public bool Dims => true;

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)) || _back.Update(in ui) == "back")
            fe.Pop();
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        for (var i = 0; i < Keys.Length; i++)
        {
            if (i % 2 == 0)
                p.Rect(sb, _win.X + 8, _win.Y + 20 + i * 11, W - 16, 11, Palette.Named("soot") * 0.8f);
        }

        _back.DrawPixels(sb, p);
    }

    public void DrawText(in UiText t)
    {
        // A controller in hand gets its own sheet, read from the live binding table.
        var pad = Core.Pad.PromptGlyphs.Device == Core.Pad.InputDevice.Gamepad;
        IReadOnlyList<(string Key, string What)> rows = pad
            ? Core.Pad.PadControlsSheet.Rows(Core.Pad.PromptGlyphs.Bindings, Core.Pad.PromptGlyphs.Style)
            : Keys;
        t.Draw(pad ? "Controls (controller)" : "Controls", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        for (var i = 0; i < Math.Min(rows.Count, Keys.Length); i++)
        {
            var y = _win.Y + 22f + i * 11;
            t.Draw(rows[i].Key, _win.X + 14, y, HudLayout.Small, Palette.Named("gold"));
            t.Draw(rows[i].What, _win.X + 114, y, HudLayout.Small, Palette.Named("paper"));
        }

        _back.DrawText(in t);
    }
}
