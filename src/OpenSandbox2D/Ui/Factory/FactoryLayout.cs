using OpenSandbox2D.Factory;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>Fixed positions of the sorting-line screen, in virtual (480×270) pixels.</summary>
public static class FactoryLayout
{
    public const int ItemScale = 2;
    public const int ItemSize = 14 * ItemScale;

    public static readonly Rectangle LeaveRect = new(6, 5, 56, 18);
    public const int TopBarH = 28;

    /// <summary>Stat plaques along the top bar.</summary>
    public static readonly Rectangle TimeBox = new(68, 3, 42, 22);
    public static readonly Rectangle PlanBox = new(114, 3, 100, 22);
    public static readonly Rectangle WagesBox = new(218, 3, 46, 22);
    public static readonly Rectangle Badge = new(268, 3, 34, 22);
    public static readonly Rectangle StrikeBox = new(306, 3, 64, 22);
    public static readonly Rectangle BankBox = new(406, 3, 68, 22);

    /// <summary>Clipboard on the left; the paper sits inside it.</summary>
    public static readonly Rectangle Board = new(8, 34, 154, 198);
    public static readonly Rectangle Paper = new(14, 46, 142, 182);

    /// <summary>Belt runs from the hopper mouth (item X = 0) to the diverter (item X = belt length).</summary>
    public const int BeltX0 = 186;
    public const int BeltX1 = 400;
    public const int BeltTop = 138;
    public const int BeltSurfaceH = 16;
    public const int BeltFaceH = 8;
    /// <summary>Items stand with their feet here.</summary>
    public const int ItemFloor = BeltTop + 12;

    public static readonly Rectangle Hopper = new(164, 84, 30, 62);
    public static readonly Rectangle Diverter = new(398, 120, 24, 52);
    public static readonly Point Pivot = new(404, 145);

    public const int ControlY = 236;
    /// <summary>The control desk strip along the bottom (lever on the left, key hints beside it).</summary>
    public static readonly Rectangle Desk = new(170, ControlY + 2, 302, 28);

    /// <summary>Modal windows over the belt.</summary>
    public static readonly Rectangle IntroWin = new(184, 56, 232, 128);
    public static readonly Rectangle AmendWin = new(184, 54, 232, 132);
    public static readonly Rectangle LedgerWin = new(184, 32, 232, 204);

    /// <summary>Keycap on a chute's sign plate.</summary>
    public static Rectangle BinKeyRect(SortBin bin)
    {
        var r = BinRect(bin);
        return new Rectangle(r.X + 2, r.Y + 1, 8, 8);
    }

    public static Rectangle BinRect(SortBin bin) => bin switch
    {
        SortBin.Export => new Rectangle(426, 64, 48, 46),
        SortBin.Press => new Rectangle(426, 122, 48, 46),
        _ => new Rectangle(426, 180, 48, 46)
    };

    /// <summary>Where the diverter flap points for each chute.</summary>
    public static Point FlapTip(SortBin bin) => bin switch
    {
        SortBin.Export => new Point(424, 100),
        SortBin.Press => new Point(426, 145),
        _ => new Point(424, 190)
    };

    public static float ItemCenterX(float beltX, float beltLength) =>
        BeltX0 + beltX / beltLength * (BeltX1 - BeltX0);

    public static Color BinColor(SortBin bin) => bin switch
    {
        SortBin.Export => Palette.Named("signalyellow"),
        SortBin.Press => Palette.Named("steelight"),
        _ => Palette.Named("rust")
    };

    public static Color BinDark(SortBin bin) => bin switch
    {
        SortBin.Export => Palette.Named("golddark"),
        SortBin.Press => Palette.Named("steeldark"),
        _ => Palette.Named("sienna")
    };

    /// <summary>Bin name colour on the memo paper.</summary>
    public static Color BinInk(SortBin bin) => bin switch
    {
        SortBin.Export => Palette.Named("golddark"),
        SortBin.Press => Palette.Named("steeldark"),
        _ => Palette.Named("burntorange")
    };

    /// <summary>Text colour on the bin sign plate.</summary>
    public static Color BinSignText(SortBin bin) =>
        bin == SortBin.Scrap ? Palette.Named("white") : Palette.Named("ink");

    public static string BinTextId(SortBin bin) => bin switch
    {
        SortBin.Export => "bin_export",
        SortBin.Press => "bin_press",
        _ => "bin_scrap"
    };
}
