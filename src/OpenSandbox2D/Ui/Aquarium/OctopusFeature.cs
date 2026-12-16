using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>The resident octopus: her sim, her painter and the brass plate with her name.</summary>
public sealed class OctopusFeature : ITankFeature
{
    private readonly OctopusSim _sim;
    private readonly OctopusPainter _painter;
    private readonly OctopusDef _def;

    public OctopusFeature(OctopusSim sim, OctopusPainter painter, OctopusDef def)
    {
        _sim = sim;
        _painter = painter;
        _def = def;
    }

    public Vector2? Focus => new Vector2(_sim.X, _sim.Y);

    public void Update(float dt) => _sim.Update(dt);

    public void Tap(float x, float y) => _sim.Startle(x, y);

    public void Point(float x, float y) => _sim.LookAt(x, y);

    public string? HoverAt(float x, float y, out Rectangle bounds)
    {
        bounds = new Rectangle((int)_sim.X - 24, (int)_sim.Y - 18, 48, (int)(_sim.FloorY - _sim.Y) + 20);
        if (!_sim.Contains(x, y))
            return null;
        return string.IsNullOrEmpty(_def.Name) ? _def.LabelEn : $"{_def.Name} · {_def.LabelEn}";
    }

    public void DrawMiddle(SpriteBatch sb, Point origin) => _painter.Draw(sb, _sim, origin);

    public void DrawFront(SpriteBatch sb, Point origin) => _painter.DrawInk(sb, _sim, origin);

    public void DrawGallery(SpriteBatch sb)
    {
    }

    public void DrawText(in UiText t)
    {
        if (string.IsNullOrEmpty(_def.Name))
            return;
        var plate = AquariumLayout.NamePlate(TankScene.Den);
        t.Draw(_def.Name.ToUpperInvariant(), plate.Center.X, plate.Y + 1.6f, 6f, Palette.Named("peat"), TextAlign.Center, shadow: false);
    }
}
