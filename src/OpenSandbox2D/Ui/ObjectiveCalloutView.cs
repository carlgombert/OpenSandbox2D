using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Big top-centre prompt for an objective that wants the player's eye ("SWITCH TO THE SUB MACHINE GUN",
/// "AIR THIS PLACE OUT"). Sits under the encounter plaque when a fight is up; the frame blinks when it first shows.
/// </summary>
public sealed class ObjectiveCalloutView
{
    private const float Size = HudLayout.Title;
    private const int PadX = 10;
    private const int Height = 17;
    private const float BlinkSeconds = 1.2f;

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private string? _shown;
    private float _age;

    public ObjectiveCalloutView(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _measure = measure;
    }

    public void Update(float dt) => _age += MathF.Max(0f, dt);

    /// <summary>Restarts the clock when the text changes; false when there is nothing to show (or it timed out).</summary>
    private bool Visible(HudState s)
    {
        if (s.ObjectiveCalloutEn is not { Length: > 0 } text || !string.IsNullOrEmpty(s.EncounterNotice))
        {
            _shown = null;
            return false;
        }

        if (!string.Equals(text, _shown, StringComparison.Ordinal))
        {
            _shown = text;
            _age = 0f;
        }

        return s.ObjectiveCalloutSeconds <= 0f || _age < s.ObjectiveCalloutSeconds;
    }

    private Rectangle Box(HudState s)
    {
        var w = (int)MathF.Ceiling(_measure.Measure(_shown!, Size)) + PadX * 2;
        var y = !s.EncounterActive ? 6 : s.DrillShown ? 54 : 32;
        return new Rectangle((HudLayout.W - w) / 2, y, w, Height);
    }

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (!Visible(s))
            return;
        var r = Box(s);
        _paint.Panel(sb, r, PanelStyle.Plaque);
        var lit = _age >= BlinkSeconds || ((int)(_age * 6f) & 1) == 0;
        _paint.Outline(sb, r, lit ? Palette.Named("signalyellow") : Palette.Named("golddark"));
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (_shown is null || !Visible(s))
            return;
        var r = Box(s);
        t.Draw(_shown, r.Center.X, r.Y + 4f, Size, Palette.Named("signalyellow"), TextAlign.Center);
    }
}
