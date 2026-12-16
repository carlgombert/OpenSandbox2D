namespace OpenSandbox2D.Audio;

/// <summary>
/// Renders seamless loopable mono 16-bit PCM beds from <see cref="AmbientRecipe"/>.
/// Uses exact loop-snapped harmonic/LFO cycles and equal-power circular crossfading on the noise
/// layer so loop boundaries have zero click or loudness dip. Pure and deterministic.
/// </summary>
public static class AmbientSynth
{
    public const int SampleRate = 22050;

    public static short[] Render(AmbientRecipe r, int sampleRate = SampleRate)
    {
        var duration = MathF.Max(1.0f, r.Duration);
        var n = Math.Max(sampleRate, (int)MathF.Round(duration * sampleRate));
        var fadeLen = Math.Min(n / 4, (int)(0.6f * sampleRate));
        var warmup = (int)(0.4f * sampleRate);

        var noiseBuf = r.NoiseAmp > 0f
            ? RenderSeamlessNoise(r, n, fadeLen, warmup, sampleRate)
            : new float[n];

        // Snap harmonic/pulse frequencies to exact integer cycles over N samples for phase continuity.
        var humCycles1 = MathF.Max(1f, MathF.Round(r.HumFreq * n / sampleRate));
        var humCycles2 = MathF.Max(1f, MathF.Round(r.HumFreq2 * n / sampleRate));
        var pulseCycles1 = MathF.Max(1f, MathF.Round(r.PulseFreq * n / sampleRate));
        var pulseCycles2 = MathF.Max(1f, MathF.Round(r.PulseFreq2 * n / sampleRate));
        var lfoCycles = Math.Max(1, r.LfoCycles);
        var pulseEnvCycles = Math.Max(1, r.PulseCycles);
        var sharpness = MathF.Max(1f, r.PulseSharpness);

        var mix = new float[n];
        var peak = 0f;
        for (var i = 0; i < n; i++)
        {
            var u = i / (float)n;
            var lfo = 0.5f - 0.5f * MathF.Cos(MathF.Tau * lfoCycles * u);
            var sample = 0f;

            if (r.NoiseAmp > 0f)
            {
                var depth = Math.Clamp(r.NoiseDepth, 0f, 0.9f);
                var gain = (1f - depth) + depth * lfo;
                sample += noiseBuf[i] * r.NoiseAmp * gain;
            }

            if (r.HumAmp > 0f)
            {
                var h = MathF.Sin(MathF.Tau * humCycles1 * u) * 0.72f;
                if (r.HumFreq2 > 0f)
                    h += MathF.Sin(MathF.Tau * humCycles2 * u) * 0.28f;
                sample += h * r.HumAmp * (0.9f + 0.1f * lfo);
            }

            if (r.PulseAmp > 0f)
            {
                // Periodic bursts (e.g. distant crickets: rhythmic chirps modulated by a slow wave).
                var burst = MathF.Pow(0.5f - 0.5f * MathF.Cos(MathF.Tau * pulseEnvCycles * u), sharpness);
                var slowGate = 0.35f + 0.65f * lfo;
                var tone = MathF.Sin(MathF.Tau * pulseCycles1 * u) * 0.6f;
                if (r.PulseFreq2 > 0f)
                    tone += MathF.Sin(MathF.Tau * pulseCycles2 * u) * 0.4f;
                sample += tone * burst * slowGate * r.PulseAmp;
            }

            mix[i] = sample;
            peak = MathF.Max(peak, MathF.Abs(sample));
        }

        var scale = peak > 1e-6f ? Math.Clamp(r.Volume, 0f, 1f) / peak : 0f;
        var pcm = new short[n];
        for (var i = 0; i < n; i++)
            pcm[i] = (short)Math.Clamp((int)MathF.Round(mix[i] * scale * short.MaxValue), short.MinValue + 1, short.MaxValue);

        return pcm;
    }

    private static float[] RenderSeamlessNoise(AmbientRecipe r, int n, int fadeLen, int warmup, int sr)
    {
        var total = warmup + n + fadeLen;
        var raw = new float[n + fadeLen];
        var rng = (uint)(r.Seed * 2654435761u) | 1u;
        var lfoCycles = Math.Max(1, r.LfoCycles);
        var hpA = r.NoiseHighpass > 0f ? MathF.Exp(-2f * MathF.PI * r.NoiseHighpass / sr) : 0f;
        float lp1 = 0f, lp2 = 0f, lp3 = 0f, hpPrevIn = 0f, hpOut = 0f;

        for (var k = 0; k < total; k++)
        {
            var loopIdx = (k - warmup) % n;
            if (loopIdx < 0)
                loopIdx += n;
            var u = loopIdx / (float)n;
            var lfo = 0.5f - 0.5f * MathF.Cos(MathF.Tau * lfoCycles * u);
            var cutoff = r.NoiseCutoffMin + (r.NoiseCutoffMax - r.NoiseCutoffMin) * lfo;
            var a = OnePole(cutoff, sr);

            var white = NextNoise(ref rng);
            // 3-pole gentle slope produces warm air/wind/water without white-noise harshness.
            lp1 += a * (white - lp1);
            lp2 += a * (lp1 - lp2);
            lp3 += a * (lp2 - lp3);
            var v = lp3;
            if (hpA > 0f)
            {
                hpOut = hpA * (hpOut + v - hpPrevIn);
                hpPrevIn = v;
                v = hpOut;
            }

            var outIdx = k - warmup;
            if (outIdx >= 0)
                raw[outIdx] = v;
        }

        // Equal-power crossfade the extra tail onto the head for a seamless loop.
        var looped = new float[n];
        Array.Copy(raw, 0, looped, 0, n);
        for (var i = 0; i < fadeLen; i++)
        {
            var t = i / (float)fadeLen;
            var headW = MathF.Sin(t * MathF.PI * 0.5f);
            var tailW = MathF.Cos(t * MathF.PI * 0.5f);
            looped[i] = raw[i] * headW + raw[n + i] * tailW;
        }

        return looped;
    }

    private static float OnePole(float cutoff, int sr) =>
        1f - MathF.Exp(-2f * MathF.PI * Math.Clamp(cutoff, 15f, sr * 0.45f) / sr);

    private static float NextNoise(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0xFFFFFF) / (float)0x800000 - 1f;
    }
}
