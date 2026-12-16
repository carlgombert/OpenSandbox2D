using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Draws crisp overhead NPC status indicators (pixel pass) and English bark bubbles
/// (screen-space TTF pass), capped to at most 3 nearby barks so the town never feels cluttered.
/// Uses only <see cref="Palette"/> colors.
/// </summary>
public static class WorldBarkOverlay
{
    public const int MaxVisibleBarks = 3;

    /// <summary>Draws tiny pixel-art status badges (?, !, Zzz, ...) and bark pill backdrops in virtual space.</summary>
    public static void DrawPixels(
        SpriteBatch sb,
        Texture2D pixel,
        PixelFont pixelFont,
        NpcWorld npcWorld,
        IReadOnlyList<Npc> visibleNpcs,
        float camX,
        float camY,
        float playerX,
        float playerY,
        UiText measure)
    {
        var activeBarks = CollectBarks(npcWorld, visibleNpcs, camX, camY, playerX, playerY);

        for (var i = 0; i < visibleNpcs.Count; i++)
        {
            var npc = visibleNpcs[i];
            if (npc.IsDead || npcWorld.GetAgent(npc.Id) is not { } agent)
                continue;
            if (agent.Brain.StatusIcon == NpcStatusIcon.None)
                continue;
            // Skip tiny badge if a full bark bubble is already shown for this NPC
            if (activeBarks.Any(b => ReferenceEquals(b.Npc, npc)))
                continue;

            var vx = PixelSnap.ToScreen(npc.X + Npc.BodyWidth * 0.5f, camX);
            var vy = PixelSnap.ToScreen(npc.Y - 12f, camY);
            if (vx < -12 || vx > Game1.VirtualWidth + 12 || vy < -12 || vy > Game1.VirtualHeight + 12)
                continue;

            var (glyph, col) = agent.Brain.StatusIcon switch
            {
                NpcStatusIcon.Exclaim => ("!", Palette.Danger),
                NpcStatusIcon.PoliceAlert => ("!", (Environment.TickCount64 / 220 & 1) == 0 ? Palette.Named("signalred") : Palette.Named("neonblue")),
                NpcStatusIcon.Witness => ("CALL", (Environment.TickCount64 / 200 & 1) == 0 ? Palette.Named("signalyellow") : Palette.Named("signalred")),
                NpcStatusIcon.Cower => ("!!", Palette.Rust),
                NpcStatusIcon.Question => ("?", Palette.Gold),
                NpcStatusIcon.Sleep => ("z", Palette.Sky),
                NpcStatusIcon.Chat => ("...", Palette.Paper),
                _ => ("", Palette.Paper)
            };
            if (glyph.Length == 0)
                continue;

            var gw = glyph.Length * 4;
            var rx = vx - gw / 2 - 2;
            var ry = vy - (agent.Brain.StatusIcon is NpcStatusIcon.PoliceAlert or NpcStatusIcon.Witness ? 6 : 4);
            sb.Draw(pixel, new Rectangle(rx, ry, gw + 4, 8), Palette.Ink * 0.8f);
            pixelFont.Draw(sb, glyph, rx + 2, ry + 1, col, scale: 1);
        }

        for (var i = 0; i < activeBarks.Count; i++)
        {
            var item = activeBarks[i];
            var alpha = FadeAlpha(item.Bark);
            var w = Math.Clamp((int)MathF.Ceiling(measure.Measure(item.Bark.TextEn, 6.5f)) + 8, 26, 152);
            var h = 11;
            var bx = Math.Clamp((int)MathF.Round(item.AnchorVx - w * 0.5f), 4, Game1.VirtualWidth - w - 4);
            var by = Math.Clamp((int)MathF.Round(item.AnchorVy - h - 2), 4, Game1.VirtualHeight - h - 20);
            var border = BorderColor(item.Bark.Kind);

            sb.Draw(pixel, new Rectangle(bx - 1, by - 1, w + 2, h + 2), border * (0.85f * alpha));
            sb.Draw(pixel, new Rectangle(bx, by, w, h), Palette.Ink * (0.88f * alpha));
            // Tiny pointer pip toward NPC head
            var pipX = Math.Clamp((int)MathF.Round(item.AnchorVx) - 1, bx + 2, bx + w - 4);
            sb.Draw(pixel, new Rectangle(pipX, by + h, 2, 2), Palette.Ink * (0.88f * alpha));
        }
    }

    /// <summary>Draws crisp screen-space TTF bark text aligned to the backdrops painted in <see cref="DrawPixels"/>.</summary>
    public static void DrawText(
        in UiText text,
        NpcWorld npcWorld,
        IReadOnlyList<Npc> visibleNpcs,
        float camX,
        float camY,
        float playerX,
        float playerY)
    {
        var activeBarks = CollectBarks(npcWorld, visibleNpcs, camX, camY, playerX, playerY);
        for (var i = 0; i < activeBarks.Count; i++)
        {
            var item = activeBarks[i];
            var alpha = FadeAlpha(item.Bark);
            var w = Math.Clamp((int)MathF.Ceiling(text.Measure(item.Bark.TextEn, 6.5f)) + 8, 26, 152);
            var h = 11;
            var bx = Math.Clamp((int)MathF.Round(item.AnchorVx - w * 0.5f), 4, Game1.VirtualWidth - w - 4);
            var by = Math.Clamp((int)MathF.Round(item.AnchorVy - h - 2), 4, Game1.VirtualHeight - h - 20);
            var col = TextColor(item.Bark.Kind) * alpha;
            text.Draw(item.Bark.TextEn, bx + w * 0.5f, by + 1.5f, 6.5f, col, TextAlign.Center, shadow: true);
        }
    }

    private static List<BarkAnchor> CollectBarks(
        NpcWorld npcWorld,
        IReadOnlyList<Npc> visibleNpcs,
        float camX,
        float camY,
        float playerX,
        float playerY)
    {
        var list = new List<BarkAnchor>(4);
        for (var i = 0; i < visibleNpcs.Count; i++)
        {
            var npc = visibleNpcs[i];
            if (npc.IsDead || npcWorld.GetAgent(npc.Id) is not { } agent)
                continue;
            if (agent.Brain.ActiveBark is not { } bark || bark.Remaining <= 0f)
                continue;

            var vx = npc.X + Npc.BodyWidth * 0.5f - PixelSnap.SnapCamera(camX);
            var vy = npc.Y - 12f - PixelSnap.SnapCamera(camY);
            if (vx < -24f || vx > Game1.VirtualWidth + 24f || vy < -16f || vy > Game1.VirtualHeight + 16f)
                continue;

            var dx = npc.X - playerX;
            var dy = npc.Y - playerY;
            list.Add(new BarkAnchor(npc, bark, vx, vy, dx * dx + dy * dy));
        }

        if (list.Count > MaxVisibleBarks)
        {
            list.Sort((a, b) =>
            {
                var cmp = b.Bark.Kind.CompareTo(a.Bark.Kind);
                return cmp != 0 ? cmp : a.Dist2.CompareTo(b.Dist2);
            });
            list.RemoveRange(MaxVisibleBarks, list.Count - MaxVisibleBarks);
        }

        return list;
    }

    private static float FadeAlpha(NpcBark bark) =>
        bark.Remaining < 0.4f ? Math.Clamp(bark.Remaining / 0.4f, 0f, 1f) : 1f;

    private static Color BorderColor(BarkKind kind) => kind switch
    {
        BarkKind.Combat or BarkKind.Panic => Palette.Danger,
        BarkKind.Alert or BarkKind.Suspicious => Palette.Gold,
        BarkKind.Social => Palette.Sky,
        _ => Palette.Slate
    };

    private static Color TextColor(BarkKind kind) => kind switch
    {
        BarkKind.Combat or BarkKind.Panic => Palette.Cream,
        BarkKind.Alert or BarkKind.Suspicious => Palette.Gold,
        _ => Palette.Paper
    };

    private readonly record struct BarkAnchor(Npc Npc, NpcBark Bark, float AnchorVx, float AnchorVy, float Dist2);
}
