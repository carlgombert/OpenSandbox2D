namespace OpenSandbox2D.Combat;

/// <summary>An NPC wants to fire at a ground point. The scene's combat system turns it into bullets.</summary>
public readonly record struct ShotRequest(string NpcId, float TargetX, float TargetY, string? WeaponId = null);
