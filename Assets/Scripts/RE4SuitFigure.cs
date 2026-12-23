using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Stormglass suit as a figure: a dark bodysuit on a dozen joints, and the plates that go over it. The plates are cut
/// like crystal, pearl over deep teal, with thin seams of violet-white light. The helmet has no face, only one upright
/// seam where its two halves meet, and four long vanes fold out of the back.
/// <para>
/// Each plate hangs from its joint but can be let go: drifting apart on the stand, circling, or flying in to lock
/// (<see cref="Loose"/>). <see cref="Pose"/> moves the joints.
/// </para>
/// </summary>
public class RE4SuitFigure : MonoBehaviour
{
    public static readonly Color Storm = new Color(0.72f, 0.66f, 1f);

    public sealed class Plate
    {
        public Transform t, joint;
        public Vector3 middle;      // of the plate, in its joint's space
        public Vector3 apart;       // which way it drifts off, in the figure's space
    }

    /// <summary>Feet first, then up the body and out along the arms; the helmet's halves and the vanes come last.</summary>
    public readonly List<Plate> plates = new List<Plate>();
    public const int VaneCount = 4;
    public int HelmetFrom => plates.Count - VaneCount - 2;
    public int VanesFrom => plates.Count - VaneCount;

    Transform hips, chest, head;
    readonly Transform[] shoulder = new Transform[2], elbow = new Transform[2], hand = new Transform[2],
                         thigh = new Transform[2], knee = new Transform[2], foot = new Transform[2], vane = new Transform[VaneCount];
    readonly TrailRenderer[] trails = new TrailRenderer[2];
    Transform under;
    Renderer[] all;
    bool visible = true, shadowOnly;

    public Transform Head => head;
    public Transform Chest => chest;
    public Transform Hand(int side) => hand[side];

    // ------------------------------------------------------------------ Materials

    static Material pearl, teal, dark, glow, blade;

    static void Materials()
    {
        if (pearl) return;
        pearl = Prims.Lit(new Color(0.78f, 0.81f, 0.84f));
        RE4Streets.SetGloss(pearl, 0.78f);
        teal = Prims.Lit(new Color(0.045f, 0.135f, 0.165f));
        RE4Streets.SetGloss(teal, 0.85f);
        dark = Prims.Lit(new Color(0.045f, 0.05f, 0.065f));
        RE4Streets.SetGloss(dark, 0.35f);
        glow = Prims.Lit(new Color(0.3f, 0.27f, 0.5f));
        glow.EnableKeyword("_EMISSION");
        blade = Prims.Lit(new Color(0.1f, 0.26f, 0.32f));
        RE4Streets.SetGloss(blade, 0.92f);
        blade.EnableKeyword("_EMISSION");
        Power(1f);
    }

    /// <summary>How brightly the seams burn: 0 out, 1 as usual.</summary>
    public static void Power(float k)
    {
        if (!glow) return;
        float day = RE4TimeOfDay.Daytime ? 0.7f : 1f;
        glow.SetColor("_EmissionColor", new Color(0.78f, 0.7f, 1f) * (3.4f * k * day));
        blade.SetColor("_EmissionColor", new Color(0.2f, 0.3f, 0.55f) * (0.35f * k * day));
    }

    // ------------------------------------------------------------------ Shapes

    /// <summary>Eight-cornered section round c, <paramref name="w"/> and <paramref name="d"/> half its size each way.</summary>
    static Vector3[] Cut(Vector3 c, Vector3 w, Vector3 d, float corner = 0.45f)
    {
        Vector3 a = w * corner, b = d * corner;
        return new[] { c + w + b, c + a + d, c - a + d, c - w + b, c - w - b, c - a - d, c + a - d, c + w - b };
    }

    /// <summary>A plate cut from sections up the limb: height, half width, half depth, how far forward (and across).</summary>
    static void Hull(Material m, params (float y, float w, float d, float z, float x)[] rows)
    {
        var rings = new Vector3[rows.Length][];
        for (int i = 0; i < rows.Length; i++)
            rings[i] = Cut(new Vector3(rows[i].x, rows[i].y, rows[i].z), Vector3.right * rows[i].w, Vector3.forward * rows[i].d);
        RE4Kit.Loft(rings, m, 1f, 12f);
    }

    /// <summary>A shard: thin, broadest a third of the way up, from root to tip.</summary>
    static void Shard(Material m, Vector3 root, Vector3 tip, Vector3 across, float wide, float thick)
    {
        Vector3 along = tip - root, thin = Vector3.Cross(along, across).normalized * thick;
        across = across.normalized * wide;
        RE4Kit.Loft(new[] { Cut(root, across * 0.6f, thin), Cut(root + along * 0.32f, across, thin * 1.15f), Cut(root + along * 0.97f, across * 0.1f, thin * 0.2f) }, m, 1f, 12f);
    }

    static void Seam(Vector3 a, Vector3 b, float w = 0.008f) => RE4Kit.Beam(a, b, w, w, glow, 1f, false, false);

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // ------------------------------------------------------------------ Making it

    public static RE4SuitFigure Create()
    {
        Materials();
        var f = new GameObject("StormglassSuit").AddComponent<RE4SuitFigure>();
        f.Build();
        return f;
    }

    static Transform Joint(string name, Transform parent, float x, float y, float z)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = new Vector3(x, y, z);
        return t;
    }

    void Add(Transform joint, Vector3 middle, Vector3 apart, System.Action build)
    {
        var t = RE4Kit.Part("Plate", joint, build);
        plates.Add(new Plate { t = t, joint = joint, middle = middle, apart = apart });
    }

    void Build()
    {
        hips = Joint("Hips", transform, 0f, 1.0f, 0f);
        chest = Joint("Chest", hips, 0f, 0.22f, 0f);
        head = Joint("Head", chest, 0f, 0.42f, 0f);
        for (int i = 0; i < 2; i++)
        {
            float k = i == 0 ? -1f : 1f;
            shoulder[i] = Joint("Shoulder", chest, k * 0.225f, 0.27f, 0f);
            elbow[i] = Joint("Elbow", shoulder[i], 0f, -0.3f, 0f);
            hand[i] = Joint("Hand", elbow[i], 0f, -0.27f, 0f);
            thigh[i] = Joint("Thigh", hips, k * 0.105f, -0.04f, 0f);
            knee[i] = Joint("Knee", thigh[i], 0f, -0.45f, 0f);
            foot[i] = Joint("Foot", knee[i], 0f, -0.43f, 0f);
        }

        BuildUnder();

        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(foot[i], V(0f, 0f, 0.05f), V(k, -0.2f, 0.5f), () => Boot()); }
        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(knee[i], V(0f, -0.2f, 0f), V(k, 0f, 0.2f), () => Shin()); }
        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(thigh[i], V(0f, -0.2f, 0f), V(k, 0f, -0.3f), () => Thigh(k)); }
        Add(hips, V(0f, 0f, 0f), V(0f, -0.3f, 1f), Belt);
        Add(chest, V(0f, -0.06f, 0f), V(0f, 0f, 1f), Belly);
        Add(chest, V(0f, 0.18f, 0.06f), V(0f, 0.3f, 1f), Front);
        Add(chest, V(0f, 0.18f, -0.08f), V(0f, 0.2f, -1f), Back);
        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(shoulder[i], V(0f, 0f, 0f), V(k, 0.7f, 0f), () => Pauldron(k)); }
        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(shoulder[i], V(0f, -0.17f, 0f), V(k, 0f, 0.4f), () => UpperArm()); }
        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(elbow[i], V(0f, -0.13f, 0f), V(k, 0f, -0.2f), () => Forearm(k)); }
        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(hand[i], V(0f, -0.05f, 0f), V(k, -0.3f, 0.3f), () => Glove(k)); }
        for (int i = 0; i < 2; i++) { float k = i == 0 ? -1f : 1f; Add(head, V(k * 0.05f, 0.14f, 0f), V(k, 0.4f, 0f), () => HelmetHalf(k)); }
        for (int i = 0; i < VaneCount; i++)
        {
            float k = i % 2 == 0 ? -1f : 1f;
            bool upper = i < 2;
            vane[i] = Joint("Vane", chest, k * (upper ? 0.085f : 0.07f), upper ? 0.25f : 0.05f, -0.17f);
            Add(vane[i], V(0f, upper ? 0.5f : 0.35f, 0f), V(k, upper ? 0.6f : 0f, -1f), () => Vane(k, upper ? 1.15f : 0.78f));
        }
        for (int i = 0; i < 2; i++)
        {
            var tip = Joint("Tip", vane[i], 0f, 1.1f, 0f).gameObject;
            var tr = trails[i] = tip.AddComponent<TrailRenderer>();
            tr.sharedMaterial = RE4Surfaces.Glow(Texture2D.whiteTexture, new Color(Storm.r, Storm.g, Storm.b, 0.5f));
            tr.time = 0.35f;
            tr.startWidth = 0.09f;
            tr.endWidth = 0f;
            tr.minVertexDistance = 0.3f;
            tr.emitting = false;
            RE4Surfaces.NoShadows(tr);
        }
        all = GetComponentsInChildren<MeshRenderer>(true);
        Rest();
    }

    void BuildUnder()
    {
        void Skin(Transform joint, System.Action build) { var t = RE4Kit.Part("Under", joint, build); under = under ? under : t; unders.Add(t.gameObject); }
        Skin(hips, () => Hull(dark, (-0.14f, 0.09f, 0.075f, 0f, 0f), (-0.04f, 0.15f, 0.1f, 0f, 0f), (0.1f, 0.13f, 0.09f, 0f, 0f)));
        Skin(chest, () => Hull(dark, (-0.14f, 0.125f, 0.088f, 0f, 0f), (0.05f, 0.15f, 0.105f, 0f, 0f), (0.24f, 0.18f, 0.105f, 0f, 0f), (0.34f, 0.1f, 0.07f, 0f, 0f), (0.42f, 0.055f, 0.055f, 0.01f, 0f)));
        Skin(head, () => RE4Kit.Blob(V(0f, 0.125f, 0.012f), V(0.17f, 0.25f, 0.2f), dark, 14));
        for (int i = 0; i < 2; i++)
        {
            Skin(shoulder[i], () => { RE4Kit.Ball(Vector3.zero, 0.068f, dark, 10); RE4Kit.Tube(Vector3.zero, V(0f, -0.3f, 0f), 0.055f, dark, 10, true, true, 0.045f); });
            Skin(elbow[i], () => { RE4Kit.Ball(Vector3.zero, 0.047f, dark, 10); RE4Kit.Tube(Vector3.zero, V(0f, -0.27f, 0f), 0.045f, dark, 10, true, true, 0.032f); });
            Skin(hand[i], () => Hull(dark, (0f, 0.028f, 0.035f, 0f, 0f), (-0.08f, 0.03f, 0.042f, 0f, 0f), (-0.15f, 0.018f, 0.03f, 0.01f, 0f)));
            Skin(thigh[i], () => RE4Kit.Tube(V(0f, 0.03f, 0f), V(0f, -0.45f, 0f), 0.088f, dark, 12, true, true, 0.058f));
            Skin(knee[i], () => { RE4Kit.Ball(Vector3.zero, 0.058f, dark, 10); RE4Kit.Tube(Vector3.zero, V(0f, -0.43f, 0f), 0.056f, dark, 12, true, true, 0.04f); });
            Skin(foot[i], () => RE4Kit.Blob(V(0f, -0.035f, 0.05f), V(0.085f, 0.08f, 0.24f), dark, 10));
        }
    }
    readonly List<GameObject> unders = new List<GameObject>();

    static void Boot()
    {
        // Along the foot, heel to toe
        var u = Vector3.up;
        Vector3[] R(float z, float y, float w, float h) => Cut(V(0f, y, z), Vector3.right * w, u * h);
        RE4Kit.Loft(new[] { R(-0.105f, -0.025f, 0.035f, 0.045f), R(-0.06f, -0.01f, 0.057f, 0.066f), R(0.05f, -0.02f, 0.062f, 0.058f), R(0.14f, -0.042f, 0.054f, 0.036f), R(0.205f, -0.06f, 0.024f, 0.016f) }, pearl, 1f, 12f);
        RE4Kit.Box(V(0f, -0.073f, 0.04f), V(0.1f, 0.018f, 0.25f), Quaternion.identity, teal, 1f, true, RE4Kit.Side.None, 0.006f);
        Shard(teal, V(0f, -0.02f, -0.08f), V(0f, 0.1f, -0.15f), Vector3.right, 0.03f, 0.014f);
        foreach (float k in new[] { -1f, 1f }) Seam(V(k * 0.063f, -0.03f, -0.05f), V(k * 0.058f, -0.045f, 0.11f));
    }

    static void Shin()
    {
        Hull(teal, (-0.4f, 0.054f, 0.054f, 0f, 0f), (-0.24f, 0.066f, 0.07f, -0.006f, 0f), (-0.08f, 0.074f, 0.078f, -0.008f, 0f), (-0.03f, 0.066f, 0.066f, 0f, 0f));
        Shard(pearl, V(0f, -0.4f, 0.05f), V(0f, 0.09f, 0.092f), Vector3.right, 0.056f, 0.024f);        // greave, up over the knee
        Shard(pearl, V(0f, -0.1f, -0.07f), V(0f, -0.37f, -0.062f), Vector3.right, 0.045f, 0.018f);
        Seam(V(0f, -0.38f, 0.076f), V(0f, -0.05f, 0.108f));
    }

    static void Thigh(float k)
    {
        Hull(teal, (-0.39f, 0.07f, 0.074f, 0f, 0f), (-0.24f, 0.09f, 0.092f, 0f, k * 0.004f), (-0.08f, 0.1f, 0.1f, 0f, k * 0.008f), (-0.02f, 0.084f, 0.09f, 0f, k * 0.012f));
        Shard(pearl, V(k * 0.045f, -0.06f, 0.088f), V(k * 0.02f, -0.4f, 0.076f), V(1f, 0f, -k * 0.5f), 0.062f, 0.02f);
        Shard(pearl, V(k * 0.1f, -0.04f, -0.01f), V(k * 0.08f, -0.36f, -0.01f), Vector3.forward, 0.055f, 0.018f);
        Seam(V(k * 0.085f, -0.1f, 0.062f), V(k * 0.066f, -0.35f, 0.055f));
    }

    static void Belt()
    {
        Hull(teal, (-0.12f, 0.1f, 0.085f, 0f, 0f), (-0.03f, 0.165f, 0.112f, 0f, 0f), (0.05f, 0.158f, 0.108f, 0f, 0f));
        RE4Kit.Box(V(0f, 0.045f, 0f), V(0.33f, 0.028f, 0.228f), Quaternion.identity, pearl, 1f, true, RE4Kit.Side.None, 0.01f);
        Shard(pearl, V(0f, 0.03f, 0.108f), V(0f, -0.21f, 0.1f), Vector3.right, 0.042f, 0.014f);
        foreach (float k in new[] { -1f, 1f })
        {
            Shard(teal, V(k * 0.085f, 0.03f, 0.105f), V(k * 0.12f, -0.17f, 0.115f), V(1f, 0f, -k * 0.4f), 0.036f, 0.012f);
            Shard(pearl, V(k * 0.16f, 0.03f, 0f), V(k * 0.19f, -0.19f, 0f), Vector3.forward, 0.05f, 0.014f);
        }
        Seam(V(-0.12f, 0.045f, 0.116f), V(0.12f, 0.045f, 0.116f), 0.007f);
    }

    static void Belly()
    {
        for (int i = 0; i < 3; i++)      // three bands, each lapping the next
        {
            float y = -0.15f + i * 0.075f, w = 0.13f + 0.008f * i;
            Hull(i == 1 ? pearl : teal, (y, w * 0.95f, 0.1f, 0f, 0f), (y + 0.03f, w + 0.006f, 0.108f, 0.002f, 0f), (y + 0.08f, w, 0.1f, 0f, 0f));
        }
    }

    static void Front()
    {
        foreach (float k in new[] { -1f, 1f })
        {
            // Two broad facets that part along the breastbone, a collar shard over each
            RE4Kit.Loft(new[]
            {
                Cut(V(k * 0.062f, 0.045f, 0.075f), V(0.052f, 0f, -k * 0.012f), V(0f, 0f, 0.05f)),
                Cut(V(k * 0.092f, 0.17f, 0.085f), V(0.088f, 0f, -k * 0.022f), V(0f, 0f, 0.058f)),
                Cut(V(k * 0.098f, 0.27f, 0.062f), V(0.09f, 0f, -k * 0.022f), V(0f, 0f, 0.05f)),
                Cut(V(k * 0.085f, 0.335f, 0.03f), V(0.055f, 0f, 0f), V(0f, 0f, 0.035f)),
            }, pearl, 1f, 12f);
            Shard(teal, V(k * 0.04f, 0.29f, 0.085f), V(k * 0.12f, 0.43f, -0.015f), V(1f, 0f, 0f), 0.04f, 0.014f);
        }
        // The light runs up between them and forks, like a strike upside down
        Seam(V(0f, 0.03f, 0.126f), V(0f, 0.15f, 0.142f), 0.012f);
        foreach (float k in new[] { -1f, 1f })
        {
            Seam(V(0f, 0.15f, 0.142f), V(k * 0.045f, 0.22f, 0.143f), 0.009f);
            Seam(V(k * 0.045f, 0.22f, 0.143f), V(k * 0.04f, 0.262f, 0.128f), 0.007f);
            Seam(V(k * 0.045f, 0.22f, 0.143f), V(k * 0.125f, 0.272f, 0.108f), 0.006f);
        }
    }

    static void Back()
    {
        Hull(teal, (-0.02f, 0.11f, 0.03f, -0.1f, 0f), (0.12f, 0.155f, 0.045f, -0.108f, 0f), (0.27f, 0.165f, 0.045f, -0.1f, 0f), (0.34f, 0.09f, 0.03f, -0.075f, 0f));
        Shard(pearl, V(0f, -0.08f, -0.13f), V(0f, 0.4f, -0.12f), Vector3.right, 0.035f, 0.022f);
        foreach (float k in new[] { -1f, 1f })
            foreach (float y in new[] { 0.05f, 0.25f })
            {
                RE4Kit.Tube(V(k * 0.08f, y - 0.035f, -0.16f), V(k * 0.08f, y + 0.035f, -0.16f), 0.028f, pearl, 8);
                Seam(V(k * 0.052f, y, -0.155f), V(k * 0.03f, y + 0.03f, -0.152f));
            }
    }

    static void Pauldron(float k)
    {
        for (int i = 0; i < 3; i++)
        {
            float t = i / 2f;
            Shard(i == 1 ? teal : pearl, V(k * (-0.045f + 0.02f * t), 0.075f - 0.04f * t, 0.01f), V(k * (0.15f + 0.02f * t), 0.12f - 0.13f * t, -0.035f), Vector3.forward, 0.1f - 0.01f * t, 0.016f);
        }
        Hull(teal, (-0.05f, 0.07f, 0.08f, 0f, k * 0.012f), (0.03f, 0.078f, 0.084f, 0f, k * 0.01f), (0.075f, 0.04f, 0.05f, 0f, 0f));
        Seam(V(k * 0.01f, 0.09f, 0.07f), V(k * 0.12f, 0.075f, 0.03f));
    }

    static void UpperArm()
    {
        Hull(teal, (-0.27f, 0.054f, 0.056f, 0f, 0f), (-0.16f, 0.066f, 0.068f, 0f, 0f), (-0.06f, 0.062f, 0.064f, 0f, 0f));
        Shard(pearl, V(0f, -0.07f, 0.055f), V(0f, -0.27f, 0.05f), Vector3.right, 0.042f, 0.015f);
    }

    static void Forearm(float k)
    {
        Hull(teal, (-0.255f, 0.042f, 0.044f, 0f, 0f), (-0.14f, 0.056f, 0.06f, 0f, 0f), (-0.03f, 0.058f, 0.062f, 0f, 0f));
        Shard(pearl, V(k * 0.05f, -0.24f, 0f), V(k * 0.085f, 0.09f, -0.035f), Vector3.forward, 0.045f, 0.018f);      // a fin back past the elbow
        Shard(pearl, V(0f, -0.03f, 0.055f), V(0f, -0.25f, 0.042f), Vector3.right, 0.036f, 0.013f);
        Seam(V(k * 0.066f, -0.21f, 0.025f), V(k * 0.076f, -0.03f, 0.022f));
    }

    static void Glove(float k)
    {
        Hull(pearl, (0.01f, 0.036f, 0.042f, 0f, 0f), (-0.05f, 0.036f, 0.05f, 0.002f, 0f), (-0.085f, 0.03f, 0.047f, 0.004f, 0f));
        for (int i = 0; i < 4; i++)
        {
            float z = -0.03f + i * 0.021f;
            Vector3 a = V(0f, -0.08f, z), b = V(-k * 0.012f, -0.125f, z + 0.002f), c = V(-k * 0.034f, -0.155f, z + 0.002f);
            RE4Kit.Tube(a, b, 0.0105f, teal, 6);
            RE4Kit.Tube(b, c, 0.0095f, teal, 6, true, true, 0.006f);
        }
        RE4Kit.Tube(V(0f, -0.03f, 0.045f), V(-k * 0.02f, -0.085f, 0.07f), 0.012f, teal, 6, true, true, 0.008f);
        foreach (float z in new[] { -0.02f, 0.022f }) Seam(V(k * 0.037f, -0.015f, z), V(k * 0.033f, -0.082f, z), 0.006f);
    }

    static void HelmetHalf(float k)
    {
        // Half of a tall cut stone: flat along the middle, where the light shows between the two
        Vector3[] R(float y, float w, float front, float back)
        {
            float x0 = k * 0.004f;
            return new[] { V(x0, y, front), V(k * w * 0.55f, y, front * 0.86f), V(k * w, y, front * 0.3f), V(k * w, y, -back * 0.45f), V(k * w * 0.6f, y, -back * 0.92f), V(x0, y, -back) };
        }
        RE4Kit.Loft(new[] { R(-0.015f, 0.058f, 0.085f, 0.07f), R(0.035f, 0.088f, 0.128f, 0.1f), R(0.13f, 0.108f, 0.138f, 0.128f), R(0.21f, 0.098f, 0.118f, 0.128f), R(0.275f, 0.055f, 0.06f, 0.095f), R(0.3f, 0.012f, 0.0f, 0.05f) }, teal, 1f, 12f);
        Shard(pearl, V(k * 0.05f, 0.0f, 0.105f), V(k * 0.028f, 0.27f, 0.075f), V(1f, 0f, -k * 0.75f), 0.034f, 0.014f);      // brow to jaw, beside the seam
        Shard(pearl, V(k * 0.1f, 0.06f, 0.035f), V(k * 0.125f, 0.33f, -0.13f), V(0f, -0.45f, 1f), 0.04f, 0.012f);           // swept back off the temple
        Seam(V(k * 0.003f, 0.02f, 0.124f), V(k * 0.003f, 0.13f, 0.14f), 0.011f);
        Seam(V(k * 0.003f, 0.13f, 0.14f), V(k * 0.003f, 0.215f, 0.119f), 0.011f);
        Seam(V(k * 0.003f, 0.215f, 0.119f), V(k * 0.003f, 0.278f, 0.058f), 0.008f);
    }

    static void Vane(float k, float len)
    {
        // Upright from its hinge: narrow at the root, widest a third up, drawn out to a point that hooks inwards
        Vector3[] R(float y, float x, float w, float t) => Cut(V(k * x, y, 0f), Vector3.right * w, Vector3.forward * t, 0.6f);
        RE4Kit.Loft(new[] { R(0f, 0f, 0.022f, 0.016f), R(len * 0.12f, 0.02f, 0.034f, 0.014f), R(len * 0.4f, 0.06f, 0.062f, 0.011f), R(len * 0.75f, 0.05f, 0.04f, 0.008f), R(len, -0.02f, 0.004f, 0.003f) }, blade, 1f, 14f);
        RE4Kit.Loft(new[] { R(0f, 0f, 0.026f, 0.021f), R(len * 0.16f, 0.022f, 0.02f, 0.019f), R(len * 0.34f, 0.03f, 0.006f, 0.014f) }, pearl, 1f, 14f);
        Vector3 E(float y, float x) => V(k * x, y, 0f);
        Seam(E(len * 0.14f, 0.058f), E(len * 0.4f, 0.123f), 0.009f);
        Seam(E(len * 0.4f, 0.123f), E(len * 0.75f, 0.091f), 0.008f);
        Seam(E(len * 0.75f, 0.091f), E(len * 0.98f, -0.012f), 0.006f);
    }

    /// <summary>Forearm and glove on their own, for the view from inside the helmet. Side 0 left, 1 right.</summary>
    public static Transform ArmAlone(Transform parent, int side)
    {
        Materials();
        float k = side == 0 ? -1f : 1f;
        var root = new GameObject("SuitArm").transform;
        root.SetParent(parent, false);
        RE4Kit.Part("Forearm", root, () => { Forearm(k); RE4Kit.Tube(Vector3.zero, V(0f, -0.27f, 0f), 0.045f, dark, 10, true, true, 0.032f); });
        RE4Kit.Part("Glove", root, () => Glove(k)).localPosition = V(0f, -0.27f, 0f);
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) RE4Surfaces.NoShadows(r);
        return root;
    }

    // ------------------------------------------------------------------ Showing it

    /// <summary>Seen or not; or not seen but still throwing a shadow (looking out of it).</summary>
    public void Show(bool on, bool onlyShadow = false)
    {
        if (on == visible && onlyShadow == shadowOnly) return;
        visible = on;
        shadowOnly = onlyShadow;
        foreach (var r in all)
        {
            if (!r) continue;
            r.enabled = on;
            r.shadowCastingMode = onlyShadow ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }

    public void ShowUnder(bool on) { foreach (var g in unders) if (g.activeSelf != on) g.SetActive(on); }

    public void Trails(bool on) { foreach (var t in trails) if (t && t.emitting != on) t.emitting = on; }

    /// <summary>Put plate i at this place in the world, <paramref name="fit"/> of the way to where it belongs (1: locked on).</summary>
    public void Loose(int i, Vector3 at, Quaternion turn, float fit, float size = 1f)
    {
        var p = plates[i];
        if (fit >= 1f)
        {
            p.t.localPosition = Vector3.zero;
            p.t.localRotation = Quaternion.identity;
            p.t.localScale = Vector3.one;
            return;
        }
        Quaternion q = Quaternion.Slerp(turn, p.joint.rotation, fit);
        Vector3 mid = Vector3.Lerp(at, p.joint.TransformPoint(p.middle), fit);
        p.t.SetPositionAndRotation(mid - q * p.middle, q);
        p.t.localScale = Vector3.one * size;
        if (size != 1f) p.t.position = mid - q * (p.middle * size);
    }

    public Vector3 Home(int i) => plates[i].joint.TransformPoint(plates[i].middle);

    // ------------------------------------------------------------------ Moving it

    /// <summary>What the figure is doing, everything but the angles from 0 to 1.</summary>
    public struct Doing
    {
        public Quaternion body;         // of the whole figure, in the world
        public float flying, fast;      // off the ground; stretched out at speed
        public float stride, step;      // walking: where in the stride, how big a one
        public float spread;            // vanes open
        public float hold;              // arms out from the sides, head back (being suited up)
        public float slam;              // coming down fist first
        public Vector3 aim;             // where the arms point, if they do
        public float aimLeft, aimRight;
        public float raise;             // right hand up to call the storm
        public float lookPitch;         // degrees, down positive
    }

    void Rest()
    {
        var d = new Doing { body = transform.rotation, spread = 0f };
        Pose(d, 1f, 0f);
    }

    static Quaternion Q(float x, float y, float z) => Quaternion.Euler(x, y, z);

    /// <summary><paramref name="k"/>: how much of the way to the new pose to go (1: all of it).</summary>
    public void Pose(in Doing d, float k, float time)
    {
        transform.rotation = Quaternion.Slerp(transform.rotation, d.body, k);
        float breathe = Mathf.Sin(time * 1.6f), fly = d.flying, fast = d.fast, air = fly * (1f - fast);
        float swing = Mathf.Sin(d.stride) * d.step * (1f - fly);

        void Turn(Transform t, Quaternion q) => t.localRotation = Quaternion.Slerp(t.localRotation, q, k);

        // Standing: feet planted; hovering: hanging a little forward, one knee up; at speed: straight as a dart
        float dip = Mathf.Abs(Mathf.Cos(d.stride)) * d.step * (1f - fly) * 0.035f;
        hips.localPosition = Vector3.Lerp(hips.localPosition, V(0f, 1f - dip - 0.34f * d.slam + 0.03f * air * breathe, 0f), k);
        Turn(hips, Q(4f * air + 24f * d.slam + 6f * d.step * (1f - fly), 0f, 0f));
        Turn(chest, Q(-4f * air - 10f * fast + 16f * d.slam - 8f * d.hold + breathe * 0.8f, -swing * 9f, 0f));
        Turn(head, Q(-52f * fast * (1f - 0.4f * d.slam) - 14f * d.hold + Mathf.Clamp(d.lookPitch, -45f, 45f) * 0.5f * (1f - fast), 0f, 0f));

        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f, sw = swing * s;
            // Arms: at the sides, out and down to balance, or back along the body
            Quaternion arm = Quaternion.Slerp(Q(sw * 34f, 0f, s * (9f + breathe)), Q(18f + 5f * breathe, 0f, s * (34f + 5f * breathe)), air);
            arm = Quaternion.Slerp(arm, Q(24f, 0f, s * 13f), fly * fast);
            float bend = Mathf.Lerp(-12f - 22f * d.step * (1f - fly), -26f, air);
            bend = Mathf.Lerp(bend, -6f, fly * fast);
            arm = Quaternion.Slerp(arm, Q(-6f, 0f, s * 58f), d.hold);
            bend = Mathf.Lerp(bend, -8f, d.hold);
            if (i == 1) { arm = Quaternion.Slerp(arm, Q(-172f, 0f, 8f), d.raise); bend = Mathf.Lerp(bend, -4f, d.raise); }
            arm = Quaternion.Slerp(arm, i == 1 ? Q(-62f, 0f, 4f) : Q(52f, 0f, -34f), d.slam);
            bend = Mathf.Lerp(bend, i == 1 ? -18f : -20f, d.slam);
            float aim = i == 0 ? d.aimLeft : d.aimRight;
            if (aim > 0.01f)
            {
                Vector3 way = shoulder[i].parent.InverseTransformDirection(d.aim - shoulder[i].position);
                arm = Quaternion.Slerp(arm, Quaternion.FromToRotation(Vector3.down, way.normalized), aim);
                bend = Mathf.Lerp(bend, -3f, aim);
            }
            Turn(shoulder[i], arm);
            Turn(elbow[i], Q(bend, 0f, 0f));
            Turn(hand[i], Q(-8f * air, 0f, 0f));

            // Legs
            float stepUp = Mathf.Max(0f, -Mathf.Cos(d.stride) * s) * d.step * (1f - fly);
            Quaternion leg = Quaternion.Slerp(Q(-sw * 32f, 0f, s * 3f), Q(i == 1 ? -24f : 7f, 0f, s * 5f), air);
            leg = Quaternion.Slerp(leg, Q(5f, 0f, s * 2f), fly * fast);
            leg = Quaternion.Slerp(leg, i == 1 ? Q(-88f, 0f, 6f) : Q(-18f, 0f, -10f), d.slam);
            float kneeBend = Mathf.Lerp(6f + 48f * stepUp, i == 1 ? 46f : 20f, air);
            kneeBend = Mathf.Lerp(kneeBend, 5f, fly * fast);
            kneeBend = Mathf.Lerp(kneeBend, i == 1 ? 96f : 78f, d.slam);
            Turn(thigh[i], leg);
            Turn(knee[i], Q(kneeBend, 0f, 0f));
            Turn(foot[i], Q(Mathf.Lerp(0f, 34f, fly * (0.6f + 0.4f * fast)) * (1f - d.slam), 0f, 0f));
        }

        // Vanes: folded down the back, opened wide to hover, laid back at speed
        for (int i = 0; i < VaneCount; i++)
        {
            float s = i % 2 == 0 ? -1f : 1f;
            bool upper = i < 2;
            float flick = Mathf.Sin(time * (upper ? 5.2f : 6.3f) + i) * 3f * air;
            Quaternion folded = Q(-6f, 0f, -s * (upper ? 172f : 176f)), open = Q(-20f, 0f, -s * ((upper ? 52f : 112f) + flick)), swept = Q(-24f, 0f, -s * (upper ? 142f : 160f));
            Turn(vane[i], Quaternion.Slerp(folded, Quaternion.Slerp(open, swept, fast), d.spread));
        }
    }
}
