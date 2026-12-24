using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shootable / stabbable enemy.
/// - Villagers (chasePlayer) walk up, raise their arms (telegraph, glowing orange), flash white as the blow comes down, and hit.
/// - The swing can be parried with the knife. A perfect parry leaves them open: a knife in the head finishes them.
/// - Headshots stagger hard (also open). Body shots / knife flinch, but not during a windup (super armor).
/// - Falls over on death and respawns.
/// Zombie brain: sees (cone + line of sight, worse when you crouch), hears gunshots and sprinting, remembers and searches,
/// paths around buildings (ZombieNav), flanks and surrounds you, takes turns to attack, and sidesteps when you aim at its head.
/// Gets into buildings by the nearest opening: walks in at the doors, climbs in at the windows, and when every way in is
/// barricaded beats on the nearest barricade until it gives.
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
    public enum Awareness { Unaware, Searching, Alert }
    /// <summary>Unaware (wandering) → Searching (heard something / lost you) → Alert (hunting you).</summary>
    public Awareness Mind { get; private set; }
    /// <summary>True while it is hunting the player.</summary>
    public bool Aggro => Mind == Awareness.Alert;
    /// <summary>Raised when it first spots the player.</summary>
    public event System.Action Noticed;

    /// <summary>Fliers are retired for now: no spawner or level places them. Flip to true to bring them back.</summary>
    public static readonly bool FliersEnabled = false; // readonly, not const: no unreachable-code warnings

    [Header("Flier")]
    [Tooltip("Flier: circles overhead, then telegraphs (orange) and dive-bombs. Parry it, or dodge so it slams into the ground; " +
             "any stagger in the air drops it.")]
    public bool flier = false;
    public float flyHeight = 5.5f, orbitRadius = 8f, flySpeed = 6f;
    public float diveSpeed = 14f, diveTurn = 1.4f, maxDiveTime = 2.2f, crashStagger = 2.4f;
    /// <summary>Airborne under its own power (not falling, perched or grounded).</summary>
    public bool IsFlying { get; private set; }
    /// <summary>A flier that lost a wing (an arm, ZombieGore): it drops out of the sky and fights on foot.</summary>
    public bool Grounded { get; private set; }
    bool Flies => flier && !Grounded;
    public bool IsDiving => diving;
    float orbitAngle, orbitDir = 1f, nextOrbitFlip, airVy, groundY;
    bool diving, diveHit;
    Vector3 diveDir;
    public float moveSpeed = 0.9f;
    public float aggroRange = 35f;
    public float stopDistance = 1.5f;

    [Header("Senses")]
    [Tooltip("Sight range is aggroRange. Field of view in degrees; anything within 1.8 m is noticed regardless.")]
    public float sightFov = 130f;
    [Tooltip("Crouching shrinks how far away they can see you.")]
    public float crouchSightFactor = 0.55f;
    public float hearingMultiplier = 1f;
    [Tooltip("Seconds it keeps hunting after losing sight of you, before it goes to search your last known position.")]
    public float memoryTime = 7f;
    [Tooltip("Always knows where you are (the endless spawner's horde).")]
    public bool huntsPlayer = false;
    [Tooltip("Marching with a horde: everyone keeps this pace (m/s) until they're close, so they arrive together. 0: goes at its own.")]
    public float packPace = 0f;
    /// <summary>Close enough to the player to break ranks: from here on it moves at its own speed (sprinters charge).</summary>
    const float BreakRanks = 18f;
    /// <summary>Still on its way with its horde, in step with the others.</summary>
    public bool Marching { get; private set; }

    [Header("Tactics")]
    [Tooltip("Distance it hovers at while waiting for its turn to attack.")]
    public float circleRadius = 2.6f;
    [Tooltip("Sidesteps when you aim at its head from range.")]
    public bool dodgesAim = true;
    /// <summary>How many enemies may wind up / swing at once; the rest circle and wait their turn.</summary>
    public static int MaxAttackers = 2;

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
    public float headStagger = 2.2f;
    public float flinchTime = 0.35f;
    public float parryStagger = 1.1f;
    public float perfectParryStagger = 2.8f;
    public float knockdownTime = 2f;
    [Tooltip("Leg hits (bullets) that drop the enemy to one knee, open to be stabbed. Hits of 3+ damage count double.")]
    public int legShotsToKneel = 2;
    public float kneelTime = 2.2f;

    public bool IsAlive => state != State.Dead;
    /// <summary>Stunned and wide open (glowing yellow): a knife in the head kills it outright (<see cref="StabHead"/>).</summary>
    public bool CanBeStabbed => state == State.Stagger && vulnerable;
    /// <summary>On your level, with no wall or barricade in between.</summary>
    public bool WithinReach => SameLevel() && CanTouchPlayer();
    /// <summary>The middle of its head, wherever the body is just now.</summary>
    public Vector3 HeadPoint => skull ? skull.transform.TransformPoint(skullAt) : transform.position + Vector3.up * 1.65f;
    public bool DodgePromptActive => state == State.Windup && isGrab && stateUntil - Time.time <= dodgePromptWindow;

    // Read by custom bodies (ZombieBody) to animate.
    public State CurrentState => state;
    public bool IsGrabAttack => isGrab;
    public bool IsOpen => vulnerable;
    /// <summary>Down on one knee after leg shots (a Stagger that leaves it open).</summary>
    public bool IsKneeling => state == State.Stagger && kneeling;
    /// <summary>Lost a leg (ZombieGore): crawls after you on its belly.</summary>
    public bool Crawling { get; private set; }
    /// <summary>Raised per bullet/pellet that hits a body part, alive or dead: (part, damage, direction).</summary>
    public event System.Action<TargetHitbox, float, Vector3> LimbHit;
    /// <summary>Raised for hits whose exact spot is known: (part, point, direction). Comes before the damage.</summary>
    public event System.Action<TargetHitbox, Vector3, Vector3> ShotAt;
    public void HitLimb(TargetHitbox part, float damage, Vector3 dir, Vector3? point = null)
    {
        LimbHit?.Invoke(part, damage, dir);
        if (point.HasValue) ShotAt?.Invoke(part, point.Value, dir);
    }
    /// <summary>Seconds until the swing or grab lands.</summary>
    public float WindupLeft => state == State.Windup ? stateUntil - Time.time : 0f;
    /// <summary>How long this windup lasts in all.</summary>
    public float WindupLength => currentWindup;
    /// <summary>
    /// How long before it lands a blow starts to travel. It is the knife's perfect-parry window, so everything you
    /// can see and hear of the blow itself (arm, flash, whoosh, marker) starts the moment a press would be perfect.
    /// </summary>
    public float StrikeLead => Mathf.Clamp(player && player.Knife ? player.Knife.perfectWindow : 0.2f, 0.12f, 0.3f);
    /// <summary>Just before the blow: it draws back the last bit (<see cref="Coiled"/>).</summary>
    public const float CoilTime = 0.16f;
    /// <summary>The blow is on its way. For a swing: guard now and it's a perfect parry.</summary>
    public bool BlowComing => state == State.Windup && !Flies && WindupLeft <= StrikeLead;
    /// <summary>Winding up at you (not at a barricade), close enough, and level enough, that it could land.</summary>
    public bool Threatens
    {
        get
        {
            if (state != State.Windup || Flies || smashing != null || !SameLevel()) return false;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            return to.magnitude <= attackReach + 0.8f;
        }
    }
    /// <summary>Which arm is swinging: 1 its right, -1 its left, 0 both from above (set by <see cref="ZombieBody"/>).</summary>
    public int SwingSide { get; set; }
    public float WindupProgress => state == State.Windup ? Mathf.Clamp01(1f - (stateUntil - Time.time) / currentWindup) : 0f;
    /// <summary>Telegraph colour (orange = swing, then white = parry now; red = grab; yellow = open); alpha is strength.</summary>
    public Color Tint { get; private set; }
    /// <summary>Raised on every hit that lands: (headshot, direction).</summary>
    public event System.Action<bool, Vector3> Damaged;
    /// <summary>Raised once when this enemy dies.</summary>
    public event System.Action<RE4Target> Died;
    /// <summary>Raised once when any enemy dies (e.g. for loot drops).</summary>
    public static event System.Action<RE4Target> AnyDied;
    /// <summary>
    /// If set (and respawnOnDeath is off), called when the corpse's time is up instead of destroying it:
    /// the object is deactivated and handed back for reuse (see ReviveAsZombie).
    /// </summary>
    public System.Action<RE4Target> Expired;
    /// <summary>Raised as it draws back for a swing (false) or grab (true), <see cref="CoilTime"/> before the blow comes.</summary>
    public event System.Action<bool> Coiled;
    /// <summary>Raised when the blow starts to travel, <see cref="StrikeLead"/> before it lands or misses.</summary>
    public event System.Action<bool> Striking;
    /// <summary>Raised when a kick/blast knocks it off its feet (after it has been shoved back).</summary>
    public event System.Action KnockedDown;
    /// <summary>The hit that landed last: damage, and whether it was a kick/point-blank blast.</summary>
    public int LastDamage { get; private set; }
    public bool LastHitKnockdown { get; private set; }
    /// <summary>Launch velocity of the kick or blast that landed last (zero if the last hit was something else).</summary>
    public Vector3 LastDropKick { get; private set; }
    /// <summary>The last drop kick was a slide tackle: legs swept out, it topples over head first.</summary>
    public bool LastHitSweep { get; private set; }
    /// <summary>The hit that landed last was the knife going into its head.</summary>
    public bool LastHitStab { get; private set; }
    /// <summary>Sent flying by a drop kick, or by a body that was: it takes the ones it flies into along (<see cref="ZombieBody"/>).</summary>
    public bool Bowls { get; private set; }
    /// <summary>Kicked or blown off its feet: the body is a live physics ragdoll until ZombieBody stands it back up (EndRagdoll).</summary>
    public bool Ragdolled { get; private set; }
    /// <summary>Raised when a kick or blast sends it flying as a ragdoll (alive), with the launch velocity.</summary>
    public event System.Action<Vector3> Ragdolling;

    State state = State.Active;
    float stateUntil, nextAttack;
    bool vulnerable, isGrab, kneeling;
    int windupBeat;          // 0 raising, 1 coiled, 2 striking
    int legHits;
    float currentWindup = 1f;
    int hp;
    Vector3 spawnPos;
    Quaternion spawnRot;
    public Transform visual;
    bool customBody; // renderers are coloured by the body, not here
    readonly List<Transform> arms = new List<Transform>();
    Renderer[] rends;
    Color[] baseColors;
    Collider[] hitboxes;
    TargetHitbox skull;
    Vector3 skullAt; // the middle of the head, in its space
    float flash, tilt, fall, armAngle;
    RE4Player player;
    ZombieBody body;

    // ways in
    RE4Opening way;                        // the window to climb or barricade to break, just ahead (set by Steer)
    RE4Opening smashing;                   // the barricade this swing is aimed at (null: at the player)
    RE4Opening climbing;                   // the window it's halfway through
    bool atWay;                            // standing at `way`, ready to climb or swing
    bool clearWay;                         // nothing low (a wall, a counter, a window sill) between it and the player
    bool straightWay;                      // clearWay, and it can walk that way: neither is up on some stairs with a drop between them
    float climbT, climbTime, climbSide, climbFrom, climbTo, climbY0, climbY1;
    Vector3 slip;                          // still to slide, knocked off a sill
    /// <summary>How many can beat on one barricade at once.</summary>
    const int MaxSmashers = 4;
    /// <summary>The window it is climbing through, or null.</summary>
    public RE4Opening ClimbingThrough => climbing;
    public bool Climbing => climbing != null;
    public float ClimbProgress => climbing != null ? climbT : 0f;
    /// <summary>Winding up or swinging at a barricade, not at the player.</summary>
    public bool Smashing => smashing != null && (state == State.Windup || state == State.Recover);

    // brain
    Vector3 lastKnown, home, wanderGoal, stuckDir, progressPos;
    float lastSeen, searchUntil, nextThink, nextWander, nextJuke, jukeUntil, jukeSign = 1f, nextProgress, stuckUntil, flankAngle, circleSign = 1f, nextCircleFlip;
    bool seesPlayer, wantsMove;

    static readonly Color Telegraph = new Color(1f, 0.45f, 0.05f);
    static readonly Color ParryNow = new Color(1f, 0.96f, 0.86f);
    static readonly Color GrabColor = new Color(1f, 0.08f, 0.08f);
    static readonly Color OpenColor = new Color(1f, 0.9f, 0.2f);

    public static RE4Target Create(Vector3 pos, float yaw, bool chase, Color skin, Color clothes)
    {
        var root = new GameObject(chase ? "Villager" : "Dummy");
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        AddKinematicBody(root);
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
    public static RE4Target CreateZombie(Vector3 pos, float yaw, int variant, bool sprinter = false, bool flier = false)
    {
        var root = new GameObject("Zombie");
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        // (no root rigidbody: ZombieRagdoll puts a kinematic body on every hitbox bone)
        var t = root.AddComponent<RE4Target>();
        t.chasePlayer = true;
        t.customBody = true;
        t.flier = flier;
        t.visual = new GameObject("Visual").transform;
        t.visual.SetParent(root.transform, false);
        float timeOffset = t.SetupZombie(variant, sprinter);
        var rig = ZombieBuilder.Build(t.visual, t, variant);
        if (flier) root.AddComponent<ZombieWings>().Init(t, rig);
        t.body = root.AddComponent<ZombieBody>();
        t.body.Init(t, rig, timeOffset, variant);
        return t;
    }

    /// <summary>Per-variant zombie stats (flier must already be set). Returns the animation time offset.</summary>
    float SetupZombie(int variant, bool spr)
    {
        var rnd = new System.Random(variant * 7919 + 13);
        maxHealth = 8;
        knockdownTime = 3f; // long enough for the fall, a writhe on the ground and the climb back up
        moveSpeed = 0.9f * (0.75f + 0.3f * (float)rnd.NextDouble());
        turnRate = 120f;
        windupTime = 0.9f;
        attackCooldown = 2.2f;
        attackDamage = 20;
        grabChance = 0.35f;
        flyHeight = 5.5f;
        sprinter = spr;
        visual.localScale = Vector3.one * (0.95f + 0.1f * (float)rnd.NextDouble());
        if (spr)
        {
            moveSpeed = 4.9f + 0.4f * (float)rnd.NextDouble(); // just under your 5.5 m/s sprint
            turnRate = 320f;
            maxHealth = 5;
            windupTime = 0.6f;
            attackCooldown = 1.6f;
            grabChance = 0.15f;
            visual.localScale = Vector3.Scale(visual.localScale, new Vector3(0.9f, 1.03f, 0.9f)); // gaunt
        }
        if (flier)
        {
            maxHealth = 6;
            attackDamage = 25;
            windupTime = 1.3f;     // long, readable telegraph
            attackCooldown = 7f;   // dives are rare
            flySpeed = 3.8f;
            diveSpeed = 9.5f;
            maxDiveTime = 3f;
            turnRate = 240f;
            grabChance = 0f;
            orbitDir = rnd.NextDouble() < 0.5 ? 1f : -1f;
            flyHeight += (float)rnd.NextDouble() * 2f;
        }
        return (float)rnd.NextDouble() * 50f;
    }

    /// <summary>
    /// Reuses a pooled (deactivated) zombie as a fresh one: no rebuild, no allocation spike.
    /// The pooled zombie keeps its kind of body (flier or walker); sprinter and variant can change.
    /// </summary>
    public void ReviveAsZombie(Vector3 pos, float yaw, int variant, bool spr)
    {
        GetReady();
        var rot = Quaternion.Euler(0f, yaw, 0f);
        transform.SetPositionAndRotation(pos, rot);
        float timeOffset = SetupZombie(variant, spr);
        LastDamage = 0; LastHitKnockdown = false; LastDropKick = Vector3.zero; Ragdolled = Bowls = false;
        spawnPos = pos;
        spawnRot = rot;
        state = State.Active;
        fall = tilt = armAngle = flash = airVy = 0f;
        shove = Vector3.zero;
        hp = maxHealth;
        legHits = 0;
        kneeling = vulnerable = isGrab = diving = diveHit = false;
        IsFlying = false;
        Grounded = false;
        Crawling = false; armsLost = 0; // limbs grow back (ZombieGore.Regrow via body.Revive)
        attackRange = baseRange; attackReach = baseReach; canAttack = baseCanAttack; // speed and grab come from SetupZombie
        Tint = Color.clear;
        nextAttack = Time.time + Random.Range(0.5f, 2f);
        visual.localRotation = Quaternion.identity;
        if (hitboxes != null) foreach (var c in hitboxes) c.enabled = true;
        // brain
        Mind = huntsPlayer ? Awareness.Alert : Awareness.Unaware;
        seesPlayer = wantsMove = false;
        LeaveWays();
        home = wanderGoal = progressPos = lastKnown = pos;
        lastSeen = searchUntil = nextWander = nextJuke = jukeUntil = stuckUntil = nextCircleFlip = 0f;
        Marching = huntsPlayer && packPace > 0f; // (or a sprinter would shriek before it has taken a step)
        lag = nextStep = clearUntil = stoodUntil = 0f;
        nextThink = Time.time + Random.Range(0f, 0.2f);
        nextProgress = Time.time + 1f;
        if (body) body.Revive(variant, timeOffset);
        gameObject.SetActive(true);
    }

    // Kinematic so the bone hitboxes that move every frame aren't treated as (expensive to move) static colliders.
    static void AddKinematicBody(GameObject go)
    {
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.None;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    // stats as spawned, restored on respawn after losing limbs
    float baseMove, baseGrab, baseRange, baseReach;
    bool baseCanAttack;
    int armsLost;

    void Start() => GetReady();

    bool ready;
    static RE4Player thePlayer;            // found once, not by every zombie

    /// <summary>What Start does, once. A body built ahead of time for the pool is revived before its Start has ever run.</summary>
    void GetReady()
    {
        if (ready) return;
        ready = true;
        baseMove = moveSpeed; baseGrab = grabChance; baseRange = attackRange; baseReach = attackReach; baseCanAttack = canAttack;
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        if (!visual) visual = transform;
        rends = customBody ? new Renderer[0] : visual.GetComponentsInChildren<Renderer>();
        baseColors = new Color[rends.Length];
        for (int i = 0; i < rends.Length; i++) baseColors[i] = rends[i].material.color;
        hitboxes = visual.GetComponentsInChildren<Collider>(true); // (true: still switched off when it comes from the pool)
        foreach (var c in hitboxes)
            if (c.TryGetComponent<TargetHitbox>(out var box) && box.isHead) { skull = box; skullAt = c is SphereCollider s ? s.center : Vector3.zero; }
#if UNITY_2023_1_OR_NEWER
        if (!thePlayer) thePlayer = FindAnyObjectByType<RE4Player>();
#else
        if (!thePlayer) thePlayer = FindObjectOfType<RE4Player>();
#endif
        player = thePlayer;
        hp = maxHealth;
        nextAttack = Time.time + Random.Range(0.5f, 2f);
        home = wanderGoal = progressPos = transform.position;
        flankAngle = (Random.value < 0.5f ? -1f : 1f) * Random.Range(20f, 55f);
        circleSign = Random.value < 0.5f ? -1f : 1f;
        nextThink = Time.time + Random.Range(0f, 0.2f);
        Mind = huntsPlayer ? Awareness.Alert : Awareness.Unaware;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }
    static Vector3 Flat(Vector3 v, float y) { v.y = y; return v; }

    // ------------------------------------------------------------------ damage

    public void TakeHit(int damage, bool head, Vector3 dir, HitType type = HitType.Bullet, bool leg = false)
    {
        if (!IsAlive) return;
        hp -= damage;
        flash = 1f;
        Notice();
        LastDamage = damage; LastHitKnockdown = false; LastDropKick = Vector3.zero;
        LastHitStab = head && type == HitType.Knife;
        Damaged?.Invoke(head, dir);
        if (hp <= 0) { Die(); return; }
        if (state == State.Knockdown) return;

        Vector3 flat = Flat(dir);
        if (head)
        {
            Stagger(headStagger, true);
            Shove(flat * 0.35f);
        }
        else if (state != State.Windup && climbing == null) // super armor while winding up or climbing in: you need a headshot or a parry
        {
            if (leg && !Crawling && !IsKneeling && (legHits += damage >= 3 ? 2 : 1) >= legShotsToKneel)
            {
                legHits = 0;
                Stagger(kneelTime, true); // RE4-style: shot in the leg, drops to a knee, wide open
                kneeling = true;
                return;
            }
            if (state == State.Stagger) stateUntil = Mathf.Max(stateUntil, Time.time + flinchTime * 0.5f);
            else Stagger(flinchTime, false);
            Shove(flat * (type == HitType.Knife ? 0.12f : 0.08f));
        }
    }

    /// <summary>The knife is on its way: it stays stunned at least this long, so it can't recover under the blade.</summary>
    public void HoldOpen(float seconds)
    {
        if (CanBeStabbed) stateUntil = Mathf.Max(stateUntil, Time.time + seconds);
    }

    /// <summary>The knife goes into its head: dead on the spot, however healthy it was.</summary>
    public void StabHead(Vector3 dir)
    {
        if (!IsAlive) return;
        if (skull) HitLimb(skull, hp, dir, HeadPoint - dir * 0.1f); // leaves a wound where the blade went in
        TakeHit(hp, true, dir, HitType.Knife);
    }

    /// <summary>Called by the knife when this enemy's swing is parried.</summary>
    public void OnParried(bool perfect, Vector3 dirFromPlayer)
    {
        if (!IsAlive) return;
        Stagger(perfect ? perfectParryStagger : parryStagger, perfect);
        Shove(Flat(dirFromPlayer) * (perfect ? 0.6f : 0.3f));
        if (body) body.Parried(dirFromPlayer, perfect);
        flash = 0.6f;
    }

    // ---- being pushed: the body slides back over a few frames (its feet step to keep up) and stops at walls
    Vector3 shove;
    const float ShoveRate = 9f;
    float nextBump;

    /// <summary>Pushes it this far (metres, along the ground).</summary>
    public void Shove(Vector3 by) { by.y = 0f; shove = Vector3.ClampMagnitude(shove + by, 1f); }

    void TickShove(float dt)
    {
        if (slip.sqrMagnitude > 1e-5f)
        {
            Vector3 s = slip * (1f - Mathf.Exp(-ShoveRate * dt));
            slip -= s;
            transform.position += s;
        }
        if (climbing != null) shove = Vector3.zero;
        if (shove.sqrMagnitude < 1e-6f) return;
        Vector3 step = shove * (1f - Mathf.Exp(-ShoveRate * dt));
        shove -= step;
        float len = step.magnitude;
        if (WallHit(transform.position + Vector3.up * Knee, step / len, len + 0.35f) || BoardedOff(step / len, len + 0.35f)) shove = Vector3.zero;
        else transform.position += step;
    }

    /// <summary>A flying body crashed into it: knocked off balance, no damage.</summary>
    public void Bumped(Vector3 push)
    {
        if (!IsAlive || state == State.Knockdown || Flies || Time.time < nextBump) return;
        nextBump = Time.time + 1f;
        if (state != State.Stagger) Stagger(0.9f, false);
        Shove(Vector3.ClampMagnitude(push * 0.12f, 0.6f));
        if (body) body.Jolt(push, 1.2f);
    }

    /// <summary>Called by a point-blank blast or an explosion. force: 1 = just off its feet.</summary>
    public void Knockdown(Vector3 dir, int damage, float force = 1f)
    {
        if (!IsAlive) return;
        if (Ragdolled) { TakeHit(damage, false, dir, HitType.Kick); return; } // already flying: don't yank the root
        Vector3 flat = Flat(dir);
        if (customBody && !Flies && !Crawling) { DropKick(flat * (3.8f * force) + Vector3.up * (1.7f * force), damage); return; }
        hp -= damage;
        flash = 1f;
        Notice();
        LastDamage = damage; LastHitKnockdown = true; LastDropKick = Vector3.zero;
        Damaged?.Invoke(false, dir);
        if (hp <= 0) { Die(); return; } // a ragdoll gets launched instead of shoved
        if (Crawling) { Shove(flat * 0.6f); Stagger(headStagger, false); return; } // already on the ground
        LeaveWays();
        transform.position += flat * 1.2f;
        transform.rotation = Quaternion.LookRotation(-flat); // fall away from the player
        state = State.Knockdown;
        stateUntil = Time.time + knockdownTime;
        vulnerable = false;
        KnockedDown?.Invoke();
    }

    /// <summary>
    /// Drop kick, or anything else that takes it off its feet: the body flies as a live physics ragdoll (ZombieBody),
    /// then gets back up where it lands. Kills launch the corpse the same way. Fliers and simple bodies just get knocked down.
    /// <paramref name="bowl"/>: whoever it flies into is swept away too.
    /// </summary>
    public void DropKick(Vector3 launch, int damage, bool sweep = false, bool bowl = false)
    {
        if (!IsAlive) return;
        LastHitSweep = sweep;
        if (!customBody || Flies || Ragdolled) { Knockdown(launch, damage); return; }
        Bowls = bowl;
        hp -= damage;
        flash = 1f;
        Notice();
        LastDamage = damage; LastHitKnockdown = true; LastDropKick = launch;
        if (damage > 0) Damaged?.Invoke(false, launch); // (only swept along: no wound)
        if (hp <= 0) { Die(); return; } // ZombieBody launches the corpse with LastDropKick
        diving = false;
        kneeling = false;
        vulnerable = false;
        shove = Vector3.zero;
        LeaveWays();
        state = State.Knockdown;
        stateUntil = Time.time + 30f; // ZombieBody ends it (EndRagdoll) once the body settles
        Ragdolled = true;
        Ragdolling?.Invoke(launch);
    }

    /// <summary>Called by ZombieBody when the ragdoll has settled: the root moves to where the body lies and
    /// the knockdown carries on from lying on its back, getting up over <paramref name="getUpTime"/>.</summary>
    public void EndRagdoll(Vector3 rootPos, Vector3 forward, float getUpTime)
    {
        Ragdolled = Bowls = false;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-4f) forward = transform.forward;
        transform.SetPositionAndRotation(rootPos, Quaternion.LookRotation(forward.normalized));
        Vector3 p = transform.position;
        p.y = GroundY();
        transform.position = p;
        airVy = 0f;
        stateUntil = Time.time + getUpTime;
    }

    /// <summary>Flash grenade: stunned and wide open for the given time, even mid-windup.
    /// Like any stagger, a flier caught in it falls out of the air.</summary>
    public void Blind(float seconds)
    {
        if (!IsAlive || state == State.Knockdown) return;
        Stagger(seconds, true);
        flash = 1f;
    }

    /// <summary>Shotgun-style stagger: ignores windup super armor and leaves the enemy wide open.</summary>
    public void HeavyStagger(Vector3 dir)
    {
        if (!IsAlive || state == State.Knockdown) return;
        Stagger(headStagger, true);
        Shove(Flat(dir) * 0.4f);
        if (body) body.Jolt(dir, 1f);
    }

    /// <summary>A leg was shot off: collapse, then crawl (slowly) for the rest of its life.</summary>
    public void LoseLeg()
    {
        if (!IsAlive || Crawling || Flies) return;
        Crawling = true;
        moveSpeed = sprinter ? 0.9f : 0.4f;
        grabChance = 0f;
        attackRange = 1.5f;
        attackReach = 2f;
        legHits = 0;
        if (!Ragdolled) Stagger(1.2f, false);
    }

    /// <summary>An arm was shot off: no more two-handed grabs; with both gone it can't attack at all.</summary>
    public void LoseArm(int side)
    {
        if (!IsAlive) return;
        armsLost |= side > 0 ? 1 : 2;
        grabChance = 0f;
        if (armsLost == 3) canAttack = false;
        if (Flies)
        {
            // a wing went with the arm: tumble out of the sky (the flier fall code drops it), then walk
            Grounded = true;
            IsFlying = false;
            attackCooldown = 2.5f;
            windupTime = 0.9f;
            Stagger(1.6f, false);
            return;
        }
        if (state == State.Windup) { state = State.Active; nextAttack = Time.time + 1f; } // the swing is interrupted
    }

    void Stagger(float time, bool open)
    {
        if (climbing != null) FallOffSill();
        diving = false;
        smashing = null;
        state = State.Stagger;
        stateUntil = Time.time + time;
        vulnerable = open;
        kneeling = false;
    }

    void Die()
    {
        LeaveWays();
        Ragdolled = false;
        state = State.Dead;
        diving = false;
        stateUntil = Time.time + respawnDelay;
        vulnerable = false;
        foreach (var c in hitboxes) c.enabled = false;
        Died?.Invoke(this);
        AnyDied?.Invoke(this);
    }

    /// <summary>Off the street and back to the pool: a corpse whose time is up, or one that was left behind with nobody looking.</summary>
    public void Recycle()
    {
        if (Expired == null) { Destroy(gameObject); return; }
        LeaveWays();
        gameObject.SetActive(false);
        Expired(this);
    }

    void Respawn()
    {
        state = State.Active;
        Ragdolled = Bowls = false;
        LastDropKick = Vector3.zero;
        fall = tilt = armAngle = 0f;
        shove = Vector3.zero;
        LeaveWays();
        hp = maxHealth;
        legHits = 0;
        kneeling = false;
        Crawling = false; Grounded = false; armsLost = 0;
        moveSpeed = baseMove; grabChance = baseGrab; attackRange = baseRange; attackReach = baseReach; canAttack = baseCanAttack;
        nextAttack = Time.time + 1.5f;
        transform.SetPositionAndRotation(spawnPos, spawnRot);
        foreach (var c in hitboxes) c.enabled = true;
        Mind = huntsPlayer ? Awareness.Alert : Awareness.Unaware;
        home = wanderGoal = progressPos = spawnPos;
    }

    // ------------------------------------------------------------------ senses

    /// <summary>A loud sound at pos (gunshot etc.): enemies within radius go to investigate.</summary>
    public static void MakeNoise(Vector3 pos, float radius)
    {
        noiseList.Clear();
        noiseList.AddRange(All); // copy: hearing can't change All, but stay safe if it ever does
        foreach (var t in noiseList) t.Hear(pos, radius);
    }
    static readonly List<RE4Target> noiseList = new List<RE4Target>();

    void Hear(Vector3 pos, float radius)
    {
        if (!IsAlive || !chasePlayer) return;
        radius *= hearingMultiplier;
        if ((pos - transform.position).sqrMagnitude > radius * radius) return;
        if (Mind == Awareness.Alert) { if (!seesPlayer) lastKnown = pos; return; }
        Investigate(pos, 6f);
    }

    void Investigate(Vector3 pos, float extraTime)
    {
        if (Mind == Awareness.Alert) return;
        Mind = Awareness.Searching;
        lastKnown = pos;
        searchUntil = Time.time + memoryTime + extraTime;
    }

    /// <summary>Spots the player; a groan brings nearby unaware enemies over to look.</summary>
    void Notice()
    {
        if (!player || !chasePlayer) return;
        bool was = Mind == Awareness.Alert;
        Mind = Awareness.Alert;
        lastKnown = player.transform.position;
        lastSeen = Time.time;
        if (was) return;
        Noticed?.Invoke();
        foreach (var t in All)
            if (t != this && t.Mind == Awareness.Unaware && (t.transform.position - transform.position).sqrMagnitude < 14f * 14f)
                t.Investigate(lastKnown, 4f);
    }

    bool CanSee(float dist)
    {
        if (dist < 1.8f) return true; // bumped into
        float range = aggroRange * (player.IsCrouching ? crouchSightFactor : 1f) * (Mind == Awareness.Unaware ? 1f : 1.5f);
        if (dist > range) return false;
        Vector3 eye = transform.position + Vector3.up * 1.6f;
        Vector3 tgt = player.transform.position + Vector3.up * (player.IsCrouching ? 0.9f : 1.5f);
        Vector3 d = tgt - eye;
        if (dist > 2.5f && Vector3.Angle(transform.forward, new Vector3(d.x, 0f, d.z)) > sightFov * 0.5f) return false;
        return !Occluded(eye, tgt);
    }

    /// <summary>A wall stands between two points.</summary>
    public static bool Occluded(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; float len = d.magnitude;
        return WallHit(a, d / len, len);
    }

    static readonly RaycastHit[] RayBuf = new RaycastHit[32];

    /// <summary>True if anything but an enemy body part lies on the ray (no allocations).</summary>
    static bool WallHit(Vector3 from, Vector3 dir, float len)
    {
        int n = Physics.RaycastNonAlloc(from, dir, RayBuf, len, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!RayBuf[i].collider.TryGetComponent<TargetHitbox>(out _)) return true;
        return false;
    }

    void Think(float dist)
    {
        seesPlayer = CanSee(dist);
        clearWay = dist < 9f && !Occluded(transform.position + Vector3.up * 0.6f, Flat(player.transform.position, transform.position.y + 0.6f))
                   && RE4Opening.Between(transform.position, player.transform.position) == null;
        // One of us part-way up some stairs: a clear view isn't a way there (it can be in under them, or off the side)
        straightWay = clearWay && (LevelWithPlayer() || ZombieNav.StraightToPlayer(transform.position));
        if (huntsPlayer || seesPlayer) { Notice(); return; }
        if (player.IsSprinting && dist < 9f) Hear(player.transform.position, 9f); // heavy footsteps
        if (Mind == Awareness.Alert && Time.time - lastSeen > memoryTime)
        {
            Mind = Awareness.Searching;            // lost you: go check where you were last
            searchUntil = Time.time + 8f;
        }
        else if (Mind == Awareness.Searching && Time.time > searchUntil)
        {
            Mind = Awareness.Unaware;              // gave up: loiter here
            home = wanderGoal = transform.position;
        }
    }

    static int attackersFrame = -1, attackersCount;

    /// <summary>Enemies winding up or swinging. Counted once per frame, then kept current as attacks start.</summary>
    static int ActiveAttackers()
    {
        if (attackersFrame != Time.frameCount)
        {
            attackersFrame = Time.frameCount;
            attackersCount = 0;
            foreach (var t in All) if ((t.state == State.Windup || t.state == State.Recover) && t.smashing == null) attackersCount++;
        }
        return attackersCount;
    }

    /// <summary>Nothing between it and the player to stop a swing: a wall, or boards across a door or window.</summary>
    bool CanTouchPlayer()
    {
        Vector3 pos = transform.position, to = player.transform.position;
        float from = Crawling ? 0.5f : 1.3f;
        return RE4Opening.Between(pos, to) == null && !Occluded(pos + Vector3.up * from, to + Vector3.up * (player.IsCrouching || Crawling ? 0.6f : 1.2f));
    }

    static int Smashers(RE4Opening o)
    {
        int n = 0;
        foreach (var t in All) if (t.smashing == o && t.IsAlive) n++;
        return n;
    }

    // ------------------------------------------------------------------ steering

    /// <summary>Works out where to walk this frame. Returns a flat direction (may be zero), its speed and what to face.</summary>
    Vector3 Steer(Vector3 toP, float dist, float now, out float speed, out Vector3 face)
    {
        speed = moveSpeed;
        face = Vector3.zero;
        Vector3 dir = Vector3.zero;
        Vector3 pos = transform.position;
        way = null;
        atWay = false;
        Marching = packPace > 0f && Mind == Awareness.Alert && !Crawling && dist > BreakRanks;
        if (Marching) speed = packPace;

        if (Mind == Awareness.Alert)
        {
            // routable: there's a way to walk to the player (up the stairs, if they're on a roof that has them);
            // reachable: they're right here on our level, close enough to go straight for them.
            bool routable = ZombieNav.CanReachPlayer(pos);
            bool reachable = routable && SameLevel();
            bool direct = seesPlayer && straightWay && dist < 9f && reachable;
            bool room = LevelWithPlayer(); // to spread out: on the stairs they queue
            bool atGoal = false;
            if (direct)
            {
                dir = toP.normalized;
                if (dist > 3.5f && room)
                {
                    // flank: curve in toward a spot beside the player instead of walking up the barrel
                    Vector3 spot = player.transform.position + Quaternion.Euler(0f, flankAngle, 0f) * (-toP.normalized) * Mathf.Min(dist * 0.6f, 4f);
                    Vector3 d = spot - pos; d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) dir = d.normalized;
                }
            }
            else
            {
                dir = ZombieNav.FlowDir(pos, out atGoal, out way);
                if (way != null) dir = ToWay(pos, out face);
                else if (dir == Vector3.zero && !atGoal) dir = toP.normalized; // no grid yet / off-grid: head straight over
            }

            if (!routable && way == null && (atGoal || dist < 4f))
            {
                // you're up on a roof: crowd underneath, shuffle about and look up at you
                dir = Quaternion.Euler(0f, 90f * circleSign, 0f) * toP.normalized * 0.3f;
                speed *= 0.3f;
                face = toP;
            }
            else if (direct && dist <= 3.5f)
            {
                face = toP;
                bool myTurn = ActiveAttackers() < MaxAttackers && now >= nextAttack - 0.4f;
                if (!myTurn && room)
                {
                    // wait for a turn: hold at arm's length and circle, so they surround you instead of queueing
                    if (now >= nextCircleFlip) { nextCircleFlip = now + Random.Range(2.5f, 6f); if (Random.value < 0.4f) circleSign = -circleSign; }
                    Vector3 r = toP.normalized, tang = Vector3.Cross(Vector3.up, r) * circleSign;
                    dir = r * Mathf.Clamp(dist - circleRadius, -1f, 1f) + tang * 0.6f;
                    speed *= 0.6f;
                }
            }

            // you're aiming at my head from range: juke sideways
            if (dodgesAim && !sprinter && seesPlayer && dist > 5f && dist < 30f && player.IsAiming && player.Cam)
            {
                var cam = player.Cam.transform;
                Vector3 head = pos + Vector3.up * 1.65f;
                if (now >= nextJuke && Vector3.Angle(cam.forward, head - cam.position) < 3.5f)
                {
                    jukeUntil = now + Random.Range(0.4f, 0.65f);
                    nextJuke = now + Random.Range(1.6f, 3.4f);
                    jukeSign = Random.value < 0.5f ? -1f : 1f;
                }
            }
            if (now < jukeUntil)
            {
                dir = dir.normalized * 0.4f + Vector3.Cross(Vector3.up, toP.normalized) * jukeSign * 1.6f;
                if (Marching) speed = moveSpeed;
                speed *= 1.7f;
                face = toP;
            }
        }
        else if (Mind == Awareness.Searching)
        {
            Vector3 toK = lastKnown - pos; toK.y = 0f;
            if (toK.magnitude > 1.5f)
            {
                bool nearPlayer = player && (lastKnown - player.transform.position).sqrMagnitude < 36f;
                dir = nearPlayer ? ZombieNav.FlowDir(pos, out _, out way) : Vector3.zero;
                if (way != null) dir = ToWay(pos, out face);
                else if (dir == Vector3.zero) dir = toK.normalized;
                speed *= 0.8f;
            }
            else
            {
                home = lastKnown;           // got there, nothing: poke around
                dir = Wander(now, pos, out speed);
            }
        }
        else dir = Wander(now, pos, out speed);

        // keep a little personal space so a crowd spreads out (spatial hash: O(n), not O(n²))
        dir += Separation(pos) * (atWay ? 0.8f : 2.5f);

        // stuck on something the grid didn't know about: try another way for a moment
        wantsMove = dir.sqrMagnitude > 0.01f && speed > 0.1f;
        if (now >= nextProgress)
        {
            float moved = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(progressPos.x, 0f, progressPos.z));
            if (wantsMove && !atWay && moved < 0.2f && now > stuckUntil + 1f)
            {
                stuckUntil = now + 0.7f;
                stuckDir = Quaternion.Euler(0f, (Random.value < 0.5f ? -1f : 1f) * Random.Range(60f, 110f), 0f) * dir.normalized;
            }
            progressPos = pos;
            nextProgress = now + 1f;
        }
        if (now < stuckUntil) dir = stuckDir;

        return dir;
    }

    // ------------------------------------------------------------------ windows and barricades

    /// <summary>
    /// Walk up to the opening ahead (<see cref="way"/>) and face it. Once there: zero, and <see cref="atWay"/> is set
    /// (the climb or the first blow starts from Update).
    /// </summary>
    Vector3 ToWay(Vector3 pos, out Vector3 face)
    {
        face = Vector3.zero;
        float depth = way.Depth(pos), sign = depth < 0f ? -1f : 1f, half = Mathf.Max(0f, way.Width * 0.5f - 0.45f);
        float side = Mathf.Clamp(way.Side(pos), -half, half), stand = way.Wall * 0.5f + (way.Blocked ? 0.7f : 0.55f);
        Vector3 to = way.At(side, sign * stand, 0f) - pos;
        to.y = 0f;
        float d = to.magnitude;
        if (d < 1.2f) face = way.In * -sign;
        atWay = Mathf.Abs(depth) < stand + 0.3f && Mathf.Abs(way.Side(pos) - side) < 0.25f;
        return atWay || d < 0.05f ? Vector3.zero : to / d;
    }

    /// <summary>At a window: start through it if nobody is in the way. At a barricade: start a swing at it.</summary>
    void UseWay(float now)
    {
        float depth = way.Depth(transform.position), sign = depth < 0f ? -1f : 1f;
        if (Vector3.Angle(transform.forward, way.In * -sign) > 35f) return;
        if (way.Blocked)
        {
            if (now < nextAttack || Smashers(way) >= MaxSmashers || !ZombieNav.UpToDate) return; // (just boarded up: is there another way in?)
            smashing = way;
            BeginWindup(false, now);
            return;
        }
        if (!way.Window) return;
        float half = Mathf.Max(0f, way.Width * 0.5f - 0.45f), side = Mathf.Clamp(way.Side(transform.position), -half, half);
        if (!way.RoomAt(side)) return;
        climbing = way;
        climbing.Climb(this);
        climbT = 0f;
        climbTime = Crawling ? 2.8f : sprinter ? 0.95f : 1.9f;
        climbSide = way.Side(transform.position);
        climbFrom = depth;
        climbTo = -sign * (way.Wall * 0.5f + 0.6f);
        climbY0 = transform.position.y;
        climbY1 = Footing(way.At(side, climbTo, 0.35f), climbY0);
        smashing = null;
    }

    /// <summary>The ground under a point just above a window sill (or <paramref name="fallback"/>).</summary>
    static float Footing(Vector3 from, float fallback)
    {
        float best = float.NegativeInfinity;
        int n = Physics.RaycastNonAlloc(from, Vector3.down, RayBuf, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!RayBuf[i].collider.TryGetComponent<TargetHitbox>(out _) && RayBuf[i].point.y > best) best = RayBuf[i].point.y;
        return float.IsNegativeInfinity(best) ? fallback : best;
    }

    static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

    /// <summary>Hands on the sill, up onto it, through, and down the other side (ZombieBody does the limbs).</summary>
    void TickClimb(float dt)
    {
        var o = climbing;
        climbT = Mathf.Min(1f, climbT + dt / climbTime);
        float t = climbT, sign = climbFrom < 0f ? -1f : 1f, edge = o.Wall * 0.5f + 0.1f, half = Mathf.Max(0f, o.Width * 0.5f - 0.45f);
        // In to the wall while the feet come up, across the sill, then away from it on the way down
        float depth = Mathf.Lerp(climbFrom, sign * edge, Ease(0.08f, 0.42f, t));
        depth = Mathf.Lerp(depth, -sign * edge, Ease(0.42f, 0.68f, t));
        depth = Mathf.Lerp(depth, climbTo, Ease(0.68f, 1f, t));
        float y = Mathf.Lerp(climbY0, o.Foot.y + 0.02f, Ease(0.12f, 0.42f, t));
        y = Mathf.Lerp(y, climbY1, Mathf.Pow(Mathf.InverseLerp(0.66f, 0.95f, t), 1.6f));
        Vector3 p = o.At(Mathf.Lerp(climbSide, Mathf.Clamp(climbSide, -half, half), Ease(0f, 0.3f, t)), depth, 0f);
        p.y = y;
        transform.position = p;
        Turn(o.In * -sign, turnRate * 2f);
        if (t < 1f) return;
        climbing = null;
        airVy = 0f;
        progressPos = p;
        nextProgress = Time.time + 1f;
        nextAttack = Mathf.Max(nextAttack, Time.time + 0.4f); // finding its feet
    }

    /// <summary>Hit hard halfway through a window: it comes down on whichever side it was still on.</summary>
    void FallOffSill()
    {
        float depth = climbing.Depth(transform.position), sign = climbT < 0.55f ? (climbFrom < 0f ? -1f : 1f) : (climbTo < 0f ? -1f : 1f);
        slip = climbing.In * (sign * (climbing.Wall * 0.5f + 0.45f) - depth);
        climbing = null;
        airVy = 0f;
    }

    void LeaveWays()
    {
        way = smashing = climbing = null;
        atWay = clearWay = straightWay = false;
        slip = Vector3.zero;
    }

    /// <summary>A barricade stands across that step (shots go between the boards, so rays can miss it).</summary>
    bool BoardedOff(Vector3 dir, float len) =>
        RE4Opening.AnyBlocked && RE4Opening.Between(transform.position, transform.position + dir * len) != null;

    Vector3 Wander(float now, Vector3 pos, out float speed)
    {
        speed = moveSpeed * 0.35f;
        if (now >= nextWander)
        {
            nextWander = now + Random.Range(4f, 9f);
            Vector2 r = Random.insideUnitCircle * 4f;
            wanderGoal = home + new Vector3(r.x, 0f, r.y);
        }
        Vector3 d = wanderGoal - pos; d.y = 0f;
        return d.magnitude > 0.6f ? d.normalized : Vector3.zero;
    }

    // ------------------------------------------------------------------ AI

    void Turn(Vector3 dir, float degPerSec)
    {
        if (dir.sqrMagnitude < 1e-4f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degPerSec * stepTime);
    }

    // ------------------------------------------------------------------ crowd separation
    // A spatial hash (1 m cells, rebuilt once per frame) so each zombie only checks its neighbours.
    const float SepRadius = 0.9f;
    static readonly Dictionary<int, List<RE4Target>> grid = new Dictionary<int, List<RE4Target>>();
    static int gridFrame = -1;

    static int CellKey(int x, int z) => x * 73856093 ^ z * 19349663;

    static void BuildGrid()
    {
        if (gridFrame == Time.frameCount) return;
        gridFrame = Time.frameCount;
        if (grid.Count > 4096) grid.Clear(); // keep the table from growing as the horde roams
        foreach (var l in grid.Values) l.Clear();
        foreach (var t in All)
        {
            if (!t.IsAlive || t.IsFlying) continue;
            Vector3 p = t.transform.position;
            int k = CellKey(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
            if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<RE4Target>();
            l.Add(t);
        }
    }

    /// <summary>Sum of pushes away from nearby enemies (and the trader): each (0.9 m - distance) along the direction away.</summary>
    Vector3 Separation(Vector3 p)
    {
        BuildGrid();
        Vector3 push = RE4Trader.KeepOff(p);
        int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.z);
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!grid.TryGetValue(CellKey(cx + dx, cz + dz), out var l)) continue;
                for (int i = 0; i < l.Count; i++)
                {
                    var o = l[i];
                    if (o == this) continue;
                    Vector3 d = p - o.transform.position; d.y = 0f;
                    float m = d.magnitude;
                    if (m < SepRadius && m > 1e-3f) push += d / m * (SepRadius - m);
                }
            }
        return push;
    }

    const float Knee = ZombieNav.Knee;

    static readonly float[] StepAngles = { 0f, 45f, -45f, 90f, -90f };

    /// <summary>Walk forward, sliding around walls instead of through them (no navmesh in the demo).</summary>
    void StepAround(Vector3 forward, float distance)
    {
        foreach (float angle in StepAngles)
        {
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward;
            if (Blocked(dir, distance)) continue;
            transform.position += dir * (distance * (angle == 0f ? 1f : 0.8f));
            return;
        }
    }

    // The last look ahead that found nothing: good for the next few centimetres that way
    Vector3 clearFrom, clearDir;
    float clearUntil;

    bool Blocked(Vector3 dir, float distance)
    {
        if (BoardedOff(dir, Mathf.Max(0.5f, distance + 0.2f))) return true;
        Vector3 pos = transform.position;
        if (Time.time < clearUntil && Vector3.Dot(dir, clearDir) > 0.99f && (pos - clearFrom).sqrMagnitude < 0.15f * 0.15f) return false;
        clearUntil = 0f;
        if (WallHit(pos + Vector3.up * Knee, dir, Mathf.Max(0.7f, distance + 0.4f))) return true; // a wall, not an enemy body part
        clearFrom = pos;
        clearDir = dir;
        clearUntil = Time.time + 0.1f;
        return false;
    }

    /// <summary>Can't hit a player standing on a rooftop.</summary>
    bool SameLevel() => player && Mathf.Abs(player.transform.position.y - transform.position.y) < 1.2f;
    /// <summary>On the same floor, near enough: not one of us part-way up some stairs.</summary>
    bool LevelWithPlayer() => player && Mathf.Abs(player.transform.position.y - transform.position.y) < 0.5f;

    void BeginWindup(bool grab, float now)
    {
        state = State.Windup;
        isGrab = grab;
        currentWindup = grab ? grabWindupTime : windupTime;
        stateUntil = now + currentWindup;
        windupBeat = 0;
        SwingSide = 0;
    }

    /// <summary>Announces the windup's beats, each once and in order.</summary>
    void Beat(int upTo)
    {
        if (windupBeat < 1 && upTo >= 1) { windupBeat = 1; if (smashing == null) Coiled?.Invoke(isGrab); } // (the warning is for you, not for a barricade)
        if (windupBeat < 2 && upTo >= 2) { windupBeat = 2; Striking?.Invoke(isGrab); }
    }

    void Strike(Vector3 toPlayer, float dist)
    {
        if (Flies) { StartDive(); return; }
        Beat(2); // (if a slow frame skipped it)
        state = State.Recover;
        stateUntil = Time.time + recoverTime;
        if (smashing != null)
        {
            armAngle = 35f;
            nextAttack = Time.time + recoverTime + 0.15f; // nothing to be wary of: keeps at it
            if (smashing.Blocked) smashing.Barricade.Hit(1, transform.position);
            return;
        }
        nextAttack = Time.time + attackCooldown;
        if (isGrab)
        {
            armAngle = 0f; // lunge with arms out
            Shove(transform.forward * 0.5f);
            if (player && dist <= attackReach + 0.5f && SameLevel() && Vector3.Angle(transform.forward, toPlayer) < 60f && CanTouchPlayer())
            {
                var r = player.ReceiveAttack(this, grabDamage, blockable: false, dodgeable: true);
                if (r == RE4Player.AttackResult.Dodged) stateUntil = Time.time + whiffRecoverTime; // whiffed, off balance
            }
        }
        else
        {
            armAngle = 35f; // snap the arms down: the swing
            if (player && dist <= attackReach && SameLevel() && Vector3.Angle(transform.forward, toPlayer) < 60f && CanTouchPlayer())
                player.ReceiveAttack(this, attackDamage); // may call OnParried and change our state
        }
    }

    // ------------------------------------------------------------------ how often
    // Most of a big horde is far away most of the time. Out there it thinks, walks and is posed (ZombieBody) 30 or 15
    // times a second instead of every frame, in longer steps, and not all on the same frame.
    const float CloseBy = 7f, FullRate = 15f, HalfRate = 35f; // metres: every frame seen or not, every frame if seen, 30 times a second
    float lag, nextStep, lastEvery, stepTime;
    /// <summary>It thought and moved this frame. (If not, there's nothing new to pose.)</summary>
    public bool Stepped { get; private set; } = true;

    static int zoomFrame = -1;
    static float zoom = 1f;
    /// <summary>How much nearer the view brings things: 1 from the hip, less through a scope.</summary>
    public static float Zoom
    {
        get
        {
            if (zoomFrame == Time.frameCount) return zoom;
            zoomFrame = Time.frameCount;
            var p = thePlayer;
            return zoom = p && p.Cam ? Mathf.Min(1f, Mathf.Tan(p.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(p.hipFov * 0.5f * Mathf.Deg2Rad)) : 1f;
        }
    }

    /// <summary>Seconds between steps for one this far off (squared), 0 for every frame.</summary>
    float StepEvery(float sqrDist)
    {
        if (!customBody || flier || state != State.Active || climbing != null) return 0f;
        if (sqrDist < CloseBy * CloseBy) return 0f;
        bool seen = body && body.Visible;
        if (seen) sqrDist *= Zoom * Zoom;
        return seen && sqrDist < FullRate * FullRate ? 0f : sqrDist < HalfRate * HalfRate ? 0.03f : 0.06f;
    }

    void Update()
    {
        float now = Time.time;
        Vector3 toP = Vector3.zero;
        float dist = float.MaxValue, every = 0f;
        lag += Time.deltaTime;
        if (player)
        {
            toP = player.transform.position - transform.position;
            every = StepEvery(toP.sqrMagnitude);
            Stepped = every <= 0f || now >= nextStep;
            if (!Stepped) return;
            toP.y = 0f;
            dist = toP.magnitude;
        }
        nextStep = now + (lastEvery > 0f ? every : every * Random.value); // (just gone far: not in step with everyone else)
        lastEvery = every;
        float dt = stepTime = lag;
        lag = 0f;

        float armTarget = 0f, fallTarget = 0f, tiltTarget = 0f, sway = 0f;
        Color tint = Color.clear;

        if (flier) groundY = GroundY();

        switch (state)
        {
            case State.Active:
                if (Flies) { FlyActive(now, dt, toP, dist); break; }
                smashing = null;
                if (climbing != null) { TickClimb(dt); break; }
                if (chasePlayer && player)
                {
                    ZombieNav.Tick(player.transform.position);
                    if (now >= nextThink) { nextThink = now + Random.Range(0.15f, 0.25f) * (dist < FullRate ? 1f : dist < HalfRate ? 2f : 4f); Think(dist); }

                    Vector3 dir = Steer(toP, dist, now, out float speed, out Vector3 face);
                    if (sprinter && dist < 3.5f) speed *= 0.45f; // ease off close in so they don't overshoot and orbit you
                    Vector3 look = face != Vector3.zero ? face : dir;
                    if (look.sqrMagnitude > 1e-4f) Turn(look, Mind == Awareness.Unaware ? turnRate * 0.5f : turnRate);
                    if (dir.sqrMagnitude > 1e-4f)
                    {
                        float m = Mathf.Min(dir.magnitude, 1f);
                        dir.Normalize();
                        // walking where it faces is full speed; shuffling sideways or back is slower
                        if (face == Vector3.zero) speed *= Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(Vector3.Dot(transform.forward, dir)));
                        bool holdingOff = Mind == Awareness.Alert && dist <= stopDistance && clearWay && SameLevel(); // (not from the floor above or below you)
                        if (!holdingOff || Vector3.Dot(dir, toP) < 0f) StepAround(dir, speed * m * dt);
                        sway = Mathf.Sin(now * 3f + spawnPos.x) * 4f;
                    }

                    if (canAttack && Mind == Awareness.Alert && dist < attackRange && now >= nextAttack && SameLevel()
                        && Vector3.Angle(transform.forward, toP) < 30f && ActiveAttackers() < MaxAttackers && CanTouchPlayer())
                    {
                        attackersCount++;
                        BeginWindup(Random.value < grabChance, now);
                    }
                    else if (atWay) UseWay(now);
                }
                break;

            case State.Windup:
            {
                if (smashing != null) Turn(smashing.In * (smashing.Depth(transform.position) < 0f ? 1f : -1f), 60f);
                else Turn(toP, 60f);
                float left = stateUntil - now, lead = Flies ? 0.25f : StrikeLead;
                float p = 1f - left / currentWindup, blow = Mathf.SmoothStep(0f, 1f, 1f - left / lead);
                float build = 0.7f * Mathf.SmoothStep(0f, 1f, p * 2.2f);   // up early, so there is time to see which it is
                if (!Flies && left <= lead + CoilTime) Beat(left <= lead ? 2 : 1);
                if (isGrab)
                {
                    // Arms reach out low, red glow; prompt to dodge near the end. Never the white flash: it can't be parried.
                    armAngle = Mathf.Lerp(0f, -15f, Mathf.SmoothStep(0f, 1f, p));
                    tint = GrabColor;
                    tint.a = left <= lead ? 1f : left <= dodgePromptWindow ? 0.8f + 0.2f * Mathf.Sin(now * 30f) : build;
                }
                else
                {
                    // Orange builds up, then the flash: exactly as long as a press makes a perfect parry
                    armAngle = Mathf.Lerp(Mathf.Lerp(0f, -110f, Mathf.SmoothStep(0f, 1f, p * 1.4f)), 35f, Flies ? 0f : blow);
                    tint = left <= lead ? Color.Lerp(ParryNow, Telegraph, 0.35f * (1f - left / lead)) : Telegraph;
                    tint.a = smashing != null ? 0f : left <= lead ? 1f : build; // (hammering at a barricade: nothing to parry)
                }
                armTarget = armAngle;
                if (now >= stateUntil) Strike(toP, dist);
                break;
            }

            case State.Recover:
                if (Flies) { FlyRecover(now, dt, ref tiltTarget); break; }
                if (now >= stateUntil) state = State.Active;
                break;

            case State.Stagger:
                tiltTarget = Crawling ? 0f : kneeling ? -8f : vulnerable ? 28f : 10f;
                if (vulnerable)
                {
                    armTarget = -40f;
                    sway = kneeling ? 0f : Mathf.Sin(now * 3f + spawnPos.x) * 6f; // slow dazed rock, not a shiver
                    tint = OpenColor;
                    tint.a = 0.25f + 0.2f * Mathf.Sin(now * 4f);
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
                    else Recycle();
                }
                break;
        }

        if (state != State.Dead && !Ragdolled) TickShove(dt);

        // Fliers drop out of the sky when staggered, kicked or killed.
        if (flier)
        {
            bool falls = (Grounded && state != State.Dead) || state == State.Stagger || state == State.Knockdown || (state == State.Dead && !customBody); // a dead zombie body ragdolls down on its own
            Vector3 pos = transform.position;
            if (falls && pos.y > groundY + 0.01f)
            {
                airVy -= 20f * dt;
                pos.y = Mathf.Max(groundY, pos.y + airVy * dt);
                transform.position = pos;
            }
            else airVy = 0f;
            IsFlying = !falls && pos.y > groundY + 0.3f;
        }
        else if (state != State.Dead && !Ragdolled && climbing == null) FollowGround(dt); // (a ragdoll's root must stay put)

        // ---- visuals ----
        if (state != State.Windup) armAngle = Mathf.Lerp(armAngle, armTarget, 1f - Mathf.Exp(-8f * dt));
        foreach (var a in arms) a.localRotation = Quaternion.Euler(armAngle, 0f, 0f);

        fall = Mathf.MoveTowards(fall, fallTarget, dt / (fallTarget > fall ? 0.45f : 0.6f));
        tilt = Mathf.Lerp(tilt, tiltTarget, 1f - Mathf.Exp((state == State.Stagger ? -5f : -12f) * dt));
        // Custom bodies animate their own fall (ZombieBody) and ragdoll on death: leave the visual alone.
        if (!customBody) visual.localRotation = Quaternion.Euler(-85f * fall - tilt, 0f, sway);
        else if (flier && state != State.Dead && !Ragdolled) visual.localRotation = Quaternion.Euler(-tilt, 0f, sway); // (walkers lean from the hips, feet planted)

        flash = Mathf.MoveTowards(flash, 0f, dt * 6f);
        Tint = tint;
        for (int i = 0; i < rends.Length; i++)
        {
            Color c = Color.Lerp(baseColors[i], tint, tint.a);
            rends[i].material.color = Color.Lerp(c, Color.white, flash);
        }
    }
    // ------------------------------------------------------------------ Flier AI

    Vector3 PlayerChest => player.transform.position + Vector3.up * 1.2f;
    Vector3 Body => transform.position + Vector3.up * 1f;

    /// <summary>Highest non-enemy surface below us (ground or a roof).</summary>
    float GroundY()
    {
        float best = float.NegativeInfinity;
        int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * Knee, Vector3.down, RayBuf, 120f, ~(1 << 2),
                                        QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!RayBuf[i].collider.TryGetComponent<TargetHitbox>(out _) && RayBuf[i].point.y > best) { best = RayBuf[i].point.y; onFlat = RayBuf[i].normal.y > 0.999f; }
        return float.IsNegativeInfinity(best) ? 0f : best;
    }

    /// <summary>Walkers ride the surface under them (kerbs, pavement, ramps) instead of staying at y = 0 with
    /// their feet sunk into anything raised. Steps up to knee height snap; drops fall with gravity.</summary>
    void FollowGround(float dt)
    {
        Vector3 pos = transform.position;
        // On the flat, the ground is where it was a few centimetres ago: no need to feel for it every frame
        if (onFlat && Time.time < stoodUntil && (pos - stoodAt).sqrMagnitude < 0.08f * 0.08f && Mathf.Abs(pos.y - stoodAt.y) < 0.001f) return;
        float g = GroundY();
        if (pos.y > g + 0.02f)
        {
            airVy -= 20f * dt;
            pos.y = Mathf.Max(g, pos.y + airVy * dt);
        }
        else { airVy = 0f; pos.y = g; stoodAt = pos; stoodUntil = Time.time + 0.25f; }
        transform.position = pos;
    }
    bool onFlat;
    Vector3 stoodAt;
    float stoodUntil;

    bool FlyBlocked(Vector3 dir, float distance)
    {
        return WallHit(Body, dir, distance);
    }

    bool CanSeePlayer()
    {
        Vector3 d = PlayerChest - Body;
        return !FlyBlocked(d.normalized, d.magnitude - 0.5f);
    }

    void FlyTowards(Vector3 goal, float maxStep, float now)
    {
        Vector3 d = goal - transform.position;
        float len = d.magnitude;
        if (len < 0.01f) return;
        Vector3 dir = d / len;
        float step = Mathf.Min(maxStep, len);
        if (FlyBlocked(dir, step + 0.6f))
        {
            // Something in the way: circle the other way and gain height.
            if (now >= nextOrbitFlip) { orbitDir = -orbitDir; nextOrbitFlip = now + 1.5f; }
            if (!FlyBlocked(Vector3.up, step + 1.5f)) transform.position += Vector3.up * step;
            return;
        }
        transform.position += dir * step;
    }

    void FlyActive(float now, float dt, Vector3 toP, float dist)
    {
        Vector3 goal = spawnPos; // perched until it notices you
        if (chasePlayer && player && (Aggro || dist < aggroRange))
        {
            if (!Aggro) orbitAngle = Mathf.Atan2(-toP.z, -toP.x); // start circling from where we are
            Notice(); // also groans nearby walkers over
            orbitAngle += orbitDir * flySpeed / orbitRadius * dt;
            Vector3 pp = player.transform.position;
            goal = pp + new Vector3(Mathf.Cos(orbitAngle), 0f, Mathf.Sin(orbitAngle)) * orbitRadius;
            goal.y = pp.y + flyHeight + Mathf.Sin(now * 2f + spawnPos.x) * 0.4f;
            Turn(toP, turnRate);

            if (canAttack && now >= nextAttack && dist < 20f && CanSeePlayer())
            {
                BeginWindup(false, now); // hover, screech, glow orange
            }
        }
        FlyTowards(goal, flySpeed * dt, now);
    }

    void StartDive()
    {
        state = State.Recover;
        diving = true;
        diveHit = false;
        stateUntil = Time.time + maxDiveTime;
        nextAttack = Time.time + maxDiveTime + attackCooldown;
        diveDir = player ? (PlayerChest - Body).normalized : transform.forward;
    }

    void FlyRecover(float now, float dt, ref float tiltTarget)
    {
        if (!diving)
        {
            if (player) FlyTowards(new Vector3(transform.position.x, player.transform.position.y + flyHeight, transform.position.z),
                                   flySpeed * 0.6f * dt, now);
            if (now >= stateUntil) state = State.Active;
            return;
        }

        tiltTarget = -45f; // nose down
        Vector3 aim = player ? PlayerChest - Body : diveDir;
        // Limited homing until it passes you: a late sidestep or dash makes it miss.
        if (!diveHit && Vector3.Dot(aim, diveDir) > 0f)
            diveDir = Vector3.RotateTowards(diveDir, aim.normalized, diveTurn * dt, 0f);
        Vector3 flat = new Vector3(diveDir.x, 0f, diveDir.z);
        if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);

        if (!diveHit && player && aim.magnitude < 1.5f)
        {
            diveHit = true;
            var r = player.ReceiveAttack(this, attackDamage, blockable: true, dodgeable: true);
            if (state != State.Recover) return; // parried: OnParried staggered us and we fall
            if (r == RE4Player.AttackResult.Hit) { diving = false; stateUntil = now + recoverTime; return; } // pull up
        }

        float step = diveSpeed * dt;
        if (transform.position.y + diveDir.y * step <= groundY + 0.05f || FlyBlocked(diveDir, step + 0.5f))
        {
            // Slammed into the ground (or a wall): stunned, wide open.
            transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
            Stagger(crashStagger, true);
            flash = 0.8f;
            return;
        }
        transform.position += diveDir * step;
        if (now >= stateUntil) { diving = false; state = State.Active; }
    }
}
