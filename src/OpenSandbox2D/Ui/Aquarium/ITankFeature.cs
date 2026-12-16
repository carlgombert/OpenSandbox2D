using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// A resident of a tank with its own sim and painter rather than a free swimmer: the octopus,
/// a garden eel colony, the electric eel. Tank coordinates unless a method says otherwise.
/// </summary>
public interface ITankFeature
{
    void Update(float dt);

    /// <summary>A tap on the glass.</summary>
    void Tap(float x, float y);

    /// <summary>The pointer is over the glass (the octopus follows it with her eyes).</summary>
    void Point(float x, float y);

    /// <summary>Name of whatever is under the pointer, and its bounds for the hover brackets.</summary>
    string? HoverAt(float x, float y, out Rectangle bounds);

    /// <summary>Drawn among the animals, behind the near swimmers.</summary>
    void DrawMiddle(SpriteBatch sb, Point origin);

    /// <summary>Drawn in front of the front decor (ink, sparks, bubbles).</summary>
    void DrawFront(SpriteBatch sb, Point origin);

    /// <summary>Drawn over the gallery, in screen pixels: lamps and dials on the frame.</summary>
    void DrawGallery(SpriteBatch sb);

    void DrawText(in UiText t);

    /// <summary>Screenshot harness: a spot worth pointing at.</summary>
    Vector2? Focus { get; }
}
