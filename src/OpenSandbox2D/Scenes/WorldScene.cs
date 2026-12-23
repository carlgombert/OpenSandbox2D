using OpenSandbox2D.Audio;
using OpenSandbox2D.Casino;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Melee;
using OpenSandbox2D.Core;
using OpenSandbox2D.Decor;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Fishing;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Fx;
using OpenSandbox2D.Seasons;
using OpenSandbox2D.Throwing;
using OpenSandbox2D.Travel;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Casino;
using OpenSandbox2D.Ui.Factory;
using OpenSandbox2D.Ui.Minigames;
using OpenSandbox2D.Weather;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

public sealed partial class WorldScene : IScene
{
    private readonly SpriteFactory _sprites;
    private readonly TileAtlas _tiles;
    private readonly OverlayAtlas _overlays;
    private readonly PropAtlas _props;
    private readonly DecalAtlas _decals;
    private readonly ShadowResources _shadows;
    private readonly TileMap _map;
    private readonly EventBus _events;
    private readonly Inventory _inventory;
    private readonly Wallet _wallet;
    private readonly NpcWorld _npcWorld;
    private readonly Func<float> _getHour;
    private readonly GameCalendar? _calendar;
    private readonly SeasonAmbientParticles _seasonParticles = new();
    private readonly WeatherRenderer? _weatherRenderer;
    private readonly Func<WeatherFrame>? _getWeather;
    private readonly Func<float>? _getRawDaylight;
    private float _weatherAnimTime;
    private readonly List<Npc> _npcs = new();
    private readonly Player _player;
    private readonly Camera _camera = new();
    private readonly WorldCombat _combat;
    private readonly ISfxSink? _sfx;
    private readonly FootstepTracker _footsteps = new();
    private readonly List<WorldPickup> _pickups = new();
    private readonly Random _dropRng = new(7);
    private readonly bool _isInterior;
    private readonly List<LightDef> _bakedLights = new();
    private readonly FurnitureCatalog? _furniture;
    private readonly ShopDef? _shop;
    private readonly VendorCatalog? _vendors;
    private readonly SleepTransition _sleep = new();
    private float _sleepWakeHour = SleepTransition.WakeHour;
    private readonly CasinoConfig? _casino;
    private readonly BlackjackTable? _blackjack;
    private readonly RouletteTable? _roulette;
    private readonly SlotMachine? _slots;
    private readonly BlackjackScreen? _blackjackScreen;
    private readonly RouletteScreen? _rouletteScreen;
    private readonly SlotScreen? _slotScreen;
    private readonly FactoryScreen? _factoryScreen;
    private readonly string? _factoryProp;
    private readonly StationCatalog? _stations;

    /// <summary>Which train lines sell tickets right now (story gating); null means all of them.</summary>
    public Func<TrainLine, bool>? LineOpen { get; set; }
    /// <summary>Which individual stations can be chosen as destinations right now (story gating); null means all.</summary>
    public Func<StationDef, bool>? StationOpen { get; set; }
    /// <summary>Optional per-line fare adjustment (e.g. complimentary local 6:40 pass after buying Pavel's coal).</summary>
    public Func<TrainLine, int, int>? FareOverride { get; set; }
    /// <summary>Optional custom notice when the ticket kiosk is shut.</summary>
    public Func<string>? TrainsShutNotice { get; set; }
    /// <summary>Optional story prop swap (e.g. Exhibit 7 intact tank -> permanently shattered tank).</summary>
    public Func<string, string>? PropSwap { get; set; }

    private string EffectivePropId(string propId) => PropSwap?.Invoke(propId) ?? propId;
    private readonly DecorLayout? _decor;
    private readonly string? _decorSavePath;
    private readonly bool[]? _baseCollision;
    private RenderFxConfig _fx;
    private GroundFxBake _groundFx;
    private Texture2D? _mapShadow;
    private readonly GroundRenderer? _groundRenderer;
    private Texture2D? _ground;
    private WaterLayer? _water;
    /// <summary>Tile indices covered by building-prop footprints (not drawn as tiles).</summary>
    private readonly HashSet<int> _buildingTiles = new();
    private readonly List<(MapProp Prop, PropDef Def)> _buildingProps = new();
    private readonly ItemCatalog _items;
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private float _bobTime;
    private bool _onDoor;
    private string? _doorTarget;
    private Npc? _nearbyNpc;
    private MapProp? _nearbyReadable;
    private bool _nearbyBed;
    private bool _nearbyComputer;
    private int _businessKillsThisVisit;
    private (MapProp Prop, VendorDef Vendor)? _nearbyVendor;
    private readonly float _spawnX;
    private readonly float _spawnY;
    private bool _decorateMode;
    private bool _shopMode;
    private bool _vendorMode;
    private VendorDef? _activeVendor;
    private MapProp? _activeVendorProp;
    private int _vendorIndex;
    private float _vendorClosedTimer;
    private string? _vendorClosedNotice;
    private bool _blackjackMode;
    private bool _rouletteMode;
    private bool _slotsMode;
    private bool _factoryMode;
    private bool _nearFactoryStation;
    private bool _ticketMode;
    private readonly WorldFishing _fishing;
    private FishingSpot? _nearbyFishingSpot;
    private bool _readMode;
    private MapProp? _readProp;
    private CasinoTableKind? _nearbyCasinoTable;
    private int _ticketDestIndex;
    private StationDef? _nearbyStation;
    private StationDef? _ticketFrom;
    private float _shopClosedTimer;
    private Npc? _overlayNpc;

    public string Name => $"World:{_map.Id}";
    public bool IsInterior => _isInterior;
    public Player Player => _player;
    public Camera Camera => _camera;
    public TileMap Map => _map;
    public IReadOnlyList<Npc> VisibleNpcs => _npcs;
    public Npc? OverlayNpc => _nearbyNpc ?? _overlayNpc;
    public string? EquippedWeaponId => _combat.System.Gun?.Weapon.Id;
    /// <summary>Item id in the selected hotbar slot (story <c>holding</c> conditions), or "".</summary>
    public string HeldItemId => _inventory.SelectedStack?.Id ?? "";
    public WorldCombat Combat => _combat;
    public Point PlayerTile => new(_player.TileX(_map.TileSize), _player.TileY(_map.TileSize));
    /// <summary>When false, skip prompts/HP bar (screenshot harness).</summary>
    public bool ShowHud { get; set; } = true;

    /// <summary>When true (Free Play), named cast characters can be killed instead of clamping at 1 HP.</summary>
    public bool AllowKillCast
    {
        get => _combat.System.AllowKillCast;
        set => _combat.System.AllowKillCast = value;
    }

    /// <summary>Whether the ticket kiosk sells tickets. Story mode keeps it shut until First Departure.</summary>
    public Func<bool> TrainsRunning { get; set; } = () => true;

    /// <summary>Map-tab bake: draw only the map (ground, buildings, props), no people, pickups or effects.</summary>
    public bool OverviewPass { get; set; }

    /// <summary>World pixel to virtual-screen pixel, with the same snapping the world draw uses.</summary>
    public Vector2 WorldToVirtual(float worldX, float worldY) =>
        new(worldX - PixelSnap.SnapCamera(_camera.X), worldY - PixelSnap.SnapCamera(_camera.Y));

    private readonly List<Action> _frameDraws = new();
    private readonly HashSet<Action> _emissiveDraws = new();

    public WorldScene(
        SpriteFactory sprites,
        TileAtlas tiles,
        OverlayAtlas overlays,
        PropAtlas props,
        DecalAtlas decals,
        ShadowResources shadows,
        TileMap map,
        EventBus events,
        NpcWorld npcWorld,
        Func<float> getHour,
        IReadOnlyDictionary<string, Weapon> weapons,
        CombatConfig combatConfig,
        Inventory inventory,
        Wallet wallet,
        ItemCatalog items,
        RenderFxConfig fx,
        FurnitureCatalog? furniture = null,
        ShopCatalog? shops = null,
        CasinoConfig? casino = null,
        StationCatalog? stations = null,
        string? savesDir = null,
        int? spawnTileX = null,
        int? spawnTileY = null,
        GroundRenderer? ground = null,
        ISfxSink? sfx = null,
        VendorCatalog? vendors = null,
        FishingCatalog? fishing = null,
        FactoryJob? factory = null,
        OpenSandbox2D.Aquarium.AquariumCatalog? aquarium = null,
        GameCalendar? calendar = null,
        WeatherSprites? weatherSprites = null,
        Func<WeatherFrame>? getWeather = null,
        Func<float>? getRawDaylight = null,
        MeleeConfig? meleeConfig = null,
        ThrowableCatalog? throwables = null)
    {
        _throwables = throwables ?? ThrowableCatalog.Empty;
        _throwFont = new PixelFont(sprites.WhitePixel);
        _groundRenderer = ground;
        _sprites = sprites;
        _tiles = tiles;
        _overlays = overlays;
        _props = props;
        _decals = decals;
        _shadows = shadows;
        _map = map;
        _events = events;
        _npcWorld = npcWorld;
        _getHour = getHour;
        _calendar = calendar;
        _getWeather = getWeather;
        _getRawDaylight = getRawDaylight;
        _inventory = inventory;
        _wallet = wallet;
        _sfx = sfx;
        _combat = new WorldCombat(combatConfig, weapons, map, sprites, sfx);
        InitMelee(meleeConfig);
        _fishing = new WorldFishing(fishing, map.Id, inventory, items, events, getHour, sprites, sfx,
            calendar is null ? null : () => calendar.CurrentSeason);
        _fx = fx;
        _furniture = furniture;
        _casino = casino;
        _stations = stations;
        _isInterior = map.Id.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        _items = items;
        _weapons = weapons;
        _vendors = vendors;

        _shop = shops is not null && shops.TryGetForMap(map.Id, out var shopOnMap)
            ? shopOnMap
            : null;

        if (casino is not null && casino.OffersBlackjack(map.Id))
        {
            _blackjack = new BlackjackTable(
                casino.MinBet,
                casino.MaxBet,
                casino.BlackjackPayout,
                casino.Decks);
            _blackjackScreen = new BlackjackScreen(
                _blackjack,
                wallet,
                new CasinoPainter(sprites),
                casino.Text,
                casino.BlackjackChips,
                sfx);
        }

        if (casino is not null && casino.OffersRoulette(map.Id))
        {
            _roulette = new RouletteTable(casino.RouletteMinBet, casino.RouletteMaxBet);
            _rouletteScreen = new RouletteScreen(
                _roulette,
                wallet,
                new CasinoPainter(sprites),
                casino.Text,
                casino.RouletteChips,
                sfx);
        }

        if (casino is not null && casino.OffersSlots(map.Id))
        {
            _slots = new SlotMachine(casino.SlotsMinBet, casino.SlotsMaxBet);
            _slotScreen = new SlotScreen(
                _slots,
                wallet,
                new CasinoPainter(sprites),
                casino.Text,
                casino.SlotsChips,
                sfx);
        }

        if (factory is not null && factory.Config.OffersJob(map.Id))
        {
            _factoryScreen = new FactoryScreen(factory, wallet, new CasinoPainter(sprites), new UiPainter(sprites), sfx)
            {
                OnShiftSettled = ledger => _events.Publish(new FactoryShiftSettledEvent(ledger.Shift, ledger.Total, ledger.Reason))
            };
            _factoryProp = factory.Config.StationProp;
        }

        InitAquarium(aquarium, sprites, sfx);

        var decorateHere = furniture is not null &&
                           (map.Id.Equals("interior_home", StringComparison.OrdinalIgnoreCase) ||
                            furniture.DefaultsFor(map.Id).Count > 0);
        if (decorateHere)
        {
            _decor = new DecorLayout(map.Id, furniture!);
            _decorEditor = new DecorEditor(_decor, furniture!, _inventory);
            _decorSavePath = string.IsNullOrWhiteSpace(savesDir)
                ? null
                : DecorStore.PathFor(savesDir, map.Id);
            _baseCollision = (bool[])map.Collision.Clone();
            if (_decorSavePath is not null && DecorStore.TryLoad(_decorSavePath, out var saved))
                _decor.Load(saved);
            else
                _decor.ApplyDefaults();
            RestampDecorCollision();
        }

        _groundFx = GroundFxBake.Build(map, fx, TileColors.KeyForId);
        IndexBuildings();
        if (weatherSprites is not null)
            _weatherRenderer = new WeatherRenderer(sprites.WhitePixel.GraphicsDevice, weatherSprites, map, _isInterior, CoveredByBuilding);
        if (_groundRenderer is not null)
            _ground = _groundRenderer.Bake(map, out _water);
        _seasonParticles.BindMap(map, CurrentSeason);
        BakeMapShadow();
        BakeLights();

        RefreshVisibleNpcs();

        var sx = spawnTileX ?? map.SpawnX;
        var sy = spawnTileY ?? map.SpawnY;
        (sx, sy) = Collision.ResolveWalkableSpawn(map, sx, sy);
        _spawnX = sx * map.TileSize + (map.TileSize - Player.BodyWidth) / 2f;
        _spawnY = sy * map.TileSize + (map.TileSize - Player.BodyHeight) / 2f;
        _player = new Player(0, _spawnX, _spawnY);
    }

    private Season CurrentSeason => _calendar?.CurrentSeason ?? Season.Summer;

    private float SeasonalEmissiveHour()
    {
        var hour = _getHour();
        if (_calendar is null)
            return hour;
        return DaylightCurve.ToBaseHour(hour, _calendar.Sun, _calendar.Config.BaseSunrise, _calendar.Config.BaseSunset);
    }

    public void RebakeGroundFx(RenderFxConfig fx)
    {
        _fx = fx;
        _groundFx = GroundFxBake.Build(_map, fx, TileColors.KeyForId);
        BakeMapShadow();
    }

    /// <summary>Re-bakes outdoor ground &amp; water textures and refreshes seasonal ambient petals/leaves.</summary>
    public void RefreshSeasonVisuals()
    {
        if (_groundRenderer is not null && SeasonArt.IsOutdoorMap(_map.Id))
        {
            _ground?.Dispose();
            _water?.Dispose();
            _ground = _groundRenderer.Bake(_map, out _water);
        }

        _seasonParticles.BindMap(_map, CurrentSeason);
        SeedSeasonAmbient();
    }

    /// <summary>Seeds ambient petals/leaves across the current camera view (harness &amp; season transitions).</summary>
    public void SeedSeasonAmbient() =>
        _seasonParticles.SeedView(_camera.X, _camera.Y, Game1.VirtualWidth, Game1.VirtualHeight, CurrentSeason, !_isInterior);

    /// <summary>Seeds weather precipitation/splashes across the current camera view (harness &amp; console force).</summary>
    public void SeedWeatherView() =>
        _weatherRenderer?.SeedView(_camera.X, _camera.Y, Game1.VirtualWidth, Game1.VirtualHeight, CurrentWeather);

    /// <summary>Visual cue for a fresh lightning strike (distant bolt silhouette).</summary>
    public void NotifyLightning(float strength, int seed) =>
        _weatherRenderer?.NotifyLightning(strength, seed);

    private WeatherFrame CurrentWeather => _getWeather?.Invoke() ?? WeatherFrame.Calm;
    private float RawDaylight => _getRawDaylight?.Invoke() ?? _fx.Daylight;

    /// <summary>
    /// Set while a full-screen overlay scene (the computer desktop) stands in for this world and will hand back to
    /// this same instance. <see cref="Exit"/> then keeps everything (GPU resources, carried things, walks, encounters)
    /// instead of tearing the scene down, and <see cref="Enter"/> clears it.
    /// </summary>
    public bool HeldForOverlay { get; set; }

    public void Enter() => HeldForOverlay = false;

    public void Exit()
    {
        if (HeldForOverlay)
            return;
        for (var i = 0; i < _npcs.Count; i++)
            _npcs[i].MeleeMovementLocked = false;
        foreach (var o in _thrown)
        {
            if (o.Source == ThrowSource.Body && FindNpcForBody(o.Key) is { } carried)
                carried.BeingCarried = false;
        }
        RestoreLiftedProps();
        if (_defense.Active)
            _defense.Cleanup(_npcWorld);
        StopWalk();
        _weatherRenderer?.Dispose();
        _mapShadow?.Dispose();
        _mapShadow = null;
        _ground?.Dispose();
        _ground = null;
        _water?.Dispose();
        _water = null;
        _combat.Dispose();
    }

    private void IndexBuildings()
    {
        _buildingTiles.Clear();
        _buildingProps.Clear();
        var ts = _map.TileSize;
        foreach (var obj in _map.Objects)
        {
            if (!_props.TryGet(obj.PropId, out var def, out _) || !def.Building)
                continue;
            _buildingProps.Add((obj, def));
            var hb = def.EffectiveHitbox;
            hb.ToWorld(obj.X, obj.Y, def.AnchorX, def.AnchorY, out var bx, out var by);
            var tx0 = (int)MathF.Floor(bx / ts);
            var ty0 = (int)MathF.Floor(by / ts);
            var tx1 = (int)MathF.Ceiling((bx + hb.W) / ts) - 1;
            var ty1 = (int)MathF.Ceiling((by + hb.H) / ts) - 1;
            for (var ty = ty0; ty <= ty1; ty++)
            for (var tx = tx0; tx <= tx1; tx++)
            {
                if (_map.InBounds(tx, ty))
                    _buildingTiles.Add(ty * _map.Width + tx);
            }
        }
    }

    private bool CoveredByBuilding(int tx, int ty) =>
        _map.InBounds(tx, ty) && _buildingTiles.Contains(ty * _map.Width + tx);

    public bool TryVirtualToWorld(float virtualX, float virtualY, out float worldX, out float worldY)
    {
        // Match draw transform: camera is floored when projecting.
        worldX = virtualX + PixelSnap.SnapCamera(_camera.X);
        worldY = virtualY + PixelSnap.SnapCamera(_camera.Y);
        return true;
    }

    public void CenterCamera(float worldX, float worldY)
    {
        _camera.CenterOn(
            worldX,
            worldY,
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _map.PixelWidth,
            _map.PixelHeight);
    }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _sirenAnimTime += dt;
        _weatherAnimTime += dt;
        _shopClosedTimer = Math.Max(0f, _shopClosedTimer - dt);
        _vendorClosedTimer = Math.Max(0f, _vendorClosedTimer - dt);
        var wx = CurrentWeather;
        _weatherRenderer?.Update(dt, _camera.X, _camera.Y, Game1.VirtualWidth, Game1.VirtualHeight, in wx);
        _seasonParticles.Update(dt, _camera.X, _camera.Y, Game1.VirtualWidth, Game1.VirtualHeight, CurrentSeason, !_isInterior, wx.WindX, wx.WindY);
        RefreshVisibleNpcs();
        CloseShopIfNeeded();
        UpdateStoryProps(dt);

        if (UpdateDetention(dt))
            return;

        if (_sleep.Active)
        {
            if (_sleep.Update(dt))
            {
                _player.Health.ReviveFull();
                _sfx?.Play(WorldSfx.SleepWake);
                _events.Publish(new SleepRequest(_player.PlayerId, _sleepWakeHour));
                _events.Publish(new HudToast($"Slept until {SleepPlan.Clock((int)_sleepWakeHour)}", "ui_sun"));
            }

            FollowCamera();
            ClearNearbyPrompts();
            return;
        }

        if (IsCasinoOpen)
        {
            var beforeCash = _wallet.Balance;
            UpdateCasino(input.LocalPlayer, dt);
            var deltaCash = _wallet.Balance - beforeCash;
            if (deltaCash >= 40)
                _events.Publish(new MarketGameEvent("casino_player_win", _map.Id, Strength: Math.Clamp(deltaCash / 80.0, 0.7, 2.0)));
            else if (deltaCash <= -40)
                _events.Publish(new MarketGameEvent("casino_player_loss", _map.Id, Strength: Math.Clamp(-deltaCash / 80.0, 0.7, 2.0)));
            FollowCamera();
            ClearNearbyPrompts();
            return;
        }

        if (input.LocalPlayer.DecorToggle && RoomToggle())
        {
            DropPlayerHeldIfAny();
            return;
        }

        if (input.LocalPlayer.RouletteToggle && _roulette is not null)
        {
            OpenCasino(CasinoTableKind.Roulette);
            return;
        }

        if (input.LocalPlayer.SlotsToggle && _slotScreen is not null)
        {
            OpenCasino(CasinoTableKind.Slots);
            return;
        }

        if (_readMode)
        {
            UpdateRead(input.LocalPlayer, dt);
            return;
        }

        if (_vendorMode && _activeVendor is not null)
        {
            UpdateVendor(input.LocalPlayer);
            _player.Update(_map, input.LocalPlayer, dt);
            PlayFootstep();
            FollowCamera();
            ClearNearbyPrompts();
            CloseVendorIfNeeded();
            return;
        }

        if (_fishBuyerMode)
        {
            UpdateFishBuyer(input.LocalPlayer);
            _player.Update(_map, input.LocalPlayer, dt);
            PlayFootstep();
            FollowCamera();
            ClearNearbyPrompts();
            return;
        }

        if (_ticketMode && _stations is not null && _ticketFrom is not null)
        {
            UpdateTicket(input.LocalPlayer);
            _player.Update(_map, input.LocalPlayer, dt);
            PlayFootstep();
            FollowCamera();
            _onDoor = false;
            _nearbyNpc = null;
            _nearbyReadable = null;
            return;
        }

        if (_shopMode && _shop is not null && _furniture is not null)
        {
            if (input.LocalPlayer.Cancel)
            {
                _shopMode = false;
                _sfx?.Play(WorldSfx.UiClose);
            }
            _player.Update(_map, input.LocalPlayer, dt);
            PlayFootstep();
            FollowCamera();
            _onDoor = false;
            _nearbyNpc = null;
            _nearbyReadable = null;
            return;
        }

        if (_decorateMode && _decor is not null && _furniture is not null)
        {
            DropPlayerHeldIfAny();
            UpdateDecorate(input.LocalPlayer);
            _player.Update(_map, input.LocalPlayer, dt);
            PlayFootstep();
            FollowCamera();
            _onDoor = false;
            _nearbyNpc = null;
            _nearbyReadable = null;
            return;
        }

        if (_fishing.Active && _fishing.ShouldExit(input.LocalPlayer))
            _fishing.Stop();
        if (_fishing.Active)
        {
            // rod out: gun holstered, feet planted; the world (bullets, NPCs, pickups) keeps running
            _combat.Equip(null);
            if (StepCombat(PlayerIntent.None(input.LocalPlayer.PlayerId), dt, _fishing.Facing))
                _fishing.Update(input.LocalPlayer, dt, _player);
            FollowCamera();
            _onDoor = false;
            _nearbyNpc = null;
            _nearbyReadable = null;
            _nearbyBed = false;
            _nearbyComputer = false;
            _nearbyVendor = null;
            _nearbyFishingSpot = null;
            return;
        }

        if (!IsArenaMatchActive)
        {
            UpdateHotbar(input.LocalPlayer);
            _combat.Equip(HandsFor(CurrentWeapon()));
        }
        if (!StepCombat(input.LocalPlayer, dt))
        {
            FollowCamera();
            return;
        }

        FollowCamera();
        if (IsArenaMatchActive)
        {
            ClearNearbyPrompts();
            return;
        }

        UpdateAquariumDefense(dt);
        UpdateEncounter(dt);
        UpdateWalk(dt);
        UpdateStacks(dt);
        UpdateCasing(dt);
        UpdateCritters(dt);
        if ((IsAquariumDefenseActive && _defense.IsPlayerRespawning) || IsEncounterPlayerDown || IsPlayerDowned || IsPlayerUnconscious)
        {
            ClearNearbyPrompts();
            return;
        }

        if (input.LocalPlayer.Surrender && TrySurrenderToPolice())
            return;

        var throwConsumedClick = UpdateThrowing(input.LocalPlayer, dt);

        if (!throwConsumedClick && input.LocalPlayer.Click && CurrentWeapon() is null && !_meleeConsumedClick && !IsPlayerCarrying)
            UseSelectedItem();

        if (input.LocalPlayer.Drop)
            DropSelected();

        var tile = PlayerTile;
        if (TryTakeWarp(tile))
            return;
        _onDoor = _map.TryGetInteractDoor(tile.X, tile.Y, out var door);
        _doorTarget = _onDoor ? door.Target : null;
        _nearbyNpc = NpcTalkProbe.FindTalkTarget(_npcs, _map, tile.X, tile.Y, IsHiddenByDefense);
        _nearbyStation = _stations?.FindAdjacent(_map.Id, tile.X, tile.Y);
        _nearbyReadable = FindNearbyReadable();
        _nearbySpot = FindNearbySpot();
        _nearDrill = FindNearDrill();
        _nearbyLookShop = FindNearbyLookShop();
        _nearbyArenaSpot = FindNearbyArenaSpot();
        _nearbyBed = (_decor is not null && _furniture is not null &&
                      FurnitureUseProbe.FindAdjacent(_decor, _furniture, tile.X, tile.Y, "sleep") is not null) ||
                     FindNearbyUsableProp("sleep") is not null;
        _nearbyComputer = (_decor is not null && _furniture is not null &&
                           FurnitureUseProbe.FindAdjacent(_decor, _furniture, tile.X, tile.Y, "computer") is not null) ||
                          FindNearbyUsableProp("computer") is not null;
        _nearbyVendor = FindNearbyVendor();
        _nearbyCasinoTable = FindNearbyCasinoTable();
        _nearbyFishingSpot = _fishing.SpotAt(tile.X, tile.Y);
        _nearFactoryStation = IsNearFactoryStation();
        _nearbyExhibit = FindNearbyExhibit();
        _nearbyFishDesk = FindNearbyFishDesk();
        FindStacksCrank();

        var interact = input.LocalPlayer.Confirm || _queuedInteract;
        _queuedInteract = false;
        if (!interact)
            return;

        // a hand goes out to the counter, the handle, the sign
        if (_nearbyNpc is null && (_onDoor || _nearbyReadable is not null || _nearbyVendor is not null ||
                                   _nearbyCasinoTable is not null || _nearbyFishDesk is not null || _nearbyExhibit is not null ||
                                   _nearbyLookShop is not null || _nearbyStation is not null || _nearbySpot is not null ||
                                   _nearbyBed || _nearbyComputer))
            _player.Anim.Reach();

        if (TryStartCasingNote())
            return;
        if (TryCatchCritter())
            return;
        if (TryUseDrill())
            return;
        if (_nearbyNpc is null && TryCrankStacks())
            return;

        if (_nearbyNpc is not null)
        {
            _events.Publish(new StartDialogueRequest(
                _nearbyNpc.DialogueId,
                _nearbyNpc.NameRu,
                _nearbyNpc.NameEn,
                _nearbyNpc.ColorKey,
                _nearbyNpc.PortraitStem,
                _nearbyNpc.Id,
                _player.PlayerId));
            return;
        }

        if (_onDoor)
        {
            if (IsAquariumDefenseActive)
            {
                ShowNotice("Can't leave Peter in here with armed fish people!");
                return;
            }
            if (DoorLockText?.Invoke(door.X, door.Y) is { } locked)
            {
                ShowNotice(locked);
                return;
            }

            _sfx?.Play(WorldSfx.DoorOpen);
            NotifyPoliceDoorUsed(door);
            _events.Publish(new MapChangeRequest(door.Target, door.SpawnX, door.SpawnY));
            return;
        }

        if (_nearbySpot is not null)
        {
            _events.Publish(new StorySpotRequest(_nearbySpot.Id));
            return;
        }

        if (_nearbyLookShop is not null)
        {
            _events.Publish(new LookShopRequest(_nearbyLookShop.Id, _player.PlayerId));
            return;
        }

        if (_nearbyArenaSpot is not null)
        {
            _events.Publish(new ArenaSpotRequest(_nearbyArenaSpot.Id, _player.PlayerId));
            return;
        }

        if (_nearbyExhibit is not null)
        {
            OpenAquarium(_nearbyExhibit);
            return;
        }

        if (_nearbyFishDesk is not null)
        {
            OpenFishBuyer(_nearbyFishDesk);
            return;
        }

        if (_nearbyReadable is not null)
        {
            OpenRead(_nearbyReadable);
            return;
        }

        if (_nearbyBed)
        {
            if (CheckSleepBlockedByPolice(out var sleepBlock))
            {
                ShowNotice(sleepBlock);
                _sfx?.Play(WorldSfx.UiError);
                return;
            }
            OpenSleepPicker();
            return;
        }

        if (_nearbyComputer)
        {
            _sfx?.Play(WorldSfx.UiOpen);
            _events.Publish(new OpenComputerRequest(_player.PlayerId, _map.Id, "Workstation"));
            return;
        }

        if (_nearbyVendor is { } vendorHit)
        {
            TryOpenVendor(vendorHit.Prop, vendorHit.Vendor);
            return;
        }

        if (_nearbyCasinoTable is { } table)
        {
            OpenCasino(table);
            return;
        }

        if (_nearFactoryStation)
        {
            OpenFactory();
            return;
        }

        if (_nearbyFishingSpot is not null)
        {
            _fishing.Start(_nearbyFishingSpot);
            return;
        }

        if (_nearbyStation is not null && !TrainsRunning())
        {
            // In-world lock: the kiosk is shuttered, with Pavel's card in the window.
            _vendorClosedNotice = TrainsShutNotice?.Invoke()
                ?? "Kiosk shut. Card in the window: NO DEPARTURES UNTIL THE 6:40 IS REPAIRED. - P.";
            _vendorClosedTimer = 3.5f;
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        if (_nearbyStation is not null)
        {
            if (CheckTrainBlockedByPolice(out var trainBlock))
            {
                ShowNotice(trainBlock);
                _sfx?.Play(WorldSfx.UiError);
                return;
            }
            _ticketFrom = _nearbyStation;
            _ticketDestIndex = 0;
            _ticketMode = true;
            _slotsMode = false;
            _rouletteMode = false;
            _blackjackMode = false;
            _shopMode = false;
            _vendorMode = false;
            _decorateMode = false;
            _sfx?.Play(WorldSfx.UiOpen);
        }
    }

    private void ClearNearbyPrompts()
    {
        _onDoor = false;
        _doorTarget = null;
        _nearbyNpc = null;
        _nearbyReadable = null;
        _nearbyBed = false;
        _nearbyComputer = false;
        _nearbyVendor = null;
        _nearbyStation = null;
        _nearbyCasinoTable = null;
        _nearbyExhibit = null;
        _nearbyLookShop = null;
        _nearbyArenaSpot = null;
        _nearbyFishDesk = null;
        _nearStacksCrank = false;
        _queuedInteract = false;
    }

    /// <summary>Heavy cargo in the bag or held in hand slows the walk and stops sprinting.</summary>
    public float CarrySpeedScale()
    {
        var bag = CarryLoad.SpeedScale(_inventory.Entries, id => _items.TryGet(id, out var d) ? d : null);
        if (!IsPlayerCarrying)
            return bag;
        var held = MathF.Min(0.98f, CarryLoad.HeldScale(HeldCarryWeight));
        return Math.Clamp(bag * held, CarryLoad.Floor, 1f);
    }

    /// <summary>Sleep where the player stands (a story spot: a corridor bench, a hotel bed).</summary>
    public void BeginSleep()
    {
        if (CheckSleepBlockedByPolice(out var block))
        {
            ShowNotice(block);
            return;
        }

        StartSleep();
    }

    /// <summary>The wake hour the sleep picker opens on: the last one chosen (Game1 keeps it across maps).</summary>
    public int LastWakeHour { get; set; } = SleepPlan.DefaultWakeHour;

    /// <summary>Counts gunshots, blasts, swings and hits on this map; the soundtrack backs off while it climbs.</summary>
    public int ViolenceCount { get; private set; }

    /// <summary>The player picked a wake hour in bed.</summary>
    public Action<int>? WakeHourChosen { get; set; }

    /// <summary>Screenshot harness: open the bed's sleep picker.</summary>
    public void DebugOpenSleepPicker() => OpenSleepPicker();

    /// <summary>A bed: choose when to wake up, then lie down.</summary>
    private void OpenSleepPicker()
    {
        var screen = new SleepScreen(new UiPainter(_sprites), _sfx, _getHour(), LastWakeHour);
        OpenMinigame(screen, (outcome, _) =>
        {
            if (outcome != MinigameOutcome.Won)
                return;
            LastWakeHour = screen.WakeHour;
            WakeHourChosen?.Invoke(screen.WakeHour);
            StartSleep(screen.WakeHour);
        });
    }

    private void StartSleep(float wakeHour = SleepTransition.WakeHour)
    {
        _sleepWakeHour = wakeHour;
        _readMode = false;
        _ticketMode = false;
        _slotsMode = false;
        _rouletteMode = false;
        _blackjackMode = false;
        _shopMode = false;
        _vendorMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _decorateMode = false;
        if (_sleep.TryStart())
            _sfx?.Play(WorldSfx.SleepStart);
    }

    private (MapProp Prop, VendorDef Vendor)? FindNearbyVendor()
    {
        if (_vendors is null)
            return null;
        foreach (var prop in _map.Objects)
        {
            if (!_vendors.TryGetForProp(prop.PropId, out var vendor))
                continue;
            var def = _props.TryGet(prop.PropId, out var d, out _) ? d : null;
            if (ReadablePropProbe.IsNear(prop, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, 8f, requireReadable: false))
                return (prop, vendor);
        }

        return null;
    }

    private MapProp? FindNearbyReadable() =>
        ReadablePropProbe.FindNearest(
            _map.Objects,
            id => _props.TryGet(id, out var def, out _) ? def : null,
            _player.X,
            _player.Y,
            Player.BodyWidth,
            Player.BodyHeight);

    private MapProp? FindNearbyUsableProp(string use) =>
        ReadablePropProbe.FindNearestUsable(
            _map.Objects,
            id => _props.TryGet(id, out var def, out _) ? def : null,
            use,
            _player.X,
            _player.Y,
            Player.BodyWidth,
            Player.BodyHeight);

    private enum CasinoTableKind
    {
        Blackjack,
        Roulette,
        Slots
    }

    private const string BlackjackTableProp = "casino_blackjack_table";
    private const string RouletteTableProp = "casino_roulette_table";
    private const string SlotMachineProp = "slot_machine";

    /// <summary>
    /// True while a full-screen casino table or the factory sorting line is open (Game1 keeps
    /// Esc from quitting and draws it over the world).
    /// </summary>
    public bool IsCasinoOpen =>
        _minigame is not null ||
        (_blackjackMode && _blackjackScreen is not null) ||
        (_rouletteMode && _rouletteScreen is not null) ||
        (_slotsMode && _slotScreen is not null) ||
        (_factoryMode && _factoryScreen is not null) ||
        (_aquariumMode && _aquariumScreen is not null);

    public bool IsFactoryBeltRunning => _factoryMode && _factoryScreen is { BeltRunning: true };

    /// <summary>0..1 proximity to nearby water tiles for ambient water bed mixing.</summary>
    public float ComputeWaterProximity()
    {
        var tile = PlayerTile;
        return AmbientPlanner.WaterProximity(
            tile.X,
            tile.Y,
            _map.Width,
            _map.Height,
            (x, y) => string.Equals(TileColors.KeyForId(_map.TileAt(x, y)), "water", StringComparison.OrdinalIgnoreCase));
    }

    private bool IsNearFactoryStation()
    {
        if (_factoryScreen is null)
            return false;
        foreach (var prop in _map.Objects)
        {
            if (prop.PropId != _factoryProp)
                continue;
            var def = _props.TryGet(prop.PropId, out var d, out _) ? d : null;
            if (ReadablePropProbe.IsNear(prop, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, 6f, requireReadable: false))
                return true;
        }

        return false;
    }

    private void OpenFactory()
    {
        if (_factoryScreen is null)
            return;
        _readMode = false;
        _ticketMode = false;
        _shopMode = false;
        _decorateMode = false;
        _blackjackMode = false;
        _rouletteMode = false;
        _vendorMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _slotsMode = false;
        _factoryMode = true;
        _factoryScreen.Open();
    }

    /// <summary>True while a modal (casino table or street stall) should consume Esc instead of quitting.</summary>
    public bool HasEscapeModal =>
        IsCasinoOpen || _vendorMode || _fishBuyerMode || _shopMode || _decorateMode || _ticketMode || _slotsMode || _readMode || _fishing.Active;

    private CasinoTableKind? FindNearbyCasinoTable()
    {
        foreach (var prop in _map.Objects)
        {
            CasinoTableKind kind;
            if (prop.PropId == BlackjackTableProp && _blackjackScreen is not null)
                kind = CasinoTableKind.Blackjack;
            else if (prop.PropId == RouletteTableProp && _rouletteScreen is not null)
                kind = CasinoTableKind.Roulette;
            else if (prop.PropId == SlotMachineProp && _slotScreen is not null)
                kind = CasinoTableKind.Slots;
            else
                continue;

            var def = _props.TryGet(prop.PropId, out var d, out _) ? d : null;
            if (ReadablePropProbe.IsNear(prop, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, 6f, requireReadable: false))
                return kind;
        }

        return null;
    }

    private void OpenCasino(CasinoTableKind kind)
    {
        _readMode = false;
        _ticketMode = false;
        _shopMode = false;
        _vendorMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _decorateMode = false;
        _blackjackMode = kind == CasinoTableKind.Blackjack && _blackjackScreen is not null;
        _rouletteMode = kind == CasinoTableKind.Roulette && _rouletteScreen is not null;
        _slotsMode = kind == CasinoTableKind.Slots && _slotScreen is not null;
        if (_blackjackMode)
            _blackjackScreen!.Open();
        if (_rouletteMode)
            _rouletteScreen!.Open();
        if (_slotsMode)
            _slotScreen!.Open();
    }

    private void UpdateCasino(in PlayerIntent intent, float dt)
    {
        if (_minigame is not null)
            UpdateMinigame(intent, dt);
        else if (_blackjackMode && _blackjackScreen is not null)
        {
            if (intent.DecorToggle || !_blackjackScreen.Update(intent, dt))
                _blackjackMode = false;
        }
        else if (_rouletteMode && _rouletteScreen is not null)
        {
            if (intent.RouletteToggle || !_rouletteScreen.Update(intent, dt))
                _rouletteMode = false;
        }
        else if (_slotsMode && _slotScreen is not null)
        {
            if (intent.SlotsToggle || !_slotScreen.Update(intent, dt))
                _slotsMode = false;
        }
        else if (_factoryMode && _factoryScreen is not null)
        {
            if (!_factoryScreen.Update(intent, dt))
                _factoryMode = false;
        }
        else if (_aquariumMode && _aquariumScreen is not null)
        {
            if (!_aquariumScreen.Update(intent, dt))
                _aquariumMode = false;
        }

        ReportCasinoRounds();
    }

    /// <summary>Pixel layer of the open table, drawn after lighting into the virtual target.</summary>
    public void DrawCasino(SpriteBatch spriteBatch)
    {
        if (_minigame is not null)
            DrawMinigame(spriteBatch);
        else if (_blackjackMode)
            _blackjackScreen?.DrawPixels(spriteBatch);
        else if (_rouletteMode)
            _rouletteScreen?.DrawPixels(spriteBatch);
        else if (_slotsMode)
            _slotScreen?.DrawPixels(spriteBatch);
        else if (_factoryMode)
            _factoryScreen?.DrawPixels(spriteBatch);
        else if (_aquariumMode)
            _aquariumScreen?.DrawPixels(spriteBatch);
    }

    /// <summary>Text layer of the open table, drawn in screen space over the upscaled frame.</summary>
    public void DrawCasinoText(SpriteBatch spriteBatch, GameFont font, Rectangle dest)
    {
        var painter = new UiText(spriteBatch, font, dest);
        if (_minigame is not null)
            DrawMinigameText(painter);
        else if (_blackjackMode)
            _blackjackScreen?.DrawText(painter);
        else if (_rouletteMode)
            _rouletteScreen?.DrawText(painter);
        else if (_slotsMode)
            _slotScreen?.DrawText(painter);
        else if (_factoryMode)
            _factoryScreen?.DrawText(painter);
        else if (_aquariumMode)
            _aquariumScreen?.DrawText(painter);
    }

    /// <summary>Screenshot harness: stage a HUD mode (hud, shop, ticket, read, slots, decorate).</summary>
    public bool DebugOpenMode(string mode, float centerX, float centerY)
    {
        _player.SetPosition(centerX - Player.BodyWidth / 2f, centerY - Player.BodyHeight / 2f);
        _inventory.SelectHotbar(0);
        switch (mode)
        {
            case "hud":
                _nearbyNpc = _npcs.OrderBy(n => MathF.Abs(n.X - centerX) + MathF.Abs(n.Y - centerY)).FirstOrDefault();
                _nearbyExhibit = FindNearbyExhibit();
                return true;
            case "dialogue":
            case var d when d.StartsWith("dialogue:", StringComparison.Ordinal):
                var name = mode.Length > 9 ? mode[9..] : null;
                var npc = name is null
                    ? _npcs.OrderBy(n => MathF.Abs(n.X - centerX) + MathF.Abs(n.Y - centerY)).FirstOrDefault()
                    : _npcs.FirstOrDefault(n => string.Equals(n.NameEn, name, StringComparison.OrdinalIgnoreCase) ||
                                                string.Equals(n.DialogueId, name, StringComparison.OrdinalIgnoreCase));
                if (npc is null)
                    return false;
                _events.Publish(new StartDialogueRequest(npc.DialogueId, npc.NameRu, npc.NameEn, npc.ColorKey, npc.PortraitStem));
                return true;
            case "shop" when _shop is not null && _furniture is not null:
                _shopMode = true;
                return true;
            case "vendor" when _vendors is not null:
                foreach (var obj in _map.Objects)
                {
                    if (!_vendors.TryGetForProp(obj.PropId, out var v))
                        continue;
                    _activeVendor = v;
                    _activeVendorProp = obj;
                    _vendorIndex = 0;
                    _vendorMode = true;
                    return true;
                }

                return false;
            case "decorate" when _decor is not null && _furniture is not null:
                SetDecorate(true);
                return true;
            case var dec when dec.StartsWith("decorate:", StringComparison.Ordinal) && _decor is not null && _furniture is not null:
                SetDecorate(true);
                _decorEditor?.PickFromBag(dec[9..]);
                UpdateDecorate(PlayerIntent.None(0));
                return true;
            case "slots" when _slots is not null:
                _slotsMode = true;
                return true;
            case "ticket" when _stations is not null:
                var station = _stations.Stations.FirstOrDefault(s => s.MapId == _map.Id);
                if (station is null)
                    return false;
                _ticketFrom = station;
                _ticketDestIndex = 0;
                _ticketMode = true;
                return true;
            case "read":
                var prop = _map.Objects.FirstOrDefault(p => p.Readable);
                if (prop is null)
                    return false;
                OpenRead(prop);
                return true;
            case "defense":
                return DebugStageDefense();
            case "fish_buyer":
                var desk = _map.Objects.FirstOrDefault(p => string.Equals(p.PropId, OpenSandbox2D.Aquarium.FishBuyer.DeskPropId, StringComparison.OrdinalIgnoreCase));
                if (desk is null)
                    return false;
                _inventory.Give("sprat", 1, notify: false);
                _inventory.Give("herring", 1, notify: false);
                _inventory.Give("sea_bass", 1, notify: false);
                OpenFishBuyer(desk);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Screenshot harness: open a table in a scripted state.</summary>
    public bool DebugStageCasino(string game, string step)
    {
        if (game == "aquarium")
        {
            var parts = step.Split(':', 2);
            return DebugStageAquarium(parts[0], parts.Length > 1 ? parts[1] : "");
        }

        if (game == "factory" && _factoryScreen is not null)
        {
            OpenFactory();
            _factoryScreen.DebugStage(step);
            return true;
        }

        if (game == "blackjack" && _blackjackScreen is not null && _blackjack is not null)
        {
            OpenCasino(CasinoTableKind.Blackjack);
            var idle = PlayerIntent.None(0);
            if (step is "play" or "result")
            {
                _blackjack.TryDeal(_wallet, 50);
                if (_blackjack.Phase == BlackjackPhase.PlayerTurn)
                    _blackjack.TryHit(_wallet);
                if (step == "result" && _blackjack.Phase == BlackjackPhase.PlayerTurn)
                    _blackjack.TryStand(_wallet);
            }
            else
            {
                foreach (var slot in new[] { 3, 2, 1 })
                    _blackjackScreen.Update(new PlayerIntent(0, 0, 0, false, weaponSlot: slot), 0f);
            }

            _blackjackScreen.Update(idle, 0f);
            _blackjackScreen.Snap();
            _blackjackScreen.Update(idle, 0f);
            return true;
        }

        if (game == "roulette" && _rouletteScreen is not null)
        {
            OpenCasino(CasinoTableKind.Roulette);
            _rouletteScreen.DebugPlace(RouletteBetKind.Straight, 17, 2);
            _rouletteScreen.DebugPlace(RouletteBetKind.Red, -1, 3);
            _rouletteScreen.DebugPlace(RouletteBetKind.Dozen2, -1, 1);
            _rouletteScreen.DebugPlace(RouletteBetKind.Column3, -1, 0);
            var idle = PlayerIntent.None(0);
            if (step is "spin" or "result")
            {
                _rouletteScreen.DebugSpin();
                _rouletteScreen.Update(idle, 0f);
                if (step == "spin")
                    _rouletteScreen.SnapToSpinProgress(0.45f);
                else
                    _rouletteScreen.Snap();
            }

            _rouletteScreen.Update(idle, 0.016f);
            return true;
        }

        if (game == "slots" && _slotScreen is not null && _slots is not null)
        {
            OpenCasino(CasinoTableKind.Slots);
            var idle = PlayerIntent.None(0);
            _slotScreen.DebugSetBet(1, 5);
            switch (step)
            {
                case "spin":
                    _slots.TrySpin(_wallet, 10, 5);
                    _slotScreen.Update(idle, 0f);
                    _slotScreen.DebugMidSpin();
                    break;
                case "result":
                    var (a, b, c) = DebugFindMultiLineWin();
                    _slots.ForceStops(_wallet, 10, 5, a, b, c);
                    _slotScreen.Update(idle, 0f);
                    _slotScreen.DebugLandAndPlay(0.4f);
                    break;
                case "jackpot":
                    // Every strip starts with a seven, so stop 0 lines them up on the middle row.
                    _slots.ForceStops(_wallet, 10, 5, 0, 0, 0);
                    _slotScreen.Update(idle, 0f);
                    _slotScreen.DebugLandAndPlay(0.9f);
                    break;
            }

            _slotScreen.Update(idle, 0f);
            return true;
        }

        return false;
    }

    /// <summary>Screenshot harness: reel stops where several lines win, including a three-of-a-kind.</summary>
    private static (int, int, int) DebugFindMultiLineWin()
    {
        for (var a = 0; a < SlotReels.StripLength(0); a++)
        for (var b = 0; b < SlotReels.StripLength(1); b++)
        for (var c = 0; c < SlotReels.StripLength(2); c++)
        {
            var wins = 0;
            var triple = false;
            for (var line = 0; line < SlotReels.LineCount; line++)
            {
                var (mult, count) = SlotPaytable.Evaluate(
                    SlotReels.SymbolAt(0, a, SlotReels.RowOf(line, 0)),
                    SlotReels.SymbolAt(1, b, SlotReels.RowOf(line, 1)),
                    SlotReels.SymbolAt(2, c, SlotReels.RowOf(line, 2)));
                if (mult == 0)
                    continue;
                wins++;
                triple |= count == 3 && mult < 50;
            }

            if (wins >= 2 && triple)
                return (a, b, c);
        }

        return (0, 0, 0);
    }

    private void OpenRead(MapProp? prop)
    {
        _readMode = true;
        _readProp = prop;
        _readSpotText = null;
        _ticketMode = false;
        _slotsMode = false;
        _rouletteMode = false;
        _blackjackMode = false;
        _shopMode = false;
        _vendorMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _decorateMode = false;
        _sfx?.Play(WorldSfx.PaperOpen);
    }

    private void CloseRead()
    {
        if (!_readMode)
            return;
        _readMode = false;
        _readProp = null;
        _readSpotText = null;
        _sfx?.Play(WorldSfx.PaperClose);
    }

    private void UpdateRead(in PlayerIntent intent, float dt)
    {
        _player.Update(_map, intent, dt);
        PlayFootstep();
        FollowCamera();
        _onDoor = false;
        _nearbyNpc = null;
        _nearbyStation = null;
        _nearbyReadable = FindNearbyReadable();

        var stillNear = _readSpotText is not null
            ? StillNearSpotReading()
            : _readProp is not null &&
              _nearbyReadable is not null &&
              ReferenceEquals(_nearbyReadable, _readProp);
        if (!stillNear || intent.Confirm || intent.DecorRemove)
            CloseRead();
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        RefreshVisibleNpcs();

        DrawWorld(spriteBatch);
        DrawHud(spriteBatch);
    }

    /// <summary>World only (no HUD) — used before lighting multiply.</summary>
    public void DrawWorld(SpriteBatch spriteBatch, bool environmentOnly = false)
    {
        var pixel = _sprites.WhitePixel;
        var ts = _map.TileSize;
        var camX = PixelSnap.SnapCamera(_camera.X);
        var camY = PixelSnap.SnapCamera(_camera.Y);
        _combat.SetCamera(camX, camY);
        var startTx = Math.Max(0, (int)(camX / ts));
        var startTy = Math.Max(0, (int)(camY / ts));
        var endTx = Math.Min(_map.Width - 1, (int)((camX + Game1.VirtualWidth) / ts));
        var endTy = Math.Min(_map.Height - 1, (int)((camY + Game1.VirtualHeight) / ts));

        // Ground pass — one baked texture (organic edges, faces, walls), then decals.
        if (_ground is not null)
        {
            var icx = (int)camX;
            var icy = (int)camY;
            var src = new Rectangle(icx, icy, Game1.VirtualWidth, Game1.VirtualHeight);
            src = Rectangle.Intersect(src, new Rectangle(0, 0, _ground.Width, _ground.Height));
            spriteBatch.Draw(
                _ground,
                new Rectangle(src.X - icx, src.Y - icy, src.Width, src.Height),
                src,
                Color.White);
            // Moving surface: foam, lapping, ripples (the map bake keeps the still bed).
            if (!OverviewPass)
                _water?.Draw(spriteBatch, icx, icy, Game1.VirtualWidth, Game1.VirtualHeight, _bobTime);
            for (var ty = startTy; ty <= endTy; ty++)
            for (var tx = startTx; tx <= endTx; tx++)
            {
                var id = _map.TileAt(tx, ty);
                if (!BuildingPerspective.IsStructure(id) && !(_groundRenderer?.Painter.IsWall(id) ?? false))
                    DrawDecal(spriteBatch, tx, ty, ts);
            }
        }
        else
        {
            for (var ty = startTy; ty <= endTy; ty++)
            {
                for (var tx = startTx; tx <= endTx; tx++)
                {
                    var id = _map.TileAt(tx, ty);
                    if (BuildingPerspective.IsOverhead(id) || IsLegacyPropTile(id))
                        continue;
                    DrawTile(spriteBatch, pixel, tx, ty, ts);
                    var overlayId = id == RailTerrainId ? InferRailUnderlay(tx, ty) : id;
                    DrawOverlays(spriteBatch, tx, ty, ts, overlayId);
                    DrawDecal(spriteBatch, tx, ty, ts);
                }
            }
        }

        DrawStationMarkers(spriteBatch, pixel, ts);

        // Rugs lie on the floor under every shadow and actor.
        DrawRugs(spriteBatch);

        // Ground-level outdoor weather: wet darkening & sheen, puddles, snow cover drifts, splashes/ripples.
        var wx = CurrentWeather;
        if (!OverviewPass)
            _weatherRenderer?.DrawGround(spriteBatch, pixel, _camera.X, _camera.Y, Game1.VirtualWidth, Game1.VirtualHeight, in wx, _fx.Daylight);

        // Shadow pass — under Y-sorted actors/props.
        if (_fx.Shadows)
            DrawShadows(spriteBatch, environmentOnly);

        // Blood, pools, resting brass, bullet shadows — under everyone's feet.
        Func<float, float, bool>? flPoint = IsArenaFlashlightActive ? IsFlashlightPointVisible : null;
        Func<float, float, bool>? flEntity = IsArenaFlashlightActive ? IsFlashlightEntityVisible : null;
        if (!OverviewPass && !environmentOnly)
        {
            _combat.DrawGround(spriteBatch, camX, camY, _npcs, _player, DeadRemoteBodies(), flPoint);
            DrawMeleeGroundFx(spriteBatch);
        }

        // Y-sort: buildings + props + actors.
        var drawables = new List<(float sortY, Action draw)>();
        _emissiveDraws.Clear();
        var hour = SeasonalEmissiveHour();

        for (var ty = Math.Max(0, startTy - 1); ty <= Math.Min(_map.Height - 1, endTy + 1); ty++)
        {
            for (var tx = startTx; tx <= endTx; tx++)
            {
                var id = _map.TileAt(tx, ty);
                if (!BuildingPerspective.IsStructure(id))
                    continue;
                // Building props draw these; interior doors are painted into the ground.
                if (CoveredByBuilding(tx, ty) || (_isInterior && _ground is not null))
                    continue;
                var capturedTx = tx;
                var capturedTy = ty;
                // South edge of the tile. Facade overlays (esp. 2-tile-wide windows) must
                // sort slightly after every wall on this row so unstable equal-key order
                // cannot let a neighbor wall paint over them when the player moves.
                var sortY = (capturedTy + 1) * ts;
                drawables.Add((sortY, () =>
                    DrawTile(spriteBatch, pixel, capturedTx, capturedTy, ts)));
                if (_map.TryGetFacadeDecor(capturedTx, capturedTy, out _))
                {
                    drawables.Add((sortY + 0.1f, () =>
                        DrawFacadeDecor(spriteBatch, capturedTx, capturedTy, ts)));
                }
            }
        }

        foreach (var prop in EnumerateProps())
        {
            if (prop.Flat)
                continue;
            var captured = prop;
            Action draw = () => DrawProp(spriteBatch, captured);
            drawables.Add((captured.Y, draw));
            if (_props.TryGet(EffectivePropId(prop.PropId), out var def, out _) && def.IsEmissiveAt(hour))
                _emissiveDraws.Add(draw);
        }

        foreach (var npc in _npcs)
        {
            if (npc.IsDead || npc.IsProneAlive || npc.BeingCarried || OverviewPass || environmentOnly || IsPlayedByActor(npc.Id) || IsHiddenByDefense(npc.Id))
                continue;
            if (flEntity is not null && !IsArenaNpcShown(npc))
                continue;
            var captured = npc;
            if (npc.InBed)
            {
                var bed = BedRest.BedFromBody(npc.X, npc.Y);
                drawables.Add((bed.PropY + 0.5f, () => DrawSleeper(spriteBatch, captured, bed)));
                continue;
            }

            var footY = npc.Y + Npc.BodyHeight;
            var hasMelee = TryGetMeleePose(captured.Id, captured.Consciousness, captured.Anim.Facing, out var npcPose);
            var npcSortY = footY + (hasMelee ? MeleeSortBias(npcPose) : 0f);
            drawables.Add((npcSortY, () => DrawBody(
                spriteBatch,
                captured.SpriteId,
                captured.X,
                captured.Y,
                Npc.BodyWidth,
                Npc.BodyHeight,
                captured.Anim.Facing,
                captured.Anim.Column,
                captured,
                lift: captured.Anim.Lift,
                meleePose: hasMelee ? npcPose : null,
                meleeActorId: captured.Id)));
        }

        if (OverviewPass)
        {
            DrawSorted(drawables);
            return;
        }

        var hidePlayer = _cutscene is { Active: true, PlayerHidden: true } ||
                         _player.Health.IsDead ||
                         (IsAquariumDefenseActive && _defense.IsPlayerRespawning) ||
                         IsArenaLocalPlayerDead;
        if (!hidePlayer)
        {
            var hasPlayerMelee = TryGetMeleePose(PlayerMeleeId, _player.Consciousness, _player.Anim.Facing, out var pPose);
            var pSortY = _player.Y + Player.BodyHeight + (hasPlayerMelee ? MeleeSortBias(pPose) : 0f);
            drawables.Add((pSortY, () => DrawBody(
                spriteBatch,
                LocalPlayerSpriteId,
                _player.X,
                _player.Y,
                Player.BodyWidth,
                Player.BodyHeight,
                _player.Anim.Facing,
                _player.Anim.Column,
                flashPlayer: true,
                lift: _player.Anim.Lift,
                meleePose: hasPlayerMelee ? pPose : null,
                meleeActorId: PlayerMeleeId)));
        }

        if (!environmentOnly)
        {
            AddRemoteDrawables(drawables, spriteBatch);

            AddCutsceneDrawables(drawables, spriteBatch);
            AddCutsceneActorDrawables(drawables, spriteBatch);
            AddCritterDrawables(drawables, spriteBatch);
            AddRoyaleDrawables(drawables, spriteBatch);
            AddThrowDrawables(drawables, spriteBatch);

            foreach (var pickup in _pickups)
            {
                if (!pickup.Alive)
                    continue;
                var captured = pickup;
                if (pickup.IsCash)
                {
                    drawables.Add((pickup.Y + 3f, () => DrawCoin(spriteBatch, pixel, captured)));
                    continue;
                }

                var px = pickup.X;
                var py = pickup.Y;
                var icon = _items.GetOrFallback(pickup.ItemId).Icon;
                var bob = MathF.Round(MathF.Sin(_bobTime * 3f + px * 0.1f) * 1.5f);
                drawables.Add((py + 6f, () =>
                {
                    if (!_sprites.TryGet(icon, out var tex))
                        return;
                    var ux = PixelSnap.ToScreen(px + 3f - tex.Width / 2f, _camera.X);
                    var uy = PixelSnap.ToScreen(py + 5f - tex.Height + bob, _camera.Y);
                    spriteBatch.Draw(tex, new Rectangle(ux, uy, tex.Width, tex.Height), Color.White);
                }));
            }
        }

        _combat.AddDrawables(drawables, spriteBatch, _player, _npcs, playerOnly: environmentOnly, entityVisibleAt: flEntity, pointVisibleAt: flPoint,
            npcVisible: flEntity is null ? null : IsArenaNpcShown);

        DrawSorted(drawables);

        if (environmentOnly)
            return;

        _fishing.DrawWorld(spriteBatch, _player, _camera.X, _camera.Y);
        DrawArenaWorldOverlays(spriteBatch);
        DrawRoyaleStorm(spriteBatch);

        if (_decorateMode)
            DrawDecorOverlay(spriteBatch);

        // Drifting cloud shadows and layered precipitation/fog (lit by night street lamps).
        if (!OverviewPass)
        {
            _weatherRenderer?.DrawCloudShadows(spriteBatch, _camera.X, _camera.Y, Game1.VirtualWidth, Game1.VirtualHeight, in wx, RawDaylight);
            _weatherRenderer?.DrawAir(spriteBatch, pixel, _camera.X, _camera.Y, Game1.VirtualWidth, Game1.VirtualHeight, in wx, _fx.Daylight);
        }

        // Droplets, chips, smoke and brass in the air, plus drifting spring petals / falling autumn leaves.
        _combat.DrawAir(spriteBatch, flPoint);
        _seasonParticles.Draw(spriteBatch, pixel, _camera.X, _camera.Y);
        DrawMeleeAirFx(spriteBatch);
        DrawCutsceneSmoke(spriteBatch);
    }

    private void DrawSorted(List<(float sortY, Action draw)> drawables)
    {
        // Stable: equal feet lines keep insertion order, so overlapping props never swap frame to frame.
        _frameDraws.Clear();
        _frameDraws.AddRange(drawables.OrderBy(d => d.sortY).Select(d => d.draw));
        foreach (var draw in _frameDraws)
            draw();
    }

    /// <summary>Legacy virtual-res HUD — screen-space <see cref="GameHud"/> owns drawing now.</summary>
    public void DrawHud(SpriteBatch spriteBatch)
    {
        // no-op: Game1 draws GameHud after letterbox upscale
    }

    public HudState CaptureHudState()
    {
        if (!ShowHud || IsCutsceneActive || _minigame is { CoversHud: true })
            return new HudState { Visible = false };

        var mode = HudMode.None;
        if (_sleep.Active)
            mode = HudMode.None;
        else if (_factoryMode && _factoryScreen is not null)
            mode = HudMode.Factory;
        else if (_aquariumMode && _aquariumScreen is not null)
            mode = HudMode.Aquarium;
        else if (_readMode && (_readProp is not null || _readSpotText is not null))
            mode = HudMode.Read;
        else if (_vendorMode && _activeVendor is not null)
            mode = HudMode.Vendor;
        else if (_fishBuyerMode)
            mode = HudMode.FishBuyer;
        else if (_ticketMode && _ticketFrom is not null)
            mode = HudMode.Ticket;
        else if (_slotsMode && _slots is not null)
            mode = HudMode.Slots;
        else if (_rouletteMode && _roulette is not null)
            mode = HudMode.Roulette;
        else if (_blackjackMode && _blackjack is not null)
            mode = HudMode.Blackjack;
        else if (_shopMode && _shop is not null)
            mode = HudMode.Shop;
        else if (_decorateMode && _furniture is not null)
            mode = HudMode.Decorate;
        else if (_fishing.Active)
            mode = HudMode.Fishing;

        var state = new HudState
        {
            Visible = true,
            HpCurrent = _player.Health.Current,
            HpMax = _player.Health.Max,
            PlayerBleeding = _player.BodyDamage.IsBleeding,
            RespawnSecondsLeft = RespawnSecondsLeft,
            RespawnSecondsTotal = RespawnSecondsTotal,
            RespawnTitleEn = IsEncounterPlayerDown ? "DOWN" : null,
            Wallet = _wallet.Balance,
            MapId = _map.Id,
            Hour = _getHour(),
            DateText = _calendar?.Today.Short,
            CurrentSeason = CurrentSeason,
            IsDaylight = _calendar?.Sun.IsDaylight(_getHour()),
            Mode = mode
        };

        if (_sleep.Active || _detention.Active)
            return state;

        var final = mode switch
        {
            HudMode.None => CaptureFreeRoam(state),
            HudMode.Read => WithPoliceHud(state with { ReadTextEn = _readSpotText ?? _readProp!.TextEn }),
            HudMode.Decorate => WithPoliceHud(CaptureDecor(state)),
            HudMode.Shop => WithPoliceHud(CaptureShop(state)),
            HudMode.Vendor => WithPoliceHud(CaptureVendor(state)),
            HudMode.FishBuyer => WithPoliceHud(CaptureFishBuyer(state)),
            HudMode.Ticket => WithPoliceHud(CaptureTicket(state)),
            HudMode.Fishing => WithPoliceHud(state with { Hints = _fishing.Hints() }),
            _ => WithPoliceHud(state)
        };
        return WithMeleeHud(WithCasingHud(WithEncounterHud(WithDefenseHud(final))));
    }

    private HudState CaptureFreeRoam(HudState state)
    {
        var hints = new List<HudHint>();
        string? notice = null;
        if (_shop is not null && (_shopClosedTimer > 0f || !IsShopOpenNow()))
            notice = $"Closed · open {_shop.OpenHour:0}:00–{_shop.CloseHour:0}:00";

        var prompt = HudPrompt.None;
        string? target = null;
        if (_nearDrill)
            (prompt, target) = (HudPrompt.Use, DrillPrompt());
        else if (CasingPrompt() is { } note)
            (prompt, target) = (HudPrompt.Use, note);
        else if (CritterPrompt() is { } grab)
            (prompt, target) = (HudPrompt.Use, grab);
        else if (_nearbyNpc is not null)
            (prompt, target) = (HudPrompt.Talk, _nearbyNpc.NameEn);
        else if (_nearStacksCrank)
            (prompt, target) = (HudPrompt.Use, StacksPrompt());
        else if (_onDoor)
            (prompt, target) = (HudPrompt.Enter, _doorTarget);
        else if (_nearbySpot is not null)
            (prompt, target) = (HudPrompt.Use, _nearbySpot.PromptEn);
        else if (_nearbyLookShop is not null)
            (prompt, target) = (HudPrompt.Use, _nearbyLookShop.PromptEn);
        else if (_nearbyArenaSpot is not null)
            (prompt, target) = (HudPrompt.Use, _nearbyArenaSpot.PromptEn);
        else if (_nearbyExhibit is not null)
            (prompt, target) = (HudPrompt.Watch, _nearbyExhibit.NameEn);
        else if (_nearbyFishDesk is not null)
            (prompt, target) = (HudPrompt.Sell, "Aquarium desk");
        else if (_nearbyReadable is not null)
            prompt = HudPrompt.Read;
        else if (_nearbyBed)
            (prompt, target) = (HudPrompt.Sleep, "Bed");
        else if (_nearbyComputer)
            (prompt, target) = (HudPrompt.Use, "Computer");
        else if (_nearbyVendor is { } vendorHit)
            (prompt, target) = (HudPrompt.Buy, vendorHit.Vendor.NameEn);
        else if (_nearbyCasinoTable is { } table)
            (prompt, target) = (HudPrompt.Play, table switch
            {
                CasinoTableKind.Blackjack => "Blackjack",
                CasinoTableKind.Slots => "Slot machine",
                _ => "Roulette"
            });
        else if (_nearFactoryStation)
            (prompt, target) = (HudPrompt.Work, "Sorting line");
        else if (_nearbyStation is not null)
            (prompt, target) = (HudPrompt.Train, _nearbyStation.NameEn);
        else if (_nearbyFishingSpot is not null)
            prompt = HudPrompt.Fish;

        if (notice is null && _vendorClosedTimer > 0f)
            notice = _vendorClosedNotice;
        else if (notice is null && _nearbyVendor is { } closedHit && !IsVendorOpenNow(closedHit.Vendor))
            notice = VendorClosedMessage(closedHit.Vendor);

        AppendThrowHints(hints);
        return WithPoliceHud(state with { Prompt = prompt, PromptTarget = target, Hints = hints, Notice = notice }, hints);
    }

    private HudState CaptureVendor(HudState state)
    {
        var vendor = _activeVendor!;
        var stock = vendor.StockFor(_calendar?.CurrentSeason);
        var lines = new List<HudShopLine>(stock.Count);
        var selected = Math.Clamp(_vendorIndex, 0, Math.Max(0, stock.Count - 1));
        for (var i = 0; i < stock.Count; i++)
        {
            var offer = stock[i];
            var def = _items.GetOrFallback(offer.ItemId);
            lines.Add(new HudShopLine
            {
                Index = i + 1,
                ItemId = offer.ItemId,
                Key = offer.ItemId,
                NameEn = def.NameEn,
                Price = offer.Price,
                Owned = _inventory.GetCount(offer.ItemId),
                Selected = i == selected
            });
        }

        return state with { VendorTitleEn = vendor.NameEn, VendorNoteEn = vendor.NoteEn, VendorLines = lines };
    }

    private HudState CaptureTicket(HudState state)
    {
        var dests = _stations!.DestinationsFrom(_ticketFrom!.Id, LineOpen, StationOpen);
        var selected = Math.Clamp(_ticketDestIndex, 0, Math.Max(0, dests.Count - 1));
        var lines = new List<HudShopLine>();
        for (var i = 0; i < dests.Count; i++)
        {
            var line = _stations.LineBetween(_ticketFrom, dests[i], LineOpen);
            // Name the train only off the local line ("Moscow · Capital Express").
            var name = line is null || string.Equals(line.Id, TrainLine.DefaultId, StringComparison.OrdinalIgnoreCase)
                ? dests[i].NameEn
                : $"{dests[i].NameEn} · {line.NameEn}";
            var baseFare = _stations.FareBetween(_ticketFrom, dests[i]);
            var fare = line is not null && FareOverride is not null ? FareOverride(line, baseFare) : baseFare;
            lines.Add(new HudShopLine
            {
                Index = i + 1,
                Key = dests[i].Id,
                NameEn = name,
                Price = fare,
                Selected = i == selected
            });
        }

        return state with { TicketFromEn = _ticketFrom.NameEn, TicketPrice = _stations.TicketPrice, TicketLines = lines };
    }

    /// <summary>True when this frame has props that glow and need the emissive pass.</summary>
    public bool HasEmissive => _emissiveDraws.Count > 0;

    /// <summary>
    /// Unlit layer for glowing props, drawn into a cleared target in the frame's Y-sort order:
    /// emissive props paint, and everything sorted in front of them (actors, canopies, trees)
    /// cuts its silhouette out, so a lamp never draws over the player standing before it.
    /// Begins and ends the batch itself.
    /// </summary>
    public void DrawEmissive(SpriteBatch spriteBatch)
    {
        bool? erasing = null;
        foreach (var draw in _frameDraws)
        {
            var emissive = _emissiveDraws.Contains(draw);
            if (!emissive && erasing is null)
                continue;
            if (erasing != !emissive)
            {
                if (erasing is not null)
                    spriteBatch.End();
                spriteBatch.Begin(
                    samplerState: SamplerState.PointClamp,
                    blendState: emissive ? BlendState.AlphaBlend : EraseBlend);
                erasing = !emissive;
            }

            draw();
        }

        if (erasing is not null)
            spriteBatch.End();
    }

    /// <summary>Removes destination color and alpha wherever the source sprite is opaque.</summary>
    private static readonly BlendState EraseBlend = new()
    {
        ColorSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.InverseSourceAlpha
    };

    public IReadOnlyList<LightDef> BakedLights => _bakedLights;

    private void BakeLights()
    {
        _bakedLights.Clear();
        _bakedLights.AddRange(_map.Lights);
        foreach (var prop in EnumerateProps())
        {
            if (!_props.TryGet(prop.PropId, out var def, out _))
                continue;
            foreach (var pl in def.Lights)
            {
                _bakedLights.Add(new LightDef(
                    prop.X + pl.OffsetX,
                    prop.Y + pl.OffsetY,
                    pl.Radius,
                    pl.ColorR,
                    pl.ColorG,
                    pl.ColorB,
                    pl.Intensity,
                    pl.Flicker,
                    pl.NightOnly));
            }
        }
    }

    private const int RailTerrainId = 21;

    private void DrawTile(SpriteBatch spriteBatch, Texture2D pixel, int tx, int ty, int ts)
    {
        var id = _map.TileAt(tx, ty);
        // Rails are a transparent overlay on the ground beneath (inferred from neighbors).
        if (id == RailTerrainId)
        {
            var under = InferRailUnderlay(tx, ty);
            DrawTerrainBody(spriteBatch, pixel, tx, ty, ts, under);
            if (_tiles.TryGetAt(RailTerrainId, tx, ty, _map.TileAt, _map.Width, _map.Height, out var railTex))
            {
                var dx = PixelSnap.ToScreen(tx * ts, _camera.X);
                var dy = PixelSnap.ToScreen(ty * ts, _camera.Y);
                spriteBatch.Draw(railTex, new Rectangle(dx, dy, ts, ts), Color.White);
            }

            return;
        }

        DrawTerrainBody(spriteBatch, pixel, tx, ty, ts, id);
    }

    private void DrawTerrainBody(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        int tx,
        int ty,
        int ts,
        int id)
    {
        var dx = PixelSnap.ToScreen(tx * ts, _camera.X);
        var dy = PixelSnap.ToScreen(ty * ts, _camera.Y);
        var dest = new Rectangle(dx, dy, ts, ts);
        // Custom autotile rules beat the fill-only shortcut (grass/water/…).
        var fillOnly = _tiles.Catalog.PrefersFillOnly(id);
        var tint = fillOnly ? GroundTint(tx, ty) : Color.White;

        if (fillOnly &&
            _tiles.TryGetFill(id, _fx.Variants ? _groundFx.VariantAt(tx, ty) : 0, out var fillTex))
        {
            spriteBatch.Draw(fillTex, dest, tint);
            return;
        }

        if (_tiles.TryGetAt(id, tx, ty, _map.TileAt, _map.Width, _map.Height, out var tex))
        {
            spriteBatch.Draw(tex, dest, tint);
            return;
        }

        var color = TileColors.ForId(id);
        if (_map.TryGetDoor(tx, ty, out _))
            color = Palette.Teal;
        spriteBatch.Draw(pixel, dest, color * tint);
    }

    /// <summary>
    /// Pick ground under a rail cell from orthogonal neighbors (platform / sand / path / …).
    /// </summary>
    private int InferRailUnderlay(int tx, int ty)
    {
        var best = 1; // grass
        var bestScore = -1;
        Consider(tx, ty - 1);
        Consider(tx, ty + 1);
        Consider(tx - 1, ty);
        Consider(tx + 1, ty);
        return best;

        void Consider(int nx, int ny)
        {
            if (!_map.InBounds(nx, ny))
                return;
            var n = _map.TileAt(nx, ny);
            // Platform is a raised walk surface — never use it as rail ballast underlay.
            if (n == RailTerrainId || n == 33 || BuildingPerspective.IsStructure(n) || n == 6)
                return;
            var score = n switch
            {
                10 => 50, // gravel
                13 => 40, // sand
                2 => 30,  // path
                11 => 28, // sidewalk
                9 => 26,  // cobble
                8 => 22,  // dirt
                14 => 20, // mud
                3 => 18,  // plaza
                12 => 16, // asphalt
                1 => 10,  // grass
                _ => 1
            };
            if (score <= bestScore)
                return;
            bestScore = score;
            best = n;
        }
    }

    private void DrawDecal(SpriteBatch spriteBatch, int tx, int ty, int ts)
    {
        if (!_fx.Decals)
            return;

        var id = _groundFx.DecalIdAt(tx, ty);
        if (id is null || !_decals.TryGet(id, out var def, out var tex))
            return;

        DecalScatter.Offset(_map.Id, tx, ty, ts, def.Width, def.Height, out var ox, out var oy);
        var dx = PixelSnap.ToScreen(tx * ts + ox, _camera.X);
        var dy = PixelSnap.ToScreen(ty * ts + oy, _camera.Y);
        spriteBatch.Draw(tex, new Rectangle(dx, dy, def.Width, def.Height), Color.White);
    }

    private Color GroundTint(int tx, int ty)
    {
        if (!_fx.TintNoise)
            return Color.White;

        var factor = TintNoise.DarkenFactor(
            _groundFx.TintLevelAt(tx, ty),
            _fx.TintLevels,
            _fx.TintMaxDarken);
        return new Color(factor, factor, factor, 1f);
    }

    private void BakeMapShadow()
    {
        _mapShadow?.Dispose();
        _mapShadow = null;
        if (!_fx.Shadows)
            return;

        var ts = _map.TileSize;
        var alpha = BuildingShadowRaster.Raster(
            _map.Width,
            _map.Height,
            ts,
            _map.TileAt,
            (x, y) => BuildingPerspective.IsStructure(_map.TileAt(x, y)) && !CoveredByBuilding(x, y),
            (x, y) => _map.TileAt(x, y) == 6 && _ground is null,
            _fx.SunDirX,
            _fx.SunDirY,
            _fx.LengthScale,
            _fx.WallHeightPx,
            castSun: !_isInterior);

        // Building props: sweep each footprint with its own wall height.
        if (!_isInterior)
        {
            var pw = _map.Width * ts;
            var ph = _map.Height * ts;
            foreach (var (prop, def) in _buildingProps)
            {
                var hb = def.EffectiveHitbox;
                hb.ToWorld(prop.X, prop.Y, def.AnchorX, def.AnchorY, out var bx, out var by);
                var height = def.CastHeight > 0 ? def.CastHeight : _fx.WallHeightPx;
                BuildingShadowRaster.SweepRect(
                    alpha, pw, ph,
                    (int)bx, (int)by, (int)(bx + hb.W), (int)(by + hb.H),
                    _fx.SunDirX, _fx.SunDirY,
                    height * _fx.LengthScale,
                    ts, _map.Width, _map.Height,
                    CoveredByBuilding);
            }

            BuildingShadowRaster.StampSouthContact(
                alpha, pw, ph, _map.Width, _map.Height, ts, _map.TileAt,
                CoveredByBuilding, (_, _) => false);
        }

        _mapShadow = _shadows.CreateMapShadowTexture(
            alpha,
            _map.Width * ts,
            _map.Height * ts);
    }

    private void DrawShadows(SpriteBatch spriteBatch, bool environmentOnly = false)
    {
        var tint = ShadowTint();

        if (_mapShadow is not null)
        {
            var dx = PixelSnap.ToScreen(0, _camera.X);
            var dy = PixelSnap.ToScreen(0, _camera.Y);
            spriteBatch.Draw(
                _mapShadow,
                new Rectangle(dx, dy, _mapShadow.Width, _mapShadow.Height),
                tint);
        }

        foreach (var prop in EnumerateProps())
            DrawPropShadow(spriteBatch, prop, tint);

        var hidePlayerShadow = _cutscene is { Active: true, PlayerHidden: true } ||
                               (IsAquariumDefenseActive && _defense.IsPlayerRespawning) ||
                               IsArenaLocalPlayerDead;
        if (environmentOnly)
        {
            if (!hidePlayerShadow)
                DrawActorBlob(spriteBatch, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, tint);
            return;
        }

        DrawCasingCones(spriteBatch);

        foreach (var npc in _npcs)
        {
            if (npc.IsDead || npc.IsProneAlive || npc.BeingCarried || npc.InBed || IsPlayedByActor(npc.Id) || IsHiddenByDefense(npc.Id))
                continue;
            if (!IsArenaNpcShown(npc))
                continue;
            DrawActorBlob(spriteBatch, npc.X, npc.Y, Npc.BodyWidth, Npc.BodyHeight, tint);
        }

        DrawThrowShadows(spriteBatch, tint);

        if (!hidePlayerShadow)
            DrawActorBlob(spriteBatch, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, tint);
        DrawRemoteShadows(spriteBatch, tint);

        DrawCutsceneShadows(spriteBatch, tint);
        DrawCutsceneActorShadows(spriteBatch, tint);

        foreach (var pickup in _pickups)
        {
            if (!pickup.Alive)
                continue;
            DrawActorBlob(spriteBatch, pickup.X - 1f, pickup.Y, 6f, 4f, tint);
        }
    }

    private void DrawPropShadow(SpriteBatch spriteBatch, MapProp prop, Color tint)
    {
        var id = EffectivePropId(prop.PropId);
        if (!_props.TryGet(id, out var def, out _))
            return;

        var mode = def.Shadow.Mode;
        if (_isInterior && mode == PropShadowMode.Silhouette)
            mode = PropShadowMode.Blob;
        if (mode == PropShadowMode.None)
            return;

        var scale = def.Shadow.Scale;
        var ox = def.Shadow.OffsetX;
        var oy = def.Shadow.OffsetY;

        if (mode == PropShadowMode.Silhouette &&
            !_isInterior &&
            _shadows.TryGetSilhouette(id, out var silTex, out var originX, out var originY))
        {
            // Baked tex (0,0) is sprite-space (originX, originY). Scale about the feet
            // so prop.X/Y stay planted — scaling from top-left left a gap (looked like a
            // second blob under the sprite).
            PropShadowDraw.ScaledTopLeft(
                prop.X,
                prop.Y,
                def.AnchorX,
                def.AnchorY,
                originX,
                originY,
                scale,
                ox,
                oy,
                out var worldX,
                out var worldY);
            var w = Math.Max(1, (int)MathF.Round(silTex.Width * scale));
            var h = Math.Max(1, (int)MathF.Round(silTex.Height * scale));
            var dx = PixelSnap.ToScreen(worldX, _camera.X);
            var dy = PixelSnap.ToScreen(worldY, _camera.Y);
            spriteBatch.Draw(silTex, new Rectangle(dx, dy, w, h), tint);
            return;
        }

        // Blob under feet.
        var footX = prop.X + ox;
        var footY = prop.Y + oy;
        var bw = Math.Max(8f, def.Width * 0.55f * scale);
        var bh = Math.Max(4f, bw * 0.45f);
        DrawBlobAt(spriteBatch, footX, footY, bw, bh, tint);
    }

    private void DrawActorBlob(
        SpriteBatch spriteBatch,
        float worldX,
        float worldY,
        float bodyW,
        float bodyH,
        Color tint)
    {
        var footX = worldX + bodyW * 0.5f;
        var footY = worldY + bodyH;
        var bw = Math.Max(8f, bodyW * 1.1f);
        var bh = Math.Max(4f, bw * 0.45f);
        DrawBlobAt(spriteBatch, footX, footY, bw, bh, tint);
    }

    private void DrawBlobAt(
        SpriteBatch spriteBatch,
        float footX,
        float footY,
        float width,
        float height,
        Color tint)
    {
        var blob = _shadows.Blob;
        var dx = PixelSnap.ToScreen(footX - width * 0.5f, _camera.X);
        var dy = PixelSnap.ToScreen(footY - height * 0.55f, _camera.Y);
        spriteBatch.Draw(
            blob,
            new Rectangle(dx, dy, Math.Max(1, (int)MathF.Round(width)), Math.Max(1, (int)MathF.Round(height))),
            tint);
    }

    private Color ShadowTint()
    {
        var c = Palette.Named(_fx.ShadowColor);
        var a = (byte)Math.Clamp((int)(_fx.EffectiveShadowAlpha * 255f), 0, 255);
        // Premultiplied tint: matches AlphaToTexture white masks under AlphaBlend.
        return new Color(
            (byte)(c.R * a / 255),
            (byte)(c.G * a / 255),
            (byte)(c.B * a / 255),
            a);
    }

    private void DrawFacadeDecor(SpriteBatch spriteBatch, int tx, int ty, int ts)
    {
        if (!_map.TryGetFacadeDecor(tx, ty, out var list) || list.Count == 0)
            return;

        var dx = PixelSnap.ToScreen(tx * ts, _camera.X);
        var dy = PixelSnap.ToScreen(ty * ts, _camera.Y);
        foreach (var decor in list)
        {
            if (!_overlays.TryGet(decor.Id, out var tex))
                continue;
            spriteBatch.Draw(
                tex,
                new Rectangle(dx, dy, tex.Width, tex.Height),
                Color.White);
        }
    }

    private void DrawOverlays(SpriteBatch spriteBatch, int tx, int ty, int ts, int selfId)
    {
        static bool Skip(int id) =>
            BuildingPerspective.IsStructure(id) || id == 6 || IsLegacyPropTile(id);

        var ids = TileEdgeResolver.CollectOverlayIds(
            _overlays.Rules,
            TileColors.KeyForId,
            _map.TileAt,
            _map.Width,
            _map.Height,
            tx,
            ty,
            selfId,
            Skip);

        if (ids.Count == 0)
            return;

        var dx = PixelSnap.ToScreen(tx * ts, _camera.X);
        var dy = PixelSnap.ToScreen(ty * ts, _camera.Y);
        var dest = new Rectangle(dx, dy, ts, ts);
        foreach (var id in ids)
        {
            if (_overlays.TryGet(id, out var tex))
                spriteBatch.Draw(tex, dest, Color.White);
        }
    }

    private void DrawProp(SpriteBatch spriteBatch, MapProp prop, Color? tint = null)
    {
        if (!_props.TryGet(EffectivePropId(prop.PropId), out var def, out var tex))
            return;

        var color = tint ?? Color.White;
        if (tint is null && def.FadeBehind && ActorBehind(prop, def))
            color = Color.White * 0.55f;
        var screenX = PixelSnap.ToScreen(prop.X, _camera.X);
        var screenY = PixelSnap.ToScreen(prop.Y, _camera.Y);
        if (prop.FlipX)
        {
            // Mirror around the anchor: the anchor column stays put.
            spriteBatch.Draw(
                tex,
                new Rectangle(screenX - (def.Width - def.AnchorX), screenY - def.AnchorY, def.Width, def.Height),
                null,
                color,
                0f,
                Vector2.Zero,
                SpriteEffects.FlipHorizontally,
                0f);
            return;
        }

        var rotation = prop.Rotation * MathHelper.PiOver2;
        if (!_isInterior && !OverviewPass && prop.Rotation == 0 && tint is null)
        {
            var swayKind = FoliageSway.Classify(def.Id);
            if (swayKind != FoliageSway.Kind.None)
            {
                var wx = CurrentWeather;
                var sway = FoliageSway.SwayPixels(swayKind, prop.X, prop.Y, wx.WindX, wx.Gust, _weatherAnimTime);
                if (sway != 0)
                {
                    DrawSwayingFoliage(spriteBatch, tex, def, screenX, screenY, color, sway, swayKind);
                    return;
                }
            }
        }

        var origin = new Vector2(def.AnchorX, def.AnchorY);
        spriteBatch.Draw(
            tex,
            new Vector2(screenX, screenY),
            null,
            color,
            rotation,
            origin,
            1f,
            SpriteEffects.None,
            0f);
    }

    /// <summary>
    /// Crisp pixel-art wind sway: trunk/base stays anchored while upper foliage slices shift by 1..2 whole pixels.
    /// </summary>
    private static void DrawSwayingFoliage(
        SpriteBatch spriteBatch,
        Texture2D tex,
        PropDef def,
        int screenX,
        int screenY,
        Color color,
        int sway,
        FoliageSway.Kind kind)
    {
        var left = screenX - def.AnchorX;
        var top = screenY - def.AnchorY;
        var h = def.Height;
        var w = def.Width;

        // Trees keep bottom ~32% trunk planted; shrubs keep bottom ~35% stem planted.
        var baseTop = Math.Clamp((int)(h * (kind == FoliageSway.Kind.Tree ? 0.68f : 0.65f)), 1, h);
        var midTop = Math.Clamp((int)(h * 0.34f), 1, baseTop);
        var midSway = sway > 0 ? Math.Max(0, sway - 1) : sway < 0 ? Math.Min(0, sway + 1) : 0;

        // Top crown slice (full sway).
        spriteBatch.Draw(tex, new Rectangle(left + sway, top, w, midTop), new Rectangle(0, 0, w, midTop), color);
        // Middle foliage slice (half sway for smooth bend).
        if (baseTop > midTop)
            spriteBatch.Draw(tex, new Rectangle(left + midSway, top + midTop, w, baseTop - midTop), new Rectangle(0, midTop, w, baseTop - midTop), color);
        // Root / trunk slice (planted).
        if (h > baseTop)
            spriteBatch.Draw(tex, new Rectangle(left, top + baseTop, w, h - baseTop), new Rectangle(0, baseTop, w, h - baseTop), color);
    }

    /// <summary>Player stands behind (north of the feet line) and inside the sprite's rect.</summary>
    private bool ActorBehind(MapProp prop, PropDef def)
    {
        var footY = _player.Y + Player.BodyHeight;
        if (footY >= prop.Y)
            return false;
        var left = prop.X - def.AnchorX;
        var top = prop.Y - def.AnchorY;
        var px0 = _player.X;
        var px1 = _player.X + Player.BodyWidth;
        var py0 = footY - 22f;
        return px1 > left + 2 && px0 < left + def.Width - 2 && footY > top + 4 && py0 < prop.Y;
    }

    private IEnumerable<MapProp> EnumerateProps()
    {
        foreach (var obj in _map.Objects)
            yield return obj;
        foreach (var carriage in StacksProps())
            yield return carriage;

        if (_decor is null || _furniture is null)
            yield break;

        foreach (var placed in _decor.Placed)
        {
            if (!_furniture.TryGet(placed.FurnitureId, out var def))
                continue;
            DecorLayout.WorldFeet(placed, def, _map.TileSize, out var x, out var y);
            var (view, flip) = def.ViewFor(placed.Rotation);
            yield return new MapProp(view, x, y, def.Solid)
            {
                FlipX = flip,
                Flat = def.Placement == FurniturePlacement.Rug
            };
        }
    }

    private void FollowCamera()
    {
        if (TryFollowArenaKillerCam())
            return;
        if (IsAquariumDefenseActive && _defense.IsPlayerRespawning && _defense.PeterWorldCenter is { } peter)
        {
            _camera.Follow(
                peter.X,
                peter.Y,
                Game1.VirtualWidth,
                Game1.VirtualHeight,
                _map.PixelWidth,
                _map.PixelHeight);
            return;
        }

        _camera.Follow(
            _player.X + Player.BodyWidth / 2f + _combat.CameraOffsetX,
            _player.Y + Player.BodyHeight / 2f + _combat.CameraOffsetY,
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _map.PixelWidth,
            _map.PixelHeight);
    }

    private void TryOpenVendor(MapProp prop, VendorDef vendor)
    {
        if (!IsVendorOpenNow(vendor))
        {
            _vendorMode = false;
            _activeVendor = null;
            _activeVendorProp = null;
            _vendorClosedNotice = VendorClosedMessage(vendor);
            _vendorClosedTimer = 2.5f;
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        _activeVendor = vendor;
        _activeVendorProp = prop;
        _vendorIndex = 0;
        _vendorMode = true;
        _readMode = false;
        _ticketMode = false;
        _slotsMode = false;
        _rouletteMode = false;
        _blackjackMode = false;
        _shopMode = false;
        _fishBuyerMode = false;
        _activeFishDesk = null;
        _decorateMode = false;
        _sfx?.Play(WorldSfx.UiOpen);
    }

    private void CloseVendor()
    {
        if (_vendorMode)
            _sfx?.Play(WorldSfx.UiClose);
        _vendorMode = false;
        _activeVendor = null;
        _activeVendorProp = null;
    }

    private bool IsVendorOpenNow(VendorDef vendor)
    {
        var owner = string.IsNullOrWhiteSpace(vendor.OwnerId) ? null : _npcWorld.Find(vendor.OwnerId);
        return VendorPurchase.IsOpen(vendor, _getHour(), _map.Id, owner);
    }

    private string VendorClosedMessage(VendorDef vendor)
    {
        if (!string.IsNullOrWhiteSpace(vendor.OwnerId))
        {
            var owner = _npcWorld.Find(vendor.OwnerId);
            if (owner is { IsDead: true })
                return "Closed · nobody is running the stall";
        }

        return vendor.HasHours
            ? $"Closed · open {vendor.OpenHour:0}:00–{vendor.CloseHour:0}:00"
            : "Closed right now";
    }

    private void CloseVendorIfNeeded()
    {
        if (!_vendorMode || _activeVendor is null)
            return;

        if (!IsVendorOpenNow(_activeVendor))
        {
            _vendorClosedNotice = VendorClosedMessage(_activeVendor);
            _vendorClosedTimer = 2.5f;
            CloseVendor();
            return;
        }

        if (_activeVendorProp is not null)
        {
            var def = _props.TryGet(_activeVendorProp.PropId, out var d, out _) ? d : null;
            if (!ReadablePropProbe.IsNear(_activeVendorProp, def, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight, 12f, requireReadable: false))
                CloseVendor();
        }
    }

    private void UpdateVendor(in PlayerIntent intent)
    {
        if (_activeVendor is null || _activeVendor.Stock.Count == 0)
        {
            CloseVendor();
            return;
        }

        if (intent.Cancel || intent.DecorRemove || intent.DecorToggle)
            CloseVendor();
    }

    /// <summary>Buy from the open stall (clicked in the HUD).</summary>
    private void BuyFromVendor(string itemId)
    {
        var season = _calendar?.CurrentSeason;
        if (_activeVendor is null || !_activeVendor.TryGetOffer(itemId, season, out var offer))
            return;
        var result = VendorPurchase.TryBuy(_activeVendor, IsVendorOpenNow(_activeVendor), _wallet, _inventory, offer.ItemId, season);
        switch (result)
        {
            case VendorBuyResult.Bought:
                _sfx?.Play(WorldSfx.CoinPickup);
                _events.Publish(new PurchaseEvent(_player.PlayerId, offer.ItemId, offer.Price, PurchaseSource.Stall));
                if (offer.Price >= 20)
                    _events.Publish(new MarketGameEvent("shop_purchase", _map.Id));
                break;
            case VendorBuyResult.NoMoney:
                _sfx?.Play(WorldSfx.UiError);
                _events.Publish(new HudToast($"Need ${offer.Price}", "ui_coin"));
                break;
            case VendorBuyResult.BagFull:
                _sfx?.Play(WorldSfx.UiError);
                _events.Publish(new HudToast("Bag is full", "ui_bag"));
                break;
            case VendorBuyResult.Closed:
                _sfx?.Play(WorldSfx.UiError);
                _vendorClosedNotice = VendorClosedMessage(_activeVendor);
                _vendorClosedTimer = 2.5f;
                CloseVendor();
                break;
        }
    }

    private void DrawStationMarkers(SpriteBatch spriteBatch, Texture2D pixel, int ts)
    {
        if (_stations is null)
            return;

        foreach (var station in _stations.Stations)
        {
            if (!string.Equals(station.MapId, _map.Id, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!_map.InBounds(station.TileX, station.TileY))
                continue;

            var dx = PixelSnap.ToScreen(station.TileX * ts, _camera.X);
            var dy = PixelSnap.ToScreen(station.TileY * ts, _camera.Y);
            var active = ReferenceEquals(station, _nearbyStation) ||
                         (_ticketFrom is not null &&
                          string.Equals(station.Id, _ticketFrom.Id, StringComparison.OrdinalIgnoreCase));
            // The ticket machine prop marks the spot; only highlight it when it matters.
            if (!active)
                continue;
            var color = Palette.Gold;
            spriteBatch.Draw(pixel, new Rectangle(dx, dy, ts, 2), color);
            spriteBatch.Draw(pixel, new Rectangle(dx, dy + ts - 2, ts, 2), color);
            spriteBatch.Draw(pixel, new Rectangle(dx, dy, 2, ts), color);
            spriteBatch.Draw(pixel, new Rectangle(dx + ts - 2, dy, 2, ts), color);
        }
    }

    private void UpdateTicket(in PlayerIntent intent)
    {
        if (_stations is null || _ticketFrom is null)
            return;

        if (intent.DecorRemove || intent.Cancel)
        {
            _ticketMode = false;
            _ticketFrom = null;
            _sfx?.Play(WorldSfx.UiClose);
        }
    }

    /// <summary>Buy a ticket to <paramref name="destId"/> and board (clicked in the HUD).</summary>
    private void BoardTo(string destId)
    {
        if (_stations is null || _ticketFrom is null)
            return;
        var dest = _stations.DestinationsFrom(_ticketFrom.Id, LineOpen, StationOpen).FirstOrDefault(d => d.Id == destId);
        if (dest is null)
            return;
        var line = _stations.LineBetween(_ticketFrom, dest, LineOpen);
        var baseFare = _stations.FareBetween(_ticketFrom, dest);
        var fare = line is not null && FareOverride is not null ? FareOverride(line, baseFare) : baseFare;
        if (!TicketPurchase.TryBuy(_stations, _wallet, _ticketFrom.Id, dest.Id, out _, fare))
        {
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        _sfx?.Play(WorldSfx.CoinPickup);

        var from = _ticketFrom;
        _ticketMode = false;
        _ticketFrom = null;
        _events.Publish(new StartRideRequest(
            from.Id,
            dest.Id,
            dest.MapId,
            dest.SpawnX,
            dest.SpawnY,
            from.NameRu,
            from.NameEn,
            dest.NameRu,
            dest.NameEn,
            _stations.RideSeconds));
    }

    private void PersistDecor()
    {
        RestampDecorCollision();
        BakeMapShadow();
        BakeLights();
        if (_decor is not null && _decorSavePath is not null)
            DecorStore.Save(_decorSavePath, _decor);
    }

    private void RestampDecorCollision()
    {
        if (_decor is null || _baseCollision is null)
            return;
        _decor.StampSolidCollision(_map.Collision, _map.Width, _map.Height, _baseCollision);
        _npcWorld.InvalidateMapNav(_map.Id);
    }

    private bool BaseBlocked(int tx, int ty)
    {
        if (!_map.InBounds(tx, ty))
            return true;
        if (_baseCollision is not null)
            return _baseCollision[ty * _map.Width + tx];
        return _map.IsBlocked(tx, ty);
    }

    /// <summary>
    /// Old prop-as-tile ids; skipped on ground once maps use objects.
    /// Rail (21) and dock (22) are real ground singles — do not skip them.
    /// </summary>
    private static bool IsLegacyPropTile(int id) =>
        id is (>= 16 and <= 20) or 23 or 24 or (>= 28 and <= 32);

    /// <summary>Character frame rows drawn for a sleeper: hair to collar.</summary>
    private const int SleeperHeadRows = 11;
    /// <summary>Bed row where the sleeper's head starts; the blanket (BedRest.BlanketTop) tucks in at the chin.</summary>
    private const int SleeperHeadTop = 8;

    /// <summary>An NPC asleep in a bed: head on the west pillow, the bed's blanket drawn back over the body.</summary>
    private void DrawSleeper(SpriteBatch spriteBatch, Npc npc, BedSpot bed)
    {
        var (bx, by) = BedRest.SpriteTopLeft(bed);
        if (_sprites.TryGetCharacter(npc.SpriteId, out var sheet, out var tex))
        {
            var src = sheet.SourceRect(Facing.South, 0);
            var head = new Rectangle(src.X, src.Y, src.Width, Math.Min(src.Height, SleeperHeadRows));
            var hx = PixelSnap.ToScreen(bx + BedRest.PillowX - src.Width / 2f, _camera.X);
            var hy = PixelSnap.ToScreen(by + SleeperHeadTop, _camera.Y);
            spriteBatch.Draw(tex, new Rectangle(hx, hy, head.Width, head.Height), head, Color.White);
        }

        if (!_props.TryGet(EffectivePropId(BedRest.BedPropId), out var def, out var bedTex))
            return;
        var blanket = new Rectangle(0, BedRest.BlanketTop, def.Width, BedRest.BlanketBottom - BedRest.BlanketTop);
        var dx = PixelSnap.ToScreen(bx, _camera.X);
        var dy = PixelSnap.ToScreen(by + BedRest.BlanketTop, _camera.Y);
        spriteBatch.Draw(bedTex, new Rectangle(dx, dy, blanket.Width, blanket.Height), blanket, Color.White);
    }

    private void DrawBody(
        SpriteBatch spriteBatch,
        string spriteId,
        float worldX,
        float worldY,
        float bodyW,
        float bodyH,
        Facing facing,
        int animFrame,
        Npc? flashNpc = null,
        bool flashPlayer = false,
        int lift = 0,
        Net.RemotePlayer? remote = null,
        MeleeBodyPose? meleePose = null,
        string? meleeActorId = null)
    {
        CharacterDef sheet;
        Texture2D tex;
        Texture2D? damagedSil = null;
        var hasDamaged = false;
        if (flashNpc is { BodyDamage.Version: > 0 })
            hasDamaged = _combat.TryGetDamagedCharacter(flashNpc.Id, spriteId, flashNpc.BodyDamage, out sheet, out tex, out damagedSil);
        else if (flashPlayer && _player.BodyDamage.Version > 0)
            hasDamaged = _combat.TryGetDamagedCharacter("__player", spriteId, _player.BodyDamage, out sheet, out tex, out damagedSil);
        else if (remote is { Damage.Version: > 0 })
            hasDamaged = _combat.TryGetDamagedCharacter(remote.BodyId, spriteId, remote.Damage, out sheet, out tex, out damagedSil);
        else
            (sheet, tex) = (null!, null!);

        var useWinterCoat = !hasDamaged && !_isInterior && flashNpc is not null && CurrentSeason == Season.Winter;
        if (hasDamaged ||
            (useWinterCoat
                ? _sprites.TryGetWinterCharacter(spriteId, out sheet, out tex)
                : _sprites.TryGetCharacter(spriteId, out sheet, out tex)))
        {
            if (meleePose is { Active: true } pose && _meleePainter is not null && meleeActorId is not null)
            {
                Texture2D? sil = damagedSil;
                if (sil is null)
                    _sprites.TryGetCharacterSilhouette(spriteId, out sil);
                _meleePainter.SetCamera(_camera.X, _camera.Y);
                _meleePainter.DrawBody(
                    spriteBatch,
                    tex,
                    sil,
                    sheet,
                    worldX + bodyW * 0.5f,
                    worldY + bodyH,
                    animFrame,
                    in pose,
                    _meleeFx,
                    meleeActorId,
                    showDazeBar: flashNpc is not null || remote is not null);
                return;
            }

            var src = sheet.SourceRect(facing, animFrame);
            var drawX = PixelSnap.ToScreen(worldX + (bodyW - sheet.FrameWidth) / 2f, _camera.X);
            var drawY = PixelSnap.ToScreen(worldY + bodyH - sheet.FrameHeight - lift, _camera.Y);
            var dest = new Rectangle(drawX, drawY, sheet.FrameWidth, sheet.FrameHeight);
            spriteBatch.Draw(tex, dest, src, Color.White);
            if (flashNpc is not null || flashPlayer)
                _combat.DrawBodyFlash(spriteBatch, spriteId, dest, src, flashNpc, damagedSil);
            if (!_isInterior && flashNpc is { IsDead: false, InBed: false, Alerted: false } umbrellaNpc && !IsArenaMatchActive)
            {
                var wx = CurrentWeather;
                if (wx.Rain >= 0.22f)
                    _weatherRenderer?.DrawNpcUmbrella(spriteBatch, umbrellaNpc.Id, worldX, worldY, bodyW, bodyH, _camera.X, _camera.Y, in wx, lift);
            }
            return;
        }

        // Fallback: single static sprite.
        var fallback = _sprites.Get(spriteId);
        var fx = PixelSnap.ToScreen(worldX + (bodyW - fallback.Width) / 2f, _camera.X);
        var fy = PixelSnap.ToScreen(worldY + bodyH - fallback.Height, _camera.Y);
        spriteBatch.Draw(fallback, new Rectangle(fx, fy, fallback.Width, fallback.Height), Color.White);
    }

    private void UpdateHotbar(in PlayerIntent intent)
    {
        var before = _inventory.SelectedHotbar;
        if (intent.WeaponSlot is >= 1 and <= Inventory.HotbarSize)
            _inventory.SelectHotbar(intent.WeaponSlot - 1);
        _inventory.CycleHotbar(intent.HotbarScroll);
        if (_inventory.SelectedHotbar != before && CurrentWeapon() is null)
            _sfx?.Play(WorldSfx.UiMove);
    }

    /// <summary>The gun in the selected hotbar slot, if any.</summary>
    private Weapon? CurrentWeapon()
    {
        if (_inventory.SelectedStack is not { } stack ||
            !_items.TryGet(stack.Id, out var def) ||
            def.WeaponId is null)
            return null;
        return _weapons.TryGetValue(def.WeaponId, out var weapon) ? weapon : null;
    }

    private void UseSelectedItem()
    {
        var wasBleeding = _player.BodyDamage.IsBleeding;
        var hpBefore = _player.Health.Current;
        switch (ItemUse.TryUseSelected(_inventory, _items, _player.Health, out var def, _player.BodyDamage))
        {
            case ItemUseResult.Healed:
                var gained = _player.Health.Current - hpBefore;
                var stoppedBleed = wasBleeding && !_player.BodyDamage.IsBleeding;
                if (def!.StopsBleed)
                {
                    _sfx?.Play(WorldSfx.Bandage);
                    var msg = gained > 0 && stoppedBleed
                        ? $"Bandaged wounds  +{gained} HP · bleeding stopped"
                        : stoppedBleed
                            ? "Stopped the bleeding"
                            : $"Applied {def.NameEn.ToLowerInvariant()}  +{gained} HP";
                    _events.Publish(new HudToast(msg, def.Icon));
                }
                else
                {
                    var isDrink = string.Equals(def.Id, "kvass", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(def.Id, "hot_tea", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(def.Id, "berry_compote", StringComparison.OrdinalIgnoreCase);
                    _sfx?.Play(isDrink ? WorldSfx.Drink : WorldSfx.Eat);
                    var verb = isDrink ? "Drank" : "Ate";
                    _events.Publish(new HudToast($"{verb} the {def.NameEn.ToLowerInvariant()}  +{def.Heal} HP", def.Icon));
                }
                break;
            case ItemUseResult.AlreadyFull:
                _sfx?.Play(WorldSfx.UiError);
                _events.Publish(new HudToast(def!.StopsBleed ? "No wounds to bandage" : "Not hungry right now", def.Icon));
                break;
        }
    }

    private void DropSelected()
    {
        switch (ItemDrop.TryDropFromSlot(_inventory, _items, _inventory.SelectedHotbar, 1, out var one, out var def))
        {
            case ItemDropResult.Dropped:
                DropItem(one);
                break;
            case ItemDropResult.NotDroppable:
                _sfx?.Play(WorldSfx.UiError);
                _events.Publish(new HudToast($"Can't drop {def!.NameEn}", def.Icon));
                break;
        }
    }

    /// <summary>Put a stack on the ground in front of the player (also used by the inventory screen).</summary>
    public void DropItem(ItemStack stack)
    {
        var (fx, fy) = _player.Facing switch
        {
            Facing.North => (0f, -12f),
            Facing.South => (0f, 14f),
            Facing.West => (-14f, 4f),
            _ => (14f, 4f)
        };
        var x = _player.X + Player.BodyWidth / 2f - 3f + fx;
        var y = _player.Y + Player.BodyHeight - 6f + fy;
        _pickups.Add(new WorldPickup(x, y, stack.Id, stack.Count, delay: 1.5f));
        _sfx?.Play(WorldSfx.ItemDrop);
    }

    public void RefreshVisibleNpcs()
    {
        _npcs.Clear();
        foreach (var npc in _npcWorld.OnMap(_map.Id))
        {
            if (StoryNpcPresent is null || StoryNpcPresent(npc.Id))
                _npcs.Add(npc);
        }

        AppendArenaNpcs();
        _overlayNpc = _npcs.FirstOrDefault(n => !n.IsDead && !n.IsBackground);
    }

    /// <summary>
    /// NPC gunfire for this frame (the host's own NPC AI, or replayed from the host on a LAN guest),
    /// plus door sounds from NPCs walking through doors here.
    /// </summary>
    public void AbsorbNpcShots(IReadOnlyList<ShotRequest> shots)
    {
        if (!IsCasinoOpen && !_decorateMode && !_shopMode && !_vendorMode && !_fishBuyerMode && !_slotsMode && !_ticketMode && !_readMode && !_sleep.Active && !_detention.Active)
        {
            foreach (var shot in shots)
            {
                var npc = _npcs.FirstOrDefault(n => string.Equals(n.Id, shot.NpcId, StringComparison.OrdinalIgnoreCase));
                if (npc is not null)
                    _combat.FireNpc(npc, shot);
            }
        }

        // Subtle door SFX when an NPC uses a door nearby on this map
        var doors = _npcWorld.DrainDoorEvents();
        if (_sfx is not null && doors.Count > 0)
        {
            var pcx = _player.X + Player.BodyWidth * 0.5f;
            var pcy = _player.Y + Player.BodyHeight * 0.5f;
            foreach (var d in doors)
            {
                if (!string.Equals(d.FromMapId, _map.Id, StringComparison.OrdinalIgnoreCase))
                    continue;
                var dx = d.DoorX * _map.TileSize + _map.TileSize * 0.5f - pcx;
                var dy = d.DoorY * _map.TileSize + _map.TileSize * 0.5f - pcy;
                var dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist <= 180f)
                {
                    var vol = Math.Clamp(1f - dist / 180f, 0.15f, 0.65f);
                    _sfx.Play(WorldSfx.DoorOpen, vol, pan: PanForWorldX(d.DoorX * _map.TileSize));
                }
            }
        }
    }

    private void TryToggleShop()
    {
        if (_shop is null || _furniture is null)
            return;
        if (!IsShopOpenNow())
        {
            _shopMode = false;
            _shopClosedTimer = 2.5f;
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        _shopMode = !_shopMode;
        _sfx?.Play(_shopMode ? WorldSfx.UiOpen : WorldSfx.UiClose);
    }

    private bool IsShopOpenNow()
    {
        if (_shop is null)
            return false;
        var owner = string.IsNullOrWhiteSpace(_shop.OwnerId) ? null : _npcWorld.Find(_shop.OwnerId);
        return ShopHours.IsOpen(_shop, _getHour(), owner);
    }

    private void CloseShopIfNeeded()
    {
        if (_shopMode && !IsShopOpenNow())
        {
            _shopMode = false;
            _shopClosedTimer = 2.5f;
        }
    }

    /// <summary>
    /// One frame of gunplay. Returns false during hit-stop, when the rest of the frame should be skipped.
    /// </summary>
    private bool StepCombat(in PlayerIntent intent, float dt, Facing? lookOverride = null)
    {
        SyncRemoteBodies();
        if (_combat.Frozen)
        {
            _combat.UpdatePointer(intent);
            _combat.UpdatePresentation(dt, _player);
            return false;
        }

        if ((IsAquariumDefenseActive && _defense.IsPlayerRespawning) || IsEncounterPlayerDown || IsPlayerDowned)
        {
            TickDeath(dt);
            _combat.Equip(null);
            _combat.Simulate(PlayerIntent.None(intent.PlayerId), _player, _npcs, dt);
            HandleCombatEvents();
            _combat.FinishFrame(dt, _player);
            UpdatePickups(dt);
            return true;
        }

        if (HandleArenaPreCombat(intent, dt))
            return true;

        var (look, speed) = _combat.PrepareMove(intent, _player);
        var moveIntent = IsPlayerMeleeLocked ? PlayerIntent.None(intent.PlayerId) : intent;
        var meleeScale = MeleePlayerSpeedScale();
        _player.Update(_map, moveIntent, dt, lookOverride ?? look, speed * meleeScale * CarrySpeedScale() * ArenaMoveSpeedScale());
        PlayFootstep();
        _combat.Simulate(intent, _player, _npcs, dt);
        StepMelee(intent, dt);
        HandleCombatEvents();
        _combat.FinishFrame(dt, _player);
        UpdatePickups(dt);
        CollectPickups(dt);

        NoteDeathForStats();
        if (_player.Health.IsDead && !IsArenaMatchActive)
            RespawnPlayer();
        return true;
    }

    /// <summary>World consequences of gunfire: sensory stimuli, panic, and dropped cash. (Effects are WorldCombat's.)</summary>
    private void HandleCombatEvents()
    {
        var px = _player.X + Player.BodyWidth * 0.5f;
        var py = _player.Y + Player.BodyHeight * 0.5f;
        foreach (var e in _combat.Events)
        {
            if (e.Kind is CombatEventKind.Shot or CombatEventKind.Explosion or CombatEventKind.MeleeSlash
                or CombatEventKind.NpcHit or CombatEventKind.PlayerHit or CombatEventKind.RemotePlayerHit)
                ViolenceCount++;
            OnArenaCombatEvent?.Invoke(e);
            _events.Publish(e);   // game stats count shots, hits and kills (Stats/StatsRecorder)
            QueueNetEvent(e);
            NoteBodyHit(in e);
            FlinchFrom(in e);
            if (e is { Kind: CombatEventKind.NpcKilled, FromPlayer: true, Remote: false, PostMortem: false, Npc: { } victim })
                _events.Publish(new NpcKilledEvent(_player.PlayerId, victim.Id, e.WeaponId, victim.IsArenaBot, victim.IsPolice));
            if (_netGuest)
                continue;   // a LAN guest's NPCs and police belong to the host: no local stimuli, crime or loot
            ReportCombatCrime(in e, px, py);
            switch (e.Kind)
            {
                case CombatEventKind.Explosion when e.FromPlayer:
                {
                    _npcWorld.PushStimulus(new WorldStimulus(
                        WorldStimulusKind.Gunshot,
                        _map.Id,
                        e.X,
                        e.Y,
                        Radius: MathF.Max(_combat.Config.AlertRadius * 1.9f, e.Radius * 5f),
                        SourcePlayerId: _player.PlayerId));
                    break;
                }
                case CombatEventKind.Shot when e.FromPlayer:
                {
                    var loudnessScale = _weapons.TryGetValue(e.WeaponId, out var w) ? w.LoudnessScale : 1f;
                    var loudness = _combat.Config.AlertRadius * loudnessScale;
                    _npcWorld.PushStimulus(new WorldStimulus(
                        WorldStimulusKind.Gunshot,
                        _map.Id,
                        px,
                        py,
                        loudness,
                        SourcePlayerId: _player.PlayerId,
                        DirX: e.DirX,
                        DirY: e.DirY));
                    if (!IsArenaMatchActive)
                        _events.Publish(new MarketGameEvent("shootout", _map.Id));
                    break;
                }
                case CombatEventKind.SoftTargetHit when !e.Remote:
                    CritterShot(e.TargetId, e.DirX, e.DirY);
                    break;
                case CombatEventKind.WallImpact when e.FromPlayer:
                {
                    _npcWorld.PushStimulus(new WorldStimulus(
                        WorldStimulusKind.BulletNearMiss,
                        _map.Id,
                        e.X,
                        e.Y,
                        Radius: 72f,
                        SourcePlayerId: _player.PlayerId,
                        DirX: e.DirX,
                        DirY: e.DirY));
                    break;
                }
                case CombatEventKind.NpcHit:
                case CombatEventKind.NpcKilled:
                {
                    if (e.PostMortem || (e.Remote && e.Damage <= 0))
                        break;   // a post-mortem gore hit or replayed LAN bullet; never double-report crime/loot
                    var npc = e.Npc!;
                    var cx = npc.X + Npc.BodyWidth / 2f;
                    var cy = npc.Y + Npc.BodyHeight / 2f;
                    if (e.Kind == CombatEventKind.NpcHit && e.FromPlayer && npc.IsMissionEnemy)
                    {
                        _defense.NotifyEnemyHitByPlayer(npc.Id);
                        _encounterRun?.NotifyHit(npc.Id);
                    }
                    // An NPC's thrown chair is no player's doing: nobody gets the blame for it.
                    if (!npc.IsMissionEnemy && !npc.IsMissionAlly && e.OwnerNpcId is null)
                    {
                        var attacker = e.Remote ? e.OwnerPlayerId : _player.PlayerId;
                        var (ax, ay) = e.Remote ? RemoteCenter(e.OwnerPlayerId, px, py) : (px, py);
                        _npcWorld.NotifyDirectHit(npc.Id, attacker, ax, ay, _map.Id);
                        _npcWorld.PushStimulus(new WorldStimulus(
                            e.Kind == CombatEventKind.NpcKilled ? WorldStimulusKind.NpcKilled : WorldStimulusKind.NpcDamaged,
                            _map.Id,
                            cx,
                            cy,
                            Radius: 135f,
                            SourcePlayerId: attacker,
                            SourceNpcId: npc.Id));
                    }
                    if (e.Kind == CombatEventKind.NpcKilled)
                    {
                        if (!npc.IsMissionEnemy && !npc.IsMissionAlly)
                            SprayCoins(cx, npc.Y + Npc.BodyHeight - 2f, e.DirX, e.DirY);
                        if (!IsArenaMatchActive && !npc.IsArenaBot)
                        {
                            _events.Publish(new MarketGameEvent("npc_killed", _map.Id, npc.Id));
                            CheckBusinessClearedForMarket();
                        }
                    }
                    break;
                }
            }
        }
    }

    private void CheckBusinessClearedForMarket()
    {
        if (!_map.Id.StartsWith("interior_", StringComparison.OrdinalIgnoreCase))
            return;

        _businessKillsThisVisit++;
        var civilians = _npcs.Where(n => !n.IsPolice && !n.IsArenaBot).ToList();
        var anyAlive = civilians.Any(n => !n.IsDead);
        if (_businessKillsThisVisit >= 3 || (civilians.Count > 0 && !anyAlive))
            _events.Publish(new MarketGameEvent("business_cleared", _map.Id));
    }

    private void SprayCoins(float x, float y, float dirX, float dirY)
    {
        foreach (var amount in _combat.Config.DeathCoins)
        {
            var a = MathF.Atan2(dirY, dirX) + ((float)_dropRng.NextDouble() * 2f - 1f) * 1.4f;
            var speed = 20f + (float)_dropRng.NextDouble() * 35f;
            _pickups.Add(new WorldPickup(x - 2f, y - 2f, "coin")
            {
                IsCash = true,
                Amount = amount,
                Vx = MathF.Cos(a) * speed,
                Vy = MathF.Sin(a) * speed,
                Z = 8f,
                Vz = 70f + (float)_dropRng.NextDouble() * 40f
            });
        }
    }

    /// <summary>Pickups arc, bounce and settle; landed cash drifts toward a nearby player.</summary>
    private void UpdatePickups(float dt)
    {
        const float gravity = 330f;
        const float magnetRadius = 30f;
        var pcx = _player.X + Player.BodyWidth / 2f;
        var pcy = _player.Y + Player.BodyHeight / 2f;
        foreach (var p in _pickups)
        {
            if (!p.Alive)
                continue;
            p.Age += dt;
            if (!p.Landed)
            {
                p.Vz -= gravity * dt;
                p.Z += p.Vz * dt;
                if (p.Z <= 0f)
                {
                    p.Z = 0f;
                    if (p.Vz < -45f)
                    {
                        if (p.IsCash)
                            _sfx?.Play(WorldSfx.CoinBounce, 0.7f, pan: PanForWorldX(p.X));
                        p.Vz = -p.Vz * 0.42f;
                        p.Vx *= 0.55f;
                        p.Vy *= 0.55f;
                    }
                    else
                    {
                        p.Vz = 0f;
                    }
                }
            }
            else
            {
                var dx = pcx - (p.X + 2f);
                var dy = pcy - (p.Y + 2f);
                var d = MathF.Sqrt(dx * dx + dy * dy);
                if (p.IsCash && p.Age > 0.4f && d < magnetRadius && d > 0.1f)
                {
                    var pull = 500f * (1f - d / magnetRadius) + 120f;
                    p.Vx += dx / d * pull * dt;
                    p.Vy += dy / d * pull * dt;
                }
                else
                {
                    var friction = MathF.Exp(-9f * dt);
                    p.Vx *= friction;
                    p.Vy *= friction;
                }
            }

            var x = p.X;
            var y = p.Y;
            Collision.Move(_map, ref x, ref y, 4f, 4f, p.Vx * dt, p.Vy * dt);
            p.X = x;
            p.Y = y;
        }
    }

    private void DrawCoin(SpriteBatch spriteBatch, Texture2D pixel, WorldPickup pickup)
    {
        var x = PixelSnap.ToScreen(pickup.X, _camera.X);
        var y = PixelSnap.ToScreen(pickup.Y - pickup.Z - (pickup.Landed ? MathF.Max(0f, MathF.Sin(pickup.Age * 4f)) : 0f), _camera.Y);
        // Spinning coin: 4 → 2 → 1 → 2 px wide.
        var phase = (int)(pickup.Age * 10f) % 4;
        var w = phase switch { 0 => 4, 1 => 2, 2 => 1, _ => 2 };
        var cx = x + (4 - w) / 2;
        spriteBatch.Draw(pixel, new Rectangle(cx, y, w, 4), Palette.Gold);
        if (w > 1)
            spriteBatch.Draw(pixel, new Rectangle(cx + w - 1, y + 1, 1, 3), Palette.Named("golddark"));
        if (w == 4)
            spriteBatch.Draw(pixel, new Rectangle(cx + 1, y + 1, 1, 1), Palette.White);
    }

    private void CollectPickups(float dt)
    {
        _bobTime += dt;
        for (var i = _pickups.Count - 1; i >= 0; i--)
        {
            var pickup = _pickups[i];
            pickup.Delay = Math.Max(0f, pickup.Delay - dt);
            if (!pickup.Alive)
            {
                _pickups.RemoveAt(i);
                continue;
            }

            if (pickup.Delay > 0f || !pickup.Landed || !OverlapsPlayer(pickup))
                continue;

            if (pickup.IsCash)
            {
                var cash = pickup.Amount * pickup.Count;
                _wallet.Add(cash);
                _sfx?.Play(WorldSfx.CoinPickup);
                _events.Publish(new HudToast($"+${cash}", "ui_coin"));
                pickup.Count = 0;
            }
            else
            {
                var before = pickup.Count;
                pickup.Count = _inventory.Give(pickup.ItemId, pickup.Count);
                if (pickup.Count < before)
                    _sfx?.Play(WorldSfx.ItemPickup);
            }

            if (pickup.Count > 0)
                continue;
            pickup.Alive = false;
            _pickups.RemoveAt(i);
            _player.Anim.Reach();
        }
    }

    private bool OverlapsPlayer(WorldPickup pickup)
    {
        var px = pickup.X;
        var py = pickup.Y;
        return px < _player.X + Player.BodyWidth &&
               px + 6 > _player.X &&
               py < _player.Y + Player.BodyHeight &&
               py + 6 > _player.Y;
    }

    private void RespawnPlayer()
    {
        if (IsAquariumDefenseActive)
        {
            if (!_defense.IsPlayerRespawning)
            {
                _defense.StartPlayerRespawn();
                _combat.Equip(null);
                _footsteps.Reset();
                _events.Publish(new HudToast($"Downed! Respawning in {(int)OpenSandbox2D.Aquarium.AquariumDefense.PlayerRespawnCooldownSeconds}s...", "ui_badge"));
            }
            return;
        }

        if (_encounterRun is { Active: true } run)
        {
            if (!run.IsPlayerDown)
            {
                run.StartPlayerRespawn();
                _combat.Equip(null);
                _footsteps.Reset();
                _events.Publish(new HudToast("Down! Getting back up...", "ui_badge"));
            }

            return;
        }

        if (IsPlayerDowned)
            return;
        // the body stays where it fell for a few seconds; the police lose interest in a corpse right away
        OnPlayerDeathPolicePenalty();
        _deathTimer = RespawnSeconds;
        _combat.Equip(null);
        _footsteps.Reset();
    }

    private void PlayFootstep()
    {
        if (_sfx is null)
            return;

        var tile = PlayerTile;
        string? key = _map.InBounds(tile.X, tile.Y) ? TileColors.KeyForId(_map.TileAt(tile.X, tile.Y)) : null;
        var step = _footsteps.Update(_player.IsMoving, _player.AnimFrame, key, IsStandingOnRug(tile.X, tile.Y));
        if (step is { } s)
        {
            var vol = _player.IsSprinting ? MathF.Min(1f, s.Volume * 1.15f) : s.Volume;
            var pitch = _player.IsSprinting ? s.Pitch + 0.05f : s.Pitch;
            _sfx.Play(s.SfxId, vol, pitch: pitch);
        }
    }

    private bool IsStandingOnRug(int tx, int ty)
    {
        if (_decor is null || _furniture is null)
            return false;
        foreach (var placed in _decor.Placed)
        {
            if (!_furniture.TryGet(placed.FurnitureId, out var def) || def.Placement != FurniturePlacement.Rug)
                continue;
            def.Footprint(placed.Rotation, out var w, out var h);
            if (tx >= placed.TileX && tx < placed.TileX + w && ty >= placed.TileY && ty < placed.TileY + h)
                return true;
        }

        return false;
    }

    private float PanForWorldX(float worldX)
    {
        var center = _camera.X + Game1.VirtualWidth / 2f;
        return Math.Clamp((worldX - center) / (Game1.VirtualWidth * 0.5f), -0.85f, 0.85f);
    }

    /// <summary>Tracers, muzzle flashes and sparks: drawn after the lightmap so they glow.</summary>
    public void DrawGlow(SpriteBatch spriteBatch, bool includeHurtVignette = true)
    {
        if (IsCasinoOpen)
            return;
        Func<float, float, bool>? flPoint = IsArenaFlashlightActive ? IsFlashlightPointVisible : null;
        _combat.DrawGlow(
            spriteBatch,
            PixelSnap.SnapCamera(_camera.X),
            PixelSnap.SnapCamera(_camera.Y),
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _player,
            includeHurtVignette,
            flPoint);
        _fishing.DrawOverlay(spriteBatch, _player, _camera.X, _camera.Y);
        DrawThrowOverlays(spriteBatch);
        DrawCutsceneGlow(spriteBatch);
        DrawPoliceGlow(spriteBatch);
        if (!OverviewPass)
        {
            var wx = CurrentWeather;
            _weatherRenderer?.DrawPostLight(spriteBatch, _sprites.WhitePixel, Game1.VirtualWidth, Game1.VirtualHeight, _camera.Y, in wx, _fx.Daylight);
        }
        if (IsAquariumDefenseActive && _defense.IsPlayerRespawning)
        {
            spriteBatch.Draw(
                _sprites.WhitePixel,
                new Rectangle(0, 0, Game1.VirtualWidth, Game1.VirtualHeight),
                Palette.Named("oxblood") * 0.28f);
        }
    }

    public void DrawHurtVignette(SpriteBatch spriteBatch)
    {
        if (!IsCasinoOpen)
            _combat.DrawHurtVignette(spriteBatch, Game1.VirtualWidth, Game1.VirtualHeight);
    }

    /// <summary>Crosshair reticle drawn above the HUD during free-roam so it functions as the pointer.</summary>
    public void DrawCrosshair(SpriteBatch spriteBatch)
    {
        _combat.CrosshairVisible = ShowCrosshair;
        if (ShowCrosshair)
            _combat.DrawCrosshair(spriteBatch, _player);
    }

    /// <summary>Fade-to-black overlay while sleeping in a bed.</summary>
    public void DrawSleepFade(SpriteBatch spriteBatch)
    {
        var alpha = _sleep.Alpha;
        if (alpha <= 0.001f)
            return;
        spriteBatch.Draw(
            _sprites.WhitePixel,
            new Rectangle(0, 0, Game1.VirtualWidth, Game1.VirtualHeight),
            Palette.Black * alpha);
    }

    /// <summary>True when a clickable world UI/modal is open and the OS mouse cursor should be shown.</summary>
    public bool HasClickableUi =>
        IsCasinoOpen || _decorateMode || _shopMode || _vendorMode || _fishBuyerMode || _slotsMode || _ticketMode || _readMode;

    /// <summary>The in-world reticle replaces the OS cursor during normal play.</summary>
    public bool ShowCrosshair =>
        !HasClickableUi && !IsCutsceneActive && !_sleep.Active && !_detention.Active && !_fishing.Active && !CrosshairSuppressed &&
        !(IsAquariumDefenseActive && _defense.IsPlayerRespawning);

    /// <summary>Harness: stand on the map's fishing spot and play up to a phase.</summary>
    public bool DebugStageFishing(string phase)
    {
        var ok = _fishing.DebugStage(phase, _player, _map);
        FollowCamera();
        return ok;
    }

    /// <summary>Set by the host while dialogue, the bag or the console is up.</summary>
    public bool CrosshairSuppressed { get; set; }

    /// <summary>Muzzle flashes, glowing rounds, police siren lights, and cutscene train lights for the lightmap.</summary>
    public IReadOnlyList<LightDef> DynamicLights
    {
        get
        {
            var combat = _combat.CollectLights();
            var cut = CollectCutsceneLights();
            var merged = new List<LightDef>(combat.Count + cut.Count + 4);
            merged.AddRange(combat);
            merged.AddRange(cut);
            CollectPoliceLights(merged);
            return merged;
        }
    }

    /// <summary>
    /// Harness: put the player at a point, hold the trigger with <paramref name="weaponId"/> at the
    /// nearest NPC (or ahead), and stop on a frame with a fresh muzzle flash.
    /// </summary>
    public bool DebugStageCombat(string weaponId, float seconds, float centerX, float centerY, IReadOnlyDictionary<string, Weapon> weapons)
    {
        if (!weapons.TryGetValue(weaponId, out var weapon))
            return false;
        _player.SetPosition(centerX - Player.BodyWidth / 2f, centerY - Player.BodyHeight / 2f);
        _combat.Equip(weapon);

        var target = _npcs
            .Where(n => !n.IsDead)
            .OrderBy(n => MathF.Abs(n.X - centerX) + MathF.Abs(n.Y - centerY))
            .FirstOrDefault();
        var aimX = target is null ? centerX + 90f : target.X + Npc.BodyWidth / 2f;
        var aimY = target is null ? centerY - 10f : target.Y + Npc.BodyHeight - 10f;

        const float dt = 1f / 60f;
        var frames = (int)(seconds / dt);
        for (var i = 0; i < frames + 240; i++)
        {
            _camera.CenterOn(centerX + _combat.CameraOffsetX, centerY + _combat.CameraOffsetY,
                Game1.VirtualWidth, Game1.VirtualHeight, _map.PixelWidth, _map.PixelHeight);
            var camX = PixelSnap.SnapCamera(_camera.X);
            var camY = PixelSnap.SnapCamera(_camera.Y);
            // Tap semi-autos (press 4 frames, release 4); hold automatics.
            var trigger = weapon.Automatic || i % 8 < 4;
            var intent = new PlayerIntent(_player.PlayerId, 0, 0, false, aimX, aimY, fire: trigger,
                pointerX: aimX - camX, pointerY: aimY - camY, pointerActive: true);
            var fresh = StepCombat(intent, dt) && _combat.Fx.Flashes.Any(f => f.Life > f.MaxLife * 0.6f);
            if (i >= frames && fresh)
                break;
        }

        return true;
    }
}
