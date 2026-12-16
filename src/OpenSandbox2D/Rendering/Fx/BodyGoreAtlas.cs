using OpenSandbox2D.Combat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering.Fx;

/// <summary>
/// Pure pixel rasterizer that stamps persistent bullet wounds, torso cavities, and severed-limb/head
/// stumps onto a 16×24×4×4 <see cref="CharacterDef"/> sheet, and extracts actual pixel art of severed
/// heads/arms/legs directly from that character's sprite. Uses only <see cref="Palette"/> colors.
/// </summary>
public static class BodyGoreRaster
{
    public static Color[] BakeDamagedSheet(CharacterDef sheet, BodyDamageState damage)
    {
        var pixels = (Color[])sheet.Pixels.Clone();
        var fw = sheet.FrameWidth;
        var fh = sheet.FrameHeight;
        var sw = sheet.SheetWidth;

        var cVoid = Palette.Named("void");
        var cOxblood = Palette.Named("oxblood");
        var cBlood = Palette.Blood;
        var cCrimson = Palette.Named("crimson");
        var cMaroon = Palette.Named("maroon");
        var cBone = Palette.Named("bone");
        var cFlesh = Palette.Named("salmon");

        var dirCount = sheet.DirOrder.Count;
        for (var row = 0; row < dirCount; row++)
        {
            var dir = sheet.DirOrder[row];
            for (var col = 0; col < sheet.FrameCount; col++)
            {
                var ox = col * fw;
                var oy = row * fh;
                // crawl frames lie on the ground (legs already gone, stumps drawn in): the standing-pose cuts don't fit
                if (col is >= BodyFrames.Crawl and < BodyFrames.Crawl + 2)
                    continue;

                // 1) Visible wounds & bloodstains on opaque body pixels.
                foreach (var w in damage.Wounds)
                {
                    MapWoundToDirection(w, dir, fw, out var wx, out var wy);
                    StampWound(pixels, sw, ox, oy, fw, fh, wx, wy, w.Severity, w.Seed,
                        cVoid, cOxblood, cBlood, cCrimson, cMaroon, cBone, cFlesh);
                }

                // 2) Catastrophic torso blast cavity.
                if (damage.IsTorsoShredded)
                    StampTorsoShred(pixels, sw, ox, oy, fw, fh, dir, cVoid, cOxblood, cBlood, cCrimson, cBone);

                // 3) Dismemberment carving + bloody ragged stumps with exposed bone.
                if ((damage.Severed & DismemberedParts.Head) != 0)
                    CarveHead(pixels, sw, ox, oy, fw, fh, dir, cOxblood, cBlood, cCrimson, cBone);

                if ((damage.Severed & DismemberedParts.RightArm) != 0)
                    CarveArm(pixels, sw, ox, oy, fw, fh, dir, isRightArm: true, cOxblood, cBlood, cCrimson, cBone);

                if ((damage.Severed & DismemberedParts.LeftArm) != 0)
                    CarveArm(pixels, sw, ox, oy, fw, fh, dir, isRightArm: false, cOxblood, cBlood, cCrimson, cBone);

                if ((damage.Severed & DismemberedParts.RightLeg) != 0)
                    CarveLeg(pixels, sw, ox, oy, fw, fh, dir, isRightLeg: true, cOxblood, cBlood, cCrimson, cBone);

                if ((damage.Severed & DismemberedParts.LeftLeg) != 0)
                    CarveLeg(pixels, sw, ox, oy, fw, fh, dir, isRightLeg: false, cOxblood, cBlood, cCrimson, cBone);
            }
        }

        return pixels;
    }

    public static Color[] BuildSilhouette(Color[] damagedPixels)
    {
        var white = Palette.White;
        var sil = new Color[damagedPixels.Length];
        for (var i = 0; i < damagedPixels.Length; i++)
            sil[i] = damagedPixels[i].A > 0 ? white : Color.Transparent;
        return sil;
    }

    /// <summary>
    /// Extracts a cropped pixel buffer of a specific head/arm/leg directly from the character's
    /// South idle frame, painting a ragged bloody bone stump along the severed edge.
    /// </summary>
    public static Color[] ExtractSeveredPart(
        CharacterDef sheet,
        DismemberedParts part,
        out int width,
        out int height)
    {
        var row = sheet.DirRow(Facing.South);
        var ox = 0;
        var oy = row * sheet.FrameHeight;
        var sw = sheet.SheetWidth;

        var cOxblood = Palette.Named("oxblood");
        var cBlood = Palette.Blood;
        var cCrimson = Palette.Named("crimson");
        var cBone = Palette.Named("bone");

        int x0, y0;
        switch (part)
        {
            case DismemberedParts.Head:
                x0 = 2; y0 = 0; width = 12; height = 10;
                break;
            case DismemberedParts.RightArm:
                x0 = 1; y0 = 10; width = 4; height = 8;
                break;
            case DismemberedParts.LeftArm:
                x0 = 11; y0 = 10; width = 4; height = 8;
                break;
            case DismemberedParts.RightLeg:
                x0 = 4; y0 = 16; width = 4; height = 8;
                break;
            case DismemberedParts.LeftLeg:
                x0 = 8; y0 = 16; width = 4; height = 8;
                break;
            case DismemberedParts.TorsoShredded:
                x0 = 4; y0 = 10; width = 8; height = 7;
                break;
            default:
                x0 = 6; y0 = 11; width = 4; height = 4;
                break;
        }

        width = Math.Clamp(width, 1, sheet.FrameWidth - x0);
        height = Math.Clamp(height, 1, sheet.FrameHeight - y0);
        var buf = new Color[width * height];

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            buf[y * width + x] = sheet.Pixels[(oy + y0 + y) * sw + (ox + x0 + x)];

        // Paint ragged bloody stump + bone tip at the severed edge so the flying limb reads clearly!
        if (part == DismemberedParts.Head)
        {
            for (var x = 3; x <= Math.Min(width - 4, 8); x++)
            {
                if (buf[(height - 1) * width + x].A > 0 || buf[(height - 2) * width + x].A > 0)
                {
                    buf[(height - 1) * width + x] = x is 5 or 6 ? cBone : (x % 2 == 0 ? cOxblood : cCrimson);
                    if (height >= 2 && buf[(height - 2) * width + x].A > 0 && x is >= 4 and <= 7)
                        buf[(height - 2) * width + x] = cBlood;
                }
            }
        }
        else if (part == DismemberedParts.TorsoShredded)
        {
            // Torn chest/ribcage chunk: paint bloody ragged edges + exposed pale rib bones!
            for (var x = 0; x < width; x++)
            {
                if (buf[x].A > 0)
                    buf[x] = x is 3 or 4 ? cBone : (x % 2 == 0 ? cOxblood : cCrimson);
                var bot = (height - 1) * width + x;
                if (buf[bot].A > 0)
                    buf[bot] = x is 2 or 4 or 5 ? cBone : (x % 2 == 0 ? cCrimson : cOxblood);
                if (height >= 3 && buf[(height - 2) * width + x].A > 0 && x is >= 1 and <= 6)
                    buf[(height - 2) * width + x] = x % 2 == 0 ? cBlood : cOxblood;
            }
            for (var y = 1; y < height - 1; y++)
            {
                if (buf[y * width].A > 0) buf[y * width] = cOxblood;
                if (buf[y * width + width - 1].A > 0) buf[y * width + width - 1] = cCrimson;
            }
        }
        else
        {
            // Top edge of severed arm or leg = shoulder/thigh cut.
            for (var x = 0; x < width; x++)
            {
                if (buf[x].A > 0 || (height > 1 && buf[width + x].A > 0))
                {
                    buf[x] = x == width / 2 ? cBone : (x % 2 == 0 ? cOxblood : cCrimson);
                    if (height > 1 && buf[width + x].A > 0)
                        buf[width + x] = cBlood;
                }
            }
        }

        return buf;
    }

    private static void MapWoundToDirection(WoundMark w, string dir, int fw, out int wx, out int wy)
    {
        wy = w.SpriteY;
        if (dir == "north")
        {
            wx = fw - 1 - w.SpriteX;
            return;
        }

        if (dir == "east")
        {
            wx = w.Zone switch
            {
                HitZone.Head => 8,
                HitZone.RightArm => 7,
                HitZone.LeftArm => 9,
                HitZone.RightLeg => 8,
                HitZone.LeftLeg => 6,
                _ => Math.Clamp((int)w.SpriteX, 5, 10)
            };
            return;
        }

        if (dir == "west")
        {
            wx = w.Zone switch
            {
                HitZone.Head => 7,
                HitZone.LeftArm => 8,
                HitZone.RightArm => 6,
                HitZone.LeftLeg => 7,
                HitZone.RightLeg => 9,
                _ => Math.Clamp(fw - 1 - w.SpriteX, 5, 10)
            };
            return;
        }

        wx = w.SpriteX;
    }

    private static void StampWound(
        Color[] px, int sw, int ox, int oy, int fw, int fh,
        int wx, int wy, byte severity, byte seed,
        Color cVoid, Color cOxblood, Color cBlood, Color cCrimson, Color cMaroon, Color cBone, Color cFlesh)
    {
        // Core puncture hole
        PaintOpaque(px, sw, ox, oy, fw, fh, wx, wy, severity >= 2 ? cVoid : cOxblood);

        // Wet crimson/blood stain around impact
        PaintOpaque(px, sw, ox, oy, fw, fh, wx - 1, wy, (seed & 1) == 0 ? cBlood : cCrimson);
        PaintOpaque(px, sw, ox, oy, fw, fh, wx + 1, wy, (seed & 2) == 0 ? cOxblood : cBlood);
        PaintOpaque(px, sw, ox, oy, fw, fh, wx, wy - 1, cMaroon);
        PaintOpaque(px, sw, ox, oy, fw, fh, wx, wy + 1, cCrimson);

        if (severity >= 2)
        {
            PaintOpaque(px, sw, ox, oy, fw, fh, wx + ((seed & 4) == 0 ? 1 : -1), wy + 1, cOxblood);
            PaintOpaque(px, sw, ox, oy, fw, fh, wx, wy + 2, cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, wx + ((seed & 8) == 0 ? -1 : 1), wy - 1, cBlood);
        }

        if (severity >= 3)
        {
            // Heavy trauma: ragged crimson cavity + tiny bone/flesh glint + long blood soak dripping down
            PaintOpaque(px, sw, ox, oy, fw, fh, wx + 1, wy, cOxblood);
            PaintOpaque(px, sw, ox, oy, fw, fh, wx - 1, wy + 1, cCrimson);
            PaintOpaque(px, sw, ox, oy, fw, fh, wx + 1, wy + 1, cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, wx + ((seed & 1) == 0 ? 1 : -1), wy, (seed & 16) == 0 ? cBone : cFlesh);
            PaintOpaque(px, sw, ox, oy, fw, fh, wx, wy + 3, cMaroon);
            PaintOpaque(px, sw, ox, oy, fw, fh, wx + ((seed & 2) == 0 ? 1 : -1), wy + 2, cBlood);
        }
    }

    private static void StampTorsoShred(
        Color[] px, int sw, int ox, int oy, int fw, int fh, string dir,
        Color cVoid, Color cOxblood, Color cBlood, Color cCrimson, Color cBone)
    {
        var cx = dir == "west" ? 7 : 8;
        for (var y = 11; y <= 14; y++)
        for (var x = cx - 2; x <= cx + 1; x++)
        {
            var inner = x >= cx - 1 && x <= cx && y >= 12 && y <= 13;
            var color = inner ? ((x + y) % 2 == 0 ? cVoid : cOxblood)
                : ((x + y) % 3 == 0 ? cCrimson : cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, x, y, color);
        }

        // Exposed pale rib specks + heavy downward soak
        PaintOpaque(px, sw, ox, oy, fw, fh, cx - 1, 12, cBone);
        PaintOpaque(px, sw, ox, oy, fw, fh, cx, 13, cBone);
        for (var x = cx - 2; x <= cx + 1; x++)
            PaintOpaque(px, sw, ox, oy, fw, fh, x, 15, x % 2 == 0 ? cBlood : cOxblood);
    }

    private static void CarveHead(
        Color[] px, int sw, int ox, int oy, int fw, int fh, string dir,
        Color cOxblood, Color cBlood, Color cCrimson, Color cBone)
    {
        // Clear head rows 0..9 cleanly.
        for (var y = 0; y <= 9 && y < fh; y++)
        for (var x = 0; x < fw; x++)
            px[(oy + y) * sw + (ox + x)] = Color.Transparent;

        // Paint ragged bloody neck stump + pale cervical spine pixel on rows 9..10 + collar blood soak.
        var x0 = dir is "east" or "west" ? 6 : 5;
        var x1 = dir is "east" or "west" ? 9 : 10;
        for (var x = x0; x <= x1; x++)
        {
            if (x >= x0 + 1 && x <= x1 - 1)
                Set(px, sw, ox, oy, fw, fh, x, 9, x == 7 ? cBone : (x % 2 == 0 ? cOxblood : cCrimson));
            PaintOpaque(px, sw, ox, oy, fw, fh, x, 10, x == 8 ? cCrimson : cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, x, 11, x % 2 == 0 ? cBlood : cOxblood);
        }

        PaintOpaque(px, sw, ox, oy, fw, fh, 6, 12, cCrimson);
        PaintOpaque(px, sw, ox, oy, fw, fh, 8, 12, cBlood);
        PaintOpaque(px, sw, ox, oy, fw, fh, 9, 12, cOxblood);
        PaintOpaque(px, sw, ox, oy, fw, fh, 7, 13, cBlood);
    }

    private static void CarveArm(
        Color[] px, int sw, int ox, int oy, int fw, int fh, string dir, bool isRightArm,
        Color cOxblood, Color cBlood, Color cCrimson, Color cBone)
    {
        if (dir is "south" or "north")
        {
            // Anatomical right arm is on the viewer's left (x=0..3) when facing south, flipped when north.
            var leftSide = (dir == "south") == isRightArm;
            var clearX0 = leftSide ? 0 : 12;
            var clearX1 = leftSide ? 3 : 15;
            var stumpX = leftSide ? 4 : 11;
            var inward = leftSide ? 1 : -1;

            for (var y = 10; y <= 17 && y < fh; y++)
            for (var x = clearX0; x <= clearX1 && x < fw; x++)
                px[(oy + y) * sw + (ox + x)] = Color.Transparent;

            // Bloody shoulder socket + exposed humerus bone + drips down torso flank.
            PaintOpaque(px, sw, ox, oy, fw, fh, stumpX, 11, cBone);
            PaintOpaque(px, sw, ox, oy, fw, fh, stumpX, 12, cCrimson);
            PaintOpaque(px, sw, ox, oy, fw, fh, stumpX, 13, cOxblood);
            PaintOpaque(px, sw, ox, oy, fw, fh, stumpX + inward, 11, cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, stumpX + inward, 12, cOxblood);
            PaintOpaque(px, sw, ox, oy, fw, fh, stumpX, 14, cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, stumpX, 15, cCrimson);
            return;
        }

        // Side views: the near arm sits directly on the torso flank; mark a torn bloody shoulder socket.
        var isNearArm = (dir == "east" && isRightArm) || (dir == "west" && !isRightArm);
        if (isNearArm)
        {
            var sx = dir == "east" ? 7 : 8;
            PaintOpaque(px, sw, ox, oy, fw, fh, sx, 11, cBone);
            PaintOpaque(px, sw, ox, oy, fw, fh, sx - 1, 11, cOxblood);
            PaintOpaque(px, sw, ox, oy, fw, fh, sx + 1, 11, cCrimson);
            PaintOpaque(px, sw, ox, oy, fw, fh, sx, 12, cOxblood);
            PaintOpaque(px, sw, ox, oy, fw, fh, sx, 13, cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, sx, 14, cCrimson);
            PaintOpaque(px, sw, ox, oy, fw, fh, sx, 15, cBlood);
        }
        else
        {
            var sx = dir == "east" ? 9 : 6;
            PaintOpaque(px, sw, ox, oy, fw, fh, sx, 11, cBlood);
            PaintOpaque(px, sw, ox, oy, fw, fh, sx, 12, cOxblood);
        }
    }

    private static void CarveLeg(
        Color[] px, int sw, int ox, int oy, int fw, int fh, string dir, bool isRightLeg,
        Color cOxblood, Color cBlood, Color cCrimson, Color cBone)
    {
        if (dir is "south" or "north")
        {
            var leftSide = (dir == "south") == isRightLeg;
            var clearX0 = leftSide ? 3 : 8;
            var clearX1 = leftSide ? 7 : 12;
            var stumpX0 = leftSide ? 5 : 8;
            var stumpX1 = leftSide ? 7 : 10;

            for (var y = 17; y < fh; y++)
            for (var x = clearX0; x <= clearX1 && x < fw; x++)
                px[(oy + y) * sw + (ox + x)] = Color.Transparent;

            for (var x = stumpX0; x <= stumpX1; x++)
            {
                PaintOpaque(px, sw, ox, oy, fw, fh, x, 16, x == (stumpX0 + stumpX1) / 2 ? cCrimson : cBlood);
                Set(px, sw, ox, oy, fw, fh, x, 17, x == (stumpX0 + stumpX1) / 2 ? cBone : cOxblood);
            }

            return;
        }

        // Side profile: remove one stride half below row 17 and paint bloody thigh stump.
        var frontHalf = (dir == "east") == isRightLeg;
        var sx0 = frontHalf ? 8 : 4;
        var sx1 = frontHalf ? 11 : 7;
        for (var y = 18; y < fh; y++)
        for (var x = sx0; x <= sx1 && x < fw; x++)
            px[(oy + y) * sw + (ox + x)] = Color.Transparent;

        var mid = (sx0 + sx1) / 2;
        PaintOpaque(px, sw, ox, oy, fw, fh, mid, 17, cBone);
        PaintOpaque(px, sw, ox, oy, fw, fh, mid - 1, 17, cOxblood);
        PaintOpaque(px, sw, ox, oy, fw, fh, mid + 1, 17, cCrimson);
        PaintOpaque(px, sw, ox, oy, fw, fh, mid, 16, cBlood);
    }

    private static void PaintOpaque(Color[] px, int sw, int ox, int oy, int fw, int fh, int x, int y, Color color)
    {
        if (x < 0 || x >= fw || y < 0 || y >= fh)
            return;
        var idx = (oy + y) * sw + (ox + x);
        if (px[idx].A > 0)
            px[idx] = color;
    }

    private static void Set(Color[] px, int sw, int ox, int oy, int fw, int fh, int x, int y, Color color)
    {
        if (x < 0 || x >= fw || y < 0 || y >= fh)
            return;
        px[(oy + y) * sw + (ox + x)] = color;
    }
}

/// <summary>
/// GPU texture cache for visibly wounded/dismembered character walk sheets and extracted severed limb textures.
/// Unharmed characters incur zero allocations; damaged sheets rebake only when <see cref="BodyDamageState.Version"/> changes.
/// </summary>
public sealed class BodyGoreAtlas : IDisposable
{
    private const int MaxCachedActors = 96;

    private sealed class ActorEntry
    {
        public string SpriteId = "";
        public int Version = -1;
        public Texture2D? Sheet;
        public Texture2D? Silhouette;
    }

    private readonly Dictionary<string, ActorEntry> _actors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string SpriteId, DismemberedParts Part), Texture2D> _limbs = new();

    public bool TryGetDamagedCharacter(
        SpriteFactory sprites,
        string actorKey,
        string spriteId,
        BodyDamageState damage,
        out CharacterDef sheet,
        out Texture2D texture,
        out Texture2D? silhouette)
    {
        sheet = null!;
        texture = null!;
        silhouette = null;

        if (damage.Version <= 0 || !sprites.TryGetCharacter(spriteId, out sheet, out var baseTex))
            return false;

        if (_actors.TryGetValue(actorKey, out var entry) &&
            entry.Version == damage.Version &&
            string.Equals(entry.SpriteId, spriteId, StringComparison.OrdinalIgnoreCase) &&
            entry.Sheet is not null)
        {
            texture = entry.Sheet;
            silhouette = entry.Silhouette;
            return true;
        }

        if (_actors.Count >= MaxCachedActors && entry is null)
            EvictOne();

        var pixels = BodyGoreRaster.BakeDamagedSheet(sheet, damage);
        var silPixels = BodyGoreRaster.BuildSilhouette(pixels);
        var device = baseTex.GraphicsDevice;

        if (entry is null)
        {
            entry = new ActorEntry();
            _actors[actorKey] = entry;
        }

        if (entry.Sheet is null || entry.Sheet.Width != sheet.SheetWidth || entry.Sheet.Height != sheet.SheetHeight)
        {
            entry.Sheet?.Dispose();
            entry.Sheet = new Texture2D(device, sheet.SheetWidth, sheet.SheetHeight);
        }

        if (entry.Silhouette is null || entry.Silhouette.Width != sheet.SheetWidth || entry.Silhouette.Height != sheet.SheetHeight)
        {
            entry.Silhouette?.Dispose();
            entry.Silhouette = new Texture2D(device, sheet.SheetWidth, sheet.SheetHeight);
        }

        entry.Sheet.SetData(pixels);
        entry.Silhouette.SetData(silPixels);
        entry.SpriteId = spriteId;
        entry.Version = damage.Version;

        texture = entry.Sheet;
        silhouette = entry.Silhouette;
        return true;
    }

    public bool TryGetSeveredLimb(
        SpriteFactory sprites,
        string spriteId,
        DismemberedParts part,
        out Texture2D texture)
    {
        texture = null!;
        if (part is DismemberedParts.None or DismemberedParts.TorsoShredded)
            return false;

        var key = (spriteId.ToLowerInvariant(), part);
        if (_limbs.TryGetValue(key, out texture!))
            return true;

        if (!sprites.TryGetCharacter(spriteId, out var sheet, out var baseTex))
            return false;

        var pixels = BodyGoreRaster.ExtractSeveredPart(sheet, part, out var w, out var h);
        texture = new Texture2D(baseTex.GraphicsDevice, w, h);
        texture.SetData(pixels);
        _limbs[key] = texture;
        return true;
    }

    public void ClearActor(string actorKey)
    {
        if (_actors.Remove(actorKey, out var entry))
        {
            entry.Sheet?.Dispose();
            entry.Silhouette?.Dispose();
        }
    }

    public void Dispose()
    {
        foreach (var entry in _actors.Values)
        {
            entry.Sheet?.Dispose();
            entry.Silhouette?.Dispose();
        }
        _actors.Clear();

        foreach (var tex in _limbs.Values)
            tex.Dispose();
        _limbs.Clear();
    }

    private void EvictOne()
    {
        using var it = _actors.GetEnumerator();
        if (it.MoveNext())
            ClearActor(it.Current.Key);
    }
}
