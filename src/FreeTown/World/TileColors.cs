using FreeTown.Rendering;
using Microsoft.Xna.Framework;

namespace FreeTown.World;

public static class TileColors
{
    public static Color ForId(int tileId) => tileId switch
    {
        1 => Palette.Moss,     // grass
        2 => Palette.Fog,      // path
        3 => Palette.Slate,    // plaza
        4 => Palette.Brick,    // building
        5 => Palette.River,    // water
        6 => Palette.Ink,      // wall trim
        7 => Palette.Teal,     // door
        _ => Palette.Night
    };
}
