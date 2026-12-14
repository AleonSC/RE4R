using UnityEngine;

/// <summary>
/// Procedural sound kit so the demo needs no audio assets.
/// Sounds are built from layered parts (transient crack, filtered noise body, pitched thump,
/// mechanical clicks, metal rings), placed in a space with a small reverb and echoes, then
/// soft-clipped and normalised to a fixed peak level so every sound has a deliberate loudness.
/// Each sound is rendered several times with different noise and small tuning changes
/// (<see cref="Bank"/>), which sounds more natural than pitch-shifting one clip.
/// </summary>
public static class Sfx
{
    public const int Rate = 44100;

    // Mix levels (peak dBFS of each rendered clip). One table so the balance is easy to read and tune.
    public static class Level
    {
        // Measured short-term loudness at the source after these peaks (dB, 400 ms RMS):
        // sniper -5, shotgun -7, pistol -12 | kick -20, parry -18..-20, groan -16, shriek -12 (both 3D, quieter with distance)
        // flesh -22, pump/bolt -24 | magazine/shell -27..-33, swish -29, dry fire -33, flashlight -38
        public const float Shotgun = -0.5f, Sniper = -0.5f, Pistol = -1f, Tmp = -3f;
        public const float Parry = -6f, Kick = -9f, Flesh = -7f, Groan = -7f, Shriek = -9f;
        public const float Action = -5f;   // pump, bolt
        public const float Reload = -10f;  // magazine, shells
        public const float Swish = -12f, DryFire = -4f, Impact = -4f, Ui = -7f;
    }

    // ------------------------------------------------------------------ variant banks

    /// <summary>A few renders of one sound; Next() never repeats the previous one.</summary>
    public sealed class Bank
    {
        readonly AudioClip[] clips;
        int last = -1;
        public Bank(int count, System.Func<int, AudioClip> make)
        {
            clips = new AudioClip[count];
            for (int i = 0; i < count; i++) clips[i] = make(i);
        }
        public AudioClip Next()
        {
            if (clips.Length == 1) return clips[0];
            int i = Random.Range(0, clips.Length - 1);
            if (i >= last) i++;
            last = i;
            return clips[i];
        }
    }

    // ------------------------------------------------------------------ building blocks

    public static float[] New(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

    static float Db(float db) => Mathf.Pow(10f, db / 20f);
    static float Rnd(System.Random r) => (float)r.NextDouble() * 2f - 1f;
    static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

    /// <summary>RBJ biquad filter.</summary>
    public struct Biquad
    {
        float b0, b1, b2, a1, a2, x1, x2, y1, y2;

        public static Biquad LowPass(float hz, float q = 0.707f) { var f = new Biquad(); f.Set(0, hz, q); return f; }
        public static Biquad HighPass(float hz, float q = 0.707f) { var f = new Biquad(); f.Set(1, hz, q); return f; }
        public static Biquad BandPass(float hz, float q = 1f) { var f = new Biquad(); f.Set(2, hz, q); return f; }

        /// <summary>type 0 = low-pass, 1 = high-pass, 2 = band-pass (0 dB peak). Keeps filter state.</summary>
        public void Set(int type, float hz, float q)
        {
            hz = Mathf.Clamp(hz, 10f, Rate * 0.45f);
            float w = 2f * Mathf.PI * hz / Rate, cs = Mathf.Cos(w), al = Mathf.Sin(w) / (2f * q);
            float a0 = 1f + al;
            if (type == 0) { b0 = (1f - cs) / 2f; b1 = 1f - cs; b2 = b0; }
            else if (type == 1) { b0 = (1f + cs) / 2f; b1 = -(1f + cs); b2 = b0; }
            else { b0 = al; b1 = 0f; b2 = -al; }
            b0 /= a0; b1 /= a0; b2 /= a0;
            a1 = -2f * cs / a0; a2 = (1f - al) / a0;
        }

        public float Process(float x)
        {
            float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }

    /// <summary>Band-limited noise burst: fast attack, exponential decay (rate per second).</summary>
    public static void Noise(float[] d, System.Random r, float start, float decay, float gain,
                             float hpHz, float lpHz, float attack = 0.0005f, float length = -1f)
    {
        var hp = Biquad.HighPass(hpHz); var lp = Biquad.LowPass(lpHz);
        var hp2 = Biquad.HighPass(hpHz); var lp2 = Biquad.LowPass(lpHz); // 24 dB/oct, steeper = cleaner bands
        int s = Mathf.Max(0, (int)(start * Rate));
        int e = length > 0f ? Mathf.Min(d.Length, s + (int)(length * Rate)) : d.Length;
        for (int i = s; i < e; i++)
        {
            float t = (i - s) / (float)Rate;
            float env = Mathf.Min(1f, t / attack) * Mathf.Exp(-t * decay);
            if (env < 1e-5f && t > attack) break;
            d[i] += lp2.Process(lp.Process(hp2.Process(hp.Process(Rnd(r))))) * env * gain;
        }
    }

    /// <summary>Noise swept through a band-pass whose centre glides from f0 to f1, with a sine-shaped swell.
    /// Scrapes, slides and air swishes.</summary>
    public static void Sweep(float[] d, System.Random r, float start, float length, float f0, float f1, float q, float gain)
    {
        var bp = new Biquad(); var bp2 = new Biquad();
        int s = (int)(start * Rate), n = (int)(length * Rate);
        for (int i = 0; i < n && s + i < d.Length; i++)
        {
            float u = i / (float)n;
            if ((i & 15) == 0)
            {
                float f = Mathf.Lerp(f0, f1, u);
                bp.Set(2, f, q); bp2.Set(2, f, q);
            }
            float env = Mathf.Sin(Mathf.PI * u); env *= env;
            d[s + i] += bp2.Process(bp.Process(Rnd(r))) * env * gain * 3f;
        }
    }

    /// <summary>Pitched body thump: sine gliding from f0 to f1 (rate per second), exponential decay.</summary>
    public static void Thump(float[] d, float start, float f0, float f1, float glide, float decay, float gain)
    {
        int s = (int)(start * Rate);
        float ph = 0f;
        for (int i = s; i < d.Length; i++)
        {
            float t = (i - s) / (float)Rate;
            float env = Mathf.Min(1f, t / 0.0015f) * Mathf.Exp(-t * decay);
            if (env < 1e-5f && t > 0.01f) break;
            ph += (f1 + (f0 - f1) * Mathf.Exp(-t * glide)) / Rate;
            d[i] += Mathf.Sin(2f * Mathf.PI * ph) * env * gain;
        }
    }

    /// <summary>Struck metal: inharmonic partials (slightly detuned pairs beat like real steel) plus a strike transient.</summary>
    public static void Metal(float[] d, System.Random r, float start, float baseHz, float decay, float gain, int partials = 5)
    {
        float[] ratios = { 1f, 2.76f, 5.40f, 8.93f, 13.3f, 18.6f };
        partials = Mathf.Min(partials, ratios.Length);
        int s = (int)(start * Rate);
        for (int p = 0; p < partials; p++)
        {
            float f = baseHz * ratios[p] * Range(r, 0.985f, 1.015f);
            if (f > Rate * 0.45f) break;
            float detune = f * Range(r, 0.002f, 0.006f);
            float dec = decay * (1f + p * 0.7f);
            float amp = gain / (1f + p * 0.8f);
            float o1 = Range(r, 0f, 6.28f), o2 = Range(r, 0f, 6.28f);
            for (int i = s; i < d.Length; i++)
            {
                float t = (i - s) / (float)Rate;
                float env = Mathf.Exp(-t * dec);
                if (env < 1e-4f) break;
                float w = 2f * Mathf.PI * t;
                d[i] += (Mathf.Sin(w * f + o1) + Mathf.Sin(w * (f + detune) + o2)) * 0.5f * env * amp * Mathf.Min(1f, t / 0.0003f);
            }
        }
        Noise(d, r, start, 900f, gain * 0.6f, 2000f, 14000f);
    }

    /// <summary>Small mechanical click (switches, latches, catches).</summary>
    public static void Click(float[] d, System.Random r, float start, float hz, float gain)
    {
        Noise(d, r, start, 700f, gain, hz * 0.6f, Mathf.Min(16000f, hz * 4f), 0.0002f);
        Metal(d, r, start, hz, 160f, gain * 0.35f, 3);
    }

    /// <summary>Heavy steel-on-steel latch (slides, bolts, pump locks): click plus a short low knock.</summary>
    public static void Clack(float[] d, System.Random r, float start, float hz, float gain)
    {
        Noise(d, r, start, 380f, gain, 500f, 9000f, 0.0002f);
        Metal(d, r, start, hz, 70f, gain * 0.4f, 4);
        Thump(d, start, 260f, 160f, 60f, 70f, gain * 0.35f);
    }

    /// <summary>Spent brass bouncing on the floor.</summary>
    public static void Brass(float[] d, System.Random r, float start, float gain)
    {
        float hz = Range(r, 3600f, 4600f);
        for (int b = 0; b < 3 && start < d.Length / (float)Rate; b++)
        {
            Metal(d, r, start, hz * Range(r, 0.97f, 1.03f), 22f + b * 10f, gain, 3);
            start += Range(r, 0.08f, 0.14f) / (b + 1);
            gain *= 0.5f;
        }
    }

    /// <summary>Plastic shotgun hull or magazine hitting the ground: dull, short.</summary>
    public static void Thock(float[] d, System.Random r, float start, float hz, float gain)
    {
        Noise(d, r, start, 90f, gain, 150f, 2200f);
        Thump(d, start, hz * 1.3f, hz, 80f, 55f, gain * 0.6f);
    }

    /// <summary>Adds a delayed, darker copy (a reflection off a distant wall).</summary>
    public static void Echo(float[] d, float delay, float gain, float lpHz)
    {
        int k = (int)(delay * Rate);
        var lp = Biquad.LowPass(lpHz); var lp2 = Biquad.LowPass(lpHz);
        var src = (float[])d.Clone();
        for (int i = k; i < d.Length; i++) d[i] += lp2.Process(lp.Process(src[i - k])) * gain;
    }

    /// <summary>Small Schroeder reverb (4 damped combs + 2 all-passes). rt60 in seconds; wet is the tail level.</summary>
    public static void Reverb(float[] d, float rt60, float wet, float dampHz = 4000f, float predelay = 0.01f)
    {
        int[] combs = { 1557, 1617, 1491, 1422 };
        int[] alls = { 225, 556 };
        var outp = new float[d.Length];
        int pre = (int)(predelay * Rate);
        float damp = 1f - Mathf.Exp(-2f * Mathf.PI * dampHz / Rate);
        foreach (int len0 in combs)
        {
            int len = len0 + 11; // decorrelate a touch from the textbook values
            float g = Mathf.Pow(10f, -3f * len / (rt60 * Rate));
            var buf = new float[len];
            int idx = 0; float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float y = buf[idx];
                lp += (y - lp) * damp;
                float x = i >= pre ? d[i - pre] : 0f;
                buf[idx] = x + lp * g;
                if (++idx == len) idx = 0;
                outp[i] += y * 0.25f;
            }
        }
        foreach (int len in alls)
        {
            var buf = new float[len];
            int idx = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float b = buf[idx];
                float y = -outp[i] + b;
                buf[idx] = outp[i] + b * 0.5f;
                if (++idx == len) idx = 0;
                outp[i] = y;
            }
        }
        for (int i = 0; i < d.Length; i++) d[i] += outp[i] * wet;
    }

    /// <summary>Removes DC, soft-clips (drive &gt; 0 adds saturation/density), fades the tail and normalises to a peak level.</summary>
    public static AudioClip Finish(string name, float[] d, float peakDb, float drive = 0f)
    {
        var hp = Biquad.HighPass(25f);
        float peak = 1e-9f;
        for (int i = 0; i < d.Length; i++) { d[i] = hp.Process(d[i]); peak = Mathf.Max(peak, Mathf.Abs(d[i])); }

        float k = drive > 0f ? drive : 0f;
        float norm = k > 0f ? 1f / Tanh(k) : 1f;
        int fade = Mathf.Min(d.Length, Rate / 50);
        float peak2 = 1e-9f;
        for (int i = 0; i < d.Length; i++)
        {
            float x = d[i] / peak;
            if (k > 0f) x = Tanh(x * k) * norm;
            int fromEnd = d.Length - 1 - i;
            if (fromEnd < fade) x *= fromEnd / (float)fade;
            d[i] = x;
            peak2 = Mathf.Max(peak2, Mathf.Abs(x));
        }
        float gain = Db(peakDb) / peak2;
        for (int i = 0; i < d.Length; i++) d[i] *= gain;

        var clip = AudioClip.Create(name, d.Length, 1, Rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    static float Tanh(float x)
    {
        if (x > 9f) return 1f;
        if (x < -9f) return -1f;
        float e = Mathf.Exp(2f * x);
        return (e - 1f) / (e + 1f);
    }

    // ------------------------------------------------------------------ the game's sounds

    public static Bank PistolShot() => new Bank(4, v =>
    {
        var r = new System.Random(100 + v); float tune = Range(r, 0.96f, 1.04f);
        var d = New(1.5f);
        Noise(d, r, 0f, 1100f, 1.0f, 1800f, 15000f, 0.0002f);   // muzzle crack
        Noise(d, r, 0f, 45f, 0.6f, 180f, 3800f * tune, 0.001f);   // blast body
        Thump(d, 0f, 170f * tune, 58f * tune, 40f, 24f, 0.9f);    // chest punch
        Click(d, r, 0.016f, 2300f * tune, 0.12f);                  // slide back
        Clack(d, r, 0.042f, 1900f * tune, 0.12f);                  // slide home
        Reverb(d, 1.3f, 0.22f, 3500f);
        Echo(d, Range(r, 0.2f, 0.26f), 0.16f, 2400f);              // building slap
        Echo(d, Range(r, 0.5f, 0.6f), 0.07f, 1400f);
        Brass(d, r, Range(r, 0.55f, 0.7f), 0.025f);
        return Finish("PistolShot" + v, d, Level.Pistol, 2.2f);
    });

    // TMP: lighter and shorter than the pistol (it fires ~13/s), short tail so a burst stays crisp.
    public static Bank TmpShot() => new Bank(5, v =>
    {
        var r = new System.Random(150 + v); float tune = Range(r, 0.95f, 1.05f);
        var d = New(0.7f);
        Noise(d, r, 0f, 1400f, 1.0f, 2200f, 15000f, 0.0002f);   // muzzle crack
        Noise(d, r, 0f, 70f, 0.5f, 250f, 4200f * tune, 0.0008f);  // blast body
        Thump(d, 0f, 190f * tune, 75f * tune, 55f, 40f, 0.6f);    // punch
        Clack(d, r, 0.03f, 2600f * tune, 0.08f);                   // bolt cycling
        Reverb(d, 0.6f, 0.14f, 3500f);
        Echo(d, Range(r, 0.18f, 0.24f), 0.1f, 2400f);
        return Finish("TmpShot" + v, d, Level.Tmp, 2.0f);
    });

    public static Bank ShotgunShot() => new Bank(4, v =>
    {
        var r = new System.Random(200 + v); float tune = Range(r, 0.96f, 1.04f);
        var d = New(2.2f);
        Noise(d, r, 0f, 700f, 1.0f, 1200f, 13000f, 0.0003f);
        Noise(d, r, 0f, 20f, 1.0f, 70f, 2800f * tune, 0.0015f);
        Thump(d, 0f, 130f * tune, 42f * tune, 24f, 11f, 1.3f);
        Reverb(d, 2.0f, 0.3f, 3000f, 0.014f);
        Echo(d, Range(r, 0.24f, 0.3f), 0.24f, 1800f);
        Echo(d, Range(r, 0.6f, 0.75f), 0.12f, 1100f);
        return Finish("ShotgunShot" + v, d, Level.Shotgun, 2.6f);
    });

    public static Bank SniperShot() => new Bank(3, v =>
    {
        var r = new System.Random(300 + v); float tune = Range(r, 0.97f, 1.03f);
        var d = New(3.2f);
        Noise(d, r, 0f, 1700f, 1.3f, 2600f, 16000f, 0.0001f);   // supersonic crack
        Noise(d, r, 0f, 28f, 1.0f, 90f, 4200f * tune, 0.001f);
        Thump(d, 0f, 110f * tune, 34f * tune, 16f, 6f, 1.4f);
        Reverb(d, 2.6f, 0.32f, 2800f, 0.016f);
        Echo(d, Range(r, 0.32f, 0.4f), 0.3f, 2000f);              // rolling echoes off distant buildings
        Echo(d, Range(r, 0.85f, 1.0f), 0.17f, 1200f);
        Echo(d, Range(r, 1.5f, 1.7f), 0.08f, 800f);
        return Finish("SniperShot" + v, d, Level.Sniper, 2.6f);
    });

    /// <summary>Pump: rack back (scrape, clack, hull flies out) ... forward (scrape, lock). Hull lands later.</summary>
    public static Bank Pump() => new Bank(3, v =>
    {
        var r = new System.Random(400 + v);
        var d = New(0.9f);
        Click(d, r, 0f, 1500f, 0.4f);
        Sweep(d, r, 0.01f, 0.08f, 900f, 2400f, 2.5f, 0.25f);
        Clack(d, r, 0.09f, 1700f, 0.7f);
        Sweep(d, r, 0.12f, 0.07f, 2600f, 1100f, 2.5f, 0.25f);
        Clack(d, r, 0.19f, 1500f, 0.85f);
        Thock(d, r, Range(r, 0.6f, 0.7f), 340f, 0.12f);          // spent hull lands
        Reverb(d, 0.5f, 0.12f, 5000f);
        return Finish("Pump" + v, d, Level.Action, 1.2f);
    });

    /// <summary>Bolt: lift, pull back (casing ejects), push forward, lock down.</summary>
    public static Bank Bolt() => new Bank(3, v =>
    {
        var r = new System.Random(500 + v);
        var d = New(0.85f);
        Click(d, r, 0f, 1900f, 0.45f);
        Sweep(d, r, 0.05f, 0.09f, 1200f, 3200f, 3f, 0.25f);
        Clack(d, r, 0.14f, 2000f, 0.6f);
        Sweep(d, r, 0.24f, 0.09f, 3000f, 1300f, 3f, 0.25f);
        Clack(d, r, 0.33f, 1800f, 0.7f);
        Click(d, r, 0.4f, 1600f, 0.5f);
        Brass(d, r, Range(r, 0.55f, 0.62f), 0.06f);
        Reverb(d, 0.5f, 0.1f, 5000f);
        return Finish("Bolt" + v, d, Level.Action, 1.2f);
    });

    /// <summary>Magazine release and pull-out; the empty mag clatters to the floor.</summary>
    public static Bank MagOut(float pitch) => new Bank(2, v =>
    {
        var r = new System.Random(600 + v);
        var d = New(0.8f);
        Click(d, r, 0f, 2200f * pitch, 0.6f);
        Sweep(d, r, 0.02f, 0.1f, 2000f * pitch, 900f * pitch, 2f, 0.3f);
        Thock(d, r, Range(r, 0.5f, 0.6f), 260f * pitch, 0.25f);
        Click(d, r, 0.56f, 2600f, 0.15f);
        return Finish("MagOut" + v, d, Level.Reload);
    });

    /// <summary>Magazine seated, then the slide/bolt released.</summary>
    public static Bank MagIn(float pitch) => new Bank(2, v =>
    {
        var r = new System.Random(700 + v);
        var d = New(0.5f);
        Sweep(d, r, 0f, 0.05f, 900f * pitch, 2000f * pitch, 2f, 0.3f);
        Clack(d, r, 0.05f, 1800f * pitch, 0.6f);
        Clack(d, r, 0.2f, 2100f * pitch, 0.9f);
        Reverb(d, 0.4f, 0.08f, 5000f);
        return Finish("MagIn" + v, d, Level.Reload + 2f);
    });

    /// <summary>One shell pushed into a tube magazine: plastic slide, follower click.</summary>
    public static Bank ShellIn() => new Bank(3, v =>
    {
        var r = new System.Random(800 + v);
        var d = New(0.2f);
        Sweep(d, r, 0f, 0.05f, 1200f, 3500f, 1.5f, 0.35f);
        Click(d, r, 0.05f, 2600f, 0.7f);
        Thump(d, 0.05f, 300f, 220f, 40f, 90f, 0.2f);
        return Finish("ShellIn" + v, d, Level.Reload);
    });

    public static Bank DryFire() => new Bank(2, v =>
    {
        var r = new System.Random(900 + v);
        var d = New(0.12f);
        Click(d, r, 0f, 3000f, 1f);
        return Finish("DryFire" + v, d, Level.DryFire);
    });

    public static Bank Swish() => new Bank(4, v =>
    {
        var r = new System.Random(1000 + v);
        float len = Range(r, 0.17f, 0.22f);
        var d = New(len + 0.05f);
        float lo = Range(r, 450f, 650f), hi = Range(r, 2000f, 2800f);
        Sweep(d, r, 0f, len * 0.55f, lo, hi, 1.4f, 0.8f);         // blade approaches ...
        Sweep(d, r, len * 0.35f, len * 0.65f, hi, lo * 1.3f, 1.4f, 0.6f); // ... and passes (doppler fall)
        return Finish("Swish" + v, d, Level.Swish);
    });

    /// <summary>Blade into flesh: wet, short.</summary>
    public static Bank Flesh() => new Bank(3, v =>
    {
        var r = new System.Random(1100 + v);
        var d = New(0.35f);
        Noise(d, r, 0f, 30f, 0.8f, 250f, 2600f, 0.002f);
        Thump(d, 0f, 150f, 85f, 30f, 28f, 0.7f);
        Sweep(d, r, 0.01f, 0.12f, 700f, 300f, 3f, 0.3f);           // squelch
        return Finish("Flesh" + v, d, Level.Flesh, 1.5f);
    });

    /// <summary>Boot into a body: heavy low thud with a cloth slap.</summary>
    public static Bank Kick() => new Bank(3, v =>
    {
        var r = new System.Random(1200 + v);
        var d = New(0.4f);
        Thump(d, 0f, 120f, 50f, 30f, 17f, 1f);
        Noise(d, r, 0f, 35f, 0.5f, 60f, 700f, 0.002f);
        Noise(d, r, 0f, 90f, 0.25f, 1000f, 6000f);
        Reverb(d, 0.6f, 0.08f, 3000f);
        return Finish("Kick" + v, d, Level.Kick, 1.8f);
    });

    public static Bank Parry(bool perfect) => new Bank(2, v =>
    {
        var r = new System.Random((perfect ? 1300 : 1400) + v);
        var d = New(perfect ? 1.4f : 0.7f);
        if (perfect)
        {
            Metal(d, r, 0f, 1250f, 3f, 1f, 6);
            Metal(d, r, 0f, 1250f * 1.505f, 4f, 0.35f, 4);          // bright, bell-like ring
        }
        else
        {
            Metal(d, r, 0f, 520f, 9f, 1f, 6);
            Noise(d, r, 0f, 60f, 0.35f, 1500f, 9000f);             // grinding scrape
            Thump(d, 0f, 220f, 140f, 50f, 40f, 0.3f);
        }
        Reverb(d, 1.0f, 0.15f, 6000f);
        return Finish(perfect ? "Ting" + v : "Clang" + v, d, Level.Parry, perfect ? 0f : 1.2f);
    });

    /// <summary>Bullet into a body (heard from a distance, so dull).</summary>
    public static Bank BulletFlesh() => new Bank(3, v =>
    {
        var r = new System.Random(1500 + v);
        var d = New(0.3f);
        Noise(d, r, 0f, 45f, 0.8f, 200f, 1800f, 0.001f);
        Thump(d, 0f, 180f, 90f, 40f, 35f, 0.7f);
        return Finish("BulletFlesh" + v, d, Level.Impact, 1.5f);
    });

    /// <summary>Bullet into the ground or a wall: sharp crack plus debris.</summary>
    public static Bank BulletSurface() => new Bank(3, v =>
    {
        var r = new System.Random(1600 + v);
        var d = New(0.4f);
        Noise(d, r, 0f, 260f, 1f, 900f, 9000f, 0.0002f);
        Thump(d, 0f, 260f, 120f, 50f, 50f, 0.4f);
        for (int i = 0; i < 4; i++)                                  // grit pattering down
            Noise(d, r, Range(r, 0.03f, 0.2f), 300f, Range(r, 0.05f, 0.12f), 2000f, 8000f);
        return Finish("BulletSurface" + v, d, Level.Impact - 4f, 1.2f);
    });

    /// <summary>Plastic switch: press and release.</summary>
    public static AudioClip FlashlightClick()
    {
        var r = new System.Random(1700);
        var d = New(0.09f);
        Noise(d, r, 0f, 900f, 1f, 2200f, 12000f, 0.0002f);
        Thump(d, 0f, 2900f, 2600f, 100f, 450f, 0.3f);
        Noise(d, r, 0.035f, 1100f, 0.5f, 2800f, 12000f, 0.0002f);
        return Finish("FlashlightClick", d, Level.Ui);
    }

    // ------------------------------------------------------------------ voice

    /// <summary>
    /// Zombie groan: a buzzing glottal source with jitter and vocal fry, shaped by three moving
    /// vowel formants ("uh" sliding to "aw"/"oh"), plus a wet throat gurgle.
    /// </summary>
    public static AudioClip Groan(int variant)
    {
        var r = new System.Random(2000 + variant);
        float len = Range(r, 1.3f, 1.8f);
        var d = New(len);
        float baseF = Range(r, 62f, 82f);
        float wob = Range(r, 1.2f, 2.2f), wobP = Range(r, 0f, 6f);
        float f1a = Range(r, 500f, 620f), f1b = Range(r, 600f, 720f);
        float f2a = Range(r, 900f, 1150f), f2b = Range(r, 750f, 950f);
        var F1 = new Biquad(); var F2 = new Biquad(); var F3 = new Biquad(); var throat = Biquad.LowPass(320f);
        float ph = 0f, jit = 0f, fry = 1f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, u = t / len;
            if ((i & 31) == 0)
            {
                F1.Set(2, Mathf.Lerp(f1a, f1b, u), 5f);
                F2.Set(2, Mathf.Lerp(f2a, f2b, u), 7f);
                F3.Set(2, 2450f, 9f);
            }
            float f0 = baseF * (1f + 0.12f * Mathf.Sin(t * wob * 6.28f + wobP) - 0.22f * u) * (1f + jit);
            ph += f0 / Rate;
            if (ph >= 1f)
            {
                ph -= 1f;
                jit = Rnd(r) * 0.04f;                              // pitch jitter per period
                fry = r.NextDouble() < 0.18 ? Range(r, 0.2f, 0.6f) : Range(r, 0.85f, 1.1f); // creaky vocal fry
            }
            // glottal pulse: quick close, slow open (a darker buzz than a raw saw)
            float pulse = (ph < 0.6f ? Mathf.Sin(Mathf.PI * ph / 0.6f) : 0f) * fry;
            float src = pulse - 0.38f + Rnd(r) * 0.25f;
            float voice = F1.Process(src) * 1.0f + F2.Process(src) * 0.55f + F3.Process(src) * 0.18f;
            float gurgle = throat.Process(Rnd(r)) * (0.5f + 0.5f * Mathf.Sin(t * 37f + Mathf.Sin(t * 13f) * 3f));
            float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((len - t) / 0.45f) * (0.8f + 0.2f * Mathf.Sin(t * 8f + wobP));
            d[i] = (voice * 3f + gurgle * 0.9f) * env;
        }
        return Finish("ZombieGroan" + variant, d, Level.Groan, 1.6f);
    }

    /// <summary>Sprinter / flier shriek: high, strained and distorted, vowel opening "ee" to "ah".</summary>
    public static AudioClip Shriek(int variant)
    {
        var r = new System.Random(2100 + variant);
        float len = Range(r, 0.9f, 1.2f);
        var d = New(len);
        float baseF = Range(r, 330f, 420f);
        var F1 = new Biquad(); var F2 = new Biquad(); var F3 = new Biquad();
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, u = t / len;
            if ((i & 31) == 0)
            {
                F1.Set(2, Mathf.Lerp(420f, 850f, u), 4f);
                F2.Set(2, Mathf.Lerp(2300f, 1300f, u), 5f);
                F3.Set(2, 3100f, 6f);
            }
            float f0 = baseF * (1f + 0.35f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.4f)) - 0.3f * u) * (1f + Rnd(r) * 0.01f + 0.03f * Mathf.Sin(t * 41f));
            ph += f0 / Rate; ph -= Mathf.Floor(ph);
            float src = (ph * 2f - 1f) + Rnd(r) * 0.6f;               // raspy: saw + lots of breath
            float v = F1.Process(src) + F2.Process(src) * 0.8f + F3.Process(src) * 0.4f;
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((len - t) / 0.35f);
            d[i] = Tanh(v * 4f) * env;                                 // strained, torn vocal folds
        }
        Reverb(d, 1.0f, 0.12f, 4000f);
        return Finish("ZombieShriek" + variant, d, Level.Shriek, 1.4f);
    }

    // ------------------------------------------------------------------ positional one-shots

    static AudioSource[] pool;
    static int poolNext;

    /// <summary>Plays a clip in 3D at a world point from a small pool of sources (no allocations).</summary>
    public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f)
    {
        if (!clip) return;
        if (pool == null || !pool[0])
        {
            var root = new GameObject("SfxPool");
            Object.DontDestroyOnLoad(root);
            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("Sfx" + i);
                go.transform.SetParent(root.transform, false);
                var s = pool[i] = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 1.5f;
                s.maxDistance = 60f;
                s.dopplerLevel = 0f;
                s.priority = 96;
            }
        }
        var src = pool[poolNext];
        poolNext = (poolNext + 1) % pool.Length;
        src.transform.position = pos;
        src.pitch = 1f;
        src.clip = clip;
        src.volume = volume;
        src.Play();
    }
}
