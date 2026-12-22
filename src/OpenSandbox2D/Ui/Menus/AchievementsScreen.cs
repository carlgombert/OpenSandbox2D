using OpenSandbox2D.Achievements;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>
/// Mouse-first achievements browser: filter tabs (All / Unlocked / Locked), scrollable list with
/// icons, descriptions, progress bars and unlock dates. Reachable from the pause and title menus.
/// </summary>
public sealed class AchievementsScreen : IMenuScreen
{
    private enum Filter
    {
        All,
        Unlocked,
        Locked
    }

    private const int W = 360;
    private const int H = 224;
    private const int RowH = 26;
    private const int VisibleRows = 6;

    private readonly FrontEnd _fe;
    private readonly Rectangle _win = MenuArt.Centered(W, H);
    private readonly Rectangle _list;
    private readonly Rectangle _scrollTrack;
    private readonly Rectangle _backRect;
    private readonly Rectangle[] _tabRects;

    private Filter _filter = Filter.All;
    private int _scroll;
    private int _hoverRow = -1;
    private int _hoverTab = -1;
    private bool _hoverClose;
    private bool _hoverBack;
    private bool _draggingScroll;

    public AchievementsScreen(FrontEnd fe)
    {
        _fe = fe;
        _list = new Rectangle(_win.X + 10, _win.Y + 41, W - 20, RowH * VisibleRows);
        _scrollTrack = new Rectangle(_list.Right - 7, _list.Y + 2, 5, _list.Height - 4);
        _backRect = new Rectangle(_win.Right - 74, _win.Bottom - 23, 64, 16);
        var tabY = _win.Y + 21;
        _tabRects = new[]
        {
            new Rectangle(_win.X + 10, tabY, 64, 16),
            new Rectangle(_win.X + 78, tabY, 78, 16),
            new Rectangle(_win.X + 160, tabY, 70, 16)
        };
    }

    public bool Dims => true;

    private Rectangle OverallBar => new(_win.Right - 104, _win.Y + 25, 94, 7);

    private IReadOnlyList<AchievementRow> Filtered(IReadOnlyList<AchievementRow> all) => _filter switch
    {
        Filter.Unlocked => all.Where(r => r.Unlocked).ToList(),
        Filter.Locked => all.Where(r => !r.Unlocked).ToList(),
        _ => all
    };

    private Rectangle RowRect(int visibleIndex, bool hasScrollbar)
    {
        var rightPad = hasScrollbar ? 11 : 4;
        return new Rectangle(_list.X + 3, _list.Y + 1 + visibleIndex * RowH, _list.Width - 3 - rightPad, RowH - 2);
    }

    public void Update(in UiInput ui, FrontEnd fe)
    {
        var closeRect = MenuArt.CloseRect(_win);
        _hoverClose = ui.Over(closeRect);
        _hoverBack = ui.Over(_backRect);

        if (ui.Cancel || ui.Clicked(closeRect) || ui.Clicked(_backRect))
        {
            fe.Pop();
            return;
        }

        var all = fe.Host.AchievementRows;
        var rows = Filtered(all);
        var maxScroll = Math.Max(0, rows.Count - VisibleRows);
        _scroll = Math.Clamp(_scroll, 0, maxScroll);

        // Filter tabs (mouse hover/click + Left/Right keys).
        _hoverTab = -1;
        for (var i = 0; i < _tabRects.Length; i++)
        {
            if (ui.Over(_tabRects[i]))
            {
                _hoverTab = i;
                if (ui.Click)
                {
                    SetFilter((Filter)i);
                    rows = Filtered(all);
                    maxScroll = Math.Max(0, rows.Count - VisibleRows);
                }
            }
        }

        if (ui.NavX != 0)
        {
            var next = ((int)_filter + ui.NavX + 3) % 3;
            SetFilter((Filter)next);
            rows = Filtered(all);
            maxScroll = Math.Max(0, rows.Count - VisibleRows);
        }

        // Scroll via mouse wheel, clickable scrollbar track, or Up/Down keys.
        if (maxScroll > 0)
        {
            if (ui.Wheel != 0 && ui.Over(_list))
                _scroll = Math.Clamp(_scroll - Math.Sign(ui.Wheel), 0, maxScroll);

            if (ui.NavY != 0)
            {
                var before = _scroll;
                _scroll = Math.Clamp(_scroll + ui.NavY, 0, maxScroll);
                if (_scroll != before)
                    fe.Sfx?.Play(WorldSfx.UiMove, 0.5f);
            }

            if (ui.Clicked(_scrollTrack))
            {
                var t = Math.Clamp((ui.Y - _scrollTrack.Y) / Math.Max(1f, _scrollTrack.Height), 0f, 1f);
                _scroll = Math.Clamp((int)MathF.Round(t * maxScroll), 0, maxScroll);
                _draggingScroll = true;
            }
            else if (!ui.Click)
            {
                _draggingScroll = false;
            }
        }
        else
        {
            _draggingScroll = false;
        }

        // Hover hit-testing over visible rows.
        _hoverRow = -1;
        if (!_draggingScroll)
        {
            var hasBar = maxScroll > 0;
            var count = Math.Min(VisibleRows, rows.Count - _scroll);
            for (var i = 0; i < count; i++)
            {
                if (ui.Over(RowRect(i, hasBar)))
                {
                    _hoverRow = _scroll + i;
                    break;
                }
            }
        }
    }

    private void SetFilter(Filter filter)
    {
        if (_filter == filter)
            return;
        _filter = filter;
        _scroll = 0;
        _fe.Sfx?.Play(WorldSfx.UiClick, 0.7f);
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        var all = _fe.Host.AchievementRows;
        var unlockedTotal = all.Count(r => r.Unlocked);
        var rows = Filtered(all);
        var maxScroll = Math.Max(0, rows.Count - VisibleRows);
        _scroll = Math.Clamp(_scroll, 0, maxScroll);
        var hasBar = maxScroll > 0;

        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), _hoverClose);

        // Filter tabs.
        for (var i = 0; i < _tabRects.Length; i++)
        {
            var active = (int)_filter == i;
            var hovered = _hoverTab == i;
            DrawFilterTab(sb, p, _tabRects[i], active, hovered);
        }

        // Overall progress bar.
        var bar = OverallBar;
        p.Rect(sb, bar, Palette.Named("void"));
        p.Outline(sb, bar, Palette.Named("coal"));
        var overallFrac = all.Count > 0 ? unlockedTotal / (float)all.Count : 0f;
        var fillW = (int)MathF.Round((bar.Width - 2) * overallFrac);
        if (fillW > 0)
        {
            p.Rect(sb, bar.X + 1, bar.Y + 1, fillW, bar.Height - 2, Palette.Named("gold"));
            p.Rect(sb, bar.X + 1, bar.Y + 1, fillW, 1, Palette.Named("lamplight"));
        }

        // Scrollable list recess.
        p.Rect(sb, _list, Palette.Named("soot"));
        p.Rect(sb, _list.X, _list.Y, _list.Width, 1, Palette.Named("coal"));
        p.Rect(sb, _list.X, _list.Y, 1, _list.Height, Palette.Named("coal"));
        p.Rect(sb, _list.X + 1, _list.Bottom - 1, _list.Width - 1, 1, Palette.Named("gunmetal"));
        p.Rect(sb, _list.Right - 1, _list.Y + 1, 1, _list.Height - 1, Palette.Named("gunmetal"));

        var count = Math.Min(VisibleRows, rows.Count - _scroll);
        for (var i = 0; i < count; i++)
        {
            var index = _scroll + i;
            var row = rows[index];
            var r = RowRect(i, hasBar);
            var hovered = index == _hoverRow;

            var bg = row.Unlocked
                ? (hovered ? Palette.Named("night") : Palette.Named("ink"))
                : (hovered ? Palette.Named("graphite") : Palette.Named("soot"));
            p.Rect(sb, r, bg);
            if (hovered)
                p.Outline(sb, r, row.Unlocked ? Palette.Named("gold") : Palette.Named("gunsmoke"));
            else
                p.Rect(sb, r.X, r.Bottom - 1, r.Width, 1, Palette.Named("coal"));

            if (row.Unlocked)
                p.Rect(sb, r.X, r.Y, 2, r.Height, Palette.Named("gold"));

            // Icon slot.
            var iconBox = new Rectangle(r.X + 5, r.Y + 3, 18, 18);
            p.SlotBox(sb, iconBox, row.Unlocked ? SlotLook.Selected : SlotLook.Disabled);
            p.Icon(sb, row.Def.Icon, iconBox, row.Unlocked ? 1f : 0.28f);

            // Per-row progress bar for locked multi-step achievements.
            if (row.ShowsProgress)
            {
                var pb = new Rectangle(r.Right - 60, r.Y + 14, 54, 5);
                p.Rect(sb, pb, Palette.Named("void"));
                var fw = (int)MathF.Round((pb.Width - 2) * row.Fraction);
                if (fw > 0)
                {
                    p.Rect(sb, pb.X + 1, pb.Y + 1, fw, 3, Palette.Named("gold"));
                    p.Rect(sb, pb.X + 1, pb.Y + 1, fw, 1, Palette.Named("lamplight"));
                }
            }
        }

        if (hasBar)
        {
            var start = maxScroll > 0 ? _scroll / (float)maxScroll : 0f;
            var size = VisibleRows / (float)rows.Count;
            p.Scrollbar(sb, _scrollTrack, start, size);
        }

        // Back button.
        p.Button(sb, _backRect, true, _hoverBack);
        if (_hoverBack)
            MenuArt.FocusTicks(sb, p, _backRect);
    }

    public void DrawText(in UiText t)
    {
        var all = _fe.Host.AchievementRows;
        var unlockedTotal = all.Count(r => r.Unlocked);
        var lockedTotal = all.Count - unlockedTotal;
        var rows = Filtered(all);
        var maxScroll = Math.Max(0, rows.Count - VisibleRows);
        var hasBar = maxScroll > 0;

        // Header title & summary counter.
        t.Draw("Achievements", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        t.Draw($"{unlockedTotal} / {all.Count}", MenuArt.CloseRect(_win).X - 6, _win.Y + 5f, HudLayout.Body,
            Palette.Named("lamplight"), TextAlign.Right);

        // Filter tab labels.
        var tabLabels = new[]
        {
            $"All ({all.Count})",
            $"Unlocked ({unlockedTotal})",
            $"Locked ({lockedTotal})"
        };
        for (var i = 0; i < _tabRects.Length; i++)
        {
            var r = _tabRects[i];
            var active = (int)_filter == i;
            var hovered = _hoverTab == i;
            var c = active ? Palette.Named("ivory") : hovered ? Palette.Named("cream") : Palette.Named("silver");
            t.Draw(tabLabels[i], r.X + r.Width / 2f, r.Y + (r.Height - HudLayout.Small) / 2f - 0.5f,
                HudLayout.Small, c, TextAlign.Center);
        }

        // List rows or empty message.
        if (rows.Count == 0)
        {
            var emptyMsg = all.Count == 0
                ? "No achievements loaded."
                : _filter == Filter.Unlocked
                    ? "No achievements unlocked yet."
                    : "All achievements unlocked.";
            t.Draw(emptyMsg, _list.Center.X, _list.Center.Y - 4f, HudLayout.Body, Palette.Named("fog"), TextAlign.Center);
        }
        else
        {
            var count = Math.Min(VisibleRows, rows.Count - _scroll);
            for (var i = 0; i < count; i++)
            {
                var index = _scroll + i;
                var row = rows[index];
                var r = RowRect(i, hasBar);
                var hovered = index == _hoverRow;

                var titleColor = row.Unlocked
                    ? Palette.Named("lamplight")
                    : hovered ? Palette.Named("paper") : Palette.Named("silver");
                var descColor = row.Unlocked ? Palette.Named("tan") : Palette.Named("fog");

                t.Draw(row.Def.Title, r.X + 27, r.Y + 3f, HudLayout.Body, titleColor);
                t.Draw(row.Def.Description, r.X + 27, r.Y + 13.5f, HudLayout.Small, descColor);

                var rightX = r.Right - 6;
                if (row.Unlocked)
                {
                    t.Draw("Unlocked", rightX, r.Y + 3.5f, HudLayout.Small, Palette.Named("signalgreen"), TextAlign.Right);
                    if (row.UnlockedAtUtc is { Year: > 1970 } at)
                    {
                        var stamp = at.ToLocalTime().ToString("MMM d");
                        t.Draw(stamp, rightX, r.Y + 13.5f, HudLayout.Tiny, Palette.Named("tan"), TextAlign.Right);
                    }
                }
                else if (row.ShowsProgress)
                {
                    t.Draw($"{row.Current:N0} / {row.Target:N0}", rightX, r.Y + 3.5f, HudLayout.Small,
                        Palette.Named("cream"), TextAlign.Right);
                }
                else
                {
                    t.Draw("Locked", rightX, r.Y + 8.5f, HudLayout.Small, Palette.Named("pebble"), TextAlign.Right);
                }
            }
        }

        // Footer hint + Back button.
        t.Draw("Saved across all save slots", _win.X + 12, _win.Bottom - 18f, HudLayout.Small, Palette.Named("tan"));
        t.Draw("Back", _backRect.X + _backRect.Width / 2f, _backRect.Y + (_backRect.Height - HudLayout.Body) / 2f - 0.5f,
            HudLayout.Body, _hoverBack ? Palette.Named("ivory") : Palette.Named("cream"), TextAlign.Center);
    }

    private static void DrawFilterTab(SpriteBatch sb, UiPainter p, Rectangle r, bool active, bool hovered)
    {
        if (active)
        {
            p.Button(sb, r, enabled: true, hovered: hovered);
            p.Outline(sb, r, Palette.Named("lamplight"));
            return;
        }

        var fill = hovered ? Palette.Named("graphite") : Palette.Named("soot");
        var frame = hovered ? Palette.Named("gunsmoke") : Palette.Named("gunmetal");
        p.Rect(sb, r, fill);
        p.Outline(sb, r, frame);
    }
}
