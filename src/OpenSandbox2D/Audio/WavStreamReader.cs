namespace OpenSandbox2D.Audio;

/// <summary>
/// Reads the 16-bit PCM of a WAV file in chunks, for streaming a long piece without holding it all in memory.
/// Pure: a <see cref="Stream"/> in, bytes out; the reader owns and disposes the stream.
/// </summary>
public sealed class WavStreamReader : IDisposable
{
    private const int HeaderProbeBytes = 64 * 1024;

    private readonly Stream _stream;
    private long _remaining;

    public WavPcm Format { get; }

    public bool AtEnd => _remaining <= 0;

    public WavStreamReader(Stream stream, string source)
    {
        _stream = stream;
        try
        {
            var head = new byte[(int)Math.Min(HeaderProbeBytes, stream.Length)];
            stream.ReadExactly(head);
            Format = WavPcm.ParseHeader(head, stream.Length, source);
            stream.Position = Format.DataOffset;
            _remaining = Format.DataLength;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public static WavStreamReader Open(string path) =>
        new(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024), Path.GetFileName(path));

    /// <summary>Fill <paramref name="buffer"/> with whole frames; returns the byte count, 0 at the end.</summary>
    public int Read(byte[] buffer)
    {
        var want = (int)Math.Min(buffer.Length, _remaining);
        want -= want % Format.BlockAlign;
        var got = 0;
        while (got < want)
        {
            var n = _stream.Read(buffer, got, want - got);
            if (n <= 0)
                break;
            got += n;
        }

        got -= got % Format.BlockAlign;
        _remaining = got == 0 ? 0 : _remaining - got;
        return got;
    }

    public void Dispose() => _stream.Dispose();
}
