namespace OpenSandbox2D.Art;

public static class ContentRoot
{
    public static string Resolve(string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            var full = Path.GetFullPath(overridePath);
            if (IsContentRoot(full))
                return full;
            throw new DirectoryNotFoundException($"Not a OpenSandbox2D content root: {full}");
        }

        var env = Environment.GetEnvironmentVariable("OPENSANDBOX2D_CONTENT");
        if (!string.IsNullOrWhiteSpace(env))
        {
            var full = Path.GetFullPath(env);
            if (IsContentRoot(full))
                return full;
        }

        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "content");
                if (IsContentRoot(candidate))
                    return candidate;
                dir = dir.Parent;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not find OpenSandbox2D content/. Run from the repo root or set OPENSANDBOX2D_CONTENT.");
    }

    public static bool IsContentRoot(string path) =>
        Directory.Exists(path)
        && Directory.Exists(Path.Combine(path, "tiles"))
        && Directory.Exists(Path.Combine(path, "data"))
        && Directory.Exists(Path.Combine(path, "maps"));
}
