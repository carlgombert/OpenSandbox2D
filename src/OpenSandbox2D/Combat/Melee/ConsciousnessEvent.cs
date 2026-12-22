namespace OpenSandbox2D.Combat.Melee;

/// <summary>
/// Published on <see cref="Core.EventBus"/> whenever a player or NPC crosses into or out of unconsciousness.
/// Exposed as a stable integration point for other systems (such as carrying/throwing unconscious bodies).
/// </summary>
public readonly record struct EntityUnconsciousEvent(
    string EntityId,
    int PlayerId,
    bool IsUnconscious,
    string MapId,
    float X,
    float Y,
    string? AttackerId = null)
{
    public bool IsPlayer => PlayerId >= 0;
}
