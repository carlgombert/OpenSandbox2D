using FreeTown.Core;
using FreeTown.Debug;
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

    private SpriteFactory _sprites = null!;
    private PixelFont _font = null!;
    private DebugOverlay _overlay = null!;
    private DebugConsole _console = null!;
    private ScreenshotService _screenshots = null!;
    private GameLog _log = null!;
    private string _repoRoot = "";
    private string _mapsDir = "";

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
        var logPath = Path.Combine(_repoRoot, "logs", "game.log");
        var shotDir = Path.Combine(_repoRoot, "screenshots");
        _log = new GameLog(logPath);
        _log.Info("Game starting");

        _sprites = new SpriteFactory(GraphicsDevice);
        _font = new PixelFont(_sprites.WhitePixel);
        _overlay = new DebugOverlay(_font, _scenes);
        _console = new DebugConsole(_font, _sprites.WhitePixel, _log, _timeScale);
        _screenshots = new ScreenshotService(GraphicsDevice, shotDir, _log);

        _events.Subscribe<MapChangeRequest>(OnMapChangeRequest);
        _scenes.ChangeScene(new TitleScene(_sprites, _font, _events));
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
                Exit();
        }

        _console.Update(_input);
        _overlay.Update(gameTime);

        var intent = _console.IsOpen
            ? PlayerIntent.None(0)
            : PlayerInput.FromKeyboard(_input, playerId: 0);
        var frame = new FrameInput(intent);

        var scaled = new GameTime(
            gameTime.TotalGameTime,
            TimeSpan.FromSeconds(_timeScale.ScaleDelta((float)gameTime.ElapsedGameTime.TotalSeconds)));

        _scenes.Update(scaled, in frame);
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

        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _events.Unsubscribe<MapChangeRequest>(OnMapChangeRequest);
        Window.TextInput -= OnTextInput;
        _sceneTarget.Dispose();
        base.UnloadContent();
    }

    private void OnMapChangeRequest(MapChangeRequest request)
    {
        var path = Path.Combine(_mapsDir, $"{request.MapId}.json");
        try
        {
            var map = MapLoader.LoadFromFile(path);
            _scenes.ChangeScene(new WorldScene(
                _sprites,
                _font,
                map,
                _events,
                request.SpawnX,
                request.SpawnY));
            _log.Info($"Scene -> World ({map.Id}) spawn {request.SpawnX},{request.SpawnY}");
        }
        catch (Exception ex)
        {
            _log.Error($"Map change failed ({request.MapId}): {ex.Message}");
        }
    }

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
