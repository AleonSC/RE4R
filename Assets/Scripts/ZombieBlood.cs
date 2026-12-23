using System.Collections.Generic;
using UnityEngine;

/// <summary>Shapes for blood: drops, splats, pools and bullet holes. All share one material, so they batch.</summary>
public static class Blood
{
    static Mesh drop, hole;
    static readonly Mesh[] splats = new Mesh[5];

    /// <summary>A drop in flight: long axis +z, one unit across.</summary>
    public static Mesh Drop
    {
        get
        {
            if (drop) return drop;
            var v = new List<Vector3> { new Vector3(0f, 0f, 0.5f) }; var t = new List<int>();
            const int n = 6; float[] z = { 0.32f, 0f, -0.3f }, r = { 0.38f, 0.5f, 0.27f };
            for (int i = 0; i < 3; i++) for (int j = 0; j < n; j++) { float a = j / (float)n * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Cos(a) * r[i], Mathf.Sin(a) * r[i], z[i])); }
            v.Add(new Vector3(0f, 0f, -0.7f));
            for (int j = 0; j < n; j++)
            {
                int k = (j + 1) % n;
                Face(t, v, 0, 1 + j, 1 + k); Face(t, v, 1 + j + n * 2, 1 + k + n * 2, v.Count - 1);
                for (int i = 0; i < 2; i++) { int a = 1 + i * n + j, b = 1 + i * n + k; Face(t, v, a, b, b + n); Face(t, v, a, b + n, a + n); }
            }
            return drop = Finish("BloodDrop", v, t);
        }
    }

    static void Face(List<int> t, List<Vector3> v, int a, int b, int c)
    {   // wound to face away from the middle
        if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), v[a] + v[b] + v[c]) < 0f) (b, c) = (c, b);
        t.Add(a); t.Add(b); t.Add(c);
    }

    static Mesh Finish(string name, List<Vector3> v, List<int> t)
    {
        var m = new Mesh { name = name };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>
    /// A splash lying in the xz plane, about one unit in radius: a ragged puddle, thicker in the middle so it catches the
    /// light, with drops thrown clear along +z. The last two shapes are pools, rounder and without the spray.
    /// </summary>
    public static Mesh Splat(int kind)
    {
        if (splats[kind]) return splats[kind];
        var rng = new System.Random(kind * 31 + 5);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        bool pool = kind >= 3;
        var v = new List<Vector3>(); var t = new List<int>();
        void Blob(float x, float z, float r, float stretch, int n, float rough)
        {
            int c = v.Count; float o = R(0f, 99f);
            v.Add(new Vector3(x, 0.045f * Mathf.Min(1f, r * 1.6f), z));
            for (int ring = 0; ring < 2; ring++)
                for (int j = 0; j < n; j++)
                {
                    float a = j / (float)n * Mathf.PI * 2f, k = r * (1f - rough * 0.5f + rough * ZombieBuilder.Noise(Mathf.Cos(a) * 2.6f + o, Mathf.Sin(a) * 2.6f, o)) * (ring == 0 ? 0.72f : 1f);
                    v.Add(new Vector3(x + Mathf.Cos(a) * k, ring == 0 ? 0.034f * Mathf.Min(1f, r * 1.6f) : 0f, z + Mathf.Sin(a) * k * stretch));
                }
            for (int j = 0; j < n; j++)
            {
                int k = (j + 1) % n;
                t.Add(c); t.Add(c + 1 + k); t.Add(c + 1 + j);
                int a = c + 1 + j, b = c + 1 + k; t.Add(a); t.Add(b); t.Add(b + n); t.Add(a); t.Add(b + n); t.Add(a + n);
            }
        }
        if (pool) { Blob(0f, 0f, 0.8f, 1f, 28, 0.55f); Blob(R(-0.6f, 0.6f), R(0.4f, 0.7f), 0.34f, 1f, 14, 0.6f); Blob(R(0.4f, 0.7f), R(-0.6f, 0.2f), 0.26f, 1f, 12, 0.6f); }
        else
        {
            Blob(0f, 0f, 0.62f, 1.15f, 20, 1.1f);
            for (int i = 0; i < 9; i++) { float d = R(0.7f, 1.6f), a = R(-1.2f, 1.2f); Blob(Mathf.Sin(a) * d * 0.8f, Mathf.Cos(a) * d, R(0.05f, 0.17f), R(1f, 2.2f), 7, 0.4f); }
        }
        return splats[kind] = Finish("BloodSplat" + kind, v, t);
    }

    /// <summary>A bullet hole, one unit across, facing +z: torn wet rim round a dark hole. Uses the zombies' palette material.</summary>
    public static Mesh Hole
    {
        get
        {
            if (hole) return hole;
            const int n = 11; float[] r = { 0.2f, 0.42f, 0.78f, 1.15f }, z = { -0.12f, 0.2f, 0.16f, -0.35f };
            var v = new List<Vector3> { new Vector3(0f, 0f, -0.2f) }; var u = new List<Vector2>(); var t = new List<int>();
            Vector2 dark = ZombieSkins.BitUV(ZombieSkins.Bit.Cavity), wet = ZombieSkins.BitUV(ZombieSkins.Bit.Blood, 0.8f);
            u.Add(dark);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < n; j++)
                {
                    float a = j / (float)n * Mathf.PI * 2f, k = 0.8f + 0.45f * ZombieBuilder.Noise(j * 1.7f, i * 0.6f, 4f);
                    v.Add(new Vector3(Mathf.Cos(a) * r[i] * k, Mathf.Sin(a) * r[i] * k, z[i] * k)); u.Add(i == 0 ? dark : wet);
                }
            for (int j = 0; j < n; j++)
            {
                int k = (j + 1) % n;
                Up(t, v, 0, 1 + j, 1 + k);
                for (int i = 0; i < 3; i++) { int a = 1 + i * n + j, b = 1 + i * n + k; Up(t, v, a, b, b + n); Up(t, v, a, b + n, a + n); }
            }
            hole = Finish("BulletHole", v, t);
            hole.SetUVs(0, u);
            return hole;
        }
    }
    static void Up(List<int> t, List<Vector3> v, int a, int b, int c)
    {
        if (Vector3.Cross(v[b] - v[a], v[c] - v[a]).z < 0f) (b, c) = (c, b);
        t.Add(a); t.Add(b); t.Add(c);
    }

    /// <summary>An empty renderer with no shadows (blood is flat and there is a lot of it).</summary>
    public static MeshRenderer Make(string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    static readonly RaycastHit[] Buf = new RaycastHit[8];
    /// <summary>First thing blood can stick to along a ray: scenery, not bodies or anything that moves.</summary>
    public static bool Surface(Vector3 from, Vector3 dir, float len, out Vector3 point, out Vector3 normal)
    {
        point = normal = Vector3.zero;
        float best = float.MaxValue;
        int n = Physics.RaycastNonAlloc(from, dir, Buf, len, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (Buf[i].distance >= best || Buf[i].rigidbody || Buf[i].collider is CharacterController || Buf[i].collider.TryGetComponent<TargetHitbox>(out _)) continue;
            best = Buf[i].distance; point = Buf[i].point; normal = Buf[i].normal;
        }
        return best < float.MaxValue;
    }

    /// <summary>Turns +y to the normal and +z along the way the blood was going.</summary>
    public static Quaternion Lie(Vector3 normal, Vector3 along)
    {
        along -= normal * Vector3.Dot(along, normal);
        if (along.sqrMagnitude < 1e-4f) along = Vector3.Cross(normal, Mathf.Abs(normal.x) < 0.9f ? Vector3.right : Vector3.forward);
        return Quaternion.LookRotation(along.normalized, normal);
    }
}

/// <summary>Blood in the air: a stretched drop that falls and bursts into a splat on whatever it hits. Pooled in a fixed ring.</summary>
public class BloodDrop : MonoBehaviour
{
    Vector3 vel;
    float life, size;
    bool landed;
    MeshFilter shape;

    // A fixed ring of drops: when it's full the oldest is reused, so a shotgun into a horde can't flood the scene.
    const int Capacity = 400;
    static readonly BloodDrop[] ring = new BloodDrop[Capacity];
    static int next, count;

    static BloodDrop Take()
    {
        var d = ring[next];
        if (!d)
        {
            d = ring[next] = Blood.Make("Blood", Blood.Drop, ZombieSkins.BloodMaterial).gameObject.AddComponent<BloodDrop>();
            d.shape = d.GetComponent<MeshFilter>();
        }
        next = (next + 1) % Capacity;
        d.gameObject.SetActive(true);
        return d;
    }

    public static void Spawn(Vector3 point, float size, Vector3 velocity)
    {
        var d = Take();
        d.vel = velocity; d.size = size; d.life = 4f; d.landed = false;
        d.shape.sharedMesh = Blood.Drop;
        d.transform.position = point;
        d.Stretch();
    }

    /// <summary>A splat straight onto a surface (a body slamming down).</summary>
    public static void Splat(Vector3 point, Vector3 normal, Vector3 along, float radius)
    {
        var d = Take();
        d.vel = along;
        d.Land(point, normal, radius);
    }

    void Stretch()
    {
        float s = vel.magnitude;
        if (s > 0.01f) transform.rotation = Quaternion.LookRotation(vel / s);
        float k = 1f + Mathf.Min(s * 0.35f, 2.2f);
        transform.localScale = new Vector3(size, size, size * k * 1.3f);
    }

    void Land(Vector3 point, Vector3 normal, float radius)
    {
        landed = true;
        life = Random.Range(14f, 20f);
        // comes in at a slant: longer splash
        float slant = 1f - Mathf.Abs(Vector3.Dot(vel.normalized, normal));
        shape.sharedMesh = Blood.Splat(count++ % 3);
        transform.SetPositionAndRotation(point + normal * Random.Range(0.002f, 0.005f), Blood.Lie(normal, vel + Random.insideUnitSphere * 0.6f));
        transform.localScale = new Vector3(radius, radius, radius * (1f + slant * 0.9f));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { gameObject.SetActive(false); return; }
        if (landed)
        {
            if (life < 1.5f) transform.localScale *= Mathf.Max(0f, 1f - dt * 1.6f); // dries up
            return;
        }
        vel += Vector3.down * (9.8f * dt);
        Vector3 from = transform.position; float len = vel.magnitude * dt;
        if (len > 1e-5f && Blood.Surface(from, vel.normalized, len + 0.01f, out var p, out var n)) { Land(p, n, size * Random.Range(1.6f, 3f)); return; }
        transform.position = from + vel * dt;
        Stretch();
    }
}

/// <summary>Blood spreading slowly from under a corpse. A fixed number of them; the oldest is reused.</summary>
public class BloodPool : MonoBehaviour
{
    const int Capacity = 28;
    static readonly BloodPool[] ring = new BloodPool[Capacity];
    static int next;
    float age, size;
    const float Grow = 7f, Stay = 16f;

    /// <summary>Starts a pool on the ground below 'from'.</summary>
    public static void Under(Vector3 from, float radius)
    {
        if (!Blood.Surface(from + Vector3.up * 0.2f, Vector3.down, 1.2f, out var p, out var n) || n.y < 0.7f) return;
        var d = ring[next];
        if (!d) d = ring[next] = Blood.Make("BloodPool", Blood.Splat(3 + next % 2), ZombieSkins.BloodMaterial).gameObject.AddComponent<BloodPool>();
        next = (next + 1) % Capacity;
        d.transform.SetPositionAndRotation(p + n * 0.004f, Blood.Lie(n, Random.insideUnitSphere));
        d.age = 0f; d.size = radius;
        d.transform.localScale = Vector3.zero;
        d.gameObject.SetActive(true);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age > Grow && age < Stay) return;
        if (age >= Stay + 2f) { gameObject.SetActive(false); return; }
        float k = age <= Grow ? 1f - Mathf.Pow(1f - Mathf.Clamp01(age / Grow), 2.2f) : 1f - (age - Stay) / 2f;
        float r = size * k;
        transform.localScale = new Vector3(r, Mathf.Min(r, 0.25f), r);
    }
}
