using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the city's fixed scenery. Thousands of small parts (mouldings, window bars, pipes, boards) go into a few
/// big meshes, one per material and 24 m square, instead of an object each: far more detail for far less drawing.
/// Shapes are world space. What you see and what you bump into are separate: <see cref="Solid"/> adds a collider.
/// <see cref="Finish"/> turns everything added so far into meshes.
/// </summary>
public static class RE4Kit
{
    const float Near = 24f;   // small enough that each mesh is near only a few lamps (forward rendering, per-pixel lights)
    /// <summary>How big a square of the city goes into one mesh (0: all of it). Bigger is fine far out, where there are no lamps.</summary>
    static float square = Near;

    /// <summary>
    /// Railings, window bars, rungs and the like are on a layer of their own, and aren't drawn from further off than this. Nor,
    /// a good way further out, is the odd bit of something: there may be hundreds in view, and each costs as much as a wall.
    /// </summary>
    const int FineLayer = 9, SmallLayer = 10;
    const float FineSeen = 80f, SmallSeen = 150f;
    /// <summary>Materials seen from any distance, however small the shapes made of them. (So is anything that glows.)</summary>
    public static readonly HashSet<Material> SeenFar = new HashSet<Material>();
    static readonly Dictionary<Material, int> layers = new Dictionary<Material, int>();
    /// <summary>Whatever is made of this isn't drawn from further off than 80 m (a small thing) or 150 m, or it always is (0).</summary>
    public static void SeenFrom(Material m, float metres) => layers[m] = metres <= 0f ? 0 : metres <= FineSeen ? FineLayer : SmallLayer;
    public static bool Given(Material m) => layers.ContainsKey(m);

    /// <summary>Have a camera leave out details too far away to make out.</summary>
    public static void LeaveOutFarDetail(Camera c)
    {
        var far = new float[32];
        far[FineLayer] = FineSeen;
        far[SmallLayer] = SmallSeen;
        c.layerCullDistances = far;
        c.layerCullSpherical = true;
    }

    static int LayerFor(Material m, Batch b)
    {
        if (square == Near && layers.TryGetValue(m, out int given)) return given;
        if (square != Near || SeenFar.Contains(m) || m.IsKeywordEnabled("_EMISSION")) return 0;
        float area = 0f;
        for (int i = 0; i < b.tri.Count; i += 3)
            area += Vector3.Cross(b.v[b.tri[i + 1]] - b.v[b.tri[i]], b.v[b.tri[i + 2]] - b.v[b.tri[i]]).magnitude * 0.5f;
        if (area < 2f || area / (b.tri.Count / 3) < 0.03f) return FineLayer;      // a hand's breadth or so to each face
        return area < 12f ? SmallLayer : 0;
    }

    sealed class Batch
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Vector4> tan = new List<Vector4>();
        public readonly List<int> tri = new List<int>();
    }

    static Dictionary<(Material m, int x, int z, bool shadow), Batch> batches = new Dictionary<(Material, int, int, bool), Batch>();
    static Batch cur;

    // ------------------------------------------------------------------ Turned round

    static bool turned;
    public static bool IsTurned => turned;
    static Quaternion turn = Quaternion.identity;
    static Vector3 turnFrom, turnTo;

    /// <summary>
    /// Whatever <paramref name="build"/> draws is built square to the plan round <paramref name="from"/>, then turned and set
    /// down at <paramref name="to"/>: textures and all. (Shapes only: objects made meanwhile are moved by the caller.)
    /// </summary>
    public static void Turned(Vector3 from, Vector3 to, Quaternion by, System.Action build)
    {
        if (turned) { Debug.LogError("RE4Kit.Turned: already turned"); return; }
        turned = true; turn = by; turnFrom = from; turnTo = to;
        try { build(); }
        finally { turned = false; turn = Quaternion.identity; }
    }

    /// <summary>Where a point really ends up while building <see cref="Turned"/>.</summary>
    public static Vector3 Placed(Vector3 p) => turned ? turnTo + turn * (p - turnFrom) : p;

    static void Use(Material m, Vector3 at, bool shadow)
    {
        at = Placed(at);
        var key = square > 0f ? (m, Mathf.FloorToInt(at.x / square), Mathf.FloorToInt(at.z / square), shadow) : (m, 0, 0, shadow);
        if (!batches.TryGetValue(key, out cur)) batches[key] = cur = new Batch();
    }

    /// <summary>Make the meshes. Call once everything is built. Returns the object they hang from.</summary>
    public static Transform Finish()
    {
        var root = new GameObject("Scenery").transform;
        MakeMeshes(root, "Scenery");
        read.Clear();
        return root;
    }

    /// <summary>
    /// Something that moves, made of the same shapes: whatever <paramref name="build"/> adds, in the space of the returned
    /// object rather than the world's.
    /// </summary>
    public static Transform Part(string name, Transform parent, System.Action build)
    {
        var scenery = batches;
        var wasCur = cur;
        float wasSquare = square;
        bool wasTurned = turned;
        batches = new Dictionary<(Material, int, int, bool), Batch>();
        square = 0f;
        turned = false;
        var root = new GameObject(name).transform;
        if (parent) root.SetParent(parent, false);
        try { build(); MakeMeshes(root, name); }
        finally { batches = scenery; cur = wasCur; square = wasSquare; turned = wasTurned; }
        return root;
    }

    /// <summary>Everything <paramref name="build"/> adds goes into meshes this many metres square.</summary>
    public static void InSquaresOf(float metres, System.Action build)
    {
        square = metres;
        try { build(); }
        finally { square = Near; }
    }

    static void MakeMeshes(Transform root, string name)
    {
        foreach (var kv in batches)
        {
            var b = kv.Value;
            if (b.tri.Count == 0) continue;
            var mesh = new Mesh { name = name };
            if (b.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = b.v.ToArray();
            mesh.normals = b.n.ToArray();
            mesh.uv = b.uv.ToArray();
            mesh.tangents = b.tan.ToArray();
            mesh.triangles = b.tri.ToArray();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.layer = LayerFor(kv.Key.m, b);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = kv.Key.m;
            r.shadowCastingMode = kv.Key.shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        batches.Clear();
        cur = null;
    }

    // ------------------------------------------------------------------ Colliders

    /// <summary>An unseen solid box. <paramref name="surface"/> is what it sounds like underfoot.</summary>
    public static GameObject Solid(Vector3 centre, Vector3 size, Quaternion rot, Material surface)
    {
        var go = new GameObject("Solid");
        go.transform.SetPositionAndRotation(centre, rot);
        go.AddComponent<BoxCollider>().size = size;
        var r = go.AddComponent<MeshRenderer>();   // never drawn: footsteps look here for the material
        r.sharedMaterial = surface;
        r.enabled = false;
        return go;
    }

    /// <summary>Same, by its north-west corner in plan coordinates (see <see cref="RE4CityBlock.P"/>).</summary>
    public static GameObject Solid(float x, float s, float w, float d, float h, float y, Material surface) =>
        Solid(RE4CityBlock.P(x + w * 0.5f, s + d * 0.5f, y + h * 0.5f), new Vector3(w, h, d), Quaternion.identity, surface);

    /// <summary>An unseen solid of any (outward-bulging) section, placed like <see cref="Prism"/>.</summary>
    public static GameObject SolidPrism(Vector3 a, Vector3 b, Vector3 right, Vector3 up, Material surface, params Vector2[] outline)
    {
        int n = outline.Length;
        var v = new Vector3[n * 2];
        for (int i = 0; i < n; i++)
        {
            Vector3 p = right * outline[i].x + up * outline[i].y;
            v[i] = p;
            v[n + i] = b - a + p;
        }
        var tri = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            tri.AddRange(new[] { i, j, n + j, i, n + j, n + i });
            if (i > 0 && j > 0) tri.AddRange(new[] { 0, i, j, n, n + j, n + i });
        }
        var mesh = new Mesh { name = "Solid", vertices = v, triangles = tri.ToArray() };
        mesh.RecalculateBounds();
        var go = new GameObject("Solid");
        go.transform.position = a;
        var c = go.AddComponent<MeshCollider>();
        c.convex = true;                           // (its hull: which way round the triangles go doesn't matter)
        c.sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();   // never drawn: footsteps look here for the material
        r.sharedMaterial = surface;
        r.enabled = false;
        return go;
    }

    /// <summary>An unseen solid between two outlines with the same number of corners, going round the same way (a mound, a ramp's flank).</summary>
    public static GameObject SolidFrustum(Vector3[] foot, Vector3[] top, Material surface)
    {
        int n = foot.Length;
        var v = new Vector3[n * 2];
        for (int i = 0; i < n; i++) { v[i] = foot[i] - foot[0]; v[n + i] = top[i] - foot[0]; }
        var tri = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            tri.AddRange(new[] { i, j, n + j, i, n + j, n + i });
            if (i > 0 && j > 0) tri.AddRange(new[] { 0, i, j, n, n + j, n + i });
        }
        var mesh = new Mesh { name = "Solid", vertices = v, triangles = tri.ToArray() };
        mesh.RecalculateBounds();
        var go = new GameObject("Solid");
        go.transform.position = foot[0];
        var c = go.AddComponent<MeshCollider>();
        c.convex = true;
        c.sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = surface;
        r.enabled = false;
        return go;
    }

    /// <summary>
    /// A flat floor of any outward-bulging shape (plan corners, in order), cut into squares so that each part is lit by the
    /// lamps nearest to it.
    /// </summary>
    public static void Ground(float y, Material m, float tile, params Vector2[] at)
    {
        const float cell = 15f;
        Vector2 lo = at[0], hi = at[0];
        foreach (var p in at) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
        for (float x = Mathf.Floor(lo.x / cell) * cell; x < hi.x; x += cell)
            for (float s = Mathf.Floor(lo.y / cell) * cell; s < hi.y; s += cell)
            {
                var c = new List<Vector2>(at);
                Clip(c, 0, x, 1f); Clip(c, 0, x + cell, -1f); Clip(c, 1, s, 1f); Clip(c, 1, s + cell, -1f);
                if (c.Count < 3) continue;
                Vector2 mid = Vector2.zero;
                foreach (var p in c) mid += p / c.Count;
                Use(m, RE4CityBlock.P(mid.x, mid.y, y), false);
                int first = cur.v.Count;
                foreach (var p in c) { Vector3 w = RE4CityBlock.P(p.x, p.y, y); Vert(w, Vector3.up, new Vector2(w.x, w.z) / tile, Vector3.right, Vector3.forward); }
                for (int i = 1; i + 1 < c.Count; i++)
                {
                    Vector2 a = c[i] - c[0], b = c[i + 1] - c[0];
                    if (a.x * b.y - a.y * b.x > 0f) Tri(first, first + i, first + i + 1); else Tri(first, first + i + 1, first + i);
                }
            }
    }

    /// <summary>Keep the part of a shape on one side of a line across the plan.</summary>
    static void Clip(List<Vector2> at, int axis, float line, float side)
    {
        var kept = new List<Vector2>();
        for (int i = 0; i < at.Count; i++)
        {
            Vector2 a = at[i], b = at[(i + 1) % at.Count];
            float da = (a[axis] - line) * side, db = (b[axis] - line) * side;
            if (da >= 0f) kept.Add(a);
            if (da > 0f && db < 0f || da < 0f && db > 0f) kept.Add(Vector2.Lerp(a, b, da / (da - db)));
        }
        at.Clear();
        at.AddRange(kept);
    }

    // ------------------------------------------------------------------ Faces

    /// <summary>Which way a texture runs over a face, in world space: level and up on walls, east and north on floors.</summary>
    static void Axes(Vector3 n, out Vector3 u, out Vector3 v)
    {
        if (!(Mathf.Abs(n.y) < 0.98f)) { u = Vector3.right; v = Vector3.forward; return; }
        u = Vector3.Cross(Vector3.up, n).normalized;
        if (Mathf.Abs(u.x) > Mathf.Abs(u.z) ? u.x < 0f : u.z < 0f) u = -u;
        v = Vector3.Cross(n, u);
        if (v.y < 0f) v = -v;
    }

    static int Vert(Vector3 p, Vector3 n, Vector2 uv, Vector3 u, Vector3 v)
    {
        if (u == Vector3.zero) Axes(n, out u, out v);
        if (turned) { p = Placed(p); n = turn * n; u = turn * u; v = turn * v; }
        cur.v.Add(p);
        cur.n.Add(n);
        cur.uv.Add(uv);
        cur.tan.Add(new Vector4(u.x, u.y, u.z, Vector3.Dot(Vector3.Cross(n, u), v) < 0f ? -1f : 1f));
        return cur.v.Count - 1;
    }

    static void Tri(int a, int b, int c)
    {
        if (cur.v[a] == cur.v[b] || cur.v[b] == cur.v[c] || cur.v[c] == cur.v[a]) return;    // (closed to a point)
        cur.tri.Add(a); cur.tri.Add(b); cur.tri.Add(c);
    }

    /// <summary>Flat four-cornered face (corners in order round it) facing roughly <paramref name="towards"/>, textured from u / v.</summary>
    static void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 towards, Vector3 u, Vector3 v, float tile, Vector3 from)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - a, d - a);
        if (Vector3.Dot(n, towards) < 0f) { n = -n; var t = b; b = d; d = t; }
        n.Normalize();
        Vector2 T(Vector3 p) => new Vector2(Vector3.Dot(p - from, u), Vector3.Dot(p - from, v)) / tile;
        int i = Vert(a, n, T(a), u, v);
        Vert(b, n, T(b), u, v); Vert(c, n, T(c), u, v); Vert(d, n, T(d), u, v);
        Tri(i, i + 1, i + 2);
        Tri(i, i + 2, i + 3);
    }

    /// <summary>Flat face with its texture at real-world scale, lined up with its neighbours.</summary>
    public static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 towards, Material m, float tile, bool shadow = true)
    {
        Use(m, (a + c) * 0.5f, shadow);
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - a, d - a);
        Axes(n.normalized, out var u, out var v);
        Flat(a, b, c, d, towards, u, v, tile, Vector3.zero);
    }

    /// <summary>
    /// A picture on a flat panel: the whole texture (or <paramref name="uv"/> of it), upright, seen from the
    /// <paramref name="normal"/> side.
    /// </summary>
    public static void Panel(Vector3 centre, Vector3 normal, float w, float h, Material m, bool shadow = false, Rect? uv = null, Vector3? upward = null)
    {
        Use(m, centre, shadow);
        Vector3 up = upward ?? Vector3.up, r = Vector3.Cross(up, -normal).normalized;
        Rect q = uv ?? new Rect(0f, 0f, 1f, 1f);
        Vector3 x = r * (w * 0.5f), y = up * (h * 0.5f);
        int i = Vert(centre - x - y, normal, new Vector2(q.xMin, q.yMin), r, up);
        Vert(centre - x + y, normal, new Vector2(q.xMin, q.yMax), r, up);
        Vert(centre + x + y, normal, new Vector2(q.xMax, q.yMax), r, up);
        Vert(centre + x - y, normal, new Vector2(q.xMax, q.yMin), r, up);
        Tri(i, i + 1, i + 2);
        Tri(i, i + 2, i + 3);
    }

    // ------------------------------------------------------------------ Boxes

    [System.Flags]
    public enum Side { None = 0, East = 1, West = 2, Top = 4, Bottom = 8, North = 16, South = 32 }   // (+x −x +y −y +z −z)

    /// <summary>
    /// Box by its north-west corner in plan coordinates. <paramref name="solid"/> gives it a collider too.
    /// <paramref name="grain"/>: the texture runs along its longest side (timber) rather than lining up with the world.
    /// </summary>
    public static void Box(float x, float s, float w, float d, float h, Material m, float y = 0f, float tile = 1.5f, bool solid = false,
                           bool shadow = true, Side skip = Side.None, float bevel = 0f, bool grain = false)
    {
        Vector3 c = RE4CityBlock.P(x + w * 0.5f, s + d * 0.5f, y + h * 0.5f), size = new Vector3(w, h, d);
        Box(c, size, Quaternion.identity, m, tile, shadow, skip, bevel, grain);
        if (solid) Solid(c, size, Quaternion.identity, m);
    }

    public static void Box(Vector3 c, Vector3 size, Quaternion q, Material m, float tile = 1.5f, bool shadow = true,
                           Side skip = Side.None, float bevel = 0f, bool grain = false)
    {
        Use(m, c, shadow);
        Vector3 h = size * 0.5f, ax = q * Vector3.right, ay = q * Vector3.up, az = q * Vector3.forward;
        bool local = grain || Mathf.Abs(q.w) < 0.99999f;
        bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
        Vector3 At(float x, float y, float z) => c + ax * x + ay * y + az * z;

        for (int f = 0; f < 6; f++)
        {
            if (((int)skip >> f & 1) != 0) continue;
            int axis = f / 2;
            float sign = f % 2 == 0 ? 1f : -1f;
            Vector3 n = (axis == 0 ? ax : axis == 1 ? ay : az) * sign;
            float x = h.x - (axis == 0 ? 0f : bevel), y = h.y - (axis == 1 ? 0f : bevel), z = h.z - (axis == 2 ? 0f : bevel);
            Vector3 p0, p1, p2, p3, u, v;
            Vector3 from = Vector3.zero;
            if (axis == 0) { p0 = At(sign * x, -y, -z); p1 = At(sign * x, y, -z); p2 = At(sign * x, y, z); p3 = At(sign * x, -y, z); }
            else if (axis == 1) { p0 = At(-x, sign * y, -z); p1 = At(-x, sign * y, z); p2 = At(x, sign * y, z); p3 = At(x, sign * y, -z); }
            else { p0 = At(-x, -y, sign * z); p1 = At(-x, y, sign * z); p2 = At(x, y, sign * z); p3 = At(x, -y, sign * z); }
            if (local)
            {
                // u along the longer side of this face
                Vector3 a1 = axis == 0 ? az : ax, a2 = axis == 1 ? az : ay;
                float l1 = axis == 0 ? h.z : h.x, l2 = axis == 1 ? h.z : h.y;
                u = l1 >= l2 ? a1 : a2;
                v = l1 >= l2 ? a2 : a1;
                from = c + new Vector3(c.y * 0.37f, c.z * 0.71f, c.x * 0.53f);   // no two boards quite the same
            }
            else Axes(n, out u, out v);
            Flat(p0, p1, p2, p3, n, u, v, tile, from);
        }
        if (bevel <= 0f) return;

        // Chamfered edges, then the corners
        for (int e = 0; e < 12; e++)
        {
            int run = e / 4;
            float s1 = (e & 1) == 0 ? 1f : -1f, s2 = (e & 2) == 0 ? 1f : -1f;
            Vector3 A(float t, bool first)   // on the first or second of the two faces that meet here
            {
                float i1 = first ? 0f : bevel, i2 = first ? bevel : 0f;
                if (run == 0) return At(t * (h.x - bevel), s1 * (h.y - i1), s2 * (h.z - i2));
                if (run == 1) return At(s1 * (h.x - i1), t * (h.y - bevel), s2 * (h.z - i2));
                return At(s1 * (h.x - i1), s2 * (h.y - i2), t * (h.z - bevel));
            }
            Vector3 dir = run == 0 ? ay * s1 + az * s2 : run == 1 ? ax * s1 + az * s2 : ax * s1 + ay * s2;
            Axes(dir.normalized, out var u, out var v);
            Flat(A(-1f, true), A(1f, true), A(1f, false), A(-1f, false), dir, u, v, tile, Vector3.zero);
        }
        for (int k = 0; k < 8; k++)
        {
            float sx = (k & 1) == 0 ? 1f : -1f, sy = (k & 2) == 0 ? 1f : -1f, sz = (k & 4) == 0 ? 1f : -1f;
            Vector3 a = At(sx * h.x, sy * (h.y - bevel), sz * (h.z - bevel)), b = At(sx * (h.x - bevel), sy * h.y, sz * (h.z - bevel)),
                    d = At(sx * (h.x - bevel), sy * (h.y - bevel), sz * h.z);
            Vector3 n = (ax * sx + ay * sy + az * sz).normalized;
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), n) < 0f) { var t = b; b = d; d = t; }
            Axes(n, out var u, out var v);
            int i = Vert(a, n, new Vector2(Vector3.Dot(a, u), Vector3.Dot(a, v)) / tile, u, v);
            Vert(b, n, new Vector2(Vector3.Dot(b, u), Vector3.Dot(b, v)) / tile, u, v);
            Vert(d, n, new Vector2(Vector3.Dot(d, u), Vector3.Dot(d, v)) / tile, u, v);
            Tri(i, i + 1, i + 2);
        }
    }

    /// <summary>Beam or board from a to b: <paramref name="w"/> wide, <paramref name="h"/> thick, its top face level across.</summary>
    public static GameObject Beam(Vector3 a, Vector3 b, float w, float h, Material m, float tile = 1.5f, bool solid = false, bool shadow = true, float bevel = 0f)
    {
        Vector3 d = b - a;
        var q = Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
        var size = new Vector3(w, h, d.magnitude);
        Box((a + b) * 0.5f, size, q, m, tile, shadow, Side.None, bevel, true);
        return solid ? Solid((a + b) * 0.5f, size, q, m) : null;
    }

    // ------------------------------------------------------------------ Round things

    /// <summary>Pipe or pole from a to b, <paramref name="r"/> in radius (tapering to <paramref name="r1"/> if given).</summary>
    public static void Tube(Vector3 a, Vector3 b, float r, Material m, int sides = 8, bool caps = true, bool shadow = true, float r1 = -1f, float tile = 1f)
    {
        if (r1 < 0f) r1 = r;
        float len = (b - a).magnitude;
        if (caps) Lathe(a, b - a, m, sides, false, shadow, tile, new Vector2(0f, 0f), new Vector2(r, 0f), new Vector2(r1, len), new Vector2(0f, len));
        else Lathe(a, b - a, m, sides, false, shadow, tile, new Vector2(r, 0f), new Vector2(r1, len));
    }

    /// <summary>A pipe through a run of points, with ball joints at the bends.</summary>
    public static void Pipe(float r, Material m, int sides, bool shadow, params Vector3[] p)
    {
        for (int i = 0; i + 1 < p.Length; i++)
        {
            Tube(p[i], p[i + 1], r, m, sides, i == 0 || i + 2 == p.Length, shadow);
            if (i > 0) Ball(p[i], r * 1.04f, m, sides, shadow);
        }
    }

    public static void Ball(Vector3 c, float r, Material m, int sides = 8, bool shadow = true, float squash = 1f)
    {
        int rings = Mathf.Max(3, sides / 2);
        var prof = new Vector2[rings + 1];
        for (int i = 0; i <= rings; i++)
        {
            float t = i * Mathf.PI / rings;
            prof[i] = new Vector2(Mathf.Sin(t) * r, -Mathf.Cos(t) * r * squash);
        }
        prof[0].x = prof[rings].x = 0f;
        Lathe(c, Vector3.up, m, sides, true, shadow, 1f, prof);
    }

    /// <summary>A squashed ball, <paramref name="size"/> across each way: heaps, bags, cushions.</summary>
    public static void Blob(Vector3 c, Vector3 size, Material m, int sides = 10, bool shadow = true, Quaternion? turn = null, float tile = 1f)
    {
        Use(m, c, shadow);
        int rings = Mathf.Max(4, sides / 2), first = cur.v.Count;
        Vector3 h = size * 0.5f;
        var q = turn ?? Quaternion.identity;
        for (int j = 0; j <= rings; j++)
            for (int i = 0; i <= sides; i++)
            {
                float t = j * Mathf.PI / rings, a = i * 2f * Mathf.PI / sides;
                var d = new Vector3(Mathf.Sin(t) * Mathf.Cos(a), -Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(a));
                Vector3 n = q * new Vector3(d.x / h.x, d.y / h.y, d.z / h.z).normalized;
                Vector3 round = q * new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vert(c + q * Vector3.Scale(d, h), n, new Vector2(i * Mathf.Max(1f, Mathf.Round(size.x * 3f / tile)) / sides, j * size.y * 1.6f / tile / rings), round, Vector3.Cross(round, n));
            }
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < sides; i++)
            {
                int p = first + j * (sides + 1) + i, r = p + sides + 1;
                if (j > 0) Tri(p, r, p + 1);
                if (j < rings - 1) Tri(p + 1, r, r + 1);
            }
    }

    /// <summary>
    /// Something turned: the profile (radius, distance along the axis from <paramref name="o"/>) spun round
    /// <paramref name="axis"/>. <paramref name="smooth"/> rounds it lengthways too; otherwise each step has a crisp edge.
    /// Profile points run along the axis for an outside surface.
    /// </summary>
    public static void Lathe(Vector3 o, Vector3 axis, Material m, int sides, bool smooth, bool shadow, float tile, params Vector2[] prof)
    {
        Use(m, o + axis * 0.5f, shadow);
        axis.Normalize();
        Vector3 ex = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, ez = Vector3.Cross(axis, ex);
        Vector2 N(int seg) { var d = prof[seg + 1] - prof[seg]; return new Vector2(d.y, -d.x).normalized; }
        float along = 0f;
        for (int k = 0; k + 1 < prof.Length; k++)
        {
            float len = (prof[k + 1] - prof[k]).magnitude;
            if (len < 1e-6f) continue;
            Vector2 n0 = N(k), n1 = n0;
            if (smooth)
            {
                if (k > 0) n0 = (n0 + N(k - 1)).normalized;
                if (k + 2 < prof.Length) n1 = (n1 + N(k + 1)).normalized;
            }
            float girth = Mathf.Max(prof[k].x, prof[k + 1].x) * 2f * Mathf.PI, reps = Mathf.Max(1f, Mathf.Round(girth / tile));
            int first = cur.v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float t = i * 2f * Mathf.PI / sides;
                Vector3 r = ex * Mathf.Cos(t) + ez * Mathf.Sin(t), round = ez * Mathf.Cos(t) - ex * Mathf.Sin(t);
                Vert(o + r * prof[k].x + axis * prof[k].y, (r * n0.x + axis * n0.y).normalized, new Vector2(i * reps / sides, along / tile), round, axis);
                Vert(o + r * prof[k + 1].x + axis * prof[k + 1].y, (r * n1.x + axis * n1.y).normalized, new Vector2(i * reps / sides, (along + len) / tile), round, axis);
            }
            for (int i = 0; i < sides; i++)
            {
                int q = first + i * 2;
                if (prof[k].x > 1e-5f) Tri(q, q + 2, q + 1);
                if (prof[k + 1].x > 1e-5f) Tri(q + 1, q + 2, q + 3);
            }
            along += len;
        }
    }

    // ------------------------------------------------------------------ Shaped things

    /// <summary>
    /// A straight length of moulding or a bar of any (outward-bulging) section: the outline, in metres along
    /// <paramref name="right"/> and <paramref name="up"/> from a, carried from a to b and closed at both ends.
    /// </summary>
    public static void Prism(Vector3 a, Vector3 b, Vector3 right, Vector3 up, Material m, float tile, bool shadow, params Vector2[] outline)
    {
        Use(m, (a + b) * 0.5f, shadow);
        Vector2 mid = Vector2.zero;
        foreach (var p in outline) mid += p / outline.Length;
        Vector3 along = (b - a).normalized;
        Vector3 W(Vector2 p) => right * p.x + up * p.y;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 p = outline[i], q = outline[(i + 1) % outline.Length];
            Vector2 e = q - p, outward = new Vector2(e.y, -e.x);
            if (Vector2.Dot(outward, (p + q) * 0.5f - mid) < 0f) outward = -outward;
            Flat(a + W(p), a + W(q), b + W(q), b + W(p), W(outward), along, W(e.normalized), tile, a);
        }
        for (int end = 0; end < 2; end++)
        {
            Vector3 o = end == 0 ? a : b, n = end == 0 ? -along : along;
            Axes(n, out var u, out var v);
            int first = cur.v.Count;
            foreach (var p in outline) { Vector3 w = o + W(p); Vert(w, n, new Vector2(Vector3.Dot(w, u), Vector3.Dot(w, v)) / tile, u, v); }
            bool flip = Vector3.Dot(Vector3.Cross(W(outline[1] - outline[0]), W(outline[2] - outline[0])), n) < 0f;
            for (int i = 1; i + 1 < outline.Length; i++) { if (flip) Tri(first, first + i + 1, first + i); else Tri(first, first + i, first + i + 1); }
        }
    }

    /// <summary>
    /// Skin stretched over a row of cross-sections (all with the same number of points, going round the same way):
    /// car bodies. Edges sharper than <paramref name="crease"/> degrees stay crisp. The end sections are closed off.
    /// </summary>
    public static void Loft(Vector3[][] rings, Material m, float tile, float crease = 38f, bool caps = true, bool shadow = true)
    {
        int R = rings.Length, S = rings[0].Length;
        Vector3 centre = Vector3.zero;
        var mid = new Vector3[R];
        for (int r = 0; r < R; r++) { foreach (var p in rings[r]) mid[r] += p / S; centre += mid[r] / R; }
        Use(m, centre, shadow);

        var fn = new Vector3[(R - 1) * S];
        bool flip = false;
        for (int r = 0; r + 1 < R; r++)
            for (int i = 0; i < S; i++)
            {
                Vector3 a = rings[r][i], b = rings[r + 1][i], c = rings[r + 1][(i + 1) % S], d = rings[r][(i + 1) % S];
                fn[r * S + i] = Vector3.Cross(c - a, d - b).normalized;
            }
        float vote = 0f;
        for (int r = 0; r + 1 < R; r++)
            for (int i = 0; i < S; i++)
                vote += Mathf.Sign(Vector3.Dot(fn[r * S + i], (rings[r][i] + rings[r + 1][(i + 1) % S]) * 0.5f - (mid[r] + mid[r + 1]) * 0.5f));
        if (vote < 0f) { flip = true; for (int i = 0; i < fn.Length; i++) fn[i] = -fn[i]; }

        float cos = Mathf.Cos(crease * Mathf.Deg2Rad);
        for (int r = 0; r + 1 < R; r++)
            for (int i = 0; i < S; i++)
            {
                Vector3 n0 = fn[r * S + i];
                if (n0 == Vector3.zero) continue;
                Vector3 Smooth(int rr, int side)   // the faces that meet at this corner and nearly line up with this one
                {
                    Vector3 sum = Vector3.zero;
                    for (int dr = -1; dr <= 0; dr++)
                        for (int di = -1; di <= 0; di++)
                        {
                            int fr = rr + dr, fi = (side + di + S) % S;
                            if (fr < 0 || fr > R - 2) continue;
                            if (Vector3.Dot(fn[fr * S + fi], n0) > cos) sum += fn[fr * S + fi];
                        }
                    return sum == Vector3.zero ? n0 : sum.normalized;
                }
                int j = (i + 1) % S;
                Axes(n0, out var u, out var v);
                int k = cur.v.Count;
                void V(int rr, int side) { Vector3 p = rings[rr][side]; Vert(p, Smooth(rr, side), new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)) / tile, u, v); }
                V(r, i); V(r + 1, i); V(r + 1, j); V(r, j);
                if (flip) { Tri(k, k + 2, k + 1); Tri(k, k + 3, k + 2); }
                else { Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3); }
            }
        if (!caps) return;
        for (int end = 0; end < 2; end++)
        {
            var ring = rings[end == 0 ? 0 : R - 1];
            Vector3 n = (end == 0 ? mid[0] - mid[1] : mid[R - 1] - mid[R - 2]).normalized;
            Axes(n, out var u, out var v);
            int first = cur.v.Count;
            foreach (var p in ring) Vert(p, n, new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)) / tile, u, v);
            bool turn = Vector3.Dot(Vector3.Cross(ring[1] - ring[0], ring[2] - ring[0]), n) < 0f;
            for (int i = 1; i + 1 < S; i++) { if (turn) Tri(first, first + i + 1, first + i); else Tri(first, first + i, first + i + 1); }
        }
    }

    // ------------------------------------------------------------------ Taking in ready-made objects

    /// <summary>
    /// A ready-made shape, in its own space, scaled, turned and set down at <paramref name="at"/> (see <see cref="RE4CityModels"/>).
    /// </summary>
    public static void Shape(Vector3[] v, Vector3[] n, Vector4[] tan, Vector2[] uv, int[] tri, Vector3 at, Quaternion by, Vector3 scale, Material m, bool shadow = true)
    {
        Use(m, at, shadow);
        if (turned) { at = Placed(at); by = turn * by; }
        int first = cur.v.Count;
        var inv = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        for (int i = 0; i < v.Length; i++)
        {
            cur.v.Add(at + by * Vector3.Scale(v[i], scale));
            cur.n.Add((by * Vector3.Scale(n[i], inv)).normalized);
            cur.uv.Add(uv[i]);
            Vector3 w = (by * Vector3.Scale(new Vector3(tan[i].x, tan[i].y, tan[i].z), scale)).normalized;
            cur.tan.Add(new Vector4(w.x, w.y, w.z, tan[i].w));
        }
        foreach (int i in tri) cur.tri.Add(first + i);
    }

    struct Source { public Vector3[] v, n; public Vector2[] uv; public Vector4[] tan; public int[] tri; }
    static readonly Dictionary<Mesh, Source> read = new Dictionary<Mesh, Source>();

    /// <summary>Fold an object that never moves (and has no collider) into the scenery, and delete it.</summary>
    public static void Absorb(GameObject go)
    {
        var mf = go.GetComponent<MeshFilter>();
        var r = go.GetComponent<MeshRenderer>();
        if (!mf || !mf.sharedMesh || !r || !r.enabled) return;
        if (!read.TryGetValue(mf.sharedMesh, out var src))
        {
            var mesh = mf.sharedMesh;
            src = new Source { v = mesh.vertices, n = mesh.normals, uv = mesh.uv, tan = mesh.tangents, tri = mesh.triangles };
            read[mesh] = src;
        }
        var t = go.transform;
        Use(r.sharedMaterial, r.bounds.center, r.shadowCastingMode != ShadowCastingMode.Off);
        int first = cur.v.Count;
        Vector3 inv = t.lossyScale;
        inv = new Vector3(1f / Mathf.Max(Mathf.Abs(inv.x), 1e-6f), 1f / Mathf.Max(Mathf.Abs(inv.y), 1e-6f), 1f / Mathf.Max(Mathf.Abs(inv.z), 1e-6f));
        var q = t.rotation;
        for (int i = 0; i < src.v.Length; i++)
        {
            cur.v.Add(t.TransformPoint(src.v[i]));
            cur.n.Add((q * Vector3.Scale(src.n[i], inv)).normalized);
            cur.uv.Add(src.uv.Length > i ? src.uv[i] : Vector2.zero);
            if (src.tan.Length > i)
            {
                Vector3 w = (q * Vector3.Scale(new Vector3(src.tan[i].x, src.tan[i].y, src.tan[i].z), t.lossyScale)).normalized;
                cur.tan.Add(w == Vector3.zero ? new Vector4(1f, 0f, 0f, 1f) : new Vector4(w.x, w.y, w.z, src.tan[i].w));
            }
            else cur.tan.Add(new Vector4(1f, 0f, 0f, 1f));
        }
        foreach (int i in src.tri) cur.tri.Add(first + i);
        Object.Destroy(go);
    }
}
