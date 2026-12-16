namespace OpenSandbox2D.Dialogue;

public sealed class DialogueRunner
{
    private DialogueGraph? _graph;
    private string? _nodeId;
    private IDialogueContext? _context;

    public bool IsActive => _graph is not null && _nodeId is not null;

    public DialogueGraph? Graph => _graph;

    public DialogueNode? CurrentNode =>
        _graph is not null && _nodeId is not null && _graph.Nodes.TryGetValue(_nodeId, out var n)
            ? n
            : null;

    public IReadOnlyList<DialogueChoice> VisibleChoices
    {
        get
        {
            var node = CurrentNode;
            if (node is null || _context is null)
                return Array.Empty<DialogueChoice>();

            return node.Choices.Where(c => Meets(c.Requires, _context)).ToList();
        }
    }

    public void Start(DialogueGraph graph, IDialogueContext context)
    {
        _graph = graph;
        _context = context;
        _nodeId = graph.Starts.FirstOrDefault(st => Meets(st.Requires, context))?.Node ?? graph.Start;
        if (!_graph.Nodes.ContainsKey(_nodeId))
            throw new InvalidOperationException($"Start node '{_nodeId}' missing from {graph.Id}.");
    }

    public void Stop()
    {
        _graph = null;
        _nodeId = null;
        _context = null;
    }

    public void Choose(int visibleIndex)
    {
        if (!IsActive || _context is null)
            return;

        var choices = VisibleChoices;
        if (visibleIndex < 0 || visibleIndex >= choices.Count)
            return;

        var choice = choices[visibleIndex];
        ApplyEffects(choice.Effects, _context);

        if (string.IsNullOrEmpty(choice.Next))
        {
            Stop();
            return;
        }

        if (_graph is null || !_graph.Nodes.ContainsKey(choice.Next))
            throw new InvalidOperationException($"Next node '{choice.Next}' missing.");

        _nodeId = choice.Next;
    }

    public static bool Meets(DialogueRequires? requires, IDialogueContext context)
    {
        if (requires is null)
            return true;

        if (!string.IsNullOrEmpty(requires.Item) &&
            !context.HasItem(requires.Item, requires.MinCount))
            return false;

        if (!string.IsNullOrEmpty(requires.Flag) && !context.HasFlag(requires.Flag))
            return false;

        if (!string.IsNullOrEmpty(requires.NotFlag) && context.HasFlag(requires.NotFlag))
            return false;

        if (!string.IsNullOrEmpty(requires.NotItem) && context.HasItem(requires.NotItem))
            return false;

        if (requires.Flags.Any(f => !context.HasFlag(f)) || requires.NotFlags.Any(context.HasFlag))
            return false;

        if (requires.AnyFlag.Count > 0 && !requires.AnyFlag.Any(context.HasFlag))
            return false;

        if (!string.IsNullOrEmpty(requires.Stat) &&
            context.GetStat(requires.Stat) < requires.MinStat)
            return false;

        if (requires.MinCash > 0 && context.Cash < requires.MinCash)
            return false;

        if (requires.MaxCash is { } maxCash && context.Cash > maxCash)
            return false;

        if (!string.IsNullOrEmpty(requires.Map) &&
            !string.Equals(context.CurrentMap, requires.Map, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    public static void ApplyEffects(IEnumerable<DialogueEffect> effects, IDialogueContext context)
    {
        foreach (var e in effects)
        {
            if (!string.IsNullOrEmpty(e.TakeItem))
                context.TryTakeItem(e.TakeItem, e.Amount);
            if (!string.IsNullOrEmpty(e.GiveItem))
                context.GiveItem(e.GiveItem, e.Amount);
            if (e.TakeCash > 0)
                context.TrySpendCash(e.TakeCash);
            if (e.GiveCash > 0)
                context.AddCash(e.GiveCash);
            if (!string.IsNullOrEmpty(e.SetFlag))
                context.SetFlag(e.SetFlag);
            if (!string.IsNullOrEmpty(e.ClearFlag))
                context.ClearFlag(e.ClearFlag);
            if (!string.IsNullOrEmpty(e.AddStat))
                context.SetStat(e.AddStat, context.GetStat(e.AddStat) + e.Amount);
        }
    }
}
