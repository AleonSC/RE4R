using UnityEngine;

/// <summary>
/// Steel stopping a blow: a star-shaped flash, a shower of sparks and a blink of light where the knife met the arm.
/// A perfect parry is white-gold and throws far more; a plain one is a short orange scrape. One of these is made the
/// first time it's needed and reused; it plays partly in real time, so slow motion doesn't freeze it.
/// </summary>
public class RE4ParryFx : MonoBehaviour
{
    const int MaxSparks = 34;
    const float SparkLife = 0.42f, FlashLife = 0.12f;

    static RE4ParryFx self;

    struct Spark { public Vector3 pos, vel; public float life, width; }
    readonly Spark[] sparks = new Spark[MaxSparks];
    readonly Vector3[] verts = new Vector3[MaxSparks * 4 + 17];
    readonly Color[] cols = new Color[MaxSparks * 4 + 17];
    Mesh mesh;
    MeshRenderer rend;
    Light blink;
    Transform cam;
    Vector3 at;
    float age, roll;
    int count;
    bool perfect;

    /// <param name="away">Which way the blow was knocked: most of the sparks go there.</param>
    public static void Burst(Vector3 at, Vector3 away, bool perfect, Transform cam)
    {
        if (!self) self = new GameObject("ParryFx") { layer = 2 }.AddComponent<RE4ParryFx>();
        self.Play(at, away, perfect, cam);
    }

    void Awake()
    {
        mesh = new Mesh { name = "ParryFx" };
        mesh.MarkDynamic();
        // sparks: a quad each. Flash: a middle, then 8 long and 8 short points round it
        var tris = new int[MaxSparks * 6 + 16 * 3];
        int n = 0;
        for (int i = 0; i < MaxSparks; i++)
        {
            int v = i * 4;
            tris[n++] = v; tris[n++] = v + 1; tris[n++] = v + 2; tris[n++] = v + 2; tris[n++] = v + 1; tris[n++] = v + 3;
        }
        int mid = MaxSparks * 4;
        for (int i = 0; i < 16; i++) { tris[n++] = mid; tris[n++] = mid + 1 + i; tris[n++] = mid + 1 + (i + 1) % 16; }
        mesh.vertices = verts;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);   // never culled: it's only on for half a second
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        rend = gameObject.AddComponent<MeshRenderer>();
        rend.sharedMaterial = Prims.Unlit(Color.white);
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        blink = gameObject.AddComponent<Light>();
        blink.type = LightType.Point;
        blink.shadows = LightShadows.None;
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }

    void Play(Vector3 where, Vector3 away, bool isPerfect, Transform view)
    {
        at = where; perfect = isPerfect; cam = view; age = 0f;
        transform.SetPositionAndRotation(at, Quaternion.identity);
        roll = Random.Range(-12f, 12f);
        count = perfect ? MaxSparks : 14;
        for (int i = 0; i < count; i++)
        {
            Vector3 d = away.normalized * Random.Range(0.2f, 1.4f) + Random.insideUnitSphere + Vector3.up * 0.35f;
            sparks[i] = new Spark
            {
                pos = at + Random.insideUnitSphere * 0.015f,
                vel = d * (perfect ? Random.Range(1.2f, 4.2f) : Random.Range(0.8f, 2.4f)),
                life = SparkLife * Random.Range(0.45f, 1f),
                width = Random.Range(0.0016f, perfect ? 0.0042f : 0.003f),
            };
        }
        blink.color = perfect ? new Color(1f, 0.92f, 0.72f) : new Color(1f, 0.66f, 0.32f);
        blink.range = perfect ? 6f : 3.5f;
        gameObject.SetActive(true);
        Draw(0f);
    }

    void LateUpdate()
    {
        // sparks hang in slow motion without stopping dead in it
        float dt = Time.timeScale == 0f ? 0f : Mathf.Lerp(Time.deltaTime, Time.unscaledDeltaTime, 0.45f);
        age += dt;
        if (age > SparkLife || !cam) { gameObject.SetActive(false); return; }
        Draw(Mathf.Min(dt, 0.05f));
    }

    void Draw(float dt)
    {
        Vector3 eye = cam.position;
        Color hot = perfect ? new Color(1f, 0.97f, 0.86f) : new Color(1f, 0.86f, 0.6f), cool = new Color(1f, 0.42f, 0.08f);
        for (int i = 0; i < MaxSparks; i++)
        {
            int v = i * 4;
            float left = i < count ? 1f - age / sparks[i].life : 0f;
            if (left <= 0f) { verts[v] = verts[v + 1] = verts[v + 2] = verts[v + 3] = Vector3.zero; continue; }
            ref var s = ref sparks[i];
            s.vel += Vector3.down * (7f * dt);
            s.vel *= Mathf.Exp(-2.2f * dt);
            s.pos += s.vel * dt;
            Vector3 tail = s.pos - s.vel * 0.028f, side = Vector3.Cross(s.vel, s.pos - eye).normalized * s.width;
            verts[v] = s.pos - side - at; verts[v + 1] = s.pos + side - at;
            verts[v + 2] = tail - side * 0.3f - at; verts[v + 3] = tail + side * 0.3f - at;
            Color c = Color.Lerp(cool, hot, left * left);
            c.a = Mathf.Clamp01(left * 2.5f);
            cols[v] = cols[v + 1] = c;
            c.a = 0f;
            cols[v + 2] = cols[v + 3] = c;
        }

        // the flash: four long points and four short ones, gone in a blink
        float f = Mathf.Clamp01(1f - age / FlashLife);
        int mid = MaxSparks * 4;
        float size = (perfect ? 0.26f : 0.11f) * (0.55f + 0.45f * Mathf.Sqrt(1f - f)) * (f > 0f ? 1f : 0f);
        Vector3 r = cam.right, u = cam.up;
        verts[mid] = Vector3.zero;
        cols[mid] = new Color(hot.r, hot.g, hot.b, f * (perfect ? 1f : 0.8f));
        for (int i = 0; i < 16; i++)
        {
            float a = (i * 22.5f + roll) * Mathf.Deg2Rad;
            float len = i % 2 == 1 ? 0.12f : i % 4 == 0 ? 1f : 0.42f;   // points at every other corner, notches between
            verts[mid + 1 + i] = (r * Mathf.Cos(a) + u * Mathf.Sin(a)) * (size * len);
            cols[mid + 1 + i] = i % 2 == 1 ? new Color(hot.r, hot.g, hot.b, f * 0.55f) : new Color(1f, 0.75f, 0.35f, 0f);
        }
        mesh.vertices = verts;
        mesh.colors = cols;
        blink.intensity = f * (perfect ? 5f : 2.2f);
        blink.enabled = f > 0f;
    }
}
