namespace OpenSandbox2D.Rendering;

/// <summary>
/// Picks a ground fill variant index for a cell.
/// Index 0 = base fill (~60%); 1..variantCount share the rest.
/// Orthogonal neighbors never share the same index.
/// Call in scanline order (or pass neighbor picks) — no recursive grid walk.
/// </summary>
public static class TileVariant
{
    public const int BaseWeightPercent = 60;
    public const int NoNeighbor = int.MinValue;

    /// <param name="variantCount">Number of non-base variants (e.g. 4 → indices 0..4).</param>
    public static int Pick(
        string mapId,
        int x,
        int y,
        int variantCount,
        int westVariant = NoNeighbor,
        int northVariant = NoNeighbor)
    {
        if (variantCount < 0)
            throw new ArgumentOutOfRangeException(nameof(variantCount));
        if (variantCount == 0)
            return 0;

        var options = variantCount + 1;
        var h = StableHash.Of(mapId, x, y);
        var roll = (int)(h % 100);
        int preferred;
        if (roll < BaseWeightPercent)
            preferred = 0;
        else
        {
            var rest = h / 100u;
            preferred = 1 + (int)(rest % (uint)variantCount);
        }

        // Base (0) may repeat; non-base variants must not match an orthogonal neighbor's pick.
        for (var i = 0; i < options; i++)
        {
            var candidate = (preferred + i) % options;
            if (candidate == 0)
                return 0;
            if (candidate != westVariant && candidate != northVariant)
                return candidate;
        }

        return 0;
    }

    /// <summary>Fills a width×height buffer in scanline order.</summary>
    public static void BakeGrid(string mapId, int width, int height, int variantCount, int[] dest)
    {
        if (dest.Length < width * height)
            throw new ArgumentException("dest too small.");

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var west = x > 0 ? dest[y * width + (x - 1)] : NoNeighbor;
                var north = y > 0 ? dest[(y - 1) * width + x] : NoNeighbor;
                dest[y * width + x] = Pick(mapId, x, y, variantCount, west, north);
            }
        }
    }

    /// <summary>Def id for a fill fallback + variant index (0 → base, 1 → base_v2, …).</summary>
    public static string DefId(string baseFillId, int variantIndex)
    {
        if (variantIndex <= 0)
            return baseFillId;
        return $"{baseFillId}_v{variantIndex + 1}";
    }
}
