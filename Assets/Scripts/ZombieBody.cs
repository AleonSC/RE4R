using UnityEngine;

/// <summary>
/// Procedural animation, telegraph glow, blood and groans for the zombie body built by ZombieBuilder.
/// The brain is RE4Target (chase, swing/grab windups, parry, stagger, kick knockdown, death);
/// this component only reads its state and poses the bones to match.
/// Layers, bottom to top: idle sway, one of four ways of walking (or the sprint), attacks, hit reactions, falls;
/// then springs that make it all lag and settle, then ZombieLegs, which plants the feet, then the gaze.
/// </summary>
public class ZombieBody : MonoBehaviour
{
    // pose channels (degrees, except HipsY / HipsF / HipsS in metres). A = right side, B = left side.
    // Signs: X + bends forward (arms and legs: back), Y + turns right, Z + tips to the left (arms: + is out for A, - for B).
    const int HipsY = 0, HipsZ = 1, HipsYaw = 2, SpX = 3, SpY = 4, SpZ = 5, NkX = 6, NkZ = 7, HdX = 8, HdY = 9, HdZ = 10, Jaw = 11,
              ShAX = 12, ShAY = 13, ShAZ = 14, ElA = 15, HaA = 16, ShBX = 17, ShBY = 18, ShBZ = 19, ElB = 20, HaB = 21,
              HpAX = 22, HpAZ = 23, KnA = 24, AnA = 25, HpBX = 26, HpBZ = 27, KnB = 28, AnB = 29, Curl = 30,
              HipsX = 31, HipsF = 32, // hips pitch (deg) and forward offset (m), for falling over
              HipsS = 33, NkY = 34, N = 35; // hips sideways (m, + right), neck turn

    RE4Target target;
    ZombieRig rig;
    ZombieLegs legs;
    Light glow;
    int[] eyeSubs;          // eye submeshes of the skinned body
    Color[] eyeBase, eyeEmis;
    bool eyesDirty = true, tintWasOn;
    AudioSource voice;
    static AudioClip[] groanClips, shriekClips;
    AudioClip myGroan, myShriek; // each zombie keeps one voice
    AudioSource feet;            // made the first time this zombie is close enough to be heard walking
    static Sfx.Bank dragSfx, crawlSfx, swingSfx, lungeSfx, tellSfx, grabTellSfx, bodyFallSfx, scuffSfx, landSfx;
    const float FeetRange = 18f;
    static MaterialPropertyBlock mpb;

    // LOD: far / off-screen zombies animate less often and wear a simpler mesh; settled corpses don't animate at all.
    float pendingDt;
    int slot;
    bool due;
    /// <summary>In somebody's view (or casting a shadow into it).</summary>
    public bool Visible => rig != null && rig.skin.isVisible;
    bool farDetail, castShadows = true;

    RE4Target.State lastState;
    float t, crawlPhase, stateT, flinch, nextGroan;
    float wRun, vRun, wFly, vFly, wDive, vDive, flapPh;
    bool eyesSet, shrieked;
    float wWalk, wSwing, wGrab, wStagger, wKneel, wFall, wCrawl, wReach, wLook, wPlant, wClimb;
    float vWalk, vSwing, vGrab, vStagger, vKneel, vFall, vCrawl, vReach, vLook, vPlant, vClimb;
    float climbK;                 // how far through a window it is, 0–1
    ZombieGore gore;
    ZombieRagdoll ragdoll;
    Vector3 moveVel;
    static CharacterController playerCC;
    static Transform playerEye;
    Vector3 lastPos;
    float stepUp;                 // the root snaps up kerbs and stairs: how far the body still has to rise (m)
    readonly float[] P = new float[N], Q = new float[N], kA = new float[N], kB = new float[N];
    // Springs between the target pose (P) and what is shown (O): limbs lag, overshoot and settle
    // instead of snapping, which gives follow-through and a loose, floppy feel.
    readonly float[] O = new float[N], Vel = new float[N];
    bool springsReady;
    float seed, lastYaw, yawRate, accel, lastSpeed;
    // per-channel spring frequency (Hz) and damping ratio: core stiff, extremities floppy
    static readonly float[] Hz = { 5f, 4f, 4f, 3.2f, 3.2f, 3.2f, 3f, 3f, 3f, 3f, 3f, 5f,
                                   2.3f, 2.3f, 2.3f, 2.6f, 3f, 2.1f, 2.1f, 2.1f, 2.4f, 2.8f,
                                   9f, 9f, 9f, 9f, 9f, 9f, 9f, 9f, 3.5f, 5f, 5f, 3.5f, 3f };
    static readonly float[] Zeta = { 0.75f, 0.7f, 0.7f, 0.6f, 0.65f, 0.6f, 0.5f, 0.5f, 0.45f, 0.55f, 0.45f, 0.4f,
                                     0.42f, 0.5f, 0.5f, 0.4f, 0.35f, 0.4f, 0.48f, 0.48f, 0.38f, 0.35f,
                                     0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.9f, 0.45f, 0.55f, 0.9f, 0.8f, 0.6f };

    // ------------------------------------------------------------------ four ways to walk
    struct Style
    {
        public ZombieLegs.Stride stride;
        /// <summary>Upper body: forward lean, how far it rolls and twists with each step, how much it dips and shifts its weight.</summary>
        public float lean, roll, twist, dip, shift, width, knees;
        /// <summary>How the head hangs (forward, sideways), and how freely it bobs.</summary>
        public float headX, headZ, nod;
        /// <summary>Arms reaching for you (shoulder X, Y, Z and elbow) and how much each one bothers to (0 hangs limp).</summary>
        public Vector4 armA, armB;
        public float reachA, reachB, swing;
        /// <summary>Jerkiness: how often it twitches.</summary>
        public float twitch;
    }

    static readonly Style[] Styles =
    {
        // the dragger: throws its weight over the good right leg and hauls the left one after it, one arm out
        new Style { stride = new ZombieLegs.Stride { length = 1f, dutyR = 0.72f, dutyL = 0.6f, liftR = 0.055f, liftL = 0.012f, toeR = 6f, toeL = 34f, hangR = 26f, hangL = 24f, left = 0.56f },
                    lean = 13f, roll = 9f, twist = 9f, dip = 0.026f, shift = 0.05f, width = 0.1f, knees = 0.1f, headX = 4f, headZ = 12f, nod = 1f,
                    armA = new Vector4(-78f, -4f, 8f, -16f), armB = new Vector4(-38f, 0f, -10f, -28f), reachA = 1f, reachB = 0.35f, swing = 9f, twitch = 0.2f },
        // the reacher: stiff little steps, rocking from foot to foot, both arms straight out
        new Style { stride = new ZombieLegs.Stride { length = 0.82f, dutyR = 0.68f, dutyL = 0.68f, liftR = 0.05f, liftL = 0.045f, toeR = 12f, toeL = 10f, hangR = 12f, hangL = 12f, left = 0.5f },
                    lean = 5f, roll = 8f, twist = 5f, dip = 0.012f, shift = 0.055f, width = 0.13f, knees = -0.1f, headX = -6f, headZ = -8f, nod = 0.7f,
                    armA = new Vector4(-86f, -7f, 4f, -9f), armB = new Vector4(-80f, 6f, -6f, -13f), reachA = 1f, reachB = 0.95f, swing = 5f, twitch = 0.1f },
        // the lurcher: pitched forward, always about to fall, catching itself; arms swinging loose
        new Style { stride = new ZombieLegs.Stride { length = 1.12f, dutyR = 0.63f, dutyL = 0.66f, liftR = 0.09f, liftL = 0.06f, toeR = 4f, toeL = 16f, hangR = 34f, hangL = 30f, left = 0.46f },
                    lean = 24f, roll = 6f, twist = 13f, dip = 0.034f, shift = 0.03f, width = 0.085f, knees = 0.16f, headX = 10f, headZ = 7f, nod = 1.7f,
                    armA = new Vector4(-58f, 0f, 6f, -26f), armB = new Vector4(-66f, 0f, -8f, -20f), reachA = 0.65f, reachB = 0.8f, swing = 22f, twitch = 0.15f },
        // the twitcher: hunched, head cocked, claws held up in front, uneven quick steps
        new Style { stride = new ZombieLegs.Stride { length = 0.9f, dutyR = 0.64f, dutyL = 0.6f, liftR = 0.075f, liftL = 0.085f, toeR = -4f, toeL = 2f, hangR = 20f, hangL = 26f, left = 0.44f },
                    lean = 17f, roll = 5f, twist = 10f, dip = 0.018f, shift = 0.028f, width = 0.08f, knees = 0.22f, headX = -4f, headZ = 19f, nod = 1.2f,
                    armA = new Vector4(-52f, -12f, 14f, -82f), armB = new Vector4(-64f, 8f, -16f, -66f), reachA = 0.9f, reachB = 1f, swing = 7f, twitch = 1f },
    };
    static readonly ZombieLegs.Stride RunStride = new ZombieLegs.Stride
        { length = 2.4f, dutyR = 0.36f, dutyL = 0.35f, liftR = 0.2f, liftL = 0.17f, toeR = 3f, toeL = 7f, hangR = 62f, hangL = 58f, left = 0.49f };

    Style gait;
    /// <summary>Per-zombie variation, each -1 to 1.</summary>
    float varA, varB, varC;

    /// <summary>Picks a way of walking and its little differences from the variant.</summary>
    void PickGait(int variant)
    {
        var rnd = new System.Random(variant * 131 + 7);
        float R() => (float)rnd.NextDouble() * 2f - 1f;
        varA = R(); varB = R(); varC = R();
        // the gaunt body lurches, the bloated one rocks; otherwise it's luck
        int body = ZombieSkins.ModelOf(variant), k = rnd.Next(0, 3) == 0 ? rnd.Next(0, 4) : body;
        gait = Styles[k];
        gait.stride.length *= 1f + 0.1f * varA;
        gait.stride.left += 0.02f * varB;
        gait.lean += 4f * varC; gait.roll *= 1f + 0.25f * varB; gait.headZ += 6f * varA; gait.headX += 5f * varB;
        gait.armA.x += 9f * varB; gait.armB.x += 9f * varC; gait.armA.w += 10f * varC; gait.armB.w += 10f * varA;
        gait.armA.w = Mathf.Min(gait.armA.w, -4f); gait.armB.w = Mathf.Min(gait.armB.w, -4f);
    }

    public void Init(RE4Target owner, ZombieRig bones, float timeOffset, int variant)
    {
        target = owner;
        rig = bones;
        t = timeOffset;
        seed = timeOffset * 13.7f;
        PickGait(variant);
        target.Damaged += OnDamaged;
        target.ShotAt += OnShotAt;
        target.Coiled += OnCoiled;
        target.Striking += OnStriking;
        target.Noticed += OnNoticed;
        target.Died += OnDied;
        target.KnockedDown += OnKnockedDown;
        target.Ragdolling += OnRagdolled;
        ragdoll = new ZombieRagdoll(rig, this); // built now, in the rest pose, so joint limits are neutral
        gore = gameObject.AddComponent<ZombieGore>();
        gore.Init(target, rig, ragdoll);
        legs = new ZombieLegs(transform, target.visual, rig);
        legs.Reset();
        wPlant = 1f;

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
        glow.range = GlowRange;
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
            swingSfx = Sfx.ZombieSwing(); lungeSfx = Sfx.ZombieLunge();
            tellSfx = Sfx.ZombieTell(false); grabTellSfx = Sfx.ZombieTell(true); bodyFallSfx = Sfx.BodyFall();
        }
    }

    /// <summary>Resets everything for a pooled zombie coming back as a new one (RE4Target.ReviveAsZombie).</summary>
    public void Revive(int variant, float timeOffset)
    {
        ZombieBuilder.SetVariant(rig, variant);
        PickGait(variant);
        t = timeOffset;
        seed = timeOffset * 13.7f;
        eyesSet = shrieked = tintWasOn = false;
        eyesDirty = true;
        nextGroan = Time.time + Random.Range(1f, 6f);
        StandUp();
    }

    /// <summary>Back on its feet and whole again, with nothing left over from how it died.</summary>
    void StandUp()
    {
        lastState = RE4Target.State.Active;
        stateT = flinch = crawlPhase = pendingDt = stepUp = fallT = 0f;
        wRun = vRun = wFly = vFly = wDive = vDive = wWalk = wSwing = wGrab = wStagger = wKneel = wFall = wCrawl = wReach = wLook = wClimb = climbK = 0f;
        vWalk = vSwing = vGrab = vStagger = vKneel = vFall = vCrawl = vReach = vLook = vPlant = vClimb = 0f;
        wPlant = 1f;
        System.Array.Clear(O, 0, N);
        System.Array.Clear(Vel, 0, N);
        springsReady = prone = false;
        due = true; // out of whatever pose it lay in straight away
        getUpBlendStart = -10f;
        ragdoll.Deactivate(); // was lying ragdolled when it was pooled
        gore.Regrow();
        legs.Reset();
        moveVel = Vector3.zero;
        yawRate = accel = lastSpeed = 0f;
        lastPos = transform.position;
        lastYaw = transform.eulerAngles.y;
        glow.enabled = false;
        parriedAt = -10f;
        TrailsOff(true);
    }

    // ------------------------------------------------------------------ budgets shared by all zombies
    static Vector3 viewPos;
    static int viewFrame = -1, lightFrame = -1, warnLights, openLights;
    const int MaxGlowLights = 4;
    const float GlowRange = 2.6f;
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

    /// <summary>
    /// Only a few telegraph point lights per frame; the eyes still glow on the rest. Enemies that merely stand there
    /// stunned can't take the lights that warn you of a blow.
    /// </summary>
    static bool TakeGlowLight(bool warning)
    {
        if (lightFrame != Time.frameCount) { lightFrame = Time.frameCount; warnLights = openLights = 0; }
        int warnings = Mathf.Clamp(RE4Target.MaxAttackers, 1, MaxGlowLights - 1);
        return warning ? warnLights++ < warnings : openLights++ < MaxGlowLights - warnings;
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
    /// <param name="foot">1 right, 2 left.</param>
    void Footfall(int foot, bool running)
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
        if (!running && foot == 2 && gait.stride.liftL < 0.03f) { feet.PlayOneShot(dragSfx.Next(), 0.6f); return; } // a dragged left leg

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
        target.Damaged -= OnDamaged; target.ShotAt -= OnShotAt; target.Coiled -= OnCoiled; target.Striking -= OnStriking; target.Noticed -= OnNoticed;
        target.Died -= OnDied; target.KnockedDown -= OnKnockedDown; target.Ragdolling -= OnRagdolled;
    }

    void OnNoticed()
    {
        Vel[HdX] -= 160f; Vel[SpX] -= 60f; Vel[Jaw] += 160f; // the head comes up
        if (!target.sprinter) Groan(1.1f); // sprinters shriek instead
    }

    /// <summary>A sharp rasp as it draws back: the warning, a beat before the blow comes. Lower and wetter for a grab.</summary>
    void OnCoiled(bool grab)
    {
        if (!voice) return;
        Speak(grab ? grabTellSfx.Next() : tellSfx.Next(), Random.Range(0.96f, 1.05f));
    }

    /// <summary>The blow sets off: a snarl on the voice (cutting off any groan), a whoosh that peaks as it lands, claws leaving a streak.</summary>
    void OnStriking(bool grab)
    {
        bool overhead = !grab && attack == 0;
        if (grab || overhead || attack == 1) Streak(0, grab);
        if (grab || overhead || attack == 2) Streak(1, grab);
        if (!voice) return;
        Speak(grab ? lungeSfx.Next() : swingSfx.Next(), Random.Range(0.94f, 1.06f));
    }

    // ---- streaks behind the claws while a blow travels
    readonly TrailRenderer[] trails = new TrailRenderer[2];  // right, left; made the first time they're needed
    static Material streakMat;
    static Gradient swingStreak, grabStreak;
    float streakUntil;

    void Streak(int hand, bool grab)
    {
        if ((transform.position - ViewerPos()).sqrMagnitude > 14f * 14f) return;
        var tr = trails[hand];
        if (!tr)
        {
            if (!streakMat) streakMat = Prims.Unlit(Color.white);
            if (swingStreak == null) { swingStreak = Fade(new Color(1f, 0.93f, 0.8f), new Color(1f, 0.5f, 0.1f)); grabStreak = Fade(new Color(1f, 0.45f, 0.35f), new Color(1f, 0.08f, 0.06f)); }
            var go = new GameObject("ClawStreak");
            go.transform.SetParent(hand == 0 ? rig.handA : rig.handB, false);
            go.transform.localPosition = new Vector3(0f, -0.1f, 0f); // the fingertips
            tr = trails[hand] = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = streakMat;
            tr.time = 0.13f;
            tr.startWidth = 0.055f; tr.endWidth = 0.01f;
            tr.minVertexDistance = 0.03f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        tr.colorGradient = grab ? grabStreak : swingStreak;
        tr.Clear();
        tr.emitting = true;
        streakUntil = Time.time + target.StrikeLead + 0.12f;
    }

    static Gradient Fade(Color head, Color tail) => new Gradient
    {
        colorKeys = new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 0.5f), new GradientColorKey(tail, 1f) },
        alphaKeys = new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.4f, 0.5f), new GradientAlphaKey(0f, 1f) },
    };

    void TrailsOff(bool clear = false)
    {
        streakUntil = 0f;
        foreach (var tr in trails) if (tr) { tr.emitting = false; if (clear) tr.Clear(); }
    }

    float fellAt = -10f;
    void FallSound(float volume = 1f)
    {
        if (Time.time - fellAt < 0.35f) return;
        fellAt = Time.time;
        Sfx.PlayAt(bodyFallSfx.Next(), rig.hips.position, volume, 2f);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero; }

    // ------------------------------------------------------------------ hits
    Vector3 hitDir, hitPoint, reel;   // reel: which way the last hit knocked it, in its own space (x right, z forward)
    Transform hitBone;
    float hitAt = -10f;               // when hitPoint / hitBone were set
    bool hitHead;

    /// <summary>A bullet or bolt whose exact spot is known (comes just before OnDamaged).</summary>
    void OnShotAt(TargetHitbox box, Vector3 point, Vector3 dir)
    {
        hitPoint = point; hitBone = box.transform; hitAt = Time.time;
        if (!target.IsAlive && ragdoll.Active && Random.value < 0.6f) Bleed(point, dir, 4); // shooting a corpse
    }

    void OnDamaged(bool head, Vector3 dir)
    {
        hitDir = dir; hitHead = head;
        bool exact = hitAt == Time.time;
        var at = exact ? hitPoint : head ? rig.head.position : rig.spine.TransformPoint(new Vector3(0f, 0.3f, 0.12f));
        Bleed(at, dir, head ? 16 : 9);
        flinch = head ? 0.4f : 1f;
        if (exact && (hitBone == rig.hipA || hitBone == rig.kneeA || hitBone == rig.hipB || hitBone == rig.kneeB))
        {   // a leg goes out from under it
            float side = hitBone == rig.hipA || hitBone == rig.kneeA ? 1f : -1f;
            Vel[HipsY] -= 1.1f; Vel[HipsZ] -= side * 120f; Vel[HipsS] += side * 0.5f; Vel[SpX] += 160f; Vel[SpZ] += side * 90f;
        }
        else Jolt(dir, head ? 0.9f : 1f, head, exact ? hitPoint : (Vector3?)null);
        if (head || !target.IsAlive) Groan(target.IsAlive ? 1.25f : 0.7f);
    }

    /// <summary>Sends a blow through the body: it bends and twists away from it, limbs trailing behind.</summary>
    public void Jolt(Vector3 dir, float force, bool head = false, Vector3? point = null)
    {
        Vector3 l = transform.InverseTransformDirection(Flat(dir));
        reel = l;
        float f = force * Random.Range(0.85f, 1.15f), body = head ? 0.4f : 1f, skull = head ? 1f : 0.3f;
        Vel[SpX] += l.z * 250f * f * body; Vel[SpZ] -= l.x * 230f * f * body;
        Vel[HipsX] += l.z * 50f * f * body; Vel[HipsY] -= 0.25f * f; Vel[HipsF] += l.z * 0.3f * f * body;
        Vel[NkX] += l.z * 420f * f * skull; Vel[HdX] += l.z * 720f * f * skull; Vel[HdZ] -= l.x * 620f * f * skull; Vel[HdY] += Random.Range(-220f, 220f) * f * skull;
        if (!head)
        {   // whiplash: the head stays behind as the chest goes
            Vel[HdX] -= l.z * 190f * f; Vel[HdZ] += l.x * 150f * f;
            // hit on one side, that side is driven back
            Vector3 arm = point.HasValue ? transform.InverseTransformPoint(point.Value) : new Vector3(Random.Range(-0.12f, 0.12f), 0f, 0f);
            float twist = Mathf.Clamp((l.z * arm.x - l.x * arm.z) / 0.15f, -1.3f, 1.3f);
            Vel[SpY] -= twist * 330f * f; Vel[HipsYaw] -= twist * 90f * f;
        }
        float lag = -l.z * f; // arms are flung toward where the blow came from
        Vel[ShAX] -= lag * Random.Range(160f, 360f); Vel[ShBX] -= lag * Random.Range(160f, 360f);
        Vel[ShAZ] += Random.Range(40f, 160f) * f; Vel[ShBZ] -= Random.Range(40f, 160f) * f;
        Vel[ElA] -= Random.Range(80f, 260f) * f; Vel[ElB] -= Random.Range(80f, 260f) * f;
        Vel[Jaw] += 250f * f;
    }

    float parriedAt = -10f, parriedHard;

    /// <summary>The knife knocked its blow aside: the arms that threw it are flung back the way they came.</summary>
    public void Parried(Vector3 dir, bool perfect)
    {
        TrailsOff(true); // stopped dead: no streak carrying on through the blade
        parriedAt = Time.time; parriedHard = perfect ? 1f : 0.7f;
        Jolt(dir, perfect ? 1.4f : 0.9f);
        wSwing *= 0.35f;                                   // the swing is over...
        wStagger = Mathf.Max(wStagger, 0.55f);             // ...and the reeling starts at once
        float f = parriedHard;
        if (target.Crawling) { Vel[attack == 2 ? ShBX : ShAX] -= 700f * f; Vel[SpX] -= 260f * f; }
        else if (attack == 0) { Vel[ShAX] -= 1150f * f; Vel[ShBX] -= 1050f * f; Vel[ElA] -= 300f * f; Vel[ElB] -= 300f * f; Vel[SpX] -= 420f * f; }
        else
        {
            float s = attack == 1 ? 1f : -1f; int a = attack == 1 ? ShAX : ShBX;
            Vel[a] -= 250f * f; Vel[a + 1] += s * 1200f * f; Vel[a + 2] += s * 420f * f; Vel[SpY] += s * 520f * f; Vel[HipsYaw] += s * 160f * f;
        }
    }

    /// <summary>Knocked over without physics (fliers): only the fall animation plays.</summary>
    void OnKnockedDown()
    {
        FallSound();
        prone = false;
        Vel[HipsX] -= 120f;
    }

    /// <summary>The head, chest or hips of the ragdoll hit something.</summary>
    public void OnBodyHit(Collision c)
    {
        if (!ragdoll.Active) return;
        float speed = c.relativeVelocity.magnitude;
        if (c.collider.TryGetComponent<TargetHitbox>(out var other))
        {   // crashed into another one: it goes staggering
            if (other.owner && other.owner != target && speed > 2.4f) other.owner.Bumped(-c.relativeVelocity);
            return;
        }
        if (speed < 1.6f || c.contactCount == 0) return;
        ragdoll.Touched();
        FallSound(Mathf.Clamp01(speed / 5f));
        var p = c.GetContact(0);
        if (speed > 2.5f && Time.time > nextSmear && Blood.Surface(p.point + p.normal * 0.15f, -p.normal, 0.3f, out var at, out var n))
        {
            nextSmear = Time.time + 0.6f; // one per landing, not a dotted line as it slides
            BloodDrop.Splat(at, n, -c.relativeVelocity, Random.Range(0.08f, 0.17f));
        }
    }

    // ------------------------------------------------------------------ ragdoll: death, and being kicked off its feet
    float ragdolledAt, nextSmear, fallT;
    bool pooled;

    void OnDied(RE4Target _)
    {
        glow.enabled = false;
        TrailsOff();
        pooled = false;
        ragdolledAt = Time.time;
        Vector3 dir = Flat(hitDir);
        if (dir == Vector3.zero) dir = -transform.forward;
        float dmg = Mathf.Min(target.LastDamage, 12f);
        var l = new ZombieRagdoll.Launch { velocity = moveVel, part = ragdoll.Chest };
        if (target.LastDropKick != Vector3.zero)
        {   // kicked to death: sent flying, harder than a live one
            Vector3 launch = Vector3.ClampMagnitude(target.LastDropKick * 1.2f, 8.5f);
            l.velocity = moveVel * 0.3f + launch * 0.85f; l.topple = new Vector3(launch.x, 0f, launch.z) * 0.35f;
            l.impulse = Flat(launch) * 80f; l.limp = 0.35f;
        }
        else if (target.LastHitStab)
        {   // only the blade was holding it up: it sags off it and folds where it stood
            l.topple = dir * 0.35f; l.part = ragdoll.Head; l.impulse = dir * 3f; l.limp = 0.3f;
        }
        else if (hitHead)
        {   // lights out: drops where it stands, the head going first
            l.topple = dir * (0.5f + 0.12f * dmg); l.part = ragdoll.Head; l.impulse = dir * (9f + 2.5f * dmg); l.limp = 0.16f;
        }
        else
        {   // staggers over the way the shot pushed it, and buckles
            l.velocity += dir * 0.2f; l.topple = dir * (0.35f + 0.19f * dmg); l.impulse = dir * (12f + 4f * dmg); l.limp = Random.Range(0.22f, 0.42f);
        }
        if (target.LastDropKick == Vector3.zero && hitAt == Time.time && hitBone && ragdoll.BodyOf(hitBone) is Rigidbody rb && rb) { l.part = rb; l.at = hitPoint; }
        ragdoll.Activate(l, PlayerCollider());
    }

    void OnRagdolled(Vector3 launch)
    {
        glow.enabled = false;
        TrailsOff();
        ragdolledAt = Time.time;
        var l = new ZombieRagdoll.Launch { alive = true };
        if (target.LastHitSweep)
        {   // slide tackle: feet swept out along the slide, upper body pitches over the other way
            Vector3 f = Flat(launch);
            l.velocity = moveVel * 0.2f + Vector3.up * 1.2f + f * 2.2f; l.topple = f * -4.2f;
            l.part = ragdoll.Hips; l.impulse = f * 30f;
        }
        else
        {
            l.velocity = moveVel * 0.3f + launch * 0.8f; l.topple = new Vector3(launch.x, 0f, launch.z) * 0.35f;
            l.part = ragdoll.Chest; l.impulse = Flat(launch) * 55f;
        }
        ragdoll.Activate(l, PlayerCollider());
    }

    // ---- a body sent flying by a drop kick is a bowling ball
    /// <summary>Flying slower than this (m/s) it only knocks the ones it hits off balance (<see cref="OnBodyHit"/>).</summary>
    const float BowlSpeed = 3.2f;
    /// <summary>How close (m) its middle passes someone to hit them; how much of its speed it gives them, and keeps.</summary>
    const float BowlReach = 0.65f, BowlGives = 0.8f, BowlKeeps = 0.7f;

    /// <summary>
    /// Takes everyone in the way off their feet and sends them flying on, to do the same to the next ones, until the speed
    /// has gone out of it. Looks a moment ahead, so they are loose by the time it reaches them: a standing body is as
    /// solid as a wall to it.
    /// </summary>
    void BowlOver()
    {
        if (!target.Bowls || Time.time - ragdolledAt > 2.5f) return;
        Vector3 v = (ZombieRagdoll.Velocity(ragdoll.Hips) + ZombieRagdoll.Velocity(ragdoll.Chest)) * 0.5f;
        v.y = 0f;
        float speed = v.magnitude;
        if (speed < BowlSpeed) return;
        Vector3 dir = v / speed, from = (ragdoll.Hips.position + ragdoll.Chest.position) * 0.5f;
        float ahead = speed * Mathf.Max(0.04f, Time.deltaTime * 1.5f);
        foreach (var o in RE4Target.All)
        {
            if (o == target || !o.IsAlive || o.IsFlying || o.CurrentState == RE4Target.State.Knockdown) continue;
            Vector3 to = o.transform.position - from;
            float up = -to.y; // how high above its feet the body goes by
            to.y = 0f;
            float along = Vector3.Dot(to, dir);
            if (along <= 0f || up < -0.3f || up > (o.Crawling ? 0.9f : 2f) || (to - dir * Mathf.Min(along, ahead)).sqrMagnitude > BowlReach * BowlReach) continue;
            Vector3 feet = o.transform.position; // (its own root stays where it was kicked: go by where the body is)
            if (RE4Target.Occluded(from, from + to) || RE4Opening.Between(new Vector3(from.x, feet.y, from.z), feet) != null) continue; // the other side of a wall

            // Off like a skittle: on along the flight, and out to the side it was caught on
            o.DropKick((dir + to.normalized * 0.8f).normalized * (speed * BowlGives) + Vector3.up * 2f, 0, bowl: true);
            ragdoll.Slow(BowlKeeps);
            speed *= BowlKeeps;
            FallSound();
            if (speed < BowlSpeed) return;
        }
    }

    // Get-up blend: the bones start where the ragdoll left them and ease into the animated pose.
    const float GetUpBlendTime = 0.55f;
    float getUpBlendStart = -10f;
    Vector3 gbHipsPos;
    Quaternion gbHipsRot;
    Transform[] gbBones;
    Quaternion[] gbLocal;
    /// <summary>It came to rest on its front, so it pushes itself up instead of sitting up.</summary>
    bool prone;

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

    /// <summary>How long into the knockdown (FallPose) the zombie is when it starts getting up off the ground.</summary>
    const float GetUpFrom = 1.2f;

    /// <summary>Once the body has come to rest, hand it back to the animation, lying where it landed.</summary>
    void TickRagdollRecovery()
    {
        float since = Time.time - ragdolledAt;
        if (since < 1.2f || (since < 4.5f && ZombieRagdoll.Velocity(ragdoll.Hips).sqrMagnitude > 0.3f * 0.3f)) return;

        // Lying on its back (KLie) the hips are 0.6 m behind the root and the head further back along -forward;
        // on its front (KProne) they are 0.25 m behind and the head is forward.
        Vector3 hips = ragdoll.Hips.position;
        Vector3 d = Flat(ragdoll.Head.position - hips);
        if (d == Vector3.zero) d = -transform.forward;
        prone = rig.hips.forward.y + rig.spine.forward.y < 0f;
        CaptureRagdollPose(); // before Deactivate puts the bones back in their rest positions
        ragdoll.Deactivate();
        target.EndRagdoll(prone ? hips + d * 0.25f : hips - d * 0.6f, prone ? d : -d, Mathf.Max(0.5f, target.knockdownTime - GetUpFrom));

        // Resume the knockdown lying flat, then climb up; the pose snaps to lying (no springs from the old pose).
        lastState = RE4Target.State.Knockdown;
        stateT = GetUpFrom;
        wFall = 1f; vFall = 0f;
        wPlant = vPlant = wLook = 0f;
        springsReady = false;
        lastPos = transform.position;
        lastYaw = transform.eulerAngles.y;
        moveVel = Vector3.zero;
        stepUp = 0f;
        BlendFromRagdoll(); // the root has just moved: put the body back where it lies for this frame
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

    // ------------------------------------------------------------------ animation
    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static void Blend(float[] a, float[] b, float w) { for (int i = 0; i < N; i++) a[i] = Mathf.Lerp(a[i], b[i], w); }
    // blend weights ease in and out (critically damped) rather than ramping linearly
    static float W(ref float w, ref float v, bool on, float up, float down, float dt) => To(ref w, ref v, on ? 1f : 0f, on ? up : down, dt);
    static float To(ref float w, ref float v, float goal, float rate, float dt) =>
        w = Mathf.Clamp01(Mathf.SmoothDamp(w, goal, ref v, 1.6f / rate, Mathf.Infinity, dt));
    /// <summary>Smooth organic wobble in [-1, 1].</summary>
    float Nz(float freq, float ch) => (Mathf.PerlinNoise(t * freq + seed, ch * 7.31f) - 0.5f) * 2f;

    // After every Update, so the root has already moved this frame and the feet can be held where they are.
    void LateUpdate()
    {
        if (rig == null) return;
        if (ragdoll.Active)
        {
            BowlOver();
            if (!target.IsAlive)
            {   // physics owns the body now
                if (!pooled && Time.time - ragdolledAt > 1.3f) { pooled = true; BloodPool.Under((hitHead ? ragdoll.Head : ragdoll.Chest).position, Random.Range(0.35f, 0.6f)); }
                Lod((ragdoll.Hips.position - ViewerPos()).sqrMagnitude);
                return;
            }
            if (target.Ragdolled) { TickRagdollRecovery(); return; } // kicked: flying, then lying
            StandUp(); // respawned
        }
        var st = target.CurrentState;
        pendingDt += Time.deltaTime;
        if (streakUntil > 0f && (Time.time > streakUntil || st != RE4Target.State.Windup && st != RE4Target.State.Recover)) TrailsOff();

        // A corpse that has finished falling and settling doesn't need animating.
        if (st == RE4Target.State.Dead && lastState == st && stateT > 2.5f) return;

        float d2 = (transform.position - ViewerPos()).sqrMagnitude;
        Lod(d2);
        float zoom = RE4Target.Zoom, near = d2 * zoom * zoom; // (through a scope, far isn't far)
        int every = !rig.skin.isVisible ? 8 : near < 15f * 15f ? 1 : near < 35f * 35f ? 2 : 4;
        bool stepped = Mathf.Abs(transform.position.y - lastPos.y) > 0.05f; // up a kerb: hide the jump now, not next time round
        if (every == 1 || stepped || (Time.frameCount + slot) % every == 0) due = true;
        // Far off it moves in steps (RE4Target.Stepped): pose it along with those, or its speed would seem to stop and start
        if (!due || !target.Stepped) return;
        due = false;

        float gone = pendingDt, dt = Mathf.Min(gone, 0.1f);
        pendingDt = 0f;
        t += dt;

        if (st != lastState)
        {
            lastState = st; stateT = 0f;
            if (st == RE4Target.State.Windup) { PickAttack(); Groan(target.IsGrabAttack ? 0.9f : 1.15f); }
        }
        else stateT += dt;

        // ---- how the root moved
        Vector3 d = transform.position - lastPos;
        lastPos = transform.position;
        bool climb = target.Climbing;
        if (!climb && Mathf.Abs(d.y) > 0.03f && Mathf.Abs(d.y) < 0.6f && d.y > -9f * gone) stepUp -= d.y; // up a kerb: rise smoothly
        stepUp = Mathf.Clamp(stepUp * Mathf.Exp(-9f * dt), -0.45f, 0.45f);
        d.y = 0f;
        bool jumped = d.sqrMagnitude > 2f * 2f; // teleported
        if (jumped) { d = Vector3.zero; stepUp = 0f; }
        float speed = gone > 0f ? d.magnitude / gone : 0f;
        if (gone > 0f) moveVel = Vector3.Lerp(moveVel, d / gone, 1f - Mathf.Exp(-12f * dt));
        float yaw = transform.eulerAngles.y;
        yawRate = Mathf.Lerp(yawRate, gone > 0f ? Mathf.DeltaAngle(lastYaw, yaw) / gone : 0f, 1f - Mathf.Exp(-10f * dt));
        lastYaw = yaw;
        accel = Mathf.Lerp(accel, dt > 0f ? (speed - lastSpeed) / dt : 0f, 1f - Mathf.Exp(-8f * dt));
        lastSpeed = speed;
        bool flying = target.IsFlying, crawl = target.Crawling;
        bool walking = !flying && !climb && st == RE4Target.State.Active && speed > 0.12f && speed < 2.5f;
        bool running = !flying && !climb && st == RE4Target.State.Active && speed >= 2.5f;

        if (!eyesSet)
        {
            eyesSet = true;
            eyesDirty = true;
            for (int i = 0; i < eyeEmis.Length; i++)
                eyeEmis[i] = target.flier ? ZombieWings.EyeColor * 6f                       // fliers: bright cyan, seen in the dark
                           : target.sprinter ? new Color(1f, 0.1f, 0.05f) * 2.5f : eyeBase[i]; // sprinters: red eyes
        }
        if ((target.sprinter || target.flier) && target.Aggro && !target.Marching && !shrieked) { shrieked = true; Shriek(); }

        if (target.IsAlive && Time.time > nextGroan)
        {
            nextGroan = Time.time + Random.Range(3.5f, 8f);
            Groan(Random.Range(0.85f, 1.05f), idle: true);
        }

        // ---- legs: work out where the feet are before posing the body over them
        bool down = st == RE4Target.State.Knockdown, kneel = target.IsKneeling;
        bool onFeet = !flying && !climb && !crawl && !kneel && !down && wFall < 0.35f && target.IsAlive;
        if (onFeet && wPlant <= 0.01f) legs.PlantHere();
        W(ref wPlant, ref vPlant, onFeet, 9f, 14f, dt);
        var stride = running ? RunStride : gait.stride;
        if (!running)
        {   // faster means longer steps as well as quicker ones, and the feet come up more
            stride.length *= 0.5f + 0.62f * Mathf.Min(speed, 2.5f);
            float hurry = Mathf.Clamp01(speed - 1f);
            stride.dutyR -= 0.1f * hurry; stride.dutyL -= 0.06f * hurry; stride.liftR += 0.05f * hurry; stride.liftL += 0.05f * hurry;
        }
        else stride.length = 0.4f * speed + 0.45f;
        Stance(st);
        if (onFeet)
        {
            legs.Tick(dt, moveVel, yawRate, walking || running, stride, d2 > 20f * 20f);
            if (legs.Landed != 0) OnStep(legs.Landed, running, d2);
        }
        else if (crawl && walking)
        {   // hands slap down in turn
            float was = crawlPhase;
            crawlPhase += dt * (2.2f + speed * 3.2f);
            if (Mathf.FloorToInt(was / Mathf.PI) != Mathf.FloorToInt(crawlPhase / Mathf.PI) && d2 < FeetRange * FeetRange) Footfall(0, false);
        }
        // sp: +1 as the right foot lands, -1 for the left; mid: +1 standing on the right leg, -1 on the left
        float ph = crawl ? crawlPhase : legs.Phase * Mathf.PI * 2f + Mathf.PI * 0.5f;
        float sp = Mathf.Sin(ph), mid = -Mathf.Cos(ph), dbl = Mathf.Cos(2f * ph); // dbl: -1 both feet down, +1 passing

        IdlePose(dt, d2);

        // ---- shambling along
        W(ref wWalk, ref vWalk, walking, 4f, 3f, dt);
        if (wWalk > 0f)
        {
            System.Array.Copy(P, Q, N);
            float pace = Mathf.Clamp(0.55f + speed * 0.55f, 0.6f, 1.5f), surge = Mathf.Max(0f, mid);
            Q[HipsY] = 0.935f + gait.dip * dbl; Q[HipsS] = gait.shift * mid;
            // hips swing with the legs, shoulders against them; the trunk is thrown over whichever leg is standing
            Q[HipsYaw] -= sp * gait.twist * 0.6f * pace; Q[SpY] += sp * gait.twist * pace;
            Q[HipsZ] += mid * 3.5f; Q[SpZ] -= mid * gait.roll * pace;
            Q[SpX] += 3f + gait.nod * (2.5f - 3f * dbl) + surge * gait.lean * 0.15f;
            Q[NkX] += gait.nod * 2.6f * Mathf.Cos(2f * ph - 0.7f); Q[HdX] += gait.nod * 3.4f * Mathf.Cos(2f * ph - 1.3f);
            Q[NkZ] += mid * gait.roll * 0.4f; Q[HdZ] += mid * gait.roll * 0.5f; Q[HdY] -= sp * gait.twist * 0.4f;
            float loose = gait.swing * pace; // limp arms swing against the legs, reaching ones just bounce
            Q[ShAX] += sp * loose * (1f - 0.6f * wReach) + dbl * 2.5f; Q[ShBX] -= sp * loose * (1f - 0.6f * wReach) - dbl * 2.5f;
            Q[ShAZ] += surge * 5f; Q[ShBZ] -= Mathf.Max(0f, -mid) * 5f;
            Q[ElA] -= Mathf.Max(0f, -sp) * loose * 0.7f; Q[ElB] -= Mathf.Max(0f, sp) * loose * 0.7f;
            Q[HaA] += dbl * 6f; Q[HaB] -= dbl * 6f;
            Q[Jaw] += Mathf.Abs(sp) * 5f;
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
            float sw = Mathf.Sin(t * 3f);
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

        // sprint: thrown forward, long bounding strides, arms clawing the air ahead, mouth wide
        W(ref wRun, ref vRun, running, 5f, 4f, dt);
        if (wRun > 0f)
        {
            System.Array.Copy(P, Q, N);
            Q[HipsY] = 0.885f + 0.024f * dbl; Q[HipsS] = 0.02f * mid; Q[HipsF] = 0.04f; Q[HipsX] = 10f;
            Q[HipsYaw] = -sp * 12f; Q[SpY] = sp * 19f; Q[SpX] = 24f - dbl * 2.5f; Q[SpZ] = -mid * 7f; Q[HipsZ] = mid * 5f;
            // each arm drives forward as the opposite leg does, hands grabbing at you
            Q[ShAX] = -72f + sp * 44f; Q[ShBX] = -78f - sp * 40f; Q[ShAZ] = 12f + 8f * mid; Q[ShBZ] = -14f + 8f * mid; Q[ShAY] = -6f; Q[ShBY] = 6f;
            Q[ElA] = -34f - Mathf.Max(0f, sp) * 38f; Q[ElB] = -30f - Mathf.Max(0f, -sp) * 40f;
            Q[NkX] = -14f; Q[HdX] = -14f + 6f * Mathf.Cos(2f * ph - 1f); Q[HdZ] = 8f + Nz(1.5f, 60) * 12f; Q[Jaw] = 30f + Mathf.Abs(sp) * 9f; Q[Curl] = 22f + 14f * sp;
            Blend(P, Q, wRun);
        }

        // through a window: hands on the sill, one knee up and then the other, across it folded double, and down
        if (climb)
        {
            float was = climbK;
            climbK = target.ClimbProgress;
            if (climbK < was) was = 0f;
            if (d2 < 25f * 25f)
            {
                if (was < 0.2f && climbK >= 0.2f) Sfx.PlayAt((scuffSfx ??= Sfx.Scuff()).Next(), transform.position + Vector3.up, 1f, 3f);
                if (was < 0.94f && climbK >= 0.94f) Sfx.PlayAt((landSfx ??= Sfx.Land()).Next(), transform.position, 0.5f, 2f);
            }
        }
        else climbK = 0f;
        W(ref wClimb, ref vClimb, climb, 9f, 6f, dt);
        if (wClimb > 0f)
        {
            System.Array.Copy(P, Q, N);
            float k = climb ? climbK : 1f;
            float S(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, k));
            float off = S(0.64f, 0.9f), fold = S(0.1f, 0.4f) * (1f - off);
            float legA = S(0.06f, 0.3f) * (1f - S(0.58f, 0.84f)), legB = S(0.22f, 0.46f) * (1f - S(0.7f, 0.94f));
            float give = S(0.86f, 0.95f) * (1f - S(0.95f, 1f) * 0.6f);          // knees take the landing
            Q[HipsY] = Mathf.Lerp(0.93f, 0.47f, fold) - 0.14f * give; Q[HipsX] = 14f * fold; Q[HipsF] = 0.05f * fold; Q[HipsS] = 0f;
            Q[HipsZ] = 6f * (legA - legB); Q[HipsYaw] = 10f * (legB - legA);
            Q[HpAX] = Mathf.Lerp(-4f, -96f, legA) - 34f * give; Q[KnA] = Mathf.Lerp(8f, 126f, legA) + 60f * give; Q[AnA] = Mathf.Lerp(0f, -30f, legA) - 20f * give; Q[HpAZ] = 8f * legA;
            Q[HpBX] = Mathf.Lerp(4f, -92f, legB) - 24f * give; Q[KnB] = Mathf.Lerp(14f, 126f, legB) + 50f * give; Q[AnB] = Mathf.Lerp(10f, -30f, legB) - 18f * give; Q[HpBZ] = -8f * legB;
            Q[SpX] = 14f + 34f * fold + 16f * give; Q[SpY] = 12f * (legA - legB); Q[SpZ] = -6f * (legA - legB);
            Q[NkX] = -8f - 14f * fold; Q[HdX] = -6f - 20f * fold; Q[Jaw] = 16f + 12f * fold;
            Q[ShAX] = Mathf.Lerp(-56f, -72f, fold) + 26f * off; Q[ShAZ] = 10f + 14f * off; Q[ElA] = -22f - 12f * fold;
            Q[ShBX] = Mathf.Lerp(-60f, -84f, fold) + 20f * off; Q[ShBZ] = -12f - 22f * fold; Q[ElB] = -16f - 20f * fold;
            Q[HaA] = Q[HaB] = -20f * (1f - off); Q[Curl] = 30f;
            Blend(P, Q, wClimb);
        }

        Attacks(st, dt, flying);

        // stagger (headshot, parry, blast): thrown the way it was hit, then reels on its heels, wide open
        bool stag = st == RE4Target.State.Stagger && !kneel;
        float knocked = Mathf.Exp(-(Time.time - parriedAt) * 2.6f) * parriedHard; // its blow was just parried: 1 fading to 0
        float stagAmt = target.IsOpen ? 1f : Mathf.Lerp(0.45f, 0.9f, Mathf.Clamp01(knocked * 1.6f));
        W(ref wStagger, ref vStagger, stag, 7f, 2.2f, dt); // eases in on the hit, drifts back out
        if (wStagger > 0f)
        {
            System.Array.Copy(P, Q, N);
            float u = stateT;
            // the jolt settles into a slow, dazed reel: big sharp motion first, then lazy drifting wobble
            float jolt = Mathf.Exp(-u * 2.4f), daze = 1f - jolt;
            float d1 = Mathf.Sin(u * 2.4f), d3 = Mathf.Sin(u * 1.7f + 1.3f), n1 = Nz(0.7f, 41), n2 = Nz(0.6f, 42);
            float back = -reel.z, side = reel.x; // knocked back, and to the right
            Q[HipsX] = -9f * back * jolt - 4f * daze + d3 * 2f; Q[HipsF] = -0.07f * back * jolt; Q[HipsS] = 0.05f * side * jolt + 0.035f * d1 * daze;
            Q[SpX] = -20f * back * jolt + (-4f + d3 * 6f) * daze; Q[SpZ] = -20f * side * jolt + d1 * 9f * daze; Q[SpY] = 12f * jolt + n1 * 10f;
            Q[NkX] = -15f * back * jolt - 6f * daze; Q[HdX] = -26f * back * jolt + (-12f + d1 * 8f) * daze; Q[HdY] = 12f + n1 * 14f; Q[HdZ] = -22f * side * jolt + d3 * 18f * daze; Q[NkZ] = d3 * 8f;
            // one arm flies up for balance, the other out; then both dangle
            Q[ShAX] = -112f * jolt - 26f * daze + d1 * 12f + n2 * 8f; Q[ShAZ] = 48f * jolt + 20f; Q[ElA] = -50f * jolt - 24f + d3 * 8f;
            Q[ShBX] = -52f * jolt - 12f * daze + d3 * 12f + n1 * 8f; Q[ShBZ] = -62f * jolt - 20f; Q[ElB] = -34f * jolt - 18f;
            Q[HaA] = 30f; Q[HaB] = 34f; Q[Jaw] = 26f + 6f * d3; Q[HipsY] = 0.9f; Q[Curl] = 25f;
            if (knocked > 0.02f)
            {   // parried: whatever it swung with has been thrown back, dragging the body round after it
                void Fling(int ch, float to) => Q[ch] = Mathf.Lerp(Q[ch], to, knocked);
                if (attack == 0)
                {
                    Fling(ShAX, -172f); Fling(ShBX, -164f); Fling(ShAZ, 42f); Fling(ShBZ, -46f); Fling(ShAY, 0f); Fling(ShBY, 0f); Fling(ElA, -26f); Fling(ElB, -38f);
                    Fling(SpX, -30f); Fling(HipsF, -0.1f); Fling(HdX, 8f);
                }
                else
                {
                    float s = attack == 1 ? 1f : -1f; int a = attack == 1 ? ShAX : ShBX, b = attack == 1 ? ShBX : ShAX;
                    Fling(a, -96f); Fling(a + 1, s * 88f); Fling(a + 2, s * 40f); Fling(a + 3, -12f); Fling(a + 4, -24f);
                    Fling(b, -46f); Fling(b + 2, s * -44f); Fling(b + 3, -58f);
                    Fling(SpY, s * 46f); Fling(SpX, -16f); Fling(SpZ, s * -16f); Fling(HipsYaw, s * 18f); Fling(HdY, s * -22f);
                }
                Fling(Curl, -12f); Fling(Jaw, 40f);
            }
            Blend(P, Q, wStagger * stagAmt);
        }

        // leg shot: drop to one knee, clutching forward, wide open
        W(ref wKneel, ref vKneel, kneel, 7f, 2.5f, dt);
        if (wKneel > 0f)
        {
            System.Array.Copy(P, Q, N);
            Q[HipsY] = 0.545f; Q[HipsYaw] = 0f; Q[HipsZ] = 0f; Q[HipsS] = 0f; Q[HipsF] = 0f; Q[HipsX] = 0f;
            Q[HpAX] = -91f; Q[HpAZ] = 4f; Q[KnA] = 91f; Q[AnA] = 0f;
            Q[HpBX] = 2f; Q[HpBZ] = -4f; Q[KnB] = 88f; Q[AnB] = 35f;
            Q[SpX] = 27f + Mathf.Sin(t * 1.7f) * 4f; Q[SpZ] = Mathf.Sin(t * 1.3f) * 5f; Q[NkX] = 12f; Q[HdX] = 6f + Mathf.Sin(t * 3f) * 4f;
            Q[ShAX] = -34f; Q[ShAZ] = 10f; Q[ElA] = -22f; Q[ShBX] = -16f; Q[ShBZ] = -8f; Q[ElB] = -10f;
            Q[Jaw] = 18f + Mathf.Sin(t * 4f) * 6f; Q[Curl] = 25f;
            Blend(P, Q, wKneel);
        }

        // off its feet: lies there writhing, then climbs back up
        W(ref wFall, ref vFall, down, 16f, 4f, dt);
        if (wFall > 0f)
        {
            System.Array.Copy(P, Q, N);
            if (down) fallT = stateT; // interrupted (shot while getting up): eases to standing from where it had got to
            FallPose(fallT, target.knockdownTime);
            Blend(P, Q, wFall);
        }

        // lost a leg: belly-crawl, hauling itself along hand over hand, head craned up at you
        W(ref wCrawl, ref vCrawl, crawl, 5f, 4f, dt);
        if (wCrawl > 0f)
        {
            System.Array.Copy(P, Q, N);
            float mv = wWalk;
            Q[HipsS] = 0f;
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
                Beats(cw, cr, out float k1, out float k2, out _, out float k3);
                float Mix(float idle, float raise, float strike) => Mathf.Lerp(Mathf.LerpUnclamped(Mathf.Lerp(idle, raise, k1), strike, k2), idle, k3 * 0.75f);
                Q[SpX] = Mix(Q[SpX], -35f, -5f); Q[HipsY] = Mix(Q[HipsY], 0.26f, 0.2f);
                int c = attack == 2 ? ShBX : ShAX, e = attack == 2 ? ElB : ElA, prop = attack == 2 ? ShAX : ShBX, propE = attack == 2 ? ElA : ElB;
                Q[c] = Mix(Q[c], -195f, -125f); Q[e] = Mix(Q[e], -40f, -5f);
                Q[prop] = Mix(Q[prop], -55f, -90f); Q[propE] = Mix(Q[propE], -10f, -20f);
                Q[NkX] = Mix(Q[NkX], -35f, -20f); Q[Jaw] = Mix(Q[Jaw], 35f, 40f); Q[Curl] = Mix(40f, 20f, 50f);
            }
            if (st == RE4Target.State.Stagger) { Q[HdX] -= 25f; Q[SpX] -= 10f + 14f * knocked; Q[Jaw] = 35f; int c = attack == 2 ? ShBX : ShAX; Q[c] = Mathf.Lerp(Q[c], -200f, knocked); } // head snaps back
            Blend(P, Q, wCrawl);
            if (wClimb > 0f)
            {   // drags itself up over a window sill, and slithers down the other side head first
                float S(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, climbK));
                float rear = S(0f, 0.18f) * (1f - S(0.34f, 0.48f)), dive = S(0.6f, 0.76f) * (1f - S(0.86f, 1f));
                P[HipsX] += (-48f * rear + 32f * dive) * wCrawl * wClimb; P[HipsY] += (0.22f * rear + 0.1f * dive) * wCrawl * wClimb;
                P[ShAX] -= 30f * rear * wClimb; P[ShBX] -= 30f * rear * wClimb;
            }
        }

        // the wince when a shot lands (on top of the springs being kicked)
        flinch = Mathf.MoveTowards(flinch, 0f, dt * 3f);
        float win = flinch * flinch;
        P[SpX] += 7f * reel.z * win; P[SpZ] -= 6f * reel.x * win; P[HipsY] -= 0.025f * win; P[ShAX] -= 14f * win; P[ElA] -= 24f * win; P[ElB] -= 18f * win; P[HdX] -= 6f * win;

        // inertia: lean into turns with the head leading, sway back when starting to walk
        if (st != RE4Target.State.Dead && !down)
        {
            float turn = Mathf.Clamp(yawRate, -150f, 150f);
            P[SpZ] -= turn * 0.05f; P[HipsZ] -= turn * 0.02f; P[HdY] += turn * 0.1f; P[SpY] += turn * 0.05f;
            P[ShAZ] += turn * 0.05f; P[ShBZ] += turn * 0.05f;
            float acc = Mathf.Clamp(accel, -4f, 4f);
            P[SpX] -= acc * 3f; P[HdX] += acc * 2f;
        }

        Spring(dt);
        Apply();
        if (stepUp != 0f) rig.hips.localPosition += Vector3.up * (stepUp / target.visual.lossyScale.y);
        legs.Solve(wPlant, dt);
        BlendFromRagdoll();
        Gaze(d2);
        Telegraph();
    }

    /// <summary>Simpler mesh, no shadow, no bullet holes when far away.</summary>
    void Lod(float d2)
    {
        bool isFar = rig.skin.sharedMesh == rig.far, far = d2 > (isFar ? 13f * 13f : 15.5f * 15.5f);
        if (far != isFar) rig.skin.sharedMesh = far ? rig.far : rig.near;
        gore.ShowDetail(d2 < 18f * 18f);
        farDetail = d2 > 10f * 10f;
        bool shadows = d2 < 30f * 30f;
        if (shadows == castShadows) return;
        castShadows = shadows;
        rig.skin.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>A foot came down: the weight lands with it.</summary>
    void OnStep(int foot, bool running, float d2)
    {
        if (lastState == RE4Target.State.Active)
        {
            float heavy = running ? 0.25f : foot == 1 ? 1f : 0.6f;
            Vel[HipsY] -= 0.1f * heavy; Vel[NkX] += 26f * heavy * gait.nod; Vel[Jaw] += 40f * heavy; Vel[SpX] += 12f * heavy;
        }
        if (d2 < FeetRange * FeetRange) Footfall(foot, running);
    }

    /// <summary>Where the feet belong when it isn't walking.</summary>
    void Stance(RE4Target.State st)
    {
        legs.width = gait.width; legs.kneesIn = gait.knees;
        legs.aheadR = 0.05f + 0.04f * varA; legs.aheadL = -0.07f + 0.04f * varB; legs.stepTime = 0.32f;
        if (st == RE4Target.State.Windup || st == RE4Target.State.Recover)
        {
            // the front foot plants, the back one drives through with the blow
            bool struck = st == RE4Target.State.Recover || target.WindupLeft < target.StrikeLead;
            float lead = target.IsGrabAttack ? 0.3f : 0.2f, s = attack == 2 ? -1f : 1f;
            float back = struck ? 0.22f : -0.2f, front = struck ? -0.1f : lead;
            legs.aheadR = s > 0f ? back : front; legs.aheadL = s > 0f ? front : back;
            legs.width = gait.width + 0.03f; legs.stepTime = 0.24f;
        }
        else if (st == RE4Target.State.Stagger) { legs.width = 0.17f; legs.aheadR = 0.08f; legs.aheadL = -0.12f; legs.stepTime = 0.22f; }
        else if (target.sprinter && target.Aggro) { legs.width = 0.13f; legs.aheadR = 0.12f; legs.aheadL = -0.14f; }
    }

    /// <summary>Standing there: swaying, breathing, twitching, arms coming up once it knows you're there.</summary>
    void IdlePose(float dt, float d2)
    {
        float S(float f, float o = 0f) => Mathf.Sin(t * f + o);
        // nerves: a jerk of the head and an arm every few seconds, more often for some
        float beat = Mathf.Repeat(t + varA * 9f, 6.5f - 4f * gait.twitch), tw = beat < 0.22f ? Mathf.Sin(beat * 57f) * (1f - beat / 0.22f) * (0.4f + gait.twitch) : 0f;
        bool alert = target.Aggro;
        float close = alert ? 1f - Mathf.Clamp01((Mathf.Sqrt(d2) - 2.5f) / 7f) : 0f;
        To(ref wReach, ref vReach, alert ? 0.55f + 0.45f * close : target.Mind == RE4Target.Awareness.Searching ? 0.18f : 0f, 2.2f, dt);
        float ra = wReach * gait.reachA, rb = wReach * gait.reachB, breath = S(1.7f);

        P[HipsY] = 0.93f + breath * 0.005f; P[HipsX] = 0f; P[HipsF] = Nz(0.32f, 21) * 0.015f; P[HipsS] = S(0.62f, seed) * 0.022f + Nz(0.3f, 22) * 0.012f;
        P[HipsZ] = S(0.62f, seed) * 2.2f + Nz(0.3f, 19) * 2f; P[HipsYaw] = Nz(0.25f, 20) * 5f;
        P[SpX] = gait.lean * (0.7f + 0.3f * wReach) + breath * 1.6f + Nz(0.35f, 1) * 4f; P[SpY] = Nz(0.25f, 3) * 7f; P[SpZ] = -S(0.62f, seed + 0.4f) * 3.4f + Nz(0.3f, 2) * 4f;
        // idle: the head hangs; alert: it comes up and cocks to one side
        P[NkX] = Mathf.Lerp(20f, 4f, wReach) + breath * 1.2f + Nz(0.5f, 4) * 5f; P[NkY] = 0f; P[NkZ] = gait.headZ * 0.45f + Nz(0.4f, 5) * 5f;
        P[HdX] = Mathf.Lerp(17f, 0f, wReach) + gait.headX + Nz(0.7f, 6) * 5f + tw * 6f; P[HdY] = Nz(0.4f, 7) * 16f + tw * 14f; P[HdZ] = gait.headZ * 0.7f + Nz(0.5f, 8) * 7f + tw * 9f;
        P[Jaw] = 7f + 7f * (0.5f + 0.5f * S(2.3f)) + Nz(1.2f, 17) * 5f + 5f * wReach;
        Arm(ShAX, gait.armA, ra, 1f, 9); Arm(ShBX, gait.armB, rb, -1f, 13);
        P[ShAX] += breath * 1.5f - tw * 16f; P[ShBX] += breath * 1.5f; P[ElA] -= Mathf.Abs(tw) * 26f; P[SpY] += tw * 5f;
        P[Curl] = Mathf.Lerp(4f, 14f, wReach) + Nz(0.9f, 18) * 12f;
        P[HpAX] = -7f; P[HpAZ] = 2.3f; P[KnA] = 11.5f; P[AnA] = -4.6f; // (the feet are planted by ZombieLegs)
        P[HpBX] = 7f; P[HpBZ] = -2.9f; P[KnB] = 5.7f; P[AnB] = -12.6f;
    }

    /// <summary>One arm between hanging at its side and its way of reaching for you. first: its ShX channel (Y, Z, elbow, hand follow).</summary>
    void Arm(int first, Vector4 reach, float w, float side, int noise)
    {
        float lean = P[SpX]; // hanging arms hang straight down however the body leans
        P[first] = Mathf.Lerp(-lean - 4f, reach.x - lean * 0.35f, w) + Nz(0.5f, noise) * (5f + 5f * w);
        P[first + 1] = Mathf.Lerp(side * 6f, reach.y, w);
        P[first + 2] = Mathf.Lerp(side * 7f, reach.z, w) + Nz(0.4f, noise + 1) * 5f;
        P[first + 3] = Mathf.Lerp(-13f, reach.w, w) + Nz(0.6f, noise + 2) * 7f;
        P[first + 4] = Mathf.Lerp(8f, 30f, w) + Nz(0.8f, noise + 3) * 10f;
    }

    // ------------------------------------------------------------------ attacks
    /// <summary>0: both fists overhead, 1: right claw across, 2: left claw across.</summary>
    int attack;

    void PickAttack()
    {
        bool Lost(int arm) => ragdoll.Severed.Contains(rig.hitboxes[arm]) || ragdoll.Severed.Contains(rig.hitboxes[arm + 2]);
        bool noRight = Lost(RightArm), noLeft = Lost(LeftArm);
        attack = noRight ? 2 : noLeft ? 1 : Random.Range(0, 3);
        if (target.Crawling) attack = noRight ? 2 : 1;         // props itself up on one arm, claws with the other
        target.SwingSide = attack == 1 ? 1 : attack == 2 ? -1 : 0;
        parriedAt = -10f;
    }
    const int RightArm = 3, LeftArm = 4; // upper arms in rig.hitboxes; the forearms come two later

    /// <summary>
    /// The clock every attack is posed by. up: arms raised, early, then held. blow: just below 0 while it coils (drawn
    /// back past the raise, which starts the swing off with a visible change of direction), then 0 to 1 as the blow
    /// travels. It sets off <see cref="RE4Target.StrikeLead"/> before the hit and is about 4/5 through when it lands,
    /// so the arm is moving for the whole of the perfect-parry window. strain: trembling while held. spent: letting go.
    /// </summary>
    void Beats(bool wind, bool rec, out float up, out float blow, out float strain, out float spent)
    {
        float lead = target.StrikeLead, left = target.WindupLeft, length = target.WindupLength;
        float raise = Mathf.Clamp((length - lead - RE4Target.CoilTime) * 0.8f, 0.1f, 0.45f);
        up = wind ? Ease((length - left) / raise) : 1f;
        float coil = wind ? Ease((lead + RE4Target.CoilTime - left) / (RE4Target.CoilTime * 0.8f)) : 1f;
        const float lag = 0.04f; // the springs take this long to pass it on
        float travel = wind ? lead - left : rec ? lead + stateT : lead + 1f;
        blow = Ease((travel + lag) / (lead + lag + 0.08f));
        blow -= 0.11f * coil * (1f - blow);
        strain = wind ? up * (1f - coil) : 0f;
        spent = rec ? Ease((stateT - 0.28f) / 0.5f) : 0f;
    }

    void Attacks(RE4Target.State st, float dt, bool flying)
    {
        bool wingsUp = target.flier && (flying || target.IsDiving); // fliers telegraph with their wings instead
        bool wind = st == RE4Target.State.Windup && !wingsUp, rec = st == RE4Target.State.Recover && !wingsUp, grab = target.IsGrabAttack;
        // k1: drawn back, k2: the blow (the cue to parry is its first movement), k3: letting go
        Beats(wind, rec, out float k1, out float k2, out float strain, out float k3);
        float Mix(int ch, float raise, float strike) => Mathf.Lerp(Mathf.LerpUnclamped(Mathf.Lerp(P[ch], raise, k1), strike, k2), P[ch], k3 * 0.75f);
        float shake = Mathf.Sin(t * 31f) * 2.6f * strain; // straining

        W(ref wSwing, ref vSwing, (wind || rec) && !grab, 8f, 3f, dt);
        if (wSwing > 0f)
        {
            System.Array.Copy(P, Q, N);
            if (attack == 0)
            {   // rears back with both arms overhead, then comes down with its whole weight
                Q[ShAX] = Mix(ShAX, -158f + shake, -46f); Q[ShBX] = Mix(ShBX, -150f - shake, -40f);
                Q[ShAY] = Mix(ShAY, 0f, -10f); Q[ShBY] = Mix(ShBY, 0f, 10f); Q[ShAZ] = Mix(ShAZ, 20f, 4f); Q[ShBZ] = Mix(ShBZ, -22f, -4f);
                Q[ElA] = Mix(ElA, -58f, -8f); Q[ElB] = Mix(ElB, -52f, -8f);
                Q[SpX] = Mix(SpX, -12f, 44f); Q[SpY] = Mix(SpY, 5f, -5f); Q[HipsX] = Mix(HipsX, -5f, 12f); Q[HipsF] = Mix(HipsF, -0.06f, 0.12f); Q[HipsY] = Mix(HipsY, 0.95f, 0.86f);
                Q[NkX] = Mix(NkX, -4f, 6f); Q[HdX] = Mix(HdX, -4f, -12f);
            }
            else
            {   // winds up to one side and rakes a claw across, turning right through it
                float s = attack == 1 ? 1f : -1f; int a = attack == 1 ? ShAX : ShBX, b = attack == 1 ? ShBX : ShAX;
                Q[a] = Mix(a, -112f + shake, -82f); Q[a + 1] = Mix(a + 1, s * 62f, s * -58f); Q[a + 2] = Mix(a + 2, s * 26f, s * 4f);
                Q[a + 3] = Mix(a + 3, -82f, -14f); Q[a + 4] = Mix(a + 4, -20f, 32f);
                Q[b] = Mix(b, -64f, 18f); Q[b + 1] = Mix(b + 1, 0f, 0f); Q[b + 2] = Mix(b + 2, s * -12f, s * -34f); Q[b + 3] = Mix(b + 3, -34f, -46f);
                Q[SpY] = Mix(SpY, s * 38f, s * -44f); Q[HipsYaw] = Mix(HipsYaw, s * 14f, s * -18f); Q[SpZ] = Mix(SpZ, s * -9f, s * 10f);
                Q[SpX] = Mix(SpX, 2f, 27f); Q[HipsF] = Mix(HipsF, -0.05f, 0.1f); Q[HipsS] = Mix(HipsS, s * 0.05f, s * -0.03f); Q[HipsY] = Mix(HipsY, 0.92f, 0.87f);
                Q[HdY] = Mix(HdY, s * -26f, s * 24f); Q[HdX] = Mix(HdX, -4f, -8f); Q[NkX] = Mix(NkX, 0f, 0f);
            }
            Q[Jaw] = Mix(Jaw, 32f, 40f); Q[Curl] = Mix(Curl, -14f, 26f);
            Blend(P, Q, wSwing);
        }

        // grab: hunches and reaches with clawing hands, then throws itself at you; if it misses it topples on past
        W(ref wGrab, ref vGrab, (wind || rec) && grab, 7f, 2.5f, dt);
        if (wGrab > 0f)
        {
            System.Array.Copy(P, Q, N);
            float claw = Mathf.Sin(t * 13f) * 9f * strain, spent = rec ? Ease((stateT - 0.2f) / 0.35f) * (1f - k3) : 0f;
            Q[ShAX] = Mix(ShAX, -58f, -98f) + spent * 48f; Q[ShBX] = Mix(ShBX, -66f, -94f) + spent * 40f;
            Q[ShAY] = Mix(ShAY, 16f, -16f); Q[ShBY] = Mix(ShBY, -16f, 16f); Q[ShAZ] = Mix(ShAZ, 30f, 6f); Q[ShBZ] = Mix(ShBZ, -30f, -6f);
            Q[ElA] = Mix(ElA, -52f, -10f) + claw; Q[ElB] = Mix(ElB, -46f, -10f) - claw; Q[HaA] = Mix(HaA, -12f, 26f); Q[HaB] = Mix(HaB, -12f, 26f);
            Q[SpX] = Mix(SpX, 30f, 36f) + spent * 20f; Q[SpY] = Mix(SpY, claw * 0.7f, 0f); Q[HipsX] = Mix(HipsX, 0f, 16f); Q[HipsF] = Mix(HipsF, -0.09f, 0.2f);
            Q[HipsY] = Mix(HipsY, 0.84f, 0.83f) - spent * 0.05f; Q[NkX] = Mix(NkX, -10f, -14f) + spent * 20f; Q[HdX] = Mix(HdX, -18f, -18f) + spent * 14f;
            Q[Jaw] = Mix(Jaw, 34f, 42f); Q[Curl] = Mix(Curl, 24f + claw * 2f, 52f);
            Blend(P, Q, wGrab);
        }
    }

    static bool Ok(float x) => Mathf.Abs(x) < 1e6f; // false for NaN / Infinity
    // ------------------------------------------------------------------ knockdown sequence
    const int KStand = 0, KStumble = 1, KLie = 2, KSit = 3, KCrouch = 4, KProne = 5, KPush = 6;

    /// <summary>Fills Q with the knockdown pose 'u' seconds in, out of 'total' (P is the standing pose).</summary>
    void FallPose(float u, float total)
    {
        const float tStumble = 0.2f, tLand = 0.55f, sitUp = 0.5f, toCrouch = 0.42f, stand = 0.48f;
        float tUp = Mathf.Max(tLand + 0.3f, total - (sitUp + toCrouch + stand));
        // writhing fades in after the impact and out as it starts to get up
        float writhe = Ease((u - tLand) / 0.4f) * (1f - Ease((u - tUp) / 0.3f));
        int lie = prone ? KProne : KLie, rise = prone ? KPush : KSit; // on its front it pushes itself up, on its back it sits up

        if (u < tStumble) Seg(KStand, KStumble, Ease(u / tStumble), writhe);
        else if (u < tLand) { float x = (u - tStumble) / (tLand - tStumble); Seg(KStumble, lie, x * x, writhe); } // gravity: accelerate into the ground
        else if (u < tUp) Seg(lie, lie, 0f, writhe);
        else if (u < tUp + sitUp) Seg(lie, rise, Ease((u - tUp) / sitUp), writhe);
        else if (u < tUp + sitUp + toCrouch) Seg(rise, KCrouch, Ease((u - tUp - sitUp) / toCrouch), writhe);
        else if (u < total) Seg(KCrouch, KStand, Ease((u - tUp - sitUp - toCrouch) / stand), writhe);
        // else: standing (Q already holds P)
    }

    void Seg(int from, int to, float x, float writhe)
    {
        Key(kA, from, writhe);
        Key(kB, to, writhe);
        for (int i = 0; i < N; i++) Q[i] = Mathf.Lerp(kA[i], kB[i], x);
    }

    void Key(float[] k, int which, float w)
    {
        System.Array.Copy(P, k, N);
        if (which != KStand) k[HipsS] = k[NkY] = k[NkZ] = k[HdZ] = 0f;
        float S(float f, float o = 0f) => Mathf.Sin(t * f + o);
        switch (which)
        {
            case KProne: // face down, one arm trapped under it, scrabbling
                k[HipsX] = 86f; k[HipsY] = 0.15f; k[HipsF] = -0.25f; k[HipsZ] = S(1.2f) * 4f * w; k[HipsYaw] = 0f;
                k[SpX] = 4f + S(1.5f) * 4f * w; k[SpY] = 0f; k[SpZ] = S(1.4f) * 7f * w;
                k[NkX] = -14f - (0.5f + 0.5f * S(1.3f)) * 16f * w; k[HdX] = -8f; k[HdY] = 48f; k[Jaw] = 24f + S(6f) * 8f * w;
                k[ShAX] = -118f + S(2f) * 26f * w; k[ShAY] = 0f; k[ShAZ] = 34f; k[ElA] = -62f + S(2.6f) * 22f * w;
                k[ShBX] = -28f + S(1.7f, 1f) * 14f * w; k[ShBY] = 0f; k[ShBZ] = -24f; k[ElB] = -44f;
                k[HpAX] = -4f; k[HpAZ] = 9f; k[KnA] = 14f + Mathf.Max(0f, S(1.6f)) * 28f * w; k[AnA] = 32f;
                k[HpBX] = -10f; k[HpBZ] = -8f; k[KnB] = 24f; k[AnB] = 30f;
                k[Curl] = 34f + S(4f) * 16f * w;
                break;
            case KPush: // up on both arms, back arched, dragging a knee in under itself
                k[HipsX] = 58f; k[HipsY] = 0.36f; k[HipsF] = -0.32f; k[HipsZ] = 0f; k[HipsYaw] = 6f;
                k[SpX] = -8f; k[SpY] = -6f; k[SpZ] = 0f; k[NkX] = -20f; k[HdX] = -14f; k[HdY] = 0f; k[Jaw] = 28f;
                k[ShAX] = -66f; k[ShAY] = 0f; k[ShAZ] = 14f; k[ElA] = -14f; k[HaA] = -58f; k[ShBX] = -58f; k[ShBY] = 0f; k[ShBZ] = -14f; k[ElB] = -22f; k[HaB] = -54f;
                k[HpAX] = -112f; k[HpAZ] = 8f; k[KnA] = 118f; k[AnA] = 12f; k[HpBX] = -34f; k[HpBZ] = -6f; k[KnB] = 62f; k[AnB] = 34f;
                k[Curl] = -8f;
                break;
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
        float boost = 1f + 2f * Mathf.Max(wSwing, wGrab) + 0.8f * wStagger + 0.6f * wRun + 0.5f * wFall;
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

    void Apply()
    {
        var P = O; // show the sprung pose
        rig.hips.localPosition = new Vector3(P[HipsS], P[HipsY], P[HipsF]);
        rig.hips.localRotation = Quaternion.Euler(P[HipsX], P[HipsYaw], P[HipsZ]);
        rig.spine.localRotation = Quaternion.Euler(P[SpX], P[SpY], P[SpZ]);
        rig.neck.localRotation = Quaternion.Euler(P[NkX], P[NkY], P[NkZ]);
        rig.head.localRotation = Quaternion.Euler(P[HdX], P[HdY], P[HdZ]);
        rig.jaw.localRotation = Quaternion.Euler(Mathf.Clamp(P[Jaw], 0f, 46f), 0f, 0f);
        rig.shA.localRotation = Quaternion.Euler(P[ShAX], P[ShAY], P[ShAZ]);
        rig.elA.localRotation = Quaternion.Euler(Mathf.Min(P[ElA], 0f), 0f, 0f);
        rig.handA.localRotation = Quaternion.Euler(P[HaA], 0f, 0f);
        rig.shB.localRotation = Quaternion.Euler(P[ShBX], P[ShBY], P[ShBZ]);
        rig.elB.localRotation = Quaternion.Euler(Mathf.Min(P[ElB], 0f), 0f, 0f);
        rig.handB.localRotation = Quaternion.Euler(P[HaB], 0f, 8.6f);
        rig.hipA.localRotation = Quaternion.Euler(P[HpAX], 0f, P[HpAZ]);
        rig.kneeA.localRotation = Quaternion.Euler(P[KnA], 0f, 0f);
        rig.ankleA.localRotation = Quaternion.Euler(P[AnA], 0f, 0f);
        rig.hipB.localRotation = Quaternion.Euler(P[HpBX], 0f, P[HpBZ]);
        rig.kneeB.localRotation = Quaternion.Euler(P[KnB], 0f, 0f);
        rig.ankleB.localRotation = Quaternion.Euler(P[AnB], 0f, 0f);
        if (farDetail) return; // fingers are too small to see from here
        for (int i = 0; i < rig.fingers.Count; i++)
            rig.fingers[i].localRotation = Quaternion.Euler(rig.fingerBase[i] + P[Curl] + Nz(1.6f, 30 + i) * 9f, 0f, rig.fingerZ[i]);
    }

    /// <summary>Head and eyes follow you once it has noticed you; searching, it looks about.</summary>
    void Gaze(float d2)
    {
        var st = lastState;
        bool can = st != RE4Target.State.Knockdown && st != RE4Target.State.Stagger && !target.IsFlying && target.IsAlive;
        bool see = can && target.Aggro, scan = can && target.Mind == RE4Target.Awareness.Searching;
        W(ref wLook, ref vLook, see || scan, 3.5f, 5f, Time.deltaTime);
        if (d2 > 30f * 30f) return;
        var eye = PlayerEye();
        Vector3 to = eye ? eye.position - rig.head.position : transform.forward;
        if (wLook > 0.01f)
        {
            float yaw, pitch;
            if (scan) { yaw = Mathf.Clamp(Nz(0.22f, 50) * 95f, -62f, 62f); pitch = Nz(0.3f, 51) * 14f; }
            else
            {   // relative to the way the chest is facing, as far as a neck will go
                Vector3 l = rig.spine.InverseTransformDirection(to);
                yaw = Mathf.Clamp(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, -72f, 72f);
                pitch = Mathf.Clamp(-Mathf.Atan2(l.y, Mathf.Sqrt(l.x * l.x + l.z * l.z)) * Mathf.Rad2Deg, -52f, 34f);
            }
            float loose = wSwing * 0.35f + wWalk * 0.2f;    // it can't hold its head quite still
            Quaternion aim = Quaternion.Euler(pitch, yaw, O[HdZ] + O[NkZ]), neck = Quaternion.Slerp(Quaternion.identity, aim, 0.42f);
            float w = wLook * (0.88f - loose);
            rig.neck.localRotation = Quaternion.Slerp(rig.neck.localRotation, neck, w);
            rig.head.localRotation = Quaternion.Slerp(rig.head.localRotation, Quaternion.Inverse(neck) * aim * Quaternion.Euler(Vel[HdX] * 0.012f, 0f, 0f), w);
        }
        if (farDetail) return;
        // eyes: locked on you, or drifting; they jump, they don't glide
        float saccade = Mathf.Floor(t * 1.9f + seed), jx = Mathf.Sin(saccade * 12.99f) * 3f, jy = Mathf.Sin(saccade * 78.2f) * 4f;
        for (int i = 0; i < rig.eyes.Count; i++)
        {
            float ex = jx * 1.6f, ey = jy * 2.5f + (i == 0 ? 2f : -3f) * varC; // not quite looking the same way
            if (see)
            {
                Vector3 l = rig.head.InverseTransformDirection(to);
                ey = Mathf.Clamp(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, -32f, 32f) + jy * 0.4f + (i == 0 ? 2f : -3f) * varC;
                ex = Mathf.Clamp(-Mathf.Atan2(l.y, Mathf.Sqrt(l.x * l.x + l.z * l.z)) * Mathf.Rad2Deg, -22f, 22f) + jx * 0.4f;
            }
            rig.eyes[i].localRotation = Quaternion.Euler(ex, ey, 0f);
        }
    }

    static Transform PlayerEye()
    {
        if (!playerEye) { var c = Camera.main; if (c) playerEye = c.transform; }
        return playerEye;
    }

    /// <summary>Shows RE4Target's telegraph colour as a glow on the body and in the eyes.</summary>
    void Telegraph()
    {
        Color tint = target.Tint;
        bool on = tint.a > 0.02f;
        bool warning = target.CurrentState == RE4Target.State.Windup, blow = target.BlowComing;
        bool light = on && TakeGlowLight(warning);
        glow.enabled = light;
        if (light) { glow.color = tint; glow.intensity = tint.a * (blow ? 4.8f : 3f); glow.range = blow ? GlowRange * 1.35f : GlowRange; }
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
