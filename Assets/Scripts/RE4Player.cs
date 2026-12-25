using UnityEngine;

/// <summary>
/// First-person controller tuned to feel like RE4 Remake:
/// deliberate walk speed, sprint, heavy slow-down while aiming,
/// lower look sensitivity while aiming, FOV zoom, and a 180° quick turn (double-tap dash).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class RE4Player : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 2.8f;
    public float runSpeed = 5.5f;
    public float aimMoveSpeed = 1.1f;
    [Tooltip("Multiplier when walking backwards / strafing without aiming.")]
    public float backpedalMultiplier = 0.7f;
    public float acceleration = 10f;
    public float gravity = -20f;

    [Header("Look")]
    public float lookSensitivity = 2f;
    public float aimSensitivityMultiplier = 0.5f;
    public float maxPitch = 80f;

    [Header("Camera")]
    public float eyeHeight = 1.6f;
    public float hipFov = 70f;
    public float aimFov = 50f;
    public float sprintFov = 76f;
    public float fovSharpness = 10f;
    public float bobAmount = 0.04f;
    [Tooltip("How fast the view catches up after a kerb or a stair (1/s). Lower = softer steps.")]
    public float stepSmoothing = 11f;
    [Tooltip("Stiffness of the eye height when crouching, standing up and landing (1/s). Lower = softer.")]
    public float eyeSpring = 18f;

    [Header("Crouch / Dodge (C or Ctrl)")]
    public float crouchEyeHeight = 1.05f;
    public float dodgeEyeHeight = 0.85f;
    public float crouchSpeedMultiplier = 0.5f;
    [Tooltip("How long a tap of crouch counts as a dodge.")]
    public float dodgeTime = 0.5f;

    [Header("Dash (Q) – RE3R-style")]
    public float dashDistance = 2.6f;
    public float dashTime = 0.3f;
    public float dashCooldown = 0.6f;
    [Tooltip("An attack landing this soon after starting a dash = perfect dodge (invulnerable).")]
    public float perfectDodgeWindow = 0.2f;
    [Tooltip("After an enemy hit lands, further enemy hits are ignored for this long (so a surrounding horde can't kill you in one frame).")]
    public float hitInvulnerability = 0.4f;
    [Tooltip("How long (real seconds) the slow-mo + instant reticle focus lasts after a perfect dodge.")]
    public float perfectDodgeSlowMo = 0.6f;
    public float perfectFocusTime = 1.5f;

    [Header("Quick Turn (double-tap dash)")]
    public float quickTurnTime = 0.3f;
    [Tooltip("Second dash press within this long of the first = quick turn (cancels the dash).")]
    public float quickTurnDoubleTap = 0.3f;

    public Camera Cam { get; private set; }
    public Transform CamPivot { get; private set; }
    public bool IsAiming { get; private set; }
    public bool IsSprinting { get; private set; }
    /// <summary>True through the turn's last frame too (the movement keys are ignored on all of them).</summary>
    public bool IsQuickTurning { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsDodging => Time.time < dodgeUntil;
    /// <summary>Crouched or mid-dodge: grab/dodgeable attacks miss.</summary>
    public bool CanEvade => IsCrouching || IsDodging;
    public bool IsDashing => Time.time < dashStart + dashTime;
    /// <summary>After a perfect dodge: guns snap their reticle to full focus.</summary>
    public bool PerfectFocusActive => Time.time < perfectFocusUntil;
    /// <summary>Horizontal speed relative to walk speed (0 = still, 1 = walking).</summary>
    public float MoveFactor { get; private set; }
    /// <summary>Current look rotation speed in degrees/second.</summary>
    public float LookSpeed { get; private set; }
    public Vector2 LookDelta { get; private set; }
    /// <summary>How far down you're looking (degrees; negative is up).</summary>
    public float LookPitch => pitch;
    public bool InputLocked => Cursor.lockState == CursorLockMode.Locked;
    /// <summary>True on the frame the mouse got captured (so that click doesn't also attack).</summary>
    public bool JustLockedCursor { get; private set; }

    [Header("Health")]
    public int maxHealth = 100;
    public int Health { get; private set; }
    public float DamageFlash { get; private set; }

    // Set every frame by RE4Knife.
    [System.NonSerialized] public bool AimBlocked;
    [System.NonSerialized] public bool ActionLocked;
    [System.NonSerialized] public float MoveMultiplier = 1f;
    /// <summary>Bent down to reach something low: how far (m) the eyes are below standing height.</summary>
    [System.NonSerialized] public float Stoop;
    // Set by RE4Knife while the knife is the equipped weapon (nothing to aim).
    [System.NonSerialized] public bool NoAimWeapon;
    // Set every frame by the active RE4Gun (scope).
    [System.NonSerialized] public float AimFovOverride;
    [System.NonSerialized] public float AimMoveMultiplier = 1f;
    [System.NonSerialized] public Vector2 ViewSway;
    // Set by RE4MapEditor while build mode is on (no aiming; RMB selects; no damage).
    [System.NonSerialized] public bool BuildMode;
    // Build mode fly camera: noclip, WASD along the view, Space up, C down, Shift fast.
    [System.NonSerialized] public bool BuildFly;
    public float flySpeed = 8f, flyFastSpeed = 22f;
    bool flying;
    Vector3 flyVel;
    /// <summary>In the Stormglass suit: <see cref="RE4Suit"/> does the moving, and looks after the camera. (Not while it's
    /// disarmed: then it's still on, <see cref="RE4Suit.Worn"/>, but everything works as it does without it.)</summary>
    [System.NonSerialized] public bool Suited;
    public RE4Suit Suit { get; private set; }
    public RE4Knife Knife { get; private set; }
    public RE4Parkour Parkour { get; private set; }
    public bool IsGrounded => cc.enabled && cc.isGrounded;
    /// <summary>Head-bob phase: a foot lands each time it passes a multiple of PI (RE4Footsteps).</summary>
    public float StridePhase => bobT;

    CharacterController cc;
    float yaw, pitch, vy, eyeLevel, eyeVel;
    Vector3 planarVel;
    float bobT, bobFade, stepOffset;
    Vector3 camBase;
    float kickPitch, kickYaw;
    float qtLeft, qtRate, lastDashTap = -10f;
    Vector3 spawnPos;
    float deathMsgUntil, dodgeMsgUntil, invulnUntil;
    string dodgeMsg = "DODGED";
    Color dodgeMsgColor = new Color(0.6f, 0.9f, 1f);
    float dashStart = -10f, perfectFocusUntil = -10f;
    Vector3 dashDir;
    float dashRollSide;
    float dodgeUntil = -10f, dodgeSide = 1f;
    GUIStyle promptStyle, deathStyle;
    AudioSource hurtSrc;
    Sfx.Bank blowSfx, biteSfx, gruntSfx;
    float lastGrunt = -10f;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        Health = maxHealth;
        spawnPos = transform.position;
        yaw = transform.eulerAngles.y;

        CamPivot = transform.Find("CameraPivot");
        if (!CamPivot)
        {
            CamPivot = new GameObject("CameraPivot").transform;
            CamPivot.SetParent(transform, false);
        }
        CamPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
        eyeLevel = eyeHeight;

        Cam = GetComponentInChildren<Camera>();
        if (!Cam)
        {
            var go = new GameObject("PlayerCamera");
            go.tag = "MainCamera";
            go.transform.SetParent(CamPivot, false);
            Cam = go.AddComponent<Camera>();
            Cam.nearClipPlane = 0.02f;
            go.AddComponent<AudioListener>();
        }
        RE4Kit.LeaveOutFarDetail(Cam);
        camBase = Cam.transform.localPosition;
        Cam.fieldOfView = hipFov;

        hurtSrc = gameObject.AddComponent<AudioSource>();
        hurtSrc.playOnAwake = false;
        hurtSrc.spatialBlend = 0f;
        hurtSrc.priority = 12; // getting hurt must always be heard
        blowSfx = Sfx.BodyBlow();
        biteSfx = Sfx.Bite();
        gruntSfx = Sfx.PainGrunt();
    }

    void Start()
    {
        Knife = GetComponentInChildren<RE4Knife>();
        Parkour = GetComponent<RE4Parkour>();
        if (Parkour && !GetComponent<RE4ClimbBody>()) gameObject.AddComponent<RE4ClimbBody>();
        if (!GetComponent<RE4PauseMenu>()) gameObject.AddComponent<RE4PauseMenu>();
        if (!GetComponent<RE4AttackCues>()) gameObject.AddComponent<RE4AttackCues>();
        if (!GetComponent<RE4Footsteps>()) gameObject.AddComponent<RE4Footsteps>();
        if (!GetComponent<RE4SlideFx>()) gameObject.AddComponent<RE4SlideFx>();
        if (!GetComponent<RE4MapEditor>()) gameObject.AddComponent<RE4MapEditor>();
        if (!GetComponent<RE4BarricadeKit>()) gameObject.AddComponent<RE4BarricadeKit>();
        Suit = GetComponent<RE4Suit>();
        if (!Suit) Suit = gameObject.AddComponent<RE4Suit>();
        LockCursor(true);
    }

    /// <summary>Out of the suit and back on your own feet, still going the way you were.</summary>
    public void LeaveSuit(Vector3 velocity)
    {
        Suited = false;
        if (Parkour) Parkour.enabled = true;
        cc.enabled = true;
        vy = velocity.y;
        planarVel = new Vector3(velocity.x, 0f, velocity.z);
        stepOffset = eyeVel = 0f;
        Cam.transform.localRotation = Quaternion.identity;
    }

    public static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    /// <summary>Called by the weapon. pitchKick/yawKick recover, permanentPitch stays.</summary>
    public void AddRecoil(float pitchKick, float yawKick, float permanentPitch)
    {
        kickPitch += pitchKick;
        kickYaw += yawKick;
        pitch = Mathf.Clamp(pitch - permanentPitch, -maxPitch, maxPitch);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        JustLockedCursor = false;
        // Esc opens the pause menu (RE4PauseMenu). If the mouse got freed some other way, a click recaptures it.
        if (!RE4PauseMenu.IsPaused && !RE4Inventory.IsOpen && !RE4MapEditor.WantsCursor && !InputLocked && GameInput.ClickPressed) { LockCursor(true); JustLockedCursor = true; }
        DamageFlash = Mathf.MoveTowards(DamageFlash, 0f, dt * 2f);
        RE4TimeOfDay.SetHeight(transform.position.y);

        Vector2 move = InputLocked && !ActionLocked ? GameInput.Move : Vector2.zero;
        Vector2 look = InputLocked ? GameInput.Look : Vector2.zero;

        // Quick turn: double-tap dash (not while aiming). The first tap still dashes; the second cancels it.
        bool dashTap = InputLocked && GameInput.DashPressed;
        if (dashTap && qtLeft <= 0f && !AimBlocked && !GameInput.Aim && Time.time - lastDashTap <= quickTurnDoubleTap)
        {
            qtLeft = quickTurnTime;
            qtRate = 180f / quickTurnTime;
            if (IsDashing) dashStart = Time.time - dashTime; // end the dash now; its cooldown runs from here
            dashTap = false;
            lastDashTap = -10f;
        }
        else if (dashTap) lastDashTap = Time.time;

        // Crouch: hold. A fresh press is also a short dodge (ducks lower + leans).
        bool canCrouch = InputLocked && !ActionLocked && qtLeft <= 0f;
        if (canCrouch && GameInput.CrouchPressed)
        {
            if (Parkour && !IsGrounded) Parkour.BufferRoll();                          // safety roll on landing
            else if (Parkour && (Parkour.BlocksAim || Parkour.TryStartSlide(planarVel, IsSprinting))) { }   // slide (or already in one)
            else
            {
                dodgeUntil = Time.time + dodgeTime;
                dodgeSide = move.x != 0f ? Mathf.Sign(move.x) : (Random.value < 0.5f ? -1f : 1f);
            }
        }
        bool parkourBusy = Parkour && Parkour.BlocksAim;
        IsCrouching = (canCrouch && GameInput.Crouch && !parkourBusy) || IsDodging || (Parkour && Parkour.LowStance)
                      || (IsCrouching && IsGrounded && Parkour && !parkourBusy && Parkour.NoHeadroom); // under a duct: stay down

        // Dash: quick burst in the input direction (backwards with no input).
        if (InputLocked && !ActionLocked && qtLeft <= 0f && !IsDashing && Time.time >= dashStart + dashTime + dashCooldown
            && dashTap)
        {
            Vector2 d = move.sqrMagnitude > 0.01f ? move.normalized : new Vector2(0f, -1f);
            dashDir = transform.right * d.x + transform.forward * d.y;
            dashRollSide = Mathf.Abs(d.x) > 0.1f ? Mathf.Sign(d.x) : 0f;
            dashStart = Time.time;
            dodgeUntil = -10f; // cancels a crouch-dodge
        }
        if (IsDashing) IsCrouching = false;

        IsAiming = InputLocked && GameInput.Aim && !BuildMode && !NoAimWeapon && qtLeft <= 0f && !AimBlocked && !ActionLocked && !IsDashing && !parkourBusy;
        IsSprinting = !IsAiming && !AimBlocked && !IsCrouching && qtLeft <= 0f && GameInput.Sprint && move.y > 0.1f;

        IsQuickTurning = qtLeft > 0f;
        if (qtLeft > 0f)
        {
            float step = Mathf.Min(dt, qtLeft);
            yaw += qtRate * step;
            qtLeft -= step;
            look = Vector2.zero;
            move = Vector2.zero;
        }

        // ---- Look ----
        float sens = lookSensitivity * (IsAiming ? aimSensitivityMultiplier : 1f);
        if (IsAiming && AimFovOverride > 0f) sens *= AimFovOverride / aimFov; // slower look when zoomed in
        Vector2 lookDeg = look * sens;
        yaw += lookDeg.x;
        pitch = Mathf.Clamp(pitch - lookDeg.y, -maxPitch, maxPitch);
        LookDelta = lookDeg;
        LookSpeed = lookDeg.magnitude / Mathf.Max(dt, 1e-4f);

        float recover = 1f - Mathf.Exp(-9f * dt);
        kickPitch = Mathf.Lerp(kickPitch, 0f, recover);
        kickYaw = Mathf.Lerp(kickYaw, 0f, recover);

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        float roll = 0f;
        if (IsDodging)
        {
            float dp = 1f - (dodgeUntil - Time.time) / dodgeTime;
            roll = Mathf.Sin(dp * Mathf.PI) * 10f * -dodgeSide;
        }
        if (IsDashing)
        {
            float dp = (Time.time - dashStart) / dashTime;
            roll += Mathf.Sin(dp * Mathf.PI) * 8f * -dashRollSide;
        }
        if (Parkour) roll += Parkour.CameraRoll + Parkour.ShakeRoll;
        float pitchFx = Parkour ? Parkour.CameraPitch + Parkour.ShakePitch : 0f;
        CamPivot.localRotation = Quaternion.Euler(pitch - kickPitch + ViewSway.y + pitchFx, kickYaw + ViewSway.x, roll);

        float eye = IsDodging ? dodgeEyeHeight : (IsCrouching ? crouchEyeHeight : eyeHeight);
        if (IsDashing) eye -= Mathf.Sin((Time.time - dashStart) / dashTime * Mathf.PI) * 0.15f;
        if (Parkour) eye += Parkour.EyeOffset;
        if (Stoop > 0f) eye = Mathf.Min(eye, Mathf.Max(eyeHeight - Stoop, 0.6f));
        // Critically damped spring: ducking and standing up ease in as well as out, and a landing's impact
        // (added to eyeVel in MoveBody) sinks into the knees instead of stopping the view dead.
        float off = eyeLevel - eye, pull = (eyeVel + eyeSpring * off) * dt, decay = Mathf.Exp(-eyeSpring * dt);
        eyeVel = (eyeVel - eyeSpring * pull) * decay;
        eyeLevel = eye + (off + pull) * decay;
        cc.height = IsCrouching ? 1.2f : 1.8f;
        cc.center = new Vector3(0f, cc.height * 0.5f, 0f);

        // ---- Build mode fly camera ----
        if (BuildFly != flying)
        {
            flying = BuildFly;
            flyVel = Vector3.zero;
            planarVel = Vector3.zero;
            vy = 0f;
            if (flying) { if (Parkour) Parkour.enabled = false; cc.enabled = false; } // parkour's reset turns the controller back on, so it goes first
            else { cc.enabled = true; if (Parkour) Parkour.enabled = true; }
        }
        if (flying)
        {
            bool ctrlHeld = GameInput.KeyHeld(KeyCode.LeftControl) || GameInput.KeyHeld(KeyCode.RightControl)
                         || GameInput.KeyHeld(KeyCode.LeftCommand) || GameInput.KeyHeld(KeyCode.RightCommand);
            float upDown = 0f;
            if (InputLocked && !ctrlHeld) // Ctrl is for the editor's shortcuts (Ctrl+Z / C / V ...)
                upDown = (GameInput.Jump ? 1f : 0f) - (GameInput.CrouchRaw ? 1f : 0f);
            Vector3 fwd = Cam.transform.forward, right = Cam.transform.right;
            Vector3 dir = Vector3.ClampMagnitude(fwd * move.y + right * move.x + Vector3.up * upDown, 1f);
            float fs = InputLocked && GameInput.Sprint ? flyFastSpeed : flySpeed;
            flyVel = Vector3.Lerp(flyVel, dir * fs, 1f - Mathf.Exp(-10f * dt));
            transform.position += flyVel * dt;
            stepOffset = 0f;
            CamPivot.localPosition = new Vector3(0f, eyeLevel, 0f);
            MoveFactor = 0f;
            IsSprinting = false;
            Cam.transform.localPosition = Vector3.Lerp(Cam.transform.localPosition, camBase, 1f - Mathf.Exp(-15f * dt));
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, hipFov, 1f - Mathf.Exp(-fovSharpness * dt));
            return;
        }

        if (Suited && Suit)
        {
            if (Parkour && Parkour.enabled) Parkour.enabled = false;
            planarVel = Vector3.zero;
            vy = stepOffset = 0f;
            CamPivot.localPosition = new Vector3(0f, eyeLevel, 0f);
            MoveFactor = 0f;
            IsSprinting = false;
            Suit.Drive(move, dt);
            return;
        }

        // ---- Move ----
        bool tucked = IsCrouching && !IsGrounded && !IsDodging; // crouching in mid-air (to land sliding) costs no speed
        float speed = IsAiming ? aimMoveSpeed : (IsSprinting || tucked && GameInput.Sprint && move.y > 0.1f ? runSpeed : walkSpeed);
        if (!IsAiming && !IsSprinting && (move.y < -0.1f || Mathf.Abs(move.y) < 0.1f && move.x != 0f))
            speed *= backpedalMultiplier;
        speed *= MoveMultiplier;
        if (IsAiming) speed *= AimMoveMultiplier;
        if (IsCrouching && !tucked) speed *= IsDodging ? 0.3f : crouchSpeedMultiplier;

        Vector3 wish = (transform.right * move.x + transform.forward * move.y) * speed;
        float accel = Parkour && !IsGrounded ? acceleration * Parkour.airControl : acceleration;
        planarVel = Parkour && !IsGrounded
            ? Parkour.AirMove(planarVel, wish, accel, dt) // keeps momentum from jumps and launches
            : Vector3.Lerp(planarVel, wish, 1f - Mathf.Exp(-accel * dt));
        if (IsDashing)
        {
            // Linear ease-out: v0 = 2D/T so the dash covers exactly dashDistance.
            float dp = (Time.time - dashStart) / dashTime;
            planarVel = dashDir * (2f * dashDistance / dashTime * (1f - dp));
        }

        var control = Parkour ? Parkour.Tick(move, ref planarVel, ref vy, dt) : RE4Parkour.Control.Normal;
        if (control != RE4Parkour.Control.Override) // Override: parkour moved us itself (climb / vault)
        {
            if (control == RE4Parkour.Control.Normal)
            {
                if (cc.isGrounded && vy < 0f) vy = -2f;
                vy += gravity * dt;
            }
            MoveBody(control == RE4Parkour.Control.Normal, dt);
        }

        // The view glides over kerbs and stairs instead of hopping up each one.
        stepOffset *= Mathf.Exp(-stepSmoothing * dt);
        CamPivot.localPosition = new Vector3(0f, eyeLevel + stepOffset, 0f);
        if (Parkour && Parkour.ViewLean != Vector3.zero) CamPivot.position += Parkour.ViewLean;

        float hs = new Vector3(planarVel.x, 0f, planarVel.z).magnitude;
        MoveFactor = hs / walkSpeed;

        // ---- Head bob + FOV ----
        // Only while the feet are on something; sin² rises and falls softly where |sin| would jolt on every step.
        bool stepping = IsGrounded || (Parkour && Parkour.State == RE4Parkour.Move.WallRunning);
        if (hs > 0.1f && stepping) bobT += dt * (IsSprinting ? 11f : 8f) * Mathf.Clamp01(hs / walkSpeed);
        bobFade = Mathf.MoveTowards(bobFade, stepping ? 1f : 0f, dt * 5f);
        float amp = bobAmount * Mathf.Clamp01(hs / runSpeed) * (IsAiming ? 0.25f : 1f) * bobFade;
        float sinT = Mathf.Sin(bobT);
        Vector3 bob = new Vector3(Mathf.Cos(bobT) * amp * 0.6f, sinT * sinT * amp, 0f);
        Cam.transform.localPosition = Vector3.Lerp(Cam.transform.localPosition, camBase + bob, 1f - Mathf.Exp(-15f * dt));

        bool rushing = Parkour && (Parkour.State == RE4Parkour.Move.Sliding || !IsGrounded && hs > runSpeed); // crouching at speed keeps the wide view
        float targetFov = IsAiming ? (AimFovOverride > 0f ? AimFovOverride : aimFov) : (IsSprinting || IsDashing || rushing ? sprintFov : hipFov);
        if (Parkour && !IsAiming) targetFov += Parkour.FovKick;
        Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSharpness * dt));
    }

    /// <summary>
    /// Move the controller, keeping the feet on the ground down slopes, stairs and kerbs (rather than skipping
    /// off them), and note any step up or down for the view to smooth out.
    /// </summary>
    void MoveBody(bool canStick, float dt)
    {
        bool wasGrounded = cc.isGrounded;
        float fall = vy;
        Vector3 from = transform.position;
        cc.Move((planarVel + Vector3.up * vy) * dt);
        if (vy > 0f && (cc.collisionFlags & CollisionFlags.Above) != 0) vy = 0f; // bumped the ceiling: fall, don't hang there

        const int Mask = ~(1 << 2);
        if (canStick && wasGrounded && !cc.isGrounded && vy <= 0f)
        {
            const float up = 0.3f;
            if (Physics.Raycast(transform.position + Vector3.up * up, Vector3.down, out var below, up + cc.skinWidth + cc.stepOffset,
                                Mask, QueryTriggerInteraction.Ignore) && below.normal.y > 0.6f)
                cc.Move(Vector3.down * (below.distance - up + 0.02f));
            else vy = 0f; // off an edge: the fall starts from rest
        }

        if (!wasGrounded && cc.isGrounded && fall < -3f) eyeVel += Mathf.Max(fall, -14f) * 0.55f;
        if (!wasGrounded || !cc.isGrounded) return;
        Vector3 d = transform.position - from;
        float slope = 0f; // the part of the climb that is just the ground's own pitch
        if (Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out var g, 1f, Mask, QueryTriggerInteraction.Ignore)
            && g.normal.y > 0.5f)
            slope = -(g.normal.x * d.x + g.normal.z * d.z) / g.normal.y;
        float ramp = Mathf.Clamp(d.y, Mathf.Min(0f, slope), Mathf.Max(0f, slope));
        stepOffset = Mathf.Clamp(stepOffset - (d.y - ramp), -0.5f, 0.5f);
    }

    public void Push(Vector3 velocity) => planarVel += velocity;

    /// <summary>Step this way now (flat velocity). Give it every frame; without it you come to a stop.</summary>
    public void StepAt(Vector3 velocity) => planarVel = velocity;

    /// <summary>Turn the view (e.g. climbing round a corner).</summary>
    public void AddYaw(float degrees) => yaw += degrees;

    /// <summary>Turn the view this much of the way (0-1) to a point.</summary>
    public void LookToward(Vector3 point, float share)
    {
        Vector3 d = point - Cam.transform.position;
        float flat = new Vector2(d.x, d.z).magnitude;
        if (flat < 0.05f) return;
        yaw += Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg) * share;
        pitch = Mathf.Clamp(Mathf.Lerp(pitch, -Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg, share), -maxPitch, maxPitch);
    }

    public enum AttackResult { Hit, Parried, Dodged }

    /// <summary>
    /// Called by enemies when their attack connects.
    /// Dodgeable attacks miss if you're crouched/dodging. Blockable attacks can be parried by the knife.
    /// </summary>
    public AttackResult ReceiveAttack(RE4Target attacker, int damage, bool blockable = true, bool dodgeable = false)
    {
        if (BuildMode) return AttackResult.Dodged; // nothing hurts you while building
        // Perfect dodge: any attack landing right after a dash starts misses.
        if (Time.time - dashStart <= perfectDodgeWindow)
        {
            ShowDodgeMsg("PERFECT DODGE", new Color(1f, 0.85f, 0.3f));
            perfectFocusUntil = Time.time + perfectFocusTime;
            StopAllCoroutines();
            StartCoroutine(SlowMo(0.2f, perfectDodgeSlowMo));
            return AttackResult.Dodged;
        }
        if (dodgeable && CanEvade)
        {
            ShowDodgeMsg("DODGED", new Color(0.6f, 0.9f, 1f));
            return AttackResult.Dodged;
        }
        if (blockable && Knife && Knife.TryParry(attacker)) return AttackResult.Parried;
        if (Time.time < invulnUntil) return AttackResult.Hit; // just got hit: brief grace period, no damage
        invulnUntil = Time.time + hitInvulnerability;

        Vector3 away = transform.position - attacker.transform.position;
        away.y = 0f;
        Push(away.normalized * 4f);
        hurtSrc.PlayOneShot(attacker && attacker.IsGrabAttack ? biteSfx.Next() : blowSfx.Next());
        TakeDamage(damage);
        return AttackResult.Hit;
    }

    /// <summary>Restores health up to max. Returns how much was actually healed.</summary>
    public int Heal(int amount)
    {
        int healed = Mathf.Clamp(maxHealth - Health, 0, Mathf.Max(0, amount));
        Health += healed;
        return healed;
    }

    /// <summary>Raw damage (enemy hits, fall damage). Respawns at the start on death.</summary>
    /// <summary>Restores health, up to the maximum.</summary>
    public void Heal(int amount) => Health = Mathf.Min(maxHealth, Health + Mathf.Max(0, amount));

    /// <summary>Raises max health and refills it (upgrade syringe).</summary>
    public void AddMaxHealth(int amount)
    {
        maxHealth += amount;
        Health = maxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (Suit && Suit.Worn) damage = Suit.Absorb(damage);
        if (damage <= 0 || BuildMode) return;
        Health -= damage;
        DamageFlash = 1f;
        if (Time.time - lastGrunt > 0.35f) { lastGrunt = Time.time; hurtSrc.PlayOneShot(gruntSfx.Next()); }
        AddRecoil(6f, Random.Range(-4f, 4f), 0f);

        if (Health <= 0)
        {
            Health = maxHealth;
            if (Suit && Suit.Worn) Suit.Lose();
            if (Parkour) Parkour.ResetState(); // off any ledge / cable / rope, or it would pull us back
            cc.enabled = false;
            transform.position = spawnPos;
            cc.enabled = true;
            planarVel = Vector3.zero;
            vy = stepOffset = 0f;
            deathMsgUntil = Time.time + 2.5f;
        }
    }

    void ShowDodgeMsg(string text, Color c)
    {
        dodgeMsg = text;
        dodgeMsgColor = c;
        dodgeMsgUntil = Time.unscaledTime + 0.9f;
    }

    System.Collections.IEnumerator SlowMo(float scale, float realSeconds)
    {
        Time.timeScale = scale;
        yield return new WaitForSecondsRealtime(realSeconds);
        Time.timeScale = 1f;
    }

    void OnDisable() => Time.timeScale = 1f;

    void OnGUI()
    {
        if (DamageFlash > 0f)
        {
            GUI.color = new Color(0.7f, 0f, 0f, DamageFlash * 0.45f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        RE4Hud.Health(Health, maxHealth);

        if (promptStyle == null)
            promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;

        foreach (var t in RE4Target.All)
        {
            if (RE4AttackCues.On) break; // the marker on the attacker says it
            if (!t.DodgePromptActive || (t.transform.position - transform.position).sqrMagnitude > 3.5f * 3.5f) continue;
            GUI.color = new Color(1f, 0.25f, 0.2f);
            GUI.Label(new Rect(cx - 150f, cy + 95f, 300f, 40f), $"[{KeyBindings.Label(GameAction.Crouch)}]  DODGE", promptStyle);
            GUI.color = Color.white;
            break;
        }

        float dm = dodgeMsgUntil - Time.unscaledTime;
        if (dm > 0f)
        {
            Color c = dodgeMsgColor;
            c.a = Mathf.Clamp01(dm * 2f);
            GUI.color = c;
            GUI.Label(new Rect(cx - 200f, cy - 80f, 400f, 40f), dodgeMsg, promptStyle);
            GUI.color = Color.white;
        }

        if (Time.time < deathMsgUntil)
        {
            if (deathStyle == null)
                deathStyle = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var style = deathStyle;
            GUI.color = new Color(0.8f, 0.1f, 0.1f);
            GUI.Label(new Rect(0f, Screen.height * 0.35f, Screen.width, 60f), "YOU DIED", style);
            GUI.color = Color.white;
        }
    }
}
