namespace FreeTown.Dialogue;

public sealed class DialogueGraph
{
    public string Id { get; init; } = "";
    public string Character { get; init; } = "";
    public string Start { get; init; } = "";
    public Dictionary<string, DialogueNode> Nodes { get; init; } = new();
}

public sealed class DialogueNode
{
    public string Portrait { get; init; } = "neutral";
    public string Ru { get; init; } = "";
    public string En { get; init; } = "";
    public List<DialogueChoice> Choices { get; init; } = new();
}

public sealed class DialogueChoice
{
    public string Ru { get; init; } = "";
    public string En { get; init; } = "";
    public DialogueRequires? Requires { get; init; }
    public List<DialogueEffect> Effects { get; init; } = new();
    public string? Next { get; init; }
}

public sealed class DialogueRequires
{
    public string? Item { get; init; }
    public int MinCount { get; init; } = 1;
    public string? Flag { get; init; }
    /// <summary>Hidden once this flag is set (a hand-in that has already happened).</summary>
    public string? NotFlag { get; init; }
    /// <summary>Hidden while the player carries this item (do not offer a second one).</summary>
    public string? NotItem { get; init; }
    public string? Stat { get; init; }
    public int MinStat { get; init; }
}

public sealed class DialogueEffect
{
    public string? TakeItem { get; init; }
    public string? GiveItem { get; init; }
    public int Amount { get; init; } = 1;
    public string? SetFlag { get; init; }
}
