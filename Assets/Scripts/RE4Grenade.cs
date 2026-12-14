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

    static Material bodyMat, metalMat, fuseMat;
    static Sfx.Bank bounceSfx;
    static PhysMat bouncy;

    Transform player;
    float explodeAt, nextBounceSound;
    Renderer fuseLight;

    /// <summary>Throw velocity for a given aim direction (shared with the arc preview).</summary>
    public static Vector3 ThrowVelocity(Vector3 aimDir, Vector3 camRight)
    {
        Vector3 d = Quaternion.AngleAxis(-ThrowLift, camRight) * aimDir;
        return d.normalized * ThrowSpeed;
    }

    public static RE4Grenade Throw(RE4Gun gun, Vector3 from, Vector3 velocity)
    {
        EnsureAssets();
        var go = new GameObject("Grenade");
        go.layer = 2; // ignored by gun raycasts and the aim ray
        go.transform.position = from;
        var g = go.AddComponent<RE4Grenade>();
        var pl = gun ? gun.GetComponentInParent<RE4Player>() : null;
        g.player = pl ? pl.transform : null;
        g.explodeAt = Time.time + Fuse;
        BuildMesh(go.transform, out g.fuseLight);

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
        bounceSfx = Sfx.GrenadeBounce();
        bouncy = new PhysMat("Grenade")
        {
            bounciness = 0.35f, dynamicFriction = 0.6f, staticFriction = 0.6f,
            bounceCombine = PhysMatCombine.Maximum,
        };
    }

    /// <summary>The grenade model (also held in the hand). Centred on its body. fuse: a small glowing
    /// fuse cap (only on a live, thrown grenade).</summary>
    public static Transform BuildMesh(Transform parent, out Renderer fuse, bool live = true)
    {
        EnsureAssets();
        var root = new GameObject("GrenadeMesh").transform;
        root.SetParent(parent, false);
        var parts = new System.Collections.Generic.List<GameObject>
        {
            Prims.Make(PrimitiveType.Sphere, root, Vector3.zero, new Vector3(0.06f, 0.075f, 0.06f), bodyMat, false),             // body
            Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0.045f, 0f), new Vector3(0.026f, 0.012f, 0.026f), metalMat, false), // fuse head
            Prims.Make(PrimitiveType.Cube, root, new Vector3(0.016f, 0.02f, 0f), new Vector3(0.008f, 0.06f, 0.014f), metalMat, false, Quaternion.Euler(0f, 0f, -12f)), // spoon
        };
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
            RE4Explosion.Detonate(transform.position + Vector3.up * 0.1f, Blast, player);
            Destroy(gameObject);
        }
    }

    void OnCollisionEnter(Collision c)
    {
        if (Time.time < nextBounceSound || c.relativeVelocity.sqrMagnitude < 1.5f) return;
        nextBounceSound = Time.time + 0.12f;
        Sfx.PlayAt(bounceSfx.Next(), transform.position, Mathf.Clamp01(c.relativeVelocity.magnitude / 8f));
    }
}
