using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Column of rising air. A deployed paraglider inside it is lifted (see RE4Parkour).
/// Shown as a grated floor vent with a spinning fan, plus hollow rings and wisps drifting upward.
/// </summary>
public class RE4Updraft : MonoBehaviour
{
    public static readonly List<RE4Updraft> All = new List<RE4Updraft>();

    public float radius = 2.5f;
    public float height = 25f;
    [Tooltip("Upward speed a glider is pushed toward inside the column.")]
    public float lift = 7f;

    Transform[] rings;
    Material[] ringMats;
    Transform[] streaks;
    Material[] streakMats;
    float[] streakSeed;
    Transform fan;
    const int RingCount = 6;
    const int RingSegments = 24;
    const int StreakCount = 10;
    static readonly Color Air = new Color(0.85f, 0.95f, 1f);

    public static RE4Updraft Create(Vector3 basePos, float radius, float height, float lift = 7f)
    {
        var go = new GameObject("Updraft");
        go.transform.position = basePos;
        var u = go.AddComponent<RE4Updraft>();
        u.radius = radius;
        u.height = height;
        u.lift = lift;
        return u;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Start()
    {
        BuildVent();

        // Hollow rings (built from short segments) instead of solid discs.
        rings = new Transform[RingCount];
        ringMats = new Material[RingCount];
        float seg = 2f * Mathf.PI / RingSegments * 1.05f; // slight overlap so the ring reads as continuous
        for (int i = 0; i < RingCount; i++)
        {
            var ring = new GameObject("Ring").transform;
            ring.SetParent(transform, false);
            ringMats[i] = Prims.Unlit(Air);
            for (int k = 0; k < RingSegments; k++)
            {
                float a = k * 360f / RingSegments;
                var rot = Quaternion.Euler(0f, a, 0f);
                Prims.Make(PrimitiveType.Cube, ring, rot * Vector3.forward, new Vector3(seg, 0.025f, 0.035f),
                           ringMats[i], false, rot);
            }
            rings[i] = ring;
        }

        // Thin vertical wisps rising through the column.
        streaks = new Transform[StreakCount];
        streakMats = new Material[StreakCount];
        streakSeed = new float[StreakCount];
        for (int i = 0; i < StreakCount; i++)
        {
            streakMats[i] = Prims.Unlit(Air);
            streakSeed[i] = Random.value;
            streaks[i] = Prims.Make(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(0.03f, 1.6f, 0.03f),
                                    streakMats[i], false).transform;
        }
    }

    /// <summary>Raised concrete collar, dark shaft, spinning fan under a steel grate, faint glow.</summary>
    void BuildVent()
    {
        float d = radius * 2f;
        var concrete = Prims.Lit(new Color(0.42f, 0.41f, 0.39f));
        var steel = Prims.Lit(new Color(0.28f, 0.29f, 0.31f));
        var shaft = Prims.Lit(new Color(0.05f, 0.05f, 0.06f));
        var hub = Prims.Lit(new Color(0.55f, 0.45f, 0.15f));

        var v = new GameObject("Vent").transform;
        v.SetParent(transform, false);

        // Collar with a chamfer-like lower step
        Prims.Make(PrimitiveType.Cylinder, v, new Vector3(0f, 0.06f, 0f), new Vector3(d * 1.22f, 0.06f, d * 1.22f), concrete, false);
        Prims.Make(PrimitiveType.Cylinder, v, new Vector3(0f, 0.15f, 0f), new Vector3(d * 1.12f, 0.15f, d * 1.12f), concrete, false);
        // Dark shaft opening, just above the collar top
        Prims.Make(PrimitiveType.Cylinder, v, new Vector3(0f, 0.302f, 0f), new Vector3(d, 0.002f, d), shaft, false);
        // Soft glow in the shaft so it reads as "active"
        Prims.Make(PrimitiveType.Cylinder, v, new Vector3(0f, 0.304f, 0f), new Vector3(d * 0.85f, 0.001f, d * 0.85f),
                   Prims.Unlit(new Color(0.6f, 0.85f, 1f, 0.12f)), false);

        // Fan, spinning under the grate
        fan = new GameObject("Fan").transform;
        fan.SetParent(v, false);
        fan.localPosition = new Vector3(0f, 0.38f, 0f);
        for (int k = 0; k < 4; k++)
        {
            var rot = Quaternion.Euler(0f, k * 45f, 0f) * Quaternion.Euler(15f, 0f, 0f);
            Prims.Make(PrimitiveType.Cube, fan, Vector3.zero, new Vector3(d * 0.85f, 0.02f, radius * 0.22f), steel, false, rot);
        }
        Prims.Make(PrimitiveType.Cylinder, fan, Vector3.zero, new Vector3(radius * 0.3f, 0.04f, radius * 0.3f), hub, false);

        // Grate: parallel bars clipped to the circle, plus a cross brace and a rim band
        const int bars = 9;
        float gy = 0.5f;
        for (int i = 0; i < bars; i++)
        {
            float x = Mathf.Lerp(-radius, radius, (i + 0.5f) / bars);
            float len = 2f * Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));
            Prims.Make(PrimitiveType.Cube, v, new Vector3(x, gy, 0f), new Vector3(0.06f, 0.06f, len), steel, false);
        }
        Prims.Make(PrimitiveType.Cube, v, new Vector3(0f, gy + 0.01f, 0f), new Vector3(d, 0.07f, 0.12f), steel, false);
        for (int k = 0; k < 32; k++)
        {
            var rot = Quaternion.Euler(0f, k * 360f / 32, 0f);
            Prims.Make(PrimitiveType.Cube, v, new Vector3(0f, 0.42f, 0f) + rot * (Vector3.forward * radius),
                       new Vector3(d * Mathf.PI / 32 * 1.05f, 0.25f, 0.12f), steel, false, rot);
        }
    }

    void Update()
    {
        if (fan) fan.Rotate(0f, 400f * Time.deltaTime, 0f, Space.Self);

        for (int i = 0; i < RingCount; i++)
        {
            float t = Mathf.Repeat(Time.time * 0.15f + i / (float)RingCount, 1f);
            rings[i].localPosition = Vector3.up * (0.6f + t * height);
            rings[i].localRotation = Quaternion.Euler(0f, Time.time * 20f + i * 37f, 0f);
            float s = radius * Mathf.Lerp(0.55f, 1.05f, t);
            rings[i].localScale = new Vector3(s, 1f, s);
            ringMats[i].color = WithAlpha(Fade(t) * 0.35f);
        }

        for (int i = 0; i < StreakCount; i++)
        {
            float t = Mathf.Repeat(Time.time * 0.22f + streakSeed[i], 1f);
            float ang = (streakSeed[i] * 360f + Time.time * 25f) * Mathf.Deg2Rad;
            float r = radius * Mathf.Lerp(0.2f, 0.9f, Mathf.Repeat(streakSeed[i] * 7.3f, 1f));
            streaks[i].localPosition = new Vector3(Mathf.Cos(ang) * r, 1f + t * height * 0.8f, Mathf.Sin(ang) * r);
            streakMats[i].color = WithAlpha(Fade(t) * 0.25f);
        }
    }

    /// <summary>Fades in near the bottom, out near the top.</summary>
    static float Fade(float t) => Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((1f - t) / 0.35f);

    static Color WithAlpha(float a) => new Color(Air.r, Air.g, Air.b, a);

    /// <summary>Lift at a world point (0 outside every column). Weaker near the edge and the top.</summary>
    public static float LiftAt(Vector3 p)
    {
        float best = 0f;
        foreach (var u in All)
        {
            Vector3 b = u.transform.position;
            float y = p.y - b.y;
            if (y < -1f || y > u.height) continue;
            float r = new Vector2(p.x - b.x, p.z - b.z).magnitude;
            if (r > u.radius) continue;
            float k = (1f - 0.4f * r / u.radius) * Mathf.Clamp01((u.height - y) / 4f);
            best = Mathf.Max(best, u.lift * k);
        }
        return best;
    }
}
