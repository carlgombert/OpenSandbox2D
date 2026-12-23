using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>One frame of input for the front-end menus (title, pause, saves, settings), in virtual pixels.</summary>
public static class MenuInput
{
    /// <summary>Keyboard and mouse plus the mapped gamepad (<paramref name="pad"/>, cursor mode; default = none).</summary>
    public static UiInput From(Input input, bool pointerActive, float vx, float vy, in Core.Pad.PadIntent pad = default)
    {
        var navX = input.WasPressed(Keys.Left) || input.WasPressed(Keys.A) ? -1
            : input.WasPressed(Keys.Right) || input.WasPressed(Keys.D) ? 1 : pad.NavX;
        var navY = input.WasPressed(Keys.Up) || input.WasPressed(Keys.W) ? -1
            : input.WasPressed(Keys.Down) || input.WasPressed(Keys.S) ? 1 : pad.NavY;
        var wheel = input.WheelNotches != 0 ? input.WheelNotches : -pad.HotbarScroll;
        return new UiInput(
            vx, vy, pointerActive,
            Click: pointerActive && (input.WasMousePressed(MouseButton.Left) || pad.Click),
            RightClick: pointerActive && (input.WasMousePressed(MouseButton.Right) || pad.Undo),
            Wheel: wheel,
            NavX: navX,
            NavY: navY,
            Confirm: input.WasPressed(Keys.Enter) || input.WasPressed(Keys.Space) || pad.Confirm,
            Cancel: input.WasPressed(Keys.Escape) || input.WasPressed(Keys.Back) || pad.Cancel,
            MouseDown: pointerActive && (input.IsMouseDown(MouseButton.Left) || pad.Hold));
    }
}

public sealed record MenuButton(string Id, string Label, bool Enabled = true, string? Hint = null);

/// <summary>
/// A set of buttons laid out by the caller. Mouse hover focuses a button; arrows move focus; click or
/// Enter activates. Returns the activated button's id.
/// </summary>
public sealed class ButtonSet
{
    private float _lastX = float.NaN, _lastY = float.NaN;

    public List<MenuButton> Buttons { get; } = new();
    public List<Rectangle> Rects { get; } = new();
    public int Focus { get; set; }
    public bool Horizontal { get; init; }

    /// <summary>Played when any button is activated (set by the front end for its click sound).</summary>
    public static Action? Activated { get; set; }

    public MenuButton? Focused => Focus >= 0 && Focus < Buttons.Count ? Buttons[Focus] : null;

    public void Set(IEnumerable<MenuButton> buttons, IEnumerable<Rectangle> rects)
    {
        Buttons.Clear();
        Buttons.AddRange(buttons);
        Rects.Clear();
        Rects.AddRange(rects);
        if (Focus >= Buttons.Count || Focused is { Enabled: false })
            Focus = FirstEnabled();
    }

    public string? Update(in UiInput ui)
    {
        var moved = ui.X != _lastX || ui.Y != _lastY;
        _lastX = ui.X;
        _lastY = ui.Y;
        for (var i = 0; i < Rects.Count; i++)
        {
            if (!ui.Over(Rects[i]) || !Buttons[i].Enabled)
                continue;
            if (moved)
                Focus = i;
            if (ui.Click)
            {
                Focus = i;
                Activated?.Invoke();
                return Buttons[i].Id;
            }
        }

        var step = Horizontal ? ui.NavX : ui.NavY;
        if (step != 0)
            Step(step);
        if (ui.Confirm && Focused is { Enabled: true } f)
        {
            Activated?.Invoke();
            return f.Id;
        }
        return null;
    }

    private void Step(int dir)
    {
        for (var k = 1; k <= Buttons.Count; k++)
        {
            var i = ((Focus + dir * k) % Buttons.Count + Buttons.Count) % Buttons.Count;
            if (Buttons[i].Enabled)
            {
                Focus = i;
                return;
            }
        }
    }

    private int FirstEnabled()
    {
        var i = Buttons.FindIndex(b => b.Enabled);
        return Math.Max(0, i);
    }

    public void DrawPixels(SpriteBatch sb, UiPainter paint)
    {
        for (var i = 0; i < Buttons.Count; i++)
        {
            var b = Buttons[i];
            paint.Button(sb, Rects[i], b.Enabled, i == Focus && b.Enabled);
            if (i == Focus && b.Enabled)
                MenuArt.FocusTicks(sb, paint, Rects[i]);
        }
    }

    public void DrawText(in UiText t, float size = HudLayout.Body)
    {
        for (var i = 0; i < Buttons.Count; i++)
        {
            var b = Buttons[i];
            var r = Rects[i];
            var c = !b.Enabled ? Palette.Named("pebble") : i == Focus ? Palette.Named("ivory") : Palette.Named("cream");
            t.Draw(b.Label, r.X + r.Width / 2f, r.Y + (r.Height - size) / 2f - 0.5f, size, c, TextAlign.Center);
        }
    }
}

/// <summary>Small drawing helpers shared by the menu screens.</summary>
public static class MenuArt
{
    /// <summary>Gold corner ticks outside a focused button.</summary>
    public static void FocusTicks(SpriteBatch sb, UiPainter p, Rectangle r)
    {
        var c = Palette.Named("lamplight");
        foreach (var (x, y, dx, dy) in new[] { (r.X - 2, r.Y - 2, 1, 1), (r.Right + 1, r.Y - 2, -1, 1), (r.X - 2, r.Bottom + 1, 1, -1), (r.Right + 1, r.Bottom + 1, -1, -1) })
        {
            p.Rect(sb, Math.Min(x, x + dx * 2), y, 3, 1, c);
            p.Rect(sb, x, Math.Min(y, y + dy * 2), 1, 3, c);
        }
    }

    /// <summary>Darken everything under a modal.</summary>
    public static void Dim(SpriteBatch sb, UiPainter p, float amount = 0.55f) =>
        p.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Named("void") * amount);

    /// <summary>A titled window: brass-rimmed panel with a red header strip.</summary>
    public static Rectangle Window(SpriteBatch sb, UiPainter p, Rectangle r)
    {
        p.Panel(sb, r, PanelStyle.Window);
        return p.Header(sb, r);
    }

    public static Rectangle Centered(int w, int h) => new((HudLayout.W - w) / 2, (HudLayout.H - h) / 2, w, h);

    public static Rectangle CloseRect(Rectangle window) => new(window.Right - 15, window.Y + 4, 11, 11);
}
