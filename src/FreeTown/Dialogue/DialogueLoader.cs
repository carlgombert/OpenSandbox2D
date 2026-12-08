using System.Text.Json;
using System.Text.Json.Serialization;

namespace FreeTown.Dialogue;

public static class DialogueLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static DialogueGraph LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Dialogue not found: {path}", path);
        return LoadFromJson(File.ReadAllText(path), path);
    }

    public static DialogueGraph LoadFromJson(string json, string? sourceName = null)
    {
        GraphDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<GraphDto>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid dialogue JSON ({sourceName ?? "memory"}): {ex.Message}", ex);
        }

        if (dto is null)
            throw new InvalidDataException($"Dialogue JSON null ({sourceName ?? "memory"}).");
        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException("Dialogue id is required.");
        if (string.IsNullOrWhiteSpace(dto.Start))
            throw new InvalidDataException($"Dialogue {dto.Id}: start node is required.");
        if (dto.Nodes is null || dto.Nodes.Count == 0)
            throw new InvalidDataException($"Dialogue {dto.Id}: nodes are required.");
        if (!dto.Nodes.ContainsKey(dto.Start))
            throw new InvalidDataException($"Dialogue {dto.Id}: start node '{dto.Start}' missing.");

        var nodes = new Dictionary<string, DialogueNode>(StringComparer.Ordinal);
        foreach (var (key, nodeDto) in dto.Nodes)
        {
            if (string.IsNullOrWhiteSpace(nodeDto.Ru) || string.IsNullOrWhiteSpace(nodeDto.En))
                throw new InvalidDataException(
                    $"Dialogue {dto.Id} node '{key}': ru and en are required.");

            var choices = new List<DialogueChoice>();
            if (nodeDto.Choices is not null)
            {
                foreach (var c in nodeDto.Choices)
                {
                    if (string.IsNullOrWhiteSpace(c.Ru) || string.IsNullOrWhiteSpace(c.En))
                        throw new InvalidDataException(
                            $"Dialogue {dto.Id} node '{key}': choice ru and en are required.");

                    DialogueRequires? req = null;
                    if (c.Requires is not null)
                    {
                        req = new DialogueRequires
                        {
                            Item = c.Requires.Item,
                            MinCount = c.Requires.Min > 0 ? c.Requires.Min : 1,
                            Flag = c.Requires.Flag,
                            Stat = c.Requires.Stat,
                            MinStat = c.Requires.Min
                        };
                    }

                    var effects = new List<DialogueEffect>();
                    if (c.Effects is not null)
                    {
                        foreach (var e in c.Effects)
                        {
                            effects.Add(new DialogueEffect
                            {
                                TakeItem = e.TakeItem,
                                GiveItem = e.GiveItem,
                                Amount = e.Amount > 0 ? e.Amount : 1,
                                SetFlag = e.SetFlag
                            });
                        }
                    }

                    choices.Add(new DialogueChoice
                    {
                        Ru = c.Ru,
                        En = c.En,
                        Requires = req,
                        Effects = effects,
                        Next = c.Next
                    });
                }
            }

            nodes[key] = new DialogueNode
            {
                Portrait = string.IsNullOrWhiteSpace(nodeDto.Portrait) ? "neutral" : nodeDto.Portrait,
                Ru = nodeDto.Ru,
                En = nodeDto.En,
                Choices = choices
            };
        }

        return new DialogueGraph
        {
            Id = dto.Id,
            Character = dto.Character ?? "",
            Start = dto.Start,
            Nodes = nodes
        };
    }

    private sealed class GraphDto
    {
        public string Id { get; set; } = "";
        public string? Character { get; set; }
        public string Start { get; set; } = "";
        public Dictionary<string, NodeDto>? Nodes { get; set; }
    }

    private sealed class NodeDto
    {
        public string? Portrait { get; set; }
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
        public List<ChoiceDto>? Choices { get; set; }
    }

    private sealed class ChoiceDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
        public RequiresDto? Requires { get; set; }
        public List<EffectDto>? Effects { get; set; }
        public string? Next { get; set; }
    }

    private sealed class RequiresDto
    {
        public string? Item { get; set; }
        public string? Flag { get; set; }
        public string? Stat { get; set; }
        public int Min { get; set; }
    }

    private sealed class EffectDto
    {
        [JsonPropertyName("takeItem")]
        public string? TakeItem { get; set; }

        [JsonPropertyName("giveItem")]
        public string? GiveItem { get; set; }

        [JsonPropertyName("setFlag")]
        public string? SetFlag { get; set; }

        public int Amount { get; set; }
    }
}
