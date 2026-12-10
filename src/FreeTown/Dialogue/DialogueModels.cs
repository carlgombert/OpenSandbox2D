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
    /// <summary>Minimum wallet balance required to show this choice.</summary>
    public int MinCash { get; init; }
    /// <summary>Maximum wallet balance allowed to show this choice (e.g. "I'm short on cash").</summary>
    public int? MaxCash { get; init; }
    /// <summary>Only show this choice while the player is on this map.</summary>
    public string? Map { get; init; }
}

public sealed class DialogueEffect
{
    public string? TakeItem { get; init; }
    public string? GiveItem { get; init; }
    public int Amount { get; init; } = 1;
    public string? SetFlag { get; init; }
    public int TakeCash { get; init; }
    public int GiveCash { get; init; }
}
