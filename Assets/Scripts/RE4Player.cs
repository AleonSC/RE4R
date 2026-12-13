using UnityEngine;

/// <summary>
/// First-person controller tuned to feel like RE4 Remake:
/// deliberate walk speed, sprint, heavy slow-down while aiming,
/// lower look sensitivity while aiming, FOV zoom, and a 180° quick turn (S + Shift).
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

    [Header("Quick Turn (S + Shift)")]
    public float quickTurnTime = 0.3f;

    public Camera Cam { get; private set; }
    public Transform CamPivot { get; private set; }
    public bool IsAiming { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsQuickTurning => qtLeft > 0f;
    /// <summary>Horizontal speed relative to walk speed (0 = still, 1 = walking).</summary>
    public float MoveFactor { get; private set; }
    /// <summary>Current look rotation speed in degrees/second.</summary>
    public float LookSpeed { get; private set; }
    public Vector2 LookDelta { get; private set; }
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
    public RE4Knife Knife { get; private set; }

    CharacterController cc;
    float yaw, pitch, vy;
    Vector3 planarVel;
    float bobT;
    Vector3 camBase;
    float kickPitch, kickYaw;
    float qtLeft, qtRate;
    Vector3 spawnPos;
    float deathMsgUntil;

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
        camBase = Cam.transform.localPosition;
        Cam.fieldOfView = hipFov;
    }

    void Start()
    {
        Knife = GetComponentInChildren<RE4Knife>();
        LockCursor(true);
    }

    static void LockCursor(bool locked)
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
        if (GameInput.EscapePressed) LockCursor(false);
        else if (!InputLocked && GameInput.FirePressed) { LockCursor(true); JustLockedCursor = true; }
        DamageFlash = Mathf.MoveTowards(DamageFlash, 0f, dt * 2f);

        Vector2 move = InputLocked && !ActionLocked ? GameInput.Move : Vector2.zero;
        Vector2 look = InputLocked ? GameInput.Look : Vector2.zero;

        // Quick turn: hold back + tap sprint (not while aiming)
        if (qtLeft <= 0f && InputLocked && !AimBlocked && !GameInput.Aim && GameInput.SprintPressed && move.y < -0.5f)
        {
            qtLeft = quickTurnTime;
            qtRate = 180f / quickTurnTime;
        }

        IsAiming = InputLocked && GameInput.Aim && qtLeft <= 0f && !AimBlocked && !ActionLocked;
        IsSprinting = !IsAiming && !AimBlocked && qtLeft <= 0f && GameInput.Sprint && move.y > 0.1f;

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
        Vector2 lookDeg = look * sens;
        yaw += lookDeg.x;
        pitch = Mathf.Clamp(pitch - lookDeg.y, -maxPitch, maxPitch);
        LookDelta = lookDeg;
        LookSpeed = lookDeg.magnitude / Mathf.Max(dt, 1e-4f);

        float recover = 1f - Mathf.Exp(-9f * dt);
        kickPitch = Mathf.Lerp(kickPitch, 0f, recover);
        kickYaw = Mathf.Lerp(kickYaw, 0f, recover);

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        CamPivot.localRotation = Quaternion.Euler(pitch - kickPitch, kickYaw, 0f);

        // ---- Move ----
        float speed = IsAiming ? aimMoveSpeed : (IsSprinting ? runSpeed : walkSpeed);
        if (!IsAiming && !IsSprinting && (move.y < -0.1f || Mathf.Abs(move.y) < 0.1f && move.x != 0f))
            speed *= backpedalMultiplier;
        speed *= MoveMultiplier;

        Vector3 wish = (transform.right * move.x + transform.forward * move.y) * speed;
        planarVel = Vector3.Lerp(planarVel, wish, 1f - Mathf.Exp(-acceleration * dt));

        if (cc.isGrounded && vy < 0f) vy = -2f;
        vy += gravity * dt;
        cc.Move((planarVel + Vector3.up * vy) * dt);

        float hs = new Vector3(planarVel.x, 0f, planarVel.z).magnitude;
        MoveFactor = hs / walkSpeed;

        // ---- Head bob + FOV ----
        if (hs > 0.1f) bobT += dt * (IsSprinting ? 11f : 8f) * Mathf.Clamp01(hs / walkSpeed);
        float amp = bobAmount * Mathf.Clamp01(hs / runSpeed) * (IsAiming ? 0.25f : 1f);
        Vector3 bob = new Vector3(Mathf.Cos(bobT) * amp * 0.6f, Mathf.Abs(Mathf.Sin(bobT)) * amp, 0f);
        Cam.transform.localPosition = Vector3.Lerp(Cam.transform.localPosition, camBase + bob, 1f - Mathf.Exp(-15f * dt));

        float targetFov = IsAiming ? aimFov : (IsSprinting ? sprintFov : hipFov);
        Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSharpness * dt));
    }

    public void Push(Vector3 velocity) => planarVel += velocity;

    /// <summary>Called by enemies when their swing connects. The knife gets a chance to parry first.</summary>
    public void ReceiveAttack(RE4Target attacker, int damage)
    {
        if (Knife && Knife.TryParry(attacker)) return;

        Health -= damage;
        DamageFlash = 1f;
        AddRecoil(6f, Random.Range(-4f, 4f), 0f);
        Vector3 away = transform.position - attacker.transform.position;
        away.y = 0f;
        Push(away.normalized * 4f);

        if (Health <= 0)
        {
            Health = maxHealth;
            cc.enabled = false;
            transform.position = spawnPos;
            cc.enabled = true;
            planarVel = Vector3.zero;
            deathMsgUntil = Time.time + 2.5f;
        }
    }

    void OnGUI()
    {
        if (DamageFlash > 0f)
        {
            GUI.color = new Color(0.7f, 0f, 0f, DamageFlash * 0.45f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        float frac = Mathf.Clamp01(Health / (float)maxHealth);
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(20f, Screen.height - 50f, 200f, 14f), Texture2D.whiteTexture);
        GUI.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.3f, 0.85f, 0.35f), frac);
        GUI.DrawTexture(new Rect(20f, Screen.height - 50f, 200f * frac, 14f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(226f, Screen.height - 54f, 120f, 20f), $"HP {Health}");

        if (Time.time < deathMsgUntil)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            GUI.color = new Color(0.8f, 0.1f, 0.1f);
            GUI.Label(new Rect(0f, Screen.height * 0.35f, Screen.width, 60f), "YOU DIED", style);
            GUI.color = Color.white;
        }
    }
}
