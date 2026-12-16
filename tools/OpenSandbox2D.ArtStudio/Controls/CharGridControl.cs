using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenSandbox2D.Art;

namespace OpenSandbox2D.ArtStudio.Controls;

public sealed class CharGridControl : Control
{
    public static readonly StyledProperty<CharGrid?> GridProperty =
        AvaloniaProperty.Register<CharGridControl, CharGrid?>(nameof(Grid));

    public static readonly StyledProperty<PaletteTable?> PaletteProperty =
        AvaloniaProperty.Register<CharGridControl, PaletteTable?>(nameof(Palette));

    public static readonly StyledProperty<int> ZoomProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(Zoom), 12);

    public static readonly StyledProperty<bool> ShowGridProperty =
        AvaloniaProperty.Register<CharGridControl, bool>(nameof(ShowGrid), true);

    public static readonly StyledProperty<HitboxRect?> HitboxProperty =
        AvaloniaProperty.Register<CharGridControl, HitboxRect?>(nameof(Hitbox));

    public static readonly StyledProperty<bool> ShowHitboxProperty =
        AvaloniaProperty.Register<CharGridControl, bool>(nameof(ShowHitbox), false);

    public static readonly StyledProperty<PixelSelection?> SelectionProperty =
        AvaloniaProperty.Register<CharGridControl, PixelSelection?>(nameof(Selection));

    public static readonly StyledProperty<int> SheetFrameWidthProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(SheetFrameWidth));

    public static readonly StyledProperty<int> SheetFrameHeightProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(SheetFrameHeight));

    public static readonly StyledProperty<int> SheetFrameCountProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(SheetFrameCount));

    public static readonly StyledProperty<int> SheetDirCountProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(SheetDirCount));

    public static readonly StyledProperty<bool> ShowFrameGuidesProperty =
        AvaloniaProperty.Register<CharGridControl, bool>(nameof(ShowFrameGuides));

    public static readonly StyledProperty<int> ActiveFrameIndexProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(ActiveFrameIndex), -1);

    public static readonly StyledProperty<int> ActiveDirIndexProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(ActiveDirIndex), -1);

    public static readonly StyledProperty<CharGrid?> OnionFrameProperty =
        AvaloniaProperty.Register<CharGridControl, CharGrid?>(nameof(OnionFrame));

    public static readonly StyledProperty<int> OnionOffsetXProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(OnionOffsetX));

    public static readonly StyledProperty<int> OnionOffsetYProperty =
        AvaloniaProperty.Register<CharGridControl, int>(nameof(OnionOffsetY));

    private WriteableBitmap? _bitmap;

    public CharGridControl()
    {
        // Pixel art: never bilinear-filter when zooming the WriteableBitmap.
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    public CharGrid? Grid
    {
        get => GetValue(GridProperty);
        set => SetValue(GridProperty, value);
    }

    public PaletteTable? Palette
    {
        get => GetValue(PaletteProperty);
        set => SetValue(PaletteProperty, value);
    }

    public int Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public bool ShowGrid
    {
        get => GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    public HitboxRect? Hitbox
    {
        get => GetValue(HitboxProperty);
        set => SetValue(HitboxProperty, value);
    }

    public bool ShowHitbox
    {
        get => GetValue(ShowHitboxProperty);
        set => SetValue(ShowHitboxProperty, value);
    }

    public PixelSelection? Selection
    {
        get => GetValue(SelectionProperty);
        set => SetValue(SelectionProperty, value);
    }

    public int SheetFrameWidth
    {
        get => GetValue(SheetFrameWidthProperty);
        set => SetValue(SheetFrameWidthProperty, value);
    }

    public int SheetFrameHeight
    {
        get => GetValue(SheetFrameHeightProperty);
        set => SetValue(SheetFrameHeightProperty, value);
    }

    public int SheetFrameCount
    {
        get => GetValue(SheetFrameCountProperty);
        set => SetValue(SheetFrameCountProperty, value);
    }

    public int SheetDirCount
    {
        get => GetValue(SheetDirCountProperty);
        set => SetValue(SheetDirCountProperty, value);
    }

    public bool ShowFrameGuides
    {
        get => GetValue(ShowFrameGuidesProperty);
        set => SetValue(ShowFrameGuidesProperty, value);
    }

    public int ActiveFrameIndex
    {
        get => GetValue(ActiveFrameIndexProperty);
        set => SetValue(ActiveFrameIndexProperty, value);
    }

    public int ActiveDirIndex
    {
        get => GetValue(ActiveDirIndexProperty);
        set => SetValue(ActiveDirIndexProperty, value);
    }

    public CharGrid? OnionFrame
    {
        get => GetValue(OnionFrameProperty);
        set => SetValue(OnionFrameProperty, value);
    }

    public int OnionOffsetX
    {
        get => GetValue(OnionOffsetXProperty);
        set => SetValue(OnionOffsetXProperty, value);
    }

    public int OnionOffsetY
    {
        get => GetValue(OnionOffsetYProperty);
        set => SetValue(OnionOffsetYProperty, value);
    }

    public event EventHandler<GridPointerArgs>? PixelPressed;
    public event EventHandler<GridPointerArgs>? PixelMoved;
    public event EventHandler? PixelReleased;

    static CharGridControl()
    {
        AffectsRender<CharGridControl>(
            GridProperty, PaletteProperty, ZoomProperty, ShowGridProperty,
            HitboxProperty, ShowHitboxProperty, SelectionProperty,
            SheetFrameWidthProperty, SheetFrameHeightProperty, SheetFrameCountProperty,
            SheetDirCountProperty, ShowFrameGuidesProperty,
            ActiveFrameIndexProperty, ActiveDirIndexProperty,
            OnionFrameProperty, OnionOffsetXProperty, OnionOffsetYProperty);
        AffectsMeasure<CharGridControl>(GridProperty, ZoomProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Grid is null)
            return new Size(64, 64);
        var z = Math.Max(1, Zoom);
        return new Size(Grid.Width * z, Grid.Height * z);
    }

    public override void Render(DrawingContext context)
    {
        var grid = Grid;
        var palette = Palette;
        if (grid is null || palette is null)
            return;

        var z = Math.Max(1, Zoom);
        var w = grid.Width * z;
        var h = grid.Height * z;
        DrawChecker(context, w, h, Math.Max(4, z));

        var baked = grid.Bake(palette);
        EnsureBitmap(grid.Width, grid.Height);
        Blit(baked, grid.Width, grid.Height);
        if (_bitmap is not null)
        {
            using (context.PushRenderOptions(new RenderOptions
                   {
                       BitmapInterpolationMode = BitmapInterpolationMode.None,
                       EdgeMode = EdgeMode.Aliased
                   }))
            {
                context.DrawImage(
                    _bitmap,
                    new Rect(0, 0, grid.Width, grid.Height),
                    new Rect(0, 0, w, h));
            }
        }

        DrawOnion(context, palette, z);
        DrawFrameGuides(context, grid, z, w, h);

        if (ShowGrid && z >= 6)
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), 1);
            for (var x = 0; x <= grid.Width; x++)
                context.DrawLine(pen, new Point(x * z + 0.5, 0), new Point(x * z + 0.5, h));
            for (var y = 0; y <= grid.Height; y++)
                context.DrawLine(pen, new Point(0, y * z + 0.5), new Point(w, y * z + 0.5));
        }

        if (Selection is { } sel)
        {
            var fill = new SolidColorBrush(Color.FromArgb(55, 80, 160, 255));
            var stroke = new Pen(new SolidColorBrush(Color.FromArgb(230, 120, 190, 255)), Math.Max(1, z / 5.0));
            var rect = new Rect(sel.X * z, sel.Y * z, sel.W * z, sel.H * z);
            context.FillRectangle(fill, rect);
            context.DrawRectangle(stroke, rect);
        }

        if (ShowHitbox && Hitbox is { } hb)
        {
            var fill = new SolidColorBrush(Color.FromArgb(70, 220, 40, 40));
            var stroke = new Pen(new SolidColorBrush(Color.FromArgb(220, 255, 60, 60)), Math.Max(1, z / 4.0));
            var rect = new Rect(hb.X * z, hb.Y * z, hb.W * z, hb.H * z);
            context.FillRectangle(fill, rect);
            context.DrawRectangle(stroke, rect);

            // Corner handles
            var hs = Math.Max(3.0, z * 0.35);
            var handle = new SolidColorBrush(Color.FromArgb(240, 255, 80, 80));
            foreach (var (cx, cy) in new[]
                     {
                         (rect.Left, rect.Top), (rect.Right, rect.Top),
                         (rect.Left, rect.Bottom), (rect.Right, rect.Bottom)
                     })
            {
                context.FillRectangle(handle, new Rect(cx - hs / 2, cy - hs / 2, hs, hs));
            }
        }
    }

    public void InvalidatePixels() => InvalidateVisual();

    private void DrawOnion(DrawingContext context, PaletteTable palette, int z)
    {
        var onion = OnionFrame;
        if (onion is null)
            return;

        var baked = onion.Bake(palette);
        var ox = OnionOffsetX;
        var oy = OnionOffsetY;
        for (var y = 0; y < onion.Height; y++)
        for (var x = 0; x < onion.Width; x++)
        {
            var c = baked[y * onion.Width + x];
            if (c.A == 0)
                continue;
            var brush = new SolidColorBrush(Color.FromArgb(90, c.R, c.G, c.B));
            context.FillRectangle(brush, new Rect((ox + x) * z, (oy + y) * z, z, z));
        }
    }

    private void DrawFrameGuides(DrawingContext context, CharGrid grid, int z, double w, double h)
    {
        if (!ShowFrameGuides || SheetFrameWidth <= 0 || SheetFrameHeight <= 0)
            return;

        var fw = SheetFrameWidth;
        var fh = SheetFrameHeight;
        var cols = SheetFrameCount > 0 ? SheetFrameCount : Math.Max(1, grid.Width / fw);
        var rows = SheetDirCount > 0 ? SheetDirCount : Math.Max(1, grid.Height / fh);

        var guide = new Pen(new SolidColorBrush(Color.FromArgb(140, 255, 210, 80)), Math.Max(1, z / 8.0));
        for (var c = 0; c <= cols; c++)
        {
            var x = Math.Min(c * fw, grid.Width) * z + 0.5;
            context.DrawLine(guide, new Point(x, 0), new Point(x, h));
        }

        for (var r = 0; r <= rows; r++)
        {
            var y = Math.Min(r * fh, grid.Height) * z + 0.5;
            context.DrawLine(guide, new Point(0, y), new Point(w, y));
        }

        if (ActiveFrameIndex >= 0 && ActiveDirIndex >= 0)
        {
            var hx = ActiveFrameIndex * fw * z;
            var hy = ActiveDirIndex * fh * z;
            var highlight = new Pen(new SolidColorBrush(Color.FromArgb(220, 80, 200, 255)), Math.Max(1.5, z / 5.0));
            context.DrawRectangle(highlight, new Rect(hx, hy, fw * z, fh * z));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (TryMap(e.GetPosition(this), out var x, out var y))
        {
            e.Pointer.Capture(this);
            PixelPressed?.Invoke(this, new GridPointerArgs(x, y));
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this && TryMap(e.GetPosition(this), out var x, out var y))
            PixelMoved?.Invoke(this, new GridPointerArgs(x, y));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer.Captured == this)
        {
            e.Pointer.Capture(null);
            PixelReleased?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool TryMap(Point p, out int x, out int y)
    {
        x = y = 0;
        if (Grid is null)
            return false;
        var z = Math.Max(1, Zoom);
        x = (int)(p.X / z);
        y = (int)(p.Y / z);
        // Allow hitbox drags slightly outside for resize handles; clamp for paint.
        if (Grid.InBounds(x, y))
            return true;
        x = Math.Clamp(x, 0, Grid.Width - 1);
        y = Math.Clamp(y, 0, Grid.Height - 1);
        return ShowHitbox;
    }

    private static void DrawChecker(DrawingContext context, double w, double h, int cell)
    {
        var a = Color.FromRgb(40, 40, 48);
        var b = Color.FromRgb(28, 28, 34);
        for (var y = 0; y < h; y += cell)
        for (var x = 0; x < w; x += cell)
        {
            var even = ((x / cell) + (y / cell)) % 2 == 0;
            context.FillRectangle(
                new SolidColorBrush(even ? a : b),
                new Rect(x, y, Math.Min(cell, w - x), Math.Min(cell, h - y)));
        }
    }

    private void EnsureBitmap(int w, int h)
    {
        if (_bitmap is not null && _bitmap.PixelSize.Width == w && _bitmap.PixelSize.Height == h)
            return;
        _bitmap?.Dispose();
        _bitmap = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
    }

    private unsafe void Blit(Rgba[] pixels, int w, int h)
    {
        if (_bitmap is null)
            return;
        using var fb = _bitmap.Lock();
        var ptr = (uint*)fb.Address.ToPointer();
        var stride = fb.RowBytes / 4;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            ptr[y * stride + x] = pixels[y * w + x].ToBgraPremul();
    }
}

public sealed class GridPointerArgs : EventArgs
{
    public GridPointerArgs(int x, int y, float worldX = 0, float worldY = 0)
    {
        X = x;
        Y = y;
        WorldX = worldX;
        WorldY = worldY;
    }

    public int X { get; }
    public int Y { get; }
    /// <summary>Map world pixels (unzoomed), for prop placement.</summary>
    public float WorldX { get; }
    public float WorldY { get; }
}
