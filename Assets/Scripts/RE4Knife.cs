using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// RE4 Remake–style knife + melee. Put on the player camera next to the RE4Gun(s).
/// - Equip it like a gun (key 4 / mouse wheel, via RE4WeaponSwitcher).
/// - LMB while equipped: slash. Chain up to 3 (right slash, left slash, stab).
/// - Hold V: guard (works with any weapon equipped, like RE4R). Getting hit while guarding = parry (costs durability).
///   Pressing guard within <see cref="perfectWindow"/> of the hit = PERFECT parry:
///   brief slow-mo, cheap on durability, enemy is left wide open.
/// - F: melee kick on an open enemy (after a headshot or perfect parry). Knocks down everyone in front.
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

    [Header("Melee Kick")]
    public int kickDamage = 4;
    public float kickRange = 2.6f;
    public float kickTime = 0.7f;

    public float Durability { get; private set; }
    public bool IsGuarding { get; private set; }
    public bool IsBroken => Durability <= 0f;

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

    // Camera-space poses
    static readonly Vector3 HiddenPos = new Vector3(-0.25f, -0.6f, 0.3f);
    static readonly Quaternion HiddenRot = Quaternion.Euler(60f, 0f, 0f);
    static readonly Vector3 GuardPos = new Vector3(-0.06f, -0.1f, 0.33f);
    static readonly Quaternion GuardRot = Quaternion.Euler(-10f, 75f, 0f);
    static readonly Vector3 ReadyPos = new Vector3(0.2f, -0.2f, 0.36f);
    static readonly Quaternion ReadyRot = Quaternion.Euler(-15f, -12f, -20f);

    struct SlashPose { public Vector3 p0, p1; public Quaternion r0, r1; }
    static readonly SlashPose[] Slashes =
    {
        new SlashPose { p0 = new Vector3(0.28f, 0.08f, 0.38f), r0 = Quaternion.Euler(-10f, -40f, -60f),
                        p1 = new Vector3(-0.3f, -0.15f, 0.45f), r1 = Quaternion.Euler(10f, 40f, -60f) },
        new SlashPose { p0 = new Vector3(-0.28f, 0.05f, 0.38f), r0 = Quaternion.Euler(-10f, 40f, 60f),
                        p1 = new Vector3(0.3f, -0.12f, 0.45f), r1 = Quaternion.Euler(10f, -40f, 60f) },
        new SlashPose { p0 = new Vector3(0f, -0.15f, 0.2f), r0 = Quaternion.Euler(0f, 0f, 90f),
                        p1 = new Vector3(0.02f, -0.05f, 0.6f), r1 = Quaternion.Euler(0f, 0f, 90f) },
    };

    static readonly Vector3 LegPos = new Vector3(0.1f, -0.7f, 0f);
    static readonly Quaternion LegDown = Quaternion.Euler(85f, 0f, 0f);
    static readonly Quaternion LegUp = Quaternion.Euler(-25f, -10f, 0f);

    const int IgnoreRaycastMask = ~(1 << 2);

    RE4Player player;
    Transform knife, leg;
    float guardStart = -10f, guardBlend, equipBlend;
    float slashStart = -10f;
    int comboStep;
    bool slashing, slashHitDone, queuedSlash;
    float kickStart = -10f;
    bool kicking, kickHitDone;
    float brokenSince, parryFx;
    string popup;
    float popupUntil;
    Color popupColor;
    RE4Target meleeTarget;
    AudioSource audioSrc;
    Sfx.Bank swishSfx, clangSfx, tingSfx, kickSfx, fleshSfx;
    GUIStyle popupStyle, promptStyle, bigStyle, smallStyle;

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
        kickSfx = Sfx.Kick();
        fleshSfx = Sfx.Flesh();
    }

    void BuildModels()
    {
        var off = UnityEngine.Rendering.ShadowCastingMode.Off;

        knife = new GameObject("KnifeModel").transform;
        knife.SetParent(transform, false);
        var handle = Prims.Lit(new Color(0.08f, 0.08f, 0.08f));
        var steel = Prims.Lit(new Color(0.75f, 0.77f, 0.8f));
        foreach (var go in new[]
        {
            Prims.Make(PrimitiveType.Cube, knife, new Vector3(0f, 0f, 0f), new Vector3(0.025f, 0.03f, 0.11f), handle, false),
            Prims.Make(PrimitiveType.Cube, knife, new Vector3(0f, 0f, 0.06f), new Vector3(0.05f, 0.012f, 0.012f), handle, false),
            Prims.Make(PrimitiveType.Cube, knife, new Vector3(0f, 0.004f, 0.15f), new Vector3(0.005f, 0.03f, 0.17f), steel, false),
            Prims.Make(PrimitiveType.Cube, knife, new Vector3(0f, 0.008f, 0.24f), new Vector3(0.005f, 0.018f, 0.03f), steel, false,
                       Quaternion.Euler(-30f, 0f, 0f)),
        })
            go.GetComponent<Renderer>().shadowCastingMode = off;
        knife.gameObject.SetActive(false);

        leg = new GameObject("KickLeg").transform;
        leg.SetParent(transform, false);
        leg.localPosition = LegPos;
        leg.localRotation = LegDown;
        var pants = Prims.Lit(new Color(0.18f, 0.2f, 0.26f));
        var boot = Prims.Lit(new Color(0.12f, 0.09f, 0.06f));
        foreach (var go in new[]
        {
            Prims.Make(PrimitiveType.Cube, leg, new Vector3(0f, 0f, 0.35f), new Vector3(0.16f, 0.16f, 0.7f), pants, false),
            Prims.Make(PrimitiveType.Cube, leg, new Vector3(0f, 0.03f, 0.76f), new Vector3(0.14f, 0.2f, 0.14f), boot, false),
        })
            go.GetComponent<Renderer>().shadowCastingMode = off;
        leg.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        float now = Time.time, dt = Time.deltaTime;
        bool input = player.InputLocked;

        if (IsBroken && now - brokenSince > brokenRepairTime) Durability = maxDurability;

        // ---- Melee kick ----
        if (!kicking) meleeTarget = FindMeleeTarget();
        // (F while sprinting is the parkour drop kick instead)
        bool dropKick = player.Parkour && (player.Parkour.State == RE4Parkour.Move.DropKicking
                                           || GameInput.Sprint && GameInput.Move.y > 0.1f);
        if (input && !kicking && meleeTarget && GameInput.MeleePressed && !dropKick)
        {
            kicking = true;
            kickHitDone = false;
            kickStart = now;
            slashing = queuedSlash = false;
        }
        if (kicking)
        {
            float p = (now - kickStart) / kickTime;
            if (!kickHitDone && p >= 0.3f) DoKickHit();
            if (p >= 1f) kicking = false;
        }

        // ---- Guard ----
        bool parkourBusy = player.Parkour && player.Parkour.BlocksAim;
        bool wantGuard = input && GameInput.Guard && !player.BuildMode && !IsBroken && !kicking && !slashing && !player.IsQuickTurning && !parkourBusy;
        if (wantGuard && !IsGuarding) guardStart = now;
        IsGuarding = wantGuard;

        // ---- Slash ----
        bool slashPressed = input && Equipped && GameInput.FirePressed && !player.IsAiming
                            && !player.JustLockedCursor && !kicking && !IsGuarding && !IsBroken && !parkourBusy;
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
            if (!slashHitDone && p >= 0.4f) DoSlashHit();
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
        player.AimBlocked = IsGuarding || slashing || kicking;
        player.ActionLocked = kicking;
        player.MoveMultiplier = IsGuarding ? guardMoveMultiplier : (slashing ? 0.6f : 1f);
        player.NoAimWeapon = Equipped && !AnyGunEquipped();

        UpdateKnifeModel(now, dt);
        UpdateLegModel(now);
    }

    void StartSlash(float now)
    {
        slashing = true;
        slashHitDone = false;
        slashStart = now;
        audioSrc.PlayOneShot(swishSfx.Next());
    }

    void UpdateKnifeModel(float now, float dt)
    {
        guardBlend = Mathf.MoveTowards(guardBlend, IsGuarding ? 1f : 0f, dt / 0.08f);
        equipBlend = Mathf.MoveTowards(equipBlend, Equipped && !kicking ? 1f : 0f, dt / 0.2f);
        float e = Mathf.SmoothStep(0f, 1f, equipBlend);
        Vector3 restPos = Vector3.Lerp(HiddenPos, ReadyPos, e);
        Quaternion restRot = Quaternion.Slerp(HiddenRot, ReadyRot, e);
        Vector3 pos;
        Quaternion rot;

        if (slashing)
        {
            var s = Slashes[comboStep];
            float p = Mathf.Clamp01((now - slashStart) / slashTime);
            if (p < 0.25f)
            {
                float k = Mathf.SmoothStep(0f, 1f, p / 0.25f);
                pos = Vector3.Lerp(restPos, s.p0, k);
                rot = Quaternion.Slerp(restRot, s.r0, k);
            }
            else if (p < 0.55f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (p - 0.25f) / 0.3f);
                pos = Vector3.Lerp(s.p0, s.p1, k);
                rot = Quaternion.Slerp(s.r0, s.r1, k);
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (p - 0.55f) / 0.45f);
                pos = Vector3.Lerp(s.p1, restPos, k);
                rot = Quaternion.Slerp(s.r1, restRot, k);
            }
        }
        else
        {
            float k = Mathf.SmoothStep(0f, 1f, guardBlend);
            pos = Vector3.Lerp(restPos, GuardPos, k);
            rot = Quaternion.Slerp(restRot, GuardRot, k);
        }

        // Parry impact shake
        parryFx = Mathf.MoveTowards(parryFx, 0f, Time.unscaledDeltaTime * 4f);
        if (parryFx > 0f)
        {
            pos += Random.insideUnitSphere * (0.012f * parryFx) + new Vector3(0f, 0.04f, -0.04f) * parryFx;
            rot *= Quaternion.Euler(-25f * parryFx, 0f, 0f);
        }

        Viewmodel.Apply(knife, pos, rot, player.Cam);
        knife.gameObject.SetActive(slashing || equipBlend > 0.01f || guardBlend > 0.01f || parryFx > 0.01f);
    }

    void UpdateLegModel(float now)
    {
        bool dropKick = player.Parkour && player.Parkour.State == RE4Parkour.Move.DropKicking;
        leg.gameObject.SetActive(kicking || dropKick);
        if (dropKick) { leg.localRotation = LegUp; return; }
        if (!kicking) return;
        float p = Mathf.Clamp01((now - kickStart) / kickTime);
        float k = p < 0.3f ? Mathf.SmoothStep(0f, 1f, p / 0.3f)
                : p < 0.45f ? 1f
                : 1f - Mathf.SmoothStep(0f, 1f, (p - 0.45f) / 0.55f);
        leg.localRotation = Quaternion.Slerp(LegDown, LegUp, k);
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
        }
    }

    readonly HashSet<RE4Target> slashDone = new HashSet<RE4Target>();
    readonly List<RE4Target> kickTargets = new List<RE4Target>();

    RE4Target FindMeleeTarget()
    {
        RE4Target best = null;
        float bestD = kickRange;
        foreach (var t in RE4Target.All)
        {
            if (!t.CanBeMeleed) continue;
            Vector3 to = t.transform.position - player.transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d > bestD || Vector3.Angle(player.transform.forward, to) > 70f) continue;
            best = t;
            bestD = d;
        }
        return best;
    }

    void DoKickHit()
    {
        kickHitDone = true;
        Vector3 fwd = player.transform.forward;
        kickTargets.Clear();
        kickTargets.AddRange(RE4Target.All); // copy: a kill can change All while we iterate
        foreach (var t in kickTargets)
        {
            if (!t.IsAlive) continue;
            Vector3 to = t.transform.position - player.transform.position;
            to.y = 0f;
            if (to.magnitude > kickRange + 0.4f || Vector3.Angle(fwd, to) > 80f) continue;
            t.Knockdown(to.normalized, t == meleeTarget ? kickDamage : 1);
        }
        player.AddRecoil(-3f, 0f, 0f);
        audioSrc.PlayOneShot(kickSfx.Next());
    }

    /// <summary>Called by RE4Player when an enemy swing lands. Returns true if parried.</summary>
    public bool TryParry(RE4Target attacker)
    {
        if (!IsGuarding || IsBroken || !attacker) return false;

        Vector3 to = attacker.transform.position - player.transform.position;
        to.y = 0f;
        if (Vector3.Angle(player.transform.forward, to) > parryAngle) return false;

        bool perfect = Time.time - guardStart <= perfectWindow;
        attacker.OnParried(perfect, to.normalized);
        Durability = Mathf.Max(0f, Durability - (perfect ? perfectParryCost : parryCost));
        parryFx = 1f;
        audioSrc.PlayOneShot(perfect ? tingSfx.Next() : clangSfx.Next());

        if (perfect)
        {
            Popup("PERFECT PARRY", new Color(1f, 0.85f, 0.3f));
            player.AddRecoil(1f, 0f, 0f);
            StopAllCoroutines();
            StartCoroutine(SlowMo());
        }
        else
        {
            Popup("PARRY", Color.white);
            player.AddRecoil(3f, Random.Range(-2f, 2f), 0f);
            player.Push(-to.normalized * 3f);
        }
        CheckBroken();
        return true;
    }

    void CheckBroken()
    {
        if (!IsBroken) return;
        brokenSince = Time.time;
        IsGuarding = false;
        Popup("KNIFE BROKEN", new Color(1f, 0.3f, 0.3f));
    }

    IEnumerator SlowMo()
    {
        Time.timeScale = 0.25f;
        yield return new WaitForSecondsRealtime(0.3f);
        Time.timeScale = 1f;
    }

    void OnDisable()
    {
        Time.timeScale = 1f;
        if (player)
        {
            player.AimBlocked = player.ActionLocked = player.NoAimWeapon = false;
            player.MoveMultiplier = 1f;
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
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight, richText = true };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        }

        // Weapon HUD + controls help (the guns draw these when one of them is equipped)
        if (Equipped && !AnyGunEquipped())
        {
            GUI.color = IsBroken ? new Color(1f, 0.3f, 0.3f) : Color.white;
            GUI.Label(new Rect(Screen.width - 320, Screen.height - 90, 290, 70), $"{Mathf.CeilToInt(Durability)}<size=24>%</size>", bigStyle);
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.Label(new Rect(Screen.width - 320, Screen.height - 120, 290, 30), "<size=18>Combat Knife</size>", bigStyle);
            GUI.color = Color.white;
            if (!RE4PauseMenu.IsPaused)
                GUI.Label(new Rect(16, 12, 1000, 120), player.InputLocked ? RE4Gun.HelpText() : "Click to capture mouse", smallStyle);
        }

        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;

        if (meleeTarget && !kicking && !player.BuildMode)
        {
            GUI.color = new Color(1f, 0.9f, 0.3f);
            GUI.Label(new Rect(cx - 150f, cy + 60f, 300f, 40f), $"[{KeyBindings.Label(GameAction.Melee)}]  KICK", promptStyle);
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
        float frac = Durability / maxDurability;
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(20f, Screen.height - 70f, 200f, 8f), Texture2D.whiteTexture);
        GUI.color = IsBroken ? new Color(1f, 0.3f, 0.3f) : new Color(0.75f, 0.8f, 0.9f);
        GUI.DrawTexture(new Rect(20f, Screen.height - 70f, 200f * frac, 8f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(226f, Screen.height - 76f, 220f, 20f),
            IsBroken ? $"KNIFE BROKEN ({Mathf.CeilToInt(brokenRepairTime - (Time.time - brokenSince))}s)" : "KNIFE");
    }
}
