using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Physics ragdoll for the procedural zombie. The bodies and joints are built at spawn, in the rest pose,
/// so the joint limits are measured from a neutral stance; they stay kinematic (driven by ZombieBody's
/// animation, still acting as hitboxes) until Activate() lets physics take over on death.
/// </summary>
public class ZombieRagdoll
{
    struct Part { public Transform bone; public Rigidbody rb; public Vector3 localPos; }

    readonly List<Part> parts = new List<Part>();
    readonly List<Collider> cols = new List<Collider>();
    public bool Active { get; private set; }
    /// <summary>Colliders of limbs that were shot off (ZombieGore): they stay off.</summary>
    public readonly HashSet<Collider> Severed = new HashSet<Collider>();
    Collider ignored;
    public Rigidbody Hips, Chest, Head;

    public ZombieRagdoll(ZombieRig rig)
    {
        foreach (var c in rig.hitboxes) cols.Add(c);

        // Twist axis X (the bone's right): positive twist = limb swings forward, negative = back
        // (CharacterJoint twist runs opposite to Euler X). Masses add up to ~65 kg.
        Hips = Add(rig.hips, null, 12f);
        Chest = Add(rig.spine, Hips, 18f, -25f, 35f, 15f, 20f);
        Head = Add(rig.head, Chest, 5f, -40f, 45f, 30f, 30f);
        foreach (var (sh, el) in new[] { (rig.shA, rig.elA), (rig.shB, rig.elB) })
        {
            var upper = Add(sh, Chest, 2.5f, -60f, 160f, 80f, 35f);
            Add(el, upper, 1.8f, 0f, 135f, 8f, 25f);             // elbow folds forward only
        }
        foreach (var (hp, kn) in new[] { (rig.hipA, rig.kneeA), (rig.hipB, rig.kneeB) })
        {
            var thigh = Add(hp, Hips, 7f, -25f, 95f, 35f, 15f);
            Add(kn, thigh, 4f, -125f, 0f, 5f, 5f);               // knee folds backward only
        }

        // The body's own parts never collide with each other (overlapping capsules would explode).
        for (int i = 0; i < cols.Count; i++)
            for (int j = i + 1; j < cols.Count; j++)
                Physics.IgnoreCollision(cols[i], cols[j]);
    }

    Rigidbody Add(Transform bone, Rigidbody parent, float mass, float lowTwist = 0f, float highTwist = 0f, float swing1 = 0f, float swing2 = 0f)
    {
        var rb = bone.gameObject.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.isKinematic = true;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
#if UNITY_6000_0_OR_NEWER
        rb.angularDamping = 0.6f; rb.linearDamping = 0.05f;
#else
        rb.angularDrag = 0.6f; rb.drag = 0.05f;
#endif
        if (parent)
        {
            var j = bone.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent;
            j.axis = Vector3.right;
            j.swingAxis = Vector3.forward;
            j.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            j.highTwistLimit = new SoftJointLimit { limit = highTwist };
            j.swing1Limit = new SoftJointLimit { limit = swing1 };
            j.swing2Limit = new SoftJointLimit { limit = swing2 };
            j.enableProjection = true; // keeps limbs from stretching apart on hard hits
            j.enablePreprocessing = false;
        }
        parts.Add(new Part { bone = bone, rb = rb, localPos = bone.localPosition });
        return rb;
    }

    /// <summary>Hand the body to physics, carrying its current motion plus a hit impulse.</summary>
    public void Activate(Vector3 velocity, Vector3 impulse, Rigidbody hitPart, Collider ignore)
    {
        if (Active) return;
        Active = true;
        ignored = ignore;
        foreach (var c in cols) { c.enabled = !Severed.Contains(c); if (ignore) Physics.IgnoreCollision(c, ignore); }
        foreach (var p in parts)
        {
            p.rb.isKinematic = false;
            p.rb.interpolation = RigidbodyInterpolation.Interpolate;
#if UNITY_6000_0_OR_NEWER
            p.rb.linearVelocity = velocity;
#else
            p.rb.velocity = velocity;
#endif
            p.rb.WakeUp();
        }
        if (hitPart && impulse != Vector3.zero) hitPart.AddForce(impulse, ForceMode.Impulse);
    }

    /// <summary>Back to animation (respawn): bones snap back into place.</summary>
    public void Deactivate()
    {
        if (!Active) return;
        Active = false;
        if (ignored) foreach (var c in cols) Physics.IgnoreCollision(c, ignored, false);
        foreach (var p in parts)
        {
            p.rb.interpolation = RigidbodyInterpolation.None;
            p.rb.isKinematic = true;
            p.bone.localPosition = p.localPos;
        }
    }
}
