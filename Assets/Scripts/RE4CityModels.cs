using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The city's Blender models: cars, trees, street furniture, what's in the rooms. They come from the Model-Storage
/// collection by way of Art/City/bring.py, and live in Resources/City: an FBX each, their textures, and models.json, which
/// says what each one is made of.
/// <para>
/// A model is only something to look at. It goes into the scenery with everything else (<see cref="RE4Kit"/>); whoever
/// places it adds the colliders. If one is missing (or can't be read) <see cref="Place"/> says so, and the caller builds
/// the thing from boxes instead, as the whole city once was.
/// </para>
/// </summary>
public static class RE4CityModels
{
    const string Folder = "City/";

    /// <summary>One material's worth of a model: a square of a texture sheet, or (trees) textures of its own.</summary>
    [Serializable] public class Part { public string mesh, sheet, color, normal; public float[] at, tint; public float gloss; public bool cutout; }
    [Serializable] public class Line { public string name, from; public Part[] parts; public float[] min, max; }
    [Serializable] public class Sheet { public string name; public float metres; public bool normal, glow; }
    [Serializable] public class Table { public Sheet[] sheets; public Line[] models; }

    sealed class Shape { public Vector3[] v, n; public Vector4[] tan; public Vector2[] uv; public int[] tri; public Material m; }
    sealed class Model { public Shape[] shapes; public Bounds box; public bool shadow; }

    static Dictionary<string, Line> table;
    static readonly Dictionary<string, Model> models = new Dictionary<string, Model>();
    static readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    // ------------------------------------------------------------------ Placing them

    public static bool Has(string name) => Get(name) != null;

    /// <summary>Width, height and depth of a model as it comes (zero if there's no such model).</summary>
    public static Vector3 Size(string name) => Get(name)?.box.size ?? Vector3.zero;

    /// <summary>Set a model down with its origin (the middle of its foot, for most) at a point. False if there's no such model.</summary>
    public static bool Place(string name, Vector3 at, Quaternion turn, Vector3 scale)
    {
        var model = Get(name);
        if (model == null) return false;
        foreach (var s in model.shapes) RE4Kit.Shape(s.v, s.n, s.tan, s.uv, s.tri, at, turn, scale, s.m, model.shadow);
        return true;
    }

    public static bool Place(string name, Vector3 at, float heading, float scale = 1f) =>
        Place(name, at, Quaternion.Euler(0f, heading, 0f), Vector3.one * scale);

    /// <summary>At a plan position, <paramref name="y"/> up, facing <paramref name="heading"/>° (0 = north, 90 = east).</summary>
    public static bool Place(string name, float x, float s, float y, float heading, float scale = 1f) =>
        Place(name, RE4CityBlock.P(x, s, y), heading, scale);

    /// <summary>Stretched to fill a box this wide, high and deep, standing with the middle of its foot at a point.</summary>
    public static bool Fit(string name, Vector3 foot, Quaternion turn, Vector3 size)
    {
        var model = Get(name);
        if (model == null) return false;
        Vector3 has = model.box.size, k = new Vector3(size.x / has.x, size.y / has.y, size.z / has.z), o = model.box.center;
        o.y = model.box.min.y;
        return Place(name, foot - turn * Vector3.Scale(o, k), turn, k);
    }

    /// <summary>Whichever of these there are, by number: for a row of things that shouldn't all look alike.</summary>
    public static string Pick(int seed, params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            string n = names[(((seed + i) % names.Length) + names.Length) % names.Length];
            if (Has(n)) return n;
        }
        return names[0];
    }

    // ------------------------------------------------------------------ Loading them

    static Model Get(string name)
    {
        if (models.TryGetValue(name, out var m)) return m;
        if (table == null)
        {
            table = new Dictionary<string, Line>();
            var text = Resources.Load<TextAsset>(Folder + "models");
            if (text)
            {
                var all = JsonUtility.FromJson<Table>(text.text);
                foreach (var l in all.models) table[l.name] = l;
                foreach (var h in all.sheets) sheets[h.name] = h;
                FindNorth(all.models);
            }
        }
        return models[name] = table.TryGetValue(name, out var line) ? Load(line) : null;
    }

    /// <summary>
    /// Which way round the files come in depends on the importer's idea of "forward". Most of the models are too even to tell, so ask
    /// a lopsided one (a tree): if it came in half a turn from how it was made, they all did.
    /// </summary>
    static void FindNorth(Line[] all)
    {
        halfTurn = false;
        foreach (var l in all)
        {
            if (Mathf.Abs(l.min[2] + l.max[2]) < 0.1f * (l.max[2] - l.min[2])) continue;
            var file = Resources.Load<GameObject>(Folder + l.name);
            if (!file) continue;
            float lo = float.MaxValue, hi = -lo;
            foreach (var mf in file.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var to = file.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var b = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    float z = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1))).z;
                    lo = Mathf.Min(lo, z);
                    hi = Mathf.Max(hi, z);
                }
            }
            halfTurn = (lo + hi) * (l.min[2] + l.max[2]) < 0f;
            return;
        }
    }

    static bool halfTurn;

    static Model Load(Line line)
    {
        var file = Resources.Load<GameObject>(Folder + line.name);
        if (!file) return null;
        var found = file.GetComponentsInChildren<MeshFilter>(true);
        var all = new List<Shape>();
        Vector3 min = Vector3.one * float.MaxValue, max = -min;
        for (int i = 0; i < line.parts.Length; i++)
        {
            var part = line.parts[i];
            var mf = Array.Find(found, f => f.name == part.mesh) ?? (i < found.Length ? found[i] : null);
            var mesh = mf ? mf.sharedMesh : null;
            if (!mesh || !mesh.isReadable)
            {
                Debug.LogWarning($"City model '{line.name}' can't be read: right-click Assets/Resources/City and choose Reimport. Using the plain version.");
                return null;
            }
            // Into the space of the file's root
            var to = file.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            if (halfTurn) to = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) * to;
            var s = new Shape { v = mesh.vertices, n = mesh.normals, tan = mesh.tangents, uv = mesh.uv, tri = mesh.triangles, m = MaterialFor(part) };
            bool curved = s.tan.Length == s.v.Length;
            if (!curved) s.tan = new Vector4[s.v.Length];
            if (s.uv.Length != s.v.Length) s.uv = new Vector2[s.v.Length];
            if (part.at != null && part.at.Length == 4)                      // its square of the sheet
                for (int k = 0; k < s.uv.Length; k++) s.uv[k] = new Vector2(part.at[0] + s.uv[k].x * part.at[2], part.at[1] + s.uv[k].y * part.at[3]);
            for (int k = 0; k < s.v.Length; k++)
            {
                s.v[k] = to.MultiplyPoint3x4(s.v[k]);
                s.n[k] = to.MultiplyVector(s.n[k]).normalized;
                Vector3 t = curved ? to.MultiplyVector(new Vector3(s.tan[k].x, s.tan[k].y, s.tan[k].z)).normalized : Vector3.right;
                s.tan[k] = new Vector4(t.x, t.y, t.z, curved ? s.tan[k].w : 1f);
                min = Vector3.Min(min, s.v[k]);
                max = Vector3.Max(max, s.v[k]);
            }
            all.Add(s);
        }
        // It ought to be the size it was made. (Import settings can change the scale: undo that.)
        Vector3 lo = V(line.min), hi = V(line.max);
        float k0 = (hi - lo).magnitude / Mathf.Max((max - min).magnitude, 1e-6f);
        if (Mathf.Abs(k0 - 1f) > 0.02f)
        {
            foreach (var s in all) for (int k = 0; k < s.v.Length; k++) s.v[k] *= k0;
            min *= k0; max *= k0;
        }
        if ((min - lo).magnitude + (max - hi).magnitude > 0.05f + 0.05f * (hi - lo).magnitude)
        {
            Debug.LogWarning($"City model '{line.name}' isn't the shape it should be ({min} to {max}, not {lo} to {hi}). Using the plain version.");
            return null;
        }
        var size = max - min;
        float big = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        float metres = 0f;                                                  // how far off it's drawn from
        for (int i = 0; i < all.Count; i++)
            if (sheets.TryGetValue(line.parts[i].sheet ?? "", out var h)) RE4Kit.SeenFrom(all[i].m, metres = h.metres);
            else if (big > 3f || !RE4Kit.Given(all[i].m)) RE4Kit.SeenFrom(all[i].m, big > 3f ? 0f : 150f);
        return new Model { shapes = all.ToArray(), box = new Bounds((min + max) * 0.5f, size), shadow = big > (metres == 80f ? 1f : 0.4f) };
    }

    static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

    // ------------------------------------------------------------------ What they're made of

    static Material MaterialFor(Part p)
    {
        bool onSheet = !string.IsNullOrEmpty(p.sheet);
        string key = onSheet ? p.sheet : $"{p.color}|{p.cutout}|{p.gloss}|{p.tint[0]}|{p.tint[1]}|{p.tint[2]}";
        if (materials.TryGetValue(key, out var m) && m) return m;
        m = Prims.Lit(onSheet ? Color.white : new Color(p.tint[0], p.tint[1], p.tint[2]));
        m.mainTexture = onSheet ? Texture(p.sheet + "_Color") : string.IsNullOrEmpty(p.color) ? Texture2D.whiteTexture : Texture(p.color);
        RE4Streets.SetGloss(m, onSheet ? 0.3f : p.gloss);
        if (onSheet)
        {
            var sheet = sheets[p.sheet];
            var mask = Texture(p.sheet + "_Mask");                          // metal in red, crevices in green, shine in alpha
            if (mask && m.HasProperty("_MetallicGlossMap"))
            {
                m.SetTexture("_MetallicGlossMap", mask);
                m.SetFloat("_GlossMapScale", 1f);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_OcclusionMap", mask);
            }
            if (sheet.normal) Bumps(m, p.sheet + "_Normal");
            if (sheet.glow)
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", Texture(p.sheet + "_Glow"));
                RE4Surfaces.Timed(m, "_EmissionColor", Color.white * 1.8f, Color.white * 0.12f);
            }
        }
        else if (!string.IsNullOrEmpty(p.normal)) Bumps(m, p.normal);
        if (p.cutout)
        {
            m.SetFloat("_Mode", 1f);
            m.SetFloat("_Cutoff", 0.4f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = 2450;
        }
        return materials[key] = m;
    }

    static Texture2D Texture(string name) => Resources.Load<Texture2D>(Folder + "Textures/" + name);

    static void Bumps(Material m, string name)
    {
        var t = Texture(name);
        if (!t || !m.HasProperty("_BumpMap")) return;
        m.SetTexture("_BumpMap", t);
        m.EnableKeyword("_NORMALMAP");
    }
}
