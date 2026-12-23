namespace OpenSandbox2D.Core;

/// <summary>Published by WorldScene when the player interacts with a computer desk or terminal.</summary>
public readonly record struct OpenComputerRequest(
    int PlayerId,
    string MapId,
    string TerminalNameEn,
    string? FocusBusinessTicker = null);

/// <summary>Published by DesktopScene when the player logs off or shuts down the computer.</summary>
public readonly record struct CloseComputerRequest(int PlayerId);

/// <summary>Published when an in-game action may move the regional stock market.</summary>
public readonly record struct MarketGameEvent(
    string EventType,
    string? MapId = null,
    string? SubjectId = null,
    double Strength = 1.0);
