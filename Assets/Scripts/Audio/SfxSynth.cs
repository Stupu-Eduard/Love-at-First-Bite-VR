using System;

/// <summary>
/// Kitchen sounds made in code, so the project needs no audio files (same idea as ProceduralBeep).
/// Every method returns mono samples at <see cref="SampleRate"/>, between -1 and 1.
///
/// Loops (Sizzle, Crackle, Gas, Grains) are seamless: the end is cross-faded into the start, so they can play
/// with AudioSource.loop without a click. One-shots start and end at silence.
///
/// Only System.Math is used (no UnityEngine), so the sounds can be tested and previewed outside Unity.
/// The same seed always gives the same samples.
/// </summary>
public static class SfxSynth
{
    public const int SampleRate = 44100;

    // Samples generated before the kept part, so the filters have settled when it starts.
    const int Preroll = 4096;

    // ---------------------------------------------------------------- loops

    /// <summary>
    /// Wet sizzle: bright hiss full of tiny crackles, with a slow swell. The sound of moist food or fat in a hot pan.
    /// </summary>
    public static float[] Sizzle(int seed, float seconds = 3f)
    {
        var rng = new Rng(seed);
        int length = Samples(seconds);
        int total = length + Samples(0.3f);

        var bed = new float[total];
        var crackles = new float[total];

        var bedHigh1 = new OnePole(2200f);
        var bedHigh2 = new OnePole(2200f);
        var bedLow = new OnePole(9000f);
        var swell = new OnePole(2.5f);
        var crackHigh = new OnePole(1800f);
        var crackLow = new OnePole(11000f);

        float crackEnv = 0f;
        float crackDecay = Decay(0.0006f);
        double crackChance = 420.0 / SampleRate;

        for (int i = -Preroll; i < total; i++)
        {
            float level = 0.6f + 0.4f * (float)Math.Tanh(swell.Low(rng.Next()) * 100f);
            float b = bedLow.Low(bedHigh2.High(bedHigh1.High(rng.Next()))) * level;

            if (rng.Value() < crackChance) crackEnv = Math.Max(crackEnv, 0.15f + Sq(rng.Value()));
            float c = crackLow.Low(crackHigh.High(rng.Next() * crackEnv));
            crackEnv *= crackDecay;

            if (i < 0) continue;
            bed[i] = b;
            crackles[i] = c;
        }

        NormalizeRms(bed, 1f);
        NormalizeRms(crackles, 1f);
        var mix = Mix(bed, 0.55f, crackles, 0.45f);
        return FinishLoop(mix, length, 0.2f);
    }

    /// <summary>
    /// Dry crackle: sparse sharp pops over a faint hiss. The sound of food drying out and burning.
    /// </summary>
    public static float[] Crackle(int seed, float seconds = 4f)
    {
        var rng = new Rng(seed);
        int length = Samples(seconds);
        int total = length + Samples(0.3f);

        var pops = new float[total];
        var hiss = new float[total];

        var popHigh = new OnePole(700f);
        var popLow = new OnePole(5500f);
        var hissHigh = new OnePole(3000f);

        float env = 0f;
        float decay = Decay(0.003f);
        int echoAt = -1;
        float echoAmp = 0f;
        double popChance = 16.0 / SampleRate;

        for (int i = -Preroll; i < total; i++)
        {
            if (rng.Value() < popChance)
            {
                float amp = 0.25f + (float)Math.Pow(rng.Value(), 1.5) * 1.2f;
                env = Math.Max(env, amp);
                decay = Decay(rng.Range(0.0015f, 0.005f));
                if (rng.Value() < 0.3f)
                {
                    echoAt = i + Samples(rng.Range(0.005f, 0.018f));
                    echoAmp = amp * rng.Range(0.3f, 0.7f);
                }
            }
            if (i == echoAt) env = Math.Max(env, echoAmp);

            float p = popLow.Low(popHigh.High(rng.Next() * env));
            env *= decay;
            float h = hissHigh.High(rng.Next());

            if (i < 0) continue;
            pops[i] = p;
            hiss[i] = h;
        }

        NormalizeRms(pops, 1f);
        NormalizeRms(hiss, 1f);
        var mix = Mix(pops, 0.9f, hiss, 0.12f);
        return FinishLoop(mix, length, 0.2f);
    }

    /// <summary>Gas flame: a soft low roar with a little hiss and flutter.</summary>
    public static float[] Gas(int seed, float seconds = 3f)
    {
        var rng = new Rng(seed);
        int length = Samples(seconds);
        int total = length + Samples(0.4f);

        var roar = new float[total];
        var hiss = new float[total];

        var roarLow1 = new OnePole(380f);
        var roarLow2 = new OnePole(380f);
        var roarHigh = new OnePole(60f);
        var hissHigh = new OnePole(1500f);
        var hissLow = new OnePole(4500f);
        var flutter = new OnePole(7f);

        for (int i = -Preroll; i < total; i++)
        {
            float f = 1f + 0.2f * (float)Math.Tanh(flutter.Low(rng.Next()) * 60f);
            float r = roarHigh.High(roarLow2.Low(roarLow1.Low(rng.Next()))) * f;
            float h = hissLow.Low(hissHigh.High(rng.Next())) * f;

            if (i < 0) continue;
            roar[i] = r;
            hiss[i] = h;
        }

        NormalizeRms(roar, 1f);
        NormalizeRms(hiss, 1f);
        var mix = Mix(roar, 0.8f, hiss, 0.25f);
        return FinishLoop(mix, length, 0.2f);
    }

    /// <summary>Grains falling out of a shaker: a dense patter of tiny ticks.</summary>
    public static float[] Grains(int seed, float seconds = 1.5f)
    {
        var rng = new Rng(seed);
        int length = Samples(seconds);
        int total = length + Samples(0.2f);
        var ticks = new float[total];

        var high = new OnePole(3500f);
        float env = 0f;
        float decay = Decay(0.00025f);
        double chance = 550.0 / SampleRate;

        for (int i = -Preroll; i < total; i++)
        {
            if (rng.Value() < chance) env = Math.Max(env, 0.1f + Sq(rng.Value()));
            float t = high.High(rng.Next() * env);
            env *= decay;
            if (i >= 0) ticks[i] = t;
        }

        NormalizeRms(ticks, 1f);
        return FinishLoop(ticks, length, 0.15f);
    }

    // ---------------------------------------------------------------- one-shots

    /// <summary>Fat spitting in the pan: a sharp click with a short fizz.</summary>
    public static float[] Pop(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(0.1f)];
        var clickHigh = new OnePole(2500f);
        var bodyHigh = new OnePole(1200f);
        var bodyLow = new OnePole(5000f);
        var fizzHigh = new OnePole(4000f);

        float clickTau = rng.Range(0.0005f, 0.001f);
        float bodyTau = rng.Range(0.008f, 0.016f);
        float fizzTau = rng.Range(0.02f, 0.04f);

        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);
            float click = clickHigh.High(rng.Next()) * Exp(t, clickTau);
            float body = bodyLow.Low(bodyHigh.High(rng.Next())) * Exp(t, bodyTau) * 0.7f;
            float fizz = fizzHigh.High(rng.Next()) * Exp(t, fizzTau) * 0.2f;
            s[i] = click + body + fizz;
        }
        return FinishOneShot(s, 0.9f);
    }

    /// <summary>Stove knob snapping into a detent: a small double click.</summary>
    public static float[] KnobClick(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(0.08f)];
        float freq = 2900f * rng.Range(0.95f, 1.05f);
        float second = rng.Range(0.007f, 0.011f);

        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);
            float v = Click(t, freq, rng) + 0.6f * Click(t - second, freq * 1.07f, rng);
            v += Sine(t, 240f) * Exp(t, 0.008f) * 0.25f;
            s[i] = v;
        }
        return FinishOneShot(s, 0.9f);
    }

    /// <summary>Gas stove lighting: three igniter ticks, then the soft "whoomp" of the flame catching.</summary>
    public static float[] Ignition(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(1f)];
        var tickHigh = new OnePole(3000f);
        var whoompLow = new OnePole(200f);
        var whoompHigh = new OnePole(50f);

        float[] ticks = { 0f, 0.12f, 0.24f };
        const float whoompStart = 0.3f;

        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);

            float tick = 0f;
            foreach (var at in ticks)
            {
                float dt = t - at;
                if (dt >= 0f) tick += Exp(dt, 0.0004f) + Sine(dt, 4500f) * Exp(dt, 0.0007f);
            }
            float v = tickHigh.High(tick * rng.Next()) * 0.6f;

            float w = t - whoompStart;
            float env = w < 0f ? 0f : w < 0.04f ? w / 0.04f : Exp(w - 0.04f, 0.22f);
            whoompLow.SetCutoff(150f + 1700f * env);
            v += whoompHigh.High(whoompLow.Low(rng.Next() * env)) * 2.5f;

            s[i] = v;
        }
        return FinishOneShot(s, 0.9f);
    }

    /// <summary>Gas flame going out: a short soft puff.</summary>
    public static float[] GasOff(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(0.35f)];
        var low = new OnePole(600f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);
            float env = t < 0.005f ? t / 0.005f : Exp(t - 0.005f, 0.07f);
            s[i] = low.Low(rng.Next()) * env;
        }
        return FinishOneShot(s, 0.9f);
    }

    /// <summary>Food landing on something: a soft low thump with a wet slap.</summary>
    public static float[] Thud(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(0.22f)];
        float pitch = rng.Range(0.85f, 1.15f);
        var slapHigh = new OnePole(600f);
        var slapLow = new OnePole(3500f);
        double phase = 0;

        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);
            float freq = (75f + 65f * Exp(t, 0.02f)) * pitch;
            phase += 2.0 * Math.PI * freq / SampleRate;
            float body = (float)Math.Sin(phase) * Exp(t, 0.035f);
            float slap = slapLow.Low(slapHigh.High(rng.Next())) * Exp(t, 0.006f) * 0.9f;
            s[i] = body + slap;
        }
        return FinishOneShot(s, 0.9f);
    }

    /// <summary>A metal pan hitting something: a short dull clank (it rings only briefly, it is not a bell).</summary>
    public static float[] Clang(int seed)
    {
        var rng = new Rng(seed);
        float f0 = 320f * rng.Range(0.9f, 1.1f);
        float[] ratios = { 1f, 2.31f, 3.89f, 5.72f };
        float[] amps = { 1f, 0.5f, 0.3f, 0.15f };
        float[] taus = { 0.09f, 0.06f, 0.04f, 0.025f };
        return Struck(rng, 0.45f, f0, ratios, amps, taus, 0.006f, 800f, 1.6f);
    }

    /// <summary>A ceramic plate or a small hard object: a very short tick.</summary>
    public static float[] Clink(int seed)
    {
        var rng = new Rng(seed);
        float f0 = 1800f * rng.Range(0.92f, 1.08f);
        float[] ratios = { 1f, 1.58f, 2.37f };
        float[] amps = { 1f, 0.5f, 0.25f };
        float[] taus = { 0.03f, 0.02f, 0.012f };
        return Struck(rng, 0.15f, f0, ratios, amps, taus, 0.002f, 2000f, 1.2f);
    }

    /// <summary>Anything else (wood, plastic): a dull "tock", mostly noise, no ring.</summary>
    public static float[] Knock(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(0.12f)];
        float pitch = rng.Range(0.85f, 1.15f);
        var low = new OnePole(1400f * pitch);
        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);
            s[i] = low.Low(rng.Next()) * Exp(t, 0.007f) * 1.5f + Sine(t, 130f * pitch) * Exp(t, 0.015f) * 0.6f;
        }
        return FinishOneShot(s, 0.9f);
    }
    /// <summary>A knife cutting through food onto the board: a crunchy cut and a wooden knock.</summary>
    public static float[] Chop(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(0.3f)];
        float pitch = rng.Range(0.9f, 1.1f);
        var cutHigh = new OnePole(1500f);
        var cutLow = new OnePole(7000f);
        var wetLow = new OnePole(1200f);
        var gate = new OnePole(400f);

        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);

            // Fibres tearing: noise switched on and off quickly during the first 45 ms.
            float g = gate.Low(rng.Value() < 0.35f ? 1f : 0f);
            float cutEnv = t < 0.045f ? 1f - t / 0.045f : 0f;
            float cut = cutLow.Low(cutHigh.High(rng.Next())) * g * cutEnv * 1.2f;
            float wet = wetLow.Low(rng.Next()) * Exp(t, 0.02f) * 0.5f;

            float tb = t - 0.04f;   // the blade reaches the board
            float board = 0f;
            if (tb >= 0f)
            {
                board = Sine(tb, 260f * pitch) * Exp(tb, 0.035f)
                      + Sine(tb, 690f * pitch) * Exp(tb, 0.02f) * 0.6f
                      + Sine(tb, 1600f * pitch) * Exp(tb, 0.01f) * 0.35f;
            }
            s[i] = cut + wet + board;
        }
        return FinishOneShot(s, 0.9f);
    }

    /// <summary>Salt rattling inside a shaker that is shaken.</summary>
    public static float[] Rattle(int seed)
    {
        var rng = new Rng(seed);
        var s = new float[Samples(0.12f)];
        var high = new OnePole(3000f);
        float env = 0f;
        float decay = Decay(0.0004f);

        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);
            double chance = 900.0 * Exp(t, 0.03f) / SampleRate;
            if (rng.Value() < chance) env = Math.Max(env, 0.2f + rng.Value());
            s[i] = high.High(rng.Next() * env);
            env *= decay;
        }
        return FinishOneShot(s, 0.9f);
    }

    // ---------------------------------------------------------------- building blocks

    // A struck object: a few decaying partials plus a short noise strike.
    static float[] Struck(Rng rng, float seconds, float f0, float[] ratios, float[] amps, float[] taus,
                          float strikeTau, float strikeHighPass, float strikeGain)
    {
        var s = new float[Samples(seconds)];
        var phases = new float[ratios.Length];
        var detune = new float[ratios.Length];
        for (int p = 0; p < ratios.Length; p++)
        {
            phases[p] = rng.Value() * 6.2831853f;
            detune[p] = rng.Range(1.001f, 1.004f);   // a slightly detuned twin makes the ring beat a little
        }
        var strikeHigh = new OnePole(strikeHighPass);

        for (int i = 0; i < s.Length; i++)
        {
            float t = Time(i);
            float v = strikeHigh.High(rng.Next()) * Exp(t, strikeTau) * strikeGain;
            for (int p = 0; p < ratios.Length; p++)
            {
                float f = f0 * ratios[p];
                float env = Exp(t, taus[p]) * amps[p];
                v += env * ((float)Math.Sin(6.2831853 * f * t + phases[p])
                          + 0.5f * (float)Math.Sin(6.2831853 * f * detune[p] * t + phases[p]));
            }
            s[i] = v;
        }
        return FinishOneShot(s, 0.9f);
    }

    static float Click(float t, float freq, Rng rng)
    {
        if (t < 0f) return 0f;
        return Sine(t, freq) * Exp(t, 0.0012f) + rng.Next() * Exp(t, 0.0005f) * 0.6f;
    }

    /// <summary>Number of samples in the given duration.</summary>
    public static int Samples(float seconds) => Math.Max(1, (int)Math.Round(seconds * SampleRate));

    static float Time(int sample) => (float)sample / SampleRate;
    static float Sine(float t, float freq) => (float)Math.Sin(6.2831853 * freq * t);
    static float Exp(float t, float tau) => t < 0f ? 0f : (float)Math.Exp(-t / tau);
    static float Decay(float tau) => (float)Math.Exp(-1.0 / (tau * SampleRate));
    static float Sq(float x) => x * x;

    static float[] Mix(float[] a, float ga, float[] b, float gb)
    {
        var m = new float[a.Length];
        for (int i = 0; i < m.Length; i++) m[i] = a[i] * ga + b[i] * gb;
        return m;
    }

    /// <summary>Root mean square of the samples.</summary>
    public static float Rms(float[] s)
    {
        if (s == null || s.Length == 0) return 0f;
        double sum = 0;
        for (int i = 0; i < s.Length; i++) sum += s[i] * s[i];
        return (float)Math.Sqrt(sum / s.Length);
    }

    /// <summary>Largest absolute sample.</summary>
    public static float Peak(float[] s)
    {
        float peak = 0f;
        for (int i = 0; i < s.Length; i++) peak = Math.Max(peak, Math.Abs(s[i]));
        return peak;
    }

    static void NormalizeRms(float[] s, float target)
    {
        float rms = Rms(s);
        if (rms <= 1e-9f) return;
        float k = target / rms;
        for (int i = 0; i < s.Length; i++) s[i] *= k;
    }

    // Loops: cross-fade the extra tail into the start, set a common loudness and keep peaks below 1.
    static float[] FinishLoop(float[] raw, int length, float rms)
    {
        int fade = raw.Length - length;
        var s = new float[length];
        Array.Copy(raw, s, length);
        for (int i = 0; i < fade; i++)
        {
            float t = (i + 0.5f) / fade;
            s[i] = raw[i] * (float)Math.Sqrt(t) + raw[length + i] * (float)Math.Sqrt(1f - t);
        }

        NormalizeRms(s, rms);
        for (int i = 0; i < s.Length; i++) s[i] = (float)Math.Tanh(s[i]);
        return s;
    }

    // One-shots: remove DC, fade the last 5 ms to silence and scale to the given peak.
    static float[] FinishOneShot(float[] s, float peak)
    {
        var dc = new OnePole(30f);
        for (int i = 0; i < s.Length; i++) s[i] = dc.High(s[i]);

        int fade = Math.Min(s.Length, Samples(0.005f));
        for (int i = 0; i < fade; i++) s[s.Length - 1 - i] *= (float)i / fade;

        float max = Peak(s);
        if (max > 1e-9f)
        {
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
        }
        return s;
    }

    // One-pole filter. Low() is a low-pass, High() the matching high-pass. Keep one instance per use.
    struct OnePole
    {
        float m_A;
        float m_Y;

        public OnePole(float cutoff)
        {
            m_A = Coefficient(cutoff);
            m_Y = 0f;
        }

        public void SetCutoff(float cutoff) => m_A = Coefficient(cutoff);

        public float Low(float x)
        {
            m_Y += m_A * (x - m_Y);
            return m_Y;
        }

        public float High(float x)
        {
            m_Y += m_A * (x - m_Y);
            return x - m_Y;
        }

        static float Coefficient(float cutoff) => (float)(1.0 - Math.Exp(-2.0 * Math.PI * cutoff / SampleRate));
    }

    sealed class Rng
    {
        readonly Random m_Random;
        public Rng(int seed) => m_Random = new Random(seed);
        public float Value() => (float)m_Random.NextDouble();
        public float Next() => (float)(m_Random.NextDouble() * 2.0 - 1.0);
        public float Range(float min, float max) => min + (max - min) * Value();
    }
}
