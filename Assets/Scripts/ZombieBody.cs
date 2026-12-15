using UnityEngine;

/// <summary>
/// Procedural animation, telegraph glow, blood and groans for the zombie body built by ZombieBuilder.
/// The brain is RE4Target (chase, swing/grab windups, parry, stagger, kick knockdown, death);
/// this component only reads its state and poses the bones to match.
/// </summary>
public class ZombieBody : MonoBehaviour
{
    // pose channels (degrees, except HipsY in metres). A = right side, B = left side.
    const int HipsY = 0, HipsZ = 1, HipsYaw = 2, SpX = 3, SpY = 4, SpZ = 5, NkX = 6, NkZ = 7, HdX = 8, HdY = 9, HdZ = 10, Jaw = 11,
              ShAX = 12, ShAY = 13, ShAZ = 14, ElA = 15, HaA = 16, ShBX = 17, ShBY = 18, ShBZ = 19, ElB = 20, HaB = 21,
              HpAX = 22, HpAZ = 23, KnA = 24, AnA = 25, HpBX = 26, HpBZ = 27, KnB = 28, AnB = 29, Curl = 30,
              HipsX = 31, HipsF = 32, N = 33; // hips pitch (deg) and forward offset (m), for falling over

    RE4Target target;
    ZombieRig rig;
    Light glow;
    int[] eyeSubs;          // eye submeshes of the skinned body
    Color[] eyeBase, eyeEmis;
    bool eyesDirty = true, tintWasOn;
    AudioSource voice;
    static AudioClip[] groanClips, shriekClips;
    AudioClip myGroan, myShriek; // each zombie keeps one voice
    AudioSource feet;            // made the first time this zombie is close enough to be heard walking
    int footStep;
    static Sfx.Bank dragSfx, crawlSfx, swingSfx, lungeSfx, bodyFallSfx;
    const float FeetRange = 18f;
    static MaterialPropertyBlock mpb;

    // LOD: far / off-screen zombies animate less often, settled corpses not at all.
    float pendingDt;
    int slot;
    bool farDetail, castShadows = true;

    RE4Target.State lastState;
    float t, phase, stateT, flinch, nextGroan;
    float wRun, vRun, wFly, vFly, wDive, vDive, flapPh;
    bool eyesSet, shrieked;
    float wWalk, wSwing, wGrab, wStagger, wKneel, wFall;
    float vWalk, vSwing, vGrab, vStagger, vKneel, vFall;
    float wCrawl, vCrawl;
    ZombieGore gore;
    ZombieRagdoll ragdoll;
    Vector3 moveVel, hitDir, hitPos;
    bool hitHead;
    float hitYaw;
    readonly float[] kA = new float[N], kB = new float[N];
    static CharacterController playerCC;
    Vector3 lastPos;
    readonly float[] P = new float[N], Q = new float[N];
    // Springs between the target pose (P) and what is shown (O): limbs lag, overshoot and settle
    // instead of snapping, which gives follow-through and a loose, floppy feel.
    readonly float[] O = new float[N], Vel = new float[N];
    bool springsReady;
    float seed, lastYaw, yawRate, accel, lastSpeed;
    // per-channel spring frequency (Hz) and damping ratio: core stiff, extremities floppy
    static readonly float[] Hz = { 6f, 4f, 4f, 3.5f, 3.5f, 3.5f, 3f, 3f, 3.2f, 3.2f, 3.2f, 5f,
                                   2.4f, 2.4f, 2.4f, 2.8f, 3.2f, 2.4f, 2.4f, 2.4f, 2.8f, 3.2f,
                                   9f, 9f, 9f, 9f, 9f, 9f, 9f, 9f, 3.5f, 5f, 5f };
    static readonly float[] Zeta = { 0.85f, 0.7f, 0.7f, 0.65f, 0.65f, 0.65f, 0.5f, 0.5f, 0.45f, 0.45f, 0.45f, 0.4f,
                                     0.42f, 0.5f, 0.5f, 0.4f, 0.35f, 0.42f, 0.5f, 0.5f, 0.4f, 0.35f,
                                     0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.45f, 0.55f, 0.9f };

    public void Init(RE4Target owner, ZombieRig bones, float timeOffset)
    {
        target = owner;
        rig = bones;
        t = timeOffset;
        seed = timeOffset * 13.7f;
        target.Damaged += OnDamaged;
        target.Striking += OnStriking;
        target.Noticed += OnNoticed;
        target.Died += OnDied;
        target.KnockedDown += OnKnockedDown;
        target.Ragdolling += OnRagdolled;
        ragdoll = new ZombieRagdoll(rig); // built now, in the rest pose, so joint limits are neutral
        gore = gameObject.AddComponent<ZombieGore>();
        gore.Init(target, rig, ragdoll);

        // the telegraph colour lights up the eyes through a property block (no per-zombie materials to leak)
        if (mpb == null) mpb = new MaterialPropertyBlock();
        eyeSubs = ZombieBuilder.EyeSubmeshes;
        var mats = rig.skin.sharedMaterials;
        eyeBase = new Color[eyeSubs.Length];
        eyeEmis = new Color[eyeSubs.Length];
        for (int i = 0; i < eyeSubs.Length; i++)
        {
            var m = mats[eyeSubs[i]];
            eyeBase[i] = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
        }
        slot = Random.Range(0, 8);

        glow = new GameObject("TelegraphGlow").AddComponent<Light>();
        glow.transform.SetParent(rig.spine, false);
        glow.transform.localPosition = new Vector3(0f, 0.45f, 0.35f);
        glow.type = LightType.Point;
        glow.range = 2.6f;
        glow.shadows = LightShadows.None;
        glow.enabled = false;

        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 1f;
        voice.rolloffMode = AudioRolloffMode.Logarithmic; // natural inverse-distance falloff
        voice.minDistance = 1.5f;
        voice.maxDistance = 28f;                          // beyond this Groan() skips playing
        voice.dopplerLevel = 0.5f;
        voice.volume = 0.9f;
        voice.playOnAwake = false;
        voice.priority = 200; // groans are the first voices dropped when the mixer runs out
        if (groanClips == null || !groanClips[0])
        {
            groanClips = new AudioClip[4];
            for (int i = 0; i < groanClips.Length; i++) groanClips[i] = Sfx.Groan(i);
            shriekClips = new[] { Sfx.Shriek(0), Sfx.Shriek(1) };
        }
        myGroan = groanClips[Random.Range(0, groanClips.Length)];
        myShriek = shriekClips[Random.Range(0, shriekClips.Length)];
        nextGroan = Time.time + Random.Range(1f, 6f);
        lastPos = transform.position;
        if (dragSfx == null)
        {
            dragSfx = Sfx.ZombieDrag(); crawlSfx = Sfx.CrawlSlap();
            swingSfx = Sfx.ZombieSwing(); lungeSfx = Sfx.ZombieLunge(); bodyFallSfx = Sfx.BodyFall();
        }
    }

    /// <summary>Resets everything for a pooled zombie coming back as a new one (RE4Target.ReviveAsZombie).</summary>
    public void Revive(int variant, float timeOffset)
    {
        ZombieBuilder.SetVariant(rig, variant);
        t = timeOffset;
        seed = timeOffset * 13.7f;
        lastState = RE4Target.State.Active;
        stateT = flinch = phase = pendingDt = 0f;
        footStep = 0;
        wRun = vRun = wFly = vFly = wDive = vDive = wWalk = wSwing = wGrab = wStagger = wKneel = wFall = 0f;
        vWalk = vSwing = vGrab = vStagger = vKneel = vFall = 0f;
        System.Array.Clear(O, 0, N);
        System.Array.Clear(Vel, 0, N);
        springsReady = false;
        ragdoll.Deactivate(); // was lying ragdolled when it was pooled
        gore.Regrow();
        wCrawl = vCrawl = 0f;
        gore.Regrow();
        wCrawl = vCrawl = 0f;
        moveVel = Vector3.zero;
        eyesSet = shrieked = tintWasOn = false;
        eyesDirty = true;
        yawRate = accel = lastSpeed = 0f;
        lastPos = transform.position;
        lastYaw = transform.eulerAngles.y;
        glow.enabled = false;
        nextGroan = Time.time + Random.Range(1f, 6f);
    }

    // ------------------------------------------------------------------ budgets shared by all zombies
    static Vector3 viewPos;
    static int viewFrame = -1, lightFrame = -1, lightsUsed;
    const int MaxGlowLights = 4;
    static float groanTokens = 8f, groanTokenTime;

    static Vector3 ViewerPos()
    {
        if (viewFrame != Time.frameCount)
        {
            viewFrame = Time.frameCount;
            var cam = Camera.main;
            viewPos = cam ? cam.transform.position : new Vector3(1e6f, 0f, 0f);
        }
        return viewPos;
    }

    /// <summary>Only a few telegraph point lights per frame; the eyes still glow on the rest.</summary>
    static bool TakeGlowLight()
    {
        if (lightFrame != Time.frameCount) { lightFrame = Time.frameCount; lightsUsed = 0; }
        return lightsUsed++ < MaxGlowLights;
    }

    /// <summary>Footfalls share a budget of ~24 a second across the horde (the nearest get heard; a crowd still sounds like a crowd).</summary>
    static float stepTokens = 12f, stepTokenTime;
    static bool TakeStep()
    {
        float now = Time.time;
        stepTokens = Mathf.Min(12f, stepTokens + (now - stepTokenTime) * 24f);
        stepTokenTime = now;
        if (stepTokens < 1f) return false;
        stepTokens -= 1f;
        return true;
    }

    /// <summary>Shamblers plant one foot and drag the other; sprinters pound; crawlers slap the ground hand over hand.</summary>
    void Footfall(int step, bool running)
    {
        if (!TakeStep()) return;
        if (!feet)
        {
            feet = gameObject.AddComponent<AudioSource>();
            feet.playOnAwake = false;
            feet.spatialBlend = 1f;
            feet.rolloffMode = AudioRolloffMode.Logarithmic;
            feet.minDistance = 1f;
            feet.maxDistance = FeetRange;
            feet.dopplerLevel = 0f;
            feet.priority = 220;                      // dropped before groans and anything of the player's
            feet.pitch = Random.Range(0.85f, 1.02f);  // heavier bodies, lower footfalls
        }
        if (target.Crawling) { feet.PlayOneShot(crawlSfx.Next(), 0.8f); return; }
        if (!running && (step & 1) == 1) { feet.PlayOneShot(dragSfx.Next(), 0.6f); return; } // the dragged left leg

        Vector3 o = transform.position + Vector3.up * 0.1f;
        var surf = Physics.Raycast(o, Vector3.down, out var h, 0.5f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                   && !h.collider.GetComponent<TargetHitbox>()
            ? Sfx.SurfaceOf(h.collider, h.point) : Sfx.SurfaceOf(null, o);
        feet.PlayOneShot(Sfx.SharedFootstep(surf).Next(), running ? 1f : 0.55f);
    }

    /// <summary>Idle groans share a budget of ~6 a second across the whole horde.</summary>
    static bool TakeGroan()
    {
        float now = Time.time;
        groanTokens = Mathf.Min(8f, groanTokens + (now - groanTokenTime) * 6f);
        groanTokenTime = now;
        if (groanTokens < 1f) return false;
        groanTokens -= 1f;
        return true;
    }

    void OnDestroy()
    {
        if (!target) return;
        target.Damaged -= OnDamaged; target.Striking -= OnStriking; target.Noticed -= OnNoticed; target.Died -= OnDied; target.KnockedDown -= OnKnockedDown; target.Ragdolling -= OnRagdolled;
    }

    void OnNoticed() { if (!target.sprinter) Groan(1.1f); } // sprinters shriek instead

    /// <summary>The swing / lunge carries a snarl, so it goes out on the voice (cutting off any groan).</summary>
    void OnStriking(bool grab)
    {
        if (!voice) return;
        Speak(grab ? lungeSfx.Next() : swingSfx.Next(), Random.Range(0.94f, 1.06f));
    }

    float fellAt = -10f;
    void FallSound()
    {
        if (Time.time - fellAt < 1.5f) return; // a kick that kills raises both KnockedDown and Died
        fellAt = Time.time;
        Sfx.PlayAt(bodyFallSfx.Next(), transform.position + Vector3.up * 0.3f, 1f, 2f);
    }

    void OnDied(RE4Target _)
    {
        if (lastState != RE4Target.State.Knockdown) FallSound(); // already on the ground: no second fall
        // Go ragdoll, keeping the walk's momentum and thrown along the killing blow
        bool kicked = target.LastHitKnockdown;
        Vector3 dir = hitDir; dir.y = 0f;
        dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -transform.forward;
        float dmg = target.LastDamage;
        if (target.LastDropKick != Vector3.zero)
        {
            // Drop-kicked to death: sent flying, harder than a live one.
            Vector3 launch = target.LastDropKick * 1.25f;
            ragdoll.Activate(moveVel * 0.3f + launch, Flat(launch) * 90f, ragdoll.Chest, PlayerCollider());
            glow.enabled = false;
            return;
        }
        Vector3 vel = moveVel + dir * (kicked ? 4.5f : 0.6f + 0.15f * dmg) + Vector3.up * (kicked ? 1.8f : 0.4f);
        var part = hitHead ? ragdoll.Head : ragdoll.Chest;
        float punch = kicked ? 60f : (hitHead ? 12f : 20f) + 4f * dmg;
        ragdoll.Activate(vel, dir * punch, part, PlayerCollider());
        glow.enabled = false;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero; }

    // ------------------------------------------------------------------ drop kick: live ragdoll, then get up

    float ragdolledAt;

    // Get-up blend: the bones start where the ragdoll left them and ease into the animated pose.
    const float GetUpBlendTime = 0.5f;
    float getUpBlendStart = -10f;
    Vector3 gbHipsPos;
    Quaternion gbHipsRot;
    Transform[] gbBones;
    Quaternion[] gbLocal;

    void CaptureRagdollPose()
    {
        if (gbBones == null)
        {
            gbBones = new[] { rig.spine, rig.neck, rig.head, rig.shA, rig.elA, rig.shB, rig.elB,
                              rig.hipA, rig.kneeA, rig.ankleA, rig.hipB, rig.kneeB, rig.ankleB };
            gbLocal = new Quaternion[gbBones.Length];
        }
        gbHipsPos = rig.hips.position;
        gbHipsRot = rig.hips.rotation;
        for (int i = 0; i < gbBones.Length; i++) gbLocal[i] = gbBones[i].localRotation;
        getUpBlendStart = Time.time;
    }

    /// <summary>After Apply: pull the shown pose back toward where the ragdoll lay, fading out.</summary>
    void BlendFromRagdoll()
    {
        float u = (Time.time - getUpBlendStart) / GetUpBlendTime;
        if (u >= 1f || gbBones == null) return;
        float w = 1f - Ease(u); // weight of the ragdoll pose
        rig.hips.SetPositionAndRotation(Vector3.Lerp(rig.hips.position, gbHipsPos, w),
                                        Quaternion.Slerp(rig.hips.rotation, gbHipsRot, w));
        for (int i = 0; i < gbBones.Length; i++)
            gbBones[i].localRotation = Quaternion.Slerp(gbBones[i].localRotation, gbLocal[i], w);
    }
    /// <summary>How long into the knockdown (FallPose) the zombie is when it starts getting up off its back.</summary>
    const float GetUpFrom = 1.2f;

    void OnRagdolled(Vector3 launch)
    {
        FallSound();
        ragdolledAt = Time.time;
        if (target.LastHitSweep)
        {
            // Slide tackle: feet swept out along the slide, upper body pitches over the other way.
            Vector3 f = Flat(launch);
            ragdoll.Activate(moveVel * 0.2f + Vector3.up * 1.2f, f * 45f, ragdoll.Hips, PlayerCollider());
            ragdoll.Chest.AddForce(-f * 25f + Vector3.down * 10f, ForceMode.Impulse);
        }
        else ragdoll.Activate(moveVel * 0.3f + launch, Flat(launch) * 70f, ragdoll.Chest, PlayerCollider());
        glow.enabled = false;
    }

    /// <summary>Once the body has come to rest, hand it back to the animation, lying where it landed.</summary>
    void TickRagdollRecovery()
    {
        float since = Time.time - ragdolledAt;
#if UNITY_6000_0_OR_NEWER
        Vector3 v = ragdoll.Hips.linearVelocity;
#else
        Vector3 v = ragdoll.Hips.velocity;
#endif
        if (since < 1.3f || (since < 4.5f && v.sqrMagnitude > 0.3f * 0.3f)) return;

        // The lying pose (KLie) has the hips 0.6 m behind the root and the head further back along -forward.
        Vector3 hips = ragdoll.Hips.position;
        Vector3 d = Flat(ragdoll.Head.position - hips);
        if (d == Vector3.zero) d = -transform.forward;
        CaptureRagdollPose(); // before Deactivate puts the bones back in their rest positions
        ragdoll.Deactivate();
        target.EndRagdoll(hips - d * 0.6f, -d, Mathf.Max(0.5f, target.knockdownTime - GetUpFrom));

        // Resume the knockdown lying flat, then climb up; the pose snaps to lying (no springs from the old pose).
        lastState = RE4Target.State.Knockdown;
        stateT = GetUpFrom;
        wFall = 1f; vFall = 0f;
        springsReady = false;
        lastPos = transform.position;
        moveVel = Vector3.zero;
    }

    public static CharacterController PlayerCollider()
    {
        if (!playerCC)
        {
#if UNITY_2023_1_OR_NEWER
            var p = FindAnyObjectByType<RE4Player>();
#else
            var p = FindObjectOfType<RE4Player>();
#endif
            if (p) playerCC = p.GetComponent<CharacterController>();
        }
        return playerCC;
    }

    /// <summary>The kick shoved the root back and turned it: start the shown pose where the body was,
    /// so the springs carry it back through the air instead of teleporting.</summary>
    void OnKnockedDown()
    {
        FallSound();
        if (!springsReady) return;
        Vector3 local = transform.InverseTransformPoint(hitPos);
        O[HipsF] += local.z;
        O[HipsYaw] += Mathf.DeltaAngle(transform.eulerAngles.y, hitYaw);
        Vel[HipsX] -= 120f;
        lastPos = transform.position;
    }

    void OnDamaged(bool head, Vector3 dir)
    {
        hitDir = dir; hitHead = head; hitPos = transform.position; hitYaw = transform.eulerAngles.y;
        // kick the springs so the hit visibly travels through the body
        float side = Vector3.Dot(dir, transform.right) >= 0f ? 1f : -1f;
        Vel[SpX] -= head ? 120f : 260f; Vel[SpZ] -= side * Random.Range(60f, 160f);
        Vel[NkX] -= head ? 380f : 120f; Vel[HdX] -= head ? 650f : 180f; Vel[HdY] += Random.Range(-200f, 200f);
        Vel[ShAX] += Random.Range(150f, 380f); Vel[ShBX] += Random.Range(150f, 380f);
        Vel[ElA] -= Random.Range(100f, 300f); Vel[ElB] -= Random.Range(100f, 300f);
        Vel[Jaw] += 250f; Vel[HipsY] -= 0.25f;
        var at = head ? rig.head.position : rig.spine.TransformPoint(new Vector3(0f, 0.3f, 0.12f));
        Bleed(at, dir, head ? 14 : 8);
        if (!head) flinch = 1f;
        if (head || !target.IsAlive) Groan(target.IsAlive ? 1.25f : 0.7f);
    }

    // ------------------------------------------------------------------ animation
    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static void Blend(float[] a, float[] b, float w) { for (int i = 0; i < N; i++) a[i] = Mathf.Lerp(a[i], b[i], w); }
    // blend weights ease in and out (critically damped) rather than ramping linearly
    static float W(ref float w, ref float v, bool on, float up, float down, float dt)
    {
        w = Mathf.Clamp01(Mathf.SmoothDamp(w, on ? 1f : 0f, ref v, 1.6f / (on ? up : down), Mathf.Infinity, dt));
        return w;
    }
    /// <summary>Smooth organic wobble in [-1, 1].</summary>
    float Nz(float freq, float ch) => (Mathf.PerlinNoise(t * freq + seed, ch * 7.31f) - 0.5f) * 2f;

    void Update()
    {
        if (rig == null) return;
        if (ragdoll.Active)
        {
            if (!target.IsAlive) return; // physics owns the body now
            if (target.Ragdolled) { TickRagdollRecovery(); return; } // drop-kicked: flying, then lying
            ragdoll.Deactivate();         // respawned
            gore.Regrow();
            springsReady = false;
            lastPos = transform.position;
        }
        var st = target.CurrentState;
        pendingDt += Time.deltaTime;

        // A corpse that has finished falling and settling doesn't need animating.
        if (st == RE4Target.State.Dead && lastState == st && stateT > 2.5f) return;

        float d2 = (transform.position - ViewerPos()).sqrMagnitude;
        bool shadows = d2 < 30f * 30f;
        if (shadows != castShadows)
        {
            castShadows = shadows;
            rig.skin.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        farDetail = d2 > 10f * 10f;
        int every = !rig.skin.isVisible ? 8 : d2 < 15f * 15f ? 1 : d2 < 35f * 35f ? 2 : 4;
        if (every > 1 && (Time.frameCount + slot) % every != 0) return;

        float dt = Mathf.Min(pendingDt, 0.1f);
        pendingDt = 0f;
        t += dt;

        if (st != lastState) { lastState = st; stateT = 0f; if (st == RE4Target.State.Windup) Groan(target.IsGrabAttack ? 0.9f : 1.15f); }
        else stateT += dt;

        Vector3 d = transform.position - lastPos; d.y = 0f;
        float speed = dt > 0f ? d.magnitude / dt : 0f;
        lastPos = transform.position;
        if (dt > 0f) moveVel = Vector3.Lerp(moveVel, d / dt, 1f - Mathf.Exp(-10f * dt));
        float yaw = transform.eulerAngles.y;
        yawRate = Mathf.Lerp(yawRate, dt > 0f ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f, 1f - Mathf.Exp(-10f * dt));
        lastYaw = yaw;
        accel = Mathf.Lerp(accel, dt > 0f ? (speed - lastSpeed) / dt : 0f, 1f - Mathf.Exp(-8f * dt));
        lastSpeed = speed;
        bool flying = target.IsFlying;
        bool walking = !flying && st == RE4Target.State.Active && speed > 0.15f && speed < 2.5f;
        bool running = !flying && st == RE4Target.State.Active && speed >= 2.5f;
        if (walking) phase += dt * (2.2f + speed * 3.2f);
        else if (running) phase += dt * (5f + speed * 1.4f);
        int fs = Mathf.FloorToInt(phase / Mathf.PI);   // a foot (or hand) lands each half cycle
        if (fs != footStep)
        {
            footStep = fs;
            if ((walking || running) && d2 < FeetRange * FeetRange) Footfall(fs, running);
        }

        if (!eyesSet)
        {
            eyesSet = true;
            eyesDirty = true;
            for (int i = 0; i < eyeEmis.Length; i++)
                eyeEmis[i] = target.flier ? ZombieWings.EyeColor * 6f                       // fliers: bright cyan, seen in the dark
                           : target.sprinter ? new Color(1f, 0.1f, 0.05f) * 2.5f : eyeBase[i]; // sprinters: red eyes
        }
        if ((target.sprinter || target.flier) && target.Aggro && !shrieked) { shrieked = true; Shriek(); }

        if (target.IsAlive && Time.time > nextGroan)
        {
            nextGroan = Time.time + Random.Range(3.5f, 8f);
            Groan(Random.Range(0.85f, 1.05f), idle: true);
        }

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
        P[Curl] = 0f; P[HipsX] = 0f; P[HipsF] = 0f;
        P[SpX] += Nz(0.35f, 1) * 4f; P[SpZ] += Nz(0.3f, 2) * 4f; P[SpY] += Nz(0.25f, 3) * 5f;
        P[NkX] += Nz(0.5f, 4) * 5f; P[NkZ] += Nz(0.4f, 5) * 7f;
        P[HdX] += Nz(0.7f, 6) * 6f; P[HdY] += Nz(0.45f, 7) * 14f; P[HdZ] += Nz(0.6f, 8) * 6f;
        P[ShAX] += Nz(0.5f, 9) * 8f; P[ShAZ] += Nz(0.4f, 10) * 5f; P[ElA] += Nz(0.6f, 11) * 8f; P[HaA] += Nz(0.8f, 12) * 10f;
        P[ShBX] += Nz(0.5f, 13) * 8f; P[ShBZ] += Nz(0.4f, 14) * 5f; P[ElB] += Nz(0.6f, 15) * 8f; P[HaB] += Nz(0.8f, 16) * 10f;
        P[Jaw] += Nz(1.2f, 17) * 5f; P[Curl] += Nz(0.9f, 18) * 10f;
        P[HipsZ] += Nz(0.3f, 19) * 2f; P[HipsYaw] += Nz(0.25f, 20) * 3f;

        // shambling walk with a dragged left leg
        W(ref wWalk, ref vWalk, walking, 3f, 3f, dt);
        if (wWalk > 0f)
        {
            System.Array.Copy(P, Q, N);
            float ph = phase, sp = Mathf.Sin(ph), cp = Mathf.Cos(ph);
            Q[HipsY] = 0.965f + 0.016f * Mathf.Cos(2f * ph);
            Q[HipsYaw] += sp * 6f; Q[HipsZ] += sp * 4f; Q[SpY] -= sp * 7f; Q[SpX] += 6f;
            Q[HpAX] = -24f * sp; Q[KnA] = 8f + 38f * Mathf.Max(0f, cp); Q[AnA] = -(Q[HpAX] + Q[KnA]) * 0.6f;
            Q[HpBX] = 16f * sp; Q[KnB] = 6f + 16f * Mathf.Max(0f, -cp); Q[AnB] = -(Q[HpBX] + Q[KnB]) * 0.4f - 12f;
            Q[ShAX] += sp * 9f + Mathf.Sin(ph * 2f) * 4f; Q[ShBX] -= sp * 9f - Mathf.Sin(ph * 2f + 1f) * 4f;
            Q[ShAZ] += Mathf.Max(0f, -sp) * 6f; Q[ShBZ] -= Mathf.Max(0f, sp) * 6f;
            Q[ElA] += Mathf.Cos(ph * 2f) * 6f; Q[ElB] += Mathf.Cos(ph * 2f + 0.7f) * 6f;
            Q[SpZ] -= sp * 5f; Q[SpX] += Mathf.Abs(sp) * 3f;
            Q[NkZ] += sp * 5f; Q[NkX] += Mathf.Cos(2f * ph) * 3f; Q[HdX] -= Mathf.Cos(2f * ph) * 4f;
            Q[Jaw] += Mathf.Abs(sp) * 6f;
            Blend(P, Q, wWalk);
        }

        // flight: legs dangle, arms spread wide as wings and beat slowly; a hard fast beat for the windup,
        // swept back for the dive (ZombieWings stretches the membrane over whatever the arms do)
        W(ref wFly, ref vFly, flying, 4f, 3f, dt);
        bool flyWindup = flying && st == RE4Target.State.Windup;
        W(ref wDive, ref vDive, target.IsDiving, 5f, 2.5f, dt);
        flapPh += dt * (flyWindup ? 10f : 5.5f);
        if (wFly > 0f)
        {
            System.Array.Copy(P, Q, N);
            float sw = Mathf.Sin(a * 3f);
            float fl = Mathf.Sin(flapPh), up = Mathf.Max(0f, fl);
            float amp = flyWindup ? 48f : 34f, lift = flyWindup ? 12f : 0f;
            Q[HipsY] = 0.975f; Q[SpX] = 14f - fl * 4f;
            Q[HpAX] = 10f + sw * 8f; Q[KnA] = 25f + sw * 6f; Q[AnA] = 30f;
            Q[HpBX] = 4f - sw * 8f; Q[KnB] = 35f - sw * 6f; Q[AnB] = 30f;
            // arms out to the sides (Z), a little forward (Y), elbows folding on the upstroke
            Q[ShAZ] = 82f + lift + fl * amp; Q[ShBZ] = -Q[ShAZ];
            Q[ShAY] = -12f + fl * 6f; Q[ShBY] = -Q[ShAY];
            Q[ShAX] = -8f - fl * 6f; Q[ShBX] = Q[ShAX];
            Q[ElA] = -28f - up * 22f; Q[ElB] = Q[ElA];
            Q[HaA] = 4f + up * 10f; Q[HaB] = Q[HaA];
            Q[Curl] = 45f;
            Q[NkX] = -6f; Q[HdX] = 14f - fl * 4f; Q[Jaw] = 20f + Mathf.Abs(sw) * 10f + (flyWindup ? 15f : 0f);
            if (wDive > 0f)
            {   // stoop: wings swept back, head down
                float kd = wDive;
                Q[ShAZ] = Mathf.Lerp(Q[ShAZ], 62f, kd); Q[ShBZ] = -Q[ShAZ];
                Q[ShAY] = Mathf.Lerp(Q[ShAY], 50f, kd); Q[ShBY] = -Q[ShAY];
                Q[ElA] = Mathf.Lerp(Q[ElA], -15f, kd); Q[ElB] = Q[ElA];
                Q[HdX] = Mathf.Lerp(Q[HdX], -10f, kd); Q[Jaw] = Mathf.Lerp(Q[Jaw], 38f, kd);
            }
            Blend(P, Q, wFly);
        }

        // sprint: hard forward lean, long strides, arms flailing out ahead, mouth wide
        W(ref wRun, ref vRun, running, 5f, 4f, dt);
        if (wRun > 0f)
        {
            System.Array.Copy(P, Q, N);
            float ph = phase, sp = Mathf.Sin(ph), cp = Mathf.Cos(ph);
            Q[HipsY] = 0.94f + 0.03f * Mathf.Cos(2f * ph);
            Q[HipsYaw] += sp * 8f; Q[SpY] -= sp * 10f; Q[SpX] = 32f + Mathf.Cos(2f * ph) * 3f; Q[SpZ] = -sp * 4f;
            Q[HpAX] = -45f * sp - 10f; Q[KnA] = 15f + 70f * Mathf.Max(0f, cp); Q[AnA] = -(Q[HpAX] + Q[KnA]) * 0.5f;
            Q[HpBX] = 45f * sp - 10f; Q[KnB] = 15f + 70f * Mathf.Max(0f, -cp); Q[AnB] = -(Q[HpBX] + Q[KnB]) * 0.5f;
            Q[ShAX] = -85f + sp * 35f; Q[ShBX] = -85f - sp * 35f; Q[ShAZ] = 15f; Q[ShBZ] = -15f;
            Q[ElA] = -25f + cp * 15f; Q[ElB] = -25f - cp * 15f;
            Q[NkX] = -10f; Q[HdX] = -15f + Mathf.Cos(2f * ph) * 5f; Q[Jaw] = 30f + Mathf.Abs(sp) * 8f; Q[Curl] = 30f;
            Blend(P, Q, wRun);
        }

        // overhead swing: arms rear back during the windup (parry cue), slam down on the strike
        bool wingsUp = target.flier && (flying || target.IsDiving); // fliers telegraph with their wings instead
        bool swingWindup = st == RE4Target.State.Windup && !target.IsGrabAttack && !wingsUp;
        bool swingRecover = st == RE4Target.State.Recover && !target.IsGrabAttack && !wingsUp;
        W(ref wSwing, ref vSwing, swingWindup || swingRecover, 6f, 3f, dt);
        if (wSwing > 0f)
        {
            System.Array.Copy(P, Q, N);
            float k1 = swingWindup ? Ease(target.WindupProgress) : 1f, k2 = swingRecover ? Ease(stateT / 0.12f) : 0f;
            float Mix(float idle, float raise, float strike) => Mathf.Lerp(Mathf.Lerp(idle, raise, k1), strike, k2);
            Q[ShAX] = Mix(P[ShAX], -150f, -50f); Q[ShBX] = Mix(P[ShBX], -145f, -44f);
            Q[ShAZ] = Mix(P[ShAZ], 18f, 4f); Q[ShBZ] = Mix(P[ShBZ], -18f, -4f);
            Q[ElA] = Mix(P[ElA], -45f, -6f); Q[ElB] = Mix(P[ElB], -45f, -6f);
            Q[SpX] = Mix(P[SpX], -6f, 34f); Q[HdX] = Mix(P[HdX], -18f, 14f); Q[NkX] = Mix(P[NkX], -4f, 12f);
            Q[Jaw] = Mix(P[Jaw], 30f, 38f); Q[HipsY] = Mix(P[HipsY], 0.99f, 0.93f);
            Q[HpAX] = Mix(P[HpAX], 6f, -30f); Q[KnA] = Mix(P[KnA], 6f, 30f); Q[HpBX] = Mix(P[HpBX], -4f, 18f);
            Q[Curl] = Mix(0f, -20f, 30f);
            Blend(P, Q, wSwing);
        }

        // grab: hunch and reach out low with clawing hands, then lunge
        bool grabWindup = st == RE4Target.State.Windup && target.IsGrabAttack;
        bool grabRecover = st == RE4Target.State.Recover && target.IsGrabAttack;
        W(ref wGrab, ref vGrab, grabWindup || grabRecover, 6f, 2.5f, dt);
        if (wGrab > 0f)
        {
            System.Array.Copy(P, Q, N);
            float k1 = grabWindup ? Ease(target.WindupProgress) : 1f, k2 = grabRecover ? Ease(stateT / 0.15f) : 0f;
            float Mix(float idle, float reach, float lunge) => Mathf.Lerp(Mathf.Lerp(idle, reach, k1), lunge, k2);
            float claw = grabWindup ? Mathf.Sin(a * 14f) * 10f : 0f;
            Q[ShAX] = Mix(P[ShAX], -70f, -95f); Q[ShBX] = Mix(P[ShBX], -70f, -95f);
            Q[ShAZ] = Mix(P[ShAZ], 26f, 12f); Q[ShBZ] = Mix(P[ShBZ], -26f, -12f);
            Q[ElA] = Mix(P[ElA], -30f, -5f) + claw; Q[ElB] = Mix(P[ElB], -30f, -5f) - claw;
            Q[SpX] = Mix(P[SpX], 30f, 42f); Q[NkX] = Mix(P[NkX], -8f, -12f); Q[HdX] = Mix(P[HdX], -20f, -16f);
            Q[Jaw] = Mix(P[Jaw], 34f, 40f); Q[HipsY] = Mix(P[HipsY], 0.9f, 0.88f);
            Q[HpAX] = Mix(P[HpAX], -25f, -40f); Q[KnA] = Mix(P[KnA], 35f, 40f); Q[HpBX] = Mix(P[HpBX], 10f, 25f); Q[KnB] = Mix(P[KnB], 25f, 15f);
            Q[Curl] = Mix(0f, 35f + claw * 2f, 50f);
            Blend(P, Q, wGrab);
        }

        // stagger (headshot / parry): head snaps back, arms flail; when open for a kick it reels on its heels
        bool stag = st == RE4Target.State.Stagger && !target.IsKneeling;
        float stagAmt = target.IsOpen ? 1f : 0.35f;
        W(ref wStagger, ref vStagger, stag, 6f, 1.8f, dt); // eases in on the hit, drifts back out
        if (wStagger > 0f)
        {
            System.Array.Copy(P, Q, N);
            float u = stateT;
            // the jolt settles into a slow, dazed reel: big sharp motion first, then lazy drifting wobble
            float jolt = Mathf.Exp(-u * 2.2f), daze = 1f - jolt;
            float d1 = Mathf.Sin(u * 2.6f), dz2 = Mathf.Sin(u * 1.9f + 1.3f), n1 = Nz(0.7f, 41), n2 = Nz(0.6f, 42);
            Q[HdX] = -32f * jolt - 14f * daze + d1 * 5f; Q[NkX] = -18f * jolt - 6f * daze; Q[HdY] = 14f + n1 * 10f;
            Q[SpX] = -10f * jolt + 4f * daze; Q[SpZ] = 9f * jolt + dz2 * 6f;
            Q[ShAX] = -135f * jolt - 45f * daze + d1 * 12f + n2 * 8f; Q[ShAZ] = 30f; Q[ElA] = -55f + dz2 * 10f;
            Q[ShBX] = -25f + dz2 * 10f + n1 * 8f; Q[ShBZ] = -35f; Q[ElB] = -30f;
            Q[Jaw] = 30f; Q[HipsY] = 0.95f;
            Q[HpAX] = -20f; Q[KnA] = 25f; Q[HpBX] = 15f; Q[KnB] = 18f; Q[Curl] = 30f;
            Blend(P, Q, wStagger * stagAmt);
        }

        // leg shot: drop to one knee, clutching forward, open for a kick
        bool kneel = target.IsKneeling;
        W(ref wKneel, ref vKneel, kneel, 7f, 2.5f, dt);
        if (wKneel > 0f)
        {
            System.Array.Copy(P, Q, N);
            Q[HipsY] = 0.52f; Q[HipsYaw] = 0f; Q[HipsZ] = 0f;
            Q[HpAX] = -80f; Q[HpAZ] = 4f; Q[KnA] = 80f; Q[AnA] = 0f;
            Q[HpBX] = 4f; Q[HpBZ] = -4f; Q[KnB] = 95f; Q[AnB] = 35f;
            Q[SpX] = 26f; Q[SpZ] = 0f; Q[NkX] = 12f; Q[HdX] = 6f + Mathf.Sin(a * 3f) * 4f;
            Q[ShAX] = -30f; Q[ShAZ] = 10f; Q[ElA] = -15f; Q[ShBX] = -15f; Q[ShBZ] = -8f; Q[ElB] = -10f;
            Q[Jaw] = 18f + Mathf.Sin(a * 4f) * 6f; Q[Curl] = 25f;
            Blend(P, Q, wKneel);
        }

        // knocked down by a kick / blast: stumble back, slam into the ground, writhe, climb back up
        bool down = st == RE4Target.State.Knockdown;
        W(ref wFall, ref vFall, down, 16f, 4f, dt);
        if (wFall > 0f)
        {
            System.Array.Copy(P, Q, N);
            FallPose(down ? stateT : 999f, target.knockdownTime, a);
            Blend(P, Q, wFall);
        }

        // lost a leg: belly-crawl, hauling itself along hand over hand, head craned up at you
        bool crawl = target.Crawling;
        W(ref wCrawl, ref vCrawl, crawl, 5f, 4f, dt);
        if (wCrawl > 0f)
        {
            System.Array.Copy(P, Q, N);
            float ph = phase, sp = Mathf.Sin(ph), mv = wWalk;
            Q[HipsX] = 80f; Q[HipsY] = 0.2f; Q[HipsF] = -0.35f; Q[HipsZ] = sp * 5f * mv; Q[HipsYaw] = sp * 6f * mv;
            Q[SpX] = -12f; Q[SpY] = -sp * 6f * mv; Q[SpZ] = sp * 4f * mv;
            Q[NkX] = -28f; Q[NkZ] = 0f; Q[HdX] = -20f + Nz(0.7f, 40) * 6f; Q[HdY] = P[HdY] * 0.5f; Q[HdZ] = 0f;
            Q[Jaw] = 25f + Mathf.Abs(sp) * 10f;
            // arms reach forward to the ground and pull, alternating
            Q[ShAX] = -125f + sp * 30f * mv; Q[ShAY] = 0f; Q[ShAZ] = 20f; Q[ElA] = -20f - Mathf.Max(0f, -sp) * 50f * mv;
            Q[ShBX] = -125f - sp * 30f * mv; Q[ShBY] = 0f; Q[ShBZ] = -20f; Q[ElB] = -20f - Mathf.Max(0f, sp) * 50f * mv;
            // legs (what's left of them) drag behind
            Q[HpAX] = 8f + sp * 6f * mv; Q[HpAZ] = 6f; Q[KnA] = 20f + Mathf.Max(0f, sp) * 25f * mv; Q[AnA] = 35f;
            Q[HpBX] = 8f - sp * 6f * mv; Q[HpBZ] = -6f; Q[KnB] = 20f + Mathf.Max(0f, -sp) * 25f * mv; Q[AnB] = 35f;
            Q[Curl] = 40f;

            // attack: rear up on one arm and claw down with the other
            bool cw = st == RE4Target.State.Windup, cr = st == RE4Target.State.Recover;
            if (cw || cr)
            {
                float k1 = cw ? Ease(target.WindupProgress) : 1f, k2 = cr ? Ease(stateT / 0.12f) : 0f;
                float Mix(float idle, float raise, float strike) => Mathf.Lerp(Mathf.Lerp(idle, raise, k1), strike, k2);
                Q[SpX] = Mix(Q[SpX], -35f, -5f); Q[HipsY] = Mix(Q[HipsY], 0.26f, 0.2f);
                Q[ShAX] = Mix(Q[ShAX], -195f, -125f); Q[ElA] = Mix(Q[ElA], -40f, -5f);
                Q[ShBX] = Mix(Q[ShBX], -55f, -90f); Q[ElB] = Mix(Q[ElB], -10f, -20f);
                Q[NkX] = Mix(Q[NkX], -35f, -20f); Q[Jaw] = Mix(Q[Jaw], 35f, 40f); Q[Curl] = Mix(40f, 20f, 50f);
            }
            if (st == RE4Target.State.Stagger) { Q[HdX] -= 25f; Q[SpX] -= 10f; Q[Jaw] = 35f; } // head snaps back
            Blend(P, Q, wCrawl);
        }

        // body-shot / knife flinch (additive)
        flinch = Mathf.MoveTowards(flinch, 0f, dt * 3.5f);
        P[SpX] -= 6f * flinch; P[HdX] -= 5f * flinch; P[HipsY] -= 0.01f * flinch;

        // inertia: lean into turns with the head lagging behind, sway back when starting to walk
        if (st != RE4Target.State.Dead && st != RE4Target.State.Knockdown)
        {
            float turn = Mathf.Clamp(yawRate, -150f, 150f);
            P[SpZ] -= turn * 0.06f; P[HipsZ] -= turn * 0.03f; P[HdY] -= turn * 0.12f; P[NkZ] -= turn * 0.04f;
            P[ShAZ] += turn * 0.05f; P[ShBZ] += turn * 0.05f;
            float acc = Mathf.Clamp(accel, -4f, 4f);
            P[SpX] -= acc * 3f; P[HdX] += acc * 2f;
        }

        Spring(dt);
        Apply(a);
        BlendFromRagdoll();
        Telegraph();
    }

    static bool Ok(float x) => Mathf.Abs(x) < 1e6f; // false for NaN / Infinity
    // ------------------------------------------------------------------ knockdown sequence
    const int KStand = 0, KStumble = 1, KLie = 2, KSit = 3, KCrouch = 4;

    /// <summary>Fills Q with the knockdown pose 'u' seconds in, out of 'total' (P is the standing pose).</summary>
    void FallPose(float u, float total, float a)
    {
        const float tStumble = 0.2f, tLand = 0.55f, sitUp = 0.45f, toCrouch = 0.45f, stand = 0.45f;
        float tUp = Mathf.Max(tLand + 0.3f, total - (sitUp + toCrouch + stand));
        // writhing fades in after the impact and out as it starts to get up
        float writhe = Ease((u - tLand) / 0.4f) * (1f - Ease((u - tUp) / 0.3f));

        if (u < tStumble) Seg(KStand, KStumble, Ease(u / tStumble), writhe, a);
        else if (u < tLand) { float x = (u - tStumble) / (tLand - tStumble); Seg(KStumble, KLie, x * x, writhe, a); } // gravity: accelerate into the ground
        else if (u < tUp) Seg(KLie, KLie, 0f, writhe, a);
        else if (u < tUp + sitUp) Seg(KLie, KSit, Ease((u - tUp) / sitUp), writhe, a);
        else if (u < tUp + sitUp + toCrouch) Seg(KSit, KCrouch, Ease((u - tUp - sitUp) / toCrouch), writhe, a);
        else if (u < total) Seg(KCrouch, KStand, Ease((u - tUp - sitUp - toCrouch) / stand), writhe, a);
        // else: standing (Q already holds P)
    }

    void Seg(int from, int to, float x, float writhe, float a)
    {
        Key(kA, from, writhe, a);
        Key(kB, to, writhe, a);
        for (int i = 0; i < N; i++) Q[i] = Mathf.Lerp(kA[i], kB[i], x);
    }

    void Key(float[] k, int which, float w, float a)
    {
        System.Array.Copy(P, k, N);
        float S(float f, float o = 0f) => Mathf.Sin(a * f + o);
        switch (which)
        {
            case KStumble: // knocked off balance: hips buckle, arms fly up, head whips back
                k[HipsX] = -22f; k[HipsY] = 0.62f; k[HipsF] = -0.25f; k[HipsZ] = 0f; k[HipsYaw] = 0f;
                k[SpX] = -14f; k[SpY] = 0f; k[SpZ] = 6f; k[NkX] = -10f; k[HdX] = -25f; k[HdY] = 0f; k[Jaw] = 35f;
                k[ShAX] = -140f; k[ShAZ] = 40f; k[ElA] = -30f; k[ShBX] = -115f; k[ShBZ] = -45f; k[ElB] = -40f;
                k[HpAX] = -45f; k[HpAZ] = 4f; k[KnA] = 95f; k[AnA] = 10f; k[HpBX] = -30f; k[HpBZ] = -4f; k[KnB] = 70f; k[AnB] = 5f;
                k[Curl] = 45f;
                break;
            case KLie: // flat on its back, arms splayed; writhes, lifts its head and paws at the air
                k[HipsX] = -88f; k[HipsY] = 0.17f; k[HipsF] = -0.6f; k[HipsZ] = S(1.1f) * 4f * w; k[HipsYaw] = 0f;
                k[SpX] = -2f + S(1.4f) * 5f * w; k[SpY] = 0f; k[SpZ] = S(1.7f) * 6f * w;
                k[NkX] = 18f + (0.5f + 0.5f * S(1.3f)) * 22f * w; k[NkZ] = 0f;
                k[HdX] = 8f; k[HdY] = 25f + S(0.9f) * 20f * w; k[HdZ] = 0f;
                k[Jaw] = 28f + S(6f) * 10f * w;
                k[ShAX] = -35f + S(2.1f) * 30f * w; k[ShAY] = 0f; k[ShAZ] = 65f; k[ElA] = -40f + S(2.7f) * 25f * w;
                k[ShBX] = -55f + S(1.8f, 1f) * 30f * w; k[ShBY] = 0f; k[ShBZ] = -55f; k[ElB] = -30f + S(2.4f, 2f) * 20f * w;
                k[HpAX] = -8f; k[HpAZ] = 8f; k[KnA] = 18f + Mathf.Max(0f, S(1.5f)) * 35f * w; k[AnA] = 20f;
                k[HpBX] = -15f + S(1.2f) * 10f * w; k[HpBZ] = -6f; k[KnB] = 30f + Mathf.Max(0f, S(1.5f, 2f)) * 30f * w; k[AnB] = 25f;
                k[Curl] = 40f + S(4f) * 20f * w;
                break;
            case KSit: // sits up propped on its hands, one knee drawn in to push off
                k[HipsX] = -42f; k[HipsY] = 0.17f; k[HipsF] = -0.45f; k[HipsZ] = 0f; k[HipsYaw] = 0f;
                k[SpX] = 10f; k[SpY] = 0f; k[SpZ] = 0f; k[NkX] = 10f; k[HdX] = -5f; k[HdY] = 0f; k[Jaw] = 25f;
                k[ShAX] = 45f; k[ShAZ] = 25f; k[ElA] = -5f; k[ShBX] = 40f; k[ShBZ] = -25f; k[ElB] = -5f;
                k[HpAX] = -98f; k[HpAZ] = 6f; k[KnA] = 130f; k[AnA] = -10f; k[HpBX] = -48f; k[HpBZ] = -6f; k[KnB] = 45f; k[AnB] = 20f;
                k[Curl] = 10f;
                break;
            case KCrouch: // up on one foot and one knee, a hand reaching for the ground, glaring at you
                k[HipsX] = 20f; k[HipsY] = 0.5f; k[HipsF] = -0.2f; k[HipsZ] = 0f; k[HipsYaw] = 0f;
                k[SpX] = 28f; k[SpY] = 0f; k[SpZ] = 0f; k[NkX] = -8f; k[HdX] = -18f; k[HdY] = 0f; k[Jaw] = 30f;
                k[ShAX] = -45f; k[ShAZ] = 15f; k[ElA] = -20f; k[ShBX] = -20f; k[ShBZ] = -12f; k[ElB] = -35f;
                k[HpAX] = -110f; k[HpAZ] = 6f; k[KnA] = 95f; k[AnA] = 5f; k[HpBX] = -40f; k[HpBZ] = -5f; k[KnB] = 120f; k[AnB] = 30f;
                k[Curl] = 30f;
                break;
        }
    }

    void Spring(float dt)
    {
        if (!springsReady) { System.Array.Copy(P, O, N); System.Array.Clear(Vel, 0, N); springsReady = true; return; }
        // attacks and hit reactions need to read crisply: stiffen the springs while they play
        float boost = 1f + 1.6f * Mathf.Max(Mathf.Max(wSwing, wGrab), wStagger) + 0.5f * wFall;
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 12); // h stays <= 1/120 s even on LOD frames (dt is clamped to 0.1 by Update)
        float h = dt / steps;
        for (int s = 0; s < steps; s++)
            for (int i = 0; i < N; i++)
            {
                // implicit Euler: stable for any stiffness / step size (explicit Euler blew up to NaN)
                float w = Hz[i] * boost * 2f * Mathf.PI;
                Vel[i] = (Vel[i] + h * w * w * (P[i] - O[i])) / (1f + 2f * Zeta[i] * w * h + w * w * h * h);
                O[i] += Vel[i] * h;
            }
        // never let a bad target pose poison the springs permanently
        for (int i = 0; i < N; i++)
            if (!Ok(O[i]) || !Ok(Vel[i])) { springsReady = false; break; }
        if (!springsReady)
            for (int i = 0; i < N; i++) { O[i] = Ok(P[i]) ? P[i] : 0f; Vel[i] = 0f; }
    }

    void Apply(float a)
    {
        var P = O; // show the sprung pose
        rig.hips.localPosition = new Vector3(0f, P[HipsY], P[HipsF]);
        rig.hips.localRotation = Quaternion.Euler(P[HipsX], P[HipsYaw], P[HipsZ]);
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
        if (farDetail) return; // fingers and eyes are too small to see from here
        for (int i = 0; i < rig.fingers.Count; i++)
            rig.fingers[i].localRotation = Quaternion.Euler(rig.fingerBase[i] + P[Curl] + Nz(1.6f, 30 + i) * 9f, 0f, rig.fingerZ[i]);
        for (int i = 0; i < rig.eyes.Count; i++)
            rig.eyes[i].localRotation = Quaternion.Euler(Mathf.Sin(a * 0.29f) * 8f, Mathf.Sin(a * 0.37f + i) * 14f, 0f);
    }

    /// <summary>Shows RE4Target's telegraph colour as a glow on the body and in the eyes.</summary>
    void Telegraph()
    {
        Color tint = target.Tint;
        bool on = tint.a > 0.02f;
        bool light = on && TakeGlowLight();
        glow.enabled = light;
        if (light) { glow.color = tint; glow.intensity = tint.a * 3f; }
        if (!on && !tintWasOn && !eyesDirty) return; // eyes unchanged
        tintWasOn = on;
        eyesDirty = false;
        for (int i = 0; i < eyeSubs.Length; i++)
        {
            rig.skin.GetPropertyBlock(mpb, eyeSubs[i]);
            mpb.SetColor("_EmissionColor", Color.Lerp(eyeEmis[i], tint * 4f, on ? tint.a : 0f));
            rig.skin.SetPropertyBlock(mpb, eyeSubs[i]);
        }
    }

    // ------------------------------------------------------------------ effects
    void Bleed(Vector3 point, Vector3 dir, int count)
    {
        for (int i = 0; i < count; i++)
            BloodDrop.Spawn(point, Random.Range(0.012f, 0.03f),
                            dir.normalized * Random.Range(0.5f, 2.5f) + Random.insideUnitSphere * 1.4f + Vector3.up * 0.8f);
    }

    void Groan(float pitch, bool idle = false)
    {
        if (!voice || !myGroan) return;
        if ((transform.position - ViewerPos()).sqrMagnitude > voice.maxDistance * voice.maxDistance) return; // inaudible anyway
        if (idle && (voice.isPlaying || !TakeGroan())) return; // idle groans never cut off a cry
        Speak(myGroan, pitch * Random.Range(0.94f, 1.06f));
    }

    void Shriek()
    {
        if (!voice || !myShriek) return;
        if ((transform.position - ViewerPos()).sqrMagnitude > 60f * 60f) return;
        Speak(myShriek, Random.Range(0.95f, 1.05f));
    }

    /// <summary>One throat, one sound: a new cry replaces the current one (PlayOneShot would stack them,
    /// and changing pitch mid-clip would bend the one already playing).</summary>
    void Speak(AudioClip clip, float pitch)
    {
        voice.Stop();
        voice.clip = clip;
        voice.pitch = pitch;
        voice.Play();
    }
}

/// <summary>Blood droplet: flies, falls, splats on the ground and fades. Pooled in a fixed ring.</summary>
public class BloodDrop : MonoBehaviour
{
    public Vector3 vel;
    float life = 8f;
    bool landed;

    // A fixed ring of drops: when it's full the oldest is reused, so a shotgun into a horde can't flood the scene.
    const int Capacity = 400;
    static readonly BloodDrop[] ring = new BloodDrop[Capacity];
    static int next;

    public static void Spawn(Vector3 point, float size, Vector3 velocity)
    {
        var d = ring[next];
        if (!d)
        {
            var go = Prims.Make(PrimitiveType.Sphere, null, point, Vector3.one, ZombieBuilder.BloodMaterial, false);
            go.name = "Blood";
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            d = ring[next] = go.AddComponent<BloodDrop>();
        }
        next = (next + 1) % Capacity;
        d.transform.SetPositionAndRotation(point, Quaternion.identity);
        d.transform.localScale = Vector3.one * size;
        d.vel = velocity;
        d.life = 8f;
        d.landed = false;
        d.gameObject.SetActive(true);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!landed)
        {
            vel += Vector3.down * 9.8f * dt;
            Vector3 from = transform.position, p = from + vel * dt;
            bool hitSurface = false;
            if (vel.y < 0f && Physics.Raycast(from, vel.normalized, out var hit, vel.magnitude * dt + 0.01f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && !hit.collider.TryGetComponent<TargetHitbox>(out _))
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
        if (life <= 0f) gameObject.SetActive(false);
    }
}
