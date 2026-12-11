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
    private readonly WantedView _wanted;
    private readonly DefenseBannerView _defense;
    private readonly EncounterBannerView _encounter;
    private readonly ObjectiveCalloutView _callout;
    private readonly CasingBannerView _casing;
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
    private readonly MenuTabs _tabs;
    private readonly JournalScreen _journal;
    private readonly MapScreen _mapTab;
    private readonly ObjectiveMarkerView _marker;
    private HudMode _lastMode = HudMode.None;
    private bool _menuOpen;
    private string? _trackRequest;
    private string? _replayRequest;

    public GameHud(UiPainter paint, GameFont font, Inventory inv, ItemCatalog items, LocationNames locations, PropAtlas props,
        LookCatalog looks, ISfxSink? sfx = null)
    {
        _paint = paint;
        _inv = inv;
        _items = items;
        _sfx = sfx;
        _measure = UiText.Measurer(font);
        _status = new StatusView(paint, locations, _measure);
        _wanted = new WantedView(paint);
        _defense = new DefenseBannerView(paint);
        _encounter = new EncounterBannerView(paint);
        _callout = new ObjectiveCalloutView(paint, _measure);
        _casing = new CasingBannerView(paint);
        _hotbar = new HotbarView(paint, inv, items);
        _toasts = new ToastFeed(paint, _measure);
        _objective = new ObjectiveView(paint, _measure);
        _prompt = new PromptView(paint, locations, _measure);
        _bag = new InventoryScreen(paint, inv, items, _measure, sfx, Toast);
        _list = new ListPanel(paint, items);
        _shop = new ShopScreen(paint, items, props, _measure);
        _tray = new DecorTray(paint, items, _measure);
        _read = new ReadPanel(paint, _measure);
        _wardrobe = new WardrobeScreen(paint, looks);
        _tabs = new MenuTabs(paint, _measure);
        _journal = new JournalScreen(paint, _measure, sfx);
        _mapTab = new MapScreen(paint, _measure, sfx);
        _marker = new ObjectiveMarkerView(paint, _measure);

        inv.ItemAdded += (id, amount) =>
        {
            var def = items.GetOrFallback(id);
            _toasts.PushGain(id, def.NameEn, def.Icon, amount);
        };
    }

    /// <summary>The player menu (bag, journal or map tab) is open.</summary>
    public bool IsBagOpen => _menuOpen;

    public MenuTab ActiveTab { get; private set; } = MenuTab.Bag;

    /// <summary>What the journal and map tabs show; the game refreshes it while the menu is open.</summary>
    public MenuContext Menu { get; set; } = new();

    public void OpenBag() => OpenMenu(MenuTab.Bag);

    /// <summary>Open the menu on <paramref name="tab"/>, or switch to it. Returns a stack the bag could not take back.</summary>
    public ItemStack? OpenMenu(MenuTab tab)
    {
        if (_menuOpen)
            return SwitchTab(tab);

        // A fresh open: the journal starts on the tracked mission, the map on the player.
        _sfx?.Play(WorldSfx.UiOpen);
        _journal.Select(null);
        _mapTab.Open();
        if (tab == MenuTab.Bag)
            _bag.OpenQuiet();
        ActiveTab = tab;
        _menuOpen = true;
        return null;
    }

    /// <summary>I / J / M: open on that tab, switch to it, or close when it is already showing.</summary>
    public ItemStack? ToggleMenu(MenuTab tab) =>
        _menuOpen && ActiveTab == tab ? CloseBag() : OpenMenu(tab);

    private ItemStack? SwitchTab(MenuTab tab)
    {
        ItemStack? dropped = null;
        if (tab != MenuTab.Bag && _bag.IsOpen)
            dropped = _bag.CloseQuiet();
        if (tab == MenuTab.Bag && !_bag.IsOpen)
            _bag.OpenQuiet();
        if (tab == MenuTab.Journal && ActiveTab != MenuTab.Journal)
            _journal.Select(null);
        if (tab == MenuTab.Map && ActiveTab != MenuTab.Map)
            _mapTab.Open();
        if (tab != ActiveTab && _menuOpen)
            _sfx?.Play(WorldSfx.PaperOpen, 0.6f);
        ActiveTab = tab;
        return dropped;
    }

    /// <summary>Close the menu; returns a stack that no longer fits (drop it in the world).</summary>
    public ItemStack? CloseBag()
    {
        if (!_menuOpen)
            return null;
        _menuOpen = false;
        _sfx?.Play(WorldSfx.UiClose);
        return _bag.IsOpen ? _bag.CloseQuiet() : null;
    }

    /// <summary>One frame of the open menu. Returns a stack to drop in the world, if any.</summary>
    public ItemStack? UpdateBag(in PlayerIntent intent, float dt = 0f)
    {
        var ui = UiInput.From(intent);
        ItemStack? dropped = null;
        if (_tabs.Update(ui) is { } clicked && clicked != ActiveTab)
            return SwitchTab(clicked);
        if (intent.MenuTab)
            return SwitchTab(MenuTabs.Next(ActiveTab));
        if (_tabs.Over(ui))
            ui = ui with { Click = false };

        switch (ActiveTab)
        {
            case MenuTab.Bag:
                dropped = _bag.Update(intent);
                break;
            case MenuTab.Journal:
                var action = _journal.Update(ui, Menu);
                if (action.Verb == JournalVerb.Track)
                    _trackRequest = action.MissionId;
                else if (action.Verb == JournalVerb.ShowOnMap)
                {
                    SwitchTab(MenuTab.Map);
                    _mapTab.Focus(action.MissionId);
                }
                else if (action.Verb == JournalVerb.Replay)
                {
                    _replayRequest = action.MissionId;
                    dropped = CloseBag();
                }

                break;
            case MenuTab.Map:
                _mapTab.Update(ui, intent.Hold, Menu, dt);
                break;
        }

        return dropped;
    }

    /// <summary>A mission the journal asked to track (the HUD tracker and marker follow it).</summary>
    public string? TakeTrackRequest()
    {
        var r = _trackRequest;
        _trackRequest = null;
        return r;
    }

    /// <summary>A mission the journal asked to play again (free play). The menu is already closed.</summary>
    public string? TakeReplayRequest()
    {
        var r = _replayRequest;
        _replayRequest = null;
        return r;
    }

    public bool IsWardrobeOpen => _wardrobe.IsOpen;

    public PlayerAppearance WardrobeLook => _wardrobe.Look;

    public PlayerAppearance WardrobeOriginal => _wardrobe.Original;

    /// <summary>What the open barber / clothes shop visit costs so far.</summary>
    public int WardrobeTotal => _wardrobe.Total;

    public void OpenWardrobe(PlayerAppearance look, string spriteId, WardrobeSession session, int balance)
    {
        _wardrobe.Balance = balance;
        _wardrobe.Open(look, spriteId, session);
    }

    public void CloseWardrobe() => _wardrobe.Close();

    public void DebugWardrobePreview(PlayerAppearance look) => _wardrobe.DebugPreview(look);

    public WardrobeEvent UpdateWardrobe(in PlayerIntent intent) => _wardrobe.Update(UiInput.From(intent));

    public void Toast(HudToast toast) => _toasts.Push(toast.TextEn, toast.IconId);

    public void Update(float dt)
    {
        _status.Update(dt);
        _wanted.Update(dt);
        _defense.Update(dt);
        _encounter.Update(dt);
        _callout.Update(dt);
        _casing.Update(dt);
        _hotbar.Update(dt);
        _toasts.Update(dt);
        _marker.Update(dt);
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
            new(_measure, "J", "Journal") { Action = MenuVerb.OpenJournal },
            new(_measure, "M", "Map") { Action = MenuVerb.OpenMap }
        };
        if (_inv.SelectedStack is { } st && ItemDrop.CanDrop(_items, st.Id))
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

        if (Hidden(s) || _menuOpen || _wardrobe.IsOpen)
            return MenuResult.None;

        return s.Mode switch
        {
            HudMode.Shop => _shop.Update(ui, s),
            HudMode.Vendor => _list.Update(ui, VendorSpec(s), s.Wallet),
            HudMode.FishBuyer => _list.Update(ui, FishBuyerSpec(s), s.Wallet),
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

    private static ListSpec FishBuyerSpec(HudState s) => new(
        "Aquarium Fish Desk", "Live river fish bought on the spot · restocking Exhibit 7", s.FishBuyerLines,
        Icons: true, Prices: true, Owned: true, X: 120, Y: 40, Width: 240, ShowWallet: true,
        ActionLabel: "Sell", ActionVerb: MenuVerb.SellFish, IsSell: true);

    private static ListSpec TicketSpec(HudState s) => new(
        "Train Tickets", $"From {s.TicketFromEn} · one way", s.TicketLines,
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

        if (_menuOpen)
        {
            switch (ActiveTab)
            {
                case MenuTab.Bag:
                    _bag.DrawPixels(sb, s);
                    break;
                case MenuTab.Journal:
                    _journal.DrawPixels(sb, Menu);
                    break;
                case MenuTab.Map:
                    _mapTab.DrawPixels(sb, Menu);
                    break;
            }

            _tabs.DrawPixels(sb, ActiveTab);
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
            _wanted.DrawPixels(sb, s);
            _defense.DrawPixels(sb, s);
            _encounter.DrawPixels(sb, s);
            _callout.DrawPixels(sb, s);
            _casing.DrawPixels(sb, s);
            if (s.Mode == HudMode.Decorate)
                _tray.DrawPixels(sb, s);
            else
                _hotbar.DrawPixels(sb, s, LeftHints(), RightHints(s));
            if (s.Mode == HudMode.None)
            {
                _marker.DrawPixels(sb, s);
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
            case HudMode.FishBuyer:
                _list.DrawPixels(sb, FishBuyerSpec(s), s.Wallet);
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

        if (_menuOpen)
        {
            switch (ActiveTab)
            {
                case MenuTab.Bag:
                    _bag.DrawText(t, s);
                    break;
                case MenuTab.Journal:
                    _journal.DrawText(t, Menu);
                    break;
                case MenuTab.Map:
                    _mapTab.DrawText(t, Menu);
                    break;
            }

            _tabs.DrawText(t, ActiveTab);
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
            _wanted.DrawText(t, s);
            _defense.DrawText(t, s);
            _encounter.DrawText(t, s);
            _callout.DrawText(t, s);
            _casing.DrawText(t, s);
            if (s.Mode == HudMode.Decorate)
                _tray.DrawText(t, s);
            else
                _hotbar.DrawText(t, s, LeftHints(), RightHints(s));
            if (s.Mode == HudMode.None)
            {
                _marker.DrawText(t, s);
                _prompt.DrawText(t, s);
                _objective.DrawText(t, s);
            }

            switch (s.Mode)
            {
                case HudMode.Vendor:
                    _list.DrawText(t, VendorSpec(s), s.Wallet);
                    break;
                case HudMode.FishBuyer:
                    _list.DrawText(t, FishBuyerSpec(s), s.Wallet);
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
