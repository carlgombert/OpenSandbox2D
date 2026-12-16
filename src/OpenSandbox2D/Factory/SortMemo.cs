namespace OpenSandbox2D.Factory;

/// <summary>
/// Today's memo: rules checked from the top, then the standing orders. The first match decides
/// the bin, so an amendment inserted at the top overrides everything below it.
/// </summary>
public sealed class SortMemo
{
    private readonly List<SortRule> _rules = new();

    public SortMemo(IReadOnlyList<SortRule> standing, int number, string subject)
    {
        if (standing.Count == 0 || standing[^1].Tags.Count != 0)
            throw new ArgumentException("Standing orders must end with a catch-all rule.", nameof(standing));
        Standing = standing;
        Number = number;
        Subject = subject;
    }

    /// <summary>Memo rules, highest priority first. Standing orders are not included.</summary>
    public IReadOnlyList<SortRule> Rules => _rules;

    public IReadOnlyList<SortRule> Standing { get; }
    public int Number { get; }
    public string Subject { get; }

    /// <summary>Index into <see cref="Rules"/> of the most recent amendment, or -1.</summary>
    public int AmendedIndex { get; private set; } = -1;

    public bool Contains(string ruleId) => _rules.Any(r => r.Id == ruleId);

    /// <summary>Opening rule: placed on top, but not marked as an amendment.</summary>
    public void AddTop(SortRule rule) => _rules.Insert(0, rule);

    /// <summary>An amendment goes on top and outranks every other rule.</summary>
    public void Amend(SortRule rule)
    {
        _rules.Insert(0, rule);
        AmendedIndex = 0;
    }

    public SortBin Resolve(IReadOnlyCollection<string> tags) => ResolveRule(tags).Bin;

    public SortRule ResolveRule(IReadOnlyCollection<string> tags) => ResolveWith(null, tags);

    /// <summary>Resolve as if <paramref name="extraTop"/> were already amended on top.</summary>
    public SortRule ResolveWith(SortRule? extraTop, IReadOnlyCollection<string> tags)
    {
        if (extraTop is not null && extraTop.Matches(tags))
            return extraTop;
        foreach (var rule in _rules)
        {
            if (rule.Matches(tags))
                return rule;
        }

        foreach (var rule in Standing)
        {
            if (rule.Matches(tags))
                return rule;
        }

        return Standing[^1];
    }
}
