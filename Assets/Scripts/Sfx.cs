using UnityEngine;

/// <summary>Tiny procedural sound generator so the demo needs no audio assets.</summary>
public static class Sfx
{
    const int SampleRate = 44100;

    /// <summary>Generate a mono clip. fn(time, lowpassedNoise) -> sample.</summary>
    public static AudioClip Synth(string name, float length, System.Func<float, float, float> fn, float lpCoef)
    {
        int n = Mathf.CeilToInt(length * SampleRate);
        var data = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            lp += ((Random.value * 2f - 1f) - lp) * lpCoef;
            data[i] = Mathf.Clamp(fn(i / (float)SampleRate, lp), -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>Metallic hit: inharmonic partials with exponential decay.</summary>
    public static AudioClip Metal(string name, float length, float baseFreq, float decay)
    {
        float[] ratios = { 1f, 2.76f, 5.4f, 8.93f };
        return Synth(name, length, (t, lp) =>
        {
            float s = 0f;
            for (int i = 0; i < ratios.Length; i++)
                s += Mathf.Sin(2f * Mathf.PI * baseFreq * ratios[i] * t) * Mathf.Exp(-t * decay * (1f + i * 0.6f)) / (i + 1);
            return s * 0.6f + lp * Mathf.Exp(-t * 80f) * 0.5f;
        }, 0.5f);
    }
}
