using FreeTown.Factory;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;

namespace FreeTown.Ui.Factory;

/// <summary>Fixed positions of the sorting-line screen, in virtual (480×270) pixels.</summary>
public static class FactoryLayout
{
    public const int ItemScale = 2;
    public const int ItemSize = 14 * ItemScale;

    public static readonly Rectangle LeaveRect = new(6, 6, 58, 17);
    public const int TopBarH = 28;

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

    /// <summary>Overlay panels (intro, amendment, ledger) cover the belt area.</summary>
    public static readonly Rectangle Overlay = new(174, 38, 296, 190);

    public const int ControlY = 236;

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
