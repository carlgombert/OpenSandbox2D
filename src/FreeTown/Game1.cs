using FreeTown.Core;
using FreeTown.Debug;
using FreeTown.Rendering;
using FreeTown.Scenes;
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

        var root = FindRepoRoot();
        var logPath = Path.Combine(root, "logs", "game.log");
        var shotDir = Path.Combine(root, "screenshots");
        _log = new GameLog(logPath);
        _log.Info("Game starting");

        _sprites = new SpriteFactory(GraphicsDevice);
        _font = new PixelFont(_sprites.WhitePixel);
        _overlay = new DebugOverlay(_font, _scenes);
        _console = new DebugConsole(_font, _sprites.WhitePixel, _log, _timeScale);
        _screenshots = new ScreenshotService(GraphicsDevice, shotDir, _log);

        _scenes.ChangeScene(new TitleScene(_sprites, _font));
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

        var scaled = new GameTime(
            gameTime.TotalGameTime,
            TimeSpan.FromSeconds(_timeScale.ScaleDelta((float)gameTime.ElapsedGameTime.TotalSeconds)));

        _scenes.Update(scaled);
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
        _overlay.Draw(_spriteBatch, VirtualWidth, VirtualHeight, playerTile: null);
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
        Window.TextInput -= OnTextInput;
        _sceneTarget.Dispose();
        base.UnloadContent();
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
