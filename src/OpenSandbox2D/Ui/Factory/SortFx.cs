using OpenSandbox2D.Factory;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>Short-lived feedback on the sorting line: items dropping into chutes, popups, flashes.</summary>
public sealed class SortFx
{
    public const float DropTime = 0.24f;
    public const float SlamTime = 0.3f;
    private const float PopupLife = 0.9f;

    public sealed class Drop
    {
        public required SortItemDef Def { get; init; }
        public required SortBin Bin { get; init; }
        public required float StartX { get; init; }
        public float T { get; set; }
    }

    public sealed class Popup
    {
        public required string Text { get; init; }
        public required float X { get; init; }
        public required float Y { get; init; }
        public required Color Color { get; init; }
        public float T { get; set; }
        public float Life => PopupLife;
    }

    private readonly List<Drop> _drops = new();
    private readonly List<Popup> _popups = new();
    private readonly float[] _binHit = new float[SortBins.Count];
    private readonly SortItemDef?[] _lastInto = new SortItemDef?[SortBins.Count];

    public IReadOnlyList<Drop> Drops => _drops;
    public IReadOnlyList<Popup> Popups => _popups;

    /// <summary>Seconds left on the red mistake flash.</summary>
    public float MistakeFlash { get; private set; }
    /// <summary>Seconds left on the multiplier badge pulse.</summary>
    public float MultiplierPulse { get; private set; }
    /// <summary>Memo rule to flash after a mistake, and for how long.</summary>
    public string? HighlightRuleId { get; private set; }
    public float HighlightTime { get; private set; }
    public string? Message { get; private set; }
    public float MessageTime { get; private set; }

    /// <summary>0..1 kick of a chute that just took an item (press ram, crate bump, skip rattle).</summary>
    public float BinKick(SortBin bin) => Math.Clamp(_binHit[(int)bin] / SlamTime, 0f, 1f);

    /// <summary>The item that last landed in <paramref name="bin"/> (drawn squashed under the press ram).</summary>
    public SortItemDef? LastInto(SortBin bin) => _lastInto[(int)bin];

    public void Clear()
    {
        _drops.Clear();
        _popups.Clear();
        Array.Clear(_binHit);
        Array.Clear(_lastInto);
        MistakeFlash = 0f;
        MultiplierPulse = 0f;
        HighlightRuleId = null;
        HighlightTime = 0f;
        Message = null;
        MessageTime = 0f;
    }

    public void AddDrop(SortItemDef def, SortBin bin, float startX) =>
        _drops.Add(new Drop { Def = def, Bin = bin, StartX = startX });

    public void AddPopup(string text, float x, float y, Color color) =>
        _popups.Add(new Popup { Text = text, X = x, Y = y, Color = color });

    public void Mistake(string ruleId, string message)
    {
        MistakeFlash = 0.35f;
        HighlightRuleId = ruleId;
        HighlightTime = 2.2f;
        Message = message;
        MessageTime = 2.6f;
    }

    public void PulseMultiplier() => MultiplierPulse = 0.6f;

    public void Update(float dt)
    {
        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            d.T += dt;
            if (d.T >= DropTime)
            {
                _binHit[(int)d.Bin] = SlamTime;
                _lastInto[(int)d.Bin] = d.Def;
                _drops.RemoveAt(i);
            }
        }

        for (var i = _popups.Count - 1; i >= 0; i--)
        {
            _popups[i].T += dt;
            if (_popups[i].T >= _popups[i].Life)
                _popups.RemoveAt(i);
        }

        for (var b = 0; b < _binHit.Length; b++)
            _binHit[b] = Math.Max(0f, _binHit[b] - dt);

        MistakeFlash = Math.Max(0f, MistakeFlash - dt);
        MultiplierPulse = Math.Max(0f, MultiplierPulse - dt);
        HighlightTime = Math.Max(0f, HighlightTime - dt);
        if (HighlightTime <= 0f)
            HighlightRuleId = null;
        MessageTime = Math.Max(0f, MessageTime - dt);
    }
}
