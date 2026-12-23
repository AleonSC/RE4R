using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A cable strung between two rooftop posts. Jump at it (or fall onto it pushing forward) to grab it and ride
/// it in the direction you're looking (RE4Parkour). Ridden either way; faster downhill.
/// </summary>
public class RE4Zipline : MonoBehaviour
{
    public static readonly List<RE4Zipline> All = new List<RE4Zipline>();

    /// <summary>Cable ends (world space), at the tops of the posts.</summary>
    public Vector3 A, B;
    public float Length => Vector3.Distance(A, B);
    public Vector3 Dir => (B - A).normalized;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    /// <summary>Distance along the cable (from A) of the point closest to p.</summary>
    public float Closest(Vector3 p, out Vector3 point)
    {
        Vector3 ab = B - A;
        float t = Mathf.Clamp01(Vector3.Dot(p - A, ab) / ab.sqrMagnitude);
        point = A + ab * t;
        return t * ab.magnitude;
    }

    public Vector3 At(float s) => A + Dir * s;

    static Material postMat, cableMat;

    /// <summary>
    /// The cable runs between points <paramref name="postHeight"/> above a and b on the roofs. The posts stand half a metre to one
    /// side with an arm out to it, so you can run straight at the cable and off the far end.
    /// </summary>
    public static RE4Zipline Create(Vector3 a, Vector3 b, float postHeight = 3.4f)
    {
        if (!postMat) { postMat = Prims.Lit(new Color(0.28f, 0.3f, 0.32f)); cableMat = Prims.Lit(new Color(0.12f, 0.12f, 0.13f)); }
        var root = new GameObject("Zipline");
        var z = root.AddComponent<RE4Zipline>();
        z.A = a + Vector3.up * postHeight;
        z.B = b + Vector3.up * postHeight;

        Vector3 aside = Vector3.Cross(Vector3.up, new Vector3(b.x - a.x, 0f, b.z - a.z).normalized) * 0.55f;
        foreach (var end in new[] { a, b })
        {
            Vector3 foot = end + aside, top = foot + Vector3.up * postHeight;
            Prims.Make(PrimitiveType.Cube, root.transform, top - aside * 0.45f, new Vector3(0.09f, 0.09f, aside.magnitude * 1.2f), postMat, false,
                       Quaternion.LookRotation(aside));
            Prims.Make(PrimitiveType.Cylinder, root.transform, foot - aside * 0.4f + Vector3.up * (postHeight - 0.24f), new Vector3(0.05f, 0.31f, 0.05f), postMat, false,
                       Quaternion.LookRotation(aside) * Quaternion.Euler(48f, 0f, 0f));
            var post = Prims.Make(PrimitiveType.Cylinder, root.transform, foot + Vector3.up * (postHeight * 0.5f + 0.15f),
                                  new Vector3(0.14f, postHeight * 0.5f + 0.15f, 0.14f), postMat);
            post.name = "ZiplinePost";
            post.AddComponent<NoGrapple>();
            Prims.Make(PrimitiveType.Cube, root.transform, foot + Vector3.up * 0.05f, new Vector3(0.6f, 0.1f, 0.6f), postMat, false);
        }

        // The cable: a thin cylinder from post top to post top (no collider: riding it is scripted).
        Vector3 mid = (z.A + z.B) * 0.5f, d = z.B - z.A;
        Prims.Make(PrimitiveType.Cylinder, root.transform, mid, new Vector3(0.035f, d.magnitude * 0.5f, 0.035f), cableMat, false,
                   Quaternion.FromToRotation(Vector3.up, d.normalized)).name = "ZiplineCable";
        return z;
    }
}

/// <summary>
/// A horizontal scaffold bar over a gap between roofs. Jump at it to grab it, swing round it and press Space
/// to let go and fly off (RE4Parkour).
/// </summary>
public class RE4Bar : MonoBehaviour
{
    public static readonly List<RE4Bar> All = new List<RE4Bar>();

    public Vector3 A, B;
    public Vector3 Axis => (B - A).normalized;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public Vector3 Closest(Vector3 p)
    {
        Vector3 ab = B - A;
        float t = Mathf.Clamp01(Vector3.Dot(p - A, ab) / ab.sqrMagnitude);
        return A + ab * t;
    }

    static Material poleMat, barMat;

    /// <summary>
    /// Bar from a to b (world points at bar height), held up by scaffold poles from the ground (or a roof)
    /// at <paramref name="poleBaseY"/>.
    /// </summary>
    public static RE4Bar Create(Vector3 a, Vector3 b, float poleBaseY)
    {
        if (!poleMat) { poleMat = Prims.Lit(new Color(0.45f, 0.42f, 0.36f)); barMat = Prims.Lit(new Color(0.55f, 0.53f, 0.5f)); }
        var root = new GameObject("SwingBar");
        var bar = root.AddComponent<RE4Bar>();
        bar.A = a;
        bar.B = b;
        Vector3 ax = (b - a).normalized;

        // Poles just past each end of the bar, so they don't get in the way of the swing.
        foreach (var end in new[] { a - ax * 0.15f, b + ax * 0.15f })
        {
            float h = end.y + 0.3f - poleBaseY;
            var pole = Prims.Make(PrimitiveType.Cylinder, root.transform, new Vector3(end.x, poleBaseY + h * 0.5f, end.z),
                                  new Vector3(0.1f, h * 0.5f, 0.1f), poleMat);
            pole.name = "ScaffoldPole";
            pole.AddComponent<NoGrapple>();
            RE4Pipe.Add(new Vector3(end.x, poleBaseY, end.z), new Vector3(end.x, poleBaseY + h, end.z), 0.05f);
        }
        Vector3 d = b - a;
        Prims.Make(PrimitiveType.Cylinder, root.transform, (a + b) * 0.5f, new Vector3(0.06f, d.magnitude * 0.5f + 0.2f, 0.06f),
                   barMat, false, Quaternion.FromToRotation(Vector3.up, ax)).name = "Bar";
        return bar;
    }
}
