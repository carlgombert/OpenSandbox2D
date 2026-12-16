using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Dialogue;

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
            if (string.IsNullOrWhiteSpace(nodeDto.En))
                throw new InvalidDataException(
                    $"Dialogue {dto.Id} node '{key}': en is required.");

            var choices = new List<DialogueChoice>();
            if (nodeDto.Choices is not null)
            {
                foreach (var c in nodeDto.Choices)
                {
                    if (string.IsNullOrWhiteSpace(c.En))
                        throw new InvalidDataException(
                            $"Dialogue {dto.Id} node '{key}': choice en is required.");

                    var req = ToRequires(c.Requires);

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
                                SetFlag = e.SetFlag,
                                ClearFlag = e.ClearFlag,
                                AddStat = e.AddStat,
                                TakeCash = e.TakeCash,
                                GiveCash = e.GiveCash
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

        var starts = new List<DialogueStart>();
        foreach (var st in dto.Starts ?? new List<StartDto>())
        {
            if (string.IsNullOrWhiteSpace(st.Node) || !nodes.ContainsKey(st.Node))
                throw new InvalidDataException($"Dialogue {dto.Id}: conditional start node '{st.Node}' missing.");
            starts.Add(new DialogueStart(ToRequires(st.Requires), st.Node));
        }

        return new DialogueGraph
        {
            Id = dto.Id,
            Character = dto.Character ?? "",
            Start = dto.Start,
            Starts = starts,
            Nodes = nodes
        };
    }

    private static DialogueRequires? ToRequires(RequiresDto? r) =>
        r is null
            ? null
            : new DialogueRequires
            {
                Item = r.Item,
                MinCount = r.Min > 0 ? r.Min : 1,
                Flag = r.Flag,
                NotFlag = r.NotFlag,
                Flags = r.Flags ?? new List<string>(),
                NotFlags = r.NotFlags ?? new List<string>(),
                AnyFlag = r.AnyFlag ?? new List<string>(),
                NotItem = r.NotItem,
                Stat = r.Stat,
                MinStat = r.Min,
                MinCash = r.MinCash,
                MaxCash = r.MaxCash,
                Map = r.Map
            };

    private sealed class GraphDto
    {
        public string Id { get; set; } = "";
        public string? Character { get; set; }
        public string Start { get; set; } = "";
        public List<StartDto>? Starts { get; set; }
        public Dictionary<string, NodeDto>? Nodes { get; set; }
    }

    private sealed class StartDto
    {
        public RequiresDto? Requires { get; set; }
        public string Node { get; set; } = "";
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
        public string? NotFlag { get; set; }
        public List<string>? Flags { get; set; }
        public List<string>? NotFlags { get; set; }
        public List<string>? AnyFlag { get; set; }
        public string? NotItem { get; set; }
        public string? Stat { get; set; }
        public int Min { get; set; }
        public int MinCash { get; set; }
        public int? MaxCash { get; set; }
        public string? Map { get; set; }
    }

    private sealed class EffectDto
    {
        [JsonPropertyName("takeItem")]
        public string? TakeItem { get; set; }

        [JsonPropertyName("giveItem")]
        public string? GiveItem { get; set; }

        [JsonPropertyName("setFlag")]
        public string? SetFlag { get; set; }

        [JsonPropertyName("clearFlag")]
        public string? ClearFlag { get; set; }

        [JsonPropertyName("addStat")]
        public string? AddStat { get; set; }

        [JsonPropertyName("takeCash")]
        public int TakeCash { get; set; }

        [JsonPropertyName("giveCash")]
        public int GiveCash { get; set; }

        public int Amount { get; set; }
    }
}
