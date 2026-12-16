namespace OpenSandbox2D.Audio;

/// <summary>Renders an <see cref="SfxRecipe"/> to mono 16-bit PCM. Pure and deterministic.</summary>
public static class SfxSynth
{
    public const int SampleRate = 22050;

    public static short[] Render(SfxRecipe r, int sampleRate = SampleRate)
    {
        if (!string.IsNullOrWhiteSpace(r.Foley) && FoleySynth.TryRender(r, sampleRate, out var foleyMix))
            return Finish(foleyMix, r, sampleRate);

        var hits = 1 + Math.Max(0, r.Repeats);
        var total = r.Delay + r.Duration + (hits - 1) * r.RepeatDelay;
        var n = Math.Max(1, (int)(total * sampleRate));
        var mix = new float[n];

        for (var h = 0; h < hits; h++)
        {
            var offset = (int)((r.Delay + h * r.RepeatDelay) * sampleRate);
            var gain = MathF.Pow(r.RepeatGain, h);
            var pitchScale = r.RepeatPitchStep > 0f ? MathF.Pow(r.RepeatPitchStep, h) : 1f;
            RenderHit(r, mix, offset, gain, pitchScale, sampleRate, r.Seed + h * 7919);
        }

        return Finish(mix, r, sampleRate);
    }

    private static void RenderHit(SfxRecipe r, float[] mix, int offset, float gain, float pitchScale, int sr, int seed)
    {
        var len = Math.Min(mix.Length - offset, (int)(r.Duration * sr));
        if (len <= 0)
            return;

        var rng = (uint)(seed * 2654435761u) | 1u;
        var dt = 1f / sr;
        var attackTime = MathF.Max(0.0001f, r.Attack);
        var toneStart = r.ToneStart * pitchScale;
        var toneEnd = r.ToneEnd * pitchScale;
        var ringFreq = r.RingFreq * pitchScale;
        var ringFreq2 = r.RingFreq2 * pitchScale;
        float lp1 = 0f, lp2 = 0f, hpPrevIn = 0f, hpOut = 0f;
        float tailLp1 = 0f, tailLp2 = 0f;
        var tonePhase = 0f;
        var ringPhase = 0f;
        var ringPhase2 = 0f;
        var hpA = r.NoiseHighpass > 0f ? MathF.Exp(-2f * MathF.PI * r.NoiseHighpass / sr) : 0f;
        var tailA = OnePole(r.TailCutoff, sr);

        for (var i = 0; i < len; i++)
        {
            var t = i * dt;
            var attack = MathF.Min(1f, t / attackTime);
            var white = NextNoise(ref rng);
            var sample = 0f;

            if (r.NoiseAmp > 0f)
            {
                var cutoff = r.NoiseCutoffEnd + (r.NoiseCutoffStart - r.NoiseCutoffEnd) * MathF.Exp(-r.NoiseSweep * t);
                var a = OnePole(cutoff, sr);
                lp1 += a * (white - lp1);
                lp2 += a * (lp1 - lp2);
                var noise = lp2;
                if (hpA > 0f)
                {
                    hpOut = hpA * (hpOut + noise - hpPrevIn);
                    hpPrevIn = noise;
                    noise = hpOut;
                }

                sample += noise * r.NoiseAmp * MathF.Exp(-r.NoiseDecay * t) * 2.2f;
            }

            if (r.ToneAmp > 0f)
            {
                var f = toneEnd + (toneStart - toneEnd) * MathF.Exp(-r.ToneSweep * t);
                tonePhase += 2f * MathF.PI * f * dt;
                sample += MathF.Sin(tonePhase) * r.ToneAmp * MathF.Exp(-r.ToneDecay * t);
            }

            if (r.ClickAmp > 0f && t < r.ClickTime)
                sample += white * r.ClickAmp * (1f - t / r.ClickTime) * 1.5f;

            if (r.RingAmp > 0f)
            {
                ringPhase += 2f * MathF.PI * ringFreq * dt;
                var ring = MathF.Sin(ringPhase);
                if (ringFreq2 > 0f)
                {
                    ringPhase2 += 2f * MathF.PI * ringFreq2 * dt;
                    ring = ring * 0.6f + MathF.Sin(ringPhase2) * 0.4f;
                }

                sample += ring * r.RingAmp * MathF.Exp(-r.RingDecay * t);
            }

            if (r.TailAmp > 0f)
            {
                tailLp1 += tailA * (white - tailLp1);
                tailLp2 += tailA * (tailLp1 - tailLp2);
                sample += tailLp2 * r.TailAmp * MathF.Exp(-r.TailDecay * t) * 4f;
            }

            mix[offset + i] += sample * attack * gain;
        }
    }

    private static short[] Finish(float[] mix, SfxRecipe r, int sr)
    {
        var drive = MathF.Max(0.1f, r.Drive);
        var norm = MathF.Tanh(drive);
        var peak = 0f;
        for (var i = 0; i < mix.Length; i++)
        {
            mix[i] = MathF.Tanh(mix[i] * drive) / norm;
            peak = MathF.Max(peak, MathF.Abs(mix[i]));
        }

        var scale = peak > 1e-6f ? Math.Clamp(r.Volume, 0f, 1f) / peak : 0f;
        var fade = Math.Min(mix.Length, (int)(0.006f * sr));
        var pcm = new short[mix.Length];
        for (var i = 0; i < mix.Length; i++)
        {
            var v = mix[i] * scale;
            var fromEnd = mix.Length - 1 - i;
            if (fromEnd < fade)
                v *= fromEnd / (float)fade;
            pcm[i] = (short)Math.Clamp((int)MathF.Round(v * short.MaxValue), short.MinValue + 1, short.MaxValue);
        }

        return pcm;
    }

    public static byte[] ToBytes(short[] pcm)
    {
        var bytes = new byte[pcm.Length * 2];
        Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);
        if (!BitConverter.IsLittleEndian)
        {
            for (var i = 0; i < bytes.Length; i += 2)
                (bytes[i], bytes[i + 1]) = (bytes[i + 1], bytes[i]);
        }

        return bytes;
    }

    private static float OnePole(float cutoff, int sr) =>
        1f - MathF.Exp(-2f * MathF.PI * Math.Clamp(cutoff, 10f, sr * 0.45f) / sr);

    private static float NextNoise(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0xFFFFFF) / (float)0x800000 - 1f;
    }
}
