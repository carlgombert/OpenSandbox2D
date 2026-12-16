using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OpenSandbox2D.ArtStudio.Controls;

/// <summary>Displays a source bitmap and lets the user drag a square crop (or show a full-image rect).</summary>
public sealed class ImageCropControl : Control
{
    public static readonly StyledProperty<Bitmap?> SourceProperty =
        AvaloniaProperty.Register<ImageCropControl, Bitmap?>(nameof(Source));

    public static readonly StyledProperty<int> CropXProperty =
        AvaloniaProperty.Register<ImageCropControl, int>(nameof(CropX));

    public static readonly StyledProperty<int> CropYProperty =
        AvaloniaProperty.Register<ImageCropControl, int>(nameof(CropY));

    public static readonly StyledProperty<int> CropWidthProperty =
        AvaloniaProperty.Register<ImageCropControl, int>(nameof(CropWidth), 16);

    public static readonly StyledProperty<int> CropHeightProperty =
        AvaloniaProperty.Register<ImageCropControl, int>(nameof(CropHeight), 16);

    public static readonly StyledProperty<double> ViewScaleProperty =
        AvaloniaProperty.Register<ImageCropControl, double>(nameof(ViewScale), 1);

    private bool _dragging;
    private int _originX;
    private int _originY;

    public Bitmap? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public int CropX
    {
        get => GetValue(CropXProperty);
        set => SetValue(CropXProperty, value);
    }

    public int CropY
    {
        get => GetValue(CropYProperty);
        set => SetValue(CropYProperty, value);
    }

    public int CropWidth
    {
        get => GetValue(CropWidthProperty);
        set => SetValue(CropWidthProperty, value);
    }

    public int CropHeight
    {
        get => GetValue(CropHeightProperty);
        set => SetValue(CropHeightProperty, value);
    }

    public double ViewScale
    {
        get => GetValue(ViewScaleProperty);
        set => SetValue(ViewScaleProperty, value);
    }

    public event EventHandler? CropChanged;

    static ImageCropControl()
    {
        AffectsRender<ImageCropControl>(
            SourceProperty, CropXProperty, CropYProperty, CropWidthProperty, CropHeightProperty, ViewScaleProperty);
        AffectsMeasure<ImageCropControl>(SourceProperty, ViewScaleProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Source is null)
            return new Size(240, 240);
        var s = Math.Max(0.05, ViewScale);
        return new Size(Source.PixelSize.Width * s, Source.PixelSize.Height * s);
    }

    public override void Render(DrawingContext context)
    {
        var src = Source;
        if (src is null)
            return;

        var s = Math.Max(0.05, ViewScale);
        var w = src.PixelSize.Width * s;
        var h = src.PixelSize.Height * s;
        context.FillRectangle(new SolidColorBrush(Color.FromRgb(18, 18, 24)), new Rect(0, 0, w, h));
        using (context.PushRenderOptions(new RenderOptions
               {
                   BitmapInterpolationMode = BitmapInterpolationMode.None,
                   EdgeMode = EdgeMode.Aliased
               }))
        {
            context.DrawImage(src, new Rect(0, 0, src.PixelSize.Width, src.PixelSize.Height), new Rect(0, 0, w, h));
        }

        var dim = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
        var cx = CropX * s;
        var cy = CropY * s;
        var cw = CropWidth * s;
        var ch = CropHeight * s;
        context.FillRectangle(dim, new Rect(0, 0, w, cy));
        context.FillRectangle(dim, new Rect(0, cy + ch, w, Math.Max(0, h - cy - ch)));
        context.FillRectangle(dim, new Rect(0, cy, cx, ch));
        context.FillRectangle(dim, new Rect(cx + cw, cy, Math.Max(0, w - cx - cw), ch));

        var stroke = new Pen(new SolidColorBrush(Color.FromArgb(240, 120, 200, 255)), Math.Max(1, s));
        context.DrawRectangle(stroke, new Rect(cx, cy, cw, ch));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Source is null || !TryMap(e.GetPosition(this), out var x, out var y))
            return;

        if (e.ClickCount >= 2)
        {
            SelectEntireImage();
            return;
        }

        e.Pointer.Capture(this);
        _dragging = true;
        _originX = x;
        _originY = y;
        SetSquareCropFromCorners(x, y, x, y);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_dragging || e.Pointer.Captured != this)
            return;
        if (!TryMap(e.GetPosition(this), out var x, out var y))
            return;
        SetSquareCropFromCorners(_originX, _originY, x, y);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer.Captured == this)
            e.Pointer.Capture(null);
        _dragging = false;
    }

    public void SelectEntireImage()
    {
        if (Source is null)
            return;
        CropX = 0;
        CropY = 0;
        CropWidth = Source.PixelSize.Width;
        CropHeight = Source.PixelSize.Height;
        CropChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    private bool TryMap(Point p, out int x, out int y)
    {
        x = y = 0;
        if (Source is null)
            return false;
        var s = Math.Max(0.05, ViewScale);
        x = (int)(p.X / s);
        y = (int)(p.Y / s);
        x = Math.Clamp(x, 0, Source.PixelSize.Width - 1);
        y = Math.Clamp(y, 0, Source.PixelSize.Height - 1);
        return true;
    }

    private void SetSquareCropFromCorners(int x0, int y0, int x1, int y1)
    {
        if (Source is null)
            return;
        var sw = Source.PixelSize.Width;
        var sh = Source.PixelSize.Height;
        var side = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) + 1);
        side = Math.Min(side, Math.Min(sw, sh));
        var left = x1 >= x0 ? x0 : x0 - side + 1;
        var top = y1 >= y0 ? y0 : y0 - side + 1;
        left = Math.Clamp(left, 0, sw - side);
        top = Math.Clamp(top, 0, sh - side);
        CropX = left;
        CropY = top;
        CropWidth = side;
        CropHeight = side;
        CropChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }
}
