using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Debug;

/// <summary>
/// World-space AI diagnostic overlay toggled via console <c>npc debug on|off</c>.
/// Draws NPC paths, vision cones, threat LOS rays, claimed cover tiles, and POI slots.
/// </summary>
public sealed class NpcDebugDrawer
{
    public bool Enabled { get; set; }
    public string? InspectedNpcId { get; set; }

    public void Draw(
        SpriteBatch sb,
        Texture2D pixel,
        PixelFont font,
        NpcWorld npcWorld,
        TileMap map,
        IReadOnlyList<Npc> visibleNpcs,
        float camX,
        float camY,
        PoliceSystem? police = null)
    {
        if (!Enabled)
            return;

        var ts = map.TileSize;
        var nav = npcWorld.NavCache.GetOrBuild(map);

        // Draw shared police squad LKP crosshair if wanted on this map
        if (police is not null)
        {
            var st = police.GetState(0);
            if (st.IsWanted && string.Equals(st.LastKnownMapId, map.Id, StringComparison.OrdinalIgnoreCase))
            {
                var lx = PixelSnap.ToScreen(st.LastKnownX, camX);
                var ly = PixelSnap.ToScreen(st.LastKnownY, camY);
                var col = st.Phase == WantedPhase.Active ? Palette.Named("signalred") : Palette.Named("neonblue");
                sb.Draw(pixel, new Rectangle(lx - 6, ly, 13, 1), col * 0.9f);
                sb.Draw(pixel, new Rectangle(lx, ly - 6, 1, 13), col * 0.9f);
                font.Draw(sb, $"LKP {st.Stars}*", lx - 10, ly - 13, col, scale: 1);
            }
        }

        // Draw map POI stand tiles
        foreach (var poi in npcWorld.Pois.ForMap(map, nav))
        {
            var px = PixelSnap.ToScreen(poi.StandX * ts + ts * 0.5f, camX);
            var py = PixelSnap.ToScreen(poi.StandY * ts + ts * 0.5f, camY);
            if (px < -8 || px > Game1.VirtualWidth + 8 || py < -8 || py > Game1.VirtualHeight + 8)
                continue;
            sb.Draw(pixel, new Rectangle(px - 2, py - 2, 4, 4), Palette.Leaf * 0.65f);
        }

        for (var i = 0; i < visibleNpcs.Count; i++)
        {
            var npc = visibleNpcs[i];
            if (npc.IsDead || npcWorld.GetAgent(npc.Id) is not { } agent)
                continue;

            var brain = agent.Brain;
            var cx = npc.X + Npc.BodyWidth * 0.5f;
            var cy = npc.Y + Npc.BodyHeight * 0.5f;
            var scx = PixelSnap.ToScreen(cx, camX);
            var scy = PixelSnap.ToScreen(cy, camY);
            var focused = string.Equals(npc.Id, InspectedNpcId, StringComparison.OrdinalIgnoreCase);

            // Vision cone boundary rays (shortened unless focused so screen stays readable)
            var coneLen = focused ? agent.Perception.SightRange : 36f;
            var (fx, fy) = PerceptionSystem.FacingVector(npc.Facing);
            var baseAngle = MathF.Atan2(fy, fx);
            var halfFov = agent.Perception.SightFovDegrees * 0.5f * MathF.PI / 180f;
            var coneColor = brain.Alert switch
            {
                AlertState.Alerted => Palette.Danger * 0.6f,
                AlertState.Suspicious or AlertState.Searching => Palette.Gold * 0.6f,
                _ => Palette.Sky * 0.35f
            };
            DrawLine(sb, pixel, scx, scy,
                PixelSnap.ToScreen(cx + MathF.Cos(baseAngle - halfFov) * coneLen, camX),
                PixelSnap.ToScreen(cy + MathF.Sin(baseAngle - halfFov) * coneLen, camY),
                coneColor);
            DrawLine(sb, pixel, scx, scy,
                PixelSnap.ToScreen(cx + MathF.Cos(baseAngle + halfFov) * coneLen, camX),
                PixelSnap.ToScreen(cy + MathF.Sin(baseAngle + halfFov) * coneLen, camY),
                coneColor);

            // Active path polyline
            if (npc.Path.Count > 0 && npc.PathIndex < npc.Path.Count)
            {
                var pathCol = brain.ActiveGoal switch
                {
                    NpcGoalKind.Combat => Palette.Danger * 0.85f,
                    NpcGoalKind.Flee => Palette.Gold * 0.85f,
                    NpcGoalKind.SearchLkp or NpcGoalKind.Investigate => Palette.Rust * 0.85f,
                    _ => Palette.Sky * 0.75f
                };
                var prevX = scx;
                var prevY = scy;
                for (var p = npc.PathIndex; p < npc.Path.Count; p++)
                {
                    var (wx, wy) = nav.TileCenter(npc.Path[p].X, npc.Path[p].Y);
                    var nx = PixelSnap.ToScreen(wx, camX);
                    var ny = PixelSnap.ToScreen(wy, camY);
                    DrawLine(sb, pixel, prevX, prevY, nx, ny, pathCol);
                    sb.Draw(pixel, new Rectangle(nx - 1, ny - 1, 2, 2), pathCol);
                    prevX = nx;
                    prevY = ny;
                }
            }

            // Claimed tactical cover tile
            if (brain.ClaimedTile is { } ct)
            {
                var tx = PixelSnap.ToScreen(ct.X * ts + 2, camX);
                var ty = PixelSnap.ToScreen(ct.Y * ts + 2, camY);
                sb.Draw(pixel, new Rectangle(tx, ty, ts - 4, ts - 4), Palette.Teal * 0.45f);
            }

            // Primary threat LKP + LOS ray
            if (brain.PrimaryThreat is { } threat &&
                string.Equals(threat.LastSeenMapId, map.Id, StringComparison.OrdinalIgnoreCase))
            {
                var lkpX = PixelSnap.ToScreen(threat.LastSeenX, camX);
                var lkpY = PixelSnap.ToScreen(threat.LastSeenY, camY);
                var losCol = brain.LastLosClear ? Palette.Leaf * 0.85f : Palette.Danger * 0.7f;
                DrawLine(sb, pixel, scx, scy, lkpX, lkpY, losCol);
                sb.Draw(pixel, new Rectangle(lkpX - 2, lkpY - 2, 5, 5), Palette.Gold * 0.9f);
            }

            // Compact inline brain state tag
            if (scx >= -20 && scx <= Game1.VirtualWidth + 20 && scy >= -10 && scy <= Game1.VirtualHeight + 10)
            {
                var tag = $"{brain.ActiveGoal}({brain.Alert})";
                font.Draw(sb, tag, scx - tag.Length * 2, scy + 10, focused ? Palette.Gold : Palette.Paper, scale: 1);
            }
        }
    }

    private static void DrawLine(SpriteBatch sb, Texture2D pixel, int x0, int y0, int x1, int y1, Color color)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 1f)
            return;
        var angle = MathF.Atan2(dy, dx);
        sb.Draw(pixel, new Vector2(x0, y0), null, color, angle, Vector2.Zero, new Vector2(len, 1f), SpriteEffects.None, 0f);
    }
}
