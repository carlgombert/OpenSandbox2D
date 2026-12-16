using OpenSandbox2D.Decor;

namespace OpenSandbox2D.Tests;

public class DecorLayoutTests
{
    private static FurnitureCatalog Catalog()
    {
        var items = new[]
        {
            new FurnitureDef("bed", "Кровать", "Bed", "bed", 2, 2, true, 100),
            new FurnitureDef("crate", "Ящик", "Crate", "crate", 1, 1, true, 10),
            new FurnitureDef("table", "Стол", "Table", "table", 2, 1, true, 40)
        };
        var defaults = new Dictionary<string, IReadOnlyList<PlacedFurniture>>
        {
            ["interior_home"] = new[]
            {
                new PlacedFurniture("bed", 1, 1, 0),
                new PlacedFurniture("crate", 4, 1, 0)
            }
        };
        return new FurnitureCatalog(items, defaults);
    }

    private static bool OpenFloor(int tx, int ty) => false;

    [Fact]
    public void TryPlace_OnOpenTiles_Succeeds()
    {
        var layout = new DecorLayout("interior_home", Catalog());
        Assert.True(layout.TryPlace("crate", 2, 2, 0, 8, 8, OpenFloor));
        Assert.Single(layout.Placed);
    }

    [Fact]
    public void TryPlace_Overlapping_Fails()
    {
        var layout = new DecorLayout("interior_home", Catalog());
        Assert.True(layout.TryPlace("bed", 1, 1, 0, 8, 8, OpenFloor));
        Assert.False(layout.TryPlace("crate", 2, 2, 0, 8, 8, OpenFloor));
    }

    [Fact]
    public void TryPlace_OutOfBounds_Fails()
    {
        var layout = new DecorLayout("interior_home", Catalog());
        Assert.False(layout.TryPlace("bed", 7, 7, 0, 8, 8, OpenFloor));
    }

    [Fact]
    public void TryPlace_BlockedTile_Fails()
    {
        var layout = new DecorLayout("interior_home", Catalog());
        Assert.False(layout.TryPlace("crate", 0, 0, 0, 8, 8, (tx, ty) => tx == 0 && ty == 0));
    }

    [Fact]
    public void TryRemoveAt_RemovesCoveringItem()
    {
        var layout = new DecorLayout("interior_home", Catalog());
        Assert.True(layout.TryPlace("bed", 1, 1, 0, 8, 8, OpenFloor));
        Assert.True(layout.TryRemoveAt(2, 2));
        Assert.Empty(layout.Placed);
    }

    [Fact]
    public void TryRotateAt_SwapsFootprintWhenClear()
    {
        var layout = new DecorLayout("interior_home", Catalog());
        Assert.True(layout.TryPlace("table", 2, 2, 0, 8, 8, OpenFloor));
        Assert.True(layout.TryRotateAt(2, 2, 8, 8, OpenFloor));
        Assert.Equal(1, layout.Placed[0].Rotation);

        var def = Catalog().Get("table");
        def.Footprint(1, out var w, out var h);
        Assert.Equal(1, w);
        Assert.Equal(2, h);
    }

    [Fact]
    public void StampSolidCollision_MarksFootprint()
    {
        var layout = new DecorLayout("interior_home", Catalog());
        layout.TryPlace("crate", 1, 1, 0, 4, 4, OpenFloor);
        var baseCol = new bool[16];
        var col = new bool[16];
        layout.StampSolidCollision(col, 4, 4, baseCol);
        Assert.True(col[1 * 4 + 1]);
        Assert.False(col[0]);
    }

    [Fact]
    public void SaveRoundTrip_PreservesLayout()
    {
        var catalog = Catalog();
        var layout = new DecorLayout("interior_home", catalog);
        layout.ApplyDefaults();

        var dir = Path.Combine(Path.GetTempPath(), "opensandbox2d_decor_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = DecorStore.PathFor(dir, layout.MapId);
            DecorStore.Save(path, layout);

            Assert.True(DecorStore.TryLoad(path, out var loaded));
            var again = new DecorLayout("interior_home", catalog);
            again.Load(loaded);

            Assert.Equal(layout.Placed.Count, again.Placed.Count);
            Assert.Equal(layout.Placed[0].FurnitureId, again.Placed[0].FurnitureId);
            Assert.Equal(layout.Placed[0].TileX, again.Placed[0].TileX);
            Assert.Equal(layout.Placed[1].FurnitureId, again.Placed[1].FurnitureId);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadFromFile_ReadsCatalogAndDefaults()
    {
        var repo = FindRepoRoot();
        var path = Path.Combine(repo, "content", "data", "furniture.json");
        var catalog = FurnitureCatalog.LoadFromFile(path);
        Assert.True(catalog.Items.Count >= 4);
        Assert.True(catalog.TryGet("bed", out var bed));
        Assert.Equal("Кровать", bed.NameRu);
        Assert.Equal("Bed", bed.NameEn);
        Assert.NotEmpty(catalog.DefaultsFor("interior_home"));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "furniture.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root with furniture.json not found.");
    }
}
