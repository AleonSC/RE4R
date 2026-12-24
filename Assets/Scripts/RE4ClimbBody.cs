using UnityEngine;

/// <summary>
/// Your own arms and legs (<see cref="RE4ArmRig"/>, <see cref="RE4LegRig"/>), posed after everything else has moved.
/// Each hand always has somewhere to be: on the weapon that's out (<see cref="RE4Grip"/>), or on the scenery while
/// climbing (see <see cref="RE4Parkour"/>). When that changes, it travels from where it was to where it's going.
/// - Hanging: fingers hooked over the hold; shimmying moves the hands one at a time; a hop throws the lead hand to the
///   new hold, open, and the other follows. Feet brace on the wall and step along it, or dangle and swing.
/// - Mantling: palms flat on the ledge, pushing down as you rise past them, one knee up first. Vaulting: one hand plants.
/// - Wall runs: the hand on that side skims the wall. Running up a wall: the hands slap up it in turn. Sliding down one:
///   the left palm drags on it, unless it's busy with the gun.
/// - Zipline, swing bar, paraglider, grappling hook: hands round the handle, the bar, the steering lines, the launcher.
/// - Poles: hand over hand, thumbs up, boots gripping it from both sides. Bars: like a hold, fingers right round.
/// - Slides and drop kicks: boots first.
/// With the suit on but folded back (<see cref="RE4Suit.Disarmed"/>) your legs carry you in plain sight as well, under its
/// belt, and the suit is told where your hips are (<see cref="RE4Suit.Wear"/>).
/// The gun is stowed when its hand is needed (<see cref="RE4Parkour.HandsBusy"/>).
/// </summary>
[RequireComponent(typeof(RE4Parkour))]
[DefaultExecutionOrder(50)]
public class RE4ClimbBody : MonoBehaviour
{
    const float GripSpread = 0.21f;
    const int Mask = ~(1 << 2);

    /// <summary>Where a limb should be this frame.</summary>
    struct Goal
    {
        public int key;                 // changes when it's a different place, not the same one moving along
        public Vector3 pos;
        public Quaternion rot;
        public Vector3 pole;            // elbow or knee direction
        public float time;              // seconds to get there
        public Vector3 arc;             // the way out and back on the way there
        public float open;              // how far the hand opens on the way (0-1)
    }

    /// <summary>
    /// Keeps the difference to the last place when the goal jumps, and lets it fade: motion that is already smooth
    /// passes through untouched, and nothing ever pops.
    /// </summary>
    class Glide
    {
        public Vector3 pos;
        public Quaternion rot = Quaternion.identity;
        public float left;              // 1 just after a jump, 0 there
        public float travel;            // 0-1-0 on the way
        Vector3 dPos, arc;
        Quaternion dRot = Quaternion.identity;
        float start = -10f, time = 0.1f;
        int key;

        /// <summary>Returns true when the goal has just changed.</summary>
        public bool Follow(in Goal g, Vector3 moved, bool snap)
        {
            bool jump = g.key != key && !snap;
            if (jump)
            {
                dPos = pos + moved - g.pos;
                dRot = Quaternion.Inverse(g.rot) * rot;
                start = Time.time; time = Mathf.Max(g.time, 0.02f); arc = g.arc;
            }
            else if (snap) start = -10f;
            key = g.key;
            float u = Mathf.Clamp01((Time.time - start) / time);
            left = 1f - Mathf.SmoothStep(0f, 1f, u);
            travel = Mathf.Sin(u * Mathf.PI);
            pos = g.pos + dPos * left + arc * travel;
            rot = g.rot * Quaternion.Slerp(Quaternion.identity, dRot, left);
            return jump;
        }
    }

    class Arm
    {
        public RE4ArmRig rig;
        public float side;                                  // -1 left, 1 right
        public readonly Glide glide = new Glide();
        public readonly HandPose from = new HandPose(), now = new HandPose();
        public float scale = 1f, fromScale = 1f, inView;     // inView: 1 posed with the camera (weapons), 0 with the body
        public float holding;                               // 1: something in the hand, the wrist kept straight
        public int key;
        // the spot on the scenery it's holding
        public Vector3 plant, plantIn;
        public int plants;
        public float stepTime = 0.15f, stepArc, plantedAt;
        public bool onScenery;
        public RE4Pipe pipe;                                // the pole it's on, and how far up
        public float along;
    }

    class Leg
    {
        public RE4LegRig rig;
        public float side;
        public readonly Glide glide = new Glide();
        public Vector3 plant, knee;
        public int plants;
        public bool braced;
        public RE4Pipe pipe;
        public float along;
    }

    RE4Player player;
    RE4Parkour parkour;
    Transform root;
    readonly Arm[] arms = new Arm[2];                       // left, right
    readonly Leg[] legs = new Leg[2];
    RE4Parkour.Move state, last;
    float stateAt;
    Vector3 lastPos;
    int hops;
    bool leadRight, wasHopping;
    float swing, swingVel;                                   // legs lagging behind the body's motion
    Vector3 lastVel, vel;
    HandPose ledgePose, barPose, zipPose, linePose;
    static readonly float[] pipeSizes = { 0.022f, 0.030f, 0.045f, 0.075f };
    readonly HandPose[] pipePoses = new HandPose[pipeSizes.Length];
    Transform launcher;
    Transform[] lineGrips;
    bool worn;                                              // the suit's chest and belt are on you, its arms and legs aren't

    /// <summary>The suit's gauntlets (left, right) while they slide on or off: your hands are in them. Null otherwise.</summary>
    [System.NonSerialized] public Transform[] gauntlets;

    void Awake()
    {
        player = GetComponent<RE4Player>();
        parkour = GetComponent<RE4Parkour>();
        root = new GameObject("PlayerBody").transform;       // world space: posed explicitly every frame
        for (int i = 0; i < 2; i++)
        {
            arms[i] = new Arm { rig = new RE4ArmRig(root, i == 0), side = i == 0 ? -1f : 1f };
            legs[i] = new Leg { rig = new RE4LegRig(root, i == 0 ? "LeftLeg" : "RightLeg"), side = i == 0 ? -1f : 1f };
            arms[i].rig.Shown = legs[i].rig.Shown = false;
        }
        lastPos = transform.position;

        // Fingers fitted once to everything there is to hold on to
        float Lip(Vector3 p)
        {
            var q = HookTilt * (p - LipInHand);              // z up the wall, -y into it
            float over = q.y, above = q.z;
            return over > 0f && above > 0f ? Mathf.Sqrt(over * over + above * above) : Mathf.Max(over, above);
        }
        ledgePose = HandPose.Of(0f, 0f, 0f, 3.5f, -6f, 6f, -4f, 6f, 10f).Close(Lip);
        barPose = Round(0.030f);
        zipPose = Round(0.0165f);
        linePose = Round(0.0125f);
        for (int i = 0; i < pipeSizes.Length; i++) pipePoses[i] = Round(pipeSizes[i]);
        BuildProps();
    }

    /// <summary>The hand that fits a pipe this thick.</summary>
    HandPose Around(float r)
    {
        int best = 0;
        for (int i = 1; i < pipeSizes.Length; i++) if (Mathf.Abs(pipeSizes[i] - r) < Mathf.Abs(pipeSizes[best] - r)) best = i;
        return pipePoses[best];
    }

    /// <summary>Hanging by the hands from a hold or a bar.</summary>
    bool Hangs => state == RE4Parkour.Move.Hanging || state == RE4Parkour.Move.BarHanging;

    static readonly Quaternion HookTilt = Quaternion.Euler(14f, 0f, 0f);
    static readonly Vector3 LipInHand = new Vector3(0f, -0.0165f, 0.1015f);
    static Vector3 RodInHand(float r) => new Vector3(0f, -0.0115f - r, 0.083f);

    /// <summary>A hand hooked over a rod that runs across the palm, thumb round the other side.</summary>
    static HandPose Round(float r)
    {
        var c = RodInHand(r);
        float Rod(Vector3 p) => new Vector2(p.y - c.y, p.z - c.z).magnitude - r;
        return HandPose.Relaxed.Copy().Close(Rod).Touch(0, new Vector3(-0.022f, c.y - r - 0.0085f, c.z - 0.004f), Rod);
    }

    void BuildProps()
    {
        // Grappling hook launcher: a stubby pistol with a reel, its muzzle at the origin
        launcher = new GameObject("HookLauncher").transform;
        launcher.SetParent(root, false);
        launcher.gameObject.SetActive(false);
        var body = RE4WeaponLook.Polymer(0.07f, 0.07f, 0.065f);
        var steel = RE4WeaponLook.Metal(0.32f, 0.31f, 0.29f);
        var accent = RE4WeaponLook.Polymer(0.42f, 0.17f, 0.04f);
        RE4WeaponLook.Box(launcher, 0f, 0f, -0.075f, 0.034f, 0.038f, 0.11f, body);
        RE4WeaponLook.Rod(launcher, 0f, 0.003f, -0.012f, 0.026f, 0.036f, steel);
        RE4WeaponLook.Rod(launcher, 0f, 0.003f, -0.001f, 0.031f, 0.008f, accent);
        var reel = RE4WeaponLook.Rod(launcher, 0f, 0.030f, -0.085f, 0.050f, 0.022f, steel);
        reel.localRotation = Quaternion.Euler(0f, 0f, 90f);
        RE4WeaponLook.Box(launcher, 0f, -0.062f, -0.108f, 0.026f, 0.095f, 0.040f, body, 12f);
        RE4WeaponLook.Box(launcher, 0f, -0.030f, -0.052f, 0.007f, 0.020f, 0.007f, accent, -12f);
        var grip = RE4Grip.Handle(launcher, new Vector3(0f, -0.062f, -0.106f), Quaternion.Euler(12f, 0f, 0f), new Vector2(0.013f, 0.020f), true,
                                  new Vector3(-0.10f, -0.25f, -0.25f), new Vector3(0f, 0.040f, 0.054f));
        grip.rank = 2;

        // The loops you steer the paraglider with
        lineGrips = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            var g = lineGrips[i] = new GameObject("GliderHandle").transform;
            g.SetParent(root, false);
            RE4WeaponLook.Rod(g, 0f, 0f, 0f, 0.024f, 0.115f, accent).localRotation = Quaternion.Euler(0f, 0f, 90f);
            RE4WeaponLook.Box(g, -0.060f, 0.030f, 0f, 0.005f, 0.075f, 0.014f, body, 0f).localRotation = Quaternion.Euler(0f, 0f, -45f);
            RE4WeaponLook.Box(g, 0.060f, 0.030f, 0f, 0.005f, 0.075f, 0.014f, body, 0f).localRotation = Quaternion.Euler(0f, 0f, 45f);
            g.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ every frame

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        state = parkour.State;
        worn = player.Suit && player.Suit.Disarmed && !player.BuildMode;
        if (state != last) { stateAt = Time.time; if (Hangs) wasHopping = false; }
        Vector3 moved = transform.position - lastPos;
        if (moved.sqrMagnitude > 4f)                         // put somewhere else: start afresh there
        {
            moved = Vector3.zero;
            foreach (var a in arms) a.rig.Shown = a.onScenery = false;
            foreach (var l in legs) l.rig.Shown = false;
        }
        if (dt > 0f) vel = moved / dt;

        bool hook = state == RE4Parkour.Move.Grappling, glide = state == RE4Parkour.Move.Gliding;
        if (hook) AimLauncher();
        if (launcher.gameObject.activeSelf != hook) launcher.gameObject.SetActive(hook);
        for (int i = 0; i < 2; i++)
        {
            var g = lineGrips[i];
            if (g.gameObject.activeSelf != glide) g.gameObject.SetActive(glide);
            if (glide) g.SetPositionAndRotation(parkour.GliderHandle(arms[i].side) - Vector3.up * 0.056f, transform.rotation);
        }

        if (Hangs) StartHop();
        foreach (var a in arms) UpdateArm(a, moved, dt);
        UpdateLegs(moved, dt);

        if (Hangs) wasHopping = parkour.Hopping;
        if (player.Suit && player.Suit.Worn) { Vector3 fwd = Facing(); player.Suit.Wear(Hips(fwd), fwd, state == RE4Parkour.Move.Rolling ? parkour.CameraPitch : 0f); }
        lastPos = transform.position;
        lastVel = vel;
        last = state;
    }

    float StateTime => Time.time - stateAt;

    RE4Gun[] guns;
    bool Scoped => GunIs(g => g.IsScoped);
    bool GunIs(System.Predicate<RE4Gun> what)
    {
        if (guns == null || guns.Length == 0) guns = GetComponentsInChildren<RE4Gun>(true);
        foreach (var g in guns) if (g && g.isActiveAndEnabled && what(g)) return true;
        return false;
    }

    /// <summary>The way the body faces: square to the wall or along the ride, else the way you look.</summary>
    Vector3 Facing()
    {
        switch (state)
        {
            case RE4Parkour.Move.Hanging: case RE4Parkour.Move.Climbing: case RE4Parkour.Move.Vaulting:
            case RE4Parkour.Move.PoleClimbing: case RE4Parkour.Move.BarHanging:
                return parkour.GripInward.sqrMagnitude > 0.5f ? parkour.GripInward : transform.forward;
            case RE4Parkour.Move.WallClimbing: return -parkour.WallNormal;
            case RE4Parkour.Move.WallRunning: return parkour.WallRunDir;
            case RE4Parkour.Move.Ziplining: return parkour.ZipHandle.forward;
            case RE4Parkour.Move.Swinging: return parkour.BarDir;
            case RE4Parkour.Move.Sliding: return parkour.SlideDir;
        }
        return transform.forward;
    }

    /// <summary>The middle of the hips.</summary>
    Vector3 Hips(Vector3 fwd)
    {
        Vector3 up = Vector3.up, feet = transform.position, eye = player.Cam.transform.position;
        switch (state)
        {
            case RE4Parkour.Move.Hanging: case RE4Parkour.Move.BarHanging: return feet + up * 0.95f - fwd * 0.05f;
            case RE4Parkour.Move.Ziplining: return eye - up * 0.68f - fwd * 0.12f;
            case RE4Parkour.Move.Swinging: return eye - (up * Mathf.Cos(parkour.BarAngle) - fwd * Mathf.Sin(parkour.BarAngle)) * 0.68f;
            case RE4Parkour.Move.Sliding: return feet + up * Mathf.Max(0.16f, eye.y - feet.y - 0.68f) + fwd * 0.10f;
            case RE4Parkour.Move.DropKicking: return eye - up * 0.52f + fwd * 0.05f;
            case RE4Parkour.Move.None: case RE4Parkour.Move.WallRunning: case RE4Parkour.Move.Grappling: case RE4Parkour.Move.Vaulting:
                if (!worn) break;
                // On your feet: lower and further back the more you crouch
                float tall = Mathf.InverseLerp(1f, 1.6f, eye.y - feet.y);
                return new Vector3(eye.x, feet.y, eye.z) + up * Mathf.Lerp(0.46f, 0.97f, tall) - fwd * Mathf.Lerp(0.26f, 0.07f, tall);
        }
        return feet + up * 0.95f;
    }

    // ------------------------------------------------------------------ arms

    void UpdateArm(Arm a, Vector3 moved, float dt)
    {
        Transform cam = player.Cam.transform;
        Vector3 fwd = Facing(), right = Vector3.Cross(Vector3.up, fwd);

        Goal g = default;
        HandPose pose = null;
        float scale = 1f;
        RE4Grip grip = null;
        Transform gauntlet = gauntlets != null ? gauntlets[a.side < 0f ? 0 : 1] : null;
        bool scenery = !gauntlet && OnScenery(a, fwd, right, ref g, ref pose);
        if (scenery) g.key = ((int)state * 1000 + a.plants % 1000) * 2 + 1;
        else if (gauntlet)
        {
            g.key = 4;
            g.pos = gauntlet.TransformPoint(new Vector3(0f, -0.27f, 0f));
            g.rot = Quaternion.LookRotation(-gauntlet.up, gauntlet.right * a.side);
            g.time = 0.15f;
            pose = HandPose.Relaxed;
        }
        else
        {
            grip = RE4Grip.Find(a.side < 0f);
            if (grip)
            {
                var weapon = grip.transform.parent;
                scale = grip.transform.lossyScale.x;
                g.key = -2 * grip.id;
                g.pos = grip.transform.position + weapon.TransformVector(grip.away);
                g.rot = grip.transform.rotation;
                g.time = grip.reach;
                pose = grip.pose;
            }
            else
            {   // nothing to hold: down out of sight
                g.key = 2;
                g.pos = cam.TransformPoint(new Vector3(0.27f * a.side, -0.62f, 0.12f));
                g.rot = cam.rotation * Quaternion.Euler(-20f, 0f, 0f);
                g.time = 0.24f;
                pose = HandPose.Relaxed;
            }
        }
        bool free = !scenery && !grip && !gauntlet, shown = a.rig.Shown;

        // Coming into view: hands on scenery come up from below; weapons bring theirs along
        if (!shown)
        {
            if (free) { a.onScenery = false; return; }
            a.key = 0;
            a.glide.pos = cam.TransformPoint(new Vector3(0.27f * a.side, -0.55f, 0.15f)) - moved;
            a.glide.rot = g.rot;
            a.now.Set(HandPose.Relaxed);
            a.scale = scale;
            a.inView = a.holding = grip ? 1f : 0f;
        }
        if (free && Scoped) { a.rig.Shown = false; return; }           // eye to the scope: the gun isn't drawn either

        bool jumped = a.glide.Follow(g, moved, grip ? !shown && !grip.joins || grip.snap : gauntlet && !shown);
        if (jumped) { a.from.Set(a.now); a.fromScale = a.scale; }
        float left = a.glide.left;
        if (free && left <= 0.001f) { a.rig.Shown = false; a.onScenery = false; return; }

        // Fingers
        if (left > 0f) a.now.Mix(pose, a.from, left); else a.now.Set(pose);
        if (scenery && g.open > 0f) a.now.Mix(a.now, HandPose.Open, a.glide.travel * g.open);
        if (grip)
        {
            if (grip.open > 0f) a.now.Mix(a.now, HandPose.Open, grip.open);
            if (grip.squeezed != null && grip.pull > 0f) a.now.Mix(a.now, grip.squeezed, grip.pull * (1f - left));
        }
        a.scale = Mathf.Lerp(scale, a.fromScale, left);
        a.key = g.key;
        a.onScenery = scenery;

        // Shoulders: with the view while holding a weapon, square to the wall while climbing
        a.inView = Mathf.MoveTowards(a.inView, scenery ? 0f : 1f, dt * 7f);
        a.holding = Mathf.MoveTowards(a.holding, grip ? 1f : 0f, dt * 7f);
        Vector3 withView = cam.TransformPoint(new Vector3(0.17f * a.side * a.scale, -0.24f * a.scale, -0.10f));
        float breath = Mathf.Sin(Time.time * 1.9f) * 0.006f;
        Vector3 withBody = cam.position + Vector3.up * (breath - 0.23f) + right * (0.18f * a.side) - fwd * 0.02f;
        Vector3 shoulder = Vector3.Lerp(withBody, withView, a.inView);
        Vector3 pole = scenery ? g.pole : grip ? grip.transform.parent.TransformVector(grip.elbow) + cam.TransformVector(new Vector3(a.side * 0.05f, -0.1f, 0f)) : cam.TransformVector(new Vector3(a.side, -1f, 0f));

        // What's still out of reach is reached for
        Vector3 hand = a.glide.pos;
        if (scenery || free)
        {
            const float most = (RE4BodyMesh.UpperArm + RE4BodyMesh.Forearm) * 1.12f;
            hand = a.glide.pos = shoulder + Vector3.ClampMagnitude(hand - shoulder, most);
        }
        if (gauntlet)
        {
            // The forearm where the gauntlet's is, whatever that takes further up
            Vector3 elbow = gauntlet.position + hand - g.pos;
            shoulder = elbow + (withView - elbow).normalized * RE4BodyMesh.UpperArm;
            pole = elbow - (shoulder + hand) * 0.5f;
        }
        a.rig.Shown = true;
        a.rig.Pose(a.now);
        a.rig.Place(shoulder, hand, a.glide.rot, pole, a.scale, a.holding);
    }

    /// <summary>The hand's place on the scenery in the current move; false if this hand isn't needed there.</summary>
    bool OnScenery(Arm a, Vector3 fwd, Vector3 right, ref Goal g, ref HandPose pose)
    {
        Vector3 up = Vector3.up, eye = player.Cam.transform.position;
        float s = a.side, p = parkour.MoveProgress;
        if (parkour.WallSliding)
        {
            // Palm flat on the wall, fingers up, dragging. Only where the left arm can get to it, and not off a gun in use.
            Vector3 n = parkour.WallNormal;
            if (s > 0f || player.IsAiming || GunIs(gun => gun.IsReloading)
                || Vector3.Dot(fwd, -n) < 0.3f && Vector3.Dot(right, n) < 0.5f) return false;
            float judder = (Mathf.PerlinNoise(Time.time * 11f, 0.6f) - 0.5f) * 0.02f;
            Vector3 from = eye + up * (0.10f + judder) + Vector3.ProjectOnPlane(fwd * 0.30f - right * 0.19f, n);
            Vector3 on = Physics.Raycast(from, -n, out var h, 1f, Mask, QueryTriggerInteraction.Ignore) ? h.point : from - n * 0.43f;
            g.rot = Quaternion.LookRotation(Quaternion.AngleAxis(8f, n) * up, n);
            g.pos = on + n * 0.027f - g.rot * new Vector3(0f, 0f, 0.09f);
            g.pole = -right * 0.7f - up;
            g.time = 0.16f; g.arc = n * 0.06f; g.open = 0.5f;
            pose = HandPose.Flat;
            return true;
        }
        switch (state)
        {
            case RE4Parkour.Move.Hanging:
                Hold(a, right, ref g);
                pose = ledgePose;
                return true;

            case RE4Parkour.Move.BarHanging:
                if (parkour.Pipe == null) return false;
                Hold(a, right, ref g);
                pose = Around(parkour.Pipe.R);
                return true;

            case RE4Parkour.Move.PoleClimbing:
                if (parkour.Pipe == null) return false;
                HandOverHand(a, parkour.Pipe, fwd, right, ref g);
                pose = Around(parkour.Pipe.R);
                return true;

            case RE4Parkour.Move.Climbing:
            {
                // Palms on top of the lip, fingers turned in; they let go one after the other near the top
                if (p > (s < 0f ? 0.66f : 0.74f)) return false;
                Vector3 top = OnTop(parkour.GripPoint + right * (0.23f * s) + fwd * 0.12f, 0.45f);
                g.rot = Quaternion.LookRotation(Quaternion.AngleAxis(-20f * s, up) * fwd, up);
                g.pos = top + up * 0.0265f - g.rot * new Vector3(0f, 0f, 0.055f);
                g.pole = right * (s * 1f) - fwd * 0.5f + up * 0.35f;                       // elbows up and out over the hands
                g.time = 0.10f; g.arc = up * 0.06f - fwd * 0.03f; g.open = 0.7f;
                pose = HandPose.Flat;
                return true;
            }
            case RE4Parkour.Move.Vaulting:
            {
                if (s > 0f || p > 0.52f) return false;
                Vector3 top = OnTop(parkour.GripPoint + fwd * 0.16f - right * 0.16f, 0.5f);
                g.rot = Quaternion.LookRotation(Quaternion.AngleAxis(-28f, up) * fwd, up);
                g.pos = top + up * 0.0265f - g.rot * new Vector3(0f, 0f, 0.055f);
                g.pole = -right - fwd * 0.4f + up * 0.2f;
                g.time = 0.11f; g.arc = up * 0.08f; g.open = 0.7f;
                pose = HandPose.Flat;
                return true;
            }
            case RE4Parkour.Move.Sliding:
            {
                // Down on one hip: the free arm rides out in front for balance, wider and lower into a turn
                if (s > 0f || parkour.SlideSpeed < 2f) return false;
                float turn = Mathf.Clamp(parkour.SlideTurn / 90f, -1f, 1f), fast = Mathf.InverseLerp(4f, 13f, parkour.SlideSpeed);
                float shake = (Mathf.PerlinNoise(StateTime * 9f, 0.3f) - 0.5f) * 0.03f * (0.4f + fast);
                g.pos = eye - up * (0.235f + 0.05f * turn - shake) + fwd * (0.40f + 0.04f * fast) - right * (0.31f - 0.05f * turn - shake);
                g.rot = Quaternion.LookRotation(fwd * 0.85f + up * (0.55f + 0.2f * fast) - right * 0.35f, up * 0.75f - fwd * 0.55f - right * 0.25f);
                g.pole = -right * 0.8f - up * 0.7f;
                g.time = 0.18f; g.arc = up * 0.04f; g.open = 0.4f;
                pose = HandPose.Open;
                return true;
            }
            case RE4Parkour.Move.WallRunning:
            {
                float side = parkour.WallSide;
                Vector3 n = parkour.WallNormal;
                if (s * side < 0f)
                {
                    // The free arm swings for balance; the gun hand only if the gun isn't in it
                    if (s > 0f || side < 0f) return false;
                    float beat = Mathf.Sin(StateTime * 13f);
                    g.pos = eye - up * (0.30f - 0.03f * beat) + fwd * (0.33f + 0.08f * beat) + right * (0.30f * s);
                    g.rot = Quaternion.LookRotation(fwd + up * 0.35f - right * s * 0.25f, up * 0.35f + right * s);
                    g.pole = right * s - up * 0.8f;
                    g.time = 0.2f;
                    pose = HandPose.Relaxed;
                    return true;
                }
                // Fingertips skim the wall, dragged back a little, then flicked forward again
                float u = Mathf.Repeat(StateTime / 0.44f, 1f);
                float along = u < 0.62f ? Mathf.Lerp(0.10f, -0.05f, u / 0.62f) : Mathf.Lerp(-0.05f, 0.10f, Mathf.SmoothStep(0f, 1f, (u - 0.62f) / 0.38f));
                float lift = u < 0.62f ? 0f : Mathf.Sin((u - 0.62f) / 0.38f * Mathf.PI) * 0.05f;
                Vector3 from = eye - up * 0.03f + fwd * (0.42f + along);
                Vector3 on = Physics.Raycast(from, -n, out var h, 1f, Mask, QueryTriggerInteraction.Ignore) ? h.point : from - n * 0.5f;
                g.rot = Quaternion.LookRotation(up * 0.80f + fwd * 0.60f - n * 0.10f, n);
                g.pos = on + n * (0.027f + lift) - g.rot * new Vector3(0f, 0f, 0.10f);
                g.pole = -up - fwd * 0.3f;
                g.time = 0.14f; g.arc = n * 0.05f; g.open = 0.5f;
                pose = HandPose.Flat;
                return true;
            }
            case RE4Parkour.Move.WallClimbing:
            {
                // Slap, slap, slap: each hand stays where it hit while the body goes up past it
                const float beat = 0.15f;
                int n = Mathf.FloorToInt(parkour.WallClimbTime / beat), mine = s > 0f ? 0 : 1;
                int hit = n % 2 == mine ? n : n - 1;
                Vector3 wall = parkour.WallNormal;
                if (hit >= 0 && (last != state || a.plants != hit + 1))
                {
                    a.plants = hit + 1;
                    Vector3 from = eye + up * (0.24f + Mathf.Clamp(vel.y, 0f, 6f) * 0.06f) + right * (0.19f * s) + wall * 0.1f;
                    a.plant = Physics.Raycast(from, -wall, out var h, 1.2f, Mask, QueryTriggerInteraction.Ignore) ? h.point : from - wall * 0.45f;
                }
                if (hit < 0) { a.plants = 0; a.plant = eye + right * (0.22f * s) + fwd * 0.30f; }
                g.rot = Quaternion.LookRotation(Quaternion.AngleAxis(-8f * s, wall) * up, wall);
                g.pos = a.plant + wall * 0.027f - g.rot * new Vector3(0f, 0f, 0.09f);
                g.pole = right * (0.7f * s) - up;
                g.time = 0.11f; g.arc = wall * 0.09f; g.open = 0.4f;
                pose = HandPose.Flat;
                return true;
            }
            case RE4Parkour.Move.Ziplining:
            {
                var bar = parkour.ZipHandle;
                AroundRod(bar.position + bar.right * (0.135f * s), bar.forward, up, 0.0165f, s, ref g);
                pose = zipPose;
                return true;
            }
            case RE4Parkour.Move.Swinging:
            {
                Vector3 body = up * Mathf.Cos(parkour.BarAngle) - parkour.BarDir * Mathf.Sin(parkour.BarAngle);   // feet to bar
                AroundRod(parkour.BarPoint + right * (0.17f * s), Vector3.Cross(right, body), body, 0.030f, s, ref g);
                pose = barPose;
                return true;
            }
            case RE4Parkour.Move.Gliding:
                AroundRod(parkour.GliderHandle(s) - up * 0.056f, fwd, up, 0.0125f, s, ref g);
                g.time = 0.2f;
                pose = linePose;
                return true;
        }
        return false;
    }

    /// <summary>Hand over a rod: knuckles up and away from you.</summary>
    static void AroundRod(Vector3 at, Vector3 fwd, Vector3 up, float r, float side, ref Goal g)
    {
        Vector3 right = Vector3.Cross(up, fwd);
        g.rot = Quaternion.LookRotation(up * 0.94f + fwd * 0.34f, up * 0.34f - fwd * 0.94f);
        g.pos = at - g.rot * RodInHand(r);
        g.pole = right * (side * 0.8f) - up * 0.6f - fwd * 0.2f;
        g.time = 0.12f; g.arc = up * 0.05f - fwd * 0.05f; g.open = 0.8f;
    }

    // ------------------------------------------------------------------ poles

    /// <summary>
    /// Where on a pole a hand or foot is. It stays put while the body goes by, until it's <paramref name="most"/> behind;
    /// then it goes as far ahead. Sliding down fast, it just runs along.
    /// </summary>
    static void StepAlong(ref RE4Pipe on, ref float along, ref int plants, RE4Pipe pipe, float middle, float start, float most, float speed)
    {
        float off = along - middle;
        if (on != pipe) { on = pipe; along = middle + start; plants++; }
        else if (Mathf.Abs(speed) > 4.5f) along = Mathf.MoveTowards(off, start, 3f * Time.deltaTime) + middle;
        else if (Mathf.Abs(off) > most) { along = middle - Mathf.Sign(off) * most * 0.95f; plants++; }
    }

    /// <summary>A hand round a pole, thumb up; on a ladder, on the rail at its side.</summary>
    void HandOverHand(Arm a, RE4Pipe pipe, Vector3 fwd, Vector3 right, ref Goal g)
    {
        float s = a.side;
        if (last != state) a.pipe = null;
        StepAlong(ref a.pipe, ref a.along, ref a.plants, pipe, parkour.PipeS, 0.12f * s, 0.23f, parkour.PipeSpeed);
        Vector3 at = pipe.At(Mathf.Clamp(a.along, 0.05f, pipe.Length - 0.05f)) + right * (s * pipe.Half);
        // Palm in from the side, fingers round the back
        Vector3 z = Vector3.ProjectOnPlane(fwd * 0.86f - right * (s * 0.5f), pipe.Dir).normalized, x = pipe.Dir * -s;
        g.rot = Quaternion.LookRotation(z, Vector3.Cross(z, x));
        g.pos = at - g.rot * RodInHand(pipe.R);
        g.pole = right * (s * 0.8f) - Vector3.up * 0.7f;                                   // elbows down and out
        g.time = 0.15f; g.arc = right * (s * 0.05f) - fwd * 0.05f; g.open = 0.8f;
    }

    /// <summary>A boot against the side of a pole, knee out.</summary>
    void FootOnPole(Leg l, RE4Pipe pipe, Vector3 hip, Vector3 fwd, Vector3 right, ref Goal g)
    {
        float s = l.side;
        Vector3 up = Vector3.up;
        if (last != state) l.pipe = null;
        StepAlong(ref l.pipe, ref l.along, ref l.plants, pipe, parkour.PipeS - RE4Parkour.PoleHands + 0.34f, 0.10f * s, 0.21f, parkour.PipeSpeed);
        g.pole = fwd * 0.55f + right * (0.9f * s) + up * 0.3f;
        if (l.along < 0f)
        {   // the pole starts higher up: nothing under your feet
            g.key += 500;
            g.pos = hip - up * 0.80f - fwd * (0.10f + swing);
            g.rot = Quaternion.LookRotation(fwd * 0.85f - up * 0.50f, up);
            return;
        }
        g.key += l.plants % 400;
        g.pos = pipe.At(l.along) + right * (s * (pipe.R + pipe.Half + 0.045f)) - fwd * 0.07f + up * 0.05f;
        g.rot = Quaternion.LookRotation(fwd * 0.85f + right * (0.3f * s) + up * 0.2f, up);
        g.time = 0.16f; g.arc = -fwd * 0.05f + right * (0.05f * s);
    }

    // ------------------------------------------------------------------ hanging

    void StartHop()
    {
        if (!parkour.Hopping || wasHopping) return;
        // Lead with the hand on the side we're going; take turns going straight up or down.
        float side = Vector3.Dot(parkour.GripPoint - parkour.GripPrev, Vector3.Cross(Vector3.up, parkour.GripInward));
        leadRight = Mathf.Abs(side) > 0.1f ? side > 0f : hops++ % 2 == 0;
    }

    /// <summary>Each hand keeps its own piece of the hold, and moves to a new one when the body has gone too far for it.</summary>
    void Hold(Arm a, Vector3 right, ref Goal g)
    {
        Vector3 up = Vector3.up, inward = parkour.GripInward, grip = parkour.GripPoint;
        bool fresh = last != state, first = a.side > 0f == leadRight;
        RE4Pipe bar = state == RE4Parkour.Move.BarHanging ? parkour.Pipe : null;
        Vector3 want = OnHold(grip + right * (GripSpread * a.side));
        Arm other = arms[a.side < 0f ? 1 : 0];
        if (!fresh && bar != null && a.pipe != bar) a.plantIn = Vector3.zero;              // a different bar: take hold of it
        a.pipe = bar;

        if (fresh) Plant(want, 0.12f, 0.04f);
        else if (parkour.Hopping)
        {
            float p = parkour.MoveProgress, go = first ? 0f : 0.34f;
            if (p >= go && (a.plant - want).sqrMagnitude > 0.03f * 0.03f) Plant(want, parkour.HopTime * (first ? 0.58f : 0.60f), 0.13f);
        }
        else
        {
            float off = Vector3.Dot(want - a.plant, right), way = Mathf.Sign(off);
            bool turned = Vector3.Dot(a.plantIn, inward) < 0.7f;
            float far = (a.plant - want).magnitude;
            // One hand at a time, and the one that's being left behind first
            if (turned || far > 0.34f || far > 0.13f && other.glide.left < 0.25f)
                Plant(want + right * (turned ? 0f : way * Mathf.Min(0.11f, Mathf.Abs(off))), 0.17f, 0.05f);
        }

        void Plant(Vector3 at, float time, float arc)
        {
            a.plant = OnHold(at);
            a.plantIn = inward;
            a.plants++;
            a.stepTime = time; a.stepArc = arc;
            a.plantedAt = Time.time;
        }
        // At the end of a hold the hands close up
        Vector3 OnHold(Vector3 at)
        {
            if (bar != null) return bar.At(Mathf.Clamp(bar.Along(at), Mathf.Min(0.06f, bar.Length * 0.5f), bar.Length - 0.06f));
            for (float reach = 1f; reach > -0.5f; reach -= 0.15f)
            {
                Vector3 p = grip + (at - grip) * reach, top = p + inward * 0.05f;
                if (Top(ref top, 0.3f)) { p.y = top.y; return p; }
            }
            return at;
        }

        // Now and then a hand lets go for a moment and takes a better grip
        float beat = Mathf.Repeat(Time.time * 0.21f + (a.side > 0f ? 0.5f : 0f), 1f);
        float shift = StateTime > 1.5f && !parkour.Hopping && Time.time - a.plantedAt > 0.8f && beat < 0.09f ? Mathf.Sin(beat / 0.09f * Mathf.PI) : 0f;

        Vector3 along = Vector3.Cross(up, a.plantIn);
        if (bar != null)
        {
            Vector3 lift = Vector3.Cross(bar.Dir, along).sqrMagnitude < 0.9f ? Vector3.Cross(a.plantIn, Vector3.Dot(bar.Dir, along) >= 0f ? bar.Dir : -bar.Dir).normalized : up;
            AroundRod(a.plant, a.plantIn, lift, bar.R, a.side, ref g);
            g.pos += (up * 0.012f - a.plantIn * 0.008f) * shift;
            g.time = a.stepTime;
            g.arc = up * a.stepArc - a.plantIn * (a.stepArc * 0.8f);
            return;
        }
        g.rot = Quaternion.AngleAxis(-5f * a.side, a.plantIn) * Quaternion.LookRotation(up, -a.plantIn) * HookTilt;
        g.pos = a.plant - g.rot * LipInHand + (up * 0.012f - a.plantIn * 0.008f) * shift;
        g.pole = along * (a.side * 0.75f) - up * 0.8f - a.plantIn * 0.35f;                 // elbows out and down
        g.time = a.stepTime;
        g.arc = up * a.stepArc - a.plantIn * (a.stepArc * 0.8f);
        g.open = 0.85f;
    }

    /// <summary>Settles a point onto the top of whatever is there.</summary>
    static Vector3 OnTop(Vector3 at, float range) { Top(ref at, range); return at; }
    static bool Top(ref Vector3 at, float range)
    {
        if (!Physics.Raycast(at + Vector3.up * range * 0.5f, Vector3.down, out var h, range, Mask, QueryTriggerInteraction.Ignore) || h.normal.y < 0.6f)
            return false;
        at.y = h.point.y;
        return true;
    }

    // ------------------------------------------------------------------ grappling hook

    void AimLauncher()
    {
        Transform cam = player.Cam.transform;
        Vector3 muzzle = parkour.HookMuzzle, aim = parkour.HookPoint - muzzle;
        // It turns to follow the rope, as far as a wrist can
        Vector3 dir = Vector3.RotateTowards(cam.forward, aim.normalized, 55f * Mathf.Deg2Rad, 0f);
        var rot = Quaternion.LookRotation(dir, cam.up);
        float since = Time.time - parkour.HookFiredAt, jolt = since < 0.25f ? Mathf.Exp(-since * 14f) : 0f;
        launcher.SetPositionAndRotation(muzzle, rot * Quaternion.Euler(-10f * jolt, 0f, 0f));
    }

    // ------------------------------------------------------------------ legs

    void UpdateLegs(Vector3 moved, float dt)
    {
        Vector3 up = Vector3.up, fwd = Facing(), right = Vector3.Cross(up, fwd), feet = transform.position, eye = player.Cam.transform.position;
        float p = parkour.MoveProgress;
        Vector3 hips = Hips(fwd);

        // Dangling legs lag behind: a damped pendulum pushed by the body speeding up and slowing down
        float push = dt > 0f ? Mathf.Clamp(Vector3.Dot(vel - lastVel, fwd) / dt, -25f, 25f) : 0f;
        swingVel += (-push * 0.9f - swing * 30f - swingVel * 3.2f) * dt;
        swing = Mathf.Clamp(swing + swingVel * dt, -0.7f, 0.7f);

        foreach (var l in legs)
        {
            float s = l.side;
            Vector3 hip = hips + right * ((worn ? 0.085f : 0.10f) * s);
            Goal g = default;
            g.key = (int)state * 1000 + 1;
            g.time = 0.18f;
            g.pole = fwd + up * 0.3f + right * (0.2f * s);
            g.rot = Quaternion.LookRotation(fwd, up);
            bool on = true;
            switch (state)
            {
                case RE4Parkour.Move.PoleClimbing:
                    if (parkour.Pipe != null) FootOnPole(l, parkour.Pipe, hip, fwd, right, ref g); else on = false;
                    break;
                case RE4Parkour.Move.Hanging:
                case RE4Parkour.Move.BarHanging:
                    Brace(l, hip, feet, fwd, right, ref g);
                    break;
                case RE4Parkour.Move.Climbing:
                {
                    // One knee up onto the ledge, then the other foot follows
                    bool firstUp = s > 0f;
                    Vector3 lip = parkour.GripPoint;
                    if (p > (firstUp ? 0.22f : 0.55f))
                    {
                        g.key += 1;
                        g.pos = OnTop(lip + fwd * (firstUp ? 0.20f : 0.26f) + right * (0.13f * s), 0.4f) + up * 0.10f;
                        g.arc = up * 0.14f - fwd * 0.10f;
                    }
                    else g.pos = hip - up * 0.78f - fwd * 0.10f;
                    g.pole = fwd + up * 0.9f + right * (0.45f * s);
                    on = p < 0.92f;
                    break;
                }
                case RE4Parkour.Move.WallClimbing:
                {
                    const float beat = 0.15f;
                    int n = Mathf.FloorToInt(parkour.WallClimbTime / beat), mine = s > 0f ? 1 : 0, hit = n % 2 == mine ? n : n - 1;
                    if (last != state || l.plants != hit + 1)
                    {
                        l.plants = hit + 1;
                        Vector3 from = feet + up * (0.45f + Mathf.Clamp(vel.y, 0f, 6f) * 0.05f) + right * (0.12f * s);
                        l.plant = Physics.Raycast(from, fwd, out var h, 1.2f, Mask, QueryTriggerInteraction.Ignore) ? h.point : from + fwd * 0.5f;
                    }
                    g.key += l.plants;
                    ToeOnWall(l.plant, fwd, ref g);
                    g.time = 0.12f; g.arc = -fwd * 0.10f;
                    break;
                }
                case RE4Parkour.Move.Ziplining:
                {
                    // Trailing, knees soft, ankles nearly together
                    float a = 0.34f + swing + Mathf.Sin(Time.time * 2.3f + s * 0.5f) * 0.04f;
                    g.pos = hip - up * (0.80f * Mathf.Cos(a)) - fwd * (0.80f * Mathf.Sin(a)) - right * (0.03f * s);
                    g.rot = Quaternion.LookRotation(fwd * 0.75f - up * 0.65f, up);
                    break;
                }
                case RE4Parkour.Move.Swinging:
                {
                    // Legs lead the swing: kicked out in front going forward, tucked under coming back
                    float a = parkour.BarAngle + Mathf.Clamp(parkour.BarSpeed * 0.24f, -0.75f, 0.9f) + s * 0.04f;
                    float len = Mathf.Lerp(0.74f, 0.89f, Mathf.Clamp01(parkour.BarSpeed * 0.3f + 0.5f));
                    Vector3 down = -up * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                    g.pos = hip + down * len - right * (0.04f * s);
                    g.pole = Vector3.Cross(right, -down);
                    g.rot = Quaternion.LookRotation(Vector3.Cross(right, -down) * 0.7f + down * 0.7f, -down);
                    break;
                }
                case RE4Parkour.Move.Gliding:
                {
                    float a = 0.30f + swing * 0.8f + Mathf.Sin(Time.time * 1.7f + s) * 0.05f;
                    g.pos = hip - up * (0.82f * Mathf.Cos(a)) - fwd * (0.82f * Mathf.Sin(a));
                    g.rot = Quaternion.LookRotation(fwd * 0.8f - up * 0.6f, up);
                    break;
                }
                case RE4Parkour.Move.Sliding:
                {
                    // Right leg out straight, the left one folded under it
                    float shake = Mathf.Sin(Time.time * 47f + s) * 0.006f;
                    g.pos = s > 0f ? hip + fwd * 0.90f + up * (shake + 0.06f) : hip + fwd * 0.50f + up * (shake - 0.03f) - right * 0.06f;
                    g.pole = s > 0f ? up : up - right * 0.7f;
                    g.rot = Quaternion.LookRotation(up * (s > 0f ? 1f : 0.55f) + fwd * 0.55f, -fwd);
                    g.time = 0.16f;
                    break;
                }
                case RE4Parkour.Move.DropKicking:
                {
                    float o = parkour.KickLanded ? 0f : 1f;
                    g.key += (int)o;
                    g.pos = hip + fwd * (0.70f + 0.21f * o) + up * (0.02f + 0.13f * o) - right * (0.02f * s);
                    g.pole = up + right * (0.3f * s);
                    g.rot = Quaternion.LookRotation(up + fwd * (0.15f - 0.3f * o), -fwd);
                    g.time = parkour.KickLanded ? 0.3f : 0.14f;
                    break;
                }
                case RE4Parkour.Move.None: case RE4Parkour.Move.WallRunning: case RE4Parkour.Move.Grappling: case RE4Parkour.Move.Vaulting:
                    on = worn;
                    if (on) OnFoot(l, hip, feet, fwd, right, ref g);
                    break;
                default:
                    on = false;
                    break;
            }
            if (!on) { l.rig.Shown = false; continue; }
            if (!l.rig.Shown) { l.glide.pos = hip - up * 0.82f + fwd * 0.05f - moved; l.glide.rot = g.rot; }
            l.glide.Follow(g, moved, false);
            l.knee = l.rig.Shown ? Vector3.Lerp(l.knee, g.pole, 1f - Mathf.Exp(-14f * dt)) : g.pole;
            l.rig.Shown = true;
            l.rig.Place(hip, l.glide.pos, l.glide.rot, l.knee);
        }
    }

    /// <summary>Standing, walking and running in step with the view's bob; drawn up a little in the air.</summary>
    void OnFoot(Leg l, Vector3 hip, Vector3 feet, Vector3 fwd, Vector3 right, ref Goal g)
    {
        float s = l.side, eye = player.Cam.transform.position.y - feet.y, low = Mathf.InverseLerp(1.6f, 1.05f, eye);
        bool wall = state == RE4Parkour.Move.WallRunning;
        if (!player.IsGrounded && !wall)
        {
            float up = Mathf.Clamp(vel.y * 0.02f, -0.06f, 0.06f), split = state == RE4Parkour.Move.Vaulting ? 0.3f : 0.13f;
            g.key += 1;
            g.pos = hip - Vector3.up * (0.76f - up - 0.24f * low) + fwd * (s > 0f ? split : -split - 0.1f);
            g.rot = Quaternion.LookRotation(fwd * 0.85f - Vector3.up * (s > 0f ? 0.25f : 0.6f), Vector3.up);
            return;
        }
        Vector3 flat = new Vector3(vel.x, 0f, vel.z);
        float speed = flat.magnitude, go = Mathf.Clamp01(speed / 2.4f), phase = (wall ? StateTime * 13f : player.StridePhase) + (s > 0f ? 0f : Mathf.PI);
        float reach = go * Mathf.Lerp(0.27f, 0.42f, Mathf.InverseLerp(2.8f, 5.5f, speed)) * (1f - 0.35f * low), lift = Mathf.Max(0f, -Mathf.Sin(phase)) * go;
        Vector3 way = speed > 0.1f ? flat / speed : fwd;
        // Crouched: one foot ahead, the other back on its toes
        Vector3 at = feet + right * ((0.10f + 0.03f * low) * s) + fwd * (Mathf.Lerp(0.03f * s, s < 0f ? 0.16f : -0.36f, low) * (1f - 0.6f * go) - 0.05f) + way * (reach * Mathf.Cos(phase));
        if (!wall) at = OnTop(at, 0.7f);
        float heel = Mathf.Max(s > 0f ? 0.45f * low * (1f - go) : 0f, lift * 0.7f);
        g.pos = at + Vector3.up * (0.10f + 0.13f * lift + 0.10f * heel);
        g.rot = Quaternion.LookRotation(fwd * (1f - 0.4f * heel) - Vector3.up * heel + right * (0.12f * s), Vector3.up);
        g.pole = fwd + right * (0.16f * s);
    }

    /// <summary>The ball of the foot on a wall, heel hanging back.</summary>
    static void ToeOnWall(Vector3 at, Vector3 inward, ref Goal g)
    {
        g.rot = Quaternion.LookRotation(inward * 0.80f + Vector3.up * 0.60f, Vector3.up * 0.80f - inward * 0.60f);
        g.pos = at - g.rot * new Vector3(0f, -0.072f, 0.165f);
    }

    /// <summary>Hanging: a foot on the wall, moved along with small steps; or dangling where there's no wall.</summary>
    void Brace(Leg l, Vector3 hip, Vector3 feet, Vector3 inward, Vector3 right, ref Goal g)
    {
        Vector3 up = Vector3.up;
        bool hop = parkour.Hopping;
        Vector3 want = feet + up * (l.side > 0f ? 0.30f : 0.20f) + right * (l.side * 0.15f);
        bool wall = Physics.Raycast(want - inward * 0.25f, inward, out var h, 0.85f, Mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.5f;
        Leg other = legs[l.side < 0f ? 1 : 0];
        if (wall && !hop)
        {
            float far = (l.plant - h.point).magnitude;
            if (last != state || !l.braced || far > 0.42f || far > 0.17f && other.glide.left < 0.3f)
            {
                Vector3 lead = l.braced ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane(h.point - l.plant, inward), 0.10f) : Vector3.zero;
                l.plant = h.point + lead;
                l.plants++;
            }
            ToeOnWall(l.plant, inward, ref g);
            g.key += l.plants;
            g.time = 0.17f; g.arc = -inward * 0.08f + up * 0.03f;
        }
        else
        {
            // One foot kicks off for a hop, the other trails a moment later
            float kick = hop ? Mathf.Sin(parkour.MoveProgress * Mathf.PI) : 0f, a = -0.12f - swing + Mathf.Sin(Time.time * 2.1f + l.side) * 0.05f;
            bool pushing = l.side < 0f == leadRight;
            g.key += 500;
            g.pos = hip - up * (0.86f - (pushing ? 0.34f : 0.14f) * kick) + inward * (Mathf.Sin(a) * -0.8f - 0.10f * kick);
            g.rot = Quaternion.LookRotation(inward * 0.85f - up * 0.50f, up);
            g.time = 0.15f;
        }
        l.braced = wall && !hop;
    }

    void OnDisable()
    {
        if (!root) return;
        foreach (var a in arms) a.rig.Shown = false;
        foreach (var l in legs) l.rig.Shown = false;
        launcher.gameObject.SetActive(false);
        foreach (var g in lineGrips) g.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (root) Destroy(root.gameObject);
    }
}
