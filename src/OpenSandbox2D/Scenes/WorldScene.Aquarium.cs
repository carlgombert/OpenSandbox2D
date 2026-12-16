using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Aquarium;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Scenes;

/// <summary>Aquarium exhibits, the "#PROTECTPETER" wave defense encounter, and the live fish buying counter.</summary>
public sealed partial class WorldScene
{
    /// <summary>How close (px) to an exhibit's glass the player must stand: about a step from the wall.</summary>
    private const float ExhibitReach = 14f;

    private AquariumCatalog? _aquarium;
    private AquariumScreen? _aquariumScreen;
    private bool _aquariumMode;
    private ExhibitDef? _nearbyExhibit;

    private readonly AquariumDefense _defense = new();
    private bool _fishBuyerMode;
    private MapProp? _nearbyFishDesk;
    private MapProp? _activeFishDesk;

    public bool IsAquariumDefenseActive => _defense.Active;

    /// <summary>True when the Town Aquarium front desk buys live river fish (unlocked after saving Peter).</summary>
    public Func<bool>? CanSellFish { get; set; }

    private void InitAquarium(AquariumCatalog? aquarium, SpriteFactory sprites, ISfxSink? sfx)
    {
        if (aquarium is null || !aquarium.OffersMap(_map.Id))
            return;
        _aquarium = aquarium;
        _aquariumScreen = new AquariumScreen(aquarium, sprites, sfx);
    }

    /// <summary>Start the "#PROTECTPETER" wave defense inside <c>interior_aquarium</c>.</summary>
    public void StartAquariumDefense()
    {
        if (!string.Equals(_map.Id, AquariumDefense.AquariumMapId, StringComparison.OrdinalIgnoreCase))
            return;
        CloseMenus();
        _aquariumMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _defense.Start(_map, _npcWorld);
        RefreshVisibleNpcs();
        if (_defense.TakeToast() is { } toast)
            _events.Publish(new HudToast(toast, "ui_badge"));
    }

    /// <summary>Regular scheduled Peter hides while his high-HP VIP defense actor is on the floor.</summary>
    private bool IsHiddenByDefense(string npcId) =>
        (_defense.Active && string.Equals(npcId, "receptionist_peter", StringComparison.OrdinalIgnoreCase)) ||
        IsHiddenByEncounter(npcId) ||
        IsHiddenByWalk(npcId);

    private void UpdateAquariumDefense(float dt)
    {
        if (!_defense.Active)
            return;

        var shots = _defense.Update(dt, _map, _player, _npcWorld);
        RefreshVisibleNpcs();

        foreach (var shot in shots)
        {
            var shooter = _npcs.FirstOrDefault(n => string.Equals(n.Id, shot.NpcId, StringComparison.OrdinalIgnoreCase));
            if (shooter is not null)
                _combat.FireNpc(shooter, shot);
        }

        if (_defense.TakeToast() is { } toast)
            _events.Publish(new HudToast(toast, "ui_badge"));

        if (_defense.TakeRestartPlayerReset())
        {
            var (rx, ry) = Collision.ResolveWalkableSpawn(_map, AquariumDefense.PlayerRetryTileX, AquariumDefense.PlayerRetryTileY);
            _player.SetPosition(
                rx * _map.TileSize + (_map.TileSize - Player.BodyWidth) / 2f,
                ry * _map.TileSize + (_map.TileSize - Player.BodyHeight) / 2f);
            _player.Health.ReviveFull();
            _combat.Reset();
            _footsteps.Reset();
            RefreshVisibleNpcs();
        }

        if (_defense.TakePlayerRespawnReady())
        {
            var (rx, ry) = Collision.ResolveWalkableSpawn(_map, AquariumDefense.RespawnTileX, AquariumDefense.RespawnTileY);
            _player.SetPosition(
                rx * _map.TileSize + (_map.TileSize - Player.BodyWidth) / 2f,
                ry * _map.TileSize + (_map.TileSize - Player.BodyHeight) / 2f);
            _player.Health.ReviveFull();
            _footsteps.Reset();
            _events.Publish(new HudToast("Back in the west hall — get back to Peter!", "ui_badge"));
        }

        if (_defense.TakeVictory())
        {
            if (_player.Health.IsDead)
                _player.Health.ReviveFull();
            RefreshVisibleNpcs();
            _events.Publish(new AquariumDefenseCompletedEvent());
        }
    }

    private HudState WithDefenseHud(HudState state)
    {
        if (!_defense.Active)
            return state;
        return state with
        {
            DefenseActive = true,
            DefenseHeaderEn = AquariumDefense.HeaderLabel,
            DefenseWave = _defense.WaveNumber,
            DefenseWaveCount = _defense.WaveCount,
            DefenseKilled = _defense.TotalKilled,
            DefenseTotal = _defense.TotalEnemies,
            DefenseProgress01 = _defense.Progress01,
            DefensePeterHp = _defense.PeterHp,
            DefensePeterHpMax = _defense.PeterHpMax,
            DefensePeterHitFlash = _defense.PeterHitFlash,
            DefenseBannerNotice = _defense.ActiveNotice
        };
    }

    /// <summary>The exhibit whose panel or tank the player is standing at, nearest first.</summary>
    private ExhibitDef? FindNearbyExhibit()
    {
        if (_defense.Active || _aquarium is null || _aquariumScreen is null)
            return null;

        ExhibitDef? best = null;
        var bestDist = float.MaxValue;
        var pcx = _player.X + Player.BodyWidth / 2f;
        var pcy = _player.Y + Player.BodyHeight / 2f;
        foreach (var prop in _map.Objects)
        {
            var effectiveId = EffectivePropId(prop.PropId);
            if (!_aquarium.TryGetByProp(effectiveId, out var exhibit))
                continue;
            var def = _props.TryGet(effectiveId, out var d, out _) ? d : null;
            if (!ReadablePropProbe.IsNear(prop, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, ExhibitReach, requireReadable: false))
                continue;
            var dx = prop.X - pcx;
            var dy = prop.Y - pcy;
            var dist = dx * dx + dy * dy;
            if (dist >= bestDist)
                continue;
            bestDist = dist;
            best = exhibit;
        }

        return best;
    }

    private MapProp? FindNearbyFishDesk()
    {
        if (_defense.Active || !(CanSellFish?.Invoke() ?? false))
            return null;

        foreach (var prop in _map.Objects)
        {
            if (!string.Equals(prop.PropId, FishBuyer.DeskPropId, StringComparison.OrdinalIgnoreCase))
                continue;
            var def = _props.TryGet(prop.PropId, out var d, out _) ? d : null;
            if (ReadablePropProbe.IsNear(prop, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, 10f, requireReadable: false))
                return prop;
        }

        return null;
    }

    private void OpenFishBuyer(MapProp desk)
    {
        if (FishBuyer.InventoryOffers(_inventory, _items).Count == 0)
        {
            ShowNotice("No river fish to sell — catch some at the Beach!");
            return;
        }

        _readMode = false;
        _ticketMode = false;
        _shopMode = false;
        _decorateMode = false;
        _blackjackMode = false;
        _rouletteMode = false;
        _vendorMode = false;
        _slotsMode = false;
        _factoryMode = false;
        _aquariumMode = false;
        _activeFishDesk = desk;
        _fishBuyerMode = true;
        _sfx?.Play(WorldSfx.UiOpen);
    }

    public void CloseFishBuyer()
    {
        if (_fishBuyerMode)
            _sfx?.Play(WorldSfx.UiClose);
        _fishBuyerMode = false;
        _activeFishDesk = null;
    }

    private void UpdateFishBuyer(in PlayerIntent intent)
    {
        if (intent.Cancel || intent.DecorRemove || intent.DecorToggle)
        {
            CloseFishBuyer();
            return;
        }

        if (_activeFishDesk is not null)
        {
            var def = _props.TryGet(_activeFishDesk.PropId, out var d, out _) ? d : null;
            if (!ReadablePropProbe.IsNear(_activeFishDesk, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, 14f, requireReadable: false))
                CloseFishBuyer();
        }
    }

    private HudState CaptureFishBuyer(HudState state)
    {
        var offers = FishBuyer.InventoryOffers(_inventory, _items);
        var lines = new List<HudShopLine>(offers.Count + 1);
        var totalCount = 0;
        var totalValue = 0;
        foreach (var o in offers)
        {
            totalCount += o.Owned;
            totalValue += o.Owned * o.UnitPrice;
        }

        if (totalCount > 0)
        {
            lines.Add(new HudShopLine
            {
                Index = 1,
                ItemId = "coin",
                Key = FishBuyer.SellAllKey,
                NameEn = $"Sell all fish ({totalCount})",
                Price = totalValue,
                Owned = totalCount,
                Selected = true
            });
        }

        for (var i = 0; i < offers.Count; i++)
        {
            var o = offers[i];
            lines.Add(new HudShopLine
            {
                Index = lines.Count + 1,
                ItemId = o.ItemId,
                Key = o.ItemId,
                NameEn = o.NameEn,
                Price = o.UnitPrice,
                Owned = o.Owned,
                Selected = false
            });
        }

        return state with { FishBuyerLines = lines };
    }

    private void SellFish(string key)
    {
        var (sold, paid) = FishBuyer.TrySell(_inventory, _wallet, key);
        if (sold <= 0)
        {
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        _sfx?.Play(WorldSfx.CoinPickup);
        _events.Publish(new HudToast($"Sold {sold} {(sold == 1 ? "fish" : "fish")}  +${paid}", "ui_coin"));
        _events.Publish(new FishSoldEvent(sold, paid));
        if (FishBuyer.InventoryOffers(_inventory, _items).Count == 0)
        {
            _fishBuyerMode = false;
            _activeFishDesk = null;
        }
    }

    private void OpenAquarium(ExhibitDef exhibit)
    {
        if (_aquariumScreen is null)
            return;
        _readMode = false;
        _ticketMode = false;
        _shopMode = false;
        _decorateMode = false;
        _blackjackMode = false;
        _rouletteMode = false;
        _vendorMode = false;
        _slotsMode = false;
        _factoryMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _aquariumMode = true;
        _aquariumScreen.Open(exhibit);
    }

    public void StopFishing() => _fishing.Stop();

    /// <summary>Screenshot harness: open exhibit <paramref name="id"/> and run <paramref name="step"/>.</summary>
    private bool DebugStageAquarium(string id, string step)
    {
        if (_aquarium?.Find(id) is not { } exhibit || _aquariumScreen is null)
            return false;
        OpenAquarium(exhibit);
        _aquariumScreen.DebugStage(step);
        return true;
    }

    /// <summary>Screenshot harness: stage "#PROTECTPETER" mid-wave inside the aquarium.</summary>
    private bool DebugStageDefense()
    {
        if (!string.Equals(_map.Id, AquariumDefense.AquariumMapId, StringComparison.OrdinalIgnoreCase))
            return false;
        StartAquariumDefense();
        const float dt = 1f / 60f;
        for (var i = 0; i < 95; i++)
            UpdateAquariumDefense(dt);
        return true;
    }
}
