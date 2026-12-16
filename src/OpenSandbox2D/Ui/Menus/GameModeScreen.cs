using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>New game: pick Story (prologue, missions, locks, no police) or Free play (no story, everything open, optional police).</summary>
public sealed class GameModeScreen : IMenuScreen
{
    private const int W = 300, H = 166;
    private readonly int _slot;
    private readonly ButtonSet _cards = new() { Horizontal = true };
    private readonly Rectangle _win = MenuArt.Centered(W, H);
    private readonly Rectangle _policeBtn;
    private bool _freePlayPolice;
    private bool _focusPolice;
    private float _lastX = float.NaN, _lastY = float.NaN;

    private static readonly (string Id, string Title, string Body)[] Cards =
    {
        (GameModes.StoryId, "Story",
            "Start on the 6:40. The train breaks down outside town, and you stay in Rîbniţa until it runs again. No police."),
        (GameModes.FreePlayId, "Free play",
            "No story. Start in the town center with every door open and the trains running.")
    };

    public GameModeScreen(int slot, bool freePlayPolice = true)
    {
        _slot = slot;
        _freePlayPolice = freePlayPolice;
        var y = _win.Y + 24;
        _cards.Set(
            Cards.Select(c => new MenuButton(c.Id, c.Title)),
            new[] { new Rectangle(_win.X + 12, y, 132, 94), new Rectangle(_win.Right - 144, y, 132, 94) });
        _cards.Focus = 0;
        _policeBtn = new Rectangle(_win.Right - 144, y + 100, 132, 18);
    }

    public bool Dims => true;

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Pop();
            return;
        }

        var moved = ui.X != _lastX || ui.Y != _lastY;
        _lastX = ui.X;
        _lastY = ui.Y;

        if (ui.Over(_policeBtn))
        {
            if (moved)
                _focusPolice = true;
            if (ui.Click)
            {
                _focusPolice = true;
                _freePlayPolice = !_freePlayPolice;
                ButtonSet.Activated?.Invoke();
                return;
            }
        }
        else if ((moved || ui.Click) && _cards.Rects.Any(ui.Over))
        {
            _focusPolice = false;
        }

        if (ui.NavY != 0)
        {
            if (!_focusPolice && ui.NavY > 0)
            {
                _focusPolice = true;
                _cards.Focus = 1;
                return;
            }
            if (_focusPolice && ui.NavY < 0)
            {
                _focusPolice = false;
                _cards.Focus = 1;
                return;
            }
        }

        if (_focusPolice)
        {
            if (ui.Confirm || ui.NavX != 0)
            {
                _freePlayPolice = !_freePlayPolice;
                ButtonSet.Activated?.Invoke();
            }
            return;
        }

        if (_cards.Update(in ui) is { } id)
        {
            var mode = GameModes.Parse(id);
            fe.Host.NewGame(_slot, mode, mode == GameMode.FreePlay ? _freePlayPolice : null);
        }
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        for (var i = 0; i < Cards.Length; i++)
        {
            var r = _cards.Rects[i];
            var on = !_focusPolice && i == _cards.Focus;
            p.Button(sb, r, true, on);
            if (on)
                MenuArt.FocusTicks(sb, p, r);
            p.Divider(sb, r.X + 8, r.Y + 19, r.Width - 16);
        }

        p.Button(sb, _policeBtn, true, _focusPolice);
        if (_focusPolice)
            MenuArt.FocusTicks(sb, p, _policeBtn);
    }

    public void DrawText(in UiText t)
    {
        t.Draw("New game", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        for (var i = 0; i < Cards.Length; i++)
        {
            var r = _cards.Rects[i];
            var on = !_focusPolice && i == _cards.Focus;
            t.Draw(Cards[i].Title, r.Center.X, r.Y + 6f, HudLayout.Title, on ? Palette.Gold : Palette.Named("cream"), TextAlign.Center);
            var y = r.Y + 26f;
            foreach (var line in t.Wrap(Cards[i].Body, HudLayout.Small, r.Width - 16))
            {
                t.Draw(line, r.X + 8, y, HudLayout.Small, on ? Palette.Named("ivory") : Palette.Named("paper"));
                y += 8.5f;
            }
        }

        var pLabel = _freePlayPolice ? "Police: On" : "Police: Off";
        var pColor = _focusPolice ? Palette.Named("ivory") : _freePlayPolice ? Palette.Named("cream") : Palette.Named("tan");
        t.Draw(pLabel, _policeBtn.Center.X, _policeBtn.Y + (_policeBtn.Height - HudLayout.Body) / 2f - 0.5f,
            HudLayout.Body, pColor, TextAlign.Center);

        t.Draw($"Slot {_slot}", _win.Right - 20, _win.Bottom - 13f, HudLayout.Small, Palette.Named("tan"), TextAlign.Right);
    }
}
