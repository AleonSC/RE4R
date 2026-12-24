using UnityEngine;

/// <summary>Sounds of the Stormglass Spire and the suit: thunder, sparks, plates closing, flight, the lift.</summary>
public static partial class Sfx
{
    /// <summary>Thunder overhead: a tearing crack, then the roll going away over the roofs.</summary>
    public static Bank Thunder() => new Bank(3, v =>
    {
        var r = new System.Random(5100 + v);
        var d = New(5.5f);
        for (int i = 0; i < 9; i++) Noise(d, r, Range(r, 0f, 0.28f), Range(r, 18f, 60f), Range(r, 0.4f, 1.1f), 250f, Range(r, 5000f, 12000f), 0.0004f);
        Thump(d, 0.02f, 85f, 34f, 5f, 2.4f, 1.2f);
        for (int i = 0; i < 12; i++) Noise(d, r, Range(r, 0.2f, 3.2f), Range(r, 1.6f, 4f), Range(r, 0.2f, 0.7f), 28f, Range(r, 180f, 600f), 0.08f);
        Reverb(d, 4f, 0.45f, 1800f, 0.03f);
        Echo(d, Range(r, 0.6f, 0.9f), 0.35f, 700f);
        return Finish("Thunder" + v, d, -3f, 1.6f);
    });

    /// <summary>One short crack of electricity: a snap, a fizz, a buzz dying away.</summary>
    public static Bank Spark(bool big = false) => new Bank(4, v =>
    {
        var r = new System.Random((big ? 5240 : 5200) + v);
        float len = big ? 0.7f : 0.28f, hz = Range(r, 90f, 130f) * (big ? 0.7f : 1f);
        var d = New(len);
        Noise(d, r, 0f, 260f, 1f, 1500f, 15000f, 0.0001f);
        if (big) Thump(d, 0f, 130f, 45f, 14f, 9f, 1.1f);
        var bp = Biquad.BandPass(big ? 2400f : 3600f, 0.8f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, saw = 2f * (t * hz % 1f) - 1f;
            float gate = Mathf.Sin(t * hz * 6.28f * 0.5f + v) > Range(r, -0.6f, 0.7f) ? 1f : 0.15f;
            d[i] += bp.Process((saw * 0.5f + Rnd(r)) * gate) * Mathf.Exp(-t * (big ? 6f : 15f)) * 1.5f;
        }
        Reverb(d, 0.9f, 0.2f, 6000f);
        return Finish((big ? "BigSpark" : "Spark") + v, d, big ? -5f : -11f, 1.8f);
    });

    /// <summary>A plate of the suit closing: glassy ring, a lock behind it.</summary>
    public static Bank PlateLock() => new Bank(5, v =>
    {
        var r = new System.Random(5300 + v);
        var d = New(0.8f);
        Sweep(d, r, 0f, 0.12f, 900f, 5200f, 2.5f, 0.35f);
        Clack(d, r, 0.09f, Range(r, 700f, 1100f), 0.9f);
        Metal(d, r, 0.1f, Range(r, 1500f, 2300f), 9f, 0.3f, 4);
        Click(d, r, 0.17f, Range(r, 2400f, 3400f), 0.35f);
        Thump(d, 0.09f, 150f, 70f, 30f, 26f, 0.7f);
        Reverb(d, 1.1f, 0.22f, 5200f);
        return Finish("PlateLock" + v, d, -8f, 0.8f);
    });

    /// <summary>The plates of the arms and legs running up into the shoulders and the belt, or <paramref name="out_"/> along the limbs again.</summary>
    public static AudioClip SuitFold(bool out_)
    {
        var r = new System.Random(out_ ? 5461 : 5460);
        float run = out_ ? 0.55f : 0.75f;
        var d = New(run + 0.6f);
        Sweep(d, r, 0f, run, out_ ? 700f : 4200f, out_ ? 4600f : 600f, 2.2f, 0.4f);
        // Edge over glass edge, faster as they gather
        for (int i = 0; i < 11; i++)
        {
            float k = i / 10f, t = run * (out_ ? k * k : 1f - (1f - k) * (1f - k)) * 0.95f;
            Click(d, r, t, Range(r, 2600f, 4200f) * (out_ ? 0.8f + 0.4f * k : 1.2f - 0.4f * k), 0.22f + 0.1f * k);
            if (i % 3 == 0) Metal(d, r, t, Range(r, 1700f, 2600f), 12f, 0.12f, 3);
        }
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, u = Mathf.Clamp01(t / run), f = Mathf.Lerp(out_ ? 110f : 330f, out_ ? 330f : 98f, u * u * (3f - 2f * u));
            ph += f / Rate;
            d[i] += (Mathf.Sin(6.2832f * ph) + 0.4f * Mathf.Sin(12.566f * ph)) * Mathf.Min(1f, t / 0.06f) * Mathf.Exp(-Mathf.Max(0f, t - run) * 9f) * 0.22f;
        }
        Clack(d, r, run, out_ ? 820f : 560f, 0.9f);
        Thump(d, run, out_ ? 150f : 110f, 55f, 22f, 16f, 0.8f);
        Reverb(d, 1.2f, 0.24f, 5000f);
        return Finish(out_ ? "SuitUnfold" : "SuitFold", d, -8f, 0.7f);
    }

    /// <summary>The suit waking up: two notes rising into a chord, over a sweep of air.</summary>
    public static AudioClip SuitWake()
    {
        var r = new System.Random(5400);
        var d = New(3.2f);
        float[] notes = { 73.4f, 110f, 146.8f, 220f, 329.6f, 440f };
        for (int k = 0; k < notes.Length; k++)
        {
            float from = 0.1f * k, ph = 0f, ph2 = 0f;
            for (int i = (int)(from * Rate); i < d.Length; i++)
            {
                float t = i / (float)Rate - from, f = notes[k] * (1f - 0.35f * Mathf.Exp(-t * 4.5f));
                ph += f / Rate; ph2 += f * 1.004f / Rate;
                float env = Mathf.Min(1f, t / 0.5f) * Mathf.Exp(-Mathf.Max(0f, t - 1.1f) * 1.9f) / (1f + k * 0.45f);
                d[i] += (Mathf.Sin(6.2832f * ph) + 0.6f * Mathf.Sin(6.2832f * ph2) + 0.22f * Mathf.Sin(12.566f * ph)) * env * 0.3f;
            }
        }
        Sweep(d, r, 0f, 1.5f, 260f, 5200f, 1.4f, 0.4f);
        Thump(d, 1.15f, 120f, 38f, 7f, 3f, 1.3f);
        Noise(d, r, 1.15f, 5f, 0.35f, 400f, 8000f, 0.002f);
        Reverb(d, 2.6f, 0.35f, 5000f, 0.02f);
        return Finish("SuitWake", d, -6f, 0.9f);
    }

    /// <summary>The suit coming off, or the lift arriving: a soft falling chord.</summary>
    public static AudioClip SuitSleep()
    {
        var r = new System.Random(5410);
        var d = New(1.6f);
        foreach (float n in new[] { 329.6f, 220f, 146.8f })
        {
            float ph = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                ph += n * (0.72f + 0.28f * Mathf.Exp(-t * 3f)) / Rate;
                d[i] += Mathf.Sin(6.2832f * ph) * Mathf.Min(1f, t / 0.02f) * Mathf.Exp(-t * 3.2f) * 0.35f;
            }
        }
        Sweep(d, r, 0f, 0.8f, 4200f, 300f, 1.5f, 0.35f);
        Reverb(d, 1.6f, 0.3f, 5000f);
        return Finish("SuitSleep", d, -11f);
    }

    /// <summary>Flying (loop): rushing air over a low electric hum. Pitch and level go with speed.</summary>
    public static AudioClip SuitFlight()
    {
        var r = new System.Random(5420);
        const float len = 4f;
        var d = New(len + 0.5f);
        var drift = Drift(r, 0.5f, 3f);
        var lp = new Biquad(); var hp = Biquad.HighPass(140f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            if ((i & 63) == 0) lp.Set(0, 900f + 900f * drift(t), 0.8f);
            float hum = Mathf.Sin(6.2832f * 55f * t) + 0.55f * Mathf.Sin(6.2832f * 110.5f * t) + 0.3f * Mathf.Sin(6.2832f * 165.8f * t);
            d[i] = hp.Process(lp.Process(Rnd(r))) * 0.9f + hum * 0.11f * (0.8f + 0.2f * Mathf.Sin(6.2832f * 7f * t));
        }
        return Finish("SuitFlight", Loop(d, len, 0.5f), -14f);
    }

    /// <summary>Gathering a strike (loop): a buzz that has somewhere to go. RE4Suit raises its pitch.</summary>
    public static AudioClip StormCharge()
    {
        var r = new System.Random(5430);
        const float len = 1f;
        var d = New(len + 0.1f);
        var bp = Biquad.BandPass(1500f, 0.7f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, saw = 2f * (t * 98f % 1f) - 1f + 2f * (t * 147f % 1f) - 1f;
            float pop = r.NextDouble() < 0.003 ? Rnd(r) * 4f : 0f;
            d[i] = bp.Process(saw * 0.4f + Rnd(r) * 0.12f + pop) * (0.7f + 0.3f * Mathf.Sin(6.2832f * 12f * t));
        }
        return Finish("StormCharge", Loop(d, len, 0.1f), -13f, 1.2f);
    }

    /// <summary>Breaking into a boost: a punch of air.</summary>
    public static Bank SuitBoost() => new Bank(2, v =>
    {
        var r = new System.Random(5440 + v);
        var d = New(1.5f);
        Thump(d, 0f, 95f, 32f, 10f, 5f, 1.3f);
        Noise(d, r, 0f, 6f, 0.9f, 80f, 4200f, 0.004f);
        Sweep(d, r, 0f, 0.7f, 500f, 3200f, 1.1f, 0.6f);
        Reverb(d, 1.8f, 0.25f, 3000f);
        return Finish("SuitBoost" + v, d, -7f, 1.4f);
    });

    /// <summary>A heavy boot, glass on stone.</summary>
    public static Bank SuitStep() => new Bank(4, v =>
    {
        var r = new System.Random(5450 + v);
        var d = New(0.4f);
        Thump(d, 0f, Range(r, 95f, 120f), 55f, 40f, 22f, 1f);
        Clack(d, r, 0.004f, Range(r, 500f, 760f), 0.35f);
        Metal(d, r, 0.01f, Range(r, 1700f, 2300f), 28f, 0.12f, 3);
        return Finish("SuitStep" + v, d, -14f, 0.6f);
    });

    /// <summary>The lift running (loop).</summary>
    public static AudioClip LiftHum()
    {
        var r = new System.Random(5460);
        const float len = 3f;
        var d = New(len + 0.4f);
        var bp = Biquad.BandPass(420f, 0.5f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            d[i] = (Mathf.Sin(6.2832f * 62f * t) + 0.5f * Mathf.Sin(6.2832f * 124f * t) + 0.25f * Mathf.Sin(6.2832f * 187f * t)) * 0.25f + bp.Process(Rnd(r)) * 0.5f;
        }
        return Finish("LiftHum", Loop(d, len, 0.4f), -20f);
    }

    public static AudioClip LiftDoor()
    {
        var r = new System.Random(5470);
        var d = New(0.9f);
        Sweep(d, r, 0f, 0.55f, 700f, 1500f, 1.6f, 0.5f);
        Clack(d, r, 0.52f, 420f, 0.5f);
        return Finish("LiftDoor", d, -15f);
    }
}
