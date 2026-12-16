namespace OpenSandbox2D.Core;

/// <summary>Short notification above the hotbar ("+1 Bread", "Not hungry"). Published by scenes.</summary>
public readonly record struct HudToast(string TextEn, string? IconId = null);
