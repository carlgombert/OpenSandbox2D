using OpenSandbox2D.Audio;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

public enum JournalVerb
{
    None,
    Track,
    ShowOnMap,

    /// <summary>Free play: reset the mission and play it (again).</summary>
    Replay
}

public readonly record struct JournalAction(JournalVerb Verb, string MissionId = "");

/// <summary>
/// Journal tab: started missions on the left (current, then finished), the picked one on the right
/// with its summary, the steps so far, and buttons to track it or see it on the map. In free play, missions
/// that can be replayed are listed too, with a Play / Replay button.
/// </summary>
public sealed class JournalScreen
{
    private static readonly Rectangle Window = MenuTabs.Window;
    private static readonly Rectangle List = new(48, 47, 138, 188);
    private static readonly Rectangle Detail = new(192, 47, 240, 188);
    private static readonly Rectangle TrackButton = new(198, 213, 66, 16);
    private static readonly Rectangle MapButton = new(268, 213, 80, 16);
    private const int RowH = 17;
    private const int SectionH = 11;

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private readonly ISfxSink? _sfx;
    private string? _selected;
    private string? _hover;
    private bool _hoverTrack, _hoverMap, _hoverReplay;
    private int _scroll;

    public JournalScreen(UiPainter paint, UiText measure, ISfxSink? sfx)
    {
        _paint = paint;
        _measure = measure;
        _sfx = sfx;
    }

    /// <summary>Open on this mission (the tracked one when the menu opens).</summary>
    public void Select(string? missionId)
    {
        _selected = missionId;
        _scroll = 0;
    }

    private JournalEntry? Selected(MenuContext ctx) =>
        ctx.Journal.FirstOrDefault(e => e.Id == _selected) ?? ctx.Journal.FirstOrDefault();

    private static bool HasMarker(MenuContext ctx, string missionId) => ctx.Objectives.Any(o => o.MissionId == missionId);

    // ------------------------------------------------------------------ layout

    private readonly record struct Row(Rectangle Rect, JournalEntry? Entry, string? Section);

    private List<Row> Rows(MenuContext ctx)
    {
        var rows = new List<Row>();
        var y = List.Y + 3 - _scroll * RowH;
        void Section(string label)
        {
            rows.Add(new Row(new Rectangle(List.X + 3, y, List.Width - 6, SectionH), null, label));
            y += SectionH;
        }

        var any = false;
        void Group(JournalStatus status, string label)
        {
            var entries = ctx.Journal.Where(e => e.Status == status).ToList();
            if (entries.Count == 0)
                return;
            y += any ? 4 : 0;
            any = true;
            Section($"{label}  {entries.Count}");
            foreach (var e in entries)
            {
                rows.Add(new Row(new Rectangle(List.X + 3, y, List.Width - 6, RowH - 1), e, null));
                y += RowH;
            }
        }

        Group(JournalStatus.Active, "CURRENT");
        Group(JournalStatus.Available, "TO PLAY");
        Group(JournalStatus.Done, "FINISHED");
        return rows;
    }

    private static bool Visible(Rectangle r) => r.Y >= List.Y + 2 && r.Bottom <= List.Bottom - 2;

    // ------------------------------------------------------------------ input

    public JournalAction Update(UiInput ui, MenuContext ctx)
    {
        _hover = null;
        var current = Selected(ctx);
        _selected = current?.Id;

        foreach (var row in Rows(ctx))
        {
            if (row.Entry is { } e && Visible(row.Rect) && ui.Over(row.Rect))
            {
                _hover = e.Id;
                if (ui.Click && _selected != e.Id)
                {
                    _selected = e.Id;
                    _sfx?.Play(WorldSfx.UiMove);
                }
            }
        }

        if (ui.Wheel != 0 && ui.Over(List))
            _scroll = Math.Clamp(_scroll + Math.Sign(ui.Wheel), 0, Math.Max(0, ctx.Journal.Count - 8));

        if (ui.NavY != 0 && ctx.Journal.Count > 0)
        {
            var i = Math.Max(0, ctx.Journal.ToList().FindIndex(e => e.Id == _selected));
            i = Math.Clamp(i + ui.NavY, 0, ctx.Journal.Count - 1);
            _selected = ctx.Journal[i].Id;
            _scroll = Math.Clamp(_scroll, Math.Max(0, i - 7), i);
            _sfx?.Play(WorldSfx.UiMove);
        }

        current = Selected(ctx);
        var canTrack = current is { Status: JournalStatus.Active, Tracked: false };
        var canMap = current is not null && HasMarker(ctx, current.Id);
        var canReplay = current is { CanReplay: true };
        _hoverTrack = canTrack && ui.Over(TrackButton);
        _hoverMap = canMap && ui.Over(MapButton);
        _hoverReplay = canReplay && ui.Over(TrackButton);

        if (current is not null && ui.Click && _hoverReplay)
        {
            _sfx?.Play(WorldSfx.UiClick);
            return new JournalAction(JournalVerb.Replay, current.Id);
        }

        if (current is not null && ((ui.Click && _hoverTrack) || (ui.Confirm && canTrack)))
        {
            _sfx?.Play(WorldSfx.UiClick);
            return new JournalAction(JournalVerb.Track, current.Id);
        }

        if (current is not null && ui.Click && _hoverMap)
        {
            _sfx?.Play(WorldSfx.UiClick);
            return new JournalAction(JournalVerb.ShowOnMap, current.Id);
        }

        return default;
    }

    // ------------------------------------------------------------------ drawing

    private static Color GroupColor(MissionGroup g) => Palette.Named(g switch
    {
        MissionGroup.Intro => "brass",
        MissionGroup.Main => "crimson",
        MissionGroup.Job => "olive",
        MissionGroup.Business => "mustard",
        _ => "slateblue"
    });

    private static string GroupLabel(MissionGroup g) => g switch
    {
        MissionGroup.Intro => "ARRIVAL",
        MissionGroup.Main => "MAIN",
        MissionGroup.Job => "JOB",
        MissionGroup.Business => "YOUR BUSINESS",
        _ => "ERRAND"
    };

    public void DrawPixels(SpriteBatch sb, MenuContext ctx)
    {
        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.5f);
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);

        Recess(sb, List);
        Recess(sb, Detail);

        var current = Selected(ctx);
        foreach (var row in Rows(ctx))
        {
            if (!Visible(row.Rect))
                continue;
            if (row.Section is not null)
            {
                _paint.Rect(sb, row.Rect.X + 2, row.Rect.Bottom - 2, row.Rect.Width - 4, 1, Palette.Named("gunmetal") * 0.6f);
                continue;
            }

            var e = row.Entry!;
            var picked = e.Id == current?.Id;
            if (picked || e.Id == _hover)
                _paint.SlotBox(sb, row.Rect, picked ? SlotLook.Selected : SlotLook.Hover);
            var dot = new Rectangle(row.Rect.X + 4, row.Rect.Y + 6, 4, 4);
            var c = e.Status == JournalStatus.Active ? GroupColor(e.Mission.Group) : Palette.Named("gunmetal");
            _paint.Rect(sb, dot.X + 1, dot.Y, 2, 4, c);
            _paint.Rect(sb, dot.X, dot.Y + 1, 4, 2, c);
            if (e.Tracked)
                Pin(sb, row.Rect.Right - 9, row.Rect.Y + 3);
        }

        if (ctx.Journal.Count > 9)
        {
            var track = new Rectangle(List.Right - 4, List.Y + 3, 2, List.Height - 6);
            _paint.Scrollbar(sb, track, _scroll / (float)ctx.Journal.Count, Math.Min(1f, 9f / ctx.Journal.Count));
        }

        if (current is null)
            return;

        var tag = TagRect(current);
        _paint.Tab(sb, tag, GroupColor(current.Mission.Group) * 0.8f, GroupColor(current.Mission.Group), Palette.Named("soot"));
        var y = SummaryBottom(current) + 3;
        _paint.Divider(sb, Detail.X + 6, y, Detail.Width - 12);
        y += 13;
        foreach (var o in current.Objectives)
        {
            var box = new Rectangle(Detail.X + 7, y + 1, 7, 7);
            _paint.Rect(sb, box, Palette.Named("soot"));
            _paint.Outline(sb, box, o.Done ? Palette.Named("gunmetal") : Palette.Gold);
            if (o.Done)
            {
                // tick
                var g = Palette.Named("sage");
                _paint.Rect(sb, box.X + 1, box.Y + 3, 1, 2, g);
                _paint.Rect(sb, box.X + 2, box.Y + 4, 1, 2, g);
                _paint.Rect(sb, box.X + 3, box.Y + 3, 1, 2, g);
                _paint.Rect(sb, box.X + 4, box.Y + 2, 1, 2, g);
                _paint.Rect(sb, box.X + 5, box.Y + 1, 1, 2, g);
            }

            y += ObjectiveHeight(o);
        }

        if (current.Status == JournalStatus.Active)
        {
            _paint.Button(sb, TrackButton, !current.Tracked, _hoverTrack);
            _paint.Button(sb, MapButton, HasMarker(ctx, current.Id), _hoverMap);
        }
        else if (current.CanReplay)
            _paint.Button(sb, TrackButton, true, _hoverReplay);
    }

    private void Recess(SpriteBatch sb, Rectangle r)
    {
        _paint.Rect(sb, r, Palette.Named("soot"));
        _paint.Outline(sb, r, Palette.Named("coal"));
        _paint.Rect(sb, r.X + 1, r.Bottom - 1, r.Width - 1, 1, Palette.Named("gunmetal"));
    }

    /// <summary>Little map pin: "this is the one the HUD follows".</summary>
    private void Pin(SpriteBatch sb, int x, int y)
    {
        _paint.Rect(sb, x + 1, y, 3, 1, Palette.Named("crimson"));
        _paint.Rect(sb, x, y + 1, 5, 3, Palette.Named("crimson"));
        _paint.Rect(sb, x + 1, y + 1, 1, 1, Palette.Named("pink"));
        _paint.Rect(sb, x + 1, y + 4, 3, 1, Palette.Named("maroon"));
        _paint.Rect(sb, x + 2, y + 5, 1, 3, Palette.Named("tan"));
    }

    private Rectangle TagRect(JournalEntry e)
    {
        var w = (int)_measure.Measure(GroupLabel(e.Mission.Group), HudLayout.Tiny) + 8;
        return new Rectangle(Detail.X + 7, Detail.Y + 19, w, 8);
    }

    private List<string> SummaryLines(JournalEntry e) =>
        string.IsNullOrWhiteSpace(e.Mission.SummaryEn)
            ? new List<string>()
            : _measure.Wrap(e.Mission.SummaryEn, HudLayout.Body, Detail.Width - 16);

    private int SummaryBottom(JournalEntry e) => Detail.Y + 32 + (int)MathF.Ceiling(SummaryLines(e).Count * 9f);

    private List<string> ObjectiveLines(JournalObjective o) => _measure.Wrap(o.TextEn, HudLayout.Small, Detail.Width - 28);

    private List<string> HintLines(JournalObjective o) =>
        !o.Done && o.HintEn is { Length: > 0 } h ? _measure.Wrap(h, HudLayout.Small, Detail.Width - 28) : new List<string>();

    private int ObjectiveHeight(JournalObjective o) =>
        (int)MathF.Ceiling(ObjectiveLines(o).Count * 7.5f + HintLines(o).Count * 7.5f) + 5;

    public void DrawText(in UiText t, MenuContext ctx)
    {
        var header = new Rectangle(Window.X + 3, Window.Y + 3, Window.Width - 6, 13);
        t.Draw("Journal", header.X + 14, header.Y + 2.5f, 8f, Palette.Gold);
        t.Draw(GameModes.LabelEn(ctx.Mode), header.Right - 6, header.Y + 3f, HudLayout.Small, Palette.Named("tan"), TextAlign.Right);

        if (ctx.Journal.Count == 0)
        {
            DrawEmpty(t, ctx);
            return;
        }

        var tan = Palette.Named("tan");
        var current = Selected(ctx);
        foreach (var row in Rows(ctx))
        {
            if (!Visible(row.Rect))
                continue;
            if (row.Section is { } label)
            {
                t.Draw(label, row.Rect.X + 2, row.Rect.Y + 1.5f, HudLayout.Tiny, tan);
                continue;
            }

            var e = row.Entry!;
            var color = e.Status == JournalStatus.Done ? Palette.Named("fog") : e.Id == current?.Id ? Palette.Gold : Palette.Paper;
            var title = Fit(t, e.Mission.TitleEn, HudLayout.Body, row.Rect.Width - (e.Tracked ? 26 : 16));
            t.Draw(title, row.Rect.X + 11, row.Rect.Y + 4f, HudLayout.Body, color);
        }

        if (current is null)
            return;

        var x = Detail.X + 7;
        t.Draw(current.Mission.TitleEn, x, Detail.Y + 5, HudLayout.Title, Palette.Gold);
        var tag = TagRect(current);
        t.Draw(GroupLabel(current.Mission.Group), tag.X + 4, tag.Y + 1.3f, HudLayout.Tiny, Palette.Paper, shadow: false);
        var from = current.Mission.Giver is { } giver ? $"from {ctx.NpcName(giver)}" : "";
        var status = current.Status switch
        {
            JournalStatus.Done => "Finished",
            JournalStatus.Available => "Not started",
            _ => current.Tracked ? "Tracked" : ""
        };
        t.Draw(from, tag.Right + 5, tag.Y + 0.5f, HudLayout.Small, tan);
        t.Draw(status, Detail.Right - 7, tag.Y + 0.5f, HudLayout.Small, current.Tracked ? Palette.Named("pink") : Palette.Named("sage"), TextAlign.Right);

        var y = Detail.Y + 32f;
        foreach (var line in SummaryLines(current))
        {
            t.Draw(line, x, y, HudLayout.Body, Palette.Named("linen"));
            y += 9f;
        }

        y = SummaryBottom(current) + 6;
        t.Draw(current.Status switch
        {
            JournalStatus.Done => "WHAT HAPPENED",
            JournalStatus.Available => "FIRST STEP",
            _ => "STEPS"
        }, x, y, HudLayout.Tiny, tan);
        y += 10;
        foreach (var o in current.Objectives)
        {
            var oy = y;
            foreach (var line in ObjectiveLines(o))
            {
                t.Draw(line, x + 12, oy, HudLayout.Small, o.Done ? Palette.Named("fog") : Palette.Paper);
                oy += 7.5f;
            }

            foreach (var line in HintLines(o))
            {
                t.Draw(line, x + 12, oy, HudLayout.Small, Palette.Named("sage"));
                oy += 7.5f;
            }

            y += ObjectiveHeight(o);
        }

        if (current.Status == JournalStatus.Active && ctx.WhereEn.TryGetValue(current.Id, out var where))
        {
            y += 4;
            t.Draw("WHERE", x, y, HudLayout.Tiny, tan);
            t.Draw(where, x + 12, y + 9f, HudLayout.Small, Palette.Named("sage"));
        }

        if (current.Status == JournalStatus.Active)
        {
            var dim = Palette.Named("fog");
            t.Draw(current.Tracked ? "Tracking" : "Track", TrackButton.Center.X, TrackButton.Y + 4.5f, HudLayout.Body,
                current.Tracked ? dim : Palette.Paper, TextAlign.Center);
            t.Draw("Show on map", MapButton.Center.X, MapButton.Y + 4.5f, HudLayout.Body,
                HasMarker(ctx, current.Id) ? Palette.Paper : dim, TextAlign.Center);
        }
        else if (current.CanReplay)
        {
            t.Draw(current.Status == JournalStatus.Done ? "Replay" : "Play", TrackButton.Center.X, TrackButton.Y + 4.5f,
                HudLayout.Body, Palette.Paper, TextAlign.Center);
        }
    }

    private void DrawEmpty(in UiText t, MenuContext ctx)
    {
        var (title, body) = ctx.Mode != GameMode.FreePlay
            ? ("Nothing yet", "Nobody has asked you for anything yet.")
            : ctx.LanActive
                ? ("LAN co-op", "Missions are off while a LAN game is open. Close the LAN game from the pause menu to play or replay them.")
                : ("Free play", "No main story runs in this save. The trains run, every door opens, and nobody is waiting on you. Favors people ask of you show up here, and you can replay them. Start a story game from the title screen for the rest.");
        t.Draw(title, Detail.X + 7, Detail.Y + 5, HudLayout.Title, Palette.Gold);
        var y = Detail.Y + 22f;
        foreach (var line in t.Wrap(body, HudLayout.Body, Detail.Width - 16))
        {
            t.Draw(line, Detail.X + 7, y, HudLayout.Body, Palette.Named("linen"));
            y += 9f;
        }
    }

    private static string Fit(in UiText t, string text, float size, float width)
    {
        if (t.Measure(text, size) <= width)
            return text;
        while (text.Length > 1 && t.Measure(text + "...", size) > width)
            text = text[..^1];
        return text.TrimEnd() + "...";
    }
}
