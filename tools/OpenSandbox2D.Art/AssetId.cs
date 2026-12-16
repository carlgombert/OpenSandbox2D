using System.Text.RegularExpressions;

namespace OpenSandbox2D.Art;

public static partial class AssetId
{
    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex SnakeCase();

    public static bool IsValid(string? id) =>
        !string.IsNullOrWhiteSpace(id) && SnakeCase().IsMatch(id.Trim());

    public static string Normalize(string id)
    {
        var s = id.Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
        while (s.Contains("__", StringComparison.Ordinal))
            s = s.Replace("__", "_", StringComparison.Ordinal);
        return s.Trim('_');
    }

    public static void EnsureValid(string id, string label)
    {
        if (!IsValid(id))
            throw new ArgumentException($"{label} must be lowercase snake_case (got '{id}')");
    }
}
