using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Decorate mode chrome: a tray of the furniture in your bag along the bottom (click one to
/// carry it, click the tray with a piece to put it away), Turn and Done buttons, and a
/// banner at the top that says what a click will do. Placing happens in the world.
/// </summary>
public sealed class DecorTray
{
    private static readonly Rectangle Tray = new(36, 222, 408, 44);
    private static readonly Rectangle LeftArrow = new(Tray.X + 6, Tray.Y + 14, 11, 20);
    private const int SlotsX = 58;
    private const int SlotsY = 236;
    private const int Visible = 14;
    private static readonly Rectangle RightArrow = new(SlotsX + Visible * UiPainter.SlotPitch + 1, Tray.Y + 14, 11, 20);
    private static readonly Rectangle TurnButton = new(Tray.Right - 50, Tray.Y + 6, 44, 15);
    private static readonly Rectangle DoneButton = new(Tray.Right - 50, Tray.Y + 24, 44, 15);
    private static readonly Rectangle SlotsArea = new(SlotsX - 2, SlotsY - 2, Visible * UiPainter.SlotPitch + 2, UiPainter.Slot + 4);

    private readonly UiPainter _paint;
    private readonly ItemCatalog _items;
    private readonly UiText _measure;
    private int _page;
    private UiInput _ui;

    public DecorTray(UiPainter paint, ItemCatalog items, UiText measure)
    {
        _paint = paint;
        _items = items;
        _measure = measure;
    }

    public void Reset() => _page = 0;

    private static Rectangle SlotRect(int visibleIndex) =>
        new(SlotsX + visibleIndex * UiPainter.SlotPitch, SlotsY, UiPainter.Slot, UiPainter.Slot);

    private int MaxPage(int count) => Math.Max(0, count - Visible);

    private static Rectangle Banner(string text, UiText measure)
    {
        var w = (int)MathF.Ceiling(measure.Measure(text, HudLayout.Body)) + 18;
        return new Rectangle((HudLayout.W - w) / 2, 6, w, 15);
    }

    public bool Over(UiInput ui) => ui.Over(Tray);

    public MenuResult Update(UiInput ui, HudState s)
    {
        _ui = ui;
        var lines = s.DecorLines;
        _page = Math.Clamp(_page, 0, MaxPage(lines.Count));
        if (ui.Wheel != 0 && ui.Over(Tray))
            _page = Math.Clamp(_page + ui.Wheel, 0, MaxPage(lines.Count));

        if (!ui.Over(Tray))
            return MenuResult.None;
        if (!ui.Click && !ui.RightClick)
            return MenuResult.Eat;
        if (ui.RightClick)
            return s.DecorHeldId is not null ? MenuResult.Do(new MenuAction(MenuVerb.DecorStore)) : MenuResult.Eat;

        if (ui.Over(DoneButton))
            return MenuResult.Do(new MenuAction(MenuVerb.ToggleDecorate));
        if (ui.Over(TurnButton))
            return s.DecorHeldCanTurn ? MenuResult.Do(new MenuAction(MenuVerb.DecorTurn)) : MenuResult.Eat;
        if (ui.Over(LeftArrow))
        {
            _page = Math.Max(0, _page - Visible / 2);
            return MenuResult.Eat;
        }

        if (ui.Over(RightArrow))
        {
            _page = Math.Min(MaxPage(lines.Count), _page + Visible / 2);
            return MenuResult.Eat;
        }

        // Carrying a piece lifted off the floor: anywhere on the tray puts it away.
        if (s.DecorHeldLifted)
            return MenuResult.Do(new MenuAction(MenuVerb.DecorStore));

        for (var i = 0; i < Visible && _page + i < lines.Count; i++)
        {
            if (!ui.Over(SlotRect(i)))
                continue;
            var id = lines[_page + i].ItemId;
            return id == s.DecorHeldId
                ? MenuResult.Do(new MenuAction(MenuVerb.DecorStore))
                : MenuResult.Do(new MenuAction(MenuVerb.DecorPick, id));
        }

        return s.DecorHeldId is not null ? MenuResult.Do(new MenuAction(MenuVerb.DecorStore)) : MenuResult.Eat;
    }

    private string BannerText(HudState s)
    {
        if (s.DecorHeldId is { } held)
        {
            if (s.DecorProblemEn is { } why)
                return why;
            var name = _items.GetOrFallback(held).NameEn;
            var turn = s.DecorHeldCanTurn ? " · right-click to turn" : "";
            return $"Click to place the {name}{turn}";
        }

        return s.DecorHoverEn is { } hover
            ? $"{hover} · click to move it, right-click to turn"
            : "Pick a piece below, or click one in the room to move it";
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        var banner = Banner(BannerText(s), _measure);
        _paint.Panel(sb, banner, PanelStyle.Plaque);
        if (s.DecorProblemEn is not null && s.DecorHeldId is not null)
            _paint.Rect(sb, banner.X + 1, banner.Bottom - 2, banner.Width - 2, 1, Palette.Named("salmon"));

        var storing = s.DecorHeldId is not null && _ui.Over(Tray) && !_ui.Over(TurnButton) && !_ui.Over(DoneButton);
        _paint.Panel(sb, Tray);
        if (storing)
            _paint.Outline(sb, UiPainter.Inset(Tray, 2), Palette.Gold);

        var lines = s.DecorLines;
        _page = Math.Clamp(_page, 0, MaxPage(lines.Count));
        for (var i = 0; i < Visible; i++)
        {
            var r = SlotRect(i);
            var idx = _page + i;
            if (idx >= lines.Count)
            {
                _paint.SlotBox(sb, r, SlotLook.Disabled);
                continue;
            }

            var look = lines[idx].ItemId == s.DecorHeldId ? SlotLook.Selected
                : _ui.Over(r) ? SlotLook.Hover : SlotLook.Normal;
            _paint.SlotBox(sb, r, look);
            _paint.Icon(sb, _items.GetOrFallback(lines[idx].ItemId).Icon, r);
        }

        if (lines.Count > Visible)
        {
            _paint.ArrowButton(sb, LeftArrow, left: true, _page > 0, _ui.Over(LeftArrow));
            _paint.ArrowButton(sb, RightArrow, left: false, _page < MaxPage(lines.Count), _ui.Over(RightArrow));
        }

        _paint.Button(sb, TurnButton, s.DecorHeldCanTurn, s.DecorHeldCanTurn && _ui.Over(TurnButton));
        _paint.Button(sb, DoneButton, true, _ui.Over(DoneButton));
    }

    public void DrawText(in UiText t, HudState s)
    {
        var text = BannerText(s);
        var banner = Banner(text, _measure);
        var problem = s.DecorHeldId is not null && s.DecorProblemEn is not null;
        t.Draw(text, banner.Center.X, banner.Y + 3.5f, HudLayout.Body, problem ? Palette.Named("salmon") : Palette.Paper, TextAlign.Center);

        var lines = s.DecorLines;
        var title = s.DecorHeldLifted ? "Click the tray to put it in your bag" : "Furniture in your bag";
        t.Draw(title, SlotsX, Tray.Y + 5f, HudLayout.Tiny, s.DecorHeldLifted ? Palette.Gold : Palette.Named("tan"));
        string? hoverName = null;
        for (var i = 0; i < Visible && _page + i < lines.Count; i++)
        {
            var r = SlotRect(i);
            var line = lines[_page + i];
            if (line.Owned > 1)
                t.Draw(line.Owned.ToString(), r.Right - 1f, r.Bottom - 7.5f, HudLayout.Small, Palette.Paper, TextAlign.Right);
            if (_ui.Over(r))
                hoverName = line.NameEn;
        }

        if (hoverName is not null)
            t.Draw(hoverName, SlotsX + Visible * UiPainter.SlotPitch - 2, Tray.Y + 5f, HudLayout.Tiny, Palette.Gold, TextAlign.Right);
        if (lines.Count == 0)
            t.Draw("Nothing in your bag. The Furniture Shop on the square sells it.", SlotsX + 2, SlotsY + 6, HudLayout.Small, Palette.Named("fog"));

        t.Draw("Turn", TurnButton.Center.X, TurnButton.Y + 3.5f, HudLayout.Small, s.DecorHeldCanTurn ? Palette.Paper : Palette.Named("fog"), TextAlign.Center);
        t.Draw("Done", DoneButton.Center.X, DoneButton.Y + 3.5f, HudLayout.Small, Palette.Paper, TextAlign.Center);
    }
}
