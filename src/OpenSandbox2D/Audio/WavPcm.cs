using System.Buffers.Binary;

namespace OpenSandbox2D.Audio;

/// <summary>
/// The PCM inside a RIFF/WAVE file: format plus where the samples sit. Pure: reads bytes, never a device.
/// Only uncompressed 16-bit PCM (format 1, or WAVE_FORMAT_EXTENSIBLE carrying PCM) is accepted, mono or stereo.
/// </summary>
public readonly record struct WavPcm(int SampleRate, int Channels, int DataOffset, int DataLength)
{
    public int BlockAlign => Channels * 2;
    public float DurationSeconds => SampleRate <= 0 ? 0f : DataLength / (float)(SampleRate * BlockAlign);

    /// <summary>Byte range of the samples from <paramref name="startSeconds"/> to the end, frame-aligned.</summary>
    public (int Offset, int Length) From(float startSeconds)
    {
        var skip = (long)Math.Max(0f, startSeconds) * SampleRate * BlockAlign;
        skip += (long)((Math.Max(0f, startSeconds) % 1f) * SampleRate) * BlockAlign;
        skip -= skip % BlockAlign;
        if (skip >= DataLength)
            skip = 0;
        return (DataOffset + (int)skip, DataLength - (int)skip);
    }

    /// <summary>Apply a one-pole low-pass filter to interleaved 16-bit PCM samples.</summary>
    public void ApplyLowPass(Span<byte> samples, float cutoffHz)
    {
        if (cutoffHz is <= 0f || cutoffHz >= SampleRate / 2f)
            throw new ArgumentOutOfRangeException(nameof(cutoffHz), "Cutoff must be greater than 0 and below Nyquist.");
        if (samples.Length % BlockAlign != 0)
            throw new ArgumentException("Samples must contain complete PCM frames.", nameof(samples));

        var alpha = 1f - MathF.Exp(-2f * MathF.PI * cutoffHz / SampleRate);
        Span<float> previous = stackalloc float[Channels];
        for (var frame = 0; frame < samples.Length; frame += BlockAlign)
        {
            for (var channel = 0; channel < Channels; channel++)
            {
                var sampleOffset = frame + channel * sizeof(short);
                var input = BinaryPrimitives.ReadInt16LittleEndian(samples.Slice(sampleOffset, sizeof(short)));
                var filtered = previous[channel] + alpha * (input - previous[channel]);
                previous[channel] = filtered;
                var output = (short)Math.Clamp((int)MathF.Round(filtered), short.MinValue, short.MaxValue);
                BinaryPrimitives.WriteInt16LittleEndian(samples.Slice(sampleOffset, sizeof(short)), output);
            }
        }
    }

    public static WavPcm Parse(ReadOnlySpan<byte> file, string source) => ParseHeader(file, file.Length, source);

    /// <summary>
    /// Parse from the first bytes of a file that is <paramref name="totalLength"/> long (for streaming): the
    /// fmt and data chunk headers must lie inside <paramref name="file"/>, the samples may run past it.
    /// </summary>
    public static WavPcm ParseHeader(ReadOnlySpan<byte> file, long totalLength, string source)
    {
        if (file.Length < 12 || !Tag(file, 0, "RIFF") || !Tag(file, 8, "WAVE"))
            throw new InvalidDataException($"{source}: not a RIFF/WAVE file.");
        int? rate = null, channels = null;
        var pos = 12;
        while (pos + 8 <= file.Length)
        {
            var size = BitConverter.ToInt32(file.Slice(pos + 4, 4));
            if (size < 0)
                throw new InvalidDataException($"{source}: bad chunk size at {pos}.");
            var body = pos + 8;
            if (Tag(file, pos, "fmt "))
            {
                if (size < 16 || body + 16 > file.Length)
                    throw new InvalidDataException($"{source}: short fmt chunk.");
                var format = BitConverter.ToUInt16(file.Slice(body, 2));
                var ch = BitConverter.ToUInt16(file.Slice(body + 2, 2));
                var sr = BitConverter.ToInt32(file.Slice(body + 4, 4));
                var bits = BitConverter.ToUInt16(file.Slice(body + 14, 2));
                var pcm = format == 1 || (format == 0xFFFE && size >= 26 && body + 26 <= file.Length
                                                             && BitConverter.ToUInt16(file.Slice(body + 24, 2)) == 1);
                if (!pcm || bits != 16)
                    throw new InvalidDataException($"{source}: needs 16-bit PCM (format {format}, {bits}-bit). Export it as 16-bit PCM WAV.");
                if (ch is < 1 or > 2)
                    throw new InvalidDataException($"{source}: needs mono or stereo, not {ch} channels.");
                if (sr is < 8000 or > 48000)
                    throw new InvalidDataException($"{source}: sample rate {sr} Hz is out of range (8000–48000).");
                rate = sr;
                channels = ch;
            }
            else if (Tag(file, pos, "data"))
            {
                if (rate is null || channels is null)
                    throw new InvalidDataException($"{source}: data before fmt.");
                var len = (int)Math.Min(size, Math.Max(0L, totalLength - body));
                len -= len % (channels.Value * 2);
                if (len <= 0)
                    throw new InvalidDataException($"{source}: no samples.");
                return new WavPcm(rate.Value, channels.Value, body, len);
            }

            pos = body + size + (size & 1);
        }

        throw new InvalidDataException($"{source}: no data chunk.");
    }

    private static bool Tag(ReadOnlySpan<byte> s, int at, string tag) =>
        at + 4 <= s.Length && s[at] == tag[0] && s[at + 1] == tag[1] && s[at + 2] == tag[2] && s[at + 3] == tag[3];
}
