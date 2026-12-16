using OpenSandbox2D.Economy;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>Bottom-centre hotbar (9 slots), the selected item's name, and key hints either side.</summary>
public sealed class HotbarView
{
    private const float NameHold = 1.6f;
    private const float NameFade = 0.5f;

    private readonly UiPainter _paint;
    private readonly Inventory _inv;
    private readonly ItemCatalog _items;
    private int _lastSelected = -1;
    private string? _lastId;
    private float _nameTimer;

    public HotbarView(UiPainter paint, Inventory inv, ItemCatalog items)
    {
        _paint = paint;
        _inv = inv;
        _items = items;
    }

    public void Update(float dt)
    {
        var id = _inv.SelectedStack?.Id;
        if (_inv.SelectedHotbar != _lastSelected || !string.Equals(id, _lastId, StringComparison.OrdinalIgnoreCase))
        {
            _nameTimer = id is null ? 0f : NameHold + NameFade;
            _lastSelected = _inv.SelectedHotbar;
            _lastId = id;
        }

        _nameTimer = Math.Max(0f, _nameTimer - dt);
    }

    /// <summary>Rows that fit beside the hotbar; further left hints wrap into another column.</summary>
    private const int HintRows = 2;

    public static Rectangle LeftHintRect(int i, IReadOnlyList<KeyHint> hints)
    {
        var right = HudLayout.HotbarX - 10;
        for (var col = 0; col < i / HintRows; col++)
        {
            var widest = 0;
            for (var j = col * HintRows; j < Math.Min(hints.Count, (col + 1) * HintRows); j++)
                widest = Math.Max(widest, hints[j].Width);
            right -= widest + 8;
        }

        var h = hints[i];
        return new Rectangle(right - h.Width, HudLayout.HotbarY + 1 + i % HintRows * (KeyHint.CapH + 2), h.Width, KeyHint.CapH);
    }

    public static Rectangle RightHintRect(int i, KeyHint h) =>
        new(HudLayout.HotbarX + HudLayout.HotbarWidth + 10, HudLayout.HotbarY + 1 + i * (KeyHint.CapH + 2), h.Width, KeyHint.CapH);

    /// <summary>Hints that do something when clicked get a soft plate while hovered.</summary>
    public UiInput Pointer { get; set; }

    private float NameAlpha => Math.Clamp(_nameTimer / NameFade, 0f, 1f);

    public void DrawPixels(SpriteBatch sb, HudState s, IReadOnlyList<KeyHint> leftHints, IReadOnlyList<KeyHint> rightHints)
    {
        _paint.Panel(sb, HudLayout.HotbarPlate, PanelStyle.Plaque);
        for (var i = 0; i < Inventory.HotbarSize; i++)
        {
            var r = HudLayout.HotbarSlot(i);
            _paint.SlotBox(sb, r, i == _inv.SelectedHotbar ? SlotLook.Selected : SlotLook.Normal);
            if (_inv[i] is { } stack)
                _paint.Icon(sb, _items.GetOrFallback(stack.Id).Icon, r);
        }

        for (var i = 0; i < leftHints.Count; i++)
            DrawHint(sb, leftHints[i], LeftHintRect(i, leftHints));
        for (var i = 0; i < rightHints.Count; i++)
            DrawHint(sb, rightHints[i], RightHintRect(i, rightHints[i]));
    }

    private void DrawHint(SpriteBatch sb, KeyHint h, Rectangle r)
    {
        if (h.Clickable && Pointer.Over(r))
            _paint.Panel(sb, new Rectangle(r.X - 3, r.Y - 2, r.Width + 6, r.Height + 4), PanelStyle.Plaque);
        h.DrawPixels(sb, _paint, r.X, r.Y);
    }

    public void DrawText(in UiText t, HudState s, IReadOnlyList<KeyHint> leftHints, IReadOnlyList<KeyHint> rightHints)
    {
        var tan = Palette.Named("tan");
        for (var i = 0; i < Inventory.HotbarSize; i++)
        {
            var r = HudLayout.HotbarSlot(i);
            var selected = i == _inv.SelectedHotbar;
            t.Draw((i + 1).ToString(), r.X + 1.5f, r.Y + 0.5f, 4.5f, selected ? Palette.Gold : tan * 0.8f);
            if (_inv[i] is { Count: > 1 } stack)
                t.Draw(stack.Count.ToString(), r.Right - 1f, r.Bottom - 7.5f, HudLayout.Small, Palette.Paper, TextAlign.Right);
        }

        if (NameAlpha > 0f && _inv.SelectedStack is { } sel)
        {
            var name = _items.GetOrFallback(sel.Id).NameEn;
            t.Draw(name, HudLayout.W / 2f, HudLayout.ItemNameY, HudLayout.Body, Palette.Gold * NameAlpha, TextAlign.Center);
        }

        for (var i = 0; i < leftHints.Count; i++)
        {
            var r = LeftHintRect(i, leftHints);
            leftHints[i].DrawText(t, r.X, r.Y, Palette.Paper);
        }

        var y = HudLayout.HotbarY + 1;
        foreach (var h in rightHints)
        {
            h.DrawText(t, HudLayout.HotbarX + HudLayout.HotbarWidth + 10, y, Palette.Paper);
            y += KeyHint.CapH + 2;
        }
    }
}
