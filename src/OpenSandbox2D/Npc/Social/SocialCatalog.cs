using System.Text.Json;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.NpcAi;

public enum SocialLinkKind
{
    Chat,
    Avoid,
    Watch,
    Rival
}

public readonly record struct SocialLine(string SpeakerId, string TextEn);

public sealed class SocialLinkDef
{
    public string Id { get; init; } = "";
    public string ActorA { get; init; } = "";
    public string ActorB { get; init; } = "";
    public SocialLinkKind Kind { get; init; } = SocialLinkKind.Chat;
    public string? MapId { get; init; }
    public float RadiusTiles { get; init; } = 5f;
    public float CooldownSeconds { get; init; } = 120f;
    public StoryCondition? When { get; init; }
    public IReadOnlyList<SocialLine> Lines { get; init; } = Array.Empty<SocialLine>();

    public bool Involves(string a, string b) =>
        (string.Equals(ActorA, a, StringComparison.OrdinalIgnoreCase) &&
         string.Equals(ActorB, b, StringComparison.OrdinalIgnoreCase)) ||
        (string.Equals(ActorA, b, StringComparison.OrdinalIgnoreCase) &&
         string.Equals(ActorB, a, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Data-driven English-only barks and inter-NPC relationship links loaded from <c>content/data/npc_social.json</c>.
/// Pure C#.
/// </summary>
public sealed class SocialCatalog
{
    private readonly Dictionary<string, Dictionary<string, string[]>> _barks;
    private readonly List<SocialLinkDef> _links;

    public IReadOnlyList<SocialLinkDef> Links => _links;

    public SocialCatalog(
        Dictionary<string, Dictionary<string, string[]>> barks,
        List<SocialLinkDef> links)
    {
        _barks = barks;
        _links = links;
    }

    public static SocialCatalog Empty { get; } = new(
        new Dictionary<string, Dictionary<string, string[]>>(StringComparer.OrdinalIgnoreCase),
        new List<SocialLinkDef>());

    public bool HasBarkTag(string tag) =>
        _barks.TryGetValue("default", out var def) &&
        def.TryGetValue(tag, out var lines) &&
        lines.Length > 0;

    public string? PickBark(string npcId, string tag, Random rng)
    {
        if (_barks.TryGetValue(npcId, out var specific) &&
            specific.TryGetValue(tag, out var specLines) &&
            specLines.Length > 0)
        {
            return specLines[rng.Next(specLines.Length)];
        }

        if (_barks.TryGetValue("default", out var def) &&
            def.TryGetValue(tag, out var defLines) &&
            defLines.Length > 0)
        {
            return defLines[rng.Next(defLines.Length)];
        }

        return null;
    }

    public SocialLinkDef? FindLink(string id) =>
        _links.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.OrdinalIgnoreCase));

    public static SocialCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return Empty;
        return LoadFromJson(File.ReadAllText(path));
    }

    public static SocialCatalog LoadFromJson(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        var root = doc.RootElement;
        var barks = new Dictionary<string, Dictionary<string, string[]>>(StringComparer.OrdinalIgnoreCase);

        if (root.TryGetProperty("barks", out var barksEl) && barksEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var actorProp in barksEl.EnumerateObject())
            {
                if (actorProp.Value.ValueKind != JsonValueKind.Object)
                    continue;
                var map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var tagProp in actorProp.Value.EnumerateObject())
                {
                    if (tagProp.Value.ValueKind != JsonValueKind.Array)
                        continue;
                    var lines = tagProp.Value.EnumerateArray()
                        .Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString()!.Trim())
                        .Where(x => x.Length > 0)
                        .ToArray();
                    if (lines.Length > 0)
                        map[tagProp.Name] = lines;
                }

                barks[actorProp.Name] = map;
            }
        }

        var links = new List<SocialLinkDef>();
        if (root.TryGetProperty("links", out var linksEl) && linksEl.ValueKind == JsonValueKind.Array)
        {
            var idx = 0;
            foreach (var el in linksEl.EnumerateArray())
            {
                var a = el.TryGetProperty("a", out var pa) ? pa.GetString() ?? "" : "";
                var b = el.TryGetProperty("b", out var pb) ? pb.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
                    continue;

                var id = el.TryGetProperty("id", out var pid) && pid.ValueKind == JsonValueKind.String
                    ? pid.GetString()!
                    : $"link_{idx}";
                var kindRaw = el.TryGetProperty("kind", out var pk) ? pk.GetString() ?? "chat" : "chat";
                var kind = kindRaw.Trim().ToLowerInvariant() switch
                {
                    "avoid" => SocialLinkKind.Avoid,
                    "watch" => SocialLinkKind.Watch,
                    "rival" => SocialLinkKind.Rival,
                    _ => SocialLinkKind.Chat
                };
                var mapId = el.TryGetProperty("map", out var pm) && pm.ValueKind == JsonValueKind.String
                    ? pm.GetString()
                    : null;
                var radius = el.TryGetProperty("radiusTiles", out var pr) && pr.ValueKind == JsonValueKind.Number
                    ? pr.GetSingle()
                    : 5f;
                var cd = el.TryGetProperty("cooldownSeconds", out var pc) && pc.ValueKind == JsonValueKind.Number
                    ? pc.GetSingle()
                    : 120f;
                StoryCondition? when = el.TryGetProperty("when", out var pw) && pw.ValueKind == JsonValueKind.Object
                    ? StoryCondition.Parse(pw, $"npc_social.links[{idx}].when")
                    : null;

                var lines = new List<SocialLine>();
                if (el.TryGetProperty("lines", out var pl) && pl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var lineEl in pl.EnumerateArray())
                    {
                        var sp = lineEl.TryGetProperty("speaker", out var psp) ? psp.GetString() ?? "" : "";
                        var en = lineEl.TryGetProperty("en", out var pen) ? pen.GetString() ?? "" : "";
                        if (!string.IsNullOrWhiteSpace(sp) && !string.IsNullOrWhiteSpace(en))
                            lines.Add(new SocialLine(sp, en));
                    }
                }

                links.Add(new SocialLinkDef
                {
                    Id = id,
                    ActorA = a,
                    ActorB = b,
                    Kind = kind,
                    MapId = mapId,
                    RadiusTiles = radius,
                    CooldownSeconds = cd,
                    When = when,
                    Lines = lines
                });
                idx++;
            }
        }

        return new SocialCatalog(barks, links);
    }
}
