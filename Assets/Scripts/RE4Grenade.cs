using UnityEngine;
#if UNITY_6000_0_OR_NEWER
using PhysMat = UnityEngine.PhysicsMaterial;
using PhysMatCombine = UnityEngine.PhysicsMaterialCombine;
#else
using PhysMat = UnityEngine.PhysicMaterial;
using PhysMatCombine = UnityEngine.PhysicMaterialCombine;
#endif

/// <summary>
/// A thrown hand grenade (<see cref="RE4Gun.Kind.Grenade"/>). A small rigidbody that bounces and rolls,
/// then goes off when its fuse runs out (it does not explode on impact). Uses the shared
/// <see cref="RE4Explosion"/> blast: smaller than a rocket, bigger than a mine bolt.
///
/// Flash variant (<see cref="RE4Gun.Kind.FlashGrenade"/>): no damage. Every zombie within
/// <see cref="FlashRadius"/> with a clear line to the flash is stunned for a few seconds and left wide
/// open (fliers drop out of the sky). If you're looking at it, your screen whites out too.
///
/// Incendiary variant (<see cref="RE4Gun.Kind.IncendiaryGrenade"/>): bursts on its first solid impact (or when
/// the fuse runs out) and leaves a pool of fire (<see cref="RE4Fire"/>).
/// </summary>
public class RE4Grenade : MonoBehaviour
{
    public const float ThrowSpeed = 16f, ThrowLift = 8f; // m/s, and degrees above the aim line
    public const float Fuse = 2.5f;

    public static readonly RE4Explosion.Settings Blast = new RE4Explosion.Settings
    {
        radius = 5.5f, knockdownRadius = 3.5f, maxDamage = 15f, minDamage = 4f,
        selfDamage = 45, selfRadius = 4f, force = 22f, noise = 70f, fxScale = 1.2f, // <= 1.2: regular boom, not the rocket's
    };

    public const float FlashRadius = 12f, FlashStunMax = 5.5f, FlashStunMin = 3f;
    public const float FlashPlayerRange = 15f;
    // fxScale 1: full ringing and deafness up close (a flashbang is built to deafen).
    static readonly RE4Explosion.Settings FlashEars = new RE4Explosion.Settings { radius = 9f, fxScale = 1f };

    static Material bodyMat, metalMat, fuseMat, flashBodyMat, flashBandMat, fireBodyMat, fireBandMat;
    static Sfx.Bank bounceSfx, flashBounceSfx, flashBangSfx, spoonSfx;
    static PhysMat bouncy;

    Transform player;
    bool flash, fire;
    float explodeAt, nextBounceSound, thrownAt;
    Renderer fuseLight;

    /// <summary>Throw velocity for a given aim direction (shared with the arc preview).</summary>
    public static Vector3 ThrowVelocity(Vector3 aimDir, Vector3 camRight)
    {
        Vector3 d = Quaternion.AngleAxis(-ThrowLift, camRight) * aimDir;
        return d.normalized * ThrowSpeed;
    }

    public static RE4Grenade Throw(RE4Gun gun, Vector3 from, Vector3 velocity, bool flash = false, bool fire = false)
    {
        EnsureAssets();
        var go = new GameObject(fire ? "IncendiaryGrenade" : flash ? "FlashGrenade" : "Grenade");
        go.layer = 2; // ignored by gun raycasts and the aim ray
        go.transform.position = from;
        var g = go.AddComponent<RE4Grenade>();
        var pl = gun ? gun.GetComponentInParent<RE4Player>() : null;
        g.player = pl ? pl.transform : null;
        g.flash = flash;
        g.fire = fire;
        g.thrownAt = Time.time;
        g.explodeAt = Time.time + Fuse;
        BuildMesh(go.transform, out g.fuseLight, true, flash, fire);
        Sfx.PlayAt(spoonSfx.Next(), from, 0.9f); // spoon flies off as it leaves the hand: fuse is burning

        var col = go.AddComponent<SphereCollider>();
        col.radius = 0.055f;
        col.sharedMaterial = bouncy;
        if (pl && pl.TryGetComponent<CharacterController>(out var cc)) Physics.IgnoreCollision(col, cc);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.4f;
#if UNITY_6000_0_OR_NEWER
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.6f;
#else
        rb.drag = 0.05f;
        rb.angularDrag = 0.6f;
#endif
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = velocity;
#else
        rb.velocity = velocity;
#endif
        rb.angularVelocity = Random.onUnitSphere * 12f;
        return g;
    }

    static void EnsureAssets()
    {
        if (bodyMat) return;
        bodyMat = Prims.Lit(new Color(0.24f, 0.28f, 0.17f));
        metalMat = Prims.Lit(new Color(0.35f, 0.35f, 0.37f));
        fuseMat = Prims.Unlit(new Color(1f, 0.3f, 0.1f));
        flashBodyMat = Prims.Lit(new Color(0.6f, 0.62f, 0.64f));
        flashBandMat = Prims.Lit(new Color(0.85f, 0.85f, 0.8f));
        fireBodyMat = Prims.Lit(new Color(0.3f, 0.08f, 0.06f));
        fireBandMat = Prims.Lit(new Color(0.9f, 0.55f, 0.1f));
        bounceSfx = Sfx.GrenadeBounce();
        flashBangSfx = Sfx.FlashBang();
        flashBounceSfx = Sfx.FlashBounce();
        spoonSfx = Sfx.SpoonRelease();
        bouncy = new PhysMat("Grenade")
        {
            bounciness = 0.35f, dynamicFriction = 0.6f, staticFriction = 0.6f,
            bounceCombine = PhysMatCombine.Maximum,
        };
    }

    /// <summary>The grenade model (also held in the hand). Centred on its body. fuse: a small glowing
    /// fuse cap (only on a live, thrown grenade). flash: grey canister with a pale band instead of the olive egg.
    /// fire: taller dark-red canister with an orange band (incendiary).</summary>
    public static Transform BuildMesh(Transform parent, out Renderer fuse, bool live = true, bool flash = false, bool fire = false)
    {
        EnsureAssets();
        string name = fire ? "FireGrenade" : flash ? "FlashGrenade" : "Grenade";
        var root = RE4Models.Whole(name, "GrenadeMesh", parent);
        if (root)
        {
            fuse = null;
            if (!live) return root;
            foreach (Transform c in root) if (c.name != "Body") c.gameObject.SetActive(false);      // pin pulled, lever flown
            fuse = Prims.Make(PrimitiveType.Sphere, root, new Vector3(0f, fire ? 0.073f : 0.062f, 0f), Vector3.one * 0.012f, fuseMat, false).GetComponent<Renderer>();
            RE4Surfaces.NoShadows(fuse);
            return root;
        }
        root = new GameObject("GrenadeMesh").transform;
        root.SetParent(parent, false);
        var parts = new System.Collections.Generic.List<GameObject>
        {
            fire ? Prims.Make(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.05f, 0.05f, 0.05f), fireBodyMat, false)     // incendiary canister
            : flash ? Prims.Make(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.05f, 0.04f, 0.05f), flashBodyMat, false)   // canister
                  : Prims.Make(PrimitiveType.Sphere, root, Vector3.zero, new Vector3(0.06f, 0.075f, 0.06f), bodyMat, false),       // body
            Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0.045f, 0f), new Vector3(0.026f, 0.012f, 0.026f), metalMat, false), // fuse head
            Prims.Make(PrimitiveType.Cube, root, new Vector3(0.016f, 0.02f, 0f), new Vector3(0.008f, 0.06f, 0.014f), metalMat, false, Quaternion.Euler(0f, 0f, -12f)), // spoon
        };
        if (fire)
            parts.Add(Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0.015f, 0f), new Vector3(0.052f, 0.008f, 0.052f), fireBandMat, false)); // band
        else if (flash)
            parts.Add(Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0.012f, 0f), new Vector3(0.052f, 0.008f, 0.052f), flashBandMat, false)); // band
        fuse = null;
        if (live)
        {
            var f = Prims.Make(PrimitiveType.Sphere, root, new Vector3(0f, 0.054f, 0f), Vector3.one * 0.012f, fuseMat, false);
            parts.Add(f);
            fuse = f.GetComponent<Renderer>();
        }
        else
        {
            parts.Add(Prims.Make(PrimitiveType.Cylinder, root, new Vector3(-0.022f, 0.048f, 0f), new Vector3(0.022f, 0.002f, 0.022f), metalMat, false, Quaternion.Euler(0f, 0f, 90f))); // pin ring
        }
        foreach (var p in parts)
        {
            var r = p.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return root;
    }

    void Update()
    {
        // Fuse cap flickers, faster as it burns down.
        float left = explodeAt - Time.time;
        if (fuseLight) fuseLight.enabled = Mathf.Repeat(Time.time, left < 0.8f ? 0.08f : 0.25f) < (left < 0.8f ? 0.04f : 0.15f);
        if (left <= 0f)
        {
            if (fire) RE4Fire.Ignite(transform.position, player);
            else if (flash) Flash(transform.position + Vector3.up * 0.1f);
            else RE4Explosion.Detonate(transform.position + Vector3.up * 0.1f, Blast, player);
            Destroy(gameObject);
        }
    }

    const int IgnoreRaycastMask = ~(1 << 2);

    /// <summary>Nothing solid between the flash and this point (a zombie's own body doesn't count).</summary>
    static bool ClearLine(Vector3 from, Vector3 to, RE4Target self)
    {
        Vector3 d = to - from;
        if (!Physics.Raycast(from, d, out RaycastHit h, d.magnitude, IgnoreRaycastMask, QueryTriggerInteraction.Ignore)) return true;
        return self && h.collider.TryGetComponent<TargetHitbox>(out var box) && box.owner == self;
    }

    void Flash(Vector3 c)
    {
        // Zombies that can see it: stunned, longer the closer they are.
        foreach (var t in new System.Collections.Generic.List<RE4Target>(RE4Target.All))
        {
            if (!t || !t.IsAlive) continue;
            Vector3 eyes = t.transform.position + Vector3.up * 1.6f;
            float d = Vector3.Distance(eyes, c);
            if (d > FlashRadius || !ClearLine(c, eyes, t)) continue;
            t.Blind(Mathf.Lerp(FlashStunMax, FlashStunMin, d / FlashRadius));
        }

        // You: whited out if you're looking at it (less if it's off to the side), ears ring up close.
        if (player)
        {
            var pl = player.GetComponent<RE4Player>();
            var cam = pl && pl.Cam ? pl.Cam.transform : null;
            Vector3 eye = cam ? cam.position : player.position + Vector3.up * 1.6f;
            float d = Vector3.Distance(eye, c);
            if (d < FlashPlayerRange && ClearLine(c, eye, null))
            {
                float facing = cam ? Vector3.Dot(cam.forward, (c - eye).normalized) : 1f; // 1 = looking right at it
                float amount = (1f - d / FlashPlayerRange) * Mathf.Lerp(0.15f, 1f, Mathf.InverseLerp(-0.3f, 0.9f, facing));
                FlashHud.Show(amount);
            }
            RE4Explosion.RingEars(d, FlashEars);
        }

        RE4Target.MakeNoise(c, 40f);
        Sfx.PlayAt(flashBangSfx.Next(), c, 1f, 5f);

        var fx = new GameObject("FlashBurst");
        fx.transform.position = c;
        var l = fx.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.95f, 0.97f, 1f);
        l.range = 25f;
        l.intensity = 14f;
        Destroy(fx, 0.08f);
    }

    /// <summary>Full-screen white-out that fades. Drawn on top of the HUD.</summary>
    class FlashHud : MonoBehaviour
    {
        static FlashHud inst;
        float strength, fadeTime = 1f, started;

        public static void Show(float amount)
        {
            if (amount <= 0.02f) return;
            if (!inst)
            {
                var go = new GameObject("FlashHud");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<FlashHud>();
            }
            // A stronger flash replaces a weaker one; it lasts 0.5–3.5 s depending on how hard it hit.
            float now = inst.Current();
            if (amount < now) return;
            inst.strength = Mathf.Clamp01(amount);
            inst.fadeTime = 0.5f + 3f * inst.strength;
            inst.started = Time.time;
        }

        float Current()
        {
            float t = (Time.time - started) / fadeTime;
            if (t >= 1f) return 0f;
            float hold = 0.25f; // full white for the first quarter, then fade
            return strength * (t < hold ? 1f : 1f - (t - hold) / (1f - hold));
        }

        void OnGUI()
        {
            float a = Current();
            if (a <= 0f) return;
            GUI.depth = -1000;
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }

    void OnCollisionEnter(Collision c)
    {
        // Incendiary: the canister breaks on the first real impact (not on a zombie's body brushing it at release).
        if (fire && Time.time > thrownAt + 0.1f && c.relativeVelocity.sqrMagnitude > 4f)
        {
            RE4Fire.Ignite(c.contactCount > 0 ? c.GetContact(0).point : transform.position, player);
            Destroy(gameObject);
            fire = false; // don't ignite twice if more contacts arrive this frame
            return;
        }
        if (Time.time < nextBounceSound || c.relativeVelocity.sqrMagnitude < 1.5f) return;
        nextBounceSound = Time.time + 0.12f;
        Sfx.PlayAt((flash ? flashBounceSfx : bounceSfx).Next(), transform.position, Mathf.Clamp01(c.relativeVelocity.magnitude / 8f));
    }
}
