using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Debug;

public sealed class ScreenshotService
{
    private readonly GraphicsDevice _device;
    private readonly string _directory;
    private readonly GameLog _log;

    public ScreenshotService(GraphicsDevice device, string directory, GameLog log)
    {
        _device = device;
        _directory = directory;
        _log = log;
        Directory.CreateDirectory(directory);
    }

    public string Capture()
    {
        var w = _device.PresentationParameters.BackBufferWidth;
        var h = _device.PresentationParameters.BackBufferHeight;
        var data = new Color[w * h];
        _device.GetBackBufferData(data);

        var path = Path.Combine(_directory, $"shot_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
        using var texture = new Texture2D(_device, w, h);
        texture.SetData(data);
        using var stream = File.OpenWrite(path);
        texture.SaveAsPng(stream, w, h);
        _log.Info($"Screenshot saved: {path}");
        return path;
    }
}
