using Microsoft.Xna.Framework;

namespace FreeTown.Rendering;

public static class Palette
{
    // 16-color starter set; expand toward 32 later. All drawn colors should come from here.
    public static readonly Color Black = new(12, 12, 18);
    public static readonly Color Ink = new(34, 32, 40);
    public static readonly Color Slate = new(74, 78, 88);
    public static readonly Color Fog = new(160, 164, 172);
    public static readonly Color Paper = new(232, 228, 220);
    public static readonly Color White = new(248, 246, 242);
    public static readonly Color Brick = new(156, 72, 64);
    public static readonly Color Rust = new(196, 112, 64);
    public static readonly Color Gold = new(220, 180, 72);
    public static readonly Color Moss = new(72, 128, 80);
    public static readonly Color Teal = new(56, 120, 128);
    public static readonly Color River = new(64, 96, 160);
    public static readonly Color Night = new(32, 40, 72);
    public static readonly Color Sky = new(120, 168, 200);
    public static readonly Color Pink = new(200, 120, 144);
    public static readonly Color Danger = new(200, 48, 48);

    public static IReadOnlyList<Color> All { get; } = new[]
    {
        Black, Ink, Slate, Fog, Paper, White, Brick, Rust,
        Gold, Moss, Teal, River, Night, Sky, Pink, Danger
    };
}
