using UnityEngine;

/// <summary>A small fire in an oil drum: something to see by, and to find your way back to. It burns for good and hurts nobody.</summary>
public class RE4DrumFire : MonoBehaviour
{
    static Material flame, core;
    Light glow;
    readonly Transform[] tongues = new Transform[4];
    float seed;

    /// <summary>Light one, with the foot of its flames here.</summary>
    public static void Light(Vector3 at)
    {
        var go = new GameObject("DrumFire");
        go.transform.position = at;
        go.AddComponent<RE4DrumFire>().Build();
    }

    void Build()
    {
        if (!flame) flame = Prims.Unlit(new Color(1f, 0.42f, 0.08f, 0.8f));
        if (!core) core = Prims.Unlit(new Color(1f, 0.82f, 0.36f, 0.9f));
        seed = transform.position.x * 1.7f + transform.position.z;
        for (int i = 0; i < tongues.Length; i++)
        {
            var q = Quaternion.Euler(0f, i * 90f + seed, 0f);
            var t = Prims.Make(PrimitiveType.Sphere, transform, q * Vector3.forward * (i == 0 ? 0f : 0.11f), new Vector3(0.2f, 0.4f, 0.2f), i == 0 ? core : flame, false);
            RE4Surfaces.NoShadows(t.GetComponent<Renderer>());
            tongues[i] = t.transform;
        }
        glow = new GameObject("DrumFireLight").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = Vector3.up * 0.7f;
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.52f, 0.2f);
        glow.range = 8f;
        glow.intensity = RE4Surfaces.Lamp(2.4f);
        glow.shadows = LightShadows.None;
        steady = glow.intensity;
    }

    float steady;

    void Update()
    {
        for (int i = 0; i < tongues.Length; i++)
        {
            float h = 0.22f + 0.5f * Mathf.PerlinNoise(Time.time * 2.6f + i * 7.3f, seed + i * 1.9f);
            var p = tongues[i].localPosition;
            tongues[i].localScale = new Vector3(0.22f, h, 0.22f);
            tongues[i].localPosition = new Vector3(p.x, h * 0.4f, p.z);
        }
        glow.intensity = steady * (0.7f + 0.5f * Mathf.PerlinNoise(Time.time * 5f, seed));
    }
}
