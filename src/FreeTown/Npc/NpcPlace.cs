using FreeTown.Rendering;

namespace FreeTown.NpcAi;

public readonly record struct NpcPlace(string MapId, int X, int Y, Facing? Facing = null);
