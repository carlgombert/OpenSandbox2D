using Microsoft.Xna.Framework;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Seasons;

/// <summary>
/// Generates a winter-coat + cozy-scarf variant of an NPC's 16x24 walk sheet using palette colors only.
/// Preserves head/face/hair/silhouette and excludes special/non-human sprites. Pure pixel transform.
/// </summary>
public static class SeasonNpcWardrobe
{
    public static bool SupportsWinterCoat(string spriteId)
    {
        if (string.IsNullOrWhiteSpace(spriteId))
            return false;
        var id = spriteId.ToLowerInvariant();
        if (id.StartsWith("player", StringComparison.Ordinal) ||
            id.StartsWith("look_", StringComparison.Ordinal) ||
            id.StartsWith("arena_", StringComparison.Ordinal) ||
            id.Contains("fish", StringComparison.Ordinal) ||
            id.Contains("piggy", StringComparison.Ordinal) ||
            id.Contains("hotdog", StringComparison.Ordinal) ||
            id.Contains("riot", StringComparison.Ordinal))
        {
            return false;
        }

        return id.StartsWith("npc_", StringComparison.Ordinal) ||
               id.StartsWith("civilian_", StringComparison.Ordinal) ||
               id.StartsWith("bg_", StringComparison.Ordinal) ||
               id.StartsWith("police_", StringComparison.Ordinal);
    }

    /// <summary>Builds a winter-bundled copy of a character sheet (dark wool coat + scarf + collar trim).</summary>
    public static CharacterDef BuildWinterCoat(CharacterDef source)
    {
        var pal = SeasonPalette.Current;
        var seed = StableHash.Of(source.Id);
        var isPolice = source.Id.Contains("police", StringComparison.OrdinalIgnoreCase) ||
                       source.Id.Contains("militia", StringComparison.OrdinalIgnoreCase) ||
                       source.Id.Contains("guard", StringComparison.OrdinalIgnoreCase);

        // Militia/police get dark navy winter greatcoats; civilians get varied warm wool coats & scarves
        var coat = isPolice
            ? pal.WinterCoatRamps[1]
            : pal.WinterCoatRamps[seed % (uint)pal.WinterCoatRamps.Length];
        var scarf = isPolice
            ? pal.WinterScarfRamps[4]
            : pal.WinterScarfRamps[(seed / 7) % (uint)pal.WinterScarfRamps.Length];

        var trimLight = Palette.Named("wool");
        var trimDark = Palette.Named("ashtray");
        var button = Palette.Named("charcoal");

        var pixels = (Color[])source.Pixels.Clone();
        var fw = source.FrameWidth;
        var fh = source.FrameHeight;
        var sheetW = source.SheetWidth;

        // Only process standard 16x24 character sheets
        if (fw != 16 || fh != 24)
            return new CharacterDef(source.Id + "#winter", fw, fh, source.FrameCount, source.DirOrder, pixels);

        var dirCount = source.DirOrder.Count;
        // Columns 0..13 are standing/walking/running/sitting/kneeling (14..15 are crawl where body is horizontal)
        var maxCol = Math.Min(source.FrameCount, 14);

        for (var dirIdx = 0; dirIdx < dirCount; dirIdx++)
        {
            var dir = source.DirOrder[dirIdx];
            var isSouth = string.Equals(dir, "south", StringComparison.OrdinalIgnoreCase);
            var isNorth = string.Equals(dir, "north", StringComparison.OrdinalIgnoreCase);

            for (var col = 0; col < maxCol; col++)
            {
                var fx0 = col * fw;
                var fy0 = dirIdx * fh;
                // Sitting/kneeling frames (12, 13) shift torso down by 2px
                var yShift = col is 12 or 13 ? 2 : (col is 8 or 9 or 10 ? 1 : 0);

                var scarfY = 10 + yShift;
                var coatTop = 11 + yShift;
                var coatBottom = Math.Min(fh - 5, 17 + yShift);

                for (var ly = scarfY; ly <= coatBottom; ly++)
                {
                    if (ly < 0 || ly >= fh) continue;
                    var rowOff = (fy0 + ly) * sheetW + fx0;

                    for (var lx = 2; lx <= 13; lx++)
                    {
                        var c = pixels[rowOff + lx];
                        if (c.A == 0)
                            continue;
                        // Keep hands/skin intact so characters holding weapons or waving look natural
                        if (pal.SkinColors.Contains(c))
                            continue;

                        if (ly == scarfY)
                        {
                            // Cozy wrapped scarf across neck/collar (central columns)
                            if (lx >= 5 && lx <= 10)
                                pixels[rowOff + lx] = lx <= 6 ? scarf[2] : (lx >= 9 ? scarf[0] : scarf[1]);
                            continue;
                        }

                        // Fur/wool collar highlight at the top of the coat
                        if (ly == coatTop && lx >= 5 && lx <= 10)
                        {
                            pixels[rowOff + lx] = lx <= 7 ? trimLight : trimDark;
                            continue;
                        }

                        // Coat body: shade from upper-left (lx smaller = brighter)
                        var luma = ArtCanvas.Luma(c);
                        // Keep very dark outer outlines dark (coat[0])
                        if (luma < 0.16f)
                        {
                            pixels[rowOff + lx] = coat[0];
                        }
                        else if (lx <= 6)
                        {
                            pixels[rowOff + lx] = coat[2];
                        }
                        else if (lx >= 10)
                        {
                            pixels[rowOff + lx] = coat[0];
                        }
                        else
                        {
                            pixels[rowOff + lx] = coat[1];
                        }

                        // South-facing: dangling scarf tail on left chest + coat buttons down center
                        if (isSouth && lx == 6 && (ly == coatTop + 1 || ly == coatTop + 2))
                            pixels[rowOff + lx] = scarf[1];
                        else if (isSouth && lx == 8 && (ly == coatTop + 2 || ly == coatTop + 4))
                            pixels[rowOff + lx] = button;
                        else if (isNorth && ly == coatBottom)
                            pixels[rowOff + lx] = coat[0];
                    }
                }
            }
        }

        return new CharacterDef(source.Id + "#winter", fw, fh, source.FrameCount, source.DirOrder, pixels);
    }
}
