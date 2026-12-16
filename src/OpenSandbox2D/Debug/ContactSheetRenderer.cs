using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Debug;

/// <summary>
/// Lays every tile, overlay, prop, character frame, and portrait into labeled grids.
/// </summary>
public static class ContactSheetRenderer
{
    private const int Pad = 4;
    private const int LabelH = 10;
    private const int SectionGap = 16;

    public static RenderTarget2D Render(
        GraphicsDevice device,
        SpriteBatch spriteBatch,
        PixelFont font,
        TileAtlas tiles,
        OverlayAtlas overlays,
        PropAtlas props,
        SpriteFactory sprites)
    {
        var sections = new List<Section>();

        sections.Add(BuildGrid(
            "TILES",
            tiles.DefIds.OrderBy(id => id, StringComparer.Ordinal).Select(id =>
            {
                var tex = tiles.GetDef(id);
                return new Cell(id, tex, null, tex.Width, tex.Height);
            }).ToList()));

        sections.Add(BuildGrid(
            "OVERLAYS",
            overlays.Ids.OrderBy(id => id, StringComparer.Ordinal).Select(id =>
            {
                overlays.TryGet(id, out var tex);
                return new Cell(id, tex, null, tex.Width, tex.Height);
            }).ToList()));

        sections.Add(BuildGrid(
            "PROPS",
            props.Defs.Keys.OrderBy(id => id, StringComparer.Ordinal).Select(id =>
            {
                props.TryGet(id, out _, out var tex);
                return new Cell(id, tex, null, tex.Width, tex.Height);
            }).ToList()));

        var charCells = new List<Cell>();
        foreach (var (id, def) in sprites.Characters.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            sprites.TryGetCharacter(id, out _, out var sheet);
            for (var dir = 0; dir < def.DirOrder.Count; dir++)
            {
                var facing = FacingFromDir(def.DirOrder[dir]);
                for (var frame = 0; frame < def.FrameCount; frame++)
                {
                    var label = $"{id}_{def.DirOrder[dir]}_{frame}";
                    var src = def.SourceRect(facing, frame);
                    charCells.Add(new Cell(label, sheet, src, def.FrameWidth, def.FrameHeight));
                }
            }
        }

        sections.Add(BuildGrid("CHARACTERS", charCells));

        // Static sprite defs (portraits / non-character sheets).
        var portraitCells = sprites.Defs.Keys
            .OrderBy(id => id, StringComparer.Ordinal)
            .Select(id =>
            {
                var tex = sprites.Get(id);
                return new Cell(id, tex, null, tex.Width, tex.Height);
            })
            .ToList();
        sections.Add(BuildGrid("PORTRAITS", portraitCells));

        var width = Math.Max(480, sections.Max(s => s.Width));
        var height = SectionGap + sections.Sum(s => s.Height + SectionGap);

        var target = new RenderTarget2D(
            device,
            width,
            height,
            false,
            SurfaceFormat.Color,
            DepthFormat.None);

        device.SetRenderTarget(target);
        device.Clear(Palette.Fog);

        spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        var y = SectionGap;
        foreach (var section in sections)
        {
            DrawSection(spriteBatch, font, section, 0, y);
            y += section.Height + SectionGap;
        }

        spriteBatch.End();
        device.SetRenderTarget(null);
        return target;
    }

    private static Facing FacingFromDir(string dir) => dir.ToLowerInvariant() switch
    {
        "east" => Facing.East,
        "west" => Facing.West,
        "north" => Facing.North,
        _ => Facing.South
    };

    private static Section BuildGrid(string title, List<Cell> cells)
    {
        if (cells.Count == 0)
            return new Section(title, 200, LabelH + Pad * 2, Array.Empty<PlacedCell>());

        var cellW = cells.Max(c => c.Width) + Pad * 2;
        var cellH = cells.Max(c => c.Height) + LabelH + Pad * 2;
        const int maxRowWidth = 960;
        var cols = Math.Max(1, maxRowWidth / Math.Max(1, cellW));
        var rows = (cells.Count + cols - 1) / cols;
        var width = cols * cellW;
        var height = LabelH + Pad + rows * cellH;

        var placed = new List<PlacedCell>(cells.Count);
        for (var i = 0; i < cells.Count; i++)
        {
            var col = i % cols;
            var row = i / cols;
            var x = col * cellW + Pad;
            var y = LabelH + Pad + row * cellH + Pad;
            placed.Add(new PlacedCell(cells[i], x, y));
        }

        return new Section(title, width, height, placed);
    }

    private static void DrawSection(
        SpriteBatch spriteBatch,
        PixelFont font,
        Section section,
        int originX,
        int originY)
    {
        font.Draw(spriteBatch, section.Title, originX + Pad, originY, Palette.Ink, 1);
        foreach (var placed in section.Cells)
        {
            var cell = placed.Cell;
            var dx = originX + placed.X;
            var dy = originY + placed.Y;
            if (cell.Source is { } src)
            {
                spriteBatch.Draw(
                    cell.Texture,
                    new Rectangle(dx, dy, cell.Width, cell.Height),
                    src,
                    Color.White);
            }
            else
            {
                spriteBatch.Draw(
                    cell.Texture,
                    new Rectangle(dx, dy, cell.Width, cell.Height),
                    Color.White);
            }

            var label = Truncate(cell.Label, 18);
            font.Draw(spriteBatch, label, dx, dy + cell.Height + 1, Palette.Slate, 1);
        }
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)] + "~";

    private readonly record struct Cell(string Label, Texture2D Texture, Rectangle? Source, int Width, int Height);
    private readonly record struct PlacedCell(Cell Cell, int X, int Y);
    private sealed record Section(string Title, int Width, int Height, IReadOnlyList<PlacedCell> Cells);
}
