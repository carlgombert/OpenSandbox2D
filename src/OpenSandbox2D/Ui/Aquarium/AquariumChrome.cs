using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui.Factory;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static OpenSandbox2D.Ui.Aquarium.AquariumLayout;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// Everything around the glass on the watch screen: the title, Info and Leave buttons, the
/// bottom strip (who you are pointing at, or how to tap the glass, plus key hints) and the
/// info card listing the residents.
/// </summary>
public sealed class AquariumChrome
{
    private const string SpaceKey = "Space";
    private const string EscKey = "Esc";
    private const float LineH = 8.6f;
    private const int BlurbTop = 22;
    private const int BlurbLineH = 9;

    private readonly UiPainter _paint;
    private readonly AquariumCatalog _catalog;
    // the text pass wraps the blurb; the pixel pass sizes the card from last frame's count
    private int _blurbLines = 2;

    public AquariumChrome(UiPainter paint, AquariumCatalog catalog)
    {
        _paint = paint;
        _catalog = catalog;
    }

    private static int HintsX => W - 6 - (FactoryKeys.CapW(SpaceKey) + 26 + FactoryKeys.CapW(EscKey) + 34);
    private static int HintsY => BottomBarY + 3;

    public void DrawPixels(SpriteBatch sb, ExhibitDef? exhibit, bool hoverInfo, bool hoverLeave, bool infoOpen)
    {
        _paint.Button(sb, InfoRect, true, hoverInfo || infoOpen);
        _paint.Button(sb, LeaveRect, true, hoverLeave);
        var x = FactoryKeys.Caps(sb, _paint, HintsX, HintsY, SpaceKey);
        FactoryKeys.Caps(sb, _paint, x + 26, HintsY, EscKey);

        if (!infoOpen || exhibit is null)
            return;
        var card = Card(exhibit);
        _paint.Panel(sb, card);
        _paint.Header(sb, card, 14);
        _paint.Divider(sb, card.X + 8, DividerY(card), card.Width - 16);
    }

    private int DividerY(Rectangle card) => card.Y + BlurbTop + _blurbLines * BlurbLineH + 3;

    /// <summary>The info card, as tall as its blurb and residents list need, centred over the glass.</summary>
    public Rectangle Card(ExhibitDef exhibit)
    {
        var rows = ResidentLines(exhibit).Count();
        var h = BlurbTop + _blurbLines * BlurbLineH + 3 + 8 + (int)MathF.Ceiling((rows + 1) * LineH + 1) + 8;
        h = Math.Min(h, BottomBarY - 24);
        return new Rectangle(InfoCard.X, (TopBarH + BottomBarY) / 2 - h / 2, InfoCard.Width, h);
    }

    public void DrawText(in UiText t, ExhibitDef exhibit, string? hoverLabel, bool infoOpen)
    {
        var cream = Palette.Named("cream");
        var tan = Palette.Named("tan");
        t.Draw(exhibit.TitleEn, 8, 3.5f, 9f, cream);
        t.Draw(_catalog.Text("info"), InfoRect.Center.X, InfoRect.Y + 2.5f, 6.5f, cream, TextAlign.Center);
        t.Draw($"{_catalog.Text("leave")} · Esc", LeaveRect.Center.X, LeaveRect.Y + 2.5f, 6.5f, cream, TextAlign.Center);

        if (hoverLabel is not null)
            t.Draw(hoverLabel, 8, BottomBarY + 3.5f, 7f, Palette.Named("ice"));
        else
            t.Draw(_catalog.Text("tap_hint"), 8, BottomBarY + 3.8f, 6.5f, tan);

        var x = FactoryKeys.Caps(t, HintsX, HintsY, SpaceKey);
        t.Draw(_catalog.Text("info"), x + 2, HintsY + 1, 6f, tan);
        var ex = FactoryKeys.Caps(t, x + 26, HintsY, EscKey);
        t.Draw(_catalog.Text("esc_hint"), ex + 2, HintsY + 1, 6f, tan);

        if (infoOpen)
            InfoText(t, exhibit);
    }

    private void InfoText(in UiText t, ExhibitDef exhibit)
    {
        var card = Card(exhibit);
        var left = card.X + 10;
        t.Draw(exhibit.TitleEn, left + 8, card.Y + 5f, 7f, Palette.Named("cream"));

        var lines = t.Wrap(exhibit.BlurbEn, 6.5f, card.Width - 20);
        _blurbLines = Math.Max(1, lines.Count);
        var y = card.Y + (float)BlurbTop;
        foreach (var line in lines)
        {
            t.Draw(line, left, y, 6.5f, Palette.Named("paper"));
            y += BlurbLineH;
        }

        y = DividerY(card) + 5f;
        t.Draw(_catalog.Text("residents"), left, y, 6f, Palette.Named("honey"));
        y += LineH + 1f;
        foreach (var (label, detail) in ResidentLines(exhibit))
        {
            t.Draw(label, left, y, 6f, Palette.Named("cream"));
            if (detail.Length > 0)
                t.Draw(detail, left + 112, y, 6f, Palette.Named("tan"));
            y += LineH;
            if (y > card.Bottom - 10)
                break;
        }
    }

    /// <summary>One line per species: "Humpback whale × 2" and the names, if they have any.</summary>
    private IEnumerable<(string Label, string Detail)> ResidentLines(ExhibitDef exhibit)
    {
        if (exhibit.Octopus is { } o)
            yield return (o.LabelEn, o.Name);
        if (exhibit.ElectricEel is { } eel)
            yield return (eel.LabelEn, eel.Name);
        if (exhibit.GardenEels is { } colony)
        {
            foreach (var k in colony.Kinds)
            {
                if (k.Count > 0)
                    yield return (k.Count > 1 ? $"{k.LabelEn} × {k.Count}" : k.LabelEn, "");
            }

            // names go to whichever eels the colony deals first, of either look
            if (colony.Names.Count > 0)
                yield return (_catalog.Text("named"), string.Join(", ", colony.Names));
        }
        foreach (var r in exhibit.Residents)
        {
            if (r.Count <= 0)
                continue;
            var sp = _catalog.SpeciesOf(r.Species);
            if (sp.Layer == 0)
                continue;                                  // the far-off silhouettes are scenery
            var label = r.Count > 1 ? $"{sp.LabelEn} × {r.Count}" : sp.LabelEn;
            yield return (label, string.Join(", ", r.Names));
        }
    }
}
