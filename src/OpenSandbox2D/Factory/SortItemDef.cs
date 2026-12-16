namespace OpenSandbox2D.Factory;

/// <summary>
/// Something that rides the belt. <see cref="Frames"/> are sprite ids (two frames for things
/// that wriggle); <see cref="Weight"/> is its relative spawn chance.
/// </summary>
public sealed record SortItemDef(string Id, string En, IReadOnlyList<string> Frames, IReadOnlyList<string> Tags, int Weight);
