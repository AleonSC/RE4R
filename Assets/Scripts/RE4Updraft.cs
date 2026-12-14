using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Column of rising air. A deployed paraglider inside it is lifted (see RE4Parkour).
/// Shown as a few faint rings drifting upward.
/// </summary>
public class RE4Updraft : MonoBehaviour
{
    public static readonly List<RE4Updraft> All = new List<RE4Updraft>();

    public float radius = 2.5f;
    public float height = 25f;
    [Tooltip("Upward speed a glider is pushed toward inside the column.")]
    public float lift = 7f;

    Transform[] rings;
    const int RingCount = 6;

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
        // Vent grate on the ground
        Prims.Make(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.05f, 0f), new Vector3(radius * 1.2f, 0.05f, radius * 1.2f),
                   Prims.Lit(new Color(0.2f, 0.2f, 0.22f)), false).name = "Vent";
        var mat = Prims.Unlit(new Color(0.85f, 0.95f, 1f, 0.12f));
        rings = new Transform[RingCount];
        for (int i = 0; i < RingCount; i++)
            rings[i] = Prims.Make(PrimitiveType.Cylinder, transform, Vector3.zero,
                                  new Vector3(radius * 2f, 0.02f, radius * 2f), mat, false).transform;
    }

    void Update()
    {
        for (int i = 0; i < RingCount; i++)
        {
            float t = Mathf.Repeat(Time.time * 0.15f + i / (float)RingCount, 1f);
            rings[i].localPosition = Vector3.up * (t * height);
            float s = radius * 2f * Mathf.Lerp(0.6f, 1.1f, t);
            rings[i].localScale = new Vector3(s, 0.02f, s);
        }
    }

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
