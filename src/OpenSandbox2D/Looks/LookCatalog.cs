using System.Text.Json;

namespace OpenSandbox2D.Looks;

/// <summary>
/// One choice in a look slot. Haircuts and outfits name sprite layers; hair colours and skins
/// carry a colour swap (palette name to palette name) applied to the composed sheet.
/// <paramref name="Price"/> is what the barber or clothes shop charges for it (0: free).
/// </summary>
public sealed record LookOption(
    string Id,
    string NameEn,
    string? Sprite = null,
    string? EdgeSprite = null,
    string? Swatch = null,
    IReadOnlyDictionary<string, string>? Remap = null,
    int Price = 0,
    bool SuppressHair = false)
{
    public IReadOnlyDictionary<string, string> Colors => Remap ?? EmptyRemap;

    private static readonly IReadOnlyDictionary<string, string> EmptyRemap = new Dictionary<string, string>();
}

/// <summary>player_looks.json: every haircut, hair colour, outfit and skin tone the player can pick.</summary>
public sealed class LookCatalog
{
    private readonly Dictionary<LookSlot, IReadOnlyList<LookOption>> _options;

    public PlayerAppearance Default { get; }

    private static readonly IReadOnlyList<LookOption> DefaultHeadgearList = new[]
    {
        new LookOption("none", "None")
    };

    public LookCatalog(
        IReadOnlyList<LookOption> haircuts,
        IReadOnlyList<LookOption> hairColors,
        IReadOnlyList<LookOption> outfits,
        IReadOnlyList<LookOption> skins,
        PlayerAppearance? fallback = null,
        IReadOnlyList<LookOption>? headgear = null)
    {
        var headList = headgear is { Count: > 0 } ? headgear : DefaultHeadgearList;
        _options = new Dictionary<LookSlot, IReadOnlyList<LookOption>>
        {
            [LookSlot.Haircut] = haircuts,
            [LookSlot.HairColor] = hairColors,
            [LookSlot.Outfit] = outfits,
            [LookSlot.Skin] = skins,
            [LookSlot.Headgear] = headList
        };
        foreach (var (slot, list) in _options)
        {
            if (list.Count == 0)
                throw new InvalidDataException($"player_looks.json: no {slot} options.");
            var dup = list.GroupBy(o => o.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (dup is not null)
                throw new InvalidDataException($"player_looks.json: {slot} '{dup.Key}' listed twice.");
        }

        var first = new PlayerAppearance(haircuts[0].Id, hairColors[0].Id, outfits[0].Id, skins[0].Id, headList[0].Id);
        Default = fallback is null ? first : Normalize(fallback, first);
    }

    public IReadOnlyList<LookOption> Options(LookSlot slot) => _options[slot];

    public int IndexOf(LookSlot slot, string id)
    {
        var list = _options[slot];
        for (var i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Id, id, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    /// <summary>The option chosen in <paramref name="slot"/>; unknown ids fall back to the default.</summary>
    public LookOption Selected(PlayerAppearance look, LookSlot slot)
    {
        var i = IndexOf(slot, look.Get(slot));
        return _options[slot][i >= 0 ? i : Math.Max(0, IndexOf(slot, Default.Get(slot)))];
    }

    /// <summary>Replace unknown ids (old saves, removed options) with the defaults.</summary>
    public PlayerAppearance Normalize(PlayerAppearance look) => Normalize(look, Default);

    private PlayerAppearance Normalize(PlayerAppearance look, PlayerAppearance fallback)
    {
        var result = look;
        foreach (var slot in Enum.GetValues<LookSlot>())
        {
            var i = IndexOf(slot, look.Get(slot));
            result = result.With(slot, i >= 0 ? _options[slot][i].Id : fallback.Get(slot));
        }

        return result;
    }

    /// <summary>Step the option in <paramref name="slot"/> forward or back, wrapping around.</summary>
    public PlayerAppearance Cycle(PlayerAppearance look, LookSlot slot, int delta)
    {
        var list = _options[slot];
        var i = IndexOf(slot, look.Get(slot));
        if (i < 0)
            i = Math.Max(0, IndexOf(slot, Default.Get(slot)));
        var next = ((i + delta) % list.Count + list.Count) % list.Count;
        return look.With(slot, list[next].Id);
    }

    /// <summary>A random look; <paramref name="pick"/> returns an index in [0, count).</summary>
    public PlayerAppearance Random(Func<int, int> pick) => new(
        Options(LookSlot.Haircut)[pick(Options(LookSlot.Haircut).Count)].Id,
        Options(LookSlot.HairColor)[pick(Options(LookSlot.HairColor).Count)].Id,
        Options(LookSlot.Outfit)[pick(Options(LookSlot.Outfit).Count)].Id,
        Options(LookSlot.Skin)[pick(Options(LookSlot.Skin).Count)].Id,
        Options(LookSlot.Headgear)[pick(Options(LookSlot.Headgear).Count)].Id);

    public static LookCatalog LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Player looks not found: {path}", path);
        return Parse(File.ReadAllText(path));
    }

    public static LookCatalog Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<CatalogDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("player_looks.json null.");

        static List<LookOption> Map(List<OptionDto>? list) =>
            (list ?? new List<OptionDto>())
            .Where(o => !string.IsNullOrWhiteSpace(o.Id))
            .Select(o => new LookOption(o.Id!, o.Name?.En ?? o.Id!, o.Sprite, o.Edge, o.Swatch, o.Remap, Math.Max(0, o.Price), o.SuppressHair))
            .ToList();

        PlayerAppearance? fallback = dto.Default is { } d
            ? new PlayerAppearance(d.Haircut ?? "", d.HairColor ?? "", d.Outfit ?? "", d.Skin ?? "", string.IsNullOrWhiteSpace(d.Headgear) ? "none" : d.Headgear!)
            : null;
        var headgear = Map(dto.Headgear);
        return new LookCatalog(Map(dto.Haircuts), Map(dto.HairColors), Map(dto.Outfits), Map(dto.Skins), fallback, headgear.Count > 0 ? headgear : null);
    }

    private sealed class CatalogDto
    {
        public DefaultDto? Default { get; set; }
        public List<OptionDto>? Haircuts { get; set; }
        public List<OptionDto>? HairColors { get; set; }
        public List<OptionDto>? Outfits { get; set; }
        public List<OptionDto>? Skins { get; set; }
        public List<OptionDto>? Headgear { get; set; }
    }

    private sealed class DefaultDto
    {
        public string? Haircut { get; set; }
        public string? HairColor { get; set; }
        public string? Outfit { get; set; }
        public string? Skin { get; set; }
        public string? Headgear { get; set; }
    }

    private sealed class OptionDto
    {
        public string? Id { get; set; }
        public TextDto? Name { get; set; }
        public string? Sprite { get; set; }
        public string? Edge { get; set; }
        public string? Swatch { get; set; }
        public Dictionary<string, string>? Remap { get; set; }
        public int Price { get; set; }
        public bool SuppressHair { get; set; }
    }

    private sealed class TextDto
    {
        public string? En { get; set; }
    }
}
