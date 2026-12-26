using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// RE4 Remake–style knife + melee. Put on the player camera next to the RE4Gun(s).
/// - Equip it like a gun (key 4 / mouse wheel, via RE4WeaponSwitcher).
/// - LMB while equipped: slash. Chain up to 3 (forehand down, backhand up, stab); each cut flows into the next.
/// - Hold RMB with the knife equipped, or V with any weapon: guard. Getting hit while guarding = parry (costs durability).
///   Pressing guard within <see cref="perfectWindow"/> of the hit = PERFECT parry:
///   brief slow-mo, cheap on durability, enemy is left wide open.
///   The edge gleams for exactly that long after you press; then the other hand comes up to brace the blade.
/// - F: on a stunned enemy (glowing yellow: after a headshot, a perfect parry...), step in and drive the knife into its head.
///   Kills outright. Works with any weapon equipped, but not with a broken knife.
/// - Knife breaks at 0 durability (auto-repairs after a while in this demo).
/// </summary>
public class RE4Knife : MonoBehaviour
{
    [Header("Slash")]
    public int slashDamage = 1;
    public float slashRange = 1.9f;
    public float slashTime = 0.38f;
    public float comboWindow = 0.35f;
    public float slashDurabilityCost = 0.5f;

    [Header("Guard / Parry")]
    public float maxDurability = 100f;
    [Tooltip("Seconds between pressing guard and the hit landing that count as a perfect parry.")]
    public float perfectWindow = 0.2f;
    public float parryCost = 12f;
    public float perfectParryCost = 2f;
    public float parryAngle = 75f;
    public float guardMoveMultiplier = 0.45f;
    public float brokenRepairTime = 10f;

    [Header("Head Stab")]
    public float stabRange = 2.6f;
    public float stabTime = 0.85f;

    public float Durability { get; private set; }
    public bool IsGuarding { get; private set; }
    public bool IsBroken => Durability <= 0f;
    /// <summary>Drawn: the gun hand is busy with it.</summary>
    public bool InHand => knife && knife.gameObject.activeSelf;
    /// <summary>Guard is up and freshly enough raised that a hit now would be a perfect parry.</summary>
    public bool IsPerfectNow => IsGuarding && Time.time - guardStart <= perfectWindow;
    /// <summary>The knife is the weapon in use, so there is nothing to aim: the aim button guards instead.</summary>
    bool KnifeOnly => Equipped && !AnyGunEquipped();
    /// <summary>What to press to guard right now, for prompts.</summary>
    public GameAction GuardAction => KnifeOnly ? GameAction.Aim : GameAction.Guard;

    /// <summary>True when the knife is the selected weapon (set by RE4WeaponSwitcher).
    /// Without a switcher it stays equipped so slashing still works.</summary>
    public bool Equipped
    {
        get => equipped;
        set
        {
            if (equipped == value) return;
            equipped = value;
            if (!value) slashing = queuedSlash = false;
        }
    }
    bool equipped = true;

    // ---- Camera-space poses

    /// <summary>Where the hand is, how the knife is turned, and which way the elbow points (all seen from the camera).</summary>
    struct Pose
    {
        public Vector3 pos, elbow;
        public Quaternion rot;

        /// <param name="blade">Where the blade points.</param>
        /// <param name="edge">Where its edge faces.</param>
        public static Pose Of(Vector3 pos, Vector3 blade, Vector3 edge, Vector3 elbow) =>
            new Pose { pos = pos, rot = Quaternion.LookRotation(blade, -edge), elbow = elbow };

        public static Pose Mix(in Pose a, in Pose b, float t) => new Pose
        {
            pos = Vector3.LerpUnclamped(a.pos, b.pos, t),
            rot = Quaternion.SlerpUnclamped(a.rot, b.rot, t),
            elbow = Vector3.LerpUnclamped(a.elbow, b.elbow, t),
        };
    }

    // A straight wrist holds a blade 30-60 degrees off the line of the forearm, with the edge on the forearm's side.
    // Poses that ask for anything else push the elbow about to get it (RE4ArmRig), often into view.
    static readonly Pose Ready = Pose.Of(new Vector3(0.2f, -0.2f, 0.36f), new Vector3(-0.27f, 0.55f, 0.79f), new Vector3(-0.08f, -0.83f, 0.55f), new Vector3(0.7f, -0.1f, 0f));
    static readonly Pose Hidden = new Pose { pos = new Vector3(0.26f, -0.55f, 0.28f), rot = Quaternion.Euler(35f, -30f, -20f), elbow = Ready.elbow };

    // Guard: the hand stays low on the right and the blade lies across in front, so nothing hides the enemy.
    // It's snapped up one-handed; once the perfect window is over it sinks into a two-handed brace.
    static readonly Pose GuardSnap = Pose.Of(new Vector3(0.17f, -0.12f, 0.43f), new Vector3(-0.86f, 0.42f, 0.28f), new Vector3(0.25f, 0.5f, 0.8f), new Vector3(0.45f, -0.6f, -0.1f));
    static readonly Pose GuardBrace = Pose.Of(new Vector3(0.16f, -0.195f, 0.40f), new Vector3(-0.96f, 0.13f, 0.24f), new Vector3(0.1f, 0.55f, 0.8f), new Vector3(0.45f, -0.6f, -0.1f));

    /// <summary>A cut: drawn back, through the middle of it, and where it ends.</summary>
    struct Slash { public Pose from, mid, to; public float kick; }
    static readonly Slash[] Slashes =
    {
        new Slash // forehand: high right, down across to low left
        {
            from = Pose.Of(new Vector3(0.30f, 0.07f, 0.36f), new Vector3(0.35f, 0.90f, 0.15f), new Vector3(-0.6f, 0.1f, 0.8f), new Vector3(0.6f, -0.5f, -0.1f)),
            mid = Pose.Of(new Vector3(0.09f, -0.02f, 0.50f), new Vector3(0.13f, 0.70f, 0.71f), new Vector3(-0.80f, -0.35f, 0.49f), new Vector3(0.3f, -0.8f, -0.1f)),
            to = Pose.Of(new Vector3(-0.17f, -0.20f, 0.44f), new Vector3(-0.60f, -0.50f, 0.62f), new Vector3(-0.76f, 0.10f, -0.65f), new Vector3(0.7f, 0.3f, 0f)),
            kick = -1f,
        },
        new Slash // backhand: low left, up across to high right
        {
            from = Pose.Of(new Vector3(-0.16f, -0.21f, 0.36f), new Vector3(-0.88f, 0.05f, 0.35f), new Vector3(0.3f, 0.4f, 0.8f), new Vector3(0.35f, -0.8f, -0.1f)),
            mid = Pose.Of(new Vector3(0.06f, -0.10f, 0.50f), new Vector3(-0.59f, 0.54f, 0.60f), new Vector3(0.77f, 0.59f, 0.23f), new Vector3(0.3f, -0.8f, -0.1f)),
            to = Pose.Of(new Vector3(0.28f, 0.02f, 0.44f), new Vector3(0f, 0.98f, 0.19f), new Vector3(1f, 0f, 0f), new Vector3(0.3f, -0.8f, -0.1f)),
            kick = 1f,
        },
        new Slash // stab: drawn back to the hip, straight in, blade a little up so you see it go
        {
            from = Pose.Of(new Vector3(0.25f, -0.19f, 0.24f), new Vector3(-0.31f, 0.45f, 0.84f), new Vector3(-0.10f, -0.89f, 0.44f), new Vector3(0.7f, -0.1f, 0f)),
            mid = Pose.Of(new Vector3(0.16f, -0.16f, 0.43f), new Vector3(-0.32f, 0.53f, 0.79f), new Vector3(-0.10f, -0.84f, 0.52f), new Vector3(0.6f, -0.2f, -0.1f)),
            to = Pose.Of(new Vector3(0.10f, -0.13f, 0.58f), new Vector3(-0.26f, 0.60f, 0.76f), new Vector3(-0.24f, -0.80f, 0.55f), new Vector3(0.5f, -0.5f, -0.1f)),
            kick = 0f,
        },
    };
    // A slash's beats, as parts of slashTime. The hit is at HitAt, in the middle of the cut.
    const float CutFrom = 0.24f, HitAt = 0.4f, CutTo = 0.52f, HoldTo = 0.64f;

    // Head stab: raised by your ear, then in from the right and above. Its beats, as parts of stabTime:
    // drawn back until ThrustAt, in at StabHitAt, twisted, coming out from PullAt, clear at ClearAt.
    const float ThrustAt = 0.26f, StabHitAt = 0.36f, PullAt = 0.60f, ClearAt = 0.72f;
    static readonly Pose StabRaise = Pose.Of(new Vector3(0.27f, 0.09f, 0.33f), new Vector3(-0.42f, 0.12f, 0.90f), new Vector3(-0.5f, -0.8f, 0f), new Vector3(0.6f, -0.5f, -0.1f));
    static readonly Vector3 StabInto = new Vector3(-0.52f, -0.45f, 0.72f).normalized;
    static readonly Pose StabIn = Pose.Of(Vector3.zero, StabInto, new Vector3(-0.80f, 0.05f, -0.55f), new Vector3(0.7f, 0f, 0f)); // (goes where the head is)
    /// <summary>From the hand to the tip; how far past the middle of the head the tip goes; how far away you do it from.</summary>
    const float Tip = 0.255f, StabDepth = 0.03f, StabFrom = 0.7f;

    const int IgnoreRaycastMask = ~(1 << 2);

    RE4Player player;
    Transform knife;
    public Transform Model => knife;
    float guardStart = -10f, equipBlend;
    float slashStart = -10f;
    int comboStep;
    bool slashing, slashHitDone, queuedSlash;
    float stabStart = -10f;
    bool stabbing, stabSwung, stabHitDone, stabOut;
    Vector3 stabHead; // the head being stabbed, as seen from the camera
    float brokenSince;
    string popup;
    float popupUntil;
    Color popupColor;
    RE4Target stabTarget;
    AudioSource audioSrc;
    Sfx.Bank swishSfx, clangSfx, tingSfx, fleshSfx, thudSfx, guardSfx;
    GUIStyle popupStyle, promptStyle;

    void Awake()
    {
        player = GetComponentInParent<RE4Player>();
        if (!player) { Debug.LogError("RE4Knife needs to be under an RE4Player."); enabled = false; return; }
        Durability = maxDurability;
        BuildModels();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.priority = 16; // never lose your own weapon sounds to a horde of groans
        swishSfx = Sfx.Swish();
        clangSfx = Sfx.Parry(false);
        tingSfx = Sfx.Parry(true);
        fleshSfx = Sfx.Flesh();
        thudSfx = Sfx.BulletFlesh();
        guardSfx = Sfx.GuardUp();
    }

    void BuildModels()
    {
        knife = new GameObject("KnifeModel").transform;
        knife.SetParent(transform, false);
        var handle = RE4WeaponLook.Polymer(0.05f, 0.05f, 0.05f);
        steel = RE4WeaponLook.Metal(0.46f, 0.47f, 0.49f);
        blade = Group("Blade");
        stub = Group("Stub");
        if (RE4Models.Has("Knife"))
        {
            RE4Models.Make("Knife", "Body", knife);
            RE4Models.Make("Knife", "Blade", blade);
            RE4Models.Make("Knife", "Stub", stub);
        }
        else
        {
            GameObject Cube(Transform parent, Vector3 pos, Vector3 size, Material mat, float pitch = 0f)
            {
                var go = Prims.Make(PrimitiveType.Cube, parent, pos, size, mat, false, Quaternion.Euler(pitch, 0f, 0f));
                RE4WeaponLook.Dress(go);
                return go;
            }
            Cube(knife, new Vector3(0f, 0f, 0f), new Vector3(0.025f, 0.03f, 0.11f), handle);
            Cube(knife, new Vector3(0f, 0f, 0.06f), new Vector3(0.05f, 0.012f, 0.012f), handle);
            Cube(knife, new Vector3(0f, 0f, -0.06f), new Vector3(0.028f, 0.034f, 0.014f), steel);         // pommel
            Cube(blade, new Vector3(0f, 0.004f, 0.15f), new Vector3(0.005f, 0.03f, 0.17f), steel);
            Cube(blade, new Vector3(0f, 0.008f, 0.24f), new Vector3(0.005f, 0.018f, 0.03f), steel, -30f);
            Cube(blade, new Vector3(0f, -0.003f, 0.13f), new Vector3(0.0062f, 0.004f, 0.11f), handle);    // fuller
            Cube(stub, new Vector3(0f, 0.004f, 0.083f), new Vector3(0.005f, 0.03f, 0.036f), steel);       // snapped off short, at a slant
            Cube(stub, new Vector3(0f, 0.009f, 0.103f), new Vector3(0.0048f, 0.018f, 0.022f), steel, 38f);
        }
        stub.gameObject.SetActive(false);

        // The edge catching the light: up for the perfect-parry window, and when the knife is whole again
        glintMat = Prims.Unlit(Color.clear);
        glint = Prims.Make(PrimitiveType.Cube, blade, new Vector3(0f, -0.0105f, 0.152f), new Vector3(0.0066f, 0.0055f, 0.176f), glintMat, false);
        glint.SetActive(false);

        // Fingers round the handle, thumb along its back; the handle lies across the palm, so the blade leans forward
        rightGrip = RE4Grip.Handle(knife, new Vector3(0f, 0f, 0.004f), Quaternion.Euler(90f, 0f, 0f), new Vector2(0.0125f, 0.015f), false, Vector3.zero, null, 14f, 36f);
        rightGrip.rank = 1;
        rightGrip.reach = 0.06f; // it's drawn in a snap: the hand must be on it before the blow lands
        // The other hand braces the back of the blade in a long guard (fingers up, as seen from the camera)
        var toKnife = Quaternion.Inverse(GuardBrace.rot);
        leftPalm = RE4Grip.Pressed(knife, new Vector3(0f, 0.019f, 0.185f), Vector3.down, toKnife * new Vector3(0.35f, 1f, 0.25f), true, Vector3.zero);
        leftPalm.rank = 1;
        leftPalm.reach = 0.13f;
        leftPalm.gameObject.SetActive(false);
        knife.gameObject.SetActive(false);

        // The streak a cut leaves behind: a ribbon in front of the camera
        var tr = new GameObject("SlashTrail") { layer = 2 };
        tr.transform.SetParent(transform, false);
        trailMesh = new Mesh { name = "SlashTrail" };
        trailMesh.MarkDynamic();
        var tris = new int[(TrailSteps - 1) * 6];
        for (int i = 0, n = 0; i < TrailSteps - 1; i++)
        {
            int v = i * 2;
            tris[n++] = v; tris[n++] = v + 1; tris[n++] = v + 2; tris[n++] = v + 2; tris[n++] = v + 1; tris[n++] = v + 3;
        }
        trailMesh.vertices = trailVerts;
        trailMesh.colors = trailCols;
        trailMesh.triangles = tris;
        trailMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10f);
        tr.AddComponent<MeshFilter>().sharedMesh = trailMesh;
        trail = tr.AddComponent<MeshRenderer>();
        trail.sharedMaterial = Prims.Unlit(Color.white);
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.enabled = false;

        Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(knife, false);
            return t;
        }
    }

    Transform blade, stub;
    GameObject glint;
    Material glintMat, steel;
    RE4Grip rightGrip, leftPalm;
    const int TrailSteps = 16;
    readonly Vector3[] trailVerts = new Vector3[TrailSteps * 2];
    readonly Color[] trailCols = new Color[TrailSteps * 2];
    Mesh trailMesh;
    MeshRenderer trail;

    // ------------------------------------------------------------------ update

    void Update()
    {
        float now = Time.time, dt = Time.deltaTime;
        bool input = player.InputLocked;

        if (IsBroken && now - brokenSince > brokenRepairTime)
        {
            Durability = maxDurability;
            gleamUntil = now + 0.5f;
            Popup("KNIFE READY", new Color(0.8f, 0.92f, 1f));
        }

        // ---- Head stab ----
        bool parkourBusy = player.Parkour && player.Parkour.BlocksAim;
        if (!stabbing) stabTarget = parkourBusy ? null : FindStabTarget();
        // (F while sprinting is the parkour drop kick instead)
        bool dropKick = player.Parkour && (player.Parkour.State == RE4Parkour.Move.DropKicking
                                           || GameInput.Sprint && GameInput.Move.y > 0.1f);
        if (input && !stabbing && stabTarget && GameInput.MeleePressed && !dropKick)
        {
            if (IsBroken) Popup("KNIFE BROKEN", new Color(1f, 0.3f, 0.3f));
            else StartStab(now);
        }
        if (stabbing) TickStab(now, dt);

        // ---- Guard ----
        bool guardKey = input && (GameInput.Guard || KnifeOnly && GameInput.Aim) && !player.BuildMode;
        bool wantGuard = guardKey && !IsBroken && !stabbing && !slashing && !player.IsQuickTurning && !parkourBusy;
        if (wantGuard && !IsGuarding)
        {
            guardStart = now;
            audioSrc.PlayOneShot(guardSfx.Next());
        }
        IsGuarding = wantGuard;
        if (guardKey && !guardHeld && IsBroken) Popup("KNIFE BROKEN", new Color(1f, 0.3f, 0.3f)); // say why nothing happens
        guardHeld = guardKey;

        // ---- Slash ----
        bool slashPressed = input && Equipped && GameInput.FirePressed && !player.IsAiming
                            && !player.JustLockedCursor && !stabbing && !IsGuarding && !IsBroken && !parkourBusy;
        if (slashPressed)
        {
            if (!slashing)
            {
                comboStep = now - slashStart < slashTime + comboWindow ? (comboStep + 1) % Slashes.Length : 0;
                StartSlash(now);
            }
            else if (now - slashStart > slashTime * 0.5f) queuedSlash = true;
        }
        if (slashing)
        {
            float p = (now - slashStart) / slashTime;
            if (!slashHitDone && p >= HitAt) DoSlashHit();
            if (p >= 1f)
            {
                slashing = false;
                if (queuedSlash)
                {
                    queuedSlash = false;
                    comboStep = (comboStep + 1) % Slashes.Length;
                    StartSlash(now);
                }
            }
        }

        // ---- Tell the player controller what we're doing ----
        player.AimBlocked = IsGuarding || slashing || stabbing;
        player.ActionLocked = stabbing;
        player.MoveMultiplier = IsGuarding ? guardMoveMultiplier : (slashing ? 0.6f : 1f);
        player.NoAimWeapon = KnifeOnly;

        UpdateKnifeModel(now, dt);
    }

    void StartSlash(float now)
    {
        slashing = true;
        slashHitDone = false;
        slashStart = now;
        BlendFromHere(slashTime * CutFrom);
        audioSrc.PlayOneShot(swishSfx.Next());
    }

    // ------------------------------------------------------------------ animation

    Pose shown = Hidden, blendFrom;          // on screen now; where the current move set off from
    float blendAt = -10f, blendTime = 0.1f, parryAge = 10f, gleamUntil, side, over;
    bool wasGuarding, guardHeld, parryPerfect;
    int snapFrame = -10;
    Vector3 swayPos;
    float bob;

    /// <summary>The next pose is reached from wherever the knife is now, however the last move ended: nothing pops.</summary>
    void BlendFromHere(float time)
    {
        blendFrom = shown;
        blendAt = Time.time;
        blendTime = Mathf.Max(time, 0.01f);
    }

    static float Smooth(float x) => Mathf.SmoothStep(0f, 1f, x);

    void UpdateKnifeModel(float now, float dt)
    {
        equipBlend = Mathf.MoveTowards(equipBlend, Equipped ? 1f : 0f, dt / 0.2f);
        if (IsGuarding != wasGuarding && !slashing && !stabbing)
        {
            if (IsGuarding && !InHand) shown = Pose.Mix(Hidden, Ready, 0.8f);       // straight into the hand that drops the gun
            BlendFromHere(IsGuarding ? 0.07f : 0.2f);
        }
        wasGuarding = IsGuarding;

        // ---- the pose the current move asks for
        Pose rest = Pose.Mix(Hidden, Ready, Smooth(equipBlend)), pose = rest;
        float p = slashing ? Mathf.Clamp01((now - slashStart) / slashTime) : 0f;
        if (stabbing) pose = Stab((now - stabStart) / stabTime, rest);
        else if (slashing)
            pose = p < HoldTo ? Cut(Slashes[comboStep], p)
                              : Pose.Mix(Cut(Slashes[comboStep], HoldTo), queuedSlash ? Slashes[(comboStep + 1) % Slashes.Length].from : rest, Smooth((p - HoldTo) / (1f - HoldTo)));
        else if (IsGuarding) pose = Guard(now, dt);

        float u = (now - blendAt) / blendTime;
        if (u < 1f) pose = Pose.Mix(blendFrom, pose, IsGuarding ? 1f - (1f - u) * (1f - u) : Smooth(u)); // guard snaps up; the rest eases
        shown = pose;

        // ---- on top: weight, breathing, steps, and the shock of a parry (partly in real time, so slow motion doesn't stall it)
        Vector2 look = player.LookDelta;
        Vector3 sway = Vector3.ClampMagnitude(new Vector3(-look.x, -look.y, 0f) * 0.0025f, 0.035f);
        swayPos = Vector3.Lerp(swayPos, sway, 1f - Mathf.Exp(-10f * dt));
        bob = Mathf.Lerp(bob, Mathf.Clamp01(player.MoveFactor), 1f - Mathf.Exp(-8f * dt));
        float calm = stabbing ? 0.15f : slashing ? 0.3f : IsGuarding ? 0.5f : 1f, step = player.StridePhase;
        pose.pos += swayPos * (stabbing ? 0.15f : 1f) + new Vector3(Mathf.Cos(step) * 0.006f * bob, (Mathf.Abs(Mathf.Sin(step)) * -0.008f) * bob + Mathf.Sin(now * 1.7f) * 0.0022f, 0f) * calm;
        pose.rot = Quaternion.Euler(swayPos.y * -120f, swayPos.x * 160f, Mathf.Cos(step) * 1.5f * bob * calm) * pose.rot;
        parryAge += Time.timeScale == 0f ? 0f : Mathf.Lerp(dt, Time.unscaledDeltaTime, 0.6f);
        if (parryAge < ParryAnim) pose = Recoil(pose);

        Transform cam = player.Cam.transform;
        Viewmodel.Apply(knife, pose.pos, pose.rot, player.Cam);
        bool show = stabbing || slashing || IsGuarding || equipBlend > 0.01f || u < 1f || parryAge < ParryAnim;
        if (knife.gameObject.activeSelf != show) knife.gameObject.SetActive(show);

        // ---- hands: elbows are placed as seen from the camera, whichever way the blade points
        rightGrip.elbow = ElbowIn(pose.elbow);
        rightGrip.snap = Time.frameCount <= snapFrame;
        bool brace = IsGuarding && now - guardStart > perfectWindow && !(parryPerfect && parryAge < ParryAnim);
        if (leftPalm.gameObject.activeSelf != brace) leftPalm.gameObject.SetActive(brace);
        leftPalm.elbow = ElbowIn(new Vector3(-0.5f, -0.6f, -0.1f));
        Vector3 ElbowIn(Vector3 view) => knife.InverseTransformVector(cam.TransformVector(view));

        // ---- the knife itself
        if (blade.gameObject.activeSelf == IsBroken) { blade.gameObject.SetActive(!IsBroken); stub.gameObject.SetActive(IsBroken); }
        float shine = 0f;
        if (IsGuarding && now - guardStart <= perfectWindow) shine = 1f;
        else if (parryPerfect && parryAge < 0.3f) shine = 1f - parryAge / 0.3f;
        else if (now < gleamUntil) shine = Mathf.Sin((gleamUntil - now) / 0.5f * Mathf.PI);
        bool lit = shine > 0.01f && !IsBroken;
        if (glint.activeSelf != lit) glint.SetActive(lit);
        if (lit) glintMat.color = new Color(1f, 0.98f, 0.9f, shine);

        DrawTrail(p);
    }

    /// <summary>Up into the snap, then sinking into the brace; leans to meet the arm that's swinging.</summary>
    Pose Guard(float now, float dt)
    {
        float braced = Smooth((now - guardStart - perfectWindow) / 0.18f);
        Pose g = Pose.Mix(GuardSnap, GuardBrace, braced);
        RE4Target threat = null;
        foreach (var t in RE4Target.All)
            if (t.Threatens && !t.IsGrabAttack && (!threat || t.WindupLeft < threat.WindupLeft)) threat = t;
        float k = 1f - Mathf.Exp(-14f * dt);
        side = Mathf.Lerp(side, threat ? -threat.SwingSide : 0f, k);            // it faces you: its right arm comes from your left
        over = Mathf.Lerp(over, threat && threat.SwingSide == 0 ? 1f : 0f, k);
        g.pos += new Vector3(0.035f * side, (0.035f - 0.015f * braced) * over, 0f);
        g.rot = Quaternion.AngleAxis(-(13f - 9f * braced) * side, Vector3.forward) * g.rot;
        return g;
    }

    const float ParryAnim = 0.5f;

    /// <summary>
    /// What a parry does to the knife. Perfect: it swats the blow aside, out towards the side it came from, and hangs
    /// there while the enemy reels. Plain: the blow drives it back at you and it shudders.
    /// </summary>
    Pose Recoil(Pose g)
    {
        if (parryPerfect)
        {
            float w = Smooth(parryAge / 0.09f) * (1f - Smooth((parryAge - 0.27f) / (ParryAnim - 0.27f)));
            float s = parrySide == 0f ? 1f : parrySide;
            var swat = s < 0f
                ? Pose.Of(new Vector3(0.04f, -0.165f, 0.47f), new Vector3(-0.80f, 0.55f, 0.35f), new Vector3(-0.55f, -0.6f, 0.6f), new Vector3(0.45f, -0.7f, -0.1f))
                : Pose.Of(new Vector3(0.27f, -0.02f, 0.44f), new Vector3(0.45f, 0.86f, 0.25f), new Vector3(0.75f, -0.3f, 0.6f), new Vector3(0.6f, -0.5f, -0.1f));
            return Pose.Mix(g, swat, w);
        }
        float back = Smooth(parryAge / 0.05f) * (1f - Smooth((parryAge - 0.08f) / 0.32f));
        float shiver = Mathf.Sin(parryAge * 95f) * Mathf.Exp(-parryAge * 11f);
        g.pos += new Vector3(-0.035f * parrySide, 0.028f, -0.085f) * back + new Vector3(0f, 0.007f, 0.004f) * shiver;
        g.rot = Quaternion.Euler(-13f * back + 3f * shiver, 0f, (-15f * parrySide + 6f) * back + 3.5f * shiver) * g.rot;
        return g;
    }
    float parrySide;

    /// <summary>The cut itself at slash time p (up to HoldTo): held drawn back, whipped through, carried on a little.</summary>
    static Pose Cut(in Slash s, float p)
    {
        float k = Smooth((p - CutFrom) / (CutTo - CutFrom)) + 0.07f * Smooth((p - CutTo) / (HoldTo - CutTo));
        // a curve through all three poses
        return Pose.Mix(Pose.Mix(s.from, s.mid, k * 2f), Pose.Mix(s.mid, s.to, k * 2f - 1f), k);
    }

    /// <summary>The head stab at time p: up, in, twisted, out again and back to <paramref name="rest"/>.</summary>
    Pose Stab(float p, in Pose rest)
    {
        float k = Viewmodel.FovScale(player.Cam);
        if (p < StabHitAt)
        {
            Pose raised = StabRaise;
            raised.pos += new Vector3(0.015f, 0.025f, -0.05f) * Smooth(p / ThrustAt);   // drawn back
            float u = Mathf.Clamp01((p - ThrustAt) / (StabHitAt - ThrustAt));
            return Pose.Mix(raised, In(StabDepth), u * u);                              // still speeding up as it lands
        }
        float since = (p - StabHitAt) * stabTime, shudder = Mathf.Sin(since * 90f) * Mathf.Exp(-since * 26f) * 0.012f;
        Pose at = In(Mathf.Lerp(StabDepth + shudder, -0.16f, Smooth((p - PullAt) / (ClearAt - PullAt))));
        at.rot *= Quaternion.AngleAxis(38f * Smooth((p - 0.44f) / 0.12f), Vector3.forward);
        return Pose.Mix(at, rest, Smooth((p - ClearAt) / (1f - ClearAt)));

        // The tip this far past the middle of the head (no further off than an arm reaches)
        Pose In(float depth)
        {
            Pose q = StabIn;
            Vector3 hand = Vector3.ClampMagnitude(stabHead, 0.9f) + StabInto * (depth - Tip * k);
            q.pos = new Vector3(hand.x / k, hand.y / k, hand.z);                        // (Viewmodel.Apply scales it back)
            return q;
        }
    }

    /// <summary>The last stretch of the blade's path, brightest at the blade and gone at the tail.</summary>
    void DrawTrail(float p)
    {
        const float length = 0.2f;
        bool on = slashing && p > CutFrom && p < CutTo + length && !IsBroken;
        if (trail.enabled != on) trail.enabled = on;
        if (!on) return;
        float k = Viewmodel.FovScale(player.Cam), head = Mathf.Min(p, CutTo + 0.04f), fade = 1f - Smooth((p - CutTo) / length);
        bool stab = comboStep == 2;
        for (int i = 0; i < TrailSteps; i++)
        {
            float a = i / (TrailSteps - 1f), at = Mathf.Lerp(head, Mathf.Max(CutFrom, p - length), a);
            Pose q = Cut(Slashes[comboStep], at);
            Vector3 hand = new Vector3(q.pos.x * k, q.pos.y * k, q.pos.z);
            trailVerts[i * 2] = hand + q.rot * new Vector3(stab ? 0.012f : 0f, 0f, stab ? 0.20f : 0.12f) * k;
            trailVerts[i * 2 + 1] = hand + q.rot * new Vector3(stab ? -0.012f : 0f, 0f, 0.255f) * k;
            float glow = (1f - a) * (1f - a) * fade;
            trailCols[i * 2] = new Color(0.75f, 0.85f, 1f, 0f);
            trailCols[i * 2 + 1] = new Color(0.94f, 0.97f, 1f, 0.8f * glow);
        }
        trailMesh.vertices = trailVerts;
        trailMesh.colors = trailCols;
    }

    // ------------------------------------------------------------------ hits

    void DoSlashHit()
    {
        slashHitDone = true;
        Transform cam = player.Cam.transform;
        float r = slashRange * 0.55f;
        var cols = Physics.OverlapSphere(cam.position + cam.forward * r, r, IgnoreRaycastMask, QueryTriggerInteraction.Ignore);
        var done = slashDone;
        done.Clear();
        bool hitAny = false;
        foreach (var c in cols)
        {
            var hb = c.GetComponent<TargetHitbox>();
            if (hb && hb.owner && hb.owner.IsAlive && done.Add(hb.owner))
            {
                hb.owner.TakeHit(slashDamage, false, cam.forward, RE4Target.HitType.Knife);
                hitAny = true;
            }
            else if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic)
            {
                c.attachedRigidbody.AddForce(cam.forward * 3f, ForceMode.Impulse);
            }
        }
        if (hitAny)
        {
            Durability = Mathf.Max(0f, Durability - slashDurabilityCost);
            CheckBroken();
            audioSrc.PlayOneShot(fleshSfx.Next());
            float kick = Slashes[comboStep].kick;                                  // felt in the wrist: the view drags after the cut
            player.AddRecoil(kick == 0f ? 0.9f : 0.5f * kick, kick * 0.9f, 0f);
        }
    }

    readonly HashSet<RE4Target> slashDone = new HashSet<RE4Target>();

    // ------------------------------------------------------------------ head stab

    RE4Target FindStabTarget()
    {
        RE4Target best = null;
        float bestD = stabRange;
        foreach (var t in RE4Target.All)
        {
            if (!t.CanBeStabbed) continue;
            Vector3 to = t.transform.position - player.transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d > bestD || Vector3.Angle(player.transform.forward, to) > 70f || !t.WithinReach || !FloorTo(to)) continue;
            best = t;
            bestD = d;
        }
        return best;
    }

    /// <summary>There is floor all the way over to it: you step in, and it could be on the next roof.</summary>
    bool FloorTo(Vector3 to)
    {
        float d = to.magnitude - StabFrom;
        for (float s = 0.4f; s < d + 0.4f; s += 0.4f)
            if (!Physics.Raycast(player.transform.position + to.normalized * Mathf.Min(s, d) + Vector3.up * 0.9f, Vector3.down, 1.9f,
                                 IgnoreRaycastMask, QueryTriggerInteraction.Ignore)) return false;
        return true;
    }

    void StartStab(float now)
    {
        if (parryAge < ParryAnim) { shown = Recoil(shown); parryAge = ParryAnim; }       // straight on from the parry
        if (!InHand) shown = Pose.Mix(Hidden, StabRaise, 0.5f);                          // straight into the hand that drops the gun
        stabbing = true;
        stabSwung = stabHitDone = stabOut = false;
        stabStart = now;
        slashing = queuedSlash = false;
        stabTarget.HoldOpen(stabTime * StabHitAt + 0.15f);
        BlendFromHere(stabTime * ThrustAt * 0.7f);
    }

    /// <summary>Steps in, turns to the head and bends down to it if it's low; then the blade is in it until it's pulled out.</summary>
    void TickStab(float now, float dt)
    {
        float p = (now - stabStart) / stabTime;
        Vector3 head = stabTarget ? stabTarget.HeadPoint : Vector3.zero, to = head - player.transform.position;
        float low = player.eyeHeight - to.y - 0.4f;
        to.y = 0f;
        float d = to.magnitude;
        bool there = stabTarget && d < stabRange + 0.8f;
        if (!stabHitDone && (!there || !stabTarget.IsAlive))
        {   // something else got it, or it's been blown clear
            stabbing = false;
            player.Stoop = 0f;
            BlendFromHere(0.2f);
            return;
        }

        if (!stabHitDone)
        {
            player.Stoop = Mathf.Clamp(low, 0f, 0.9f);
            player.LookToward(head, 1f - Mathf.Exp(-18f * dt));
            if (d > StabFrom + 0.02f) player.StepAt(to / d * Mathf.Min((d - StabFrom) / Mathf.Max(stabTime * (StabHitAt - p), 0.05f), 6f));
        }
        else if (there && p < PullAt) player.LookToward(head, 1f - Mathf.Exp(-5f * dt)); // going down with it
        if (there && p < PullAt) stabHead = player.Cam.transform.InverseTransformPoint(head);

        if (!stabSwung && p >= ThrustAt) { stabSwung = true; audioSrc.PlayOneShot(swishSfx.Next()); }
        if (!stabHitDone && p >= StabHitAt)
        {
            stabHitDone = true;
            stabTarget.StabHead(player.Cam.transform.TransformDirection(StabInto));
            audioSrc.PlayOneShot(thudSfx.Next());
            audioSrc.PlayOneShot(fleshSfx.Next());
            player.AddRecoil(-2.5f, -1.5f, 0f);
            StopAllCoroutines();
            StartCoroutine(SlowMo(0.05f, 1f, 0f));
        }
        if (!stabOut && p >= PullAt)
        {
            stabOut = true;
            player.Stoop = 0f;
            audioSrc.PlayOneShot(fleshSfx.Next(), 0.5f);
            Vector3 into = player.Cam.transform.TransformDirection(StabInto), wound = player.Cam.transform.TransformPoint(stabHead) - into * 0.09f;
            for (int i = 0; i < 9; i++)
                BloodDrop.Spawn(wound, Random.Range(0.010f, 0.024f), -into * Random.Range(0.5f, 2.2f) + Random.insideUnitSphere * 0.7f);
        }
        if (p >= 1f) stabbing = false;
    }

    /// <summary>Called by RE4Player when an enemy swing lands. Returns true if parried.</summary>
    public bool TryParry(RE4Target attacker)
    {
        if (!IsGuarding || IsBroken || !attacker) return false;

        Vector3 to = attacker.transform.position - player.transform.position;
        to.y = 0f;
        if (Vector3.Angle(player.transform.forward, to) > parryAngle) return false;

        bool perfect = IsPerfectNow;
        parryPerfect = perfect;
        parrySide = -attacker.SwingSide;
        attacker.OnParried(perfect, to.normalized);
        Durability = Mathf.Max(0f, Durability - (perfect ? perfectParryCost : parryCost));
        audioSrc.PlayOneShot(perfect ? tingSfx.Next() : clangSfx.Next());

        // However late the press, knife and hand are up to meet the blow
        blendAt = -10f;
        snapFrame = Time.frameCount + 1;
        parryAge = 0f;
        UpdateKnifeModel(Time.time, 0f);
        Transform cam = player.Cam.transform;
        Vector3 aside = cam.right * (parrySide * 0.8f) + cam.up * (parrySide == 0f ? 0.8f : 0.3f) + cam.forward * 0.5f;
        RE4ParryFx.Burst(blade.TransformPoint(new Vector3(0f, -0.012f, 0.15f)) + cam.forward * 0.03f, aside, perfect, cam);

        StopAllCoroutines();
        if (perfect)
        {
            Popup("PERFECT PARRY", new Color(1f, 0.85f, 0.3f));
            player.AddRecoil(1f, parrySide * 1.6f, 0f);           // the view goes with the swat
            StartCoroutine(SlowMo(0.06f, 0.25f, 0.3f));
        }
        else
        {
            Popup("PARRY", Color.white);
            player.AddRecoil(3f, parrySide == 0f ? Random.Range(-1f, 1f) : -2f * parrySide, 0f); // and here with the blow
            player.Push(-to.normalized * 3f);
            StartCoroutine(SlowMo(0.045f, 1f, 0f));
        }
        CheckBroken();
        return true;
    }

    void CheckBroken()
    {
        if (!IsBroken) return;
        brokenSince = Time.time;
        IsGuarding = false;
        SnapOff();
        Popup("KNIFE BROKEN", new Color(1f, 0.3f, 0.3f));
    }

    /// <summary>The blade breaks off and spins away.</summary>
    void SnapOff()
    {
        if (!knife.gameObject.activeInHierarchy) return;
        var made = RE4Models.Make("Knife", "Blade", null);
        GameObject shard;
        if (made)
        {
            shard = made.gameObject;
            made.SetPositionAndRotation(blade.TransformPoint(new Vector3(0f, 0f, 0.115f)), blade.rotation);
            made.localScale = new Vector3(1f, 1f, 0.74f);                         // (all but what's left in the handle)
        }
        else shard = Prims.Make(PrimitiveType.Cube, null, blade.TransformPoint(new Vector3(0f, 0.004f, 0.18f)), new Vector3(0.005f, 0.028f, 0.12f),
                                steel, false, blade.rotation);
        shard.name = "KnifeShard";
        shard.layer = 2;
        var rb = shard.AddComponent<Rigidbody>();                                 // (no collider: it's gone before it matters)
        Transform cam = player.Cam.transform;
        Vector3 fling = cam.right * Random.Range(-1.6f, -0.6f) + cam.up * 2.2f + cam.forward * 0.8f;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = fling;
#else
        rb.velocity = fling;
#endif
        rb.angularVelocity = Random.onUnitSphere * 22f;
        Destroy(shard, 1.2f);
    }

    /// <summary>A few hundredths of a second dead still as steel meets the blow, then slow motion for a while (real seconds).</summary>
    IEnumerator SlowMo(float stop, float scale, float slow)
    {
        Time.timeScale = 0.02f;
        yield return new WaitForSecondsRealtime(stop);
        Time.timeScale = scale;
        if (slow > 0f) yield return new WaitForSecondsRealtime(slow);
        Time.timeScale = 1f;
    }

    void OnDisable()
    {
        Time.timeScale = 1f;
        if (player)
        {
            player.AimBlocked = player.ActionLocked = player.NoAimWeapon = false;
            player.MoveMultiplier = 1f;
            player.Stoop = 0f;
        }
    }

    void Popup(string text, Color c)
    {
        popup = text;
        popupColor = c;
        popupUntil = Time.unscaledTime + 1f;
    }

    // ------------------------------------------------------------------ HUD

    RE4Gun[] guns;

    bool AnyGunEquipped()
    {
        if (guns == null) guns = GetComponents<RE4Gun>();
        foreach (var g in guns) if (g && g.enabled) return true;
        return false;
    }

    void OnGUI()
    {
        if (popupStyle == null)
        {
            popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        // Weapon HUD + controls help (the guns draw these when one of them is equipped)
        if (KnifeOnly)
        {
            RE4Hud.Weapon("Combat Knife", Mathf.CeilToInt(Durability).ToString(), "%", IsBroken);
            RE4Hud.Controls(player.InputLocked);
        }

        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;

        if (stabTarget && !stabbing && !player.BuildMode && !player.Suited)
        {
            GUI.color = IsBroken ? new Color(0.65f, 0.65f, 0.65f) : new Color(1f, 0.9f, 0.3f);
            GUI.Label(new Rect(cx - 150f, cy + 60f, 300f, 40f), IsBroken ? "KNIFE BROKEN" : $"[{KeyBindings.Label(GameAction.Melee)}]  STAB", promptStyle);
        }

        float remain = popupUntil - Time.unscaledTime;
        if (remain > 0f && !string.IsNullOrEmpty(popup))
        {
            Color c = popupColor;
            c.a = Mathf.Clamp01(remain * 2f);
            GUI.color = c;
            GUI.Label(new Rect(cx - 250f, cy - 120f, 500f, 50f), popup, popupStyle);
        }

        // Durability bar (above the health bar drawn by RE4Player)
        GUI.color = Color.white;
        RE4Hud.Knife(Durability / maxDurability, IsBroken, brokenRepairTime - (Time.time - brokenSince));
    }
}
