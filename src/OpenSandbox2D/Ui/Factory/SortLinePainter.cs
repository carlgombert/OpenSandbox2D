using OpenSandbox2D.Factory;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui.Casino;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static OpenSandbox2D.Ui.Factory.FactoryLayout;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>Pixel pass for the moving parts of the line: belt, items, hopper, diverter, chutes.</summary>
public sealed class SortLinePainter
{
    private const int CleatStep = 12;

    private readonly CasinoPainter _paint;
    private bool _backdropBuilt;

    public SortLinePainter(CasinoPainter paint)
    {
        _paint = paint;
    }

    public void Draw(
        SpriteBatch sb,
        FactoryShift shift,
        SortFx fx,
        float beltScroll,
        float flapPos,
        float time,
        bool running)
    {
        DrawBackdrop(sb);
        DrawClock(sb, shift.Progress);
        DrawCleats(sb, beltScroll);

        foreach (var item in shift.Items)
        {
            var cx = (int)MathF.Round(ItemCenterX(item.X, shift.BeltLength));
            DrawItem(sb, item.Def, item.Age, cx, ItemFloor);
        }

        DrawHopper(sb, time, running);
        var gate = shift.Gate;
        for (var b = 0; b < SortBins.Count; b++)
            DrawBinBack(sb, (SortBin)b, fx, gate == (SortBin)b, time);

        foreach (var drop in fx.Drops)
            DrawDrop(sb, drop);

        for (var b = 0; b < SortBins.Count; b++)
            DrawBinFront(sb, (SortBin)b, fx);

        DrawDiverter(sb, flapPos, gate);
        DrawControls(sb, flapPos);

        if (fx.MistakeFlash > 0f)
        {
            var c = Palette.Named("signalred") * (fx.MistakeFlash / 0.35f * 0.8f);
            _paint.Rect(sb, 0, 0, Game1.VirtualWidth, 3, c);
            _paint.Rect(sb, 0, Game1.VirtualHeight - 3, Game1.VirtualWidth, 3, c);
            _paint.Rect(sb, 0, 0, 3, Game1.VirtualHeight, c);
            _paint.Rect(sb, Game1.VirtualWidth - 3, 0, 3, Game1.VirtualHeight, c);
        }
    }

    private void DrawBackdrop(SpriteBatch sb)
    {
        var tex = _paint.Sprites.GetCanvas("factory_backdrop", FactoryBackdrop.W, FactoryBackdrop.H);
        if (!_backdropBuilt)
        {
            tex.SetData(FactoryBackdrop.Build());
            _backdropBuilt = true;
        }

        sb.Draw(tex, Vector2.Zero, Color.White);
    }

    /// <summary>Wall clock whose hand sweeps once per shift.</summary>
    private void DrawClock(SpriteBatch sb, float progress)
    {
        const int cx = 236;
        const int cy = 76;
        const int r = 9;
        var rim = Palette.Named("steeldark");
        var face = Palette.Named("bone");
        for (var y = -r; y <= r; y++)
        for (var x = -r; x <= r; x++)
        {
            var d = x * x + y * y;
            if (d <= r * r)
                _paint.Rect(sb, cx + x, cy + y, 1, 1, d >= (r - 1) * (r - 1) ? rim : face);
        }

        for (var i = 0; i < 12; i++)
        {
            var a = i / 12f * MathF.Tau;
            _paint.Rect(sb, cx + (int)MathF.Round(MathF.Sin(a) * 6), cy - (int)MathF.Round(MathF.Cos(a) * 6), 1, 1, Palette.Named("ash"));
        }

        var angle = progress * MathF.Tau;
        for (var s = 0; s <= 6; s++)
        {
            var px = cx + (int)MathF.Round(MathF.Sin(angle) * s);
            var py = cy - (int)MathF.Round(MathF.Cos(angle) * s);
            _paint.Rect(sb, px, py, 1, 1, Palette.Named("crimson"));
        }

        _paint.Rect(sb, cx, cy, 1, 1, Palette.Named("ink"));
    }

    private void DrawCleats(SpriteBatch sb, float scroll)
    {
        var offset = (int)(scroll % CleatStep);
        var cleat = Palette.Named("tire");
        var lip = Palette.Named("graphite");
        for (var x = BeltX0 + offset - CleatStep; x < BeltX1; x += CleatStep)
        {
            var x0 = Math.Max(BeltX0, x);
            var x1 = Math.Min(BeltX1, x + 2);
            if (x1 <= x0)
                continue;
            _paint.Rect(sb, x0, BeltTop + 1, x1 - x0, BeltSurfaceH - 2, cleat);
            if (x + 2 < BeltX1 && x + 2 >= BeltX0)
                _paint.Rect(sb, x + 2, BeltTop + 1, 1, BeltSurfaceH - 2, lip);
        }
    }

    public void DrawItem(SpriteBatch sb, SortItemDef def, float age, int cx, int floorY, float alpha = 1f)
    {
        var frame = def.Frames.Count > 1 ? def.Frames[(int)(age * 6f) % def.Frames.Count] : def.Frames[0];
        _paint.Rect(sb, cx - 9, floorY - 1, 18, 3, Palette.Black * (0.45f * alpha));
        var tex = _paint.Sprites.Get(frame);
        sb.Draw(tex, new Rectangle(cx - ItemSize / 2, floorY - ItemSize + 2, ItemSize, ItemSize), Color.White * alpha);
    }

    private void DrawHopper(SpriteBatch sb, float time, bool running)
    {
        var r = Hopper;
        var body = Palette.Named("steel");
        var dark = Palette.Named("steeldark");
        var shine = Palette.Named("steelight");
        var ink = Palette.Named("ink");

        // Funnel: wide at the top, narrowing to a chute that opens onto the belt.
        for (var y = 0; y < r.Height; y++)
        {
            var inset = Math.Min(6, y / 5);
            _paint.Rect(sb, r.X + inset, r.Y + y, r.Width - inset, 1, y % 9 == 0 ? dark : body);
            _paint.Rect(sb, r.X + inset, r.Y + y, 1, 1, ink);
        }

        _paint.Rect(sb, r.X, r.Y, r.Width, 2, shine);
        _paint.Rect(sb, r.X + 2, r.Y + 2, r.Width - 2, 3, Palette.Named("coal"));
        for (var x = r.X; x < r.Right; x++)
            _paint.Rect(sb, x, r.Y + 6, 1, 2, ((x / 3) % 2 == 0) ? Palette.Named("signalyellow") : Palette.Named("coal"));
        _paint.Rect(sb, r.Right - 1, r.Y, 1, r.Height, dark);

        // Status lamp blinks while the line runs.
        var lampOn = running && ((int)(time * 3f) % 2 == 0);
        _paint.Rect(sb, r.X + 10, r.Y + 14, 4, 4, ink);
        _paint.Rect(sb, r.X + 11, r.Y + 15, 2, 2, lampOn ? Palette.Named("signalgreen") : Palette.Named("pinedark"));
    }

    private void DrawBinBack(SpriteBatch sb, SortBin bin, SortFx fx, bool active, float time)
    {
        var r = BinRect(bin);
        var color = BinColor(bin);
        var dark = BinDark(bin);

        if (active)
        {
            var pulse = 0.55f + 0.45f * MathF.Sin(time * 8f);
            _paint.Outline(sb, new Rectangle(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4), Palette.Named("lamplight") * pulse);
        }

        // Sign plate (label is drawn in the text pass).
        _paint.Rect(sb, r.X, r.Y, r.Width, 11, dark);
        _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 9, color);
        _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 1, Palette.Named("ivory") * 0.35f);

        switch (bin)
        {
            case SortBin.Export:
            {
                var bump = (int)MathF.Round(fx.BinKick(bin) * 2f);
                _paint.Rect(sb, r.X + 4, r.Y + 16 - bump, 40, 4, Palette.Named("bark"));
                break;
            }
            case SortBin.Press:
                DrawPress(sb, r, fx);
                break;
            default:
            {
                var shake = fx.BinKick(bin) > 0f ? ((int)(time * 60f) % 2 == 0 ? 1 : -1) : 0;
                _paint.Rect(sb, r.X + 4 + shake, r.Y + 18, 40, 4, Palette.Named("soot"));
                // Junk poking out of the skip.
                _paint.Rect(sb, r.X + 9 + shake, r.Y + 14, 6, 5, Palette.Named("steel"));
                _paint.Rect(sb, r.X + 18 + shake, r.Y + 12, 3, 7, Palette.Named("rust"));
                _paint.Rect(sb, r.X + 25 + shake, r.Y + 15, 9, 4, Palette.Named("tire"));
                _paint.Rect(sb, r.X + 35 + shake, r.Y + 13, 4, 6, Palette.Named("steelight"));
                break;
            }
        }
    }

    private void DrawBinFront(SpriteBatch sb, SortBin bin, SortFx fx)
    {
        var r = BinRect(bin);
        switch (bin)
        {
            case SortBin.Export:
            {
                var bump = (int)MathF.Round(fx.BinKick(bin) * 2f);
                var y0 = r.Y + 19 - bump;
                var h = r.Bottom - y0;
                _paint.Rect(sb, r.X + 2, y0, 44, h, Palette.Named("woodmid"));
                for (var y = y0; y < r.Bottom; y += 7)
                {
                    _paint.Rect(sb, r.X + 2, y, 44, 1, Palette.Named("woodlight"));
                    _paint.Rect(sb, r.X + 2, Math.Min(r.Bottom - 1, y + 6), 44, 1, Palette.Named("bark"));
                }

                _paint.Rect(sb, r.X + 2, y0, 3, h, Palette.Named("bark"));
                _paint.Rect(sb, r.X + 43, y0, 3, h, Palette.Named("bark"));
                _paint.Outline(sb, new Rectangle(r.X + 2, y0, 44, h), Palette.Named("ink"));
                break;
            }
            case SortBin.Press:
                // Base plate in front of the squashed item.
                _paint.Rect(sb, r.X + 6, r.Bottom - 6, 36, 5, Palette.Named("steeldark"));
                _paint.Rect(sb, r.X + 6, r.Bottom - 6, 36, 1, Palette.Named("steel"));
                for (var x = r.X + 6; x < r.X + 42; x++)
                    _paint.Rect(sb, x, r.Bottom - 2, 1, 1, ((x / 2) % 2 == 0) ? Palette.Named("signalyellow") : Palette.Named("coal"));
                break;
            default:
            {
                var top = r.Y + 21;
                // Skip tapers towards the floor.
                for (var y = top; y < r.Bottom; y++)
                    _paint.Rect(sb, r.X + 2 + (y - top) / 6, y, 44 - (y - top) / 3, 1, y == top ? Palette.Named("ochre") : Palette.Named("rust"));

                _paint.Rect(sb, r.X + 8, top + 8, 32, 2, Palette.Named("sienna"));
                _paint.Rect(sb, r.X + 10, top + 16, 28, 2, Palette.Named("sienna"));
                break;
            }
        }
    }

    private void DrawPress(SpriteBatch sb, Rectangle r, SortFx fx)
    {
        var frame = Palette.Named("steel");
        var dark = Palette.Named("steeldark");
        var ink = Palette.Named("ink");

        _paint.Rect(sb, r.X + 3, r.Y + 11, 6, r.Height - 12, frame);
        _paint.Rect(sb, r.Right - 9, r.Y + 11, 6, r.Height - 12, frame);
        _paint.Rect(sb, r.X + 3, r.Y + 11, 1, r.Height - 12, Palette.Named("steelight"));
        _paint.Rect(sb, r.X + 3, r.Y + 11, r.Width - 6, 5, dark);
        _paint.Rect(sb, r.X + 3, r.Y + 11, r.Width - 6, 1, ink);

        // Ram: slams down when something lands, then eases back up.
        var kick = fx.BinKick(SortBin.Press);
        var drop = kick > 0f ? (int)MathF.Round(13f * MathF.Min(1f, kick * 1.6f)) : 0;
        _paint.Rect(sb, r.X + 22, r.Y + 16, 4, 4 + drop, Palette.Named("chrome"));
        var ramY = r.Y + 20 + drop;
        _paint.Rect(sb, r.X + 11, ramY, 26, 7, Palette.Named("steelight"));
        _paint.Rect(sb, r.X + 11, ramY + 6, 26, 1, ink);
        for (var x = r.X + 11; x < r.X + 37; x++)
            _paint.Rect(sb, x, ramY + 4, 1, 2, ((x / 2) % 2 == 0) ? Palette.Named("signalyellow") : Palette.Named("coal"));

        // Freshly squashed item under the ram.
        if (kick > 0f && fx.LastInto(SortBin.Press) is { } squashed)
        {
            var tex = _paint.Sprites.Get(squashed.Frames[0]);
            sb.Draw(tex, new Rectangle(r.X + 10, r.Bottom - 10, ItemSize, 5), Color.White);
        }
    }

    private void DrawDrop(SpriteBatch sb, SortFx.Drop drop)
    {
        var t = Math.Clamp(drop.T / SortFx.DropTime, 0f, 1f);
        var r = BinRect(drop.Bin);
        var fromX = drop.StartX;
        var fromY = (float)ItemFloor;
        var toX = r.Center.X;
        var toY = drop.Bin == SortBin.Press ? r.Bottom - 6f : r.Y + 26f;
        var x = fromX + (toX - fromX) * t;
        var y = fromY + (toY - fromY) * t - MathF.Sin(t * MathF.PI) * 6f;
        DrawItem(sb, drop.Def, drop.T, (int)MathF.Round(x), (int)MathF.Round(y));
    }

    private void DrawDiverter(SpriteBatch sb, float flapPos, SortBin gate)
    {
        var r = Diverter;
        _paint.Rect(sb, r.X, r.Y, r.Width, r.Height, Palette.Named("steeldark"));
        _paint.Rect(sb, r.X, r.Y, r.Width, 1, Palette.Named("steel"));
        _paint.Outline(sb, r, Palette.Named("ink"));

        // Gate lamps on the housing, one per chute.
        for (var i = 0; i < SortBins.Count; i++)
        {
            var lit = (int)gate == i;
            var ly = r.Y + 6 + i * 16;
            _paint.Rect(sb, r.Right - 7, ly, 5, 5, Palette.Named("ink"));
            _paint.Rect(sb, r.Right - 6, ly + 1, 3, 3, lit ? Palette.Named("lamplight") : Palette.Named("soot"));
        }

        // Flap: from the pivot towards the chosen chute, eased between positions.
        var lo = (SortBin)Math.Clamp((int)MathF.Floor(flapPos), 0, SortBins.Count - 1);
        var hi = (SortBin)Math.Clamp((int)MathF.Ceiling(flapPos), 0, SortBins.Count - 1);
        var f = flapPos - (int)lo;
        var a = FlapTip(lo);
        var b = FlapTip(hi);
        var tipX = a.X + (b.X - a.X) * f;
        var tipY = a.Y + (b.Y - a.Y) * f;
        const int steps = 22;
        for (var s = 0; s <= steps; s++)
        {
            var k = s / (float)steps;
            var px = (int)MathF.Round(Pivot.X + (tipX - Pivot.X) * k);
            var py = (int)MathF.Round(Pivot.Y + (tipY - Pivot.Y) * k);
            _paint.Rect(sb, px - 2, py - 2, 4, 4, Palette.Named("coal"));
        }

        for (var s = 0; s <= steps; s++)
        {
            var k = s / (float)steps;
            var px = (int)MathF.Round(Pivot.X + (tipX - Pivot.X) * k);
            var py = (int)MathF.Round(Pivot.Y + (tipY - Pivot.Y) * k);
            _paint.Rect(sb, px - 1, py - 1, 2, 2, Palette.Named("signalyellow"));
        }

        _paint.Rect(sb, Pivot.X - 3, Pivot.Y - 3, 6, 6, Palette.Named("ink"));
        _paint.Rect(sb, Pivot.X - 2, Pivot.Y - 2, 4, 4, Palette.Named("chrome"));
    }

    /// <summary>Control desk along the bottom with a three-position lever.</summary>
    private void DrawControls(SpriteBatch sb, float flapPos)
    {
        var panel = new Rectangle(170, ControlY + 2, 302, 28);
        _paint.Rect(sb, panel.X, panel.Y, panel.Width, panel.Height, Palette.Named("graphite"));
        _paint.Rect(sb, panel.X, panel.Y, panel.Width, 1, Palette.Named("gunsmoke"));
        _paint.Outline(sb, panel, Palette.Named("ink"));

        var slot = new Rectangle(panel.X + 10, panel.Y + 4, 4, 20);
        _paint.Rect(sb, slot.X, slot.Y, slot.Width, slot.Height, Palette.Named("coal"));
        for (var i = 0; i < SortBins.Count; i++)
            _paint.Rect(sb, slot.X - 3, slot.Y + 2 + i * 8, 2, 1, BinColor((SortBin)i));

        var knobY = slot.Y + (int)MathF.Round(flapPos * 8f);
        _paint.Rect(sb, slot.X - 1, knobY, 6, 5, Palette.Named("ink"));
        _paint.Rect(sb, slot.X, knobY + 1, 4, 3, Palette.Named("signalred"));
        _paint.Rect(sb, slot.X, knobY + 1, 4, 1, Palette.Named("coral"));
    }
}
