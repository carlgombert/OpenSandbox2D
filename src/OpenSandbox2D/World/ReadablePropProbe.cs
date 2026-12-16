using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.World;

/// <summary>Pure proximity checks for readable map props (no MonoGame types).</summary>
public static class ReadablePropProbe
{
    /// <summary>
    /// True when the player AABB is within <paramref name="pad"/> pixels of the prop sprite
    /// (or a small feet box when no def is available).
    /// </summary>
    public static bool IsNear(
        MapProp prop,
        PropDef? def,
        float playerX,
        float playerY,
        float playerW,
        float playerH,
        float pad = 10f,
        bool requireReadable = true)
    {
        if (requireReadable && !prop.Readable)
            return false;

        float left, top, width, height;
        if (def is not null)
        {
            left = prop.X - def.AnchorX - pad;
            top = prop.Y - def.AnchorY - pad;
            width = def.Width + pad * 2f;
            height = def.Height + pad * 2f;
        }
        else
        {
            left = prop.X - 8f - pad;
            top = prop.Y - 16f - pad;
            width = 16f + pad * 2f;
            height = 16f + pad * 2f;
        }

        return playerX < left + width &&
               playerX + playerW > left &&
               playerY < top + height &&
               playerY + playerH > top;
    }

    public static MapProp? FindNearest(
        IEnumerable<MapProp> props,
        Func<string, PropDef?> lookup,
        float playerX,
        float playerY,
        float playerW,
        float playerH,
        float pad = 10f)
    {
        MapProp? best = null;
        var bestDist = float.MaxValue;
        var pcx = playerX + playerW / 2f;
        var pcy = playerY + playerH / 2f;

        foreach (var prop in props)
        {
            if (!prop.Readable)
                continue;
            var def = lookup(prop.PropId);
            if (!IsNear(prop, def, playerX, playerY, playerW, playerH, pad))
                continue;

            var dx = prop.X - pcx;
            var dy = prop.Y - pcy;
            var dist = dx * dx + dy * dy;
            if (dist >= bestDist)
                continue;
            bestDist = dist;
            best = prop;
        }

        return best;
    }

    public static MapProp? FindNearestUsable(
        IEnumerable<MapProp> props,
        Func<string, PropDef?> lookup,
        string use,
        float playerX,
        float playerY,
        float playerW,
        float playerH,
        float pad = 10f)
    {
        MapProp? best = null;
        var bestDist = float.MaxValue;
        var pcx = playerX + playerW / 2f;
        var pcy = playerY + playerH / 2f;

        foreach (var prop in props)
        {
            if (!string.Equals(prop.Use, use, StringComparison.OrdinalIgnoreCase))
                continue;
            var def = lookup(prop.PropId);
            if (!IsNear(prop, def, playerX, playerY, playerW, playerH, pad, requireReadable: false))
                continue;

            var dx = prop.X - pcx;
            var dy = prop.Y - pcy;
            var dist = dx * dx + dy * dy;
            if (dist >= bestDist)
                continue;
            bestDist = dist;
            best = prop;
        }

        return best;
    }
}
