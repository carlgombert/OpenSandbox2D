using FreeTown.Rendering;
using FreeTown.Story;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui.Menus;

/// <summary>New game: pick Story (prologue, missions, locks) or Free play (no story, everything open).</summary>
public sealed class GameModeScreen : IMenuScreen
{
    private const int W = 300, H = 140;
    private readonly int _slot;
    private readonly ButtonSet _cards = new() { Horizontal = true };
    private readonly Rectangle _win = MenuArt.Centered(W, H);

    private static readonly (string Id, string Title, string Body)[] Cards =
    {
        (GameModes.StoryId, "Story",
            "Start on the 6:40. The train breaks down outside town, and you stay in Rîbniţa until it runs again."),
        (GameModes.FreePlayId, "Free play",
            "No story. Start in the town center with every door open and the trains running.")
    };

    public GameModeScreen(int slot)
    {
        _slot = slot;
        var y = _win.Y + 24;
        _cards.Set(
            Cards.Select(c => new MenuButton(c.Id, c.Title)),
            new[] { new Rectangle(_win.X + 12, y, 132, 90), new Rectangle(_win.Right - 144, y, 132, 90) });
        _cards.Focus = 0;
    }

    public bool Dims => true;

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Pop();
            return;
        }

        if (_cards.Update(in ui) is { } id)
            fe.Host.NewGame(_slot, GameModes.Parse(id));
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        _cards.DrawPixels(sb, p);
        for (var i = 0; i < Cards.Length; i++)
        {
            var r = _cards.Rects[i];
            p.Divider(sb, r.X + 8, r.Y + 19, r.Width - 16);
        }
    }

    public void DrawText(in UiText t)
    {
        t.Draw("New game", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        for (var i = 0; i < Cards.Length; i++)
        {
            var r = _cards.Rects[i];
            var on = i == _cards.Focus;
            t.Draw(Cards[i].Title, r.Center.X, r.Y + 6f, HudLayout.Title, on ? Palette.Gold : Palette.Named("cream"), TextAlign.Center);
            var y = r.Y + 26f;
            foreach (var line in t.Wrap(Cards[i].Body, HudLayout.Small, r.Width - 16))
            {
                t.Draw(line, r.X + 8, y, HudLayout.Small, on ? Palette.Named("ivory") : Palette.Named("paper"));
                y += 8.5f;
            }
        }

        t.Draw($"Slot {_slot}", _win.Right - 20, _win.Bottom - 13f, HudLayout.Small, Palette.Named("tan"), TextAlign.Right);
    }
}
