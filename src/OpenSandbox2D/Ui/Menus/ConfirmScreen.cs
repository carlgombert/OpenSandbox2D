using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>A yes/no question in a small window. Esc or "No" pops it; "Yes" pops it, then runs the action.</summary>
public sealed class ConfirmScreen : IMenuScreen
{
    private const int W = 220, H = 92;
    private readonly string _title;
    private readonly string _message;
    private readonly Action _onYes;
    private readonly ButtonSet _buttons = new() { Horizontal = true };
    private readonly Rectangle _win = MenuArt.Centered(W, H);

    public ConfirmScreen(string title, string message, string yes, string no, Action onYes, bool danger = false)
    {
        _title = title;
        _message = message;
        _onYes = onYes;
        var y = _win.Bottom - 26;
        _buttons.Set(
            new[] { new MenuButton("no", no), new MenuButton("yes", yes) },
            new[] { new Rectangle(_win.X + 14, y, 90, 18), new Rectangle(_win.Right - 104, y, 90, 18) });
        _buttons.Focus = danger ? 0 : 1;
    }

    public bool Dims => true;

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Pop();
            return;
        }

        switch (_buttons.Update(in ui))
        {
            case "no":
                fe.Pop();
                break;
            case "yes":
                fe.Pop();
                _onYes();
                break;
        }
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        _buttons.DrawPixels(sb, p);
    }

    public void DrawText(in UiText t)
    {
        t.Draw(_title, _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        var y = _win.Y + 24f;
        foreach (var line in t.Wrap(_message, HudLayout.Small, W - 28))
        {
            t.Draw(line, _win.X + 14, y, HudLayout.Small, Palette.Named("paper"));
            y += 9f;
        }

        _buttons.DrawText(in t);
    }
}
