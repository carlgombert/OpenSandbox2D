using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Debug;

public sealed class ScreenshotService
{
    private readonly GraphicsDevice _device;
    private readonly string _directory;
    private readonly GameLog? _log;

    public ScreenshotService(GraphicsDevice device, string directory, GameLog? log = null)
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
        SaveColors(path, w, h, data);
        return path;
    }

    /// <summary>Saves a render target as PNG. Scale &gt; 1 upscales with nearest-neighbor (point sampling).</summary>
    public string SaveRenderTarget(RenderTarget2D target, string path, int scale = 1)
    {
        scale = Math.Max(1, scale);
        var w = target.Width;
        var h = target.Height;
        var data = new Color[w * h];
        target.GetData(data);

        if (scale == 1)
        {
            SaveColors(path, w, h, data);
            return Path.GetFullPath(path);
        }

        var sw = w * scale;
        var sh = h * scale;
        var scaled = new Color[sw * sh];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var c = data[y * w + x];
                for (var dy = 0; dy < scale; dy++)
                {
                    var row = (y * scale + dy) * sw;
                    for (var dx = 0; dx < scale; dx++)
                        scaled[row + x * scale + dx] = c;
                }
            }
        }

        SaveColors(path, sw, sh, scaled);
        return Path.GetFullPath(path);
    }

    public void SaveColors(string path, int width, int height, Color[] data)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var texture = new Texture2D(_device, width, height);
        texture.SetData(data);
        using var stream = File.Create(path);
        texture.SaveAsPng(stream, width, height);
        var message = $"Screenshot saved: {Path.GetFullPath(path)}";
        _log?.Info(message);
        Console.WriteLine(message);
    }
}
