using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What you see of your own body: hands in fingerless leather gloves, a worn leather jacket's sleeves, jeans and laced
/// boots. All of it is made in code, once: the hands and boots are grown as one smooth surface round their bones
/// (so knuckles, webbing and the ball of the thumb run into each other), sleeves and trouser legs are folded cloth
/// tubes, and the skin, nails, stitching and leather are painted in 3D onto the finished shape.
/// <see cref="RE4ArmRig"/> and <see cref="RE4LegRig"/> are the poseable copies.
/// <para>
/// Those wear the Blender arms and legs (<see cref="RE4Models"/>), made on the same bones; what's grown here is for when
/// the files can't be read.
/// </para>
/// </summary>
public static class RE4BodyMesh
{
    public const float UpperArm = 0.29f, Forearm = 0.27f, Thigh = 0.46f, Shin = 0.46f;

    // Bones of an arm: these four, then three for each digit from the thumb to the little finger
    public const int BUpper = 0, BFore = 1, BTwist = 2, BHand = 3, BDigits = 4, ArmBones = BDigits + 15;

    // ------------------------------------------------------------------ hand skeleton
    // Right hand at rest: wrist at the origin, z towards the fingertips, y out of the back of the hand, thumb at -x.

    /// <summary>A finger or the thumb at rest: three joints and the tip.</summary>
    public class Digit
    {
        public readonly Vector3[] P;                                 // joints 0-2, then the middle of the fingertip
        public readonly Quaternion[] R = new Quaternion[3];          // each bone: z along it, y towards the nail side
        public readonly float[] L = new float[3], r;                 // bone lengths; thickness (radius) at each of P
        public readonly int free;                                    // first joint clear of the palm
        public readonly float hem;                                   // where the glove ends, past that joint
        readonly Vector3 o, dx, dy, dz;                              // frame of the free part (straight at rest)
        readonly Cone[] parts;                                       // its flesh: three bones, a joint and the pad

        public Digit(Vector3 up, int free, float hem, float[] radii, params Vector3[] p)
        {
            P = p; r = radii; this.free = free; this.hem = hem;
            for (int k = 0; k < 3; k++) { R[k] = Quaternion.LookRotation(p[k + 1] - p[k], up); L[k] = (p[k + 1] - p[k]).magnitude; }
            o = p[free]; dx = R[free] * Vector3.right; dy = R[free] * Vector3.up; dz = R[free] * Vector3.forward;
            Vector3 joint = p[free + 1] + dy * 0.0007f, pad = Vector3.Lerp(p[2], p[3], 0.62f) - dy * 0.0017f;
            float rj = r[free + 1] + 0.0004f, rp = r[3] * 1.04f;
            parts = new[] { new Cone(p[0], p[1], r[0], r[1]), new Cone(p[1], p[2], r[1], r[2]), new Cone(p[2], p[3], r[2], r[3]), new Cone(joint, joint, rj, rj), new Cone(pad, pad, rp, rp) };
        }
        /// <summary>Distance to its skin.</summary>
        public float Shape(Vector3 q)
        {
            float v = Mathf.Min(parts[0].D(q), Mathf.Min(parts[1].D(q), parts[2].D(q)));
            return v > 0.03f ? v : Join(Join(v, parts[3].D(q), 0.004f), parts[4].D(q), 0.005f);
        }
        /// <summary>A point in the free part's frame: x across, y towards the nail side, z along from its first joint.</summary>
        public Vector3 Local(Vector3 p) { p -= o; return new Vector3(Vector3.Dot(p, dx), Vector3.Dot(p, dy), Vector3.Dot(p, dz)); }
        /// <summary>How far along the free part joint or tip k is.</summary>
        public float At(int k) { float s = 0f; for (int i = free; i < k; i++) s += L[i]; return s; }
    }

    static Digit Finger(float x, float y, float z, float yaw, float a, float b, float c, float hem, params float[] radii)
    {
        var o = new Vector3(x, y, z);
        var d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        return new Digit(Vector3.up, 0, hem, radii, o, o + d * a, o + d * (a + b), o + d * (a + b + c));
    }

    static Digit Thumb()
    {
        var mcp = new Vector3(-0.0450f, -0.0160f, 0.0500f);
        var d = new Vector3(-0.46f, -0.10f, 0.88f).normalized;
        return new Digit(new Vector3(-0.62f, 0.76f, -0.1f), 1, 0.0195f, new[] { 0.0150f, 0.0122f, 0.0103f, 0.0086f },
                         new Vector3(-0.0180f, -0.0090f, 0.0180f), mcp, mcp + d * 0.033f, mcp + d * 0.058f);
    }

    /// <summary>Thumb, index, middle, ring and little finger of the right hand.</summary>
    public static readonly Digit[] Digits =
    {
        Thumb(),
        Finger(-0.0300f, 0.0020f, 0.0900f, -6f, 0.0430f, 0.0255f, 0.0195f, 0.0255f, 0.0106f, 0.0094f, 0.0083f, 0.0072f),
        Finger(-0.0095f, 0.0045f, 0.0945f, -1f, 0.0475f, 0.0295f, 0.0205f, 0.0275f, 0.0108f, 0.0097f, 0.0085f, 0.0074f),
        Finger(0.0110f, 0.0030f, 0.0895f, 4.5f, 0.0435f, 0.0275f, 0.0200f, 0.0255f, 0.0103f, 0.0091f, 0.0080f, 0.0070f),
        Finger(0.0295f, -0.0015f, 0.0790f, 11f, 0.0345f, 0.0205f, 0.0180f, 0.0200f, 0.0094f, 0.0081f, 0.0071f, 0.0063f),
    };

    // ------------------------------------------------------------------ shapes (signed distances)

    /// <summary>A round-ended bar whose thickness changes from one end to the other.</summary>
    struct Cone
    {
        readonly Vector3 a, d;
        readonly float inv, r, dr;
        public Cone(Vector3 a, Vector3 b, float ra, float rb) { this.a = a; d = b - a; inv = 1f / Mathf.Max(d.sqrMagnitude, 1e-9f); r = ra; dr = rb - ra; }
        public Cone(float ax, float ay, float az, float bx, float by, float bz, float ra, float rb) : this(new Vector3(ax, ay, az), new Vector3(bx, by, bz), ra, rb) { }
        public float D(Vector3 p)
        {
            float px = p.x - a.x, py = p.y - a.y, pz = p.z - a.z;
            float h = (px * d.x + py * d.y + pz * d.z) * inv;
            h = h < 0f ? 0f : h > 1f ? 1f : h;
            px -= d.x * h; py -= d.y * h; pz -= d.z * h;
            return Mathf.Sqrt(px * px + py * py + pz * pz) - r - dr * h;
        }
    }

    /// <summary>The nearer of two shapes, with the crease between them filled in over k metres.</summary>
    static float Join(float a, float b, float k)
    {
        float h = k - Mathf.Abs(a - b);
        return h <= 0f ? Mathf.Min(a, b) : Mathf.Min(a, b) - h * h / (4f * k);
    }
    static float Step(float from, float to, float x)
    {
        float t = Mathf.Clamp01((x - from) / (to - from));
        return t * t * (3f - 2f * t);
    }
    static float Bump(float x, float w) => Mathf.Exp(-x * x / (w * w));
    static float N(Vector3 p, float f) => ZombieBuilder.Noise(p.x * f + 40f, p.y * f + 40f, p.z * f + 40f);

    static readonly Cone[] Palm = MakePalm();
    static Cone[] MakePalm()
    {
        var l = new List<Cone>();
        for (int i = 1; i <= 4; i++)
        {
            var m = Digits[i].P[0];
            l.Add(new Cone(new Vector3(m.x * 0.48f, 0.001f, 0.012f), m - Vector3.up * 0.001f, 0.0150f, i == 4 ? 0.0108f : 0.0122f));   // the bones across the back
            l.Add(new Cone(m + Vector3.up * 0.0036f, m + Vector3.up * 0.0036f, 0.0092f, 0.0092f));                                    // knuckles
        }
        l.Add(new Cone(-0.029f, -0.0085f, 0.079f, 0.026f, -0.0100f, 0.069f, 0.0105f, 0.0100f));                                       // pads under the fingers
        l.Add(new Cone(-0.013f, -0.0110f, 0.017f, -0.037f, -0.0150f, 0.046f, 0.0140f, 0.0133f));                                      // ball of the thumb
        l.Add(new Cone(0.016f, -0.0105f, 0.018f, 0.0265f, -0.0085f, 0.056f, 0.0138f, 0.0115f));                                       // heel of the hand
        l.Add(new Cone(-0.036f, -0.0100f, 0.047f, -0.033f, -0.0040f, 0.069f, 0.0068f, 0.0078f));                                      // web of the thumb
        for (int i = 1; i < 4; i++)                                                                                                    // webs of the fingers
        {
            Digit a = Digits[i], b = Digits[i + 1];
            l.Add(new Cone(a.P[0] + a.R[0] * new Vector3(0f, -0.003f, 0.015f), b.P[0] + b.R[0] * new Vector3(0f, -0.003f, 0.015f), 0.0060f, 0.0058f));
        }
        return l.ToArray();
    }

    /// <summary>The moulded guard over the knuckles: negative on it, metres to its edge.</summary>
    static float Guard(Vector3 p)
    {
        float line = 0.0905f - 10.7f * (p.x + 0.0095f) * (p.x + 0.0095f);
        float x = Mathf.Abs(p.x + 0.0005f) - 0.0335f, z = Mathf.Abs(p.z - line) - 0.0085f;
        float ox = Mathf.Max(x, 0f), oz = Mathf.Max(z, 0f);
        return Mathf.Sqrt(ox * ox + oz * oz) + Mathf.Min(Mathf.Max(x, z), 0f) - 0.0045f;
    }

    const float GloveThick = 0.0013f;

    static float HandShape(Vector3 p)
    {
        float palm = new Cone(0f, 0f, 0.012f, 0f, 0f, -0.09f, 0.0275f, 0.0290f).D(new Vector3(p.x, p.y * 1.38f, p.z)) / 1.2f;
        for (int i = 0; i < Palm.Length; i++) palm = Join(palm, Palm[i].D(p), 0.009f);
        if (p.y > 0.004f) palm -= 0.0016f * Step(0.0012f, -0.0018f, Guard(p));
        palm -= GloveThick;
        float all = palm;
        for (int i = 0; i < 5; i++)
        {
            var d = Digits[i];
            float v = d.Shape(p);
            if (v > 0.02f) continue;
            v -= GloveThick * Step(d.hem + 0.0009f, d.hem - 0.0009f, d.Local(p).z);
            all = Mathf.Min(all, Join(palm, v, 0.008f));
        }
        return all;
    }

    // Boot: ankle at the origin, z towards the toes, y up the shin.
    static readonly Cone[] BootParts =
    {
        new Cone(0f, 0.17f, -0.004f, 0f, 0.045f, -0.006f, 0.0560f, 0.0480f),        // shaft
        new Cone(0f, 0.045f, -0.006f, 0f, -0.015f, 0.000f, 0.0480f, 0.0470f),
        new Cone(0f, -0.030f, -0.034f, 0f, -0.046f, -0.034f, 0.0400f, 0.0390f),     // heel
        new Cone(0f, -0.006f, 0.022f, 0f, -0.046f, 0.105f, 0.0440f, 0.0360f),       // instep
        new Cone(-0.010f, -0.055f, 0.110f, -0.006f, -0.056f, 0.150f, 0.0360f, 0.0330f),   // toe
        new Cone(0.012f, -0.055f, 0.110f, 0.006f, -0.056f, 0.148f, 0.0350f, 0.0330f),
    };
    const float SoleTop = -0.068f, SoleBottom = -0.097f;
    static float SoleHalf(float z) => 0.0365f + 0.010f * Bump(z - 0.115f, 0.075f) - 0.004f * Bump(z - 0.03f, 0.035f);
    static float BootShape(Vector3 p)
    {
        float v = 1f;
        foreach (var c in BootParts) v = Join(v, c.D(p), 0.022f);
        v = Mathf.Max(v, SoleTop - 0.006f - p.y);
        v = Mathf.Max(v, p.y - 0.165f);
        // Sole: a rounded slab, waisted at the arch, with a step up in front of the heel
        float half = SoleHalf(p.z);
        float cz = Mathf.Clamp(p.z, -0.076f + half, 0.186f - half);
        float side = Mathf.Sqrt(p.x * p.x + (p.z - cz) * (p.z - cz)) - half;
        float low = SoleBottom + 0.007f * Step(0.012f, 0.022f, p.z) * Step(0.075f, 0.050f, p.z) + 0.008f * Step(0.13f, 0.19f, p.z);
        float flat = Mathf.Abs(p.y - (SoleTop + low) * 0.5f) - (SoleTop - low) * 0.5f;
        float ox = Mathf.Max(side + 0.004f, 0f), oy = Mathf.Max(flat + 0.004f, 0f);
        float sole = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(side + 0.004f, flat + 0.004f), 0f) - 0.004f;
        return Join(v, sole, 0.003f);
    }

    // ------------------------------------------------------------------ growing a mesh over a shape

    /// <summary>A mesh being made: plain arrays, so it can be built on any thread.</summary>
    class Part
    {
        public Vector3[] v, n;
        public Vector4[] tan;
        public Vector2[] uv;
        public int[] t;
        public BoneWeight[] w;
        public int W, H;
        public Color32[] look, bump;

        /// <summary>Paint-independent finish: tangents along the texture's u.</summary>
        public void Tangents()
        {
            var a = new Vector3[v.Length]; var b = new Vector3[v.Length];
            for (int i = 0; i < t.Length; i += 3)
            {
                int i0 = t[i], i1 = t[i + 1], i2 = t[i + 2];
                Vector3 e1 = v[i1] - v[i0], e2 = v[i2] - v[i0];
                Vector2 u1 = uv[i1] - uv[i0], u2 = uv[i2] - uv[i0];
                float det = u1.x * u2.y - u2.x * u1.y;
                if (Mathf.Abs(det) < 1e-14f) continue;
                float s = Mathf.Sign(det);                                   // weighted by the triangle's size
                Vector3 tu = (e1 * u2.y - e2 * u1.y) * s, tv = (e2 * u1.x - e1 * u2.x) * s;
                a[i0] += tu; a[i1] += tu; a[i2] += tu; b[i0] += tv; b[i1] += tv; b[i2] += tv;
            }
            tan = new Vector4[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 x = a[i] - n[i] * Vector3.Dot(a[i], n[i]);
                x = x.sqrMagnitude > 1e-20f ? x.normalized : Vector3.Cross(n[i], Mathf.Abs(n[i].y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                tan[i] = new Vector4(x.x, x.y, x.z, Vector3.Dot(Vector3.Cross(n[i], x), b[i]) < 0f ? -1f : 1f);
            }
        }
    }

    static void Slices(int n, Action<int, int> job)
    {
        const int parts = 6;
        var jobs = new Action[parts];
        for (int i = 0; i < parts; i++) { int a = n * i / parts, b = n * (i + 1) / parts; jobs[i] = () => job(a, b); }
        ZombieSkins.InParallel(jobs);
    }

    /// <summary>The surface of a shape as an even net of quads, settled exactly onto it.</summary>
    static void Grow(Func<Vector3, float> f, Vector3 lo, Vector3 hi, float cell, out Vector3[] V, out Vector3[] Nm, out List<int> T)
    {
        const int B = 4;
        int bx = Mathf.CeilToInt((hi.x - lo.x) / cell / B), by = Mathf.CeilToInt((hi.y - lo.y) / cell / B), bz = Mathf.CeilToInt((hi.z - lo.z) / cell / B);
        int nx = bx * B, ny = by * B, nz = bz * B;
        var g = new float[nx * ny * nz];
        Slices(bz, (from, to) =>
        {
            for (int kz = from; kz < to; kz++) for (int ky = 0; ky < by; ky++) for (int kx = 0; kx < bx; kx++)
            {
                // Far from the surface one sample does for the whole block
                float mid = f(lo + new Vector3(kx * B + 1.5f, ky * B + 1.5f, kz * B + 1.5f) * cell);
                bool near = Mathf.Abs(mid) < cell * 4.5f;
                for (int z = kz * B; z < kz * B + B; z++) for (int y = ky * B; y < ky * B + B; y++) for (int x = kx * B; x < kx * B + B; x++)
                    g[(z * ny + y) * nx + x] = near ? f(lo + new Vector3(x, y, z) * cell) : mid;
            }
        });

        var id = new int[g.Length];
        var v = new List<Vector3>();
        for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
        {
            int i = (z * ny + y) * nx + x, cross = 0;
            Vector3 sum = Vector3.zero;
            for (int e = 0; e < 12; e++)
            {
                int ax = e >> 2, u = e & 1, w = e >> 1 & 1;                  // the cell's edges: four along each axis
                int ox = ax == 0 ? 0 : u, oy = ax == 1 ? 0 : ax == 0 ? u : w, oz = ax == 2 ? 0 : w;
                int a = i + ox + oy * nx + oz * nx * ny, b = a + (ax == 0 ? 1 : ax == 1 ? nx : nx * ny);
                if (g[a] < 0f == g[b] < 0f) continue;
                var q = new Vector3(x + ox, y + oy, z + oz);
                q[ax] += g[a] / (g[a] - g[b]);
                sum += q;
                cross++;
            }
            id[i] = -1;
            if (cross == 0) continue;
            id[i] = v.Count;
            v.Add(lo + sum * (cell / cross));
        }

        T = new List<int>();
        var tri = T;
        int[] stride = { 1, nx, nx * ny };
        for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
        {
            int i = (z * ny + y) * nx + x;
            for (int ax = 0; ax < 3; ax++)
            {
                bool inside = g[i] < 0f;
                if (inside == g[i + stride[ax]] < 0f) continue;
                int s1 = stride[(ax + 1) % 3], s2 = stride[(ax + 2) % 3];
                int a = id[i], b = id[i - s1], c = id[i - s1 - s2], d = id[i - s2];
                if (inside) { tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(a); tri.Add(c); tri.Add(d); }
                else { tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(a); tri.Add(d); tri.Add(c); }
            }
        }

        var pos = v.ToArray();
        var nrm = new Vector3[pos.Length];
        Slices(pos.Length, (from, to) =>
        {
            const float h = 0.0009f;
            for (int i = from; i < to; i++)
                for (int pass = 0; pass < 3; pass++)
                {
                    var p = pos[i];
                    var d = new Vector3(f(p + Vector3.right * h) - f(p - Vector3.right * h), f(p + Vector3.up * h) - f(p - Vector3.up * h),
                                        f(p + Vector3.forward * h) - f(p - Vector3.forward * h)) / (2f * h);
                    float m = Mathf.Max(d.magnitude, 0.2f);
                    nrm[i] = d / m;
                    if (pass < 2) pos[i] = p - nrm[i] * Mathf.Clamp(f(p) / m, -cell * 0.5f, cell * 0.5f);
                }
        });
        for (int i = 0; i < nrm.Length; i++) nrm[i] = nrm[i].normalized;
        V = pos; Nm = nrm;
    }

    /// <summary>
    /// Cuts a grown surface into charts for its texture. <paramref name="chartOf"/>: which chart a point belongs to
    /// (0 takes every triangle that isn't wholly inside another); <paramref name="unwrap"/>: turns round the chart's
    /// axis (-0.5 to 0.5) and 0-1 along it; <paramref name="tiles"/>: where each chart goes.
    /// </summary>
    static Part Chart(Vector3[] V, Vector3[] Nm, List<int> T, Func<Vector3, int> chartOf, Func<int, Vector3, Vector2> unwrap, Rect[] tiles)
    {
        var chart = new int[V.Length];
        Slices(V.Length, (a, b) => { for (int i = a; i < b; i++) chart[i] = chartOf(V[i]); });
        var v = new List<Vector3>(V.Length + 2000); var n = new List<Vector3>(V.Length + 2000); var uv = new List<Vector2>(V.Length + 2000);
        var seen = new Dictionary<int, int>();
        var t = new int[T.Count];
        var k = new int[3];
        var q = new Vector2[3];
        for (int i = 0; i < t.Length; i += 3)
        {
            int c = chart[T[i]];
            if (chart[T[i + 1]] != c || chart[T[i + 2]] != c) c = 0;
            float min = 1f, max = -1f;
            for (int j = 0; j < 3; j++) { k[j] = T[i + j]; q[j] = unwrap(c, V[k[j]]); min = Mathf.Min(min, q[j].x); max = Mathf.Max(max, q[j].x); }
            for (int j = 0; j < 3; j++)
            {
                int wrap = max - min > 0.5f && q[j].x < 0f ? 1 : 0, key = (k[j] * 8 + c) * 2 + wrap;
                if (!seen.TryGetValue(key, out int at))
                {
                    seen[key] = at = v.Count;
                    v.Add(V[k[j]]); n.Add(Nm[k[j]]);
                    var r = tiles[c];
                    uv.Add(new Vector2(r.x + r.width * (0.02f + 0.86f * (q[j].x + 0.5f + wrap)), r.y + r.height * (0.03f + 0.94f * q[j].y)));
                }
                t[i + j] = at;
            }
        }
        var part = new Part { v = v.ToArray(), n = n.ToArray(), uv = uv.ToArray(), t = t };
        part.Tangents();
        return part;
    }

    /// <summary>What a spot looks like: colour, shine (0-1) and height above the surface in metres.</summary>
    struct Spot
    {
        public Color c;
        public float shine, h;
        public Spot(float r, float g, float b, float shine) { c = new Color(r, g, b); this.shine = shine; h = 0f; }
        public void Blend(Spot o, float k) { c = Color.Lerp(c, o.c, k); shine = Mathf.Lerp(shine, o.shine, k); h = Mathf.Lerp(h, o.h, k); }
        public Color32 Out => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(shine));
    }

    /// <summary>
    /// Paints a charted surface: every texel is painted for the spot in space it lies on, so nothing shows where charts
    /// meet, and the normal map comes from the painted heights.
    /// </summary>
    static void Bake(Part m, int W, int H, Color32 empty, Func<Vector3, Vector3, Spot> paint)
    {
        var P = new Vector3[W * H]; var N0 = new Vector3[W * H]; var T0 = new Vector4[W * H];
        var on = new bool[W * H];
        for (int i = 0; i < m.t.Length; i += 3)
        {
            int a = m.t[i], b = m.t[i + 1], c = m.t[i + 2];
            Vector2 A = Texel(a), B = Texel(b), C = Texel(c);
            float det = (B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y);
            if (Mathf.Abs(det) < 1e-6f) continue;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
            float slack = -0.6f * ((B - A).magnitude + (C - A).magnitude) / Mathf.Abs(det);       // also the texels just outside
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float w1 = ((x - A.x) * (C.y - A.y) - (C.x - A.x) * (y - A.y)) / det, w2 = ((B.x - A.x) * (y - A.y) - (x - A.x) * (B.y - A.y)) / det, w0 = 1f - w1 - w2;
                    if (w0 < slack || w1 < slack || w2 < slack) continue;
                    int k = y * W + x;
                    if (on[k] && (w0 < 0f || w1 < 0f || w2 < 0f)) continue;
                    on[k] = true;
                    P[k] = m.v[a] * w0 + m.v[b] * w1 + m.v[c] * w2;
                    N0[k] = m.n[a] * w0 + m.n[b] * w1 + m.n[c] * w2;
                    T0[k] = m.tan[a] * w0 + m.tan[b] * w1 + m.tan[c] * w2;
                }
        }
        Vector2 Texel(int i) => new Vector2(m.uv[i].x * W - 0.5f, m.uv[i].y * H - 0.5f);

        m.W = W; m.H = H; m.look = new Color32[W * H]; m.bump = new Color32[W * H];
        var h = new float[W * H];
        Slices(H, (from, to) =>
        {
            for (int k = from * W; k < to * W; k++)
            {
                m.look[k] = empty; m.bump[k] = new Color32(128, 128, 255, 255);
                if (!on[k]) continue;
                var s = paint(P[k], N0[k].normalized);
                m.look[k] = s.Out;
                h[k] = s.h;
            }
        });
        Slices(H, (from, to) =>
        {
            for (int k = from * W; k < to * W; k++)
            {
                if (!on[k]) continue;
                int x = k % W, y = k / W;
                int l = x > 0 && Near(k, k - 1) ? k - 1 : k, r = x < W - 1 && Near(k, k + 1) ? k + 1 : k;
                int d = y > 0 && Near(k, k - W) ? k - W : k, u = y < H - 1 && Near(k, k + W) ? k + W : k;
                Vector3 nn = N0[k].normalized, tt = (Vector3)T0[k];
                tt = (tt - nn * Vector3.Dot(tt, nn)).normalized;
                Vector3 bb = Vector3.Cross(nn, tt) * (T0[k].w < 0f ? -1f : 1f);
                Vector3 du = P[r] - P[l], dv = P[u] - P[d];
                // the slope that explains both height differences
                float a11 = Vector3.Dot(du, tt), a12 = Vector3.Dot(du, bb), a21 = Vector3.Dot(dv, tt), a22 = Vector3.Dot(dv, bb), hu = h[r] - h[l], hv = h[u] - h[d];
                float det = a11 * a22 - a12 * a21;
                if (Mathf.Abs(det) < 1e-12f) continue;
                m.bump[k] = Slope((hu * a22 - hv * a12) / det, (hv * a11 - hu * a21) / det);
            }
            bool Near(int a, int b) => on[b] && (P[a] - P[b]).sqrMagnitude < 9e-6f;
        });

        // Bleed the edges outwards so smaller mips don't pull in the background
        var edge = new List<int>();
        for (int pass = 0; pass < 5; pass++)
        {
            edge.Clear();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int k = y * W + x;
                    if (on[k]) continue;
                    int from = x > 0 && on[k - 1] ? k - 1 : x < W - 1 && on[k + 1] ? k + 1 : y > 0 && on[k - W] ? k - W : y < H - 1 && on[k + W] ? k + W : -1;
                    if (from < 0) continue;
                    m.look[k] = m.look[from]; m.bump[k] = m.bump[from];
                    edge.Add(k);
                }
            foreach (int k in edge) on[k] = true;
        }
    }

    static Color32 Slope(float x, float y)
    {
        float k = 1f / Mathf.Sqrt(x * x + y * y + 1f);
        return new Color32((byte)(127.5f - 127.4f * x * k), (byte)(127.5f - 127.4f * y * k), (byte)(127.5f + 127.4f * k), 255);
    }

    // ------------------------------------------------------------------ painting the hands

    /// <summary>A sewn seam: how deep the cloth is pulled in, and whether a stitch shows (both 0-1).</summary>
    static void Seam(float along, float across, ref Spot s, Color thread)
    {
        s.h -= 0.00035f * Bump(across, 0.0009f);
        s.c *= 1f - 0.35f * Bump(across, 0.0011f);
        float f = Mathf.Repeat(along / 0.0030f, 1f);
        float k = Step(0.0005f, 0.0003f, Mathf.Abs(across)) * Step(0.12f, 0.2f, f) * Step(0.88f, 0.8f, f);
        if (k <= 0f) return;
        s.c = Color.Lerp(s.c, thread, k * 0.85f);
        s.h += 0.00045f * k;
    }

    static readonly Color Thread = new Color(0.47f, 0.40f, 0.29f);

    static Spot Leather(Vector3 p, float r, float g, float b, float shine, float wear)
    {
        float big = N(p, 45f), mid = N(p, 160f), grain = N(p, 1150f), crease = Mathf.Abs(N(new Vector3(p.x, p.y * 0.6f, p.z * 1.7f), 330f) - 0.5f);
        float k = 0.80f + 0.26f * big + 0.18f * mid + 0.10f * grain;
        var s = new Spot(r * k, g * k, b * k, shine * (0.75f + 0.5f * mid));
        float line = Step(0.045f, 0.0f, crease) * Step(0.35f, 0.6f, big);
        s.c *= 1f - 0.45f * line;
        s.h = 0.00011f * grain + 0.00030f * mid - 0.00028f * line;
        // Rubbed bare where it stands proud
        float w = wear * Step(0.52f, 0.78f, N(p, 85f) * 0.6f + mid * 0.4f);
        s.c = Color.Lerp(s.c, new Color(r * 1.5f + 0.075f, g * 1.5f + 0.075f, b * 1.5f + 0.07f), w * 0.55f);
        s.shine *= 1f - 0.35f * w;
        return s;
    }

    static Spot PaintHand(Vector3 p, Vector3 n)
    {
        // Which digit this is on, and where
        int di = 0; float best = 9f; Vector3 q = default;
        for (int i = 0; i < 5; i++)
        {
            var l = Digits[i].Local(p);
            float end = Digits[i].At(3), over = l.z < 0f ? -l.z : l.z > end ? l.z - end : 0f;
            float dist = l.x * l.x + l.y * l.y + over * over;
            if (dist < best) { best = dist; di = i; q = l; }
        }
        var d = Digits[di];
        float len = d.At(3), j1 = d.At(d.free + 1), j2 = d.free == 0 ? d.At(2) : -1f;
        float round = Mathf.Atan2(q.x, q.y);                              // 0 on the nail side
        float arc = round * d.r[2];
        bool digit = best < 0.00030f && q.z > 0.004f;

        if (digit && q.z > d.hem)
        {
            // ---- bare finger
            float mott = N(p, 130f), fine = N(p, 900f), pore = N(p, 2600f);
            float nailSide = Step(1.9f, 1.1f, Mathf.Abs(round));
            var s = new Spot(0.700f, 0.505f, 0.400f, 0.40f + 0.08f * fine);
            s.Blend(new Spot(0.740f, 0.520f, 0.425f, 0.42f), 1f - nailSide);                                                  // paler, pinker pads
            float red = Bump(q.z - j1, 0.0075f) * nailSide * 0.8f + Step(len - 0.012f, len + 0.004f, q.z) * 0.7f;
            if (j2 > 0f) red += Bump(q.z - j2, 0.006f) * nailSide * 0.7f;
            s.c = Color.Lerp(s.c, new Color(0.715f, 0.420f, 0.340f), Mathf.Clamp01(red * (0.45f + 0.5f * mott)));
            s.c *= 0.90f + 0.16f * mott + 0.05f * pore;
            s.h = 0.00005f * fine + 0.00004f * pore;
            // Creases: stretched skin over the backs of the joints, folds under them
            float wob = (N(p, 420f) - 0.5f) * 0.0020f + (N(p, 90f) - 0.5f) * 0.0012f, lines = 0f;
            for (int k = 0; k < (j2 > 0f ? 2 : 1); k++)
            {
                float z = q.z - (k == 0 ? j1 : j2) + wob, w = k == 0 ? 1f : 0.7f;
                for (int c = -2; c <= 2; c++) lines += Bump(z - c * 0.0023f * w - arc * arc * c * 9f, 0.00042f) * nailSide * w * (c == 0 ? 1f : 0.75f);
                lines += (Bump(z - 0.0009f, 0.00055f) + Bump(z + 0.0011f, 0.0005f)) * (1f - nailSide) * w;
            }
            lines += 0.35f * Step(0.06f, 0f, Mathf.Abs(N(new Vector3(p.x * 1.6f, p.y * 1.6f, p.z), 330f) - 0.5f)) * nailSide;
            s.c *= 1f - 0.17f * Mathf.Clamp01(lines);
            s.h -= 0.00015f * Mathf.Min(lines, 1.2f);
            // Grime, thickest in the creases and against the glove
            float dirt = Step(0.50f, 0.78f, N(p, 60f) * 0.7f + fine * 0.3f) * 0.42f + 0.18f * Mathf.Clamp01(lines) + 0.35f * Step(d.hem + 0.006f, d.hem, q.z);
            s.c = Color.Lerp(s.c, new Color(0.235f, 0.170f, 0.125f), Mathf.Clamp01(dirt) * 0.62f);
            s.shine *= 1f - 0.35f * dirt;
            s.c *= 0.45f + 0.55f * Step(d.hem, d.hem + 0.0022f, q.z);                                                         // shadow under the hem

            // Nail
            float wide = d.r[3] * 0.82f, z0 = len - 0.0070f, z1 = len + d.r[3] * 0.62f;
            float nx = Mathf.Abs(q.x) / wide, nz = (q.z - z0) / (z1 - z0);
            if (q.y > 0f && nx < 1.25f && nz > -0.25f && nz < 1.2f)
            {
                float hx = Mathf.Max(nx - 0.55f, 0f) / 0.45f, hz = Mathf.Max((nz < 0.5f ? 0.38f - nz : (nz - 0.80f) * 1.9f) / 0.38f, 0f);
                float e = 1f - Mathf.Sqrt(hx * hx + hz * hz);                                                                 // > 0 on the nail
                float rim = Bump(e, 0.16f);
                float on = Step(-0.06f, 0.06f, e);
                var nail = new Spot(0.725f, 0.535f, 0.455f, 0.66f);
                nail.c = Color.Lerp(nail.c, new Color(0.80f, 0.68f, 0.60f), Step(0.22f, 0.10f, nz) * 0.7f);                   // half-moon
                nail.c = Color.Lerp(nail.c, new Color(0.74f, 0.68f, 0.56f), Step(0.84f, 0.90f, nz));                          // free edge
                nail.c *= 0.94f + 0.08f * N(new Vector3(p.x * 6f, p.y * 6f, p.z * 0.6f), 500f);
                nail.h = 0.00022f - 0.0004f * nx * nx * 0.3f;
                s.Blend(nail, on);
                s.c = Color.Lerp(s.c, new Color(0.20f, 0.13f, 0.095f), rim * 0.62f);                                          // dirt round it
                s.h -= 0.00028f * rim;
            }
            return s;
        }

        // ---- glove: brown leather palm and fingers, stretch cloth on the back, a moulded guard over the knuckles
        float upness = digit ? Mathf.Cos(round) : n.y;
        float guard = p.y > -0.002f && upness > 0.15f ? Guard(p) : 1f;
        Spot g;
        float back = digit ? 0.10f : 0.22f;
        if (upness > back && (!digit || q.z < 0.010f) && !(di == 0 && digit))
        {
            // Tight weave
            float wx = Mathf.Sin(p.x * 4300f + Mathf.Sin(p.z * 700f) * 0.4f), wz = Mathf.Sin(p.z * 4300f), k = 0.78f + 0.35f * N(p, 60f) + 0.10f * wx * wz;
            g = new Spot(0.108f * k, 0.112f * k, 0.104f * k, 0.16f);
            g.h = 0.00010f * wx * wz + 0.0004f * N(p, 110f);
        }
        else
        {
            bool palm = !digit && upness < -0.35f;
            g = Leather(p, 0.215f, 0.140f, 0.090f, 0.29f, palm ? 0.75f : 0.55f);
            if (palm)
            {
                // The lines a hand folds along
                float curve = p.z - 0.071f + 0.20f * p.x + (N(p, 70f) - 0.5f) * 0.005f, thenar = (new Vector2(p.x + 0.044f, p.z - 0.028f)).magnitude - 0.036f + (N(p, 80f) - 0.5f) * 0.004f;
                float fold = Bump(curve, 0.0011f) + Bump(curve + 0.0115f, 0.0009f) * 0.8f + Bump(thenar, 0.0011f);
                g.c *= 1f - 0.40f * Mathf.Clamp01(fold);
                g.h -= 0.00030f * Mathf.Clamp01(fold);
                // A second layer sewn over the heel of the hand
                float patch = Mathf.Abs((new Vector2((p.x - 0.018f) * 1.25f, p.z - 0.032f)).magnitude - 0.024f);
                Seam((p.x + p.z) * 1.1f, patch, ref g, Thread);
            }
        }
        if (!digit || q.z < 0.010f) Seam(p.z + p.x * 0.3f, (upness - back) * 0.016f, ref g, Thread);                          // where the two are sewn together

        if (guard < 0.004f)
        {
            float gap = 1f;                                                                                                   // split between the knuckles
            for (int i = 1; i < 4; i++) gap = Mathf.Min(gap, Mathf.Abs(p.x - (Digits[i].P[0].x + Digits[i + 1].P[0].x) * 0.5f));
            float rib = Mathf.Sin((p.z + 10.7f * (p.x + 0.0095f) * (p.x + 0.0095f)) * 1500f);
            float k = 0.85f + 0.3f * N(p, 150f), edge = Step(0f, -0.0022f, guard) * Step(0.0002f, 0.0016f, gap);
            var rub = new Spot(0.062f * k, 0.060f * k, 0.058f * k, 0.52f);
            rub.c = Color.Lerp(rub.c, new Color(0.22f, 0.21f, 0.20f), 0.55f * Bump(edge - 0.6f, 0.3f) * Step(0.45f, 0.7f, N(p, 200f)));    // scuffed edges
            rub.h = 0.0008f * edge + 0.00022f * Step(-0.2f, 0.5f, rib) * edge;
            rub.c *= 0.55f + 0.45f * edge;
            g.Blend(rub, Step(0.0003f, -0.0003f, guard));
            Seam(p.x * 1.2f, guard - 0.0022f, ref g, Thread);
        }

        // Rolled hem round each finger
        if (digit)
        {
            float to = d.hem - q.z;
            g.h += 0.00045f * Step(0.0044f, 0.0030f, to);
            Seam(arc * 1.25f, to - 0.0037f, ref g, Thread);
            g.c *= 1f - 0.35f * Step(0.0010f, 0f, to);
        }

        // Wrist strap with its velcro tab
        float strap = Mathf.Abs(p.z + 0.012f) - 0.0098f;
        if (!digit && strap < 0.002f)
        {
            float around = Mathf.Atan2(p.x, p.y) * 0.024f;
            float web = Mathf.Sin(around * 5200f) * Mathf.Sin(p.z * 5200f), k = 0.85f + 0.25f * N(p, 90f);
            var band = new Spot(0.085f * k, 0.080f * k, 0.072f * k, 0.20f) { h = 0.0011f + 0.00012f * web };
            float tab = Mathf.Max(Mathf.Abs(around + 0.002f) - 0.0150f, Mathf.Abs(p.z + 0.012f) - 0.0080f);
            if (tab < 0.0005f)
            {
                band.c = Color.Lerp(band.c, new Color(0.205f, 0.200f, 0.185f) * k, Step(0.0004f, 0f, tab));
                band.h += 0.0009f * Step(0.0004f, -0.0002f, tab);
                float letters = around > -0.0130f && around < 0.0085f && Mathf.Abs(p.z + 0.012f) < 0.0032f
                                && RE4Streets.Hash(Mathf.FloorToInt(around / 0.00085f), Mathf.FloorToInt(p.z / 0.0016f), 91) > 0.42f && Mathf.Repeat(around / 0.0034f, 1f) > 0.2f ? 1f : 0f;
                band.c = Color.Lerp(band.c, new Color(0.45f, 0.44f, 0.40f), letters * 0.55f);
                Seam(around + p.z, tab + 0.0014f, ref band, Thread);
            }
            g.Blend(band, Step(0.0012f, 0f, strap));
            g.c *= 1f - 0.4f * Bump(strap - 0.0008f, 0.0009f);
        }
        // Dust settled in the weave and creases
        g.c = Color.Lerp(g.c, new Color(0.30f, 0.265f, 0.21f), 0.24f * Step(0.55f, 0.85f, N(p, 38f) * 0.65f + N(p, 240f) * 0.35f));
        return g;
    }

    // ------------------------------------------------------------------ hand mesh

    static Part GrowHand()
    {
        Grow(HandShape, new Vector3(-0.089f, -0.043f, -0.062f), new Vector3(0.062f, 0.034f, 0.207f), 0.0027f, out var V, out var Nm, out var T);
        var tiles = new Rect[6];
        tiles[0] = new Rect(0f, 0f, 0.5f, 1f);
        for (int i = 0; i < 5; i++) tiles[i + 1] = new Rect(0.5f + i % 3 / 6f, i / 3 * 0.5f, 1f / 6f, 0.5f);
        var m = Chart(V, Nm, T,
            p =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var l = Digits[i].Local(p);
                    if (l.z > (i == 0 ? 0.010f : 0.0185f) && l.x * l.x + l.y * l.y < 0.00022f) return i + 1;
                }
                return 0;
            },
            (c, p) =>
            {
                if (c == 0) return new Vector2(Mathf.Atan2(p.x + 0.002f, (p.y + 0.003f) * 1.9f) / (2f * Mathf.PI), Mathf.InverseLerp(-0.064f, 0.125f, p.z));
                var d = Digits[c - 1];
                var l = d.Local(p);
                float len = d.At(3), z = l.z, r = d.r[3];
                if (z > len) z = len + r * (Mathf.PI * 0.5f - Mathf.Atan2(Mathf.Sqrt(l.x * l.x + l.y * l.y), z - len));      // over the fingertip
                return new Vector2(Mathf.Atan2(l.x, l.y) / (2f * Mathf.PI), z / (len + r * 1.6f));
            }, tiles);
        m.w = new BoneWeight[m.v.Length];
        Slices(m.v.Length, (a, b) => { for (int i = a; i < b; i++) m.w[i] = HandWeight(m.v[i]); });
        Bake(m, 1024, 512, new Color32(60, 44, 32, 80), PaintHand);
        return m;
    }

    static BoneWeight HandWeight(Vector3 p)
    {
        float wrist = Step(0.012f, -0.034f, p.z);
        if (wrist > 0f) return W4(BHand, 1f - wrist, BTwist, wrist);
        // The two nearest digits share the skin between them
        int a = 1, b = 1; float da = 9f, db = 9f;
        for (int i = 1; i < 5; i++)
        {
            float v = Digits[i].Shape(p);
            if (v < da) { b = a; db = da; a = i; da = v; }
            else if (v < db) { b = i; db = v; }
        }
        float t0 = Digits[0].Shape(p);
        if (t0 < da)
        {
            var d = Digits[0];
            var along = Vector3.Dot(p - d.P[0], d.R[0] * Vector3.forward) / d.L[0];
            float s = d.Local(p).z;
            float w1 = Step(-0.007f, 0.007f, s), w2 = Step(-0.006f, 0.006f, s - d.L[1]);
            float w0 = Step(0.05f, 0.75f, along) * Step(0.012f, 0.001f, t0) * Step(0f, 0.004f, da - t0);
            if (w2 > 0f) return W4(BDigits + 1, 1f - w2, BDigits + 2, w2);
            return W4(BHand, (1f - w0) * (1f - w1), BDigits, w0 * (1f - w1), BDigits + 1, w1);
        }
        float share = 0.5f + 0.5f * Mathf.Clamp01((db - da) / 0.007f);
        float za = Digits[a].Local(p).z, zb = Digits[b].Local(p).z;
        float k1 = Step(-0.0065f, 0.0065f, za - Digits[a].L[0]), k2 = Step(-0.0055f, 0.0055f, za - Digits[a].L[0] - Digits[a].L[1]);
        int A = BDigits + a * 3, B = BDigits + b * 3;
        if (k2 > 0f) return W4(A + 1, 1f - k2, A + 2, k2);
        if (k1 > 0f) return W4(A, 1f - k1, A + 1, k1);
        float wa = Step(-0.010f, 0.012f, za) * share * Step(0.012f, 0.004f, da), wb = Step(-0.010f, 0.012f, zb) * (1f - share) * Step(0.012f, 0.004f, db);
        return W4(BHand, 1f - wa - wb, A, wa, B, wb);
    }

    static BoneWeight W4(int a, float wa, int b, float wb, int c = 0, float wc = 0f) =>
        new BoneWeight { boneIndex0 = a, weight0 = wa, boneIndex1 = b, weight1 = wb, boneIndex2 = c, weight2 = wc };

    // ------------------------------------------------------------------ cloth tubes: sleeves and trouser legs

    /// <summary>
    /// A tube along z. <paramref name="rings"/>: (z, scale of the radius) from one end to the other, so an end can turn in
    /// on itself; <paramref name="shape"/>: radius and folds, by turn round the tube and z; <paramref name="paint"/>: the
    /// look, by turn, z and fold height.
    /// </summary>
    static Part Tube(Vector2[] rings, int sides, Func<float, float, Vector2> size, Func<float, float, float> folds, Func<float, float, float, Spot> paint, Func<float, BoneWeight> weight, int W, int H)
    {
        int nr = rings.Length, ns = sides + 1;
        var m = new Part { v = new Vector3[nr * ns], n = new Vector3[nr * ns], uv = new Vector2[nr * ns], w = new BoneWeight[nr * ns], W = W, H = H };
        float z0 = Mathf.Min(rings[0].x, rings[nr - 1].x), z1 = z0;
        foreach (var r in rings) { z0 = Mathf.Min(z0, r.x); z1 = Mathf.Max(z1, r.x); }
        Vector3 At(float u, Vector2 ring)
        {
            float a = u * 2f * Mathf.PI;
            var s = size(u, ring.x);
            float f = folds(u, ring.x);
            return new Vector3(Mathf.Sin(a) * (s.x + f) * ring.y, Mathf.Cos(a) * (s.y + f) * ring.y, ring.x);
        }
        for (int i = 0; i < nr; i++)
            for (int j = 0; j < ns; j++)
            {
                int k = i * ns + j;
                m.v[k] = At((j % sides) / (float)sides, rings[i]);
                m.uv[k] = new Vector2(j / (float)sides, Mathf.InverseLerp(z0, z1, rings[i].x));
                m.w[k] = weight(rings[i].x);
            }
        var t = new List<int>();
        bool forward = rings[nr - 1].x > rings[0].x;
        for (int i = 0; i < nr - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * ns + j, b = a + ns;
                if (forward) t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                else t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        m.t = t.ToArray();
        for (int i = 0; i < nr; i++)
            for (int j = 0; j < ns; j++)
            {
                int up = Mathf.Min(i + 1, nr - 1) * ns + j, dn = Mathf.Max(i - 1, 0) * ns + j, l = i * ns + (j + sides - 1) % sides, r = i * ns + (j + 1) % sides;
                var nn = Vector3.Cross(m.v[up] - m.v[dn], m.v[r] - m.v[l]);
                m.n[i * ns + j] = (forward ? nn : -nn).normalized;
            }
        m.Tangents();

        m.look = new Color32[W * H]; m.bump = new Color32[W * H];
        var h = new float[W * H];
        Slices(H, (from, to) =>
        {
            for (int y = from; y < to; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, z = Mathf.Lerp(z0, z1, (y + 0.5f) / H);
                    var s = paint(u, z, folds(u, z));
                    m.look[y * W + x] = s.Out;
                    h[y * W + x] = s.h;
                }
        });
        float dz = (z1 - z0) / H;
        Slices(H, (from, to) =>
        {
            for (int y = from; y < to; y++)
            {
                var s = size(0f, Mathf.Lerp(z0, z1, (y + 0.5f) / H));
                float du = Mathf.PI * (s.x + s.y) / W;
                for (int x = 0; x < W; x++)
                    m.bump[y * W + x] = Slope((h[y * W + (x + 1) % W] - h[y * W + (x + W - 1) % W]) / (2f * du),
                                              (h[Mathf.Min(y + 1, H - 1) * W + x] - h[Mathf.Max(y - 1, 0) * W + x]) / (2f * dz));
            }
        });
        return m;
    }

    static float Ridge(float n) => 1f - Mathf.Abs(2f * n - 1f);

    /// <summary>Folds across a tube of cloth: long round it, short along it, gathered where <paramref name="amount"/> says.</summary>
    static float Folds(float u, float z, float seed, float across, float amount)
    {
        float a = u * 2f * Mathf.PI, x = Mathf.Sin(a), y = Mathf.Cos(a);
        float big = Ridge(ZombieBuilder.Noise(x * 1.05f + seed, y * 1.05f + 7f, z * across + x * 1.3f + 50f));
        float small = Ridge(ZombieBuilder.Noise(x * 1.9f + seed, y * 1.9f + 21f, z * across * 2.1f - y * 1.7f + 50f));
        return ((big - 0.62f) * 0.0075f + (small - 0.6f) * 0.0028f) * amount;
    }

    // Sleeve, in the hand's rest space: z = 0 at the wrist, the arm runs back along -z
    const float CuffEnd = -0.0290f, ElbowZ = -Forearm, ShoulderZ = -Forearm - UpperArm;

    static Part Sleeve()
    {
        var rings = new List<Vector2> { new Vector2(CuffEnd - 0.016f, 0.80f), new Vector2(CuffEnd - 0.004f, 0.84f), new Vector2(CuffEnd - 0.0005f, 0.90f), new Vector2(CuffEnd, 0.96f) };
        for (float z = CuffEnd - 0.0015f; z > ShoulderZ; z -= 0.0058f) rings.Add(new Vector2(z, 1f));
        for (int i = 1; i <= 6; i++) { float a = i / 6f * Mathf.PI * 0.5f; rings.Add(new Vector2(ShoulderZ - Mathf.Sin(a) * 0.045f, Mathf.Max(Mathf.Cos(a), 0.02f))); }
        float Radius(float z) => z > -0.06f ? Mathf.Lerp(0.0375f, 0.0355f, Mathf.InverseLerp(CuffEnd, -0.06f, z))
                               : z > ElbowZ ? Mathf.Lerp(0.0355f, 0.0500f, Step(-0.06f, ElbowZ, z)) : Mathf.Lerp(0.0500f, 0.0610f, Step(ElbowZ, ShoulderZ, z));
        float Amount(float z) => Step(-0.050f, -0.066f, z) * (0.42f + 0.95f * Bump(z + 0.095f, 0.040f) + 0.95f * Bump(z - ElbowZ, 0.065f));
        return Tube(rings.ToArray(), 40, (u, z) => new Vector2(Radius(z) * 1.06f, Radius(z) * 0.95f), (u, z) => Folds(u, z, 3f, 30f, Amount(z)),
            (u, z, f) =>
            {
                float a = u * 2f * Mathf.PI, r = Radius(z);
                var p = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z);
                float proud = Mathf.Clamp01(0.5f + f / 0.0055f);
                var s = Leather(p, 0.190f, 0.128f, 0.086f, 0.36f, 0.12f + 0.55f * Step(0.55f, 0.95f, proud));
                s.c *= 0.62f + 0.55f * proud;                                                            // darker down in the folds
                s.h *= 1.6f;
                s.h += Folds(u, z, 11f, 85f, 0.07f * (0.4f + Amount(z)));                                 // small creases
                Seam(z, Mathf.Repeat(u - 0.52f + 0.5f, 1f) * 2f * Mathf.PI * r - Mathf.PI * r, ref s, Thread);       // the sleeve's seam, underneath
                float cuff = z + 0.0575f;                                                                 // cuff: a doubled band, sewn down
                Seam(a * r, cuff, ref s, Thread);
                Seam(a * r, cuff - 0.0030f, ref s, Thread);
                Seam(a * r, z - CuffEnd + 0.0032f, ref s, Thread);
                s.h += 0.0007f * Step(-0.0004f, 0.0006f, cuff);
                // Strap round the cuff, held by a snap on the back of the arm
                float strap = Mathf.Abs(z + 0.0440f) - 0.0065f, from = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 25f)) * Mathf.Deg2Rad * r - 0.026f;
                float tab = Mathf.Max(strap, from);
                if (tab < 0.002f)
                {
                    s.h += 0.0012f * Step(0.0004f, -0.0004f, tab);
                    s.c *= 1f - 0.45f * Bump(tab - 0.0006f, 0.0009f);
                    Seam(a * r + z, tab + 0.0016f, ref s, Thread);
                    float snap = new Vector2((Mathf.DeltaAngle(a * Mathf.Rad2Deg, 5f)) * Mathf.Deg2Rad * r, z + 0.0440f).magnitude - 0.0042f;
                    if (snap < 0.0006f)
                    {
                        float k = Step(0.0003f, -0.0002f, snap);
                        s.Blend(new Spot(0.46f, 0.40f, 0.30f, 0.80f) { h = s.h + 0.0011f - 60f * Mathf.Max(0f, snap + 0.0042f) * Mathf.Max(0f, snap + 0.0042f) }, k);
                        s.c *= 1f - 0.5f * Bump(snap - 0.0002f, 0.0005f);
                    }
                }
                return s;
            },
            z =>
            {
                float upper = Step(ElbowZ + 0.055f, ElbowZ - 0.055f, z), twist = Step(ElbowZ + 0.03f, -0.07f, z);
                return upper > 0f ? W4(BUpper, upper, BFore, 1f - upper) : W4(BFore, 1f - twist, BTwist, twist);
            }, 512, 1024);
    }

    // Trouser leg: hip at the origin, z down the leg, y out of the front of it. Bones: 0 thigh, 1 shin, 2 foot.
    static Part Jeans()
    {
        const float knee = Thigh, hem = Thigh + Shin - 0.055f;
        var rings = new List<Vector2>();
        for (int i = 5; i >= 1; i--) { float a = i / 5f * Mathf.PI * 0.5f; rings.Add(new Vector2(-Mathf.Sin(a) * 0.06f, Mathf.Max(Mathf.Cos(a), 0.02f))); }
        for (float z = 0f; z < hem; z += 0.0105f) rings.Add(new Vector2(z, 1f));
        rings.Add(new Vector2(hem, 1f)); rings.Add(new Vector2(hem + 0.0005f, 0.95f)); rings.Add(new Vector2(hem - 0.012f, 0.90f));
        float Radius(float z) => z < knee ? Mathf.Lerp(0.0880f, 0.0640f, Mathf.Clamp01(z / knee)) : Mathf.Lerp(0.0640f, 0.0665f, Step(knee, hem, z)) + 0.0035f * Bump(z - knee - 0.14f, 0.08f);
        float Amount(float z) => Step(hem - 0.012f, hem - 0.05f, z) * (0.5f + 1.3f * Bump(z - knee, 0.075f) + 1.7f * Bump(z - hem + 0.075f, 0.055f)) + 0.9f * Bump(z - 0.03f, 0.08f);
        return Tube(rings.ToArray(), 40, (u, z) => new Vector2(Radius(z), Radius(z) * 1.05f), (u, z) => Folds(u, z, 31f, 17f, Amount(z) * 1.35f),
            (u, z, f) =>
            {
                float a = u * 2f * Mathf.PI, r = Radius(z), front = Mathf.Cos(a);
                var p = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z);
                float proud = Mathf.Clamp01(0.5f + f / 0.009f), big = N(p, 26f), slub = ZombieBuilder.Noise(a * 90f, z * 260f, 3f);
                float worn = Mathf.Clamp01(0.55f * Step(0.1f, 0.9f, front) * (Bump(z - knee, 0.09f) + 0.75f * Bump(z - 0.2f, 0.14f)) + 0.35f * Step(0.6f, 1f, proud));
                var s = new Spot(0.085f, 0.112f, 0.172f, 0.05f);
                s.c = Color.Lerp(s.c, new Color(0.190f, 0.232f, 0.310f), worn * (0.55f + 0.6f * big));
                float twill = Mathf.Sin((a * r + z * 0.8f) * 3300f);
                s.c *= (0.60f + 0.50f * proud) * (0.86f + 0.18f * slub + 0.10f * big) * (1f + 0.07f * twill);
                s.h = 0.00016f * twill + 0.0004f * slub + Folds(u, z, 47f, 60f, 0.09f * Amount(z));
                var orange = new Color(0.50f, 0.33f, 0.16f);
                Seam(z, (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) * Mathf.Deg2Rad * r) - 0.003f, ref s, orange);
                Seam(a * r, z - hem + 0.013f, ref s, orange);
                s.h += 0.0008f * Step(hem - 0.0135f, hem - 0.0125f, z);
                s.c = Color.Lerp(s.c, new Color(0.23f, 0.20f, 0.155f), 0.55f * Step(hem - 0.22f, hem, z + 0.09f * (big - 0.5f)));      // street dirt up the shins
                return s;
            },
            z => { float shin = Step(knee - 0.075f, knee + 0.075f, z); return W4(0, 1f - shin, 1, shin); }, 512, 1024);
    }

    // ------------------------------------------------------------------ boot

    static Part Boot()
    {
        Grow(BootShape, new Vector3(-0.072f, -0.110f, -0.092f), new Vector3(0.072f, 0.1565f, 0.204f), 0.0052f, out var V, out var Nm, out var T);
        // To the leg's rest space: the ankle at the end of the shin, toes to the front (+y), sole down the leg (+z)
        const float ankle = Thigh + Shin;
        var m = Chart(V, Nm, T, p => p.y > 0.02f ? 1 : 0,
            (c, p) => c == 1 ? new Vector2(Mathf.Atan2(p.x, p.z + 0.004f) / (2f * Mathf.PI), Mathf.InverseLerp(0.012f, 0.170f, p.y))
                             : new Vector2(Mathf.Atan2(p.x, p.y + 0.045f) / (2f * Mathf.PI), Mathf.InverseLerp(-0.095f, 0.205f, p.z)),
            new[] { new Rect(0f, 0f, 1f, 0.6f), new Rect(0f, 0.6f, 1f, 0.4f) });
        Bake(m, 512, 512, new Color32(44, 34, 26, 90), PaintBoot);
        m.w = new BoneWeight[m.v.Length];
        for (int i = 0; i < m.v.Length; i++)
        {
            float shin = Step(-0.012f, 0.055f, m.v[i].y);
            m.w[i] = W4(1, shin, 2, 1f - shin);
            m.v[i] = Out(m.v[i]) + new Vector3(0f, 0f, ankle);
            m.n[i] = Out(m.n[i]);
            Vector3 t = Out(m.tan[i]);
            m.tan[i] = new Vector4(t.x, t.y, t.z, m.tan[i].w);
        }
        return m;
        // turned over (x flipped) as well, which keeps it a rotation; boots are the same either way round
        Vector3 Out(Vector3 q) => new Vector3(-q.x, q.z, -q.y);
    }

    static Spot PaintBoot(Vector3 p, Vector3 n)
    {
        if (p.y < SoleTop + 0.0015f)
        {
            float k = 0.8f + 0.4f * N(p, 70f);
            var r = new Spot(0.070f * k, 0.066f * k, 0.060f * k, 0.22f);
            float lug = Mathf.Sin(p.z * 420f) * Step(0.2f, 0.6f, -n.y) + Mathf.Sin(p.z * 700f) * 0.4f * Step(0.5f, 0.2f, -n.y);
            r.h = 0.0012f * Step(-0.2f, 0.3f, lug);
            r.c *= 0.6f + 0.4f * Step(-0.3f, 0.3f, lug);
            r.c = Color.Lerp(r.c, new Color(0.30f, 0.26f, 0.20f), 0.55f * Step(0.35f, 0.75f, N(p, 45f)));
            return r;
        }
        var s = Leather(p, 0.165f, 0.105f, 0.066f, 0.44f, 0.55f + 0.4f * Step(0.10f, 0.17f, p.z));
        float up = p.y + 0.62f * p.z;                                                            // up the tongue, from the toes
        Seam(p.x, p.z - 0.112f + 6f * p.x * p.x, ref s, Thread);                                   // toe cap
        Seam(p.x, p.z - 0.116f + 6f * p.x * p.x, ref s, Thread);
        if (n.z + n.y * 0.7f > 0.15f && p.z < 0.092f && p.z > 0.0f)
        {
            float edge = Mathf.Abs(p.x) - 0.0170f - 0.02f * Mathf.Max(0f, p.y);
            if (edge < 0f) { s.c *= 0.62f; s.h -= 0.0012f; }                                      // tongue
            s.h += 0.0010f * Step(0.0005f, -0.0005f, Mathf.Abs(edge - 0.006f) - 0.006f);
            Seam(up, edge - 0.0025f, ref s, Thread);
            // Laces, crossing from eyelet to eyelet
            const float gap = 0.0175f;
            float f = Mathf.Repeat(up / gap, 1f) - 0.5f, x = p.x / 0.022f;
            if (Mathf.Abs(x) < 1f)
            {
                float a = Mathf.Abs(f - x * 0.42f), b = Mathf.Abs(f + x * 0.42f), l = Mathf.Min(a, b) * gap - 0.0021f;
                if (l < 0.001f)
                {
                    float braid = Mathf.Sin((p.x + p.y) * 3000f);
                    s.Blend(new Spot(0.235f + 0.03f * braid, 0.185f, 0.120f, 0.15f) { h = 0.0019f + 0.0002f * braid }, Step(0.0004f, -0.0002f, l));
                    s.c *= 1f - 0.4f * Bump(l - 0.0004f, 0.0007f);
                }
            }
            float eye = new Vector2(Mathf.Abs(p.x) - 0.0225f, (Mathf.Repeat(up / gap + 0.5f, 1f) - 0.5f) * gap).magnitude - 0.0030f;
            s.Blend(new Spot(0.42f, 0.37f, 0.28f, 0.75f) { h = 0.0013f }, Step(0.0004f, -0.0002f, Mathf.Abs(eye) - 0.0009f));
        }
        Seam(p.y, p.z + 0.028f - 0.35f * p.y, ref s, Thread);                                      // heel counter
        s.h += 0.0010f * Step(0.010f, 0.002f, p.y - SoleTop);                                      // welt
        s.c = Color.Lerp(s.c, new Color(0.29f, 0.25f, 0.19f), 0.60f * Step(0.055f, 0.0f, p.y - SoleTop + 0.03f * (N(p, 60f) - 0.5f)));   // mud
        return s;
    }

    // ------------------------------------------------------------------ finished meshes

    static Mesh armR, armL, leg;
    static Material skin, sleeve, jeans, boot;

    // From Blender: left and right arm, left and right leg. Both of a pair, or neither
    static readonly Mesh[] arms = new Mesh[2], legs = new Mesh[2];
    static bool askedArms, askedLegs;

    static bool Arms()
    {
        if (askedArms) return arms[1];
        askedArms = true;
        var names = new string[ArmBones];
        names[BUpper] = "Upper"; names[BFore] = "Fore"; names[BTwist] = "Twist"; names[BHand] = "Hand";
        string[] digits = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        for (int i = 0; i < 15; i++) names[BDigits + i] = digits[i / 3] + (i % 3 + 1);
        var rest = ArmRest();
        arms[0] = RE4Models.Limb("PlayerArmLeft", names, Array.ConvertAll(rest, r => (Mirror(r.p), Mirror(r.q))));
        if (arms[0]) arms[1] = RE4Models.Limb("PlayerArmRight", names, rest);
        return arms[1];
    }

    static bool Legs()
    {
        if (askedLegs) return legs[1];
        askedLegs = true;
        string[] names = { "Thigh", "Shin", "Foot" };
        legs[0] = RE4Models.Limb("PlayerLegLeft", names, LegRest());
        if (legs[0]) legs[1] = RE4Models.Limb("PlayerLegRight", names, LegRest());
        return legs[1];
    }

    /// <summary>An arm to skin, with its hand, and what it's made of (grown here: hand and sleeve).</summary>
    public static (Mesh, Material[]) Arm(bool left)
    {
        if (Arms()) return (arms[left ? 0 : 1], new[] { RE4Models.Look("PlayerArm") });
        Ensure();
        return (left ? armL : armR, new[] { skin, sleeve });
    }

    /// <summary>A leg to skin, and what it's made of (grown here: trouser leg and boot).</summary>
    public static (Mesh, Material[]) Leg(bool left)
    {
        if (Legs()) return (legs[left ? 0 : 1], new[] { RE4Models.Look("PlayerLeg") });
        Ensure();
        return (leg, new[] { jeans, boot });
    }

    /// <summary>Makes everything (a fraction of a second, once).</summary>
    static void Ensure()
    {
        if (armR && armL && leg && skin && sleeve && jeans && boot) return;
        Part h = null, s = null, j = null, b = null;
        ZombieSkins.InParallel(() => h = GrowHand(), () => s = Sleeve(), () => j = Jeans(), () => b = Boot());
        armR = Combine("RightArm", ArmRest(), false, h, s);
        armL = Combine("LeftArm", ArmRest(), true, h, s);
        leg = Combine("Leg", LegRest(), false, j, b);
        skin = Look(h); sleeve = Look(s); jeans = Look(j); boot = Look(b);
    }

    /// <summary>Where the arm's bones are at rest, right side, in the hand's space.</summary>
    static (Vector3 p, Quaternion q)[] ArmRest()
    {
        var m = new (Vector3, Quaternion)[ArmBones];
        m[BUpper] = (new Vector3(0f, 0f, ShoulderZ), Quaternion.identity);
        m[BFore] = m[BTwist] = (new Vector3(0f, 0f, ElbowZ), Quaternion.identity);
        m[BHand] = (Vector3.zero, Quaternion.identity);
        for (int i = 0; i < 15; i++) m[BDigits + i] = (Digits[i / 3].P[i % 3], Digits[i / 3].R[i % 3]);
        return m;
    }

    /// <summary>Thigh, shin and foot at rest: a straight leg along z, toes towards y.</summary>
    static (Vector3 p, Quaternion q)[] LegRest() => new[]
    {
        (Vector3.zero, Quaternion.identity), (new Vector3(0f, 0f, Thigh), Quaternion.identity),
        (new Vector3(0f, 0f, Thigh + Shin), Quaternion.LookRotation(Vector3.up, Vector3.back)),
    };

    /// <summary>The mirror image of a rotation (left for right).</summary>
    public static Quaternion Mirror(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
    public static Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);

    static Mesh Combine(string name, (Vector3 p, Quaternion q)[] rest, bool mirror, params Part[] parts)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var tan = new List<Vector4>(); var uv = new List<Vector2>(); var w = new List<BoneWeight>();
        var mesh = new Mesh { name = name, subMeshCount = parts.Length };
        var tris = new List<int[]>();
        foreach (var p in parts)
        {
            int first = v.Count;
            for (int i = 0; i < p.v.Length; i++)
            {
                v.Add(mirror ? Mirror(p.v[i]) : p.v[i]);
                n.Add(mirror ? Mirror(p.n[i]) : p.n[i]);
                var t = p.tan[i];
                tan.Add(mirror ? new Vector4(-t.x, t.y, t.z, -t.w) : t);
            }
            uv.AddRange(p.uv); w.AddRange(p.w);
            var tri = new int[p.t.Length];
            for (int i = 0; i < tri.Length; i += 3)
            {
                tri[i] = first + p.t[i];
                tri[i + 1] = first + p.t[mirror ? i + 2 : i + 1];
                tri[i + 2] = first + p.t[mirror ? i + 1 : i + 2];
            }
            tris.Add(tri);
        }
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTangents(tan);
        mesh.SetUVs(0, uv);
        for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
        mesh.boneWeights = w.ToArray();
        var binds = new Matrix4x4[rest.Length];
        for (int i = 0; i < rest.Length; i++)
            binds[i] = Matrix4x4.TRS(mirror ? Mirror(rest[i].p) : rest[i].p, mirror ? Mirror(rest[i].q) : rest[i].q, Vector3.one).inverse;
        mesh.bindposes = binds;
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material Look(Part p)
    {
        Texture2D Tex(Color32[] px, bool linear)
        {
            var t = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true, linear) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
        var m = Prims.Lit(Color.white);
        m.mainTexture = Tex(p.look, false);
        if (m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", Tex(p.bump, true)); m.EnableKeyword("_NORMALMAP"); }
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        RE4Streets.SetGloss(m, 0.35f);
        if (m.HasProperty("_GlossMapScale"))
        {
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.SetFloat("_GlossMapScale", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
        return m;
    }
}
