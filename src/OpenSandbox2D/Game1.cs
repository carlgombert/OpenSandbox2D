using OpenSandbox2D.Arena;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Casino;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Debug;
using OpenSandbox2D.Decor;
using OpenSandbox2D.Dialogue;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Fishing;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Factory;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;
using OpenSandbox2D.Throwing;
using OpenSandbox2D.Travel;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace OpenSandbox2D;

public partial class Game1 : Game
{
    public const int VirtualWidth = 480;
    public const int VirtualHeight = 270;

    private readonly GraphicsDeviceManager _graphics;
    private readonly HarnessArgs _harness;
    private static readonly BlendState MultiplyBlend = new()
    {
        ColorSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.SourceColor,
        ColorBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add
    };

    private SpriteBatch _spriteBatch = null!;
    private RenderTarget2D _sceneTarget = null!;
    private RenderTarget2D _lightTarget = null!;
    private RenderTarget2D _emissiveTarget = null!;
    private FlashlightRenderer _flashlightRenderer = null!;
    private readonly List<(float X, float Y, float AimAngle)> _hunterBeamScratch = new(16);

    private readonly SceneManager _scenes = new();
    private readonly EventBus _events = new();
    private readonly Input _input = new();
    private readonly TimeScale _timeScale = new();
    private readonly WorldClock _clock = new();
    private Inventory _inventory = null!;
    private readonly Wallet _wallet = new(250);
    private readonly DialogueRunner _dialogue = new();
    private readonly CutsceneRunner _cutscene = new();
    private CutsceneCatalog _cutscenes = new();
    private CutsceneOverlay _cutsceneOverlay = null!;

    private SpriteFactory _sprites = null!;
    private TileAtlas _tiles = null!;
    private OverlayAtlas _overlays = null!;
    private PropAtlas _props = null!;
    private GroundRenderer? _ground;
    private DecalAtlas _decals = null!;
    private ShadowResources _shadows = null!;
    private LightTextureCache _lightTextures = null!;
    private TimeOfDayLighting _todLighting = null!;
    private PixelFont _pixelFont = null!;
    private GameFont _gameFont = null!;
    private DialogueUi _dialogueUi = null!;
    private GameHud _gameHud = null!;
    private WardrobeFlow _wardrobe = null!;
    private LookShopCatalog _lookShops = null!;
    private UiPainter _uiPainter = null!;
    private HudState? _hudState;
    private Point _lastMouse;
    private PlayerDialogueContext _dialogueContext = null!;
    private DebugOverlay _overlay = null!;
    private DebugConsole _console = null!;
    private ScreenshotService _screenshots = null!;
    private GameLog _log = null!;
    private RenderFxConfig _renderFx = null!;
    private LightingSample _lightingSample;
    private float _lightAnimTime;
    private IReadOnlyList<Npc> _npcs = Array.Empty<Npc>();
    private NpcWorld _npcWorld = null!;
    private SocialCatalog _social = SocialCatalog.Empty;
    private readonly NpcDebugDrawer _npcDebug = new();
    private string? _talkingNpcId;
    private float _prevPlayerX;
    private float _prevPlayerY;
    private string _prevPlayerMap = "";
    private readonly PlayerObservation[] _playerObsBuf = new PlayerObservation[1];
    private readonly Dictionary<string, TileMap> _mapCache = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string, Weapon> _weapons = new Dictionary<string, Weapon>();
    private CombatConfig _combatConfig = new();
    private OpenSandbox2D.Combat.Melee.MeleeConfig _meleeConfig = new();
    private SfxBank? _sfx;
    private AmbientMixer? _ambient;
    private MusicPlayer? _music;
    private FurnitureCatalog _furniture = null!;
    private ShopCatalog _shops = null!;
    private VendorCatalog _vendors = null!;
    private CasinoConfig _casino = null!;
    /// <summary>Pressworks sorting-line job; lives for the session so shift count and best plan carry over.</summary>
    private FactoryJob _factory = null!;
    private OpenSandbox2D.Aquarium.AquariumCatalog? _aquarium;
    private ItemCatalog _items = null!;
    private FishingCatalog _fishing = null!;
    private StationCatalog _stations = null!;
    private ThrowableCatalog _throwables = ThrowableCatalog.Empty;
    private string _repoRoot = "";
    private string _mapsDir = "";
    private string _dialogueDir = "";
    private string _dataDir = "";
    private string _savesDir = "";
    private bool _harnessCapturePending;

    public int HarnessExitCode { get; private set; }

    public Game1() : this(new HarnessArgs())
    {
    }

    public Game1(HarnessArgs harness)
    {
        _harness = harness;
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "Kafkaesque Adventures in Transnistria and the Greater Eastern Europe";
        Window.AllowUserResizing = true;

        var scale = harness.RunMode == HarnessArgs.Mode.Interactive
            ? 3
            : Math.Max(1, harness.Scale);
        _graphics.PreferredBackBufferWidth = VirtualWidth * scale;
        _graphics.PreferredBackBufferHeight = VirtualHeight * scale;

        if (harness.RunMode != HarnessArgs.Mode.Interactive)
        {
            IsMouseVisible = false;
            Window.AllowUserResizing = false;
        }
    }

    protected override void Initialize()
    {
        base.Initialize();
        Window.TextInput += OnTextInput;
        Activated += (_, _) => SyncCursorVisibility(forceSdl: true);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        // PreserveContents: lighting switches RTs; without this the world RT is discarded on DesktopGL.
        _sceneTarget = new RenderTarget2D(
            GraphicsDevice,
            VirtualWidth,
            VirtualHeight,
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.PreserveContents);
        _lightTarget = new RenderTarget2D(
            GraphicsDevice,
            VirtualWidth,
            VirtualHeight,
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.PreserveContents);
        _emissiveTarget = new RenderTarget2D(GraphicsDevice, VirtualWidth, VirtualHeight);
        _flashlightRenderer = new FlashlightRenderer(GraphicsDevice, VirtualWidth, VirtualHeight);

        var paths = GamePaths.Resolve();
        _repoRoot = paths.ContentRoot;
        _mapsDir = Path.Combine(_repoRoot, "content", "maps");
        _dialogueDir = Path.Combine(_repoRoot, "content", "dialogue");
        _dataDir = Path.Combine(_repoRoot, "content", "data");
        _savesDir = Path.Combine(paths.UserRoot, "saves");
        Directory.CreateDirectory(_savesDir);
        var logPath = Path.Combine(paths.UserRoot, "logs", "game.log");
        var shotDir = Path.Combine(paths.UserRoot, "screenshots");
        _arenaRecordings = new ArenaRecordingStore(Path.Combine(paths.UserRoot, "recordings", "arena"));
        // Battle Royale matches go to their own folder, so the neural bots' training data never takes them in.
        _royaleRecordings = new ArenaRecordingStore(Path.Combine(paths.UserRoot, "recordings", "arena_royale"));
        _log = new GameLog(logPath);
        _log.Info(paths.Packaged ? $"Game starting (content {paths.ContentRoot}, user data {paths.UserRoot})" : "Game starting");

        Palette.Load(Path.Combine(_dataDir, "palette.json"));
        TileColors.Load(Path.Combine(_dataDir, "tile_kinds.json"));
        _todLighting = TimeOfDayLighting.LoadFromFile(Path.Combine(_dataDir, "lighting.json"));
        _clock.Configure(hoursPerRealSecond: 0.02f);
        LoadSeasons();
        LoadWeather();
        _renderFx = RenderFxConfig.LoadFromFile(Path.Combine(_dataDir, "render_fx.json"));
        foreach (var (name, enabled) in _harness.FxOverrides)
            _renderFx.ApplyOverride(name, enabled);
        if (_harness.Hour is { } hour)
            _clock.SetHour(hour);
        if (_harness.Daylight is { } daylight)
            _clock.SetDaylightOverride(daylight);
        SyncLightingFromClock();
        _log.Info($"Palette colors: {Palette.Names.Count}; tile kinds: {TileColors.Kinds.Count}");
        _log.Info(
            $"Render FX variants={_renderFx.Variants} decals={_renderFx.Decals} tint={_renderFx.TintNoise} " +
            $"shadows={_renderFx.Shadows} lights={_renderFx.Lights} hour={_clock.Hour:0.#} daylight={_renderFx.Daylight:0.##}");

        _sprites = new SpriteFactory(GraphicsDevice);
        _sprites.LoadDirectory(Path.Combine(_repoRoot, "content", "sprites"), "*.character.json");
        _sprites.LoadDirectory(Path.Combine(_repoRoot, "content", "sprites"), "*.sprite.json");
        _sprites.LoadDirectory(Path.Combine(_repoRoot, "content", "portraits"), "*.portrait.json");
        _sprites.LoadDirectory(Path.Combine(_repoRoot, "content", "icons"), "*.sprite.json");
        var tileCatalog = TileCatalog.LoadFromDirectory(Path.Combine(_repoRoot, "content", "tiles"));
        _tiles = new TileAtlas(GraphicsDevice, tileCatalog);
        _overlays = OverlayAtlas.Load(
            GraphicsDevice,
            _dataDir,
            Path.Combine(_repoRoot, "content", "tiles", "overlays"));
        _props = PropAtlas.LoadFromDirectory(GraphicsDevice, Path.Combine(_repoRoot, "content", "props"));
        _decals = DecalAtlas.LoadFromDirectory(GraphicsDevice, Path.Combine(_repoRoot, "content", "decals"));
        var groundPath = Path.Combine(_dataDir, "ground.json");
        if (File.Exists(groundPath))
            _ground = new GroundRenderer(GraphicsDevice, GroundConfig.LoadFromFile(groundPath), tileCatalog, _sprites);
        _shadows = new ShadowResources(GraphicsDevice);
        _lightTextures = new LightTextureCache(GraphicsDevice);
        LoadBackdrops();
        SyncSeasonStage(force: true);
        _log.Info($"Tiles: {tileCatalog.Defs.Count} defs, {tileCatalog.Autotiles.Count} autotile sets");
        _log.Info($"Overlays: {_overlays.Rules.Rules.Count} rules; props: {_props.Defs.Count}; decals: {_decals.Defs.Count}");
        _log.Info("Sprites and portraits loaded");
        _pixelFont = new PixelFont(_sprites.WhitePixel);
        var fontPath = Path.Combine(_repoRoot, "content", "fonts", "NotoSans-Regular.ttf");
        _gameFont = new GameFont(GraphicsDevice, fontPath);
        _uiPainter = new UiPainter(_sprites);
        _dialogueUi = new DialogueUi(_gameFont, _uiPainter);
        _items = ItemCatalog.LoadFromFile(Path.Combine(_dataDir, "items.json"));
        _inventory = new Inventory(id => _items.GetOrFallback(id).MaxStack);
        StarterKit.GiveTo(_inventory, StarterKit.LoadFromFile(Path.Combine(_dataDir, "starter_kit.json")));
        _dialogueContext = new PlayerDialogueContext(_inventory, _wallet, () => _scenes.Current is WorldScene w ? w.Map.Id : "");
        _dialogueContext.SetStat("intimidation", 0);

        _npcs = NpcCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "npcs.json"));
        _social = SocialCatalog.LoadFromFile(Path.Combine(_dataDir, "npc_social.json"));
        _weapons = WeaponCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "weapons.json"));
        _combatConfig = CombatConfig.LoadFromFile(Path.Combine(_dataDir, "combat.json"));
        _meleeConfig = OpenSandbox2D.Combat.Melee.MeleeConfig.LoadFromFile(Path.Combine(_dataDir, "melee.json"));
        _fishing = FishingCatalog.LoadFromFile(Path.Combine(_dataDir, "fishing.json"));
        _throwables = ThrowableCatalog.LoadFromFile(Path.Combine(_dataDir, "throwables.json"));
        _log.Info($"Throwables: {_throwables.All.Count} kinds");
        if (_harness.RunMode == HarnessArgs.Mode.Interactive)
        {
            _sfx = SfxBank.TryCreate(SfxRecipe.LoadFromFile(Path.Combine(_dataDir, "sfx.json")), _log.Error);
            _log.Info(_sfx is null ? "Audio: off" : $"Audio: {_sfx.Count} synthesized sounds");
            _ambient = AmbientMixer.TryCreate(
                AmbientRecipe.LoadFromFile(Path.Combine(_dataDir, "ambient.json")),
                _log.Error,
                Path.Combine(_repoRoot, "content"));
            if (_ambient is not null)
                _log.Info($"Ambient: {_ambient.Count} beds");
            _music = new MusicPlayer(MusicCatalog.LoadFromFile(Path.Combine(_dataDir, "music.json")), Path.Combine(_repoRoot, "content"), _log.Info);
            LoadSoundtrack();
        }
        _furniture = FurnitureCatalog.LoadFromFile(Path.Combine(_dataDir, "furniture.json"));
        _items.AddFurniture(_furniture);
        _shops = ShopCatalog.LoadFromFile(Path.Combine(_dataDir, "shops.json"));
        _vendors = VendorCatalog.LoadFromFile(Path.Combine(_dataDir, "vendors.json"));
        _vendors.Validate(_items);
        _casino = CasinoConfig.LoadFromFile(Path.Combine(_dataDir, "casino.json"));
        _factory = new FactoryJob(FactoryConfig.LoadFromFile(Path.Combine(_dataDir, "factory.json")));
        var aquariumPath = Path.Combine(_dataDir, "aquarium.json");
        _aquarium = File.Exists(aquariumPath) ? OpenSandbox2D.Aquarium.AquariumCatalog.LoadFromFile(aquariumPath) : null;
        _stations = StationCatalog.LoadFromFile(Path.Combine(_dataDir, "stations.json"));
        _npcWorld = new NpcWorld(_npcs, LookupMap, _stations, _social);
        _cutscenes = CutsceneCatalog.LoadFromDirectory(Path.Combine(_repoRoot, "content", "cutscenes"));
        _cutsceneOverlay = new CutsceneOverlay(_sprites, _uiPainter, _gameFont);
        _cutscene.IsNpcDead = id => _npcs.Any(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase) && n.IsDead);
        _cutscene.GetPlayerTile = () => _scenes.Current is WorldScene w ? w.GetPlayerTilePosition() : (0f, 0f);
        _cutscene.GetNpcTile = id => _scenes.Current is WorldScene w ? w.GetNpcTilePosition(id) : null;
        _cutscene.GetCurrentMapId = () => _scenes.Current is WorldScene w ? w.Map.Id : "";
        _cutscene.FindPath = (mapId, sx, sy, gx, gy, allowBlocked) =>
            _npcWorld.FindCutscenePath(mapId, sx, sy, gx, gy, allowBlocked);
        _log.Info($"Cutscenes: {_cutscenes.Count}");
        LoadStory();
        LoadPolice();
        LoadMarket();
        LoadBusiness();
        LoadMenus();
        var locations = LocationNames.LoadFromFile(Path.Combine(_dataDir, "locations.json"));
        var looks = LookCatalog.LoadFromFile(Path.Combine(_dataDir, "player_looks.json"));
        _gameHud = new GameHud(_uiPainter, _gameFont, _inventory, _items, locations, _props, looks, _sfx);
        var lookComposer = new PlayerLookComposer(_sprites, looks);
        InitMilitia();
        _wardrobe = new WardrobeFlow(_gameHud, lookComposer, looks, _wallet, 0, _log.Error);
        _wardrobe.LookChanged += OnWardrobeLookChanged;
        _wardrobe.LookChanged += _ => RememberLook();
        _wardrobe.LookChanged += _ => BroadcastLocalLook();
        _wardrobe.LookChanged += _ =>
        {
            if (_scenes.Current is WorldScene w && (w.Map.Id == "interior_barber" || w.Map.Id == "interior_clothes"))
                _events.Publish(new MarketGameEvent("shop_purchase", w.Map.Id));
        };
        _wardrobe.Created += OnCharacterCreated;
        _wardrobe.SetLook(LegacyLook());     // the last character played, until a save is loaded
        _lookShops = LookShopCatalog.LoadFromFile(Path.Combine(_dataDir, "look_shops.json"));
        if (!_weapons.ContainsKey("pistol") || !_weapons.ContainsKey("shotgun") || !_weapons.ContainsKey("rifle"))
            throw new InvalidDataException("weapons.json must define pistol, shotgun, and rifle.");

        _npcWorld.TickAll(_clock.Hour, 0f, null, null, null);

        _overlay = new DebugOverlay(_pixelFont, _scenes, id => _npcWorld.GetAgent(id), () => _npcDebug.InspectedNpcId, FormatWantedDebugLine, FormatWeatherDebugLine);
        _console = new DebugConsole(
            _pixelFont,
            _sprites.WhitePixel,
            _log,
            _timeScale,
            _renderFx,
            _clock,
            OnRenderFxChanged,
            OnNpcGoto,
            OnConsoleCutscene,
            OnConsoleStory,
            OnConsoleNpc,
            OnConsoleWanted)
        {
            OnGive = OnConsoleGive,
            OnArena = OnConsoleArena,
            OnSeason = OnConsoleSeason,
            OnMusic = OnConsoleMusic,
            OnWeather = OnConsoleWeather,
            OnSpar = OnConsoleSpar,
            OnThrow = OnConsoleThrow,

            OnMilitia = OnConsoleMilitia
        };
        _screenshots = new ScreenshotService(GraphicsDevice, shotDir, _log);

        _events.Subscribe<MapChangeRequest>(OnMapChangeRequest);
        _events.Subscribe<StartDialogueRequest>(OnStartDialogue);
        _events.Subscribe<StartRideRequest>(OnStartRide);
        _events.Subscribe<StartCutsceneRequest>(OnStartCutscene);
        _events.Subscribe<SleepRequest>(OnSleep);
        _events.Subscribe<LookShopRequest>(OnLookShop);
        _events.Subscribe<HudToast>(_gameHud.Toast);

        InitStats();
        InitFrontEnd();
        InitAchievements();
        InitGamepad();
        InitLan(lookComposer);
        InitArena(looks, lookComposer);
        InitRoyale();
        if (_harness.RunMode == HarnessArgs.Mode.Interactive)
        {
            ShowTitle();
            _log.Info("Scene -> Title");
        }
        else
        {
            PrepareHarness();
        }
    }

    private void PrepareHarness()
    {
        _overlay.Visible = false;
        switch (_harness.RunMode)
        {
            case HarnessArgs.Mode.Shot:
            case HarnessArgs.Mode.CheckPixelSnap:
                if (StageHarnessTitle())
                    break;
                foreach (var flag in _harness.Flags)
                    _storyState.SetFlag(flag);
                if (_harness.Flags.Count > 0)
                    _npcWorld.SyncStoryScheduleMaps(_clock.Hour, _storyState);
                if (_harness.Settle is { } settle)
                {
                    // Let schedules play out (commutes, getting into bed) before the frame is taken.
                    const float step = 0.1f;
                    var settleFrame = WorldPerceptionFrame.Create(_clock.Hour);
                    for (var t = 0f; t < settle; t += step)
                        _npcWorld.TickAll(in settleFrame, step);
                }

                if (!TryLoadWorld(_harness.MapId, out var world))
                {
                    HarnessExitCode = 1;
                    Exit();
                    return;
                }

                world.ShowHud = _harness.Ui is not null;
                world.CenterCamera(_harness.CenterX, _harness.CenterY);
                world.SeedSeasonAmbient();
                StageHarnessWeather(world);
                if (_harness.Flags.Count > 0)
                    world.DebugSyncStory();
                if (_harness.Combat is { } combatArg)
                {
                    var parts = combatArg.Split(':');
                    var seconds = parts.Length > 1 && float.TryParse(parts[1], out var s) ? s : 0.6f;
                    if (!world.DebugStageCombat(parts[0], seconds, _harness.CenterX, _harness.CenterY, _weapons))
                        _log.Error($"Harness: unknown weapon '{parts[0]}'");
                }
                if (_harness.Throw is { } throwMode && !world.DebugStageThrow(throwMode, _harness.CenterX, _harness.CenterY))
                    _log.Error($"Harness: unknown throw mode '{throwMode}'");

                if (_harness.Poses is { } poses)
                    world.DebugStagePoses(poses, _harness.CenterX, _harness.CenterY);
                if (_harness.Death is { } death && !world.DebugStageDeath(death, _harness.CenterX, _harness.CenterY, _weapons))
                    _log.Error($"Harness: unknown weapon in --death '{death}'");
                if (_harness.Melee is { } meleeSpec && !world.DebugStageMelee(meleeSpec, _harness.CenterX, _harness.CenterY))
                    _log.Error($"Harness: unknown melee spec '{meleeSpec}'");
                if (_harness.Fishing is { } fishPhase && !world.DebugStageFishing(fishPhase))
                    _log.Error($"Harness: no fishing spot on {_harness.MapId}");
                if (_harness.Ui is { } ui)
                    StageHarnessUi(world, ui);
                StageHarnessPause();
                if (_harness.Casino is { } casinoArg)
                {
                    var parts = casinoArg.Split(':', 2);
                    if (!world.DebugStageCasino(parts[0], parts.Length > 1 ? parts[1] : "bet"))
                        _log.Error($"Harness: no '{parts[0]}' table on {_harness.MapId}");
                }
                if (_harness.Cutscene is { } cutSpec)
                    StageHarnessCutscene(cutSpec);

                SyncLightingFromClock();
                if (_scenes.Current is WorldScene lit)
                    lit.RebakeGroundFx(_renderFx);
                _log.Info($"Harness shot map={_harness.MapId} center={_harness.CenterX},{_harness.CenterY} hour={_clock.Hour:0.#}");
                break;
            case HarnessArgs.Mode.ContactSheet:
                _log.Info("Harness contact sheet");
                break;
        }

        _harnessCapturePending = true;
    }

    private void StageHarnessUi(WorldScene world, string ui)
    {
        _wallet.Add(240);
        _inventory.Give("bread", 2, notify: false);
        _inventory.Give("wrench", 1, notify: false);
        _inventory.Give("crate", 3, notify: false);
        _inventory.Give("coin", 14, notify: false);
        if (ui.StartsWith("decorate", StringComparison.Ordinal))
        {
            foreach (var id in new[] { "armchair", "bookshelf", "rug_round", "picture_landscape", "aquarium", "lamp_floor", "plant_pot", "sofa" })
                _inventory.Give(id, 1, notify: false);
        }

        if (ui == "bag")
        {
            foreach (var id in new[] { "table", "counter", "planter", "sealed_parcel", "bed" })
                _inventory.Give(id, 1, notify: false);
            _gameHud.OpenBag();
        }
        else if (ui is "journal" or "map" or "tracker")
        {
            // A story game a little way in: two missions open, one finished.
            _mode = GameMode.Story;
            foreach (var flag in new[] { "prologue_done", "reading_done", "met_barbu", "heard_bet" })
                _dialogueContext.SetFlag(flag);
            _story.Update(_storyState);
            _story.Update(_storyState);
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            if (ui != "tracker")
                OpenMenuTab(ui == "journal" ? MenuTab.Journal : MenuTab.Map);
            if (ui == "map")
                _gameHud.UpdateBag(PlayerIntent.None(0), 0.1f);
        }
        else if (ui is "journal_free" or "journal_free_done")
        {
            // Free play: Leg Day offered to play, or finished and offered to replay.
            _mode = GameMode.FreePlay;
            if (ui == "journal_free_done" && _freePlayStory.Find("leg_day") is { } legDay)
            {
                foreach (var flag in new[] { "met_carl", "carl_lift_started", legDay.ActiveFlag })
                    _dialogueContext.SetFlag(flag);
                foreach (var o in legDay.Objectives)
                    _dialogueContext.SetFlag(legDay.ObjectiveFlag(o.Id));
                _freePlayStory.Update(_storyState);
            }

            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            OpenMenuTab(MenuTab.Journal);
        }
        else if (ui == "leg_day_callout")
        {
            // Leg Day right after "Clear 'em out": the top-centre "switch to the sub machine gun" callout.
            _mode = GameMode.Story;
            foreach (var flag in new[] { "met_carl", "carl_lift_started", "rec_walk_seen", "recwell_brawl" })
                _dialogueContext.SetFlag(flag);
            _inventory.Give("smg", 1, notify: false);
            _story.Update(_storyState);
            _story.Update(_storyState);
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
        }
        else if (ui == "wardrobe")
        {
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            _wardrobe.OpenCreator();
        }
        else if (ui is "barber" or "clothes" && _lookShops.TryGet(ui, out var lookShop))
        {
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            _wardrobe.OpenShop(lookShop);
            _wardrobe.DebugPreview(new PlayerAppearance("shag", "cherry", "leather", "light"));
        }
        else if (ui == "wanted")
        {
            _mode = GameMode.FreePlay;
            _freePlayPolice = true;
            SyncPoliceEnabled();
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            _police.SetWantedStars(0, 4, world.Map.Id, _harness.CenterX, _harness.CenterY, _npcWorld);
            var st = _police.GetState(0);
            st.CanSurrender = true;
            st.ArrestProgress = 0.45f;
            var ts = world.Map.TileSize;
            var cx = (int)(_harness.CenterX / ts);
            var cy = (int)(_harness.CenterY / ts);
            var preview = new (string Id, string ArchId, int Dx, int Dy)[]
            {
                ("police_prev_patrol", "patrol", -4, 1),
                ("police_prev_sgt", "sergeant", -2, 2),
                ("police_prev_riot", "riot", 3, 1),
                ("police_prev_cmd", "commander", 5, 2)
            };
            foreach (var p in preview)
            {
                var arch = _policeConfig.GetArchetype(p.ArchId);
                var combatProf = new CombatProfile { Style = CombatStyle.Aggressive, WeaponId = arch.WeaponId };
                var officer = new Npc(p.Id, "", arch.NameEn, world.Map.Id, cx + p.Dx, cy + p.Dy, ts, "", arch.ColorKey,
                    PanicKind.Fight, maxHealth: arch.MaxHealth, spriteId: arch.SpriteId, combatConfig: combatProf)
                {
                    IsPolice = true,
                    IsDynamic = true
                };
                officer.Alerted = true;
                var ag = _npcWorld.AddDynamicNpc(officer);
                ag.Brain.IsPoliceOfficer = true;
                ag.Brain.StatusIcon = NpcStatusIcon.PoliceAlert;
            }
            world.RefreshVisibleNpcs();
            _gameHud.Toast(new HudToast("Wanted (4 stars) · RIOT DETACHMENT", "ui_badge"));
        }
        else if (ui.StartsWith("minigame:", StringComparison.Ordinal))
        {
            // minigame:<id>[@seconds] opens a story minigame and lets it run itself a little for the shot
            _mode = GameMode.Story;
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            var spec = ui[9..];
            var at = spec.IndexOf('@');
            var secs = at >= 0 && float.TryParse(spec[(at + 1)..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0f;
            StartMinigame(at >= 0 ? spec[..at] : spec);
            world.DebugStageMinigame(secs);
        }
        else if (ui == "sleep")
        {
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            world.DebugOpenSleepPicker();
        }
        else if (ui == "defense")
        {
            _mode = GameMode.Story;
            _dialogueContext.SetFlag("aquarium_glass_broken");
            world.DebugOpenMode("defense", _harness.CenterX, _harness.CenterY);
        }
        else if (ui == "arena_lobby")
        {
            StageHarnessArenaLobby();
        }
        else if (ui == "arena_lobby_manhunt")
        {
            StageHarnessArenaLobbyManhunt();
        }
        else if (ui == "arena_flashlight")
        {
            StageHarnessArenaFlashlight(world);
        }
        else if (ui == "arena_flashlight_tdm")
        {
            StageHarnessArenaFlashlight(world, teams: true);
        }
        else if (ui == "arena_manhunt_hunted")
        {
            StageHarnessArenaManhunt(world, viewerIsPiggy: false);
        }
        else if (ui.StartsWith("arena_royale", StringComparison.Ordinal))
        {
            StageHarnessRoyale(world, ui == "arena_royale" ? "play" : ui["arena_royale_".Length..]);
        }
        else if (ui.StartsWith("militia", StringComparison.Ordinal))
        {
            StageHarnessMilitia(world, ui);
        }
        else if (StageHarnessComputer(ui))
        {
            return;
        }
        else if (ui == "arena_manhunt_piggy")
        {
            StageHarnessArenaManhunt(world, viewerIsPiggy: true);
        }
        else if (ui != "hud" && !world.DebugOpenMode(ui, _harness.CenterX, _harness.CenterY))
        {
            _log.Error($"Harness: cannot stage ui '{ui}' on {_harness.MapId}");
        }
        else if (ui == "hud")
        {
            world.DebugOpenMode("hud", _harness.CenterX, _harness.CenterY);
            _gameHud.Toast(new HudToast("+3 Crate", "icon_crate"));
        }

        _gameHud.Update(0.3f);
    }

    private bool TryLoadWorld(string mapId, out WorldScene world)
    {
        world = null!;
        var path = Path.Combine(_mapsDir, $"{mapId}.json");
        try
        {
            var map = MapLoader.LoadFromFile(path, _props.Defs);
            world = CreateWorldScene(map);
            _scenes.ChangeScene(world);
            _scenes.ApplyPending();
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Harness map load failed ({mapId}): {ex.Message}");
            Console.Error.WriteLine($"Harness map load failed ({mapId}): {ex.Message}");
            return false;
        }
    }

    protected override void Update(GameTime gameTime)
    {
        if (_harness.RunMode != HarnessArgs.Mode.Interactive)
        {
            // One draw then capture; skip gameplay input.
            base.Update(gameTime);
            return;
        }

        var realDt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        StepPadScript(realDt);
        _input.Update();
        UpdateGamepad(realDt);

        if (_input.WasPressed(Keys.OemTilde) || _input.WasPressed(Keys.Oem8))
            _console.Toggle();

        UpdateLan((float)gameTime.ElapsedGameTime.TotalSeconds);
        TickAchievements((float)gameTime.ElapsedGameTime.TotalSeconds);

        // Title screen and pause menu: the world stands still while they are open, except in a LAN game,
        // where pausing would freeze everyone else's town too. Then the menu just takes the input.
        var menuWasOpen = _frontEnd.IsOpen;
        if (!_console.IsOpen && UpdateFrontEnd(gameTime) && !(LanActive && InGame))
        {
            SyncCursorVisibility();
            UpdateAmbient((float)gameTime.ElapsedGameTime.TotalSeconds, paused: _scenes.Current is WorldScene);
            base.Update(gameTime);
            return;
        }

        if (!_console.IsOpen && !menuWasOpen)
        {
            if (_input.WasPressed(Keys.F1))
                _overlay.Visible = !_overlay.Visible;

            if (_input.WasPressed(Keys.F2))
                _screenshots.Capture();

            if (_input.WasPressed(Keys.F5))
                ReloadRenderFx();

            // Esc and Start close the top thing or open the pause menu; B only ever closes.
            var escape = _input.WasPressed(Keys.Escape) || _pad.Intent.Pause;
            if (escape || _pad.Intent.Cancel)
            {
                if (_wardrobe.IsOpen)
                    _wardrobe.Close();
                else if (IsArenaModalOpen)
                {
                    // Handled by UpdateArenaModals via PlayerIntent.Cancel.
                }
                else if (_gameHud.IsBagOpen)
                    DropFromBag(_gameHud.CloseBag());
                else if (_cutscene.Active)
                {
                    // Handled by cutscene skip below.
                }
                else if (_dialogue.IsActive)
                {
                    _dialogue.Stop();
                    _sfx?.Play(WorldSfx.UiClose);
                }
                else if (_scenes.Current is WorldScene { HasEscapeModal: true })
                {
                    // The open table, stall or fishing rod closes itself from PlayerIntent.Cancel.
                }
                else if (_scenes.Current is DesktopScene)
                {
                    // DesktopScene closes Start menu / top window / exits desktop via PlayerIntent.Cancel.
                }
                else if (escape)
                    OpenPause();
            }
        }

        _console.Update(_input);
        _overlay.Update(gameTime);

        var dt = _timeScale.ScaleDelta((float)gameTime.ElapsedGameTime.TotalSeconds);
        _clock.Update(dt);
        TickMarket(dt);
        TickBusiness();
        _lightAnimTime += dt;
        SyncSeasonStage();
        UpdateWeather(dt);
        SyncLightingFromClock();

        if (!_dialogue.IsActive)
            _talkingNpcId = null;

        IReadOnlyList<PlayerObservation> playerObs = Array.Empty<PlayerObservation>();
        var trainsRunning = true;
        if (_scenes.Current is WorldScene threatWorld)
        {
            var p = threatWorld.Player;
            var vx = 0f;
            var vy = 0f;
            if (dt > 0.0001f && string.Equals(_prevPlayerMap, threatWorld.Map.Id, StringComparison.OrdinalIgnoreCase))
            {
                vx = (p.X - _prevPlayerX) / dt;
                vy = (p.Y - _prevPlayerY) / dt;
            }
            _prevPlayerX = p.X;
            _prevPlayerY = p.Y;
            _prevPlayerMap = threatWorld.Map.Id;

            _playerObsBuf[0] = new PlayerObservation(
                PlayerId: p.PlayerId,
                MapId: threatWorld.Map.Id,
                X: p.X,
                Y: p.Y,
                VelocityX: vx,
                VelocityY: vy,
                Facing: p.Facing,
                GunDrawn: threatWorld.Combat.GunDrawn && threatWorld.Combat.HasAim,
                AimX: threatWorld.Combat.AimX,
                AimY: threatWorld.Combat.AimY,
                TalkingToNpcId: _dialogue.IsActive ? _talkingNpcId : null,
                WeaponEquipped: threatWorld.EquippedWeaponId is not null,
                IsUnconscious: p.IsUnconscious,

                HealthRatio: p.Health.Max > 0 ? (float)p.Health.Current / p.Health.Max : 0f,
                WeaponId: threatWorld.EquippedWeaponId);
            // LAN host away (train ride, detention): the town keeps running for the guests, but nobody can see,
            // chase or arrest a host who isn't there.
            var hostAway = IsLanHost && (_cutscene.Active || threatWorld.IsDetained);
            playerObs = WithRemoteObservations(hostAway ? Array.Empty<PlayerObservation>() : _playerObsBuf);
            trainsRunning = threatWorld.TrainsRunning();
            _mapCache[threatWorld.Map.Id] = threatWorld.Map;
        }

        // Solo: cutscenes, hit-stop and detention freeze the town. In a LAN game that would freeze every guest too.
        var npcDt = !LanActive && (_cutscene.Active || _scenes.Current is WorldScene { Combat.Frozen: true } or WorldScene { IsDetained: true })
            ? 0f
            : dt;
        var perceptionFrame = WorldPerceptionFrame.Create(
            hour: _clock.Hour,
            players: playerObs,
            day: _clock.Day,
            daylight: _renderFx.Daylight,
            trainsRunning: trainsRunning,
            story: _storyState);
        // A LAN guest's NPCs (police included) are the host's: they move by snapshot (Game1.Lan), not by local AI.
        // Cutscenes steer NPCs themselves, so solo the AI waits; a LAN host (free play: train rides only) keeps
        // the town running for its guests.
        SyncStoryDeaths();
        if (!IsLanGuest && (!_cutscene.Active || IsLanHost))
        {
            _npcWorld.CastRespawnSeconds = _mode == GameMode.FreePlay ? NpcWorld.DefaultCastRespawnSeconds : 0f;
            TickPolice(in perceptionFrame, npcDt);
            _npcWorld.TickAll(in perceptionFrame, npcDt);
        }

        var npcShots = TakeNpcShots();
        if (_scenes.Current is WorldScene shotWorld)
            shotWorld.AbsorbNpcShots(npcShots);
        else
        {
            _ = _npcWorld.DrainDoorEvents();
        }

        if (_cutscene.Active && !_console.IsOpen)
        {
            if (_scenes.Current is WorldScene cutWorld)
                cutWorld.CrosshairSuppressed = true;
            // A cutscene can hand the player a dialogue (DialogueStep) and wait for it to close.
            var talking = _dialogue.IsActive;
            if (talking)
                UpdateDialogueInput();
            UpdateCutscene(dt, inputToDialogue: talking);
            SyncCursorVisibility();
        }
        else if (_dialogue.IsActive && !_console.IsOpen)
        {
            if (_scenes.Current is WorldScene talkWorld)
                talkWorld.CrosshairSuppressed = true;
            UpdateDialogueInput();
            SyncCursorVisibility();
        }
        else
        {
            var intent = _console.IsOpen || menuWasOpen
                ? PlayerIntent.None(0)
                : BuildGameplayIntent();

            if (_wardrobe.IsOpen)
            {
                _wardrobe.Update(intent);
                intent = PlayerIntent.None(intent.PlayerId);
            }
            else if (UpdateArenaModals(dt, intent))
            {
                intent = PlayerIntent.None(intent.PlayerId);
            }
            else if (!_console.IsOpen && !IsArenaMatchRunning && _scenes.Current is WorldScene { IsCasinoOpen: false } && ToggleMenuFromKeys(intent))
            {
                intent = PlayerIntent.None(intent.PlayerId);
            }
            else if (_gameHud.IsBagOpen)
            {
                RefreshMenuContext();
                DropFromBag(_gameHud.UpdateBag(intent, dt));
                if (_gameHud.TakeTrackRequest() is { } track)
                    Director.Focus(track);
                if (_gameHud.TakeReplayRequest() is { } replay)
                    ReplayMission(replay);

                intent = PlayerIntent.None(intent.PlayerId);
            }

            bool royaleScreen = FilterRoyaleIntent(ref intent);

            if (!_console.IsOpen && !_gameHud.IsBagOpen && !_wardrobe.IsOpen && !IsArenaMatchRunning && _hudState is { } menuState &&
                _scenes.Current is WorldScene menuWorld)
            {
                var menu = _gameHud.UpdateMenu(intent, menuState);
                if (menu.Action is { Verb: MenuVerb.OpenBag })
                    OpenMenuTab(MenuTab.Bag);
                else if (menu.Action is { Verb: MenuVerb.OpenJournal })
                    OpenMenuTab(MenuTab.Journal);
                else if (menu.Action is { Verb: MenuVerb.OpenMap })
                    OpenMenuTab(MenuTab.Map);
                else if (menu.Action is { } action)
                    menuWorld.ApplyMenu(action);
                if (menu.Consumed)
                    intent = intent.WithoutClicks();
            }

            if (_scenes.Current is WorldScene aimWorld)
                aimWorld.CrosshairSuppressed = royaleScreen || _console.IsOpen || _gameHud.IsBagOpen || _wardrobe.IsOpen || IsArenaModalOpen || _frontEnd.IsOpen || (_arenaMatch?.Phase == ArenaMatchPhase.PostMatch);

            var frame = new FrameInput(intent);

            var scaled = new GameTime(
                gameTime.TotalGameTime,
                TimeSpan.FromSeconds(dt));

            _scenes.Update(scaled, in frame);
            UpdateArenaMatch(dt, intent);
            RunStoryIfFree();
            SyncCursorVisibility();
        }

        if (_scenes.Current is WorldScene bodyWorld)
            bodyWorld.TickBodies(dt, _npcWorld.All);
        _gameHud.Update(dt);
        TickStats((float)gameTime.ElapsedGameTime.TotalSeconds);
        UpdateAmbient((float)gameTime.ElapsedGameTime.TotalSeconds, paused: false);
        base.Update(gameTime);
    }

    private void UpdateAmbient(float dt, bool paused)
    {
        _music?.Update(_scenes.Current is WorldScene musicWorld ? musicWorld.Map.Id : null, _storyState, paused, dt);
        UpdateSoundtrack(dt, paused);
        if (_ambient is null)
            return;

        if (_scenes.Current is WorldScene world)
        {
            var wx = CurrentWeather;
            var ctx = new AmbientContext(
                world.Map.Id,
                SeasonalLightingHour(_clock.Hour),
                world.ComputeWaterProximity(),
                InTitle: false,
                Paused: paused,
                FactoryBeltRunning: world.IsFactoryBeltRunning,
                WeatherRain: wx.Rain,
                WeatherWind: wx.WindSpeed,
                WeatherGust: wx.Gust,
                IsWinter: _calendar is { CurrentSeason: OpenSandbox2D.Seasons.Season.Winter },
                InArena: InArenaForAudio(world.Map.Id));
            _ambient.Update(in ctx, dt);
        }
        else
        {
            var ctx = new AmbientContext(
                null,
                SeasonalLightingHour(_clock.Hour),
                0f,
                InTitle: _scenes.Current is TitleScene,
                Paused: false,
                FactoryBeltRunning: false);
            _ambient.Update(in ctx, dt);
        }
    }

    /// <summary>Arena maps, the Arena lobby, Battle Royale, or any running match: no music and no ambience.</summary>
    private bool InArenaForAudio(string mapId) =>
        IsArenaMatchRunning ||
        WorldScene.IsArenaMap(mapId) ||
        mapId.StartsWith("royale_", StringComparison.OrdinalIgnoreCase);

    private void DropFromBag(ItemStack? stack)
    {
        if (stack is not { } st)
            return;
        if (!ItemDrop.CanDrop(_items, st.Id))
        {
            _inventory.GiveSilently(st.Id, st.Count);
            return;
        }

        if (_scenes.Current is WorldScene world)
            world.DropItem(st);
    }

    private string OnConsoleGive(string[] args)
    {
        if (args.Length == 0)
            return "usage: give guns | give <itemId> [count]";

        if (string.Equals(args[0], "guns", StringComparison.OrdinalIgnoreCase))
        {
            var added = 0;
            foreach (var id in _combatConfig.Slots)
            {
                if (_items.TryGet(id, out _) && !_inventory.Has(id))
                {
                    _inventory.Give(id, 1);
                    added++;
                }
            }

            return added > 0 ? $"granted {added} weapon(s)" : "already carrying all weapons";
        }

        var itemId = args[0];
        if (!_items.TryGet(itemId, out var def))
            return $"unknown item '{itemId}'";
        var count = args.Length >= 2 && int.TryParse(args[1], out var n) ? Math.Clamp(n, 1, 99) : 1;
        var leftover = _inventory.Give(def.Id, count);
        var given = count - leftover;
        return given > 0 ? $"gave {given}x {def.NameEn}" : "bag is full";
    }

    private string OnConsoleThrow(string[] args)
    {
        if (_scenes.Current is not WorldScene world)
            return "throw: enter the world first";
        return world.ConsoleThrow(args);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_harnessCapturePending)
        {
            RunHarnessCapture();
            base.Draw(gameTime);
            return;
        }

        CaptureHudState();
        BakeMinimapIfNeeded();
        DrawFrameToSceneTarget(includeHud: _harness.RunMode == HarnessArgs.Mode.Interactive);

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Palette.Black);

        var dest = GetLetterboxDestination();
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_sceneTarget, dest, Color.White);
        _spriteBatch.End();

        // Screen-space HUD / dialogue so TTF is not crushed by PointClamp upscale.
        if (_harness.RunMode == HarnessArgs.Mode.Interactive)
        {
            _spriteBatch.Begin(
                samplerState: SamplerState.LinearClamp,
                blendState: BlendState.AlphaBlend);
            DrawUiText(dest);
            _spriteBatch.End();

            _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
            DrawPadCursor(dest);
            _spriteBatch.End();
        }

        base.Draw(gameTime);
    }

    private void DrawFrameToSceneTarget(bool includeHud)
    {
        bool flashlightMode = _scenes.Current is WorldScene flCheck && flCheck.IsArenaFlashlightActive && !_thumbPass;
        bool hunterVisionMode = !flashlightMode && _scenes.Current is WorldScene hvCheck && hvCheck.IsArenaManhuntHunterView && !_thumbPass;
        if (flashlightMode)
        {
            DrawFlashlightWorldToSceneTarget((WorldScene)_scenes.Current!);
        }
        else if (hunterVisionMode)
        {
            DrawManhuntHunterWorldToSceneTarget((WorldScene)_scenes.Current!);
        }
        else
        {
            // 1) World into virtual RT (no HUD).
            GraphicsDevice.SetRenderTarget(_sceneTarget);
            GraphicsDevice.Clear(WorldClearColor());
            _spriteBatch.Begin(
                samplerState: SamplerState.PointClamp,
                blendState: BlendState.AlphaBlend);
            if (_scenes.Current is WorldScene world)
                world.DrawWorld(_spriteBatch);
            else
                _scenes.Draw(_spriteBatch);
            _spriteBatch.End();

            // 2) Lightmap multiply + emissive (before HUD).
            if (_renderFx.Lights && _scenes.Current is WorldScene litWorld)
                ApplyLighting(litWorld);

            // 2-) Sky and mountains behind the lit world, before fades and overlays cover the frame.
            DrawBackdropBehindWorld();

            // 2a) Combat glow, overhead NPC status badges/barks, and AI debug gizmos (unlit).
            if (_scenes.Current is WorldScene glowWorld)
            {
                _spriteBatch.Begin(
                    samplerState: SamplerState.PointClamp,
                    blendState: BlendState.AlphaBlend);
                glowWorld.DrawGlow(_spriteBatch);
                if (!_thumbPass && !_cutscene.Active && !glowWorld.IsCasinoOpen)
                {
                    WorldBarkOverlay.DrawPixels(
                        _spriteBatch,
                        _sprites.WhitePixel,
                        _pixelFont,
                        _npcWorld,
                        glowWorld.VisibleNpcs,
                        glowWorld.Camera.X,
                        glowWorld.Camera.Y,
                        glowWorld.Player.X,
                        glowWorld.Player.Y,
                        UiText.Measurer(_gameFont));
                    _npcDebug.Draw(
                        _spriteBatch,
                        _sprites.WhitePixel,
                        _pixelFont,
                        _npcWorld,
                        glowWorld.Map,
                        glowWorld.VisibleNpcs,
                        glowWorld.Camera.X,
                        glowWorld.Camera.Y,
                        _police);
                }
                if (!_thumbPass)
                {
                    glowWorld.DrawSleepFade(_spriteBatch);
                    glowWorld.DrawDetentionFade(_spriteBatch);
                }
                _spriteBatch.End();
            }
        }

        // 2b) Open casino table covers the world, unlit.
        if (_scenes.Current is WorldScene { IsCasinoOpen: true } casinoWorld)
        {
            _spriteBatch.Begin(
                samplerState: SamplerState.PointClamp,
                blendState: BlendState.AlphaBlend);
            casinoWorld.DrawCasino(_spriteBatch);
            _spriteBatch.End();
        }

        // 2c) HUD and dialogue chrome (pixel art, unlit); their text is drawn in screen space later.
        if (!_thumbPass)
        {
            DrawUiPixels();
            // 2d) Crosshair sits above the HUD in free-roam so it functions as the pointer.
            if (!_frontEnd.IsOpen && _scenes.Current is WorldScene reticleWorld)
            {
                _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
                reticleWorld.DrawCrosshair(_spriteBatch);
                _spriteBatch.End();
            }

            // 2e) Fades and the title / pause menus over everything else.
            DrawFrontEndPixels();
        }

        // 3) Debug overlay / console after lighting.
        if (includeHud && !_thumbPass)
        {
            _spriteBatch.Begin(
                samplerState: SamplerState.PointClamp,
                blendState: BlendState.AlphaBlend);
            Point? tile = _scenes.Current is WorldScene w ? w.PlayerTile : null;
            _overlay.Draw(_spriteBatch, VirtualWidth, VirtualHeight, tile);
            _console.Draw(_spriteBatch, VirtualWidth, VirtualHeight);
            _spriteBatch.End();
        }

        GraphicsDevice.SetRenderTarget(null);
    }

    private void DrawFlashlightWorldToSceneTarget(WorldScene world)
    {
        world.SyncFlashlightPose(out float ox, out float oy, out float aimAngle, out bool beamActive);
        world.CollectOtherFlashlightBeams(_hunterBeamScratch);
        float camX = PixelSnap.SnapCamera(world.Camera.X);
        float camY = PixelSnap.SnapCamera(world.Camera.Y);
        _flashlightRenderer.PrepareFrame(
            world.Map, world.FlashlightNavGrid, camX, camY, ox, oy, aimAngle, beamActive, _hunterBeamScratch);

        // Pass A: Static props & map details (+ local player) lit dimly in dark, brightly in cone.
        GraphicsDevice.SetRenderTarget(_flashlightRenderer.EnvTarget);
        GraphicsDevice.Clear(Palette.Black);
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        world.DrawWorld(_spriteBatch, environmentOnly: true);
        _spriteBatch.End();
        _flashlightRenderer.ApplyLight(GraphicsDevice, _spriteBatch, _flashlightRenderer.EnvTarget);

        // Pass B: Full world (visible-LOS characters + gunfire) lit by the same beam + unlit gunfire glow.
        GraphicsDevice.SetRenderTarget(_sceneTarget);
        GraphicsDevice.Clear(Palette.Black);
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        world.DrawWorld(_spriteBatch, environmentOnly: false);
        _spriteBatch.End();
        _flashlightRenderer.ApplyLight(GraphicsDevice, _spriteBatch, _sceneTarget);

        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        world.DrawGlow(_spriteBatch, includeHurtVignette: false);
        _spriteBatch.End();

        // Pass C: Strict pixel-exact cone mask hides characters & gunfire outside the beam.
        _flashlightRenderer.CompositeMaskedScene(GraphicsDevice, _spriteBatch, _sceneTarget);

        // Pass D: Unmasked player damage vignette & debug overlays.
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        world.DrawHurtVignette(_spriteBatch);
        if (!_cutscene.Active && !world.IsCasinoOpen)
        {
            _npcDebug.Draw(
                _spriteBatch,
                _sprites.WhitePixel,
                _pixelFont,
                _npcWorld,
                world.Map,
                world.VisibleNpcs,
                world.Camera.X,
                world.Camera.Y,
                _police);
        }
        world.DrawSleepFade(_spriteBatch);
        world.DrawDetentionFade(_spriteBatch);
        _spriteBatch.End();
    }

    private void DrawManhuntHunterWorldToSceneTarget(WorldScene world)
    {
        world.SyncFlashlightPose(out float hx, out float hy, out _, out bool hunterAlive);
        world.CollectManhuntHuntedBeams(_hunterBeamScratch);
        float camX = PixelSnap.SnapCamera(world.Camera.X);
        float camY = PixelSnap.SnapCamera(world.Camera.Y);
        _flashlightRenderer.PrepareHunterVisionFrame(
            world.Map, world.FlashlightNavGrid, camX, camY, hx, hy, hunterAlive, _hunterBeamScratch);

        // Full unmasked world (every Hunted character, weapon, corpse, and gunshot is visible to Piggy in the dark).
        GraphicsDevice.SetRenderTarget(_sceneTarget);
        GraphicsDevice.Clear(Palette.Black);
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        world.DrawWorld(_spriteBatch, environmentOnly: false);
        _spriteBatch.End();
        _flashlightRenderer.ApplyLight(GraphicsDevice, _spriteBatch, _sceneTarget);

        // Unlit gunfire glow, tracers, hurt vignette, and debug overlays remain completely visible in the dark.
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        world.DrawGlow(_spriteBatch);
        if (!_cutscene.Active && !world.IsCasinoOpen)
        {
            _npcDebug.Draw(
                _spriteBatch,
                _sprites.WhitePixel,
                _pixelFont,
                _npcWorld,
                world.Map,
                world.VisibleNpcs,
                world.Camera.X,
                world.Camera.Y,
                _police);
        }
        world.DrawSleepFade(_spriteBatch);
        world.DrawDetentionFade(_spriteBatch);
        _spriteBatch.End();
    }

    private void CaptureHudState()
    {
        _hudState = _scenes.Current is WorldScene { ShowHud: true } world ? WithMissionTracker(world.CaptureHudState()) : null;
    }

    private bool ShouldDrawToasts =>
        _gameHud.HasToasts && (_harness.RunMode == HarnessArgs.Mode.Interactive || _hudState is { Visible: true });

    private void DrawUiPixels()
    {
        var showToasts = ShouldDrawToasts;
        if (_hudState is null && !_dialogue.IsActive && !_cutscene.Active && !IsArenaModalOpen && !IsArenaMatchRunning && !showToasts)
            return;
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        if (_hudState is { } state && !_cutscene.Active && !IsArenaMatchRunning && !IsArenaModalOpen)
            _gameHud.DrawPixels(_spriteBatch, state, _dialogue.IsActive);
        DrawArenaPixels();
        // Cutscene chrome first: a cutscene can open a dialogue, which must sit above the letterbox.
        if (_cutscene.Active)
            _cutsceneOverlay.DrawPixels(_spriteBatch, _cutscene);
        if (_dialogue.IsActive)
            _dialogueUi.DrawPixels(_spriteBatch, _dialogue);
        if (showToasts)
            _gameHud.DrawToastsPixels(_spriteBatch);
        _spriteBatch.End();
    }

    /// <summary>Screen-space TTF over the upscaled frame: casino, barks, HUD, dialogue, and cutscene text.</summary>
    private void DrawUiText(Rectangle dest)
    {
        var text = new UiText(_spriteBatch, _gameFont, dest);
        if (_scenes.Current is WorldScene { IsCasinoOpen: false } barkWorld && !_cutscene.Active && !_frontEnd.IsOpen)
        {
            WorldBarkOverlay.DrawText(
                in text,
                _npcWorld,
                barkWorld.VisibleNpcs,
                barkWorld.Camera.X,
                barkWorld.Camera.Y,
                barkWorld.Player.X,
                barkWorld.Player.Y);
        }
        if (_scenes.Current is DesktopScene desktopScene)
            desktopScene.DrawText(in text);
        if (_scenes.Current is WorldScene { IsCasinoOpen: true } casinoWorld)
            casinoWorld.DrawCasinoText(_spriteBatch, _gameFont, dest);
        if (_hudState is { } state && !_cutscene.Active && !IsArenaMatchRunning && !IsArenaModalOpen)
            _gameHud.DrawText(text, state, _dialogue.IsActive);
        DrawArenaText(text);
        if (_cutscene.Active)
            _cutsceneOverlay.DrawText(text, _cutscene);
        if (_dialogue.IsActive)
            _dialogueUi.DrawText(text, _dialogue);
        if (_scenes.Current is WorldScene { IsDetained: true } detainedWorld)
            detainedWorld.DrawDetentionText(text);
        if (ShouldDrawToasts)
            _gameHud.DrawToastsText(text);
        DrawFrontEndText(text);
    }

    private void ApplyLighting(WorldScene world)
    {
        var sample = ResolveMapLighting(world);
        var ambient = new Color(
            Math.Clamp(sample.AmbientR * sample.Intensity, 0f, 1f),
            Math.Clamp(sample.AmbientG * sample.Intensity, 0f, 1f),
            Math.Clamp(sample.AmbientB * sample.Intensity, 0f, 1f),
            1f);

        GraphicsDevice.SetRenderTarget(_lightTarget);
        GraphicsDevice.Clear(ambient);

        var camX = PixelSnap.SnapCamera(world.Camera.X);
        var camY = PixelSnap.SnapCamera(world.Camera.Y);
        var night = sample.Daylight < 0.55f;

        _spriteBatch.Begin(
            samplerState: SamplerState.PointClamp,
            blendState: BlendState.Additive);
        foreach (var light in world.BakedLights.Concat(world.DynamicLights))
        {
            if (light.NightOnly && !night)
                continue;
            if (!LightCulling.IsVisible(
                    light.X,
                    light.Y,
                    light.Radius,
                    camX,
                    camY,
                    VirtualWidth,
                    VirtualHeight))
                continue;

            var intensity = light.Intensity;
            if (light.Flicker is { } flicker)
                intensity *= 1f + flicker.Amp * MathF.Sin(_lightAnimTime * flicker.Speed);

            var radius = Math.Max(1, (int)MathF.Round(light.Radius));
            var tex = _lightTextures.Get(radius);
            var size = radius * 2 + 1;
            var dx = PixelSnap.ToScreen(light.X - radius, world.Camera.X);
            var dy = PixelSnap.ToScreen(light.Y - radius, world.Camera.Y);
            var tint = new Color(
                Math.Clamp(light.ColorR * intensity, 0f, 1f),
                Math.Clamp(light.ColorG * intensity, 0f, 1f),
                Math.Clamp(light.ColorB * intensity, 0f, 1f),
                1f);
            _spriteBatch.Draw(tex, new Rectangle(dx, dy, size, size), tint);
        }

        _spriteBatch.End();

        GraphicsDevice.SetRenderTarget(_sceneTarget);
        _spriteBatch.Begin(
            samplerState: SamplerState.PointClamp,
            blendState: MultiplyBlend);
        _spriteBatch.Draw(_lightTarget, Vector2.Zero, Color.White);
        _spriteBatch.End();

        if (!world.HasEmissive)
            return;

        // Glowing props go to their own layer so actors in front can cut them out.
        GraphicsDevice.SetRenderTarget(_emissiveTarget);
        GraphicsDevice.Clear(Color.Transparent);
        world.DrawEmissive(_spriteBatch);
        GraphicsDevice.SetRenderTarget(_sceneTarget);
        _spriteBatch.Begin(
            samplerState: SamplerState.PointClamp,
            blendState: BlendState.AlphaBlend);
        _spriteBatch.Draw(_emissiveTarget, Vector2.Zero, Color.White);
        _spriteBatch.End();
    }

    private LightingSample ResolveMapLighting(WorldScene world)
    {
        var settings = world.Map.Lighting;
        if (settings.Mode == MapLightingMode.Indoor)
        {
            var indoor = _todLighting.Indoor;
            var baseIndoor = new LightingSample(
                settings.AmbientR ?? indoor.AmbientR,
                settings.AmbientG ?? indoor.AmbientG,
                settings.AmbientB ?? indoor.AmbientB,
                settings.Intensity ?? indoor.Intensity,
                indoor.Daylight,
                indoor.Grade);
            return ApplyWeatherLighting(in baseIndoor, indoor: true);
        }

        var sample = _lightingSample;
        if (settings.AmbientR is { } ar)
        {
            sample = sample with
            {
                AmbientR = ar,
                AmbientG = settings.AmbientG ?? sample.AmbientG,
                AmbientB = settings.AmbientB ?? sample.AmbientB
            };
        }

        if (settings.Intensity is { } intensity)
            sample = sample with { Intensity = intensity };
        return ApplyWeatherLighting(in sample, indoor: false);
    }

    private void SyncLightingFromClock()
    {
        var rawHour = ArenaLightingHourOverride ?? _clock.Hour;
        var effectiveHour = ArenaLightingHourOverride is not null ? rawHour : SeasonalLightingHour(rawHour);
        _lightingSample = _todLighting.Evaluate(effectiveHour);
        var isIndoor = _scenes.Current is WorldScene wIndoor && wIndoor.Map.Lighting.Mode == MapLightingMode.Indoor;
        if (isIndoor)
        {
            _renderFx.SetDaylight(_todLighting.Indoor.Daylight);
        }
        else if (ArenaLightingHourOverride is null && _clock.DaylightOverride is { } d)
        {
            _renderFx.SetDaylight(ApplyWeatherDaylight(d, indoor: false));
        }
        else
        {
            _renderFx.SetDaylight(ApplyWeatherDaylight(_lightingSample.Daylight, indoor: false));
        }
    }

    private void RunHarnessCapture()
    {
        _harnessCapturePending = false;
        try
        {
            switch (_harness.RunMode)
            {
                case HarnessArgs.Mode.Shot:
                    CaptureWorldShot(_harness.OutPath, _harness.Scale);
                    HarnessExitCode = 0;
                    break;
                case HarnessArgs.Mode.ContactSheet:
                    CaptureContactSheet(_harness.OutPath);
                    HarnessExitCode = 0;
                    break;
                case HarnessArgs.Mode.CheckPixelSnap:
                    HarnessExitCode = CheckPixelSnap(_harness.OutPath) ? 0 : 2;
                    break;
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Harness failed: {ex}");
            Console.Error.WriteLine($"Harness failed: {ex.Message}");
            HarnessExitCode = 1;
        }

        Exit();
    }

    private void CaptureWorldShot(string outPath, int scale)
    {
        CaptureHudState();
        BakeMinimapIfNeeded();
        DrawWorldToSceneTarget();
        if (_scenes.Current is WorldScene { IsCasinoOpen: true } || _scenes.Current is DesktopScene ||
            _hudState is not null || _dialogue.IsActive || _cutscene.Active ||
            _frontEnd.IsOpen || IsArenaModalOpen || IsArenaMatchRunning)
        {
            // UI text is screen-space TTF: compose it over the upscaled frame.
            using var composed = new RenderTarget2D(GraphicsDevice, VirtualWidth * scale, VirtualHeight * scale);
            var dest = new Rectangle(0, 0, composed.Width, composed.Height);
            GraphicsDevice.SetRenderTarget(composed);
            GraphicsDevice.Clear(Palette.Black);
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _spriteBatch.Draw(_sceneTarget, dest, Color.White);
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp, blendState: BlendState.AlphaBlend);
            DrawUiText(dest);
            _spriteBatch.End();
            GraphicsDevice.SetRenderTarget(null);
            Console.WriteLine(_screenshots.SaveRenderTarget(composed, outPath, 1));
            return;
        }

        var path = _screenshots.SaveRenderTarget(_sceneTarget, outPath, scale);
        Console.WriteLine(path);
    }

    private void CaptureContactSheet(string outPath)
    {
        using var sheet = ContactSheetRenderer.Render(
            GraphicsDevice,
            _spriteBatch,
            _pixelFont,
            _tiles,
            _overlays,
            _props,
            _sprites);
        var path = _screenshots.SaveRenderTarget(sheet, outPath, scale: 1);
        Console.WriteLine(path);
    }

    private bool CheckPixelSnap(string outPath)
    {
        if (_scenes.Current is not WorldScene world)
        {
            Console.Error.WriteLine("Pixel-snap check requires a loaded world.");
            return false;
        }

        var baseX = world.Camera.X;
        var baseY = world.Camera.Y;

        world.Camera.SetTopLeft(baseX, baseY);
        DrawWorldToSceneTarget();
        var a = new Color[VirtualWidth * VirtualHeight];
        _sceneTarget.GetData(a);

        world.Camera.SetTopLeft(baseX + 0.3f, baseY);
        DrawWorldToSceneTarget();
        var b = new Color[VirtualWidth * VirtualHeight];
        _sceneTarget.GetData(b);

        world.Camera.SetTopLeft(baseX, baseY);

        var identical = a.AsSpan().SequenceEqual(b);
        var path = _screenshots.SaveRenderTarget(_sceneTarget, outPath, scale: 1);
        Console.WriteLine(path);
        if (identical)
        {
            Console.WriteLine("pixel-snap check: PASS (camera +0.3px identical)");
            _log.Info("pixel-snap check PASS");
        }
        else
        {
            var diffs = 0;
            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    diffs++;
            }

            Console.Error.WriteLine($"pixel-snap check: FAIL ({diffs} pixels differ)");
            _log.Error($"pixel-snap check FAIL diffs={diffs}");
        }

        return identical;
    }

    private void DrawWorldToSceneTarget()
    {
        SyncLightingFromClock();
        if (_scenes.Current is WorldScene world)
            world.RebakeGroundFx(_renderFx);
        DrawFrameToSceneTarget(includeHud: false);
    }

    protected override void UnloadContent()
    {
        StopArenaRecording("quit");
        DisposeAchievements();
        LeaveLan();
        StopLanBrowse();
        _events.Unsubscribe<MapChangeRequest>(OnMapChangeRequest);
        _events.Unsubscribe<StartRideRequest>(OnStartRide);
        _events.Unsubscribe<StartCutsceneRequest>(OnStartCutscene);
        _events.Unsubscribe<StartDialogueRequest>(OnStartDialogue);
        _events.Unsubscribe<DetentionRequest>(OnDetention);
        UnloadMarket();
        Window.TextInput -= OnTextInput;
        _gameFont.Dispose();
        _sfx?.Dispose();
        _ambient?.Dispose();
        _music?.Dispose();
        _soundtrack?.Dispose();
        _tiles.Dispose();
        _overlays.Dispose();
        _props.Dispose();
        _decals.Dispose();
        _shadows.Dispose();
        _lightTextures.Dispose();
        _backdrops?.Dispose();
        UnloadWeather();
        _sceneTarget.Dispose();
        _lightTarget.Dispose();
        _emissiveTarget.Dispose();
        _flashlightRenderer.Dispose();
        base.UnloadContent();
    }

    private void UpdateDialogueInput()
    {
        var choices = _dialogue.VisibleChoices;
        var before = _dialogueUi.SelectedIndex;
        var pad = _pad.Intent;
        if (_input.WasPressed(Keys.Up) || _input.WasPressed(Keys.W) || pad.NavY < 0)
            _dialogueUi.MoveSelection(-1, choices.Count);
        if (_input.WasPressed(Keys.Down) || _input.WasPressed(Keys.S) || pad.NavY > 0)
            _dialogueUi.MoveSelection(1, choices.Count);
        if (_dialogueUi.SelectedIndex != before)
            _sfx?.Play(WorldSfx.UiMove);

        for (var i = 0; i < Math.Min(9, choices.Count); i++)
        {
            var key = Keys.D1 + i;
            if (_input.WasPressed(key) || _input.WasPressed(Keys.NumPad1 + i))
            {
                _dialogueUi.SetSelection(i, choices.Count);
                ChooseDialogue(i);
                return;
            }
        }

        if (TryPointerVirtual(out var vx, out var vy))
        {
            var hover = _dialogueUi.ChoiceAt(_dialogue, vx, vy);
            var at = new Point((int)vx, (int)vy);
            if (hover >= 0 && at != _lastMouse)
                _dialogueUi.SetSelection(hover, choices.Count);
            _lastMouse = at;
            if (hover >= 0 && (_input.WasMousePressed(MouseButton.Left) || pad.Click))
            {
                _dialogueUi.SetSelection(hover, choices.Count);
                ChooseDialogue(hover);
                return;
            }
        }

        // A off any choice (or after D-pad steps) takes the highlighted line, like Enter.
        if (_input.WasPressed(Keys.Enter) || _input.WasPressed(Keys.Space) || pad.Confirm || pad.Click)
            ChooseDialogue(_dialogueUi.SelectedIndex);
    }

    private void ChooseDialogue(int index)
    {
        var prevNode = _dialogue.CurrentNode;
        _dialogue.Choose(index);
        if (!_dialogue.IsActive)
            _sfx?.Play(WorldSfx.UiClose);
        else if (!ReferenceEquals(_dialogue.CurrentNode, prevNode))
            _sfx?.Play(WorldSfx.DialogueVoice, pitch: WorldSfx.VoicePitch(_dialogueUi.SpeakerEn));
    }

    /// <summary>Mouse position in virtual (480×270) pixels when it is over the game image.</summary>
    private bool TryPointerVirtual(out float vx, out float vy)
    {
        return TryPointerVirtual(out vx, out vy, out _);
    }

    private bool TryPointerVirtual(out float vx, out float vy, out bool insideDest)
    {
        if (!IsActive)
        {
            vx = 0f;
            vy = 0f;
            insideDest = false;
            return false;
        }

        // A controller in hand owns the pointer: menu cursor or twin-stick crosshair.
        if (TryPadPointer(out vx, out vy))
        {
            insideDest = true;
            return true;
        }

        var mouse = _input.MouseState;
        var client = Window.ClientBounds;
        var backW = GraphicsDevice.PresentationParameters.BackBufferWidth;
        var backH = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var inside = PointerMap.TryClientToVirtual(
            mouse.X,
            mouse.Y,
            client.Width,
            client.Height,
            backW,
            backH,
            VirtualWidth,
            VirtualHeight,
            out vx,
            out vy,
            out insideDest);
        if (inside)
            NotePointer(vx, vy);
        return inside;
    }

    private void SyncCursorVisibility(bool forceSdl = false)
    {
        if (_harness.RunMode != HarnessArgs.Mode.Interactive)
            return;

        var world = _scenes.Current as WorldScene;
        var show = PointerMap.ShouldShowOsCursor(
            windowActive: IsActive,
            frontEndOpen: _frontEnd.IsOpen,
            consoleOpen: _console.IsOpen,
            dialogueActive: _dialogue.IsActive,
            bagOpen: _gameHud.IsBagOpen,
            wardrobeOpen: _wardrobe.IsOpen || IsArenaModalOpen || (_arenaMatch?.Phase == ArenaMatchPhase.PostMatch),
            inWorld: world is not null,
            worldClickableUiOpen: world is { HasClickableUi: true });
        // The pad draws its own cursor; the OS arrow would sit wherever the mouse was left.
        if (PadDrivesPointer && IsActive)
            show = false;
        OsCursor.Apply(this, show, forceSdl);
    }

    private void OnMapChangeRequest(MapChangeRequest request)
    {
        if (_dialogue.IsActive)
            return;

        var path = Path.Combine(_mapsDir, $"{request.MapId}.json");
        try
        {
            var map = MapLoader.LoadFromFile(path, _props.Defs);
            var next = CreateWorldScene(map, request.SpawnX, request.SpawnY);
            CarryLimbs(_scenes.Current as WorldScene, next);
            _scenes.ChangeScene(next);
            _mapCache[map.Id] = map;
            _log.Info($"Scene -> World ({map.Id}) spawn {request.SpawnX},{request.SpawnY} npcs={_npcWorld.All.Count}");
        }
        catch (Exception ex)
        {
            _log.Error($"Map change failed ({request.MapId}): {ex.Message}");
        }
    }

    private void OnStartRide(StartRideRequest request)
    {
        if (_dialogue.IsActive || _cutscene.Active)
            return;

        // Taking the train out of town clears regional heat cleanly!
        if (_police.IsWanted(0))
        {
            var crossRegion = _policeConfig.IsMoscowRegion(request.ToMapId) !=
                              _policeConfig.IsMoscowRegion(_scenes.Current is WorldScene rw ? rw.Map.Id : "");
            if (crossRegion)
            {
                _police.ClearPlayer(0, _npcWorld, removeUnitsImmediately: true);
                _gameHud.Toast(new HudToast("Left jurisdiction · Wanted cleared", "ui_badge"));
            }
            else
            {
                var st = _police.GetState(0);
                if (st.Stars > 1)
                {
                    st.Stars--;
                    st.Heat = _policeConfig.ThresholdForStar(st.Stars);
                }
                st.Phase = Police.WantedPhase.Evading;
                st.EvadeRemaining = MathF.Min(st.EvadeRemaining, 10f);
            }
        }

        if (_stations.TryGet(request.FromStationId, out var from) &&
            _stations.TryGet(request.ToStationId, out var to))
        {
            StartCutscene(TrainCutsceneBuilder.Build(from, to, _stations.TrainBetween(from, to)));
            return;
        }

        _events.Publish(new MapChangeRequest(request.ToMapId, request.ToSpawnX, request.ToSpawnY));
    }

    private void OnStartCutscene(StartCutsceneRequest request)
    {
        if (_dialogue.IsActive || _cutscene.Active)
            return;

        if (request.InlineScript is not null)
        {
            StartCutscene(request.InlineScript);
            return;
        }

        if (!string.IsNullOrWhiteSpace(request.CutsceneId) &&
            _cutscenes.TryGet(request.CutsceneId, out var script))
        {
            StartCutscene(script);
        }
        else
        {
            _log.Error($"Cutscene not found: '{request.CutsceneId}'");
        }
    }

    private void StartCutscene(CutsceneScript script, bool seamless = false)
    {
        _cutscene.Start(script, seamless);
        if (_scenes.Current is WorldScene world)
            world.BindCutscene(_cutscene);
        // Run the opening instant steps (fade, map, camera, actors) now, so no frame shows the old scene.
        _cutscene.Advance(0f);
        ApplyCutsceneEvents(0f);
        _log.Info($"Cutscene -> {script.Id}");
    }

    private void UpdateCutscene(float dt, bool inputToDialogue = false)
    {
        var confirm = !inputToDialogue &&
                      (_input.WasPressed(Keys.Space) ||
                       _input.WasPressed(Keys.Enter) ||
                       _input.WasPressed(Keys.E) ||
                       _input.WasMousePressed(MouseButton.Left) ||
                       _pad.Intent.Confirm || _pad.Intent.Click);
        var skip = _input.WasPressed(Keys.Escape) || _pad.Intent.Pause;
        if (skip && _cutscene.Script is { Skippable: true } && _dialogue.IsActive)
            _dialogue.Stop();

        _cutscene.Advance(dt, confirmPressed: confirm, skipPressed: skip);
        ApplyCutsceneEvents(dt);

        if (_scenes.Current is WorldScene world)
        {
            if (_cutscene.Active)
                world.UpdateCutsceneVisuals(dt);
            else
                world.BindCutscene(null);
        }

        if (!_cutscene.Active)
        {
            _music?.Planner.ReleaseDuck(1f);
            _soundtrack?.Planner.ReleaseScriptDuck(1f);
        }

        // Straight on to the next story beat, if one is waiting, without dropping the letterbox.
        if (!_cutscene.Active)
        {
            _npcWorld.SyncStoryScheduleMaps(_clock.Hour, _storyState);
            RunStory(seamless: true);
        }
    }

    private void ApplyCutsceneEvents(float dt)
    {
        foreach (var ev in _cutscene.DrainEvents())
        {
            switch (ev)
            {
                case CutsceneMapEvent map:
                    SwitchWorldForCutscene(map.MapId, map.SpawnX, map.SpawnY);
                    break;
                case CutsceneSfxEvent sfx:
                    _sfx?.Play(sfx.SfxId, sfx.Volume, pitch: sfx.Pitch);
                    break;
                case CutsceneFlagEvent flag:
                    if (flag.Value)
                        _dialogueContext.SetFlag(flag.Flag);
                    else
                        _dialogueContext.ClearFlag(flag.Flag);
                    break;
                case CutsceneItemEvent item:
                    _dialogueContext.GiveItem(item.ItemId, item.Count);
                    break;
                case CutscenePlayerMoveEvent move when _scenes.Current is WorldScene pw:
                    pw.ApplyCutscenePlayerMove(move.TileX, move.TileY, move.Facing, move.Moving, dt);
                    break;
                case CutsceneNpcMoveEvent npcMove when _scenes.Current is WorldScene nw:
                    nw.ApplyCutsceneNpcMove(npcMove.NpcId, npcMove.TileX, npcMove.TileY, npcMove.Facing, npcMove.Moving, dt);
                    break;
                case CutsceneTimeEvent or CutsceneDialogueEvent:
                    ApplyStoryCutsceneEvent(ev);
                    break;
                case CutsceneNpcGunEvent gun when _scenes.Current is WorldScene gw:
                    gw.ApplyCutsceneNpcGun(gun.NpcId, gun.Drawn, gun.AimNpc, gun.AimTileX, gun.AimTileY);
                    break;
                case CutsceneShootEvent shot when _scenes.Current is WorldScene sw:
                    sw.ApplyCutsceneShot(shot.FromNpc, shot.TargetNpc, shot.WeaponId, shot.Zone);
                    break;
                case CutsceneMusicEvent music:
                    _music?.Planner.Duck(music.Volume, music.FadeSeconds);
                    _soundtrack?.Planner.ScriptDuck(music.Volume, music.FadeSeconds);
                    break;
            }
        }
    }

    private void SwitchWorldForCutscene(string mapId, int? spawnX, int? spawnY)
    {
        var path = Path.Combine(_mapsDir, $"{mapId}.json");
        try
        {
            var map = MapLoader.LoadFromFile(path, _props.Defs);
            var world = CreateWorldScene(map, spawnX, spawnY);
            CarryLimbs(_scenes.Current as WorldScene, world);
            if (_cutscene.Active)
                world.BindCutscene(_cutscene);
            _scenes.ChangeScene(world);
            _scenes.ApplyPending();
            _mapCache[map.Id] = map;
            SyncLightingFromClock();
            _log.Info($"Cutscene map -> {map.Id}");
        }
        catch (Exception ex)
        {
            _log.Error($"Cutscene map switch failed ({mapId}): {ex.Message}");
        }
    }

    private string OnConsoleCutscene(string[] args)
    {
        if (args.Length >= 3 && string.Equals(args[0], "train", StringComparison.OrdinalIgnoreCase))
        {
            if (!_stations.TryGet(args[1], out var from))
                return $"unknown station: {args[1]}";
            if (!_stations.TryGet(args[2], out var to))
                return $"unknown station: {args[2]}";
            StartCutscene(TrainCutsceneBuilder.Build(from, to, _stations.TrainBetween(from, to)));
            return $"cutscene train {from.Id} -> {to.Id}";
        }

        if (_cutscenes.TryGet(args[0], out var script))
        {
            StartCutscene(script);
            return $"cutscene {script.Id}";
        }

        return $"unknown cutscene: {args[0]}";
    }

    private void StageHarnessCutscene(string spec)
    {
        var parts = spec.Split(':');
        CutsceneScript? script = null;
        var seconds = 1.0f;

        if (parts.Length >= 3 && string.Equals(parts[0], "train", StringComparison.OrdinalIgnoreCase))
        {
            if (_stations.TryGet(parts[1], out var from) && _stations.TryGet(parts[2], out var to))
                script = TrainCutsceneBuilder.Build(from, to, _stations.TrainBetween(from, to));
            if (parts.Length >= 4 && float.TryParse(parts[3], out var t))
                seconds = t;
        }
        else if (parts.Length >= 1 && _cutscenes.TryGet(parts[0], out var found))
        {
            script = found;
            if (parts.Length >= 2 && float.TryParse(parts[1], out var t))
                seconds = t;
        }

        if (script is null)
        {
            _log.Error($"Harness: unknown cutscene '{spec}'");
            return;
        }

        StartCutscene(script);
        const float step = 1f / 60f;
        var remaining = Math.Max(0f, seconds);
        var lineHeld = 0f;
        while (remaining > 0f && _cutscene.Active)
        {
            var dt = Math.Min(step, remaining);
            // Headless: read each line for 0.4s, then move on; close cutscene dialogues straight away.
            if (_dialogue.IsActive)
                _dialogue.Stop();
            lineHeld = _cutscene.ActiveLine is null ? 0f : lineHeld + dt;
            _cutscene.Advance(dt, confirmPressed: lineHeld > 0.4f);
            ApplyCutsceneEvents(dt);
            if (_scenes.Current is WorldScene world)
                world.UpdateCutsceneVisuals(dt);
            remaining -= dt;
        }
    }

    /// <summary>The hour the bed's sleep picker opens on: the last one the player chose this session.</summary>
    private int _lastWakeHour = SleepPlan.DefaultWakeHour;

    private void OnSleep(SleepRequest request)
    {
        if (IsLanGuest)
        {
            // World time is the host's: a guest's nap would be undone by the next clock sync.
            _gameHud.Toast(new HudToast("Only the host can sleep through the night"));
            return;
        }

        ResetLocalWarrant(request.PlayerId);
        var prevDay = _clock.Day;
        var prevHour = _clock.Hour;
        _clock.AdvanceTo(request.WakeHour);
        _npcWorld.SnapToSchedules(_clock.Hour, _storyState);
        SyncSeasonStage();
        AdvanceWeatherOnSleep(prevDay, prevHour);
        SyncLightingFromClock();
        _log.Info($"Player {request.PlayerId} slept until {SleepPlan.Clock((int)request.WakeHour)}");
        AutosaveAfterSleep();
    }

    private WorldScene CreateWorldScene(TileMap map, int? spawnX = null, int? spawnY = null)
    {
        _mapCache[map.Id] = map;
        var world = new WorldScene(
            _sprites,
            _tiles,
            _overlays,
            _props,
            _decals,
            _shadows,
            map,
            _events,
            _npcWorld,
            () => _clock.Hour,
            _weapons,
            _combatConfig,
            _inventory,
            _wallet,
            _items,
            _renderFx,
            _furniture,
            _shops,
            _casino,
            _stations,
            _saveStore.SessionDir,
            spawnX,
            spawnY,
            _ground,
            _sfx,
            _vendors,
            _fishing,
            _factory,
            _aquarium,
            _calendar,
            _weatherSprites,
            () => CurrentWeather,
            () => _lightingSample.Daylight,
            _meleeConfig,
            _throwables)
        {
            AllowKillCast = _mode == GameMode.FreePlay,
            TrainsRunning = () => TrainsRun,
            // Story gating for train lines (the Moscow Express waits for the cut-off will discovery; see stations.json).
            LineOpen = line => _mode == GameMode.FreePlay || _storyState is null || line.Requires.Evaluate(_storyState),
        };
        WireStoryWorld(world);
        WireStacks(world);
        WireLookShops(world);
        WireLanWorld(world);
        WireArena(world);
        world.BindPolice(_police, LookupMap);
        world.LastWakeHour = _lastWakeHour;
        world.WakeHourChosen = h => _lastWakeHour = h;
        return world;
    }

    /// <summary>A lost limb stays lost through doors and map switches (each map builds a fresh player).</summary>
    private static void CarryLimbs(WorldScene? from, WorldScene to)
    {
        if (from is not null)
            to.Player.BodyDamage.SetSeveredLimbs(from.Player.BodyDamage.SeveredLimbs);
    }

    private TileMap? LookupMap(string mapId)
    {
        if (_scenes.Current is WorldScene world &&
            string.Equals(world.Map.Id, mapId, StringComparison.OrdinalIgnoreCase))
            return world.Map;

        if (_mapCache.TryGetValue(mapId, out var cached))
            return cached;

        var path = Path.Combine(_mapsDir, $"{mapId}.json");
        if (!File.Exists(path) || _props is null)
            return null;

        try
        {
            var map = MapLoader.LoadFromFile(path, _props.Defs);
            _mapCache[map.Id] = map;
            return map;
        }
        catch (Exception ex)
        {
            _log.Error($"Map cache load failed ({mapId}): {ex.Message}");
            return null;
        }
    }

    private string OnNpcGoto(string npcId, string placeId)
    {
        if (_npcWorld.TryGotoPlace(npcId, placeId))
            return $"npc {npcId} -> {placeId}";
        return $"npc_goto failed ({npcId}, {placeId})";
    }

    private string OnConsoleSpar(string[] args)
    {
        if (_scenes.Current is not WorldScene world)
            return "spar: enter the world first.";
        var mode = args.Length > 0 ? args[0] : "brawler";
        if (string.Equals(mode, "help", StringComparison.OrdinalIgnoreCase))
            return "usage: spar [brawler|passive|police|clear]";
        return world.SpawnSparringNpc(mode);
    }

    private string OnConsoleNpc(string[] args)
    {
        if (args.Length == 0)
            return "usage: npc debug [on|off] | inspect <id|off> | walk <id> <place> | alert <id> | calm";

        var sub = args[0].ToLowerInvariant();
        switch (sub)
        {
            case "debug":
                _npcDebug.Enabled = args.Length < 2
                    ? !_npcDebug.Enabled
                    : string.Equals(args[1], "on", StringComparison.OrdinalIgnoreCase);
                return $"npc debug {(_npcDebug.Enabled ? "on" : "off")}";
            case "inspect":
                if (args.Length < 2 || string.Equals(args[1], "off", StringComparison.OrdinalIgnoreCase))
                {
                    _npcDebug.InspectedNpcId = null;
                    return "npc inspect off";
                }
                if (_npcWorld.GetAgent(args[1]) is not { } agent)
                    return $"unknown npc: {args[1]}";
                _npcDebug.InspectedNpcId = agent.Entity.Id;
                _overlay.Visible = true;
                var b = agent.Brain;
                return $"{agent.Entity.Id} {b.ActiveGoal}({b.Alert}) @{agent.Entity.MapId} ({agent.Entity.TileX(16)},{agent.Entity.TileY(16)}) reason={b.DebugReason}";
            case "walk":
                if (args.Length < 3)
                    return "usage: npc walk <id> <place>";
                return _npcWorld.TryWalkToPlace(args[1], args[2])
                    ? $"npc {args[1]} walking -> {args[2]}"
                    : $"npc walk failed ({args[1]}, {args[2]})";
            case "alert":
                if (args.Length < 2 || _scenes.Current is not WorldScene aw)
                    return "usage: npc alert <id>";
                return _npcWorld.ForceAlert(args[1], aw.Player.PlayerId,
                    aw.Player.X + Player.BodyWidth * 0.5f, aw.Player.Y + Player.BodyHeight * 0.5f, aw.Map.Id)
                    ? $"alerted {args[1]}"
                    : $"npc alert failed ({args[1]})";
            case "calm":
                _npcWorld.CalmAll();
                return "all npcs calmed";
            default:
                return $"unknown npc subcommand: {sub}";
        }
    }

    private void ReloadRenderFx()
    {
        try
        {
            _renderFx = RenderFxConfig.LoadFromFile(Path.Combine(_dataDir, "render_fx.json"));
            _todLighting = TimeOfDayLighting.LoadFromFile(Path.Combine(_dataDir, "lighting.json"));
            ReloadBackdrops();
            ReloadSeasons();
            ReloadWeather();
            foreach (var (name, enabled) in _harness.FxOverrides)
                _renderFx.ApplyOverride(name, enabled);
            if (_harness.Daylight is { } daylight)
                _clock.SetDaylightOverride(daylight);
            SyncLightingFromClock();
            _shadows.BakePropSilhouettes(_props.Defs.Values, _renderFx.SunDirX, _renderFx.SunDirY, _renderFx.Flatten, _props.CurrentPixels);
            _console.BindRenderFx(_renderFx);
            if (_scenes.Current is WorldScene world)
                world.RebakeGroundFx(_renderFx);
            _log.Info("Reloaded render_fx.json + lighting.json");
        }
        catch (Exception ex)
        {
            _log.Error($"render_fx reload failed: {ex.Message}");
        }
    }

    private void OnRenderFxChanged()
    {
        SyncLightingFromClock();
        if (_scenes.Current is WorldScene world)
            world.RebakeGroundFx(_renderFx);
    }

    private PlayerIntent BuildGameplayIntent()
    {
        float aimX = 0f;
        float aimY = 0f;
        var allowFire = false;
        var virtualX = 0f;
        var virtualY = 0f;
        var pointerActive = false;

        if (_scenes.Current is WorldScene world && IsActive)
        {
            var inside = TryPointerVirtual(out var vx, out var vy, out _);
            if (inside)
            {
                virtualX = vx;
                virtualY = vy;
                world.TryVirtualToWorld(virtualX, virtualY, out aimX, out aimY);
                allowFire = true;
                pointerActive = true;
            }
            else if (world.ShowCrosshair)
            {
                // In letterbox bars during free-roam, clamp the crosshair to the game edge
                // instead of snapping it to (0,0) or hiding the only visible pointer.
                virtualX = Math.Clamp(vx, 0f, VirtualWidth - 1f);
                virtualY = Math.Clamp(vy, 0f, VirtualHeight - 1f);
                world.TryVirtualToWorld(virtualX, virtualY, out aimX, out aimY);
                pointerActive = true;
            }
        }

        else if (_scenes.Current is DesktopScene && IsActive)
        {
            var inside = TryPointerVirtual(out var dvx, out var dvy, out _);
            if (inside)
            {
                virtualX = dvx;
                virtualY = dvy;
                pointerActive = true;
            }
        }

        return PlayerInput.FromDevices(
            _input,
            aimX,
            aimY,
            allowFire,
            playerId: 0,
            pointerX: virtualX,
            pointerY: virtualY,
            pointerActive: pointerActive,
            pad: _pad.Intent);
    }

    private void OnStartDialogue(StartDialogueRequest request)
    {
        if (_dialogue.IsActive)
            return;

        try
        {
            // Dialogue files are named by character; map dialogue id -> file via convention.
            var file = ResolveDialogueFile(request.DialogueId);
            var graph = DialogueLoader.LoadFromFile(file);
            _dialogue.Start(graph, _dialogueContext);
            _talkingNpcId = string.IsNullOrWhiteSpace(request.NpcId) ? null : request.NpcId;
            _dialogueUi.SpeakerEn = request.SpeakerEn;
            _dialogueUi.ColorKey = request.ColorKey;
            _dialogueUi.PortraitStem = request.PortraitStem;
            _dialogueUi.ResetSelection();
            _sfx?.Play(WorldSfx.DialogueOpen);
            _sfx?.Play(WorldSfx.DialogueVoice, pitch: WorldSfx.VoicePitch(request.SpeakerEn));
            _log.Info($"Dialogue start {graph.Id}");
        }
        catch (Exception ex)
        {
            _log.Error($"Dialogue failed ({request.DialogueId}): {ex.Message}");
        }
    }

    private string ResolveDialogueFile(string dialogueId) => dialogueId switch
    {
        "nina_intro" => Path.Combine(_dialogueDir, "babushka_nina.json"),
        "ivan_shop" => Path.Combine(_dialogueDir, "shopkeeper_ivan.json"),
        "olga_bar" => Path.Combine(_dialogueDir, "bartender_olga.json"),
        "conductor_pavel" => Path.Combine(_dialogueDir, "conductor_pavel.json"),
        "neighbor_lena" => Path.Combine(_dialogueDir, "neighbor_lena.json"),
        "mechanic_sergei" => Path.Combine(_dialogueDir, "mechanic_sergei.json"),
        _ => Path.Combine(_dialogueDir, $"{dialogueId}.json")
    };

    private void OnTextInput(object? sender, TextInputEventArgs e) =>
        _console.HandleTextInput(e);

    private Rectangle GetLetterboxDestination()
    {
        var r = PointerMap.Letterbox(
            GraphicsDevice.PresentationParameters.BackBufferWidth,
            GraphicsDevice.PresentationParameters.BackBufferHeight,
            VirtualWidth,
            VirtualHeight);
        return new Rectangle(r.X, r.Y, r.Width, r.Height);
    }
}
