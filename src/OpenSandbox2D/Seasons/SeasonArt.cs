using Microsoft.Xna.Framework;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Seasons;

/// <summary>
/// High-fidelity, palette-only seasonal art transforms for outdoor ground, trees, bushes, crops,
/// buildings (snow-covered roofs), street props, decals, and sky backdrops. Pure pixel ops; no GPU.
/// </summary>
public static class SeasonArt
{
    private enum PropKind
    {
        None,
        OakTree,
        BirchTree,
        PoplarTree,
        EvergreenTree,
        Bush,
        Flowerbed,
        Weed,
        CropCorn,
        CropSunflower,
        CropCabbage,
        Building,
        LampPost,
        OutdoorSolid
    }

    /// <summary>True if a map id is an outdoor map that should receive seasonal art.</summary>
    public static bool IsOutdoorMap(string mapId) =>
        !string.IsNullOrWhiteSpace(mapId) &&
        !mapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Transforms a freshly baked outdoor ground buffer in place using exact material classifications
    /// from <see cref="GroundPainter"/>. Summer is the baseline look and leaves pixels unchanged.
    /// </summary>
    public static void ApplyGround(
        Color[] pixels,
        short[] mats,
        IReadOnlyList<GroundMaterial> matDefs,
        int pw,
        int ph,
        SeasonStage stage,
        int seed)
    {
        if (stage.Season == Season.Summer)
            return;

        var pal = SeasonPalette.Current;
        var s = stage.Season;
        var prog = stage.T; // 0.125 .. 0.875 through season

        for (var y = 0; y < ph; y++)
        {
            var row = y * pw;
            for (var x = 0; x < pw; x++)
            {
                var idx = row + x;
                var m = mats[idx];
                if (m < 0 || m >= matDefs.Count)
                    continue;
                var c = pixels[idx];
                if (c.A == 0)
                    continue;

                var key = matDefs[m].Key;
                pixels[idx] = s switch
                {
                    Season.Spring => TransformGroundSpring(c, key, x, y, seed, pal, prog),
                    Season.Fall => TransformGroundFall(c, key, x, y, seed, pal, prog),
                    Season.Winter => TransformGroundWinter(c, key, mats, matDefs, pw, ph, x, y, seed, pal, prog),
                    _ => c
                };
            }
        }
    }

    private static Color TransformGroundSpring(
        Color c, string key, int x, int y, int seed, SeasonPalette pal, float prog)
    {
        if (key is "grass" or "tallgrass")
        {
            var outC = pal.GrassColors.Contains(c)
                ? SeasonPalette.MapByLuma(c, pal.SpringGrass, 0.14f, 0.56f)
                : c;

            // Clumped spring wildflower blossoms (daisies, pink clover, buttercups)
            var patch = SeasonNoise.Clumps(x, y, 18f, seed + 41);
            if (patch > 0.57f)
            {
                var h = SeasonNoise.Hash01(x, y, seed + 83);
                if (h > 0.945f)
                {
                    var fi = (int)(SeasonNoise.Hash(x / 5, y / 5, seed + 17) % (uint)pal.SpringWildflowers.Length);
                    return pal.SpringWildflowers[fi];
                }
            }
            return outC;
        }

        if (key is "path" or "sidewalk" or "plaza" or "cobble")
        {
            // Occasional stray pink/white blossom petals drifted onto paths
            var drift = SeasonNoise.Clumps(x, y, 26f, seed + 55);
            if (drift > 0.68f && SeasonNoise.Hash01(x, y, seed + 91) > 0.992f)
                return pal.SpringBlossom[SeasonNoise.Hash(x, y, seed + 12) % 2 == 0 ? 3 : 5];
        }

        return c;
    }

    private static Color TransformGroundFall(
        Color c, string key, int x, int y, int seed, SeasonPalette pal, float prog)
    {
        if (key is "grass" or "tallgrass")
        {
            var clump = SeasonNoise.Clumps(x, y, 24f, seed + 19);
            var outC = c;
            if (pal.GrassColors.Contains(c))
            {
                // Shift grass toward dry olive/ochre/hay with richer autumnal patches
                var shift = 0.06f * (clump - 0.5f) + 0.05f * prog;
                outC = SeasonPalette.MapByLuma(c, pal.FallGrass, 0.16f - shift, 0.62f - shift);
            }

            // Scattered fallen orange/red/gold leaf clusters on grass
            var leafClump = SeasonNoise.Clumps(x, y, 16f, seed + 211);
            var threshold = 0.945f - prog * 0.045f;
            if (leafClump > 0.54f && SeasonNoise.Hash01(x, y, seed + 223) > threshold)
            {
                var li = (int)(SeasonNoise.Hash(x / 2, y / 2, seed + 239) % (uint)pal.FallGroundLeaves.Length);
                return pal.FallGroundLeaves[li];
            }
            return outC;
        }

        if (key is "path" or "dirt" or "sidewalk" or "plaza" or "cobble" or "asphalt" or "gravel")
        {
            var leafClump = SeasonNoise.Clumps(x, y, 18f, seed + 307);
            var threshold = key is "path" or "dirt" ? 0.968f - prog * 0.02f : 0.980f - prog * 0.015f;
            if (leafClump > 0.60f && SeasonNoise.Hash01(x, y, seed + 313) > threshold)
            {
                var li = (int)(SeasonNoise.Hash(x / 2, y / 2, seed + 331) % (uint)pal.FallGroundLeaves.Length);
                return pal.FallGroundLeaves[li];
            }
        }

        return c;
    }

    private static Color TransformGroundWinter(
        Color c, string key, short[] mats, IReadOnlyList<GroundMaterial> matDefs,
        int pw, int ph, int x, int y, int seed, SeasonPalette pal, float prog)
    {
        var drift = SeasonNoise.Clumps(x, y, 22f, seed + 503);
        var fine = SeasonNoise.Value(x, y, 6f, seed + 521);

        if (key is "grass" or "tallgrass")
        {
            // Sculpted snowpack with subtle wind-drift ridges (lit upper-left, cool blue-grey troughs)
            var ridge = SeasonNoise.Value(x + y * 0.35f, y - x * 0.15f, 14f, seed + 547);
            var snowVal = Math.Clamp(0.42f + drift * 0.38f + ridge * 0.25f + (fine - 0.5f) * 0.12f, 0f, 1f);

            // Preserve subtle dark contact shadow if original pixel was darkened
            var origLuma = ArtCanvas.Luma(c);
            if (origLuma < 0.22f)
                snowVal *= 0.55f;

            // Occasional frozen reed/grass tuft poking through tallgrass snow
            if (key == "tallgrass" && drift < 0.32f && SeasonNoise.Hash01(x, y, seed + 563) > 0.91f)
                return Palette.Named("khaki");

            return SeasonPalette.Step(pal.WinterSnow, snowVal);
        }

        if (key is "dirt" or "mud" or "sand" or "gravel" or "ballast")
        {
            // Patchy snow blanket leaving trodden frosty dirt/sand trails peeking through
            var cover = drift * 0.75f + fine * 0.25f;
            var cutoff = key == "sand" ? 0.42f : 0.36f;
            if (cover > cutoff)
            {
                var snowT = Math.Clamp((cover - cutoff) / (1f - cutoff) * 0.7f + 0.3f, 0f, 1f);
                return SeasonPalette.Step(pal.WinterSnow, snowT);
            }
            return SeasonPalette.MapByLuma(c, pal.WinterFrozenSoil, 0.15f, 0.70f);
        }

        if (key is "path" or "cobble" or "plaza" or "sidewalk" or "asphalt" or "platform" or "dock")
        {
            // Banked snowdrifts near soft borders (grass/dirt) + feathered pixel-dithered snow edges
            var nearSoft = NearSoftMaterial(mats, matDefs, pw, ph, x, y, 6);
            var veryNearSoft = nearSoft && NearSoftMaterial(mats, matDefs, pw, ph, x, y, 2);
            var snowChance = veryNearSoft ? 0.30f : (nearSoft ? 0.46f : 0.72f);
            var cover = drift * 0.78f + fine * 0.22f;
            var edgeFeather = (SeasonNoise.Hash01(x, y, seed + 577) - 0.5f) * 0.08f;
            if (cover + edgeFeather > snowChance)
            {
                var depth = Math.Clamp((cover - snowChance) / (1f - snowChance), 0f, 1f);
                var snowT = Math.Clamp(depth * 0.68f + 0.30f, 0.22f, 1f);
                return SeasonPalette.Step(pal.WinterSnow, snowT);
            }
            // Subtle frosty sheen right at the drift fringe
            if (cover > snowChance - 0.045f && SeasonNoise.Hash01(x, y, seed + 587) > 0.62f)
                return Palette.Named("mist");
            return c;
        }

        if (key == "water")
        {
            // Icy frost rim along water edges, colder deep-slate water in the middle
            if (NearNonWater(mats, matDefs, pw, ph, x, y, 3) && drift > 0.38f)
                return SeasonPalette.Step(pal.WinterIceRim, Math.Clamp(drift * 1.1f, 0f, 1f));
            if (pal.WaterColors.Contains(c))
                return SeasonPalette.MapByLuma(c, pal.WinterWater, 0.12f, 0.75f);
            return c;
        }

        return c;
    }

    private static bool NearSoftMaterial(short[] mats, IReadOnlyList<GroundMaterial> matDefs, int pw, int ph, int x, int y, int r)
    {
        for (var dy = -r; dy <= r; dy += 2)
        for (var dx = -r; dx <= r; dx += 2)
        {
            var nx = x + dx;
            var ny = y + dy;
            if (nx < 0 || ny < 0 || nx >= pw || ny >= ph)
                continue;
            var m = mats[ny * pw + nx];
            if (m >= 0 && m < matDefs.Count && matDefs[m].Key is "grass" or "tallgrass" or "dirt")
                return true;
        }
        return false;
    }

    private static bool NearNonWater(short[] mats, IReadOnlyList<GroundMaterial> matDefs, int pw, int ph, int x, int y, int r)
    {
        for (var dy = -r; dy <= r; dy++)
        for (var dx = -r; dx <= r; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if (nx < 0 || ny < 0 || nx >= pw || ny >= ph)
                continue;
            var m = mats[ny * pw + nx];
            if (m >= 0 && m < matDefs.Count && !matDefs[m].Water)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Produces a seasonally transformed pixel copy for a prop (returns null if the prop does not change
    /// for this stage, so callers can reuse the baseline texture without allocating).
    /// </summary>
    public static Color[]? TransformProp(PropDef def, SeasonStage stage)
    {
        if (stage.Season == Season.Summer)
            return null;

        var kind = ClassifyProp(def);
        if (kind == PropKind.None)
            return null;

        // Non-vegetation outdoor props only change in winter (snow dusting / garlands) or buildings in fall/winter
        if (kind == PropKind.OutdoorSolid && stage.Season != Season.Winter)
            return null;
        if (kind == PropKind.LampPost && stage.Season != Season.Winter)
            return null;
        if (kind == PropKind.Building && stage.Season == Season.Spring)
            return null;

        var pixels = (Color[])def.Pixels.Clone();
        var seed = (int)(StableHash.Of(def.Id) & 0xFFFF);
        var roofDepth = def.Building ? def.EffectiveHitbox.H : 0;
        var cv = new ArtCanvas(pixels, def.Width, def.Height, seed: seed) { RoofDepth = roofDepth };
        var pal = SeasonPalette.Current;

        switch (kind)
        {
            case PropKind.OakTree:
                TransformDeciduousTree(cv, def, stage, pal, isBirch: false, isPoplar: false);
                break;
            case PropKind.BirchTree:
                TransformDeciduousTree(cv, def, stage, pal, isBirch: true, isPoplar: false);
                break;
            case PropKind.PoplarTree:
                TransformDeciduousTree(cv, def, stage, pal, isBirch: false, isPoplar: true);
                break;
            case PropKind.EvergreenTree:
                TransformEvergreenTree(cv, stage, pal);
                break;
            case PropKind.Bush:
                TransformBush(cv, def, stage, pal);
                break;
            case PropKind.Flowerbed:
                TransformFlowerbed(cv, def, stage, pal);
                break;
            case PropKind.Weed:
                TransformWeed(cv, stage, pal);
                break;
            case PropKind.CropCorn:
                TransformCrop(cv, stage, pal, cropKind: 0);
                break;
            case PropKind.CropSunflower:
                TransformCrop(cv, stage, pal, cropKind: 1);
                break;
            case PropKind.CropCabbage:
                TransformCrop(cv, stage, pal, cropKind: 2);
                break;
            case PropKind.Building:
                TransformBuilding(cv, def, stage, pal);
                break;
            case PropKind.LampPost:
                TransformLampPostWinter(cv, pal);
                break;
            case PropKind.OutdoorSolid:
                ApplyTopSnowDusting(cv, pal, maxDepth: 2);
                break;
        }

        return pixels;
    }

    private static PropKind ClassifyProp(PropDef def)
    {
        var id = def.Id.ToLowerInvariant();
        if (id.EndsWith("_glow", StringComparison.Ordinal))
            return PropKind.None;
        if (def.Building)
            return PropKind.Building;
        if (id is "tree_oak" or "tree_linden_b")
            return PropKind.OakTree;
        if (id is "tree_birch" or "tree_birch_b")
            return PropKind.BirchTree;
        if (id == "tree_poplar")
            return PropKind.PoplarTree;
        if (id is "tree_pine" or "tree_spruce" or "tree_spruce_blue")
            return PropKind.EvergreenTree;
        if (id.StartsWith("bush_", StringComparison.Ordinal) || id == "hedge_low")
            return PropKind.Bush;
        if (id.StartsWith("flowerbed_", StringComparison.Ordinal) || id is "planter" or "planter_concrete" or "tire_planter" or "flower_stall")
            return PropKind.Flowerbed;
        if (id is "weed_clump" or "weed_dry" or "reeds")
            return PropKind.Weed;
        if (id == "crop_corn")
            return PropKind.CropCorn;
        if (id == "crop_sunflower")
            return PropKind.CropSunflower;
        if (id == "crop_cabbage")
            return PropKind.CropCabbage;
        if (id is "lamp_post" or "lamp_post_bright")
            return PropKind.LampPost;

        // Outdoor street/farm/rail props that realistically collect snow on top in winter
        if (id.StartsWith("car_", StringComparison.Ordinal) ||
            id.StartsWith("fence_", StringComparison.Ordinal) ||
            id.StartsWith("container_", StringComparison.Ordinal) ||
            id.StartsWith("kiosk_", StringComparison.Ordinal) ||
            id.StartsWith("grave_", StringComparison.Ordinal) ||
            id is "bench" or "bus_stop" or "phone_booth" or "dumpster" or "trash_urn" or
            "kvass_barrel" or "haystack" or "tractor" or "well" or "water_tower" or "scarecrow" or
            "platform_canopy" or "station_kiosk" or "ticket_machine" or "notice_board" or
            "dacha_gate" or "guard_booth" or "gai_booth" or "woodpile" or "barrels" or
            "crate" or "crate_stack" or "trolleybus" or "trolleybus_w" or "van_liquor" or "van_liquor_w" or
            "armored_van" or "monument" or "fountain_big" or "lifeguard_tower" or "rowboat")
        {
            return PropKind.OutdoorSolid;
        }

        return PropKind.None;
    }

    private static void TransformDeciduousTree(
        ArtCanvas cv, PropDef def, SeasonStage stage, SeasonPalette pal, bool isBirch, bool isPoplar)
    {
        var trunkSet = isBirch ? pal.BirchBarkColors : pal.BarkColors;

        if (stage.Season == Season.Spring)
        {
            var leafRamp = isBirch ? pal.SpringBirchFoliage : pal.SpringFoliage;
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0 || !pal.FoliageColors.Contains(c) || trunkSet.Contains(c))
                    continue;

                var luma = ArtCanvas.Luma(c);
                // Oak/linden: lush airy cherry/apple blossom clusters; birch: bright chartreuse spring leaves with tiny pale buds
                if (!isPoplar && !isBirch && y < cv.Height * 0.68f)
                {
                    var clump = cv.Noise(x, y, 4.5f, 17);
                    var sunBias = (1f - (float)x / cv.Width) * 0.12f + (1f - (float)y / cv.Height) * 0.10f;
                    if (clump + sunBias > 0.56f && luma > 0.22f)
                    {
                        var bt = Math.Clamp((luma - 0.20f) / 0.45f, 0f, 1f);
                        cv[x, y] = SeasonPalette.Step(pal.SpringBlossom, bt);
                        continue;
                    }
                }
                else if (isBirch && y < cv.Height * 0.55f && luma > 0.42f && cv.Noise(x, y, 4f, 19) > 0.68f && cv.Hash(x, y, 23) > 0.52f)
                {
                    cv[x, y] = cv.Hash(x, y, 27) > 0.5f ? Palette.Named("pinklight") : Palette.Named("ivory");
                    continue;
                }

                cv[x, y] = SeasonPalette.MapByLuma(c, leafRamp, 0.14f, 0.62f);
            }
            return;
        }

        if (stage.Season == Season.Fall)
        {
            var baseRamp = isBirch ? pal.FallBirch : (isPoplar ? pal.FallPoplar : pal.FallOak);
            var altRamp = isBirch ? pal.FallBirch : (isPoplar ? pal.FallBirch : pal.FallMaple);
            // Alternate trees slightly between fiery orange and deep crimson/gold
            var useAlt = (cv.Seed & 1) == 1 && !isBirch;
            var primary = useAlt ? altRamp : baseRamp;

            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0 || !pal.FoliageColors.Contains(c) || trunkSet.Contains(c))
                    continue;

                // Late fall thins a few outer edge pixels for crisp autumn silhouettes
                if (stage.Step >= 2 && IsEdgePixel(cv, x, y) && cv.Hash(x, y, 41) < 0.16f * (stage.Step - 1))
                {
                    cv[x, y] = Color.Transparent;
                    continue;
                }

                var patch = cv.Noise(x, y, 7f, 29);
                var ramp = patch > 0.62f && !isBirch ? (useAlt ? baseRamp : altRamp) : primary;
                cv[x, y] = SeasonPalette.MapByLuma(c, ramp, 0.15f, 0.68f);
            }
            return;
        }

        if (stage.Season == Season.Winter)
        {
            // Bare deciduous tree: strip canopy foliage, preserve trunk, draw skeletal branches + snow caps!
            // Find crown bounding box before stripping so branches fill the exact natural crown shape.
            int crownTop = cv.Height, crownBottom = 0, crownLeft = cv.Width, crownRight = 0;
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0)
                    continue;
                if (pal.FoliageColors.Contains(c) && !trunkSet.Contains(c))
                {
                    if (y < crownTop) crownTop = y;
                    if (y > crownBottom) crownBottom = y;
                    if (x < crownLeft) crownLeft = x;
                    if (x > crownRight) crownRight = x;
                    cv[x, y] = Color.Transparent;
                }
            }

            DrawBareBranches(cv, def, pal, isBirch, isPoplar, crownTop, crownBottom, crownLeft, crownRight);
            ApplyBranchSnowCaps(cv);
        }
    }

    /// <summary>Places delicate snow caps 1px ABOVE bare branches so dark branch silhouettes remain crisp against snow.</summary>
    private static void ApplyBranchSnowCaps(ArtCanvas cv)
    {
        var snowWhite = Palette.Named("white");
        var snowFrost = Palette.Named("frost");
        var maxY = (int)(cv.Height * 0.68f);
        var caps = new List<(int x, int y)>();
        for (var y = 1; y < maxY; y++)
        for (var x = 1; x < cv.Width - 1; x++)
        {
            // Sit snow on top of horizontal/angled branches (transparent pixel directly above an opaque branch pixel)
            if (!cv.Opaque(x, y) && cv.Opaque(x, y + 1) && (cv.Opaque(x - 1, y + 1) || cv.Opaque(x + 1, y + 1)))
            {
                if (cv.Hash(x, y, 317) > 0.42f)
                    caps.Add((x, y));
            }
        }

        foreach (var (x, y) in caps)
            cv[x, y] = x < cv.Width * 0.55f ? snowWhite : snowFrost;
    }

    private static void DrawBareBranches(
        ArtCanvas cv, PropDef def, SeasonPalette pal, bool isBirch, bool isPoplar,
        int crownTop, int crownBottom, int crownLeft, int crownRight)
    {
        var cx = def.AnchorX;
        var barkDark = isBirch ? Palette.Named("graphite") : Palette.Named("trunkshadow");
        var barkMid = isBirch ? Palette.Named("slate") : Palette.Named("bark");
        var barkLit = isBirch ? Palette.Named("ash") : Palette.Named("barkmid");
        var barkHi = isBirch ? Palette.Named("fog") : Palette.Named("barklight");

        // Find highest remaining trunk pixel near anchorX
        var trunkTop = cv.Height - 10;
        for (var y = 0; y < cv.Height; y++)
        {
            if (cv.Opaque(cx, y) || cv.Opaque(cx - 1, y) || cv.Opaque(cx + 1, y))
            {
                trunkTop = y;
                break;
            }
        }

        var topTarget = Math.Max(3, crownTop + 2);
        var forkY = Math.Min(trunkTop + 4, (crownTop + crownBottom) / 2 + 6);

        // Extend central leader up into crown
        DrawTaperedBranch(cv, cx, trunkTop + 2, cx + (cv.Seed % 3) - 1, topTarget + 4, 2.2f, 1f, barkDark, barkMid, barkLit, barkHi, isBirch);

        if (isPoplar)
        {
            // Tall, upright columnar poplar branches hugging the central leader
            var count = 7;
            for (var i = 0; i < count; i++)
            {
                var side = (i & 1) == 0 ? -1 : 1;
                var sy = Math.Clamp(trunkTop + 2 - i * 5, topTarget + 6, cv.Height - 16);
                var reachX = cx + side * (4 + (i % 3) * 2);
                var reachY = Math.Max(topTarget, sy - 9 - (i % 2) * 3);
                DrawTaperedBranch(cv, cx, sy, reachX, reachY, 1.4f, 0.8f, barkDark, barkMid, barkLit, barkHi, false);
                DrawTaperedBranch(cv, (cx + reachX) / 2, (sy + reachY) / 2, reachX + side * 2, Math.Max(2, reachY - 4), 1f, 0.7f, barkDark, barkMid, barkLit, barkHi, false);
            }
            return;
        }

        // Main structural limbs radiating left, right, and upward into the crown silhouette
        var spanL = Math.Max(6, cx - crownLeft - 2);
        var spanR = Math.Max(6, crownRight - cx - 2);
        var limbs = isBirch
            ? new (int dx, int dy, float w0)[]
            {
                (-spanL, -(forkY - topTarget) * 2 / 3, 1.6f),
                (spanR, -(forkY - topTarget) * 2 / 3, 1.6f),
                (-spanL * 2 / 3, -(forkY - topTarget), 1.3f),
                (spanR * 2 / 3, -(forkY - topTarget), 1.3f),
                (-spanL + 2, -(forkY - topTarget) / 3, 1.2f),
                (spanR - 2, -(forkY - topTarget) / 3, 1.2f),
            }
            : new (int dx, int dy, float w0)[]
            {
                (-spanL, -(forkY - topTarget) / 2, 2.5f),
                (spanR, -(forkY - topTarget) / 2, 2.5f),
                (-spanL * 3 / 4, -(forkY - topTarget) + 2, 2.0f),
                (spanR * 3 / 4, -(forkY - topTarget) + 2, 2.0f),
                (-spanL / 3, -(forkY - topTarget), 1.6f),
                (spanR / 3, -(forkY - topTarget), 1.6f),
                (-spanL + 3, -(forkY - topTarget) / 4, 1.5f),
                (spanR - 3, -(forkY - topTarget) / 4, 1.5f),
            };

        for (var i = 0; i < limbs.Length; i++)
        {
            var (dx, dy, w0) = limbs[i];
            var sy = Math.Clamp(forkY - (i / 2) * 4, topTarget + 8, trunkTop + 4);
            var ex = Math.Clamp(cx + dx, 2, cv.Width - 3);
            var ey = Math.Clamp(sy + dy, 2, sy - 4);
            DrawTaperedBranch(cv, cx, sy, ex, ey, w0, 0.9f, barkDark, barkMid, barkLit, barkHi, isBirch);

            // Secondary twigs forking off midpoint
            var mx = (cx + ex) / 2;
            var my = (sy + ey) / 2;
            var twigSide = dx < 0 ? -1 : 1;
            DrawTaperedBranch(cv, mx, my, Math.Clamp(mx + twigSide * 5, 1, cv.Width - 2), Math.Max(2, my - 7), 1.1f, 0.7f, barkDark, barkMid, barkLit, barkHi, isBirch);
            DrawTaperedBranch(cv, (mx + ex) / 2, (my + ey) / 2, Math.Clamp(ex - twigSide * 3, 1, cv.Width - 2), Math.Max(2, ey - 5), 0.9f, 0.7f, barkDark, barkMid, barkLit, barkHi, isBirch);
        }
    }

    private static void DrawTaperedBranch(
        ArtCanvas cv, int x0, int y0, int x1, int y1, float w0, float w1,
        Color dark, Color mid, Color lit, Color hi, bool birch)
    {
        var steps = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
        for (var i = 0; i <= steps; i++)
        {
            var t = (float)i / steps;
            var px = (int)MathF.Round(x0 + (x1 - x0) * t);
            var py = (int)MathF.Round(y0 + (y1 - y0) * t);
            var r = (int)MathF.Floor((w0 + (w1 - w0) * t) * 0.5f);

            for (var oy = -r; oy <= r; oy++)
            for (var ox = -r; ox <= r; ox++)
            {
                var x = px + ox;
                var y = py + oy;
                if (x < 0 || y < 0 || x >= cv.Width || y >= cv.Height)
                    continue;
                Color c;
                if (ox < 0 || oy < 0)
                    c = birch ? hi : lit;
                else if (ox > 0 || oy > 0)
                    c = dark;
                else
                    c = mid;
                if (birch && cv.Hash(x, y, 71) < 0.14f)
                    c = Palette.Named("ink");
                cv[x, y] = c;
            }
        }
    }

    private static void TransformEvergreenTree(ArtCanvas cv, SeasonStage stage, SeasonPalette pal)
    {
        if (stage.Season == Season.Spring)
        {
            // Fresh bright spring tips on upper-left sunlit evergreen boughs
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0 || !pal.FoliageColors.Contains(c))
                    continue;
                if (ArtCanvas.Luma(c) > 0.36f && x < cv.Width * 0.6f && cv.Hash(x, y, 13) > 0.55f)
                    cv[x, y] = Palette.Named("mossbright");
            }
            return;
        }

        if (stage.Season == Season.Fall)
        {
            // Slightly deeper crisp autumn evergreens
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c == Palette.Named("sage"))
                    cv[x, y] = Palette.Named("pinelight");
            }
            return;
        }

        if (stage.Season == Season.Winter)
        {
            // Heavy snow-laden evergreen boughs draped over each pine/spruce/blue-spruce tier!
            var snowMask = new bool[cv.Width * cv.Height];
            for (var y = 0; y < cv.Height - 12; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0 || pal.BarkColors.Contains(c))
                    continue;

                // Exposed top edges OR tier crests (where foliage brightens on a new bough ledge)
                var exposedTop = !cv.Opaque(x, y - 1) || !cv.Opaque(x, y - 2);
                var boughCrest = (y % 7 <= 2) && ArtCanvas.Luma(c) > 0.25f && cv.Noise(x, y, 5f, 89) > 0.42f;
                if (exposedTop || boughCrest)
                    snowMask[y * cv.Width + x] = true;
            }

            // Thicken snow downward 1-2px for lush snowy pine branches
            for (var y = 0; y < cv.Height - 12; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                if (!snowMask[y * cv.Width + x])
                    continue;
                var depth = cv.Hash(x, y, 97) > 0.45f ? 2 : 1;
                for (var d = 0; d <= depth; d++)
                {
                    var ny = y + d;
                    if (ny >= cv.Height - 12 || !cv.Opaque(x, ny) || pal.BarkColors.Contains(cv[x, ny]))
                        break;
                    var lit = x < cv.Width * 0.55f ? 0.15f : -0.1f;
                    var t = Math.Clamp(1f - d * 0.28f + lit, 0.15f, 1f);
                    cv[x, ny] = SeasonPalette.Step(pal.EvergreenSnow, t);
                }
            }
        }
    }

    private static void TransformBush(ArtCanvas cv, PropDef def, SeasonStage stage, SeasonPalette pal)
    {
        if (stage.Season == Season.Spring)
        {
            var isLilac = def.Id.Contains("lilac", StringComparison.OrdinalIgnoreCase);
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0 || !pal.FoliageColors.Contains(c))
                    continue;
                if (y < cv.Height * 0.75f && cv.Hash(x, y, 107) > (isLilac ? 0.72f : 0.87f))
                {
                    cv[x, y] = isLilac
                        ? (cv.Hash(x, y, 109) > 0.5f ? Palette.Named("lavender") : Palette.Named("pinklight"))
                        : pal.SpringBlossom[3 + (int)(cv.Hash(x, y, 113) * 3f) % 3];
                }
                else
                {
                    cv[x, y] = SeasonPalette.MapByLuma(c, pal.SpringFoliage, 0.16f, 0.66f);
                }
            }
            return;
        }

        if (stage.Season == Season.Fall)
        {
            var ramp = (cv.Seed & 1) == 0 ? pal.FallOak : pal.FallPoplar;
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0)
                    continue;
                if (pal.FoliageColors.Contains(c))
                    cv[x, y] = SeasonPalette.MapByLuma(c, ramp, 0.16f, 0.66f);
                else if (c == Palette.Named("lavender") || c == Palette.Named("violet") || c == Palette.Named("mauve"))
                    cv[x, y] = Palette.Named("rust");
            }
            return;
        }

        if (stage.Season == Season.Winter)
        {
            // Winter bush: dark woody interior twigs topped by a pillowy snow mound with crisp cool-slate outline
            var origOpaque = new bool[cv.Width * cv.Height];
            for (var i = 0; i < origOpaque.Length; i++)
                origOpaque[i] = cv.Pixels[i].A > 0;

            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                if (!origOpaque[y * cv.Width + x])
                    continue;
                var relY = (float)y / Math.Max(1, cv.Height - 1);
                var snowEdge = 0.50f + (cv.Noise(x, y, 5f, 131) - 0.5f) * 0.22f;
                var isOuter = x == 0 || y == 0 || x == cv.Width - 1 || y == cv.Height - 1 ||
                              !origOpaque[y * cv.Width + x - 1] || !origOpaque[y * cv.Width + x + 1] ||
                              !origOpaque[(y - 1) * cv.Width + x] || !origOpaque[(y + 1) * cv.Width + x];
                if (relY < snowEdge)
                {
                    if (isOuter)
                    {
                        cv[x, y] = Palette.Named("coolgrey");
                    }
                    else
                    {
                        var lit = (1f - (float)x / cv.Width) * 0.25f + (1f - relY) * 0.45f;
                        cv[x, y] = SeasonPalette.Step(pal.EvergreenSnow, Math.Clamp(lit + 0.28f, 0.25f, 1f));
                    }
                }
                else
                {
                    // Bare wintry twigs & shadow underneath snow cap, with subtle frost flecks
                    var h = cv.Hash(x, y, 137);
                    cv[x, y] = isOuter ? Palette.Named("trunkshadow")
                        : (h > 0.86f ? Palette.Named("ice") : (h > 0.48f ? Palette.Named("barkmid") : Palette.Named("bark")));
                }
            }
        }
    }

    private static void TransformFlowerbed(ArtCanvas cv, PropDef def, SeasonStage stage, SeasonPalette pal)
    {
        if (stage.Season == Season.Spring)
        {
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0 || !pal.FoliageColors.Contains(c))
                    continue;
                if (y < cv.Height * 0.65f && cv.Hash(x, y, 149) > 0.80f)
                {
                    var fi = (int)(SeasonNoise.Hash(x, y, cv.Seed + 151) % (uint)pal.SpringWildflowers.Length);
                    cv[x, y] = pal.SpringWildflowers[fi];
                }
                else
                {
                    cv[x, y] = SeasonPalette.MapByLuma(c, pal.SpringFoliage, 0.16f, 0.66f);
                }
            }
            return;
        }

        if (stage.Season == Season.Fall)
        {
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0)
                    continue;
                if (pal.FoliageColors.Contains(c))
                    cv[x, y] = SeasonPalette.MapByLuma(c, pal.FallGrass, 0.16f, 0.66f);
            }
            return;
        }

        if (stage.Season == Season.Winter)
        {
            var isPlanter = def.Id is "planter" or "planter_concrete" or "tire_planter";
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0)
                    continue;
                if (pal.FoliageColors.Contains(c) || pal.GrassColors.Contains(c))
                {
                    if (isPlanter && y < cv.Height * 0.62f)
                    {
                        // Festive evergreen boughs + winter berries & snow in town planters
                        var h = cv.Hash(x, y, 163);
                        cv[x, y] = h > 0.82f ? Palette.Named("signalred")
                            : (h > 0.68f ? Palette.Named("frost") : Palette.Named("pine"));
                    }
                    else
                    {
                        cv[x, y] = SeasonPalette.Step(pal.EvergreenSnow, Math.Clamp(0.95f - (float)y / cv.Height * 0.5f, 0.25f, 1f));
                    }
                }
            }
            ApplyTopSnowDusting(cv, pal, maxDepth: 1);
        }
    }

    private static void TransformWeed(ArtCanvas cv, SeasonStage stage, SeasonPalette pal)
    {
        for (var y = 0; y < cv.Height; y++)
        for (var x = 0; x < cv.Width; x++)
        {
            var c = cv[x, y];
            if (c.A == 0)
                continue;
            if (stage.Season == Season.Spring && pal.GrassColors.Contains(c))
                cv[x, y] = SeasonPalette.MapByLuma(c, pal.SpringGrass, 0.16f, 0.66f);
            else if (stage.Season == Season.Fall && pal.GrassColors.Contains(c))
                cv[x, y] = SeasonPalette.MapByLuma(c, pal.FallGrass, 0.16f, 0.66f);
            else if (stage.Season == Season.Winter)
                cv[x, y] = y < cv.Height / 2 ? Palette.Named("frost") : Palette.Named("khaki");
        }
    }

    /// <summary>Farm crops: Spring sprouts, Summer full (baseline), Fall golden harvest, Winter frozen snow stubble.</summary>
    private static void TransformCrop(ArtCanvas cv, SeasonStage stage, SeasonPalette pal, int cropKind)
    {
        if (stage.Season == Season.Spring)
        {
            // Young seedlings: clear top half and paint tender bright spring sprouts near the base
            Array.Fill(cv.Pixels, Color.Transparent);
            var soil = Palette.Named("soildark");
            var sproutDark = Palette.Named("mossmid");
            var sproutMid = Palette.Named("applegreen");
            var sproutTip = Palette.Named("springleaf");
            var cols = cropKind == 2 ? new[] { 4, 11 } : new[] { 3, 8, 13 };
            foreach (var cx in cols)
            {
                if (cx >= cv.Width) continue;
                var by = cv.Height - 1;
                cv[cx, by] = soil;
                if (cx > 0) cv[cx - 1, by] = soil;
                if (cx + 1 < cv.Width) cv[cx + 1, by] = soil;
                cv[cx, by - 1] = sproutDark;
                cv[cx, by - 2] = sproutMid;
                cv[cx, by - 3] = sproutTip;
                if (cx > 0) cv[cx - 1, by - 2] = sproutTip;
                if (cx + 1 < cv.Width) cv[cx + 1, by - 2] = sproutMid;
            }
            return;
        }

        if (stage.Season == Season.Fall)
        {
            for (var y = 0; y < cv.Height; y++)
            for (var x = 0; x < cv.Width; x++)
            {
                var c = cv[x, y];
                if (c.A == 0)
                    continue;
                if (cropKind == 0) // Corn -> golden ripe stalks & amber ears
                {
                    if (pal.GrassColors.Contains(c))
                        cv[x, y] = SeasonPalette.MapByLuma(c, pal.FallBirch, 0.16f, 0.68f);
                }
                else if (cropKind == 1) // Sunflower -> deep bronze/amber seed heads & ochre stems
                {
                    if (c == Palette.Named("signalyellow") || c == Palette.Named("mustard"))
                        cv[x, y] = y < 4 ? Palette.Named("amber") : Palette.Named("burntorange");
                    else if (pal.GrassColors.Contains(c))
                        cv[x, y] = SeasonPalette.MapByLuma(c, pal.FallGrass, 0.16f, 0.66f);
                }
                else // Cabbage -> autumn harvest purple/sage cabbages
                {
                    if (pal.GrassColors.Contains(c))
                    {
                        var l = ArtCanvas.Luma(c);
                        cv[x, y] = l > 0.45f ? Palette.Named("lavender") : (l > 0.30f ? Palette.Named("mauve") : Palette.Named("velvet"));
                    }
                }
            }
            return;
        }

        if (stage.Season == Season.Winter)
        {
            // Snow-blanketed fallow winter rows with short frozen stubble
            Array.Fill(cv.Pixels, Color.Transparent);
            var by = cv.Height - 1;
            for (var x = 1; x < cv.Width - 1; x++)
            {
                var h = 2 + (int)(cv.Noise(x, 0, 4f, 191) * 3f);
                for (var dy = 0; dy < h && by - dy >= 0; dy++)
                {
                    var y = by - dy;
                    cv[x, y] = dy == h - 1 ? Palette.Named("white")
                        : (dy == h - 2 ? Palette.Named("frost") : Palette.Named("ice"));
                }
                if (x % 4 == 2 && by - h >= 0)
                    cv[x, by - h] = Palette.Named("sepia");
            }
        }
    }

    /// <summary>Buildings: thick snowdrifts on roofs + crisp eave overhang & icicles in Winter; stray leaves in Fall.</summary>
    private static void TransformBuilding(ArtCanvas cv, PropDef def, SeasonStage stage, SeasonPalette pal)
    {
        var roofDepth = cv.RoofDepth > 0 ? cv.RoofDepth : Math.Max(16, cv.Height / 3);

        // Find top opaque pixel in each column so pitched/irregular roofs & chimneys follow the true silhouette
        var topY = new int[cv.Width];
        for (var x = 0; x < cv.Width; x++)
        {
            topY[x] = -1;
            for (var y = 0; y < cv.Height; y++)
            {
                if (cv.Opaque(x, y))
                {
                    topY[x] = y;
                    break;
                }
            }
        }

        if (stage.Season == Season.Fall)
        {
            for (var x = 2; x < cv.Width - 2; x++)
            {
                if (topY[x] < 0) continue;
                var maxY = Math.Min(cv.Height - 1, topY[x] + roofDepth - 2);
                for (var y = topY[x] + 2; y < maxY; y++)
                {
                    if (!cv.Opaque(x, y)) continue;
                    if (cv.Noise(x, y, 12f, 251) > 0.62f && cv.Hash(x, y, 257) > 0.965f)
                    {
                        var li = (int)(SeasonNoise.Hash(x, y, cv.Seed + 263) % (uint)pal.FallGroundLeaves.Length);
                        cv[x, y] = pal.FallGroundLeaves[li];
                    }
                }
            }
            return;
        }

        if (stage.Season != Season.Winter)
            return;

        var snowWhite = Palette.Named("white");
        var snowFrost = Palette.Named("frost");
        var snowIce = Palette.Named("ice");
        var snowMist = Palette.Named("mist");

        for (var x = 0; x < cv.Width; x++)
        {
            var ty = topY[x];
            if (ty < 0)
                continue;
            var eaveY = Math.Min(cv.Height - 6, ty + roofDepth);

            for (var y = ty; y < eaveY; y++)
            {
                if (!cv.Opaque(x, y))
                    continue;
                var orig = cv[x, y];
                var luma = ArtCanvas.Luma(orig);
                // Keep very dark parapet borders / chimney outlines slightly readable as icy slate
                var isOuterEdge = x == 0 || x == cv.Width - 1 || y == ty || !cv.Opaque(x - 1, y) || !cv.Opaque(x + 1, y);
                if (isOuterEdge && luma < 0.20f)
                {
                    cv[x, y] = snowMist;
                    continue;
                }

                // Sculpted roof snowdrifts (lighter toward upper-left, soft blue-ice in lower-right troughs)
                var drift = cv.Noise(x, y, 11f, 271);
                var fine = cv.Noise(x, y, 4f, 277);
                var relY = (float)(y - ty) / Math.Max(1, roofDepth);
                var relX = (float)x / Math.Max(1, cv.Width);
                var val = 0.65f + (drift - 0.5f) * 0.45f + (fine - 0.5f) * 0.15f - relX * 0.14f - relY * 0.12f;

                // Subtle roof fixture peek-through for dark vents/skylights in the middle of flat roofs
                if (luma < 0.18f && drift < 0.36f && relY > 0.15f && relY < 0.80f)
                {
                    cv[x, y] = Palette.Named("coolgrey");
                    continue;
                }

                cv[x, y] = SeasonPalette.Step(pal.WinterSnow, Math.Clamp(val, 0.25f, 1f));
            }

            // Crisp pillowy snow overhang along the south roof eave + occasional tiny icicles
            if (eaveY >= 2 && eaveY < cv.Height - 2 && cv.Opaque(x, eaveY))
            {
                var wave = (int)(cv.Noise(x, eaveY, 7f, 281) * 3f); // 0..2 px overhang
                for (var d = 0; d <= wave && eaveY + d < cv.Height - 1; d++)
                {
                    cv[x, eaveY + d] = d == 0 ? snowWhite : (d == 1 ? snowFrost : snowIce);
                }
                if (wave == 2 && cv.Hash(x, eaveY, 283) > 0.82f && eaveY + 3 < cv.Height)
                    cv[x, eaveY + 3] = snowIce;
            }
        }
    }

    /// <summary>Winter lamp posts: snow cap on the lamp hood + a festive pine-and-crimson holiday garland.</summary>
    private static void TransformLampPostWinter(ArtCanvas cv, SeasonPalette pal)
    {
        ApplyTopSnowDusting(cv, pal, maxDepth: 2, skipLowerFrac: 0.35f);

        // Small pine & red-ribbon festive wreath mounted on the pole below the lamp arm (x=6..9, y=15..19)
        var cx = Math.Clamp(7, 2, cv.Width - 3);
        var cy = Math.Clamp(16, 2, cv.Height - 6);
        var pine = Palette.Named("pine");
        var pineDark = Palette.Named("pinedark");
        var red = Palette.Named("signalred");
        var gold = Palette.Named("gold");

        int[] wx = { -2, -1, 0, 1, 2, -2, 2, -1, 0, 1 };
        int[] wy = { -1, -2, -2, -2, -1, 0, 0, 1, 1, 1 };
        for (var i = 0; i < wx.Length; i++)
        {
            var x = cx + wx[i];
            var y = cy + wy[i];
            if (x >= 0 && y >= 0 && x < cv.Width && y < cv.Height)
                cv[x, y] = (i & 1) == 0 ? pine : pineDark;
        }
        cv[cx, cy - 2] = red;
        cv[cx - 1, cy - 1] = red;
        cv[cx + 1, cy - 1] = gold;
        cv[cx, cy + 1] = red;
        if (cy + 2 < cv.Height)
            cv[cx, cy + 2] = red;
    }

    /// <summary>Dusts upward-facing exposed top surfaces of a prop with 1-2px of snow.</summary>
    private static void ApplyTopSnowDusting(ArtCanvas cv, SeasonPalette pal, int maxDepth, float skipLowerFrac = 0.85f)
    {
        var maxY = (int)(cv.Height * skipLowerFrac);
        var snowWhite = Palette.Named("white");
        var snowFrost = Palette.Named("frost");
        var snowIce = Palette.Named("ice");

        var topPixels = new List<(int x, int y)>();
        for (var y = 0; y < maxY; y++)
        for (var x = 0; x < cv.Width; x++)
        {
            if (cv.Opaque(x, y) && !cv.Opaque(x, y - 1))
                topPixels.Add((x, y));
        }

        foreach (var (x, y) in topPixels)
        {
            var depth = maxDepth > 1 && cv.Hash(x, y, 311) > 0.45f ? 2 : 1;
            for (var d = 0; d < depth && y + d < maxY; d++)
            {
                if (!cv.Opaque(x, y + d))
                    break;
                cv[x, y + d] = d == 0
                    ? (x < cv.Width * 0.6f ? snowWhite : snowFrost)
                    : snowIce;
            }
        }
    }

    private static bool IsEdgePixel(ArtCanvas cv, int x, int y) =>
        !cv.Opaque(x - 1, y) || !cv.Opaque(x + 1, y) || !cv.Opaque(x, y - 1) || !cv.Opaque(x, y + 1);

    /// <summary>Transforms an outdoor ground decal sprite for the current season.</summary>
    public static Color[]? TransformDecal(SpriteDef def, SeasonStage stage)
    {
        if (stage.Season == Season.Summer)
            return null;

        var pal = SeasonPalette.Current;
        var pixels = (Color[])def.Pixels.Clone();
        var id = def.Id.ToLowerInvariant();

        for (var i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            if (c.A == 0)
                continue;

            if (stage.Season == Season.Spring)
            {
                if (pal.GrassColors.Contains(c))
                    pixels[i] = SeasonPalette.MapByLuma(c, pal.SpringGrass, 0.16f, 0.66f);
            }
            else if (stage.Season == Season.Fall)
            {
                if (id == "leaf")
                    pixels[i] = SeasonPalette.MapByLuma(c, pal.FallOak, 0.16f, 0.66f);
                else if (pal.GrassColors.Contains(c))
                    pixels[i] = SeasonPalette.MapByLuma(c, pal.FallGrass, 0.16f, 0.66f);
                else if (id is "daisy" or "dandelion" && (c == Palette.Named("white") || c == Palette.Named("signalyellow") || c == Palette.Named("gold")))
                    pixels[i] = Palette.Named("amber");
            }
            else if (stage.Season == Season.Winter)
            {
                if (id is "puddle" or "puddle_mud")
                {
                    // Frozen ice puddles
                    pixels[i] = ArtCanvas.Luma(c) > 0.35f ? Palette.Named("frost") : Palette.Named("ice");
                }
                else if (id is "molehill")
                {
                    // Snowdrift mound instead of bare mud on snow
                    pixels[i] = ArtCanvas.Luma(c) > 0.34f ? Palette.Named("white") : (ArtCanvas.Luma(c) > 0.24f ? Palette.Named("frost") : Palette.Named("mist"));
                }
                else if (id is "daisy" or "dandelion" or "clover" or "tuft" or "tuft_small" or "leaf" or "weed_crack")
                {
                    // Soft snow clumps / frozen sprigs
                    pixels[i] = ArtCanvas.Luma(c) > 0.38f ? Palette.Named("white") : Palette.Named("ice");
                }
                else if (pal.GrassColors.Contains(c))
                {
                    pixels[i] = Palette.Named("frost");
                }
            }
        }

        return pixels;
    }

    /// <summary>Transforms a backdrop ridge/forest strip for the current season.</summary>
    public static void ApplyBackdropStrip(Color[] pixels, int width, int height, string style, Season season, int seed)
    {
        if (season == Season.Summer)
            return;

        var pal = SeasonPalette.Current;
        var isForest = string.Equals(style, "forest", StringComparison.OrdinalIgnoreCase);

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var idx = y * width + x;
            var c = pixels[idx];
            if (c.A == 0)
                continue;

            if (season == Season.Spring && isForest && pal.FoliageColors.Contains(c))
            {
                pixels[idx] = SeasonPalette.MapByLuma(c, pal.SpringFoliage, 0.14f, 0.68f);
            }
            else if (season == Season.Fall && isForest && pal.FoliageColors.Contains(c))
            {
                var patch = SeasonNoise.Clumps(x, y, 22f, seed + 613);
                var ramp = patch > 0.62f ? pal.FallBirch : (patch < 0.35f ? pal.FallMaple : pal.FallOak);
                pixels[idx] = SeasonPalette.MapByLuma(c, ramp, 0.14f, 0.68f);
            }
            else if (season == Season.Winter)
            {
                // Winter ridges & distant forests: heavy snow-blanketed slopes & snowy treetops
                var n = SeasonNoise.Clumps(x, y, 16f, seed + 641);
                var relY = (float)y / Math.Max(1, height - 1);
                if (isForest)
                {
                    if (relY < 0.55f + (n - 0.5f) * 0.35f)
                        pixels[idx] = SeasonPalette.Step(pal.WinterSnow, Math.Clamp(0.9f - relY * 0.5f, 0.25f, 1f));
                    else
                        pixels[idx] = Palette.Named("slateblue");
                }
                else if (relY < 0.72f + (n - 0.5f) * 0.25f)
                {
                    var l = ArtCanvas.Luma(c);
                    pixels[idx] = SeasonPalette.Step(pal.WinterSnowDeep, Math.Clamp(l * 0.9f + 0.22f, 0.15f, 1f));
                }
            }
        }
    }
}
