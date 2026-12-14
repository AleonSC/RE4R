using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Material slots used by the zombie meshes.</summary>
public enum ZM { Skin, Flesh, Cavity, Socket, Bone, Tooth, RotTooth, Eye, Iris, Blood, Hair, Shirt, Denim, Leather, Sole, Metal, Nail, Count }

/// <summary>Bones of one built zombie, driven by ZombieEnemy.</summary>
public class ZombieRig
{
    public Transform hips, spine, neck, head, jaw;
    public Transform shA, elA, handA, shB, elB, handB;     // A = right arm (+x), B = left arm
    public Transform hipA, kneeA, ankleA, hipB, kneeB, ankleB;
    public readonly List<Transform> fingers = new List<Transform>();
    public readonly List<float> fingerBase = new List<float>();   // curl (degrees about X)
    public readonly List<float> fingerZ = new List<float>();      // splay (degrees about Z)
    public readonly List<Transform> eyes = new List<Transform>();
    public readonly List<Collider> hitboxes = new List<Collider>();
    /// <summary>The whole body as one skinned mesh (one renderer instead of ~50).</summary>
    public SkinnedMeshRenderer skin;
}

/// <summary>
/// Builds the "Shambler" zombie entirely in code: procedural meshes (lathed limbs, sculpted head,
/// hair strands, teeth, torn clothes with real holes), painted skin/cloth textures with normal maps.
/// Meshes and materials are generated once and shared by every zombie.
/// </summary>
public static class ZombieBuilder
{
    // ---------------------------------------------------------------- noise
    static float Hash(int x, int y, int z)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + z * 1274126177;
            h = (h ^ (int)((uint)h >> 13)) * 1274126177;
            return (uint)(h ^ (int)((uint)h >> 16)) / 4294967295f;
        }
    }
    static float Sm(float t) => t * t * (3f - 2f * t);
    public static float Noise(float x, float y, float z)
    {
        int X = Mathf.FloorToInt(x), Y = Mathf.FloorToInt(y), Z = Mathf.FloorToInt(z);
        float fx = Sm(x - X), fy = Sm(y - Y), fz = Sm(z - Z);
        float L(float a, float b, float t) => a + (b - a) * t;
        return L(L(L(Hash(X, Y, Z), Hash(X + 1, Y, Z), fx), L(Hash(X, Y + 1, Z), Hash(X + 1, Y + 1, Z), fx), fy),
                 L(L(Hash(X, Y, Z + 1), Hash(X + 1, Y, Z + 1), fx), L(Hash(X, Y + 1, Z + 1), Hash(X + 1, Y + 1, Z + 1), fx), fy), fz);
    }
    public static float Fbm(Vector3 p)
    {
        float s = 0f, a = 0.5f, f = 1f;
        for (int i = 0; i < 4; i++) { s += a * Noise(p.x * f, p.y * f, p.z * f); f *= 2.03f; a *= 0.5f; }
        return s / 0.9375f;
    }

    // ---------------------------------------------------------------- texture painting
    class Paint
    {
        public readonly int W, H;
        public readonly Color[] P;
        readonly System.Random rng;
        public Paint(int w, int h, Color fill, int seed)
        {
            W = w; H = h; P = new Color[w * h]; rng = new System.Random(seed);
            for (int i = 0; i < P.Length; i++) P[i] = fill;
        }
        public float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        void Mix(int x, int y, Color c, float a)
        {
            x = ((x % W) + W) % W; y = ((y % H) + H) % H;
            int i = y * W + x;
            P[i] = Color.Lerp(P[i], c, a);
        }
        public void Blob(float cx, float cy, float rad, Color c, float a)
        {
            int r0 = Mathf.CeilToInt(rad), ix = (int)cx, iy = (int)cy;
            for (int dy = -r0; dy <= r0; dy++)
                for (int dx = -r0; dx <= r0; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / rad;
                    if (d < 1f) Mix(ix + dx, iy + dy, c, a * (1f - d));
                }
        }
        public void Dot(float cx, float cy, float rad, Color c, float a)
        {
            int r0 = Mathf.CeilToInt(rad + 1f), ix = Mathf.RoundToInt(cx), iy = Mathf.RoundToInt(cy);
            for (int dy = -r0; dy <= r0; dy++)
                for (int dx = -r0; dx <= r0; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float k = Mathf.Clamp01(rad + 0.5f - d);
                    if (k > 0f) Mix(ix + dx, iy + dy, c, a * k);
                }
        }
        public void Stroke(float x0, float y0, float x1, float y1, float w, Color c, float a)
        {
            float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            int n = Mathf.Max(1, (int)(len / Mathf.Max(0.75f, w * 0.5f)));
            for (int i = 0; i <= n; i++) Dot(Mathf.Lerp(x0, x1, i / (float)n), Mathf.Lerp(y0, y1, i / (float)n), w * 0.5f, c, a);
        }
        public void Vein(float x, float y, int len, float w, Color c, float a)
        {
            float ang = R(0f, 6.283f);
            for (int i = 0; i < len; i++)
            {
                ang += R(-0.5f, 0.5f);
                float nx = x + Mathf.Cos(ang) * 3f, ny = y + Mathf.Sin(ang) * 3f;
                Stroke(x, y, nx, ny, w * (1f - i / (float)len) + 0.4f, c, a);
                x = nx; y = ny;
                if (R(0f, 1f) < 0.06f) Vein(x, y, (int)(len * 0.4f), w * 0.6f, c, a);
            }
        }
        public void Grain(float amt)
        {
            for (int i = 0; i < P.Length; i++)
            {
                float n = (R(0f, 1f) - 0.5f) * amt;
                P[i] = new Color(P[i].r + n, P[i].g + n, P[i].b + n, 1f);
            }
        }
        public Texture2D Tex()
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels(P);
            t.Apply(true, true);
            return t;
        }
        /// <summary>Treats the painted grey values as a height map and converts them to a tangent-space normal map.</summary>
        public Texture2D NormalMap(float strength)
        {
            var o = new Color[P.Length];
            float Hh(int x, int y) { x = ((x % W) + W) % W; y = ((y % H) + H) % H; return P[y * W + x].grayscale; }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (Hh(x + 1, y) - Hh(x - 1, y)) * strength;
                    float dy = (Hh(x, y + 1) - Hh(x, y - 1)) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    o[y * W + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels(o);
            t.Apply(true, true);
            return t;
        }
    }

    static Color C(int hex, float a = 1f) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, a);

    static void PaintSkin(Paint p, bool color)
    {
        int W = p.W, H = p.H;
        Color[] pal = color
            ? new[] { C(0x5c4a60), C(0xa09e6c), C(0x46583c), C(0x785a50), C(0x323a30) }
            : new[] { C(0x000000), C(0xffffff) };
        float[] pa = color ? new[] { 0.22f, 0.2f, 0.25f, 0.18f, 0.25f } : new[] { 0.12f, 0.1f };
        for (int i = 0; i < 260; i++) p.Blob(p.R(0, W), p.R(0, H), p.R(5, 45), pal[i % pal.Length], pa[i % pa.Length]);
        for (int i = 0; i < 40; i++) p.Vein(p.R(0, W), p.R(0, H), (int)p.R(14, 46), p.R(0.8f, 1.8f), color ? C(0x3a2e5c) : Color.white, color ? 0.4f : 0.45f);
        for (int i = 0; i < 26; i++)
        {
            float x = p.R(0, W), y = p.R(0, H), r = p.R(2, 11);
            p.Blob(x, y, r * 2.2f, color ? C(0x968c3c) : Color.black, color ? 0.35f : 0.2f);
            p.Blob(x, y, r, color ? C(0x6e120e) : Color.black, 0.85f);
        }
        p.Grain(color ? 0.03f : 0.05f);
    }

    // ---------------------------------------------------------------- materials
    static Material[] baseMats;
    static readonly Dictionary<int, Material[]> variantMats = new Dictionary<int, Material[]>();
    static readonly Color[] shirtTints = { Color.white, new Color(0.75f, 0.95f, 0.75f), new Color(1f, 0.78f, 0.72f), new Color(0.85f, 0.82f, 1f) };

    public static Material SkinMaterial { get { EnsureMaterials(); return baseMats[(int)ZM.Skin]; } }
    public static Material BloodMaterial { get { EnsureMaterials(); return baseMats[(int)ZM.Blood]; } }

    static void SetF(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }

    static Material Mat(Color c, float smooth, float metal = 0f, Texture2D tex = null, Texture2D nrm = null, float tile = 1f, Color? emis = null)
    {
        var m = Prims.Lit(c);
        if (tex) { m.mainTexture = tex; m.mainTextureScale = new Vector2(tile, tile); }
        if (nrm)
        {
            m.SetTexture("_BumpMap", nrm);
            m.EnableKeyword("_NORMALMAP");
            SetF(m, "_BumpScale", 1f);
        }
        SetF(m, "_Smoothness", smooth);
        SetF(m, "_Glossiness", smooth);
        SetF(m, "_Metallic", metal);
        if (emis.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emis.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        return m;
    }

    static void EnsureMaterials()
    {
        if (baseMats != null) return;

        var skinC = new Paint(512, 512, C(0x76826e), 99); PaintSkin(skinC, true);
        var skinH = new Paint(512, 512, C(0x808080), 99); PaintSkin(skinH, false);

        var fleshC = new Paint(256, 256, C(0x5a0d0a), 5);
        var fleshH = new Paint(256, 256, C(0x808080), 5);
        foreach (var (p, col) in new[] { (fleshC, true), (fleshH, false) })
        {
            Color[] cs = col ? new[] { C(0x8a1d16), C(0x3a0504), C(0xb8443a), C(0x6e2a1a) } : new[] { Color.white, Color.black, Color.white, Color.gray };
            for (int i = 0; i < 120; i++)
            {
                float x = p.R(0, 256), y = p.R(0, 256);
                p.Stroke(x, y, x + p.R(-40, 40), y + p.R(-40, 40), p.R(1, 5), cs[i % 4], 0.6f);
            }
            p.Grain(0.08f);
        }

        var shirt = new Paint(512, 512, C(0x5b6c78), 7);
        for (int x = 0; x < 512; x += 48)
        {
            for (int k = 0; k < 17; k++) { shirt.Stroke(x + k, 0, x + k, 512, 1, C(0x1c242e), 0.55f); shirt.Stroke(0, x + k, 512, x + k, 1, C(0x1c242e), 0.4f); }
            for (int k = 0; k < 3; k++) { shirt.Stroke(x + 30 + k, 0, x + 30 + k, 512, 1, C(0x7a2828), 0.5f); shirt.Stroke(0, x + 30 + k, 512, x + 30 + k, 1, C(0x7a2828), 0.5f); }
        }
        for (int i = 0; i < 140; i++) shirt.Blob(shirt.R(0, 512), shirt.R(0, 512), shirt.R(10, 60), i % 3 != 0 ? C(0x46371f) : C(0x8c8264), i % 3 != 0 ? 0.18f : 0.12f);
        for (int i = 0; i < 22; i++)
        {   // blood running down from the collar (v = 0 is the top of the shirt)
            float x = shirt.R(0, 512), l = shirt.R(60, 280);
            shirt.Stroke(x, 0, x + shirt.R(-15, 15), l, shirt.R(2, 10), C(0x460604), 0.75f);
            shirt.Blob(x, l, shirt.R(5, 12), C(0x3c0403), 0.8f);
        }
        shirt.Blob(128, 266, 130, C(0x3a0604), 0.9f);   // around the rib wound
        shirt.Blob(384, 100, 90, C(0x3a0604), 0.6f);
        shirt.Grain(0.05f);

        var denim = new Paint(256, 256, C(0x2b3342), 3);
        for (int i = -256; i < 256; i += 2) denim.Stroke(i, 0, i + 256, 256, 0.8f, C(0x788caa), 0.12f);
        for (int i = 0; i < 60; i++) denim.Blob(denim.R(0, 256), denim.R(0, 256), denim.R(5, 35), i % 2 == 0 ? C(0x5a462d) : C(0x96a0aa), i % 2 == 0 ? 0.22f : 0.1f);
        for (int y = 0; y < 30; y++) denim.Stroke(0, y, 256, y, 1, C(0x463723), 0.5f * (1f - y / 30f) + 0.1f);
        for (int i = 0; i < 12; i++) denim.Blob(denim.R(0, 256), denim.R(0, 256), denim.R(4, 15), C(0x3c0604), 0.7f);
        denim.Grain(0.06f);

        var leather = new Paint(128, 128, C(0x2a1d14), 9);
        for (int i = 0; i < 50; i++) leather.Blob(leather.R(0, 128), leather.R(0, 128), leather.R(3, 20), i % 2 == 0 ? C(0x503c28) : C(0x0a0805), 0.35f);
        leather.Grain(0.08f);

        var m = new Material[(int)ZM.Count];
        m[(int)ZM.Skin] = Mat(Color.white, 0.42f, 0f, skinC.Tex(), skinH.NormalMap(6f), 1.5f);
        m[(int)ZM.Flesh] = Mat(Color.white, 0.75f, 0f, fleshC.Tex(), fleshH.NormalMap(4f));
        m[(int)ZM.Cavity] = Mat(C(0x150202), 0.35f);
        m[(int)ZM.Socket] = Mat(C(0x0d0506), 0.3f);
        m[(int)ZM.Bone] = Mat(C(0xb3a07a), 0.45f);
        m[(int)ZM.Tooth] = Mat(C(0xc9b987), 0.6f);
        m[(int)ZM.RotTooth] = Mat(C(0x3b2f1c), 0.4f);
        m[(int)ZM.Eye] = Mat(C(0xb4b8a4), 0.92f, 0f, null, null, 1f, C(0x1e2014));
        m[(int)ZM.Iris] = Mat(C(0x6f7a6a), 0.95f, 0f, null, null, 1f, C(0x101408));
        m[(int)ZM.Blood] = Mat(C(0x3d0404), 0.88f, 0.15f);
        m[(int)ZM.Hair] = Mat(C(0x1c1510), 0.6f);
        m[(int)ZM.Shirt] = Mat(Color.white, 0.08f, 0f, shirt.Tex());
        m[(int)ZM.Denim] = Mat(Color.white, 0.05f, 0f, denim.Tex());
        m[(int)ZM.Leather] = Mat(Color.white, 0.45f, 0f, leather.Tex());
        m[(int)ZM.Sole] = Mat(C(0x151311), 0.1f);
        m[(int)ZM.Metal] = Mat(C(0x8a7f68), 0.65f, 0.85f);
        m[(int)ZM.Nail] = Mat(C(0x5c5236), 0.6f);
        baseMats = m;
    }

    static Material[] MatsFor(int variant)
    {
        EnsureMaterials();
        variant = Mathf.Abs(variant) % shirtTints.Length;
        if (variantMats.TryGetValue(variant, out var v)) return v;
        v = (Material[])baseMats.Clone();
        if (variant != 0)
        {
            v[(int)ZM.Shirt] = new Material(baseMats[(int)ZM.Shirt]) { color = shirtTints[variant] };
            v[(int)ZM.Denim] = new Material(baseMats[(int)ZM.Denim]) { color = Color.Lerp(Color.white, shirtTints[(variant + 1) % shirtTints.Length], 0.5f) };
        }
        variantMats[variant] = v;
        return v;
    }

    // ---------------------------------------------------------------- mesh building
    class MB
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector2> U = new List<Vector2>();
        public readonly List<int>[] T = new List<int>[(int)ZM.Count];
        public MB() { for (int i = 0; i < T.Length; i++) T[i] = new List<int>(); }

        /// <summary>Adds a triangle facing along 'outward' whatever the vertex order (front face = Cross(b-a, c-a)).</summary>
        public void Tri(ZM m, int a, int b, int c, Vector3 outward)
        {
            var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (Vector3.Dot(n, outward) < 0f) { int t = b; b = c; c = t; }
            var l = T[(int)m]; l.Add(a); l.Add(b); l.Add(c);
        }

        /// <summary>Adds a quad grid. skip(i, j) removes cells, two adds a back side with its own vertices.</summary>
        public void Grid(ZM m, Vector3[,] P, Vector2[,] UV, Vector3[,] O, Func<int, int, bool> skip = null, bool two = false)
        {
            int ni = P.GetLength(0), nj = P.GetLength(1);
            for (int side = 0; side < (two ? 2 : 1); side++)
            {
                int b0 = V.Count;
                for (int i = 0; i < ni; i++) for (int j = 0; j < nj; j++) { V.Add(P[i, j]); U.Add(UV[i, j]); }
                float sign = side == 0 ? 1f : -1f;
                for (int i = 0; i < ni - 1; i++)
                    for (int j = 0; j < nj - 1; j++)
                    {
                        if (skip != null && skip(i, j)) continue;
                        int a = b0 + i * nj + j, b = a + nj, c = b + 1, d = a + 1;
                        var o = (O[i, j] + O[i + 1, j + 1] + O[i + 1, j] + O[i, j + 1]) * sign;
                        Tri(m, a, b, c, o);
                        Tri(m, a, c, d, o);
                    }
            }
        }

        public (Mesh, ZM[]) Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(V);
            mesh.SetUVs(0, U);
            var used = new List<ZM>();
            for (int i = 0; i < T.Length; i++) if (T[i].Count > 0) used.Add((ZM)i);
            mesh.subMeshCount = used.Count;
            for (int s = 0; s < used.Count; s++) mesh.SetTriangles(T[(int)used[s]], s);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return (mesh, used.ToArray());
        }
    }

    static Matrix4x4 TRS(Vector3 p, Vector3 eulerDeg, Vector3 s) => Matrix4x4.TRS(p, Quaternion.Euler(eulerDeg), s);
    static Matrix4x4 TRS(Vector3 p, Vector3 s) => Matrix4x4.TRS(p, Quaternion.identity, s);
    static Matrix4x4 At(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
    static readonly Matrix4x4 I = Matrix4x4.identity;

    static float Disp(Vector3 p, float amp, float freq, float off) =>
        amp <= 0f ? 0f : amp * (Fbm(p * freq + new Vector3(off, off * 0.7f, off * 1.3f)) - 0.5f) * 2f;

    /// <summary>Surface of revolution around local Y. prof.x = radius, prof.y = height.</summary>
    static void Lathe(MB mb, ZM m, Vector2[] prof, int seg, Matrix4x4 M, float amp = 0f, float freq = 1f, float off = 0f,
                      Func<float, float, bool> skip = null, bool two = false, float uvU = 1f, float uvV = 1f)
    {
        int ni = prof.Length, nj = seg + 1;
        float maxR = 0f; foreach (var q in prof) maxR = Mathf.Max(maxR, q.x);
        var P = new Vector3[ni, nj]; var UV = new Vector2[ni, nj]; var O = new Vector3[ni, nj];
        for (int i = 0; i < ni; i++)
            for (int j = 0; j < nj; j++)
            {
                float phi = (j % seg) / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(phi), 0f, Mathf.Cos(phi));
                var p = M.MultiplyPoint3x4(dir * prof[i].x + Vector3.up * prof[i].y);
                var o = M.MultiplyVector(dir).normalized;
                p += o * Disp(p, amp, freq, off) * Mathf.Clamp01(prof[i].x / (0.5f * maxR + 1e-5f));
                P[i, j] = p; O[i, j] = o;
                UV[i, j] = new Vector2(j / (float)seg * uvU, i / (float)(ni - 1) * uvV);
            }
        Func<int, int, bool> sk = null;
        if (skip != null) sk = (i, j) => skip((j + 0.5f) / seg, (i + 0.5f) / (ni - 1));
        mb.Grid(m, P, UV, O, sk, two);
    }

    /// <summary>UV sphere (or a band of it) with an optional deform of the unit direction.</summary>
    static void Sphere(MB mb, ZM m, int ws, int hs, Matrix4x4 M, Func<Vector3, Vector3> deform = null, float amp = 0f, float freq = 1f, float off = 0f,
                       float th0 = 0f, float thLen = Mathf.PI, float uvU = 1f, float uvV = 1f)
    {
        var P = new Vector3[hs + 1, ws + 1]; var UV = new Vector2[hs + 1, ws + 1]; var O = new Vector3[hs + 1, ws + 1];
        for (int i = 0; i <= hs; i++)
            for (int j = 0; j <= ws; j++)
            {
                float th = th0 + thLen * i / hs, ph = (j % ws) / (float)ws * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Cos(ph));
                var p = M.MultiplyPoint3x4(deform != null ? deform(n) : n);
                var o = M.MultiplyVector(n).normalized;
                p += o * Disp(p, amp, freq, off);
                P[i, j] = p; O[i, j] = o;
                UV[i, j] = new Vector2(j / (float)ws * uvU, 1f - i / (float)hs * uvV);
            }
        mb.Grid(m, P, UV, O);
    }

    /// <summary>Torus with its ring in the local XZ plane; t0/arc in radians, t = 0 points along +X.</summary>
    static void Torus(MB mb, ZM m, float R, float r, float t0, float arc, int ts, int rs, Matrix4x4 M)
    {
        var P = new Vector3[ts + 1, rs + 1]; var UV = new Vector2[ts + 1, rs + 1]; var O = new Vector3[ts + 1, rs + 1];
        for (int i = 0; i <= ts; i++)
            for (int j = 0; j <= rs; j++)
            {
                float t = t0 + arc * i / ts, s = j / (float)rs * Mathf.PI * 2f;
                var cdir = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));
                var dir = cdir * Mathf.Cos(s) + Vector3.up * Mathf.Sin(s);
                P[i, j] = M.MultiplyPoint3x4(cdir * R + dir * r);
                O[i, j] = M.MultiplyVector(dir);
                UV[i, j] = new Vector2(i / (float)ts, j / (float)rs);
            }
        mb.Grid(m, P, UV, O);
    }

    static void Box(MB mb, ZM m, Matrix4x4 M)
    {
        Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var f in n)
        {
            Vector3 a = new Vector3(f.y, f.z, f.x), b = Vector3.Cross(f, a);
            int b0 = mb.V.Count;
            for (int k = 0; k < 4; k++)
            {
                float u = (k == 1 || k == 2) ? 0.5f : -0.5f, v = k >= 2 ? 0.5f : -0.5f;
                mb.V.Add(M.MultiplyPoint3x4(f * 0.5f + a * u + b * v));
                mb.U.Add(new Vector2(u + 0.5f, v + 0.5f));
            }
            var o = M.MultiplyVector(f);
            mb.Tri(m, b0, b0 + 1, b0 + 2, o);
            mb.Tri(m, b0, b0 + 2, b0 + 3, o);
        }
    }

    /// <summary>Thin tube along a Catmull-Rom curve through ctrl.</summary>
    static void Tube(MB mb, ZM m, Vector3[] ctrl, int samples, float r0, float r1, int sides, Matrix4x4 M)
    {
        var pts = new Vector3[samples + 1];
        for (int i = 0; i <= samples; i++)
        {
            float t = i / (float)samples * (ctrl.Length - 1);
            int k = Mathf.Min((int)t, ctrl.Length - 2); float u = t - k;
            Vector3 p0 = ctrl[Mathf.Max(k - 1, 0)], p1 = ctrl[k], p2 = ctrl[k + 1], p3 = ctrl[Mathf.Min(k + 2, ctrl.Length - 1)];
            pts[i] = M.MultiplyPoint3x4(0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u));
        }
        var P = new Vector3[samples + 1, sides + 1]; var UV = new Vector2[samples + 1, sides + 1]; var O = new Vector3[samples + 1, sides + 1];
        Vector3 prevN = Vector3.zero;
        for (int i = 0; i <= samples; i++)
        {
            var tan = (pts[Mathf.Min(i + 1, samples)] - pts[Mathf.Max(i - 1, 0)]).normalized;
            var nrm = i == 0 ? Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized
                             : Vector3.Cross(Vector3.Cross(tan, prevN), tan).normalized;
            prevN = nrm;
            var bin = Vector3.Cross(tan, nrm);
            float r = Mathf.Lerp(r0, r1, i / (float)samples);
            for (int j = 0; j <= sides; j++)
            {
                float a = j / (float)sides * Mathf.PI * 2f;
                var d = nrm * Mathf.Cos(a) + bin * Mathf.Sin(a);
                P[i, j] = pts[i] + d * r; O[i, j] = d;
                UV[i, j] = new Vector2(j / (float)sides, i / (float)samples);
            }
        }
        mb.Grid(m, P, UV, O);
    }

    /// <summary>Profile of a rounded limb hanging from y = 0 down to y = -len.</summary>
    static Vector2[] LimbProfile(float len, float r0, float r1, float bulge = 0f, float cap = 0.14f, int n = 22)
    {
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float e = Mathf.Max(0f, Mathf.Abs(t - 0.5f) * 2f - (1f - cap)) / cap;
            float f = Mathf.Sqrt(Mathf.Max(0f, 1f - e * e));
            pts[i] = new Vector2(Mathf.Max(0.0005f, Mathf.Lerp(r0, r1, t) * (1f + bulge * Mathf.Sin(Mathf.PI * t)) * f), -len * t);
        }
        return pts;
    }
    static Vector2[] TubeProfile(float len, float r0, float r1, int n = 12)
    {
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++) { float t = i / (float)n; pts[i] = new Vector2(Mathf.Lerp(r0, r1, t), -len * t); }
        return pts;
    }
    /// <summary>Ragged lower hem: true where the cloth is missing. v runs 0 (top) to 1 (bottom) for tube profiles.</summary>
    static Func<float, float, bool> RaggedHem(float depth, float seed) =>
        (u, v) => v > 1f - depth * (0.25f + Noise(u * 22f + seed, seed, 0f) * 1.1f);

    // ---------------------------------------------------------------- body shape
    static readonly float[,] torsoProf = { { 0f, .135f }, { .08f, .138f }, { .18f, .148f }, { .3f, .172f }, { .42f, .19f }, { .5f, .186f }, { .55f, .165f }, { .58f, .115f }, { .61f, .05f } };
    static float TorsoR(float y)
    {
        for (int i = 1; i < torsoProf.GetLength(0); i++)
            if (y <= torsoProf[i, 0])
            {
                float t = Sm((y - torsoProf[i - 1, 0]) / (torsoProf[i, 0] - torsoProf[i - 1, 0]));
                return Mathf.Lerp(torsoProf[i - 1, 1], torsoProf[i, 1], t);
            }
        return 0.05f;
    }

    static readonly Vector3 eyeDirA = new Vector3(0.36f, 0.11f, 0.92f).normalized, eyeDirB = new Vector3(-0.36f, 0.12f, 0.92f).normalized;
    static float Gs(Vector3 n, Vector3 c, float w) => Mathf.Exp(-(1f - Vector3.Dot(n, c.normalized)) / w);

    /// <summary>Sculpted head: unit direction to surface point (sunken eyes, brow, hollow cheeks, flat jawline).</summary>
    static Vector3 HeadP(Vector3 n)
    {
        float r = 1f;
        r -= 0.16f * Gs(n, eyeDirA, 0.022f) + 0.16f * Gs(n, eyeDirB, 0.02f);
        r += 0.05f * Mathf.Exp(-((n.y - 0.33f) * (n.y - 0.33f)) / 0.006f) * Mathf.Max(0f, n.z - 0.55f) * 2f;
        for (int s = -1; s <= 1; s += 2)
        {
            r -= 0.07f * Gs(n, new Vector3(s * 0.62f, -0.32f, 0.72f), 0.03f);
            r -= 0.045f * Gs(n, new Vector3(s * 0.82f, 0.3f, 0.48f), 0.03f);
            r += 0.04f * Gs(n, new Vector3(s * 0.6f, -0.05f, 0.78f), 0.02f);
        }
        r += 0.07f * Mathf.Exp(-(n.x * n.x) / 0.004f - ((n.y - 0.02f) * (n.y - 0.02f)) / 0.03f) * Mathf.Max(0f, n.z);
        r += 0.05f * (Fbm(new Vector3(n.x * 4f + 9f, n.y * 4f, n.z * 4f)) - 0.5f);
        var p = n * (0.105f * r);
        p.x *= 0.92f; p.y *= 1.12f; p.z *= 1.04f;
        if (p.y < 0f && p.z > 0f) p.x *= 1f - 0.22f * Mathf.Min(1f, -p.y / 0.06f) * n.z;
        if (p.y < -0.048f) p.y = -0.048f + (p.y + 0.048f) * 0.28f;
        return p;
    }

    // ---------------------------------------------------------------- part meshes (cached)
    static readonly Dictionary<string, (Mesh, ZM[])> cache = new Dictionary<string, (Mesh, ZM[])>();
    static (Mesh, ZM[]) Cached(string key, Action<MB> build)
    {
        if (cache.TryGetValue(key, out var v)) return v;
        var mb = new MB();
        build(mb);
        v = mb.Build("Zombie_" + key);
        cache[key] = v;
        return v;
    }

    static void HipsMesh(MB mb)
    {
        Sphere(mb, ZM.Denim, 40, 24, TRS(new Vector3(0f, -0.02f, 0f), new Vector3(0.155f, 0.112f, 0.112f)), null, 0.006f, 9f, 0f, 0f, Mathf.PI, 3f, 2f);
        Torus(mb, ZM.Leather, 0.15f, 0.013f, 0f, Mathf.PI * 2f, 48, 8, TRS(new Vector3(0f, 0.045f, 0f), new Vector3(1f, 1f, 0.74f)));
        Box(mb, ZM.Metal, TRS(new Vector3(0f, 0.045f, 0.112f), new Vector3(0.045f, 0.035f, 0.01f)));
    }

    static void TorsoMesh(MB mb)
    {
        // skin: emaciated torso with rib ripples
        var prof = new List<Vector2> { new Vector2(0.0005f, 0f) };
        for (int i = 0; i <= 40; i++)
        {
            float y = 0.61f * i / 40f, r = TorsoR(y);
            if (y > 0.18f && y < 0.44f) r += Mathf.Sin(y * 95f) * 0.0035f;
            prof.Add(new Vector2(r, y));
        }
        prof.Add(new Vector2(0.0005f, 0.615f));
        Lathe(mb, ZM.Skin, prof.ToArray(), 48, TRS(Vector3.zero, new Vector3(1f, 1f, 0.62f)), 0.007f, 7f, 0f, null, false, 3f, 2f);

        // torn shirt: holes are cut out of the mesh, both sides rendered
        var sp = new Vector2[31];
        for (int i = 0; i <= 30; i++) { float y = 0.55f - 0.52f * i / 30f; sp[i] = new Vector2(TorsoR(y) * 1.07f + 0.008f, y); }
        Func<float, float, bool> holes = (u, v) =>
        {
            float jag(float a, float b) => 0.7f + 0.45f * Noise(a * 40f, b * 25f, 3f);
            float du = (u - 0.25f) / 0.07f, dv = (v - 0.5f) / 0.2f;               // rib wound (right flank)
            if (du * du + dv * dv < jag(u, v) * jag(u, v)) return true;
            du = (u - 0.62f) / 0.03f; dv = (v - 0.68f) / 0.06f; if (du * du + dv * dv < jag(u, v)) return true;
            du = (u - 0.86f) / 0.035f; dv = (v - 0.3f) / 0.05f; if (du * du + dv * dv < jag(u, v)) return true;
            return v > 1f - 0.06f * (0.3f + Noise(u * 26f, 1f, 2f) * 1.6f) * (Noise(u * 7f, 4f, 0f) > 0.75f ? 3.5f : 1f);
        };
        Lathe(mb, ZM.Shirt, sp, 64, TRS(Vector3.zero, new Vector3(1f, 1f, 0.68f)), 0.006f, 10f, 3f, holes, true);
        float gap = Mathf.PI * 2f - 4.4f;
        Torus(mb, ZM.Shirt, 0.09f, 0.017f, Mathf.PI / 2f + gap / 2f, 4.4f, 32, 8, TRS(new Vector3(0f, 0.545f, 0f), new Vector3(1f, 1f, 0.8f)));

        // exposed ribs in the flank wound
        Sphere(mb, ZM.Flesh, 24, 16, TRS(new Vector3(0.162f, 0.3f, 0.005f), new Vector3(0.016f, 0.095f, 0.06f)), null, 0.002f, 60f);
        Sphere(mb, ZM.Cavity, 16, 12, TRS(new Vector3(0.172f, 0.3f, 0.005f), new Vector3(0.006f, 0.07f, 0.042f)));
        var rng = new System.Random(12);
        for (int i = 0; i < 5; i++)
        {
            float y = 0.215f + i * 0.04f, arc = 0.62f + (float)rng.NextDouble() * 0.2f;
            Torus(mb, ZM.Bone, TorsoR(y) + 0.008f, 0.0095f, -arc / 2f, arc, 28, 8,
                  Matrix4x4.TRS(new Vector3(0f, y, 0f), Quaternion.Euler(0f, 0f, -4.6f), new Vector3(1f, 1f, 0.62f)));
        }
        for (int i = 0; i < 9; i++)
            Sphere(mb, ZM.Blood, 8, 6, TRS(new Vector3(0.178f, 0.18f + (float)rng.NextDouble() * 0.18f, -0.04f + (float)rng.NextDouble() * 0.09f),
                                           new Vector3(0.0021f, 0.0035f * (1.5f + 1.5f * (float)rng.NextDouble()), 0.0035f)));
    }

    static void NeckMesh(MB mb)
    {
        Lathe(mb, ZM.Skin, LimbProfile(0.13f, 0.048f, 0.056f, 0f, 0.1f), 28, TRS(new Vector3(0f, -0.02f, 0f), new Vector3(180f, 0f, 0f), Vector3.one), 0.004f, 14f);
        for (int s = -1; s <= 1; s += 2)   // tendons
            Lathe(mb, ZM.Skin, LimbProfile(0.11f, 0.011f, 0.014f, 0.2f, 0.3f), 10,
                  TRS(new Vector3(s * 0.026f, 0.085f, 0.02f), new Vector3(20f, 0f, s * 20f), Vector3.one), 0.002f, 20f);
    }

    static void Teeth(MB mb, System.Random rng, float y, float z0, float dirUp, int[] missing, Matrix4x4 M)
    {
        for (int i = 0; i < 12; i++)
        {
            if (Array.IndexOf(missing, i) >= 0) continue;
            float x = (i - 5.5f) * 0.0058f, h = 0.009f + 0.005f * (float)rng.NextDouble();
            var prof = new[] { new Vector2(0.0005f, 0f), new Vector2(0.0031f, 0f), new Vector2(0.0029f, -h * 0.6f), new Vector2(0.0022f, -h), new Vector2(0.0005f, -h * 1.05f) };
            var rot = new Vector3(((float)rng.NextDouble() - 0.5f) * 23f, 0f, ((float)rng.NextDouble() - 0.5f) * 28f + (dirUp < 0 ? 180f : 0f));
            var m = M * TRS(new Vector3(x, y, z0 - x * x * 9f), rot, Vector3.one);
            Lathe(mb, rng.NextDouble() < 0.25 ? ZM.RotTooth : ZM.Tooth, prof, 6, m);
        }
    }

    static void HeadMesh(MB mb)
    {
        Sphere(mb, ZM.Skin, 96, 72, I, HeadP, 0f, 1f, 0f, 0f, Mathf.PI, 2f, 2f);

        // eye sockets + clouded eyes
        foreach (var d in new[] { eyeDirA, eyeDirB })
        {
            var p = HeadP(d);
            Sphere(mb, ZM.Socket, 24, 16, Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.forward, d), new Vector3(0.024f, 0.0197f, 0.0053f)));
        }

        // rotted-out nose
        var nb = HeadP(new Vector3(0f, -0.12f, 1f).normalized);
        Lathe(mb, ZM.Cavity, new[] { new Vector2(0.0005f, 0f), new Vector2(0.016f, 0f), new Vector2(0.0005f, -0.03f) }, 3,
              TRS(nb + new Vector3(0f, 0.004f, -0.004f), new Vector3(113f, 0f, 0f), Vector3.one));

        // ears; the left one is torn
        for (int s = -1; s <= 1; s += 2)
        {
            var p = HeadP(new Vector3(s, 0.02f, -0.08f).normalized) + new Vector3(s * 0.004f, 0f, 0f);
            var e = TRS(p, new Vector3(0f, s * 14f, 0f), Vector3.one);
            bool torn = s < 0;
            Sphere(mb, ZM.Skin, 20, 14, e * TRS(Vector3.zero, new Vector3(0.008f, torn ? 0.019f : 0.03f, 0.019f)), null, 0.002f, 90f);
            Torus(mb, ZM.Skin, 0.016f, 0.0035f, 0f, torn ? 3.2f : 5f, 20, 6, e * TRS(new Vector3(s * 0.003f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(torn ? 1f : 1.6f, 1f, 1f)));
            if (torn) Sphere(mb, ZM.Flesh, 8, 6, e * TRS(new Vector3(s * 0.004f, 0.012f, 0f), Vector3.one * 0.007f));
        }

        // cheek wound with molars showing
        {
            var d = new Vector3(0.62f, -0.28f, 0.72f).normalized; var p = HeadP(d);
            Sphere(mb, ZM.Flesh, 20, 14, Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.forward, d), new Vector3(0.022f, 0.014f, 0.006f)), null, 0.0015f, 120f);
            for (int i = 0; i < 3; i++) Box(mb, ZM.Tooth, TRS(p + new Vector3(-0.004f + i * 0.003f, -0.002f, -0.004f + i * 0.003f), new Vector3(0f, 46f, 0f), new Vector3(0.006f, 0.008f, 0.006f)));
        }

        // patchy greasy hair
        var rng = new System.Random(77);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        for (int k = 0; k < 1400; k++)
        {
            var n = new Vector3(R(-1f, 1f), R(-0.05f, 1f), R(-1f, 0.55f));
            if (n.sqrMagnitude < 0.05f) continue;
            n.Normalize();
            if (n.z > 0.3f && n.y < 0.75f) continue;
            if (Fbm(new Vector3(n.x * 3f + 2f, n.y * 3f, n.z * 3f)) < 0.47f) continue;
            var s = HeadP(n) * 1.01f;
            var outD = new Vector3(n.x, 0f, n.z).normalized;
            float L = R(0.05f, 0.2f) * (n.y > 0.6f ? 0.6f : 1f);
            var ctrl = new[]
            {
                s,
                s + n * 0.004f + new Vector3(0f, -0.008f, 0f),
                s + outD * 0.012f + new Vector3(R(-0.006f, 0.006f), -L * 0.45f, 0f),
                s + outD * R(0.012f, 0.026f) + new Vector3(R(-0.012f, 0.012f), -L, R(-0.012f, 0.012f)),
            };
            Tube(mb, ZM.Hair, ctrl, 8, R(0.0007f, 0.0012f), 0.0003f, 3, I);
        }

        // upper teeth (lip rotted away), gum and mouth cavity
        Teeth(mb, new System.Random(31), -0.046f, 0.087f, 1f, new[] { 2, 9 }, I);
        Torus(mb, ZM.Flesh, 0.04f, 0.006f, 0f, Mathf.PI, 24, 8, TRS(new Vector3(0f, -0.044f, 0.05f), new Vector3(0.95f, 1f, 1.1f)));
        Sphere(mb, ZM.Cavity, 20, 14, TRS(new Vector3(0f, -0.058f, 0.045f), Vector3.one * 0.038f));
    }

    static void EyeMesh(MB mb)
    {
        Sphere(mb, ZM.Eye, 24, 18, TRS(Vector3.zero, Vector3.one * 0.0145f));
        Sphere(mb, ZM.Iris, 16, 12, TRS(new Vector3(0f, 0f, 0.0127f), new Vector3(0.0072f, 0.0072f, 0.0025f)));
    }
    static void LidMesh(MB mb) =>
        Sphere(mb, ZM.Skin, 20, 10, TRS(Vector3.zero, new Vector3(43f, 0f, 0f), Vector3.one * 0.0158f), null, 0f, 1f, 0f, 0f, 1.1f);

    static void JawMesh(MB mb)
    {
        Sphere(mb, ZM.Skin, 40, 20, At(0f, 0f, 0.033f), n =>
        {
            var v = new Vector3(n.x * 0.07f, n.y * 0.058f, n.z * 0.088f);
            if (v.z < 0f) v.y *= 0.6f;
            v.x *= 1f - 0.25f * Mathf.Max(0f, v.z) / 0.088f;
            return v;
        }, 0.004f, 25f, 0f, Mathf.PI / 2f, Mathf.PI / 2f);
        Teeth(mb, new System.Random(32), 0.006f, 0.098f, -1f, new[] { 0, 4, 5, 11 }, At(0f, 0f, -0.012f));
        Torus(mb, ZM.Flesh, 0.04f, 0.007f, 0f, Mathf.PI, 24, 8, TRS(new Vector3(0f, 0.001f, 0.035f), new Vector3(0.95f, 1f, 1.15f)));
        Tube(mb, ZM.Blood, new[] { new Vector3(0.012f, 0f, 0.085f), new Vector3(0.014f, -0.03f, 0.088f), new Vector3(0.012f, -0.08f, 0.07f), new Vector3(0.013f, -0.13f, 0.05f) }, 16, 0.0025f, 0.0018f, 6, I);
        Sphere(mb, ZM.Blood, 8, 6, TRS(new Vector3(0.013f, -0.13f, 0.05f), Vector3.one * 0.004f));
        var rng = new System.Random(8);
        for (int i = 0; i < 6; i++)
            Sphere(mb, ZM.Blood, 8, 6, TRS(new Vector3(-0.03f + 0.06f * (float)rng.NextDouble(), -0.05f + 0.04f * (float)rng.NextDouble(), 0.077f + 0.008f * (float)rng.NextDouble()),
                                           new Vector3(0.008f, 0.008f * (1f + 1.5f * (float)rng.NextDouble()), 0.0024f)));
    }

    static void UpperArmMesh(MB mb, int s)
    {
        Lathe(mb, ZM.Skin, LimbProfile(0.31f, 0.052f, 0.042f, 0.12f), 24, I, 0.004f, 12f, s, null, false, 2f, 2f);
        Lathe(mb, ZM.Shirt, TubeProfile(s > 0 ? 0.27f : 0.16f, 0.06f, 0.052f), 24, At(0f, 0.03f, 0f), 0.005f, 12f, s + 4, RaggedHem(0.35f, s * 3f), true);
        Sphere(mb, ZM.Shirt, 24, 16, TRS(Vector3.zero, new Vector3(0.062f, 0.05f, 0.062f)));
    }

    static void ForearmMesh(MB mb, int s)
    {
        Sphere(mb, ZM.Skin, 16, 12, TRS(Vector3.zero, Vector3.one * 0.042f));
        Lathe(mb, ZM.Skin, LimbProfile(0.28f, 0.044f, 0.031f, 0.15f), 24, I, 0.004f, 14f, s + 2, null, false, 2f, 2f);
        if (s > 0)
            Lathe(mb, ZM.Shirt, TubeProfile(0.12f, 0.05f, 0.047f), 24, At(0f, 0.03f, 0f), 0.004f, 12f, 9f, RaggedHem(0.5f, 7f), true);
        else
        {   // gash with the ulna showing
            Sphere(mb, ZM.Flesh, 20, 14, TRS(new Vector3(0f, -0.13f, 0.031f), new Vector3(0.028f, 0.07f, 0.012f)), null, 0.0015f, 80f);
            Lathe(mb, ZM.Bone, LimbProfile(0.1f, 0.0075f, 0.0065f, 0f, 0.2f), 10, At(0.003f, -0.08f, 0.033f));
        }
    }

    static void PalmMesh(MB mb) =>
        Sphere(mb, ZM.Skin, 24, 16, TRS(new Vector3(0f, -0.04f, 0f), new Vector3(0.038f, 0.05f, 0.014f)), null, 0.003f, 30f);

    static void FingerSegMesh(MB mb, float L, float r, bool tip)
    {
        Sphere(mb, ZM.Skin, 10, 8, TRS(Vector3.zero, Vector3.one * r * 1.05f));
        Lathe(mb, ZM.Skin, LimbProfile(L, r, r * 0.9f, 0f, 0.05f, 10), 10, I, 0.0012f, 60f, L * 100f);
        if (tip) Box(mb, ZM.Nail, TRS(new Vector3(0f, -L * 0.65f, r * 0.6f), new Vector3(-5f, 0f, 0f), new Vector3(r * 1.5f, L * 0.55f, r * 0.6f)));
    }

    static void ThighMesh(MB mb, int s) =>
        Lathe(mb, ZM.Denim, LimbProfile(0.45f, 0.08f, 0.058f, 0.08f), 24, I, 0.007f, 9f, s, null, false, 2f, 2f);

    static void ShinMesh(MB mb, int s)
    {
        Sphere(mb, ZM.Denim, 16, 12, TRS(Vector3.zero, Vector3.one * 0.058f));
        if (s > 0) { Lathe(mb, ZM.Denim, LimbProfile(0.44f, 0.058f, 0.045f, 0.1f), 24, I, 0.006f, 10f, s + 3, null, false, 2f, 2f); return; }
        Lathe(mb, ZM.Skin, LimbProfile(0.44f, 0.05f, 0.034f, 0.12f), 24, I, 0.004f, 12f, 7f, null, false, 2f, 2f);
        Lathe(mb, ZM.Denim, TubeProfile(0.26f, 0.062f, 0.056f), 24, At(0f, 0.01f, 0f), 0.006f, 10f, 2f, RaggedHem(0.4f, 11f), true, 2f, 1f);
        Sphere(mb, ZM.Flesh, 16, 12, TRS(new Vector3(0f, -0.33f, 0.035f), new Vector3(0.024f, 0.045f, 0.01f)), null, 0.0015f, 80f);
        Lathe(mb, ZM.Bone, LimbProfile(0.05f, 0.007f, 0.007f, 0f, 0.2f), 8, At(0f, -0.305f, 0.04f));
    }

    static void BootMesh(MB mb)
    {
        Lathe(mb, ZM.Leather, TubeProfile(0.1f, 0.052f, 0.05f), 20, At(0f, 0.07f, 0f), 0.003f, 20f, 0f, null, true);
        Sphere(mb, ZM.Leather, 28, 18, TRS(new Vector3(0f, -0.025f, 0.045f), new Vector3(0.05f, 0.048f, 0.125f)), null, 0.004f, 18f);
        Box(mb, ZM.Sole, TRS(new Vector3(0f, -0.064f, 0.05f), new Vector3(0.105f, 0.018f, 0.27f)));
        for (int i = 0; i < 4; i++) Box(mb, ZM.Sole, TRS(new Vector3(0f, 0.005f - i * 0.012f, 0.085f - i * 0.018f), new Vector3(-29f, 0f, 0f), new Vector3(0.04f, 0.003f, 0.004f)));
    }

    // ---------------------------------------------------------------- rig assembly
    static Transform Bone(string name, Transform parent, Vector3 pos, (Mesh, ZM[])? mesh, Material[] mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        if (mesh.HasValue) parts.Add((go.transform, mesh.Value));
        return go.transform;
    }

    // ---------------------------------------------------------------- skinning
    // Every part is rigid on its bone, so the body is merged into one skinned mesh with one bone per part.
    // The bone layout is identical for every zombie, so the merged mesh is built once and shared.
    static readonly List<(Transform bone, (Mesh, ZM[]) mesh)> parts = new List<(Transform, (Mesh, ZM[]))>();
    static Mesh skinMesh;
    static ZM[] skinSubs;
    static int[] eyeSubs;
    static readonly Dictionary<int, Material[]> skinMats = new Dictionary<int, Material[]>();

    /// <summary>Submesh indices of the eye materials (for the telegraph glow).</summary>
    public static int[] EyeSubmeshes => eyeSubs;

    /// <summary>The skinned renderer's material array for a shirt variant.</summary>
    public static Material[] SkinMaterials(int variant)
    {
        variant = Mathf.Abs(variant) % shirtTints.Length;
        if (skinMats.TryGetValue(variant, out var r)) return r;
        var mats = MatsFor(variant);
        r = new Material[skinSubs.Length];
        for (int i = 0; i < r.Length; i++) r[i] = mats[(int)skinSubs[i]];
        skinMats[variant] = r;
        return r;
    }

    static void BuildSkinMesh(Transform visual)
    {
        var V = new List<Vector3>(); var Nn = new List<Vector3>(); var Tg = new List<Vector4>(); var U = new List<Vector2>();
        var W = new List<BoneWeight>();
        var tris = new List<int>[(int)ZM.Count];
        for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();
        var poses = new Matrix4x4[parts.Count];
        var vb = new List<Vector3>(); var nb = new List<Vector3>(); var tb = new List<Vector4>(); var ub = new List<Vector2>(); var ib = new List<int>();
        for (int b = 0; b < parts.Count; b++)
        {
            var (bone, (mesh, ids)) = parts[b];
            // bone -> visual space at rest pose (visual's own scale cancels out)
            Matrix4x4 M = visual.worldToLocalMatrix * bone.localToWorldMatrix;
            poses[b] = M.inverse;
            int baseV = V.Count;
            mesh.GetVertices(vb); mesh.GetNormals(nb); mesh.GetTangents(tb); mesh.GetUVs(0, ub);
            for (int i = 0; i < vb.Count; i++)
            {
                V.Add(M.MultiplyPoint3x4(vb[i]));
                Nn.Add(M.MultiplyVector(nb[i]).normalized);
                Vector3 t = M.MultiplyVector(tb[i]).normalized;
                Tg.Add(new Vector4(t.x, t.y, t.z, tb[i].w));
                U.Add(i < ub.Count ? ub[i] : Vector2.zero);
                W.Add(new BoneWeight { boneIndex0 = b, weight0 = 1f });
            }
            for (int s = 0; s < ids.Length; s++)
            {
                mesh.GetTriangles(ib, s);
                var l = tris[(int)ids[s]];
                for (int i = 0; i < ib.Count; i++) l.Add(ib[i] + baseV);
            }
        }
        var m = new Mesh { name = "Zombie_Skinned", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(V); m.SetNormals(Nn); m.SetTangents(Tg); m.SetUVs(0, U);
        m.boneWeights = W.ToArray();
        m.bindposes = poses;
        var used = new List<ZM>(); var eyes = new List<int>();
        for (int i = 0; i < tris.Length; i++) if (tris[i].Count > 0) used.Add((ZM)i);
        m.subMeshCount = used.Count;
        for (int s = 0; s < used.Count; s++)
        {
            m.SetTriangles(tris[(int)used[s]], s);
            if (used[s] == ZM.Eye || used[s] == ZM.Iris) eyes.Add(s);
        }
        m.RecalculateBounds();
        skinMesh = m; skinSubs = used.ToArray(); eyeSubs = eyes.ToArray();
    }

    static SkinnedMeshRenderer Skin(Transform visual, int variant)
    {
        if (skinMesh == null) BuildSkinMesh(visual);
        var bones = new Transform[parts.Count];
        for (int i = 0; i < bones.Length; i++) bones[i] = parts[i].bone;
        var smr = visual.gameObject.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = skinMesh;
        smr.bones = bones;
        smr.rootBone = bones[0]; // hips: the bounds follow the body, even a ragdoll thrown clear of the root
        smr.quality = SkinQuality.Bone1;
        smr.updateWhenOffscreen = false;
        // generous box around the hips: covers swings, the lunge and lying flat after a fall
        smr.localBounds = new Bounds(new Vector3(0f, -0.3f, 0f), new Vector3(4.2f, 4.2f, 4.2f));
        smr.sharedMaterials = SkinMaterials(variant);
        return smr;
    }

    /// <summary>Re-dresses a pooled zombie for a new variant.</summary>
    public static void SetVariant(ZombieRig rig, int variant) => rig.skin.sharedMaterials = SkinMaterials(variant);

    static void Hitbox(ZombieRig rig, RE4Target owner, Transform bone, Vector3 center, float radius, float height, bool head = false, bool leg = false)
    {
        Collider c;
        if (height <= 0f)
        {
            var sc = bone.gameObject.AddComponent<SphereCollider>(); sc.center = center; sc.radius = radius; c = sc;
        }
        else
        {
            var cc = bone.gameObject.AddComponent<CapsuleCollider>(); cc.center = center; cc.radius = radius; cc.height = height; cc.direction = 1; c = cc;
        }
        var hb = bone.gameObject.AddComponent<TargetHitbox>();
        hb.owner = owner; hb.isHead = head; hb.isLeg = leg;
        rig.hitboxes.Add(c);
    }

    /// <summary>Builds the full zombie under 'visual' and returns its bones.</summary>
    public static ZombieRig Build(Transform visual, RE4Target owner, int variant)
    {
        var mats = MatsFor(variant);
        var rig = new ZombieRig();
        parts.Clear();

        rig.hips = Bone("Hips", visual, new Vector3(0f, 0.98f, 0f), Cached("hips", HipsMesh), mats);
        rig.spine = Bone("Spine", rig.hips, new Vector3(0f, 0.05f, 0f), Cached("torso", TorsoMesh), mats);
        rig.neck = Bone("Neck", rig.spine, new Vector3(0f, 0.57f, 0f), Cached("neck", NeckMesh), mats);
        rig.head = Bone("Head", rig.neck, new Vector3(0f, 0.17f, 0.005f), Cached("head", HeadMesh), mats);
        rig.jaw = Bone("Jaw", rig.head, new Vector3(0f, -0.05f, -0.022f), Cached("jaw", JawMesh), mats);

        var eye = Cached("eye", EyeMesh);
        foreach (var d in new[] { eyeDirA, eyeDirB })
        {
            var p = HeadP(d) - d * 0.006f;
            bool droopy = d == eyeDirB;
            var e = Bone("Eye", rig.head, p + (droopy ? new Vector3(0f, -0.004f, 0f) : Vector3.zero), eye, mats);
            if (droopy) Bone("Lid", e, Vector3.zero, Cached("lid", LidMesh), mats);
            rig.eyes.Add(e);
        }

        for (int s = 1; s >= -1; s -= 2)
        {
            var sh = Bone(s > 0 ? "ShoulderR" : "ShoulderL", rig.spine, new Vector3(s * 0.2f, 0.5f, 0f), Cached("upperArm" + s, mb => UpperArmMesh(mb, s)), mats);
            var el = Bone("Elbow", sh, new Vector3(0f, -0.3f, 0f), Cached("forearm" + s, mb => ForearmMesh(mb, s)), mats);
            var hand = Bone("Hand", el, new Vector3(0f, -0.275f, 0f), Cached("palm", PalmMesh), mats);
            if (s > 0) { rig.shA = sh; rig.elA = el; rig.handA = hand; } else { rig.shB = sh; rig.elB = el; rig.handB = hand; }

            var rng = new System.Random(40 + s);
            float[,] F = { { -0.025f, 0.036f }, { -0.009f, 0.042f }, { 0.008f, 0.04f }, { 0.024f, 0.032f } };
            for (int i = 0; i < 4; i++)
            {
                var p = Bone("Finger", hand, new Vector3(s * F[i, 0], -0.082f, 0f), null, mats);
                for (int k = 0; k < 3; k++)
                {
                    float L = F[i, 1] * new[] { 0.45f, 0.32f, 0.26f }[k];
                    float r = 0.0085f - 0.0012f * k - (i == 3 ? 0.001f : 0f);
                    var seg = k == 0 ? p : Bone("Joint", p, new Vector3(0f, -F[i, 1] * new[] { 0.45f, 0.32f, 0.26f }[k - 1], 0f), null, mats);
                    var m = Cached($"finger{i}_{k}", mb => FingerSegMesh(mb, L, r, k == 2));
                    parts.Add((seg, m));
                    rig.fingers.Add(seg);
                    rig.fingerBase.Add((new[] { 0.35f, 0.45f, 0.4f }[k] + (float)rng.NextDouble() * 0.45f - 0.15f) * Mathf.Rad2Deg);
                    rig.fingerZ.Add(0f);
                    p = seg;
                }
            }
            // thumb
            var t = Bone("Thumb", hand, new Vector3(-s * 0.033f, -0.025f, -0.008f), Cached("thumb0", mb => FingerSegMesh(mb, 0.03f, 0.0095f, false)), mats);
            var t2 = Bone("ThumbTip", t, new Vector3(0f, -0.03f, 0f), Cached("thumb1", mb => FingerSegMesh(mb, 0.024f, 0.0085f, true)), mats);
            rig.fingers.Add(t); rig.fingerBase.Add(28f); rig.fingerZ.Add(-s * 40f);
            rig.fingers.Add(t2); rig.fingerBase.Add(14f); rig.fingerZ.Add(0f);
        }

        var boot = Cached("boot", BootMesh);
        for (int s = 1; s >= -1; s -= 2)
        {
            var hp = Bone(s > 0 ? "HipR" : "HipL", rig.hips, new Vector3(s * 0.085f, -0.04f, 0f), Cached("thigh" + s, mb => ThighMesh(mb, s)), mats);
            var kn = Bone("Knee", hp, new Vector3(0f, -0.44f, 0f), Cached("shin" + s, mb => ShinMesh(mb, s)), mats);
            var an = Bone("Ankle", kn, new Vector3(0f, -0.43f, 0f), boot, mats);
            if (s > 0) { rig.hipA = hp; rig.kneeA = kn; rig.ankleA = an; } else { rig.hipB = hp; rig.kneeB = kn; rig.ankleB = an; }
        }

        // Shootable hitboxes that follow the bones
        Hitbox(rig, owner, rig.hips, new Vector3(0f, -0.02f, 0f), 0.15f, 0f);
        Hitbox(rig, owner, rig.spine, new Vector3(0f, 0.3f, 0f), 0.17f, 0.64f);
        Hitbox(rig, owner, rig.head, new Vector3(0f, 0.005f, 0.01f), 0.12f, 0f, head: true);
        foreach (var sh in new[] { rig.shA, rig.shB }) Hitbox(rig, owner, sh, new Vector3(0f, -0.15f, 0f), 0.055f, 0.38f);
        foreach (var el in new[] { rig.elA, rig.elB }) Hitbox(rig, owner, el, new Vector3(0f, -0.18f, 0f), 0.05f, 0.44f);
        foreach (var hp in new[] { rig.hipA, rig.hipB }) Hitbox(rig, owner, hp, new Vector3(0f, -0.22f, 0f), 0.085f, 0.5f, leg: true);
        foreach (var kn in new[] { rig.kneeA, rig.kneeB }) Hitbox(rig, owner, kn, new Vector3(0f, -0.24f, 0f), 0.06f, 0.52f, leg: true);

        rig.skin = Skin(visual, variant);
        parts.Clear();
        return rig;
    }
}
