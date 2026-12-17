using System.Text;

namespace OpenSandbox2D.Arena;

/// <summary>
/// The folder of arena match recordings (one <c>.jsonl</c> file per match, under the user data folder).
/// Recording stops once the folder holds <see cref="MaxBytes"/>, so it never fills a disk unnoticed.
/// </summary>
public sealed class ArenaRecordingStore
{
    public const long DefaultMaxBytes = 2L * 1024 * 1024 * 1024;

    public ArenaRecordingStore(string directory, long maxBytes = DefaultMaxBytes)
    {
        Directory = directory;
        MaxBytes = maxBytes;
    }

    public string Directory { get; }
    public long MaxBytes { get; }

    public long UsedBytes()
    {
        if (!System.IO.Directory.Exists(Directory)) return 0;
        return new DirectoryInfo(Directory).EnumerateFiles("*.jsonl").Sum(f => f.Length);
    }

    /// <summary>Opens a new recording file, or returns null (with the reason) when the folder is full or unwritable.</summary>
    public TextWriter? TryCreate(ArenaMatchConfig config, DateTime startedLocal, out string pathOrReason)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            long used = UsedBytes();
            if (used >= MaxBytes)
            {
                pathOrReason = $"recordings folder is full ({used / (1024 * 1024)} MB of {MaxBytes / (1024 * 1024)} MB)";
                return null;
            }

            string stem = $"{startedLocal:yyyyMMdd-HHmmss}_{config.Mode}_{config.MapId}";
            string path = Path.Combine(Directory, stem + ".jsonl");
            for (int n = 2; File.Exists(path); n++)
                path = Path.Combine(Directory, $"{stem}_{n}.jsonl");

            var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            pathOrReason = path;
            return new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            pathOrReason = ex.Message;
            return null;
        }
    }
}
