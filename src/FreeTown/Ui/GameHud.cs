using FreeTown.Core;
using FreeTown.Economy;
using FreeTown.Rendering;
using FreeTown.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>
/// Player HUD and menus. Pixel chrome is drawn into the virtual render target
/// (<see cref="DrawPixels"/>), text on top in screen space (<see cref="DrawText"/>).
/// </summary>
public sealed class GameHud
{
    private readonly UiPainter _paint;
    private readonly Inventory _inv;
    private readonly ItemCatalog _items;
    private readonly UiText _measure;
    private readonly StatusView _status;
    private readonly HotbarView _hotbar;
    private readonly ToastFeed _toasts;
    private readonly PromptView _prompt;
    private readonly InventoryScreen _bag;
    private readonly ListPanel _list;
    private readonly ReadPanel _read;
    private readonly SlotsPanel _slots;
    private readonly KeyHint[] _shopKeys;
    private readonly KeyHint[] _vendorKeys;
    private readonly KeyHint[] _ticketKeys;
    private readonly KeyHint[] _decorKeys;

    public GameHud(UiPainter paint, GameFont font, Inventory inv, ItemCatalog items, LocationNames locations)
    {
        _paint = paint;
        _inv = inv;
        _items = items;
        _measure = UiText.Measurer(font);
        _status = new StatusView(paint, locations, _measure);
        _hotbar = new HotbarView(paint, inv, items);
        _toasts = new ToastFeed(paint, _measure);
        _prompt = new PromptView(paint, locations, _measure);
        _bag = new InventoryScreen(paint, inv, items, _measure);
        _list = new ListPanel(paint, items);
        _read = new ReadPanel(paint, _measure);
        _slots = new SlotsPanel(paint, _measure);
        _shopKeys = Keys(("1-9", "Select"), ("Space", "Buy"), ("F", "Leave"));
        _vendorKeys = Keys(("1-9", "Select"), ("Space", "Buy"), ("X", "Close"));
        _ticketKeys = Keys(("1-9", "Select"), ("Space", "Buy and board"), ("X", "Close"));
        _decorKeys = Keys(("1-9", "Pick"), ("Space", "Place"), ("R", "Rotate"), ("X", "Pick up"), ("F", "Done"));

        inv.ItemAdded += (id, amount) =>
        {
            var def = items.GetOrFallback(id);
            _toasts.PushGain(id, def.NameEn, def.Icon, amount);
        };
    }

    private KeyHint[] Keys(params (string Key, string Label)[] keys) =>
        keys.Select(k => new KeyHint(_measure, k.Key, k.Label)).ToArray();

    public bool IsBagOpen => _bag.IsOpen;

    public void OpenBag() => _bag.Open();

    /// <summary>Close the bag; returns a stack that no longer fits (drop it in the world).</summary>
    public ItemStack? CloseBag() => _bag.IsOpen ? _bag.Close() : null;

    public ItemStack? UpdateBag(in PlayerIntent intent) => _bag.Update(intent);

    public void Toast(HudToast toast) => _toasts.Push(toast.TextEn, toast.IconId);

    public void Update(float dt)
    {
        _hotbar.Update(dt);
        _toasts.Update(dt);
    }

    private static bool Hidden(HudState s) =>
        !s.Visible || s.Mode is HudMode.Blackjack or HudMode.Roulette or HudMode.Slots or HudMode.Factory;

    private List<KeyHint> LeftHints()
    {
        var list = new List<KeyHint> { new(_measure, "I", "Bag") };
        if (_inv.SelectedStack is not null)
            list.Add(new KeyHint(_measure, "Q", "Drop"));
        return list;
    }

    private List<KeyHint> RightHints(HudState s) =>
        s.Mode == HudMode.None ? s.Hints.Select(h => new KeyHint(_measure, h.Key, h.LabelEn)).ToList() : new List<KeyHint>();

    // ------------------------------------------------------------------ pixel pass

    public void DrawPixels(SpriteBatch sb, HudState s, bool dialogueOpen)
    {
        if (Hidden(s))
            return;

        if (_bag.IsOpen)
        {
            _bag.DrawPixels(sb, s);
            _toasts.DrawPixels(sb);
            return;
        }

        if (!dialogueOpen)
        {
            _status.DrawPixels(sb, s);
            if (s.Mode == HudMode.Decorate)
                DrawDecorPixels(sb, s);
            else
                _hotbar.DrawPixels(sb, s, LeftHints(), RightHints(s));
            if (s.Mode == HudMode.None)
                _prompt.DrawPixels(sb, s);
            DrawModePixels(sb, s);
        }

        _toasts.DrawPixels(sb);
    }

    private void DrawModePixels(SpriteBatch sb, HudState s)
    {
        switch (s.Mode)
        {
            case HudMode.Shop:
                _list.DrawPixels(sb, ShopSpec(s));
                break;
            case HudMode.Vendor:
                _list.DrawPixels(sb, VendorSpec(s));
                break;
            case HudMode.Ticket:
                _list.DrawPixels(sb, TicketSpec(s));
                break;
            case HudMode.Read:
                _read.DrawPixels(sb, s);
                break;
            case HudMode.Slots:
                _slots.DrawPixels(sb, s);
                break;
        }
    }

    private ListSpec ShopSpec(HudState s) => new(
        $"{s.ShopTitleEn} Shop", "Bought furniture goes to your bag.", s.ShopLines, _shopKeys,
        Icons: true, Prices: true, Owned: true, X: 130, Y: 34, Width: 220, ShowWallet: true);

    private ListSpec VendorSpec(HudState s) => new(
        s.VendorTitleEn ?? "Stall", s.VendorNoteEn ?? "", s.VendorLines, _vendorKeys,
        Icons: true, Prices: true, Owned: true, X: 130, Y: 46, Width: 220, ShowWallet: true);

    private ListSpec TicketSpec(HudState s) => new(
        "Train Tickets", $"From {s.TicketFromEn} · one way ${s.TicketPrice}", s.TicketLines, _ticketKeys,
        Icons: false, Prices: true, Owned: false, X: 130, Y: 46, Width: 220, ShowWallet: true);

    // ------------------------------------------------------------------ decorate strip

    private static Rectangle DecorSlot(int i, int count)
    {
        var w = count * UiPainter.SlotPitch - 2;
        return new Rectangle((HudLayout.W - w) / 2 + i * UiPainter.SlotPitch, HudLayout.HotbarY, UiPainter.Slot, UiPainter.Slot);
    }

    private static Rectangle DecorPlate(int count)
    {
        var w = count * UiPainter.SlotPitch - 2;
        return new Rectangle((HudLayout.W - w) / 2 - 5, HudLayout.HotbarY - 22, w + 10, UiPainter.Slot + 27);
    }

    private int DecorKeysWidth() => _decorKeys.Sum(k => k.Width + 8) - 8;

    private void DrawDecorPixels(SpriteBatch sb, HudState s)
    {
        var lines = s.DecorLines;
        _paint.Panel(sb, DecorPlate(lines.Count), PanelStyle.Plaque);
        for (var i = 0; i < lines.Count; i++)
        {
            var r = DecorSlot(i, lines.Count);
            _paint.SlotBox(sb, r, lines[i].Selected ? SlotLook.Selected : SlotLook.Normal);
            _paint.Icon(sb, _items.GetOrFallback(lines[i].ItemId).Icon, r, lines[i].Owned > 0 ? 1f : 0.4f);
        }

        var kx = (HudLayout.W - DecorKeysWidth()) / 2;
        var ky = DecorPlate(lines.Count).Y - KeyHint.CapH - 6;
        var bar = new Rectangle(kx - 6, ky - 3, DecorKeysWidth() + 12, KeyHint.CapH + 6);
        _paint.Panel(sb, bar, PanelStyle.Plaque);
        foreach (var k in _decorKeys)
        {
            k.DrawPixels(sb, _paint, kx, ky);
            kx += k.Width + 8;
        }
    }

    private void DrawDecorText(in UiText t, HudState s)
    {
        var lines = s.DecorLines;
        var plate = DecorPlate(lines.Count);
        var sel = lines.FirstOrDefault(l => l.Selected);
        if (sel is not null)
        {
            var owned = sel.Owned > 0 ? $"{sel.Owned} in bag" : "none in bag · buy at the shop";
            t.Draw($"{sel.NameEn}", plate.Center.X, plate.Y + 4f, HudLayout.Body, Palette.Gold, TextAlign.Center);
            t.Draw(owned, plate.Center.X, plate.Y + 12f, HudLayout.Tiny, sel.Owned > 0 ? Palette.Named("sage") : Palette.Named("salmon"), TextAlign.Center);
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var r = DecorSlot(i, lines.Count);
            t.Draw(lines[i].Index.ToString(), r.X + 1.5f, r.Y + 0.5f, 4.5f, lines[i].Selected ? Palette.Gold : Palette.Named("tan") * 0.8f);
            if (lines[i].Owned > 0)
                t.Draw(lines[i].Owned.ToString(), r.Right - 1f, r.Bottom - 7.5f, HudLayout.Small, Palette.Paper, TextAlign.Right);
        }

        var kx = (HudLayout.W - DecorKeysWidth()) / 2;
        var ky = plate.Y - KeyHint.CapH - 6;
        foreach (var k in _decorKeys)
        {
            k.DrawText(t, kx, ky, Palette.Named("fog"));
            kx += k.Width + 8;
        }
    }

    // ------------------------------------------------------------------ text pass

    public void DrawText(in UiText t, HudState s, bool dialogueOpen)
    {
        if (Hidden(s))
            return;

        if (_bag.IsOpen)
        {
            _bag.DrawText(t, s);
            _toasts.DrawText(t);
            return;
        }

        if (!dialogueOpen)
        {
            _status.DrawText(t, s);
            if (s.Mode == HudMode.Decorate)
                DrawDecorText(t, s);
            else
                _hotbar.DrawText(t, s, LeftHints(), RightHints(s));
            if (s.Mode == HudMode.None)
                _prompt.DrawText(t, s);

            switch (s.Mode)
            {
                case HudMode.Shop:
                    _list.DrawText(t, ShopSpec(s), s.Wallet);
                    break;
                case HudMode.Vendor:
                    _list.DrawText(t, VendorSpec(s), s.Wallet);
                    break;
                case HudMode.Ticket:
                    _list.DrawText(t, TicketSpec(s), s.Wallet);
                    break;
                case HudMode.Read:
                    _read.DrawText(t, s);
                    break;
                case HudMode.Slots:
                    _slots.DrawText(t, s);
                    break;
            }
        }

        _toasts.DrawText(t);
    }
}
