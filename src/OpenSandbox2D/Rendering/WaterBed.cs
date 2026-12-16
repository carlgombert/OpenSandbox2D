using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Paints water pixels as a pit seen in 3/4 view. The north wall faces the camera: an earth
/// bank above the waterline, then the same wall continuing under the water as a rock ledge,
/// a drop shadow, and the open lake bed. East and west walls show a narrow ledge; the south
/// wall faces away, so the water meets that shore directly. Returns the <see cref="WaterField"/>
/// the animated surface needs. Pure computation; every color comes from the palette.
/// </summary>
public sealed class WaterBed
{
    private const int ScanCap = 24;

    private readonly GroundConfig.WaterLook _look;
    private readonly IReadOnlyList<GroundMaterial> _mats;
    private readonly Color[] _defaultBank;
    private readonly Color[][] _bankByMat;
    private readonly Color[] _stone;
    private readonly Color _stoneLight, _crack, _tint, _drop;
    private readonly Color _base, _dark, _light, _deep;
    private readonly Color[] _rock;
    private readonly Color[] _weed;
    private readonly Color _pebble, _pierShadow, _waterline;

    public WaterBed(GroundConfig cfg, IReadOnlyList<GroundMaterial> mats)
    {
        _look = cfg.Water;
        _mats = mats;
        _defaultBank = cfg.Bank.Select(Palette.Named).ToArray();
        _bankByMat = mats.Select(m => m.Bank.Count > 0 ? m.Bank.Select(Palette.Named).ToArray() : _defaultBank)
            .ToArray();
        _stone = _look.Stone.Select(Palette.Named).ToArray();
        _stoneLight = Palette.Named(_look.StoneLight);
        _crack = Palette.Named(_look.Crack);
        _tint = Palette.Named(_look.Tint);
        _drop = Palette.Named(_look.Drop);
        _base = Palette.Named(_look.Base);
        _dark = Palette.Named(_look.Dark);
        _light = Palette.Named(_look.Light);
        _deep = Palette.Named(_look.Deep);
        _rock = _look.Rock.Select(Palette.Named).ToArray();
        _weed = _look.Weed.Select(Palette.Named).ToArray();
        _pebble = Palette.Named(_look.Pebble);
        _pierShadow = Palette.Named(cfg.WaterShadow);
        _waterline = Palette.Named(cfg.FoamSoft);
    }

    /// <summary>Paints every water pixel of <paramref name="mats"/> into <paramref name="outPx"/>.</summary>
    public WaterField? Paint(short[] mats, int pw, int ph, int seed, Color[] outPx)
    {
        if (!Bounds(mats, pw, ph, out var bx0, out var by0, out var bx1, out var by1))
            return null;

        var w = bx1 - bx0 + 1;
        var h = by1 - by0 + 1;
        var kind = new byte[w * h];
        // Row below the waterline (north face) per pixel; 0 = no north face here.
        var faceRow = new byte[w * h];

        for (var y = by0; y <= by1; y++)
        for (var x = bx0; x <= bx1; x++)
        {
            var li = (y - by0) * w + (x - bx0);
            if (!IsWater(At(mats, pw, ph, x, y)))
                continue;
            kind[li] = (byte)Classify(mats, pw, ph, x, y, seed, out var row);
            faceRow[li] = (byte)row;
        }

        var dist = WaterField.ShoreDistance(kind, w, h, bx0 == 0, by0 == 0, bx1 == pw - 1, by1 == ph - 1);

        for (var y = by0; y <= by1; y++)
        for (var x = bx0; x <= bx1; x++)
        {
            var li = (y - by0) * w + (x - bx0);
            var k = (WaterKind)kind[li];
            if (k == WaterKind.None)
                continue;
            var above = li >= w ? (WaterKind)kind[li - w] : WaterKind.None;
            var above2 = li >= 2 * w ? (WaterKind)kind[li - 2 * w] : WaterKind.None;
            var underLedge = faceRow[li] == 0 || k != WaterKind.Deep ? 0
                : above == WaterKind.Ledge ? 1 : above2 == WaterKind.Ledge ? 2 : 0;
            outPx[y * pw + x] = Shade(mats, pw, ph, x, y, seed, k, faceRow[li], underLedge, dist[li], dist, w, h, bx0,
                by0);
        }

        return new WaterField(bx0, by0, w, h, kind, dist);
    }

    private bool Bounds(short[] mats, int pw, int ph, out int x0, out int y0, out int x1, out int y1)
    {
        x0 = pw;
        y0 = ph;
        x1 = -1;
        y1 = -1;
        for (var y = 0; y < ph; y++)
        for (var x = 0; x < pw; x++)
        {
            if (!IsWater(mats[y * pw + x]))
                continue;
            if (x < x0) x0 = x;
            if (x > x1) x1 = x;
            if (y < y0) y0 = y;
            if (y > y1) y1 = y;
        }

        if (x1 < 0)
            return false;
        x0 = Math.Max(0, x0 - 1);
        y0 = Math.Max(0, y0 - 1);
        x1 = Math.Min(pw - 1, x1 + 1);
        y1 = Math.Min(ph - 1, y1 + 1);
        return true;
    }

    private bool IsWater(short m) => m >= 0 && _mats[m].Water;

    private static short At(short[] mats, int pw, int ph, int x, int y) =>
        x < 0 || y < 0 || x >= pw || y >= ph ? short.MinValue : mats[y * pw + x];

    /// <summary>Steps (1..cap) to the first non-water pixel in a direction; 0 if none (or map edge).</summary>
    private int Scan(short[] mats, int pw, int ph, int x, int y, int dx, int dy, int cap, out short land)
    {
        for (var k = 1; k <= cap; k++)
        {
            var m = At(mats, pw, ph, x + dx * k, y + dy * k);
            if (m == short.MinValue)
                break;
            if (IsWater(m))
                continue;
            land = m;
            return k;
        }

        land = short.MinValue;
        return 0;
    }

    private bool IsPier(short m) => m >= 0 && _mats[m].IsPier;

    private Color[] BankOf(short land) => land >= 0 ? _bankByMat[land] : _defaultBank;

    private int BankHeight(int x, short land, int seed)
    {
        var n = BankOf(land).Length;
        if (n == 0)
            return 0;
        var v = GroundNoise.Value(x / 7f, 3.5f, seed + 401);
        return Math.Max(1, n - 1 + (int)MathF.Floor(v * 2.99f));
    }

    private int LedgeHeight(int x, int seed)
    {
        var span = _look.LedgeMax - _look.LedgeMin + 1;
        var v = GroundNoise.Value(x / 9f, 1.5f, seed + 409) * 0.75f + GroundNoise.Hash(x / 3, 7, seed + 410) * 0.25f;
        return _look.LedgeMin + Math.Min(span - 1, (int)(v * span));
    }

    private int SideWidth(int y, int seed)
    {
        var span = _look.SideMax - _look.SideMin + 1;
        var v = GroundNoise.Value(5.5f, y / 6f, seed + 419);
        return _look.SideMin + Math.Min(span - 1, (int)(v * span));
    }

    private WaterKind Classify(short[] mats, int pw, int ph, int x, int y, int seed, out int faceRow)
    {
        faceRow = 0;
        var kN = Scan(mats, pw, ph, x, y, 0, -1, ScanCap, out var landN);
        if (kN > 0 && !IsPier(landN))
        {
            var hb = BankHeight(x, landN, seed);
            if (kN <= hb)
                return WaterKind.Bank;
            var r = kN - hb;
            faceRow = Math.Min(255, r);
            if (r <= LedgeHeight(x, seed))
            {
                // The ledge ends along whole stones, so its foot is lumpy rock.
                NearestStone(x, y, seed, out _, out _, out _, out var sy);
                var centerRow = r + (int)MathF.Round(sy - y);
                if (r <= 3 || centerRow <= LedgeHeight(x, seed) - 1)
                    return WaterKind.Ledge;
            }
        }

        var side = SideWidth(y, seed);
        var kW = Scan(mats, pw, ph, x, y, -1, 0, side, out var landW);
        if (kW > 0 && !IsPier(landW))
            return WaterKind.Ledge;
        var kE = Scan(mats, pw, ph, x, y, 1, 0, side, out var landE);
        if (kE > 0 && !IsPier(landE))
            return WaterKind.Ledge;
        return WaterKind.Deep;
    }

    private Color Shade(short[] mats, int pw, int ph, int x, int y, int seed, WaterKind k, int faceRow,
        int underLedge, int dist, byte[] distField, int fw, int fh, int fx0, int fy0)
    {
        if (k == WaterKind.Bank)
            return ShadeBank(mats, pw, ph, x, y, seed);

        if (dist == 1)
            return _waterline;

        if (k == WaterKind.Ledge)
            return ShadeLedge(x, y, seed, faceRow);

        // Under a dock: its shadow on the water.
        var kN = Scan(mats, pw, ph, x, y, 0, -1, 3, out var landN);
        if (kN > 0 && IsPier(landN))
        {
            if (kN <= 2)
                return _pierShadow;
            if (GroundNoise.Bayer(x, y) < 0.5f)
                return _drop;
        }

        // Shadow at the foot of the submerged north wall.
        if (underLedge == 1)
            return _drop;
        if (underLedge == 2 && GroundNoise.Bayer(x, y) < 0.5f)
            return _drop;

        if (Decor(x, y, seed, distField, fw, fh, fx0, fy0) is { } decor)
            return decor;

        return ShadeDeep(x, y, seed, dist);
    }

    private Color ShadeBank(short[] mats, int pw, int ph, int x, int y, int seed)
    {
        var kN = Scan(mats, pw, ph, x, y, 0, -1, ScanCap, out var land);
        var colors = BankOf(land);
        var hb = BankHeight(x, land, seed);
        var idx = Math.Clamp((kN - 1) * colors.Length / Math.Max(1, hb), 0, colors.Length - 1);
        var c = colors[idx];
        // Pebbles and roots in the earth.
        var r = GroundNoise.Hash(x, y, seed + 431);
        if (r < 0.07f && idx > 0)
            return colors[idx - 1];
        if (r > 0.94f && idx < colors.Length - 1)
            return colors[idx + 1];
        return c;
    }

    private Color ShadeLedge(int x, int y, int seed, int faceRow)
    {
        var stone = Stone(x, y, seed, out var crack, out var topEdge, out var bottomEdge);
        var c = crack ? _crack : topEdge ? _stoneLight : bottomEdge ? _stone[^1] : stone;

        // The lowest rows read bluer through more water.
        if (faceRow > 0)
        {
            var depth = faceRow / (float)Math.Max(1, LedgeHeight(x, seed));
            if (depth > 0.8f && GroundNoise.Bayer(x, y) < (depth - 0.8f) * 2.5f)
                return crack ? _drop : _tint;
        }

        return c;
    }

    /// <summary>Stacked rough stones (jittered cells, wider than tall) with cracks between them.</summary>
    private Color Stone(int x, int y, int seed, out bool crack, out bool topEdge, out bool bottomEdge)
    {
        var id = NearestStone(x, y, seed, out var d1, out var d2, out _, out _);
        crack = d2 - d1 < 1.2f;
        topEdge = !crack && NearestStone(x, y - 1, seed, out _, out _, out _, out _) != id;
        bottomEdge = !crack && !topEdge && NearestStone(x, y + 1, seed, out var b1, out var b2, out _, out _) == id &&
                     b2 - b1 < 1.2f;
        var pick = (int)(GroundNoise.Hash(id & 0xFFFF, id >> 16, seed + 443) * Math.Max(1, _stone.Length - 1));
        return _stone[Math.Min(pick, _stone.Length - 1)];
    }

    private static int NearestStone(int x, int y, int seed, out float d1, out float d2, out float sx, out float sy)
    {
        const int cw = 9;
        const int ch = 5;
        var gx = (int)MathF.Floor(x / (float)cw);
        var gy = (int)MathF.Floor(y / (float)ch);
        d1 = float.MaxValue;
        d2 = float.MaxValue;
        sx = x;
        sy = y;
        var best = 0;
        for (var oy = -1; oy <= 1; oy++)
        for (var ox = -1; ox <= 1; ox++)
        {
            var cx = gx + ox;
            var cy = gy + oy;
            var px = cx * cw + (0.2f + GroundNoise.Hash(cx, cy, seed + 451) * 0.6f) * cw;
            var py = cy * ch + (0.2f + GroundNoise.Hash(cx, cy, seed + 452) * 0.6f) * ch;
            var dx = x + 0.5f - px;
            var dy = (y + 0.5f - py) * 1.5f;
            var d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < d1)
            {
                d2 = d1;
                d1 = d;
                best = (cy & 0xFFFF) << 16 | (cx & 0xFFFF);
                sx = px;
                sy = py;
            }
            else if (d < d2)
            {
                d2 = d;
            }
        }

        return best;
    }

    private Color ShadeDeep(int x, int y, int seed, int dist)
    {
        // Short horizontal flecks of darker water; more of them the deeper it gets.
        var depth = Math.Clamp((dist - 10 + (GroundNoise.Fbm2(x / 24f, y / 18f, seed + 461) - 0.5f) * 16f) / 40f, 0f,
            1f);
        var fleck = GroundNoise.Fbm2(x / 3.5f, y / 1.6f, seed + 463);
        var b = GroundNoise.Bayer(x, y);
        if (fleck < 0.3f + depth * 0.12f || b < depth * 0.45f)
            return _dark;
        if (fleck > 0.72f && depth < 0.25f)
            return _light;
        return _base;
    }

    /// <summary>Rocks, pebbles and weed on the lake bed, one feature at most per bed cell.</summary>
    private Color? Decor(int x, int y, int seed, byte[] dist, int fw, int fh, int fx0, int fy0)
    {
        const int cw = 22;
        const int ch = 16;
        var gx = (int)MathF.Floor(x / (float)cw);
        var gy = (int)MathF.Floor(y / (float)ch);
        var roll = GroundNoise.Hash(gx, gy, seed + 471);
        if (roll > 0.34f)
            return null;
        var cx = gx * cw + 4 + (int)(GroundNoise.Hash(gx, gy, seed + 472) * (cw - 8));
        var cy = gy * ch + 4 + (int)(GroundNoise.Hash(gx, gy, seed + 473) * (ch - 8));
        if (DistAt(cx, cy) < 9)
            return null;
        var dx = x - cx;
        var dy = y - cy;

        if (roll < 0.09f)
        {
            // Rock: tinted body with a lit rim on top and a shadow under it.
            var rx = 3f + GroundNoise.Hash(gx, gy, seed + 474) * 2.5f;
            var ry = rx * 0.6f;
            // Lumpy outline, flatter on the bottom.
            var lump = (GroundNoise.Hash(gx * 7 + dx, gy, seed + 478) - 0.5f) * 0.5f;
            var e = dx * dx / (rx * rx) + dy * dy / (ry * ry) + lump * 0.4f;
            if (e > 1f)
                return dy > 0 && MathF.Abs(dx) < rx - 1f && e < 1.6f ? _rock[2] : null;
            if (dy <= -ry + 1.2f || (dy < 0 && dx < 0 && e > 0.55f))
                return _rock[0];
            return dy >= ry - 1.5f ? _rock[2] : _rock[1];
        }

        if (roll < 0.24f)
        {
            // A few pebbles.
            for (var i = 0; i < 3; i++)
            {
                var px = cx + (int)((GroundNoise.Hash(gx * 3 + i, gy, seed + 475) - 0.5f) * 10);
                var py = cy + (int)((GroundNoise.Hash(gx, gy * 3 + i, seed + 476) - 0.5f) * 6);
                if (y == py && (x == px || (i == 0 && x == px + 1)))
                    return _pebble;
            }

            return null;
        }

        // Weed: a few strands leaning in alternate directions.
        for (var s = 0; s < 3; s++)
        {
            var sx = cx - 2 + s * 2;
            var len = 3 + (int)(GroundNoise.Hash(gx + s, gy, seed + 477) * 3);
            var up = cy - y;
            if (up < 0 || up >= len)
                continue;
            var lean = s == 1 ? 0 : (s == 0 ? -1 : 1);
            var at = sx + (up >= len - 1 ? lean : 0);
            if (x == at)
                return _weed[Math.Min(_weed.Length - 1, up < 2 ? 1 : 0)];
        }

        return null;

        int DistAt(int px, int py)
        {
            var lx = px - fx0;
            var ly = py - fy0;
            return lx < 0 || ly < 0 || lx >= fw || ly >= fh ? 0 : dist[ly * fw + lx];
        }
    }
}
