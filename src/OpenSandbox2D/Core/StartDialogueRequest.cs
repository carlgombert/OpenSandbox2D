namespace OpenSandbox2D.Core;

public readonly record struct StartDialogueRequest(
    string DialogueId,
    string SpeakerRu,
    string SpeakerEn,
    string ColorKey,
    string PortraitStem = "",
    string NpcId = "",
    int PlayerId = 0);
