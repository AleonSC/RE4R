using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Pictures of everything that goes in the case, taken of the real models: guns in profile, rounds, magazines, bolts and
/// grenades standing up, first aid, the knife. <see cref="Snap"/> notes down what a model is made of while it's at rest,
/// and the picture itself is drawn in software the first time it's wanted (<see cref="Work"/>, mostly on another thread),
/// so it needs no camera and doesn't depend on the light in the level.
/// </summary>
public static class RE4ItemIcons
{
    const int Widest = 500, Tallest = 190, Fine = 2; // in pixels; and samples across each

    struct Part { public Mesh mesh; public Matrix4x4 at; public Material mat; }

    class Picture
    {
        public readonly List<Part> parts = new List<Part>();
        public Quaternion view;                      // the camera's
        public Texture2D tex;
        public bool wanted;
        public Task<(Color32[] px, int w, int h)> drawing;
    }

    static readonly Dictionary<(int kind, bool weapon, bool mines), Picture> pictures = new Dictionary<(int, bool, bool), Picture>();
    const int Aid = -1, KnifeKey = -2;

    // ------------------------------------------------------------------ asking for them

    /// <summary>The picture of a gun, of its ammo or of its mine bolts; no gun: first aid. Null until it's drawn.</summary>
    public static Texture2D Of(RE4Gun gun, bool weapon, bool mines) => Want((gun ? (int)gun.kind : Aid, weapon, mines));

    public static Texture2D Knife => Want((KnifeKey, true, false));

    static Texture2D Want((int, bool, bool) key)
    {
        if (!pictures.TryGetValue(key, out var p)) return null;
        p.wanted = true;
        return p.tex;
    }

    /// <summary>
    /// Gets pictures that have been asked for drawn: reads what they're made of, which only this thread may, until this
    /// frame's share of the time is up, and picks up the ones that are done.
    /// </summary>
    public static void Work()
    {
        float until = Time.realtimeSinceStartup + 0.012f;
        foreach (var p in pictures.Values)
        {
            if (!p.wanted || p.tex) continue;
            if (p.drawing == null)
            {
                var shapes = Read(p);
                p.drawing = Task.Run(() => Render(shapes));
            }
            else if (p.drawing.IsCompleted)
            {
                var (px, w, h) = p.drawing.Result;
                p.tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "ItemPicture" };
                p.tex.SetPixels32(px);
                p.tex.Apply(true, true);
                p.drawing = null;
            }
            else continue;
            if (Time.realtimeSinceStartup > until) return;
        }
    }

    /// <summary>As large as fits in <paramref name="r"/>, in the middle; <paramref name="turned"/> a quarter clockwise.</summary>
    public static void Draw(Rect r, Texture2D tex, bool turned = false)
    {
        if (!tex || r.width < 4f || r.height < 4f) return;
        float w = tex.width, h = tex.height, k = turned ? Mathf.Min(r.width / h, r.height / w) : Mathf.Min(r.width / w, r.height / h);
        var at = new Rect(r.center.x - w * k * 0.5f, r.center.y - h * k * 0.5f, w * k, h * k);
        var was = GUI.matrix;
        if (turned) GUIUtility.RotateAroundPivot(90f, r.center);
        GUI.DrawTexture(at, tex);
        GUI.matrix = was;
    }

    static Texture2D glow;

    /// <summary>Soft light in the middle of a tile, so dark things stand out on it.</summary>
    public static Texture2D Glow
    {
        get
        {
            if (glow) return glow;
            const int s = 64;
            glow = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f, a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    px[y * s + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            glow.SetPixels32(px);
            glow.Apply(false, true);
            return glow;
        }
    }

    // ------------------------------------------------------------------ what they're made of

    /// <summary>Notes down every model while the guns are at rest. Cheap: nothing is drawn yet.</summary>
    public static void Prepare(RE4Gun[] guns, RE4Knife knife)
    {
        foreach (var g in guns)
        {
            if (!g) continue;
            if (!g.IsThrowable) Snap(((int)g.kind, true, false), g.Model, ViewOf(g.kind), g.InPicture);
            Build(((int)g.kind, false, false), AmmoView(g.kind), root => Ammo(root, g.kind));
        }
        Build(((int)RE4Gun.Kind.BoltThrower, false, true), Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(0f, 0f, -45f), root =>
        {
            var b = RE4Bolt.BuildMesh(root, true, out _);
            b.localScale = new Vector3(1.8f, 1.8f, 0.7f);              // the mine is what counts
        });
        Build((Aid, false, false), Quaternion.Euler(28f, -28f, 0f), root => RE4AmmoBox.BuildKit(root));
        if (knife) Snap((KnifeKey, true, false), knife.Model, Quaternion.Euler(0f, -90f, 0f), _ => true);
    }

    /// <summary>Guns are seen from their right, muzzle to the right; a little from the front and above.</summary>
    static Quaternion ViewOf(RE4Gun.Kind k)
    {
        switch (k)
        {
            case RE4Gun.Kind.BoltThrower: return Quaternion.Euler(38f, -62f, 0f);                          // the bow is the width of it
            case RE4Gun.Kind.Pistol: case RE4Gun.Kind.Magnum: case RE4Gun.Kind.TMP: return Quaternion.Euler(8f, -104f, 0f);
            default: return Quaternion.Euler(8f, -98f, 0f);
        }
    }

    static Quaternion AmmoView(RE4Gun.Kind k) =>
        k == RE4Gun.Kind.RocketLauncher ? Quaternion.Euler(14f, -112f, 0f) :
        k == RE4Gun.Kind.Grenade || k == RE4Gun.Kind.FlashGrenade || k == RE4Gun.Kind.IncendiaryGrenade ? Quaternion.Euler(10f, -24f, 0f) :
        Quaternion.Euler(16f, 0f, 0f);

    static void Ammo(Transform root, RE4Gun.Kind k)
    {
        var brass = RE4WeaponLook.Metal(0.62f, 0.47f, 0.20f);
        var copper = RE4WeaponLook.Metal(0.60f, 0.33f, 0.18f);
        switch (k)
        {
            case RE4Gun.Kind.Pistol:
                for (int i = 0; i < 3; i++) Round(root, (i - 1) * 0.0125f, i == 1 ? -0.008f : 0f, 0.0049f, 0.019f, 0.0045f, 0.0105f, brass, copper);
                break;
            case RE4Gun.Kind.Magnum:
                for (int i = 0; i < 3; i++) Round(root, (i - 1) * 0.0145f, i == 1 ? -0.009f : 0f, 0.0056f, 0.032f, 0.0052f, 0.0125f, brass, RE4WeaponLook.Metal(0.34f, 0.33f, 0.35f), 0.0066f);
                break;
            case RE4Gun.Kind.Sniper:
                for (int i = 0; i < 3; i++) Round(root, (i - 1) * 0.0150f, i == 1 ? -0.009f : 0f, 0.0060f, 0.046f, 0.0040f, 0.026f, brass, copper, 0f, 0.0042f);
                break;
            case RE4Gun.Kind.Shotgun:
                if (RE4Models.Has("ShotgunShell"))
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var s = RE4Models.Whole("ShotgunShell", "Shell", root);
                        s.localRotation = Quaternion.Euler(-90f, 0f, 0f);                                         // stood on its brass
                        s.localPosition = new Vector3((i - 1) * 0.0235f, 0.031f, i == 1 ? -0.012f : 0f);
                    }
                    break;
                }
                var red = RE4WeaponLook.Polymer(0.50f, 0.07f, 0.05f);
                for (int i = 0; i < 3; i++)
                {
                    float x = (i - 1) * 0.0215f, z = i == 1 ? -0.012f : 0f;
                    Can(root, x, 0.003f, z, 0.0108f, 0.006f, brass);
                    Can(root, x, 0.010f, z, 0.0100f, 0.012f, brass);
                    Can(root, x, 0.036f, z, 0.0098f, 0.040f, red);
                    Can(root, x, 0.057f, z, 0.0080f, 0.003f, red);
                }
                break;
            case RE4Gun.Kind.Rifle:
                Magazine(root, 0f, 0.030f, 0.066f, 0.020f, brass, copper, 0.0050f);
                Round(root, -0.030f, -0.012f, 0.0050f, 0.036f, 0.0032f, 0.020f, brass, copper, 0f, 0.0034f);
                Round(root, 0.030f, -0.012f, 0.0050f, 0.036f, 0.0032f, 0.020f, brass, copper, 0f, 0.0034f);
                break;
            case RE4Gun.Kind.TMP:
                Magazine(root, 0f, 0.030f, 0.105f, 0.022f, brass, copper, 0.0052f);
                Round(root, -0.026f, -0.012f, 0.0052f, 0.019f, 0.0047f, 0.0105f, brass, copper);
                Round(root, 0.026f, -0.012f, 0.0052f, 0.019f, 0.0047f, 0.0105f, brass, copper);
                break;
            case RE4Gun.Kind.BoltThrower:
                for (int i = 0; i < 3; i++)
                {
                    var b = RE4Bolt.BuildMesh(root, false, out _);
                    b.localRotation = Quaternion.Euler(0f, 0f, (1 - i) * 7f) * Quaternion.Euler(-90f, 0f, 0f);   // points up, fanned out
                    b.localPosition = b.localRotation * new Vector3(0f, 0f, 0.4f) + new Vector3((i - 1) * 0.012f, 0f, i == 1 ? -0.02f : 0f);
                    b.localScale = new Vector3(1.6f, 1.6f, 0.75f);                                            // or they'd be a hair wide
                }
                break;
            case RE4Gun.Kind.RocketLauncher: RE4Rocket.BuildMesh(root, false); break;
            default:
                RE4Grenade.BuildMesh(root, out _, live: false, flash: k == RE4Gun.Kind.FlashGrenade, fire: k == RE4Gun.Kind.IncendiaryGrenade);
                break;
        }
    }

    static void Can(Transform root, float x, float y, float z, float radius, float height, Material m) =>
        Prims.Make(PrimitiveType.Cylinder, root, new Vector3(x, y, z), new Vector3(radius * 2f, height * 0.5f, radius * 2f), m, false);

    /// <summary>A cartridge standing on its base: rim, case (necked down to <paramref name="neck"/> if it has one), bullet.</summary>
    static void Round(Transform root, float x, float z, float radius, float length, float bullet, float tip, Material brass, Material lead, float rim = 0f, float neck = 0f)
    {
        Can(root, x, 0.0008f, z, rim > 0f ? rim : radius * 1.02f, 0.0016f, brass);
        Can(root, x, 0.0022f, z, radius * 0.84f, 0.0016f, brass);
        Can(root, x, length * 0.5f + 0.0028f, z, radius, length, brass);
        float top = length + 0.0028f;
        if (neck > 0f)
        {
            Prims.Make(PrimitiveType.Sphere, root, new Vector3(x, top, z), new Vector3(radius * 2f, radius * 2.2f, radius * 2f), brass, false);
            Can(root, x, top + radius * 0.9f, z, neck, radius * 1.4f, brass);
            top += radius * 1.6f;
        }
        Prims.Make(PrimitiveType.Sphere, root, new Vector3(x, top, z), new Vector3(bullet * 2f, tip * 2f, bullet * 2f), lead, false);
    }

    /// <summary>A magazine seen from the side, with the top round showing.</summary>
    static void Magazine(Transform root, float x, float wide, float tall, float deep, Material brass, Material copper, float round)
    {
        var body = RE4WeaponLook.Metal(0.17f, 0.17f, 0.19f);
        var rib = RE4WeaponLook.Metal(0.10f, 0.10f, 0.11f);
        RE4WeaponLook.Box(root, x, tall * 0.5f, 0f, wide, tall, deep, body);
        for (int i = 1; i <= 3; i++) RE4WeaponLook.Box(root, x, tall * (0.08f + 0.21f * i), -deep * 0.5f, wide * 0.78f, tall * 0.045f, 0.003f, rib);
        RE4WeaponLook.Box(root, x, 0.002f, 0f, wide + 0.005f, 0.008f, deep + 0.004f, rib);
        // lying on top, pointing right
        var lie = Quaternion.Euler(0f, 0f, 90f);
        float y = tall + round * 0.55f;
        Prims.Make(PrimitiveType.Cylinder, root, new Vector3(x - wide * 0.14f, y, 0f), new Vector3(round * 2f, wide * 0.32f, round * 2f), brass, false, lie);
        Prims.Make(PrimitiveType.Sphere, root, new Vector3(x + wide * 0.18f, y, 0f), new Vector3(wide * 0.62f, round * 1.8f, round * 1.8f), copper, false);
    }

    static void Build((int, bool, bool) key, Quaternion view, System.Action<Transform> make)
    {
        if (pictures.TryGetValue(key, out var had) && had.tex) return;
        var root = new GameObject("ItemPicture");
        make(root.transform);
        Snap(key, root.transform, view, _ => true);
        root.SetActive(false);
        Object.Destroy(root);
    }

    static void Snap((int, bool, bool) key, Transform model, Quaternion view, System.Predicate<Transform> show)
    {
        if (!model || pictures.TryGetValue(key, out var had) && had.tex) return;
        var p = new Picture { view = view, wanted = had != null && had.wanted };
        var toModel = model.worldToLocalMatrix;
        void Walk(Transform t)
        {
            if (t.TryGetComponent<MeshFilter>(out var mf) && t.TryGetComponent<MeshRenderer>(out var r) && mf.sharedMesh && r.sharedMaterial)
                p.parts.Add(new Part { mesh = mf.sharedMesh, at = toModel * t.localToWorldMatrix, mat = r.sharedMaterial });
            foreach (Transform c in t) if (c.gameObject.activeSelf && show(c)) Walk(c);
        }
        Walk(model);
        if (p.parts.Count > 0) pictures[key] = p;
    }

    // ------------------------------------------------------------------ drawing one

    struct Corner { public Vector3 p, n; public Vector2 uv; }

    /// <summary>What a material looks like, taken apart.</summary>
    struct Paint
    {
        public Color color, emission;
        public Color32[] px, mask;                   // mask: metal in red, crevices in green, shine in alpha (RE4Models)
        public int w, h, maskW, maskH;
        public Vector2 scale, offset;
        public float metal, gloss;
    }

    /// <summary>A part, read out of its mesh and material.</summary>
    struct Shape
    {
        public Vector3[] v, n;
        public Vector2[] uv;
        public int[] t;
        public Matrix4x4 at, back;                   // to the camera; and for normals, whatever the scale
        public Paint paint;
    }

    static List<Shape> Read(Picture p)
    {
        // Into the camera's space: x right, y up, z away
        var toView = Matrix4x4.Rotate(Quaternion.Inverse(p.view));
        var known = new Dictionary<Material, Paint>();
        var shapes = new List<Shape>();
        foreach (var part in p.parts)
        {
            if (!known.TryGetValue(part.mat, out var paint)) known[part.mat] = paint = PaintOf(part.mat);
            var at = toView * part.at;
            shapes.Add(new Shape { v = part.mesh.vertices, n = part.mesh.normals, uv = part.mesh.uv, t = part.mesh.triangles, at = at, back = at.inverse.transpose, paint = paint });
        }
        return shapes;
    }

    static (Color32[] px, int w, int h) Render(List<Shape> shapes)
    {
        var corners = new List<Corner[]>();
        Vector2 min = Vector2.one * float.MaxValue, max = -min;
        foreach (var shape in shapes)
        {
            Vector3[] v = shape.v, n = shape.n;
            var uv = shape.uv;
            Matrix4x4 at = shape.at, back = shape.back;
            var c = new Corner[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                c[i].p = at.MultiplyPoint3x4(v[i]);
                c[i].n = i < n.Length ? back.MultiplyVector(n[i]).normalized : Vector3.back;
                if (i < uv.Length) c[i].uv = uv[i];
                min = Vector2.Min(min, c[i].p);
                max = Vector2.Max(max, c[i].p);
            }
            corners.Add(c);
        }

        const int edge = 5 * Fine;                                    // room for the outline
        Vector2 size = max - min;
        float scale = Fine * Mathf.Min(Widest / Mathf.Max(size.x, 1e-4f), Tallest / Mathf.Max(size.y, 1e-4f));
        int w = (Mathf.CeilToInt(size.x * scale) + 2 * edge + Fine) / Fine, h = (Mathf.CeilToInt(size.y * scale) + 2 * edge + Fine) / Fine;
        int W = w * Fine, H = h * Fine;
        var far = new float[W * H];                                   // how far off what's seen there is,
        var seen = new int[W * H];                                    // and which triangle it is, counted from 1
        for (int i = 0; i < far.Length; i++) far[i] = float.MaxValue;
        var tris = new List<Corner>();
        var ends = new int[shapes.Count];
        var paints = new Paint[ends.Length];

        for (int k = 0; k < shapes.Count; k++)
        {
            var c = corners[k];
            for (int i = 0; i < c.Length; i++) c[i].p = new Vector3((c[i].p.x - min.x) * scale + edge, (c[i].p.y - min.y) * scale + edge, c[i].p.z);
            var t = shapes[k].t;
            for (int i = 0; i < t.Length; i += 3)
            {
                Corner a = c[t[i]], b = c[t[i + 1]], d = c[t[i + 2]];
                if (Area(a.p, b.p, d.p) > -1e-5f) continue;           // turned away (faces wind clockwise)
                tris.Add(a); tris.Add(b); tris.Add(d);
                Fill(a.p, b.p, d.p, tris.Count / 3, far, seen, W, H);
            }
            ends[k] = tris.Count / 3;
            paints[k] = shapes[k].paint;
        }

        // Down to size
        var body = new float[w * h];                                  // how much of each pixel is covered
        var line = new float[w * h];
        var small = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color sum = Color.clear, shade = Color.clear;
                int last = 0;
                for (int j = 0; j < Fine; j++)
                    for (int i = 0; i < Fine; i++)
                    {
                        int sx = x * Fine + i, sy = y * Fine + j, id = seen[sy * W + sx];
                        if (id == 0) continue;
                        if (id != last)                               // the same triangle hardly changes within a pixel
                        {
                            last = id;
                            int part = 0;
                            while (ends[part] < id) part++;
                            Corner a = tris[id * 3 - 3], b = tris[id * 3 - 2], c = tris[id * 3 - 1];
                            var at = new Vector3(sx + 0.5f, sy + 0.5f, 0f);
                            float all = Area(a.p, b.p, c.p), u = Area(a.p, at, c.p) / all, v = Area(a.p, b.p, at) / all, t = 1f - u - v;
                            shade = Shade((a.n * t + b.n * u + c.n * v).normalized, a.uv * t + b.uv * u + c.uv * v, paints[part]);
                        }
                        sum += shade;                                 // (alpha 1)
                    }
                int q = y * w + x;
                body[q] = line[q] = sum.a / (Fine * Fine);
                if (sum.a > 0f) small[q] = sum / sum.a;
            }

        // A thin dark line round it all, spread from the pixels along its edge
        for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
            {
                int q = y * w + x;
                if (body[q] == 0f || body[q - 1] == 1f && body[q + 1] == 1f && body[q - w] == 1f && body[q + w] == 1f) continue;
                for (int j = -3; j <= 3; j++)
                    for (int i = -3; i <= 3; i++)
                    {
                        int X = x + i, Y = y + j;
                        if (X < 0 || Y < 0 || X >= w || Y >= h) continue;
                        line[Y * w + X] = Mathf.Max(line[Y * w + X], body[q] * Mathf.Clamp01(3.5f - Mathf.Sqrt(i * i + j * j)) * 0.8f);
                    }
            }
        var px = new Color32[w * h];
        for (int q = 0; q < px.Length; q++)
        {
            if (line[q] == 0f) continue;
            var c = small[q] * (body[q] / line[q]);
            c.a = line[q];
            px[q] = c;
        }
        return (px, w, h);
    }

    static float Area(Vector3 a, Vector3 b, Vector3 c) => (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);

    static void Fill(Vector3 a, Vector3 b, Vector3 c, int id, float[] far, int[] seen, int W, int H)
    {
        int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
        float area = Area(a, b, c), dzx = ((b.z - a.z) * (c.y - a.y) - (c.z - a.z) * (b.y - a.y)) / area, dzy = ((c.z - a.z) * (b.x - a.x) - (b.z - a.z) * (c.x - a.x)) / area;
        for (int y = y0; y <= y1; y++)
        {
            // Where this row goes in and out of it
            float at = y + 0.5f, x0 = float.MaxValue, x1 = float.MinValue;
            Cross(a, b, at, ref x0, ref x1);
            Cross(b, c, at, ref x0, ref x1);
            Cross(c, a, at, ref x0, ref x1);
            if (x0 > x1) continue;                                    // misses it: these are still +-MaxValue, which as ints would be the whole row
            int from = Mathf.Max(0, Mathf.CeilToInt(x0 - 0.5f)), to = Mathf.Min(W - 1, Mathf.CeilToInt(x1 - 0.5f) - 1);
            for (int x = from; x <= to; x++)
            {
                float z = a.z + (x + 0.5f - a.x) * dzx + (at - a.y) * dzy;
                int q = y * W + x;
                if (z >= far[q]) continue;
                far[q] = z;
                seen[q] = id;
            }
        }
    }

    static void Cross(Vector3 a, Vector3 b, float y, ref float x0, ref float x1)
    {
        if (a.y <= y == b.y <= y) return;
        float x = a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x);
        if (x < x0) x0 = x;
        if (x > x1) x1 = x;
    }

    static readonly Vector3 Key = new Vector3(-0.45f, 0.75f, -0.50f).normalized, Side = new Vector3(0.75f, 0.10f, -0.65f).normalized;

    /// <summary>A table-top studio: a big light up on the left, a weaker one on the right, a bright strip behind for the edges.</summary>
    static Color Shade(Vector3 n, Vector2 uv, in Paint m)
    {
        Color c = m.color;
        float metal = m.metal, gloss = m.gloss, open = 1f, matt = 1f - 0.35f * metal;
        uv = new Vector2(Mathf.Repeat(uv.x * m.scale.x + m.offset.x, 1f), Mathf.Repeat(uv.y * m.scale.y + m.offset.y, 1f));
        if (m.px != null)
        {
            Color t = m.px[(int)(uv.y * m.h) % m.h * m.w + (int)(uv.x * m.w) % m.w];
            c = new Color(c.r * t.r, c.g * t.g, c.b * t.b);
        }
        if (m.mask != null)
        {
            Color t = m.mask[(int)(uv.y * m.maskH) % m.maskH * m.maskW + (int)(uv.x * m.maskW) % m.maskW];
            metal = t.r; open = t.g; gloss = t.a;
            matt = 1f - 0.80f * metal;                                 // (these are painted as bright as real metal is)
        }
        c = new Color(c.r * c.r, c.g * c.g, c.b * c.b);               // near enough to linear
        float lit = (0.42f + 0.22f * n.y) * open + 1.15f * Mathf.Max(0f, Vector3.Dot(n, Key)) + 0.35f * Mathf.Max(0f, Vector3.Dot(n, Side));
        Vector3 r = -2f * n.z * n - Vector3.back;                     // what the surface mirrors (the eye looks along +z)
        float soft = Mathf.Lerp(0.35f, 0.12f, gloss);
        float studio = 0.18f + 0.30f * Mathf.Clamp01(r.y * 0.5f + 0.5f) + 1.6f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - soft * 2.2f, 1f - soft * 0.4f, Vector3.Dot(r, Key)));
        float rim = 1f - Mathf.Clamp01(-n.z);
        rim *= rim * rim;
        float shine = 0.05f + 0.10f * gloss + 0.55f * rim * (0.4f + 0.6f * Mathf.Clamp01(n.y + 0.4f));
        float spec = studio * shine * (0.4f + gloss) * open;
        var o = new Color(
            c.r * (lit * matt + studio * metal * 1.1f) + spec,
            c.g * (lit * matt + studio * metal * 1.1f) + spec,
            c.b * (lit * matt + studio * metal * 1.1f) + spec * 1.06f);
        // Lifted, or black guns would be black shapes; then back from linear
        float T(float v, float e) => Mathf.Sqrt(1f - Mathf.Exp(-1.7f * (v + e * e)));
        return new Color(T(o.r, m.emission.r), T(o.g, m.emission.g), T(o.b, m.emission.b), 1f);
    }

    static Paint PaintOf(Material m)
    {
        var p = new Paint { color = m.color, scale = m.mainTextureScale, offset = m.mainTextureOffset };
        bool lit = m.HasProperty("_Metallic");
        if (lit) p.metal = m.GetFloat("_Metallic");
        p.gloss = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.3f;
        bool model = m.IsKeywordEnabled("_METALLICGLOSSMAP");         // a Blender one: a texture for the whole thing, so a finer one
        if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && !(model && m.GetTexture("_EmissionMap"))) p.emission = m.GetColor("_EmissionColor");
        if (m.mainTexture is Texture2D t && lit) p.px = Pixels(t, model ? 1024 : 256, false, out p.w, out p.h);
        if (model && m.GetTexture("_MetallicGlossMap") is Texture2D k) p.mask = Pixels(k, 512, true, out p.maskW, out p.maskH);
        return p;
    }

    static readonly Dictionary<Texture2D, (Color32[] px, int w, int h)> read = new Dictionary<Texture2D, (Color32[], int, int)>();

    /// <summary>A texture's pixels, from the graphics card if it only lives there. Small ones are kept: many things share them.</summary>
    static Color32[] Pixels(Texture2D t, int most, bool linear, out int w, out int h)
    {
        if (!read.TryGetValue(t, out var got))
        {
            if (t.isReadable) got = (t.GetPixels32(), t.width, t.height);
            else
            {
                w = Mathf.Min(most, t.width); h = Mathf.Min(most, t.height);
                var was = RenderTexture.active;
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.Default);
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                got = (copy.GetPixels32(), w, h);
                Object.Destroy(copy);
            }
            if (most <= 256) read[t] = got;
        }
        w = got.w; h = got.h;
        return got.px;
    }
}
