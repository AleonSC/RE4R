using System.Collections.Generic;
using UnityEngine;
#if UNITY_6000_0_OR_NEWER
using PhysMat = UnityEngine.PhysicsMaterial;
using PhysCombine = UnityEngine.PhysicsMaterialCombine;
#else
using PhysMat = UnityEngine.PhysicMaterial;
using PhysCombine = UnityEngine.PhysicMaterialCombine;
#endif

/// <summary>
/// Physics body for the procedural zombie. The rigidbodies and joints are built at spawn, in the rest pose,
/// so the joint limits are measured from a neutral stance; they stay kinematic (driven by ZombieBody's
/// animation, still acting as hitboxes) until Activate() lets physics take over.
/// It is not just limp: muscles keep pulling the limbs toward a pose. Alive, it flails through the air and braces;
/// killed, the strength drains out of it, so it buckles and crumples instead of toppling like a plank.
/// </summary>
public class ZombieRagdoll
{
    class Part
    {
        public Transform bone; public Rigidbody rb; public Vector3 localPos;
        public Part parent; public Quaternion mid, hold; // parent body to this bone's parent; pose at the moment it went limp
        public Vector3 flail;                             // pose it fights toward in the air (degrees), alive
        public float strength;                            // how much of the muscle this joint has
    }

    /// <summary>How the body leaves the animation.</summary>
    public struct Launch
    {
        /// <summary>Speed of the whole body, and the extra speed at head height that tips it over (none at the feet).</summary>
        public Vector3 velocity, topple;
        /// <summary>The blow itself (N s), on this part, at this point (or its centre).</summary>
        public Vector3 impulse;
        public Rigidbody part;
        public Vector3? at;
        /// <summary>Alive: keeps flailing. Dead: seconds until the last strength is gone.</summary>
        public bool alive;
        public float limp;
    }

    readonly List<Part> parts = new List<Part>();
    readonly List<Collider> cols = new List<Collider>();
    readonly ZombieMuscles muscles;
    const int FirstLeg = 7, ForearmA = 4, ShinA = 8; // order the parts are added in
    public bool Active { get; private set; }
    /// <summary>Colliders of limbs that were shot off (ZombieGore): they stay off.</summary>
    public readonly HashSet<Collider> Severed = new HashSet<Collider>();
    Collider ignored;
    public Rigidbody Hips, Chest, Head;
    static PhysMat flesh, boots;

    bool alive, touched;
    float limp, since, twitchAt, seed;
    float foldA, foldB; // how much each leg gives way, 0 to 1

    public ZombieRagdoll(ZombieRig rig, ZombieBody body)
    {
        if (!flesh)
            flesh = new PhysMat("Flesh") { dynamicFriction = 0.65f, staticFriction = 0.75f, bounciness = 0f, bounceCombine = PhysCombine.Minimum };
        if (!boots) // legs slide out from under it; if the heels gripped, it would end up propped on them with its hips in the air
            boots = new PhysMat("Boots") { dynamicFriction = 0.25f, staticFriction = 0.3f, frictionCombine = PhysCombine.Minimum, bounciness = 0f, bounceCombine = PhysCombine.Minimum };
        foreach (var c in rig.hitboxes)
        {
            cols.Add(c);
            c.sharedMaterial = c.transform == rig.hipA || c.transform == rig.hipB || c.transform == rig.kneeA || c.transform == rig.kneeB ? boots : flesh;
        }

        // Twist axis X (the bone's right): positive twist = limb swings forward, negative = back
        // (CharacterJoint twist runs opposite to Euler X). Masses add up to ~65 kg.
        var hips = Add(rig.hips, null, 12f, 0f, Vector3.zero);
        var chest = Add(rig.spine, hips, 18f, 1f, new Vector3(14f, 0f, 0f), -10f, 45f, 20f, 25f);
        var head = Add(rig.head, chest, 5f, 0.8f, new Vector3(18f, 0f, 0f), -40f, 45f, 30f, 30f);
        Hips = hips.rb; Chest = chest.rb; Head = head.rb;
        foreach (var (sh, el, s) in new[] { (rig.shA, rig.elA, 1f), (rig.shB, rig.elB, -1f) })
        {
            var upper = Add(sh, chest, 2.5f, 0.45f, new Vector3(-85f, 0f, s * 35f), -60f, 160f, 80f, 35f);
            Add(el, upper, 1.8f, 0.4f, new Vector3(-55f, 0f, 0f), 0f, 135f, 8f, 25f);             // elbow folds forward only
        }
        foreach (var (hp, kn, s) in new[] { (rig.hipA, rig.kneeA, 1f), (rig.hipB, rig.kneeB, -1f) })
        {
            var thigh = Add(hp, hips, 7f, 0.55f, new Vector3(-40f, 0f, s * 8f), -10f, 100f, 35f, 15f);
            Add(kn, thigh, 4f, 0.45f, new Vector3(50f, 0f, 0f), -130f, 0f, 5f, 5f);               // knee folds backward only
        }
        foreach (var rb in new[] { Hips, Chest, Head }) rb.gameObject.AddComponent<ZombieImpact>().body = body;
        muscles = body.gameObject.AddComponent<ZombieMuscles>();
        muscles.ragdoll = this;
        muscles.enabled = false;

        // The body's own parts never collide with each other (overlapping capsules would explode).
        for (int i = 0; i < cols.Count; i++)
            for (int j = i + 1; j < cols.Count; j++)
                Physics.IgnoreCollision(cols[i], cols[j]);
    }

    Part Add(Transform bone, Part parent, float mass, float strength, Vector3 flail, float lowTwist = 0f, float highTwist = 0f, float swing1 = 0f, float swing2 = 0f)
    {
        var rb = bone.gameObject.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.isKinematic = true;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        // more solver passes than the default: joints hold together on hard hits instead of stretching and jittering
        rb.solverIterations = 12;
        rb.solverVelocityIterations = 4;
        rb.maxDepenetrationVelocity = 3f;  // eased out of the ground, not fired out of it
        rb.maxAngularVelocity = 20f;
        rb.sleepThreshold = 0.03f;         // a pile of bodies goes to sleep sooner
#if UNITY_6000_0_OR_NEWER
        rb.angularDamping = 0.35f; rb.linearDamping = 0.05f;
#else
        rb.angularDrag = 0.35f; rb.drag = 0.05f;
#endif
        if (parent != null)
        {
            var j = bone.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent.rb;
            j.axis = Vector3.right;
            j.swingAxis = Vector3.forward;
            j.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            j.highTwistLimit = new SoftJointLimit { limit = highTwist };
            j.swing1Limit = new SoftJointLimit { limit = swing1 };
            j.swing2Limit = new SoftJointLimit { limit = swing2 };
            j.enableProjection = true; // keeps limbs from stretching apart on hard hits
            j.enablePreprocessing = false;
        }
        var p = new Part { bone = bone, rb = rb, localPos = bone.localPosition, parent = parent, strength = strength, flail = flail };
        parts.Add(p);
        return p;
    }

    /// <summary>The body a hit on this bone pushes.</summary>
    public Rigidbody BodyOf(Transform bone)
    {
        foreach (var p in parts) if (p.bone == bone) return p.rb;
        return null;
    }

    /// <summary>Hand the body to physics, carrying its current motion plus the blow that did it.</summary>
    public void Activate(in Launch l, Collider ignore)
    {
        bool was = Active; // killed, or kicked again, while still in the air or on the ground: it carries on from there
        Active = true;
        ignored = ignore;
        alive = l.alive; limp = Mathf.Max(0.05f, l.limp); since = 0f; touched = false; seed = Random.value * 100f;
        twitchAt = !alive && Random.value < 0.4f ? Random.Range(1.4f, 3.2f) : -1f; // some of them aren't quite still yet
        // (dying switches the hitboxes off, so this has to happen every time or the body drops through the floor)
        foreach (var c in cols) { c.enabled = !Severed.Contains(c); if (ignore) Physics.IgnoreCollision(c, ignore); }

        // one knee goes before the other, so no two fall alike
        foldA = Random.Range(0.35f, 1f); foldB = Random.Range(0.35f, 1f);

        // topple: turns the whole body about its feet, so the top goes first
        float feet = Hips.position.y - 0.95f;
        Vector3 spin = Vector3.Cross(Vector3.up, l.topple) / 1.7f;
        foreach (var p in parts)
        {
            p.hold = p.bone.localRotation;
            if (p.parent != null) p.mid = Quaternion.Inverse(p.parent.bone.rotation) * p.bone.parent.rotation;
            Vector3 push = l.velocity + l.topple * (Mathf.Clamp(p.rb.worldCenterOfMass.y - feet, 0f, 2f) / 1.7f);
            if (was) SetVelocity(p.rb, Velocity(p.rb) + (alive ? push - l.velocity * 0.4f : push * 0.35f));
            else
            {
                p.rb.isKinematic = false;
                p.rb.interpolation = RigidbodyInterpolation.Interpolate;
                SetVelocity(p.rb, push);
                p.rb.angularVelocity = spin;
            }
            p.rb.WakeUp();
        }
        if (l.part && l.impulse != Vector3.zero)
        {
            if (l.at.HasValue) l.part.AddForceAtPosition(l.impulse, l.at.Value, ForceMode.Impulse);
            else l.part.AddForce(l.impulse, ForceMode.Impulse);
        }
        muscles.enabled = true;
    }

    /// <summary>It gave some of its speed to something it ran into: this much of it is left.</summary>
    public void Slow(float left)
    {
        foreach (var p in parts) SetVelocity(p.rb, Velocity(p.rb) * left);
    }

    /// <summary>Something was hit: stops the flailing.</summary>
    public void Touched() => touched = true;

    /// <summary>One physics step of the muscles.</summary>
    public void Step(float dt)
    {
        since += dt;
        float t = Time.time * 9f + seed;
        // alive: thrashes in the air, then slides to a stop, mostly limp from the impact. Dead: the strength runs out.
        float s = alive ? (touched ? 0.1f : 0.5f * Mathf.Clamp01(since / 0.12f)) : 0.55f * Mathf.Clamp01(1f - since / limp);
        bool twitch = twitchAt > 0f && since > twitchAt && since < twitchAt + 0.5f;
        if (s > 0.01f)
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (p.parent == null) continue;
                float k = s * p.strength;
                if (!alive && i >= FirstLeg) k *= Mathf.Clamp01(1f - since / 0.2f); // the legs go first: a nudge at the knees, then its own weight does it
                if (k < 0.01f) continue;
                Quaternion local = p.hold;
                if (!alive && i >= FirstLeg) local *= Quaternion.Euler(p.flail.x * 1.7f * (i < FirstLeg + 2 ? foldA : foldB), 0f, 0f); // the knees give way
                if (alive && !touched)
                {
                    float w = Mathf.Sin(t + i * 2.1f);
                    local = Quaternion.Euler(p.flail.x * (1f + 0.45f * w), 0f, p.flail.z * (1f + 0.4f * Mathf.Cos(t * 0.8f + i)));
                }
                Quaternion q = p.parent.rb.rotation * p.mid * local * Quaternion.Inverse(p.rb.rotation);
                Vector3 err = new Vector3(q.x, q.y, q.z) * (q.w < 0f ? -2f : 2f); // radians, near enough
                if (alive && touched) err = Vector3.zero; // winded: only slack, damped joints
                Vector3 acc = err * (260f * k) - (p.rb.angularVelocity - p.parent.rb.angularVelocity) * (26f * k);
                p.rb.AddTorque(Vector3.ClampMagnitude(acc, 220f), ForceMode.Acceleration);
            }
        else if (twitch)
        {   // nerves firing: a hand and a foot jerk
            float kick = Mathf.Sin(since * 38f) * 55f;
            parts[ForearmA].rb.AddTorque(parts[ForearmA].bone.right * kick, ForceMode.Acceleration);
            parts[ShinA].rb.AddTorque(parts[ShinA].bone.right * -kick, ForceMode.Acceleration);
        }
        if (!alive && since > Mathf.Max(limp, twitchAt + 0.5f)) muscles.enabled = false; // nothing left to do
    }

    /// <summary>Back to animation (got up, respawned): bones snap back into place.</summary>
    public void Deactivate()
    {
        if (!Active) return;
        Active = false;
        muscles.enabled = false;
        if (ignored) foreach (var c in cols) Physics.IgnoreCollision(c, ignored, false);
        foreach (var p in parts)
        {
            p.rb.interpolation = RigidbodyInterpolation.None;
            p.rb.isKinematic = true;
            p.bone.localPosition = p.localPos;
        }
    }

    public static Vector3 Velocity(Rigidbody rb)
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }

    public static void SetVelocity(Rigidbody rb, Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }
}

/// <summary>Runs a ragdoll's muscles in step with physics. Off unless the body is a ragdoll.</summary>
public class ZombieMuscles : MonoBehaviour
{
    public ZombieRagdoll ragdoll;
    void FixedUpdate() => ragdoll.Step(Time.fixedDeltaTime);
}

/// <summary>Tells the zombie when its head, chest or hips hit something.</summary>
public class ZombieImpact : MonoBehaviour
{
    public ZombieBody body;
    void OnCollisionEnter(Collision c) => body.OnBodyHit(c);
}
