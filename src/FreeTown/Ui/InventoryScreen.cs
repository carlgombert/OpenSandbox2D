using FreeTown.Audio;
using FreeTown.Core;
using FreeTown.Economy;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>
/// Full inventory window: character card, 3×9 bag, hotbar row, sort button and an item
/// details panel. Mouse: click to pick up / put down / swap, right click to split or place
/// one, shift+click to move between bag and hotbar, 1–9 over a slot to swap it into the
/// hotbar, click outside the window to drop the held stack. Keyboard: arrows + Space.
/// </summary>
public sealed class InventoryScreen
{
    private static readonly Rectangle Window = new(40, 26, 400, 216);
    private static readonly Rectangle Card = new(48, 48, 92, 114);
    private const int GridX = 150;
    private const int BagY = 60;
    private const int HotbarRowY = 138;
    private static readonly Rectangle SortButton = new(354, 56, 78, 16);
    private static readonly Rectangle Details = new(48, 170, 384, 64);

    private readonly UiPainter _paint;
    private readonly Inventory _inv;
    private readonly ItemCatalog _items;
    private readonly InventoryCursor _cursor = new();
    private readonly KeyHint[] _help;
    private readonly UiText _measure;
    private readonly ISfxSink? _sfx;
    private readonly Action<HudToast>? _toast;
    private int _kbdSlot;
    private bool _keyboard;
    private int _hover = -1;
    private bool _hoverSort;
    private float _px, _py;
    private bool _pointer;

    public InventoryScreen(
        UiPainter paint,
        Inventory inv,
        ItemCatalog items,
        UiText measure,
        ISfxSink? sfx = null,
        Action<HudToast>? toast = null)
    {
        _paint = paint;
        _inv = inv;
        _items = items;
        _measure = measure;
        _sfx = sfx;
        _toast = toast;
        _help = new[]
        {
            new KeyHint(measure, "Shift", "Move"),
            new KeyHint(measure, "R-Click", "Split"),
            new KeyHint(measure, "1-9", "To hotbar"),
            new KeyHint(measure, "Q", "Drop one"),
            new KeyHint(measure, "I", "Close")
        };
    }

    public bool IsOpen { get; private set; }

    public void Open()
    {
        var wasOpen = IsOpen;
        IsOpen = true;
        _kbdSlot = _inv.SelectedHotbar;
        _keyboard = false;
        if (!wasOpen)
            _sfx?.Play(WorldSfx.UiOpen);
    }

    /// <summary>Open without the sound (switching tabs inside the player menu).</summary>
    public void OpenQuiet()
    {
        IsOpen = true;
        _kbdSlot = _inv.SelectedHotbar;
        _keyboard = false;
    }

    /// <summary>Close without the sound; returns what did not fit back in the bag.</summary>
    public ItemStack? CloseQuiet()
    {
        IsOpen = false;
        return _cursor.Return(_inv);
    }

    /// <summary>Close and put the held stack back. Returns what did not fit (drop it).</summary>
    public ItemStack? Close()
    {
        if (IsOpen)
            _sfx?.Play(WorldSfx.UiClose);
        IsOpen = false;
        return _cursor.Return(_inv);
    }

    public static Rectangle SlotRect(int slot)
    {
        if (Inventory.IsHotbar(slot))
            return new Rectangle(GridX + slot * UiPainter.SlotPitch, HotbarRowY, UiPainter.Slot, UiPainter.Slot);
        var i = slot - Inventory.HotbarSize;
        return new Rectangle(
            GridX + i % Inventory.HotbarSize * UiPainter.SlotPitch,
            BagY + i / Inventory.HotbarSize * UiPainter.SlotPitch,
            UiPainter.Slot,
            UiPainter.Slot);
    }

    private static int SlotAt(float x, float y)
    {
        for (var s = 0; s < Inventory.Size; s++)
        {
            if (SlotRect(s).Contains((int)x, (int)y))
                return s;
        }

        return -1;
    }

    private int Focus => _hover >= 0 ? _hover : _keyboard ? _kbdSlot : -1;

    /// <summary>Handle one frame of input. Returns a stack to drop in the world, if any.</summary>
    public ItemStack? Update(in PlayerIntent intent)
    {
        if (intent.PointerActive && (MathF.Abs(intent.PointerX - _px) > 0.5f || MathF.Abs(intent.PointerY - _py) > 0.5f || intent.Click))
            _keyboard = false;
        _pointer = intent.PointerActive;
        _px = intent.PointerX;
        _py = intent.PointerY;
        _hover = _pointer && !_keyboard ? SlotAt(_px, _py) : -1;
        _hoverSort = _pointer && SortButton.Contains((int)_px, (int)_py);
        if (_hover >= 0)
            _kbdSlot = _hover;

        if (intent.NavX != 0 || intent.NavY != 0)
        {
            _keyboard = true;
            var next = Step(_kbdSlot, intent.NavX, intent.NavY);
            if (next != _kbdSlot)
                _sfx?.Play(WorldSfx.UiMove);
            _kbdSlot = next;
        }

        if (intent.Click)
        {
            if (_hover >= 0)
            {
                if (intent.QuickMove && !_cursor.IsHolding)
                    InventoryCursor.QuickMove(_inv, _hover);
                else
                    _cursor.LeftClick(_inv, _hover);
                _sfx?.Play(WorldSfx.UiClick);
            }
            else if (_hoverSort)
            {
                _inv.SortBag(SortRank);
                _sfx?.Play(WorldSfx.UiOpen, 0.8f);
            }
            else if (!Window.Contains((int)_px, (int)_py) && _cursor.IsHolding)
            {
                switch (ItemDrop.TryReleaseCursor(_cursor, _items, out var released, out var def))
                {
                    case ItemDropResult.Dropped:
                        return released;
                    case ItemDropResult.NotDroppable:
                        _sfx?.Play(WorldSfx.UiError);
                        _toast?.Invoke(new HudToast($"Can't drop {def!.NameEn}", def.Icon));
                        break;
                }
            }
        }

        if (intent.Undo && Focus >= 0)
        {
            _cursor.RightClick(_inv, Focus);
            _sfx?.Play(WorldSfx.UiClick, 0.85f, pitch: 0.08f);
        }

        if (intent.Confirm && _keyboard)
        {
            if (intent.QuickMove && !_cursor.IsHolding)
                InventoryCursor.QuickMove(_inv, _kbdSlot);
            else
                _cursor.LeftClick(_inv, _kbdSlot);
            _sfx?.Play(WorldSfx.UiClick);
        }

        if (intent.WeaponSlot is >= 1 and <= Inventory.HotbarSize && Focus >= 0 && !_cursor.IsHolding)
        {
            SwapWithHotbar(Focus, intent.WeaponSlot - 1);
            _sfx?.Play(WorldSfx.UiClick);
        }

        if (intent.Drop && Focus >= 0)
        {
            switch (ItemDrop.TryDropFromSlot(_inv, _items, Focus, 1, out var one, out var def))
            {
                case ItemDropResult.Dropped:
                    return one;
                case ItemDropResult.NotDroppable:
                    _sfx?.Play(WorldSfx.UiError);
                    _toast?.Invoke(new HudToast($"Can't drop {def!.NameEn}", def.Icon));
                    break;
            }
        }

        return null;
    }

    private void SwapWithHotbar(int slot, int hotbar)
    {
        if (slot == hotbar)
            return;
        var a = _inv[slot];
        _inv.Set(slot, _inv[hotbar]);
        _inv.Set(hotbar, a);
    }

    private int SortRank(string id) => _items.GetOrFallback(id).Category switch
    {
        ItemCategory.Weapon => 0,
        ItemCategory.Consumable => 1,
        ItemCategory.Misc => 2,
        _ => 3
    };

    /// <summary>Move the keyboard cursor on a 9×4 grid (bag rows on top, hotbar last).</summary>
    private static int Step(int slot, int dx, int dy)
    {
        var row = Inventory.IsHotbar(slot) ? 3 : (slot - Inventory.HotbarSize) / Inventory.HotbarSize;
        var col = Inventory.IsHotbar(slot) ? slot : (slot - Inventory.HotbarSize) % Inventory.HotbarSize;
        col = (col + dx + Inventory.HotbarSize) % Inventory.HotbarSize;
        row = (row + dy + 4) % 4;
        return row == 3 ? col : Inventory.HotbarSize + row * Inventory.HotbarSize + col;
    }

    private ItemStack? Shown => _cursor.Held ?? (Focus >= 0 ? _inv[Focus] : null) ?? _inv.SelectedStack;

    // ------------------------------------------------------------------ drawing

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.5f);
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);
        _paint.Sprite(sb, "ui_coin", Window.Right - 16, Window.Y + 5);

        DrawCard(sb, s);

        for (var slot = 0; slot < Inventory.Size; slot++)
        {
            var r = SlotRect(slot);
            var look = slot == Focus ? SlotLook.Hover
                : slot == _inv.SelectedHotbar ? SlotLook.Selected
                : SlotLook.Normal;
            _paint.SlotBox(sb, r, look);
            if (_inv[slot] is { } st)
                _paint.Icon(sb, _items.GetOrFallback(st.Id).Icon, r);
        }

        _paint.Divider(sb, GridX, HotbarRowY - 12, Inventory.HotbarSize * UiPainter.SlotPitch - 2);
        _paint.Button(sb, SortButton, true, _hoverSort);

        var y = SortButton.Bottom + 10;
        foreach (var h in _help)
        {
            h.DrawPixels(sb, _paint, SortButton.X, y);
            y += KeyHint.CapH + 4;
        }

        DrawDetailsPixels(sb);

        if (_cursor.Held is { } held && _pointer)
            _paint.Icon(sb, _items.GetOrFallback(held.Id).Icon, new Rectangle((int)_px - 8, (int)_py - 8, 16, 16));
        else if (_cursor.Held is { } kh)
            _paint.Icon(sb, _items.GetOrFallback(kh.Id).Icon, Offset(SlotRect(_kbdSlot), 6, -8));
    }

    private void DrawCard(SpriteBatch sb, HudState s)
    {
        _paint.SlotBox(sb, Card, SlotLook.Normal);
        var stage = new Rectangle(Card.X + 1, Card.Y + 1, Card.Width - 2, 82);
        _paint.Rect(sb, stage, Palette.Named("night"));
        _paint.Rect(sb, stage.X, stage.Bottom - 16, stage.Width, 16, Palette.Named("graphite"));
        _paint.Rect(sb, stage.X, stage.Bottom - 16, stage.Width, 1, Palette.Named("gunmetal"));
        var cx = Card.Center.X;
        _paint.Rect(sb, cx - 14, stage.Bottom - 9, 28, 3, Palette.Black * 0.45f);
        _paint.Rect(sb, cx - 10, stage.Bottom - 10, 20, 1, Palette.Black * 0.3f);
        if (_paint.Sprites.TryGetCharacter("player", out var def, out var tex))
        {
            var src = new Rectangle(0, 0, def.FrameWidth, def.FrameHeight);
            var w = def.FrameWidth * 3;
            var h = def.FrameHeight * 3;
            sb.Draw(tex, new Rectangle(cx - w / 2, stage.Bottom - 8 - h, w, h), src, Color.White);
        }

        _paint.HealthBar(sb, new Rectangle(Card.X + 8, Card.Y + 89, Card.Width - 16, 6), s.HpCurrent, s.HpMax, s.PlayerBleeding);
    }

    private void DrawDetailsPixels(SpriteBatch sb)
    {
        _paint.Rect(sb, Details, Palette.Named("soot"));
        _paint.Outline(sb, Details, Palette.Named("coal"));
        _paint.Rect(sb, Details.X + 1, Details.Bottom - 1, Details.Width - 1, 1, Palette.Named("gunmetal"));
        var box = new Rectangle(Details.X + 7, Details.Y + 8, 40, 40);
        _paint.SlotBox(sb, box, SlotLook.Normal);
        if (Shown is { } st)
        {
            var def = _items.GetOrFallback(st.Id);
            _paint.Icon(sb, def.Icon, box, 1f, 2);
            var tag = TagRect(def);
            _paint.Tab(sb, tag, CategoryColor(def.Category), CategoryLight(def.Category), Palette.Named("soot"));
        }
    }

    private Rectangle TagRect(ItemDef def)
    {
        var w = (int)_measure.Measure(def.CategoryLabelEn.ToUpperInvariant(), HudLayout.Tiny) + 8;
        return new Rectangle(Details.X + 56, Details.Y + 22, w, 8);
    }

    private static Color CategoryColor(ItemCategory c) => Palette.Named(c switch
    {
        ItemCategory.Weapon => "gunmetal",
        ItemCategory.Consumable => "olive",
        ItemCategory.Furniture => "bark",
        _ => "slateblue"
    });

    private static Color CategoryLight(ItemCategory c) => Palette.Named(c switch
    {
        ItemCategory.Weapon => "lead",
        ItemCategory.Consumable => "reed",
        ItemCategory.Furniture => "woodmid",
        _ => "periwinkle"
    });

    private static Rectangle Offset(Rectangle r, int dx, int dy) => new(r.X + dx, r.Y + dy, 16, 16);

    public void DrawText(in UiText t, HudState s)
    {
        var header = new Rectangle(Window.X + 3, Window.Y + 3, Window.Width - 6, 13);
        t.Draw("Inventory", header.X + 14, header.Y + 2.5f, 8f, Palette.Gold);
        t.Draw($"{s.Wallet:N0}", Window.Right - 19, header.Y + 3f, HudLayout.Body, Palette.Paper, TextAlign.Right);

        var tan = Palette.Named("tan");
        t.Draw("BAG", GridX, BagY - 8, HudLayout.Tiny, tan);
        t.Draw("HOTBAR", GridX, HotbarRowY - 8.5f, HudLayout.Tiny, tan);
        t.Draw($"{_inv.Entries.Count} kinds", GridX + Inventory.HotbarSize * UiPainter.SlotPitch - 2, BagY - 8,
            HudLayout.Tiny, tan * 0.8f, TextAlign.Right);

        for (var slot = 0; slot < Inventory.Size; slot++)
        {
            var r = SlotRect(slot);
            if (Inventory.IsHotbar(slot))
                t.Draw((slot + 1).ToString(), r.X + 1.5f, r.Y + 0.5f, 4.5f, slot == _inv.SelectedHotbar ? Palette.Gold : tan * 0.8f);
            if (_inv[slot] is { Count: > 1 } st)
                t.Draw(st.Count.ToString(), r.Right - 1f, r.Bottom - 7.5f, HudLayout.Small, Palette.Paper, TextAlign.Right);
        }

        // card
        t.Draw(s.PlayerBleeding ? "BLEEDING" : "HEALTH", Card.Center.X, Card.Y + 99, HudLayout.Tiny,
            s.PlayerBleeding ? Palette.Named("coral") : tan, TextAlign.Center);
        t.Draw($"{s.HpCurrent} / {s.HpMax}", Card.Center.X, Card.Y + 105.5f, HudLayout.Small, Palette.Paper, TextAlign.Center);

        t.Draw("Sort bag", SortButton.Center.X, SortButton.Y + 4.5f, HudLayout.Body, Palette.Paper, TextAlign.Center);
        var y = SortButton.Bottom + 10;
        foreach (var h in _help)
        {
            h.DrawText(t, SortButton.X, y, Palette.Named("fog"));
            y += KeyHint.CapH + 4;
        }

        DrawDetailsText(t);

        if (_cursor.Held is { Count: > 1 } held)
        {
            var (hx, hy) = _pointer ? (_px + 8, _py + 1) : (SlotRect(_kbdSlot).X + 22f, SlotRect(_kbdSlot).Y - 1f);
            t.Draw(held.Count.ToString(), hx, hy, HudLayout.Small, Palette.Paper, TextAlign.Right);
        }
    }

    private void DrawDetailsText(in UiText t)
    {
        var x = Details.X + 56;
        if (Shown is not { } st)
        {
            t.Draw("Point at an item to see what it is.", x, Details.Y + 10, HudLayout.Body, Palette.Named("fog"));
            return;
        }

        var def = _items.GetOrFallback(st.Id);
        t.Draw(def.NameEn, x, Details.Y + 8, HudLayout.Title, Palette.Gold);
        var tag = TagRect(def);
        t.Draw(def.CategoryLabelEn.ToUpperInvariant(), tag.X + 4, tag.Y + 1.3f, HudLayout.Tiny, Palette.Paper, shadow: false);
        t.Draw($"{st.Count} / {def.MaxStack}", Details.Right - 8, Details.Y + 9, HudLayout.Small, Palette.Named("tan"), TextAlign.Right);

        var ty = Details.Y + 35f;
        foreach (var line in t.Wrap(def.DescriptionEn, 6.5f, Details.Width - 64))
        {
            t.Draw(line, x, ty, 6.5f, Palette.Paper);
            ty += 8.5f;
        }

        var hint = def.Category switch
        {
            ItemCategory.Weapon => "Select it on the hotbar, then hold the left mouse button to fire.",
            ItemCategory.Consumable => "Select it on the hotbar, then click to eat.",
            ItemCategory.Furniture => "Press F at home to place it.",
            _ => "Someone in town may want this."
        };
        t.Draw(hint, x, Details.Bottom - 12, HudLayout.Small, Palette.Named("sage"));
    }
}
