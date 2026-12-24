using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Column of rising air, spreading out from the vent it blows from. A deployed paraglider inside it is lifted and eased
/// towards the middle (see RE4Parkour).
/// Shown as a grated floor vent with a spinning fan, a faint shaft of lit mist, wisps winding up it, and litter caught in the draught.
/// </summary>
public class RE4Updraft : MonoBehaviour
{
    public static readonly List<RE4Updraft> All = new List<RE4Updraft>();

    [Tooltip("Of the column, a few metres up.")]
    public float radius = 4.5f;
    [Tooltip("Of the vent at its foot.")]
    public float vent = 2.5f;
    public float height = 25f;
    [Tooltip("Upward speed a glider is pushed toward inside the column.")]
    public float lift = 7f;

    Transform[] wisps, litter;
    Material[] wispMats;
    float[] seeds;
    Transform fan;
    const int WispCount = 12, LitterCount = 9;

    public static RE4Updraft Create(Vector3 basePos, float radius, float height, float lift = 7f, float vent = 2.5f)
    {
        var go = new GameObject("Updraft");
        go.transform.position = basePos;
        var u = go.AddComponent<RE4Updraft>();
        u.radius = radius;
        u.height = height;
        u.lift = lift;
        u.vent = Mathf.Min(vent, radius);
        return u;
    }

    /// <summary>The column's radius this far above the vent.</summary>
    float RadiusAt(float y) => Mathf.Lerp(vent * 1.1f, radius, y / 5f);

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Start()
    {
        BuildVent();

        // A soft column of mist, brightest at the grate
        if (!shaftMat)
        {
            shaftMat = RE4Surfaces.Glow(RE4Surfaces.Shaft(), Color.white);
            RE4Surfaces.Timed(shaftMat, "_Color", new Color(0.45f, 0.70f, 1f, 0.05f), new Color(0.85f, 0.95f, 1f, 0.10f));
            paper = new[] { Prims.Lit(new Color(0.62f, 0.60f, 0.52f)), Prims.Lit(new Color(0.34f, 0.22f, 0.10f)), Prims.Lit(new Color(0.25f, 0.24f, 0.12f)) };
        }
        RE4Surfaces.LightCone(transform, transform.position + Vector3.up * 0.5f, Vector3.up, height * 0.6f, vent * 0.85f, radius, shaftMat);

        // Wisps: long soft smears that turn to face you as they wind upward
        wisps = new Transform[WispCount];
        wispMats = new Material[WispCount];
        seeds = new float[WispCount + LitterCount];
        for (int i = 0; i < seeds.Length; i++) seeds[i] = Random.value;
        for (int i = 0; i < WispCount; i++)
        {
            wispMats[i] = RE4Surfaces.Glow(RE4Surfaces.Halo(), Color.clear);
            wisps[i] = Prims.Make(PrimitiveType.Quad, transform, Vector3.zero, new Vector3(0.45f + 0.5f * seeds[i], 3.2f + 2.5f * seeds[i], 1f),
                                  wispMats[i], false).transform;
            RE4Surfaces.NoShadows(wisps[i].GetComponent<Renderer>());
        }

        // Paper and dead leaves going round and up
        litter = new Transform[LitterCount];
        for (int i = 0; i < LitterCount; i++)
        {
            float s = 0.07f + 0.09f * seeds[WispCount + i];
            litter[i] = Prims.Make(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(s, 0.004f, s * 1.35f), paper[i % paper.Length], false).transform;
            RE4Surfaces.NoShadows(litter[i].GetComponent<Renderer>());
        }
    }

    static Material shaftMat;
    static Material[] paper;

    /// <summary>Raised concrete collar, dark shaft, spinning fan under a steel grate, faint glow.</summary>
    void BuildVent()
    {
        float radius = vent, d = radius * 2f;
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
                   Prims.Unlit(new Color(0.4f, 0.65f, 0.9f, 0.10f)), false);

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

        var cam = Camera.main;
        Vector3 eye = cam ? cam.transform.position : transform.position;
        if ((eye - transform.position).sqrMagnitude > 140f * 140f) return;
        bool isDay = RE4TimeOfDay.Daytime;
        for (int i = 0; i < WispCount; i++)
        {
            float seed = seeds[i], t = Mathf.Repeat(Time.time * (0.10f + 0.06f * seed) + seed * 5.1f, 1f);
            float ang = (seed * 360f + t * 260f) * Mathf.Deg2Rad, r = RadiusAt(t * height * 0.9f) * Mathf.Lerp(0.25f, 0.85f, Mathf.Repeat(seed * 7.3f, 1f));
            var p = new Vector3(Mathf.Cos(ang) * r, 1f + t * height * 0.9f, Mathf.Sin(ang) * r);
            wisps[i].localPosition = p;
            Vector3 to = transform.position + p - eye;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) wisps[i].rotation = Quaternion.LookRotation(to) * Quaternion.Euler(0f, 0f, 9f * Mathf.Sin(ang * 2f));
            wispMats[i].color = isDay ? new Color(0.9f, 0.97f, 1f, Fade(t) * 0.16f) : new Color(0.5f, 0.72f, 1f, Fade(t) * 0.14f);
        }
        for (int i = 0; i < LitterCount; i++)
        {
            float seed = seeds[WispCount + i], t = Mathf.Repeat(Time.time * (0.07f + 0.05f * seed) + seed * 3.7f, 1f);
            float ang = (seed * 360f + Time.time * (70f + 50f * seed)) * Mathf.Deg2Rad, r = RadiusAt(t * height * 0.75f) * (0.35f + 0.55f * Mathf.Repeat(seed * 9.1f, 1f));
            litter[i].localPosition = new Vector3(Mathf.Cos(ang) * r, 0.7f + t * height * 0.75f, Mathf.Sin(ang) * r);
            litter[i].localRotation = Quaternion.Euler(Time.time * 210f * (0.6f + seed), seed * 360f + Time.time * 130f, Time.time * 90f);
        }
    }

    /// <summary>Fades in near the bottom, out near the top.</summary>
    static float Fade(float t) => Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((1f - t) / 0.35f);

    /// <summary>Upward speed at a world point: full over most of the column, fading out near its edge and its top (0 outside every one).</summary>
    /// <param name="share">0-1: how much of the column's full push that is.</param>
    /// <param name="inward">Flat, towards the middle: 0 long there, 1 at the edge.</param>
    public static float LiftAt(Vector3 p, out float share, out Vector3 inward)
    {
        float best = 0f;
        share = 0f;
        inward = Vector3.zero;
        foreach (var u in All)
        {
            Vector3 off = u.transform.position - p;
            float y = -off.y, R = u.RadiusAt(y);
            if (y < -1f || y > u.height) continue;
            off.y = 0f;
            float r = off.magnitude / R;
            if (r >= 1f) continue;
            float k = Mathf.SmoothStep(0f, 1f, (1f - r) / 0.25f) * Mathf.Clamp01((u.height - y) / 4f);
            if (u.lift * k <= best) continue;
            best = u.lift * k;
            share = k;
            inward = off / R;
        }
        return best;
    }
}
