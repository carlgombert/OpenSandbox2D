using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static OpenSandbox2D.Ui.Aquarium.AquariumLayout;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// Full-screen view through an exhibit's glass. The animals swim on their own (<see cref="TankSim"/>
/// for the free swimmers, an <see cref="ITankFeature"/> each for the octopus, garden eels and
/// electric eel); point at one to see its name, click the glass to tap it, open Info for the
/// residents list, Leave or Esc to step back into the hall.
/// </summary>
public sealed class AquariumScreen
{
    private const float WarmUp = 12f;
    private const float Step = 1f / 30f;

    private readonly AquariumCatalog _catalog;
    private readonly SpriteFactory _sprites;
    private readonly UiPainter _paint;
    private readonly SwimmerPainter _swimmerPainter;
    private readonly OctopusPainter _octopusPainter;
    private readonly AquariumChrome _chrome;
    private readonly ISfxSink? _sfx;
    private readonly HashSet<string> _baked = new();
    private readonly List<Swimmer> _drawOrder = new();
    private readonly List<ITankFeature> _features = new();

    private ExhibitDef? _exhibit;
    private TankScene _scene;
    private Rectangle _glass;
    private TankSim? _tank;
    private TankFx? _fx;
    private bool _info;
    private int _opens;
    private bool _pointerActive;
    private float _pointerX;
    private float _pointerY;
    private Swimmer? _hover;
    private string? _hoverLabel;
    private Rectangle _hoverBounds;

    public AquariumScreen(AquariumCatalog catalog, SpriteFactory sprites, ISfxSink? sfx = null)
    {
        _catalog = catalog;
        _sprites = sprites;
        _sfx = sfx;
        _paint = new UiPainter(sprites);
        _swimmerPainter = new SwimmerPainter(sprites);
        _octopusPainter = new OctopusPainter(sprites);
        _chrome = new AquariumChrome(_paint, catalog);
    }

    public ExhibitDef? Exhibit => _exhibit;

    public void Open(ExhibitDef exhibit)
    {
        _exhibit = exhibit;
        _scene = SceneOf(exhibit.Scene);
        _glass = Glass(_scene);
        _info = false;
        _hover = null;
        _hoverLabel = null;
        // a different swim every visit, the same one for the same visit number (screenshots)
        var seed = (int)(StableHash.Of(exhibit.Id) & 0x7FFFFFFF) + _opens++ * 7919;

        var residents = exhibit.Residents
            .Where(r => r.Count > 0)
            .Select(r =>
            {
                var sp = _catalog.SpeciesOf(r.Species);
                return new TankResident(sp, r.Count, r.Names, _swimmerPainter.SizeOf(sp.Sprite));
            })
            .ToList();
        _tank = new TankSim(_glass.Width, _glass.Height, residents, seed);
        BuildFeatures(exhibit, seed);
        _fx = new TankFx(_scene, _glass.Width, _glass.Height, seed);

        // let everyone spread out so the tank is mid-swim when the view opens
        for (var t = 0f; t < WarmUp; t += Step)
            Advance(Step);
        _drawOrder.Clear();
        _drawOrder.AddRange(_tank.Swimmers.OrderBy(s => s.Species.Layer).ThenBy(s => s.Order));
        _sfx?.Play(WorldSfx.UiOpen);
    }

    private void BuildFeatures(ExhibitDef exhibit, int seed)
    {
        _features.Clear();
        float w = _glass.Width, h = _glass.Height;
        var floor = h - SandH(_scene);
        if (exhibit.Octopus is { } o)
            _features.Add(new OctopusFeature(new OctopusSim(w, h, floor + 4f, o.DenX * w, o.JarX * w, seed), _octopusPainter, o));
        // burrows start a little way into the sand so the bed reads as deep
        if (exhibit.GardenEels is { } eels)
            _features.Add(new GardenEelFeature(new GardenEelSim(w, h, floor + 12f, eels, seed), _sprites));
        if (exhibit.ElectricEel is { } eel)
            _features.Add(new ElectricEelFeature(new ElectricEelSim(w, h, floor + 4f, eel.MaxVolts, seed), eel, _catalog, _sprites, _glass));
    }

    /// <summary>Returns false when the player steps back from the glass.</summary>
    public bool Update(in PlayerIntent intent, float dt)
    {
        if (_exhibit is null)
            return false;
        var ui = UiInput.From(intent);
        _pointerActive = ui.Active;
        _pointerX = ui.X;
        _pointerY = ui.Y;

        if (intent.Cancel)
        {
            if (_info)
            {
                _info = false;
                _sfx?.Play(WorldSfx.UiClose);
                return true;
            }

            _sfx?.Play(WorldSfx.UiClose);
            return false;
        }

        if (ui.Clicked(LeaveRect))
        {
            _sfx?.Play(WorldSfx.UiClose);
            return false;
        }

        if (ui.Clicked(InfoRect) || intent.Confirm)
        {
            _info = !_info;
            _sfx?.Play(_info ? WorldSfx.PaperOpen : WorldSfx.PaperClose);
        }
        else if (ui.Click && _info && !_chrome.Card(_exhibit).Contains((int)ui.X, (int)ui.Y))
        {
            _info = false;
            _sfx?.Play(WorldSfx.PaperClose);
        }
        else if (ui.Click && !_info && InGlass(_scene, ui.X, ui.Y))
        {
            Tap(ui.X - _glass.X, ui.Y - _glass.Y);
        }

        Advance(dt);
        UpdateHover();
        return true;
    }

    private void Tap(float x, float y)
    {
        _tank?.Startle(x, y);
        foreach (var f in _features)
            f.Tap(x, y);
        _fx?.Tap(x, y);
        _sfx?.Play(WorldSfx.UiClick, volume: 0.8f, pitch: -0.55f);
    }

    private void Advance(float dt)
    {
        _tank?.Update(dt);
        foreach (var f in _features)
            f.Update(dt);
        _fx?.Update(dt);
    }

    private void UpdateHover()
    {
        _hover = null;
        _hoverLabel = null;
        if (!_pointerActive || _info || !InGlass(_scene, _pointerX, _pointerY))
            return;
        var tx = _pointerX - _glass.X;
        var ty = _pointerY - _glass.Y;
        foreach (var f in _features)
            f.Point(tx, ty);
        for (var i = _features.Count - 1; i >= 0; i--)
        {
            if (_features[i].HoverAt(tx, ty, out var bounds) is { } label)
            {
                _hoverLabel = label;
                _hoverBounds = bounds;
                return;
            }
        }

        // front-most first
        for (var i = _drawOrder.Count - 1; i >= 0; i--)
        {
            var s = _drawOrder[i];
            if (s.Contains(tx, ty, 1f))
            {
                _hover = s;
                return;
            }
        }
    }

    private string? HoverLabel() => _hoverLabel ?? _hover?.LabelEn;

    // ------------------------------------------------------------------ drawing

    public void DrawPixels(SpriteBatch sb)
    {
        if (_exhibit is null || _tank is null || _fx is null)
            return;
        var origin = _glass.Location;
        var pixel = _sprites.WhitePixel;

        sb.Draw(Baked("water", () => TankBackdrop.Water(_scene), _glass.Width, _glass.Height), origin.ToVector2(), Color.White);
        DrawDecor(sb, DecorLayer.Back);

        foreach (var s in _drawOrder)
        {
            if (s.Species.Layer == 0)
                _swimmerPainter.Draw(sb, s, origin, 0.55f);
        }

        _fx.DrawShafts(sb, pixel, origin);

        foreach (var s in _drawOrder)
        {
            if (s.Species.Layer == 1)
                _swimmerPainter.Draw(sb, s, origin);
        }

        foreach (var f in _features)
            f.DrawMiddle(sb, origin);

        foreach (var s in _drawOrder)
        {
            if (s.Species.Layer >= 2)
                _swimmerPainter.Draw(sb, s, origin);
        }

        DrawDecor(sb, DecorLayer.Front);
        foreach (var f in _features)
            f.DrawFront(sb, origin);
        _fx.DrawParticles(sb, pixel, origin);

        sb.Draw(Baked("gallery", () => TankBackdrop.Gallery(_scene), W, H), Vector2.Zero, Color.White);
        foreach (var f in _features)
            f.DrawGallery(sb);

        if (_hover is { } h)
        {
            var r = new Rectangle((int)(origin.X + h.X - h.Width / 2f) - 2, (int)(origin.Y + h.Y - h.Height / 2f) - 2, (int)h.Width + 4, (int)h.Height + 4);
            SwimmerPainter.Brackets(sb, pixel, Rectangle.Intersect(r, _glass), Palette.Named("ice") * 0.8f);
        }
        else if (_hoverLabel is not null)
        {
            var r = new Rectangle(origin.X + _hoverBounds.X, origin.Y + _hoverBounds.Y, _hoverBounds.Width, _hoverBounds.Height);
            SwimmerPainter.Brackets(sb, pixel, Rectangle.Intersect(r, _glass), Palette.Named("ice") * 0.8f);
        }

        var hoverInfo = _pointerActive && InfoRect.Contains((int)_pointerX, (int)_pointerY);
        var hoverLeave = _pointerActive && LeaveRect.Contains((int)_pointerX, (int)_pointerY);
        _chrome.DrawPixels(sb, _exhibit, hoverInfo, hoverLeave, _info);
    }

    public void DrawText(in UiText t)
    {
        if (_exhibit is null)
            return;
        foreach (var f in _features)
            f.DrawText(t);
        _chrome.DrawText(t, _exhibit, HoverLabel(), _info);
    }

    private void DrawDecor(SpriteBatch sb, DecorLayer layer)
    {
        foreach (var d in _exhibit!.Decor)
        {
            if (d.Layer != layer || !_sprites.TryGet(d.Sprite, out var tex))
                continue;
            var x = _glass.X + (int)MathF.Round(d.X * _glass.Width - tex.Width / 2f);
            var y = _glass.Y + (int)MathF.Round(d.Y * _glass.Height) - tex.Height;
            sb.Draw(tex, new Vector2(x, y), null, Color.White, 0f, Vector2.Zero, 1f,
                d.Flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }

    /// <summary>Scene textures are baked on first use and kept for the session.</summary>
    private Texture2D Baked(string part, Func<Color[]> build, int w, int h)
    {
        var name = $"aquarium_{part}_{_scene}";
        var tex = _sprites.GetCanvas(name, w, h);
        if (_baked.Add(name))
            tex.SetData(build());
        return tex;
    }

    // ------------------------------------------------------------------ harness

    /// <summary>Screenshot harness: <c>tap</c> taps the glass at the middle, <c>info</c> opens the card,
    /// <c>hover</c> points at the biggest animal; a number runs the tank that many more seconds.</summary>
    public void DebugStage(string step)
    {
        foreach (var part in step.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            if (float.TryParse(part, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var secs))
            {
                for (var t = 0f; t < secs; t += Step)
                    Advance(Step);
            }
            else if (part == "info")
            {
                _info = true;
            }
            else if (part == "tap")
            {
                var (x, y) = Focus() is { } f ? (Math.Min(f.X + 30f, _glass.Width - 4f), f.Y) : (_glass.Width / 2f, _glass.Height / 2f);
                Tap(x, y);
                for (var t = 0f; t < 0.25f; t += Step)
                    Advance(Step);
            }
            else if (part == "hover")
            {
                _pointerActive = true;
                if (Focus() is { } f)
                {
                    (_pointerX, _pointerY) = (_glass.X + f.X, _glass.Y + f.Y);
                }
                else if (_tank is not null)
                {
                    var big = _tank.Swimmers
                        .Where(s => s.Species.Layer > 0 && s.X > 20 && s.X < _glass.Width - 20)
                        .OrderByDescending(s => s.Width * s.Height)
                        .FirstOrDefault();
                    if (big is not null)
                        (_pointerX, _pointerY) = (_glass.X + big.X, _glass.Y + big.Y);
                }

                UpdateHover();
            }
        }
    }

    private Vector2? Focus()
    {
        foreach (var f in _features)
        {
            if (f.Focus is { } v)
                return v;
        }

        return null;
    }
}
