using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared blast for the mine bolt and the rocket: damages and knocks down enemies, throws ragdolls and
/// loose props, hurts the player if they're too close, draws zombies in, plays the boom and a fireball.
/// </summary>
public static class RE4Explosion
{
    public struct Settings
    {
        public float radius;          // everything inside takes damage
        public float knockdownRadius; // inside this: knocked down; outside: staggered
        public float maxDamage, minDamage;
        public int selfDamage;        // player damage at the centre, halving towards selfRadius
        public float selfRadius;
        public float force;           // impulse on rigidbodies
        public float noise;           // zombies within this hear it
        public float fxScale;         // fireball / light size
        public bool storm;            // a lightning strike: white-violet instead of fire
    }

    static readonly Collider[] cols = new Collider[192];
    static readonly HashSet<Rigidbody> bodies = new HashSet<Rigidbody>();
    static readonly List<RE4Target> targets = new List<RE4Target>();
    static Sfx.Bank boom, bigBoom;
    static AudioSource ears;
    static AudioClip tinnitus;
    static Material fireMat, stormMat;

    public static void Detonate(Vector3 c, Settings s, Transform player)
    {
        // Enemies: knocked down up close, staggered further out. Copy: deaths can change the list.
        targets.Clear();
        targets.AddRange(RE4Target.All);
        foreach (var t in targets)
        {
            if (!t || !t.IsAlive) continue;
            Vector3 to = t.transform.position + Vector3.up * 0.9f - c;
            float d = to.magnitude;
            if (d > s.radius) continue;
            int dmg = Mathf.RoundToInt(Mathf.Lerp(s.maxDamage, s.minDamage, d / s.radius));
            Vector3 flat = to; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            flat.Normalize();
            if (d <= s.knockdownRadius) t.Knockdown(flat, dmg, Mathf.Lerp(2f, 1.1f, d / s.knockdownRadius));
            else { t.TakeHit(dmg, false, flat, RE4Target.HitType.Bullet); t.HeavyStagger(flat); }
        }

        RE4Barricade.Blast(c, s.radius * 0.7f);

        // Ragdolls, gibs and loose props get thrown.
        bodies.Clear();
        int n = Physics.OverlapSphereNonAlloc(c, s.radius, cols, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var rb = cols[i].attachedRigidbody;
            if (rb && !rb.isKinematic && bodies.Add(rb))
                rb.AddExplosionForce(s.force * Mathf.Min(1f, rb.mass / 8f), c, s.radius, 0.6f, ForceMode.Impulse); // light limbs get less, or they are torn about
        }

        // The player, if they're standing in it.
        if (player && s.selfDamage > 0)
        {
            float pd = Vector3.Distance(player.position + Vector3.up * 0.9f, c);
            if (pd < s.selfRadius && player.TryGetComponent<RE4Player>(out var pl))
            {
                pl.TakeDamage(Mathf.RoundToInt(s.selfDamage * (1f - pd / s.selfRadius * 0.5f)));
                Vector3 push = player.position - c; push.y = 0f;
                pl.Push(push.normalized * (4f + s.fxScale * 2f));
            }
        }

        RE4Target.MakeNoise(c, s.noise);
        bool big = s.fxScale > 1.2f; // the rocket
        if (boom == null) { boom = Sfx.Explosion(false); bigBoom = Sfx.Explosion(true); }
        Sfx.PlayAt((big ? bigBoom : boom).Next(), c, 1f, 4f + s.fxScale * 2f);
        if (player) RingEars(Vector3.Distance(player.position + Vector3.up * 1.5f, c), s);
        SpawnFx(c, s.fxScale, s.storm);
    }

    /// <summary>Caught close to a blast: your ears ring for a few seconds (louder the closer it was).</summary>
    public static void RingEars(float dist, Settings s)
    {
        float range = s.radius * 1.3f;
        if (dist > range) return;
        if (!ears)
        {
            if (!tinnitus) tinnitus = Sfx.Tinnitus();
            var go = new GameObject("EarRinging");
            Object.DontDestroyOnLoad(go);
            ears = go.AddComponent<AudioSource>();
            ears.playOnAwake = false;
            ears.spatialBlend = 0f;
            ears.priority = 10;
        }
        float amount = (1f - dist / range) * Mathf.Clamp01(s.fxScale);
        ears.bypassListenerEffects = true; // the ringing is inside your head: not muffled with the rest
        ears.Stop();
        ears.clip = tinnitus;
        ears.volume = Mathf.Lerp(1f, 0.25f, dist / range) * Mathf.Clamp01(s.fxScale);
        ears.Play();
        Deafness.Hit(amount);
    }

    /// <summary>
    /// Temporary hearing loss after a blast close by: everything (except the ringing) goes dull and muffled,
    /// then hearing comes back over a few seconds. A low-pass filter on the AudioListener filters the whole mix.
    /// </summary>
    class Deafness : MonoBehaviour
    {
        static Deafness inst;
        AudioLowPassFilter lpf;
        float deaf, recover;

        public static void Hit(float amount)
        {
            if (amount <= 0.05f) return;
            if (!inst)
            {
#if UNITY_2023_1_OR_NEWER
                var listener = Object.FindAnyObjectByType<AudioListener>();
#else
                var listener = Object.FindObjectOfType<AudioListener>();
#endif
                if (!listener) return;
                inst = listener.gameObject.AddComponent<Deafness>();
                inst.lpf = listener.gameObject.AddComponent<AudioLowPassFilter>();
            }
            inst.deaf = Mathf.Max(inst.deaf, amount);
            inst.recover = 1f / Mathf.Lerp(1.5f, 6f, amount); // worse hits take longer to come back
        }

        void Update()
        {
            deaf = Mathf.MoveTowards(deaf, 0f, recover * Time.unscaledDeltaTime);
            float k = deaf * deaf * (3f - 2f * deaf);              // eased: stays dull, then clears
            lpf.cutoffFrequency = Mathf.Lerp(22000f, 300f, k);
            lpf.lowpassResonanceQ = 1f;
            lpf.enabled = deaf > 0f;
        }
    }

    static void SpawnFx(Vector3 c, float scale, bool storm)
    {
        if (!fireMat) fireMat = Prims.Unlit(new Color(1f, 0.6f, 0.2f, 0.85f));
        if (!stormMat) stormMat = Prims.Unlit(new Color(0.84f, 0.8f, 1f, 0.5f));
        var fx = new GameObject("Explosion");
        fx.transform.position = c;
        var ball = Prims.Make(PrimitiveType.Sphere, fx.transform, Vector3.zero, Vector3.one * 0.5f, storm ? stormMat : fireMat, false);
        ball.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var light = fx.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = storm ? new Color(0.75f, 0.7f, 1f) : new Color(1f, 0.6f, 0.25f);
        light.range = 14f * scale;
        light.intensity = 8f;
        var f = fx.AddComponent<Fireball>();
        f.ball = ball.transform;
        f.size = 3.2f * scale;
        f.life = 0.2f + 0.08f * scale;
    }

    /// <summary>Fireball that swells and fades.</summary>
    class Fireball : MonoBehaviour
    {
        public Transform ball;
        public float size = 3.2f, life = 0.25f;
        float t;
        Light l;
        void Start() { l = GetComponent<Light>(); }
        void Update()
        {
            t += Time.deltaTime / life;
            if (t >= 1f) { Destroy(gameObject); return; }
            ball.localScale = Vector3.one * Mathf.Lerp(0.5f, size, Mathf.Sqrt(t));
            if (l) l.intensity = 8f * (1f - t);
        }
    }
}
