using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Material slots of the zombie mesh: one draw call each. Bits is a palette (teeth, bone, hair, leather...).</summary>
public enum ZM { Skin, Face, Flesh, Shirt, Denim, Bits, Eye, Count }

/// <summary>Bones of one built zombie, driven by ZombieBody.</summary>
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
    /// <summary>The same body up close and from a distance; ZombieBody swaps them.</summary>
    public Mesh near, far;
}

/// <summary>
/// Builds the zombies entirely in code. Limbs, torso and head are continuous lofted surfaces that bend smoothly at the
/// joints; the face is sculpted (brow, sockets, nose, cheekbones, lips that part when the jaw drops); clothes are torn
/// open over real wounds. Skin, faces and cloth are painted textures with normal maps and wet/dry shine.
/// There are four bodies, each in a detailed and a far-away version, shared by every zombie.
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

    // ---------------------------------------------------------------- mesh building
    /// <summary>Collects geometry in rest pose. Everything added belongs to bone B, optionally shared with a neighbour.</summary>
    class MB
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector2> U = new List<Vector2>();
        public readonly List<BoneWeight> W = new List<BoneWeight>();
        public readonly List<int>[] T = new List<int>[(int)ZM.Count];
        /// <summary>Rest position of every bone (none are rotated at rest).</summary>
        public Vector3[] rest = { Vector3.zero };
        public int B;
        /// <summary>For a point in the bone's space: a second bone and its share of the weight.</summary>
        public Func<Vector3, (int bone, float w)> blend;
        /// <summary>If set, every vertex sits on this spot of the texture (palette bits).</summary>
        public Vector2? uv;
        /// <summary>Mesh detail: 1 up close, lower for the far version.</summary>
        public float detail = 1f;
        public int Seg(int n, int min = 3) => Mathf.Max(min, Mathf.RoundToInt(n * detail));

        public MB() { for (int i = 0; i < T.Length; i++) T[i] = new List<int>(); }
        public MB On(int bone, Func<Vector3, (int, float)> share = null) { B = bone; blend = share; uv = null; return this; }
        public MB Bit(ZombieSkins.Bit b, float k = 0.5f) { uv = ZombieSkins.BitUV(b, k); return this; }

        public int Add(Vector3 p, Vector2 t, (int bone, float w)? share = null)
        {
            var s = share ?? (blend != null ? blend(p) : (0, 0f));
            V.Add(p + rest[B]); U.Add(uv ?? t);
            W.Add(new BoneWeight { boneIndex0 = B, weight0 = 1f - s.Item2, boneIndex1 = s.Item1, weight1 = s.Item2 });
            return V.Count - 1;
        }
        /// <summary>Adds a triangle facing along 'outward' whatever the vertex order (front face = Cross(b-a, c-a)).</summary>
        public void Tri(ZM m, int a, int b, int c, Vector3 outward)
        {
            var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (n.sqrMagnitude < 1e-16f) return;
            if (Vector3.Dot(n, outward) < 0f) { int t = b; b = c; c = t; }
            var l = T[(int)m]; l.Add(a); l.Add(b); l.Add(c);
        }
        /// <summary>Adds a quad grid. skip(i, j) removes cells, two adds a back side with its own vertices.</summary>
        public void Grid(ZM m, Vector3[,] P, Vector2[,] UV, Vector3[,] O, Func<int, int, bool> skip = null, bool two = false, (int, float)[,] share = null)
        {
            int ni = P.GetLength(0), nj = P.GetLength(1);
            for (int side = 0; side < (two ? 2 : 1); side++)
            {
                int b0 = V.Count;
                for (int i = 0; i < ni; i++) for (int j = 0; j < nj; j++) Add(P[i, j], UV[i, j], share?[i, j]);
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
        /// <summary>One submesh per ZM slot (all of them, so every body shares one material layout), smooth across texture seams.</summary>
        public Mesh Build(string name, Matrix4x4[] poses = null, ZM[] only = null)
        {
            var mesh = new Mesh { name = name, indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(V);
            mesh.SetUVs(0, U);
            if (only == null) { only = new ZM[(int)ZM.Count]; for (int i = 0; i < only.Length; i++) only[i] = (ZM)i; }
            mesh.subMeshCount = only.Length;
            for (int s = 0; s < only.Length; s++) mesh.SetTriangles(T[(int)only[s]], s);
            mesh.RecalculateNormals();
            mesh.normals = Weld(mesh.normals);
            mesh.RecalculateTangents();
            if (poses != null) { mesh.boneWeights = W.ToArray(); mesh.bindposes = poses; }
            mesh.RecalculateBounds();
            return mesh;
        }
        /// <summary>Vertices doubled along a seam get one normal, unless they face opposite ways (the two sides of cloth).</summary>
        Vector3[] Weld(Vector3[] n)
        {
            var at = new Dictionary<Vector3Int, int>(V.Count);
            var next = new int[V.Count];
            for (int i = 0; i < V.Count; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(V[i].x * 20000f), Mathf.RoundToInt(V[i].y * 20000f), Mathf.RoundToInt(V[i].z * 20000f));
                next[i] = at.TryGetValue(k, out int j) ? j : -1;
                at[k] = i;
            }
            var o = (Vector3[])n.Clone();
            var ring = new List<int>();
            foreach (int first in at.Values)
            {
                if (next[first] < 0) continue;
                ring.Clear();
                for (int i = first; i >= 0; i = next[i]) ring.Add(i);
                foreach (int i in ring)
                {
                    var s = Vector3.zero;
                    foreach (int j in ring) if (Vector3.Dot(n[i], n[j]) > 0.1f) s += n[j];
                    if (s.sqrMagnitude > 1e-8f) o[i] = s.normalized;
                }
            }
            return o;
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
                mb.Add(M.MultiplyPoint3x4(f * 0.5f + a * u + b * v), new Vector2(u + 0.5f, v + 0.5f));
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

    /// <summary>
    /// A closed surface around a limb: f(v, phi) gives the point at v (0 = first ring, 1 = last) and angle phi (0 = front,
    /// + = the body's right), so u = 0.5 is the middle of the front and the texture seam runs down the back.
    /// </summary>
    static void Loft(MB mb, ZM m, int rows, int seg, Func<float, float, Vector3> f, float uvU = 1f, float uvV = 1f,
                     Func<float, float, bool> skip = null, bool two = false)
    {
        rows = mb.Seg(rows, 2); seg = mb.Seg(seg, 6);
        var at = new Vector2[rows + 1, seg + 1]; // (v, phi) of each vertex
        var kept = new bool[rows + 1, seg + 1];
        for (int i = 0; i <= rows; i++)
            for (int j = 0; j <= seg; j++)
            {
                at[i, j] = new Vector2(i / (float)rows, j == seg ? -Mathf.PI : (j / (float)seg * 2f - 1f) * Mathf.PI);
                kept[i, j] = skip == null || !skip(at[i, j].x, at[i, j].y);
            }
        if (skip != null) at = SnapToEdge(at, kept, skip, rows, seg);
        var P = new Vector3[rows + 1, seg + 1]; var UV = new Vector2[rows + 1, seg + 1]; var O = new Vector3[rows + 1, seg + 1];
        for (int i = 0; i <= rows; i++)
        {
            var c = Vector3.zero;
            for (int j = 0; j <= seg; j++)
            {
                P[i, j] = f(at[i, j].x, at[i, j].y);
                if (j < seg) c += P[i, j];
                UV[i, j] = new Vector2(((j == seg ? Mathf.PI * 2f : 0f) + at[i, j].y + Mathf.PI) / (Mathf.PI * 2f) * uvU, at[i, j].x * uvV);
            }
            c /= seg;
            for (int j = 0; j <= seg; j++) O[i, j] = (P[i, j] - c).normalized;
        }
        Func<int, int, bool> sk = null;
        if (skip != null) sk = (i, j) => !(kept[i, j] || kept[i + 1, j] || kept[i, j + 1] || kept[i + 1, j + 1]);
        mb.Grid(m, P, UV, O, sk, two);
    }

    /// <summary>Pulls the vertices just outside a cut onto its edge, so tears and holes follow their outline instead of the grid.</summary>
    static Vector2[,] SnapToEdge(Vector2[,] at, bool[,] kept, Func<float, float, bool> skip, int rows, int seg)
    {
        var o = (Vector2[,])at.Clone();
        float dv = 1f / rows, dp = Mathf.PI * 2f / seg;
        for (int i = 0; i <= rows; i++)
            for (int j = 0; j < seg; j++)
            {
                if (kept[i, j]) continue;
                float best = 9f;
                for (int di = -1; di <= 1; di++)
                    for (int dj = -1; dj <= 1; dj++)
                    {
                        int ni = i + di, nj = (j + dj + seg) % seg;
                        if (ni < 0 || ni > rows || !kept[ni, nj]) continue;
                        float len = di != 0 && dj != 0 ? 1.41f : 1f, lo = 0f, hi = 1f; // lo is cut away, hi is cloth
                        for (int k = 0; k < 6; k++)
                        {
                            float mid = (lo + hi) * 0.5f;
                            if (skip(at[i, j].x + di * dv * mid, at[i, j].y + dj * dp * mid)) lo = mid; else hi = mid;
                        }
                        if (hi * len >= best) continue;
                        best = hi * len;
                        o[i, j] = at[i, j] + new Vector2(di * dv, dj * dp) * Mathf.Min(hi, 0.92f);
                    }
            }
        for (int i = 0; i <= rows; i++) o[i, seg] = o[i, 0];
        return o;
    }

    /// <summary>Angle-independent noise around a limb (no seam at the back), roughly -1 to 1.</summary>
    static float Ring(float phi, float y, float around, float along, float seed) =>
        Noise(Mathf.Sin(phi) * around + seed, y * along, Mathf.Cos(phi) * around + seed * 1.7f) * 2f - 1f;

    /// <summary>Creased cloth: sharp ridges between soft hollows, 0 to 1.</summary>
    static float Crease(float phi, float y, float around, float along, float seed) =>
        Mathf.Pow(1f - Mathf.Abs(Ring(phi, y + 0.05f * Mathf.Sin(phi * 2f + seed), around, along, seed)), 3f);

    static float Ease(float a, float b, float x) => Sm(Mathf.Clamp01((x - a) / (b - a)));
    static float G(float x, float y, float cx, float cy, float sx, float sy) { x = (x - cx) / sx; y = (y - cy) / sy; return Mathf.Exp(-x * x - y * y); }
    static float SPow(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);

    static float Curve(float[,] k, int col, float y)
    {
        int n = k.GetLength(0);
        if (y <= k[0, 0]) return k[0, col];
        for (int i = 1; i < n; i++)
            if (y <= k[i, 0]) return Mathf.Lerp(k[i - 1, col], k[i, col], Sm((y - k[i - 1, 0]) / (k[i, 0] - k[i - 1, 0])) * 0.5f + 0.5f * (y - k[i - 1, 0]) / (k[i, 0] - k[i - 1, 0]));
        return k[n - 1, col];
    }

    // ---------------------------------------------------------------- the four bodies
    /// <summary>0 farmhand, 1 bloated and bald, 2 gaunt with long hair and an open shirt, 3 rotted: no nose, bare skull.</summary>
    struct Look
    {
        public float belly, gaunt, sleeveR, sleeveL;    // sleeve length in metres from the shoulder
        public bool openShirt, noNose, tornLegL, tornLegR;
        public float hem;                               // where the shirt ends (torso space)
    }
    static readonly Look[] Looks =
    {
        new Look { belly = 0.15f, gaunt = 0.3f, sleeveR = 0.5f, sleeveL = 0.2f, tornLegL = true, hem = -0.075f },
        new Look { belly = 1f, gaunt = 0f, sleeveR = 0.2f, sleeveL = 0.23f, hem = 0.02f },
        new Look { belly = -0.2f, gaunt = 1f, sleeveR = 0.42f, sleeveL = 0.53f, openShirt = true, hem = -0.09f },
        new Look { belly = 0f, gaunt = 0.6f, sleeveR = 0.09f, sleeveL = 0.36f, noNose = true, tornLegR = true, hem = -0.05f },
    };

    // ---------------------------------------------------------------- torso (y up from the waist, in the spine's space)
    static readonly float[,] TorsoK =
    {   // y, half width, front, back
        { -0.12f, .150f, .092f, .098f }, { 0f, .138f, .088f, .084f }, { 0.09f, .134f, .090f, .080f }, { 0.18f, .142f, .100f, .088f },
        { 0.3f, .160f, .112f, .104f }, { 0.4f, .176f, .110f, .114f }, { 0.46f, .182f, .097f, .110f }, { 0.505f, .160f, .076f, .096f },
        { 0.54f, .108f, .060f, .078f }, { 0.565f, .070f, .053f, .066f }, { 0.6f, .054f, .048f, .058f },
    };

    static Vector3 TorsoP(int model, float y, float phi, float inflate = 0f)
    {
        var L = Looks[model];
        float w = Curve(TorsoK, 1, y), f = Curve(TorsoK, 2, y), b = Curve(TorsoK, 3, y), s = Mathf.Sin(phi), c = Mathf.Cos(phi);
        float belly = Mathf.Exp(-(y - 0.1f) * (y - 0.1f) / 0.018f);
        w += belly * 0.034f * L.belly; f += belly * 0.105f * L.belly;
        float x = w * SPow(s, 0.86f), z = (c > 0f ? f : b) * SPow(c, 0.86f), ax = Mathf.Abs(x);
        // ribs, breastbone, collarbones, shoulder blades and spine: sharper the thinner it is
        float bony = 0.35f + L.gaunt * 0.65f;
        float ribs = Ease(0.14f, 0.2f, y) * (1f - Ease(0.4f, 0.46f, y)) * Mathf.Clamp01(1.3f - Mathf.Abs(c) * 0.6f);
        float r = Mathf.Sin((y + ax * 0.35f) * 170f) * 0.0034f * ribs * bony;
        if (c > 0f)
        {
            z += 0.007f * bony * Mathf.Exp(-Mathf.Pow((y - 0.505f + ax * 0.1f) / 0.011f, 2f)) * Ease(0.02f, 0.05f, ax);
            z -= 0.008f * bony * Mathf.Exp(-Mathf.Pow(ax / 0.016f, 2f)) * Ease(0.2f, 0.28f, y);
            z -= 0.012f * L.gaunt * G(ax, y, 0f, 0.12f, 0.08f, 0.06f);
        }
        else z -= 0.010f * bony * G(ax, y, 0.085f, 0.4f, 0.035f, 0.05f) + 0.004f * bony * Mathf.Exp(-Mathf.Pow(ax / 0.012f, 2f)) * (0.6f + 0.4f * Mathf.Sin(y * 160f));
        var n = new Vector3(x / (w * w), 0f, z / ((c > 0f ? f : b) * (c > 0f ? f : b))).normalized;
        var p = new Vector3(x, y, z) + n * (r + inflate + 0.0025f * Ring(phi, y, 3f, 14f, model));
        p.z += 0.012f - 0.05f * Mathf.Pow(Mathf.Clamp01((y - 0.1f) / 0.5f), 2f) * Mathf.Clamp01((0.6f - y) / 0.12f); // rounded upper back
        return p;
    }

    static float ShirtLift(int model, float y, float phi) =>
        0.009f + 0.011f * Crease(phi, y, 2.2f, 9f, 3f + model) + 0.006f * Ring(phi, y, 1.6f, 6f, 8f)
        + 0.014f * Mathf.Clamp01((0.06f - y) / 0.14f) * (1f + Ring(phi, 0f, 2.4f, 1f, 5f)); // hangs loose at the hem

    /// <summary>Where on the ragged edge of a wound a point is: below 1 is inside.</summary>
    static float Wound(float dx, float dy, float rx, float ry, float seed)
    {
        float a = Mathf.Atan2(dy / ry, dx / rx);
        return Mathf.Sqrt(dx * dx / (rx * rx) + dy * dy / (ry * ry)) / (0.86f + 0.3f * Noise(Mathf.Cos(a) * 2.2f + seed, Mathf.Sin(a) * 2.2f, seed));
    }

    /// <summary>A raw crater: a torn rim lying on the surface and a hollow going 'depth' in. surf(dx, dy, inflate) maps onto the body.</summary>
    static void Crater(MB mb, Func<float, float, float, Vector3> surf, float rx, float ry, float depth, float seed, float rim = 1.45f, int seg = 20)
    {
        int rows = mb.Seg(6, 3); seg = mb.Seg(seg, 7);
        var P = new Vector3[rows + 1, seg + 1]; var UV = new Vector2[rows + 1, seg + 1]; var O = new Vector3[rows + 1, seg + 1];
        var outw = (surf(0f, 0f, 0.05f) - surf(0f, 0f, 0f)).normalized;
        for (int i = 0; i <= rows; i++)
            for (int j = 0; j <= seg; j++)
            {
                float a = (j % seg) / (float)seg * Mathf.PI * 2f, k = i / (float)rows * rim;
                float edge = 0.86f + 0.3f * Noise(Mathf.Cos(a) * 2.2f + seed, Mathf.Sin(a) * 2.2f, seed), dx = Mathf.Cos(a) * k * rx * edge, dy = Mathf.Sin(a) * k * ry * edge;
                float lift = k < 1f ? -depth * (1f - k * k) + 0.003f * k : Mathf.Lerp(0.003f, -0.002f, (k - 1f) / (rim - 1f)) + 0.0015f * Noise(a * 5f, seed, k * 3f);
                P[i, j] = surf(dx, dy, lift + (k < 0.95f ? depth * 0.35f * (Noise(dx * 90f, dy * 90f, seed) - 0.5f) : 0f)); O[i, j] = outw;
                UV[i, j] = new Vector2(dx, dy) * 7f + new Vector2(seed, seed * 0.6f);
            }
        mb.Grid(ZM.Flesh, P, UV, O);
    }

    static void Torso(MB mb, int model)
    {
        var L = Looks[model];
        (int, float) Share(Vector3 p) => p.y < 0.1f ? ((int)BoneId.Hips, 1f - Ease(-0.07f, 0.1f, p.y)) : ((int)BoneId.Neck, 0.55f * Ease(0.52f, 0.6f, p.y));
        // wounds: centre angle and height, half size (as distances), depth
        float wPhi = model == 1 ? 0.25f : model == 2 ? -0.55f : model == 3 ? -2.5f : 1.25f, wY = model == 1 ? 0.1f : model == 2 ? 0.33f : model == 3 ? 0.36f : 0.29f;
        float wx = model == 1 ? 0.075f : 0.052f, wy = model == 1 ? 0.045f : 0.082f, rad = model == 1 ? 0.17f : 0.13f;
        float Dphi(float phi) => Mathf.DeltaAngle(wPhi * Mathf.Rad2Deg, phi * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        bool InWound(float y, float phi, float grow) => Wound(Dphi(phi) * rad, y - wY, wx * grow, wy * grow, model) < 1f;

        mb.On((int)BoneId.Spine, Share);
        Loft(mb, ZM.Skin, 34, 36, (v, phi) => TorsoP(model, Mathf.Lerp(-0.1f, 0.6f, v), phi), 2f, 1.6f, (v, phi) => InWound(Mathf.Lerp(-0.1f, 0.6f, v), phi, 1f));

        Vector3 Surf(float dx, float dy, float inf) => TorsoP(model, wY + dy, wPhi + dx / rad, inf);
        Crater(mb, Surf, wx * 1.08f, wy * 1.08f, model == 1 ? 0.03f : 0.022f, model, 1.5f, 26);
        if (model == 1)
        {   // the gut has burst: loops of it hang over the belt
            for (int k = 0; k < 5; k++)
            {
                float o = k * 1.7f;
                var c = new Vector3[6];
                for (int i = 0; i < 6; i++) c[i] = Surf(Mathf.Sin(o + i * 1.3f) * wx * 0.75f, 0.02f - i * 0.018f * (k % 2 + 0.7f) + Mathf.Cos(o + i) * 0.012f, 0.004f + 0.008f * (k % 3));
                Tube(mb, ZM.Flesh, c, mb.Seg(14, 4), 0.0125f, 0.0105f, mb.Seg(8, 4), I);
            }
        }
        else
        {   // ribs across the hole, one of them broken
            for (int k = 0; k < 5; k++)
            {
                float y = wY + (k - 2f) * 0.034f, half = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((k - 2f) * 0.034f / wy, 2f))) * wx * 1.25f;
                if (half < 0.015f) continue;
                var c = new Vector3[5];
                for (int i = 0; i < 5; i++) c[i] = Surf(Mathf.Lerp(-half, k == 3 ? half * 0.1f : half, i / 4f), y - wY - (i - 2f) * 0.004f, -0.006f);
                mb.Bit(ZombieSkins.Bit.Bone, 0.3f + 0.12f * k);
                Tube(mb, ZM.Bits, c, mb.Seg(8, 3), 0.0068f, 0.0062f, mb.Seg(8, 4), I);
                mb.uv = null;
            }
        }

        // shirt: hem, neckline, rips over the wounds
        float open = L.openShirt ? 0.42f : 0f;
        bool Gone(float v, float phi)
        {
            float y = Mathf.Lerp(0.565f, L.hem, v), ax = Mathf.Abs(phi);
            if (y < L.hem + 0.018f + 0.05f * Noise(Mathf.Sin(phi) * 5f + model, Mathf.Cos(phi) * 5f, 2f) * (Noise(phi * 1.4f + model, 4f, 0f) > 0.55f ? 1.8f : 0.5f)) return true;
            if (ax < open + 0.12f * Mathf.Clamp01((y - 0.3f) / 0.25f) + 0.1f * Mathf.Clamp01((0.1f - y) / 0.15f) * open * 5f) return true;
            if (y > 0.47f && ax < (y - 0.47f) * 5.2f) return true;                                  // unbuttoned at the neck
            if (InWound(y, phi, 1.35f + 0.25f * Noise(phi * 9f, y * 40f, 1f))) return true;
            float tear = Wound((phi + 0.9f - model * 0.7f) * 0.13f, y - 0.17f - 0.05f * model, 0.012f, 0.06f, 4f + model); if (tear < 1f) return true;
            tear = Wound(Mathf.DeltaAngle(150f + model * 40f, phi * Mathf.Rad2Deg) * 0.0023f, y - 0.36f, 0.05f, 0.014f, 9f + model); return tear < 1f;
        }
        mb.On((int)BoneId.Spine, Share);
        Loft(mb, ZM.Shirt, 44, 48, (v, phi) =>
        {
            float y = Mathf.Lerp(0.565f, L.hem, v), flap = L.openShirt ? 0.016f * Mathf.Exp(-Mathf.Pow((Mathf.Abs(phi) - open - 0.06f) / 0.16f, 2f)) * (1f - v * 0.3f) : 0f;
            return TorsoP(model, y, phi, ShirtLift(model, y, phi) + flap);
        }, 1f, 1f, Gone, true);

        // collar, standing up then folded down
        float gap = L.openShirt ? 0.95f : 0.6f;
        int cs = mb.Seg(26, 8);
        var CP = new Vector3[4, cs + 1]; var CU = new Vector2[4, cs + 1]; var CO = new Vector3[4, cs + 1];
        for (int j = 0; j <= cs; j++)
        {
            float phi = Mathf.Lerp(gap, Mathf.PI * 2f - gap, j / (float)cs), front = Mathf.Clamp01(Mathf.Cos(phi) + 0.3f), wob = 0.004f * Ring(phi, 0f, 3f, 1f, model);
            var b = TorsoP(model, 0.553f - 0.03f * front, phi, 0.006f); var dir = new Vector3(b.x, 0f, b.z + 0.01f).normalized;
            CP[0, j] = b; CP[1, j] = b + Vector3.up * (0.033f + wob) - dir * 0.008f; CP[2, j] = b + Vector3.up * (0.029f + wob) + dir * 0.008f; CP[3, j] = b + Vector3.up * (-0.012f - 0.02f * front) + dir * (0.021f + wob);
            for (int i = 0; i < 4; i++) { CU[i, j] = new Vector2(j / (float)cs, 0.02f + i * 0.03f); CO[i, j] = i < 2 ? -dir : dir + Vector3.up * 0.4f; }
        }
        mb.Grid(ZM.Shirt, CP, CU, CO, null, true);
        if (!L.openShirt && mb.detail > 0.6f)
            for (int i = 0; i < 6; i++)
            {
                if (i == 3) continue; // lost one
                float y = 0.44f - i * 0.082f; if (y < L.hem + 0.04f || InWound(y, 0f, 1.6f)) continue;
                mb.Bit(ZombieSkins.Bit.Button);
                Sphere(mb, ZM.Bits, 8, 4, TRS(TorsoP(model, y, 0.02f, ShirtLift(model, y, 0.02f) + 0.002f), new Vector3(0.006f, 0.006f, 0.0025f)));
                mb.uv = null;
            }
    }

    // ---------------------------------------------------------------- hips and legs
    static void Hips(MB mb, int model)
    {
        var L = Looks[model];
        mb.On((int)BoneId.Hips, p => ((int)BoneId.Spine, 0.75f * Ease(0f, 0.1f, p.y)));
        Loft(mb, ZM.Denim, 12, 32, (v, phi) =>
        {
            float y = Mathf.Lerp(0.075f, -0.135f, v), s = Mathf.Sin(phi), c = Mathf.Cos(phi);
            float t = Ease(0.075f, -0.02f, y), low = Ease(-0.05f, -0.135f, y);
            float w = Mathf.Lerp(0.143f + 0.018f * Mathf.Max(0f, L.belly), 0.166f, t) * (1f - 0.28f * low), d = (c > 0f ? Mathf.Lerp(0.098f + 0.03f * Mathf.Max(0f, L.belly), 0.104f, t) : Mathf.Lerp(0.09f, 0.122f, t)) * (1f - 0.35f * low);
            float r = 1f + 0.05f * Crease(phi, y, 2f, 12f, 2f);
            return new Vector3(w * SPow(s, 0.9f) * r, y, d * SPow(c, 0.9f) * r + 0.008f);
        }, 1f, 0.5f);
        // belt and buckle
        mb.On((int)BoneId.Hips, _ => ((int)BoneId.Spine, 0.45f)).Bit(ZombieSkins.Bit.Leather);
        Loft(mb, ZM.Bits, 4, 32, (v, phi) =>
        {
            float bulge = 0.004f * Mathf.Sin(Mathf.PI * v), w = 0.147f + 0.02f * Mathf.Max(0f, L.belly) + bulge, d = (Mathf.Cos(phi) > 0f ? 0.102f + 0.032f * Mathf.Max(0f, L.belly) : 0.096f) + bulge;
            return new Vector3(w * SPow(Mathf.Sin(phi), 0.9f), Mathf.Lerp(0.062f, 0.026f, v), d * SPow(Mathf.Cos(phi), 0.9f) + 0.008f);
        });
        mb.Bit(ZombieSkins.Bit.Metal);
        float bz = 0.115f + 0.032f * Mathf.Max(0f, L.belly);
        Box(mb, ZM.Bits, TRS(new Vector3(0f, 0.044f, bz), new Vector3(0.046f, 0.036f, 0.006f)));
        mb.Bit(ZombieSkins.Bit.Leather, 0f);
        Box(mb, ZM.Bits, TRS(new Vector3(0f, 0.044f, bz + 0.002f), new Vector3(0.03f, 0.022f, 0.006f)));
    }

    const float ThighLen = 0.44f, ShinLen = 0.43f;
    static readonly float[,] LegK =
    {   // down from the hip, half width, front, back (calf behind, shin in front)
        { 0f, .070f, .072f, .078f }, { 0.12f, .071f, .072f, .074f }, { 0.3f, .058f, .060f, .058f }, { 0.41f, .051f, .054f, .050f }, { 0.45f, .050f, .056f, .049f },
        { 0.5f, .047f, .046f, .052f }, { 0.58f, .049f, .042f, .060f }, { 0.7f, .040f, .038f, .046f }, { 0.82f, .031f, .032f, .035f }, { 0.88f, .032f, .034f, .037f },
    };
    static Vector3 LegP(float d, float phi, float inflate)
    {
        float s = Mathf.Sin(phi), c = Mathf.Cos(phi), w = Curve(LegK, 1, d), z = c > 0f ? Curve(LegK, 2, d) : Curve(LegK, 3, d);
        return new Vector3((w + inflate) * s, -d, (z + inflate) * c);
    }

    static void Leg(MB mb, int model, int s)
    {
        var L = Looks[model];
        int hip = s > 0 ? (int)BoneId.HipR : (int)BoneId.HipL, knee = hip + 1, ankle = hip + 2;
        bool torn = s > 0 ? L.tornLegR : L.tornLegL;
        // weights slide from the thigh to the shin across the knee; the top is shared with the pelvis
        void Strip(ZM m, float from, float to, int rows, int seg, Func<float, float, float> inf, float uvU, float uvV, Func<float, float, bool> skip, bool two)
        {
            float mid = Mathf.Clamp(ThighLen, from, to);
            if (from < mid)
            {
                mb.On(hip, p => p.y > -0.12f ? ((int)BoneId.Hips, 0.6f * Ease(-0.12f, 0.02f, p.y)) : (knee, 0.5f * Ease(-ThighLen + 0.075f, -ThighLen, p.y)));
                Loft(mb, m, Mathf.Max(2, (int)(rows * (mid - from) / (to - from))), seg, (v, phi) => { float d = Mathf.Lerp(from, mid, v); return LegP(d, phi, inf(d, phi)); }, uvU, uvV * (mid - from),
                     skip == null ? null : (Func<float, float, bool>)((v, phi) => skip(Mathf.Lerp(from, mid, v), phi)), two);
            }
            if (to > mid)
            {
                mb.On(knee, p => p.y > -0.08f ? (hip, 0.5f * Ease(-0.075f, 0f, p.y)) : (ankle, 0.5f * Ease(-ShinLen + 0.05f, -ShinLen, p.y)));
                int b0 = mb.U.Count;
                Loft(mb, m, Mathf.Max(2, (int)(rows * (to - mid) / (to - from))), seg, (v, phi) => { float d = Mathf.Lerp(mid, to, v); return LegP(d, phi, inf(d, phi)) + Vector3.up * ThighLen; }, uvU, uvV * (to - mid),
                     skip == null ? null : (Func<float, float, bool>)((v, phi) => skip(Mathf.Lerp(mid, to, v), phi)), two);
                for (int i = b0; i < mb.U.Count; i++) mb.U[i] += new Vector2(0f, uvV * Mathf.Max(0f, mid - from));
            }
        }
        float cuff = torn ? 0.6f : 0.845f;
        if (torn) Strip(ZM.Skin, 0.42f, 0.87f, 16, 18, (d, phi) => 0.0015f * Ring(phi, d, 3f, 20f, s), 1f, 2.2f, null, false);
        Strip(ZM.Denim, -0.02f, cuff, 34, 22, (d, phi) =>
        {
            float kneeF = Mathf.Exp(-Mathf.Pow((d - 0.45f) / 0.07f, 2f)), cuffF = torn ? 0f : Mathf.Clamp01((d - 0.7f) / 0.14f);
            return 0.006f + 0.010f * d + (0.006f + 0.009f * kneeF + 0.012f * cuffF) * Crease(phi, d, 1.8f, 14f + 10f * cuffF, s * 3f + model) + 0.004f * Ring(phi, d, 1.6f, 7f, model + s);
        }, 1f, 1.1f, (d, phi) =>
            d > cuff - (torn ? 0.12f : 0.012f) * Noise(Mathf.Sin(phi) * 4f + s, Mathf.Cos(phi) * 4f, model)
            || Wound(phi * 0.055f - 0.01f * s, d - 0.45f, 0.026f, 0.03f, model + s) < (model == 3 || s > 0 && model == 0 ? 1f : 0f), true);
        if (model == 3 || s > 0 && model == 0) Strip(ZM.Skin, 0.38f, 0.52f, 6, 14, (d, phi) => 0.002f, 1f, 2f, null, false); // bare knee behind the rip
        if (torn)
        {   // shin laid open to the bone
            mb.On(knee);
            Vector3 Surf(float dx, float dy, float inf) => LegP(0.74f - dy, dx / 0.04f + 0.3f * s, inf) + Vector3.up * ThighLen;
            Crater(mb, Surf, 0.021f, 0.062f, 0.011f, 3f + s, 1.5f, 18);
            mb.Bit(ZombieSkins.Bit.Bone, 0.6f);
            Tube(mb, ZM.Bits, new[] { Surf(0f, 0.06f, -0.008f), Surf(0.002f, 0.02f, -0.004f), Surf(-0.001f, -0.02f, -0.004f), Surf(0f, -0.06f, -0.009f) }, mb.Seg(8, 3), 0.0085f, 0.0075f, mb.Seg(8, 4), I);
        }

        // boot: shaft, foot, sole
        mb.On(ankle, p => (knee, 0.6f * Ease(0.04f, 0.12f, p.y))).Bit(ZombieSkins.Bit.Leather, 0.5f + 0.2f * s);
        Loft(mb, ZM.Bits, 7, 18, (v, phi) =>
        {
            float y = Mathf.Lerp(0.118f, -0.02f, v), r = Mathf.Lerp(0.053f, 0.045f, Mathf.Sin(v * Mathf.PI)) + 0.004f * Crease(phi, y, 2f, 30f, s);
            return new Vector3(r * Mathf.Sin(phi) * 0.92f, y, r * Mathf.Cos(phi) * 1.12f + 0.004f);
        }, 1f, 1f, (v, phi) => v < 0.16f && Mathf.Abs(phi) < 0.35f, true);
        Loft(mb, ZM.Bits, 14, 16, (v, phi) =>
        {   // heel to toe; phi runs round the section with 0 at the top
            float z = Mathf.Lerp(-0.072f, 0.182f, v), cap = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(v - 0.5f) * 2f, 7f)));
            float w = (0.037f + 0.016f * Ease(0.2f, 0.72f, v) - 0.010f * Ease(0.8f, 1f, v)) * cap, top = Mathf.Lerp(0.032f, -0.006f, Ease(0.25f, 0.8f, v)) - 0.010f * Ease(0.85f, 1f, v);
            float x = w * SPow(Mathf.Sin(phi), 0.8f), y = Mathf.Cos(phi) > 0f ? Mathf.Lerp(-0.054f, top, SPow(Mathf.Cos(phi), 0.75f) * Mathf.Max(cap, 0.3f)) : -0.054f;
            return new Vector3(x + 0.006f * s * Ease(0.5f, 1f, v), y + 0.0025f * Mathf.Sin(v * 40f) * Mathf.Exp(-Mathf.Pow((v - 0.62f) / 0.09f, 2f)), z);
        });
        mb.Bit(ZombieSkins.Bit.Sole);
        int ss = mb.Seg(20, 8);
        var SP = new Vector3[4, ss + 1]; var SU = new Vector2[4, ss + 1]; var SO = new Vector3[4, ss + 1];
        for (int j = 0; j <= ss; j++)
        {
            float a = j / (float)ss * Mathf.PI * 2f, z = 0.055f + 0.136f * Mathf.Cos(a), k = Mathf.Clamp01((z + 0.08f) / 0.27f);
            float w = 0.043f + 0.015f * Ease(0.2f, 0.72f, k) - 0.006f * Ease(0.85f, 1f, k);
            var rim = new Vector3(w * SPow(Mathf.Sin(a), 0.75f) + 0.006f * s * Ease(0.5f, 1f, k), 0f, z); var mid = new Vector3(0f, 0f, 0.055f);
            float heel = k < 0.36f ? 0f : 0.004f, spring = 0.016f * Mathf.Pow(Mathf.Clamp01((z - 0.11f) / 0.08f), 2f); // toes turn up a little
            SP[0, j] = Vector3.Lerp(mid, rim, 0.8f) + Vector3.up * -0.052f; SP[1, j] = rim + Vector3.up * (-0.053f + spring * 0.6f); SP[2, j] = rim + Vector3.up * (-0.073f + heel + spring); SP[3, j] = mid + Vector3.up * (-0.073f + heel);
            for (int i = 0; i < 4; i++) SO[i, j] = i == 0 ? Vector3.up : i == 1 ? (rim - mid) : Vector3.down;
        }
        mb.Grid(ZM.Bits, SP, SU, SO);
        if (mb.detail > 0.6f)
        {
            mb.Bit(ZombieSkins.Bit.Lace);
            for (int i = 0; i < 5; i++) Box(mb, ZM.Bits, TRS(new Vector3(0f, 0.052f - i * 0.013f, 0.05f + i * i * 0.0034f), new Vector3(-20f - i * 9f, (i % 2 == 0 ? 1f : -1f) * 14f, 0f), new Vector3(0.036f, 0.0045f, 0.004f)));
        }
    }

    // ---------------------------------------------------------------- arms and hands
    const float UpperLen = 0.3f, ForeLen = 0.275f;
    static readonly float[,] ArmK =
    {   // down from the shoulder, half width, depth
        { 0f, .043f, .051f }, { 0.08f, .045f, .049f }, { 0.17f, .041f, .044f }, { 0.27f, .035f, .036f }, { 0.31f, .036f, .037f }, { 0.36f, .038f, .037f }, { 0.46f, .031f, .029f }, { 0.55f, .025f, .020f }, { 0.585f, .026f, .019f },
    };
    static Vector3 ArmP(float d, float phi, float inflate, float thin)
    {
        float w = Curve(ArmK, 1, d) * thin + inflate, z = Curve(ArmK, 2, d) * thin + inflate;
        float cord = 0.0022f * Mathf.Sin(phi * 3f + d * 14f) * (1.4f - thin) * 2f; // tendons
        return new Vector3((w + cord) * Mathf.Sin(phi), -d, (z + cord) * Mathf.Cos(phi) - 0.004f * Mathf.Clamp01(1f - Mathf.Abs(d - 0.3f) / 0.03f) * (Mathf.Cos(phi) < 0f ? 1f : 0f));
    }

    static void Arm(MB mb, int model, int s)
    {
        var L = Looks[model];
        int sh = s > 0 ? (int)BoneId.ShoulderR : (int)BoneId.ShoulderL, el = sh + 1, hand = sh + 2;
        float thin = 1.02f - 0.14f * L.gaunt + 0.1f * Mathf.Max(0f, L.belly), sleeve = s > 0 ? L.sleeveR : L.sleeveL;
        (int, float) ShareU(Vector3 p) => p.y > -0.08f ? ((int)BoneId.Spine, 0.42f * Ease(-0.08f, 0.05f, p.y)) : (el, 0.5f * Ease(-UpperLen + 0.06f, -UpperLen, p.y));
        (int, float) ShareF(Vector3 p) => p.y > -0.07f ? (sh, 0.5f * Ease(-0.06f, 0f, p.y)) : (hand, 0.5f * Ease(-ForeLen + 0.03f, -ForeLen, p.y));

        // which part of the forearm is laid open
        bool gash = s < 0 && model != 3 || s > 0 && model == 3; float gd = 0.42f, gphi = 0.5f * s;
        bool InGash(float d, float phi) => gash && Wound(Mathf.DeltaAngle(gphi * Mathf.Rad2Deg, phi * Mathf.Rad2Deg) * Mathf.Deg2Rad * 0.032f, d - gd, 0.019f, 0.062f, 2f + model) < 1f;

        // the top of the arm: a dome over the joint, leaning in to meet the shoulder
        const float Dome = 0.26f;
        float Down(float v, float round, float len) => v < Dome ? -round * Mathf.Cos(v / Dome * Mathf.PI * 0.5f) : Mathf.Lerp(0f, len, (v - Dome) / (1f - Dome));
        Vector3 Upper(float d, float phi, float round, float inflate, float slim)
        {
            var p = ArmP(Mathf.Max(0f, d), phi, inflate, slim); float k = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Clamp01(-d / round), 2f)));
            return new Vector3(p.x * k - s * 0.034f * Ease(0.05f, -0.045f, d), -d, p.z * k);
        }
        mb.On(sh, ShareU);
        Loft(mb, ZM.Skin, 14, 18, (v, phi) => Upper(Down(v, 0.05f, UpperLen), phi, 0.05f, 0f, thin), 1f, 0.8f);
        mb.On(el, ShareF);
        Loft(mb, ZM.Skin, 13, 18, (v, phi) => { float d = Mathf.Lerp(UpperLen, UpperLen + ForeLen + 0.012f, v); return ArmP(d, phi, 0f, thin) + Vector3.up * UpperLen; }, 1f, 0.8f, (v, phi) => InGash(Mathf.Lerp(UpperLen, UpperLen + ForeLen + 0.012f, v), phi));
        if (gash)
        {
            mb.On(el);
            Vector3 Surf(float dx, float dy, float inf) => ArmP(gd - dy, gphi + dx / 0.032f, inf, thin) + Vector3.up * UpperLen;
            Crater(mb, Surf, 0.021f, 0.066f, 0.012f, 2f + model, 1.45f, 20);
            mb.Bit(ZombieSkins.Bit.Bone, 0.55f);
            Tube(mb, ZM.Bits, new[] { Surf(0.003f, 0.066f, -0.011f), Surf(0.002f, 0.02f, -0.005f), Surf(0f, -0.02f, -0.005f), Surf(-0.002f, -0.066f, -0.011f) }, mb.Seg(8, 3), 0.0066f, 0.0058f, mb.Seg(7, 4), I);
            mb.Bit(ZombieSkins.Bit.Bone, 0.2f);
            Tube(mb, ZM.Bits, new[] { Surf(-0.011f, 0.05f, -0.012f), Surf(-0.011f, 0f, -0.008f), Surf(-0.01f, -0.05f, -0.012f) }, mb.Seg(6, 3), 0.0045f, 0.004f, mb.Seg(6, 4), I);
        }
        if (model == 3 && s > 0)
        {   // sleeve torn off with a mouthful of shoulder
            mb.On(sh, ShareU);
            Vector3 Surf(float dx, float dy, float inf) => ArmP(Mathf.Max(0f, 0.1f - dy), 1.35f + dx / 0.046f, inf, thin);
            Crater(mb, Surf, 0.036f, 0.045f, 0.014f, 6f, 1.4f, 22);
        }

        // sleeve
        bool Rag(float d, float phi) => d > sleeve - 0.055f * Noise(Mathf.Sin(phi) * 3.5f + s, Mathf.Cos(phi) * 3.5f, model + 1f) - (Noise(phi * 1.2f, s, model) > 0.66f ? 0.05f : 0f)
                                        || sleeve > 0.4f && InGash(d, phi) || Wound(Mathf.DeltaAngle(-60f * s, phi * Mathf.Rad2Deg) * 0.0009f, d - 0.17f, 0.015f, 0.035f, s + model * 2f) < 1f;
        float Puff(float d, float phi) => (0.006f + 0.004f * Ease(0f, 0.12f, d)) + 0.012f * Ease(-0.02f, 0.12f, d) * Crease(phi, d, 1.8f, 16f, s * 2f + model) + 0.004f * Ring(phi, d, 1.6f, 9f, 4f) + 0.007f * Mathf.Exp(-Mathf.Pow((d - 0.3f) / 0.06f, 2f)) * Crease(phi, d, 1.4f, 34f, 7f);
        float upTo = Mathf.Min(UpperLen, sleeve);
        int uv0 = mb.U.Count;
        mb.On(sh, ShareU);
        Loft(mb, ZM.Shirt, Mathf.Max(9, (int)(upTo * 70f)), 20, (v, phi) => { float d = Down(v, 0.058f, upTo); return Upper(d, phi, 0.058f, Puff(d, phi), 1.02f); },
             0.6f, upTo * 1.6f, (v, phi) => Rag(Down(v, 0.058f, upTo), phi), true);
        if (sleeve > UpperLen)
        {
            mb.On(el, ShareF);
            Loft(mb, ZM.Shirt, Mathf.Max(4, (int)((sleeve - UpperLen) * 60f)), 20, (v, phi) => { float d = Mathf.Lerp(UpperLen, sleeve, v); return ArmP(d, phi, Puff(d, phi), 1.02f) + Vector3.up * UpperLen; }, 0.6f, (sleeve - UpperLen) * 1.6f, (v, phi) => Rag(Mathf.Lerp(UpperLen, sleeve, v), phi), true);
        }
        for (int i = uv0; i < mb.U.Count; i++) mb.U[i] += new Vector2(s > 0 ? 0.62f : 0.78f, 0.3f); // a different part of the cloth than the blood down the front

        // palm: flat, wider at the knuckles, heel of the thumb
        mb.On(hand, p => (el, 0.45f * Ease(-0.022f, 0.005f, p.y)));
        Loft(mb, ZM.Skin, 9, 14, (v, phi) =>
        {
            float d = Mathf.Lerp(-0.006f, 0.09f, v), k = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Clamp01((v - 0.86f) / 0.14f), 2f)));
            float w = Mathf.Lerp(0.025f, 0.038f, Ease(0f, 0.6f, v)) * Mathf.Max(k, 0.1f), t = Mathf.Lerp(0.017f, 0.0125f, v) * Mathf.Max(k, 0.1f);
            float x = w * SPow(Mathf.Sin(phi), 0.8f), thumb = 0.008f * Mathf.Clamp01(-x * s / 0.03f) * Mathf.Sin(Mathf.Clamp01(v * 1.4f) * Mathf.PI);
            float knuckle = Mathf.Cos(phi) < 0f ? 0.0035f * Mathf.Exp(-Mathf.Pow((v - 0.84f) / 0.08f, 2f)) * (0.5f + 0.5f * Mathf.Cos(x * 380f)) : 0f;
            return new Vector3(x - thumb * s, -d, t * Mathf.Cos(phi) * (1f + thumb * 40f) - knuckle);
        }, 0.6f, 0.35f);
    }

    static readonly float[] SegK = { 0.45f, 0.32f, 0.26f };
    static float[] FingerLen(int i) => new[] { 0.040f, 0.046f, 0.043f, 0.034f };
    static void Finger(MB mb, int bone, float len, float r, bool tip)
    {
        mb.On(bone);
        Loft(mb, ZM.Skin, tip ? 6 : 5, 8, (v, phi) =>
        {
            float d = Mathf.Lerp(-r * 0.7f, len + (tip ? r * 0.7f : r * 0.4f), v), e = tip ? Mathf.Clamp01((v - 0.6f) / 0.4f) : Mathf.Clamp01((v - 0.85f) / 0.15f), b = Mathf.Clamp01((0.14f - v) / 0.14f);
            float k = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Max(e * e, b * b) * 0.97f)) * r * (1f + 0.12f * Mathf.Exp(-Mathf.Pow(d / (r * 0.9f), 2f)) - 0.1f * v);
            return new Vector3(k * Mathf.Sin(phi), -d, k * Mathf.Cos(phi) * 0.94f);
        }, 0.3f, 0.12f);
        if (!tip || mb.detail < 0.6f) return;
        // long, split, dirty nail on the back of the finger
        mb.Bit(ZombieSkins.Bit.Nail);
        Box(mb, ZM.Bits, TRS(new Vector3(0f, -len * 0.86f, -r * 0.72f), new Vector3(10f, 0f, 0f), new Vector3(r * 1.35f, len * 0.95f, r * 0.34f)));
    }

    // ---------------------------------------------------------------- head
    // The surface is described by height y and angle phi (0 = straight ahead): an egg-shaped skull narrowing to the jaw,
    // with the features pushed out of or into the front.
    static readonly float[,] HeadK =
    {   // y, half width, front, back
        { -0.118f, .012f, .052f, -.034f }, { -0.112f, .030f, .068f, -.020f }, { -0.1f, .043f, .076f, .000f }, { -0.085f, .051f, .079f, .022f }, { -0.066f, .058f, .081f, .048f },
        { -0.045f, .064f, .083f, .072f }, { -0.02f, .069f, .086f, .090f }, { 0.01f, .073f, .087f, .098f }, { 0.045f, .0755f, .088f, .101f },
    };
    const float HeadTop = 0.118f, Crown = 0.045f, MouthY = -0.053f, MouthPhi = 0.44f;

    static float Warp(float a) => a - 0.45f * Mathf.Sin(a); // more of the mesh and texture goes to the face
    /// <summary>Face texture position to head space: x, y in metres, front = 1 facing forward, -1 at the back.</summary>
    public static void FaceAt(float u, float v, out float x, out float y, out float front)
    {
        float phi = Warp((u - 0.5f) * Mathf.PI * 2f);
        y = 0.12f - v * 0.24f;
        HeadSection(y, out float w, out _, out _);
        x = w * Mathf.Sin(phi); front = Mathf.Cos(phi);
    }
    /// <summary>The other way round, for points on the front of the face.</summary>
    public static void FaceUV(float x, float y, out float u, out float v)
    {
        HeadSection(y, out float w, out _, out _);
        float phi = Mathf.Asin(Mathf.Clamp(x / w, -1f, 1f)), a = phi;
        for (int i = 0; i < 6; i++) a -= (Warp(a) - phi) / (1f - 0.45f * Mathf.Cos(a));
        u = a / (Mathf.PI * 2f) + 0.5f; v = (0.12f - y) / 0.24f;
    }
    static void HeadSection(float y, out float w, out float f, out float b)
    {
        float k = y > Crown ? Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Min(1f, (y - Crown) / (HeadTop - Crown)), 2.2f))) : 1f;
        w = Mathf.Max(0.0004f, Curve(HeadK, 1, y) * k); f = Curve(HeadK, 2, y) * k; b = Curve(HeadK, 3, y) * k;
    }

    static Vector3 HeadP(int model, float y, float phi, float inflate = 0f)
    {
        var L = Looks[model];
        HeadSection(y, out float w, out float f, out float b);
        float s = Mathf.Sin(phi), c = Mathf.Cos(phi), x = w * SPow(s, 0.94f), z = c > 0f ? f * SPow(c, 0.9f) : b * c, ax = Mathf.Abs(x);
        float r = 0f, dz = 0f; // outward and forward
        if (c > 0f)
        {
            dz += 0.0085f * G(ax, y, 0.028f, 0.031f, 0.021f, 0.0085f) + 0.004f * G(ax, y, 0f, 0.034f, 0.012f, 0.010f);      // brow
            dz -= 0.0205f * G(ax, y, 0.031f, 0.009f, 0.0155f, 0.0125f);                                                       // sockets
            if (L.noNose) dz += 0.007f * G(ax, y, 0f, 0.008f, 0.008f, 0.014f) - 0.014f * G(ax, y, 0f, -0.019f, 0.0085f, 0.014f);
            else dz += 0.0125f * G(ax, y, 0f, 0.002f, 0.0072f, 0.021f) + 0.0195f * G(ax, y, 0f, -0.0195f, 0.0092f, 0.0095f) + 0.0075f * G(ax, y, 0.0115f, -0.0235f, 0.0058f, 0.0055f);
            dz -= 0.004f * G(ax, y, 0f, -0.035f, 0.005f, 0.006f);
            dz += 0.0055f * G(ax, y, 0f, -0.0455f, 0.020f, 0.0062f) + 0.0055f * G(ax, y, 0f, -0.0605f, 0.017f, 0.0058f);     // lips
            dz -= 0.0065f * Mathf.Exp(-Mathf.Pow((y - MouthY) / 0.0032f, 2f)) * Ease(MouthPhi + 0.12f, 0.1f, Mathf.Abs(phi)); // rolled in at the seam
            dz -= 0.0045f * G(ax, y, 0f, -0.074f, 0.018f, 0.0068f);
            dz += 0.0085f * G(ax, y, 0f, -0.096f, 0.016f, 0.012f);                                                            // chin
            r += 0.008f * G(ax, y, 0.050f, -0.010f, 0.014f, 0.0095f);                                                         // cheekbones
            r -= (0.007f + 0.008f * L.gaunt) * (1f - 0.7f * Mathf.Max(0f, L.belly)) * G(ax, y, 0.050f, -0.044f, 0.016f, 0.020f); // hollow cheeks
            r += 0.007f * Mathf.Max(0f, L.belly) * G(ax, y, 0.045f, -0.06f, 0.02f, 0.022f);                                   // jowls
        }
        r -= 0.0055f * Mathf.Exp(-Mathf.Pow((y - 0.026f) / 0.02f, 2f)) * Mathf.Exp(-Mathf.Pow((Mathf.Abs(phi) - 1.15f) / 0.3f, 2f));   // temples
        r += 0.0022f * Ring(phi, y, 2f, 26f, 11f + model) + 0.0012f * Ring(phi, y, 5f, 60f, 3f);
        float up = y > Crown ? (y - Crown) / ((HeadTop - Crown) * (HeadTop - Crown)) : 0f, zz = c > 0f ? f : Mathf.Max(0.02f, Mathf.Abs(b));
        var n = new Vector3(x / (w * w + 1e-6f), up, z / (zz * zz + 1e-6f)).normalized;
        return new Vector3(x, y, z + dz) + n * (r + inflate);
    }

    /// <summary>How much hair grows here, 0 to 1 (also where the face texture paints stubble).</summary>
    public static float Scalp(int model, float x, float y, float front)
    {
        float line = front > 0.1f ? Mathf.Lerp(0.02f, model == 2 ? 0.066f : 0.074f, Mathf.Clamp01((front - 0.1f) * 1.6f)) : Mathf.Lerp(0.02f, -0.045f, Mathf.Clamp01((0.1f - front) * 2.2f));
        float k = Ease(line - 0.004f, line + 0.008f, y);
        float patch = Noise(x * 34f + model * 3f, y * 34f, front * 2.2f);
        if (model == 0) k *= Ease(0.36f, 0.5f, patch);
        if (model == 1) k *= 1f - Ease(0.035f, 0.055f, y);                                                        // only a fringe
        if (model == 3) k *= Ease(0.4f, 0.55f, patch) * Ease(1f, 1.5f, Wound(x - 0.026f, y - 0.088f, 0.03f, 0.03f, 5f) + (front < 0.2f ? 1f : 0f));
        return k;
    }

    static readonly Vector3 EyeR = new Vector3(0.0315f, 0.0085f, 0.0605f), EyeL = new Vector3(-0.0315f, 0.0075f, 0.0605f);
    const float EyeRadius = 0.0128f;

    static float HeadY(float t, out bool lower)
    {   // rows crowd toward the face; one lands exactly on the mouth, twice (upper and lower lip)
        lower = t > 0.7f;
        if (t < 0.18f) return Crown + (HeadTop - Crown) * Mathf.Cos(t / 0.18f * Mathf.PI * 0.5f);
        if (t <= 0.7f) return Mathf.Lerp(Crown, MouthY, (t - 0.18f) / 0.52f);
        return Mathf.Lerp(MouthY, -0.118f, (t - 0.7f) / 0.3f);
    }

    static void Head(MB mb, int model)
    {
        var L = Looks[model];
        int seg = mb.Seg(60, 14), nu = mb.Seg(42, 9), nl = mb.Seg(15, 4), head = (int)BoneId.Head, jaw = (int)BoneId.Jaw;

        // a hole in the left cheek shows the back teeth; a missing scalp shows bone
        bool cheek = model == 2 || model == 3; const float cx = -0.047f, cy = -0.044f;
        bool scalp = model == 3;
        float CheekD(Vector3 p) => cheek && p.z > 0f && p.x < 0f ? Wound(p.x - cx, p.y - cy, 0.016f, 0.012f, 3f + model) : 9f;

        for (int half = 0; half < 2; half++)
        {
            int rows = half == 0 ? nu : nl;
            var P = new Vector3[rows + 1, seg + 1]; var UV = new Vector2[rows + 1, seg + 1]; var O = new Vector3[rows + 1, seg + 1]; var W = new (int, float)[rows + 1, seg + 1];
            for (int i = 0; i <= rows; i++)
            {
                float y = half == 0 ? HeadY(i / (float)rows * 0.7f, out _) : HeadY(0.7f + i / (float)rows * 0.3f + (i == 0 ? 1e-5f : 0f), out _);
                if (half == 0 && i == rows || half == 1 && i == 0) y = MouthY;
                for (int j = 0; j <= seg; j++)
                {
                    float phi = Warp(((j % seg) / (float)seg * 2f - 1f) * Mathf.PI), ap = Mathf.Abs(phi);
                    var p = HeadP(model, y, phi);
                    float fwd = Ease(-0.02f, 0.035f, p.z), corner = Ease(MouthPhi - 0.17f, MouthPhi, ap);
                    // the jaw carries the lower lip and chin; the cheek stretches between
                    float w = half == 1 ? Mathf.Lerp(Mathf.Lerp(1f, 0.5f, corner), 1f, Ease(0f, 0.014f, MouthY - y)) * fwd
                                        : 0.5f * corner * fwd * Mathf.Exp(-(y - MouthY) / 0.015f);
                    P[i, j] = p; W[i, j] = (jaw, w); UV[i, j] = new Vector2(j / (float)seg, (0.12f - y) / 0.24f);
                    O[i, j] = new Vector3(p.x, y > Crown ? (y - Crown) * 1.2f : y < -0.105f ? -0.05f : 0f, p.z + 0.004f).normalized;
                }
            }
            mb.On(head);
            mb.Grid(ZM.Face, P, UV, O, (i, j) => CheekD((P[i, j] + P[i + 1, j + 1]) * 0.5f) < 1f || scalp && Wound((P[i, j].x + P[i + 1, j + 1].x) * 0.5f - 0.026f, (P[i, j].y + P[i + 1, j + 1].y) * 0.5f - 0.088f, 0.03f, 0.03f, 5f) < 0.92f && P[i, j].z > 0f, false, W);
        }

        // inside of the mouth: a dark bag from the upper lip back to the throat and out to the lower lip
        {
            int n = mb.Seg(12, 4), rows = 6;
            var P = new Vector3[rows + 1, n + 1]; var UV = new Vector2[rows + 1, n + 1]; var O = new Vector3[rows + 1, n + 1]; var W = new (int, float)[rows + 1, n + 1];
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= n; j++)
                {
                    float k = i / (float)rows, phi = Mathf.Lerp(-MouthPhi - 0.05f, MouthPhi + 0.05f, j / (float)n), side = 1f - Mathf.Pow(Mathf.Abs(j / (float)n * 2f - 1f), 3f);
                    var p = HeadP(model, MouthY + (0.5f - k) * 0.004f, phi, -0.0012f); p.z -= 0.058f * Mathf.Sin(k * Mathf.PI) * side; p.y += 0.012f * Mathf.Cos(k * Mathf.PI) * Mathf.Sin(k * Mathf.PI) * 2f * side;
                    P[i, j] = p; O[i, j] = Vector3.forward; W[i, j] = (jaw, Mathf.Lerp(0f, 1f, k) * Mathf.Lerp(1f, 0.5f, 1f - side));
                }
            mb.On(head).Bit(ZombieSkins.Bit.Cavity);
            mb.Grid(ZM.Bits, P, UV, O, null, false, W);
        }

        Teeth(mb, model, true);
        Teeth(mb, model, false);
        // tongue
        mb.On(jaw).Bit(ZombieSkins.Bit.Gum, 0.3f);
        Sphere(mb, ZM.Bits, mb.Seg(10, 5), mb.Seg(7, 4), TRS(HeadP(model, -0.063f, 0f, -0.034f) - JawAt, new Vector3(-12f, 6f, 0f), new Vector3(0.0145f, 0.0045f, 0.026f)));

        // cheek hole: raw edge, teeth behind it
        if (cheek)
        {
            mb.On(head, p => (jaw, 0.25f));
            Vector3 Surf(float dx, float dy, float inf) { HeadSection(cy + dy, out float w, out _, out _); return HeadP(model, cy + dy, Mathf.Asin(Mathf.Clamp((cx + dx) / w, -0.99f, 0.99f)), inf); }
            Crater(mb, Surf, 0.0168f, 0.0125f, 0.013f, 3f + model, 1.4f, 20);
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 2; k++)
                {
                    mb.Bit(i == 2 && k == 1 ? ZombieSkins.Bit.RotTooth : ZombieSkins.Bit.Tooth, 0.2f + 0.2f * i);
                    var p = Surf(-0.0095f + i * 0.0062f, k == 0 ? 0.0042f : -0.0044f, -0.0075f);
                    Sphere(mb, ZM.Bits, mb.Seg(7, 4), mb.Seg(5, 3), TRS(p, new Vector3(0f, -50f, 0f), new Vector3(0.0034f, 0.0046f, 0.0034f)));
                }
        }
        if (scalp)
        {
            mb.On(head);
            Vector3 Surf(float dx, float dy, float inf) { float y = Mathf.Min(0.116f, 0.088f + dy); HeadSection(y, out float w, out _, out _); return HeadP(model, y, Mathf.Asin(Mathf.Clamp((0.026f + dx) / w, -0.98f, 0.98f)), inf); }
            Crater(mb, Surf, 0.03f, 0.03f, 0.003f, 5f, 1.35f, 26);
            mb.Bit(ZombieSkins.Bit.Bone, 0.85f);
            int n = mb.Seg(16, 7), rows = mb.Seg(5, 2);
            var P = new Vector3[rows + 1, n + 1]; var UV = new Vector2[rows + 1, n + 1]; var O = new Vector3[rows + 1, n + 1];
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= n; j++)
                {
                    float a = (j % n) / (float)n * Mathf.PI * 2f, k = i / (float)rows * 0.0235f * (0.85f + 0.3f * Noise(Mathf.Cos(a) * 2f, Mathf.Sin(a) * 2f, 8f));
                    P[i, j] = Surf(Mathf.Cos(a) * k, Mathf.Sin(a) * k, i == rows ? -0.003f : 0.0004f); O[i, j] = (P[i, j] - new Vector3(0f, 0.02f, 0f)).normalized;
                }
            mb.Grid(ZM.Bits, P, UV, O);
        }

        // ears; one is torn on some of them
        for (int s = -1; s <= 1; s += 2)
        {
            bool torn = s < 0 && model != 1;
            mb.On(head); mb.uv = new Vector2(s > 0 ? 0.3f : 0.7f, 0.86f);
            var e = TRS(HeadP(model, -0.008f, s * 1.68f, 0.003f), new Vector3(0f, s * -24f, s * -6f), Vector3.one);
            Sphere(mb, ZM.Skin, mb.Seg(12, 6), mb.Seg(8, 4), e * TRS(Vector3.zero, new Vector3(0.0055f, torn ? 0.018f : 0.027f, 0.0165f)), null, 0.002f, 90f);
            if (mb.detail > 0.6f) Torus(mb, ZM.Skin, 0.0148f, 0.0034f, 0.4f, torn ? 2.6f : 4.6f, 14, 6, e * TRS(new Vector3(s * 0.004f, torn ? -0.003f : 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(torn ? 1f : 1.6f, 1f, 1f)));
            if (torn) Sphere(mb, ZM.Flesh, mb.Seg(8, 5), mb.Seg(6, 4), e * TRS(new Vector3(s * 0.001f, 0.013f, 0.002f), new Vector3(0.0065f, 0.0055f, 0.011f)), null, 0.002f, 200f);
        }

        // lids: heavy and bruised, the left one half shut
        for (int s = -1; s <= 1; s += 2)
        {
            mb.On(head);
            var eye = s > 0 ? EyeR : EyeL; FaceUV(s * 0.031f, 0.012f, out float lu, out float lv); mb.uv = new Vector2(lu, lv);
            Sphere(mb, ZM.Face, mb.Seg(18, 8), mb.Seg(7, 3), TRS(eye, new Vector3(s > 0 ? -17f : -7f, 0f, s * -9f), Vector3.one * (EyeRadius * 1.11f)), null, 0.0006f, 200f, 1f, 0f, Mathf.PI * 0.5f, 0f, 0f);
            Sphere(mb, ZM.Face, mb.Seg(18, 8), mb.Seg(6, 3), TRS(eye, new Vector3(196f, 0f, s * -4f), Vector3.one * (EyeRadius * 1.1f)), null, 0.0006f, 200f, 2f, 0f, Mathf.PI * 0.5f, 0f, 0f);
        }

        Hair(mb, model);
    }

    static readonly Vector3 JawAt = new Vector3(0f, -0.05f, -0.022f);

    static void Teeth(MB mb, int model, bool upper)
    {
        int bone = upper ? (int)BoneId.Head : (int)BoneId.Jaw, n = 12;
        var rng = new System.Random((upper ? 31 : 32) + model * 5);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        var shift = upper ? Vector3.zero : -JawAt; float y = upper ? -0.0425f : -0.0665f, dir = upper ? -1f : 1f;
        // gum
        var gum = new Vector3[7];
        for (int i = 0; i < 7; i++) gum[i] = HeadP(model, y, Mathf.Lerp(-0.5f, 0.5f, i / 6f), -0.0105f) + shift;
        mb.On(bone).Bit(ZombieSkins.Bit.Gum);
        Tube(mb, ZM.Bits, gum, mb.Seg(12, 5), 0.0056f, 0.0056f, mb.Seg(7, 4), I);
        if (mb.detail < 0.6f) n = 6;
        for (int i = 0; i < n; i++)
        {
            if (rng.NextDouble() < (upper ? 0.1 : 0.2)) { R(0f, 1f); continue; }
            float phi = Mathf.Lerp(-0.42f, 0.42f, (i + 0.5f) / n), h = R(0.0085f, 0.0135f) * (i == 2 || i == n - 3 ? 1.2f : 1f), w = 0.0031f * (12f / n);
            var at = HeadP(model, y, phi, -0.0088f) + shift;
            mb.Bit(rng.NextDouble() < 0.22 ? ZombieSkins.Bit.RotTooth : ZombieSkins.Bit.Tooth, R(0f, 1f));
            var m = TRS(at, new Vector3(R(-12f, 12f), phi * Mathf.Rad2Deg, R(-13f, 13f)), Vector3.one);
            Loft(mb, ZM.Bits, 4, 7, (v, a) =>
            {
                float k = v < 0.99f ? Mathf.Lerp(1f, 0.72f, v) : 0.2f;
                return m.MultiplyPoint3x4(new Vector3(w * k * SPow(Mathf.Sin(a), 0.7f), dir * h * v, w * 0.72f * k * SPow(Mathf.Cos(a), 0.7f)));
            });
        }
    }

    /// <summary>Greasy locks that hang over the skull instead of standing off it.</summary>
    static void Hair(MB mb, int model)
    {
        int locks = model == 1 ? 90 : model == 2 ? 300 : model == 3 ? 130 : 210;
        float longest = model == 2 ? 0.27f : model == 0 ? 0.13f : 0.06f, fat = 1f;
        if (mb.detail < 0.6f) { locks /= 5; fat = 2.2f; }
        var shade = model == 0 ? ZombieSkins.Bit.HairBrown : model == 1 ? ZombieSkins.Bit.HairGrey : model == 2 ? ZombieSkins.Bit.HairBlack : ZombieSkins.Bit.HairAsh;
        var rng = new System.Random(77 + model);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        for (int k = 0, tries = 0; k < locks && tries < 6000; tries++)
        {
            float phi = R(-Mathf.PI, Mathf.PI), y = Mathf.Lerp(-0.045f, 0.1165f, Mathf.Sqrt(R(0f, 1f)));
            HeadSection(y, out float w, out _, out _);
            if (Scalp(model, w * Mathf.Sin(phi), y, Mathf.Cos(phi)) < 0.45f) continue;
            k++;
            // slides down the skull, combed back off the forehead, then hangs free
            float len = longest * R(0.45f, 1f) * (Mathf.Cos(phi) > 0.45f ? 0.75f : 1f), step = len / 5f, sweep = Mathf.Sign(phi) * R(0.02f, 0.2f), lift = R(0.0015f, 0.006f);
            var c = new Vector3[6];
            c[0] = HeadP(model, y, phi, -0.001f);
            float cyy = y, cp = phi; bool free = false; var fall = Vector3.zero;
            for (int i = 1; i < 6; i++)
            {
                if (!free)
                {
                    HeadSection(cyy, out float cw, out _, out _);
                    float steep = Mathf.Clamp(cw / 0.075f, 0.25f, 1f);
                    cyy -= step * steep; cp += sweep * (1.3f - steep) + (Mathf.Cos(cp) > 0.35f ? Mathf.Sign(cp) * 0.16f : 0f);
                    free = cyy < (Mathf.Cos(cp) > 0f ? -0.01f : -0.04f);
                    c[i] = HeadP(model, Mathf.Max(cyy, -0.06f), cp, lift + 0.002f * i);
                    fall = new Vector3(c[i].x, 0f, c[i].z).normalized * R(0.001f, 0.008f) + new Vector3(R(-0.004f, 0.004f), 0f, R(-0.004f, 0.004f));
                }
                else c[i] = c[i - 1] + Vector3.down * step + fall + new Vector3(R(-0.003f, 0.003f), 0f, R(-0.003f, 0.003f));
            }
            // long hair stays hanging down the back when the head drops forward
            mb.On((int)BoneId.Head, p => ((int)BoneId.Spine, 0.9f * Ease(-0.02f, -0.17f, p.y))).Bit(shade, R(0f, 1f));
            Tube(mb, ZM.Bits, c, mb.detail < 0.6f ? 4 : model == 2 ? 9 : 7, R(0.0022f, 0.0042f) * fat, 0.0005f, 3, I);
        }
    }

    static void Neck(MB mb, int model)
    {
        mb.On((int)BoneId.Neck, p => p.y < 0.045f ? ((int)BoneId.Spine, 0.75f * (1f - Ease(-0.03f, 0.045f, p.y))) : ((int)BoneId.Head, 0.85f * Ease(0.06f, 0.15f, p.y)));
        float fat = 1f + 0.16f * Mathf.Max(0f, Looks[model].belly);
        Loft(mb, ZM.Skin, 12, 26, (v, phi) =>
        {
            float y = Mathf.Lerp(-0.045f, 0.155f, v), c = Mathf.Cos(phi), r = (Mathf.Lerp(0.058f, 0.049f, Ease(-0.045f, 0.05f, y)) + 0.03f * Mathf.Pow(Mathf.Clamp01((0.005f - y) / 0.05f), 2f)) * fat;
            float tendon = 0.0065f * Mathf.Exp(-Mathf.Pow((Mathf.Abs(phi) - Mathf.Lerp(0.25f, 0.95f, v)) / 0.17f, 2f)), apple = 0.006f * Mathf.Exp(-Mathf.Pow(phi / 0.2f, 2f)) * Mathf.Exp(-Mathf.Pow((v - 0.55f) / 0.13f, 2f));
            r += tendon + apple + 0.0015f * Ring(phi, y, 3f, 30f, model);
            var p = new Vector3(r * Mathf.Sin(phi), y, r * c * 0.98f - 0.006f - 0.012f * v);
            if (y < 0.02f)
            {   // it spreads into the shoulders, but only where there is chest over it: never out through the shirt
                var q = TorsoP(model, 0.57f + y, phi, -0.004f); float a = new Vector2(p.x, p.z + 0.006f).magnitude, b = new Vector2(q.x, q.z + 0.006f).magnitude, k = Mathf.Lerp(1f, Mathf.Min(1f, b / a), Ease(0.02f, -0.012f, y));
                p.x *= k; p.z = (p.z + 0.006f) * k - 0.006f;
            }
            return p;
        }, 1.2f, 0.4f);
    }

    static void EyeBall(MB mb, int bone)
    {
        mb.On(bone);
        // the texture's middle is the iris: map the front of the ball flat onto it
        int b0 = mb.U.Count;
        Sphere(mb, ZM.Eye, mb.Seg(18, 8), mb.Seg(14, 6), TRS(Vector3.zero, new Vector3(EyeRadius, EyeRadius, EyeRadius)));
        for (int i = b0; i < mb.U.Count; i++)
        {
            var p = (mb.V[i] - mb.rest[bone]) / EyeRadius; float ang = Mathf.Acos(Mathf.Clamp(p.z, -1f, 1f)) / Mathf.PI, l = Mathf.Sqrt(p.x * p.x + p.y * p.y) + 1e-5f;
            mb.U[i] = new Vector2(0.5f + p.x / l * ang * 0.98f, 0.5f + p.y / l * ang * 0.98f);
        }
    }

    // ---------------------------------------------------------------- rig assembly
    /// <summary>Bones in skinning order. Fingers follow after these.</summary>
    enum BoneId { Hips, Spine, Neck, Head, Jaw, EyeA, EyeB, ShoulderR, ElbowR, HandR, ShoulderL, ElbowL, HandL, HipR, KneeR, AnkleR, HipL, KneeL, AnkleL, Count }

    static Transform Bone(string name, Transform parent, Vector3 pos, List<Transform> all)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        all.Add(go.transform);
        return go.transform;
    }

    static readonly Mesh[] nearMesh = new Mesh[ZombieSkins.Models], farMesh = new Mesh[ZombieSkins.Models];

    /// <summary>Submesh indices of the eye materials (for the telegraph glow).</summary>
    public static readonly int[] EyeSubmeshes = { (int)ZM.Eye };

    /// <summary>Sculpts one body (no Unity objects touched, so it can run on any thread).</summary>
    static MB Body(Vector3[] rest, int model, float detail)
    {
        var mb = new MB { rest = rest, detail = detail };
        Torso(mb, model); Hips(mb, model); Neck(mb, model); Head(mb, model);
        EyeBall(mb, (int)BoneId.EyeA); EyeBall(mb, (int)BoneId.EyeB);
        int f = (int)BoneId.Count;
        for (int s = 1; s >= -1; s -= 2)
        {
            Arm(mb, model, s); Leg(mb, model, s);
            for (int i = 0; i < 4; i++) for (int k = 0; k < 3; k++) Finger(mb, f++, FingerLen(i)[i] * SegK[k], 0.0088f - 0.0011f * k - (i == 3 ? 0.001f : 0f), k == 2);
            Finger(mb, f++, 0.034f, 0.0102f, false);
            Finger(mb, f++, 0.028f, 0.0088f, true);
        }
        return mb;
    }

    /// <summary>Re-dresses a zombie for a new variant: body, face, clothes.</summary>
    public static void SetVariant(ZombieRig rig, int variant)
    {
        int m = ZombieSkins.ModelOf(variant);
        bool wasFar = rig.far && rig.skin.sharedMesh == rig.far;
        rig.near = nearMesh[m]; rig.far = farMesh[m];
        rig.skin.sharedMesh = wasFar ? rig.far : rig.near;
        rig.skin.sharedMaterials = ZombieSkins.For(variant);
    }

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

    /// <summary>Paints and sculpts all four bodies ahead of time, so the first zombies don't cause a hitch mid-game.</summary>
    public static void Prewarm()
    {
        if (nearMesh[0]) return;
        ZombieSkins.Ensure();
        var tmp = new GameObject("ZombieRest");
        var bones = new List<Transform>();
        Skeleton(tmp.transform, new ZombieRig(), bones);
        var rest = new Vector3[bones.Count];
        var poses = new Matrix4x4[bones.Count];
        for (int i = 0; i < bones.Count; i++) { rest[i] = bones[i].position; poses[i] = Matrix4x4.Translate(-rest[i]); } // unrotated at rest
        UnityEngine.Object.Destroy(tmp);

        var made = new MB[ZombieSkins.Models * 2];
        var jobs = new Action[made.Length];
        for (int i = 0; i < jobs.Length; i++) { int k = i; jobs[i] = () => made[k] = Body(rest, k / 2, k % 2 == 0 ? 1f : 0.36f); }
        ZombieSkins.InParallel(jobs);
        for (int m = 0; m < ZombieSkins.Models; m++)
        {
            nearMesh[m] = made[m * 2].Build("Zombie" + m, poses);
            farMesh[m] = made[m * 2 + 1].Build("ZombieFar" + m, poses);
            geo[m] = new RestGeo(made[m * 2]);
        }
    }

    // ---------------------------------------------------------------- where a limb came off
    static readonly Mesh[] stumps = new Mesh[3];
    /// <summary>Submeshes of a stump, in this order.</summary>
    public static Material[] StumpMaterials => new[] { ZombieSkins.FleshMaterial, ZombieSkins.BitsMaterial };

    /// <summary>A torn-off end, one unit in radius, pointing down (-y): raw muscle, hanging shreds, a splintered bone.</summary>
    public static Mesh Stump(int kind)
    {
        kind %= stumps.Length;
        if (stumps[kind]) return stumps[kind];
        var mb = new MB();
        var rng = new System.Random(kind * 17 + 3);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        Loft(mb, ZM.Flesh, 9, 18, (v, phi) =>
        {
            float r = Mathf.Cos(v * Mathf.PI * 0.5f), rag = Ring(phi, v * 2f, 2.6f, 2f, kind * 7f);
            return new Vector3(Mathf.Sin(phi) * r * (1.02f + 0.12f * rag), 0.25f - 0.75f * Mathf.Sin(v * Mathf.PI * 0.5f) * (0.7f + 0.45f * rag) + 0.16f * v, Mathf.Cos(phi) * r * (1.02f + 0.12f * rag));
        }, 1f, 0.6f);
        for (int i = 0; i < 9; i++)
        {   // shreds of skin and sinew
            float a = R(0f, 6.28f), len = R(0.5f, 1.5f), x = Mathf.Sin(a), z = Mathf.Cos(a), rr = R(0.55f, 0.95f);
            Tube(mb, ZM.Flesh, new[] { new Vector3(x * rr, -0.1f, z * rr), new Vector3(x * (rr + 0.08f), -0.1f - len * 0.4f, z * (rr + 0.08f)), new Vector3(x * rr * R(0.6f, 1f), -0.1f - len, z * rr * R(0.6f, 1f)) }, 5, R(0.09f, 0.2f), 0.02f, 5, I);
        }
        // snapped bone, dark in the middle
        float lean = R(-0.12f, 0.12f), end = -R(0.95f, 1.35f);
        mb.Bit(ZombieSkins.Bit.Bone, 0.75f);
        Loft(mb, ZM.Bits, 4, 12, (v, phi) =>
        {
            float jag = v > 0.99f ? 0.3f * Noise(phi * 3f + 9f, kind, 1f) : 0f, r = 0.27f + 0.03f * Mathf.Sin(phi * 2f);
            return new Vector3(Mathf.Sin(phi) * r + lean * v, Mathf.Lerp(-0.2f, end, v) + jag, Mathf.Cos(phi) * r);
        });
        mb.Bit(ZombieSkins.Bit.Cavity);
        Sphere(mb, ZM.Bits, 10, 5, TRS(new Vector3(lean, end + 0.26f, 0f), new Vector3(0.24f, 0.1f, 0.24f)));
        return stumps[kind] = mb.Build("Stump" + kind, null, new[] { ZM.Flesh, ZM.Bits });
    }

    // ---------------------------------------------------------------- where a shot meets the body
    /// <summary>The near mesh, kept for finding the exact spot a bullet hits (hitboxes are only rough capsules).</summary>
    class RestGeo
    {
        readonly Vector3[] v, rest;
        readonly Dictionary<int, List<int>> byBone = new Dictionary<int, List<int>>(); // triangles by the bone they mostly follow
        public RestGeo(MB mb)
        {
            v = mb.V.ToArray(); rest = mb.rest;
            for (int m = 0; m < mb.T.Length; m++)
            {
                if (m == (int)ZM.Bits || m == (int)ZM.Eye) continue; // hair and teeth don't stop a bullet
                var t = mb.T[m];
                for (int i = 0; i < t.Count; i += 3)
                {
                    var w = mb.W[t[i]]; int b = w.weight1 > 0.5f ? w.boneIndex1 : w.boneIndex0;
                    if (b == (int)BoneId.Jaw || b == (int)BoneId.Neck && v[t[i]].y > 1.66f) b = (int)BoneId.Head; // same hitbox
                    if (!byBone.TryGetValue(b, out var l)) byBone[b] = l = new List<int>();
                    l.Add(t[i]); l.Add(t[i + 1]); l.Add(t[i + 2]);
                }
            }
        }
        /// <summary>First front face along a ray given in the bone's space.</summary>
        public bool Hit(int bone, Vector3 o, Vector3 d, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            if (!byBone.TryGetValue(bone, out var t)) return false;
            o += rest[bone];
            float best = float.MaxValue;
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], e1 = v[t[i + 1]] - a, e2 = v[t[i + 2]] - a, p = Vector3.Cross(d, e2);
                float det = Vector3.Dot(e1, p);
                if (det < 1e-12f) continue; // facing away
                var s = o - a; float u = Vector3.Dot(s, p) / det; if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(s, e1); float w = Vector3.Dot(d, q) / det; if (w < 0f || u + w > 1f) continue;
                float k = Vector3.Dot(e2, q) / det; if (k < 0f || k >= best) continue;
                best = k; normal = Vector3.Cross(e1, e2);
            }
            if (best == float.MaxValue) return false;
            point = o + d * best - rest[bone]; normal = normal.normalized;
            return true;
        }
    }
    static readonly RestGeo[] geo = new RestGeo[ZombieSkins.Models];

    /// <summary>Where a shot (world space) meets the skin or clothes that follow 'bone', in that bone's space.</summary>
    public static bool SurfacePoint(ZombieRig rig, Transform bone, Vector3 near, Vector3 dir, out Vector3 point, out Vector3 normal)
    {
        point = normal = Vector3.zero;
        int m = Array.IndexOf(nearMesh, rig.near), b = Array.IndexOf(rig.skin.bones, bone);
        if (m < 0 || b < 0) return false;
        Vector3 d = bone.InverseTransformDirection(dir.normalized);
        return geo[m].Hit(b, bone.InverseTransformPoint(near) - d * 0.35f, d, out point, out normal);
    }

    static void Skeleton(Transform visual, ZombieRig rig, List<Transform> b)
    {
        rig.hips = Bone("Hips", visual, new Vector3(0f, 0.98f, 0f), b);
        rig.spine = Bone("Spine", rig.hips, new Vector3(0f, 0.05f, 0f), b);
        rig.neck = Bone("Neck", rig.spine, new Vector3(0f, 0.57f, 0f), b);
        rig.head = Bone("Head", rig.neck, new Vector3(0f, 0.17f, 0.005f), b);
        rig.jaw = Bone("Jaw", rig.head, JawAt, b);
        rig.eyes.Add(Bone("Eye", rig.head, EyeR, b));
        rig.eyes.Add(Bone("Eye", rig.head, EyeL, b));
        for (int s = 1; s >= -1; s -= 2)
        {
            var sh = Bone(s > 0 ? "ShoulderR" : "ShoulderL", rig.spine, new Vector3(s * 0.19f, 0.475f, -0.012f), b);
            var el = Bone("Elbow", sh, new Vector3(0f, -UpperLen, 0f), b);
            var hand = Bone("Hand", el, new Vector3(0f, -ForeLen, 0f), b);
            if (s > 0) { rig.shA = sh; rig.elA = el; rig.handA = hand; } else { rig.shB = sh; rig.elB = el; rig.handB = hand; }
        }
        for (int s = 1; s >= -1; s -= 2)
        {
            var hp = Bone(s > 0 ? "HipR" : "HipL", rig.hips, new Vector3(s * 0.085f, -0.04f, 0f), b);
            var kn = Bone("Knee", hp, new Vector3(0f, -ThighLen, 0f), b);
            var an = Bone("Ankle", kn, new Vector3(0f, -ShinLen, 0f), b);
            if (s > 0) { rig.hipA = hp; rig.kneeA = kn; rig.ankleA = an; } else { rig.hipB = hp; rig.kneeB = kn; rig.ankleB = an; }
        }
        for (int s = 1; s >= -1; s -= 2)
        {
            var hand = s > 0 ? rig.handA : rig.handB;
            var rng = new System.Random(40 + s);
            float[] fx = { -0.026f, -0.009f, 0.009f, 0.025f }, fy = { -0.080f, -0.084f, -0.082f, -0.075f };
            for (int i = 0; i < 4; i++)
            {
                Transform p = hand;
                for (int k = 0; k < 3; k++)
                {
                    p = Bone(k == 0 ? "Finger" : "Joint", p, k == 0 ? new Vector3(s * fx[i], fy[i], 0f) : new Vector3(0f, -FingerLen(i)[i] * SegK[k - 1], 0f), b);
                    rig.fingers.Add(p);
                    rig.fingerBase.Add((new[] { 0.35f, 0.45f, 0.4f }[k] + (float)rng.NextDouble() * 0.45f - 0.15f) * Mathf.Rad2Deg);
                    rig.fingerZ.Add(k == 0 ? s * (i - 1.5f) * 5f : 0f); // fanned
                }
            }
            var t = Bone("Thumb", hand, new Vector3(-s * 0.034f, -0.026f, 0.004f), b);
            var t2 = Bone("ThumbTip", t, new Vector3(0f, -0.034f, 0f), b);
            rig.fingers.Add(t); rig.fingerBase.Add(28f); rig.fingerZ.Add(-s * 40f);
            rig.fingers.Add(t2); rig.fingerBase.Add(14f); rig.fingerZ.Add(0f);
        }
    }

    /// <summary>Builds the full zombie under 'visual' and returns its bones.</summary>
    public static ZombieRig Build(Transform visual, RE4Target owner, int variant)
    {
        Prewarm();
        var rig = new ZombieRig();
        var bones = new List<Transform>();
        Skeleton(visual, rig, bones);

        // Shootable hitboxes that follow the bones
        Hitbox(rig, owner, rig.hips, new Vector3(0f, -0.02f, 0f), 0.15f, 0f);
        Hitbox(rig, owner, rig.spine, new Vector3(0f, 0.3f, 0f), 0.17f, 0.64f);
        Hitbox(rig, owner, rig.head, new Vector3(0f, 0.005f, 0.01f), 0.12f, 0f, head: true);
        foreach (var sh in new[] { rig.shA, rig.shB }) Hitbox(rig, owner, sh, new Vector3(0f, -0.15f, 0f), 0.055f, 0.38f);
        foreach (var el in new[] { rig.elA, rig.elB }) Hitbox(rig, owner, el, new Vector3(0f, -0.18f, 0f), 0.05f, 0.44f);
        foreach (var hp in new[] { rig.hipA, rig.hipB }) Hitbox(rig, owner, hp, new Vector3(0f, -0.22f, 0f), 0.085f, 0.5f, leg: true);
        foreach (var kn in new[] { rig.kneeA, rig.kneeB }) Hitbox(rig, owner, kn, new Vector3(0f, -0.24f, 0f), 0.06f, 0.52f, leg: true);

        var smr = visual.gameObject.AddComponent<SkinnedMeshRenderer>();
        rig.skin = smr;
        SetVariant(rig, variant);
        smr.bones = bones.ToArray();
        smr.rootBone = rig.hips; // the bounds follow the body, even a ragdoll thrown clear of the root
        smr.quality = SkinQuality.Bone2; // joints bend instead of hinging
        smr.updateWhenOffscreen = false;
        // generous box around the hips: covers swings, the lunge and lying flat after a fall
        smr.localBounds = new Bounds(new Vector3(0f, -0.3f, 0f), new Vector3(4.2f, 4.2f, 4.2f));
        return rig;
    }
}
