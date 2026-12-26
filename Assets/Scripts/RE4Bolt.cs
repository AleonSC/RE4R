using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A bolt fired by the bolt thrower (<see cref="RE4Gun.Kind.BoltThrower"/>).
///
/// Flight: a fast, slightly dropping projectile (raycast each frame, no rigidbody). It pierces up to
/// <see cref="PierceTargets"/> enemies, then sticks in the last one or in the first wall it reaches.
/// Plain bolts that stick in the world (or a body) can be walked over to pick them back up.
///
/// Mine bolts stick to whatever they hit, arm after a moment and blink. A living enemy that comes within
/// <see cref="TriggerRadius"/> sets one off: a short fast beep, then a blast that knocks down everything
/// close, staggers everything further out, throws corpses around and hurts you if you're standing in it.
/// </summary>
public class RE4Bolt : MonoBehaviour
{
    public const float Speed = 60f, Gravity = 3f, FlightLife = 3f, StuckLife = 60f;
    public const int PierceTargets = 2;
    public const float BodyDamage = 4f, HeadDamage = 12f;
    public const float PickupRadius = 1.4f;
    public const float ArmTime = 0.6f, TriggerRadius = 2.6f, FuseTime = 0.3f;
    public const float BlastRadius = 4.5f, KnockdownRadius = 3f, BlastMaxDamage = 8f, BlastMinDamage = 3f;
    public const int SelfBlastDamage = 25;
    const int MaxStuckBolts = 40, MaxMines = 6;
    const int IgnoreRaycastMask = ~(1 << 2);

    static readonly RaycastHit[] hits = new RaycastHit[32];
    static readonly System.Comparison<RaycastHit> ByDistance = (a, b) => a.distance.CompareTo(b.distance);
    static readonly IComparer<RaycastHit> HitDistance = Comparer<RaycastHit>.Create(ByDistance);
    static readonly Queue<RE4Bolt> stuckBolts = new Queue<RE4Bolt>();
    static readonly List<RE4Bolt> mines = new List<RE4Bolt>();
    static Material shaftMat, tipMat, fletchMat, mineMat, lightOffMat, lightOnMat;
    static Sfx.Bank thudSfx, fleshSfx;
    static AudioClip beepSfx, beepFastSfx;
    static Sfx.Bank pickupSfx;

    RE4Gun gun;
    Transform player;
    bool isMine, stuck;
    Vector3 pos, vel, visualOffset;
    float born, stuckAt, armedAt = -1f, fuseAt = -1f, nextCheck, nextBlink;
    readonly HashSet<RE4Target> pierced = new HashSet<RE4Target>();

    // Stuck: follow what we hit without parenting (parents are scaled, which would skew the bolt).
    Transform anchor;
    Vector3 anchorLocalPos;
    Quaternion anchorLocalRot;
    bool anchorWasActive;
    RE4Target host; // the enemy we're stuck in, if any: can't pull a bolt out of a living one

    Renderer blinkLight;

    // ------------------------------------------------------------------ spawn

    /// <summary>Fire a bolt along dir from the camera. visualStart is the weapon's rail, so the shaft
    /// appears to leave the weapon and converges onto the true (camera) path over the first few metres.</summary>
    public static RE4Bolt Launch(RE4Gun gun, Vector3 origin, Vector3 dir, Vector3 visualStart, bool mine)
    {
        EnsureAssets();
        var go = new GameObject(mine ? "MineBolt" : "Bolt");
        go.layer = 2;
        var b = go.AddComponent<RE4Bolt>();
        b.gun = gun;
        var pl = gun ? gun.GetComponentInParent<RE4Player>() : null;
        b.player = pl ? pl.transform : null;
        b.isMine = mine;
        b.pos = origin;
        b.vel = dir.normalized * Speed;
        b.visualOffset = visualStart - origin;
        b.born = Time.time;
        BuildMesh(go.transform, mine, out b.blinkLight);
        go.transform.SetPositionAndRotation(visualStart, Quaternion.LookRotation(dir));
        return b;
    }

    static void EnsureAssets()
    {
        if (shaftMat) return;
        shaftMat = Prims.Lit(new Color(0.16f, 0.16f, 0.17f));
        tipMat = Prims.Lit(new Color(0.55f, 0.55f, 0.58f));
        fletchMat = Prims.Lit(new Color(0.55f, 0.12f, 0.08f));
        mineMat = Prims.Lit(new Color(0.22f, 0.25f, 0.18f));
        lightOffMat = Prims.Unlit(new Color(0.25f, 0.03f, 0.03f));
        lightOnMat = Prims.Unlit(new Color(1f, 0.15f, 0.1f));
        thudSfx = Sfx.BoltThud();
        fleshSfx = Sfx.BulletFlesh();
        beepSfx = Sfx.MineBeep(false);
        beepFastSfx = Sfx.MineBeep(true);
        pickupSfx = Sfx.PickupSound(Sfx.Pickup.OneBolt);
    }

    /// <summary>The bolt model (also used for the one sitting on the weapon's rail). Points along +Z, tip at z = 0.</summary>
    public static Transform BuildMesh(Transform parent, bool mine, out Renderer blink)
    {
        EnsureAssets();
        blink = null;
        var root = RE4Models.Whole(mine ? "BoltMine" : "Bolt", "BoltMesh", parent);
        if (root)
        {
            if (mine) blink = root.Find("Light").GetComponent<Renderer>();
            if (blink) blink.sharedMaterial = lightOffMat;
            return root;
        }
        root = new GameObject("BoltMesh").transform;
        root.SetParent(parent, false);
        var cyl = Quaternion.Euler(90f, 0f, 0f);
        var parts = new List<GameObject>
        {
            Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0f, -0.2f), new Vector3(0.012f, 0.19f, 0.012f), shaftMat, false, cyl),
            Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0.008f, -0.36f), new Vector3(0.002f, 0.014f, 0.05f), fletchMat, false),
            Prims.Make(PrimitiveType.Cube, root, new Vector3(0.007f, -0.004f, -0.36f), new Vector3(0.014f, 0.002f, 0.05f), fletchMat, false, Quaternion.Euler(0f, 0f, -30f)),
            Prims.Make(PrimitiveType.Cube, root, new Vector3(-0.007f, -0.004f, -0.36f), new Vector3(0.014f, 0.002f, 0.05f), fletchMat, false, Quaternion.Euler(0f, 0f, 30f)),
        };
        if (mine)
        {
            parts.Add(Prims.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0f, -0.03f), new Vector3(0.04f, 0.028f, 0.04f), mineMat, false, cyl));
            parts.Add(Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.006f), new Vector3(0.012f, 0.012f, 0.012f), tipMat, false, Quaternion.Euler(0f, 0f, 45f)));
            var l = Prims.Make(PrimitiveType.Sphere, root, new Vector3(0f, 0.021f, -0.03f), Vector3.one * 0.01f, lightOffMat, false);
            parts.Add(l);
            blink = l.GetComponent<Renderer>();
        }
        else
        {
            parts.Add(Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.015f), new Vector3(0.016f, 0.016f, 0.03f), tipMat, false, Quaternion.Euler(0f, 0f, 45f)));
        }
        foreach (var p in parts)
        {
            var r = p.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return root;
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        float dt = Time.deltaTime;
        if (!stuck) { Fly(dt); return; }

        if (anchor)
        {
            bool active = anchor.gameObject.activeInHierarchy;
            if (!active && anchorWasActive) { Destroy(gameObject); return; } // pooled body / despawned piece
            anchorWasActive = active;
            transform.SetPositionAndRotation(anchor.TransformPoint(anchorLocalPos), anchor.rotation * anchorLocalRot);
        }
        else if (anchor is object) { Destroy(gameObject); return; } // anchor destroyed

        if (isMine) UpdateMine();
        else
        {
            if (player && gun && (!host || !host.IsAlive) && InPickupReach() && gun.AddBolts(1))
            {
                Sfx.Play2D(pickupSfx.Next());
                Destroy(gameObject);
                return;
            }
            if (Time.time > stuckAt + StuckLife) Destroy(gameObject);
        }
    }

    /// <summary>Within reach of the player's body (any height from feet to head).</summary>
    bool InPickupReach()
    {
        Vector3 b = transform.position, p = player.position;
        p.y = Mathf.Clamp(b.y, p.y, p.y + 1.9f);
        return (b - p).sqrMagnitude < PickupRadius * PickupRadius;
    }

    void Fly(float dt)
    {
        if (Time.time > born + FlightLife) { Destroy(gameObject); return; }

        Vector3 step = vel * dt + 0.5f * Gravity * dt * dt * Vector3.down;
        float len = step.magnitude;
        Vector3 dir = step / Mathf.Max(len, 1e-5f);
        int n = Physics.RaycastNonAlloc(pos, dir, hits, len, IgnoreRaycastMask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, 0, n, HitDistance);
        for (int i = 0; i < n; i++)
        {
            var hit = hits[i];
            hit.collider.TryGetComponent<TargetHitbox>(out var box);
            if (box && box.owner)
            {
                var tgt = box.owner;
                if (!tgt.IsAlive)
                {
                    tgt.HitLimb(box, BodyDamage, dir, hit.point);
                    if (hit.rigidbody && !hit.rigidbody.isKinematic)
                        hit.rigidbody.AddForceAtPosition(dir * 12f, hit.point, ForceMode.Impulse);
                    if (isMine) { StickTo(hit, dir); return; }
                    continue;
                }
                if (!pierced.Add(tgt)) continue; // already went through this one (head + body)
                if (!isMine) HitEnemy(box, hit, dir);
                if (isMine || pierced.Count >= PierceTargets) { StickTo(hit, dir); return; }
            }
            else
            {
                if (hit.rigidbody && !hit.rigidbody.isKinematic)
                    hit.rigidbody.AddForceAtPosition(dir * 6f, hit.point, ForceMode.Impulse);
                Sfx.PlayAt(thudSfx.Next(), hit.point);
                StickTo(hit, dir);
                return;
            }
        }

        pos += step;
        vel += Vector3.down * (Gravity * dt);
        visualOffset = Vector3.MoveTowards(visualOffset, Vector3.zero, Speed * 0.08f * dt);
        transform.SetPositionAndRotation(pos + visualOffset, Quaternion.LookRotation(vel));
    }

    void HitEnemy(TargetHitbox box, RaycastHit hit, Vector3 dir)
    {
        var tgt = box.owner;
        float dmg = box.isHead ? HeadDamage : BodyDamage;
        tgt.HitLimb(box, dmg, dir, hit.point);
        Vector3 flat = dir; flat.y = 0f;
        tgt.TakeHit(Mathf.RoundToInt(dmg), box.isHead, flat, RE4Target.HitType.Bullet, box.isLeg && !box.isHead);
        if (!box.isHead) tgt.HeavyStagger(flat); // a heavy bolt rocks them back even mid-windup: wide open
        Sfx.PlayAt(fleshSfx.Next(), hit.point);
    }

    void StickTo(RaycastHit hit, Vector3 dir)
    {
        stuck = true;
        stuckAt = Time.time;
        // Bury the tip a few cm in (mines sit on the surface).
        Vector3 p = hit.point + dir * (isMine ? 0.01f : 0.05f);
        Quaternion rot = Quaternion.LookRotation(dir);
        transform.SetPositionAndRotation(p, rot);
        anchor = hit.collider.transform;
        anchorWasActive = true;
        host = hit.collider.TryGetComponent<TargetHitbox>(out var box) ? box.owner : null;
        anchorLocalPos = anchor.InverseTransformPoint(p);
        anchorLocalRot = Quaternion.Inverse(anchor.rotation) * rot;

        if (isMine)
        {
            armedAt = Time.time + ArmTime;
            Sfx.PlayAt(beepSfx, p, 0.7f);
            mines.Add(this);
            while (mines.Count > MaxMines) { var old = mines[0]; mines.RemoveAt(0); if (old) old.Explode(); }
        }
        else
        {
            stuckBolts.Enqueue(this);
            while (stuckBolts.Count > MaxStuckBolts) { var old = stuckBolts.Dequeue(); if (old) Destroy(old.gameObject); }
        }
    }

    // ------------------------------------------------------------------ mine

    void UpdateMine()
    {
        if (Time.time < armedAt) return;

        if (fuseAt < 0f)
        {
            if (Time.time >= nextBlink)
            {
                nextBlink = Time.time + 1f;
                SetBlink(true);
            }
            else if (Time.time > nextBlink - 0.85f) SetBlink(false);

            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.1f;
                float r2 = TriggerRadius * TriggerRadius;
                foreach (var t in RE4Target.All)
                    if (t && t.IsAlive && (t.transform.position + Vector3.up * 0.9f - transform.position).sqrMagnitude < r2)
                    {
                        fuseAt = Time.time + FuseTime;
                        Sfx.PlayAt(beepFastSfx, transform.position);
                        break;
                    }
            }
        }
        else
        {
            SetBlink(Mathf.Repeat(Time.time, 0.08f) < 0.04f);
            if (Time.time >= fuseAt) Explode();
        }
    }

    void SetBlink(bool on)
    {
        if (blinkLight) blinkLight.sharedMaterial = on ? lightOnMat : lightOffMat;
    }

    public static readonly RE4Explosion.Settings MineBlast = new RE4Explosion.Settings
    {
        radius = BlastRadius, knockdownRadius = KnockdownRadius, maxDamage = BlastMaxDamage, minDamage = BlastMinDamage,
        selfDamage = SelfBlastDamage, selfRadius = KnockdownRadius, force = 14f, noise = 50f, fxScale = 1f,
    };

    void Explode()
    {
        if (!this || !gameObject) return;
        mines.Remove(this);
        RE4Explosion.Detonate(transform.position, MineBlast, player);
        Destroy(gameObject);
    }

    void OnDestroy() { mines.Remove(this); }
}
