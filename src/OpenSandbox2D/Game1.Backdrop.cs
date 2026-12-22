using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Backdrop;
using OpenSandbox2D.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D;

/// <summary>Sky and mountain backdrops behind maps that have a horizon (content/data/backdrops.json).</summary>
public partial class Game1
{
    private BackdropRenderer? _backdrops;

    private void LoadBackdrops()
    {
        var catalog = BackdropCatalog.LoadFromFile(Path.Combine(_dataDir, "backdrops.json"));
        _backdrops = new BackdropRenderer(GraphicsDevice, catalog, _sprites.WhitePixel, VirtualWidth, VirtualHeight);
        if (_ground is not null)
            _ground.Backdrops = catalog;
        _log.Info($"Backdrops: {catalog.Defs.Count}");
    }

    private void ReloadBackdrops()
    {
        if (_backdrops is null)
            return;
        var catalog = BackdropCatalog.LoadFromFile(Path.Combine(_dataDir, "backdrops.json"));
        _backdrops.Reload(catalog);
        if (_ground is not null)
            _ground.Backdrops = catalog;
    }

    /// <summary>A map with its sky on screen clears to transparent, so the backdrop can go in behind.</summary>
    private Color WorldClearColor() =>
        _scenes.Current is WorldScene world && _backdrops?.Shows(world.Map, world.Camera.Y) == true
            ? Color.Transparent
            : Palette.Black;

    /// <summary>After lighting, before overlays and fades: fill the world's transparent sky.</summary>
    private void DrawBackdropBehindWorld()
    {
        if (_backdrops is null || _scenes.Current is not WorldScene world)
            return;
        _backdrops.DrawBehind(
            _spriteBatch,
            _sceneTarget,
            world.Map,
            world.Camera.X,
            world.Camera.Y,
            SeasonalLightingHour(_clock.Hour),
            _lightAnimTime,
            CurrentWeather);
    }

    /// <summary>Map tab bake: the sky at noon behind one chunk of the overview.</summary>
    private void DrawBackdropForOverview(WorldScene world, RenderTarget2D chunk)
    {
        if (_backdrops is null || world.Map.Backdrop is null)
            return;
        _backdrops.DrawBehind(_spriteBatch, chunk, world.Map, world.Camera.X, world.Camera.Y, hour: 12f, seconds: 0f);
    }
}
