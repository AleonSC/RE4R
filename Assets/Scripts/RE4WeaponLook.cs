using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What makes the held weapons look held and machined: chamfered edges with worn-bright corners on every box part,
/// metal / polymer / wood materials. The hands on them are <see cref="RE4Grip"/>s.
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
}
