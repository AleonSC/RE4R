using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// RE4 Remake–style firearm. One class, two presets:
///
/// Pistol – laser sight with wobbling dot, small reticle that "focuses" while you hold still,
///          semi-auto, 10-round mag, timed reload.
/// Shotgun – pump action, 9 pellets inside a wide reticle, damage falls off with range,
///           close blasts knock enemies down and interrupt attacks, mid-range blasts leave them open
///           to be stabbed, shell-by-shell reload (aim to interrupt).
///
/// Sniper – bolt action, scope with 2 zoom levels (mouse wheel), scope sway, can't move while scoped,
///          huge damage, bullet pierces up to 3 enemies in a line.
///
/// Rifle – scoped semi-auto: 10-round magazine, fires as fast as you pull, less damage per shot than the
///       sniper but still pierces 2; you can walk (slowly) while scoped, and the scope sways less.
///
/// TMP – full-auto machine pistol: hold fire, ~13 rounds/s, 30-round mag, low damage per bullet,
///       spread blooms fast while you hold the trigger (fire in bursts to keep it tight).
///
/// Magnum – six-shot revolver: slow, huge damage (a body shot nearly drops a walker, a headshot kills),
///       pierces 2 enemies and staggers whatever it hits, heavy recoil, whole-cylinder reload. Rare ammo.
///
/// Bolt thrower – fires one heavy, slightly dropping bolt (a real projectile, see <see cref="RE4Bolt"/>),
///       re-cocked after every shot. Bolts pierce 2 enemies and stagger them open; plain bolts stuck in walls
///       or corpses can be picked back up. Reload while loaded swaps to proximity mine bolts and back.
///       Almost silent: barely draws zombies.
///
/// Grenade – thrown, not fired: aiming shows the arc and where it lands; it bounces and goes off after a
///       2.5 s fuse (<see cref="RE4Grenade"/>). The next one is drawn from your belt automatically.
///
/// Flash grenade – thrown like the grenade; no damage, but stuns every zombie that sees the flash and
///       whites out your screen if you look at it.
///
/// Incendiary grenade – thrown like the grenade, bursts on impact into a pool of fire (<see cref="RE4Fire"/>)
///       that sets zombies alight. Don't stand in it.
///
/// Rocket launcher – one rocket, long reload, tiny reserve. The rocket (<see cref="RE4Rocket"/>) speeds up,
///       flies straight and explodes on contact: a huge blast that flattens a crowd and hurts you up close.
///
/// All: must aim (RMB) to fire, low-ready otherwise, camera recoil.
/// Put on the player camera. Use <see cref="Add"/> from code, or add in the Inspector and pick a Kind.
/// </summary>
public partial class RE4Gun : MonoBehaviour
{
    public enum Kind { Pistol, Shotgun, Sniper, TMP, BoltThrower, RocketLauncher, Grenade, FlashGrenade, IncendiaryGrenade, Magnum, Rifle }

    /// <summary>Thrown with an arc preview instead of fired (hand grenade, flash grenade).</summary>
    public bool IsThrowable => kind == Kind.Grenade || kind == Kind.FlashGrenade || kind == Kind.IncendiaryGrenade;

    public Kind kind = Kind.Pistol;
    [Tooltip("When added in the Inspector: overwrite the values below with the preset for Kind on Start.")]
    public bool usePresetValues = true;
    public string displayName = "SG-09 R";

    [Header("Ammo")]
    public int magazineSize = 10;
    public int reserveAmmo = 60;
    public bool reloadPerShell = false;
    [Tooltip("Whole reload (magazine) or time per shell (per-shell).")]
    public float reloadTime = 1.6f;

    [Header("Fire")]
    public float fireInterval = 0.22f;
    [Tooltip("Hold fire to keep shooting.")]
    public bool automatic = false;
    public int pellets = 1;
    public float range = 150f;
    public float bodyDamage = 1f;
    public float headDamage = 3f;
    [Tooltip("Pellet damage multiplier is 1 up to this distance...")]
    public float falloffStart = 150f;
    [Tooltip("...and drops to falloffMinMultiplier at this distance.")]
    public float falloffEnd = 150f;
    public float falloffMinMultiplier = 1f;
    public float impactForce = 6f;
    [Tooltip("How many enemies one bullet can pass through.")]
    public int pierceTargets = 1;
    public float raiseTime = 0.15f;
    public float drawTime = 0.3f;

    [Header("Shotgun stopping power")]
    [Tooltip("Pellets on one enemy needed to knock it down (close range) or stagger it open.")]
    public int knockdownPellets = 0;
    public float knockdownRange = 0f;
    public int staggerPellets = 0;

    [Header("Reticle / Spread (degrees). Shots land inside the circle.")]
    public float maxSpread = 4.5f;
    public float minSpread = 0.2f;
    public float focusRate = 2.2f;
    public float moveSpreadPenalty = 2.0f;
    [Tooltip("Degrees of spread per 100 deg/s of turning.")]
    public float turnSpreadPenalty = 1.2f;
    public float shotBloom = 2.6f;
    public bool hasLaser = true;
    [Tooltip("How far the aim point drifts, as a fraction of current spread.")]
    public float wobbleAmount = 0.35f;

    [Header("Scope")]
    public bool hasScope = false;
    public float[] scopeFovs = { 18f, 8f };
    [Tooltip("Degrees the view drifts while scoped.")]
    public float scopeSway = 0.3f;
    public bool lockMovementWhenAimed = false;

    [Header("Recoil (degrees)")]
    public float recoilKick = 2.5f;
    public float recoilPermanent = 0.5f;
    public float recoilYaw = 0.6f;
    public float modelKick = 1f;

    [Header("Bolt thrower")]
    public int mineReserve = 3;
    public int maxReserveBolts = 20;
    [Tooltip("Reload with a bolt loaded swaps between plain and mine bolts.")]
    public bool useMines = false;

    public int Ammo { get; private set; }
    [Tooltip("In the player's case. Throwables are owned while any are left (see IsOwned).")]
    public bool owned = true;
    /// <summary>Can be equipped: the weapon is in the case (throwables: at least one left).</summary>
    public bool IsOwned => IsThrowable ? Ammo + reserveAmmo > 0 : owned;

    /// <summary>What the case holds for this gun: spare rounds (throwables: all of them, the one in hand too), or mine bolts.</summary>
    public int CaseCount(bool mines) => mines ? mineReserve : IsThrowable ? Ammo + reserveAmmo : reserveAmmo;

    /// <summary>Inverse of CaseCount, used when the case drops or discards items.</summary>
    public void SetCaseCount(bool mines, int value)
    {
        value = Mathf.Max(0, value);
        if (mines) mineReserve = value;
        else if (!IsThrowable) reserveAmmo = value;
        else if (value >= Ammo) reserveAmmo = value - Ammo;
        else { Ammo = value; reserveAmmo = 0; }
    }
    public bool IsReloading { get; private set; }
    public bool IsScoped => hasScope && initialized && enabled && aimBlend > 0.95f;
    public float Spread => spread;

    // Viewmodel poses (camera space), set by preset
    Vector3 lowPos = new Vector3(0.20f, -0.34f, 0.40f);
    Quaternion lowRot = Quaternion.Euler(40f, -15f, 6f);
    Vector3 aimPos = new Vector3(0.10f, -0.13f, 0.36f);

    const int IgnoreRaycastMask = ~(1 << 2);
    // Reused every shot (no per-shot garbage with a horde on screen).
    static readonly RaycastHit[] shotHits = new RaycastHit[64];
    static readonly System.Comparison<RaycastHit> HitDistanceCmp = (a, b) => a.distance.CompareTo(b.distance);
    static readonly IComparer<RaycastHit> HitDistance = Comparer<RaycastHit>.Create(HitDistanceCmp);
    readonly Dictionary<RE4Target, (float dmg, int count, bool head, bool leg, float dist)> shotTally =
        new Dictionary<RE4Target, (float dmg, int count, bool head, bool leg, float dist)>();
    readonly HashSet<RE4Target> shotPierced = new HashSet<RE4Target>();
    // Leftover fractional damage per enemy, so weak bullets (TMP, 0.5) add up instead of rounding to 1.
    readonly Dictionary<RE4Target, float> chipDamage = new Dictionary<RE4Target, float>();

    RE4Player player;
    float stowBlend, reloadBlend;
    Vector3 leftAway;                            // where the left hand is, off its hold, while reloading
    Transform model, muzzle, laserOrigin, laserDot, pump;
    RE4Grip rightGrip, leftGrip;
    Transform loading;                          // the magazine or shell in the left hand while reloading
    Vector3 loadAt, loadFrom, onPalm, leftRest;  // where it goes in, from which side (and how far); how the left hand has it; where that holds the gun
    Transform railBolt, railMine, bowString; // bolt thrower: the loaded bolt, and the string (moves when cocked)
    Transform loadedRocket;                  // rocket launcher: warhead sticking out of the tube
    Transform heldGrenade;                   // grenade: the one in your hand

    /// <summary>The model you hold (switched off while the weapon is away), and which of its parts belong in its picture.</summary>
    public Transform Model => model;
    public bool InPicture(Transform part) => part != loading && part != railMine;
    LineRenderer arc;                        // grenade: throw arc preview
    Transform arcMarker;                     // grenade: landing ring
    static readonly Vector3[] arcPoints = new Vector3[64];
    Vector3 stringCocked;
    bool loadedMine;
    float pickupFlash;
    Vector3 pumpRest;
    LineRenderer laser;
    Light flashLight;
    GameObject flashMesh;
    float flashTimer;
    AudioSource audioSrc;
    Sfx.Bank shotSfx, actionSfx, dryFireSfx, reloadStartSfx, reloadEndSfx, mineReloadSfx, unloadSfx;
    static Sfx.Bank hitFleshSfx, hitSurfaceSfx;
    bool initialized, pumpPending;
    int zoomLevel;
    static Texture2D scopeTex;

    float spread, aimBlend, drawBlend, wallBlend, nextFire, reloadStart, kick, smoothedTurn, lastShot = -10f;
    Vector3 aimPoint, aimDir, swayPos;
    bool aimHit;
    static readonly Queue<GameObject> decals = new Queue<GameObject>();

    static Texture2D ringTex, dotTex;

    // ------------------------------------------------------------------ setup

    public static RE4Gun Add(GameObject cameraObject, Kind kind)
    {
        var gun = cameraObject.AddComponent<RE4Gun>();
        gun.ApplyPreset(kind);
        gun.Init();
        return gun;
    }

    public void ApplyPreset(Kind k)
    {
        kind = k;
        if (k == Kind.Pistol)
        {
            displayName = "SG-09 R"; automatic = false;
            magazineSize = 10; reserveAmmo = 60; reloadPerShell = false; reloadTime = 1.6f;
            fireInterval = 0.22f; pellets = 1; range = 150f; bodyDamage = 1f; headDamage = 3f;
            falloffStart = falloffEnd = 150f; falloffMinMultiplier = 1f; impactForce = 6f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 0; pierceTargets = 1;
            hasScope = false; lockMovementWhenAimed = false;
            maxSpread = 4.5f; minSpread = 0.2f; focusRate = 2.2f; moveSpreadPenalty = 2f; turnSpreadPenalty = 1.2f;
            shotBloom = 2.6f; hasLaser = true; wobbleAmount = 0.35f;
            recoilKick = 2.5f; recoilPermanent = 0.5f; recoilYaw = 0.6f; modelKick = 1f;
        }
        else if (k == Kind.Sniper)
        {
            displayName = "SR M1903"; automatic = false;
            magazineSize = 5; reserveAmmo = 20; reloadPerShell = false; reloadTime = 2.6f;
            fireInterval = 1.4f; pellets = 1; range = 300f; bodyDamage = 5f; headDamage = 15f;
            falloffStart = falloffEnd = 300f; falloffMinMultiplier = 1f; impactForce = 15f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 1; pierceTargets = 3;
            hasScope = true; lockMovementWhenAimed = true; scopeSway = 0.3f; raiseTime = 0.25f;
            maxSpread = 3f; minSpread = 0f; focusRate = 5f; moveSpreadPenalty = 0f; turnSpreadPenalty = 0.6f;
            shotBloom = 1.5f; hasLaser = false; wobbleAmount = 0f;
            recoilKick = 4f; recoilPermanent = 1f; recoilYaw = 0.5f; modelKick = 1.4f;
        }
        else if (k == Kind.Rifle)
        {
            displayName = "SEMI-AUTO RIFLE"; automatic = false;
            magazineSize = 10; reserveAmmo = 30; reloadPerShell = false; reloadTime = 2.2f;
            fireInterval = 0.28f; pellets = 1; range = 300f; bodyDamage = 3f; headDamage = 9f;
            falloffStart = falloffEnd = 300f; falloffMinMultiplier = 1f; impactForce = 10f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 0; pierceTargets = 2;
            hasScope = true; lockMovementWhenAimed = false; scopeSway = 0.18f; raiseTime = 0.22f;
            maxSpread = 3f; minSpread = 0f; focusRate = 3.5f; moveSpreadPenalty = 1.2f; turnSpreadPenalty = 0.6f;
            shotBloom = 1.4f; hasLaser = false; wobbleAmount = 0f;
            recoilKick = 2.6f; recoilPermanent = 0.6f; recoilYaw = 0.5f; modelKick = 1.1f;
        }
        else if (k == Kind.TMP)
        {
            displayName = "TMP";
            magazineSize = 30; reserveAmmo = 120; reloadPerShell = false; reloadTime = 1.8f;
            fireInterval = 0.075f; automatic = true; pellets = 1; range = 100f; bodyDamage = 0.5f; headDamage = 1.5f;
            falloffStart = 20f; falloffEnd = 50f; falloffMinMultiplier = 0.6f; impactForce = 3f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 0; pierceTargets = 1;
            hasScope = false; lockMovementWhenAimed = false; raiseTime = 0.15f;
            maxSpread = 5f; minSpread = 0.7f; focusRate = 3f; moveSpreadPenalty = 1.5f; turnSpreadPenalty = 1f;
            shotBloom = 0.55f; hasLaser = false; wobbleAmount = 0.25f;
            recoilKick = 0.8f; recoilPermanent = 0.22f; recoilYaw = 0.45f; modelKick = 0.45f;
        }
        else if (k == Kind.Magnum)
        {
            displayName = "MAGNUM"; automatic = false;
            magazineSize = 6; reserveAmmo = 12; reloadPerShell = false; reloadTime = 2.4f;
            fireInterval = 0.75f; pellets = 1; range = 180f; bodyDamage = 6f; headDamage = 18f;
            falloffStart = falloffEnd = 180f; falloffMinMultiplier = 1f; impactForce = 14f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 1; pierceTargets = 2;
            hasScope = false; lockMovementWhenAimed = false; raiseTime = 0.2f;
            maxSpread = 5f; minSpread = 0.15f; focusRate = 1.8f; moveSpreadPenalty = 2.4f; turnSpreadPenalty = 1.4f;
            shotBloom = 4.5f; hasLaser = false; wobbleAmount = 0.3f;
            recoilKick = 6.5f; recoilPermanent = 1.6f; recoilYaw = 1.2f; modelKick = 1.8f;
        }
        else if (k == Kind.BoltThrower)
        {
            displayName = "BOLT THROWER";
            magazineSize = 1; reserveAmmo = 10; reloadPerShell = false; reloadTime = 1.1f;
            fireInterval = 0.3f; automatic = false; pellets = 1; range = 150f; bodyDamage = RE4Bolt.BodyDamage; headDamage = RE4Bolt.HeadDamage;
            falloffStart = falloffEnd = 150f; falloffMinMultiplier = 1f; impactForce = 12f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 1; pierceTargets = RE4Bolt.PierceTargets;
            hasScope = false; lockMovementWhenAimed = false; raiseTime = 0.2f;
            maxSpread = 3.5f; minSpread = 0.1f; focusRate = 2.6f; moveSpreadPenalty = 1.6f; turnSpreadPenalty = 1f;
            shotBloom = 2f; hasLaser = true; wobbleAmount = 0.3f;
            recoilKick = 1.6f; recoilPermanent = 0.3f; recoilYaw = 0.3f; modelKick = 1.1f;
            mineReserve = 3;
        }
        else if (k == Kind.Grenade || k == Kind.FlashGrenade || k == Kind.IncendiaryGrenade)
        {
            displayName = k == Kind.FlashGrenade ? "FLASH GRENADE" : k == Kind.IncendiaryGrenade ? "INCENDIARY GRENADE" : "HAND GRENADE";
            magazineSize = 1; reserveAmmo = k == Kind.Grenade ? 4 : 3; reloadPerShell = false; reloadTime = 0.7f;
            fireInterval = 0.5f; automatic = false; pellets = 1; range = 0f; bodyDamage = 0f; headDamage = 0f;
            falloffStart = falloffEnd = 0f; falloffMinMultiplier = 1f; impactForce = 0f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 0; pierceTargets = 1;
            hasScope = false; lockMovementWhenAimed = false; raiseTime = 0.2f;
            maxSpread = 0f; minSpread = 0f; focusRate = 5f; moveSpreadPenalty = 0f; turnSpreadPenalty = 0f;
            shotBloom = 0f; hasLaser = false; wobbleAmount = 0f;
            recoilKick = 0.6f; recoilPermanent = 0f; recoilYaw = 0.2f; modelKick = 0f;
        }
        else if (k == Kind.RocketLauncher)
        {
            displayName = "ROCKET LAUNCHER";
            magazineSize = 1; reserveAmmo = 2; reloadPerShell = false; reloadTime = 2.6f;
            fireInterval = 1f; automatic = false; pellets = 1; range = 300f; bodyDamage = RE4Rocket.DirectHitDamage; headDamage = RE4Rocket.DirectHitDamage;
            falloffStart = falloffEnd = 300f; falloffMinMultiplier = 1f; impactForce = 30f;
            knockdownPellets = 0; knockdownRange = 0f; staggerPellets = 0; pierceTargets = 1;
            hasScope = false; lockMovementWhenAimed = false; raiseTime = 0.35f;
            maxSpread = 4f; minSpread = 0.3f; focusRate = 2f; moveSpreadPenalty = 2f; turnSpreadPenalty = 1.2f;
            shotBloom = 3f; hasLaser = false; wobbleAmount = 0.2f;
            recoilKick = 5f; recoilPermanent = 1.5f; recoilYaw = 0.8f; modelKick = 1.6f;
        }
        else
        {
            displayName = "W-870"; automatic = false;
            magazineSize = 5; reserveAmmo = 30; reloadPerShell = true; reloadTime = 0.55f;
            fireInterval = 1.0f; pellets = 9; range = 40f; bodyDamage = 0.9f; headDamage = 1.8f;
            falloffStart = 4f; falloffEnd = 16f; falloffMinMultiplier = 0.15f; impactForce = 3f;
            knockdownPellets = 5; knockdownRange = 4.5f; staggerPellets = 2; pierceTargets = 1;
            hasScope = false; lockMovementWhenAimed = false;
            maxSpread = 8f; minSpread = 3.5f; focusRate = 3f; moveSpreadPenalty = 1.5f; turnSpreadPenalty = 0.8f;
            shotBloom = 3f; hasLaser = false; wobbleAmount = 0f;
            recoilKick = 7f; recoilPermanent = 1.8f; recoilYaw = 1.5f; modelKick = 1.6f;
        }
    }

    void Start()
    {
        if (initialized) return;
        if (usePresetValues) ApplyPreset(kind);
        Init();
    }

    public void Init()
    {
        if (initialized) return;
        player = GetComponentInParent<RE4Player>();
        if (!player) { Debug.LogError("RE4Gun needs to be under an RE4Player."); enabled = false; return; }
        initialized = true;
        Ammo = magazineSize;
        spread = maxSpread;
        if (kind == Kind.Pistol) BuildPistolModel();
        else if (kind == Kind.Sniper) BuildSniperModel();
        else if (kind == Kind.Rifle) BuildRifleModel();
        else if (kind == Kind.TMP) BuildTmpModel();
        else if (kind == Kind.BoltThrower) BuildBoltThrowerModel();
        else if (kind == Kind.Magnum) BuildMagnumModel();
        else if (kind == Kind.RocketLauncher) BuildRocketLauncherModel();
        else if (IsThrowable) BuildGrenadeModel();
        else BuildShotgunModel();
        BuildEffects();
        BuildAudio();
        model.gameObject.SetActive(enabled);
    }

    static void NoShadows(IEnumerable<GameObject> parts)
    {
        foreach (var p in parts) RE4WeaponLook.Dress(p);
    }

    Transform NewModelRoot(string name)
    {
        var root = new GameObject(name).transform;
        root.SetParent(transform, false);
        root.localPosition = lowPos;
        root.localRotation = lowRot;
        return root;
    }

    void BuildPistolModel()
    {
        lowPos = new Vector3(0.17f, -0.195f, 0.45f);
        lowRot = Quaternion.Euler(12f, -17f, 6f);
        aimPos = new Vector3(0.09f, -0.110f, 0.41f);
        model = NewModelRoot("PistolModel");

        if (!FromModel("Pistol"))
        {
            var slide = RE4WeaponLook.Metal(0.10f, 0.10f, 0.11f);
            var steel = RE4WeaponLook.Metal(0.42f, 0.42f, 0.43f);
            var frame = RE4WeaponLook.Polymer(0.045f, 0.045f, 0.05f);
            var rubber = RE4WeaponLook.Polymer(0.03f, 0.03f, 0.032f);
            var unit = RE4WeaponLook.Polymer(0.10f, 0.02f, 0.02f);
            void Part(float x, float y, float z, float w, float h, float d, Material m, float pitch = 0f) => RE4WeaponLook.Box(model, x, y, z, w, h, d, m, pitch);

            // Slide: flat top, serrations front and back, ejection port with the barrel showing, muzzle
            Part(0f, 0.021f, 0.05f, 0.030f, 0.032f, 0.2f, slide);
            Part(0f, 0.0385f, 0.05f, 0.017f, 0.006f, 0.199f, slide);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 6; k++) Part(side * 0.0152f, 0.021f, -0.043f + k * 0.0062f, 0.0022f, 0.027f, 0.0030f, slide);
                for (int k = 0; k < 4; k++) Part(side * 0.0152f, 0.021f, 0.118f + k * 0.0062f, 0.0022f, 0.027f, 0.0030f, slide);
                Part(side * 0.0058f, 0.045f, -0.040f, 0.0052f, 0.0085f, 0.010f, slide);           // rear sight
                Part(side * 0.0058f, 0.0462f, -0.0455f, 0.0022f, 0.0022f, 0.0012f, RE4WeaponLook.NightSight);
                Part(side * 0.0148f, -0.066f, -0.041f, 0.0045f, 0.078f, 0.036f, rubber, 14f);     // grip panels
            }
            Part(0.0122f, 0.031f, 0.066f, 0.008f, 0.0125f, 0.036f, steel);
            RE4WeaponLook.Rod(model, 0f, 0.0225f, 0.1505f, 0.0175f, 0.004f, steel);
            RE4WeaponLook.Rod(model, 0f, 0.0225f, 0.1515f, 0.0100f, 0.004f, rubber);
            RE4WeaponLook.Rod(model, 0f, 0.0075f, 0.150f, 0.0075f, 0.004f, steel);
            Part(0f, 0.0445f, 0.138f, 0.0042f, 0.0085f, 0.009f, slide);                           // front sight
            Part(0f, 0.0462f, 0.1330f, 0.0024f, 0.0024f, 0.0012f, RE4WeaponLook.NightSight);
            Part(0f, 0.024f, -0.054f, 0.008f, 0.018f, 0.012f, slide, -28f);                       // hammer
            // Frame: dust cover with rail notches, trigger and guard, raked grip with a magazine floor plate
            Part(0f, -0.004f, 0.045f, 0.028f, 0.020f, 0.186f, frame);
            for (int k = 0; k < 3; k++) Part(0f, -0.0155f, 0.085f + k * 0.014f, 0.024f, 0.006f, 0.007f, frame);
            Part(0f, -0.045f, 0.026f, 0.011f, 0.0055f, 0.054f, frame, 6f);
            Part(0f, -0.028f, 0.0535f, 0.011f, 0.036f, 0.0065f, frame, -10f);
            Part(0f, -0.025f, 0.021f, 0.0055f, 0.024f, 0.0070f, steel, -14f);
            Part(0f, -0.064f, -0.0405f, 0.0275f, 0.108f, 0.046f, frame, 14f);
            Part(0f, -0.1205f, -0.0555f, 0.0300f, 0.0095f, 0.050f, rubber, 14f);
            Part(0f, -0.006f, -0.058f, 0.018f, 0.012f, 0.020f, frame, -12f);                      // beavertail
            // Laser unit on the rail
            Part(0f, -0.032f, 0.108f, 0.0255f, 0.021f, 0.046f, unit);
            RE4WeaponLook.Rod(model, 0f, -0.033f, 0.132f, 0.0125f, 0.004f, slide);
        }

        var grip = Quaternion.Euler(14f, 0f, 0f);
        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.066f, -0.042f), grip, new Vector2(0.016f, 0.023f), false, RightElbow, new Vector3(0f, -0.026f, 0.0255f));
        leftGrip = RE4Grip.Support(model, new Vector3(0f, -0.066f, -0.042f), grip, new Vector2(0.016f, 0.023f), LeftElbow);
        Magazine(new Vector3(0f, -0.112f, -0.054f), grip, new Vector3(0.022f, 0.100f, 0.036f), RE4WeaponLook.Polymer(0.045f, 0.045f, 0.05f));

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0.02f, 0.16f));
        laserOrigin = Spot("LaserOrigin", "Laser", new Vector3(0f, -0.033f, 0.136f));
    }

    // Where the elbows go, from the hands
    static readonly Vector3 RightElbow = new Vector3(0.14f, -0.24f, -0.42f), LeftElbow = new Vector3(-0.30f, -0.26f, -0.34f), ForeElbow = new Vector3(-0.22f, -0.28f, -0.22f);

    /// <summary>A trigger and its guard, <paramref name="len"/> long: just in front of the grip (the models have their own). Returns where the finger goes.</summary>
    Vector3 Trigger(float y, float z, float len = 0.030f)
    {
        if (made != null) return new Vector3(0f, y - 0.001f, z);
        var steel = RE4WeaponLook.Metal(0.2f, 0.2f, 0.21f);
        RE4WeaponLook.Box(model, 0f, y, z - 0.004f, 0.0055f, 0.024f, 0.0070f, steel, -14f);
        RE4WeaponLook.Box(model, 0f, y - 0.018f, z, 0.009f, 0.0045f, len + 0.022f, steel, 4f);
        RE4WeaponLook.Box(model, 0f, y - 0.002f, z + len * 0.5f + 0.010f, 0.009f, 0.036f, 0.0050f, steel, -8f);
        return new Vector3(0f, y - 0.001f, z);
    }

    /// <summary>The magazine the left hand swaps while reloading.</summary>
    void Magazine(Vector3 at, Quaternion rot, Vector3 size, Material m)
    {
        loadFrom = rot * new Vector3(0f, -size.y - 0.01f, 0f);
        if (made != null) return;                       // (it came with the model)
        Loading("Magazine", at);
        loading.localRotation = rot;
        RE4WeaponLook.Box(loading, 0f, 0f, 0f, size.x, size.y, size.z, m);
        RE4WeaponLook.Box(loading, 0f, -size.y * 0.5f, 0f, size.x + 0.004f, 0.007f, size.z + 0.005f, RE4WeaponLook.Polymer(0.05f, 0.05f, 0.05f));
    }
    void Loading(string name, Vector3 at)
    {
        loading = new GameObject(name).transform;
        loading.SetParent(model, false);
        loading.gameObject.SetActive(false);
        loadAt = at;
    }

    /// <summary>Trigger finger, and the left hand fetching what goes into the gun.</summary>
    void UpdateHands()
    {
        float since = Time.time - lastShot;
        if (rightGrip) rightGrip.pull = since < 0.05f ? 1f : Mathf.Clamp01(1f - (since - 0.05f) / 0.12f);
        if (!leftGrip) return;
        if (leftRest == Vector3.zero) { leftRest = leftGrip.transform.localPosition; if (loading) onPalm = OnPalm(); }

        float p = IsReloading ? Mathf.Clamp01((Time.time - reloadStart) / reloadTime) : 1f;
        bool held = false;
        Vector3 away = Vector3.zero;
        float open = 0f;
        if (IsReloading)
        {
            // Hold -> old magazine -> down to the pouch -> new one in -> back. Shells: just pouch and in, over and over.
            Vector3 at = loadAt - onPalm - leftRest, pouch = at + new Vector3(-0.10f, -0.30f, -0.12f), clear = at + loadFrom;
            float S(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, p));
            if (reloadPerShell)
            {
                away = Vector3.Lerp(pouch, at, S(0.08f, 0.62f)) + (pouch - at) * S(0.72f, 1f);
                held = p > 0.08f && p < 0.70f;
                open = held ? 0f : 0.35f;
            }
            else if (!loading)
            {   // bolts and rockets: fetched out of sight
                away = new Vector3(-0.10f, -0.32f, -0.15f) * (S(0.10f, 0.40f) - S(0.55f, 0.85f));
                open = Mathf.Sin(p * Mathf.PI) * 0.5f;
            }
            else
            {
                // (straight out of the gun and straight in, or it would go through the side of it)
                away = p < 0.17f ? at * S(0f, 0.16f) :
                       p < 0.38f ? Vector3.Lerp(Vector3.Lerp(at, clear, S(0.17f, 0.27f)), pouch, S(0.24f, 0.36f)) :
                       Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(pouch, clear, S(0.39f, 0.56f)), at, S(0.54f, 0.65f)), Vector3.zero, S(0.74f, 0.96f));
                held = p > (OnlyIn ? 0.38f : 0.17f) && p < 0.70f;
                open = Mathf.Max(Bump(p, 0.08f, 0.09f), Bump(p, 0.80f, 0.12f));
            }
        }
        if (IsReloading) leftAway = away;
        away = leftAway * Mathf.SmoothStep(0f, 1f, reloadBlend);
        leftGrip.away = away;
        leftGrip.open = open;
        if (!loading) return;
        if (loading.gameObject.activeSelf != held) loading.gameObject.SetActive(held);
        if (held) loading.localPosition = leftRest + away + onPalm;

        static float Bump(float x, float mid, float half) => Mathf.Clamp01(1f - Mathf.Abs(x - mid) / half);
    }

    /// <summary>Where what's being loaded is, from the wrist of the left hand that has it: against the palm.</summary>
    Vector3 OnPalm()
    {
        var hand = leftGrip.transform.localRotation;
        Vector3 facing = hand * Vector3.down;
        float deep = 0f;
        foreach (var mf in loading.GetComponentsInChildren<MeshFilter>(true))
        {
            var to = Matrix4x4.Rotate(loading.localRotation) * loading.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
                deep = Mathf.Max(deep, -Vector3.Dot(facing, to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1)))));
        }
        return hand * new Vector3(0f, -0.012f, 0.078f) + facing * deep;
    }

    void BuildShotgunModel()
    {
        lowPos = new Vector3(0.19f, -0.18f, 0.37f);
        lowRot = Quaternion.Euler(12f, -22f, 10f);
        aimPos = new Vector3(0.11f, -0.125f, 0.30f);
        model = NewModelRoot("ShotgunModel");

        var metal = RE4WeaponLook.Metal(0.12f, 0.12f, 0.13f);
        var wood = RE4WeaponLook.Wood(0.36f, 0.22f, 0.12f);
        bool boxes = !FromModel("Shotgun");
        if (boxes) NoShadows(new[]
        {
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0f, 0.05f), new Vector3(0.045f, 0.06f, 0.24f), metal, false),      // receiver
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.016f, 0.43f), new Vector3(0.026f, 0.026f, 0.54f), metal, false),  // barrel
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.016f, 0.37f), new Vector3(0.022f, 0.022f, 0.42f), metal, false), // mag tube
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.05f, -0.07f), new Vector3(0.035f, 0.09f, 0.045f), wood, false, Quaternion.Euler(20f, 0f, 0f)), // grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.04f, -0.24f), new Vector3(0.04f, 0.08f, 0.3f), wood, false, Quaternion.Euler(-6f, 0f, 0f)),     // stock
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.034f, 0.69f), new Vector3(0.006f, 0.01f, 0.006f), metal, false), // bead sight
        });

        if (boxes)
        {
            RE4WeaponLook.Box(model, 0f, -0.018f, -0.085f, 0.032f, 0.044f, 0.060f, wood);            // stock to receiver
            pump = Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.018f, 0.3f), new Vector3(0.045f, 0.045f, 0.16f), wood, false).transform;
            NoShadows(new[] { pump.gameObject });
            pumpRest = pump.localPosition;
        }
        leftGrip = RE4Grip.Under(model, new Vector3(0f, -0.018f, 0.30f), new Vector2(0.0225f, 0.0225f), true, ForeElbow);
        Loading("Shell", new Vector3(0f, -0.045f, 0.060f));
        if (!RE4Models.Whole("ShotgunShell", "Shell", loading))
        {
            RE4WeaponLook.Rod(loading, 0f, 0f, 0.006f, 0.0185f, 0.048f, RE4WeaponLook.Polymer(0.45f, 0.06f, 0.04f));
            RE4WeaponLook.Rod(loading, 0f, 0f, -0.024f, 0.0192f, 0.014f, RE4WeaponLook.Metal(0.55f, 0.42f, 0.18f));
        }

        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.050f, -0.070f), Quaternion.Euler(20f, 0f, 0f), new Vector2(0.0175f, 0.0225f), false, RightElbow, Trigger(-0.040f, 0.004f));

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0.016f, 0.71f));
        laserOrigin = muzzle;
    }

    void BuildSniperModel()
    {
        lowPos = new Vector3(0.19f, -0.18f, 0.37f);
        lowRot = Quaternion.Euler(12f, -22f, 10f);
        aimPos = new Vector3(0f, -0.09f, 0.12f); // scope comes up to the eye
        model = NewModelRoot("SniperModel");

        var metal = RE4WeaponLook.Metal(0.1f, 0.1f, 0.11f);
        var wood = RE4WeaponLook.Wood(0.32f, 0.2f, 0.1f);
        var lens = Prims.Unlit(new Color(0.2f, 0.35f, 0.5f));
        var cylRot = Quaternion.Euler(90f, 0f, 0f);
        bool boxes = !FromModel("Sniper");
        if (boxes) NoShadows(new[]
        {
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0f, 0.08f), new Vector3(0.04f, 0.05f, 0.26f), metal, false),        // receiver
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.008f, 0.55f), new Vector3(0.022f, 0.022f, 0.7f), metal, false),   // barrel
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.025f, 0.3f), new Vector3(0.045f, 0.035f, 0.5f), wood, false),    // forestock
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.045f, -0.2f), new Vector3(0.04f, 0.08f, 0.36f), wood, false, Quaternion.Euler(-5f, 0f, 0f)), // stock
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.06f, 0.09f), new Vector3(0.036f, 0.14f, 0.036f), metal, false, cylRot), // scope tube
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.06f, 0.23f), new Vector3(0.05f, 0.02f, 0.05f), metal, false, cylRot),   // objective bell
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.06f, 0.252f), new Vector3(0.04f, 0.002f, 0.04f), lens, false, cylRot),
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0.035f, 0.02f, 0.02f), new Vector3(0.03f, 0.012f, 0.012f), metal, false), // bolt handle
        });

        if (boxes) RE4WeaponLook.Box(model, 0f, -0.058f, -0.070f, 0.034f, 0.085f, 0.042f, wood, 24f); // the stock's grip
        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.058f, -0.070f), Quaternion.Euler(24f, 0f, 0f), new Vector2(0.017f, 0.021f), false, RightElbow, Trigger(-0.040f, 0.000f));
        leftGrip = RE4Grip.Under(model, new Vector3(0f, -0.025f, 0.30f), new Vector2(0.0225f, 0.0175f), true, ForeElbow);
        Magazine(new Vector3(0f, -0.040f, 0.10f), Quaternion.identity, new Vector3(0.026f, 0.050f, 0.075f), metal);

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0.008f, 0.91f));
        laserOrigin = muzzle;
    }

    void BuildRifleModel()
    {
        lowPos = new Vector3(0.19f, -0.18f, 0.37f);
        lowRot = Quaternion.Euler(12f, -22f, 10f);
        aimPos = new Vector3(0f, -0.085f, 0.12f); // scope comes up to the eye
        model = NewModelRoot("RifleModel");

        var poly = RE4WeaponLook.Polymer(0.11f, 0.11f, 0.12f);   // black polymer
        var metal = RE4WeaponLook.Metal(0.16f, 0.16f, 0.17f);
        var tan = RE4WeaponLook.Polymer(0.42f, 0.36f, 0.26f);    // tan furniture
        var lens = Prims.Unlit(new Color(0.25f, 0.4f, 0.3f));
        var cyl = Quaternion.Euler(90f, 0f, 0f);
        bool boxes = !FromModel("Rifle");
        if (boxes) NoShadows(new[]
        {
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0f, 0.06f), new Vector3(0.042f, 0.06f, 0.28f), poly, false),       // receiver
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.034f, 0.08f), new Vector3(0.016f, 0.008f, 0.3f), metal, false),  // top rail
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.005f, 0.33f), new Vector3(0.046f, 0.05f, 0.26f), tan, false),    // handguard
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.008f, 0.56f), new Vector3(0.02f, 0.11f, 0.02f), metal, false, cyl), // barrel
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.008f, 0.68f), new Vector3(0.03f, 0.025f, 0.03f), metal, false, cyl), // muzzle brake
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.065f, 0.08f), new Vector3(0.03f, 0.09f, 0.05f), poly, false, Quaternion.Euler(-10f, 0f, 0f)),  // magazine
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.06f, -0.06f), new Vector3(0.032f, 0.09f, 0.04f), tan, false, Quaternion.Euler(18f, 0f, 0f)), // pistol grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.02f, -0.24f), new Vector3(0.04f, 0.07f, 0.24f), tan, false, Quaternion.Euler(-4f, 0f, 0f)),    // stock
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.03f, -0.37f), new Vector3(0.045f, 0.1f, 0.02f), poly, false),   // butt pad
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.066f, 0.08f), new Vector3(0.032f, 0.12f, 0.032f), poly, false, cyl), // scope tube
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.066f, 0.2f), new Vector3(0.044f, 0.02f, 0.044f), poly, false, cyl),  // objective bell
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.066f, 0.221f), new Vector3(0.036f, 0.002f, 0.036f), lens, false, cyl),
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.048f, 0.03f), new Vector3(0.012f, 0.03f, 0.014f), metal, false),  // scope mounts
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.048f, 0.14f), new Vector3(0.012f, 0.03f, 0.014f), metal, false),
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0.026f, 0.012f, 0.02f), new Vector3(0.012f, 0.01f, 0.02f), metal, false), // charging handle
        });

        if (boxes) RE4WeaponLook.Box(model, 0f, -0.008f, -0.105f, 0.024f, 0.030f, 0.070f, metal);    // buffer tube: stock to receiver
        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.060f, -0.060f), Quaternion.Euler(18f, 0f, 0f), new Vector2(0.016f, 0.020f), false, RightElbow, Trigger(-0.041f, 0.006f));
        leftGrip = RE4Grip.Under(model, new Vector3(0f, 0.005f, 0.32f), new Vector2(0.023f, 0.025f), true, ForeElbow);
        Magazine(new Vector3(0f, -0.075f, 0.082f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(0.028f, 0.095f, 0.048f), poly);

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0.008f, 0.7f));
        laserOrigin = muzzle;
    }

    void BuildTmpModel()
    {
        lowPos = new Vector3(0.17f, -0.175f, 0.45f);
        lowRot = Quaternion.Euler(14f, -18f, 8f);
        aimPos = new Vector3(0.085f, -0.105f, 0.39f);
        model = NewModelRoot("TmpModel");

        var poly = RE4WeaponLook.Polymer(0.09f, 0.09f, 0.1f);   // polymer upper / grips
        var metal = RE4WeaponLook.Metal(0.16f, 0.16f, 0.17f);
        bool boxes = !FromModel("TMP");
        if (boxes) NoShadows(new[]
        {
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.018f, 0.06f), new Vector3(0.04f, 0.048f, 0.23f), poly, false),    // upper receiver
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.046f, 0.06f), new Vector3(0.012f, 0.008f, 0.19f), metal, false),  // top rail
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.022f, 0.205f), new Vector3(0.022f, 0.022f, 0.07f), metal, false), // barrel stub
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.075f, -0.03f), new Vector3(0.034f, 0.12f, 0.042f), poly, false, Quaternion.Euler(10f, 0f, 0f)),  // pistol grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.145f, -0.042f), new Vector3(0.026f, 0.06f, 0.034f), metal, false, Quaternion.Euler(10f, 0f, 0f)), // mag base below the grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.022f, 0.03f), new Vector3(0.008f, 0.03f, 0.055f), poly, false), // trigger guard
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.06f, 0.14f), new Vector3(0.028f, 0.09f, 0.03f), poly, false, Quaternion.Euler(-8f, 0f, 0f)),      // vertical foregrip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.056f, -0.03f), new Vector3(0.016f, 0.012f, 0.012f), metal, false), // rear sight
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.056f, 0.15f), new Vector3(0.005f, 0.012f, 0.005f), metal, false),  // front sight
        });

        if (boxes) RE4WeaponLook.Box(model, 0f, -0.010f, 0.053f, 0.032f, 0.020f, 0.205f, poly);      // lower receiver: the grips hang off it
        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.070f, -0.030f), Quaternion.Euler(10f, 0f, 0f), new Vector2(0.017f, 0.021f), false, RightElbow, Trigger(-0.018f, 0.028f, 0.018f));
        leftGrip = RE4Grip.Handle(model, new Vector3(0f, -0.062f, 0.14f), Quaternion.Euler(-8f, 0f, 0f), new Vector2(0.014f, 0.015f), true, ForeElbow);
        Magazine(new Vector3(0f, -0.150f, -0.043f), Quaternion.Euler(10f, 0f, 0f), new Vector3(0.024f, 0.120f, 0.032f), metal);

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0.022f, 0.245f));
        laserOrigin = muzzle;
    }

    void BuildMagnumModel()
    {
        lowPos = new Vector3(0.17f, -0.195f, 0.45f);
        lowRot = Quaternion.Euler(12f, -17f, 6f);
        aimPos = new Vector3(0.09f, -0.110f, 0.40f);
        model = NewModelRoot("MagnumModel");

        var steel = RE4WeaponLook.Metal(0.42f, 0.43f, 0.45f);   // brushed stainless
        var dark = RE4WeaponLook.Metal(0.1f, 0.1f, 0.11f);
        var grip = RE4WeaponLook.Wood(0.22f, 0.13f, 0.07f);     // dark wood
        var cyl = Quaternion.Euler(90f, 0f, 0f);
        bool boxes = !FromModel("Magnum");
        if (boxes) NoShadows(new[]
        {
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.012f, 0.01f), new Vector3(0.03f, 0.05f, 0.09f), steel, false),     // frame
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0.012f, 0.025f), new Vector3(0.042f, 0.024f, 0.042f), steel, false, cyl), // cylinder
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.028f, 0.15f), new Vector3(0.022f, 0.022f, 0.2f), steel, false),    // barrel
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.012f, 0.15f), new Vector3(0.018f, 0.012f, 0.19f), steel, false),   // underlug
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.042f, 0.15f), new Vector3(0.008f, 0.006f, 0.2f), dark, false),     // vent rib
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.05f, 0.24f), new Vector3(0.004f, 0.012f, 0.012f), dark, false),    // front sight
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.046f, -0.03f), new Vector3(0.014f, 0.008f, 0.012f), dark, false),  // rear sight
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.035f, -0.045f), new Vector3(0.01f, 0.02f, 0.02f), dark, false, Quaternion.Euler(-30f, 0f, 0f)), // hammer
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.06f, -0.045f), new Vector3(0.032f, 0.11f, 0.045f), grip, false, Quaternion.Euler(16f, 0f, 0f)), // grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.025f, 0.01f), new Vector3(0.008f, 0.03f, 0.04f), steel, false),   // trigger guard
        });

        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.060f, -0.045f), Quaternion.Euler(16f, 0f, 0f), new Vector2(0.016f, 0.0225f), false, RightElbow, Trigger(-0.028f, 0.014f, 0.022f));
        leftGrip = RE4Grip.Support(model, new Vector3(0f, -0.060f, -0.045f), Quaternion.Euler(16f, 0f, 0f), new Vector2(0.016f, 0.0225f), LeftElbow);
        // Speed loader: six rounds on a disc
        Loading("SpeedLoader", boxes ? new Vector3(0f, -0.030f, 0.015f) : new Vector3(-0.039f, -0.005f, -0.006f));     // (behind the open cylinder)
        if (!boxes) loadFrom = new Vector3(0f, 0f, -0.05f);
        bool whole = RE4Models.Whole("SpeedLoader", "Rounds", loading);
        if (!whole) RE4WeaponLook.Rod(loading, 0f, 0f, 0f, 0.036f, 0.010f, dark);
        for (int k = 0; k < 6 && !whole; k++)
            RE4WeaponLook.Rod(loading, Mathf.Cos(k * Mathf.PI / 3f) * 0.0125f, Mathf.Sin(k * Mathf.PI / 3f) * 0.0125f, 0.018f, 0.0100f, 0.030f, RE4WeaponLook.Metal(0.60f, 0.46f, 0.20f));

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0.028f, 0.255f));
        laserOrigin = muzzle;
    }

    void BuildBoltThrowerModel()
    {
        lowPos = new Vector3(0.19f, -0.19f, 0.39f);
        lowRot = Quaternion.Euler(12f, -20f, 8f);
        aimPos = new Vector3(0.10f, -0.125f, 0.32f);
        model = NewModelRoot("BoltThrowerModel");

        var metal = RE4WeaponLook.Metal(0.14f, 0.14f, 0.15f);
        var wood = RE4WeaponLook.Wood(0.3f, 0.19f, 0.1f);
        var limb = RE4WeaponLook.Polymer(0.08f, 0.08f, 0.09f);
        var cordMat = Prims.Lit(new Color(0.75f, 0.7f, 0.6f));
        bool boxes = !FromModel("BoltThrower");
        if (boxes) NoShadows(new[]
        {
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.01f, 0.12f), new Vector3(0.04f, 0.035f, 0.42f), wood, false),   // tiller
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.012f, 0.14f), new Vector3(0.014f, 0.006f, 0.4f), metal, false),  // rail
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.06f, -0.05f), new Vector3(0.032f, 0.1f, 0.042f), wood, false, Quaternion.Euler(18f, 0f, 0f)), // grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.035f, -0.22f), new Vector3(0.038f, 0.07f, 0.26f), wood, false, Quaternion.Euler(-6f, 0f, 0f)),  // stock
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.028f, 0.0f), new Vector3(0.008f, 0.025f, 0.05f), metal, false), // trigger guard
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0f, 0.33f), new Vector3(0.06f, 0.05f, 0.03f), metal, false),      // limb block
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0.12f, 0f, 0.31f), new Vector3(0.19f, 0.012f, 0.028f), limb, false, Quaternion.Euler(0f, 14f, 0f)),  // right limb
            Prims.Make(PrimitiveType.Cube, model, new Vector3(-0.12f, 0f, 0.31f), new Vector3(0.19f, 0.012f, 0.028f), limb, false, Quaternion.Euler(0f, -14f, 0f)), // left limb
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.012f, 0.36f), new Vector3(0.05f, 0.01f, 0.01f), metal, false),   // foot stirrup bar
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, 0.032f, -0.02f), new Vector3(0.016f, 0.02f, 0.02f), metal, false), // rear sight
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0.03f, 0.0f, 0.06f), new Vector3(0.012f, 0.03f, 0.03f), metal, false), // cocking crank
        });

        // String: a thin bar between the limb tips; slides back to the latch when cocked.
        if (boxes)
        {
            stringCocked = new Vector3(0f, 0.014f, 0.08f);
            bowString = Prims.Make(PrimitiveType.Cube, model, stringCocked, new Vector3(0.36f, 0.004f, 0.004f), cordMat, false).transform;
            NoShadows(new[] { bowString.gameObject });
        }

        // The loaded bolt sits on the rail, tip just past the limbs.
        railBolt = RE4Bolt.BuildMesh(model, false, out _);
        railBolt.localPosition = boxes ? new Vector3(0f, 0.022f, 0.42f) : RE4Models.Mark(made, "Bolt", new Vector3(0f, 0.020f, 0.42f));
        railMine = RE4Bolt.BuildMesh(model, true, out _);
        railMine.localPosition = railBolt.localPosition;

        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.060f, -0.050f), Quaternion.Euler(18f, 0f, 0f), new Vector2(0.016f, 0.021f), false, RightElbow, Trigger(-0.030f, 0.008f, 0.024f));
        leftGrip = RE4Grip.Under(model, new Vector3(0f, -0.010f, 0.20f), new Vector2(0.020f, 0.0175f), true, ForeElbow);

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0.022f, 0.42f));
        laserOrigin = Spot("LaserOrigin", "Laser", new Vector3(0f, -0.03f, 0.3f));
    }

    void BuildRocketLauncherModel()
    {
        // Carried on the right shoulder: the tube runs past your ear, the sight is on its left side.
        lowPos = new Vector3(0.22f, -0.20f, 0.17f);
        lowRot = Quaternion.Euler(18f, -12f, 6f);
        aimPos = new Vector3(0.15f, -0.07f, 0.02f);
        model = NewModelRoot("RocketLauncherModel");

        var tube = RE4WeaponLook.Polymer(0.24f, 0.28f, 0.19f);
        var metal = RE4WeaponLook.Metal(0.1f, 0.1f, 0.11f);
        var pad = RE4WeaponLook.Polymer(0.15f, 0.13f, 0.1f);
        var cyl = Quaternion.Euler(90f, 0f, 0f);
        bool boxes = !FromModel("RocketLauncher");
        if (boxes) NoShadows(new[]
        {
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0f, 0.22f), new Vector3(0.09f, 0.5f, 0.09f), tube, false, cyl),       // tube
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0f, 0.7f), new Vector3(0.1f, 0.025f, 0.1f), metal, false, cyl),      // muzzle ring
            Prims.Make(PrimitiveType.Cylinder, model, new Vector3(0f, 0f, -0.27f), new Vector3(0.105f, 0.035f, 0.105f), metal, false, cyl), // venturi flare
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.08f, 0.1f), new Vector3(0.03f, 0.1f, 0.04f), metal, false, Quaternion.Euler(12f, 0f, 0f)), // grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.075f, 0.32f), new Vector3(0.03f, 0.09f, 0.035f), metal, false, Quaternion.Euler(-10f, 0f, 0f)), // fore grip
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.04f, -0.05f), new Vector3(0.07f, 0.03f, 0.16f), pad, false),          // shoulder pad
            Prims.Make(PrimitiveType.Cube, model, new Vector3(-0.065f, 0.02f, 0.12f), new Vector3(0.04f, 0.05f, 0.06f), metal, false),     // optical sight
            Prims.Make(PrimitiveType.Cube, model, new Vector3(0f, -0.05f, 0.14f), new Vector3(0.008f, 0.025f, 0.05f), metal, false),       // trigger guard
        });

        // The loaded warhead pokes out of the front of the tube.
        loadedRocket = RE4Rocket.BuildMesh(model, false);
        loadedRocket.localPosition = new Vector3(0f, 0f, 0.98f);

        if (boxes)
        {
            RE4WeaponLook.Box(model, 0f, -0.105f, 0.0945f, 0.028f, 0.075f, 0.038f, pad, 12f);       // longer grips: a whole hand each
            RE4WeaponLook.Box(model, 0f, -0.100f, 0.3245f, 0.028f, 0.075f, 0.034f, pad, -10f);
        }
        rightGrip = RE4Grip.Handle(model, new Vector3(0f, -0.105f, 0.0945f), Quaternion.Euler(12f, 0f, 0f), new Vector2(0.015f, 0.020f), false, new Vector3(0.10f, -0.36f, -0.22f), Trigger(-0.062f, 0.150f, 0.040f));
        leftGrip = RE4Grip.Handle(model, new Vector3(0f, -0.100f, 0.3245f), Quaternion.Euler(-10f, 0f, 0f), new Vector2(0.015f, 0.0175f), true, new Vector3(-0.30f, -0.36f, 0.0f));

        muzzle = Spot("Muzzle", "Muzzle", new Vector3(0f, 0f, 0.74f));
        laserOrigin = muzzle;
    }

    void BuildGrenadeModel()
    {
        // Held low in the right hand; raised to shoulder height, ready to throw, when aiming.
        lowPos = new Vector3(0.19f, -0.22f, 0.42f);
        lowRot = Quaternion.Euler(10f, -10f, 0f);
        aimPos = new Vector3(0.21f, -0.09f, 0.38f);
        model = NewModelRoot("GrenadeModel");
        rightGrip = RE4Grip.Handle(model, new Vector3(-0.010f, 0.020f, 0.010f), Quaternion.Euler(8f, 0f, -6f), new Vector2(0.026f, 0.026f), false, new Vector3(0.14f, -0.26f, -0.40f));
        heldGrenade = RE4Grenade.BuildMesh(model, out _, live: false, flash: kind == Kind.FlashGrenade, fire: kind == Kind.IncendiaryGrenade);
        heldGrenade.localPosition = new Vector3(-0.01f, 0.03f, 0.01f);

        muzzle = new GameObject("ReleasePoint").transform;
        muzzle.SetParent(model, false);
        muzzle.localPosition = new Vector3(0f, 0.04f, 0.05f);
        laserOrigin = muzzle;

        arc = new GameObject("GrenadeArc").AddComponent<LineRenderer>();
        arc.sharedMaterial = Prims.Unlit(new Color(1f, 0.85f, 0.3f, 0.45f));
        arc.useWorldSpace = true;
        arc.startWidth = 0.02f;
        arc.endWidth = 0.05f;
        arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arc.enabled = false;
        arcMarker = Prims.Make(PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(1.2f, 0.005f, 1.2f),
                               Prims.Unlit(new Color(1f, 0.5f, 0.15f, 0.35f)), false).transform;
        arcMarker.name = "GrenadeLanding";
        arcMarker.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arcMarker.gameObject.SetActive(false);
    }

    /// <summary>Grenade: simulate the throw and draw the arc up to where it first lands.</summary>
    void UpdateArc(Transform cam, bool show)
    {
        if (!arc) return;
        arc.enabled = show;
        if (!show) { arcMarker.gameObject.SetActive(false); return; }

        Vector3 p = GrenadeRelease(cam), v = RE4Grenade.ThrowVelocity(cam.forward, cam.right), g = Physics.gravity;
        const float step = 0.04f;
        int count = 0;
        arcPoints[count++] = muzzle.position;
        bool landed = false;
        RaycastHit hit = default;
        for (int i = 0; i < arcPoints.Length - 1; i++)
        {
            Vector3 next = p + v * step + 0.5f * g * step * step;
            Vector3 seg = next - p;
            if (Physics.Raycast(p, seg, out hit, seg.magnitude, IgnoreRaycastMask, QueryTriggerInteraction.Ignore))
            {
                arcPoints[count++] = hit.point;
                landed = true;
                break;
            }
            v += g * step;
            p = next;
            // Start drawn from the hand, blend onto the true (camera) path over the first few points.
            arcPoints[count++] = Vector3.Lerp(muzzle.position, p, Mathf.Clamp01(i / 6f));
            if (count >= arcPoints.Length) break;
        }
        arc.positionCount = count;
        arc.SetPositions(arcPoints);
        arcMarker.gameObject.SetActive(landed);
        if (landed)
        {
            arcMarker.position = hit.point + hit.normal * 0.02f;
            arcMarker.up = hit.normal;
        }
    }

    /// <summary>Where the grenade leaves your hand: just in front of the eyes, never inside a wall you're up against.</summary>
    static Vector3 GrenadeRelease(Transform cam)
    {
        const float reach = 0.3f;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit h, reach + 0.1f, IgnoreRaycastMask, QueryTriggerInteraction.Ignore))
            return cam.position + cam.forward * Mathf.Max(0f, h.distance - 0.1f);
        return cam.position + cam.forward * reach;
    }

    void FireGrenade(Transform cam)
    {
        Ammo--;
        nextFire = Time.time + fireInterval;
        lastShot = Time.time;
        RE4Grenade.Throw(this, GrenadeRelease(cam), RE4Grenade.ThrowVelocity(cam.forward, cam.right), kind == Kind.FlashGrenade, kind == Kind.IncendiaryGrenade);
        player.AddRecoil(recoilKick, Random.Range(-recoilYaw, recoilYaw), recoilPermanent);
        audioSrc.PlayOneShot(shotSfx.Next());
        StartReload(); // pull the next one off the belt
    }

    void BuildEffects()
    {
        if (hasLaser)
        {
            laser = new GameObject("Laser").AddComponent<LineRenderer>();
            laser.sharedMaterial = Prims.Unlit(new Color(1f, 0.1f, 0.05f, 0.35f));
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
        }

        bool big = kind == Kind.Shotgun || kind == Kind.Sniper || kind == Kind.RocketLauncher || kind == Kind.Magnum || kind == Kind.Rifle;
        flashLight = new GameObject("MuzzleLight").AddComponent<Light>();
        flashLight.transform.SetParent(muzzle, false);
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.75f, 0.4f);
        flashLight.range = big ? 12f : 8f;
        flashLight.intensity = big ? 6f : 4f;
        flashLight.enabled = false;

        flashMesh = Prims.Make(PrimitiveType.Sphere, muzzle, new Vector3(0f, 0f, big ? 0.06f : 0.03f),
                               big ? new Vector3(0.12f, 0.12f, 0.2f) : new Vector3(0.05f, 0.05f, 0.09f),
                               Prims.Unlit(new Color(1f, 0.85f, 0.4f)), false);
        flashMesh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flashMesh.SetActive(false);
    }

    void BuildAudio()
    {
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.priority = 16; // never lose your own weapon sounds to a horde of groans
        audioSrc.spatialBlend = 0f;

        // Variants (not pitch-shifting one clip) keep repeated shots from sounding machine-gunned.
        if (kind == Kind.Pistol)
        {
            shotSfx = Sfx.PistolShot();
            reloadStartSfx = Sfx.MagOut(1f);
            reloadEndSfx = Sfx.MagIn(1f);
        }
        else if (kind == Kind.Magnum)
        {
            shotSfx = Sfx.MagnumShot();
            reloadStartSfx = Sfx.CylinderOut();
            reloadEndSfx = Sfx.CylinderIn();
        }
        else if (kind == Kind.TMP)
        {
            shotSfx = Sfx.TmpShot();
            reloadStartSfx = Sfx.MagOut(1.1f);
            reloadEndSfx = Sfx.MagIn(1.1f);
        }
        else if (IsThrowable)
        {
            shotSfx = Sfx.Swish();          // the throw
            reloadStartSfx = Sfx.GrenadePin();
            reloadEndSfx = Sfx.GrenadePin();
        }
        else if (kind == Kind.RocketLauncher)
        {
            shotSfx = Sfx.RocketLaunch();
            reloadStartSfx = Sfx.RocketLoad(reloadTime); // timed to the rocket appearing in the tube
            reloadEndSfx = Sfx.RocketArm();
        }
        else if (kind == Kind.BoltThrower)
        {
            shotSfx = Sfx.BoltShot();
            reloadStartSfx = Sfx.BoltCock(reloadTime, false); // timed to the cocking animation
            mineReloadSfx = Sfx.BoltCock(reloadTime, true);
            reloadEndSfx = Sfx.BoltClip();
            unloadSfx = Sfx.BoltUnload();
        }
        else if (kind == Kind.Rifle)
        {
            shotSfx = Sfx.RifleShot();
            reloadStartSfx = Sfx.MagOut(0.95f);
            reloadEndSfx = Sfx.MagIn(0.95f);
        }
        else if (kind == Kind.Sniper)
        {
            shotSfx = Sfx.SniperShot();
            actionSfx = Sfx.Bolt();
            reloadStartSfx = Sfx.MagOut(0.85f);
            reloadEndSfx = Sfx.MagIn(0.85f);
        }
        else
        {
            shotSfx = Sfx.ShotgunShot();
            actionSfx = Sfx.Pump();
            reloadEndSfx = Sfx.ShellIn(); // one per shell
        }
        dryFireSfx = Sfx.DryFire();
        if (hitFleshSfx == null) { hitFleshSfx = Sfx.BulletFlesh(); hitSurfaceSfx = Sfx.BulletSurface(); }
    }

    void OnEnable()
    {
        drawBlend = reloadBlend = 0f;                 // (the model comes back once it's been moved to where drawing starts)
    }

    void OnDisable()
    {
        IsReloading = false;
        if (player)
        {
            player.AimFovOverride = 0f;
            player.AimMoveMultiplier = 1f;
            player.ViewSway = Vector2.zero;
        }
        aimBlend = 0f;
        if (model) model.gameObject.SetActive(false);
        if (laser) laser.enabled = false;
        if (arc) { arc.enabled = false; arcMarker.gameObject.SetActive(false); }
        if (laserDot) laserDot.gameObject.SetActive(false);
        if (flashLight) flashLight.enabled = false;
        if (flashMesh) flashMesh.SetActive(false);
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        if (!initialized) return;
        float dt = Time.deltaTime;
        Transform cam = player.Cam.transform;

        drawBlend = Mathf.MoveTowards(drawBlend, 1f, dt / drawTime);

        // Dashing interrupts a reload.
        if (IsReloading && player.IsDashing) IsReloading = false;

        // Shell-by-shell reload is interrupted by aiming.
        if (IsReloading && reloadPerShell && player.IsAiming && Ammo > 0) IsReloading = false;

        bool wantsAim = player.IsAiming && !IsReloading && drawBlend >= 1f;
        aimBlend = Mathf.MoveTowards(aimBlend, wantsAim ? 1f : 0f, dt / raiseTime);
        bool aimed = wantsAim && aimBlend > 0.95f;

        // ---- Scope: zoom, no movement, sway, bolt dip ----
        if (hasScope)
        {
            if (IsScoped)
            {
                float wheel = GameInput.Scroll;
                if (wheel > 0.01f) zoomLevel = Mathf.Min(zoomLevel + 1, scopeFovs.Length - 1);
                else if (wheel < -0.01f) zoomLevel = Mathf.Max(zoomLevel - 1, 0);
            }
            player.AimFovOverride = aimBlend > 0.5f ? scopeFovs[zoomLevel] : 0f;

            Vector2 sway = Vector2.zero;
            if (IsScoped)
            {
                float st = Time.time * 0.5f;
                sway = new Vector2(Mathf.PerlinNoise(st, 1.7f) - 0.5f, Mathf.PerlinNoise(8.3f, st) - 0.5f) * (2f * scopeSway);
                float cyc = Mathf.InverseLerp(fireInterval * 0.25f, fireInterval * 0.85f, Time.time - lastShot);
                if (kind == Kind.Sniper && cyc > 0f && cyc < 1f) sway.y += Mathf.Sin(cyc * Mathf.PI) * 1.2f; // working the bolt
            }
            player.ViewSway = sway;
        }
        player.AimMoveMultiplier = lockMovementWhenAimed && wantsAim ? 0f : 1f;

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
            if (player.PerfectFocusActive) spread = minSpread; // RE3R perfect-dodge payoff
        }

        // ---- Aim direction with wobble ----
        float t = Time.time * 1.1f;
        Vector2 wob = new Vector2(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(4.7f, t) - 0.5f)
                      * (2f * spread * wobbleAmount);
        aimDir = Quaternion.AngleAxis(wob.x, cam.up) * Quaternion.AngleAxis(-wob.y, cam.right) * cam.forward;

        if (Physics.Raycast(cam.position, aimDir, out RaycastHit hit, 150f, IgnoreRaycastMask, QueryTriggerInteraction.Ignore))
        {
            aimPoint = hit.point;
            aimHit = true;
            if (laserDot)
            {
                laserDot.position = hit.point + hit.normal * 0.005f;
                laserDot.localScale = Vector3.one * (0.015f + hit.distance * 0.0015f);
            }
        }
        else
        {
            aimPoint = cam.position + aimDir * 150f;
            aimHit = false;
        }

        // ---- Fire / reload input ----
        if (player.InputLocked)
        {
            bool trigger = automatic ? GameInput.FireHeld : GameInput.FirePressed;
            if (trigger && aimed && Time.time >= nextFire)
            {
                if (Ammo > 0) Fire(cam);
                else
                {
                    audioSrc.PlayOneShot(dryFireSfx.Next());
                    nextFire = Time.time + (automatic ? 0.4f : 0.25f);
                    StartReload();
                }
            }
            if (GameInput.ReloadPressed)
            {
                if (kind == Kind.BoltThrower && Ammo > 0) SwapBoltType();
                else StartReload();
            }
        }

        UpdateReload();
        // Grenades put in the case while the hand was empty: take one out.
        if (IsThrowable && Ammo == 0 && !IsReloading && reserveAmmo > 0 && Time.time >= nextFire) StartReload();

        // Pump after a shotgun shot
        if (pumpPending && Time.time >= lastShot + fireInterval * 0.35f)
        {
            pumpPending = false;
            audioSrc.PlayOneShot(actionSfx.Next());
        }

        UpdateViewmodel(dt, cam);
        if (pickupFlash > 0f) pickupFlash -= dt;

        UpdateArc(cam, aimBlend > 0.9f && !IsReloading && Ammo > 0);

        // ---- Laser ----
        if (laser)
        {
            bool showLaser = aimBlend > 0.9f && !IsReloading;
            laser.enabled = showLaser;
            laserDot.gameObject.SetActive(showLaser && aimHit);
            if (showLaser)
            {
                laser.SetPosition(0, laserOrigin.position);
                laser.SetPosition(1, aimPoint);
            }
        }

        // ---- Muzzle flash ----
        if (flashTimer > 0f)
        {
            flashTimer -= dt;
            if (flashTimer <= 0f) { flashLight.enabled = false; flashMesh.SetActive(false); }
        }
    }

    /// <summary>Reserve for what's being loaded next (bolt thrower: plain bolts or mines).</summary>
    int CurrentReserve
    {
        get => kind == Kind.BoltThrower && useMines ? mineReserve : reserveAmmo;
        set { if (kind == Kind.BoltThrower && useMines) mineReserve = value; else reserveAmmo = value; }
    }

    /// <summary>Bolt thrower: picked-up bolts go back in the quiver. False when the quiver is full.</summary>
    public bool AddBolts(int n)
    {
        n = Mathf.Min(n, RE4Inventory.RoomFor(this, false));
        if (n <= 0) { RE4Inventory.NoRoom(); return false; }
        if (reserveAmmo >= maxReserveBolts) return false;
        reserveAmmo = Mathf.Min(reserveAmmo + n, maxReserveBolts);
        pickupFlash = 1.2f;
        return true;
    }

    /// <summary>Bolt thrower: unload what's on the rail and load the other kind.</summary>
    void SwapBoltType()
    {
        if (IsReloading) return;
        if ((loadedMine ? reserveAmmo : mineReserve) <= 0) { audioSrc.PlayOneShot(dryFireSfx.Next()); return; }
        if (loadedMine) mineReserve += Ammo; else reserveAmmo += Ammo;
        if (Ammo > 0 && unloadSfx != null) audioSrc.PlayOneShot(unloadSfx.Next());
        Ammo = 0;
        useMines = !loadedMine;
        StartReload();
    }

    void StartReload()
    {
        // Out of the selected bolt type: fall back to the other one.
        if (kind == Kind.BoltThrower && CurrentReserve <= 0 && (useMines ? reserveAmmo : mineReserve) > 0) useMines = !useMines;
        if (IsReloading || Ammo >= magazineSize || CurrentReserve <= 0) return;
        IsReloading = true;
        emptied = Ammo == 0;
        reloadStart = Time.time + (reloadPerShell ? 0.25f : 0f); // short lead-in before the first shell
        var startSfx = kind == Kind.BoltThrower && useMines && mineReloadSfx != null ? mineReloadSfx : reloadStartSfx;
        if (startSfx != null) audioSrc.PlayOneShot(startSfx.Next());
    }

    void UpdateReload()
    {
        if (!IsReloading || Time.time < reloadStart + reloadTime) return;

        if (reloadPerShell)
        {
            if (reserveAmmo <= 0) { IsReloading = false; return; } // sold or dropped halfway through
            Ammo++;
            reserveAmmo--;
            audioSrc.PlayOneShot(reloadEndSfx.Next());
            if (Ammo >= magazineSize || reserveAmmo <= 0) IsReloading = false;
            else reloadStart = Time.time;
        }
        else
        {
            int take = Mathf.Min(magazineSize - Ammo, CurrentReserve);
            Ammo += take;
            CurrentReserve -= take;
            loadedMine = kind == Kind.BoltThrower && useMines;
            IsReloading = false;
            audioSrc.PlayOneShot(reloadEndSfx.Next());
        }
    }

    void UpdateViewmodel(float dt, Transform cam)
    {
        float b = Mathf.SmoothStep(0f, 1f, aimBlend);

        // When aimed, the gun points at the aim point.
        Vector3 aimWorldPos = cam.TransformPoint(aimPos);
        Quaternion aimRot = Quaternion.Inverse(cam.rotation) * Quaternion.LookRotation(aimPoint - aimWorldPos, cam.up);

        Vector3 pos = Vector3.Lerp(lowPos, aimPos, b);
        Quaternion rot = Quaternion.Slerp(lowRot, aimRot, b);

        // Draw (weapon switch): rise from below
        float d = 1f - Mathf.SmoothStep(0f, 1f, drawBlend);
        pos += new Vector3(0f, -0.35f, 0f) * d;
        rot *= Quaternion.Euler(50f * d, 0f, 0f);

        // Sway against look direction
        Vector2 ld = player.LookDelta;
        Vector3 swayTarget = new Vector3(-ld.x, -ld.y, 0f) * (0.0025f * (1f - 0.7f * b));
        swayTarget = Vector3.ClampMagnitude(swayTarget, 0.04f);
        swayPos = Vector3.Lerp(swayPos, swayTarget, 1f - Mathf.Exp(-10f * dt));
        pos += swayPos;

        // Reload pose: held up with its underside turned to the left hand
        reloadBlend = Mathf.MoveTowards(reloadBlend, IsReloading ? 1f : 0f, dt / 0.22f);
        float held = Mathf.SmoothStep(0f, 1f, reloadBlend);
        if (held > 0f)
        {
            float p = IsReloading ? Mathf.Clamp01((Time.time - reloadStart) / reloadTime) : 1f;
            if (reloadPerShell)
            {
                float bob = Mathf.Clamp01(1f - Mathf.Abs(p - 0.62f) / 0.10f) * 0.014f;      // each shell pushes it up a little
                pos += new Vector3(-0.06f, 0.035f + bob, 0.03f) * held;
                rot *= Quaternion.Euler(-14f * held, 12f * held, -42f * held);
            }
            else
            {
                held *= 1f - Mathf.SmoothStep(0f, 1f, (p - 0.76f) / 0.24f);
                float push = Mathf.Clamp01(1f - Mathf.Abs(p - 0.64f) / 0.06f);              // the new one going home
                float up = kind == Kind.Pistol || kind == Kind.Magnum || kind == Kind.TMP ? 0.085f : 0.030f;
                pos += new Vector3(-0.06f, up + 0.012f * push, 0.01f) * held;
                rot *= Quaternion.Euler((-16f - 5f * push) * held, 14f * held, -30f * held);
            }
        }

        // Climbing, or the knife is out: the hands are busy, drop the weapon out of view.
        bool stow = player.Parkour && player.Parkour.HandsBusy || player.Knife && player.Knife.InHand;
        stowBlend = Mathf.MoveTowards(stowBlend, stow ? 1f : 0f, dt * (stow ? 7f : 4f));
        float sb = Mathf.SmoothStep(0f, 1f, stowBlend);
        pos += new Vector3(0.05f, -0.45f, -0.1f) * sb;
        rot *= Quaternion.Euler(60f * sb, 0f, 0f);

        // Wall tuck: pull back and dip instead of clipping through walls
        float reach = aimPos.z + (muzzle ? muzzle.localPosition.z : 0.4f) + 0.05f;
        wallBlend = Mathf.Lerp(wallBlend, Viewmodel.WallAmount(cam, reach), 1f - Mathf.Exp(-12f * dt));
        float w = Mathf.SmoothStep(0f, 1f, wallBlend);
        pos += new Vector3(0.03f, -0.06f, -0.18f) * w;
        rot = Quaternion.Slerp(rot, rot * Quaternion.Euler(35f, -35f, 0f), w);

        // Shot kick
        kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-(kind == Kind.Shotgun || kind == Kind.Magnum ? 9f : 14f) * dt));
        pos += new Vector3(0f, 0.012f, -0.05f) * (kick * modelKick);
        rot *= Quaternion.Euler(-14f * kick * modelKick, 0f, 0f);

        // Pump slide
        if (pump)
        {
            float since = Time.time - lastShot;
            float pp = Mathf.InverseLerp(fireInterval * 0.3f, fireInterval * 0.8f, since);
            float slide = pp > 0f && pp < 1f ? Mathf.Sin(pp * Mathf.PI) : 0f;
            pump.localPosition = pumpRest + new Vector3(0f, 0f, -0.09f * slide);
            pos += new Vector3(0f, 0f, -0.015f * slide);
        }

        if (bowString)
        {
            // String forward (slack) after a shot, drawn back along the rail while cocking.
            float cock = Ammo > 0 ? 1f : IsReloading ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.62f, (Time.time - reloadStart) / reloadTime)) : 0f;
            DrawString(cock);
            bool onRail = Ammo > 0 || (IsReloading && Time.time - reloadStart > reloadTime * 0.75f);
            bool mineShown = Ammo > 0 ? loadedMine : useMines;
            railBolt.gameObject.SetActive(onRail && !mineShown);
            railMine.gameObject.SetActive(onRail && mineShown);
        }

        if (heldGrenade)
        {
            bool inHand = Ammo > 0 || (IsReloading && Time.time - reloadStart > reloadTime * 0.4f);
            heldGrenade.gameObject.SetActive(inHand);
            rightGrip.open = Mathf.MoveTowards(rightGrip.open, inHand ? 0f : 0.8f, dt * 9f);
            // Throw: whip the arm forward and down right after release.
            float since = Time.time - lastShot;
            if (since < 0.35f)
            {
                float throwW = Mathf.Sin(Mathf.Clamp01(since / 0.35f) * Mathf.PI);
                pos += new Vector3(-0.08f, -0.05f, 0.12f) * throwW;
                rot *= Quaternion.Euler(45f * throwW, 0f, 0f);
            }
        }

        if (loadedRocket)
            loadedRocket.gameObject.SetActive(Ammo > 0 || (IsReloading && Time.time - reloadStart > reloadTime * 0.6f));

        UpdateHands();
        MoveParts();
        if (pump) leftGrip.away += pump.localPosition - pumpRest;
        Viewmodel.Apply(model, pos, rot, player.Cam);
        model.gameObject.SetActive(!IsScoped && stowBlend < 0.99f); // looking through the scope / climbing
    }

    // ------------------------------------------------------------------ firing

    void FireBolt(Transform cam)
    {
        Ammo--;
        nextFire = Time.time + fireInterval;
        lastShot = Time.time;
        RE4Target.MakeNoise(transform.position, 8f); // near silent: only zombies right next to you notice

        Vector2 r = Random.insideUnitCircle * spread;
        Vector3 dir = Quaternion.AngleAxis(r.x, cam.up) * Quaternion.AngleAxis(r.y, cam.right) * aimDir;
        RE4Bolt.Launch(this, cam.position, dir, muzzle.position, loadedMine);

        spread = Mathf.Min(spread + shotBloom, maxSpread);
        player.AddRecoil(recoilKick, Random.Range(-recoilYaw, recoilYaw), recoilPermanent);
        kick = 1f;
        audioSrc.PlayOneShot(shotSfx.Next());

        // Re-cock straight away if there's anything to load.
        StartReload();
    }

    void FireRocket(Transform cam)
    {
        Ammo--;
        nextFire = Time.time + fireInterval;
        lastShot = Time.time;
        RE4Target.MakeNoise(transform.position, 60f);

        Vector2 r = Random.insideUnitCircle * spread;
        Vector3 dir = Quaternion.AngleAxis(r.x, cam.up) * Quaternion.AngleAxis(r.y, cam.right) * aimDir;
        RE4Rocket.Launch(this, cam.position, dir, muzzle.position + muzzle.forward * 0.25f);

        spread = Mathf.Min(spread + shotBloom, maxSpread);
        player.AddRecoil(recoilKick, Random.Range(-recoilYaw, recoilYaw), recoilPermanent);
        kick = 1f;
        flashTimer = 0.1f;
        flashLight.enabled = true;
        flashMesh.SetActive(true);
        audioSrc.PlayOneShot(shotSfx.Next());
    }

    void Fire(Transform cam)
    {
        if (kind == Kind.BoltThrower) { FireBolt(cam); return; }
        if (kind == Kind.RocketLauncher) { FireRocket(cam); return; }
        if (IsThrowable) { FireGrenade(cam); return; }
        Ammo--;
        nextFire = Time.time + fireInterval;
        lastShot = Time.time;
        fired++;
        RE4Target.MakeNoise(transform.position, kind == Kind.Sniper || kind == Kind.Rifle ? 70f : kind == Kind.Magnum ? 60f : 45f); // every zombie in earshot comes to look
        pumpPending = actionSfx != null;

        // Per-target pellet tally so a shotgun blast is resolved as one hit.
        var tally = shotTally;
        tally.Clear();
        Vector3? fleshHit = null, surfaceHit = null;

        for (int i = 0; i < pellets; i++)
        {
            // Random point inside the reticle circle (centered on the aim point).
            Vector2 r = Random.insideUnitCircle * spread;
            Vector3 dir = Quaternion.AngleAxis(r.x, cam.up) * Quaternion.AngleAxis(r.y, cam.right) * aimDir;

            // Walk along the ray: pass through up to pierceTargets enemies, stop at the first wall/object.
            int nHits = Physics.RaycastNonAlloc(cam.position, dir, shotHits, range, IgnoreRaycastMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(shotHits, 0, nHits, HitDistance);
            var pierced = shotPierced;
            pierced.Clear();
            float sparkSize = pellets > 1 ? 0.05f : 0.08f;
            for (int h = 0; h < nHits; h++)
            {
                var hit = shotHits[h];
                hit.collider.TryGetComponent<TargetHitbox>(out var box);
                if (box && box.owner)
                {
                    float fall = Mathf.Lerp(1f, falloffMinMultiplier, Mathf.InverseLerp(falloffStart, falloffEnd, hit.distance));
                    float pelletDmg = (box.isHead ? headDamage : bodyDamage) * fall;
                    if (!box.owner.IsAlive)
                    {
                        box.owner.HitLimb(box, pelletDmg, dir, hit.point); // corpses can be dismembered too
                        // ragdolled corpse: shove the limb that was hit, let the bullet carry on
                        if (hit.rigidbody && !hit.rigidbody.isKinematic)
                            hit.rigidbody.AddForceAtPosition(dir * impactForce * 2f, hit.point, ForceMode.Impulse);
                        continue;
                    }
                    if (!pierced.Add(box.owner)) continue; // already hit this enemy (head+body)
                    box.owner.HitLimb(box, pelletDmg, dir, hit.point); // enough damage to one limb shoots it off (ZombieGore)
                    tally.TryGetValue(box.owner, out var e);
                    e.dmg += pelletDmg;
                    e.count++;
                    e.head |= box.isHead;
                    e.leg |= box.isLeg;
                    e.dist = hit.distance;
                    tally[box.owner] = e;
                    SpawnSpark(hit.point, new Color(0.6f, 0.05f, 0.05f), sparkSize);
                    if (!fleshHit.HasValue) fleshHit = hit.point;
                    if (pierced.Count >= pierceTargets) break;
                }
                else
                {
                    SpawnDecal(hit);
                    if (hit.rigidbody && !hit.rigidbody.isKinematic)
                        hit.rigidbody.AddForceAtPosition(dir * impactForce, hit.point, ForceMode.Impulse);
                    SpawnSpark(hit.point, new Color(1f, 0.85f, 0.5f), sparkSize);
                    if (!surfaceHit.HasValue) surfaceHit = hit.point;
                    break;
                }
            }
        }

        Vector3 flatFwd = cam.forward;
        foreach (var kv in tally)
        {
            RE4Target tgt = kv.Key;
            var e = kv.Value;
            int dmg;
            if (pellets == 1 && (e.dmg < 1f || chipDamage.ContainsKey(tgt)))
            {
                // Weak single bullets: bank the fraction so every bullet counts (0.5 + 0.5 = 1 HP)
                chipDamage.TryGetValue(tgt, out float carry);
                carry += e.dmg;
                dmg = Mathf.FloorToInt(carry);
                carry -= dmg;
                if (chipDamage.Count > 64) chipDamage.Clear(); // pooled/dead zombies; small leftovers don't matter
                if (carry > 0.001f) chipDamage[tgt] = carry; else chipDamage.Remove(tgt);
            }
            else dmg = Mathf.Max(1, Mathf.RoundToInt(e.dmg));

            if (knockdownPellets > 0 && e.count >= knockdownPellets && e.dist <= knockdownRange)
                tgt.Knockdown(flatFwd, dmg, 1.2f); // point-blank: blown off their feet
            else
            {
                tgt.TakeHit(dmg, e.head, flatFwd, RE4Target.HitType.Bullet, e.leg && !e.head);
                if (staggerPellets > 0 && e.count >= staggerPellets) tgt.HeavyStagger(flatFwd); // wide open
            }
        }

        spread = Mathf.Min(spread + shotBloom, maxSpread);
        player.AddRecoil(recoilKick, Random.Range(-recoilYaw, recoilYaw), recoilPermanent);
        kick = 1f;

        flashTimer = kind == Kind.Shotgun ? 0.07f : kind == Kind.TMP ? 0.035f : 0.05f;
        flashLight.enabled = true;
        flashMesh.SetActive(true);
        flashMesh.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        audioSrc.PlayOneShot(shotSfx.Next());
        // One impact sound per shot (not per pellet), at the first thing hit.
        if (fleshHit.HasValue) Sfx.PlayAt(hitFleshSfx.Next(), fleshHit.Value);
        else if (surfaceHit.HasValue) Sfx.PlayAt(hitSurfaceSfx.Next(), surfaceHit.Value);
    }

    static void SpawnDecal(RaycastHit hit)
    {
        var d = Prims.Make(PrimitiveType.Cube, null, hit.point + hit.normal * 0.003f, new Vector3(0.05f, 0.05f, 0.004f),
                           Prims.Unlit(new Color(0.05f, 0.05f, 0.05f, 0.9f)), false,
                           Quaternion.LookRotation(hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        d.name = "BulletHole";
        d.transform.SetParent(hit.collider.transform, true);
        decals.Enqueue(d);
        while (decals.Count > 80)
        {
            var old = decals.Dequeue();
            if (old) Destroy(old);
        }
    }

    static void SpawnSpark(Vector3 pos, Color c, float size)
    {
        var s = Prims.Make(PrimitiveType.Sphere, null, pos, Vector3.one * size, Prims.Unlit(c), false);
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
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(thickness - d)));
            }
        tex.Apply();
        return tex;
    }

    void OnGUI()
    {
        if (!initialized) return;
        if (!ringTex) ringTex = MakeRing(256, 3f);
        if (!dotTex) dotTex = MakeRing(32, 16f);

        Camera cam = player.Cam;

        if (IsScoped && !IsReloading)
        {
            DrawScope();
        }
        // Reticle (only when aimed)
        else if (aimBlend > 0.95f && !IsReloading && !IsThrowable) // grenades: the arc is the reticle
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

        // Ammo + weapon name
        bool busy = IsReloading && !reloadPerShell;
        RE4Hud.Weapon(displayName + (IsReloading && reloadPerShell ? "  ·  loading" : ""),
                      busy ? (kind == Kind.BoltThrower ? "COCKING" : "RELOADING") : Ammo.ToString(),
                      busy ? "" : (kind == Kind.BoltThrower ? CurrentReserve : reserveAmmo).ToString(), Ammo == 0 && !IsReloading);
        if (kind == Kind.BoltThrower)
        {
            float s = RE4Hud.Scale, right = Screen.width - 44f * s, y = Screen.height - 162f * s;
            bool mineNow = Ammo > 0 ? loadedMine : useMines;
            RE4Hud.Text(new Rect(right - 500f * s, y, 500f * s, 24f * s),
                        $"{(mineNow ? "MINE BOLT" : "BOLT")}  ·  bolts {reserveAmmo} · mines {mineReserve}  ·  [{KeyBindings.Label(GameAction.Reload)}] swap",
                        16f, mineNow ? RE4Hud.Alarm : RE4Hud.Dim, TextAnchor.UpperRight);
            if (pickupFlash > 0f)
                RE4Hud.Text(new Rect(right - 300f * s, y - 28f * s, 300f * s, 24f * s), "+1 bolt", 16f, new Color(0.6f, 1f, 0.6f, Mathf.Clamp01(pickupFlash)), TextAnchor.UpperRight);
        }
        GUI.color = Color.white;

        RE4Hud.Controls(player.InputLocked);
    }

    static Texture2D MakeScopeMask(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float c = (size - 1) * 0.5f, r = c * 0.97f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                float edge = Mathf.Clamp01((d - (r - size * 0.04f)) / (size * 0.04f)); // dark vignette at the rim
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, d >= r ? 1f : edge * edge));
            }
        tex.Apply();
        return tex;
    }

    void DrawScope()
    {
        if (!scopeTex) scopeTex = MakeScopeMask(512);
        float w = Screen.width, h = Screen.height;
        float size = Mathf.Min(w, h) * 0.96f;
        float x0 = (w - size) * 0.5f, y0 = (h - size) * 0.5f;
        var white = Texture2D.whiteTexture;

        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, x0 + 1f, h), white);
        GUI.DrawTexture(new Rect(x0 + size - 1f, 0f, w - x0 - size + 1f, h), white);
        GUI.DrawTexture(new Rect(0f, 0f, w, y0 + 1f), white);
        GUI.DrawTexture(new Rect(0f, y0 + size - 1f, w, h - y0 - size + 1f), white);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(x0, y0, size, size), scopeTex);

        // Crosshair: thick outer posts, thin center lines
        float cx = w * 0.5f, cy = h * 0.5f, half = size * 0.5f, gap = size * 0.12f;
        GUI.color = new Color(0f, 0f, 0f, 0.9f);
        GUI.DrawTexture(new Rect(cx - half, cy - 0.75f, half * 2f, 1.5f), white);
        GUI.DrawTexture(new Rect(cx - 0.75f, cy - half, 1.5f, half * 2f), white);
        GUI.DrawTexture(new Rect(cx - half, cy - 3f, half - gap, 6f), white);
        GUI.DrawTexture(new Rect(cx + gap, cy - 3f, half - gap, 6f), white);
        GUI.DrawTexture(new Rect(cx - 3f, cy + gap, 6f, half - gap), white);

        // Spread ring (shrinks to nothing when steady)
        float px = Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(player.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * h * 0.5f;
        if (px > 4f)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.6f);
            GUI.DrawTexture(new Rect(cx - px, cy - px, px * 2f, px * 2f), ringTex);
        }
        GUI.color = new Color(1f, 0.2f, 0.1f);
        GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), dotTex);
        GUI.color = new Color(1f, 1f, 1f, 0.7f);
        RE4Hud.Text(new Rect(x0 + size - 200f, y0 + size - 60f, 160f, 30f), $"x{Mathf.RoundToInt(70f / scopeFovs[zoomLevel])}  (wheel)", 15f, RE4Hud.Dim);
        GUI.color = Color.white;
    }

    void OnDestroy()
    {
        if (laser) Destroy(laser.gameObject);
        if (laserDot) Destroy(laserDot.gameObject);
        if (arc) Destroy(arc.gameObject);
        if (arcMarker) Destroy(arcMarker.gameObject);
    }
}
