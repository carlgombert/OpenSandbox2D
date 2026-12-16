namespace OpenSandbox2D.Core;

/// <summary>Published by <see cref="Scenes.WorldScene"/> at the midpoint of a militia detention fade.</summary>
public readonly record struct DetentionRequest(
    int PlayerId,
    int Stars,
    int Fine,
    string FromMapId,
    bool Surrendered);
