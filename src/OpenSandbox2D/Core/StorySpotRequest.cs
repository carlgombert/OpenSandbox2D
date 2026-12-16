namespace OpenSandbox2D.Core;

/// <summary>The player used a story spot (content/story/spots.json); the game decides what happens.</summary>
public readonly record struct StorySpotRequest(string SpotId);
