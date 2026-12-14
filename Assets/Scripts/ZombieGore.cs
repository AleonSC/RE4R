using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dismemberment. Damage is tracked per limb segment (upper arm, forearm, thigh, shin); past the segment's
/// toughness it is shot off: a physics copy of that segment (and everything below it) flies away and the
/// real one is hidden, leaving a bloody stump. The rig itself stays whole, so the animation, the ragdoll and
/// respawning keep working. A lost leg turns the zombie into a crawler; lost arms take away its attacks.
/// Works on corpses too.
/// </summary>
public class ZombieGore : MonoBehaviour
{
    class Limb { public Transform bone; public float hp, dmg; public bool off, leg; public int side; public GameObject stump; }

    readonly Dictionary<Transform, Limb> limbs = new Dictionary<Transform, Limb>();
    RE4Target target;
    ZombieRig rig;
    ZombieRagdoll ragdoll;
    Vector3 lastPos, vel;

    public void Init(RE4Target owner, ZombieRig bones, ZombieRagdoll body)
    {
        target = owner; rig = bones; ragdoll = body;
        // toughness in damage points (pistol 1, shotgun pellet ~0.9, sniper 5)
        Add(rig.shA, 4.5f, false, 1); Add(rig.elA, 3.5f, false, 1);
        Add(rig.shB, 4.5f, false, -1); Add(rig.elB, 3.5f, false, -1);
        Add(rig.hipA, 5f, true, 1); Add(rig.kneeA, 4f, true, 1);
        Add(rig.hipB, 5f, true, -1); Add(rig.kneeB, 4f, true, -1);
        target.LimbHit += OnLimbHit;
        lastPos = transform.position;
    }

    void Add(Transform bone, float hp, bool leg, int side) => limbs[bone] = new Limb { bone = bone, hp = hp, leg = leg, side = side };

    void OnDestroy() { if (target) target.LimbHit -= OnLimbHit; }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt > 0f) vel = Vector3.Lerp(vel, (transform.position - lastPos) / dt, 1f - Mathf.Exp(-10f * dt));
        lastPos = transform.position;
    }

    void OnLimbHit(TargetHitbox box, float damage, Vector3 dir)
    {
        if (!limbs.TryGetValue(box.transform, out var l) || l.off) return;
        l.dmg += damage;
        if (l.dmg >= l.hp) Sever(l, dir);
    }

    void Sever(Limb l, Vector3 dir)
    {
        // everything below the cut goes with it
        foreach (var o in limbs.Values) if (o.bone.IsChildOf(l.bone)) o.off = true;

        // --- the flying piece: a physics copy of the segment and its children
        var src = l.bone;
        var gib = Instantiate(src.gameObject, src.position, src.rotation);
        gib.name = "Gib";
        gib.transform.localScale = src.lossyScale;
        var rootJoint = gib.GetComponent<CharacterJoint>();
        if (rootJoint) DestroyImmediate(rootJoint); // it was tied to the body; inner joints (elbow, knee) stay
        if (!gib.GetComponent<Rigidbody>()) gib.AddComponent<Rigidbody>().mass = l.leg ? 6f : 2f;
        foreach (var hb in gib.GetComponentsInChildren<TargetHitbox>()) Destroy(hb);
        var cc = ZombieBody.PlayerCollider();
        foreach (var c in gib.GetComponentsInChildren<Collider>())
        {
            var cr = c.GetComponent<Renderer>();
            c.enabled = !cr || cr.enabled; // parts shot off earlier stay gone
            foreach (var own in rig.hitboxes) Physics.IgnoreCollision(c, own);
            if (cc) Physics.IgnoreCollision(c, cc);
        }
        var srcRb = src.GetComponent<Rigidbody>();
        Vector3 baseVel = srcRb && !srcRb.isKinematic ? Velocity(srcRb) : vel;
        Vector3 flat = dir; flat.y = 0f; flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.zero;
        foreach (var rb in gib.GetComponentsInChildren<Rigidbody>())
        {
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            SetVelocity(rb, baseVel + flat * Random.Range(2.5f, 4.5f) + Vector3.up * Random.Range(1.5f, 3f));
            rb.angularVelocity = Random.insideUnitSphere * 12f;
        }
        gib.AddComponent<Gib>();
        var spurtGib = gib.AddComponent<BloodSpurt>();
        spurtGib.Init(gib.transform, true, 0.8f);

        // --- hide the real segment, leave a stump
        foreach (var r in src.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var c in src.GetComponentsInChildren<Collider>()) { c.enabled = false; ragdoll.Severed.Add(c); }
        float rad = l.leg ? (src == rig.hipA || src == rig.hipB ? 0.17f : 0.12f) : (src == rig.shA || src == rig.shB ? 0.11f : 0.09f);
        l.stump = Prims.Make(PrimitiveType.Sphere, src.parent, src.localPosition, new Vector3(rad, rad * 0.7f, rad), ZombieBuilder.BloodMaterial, false);
        l.stump.name = "Stump";
        l.stump.AddComponent<BloodSpurt>().Init(src, false, 2.2f);

        if (l.leg) target.LoseLeg();
        else target.LoseArm(l.side);
    }

    /// <summary>Respawned: grow everything back.</summary>
    public void Regrow()
    {
        foreach (var l in limbs.Values)
        {
            l.dmg = 0f;
            if (!l.off) continue;
            l.off = false;
            if (l.stump) { Destroy(l.stump); l.stump = null; }
            foreach (var r in l.bone.GetComponentsInChildren<Renderer>()) r.enabled = true;
            foreach (var c in l.bone.GetComponentsInChildren<Collider>()) c.enabled = true;
        }
        ragdoll.Severed.Clear();
    }

    static Vector3 Velocity(Rigidbody rb)
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }

    static void SetVelocity(Rigidbody rb, Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }
}

/// <summary>Severed limb: lies around for a while, then shrinks away.</summary>
public class Gib : MonoBehaviour
{
    float life = 12f;
    void Update()
    {
        life -= Time.deltaTime;
        if (life < 1f) transform.localScale *= Mathf.Max(0f, 1f - Time.deltaTime * 3f);
        if (life <= 0f) Destroy(gameObject);
    }
}

/// <summary>Pumps blood droplets out of a wound for a few seconds, weakening as it goes.</summary>
public class BloodSpurt : MonoBehaviour
{
    Transform src;
    bool alongUp;
    float duration, t, acc;

    /// <param name="limb">The limb bone: blood leaves along its length (down it for a stump, up it for the severed piece).</param>
    public void Init(Transform limb, bool fromSeveredPiece, float seconds) { src = limb; alongUp = fromSeveredPiece; duration = seconds; }

    void Update()
    {
        if (!src) { Destroy(this); return; }
        float dt = Time.deltaTime;
        t += dt;
        if (t > duration) { Destroy(this); return; }
        float k = 1f - t / duration;
        float pulse = 0.55f + 0.45f * Mathf.Sin(t * 14f); // heartbeat-ish pumping
        acc += dt * 45f * k * pulse;
        Vector3 outDir = alongUp ? src.up : -src.up;
        Vector3 at = alongUp ? src.position : transform.position;
        var mat = ZombieBuilder.BloodMaterial;
        while (acc >= 1f)
        {
            acc -= 1f;
            float s = Random.Range(0.012f, 0.028f);
            var d = Prims.Make(PrimitiveType.Sphere, null, at, Vector3.one * s, mat, false);
            d.name = "Blood";
            d.AddComponent<BloodDrop>().vel = outDir * Random.Range(1f, 2.6f) * (0.4f + 0.6f * k) + Random.insideUnitSphere * 0.5f;
        }
    }
}
