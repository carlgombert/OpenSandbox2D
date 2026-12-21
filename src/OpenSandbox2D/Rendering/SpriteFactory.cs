using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Rendering;

public sealed class SpriteFactory
{
    private readonly GraphicsDevice _device;
    private readonly Dictionary<string, Texture2D> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SpriteDef> _defs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CharacterDef> _characters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _characterTextures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CharacterDef> _winterCharacters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _winterTextures = new(StringComparer.OrdinalIgnoreCase);
    private Texture2D? _white;

    public SpriteFactory(GraphicsDevice device)
    {
        _device = device;
    }

    public Texture2D WhitePixel
    {
        get
        {
            if (_white is not null)
                return _white;

            _white = new Texture2D(_device, 1, 1);
            _white.SetData(new[] { Color.White });
            _cache["__white"] = _white;
            return _white;
        }
    }

    /// <summary>
    /// Named texture for procedural, palette-only art (felt, roulette wheel). Created once per name;
    /// callers fill it with <see cref="Texture2D.SetData{T}(T[])"/>.
    /// </summary>
    public Texture2D GetCanvas(string name, int width, int height)
    {
        if (_cache.TryGetValue(name, out var tex) && tex.Width == width && tex.Height == height)
            return tex;

        tex?.Dispose();
        tex = new Texture2D(_device, width, height);
        _cache[name] = tex;
        return tex;
    }

    public bool HasDef(string name) =>
        _defs.ContainsKey(name) || _characters.ContainsKey(name);

    public bool HasCharacter(string name) => _characters.ContainsKey(name);

    public IReadOnlyDictionary<string, SpriteDef> Defs => _defs;
    public IReadOnlyDictionary<string, CharacterDef> Characters => _characters;

    public void Register(SpriteDef def)
    {
        _defs[def.Id] = def;
        if (_cache.TryGetValue(def.Id, out var old) && old != _white)
        {
            old.Dispose();
            _cache.Remove(def.Id);
        }
    }

    public void Register(CharacterDef def)
    {
        _characters[def.Id] = def;
        if (_characterTextures.Remove(def.Id, out var old))
            old.Dispose();
        _winterCharacters.Remove(def.Id);
        if (_winterTextures.Remove(def.Id, out var oldWinter))
            oldWinter.Dispose();
        // the sheet and its hit-flash silhouette are also cached by name; drop both so they rebake
        _cache.Remove(def.Id);
        if (_cache.Remove(def.Id + "#silhouette", out var silhouette))
            silhouette.Dispose();
    }

    public void LoadDirectory(string directory, string searchPattern)
    {
        if (!Directory.Exists(directory))
            return;

        foreach (var path in Directory.EnumerateFiles(directory, searchPattern, SearchOption.TopDirectoryOnly)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            if (searchPattern.Contains("character", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".character.json", StringComparison.OrdinalIgnoreCase))
                Register(CharacterDef.LoadFromFile(path));
            else
                Register(SpriteDef.LoadFromFile(path));
        }
    }

    public Texture2D Get(string name)
    {
        if (_cache.TryGetValue(name, out var tex))
            return tex;

        if (_defs.TryGetValue(name, out var def))
        {
            tex = Bake(def);
            _cache[name] = tex;
            return tex;
        }

        // Character sheet: return full sheet (callers that need frames use TryGetCharacter).
        if (_characters.TryGetValue(name, out var character))
        {
            tex = BakeCharacter(character);
            _cache[name] = tex;
            return tex;
        }

        tex = CreatePlaceholder(name);
        _cache[name] = tex;
        return tex;
    }

    public bool TryGet(string name, out Texture2D texture)
    {
        if (_defs.ContainsKey(name) || _characters.ContainsKey(name) || _cache.ContainsKey(name))
        {
            texture = Get(name);
            return true;
        }

        texture = null!;
        return false;
    }

    public bool TryGetCharacter(string name, out CharacterDef def, out Texture2D texture)
    {
        if (_characters.TryGetValue(name, out def!))
        {
            if (!_characterTextures.TryGetValue(name, out texture!))
            {
                texture = BakeCharacter(def);
                _characterTextures[name] = texture;
                _cache[name] = texture;
            }

            return true;
        }

        def = null!;
        texture = null!;
        return false;
    }

    /// <summary>
    /// Returns a winter-coat variant of a civilian/NPC walk sheet when supported, falling back to the base sheet.
    /// </summary>
    public bool TryGetWinterCharacter(string name, out CharacterDef def, out Texture2D texture)
    {
        if (!SeasonNpcWardrobe.SupportsWinterCoat(name))
            return TryGetCharacter(name, out def, out texture);

        if (_winterCharacters.TryGetValue(name, out def!) && _winterTextures.TryGetValue(name, out texture!))
            return true;

        if (!_characters.TryGetValue(name, out var baseDef))
        {
            def = null!;
            texture = null!;
            return false;
        }

        def = SeasonNpcWardrobe.BuildWinterCoat(baseDef);
        texture = BakeCharacter(def);
        _winterCharacters[name] = def;
        _winterTextures[name] = texture;
        return true;
    }

    /// <summary>
    /// Character sheet with every opaque pixel set to palette white (hit flash). Same layout as the sheet,
    /// so the walk frame's source rect works on it; tint to recolor.
    /// </summary>
    public bool TryGetCharacterSilhouette(string name, out Texture2D texture)
    {
        var key = name + "#silhouette";
        if (_cache.TryGetValue(key, out texture!))
            return true;
        if (!_characters.TryGetValue(name, out var def))
            return false;

        var white = Palette.White;
        var pixels = new Color[def.Pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = def.Pixels[i].A > 0 ? white : Color.Transparent;
        texture = new Texture2D(_device, def.SheetWidth, def.SheetHeight);
        texture.SetData(pixels);
        _cache[key] = texture;
        return true;
    }

    private Texture2D Bake(SpriteDef def)
    {
        var tex = new Texture2D(_device, def.Width, def.Height);
        tex.SetData(def.Pixels);
        return tex;
    }

    private Texture2D BakeCharacter(CharacterDef def)
    {
        var tex = new Texture2D(_device, def.SheetWidth, def.SheetHeight);
        tex.SetData(def.Pixels);
        return tex;
    }

    private Texture2D CreatePlaceholder(string name)
    {
        var color = PlaceholderColor(name);
        var tex = new Texture2D(_device, 16, 16);
        var data = new Color[16 * 16];
        for (var i = 0; i < data.Length; i++)
            data[i] = color;
        tex.SetData(data);
        return tex;
    }

    private static Color PlaceholderColor(string name)
    {
        var hash = name.GetHashCode();
        var colors = Palette.All;
        var index = Math.Abs(hash) % colors.Count;
        return colors[index];
    }
}
