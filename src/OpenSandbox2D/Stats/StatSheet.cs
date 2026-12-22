namespace OpenSandbox2D.Stats;

/// <summary>One line on the stats screen.</summary>
public readonly record struct StatLine(string StatId, string LabelEn, string ValueText);

/// <summary>A category's heading and its lines, in catalog order.</summary>
public sealed record StatPage(string CategoryId, string TitleEn, IReadOnlyList<StatLine> Lines);

/// <summary>What the stats screen reads: the catalog, the values and whose they are.</summary>
public sealed record StatsView(StatCatalog Catalog, IStatsSource Source, int PlayerId);

/// <summary>Turns a player's stats into pages of label/value lines. Pure C#.</summary>
public static class StatSheet
{
    public static IReadOnlyList<StatPage> Build(StatsView view)
    {
        var pages = new List<StatPage>();
        foreach (var cat in view.Catalog.Categories)
        {
            var lines = view.Catalog.In(cat.Id)
                .Select(d => new StatLine(d.Id, d.LabelEn, StatFormatter.Format(view.Source.Get(view.PlayerId, d.Id), d.Format)))
                .ToList();
            if (lines.Count > 0)
                pages.Add(new StatPage(cat.Id, cat.LabelEn, lines));
        }

        return pages;
    }
}
