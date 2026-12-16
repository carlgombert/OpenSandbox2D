namespace OpenSandbox2D.Rendering;

/// <summary>Procedural ellipse alpha mask (pure). Centered in the buffer.</summary>
public static class BlobShadow
{
    /// <summary>Returns row-major alpha 0..255 for an ellipse inscribed in width×height.</summary>
    public static byte[] BakeEllipse(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException("Blob size must be > 0.");

        var data = new byte[width * height];
        var cx = (width - 1) * 0.5f;
        var cy = (height - 1) * 0.5f;
        var rx = Math.Max(0.5f, width * 0.5f);
        var ry = Math.Max(0.5f, height * 0.5f);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var nx = (x - cx) / rx;
                var ny = (y - cy) / ry;
                var d = nx * nx + ny * ny;
                if (d > 1f)
                    continue;

                // Soft edge: full in center, falloff near rim.
                var a = 1f - d;
                a = a * a;
                data[y * width + x] = (byte)Math.Clamp((int)(a * 255f), 0, 255);
            }
        }

        return data;
    }
}
