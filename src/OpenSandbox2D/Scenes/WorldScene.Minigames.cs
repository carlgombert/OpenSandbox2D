using OpenSandbox2D.Core;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Minigames;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>Hosts one full-screen <see cref="IMinigame"/> at a time (safes, keypads, story minigames).</summary>
public sealed partial class WorldScene
{
    private IMinigame? _minigame;
    private Action<MinigameOutcome, int>? _minigameDone;

    public bool IsMinigameOpen => _minigame is not null;

    /// <summary>Open <paramref name="game"/> over the world; <paramref name="done"/> runs once when it ends.</summary>
    public void OpenMinigame(IMinigame game, Action<MinigameOutcome, int>? done)
    {
        CloseMenus();
        _readMode = false;
        _ticketMode = false;
        _shopMode = false;
        _vendorMode = false;
        _fishBuyerMode = false;
        _decorateMode = false;
        _minigame = game;
        _minigameDone = done;
    }

    private void UpdateMinigame(in PlayerIntent intent, float dt)
    {
        if (_minigame is not { } game)
            return;
        var outcome = game.Update(intent, dt);
        if (outcome == MinigameOutcome.Running)
            return;
        var done = _minigameDone;
        _minigame = null;
        _minigameDone = null;
        done?.Invoke(outcome, game.Score);
    }

    /// <summary>Screenshot harness: let the open minigame play itself for <paramref name="seconds"/>.</summary>
    public void DebugStageMinigame(float seconds) => _minigame?.DebugStage(seconds);

    private void DrawMinigame(SpriteBatch sb) => _minigame?.DrawPixels(sb);

    private void DrawMinigameText(in UiText t) => _minigame?.DrawText(t);
}
