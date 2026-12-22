using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>Esc in the world: a column of actions and a card about the game in progress.</summary>
public sealed class PauseScreen : IMenuScreen
{
    private const int W = 300, H = 263;
    private readonly ButtonSet _buttons = new();
    private readonly Rectangle _win = MenuArt.Centered(W, H);
    private readonly FrontEnd _fe;
    private bool _shownPolice;
    private bool _shownHosting;

    public PauseScreen(FrontEnd fe)
    {
        _fe = fe;
        RebuildButtons();
    }

    private void RebuildButtons()
    {
        var focus = _buttons.Focus;
        _shownPolice = _fe.Host.PoliceEnabled;
        _shownHosting = _fe.Host.HostingLan;
        var items = new[]
        {
            new MenuButton("resume", "Resume"),
            new MenuButton("save", "Save Game", _fe.Host.CanSave),
            new MenuButton("load", "Load Game", _fe.Host.Saves.List().Any(s => s.Data is not null)),
            new MenuButton("achievements", "Achievements"),
            new MenuButton("stats", "Stats"),
            new MenuButton("settings", "Settings"),
            new MenuButton("controls", "Controls"),
            _fe.Host.InArenaMatch
                ? new MenuButton("leavematch", "Leave Match")
                : new MenuButton("unstuck", "Get Unstuck", _fe.Host.CanUnstick),
            _shownHosting
                ? new MenuButton("lan", "Close LAN Game")
                : new MenuButton("lan", "Open to LAN", _fe.Host.CanHostLan),
            new MenuButton("police", _shownPolice ? "Police: On" : "Police: Off", _fe.Host.CanTogglePolice),
            new MenuButton("title", "Quit to Title"),
            new MenuButton("quit", "Quit Game")
        };
        var x = _win.X + 12;
        var y0 = _win.Y + 22;
        _buttons.Set(items, items.Select((_, i) => new Rectangle(x, y0 + i * 19, 112, 17)));
        if (focus >= 0 && focus < items.Length && items[focus].Enabled)
            _buttons.Focus = focus;
    }

    public bool Dims => true;

    private Rectangle Card => new(_win.X + 136, _win.Y + 24, W - 148, H - 36);

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (fe.Host.PoliceEnabled != _shownPolice || fe.Host.HostingLan != _shownHosting)
            RebuildButtons();

        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Host.Resume();
            return;
        }

        switch (_buttons.Update(in ui))
        {
            case "resume":
                fe.Host.Resume();
                break;
            case "save":
                fe.Push(new SlotsScreen(SlotsMode.Save, fe));
                break;
            case "load":
                fe.Push(new SlotsScreen(SlotsMode.Load, fe));
                break;
            case "achievements":
                fe.Push(new AchievementsScreen(fe));
                break;
            case "stats":
                fe.Push(new StatsScreen(fe));
                break;
            case "settings":
                fe.Push(new SettingsScreen(fe));
                break;
            case "controls":
                fe.Push(new ControlsScreen());
                break;
            case "leavematch":
                fe.Push(new ConfirmScreen("Leave the match?",
                    fe.Host.LeavingArenaEndsItForAll
                        ? "You're hosting: this ends the match for everyone. No prize purse is paid."
                        : "You forfeit the match and its prize purse, and walk back to the Arena lobby.",
                    "Leave", "Stay", fe.Host.LeaveArenaMatch, danger: true));
                break;
            case "unstuck":
                fe.Host.Unstick();
                fe.Host.Resume();
                break;
            case "lan" when fe.Host.HostingLan:
                fe.Host.StopHostingLan();
                break;
            case "lan":
                fe.Host.HostLan();
                break;
            case "police":
                fe.Host.SetFreePlayPolice(!fe.Host.PoliceEnabled);
                RebuildButtons();
                break;
            case "title":
                Leave(fe, "Quit to the title screen?", fe.Host.QuitToTitle);
                break;
            case "quit":
                Leave(fe, "Quit the game?", fe.Host.QuitGame);
                break;
        }
    }

    private static void Leave(FrontEnd fe, string question, Action go)
    {
        if (!fe.Host.HasUnsavedProgress)
        {
            go();
            return;
        }

        fe.Push(new ConfirmScreen(question,
            "Anything you did since your last save will be lost. Sleeping in a bed saves too.",
            "Quit", "Stay", go, danger: true));
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        _buttons.DrawPixels(sb, p);

        var c = Card;
        p.Panel(sb, c, PanelStyle.Paper);
        var night = HudFormat.IsNight(_fe.Host.Info.Hour);
        p.Sprite(sb, night ? "ui_moon" : "ui_sun", c.Right - 18, c.Y + 7);
        p.Divider(sb, c.X + 8, c.Y + 37, c.Width - 16);
        p.Sprite(sb, "ui_coin", c.X + 9, c.Y + 46);
        p.Sprite(sb, "ui_trophy", c.X + 9, c.Y + 86);
        p.Divider(sb, c.X + 8, c.Bottom - 34, c.Width - 16);
    }

    public void DrawText(in UiText t)
    {
        t.Draw("Paused", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        _buttons.DrawText(in t);

        var info = _fe.Host.Info;
        var c = Card;
        var ink = Palette.Named("ink");
        var soft = Palette.Named("sepia");
        t.Draw($"Day {info.Day}", c.X + 10, c.Y + 7f, HudLayout.Title + 2, ink, shadow: false);
        t.Draw(SaveFormat.Clock(info.Hour), c.X + 10, c.Y + 22f, HudLayout.Body, soft, shadow: false);
        t.Draw($"{info.Cash:N0}", c.X + 22, c.Y + 45.5f, HudLayout.Body, Palette.Named("brassdark"), shadow: false);
        t.Draw(info.Location, c.X + 10, c.Y + 60f, HudLayout.Body, ink, shadow: false);
        t.Draw($"Played {SaveFormat.PlayTime(info.PlaySeconds)}", c.X + 10, c.Y + 72f, HudLayout.Small, soft, shadow: false);
        var ach = _fe.Host.AchievementRows;
        var unlocked = ach.Count(r => r.Unlocked);
        t.Draw($"{unlocked} / {ach.Count} achievements", c.X + 23, c.Y + 88f, HudLayout.Small, Palette.Named("brassdark"), shadow: false);

        var slot = _fe.Host.ActiveSlot;
        var saved = slot is { } s ? _fe.Host.Saves.TryRead(s) : null;
        var line1 = !_fe.Host.CanSave ? "LAN guest" : slot is { } n ? $"Slot {n}" : "Not saved yet";
        var line2 = !_fe.Host.CanSave ? "The host's town: nothing to save"
            : saved is not null
            ? (_fe.Host.HasUnsavedProgress ? "Unsaved changes" : "All progress saved")
            : "Save from this menu or sleep";
        t.Draw(line1, c.X + 10, c.Bottom - 28f, HudLayout.Small, ink, shadow: false);
        t.Draw(line2, c.X + 10, c.Bottom - 18f, HudLayout.Small,
            _fe.Host.HasUnsavedProgress ? Palette.Named("crimson") : Palette.Named("emerald"), shadow: false);
    }
}
