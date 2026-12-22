using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Core;
using OpenSandbox2D.Market;

namespace OpenSandbox2D.Ui.Desktop;

/// <summary>
/// Lightweight system &amp; exchange notes window (demonstrates multi-app desktop architecture).
/// </summary>
public sealed class SystemNotesApp : IDesktopApp
{
    private readonly MarketEngine _market;
    private readonly string _terminalName;
    private readonly Func<bool> _isLanGuest;

    public SystemNotesApp(MarketEngine market, string terminalName, Func<bool> isLanGuest)
    {
        _market = market;
        _terminalName = string.IsNullOrWhiteSpace(terminalName) ? "Workstation" : terminalName;
        _isLanGuest = isLanGuest;
    }

    public string Id => "notes";
    public string TitleEn => "Exchange Notes & Terminal Info";
    public string ShortLabelEn => "Notes";
    public string IconKind => "notes";
    public Rectangle DefaultBounds => new(106, 32, 276, 178);

    public void OnOpen() { }

    public void Update(in PlayerIntent intent, Rectangle client, float dt) { }

    public void DrawPixels(SpriteBatch sb, OsChrome chrome, Rectangle client)
    {
        var pad = UiPainter.Inset(client, 4);
        chrome.Sunken(sb, pad, chrome.FieldBg);
    }

    public void DrawText(in UiText text, OsChrome chrome, Rectangle client)
    {
        var x = client.X + 9;
        var y = client.Y + 8;
        var ex = _market.Config.Exchange;
        var conn = _isLanGuest() ? "LAN Client (Host Exchange)" : "Dial-up Line 56k (Local Host)";

        text.Draw("DNIESTER WORKSTATION 2000", x, y, 6.5f, chrome.TitleActiveLeft, shadow: false);
        y += 12;
        text.Draw($"Terminal: {_terminalName}", x, y, 5.5f, chrome.InkText, shadow: false);
        y += 10;
        text.Draw($"Link: {conn}", x, y, 5.5f, chrome.MutedText, shadow: false);
        y += 14;

        text.Draw("EXCHANGE HOURS & FEES", x, y, 6f, chrome.TitleActiveLeft, shadow: false);
        y += 11;
        text.Draw($"Trading: Mon-Fri {ex.OpenHour:00}:00 to {ex.CloseHour:00}:00", x, y, 5.5f, chrome.InkText, shadow: false);
        y += 10;
        text.Draw($"Commission: {ex.FeeRate * 100:0.#}% (minimum ${ex.MinFee} per order)", x, y, 5.5f, chrome.InkText, shadow: false);
        y += 10;
        text.Draw($"Listed companies: {_market.Config.Stocks.Count} across {_market.Config.Sectors.Count} regional sectors", x, y, 5.5f, chrome.InkText, shadow: false);
        y += 14;

        text.Draw("REGIONAL NOTES", x, y, 6f, chrome.TitleActiveLeft, shadow: false);
        y += 11;
        var notes = new[]
        {
            "Energy tariffs affect steelworks and textile margins.",
            "Autumn harvests feed regional wineries and rail freight.",
            "Small local stocks trade on thinner books with wider spreads.",
            "Major town incidents and police cordons move local shares."
        };
        foreach (var line in notes)
        {
            text.Draw("- " + line, x, y, 5.2f, chrome.InkText, shadow: false);
            y += 9;
        }
    }
}
