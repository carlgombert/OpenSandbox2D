namespace OpenSandbox2D.Factory;

/// <summary>
/// One memo line: every item carrying all of <see cref="Tags"/> goes to <see cref="Bin"/>.
/// An empty tag list matches everything (the catch-all standing order).
/// </summary>
public sealed record SortRule(string Id, string En, IReadOnlyList<string> Tags, SortBin Bin)
{
    public bool Matches(IReadOnlyCollection<string> itemTags)
    {
        foreach (var tag in Tags)
        {
            if (!itemTags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }
}
