using System.Text.Json;

namespace OpenSandbox2D.Save;

/// <summary>What the slot list shows for one slot.</summary>
public readonly record struct SaveSlotInfo(int Slot, SaveData? Data, bool Corrupt)
{
    public bool IsEmpty => Data is null && !Corrupt;
}

/// <summary>
/// Save slots on disk: <c>root/slotN/save.json</c> plus that slot's furniture layouts (<c>decor_*.json</c>).
/// While playing, furniture autosaves into <c>root/session</c>; saving copies the session into a slot,
/// loading copies a slot back into the session. Pure C# with no MonoGame types.
/// </summary>
public sealed class SaveStore
{
    public const int SlotCount = 3;
    private const string SaveFile = "save.json";
    private const string DecorPattern = "decor_*.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _root;

    public SaveStore(string root)
    {
        _root = root;
        Directory.CreateDirectory(SessionDir);
    }

    /// <summary>Working folder for things that save as you play (furniture layouts).</summary>
    public string SessionDir => Path.Combine(_root, "session");

    public string SlotDir(int slot) => Path.Combine(_root, $"slot{Check(slot)}");

    public IReadOnlyList<SaveSlotInfo> List()
    {
        var list = new List<SaveSlotInfo>(SlotCount);
        for (var slot = 1; slot <= SlotCount; slot++)
        {
            var path = Path.Combine(SlotDir(slot), SaveFile);
            if (!File.Exists(path))
            {
                list.Add(new SaveSlotInfo(slot, null, false));
                continue;
            }

            var data = TryRead(slot);
            list.Add(new SaveSlotInfo(slot, data, data is null));
        }

        return list;
    }

    public SaveData? TryRead(int slot)
    {
        var path = Path.Combine(SlotDir(slot), SaveFile);
        if (!File.Exists(path))
            return null;
        try
        {
            var data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path), Json);
            if (data is null || data.Version < 1 || data.Version > SaveData.CurrentVersion ||
                string.IsNullOrWhiteSpace(data.MapId))
                return null;
            return data;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Write a slot atomically (temp file, then replace) and snapshot the session's furniture into it.</summary>
    public void Write(int slot, SaveData data)
    {
        var dir = SlotDir(slot);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, SaveFile);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, Json));
        File.Move(tmp, path, overwrite: true);

        ReplaceDecor(from: SessionDir, to: dir);
    }

    public void Delete(int slot)
    {
        var dir = SlotDir(slot);
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    /// <summary>Make the session match a slot's furniture (before playing a loaded game).</summary>
    public void LoadSessionFrom(int slot) => ReplaceDecor(from: SlotDir(slot), to: SessionDir);

    /// <summary>Empty the session (before a new game).</summary>
    public void ClearSession()
    {
        Directory.CreateDirectory(SessionDir);
        foreach (var f in Directory.GetFiles(SessionDir, DecorPattern))
            File.Delete(f);
    }

    /// <summary>Slot saved most recently, or null when every slot is empty.</summary>
    public int? MostRecentSlot() =>
        List().Where(s => s.Data is not null)
            .OrderByDescending(s => s.Data!.SavedAtUtc)
            .Select(s => (int?)s.Slot)
            .FirstOrDefault();

    public int? FirstEmptySlot() =>
        List().Where(s => s.IsEmpty).Select(s => (int?)s.Slot).FirstOrDefault();

    private static void ReplaceDecor(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(to, DecorPattern))
            File.Delete(f);
        if (!Directory.Exists(from))
            return;
        foreach (var f in Directory.GetFiles(from, DecorPattern))
            File.Copy(f, Path.Combine(to, Path.GetFileName(f)), overwrite: true);
    }

    private static int Check(int slot) =>
        slot is >= 1 and <= SlotCount ? slot : throw new ArgumentOutOfRangeException(nameof(slot));
}
