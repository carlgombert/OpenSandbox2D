namespace OpenSandbox2D.Audio;

/// <summary>
/// Physical-modeling procedural Foley synthesizer for organic multi-stage sounds (footsteps,
/// wooden doors, Soviet diesel train rolling/brakes/horn). Pure C#, deterministic, no MonoGame types.
/// </summary>
public static class FoleySynth
{
    public static bool TryRender(SfxRecipe r, int sr, out float[] mix)
    {
        var n = Math.Max(1, (int)(MathF.Max(0.05f, r.Duration) * sr));
        mix = new float[n];
        var rng = (uint)(r.Seed * 2654435761u) | 1u;

        switch (r.Foley?.ToLowerInvariant())
        {
            case "footstep_stone":
                RenderFootstepStone(mix, sr, ref rng);
                return true;
            case "footstep_wood":
                RenderFootstepWood(mix, sr, ref rng);
                return true;
            case "footstep_grass":
                RenderFootstepGrass(mix, sr, ref rng);
                return true;
            case "footstep_gravel":
                RenderFootstepGravel(mix, sr, ref rng);
                return true;
            case "footstep_carpet":
                RenderFootstepCarpet(mix, sr, ref rng);
                return true;
            case "footstep_mud":
                RenderFootstepMud(mix, sr, ref rng);
                return true;
            case "door_open":
                RenderDoorOpen(mix, sr, ref rng);
                return true;
            case "train_chug":
                RenderTrainChug(mix, sr, ref rng);
                return true;
            case "train_brake":
                RenderTrainBrake(mix, sr, ref rng);
                return true;
            case "train_horn":
                RenderTrainHorn(mix, sr, ref rng);
                return true;
            case "police_whistle":
                RenderPoliceWhistle(mix, sr, ref rng);
                return true;
            case "police_siren":
                RenderPoliceSiren(mix, sr, ref rng);
                return true;
            case "thunder_near":
                RenderThunder(mix, sr, close: true, ref rng);
                return true;
            case "thunder_far":
                RenderThunder(mix, sr, close: false, ref rng);
                return true;
            default:
                return false;
        }
    }

    // ---------------- Footsteps ----------------

    private static void RenderFootstepStone(float[] mix, int sr, ref uint rng)
    {
        // Heel tap: damped concrete/leather modes (no sine-drum sweep).
        var jit = 1f + NextSigned(ref rng) * 0.08f;
        AddModalBurst(mix, sr, 0.002f, 0.0045f, 0.72f, 240f * jit, 2.2f, 0.032f, ref rng);
        AddModalBurst(mix, sr, 0.002f, 0.0035f, 0.65f, 690f * jit, 2.8f, 0.022f, ref rng);
        AddModalBurst(mix, sr, 0.002f, 0.0025f, 0.42f, 1680f * jit, 3.2f, 0.015f, ref rng);
        // Subtle gritty sole micro-scuff on toe roll.
        AddPinkBandBurst(mix, sr, 0.030f, 0.048f, 0.30f, 1150f * jit, 1.4f, ref rng);
        AddModalBurst(mix, sr, 0.034f, 0.004f, 0.24f, 340f * jit, 2.0f, 0.024f, ref rng);
    }

    private static void RenderFootstepWood(float[] mix, int sr, ref uint rng)
    {
        // Damped hollow plank impact (low-Q modal wood body, fast decay so it reads as floorboards, not marimba).
        var jit = 1f + NextSigned(ref rng) * 0.07f;
        AddModalBurst(mix, sr, 0.002f, 0.006f, 0.95f, 128f * jit, 3.2f, 0.055f, ref rng);
        AddModalBurst(mix, sr, 0.002f, 0.005f, 0.55f, 260f * jit, 3.6f, 0.036f, ref rng);
        AddModalBurst(mix, sr, 0.002f, 0.0035f, 0.30f, 540f * jit, 3.0f, 0.022f, ref rng);
        // Soft leather sole press + faint board settle on toe roll.
        AddPinkBandBurst(mix, sr, 0.004f, 0.026f, 0.28f, 820f, 1.3f, ref rng);
        AddModalBurst(mix, sr, 0.038f, 0.005f, 0.28f, 148f * jit, 2.6f, 0.035f, ref rng);
        AddPinkBandBurst(mix, sr, 0.036f, 0.042f, 0.20f, 950f, 1.5f, ref rng);
    }

    private static void RenderFootstepGrass(float[] mix, int sr, ref uint rng)
    {
        // Soft two-phase foliage brush (pink-tilted so it sounds leafy, never like radio static).
        var jit = 1f + NextSigned(ref rng) * 0.1f;
        AddPinkBandBurst(mix, sr, 0.004f, 0.055f, 0.55f, 1550f * jit, 1.1f, ref rng);
        AddPinkBandBurst(mix, sr, 0.004f, 0.045f, 0.30f, 2850f * jit, 1.4f, ref rng);
        // Soft earth weight under heel.
        AddPinkBandBurst(mix, sr, 0.002f, 0.038f, 0.42f, 180f, 0.9f, ref rng);
        // Trailing blade swish as toe lifts.
        AddPinkBandBurst(mix, sr, 0.044f, 0.068f, 0.44f, 1950f * jit, 1.3f, ref rng);
    }

    private static void RenderFootstepGravel(float[] mix, int sr, ref uint rng)
    {
        // Soft packed dirt weight underneath.
        AddPinkBandBurst(mix, sr, 0.002f, 0.045f, 0.45f, 210f, 1.0f, ref rng);
        // Granular pebble crunch: 16 discrete micro-grains across heel strike and toe push-off.
        for (var g = 0; g < 16; g++)
        {
            var isToe = g >= 10;
            var start = isToe
                ? 0.038f + NextUnit(ref rng) * 0.048f
                : 0.002f + NextUnit(ref rng) * 0.034f;
            var dur = 0.005f + NextUnit(ref rng) * 0.009f;
            var freq = 1100f + NextUnit(ref rng) * 3400f;
            var amp = (isToe ? 0.34f : 0.52f) * (0.55f + NextUnit(ref rng) * 0.45f);
            AddPinkBandBurst(mix, sr, start, dur, amp, freq, 2.6f, ref rng);
        }
    }

    private static void RenderFootstepCarpet(float[] mix, int sr, ref uint rng)
    {
        // Warm muffled fabric compression, heel then toe.
        var jit = 1f + NextSigned(ref rng) * 0.08f;
        AddPinkBandBurst(mix, sr, 0.002f, 0.048f, 0.85f, 165f * jit, 0.9f, ref rng);
        AddPinkBandBurst(mix, sr, 0.005f, 0.042f, 0.32f, 520f * jit, 1.2f, ref rng);
        AddPinkBandBurst(mix, sr, 0.038f, 0.045f, 0.45f, 210f * jit, 1.0f, ref rng);
    }

    private static void RenderFootstepMud(float[] mix, int sr, ref uint rng)
    {
        // Grounded wet mud: heavy damp heel sink + narrow resonant wet suction peel (no cartoon sine bloops).
        var jit = 1f + NextSigned(ref rng) * 0.08f;
        AddPinkBandBurst(mix, sr, 0.002f, 0.055f, 0.85f, 220f * jit, 1.1f, ref rng);
        AddModalBurst(mix, sr, 0.004f, 0.006f, 0.45f, 340f * jit, 2.2f, 0.032f, ref rng);
        // Wet suction peel as boot lifts: scattered tight high-Q wet noise bursts.
        for (var b = 0; b < 7; b++)
        {
            var start = 0.026f + b * 0.015f + NextUnit(ref rng) * 0.006f;
            var dur = 0.010f + NextUnit(ref rng) * 0.012f;
            var freq = 520f + b * 140f + NextUnit(ref rng) * 280f;
            var amp = (0.38f + 0.16f * (b / 7f)) * (0.7f + NextUnit(ref rng) * 0.3f);
            AddPinkBandBurst(mix, sr, start, dur, amp, freq, 4.2f, ref rng);
        }
    }

    // ---------------- Wooden Door ----------------

    private static void RenderDoorOpen(float[] mix, int sr, ref uint rng)
    {
        var jit = 1f + NextSigned(ref rng) * 0.05f;

        // Stage 1 (0.005 - 0.085s): dry mechanical door handle press + metal latch retract.
        AddDryLatchClick(mix, sr, 0.005f, 0.030f, 0.72f, 320f * jit, 1.8f, 1480f * jit, 2.1f, ref rng);
        AddDryLatchClick(mix, sr, 0.050f, 0.034f, 0.88f, 680f * jit, 2.0f, 2380f * jit, 2.4f, ref rng);

        // Stage 2 (0.085 - 0.255s): soft hollow door-panel air swing (zero synthetic squeak).
        AddPinkBandBurst(mix, sr, 0.085f, 0.175f, 0.22f, 250f * jit, 0.85f, ref rng);

        // Stage 3 (0.275 - 0.45s): heavy hollow wooden slab shutting into the jamb + latch catching.
        AddDoorWoodClose(mix, sr, 0.272f, 1.00f, 94f * jit, ref rng);
        AddDryLatchClick(mix, sr, 0.308f, 0.028f, 0.54f, 920f * jit, 2.2f, 2180f * jit, 2.4f, ref rng);
    }

    private static void AddDryLatchClick(
        float[] mix, int sr, float tSec, float durSec, float amp,
        float f1, float q1, float f2, float q2, ref uint rng)
    {
        var start = (int)(tSec * sr);
        var len = Math.Min(mix.Length - start, Math.Max(8, (int)(durSec * sr)));
        if (len <= 0)
            return;

        var bp1 = Biquad.Bandpass(f1, q1, sr);
        var bp2 = Biquad.Bandpass(f2, q2, sr);
        var imp = Math.Max(2, (int)(0.0022f * sr));
        var dt = 1f / sr;
        var decay = MathF.Max(0.004f, durSec * 0.28f);

        for (var i = 0; i < len; i++)
        {
            var t = i * dt;
            var exc = i < imp
                ? MathF.Sin(MathF.PI * (i / (float)imp)) * (0.45f + 0.55f * NextSigned(ref rng))
                : NextSigned(ref rng) * MathF.Exp(-260f * t) * 0.28f;
            var env = MathF.Exp(-t / decay);
            mix[start + i] += (bp1.Process(exc) * 0.65f + bp2.Process(exc) * 0.55f) * env * amp;
        }
    }

    private static void AddDoorWoodClose(float[] mix, int sr, float tSec, float amp, float baseHz, ref uint rng)
    {
        var start = (int)(tSec * sr);
        var len = Math.Min(mix.Length - start, (int)(0.19f * sr));
        if (len <= 0)
            return;

        var bp1 = Biquad.Bandpass(baseHz, 2.2f, sr);
        var bp2 = Biquad.Bandpass(baseHz * 2.08f, 2.6f, sr);
        var bp3 = Biquad.Bandpass(baseHz * 4.1f, 2.8f, sr);
        var lp = Biquad.Lowpass(420f, 0.8f, sr);
        var pink = new PinkNoise();
        var imp = (int)(0.007f * sr);
        var dt = 1f / sr;

        for (var i = 0; i < len; i++)
        {
            var t = i * dt;
            var strike = i < imp
                ? MathF.Sin(MathF.PI * (i / (float)imp)) * (0.6f + 0.4f * NextSigned(ref rng))
                : 0f;
            var pn = pink.Next(ref rng) * MathF.Exp(-42f * t) * 0.45f;
            var exc = strike + pn;
            var v = bp1.Process(exc) * 1.15f * MathF.Exp(-18f * t)
                  + bp2.Process(exc) * 0.68f * MathF.Exp(-28f * t)
                  + bp3.Process(exc) * 0.34f * MathF.Exp(-46f * t)
                  + lp.Process(strike) * 0.75f * MathF.Exp(-26f * t);
            mix[start + i] += v * amp;
        }
    }

    // ---------------- Soviet Diesel Train ----------------

    private static void RenderTrainChug(float[] mix, int sr, ref uint rng)
    {
        var n = mix.Length;
        var dt = 1f / sr;
        var dur = n * dt;

        // 1) Continuous heavy diesel locomotive chug + steel-wheel rail rolling bed.
        var rollLow = Biquad.Bandpass(150f, 0.9f, sr);
        var rollMid = Biquad.Bandpass(420f, 1.2f, sr);
        var hissBp = Biquad.Bandpass(1150f, 1.4f, sr);
        var pink = new PinkNoise();
        var p1 = 0f;
        var p2 = 0f;
        var p3 = 0f;
        for (var i = 0; i < n; i++)
        {
            var t = i * dt;
            var u = t / dur;
            var env = SmoothWindow(u, 0.14f, 0.34f);
            var dieselPulse = 0.68f + 0.32f * MathF.Sin(MathF.Tau * 6.0f * t);
            p1 += MathF.Tau * 44f * dt;
            p2 += MathF.Tau * 66f * dt;
            p3 += MathF.Tau * 88f * dt;
            var diesel = (MathF.Sin(p1) * 0.56f + MathF.Sin(p2) * 0.28f + MathF.Sin(p3) * 0.16f) * dieselPulse;
            var pn = pink.Next(ref rng);
            var roll = rollLow.Process(pn) * 0.72f + rollMid.Process(pn) * 0.40f + hissBp.Process(pn) * 0.14f;
            mix[i] += (diesel * 0.50f + roll * 0.58f) * env;
        }

        // 2) Iconic Russian jointed-rail "ka-CLACK ... ka-CLACK" (heavy iron wheel impacts).
        AddRailClack(mix, sr, 0.050f, 0.96f, 1.00f, ref rng);
        AddRailClack(mix, sr, 0.190f, 0.82f, 1.06f, ref rng);
        if (dur > 0.60f)
        {
            AddRailClack(mix, sr, 0.455f, 0.56f, 0.94f, ref rng);
            AddRailClack(mix, sr, 0.595f, 0.46f, 1.01f, ref rng);
        }
    }

    private static void AddRailClack(float[] mix, int sr, float time, float gain, float pitchScale, ref uint rng)
    {
        // Heavy iron wheel striking steel rail gap: deep bogie thump + warm damped steel clack (no tinny ring).
        AddModalBurst(mix, sr, time, 0.008f, 0.88f * gain, 118f * pitchScale, 2.5f, 0.080f, ref rng);
        AddModalBurst(mix, sr, time, 0.0045f, 0.65f * gain, 410f * pitchScale, 4.2f, 0.044f, ref rng);
        AddModalBurst(mix, sr, time, 0.003f, 0.46f * gain, 1080f * pitchScale, 4.8f, 0.028f, ref rng);
        AddModalBurst(mix, sr, time, 0.002f, 0.24f * gain, 1820f * pitchScale, 4.5f, 0.018f, ref rng);
        AddPinkBandBurst(mix, sr, time, 0.028f, 0.42f * gain, 1350f * pitchScale, 1.4f, ref rng);
    }

    private static void RenderTrainBrake(float[] mix, int sr, ref uint rng)
    {
        var n = mix.Length;
        var dt = 1f / sr;
        var dur = n * dt;

        // 1) Pneumatic air-brake hiss (smooth valve swell + long pressurized exhale).
        var airBp = Biquad.Bandpass(1850f, 0.85f, sr);
        var airLow = Biquad.Bandpass(540f, 1.0f, sr);
        var pink = new PinkNoise();
        // 2) Authentic steel brake-shoe flange squeal: 3 detuned resonators gliding gently down as train stops.
        var ph1 = 0f;
        var ph2 = 0f;
        var ph3 = 0f;
        var gritLp = 0f;
        var rumblePh = 0f;

        for (var i = 0; i < n; i++)
        {
            var t = i * dt;
            var u = t / dur;

            // Compressed air release swells quickly then exhales smoothly.
            var airEnv = MathF.Min(1f, t / 0.07f) * MathF.Exp(-2.2f * MathF.Max(0f, t - 0.07f));
            var pn = pink.Next(ref rng);
            var air = (airBp.Process(pn) * 0.78f + airLow.Process(pn) * 0.42f) * airEnv;

            // Gritty brake squeal peaks mid-braking and fades before full stop.
            var squealEnv = SmoothWindow(Math.Clamp((u - 0.06f) / 0.72f, 0f, 1f), 0.2f, 0.45f);
            var glide = 1f - 0.20f * u;
            // Friction chatter modulates the metallic squeal so it sounds like iron shoes, never a pure sine.
            gritLp += 0.035f * (NextSigned(ref rng) - gritLp);
            var grit = 0.65f + 0.55f * MathF.Abs(gritLp * 3.5f);
            ph1 += MathF.Tau * 2040f * glide * dt;
            ph2 += MathF.Tau * 2390f * glide * dt;
            ph3 += MathF.Tau * 3110f * glide * dt;
            var squeal = (MathF.Sin(ph1) * 0.45f + MathF.Sin(ph2) * 0.35f + MathF.Sin(ph3) * 0.20f)
                         * squealEnv * grit * 0.22f;

            // Decelerating low diesel/bogie rumble.
            var rumbleEnv = SmoothWindow(u, 0.05f, 0.45f) * (1f - 0.65f * u);
            rumblePh += MathF.Tau * (52f - 14f * u) * dt;
            var rumble = MathF.Sin(rumblePh) * 0.30f * rumbleEnv;

            mix[i] += air * 0.75f + squeal + rumble;
        }

        // Subtle final heavy coupler/suspension settle clunk as the train halts.
        if (dur > 0.7f)
            AddRailClack(mix, sr, dur * 0.76f, 0.42f, 0.78f, ref rng);
    }

    private static void RenderTrainHorn(float[] mix, int sr, ref uint rng)
    {
        var n = mix.Length;
        var dt = 1f / sr;
        var dur = n * dt;

        // Soviet diesel multi-chime air horn (rich warm brass triad: F3, A3, C4 with slight natural detune).
        float[] freqs = [174.6f, 220.4f, 261.2f];
        var phases = new float[freqs.Length];
        var bellBp = Biquad.Bandpass(720f, 0.9f, sr);
        var airBp = Biquad.Bandpass(1400f, 1.2f, sr);
        var pink = new PinkNoise();

        for (var i = 0; i < n; i++)
        {
            var t = i * dt;
            var u = t / dur;
            // Realistic air-horn pressure buildup (70ms) and smooth open-air release.
            var attack = MathF.Min(1f, t / 0.075f);
            var release = u < 0.68f ? 1f : MathF.Exp(-5.5f * (u - 0.68f));
            var env = attack * release;
            // Slight upward pitch scoop as air pressure hits the reeds.
            var scoop = 1f - 0.035f * MathF.Exp(-26f * t);

            var brass = 0f;
            for (var c = 0; c < freqs.Length; c++)
            {
                phases[c] += MathF.Tau * freqs[c] * scoop * dt;
                var p = phases[c];
                // Rich horn overtones (fundamental + 2nd + 3rd + 4th harmonic).
                var reed = MathF.Sin(p) * 0.56f
                         + MathF.Sin(2f * p) * 0.28f
                         + MathF.Sin(3f * p) * 0.14f
                         + MathF.Sin(4f * p) * 0.06f;
                brass += reed * (c == 0 ? 0.42f : c == 1 ? 0.34f : 0.28f);
            }

            // Warm horn-bell saturation + subtle air breath.
            var shaped = MathF.Tanh(brass * 1.45f) * 0.72f + bellBp.Process(brass) * 0.45f;
            var breath = airBp.Process(pink.Next(ref rng)) * 0.10f;
            mix[i] += (shaped + breath) * env;
        }
    }

    // ---------------- Militia Whistle & Siren ----------------

    private static void RenderPoliceWhistle(float[] mix, int sr, ref uint rng)
    {
        var n = mix.Length;
        var dt = 1f / sr;
        var dur = n * dt;
        var breathBp = Biquad.Bandpass(2850f, 1.8f, sr);
        var pink = new PinkNoise();
        var ph1 = 0f;
        var ph2 = 0f;

        for (var i = 0; i < n; i++)
        {
            var t = i * dt;
            var u = t / dur;
            var env = SmoothWindow(u, 0.06f, 0.22f);
            // Pea-whistle trill (~28 Hz flutter in both amplitude and frequency)
            var trill = MathF.Sin(MathF.Tau * 28f * t);
            var freq = 2780f + 135f * trill;
            ph1 += MathF.Tau * freq * dt;
            ph2 += MathF.Tau * (freq * 1.49f) * dt;
            var ampMod = 0.76f + 0.24f * trill;
            var tone = (MathF.Sin(ph1) * 0.74f + MathF.Sin(ph2) * 0.22f) * ampMod;
            var breath = breathBp.Process(pink.Next(ref rng)) * 0.22f;
            mix[i] += (tone + breath) * env;
        }
    }

    private static void RenderPoliceSiren(float[] mix, int sr, ref uint rng)
    {
        var n = mix.Length;
        var dt = 1f / sr;
        var dur = n * dt;
        // Distant Soviet/Eastern European two-tone militia hi-lo horn ("wee-oo"), warm & non-piercing.
        var hornLp = Biquad.Lowpass(1800f, 0.9f, sr);
        var ph = 0f;
        var ph2 = 0f;
        for (var i = 0; i < n; i++)
        {
            var t = i * dt;
            var u = t / dur;
            var env = SmoothWindow(u, 0.10f, 0.28f);
            // Smooth glide between 540 Hz and 720 Hz twice
            var cycle = MathF.Sin(MathF.Tau * 1.65f * t - MathF.PI * 0.5f) * 0.5f + 0.5f;
            var freq = 520f + 210f * cycle;
            ph += MathF.Tau * freq * dt;
            ph2 += MathF.Tau * (freq * 2f) * dt;
            var raw = MathF.Sin(ph) * 0.72f + MathF.Sin(ph2) * 0.24f + MathF.Sin(ph * 3f) * 0.08f;
            var dist = hornLp.Process(MathF.Tanh(raw * 1.3f));
            mix[i] += dist * env * (0.95f + 0.05f * NextSigned(ref rng) * 0.1f);
        }
    }

    // ---------------- DSP Primitives ----------------

    /// <summary>Excites a resonant physical mode with a short damped impulse.</summary>
    // ---------------- Weather: Thunder ----------------

    private static void RenderThunder(float[] mix, int sr, bool close, ref uint rng)
    {
        var dur = mix.Length / (float)sr;
        var dt = 1f / sr;

        // Sharp initial electrostatic crack for close strikes.
        if (close)
        {
            AddPinkBandBurst(mix, sr, 0.005f, 0.16f, 1.05f, 1450f, 0.7f, ref rng);
            AddPinkBandBurst(mix, sr, 0.015f, 0.28f, 0.82f, 520f, 0.8f, ref rng);
            AddPinkBandBurst(mix, sr, 0.08f, 0.22f, 0.55f, 920f, 0.9f, ref rng);
        }

        // Rolling multi-echo sky reflections: staggered low-passed pink bursts across the channel length.
        var bursts = close ? 7 : 9;
        for (var b = 0; b < bursts; b++)
        {
            var t0 = (close ? 0.05f : 0.02f) + (b / (float)bursts) * (dur * 0.58f) + NextUnit(ref rng) * 0.12f;
            var len = (close ? 0.42f : 0.65f) + NextUnit(ref rng) * 0.55f;
            var falloff = MathF.Exp(-b * (close ? 0.24f : 0.18f));
            var freq = (close ? 140f : 95f) * (0.75f + NextUnit(ref rng) * 0.7f);
            AddPinkBandBurst(mix, sr, t0, len, 0.85f * falloff, freq, 0.65f, ref rng);
        }

        // Deep continuous sub-rumble bed that swells and rolls out cleanly to zero.
        var lp1 = Biquad.Lowpass(close ? 120f : 82f, 0.75f, sr);
        var lp2 = Biquad.Lowpass(close ? 78f : 56f, 0.7f, sr);
        var pink = new PinkNoise();
        var modFreq = 1.6f + NextUnit(ref rng) * 1.4f;
        var modPhase = NextUnit(ref rng) * MathF.Tau;
        var subPhase = 0f;
        for (var i = 0; i < mix.Length; i++)
        {
            var t = i * dt;
            var u = i / (float)Math.Max(1, mix.Length - 1);
            var env = SmoothWindow(u, close ? 0.02f : 0.12f, 0.35f) * MathF.Exp(-t * (close ? 0.75f : 0.55f));
            var swell = 0.68f + 0.32f * MathF.Sin(MathF.Tau * modFreq * t + modPhase);
            var n = lp2.Process(lp1.Process(pink.Next(ref rng)));
            subPhase += MathF.Tau * (close ? 44f : 36f) * dt;
            var sub = MathF.Sin(subPhase) * (close ? 0.16f : 0.12f);
            mix[i] += (n * 1.9f + sub) * env * swell;
        }
    }

    private static void AddModalBurst(
        float[] mix, int sr, float startSec, float impulseSec, float amp,
        float freq, float q, float decaySec, ref uint rng)
    {
        var start = (int)(startSec * sr);
        var tail = (int)(MathF.Max(impulseSec * 3f, decaySec * 4.5f) * sr);
        var len = Math.Min(mix.Length - start, tail);
        if (len <= 0)
            return;

        var impSamples = Math.Max(2, (int)(impulseSec * sr));
        var bp = Biquad.Bandpass(freq, q, sr);
        var dt = 1f / sr;
        var decayRate = 1f / MathF.Max(0.003f, decaySec);

        for (var i = 0; i < len; i++)
        {
            var exc = 0f;
            if (i < impSamples)
            {
                var k = i / (float)impSamples;
                // Smooth half-sine mallet/heel strike + tiny surface micro-roughness.
                exc = MathF.Sin(MathF.PI * k) * (0.72f + 0.28f * NextSigned(ref rng));
            }
            else if (i < impSamples * 2)
            {
                exc = NextSigned(ref rng) * 0.08f;
            }

            var env = MathF.Exp(-decayRate * i * dt);
            mix[start + i] += bp.Process(exc) * env * amp;
        }
    }

    /// <summary>Adds a smooth half-sine windowed pink-noise bandpass burst (scuffs, foliage, pebbles, air).</summary>
    private static void AddPinkBandBurst(
        float[] mix, int sr, float startSec, float durSec, float amp,
        float freq, float q, ref uint rng)
    {
        var start = (int)(startSec * sr);
        var len = Math.Min(mix.Length - start, Math.Max(4, (int)(durSec * sr)));
        if (len <= 0)
            return;

        var bp = Biquad.Bandpass(freq, q, sr);
        var pink = new PinkNoise();
        for (var i = 0; i < len; i++)
        {
            var u = i / (float)(len - 1);
            var env = MathF.Sin(MathF.PI * u);
            mix[start + i] += bp.Process(pink.Next(ref rng)) * env * amp;
        }
    }

    private static float SmoothWindow(float u, float fadeIn, float fadeOut)
    {
        var a = fadeIn > 0f && u < fadeIn ? 0.5f - 0.5f * MathF.Cos(MathF.PI * u / fadeIn) : 1f;
        var b = fadeOut > 0f && u > 1f - fadeOut ? 0.5f - 0.5f * MathF.Cos(MathF.PI * (1f - u) / fadeOut) : 1f;
        return a * b;
    }

    private static float NextSigned(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0xFFFFFF) / (float)0x800000 - 1f;
    }

    private static float NextUnit(ref uint state) => NextSigned(ref state) * 0.5f + 0.5f;

    /// <summary>RBJ 2-pole bandpass and lowpass biquad.</summary>
    private struct Biquad
    {
        private readonly float _b0, _b1, _b2, _a1, _a2;
        private float _x1, _x2, _y1, _y2;

        private Biquad(float b0, float b1, float b2, float a1, float a2)
        {
            _b0 = b0;
            _b1 = b1;
            _b2 = b2;
            _a1 = a1;
            _a2 = a2;
        }

        public static Biquad Bandpass(float freq, float q, int sr)
        {
            var fc = Math.Clamp(freq, 20f, sr * 0.45f);
            var w0 = MathF.Tau * fc / sr;
            var sin = MathF.Sin(w0);
            var cos = MathF.Cos(w0);
            var alpha = sin / (2f * MathF.Max(0.25f, q));
            var a0 = 1f + alpha;
            // Constant 0 dB peak gain bandpass.
            return new Biquad(
                alpha / a0,
                0f,
                -alpha / a0,
                (-2f * cos) / a0,
                (1f - alpha) / a0);
        }

        public static Biquad Lowpass(float freq, float q, int sr)
        {
            var fc = Math.Clamp(freq, 20f, sr * 0.45f);
            var w0 = MathF.Tau * fc / sr;
            var sin = MathF.Sin(w0);
            var cos = MathF.Cos(w0);
            var alpha = sin / (2f * MathF.Max(0.25f, q));
            var a0 = 1f + alpha;
            var b1 = (1f - cos) / a0;
            return new Biquad(
                b1 * 0.5f,
                b1,
                b1 * 0.5f,
                (-2f * cos) / a0,
                (1f - alpha) / a0);
        }

        public float Process(float x)
        {
            var y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            _x2 = _x1;
            _x1 = x;
            _y2 = _y1;
            _y1 = y;
            return y;
        }
    }

    /// <summary>Lightweight 3-stage pinking filter (Paul Kellet economy approximation).</summary>
    private struct PinkNoise
    {
        private float _b0, _b1, _b2;

        public float Next(ref uint rng)
        {
            var w = NextSigned(ref rng);
            _b0 = 0.99765f * _b0 + w * 0.0990460f;
            _b1 = 0.96300f * _b1 + w * 0.2965164f;
            _b2 = 0.57000f * _b2 + w * 1.0526913f;
            return (_b0 + _b1 + _b2 + w * 0.1848f) * 0.25f;
        }
    }
}
