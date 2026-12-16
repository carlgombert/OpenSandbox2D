using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.NpcAi;

public readonly record struct NpcPlace(string MapId, int X, int Y, Facing? Facing = null);
