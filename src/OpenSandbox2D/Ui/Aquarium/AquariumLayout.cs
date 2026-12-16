using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>Kinds of tank the watch screen can show; set by an exhibit's <c>scene</c>.</summary>
public enum TankScene
{
    /// <summary>Deep blue open water with a far rocky floor (whales).</summary>
    OpenOcean,
    /// <summary>Turquoise water over a sand and coral floor (sharks).</summary>
    Reef,
    /// <summary>A small cylindrical tank on a plinth, cold green water over gravel (octopus).</summary>
    Den,
    /// <summary>A great oval window onto dark water where jellyfish circle in a slow current.</summary>
    Jelly,
    /// <summary>Bright tropical water over a deep sand bed (garden eels).</summary>
    Sand,
    /// <summary>Tea-brown flooded-forest river with roots and leaf litter (electric eel).</summary>
    River
}

/// <summary>Fixed screen rectangles of the aquarium watch screen, in virtual (480×270) pixels.</summary>
public static class AquariumLayout
{
    public const int W = Game1.VirtualWidth;
    public const int H = Game1.VirtualHeight;
    public const int TopBarH = 18;
    public const int BottomBarY = 255;

    public static readonly Rectangle LeaveRect = new(W - 72, 3, 68, 12);
    public static readonly Rectangle InfoRect = new(W - 72 - 52, 3, 48, 12);
    public static readonly Rectangle TitlePlate = new(4, 2, 200, 14);
    public static readonly Rectangle BottomBar = new(0, BottomBarY, W, H - BottomBarY);
    public static readonly Rectangle InfoCard = new(W / 2 - 150, 40, 300, 186);

    public static TankScene SceneOf(string scene) => scene.Trim().ToLowerInvariant() switch
    {
        "open_ocean" or "ocean" => TankScene.OpenOcean,
        "den" => TankScene.Den,
        "jelly" or "jellies" => TankScene.Jelly,
        "sand" => TankScene.Sand,
        "river" => TankScene.River,
        _ => TankScene.Reef
    };

    /// <summary>The water behind the glass. The whale tank is the widest window, the octopus tank the
    /// smallest; the jellyfish theater is a great oval, the two eel tanks sit between.</summary>
    public static Rectangle Glass(TankScene scene) => scene switch
    {
        TankScene.OpenOcean => new Rectangle(10, 24, 460, 224),
        TankScene.Reef => new Rectangle(26, 28, 428, 214),
        TankScene.Jelly => new Rectangle(22, 27, 436, 220),
        TankScene.Sand => new Rectangle(72, 34, 336, 192),
        TankScene.River => new Rectangle(46, 54, 332, 186),
        _ => new Rectangle(120, 40, 240, 186)
    };

    /// <summary>Whether a screen point is on the glass. The jellyfish window is an oval.</summary>
    public static bool InGlass(TankScene scene, float x, float y)
    {
        var g = Glass(scene);
        if (!g.Contains((int)x, (int)y))
            return false;
        if (scene != TankScene.Jelly)
            return true;
        var dx = (x - (g.X + g.Width / 2f)) / (g.Width / 2f);
        var dy = (y - (g.Y + g.Height / 2f)) / (g.Height / 2f);
        return dx * dx + dy * dy <= 1f;
    }

    /// <summary>The electric eel's voltmeter, right of its tank.</summary>
    public static Rectangle Voltmeter => new(Glass(TankScene.River).Right + 14, Glass(TankScene.River).Y + 6, 78, 96);

    /// <summary>The wire of bulbs strung above the electric eel's tank.</summary>
    public static (int Y, int X0, int X1) BulbWire => (Glass(TankScene.River).Y - 22, Glass(TankScene.River).X - 4, Glass(TankScene.River).Right + 4);

    /// <summary>Brass plate on the octopus tank's plinth.</summary>
    public static Rectangle NamePlate(TankScene scene)
    {
        var g = Glass(scene);
        return new Rectangle(g.Center.X - 34, g.Bottom + 10, 68, 10);
    }

    /// <summary>Height of the sand along the bottom of the tank (0 for open water).</summary>
    public static int SandH(TankScene scene) => scene switch
    {
        TankScene.OpenOcean => 14,
        TankScene.Reef => 22,
        TankScene.Jelly => 0,
        TankScene.Sand => 78,
        TankScene.River => 26,
        _ => 22
    };
}
