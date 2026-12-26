using UnityEngine;

/// <summary>
/// A rocket fired by the rocket launcher (<see cref="RE4Gun.Kind.RocketLauncher"/>).
/// Leaves the tube slowly, the motor kicks in and it speeds up, flying dead straight (no drop) with a
/// flame, light, smoke trail and roar. It blows up on the first thing it touches (zombie, corpse, wall,
/// floor) or after a few seconds in the air. A direct hit adds damage on top of the blast.
/// The blast is huge: it kills most of a crowd and will kill you too at point-blank range.
/// </summary>
public class RE4Rocket : MonoBehaviour
{
    public const float StartSpeed = 20f, MaxSpeed = 50f, Accel = 90f, MaxLife = 5f;
    public const int DirectHitDamage = 20;
    const int IgnoreRaycastMask = ~(1 << 2);

    public static readonly RE4Explosion.Settings Blast = new RE4Explosion.Settings
    {
        radius = 6.5f, knockdownRadius = 4.5f, maxDamage = 20f, minDamage = 5f,
        selfDamage = 60, selfRadius = 5f, force = 30f, noise = 80f, fxScale = 1.8f,
    };

    static Material bodyMat, noseMat, finMat, flameMat, smokeMat;
    static AudioClip motorClip;

    Transform player;
    Vector3 pos, dir, visualOffset;
    float speed, born;
    TrailRenderer trail;
    AudioSource motor;

    public static RE4Rocket Launch(RE4Gun gun, Vector3 origin, Vector3 dir, Vector3 visualStart)
    {
        EnsureAssets();
        var go = new GameObject("Rocket");
        go.layer = 2;
        var r = go.AddComponent<RE4Rocket>();
        var pl = gun ? gun.GetComponentInParent<RE4Player>() : null;
        r.player = pl ? pl.transform : null;
        r.pos = origin;
        r.dir = dir.normalized;
        r.speed = StartSpeed;
        r.visualOffset = visualStart - origin;
        r.born = Time.time;
        go.transform.SetPositionAndRotation(visualStart, Quaternion.LookRotation(r.dir));
        BuildMesh(go.transform, true);
        r.AddFlightEffects();
        return r;
    }

    static void EnsureAssets()
    {
        if (bodyMat) return;
        bodyMat = Prims.Lit(new Color(0.28f, 0.32f, 0.22f));
        noseMat = Prims.Lit(new Color(0.2f, 0.22f, 0.16f));
        finMat = Prims.Lit(new Color(0.12f, 0.12f, 0.12f));
        flameMat = Prims.Unlit(new Color(1f, 0.7f, 0.3f));
        smokeMat = Prims.Unlit(new Color(0.75f, 0.75f, 0.75f, 0.5f));
        motorClip = Sfx.RocketMotor();
    }

    /// <summary>The rocket model (also used for the one loaded in the tube). Points along +Z, nose tip at z = 0.
    /// lit adds the motor flame at the tail.</summary>
    public static Transform BuildMesh(Transform parent, bool lit)
    {
        EnsureAssets();
        var root = RE4Models.Whole("Rocket", "RocketMesh", parent);
        if (!root)
        {
            root = new GameObject("RocketMesh").transform;
            root.SetParent(parent, false);
            var cyl = Quaternion.Euler(90f, 0f, 0f);
            var parts = new[]
            {
                Prims.Make(PrimitiveType.Sphere, root, new Vector3(0f, 0f, -0.09f), new Vector3(0.085f, 0.085f, 0.18f), noseMat, false),    // warhead nose
                Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0f, -0.2f), new Vector3(0.085f, 0.08f, 0.085f), noseMat, false, cyl), // warhead body
                Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0f, -0.42f), new Vector3(0.045f, 0.15f, 0.045f), bodyMat, false, cyl), // motor tube
                Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.55f), new Vector3(0.14f, 0.004f, 0.06f), finMat, false),
                Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.55f), new Vector3(0.004f, 0.14f, 0.06f), finMat, false),
            };
            foreach (var p in parts) RE4Surfaces.NoShadows(p.GetComponent<Renderer>());
        }
        Transform flame = null;
        if (lit)
        {
            flame = Prims.Make(PrimitiveType.Sphere, root, new Vector3(0f, 0f, -0.66f), new Vector3(0.06f, 0.06f, 0.18f), flameMat, false).transform;
            flame.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return root;
    }

    void AddFlightEffects()
    {
        var l = new GameObject("MotorLight").AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.localPosition = new Vector3(0f, 0f, -0.8f);
        l.type = LightType.Point;
        l.color = new Color(1f, 0.65f, 0.3f);
        l.range = 8f;
        l.intensity = 3f;
        l.shadows = LightShadows.None;

        trail = gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = smokeMat;
        trail.time = 1.2f;
        trail.startWidth = 0.12f;
        trail.endWidth = 0.6f;
        trail.minVertexDistance = 0.3f;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(new Color(1f, 0.8f, 0.5f), 0f), new GradientColorKey(new Color(0.6f, 0.6f, 0.6f), 0.08f), new GradientColorKey(new Color(0.5f, 0.5f, 0.5f), 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0.4f, 0.3f), new GradientAlphaKey(0f, 1f) },
        };

        var src = motor = gameObject.AddComponent<AudioSource>();
        src.clip = motorClip;
        src.pitch = 0.8f;
        src.loop = true;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 3f;
        src.maxDistance = 80f;
        src.dopplerLevel = 0.6f;
        src.Play();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (Time.time > born + MaxLife) { Explode(pos, null); return; }

        speed = Mathf.Min(speed + Accel * dt, MaxSpeed);
        if (motor) motor.pitch = Mathf.Lerp(0.8f, 1.15f, Mathf.InverseLerp(StartSpeed, MaxSpeed, speed)); // motor spools up
        float len = speed * dt;
        if (Physics.Raycast(pos, dir, out RaycastHit hit, len, IgnoreRaycastMask, QueryTriggerInteraction.Ignore))
        {
            hit.collider.TryGetComponent<TargetHitbox>(out var box);
            Explode(hit.point - dir * 0.15f, box);
            return;
        }

        pos += dir * len;
        visualOffset = Vector3.MoveTowards(visualOffset, Vector3.zero, 1.5f * dt);
        transform.position = pos + visualOffset;
    }

    void Explode(Vector3 at, TargetHitbox direct)
    {
        if (direct && direct.owner && direct.owner.IsAlive)
        {
            Vector3 flat = dir; flat.y = 0f;
            direct.owner.HitLimb(direct, DirectHitDamage, dir);
            direct.owner.TakeHit(DirectHitDamage, direct.isHead, flat, RE4Target.HitType.Bullet);
        }
        RE4Explosion.Detonate(at, Blast, player);

        // Let the smoke trail hang in the air and fade instead of vanishing with the rocket.
        if (trail)
        {
            var keep = new GameObject("RocketSmoke");
            keep.transform.position = transform.position;
            var t2 = keep.AddComponent<TrailRenderer>();
            t2.sharedMaterial = trail.sharedMaterial;
            t2.time = trail.time; t2.startWidth = trail.startWidth; t2.endWidth = trail.endWidth;
            t2.colorGradient = trail.colorGradient;
            t2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pts = new Vector3[trail.positionCount];
            trail.GetPositions(pts);
            t2.AddPositions(pts);
            t2.emitting = false;
            Destroy(keep, trail.time + 0.1f);
        }
        Destroy(gameObject);
    }
}
