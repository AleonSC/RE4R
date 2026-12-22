using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What makes the held weapons look held and machined: chamfered edges with worn-bright corners on every box part,
/// metal / polymer / wood materials, and gloved hands with jacket sleeves (swept tubes, one mesh each).
/// </summary>
public static class RE4WeaponLook
{
    // ------------------------------------------------------------------ Materials

    static Texture2D wear;

    /// <summary>
    /// Mottled finish; the top strip is bare bright metal, which <see cref="Bevel"/> puts on the chamfers.
    /// </summary>
    static Texture2D Wear()
    {
        if (wear) return wear;
        const int s = 128;
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (float)s, v = y / (float)s;
                float c = 0.44f + 0.16f * RE4Streets.Fbm(u, v, 6, 4, 501) + 0.05f * (RE4Streets.Hash(x, y, 503) - 0.5f);
                if (RE4Streets.Hash(x / 9, y, 505) > 0.985f) c += 0.12f;                        // hairline scratches
                if (y >= 108) c = 0.62f + 0.38f * RE4Streets.Noise(u, 0f, 14, 507);
                px[y * s + x] = new Color(c, c, c, 1f);
            }
        wear = RE4Streets.Finish(px, s, s);
        return wear;
    }

    static Material Finish(Color c, float metallic, float gloss)
    {
        var m = Prims.Lit(new Color(c.r * 2f, c.g * 2f, c.b * 2f));   // the finish texture averages one half
        m.mainTexture = Wear();
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        RE4Streets.SetGloss(m, gloss);
        return m;
    }

    public static Material Metal(float r, float g, float b) => Finish(new Color(r, g, b), 0.55f, 0.62f);
    public static Material Polymer(float r, float g, float b) => Finish(new Color(r, g, b), 0f, 0.36f);
    public static Material Wood(float r, float g, float b)
    {
        var m = RE4Streets.Textured(RE4Surfaces.Planks(), new Color(r * 1.25f, g * 1.2f, b * 1.15f), 0.75f);
        m.mainTextureScale = new Vector2(1.5f, 0.17f);                // one board's worth of grain across a stock
        m.mainTextureOffset = new Vector2(0.1f, 0.18f);
        return m;
    }

    static Material glove, sleeve, night;
    static Material Glove => glove ? glove : glove = Finish(new Color(0.036f, 0.027f, 0.021f), 0f, 0.22f);
    static Material Sleeve
    {
        get
        {
            if (sleeve) return sleeve;
            sleeve = RE4Streets.Textured(RE4Surfaces.Burlap(), new Color(0.17f, 0.135f, 0.10f), 0.12f);
            sleeve.mainTextureScale = new Vector2(3f, 5f);
            return sleeve;
        }
    }

    /// <summary>Self-lit sight paint.</summary>
    public static Material NightSight
    {
        get
        {
            if (night) return night;
            night = Prims.Lit(new Color(0.5f, 1f, 0.6f));
            night.EnableKeyword("_EMISSION");
            night.SetColor("_EmissionColor", new Color(0.25f, 0.9f, 0.4f));
            return night;
        }
    }

    // ------------------------------------------------------------------ Parts

    public static Transform Box(Transform parent, float x, float y, float z, float w, float h, float d, Material m, float pitch = 0f, float yaw = 0f)
    {
        var go = Prims.Make(PrimitiveType.Cube, parent, new Vector3(x, y, z), new Vector3(w, h, d), m, false, Quaternion.Euler(pitch, yaw, 0f));
        Dress(go);
        return go.transform;
    }

    /// <summary>Cylinder along z, <paramref name="d"/> across and <paramref name="len"/> long.</summary>
    public static Transform Rod(Transform parent, float x, float y, float z, float d, float len, Material m)
    {
        var go = Prims.Make(PrimitiveType.Cylinder, parent, new Vector3(x, y, z), new Vector3(d, len * 0.5f, d), m, false, Quaternion.Euler(90f, 0f, 0f));
        Dress(go);
        return go.transform;
    }

    static Mesh cube;

    /// <summary>First-person part: no shadows, and a plain cube gets chamfered edges to suit its size.</summary>
    public static void Dress(GameObject part)
    {
        RE4Surfaces.NoShadows(part.GetComponent<Renderer>());
        var mf = part.GetComponent<MeshFilter>();
        if (!mf) return;
        if (!cube)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
        }
        if (mf.sharedMesh != cube) return;
        Vector3 s = part.transform.localScale;
        float min = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
        mf.sharedMesh = Bevel(s, Mathf.Min(min * 0.22f, 0.006f));
    }

    static readonly Dictionary<(Vector3, float), Mesh> bevels = new Dictionary<(Vector3, float), Mesh>();

    /// <summary>
    /// Unit cube with chamfers <paramref name="b"/> metres wide once it is scaled by <paramref name="size"/>.
    /// Faces show the lower part of the finish texture, chamfers its worn strip.
    /// </summary>
    static Mesh Bevel(Vector3 size, float b)
    {
        if (bevels.TryGetValue((size, b), out var cached) && cached) return cached;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tan = new List<Vector4>(); var tri = new List<int>();
        Vector3 h = size * 0.5f;

        // The corner (sx, sy, sz), pushed out to the face on `axis` and pulled in by the chamfer on the other two
        Vector3 C(int axis, Vector3 s)
        {
            var p = new Vector3(s.x * (h.x - b), s.y * (h.y - b), s.z * (h.z - b));
            p[axis] = s[axis] * h[axis];
            return p;
        }
        void Poly(Vector3 normal, bool edge, params Vector3[] p)
        {
            normal = normal.normalized;
            if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), normal) < 0f) System.Array.Reverse(p);
            int first = v.Count;
            // u along the longer side of the part
            int skip = Mathf.Abs(normal.x) > 0.9f ? 0 : Mathf.Abs(normal.y) > 0.9f ? 1 : 2;
            int a = (skip + 1) % 3, c = (skip + 2) % 3;
            if (size[c] > size[a]) (a, c) = (c, a);
            Vector3 du = Vector3.zero;
            du[a] = 1f;
            foreach (var q in p)
            {
                v.Add(new Vector3(q.x / size.x, q.y / size.y, q.z / size.z));
                n.Add(new Vector3(normal.x * size.x, normal.y * size.y, normal.z * size.z).normalized);   // undone by the scale
                uv.Add(edge ? new Vector2((q.x + q.y + q.z) / 0.25f, 0.92f) : new Vector2(q[a] / 0.25f + 0.37f, 0.4f + q[c] / 0.3f));
                tan.Add(new Vector4(du.x, du.y, du.z, 1f));
            }
            for (int i = 2; i < p.Length; i++) { tri.Add(first); tri.Add(first + i - 1); tri.Add(first + i); }
        }

        for (int axis = 0; axis < 3; axis++)
        {
            int a = (axis + 1) % 3, c = (axis + 2) % 3;
            Vector3 S(float sAxis, float sa, float sc) { var s = Vector3.zero; s[axis] = sAxis; s[a] = sa; s[c] = sc; return s; }
            for (int s = -1; s <= 1; s += 2)
            {
                var normal = Vector3.zero;
                normal[axis] = s;
                Poly(normal, false, C(axis, S(s, -1, -1)), C(axis, S(s, 1, -1)), C(axis, S(s, 1, 1)), C(axis, S(s, -1, 1)));
                for (int t = -1; t <= 1; t += 2)     // the four edges running along `axis`
                {
                    var en = Vector3.zero;
                    en[a] = s; en[c] = t;
                    Poly(en, true, C(a, S(-1, s, t)), C(a, S(1, s, t)), C(c, S(1, s, t)), C(c, S(-1, s, t)));
                }
            }
        }
        for (int k = 0; k < 8; k++)
        {
            var s = new Vector3((k & 1) * 2 - 1, (k >> 1 & 1) * 2 - 1, (k >> 2 & 1) * 2 - 1);
            Poly(s, true, C(0, s), C(1, s), C(2, s));
        }
        var mesh = new Mesh { name = "Bevel", vertices = v.ToArray(), normals = n.ToArray(), uv = uv.ToArray(), tangents = tan.ToArray(), triangles = tri.ToArray() };
        mesh.RecalculateBounds();
        return bevels[(size, b)] = mesh;
    }

    // ------------------------------------------------------------------ Hands

    /// <summary>A mesh made of round-ended tubes swept through points, each point with its own radius.</summary>
    class Limb
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Vector4> tan = new List<Vector4>();
        readonly List<int> tri = new List<int>();
        const int Sides = 12;
        public bool mirror;

        /// <summary>Points as (x, y, z, radius); the curve through them is smoothed.</summary>
        public Limb Tube(params Vector4[] key)
        {
            var path = new List<Vector4>();
            for (int i = 0; i < key.Length - 1; i++)
            {
                Vector4 p0 = key[Mathf.Max(0, i - 1)], p1 = key[i], p2 = key[i + 1], p3 = key[Mathf.Min(key.Length - 1, i + 2)];
                for (int k = 0; k < 4; k++)
                {
                    float t = k / 4f, t2 = t * t, t3 = t2 * t;
                    path.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                }
            }
            path.Add(key[key.Length - 1]);

            int first = v.Count, rings = 0;
            float along = 0f;
            Vector3 dir = Dir(path, 0), side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            for (int c = 2; c >= 0; c--) Ring(path[0], c, -1f);                    // rounded start
            for (int i = 1; i < path.Count - 1; i++)
            {
                dir = Dir(path, i);
                along += ((Vector3)path[i] - (Vector3)path[i - 1]).magnitude;
                Ring(path[i], 0, 1f);
            }
            dir = Dir(path, path.Count - 1);
            for (int c = 0; c <= 2; c++) Ring(path[path.Count - 1], c, 1f);        // rounded end
            for (int r = 0; r < rings - 1; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = first + r * (Sides + 1) + s, b = a + Sides + 1;
                    if (mirror) { tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
                    else { tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); }
                }
            return this;

            // cap: 0 = on the tube, 1 and 2 = closing the end like half a ball (end = -1 at the start, 1 at the far end)
            void Ring(Vector4 p, int cap, float end)
            {
                float lat = cap * 42f * Mathf.Deg2Rad;
                side = (side - dir * Vector3.Dot(side, dir)).normalized;
                Vector3 up = Vector3.Cross(dir, side);
                for (int s = 0; s <= Sides; s++)
                {
                    float a = s * 2f * Mathf.PI / Sides;
                    Vector3 o = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Vector3 nn = o * Mathf.Cos(lat) + dir * (end * Mathf.Sin(lat));
                    Vector3 q = (Vector3)p + nn * p.w;
                    Vector3 tg = up * Mathf.Cos(a) - side * Mathf.Sin(a);
                    if (mirror) { q.x = -q.x; nn.x = -nn.x; tg.x = -tg.x; }
                    v.Add(q);
                    n.Add(nn);
                    uv.Add(new Vector2(s / (float)Sides * 0.5f, 0.1f + Mathf.Repeat(along * 2.5f, 0.6f)));
                    tan.Add(new Vector4(tg.x, tg.y, tg.z, 1f));
                }
                rings++;
            }
        }

        static Vector3 Dir(List<Vector4> p, int i) =>
            ((Vector3)(p[Mathf.Min(p.Count - 1, i + 1)] - p[Mathf.Max(0, i - 1)])).normalized;

        public void Build(Transform parent, Vector3 pos, Quaternion rot, Material m, string name)
        {
            var mesh = new Mesh { name = name, vertices = v.ToArray(), normals = n.ToArray(), uv = uv.ToArray(), tangents = tan.ToArray(), triangles = tri.ToArray() };
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            RE4Surfaces.NoShadows(r);
        }
    }

    static Vector4 K(float x, float y, float z, float r) => new Vector4(x, y, z, r);

    /// <summary>
    /// Hand closed round an upright grip at <paramref name="pos"/> (its middle; y runs up the grip, z is where the weapon
    /// points), with a jacket sleeve running back to the elbow. <paramref name="half"/>: half the grip's width and depth.
    /// <paramref name="left"/> mirrors it, <paramref name="trigger"/> stretches the index finger out to the trigger.
    /// <paramref name="elbow"/> is where the forearm ends, in the parent's space.
    /// </summary>
    public static void Hand(Transform parent, Vector3 pos, Quaternion rot, Vector2 half, bool left, bool trigger, Vector3 elbow)
    {
        float w = half.x, d = half.y;
        var hand = new Limb { mirror = left };
        for (int k = trigger ? 1 : 0; k < 4; k++)
        {
            float y = 0.049f - k * 0.0215f, r = k == 3 ? 0.0085f : 0.0102f;
            hand.Tube(K(w + 0.012f, y, -d - 0.004f, r * 1.15f), K(w + 0.013f, y, d * 0.4f, r * 1.05f), K(w + 0.003f, y - 0.001f, d + 0.010f, r),
                      K(-w - 0.001f, y - 0.002f, d + 0.009f, r), K(-w - 0.010f, y - 0.002f, d * 0.15f, r * 0.92f));
        }
        if (trigger)
            hand.Tube(K(w + 0.012f, 0.045f, -d - 0.002f, 0.0118f), K(w + 0.012f, 0.050f, d * 0.6f, 0.0105f), K(w + 0.004f, 0.049f, d + 0.022f, 0.0095f),
                      K(0.001f, 0.045f, d + 0.036f, 0.0082f));
        // Thumb over the back and along the other side
        hand.Tube(K(w * 0.7f, 0.030f, -d - 0.020f, 0.0155f), K(-w * 0.8f, 0.050f, -d - 0.008f, 0.0125f), K(-w - 0.009f, 0.056f, d * 0.1f, 0.0108f),
                  K(-w - 0.009f, 0.055f, d + 0.004f, 0.0092f));
        // Palm: heel behind the grip, back of the hand outside it
        hand.Tube(K(w * 0.55f, 0.040f, -d - 0.012f, 0.0165f), K(w * 0.6f, 0.0f, -d - 0.013f, 0.0205f), K(w * 0.5f, -0.034f, -d - 0.012f, 0.0155f));
        hand.Tube(K(w + 0.010f, 0.044f, -d * 0.75f, 0.0135f), K(w + 0.013f, 0.0f, -d * 0.75f, 0.0165f), K(w + 0.008f, -0.028f, -d * 0.75f, 0.0125f));

        Vector3 e = Quaternion.Inverse(rot) * (elbow - pos);
        if (left) e.x = -e.x;
        var wrist = new Vector3(w * 0.8f + 0.004f, -0.008f, -d - 0.030f);
        Vector3 along = (e - wrist).normalized;
        Vector4 At(float dist, float r) { Vector3 q = wrist + along * dist; return K(q.x, q.y, q.z, r); }
        hand.Tube(K(w * 0.7f, 0.0f, -d - 0.010f, 0.023f), K(wrist.x, wrist.y, wrist.z, 0.0255f), At(0.035f, 0.0265f), At(0.075f, 0.030f));
        hand.Build(parent, pos, rot, Glove, left ? "LeftHand" : "RightHand");

        var arm = new Limb { mirror = left };
        float len = (e - wrist).magnitude;
        arm.Tube(At(0.052f, 0.0375f), At(0.062f, 0.0385f), At(0.074f, 0.0365f));   // cuff
        arm.Tube(At(0.066f, 0.0355f), At(len * 0.35f, 0.041f), At(len * 0.45f, 0.0445f), At(len * 0.55f, 0.044f), At(len, 0.056f));
        arm.Build(parent, pos, rot, Sleeve, left ? "LeftSleeve" : "RightSleeve");
    }

    /// <summary>The kicking leg: jeans to the shin, laced boot. Runs along +z from the hip.</summary>
    public static void Leg(Transform parent, Material pants, Material boot)
    {
        new Limb().Tube(K(0f, -0.02f, 0f, 0.105f), K(0f, 0f, 0.30f, 0.088f), K(0f, 0.012f, 0.38f, 0.080f), K(0f, 0f, 0.52f, 0.074f), K(0f, 0f, 0.62f, 0.064f))
                  .Build(parent, Vector3.zero, Quaternion.identity, pants, "Leg");
        new Limb().Tube(K(0f, 0f, 0.56f, 0.070f), K(0f, 0f, 0.66f, 0.060f), K(0f, 0.005f, 0.755f, 0.062f))
                  .Tube(K(0f, -0.045f, 0.765f, 0.052f), K(0f, 0.03f, 0.765f, 0.054f), K(0f, 0.13f, 0.785f, 0.046f), K(0f, 0.19f, 0.79f, 0.036f))
                  .Build(parent, Vector3.zero, Quaternion.identity, boot, "Boot");
        Box(parent, 0f, 0.055f, 0.822f, 0.10f, 0.30f, 0.026f, boot);
    }
}
