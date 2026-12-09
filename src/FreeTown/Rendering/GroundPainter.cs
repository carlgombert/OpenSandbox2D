using Microsoft.Xna.Framework;

namespace FreeTown.Rendering;

/// <summary>Pixel grid used as a material / wall-face source.</summary>
public sealed record GroundTexture(int Width, int Height, Color[] Pixels)
{
    public Color At(int x, int y)
    {
        var tx = ((x % Width) + Width) % Width;
        var ty = ((y % Height) + Height) % Height;
        return Pixels[ty * Width + tx];
    }
}

/// <summary>
/// Paints a whole map's ground into one pixel buffer (map pixel resolution).
/// Soft terrains meet along noise-warped organic borders; higher terrain shows
/// a 3/4 edge face and grass fringe over lower terrain; water gets banks and
/// foam; interior walls get a tall face above the floor and a dark cap elsewhere.
/// Pure computation: no GPU. Every color comes from a texture or the palette.
/// </summary>
public sealed class GroundPainter
{
    private const short WallMark = -1;
    private const short Flat = -2;

    private readonly GroundConfig _cfg;
    private readonly List<GroundMaterial> _mats = new();
    private readonly List<GroundTexture[]> _matTex = new();
    private readonly short[] _matByTile = new short[1024];
    private readonly Dictionary<int, GroundTexture> _wallFaces = new();
    private readonly GroundTexture? _rail;
    private readonly int _doorTile;

    public GroundPainter(GroundConfig cfg, Func<string, GroundTexture?> lookup)
    {
        _cfg = cfg;
        _doorTile = cfg.DoorTile;
        Array.Fill(_matByTile, Flat);
        var index = new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in cfg.Materials.Values)
        {
            var tex = m.Textures
                .Select(lookup)
                .Where(t => t is not null)
                .Cast<GroundTexture>()
                .ToArray();
            if (tex.Length == 0)
                continue;
            index[m.Key] = (short)_mats.Count;
            _mats.Add(m);
            _matTex.Add(tex);
        }

        foreach (var (tile, key) in cfg.Tiles)
        {
            if (tile >= 0 && tile < _matByTile.Length && index.TryGetValue(key, out var mi))
                _matByTile[tile] = mi;
        }

        foreach (var (tile, sprite) in cfg.Walls)
        {
            if (lookup(sprite) is { } face && tile >= 0 && tile < _matByTile.Length)
            {
                _wallFaces[tile] = face;
                _matByTile[tile] = WallMark;
            }
        }

        _rail = lookup(cfg.RailOverlay);
    }

    public bool IsWall(int tileId) => _wallFaces.ContainsKey(tileId);

    public Color[] Paint(
        int mapW,
        int mapH,
        int ts,
        Func<int, int, int> tileAt,
        Func<int, Color> fallback,
        int seed = 0)
    {
        var pw = mapW * ts;
        var ph = mapH * ts;
        var mats = new short[pw * ph];
        var tileMat = new short[mapW * mapH];

        for (var ty = 0; ty < mapH; ty++)
        for (var tx = 0; tx < mapW; tx++)
            tileMat[ty * mapW + tx] = ResolveTile(tileAt, mapW, mapH, tx, ty);

        // Pass 1: material per pixel, with organic warp between soft terrains.
        var amp = _cfg.WarpAmplitude;
        var inv = 1f / _cfg.WarpScale;
        for (var y = 0; y < ph; y++)
        {
            var ty = y / ts;
            for (var x = 0; x < pw; x++)
            {
                var tx = x / ts;
                var m = tileMat[ty * mapW + tx];
                if (m >= 0 && _mats[m].Soft && amp > 0)
                {
                    var wx = x + (GroundNoise.Fbm2(x * inv, y * inv, seed + 11) - 0.5f) * 2f * amp;
                    var wy = y + (GroundNoise.Fbm2(x * inv, y * inv, seed + 23) - 0.5f) * 2f * amp;
                    m = SoftBlend(tileMat, mapW, mapH, ts, wx, wy, m);
                }

                mats[y * pw + x] = m;
            }
        }

        var outPx = new Color[pw * ph];

        // Pass 2: material color + edges.
        for (var y = 0; y < ph; y++)
        {
            for (var x = 0; x < pw; x++)
            {
                var i = y * pw + x;
                var m = mats[i];
                if (m == WallMark)
                    continue; // walls painted per tile below
                if (m == Flat)
                {
                    outPx[i] = fallback(tileAt(x / ts, y / ts));
                    continue;
                }

                outPx[i] = ShadePixel(mats, pw, ph, x, y, m, seed);
            }
        }

        PaintWalls(outPx, mats, pw, ph, mapW, mapH, ts, tileAt);
        PaintRails(outPx, pw, mapW, mapH, ts, tileAt);
        return outPx;
    }

    /// <summary>
    /// Bilinear membership of the soft materials around a (warped) point: tile corners
    /// round off into curves instead of 16px steps. Hard terrains never take part.
    /// </summary>
    private short SoftBlend(short[] tileMat, int mapW, int mapH, int ts, float wx, float wy, short own)
    {
        var fx = wx / ts - 0.5f;
        var fy = wy / ts - 0.5f;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var u = Smooth(fx - x0);
        var v = Smooth(fy - y0);
        Span<short> ids = stackalloc short[4];
        Span<float> wts = stackalloc float[4];
        var n = 0;
        for (var k = 0; k < 4; k++)
        {
            var cx = Math.Clamp(x0 + (k & 1), 0, mapW - 1);
            var cy = Math.Clamp(y0 + (k >> 1), 0, mapH - 1);
            var cm = tileMat[cy * mapW + cx];
            if (cm < 0 || !_mats[cm].Soft)
                continue;
            var w = ((k & 1) == 1 ? u : 1f - u) * ((k >> 1) == 1 ? v : 1f - v);
            var j = 0;
            while (j < n && ids[j] != cm)
                j++;
            if (j == n)
            {
                ids[n] = cm;
                wts[n] = 0f;
                n++;
            }

            wts[j] += w;
        }

        var best = own;
        var bestW = -1f;
        for (var j = 0; j < n; j++)
        {
            if (wts[j] > bestW || (wts[j] == bestW && ids[j] == own))
            {
                best = ids[j];
                bestW = wts[j];
            }
        }

        return best;
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private short ResolveTile(Func<int, int, int> tileAt, int mapW, int mapH, int tx, int ty)
    {
        var id = tileAt(tx, ty);
        if (id == _doorTile)
        {
            // Door cells read as the floor/ground they open onto (building art covers outdoor doors).
            foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
            {
                var nx = tx + dx;
                var ny = ty + dy;
                if (nx < 0 || ny < 0 || nx >= mapW || ny >= mapH)
                    continue;
                var n = tileAt(nx, ny);
                if (n == _doorTile || n < 0 || n >= _matByTile.Length)
                    continue;
                var nm = _matByTile[n];
                if (nm >= 0 && _mats[nm].Height <= 2)
                    return nm;
            }
        }

        return id >= 0 && id < _matByTile.Length ? _matByTile[id] : Flat;
    }

    private int HeightOf(short m) => m switch
    {
        WallMark => 99,
        Flat => 0,
        _ => _mats[m].Height
    };

    private short At(short[] mats, int pw, int ph, int x, int y, short self)
    {
        if (x < 0 || y < 0 || x >= pw || y >= ph)
            return self;
        return mats[y * pw + x];
    }

    private Color Base(short m, int x, int y, int seed)
    {
        var mat = _mats[m];
        var tex = _matTex[m];
        var pick = 0;
        if (tex.Length > 1)
        {
            var n = GroundNoise.Fbm2(x / mat.PatchScale, y / mat.PatchScale, seed + 101 + m * 7)
                    + (GroundNoise.Bayer(x, y) - 0.5f) * 0.07f;
            if (n > mat.PatchHigh)
                pick = 1;
            else if (n < mat.PatchLow && tex.Length > 2)
                pick = 2;
        }

        return tex[pick].At(x, y);
    }

    private Color ShadePixel(short[] mats, int pw, int ph, int x, int y, short m, int seed)
    {
        var mat = _mats[m];
        var h = mat.Height;

        if (mat.Water)
            return ShadeWater(mats, pw, ph, x, y, m, seed);

        // Rug / hazard borders.
        if (mat.Border.Count > 0)
        {
            var d = DistanceToOther(mats, pw, ph, x, y, m, mat.Border.Count);
            if (d > 0)
                return Palette.Named(mat.Border[d - 1]);
        }

        // South-facing face: the visible drop where this terrain is above its southern neighbour.
        if (mat.Face.Count > 0)
        {
            for (var k = 1; k <= mat.Face.Count; k++)
            {
                var below = At(mats, pw, ph, x, y + k, m);
                if (below == m)
                    continue;
                if (below != WallMark && HeightOf(below) < h)
                    return Palette.Named(mat.Face[mat.Face.Count - k]);
                break;
            }
        }

        // Safety stripe inset from a southern / northern drop (platforms).
        if (mat.StripeColor is not null && mat.StripeInset > 0)
        {
            var southOff = mat.Face.Count + mat.StripeInset;
            if (IsDropAt(mats, pw, ph, x, y, m, 0, 1, southOff) ||
                IsDropAt(mats, pw, ph, x, y, m, 0, -1, mat.StripeInset))
                return Palette.Named(mat.StripeColor);
        }

        var n = At(mats, pw, ph, x, y - 1, m);
        var w = At(mats, pw, ph, x - 1, y, m);
        var e = At(mats, pw, ph, x + 1, y, m);
        var s = At(mats, pw, ph, x, y + 1, m);

        if (mat.EdgeLight is not null &&
            ((n != m && n != WallMark && HeightOf(n) <= h) || (w != m && w != WallMark && HeightOf(w) <= h)))
            return Palette.Named(mat.EdgeLight);
        if (mat.EdgeDark is not null &&
            ((e != m && e != WallMark && HeightOf(e) <= h) || (s != m && s != WallMark && HeightOf(s) <= h)))
            return Palette.Named(mat.EdgeDark);

        // Grass / tall grass fringe reaching up over lower terrain to the north.
        var fringe = Fringe(mats, pw, ph, x, y, m);
        if (fringe is { } fc)
            return fc;

        var color = Base(m, x, y, seed);

        // Contact shadow below anything taller (walls cast a deeper one).
        if (n != m)
        {
            if (n == WallMark)
                return PaletteShade.Darker(PaletteShade.Darker(color));
            if (n >= 0 && HeightOf(n) > h)
                return PaletteShade.Darker(color);
        }

        var n2 = At(mats, pw, ph, x, y - 2, m);
        if (n2 == WallMark && n == m && GroundNoise.Bayer(x, y) < 0.5f)
            return PaletteShade.Darker(color);

        return color;
    }

    private bool IsDropAt(short[] mats, int pw, int ph, int x, int y, short m, int dx, int dy, int dist)
    {
        for (var k = 1; k < dist; k++)
        {
            if (At(mats, pw, ph, x + dx * k, y + dy * k, m) != m)
                return false;
        }

        var o = At(mats, pw, ph, x + dx * dist, y + dy * dist, m);
        return o != m && o != WallMark && HeightOf(o) < _mats[m].Height;
    }

    private Color? Fringe(short[] mats, int pw, int ph, int x, int y, short m)
    {
        var h = _mats[m].Height;
        for (var k = 1; k <= 5; k++)
        {
            var below = At(mats, pw, ph, x, y + k, m);
            if (below == m)
                continue;
            if (below < 0)
                return null;
            var fm = _mats[below];
            if (fm.FringeMax <= 0 || fm.Height <= h)
                return null;
            // Blade length per column, varied along the border.
            var r = GroundNoise.Hash(x, (y + k) / 3, 977);
            var len = (int)(r * r * (fm.FringeMax + 1));
            if (x % 2 == 1 && r < 0.5f)
                len = Math.Max(0, len - 1);
            if (k > len)
                return null;
            var name = k == len ? fm.FringeTip : (k == 1 ? fm.FringeRoot : fm.FringeBody);
            return name is null ? null : Palette.Named(name);
        }

        return null;
    }

    private Color ShadeWater(short[] mats, int pw, int ph, int x, int y, short m, int seed)
    {
        var bank = _cfg.Bank;
        // Bank face under land to the north (we look down into the water).
        for (var k = 1; k <= bank.Count + 1; k++)
        {
            var up = At(mats, pw, ph, x, y - k, m);
            if (up == m || (up >= 0 && _mats[up].Water))
                continue;
            if (up >= 0 && _mats[up].Height <= 2 && _mats[up].Face.Count > 0)
                break; // docks: their own face reads as the edge
            if (k <= bank.Count)
                return Palette.Named(bank[k - 1]);
            return Palette.Named(_cfg.WaterShadow);
        }

        var color = Base(m, x, y, seed);
        if (IsLand(mats, pw, ph, x - 1, y, m) || IsLand(mats, pw, ph, x + 1, y, m) ||
            IsLand(mats, pw, ph, x, y + 1, m))
            return Palette.Named(_cfg.Foam);
        if ((IsLand(mats, pw, ph, x - 2, y, m) || IsLand(mats, pw, ph, x + 2, y, m) ||
             IsLand(mats, pw, ph, x, y + 2, m)) && GroundNoise.Bayer(x, y) < 0.5f)
            return Palette.Named(_cfg.FoamSoft);
        return color;
    }

    private bool IsLand(short[] mats, int pw, int ph, int x, int y, short self)
    {
        var o = At(mats, pw, ph, x, y, self);
        return o != self && !(o >= 0 && _mats[o].Water);
    }

    private static int DistanceToOther(short[] mats, int pw, int ph, int x, int y, short m, int max)
    {
        for (var d = 1; d <= max; d++)
        {
            if (Other(x - d, y) || Other(x + d, y) || Other(x, y - d) || Other(x, y + d))
                return d;
        }

        return 0;

        bool Other(int px, int py) =>
            px >= 0 && py >= 0 && px < pw && py < ph && mats[py * pw + px] != m;
    }

    private void PaintWalls(Color[] outPx, short[] mats, int pw, int ph, int mapW, int mapH, int ts,
        Func<int, int, int> tileAt)
    {
        var rows = _cfg.WallFaceRows;
        var capFill = Palette.Named(_cfg.CapFill);
        var capEdge = Palette.Named(_cfg.CapEdge);
        var capLip = Palette.Named(_cfg.CapLip);
        for (var ty = 0; ty < mapH; ty++)
        {
            for (var tx = 0; tx < mapW; tx++)
            {
                var id = tileAt(tx, ty);
                if (!_wallFaces.TryGetValue(id, out var face))
                    continue;

                // Distance (in tiles) down to the first non-wall cell in this column.
                var d = 0;
                for (var k = 1; k <= rows; k++)
                {
                    if (ty + k >= mapH)
                        break;
                    if (!IsWall(tileAt(tx, ty + k)))
                    {
                        d = k;
                        break;
                    }
                }

                if (d > 0)
                {
                    var row = rows - d;
                    for (var py = 0; py < ts; py++)
                    for (var px = 0; px < ts; px++)
                    {
                        var gx = tx * ts + px;
                        var gy = ty * ts + py;
                        outPx[gy * pw + gx] = face.At(gx, row * ts + py);
                    }

                    continue;
                }

                for (var py = 0; py < ts; py++)
                for (var px = 0; px < ts; px++)
                {
                    var gx = tx * ts + px;
                    var gy = ty * ts + py;
                    var c = capFill;
                    if (OpenAt(gx - 1, gy) || OpenAt(gx + 1, gy) || OpenAt(gx, gy - 1) || OpenAt(gx, gy + 1))
                        c = capEdge;
                    else if (OpenAt(gx - 2, gy) || OpenAt(gx + 2, gy) || OpenAt(gx, gy + 2))
                        c = capLip;
                    outPx[gy * pw + gx] = c;
                }
            }
        }

        bool OpenAt(int x, int y) =>
            x >= 0 && y >= 0 && x < pw && y < ph && mats[y * pw + x] != WallMark;
    }

    private void PaintRails(Color[] outPx, int pw, int mapW, int mapH, int ts, Func<int, int, int> tileAt)
    {
        if (_rail is null)
            return;
        var rail = _cfg.RailTile;
        for (var ty = 0; ty < mapH; ty++)
        {
            for (var tx = 0; tx < mapW; tx++)
            {
                if (tileAt(tx, ty) != rail)
                    continue;
                var horiz = (tx > 0 && tileAt(tx - 1, ty) == rail) || (tx < mapW - 1 && tileAt(tx + 1, ty) == rail);
                var vert = (ty > 0 && tileAt(tx, ty - 1) == rail) || (ty < mapH - 1 && tileAt(tx, ty + 1) == rail);
                var rotate = vert && !horiz;
                for (var py = 0; py < ts; py++)
                for (var px = 0; px < ts; px++)
                {
                    var c = rotate ? _rail.At(py, px) : _rail.At(px, py);
                    if (c.A == 0)
                        continue;
                    outPx[(ty * ts + py) * pw + tx * ts + px] = c;
                }
            }
        }
    }
}
