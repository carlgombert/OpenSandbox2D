using OpenSandbox2D.Casino;
using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>A clickable table button. <see cref="TextId"/> is a casino.json text id.</summary>
public sealed record CasinoButton(string Action, string TextId, string Key, Rectangle Rect, bool Enabled = true);

/// <summary>
/// Shared table chrome: chip rack, action buttons, bank readout, leave button, flash message.
/// Layout is in virtual pixels along the bottom rail.
/// </summary>
public sealed class CasinoChrome
{
    public const int ButtonW = 66;
    public const int ButtonH = 22;
    public const int RailY = 244;

    private static readonly Rectangle LeaveRect = new(6, 6, 58, 17);

    private readonly CasinoPainter _paint;
    private readonly CasinoText _text;
    private readonly IReadOnlyList<int> _chips;
    private string? _messageEn;
    private float _messageTimer;
    private float _pointerX = -1;
    private float _pointerY = -1;
    private bool _pointerActive;

    public CasinoChrome(CasinoPainter paint, CasinoText text, IReadOnlyList<int> chips)
    {
        _paint = paint;
        _text = text;
        _chips = chips;
    }

    public IReadOnlyList<int> Chips => _chips;
    public CasinoText Text => _text;
    public int SelectedChip { get; set; }
    public bool PointerActive => _pointerActive;
    public float PointerX => _pointerX;
    public float PointerY => _pointerY;

    public void Update(in PlayerIntent intent, float dt)
    {
        _pointerActive = intent.PointerActive;
        _pointerX = intent.PointerX;
        _pointerY = intent.PointerY;
        _messageTimer = Math.Max(0f, _messageTimer - dt);
    }

    public bool Hover(Rectangle r) =>
        _pointerActive && r.Contains((int)_pointerX, (int)_pointerY);

    public void Flash(string id, params object[] args)
    {
        _messageEn = _text.EnFormat(id, args);
        _messageTimer = 2.4f;
    }

    // ---------- Chip rack ----------

    public Rectangle ChipRect(int index) => new(10 + index * 25, RailY - 3, CasinoPainter.BigChip, CasinoPainter.BigChip);

    /// <summary>Chip index clicked this frame, or -1.</summary>
    public int ClickedChip(in PlayerIntent intent)
    {
        if (!intent.Click)
            return -1;
        for (var i = 0; i < _chips.Count; i++)
        {
            if (ChipRect(i).Contains((int)intent.PointerX, (int)intent.PointerY))
                return i;
        }

        return -1;
    }

    // ---------- Buttons ----------

    /// <summary>Right-aligned row of buttons on the rail.</summary>
    public static List<CasinoButton> Row(params (string Action, string TextId, string Key, bool Enabled)[] specs)
    {
        var list = new List<CasinoButton>();
        var x = Game1.VirtualWidth - 8 - specs.Length * (ButtonW + 4) + 4;
        foreach (var s in specs)
        {
            list.Add(new CasinoButton(s.Action, s.TextId, s.Key, new Rectangle(x, RailY, ButtonW, ButtonH), s.Enabled));
            x += ButtonW + 4;
        }

        return list;
    }

    /// <summary>Action of the enabled button clicked this frame, or null.</summary>
    public string? ClickedButton(in PlayerIntent intent, IReadOnlyList<CasinoButton> buttons)
    {
        if (!intent.Click)
            return null;
        foreach (var b in buttons)
        {
            if (b.Enabled && b.Rect.Contains((int)intent.PointerX, (int)intent.PointerY))
                return b.Action;
        }

        return null;
    }

    public bool LeaveClicked(in PlayerIntent intent) =>
        intent.Click && LeaveRect.Contains((int)intent.PointerX, (int)intent.PointerY);

    // ---------- Drawing ----------

    public void DrawPixels(SpriteBatch sb, IReadOnlyList<CasinoButton> buttons, bool chipsEnabled)
    {
        _paint.Button(sb, LeaveRect, true, Hover(LeaveRect));

        for (var i = 0; i < _chips.Count; i++)
        {
            var r = ChipRect(i);
            _paint.BigChipAt(sb, _chips[i], r.X, r.Y, i == SelectedChip, Hover(r), chipsEnabled);
        }

        foreach (var b in buttons)
            _paint.Button(sb, b.Rect, b.Enabled, b.Enabled && Hover(b.Rect));

        if (_messageTimer > 0f)
        {
            var w = 220;
            _paint.Panel(sb, new Rectangle((Game1.VirtualWidth - w) / 2, 214, w, 20), Palette.Named("pink"));
        }
    }

    public void DrawText(in UiText t, IReadOnlyList<CasinoButton> buttons, int displayBalance, bool chipsEnabled)
    {
        t.Draw($"{_text.En("leave")} · Esc", LeaveRect.Center.X, LeaveRect.Y + 4, 7f, Palette.Paper, TextAlign.Center);

        for (var i = 0; i < _chips.Count; i++)
        {
            var r = ChipRect(i);
            var lift = i == SelectedChip ? 3 : Hover(r) ? 1 : 0;
            var dark = _chips[i] >= 100 ? Palette.Gold : Palette.Named("ink");
            t.Draw(_chips[i].ToString(), r.Center.X, r.Y + 6.5f - lift, 6f, chipsEnabled ? dark : Palette.Fog, TextAlign.Center, shadow: false);
            t.Draw((i + 1).ToString(), r.Center.X, r.Bottom + 0.5f, 5f, Palette.Named("tan"), TextAlign.Center);
        }

        var bankX = ChipRect(_chips.Count - 1).Right + 12;
        t.Draw(_text.En("bank"), bankX, RailY + 1, 5.5f, Palette.Named("tan"));
        t.Draw($"$ {displayBalance}", bankX, RailY + 8, 10f, Palette.Gold);

        foreach (var b in buttons)
        {
            var color = b.Enabled ? Palette.Paper : Palette.Fog;
            t.Draw(_text.En(b.TextId), b.Rect.Center.X, b.Rect.Y + 6, 8f, color, TextAlign.Center);
            t.Draw(OpenSandbox2D.Core.Pad.PromptGlyphs.Show(b.Key), b.Rect.Right - 3, b.Rect.Y + 2, 4.5f, b.Enabled ? Palette.Gold : Palette.Fog, TextAlign.Right);
        }

        if (_messageTimer > 0f && _messageEn is not null)
        {
            var a = Math.Clamp(_messageTimer / 0.3f, 0f, 1f);
            t.Draw(_messageEn, Game1.VirtualWidth / 2f, 219, 6.5f, Palette.Named("pinklight") * a, TextAlign.Center);
        }
    }
}
