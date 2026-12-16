using System.Text.Json;

namespace OpenSandbox2D.Cutscene;

/// <summary>Loads data-driven cutscene scripts from JSON files in content/cutscenes/.</summary>
public sealed class CutsceneCatalog
{
    private readonly Dictionary<string, CutsceneScript> _byId = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, CutsceneScript> All => _byId;
    public int Count => _byId.Count;

    public void Register(CutsceneScript script)
    {
        _byId[script.Id] = script ?? throw new ArgumentNullException(nameof(script));
    }

    public bool TryGet(string id, out CutsceneScript script) =>
        _byId.TryGetValue(id, out script!);

    public static CutsceneCatalog LoadFromDirectory(string directory)
    {
        var catalog = new CutsceneCatalog();
        if (!Directory.Exists(directory))
            return catalog;

        foreach (var path in Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            catalog.Register(CutsceneLoader.LoadFromFile(path));
        }

        return catalog;
    }
}

public static class CutsceneLoader
{
    public static CutsceneScript LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Cutscene not found: {path}", path);

        return ParseJson(File.ReadAllText(path), Path.GetFileName(path));
    }

    public static CutsceneScript ParseJson(string json, string sourceName = "cutscene")
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{sourceName}: root must be a JSON object.");

        var id = RequireString(root, "id", sourceName);
        var skippable = GetBool(root, "skippable", true);
        var letterbox = GetBool(root, "letterbox", true);

        if (!root.TryGetProperty("steps", out var stepsEl) || stepsEl.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{sourceName} ({id}): missing 'steps' array.");

        var steps = ParseStepList(stepsEl, $"{sourceName}:{id}");
        return new CutsceneScript(id, steps, skippable, letterbox);
    }

    private static List<CutsceneStep> ParseStepList(JsonElement array, string context)
    {
        var list = new List<CutsceneStep>(array.GetArrayLength());
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            list.Add(ParseStep(el, $"{context}[{i}]"));
            i++;
        }

        return list;
    }

    private static CutsceneStep ParseStep(JsonElement el, string context)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{context}: step must be an object.");

        var type = RequireString(el, "type", context).ToLowerInvariant();
        return type switch
        {
            "load_map" => new LoadMapStep(
                RequireString(el, "map", context),
                GetNullableInt(el, "spawnX"),
                GetNullableInt(el, "spawnY"),
                GetNullableBool(el, "hidePlayer")),
            "camera" => new CameraStep(
                RequireFloat(el, "tileX", context),
                RequireFloat(el, "tileY", context),
                GetFloat(el, "duration", 0f),
                ParseEase(GetString(el, "ease"))),
            "release_camera" => new ReleaseCameraStep(),
            "fade" => new FadeStep(
                RequireFloat(el, "alpha", context),
                GetFloat(el, "duration", 0.35f)),
            "wait" => new WaitStep(RequireFloat(el, "duration", context)),
            "shake" => new ShakeStep(GetFloat(el, "intensity", 3f), GetFloat(el, "duration", 0.5f)),
            "flash" => new FlashStep(GetString(el, "color") ?? "white", GetFloat(el, "alpha", 0.8f), GetFloat(el, "duration", 0.35f)),
            "banner" => new BannerStep(
                GetString(el, "title") ?? "",
                GetString(el, "subtitle"),
                GetFloat(el, "duration", 0f)),
            "say" => new SayStep(
                GetString(el, "speakerId") ?? "",
                GetString(el, "speakerName") ?? "",
                RequireString(el, "en", context),
                GetString(el, "portrait"),
                GetFloat(el, "autoSeconds", 0f),
                GetString(el, "fallbackSpeakerId"),
                GetString(el, "fallbackSpeakerName"),
                GetString(el, "fallbackEn"),
                GetString(el, "fallbackPortrait")),
            "spawn_prop" => new SpawnPropStep(
                RequireString(el, "actorId", context),
                RequireString(el, "sprite", context),
                RequireFloat(el, "tileX", context),
                RequireFloat(el, "tileY", context),
                GetBool(el, "flipX", false),
                GetFloat(el, "sortOffsetY", 0f),
                GetBool(el, "emitSmoke", false),
                GetFloat(el, "smokeOffsetX", 0f),
                GetFloat(el, "smokeOffsetY", 0f),
                GetInt(el, "headlightDir", 0)),
            "move_prop" => new MovePropStep(
                RequireString(el, "actorId", context),
                RequireFloat(el, "toTileX", context),
                RequireFloat(el, "toTileY", context),
                GetFloat(el, "duration", 1f),
                ParseEase(GetString(el, "ease")),
                GetBool(el, "despawnAtEnd", false)),
            "despawn_prop" => new DespawnPropStep(RequireString(el, "actorId", context)),
            "hide_player" => new HidePlayerStep(GetBool(el, "hidden", true)),
            "move_player" => new MovePlayerStep(
                RequireFloat(el, "toTileX", context),
                RequireFloat(el, "toTileY", context),
                GetFloat(el, "duration", -1f),
                GetString(el, "facing"),
                GetNullableFloat(el, "fromTileX"),
                GetNullableFloat(el, "fromTileY"),
                GetString(el, "pace"),
                GetBool(el, "direct", false)),
            "move_npc" => new MoveNpcStep(
                RequireString(el, "npcId", context),
                RequireFloat(el, "toTileX", context),
                RequireFloat(el, "toTileY", context),
                GetFloat(el, "duration", -1f),
                GetString(el, "facing"),
                GetString(el, "pace"),
                GetBool(el, "direct", false)),
            "sfx" => new PlaySfxStep(
                RequireString(el, "sfx", context),
                GetFloat(el, "volume", 1f),
                GetFloat(el, "pitch", 0f)),
            "set_flag" => new SetFlagStep(
                RequireString(el, "flag", context),
                GetBool(el, "value", true)),
            "npc_gun" => new NpcGunStep(
                RequireString(el, "npcId", context),
                GetBool(el, "drawn", true),
                GetString(el, "aimNpc"),
                el.TryGetProperty("aimTileX", out var ax) && ax.ValueKind == JsonValueKind.Number ? ax.GetSingle() : null,
                el.TryGetProperty("aimTileY", out var ay) && ay.ValueKind == JsonValueKind.Number ? ay.GetSingle() : null),
            "shoot" => new ShootStep(
                RequireString(el, "from", context),
                RequireString(el, "target", context),
                GetString(el, "weapon"),
                GetString(el, "zone") ?? "head"),
            "music" => new MusicStep(
                RequireFloat(el, "volume", context),
                GetFloat(el, "fade", 1f)),
            "give_item" => new GiveItemStep(
                RequireString(el, "item", context),
                GetInt(el, "count", 1)),
            "set_time" => new SetTimeStep(
                RequireFloat(el, "hour", context),
                GetNullableInt(el, "day"),
                GetBool(el, "next", false)),
            "face_player" => new FacePlayerStep(RequireString(el, "facing", context)),
            "set_prop" => new SetPropStep(
                RequireString(el, "actorId", context),
                GetNullableBool(el, "emitSmoke"),
                GetNullableInt(el, "headlightDir")),
            "spawn_actor" => new SpawnActorStep(
                RequireString(el, "actorId", context),
                RequireString(el, "sprite", context),
                RequireFloat(el, "tileX", context),
                RequireFloat(el, "tileY", context),
                GetString(el, "facing") ?? "south",
                GetString(el, "npc")),
            "move_actor" => new MoveActorStep(
                RequireString(el, "actorId", context),
                RequireFloat(el, "toTileX", context),
                RequireFloat(el, "toTileY", context),
                GetFloat(el, "duration", -1f),
                GetString(el, "facing"),
                GetBool(el, "despawnAtEnd", false),
                GetString(el, "pace"),
                GetBool(el, "direct", false)),
            "face_actor" => new FaceActorStep(
                RequireString(el, "actorId", context),
                RequireString(el, "facing", context)),
            "despawn_actor" => new DespawnActorStep(RequireString(el, "actorId", context)),
            "dialogue" => new DialogueStep(
                RequireString(el, "dialogue", context),
                RequireString(el, "npcId", context)),
            "sequence" => new SequenceStep(RequireArray(el, "steps", context)),
            "if" => new IfFlagStep(RequireString(el, "flag", context), GetBool(el, "value", true), RequireArray(el, "steps", context),
                el.TryGetProperty("else", out _) ? RequireArray(el, "else", context) : new List<CutsceneStep>()),
            "parallel" => new ParallelStep(RequireArray(el, "branches", context)),
            _ => throw new InvalidDataException($"{context}: unknown cutscene step type '{type}'.")
        };
    }

    private static List<CutsceneStep> RequireArray(JsonElement el, string name, string context)
    {
        if (!el.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{context}: missing '{name}' array.");
        return ParseStepList(arr, $"{context}.{name}");
    }

    private static CutsceneEase ParseEase(string? raw) => (raw ?? "linear").ToLowerInvariant() switch
    {
        "ease_in" or "easein" or "in" => CutsceneEase.EaseIn,
        "ease_out" or "easeout" or "out" => CutsceneEase.EaseOut,
        "smooth" or "ease_in_out" or "smoothstep" => CutsceneEase.Smooth,
        _ => CutsceneEase.Linear
    };

    private static string RequireString(JsonElement el, string name, string context)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String)
            throw new InvalidDataException($"{context}: missing string '{name}'.");
        var val = prop.GetString();
        if (string.IsNullOrWhiteSpace(val))
            throw new InvalidDataException($"{context}: '{name}' cannot be empty.");
        return val;
    }

    private static string? GetString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;

    private static float RequireFloat(JsonElement el, string name, string context)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Number)
            throw new InvalidDataException($"{context}: missing number '{name}'.");
        return prop.GetSingle();
    }

    private static float GetFloat(JsonElement el, string name, float fallback) =>
        el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number ? prop.GetSingle() : fallback;

    private static float? GetNullableFloat(JsonElement el, string name) =>
        el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number ? prop.GetSingle() : null;

    private static int GetInt(JsonElement el, string name, int fallback) =>
        el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number ? prop.GetInt32() : fallback;

    private static int? GetNullableInt(JsonElement el, string name) =>
        el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number ? prop.GetInt32() : null;

    private static bool GetBool(JsonElement el, string name, bool fallback) =>
        el.TryGetProperty(name, out var prop) && (prop.ValueKind == JsonValueKind.True || prop.ValueKind == JsonValueKind.False)
            ? prop.GetBoolean()
            : fallback;

    private static bool? GetNullableBool(JsonElement el, string name) =>
        el.TryGetProperty(name, out var prop) && (prop.ValueKind == JsonValueKind.True || prop.ValueKind == JsonValueKind.False)
            ? prop.GetBoolean()
            : null;
}
