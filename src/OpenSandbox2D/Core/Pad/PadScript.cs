using System.Globalization;

namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Debug path for testing controller support without a controller: a timeline of synthetic pad states.
/// Steps are separated by ';' or ','. Examples:
/// <c>wait 1; down; down; a; shot</c>, <c>hold rt 0.5</c>, <c>stick l 1 0 0.4</c>, <c>trigger r 1 0.2</c>.
/// A bare button name presses it for one short tap.
/// </summary>
public sealed class PadScript
{
    private const float TapDown = 0.06f;
    private const float TapUp = 0.08f;

    private readonly List<Step> _steps;
    private int _index;
    private float _time;

    private readonly record struct Step(PadSnapshot State, float Seconds, bool Shot = false, string? Note = null);

    private PadScript(List<Step> steps) => _steps = steps;

    public bool Done => _index >= _steps.Count;

    public static bool TryParse(string text, out PadScript script, out string error)
    {
        var steps = new List<Step>();
        error = "";
        foreach (var raw in text.Split(new[] { ';', ',', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0)
                continue;
            var cmd = p[0].ToLowerInvariant();
            switch (cmd)
            {
                case "wait" when p.Length >= 2 && F(p[1], out var w):
                    steps.Add(new Step(PadSnapshot.Neutral, w));
                    break;
                case "shot":
                    steps.Add(new Step(PadSnapshot.Neutral, 0.05f, Shot: true));
                    break;
                case "press" when p.Length >= 2 && PadButtons.TryParse(p[1], out var pb):
                    AddTap(steps, pb);
                    break;
                case "hold" when p.Length >= 3 && PadButtons.TryParse(p[1], out var hb) && F(p[2], out var hs):
                    steps.Add(new Step(PadSnapshot.Neutral.With(hb), hs));
                    steps.Add(new Step(PadSnapshot.Neutral, TapUp));
                    break;
                case "stick" when p.Length >= 5 && F(p[2], out var sx) && F(p[3], out var sy) && F(p[4], out var ss):
                {
                    var right = p[1].StartsWith("r", StringComparison.OrdinalIgnoreCase);
                    var st = right
                        ? PadSnapshot.Neutral with { RightX = sx, RightY = sy }
                        : PadSnapshot.Neutral with { LeftX = sx, LeftY = sy };
                    steps.Add(new Step(st, ss));
                    break;
                }
                case "trigger" when p.Length >= 4 && F(p[2], out var tv) && F(p[3], out var ts):
                {
                    var right = p[1].StartsWith("r", StringComparison.OrdinalIgnoreCase);
                    var st = right
                        ? PadSnapshot.Neutral with { RightTrigger = tv }
                        : PadSnapshot.Neutral with { LeftTrigger = tv };
                    steps.Add(new Step(st, ts));
                    break;
                }
                default:
                    if (p.Length == 1 && PadButtons.TryParse(cmd, out var bare))
                    {
                        AddTap(steps, bare);
                        break;
                    }

                    script = new PadScript(new List<Step>());
                    error = $"bad pad step '{raw.Trim()}'";
                    return false;
            }
        }

        script = new PadScript(steps);
        if (steps.Count == 0)
        {
            error = "empty pad script";
            return false;
        }

        return true;
    }

    private static void AddTap(List<Step> steps, PadButton b)
    {
        steps.Add(new Step(PadSnapshot.Neutral.With(b), TapDown));
        steps.Add(new Step(PadSnapshot.Neutral, TapUp));
    }

    private static bool F(string s, out float v) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    /// <summary>
    /// Advances by <paramref name="dt"/> and returns the synthetic state for this frame (null when the
    /// script has finished). <paramref name="shot"/> is true on the frame a "shot" step begins.
    /// </summary>
    public PadSnapshot? Advance(float dt, out bool shot)
    {
        shot = false;
        if (Done)
            return null;
        var step = _steps[_index];
        if (_time == 0f && step.Shot)
            shot = true;
        _time += dt;
        if (_time >= step.Seconds)
        {
            _index++;
            _time = 0f;
        }

        return step.State;
    }
}
