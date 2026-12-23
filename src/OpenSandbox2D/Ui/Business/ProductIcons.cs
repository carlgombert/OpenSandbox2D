using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Ui.Business;

/// <summary>
/// Draws a business product: an item sprite (<c>icon_bread</c>) or, for things the game has no item for,
/// a small hand-drawn glyph (<c>glyph:cup</c>). Glyphs fill a 16×16 box like item icons do.
/// </summary>
public static class ProductIcons
{
    public static void Draw(SpriteBatch sb, UiPainter p, string icon, Rectangle box, int scale = 1)
    {
        if (!icon.StartsWith("glyph:", StringComparison.Ordinal))
        {
            p.Icon(sb, icon, box, 1f, scale);
            return;
        }

        var x = box.X + (box.Width - 16 * scale) / 2;
        var y = box.Y + (box.Height - 16 * scale) / 2;
        void R(int rx, int ry, int w, int h, string c) => p.Rect(sb, x + rx * scale, y + ry * scale, w * scale, h * scale, Palette.Named(c));

        // Drop shadow first, like item icons.
        p.Rect(sb, x + 3 * scale, y + 14 * scale, 10 * scale, 1 * scale, Palette.Black * 0.3f);

        switch (icon[6..])
        {
            case "cup":
                R(5, 4, 7, 9, "white"); R(5, 4, 7, 2, "signalred"); R(6, 2, 1, 3, "ash"); R(6, 12, 5, 1, "fog");
                break;
            case "mug":
                R(4, 4, 7, 9, "amber"); R(4, 3, 7, 2, "ivory"); R(11, 6, 2, 1, "ivory"); R(12, 6, 1, 4, "ivory"); R(11, 9, 2, 1, "ivory");
                R(5, 6, 1, 6, "honey");
                break;
            case "bottle":
                R(7, 1, 2, 3, "bark"); R(6, 4, 4, 2, "wine"); R(5, 6, 6, 8, "wine"); R(6, 8, 4, 3, "cream"); R(6, 6, 1, 7, "maroon");
                break;
            case "nuts":
                R(3, 9, 10, 4, "woodmid"); R(4, 13, 8, 1, "bark"); R(4, 7, 2, 2, "caramel"); R(7, 6, 2, 3, "caramel"); R(10, 7, 2, 2, "caramel");
                break;
            case "burrito":
                R(2, 6, 12, 6, "biscuit"); R(2, 6, 12, 1, "ivory"); R(12, 7, 2, 4, "leaf"); R(13, 8, 1, 2, "signalred"); R(3, 11, 9, 1, "caramel");
                break;
            case "ticket":
                R(2, 4, 12, 8, "cream"); R(2, 4, 12, 1, "white"); R(9, 4, 1, 8, "tan"); R(3, 6, 5, 1, "slateblue"); R(3, 8, 4, 1, "slateblue");
                R(11, 6, 2, 4, "signalred");
                break;
            case "card":
                R(3, 3, 10, 10, "white"); R(3, 3, 10, 2, "teal"); R(5, 7, 6, 1, "slate"); R(5, 9, 5, 1, "slate"); R(5, 11, 4, 1, "slate");
                break;
            case "towel":
                R(3, 4, 10, 9, "ivory"); R(3, 6, 10, 1, "river"); R(3, 10, 10, 1, "river"); R(3, 4, 10, 1, "white");
                break;
            case "scissors":
                R(7, 2, 2, 7, "silver"); R(5, 2, 1, 6, "silver"); R(10, 2, 1, 6, "silver"); R(4, 9, 3, 3, "signalred"); R(9, 9, 3, 3, "signalred");
                R(5, 10, 1, 1, "black"); R(10, 10, 1, 1, "black");
                break;
            case "razor":
                R(3, 6, 9, 3, "silver"); R(3, 6, 9, 1, "white"); R(11, 7, 3, 6, "woodmid"); R(11, 7, 1, 6, "woodlight");
                break;
            case "jacket":
                R(4, 3, 8, 10, "denim"); R(2, 4, 2, 8, "denim"); R(12, 4, 2, 8, "denim"); R(7, 3, 2, 10, "denimdark"); R(6, 3, 4, 2, "denimlight");
                break;
            case "scarf":
                R(3, 4, 10, 3, "signalred"); R(9, 7, 3, 7, "signalred"); R(3, 5, 10, 1, "white"); R(9, 10, 3, 1, "white");
                break;
            case "plate":
                R(2, 5, 12, 6, "steel"); R(2, 5, 12, 1, "steelight"); R(2, 10, 12, 1, "steeldark"); R(3, 7, 10, 1, "chrome");
                break;
            case "bolts":
                R(3, 4, 4, 3, "iron"); R(4, 7, 2, 6, "steel"); R(9, 5, 4, 3, "iron"); R(10, 8, 2, 6, "steel"); R(3, 4, 4, 1, "steelight");
                break;
            case "pipe":
                R(2, 6, 12, 5, "copper"); R(2, 6, 12, 1, "copperlight"); R(2, 10, 12, 1, "rust"); R(2, 5, 2, 7, "iron"); R(12, 5, 2, 7, "iron");
                break;
            case "pills":
                R(3, 6, 5, 4, "white"); R(8, 6, 5, 4, "signalred"); R(3, 6, 10, 1, "ivory"); R(4, 11, 2, 2, "mustard"); R(10, 11, 2, 2, "mustard");
                break;
            case "chips":
                R(3, 9, 5, 2, "signalred"); R(3, 7, 5, 2, "navy"); R(3, 5, 5, 2, "jade"); R(9, 9, 5, 2, "gold"); R(9, 7, 5, 2, "signalred");
                R(3, 11, 5, 1, "maroon"); R(9, 11, 5, 1, "golddark");
                break;
            case "cocktail":
                R(3, 3, 10, 1, "ivory"); R(4, 4, 8, 2, "pinklight"); R(6, 6, 4, 2, "pinklight"); R(7, 8, 2, 4, "ivory"); R(5, 12, 6, 1, "ivory");
                R(11, 1, 1, 4, "leaf");
                break;
            case "notes":
                R(2, 5, 11, 6, "jade"); R(4, 4, 11, 6, "mint"); R(8, 6, 3, 3, "jade"); R(4, 4, 11, 1, "white");
                break;
            default:
                R(3, 5, 10, 8, "biscuit"); R(3, 5, 10, 2, "caramel"); R(7, 5, 2, 8, "tan");
                break;
        }
    }
}
