using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// RE4 Remake–style handgun:
/// - Must aim (RMB) to fire. Gun is held at low-ready otherwise.
/// - Laser sight + wobbling laser dot.
/// - Reticle circle starts wide when you raise the gun and "focuses" (shrinks) while you hold still.
///   Moving / turning widens it, each shot blooms it. Shots land randomly inside the circle.
/// - Camera recoil, semi-auto, 10-round mag, timed reload.
/// Put this on the player camera (RE4Player builds the camera).
/// </summary>
public class RE4Pistol : MonoBehaviour
{
    [Header("Ammo")]
    public int magazineSize = 10;
    public int reserveAmmo = 60;
    public float reloadTime = 1.6f;

    [Header("Fire")]
    public float fireInterval = 0.22f;
    public float range = 150f;
    public int bodyDamage = 1;
    public int headDamage = 3;
    public float impactForce = 6f;
    public float raiseTime = 0.15f;

    [Header("Reticle / Spread (degrees)")]
    public float maxSpread = 4.5f;
    public float minSpread = 0.2f;
    [Tooltip("How fast the reticle focuses while holding still.")]
    public float focusRate = 2.2f;
    public float moveSpreadPenalty = 2.0f;
    [Tooltip("Degrees of spread per 100 deg/s of turning.")]
    public float turnSpreadPenalty = 1.2f;
    public float shotBloom = 2.6f;
    [Tooltip("How far the laser dot drifts, as a fraction of current spread.")]
    public float wobbleAmount = 0.35f;

    [Header("Recoil (degrees)")]
    public float recoilKick = 2.5f;
    public float recoilPermanent = 0.5f;
    public float recoilYaw = 0.6f;

    public int Ammo { get; private set; }
    public bool IsReloading { get; private set; }
    public float Spread => spread;

    // Viewmodel poses (camera space)
    static readonly Vector3 LowPos = new Vector3(0.20f, -0.34f, 0.40f);
    static readonly Quaternion LowRot = Quaternion.Euler(40f, -15f, 6f);
    static readonly Vector3 AimPos = new Vector3(0.10f, -0.13f, 0.36f);

    const int IgnoreRaycastMask = ~(1 << 2);

    RE4Player player;
    Transform model, muzzle, laserOrigin, laserDot;
    LineRenderer laser;
    Light flashLight;
    GameObject flashMesh;
    float flashTimer;
    AudioSource audioSrc;
    AudioClip shotClip, clickClip, reloadClip;

    float spread, aimBlend, nextFire, reloadStart, kick, smoothedTurn;
    Vector3 aimPoint, aimDir, swayPos;
    bool aimHit;
    readonly Queue<GameObject> decals = new Queue<GameObject>();

    static Texture2D ringTex, dotTex;
    GUIStyle bigStyle, smallStyle;

    void Awake()
    {
        player = GetComponentInParent<RE4Player>();
        if (!player) { Debug.LogError("RE4Pistol needs to be under an RE4Player."); enabled = false; return; }
        Ammo = magazineSize;
        spread = maxSpread;
        BuildModel();
        BuildEffects();
        BuildAudio();
    }

    // ------------------------------------------------------------------ build

    void BuildModel()
    {
        model = new GameObject("PistolModel").transform;
        model.SetParent(transform, false);
        model.localPosition = LowPos;
        model.localRotation = LowRot;

        var metal = Prims.Lit(new Color(0.13f, 0.13f, 0.14f));
        var frame = Prims.Lit(new Color(0.07f, 0.07f, 0.07f));
        var unit = Prims.Lit(new Color(0.25f, 0.05f, 0.05f));

        var parts = new List<GameObject>
        {
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.02f, 0.05f), new Vector3(0.032f, 0.036f, 0.2f), metal, false),
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.008f, 0.035f), new Vector3(0.03f, 0.026f, 0.17f), frame, false),
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.07f, -0.035f), new Vector3(0.03f, 0.11f, 0.045f), frame, false, Quaternion.Euler(-14f, 0f, 0f)),
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.032f, 0.02f), new Vector3(0.008f, 0.03f, 0.05f), frame, false), // trigger guard
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.033f, 0.11f), new Vector3(0.026f, 0.022f, 0.05f), unit, false), // laser unit
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.042f, 0.14f), new Vector3(0.005f, 0.008f, 0.005f), frame, false), // front sight
        };
        foreach (var p in parts)
        {
            var r = p.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(model, false);
        muzzle.localPosition = new Vector3(0f, 0.02f, 0.16f);

        laserOrigin = new GameObject("LaserOrigin").transform;
        laserOrigin.SetParent(model, false);
        laserOrigin.localPosition = new Vector3(0f, -0.033f, 0.136f);
    }

    void BuildEffects()
    {
        var laserMat = Prims.Unlit(new Color(1f, 0.1f, 0.05f, 0.35f));
        laser = new GameObject("Laser").AddComponent<LineRenderer>();
        laser.sharedMaterial = laserMat;
        laser.positionCount = 2;
        laser.useWorldSpace = true;
        laser.startWidth = 0.003f;
        laser.endWidth = 0.006f;
        laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laser.enabled = false;

        laserDot = Prims.Make(PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * 0.03f,
                              Prims.Unlit(new Color(1f, 0.15f, 0.1f)), false).transform;
        laserDot.name = "LaserDot";
        laserDot.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laserDot.gameObject.SetActive(false);

        flashLight = new GameObject("MuzzleLight").AddComponent<Light>();
        flashLight.transform.SetParent(muzzle, false);
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.75f, 0.4f);
        flashLight.range = 8f;
        flashLight.intensity = 4f;
        flashLight.enabled = false;

        flashMesh = Prims.Make(PrimitiveType.Sphere, muzzle, new Vector3(0f, 0f, 0.03f), new Vector3(0.05f, 0.05f, 0.09f),
                               Prims.Unlit(new Color(1f, 0.85f, 0.4f)), false);
        flashMesh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flashMesh.SetActive(false);
    }

    void BuildAudio()
    {
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;

        const int sr = 44100;
        shotClip = Synth("Shot", 0.4f, sr, (t, lp) =>
        {
            float env = Mathf.Exp(-t * 16f);
            float boom = Mathf.Sin(2f * Mathf.PI * 85f * t) * Mathf.Exp(-t * 22f);
            return (lp * 0.9f + boom * 0.7f) * env;
        }, 0.4f);
        clickClip = Synth("Click", 0.04f, sr, (t, lp) => (Random.value * 2f - 1f) * Mathf.Exp(-t * 200f) * 0.5f, 1f);
        reloadClip = Synth("Reload", 0.08f, sr, (t, lp) => lp * Mathf.Exp(-t * 60f) * 0.6f, 0.6f);
    }

    /// <summary>Generate a mono clip. fn(time, lowpassedNoise) -> sample.</summary>
    static AudioClip Synth(string name, float length, int sr, System.Func<float, float, float> fn, float lpCoef)
    {
        int n = Mathf.CeilToInt(length * sr);
        var data = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            lp += ((Random.value * 2f - 1f) - lp) * lpCoef;
            data[i] = Mathf.Clamp(fn(i / (float)sr, lp), -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        float dt = Time.deltaTime;
        Transform cam = player.Cam.transform;

        bool wantsAim = player.IsAiming && !IsReloading;
        aimBlend = Mathf.MoveTowards(aimBlend, wantsAim ? 1f : 0f, dt / raiseTime);
        bool aimed = wantsAim && aimBlend > 0.95f;

        // ---- Reticle focus ----
        smoothedTurn = Mathf.Lerp(smoothedTurn, player.LookSpeed, 1f - Mathf.Exp(-10f * dt));
        if (!aimed)
        {
            spread = maxSpread;
        }
        else
        {
            float target = minSpread
                           + Mathf.Clamp01(player.MoveFactor) * moveSpreadPenalty
                           + smoothedTurn * 0.01f * turnSpreadPenalty;
            target = Mathf.Min(target, maxSpread);
            float rate = spread > target ? focusRate : 12f;
            spread = Mathf.Lerp(spread, target, 1f - Mathf.Exp(-rate * dt));
        }

        // ---- Aim direction with laser wobble ----
        float t = Time.time * 1.1f;
        Vector2 wob = new Vector2(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(4.7f, t) - 0.5f)
                      * (2f * spread * wobbleAmount);
        aimDir = Quaternion.AngleAxis(wob.x, cam.up) * Quaternion.AngleAxis(-wob.y, cam.right) * cam.forward;

        if (Physics.Raycast(cam.position, aimDir, out RaycastHit hit, range, IgnoreRaycastMask, QueryTriggerInteraction.Ignore))
        {
            aimPoint = hit.point;
            aimHit = true;
            laserDot.position = hit.point + hit.normal * 0.005f;
            laserDot.localScale = Vector3.one * (0.015f + hit.distance * 0.0015f);
        }
        else
        {
            aimPoint = cam.position + aimDir * range;
            aimHit = false;
        }

        // ---- Fire / reload input ----
        if (player.InputLocked)
        {
            if (GameInput.FirePressed && aimed && Time.time >= nextFire)
            {
                if (Ammo > 0) Fire(cam);
                else
                {
                    audioSrc.PlayOneShot(clickClip);
                    nextFire = Time.time + fireInterval;
                    if (reserveAmmo > 0) StartReload();
                }
            }
            if (GameInput.ReloadPressed) StartReload();
        }

        if (IsReloading && Time.time >= reloadStart + reloadTime)
        {
            int take = Mathf.Min(magazineSize - Ammo, reserveAmmo);
            Ammo += take;
            reserveAmmo -= take;
            IsReloading = false;
            audioSrc.PlayOneShot(reloadClip);
        }

        UpdateViewmodel(dt, cam);

        // ---- Laser ----
        bool showLaser = aimBlend > 0.9f && !IsReloading;
        laser.enabled = showLaser;
        laserDot.gameObject.SetActive(showLaser && aimHit);
        if (showLaser)
        {
            laser.SetPosition(0, laserOrigin.position);
            laser.SetPosition(1, aimPoint);
        }

        // ---- Muzzle flash ----
        if (flashTimer > 0f)
        {
            flashTimer -= dt;
            if (flashTimer <= 0f) { flashLight.enabled = false; flashMesh.SetActive(false); }
        }
    }

    void UpdateViewmodel(float dt, Transform cam)
    {
        float b = Mathf.SmoothStep(0f, 1f, aimBlend);

        // When aimed, the gun points at the laser hit point.
        Vector3 aimWorldPos = cam.TransformPoint(AimPos);
        Quaternion aimRot = Quaternion.Inverse(cam.rotation) * Quaternion.LookRotation(aimPoint - aimWorldPos, cam.up);

        Vector3 pos = Vector3.Lerp(LowPos, AimPos, b);
        Quaternion rot = Quaternion.Slerp(LowRot, aimRot, b);

        // Sway against look direction
        Vector2 ld = player.LookDelta;
        Vector3 swayTarget = new Vector3(-ld.x, -ld.y, 0f) * (0.0025f * (1f - 0.7f * b));
        swayTarget = Vector3.ClampMagnitude(swayTarget, 0.04f);
        swayPos = Vector3.Lerp(swayPos, swayTarget, 1f - Mathf.Exp(-10f * dt));
        pos += swayPos;

        // Reload: dip and tilt
        if (IsReloading)
        {
            float p = Mathf.Clamp01((Time.time - reloadStart) / reloadTime);
            float dip = Mathf.Sin(p * Mathf.PI);
            pos += new Vector3(-0.03f, -0.1f, 0f) * dip;
            rot *= Quaternion.Euler(-20f * dip, 15f * dip, 40f * dip);
        }

        // Shot kick
        kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-14f * dt));
        pos += new Vector3(0f, 0.012f, -0.05f) * kick;
        rot *= Quaternion.Euler(-14f * kick, 0f, 0f);

        model.localPosition = pos;
        model.localRotation = rot;
    }

    void StartReload()
    {
        if (IsReloading || Ammo >= magazineSize || reserveAmmo <= 0) return;
        IsReloading = true;
        reloadStart = Time.time;
        audioSrc.PlayOneShot(reloadClip);
    }

    void Fire(Transform cam)
    {
        Ammo--;
        nextFire = Time.time + fireInterval;

        // Random point inside the reticle circle (centered on the laser dot).
        Vector2 r = Random.insideUnitCircle * spread;
        Vector3 dir = Quaternion.AngleAxis(r.x, cam.up) * Quaternion.AngleAxis(r.y, cam.right) * aimDir;

        if (Physics.Raycast(cam.position, dir, out RaycastHit hit, range, IgnoreRaycastMask, QueryTriggerInteraction.Ignore))
        {
            var box = hit.collider.GetComponent<TargetHitbox>();
            if (box && box.owner is IShootable target) target.TakeHit(box.isHead ? headDamage : bodyDamage, box, dir, hit.point);
            else SpawnDecal(hit);

            if (hit.rigidbody && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForceAtPosition(dir * impactForce, hit.point, ForceMode.Impulse);

            SpawnSpark(hit.point, box ? new Color(0.6f, 0.05f, 0.05f) : new Color(1f, 0.85f, 0.5f));
        }

        spread = Mathf.Min(spread + shotBloom, maxSpread);
        player.AddRecoil(recoilKick, Random.Range(-recoilYaw, recoilYaw), recoilPermanent);
        kick = 1f;

        flashTimer = 0.05f;
        flashLight.enabled = true;
        flashMesh.SetActive(true);
        flashMesh.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        audioSrc.pitch = Random.Range(0.95f, 1.05f);
        audioSrc.PlayOneShot(shotClip);
    }

    void SpawnDecal(RaycastHit hit)
    {
        var d = Prims.Make(PrimitiveType.Cube, null, hit.point + hit.normal * 0.003f, new Vector3(0.05f, 0.05f, 0.004f),
                           Prims.Unlit(new Color(0.05f, 0.05f, 0.05f, 0.9f)), false,
                           Quaternion.LookRotation(hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        d.name = "BulletHole";
        d.transform.SetParent(hit.collider.transform, true);
        decals.Enqueue(d);
        while (decals.Count > 40)
        {
            var old = decals.Dequeue();
            if (old) Destroy(old);
        }
    }

    static void SpawnSpark(Vector3 pos, Color c)
    {
        var s = Prims.Make(PrimitiveType.Sphere, null, pos, Vector3.one * 0.08f, Prims.Unlit(c), false);
        Destroy(s, 0.06f);
    }

    // ------------------------------------------------------------------ HUD

    static Texture2D MakeRing(int size, float thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float c = (size - 1) * 0.5f, r = c - thickness;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) - r);
                float a = Mathf.Clamp01(thickness - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }

    void OnGUI()
    {
        if (!ringTex) ringTex = MakeRing(256, 3f);
        if (!dotTex) dotTex = MakeRing(32, 16f);
        if (bigStyle == null)
        {
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        }

        Camera cam = player.Cam;

        // Reticle (only when aimed)
        if (aimBlend > 0.95f && !IsReloading)
        {
            Vector3 sp = cam.WorldToScreenPoint(aimPoint);
            if (sp.z > 0f)
            {
                float x = sp.x, y = Screen.height - sp.y;
                float px = Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f;
                px = Mathf.Max(px, 8f);

                bool focused = spread < minSpread + 0.15f;
                GUI.color = focused ? new Color(1f, 0.35f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.8f);
                GUI.DrawTexture(new Rect(x - px, y - px, px * 2f, px * 2f), ringTex);
                GUI.DrawTexture(new Rect(x - 2.5f, y - 2.5f, 5f, 5f), dotTex);
                GUI.color = Color.white;
            }
        }

        // Ammo
        string ammo = IsReloading ? "RELOADING" : $"{Ammo} <size=24>/ {reserveAmmo}</size>";
        bigStyle.richText = true;
        GUI.color = Ammo == 0 && !IsReloading ? new Color(1f, 0.3f, 0.3f) : Color.white;
        GUI.Label(new Rect(Screen.width - 320, Screen.height - 90, 290, 70), ammo, bigStyle);
        GUI.color = Color.white;

        GUI.Label(new Rect(16, 12, 520, 120),
            player.InputLocked
                ? "WASD move · Shift sprint · S+Shift quick turn\nRMB aim · LMB fire (while aiming) · R reload · Esc release mouse"
                : "Click to capture mouse", smallStyle);
    }

    void OnDestroy()
    {
        if (laser) Destroy(laser.gameObject);
        if (laserDot) Destroy(laserDot.gameObject);
    }
}
