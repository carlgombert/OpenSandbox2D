namespace OpenSandbox2D.Factory;

/// <summary>Picks memo rules and amendments that actually change where some item goes.</summary>
public static class MemoBuilder
{
    public static SortMemo Build(FactoryConfig config, int ruleCount, int number, Random rng)
    {
        var subject = config.MemoSubjects.Count == 0
            ? ""
            : config.MemoSubjects[rng.Next(config.MemoSubjects.Count)];
        var memo = new SortMemo(config.Standing, number, subject);
        for (var i = 0; i < ruleCount; i++)
        {
            // The opening memo never contradicts itself; only amendments may overrule a line outright.
            var rule = PickEffective(config, memo, rng, keepExistingLive: true);
            if (rule is null)
                break;
            memo.AddTop(rule);
        }

        return memo;
    }

    /// <summary>
    /// A rule not already on the memo that, placed on top, sends at least one item somewhere
    /// new. With <paramref name="keepExistingLive"/>, it must also leave every existing memo line
    /// still deciding at least one item. Null when the pool is exhausted.
    /// </summary>
    public static SortRule? PickEffective(FactoryConfig config, SortMemo memo, Random rng, bool keepExistingLive = false)
    {
        var candidates = config.Rules
            .Where(r => !memo.Contains(r.Id) && ChangesSomething(r, memo, config.Items))
            .Where(r => !keepExistingLive || KeepsRulesLive(r, memo, config.Items))
            .ToList();
        return candidates.Count == 0 ? null : candidates[rng.Next(candidates.Count)];
    }

    public static bool ChangesSomething(SortRule rule, SortMemo memo, IReadOnlyList<SortItemDef> items) =>
        items.Any(i => memo.ResolveWith(rule, i.Tags).Bin != memo.Resolve(i.Tags));

    private static bool KeepsRulesLive(SortRule rule, SortMemo memo, IReadOnlyList<SortItemDef> items) =>
        memo.Rules.All(existing => items.Any(i => ReferenceEquals(memo.ResolveWith(rule, i.Tags), existing)));
}
