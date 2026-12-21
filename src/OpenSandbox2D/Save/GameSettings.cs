using System.Text.Json;

namespace OpenSandbox2D.Save;

/// <summary>Player options, kept in <c>saves/settings.json</c> across games. Pure C#.</summary>
public sealed class GameSettings
{
    public const int MinScale = 2;
    public const int MaxScale = 4;

    public bool Fullscreen { get; set; }
    public int WindowScale { get; set; } = 3;
    /// <summary>Sound volume in tenths, 0..10.</summary>
    public int Volume { get; set; } = 8;
    /// <summary>Soundtrack volume in tenths, 0..10, on top of <see cref="Volume"/>.</summary>
    public int MusicVolume { get; set; } = 7;
    public bool AutosaveOnSleep { get; set; } = true;
    /// <summary>Whether the militia/wanted system runs in free play (story mode always keeps police off).</summary>
    public bool FreePlayPolice { get; set; } = true;

    public float VolumeLevel => Volume / 10f;
    public float MusicVolumeLevel => MusicVolume / 10f;

    public GameSettings Clamped()
    {
        WindowScale = Math.Clamp(WindowScale, MinScale, MaxScale);
        Volume = Math.Clamp(Volume, 0, 10);
        MusicVolume = Math.Clamp(MusicVolume, 0, 10);
        return this;
    }

    public static GameSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (s is not null)
                    return s.Clamped();
            }
        }
        catch (JsonException)
        {
        }
        catch (IOException)
        {
        }

        return new GameSettings();
    }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(Clamped(), new JsonSerializerOptions { WriteIndented = true }));
    }
}
