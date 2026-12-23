using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dismemberment. Damage is tracked per limb segment (upper arm, forearm, thigh, shin); past the segment's
/// toughness it is shot off: a physics copy of that segment (and everything below it) flies away and the
/// real one is hidden, leaving a bloody stump. The rig itself stays whole, so the animation, the ragdoll and
/// respawning keep working. A lost leg turns the zombie into a crawler; lost arms take away its attacks.
/// Bullets that don't take anything off leave a hole where they went in. Works on corpses too.
/// </summary>
public class ZombieGore : MonoBehaviour
{
    class Limb { public Transform bone; public float hp, dmg; public bool off, leg; public int side; public GameObject stump; }

    // bullet holes: the oldest is reused, and none are drawn from far away
    const int MaxHoles = 6;
    readonly List<MeshRenderer> holes = new List<MeshRenderer>();
    int nextHole;
    bool holesShown = true;

    readonly Dictionary<Transform, Limb> limbs = new Dictionary<Transform, Limb>();
    RE4Target target;
    ZombieRig rig;
    ZombieRagdoll ragdoll;
    Vector3 lastPos, vel;
    static Sfx.Bank limbOffSfx;

    public void Init(RE4Target owner, ZombieRig bones, ZombieRagdoll body)
    {
        target = owner; rig = bones; ragdoll = body;
        // toughness in damage points (pistol 1, shotgun pellet ~0.9, sniper 5): one hit of anything takes a limb off.
        // Raise these (e.g. 3.5 for a forearm, 5 for a thigh) to make limbs take several hits.
        const float T = 0.01f;
        Add(rig.shA, T, false, 1); Add(rig.elA, T, false, 1);
        Add(rig.shB, T, false, -1); Add(rig.elB, T, false, -1);
        Add(rig.hipA, T, true, 1); Add(rig.kneeA, T, true, 1);
        Add(rig.hipB, T, true, -1); Add(rig.kneeB, T, true, -1);
        target.LimbHit += OnLimbHit;
        target.ShotAt += OnShot;
        lastPos = transform.position;
    }

    void Add(Transform bone, float hp, bool leg, int side) => limbs[bone] = new Limb { bone = bone, hp = hp, leg = leg, side = side };

    void OnDestroy() { if (target) { target.LimbHit -= OnLimbHit; target.ShotAt -= OnShot; } }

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

    void OnShot(TargetHitbox box, Vector3 point, Vector3 dir)
    {
        if (limbs.TryGetValue(box.transform, out var l) && l.off) return;
        if (!ZombieBuilder.SurfacePoint(rig, box.transform, point, dir, out var at, out var n)) return;
        MeshRenderer h;
        if (holes.Count < MaxHoles) holes.Add(h = Blood.Make("BulletHole", Blood.Hole, ZombieSkins.BitsMaterial));
        else
        {
            h = holes[nextHole = (nextHole + 1) % MaxHoles];
            if (!h) holes[nextHole] = h = Blood.Make("BulletHole", Blood.Hole, ZombieSkins.BitsMaterial); // went with a limb
        }
        h.transform.SetParent(box.transform, false);
        h.transform.localPosition = at;
        h.transform.localRotation = Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        h.transform.localScale = Vector3.one * Random.Range(0.012f, 0.018f);
        h.enabled = holesShown;
    }

    /// <summary>Hides the bullet holes when nobody is close enough to see them.</summary>
    public void ShowDetail(bool on)
    {
        if (on == holesShown) return;
        holesShown = on;
        foreach (var h in holes) if (h) h.enabled = on;
    }

    static readonly Vector3 Gone = Vector3.one * 1e-4f; // collapses a bone's skinned verts onto its joint

    void Sever(Limb l, Vector3 dir)
    {
        // everything below the cut goes with it
        foreach (var o in limbs.Values) if (o.bone.IsChildOf(l.bone)) o.off = true;
        if (limbOffSfx == null) limbOffSfx = Sfx.LimbOff();
        Sfx.PlayAt(limbOffSfx.Next(), l.bone.position, 1f, 2f);

        // --- the flying piece: a physics copy of the segment and its children
        var src = l.bone;
        var gib = Instantiate(src.gameObject, src.position, src.rotation);
        gib.name = "Gib";
        gib.transform.localScale = src.lossyScale;
        var rootJoint = gib.GetComponent<CharacterJoint>();
        if (rootJoint) DestroyImmediate(rootJoint); // it was tied to the body; inner joints (elbow, knee) stay
        if (!gib.GetComponent<Rigidbody>()) gib.AddComponent<Rigidbody>().mass = l.leg ? 6f : 2f;
        foreach (var hb in gib.GetComponentsInChildren<TargetHitbox>()) Destroy(hb);
        foreach (var bs in gib.GetComponentsInChildren<BloodSpurt>()) Destroy(bs);
        var cc = ZombieBody.PlayerCollider();
        foreach (var c in gib.GetComponentsInChildren<Collider>())
        {
            c.enabled = c.transform.lossyScale.x > 0.01f; // parts shot off earlier stay gone
            foreach (var own in rig.hitboxes) Physics.IgnoreCollision(c, own);
            if (cc) Physics.IgnoreCollision(c, cc);
        }
        SkinGib(src, gib.transform);
        var srcRb = src.GetComponent<Rigidbody>();
        Vector3 baseVel = srcRb && !srcRb.isKinematic ? ZombieRagdoll.Velocity(srcRb) : vel;
        Vector3 flat = dir; flat.y = 0f; flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.zero;
        foreach (var rb in gib.GetComponentsInChildren<Rigidbody>())
        {
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            ZombieRagdoll.SetVelocity(rb, baseVel + flat * Random.Range(2.5f, 4.5f) + Vector3.up * Random.Range(1.5f, 3f));
            rb.angularVelocity = Random.insideUnitSphere * 12f;
        }
        gib.AddComponent<Gib>();

        // --- hide the real segment (shrink its bone to nothing), leave a stump
        foreach (var c in src.GetComponentsInChildren<Collider>()) { c.enabled = false; ragdoll.Severed.Add(c); }
        src.localScale = Gone;
        bool upper = src == rig.shA || src == rig.shB, thigh = src == rig.hipA || src == rig.hipB;
        float rad = thigh ? 0.072f : l.leg ? 0.052f : upper ? 0.05f : 0.038f;
        // the shoulder's stump faces out to the side, the others along what's left of the limb
        var facing = upper ? Quaternion.Euler(0f, 0f, l.side * 68f) : Quaternion.identity;
        l.stump = Cap(src.parent, src.localPosition + facing * Vector3.down * (upper ? 0.02f : 0f), facing, rad);
        l.stump.AddComponent<BloodSpurt>().Init(l.stump.transform, 2.2f);
        var end = Cap(gib.transform, Vector3.zero, Quaternion.Euler(180f, 0f, 0f), rad);
        end.AddComponent<BloodSpurt>().Init(end.transform, 0.8f);
        BloodBurst(src.position, flat, l.leg ? 26 : 18);

        if (l.leg) target.LoseLeg();
        else target.LoseArm(l.side);
    }

    static int capKind;
    static GameObject Cap(Transform parent, Vector3 at, Quaternion facing, float radius)
    {
        var r = Blood.Make("Stump", ZombieBuilder.Stump(capKind++), null);
        r.sharedMaterials = ZombieBuilder.StumpMaterials;
        r.transform.SetParent(parent, false);
        r.transform.localPosition = at;
        r.transform.localRotation = facing;
        r.transform.localScale = Vector3.one * radius;
        return r.gameObject;
    }

    static void BloodBurst(Vector3 at, Vector3 dir, int n)
    {
        for (int i = 0; i < n; i++)
            BloodDrop.Spawn(at, Random.Range(0.012f, 0.034f), dir * Random.Range(1f, 5f) + Random.insideUnitSphere * 2f + Vector3.up * Random.Range(0.3f, 2f));
    }

    /// <summary>The body is one skinned mesh: give the gib its own copy whose bones are the gib's (copied)
    /// transforms for the severed part, and a collapsed point for everything else.</summary>
    void SkinGib(Transform src, Transform gib)
    {
        var map = new Dictionary<Transform, Transform>();
        Map(src, gib, map);
        var hidden = new GameObject("Collapsed").transform;
        hidden.SetParent(gib, false);
        hidden.localScale = Gone;
        var bones = rig.skin.bones;
        var gb = new Transform[bones.Length];
        for (int i = 0; i < bones.Length; i++) gb[i] = bones[i] && map.TryGetValue(bones[i], out var g) ? g : hidden;
        var smr = gib.gameObject.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = rig.skin.sharedMesh;
        smr.sharedMaterials = rig.skin.sharedMaterials;
        smr.bones = gb;
        smr.rootBone = gib;
        smr.quality = SkinQuality.Bone2;
        smr.localBounds = new Bounds(Vector3.down * 0.4f, Vector3.one * 2f);
    }

    static void Map(Transform a, Transform b, Dictionary<Transform, Transform> map)
    {
        map[a] = b;
        int n = Mathf.Min(a.childCount, b.childCount);
        for (int i = 0; i < n; i++) Map(a.GetChild(i), b.GetChild(i), map);
    }

    /// <summary>Respawned or reused from the pool: grow everything back.</summary>
    public void Regrow()
    {
        foreach (var l in limbs.Values)
        {
            l.dmg = 0f;
            if (!l.off) continue;
            l.off = false;
            if (l.stump) { Destroy(l.stump); l.stump = null; }
            l.bone.localScale = Vector3.one;
            foreach (var c in l.bone.GetComponentsInChildren<Collider>()) c.enabled = true;
        }
        ragdoll.Severed.Clear();
        foreach (var h in holes) if (h) Destroy(h.gameObject);
        holes.Clear();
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

/// <summary>Pumps blood out of a stump for a few seconds, weakening as it goes.</summary>
public class BloodSpurt : MonoBehaviour
{
    Transform src;
    float duration, t, acc;

    /// <param name="stump">Blood leaves along the way it points (its -y).</param>
    public void Init(Transform stump, float seconds) { src = stump; duration = seconds; }

    void Update()
    {
        if (!src) { Destroy(this); return; }
        float dt = Time.deltaTime;
        t += dt;
        if (t > duration) { Destroy(this); return; }
        float k = 1f - t / duration;
        float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 13f), 2f); // a failing heartbeat
        acc += dt * 60f * k * (0.15f + pulse);
        while (acc >= 1f)
        {
            acc -= 1f;
            BloodDrop.Spawn(src.position, Random.Range(0.01f, 0.026f),
                            -src.up * Random.Range(1f, 2.8f) * (0.35f + 0.65f * k * pulse) + Random.insideUnitSphere * 0.45f);
        }
    }
}
