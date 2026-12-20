using OpenSandbox2D.Arena;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Battle Royale on the battleground: chests (closed, opening, open with a burst in the colour of their best
/// item), loot on the ground with rarity glows and light beams, supply drops under a parachute, and the storm
/// drawn over everything outside the safe circle.
/// </summary>
public partial class WorldScene
{
    private RoyaleMatch? Royale => ArenaMatch?.Royale;

    /// <summary>A chest the local player could open or an item they could take this frame (for the outline).</summary>
    /// <summary>Where the local player aims, in world pixels (the Battle Royale compass reads it).</summary>
    public float ArenaAimX => _combat.AimX;
    public float ArenaAimY => _combat.AimY;

    public int RoyaleHighlightChestId { get; set; } = -1;
    public int RoyaleHighlightLootId { get; set; } = -1;

    private void AddRoyaleDrawables(List<(float sortY, Action draw)> drawables, SpriteBatch sb)
    {
        if (Royale is not { } royale)
            return;
        float camX = _camera.X, camY = _camera.Y;
        float left = camX - 48f, right = camX + Game1.VirtualWidth + 48f;
        float top = camY - 48f, bottom = camY + Game1.VirtualHeight + 260f;

        foreach (var chest in royale.World.Chests)
        {
            if (chest.X < left || chest.X > right || chest.Y < top || chest.Y > bottom)
                continue;
            var c = chest;
            drawables.Add((c.Y, () => DrawRoyaleChest(sb, royale, c)));
        }

        foreach (var item in royale.World.Loot)
        {
            if (!item.Alive || item.X < left || item.X > right || item.Y < top || item.Y > bottom - 200f)
                continue;
            var l = item;
            drawables.Add((l.Y + 2f, () => DrawRoyaleLoot(sb, l)));
        }
    }

    private void DrawRoyaleChest(SpriteBatch sb, RoyaleMatch royale, RoyaleChest c)
    {
        var px = _sprites.WhitePixel;
        string sid = $"br_chest_{c.Kind}_{(c.IsOpen ? "open" : "closed")}";
        if (!_sprites.TryGet(sid, out var tex))
            return;

        float lift = c.DropHeight;
        // Opening: the lid rattles harder as the hold completes.
        float shake = 0f;
        if (!c.IsOpen && c.OpenProgress > 0f)
        {
            float need = royale.Catalog.Chest(c.Kind).OpenSeconds;
            float t = Math.Clamp(c.OpenProgress / MathF.Max(0.01f, need), 0f, 1f);
            shake = MathF.Sin(_bobTime * 70f) * (0.6f + t * 1.4f);
        }

        int sx = PixelSnap.ToScreen(c.X - tex.Width / 2f + shake, _camera.X);
        int sy = PixelSnap.ToScreen(c.Y - tex.Height - lift, _camera.Y);
        int gx = PixelSnap.ToScreen(c.X, _camera.X);
        int gy = PixelSnap.ToScreen(c.Y, _camera.Y);

        // Ground shadow (grows as a falling drop gets close)
        float shadowScale = lift > 0f ? Math.Clamp(1f - lift / RoyaleMatch.SupplyDropHeight, 0.25f, 1f) : 1f;
        int sw = (int)(tex.Width * 0.8f * shadowScale);
        sb.Draw(px, new Rectangle(gx - sw / 2, gy - 2, sw, 3), Palette.Black * 0.35f);

        // Unopened chests hum with a faint warm glint so they read across a field.
        if (!c.IsOpen && lift <= 0f)
        {
            float glint = 0.5f + 0.5f * MathF.Sin(_bobTime * 2.4f + c.Id);
            sb.Draw(px, new Rectangle(gx - tex.Width / 2 + 2, gy - tex.Height - 2, tex.Width - 4, 1), Palette.Named("honey") * (0.25f + 0.3f * glint));
        }

        bool lit = c.Id == RoyaleHighlightChestId;
        if (lit)
            DrawSpriteOutline(sb, tex, sx, sy, Palette.Named("paper"));
        sb.Draw(tex, new Rectangle(sx, sy, tex.Width, tex.Height), Color.White);

        if (lift > 0f && _sprites.TryGet("br_parachute", out var chute))
        {
            float sway = MathF.Sin(_bobTime * 1.6f + c.Id) * 2f;
            int cx = PixelSnap.ToScreen(c.X - chute.Width / 2f + sway, _camera.X);
            int cy = sy - chute.Height + 6;
            sb.Draw(chute, new Rectangle(cx, cy, chute.Width, chute.Height), Color.White);
        }

        // Opened: a burst of rays and sparks in the colour of the best thing inside, then a fading beam.
        if (c.IsOpen && c.OpenAge < 1.2f)
        {
            var col = Palette.Named(RoyaleRarities.ColorName(c.BestRarity));
            float t = c.OpenAge / 1.2f;
            float a = 1f - t;
            int cy = gy - tex.Height / 2 - 2;
            int rays = 10;
            for (int i = 0; i < rays; i++)
            {
                float ang = i * MathF.Tau / rays + c.Id;
                float len = 6f + 22f * MathF.Sqrt(t);
                for (int s = 2; s < (int)len; s += 2)
                {
                    int rx = gx + (int)(MathF.Cos(ang) * s);
                    int ry = cy + (int)(MathF.Sin(ang) * s * 0.7f);
                    sb.Draw(px, new Rectangle(rx, ry, 1, 1), col * (a * (1f - s / len)));
                }
            }
            int beamH = (int)(44 * (1f - t * 0.5f));
            sb.Draw(px, new Rectangle(gx - 3, cy - beamH, 6, beamH), col * (0.22f * a));
            sb.Draw(px, new Rectangle(gx - 1, cy - beamH, 2, beamH), Palette.White * (0.35f * a));
        }
    }

    private void DrawRoyaleLoot(SpriteBatch sb, RoyaleLootItem l)
    {
        var px = _sprites.WhitePixel;
        bool isGun = RoyaleCatalog.TryParseWeapon(l.ItemId, out _, out var rarity);
        var col = isGun ? Palette.Named(RoyaleRarities.ColorName(rarity)) : Palette.Named("paper");
        string icon = _items.GetOrFallback(l.ItemId).Icon;
        if (!_sprites.TryGet(icon, out var tex))
            return;

        float bob = l.Landed ? MathF.Round(MathF.Sin(_bobTime * 3f + l.Id * 0.7f) * 1.2f) : 0f;
        int gx = PixelSnap.ToScreen(l.X, _camera.X);
        int gy = PixelSnap.ToScreen(l.Y, _camera.Y);

        // Ground glow ellipse and, for Rare and up, a light beam that shows where good loot lies.
        float pulse = 0.65f + 0.35f * MathF.Sin(_bobTime * 3.2f + l.Id);
        sb.Draw(px, new Rectangle(gx - 7, gy - 1, 14, 3), col * (0.28f * pulse));
        sb.Draw(px, new Rectangle(gx - 5, gy - 2, 10, 1), col * (0.18f * pulse));
        if (isGun && rarity >= RoyaleRarity.Rare && l.Landed)
        {
            int beamH = 20 + (int)rarity * 6;
            sb.Draw(px, new Rectangle(gx - 2, gy - beamH, 4, beamH), col * (0.13f * pulse));
            sb.Draw(px, new Rectangle(gx, gy - beamH, 1, beamH), col * (0.28f * pulse));
        }

        int ux = gx - tex.Width / 2;
        int uy = PixelSnap.ToScreen(l.Y - l.Z - tex.Height + 3f + bob, _camera.Y);
        if (l.Id == RoyaleHighlightLootId)
            DrawSpriteOutline(sb, tex, ux, uy, Palette.Named("paper"));
        else if (isGun)
            DrawSpriteOutline(sb, tex, ux, uy, col * 0.85f);
        sb.Draw(tex, new Rectangle(ux, uy, tex.Width, tex.Height), Color.White);

        if (l.Count > 1)
        {
            // Small stack pips under the icon instead of text in the world.
            int pips = Math.Min(4, 1 + l.Count / 30);
            for (int i = 0; i < pips; i++)
                sb.Draw(px, new Rectangle(ux + tex.Width - 3 - i * 2, uy + tex.Height - 1, 1, 1), Palette.Named("paper"));
        }
    }

    /// <summary>A one-pixel silhouette around a sprite (draws it offset four ways in a flat colour).</summary>
    private static void DrawSpriteOutline(SpriteBatch sb, Texture2D tex, int x, int y, Color col)
    {
        sb.Draw(tex, new Rectangle(x - 1, y, tex.Width, tex.Height), col);
        sb.Draw(tex, new Rectangle(x + 1, y, tex.Width, tex.Height), col);
        sb.Draw(tex, new Rectangle(x, y - 1, tex.Width, tex.Height), col);
        sb.Draw(tex, new Rectangle(x, y + 1, tex.Width, tex.Height), col);
    }

    /// <summary>
    /// Storm: every screen row outside the safe circle is washed in storm violet with drifting bands; the
    /// circle's edge is a bright animated wall, and the next circle is a thin white line.
    /// </summary>
    private void DrawRoyaleStorm(SpriteBatch sb)
    {
        if (Royale is not { } royale)
            return;
        var storm = royale.Storm;
        var px = _sprites.WhitePixel;
        float camX = PixelSnap.SnapCamera(_camera.X);
        float camY = PixelSnap.SnapCamera(_camera.Y);
        int w = Game1.VirtualWidth, h = Game1.VirtualHeight;
        float cx = storm.CenterX - camX, cy = storm.CenterY - camY, r = storm.Radius;
        var fill = Palette.Named("violet");
        var band = Palette.Named("indigo");
        var edge = Palette.Named("lavender");

        for (int y = 0; y < h; y += 2)
        {
            float dy = y + 1 - cy;
            float bandA = 0.05f * (1f + MathF.Sin((y + camY) * 0.05f + _bobTime * 1.3f));
            Color rowCol = fill * 0.30f;
            if (MathF.Abs(dy) >= r)
            {
                sb.Draw(px, new Rectangle(0, y, w, 2), rowCol);
                sb.Draw(px, new Rectangle(0, y, w, 1), band * bandA);
                continue;
            }
            float half = MathF.Sqrt(r * r - dy * dy);
            int x0 = (int)MathF.Floor(cx - half);
            int x1 = (int)MathF.Ceiling(cx + half);
            if (x0 > 0)
            {
                sb.Draw(px, new Rectangle(0, y, Math.Min(w, x0), 2), rowCol);
                sb.Draw(px, new Rectangle(0, y, Math.Min(w, x0), 1), band * bandA);
            }
            if (x1 < w)
            {
                sb.Draw(px, new Rectangle(Math.Max(0, x1), y, w - Math.Max(0, x1), 2), rowCol);
                sb.Draw(px, new Rectangle(Math.Max(0, x1), y, w - Math.Max(0, x1), 1), band * bandA);
            }
            // Wall of the storm: a few bright pixels on each side that shimmer.
            float shimmer = 0.55f + 0.45f * MathF.Sin(y * 0.3f + _bobTime * 6f);
            if (x0 >= -2 && x0 <= w + 2)
                sb.Draw(px, new Rectangle(x0 - 2, y, 3, 2), edge * (0.7f * shimmer));
            if (x1 >= -2 && x1 <= w + 2)
                sb.Draw(px, new Rectangle(x1 - 1, y, 3, 2), edge * (0.7f * shimmer));
        }

        // Next safe circle (white dashes)
        if (!storm.Closed && storm.NextRadius < storm.Radius - 1f)
        {
            float nx = storm.NextX - camX, ny = storm.NextY - camY, nr = storm.NextRadius;
            int segs = Math.Clamp((int)(nr * 0.6f), 24, 400);
            for (int i = 0; i < segs; i += 2)
            {
                float a = i * MathF.Tau / segs;
                int x = (int)(nx + MathF.Cos(a) * nr);
                int y = (int)(ny + MathF.Sin(a) * nr);
                if (x >= 0 && x < w && y >= 0 && y < h)
                    sb.Draw(px, new Rectangle(x, y, 2, 1), Palette.White * 0.8f);
            }
        }
    }
}
