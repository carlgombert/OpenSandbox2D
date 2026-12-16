namespace OpenSandbox2D.Art;

/// <summary>Crop + downsample a source RGBA buffer into a palette-index clipboard.</summary>
public static class ImagePixelImport
{
    public static PixelClipboard ToClipboard(
        Rgba[] source,
        int sourceWidth,
        int sourceHeight,
        int cropX,
        int cropY,
        int cropWidth,
        int cropHeight,
        int targetSize,
        PaletteTable palette)
    {
        if (source.Length != sourceWidth * sourceHeight)
            throw new ArgumentException("Source buffer size mismatch.", nameof(source));
        if (sourceWidth <= 0 || sourceHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(sourceWidth));
        if (targetSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetSize));

        var crop = ClampCrop(cropX, cropY, cropWidth, cropHeight, sourceWidth, sourceHeight);
        var sampled = DownsampleArea(
            source, sourceWidth, crop.X, crop.Y, crop.Width, crop.Height, targetSize);
        return QuantizeToClipboard(sampled, targetSize, palette);
    }

    public static (int X, int Y, int Width, int Height) ClampCrop(
        int cropX, int cropY, int cropWidth, int cropHeight, int sourceWidth, int sourceHeight)
    {
        var width = Math.Clamp(cropWidth, 1, sourceWidth);
        var height = Math.Clamp(cropHeight, 1, sourceHeight);
        var x = Math.Clamp(cropX, 0, sourceWidth - width);
        var y = Math.Clamp(cropY, 0, sourceHeight - height);
        return (x, y, width, height);
    }

    public static Rgba[] DownsampleArea(
        Rgba[] source,
        int sourceWidth,
        int cropX,
        int cropY,
        int cropWidth,
        int cropHeight,
        int targetSize)
    {
        var result = new Rgba[targetSize * targetSize];
        for (var ty = 0; ty < targetSize; ty++)
        for (var tx = 0; tx < targetSize; tx++)
        {
            var x0 = cropX + tx * cropWidth / targetSize;
            var y0 = cropY + ty * cropHeight / targetSize;
            var x1 = cropX + (tx + 1) * cropWidth / targetSize;
            var y1 = cropY + (ty + 1) * cropHeight / targetSize;
            if (x1 <= x0) x1 = x0 + 1;
            if (y1 <= y0) y1 = y0 + 1;

            // Average opaque samples only so transparent PNG areas don't bleed the
            // primary color into the reduced clipboard (filled unerasaable background).
            long sumR = 0, sumG = 0, sumB = 0, sumA = 0;
            var count = 0;
            var opaque = 0;
            for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var p = source[y * sourceWidth + x];
                sumA += p.A;
                count++;
                if (p.A < 128)
                    continue;
                sumR += p.R;
                sumG += p.G;
                sumB += p.B;
                opaque++;
            }

            if (count == 0 || opaque == 0 || sumA / count < 128)
            {
                result[ty * targetSize + tx] = Rgba.Transparent;
                continue;
            }

            result[ty * targetSize + tx] = new Rgba(
                (byte)(sumR / opaque),
                (byte)(sumG / opaque),
                (byte)(sumB / opaque),
                (byte)(sumA / count));
        }

        return result;
    }

    public static PixelClipboard QuantizeToClipboard(Rgba[] pixels, int size, PaletteTable palette)
    {
        if (pixels.Length != size * size)
            throw new ArgumentException("Pixel buffer size mismatch.", nameof(pixels));

        var nameToChar = new Dictionary<string, char>(StringComparer.Ordinal);
        var charMap = new Dictionary<char, string> { ['.'] = "" };
        var cells = new char[size * size];
        using var next = CharGrid.AllCandidateChars().GetEnumerator();

        char Alloc(string? name, byte r, byte g, byte b, byte a)
        {
            if (string.IsNullOrEmpty(name))
                return '.';
            if (nameToChar.TryGetValue(name, out var existing))
                return existing;

            while (next.MoveNext())
            {
                var ch = next.Current;
                if (ch == '.' || charMap.ContainsKey(ch))
                    continue;
                charMap[ch] = name;
                nameToChar[name] = ch;
                return ch;
            }

            // Safety net: fold into the nearest already-used palette color.
            var folded = palette.NearestName(r, g, b, a, nameToChar.Keys)
                         ?? nameToChar.Keys.First();
            return nameToChar[folded];
        }

        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            var name = palette.NearestName(p.R, p.G, p.B, p.A);
            cells[i] = Alloc(name, p.R, p.G, p.B, p.A);
        }

        return new PixelClipboard(size, size, cells, charMap);
    }
}
