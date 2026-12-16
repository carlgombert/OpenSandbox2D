using OpenSandbox2D.Art;

namespace OpenSandbox2D.Tests;

public class NewAssetServiceTests
{
    [Fact]
    public void AssetId_Normalize_And_Validate()
    {
        Assert.Equal("moss_bank", AssetId.Normalize("Moss-Bank"));
        Assert.True(AssetId.IsValid("moss_bank"));
        Assert.False(AssetId.IsValid("Moss Bank"));
        Assert.False(AssetId.IsValid("1bad"));
    }

    [Fact]
    public void CreateTerrain_Single_WritesKindAndSingles()
    {
        var root = CreateTempContent();
        try
        {
            var palette = PaletteTable.Load(Path.Combine(root, "data", "palette.json"));
            var service = new NewAssetService(root, palette);
            var result = service.CreateTerrain(
                "moss_bank", "moss", "Moss bank", "Моховой берег", TerrainWiring.Single, solid: true);

            Assert.True(File.Exists(result.TilePath));
            Assert.True(result.WiredAsSingle);
            Assert.Equal("moss_bank", result.TileId);
            Assert.Null(result.AutotilePath);

            var kinds = TileKindDocument.Load(Path.Combine(root, "data", "tile_kinds.json"));
            Assert.Contains(kinds.Kinds, k =>
                k.Key == "moss_bank" && k.NameEn == "Moss bank" && k.NameRu == "Моховой берег" && k.Solid);

            var singles = SinglesDocument.Load(Path.Combine(root, "tiles", "singles.json"));
            Assert.Equal("moss_bank", singles.Entries[result.Kind.Id]);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void CreateTerrain_Autotile_WritesFillAndSet()
    {
        var root = CreateTempContent();
        try
        {
            var palette = PaletteTable.Load(Path.Combine(root, "data", "palette.json"));
            var service = new NewAssetService(root, palette);
            var result = service.CreateTerrain(
                "reed", "leaf", "Reed", "Камыш", TerrainWiring.AutotileFill);

            Assert.Equal("reed_fill", result.TileId);
            Assert.False(result.WiredAsSingle);
            Assert.True(File.Exists(result.TilePath));
            Assert.True(File.Exists(result.AutotilePath!));

            var set = AutotileSetData.Load(result.AutotilePath!);
            Assert.Equal("reed", set.Key);
            Assert.Equal("reed_fill", set.Fallback);
            Assert.Equal("reed_fill", set.Resolve(15));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void WireAutotileTerrain_UsesExistingTile_NoNewPixels()
    {
        var root = CreateTempContent();
        try
        {
            var palette = PaletteTable.Load(Path.Combine(root, "data", "palette.json"));
            var service = new NewAssetService(root, palette);
            var existing = service.CreatePixelTile("boardwalk", "bark");
            var before = Directory.GetFiles(Path.Combine(root, "tiles"), "*.tile.json").Length;

            var result = service.WireAutotileTerrain(
                "boardwalk", "bark", "Boardwalk", "Настил", "boardwalk", solid: false);

            Assert.Equal(existing, result.TilePath);
            Assert.Equal("boardwalk", result.TileId);
            Assert.False(result.WiredAsSingle);
            Assert.True(File.Exists(result.AutotilePath!));
            Assert.Equal(before, Directory.GetFiles(Path.Combine(root, "tiles"), "*.tile.json").Length);

            var kinds = TileKindDocument.Load(Path.Combine(root, "data", "tile_kinds.json"));
            Assert.Contains(kinds.Kinds, k => k.Key == "boardwalk" && k.NameEn == "Boardwalk");

            var set = AutotileSetData.Load(result.AutotilePath!);
            Assert.Equal("boardwalk", set.Fallback);
            Assert.Equal(result.Kind.Id, set.TileId);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void CharacterSheetLayout_ExtractsFrames()
    {
        var doc = CharacterArtDocument.Create("demo", 2, 2, 2);
        doc.Grid.SetPixel(0, 0, 's');
        doc.Grid.SetPixel(2, 0, 'o');
        var layout = CharacterSheetLayout.From(doc);
        var f0 = layout.ExtractFrame(doc.Grid, 0, 0);
        var f1 = layout.ExtractFrame(doc.Grid, 0, 1);
        Assert.Equal('s', f0[0, 0]);
        Assert.Equal('o', f1[0, 0]);
        Assert.Equal(1, layout.NextFrame(0));
        Assert.Equal(0, layout.NextFrame(1));
    }

    [Fact]
    public void MapDocument_Create_Resize_And_MoveBlock()
    {
        var map = MapDocument.Create("test_map", 8, 6, fillTileId: 1);
        Assert.Equal(8, map.Width);
        Assert.Equal(6, map.Height);
        map.SetTile(1, 1, 9);
        map.SetSolid(1, 1, true);
        map.Resize(10, 7, fillTileId: 2);
        Assert.Equal(10, map.Width);
        Assert.Equal(7, map.Height);
        Assert.Equal(9, map.GetTile(1, 1));
        Assert.True(map.GetSolid(1, 1));
        Assert.Equal(2, map.GetTile(9, 6));

        map.MoveTileBlock(1, 1, 1, 1, 3, 3, vacateTileId: 1, vacateSolid: false);
        Assert.Equal(1, map.GetTile(1, 1));
        Assert.False(map.GetSolid(1, 1));
        Assert.Equal(9, map.GetTile(3, 3));
        Assert.True(map.GetSolid(3, 3));
    }

    [Fact]
    public void AutotileNeighborRule_Matches_SameAnyAndTerrainKey()
    {
        var rule = new AutotileNeighborRule("same", "water", "any", "same", "dock_water_e");
        Assert.True(rule.Matches(
            selfTerrainId: 22,
            nId: 22, nKey: "dock",
            eId: 5, eKey: "water",
            sId: 1, sKey: "grass",
            wId: 22, wKey: "dock"));
        Assert.False(rule.Matches(
            selfTerrainId: 22,
            nId: 22, nKey: "dock",
            eId: 1, eKey: "grass",
            sId: 1, sKey: "grass",
            wId: 22, wKey: "dock"));
        Assert.True(AutotileNeighborRule.SideMatches("other", 22, 5, "water"));
        Assert.False(AutotileNeighborRule.SideMatches("other", 22, 22, "dock"));
        Assert.True(AutotileNeighborRule.SideMatches("nothing", 22, null, null));
        Assert.True(AutotileNeighborRule.SideMatches("nothing", 22, 0, null));
        Assert.False(AutotileNeighborRule.SideMatches("nothing", 22, 5, "water"));
        // OOB must not count as same — otherwise edge rules steal corner tiles.
        Assert.False(AutotileNeighborRule.SideMatches("same", 22, null, null));
        Assert.True(AutotileNeighborRule.SideMatches("same", 22, 22, "dock"));
    }

    [Fact]
    public void AutotileNeighborRule_CornerBeatsEdge_AtMapCorner()
    {
        // SW cell: wall N+E, nothing S+W — must not match the S-edge rule.
        var sw = new AutotileNeighborRule("same", "same", "nothing", "nothing", "interior_wall_sw");
        var sEdge = new AutotileNeighborRule("any", "same", "nothing", "same", "interior_wall_s");
        var nEdge = new AutotileNeighborRule("nothing", "same", "any", "same", "interior_wall_n");
        Assert.True(sw.Matches(35, 35, "interior_wall", 35, "interior_wall", null, null, null, null));
        Assert.False(sEdge.Matches(35, 35, "interior_wall", 35, "interior_wall", null, null, null, null));
        // Empty painted void (id 0) counts as nothing; floor does not (or N-edge steals S walls).
        Assert.True(sw.Matches(35, 35, "interior_wall", 35, "interior_wall", 0, null, 0, null));
        Assert.False(nEdge.Matches(
            35,
            25, "tilefloor",
            35, "interior_wall",
            0, null,
            35, "interior_wall"));
        Assert.True(sEdge.Matches(
            35,
            25, "tilefloor",
            35, "interior_wall",
            0, null,
            35, "interior_wall"));
    }

    [Fact]
    public void AutotileDocument_Rules_FirstMatchBeatsMask()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ft_autotile_rules_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "dock.autotile.json");
        try
        {
            var doc = new AutotileDocument("dock", 22, "dock_fill", new[]
            {
                new KeyValuePair<int, string>(15, "dock_fill")
            })
            {
                SourcePath = path
            };
            doc.AddRule(new AutotileNeighborRule("same", "water", "any", "same", "dock_water_e"));
            doc.Save();

            var loaded = AutotileDocument.Load(path);
            Assert.Single(loaded.Rules);
            var resolved = loaded.ResolveAt(
                22,
                22, "dock",
                5, "water",
                1, "grass",
                22, "dock",
                sameMask: 15);
            Assert.Equal("dock_water_e", resolved);
            Assert.Equal("dock_fill", loaded.ResolveAt(
                22,
                22, "dock",
                22, "dock",
                22, "dock",
                22, "dock",
                sameMask: 15));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void AutotileDocument_SetMask_Save_Reload()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ft_autotile_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "demo.autotile.json");
        try
        {
            var doc = new AutotileDocument("demo", 99, "demo_fill", new[]
            {
                new KeyValuePair<int, string>(15, "demo_fill"),
                new KeyValuePair<int, string>(0, "demo_alone")
            })
            {
                SourcePath = path
            };
            doc.SetMask(4, "demo_edge_n");
            doc.Save();

            var loaded = AutotileDocument.Load(path);
            Assert.Equal("demo", loaded.Key);
            Assert.Equal(99, loaded.TileId);
            Assert.Equal("demo_fill", loaded.Fallback);
            Assert.Equal("demo_edge_n", loaded.Resolve(4));
            Assert.Equal("demo_alone", loaded.Resolve(0));
            Assert.Equal("demo_fill", loaded.Resolve(15));
            Assert.Equal("demo_fill", loaded.Resolve(8)); // unset → fallback
            Assert.Equal("4 · S same", AutotileDocument.DescribeMask(4));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void CharGrid_EnsureCharForPalette_ReusesMapping()
    {
        var grid = new CharGrid(4, 4);
        var a = grid.EnsureCharForPalette("moss");
        var b = grid.EnsureCharForPalette("moss");
        Assert.Equal(a, b);
        Assert.Equal("moss", grid.Chars[a]);
        var c = grid.EnsureCharForPalette("ink");
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void CharGrid_NormalizeTransparentDot_RebindsColoredDot()
    {
        var grid = new CharGrid(2, 2);
        grid.Chars['.'] = "wood";
        grid[0, 0] = '.';
        grid[1, 0] = '.';
        grid[0, 1] = 'a';
        grid.Chars['a'] = "moss";

        grid.NormalizeTransparentDot();

        Assert.Equal("", grid.Chars['.']);
        Assert.NotEqual('.', grid[0, 0]);
        Assert.Equal("wood", grid.Chars[grid[0, 0]]);
        Assert.Equal('a', grid[0, 1]);
        Assert.Equal("moss", grid.Chars['a']);
    }

    [Fact]
    public void CharGrid_PasteClipboard_DoesNotBindColorToTransparentDot()
    {
        // Dest already uses 'a' for a different color, so paste must allocate a new
        // key for "moss". Allocation must never overwrite '.' (eraser / empty pixels).
        var dest = new CharGrid(4, 4);
        dest.Chars['a'] = "ink";
        var cells = new[]
        {
            '.', 'a', 'a', '.',
            '.', 'a', 'a', '.',
            '.', '.', '.', '.',
            '.', '.', '.', '.'
        };
        var clip = new PixelClipboard(4, 4, cells, new Dictionary<char, string>
        {
            ['.'] = "",
            ['a'] = "moss"
        });

        dest.PasteClipboard(clip, 0, 0);

        Assert.Equal("", dest.Chars['.']);
        Assert.Equal("ink", dest.Chars['a']);
        Assert.Contains(dest.Chars, kv => kv.Key != '.' && kv.Value == "moss");
        Assert.Equal('.', dest[0, 0]);
        Assert.NotEqual('.', dest[1, 0]);
        Assert.Equal("moss", dest.Chars[dest[1, 0]]);
    }

    [Fact]
    public void CharGrid_PasteClipboard_FreshTileKeepsDotTransparent()
    {
        // Even when the clip reuses keys that need binding onto a fresh tile,
        // '.' must stay the transparent eraser target.
        var dest = new CharGrid(2, 2);
        var clip = new PixelClipboard(
            2, 2,
            new[] { '.', 'b', '.', 'b' },
            new Dictionary<char, string> { ['.'] = "", ['b'] = "clay" });

        dest.PasteClipboard(clip, 0, 0);

        Assert.Equal("", dest.Chars['.']);
        Assert.Equal('.', dest[0, 0]);
        Assert.Equal("clay", dest.Chars[dest[1, 0]]);
    }

    [Fact]
    public void CharGrid_FlipAndRotate()
    {
        var grid = new CharGrid(2, 2);
        grid[0, 0] = 'a';
        grid[1, 0] = 'b';
        grid[0, 1] = 'c';
        grid[1, 1] = 'd';

        grid.FlipHorizontal();
        Assert.Equal('b', grid[0, 0]);
        Assert.Equal('a', grid[1, 0]);
        Assert.Equal('d', grid[0, 1]);
        Assert.Equal('c', grid[1, 1]);

        grid.FlipVertical();
        Assert.Equal('d', grid[0, 0]);
        Assert.Equal('c', grid[1, 0]);
        Assert.Equal('b', grid[0, 1]);
        Assert.Equal('a', grid[1, 1]);

        Assert.True(grid.RotateClockwise());
        Assert.Equal('b', grid[0, 0]);
        Assert.Equal('d', grid[1, 0]);
        Assert.Equal('a', grid[0, 1]);
        Assert.Equal('c', grid[1, 1]);

        Assert.True(grid.RotateCounterClockwise());
        Assert.Equal('d', grid[0, 0]);
        Assert.Equal('c', grid[1, 0]);
        Assert.Equal('b', grid[0, 1]);
        Assert.Equal('a', grid[1, 1]);

        var wide = new CharGrid(3, 2);
        Assert.False(wide.RotateClockwise());
    }

    [Fact]
    public void CreateWindow_WritesOverlayAtTileFootprint()
    {
        var root = CreateTempContent();
        try
        {
            var palette = PaletteTable.Load(Path.Combine(root, "data", "palette.json"));
            var service = new NewAssetService(root, palette);
            var path = service.CreateWindow("window_tall", widthTiles: 1, heightTiles: 2);

            Assert.True(File.Exists(path));
            Assert.Equal(Path.Combine(root, "tiles", "windows", "window_tall.overlay.json"), path);

            var doc = OverlayArtDocument.Load(path);
            Assert.Equal("window_tall", doc.Id);
            Assert.Equal(16, doc.Width);
            Assert.Equal(32, doc.Height);
            Assert.Equal('e', doc.Grid[1, 1]);

            var wide = service.CreateWindow("window_wide", widthTiles: 2, heightTiles: 1);
            var wideDoc = OverlayArtDocument.Load(wide);
            Assert.Equal(32, wideDoc.Width);
            Assert.Equal(16, wideDoc.Height);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string CreateTempContent()
    {
        var root = Path.Combine(Path.GetTempPath(), "opensandbox2d-art-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data"));
        Directory.CreateDirectory(Path.Combine(root, "tiles"));
        Directory.CreateDirectory(Path.Combine(root, "tiles", "sets"));
        Directory.CreateDirectory(Path.Combine(root, "sprites"));
        Directory.CreateDirectory(Path.Combine(root, "portraits"));
        Directory.CreateDirectory(Path.Combine(root, "props"));

        File.WriteAllText(Path.Combine(root, "data", "palette.json"), """
            [
              { "name": "moss", "r": 70, "g": 110, "b": 60 },
              { "name": "leaf", "r": 90, "g": 140, "b": 70 },
              { "name": "ink", "r": 20, "g": 20, "b": 28 },
              { "name": "skin", "r": 210, "g": 170, "b": 140 },
              { "name": "bark", "r": 90, "g": 60, "b": 40 }
            ]
            """);
        File.WriteAllText(Path.Combine(root, "data", "tile_kinds.json"), """
            [
              {
                "id": 1,
                "key": "grass",
                "palette": "moss",
                "name": { "ru": "Трава", "en": "Grass" }
              }
            ]
            """);
        File.WriteAllText(Path.Combine(root, "tiles", "singles.json"), "{}\n");
        return root;
    }
}
