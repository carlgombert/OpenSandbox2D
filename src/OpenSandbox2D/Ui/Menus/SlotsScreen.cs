using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

public enum SlotsMode { Save, Load, NewGame }

/// <summary>Three save slot cards with a thumbnail, place, day, cash and play time. Used to save, load and start games.</summary>
public sealed class SlotsScreen : IMenuScreen
{
    private const int W = 344, CardH = 60, CardGap = 4;
    private readonly SlotsMode _mode;
    private readonly FrontEnd _fe;
    private readonly ButtonSet _focus = new();
    private readonly Rectangle _win;
    private IReadOnlyList<SaveSlotInfo> _slots = Array.Empty<SaveSlotInfo>();
    private readonly string?[] _thumbs = new string?[SaveStore.SlotCount];
    private int _hoverDelete = -1;

    public SlotsScreen(SlotsMode mode, FrontEnd fe)
    {
        _mode = mode;
        _fe = fe;
        var h = 24 + SaveStore.SlotCount * (CardH + CardGap) + 26;
        _win = MenuArt.Centered(W, h);
        Refresh();
    }

    public bool Dims => true;

    private string Title => _mode switch
    {
        SlotsMode.Save => "Save Game",
        SlotsMode.Load => "Load Game",
        _ => "New Game"
    };

    private Rectangle CardRect(int i) => new(_win.X + 10, _win.Y + 22 + i * (CardH + CardGap), W - 20, CardH);
    private Rectangle DeleteRect(int i) { var c = CardRect(i); return new Rectangle(c.Right - 15, c.Y + 4, 11, 11); }
    private Rectangle BackRect => new(_win.X + 10, _win.Bottom - 24, 80, 18);

    private void Refresh()
    {
        _slots = _fe.Host.Saves.List();
        for (var i = 0; i < _slots.Count; i++)
            _thumbs[i] = _fe.ThumbFor(_slots[i]);
        var buttons = _slots.Select(s => new MenuButton($"slot{s.Slot}", "", Selectable(s))).ToList();
        buttons.Add(new MenuButton("back", "Back"));
        var rects = Enumerable.Range(0, _slots.Count).Select(CardRect).Append(BackRect);
        _focus.Set(buttons, rects);
    }

    private bool Selectable(SaveSlotInfo s) => _mode switch
    {
        SlotsMode.Load => s.Data is not null,
        _ => true
    };

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Pop();
            return;
        }

        _hoverDelete = -1;
        for (var i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].IsEmpty || !ui.Over(DeleteRect(i)))
                continue;
            _hoverDelete = i;
            if (ui.Click)
            {
                var slot = _slots[i].Slot;
                fe.Push(new ConfirmScreen("Delete save?", $"Slot {slot} will be gone for good.", "Delete", "Keep",
                    () => { fe.Host.Saves.Delete(slot); Refresh(); fe.Flash($"Slot {slot} deleted"); }, danger: true));
                return;
            }
        }

        var hit = _focus.Update(in ui);
        if (hit == "back")
        {
            fe.Pop();
            return;
        }

        if (hit is null || !hit.StartsWith("slot", StringComparison.Ordinal))
            return;
        var info = _slots[int.Parse(hit[4..]) - 1];
        Choose(info, fe);
    }

    private void Choose(SaveSlotInfo info, FrontEnd fe)
    {
        var slot = info.Slot;
        switch (_mode)
        {
            case SlotsMode.Save:
                void Save()
                {
                    if (fe.Host.SaveGame(slot))
                    {
                        Refresh();
                        fe.Flash($"Saved to slot {slot}");
                    }
                    else
                    {
                        fe.Flash("Could not save");
                    }
                }

                if (info.IsEmpty || fe.Host.ActiveSlot == slot)
                    Save();
                else
                    fe.Push(new ConfirmScreen("Overwrite?", $"Slot {slot} already holds a game. Replace it with this one?",
                        "Overwrite", "Cancel", Save, danger: true));
                break;
            case SlotsMode.Load:
                if (fe.Host.InGame && fe.Host.HasUnsavedProgress)
                    fe.Push(new ConfirmScreen("Load this game?", "Anything since your last save will be lost.",
                        "Load", "Cancel", () => fe.Host.LoadGame(slot), danger: true));
                else
                    fe.Host.LoadGame(slot);
                break;
            case SlotsMode.NewGame:
                if (info.IsEmpty)
                    fe.Push(new GameModeScreen(slot, fe.Host.Settings.FreePlayPolice));
                else
                    fe.Push(new ConfirmScreen("Start over here?", $"The game in slot {slot} will be replaced by a new one.",
                        "Start", "Cancel", () => fe.Push(new GameModeScreen(slot, fe.Host.Settings.FreePlayPolice)), danger: true));
                break;
        }
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        for (var i = 0; i < _slots.Count; i++)
        {
            var c = CardRect(i);
            var s = _slots[i];
            var focused = _focus.Focus == i && Selectable(s);
            p.Panel(sb, c, PanelStyle.Plaque);
            if (focused)
            {
                p.Outline(sb, c, Palette.Named("gold"));
                MenuArt.FocusTicks(sb, p, c);
            }

            var thumb = new Rectangle(c.X + 4, c.Y + 3, 96, 54);
            p.Rect(sb, UiPainter.Inset(thumb, -1), Palette.Named("void"));
            if (_thumbs[i] is { } id)
                p.Sprite(sb, id, thumb.X, thumb.Y, Selectable(s) ? 1f : 0.5f);
            else
                EmptyThumb(sb, p, thumb, s.Corrupt);
            if (_fe.Host.ActiveSlot == s.Slot && _fe.Host.InGame)
                p.Tab(sb, new Rectangle(c.X + 6, c.Bottom - 11, 34, 7), Palette.Named("emerald"), Palette.Named("jade"), Palette.Named("thicket"));
            if (!s.IsEmpty && _mode != SlotsMode.NewGame)
                p.CloseButton(sb, DeleteRect(i), _hoverDelete == i);
        }

        p.Button(sb, BackRect, true, _focus.Focus == _slots.Count);
    }

    private static void EmptyThumb(SpriteBatch sb, UiPainter p, Rectangle r, bool corrupt)
    {
        p.Rect(sb, r, Palette.Named("ink"));
        for (var y = r.Y + 2; y < r.Bottom; y += 4)
            p.Rect(sb, r.X, y, r.Width, 1, Palette.Named("soot"));
        if (corrupt)
            p.Rect(sb, r.Center.X - 1, r.Center.Y - 6, 3, 9, Palette.Named("signalred"));
    }

    public void DrawText(in UiText t)
    {
        t.Draw(Title, _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        for (var i = 0; i < _slots.Count; i++)
        {
            var c = CardRect(i);
            var s = _slots[i];
            var x = c.X + 108f;
            if (_fe.Host.ActiveSlot == s.Slot && _fe.Host.InGame)
                t.Draw("NOW", c.X + 23f, c.Bottom - 11.5f, HudLayout.Tiny, Palette.Named("ivory"), TextAlign.Center, shadow: false);
            t.Draw($"Slot {s.Slot}", x, c.Y + 5f, HudLayout.Small, Palette.Named("gold"));
            if (s.Data is { } d)
            {
                t.Draw(d.LocationName, x, c.Y + 15f, HudLayout.Body, Palette.Named("paper"));
                t.Draw(SaveFormat.DayAndTime(d.Day, d.Hour), x, c.Y + 26f, HudLayout.Small, Palette.Named("cream"));
                t.Draw($"${d.Wallet:N0}", c.Right - 10f, c.Y + 26f, HudLayout.Small, Palette.Named("gold"), TextAlign.Right);
                t.Draw($"Played {SaveFormat.PlayTime(d.PlaySeconds)}", x, c.Y + 37f, HudLayout.Tiny + 0.5f, Palette.Named("tan"));
                t.Draw($"Saved {SaveFormat.SavedAt(d.SavedAtUtc, DateTime.UtcNow)}", x, c.Y + 46f, HudLayout.Tiny + 0.5f, Palette.Named("tan"));
                t.Draw(Story.GameModes.LabelEn(Story.GameModes.Parse(d.Mode)).ToUpperInvariant(), c.Right - 10f, c.Y + 5f, HudLayout.Tiny + 0.5f,
                    Palette.Named("tan"), TextAlign.Right);
            }
            else if (s.Corrupt)
            {
                t.Draw("This save can't be read", x, c.Y + 18f, HudLayout.Body, Palette.Named("coral"));
                t.Draw(_mode == SlotsMode.Load ? "It may be from a newer version." : "Saving here will replace it.", x, c.Y + 30f,
                    HudLayout.Small, Palette.Named("tan"));
            }
            else
            {
                t.Draw("Empty", x, c.Y + 18f, HudLayout.Body, Palette.Named("pebble"));
                var sub = _mode switch
                {
                    SlotsMode.NewGame => "Start a new game here",
                    SlotsMode.Save => "Save here",
                    _ => ""
                };
                t.Draw(sub, x, c.Y + 30f, HudLayout.Small, Palette.Named("tan"));
            }
        }

        var b = BackRect;
        t.Draw("Back", b.X + b.Width / 2f, b.Y + 5f, HudLayout.Body, Palette.Named("cream"), TextAlign.Center);
    }
}
