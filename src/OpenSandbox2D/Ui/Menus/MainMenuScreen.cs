using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>Title screen buttons along the platform: Continue, New Game, Load Game, Settings, Quit.</summary>
public sealed class MainMenuScreen : IMenuScreen
{
    private const int BtnW = 70, BtnH = 18, Gap = 6, Y = 240;
    private readonly ButtonSet _buttons = new() { Horizontal = true };
    private SaveSlotInfo? _latest;

    public MainMenuScreen(FrontEnd fe) => Refresh(fe);

    public bool Dims => false;

    public void Refresh(FrontEnd fe)
    {
        var slots = fe.Host.Saves.List();
        var recent = fe.Host.Saves.MostRecentSlot();
        _latest = recent is { } r ? slots[r - 1] : null;
        var anySave = slots.Any(s => s.Data is not null);
        var items = new[]
        {
            new MenuButton("continue", "Continue", recent is not null),
            new MenuButton("new", "New Game"),
            new MenuButton("load", "Load Game", anySave),
            new MenuButton("lan", "Join LAN"),
            new MenuButton("settings", "Settings"),
            new MenuButton("quit", "Quit")
        };
        var x0 = (HudLayout.W - (items.Length * BtnW + (items.Length - 1) * Gap)) / 2;
        _buttons.Set(items, items.Select((_, i) => new Rectangle(x0 + i * (BtnW + Gap), Y, BtnW, BtnH)));
        if (recent is null && _buttons.Focus == 0)
            _buttons.Focus = 1;
    }

    public void Update(in UiInput ui, FrontEnd fe)
    {
        switch (_buttons.Update(in ui))
        {
            case "continue" when _latest is { } s:
                fe.Host.LoadGame(s.Slot);
                break;
            case "new":
                if (fe.Host.Saves.FirstEmptySlot() is { } empty && !fe.Host.Saves.List().Any(x => x.Data is not null))
                    fe.Push(new GameModeScreen(empty, fe.Host.Settings.FreePlayPolice));          // first game ever: no need to pick a slot
                else
                    fe.Push(new SlotsScreen(SlotsMode.NewGame, fe));
                break;
            case "load":
                fe.Push(new SlotsScreen(SlotsMode.Load, fe));
                break;
            case "lan":
                fe.Push(new LanJoinScreen(fe));
                break;
            case "settings":
                fe.Push(new SettingsScreen(fe));
                break;
            case "quit":
                fe.Host.QuitGame();
                break;
        }
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        if (HintText() is not null)
            p.Panel(sb, HintRect, PanelStyle.Plaque);
        _buttons.DrawPixels(sb, p);
    }

    public void DrawText(in UiText t)
    {
        if (HintText() is { } hint)
            t.Draw(hint, HintRect.Center.X, HintRect.Y + 3.5f, HudLayout.Small, Palette.Named("tan"), TextAlign.Center);
        _buttons.DrawText(in t);
    }

    private static Rectangle HintRect => new(HudLayout.W / 2 - 110, Y - 17, 220, 13);

    private string? HintText()
    {
        if (_buttons.Focused?.Id != "continue" || _latest?.Data is not { } d)
            return null;
        return $"Slot {_latest.Value.Slot} - {d.LocationName} - {SaveFormat.DayAndTime(d.Day, d.Hour)}";
    }
}
