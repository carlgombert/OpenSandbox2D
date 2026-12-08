using FreeTown.Combat;
using FreeTown.Core;
using FreeTown.Debug;
using FreeTown.Dialogue;
using FreeTown.Economy;
using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.Scenes;
using FreeTown.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FreeTown;

public class Game1 : Game
{
    public const int VirtualWidth = 480;
    public const int VirtualHeight = 270;

    private readonly GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch = null!;
    private RenderTarget2D _sceneTarget = null!;

    private readonly SceneManager _scenes = new();
    private readonly EventBus _events = new();
    private readonly Input _input = new();
    private readonly TimeScale _timeScale = new();
    private readonly Inventory _inventory = new();
    private readonly DialogueRunner _dialogue = new();

    private SpriteFactory _sprites = null!;
    private PixelFont _pixelFont = null!;
    private GameFont _gameFont = null!;
    private DialogueUi _dialogueUi = null!;
    private PlayerDialogueContext _dialogueContext = null!;
    private DebugOverlay _overlay = null!;
    private DebugConsole _console = null!;
    private ScreenshotService _screenshots = null!;
    private GameLog _log = null!;
    private IReadOnlyList<Npc> _npcs = Array.Empty<Npc>();
    private IReadOnlyDictionary<string, Weapon> _weapons = new Dictionary<string, Weapon>();
    private string _repoRoot = "";
    private string _mapsDir = "";
    private string _dialogueDir = "";

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "Свободный Город / Free Town";
        Window.AllowUserResizing = true;
        _graphics.PreferredBackBufferWidth = VirtualWidth * 3;
        _graphics.PreferredBackBufferHeight = VirtualHeight * 3;
    }

    protected override void Initialize()
    {
        base.Initialize();
        Window.TextInput += OnTextInput;
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _sceneTarget = new RenderTarget2D(
            GraphicsDevice,
            VirtualWidth,
            VirtualHeight,
            false,
            SurfaceFormat.Color,
            DepthFormat.None);

        _repoRoot = FindRepoRoot();
        _mapsDir = Path.Combine(_repoRoot, "content", "maps");
        _dialogueDir = Path.Combine(_repoRoot, "content", "dialogue");
        var dataDir = Path.Combine(_repoRoot, "content", "data");
        var logPath = Path.Combine(_repoRoot, "logs", "game.log");
        var shotDir = Path.Combine(_repoRoot, "screenshots");
        _log = new GameLog(logPath);
        _log.Info("Game starting");

        Palette.Load(Path.Combine(dataDir, "palette.json"));
        TileColors.Load(Path.Combine(dataDir, "tile_kinds.json"));
        _log.Info($"Palette colors: {Palette.Names.Count}; tile kinds: {TileColors.Kinds.Count}");

        _sprites = new SpriteFactory(GraphicsDevice);
        _pixelFont = new PixelFont(_sprites.WhitePixel);
        var fontPath = Path.Combine(_repoRoot, "content", "fonts", "NotoSans-Regular.ttf");
        _gameFont = new GameFont(GraphicsDevice, fontPath);
        _dialogueUi = new DialogueUi(_gameFont, _sprites.WhitePixel);
        _dialogueContext = new PlayerDialogueContext(_inventory);
        _inventory.Give("bread", 1);
        _dialogueContext.SetStat("intimidation", 0);

        _npcs = NpcCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "npcs.json"));
        _weapons = WeaponCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "weapons.json"));
        if (!_weapons.ContainsKey("pistol") || !_weapons.ContainsKey("shotgun") || !_weapons.ContainsKey("rifle"))
            throw new InvalidDataException("weapons.json must define pistol, shotgun, and rifle.");

        _overlay = new DebugOverlay(_pixelFont, _scenes);
        _console = new DebugConsole(_pixelFont, _sprites.WhitePixel, _log, _timeScale);
        _screenshots = new ScreenshotService(GraphicsDevice, shotDir, _log);

        _events.Subscribe<MapChangeRequest>(OnMapChangeRequest);
        _events.Subscribe<StartDialogueRequest>(OnStartDialogue);
        _scenes.ChangeScene(new TitleScene(_sprites, _pixelFont, _events));
        _log.Info("Scene -> Title");
    }

    protected override void Update(GameTime gameTime)
    {
        _input.Update();

        if (_input.WasPressed(Keys.OemTilde) || _input.WasPressed(Keys.Oem8))
            _console.Toggle();

        if (!_console.IsOpen)
        {
            if (_input.WasPressed(Keys.F1))
                _overlay.Visible = !_overlay.Visible;

            if (_input.WasPressed(Keys.F2))
                _screenshots.Capture();

            if (_input.WasPressed(Keys.Escape))
            {
                if (_dialogue.IsActive)
                    _dialogue.Stop();
                else
                    Exit();
            }
        }

        _console.Update(_input);
        _overlay.Update(gameTime);

        if (_dialogue.IsActive && !_console.IsOpen)
        {
            UpdateDialogueInput();
        }
        else
        {
            var intent = _console.IsOpen
                ? PlayerIntent.None(0)
                : BuildGameplayIntent();
            var frame = new FrameInput(intent);

            var scaled = new GameTime(
                gameTime.TotalGameTime,
                TimeSpan.FromSeconds(_timeScale.ScaleDelta((float)gameTime.ElapsedGameTime.TotalSeconds)));

            _scenes.Update(scaled, in frame);
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.SetRenderTarget(_sceneTarget);
        GraphicsDevice.Clear(Palette.Black);

        _spriteBatch.Begin(
            samplerState: SamplerState.PointClamp,
            blendState: BlendState.AlphaBlend);

        _scenes.Draw(_spriteBatch);

        Point? tile = _scenes.Current is WorldScene world ? world.PlayerTile : null;
        _overlay.Draw(_spriteBatch, VirtualWidth, VirtualHeight, tile);
        _console.Draw(_spriteBatch, VirtualWidth, VirtualHeight);

        _spriteBatch.End();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Palette.Black);

        var dest = GetLetterboxDestination();
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        _spriteBatch.Draw(_sceneTarget, dest, Color.White);
        _spriteBatch.End();

        // Dialogue TTF is drawn in screen space so it is not crushed by PointClamp upscale.
        if (_dialogue.IsActive)
        {
            _spriteBatch.Begin(
                samplerState: SamplerState.LinearClamp,
                blendState: BlendState.AlphaBlend);
            _dialogueUi.Draw(_spriteBatch, _dialogue, dest);
            _spriteBatch.End();
        }

        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _events.Unsubscribe<MapChangeRequest>(OnMapChangeRequest);
        _events.Unsubscribe<StartDialogueRequest>(OnStartDialogue);
        Window.TextInput -= OnTextInput;
        _gameFont.Dispose();
        _sceneTarget.Dispose();
        base.UnloadContent();
    }

    private void UpdateDialogueInput()
    {
        var choices = _dialogue.VisibleChoices;
        if (_input.WasPressed(Keys.Up) || _input.WasPressed(Keys.W))
            _dialogueUi.MoveSelection(-1, choices.Count);
        if (_input.WasPressed(Keys.Down) || _input.WasPressed(Keys.S))
            _dialogueUi.MoveSelection(1, choices.Count);

        for (var i = 0; i < Math.Min(9, choices.Count); i++)
        {
            var key = Keys.D1 + i;
            if (_input.WasPressed(key) || _input.WasPressed(Keys.NumPad1 + i))
            {
                _dialogueUi.SetSelection(i, choices.Count);
                _dialogue.Choose(i);
                return;
            }
        }

        if (_input.WasPressed(Keys.Enter) || _input.WasPressed(Keys.Space))
            _dialogue.Choose(_dialogueUi.SelectedIndex);
    }

    private void OnMapChangeRequest(MapChangeRequest request)
    {
        if (_dialogue.IsActive)
            return;

        var path = Path.Combine(_mapsDir, $"{request.MapId}.json");
        try
        {
            var map = MapLoader.LoadFromFile(path);
            _scenes.ChangeScene(new WorldScene(
                _sprites,
                _pixelFont,
                map,
                _events,
                _npcs,
                _weapons,
                _inventory,
                request.SpawnX,
                request.SpawnY));
            _log.Info($"Scene -> World ({map.Id}) spawn {request.SpawnX},{request.SpawnY} npcs={_npcs.Count}");
        }
        catch (Exception ex)
        {
            _log.Error($"Map change failed ({request.MapId}): {ex.Message}");
        }
    }

    private PlayerIntent BuildGameplayIntent()
    {
        var dest = GetLetterboxDestination();
        var mouse = _input.MouseState;
        float aimX = 0f;
        float aimY = 0f;
        var allowFire = false;

        if (_scenes.Current is WorldScene world &&
            dest.Width > 0 &&
            dest.Contains(mouse.X, mouse.Y))
        {
            var virtualX = (mouse.X - dest.X) * (VirtualWidth / (float)dest.Width);
            var virtualY = (mouse.Y - dest.Y) * (VirtualHeight / (float)dest.Height);
            world.TryVirtualToWorld(virtualX, virtualY, out aimX, out aimY);
            allowFire = true;
        }

        return PlayerInput.FromDevices(_input, aimX, aimY, allowFire, playerId: 0);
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
            _dialogueUi.SpeakerRu = request.SpeakerRu;
            _dialogueUi.SpeakerEn = request.SpeakerEn;
            _dialogueUi.ColorKey = request.ColorKey;
            _dialogueUi.ResetSelection();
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
        _ => Path.Combine(_dialogueDir, $"{dialogueId}.json")
    };

    private void OnTextInput(object? sender, TextInputEventArgs e) =>
        _console.HandleTextInput(e);

    private Rectangle GetLetterboxDestination()
    {
        var backW = GraphicsDevice.PresentationParameters.BackBufferWidth;
        var backH = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var scale = Math.Max(1, Math.Min(backW / VirtualWidth, backH / VirtualHeight));
        var w = VirtualWidth * scale;
        var h = VirtualHeight * scale;
        var x = (backW - w) / 2;
        var y = (backH - h) / 2;
        return new Rectangle(x, y, w, h);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "FreeTown.sln")) ||
                File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
                return dir.FullName;
            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
