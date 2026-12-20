using OpenSandbox2D.Arena;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Arena;

namespace OpenSandbox2D;

/// <summary>
/// Battle Royale on top of the Arena match: the deploy map, the local fighter's hotbar (guns by tier, heals),
/// picking up and dropping, holding E at chests, heals and shields, the storm's damage, bots' looting, loot spilled
/// by the eliminated, and the LAN messages that keep guests' loot and storm in step with the host.
/// </summary>
public partial class Game1
{
    private const float RoyaleBotSfxRange = 320f;

    private readonly RoyaleBotPlanner _royalePlanner = new();
    private RoyaleHudView _royaleHud = null!;
    private InventoryScreen? _royaleBag;
    private Inventory? _royaleBagInv;
    private bool _royaleMapOpen;
    private float _royaleStormTick;
    private float _royaleStormSnapTimer;
    private float _royaleChestSfx;
    private string _royaleEquipped = "\0";
    private bool _royaleWasAlive;
    private readonly HashSet<string> _royaleSpilled = new(StringComparer.OrdinalIgnoreCase);

    private bool IsRoyaleRunning => _arenaMatch is { Config.IsBattleRoyale: true, Royale: not null };
    private RoyaleCatalog? RoyaleCat => _arenaCatalog?.Royale;

    private void InitRoyale()
    {
        _royaleHud = new RoyaleHudView(_uiPainter, _weapons, _items, _sprites, UiText.Measurer(_gameFont));
    }

    private void ResetRoyaleSession()
    {
        _royalePlanner.Reset();
        _royalePlanner.ClearDeeds();
        _royaleBag = null;
        _royaleBagInv = null;
        _royaleMapOpen = false;
        _royaleStormTick = 0f;
        _royaleEquipped = "\0";
        _royaleWasAlive = false;
        _royaleSpilled.Clear();
        _royaleHud?.Reset();
    }

    // ------------------------------------------------------------------ input (before the scene steps)

    /// <summary>
    /// Battle Royale screens that take the input before the world sees it: the deploy map, the full map and the
    /// bag. Returns true when it consumed the frame's intent.
    /// </summary>
    private bool FilterRoyaleIntent(ref PlayerIntent intent)
    {
        if (!IsRoyaleRunning || _scenes.Current is not WorldScene world)
            return false;
        var match = _arenaMatch!;
        var local = match.FindPlayer(LocalArenaSimId);

        if (match.Phase == ArenaMatchPhase.Warmup)
        {
            var ui = UiInput.From(intent);
            if (_royaleHud.HandleDeployInput(ui, match, world.Map, out float wx, out float wy))
            {
                _sfx?.Play(WorldSfx.UiClick, 0.8f);
                PickRoyaleLanding(wx, wy);
            }
            intent = PlayerIntent.None(intent.PlayerId);
            return true;
        }

        if (match.Phase != ArenaMatchPhase.Playing)
            return false;

        if (intent.MapToggle)
        {
            _royaleMapOpen = !_royaleMapOpen;
            _sfx?.Play(_royaleMapOpen ? WorldSfx.UiOpen : WorldSfx.UiClose, 0.6f);
        }
        if (_royaleMapOpen && intent.Cancel)
            _royaleMapOpen = false;

        if (local is { Alive: true, Royale: { } kit })
        {
            if (intent.InventoryToggle)
            {
                if (_royaleBag is { IsOpen: true })
                    CloseRoyaleBag(world, kit);
                else
                    OpenRoyaleBag(kit);
            }
            if (_royaleBag is { IsOpen: true })
            {
                if (intent.Cancel)
                {
                    CloseRoyaleBag(world, kit);
                }
                else if (_royaleBag.Update(intent) is { } dropped)
                {
                    DropRoyaleStack(world, kit, dropped);
                }
                intent = PlayerIntent.None(intent.PlayerId);
                return true;
            }
        }
        else if (_royaleBag is { IsOpen: true })
        {
            _royaleBag.CloseQuiet();
        }

        if (_royaleMapOpen)
        {
            intent = intent.WithoutClicks();
            return true;
        }
        return false;
    }

    private void OpenRoyaleBag(RoyaleKit kit)
    {
        if (_royaleBag is null || !ReferenceEquals(_royaleBagInv, kit.Inventory))
        {
            _royaleBag = new InventoryScreen(_uiPainter, kit.Inventory, _items, UiText.Measurer(_gameFont), _sfx) { DropsAnything = true };
            _royaleBagInv = kit.Inventory;
        }
        _royaleBag.Open();
    }

    private void CloseRoyaleBag(WorldScene world, RoyaleKit kit)
    {
        if (_royaleBag?.Close() is { } held)
            DropRoyaleStack(world, kit, held);
    }

    private void PickRoyaleLanding(float wx, float wy)
    {
        if (_arenaMatch is null)
            return;
        var key = ArenaCombatant.PlayerKey(LocalArenaSimId);
        if (IsLanGuest)
        {
            if (_arenaMatch.Find(key)?.Royale is { } kit)
            {
                kit.HasLandingPick = true;
                kit.LandingX = wx;
                kit.LandingY = wy;
            }
            _netClient!.Send(new RoyaleLandingMessage(LocalNetId, wx, wy));
            return;
        }
        _arenaMatch.SetLandingPick(key, wx, wy);
    }

    // ------------------------------------------------------------------ match wiring

    /// <summary>When the battleground loads: ammo for the local guns comes from the bag; shots scale by tier.</summary>
    private void AttachRoyaleToScene(WorldScene world)
    {
        var match = _arenaMatch;
        if (match is not { Config.IsBattleRoyale: true })
        {
            world.ArenaCombat.PlayerReserve = null;
            world.ArenaCombat.PlayerReserveDrawn = null;
            return;
        }

        // A LAN guest builds the same storm and loot layout from the shared seed.
        if (match.Royale is null && RoyaleCat is not null && match.MapDef.Royale is not null)
            match.AttachRoyale(ArenaMatchState.CreateRoyale(match.Config, _arenaCatalog, match.MapDef, world.Map, match.Seed)!);
        if (IsLanGuest && RoyaleCat is { } guestCat)
        {
            foreach (var c in match.Combatants)
            {
                c.Royale ??= new RoyaleKit(new Inventory(guestCat.StackOf));
                c.MaxArmorHp = RoyaleConsumables.MaxShield;
                c.ArmorHp = 0;
            }
        }

        var cat = RoyaleCat!;
        int localId = LocalArenaSimId;
        world.ArenaCombat.PlayerReserve = w =>
            match.FindPlayer(localId)?.Royale is { } kit ? RoyaleInventory.Reserve(kit, cat, w.Id) : -1;
        world.ArenaCombat.PlayerReserveDrawn = (w, n) =>
        {
            if (match.FindPlayer(localId)?.Royale is { } kit)
                RoyaleInventory.DrawAmmo(kit, cat, w.Id, n);
        };
        if (world.ArenaCombat.ArenaRules is { } rules)
        {
            rules.ShotDamageScale = (ownerPlayerId, ownerNpcId, weaponId) =>
            {
                if (ownerNpcId is not null)
                    return match.RoyaleDamageScale(match.FindBot(ownerNpcId), weaponId);
                if (ownerPlayerId == ArenaNetIds.LocalWorldId)
                    return match.RoyaleDamageScale(match.FindPlayer(localId), weaponId);
                return 1f;
            };
        }
        world.RefillArenaWeapons();
        _royaleEquipped = "\0";
        _royaleWasAlive = false;
    }

    private void DetachRoyaleFromScene(WorldScene world)
    {
        world.ArenaCombat.PlayerReserve = null;
        world.ArenaCombat.PlayerReserveDrawn = null;
        world.RoyaleHighlightChestId = -1;
        world.RoyaleHighlightLootId = -1;
        ResetRoyaleSession();
    }

    // ------------------------------------------------------------------ per frame

    /// <summary>Host and guest: the local fighter's loot actions. Host only: storm damage, bots' looting.</summary>
    private void UpdateRoyale(float dt, WorldScene world, in PlayerIntent intent)
    {
        if (!IsRoyaleRunning)
            return;
        var match = _arenaMatch!;
        var royale = match.Royale!;
        _royaleHud.Tick(dt);
        _royaleChestSfx = MathF.Max(0f, _royaleChestSfx - dt);

        if (match.Phase == ArenaMatchPhase.Playing || match.Phase == ArenaMatchPhase.PostMatch)
        {
            if (IsLanGuest) royale.StepGuest(dt);
            else royale.Step(dt);
        }

        var local = match.FindPlayer(LocalArenaSimId);
        world.RoyaleHighlightChestId = -1;
        world.RoyaleHighlightLootId = -1;
        _royaleHud.ClearPrompt();

        if (match.Phase == ArenaMatchPhase.Playing && local is { Alive: true, Royale: { } kit } && !world.Player.Health.IsDead)
        {
            _royaleWasAlive = true;
            UpdateLocalRoyale(dt, world, match, royale, local, kit, intent);
        }
        else if (_royaleWasAlive && local is { Alive: false })
        {
            _royaleWasAlive = false;
            world.ArenaCombat.Equip(null);
        }

        if (!IsLanGuest && match.Phase == ArenaMatchPhase.Playing)
        {
            StepRoyaleBots(dt, match, royale);
            StepRoyaleStorm(dt, world, match, royale);
            SpillEliminated(match, royale);
            if (IsLanHost && Tick(ref _royaleStormSnapTimer, dt, 1.0f))
                BroadcastRoyaleStorm(royale);
        }

        ProcessRoyaleEvents(world, match, royale, local);
        royale.ClearEvents();
        royale.World.ClearEvents();
    }

    private void UpdateLocalRoyale(float dt, WorldScene world, ArenaMatchState match, RoyaleMatch royale,
        ArenaCombatant local, RoyaleKit kit, in PlayerIntent intent)
    {
        var cat = royale.Catalog;
        var inv = kit.Inventory;
        bool bagOpen = _royaleBag is { IsOpen: true };

        // --- Hotbar: 1-9 and the wheel pick a slot; the slot decides what is in hand.
        if (!bagOpen)
        {
            int before = inv.SelectedHotbar;
            if (intent.WeaponSlot is >= 1 and <= Inventory.HotbarSize)
                inv.SelectHotbar(intent.WeaponSlot - 1);
            if (intent.HotbarScroll != 0)
                inv.CycleHotbar(intent.HotbarScroll);
            if (inv.SelectedHotbar != before)
            {
                kit.CancelUse();
                _sfx?.Play(WorldSfx.UiMove, 0.35f);
            }
        }

        SyncLoadedFromGuns(world, kit, cat);
        string held = HeldFromSlot(inv, cat, out var heldRarity, out bool heldHeal);
        kit.HeldWeaponId = held;
        kit.HeldRarity = heldRarity;
        if (!string.Equals(held, _royaleEquipped, StringComparison.Ordinal))
        {
            _royaleEquipped = held;
            if (held.Length == 0) world.ArenaCombat.Equip(null);
            else world.EquipArenaWeapon(held);
        }

        float fx = local.X, fy = local.Y;

        // --- Ground items: ammo and heals are collected by walking over them; E takes guns and the rest.
        var near = royale.World.NearestLoot(fx, fy, RoyaleMatch.LootReach, l => l.PickupDelay <= 0f);
        if (near is not null)
        {
            if (RoyaleInventory.AutoPickup(kit, cat, near.ItemId))
                TakeRoyaleLoot(world, match, royale, kit, near, auto: true);
            else
            {
                world.RoyaleHighlightLootId = near.Id;
                _royaleHud.SetPickupPrompt(near.ItemId, near.Count, RoyaleInventory.IsUpgrade(inv, cat, near.ItemId) ||
                    !cat.IsWeaponItem(near.ItemId), RoyaleInventory.WeaponCount(inv, cat) >= cat.MaxWeapons && cat.IsWeaponItem(near.ItemId));
                if (intent.Surrender)
                    TakeRoyaleLoot(world, match, royale, kit, near, auto: false);
            }
        }

        // --- Chests: hold E (or Space) at one to open it.
        var chest = royale.World.NearestClosedChest(fx, fy, RoyaleMatch.ChestReach);
        if (chest is not null && near is null)
        {
            world.RoyaleHighlightChestId = chest.Id;
            bool holding = intent.InteractHeld && !bagOpen;
            if (IsLanGuest)
            {
                // The host rolls the loot; the guest shows its own hold and asks when it completes.
                if (holding)
                {
                    chest.OpenProgress += dt;
                    float need = cat.Chest(chest.Kind).OpenSeconds;
                    if (chest.OpenProgress >= need)
                    {
                        chest.OpenProgress = 0f;
                        _netClient!.Send(new RoyaleRequestMessage(LocalNetId, RoyaleRequestKind.OpenChest, chest.Id,
                            string.Join(",", RoyaleInventory.AmmoTypesCarried(inv, cat))));
                    }
                }
                else
                {
                    chest.OpenProgress = 0f;
                }
            }
            else if (RoyaleActions.StepChest(royale, kit, local.Key, chest, holding, dt) == RoyaleChestTick.Opened)
            {
                kit.CancelUse();
            }
            if (holding && _royaleChestSfx <= 0f && !chest.IsOpen)
            {
                _royaleChestSfx = 0.17f;
                _sfx?.Play("br_chest_rattle", 0.5f, 0f, (float)Random.Shared.NextDouble() * 0.2f);
            }
            _royaleHud.SetChestPrompt(cat.Chest(chest.Kind).NameEn, chest.OpenProgress / MathF.Max(0.01f, cat.Chest(chest.Kind).OpenSeconds));
        }
        else if (!IsLanGuest)
        {
            RoyaleActions.ReleaseChest(royale, kit, local.Key);
        }

        // --- Q drops what is in the selected slot (a whole stack, or one gun).
        if (intent.Drop && !bagOpen && inv.SelectedStack is { } sel)
        {
            int count = cat.IsWeaponItem(sel.Id) ? 1 : sel.Count;
            var taken = inv.TakeFromSlot(inv.SelectedHotbar, count);
            if (taken is { } t)
                DropRoyaleStack(world, kit, t);
        }

        // --- Heals and shields: fire with one in hand to start; it runs while that slot stays selected.
        if (heldHeal && inv.SelectedStack is { } healStack)
        {
            if ((intent.Fire || intent.Click) && !kit.IsUsing &&
                !RoyaleActions.BeginUse(cat, kit, healStack.Id, local.Health, local.MaxHealth, local.ArmorHp))
            {
                _royaleHud.Flash(cat.Consumable(healStack.Id) is { Shield: > 0 } ? "Shield is full" : "Health is full");
            }
        }
        else if (kit.IsUsing && (inv.SelectedStack?.Id != kit.UsingItemId))
        {
            kit.CancelUse();
        }

        if (kit.IsUsing)
        {
            if (IsLanGuest)
            {
                kit.UseProgress += dt;
                if (kit.UseProgress >= kit.UseSeconds)
                {
                    string used = kit.UsingItemId;
                    inv.TryTake(used, 1);
                    kit.CancelUse();
                    _netClient!.Send(new RoyaleRequestMessage(LocalNetId, RoyaleRequestKind.Consume, 0, used));
                    PlayHealSfx(cat, used);
                }
            }
            else if (RoyaleActions.StepUse(cat, kit, dt, local.Health, local.MaxHealth, local.ArmorHp, out int h, out int s, out var def))
            {
                local.Health = h;
                local.ArmorHp = s;
                if (def!.RestoresLimbs)
                    world.Player.BodyDamage.Reset();
                else if (def.StopsBleeding)
                    world.Player.BodyDamage.StopBleeding();
                PlayHealSfx(cat, def.ItemId);
            }
        }
    }

    private void PlayHealSfx(RoyaleCatalog cat, string itemId)
    {
        bool shield = cat.Consumable(itemId) is { Shield: > 0 };
        _sfx?.Play(shield ? "br_shield_up" : "br_heal_done", 0.8f);
    }

    /// <summary>What the selected hotbar slot puts in hand: a gun's base id, "" for a heal, or the knife.</summary>
    private static string HeldFromSlot(Inventory inv, RoyaleCatalog cat, out RoyaleRarity rarity, out bool heal)
    {
        heal = false;
        rarity = RoyaleRarity.Legendary;
        if (inv.SelectedStack is { } s)
        {
            if (RoyaleCatalog.TryParseWeapon(s.Id, out var gun, out var r) && cat.IsWeaponItem(s.Id))
            {
                rarity = r;
                return gun;
            }
            if (cat.IsConsumable(s.Id))
            {
                heal = true;
                return "";
            }
        }
        return "combat_knife";
    }

    /// <summary>The local guns' magazines live in the combat system; the kit mirrors them for drops and the HUD.</summary>
    private void SyncLoadedFromGuns(WorldScene world, RoyaleKit kit, RoyaleCatalog cat)
    {
        foreach (var g in RoyaleInventory.Weapons(kit.Inventory, cat))
        {
            if (_weapons.TryGetValue(g.WeaponId, out var w) && !w.IsMelee)
                kit.Loaded[g.WeaponId] = world.ArenaCombat.GunFor(w).Ammo;
        }
    }

    private void TakeRoyaleLoot(WorldScene world, ArenaMatchState match, RoyaleMatch royale, RoyaleKit kit, RoyaleLootItem item, bool auto)
    {
        var cat = royale.Catalog;
        if (IsLanGuest)
        {
            // Ask the host; the grant comes back with what to add. Ground loot is hidden locally meanwhile.
            if (item.PickupDelay > 0f)
                return;
            item.PickupDelay = 1.0f;
            _netClient!.Send(new RoyaleRequestMessage(LocalNetId, RoyaleRequestKind.Pickup, item.Id, ""));
            return;
        }

        var got = RoyaleActions.Pickup(royale, kit, item);
        if (!got.Took)
        {
            if (!auto)
            {
                _sfx?.Play(WorldSfx.UiError, 0.6f);
                _royaleHud.Flash("No room");
            }
            return;
        }
        AfterLocalPickup(world, kit, cat, got.ItemId, got.Count);
    }

    /// <summary>A gun just picked up gets the rounds it had on the ground; sounds and the pickup feed.</summary>
    private void AfterLocalPickup(WorldScene world, RoyaleKit kit, RoyaleCatalog cat, string itemId, int count)
    {
        if (RoyaleCatalog.TryParseWeapon(itemId, out var gun, out var rarity) && _weapons.TryGetValue(gun, out var w))
        {
            var state = world.ArenaCombat.GunFor(w);
            state.SetAmmo(kit.Loaded.TryGetValue(gun, out int l) ? l : w.MagazineSize);
            _sfx?.Play("br_pickup_gun", 0.8f);
            _royaleHud.Feed(itemId, 1);
            _royaleEquipped = "\0";   // re-equip (the slot may now hold the new gun)
            _ = rarity;
        }
        else
        {
            _sfx?.Play("item_pickup", 0.6f);
            _royaleHud.Feed(itemId, count);
        }
    }

    private void DropRoyaleStack(WorldScene world, RoyaleKit kit, ItemStack stack)
    {
        if (_arenaMatch?.Royale is not { } royale || _arenaMatch.FindPlayer(LocalArenaSimId) is not { } local)
            return;
        var cat = royale.Catalog;
        int loaded = -1;
        if (RoyaleCatalog.TryParseWeapon(stack.Id, out var gun, out _))
        {
            if (_weapons.TryGetValue(gun, out var w))
                loaded = world.ArenaCombat.GunFor(w).Ammo;
            kit.Loaded.Remove(gun);
        }
        if (string.Equals(kit.UsingItemId, stack.Id, StringComparison.OrdinalIgnoreCase) && !kit.Inventory.Has(stack.Id))
            kit.CancelUse();
        var (dx, dy) = FacingDir(world);
        if (IsLanGuest)
        {
            _netClient!.Send(new RoyaleDropMessage(LocalNetId, local.X, local.Y, dx, dy, false,
                new[] { new RoyaleItemNet(stack.Id, stack.Count, loaded) }));
        }
        else
        {
            royale.World.Spawn(stack.Id, stack.Count, local.X, local.Y, pop: true, dx, dy, loaded, RoyaleActions.DropPickupDelay);
        }
        _royaleEquipped = "\0";
        _sfx?.Play(WorldSfx.UiClick, 0.5f);
        _ = cat;
    }

    /// <summary>Drops fly toward the crosshair.</summary>
    private (float X, float Y) FacingDir(WorldScene world)
    {
        var me = _arenaMatch?.FindPlayer(LocalArenaSimId);
        float dx = world.ArenaAimX - (me?.X ?? 0f), dy = world.ArenaAimY - (me?.Y ?? 0f) + 8f;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        return len < 1f ? (0f, 1f) : (dx / len, dy / len);
    }

    // ------------------------------------------------------------------ host systems

    private void StepRoyaleBots(float dt, ArenaMatchState match, RoyaleMatch royale)
    {
        foreach (var c in match.Combatants)
        {
            if (c.IsBot && c.Alive)
                _royalePlanner.Step(dt, match, royale, c, _weapons);
        }

        var local = match.FindPlayer(LocalArenaSimId);
        foreach (var deed in _royalePlanner.Deeds)
        {
            if (match.Find(deed.BotKey) is not { } bot || local is null)
                continue;
            float d = MathF.Sqrt((bot.X - local.X) * (bot.X - local.X) + (bot.Y - local.Y) * (bot.Y - local.Y));
            if (d > RoyaleBotSfxRange)
                continue;
            float vol = 0.6f * (1f - d / RoyaleBotSfxRange);
            float pan = Math.Clamp((bot.X - local.X) / 200f, -1f, 1f);
            switch (deed.Kind)
            {
                case RoyaleBotDeedKind.Healed:
                    _sfx?.Play("bandage", vol, pan);
                    break;
                case RoyaleBotDeedKind.PickedUp:
                    _sfx?.Play("item_pickup", vol * 0.6f, pan);
                    break;
            }
        }
        _royalePlanner.ClearDeeds();
    }

    /// <summary>Once a second everyone outside the circle loses health (shields do not help).</summary>
    private void StepRoyaleStorm(float dt, WorldScene world, ArenaMatchState match, RoyaleMatch royale)
    {
        _royaleStormTick += dt;
        if (_royaleStormTick < 1f)
            return;
        _royaleStormTick -= 1f;
        int dps = royale.Storm.DamagePerSecond;

        foreach (var c in match.Combatants)
        {
            if (!c.Alive || c.Departed || c.SpawnProtection > 0f || !royale.Storm.IsOutside(c.X, c.Y))
                continue;
            if (c.IsBot)
            {
                var npc = _arenaBotNpcs.FirstOrDefault(n => string.Equals(n.Id, c.BotId, StringComparison.OrdinalIgnoreCase));
                if (npc is null || npc.IsDead) continue;
                npc.Health.Damage(dps);
                if (npc.Health.IsDead)
                    match.RecordKill(null, c.Key, ArenaMatchState.StormWeaponId);
            }
            else if (c.SimId == LocalArenaSimId)
            {
                world.Player.Health.Damage(dps);
                _sfx?.Play("br_storm_tick", 0.7f);
                _royaleHud.StormHit();
                if (world.Player.Health.IsDead)
                    match.RecordKill(null, c.Key, ArenaMatchState.StormWeaponId);
            }
            else
            {
                c.Health = Math.Max(0, c.Health - dps);
                if (c.Health <= 0)
                    match.RecordKill(null, c.Key, ArenaMatchState.StormWeaponId);
            }
        }
    }

    /// <summary>Host: the eliminated drop everything they carried (a guest sends its own items).</summary>
    private void SpillEliminated(ArenaMatchState match, RoyaleMatch royale)
    {
        foreach (var c in match.Combatants)
        {
            if (c.Alive || c.Royale is not { } kit || _royaleSpilled.Contains(c.Key))
                continue;
            _royaleSpilled.Add(c.Key);
            if (!c.IsBot && c.SimId != LocalArenaSimId)
                continue;   // a guest's bag lives on the guest
            RoyaleActions.SpillAll(royale, kit, c.X, c.Y);
        }
    }

    private void ProcessRoyaleEvents(WorldScene world, ArenaMatchState match, RoyaleMatch royale, ArenaCombatant? local)
    {
        foreach (var ev in royale.Events)
        {
            switch (ev.Kind)
            {
                case RoyaleMatchEventKind.StormWait:
                    if (royale.Storm.Phase == 0)
                        _royaleHud.Banner("THE STORM IS GATHERING", $"Safe zone shrinks in {ev.Value}s", "lavender");
                    else
                        _royaleHud.Banner("NEW SAFE ZONE", $"Shrinks in {ev.Value}s", "lavender");
                    break;
                case RoyaleMatchEventKind.StormShrink:
                    _royaleHud.Banner("SAFE ZONE SHRINKING", "Get inside the white circle", "violet");
                    _sfx?.Play("br_storm_warning", 0.8f);
                    break;
                case RoyaleMatchEventKind.SupplyDrop:
                    _royaleHud.Banner("SUPPLY DROP INBOUND", "Epic and Legendary loot", "amber");
                    _sfx?.Play("br_supply_drop", 0.7f);
                    break;
            }
        }

        foreach (var ev in royale.World.Events)
        {
            if (ev.Kind == RoyaleWorldEventKind.ChestOpened && royale.World.FindChest(ev.Id) is { } chest && local is not null)
            {
                float d = MathF.Sqrt((chest.X - local.X) * (chest.X - local.X) + (chest.Y - local.Y) * (chest.Y - local.Y));
                if (d < 360f)
                {
                    float vol = 0.9f * (1f - d / 360f);
                    _sfx?.Play("br_chest_open", vol);
                    // The chime climbs a step for every tier of the best item inside.
                    _sfx?.Play("br_rarity_chime", vol * 0.8f, 0f, (int)chest.BestRarity * 0.17f);
                }
            }
            if (IsLanHost)
                BroadcastRoyaleWorldEvent(royale, ev);
        }
    }

    // ------------------------------------------------------------------ LAN

    private void BroadcastRoyaleWorldEvent(RoyaleMatch royale, RoyaleWorldEvent ev)
    {
        switch (ev.Kind)
        {
            case RoyaleWorldEventKind.LootSpawned when royale.World.FindLoot(ev.Id) is { } l:
                _netHost!.Broadcast(new RoyaleWorldOpMessage(RoyaleWorldOpKind.LootSpawn, l.Id, l.ItemId, l.Count,
                    l.X, l.Y, l.Loaded, l.Vx, l.Vy, l.Vz));
                break;
            case RoyaleWorldEventKind.LootRemoved:
                _netHost!.Broadcast(new RoyaleWorldOpMessage(RoyaleWorldOpKind.LootRemove, ev.Id, "", 0, 0f, 0f, -1, 0f, 0f, 0f));
                break;
            case RoyaleWorldEventKind.LootChanged when royale.World.FindLoot(ev.Id) is { } l:
                _netHost!.Broadcast(new RoyaleWorldOpMessage(RoyaleWorldOpKind.LootCount, l.Id, l.ItemId, l.Count, l.X, l.Y, l.Loaded, 0f, 0f, 0f));
                break;
            case RoyaleWorldEventKind.ChestOpened when royale.World.FindChest(ev.Id) is { } c:
                _netHost!.Broadcast(new RoyaleWorldOpMessage(RoyaleWorldOpKind.ChestOpen, c.Id, c.Kind, (int)c.BestRarity, c.X, c.Y, -1, 0f, 0f, 0f));
                break;
            case RoyaleWorldEventKind.ChestAdded when royale.World.FindChest(ev.Id) is { } c && c.DropHeight > 0f:
                _netHost!.Broadcast(new RoyaleWorldOpMessage(RoyaleWorldOpKind.ChestAdd, c.Id, c.Kind, 0, c.X, c.Y, -1, 0f, 0f, c.DropHeight));
                break;
        }
    }

    private void BroadcastRoyaleStorm(RoyaleMatch royale)
    {
        var s = royale.Storm;
        _netHost!.Broadcast(new RoyaleStormMessage((byte)s.Phase, s.Shrinking, s.Timer, s.CenterX, s.CenterY, s.Radius,
            s.NextX, s.NextY, s.NextRadius));
    }

    private bool HandleHostRoyaleMessage(int netId, NetMessage message)
    {
        if (_arenaMatch is not { Royale: { } royale } match)
            return message is RoyaleLandingMessage or RoyaleRequestMessage or RoyaleDropMessage;
        var key = ArenaCombatant.PlayerKey(netId);
        var player = match.FindPlayer(netId);
        switch (message)
        {
            case RoyaleLandingMessage land:
                match.SetLandingPick(key, land.X, land.Y);
                return true;

            case RoyaleRequestMessage req when player is { Alive: true }:
                switch (req.Kind)
                {
                    case RoyaleRequestKind.Pickup when royale.World.FindLoot(req.Id) is { } item &&
                                                       Near(player, item.X, item.Y, RoyaleMatch.LootReach + 10f):
                        _netHost!.Send(netId, new RoyaleGrantMessage(item.Id, item.ItemId, item.Count, item.Loaded));
                        royale.World.Remove(item.Id);
                        break;
                    case RoyaleRequestKind.OpenChest when royale.World.FindChest(req.Id) is { IsOpen: false, Landed: true } chest &&
                                                          Near(player, chest.X, chest.Y, RoyaleMatch.ChestReach + 10f):
                        var ammo = req.Text.Split(',', StringSplitOptions.RemoveEmptyEntries);
                        royale.OpenChest(chest, ammo);
                        if (player.Royale is { } pk) pk.ChestsOpened++;
                        break;
                    case RoyaleRequestKind.Consume when royale.Catalog.Consumable(req.Text) is { } def:
                        (player.Health, player.ArmorHp) = RoyaleConsumables.Apply(def, player.Health, player.MaxHealth, player.ArmorHp);
                        BroadcastArenaMatchSnapshot();
                        break;
                }
                return true;

            case RoyaleDropMessage drop:
                if (drop.Spill)
                {
                    var stacks = drop.Items.Select(i => new ItemStack(i.ItemId, i.Count)).ToList();
                    var loaded = drop.Items.Where(i => i.Loaded >= 0 && RoyaleCatalog.TryParseWeapon(i.ItemId, out _, out _))
                        .ToDictionary(i => RoyaleCatalog.TryParseWeapon(i.ItemId, out var g, out _) ? g : i.ItemId, i => i.Loaded,
                            StringComparer.OrdinalIgnoreCase);
                    royale.World.Spill(stacks, drop.X, drop.Y, 0f, 1f, MathF.PI * 2f, loaded, 0.4f);
                }
                else
                {
                    foreach (var i in drop.Items)
                        royale.World.Spawn(i.ItemId, i.Count, drop.X, drop.Y, pop: true, drop.DirX, drop.DirY, i.Loaded, RoyaleActions.DropPickupDelay);
                }
                return true;

            case RoyaleRequestMessage:
                return true;
        }
        return false;
    }

    private static bool Near(ArenaCombatant c, float x, float y, float r) =>
        (c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y) <= r * r;

    private bool HandleGuestRoyaleMessage(NetMessage message)
    {
        if (_arenaMatch is not { Royale: { } royale } match)
            return message is RoyaleWorldOpMessage or RoyaleStormMessage or RoyaleGrantMessage;
        switch (message)
        {
            case RoyaleWorldOpMessage op:
                switch (op.Kind)
                {
                    case RoyaleWorldOpKind.LootSpawn:
                        royale.World.MirrorSpawn(op.Id, op.ItemId, op.Count, op.X, op.Y, op.Loaded, op.Vx, op.Vy, op.Vz);
                        break;
                    case RoyaleWorldOpKind.LootRemove:
                        royale.World.MirrorRemove(op.Id);
                        break;
                    case RoyaleWorldOpKind.LootCount when royale.World.FindLoot(op.Id) is { } l:
                        l.Count = op.Count;
                        break;
                    case RoyaleWorldOpKind.ChestOpen:
                        royale.World.MarkOpened(op.Id, RoyaleRarities.Clamp(op.Count));
                        if (royale.World.FindChest(op.Id) is { } c && match.FindPlayer(LocalArenaSimId) is { } me &&
                            Near(me, c.X, c.Y, 360f))
                        {
                            _sfx?.Play("br_chest_open", 0.8f);
                            _sfx?.Play("br_rarity_chime", 0.7f, 0f, op.Count * 0.17f);
                        }
                        break;
                    case RoyaleWorldOpKind.ChestAdd:
                        if (royale.World.FindChest(op.Id) is null)
                            royale.World.AddChest(op.ItemId, op.X, op.Y, op.Vz, op.Id);
                        break;
                }
                return true;

            case RoyaleStormMessage st:
                royale.Storm.ApplySnapshot(st.Phase, st.Shrinking, st.Timer, st.CenterX, st.CenterY, st.Radius, st.NextX, st.NextY, st.NextRadius);
                return true;

            case RoyaleGrantMessage grant when match.FindPlayer(LocalArenaSimId) is { Royale: { } kit } &&
                                               _scenes.Current is WorldScene world:
            {
                var cat = royale.Catalog;
                var result = RoyaleInventory.TryTake(kit, cat, grant.ItemId, grant.Count, out int taken, out var swapped, out _);
                if (swapped is { } old)
                    DropRoyaleStack(world, kit, old);
                if (RoyaleCatalog.TryParseWeapon(grant.ItemId, out var gun, out _))
                {
                    if (grant.Loaded >= 0) kit.Loaded[gun] = grant.Loaded;
                    else kit.Loaded.Remove(gun);
                }
                int left = grant.Count - taken;
                if (left > 0 && match.FindPlayer(LocalArenaSimId) is { } me)
                {
                    _netClient!.Send(new RoyaleDropMessage(LocalNetId, me.X, me.Y, 0f, 1f, false,
                        new[] { new RoyaleItemNet(grant.ItemId, left, grant.Loaded) }));
                }
                if (taken > 0)
                    AfterLocalPickup(world, kit, cat, grant.ItemId, taken);
                _ = result;
                return true;
            }
        }
        return false;
    }

    /// <summary>LAN guest: eliminated, so everything carried goes to the host to spill.</summary>
    private void SpillGuestRoyaleKit(ArenaCombatant me)
    {
        if (me.Royale is not { } kit || _netClient is null)
            return;
        if (_scenes.Current is WorldScene world)
            SyncLoadedFromGuns(world, kit, RoyaleCat!);
        var loaded = new Dictionary<string, int>(kit.Loaded, StringComparer.OrdinalIgnoreCase);
        var items = kit.DropAll()
            .Select(s => new RoyaleItemNet(s.Id, s.Count,
                RoyaleCatalog.TryParseWeapon(s.Id, out var g, out _) && loaded.TryGetValue(g, out int l) ? l : -1))
            .ToArray();
        kit.Loaded.Clear();
        if (items.Length > 0)
            _netClient.Send(new RoyaleDropMessage(LocalNetId, me.X, me.Y, 0f, 1f, true, items));
    }

    // ------------------------------------------------------------------ drawing

    private void DrawRoyalePixels(WorldScene world)
    {
        if (_arenaMatch is not { } match || match.Royale is null)
            return;
        _royaleHud.SuppressCenter = _royaleBag is { IsOpen: true };
        _royaleHud.DrawPixels(_spriteBatch, match, world, LocalArenaSimId, _royaleMapOpen);
        if (_royaleBag is { IsOpen: true })
        {
            _royaleBag.DrawPixels(_spriteBatch, _hudState ?? world.CaptureHudState());
            if (match.FindPlayer(LocalArenaSimId)?.Royale is { } kit)
                _royaleHud.DrawAmmoPouchPixels(_spriteBatch, match.Royale, kit);
        }
    }

    private void DrawRoyaleText(in UiText text, WorldScene world)
    {
        if (_arenaMatch is not { } match || match.Royale is null)
            return;
        _royaleHud.DrawText(text, match, world, LocalArenaSimId, _royaleMapOpen);
        if (_royaleBag is { IsOpen: true })
            _royaleBag.DrawText(text, _hudState ?? world.CaptureHudState());
    }

    private void OnRoyaleKill(string? actorKey, string targetKey)
    {
        if (_arenaMatch is not { Config.IsBattleRoyale: true } match)
            return;
        var killer = match.Find(actorKey);
        var victim = match.Find(targetKey);
        if (victim is null)
            return;
        bool localKiller = killer is { IsBot: false } && killer.SimId == LocalArenaSimId &&
                           !string.Equals(actorKey, targetKey, StringComparison.OrdinalIgnoreCase);
        if (localKiller)
        {
            _royaleHud.Banner($"ELIMINATED {victim.Name.ToUpperInvariant()}", $"{match.RoyaleAliveCount} left", "coral");
            _sfx?.Play("arena_medal", 0.8f);
        }
        if (!victim.IsBot && victim.SimId == LocalArenaSimId)
        {
            _royaleBag?.CloseQuiet();
            _royaleMapOpen = false;
            if (IsLanGuest)
                SpillGuestRoyaleKit(victim);
        }
    }
}
