using System.Buffers.Binary;

namespace OpenSandbox2D.Net;

/// <summary>
/// Length-prefixed framing for the TCP stream: each frame is a 4-byte little-endian length and that many bytes.
/// Feed whatever the socket returned; complete frames come out in order. Pure.
/// </summary>
public sealed class FrameBuffer
{
    private readonly int _maxFrame;
    private byte[] _buf = new byte[4096];
    private int _len;

    public FrameBuffer(int maxFrame = NetProtocol.MaxFrameBytes) => _maxFrame = maxFrame;

    public static byte[] Wrap(byte[] payload)
    {
        var frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, payload.Length);
        Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);
        return frame;
    }

    /// <summary>Appends bytes and returns every frame now complete. Throws <see cref="InvalidDataException"/> on a bad length.</summary>
    public List<byte[]> Push(ReadOnlySpan<byte> data)
    {
        if (_len + data.Length > _buf.Length)
            Array.Resize(ref _buf, Math.Max(_buf.Length * 2, _len + data.Length));
        data.CopyTo(_buf.AsSpan(_len));
        _len += data.Length;

        var frames = new List<byte[]>();
        var pos = 0;
        while (_len - pos >= 4)
        {
            var size = BinaryPrimitives.ReadInt32LittleEndian(_buf.AsSpan(pos));
            if (size < 0 || size > _maxFrame)
                throw new InvalidDataException($"Frame length {size} out of range");
            if (_len - pos - 4 < size)
                break;
            frames.Add(_buf.AsSpan(pos + 4, size).ToArray());
            pos += 4 + size;
        }

        if (pos > 0)
        {
            Buffer.BlockCopy(_buf, pos, _buf, 0, _len - pos);
            _len -= pos;
        }

        return frames;
    }
}
