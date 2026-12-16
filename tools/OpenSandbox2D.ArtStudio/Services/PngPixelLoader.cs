using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenSandbox2D.Art;

namespace OpenSandbox2D.ArtStudio.Services;

public static class PngPixelLoader
{
    public static (Bitmap Bitmap, Rgba[] Pixels, int Width, int Height) Load(string path)
    {
        var bitmap = new Bitmap(path);
        var w = bitmap.PixelSize.Width;
        var h = bitmap.PixelSize.Height;
        if (w <= 0 || h <= 0)
        {
            bitmap.Dispose();
            throw new InvalidDataException($"PNG has invalid size {w}×{h}.");
        }

        var pixels = new Rgba[w * h];
        using var wb = new WriteableBitmap(
            bitmap.PixelSize,
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Unpremul);
        using (var fb = wb.Lock())
        {
            bitmap.CopyPixels(fb, AlphaFormat.Unpremul);
            var rowBytes = fb.RowBytes;
            var buffer = new byte[rowBytes * h];
            Marshal.Copy(fb.Address, buffer, 0, buffer.Length);
            for (var y = 0; y < h; y++)
            {
                var rowOffset = y * rowBytes;
                for (var x = 0; x < w; x++)
                {
                    var i = rowOffset + x * 4;
                    var b = buffer[i];
                    var g = buffer[i + 1];
                    var r = buffer[i + 2];
                    var a = buffer[i + 3];
                    pixels[y * w + x] = new Rgba(r, g, b, a);
                }
            }
        }

        return (bitmap, pixels, w, h);
    }
}
