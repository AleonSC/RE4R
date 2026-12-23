using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightning: jagged lines of light between two points that jump about for a moment and fade. A thin white core inside a
/// wider soft glow, forking on long ones. Everything comes from a small pool.
/// </summary>
public class RE4Lightning : MonoBehaviour
{
    sealed class Bolt
    {
        public LineRenderer core, glow;
        public Vector3 a, b;
        public Transform from, to;          // if set, the ends stay on these
        public float start, life, width, jag, nextJag;
        public Color color;
        public Vector3[] p;
        public bool live;
    }

    static RE4Lightning instance;
    static Material coreMat, glowMat;
    readonly List<Bolt> bolts = new List<Bolt>();
    readonly List<Light> flashes = new List<Light>();
    readonly List<(float start, float life, float power)> flashTimes = new List<(float, float, float)>();
    const int MaxBolts = 90, MaxFlashes = 3;
    int next, nextFlash;

    static RE4Lightning Instance
    {
        get
        {
            if (!instance) instance = new GameObject("Lightning").AddComponent<RE4Lightning>();
            return instance;
        }
    }

    /// <summary>
    /// A bolt from a to b. <paramref name="width"/> is the glow's, in metres; <paramref name="forks"/> shorter ones split off it.
    /// </summary>
    public static void Strike(Vector3 a, Vector3 b, float width, float life, Color color, int forks = 0, float jag = 0.09f)
    {
        var me = Instance;
        me.Add(a, b, null, null, width, life, color, jag);
        float len = Vector3.Distance(a, b);
        for (int i = 0; i < forks; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, Random.Range(0.15f, 0.8f));
            Vector3 way = ((b - a).normalized + Random.onUnitSphere * 0.8f).normalized;
            me.Add(p, p + way * len * Random.Range(0.12f, 0.3f), null, null, width * 0.45f, life * Random.Range(0.5f, 0.9f), color, jag * 1.3f);
        }
    }

    /// <summary>An arc that stays joined to two moving things.</summary>
    public static void Arc(Transform from, Transform to, float width, float life, Color color, float jag = 0.18f) =>
        Instance.Add(from.position, to.position, from, to, width, life, color, jag);

    /// <summary>A flash of light in the air.</summary>
    public static void Flash(Vector3 at, float range, float power, float life, Color color)
    {
        var me = Instance;
        if (me.flashes.Count < MaxFlashes)
        {
            var l = new GameObject("Flash").AddComponent<Light>();
            l.transform.SetParent(me.transform, false);
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            me.flashes.Add(l);
            me.flashTimes.Add(default);
        }
        int i = me.nextFlash++ % me.flashes.Count;
        me.flashes[i].transform.position = at;
        me.flashes[i].range = range;
        me.flashes[i].color = color;
        me.flashes[i].intensity = RE4Surfaces.Lamp(power);
        me.flashes[i].enabled = true;
        me.flashTimes[i] = (Time.time, life, RE4Surfaces.Lamp(power));
    }

    sealed class Wave { public Transform t; public Material m; public float start, life, size; public Color color; }
    readonly List<Wave> waves = new List<Wave>();
    static Texture2D ring;

    /// <summary>A ring of light running out from a point, flat to <paramref name="normal"/>, to <paramref name="radius"/> metres.</summary>
    public static void Ring(Vector3 at, Vector3 normal, float radius, float life, Color color)
    {
        var me = Instance;
        Wave w = null;
        foreach (var o in me.waves) if (!o.t.gameObject.activeSelf) { w = o; break; }
        if (w == null)
        {
            if (me.waves.Count >= 8) w = me.waves[0];
            else
            {
                var m = RE4Surfaces.Glow(RingTexture(), Color.clear);
                var go = Prims.Make(PrimitiveType.Quad, me.transform, Vector3.zero, Vector3.one, m, false);
                go.name = "Ring";
                RE4Surfaces.NoShadows(go.GetComponent<Renderer>());
                w = new Wave { t = go.transform, m = m };
            }
            if (!me.waves.Contains(w)) me.waves.Add(w);
        }
        w.t.position = at;
        w.t.rotation = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up);
        w.start = Time.time; w.life = life; w.size = radius * 2f; w.color = color;
        w.t.localScale = Vector3.one * 0.01f;
        w.t.gameObject.SetActive(true);
    }

    /// <summary>A thin bright circle, soft on the inside.</summary>
    public static Texture2D RingTexture()
    {
        if (ring) return ring;
        const int n = 256;
        ring = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Ring" };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float k = r > 0.95f ? Mathf.Clamp01((0.99f - r) / 0.04f) : Mathf.Pow(Mathf.Clamp01((r - 0.45f) / 0.5f), 5f);
                px[y * n + x] = new Color(1f, 1f, 1f, k);
            }
        ring.SetPixels(px);
        ring.Apply(true, true);
        return ring;
    }

    void Add(Vector3 a, Vector3 b, Transform from, Transform to, float width, float life, Color color, float jag)
    {
        if (!coreMat)
        {
            coreMat = RE4Surfaces.Glow(RE4Surfaces.Halo(), Color.white);
            glowMat = RE4Surfaces.Glow(RE4Surfaces.Halo(), Color.white);
            coreMat.mainTexture = glowMat.mainTexture = Across();
        }
        Bolt bolt;
        if (bolts.Count < MaxBolts)
        {
            bolt = new Bolt { core = Line("Core", coreMat), glow = Line("Glow", glowMat) };
            bolts.Add(bolt);
        }
        else bolt = bolts[next++ % MaxBolts];
        float len = Vector3.Distance(a, b);
        int n = Mathf.Clamp(Mathf.RoundToInt(len / 0.9f) + 4, 5, 42);
        if (bolt.p == null || bolt.p.Length != n) bolt.p = new Vector3[n];
        bolt.a = a; bolt.b = b; bolt.from = from; bolt.to = to;
        bolt.width = width; bolt.life = life; bolt.color = color; bolt.jag = jag;
        bolt.start = Time.time;
        bolt.nextJag = 0f;
        bolt.live = true;
        bolt.core.positionCount = bolt.glow.positionCount = n;
        bolt.core.enabled = bolt.glow.enabled = true;
        Draw(bolt);
    }

    /// <summary>Bright along the middle of the line, soft to both sides.</summary>
    static Texture2D Across()
    {
        const int h = 32;
        var t = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[4 * h];
        for (int y = 0; y < h; y++)
        {
            float k = 1f - Mathf.Abs((y + 0.5f) / h * 2f - 1f);
            for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1f, 1f, 1f, k * k);
        }
        t.SetPixels(px);
        t.Apply(false, true);
        return t;
    }

    LineRenderer Line(string name, Material m)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.sharedMaterial = m;
        l.textureMode = LineTextureMode.Stretch;
        l.numCornerVertices = 1;
        RE4Surfaces.NoShadows(l);
        return l;
    }

    void Draw(Bolt b)
    {
        if (b.from) b.a = b.from.position;
        if (b.to) b.b = b.to.position;
        float t = Mathf.Clamp01((Time.time - b.start) / Mathf.Max(b.life, 0.01f));
        if (Time.time >= b.nextJag || b.from || b.to)
        {
            if (Time.time >= b.nextJag) b.nextJag = Time.time + 0.045f;
            Vector3 d = b.b - b.a;
            float len = d.magnitude;
            Vector3 side = Vector3.Cross(d, Mathf.Abs(d.y) > len * 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(side, d).normalized;
            int n = b.p.Length;
            Vector2 walk = Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1), hold = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI));      // fast at both ends
                walk = walk * 0.62f + Random.insideUnitCircle * b.jag * Mathf.Min(len, 26f) * 0.55f;
                b.p[i] = b.a + d * u + (side * walk.x + up * walk.y) * Mathf.Sqrt(hold);
            }
            b.core.SetPositions(b.p);
            b.glow.SetPositions(b.p);
        }
        float k = (1f - t) * (0.65f + 0.35f * Random.value);
        b.core.startWidth = b.core.endWidth = b.width * 0.3f * (0.4f + 0.6f * k);
        b.glow.startWidth = b.width * 1.5f;
        b.glow.endWidth = b.width * 1.1f;
        Color c = Color.Lerp(b.color, Color.white, 0.75f);
        c.a = k;
        b.core.startColor = b.core.endColor = c;
        c = b.color;
        c.a = k * 0.6f;
        b.glow.startColor = b.glow.endColor = c;
    }

    void LateUpdate()
    {
        foreach (var b in bolts)
        {
            if (!b.live) continue;
            if (Time.time - b.start > b.life) { b.live = b.core.enabled = b.glow.enabled = false; continue; }
            Draw(b);
        }
        foreach (var w in waves)
        {
            if (!w.t.gameObject.activeSelf) continue;
            float t = (Time.time - w.start) / Mathf.Max(w.life, 0.01f);
            if (t >= 1f) { w.t.gameObject.SetActive(false); continue; }
            w.t.localScale = Vector3.one * (w.size * (1f - (1f - t) * (1f - t) * (1f - t)));
            var c = w.color;
            c.a *= (1f - t) * (1f - t);
            w.m.color = c;
        }
        for (int i = 0; i < flashes.Count; i++)
        {
            if (!flashes[i].enabled) continue;
            float t = (Time.time - flashTimes[i].start) / Mathf.Max(flashTimes[i].life, 0.01f);
            if (t >= 1f) flashes[i].enabled = false;
            else flashes[i].intensity = flashTimes[i].power * (1f - t) * (1f - t);
        }
    }
}
