using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;
using OpenSandbox2D.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Casing a place (content/data/casing.json): guards' sight cones swept across the floor, note spots where you
/// stand still and look, and a suspicion meter that fills while you stare at things in front of them.
/// </summary>
public sealed partial class WorldScene
{
    private CasingRun? _casingRun;
    private float _casingCheck;
    private float _casingLastX = float.NaN;
    private float _casingLastY = float.NaN;
    private string? _casingNotice;
    private float _casingNoticeTimer;
    private bool _casingWasSeen;

    /// <summary>The casing job running on this map now (story decides), or null.</summary>
    public Func<CasingDef?>? CasingFor { get; set; }

    /// <summary>Has this note been taken (its flag set)?</summary>
    public Func<CasingNote, bool>? CasingNoteTaken { get; set; }

    /// <summary>A note was taken: set its flag.</summary>
    public Action<CasingNote>? CasingNoteDone { get; set; }

    /// <summary>Spotted staring: run the job's onCaught effects (security walks you out).</summary>
    public Action<CasingDef>? CasingCaught { get; set; }

    /// <summary>Every note taken: run onDone.</summary>
    public Action<CasingDef>? CasingFinished { get; set; }

    private bool Noted(CasingNote n) => CasingNoteTaken?.Invoke(n) ?? false;

    private (float X, float Y) CasingPlayerTile()
    {
        var ts = _map.TileSize;
        return ((_player.X + Player.BodyWidth / 2f) / ts, (_player.Y + Player.BodyHeight / 2f) / ts);
    }

    /// <summary>
    /// Where a sentry stands now (tiles). A sentry tied to an NPC follows them; if that NPC is dead or not on this
    /// map the sentry is not there at all (null).
    /// </summary>
    private (float X, float Y)? SentryAt(CasingSentry s)
    {
        if (s.Npc is not { } id)
            return (s.X + 0.5f, s.Y + 0.5f);
        if (_npcs.FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase)) is { IsDead: false } npc &&
            !IsHiddenByDefense(npc.Id))
            return ((npc.X + Npc.BodyWidth / 2f) / _map.TileSize, (npc.Y + Npc.BodyHeight / 2f) / _map.TileSize);
        return null;
    }

    private bool SolidTileLine(float x0, float y0, float x1, float y1)
    {
        var steps = (int)MathF.Ceiling(MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0)) * 3f);
        for (var i = 1; i < steps; i++)
        {
            var t = i / (float)steps;
            var tx = (int)(x0 + (x1 - x0) * t);
            var ty = (int)(y0 + (y1 - y0) * t);
            if (tx < 0 || ty < 0 || tx >= _map.Width || ty >= _map.Height)
                return true;
            if (_map.Collision[ty * _map.Width + tx] && _map.Tiles[ty * _map.Width + tx] != 7)
            {
                // walls block sight; furniture tiles that happen to be solid do too, which is fine
                return true;
            }

            if (_stacks is { } bank && bank.Solid(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
                return true;                                     // the rolling stacks are solid shelving
        }

        return false;
    }

    private void UpdateCasing(float dt)
    {
        _casingNoticeTimer = MathF.Max(0f, _casingNoticeTimer - dt);
        _casingCheck -= dt;
        if (_casingCheck <= 0f)
        {
            _casingCheck = 0.25f;
            var want = CasingFor?.Invoke();
            if (_casingRun is not null && (want is null || !ReferenceEquals(want, _casingRun.Def)))
                _casingRun = null;
            if (_casingRun is null && want is not null)
            {
                _casingRun = new CasingRun(want);
                CasingNotice(want.TitleEn + ": " + want.Text.Intro);
            }
        }

        if (_casingRun is not { } run || _cutscene is { Active: true })
            return;
        var (px, py) = CasingPlayerTile();
        var moved = !float.IsNaN(_casingLastX) && (MathF.Abs(px - _casingLastX) + MathF.Abs(py - _casingLastY)) > 0.01f;
        _casingLastX = px;
        _casingLastY = py;
        var noting = run.Noting;
        var ev = run.Update(dt, px, py, moved, SentryAt, Noted, (sx, sy, x, y) => !SolidTileLine(sx, sy, x, y));
        if (run.Seen && !_casingWasSeen)
            _sfx?.Play("keypad_beep", 0.25f, -0.6f);
        _casingWasSeen = run.Seen;
        switch (ev)
        {
            case CasingEvent.NoteBroken:
                CasingNotice(run.Def.Text.Broken);
                break;
            case CasingEvent.NoteTaken:
            case CasingEvent.Done:
                if (run.LastStarted is { } done)
                {
                    CasingNoteDone?.Invoke(done);
                    _sfx?.Play("paper_open", 0.7f);
                    _events.Publish(new HudToast(done.DoneEn.Length > 0 ? done.DoneEn : "Noted.", "ui_bag"));
                }

                if (ev == CasingEvent.Done)
                {
                    var def = run.Def;
                    _casingRun = null;
                    CasingFinished?.Invoke(def);
                }

                break;
            case CasingEvent.Caught:
                _sfx?.Play("keypad_error");
                CasingCaught?.Invoke(run.Def);
                break;
        }

        _ = noting;
    }

    /// <summary>
    /// A noise at (x, y) tiles while casing: nearby sentries turn to look; <paramref name="bump"/> raises suspicion
    /// at once (a yelp) and may get you caught.
    /// </summary>
    private void CasingNoise(float x, float y, float seconds, float radius, float bump = 0f)
    {
        if (_casingRun is not { } run)
            return;
        run.Glance(x, y, seconds, radius, SentryAt);
        if (bump > 0f && run.Bump(bump))
        {
            _sfx?.Play("keypad_error");
            CasingCaught?.Invoke(run.Def);
        }
    }

    private void CasingNotice(string text)
    {
        _casingNotice = text;
        _casingNoticeTimer = 3.2f;
    }

    /// <summary>E near an open note spot: start taking notes.</summary>
    private bool TryStartCasingNote()
    {
        if (_casingRun is not { } run)
            return false;
        var (px, py) = CasingPlayerTile();
        if (!run.TryStartNote(px, py, Noted))
            return false;
        _sfx?.Play("paper_open", 0.45f, 0.3f);
        return true;
    }

    private string? CasingPrompt()
    {
        if (_casingRun is not { Noting: null } run)
            return null;
        var (px, py) = CasingPlayerTile();
        return run.NoteInReach(px, py, Noted)?.LabelEn;
    }

    /// <summary>Sight cones on the floor (world space, under the actors) and a ring on each open note spot.</summary>
    private void DrawCasingCones(SpriteBatch sb)
    {
        if (_casingRun is not { } run || OverviewPass)
            return;
        var px = _sprites.WhitePixel;
        var ts = _map.TileSize;
        foreach (var s in run.Def.Sentries)
        {
            if (SentryAt(s) is not { } at)
                continue;
            var (sx, sy) = at;
            var a = run.AngleOf(s, sx, sy);
            var half = s.FovDeg * MathF.PI / 360f;
            var range = s.RangeTiles * ts;
            var cx = sx * ts;
            var cy = sy * ts;
            var col = run.Seen ? Palette.Named("signalred") : run.Glancing(s) ? Palette.Named("amber") : Palette.Named("lamplight");
            // fill the wedge row by row in 2-px bands, stopped by walls
            var minY = (int)(cy - range);
            var maxY = (int)(cy + range);
            for (var y = minY; y <= maxY; y += 2)
            {
                var spanL = int.MaxValue;
                var spanR = int.MinValue;
                for (var x = (int)(cx - range); x <= (int)(cx + range); x += 2)
                {
                    var dx = x - cx;
                    var dy = y - cy;
                    var d2 = dx * dx + dy * dy;
                    if (d2 > range * range)
                        continue;
                    var diff = MathF.Atan2(dy, dx) - a;
                    while (diff > MathF.PI) diff -= MathF.Tau;
                    while (diff < -MathF.PI) diff += MathF.Tau;
                    if (MathF.Abs(diff) > half)
                        continue;
                    if (SolidTileLine(sx, sy, x / (float)ts, y / (float)ts))
                    {
                        if (spanL <= spanR)
                            DrawSpan(sb, px, spanL, spanR, y, col, d2 / (range * range));
                        spanL = int.MaxValue;
                        spanR = int.MinValue;
                        continue;
                    }

                    spanL = Math.Min(spanL, x);
                    spanR = Math.Max(spanR, x);
                }

                if (spanL <= spanR)
                    DrawSpan(sb, px, spanL, spanR, y, col, 0.5f);
            }
        }

        // open note spots: a dashed ring that fills while you look
        var pulse = 0.5f + 0.5f * MathF.Sin(run.Clock * 4f);
        foreach (var n in run.Def.Notes)
        {
            if (Noted(n))
                continue;
            var ncx = (n.X + 0.5f) * ts;
            var ncy = (n.Y + 0.5f) * ts;
            // a note behind shut stacks can't be seen or reached: ring the foot of its aisle instead, where you crank
            if (_stacks is { } bank && bank.ShutAisleTo(n.X + 0.5f, n.Y + 0.5f) is { } slot)
            {
                ncx = bank.SlotCenterX(slot) * ts;
                ncy = (bank.Def.Bottom + 0.6f) * ts;
            }

            var r = 9f;
            var active = ReferenceEquals(run.Noting, n);
            var segs = 16;
            for (var k = 0; k < segs; k++)
            {
                var t = k / (float)segs;
                var on = active ? t <= run.NoteProgress01 : k % 2 == 0;
                if (!on && !active)
                    continue;
                var ang = t * MathF.Tau - MathF.PI / 2f;
                var x = PixelSnap.ToScreen(ncx + MathF.Cos(ang) * r, _camera.X);
                var y = PixelSnap.ToScreen(ncy + MathF.Sin(ang) * r * 0.6f, _camera.Y);
                var c = active ? (on ? Palette.Named("neongreen") : Palette.Named("ash") * 0.5f) : Palette.Named("signalyellow") * (0.45f + 0.45f * pulse);
                sb.Draw(px, new Rectangle(x, y, 2, 1), c);
            }
        }
    }

    private void DrawSpan(SpriteBatch sb, Texture2D px, int x0, int x1, int y, Color col, float far)
    {
        var sx = PixelSnap.ToScreen(x0, _camera.X);
        var sy = PixelSnap.ToScreen(y, _camera.Y);
        sb.Draw(px, new Rectangle(sx, sy, x1 - x0 + 2, 2), col * (0.16f - 0.06f * Math.Clamp(far, 0f, 1f)));
    }

    private HudState WithCasingHud(HudState state)
    {
        if (_casingRun is not { } run)
            return _casingNoticeTimer > 0f && _casingNotice is { } n0 ? state with { CasingNotice = n0 } : state;
        return state with
        {
            CasingActive = true,
            CasingTitleEn = run.Def.TitleEn,
            CasingSuspicion01 = run.Suspicion01,
            CasingSeen = run.Seen,
            CasingNotesDone = run.Def.Notes.Count(Noted),
            CasingNotesTotal = run.Def.Notes.Count,
            CasingNoteProgress01 = run.Noting is null ? -1f : run.NoteProgress01,
            CasingNotice = _casingNoticeTimer > 0f ? _casingNotice : null,
            CasingCounterEn = run.Def.Text.Counter,
            CasingProgressEn = run.Def.Text.Progress
        };
    }
}
