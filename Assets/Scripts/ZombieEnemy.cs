using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Shambler" zombie enemy. Procedurally built body (see ZombieBuilder) with procedural animation.
/// Shambles toward the player, lunges and claws when close.
/// Headshots stagger it, leg shots drop it to a knee, body shots flinch. Falls dead and respawns.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ZombieEnemy : MonoBehaviour, IShootable
{
    public int maxHealth = 8;
    public float walkSpeed = 0.8f;
    public float turnSpeed = 100f;
    public float aggroRange = 30f;
    public float attackRange = 1.35f;
    public int attackDamage = 20;
    public float attackCooldown = 0.8f;
    public float respawnDelay = 8f;

    public static readonly List<ZombieEnemy> All = new List<ZombieEnemy>();

    enum State { Idle, Chase, Attack, Stagger, Kneel, Dead }

    // pose channels (degrees, except HipsY in metres). A = right side, B = left side.
    const int HipsY = 0, HipsZ = 1, HipsYaw = 2, SpX = 3, SpY = 4, SpZ = 5, NkX = 6, NkZ = 7, HdX = 8, HdY = 9, HdZ = 10, Jaw = 11,
              ShAX = 12, ShAY = 13, ShAZ = 14, ElA = 15, HaA = 16, ShBX = 17, ShBY = 18, ShBZ = 19, ElB = 20, HaB = 21,
              HpAX = 22, HpAZ = 23, KnA = 24, AnA = 25, HpBX = 26, HpBZ = 27, KnB = 28, AnB = 29, Curl = 30, N = 31;

    ZombieRig rig;
    Transform visual;
    CharacterController cc;
    AudioSource voice;
    State state = State.Idle;
    int hp, legHits;
    float stateT, t, phase, fallSign = -1f, fall, flinch, nextAttack, nextGroan, vy, sink;
    bool attackLanded;
    float wWalk, wAttack, wStagger, wKneel, wDead;
    Vector3 spawnPos, pushVel;
    Quaternion spawnRot;
    Transform player;
    PlayerHealth playerHealth;
    readonly float[] P = new float[N], Q = new float[N];

    static AudioClip groanClip;

    public static ZombieEnemy Create(Vector3 pos, float yaw, int variant)
    {
        var go = new GameObject("Zombie");
        go.layer = 2; // Ignore Raycast: bullets hit the bone hitboxes, not the movement capsule
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.75f; cc.radius = 0.28f; cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 45f; cc.stepOffset = 0.3f;
        var z = go.AddComponent<ZombieEnemy>();
        z.visual = new GameObject("Visual").transform;
        z.visual.SetParent(go.transform, false);
        z.rig = ZombieBuilder.Build(z.visual, z, variant);
        foreach (var c in z.rig.hitboxes) Physics.IgnoreCollision(cc, c);

        var rnd = new System.Random(variant * 7919 + 13);
        z.walkSpeed *= 0.8f + 0.45f * (float)rnd.NextDouble();
        z.t = (float)rnd.NextDouble() * 50f;
        float sc = 0.95f + 0.1f * (float)rnd.NextDouble();
        z.visual.localScale = Vector3.one * sc;
        return z;
    }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        All.Add(this);
    }

    void OnDestroy() => All.Remove(this);

    void Start()
    {
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        hp = maxHealth;
        if (!visual) { visual = transform; }

#if UNITY_2023_1_OR_NEWER
        var p = FindAnyObjectByType<RE4Player>();
#else
        var p = FindObjectOfType<RE4Player>();
#endif
        if (p) { player = p.transform; playerHealth = p.GetComponent<PlayerHealth>(); }

        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 1f;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.minDistance = 2f;
        voice.maxDistance = 28f;
        voice.volume = 0.55f;
        voice.playOnAwake = false;
        if (!groanClip) groanClip = MakeGroan();
        nextGroan = Time.time + Random.Range(1f, 6f);
    }

    // ------------------------------------------------------------------ damage
    public void TakeHit(int damage, TargetHitbox box, Vector3 dir, Vector3 point)
    {
        if (state == State.Dead) return;
        hp -= damage;
        Bleed(point, dir, box && box.isHead ? 14 : 8);
        Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;

        if (hp <= 0) { Die(dir); return; }

        if (box && box.isHead)
        {
            SetState(State.Stagger);
            pushVel = flat * 1.6f;
            Groan(1.25f);
        }
        else if (box && box.isLeg && state != State.Kneel && ++legHits >= 2)
        {
            legHits = 0;
            SetState(State.Kneel);
        }
        else
        {
            flinch = 1f;
            pushVel += flat * 0.5f;
            if (state == State.Idle) SetState(State.Chase);
        }
    }

    void Die(Vector3 dir)
    {
        SetState(State.Dead);
        fallSign = Vector3.Dot(dir, transform.forward) > 0f ? 1f : -1f;
        fall = 0f;
        foreach (var c in rig.hitboxes) c.enabled = false;
        cc.enabled = false;
        Groan(0.7f);
    }

    void Respawn()
    {
        var off = Random.insideUnitCircle * 3f;
        transform.SetPositionAndRotation(spawnPos + new Vector3(off.x, 0f, off.y), spawnRot);
        hp = maxHealth; legHits = 0; fall = 0f; sink = 0f; flinch = 0f; wDead = 0f; pushVel = Vector3.zero;
        visual.localRotation = Quaternion.identity;
        visual.localPosition = Vector3.zero;
        foreach (var c in rig.hitboxes) c.enabled = true;
        cc.enabled = true;
        SetState(State.Idle);
    }

    /// <summary>Puts every zombie back at its spawn point (used when the player dies).</summary>
    public static void ResetAll()
    {
        foreach (var z in All) if (z.rig != null) z.Respawn();
    }

    void SetState(State s) { state = s; stateT = 0f; attackLanded = false; }

    // ------------------------------------------------------------------ brain
    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        stateT += dt;

        Vector3 toPlayer = Vector3.zero; float dist = float.MaxValue;
        bool playerAlive = player && (!playerHealth || !playerHealth.IsDead);
        if (player) { toPlayer = player.position - transform.position; toPlayer.y = 0f; dist = toPlayer.magnitude; }

        Vector3 move = Vector3.zero;
        switch (state)
        {
            case State.Idle:
                if (playerAlive && dist < aggroRange) SetState(State.Chase);
                break;

            case State.Chase:
                if (!playerAlive || dist > aggroRange * 1.3f) { SetState(State.Idle); break; }
                Face(toPlayer, dt);
                float facing = Vector3.Angle(transform.forward, toPlayer);
                float spd = walkSpeed * Mathf.Clamp01(1.4f - facing / 60f) * (1f - flinch * 0.8f);
                if (dist > attackRange * 0.8f) move = transform.forward * spd;
                phase += dt * (2.2f + spd * 3.2f);
                if (dist < attackRange && Time.time > nextAttack && facing < 40f) { SetState(State.Attack); Groan(1.15f); }
                break;

            case State.Attack:
                if (stateT < 0.6f) Face(toPlayer, dt * 0.6f);
                if (stateT > 0.6f && stateT < 0.85f) move = transform.forward * 1.2f;   // lunge
                if (!attackLanded && stateT > 0.72f)
                {
                    attackLanded = true;
                    if (playerAlive && dist < attackRange + 0.45f && Vector3.Angle(transform.forward, toPlayer) < 55f && playerHealth)
                        playerHealth.TakeDamage(attackDamage, transform.position);
                }
                if (stateT > 1.45f) { nextAttack = Time.time + attackCooldown; SetState(State.Chase); }
                break;

            case State.Stagger:
                if (stateT > 1.4f) SetState(State.Chase);
                break;

            case State.Kneel:
                if (stateT > 2.2f) SetState(State.Chase);
                break;

            case State.Dead:
                fall = Mathf.MoveTowards(fall, 1f, dt / 0.75f);
                if (stateT > respawnDelay) sink += dt * 0.25f;
                if (stateT > respawnDelay + 2.5f) Respawn();
                break;
        }

        if (state != State.Dead)
        {
            pushVel = Vector3.MoveTowards(pushVel, Vector3.zero, dt * 4f);
            vy = cc.isGrounded ? -1f : vy - 20f * dt;
            cc.Move((move + pushVel + Vector3.up * vy) * dt);

            if (Time.time > nextGroan)
            {
                nextGroan = Time.time + Random.Range(3.5f, 8f);
                if (dist < 25f) Groan(Random.Range(0.85f, 1.05f));
            }
        }

        flinch = Mathf.MoveTowards(flinch, 0f, dt * 3.5f);
        Animate(dt);
    }

    void Face(Vector3 dir, float dt)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
    }

    // ------------------------------------------------------------------ procedural animation
    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static void Blend(float[] a, float[] b, float w) { for (int i = 0; i < N; i++) a[i] = Mathf.Lerp(a[i], b[i], w); }

    void Animate(float dt)
    {
        float a = t;
        float S(float f, float o = 0f) => Mathf.Sin(a * f + o);
        float tw = (a % 4.7f) < 0.14f ? Mathf.Sin(a * 80f) * 4.5f : 0f;   // nervous twitch

        // idle sway
        P[HipsY] = 0.975f + S(1.6f) * 0.008f; P[HipsZ] = S(0.8f) * 2f; P[HipsYaw] = S(0.5f) * 3.4f;
        P[SpX] = 11.5f + S(1.6f) * 1.2f; P[SpY] = -S(0.5f) * 3f; P[SpZ] = S(0.8f, 0.5f) * 3f;
        P[NkX] = 7f + S(0.9f) * 3f; P[NkZ] = 6f + S(0.7f) * 4.6f;
        P[HdX] = -3f + tw; P[HdY] = S(0.6f) * 8.6f + tw; P[HdZ] = 4.6f + tw * 0.5f;
        P[Jaw] = 4f + 9f * (0.5f + 0.5f * S(2.3f));
        P[ShAX] = -71.6f + S(1.1f) * 3.4f; P[ShAY] = 3f; P[ShAZ] = 7f; P[ElA] = -12.6f + S(1.3f) * 3f; P[HaA] = 26f;
        P[ShBX] = -60f + S(1.1f, 1f) * 4f; P[ShBY] = -4.6f; P[ShBZ] = -10.3f; P[ElB] = -20f + S(1.2f, 2f) * 3f; P[HaB] = 34f;
        P[HpAX] = -7f; P[HpAZ] = 2.3f; P[KnA] = 11.5f; P[AnA] = -4.6f;
        P[HpBX] = 7f; P[HpBZ] = -2.9f; P[KnB] = 5.7f; P[AnB] = -12.6f;
        P[Curl] = 0f;

        // shambling walk with a dragged left leg
        wWalk = Mathf.MoveTowards(wWalk, state == State.Chase ? 1f : 0f, dt * 3f);
        if (wWalk > 0f)
        {
            System.Array.Copy(P, Q, N);
            float ph = phase, sp = Mathf.Sin(ph), cp = Mathf.Cos(ph);
            Q[HipsY] = 0.965f + 0.016f * Mathf.Cos(2f * ph);
            Q[HipsYaw] += sp * 6f; Q[HipsZ] += sp * 4f; Q[SpY] -= sp * 7f; Q[SpX] += 6f;
            Q[HpAX] = -24f * sp; Q[KnA] = 8f + 38f * Mathf.Max(0f, cp); Q[AnA] = -(Q[HpAX] + Q[KnA]) * 0.6f;
            Q[HpBX] = 16f * sp; Q[KnB] = 6f + 16f * Mathf.Max(0f, -cp); Q[AnB] = -(Q[HpBX] + Q[KnB]) * 0.4f - 12f;
            Q[ShAX] += Mathf.Sin(ph * 2f) * 4f; Q[ShBX] += Mathf.Sin(ph * 2f + 1f) * 4f;
            Q[NkZ] += sp * 4f;
            Blend(P, Q, wWalk);
        }

        // lunge attack: arms rear back, then swipe down while biting
        wAttack = Mathf.MoveTowards(wAttack, state == State.Attack ? 1f : 0f, dt * 5f);
        if (wAttack > 0f)
        {
            System.Array.Copy(P, Q, N);
            float u = state == State.Attack ? stateT : 1.45f;
            float k1 = Ease(u / 0.55f), k2 = Ease((u - 0.6f) / 0.18f), k3 = Ease((u - 1f) / 0.45f);
            float Mix(float idle, float raise, float strike) => Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(idle, raise, k1), strike, k2), idle, k3);
            Q[ShAX] = Mix(P[ShAX], -112f, -52f); Q[ShBX] = Mix(P[ShBX], -106f, -46f);
            Q[ShAZ] = Mix(P[ShAZ], 22f, 4f); Q[ShBZ] = Mix(P[ShBZ], -22f, -4f);
            Q[ElA] = Mix(P[ElA], -35f, -8f); Q[ElB] = Mix(P[ElB], -35f, -8f);
            Q[SpX] = Mix(P[SpX], 0f, 32f); Q[HdX] = Mix(P[HdX], -14f, 12f); Q[NkX] = Mix(P[NkX], 0f, 12f);
            Q[Jaw] = Mix(P[Jaw], 26f, 38f); Q[HipsY] = Mix(P[HipsY], 0.985f, 0.935f);
            Q[HpAX] = Mix(P[HpAX], 4f, -28f); Q[KnA] = Mix(P[KnA], 6f, 30f); Q[HpBX] = Mix(P[HpBX], -4f, 18f);
            Q[Curl] = Mix(0f, -15f, 25f);
            Blend(P, Q, wAttack);
        }

        // headshot stagger: head snaps back, arms flail, stumble
        wStagger = Mathf.MoveTowards(wStagger, state == State.Stagger && stateT < 1.1f ? 1f : 0f, dt * (state == State.Stagger ? 9f : 3f));
        if (wStagger > 0f)
        {
            System.Array.Copy(P, Q, N);
            float u = stateT;
            Q[HdX] = -32f + Mathf.Sin(u * 9f) * 6f; Q[NkX] = -18f; Q[HdY] = 14f; Q[SpX] = -14f; Q[SpZ] = 9f + Mathf.Sin(u * 6f) * 5f;
            Q[ShAX] = -135f + Mathf.Sin(u * 11f) * 22f; Q[ShAZ] = 30f; Q[ElA] = -55f;
            Q[ShBX] = -25f + Mathf.Sin(u * 13f) * 18f; Q[ShBZ] = -35f; Q[ElB] = -30f;
            Q[Jaw] = 30f; Q[HipsY] = 0.95f;
            Q[HpAX] = -20f; Q[KnA] = 25f; Q[HpBX] = 15f; Q[KnB] = 18f; Q[Curl] = 30f;
            Blend(P, Q, wStagger);
        }

        // leg shot: drop to one knee
        wKneel = Mathf.MoveTowards(wKneel, state == State.Kneel && stateT < 1.8f ? 1f : 0f, dt * (state == State.Kneel ? 6f : 2.2f));
        if (wKneel > 0f)
        {
            System.Array.Copy(P, Q, N);
            Q[HipsY] = 0.52f; Q[HipsYaw] = 0f; Q[HipsZ] = 0f;
            Q[HpAX] = -80f; Q[HpAZ] = 4f; Q[KnA] = 80f; Q[AnA] = 0f;
            Q[HpBX] = 4f; Q[HpBZ] = -4f; Q[KnB] = 95f; Q[AnB] = 35f;
            Q[SpX] = 28f; Q[NkX] = 12f; Q[HdX] = 6f + Mathf.Sin(a * 3f) * 4f;
            Q[ShAX] = -30f; Q[ShAZ] = 10f; Q[ElA] = -15f; Q[ShBX] = -15f; Q[ShBZ] = -8f; Q[ElB] = -10f;
            Q[Jaw] = 18f + Mathf.Sin(a * 4f) * 6f;
            Blend(P, Q, wKneel);
        }

        // dead: go limp
        wDead = Mathf.MoveTowards(wDead, state == State.Dead ? 1f : 0f, dt * 3f);
        if (wDead > 0f)
        {
            System.Array.Copy(P, Q, N);
            Q[HipsY] = 0.98f; Q[HipsZ] = 0f; Q[HipsYaw] = 0f; Q[SpX] = 0f; Q[SpY] = 0f; Q[SpZ] = 0f;
            Q[NkX] = 0f; Q[NkZ] = 10f; Q[HdX] = 0f; Q[HdY] = 30f; Q[HdZ] = 10f; Q[Jaw] = 32f;
            Q[ShAX] = fallSign < 0f ? -150f : -10f; Q[ShAZ] = 35f; Q[ElA] = -20f;
            Q[ShBX] = fallSign < 0f ? -120f : 10f; Q[ShBZ] = -45f; Q[ElB] = -35f;
            Q[HpAX] = -5f; Q[KnA] = 10f; Q[AnA] = 30f; Q[HpBX] = 3f; Q[KnB] = 4f; Q[AnB] = 30f; Q[Curl] = 35f;
            Blend(P, Q, wDead);
        }

        // body-shot flinch (additive)
        P[SpX] -= 12f * flinch; P[HdX] -= 10f * flinch; P[ShAX] += 18f * flinch; P[ShBX] += 14f * flinch; P[HipsY] -= 0.02f * flinch;

        // apply to bones
        rig.hips.localPosition = new Vector3(0f, P[HipsY], 0f);
        rig.hips.localRotation = Quaternion.Euler(0f, P[HipsYaw], P[HipsZ]);
        rig.spine.localRotation = Quaternion.Euler(P[SpX], P[SpY], P[SpZ]);
        rig.neck.localRotation = Quaternion.Euler(P[NkX], 0f, P[NkZ]);
        rig.head.localRotation = Quaternion.Euler(P[HdX], P[HdY], P[HdZ]);
        rig.jaw.localRotation = Quaternion.Euler(P[Jaw], 0f, 0f);
        rig.shA.localRotation = Quaternion.Euler(P[ShAX], P[ShAY], P[ShAZ]);
        rig.elA.localRotation = Quaternion.Euler(P[ElA], 0f, 0f);
        rig.handA.localRotation = Quaternion.Euler(P[HaA], 0f, 0f);
        rig.shB.localRotation = Quaternion.Euler(P[ShBX], P[ShBY], P[ShBZ]);
        rig.elB.localRotation = Quaternion.Euler(P[ElB], 0f, 0f);
        rig.handB.localRotation = Quaternion.Euler(P[HaB], 0f, 8.6f);
        rig.hipA.localRotation = Quaternion.Euler(P[HpAX], 0f, P[HpAZ]);
        rig.kneeA.localRotation = Quaternion.Euler(P[KnA], 0f, 0f);
        rig.ankleA.localRotation = Quaternion.Euler(P[AnA], 0f, 0f);
        rig.hipB.localRotation = Quaternion.Euler(P[HpBX], 0f, P[HpBZ]);
        rig.kneeB.localRotation = Quaternion.Euler(P[KnB], 0f, 0f);
        rig.ankleB.localRotation = Quaternion.Euler(P[AnB], 0f, 0f);
        for (int i = 0; i < rig.fingers.Count; i++)
            rig.fingers[i].localRotation = Quaternion.Euler(rig.fingerBase[i] + P[Curl] + Mathf.Sin(a * 3.1f + i * 1.7f) * 4f, 0f, rig.fingerZ[i]);
        for (int i = 0; i < rig.eyes.Count; i++)
            rig.eyes[i].localRotation = Quaternion.Euler(Mathf.Sin(a * 0.29f) * 8f, Mathf.Sin(a * 0.37f + i) * 14f, 0f);

        // fall over when dead (pivot at the feet), then sink into the ground before respawning
        float f = fall * fall;
        visual.localRotation = Quaternion.Euler(fallSign * 84f * f, 0f, 0f);
        visual.localPosition = new Vector3(0f, 0.1f * f - sink, 0f);
    }

    // ------------------------------------------------------------------ effects
    void Bleed(Vector3 point, Vector3 dir, int count)
    {
        var mat = ZombieBuilder.BloodMaterial;
        for (int i = 0; i < count; i++)
        {
            float s = Random.Range(0.012f, 0.03f);
            var d = Prims.Make(PrimitiveType.Sphere, null, point, Vector3.one * s, mat, false);
            d.name = "Blood";
            var b = d.AddComponent<BloodDrop>();
            b.vel = (dir.normalized * Random.Range(0.5f, 2.5f) + Random.insideUnitSphere * 1.4f + Vector3.up * 0.8f);
        }
    }

    void Groan(float pitch)
    {
        if (!voice || !groanClip) return;
        voice.pitch = pitch * Random.Range(0.92f, 1.08f);
        voice.PlayOneShot(groanClip);
    }

    /// <summary>Synthesises a wet, wobbling groan so the project needs no audio assets.</summary>
    static AudioClip MakeGroan()
    {
        const int rate = 22050; int n = (int)(rate * 1.5f);
        var data = new float[n];
        var rnd = new System.Random(3);
        float ph = 0f, lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f0 = 72f + 14f * Mathf.Sin(t * 6.3f * 2.6f) + 10f * Mathf.Sin(t * 1.7f) - 18f * t;
            ph += f0 / rate; ph -= Mathf.Floor(ph);
            float saw = ph * 2f - 1f;
            float noise = (float)rnd.NextDouble() * 2f - 1f;
            float src = saw * 0.8f + noise * 0.35f * (0.6f + 0.4f * Mathf.Sin(t * 31f));
            lp += (src - lp) * 0.09f;      // throat
            lp2 += (lp - lp2) * 0.25f;
            float env = Mathf.Clamp01(t / 0.18f) * Mathf.Clamp01((1.5f - t) / 0.5f) * (0.75f + 0.25f * Mathf.Sin(t * 9f));
            data[i] = Mathf.Clamp(lp2 * env * 1.6f, -1f, 1f);
        }
        var clip = AudioClip.Create("ZombieGroan", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

/// <summary>Blood droplet: flies, falls, splats on the ground and fades.</summary>
public class BloodDrop : MonoBehaviour
{
    public Vector3 vel;
    float life = 8f;
    bool landed;

    void Update()
    {
        float dt = Time.deltaTime;
        if (!landed)
        {
            vel += Vector3.down * 9.8f * dt;
            Vector3 from = transform.position, p = from + vel * dt;
            bool hitSurface = false;
            if (vel.y < 0f && Physics.Raycast(from, vel.normalized, out var hit, vel.magnitude * dt + 0.01f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponent<TargetHitbox>() == null)
            {
                p = hit.point + hit.normal * 0.003f;
                hitSurface = true;
            }
            else if (p.y <= 0.004f) { p.y = 0.004f; hitSurface = true; }
            transform.position = p;
            if (hitSurface)
            {
                landed = true;
                float s = transform.localScale.x * Random.Range(2.5f, 4f);
                transform.localScale = new Vector3(s, 0.002f, s * Random.Range(1f, 1.8f));
                transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            }
        }
        life -= dt;
        if (life < 1f) transform.localScale *= Mathf.Max(0f, 1f - dt * 2f);
        if (life <= 0f) Destroy(gameObject);
    }
}
