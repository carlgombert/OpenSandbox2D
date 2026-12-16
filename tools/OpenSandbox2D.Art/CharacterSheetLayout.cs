namespace OpenSandbox2D.Art;

/// <summary>4 dirs × N frames sheet layout helpers for character editors.</summary>
public sealed class CharacterSheetLayout
{
    public CharacterSheetLayout(int frameWidth, int frameHeight, int frameCount, IReadOnlyList<string> dirs)
    {
        if (frameWidth <= 0 || frameHeight <= 0 || frameCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(frameWidth));
        FrameWidth = frameWidth;
        FrameHeight = frameHeight;
        FrameCount = frameCount;
        Dirs = dirs.Count > 0 ? dirs.ToList() : CharacterArtDocument.DefaultDirs.ToList();
    }

    public int FrameWidth { get; }
    public int FrameHeight { get; }
    public int FrameCount { get; }
    public IReadOnlyList<string> Dirs { get; }
    public int DirCount => Dirs.Count;
    public int SheetWidth => FrameWidth * FrameCount;
    public int SheetHeight => FrameHeight * DirCount;

    public static CharacterSheetLayout From(CharacterArtDocument doc) =>
        new(doc.FrameWidth, doc.FrameHeight, doc.FrameCount, doc.Dirs);

    public (int X, int Y) FrameOrigin(int dirIndex, int frameIndex)
    {
        dirIndex = Math.Clamp(dirIndex, 0, DirCount - 1);
        frameIndex = Math.Clamp(frameIndex, 0, FrameCount - 1);
        return (frameIndex * FrameWidth, dirIndex * FrameHeight);
    }

    public CharGrid ExtractFrame(CharGrid sheet, int dirIndex, int frameIndex)
    {
        var (ox, oy) = FrameOrigin(dirIndex, frameIndex);
        var frame = new CharGrid(FrameWidth, FrameHeight);
        frame.Chars.Clear();
        foreach (var (ch, name) in sheet.Chars)
            frame.Chars[ch] = name;
        for (var y = 0; y < FrameHeight; y++)
        for (var x = 0; x < FrameWidth; x++)
        {
            if (sheet.InBounds(ox + x, oy + y))
                frame[x, y] = sheet[ox + x, oy + y];
        }

        return frame;
    }

    public int PreviousFrame(int frameIndex) =>
        FrameCount <= 0 ? 0 : (frameIndex - 1 + FrameCount) % FrameCount;

    public int NextFrame(int frameIndex) =>
        FrameCount <= 0 ? 0 : (frameIndex + 1) % FrameCount;
}
