using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// Draws a <see cref="Swimmer"/> from its right-facing sprite as one-pixel columns, so the body
/// can move: a travelling wave bends whales up and down (fluke strokes), the tail of a fish
/// or shark foreshortens as it sweeps side to side, the body pitches with the swim direction,
/// and a turn squashes the sprite through edge-on before it flips.
/// </summary>
public sealed class SwimmerPainter
{
    private readonly SpriteFactory _sprites;
    private readonly JellyPainter _jellies;

    public SwimmerPainter(SpriteFactory sprites)
    {
        _sprites = sprites;
        _jellies = new JellyPainter(sprites);
    }

    /// <summary>Sprite size for the sim; a missing sprite gets a small placeholder size.</summary>
    public SwimmerSize SizeOf(string sprite) =>
        _sprites.Defs.TryGetValue(sprite, out var def) ? new SwimmerSize(def.Width, def.Height) : new SwimmerSize(12, 8);

    public void Draw(SpriteBatch sb, Swimmer s, Point origin, float alpha = 1f)
    {
        if (s.Species.Body != BodyKind.Fish)
        {
            _jellies.Draw(sb, s, origin, alpha);
            return;
        }

        if (!_sprites.TryGet(s.Species.Sprite, out var tex))
            return;

        var w = tex.Width;
        var h = tex.Height;
        var sp = s.Species;

        // mid-turn: the old facing shrinks to edge-on, then the new one grows back
        var facing = s.Turn < 0.5f ? -s.Facing : s.Facing;
        var squash = MathF.Max(0.14f, MathF.Abs(MathF.Cos(MathF.PI * s.Turn)));

        // nose up when climbing, down when diving
        var pitch = Math.Clamp(s.Vy / (MathF.Abs(s.Vx) + 8f), -0.32f, 0.32f) * squash;

        var sweep = sp.Sweep * (0.5f + 0.5f * MathF.Sin(s.Phase));
        const float tailFrom = 0.55f;
        var cx = origin.X + s.X;
        var cy = origin.Y + s.Y;
        var tint = Color.White * alpha;

        for (var col = 0; col < w; col++)
        {
            // u: 0 at the nose (right edge of the sprite), 1 at the tail tip
            var u = 1f - col / (float)Math.Max(1, w - 1);
            var along = col - w / 2f;                      // + toward the head
            if (u > tailFrom && sweep > 0f)
            {
                var pivot = w / 2f - tailFrom * (w - 1);
                along = pivot + (along - pivot) * (1f - sweep);
            }

            var dx = along * squash * facing;
            var bend = sp.Bend * MathF.Sin(s.Phase - u * 2.4f) * MathF.Pow(u, 1.6f);
            var dy = dx * pitch + bend;

            var x = (int)MathF.Round(cx + dx);
            var y = (int)MathF.Round(cy - h / 2f + dy);
            sb.Draw(tex, new Rectangle(x, y, 1, h), new Rectangle(col, 0, 1, h), tint);
        }
    }

    /// <summary>Corner ticks around a hovered animal.</summary>
    public static void Brackets(SpriteBatch sb, Texture2D pixel, Rectangle r, Color c)
    {
        const int len = 3;
        foreach (var (x, y, sx, sy) in new[] { (r.X, r.Y, 1, 1), (r.Right - 1, r.Y, -1, 1), (r.X, r.Bottom - 1, 1, -1), (r.Right - 1, r.Bottom - 1, -1, -1) })
        {
            sb.Draw(pixel, new Rectangle(sx > 0 ? x : x - len + 1, y, len, 1), c);
            sb.Draw(pixel, new Rectangle(x, sy > 0 ? y : y - len + 1, 1, len), c);
        }
    }
}
