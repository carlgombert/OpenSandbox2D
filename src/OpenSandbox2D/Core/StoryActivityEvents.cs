using OpenSandbox2D.Factory;

namespace OpenSandbox2D.Core;

/// <summary>Published when a Pressworks sorting shift finishes and settles wages.</summary>
public readonly record struct FactoryShiftSettledEvent(int ShiftNumber, int TotalPaid, ShiftEndReason Reason);

/// <summary>Published when the player lands a catch while fishing.</summary>
public readonly record struct FishCaughtEvent(string FishId, bool Junk);

/// <summary>Published when the player sells fish at the Town Aquarium desk.</summary>
public readonly record struct FishSoldEvent(int FishCount, int TotalPaid);

/// <summary>Published when all fish-people waves are cleared during #PROTECTPETER.</summary>
public readonly record struct AquariumDefenseCompletedEvent(int TotalKilled);
