using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Blender weapons, ammunition and player, made by Art/Blender: an FBX each in Resources/Models, and its textures.
/// A weapon is a few parts, each turning about a pivot of its own, plus empties that mark places (Muzzle, Laser...);
/// the player's files are skinned. All of it is only something to look at.
/// <para>
/// If a file is missing (or can't be read) this says so once, and the caller builds the thing from boxes instead, as they
/// all once were.
/// </para>
/// </summary>
public static class RE4Models
{
    const string Folder = "Models/";

    /// <summary>One moving part: its mesh, drawn from its pivot, and where that sits in the whole.</summary>
    public sealed class Part { public string name; public Vector3 at; public Mesh mesh; }

    sealed class Model { public readonly List<Part> parts = new List<Part>(); public readonly Dictionary<string, Vector3> marks = new Dictionary<string, Vector3>(); }

    static readonly Dictionary<string, Model> models = new Dictionary<string, Model>();
    static readonly Dictionary<string, Material> looks = new Dictionary<string, Material>();

    // ------------------------------------------------------------------ Weapons and what they fire

    public static bool Has(string model) => Get(model) != null;

    /// <summary>Its parts, by the names they have in Blender. Null if there's no such model.</summary>
    public static List<Part> Parts(string model) => Get(model)?.parts;

    /// <summary>One part of it, hung under <paramref name="parent"/> by its pivot where it belongs in the whole.</summary>
    public static Transform Make(string model, string part, Transform parent)
    {
        var p = Get(model)?.parts.Find(o => o.name == part);
        return p != null ? Make(p, Look(model), parent) : null;
    }

    public static Transform Make(Part part, Material look, Transform parent)
    {
        var go = new GameObject(part.name);
        if (parent) go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = part.at;
        go.AddComponent<MeshFilter>().sharedMesh = part.mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = look;
        RE4Surfaces.NoShadows(r);
        return go.transform;
    }

    /// <summary>Everything it's made of, under a new object. Null if there's no such model.</summary>
    public static Transform Whole(string model, string name, Transform parent)
    {
        var m = Get(model);
        if (m == null) return null;
        var root = new GameObject(name).transform;
        if (parent) root.gameObject.layer = parent.gameObject.layer;
        root.SetParent(parent, false);
        foreach (var p in m.parts) Make(p, Look(model), root);
        return root;
    }

    /// <summary>A place marked in the model, or <paramref name="or"/> if there's no such mark.</summary>
    public static Vector3 Mark(string model, string name, Vector3 or) => Get(model) is Model m && m.marks.TryGetValue(name, out var at) ? at : or;

    static Model Get(string name)
    {
        if (models.TryGetValue(name, out var had)) return had;
        return models[name] = Load(name);
    }

    static Model Load(string name)
    {
        var file = File(name);
        if (!file) return null;
        var m = new Model();
        string Short(string of) => of.StartsWith(name + "_") ? of.Substring(name.Length + 1) : of;
        foreach (var t in file.GetComponentsInChildren<Transform>(true))
        {
            var to = Upright * t.localToWorldMatrix;
            Vector3 at = to.GetColumn(3);
            if (t.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh)
            {
                if (!mf.sharedMesh.isReadable) return Unreadable(name, "its mesh came in without Read/Write");
                to.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
                m.parts.Add(new Part { name = Short(t.name), at = at, mesh = Turned(mf.sharedMesh, to) });
            }
            else if (t != file.transform) m.marks[Short(t.name)] = at;
        }
        return m.parts.Count > 0 ? m : null;
    }

    /// <summary>A mesh as it looks through a matrix (turns and sizes only: nothing stretched).</summary>
    static Mesh Turned(Mesh from, Matrix4x4 to)
    {
        Vector3[] v = from.vertices, n = from.normals;
        var tan = from.tangents;
        Turn(to, v, n, tan);
        var mesh = new Mesh { name = from.name, indexFormat = from.indexFormat, vertices = v, normals = n, tangents = tan, uv = from.uv, triangles = from.triangles };
        mesh.RecalculateBounds();
        return mesh;
    }

    static void Turn(Matrix4x4 to, Vector3[] v, Vector3[] n, Vector4[] tan)
    {
        for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]);
        for (int i = 0; i < n.Length; i++) n[i] = to.MultiplyVector(n[i]).normalized;
        for (int i = 0; i < tan.Length; i++)
        {
            Vector3 t = to.MultiplyVector(tan[i]).normalized;
            tan[i] = new Vector4(t.x, t.y, t.z, tan[i].w);
        }
    }

    // ------------------------------------------------------------------ The player

    /// <summary>A skinned mesh of the player's at rest, in the space it was made in; each corner's bones by number.</summary>
    public sealed class Skin
    {
        public string name;
        public Vector3[] v, n;
        public Vector4[] tan;
        public Vector2[] uv;
        public int[] tri;
        public BoneWeight[] w;
        public string[] bones;
        public Vector3[] joints;            // where each bone starts
        public Material look;

        public int Bone(string name) => Array.IndexOf(bones, name);
    }

    /// <summary>The skins in one of the player's files, or null.</summary>
    public static Skin[] Skins(string model)
    {
        var file = File(model);
        if (!file) return null;
        var found = file.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var all = new Skin[found.Length];
        for (int i = 0; i < all.Length; i++)
        {
            var mesh = found[i].sharedMesh;
            var bones = found[i].bones;
            if (!mesh || !mesh.isReadable || bones.Length == 0 || mesh.bindposes.Length != bones.Length) { Unreadable(model, $"its skin '{found[i].name}' came in without Read/Write, or without its bones"); return null; }
            var s = all[i] = new Skin { name = found[i].name, v = mesh.vertices, n = mesh.normals, tan = mesh.tangents, uv = mesh.uv, tri = mesh.triangles, w = mesh.boneWeights };
            // Every bone stands as it did when the skin was hung on it, so any one of them says where that was
            Turn(Upright * bones[0].localToWorldMatrix * mesh.bindposes[0], s.v, s.n, s.tan);
            s.bones = Array.ConvertAll(bones, b => b.name);
            s.joints = Array.ConvertAll(bones, b => (Vector3)(Upright * b.localToWorldMatrix).GetColumn(3));
            s.look = Look(model == "Player" ? s.name.Replace("_", "") : model.Replace("Right", "").Replace("Left", ""));
        }
        if (all.Length > 0) return all;
        Unreadable(model, "no skins in it");
        return null;
    }

    /// <summary>
    /// One of your own limbs (<see cref="RE4BodyMesh"/>), hung on the game's bones: <paramref name="names"/> in the file, at
    /// <paramref name="rest"/> in the game. Null if there's no such file, or its joints aren't where the game's are.
    /// </summary>
    public static Mesh Limb(string model, string[] names, (Vector3 p, Quaternion q)[] rest)
    {
        var skins = Skins(model);
        if (skins == null) return null;
        var s = skins[0];
        var to = new int[s.bones.Length];
        for (int i = 0; i < to.Length; i++)
        {
            to[i] = Array.IndexOf(names, s.bones[i]);
            if (to[i] >= 0 && (s.joints[i] - rest[to[i]].p).magnitude < 0.01f) continue;
            Debug.LogWarning($"Model '{model}': bone '{s.bones[i]}' isn't where the game has it. Using the plain version.");
            return null;
        }
        for (int i = 0; i < s.w.Length; i++)
        {
            var w = s.w[i];
            w.boneIndex0 = to[w.boneIndex0]; w.boneIndex1 = to[w.boneIndex1]; w.boneIndex2 = to[w.boneIndex2]; w.boneIndex3 = to[w.boneIndex3];
            s.w[i] = w;
        }
        var mesh = new Mesh { name = model, indexFormat = Format(s.v.Length), vertices = s.v, normals = s.n, tangents = s.tan, uv = s.uv, triangles = s.tri, boneWeights = s.w };
        mesh.bindposes = Array.ConvertAll(rest, r => Matrix4x4.TRS(r.p, r.q, Vector3.one).inverse);
        mesh.RecalculateBounds();
        return mesh;
    }

    public static UnityEngine.Rendering.IndexFormat Format(int corners) => corners > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;

    // ------------------------------------------------------------------ Loading them

    static Matrix4x4? upright;

    /// <summary>
    /// From the way the files come in to the way they were made: z forward, y up, in metres. Which way round that is depends
    /// on the importer's idea of "forward", so ask one whose muzzle we know. All zero if it's neither way.
    /// </summary>
    static Matrix4x4 Upright
    {
        get
        {
            if (upright.HasValue) return upright.Value;
            upright = Matrix4x4.zero;
            var file = Resources.Load<GameObject>(Folder + "Pistol");
            if (!file) return Matrix4x4.zero;
            Vector3 muzzle = Vector3.zero, eject = Vector3.zero;
            foreach (var t in file.GetComponentsInChildren<Transform>(true))
                if (t.name == "Pistol_Muzzle") muzzle = t.localToWorldMatrix.GetColumn(3);
                else if (t.name == "Pistol_Eject") eject = t.localToWorldMatrix.GetColumn(3);
            if (muzzle == Vector3.zero) return Matrix4x4.zero;
            Vector3 made = new Vector3(0f, 0.0225f, 0.16f), port = new Vector3(0.01f, 0.03f, 0.064f);
            var fix = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, muzzle.z < 0f ? 180f : 0f, 0f), Vector3.one * (made.magnitude / muzzle.magnitude));
            if ((fix.MultiplyPoint3x4(muzzle) - made).magnitude + (fix.MultiplyPoint3x4(eject) - port).magnitude < 0.004f) upright = fix;
            else Debug.LogWarning($"The models came in turned some other way: the pistol's muzzle is at {muzzle:F4} and its port at {eject:F4}.");
            return upright.Value;
        }
    }

    static readonly HashSet<string> told = new HashSet<string>();

    static GameObject File(string name)
    {
        var file = Resources.Load<GameObject>(Folder + name);
        if (file && Upright != Matrix4x4.zero) return file;
        Unreadable(name, file ? "the pistol, which they're all set straight by, didn't come in as it was made" : "there's no such file in Resources/Models");
        return null;
    }

    static Model Unreadable(string name, string why)
    {
        if (told.Add(name)) Debug.LogWarning($"Model '{name}' can't be read ({why}): right-click Assets/Resources/Models and choose Reimport. Using the plain version.");
        return null;
    }

    /// <summary>The material of a set of textures: colour, bumps, mask (metal in red, crevices in green, shine in alpha) and what glows.</summary>
    public static Material Look(string name)
    {
        if (looks.TryGetValue(name, out var m) && m) return m;
        Texture2D Texture(string kind) => Resources.Load<Texture2D>(Folder + name + kind);
        m = Prims.Lit(Color.white);
        m.name = name;
        m.mainTexture = Texture("_Color");
        RE4Streets.SetGloss(m, 0.4f);
        Texture2D mask = Texture("_Mask"), bumps = Texture("_Normal"), glow = Texture("_Glow");
        if (mask && m.HasProperty("_MetallicGlossMap"))
        {
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetFloat("_GlossMapScale", 1f);
            m.EnableKeyword("_METALLICGLOSSMAP");
            m.SetTexture("_OcclusionMap", mask);
        }
        if (bumps && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", bumps);
            m.EnableKeyword("_NORMALMAP");
        }
        if (glow)
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", glow);
            m.SetColor("_EmissionColor", Color.white * 1.5f);
        }
        return looks[name] = m;
    }
}
