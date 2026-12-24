using UnityEngine;

/// <summary>
/// Procedural sound kit so the demo needs no audio assets.
/// Sounds are built from layered parts (transient crack, filtered noise body, pitched thump,
/// mechanical clicks, metal rings), placed in a space with a small reverb and echoes, then
/// soft-clipped and normalised to a fixed peak level so every sound has a deliberate loudness.
/// Each sound is rendered several times with different noise and small tuning changes
/// (<see cref="Bank"/>), which sounds more natural than pitch-shifting one clip.
/// </summary>
public static partial class Sfx
{
    public const int Rate = 44100;

    // Mix levels (peak dBFS of each rendered clip). One table so the balance is easy to read and tune.
    public static class Level
    {
        // Measured short-term loudness at the source after these peaks (dB, 400 ms RMS):
        // sniper -5, shotgun -7, pistol -12 | kick -20, parry -18..-20, groan -16, shriek -12 (both 3D, quieter with distance)
        // flesh -22, pump/bolt -24 | magazine/shell -27..-33, swish -29, dry fire -33, flashlight -38
        // steps -30 (x gait: sprint -32, walk -37, crouch -44; zombie drag/crawl -32), landing -17, grapple fire -22, reel -31
        // wind bed -36, crickets -40, distant events -29..-33
        public const float Shotgun = -0.5f, Sniper = -0.5f, Pistol = -1f, Tmp = -3f;
        public const float Parry = -6f, Kick = -9f, Flesh = -7f, Groan = -7f, Shriek = -9f;
        public const float Action = -5f;   // pump, bolt
        public const float Reload = -10f;  // magazine, shells
        public const float Swish = -12f, GuardUp = -15f, DryFire = -4f, Impact = -4f, Ui = -7f;
        // Movement: steps are scaled further by gait in RE4Footsteps (crouch quiet, sprint full).
        // Fights: zombie swings/lunges, falls and gore are 3D at the zombie; blows, bites and grunts are yours.
        public const float ZombieSwing = -6f, ZombieTell = -5f, BodyFall = -7f, LimbOff = -2f, BodyBlow = -4f, Bite = -5f, Pain = -8f;
        // measured: swing -17, lunge -15, body fall -18, limb off -18 (at 1.5 m), blow -16, bite -14, grunt -20
        public const float Holster = -16f, Equip = -14f; // weapon switching
        public const float PoleSway = -13f, LampHum = -24f; // lamp posts: landing on one, the lamp buzzing nearby
        public const float Pickup = -10f; // ammo / health / bolts picked up (2D)
        public const float Step = -13f, Land = -6f, Scuff = -16f, SlideStart = -9f, SlideLoop = -13f, ZombieDrag = -17f, CrawlSlap = -15f;
        public const float GrappleFire = -6f, GrappleBite = -4f, GrappleTaut = -10f, GrappleReel = -16f, GrappleRelease = -11f;
        public const float GliderOpen = -6f, GliderClose = -13f;
        // Ambience beds sit well under everything; distant events are faint.
        public const float Wind = -24f, Crickets = -26f, WindRush = -8f, Distant = -24f;
        // Bolt thrower: the shot is quiet (string + limbs), the mine blast is as loud as a shotgun.
        public const float PlankHammer = -9f, PlankThud = -4f, PlankCrack = -3f; // barricades
        public const float BoltShot = -6f, BoltCrank = -10f, BoltThud = -5f, MineBeep = -14f, Explosion = -3.5f;
        // Rocket: launch is loud (backblast), the motor roar is a 3D loop on the rocket.
        // measured: rocket blast -4 (loudest sound in the game), mine -7, launch -7.5, motor -24, load -28, tinnitus -30
        public const float RocketLaunch = -1f, RocketMotor = -8f, RocketBlast = -0.3f, Tinnitus = -24f;
        public const float GrenadePin = -12f, GrenadeBounce = -8f, FlashBang = -1.5f;
        public const float FireIgnite = -3f, FireLoop = -14f;
        public const float Magnum = -0.5f; // as loud as the shotgun, sharper
        public const float Rifle = -1f;    // between the pistol and the bolt-action sniper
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

    /// <summary>Magnum revolver: a bigger, harder crack than the pistol, heavy chest punch, long rolling echo.
    /// No slide noise (revolver), but the cylinder ticks round.</summary>
    public static Bank MagnumShot() => new Bank(3, v =>
    {
        var r = new System.Random(130 + v); float tune = Range(r, 0.96f, 1.04f);
        var d = New(2.6f);
        Noise(d, r, 0f, 1300f, 1.3f, 2000f, 16000f, 0.0001f);   // crack
        Noise(d, r, 0f, 30f, 0.9f, 110f, 3600f * tune, 0.001f);  // blast body
        Thump(d, 0f, 140f * tune, 44f * tune, 22f, 10f, 1.4f);   // punch
        Click(d, r, 0.03f, 2100f * tune, 0.08f);                 // cylinder indexing
        Reverb(d, 2.2f, 0.3f, 3000f, 0.014f);
        Echo(d, Range(r, 0.26f, 0.32f), 0.26f, 2000f);
        Echo(d, Range(r, 0.7f, 0.85f), 0.13f, 1200f);
        return Finish("MagnumShot" + v, d, Level.Magnum, 2.6f);
    });

    /// <summary>Revolver reload start: cylinder latch, cylinder swings out, ejector rod, six cases rain down.</summary>
    public static Bank CylinderOut() => new Bank(2, v =>
    {
        var r = new System.Random(140 + v);
        var d = New(1.2f);
        Click(d, r, 0f, 2600f, 0.6f);                                 // latch
        Clack(d, r, 0.06f, 1900f, 0.5f);                              // cylinder swings out
        Sweep(d, r, 0.25f, 0.08f, 1500f, 3000f, 2f, 0.25f);           // ejector rod
        for (int i = 0; i < 6; i++) Brass(d, r, Range(r, 0.45f, 0.75f), 0.05f); // cases hit the floor
        return Finish("CylinderOut" + v, d, Level.Reload);
    });

    /// <summary>Revolver reload end: speed loader seated, released, cylinder snapped shut.</summary>
    public static Bank CylinderIn() => new Bank(2, v =>
    {
        var r = new System.Random(150 + v);
        var d = New(0.5f);
        Sweep(d, r, 0f, 0.06f, 1200f, 2600f, 2f, 0.3f);               // rounds slide into the chambers
        Click(d, r, 0.07f, 2400f, 0.5f);                              // loader released
        Clack(d, r, 0.2f, 1700f, 0.9f);                               // cylinder snapped shut
        Click(d, r, 0.24f, 3000f, 0.3f);
        Reverb(d, 0.4f, 0.08f, 5000f);
        return Finish("CylinderIn" + v, d, Level.Reload + 2f);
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

    /// <summary>Semi-auto rifle: supersonic crack like the sniper but a shorter, lighter body and tail,
    /// plus the action cycling (it fires as fast as you pull).</summary>
    public static Bank RifleShot() => new Bank(4, v =>
    {
        var r = new System.Random(330 + v); float tune = Range(r, 0.96f, 1.04f);
        var d = New(2.2f);
        Noise(d, r, 0f, 1600f, 1.2f, 2400f, 16000f, 0.0001f);   // crack
        Noise(d, r, 0f, 40f, 0.8f, 120f, 4000f * tune, 0.001f);   // body
        Thump(d, 0f, 130f * tune, 46f * tune, 22f, 11f, 1.1f);    // punch
        Clack(d, r, 0.035f, 2200f * tune, 0.14f);                  // bolt carrier cycling
        Brass(d, r, Range(r, 0.5f, 0.65f), 0.03f);
        Reverb(d, 2.0f, 0.28f, 3000f, 0.014f);
        Echo(d, Range(r, 0.3f, 0.36f), 0.24f, 2000f);
        Echo(d, Range(r, 0.8f, 0.95f), 0.12f, 1200f);
        return Finish("RifleShot" + v, d, Level.Rifle, 2.4f);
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

    /// <summary>Bolt thrower shot: string slap, limbs thrumming, the bolt hissing away. No muzzle blast.</summary>
    public static Bank BoltShot() => new Bank(3, v =>
    {
        var r = new System.Random(950 + v); float tune = Range(r, 0.95f, 1.05f);
        var d = New(0.7f);
        Noise(d, r, 0f, 300f, 0.9f, 400f, 6000f, 0.0003f);         // string slap on the stops
        Thump(d, 0f, 150f * tune, 95f * tune, 30f, 14f, 0.8f);      // limbs snapping forward
        Metal(d, r, 0f, 210f * tune, 18f, 0.18f, 3);                // string twang
        Sweep(d, r, 0.01f, 0.25f, 5000f, 1800f, 3f, 0.12f);         // bolt hissing away
        Clack(d, r, 0.002f, 1300f * tune, 0.3f);                    // trigger sear / latch
        Reverb(d, 0.6f, 0.12f, 4000f);
        return Finish("BoltShot" + v, d, Level.BoltShot, 1.4f);
    });

    /// <summary>
    /// Bolt thrower reload, timed to the viewmodel (fractions of reloadTime): the string is drawn back from
    /// 5% to 62% (smoothstep, so the ratchet clicks bunch up at the slow start and end and spread out in the
    /// middle), rising in pitch as the limbs load up and creak; the latch catches at 62%; a bolt (or a mine)
    /// is pulled from the quiver and laid on the rail by 75%.
    /// </summary>
    public static Bank BoltCock(float reloadTime, bool mine) => new Bank(2, v =>
    {
        var r = new System.Random((mine ? 990 : 960) + v);
        var d = New(reloadTime);
        float T(float frac) => frac * reloadTime;

        const int clicks = 9;
        for (int i = 1; i <= clicks; i++)
        {
            float p = i / (float)(clicks + 1);                          // equal steps of string travel
            float u = 0.5f - Mathf.Sin(Mathf.Asin(1f - 2f * p) / 3f);   // inverse smoothstep: when the string gets there
            Click(d, r, T(Mathf.Lerp(0.05f, 0.62f, u)), Mathf.Lerp(2100f, 2900f, p) * Range(r, 0.97f, 1.03f), Mathf.Lerp(0.25f, 0.4f, p));
        }
        Sweep(d, r, T(0.12f), T(0.48f), 380f, 560f, 20f, 0.09f);       // limbs creaking under load
        Sweep(d, r, T(0.05f), T(0.57f), 900f, 1600f, 1.2f, 0.12f);      // hand and string along the stock
        Clack(d, r, T(0.62f), 1500f, 0.85f);                            // latch catches the string
        Thump(d, T(0.62f), 140f, 100f, 40f, 30f, 0.25f);

        if (mine)
        {
            Sweep(d, r, T(0.66f), T(0.08f), 800f, 1600f, 1.2f, 0.25f);  // pulled from the pouch
            Thock(d, r, T(0.75f), 240f, 0.45f);                         // heavy head set on the rail
            Clack(d, r, T(0.75f), 1900f, 0.35f);
        }
        else
        {
            Sweep(d, r, T(0.65f), T(0.09f), 2000f, 4200f, 3f, 0.25f);   // shaft drawn out of the quiver
            for (int i = 0; i < 3; i++) Click(d, r, T(Range(r, 0.66f, 0.72f)), Range(r, 1700f, 2300f), 0.1f); // the others rattle
            Sweep(d, r, T(0.74f), T(0.06f), 3000f, 2200f, 3f, 0.18f);   // slid down the rail
            Click(d, r, T(0.75f), 2300f, 0.35f);                         // nock seats on the string
        }
        Reverb(d, 0.4f, 0.08f, 5000f);
        return Finish((mine ? "MineCock" : "BoltCock") + v, d, Level.BoltCrank);
    });

    /// <summary>End of the bolt thrower reload: the retaining clip snaps down over the loaded bolt.</summary>
    public static Bank BoltClip() => new Bank(2, v =>
    {
        var r = new System.Random(980 + v);
        var d = New(0.25f);
        Click(d, r, 0f, Range(r, 2700f, 3100f), 0.8f);
        Metal(d, r, 0.003f, Range(r, 3600f, 4200f), 40f, 0.12f, 2);   // spring
        return Finish("BoltClip" + v, d, Level.Reload + 3f);
    });

    /// <summary>Lifting what's on the rail back off (to swap bolts for mines or back).</summary>
    public static Bank BoltUnload() => new Bank(2, v =>
    {
        var r = new System.Random(985 + v);
        var d = New(0.35f);
        Click(d, r, 0f, 2600f, 0.5f);                                   // clip flipped up
        Sweep(d, r, 0.03f, 0.14f, 2600f, 1500f, 2.5f, 0.3f);           // slid off the rail
        Thock(d, r, 0.2f, 260f, 0.3f);                                  // back in the quiver/pouch
        return Finish("BoltUnload" + v, d, Level.Reload);
    });

    /// <summary>A bolt burying itself in a wall: hard thunk plus a shaft vibrating.</summary>
    public static Bank BoltThud() => new Bank(3, v =>
    {
        var r = new System.Random(970 + v);
        var d = New(0.5f);
        Noise(d, r, 0f, 250f, 0.8f, 300f, 5000f, 0.0002f);
        Thump(d, 0f, 220f, 140f, 60f, 40f, 0.6f);
        Metal(d, r, 0.005f, Range(r, 520f, 640f), 14f, 0.12f, 2);   // shaft wobble
        return Finish("BoltThud" + v, d, Level.BoltThud);
    });

    /// <summary>Mine arming / proximity beep. fast = triggered.</summary>
    public static AudioClip MineBeep(bool fast)
    {
        var d = New(0.12f);
        float hz = fast ? 2400f : 1800f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Min(1f, t / 0.003f) * Mathf.Clamp01((0.09f - t) / 0.01f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * hz * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * hz * t)) * env * 0.5f;
        }
        return Finish(fast ? "MineBeepFast" : "MineBeep", d, Level.MineBeep);
    }

    /// <summary>
    /// Explosion. big = rocket (huge), otherwise a mine. Layers: the shock front's crack, a sub-bass pressure
    /// wave, the fireball's roar, then debris raining down (chunks, grit, a little glass) and the blast rolling
    /// back off the buildings as darker and darker echoes.
    /// </summary>
    public static Bank Explosion(bool big = false) => new Bank(3, v =>
    {
        var r = new System.Random((big ? 1020 : 980) + v); float tune = Range(r, 0.94f, 1.06f);
        float k = big ? 1f : 0.6f;
        var d = New(big ? 5f : 3.4f);
        Noise(d, r, 0f, 600f, 1.2f, 1200f, 14000f, 0.0001f);                 // shock front
        Noise(d, r, 0f, 90f, 0.8f, 300f, 6000f, 0.0005f);
        Thump(d, 0f, 70f * tune, (big ? 24f : 32f) * tune, 6f, big ? 2.2f : 3.5f, 1.8f); // pressure wave
        Thump(d, 0.004f, 140f, 60f, 20f, 9f, 0.7f);
        Noise(d, r, 0.01f, big ? 2.6f : 4.5f, 1.2f, 30f, 900f * tune, 0.03f); // fireball roar
        Noise(d, r, 0.01f, big ? 5f : 8f, 0.35f, 900f, 3500f, 0.02f);
        int chunks = big ? 16 : 8;
        for (int i = 0; i < chunks; i++)                                       // debris coming down
        {
            float t = Range(r, 0.3f, big ? 2.4f : 1.4f);
            if (r.NextDouble() < 0.6) Thock(d, r, t, Range(r, 150f, 500f), Range(r, 0.05f, 0.2f) * k);
            else Click(d, r, t, Range(r, 1500f, 3500f), Range(r, 0.03f, 0.1f) * k);
        }
        for (int i = 0; i < (big ? 20 : 8); i++)                               // grit and dust pattering
            Noise(d, r, Range(r, 0.4f, big ? 2.8f : 1.6f), 400f, Range(r, 0.02f, 0.06f), 2500f, 9000f);
        if (big) for (int i = 0; i < 3; i++) Metal(d, r, Range(r, 0.5f, 1.6f), Range(r, 2800f, 4200f), 25f, 0.05f, 3); // glass
        Reverb(d, big ? 3.5f : 2.8f, big ? 0.4f : 0.35f, 2200f, 0.02f);
        Echo(d, Range(r, 0.3f, 0.4f), 0.35f, 1500f);                           // rolling off the buildings
        Echo(d, Range(r, 0.7f, 0.9f), 0.22f, 900f);
        Echo(d, Range(r, 1.3f, 1.6f), 0.12f, 600f);
        if (big) Echo(d, Range(r, 2.1f, 2.5f), 0.07f, 450f);
        return Finish((big ? "RocketBlast" : "Explosion") + v, d, big ? Level.RocketBlast : Level.Explosion, 3f);
    });

    /// <summary>Ear ringing after a blast close by: a high, slightly beating tone that slowly fades.</summary>
    public static AudioClip Tinnitus()
    {
        var r = new System.Random(1030);
        var d = New(4f);
        float hz = Range(r, 3600f, 4200f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Clamp01(t / 0.15f) * Mathf.Exp(-t * 0.9f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * hz * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * (hz * 1.004f) * t)) * env;
        }
        return Finish("Tinnitus", d, Level.Tinnitus);
    }

    /// <summary>Rocket launch: igniter crack, the backblast blowing out behind you, the tube ringing, and the
    /// rocket's motor catching and roaring away downrange.</summary>
    public static Bank RocketLaunch() => new Bank(2, v =>
    {
        var r = new System.Random(990 + v); float tune = Range(r, 0.96f, 1.04f);
        var d = New(2.8f);
        Noise(d, r, 0f, 700f, 1.1f, 1000f, 14000f, 0.0001f);         // igniter / launch charge crack
        Noise(d, r, 0f, 7f, 1.0f, 50f, 2600f * tune, 0.004f);         // backblast roar
        Noise(d, r, 0f, 25f, 0.4f, 2000f, 8000f, 0.002f);             // hiss of the blast
        Thump(d, 0f, 110f * tune, 40f * tune, 16f, 8f, 1.3f);         // tube punch on your shoulder
        Metal(d, r, 0.002f, 330f * tune, 10f, 0.2f, 4);              // tube rings
        // Motor catches a few metres out and roars away: pitch falls, it gets duller and quieter.
        var bp = new Biquad(); var lp = new Biquad();
        int s0 = (int)(0.08f * Rate);
        for (int i = s0; i < d.Length; i++)
        {
            float t = (i - s0) / (float)Rate;
            if ((i & 31) == 0) { bp.Set(2, Mathf.Lerp(1800f, 500f, Mathf.Clamp01(t / 1.6f)), 0.8f); lp.Set(0, Mathf.Lerp(7000f, 1200f, Mathf.Clamp01(t / 1.8f)), 0.7f); }
            float env = Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * 1.8f);
            float crackle = r.NextDouble() < 0.01 ? Rnd(r) * 3f : 0f;
            d[i] += lp.Process(bp.Process(Rnd(r) + crackle)) * env * 0.9f;
        }
        Reverb(d, 2.4f, 0.3f, 3000f, 0.015f);
        Echo(d, Range(r, 0.3f, 0.38f), 0.22f, 1800f);
        Echo(d, Range(r, 0.8f, 0.95f), 0.1f, 1000f);
        return Finish("RocketLaunch" + v, d, Level.RocketLaunch, 2.4f);
    });

    /// <summary>Rocket motor in flight (loop): a rough roar with the crackle of burning propellant.
    /// RE4Rocket raises its pitch as the rocket speeds up.</summary>
    public static AudioClip RocketMotor()
    {
        var r = new System.Random(995);
        const float len = 1.5f;
        var d = New(len + 0.15f);
        Noise(d, r, 0f, 0f, 0.8f, 120f, 3000f, 0.0001f);                // roar
        Noise(d, r, 0f, 0f, 0.2f, 3000f, 9000f, 0.0001f);               // hiss
        var flutter = Drift(r, 8f, 25f);
        for (int i = 0; i < d.Length; i++) d[i] *= 0.75f + 0.25f * flutter(i / (float)Rate); // rough burn
        var hp = Biquad.HighPass(1200f);
        for (int i = 0; i < d.Length; i++)                                // crackle: random pops of all sizes
        {
            float pop = r.NextDouble() < 0.004 ? Rnd(r) * Range(r, 0.5f, 3f) : 0f;
            d[i] += hp.Process(pop) * 0.6f;
        }
        return Finish("RocketMotor", Loop(d, len, 0.15f), Level.RocketMotor, 1.5f);
    }

    /// <summary>Flash grenade: a very sharp, bright bang with no deep boom, ringing off the walls.</summary>
    public static Bank FlashBang() => new Bank(2, v =>
    {
        var r = new System.Random(1200 + v);
        var d = New(2.2f);
        Noise(d, r, 0f, 900f, 1.2f, 1500f, 16000f, 0.0001f);       // crack
        Noise(d, r, 0f, 16f, 0.9f, 500f, 9000f, 0.001f);            // blast: short but fierce
        Thump(d, 0f, 260f, 120f, 40f, 30f, 0.5f);                   // a little body, far less than a frag
        Metal(d, r, 0.002f, Range(r, 1800f, 2200f), 12f, 0.06f, 3); // canister ring
        Reverb(d, 1.8f, 0.3f, 6000f, 0.01f);
        Echo(d, Range(r, 0.2f, 0.26f), 0.25f, 4000f);
        Echo(d, Range(r, 0.5f, 0.6f), 0.12f, 2500f);
        // The charge burns out in the canister: a fizzing hiss with crackles, and the hot can ticking.
        Noise(d, r, 0.05f, 3f, 0.05f, 3000f, 10000f, 0.05f, 1.1f);
        for (int i = 0; i < 25; i++) Noise(d, r, Range(r, 0.06f, 1f), 900f, Range(r, 0.02f, 0.07f), 2500f, 12000f, 0.0002f, 0.01f);
        for (int i = 0; i < 3; i++) Click(d, r, Range(r, 0.6f, 1.8f), Range(r, 3500f, 4500f), 0.015f);
        return Finish("FlashBang" + v, d, Level.FlashBang, 4f);
    });

    /// <summary>Grenade let go: the spoon (safety lever) flips off with a bright ping as the striker snaps.</summary>
    public static Bank SpoonRelease() => new Bank(3, v =>
    {
        var r = new System.Random(1150 + v);
        var d = New(0.5f);
        Click(d, r, 0f, 2600f, 0.6f);                                // striker hits the primer
        Metal(d, r, 0.01f, Range(r, 3000f, 3600f), 14f, 0.35f, 3);   // spoon springs off, ringing
        Metal(d, r, Range(r, 0.3f, 0.4f), Range(r, 3000f, 3600f), 30f, 0.08f, 3); // spoon lands somewhere
        return Finish("SpoonRelease" + v, d, Level.GrenadePin);
    });

    /// <summary>Flash canister bouncing: a light, hollow aluminium tink (a frag is a heavy steel clunk).</summary>
    public static Bank FlashBounce() => new Bank(3, v =>
    {
        var r = new System.Random(1160 + v);
        var d = New(0.4f);
        Noise(d, r, 0f, 400f, 0.5f, 1500f, 10000f, 0.0002f);
        Metal(d, r, 0f, Range(r, 1300f, 1700f), 20f, 0.6f, 4);       // thin-walled can
        Thump(d, 0f, 420f, 340f, 40f, 60f, 0.2f);                     // hollow body
        return Finish("FlashBounce" + v, d, Level.GrenadeBounce);
    });

    /// <summary>Incendiary burst: glass/canister cracking, then a deep whoosh of fuel catching.</summary>
    public static Bank FireIgnite() => new Bank(2, v =>
    {
        var r = new System.Random(1300 + v);
        var d = New(1.6f);
        Noise(d, r, 0f, 600f, 0.7f, 1500f, 12000f, 0.0002f);           // canister cracks
        Metal(d, r, 0f, Range(r, 2400f, 3000f), 30f, 0.08f, 3);         // casing ring
        Sweep(d, r, 0.02f, 0.5f, 250f, 1400f, 0.8f, 0.9f);              // fuel catching: whoomp
        Thump(d, 0.03f, 90f, 50f, 12f, 8f, 0.7f);
        Noise(d, r, 0.1f, 2.5f, 0.35f, 200f, 4000f, 0.08f);             // roar settling into the burn
        Reverb(d, 1.2f, 0.2f, 3500f);
        return Finish("FireIgnite" + v, d, Level.FireIgnite, 1.8f);
    });

    /// <summary>Burning fuel (loop): low roar with crackles and pops.</summary>
    public static AudioClip FireLoop()
    {
        var r = new System.Random(1350);
        const float len = 2f;
        var d = New(len + 0.2f);
        Noise(d, r, 0f, 0f, 0.5f, 80f, 1200f, 0.0001f);                 // roar
        var flutter = Drift(r, 3f, 15f);
        for (int i = 0; i < d.Length; i++) d[i] *= 0.7f + 0.3f * flutter(i / (float)Rate);
        for (int k = 0; k < 70; k++)                                     // crackles
            Click(d, r, Range(r, 0f, len + 0.1f), Range(r, 1200f, 4000f), Range(r, 0.05f, 0.3f));
        return Finish("FireLoop", Loop(d, len, 0.2f), Level.FireLoop, 1.3f);
    }

    /// <summary>Grenade drawn: pin pulled (ring scrape, click), spoon held.</summary>
    public static Bank GrenadePin() => new Bank(2, v =>
    {
        var r = new System.Random(1100 + v);
        var d = New(0.5f);
        Sweep(d, r, 0.02f, 0.08f, 2500f, 4200f, 3f, 0.25f);   // pin sliding out
        Click(d, r, 0.1f, 3400f, 0.6f);                        // pin free
        Metal(d, r, 0.12f, 2900f, 40f, 0.08f, 3);              // ring jingle
        return Finish("GrenadePin" + v, d, Level.GrenadePin);
    });

    /// <summary>Grenade body hitting the ground: dull steel clunk with a short ring.</summary>
    public static Bank GrenadeBounce() => new Bank(3, v =>
    {
        var r = new System.Random(1150 + v);
        var d = New(0.35f);
        Thock(d, r, 0f, Range(r, 280f, 360f), 0.6f);
        Metal(d, r, 0f, Range(r, 1300f, 1700f), 45f, 0.2f, 3);
        return Finish("GrenadeBounce" + v, d, Level.GrenadeBounce);
    });

    /// <summary>
    /// Rocket launcher reload, timed to the viewmodel (the rocket shows in the tube at 60%): rear cover flipped
    /// open, the next rocket pulled from the back, slid scraping down the tube, then seated with a clunk.
    /// </summary>
    public static Bank RocketLoad(float reloadTime) => new Bank(2, v =>
    {
        var r = new System.Random(1040 + v);
        var d = New(reloadTime * 0.75f);
        float T(float f) => f * reloadTime;
        Clack(d, r, T(0.04f), 1300f, 0.6f);                                 // rear cover latch
        Thock(d, r, T(0.08f), 260f, 0.3f);
        Sweep(d, r, T(0.15f), T(0.18f), 600f, 1500f, 1f, 0.35f);            // reaching back, pack and sling
        Thock(d, r, T(0.33f), 200f, 0.35f);                                  // rocket pulled free
        Sweep(d, r, T(0.42f), T(0.17f), 700f, 1900f, 2f, 0.4f);             // sliding down the tube...
        Metal(d, r, T(0.45f), 330f, 14f, 0.06f, 3);                          // ...tube resonating
        Thock(d, r, T(0.6f), 180f, 0.6f);                                    // seated
        Clack(d, r, T(0.6f), 1100f, 0.7f);
        Reverb(d, 0.5f, 0.08f, 4000f);
        return Finish("RocketLoad" + v, d, Level.Reload);
    });

    /// <summary>End of the rocket reload: cover shut and the firing switch armed.</summary>
    public static Bank RocketArm() => new Bank(2, v =>
    {
        var r = new System.Random(1050 + v);
        var d = New(0.35f);
        Clack(d, r, 0f, 1500f, 0.6f);
        Click(d, r, 0.14f, 3200f, 0.7f);                                     // arming switch
        return Finish("RocketArm" + v, d, Level.Reload + 3f);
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

    /// <summary>Knife snapped up into guard: cloth, and the edge singing for an instant.</summary>
    public static Bank GuardUp() => new Bank(3, v =>
    {
        var r = new System.Random(1450 + v);
        var d = New(0.3f);
        Sweep(d, r, 0f, 0.09f, 700f, 2400f, 1.3f, 0.6f);
        Metal(d, r, 0.03f, Range(r, 2300f, 2700f), 26f, 0.22f, 3);
        return Finish("GuardUp" + v, d, Level.GuardUp);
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

    // ------------------------------------------------------------------ footsteps

    public enum Surface { Concrete, Metal, Wood, Gravel }

    static readonly System.Collections.Generic.Dictionary<Material, Surface> surfaces =
        new System.Collections.Generic.Dictionary<Material, Surface>();

    /// <summary>Tags materials with the footstep surface they sound like (untagged = concrete).</summary>
    public static void SetSurface(Surface s, params Material[] mats)
    {
        foreach (var m in mats) if (m) surfaces[m] = s;
    }

    static readonly System.Collections.Generic.List<(Bounds area, Surface surface)> zones =
        new System.Collections.Generic.List<(Bounds, Surface)>();

    /// <summary>An area that sounds like a surface when the collider underfoot is untagged
    /// (for ground decals that have no collider of their own, e.g. the construction site's dirt).</summary>
    public static void SetSurfaceZone(Bounds area, Surface s)
    {
        if (!zones.Contains((area, s))) zones.Add((area, s)); // the city is rebuilt each play session
    }

    public static Surface SurfaceOf(Collider c, Vector3 point)
    {
        if (c && c.TryGetComponent<Renderer>(out var r) && r.sharedMaterial
            && surfaces.TryGetValue(r.sharedMaterial, out var s)) return s;
        foreach (var z in zones) if (z.area.Contains(point)) return z.surface;
        return Surface.Concrete;
    }

    /// <summary>One footfall: heel strike, then the roll onto the toe, coloured by the surface.</summary>
    public static Bank Footstep(Surface surf) => new Bank(8, v =>
    {
        var r = new System.Random(3000 + (int)surf * 50 + v);
        var d = New(0.35f);
        float toe = Range(r, 0.055f, 0.09f), heel = Range(r, 0.8f, 1.1f);
        switch (surf)
        {
            case Surface.Concrete:
                Thump(d, 0f, 110f, 65f, 50f, 45f, 0.45f * heel);
                Noise(d, r, 0f, 70f, 0.6f * heel, 120f, 1800f, 0.002f);      // rubber heel slap
                Noise(d, r, 0f, 170f, 0.16f, 2500f, 9000f);                   // grit under the sole
                Noise(d, r, toe, 90f, 0.3f, 200f, 2500f, 0.004f);
                Noise(d, r, toe, 140f, 0.08f, 3000f, 9000f, 0.004f);
                break;
            case Surface.Metal:
                Thump(d, 0f, 120f, 75f, 50f, 40f, 0.4f * heel);
                Noise(d, r, 0f, 80f, 0.45f * heel, 150f, 2500f, 0.002f);
                Metal(d, r, 0f, Range(r, 170f, 260f), 14f, 0.45f * heel, 4); // hollow sheet boom
                Noise(d, r, toe, 90f, 0.25f, 300f, 3000f, 0.004f);
                Metal(d, r, toe, Range(r, 300f, 420f), 22f, 0.15f, 3);
                break;
            case Surface.Wood:
                Thump(d, 0f, 160f, 115f, 40f, 30f, 0.6f * heel);              // board resonance
                Noise(d, r, 0f, 55f, 0.5f * heel, 100f, 1400f, 0.002f);
                Noise(d, r, toe, 80f, 0.25f, 150f, 1600f, 0.004f);
                if (r.NextDouble() < 0.4) Sweep(d, r, toe, Range(r, 0.1f, 0.18f), Range(r, 450f, 650f), Range(r, 350f, 500f), 20f, 0.08f); // creak
                break;
            default: // gravel, dirt, sand: a crunch of many small grains
                Thump(d, 0f, 100f, 70f, 50f, 50f, 0.3f * heel);
                Noise(d, r, 0f, 60f, 0.35f * heel, 300f, 3000f, 0.004f);
                for (int i = 0; i < 45; i++)
                {
                    float t = Mathf.Pow((float)r.NextDouble(), 1.6f) * (toe + 0.1f);
                    Noise(d, r, t, Range(r, 600f, 1400f), Range(r, 0.04f, 0.18f), 1200f, 11000f, 0.0002f, 0.012f);
                }
                break;
        }
        Reverb(d, 0.35f, 0.05f, 5000f);
        return Finish("Step" + surf + v, d, Level.Step, 1.3f);
    });

    static Bank[] sharedSteps;

    /// <summary>Footstep banks shared by everyone (built once).</summary>
    public static Bank SharedFootstep(Surface surf)
    {
        if (sharedSteps == null)
        {
            var kinds = (Surface[])System.Enum.GetValues(typeof(Surface));
            sharedSteps = new Bank[kinds.Length];
            foreach (var k in kinds) sharedSteps[(int)k] = Footstep(k);
        }
        return sharedSteps[(int)surf];
    }

    /// <summary>A zombie's dragged foot: a long, uneven scrape of sole and toe along the ground.</summary>
    public static Bank ZombieDrag() => new Bank(4, v =>
    {
        var r = new System.Random(3200 + v);
        float len = Range(r, 0.25f, 0.4f);
        var d = New(len + 0.1f);
        Sweep(d, r, 0f, len, Range(r, 350f, 500f), Range(r, 800f, 1200f), 1.2f, 0.5f);   // sole scraping
        Sweep(d, r, len * 0.2f, len * 0.7f, 2200f, 3500f, 1.5f, 0.12f);                 // grit
        for (int i = 0; i < 6; i++) Noise(d, r, Range(r, 0f, len), 500f, Range(r, 0.04f, 0.1f), 1500f, 8000f, 0.0003f, 0.01f); // catches
        Thump(d, len * 0.8f, 100f, 70f, 40f, 50f, 0.2f);                                 // foot settles
        return Finish("ZombieDrag" + v, d, Level.ZombieDrag);
    });

    /// <summary>A crawling zombie hauling itself along: palm slap on the ground, then the body dragged after it.</summary>
    public static Bank CrawlSlap() => new Bank(4, v =>
    {
        var r = new System.Random(3250 + v);
        var d = New(0.5f);
        Noise(d, r, 0f, 110f, 1f, 300f, 5000f, 0.0005f);                                 // palm slap
        Thump(d, 0f, 170f, 110f, 40f, 45f, 0.45f);
        Sweep(d, r, 0.06f, Range(r, 0.25f, 0.35f), 650f, 280f, 1f, 0.45f);              // clothes and body sliding
        return Finish("CrawlSlap" + v, d, Level.CrawlSlap, 1.3f);
    });

    /// <summary>Both feet hitting the ground after a fall, with gear rattling.</summary>
    public static Bank Land() => new Bank(3, v =>
    {
        var r = new System.Random(3300 + v);
        var d = New(0.6f);
        float second = Range(r, 0.02f, 0.045f);
        Thump(d, 0f, 95f, 50f, 30f, 18f, 1f);
        Noise(d, r, 0f, 35f, 0.7f, 80f, 1500f, 0.002f);
        Thump(d, second, 105f, 55f, 30f, 22f, 0.6f);
        Noise(d, r, second, 45f, 0.4f, 100f, 1800f, 0.002f);
        Sweep(d, r, 0f, 0.18f, 700f, 1600f, 1f, 0.15f);                 // clothes
        for (int i = 0; i < 4; i++) Click(d, r, Range(r, 0.02f, 0.14f), Range(r, 2300f, 4000f), Range(r, 0.05f, 0.12f)); // kit rattle
        Reverb(d, 0.6f, 0.08f, 4000f);
        return Finish("Land" + v, d, Level.Land, 1.6f);
    });

    /// <summary>Push-off scuff and clothing rustle (jumps, grabbing a ledge).</summary>
    public static Bank Scuff() => new Bank(3, v =>
    {
        var r = new System.Random(3400 + v);
        var d = New(0.3f);
        Noise(d, r, 0f, 40f, 0.5f, 250f, 3500f, 0.008f);
        Sweep(d, r, 0.01f, Range(r, 0.15f, 0.22f), 700f, 1900f, 1f, 0.3f);
        return Finish("Scuff" + v, d, Level.Scuff);
    });

    /// <summary>Dropping into a slide: hip and heel hit the ground, cloth drags, grit skitters off.</summary>
    public static Bank SlideStart() => new Bank(3, v =>
    {
        var r = new System.Random(3450 + v);
        var d = New(0.45f);
        Thump(d, 0f, 120f, 60f, 40f, 22f, 0.55f);
        Noise(d, r, 0.005f, 14f, 0.6f, 300f, 4200f, 0.01f);
        Sweep(d, r, 0.02f, Range(r, 0.24f, 0.34f), 2400f, 700f, 0.9f, 0.5f);
        for (int i = 0; i < 9; i++) Click(d, r, Range(r, 0.05f, 0.34f), Range(r, 1800f, 5200f), Range(r, 0.05f, 0.16f));
        return Finish("SlideStart" + v, d, Level.SlideStart, 1.4f);
    });

    /// <summary>
    /// Sliding along (loop): grit under cloth and boot soles, over the note of what's underneath. RE4SlideFx sets volume
    /// and pitch from the speed.
    /// </summary>
    public static AudioClip SlideLoop(Surface s)
    {
        var r = new System.Random(3470 + (int)s);
        const float len = 1.6f;
        var d = New(len + 0.2f);
        bool metal = s == Surface.Metal, wood = s == Surface.Wood, gravel = s == Surface.Gravel;
        Noise(d, r, 0f, 0f, 0.55f, metal ? 900f : 350f, metal ? 7500f : wood ? 2600f : 4200f, 0.0001f);
        Noise(d, r, 0f, 0f, 0.45f, 60f, wood ? 420f : 220f, 0.0001f);          // the weight on it
        var rough = Drift(r, 9f, 28f);
        for (int i = 0; i < d.Length; i++) d[i] *= 0.6f + 0.4f * rough(i / (float)Rate);
        if (metal)
        {   // a long thin sheet, singing
            var a = Biquad.BandPass(310f, 9f); var b = Biquad.BandPass(735f, 14f); var c = Biquad.BandPass(1480f, 16f);
            for (int i = 0; i < d.Length; i++)
            {
                float x = Rnd(r);
                d[i] = d[i] * 0.55f + (a.Process(x) * 1.5f + b.Process(x) * 1.1f + c.Process(x) * 0.7f) * (0.7f + 0.3f * rough(i / (float)Rate + 0.37f));
            }
        }
        int grit = gravel ? 210 : metal ? 26 : wood ? 34 : 60;
        for (int i = 0; i < grit; i++)
            Click(d, r, Range(r, 0f, len + 0.15f), gravel ? Range(r, 900f, 3800f) : wood ? Range(r, 260f, 700f) : Range(r, 2200f, 6000f),
                  Range(r, 0.05f, gravel ? 0.45f : wood ? 0.35f : 0.18f));
        return Finish("SlideLoop" + s, Loop(d, len, 0.2f), Level.SlideLoop, 1.3f);
    }

    // ------------------------------------------------------------------ grappling hook

    /// <summary>Launcher fires: gas thunk, the hook whizzing off and the spool unwinding fast.</summary>
    public static AudioClip GrappleFire()
    {
        var r = new System.Random(3500);
        var d = New(0.6f);
        Thump(d, 0f, 170f, 90f, 40f, 35f, 0.7f);
        Noise(d, r, 0f, 60f, 0.6f, 200f, 4000f, 0.001f);                 // gas
        Clack(d, r, 0f, 1500f, 0.5f);
        Sweep(d, r, 0.01f, 0.4f, 4800f, 1700f, 2f, 0.3f);               // hook and line through the air
        float t = 0.015f, gap = 0.011f;
        while (t < 0.42f) { Click(d, r, t, Range(r, 2900f, 3500f), 0.09f * (1f - t / 0.5f)); t += gap; gap *= 1.07f; } // spool
        Reverb(d, 0.6f, 0.1f, 5000f);
        return Finish("GrappleFire", d, Level.GrappleFire, 1.4f);
    }

    /// <summary>Hook bites into the surface (played at the anchor): steel impact and chips.</summary>
    public static Bank GrappleBite() => new Bank(3, v =>
    {
        var r = new System.Random(3600 + v);
        var d = New(1.0f);
        Metal(d, r, 0f, Range(r, 560f, 700f), 18f, 0.8f, 5);
        Noise(d, r, 0f, 140f, 0.9f, 700f, 9000f, 0.0002f);
        Thump(d, 0f, 220f, 120f, 40f, 40f, 0.5f);
        for (int i = 0; i < 5; i++) Noise(d, r, Range(r, 0.02f, 0.25f), 350f, Range(r, 0.05f, 0.15f), 1800f, 9000f); // debris
        Reverb(d, 1.2f, 0.2f, 4000f);
        return Finish("GrappleBite" + v, d, Level.GrappleBite, 1.3f);
    });

    /// <summary>The line snapping taut: a low plucked-rope thrum (Karplus-Strong string).</summary>
    public static AudioClip GrappleTaut()
    {
        var r = new System.Random(3700);
        var d = New(0.6f);
        int period = Rate / 78;
        var line = new float[period];
        for (int i = 0; i < period; i++) line[i] = Rnd(r);
        int k = 0; float prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float x = line[k];
            float y = 0.5f * (x + prev) * 0.993f;           // average = damping, like a heavy cord
            prev = x;
            line[k] = y;
            if (++k == period) k = 0;
            d[i] = x * Mathf.Exp(-i / (float)Rate * 6f);
        }
        Thump(d, 0f, 120f, 70f, 40f, 25f, 0.6f);
        Noise(d, r, 0f, 90f, 0.3f, 300f, 3000f);
        return Finish("GrappleTaut", d, Level.GrappleTaut, 1.4f);
    }

    /// <summary>Winch reeling in (loop): ratchet pawl clicks, motor whine, line hissing over the spool.</summary>
    public static AudioClip GrappleReel()
    {
        var r = new System.Random(3800);
        const float len = 1f;
        var d = New(len + 0.1f);
        for (int i = 0; i * (1f / 36f) < len + 0.1f; i++)
            Click(d, r, i / 36f + Range(r, -0.001f, 0.001f), Range(r, 2600f, 3300f), Range(r, 0.2f, 0.3f));
        var bp = Biquad.BandPass(900f, 2f);
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            ph += 110f / Rate; ph -= Mathf.Floor(ph);
            d[i] += bp.Process(ph * 2f - 1f) * 0.35f;                    // motor
        }
        Noise(d, r, 0f, 0f, 0.08f, 2000f, 7000f, 0.0001f);               // line hiss (no decay)
        return Finish("GrappleReel", Loop(d, len, 0.1f), Level.GrappleReel, 1.2f);
    }

    /// <summary>Letting go: catch release and slack line.</summary>
    public static AudioClip GrappleRelease()
    {
        var r = new System.Random(3900);
        var d = New(0.35f);
        Click(d, r, 0f, 2200f, 0.7f);
        Sweep(d, r, 0.02f, 0.25f, 1500f, 500f, 1.5f, 0.35f);
        return Finish("GrappleRelease", d, Level.GrappleRelease);
    }

    /// <summary>The paraglider filling: cloth rushing out, the whump as the air catches it, then the skin snapping taut.</summary>
    public static AudioClip GliderOpen()
    {
        var r = new System.Random(3950);
        var d = New(0.95f);
        Sweep(d, r, 0f, 0.2f, 700f, 2600f, 0.9f, 0.45f);
        Thump(d, 0.13f, 105f, 46f, 22f, 11f, 1f);
        Noise(d, r, 0.13f, 13f, 0.9f, 90f, 900f, 0.006f);
        for (int i = 0; i < 9; i++)
            Noise(d, r, 0.19f + i * 0.055f + Range(r, -0.008f, 0.008f), 60f, 0.42f * Mathf.Exp(-i * 0.33f), 350f, 3200f, 0.003f);
        return Finish("GliderOpen", d, Level.GliderOpen, 1.3f);
    }

    /// <summary>Folding it away: the air spilling out, and a few loose flaps.</summary>
    public static AudioClip GliderClose()
    {
        var r = new System.Random(3960);
        var d = New(0.5f);
        Sweep(d, r, 0f, 0.3f, 1700f, 450f, 0.9f, 0.45f);
        for (int i = 0; i < 4; i++)
            Noise(d, r, 0.03f + i * 0.075f + Range(r, -0.01f, 0.01f), 45f, 0.5f * Mathf.Exp(-i * 0.5f), 200f, 2200f, 0.004f);
        return Finish("GliderClose", d, Level.GliderClose);
    }

    // ------------------------------------------------------------------ ambience

    /// <summary>Crossfades the tail (len .. len+xfade) into the head so the clip loops without a seam.</summary>
    public static float[] Loop(float[] d, float len, float xfade)
    {
        int n = (int)(len * Rate), x = Mathf.Min((int)(xfade * Rate), d.Length - n);
        var o = new float[n];
        System.Array.Copy(d, o, n);
        for (int i = 0; i < x; i++)
        {
            float u = i / (float)x;
            o[i] = d[i] * Mathf.Sin(u * Mathf.PI * 0.5f) + d[n + i] * Mathf.Cos(u * Mathf.PI * 0.5f);
        }
        return o;
    }

    /// <summary>Smooth random 0..1 curve (a few slow sines), for gusts and drifting levels.</summary>
    static System.Func<float, float> Drift(System.Random r, float minHz, float maxHz)
    {
        float[] f = new float[4], p = new float[4];
        for (int i = 0; i < 4; i++) { f[i] = Range(r, minHz, maxHz); p[i] = Range(r, 0f, 6.28f); }
        return t =>
        {
            float s = 0f;
            for (int i = 0; i < 4; i++) s += Mathf.Sin(t * f[i] * 6.28f + p[i]) / (i + 1);
            return Mathf.Clamp01(0.5f + s * 0.45f);
        };
    }

    /// <summary>Wind bed (loop): low rumble whose brightness and level follow gusts, plus a faint whistle round corners.</summary>
    public static AudioClip Wind(bool day)
    {
        var r = new System.Random(day ? 4001 : 4000);
        const float len = 24f;
        var d = New(len + 2f);
        var gust = Drift(r, 0.04f, 0.25f);
        var lp = new Biquad(); var lp2 = new Biquad(); var wh = new Biquad();
        float brown = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, g = gust(t);
            if ((i & 63) == 0)
            {
                lp.Set(0, 180f + g * (day ? 650f : 450f), 0.9f); lp2.Set(0, 180f + g * (day ? 650f : 450f), 0.9f);
                wh.Set(2, 520f + g * 420f, 12f);
            }
            float w = Rnd(r);
            brown = brown * 0.985f + w * 0.12f;
            float body = lp2.Process(lp.Process(brown + w * 0.15f));
            float whistle = wh.Process(w) * g * g;
            d[i] = (body * (0.35f + 0.65f * g) + whistle * 0.5f);
        }
        return Finish(day ? "WindDay" : "WindNight", Loop(d, len, 2f), Level.Wind);
    }

    /// <summary>Night insects (loop): a few crickets at different distances, each chirping in its own rhythm.</summary>
    public static AudioClip Crickets()
    {
        var r = new System.Random(4100);
        const float len = 15f;
        var d = New(len + 1f);
        for (int c = 0; c < 6; c++)
        {
            float hz = Range(r, 3900f, 4900f), gain = Range(r, 0.15f, 1f);
            float period = Range(r, 0.55f, 1.1f), pulseRate = Range(r, 24f, 34f);
            int pulses = r.Next(3, 6);
            var far = Biquad.LowPass(Mathf.Lerp(2500f, 9000f, gain));
            var buf = new float[d.Length];
            for (float t0 = Range(r, 0f, period); t0 < len + 1f; t0 += period * Range(r, 0.92f, 1.08f))
            {
                if (r.NextDouble() < 0.12) continue;                         // a pause now and then
                int s = (int)(t0 * Rate), n = (int)(pulses / pulseRate * Rate);
                for (int i = 0; i < n && s + i < buf.Length; i++)
                {
                    float t = i / (float)Rate;
                    float pulse = Mathf.Sin(Mathf.PI * ((t * pulseRate) % 1f)); pulse *= pulse * pulse;
                    buf[s + i] += Mathf.Sin(2f * Mathf.PI * hz * t) * pulse * gain;
                }
            }
            for (int i = 0; i < d.Length; i++) d[i] += far.Process(buf[i]);
        }
        Reverb(d, 1.2f, 0.25f, 6000f);
        return Finish("Crickets", Loop(d, len, 1f), Level.Crickets);
    }

    /// <summary>Wind in your ears at speed (loop): bright rushing noise. The game sets volume/pitch from speed.</summary>
    public static AudioClip WindRush()
    {
        var r = new System.Random(4200);
        const float len = 4f;
        var d = New(len + 0.5f);
        var flutter = Drift(r, 3f, 9f);
        var bp = new Biquad(); var bp2 = new Biquad();
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, f = flutter(t);
            if ((i & 31) == 0) { bp.Set(2, 700f + f * 900f, 0.7f); bp2.Set(0, 5000f, 0.7f); }
            d[i] = bp2.Process(bp.Process(Rnd(r))) * (0.6f + 0.4f * f);
        }
        return Finish("WindRush", Loop(d, len, 0.5f), Level.WindRush);
    }

    /// <summary>Pushes a sound far away: air absorbs the highs, the city's reflections take over.</summary>
    static void Far(float[] d, float lpHz, float rt60, float wet)
    {
        var lp = Biquad.LowPass(lpHz); var lp2 = Biquad.LowPass(lpHz);
        for (int i = 0; i < d.Length; i++) d[i] = lp2.Process(lp.Process(d[i]));
        var dry = (float[])d.Clone();
        Reverb(d, rt60, wet, lpHz, 0.03f);
        for (int i = 0; i < d.Length; i++) d[i] -= dry[i] * 0.4f;    // more tail than direct sound
    }

    public enum Distant { Gunshot, Bang, Siren, Debris, Crow, Birds, Owl }

    /// <summary>A far-off event for the ambience (already distant-sounding; play it quietly, panned).</summary>
    public static AudioClip DistantEvent(Distant kind, int v)
    {
        var r = new System.Random(4300 + (int)kind * 20 + v);
        float[] d;
        switch (kind)
        {
            case Distant.Gunshot:                                       // someone else is still fighting
                d = New(3.5f);
                int shots = r.NextDouble() < 0.4 ? r.Next(2, 4) : 1;
                for (int s = 0; s < shots; s++)
                {
                    float t = s * Range(r, 0.25f, 0.6f);
                    Noise(d, r, t, 900f, 1f, 1500f, 12000f, 0.0002f);
                    Noise(d, r, t, 40f, 0.8f, 150f, 3000f, 0.001f);
                    Thump(d, t, 140f, 50f, 30f, 18f, 1f);
                }
                Far(d, 900f, 2.6f, 1.4f);
                Echo(d, Range(r, 0.5f, 0.9f), 0.35f, 600f);
                break;
            case Distant.Bang:                                          // a door or sheet metal slamming
                d = New(3f);
                Metal(d, r, 0f, Range(r, 110f, 170f), 6f, 1f, 5);
                Thump(d, 0f, 90f, 55f, 30f, 12f, 1f);
                Noise(d, r, 0f, 50f, 0.6f, 100f, 3000f);
                if (r.NextDouble() < 0.5) Metal(d, r, Range(r, 0.3f, 0.6f), Range(r, 110f, 170f), 8f, 0.4f, 4); // bounce
                Far(d, 1400f, 2.2f, 1.1f);
                break;
            case Distant.Siren:                                         // a lone wailing siren far across the city
            {
                d = New(9f);
                float ph = 0f, wail = Range(r, 3.5f, 4.5f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float u = (t % wail) / wail;
                    float f = 620f + 520f * (u < 0.55f ? Mathf.Sin(u / 0.55f * Mathf.PI * 0.5f) : Mathf.Cos((u - 0.55f) / 0.45f * Mathf.PI * 0.5f));
                    ph += f / Rate; ph -= Mathf.Floor(ph);
                    float s = Mathf.Sin(6.2832f * ph) + Mathf.Sin(3f * 6.2832f * ph) / 3f + Mathf.Sin(5f * 6.2832f * ph) / 5f;
                    float env = Mathf.Clamp01(t / 1.5f) * Mathf.Clamp01((9f - t) / 2f);
                    d[i] = s * env * (0.75f + 0.25f * Mathf.Sin(t * 1.3f));  // drifting with the wind
                }
                Far(d, 1800f, 2.5f, 0.9f);
                break;
            }
            case Distant.Debris:                                        // something collapsing
                d = New(3f);
                for (int i = 0; i < 10; i++)
                {
                    float t = Mathf.Pow((float)r.NextDouble(), 1.5f) * 1.2f;
                    Thock(d, r, t, Range(r, 120f, 300f), Range(r, 0.2f, 0.7f));
                    Noise(d, r, t, Range(r, 30f, 80f), Range(r, 0.1f, 0.4f), 200f, 4000f);
                }
                Far(d, 1500f, 2f, 1f);
                break;
            case Distant.Crow:                                          // harsh "kaaw" x2-3
            {
                d = New(2.2f);
                int caws = r.Next(2, 4);
                var f1 = Biquad.BandPass(1400f, 2f); var f2 = Biquad.BandPass(2600f, 3f);
                float ph = 0f, at = 0f;
                for (int c = 0; c < caws; c++)
                {
                    float clen = Range(r, 0.28f, 0.4f);
                    int s = (int)(at * Rate);
                    for (int i = 0; i < clen * Rate && s + i < d.Length; i++)
                    {
                        float t = i / (float)Rate, u = t / clen;
                        float f = Range(r, 0f, 1f) * 30f + 560f - 120f * u;
                        ph += f / Rate; ph -= Mathf.Floor(ph);
                        float src = (ph * 2f - 1f) + Rnd(r) * 0.8f;
                        float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.2f));
                        d[s + i] += Tanh((f1.Process(src) + f2.Process(src) * 0.6f) * 3f) * env;
                    }
                    at += clen + Range(r, 0.2f, 0.35f);
                }
                Far(d, 4000f, 1.5f, 0.5f);
                break;
            }
            case Distant.Birds:                                         // small songbird phrase
            {
                d = New(2.2f);
                float t0 = 0f, ph = 0f;
                int notes = r.Next(4, 9);
                float baseHz = Range(r, 2800f, 4200f);
                for (int nIdx = 0; nIdx < notes; nIdx++)
                {
                    float nl = Range(r, 0.04f, 0.11f), f0 = baseHz * Range(r, 0.8f, 1.3f), f1 = baseHz * Range(r, 0.7f, 1.5f);
                    int s = (int)(t0 * Rate);
                    for (int i = 0; i < nl * Rate && s + i < d.Length; i++)
                    {
                        float u = i / (nl * Rate);
                        ph += Mathf.Lerp(f0, f1, u) / Rate; ph -= Mathf.Floor(ph);
                        d[s + i] += Mathf.Sin(6.2832f * ph) * Mathf.Sin(Mathf.PI * u);
                    }
                    t0 += nl + Range(r, 0.02f, 0.09f);
                }
                Far(d, 7000f, 1.2f, 0.4f);
                break;
            }
            default:                                                    // owl: "hoo ... hoo-hoo"
            {
                d = New(3f);
                float ph = 0f, hz = Range(r, 330f, 420f);
                float[] at = { 0f, 0.9f, 1.25f }, ln = { 0.5f, 0.25f, 0.45f };
                for (int h = 0; h < 3; h++)
                {
                    int s = (int)(at[h] * Rate);
                    for (int i = 0; i < ln[h] * Rate; i++)
                    {
                        float u = i / (ln[h] * Rate);
                        ph += hz * (1f + 0.04f * Mathf.Sin(Mathf.PI * u)) / Rate; ph -= Mathf.Floor(ph);
                        d[s + i] += (Mathf.Sin(6.2832f * ph) + Rnd(r) * 0.05f) * Mathf.Sin(Mathf.PI * u);
                    }
                }
                Far(d, 1500f, 1.6f, 0.6f);
                break;
            }
        }
        return Finish("Distant" + kind + v, d, Level.Distant, 1.2f);
    }

    // ------------------------------------------------------------------ fighting: zombies vs player

    /// <summary>Short aggressive vocal burst (growl/snarl) mixed into attacks: buzzy, noisy, strained.</summary>
    static void Snarl(float[] d, System.Random r, float start, float len, float f0, float gain, float f1Hz, float f2Hz)
    {
        var F1 = Biquad.BandPass(f1Hz, 4f); var F2 = Biquad.BandPass(f2Hz, 5f); var F3 = Biquad.BandPass(2600f, 6f);
        int s = (int)(start * Rate), n = (int)(len * Rate);
        float ph = 0f;
        for (int i = 0; i < n && s + i < d.Length; i++)
        {
            float t = i / (float)Rate, u = t / len;
            ph += f0 * (1f + 0.25f * Mathf.Sin(Mathf.PI * u) - 0.2f * u + Rnd(r) * 0.03f) / Rate; ph -= Mathf.Floor(ph);
            float pulse = (ph < 0.5f ? Mathf.Sin(2f * Mathf.PI * ph) : 0f) * (0.6f + 0.4f * Mathf.Sin(t * 70f)); // rattling, uneven
            float src = pulse + Rnd(r) * 0.7f;
            float v = F1.Process(src) + F2.Process(src) * 0.7f + F3.Process(src) * 0.3f;
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((len - t) / (len * 0.5f));
            d[s + i] += Tanh(v * 5f) * env * gain;
        }
    }

    /// <summary>Zombie arm swing: heavy whoosh of arm and sleeve with a snarl (played at the zombie).</summary>
    public static Bank ZombieSwing() => new Bank(4, v =>
    {
        var r = new System.Random(5000 + v);
        var d = New(0.6f);
        Snarl(d, r, 0f, Range(r, 0.3f, 0.45f), Range(r, 95f, 130f), 0.55f, Range(r, 550f, 750f), Range(r, 1000f, 1300f));
        Sweep(d, r, 0.05f, 0.18f, 300f, 1100f, 1.1f, 0.9f);           // arm comes through ...
        Sweep(d, r, 0.17f, 0.15f, 1100f, 400f, 1.1f, 0.7f);           // ... and past
        Sweep(d, r, 0.08f, 0.25f, 1500f, 2500f, 2f, 0.15f);           // sleeve flap
        Reverb(d, 0.5f, 0.08f, 4000f);
        return Finish("ZombieSwing" + v, d, Level.ZombieSwing, 1.3f);
    });

    /// <summary>
    /// The rasp a zombie draws in just before the blow comes: your cue. A swing is short, dry and rising;
    /// a grab is a low, wet double gurgle, so you can tell them apart without looking.
    /// </summary>
    public static Bank ZombieTell(bool grab) => new Bank(3, v =>
    {
        var r = new System.Random((grab ? 5150 : 5140) + v);
        var d = New(0.4f);
        if (grab)
        {
            Snarl(d, r, 0f, 0.13f, Range(r, 62f, 74f), 1f, 380f, 820f);
            Snarl(d, r, 0.12f, 0.17f, Range(r, 78f, 90f), 0.9f, 430f, 900f);
            Noise(d, r, 0.02f, 30f, 0.18f, 250f, 1400f, 0.01f);        // spit
        }
        else
        {
            Snarl(d, r, 0f, 0.15f, Range(r, 190f, 230f), 0.8f, Range(r, 900f, 1050f), Range(r, 1900f, 2200f));
            Sweep(d, r, 0f, 0.16f, 900f, 3000f, 1.6f, 0.7f);            // sucked in through the teeth
        }
        Reverb(d, 0.4f, 0.06f, 5000f);
        return Finish("ZombieTell" + (grab ? "Grab" : "Swing") + v, d, Level.ZombieTell, 1.3f);
    });

    /// <summary>Zombie lunging to grab: a hungry, rising growl and clothes rushing forward.</summary>
    public static Bank ZombieLunge() => new Bank(3, v =>
    {
        var r = new System.Random(5100 + v);
        var d = New(0.7f);
        Snarl(d, r, 0f, Range(r, 0.5f, 0.6f), Range(r, 140f, 180f), 0.7f, Range(r, 700f, 850f), Range(r, 1300f, 1600f));
        Sweep(d, r, 0f, 0.3f, 400f, 1400f, 1f, 0.6f);
        Thump(d, 0.12f, 110f, 70f, 40f, 30f, 0.35f);                   // the lunging step
        Reverb(d, 0.5f, 0.08f, 4000f);
        return Finish("ZombieLunge" + v, d, Level.ZombieSwing, 1.3f);
    });

    /// <summary>A zombie's blow landing on you (heard from inside): dull body punch, clothes slap.</summary>
    public static Bank BodyBlow() => new Bank(3, v =>
    {
        var r = new System.Random(5200 + v);
        var d = New(0.45f);
        Thump(d, 0f, 95f, 52f, 30f, 20f, 1f);
        Noise(d, r, 0f, 40f, 0.7f, 60f, 900f, 0.002f);
        Noise(d, r, 0f, 120f, 0.3f, 1200f, 7000f, 0.0005f);
        return Finish("BodyBlow" + v, d, Level.BodyBlow, 1.8f);
    });

    /// <summary>Being bitten: teeth crunching in, a wet tear, the zombie growling right at your ear.</summary>
    public static Bank Bite() => new Bank(3, v =>
    {
        var r = new System.Random(5300 + v);
        var d = New(0.8f);
        Noise(d, r, 0f, 350f, 0.9f, 1400f, 9000f, 0.0003f);           // crunch
        Click(d, r, 0.008f, 1800f, 0.4f);
        Thump(d, 0f, 140f, 80f, 40f, 30f, 0.6f);
        for (int i = 0; i < 8; i++)                                     // wet tearing
            Noise(d, r, Range(r, 0.05f, 0.35f), Range(r, 40f, 90f), Range(r, 0.1f, 0.3f), 400f, Range(r, 1800f, 3500f), 0.004f, 0.08f);
        Sweep(d, r, 0.08f, 0.3f, 1800f, 600f, 2f, 0.35f);
        Snarl(d, r, 0.02f, 0.6f, Range(r, 90f, 110f), 0.5f, 600f, 1000f);
        return Finish("Bite" + v, d, Level.Bite, 1.5f);
    });

    /// <summary>The player's pain grunt: a short, pushed-out "uh" (adult male voice).</summary>
    public static Bank PainGrunt() => new Bank(4, v =>
    {
        var r = new System.Random(5400 + v);
        float len = Range(r, 0.2f, 0.32f);
        var d = New(len + 0.05f);
        float f0 = Range(r, 105f, 135f);
        var F1 = Biquad.BandPass(Range(r, 550f, 700f), 4f); var F2 = Biquad.BandPass(Range(r, 1050f, 1250f), 6f);
        var F3 = Biquad.BandPass(2500f, 8f); var breath = Biquad.BandPass(1500f, 0.8f);
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, u = Mathf.Min(1f, t / len);
            ph += f0 * (1.15f - 0.3f * u + Rnd(r) * 0.02f) / Rate;
            if (ph >= 1f) ph -= 1f;
            float pulse = ph < 0.55f ? Mathf.Sin(Mathf.PI * ph / 0.55f) : 0f;
            float src = pulse - 0.35f;
            float voice = F1.Process(src) + F2.Process(src) * 0.6f + F3.Process(src) * 0.2f;
            float env = Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 6f) * Mathf.Clamp01((len - t) / 0.08f + 0.0001f);
            float air = breath.Process(Rnd(r)) * Mathf.Exp(-t * 4f) * 0.4f; // the breath forced out
            d[i] = (voice * 3f) * env + air * Mathf.Clamp01((len + 0.05f - t) / 0.05f);
        }
        Thump(d, 0f, 90f, 70f, 40f, 40f, 0.15f);                       // chest
        return Finish("PainGrunt" + v, d, Level.Pain, 1.6f);
    });

    /// <summary>A body hitting the ground (death, knockdown). Starts after a short drop.</summary>
    public static Bank BodyFall() => new Bank(4, v =>
    {
        var r = new System.Random(5500 + v);
        float drop = Range(r, 0.3f, 0.5f);
        var d = New(drop + 0.9f);
        Thock(d, r, drop - Range(r, 0.06f, 0.12f), 200f, 0.3f);          // knees / arm first
        Thump(d, drop, 85f, 45f, 25f, 14f, 1f);                          // torso
        Noise(d, r, drop, 30f, 0.8f, 70f, 1300f, 0.003f);
        Noise(d, r, drop, 120f, 0.25f, 1500f, 7000f, 0.0005f);           // clothes slap
        Thock(d, r, drop + Range(r, 0.08f, 0.16f), 160f, 0.45f);        // head / limbs follow
        Sweep(d, r, drop + 0.05f, 0.3f, 600f, 300f, 1f, 0.25f);          // settling slide
        Reverb(d, 0.6f, 0.08f, 3500f);
        return Finish("BodyFall" + v, d, Level.BodyFall, 1.6f);
    });

    /// <summary>A limb shot or cut off: bone cracking, then a wet splat.</summary>
    public static Bank LimbOff() => new Bank(3, v =>
    {
        var r = new System.Random(5600 + v);
        var d = New(0.6f);
        Noise(d, r, 0f, 500f, 1f, 2000f, 11000f, 0.0002f);              // snap
        Click(d, r, 0.004f, Range(r, 1500f, 2100f), 0.5f);
        Noise(d, r, 0.012f, 600f, 0.6f, 1500f, 9000f, 0.0002f);          // splinter
        Noise(d, r, 0.01f, 16f, 0.7f, 250f, 2500f, 0.004f);               // splat
        for (int i = 0; i < 6; i++) Noise(d, r, Range(r, 0.05f, 0.35f), 80f, Range(r, 0.08f, 0.2f), 300f, 2000f, 0.003f, 0.06f); // dribbles
        Thump(d, 0f, 170f, 100f, 40f, 30f, 0.4f);
        return Finish("LimbOff" + v, d, Level.LimbOff, 1.5f);
    });

    // ------------------------------------------------------------------ barricades

    /// <summary>A board knocked home: hammer on a nail head, the plank answering.</summary>
    public static Bank PlankHammer() => new Bank(4, v =>
    {
        var r = new System.Random(6100 + v);
        var d = New(0.35f);
        Noise(d, r, 0f, 260f, 0.7f, 500f, 6000f, 0.0002f);
        Metal(d, r, 0f, Range(r, 1900f, 2500f), 40f, 0.14f, 3);
        Thock(d, r, 0.002f, Range(r, 260f, 330f), 0.7f);
        Reverb(d, 0.4f, 0.08f, 3500f);
        return Finish("PlankHammer" + v, d, Level.PlankHammer);
    });

    /// <summary>Fists and shoulders on nailed boards: a deep hollow bang, the whole thing rattling, nails creaking.</summary>
    public static Bank PlankThud() => new Bank(4, v =>
    {
        var r = new System.Random(6120 + v);
        var d = New(0.7f);
        Thump(d, 0f, Range(r, 130f, 160f), 75f, 30f, 14f, 0.9f);
        Thock(d, r, 0f, Range(r, 190f, 240f), 0.8f);
        for (int i = 0; i < 4; i++) Thock(d, r, 0.04f + i * Range(r, 0.03f, 0.05f), Range(r, 350f, 600f), 0.28f / (1f + i));   // boards rattling
        Sweep(d, r, 0.08f, Range(r, 0.18f, 0.28f), Range(r, 700f, 900f), Range(r, 1000f, 1400f), 9f, 0.12f);                   // a nail pulling
        Reverb(d, 0.5f, 0.1f, 3000f);
        return Finish("PlankThud" + v, d, Level.PlankThud, 1.4f);
    });

    /// <summary>A board splitting off: a sharp crack, splinters tearing, then it clatters down.</summary>
    public static Bank PlankCrack() => new Bank(3, v =>
    {
        var r = new System.Random(6140 + v);
        var d = New(1.1f);
        Noise(d, r, 0f, 90f, 1f, 700f, 9000f, 0.0002f);
        Thump(d, 0f, 240f, 120f, 60f, 30f, 0.7f);
        for (int i = 0; i < 12; i++) Noise(d, r, 0.01f + i * Range(r, 0.008f, 0.018f), 350f, Range(r, 0.15f, 0.5f), 900f, 7000f, 0.0002f, 0.02f);
        float t = Range(r, 0.38f, 0.48f);
        for (int i = 0; i < 4; i++) { Thock(d, r, t, Range(r, 260f, 520f), 0.5f / (1f + i * 0.7f)); t += Range(r, 0.05f, 0.11f); }
        Reverb(d, 0.6f, 0.1f, 4000f);
        return Finish("PlankCrack" + v, d, Level.PlankCrack, 1.3f);
    });

    // ------------------------------------------------------------------ weapon switching

    /// <summary>Putting the current weapon away: cloth and leather rustle, soft knock against gear.</summary>
    public static Bank Holster() => new Bank(3, v =>
    {
        var r = new System.Random(6000 + v);
        var d = New(0.3f);
        Sweep(d, r, 0f, Range(r, 0.14f, 0.2f), 1500f, 600f, 0.9f, 0.4f);
        Thock(d, r, Range(r, 0.12f, 0.17f), 220f, 0.25f);
        return Finish("Holster" + v, d, Level.Holster);
    });

    public enum Draw { Pistol, Smg, Long, Crossbow, Knife }

    /// <summary>Bringing a weapon up, by type: handguns clear the holster and click off safe, long guns
    /// swing off the sling and are gripped with a rattle, the crossbow creaks, the knife leaves its sheath.</summary>
    public static Bank Equip(Draw kind) => new Bank(2, v =>
    {
        var r = new System.Random(6100 + (int)kind * 10 + v);
        var d = New(0.55f);
        switch (kind)
        {
            case Draw.Pistol:
            case Draw.Smg:
                Sweep(d, r, 0f, 0.12f, 700f, 2200f, 1.5f, 0.35f);          // leather holster
                Clack(d, r, 0.11f, 1800f, 0.35f);                         // grip in the hand
                Click(d, r, 0.24f, kind == Draw.Smg ? 2600f : 3000f, 0.45f); // safety off
                if (kind == Draw.Smg) Clack(d, r, 0.33f, 2200f, 0.25f);   // magazine tapped home
                break;
            case Draw.Long:
                Sweep(d, r, 0f, 0.22f, 500f, 1400f, 1f, 0.45f);           // sling and jacket
                Thock(d, r, 0.18f, 180f, 0.5f);                           // stock into the shoulder
                Clack(d, r, 0.2f, 1400f, 0.35f);
                for (int i = 0; i < 3; i++) Click(d, r, Range(r, 0.21f, 0.32f), Range(r, 1800f, 2600f), 0.12f); // sling swivels rattling
                break;
            case Draw.Crossbow:
                Sweep(d, r, 0f, 0.2f, 500f, 1400f, 1f, 0.4f);
                Thock(d, r, 0.17f, 200f, 0.45f);
                Sweep(d, r, 0.2f, 0.18f, 480f, 380f, 18f, 0.1f);          // limbs creak under tension
                Click(d, r, 0.36f, 2400f, 0.35f);                         // latch
                break;
            default:
                // Steel sliding out of the sheath: a narrow, rising scrape and a ringing release.
                Sweep(d, r, 0f, 0.22f, 2500f, 5500f, 6f, 0.35f);
                Sweep(d, r, 0f, 0.22f, 800f, 1600f, 1.5f, 0.15f);
                Metal(d, r, 0.2f, Range(r, 2600f, 3000f), 12f, 0.18f, 4);
                break;
        }
        Reverb(d, 0.4f, 0.06f, 5000f);
        return Finish("Equip" + kind + v, d, Level.Equip, 1.2f);
    });

    // ------------------------------------------------------------------ pickups

    public enum Pickup { Rounds, Shells, Rifle, Bolts, Rocket, Medkit, OneBolt, Grenade, Money, Boards }

    /// <summary>
    /// Picking something up off the ground, by what it is: a box of handgun rounds rattling as it's stuffed in
    /// a pouch, shotgun shells (duller plastic), a few heavy rifle cartridges, a bundle of bolts knocking
    /// together, a rocket swung onto the back with its strap buckle, a first-aid kit (case latches, a wrapper
    /// torn open), a handful of coins, or a single bolt slid back into the quiver.
    /// </summary>
    public static Bank PickupSound(Pickup kind) => new Bank(2, v =>
    {
        var r = new System.Random(7000 + (int)kind * 10 + v);
        var d = New(0.7f);
        switch (kind)
        {
            case Pickup.Rounds:
            case Pickup.Shells:
            case Pickup.Rifle:
            {
                bool plastic = kind == Pickup.Shells;
                int n = kind == Pickup.Rifle ? 6 : 16;
                Thock(d, r, 0f, 300f, 0.5f);                                       // box/handful grabbed
                Noise(d, r, 0f, 80f, 0.3f, 400f, 2500f, 0.002f);                   // cardboard
                for (int i = 0; i < n; i++)                                        // rounds shaking inside
                {
                    float t = 0.03f + Mathf.Pow((float)r.NextDouble(), 0.8f) * 0.22f;
                    if (plastic) Thock(d, r, t, Range(r, 500f, 800f), Range(r, 0.06f, 0.14f));
                    else Metal(d, r, t, Range(r, kind == Pickup.Rifle ? 2200f : 3200f, kind == Pickup.Rifle ? 2900f : 4400f), 45f, Range(r, 0.04f, 0.1f), 3);
                }
                Sweep(d, r, 0.28f, 0.2f, 700f, 1600f, 1f, 0.3f);                  // into the pouch
                Click(d, r, 0.48f, 1800f, 0.25f);                                  // flap / snap
                break;
            }
            case Pickup.Bolts:
                Sweep(d, r, 0f, 0.12f, 1500f, 3500f, 2.5f, 0.3f);
                for (int i = 0; i < 10; i++)                                       // shafts knocking together
                    Thock(d, r, Range(r, 0.02f, 0.3f), Range(r, 900f, 1400f), Range(r, 0.05f, 0.14f));
                Sweep(d, r, 0.3f, 0.15f, 3000f, 1800f, 2.5f, 0.3f);               // slid into the quiver
                Thock(d, r, 0.44f, 700f, 0.25f);
                break;
            case Pickup.Rocket:
                Thock(d, r, 0f, 180f, 0.7f);                                       // heavy tube hefted
                Sweep(d, r, 0.05f, 0.25f, 500f, 1300f, 1f, 0.45f);                // swung onto the back
                Metal(d, r, 0.08f, 330f, 16f, 0.08f, 3);                           // tube knocks
                Clack(d, r, 0.36f, 1700f, 0.5f);                                   // strap buckle
                Thump(d, 0.36f, 120f, 80f, 40f, 30f, 0.3f);
                break;
            case Pickup.Medkit:
                Thock(d, r, 0f, 400f, 0.4f);                                       // plastic case
                Click(d, r, 0.08f, 2600f, 0.5f);                                   // latches
                Click(d, r, 0.14f, 2500f, 0.5f);
                for (int i = 0; i < 14; i++)                                       // wrapper torn open
                    Noise(d, r, 0.25f + i * Range(r, 0.008f, 0.016f), 300f, Range(r, 0.08f, 0.25f), 1500f, 10000f, 0.0003f, 0.02f);
                Sweep(d, r, 0.42f, 0.2f, 1200f, 2200f, 1.2f, 0.2f);               // bandage pulled
                break;
            case Pickup.Grenade:
                Thock(d, r, 0f, 320f, 0.5f);                                       // heavy steel body in the palm
                Metal(d, r, 0.01f, Range(r, 900f, 1100f), 30f, 0.12f, 3);
                for (int i = 0; i < 4; i++) Click(d, r, Range(r, 0.05f, 0.2f), Range(r, 3200f, 4200f), 0.12f); // spoon and pin ring jingle
                Sweep(d, r, 0.22f, 0.15f, 800f, 1600f, 1f, 0.25f);                // onto the vest
                Clack(d, r, 0.38f, 1900f, 0.4f);                                   // clipped on
                break;
            case Pickup.Boards:
                for (int i = 0; i < 5; i++) Thock(d, r, i * Range(r, 0.035f, 0.055f), Range(r, 240f, 480f), 0.6f / (1f + i * 0.4f)); // planks knocking together
                Sweep(d, r, 0.2f, 0.2f, 600f, 1300f, 1f, 0.3f);                   // hoisted onto the back
                for (int i = 0; i < 6; i++) Metal(d, r, Range(r, 0.22f, 0.42f), Range(r, 3600f, 5200f), 45f, 0.05f, 2); // a pocketful of nails
                Thock(d, r, 0.42f, 230f, 0.4f);
                break;
            case Pickup.Money:
                for (int i = 0; i < 9; i++)                                        // coins landing on coins
                    Metal(d, r, Range(r, 0f, 0.2f), Range(r, 3000f, 5200f), Range(r, 16f, 30f), Range(r, 0.08f, 0.2f), 3);
                Sweep(d, r, 0.2f, 0.12f, 900f, 1800f, 1f, 0.2f);                  // into the purse
                Metal(d, r, 0.3f, Range(r, 2600f, 3000f), 26f, 0.1f, 3);
                break;
            default: // one bolt back in the quiver
                Sweep(d, r, 0f, 0.14f, 2200f, 4000f, 2.5f, 0.35f);
                Thock(d, r, 0.13f, 900f, 0.3f);
                Thock(d, r, 0.16f, 1200f, 0.12f);
                break;
        }
        Reverb(d, 0.4f, 0.05f, 5000f);
        return Finish("Pickup" + kind + v, d, kind == Pickup.OneBolt ? Level.Pickup - 4f : Level.Pickup);
    });

    // ------------------------------------------------------------------ lamp posts (perches)

    /// <summary>Grapple hook biting a hollow steel lamp post: a bright clang that rings on up the tube.</summary>
    public static Bank PoleBite() => new Bank(3, v =>
    {
        var r = new System.Random(8000 + v);
        var d = New(1.6f);
        Noise(d, r, 0f, 300f, 0.8f, 900f, 10000f, 0.0002f);
        Metal(d, r, 0f, Range(r, 420f, 520f), 3.5f, 0.9f, 6);     // the whole pole rings
        Metal(d, r, 0f, Range(r, 1500f, 1800f), 9f, 0.3f, 3);     // the hook's own clank
        Thump(d, 0f, 240f, 180f, 40f, 30f, 0.25f);
        Reverb(d, 1.0f, 0.15f, 5000f);
        return Finish("PoleBite" + v, d, Level.GrappleBite - 6f, 1.2f);
    });

    /// <summary>Your weight landing on top of a lamp post: the tube booms, then the pole sways and groans
    /// at its base before settling.</summary>
    public static Bank PoleSway() => new Bank(2, v =>
    {
        var r = new System.Random(8100 + v);
        var d = New(2.2f);
        float land = 0.25f;
        Metal(d, r, land, Range(r, 160f, 200f), 6f, 0.7f, 5);      // hollow boom of the cap
        Thump(d, land, 110f, 70f, 30f, 20f, 0.5f);
        // Sway: a slow metal groan rising and falling a few times, fading out.
        float sway = Range(r, 1.1f, 1.5f);                           // pole's sway frequency
        for (int k = 0; k < 3; k++)
        {
            float t0 = land + 0.15f + k / sway * 0.5f;
            Sweep(d, r, t0, Range(r, 0.28f, 0.4f), Range(r, 300f, 380f), Range(r, 420f, 520f), 25f, 0.18f / (k + 1));
        }
        Reverb(d, 0.8f, 0.12f, 4000f);
        return Finish("PoleSway" + v, d, Level.PoleSway, 1.2f);
    });

    /// <summary>Street lamp (loop): mains hum with harmonics, the ballast's rough buzz, and now and then a tick.</summary>
    public static AudioClip LampHum()
    {
        var r = new System.Random(8200);
        const float len = 2f;
        var d = New(len + 0.1f);
        var buzzBp = Biquad.BandPass(1800f, 3f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float w = 2f * Mathf.PI * 100f * t;                     // 100 Hz: twice the 50 Hz mains
            float hum = Mathf.Sin(w) + 0.5f * Mathf.Sin(2f * w) + 0.3f * Mathf.Sin(3f * w) + 0.15f * Mathf.Sin(5f * w);
            float buzz = buzzBp.Process(Mathf.Sign(Mathf.Sin(w)) * (0.6f + 0.4f * Rnd(r)));
            d[i] = hum * 0.5f + buzz * 0.6f;
        }
        for (int i = 0; i < 3; i++) Click(d, r, Range(r, 0.1f, len), Range(r, 2500f, 4000f), 0.06f); // thermal ticks
        return Finish("LampHum", Loop(d, len, 0.1f), Level.LampHum);
    }

    // ------------------------------------------------------------------ positional one-shots

    static AudioSource[] pool;
    static int poolNext;
    static AudioSource ui;

    /// <summary>Plays a clip in 2D (in your head: your own pickups, notifications).</summary>
    public static void Play2D(AudioClip clip, float volume = 1f)
    {
        if (!clip) return;
        if (!ui)
        {
            var go = new GameObject("Sfx2D");
            Object.DontDestroyOnLoad(go);
            ui = go.AddComponent<AudioSource>();
            ui.playOnAwake = false;
            ui.spatialBlend = 0f;
            ui.priority = 24;
            ui.ignoreListenerPause = true; // UI sounds still play in the (paused) case screen
        }
        ui.PlayOneShot(clip, volume);
    }

    /// <summary>Plays a clip in 3D at a world point from a small pool of sources (no allocations).</summary>
    public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float minDistance = 1.5f)
    {
        if (!clip) return;
        if (pool == null || !pool[0])
        {
            var root = new GameObject("SfxPool");
            Object.DontDestroyOnLoad(root);
            pool = new AudioSource[16];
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
        src.minDistance = minDistance;
        src.Play();
    }
}
