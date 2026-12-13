using UnityEngine;

/// <summary>
/// Dying Light 2–style parkour layered on RE4Player:
/// - Jump (Space) with coyote time + input buffer, sprint-jump momentum, low air control.
/// - Climb / mantle: jump at (or hold Space in the air against) a ledge up to ~2.3 m above your feet.
/// - Vault: sprint + jump at a low, thin obstacle to hop over it without losing speed.
/// - Wall climb boost: hold Space + forward into a tall wall while airborne for one extra kick upward.
/// - Wall run: airborne at speed next to a wall, holding forward. Space = wall jump off it.
/// - Slide: crouch while sprinting.
/// - Landing: big falls cause a hard landing (slowdown) or damage. Press crouch just before
///   touching down for a safety roll that cancels both.
/// RE4Player calls <see cref="Tick"/> once per frame from its movement step.
/// </summary>
[RequireComponent(typeof(RE4Player))]
public class RE4Parkour : MonoBehaviour
{
    [Header("Jump")]
    public float jumpSpeed = 7f;
    public float coyoteTime = 0.15f;
    public float jumpBuffer = 0.15f;
    public float sprintJumpBoost = 1.1f;
    [Tooltip("Fraction of ground acceleration available in the air.")]
    public float airControl = 0.15f;

    [Header("Climb / Mantle")]
    public float minClimbHeight = 0.45f;
    public float maxClimbHeight = 2.3f;
    public float climbCheckDistance = 0.9f;

    [Header("Vault")]
    public float maxVaultHeight = 1.3f;
    public float maxVaultDepth = 1.4f;
    public float vaultMinSpeed = 2.5f;
    public float vaultTime = 0.45f;

    [Header("Wall Climb Boost")]
    public float wallClimbBoost = 6f;

    [Header("Wall Run")]
    public float wallRunMinSpeed = 3.5f;
    public float wallRunMaxTime = 1.3f;
    public float wallRunGravityScale = 0.25f;
    public float wallJumpOut = 4.5f;
    public float wallJumpUp = 6.5f;

    [Header("Slide")]
    public float slideSpeed = 8.5f;
    public float slideEndSpeed = 3f;
    public float slideTime = 0.9f;

    [Header("Landing")]
    public float hardLandingSpeed = 9f;
    public float fallDamageSpeed = 14f;
    public float fallDamagePerMetrePerSecond = 7f;
    public float rollBufferTime = 0.4f;
    public float rollTime = 0.55f;

    public enum Move { None, Climbing, Vaulting, WallRunning, Sliding, Rolling }
    public enum Control { Normal, NoGravity, Override }

    public Move State { get; private set; }
    public bool BlocksAim => State != Move.None;
    /// <summary>Sliding / rolling: use the crouched capsule.</summary>
    public bool LowStance => State == Move.Sliding || State == Move.Rolling;
    public float CameraPitch { get; private set; }
    public float CameraRoll { get; private set; }
    public float EyeOffset { get; private set; }

    const int Mask = ~(1 << 2); // everything but Ignore Raycast (the player)

    RE4Player player;
    CharacterController cc;

    float lastGrounded = -10f, jumpPressedAt = -10f, rollPressedAt = -10f;
    bool prevGrounded = true, wallClimbUsed;

    // Climb / vault (scripted movement)
    Vector3 p0, p1, p2, exitVel;
    float moveStart, moveDur, arcTop;

    // Wall run
    Vector3 wallNormal, runDir;
    float runSpeed, wallRunStart, lastWallJump = -10f, wallSide;

    // Slide / roll
    Vector3 slideDir, rollDir;
    float slideStart, rollStart, rollSpeed;

    float landDip;
    string popup;
    float popupUntil;
    GUIStyle popupStyle;

    void Awake()
    {
        player = GetComponent<RE4Player>();
        cc = GetComponent<CharacterController>();
    }

    // ------------------------------------------------------------------ main step

    public Control Tick(Vector2 move, ref Vector3 planarVel, ref float vy, float dt)
    {
        Control c = TickInner(move, ref planarVel, ref vy, dt);
        UpdateCameraFx(dt);
        return c;
    }

    Control TickInner(Vector2 move, ref Vector3 planarVel, ref float vy, float dt)
    {
        float now = Time.time;
        bool input = player.InputLocked;
        bool grounded = cc.enabled && cc.isGrounded;

        if (grounded) { lastGrounded = now; wallClimbUsed = false; }
        if (input && GameInput.JumpPressed) jumpPressedAt = now;
        bool jumpBuffered = now - jumpPressedAt <= jumpBuffer;
        bool jumpHeld = input && GameInput.Jump;

        // Landing (vy still holds the impact speed this frame)
        if (grounded && !prevGrounded && State != Move.Climbing && State != Move.Vaulting) OnLand(-vy, ref planarVel);
        prevGrounded = grounded;

        switch (State)
        {
            case Move.Climbing:
            case Move.Vaulting:
                return TickScripted(ref planarVel, ref vy);
            case Move.WallRunning:
                return TickWallRun(move, jumpBuffered, grounded, ref planarVel, ref vy, dt);
            case Move.Sliding:
                return TickSlide(jumpBuffered, grounded, ref planarVel, ref vy, dt);
            case Move.Rolling:
                return TickRoll(ref planarVel);
        }

        if (!input || player.ActionLocked) return Control.Normal;

        // Jump pressed at a ledge/obstacle → vault or climb instead of jumping.
        if (jumpBuffered && TryClimbOrVault(planarVel)) { jumpPressedAt = -10f; return Control.Override; }

        // Airborne + holding jump + pushing forward → grab ledges as they come into reach.
        if (!grounded && jumpHeld && move.y > 0.1f && TryClimbOrVault(planarVel)) return Control.Override;

        // Jump
        if (jumpBuffered && (grounded || now - lastGrounded <= coyoteTime) && vy <= 0.1f)
        {
            vy = jumpSpeed;
            if (player.IsSprinting) planarVel *= sprintJumpBoost;
            lastGrounded = -10f;
            jumpPressedAt = -10f;
            return Control.Normal;
        }

        if (!grounded)
        {
            if (TryStartWallRun(move, planarVel, ref vy)) return Control.NoGravity;

            // Kick off a tall wall for extra height (once per airtime)
            if (jumpHeld && !wallClimbUsed && move.y > 0.5f && vy < 4f && WallAhead(0.7f, out _))
            {
                vy = wallClimbBoost;
                wallClimbUsed = true;
            }
        }
        return Control.Normal;
    }

    // ------------------------------------------------------------------ climb / vault

    static bool IsEnemy(Collider c) => c.GetComponent<TargetHitbox>() != null;

    bool WallAhead(float distance, out RaycastHit hit)
    {
        return Physics.Raycast(transform.position + Vector3.up * 1.2f, transform.forward, out hit, distance, Mask,
                               QueryTriggerInteraction.Ignore)
               && Mathf.Abs(hit.normal.y) < 0.3f && !IsEnemy(hit.collider);
    }

    bool FindLedge(out Vector3 wallPoint, out Vector3 inward, out float topY)
    {
        wallPoint = inward = Vector3.zero;
        topY = 0f;
        Vector3 feet = transform.position, fwd = transform.forward;

        RaycastHit wall = default;
        bool found = false;
        for (float y = 0.3f; y <= 1.9f; y += 0.2f)
        {
            if (Physics.Raycast(feet + Vector3.up * y, fwd, out var h, climbCheckDistance, Mask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(h.normal.y) < 0.3f && Vector3.Angle(-h.normal, fwd) < 50f && !IsEnemy(h.collider))
            {
                wall = h;
                found = true;
                break;
            }
        }
        if (!found) return false;

        inward = -wall.normal;
        inward.y = 0f;
        inward.Normalize();

        Vector3 origin = new Vector3(wall.point.x, feet.y + maxClimbHeight + 0.3f, wall.point.z) + inward * 0.25f;
        if (Physics.CheckSphere(origin, 0.05f, Mask, QueryTriggerInteraction.Ignore)) return false; // wall taller than reach
        if (!Physics.Raycast(origin, Vector3.down, out var top, maxClimbHeight + 0.3f, Mask, QueryTriggerInteraction.Ignore)
            || top.normal.y < 0.7f || IsEnemy(top.collider))
            return false;

        wallPoint = wall.point;
        topY = top.point.y;
        return true;
    }

    static bool HasHeadroom(Vector3 feet, float height = 1.8f)
    {
        const float r = 0.3f;
        return !Physics.CheckCapsule(feet + Vector3.up * (r + 0.05f), feet + Vector3.up * (height - r), r, Mask,
                                     QueryTriggerInteraction.Ignore);
    }

    bool FindVaultLanding(Vector3 wallPoint, Vector3 inward, float topY, out Vector3 land)
    {
        land = Vector3.zero;
        for (float d = 0.3f; d <= maxVaultDepth + 0.01f; d += 0.15f)
        {
            Vector3 o = new Vector3(wallPoint.x, topY + 0.2f, wallPoint.z) + inward * d;
            if (Physics.Raycast(o, Vector3.down, out var onTop, 0.5f, Mask, QueryTriggerInteraction.Ignore)
                && onTop.point.y > topY - 0.3f)
                continue; // still on top of the obstacle

            Vector3 l = o + inward * 0.5f;
            if (!Physics.Raycast(l, Vector3.down, out var g, 6f, Mask, QueryTriggerInteraction.Ignore)) return false;
            land = g.point;
            return land.y < topY - 0.3f && HasHeadroom(land);
        }
        return false; // too deep to vault over
    }

    bool TryClimbOrVault(Vector3 planarVel)
    {
        if (!FindLedge(out Vector3 wallPoint, out Vector3 inward, out float topY)) return false;
        float h = topY - transform.position.y;
        if (h < minClimbHeight || h > maxClimbHeight) return false;

        float hs = new Vector3(planarVel.x, 0f, planarVel.z).magnitude;
        if (h <= maxVaultHeight && hs >= vaultMinSpeed && FindVaultLanding(wallPoint, inward, topY, out Vector3 land))
        {
            State = Move.Vaulting;
            p0 = transform.position;
            p2 = land;
            arcTop = topY + 0.15f;
            moveDur = vaultTime;
            exitVel = inward * Mathf.Max(hs, 4f);
            BeginScripted();
            return true;
        }

        Vector3 stand = new Vector3(wallPoint.x, topY, wallPoint.z) + inward * 0.45f;
        if (!HasHeadroom(stand)) return false;

        State = Move.Climbing;
        p0 = transform.position;
        p1 = Vector3.Lerp(p0, stand, 0.3f);
        p1.y = topY + 0.1f;
        p2 = stand;
        moveDur = 0.25f + 0.15f * h;
        exitVel = inward * 1.5f;
        BeginScripted();
        return true;
    }

    void BeginScripted()
    {
        moveStart = Time.time;
        cc.enabled = false;
    }

    Control TickScripted(ref Vector3 planarVel, ref float vy)
    {
        float p = Mathf.Clamp01((Time.time - moveStart) / moveDur);
        Vector3 pos;

        if (State == Move.Climbing)
        {
            const float split = 0.65f;
            pos = p < split
                ? Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, p / split))
                : Vector3.Lerp(p1, p2, Mathf.SmoothStep(0f, 1f, (p - split) / (1f - split)));
        }
        else
        {
            pos = Vector3.Lerp(p0, p2, p);
            float baseY = Mathf.Lerp(p0.y, p2.y, p);
            float lift = Mathf.Max(0f, arcTop - Mathf.Lerp(p0.y, p2.y, 0.5f));
            pos.y = baseY + Mathf.Sin(p * Mathf.PI) * lift;
        }
        transform.position = pos;
        planarVel = exitVel;
        vy = 0f;

        if (p >= 1f)
        {
            State = Move.None;
            cc.enabled = true;
            prevGrounded = true;
            vy = -2f;
        }
        return Control.Override;
    }

    // ------------------------------------------------------------------ wall run

    bool TryStartWallRun(Vector2 move, Vector3 planarVel, ref float vy)
    {
        if (move.y < 0.5f || Time.time - lastWallJump < 0.35f) return false;
        Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
        if (hv.magnitude < wallRunMinSpeed) return false;

        foreach (float side in new[] { 1f, -1f })
        {
            Vector3 dir = transform.right * side;
            if (!Physics.Raycast(transform.position + Vector3.up * 1f, dir, out var h, 0.85f, Mask, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(h.normal.y) > 0.2f || IsEnemy(h.collider))
                continue;
            if (!Physics.Raycast(transform.position + Vector3.up * 1.6f, dir, 1f, Mask, QueryTriggerInteraction.Ignore))
                continue; // too short to run on

            Vector3 along = Vector3.ProjectOnPlane(hv, h.normal);
            along.y = 0f;
            if (along.magnitude < wallRunMinSpeed * 0.7f) continue; // running into it, not along it

            wallNormal = h.normal;
            runDir = along.normalized;
            runSpeed = Mathf.Max(hv.magnitude, 6f);
            wallRunStart = Time.time;
            wallSide = side;
            vy = Mathf.Max(vy, 2f);
            State = Move.WallRunning;
            return true;
        }
        return false;
    }

    Control TickWallRun(Vector2 move, bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        float t = Time.time - wallRunStart;

        if (jumpBuffered)
        {
            planarVel = runDir * (runSpeed * 0.85f) + wallNormal * wallJumpOut;
            vy = wallJumpUp;
            lastWallJump = Time.time;
            jumpPressedAt = -10f;
            State = Move.None;
            return Control.Normal;
        }

        bool still = Physics.Raycast(transform.position + Vector3.up * 1f, -wallNormal, out var h, 1f, Mask,
                                     QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.2f;
        if (!still || grounded || t > wallRunMaxTime || move.y < 0.1f || !player.InputLocked)
        {
            State = Move.None;
            return Control.Normal;
        }

        // Follow the wall surface
        wallNormal = h.normal;
        Vector3 along = Vector3.ProjectOnPlane(runDir, wallNormal);
        along.y = 0f;
        if (along.sqrMagnitude > 1e-4f) runDir = along.normalized;

        vy += player.gravity * wallRunGravityScale * (t > wallRunMaxTime * 0.5f ? 2.5f : 1f) * dt;
        planarVel = runDir * runSpeed - wallNormal * 1f;
        return Control.NoGravity;
    }

    // ------------------------------------------------------------------ slide / roll / landing

    /// <summary>Called by RE4Player when crouch is pressed while sprinting.</summary>
    public bool TryStartSlide(Vector3 planarVel)
    {
        if (State != Move.None || !cc.isGrounded) return false;
        Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
        if (hv.magnitude < player.walkSpeed * 1.1f) return false;
        slideDir = hv.normalized;
        slideStart = Time.time;
        State = Move.Sliding;
        return true;
    }

    /// <summary>Called by RE4Player when crouch is pressed in the air.</summary>
    public void BufferRoll() => rollPressedAt = Time.time;

    Control TickSlide(bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        float p = (Time.time - slideStart) / slideTime;
        slideDir = Vector3.RotateTowards(slideDir, transform.forward, 0.8f * dt, 0f); // slight steering
        float speed = Mathf.Lerp(slideSpeed, slideEndSpeed, Mathf.Clamp01(p));
        planarVel = slideDir * speed;

        if (jumpBuffered && grounded)
        {
            vy = jumpSpeed;
            planarVel = slideDir * (speed * 1.05f);
            jumpPressedAt = -10f;
            State = Move.None;
            return Control.Normal;
        }
        if (p >= 1f || (!grounded && p > 0.2f)) State = Move.None;
        return Control.Normal;
    }

    Control TickRoll(ref Vector3 planarVel)
    {
        float p = (Time.time - rollStart) / rollTime;
        planarVel = rollDir * (rollSpeed * (1f - 0.4f * p));
        if (p >= 1f) State = Move.None;
        return Control.Normal;
    }

    void OnLand(float impact, ref Vector3 planarVel)
    {
        if (impact < hardLandingSpeed)
        {
            if (impact > 5f) landDip = Mathf.Max(landDip, 0.3f);
            return;
        }

        if (Time.time - rollPressedAt <= rollBufferTime)
        {
            Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
            rollDir = hv.sqrMagnitude > 0.25f ? hv.normalized : transform.forward;
            rollSpeed = Mathf.Max(hv.magnitude, 4f);
            rollStart = Time.time;
            State = Move.Rolling;
            ShowPopup("SAFETY ROLL");
            return;
        }

        landDip = 1f;
        planarVel *= 0.3f;
        if (impact > fallDamageSpeed)
            player.TakeDamage(Mathf.RoundToInt((impact - fallDamageSpeed) * fallDamagePerMetrePerSecond));
    }

    // ------------------------------------------------------------------ camera

    void UpdateCameraFx(float dt)
    {
        float roll = 0f, eye = 0f, pitch = 0f;
        switch (State)
        {
            case Move.Climbing:
            {
                float p = Mathf.Clamp01((Time.time - moveStart) / moveDur);
                pitch = Mathf.Sin(p * Mathf.PI) * 12f;
                eye = -Mathf.Sin(p * Mathf.PI) * 0.25f;
                break;
            }
            case Move.Vaulting:
            {
                float p = Mathf.Clamp01((Time.time - moveStart) / moveDur);
                roll = Mathf.Sin(p * Mathf.PI) * 6f;
                eye = -Mathf.Sin(p * Mathf.PI) * 0.3f;
                break;
            }
            case Move.WallRunning:
                roll = 15f * wallSide;
                break;
            case Move.Sliding:
                roll = 4f;
                eye = -0.25f;
                break;
            case Move.Rolling:
            {
                float p = Mathf.Clamp01((Time.time - rollStart) / rollTime);
                pitch = 360f * Mathf.SmoothStep(0f, 1f, p); // forward somersault
                eye = -Mathf.Sin(p * Mathf.PI) * 0.6f;
                break;
            }
        }

        landDip = Mathf.MoveTowards(landDip, 0f, dt * 3f);
        eye -= Mathf.Sin(landDip * Mathf.PI * 0.5f) * 0.35f;

        float k = 1f - Mathf.Exp(-12f * dt);
        CameraRoll = Mathf.Lerp(CameraRoll, roll, k);
        EyeOffset = Mathf.Lerp(EyeOffset, eye, k);
        CameraPitch = State == Move.Rolling || State == Move.Climbing ? pitch : Mathf.Lerp(CameraPitch, pitch, k);
    }

    void ShowPopup(string text)
    {
        popup = text;
        popupUntil = Time.unscaledTime + 0.8f;
    }

    void OnGUI()
    {
        float remain = popupUntil - Time.unscaledTime;
        if (remain <= 0f) return;
        if (popupStyle == null)
            popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.color = new Color(0.6f, 1f, 0.6f, Mathf.Clamp01(remain * 2f));
        GUI.Label(new Rect(Screen.width * 0.5f - 200f, Screen.height * 0.5f - 40f, 400f, 40f), popup, popupStyle);
        GUI.color = Color.white;
    }

    void OnDisable()
    {
        if (cc) cc.enabled = true;
        State = Move.None;
    }
}
