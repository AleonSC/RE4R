using System.Collections;
using UnityEngine;

/// <summary>
/// Wearing the Stormglass suit. Claimed from its stand at the top of the spire (<see cref="RE4SuitStand"/>), where it
/// builds itself round you; from then on the Suit key calls it down out of the sky. While it's worn a tap disarms it or arms
/// it again, and holding the key sends it away.
/// <para>
/// In it you walk, take off with Jump and fly where you look: Crouch goes down and lands, Sprint is a boost. Fire throws
/// lightning that jumps from one zombie to the next, holding Aim gathers a strike out of the sky, and Melee is a shock all
/// round you, or a dive to the ground from higher up. All of it draws on a charge that comes back by itself.
/// Falls don't hurt, hits hurt less, and the walls round the city no longer hold you.
/// </para>
/// <para>
/// Disarmed, the helmet folds back and the plates of the arms and legs run up under the shoulders and the belt: only the
/// chest and the belt stay on, and you're yourself again, with your weapons, your hook and everything else you do on foot
/// (<see cref="RE4Player.Suited"/> is false). Arming it works anywhere, whatever you're hanging from, and keeps your speed.
/// </para>
/// Added automatically by RE4Player, which hands over moving (<see cref="Drive"/>) while it's worn.
/// </summary>
[RequireComponent(typeof(RE4Player))]
public class RE4Suit : MonoBehaviour
{
    [Header("Flight (m/s)")]
    public float walkSpeed = 4.5f;
    public float runSpeed = 10f, flySpeed = 17f, boostSpeed = 42f, diveSpeed = 55f;
    [Header("Charge (0-100)")]
    public float recharge = 13f;
    public float boltCost = 2.5f, strikeCost = 30f, shockCost = 20f;
    [Header("Attacks")]
    public float boltRate = 6f;
    public int boltDamage = 4;
    public float boltRange = 90f, strikeTime = 0.8f;
    [Range(0f, 1f), Tooltip("Share of a hit that gets through.")]
    public float damageTaken = 0.3f;
    [Range(0f, 1f), Tooltip("The same while it's disarmed.")]
    public float damageTakenDisarmed = 0.6f;

    // On: in full. Disarming, Disarmed, Arming: see above. RE4Player.Suited (the suit does the moving) in all but Off and Disarmed.
    enum Phase { Off, Claiming, Calling, On, Disarming, Disarmed, Arming }
    Phase phase;
    const float DisarmTime = 0.8f, ArmTime = 0.6f, HoldTime = 0.5f;
    const float LetGoAt = 0.62f;              // how far folded back (0-1) before you're on your own again
    float away;                               // the helmet and limbs: 0 on, 1 folded back
    bool pressing;                            // the Suit key is down, and will count when it's let go or held long enough
    float pressedAt;
    Vector3 lastAt, went;                     // how fast you're really going, whatever is moving you
    bool claimed, flying, diving, inside;     // inside: looking out of the helmet
    float charge = 100f, usedAt, airSince, diveFrom, diveSince, landedAt = -10f;
    Vector3 vel;

    RE4Player player;
    CharacterController cc;
    RE4SuitFigure figure;
    readonly Transform[] arms = new Transform[2];
    RE4WeaponSwitcher weapons;
    RE4Flashlight torch;
    RE4ClimbBody climbBody;

    // Camera
    float viewBack, shake, orbitShare;
    Vector3 orbitAt;
    Quaternion orbitLook = Quaternion.identity;

    // Pose
    RE4SuitFigure.Doing pose;
    float stride, hold, spread, aimLeft, aimRight, raise, recoil, power = 1f;
    Vector3 aimAt;

    // Attacks
    RE4Target marked;
    Vector3 markedAt, strikeAt;
    bool strikeOk;
    float nextBolt, strike, nextShock, boostedAt = -10f, limitUntil, skipHintUntil;
    int side;
    bool boosting;
    Transform mark;
    Material markMat;
    readonly System.Collections.Generic.List<RE4Target> struck = new System.Collections.Generic.List<RE4Target>();

    AudioSource wind, buzz;
    Sfx.Bank spark, bigSpark, plate, boost, step, thunder;
    AudioClip wake, sleep, foldUp, foldOut;

    public bool Flying => phase != Phase.Off && flying;
    /// <summary>It's on you, armed or not.</summary>
    public bool Worn => phase != Phase.Off;
    /// <summary>On you, but the helmet, arms and legs are folded back and you move as if it weren't there.</summary>
    public bool Disarmed => phase == Phase.Disarmed;
    static Color Storm => RE4SuitFigure.Storm;
    const int Solid = ~(1 << 2);

    void Awake()
    {
        player = GetComponent<RE4Player>();
        cc = GetComponent<CharacterController>();
    }

    void EnsureSounds()
    {
        if (wind) return;
        AudioSource Loop(AudioClip c)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = c; a.loop = true; a.playOnAwake = false; a.spatialBlend = 0f; a.volume = 0f; a.priority = 30;
            return a;
        }
        wind = Loop(Sfx.SuitFlight());
        buzz = Loop(Sfx.StormCharge());
        spark = Sfx.Spark();
        bigSpark = Sfx.Spark(true);
        plate = Sfx.PlateLock();
        boost = Sfx.SuitBoost();
        step = Sfx.SuitStep();
        thunder = Sfx.Thunder();
        wake = Sfx.SuitWake();
        sleep = Sfx.SuitSleep();
        foldUp = Sfx.SuitFold(false);
        foldOut = Sfx.SuitFold(true);
    }

    // ------------------------------------------------------------------ On and off

    void PutOn(RE4SuitFigure f)
    {
        StopAllCoroutines();        // (it may still be on its way off)
        EnsureSounds();
        if (!torch) torch = player.Cam.GetComponent<RE4Flashlight>();
        if (!weapons) weapons = player.Cam.GetComponent<RE4WeaponSwitcher>();
        if (!climbBody) climbBody = GetComponent<RE4ClimbBody>();
        if (climbBody) { climbBody.enabled = false; climbBody.gauntlets = null; }
        if (f) figure = f;
        if (!figure) figure = RE4SuitFigure.Create();
        if (!arms[0])
            for (int i = 0; i < 2; i++) arms[i] = RE4SuitFigure.ArmAlone(player.Cam.transform, i);
        foreach (var a in arms) { RE4SuitFigure.SlideAlone(a, 0f, 0f); a.gameObject.SetActive(false); }
        figure.gameObject.SetActive(true);
        figure.Unfold();
        figure.Show(true);
        player.Suited = true;
        charge = 100f;
        strike = shake = 0f;
        diving = boosting = pressing = false;
        away = 0f;
        marked = null;
        wind.volume = buzz.volume = 0f;
        wind.Play();
        buzz.Play();
        if (torch) torch.from = figure.Head;
        RE4CityBlock.OpenSky(true);
    }

    /// <summary>Step onto the stand: the suit that hangs there builds itself round you.</summary>
    public void Claim(RE4SuitStand stand, RE4SuitFigure hanging)
    {
        if (phase != Phase.Off) return;
        claimed = true;
        PutOn(hanging);
        phase = Phase.Claiming;
        StartCoroutine(Claiming(stand));
    }

    /// <summary>Call it down out of the sky, wherever you are.</summary>
    void Call()
    {
        Vector3 v = cc.enabled ? cc.velocity : Vector3.zero;
        PutOn(null);
        phase = Phase.Calling;
        vel = Vector3.ClampMagnitude(v, 20f);
        flying = !cc.isGrounded;
        StartCoroutine(Calling());
    }

    /// <summary>Send it away and carry on as you were.</summary>
    void TakeOff()
    {
        if (!RE4CityBlock.InsideWalls(transform.position, 1.5f)) { RE4AmmoBox.ShowNotice("Not out here. Fly back over the wall first"); return; }
        bool armed = player.Suited;
        Vector3 v = vel;
        Lose();
        if (armed) player.LeaveSuit(Vector3.ClampMagnitude(v, 12f));
    }

    /// <summary>It's gone, at once (sent away, or you went down in it).</summary>
    public void Lose()
    {
        if (phase == Phase.Off) return;
        StopAllCoroutines();
        Release();
        RE4CityBlock.OpenSky(false);
        Sfx.Play2D(sleep, 0.8f);
        figure.Show(true);
        figure.ShowUnder(false);
        RE4SuitFigure.Power(1f);
        StartCoroutine(Leaving());
        figure.Unfold();
    }

    /// <summary>Everything the suit had hold of is yours again. (Disarmed, most of it was already.)</summary>
    void Release()
    {
        bool armed = player.Suited;
        phase = Phase.Off;
        flying = diving = boosting = pressing = false;
        orbitShare = strike = viewBack = 0f;
        vel = Vector3.zero;
        if (armed) player.LeaveSuit(Vector3.zero);
        LetGo();
    }

    /// <summary>Hands, eyes and ears back to normal; the weapon comes out again.</summary>
    void LetGo()
    {
        foreach (var a in arms) if (a) a.gameObject.SetActive(false);
        if (wind) { wind.Stop(); buzz.Stop(); }
        if (mark) mark.gameObject.SetActive(false);
        if (torch) torch.from = null;
        if (climbBody) { climbBody.gauntlets = null; climbBody.enabled = true; }
        if (figure) figure.Trails(false);
        if (!player.BuildMode) { GameInput.Suppressed = false; if (weapons) weapons.Holstered = false; }
    }

    /// <summary>What gets through of a hit.</summary>
    public int Absorb(int damage)
    {
        if (phase == Phase.Claiming || damage <= 0) return 0;
        if (phase == Phase.Disarmed) { Sfx.Play2D(spark.Next(), 0.4f); return Mathf.Max(1, Mathf.RoundToInt(damage * damageTakenDisarmed)); }
        shake = Mathf.Max(shake, 0.4f);
        Crackle(3);
        return Mathf.Max(1, Mathf.RoundToInt(damage * damageTaken));
    }

    void OnDisable()
    {
        if (phase == Phase.Off) return;
        StopAllCoroutines();
        if (player && cc && player.Cam) Release();
        phase = Phase.Off;
        GameInput.Suppressed = false;
        RE4CityBlock.OpenSky(false);
        if (figure) figure.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ Disarming and arming

    /// <summary>
    /// The Suit key. Nothing on: it's called at once. Worn: let go of it soon and the suit folds back or closes again; keep
    /// it down and it's sent away.
    /// </summary>
    void Key()
    {
        if (KeyBindings.Pressed(GameAction.Suit))
        {
            if (!claimed) RE4AmmoBox.ShowNotice("The Stormglass suit is at the top of the spire");
            else if (phase == Phase.Off) { if (!player.ActionLocked) Call(); }
            else if (phase != Phase.Claiming && phase != Phase.Calling) { pressing = true; pressedAt = Time.time; }
        }
        if (!pressing) return;
        if (!KeyBindings.Held(GameAction.Suit))
        {
            pressing = false;
            if (phase == Phase.On || phase == Phase.Arming) Disarm();
            else if (!player.ActionLocked) Arm();
        }
        else if (Time.time - pressedAt >= HoldTime) { pressing = false; TakeOff(); }
    }

    /// <summary>Fold back the helmet, arms and legs. Out beyond the walls only with something under your feet.</summary>
    void Disarm()
    {
        if (diving) return;
        if (!RE4CityBlock.InsideWalls(transform.position, 1.5f) && (flying || !cc.isGrounded)) { RE4AmmoBox.ShowNotice("Not out here. Land on something first"); return; }
        phase = Phase.Disarming;
        strike = aimLeft = aimRight = recoil = 0f;
        boosting = false;
        marked = null;
        ShowMark(false, Vector3.up);
        Sfx.Play2D(foldUp, 0.8f);
        Crackle(4);
    }

    /// <summary>It's folded back far enough: down to you now, going the way you were.</summary>
    void OnYourOwn()
    {
        phase = Phase.Disarmed;
        Vector3 v = flying ? vel : new Vector3(vel.x, 0f, vel.z);
        flying = false;
        shake = viewBack = 0f;
        vel = Vector3.zero;
        lastAt = transform.position;
        went = v;
        player.LeaveSuit(Vector3.ClampMagnitude(v, 16f));
        LetGo();
        RE4SuitFigure.Power(0.55f);
    }

    /// <summary>Close it round you again, wherever you are: you let go of whatever you're holding on to, and keep your speed.</summary>
    void Arm()
    {
        bool own = phase == Phase.Disarmed;
        phase = Phase.Arming;
        Sfx.Play2D(foldOut, 0.8f);
        if (!own) return;                     // changed your mind halfway: it never let go of you
        if (player.Parkour) player.Parkour.ResetState();
        cc.enabled = true;
        MakeRoom();
        player.Suited = true;
        vel = Vector3.ClampMagnitude(went, 45f);
        flying = !Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 0.45f, Solid, QueryTriggerInteraction.Ignore) || vel.y > 1f;
        diving = boosting = false;
        airSince = Time.time;
        strike = shake = viewBack = hold = spread = 0f;
        pose = default;
        wind.volume = buzz.volume = 0f;
        wind.Play();
        buzz.Play();
        if (torch) torch.from = figure.Head;
        if (climbBody && !inside) climbBody.enabled = false;
        for (int i = 0; i < 2; i++) { arms[i].localPosition = new Vector3(i == 0 ? -0.36f : 0.36f, -0.6f, 0.1f); arms[i].localRotation = Quaternion.Euler(-40f, 0f, 0f); }
    }

    /// <summary>Halfway over a ledge or through a window you may be in no place to stand: step out to the nearest that is.</summary>
    void MakeRoom()
    {
        bool Free(Vector3 at) => !Physics.CheckCapsule(at + Vector3.up * (cc.radius + 0.05f), at + Vector3.up * (cc.height - cc.radius), cc.radius * 0.9f, Solid, QueryTriggerInteraction.Ignore);
        Vector3 at = transform.position;
        if (Free(at)) return;
        for (float d = 0.2f; d < 1.3f; d += 0.2f)
            foreach (var way in new[] { Vector3.up, -transform.forward, Vector3.up - transform.forward, transform.right, -transform.right, transform.forward, Vector3.up + transform.forward, Vector3.down })
            {
                if (!Free(at + way * d)) continue;
                cc.enabled = false;
                transform.position = at + way * d;
                cc.enabled = true;
                return;
            }
    }

    /// <summary>When each plate goes, as shares of the whole: the helmet and the gloves first, the thighs last.</summary>
    float FoldOf(int i, float all)
    {
        float from = i >= figure.HelmetFrom ? 0f : i >= 16 ? 0.05f : i >= 14 ? 0.16f : i >= 12 ? 0.3f : i >= 4 ? 0.6f : i >= 2 ? 0.44f : 0.28f;
        float time = i >= figure.HelmetFrom ? 0.34f : i >= 12 ? 0.29f : 0.34f;
        return Mathf.Clamp01((all - from - (i % 2) * 0.03f) / time);
    }

    void FoldPlates(float dt)
    {
        float was = away;
        away = Mathf.MoveTowards(away, phase == Phase.Arming ? 0f : 1f, dt / (phase == Phase.Arming ? ArmTime : DisarmTime));
        if (was == away && phase != Phase.Arming) return;
        for (int i = 0; i < figure.VanesFrom; i++)
        {
            if (!figure.Folds(i)) continue;
            float a = FoldOf(i, was), b = FoldOf(i, away);
            figure.Fold(i, b);
            if (a == b || b > 0f && b < 1f) continue;
            // Home, or stowed
            Vector3 at = figure.plates[i].t.position;
            if (i % 2 == 0) Sfx.Play2D(plate.Next(), 0.4f);
            if (phase != Phase.Disarmed && !onYou) for (int k = 0; k < 2; k++) RE4Lightning.Strike(at, at + Random.onUnitSphere * 0.3f, 0.04f, 0.12f, Storm);
            if (phase != Phase.Disarmed) shake = Mathf.Max(shake, 0.1f);
        }
        if (inside && phase != Phase.Disarmed)
        {
            // Your own hands come out of the gauntlets as they slide off them
            const float start = 0.16f;
            for (int i = 0; i < 2; i++) RE4SuitFigure.SlideAlone(arms[i], (away - start - i * 0.03f) / 0.3f, (away - 0.32f - i * 0.03f) / 0.25f);
            if (climbBody) { climbBody.gauntlets = arms; climbBody.enabled = away > start; }
        }
        if (phase == Phase.Arming && away <= 0f)
        {
            phase = Phase.On;
            if (climbBody) { climbBody.enabled = false; climbBody.gauntlets = null; }
            Sfx.Play2D(bigSpark.Next(), 0.35f);
            RE4Lightning.Ring(figure.Chest.position, Vector3.up, 2.6f, 0.4f, Storm);
            Crackle(4);
        }
    }

    /// <summary>
    /// Where your body is, from <see cref="RE4ClimbBody"/> once it has placed your limbs: what's left on you of the suit goes
    /// along. Leaning back from the hips to the shoulders, or rolling head over heels with you.
    /// </summary>
    public void Wear(Vector3 hips, Vector3 fwd, float roll)
    {
        if (!onYou) return;
        const float below = 0.19f;                              // the shoulders, seen from the eyes
        Vector3 eye = player.Cam.transform.position, up = Vector3.up, right = Vector3.Cross(up, fwd), to = eye - hips;
        // To look down at yourself you put your head forward: the chest gets out of the way of the belt
        float behind = Mathf.Lerp(0.14f, 0.215f, Mathf.InverseLerp(0.4f, 0.95f, Vector3.Dot(player.Cam.transform.forward, -to.normalized)));
        if (roll != 0f) up = Quaternion.AngleAxis(roll, right) * up;
        else if (to.sqrMagnitude > 0.06f)
            up = Quaternion.AngleAxis(-Mathf.Asin(behind / to.magnitude) * Mathf.Rad2Deg, right) * to.normalized;
        fwd = Vector3.Cross(right, up).normalized;
        figure.Wear(eye - up * below - fwd * behind, up, fwd);
        figure.Settle();
    }
    bool onYou;                               // looking out of it: only the chest and the belt are shown, where you'd see them

    /// <summary>Beyond the walls and coming down: at the first storeys, or faster than you'd care to land.</summary>
    bool Astray() => !player.BuildMode && !RE4CityBlock.InsideWalls(transform.position, 0f) && (transform.position.y < 4f || !player.IsGrounded && went.y < -11f);

    // ------------------------------------------------------------------ Putting it on

    static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    /// <summary>Where plate i is on its way round you: a ring for each height, turning.</summary>
    Vector3 Whirl(int i, Vector3 centre, float turn, float radius, out Quaternion q)
    {
        float a = i * 137.5f + turn * (1f + 0.25f * Mathf.Sin(i * 1.7f)), h = Mathf.Lerp(-0.2f, 2.3f, (i * 0.618f) % 1f);
        q = Quaternion.Euler(turn * 0.7f + i * 40f, a, turn * 0.4f);
        return centre + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (radius * (0.85f + 0.3f * ((i * 0.37f) % 1f))) + Vector3.up * h;
    }

    void Lock(int i, bool loud = true)
    {
        figure.Loose(i, Vector3.zero, Quaternion.identity, 1f);
        Vector3 at = figure.Home(i);
        if (loud) Sfx.Play2D(plate.Next(), 0.55f);
        for (int k = 0; k < 3; k++) RE4Lightning.Strike(at, at + Random.onUnitSphere * 0.4f, 0.05f, 0.14f, Storm);
        RE4Lightning.Flash(at, 4f, 1.6f, 0.15f, Storm);
        shake = Mathf.Max(shake, 0.12f);
    }

    IEnumerator Claiming(RE4SuitStand stand)
    {
        const float rise = 1.3f, whirl = 1.9f, eachPlate = 0.15f, flight = 0.34f, close = 0.8f, open = 0.9f, settle = 1.3f;
        int body = figure.HelmetFrom, helmet = figure.HelmetFrom, vanes = figure.VanesFrom, n = figure.plates.Count;
        float tLock = rise + whirl, tHelmet = tLock + body * eachPlate + flight, tVanes = tHelmet + close, tEnd = tVanes + open, total = tEnd + settle;

        Vector3 from = transform.position, top = stand.Top, up = top + Vector3.up * 0.55f;
        Quaternion facing = stand.transform.rotation;
        float yaw0 = Mathf.DeltaAngle(facing.eulerAngles.y, player.CamPivot.eulerAngles.y);
        cc.enabled = false;
        flying = false;
        vel = Vector3.zero;
        figure.ShowUnder(false);
        figure.transform.SetPositionAndRotation(up, facing);
        hold = spread = 0f;
        power = 0f;
        inside = false;
        skipHintUntil = Time.time + 4f;
        Sfx.Play2D(bigSpark.Next(), 0.7f);

        var locked = new bool[n];
        float t = 0f, turn = 0f, nextBoltAt = rise, shownAt = 0.35f;
        bool shown = false, closed = false, opened = false, landed = false;
        while (t < total)
        {
            float dt = Time.deltaTime;
            if (t > 1f && player.InputLocked && !player.BuildMode && KeyBindings.Pressed(GameAction.Jump)) break;     // seen it
            t += dt;

            // You: up off the floor, then down again at the end
            float down = Ease((t - tEnd) / (settle * 0.6f));
            Vector3 at = Vector3.Lerp(from, up, Ease(t / rise)) + Vector3.up * (0.35f * Mathf.Sin(Mathf.Clamp01(t / rise) * Mathf.PI));
            if (down > 0f) at = Vector3.Lerp(up, top, down);
            transform.position = at;
            figure.transform.position = t < rise ? Vector3.Lerp(from, up, Ease(t / rise)) : at;
            if (!shown && t > shownAt) { shown = true; figure.Dress(true); figure.ShowUnder(true); }
            hold = Mathf.MoveTowards(hold, t > rise * 0.6f && t < tEnd ? 1f : 0f, dt * 2f);
            pose.body = facing;
            pose.flying = down < 0.5f ? 0.55f : 0f;
            pose.fast = pose.step = pose.slam = pose.aimLeft = pose.aimRight = pose.raise = pose.lookPitch = 0f;
            pose.hold = hold;
            spread = Mathf.MoveTowards(spread, opened ? (t > tEnd ? 0.35f : 1f) : 0f, dt * 2.6f);
            pose.spread = spread;
            figure.Pose(pose, 1f - Mathf.Exp(-9f * dt), Time.time);

            // The plates: off the stand, round and round, faster and faster, then home one after another
            float w = Mathf.Clamp01((t - rise * 0.4f) / (rise * 0.9f)), speed = Mathf.Lerp(40f, 420f, Ease((t - rise) / (whirl + 1f)));
            turn += speed * dt;
            for (int i = 0; i < n; i++)
            {
                if (locked[i]) continue;
                float due = i < body ? tLock + i * eachPlate : i < vanes ? tHelmet + close * 0.25f : tHelmet + (i - vanes) * 0.09f;
                Vector3 p = Whirl(i, up, turn, 1.45f, out var q);
                if (w < 1f)
                {
                    RE4SuitStand.Drift(figure, i, up, facing, 1f + 0.6f * w);
                    var pt = figure.plates[i].t;
                    Vector3 mid = pt.TransformPoint(figure.plates[i].middle);
                    figure.Loose(i, Vector3.Lerp(mid, p, Ease(w)), Quaternion.Slerp(pt.rotation, q, Ease(w)), 0f);
                    continue;
                }
                if (i >= body && i < vanes)                 // the helmet waits either side of your head
                {
                    float k = i == body ? -1f : 1f, wait = Ease((t - tHelmet + 0.6f) / 0.6f);
                    p = Vector3.Lerp(p, figure.Home(i) + facing * new Vector3(k * 0.5f, 0.1f, 0f), wait);
                    q = Quaternion.Slerp(q, figure.Head.rotation, wait);
                }
                float fit = (t - due) / (i < body ? flight : 0.22f);
                if (fit >= 1f) { locked[i] = true; Lock(i, i < body && i % 2 == 0 || i == body + 1); continue; }
                figure.Loose(i, p, q, fit <= 0f ? 0f : fit * fit * fit * (4f - 3f * fit));
            }

            // Lightning off the ceiling finds the plates, then you
            if (t > nextBoltAt && t < tVanes)
            {
                nextBoltAt = t + Mathf.Lerp(0.3f, 0.1f, (t - rise) / (tVanes - rise)) * Random.Range(0.6f, 1.4f);
                Vector2 r = Random.insideUnitCircle.normalized * 2.6f;
                Vector3 ceiling = top + new Vector3(r.x, RE4SuitStand.Ceiling, r.y);
                int i = Random.Range(0, n);
                RE4Lightning.Strike(ceiling, figure.plates[i].t.TransformPoint(figure.plates[i].middle), 0.16f, 0.2f, Storm, 1);
                RE4Lightning.Flash(up + Vector3.up, 11f, 1.6f, 0.2f, Storm);
                Sfx.Play2D(spark.Next(), 0.5f);
            }
            if (!closed && locked[body] && locked[body + 1])
            {
                closed = true;
                Sfx.Play2D(wake, 1f);
                Crackle(8);
                shake = Mathf.Max(shake, 0.5f);
            }
            if (closed) power = Mathf.MoveTowards(power, opened && t < tEnd ? 2.2f : 1f, dt * 2.5f);
            if (!opened && t > tVanes)
            {
                opened = true;
                Vector3 mid = figure.Chest.position;
                RE4Lightning.Strike(top + Vector3.up * RE4SuitStand.Ceiling, mid, 0.7f, 0.5f, Storm, 4);
                RE4Lightning.Flash(mid, 18f, 5f, 0.6f, Storm);
                RE4Lightning.Ring(mid, Vector3.up, 6f, 0.9f, Storm);
                Crackle(12);
                Sfx.Play2D(thunder.Next(), 0.9f);
                shake = 1f;
            }
            if (!landed && down >= 1f) { landed = true; Sfx.Play2D(step.Next(), 1f); shake = Mathf.Max(shake, 0.3f); RE4Lightning.Ring(top + Vector3.up * 0.03f, Vector3.up, 2.2f, 0.5f, Storm); }

            // The camera backs out of your head, goes round from your feet up, and comes in behind you
            float u = Mathf.Clamp01((t - 0.2f) / (tEnd - 0.2f)), angle = yaw0 + 180f + Mathf.Lerp(0f, Mathf.DeltaAngle(yaw0 + 180f, 0f) + 330f, u * u * (3f - 2f * u) * 0.55f + u * 0.45f);
            float height = Mathf.Lerp(0.35f, 1.75f, Ease((t - tLock + 0.4f) / (tHelmet - tLock))), back = Mathf.Lerp(3.3f, 2.3f, Ease((t - tLock) / (tVanes - tLock)));
            if (opened) back = Mathf.Lerp(back, 3.5f, Ease((t - tVanes) / 0.5f));
            Vector3 look = figure.transform.position + Vector3.up * Mathf.Lerp(0.95f, 1.45f, Ease((t - tLock) / (tHelmet - tLock)));
            orbitAt = look + facing * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward * back) + Vector3.up * (height - 1f);
            orbitLook = Quaternion.LookRotation(look - orbitAt);
            orbitShare = Mathf.Min(Ease((t - 0.1f) / 1.1f), 1f - Ease((t - tEnd) / settle));
            yield return null;
        }

        for (int i = 0; i < n; i++) figure.Loose(i, Vector3.zero, Quaternion.identity, 1f);
        figure.ShowUnder(true);
        transform.position = top + Vector3.up * 0.02f;
        orbitShare = 0f;
        hold = 0f;
        power = 1f;
        viewBack = 1f;
        cc.enabled = true;
        landedAt = Time.time;
        phase = Phase.On;
        RE4Hud.ShowControls();
    }

    IEnumerator Calling()
    {
        const float flight = 0.5f, gap = 0.018f;
        int n = figure.plates.Count;
        figure.ShowUnder(true);
        figure.Dress(true);
        figure.transform.SetPositionAndRotation(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        hold = spread = 0f;
        power = 0f;
        Vector3 head = transform.position + Vector3.up * 1.6f;
        float roof = Physics.Raycast(head, Vector3.up, out var hit, 70f, Solid, QueryTriggerInteraction.Ignore) ? hit.distance : 70f;
        RE4Lightning.Strike(head + Vector3.up * roof, head, 0.8f, 0.4f, Storm, 3);
        RE4Lightning.Flash(head, 20f, 4f, 0.5f, Storm);
        Sfx.Play2D(thunder.Next(), 0.7f);
        Sfx.Play2D(wake, 0.7f);
        shake = 0.6f;
        var way = new Vector3[n];
        for (int i = 0; i < n; i++) { way[i] = Random.onUnitSphere * Random.Range(2.6f, 4f); way[i].y = Mathf.Abs(way[i].y); }
        var locked = new bool[n];
        float t = 0f, total = flight + n * gap;
        while (t < total)
        {
            t += Time.deltaTime;
            for (int i = 0; i < n; i++)
            {
                if (locked[i]) continue;
                float fit = Mathf.Clamp01((t - i * gap) / flight);
                Vector3 at = figure.transform.position + Vector3.up + Quaternion.Euler(0f, 200f * fit, 0f) * way[i];
                if (fit >= 1f) { locked[i] = true; Lock(i, i % 4 == 0); continue; }
                figure.Loose(i, at, Quaternion.Euler(i * 50f, i * 90f + 400f * fit, 0f), fit * fit * fit);
            }
            power = Mathf.Clamp01(t / total);
            yield return null;
        }
        power = 1f;
        RE4Lightning.Ring(figure.Chest.position, Vector3.up, 4f, 0.5f, Storm);
        phase = Phase.On;
    }

    /// <summary>The empty plates fly apart and are gone.</summary>
    IEnumerator Leaving()
    {
        const float life = 0.55f;
        int n = figure.plates.Count;
        var at = new Vector3[n];
        var turn = new Quaternion[n];
        var way = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            var p = figure.plates[i];           // (folded back, perhaps)
            at[i] = p.t.TransformPoint(p.middle);
            turn[i] = p.t.rotation;
            way[i] = (at[i] - figure.Chest.position + Random.insideUnitSphere * 0.4f + Vector3.up * 0.5f).normalized * Random.Range(1.8f, 3.4f);
        }
        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            float k = t / life;
            for (int i = 0; i < n; i++) figure.Loose(i, at[i] + way[i] * (1f - (1f - k) * (1f - k)), turn[i] * Quaternion.Euler(300f * k, 200f * k, 0f), 0f, Mathf.Max(0.01f, 1f - k));
            yield return null;
        }
        for (int i = 0; i < n; i++) figure.Loose(i, Vector3.zero, Quaternion.identity, 1f);
        figure.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ Moving

    /// <summary>One step of walking or flying. Called by RE4Player instead of its own.</summary>
    public void Drive(Vector2 move, float dt)
    {
        if (phase == Phase.Claiming || !cc.enabled || dt <= 0f) return;
        if (phase == Phase.Disarming && flying) { Fall(dt); return; }
        bool input = player.InputLocked && !player.BuildMode && phase != Phase.Disarming;
        bool up = input && GameInput.Jump, down = input && GameInput.CrouchRaw, fast = input && GameInput.Sprint;
        Quaternion look = player.CamPivot.rotation;
        Vector3 fwd = look * Vector3.forward, right = transform.right, before = transform.position;
        boosting = false;

        if (diving)
        {
            vel = Vector3.Lerp(vel, Vector3.down * diveSpeed + transform.forward * 5f, 1f - Mathf.Exp(-7f * dt));
            cc.Move(vel * dt);
            if (cc.isGrounded || (cc.collisionFlags & CollisionFlags.Below) != 0) Slam();
            else if (Time.time > diveSince + 6f) diving = false;
        }
        else if (flying)
        {
            Vector3 wish = Vector3.ClampMagnitude(fwd * move.y + right * move.x + Vector3.up * ((up ? 1f : 0f) - (down ? 1f : 0f)), 1f);
            boosting = fast && move.y > 0.1f;
            float speed = boosting ? boostSpeed : flySpeed;
            if (boosting && Time.time > boostedAt + 1.2f)
            {
                Sfx.Play2D(boost.Next(), 0.8f);
                RE4Lightning.Ring(figure.Chest.position, -fwd, 3f, 0.45f, new Color(Storm.r, Storm.g, Storm.b, 0.6f));
                shake = Mathf.Max(shake, 0.35f);
            }
            if (boosting) boostedAt = Time.time;
            vel = Vector3.Lerp(vel, wish * speed, 1f - Mathf.Exp(-(wish.sqrMagnitude < 0.01f ? 3f : boosting ? 2.4f : 3.6f) * dt));
            if (phase == Phase.Arming && vel.y < 0f && !down) vel.y *= Mathf.Exp(-4f * dt);       // it catches you
            Limits(dt);
            cc.Move(vel * dt);
            var hit = cc.collisionFlags;
            if (hit != CollisionFlags.None)
            {
                Vector3 went = (transform.position - before) / dt;
                float lost = (vel - went).magnitude;
                if (lost > 18f) { shake = Mathf.Max(shake, Mathf.Clamp01(lost / 40f)); Sfx.Play2D(bigSpark.Next(), 0.5f); Crackle(4); }
                vel = Vector3.ClampMagnitude(went, vel.magnitude);
            }
            // Down on something: walk, unless you're skimming over it
            if (cc.isGrounded && !up && (down || new Vector3(vel.x, 0f, vel.z).magnitude < flySpeed + 1f)) Land(1f);
            Ram();
        }
        else
        {
            Vector3 flat = transform.forward * move.y + right * move.x;
            Vector3 plan = Vector3.Lerp(new Vector3(vel.x, 0f, vel.z), flat * (fast ? runSpeed : walkSpeed), 1f - Mathf.Exp(-9f * dt));
            vel = plan + Vector3.down * 4f;
            if (up)
            {
                flying = true;
                vel = plan + Vector3.up * 12f;
                Vector3 feet = transform.position;
                RE4Lightning.Ring(feet + Vector3.up * 0.05f, Vector3.up, 3.2f, 0.5f, Storm);
                Sfx.Play2D(boost.Next(), 0.55f);
                Crackle(4);
            }
            cc.Move(vel * dt);
            if (cc.isGrounded) airSince = Time.time;
            else if (!flying && Time.time > airSince + 0.15f) { flying = true; vel.y = -2f; }       // walked off an edge

            float went = new Vector3(transform.position.x - before.x, 0f, transform.position.z - before.z).magnitude;
            float was = stride;
            stride += went * (fast ? 1.75f : 2.3f);
            pose.step = Mathf.MoveTowards(pose.step, Mathf.Clamp01(went / dt / (fast ? 7f : 4f)), dt * 6f);
            if (!flying && Mathf.FloorToInt(was / Mathf.PI) != Mathf.FloorToInt(stride / Mathf.PI)) Sfx.Play2D(step.Next(), fast ? 0.75f : 0.5f);
        }
    }

    /// <summary>In the air with the suit folding back: it no longer holds you up, and lets you down to a speed you can manage.</summary>
    void Fall(float dt)
    {
        Vector3 flat = new Vector3(vel.x, 0f, vel.z);
        flat = Vector3.MoveTowards(flat, Vector3.ClampMagnitude(flat, 11f), 60f * dt);
        vel = flat + Vector3.up * (Mathf.Min(vel.y, 12f) + player.gravity * dt);
        Vector3 before = transform.position;
        cc.Move(vel * dt);
        if (cc.collisionFlags != CollisionFlags.None) vel = Vector3.ClampMagnitude((transform.position - before) / dt, vel.magnitude);
        if (cc.isGrounded) Land(0.7f);
    }

    void Land(float hard)
    {
        flying = false;
        airSince = landedAt = Time.time;
        Sfx.Play2D(step.Next(), hard);
        shake = Mathf.Max(shake, 0.15f * hard);
        vel.y = -4f;
    }

    /// <summary>Held over the city: turned back at the edge, and at the top of the sky.</summary>
    void Limits(float dt)
    {
        Vector3 out_ = transform.position - RE4CityBlock.P(RE4CityBlock.Width * 0.5f, RE4CityBlock.Depth * 0.5f);
        out_.y = 0f;
        float over = out_.magnitude - RE4CityBlock.SkyRadius;
        if (over > 0f)
        {
            Vector3 n = out_.normalized;
            float away = Vector3.Dot(vel, n);
            if (away > -4f) vel -= n * (away + 4f) * Mathf.Min(1f, dt * 5f + over * 0.02f);
            limitUntil = Time.time + 1.5f;
        }
        float high = transform.position.y - RE4CityBlock.SkyTop;
        if (high > 0f) { vel.y = Mathf.Min(vel.y, -high); limitUntil = Time.time + 1.5f; }
    }

    /// <summary>Zombies in the way of someone flying this fast.</summary>
    void Ram()
    {
        float speed = vel.magnitude;
        if (speed < 14f) return;
        Vector3 mid = transform.position + Vector3.up * 0.9f + vel * 0.05f;
        struck.Clear();
        foreach (var t in RE4Target.All)
            if (t && t.IsAlive && !t.Ragdolled && (t.transform.position + Vector3.up * 0.9f - mid).sqrMagnitude < 1.9f * 1.9f) struck.Add(t);
        foreach (var t in struck)
        {
            t.DropKick(vel * 0.32f + Vector3.up * 3f, speed > flySpeed + 4f ? 9 : 4, bowl: true);
            RE4Lightning.Strike(mid, t.HeadPoint, 0.12f, 0.15f, Storm);
            Sfx.PlayAt(bigSpark.Next(), t.transform.position, 0.6f, 4f);
            shake = Mathf.Max(shake, 0.3f);
        }
    }

    // ------------------------------------------------------------------ Every frame

    void Update()
    {
        if (RE4PauseMenu.IsPaused || RE4Inventory.IsOpen) { pressing = false; return; }
        bool input = player.InputLocked && !player.BuildMode;
        if (input) Key(); else pressing = false;
        if (phase == Phase.Off) return;
        if (phase != Phase.Claiming && Time.time > usedAt + 0.5f) charge = Mathf.Min(100f, charge + recharge * Time.deltaTime);
        if (phase == Phase.Disarmed)
        {
            if (Astray()) Arm(); else return;
        }

        // Both hands are taken: no weapons, no hook, no case. (Set every frame: the map editor sets it too.)
        if (!player.BuildMode)
        {
            GameInput.Suppressed = true;
            if (weapons) weapons.Holstered = true;
        }
        if (phase != Phase.On) return;
        if (input && KeyBindings.Pressed(GameAction.Guard)) inside = !inside;
        Attack(input);
    }

    bool Spend(float cost)
    {
        if (charge < cost) { if (usedAt < Time.time - 0.3f) Sfx.Play2D(spark.Next(), 0.25f); usedAt = Time.time; return false; }
        charge -= cost;
        usedAt = Time.time;
        return true;
    }

    /// <summary>Where the crosshair is: from the camera, but starting level with you, so nothing behind you gets in the way.</summary>
    Ray Sight()
    {
        var cam = player.Cam.transform;
        float skip = Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up * 1.4f - cam.position, cam.forward)) + 0.5f;
        return new Ray(cam.position + cam.forward * skip, cam.forward);
    }

    void Attack(bool input)
    {
        Ray sight = Sight();
        FindMark(sight);
        Vector3 far = Physics.Raycast(sight, out var hit, 160f, Solid, QueryTriggerInteraction.Ignore) ? hit.point : sight.GetPoint(160f);
        bool solid = hit.collider;
        float dt = Time.deltaTime;
        aimLeft = Mathf.MoveTowards(aimLeft, 0f, dt * 2.2f);
        aimRight = Mathf.MoveTowards(aimRight, 0f, dt * 2.2f);
        recoil = Mathf.MoveTowards(recoil, 0f, dt * 6f);
        bool gather = input && KeyBindings.Held(GameAction.Aim) && !diving;

        // Lightning from the hands
        if (input && !gather && !diving && !player.JustLockedCursor && KeyBindings.Held(GameAction.Fire) && Time.time >= nextBolt)
        {
            nextBolt = Time.time + 1f / boltRate;
            if (Spend(boltCost)) Bolt(marked ? markedAt : far, marked, solid && !marked, hit.normal);
        }

        // The strike: gathered while Aim is held, let go when it's released
        if (gather)
        {
            strikeOk = solid && hit.distance < 130f;
            if (strikeOk) strikeAt = hit.point;
            if (charge >= strikeCost || strike > 0f) strike = Mathf.MoveTowards(strike, 1f, dt / strikeTime);
            else if (KeyBindings.Pressed(GameAction.Aim)) Spend(strikeCost);
            if (Random.value < dt * (6f + 16f * strike))
                RE4Lightning.Strike(HandAt(1), HandAt(1) + Random.onUnitSphere * (0.25f + 0.5f * strike), 0.05f, 0.1f, Storm);
        }
        else if (strike > 0f)
        {
            if (strike >= 1f && strikeOk && input && Spend(strikeCost)) SkyStrike(strikeAt);
            strike = 0f;
        }
        raise = Mathf.MoveTowards(raise, gather && strike > 0f ? 1f : 0f, dt * 6f);
        ShowMark(gather && strike > 0f && strikeOk, hit.normal);

        // A shock all round, or down onto them from above
        if (input && KeyBindings.Pressed(GameAction.Melee) && !diving && Time.time > nextShock)
        {
            float below = Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var ground, 300f, Solid, QueryTriggerInteraction.Ignore) ? ground.distance - 0.5f : 0f;
            if (!cc.isGrounded && below > 4f)
            {
                if (Spend(shockCost)) { flying = diving = true; diveFrom = transform.position.y; diveSince = Time.time; Sfx.Play2D(boost.Next(), 1f); }
            }
            else if (Spend(shockCost)) { nextShock = Time.time + 0.9f; Shock(0f); }
        }
    }

    Vector3 HandAt(int i) => (inside ? arms[i].TransformPoint(new Vector3(0f, -0.4f, 0f)) : figure.Hand(i).TransformPoint(new Vector3(0f, -0.12f, 0f)));

    /// <summary>The zombie nearest the crosshair, if it's close enough to it and in the open.</summary>
    void FindMark(Ray sight)
    {
        marked = null;
        float best = 1f;
        Vector3 eye = transform.position + Vector3.up * 1.6f;
        foreach (var t in RE4Target.All)
        {
            if (!t || !t.IsAlive) continue;
            Vector3 at = Vector3.Lerp(t.transform.position, t.HeadPoint, 0.72f), to = at - sight.origin;
            float d = to.magnitude;
            if (d > boltRange || d < 0.01f) continue;
            float off = Vector3.Angle(sight.direction, to), allowed = Mathf.Max(2.6f, Mathf.Atan(1.1f / d) * Mathf.Rad2Deg);
            if (off / allowed >= best || RE4Target.Occluded(eye, at)) continue;
            best = off / allowed;
            marked = t;
            markedAt = at;
        }
    }

    void Bolt(Vector3 at, RE4Target target, bool wall, Vector3 normal)
    {
        side = 1 - side;
        aimAt = at;
        if (side == 0) aimLeft = 1.6f; else aimRight = 1.6f;
        recoil = 1f;
        Vector3 from = HandAt(side);
        RE4Lightning.Strike(from, at, 0.24f, 0.16f, Storm, 1, 0.05f);
        RE4Lightning.Flash(target ? at : from, 9f, 2f, 0.12f, Storm);
        Sfx.Play2D(spark.Next(), 0.6f);
        shake = Mathf.Max(shake, 0.08f);
        RE4Target.MakeNoise(at, 30f);
        if (!target)
        {
            if (!wall) return;
            Sfx.PlayAt(spark.Next(), at, 0.7f, 3f);
            for (int i = 0; i < 3; i++) RE4Lightning.Strike(at, at + (normal + Random.onUnitSphere * 0.9f).normalized * Random.Range(0.4f, 1.1f), 0.06f, 0.16f, Storm);
            return;
        }

        // It jumps on to whoever stands nearest, a little weaker each time
        struck.Clear();
        int damage = boltDamage;
        Vector3 last = at, dir = (at - from).normalized;
        while (target)
        {
            struck.Add(target);
            target.TakeHit(damage, false, dir);
            Sfx.PlayAt(bigSpark.Next(), last, 0.5f, 3f);
            damage--;
            if (damage < 1) break;
            RE4Target next = null;
            float near = 7f * 7f;
            foreach (var t in RE4Target.All)
            {
                if (!t || !t.IsAlive || struck.Contains(t)) continue;
                float d = (t.HeadPoint - last).sqrMagnitude;
                if (d < near && !RE4Target.Occluded(last + Vector3.up * 0.3f, t.HeadPoint)) { near = d; next = t; }
            }
            target = next;
            if (!next) break;
            Vector3 to = Vector3.Lerp(next.transform.position, next.HeadPoint, 0.72f);
            RE4Lightning.Strike(last, to, 0.14f, 0.2f, Storm);
            dir = (to - last).normalized;
            last = to;
        }
    }

    void SkyStrike(Vector3 at)
    {
        float roof = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.up, out var hit, 120f, Solid, QueryTriggerInteraction.Ignore) ? hit.distance : 120f;
        Vector3 from = at + Vector3.up * roof;
        if (roof > 100f) from += new Vector3(Random.Range(-14f, 14f), 0f, Random.Range(-14f, 14f));
        for (int i = 0; i < 3; i++) RE4Lightning.Strike(from + Random.insideUnitSphere * 2f, at, 1.1f - 0.3f * i, 0.45f + 0.1f * i, Storm, i == 0 ? 5 : 1);
        RE4Lightning.Flash(at + Vector3.up * 2f, 30f, 7f, 0.6f, Storm);
        RE4Lightning.Ring(at + Vector3.up * 0.1f, Vector3.up, 7.5f, 0.7f, Storm);
        Sfx.Play2D(thunder.Next(), 0.85f);
        shake = Mathf.Max(shake, Mathf.Clamp(1.2f - Vector3.Distance(at, transform.position) / 60f, 0.3f, 1f));
        RE4Explosion.Detonate(at + Vector3.up * 0.4f, new RE4Explosion.Settings
        {
            radius = 7f, knockdownRadius = 5f, maxDamage = 16f, minDamage = 5f, selfDamage = 0, selfRadius = 0f, force = 16f, noise = 60f, fxScale = 1.1f, storm = true,
        }, null);
    }

    /// <summary>Everyone round you off their feet. <paramref name="fall"/>: from how far up you came down (0–1).</summary>
    void Shock(float fall)
    {
        Vector3 at = transform.position + Vector3.up * 0.3f;
        float r = Mathf.Lerp(6.5f, 10f, fall);
        struck.Clear();
        foreach (var t in RE4Target.All)
            if (t && t.IsAlive && struck.Count < 10 && (t.transform.position - at).sqrMagnitude < r * r) struck.Add(t);
        foreach (var t in struck) RE4Lightning.Strike(at + Vector3.up * 0.7f, t.HeadPoint, 0.16f, 0.25f, Storm);
        for (int i = 0; i < 7; i++)
        {
            Vector3 o = Quaternion.Euler(0f, i * 51f + Random.Range(-15f, 15f), 0f) * Vector3.forward;
            RE4Lightning.Strike(at, at + o * r * Random.Range(0.5f, 0.9f) - Vector3.up * 0.2f, 0.12f, 0.3f, Storm);
        }
        RE4Lightning.Ring(at - Vector3.up * 0.2f, Vector3.up, r, 0.6f, Storm);
        RE4Lightning.Flash(at + Vector3.up, 20f, 5f, 0.4f, Storm);
        Sfx.Play2D(bigSpark.Next(), 1f);
        if (fall > 0f) Sfx.Play2D(thunder.Next(), 0.4f + 0.5f * fall);
        shake = Mathf.Max(shake, 0.5f + 0.5f * fall);
        RE4Explosion.Detonate(at, new RE4Explosion.Settings
        {
            radius = r, knockdownRadius = r, maxDamage = Mathf.Lerp(9f, 18f, fall), minDamage = Mathf.Lerp(3f, 6f, fall),
            selfDamage = 0, selfRadius = 0f, force = Mathf.Lerp(9f, 18f, fall), noise = 45f, fxScale = 0.6f + 0.5f * fall, storm = true,
        }, null);
    }

    void Slam()
    {
        diving = false;
        Land(1f);
        vel = Vector3.down * 4f;
        nextShock = Time.time + 0.6f;
        Shock(Mathf.InverseLerp(3f, 35f, diveFrom - transform.position.y) * 0.8f + 0.2f);
    }

    /// <summary>Little arcs over the plates.</summary>
    void Crackle(int n)
    {
        for (int i = 0; i < n; i++)
        {
            var a = figure.plates[Random.Range(0, figure.plates.Count)];
            Vector3 at = a.t.TransformPoint(a.middle);
            RE4Lightning.Strike(at, at + Random.onUnitSphere * Random.Range(0.25f, 0.6f), 0.05f, 0.16f, Storm);
        }
    }

    void ShowMark(bool on, Vector3 normal)
    {
        if (!mark)
        {
            if (!on) return;
            markMat = RE4Surfaces.Glow(RE4Lightning.RingTexture(), Storm);
            mark = Prims.Make(PrimitiveType.Quad, null, Vector3.zero, Vector3.one, markMat, false).transform;
            mark.name = "StrikeMark";
            RE4Surfaces.NoShadows(mark.GetComponent<Renderer>());
        }
        if (mark.gameObject.activeSelf != on) mark.gameObject.SetActive(on);
        if (!on) return;
        mark.position = strikeAt + normal * 0.06f;
        mark.rotation = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up);
        mark.localScale = Vector3.one * Mathf.Lerp(20f, 13f, Ease(strike));
        float beat = strike >= 1f ? 0.75f + 0.25f * Mathf.Sin(Time.time * 18f) : 0.25f + 0.35f * strike;
        markMat.color = new Color(Storm.r, Storm.g, Storm.b, beat);
    }

    // ------------------------------------------------------------------ Looks

    void LateUpdate()
    {
        if (phase == Phase.Off) return;
        float dt = Time.deltaTime;
        if (phase >= Phase.Disarming && !player.BuildMode) FoldPlates(dt);
        if (phase == Phase.Disarmed)
        {
            if (dt > 0f)
            {
                Vector3 v = (transform.position - lastAt) / dt;
                if (v.sqrMagnitude < 90f * 90f) went = Vector3.Lerp(went, v, 1f - Mathf.Exp(-25f * dt));      // (further: put somewhere else)
                lastAt = transform.position;
            }
            onYou = !player.BuildMode;
            if (onYou) figure.ShowTorso(); else figure.Show(false);
            if (!climbBody) Wear(transform.position + Vector3.up * 0.95f, transform.forward, 0f);
            return;
        }
        shake = Mathf.MoveTowards(shake, 0f, dt * 1.7f);
        RE4SuitFigure.Power(power * (0.9f + 0.1f * Mathf.Sin(Time.time * 3f)) + 0.6f * recoil + strike);
        if (phase != Phase.Claiming) PoseFigure(dt);
        PlaceCamera(dt);
        if (onYou) { if (!climbBody || !climbBody.enabled) Wear(transform.position + Vector3.up * 0.97f - transform.forward * 0.11f, transform.forward, 0f); }
        else figure.Settle();
        if (phase == Phase.Disarming && away >= LetGoAt && player.Cam.transform.localPosition.magnitude < 0.3f && !player.BuildMode) { OnYourOwn(); return; }

        float speed = vel.magnitude, rush = Mathf.Clamp01(speed / boostSpeed);
        bool loud = phase != Phase.Claiming && phase != Phase.Disarming && flying && !RE4PauseMenu.IsPaused;
        wind.volume = Mathf.MoveTowards(wind.volume, loud ? 0.3f + 0.7f * rush : 0f, dt * 2f);
        wind.pitch = Mathf.Lerp(0.75f, 1.5f, rush);
        buzz.volume = Mathf.MoveTowards(buzz.volume, strike > 0f ? 0.3f + 0.6f * strike : 0f, dt * 5f);
        buzz.pitch = 0.7f + 0.9f * strike;
        figure.Trails(phase == Phase.On && !inside && flying && speed > flySpeed + 3f);
        if (phase == Phase.On && !inside && Random.value < dt * (0.7f + 3f * rush)) Crackle(1);
    }

    void PoseFigure(float dt)
    {
        float speed = vel.magnitude, k = 1f - Mathf.Exp(-9f * dt);
        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        float fast = flying && !diving ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 30f, speed)) : 0f;
        Quaternion body = yaw;
        if (flying && !diving && speed > 0.5f)
        {
            // Lean the way you're going: a little to hover along, flat out at speed
            Vector3 way = vel / speed, ahead = yaw * Vector3.forward;
            if (way.y < -0.75f) way = (way + ahead * 0.5f).normalized;
            float back = Mathf.Clamp01(-Vector3.Dot(way, ahead)), lean = Mathf.Lerp(0.02f * speed, 0.9f, fast) * (1f - 0.6f * back);
            body = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, way, Mathf.Clamp01(lean))) * yaw;
            body = Quaternion.AngleAxis(-Mathf.Clamp(player.LookDelta.x / Mathf.Max(dt, 1e-3f) * 0.22f, -50f, 50f) * fast, way) * body;
        }
        pose.body = body;
        pose.flying = Mathf.MoveTowards(pose.flying, flying ? 1f : 0f, dt * 5f);
        pose.fast = fast;
        pose.stride = stride;
        if (flying) pose.step = Mathf.MoveTowards(pose.step, 0f, dt * 6f);
        spread = Mathf.MoveTowards(spread, flying ? 1f : boosting ? 0.6f : 0.12f, dt * 3.5f);
        pose.spread = spread;
        pose.hold = hold = Mathf.MoveTowards(hold, 0f, dt * 3f);
        pose.slam = Mathf.MoveTowards(pose.slam, diving ? 1f : Time.time < landedAt + 0.35f && nextShock > Time.time ? 1f : 0f, dt * 6f);
        pose.aim = aimAt;
        pose.aimLeft = Mathf.Clamp01(aimLeft * 2f);
        pose.aimRight = Mathf.Clamp01(aimRight * 2f) * (1f - raise);
        pose.raise = raise;
        float p = player.CamPivot.eulerAngles.x;
        pose.lookPitch = p > 180f ? p - 360f : p;
        figure.transform.position = transform.position;
        figure.Pose(pose, k, Time.time);
    }

    void PlaceCamera(float dt)
    {
        var cam = player.Cam.transform;
        var pivot = player.CamPivot;
        float rush = Mathf.InverseLerp(flySpeed, boostSpeed, vel.magnitude);

        // Behind the right shoulder, a little further off at speed; or in the helmet. Never through a wall.
        bool out_ = !inside || phase == Phase.Claiming || phase == Phase.Calling;
        if (phase == Phase.Disarming) viewBack = Mathf.Min(viewBack, 1f - Mathf.Clamp01((away - 0.12f) / 0.42f));      // into your head as it opens
        else viewBack = Mathf.MoveTowards(viewBack, out_ ? 1f : 0f, dt * (phase == Phase.Arming ? 2.4f : 3.5f));
        float k = Ease(viewBack);
        Vector3 wish = new Vector3(0.62f, 0.32f, -3.5f - 1.3f * rush) * k, world = pivot.rotation * wish;
        float len = world.magnitude, room = len;
        if (len > 0.05f && Physics.SphereCast(pivot.position, 0.22f, world / len, out var hit, len, Solid, QueryTriggerInteraction.Ignore)) room = hit.distance;
        Vector3 local = len > 0.05f ? wish * (room / len) : wish;
        cam.localPosition = room < len - 0.02f ? local : Vector3.Lerp(cam.localPosition, local, 1f - Mathf.Exp(-(phase == Phase.On ? 18f : phase == Phase.Disarming ? 30f : 9f) * dt));
        float s = shake * shake, t = Time.time * 31f;
        cam.localRotation = Quaternion.Euler((Mathf.PerlinNoise(t, 0f) - 0.5f) * 5f * s, (Mathf.PerlinNoise(0f, t) - 0.5f) * 5f * s, (Mathf.PerlinNoise(t, t) - 0.5f) * 6f * s);
        if (orbitShare > 0f)
        {
            cam.position = Vector3.Lerp(cam.position, orbitAt, orbitShare);
            cam.rotation = Quaternion.Slerp(cam.rotation, orbitLook * cam.localRotation, orbitShare);
        }
        float fov = Mathf.Lerp(player.hipFov, 88f, rush) - 8f * strike;
        player.Cam.fieldOfView = Mathf.Lerp(player.Cam.fieldOfView, fov, 1f - Mathf.Exp(-7f * dt));

        // From inside you see your hands, not your back
        bool near = cam.localPosition.magnitude < 0.7f && orbitShare < 0.02f && phase != Phase.Claiming;
        onYou = near && phase != Phase.On;
        if (onYou) figure.ShowTorso(); else figure.Show(true, near);
        near &= inside && phase != Phase.Calling;
        for (int i = 0; i < 2; i++)
        {
            if (arms[i].gameObject.activeSelf != near) arms[i].gameObject.SetActive(near);
            if (!near) continue;
            float s1 = i == 0 ? -1f : 1f, aim = Mathf.Clamp01((i == 0 ? aimLeft : aimRight) * 2f), high = i == 1 ? raise : 0f, bob = Mathf.Sin(Time.time * 1.7f + i) * 0.006f;
            if (pose.step > 0.01f && !flying) bob += Mathf.Sin(stride + i * Mathf.PI) * 0.02f * pose.step;
            Vector3 at = Vector3.Lerp(new Vector3(s1 * 0.36f, -0.36f, 0.24f), new Vector3(s1 * 0.25f, -0.2f, 0.34f - 0.07f * recoil), aim);
            Quaternion q = Quaternion.Slerp(Quaternion.Euler(-52f, s1 * -12f, 0f), Quaternion.Euler(-86f, s1 * -7f, 0f), aim);
            at = Vector3.Lerp(at, new Vector3(0.3f, -0.05f, 0.42f), high);
            q = Quaternion.Slerp(q, Quaternion.Euler(-160f, 0f, 14f), high);
            if (phase != Phase.On)
            {
                // Held up in front of you while the gauntlets slide off, or on
                Vector3 elbow = new Vector3(s1 * 0.25f, -0.33f, 0.24f), along = new Vector3(s1 * -0.115f, 0.115f, 0.215f).normalized, back = new Vector3(s1 * 0.35f, 0.9f, -0.35f);
                Vector3 r = Vector3.ProjectOnPlane(back, along).normalized * s1;
                at = elbow;
                q = Quaternion.LookRotation(Vector3.Cross(r, -along), -along);
            }
            float ease = 1f - Mathf.Exp(-16f * dt);
            arms[i].localPosition = Vector3.Lerp(arms[i].localPosition, at + Vector3.up * bob, ease);
            arms[i].localRotation = Quaternion.Slerp(arms[i].localRotation, q, ease);
        }
    }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (phase == Phase.Off || RE4PauseMenu.IsPaused || player.BuildMode || RE4Inventory.IsOpen) return;
        float s = RE4Hud.Scale, cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        var violet = new Color(0.8f, 0.76f, 1f);
        float held = pressing ? (Time.time - pressedAt) / HoldTime : 0f;
        if (held > 0.25f)
        {
            RE4Hud.Bar(new Rect(cx - 60f * s, cy + 84f * s, 120f * s, 4f * s), held, violet);
            RE4Hud.Text(new Rect(cx - 200f * s, cy + 92f * s, 400f * s, 22f * s), "Sending the suit away", 14f, RE4Hud.Dim, TextAnchor.UpperCenter);
        }
        if (phase == Phase.Disarmed)
        {
            // One line over the barricades and the knife, bottom left
            float x = 44f * s, line = Screen.height - 144f * s;
            RE4Hud.Bar(new Rect(x, line + 8f * s, 24f * s, 4f * s), charge / 100f, violet);
            RE4Hud.Text(new Rect(x + 34f * s, line - 2f * s, 420f * s, 24f * s), $"SUIT  {KeyBindings.Label(GameAction.Suit)} arm · hold to send away", 13f, RE4Hud.Dim, TextAnchor.MiddleLeft);
            return;
        }
        if (phase == Phase.Claiming)
        {
            // Bars top and bottom, like a film
            float bar = Screen.height * 0.1f * Mathf.Clamp01(orbitShare * 1.3f);
            RE4Hud.Fill(new Rect(0f, 0f, Screen.width, bar), Color.black);
            RE4Hud.Fill(new Rect(0f, Screen.height - bar, Screen.width, bar), Color.black);
            if (Time.time < skipHintUntil)
                RE4Hud.Text(new Rect(0f, Screen.height - bar, Screen.width - 40f * s, bar), KeyBindings.Label(GameAction.Jump) + "  skip", 16f, RE4Hud.Dim, TextAnchor.MiddleRight);
            return;
        }
        RE4Hud.Controls(player.InputLocked, Keys());
        RE4Hud.Weapon("Stormglass", Mathf.RoundToInt(charge).ToString(), "%", charge < 15f);
        float right = Screen.width - 44f * s, y = Screen.height - 36f * s;
        RE4Hud.Bar(new Rect(right - 190f * s, y, 190f * s, 6f * s), charge / 100f, violet, 5);
        RE4Hud.Text(new Rect(right - 500f * s, y - 34f * s, 300f * s, 28f * s), $"{Mathf.RoundToInt((flying ? vel.magnitude : 0f) * 3.6f)} km/h    {Mathf.RoundToInt(Mathf.Max(0f, transform.position.y))} m", 18f, RE4Hud.Dim, TextAnchor.LowerRight);

        // Crosshair: a dot between two ticks; they close on a marked zombie
        var c = marked ? new Color(1f, 0.82f, 0.45f) : new Color(0.9f, 0.88f, 1f, 0.85f);
        float gap = (marked ? 9f : 14f) * s, th = Mathf.Max(1f, 2f * s);
        RE4Hud.Fill(new Rect(cx - th, cy - th, 2f * th, 2f * th), c);
        foreach (float k in new[] { -1f, 1f }) RE4Hud.Fill(new Rect(cx + k * gap - (k < 0f ? 8f * s : 0f), cy - th * 0.5f, 8f * s, th), c);
        if (marked)
        {
            Vector3 at = player.Cam.WorldToScreenPoint(markedAt);
            if (at.z > 0f)
            {
                float r = Mathf.Clamp(560f * s / at.z, 10f * s, 70f * s), mx = at.x, my = Screen.height - at.y;
                foreach (float a in new[] { -1f, 1f })
                    foreach (float b in new[] { -1f, 1f })
                    {
                        RE4Hud.Fill(new Rect(mx + a * r - (a > 0f ? r * 0.4f : 0f), my + b * r - (b > 0f ? th : 0f), r * 0.4f, th), c);
                        RE4Hud.Fill(new Rect(mx + a * r - (a > 0f ? th : 0f), my + b * r - (b > 0f ? r * 0.4f : 0f), th, r * 0.4f), c);
                    }
            }
        }
        if (strike > 0f)
        {
            RE4Hud.Bar(new Rect(cx - 60f * s, cy + 40f * s, 120f * s, 5f * s), strike, strike >= 1f ? Color.white : violet);
            if (strike >= 1f) RE4Hud.Text(new Rect(cx - 200f * s, cy + 50f * s, 400f * s, 26f * s), strikeOk ? "Let go" : "Out of reach", 16f, RE4Hud.Bone, TextAnchor.UpperCenter, true);
        }
        if (Time.time < limitUntil) RE4Hud.Text(new Rect(0f, Screen.height * 0.24f, Screen.width, 30f * s), "The storm is too thick to go further", 20f, RE4Hud.Bone, TextAnchor.UpperCenter, true);
    }

    static (string, string)[] Keys()
    {
        string L(GameAction g) => KeyBindings.Label(g);
        string move = L(GameAction.MoveForward) + L(GameAction.MoveLeft) + L(GameAction.MoveBack) + L(GameAction.MoveRight);
        return new[]
        {
            (move, "fly where you look"), (L(GameAction.Jump), "take off · up"), (L(GameAction.Crouch), "down · land"), (L(GameAction.Sprint), "boost"),
            ("", ""),
            (L(GameAction.Fire), "lightning"), ("hold " + L(GameAction.Aim), "gather a sky strike, let go to drop it"), (L(GameAction.Melee), "shock · from up high: dive and slam"),
            ("", ""),
            (L(GameAction.Guard), "look from inside / behind"), (L(GameAction.Flashlight), "light"), (L(GameAction.Suit), "disarm / arm: weapons and hands free"), ("hold " + L(GameAction.Suit), "send it away (" + L(GameAction.Suit) + " calls it back)"),
            ("Esc", "pause, all keys"), ("F1", "show this again"),
        };
    }
}
