namespace OpenSandbox2D.Arena;

/// <summary>A named place on the Battle Royale map (tiles): shown on the map and used by bots to pick landings.</summary>
public sealed record RoyalePoi(string NameEn, int X, int Y, int Radius, int LootWeight);

/// <summary>Where a chest may stand (tile) and how likely it spawns in a match.</summary>
public sealed record RoyaleChestSpot(string Kind, int X, int Y, float Chance);

/// <summary>The Battle Royale part of a battleground's entry in <c>arena_maps.json</c>.</summary>
public sealed record RoyaleMapDef(
    IReadOnlyList<RoyalePoi> Pois,
    IReadOnlyList<RoyaleChestSpot> ChestSpots,
    IReadOnlyList<TileCoord> FloorSpots,
    IReadOnlyList<TileCoord> LandingSpots);
