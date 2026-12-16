using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>Title → Join LAN: free-play games heard on the local network; click one to join it.</summary>
public sealed class LanJoinScreen : IMenuScreen
{
    private const int W = 300, H = 170, RowH = 18, RowGap = 4, MaxRows = 4;
    private readonly Rectangle _win = MenuArt.Centered(W, H);
    private readonly ButtonSet _rows = new();
    private IReadOnlyList<LanSessionInfo> _sessions = Array.Empty<LanSessionInfo>();

    private readonly IFrontEndHost _host;

    public LanJoinScreen(FrontEnd fe)
    {
        _host = fe.Host;
        _host.StartLanBrowse();
    }

    public bool Dims => true;

    public void Update(in UiInput ui, FrontEnd fe)
    {
        if (ui.Cancel || ui.Clicked(MenuArt.CloseRect(_win)))
        {
            fe.Host.StopLanBrowse();
            fe.Pop();
            return;
        }

        _sessions = fe.Host.LanSessions.Take(MaxRows).ToList();
        var connecting = fe.Host.LanStatus?.StartsWith("Connecting", StringComparison.Ordinal) == true;
        _rows.Set(
            _sessions.Select((s, i) => new MenuButton(i.ToString(), Label(s),
                Enabled: !connecting && s.SameVersion && s.Players < s.MaxPlayers)),
            _sessions.Select((_, i) => new Rectangle(_win.X + 12, _win.Y + 26 + i * (RowH + RowGap), W - 24, RowH)));

        if (_rows.Update(in ui) is { } id && int.TryParse(id, out var index) && index < _sessions.Count)
        {
            var s = _sessions[index];
            fe.Host.JoinLan(s.Address, s.Port);
        }
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p)
    {
        MenuArt.Window(sb, p, _win);
        p.CloseButton(sb, MenuArt.CloseRect(_win), false);
        _rows.DrawPixels(sb, p);
        p.Divider(sb, _win.X + 12, _win.Bottom - 40, W - 24);
    }

    public void DrawText(in UiText t)
    {
        t.Draw("Join a LAN game", _win.X + 16, _win.Y + 5f, HudLayout.Body, Palette.Named("cream"));
        if (_sessions.Count == 0)
        {
            var y = _win.Y + 34f;
            foreach (var line in t.Wrap(
                         "Looking for games on this network... The host opens theirs from the pause menu of a free-play game (Open to LAN).",
                         HudLayout.Small, W - 32))
            {
                t.Draw(line, _win.X + 16, y, HudLayout.Small, Palette.Named("paper"));
                y += 9f;
            }
        }
        else
        {
            _rows.DrawText(in t, HudLayout.Small);
        }

        var status = _host.LanBrowseError ?? _host.LanStatus;
        if (status is not null)
            t.Draw(status, _win.X + 16, _win.Bottom - 34f, HudLayout.Small, Palette.Named("lamplight"));
        t.Draw("Not listed? Press ~ and type: lan join <address>", _win.X + 16, _win.Bottom - 22f, HudLayout.Small,
            Palette.Named("tan"));
    }

    private static string Label(LanSessionInfo s)
    {
        var tail = !s.SameVersion ? "different version"
            : s.Players >= s.MaxPlayers ? "full"
            : $"{s.Players}/{s.MaxPlayers} players";
        var police = s.SameVersion && !s.PoliceEnabled ? "  -  No police" : "";
        return $"{s.Address}  -  Day {s.Day}, {SaveFormat.Clock(s.Hour)}  -  {tail}{police}";
    }
}
