using OpenSandbox2D.Core;

namespace OpenSandbox2D.Tests;

public class GamePathsTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "gp"));
    private static readonly string AppData = Path.Combine(Root, "appdata");

    private static GamePaths Resolve(string baseDir, params string[] files)
    {
        var set = new HashSet<string>(files.Select(Path.GetFullPath));
        return GamePaths.Resolve(baseDir, Path.Combine(Root, "cwd"), AppData, p => set.Contains(Path.GetFullPath(p)));
    }

    [Fact]
    public void Checkout_UsesRepoRootForEverything()
    {
        var repo = Path.Combine(Root, "repo");
        var bin = Path.Combine(repo, "src", "OpenSandbox2D", "bin", "Debug", "net8.0");
        var p = Resolve(bin, Path.Combine(repo, "OpenSandbox2D.sln"), Path.Combine(bin, GamePaths.ContentMarker));

        Assert.False(p.Packaged);
        Assert.Equal(repo, p.ContentRoot);
        Assert.Equal(repo, p.UserRoot);
    }

    [Fact]
    public void Packaged_ContentBesideExe_WritesToUserFolder()
    {
        var game = Path.Combine(Root, "itch", "windows");
        var p = Resolve(game, Path.Combine(game, GamePaths.ContentMarker));

        Assert.True(p.Packaged);
        Assert.Equal(game, p.ContentRoot);
        Assert.Equal(Path.Combine(AppData, GamePaths.UserFolderName), p.UserRoot);
    }

    [Fact]
    public void Packaged_MacBundle_ReadsResources()
    {
        var contents = Path.Combine(Root, "Game.app", "Contents");
        var p = Resolve(Path.Combine(contents, "MacOS"), Path.Combine(contents, "Resources", GamePaths.ContentMarker));

        Assert.True(p.Packaged);
        Assert.Equal(Path.Combine(contents, "Resources"), p.ContentRoot);
    }

    [Fact]
    public void NothingFound_FallsBackToCurrentDirectory()
    {
        var p = Resolve(Path.Combine(Root, "nowhere"));

        Assert.False(p.Packaged);
        Assert.Equal(Path.Combine(Root, "cwd"), p.ContentRoot);
    }
}
