using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>Stack of short notifications at the lower left ("+2 Bread"). Newest at the bottom.</summary>
public sealed class ToastFeed
{
    private const float Life = 2.8f;
    private const float FadeOut = 0.5f;
    private const float SlideIn = 0.15f;
    private const int MaxToasts = 4;
    private const int RowH = 20;

    private sealed class Toast
    {
        public string Text = "";
        public string? Icon;
        public string? MergeKey;
        public int Count;
        public float Age;
    }

    private readonly UiPainter _paint;
    private readonly UiText _measure;
    private readonly List<Toast> _toasts = new();

    public ToastFeed(UiPainter paint, UiText measure)
    {
        _paint = paint;
        _measure = measure;
    }

    public bool HasAny => _toasts.Count > 0;

    public void Push(string text, string? icon)
    {
        _toasts.Add(new Toast { Text = text, Icon = icon });
        Trim();
    }

    /// <summary>"+N Name": repeated gains of the same item add up in one toast.</summary>
    public void PushGain(string itemId, string nameEn, string icon, int amount)
    {
        var existing = _toasts.LastOrDefault(t => t.MergeKey == itemId && t.Age < Life - FadeOut);
        if (existing is not null)
        {
            existing.Count += amount;
            existing.Text = $"+{existing.Count} {nameEn}";
            existing.Age = SlideIn;
            return;
        }

        _toasts.Add(new Toast { Text = $"+{amount} {nameEn}", Icon = icon, MergeKey = itemId, Count = amount });
        Trim();
    }

    public void Update(float dt)
    {
        foreach (var t in _toasts)
            t.Age += dt;
        _toasts.RemoveAll(t => t.Age >= Life);
    }

    private void Trim()
    {
        while (_toasts.Count > MaxToasts)
            _toasts.RemoveAt(0);
    }

    private (Rectangle Rect, float Alpha) Place(int index, Toast t)
    {
        var w = (int)_measure.Measure(t.Text, HudLayout.Body) + (t.Icon is null ? 12 : 28);
        var fromBottom = _toasts.Count - 1 - index;
        var slide = Math.Clamp(t.Age / SlideIn, 0f, 1f);
        var x = 6 - (int)((1f - slide) * 20);
        var y = HudLayout.HotbarY + 2 - (fromBottom + 1) * (RowH + 2);
        var alpha = Math.Clamp((Life - t.Age) / FadeOut, 0f, 1f) * slide;
        return (new Rectangle(x, y, w, RowH), alpha);
    }

    public void DrawPixels(SpriteBatch sb)
    {
        for (var i = 0; i < _toasts.Count; i++)
        {
            var (r, a) = Place(i, _toasts[i]);
            if (a < 0.5f)
                continue;
            _paint.Panel(sb, r, PanelStyle.Plaque);
            if (_toasts[i].Icon is { } icon)
                _paint.Icon(sb, icon, new Rectangle(r.X + 2, r.Y + 2, 16, 16), a);
        }
    }

    public void DrawText(in UiText t)
    {
        for (var i = 0; i < _toasts.Count; i++)
        {
            var (r, a) = Place(i, _toasts[i]);
            if (a < 0.5f)
                continue;
            var x = r.X + (_toasts[i].Icon is null ? 6 : 22);
            t.Draw(_toasts[i].Text, x, r.Y + 5.5f, HudLayout.Body, Palette.Paper * a);
        }
    }
}
