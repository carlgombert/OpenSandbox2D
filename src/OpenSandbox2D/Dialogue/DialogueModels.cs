namespace OpenSandbox2D.Dialogue;

public sealed class DialogueGraph
{
    public string Id { get; init; } = "";
    public string Character { get; init; } = "";
    public string Start { get; init; } = "";
    /// <summary>Opening nodes tried in order before <see cref="Start"/>: the first whose requires hold wins.</summary>
    public IReadOnlyList<DialogueStart> Starts { get; init; } = Array.Empty<DialogueStart>();
    public Dictionary<string, DialogueNode> Nodes { get; init; } = new();
}

/// <summary>A conditional opening line ("starts" in JSON): greet differently once the story has moved on.</summary>
public sealed record DialogueStart(DialogueRequires? Requires, string Node);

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
    /// <summary>All of these flags must be set.</summary>
    public IReadOnlyList<string> Flags { get; init; } = Array.Empty<string>();
    /// <summary>None of these flags may be set.</summary>
    public IReadOnlyList<string> NotFlags { get; init; } = Array.Empty<string>();
    /// <summary>At least one of these flags must be set (when non-empty).</summary>
    public IReadOnlyList<string> AnyFlag { get; init; } = Array.Empty<string>();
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
    public string? ClearFlag { get; init; }
    /// <summary>Adds <see cref="Amount"/> to this counter.</summary>
    public string? AddStat { get; init; }
    public int TakeCash { get; init; }
    public int GiveCash { get; init; }
}
