namespace OpenSandbox2D.Core;

/// <summary>
/// Where the game reads content from and where it writes saves, logs and screenshots.
/// From a checkout (dotnet run, tests, tools) both are the repo root, found by walking up from the
/// executable. A packaged build ships <c>content/</c> beside the executable (or in a macOS bundle's
/// <c>Contents/Resources</c>) and writes to a per-user folder, because an install folder or app bundle
/// may be read-only. Pure: file probes and folders are passed in.
/// </summary>
public sealed record GamePaths(string ContentRoot, string UserRoot, bool Packaged)
{
    /// <summary>Folder name under the user's local app data (Application Support, %LOCALAPPDATA%, ~/.local/share).</summary>
    public const string UserFolderName = "KafkaesqueAdventures";

    /// <summary>A packaged build is recognized by this file under its content root.</summary>
    public static readonly string ContentMarker = Path.Combine("content", "data", "palette.json");

    public static GamePaths Resolve() => Resolve(
        AppContext.BaseDirectory,
        Directory.GetCurrentDirectory(),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        File.Exists);

    public static GamePaths Resolve(string baseDir, string currentDir, string localAppData, Func<string, bool> fileExists)
    {
        for (var dir = new DirectoryInfo(baseDir); dir is not null; dir = dir.Parent)
        {
            if (fileExists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")) ||
                fileExists(Path.Combine(dir.FullName, "AGENTS.md")))
                return new GamePaths(dir.FullName, dir.FullName, Packaged: false);
        }

        foreach (var candidate in new[] { baseDir, Path.Combine(baseDir, "..", "Resources") })
        {
            var full = Path.GetFullPath(candidate);
            if (!fileExists(Path.Combine(full, ContentMarker)))
                continue;
            var user = string.IsNullOrEmpty(localAppData) ? full : Path.Combine(localAppData, UserFolderName);
            return new GamePaths(full, user, Packaged: true);
        }

        return new GamePaths(currentDir, currentDir, Packaged: false);
    }
}
