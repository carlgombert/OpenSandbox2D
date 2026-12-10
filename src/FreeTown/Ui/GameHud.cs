using FreeTown.Audio;
using FreeTown.Core;
using FreeTown.Economy;
using FreeTown.Looks;
using FreeTown.Rendering;
using FreeTown.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>
/// Player HUD and menus. Pixel chrome is drawn into the virtual render target
/// (<see cref="DrawPixels"/>), text on top in screen space (<see cref="DrawText"/>).
/// Menus are mouse first: <see cref="UpdateMenu"/> hit-tests the open panel and returns
/// what the world should do; keys (arrows, Space, Esc) remain as shortcuts.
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
    private readonly ObjectiveView _objective;
    private readonly PromptView _prompt;
    private readonly InventoryScreen _bag;
    private readonly ListPanel _list;
    private readonly ShopScreen _shop;
    private readonly DecorTray _tray;
    private readonly ReadPanel _read;
    private readonly ISfxSink? _sfx;
    private readonly WardrobeScreen _wardrobe;
    private HudMode _lastMode = HudMode.None;

    public GameHud(UiPainter paint, GameFont font, Inventory inv, ItemCatalog items, LocationNames locations, PropAtlas props,
        LookCatalog looks, ISfxSink? sfx = null)
    {
        _paint = paint;
        _inv = inv;
        _items = items;
        _sfx = sfx;
        _measure = UiText.Measurer(font);
        _status = new StatusView(paint, locations, _measure);
        _hotbar = new HotbarView(paint, inv, items);
        _toasts = new ToastFeed(paint, _measure);
        _objective = new ObjectiveView(paint, _measure);
        _prompt = new PromptView(paint, locations, _measure);
        _bag = new InventoryScreen(paint, inv, items, _measure, sfx);
        _list = new ListPanel(paint, items);
        _shop = new ShopScreen(paint, items, props, _measure);
        _tray = new DecorTray(paint, items, _measure);
        _read = new ReadPanel(paint, _measure);
        _wardrobe = new WardrobeScreen(paint, looks);

        inv.ItemAdded += (id, amount) =>
        {
            var def = items.GetOrFallback(id);
            _toasts.PushGain(id, def.NameEn, def.Icon, amount);
        };
    }

    public bool IsBagOpen => _bag.IsOpen;

    public void OpenBag() => _bag.Open();

    /// <summary>Close the bag; returns a stack that no longer fits (drop it in the world).</summary>
    public ItemStack? CloseBag() => _bag.IsOpen ? _bag.Close() : null;

    public ItemStack? UpdateBag(in PlayerIntent intent) => _bag.Update(intent);

    /// <summary>Offer the bag's "Change look" button (off while a menu owns the screen).</summary>
    public bool BagLookEnabled { set => _bag.LookEnabled = value; }

    public bool TakeBagLookRequest() => _bag.TakeLookRequest();

    public bool IsWardrobeOpen => _wardrobe.IsOpen;

    public PlayerAppearance WardrobeLook => _wardrobe.Look;

    public void OpenWardrobe(PlayerAppearance look, string spriteId) => _wardrobe.Open(look, spriteId);

    public void CloseWardrobe() => _wardrobe.Close();

    public WardrobeEvent UpdateWardrobe(in PlayerIntent intent) => _wardrobe.Update(UiInput.From(intent));

    public void Toast(HudToast toast) => _toasts.Push(toast.TextEn, toast.IconId);

    public void Update(float dt)
    {
        _hotbar.Update(dt);
        _toasts.Update(dt);
        _list.Tick(dt);
        _shop.Tick(dt);
        if (_wardrobe.IsOpen)
            _wardrobe.Tick(dt);
    }

    private static bool Hidden(HudState s) =>
        !s.Visible || s.Mode is HudMode.Blackjack or HudMode.Roulette or HudMode.Slots or HudMode.Factory or HudMode.Aquarium;

    /// <summary>Shop is a full window; the rest of the HUD steps aside like it does for the bag.</summary>
    private static bool Modal(HudState s) => s.Mode == HudMode.Shop;

    private List<KeyHint> LeftHints()
    {
        var list = new List<KeyHint>
        {
            new(_measure, "I", "Bag") { Action = MenuVerb.OpenBag },
            new(_measure, "C", "Look") { Action = MenuVerb.OpenWardrobe }
        };
        if (_inv.SelectedStack is not null)
            list.Add(new KeyHint(_measure, "Q", "Drop"));
        return list;
    }

    private List<KeyHint> RightHints(HudState s) =>
        s.Mode is HudMode.None or HudMode.Fishing
            ? s.Hints.Select(h => new KeyHint(_measure, h.Key, h.LabelEn) { Action = h.Action }).ToList()
            : new List<KeyHint>();

    // ------------------------------------------------------------------ input

    /// <summary>
    /// Route one frame of input through whatever menu is open. <see cref="MenuResult.Consumed"/>
    /// means the pointer was on the HUD, so the click must not also shoot or place things.
    /// </summary>
    public MenuResult UpdateMenu(in PlayerIntent intent, HudState s)
    {
        var ui = UiInput.From(intent);
        _hotbar.Pointer = ui;
        if (s.Mode != _lastMode)
        {
            _list.Reset();
            _shop.Reset();
            _tray.Reset();
            _lastMode = s.Mode;
        }

        if (Hidden(s) || _bag.IsOpen || _wardrobe.IsOpen)
            return MenuResult.None;

        return s.Mode switch
        {
            HudMode.Shop => _shop.Update(ui, s),
            HudMode.Vendor => _list.Update(ui, VendorSpec(s), s.Wallet),
            HudMode.Ticket => _list.Update(ui, TicketSpec(s), s.Wallet),
            HudMode.Read => _read.Update(ui, s),
            HudMode.Decorate => _tray.Update(ui, s),
            _ => UpdateFreeRoam(ui, s)
        };
    }

    private MenuResult UpdateFreeRoam(UiInput ui, HudState s)
    {
        if (!ui.Active)
            return MenuResult.None;

        var left = LeftHints();
        for (var i = 0; i < left.Count; i++)
            if (left[i].Action is { } verb && ui.Over(HotbarView.LeftHintRect(i, left)))
                return ui.Click ? MenuResult.Do(new MenuAction(verb)) : MenuResult.Eat;

        var right = RightHints(s);
        for (var i = 0; i < right.Count; i++)
            if (right[i].Action is { } verb && ui.Over(HotbarView.RightHintRect(i, right[i])))
                return ui.Click ? MenuResult.Do(new MenuAction(verb)) : MenuResult.Eat;

        // the "[Space] Watch …" plate works as a button too
        if (s.Mode == HudMode.None && _prompt.PlateRect(s) is { } plate && ui.Over(plate))
            return ui.Click ? MenuResult.Do(new MenuAction(MenuVerb.Interact)) : MenuResult.Eat;

        for (var i = 0; i < Inventory.HotbarSize; i++)
        {
            if (!ui.Over(HudLayout.HotbarSlot(i)))
                continue;
            if (ui.Click)
            {
                var before = _inv.SelectedHotbar;
                _inv.SelectHotbar(i);
                var isWeapon = _inv.SelectedStack is { } st &&
                               _items.TryGet(st.Id, out var def) &&
                               def.WeaponId is not null;
                if (_inv.SelectedHotbar != before && !isWeapon)
                    _sfx?.Play(WorldSfx.UiMove);
            }
            return MenuResult.Eat;
        }

        return ui.Over(HudLayout.HotbarPlate) ? MenuResult.Eat : MenuResult.None;
    }

    private static ListSpec VendorSpec(HudState s) => new(
        s.VendorTitleEn ?? "Stall", s.VendorNoteEn ?? "", s.VendorLines,
        Icons: true, Prices: true, Owned: true, X: 130, Y: 46, Width: 220, ShowWallet: true,
        ActionLabel: "Buy", ActionVerb: MenuVerb.Buy);

    private static ListSpec TicketSpec(HudState s) => new(
        "Train Tickets", $"From {s.TicketFromEn} · one way ${s.TicketPrice}", s.TicketLines,
        Icons: false, Prices: true, Owned: false, X: 130, Y: 46, Width: 220, ShowWallet: true,
        ActionLabel: "Buy ticket", ActionVerb: MenuVerb.Board);

    // ------------------------------------------------------------------ pixel pass

    public void DrawPixels(SpriteBatch sb, HudState s, bool dialogueOpen)
    {
        if (Hidden(s))
            return;

        if (_wardrobe.IsOpen)
        {
            _wardrobe.DrawPixels(sb);
            _toasts.DrawPixels(sb);
            return;
        }

        if (_bag.IsOpen)
        {
            _bag.DrawPixels(sb, s);
            _toasts.DrawPixels(sb);
            return;
        }

        if (Modal(s) && !dialogueOpen)
        {
            _shop.DrawPixels(sb, s);
            _toasts.DrawPixels(sb);
            return;
        }

        if (!dialogueOpen)
        {
            _status.DrawPixels(sb, s);
            if (s.Mode == HudMode.Decorate)
                _tray.DrawPixels(sb, s);
            else
                _hotbar.DrawPixels(sb, s, LeftHints(), RightHints(s));
            if (s.Mode == HudMode.None)
            {
                _prompt.DrawPixels(sb, s, s.Mode == HudMode.None ? _hotbar.Pointer : default);
                _objective.DrawPixels(sb, s);
            }
            DrawModePixels(sb, s);
        }

        _toasts.DrawPixels(sb);
    }

    private void DrawModePixels(SpriteBatch sb, HudState s)
    {
        switch (s.Mode)
        {
            case HudMode.Vendor:
                _list.DrawPixels(sb, VendorSpec(s), s.Wallet);
                break;
            case HudMode.Ticket:
                _list.DrawPixels(sb, TicketSpec(s), s.Wallet);
                break;
            case HudMode.Read:
                _read.DrawPixels(sb, s);
                break;
        }
    }

    // ------------------------------------------------------------------ text pass

    public void DrawText(in UiText t, HudState s, bool dialogueOpen)
    {
        if (Hidden(s))
            return;

        if (_wardrobe.IsOpen)
        {
            _wardrobe.DrawText(t);
            _toasts.DrawText(t);
            return;
        }

        if (_bag.IsOpen)
        {
            _bag.DrawText(t, s);
            _toasts.DrawText(t);
            return;
        }

        if (Modal(s) && !dialogueOpen)
        {
            _shop.DrawText(t, s);
            _toasts.DrawText(t);
            return;
        }

        if (!dialogueOpen)
        {
            _status.DrawText(t, s);
            if (s.Mode == HudMode.Decorate)
                _tray.DrawText(t, s);
            else
                _hotbar.DrawText(t, s, LeftHints(), RightHints(s));
            if (s.Mode == HudMode.None)
            {
                _prompt.DrawText(t, s);
                _objective.DrawText(t, s);
            }

            switch (s.Mode)
            {
                case HudMode.Vendor:
                    _list.DrawText(t, VendorSpec(s), s.Wallet);
                    break;
                case HudMode.Ticket:
                    _list.DrawText(t, TicketSpec(s), s.Wallet);
                    break;
                case HudMode.Read:
                    _read.DrawText(t, s);
                    break;
            }
        }

        _toasts.DrawText(t);
    }
}
