using System.Text.Json;

namespace OpenSandbox2D.Aquarium;

/// <summary>Aquarium exhibits, their species and UI labels (content/data/aquarium.json).</summary>
public sealed class AquariumCatalog
{
    private readonly Dictionary<string, SpeciesDef> _species;
    private readonly Dictionary<string, string> _text;

    private AquariumCatalog(
        IReadOnlyList<string> maps,
        Dictionary<string, SpeciesDef> species,
        IReadOnlyList<ExhibitDef> exhibits,
        Dictionary<string, string> text)
    {
        Maps = maps;
        _species = species;
        Exhibits = exhibits;
        _text = text;
    }

    public IReadOnlyList<string> Maps { get; }
    public IReadOnlyList<ExhibitDef> Exhibits { get; }
    public IReadOnlyDictionary<string, SpeciesDef> Species => _species;

    public bool OffersMap(string mapId) =>
        Maps.Any(m => string.Equals(m, mapId, StringComparison.OrdinalIgnoreCase));

    public bool TryGetByProp(string propId, out ExhibitDef exhibit)
    {
        foreach (var e in Exhibits)
        {
            if (string.Equals(e.Prop, propId, StringComparison.OrdinalIgnoreCase))
            {
                exhibit = e;
                return true;
            }
        }

        exhibit = null!;
        return false;
    }

    public ExhibitDef? Find(string id) =>
        Exhibits.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    public SpeciesDef SpeciesOf(string id) =>
        _species.TryGetValue(id, out var s) ? s : throw new KeyNotFoundException($"aquarium: unknown species '{id}'");

    /// <summary>UI label for <paramref name="key"/>, or the key itself when missing.</summary>
    public string Text(string key) => _text.TryGetValue(key, out var t) ? t : key;

    public static AquariumCatalog LoadFromFile(string path) =>
        Parse(File.ReadAllText(path), Path.GetFileName(path));

    public static AquariumCatalog Parse(string json, string source = "aquarium.json")
    {
        var dto = JsonSerializer.Deserialize<Dto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException($"{source}: empty.");

        var species = new Dictionary<string, SpeciesDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, s) in dto.Species ?? new())
            species[id] = ToSpecies(id, s, source);

        foreach (var s in species.Values)
        {
            if (s.Follow is { } f && !species.ContainsKey(f))
                throw new InvalidDataException($"{source}: species '{s.Id}' follows unknown species '{f}'.");
        }

        var exhibits = new List<ExhibitDef>();
        foreach (var e in dto.Exhibits ?? new())
        {
            var id = Require(e.Id, source, "exhibit id");
            var residents = new List<ResidentDef>();
            foreach (var r in e.Residents ?? new())
            {
                var sid = Require(r.Species, source, $"exhibit {id} resident species");
                if (!species.ContainsKey(sid))
                    throw new InvalidDataException($"{source}: exhibit '{id}' lists unknown species '{sid}'.");
                residents.Add(new ResidentDef(sid, Math.Max(0, r.Count), r.Names ?? new List<string>()));
            }

            var decor = (e.Decor ?? new()).Select(d => new DecorDef(
                Require(d.Sprite, source, $"exhibit {id} decor sprite"),
                Math.Clamp(d.X, 0f, 1f),
                Math.Clamp(d.Y, 0f, 1f),
                string.Equals(d.Layer, "front", StringComparison.OrdinalIgnoreCase) ? DecorLayer.Front : DecorLayer.Back,
                d.Flip)).ToList();

            OctopusDef? octopus = e.Octopus is { } o
                ? new OctopusDef(Require(o.En, source, $"exhibit {id} octopus en"), o.Name ?? "",
                    Math.Clamp(o.Den, 0.1f, 0.9f), Math.Clamp(o.Jar, 0.1f, 0.9f))
                : null;

            GardenEelDef? eels = null;
            if (e.GardenEels is { } ge)
            {
                var kinds = (ge.Kinds ?? new()).Select(k => new GardenEelKind(
                    Require(k.Look, source, $"exhibit {id} garden eel look"),
                    Require(k.En, source, $"exhibit {id} garden eel en"),
                    Math.Max(0, k.Count))).ToList();
                if (kinds.Sum(k => k.Count) == 0)
                    throw new InvalidDataException($"{source}: exhibit '{id}' has a garden eel colony with no eels.");
                eels = new GardenEelDef(kinds, ge.Names ?? new List<string>());
            }

            ElectricEelDef? electric = e.ElectricEel is { } ee
                ? new ElectricEelDef(Require(ee.En, source, $"exhibit {id} electric eel en"), ee.Name ?? "",
                    Math.Clamp(ee.Volts, 50f, 900f))
                : null;

            exhibits.Add(new ExhibitDef(
                id,
                Require(e.Prop, source, $"exhibit {id} prop"),
                string.IsNullOrWhiteSpace(e.Scene) ? "reef" : e.Scene!,
                Require(e.Name?.En, source, $"exhibit {id} name"),
                Require(e.Title?.En, source, $"exhibit {id} title"),
                e.Blurb?.En ?? "",
                residents,
                decor,
                octopus,
                eels,
                electric));
        }

        return new AquariumCatalog(
            dto.Maps ?? new List<string>(),
            species,
            exhibits,
            new Dictionary<string, string>(dto.Text ?? new(), StringComparer.OrdinalIgnoreCase));
    }

    private static SpeciesDef ToSpecies(string id, SpeciesDto s, string source)
    {
        var style = (s.Move ?? "hover").Trim().ToLowerInvariant() switch
        {
            "patrol" => SwimStyle.Patrol,
            "school" => SwimStyle.School,
            "hover" => SwimStyle.Hover,
            "drift" => SwimStyle.Drift,
            var other => throw new InvalidDataException($"{source}: species '{id}' has unknown move '{other}'.")
        };
        var band = s.Band is { Count: >= 2 } b ? (Math.Clamp(b[0], 0f, 1f), Math.Clamp(b[1], 0f, 1f)) : (0.2f, 0.8f);
        if (band.Item2 < band.Item1)
            band = (band.Item2, band.Item1);
        var home = s.Home is { Count: >= 3 } h ? (h[0], h[1], Math.Max(0f, h[2])) : (0f, 0f, 0f);
        return new SpeciesDef(
            id,
            Require(s.Sprite, source, $"species {id} sprite"),
            Require(s.En, source, $"species {id} en"),
            style,
            Math.Max(1f, s.Speed),
            Math.Max(0.05f, s.Turn),
            band.Item1,
            band.Item2,
            Math.Clamp(s.Layer, 0, 2),
            Math.Max(0f, s.Bend),
            Math.Clamp(s.Sweep, 0f, 0.6f),
            Math.Max(0f, s.Beat),
            Math.Max(4f, s.Spread),
            s.Swirl,
            string.IsNullOrWhiteSpace(s.Follow) ? null : s.Follow,
            home.Item1,
            home.Item2,
            home.Item3,
            s.Skittish,
            (s.Body ?? "fish").Trim().ToLowerInvariant() switch
            {
                "fish" => BodyKind.Fish,
                "jelly" => BodyKind.Jelly,
                "comb" => BodyKind.Comb,
                var other => throw new InvalidDataException($"{source}: species '{id}' has unknown body '{other}'.")
            },
            s.Glows);
    }

    private static string Require(string? value, string source, string what) =>
        string.IsNullOrWhiteSpace(value) ? throw new InvalidDataException($"{source}: {what} is required.") : value;

    private sealed class Dto
    {
        public List<string>? Maps { get; set; }
        public Dictionary<string, string>? Text { get; set; }
        public Dictionary<string, SpeciesDto>? Species { get; set; }
        public List<ExhibitDto>? Exhibits { get; set; }
    }

    private sealed class SpeciesDto
    {
        public string? Sprite { get; set; }
        public string? En { get; set; }
        public string? Move { get; set; }
        public string? Follow { get; set; }
        public float Speed { get; set; } = 20f;
        public float Turn { get; set; } = 1f;
        public List<float>? Band { get; set; }
        public int Layer { get; set; } = 1;
        public float Bend { get; set; }
        public float Sweep { get; set; }
        public float Beat { get; set; } = 1f;
        public float Spread { get; set; } = 24f;
        public float Swirl { get; set; }
        public List<float>? Home { get; set; }
        public bool Skittish { get; set; }
        public string? Body { get; set; }
        public bool Glows { get; set; }
    }

    private sealed class ExhibitDto
    {
        public string? Id { get; set; }
        public string? Prop { get; set; }
        public string? Scene { get; set; }
        public EnDto? Name { get; set; }
        public EnDto? Title { get; set; }
        public EnDto? Blurb { get; set; }
        public List<ResidentDto>? Residents { get; set; }
        public List<DecorDto>? Decor { get; set; }
        public OctopusDto? Octopus { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("garden_eels")]
        public GardenEelsDto? GardenEels { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("electric_eel")]
        public ElectricEelDto? ElectricEel { get; set; }
    }

    private sealed class GardenEelsDto
    {
        public List<GardenEelKindDto>? Kinds { get; set; }
        public List<string>? Names { get; set; }
    }

    private sealed class GardenEelKindDto
    {
        public string? Look { get; set; }
        public string? En { get; set; }
        public int Count { get; set; }
    }

    private sealed class ElectricEelDto
    {
        public string? En { get; set; }
        public string? Name { get; set; }
        public float Volts { get; set; } = 600f;
    }

    private sealed class EnDto
    {
        public string? En { get; set; }
    }

    private sealed class ResidentDto
    {
        public string? Species { get; set; }
        public int Count { get; set; } = 1;
        public List<string>? Names { get; set; }
    }

    private sealed class DecorDto
    {
        public string? Sprite { get; set; }
        public float X { get; set; }
        public float Y { get; set; } = 1f;
        public string? Layer { get; set; }
        public bool Flip { get; set; }
    }

    private sealed class OctopusDto
    {
        public string? En { get; set; }
        public string? Name { get; set; }
        public float Den { get; set; } = 0.7f;
        public float Jar { get; set; } = 0.2f;
    }
}
