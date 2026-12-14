using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire left by an incendiary grenade (<see cref="RE4Gun.Kind.IncendiaryGrenade"/>): a pool of flames on
/// the ground for <see cref="Duration"/> seconds. Zombies that stand or walk in it catch fire and keep burning
/// for <see cref="BurnAfter"/> s after they leave (see <see cref="Burning"/>). Standing in it hurts you too.
/// Fliers passing overhead are out of reach.
/// </summary>
public class RE4Fire : MonoBehaviour
{
    public const float Radius = 3.2f, Duration = 8f, TickInterval = 0.5f, BurnAfter = 3f;
    public const int PlayerTickDamage = 5;
    const float ReachUp = 2.2f; // how far above the pool things still get burnt
    const int IgnoreRaycastMask = ~(1 << 2);

    static Material poolMat, flameMat, coreMat;
    static Sfx.Bank igniteSfx;
    static AudioClip loopClip;

    Transform player;
    float born, nextTick;
    Light glow;
    AudioSource crackle;
    readonly List<Transform> flames = new List<Transform>();
    readonly List<Vector3> flameBase = new List<Vector3>();

    /// <summary>Start a fire where an incendiary grenade burst (dropped onto the ground below if it burst on a wall).</summary>
    public static RE4Fire Ignite(Vector3 at, Transform player)
    {
        EnsureAssets();
        Vector3 ground = at;
        if (Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 6f, IgnoreRaycastMask, QueryTriggerInteraction.Ignore))
            ground = hit.point;

        var go = new GameObject("Fire");
        go.layer = 2;
        go.transform.position = ground + Vector3.up * 0.02f;
        var f = go.AddComponent<RE4Fire>();
        f.player = player;
        f.born = Time.time;
        f.Build();

        RE4Target.MakeNoise(ground, 30f);
        Sfx.PlayAt(igniteSfx.Next(), ground, 1f, 4f);
        return f;
    }

    static void EnsureAssets()
    {
        if (poolMat) return;
        poolMat = Prims.Unlit(new Color(0.45f, 0.12f, 0.02f, 0.55f));
        flameMat = Prims.Unlit(new Color(1f, 0.45f, 0.08f, 0.85f));
        coreMat = Prims.Unlit(new Color(1f, 0.85f, 0.35f, 0.9f));
        igniteSfx = Sfx.FireIgnite();
        loopClip = Sfx.FireLoop();
    }

    void Build()
    {
        var pool = Prims.Make(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(Radius * 2f, 0.005f, Radius * 2f), poolMat, false);
        NoShadow(pool);

        // Tongues of flame scattered over the pool, denser in the middle.
        for (int i = 0; i < 16; i++)
        {
            Vector2 p = Random.insideUnitCircle * (Radius * 0.9f);
            var tongue = Prims.Make(PrimitiveType.Sphere, transform, new Vector3(p.x, 0.25f, p.y), new Vector3(0.35f, 0.5f, 0.35f),
                                    i % 3 == 0 ? coreMat : flameMat, false).transform;
            NoShadow(tongue.gameObject);
            flames.Add(tongue);
            flameBase.Add(tongue.localPosition);
        }

        glow = new GameObject("FireLight").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = Vector3.up * 0.8f;
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.55f, 0.2f);
        glow.range = 11f;
        glow.intensity = 4f;
        glow.shadows = LightShadows.None;

        crackle = gameObject.AddComponent<AudioSource>();
        crackle.clip = loopClip;
        crackle.loop = true;
        crackle.spatialBlend = 1f;
        crackle.rolloffMode = AudioRolloffMode.Logarithmic;
        crackle.minDistance = 3f;
        crackle.maxDistance = 40f;
        crackle.time = Random.value * loopClip.length;
        crackle.Play();
    }

    static void NoShadow(GameObject go)
    {
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    void Update()
    {
        float age = Time.time - born;
        if (age >= Duration) { Destroy(gameObject); return; }

        // Flames lick up and die down; the whole fire shrinks over its last second and a half.
        float life = Mathf.Clamp01((Duration - age) / 1.5f);
        float grow = Mathf.Clamp01(age / 0.25f);
        float size = life * grow;
        for (int i = 0; i < flames.Count; i++)
        {
            float n = Mathf.PerlinNoise(Time.time * 3f + i * 7.3f, i * 1.9f);
            float h = (0.4f + 1.1f * n) * size;
            flames[i].localScale = new Vector3(0.35f * size, h, 0.35f * size);
            flames[i].localPosition = flameBase[i] + Vector3.up * (h * 0.4f);
        }
        glow.intensity = (3f + 2f * Mathf.PerlinNoise(Time.time * 6f, 0.5f)) * size;
        crackle.volume = life;

        if (Time.time >= nextTick)
        {
            nextTick = Time.time + TickInterval;
            Burn();
        }
    }

    bool InFire(Vector3 feet)
    {
        Vector3 c = transform.position;
        float dy = feet.y - c.y;
        if (dy < -0.5f || dy > ReachUp) return false;
        Vector2 d = new Vector2(feet.x - c.x, feet.z - c.z);
        return d.sqrMagnitude < Radius * Radius;
    }

    void Burn()
    {
        foreach (var t in RE4Target.All)
            if (t && t.IsAlive && InFire(t.transform.position))
                Burning.Set(t, BurnAfter);

        if (player && InFire(player.position) && player.TryGetComponent<RE4Player>(out var pl))
            pl.TakeDamage(PlayerTickDamage);
    }

    // ------------------------------------------------------------------ burning enemies

    /// <summary>
    /// Zombies on fire: 1 HP every <see cref="TickInterval"/> s (each tick also makes them flinch) with flames
    /// on their body, until <see cref="BurnAfter"/> s after they last stood in a fire. Death puts the fire out.
    /// </summary>
    public class Burning : MonoBehaviour
    {
        class Entry { public float until, nextTick; public Transform flame; public List<Transform> tongues; }

        static Burning inst;
        readonly Dictionary<RE4Target, Entry> burning = new Dictionary<RE4Target, Entry>();
        readonly List<RE4Target> done = new List<RE4Target>();

        public static void Set(RE4Target t, float seconds)
        {
            if (!inst)
            {
                var go = new GameObject("Burning");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<Burning>();
            }
            if (!inst.burning.TryGetValue(t, out var e))
            {
                e = new Entry { nextTick = Time.time + 0.15f };
                e.flame = BuildBodyFlame(out e.tongues);
                inst.burning[t] = e;
            }
            e.until = Mathf.Max(e.until, Time.time + seconds);
        }

        public static bool IsBurning(RE4Target t) => inst && inst.burning.ContainsKey(t);

        static Transform BuildBodyFlame(out List<Transform> tongues)
        {
            EnsureAssets();
            var root = new GameObject("BodyFlame").transform;
            tongues = new List<Transform>();
            for (int i = 0; i < 6; i++)
            {
                var tg = Prims.Make(PrimitiveType.Sphere, root, new Vector3(Random.Range(-0.2f, 0.2f), 0.3f + i * 0.22f, Random.Range(-0.15f, 0.15f)),
                                    Vector3.one * 0.25f, i % 2 == 0 ? flameMat : coreMat, false).transform;
                NoShadow(tg.gameObject);
                tongues.Add(tg);
            }
            var l = new GameObject("BodyFlameLight").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = Vector3.up * 1.2f;
            l.type = LightType.Point;
            l.color = new Color(1f, 0.55f, 0.2f);
            l.range = 5f;
            l.intensity = 2f;
            l.shadows = LightShadows.None;
            return root;
        }

        void Update()
        {
            done.Clear();
            foreach (var kv in burning)
            {
                var t = kv.Key;
                var e = kv.Value;
                if (!t || !t.IsAlive || !t.gameObject.activeInHierarchy || Time.time > e.until) { done.Add(t); continue; }

                e.flame.position = t.transform.position;
                for (int i = 0; i < e.tongues.Count; i++)
                {
                    float n = Mathf.PerlinNoise(Time.time * 4f + i * 3.1f, i * 0.7f);
                    e.tongues[i].localScale = new Vector3(0.22f, 0.25f + 0.35f * n, 0.22f);
                }

                if (Time.time >= e.nextTick)
                {
                    e.nextTick = Time.time + TickInterval;
                    t.TakeHit(1, false, Vector3.up, RE4Target.HitType.Bullet); // straight up: flinch without a shove
                }
            }
            foreach (var t in done)
            {
                if (burning.TryGetValue(t, out var e) && e.flame) Destroy(e.flame.gameObject);
                burning.Remove(t);
            }
        }
    }
}
