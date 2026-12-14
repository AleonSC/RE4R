using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shootable / stabbable enemy.
/// - Villagers (chasePlayer) walk up, raise their arms (telegraph, glowing orange), then swing.
/// - The swing can be parried with the knife. A perfect parry leaves them open for a melee kick.
/// - Headshots stagger hard (also melee-able). Body shots / knife flinch, but not during a windup (super armor).
/// - Falls over on death and respawns.
/// </summary>
public class RE4Target : MonoBehaviour
{
    public enum HitType { Bullet, Knife, Kick }
    public enum State { Active, Windup, Recover, Stagger, Knockdown, Dead }

    public static readonly List<RE4Target> All = new List<RE4Target>();

    [Header("Health")]
    public int maxHealth = 6;
    public float respawnDelay = 4f;
    [Tooltip("Off: the body is removed after respawnDelay instead of coming back (used by the endless spawner).")]
    public bool respawnOnDeath = true;

    [Header("Movement")]
    public bool chasePlayer = false;
    [Tooltip("Sprinter: runs at you, turns fast, frail, red eyes, shrieks when it spots you.")]
    public bool sprinter = false;
    public float turnRate = 120f;
    /// <summary>True once it has noticed the player (it never forgets).</summary>
    public bool Aggro { get; private set; }
    public float moveSpeed = 0.9f;
    public float aggroRange = 35f;
    public float stopDistance = 1.5f;

    [Header("Attack")]
    public bool canAttack = true;
    public float attackRange = 1.9f;
    public float attackReach = 2.4f;
    public float windupTime = 0.9f;
    public float recoverTime = 0.8f;
    public float attackCooldown = 2.2f;
    public int attackDamage = 20;

    [Header("Grab (unblockable, crouch to dodge)")]
    [Range(0f, 1f)] public float grabChance = 0.35f;
    public float grabWindupTime = 1.1f;
    public int grabDamage = 30;
    [Tooltip("Last N seconds of the grab windup show the DODGE prompt.")]
    public float dodgePromptWindow = 0.6f;
    public float whiffRecoverTime = 1.4f;

    [Header("Stagger (seconds)")]
    public float headStagger = 1.6f;
    public float flinchTime = 0.35f;
    public float parryStagger = 0.8f;
    public float perfectParryStagger = 2.2f;
    public float knockdownTime = 2f;
    [Tooltip("Leg hits (bullets) that drop the enemy to one knee, open for a kick. Hits of 3+ damage count double.")]
    public int legShotsToKneel = 2;
    public float kneelTime = 2.2f;

    public bool IsAlive => state != State.Dead;
    /// <summary>True when a melee kick prompt should appear.</summary>
    public bool CanBeMeleed => state == State.Stagger && vulnerable;
    public bool DodgePromptActive => state == State.Windup && isGrab && stateUntil - Time.time <= dodgePromptWindow;

    // Read by custom bodies (ZombieBody) to animate.
    public State CurrentState => state;
    public bool IsGrabAttack => isGrab;
    public bool IsOpen => vulnerable;
    /// <summary>Down on one knee after leg shots (a Stagger that is open for a kick).</summary>
    public bool IsKneeling => state == State.Stagger && kneeling;
    public float WindupProgress => state == State.Windup ? Mathf.Clamp01(1f - (stateUntil - Time.time) / currentWindup) : 0f;
    /// <summary>Telegraph colour (orange = swing, red = grab, yellow = open); alpha is strength.</summary>
    public Color Tint { get; private set; }
    /// <summary>Raised on every hit that lands: (headshot, direction).</summary>
    public event System.Action<bool, Vector3> Damaged;
    /// <summary>Raised once when this enemy dies.</summary>
    public event System.Action<RE4Target> Died;
    /// <summary>Raised when a kick/blast knocks it off its feet (after it has been shoved back).</summary>
    public event System.Action KnockedDown;
    /// <summary>The hit that landed last: damage, and whether it was a kick/point-blank blast.</summary>
    public int LastDamage { get; private set; }
    public bool LastHitKnockdown { get; private set; }

    State state = State.Active;
    float stateUntil, nextAttack;
    bool vulnerable, isGrab, kneeling;
    int legHits;
    float currentWindup = 1f;
    int hp;
    Vector3 spawnPos;
    Quaternion spawnRot;
    Transform visual;
    bool customBody; // renderers are coloured by the body, not here
    readonly List<Transform> arms = new List<Transform>();
    Renderer[] rends;
    Color[] baseColors;
    Collider[] hitboxes;
    float flash, tilt, fall, armAngle;
    RE4Player player;

    static readonly Color Telegraph = new Color(1f, 0.45f, 0.05f);
    static readonly Color GrabColor = new Color(1f, 0.08f, 0.08f);
    static readonly Color OpenColor = new Color(1f, 0.9f, 0.2f);

    public static RE4Target Create(Vector3 pos, float yaw, bool chase, Color skin, Color clothes)
    {
        var root = new GameObject(chase ? "Villager" : "Dummy");
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var t = root.AddComponent<RE4Target>();
        t.chasePlayer = chase;

        t.visual = new GameObject("Visual").transform;
        t.visual.SetParent(root.transform, false);

        var bodyMat = Prims.Lit(clothes);
        var skinMat = Prims.Lit(skin);
        var legMat = Prims.Lit(clothes * 0.6f);

        void Part(Transform parent, PrimitiveType type, Vector3 p, Vector3 s, Material m, bool head = false)
        {
            var go = Prims.Make(type, parent, p, s, m);
            var hb = go.AddComponent<TargetHitbox>();
            hb.owner = t;
            hb.isHead = head;
        }

        Part(t.visual, PrimitiveType.Cube, new Vector3(-0.12f, 0.45f, 0f), new Vector3(0.16f, 0.9f, 0.18f), legMat);
        Part(t.visual, PrimitiveType.Cube, new Vector3(0.12f, 0.45f, 0f), new Vector3(0.16f, 0.9f, 0.18f), legMat);
        Part(t.visual, PrimitiveType.Cube, new Vector3(0f, 1.2f, 0f), new Vector3(0.48f, 0.62f, 0.26f), bodyMat);
        Part(t.visual, PrimitiveType.Sphere, new Vector3(0f, 1.67f, 0f), Vector3.one * 0.3f, skinMat, true);

        // Arms hang off shoulder pivots so they can be raised for the attack.
        foreach (float side in new[] { -0.32f, 0.32f })
        {
            var pivot = new GameObject("ArmPivot").transform;
            pivot.SetParent(t.visual, false);
            pivot.localPosition = new Vector3(side, 1.3f, 0f);
            Part(pivot, PrimitiveType.Cube, new Vector3(0f, 0f, 0.22f), new Vector3(0.12f, 0.12f, 0.55f), bodyMat);
            t.arms.Add(pivot);
        }
        return t;
    }

    /// <summary>Villager AI wearing the procedurally built zombie body (see ZombieBuilder / ZombieBody).</summary>
    public static RE4Target CreateZombie(Vector3 pos, float yaw, int variant, bool sprinter = false)
    {
        var root = new GameObject("Zombie");
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var t = root.AddComponent<RE4Target>();
        t.chasePlayer = true;
        t.maxHealth = 8;
        t.knockdownTime = 3f; // long enough for the fall, a writhe on the ground and the climb back up
        t.customBody = true;
        t.visual = new GameObject("Visual").transform;
        t.visual.SetParent(root.transform, false);
        var rnd = new System.Random(variant * 7919 + 13);
        t.moveSpeed *= 0.75f + 0.3f * (float)rnd.NextDouble();
        t.visual.localScale = Vector3.one * (0.95f + 0.1f * (float)rnd.NextDouble());
        if (sprinter)
        {
            t.sprinter = true;
            t.moveSpeed = 4.9f + 0.4f * (float)rnd.NextDouble(); // just under your 5.5 m/s sprint
            t.turnRate = 320f;
            t.maxHealth = 5;
            t.windupTime = 0.6f;
            t.attackCooldown = 1.6f;
            t.grabChance = 0.15f;
            t.visual.localScale = Vector3.Scale(t.visual.localScale, new Vector3(0.9f, 1.03f, 0.9f)); // gaunt
        }
        var rig = ZombieBuilder.Build(t.visual, t, variant);
        root.AddComponent<ZombieBody>().Init(t, rig, (float)rnd.NextDouble() * 50f);
        return t;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Start()
    {
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        if (!visual) visual = transform;
        rends = customBody ? new Renderer[0] : visual.GetComponentsInChildren<Renderer>();
        baseColors = new Color[rends.Length];
        for (int i = 0; i < rends.Length; i++) baseColors[i] = rends[i].material.color;
        hitboxes = visual.GetComponentsInChildren<Collider>();
#if UNITY_2023_1_OR_NEWER
        player = FindAnyObjectByType<RE4Player>();
#else
        player = FindObjectOfType<RE4Player>();
#endif
        hp = maxHealth;
        nextAttack = Time.time + Random.Range(0.5f, 2f);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }

    // ------------------------------------------------------------------ damage

    public void TakeHit(int damage, bool head, Vector3 dir, HitType type = HitType.Bullet, bool leg = false)
    {
        if (!IsAlive) return;
        hp -= damage;
        flash = 1f;
        LastDamage = damage; LastHitKnockdown = false;
        Damaged?.Invoke(head, dir);
        if (hp <= 0) { Die(); return; }
        if (state == State.Knockdown) return;

        Vector3 flat = Flat(dir);
        if (head)
        {
            Stagger(headStagger, true);
            transform.position += flat * 0.35f;
        }
        else if (state != State.Windup) // super armor while winding up: you need a headshot or a parry
        {
            if (leg && !IsKneeling && (legHits += damage >= 3 ? 2 : 1) >= legShotsToKneel)
            {
                legHits = 0;
                Stagger(kneelTime, true); // RE4-style: shot in the leg, drops to a knee, open for a kick
                kneeling = true;
                return;
            }
            if (state == State.Stagger) stateUntil = Mathf.Max(stateUntil, Time.time + flinchTime * 0.5f);
            else Stagger(flinchTime, false);
            transform.position += flat * (type == HitType.Knife ? 0.12f : 0.08f);
        }
    }

    /// <summary>Called by the knife when this enemy's swing is parried.</summary>
    public void OnParried(bool perfect, Vector3 dirFromPlayer)
    {
        if (!IsAlive) return;
        Stagger(perfect ? perfectParryStagger : parryStagger, perfect);
        transform.position += Flat(dirFromPlayer) * (perfect ? 0.6f : 0.3f);
        flash = 0.6f;
    }

    /// <summary>Called by a melee kick.</summary>
    public void Knockdown(Vector3 dir, int damage)
    {
        if (!IsAlive) return;
        Vector3 flat = Flat(dir);
        hp -= damage;
        flash = 1f;
        LastDamage = damage; LastHitKnockdown = true;
        Damaged?.Invoke(false, dir);
        if (hp <= 0) { Die(); return; } // a ragdoll gets launched instead of shoved
        transform.position += flat * 1.2f;
        transform.rotation = Quaternion.LookRotation(-flat); // fall away from the player
        state = State.Knockdown;
        stateUntil = Time.time + knockdownTime;
        vulnerable = false;
        KnockedDown?.Invoke();
    }

    /// <summary>Shotgun-style stagger: ignores windup super armor and leaves the enemy open for a kick.</summary>
    public void HeavyStagger(Vector3 dir)
    {
        if (!IsAlive || state == State.Knockdown) return;
        Stagger(headStagger, true);
        transform.position += Flat(dir) * 0.4f;
    }

    void Stagger(float time, bool open)
    {
        state = State.Stagger;
        stateUntil = Time.time + time;
        vulnerable = open;
        kneeling = false;
    }

    void Die()
    {
        state = State.Dead;
        stateUntil = Time.time + respawnDelay;
        vulnerable = false;
        foreach (var c in hitboxes) c.enabled = false;
        Died?.Invoke(this);
    }

    void Respawn()
    {
        state = State.Active;
        fall = tilt = armAngle = 0f;
        hp = maxHealth;
        legHits = 0;
        kneeling = false;
        nextAttack = Time.time + 1.5f;
        transform.SetPositionAndRotation(spawnPos, spawnRot);
        foreach (var c in hitboxes) c.enabled = true;
    }

    // ------------------------------------------------------------------ AI

    void Turn(Vector3 dir, float degPerSec)
    {
        if (dir.sqrMagnitude < 1e-4f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degPerSec * Time.deltaTime);
    }

    /// <summary>Walk forward, sliding around walls instead of through them (no navmesh in the demo).</summary>
    void StepAround(Vector3 forward, float distance)
    {
        foreach (float angle in new[] { 0f, 45f, -45f, 90f, -90f })
        {
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward;
            if (Blocked(dir)) continue;
            transform.position += dir * (distance * (angle == 0f ? 1f : 0.8f));
            return;
        }
    }

    bool Blocked(Vector3 dir)
    {
        var hits = Physics.RaycastAll(transform.position + Vector3.up * 0.6f, dir, 0.7f, ~(1 << 2), QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
            if (!h.collider.GetComponent<TargetHitbox>()) return true; // a wall, not an enemy body part
        return false;
    }

    /// <summary>Can't hit a player standing on a rooftop.</summary>
    bool SameLevel() => player && Mathf.Abs(player.transform.position.y - transform.position.y) < 1.2f;

    void Strike(Vector3 toPlayer, float dist)
    {
        state = State.Recover;
        stateUntil = Time.time + recoverTime;
        nextAttack = Time.time + attackCooldown;
        if (isGrab)
        {
            armAngle = 0f; // lunge with arms out
            transform.position += transform.forward * 0.5f;
            if (player && dist <= attackReach + 0.5f && SameLevel() && Vector3.Angle(transform.forward, toPlayer) < 60f)
            {
                var r = player.ReceiveAttack(this, grabDamage, blockable: false, dodgeable: true);
                if (r == RE4Player.AttackResult.Dodged) stateUntil = Time.time + whiffRecoverTime; // whiffed, off balance
            }
        }
        else
        {
            armAngle = 35f; // snap the arms down: the swing
            if (player && dist <= attackReach && SameLevel() && Vector3.Angle(transform.forward, toPlayer) < 60f)
                player.ReceiveAttack(this, attackDamage); // may call OnParried and change our state
        }
    }

    void Update()
    {
        float now = Time.time, dt = Time.deltaTime;
        Vector3 toP = Vector3.zero;
        float dist = float.MaxValue;
        if (player)
        {
            toP = player.transform.position - transform.position;
            toP.y = 0f;
            dist = toP.magnitude;
        }

        float armTarget = 0f, fallTarget = 0f, tiltTarget = 0f, sway = 0f;
        Color tint = Color.clear;

        switch (state)
        {
            case State.Active:
                if (chasePlayer && player && dist < aggroRange)
                {
                    Aggro = true;
                    Turn(toP, turnRate);
                    // Sprinters ease off close in so they don't overshoot and orbit you.
                    float speed = sprinter && dist < 3.5f ? moveSpeed * 0.45f : moveSpeed;
                    if (dist > stopDistance) StepAround(transform.forward, speed * dt);
                    sway = Mathf.Sin(now * 3f + spawnPos.x) * 4f;
                    if (canAttack && dist < attackRange && now >= nextAttack && Vector3.Angle(transform.forward, toP) < 30f)
                    {
                        state = State.Windup;
                        isGrab = Random.value < grabChance;
                        currentWindup = isGrab ? grabWindupTime : windupTime;
                        stateUntil = now + currentWindup;
                    }
                }
                break;

            case State.Windup:
            {
                Turn(toP, 60f);
                float p = 1f - (stateUntil - now) / currentWindup;
                if (isGrab)
                {
                    // Arms reach out low, red glow; prompt to dodge near the end.
                    armAngle = Mathf.Lerp(0f, -15f, Mathf.SmoothStep(0f, 1f, p));
                    tint = GrabColor;
                    tint.a = stateUntil - now <= dodgePromptWindow ? 0.8f + 0.2f * Mathf.Sin(now * 30f) : p * 0.6f;
                }
                else
                {
                    armAngle = Mathf.Lerp(0f, -110f, Mathf.SmoothStep(0f, 1f, p));
                    tint = Telegraph;
                    tint.a = stateUntil - now < 0.25f ? 1f : p * 0.6f; // flare right before the hit = parry cue
                }
                armTarget = armAngle;
                if (now >= stateUntil) Strike(toP, dist);
                break;
            }

            case State.Recover:
                if (now >= stateUntil) state = State.Active;
                break;

            case State.Stagger:
                tiltTarget = kneeling ? -8f : vulnerable ? 28f : 10f;
                if (vulnerable)
                {
                    armTarget = -40f;
                    sway = kneeling ? 0f : Mathf.Sin(now * 12f) * 6f;
                    tint = OpenColor;
                    tint.a = 0.25f + 0.2f * Mathf.Sin(now * 10f);
                }
                if (now >= stateUntil)
                {
                    state = State.Active;
                    vulnerable = false;
                    nextAttack = Mathf.Max(nextAttack, now + 0.8f);
                }
                break;

            case State.Knockdown:
                fallTarget = 1f;
                if (now >= stateUntil) { state = State.Active; nextAttack = now + 1f; }
                break;

            case State.Dead:
                fallTarget = 1f;
                if (now >= stateUntil)
                {
                    if (respawnOnDeath) Respawn();
                    else Destroy(gameObject);
                }
                break;
        }

        // ---- visuals ----
        if (state != State.Windup) armAngle = Mathf.Lerp(armAngle, armTarget, 1f - Mathf.Exp(-8f * dt));
        foreach (var a in arms) a.localRotation = Quaternion.Euler(armAngle, 0f, 0f);

        fall = Mathf.MoveTowards(fall, fallTarget, dt / (fallTarget > fall ? 0.45f : 0.6f));
        tilt = Mathf.Lerp(tilt, tiltTarget, 1f - Mathf.Exp(-12f * dt));
        // Custom bodies animate their own fall (ZombieBody) and ragdoll on death: leave the visual alone.
        if (!customBody) visual.localRotation = Quaternion.Euler(-85f * fall - tilt, 0f, sway);
        else if (state != State.Dead) visual.localRotation = Quaternion.Euler(-tilt, 0f, sway);

        flash = Mathf.MoveTowards(flash, 0f, dt * 6f);
        Tint = tint;
        for (int i = 0; i < rends.Length; i++)
        {
            Color c = Color.Lerp(baseColors[i], tint, tint.a);
            rends[i].material.color = Color.Lerp(c, Color.white, flash);
        }
    }
}
