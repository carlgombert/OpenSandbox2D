using OpenSandbox2D.Core;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Minigames;

/// <summary>How a minigame ended (or that it is still going).</summary>
public enum MinigameOutcome
{
    Running,
    /// <summary>The player stepped away (Esc or the leave button). Nothing is paid or taken.</summary>
    Quit,
    Won,
    Lost
}

/// <summary>
/// A full-screen minigame hosted by the world (the safe dial, the keypad, the bar rush...). The world pauses
/// behind it, like a casino table. One at a time; <see cref="Scenes.WorldScene.OpenMinigame"/> hosts it.
/// </summary>
public interface IMinigame
{
    MinigameOutcome Update(in PlayerIntent intent, float dt);

    /// <summary>Pixel layer, drawn into the virtual target after lighting.</summary>
    void DrawPixels(SpriteBatch sb);

    /// <summary>Text layer, drawn in screen space over the upscaled frame.</summary>
    void DrawText(in UiText t);

    /// <summary>0..100 grade for games that pay by how well you did (the bar rush, the shootaround). 0 when unused.</summary>
    int Score { get; }

    /// <summary>True for minigames that fill the whole screen: the world HUD (health, hotbar, prompts) hides behind them.</summary>
    bool CoversHud => false;

    /// <summary>Screenshot harness: advance into an interesting state (simulated play).</summary>
    void DebugStage(float seconds) { }
}
