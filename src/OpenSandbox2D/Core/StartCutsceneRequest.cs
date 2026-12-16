using OpenSandbox2D.Cutscene;

namespace OpenSandbox2D.Core;

/// <summary>Published to trigger either a catalog cutscene by id or an inline generated script.</summary>
public readonly record struct StartCutsceneRequest(
    string? CutsceneId = null,
    CutsceneScript? InlineScript = null);
