using UnityEngine;

/// <summary>
/// Dying Light 2–style parkour layered on RE4Player:
/// - Jump (Space) with coyote time + input buffer, sprint-jump momentum, low air control.
/// - Lunge: jump while heading for an edge close in front of you and you leap off it, about 40% further than a sprint jump.
/// - Climb / mantle: jump at (or hold Space in the air against) a ledge up to ~2.3 m above your feet.
/// - Vault: sprint + jump at a low, thin obstacle to hop over it without losing speed.
///   Vault launch: press Space during (or just after) a vault to fling yourself forward. Not off a climb or mantle:
///   tapping Space to get up a wall mustn't throw you off the roof.
/// - Vertical wall run: jump at a tall wall head-on holding Space + forward to run up it (once per airtime),
///   then mantle the top or grab the highest handhold in reach. Shift makes it win over grabbing a low hold.
///   Shift + Space while hanging: pull up and run up the wall to the next hold / ledge above.
///   Another Space on the way up does nothing, unless you look away (aimed leap) or hold S (kick back off the wall).
/// - Free climb (Assassin's Creed style): hold Space + forward in the air, or fall pushing forward, against a wall
///   with handholds (anything sticking out ~5 cm+: sills, lintels, trim bands, crate lips, wall tops) to grab one.
///   While hanging: W climbs to the next hold up (or mantles onto the top), S climbs down, both across to one beside you
///   if there's none in line, A/D shimmies along. Space leaps to the hold you're looking at, else further up, or sideways when holding A/D.
///   Crouch lets go, and you drop until you let go of W or hold Space.
/// - Aimed leap: on any wall (hanging, running up or along it, sliding down it) look away from it and press Space to
///   jump to what you're looking at: a hold or ledge (you catch it by yourself), a wall, a roof, the ground. A marker
///   shows where you'll end up; without one you jump as far as you can that way. Look round while running up a wall
///   and you cling to it for a moment at the top of the run. The wall you land on can be run up in turn.
/// - Wall run: hold Shift + forward and jump at a wall (facing it with Space held you go up it instead). Space = wall jump off it
///   (which chains into another wall run while Shift is still held).
/// - Wall slide: falling, push against a smooth wall (nothing on it to grab) and you slow to a crawl down it.
///   Any direction will do, back to the wall included. Stop pushing or hold crouch to drop.
/// - Vault over zombies: run at a standing zombie and press Space to spring off its shoulders over its head,
///   knocking it down behind you.
/// - Drop kick: F while sprinting. Leap feet-first; zombies you hit fly off as ragdolls, sweeping away the ones
///   they fly into (and get back up where they land, unless it killed them). You land on your back and spring up.
/// - Ziplines (<see cref="RE4Zipline"/>): jump at the cable to grab it; you ride it the way you're looking,
///   faster downhill. Space jumps off with your speed, crouch drops; you let go by yourself at the end.
/// - Swing bars (<see cref="RE4Bar"/>): jump at the bar to grab it and swing round it (W pumps); Space lets go
///   and flings you forward and up. Crouch drops.
/// - Poles and bars (<see cref="RE4Pipe"/>: scaffolding, rails, lattice, lamp posts, ladders): jump at one holding Space
///   to climb it (RE4ParkourPipes.cs).
/// - Slide: crouch while sprinting, or hold crouch in the air (or through a vault, climb or roll) to come down sliding.
///   Landing in a slide and jumping out of one each add a little speed, up to a limit, so jump, slide, jump carries
///   further and further. Slopes speed you up well past that; ramps throw you off the top. Steer by looking or with
///   A/D, S brakes. Sheet-metal chutes (<see cref="RE4Slick"/>) take you by themselves if you sprint onto them.
///   Sliding into zombies sweeps their legs: they topple over as ragdolls.
/// - Landing: big falls cause a hard landing (slowdown) or damage. Press crouch just before
///   touching down for a safety roll that cancels both; come down on a slope in a slide and it takes the fall for you.
/// - Grappling hook (E while looking at a surface in range):
///   * Ledge (a top you can stand on, or the wall or cornice within 2.5 m below it): tap E to zip up and mantle over.
///     Light poles (<see cref="RE4Perch"/>) count as ledges: hook the pole to land on its cap, or the
///     arm / lamp head to swing from it.
///     E again or Space cancels.
///   * Anything else with room to swing under it (beams, undersides, walls you pass alongside): hold E to swing.
///     Steer with WASD, let go of E to fly off with your momentum, Space to jump off with a boost.
/// - Paraglider: press Shift in the air (2.5 m+ off the ground) to open it, or Space again when it's a long way down.
///   Look to steer. Look down to dive and pick up speed, up to turn that speed back into height. W flies a little faster,
///   S brakes (and flares), A/D drift. Updraft vents (<see cref="RE4Updraft"/>) carry you up; hold S to stay in one.
///   Space or crouch stows it; so does landing. Push forward into a ledge to grab it.
/// RE4Player calls <see cref="Tick"/> once per frame from its movement step.
/// </summary>
[RequireComponent(typeof(RE4Player))]
public partial class RE4Parkour : MonoBehaviour
{
    [Header("Jump")]
    public float jumpSpeed = 7f;
    public float coyoteTime = 0.15f;
    public float jumpBuffer = 0.15f;
    public float sprintJumpBoost = 1.1f;
    [Tooltip("Fraction of ground acceleration available in the air.")]
    public float airControl = 0.15f;

    [Header("Lunge (jumping off a ledge)")]
    [Tooltip("Jump with the edge this close ahead and the jump becomes a lunge.")]
    public float lungeEdgeDistance = 1.4f;
    [Tooltip("It has to drop at least this far to count as an edge.")]
    public float lungeMinDrop = 1f;
    [Tooltip("Take-off speed at a sprint (about 5.5 m on the flat; a sprint jump goes 4 m) and at a walk or from standing (3.5 m).")]
    public float lungeSpeed = 8.4f, lungeWalkSpeed = 5.5f;

    [Header("Momentum")]
    [Tooltip("In the air, speed above your run speed bleeds off this fast (m/s²) while you keep pushing that way.")]
    public float airMomentumDrag = 1.5f;
    [Tooltip("On the ground, speed carried in from a landing, vault, slide or roll eases back to run speed this fast (m/s²).")]
    public float momentumDecay = 2.5f;
    public float momentumMaxCarry = 12f;
    [Tooltip("Tall climbs keep this fraction of your run-up speed coming over the top (low ones keep nearly all of it).")]
    public float climbMomentumKeep = 0.7f;
    [Tooltip("Grabs (cables, bars) ease from where you were into the hang over this long.")]
    public float grabBlendTime = 0.25f;

    [Header("Ledge Assist")]
    [Tooltip("In the air, ledges and holds this much further away / higher still count.")]
    public float ledgeAssistReach = 0.4f, ledgeAssistUp = 0.35f;

    [Header("Climb / Mantle")]
    public float minClimbHeight = 0.45f;
    public float maxClimbHeight = 2.3f;
    public float climbCheckDistance = 0.9f;

    [Header("Vault")]
    public float maxVaultHeight = 1.3f;
    public float maxVaultDepth = 1.4f;
    public float vaultMinSpeed = 2.5f;
    [Tooltip("The faster you run, the earlier a jump press catches the ledge ahead (metres of reach per m/s).")]
    public float ledgeReachPerSpeed = 0.12f;
    [Tooltip("Keep Space held while sprinting and you flow over low obstacles without another press.")]
    public bool holdToVault = true;

    [Header("Vault Over Zombies")]
    public float zombieVaultRange = 2.2f;
    [Tooltip("You come down this far past it...")]
    public float zombieVaultLandDistance = 0.75f;
    [Tooltip("...having cleared its feet by this much (1.9 where the ceiling is too low).")]
    public float zombieVaultHeight = 2.25f;

    [Header("Vault Launch")]
    [Tooltip("At least this fast (faster if you already were), and this hard upward: about 5.5 m, 1.4 m high, off a ledge.")]
    public float vaultLaunchSpeed = 7.6f;
    public float vaultLaunchUp = 7.4f;
    [Tooltip("Press Space this long after a vault ends and it still launches.")]
    public float vaultLaunchWindow = 0.2f;
    [Tooltip("How fast the launch speed bleeds off in the air (1/s).")]
    public float vaultLaunchDrag = 0.25f;

    [Header("Vertical Wall Run")]
    public float wallClimbSpeed = 7.5f;
    public float wallClimbTime = 0.7f;
    [Tooltip("Upward speed at the end of the run, as a fraction of the start.")]
    public float wallClimbEndFraction = 0.3f;
    [Tooltip("Facing the wall within this angle, with Space held, you run up it; further round and it's a run along it.")]
    public float wallClimbFacing = 35f;
    [Tooltip("The shorter run from hanging (Shift + Space).")]
    public float hangClimbSpeed = 8f, hangClimbTime = 0.45f;

    [Header("Free Climb")]
    [Tooltip("How far a lip must stick out from the face above it to count as a handhold.")]
    public float holdMinDepth = 0.05f;
    [Tooltip("Holds between these heights above your feet can be grabbed from the air.")]
    public float grabMinHeight = 1.4f, grabMaxHeight = 2.5f;
    [Tooltip("Hands are this far above your feet while hanging.")]
    public float hangHandHeight = 1.85f;
    [Tooltip("W reaches holds up to this far above the current one; Space leaps up to climbLeapReach.")]
    public float climbReachUp = 2f, climbLeapReach = 2.8f;
    public float climbReachDown = 1.8f;
    [Tooltip("With nothing straight above (or below), W (or S) also reaches holds up to this far to either side.")]
    public float climbReachSide = 1.2f;
    public float climbLeapSide = 2f;
    public float shimmySpeed = 1.8f;
    public float climbHopTime = 0.22f;
    public float wallEjectSpeed = 6.5f, wallEjectUp = 5.5f;
    public float cornerTime = 0.4f;

    [Header("Aimed Leap (Space, looking away from the wall)")]
    [Tooltip("At most this fast across, and this hard upward: about 6 m to something level with you, or 1.4 m up.")]
    public float leapSpeed = 8.5f;
    public float leapUp = 7.5f;
    [Tooltip("How far off the thing you're looking at can be, and how near the crosshair has to pass to it.")]
    public float leapRange = 16f, leapAimAssist = 0.3f;
    [Tooltip("Looking round while running up a wall or sliding down it, you hold on this long.")]
    public float wallClingTime = 0.7f;
    [Tooltip("Space this long after coming off a wall still jumps from it.")]
    public float leapGrace = 0.25f;

    [Header("Wall Run")]
    public float wallRunMinSpeed = 3.5f;
    public float wallRunMaxTime = 1.3f;
    public float wallRunGravityScale = 0.25f;
    public float wallJumpOut = 4.5f;
    public float wallJumpUp = 6.5f;
    [Tooltip("Speed along the wall blends to the run speed at this rate (1/s).")]
    public float wallRunBlend = 10f;
    [Tooltip("Lose the wall for this long (a window, a gap) before the run ends.")]
    public float wallRunGrace = 0.12f;
    [Tooltip("Wall-jump onto another wall within this long to chain runs; each link adds wallChainBonus speed.")]
    public float wallChainWindow = 1.2f, wallChainBonus = 0.6f, wallChainMaxSpeed = 11f;

    [Header("Wall Slide")]
    [Tooltip("Falling and pushing against a smooth wall, you slide down it this fast (m/s)...")]
    public float wallSlideSpeed = 2f;
    [Tooltip("...and a faster fall is braked to it this hard (m/s²).")]
    public float wallSlideBrake = 25f;
    [Tooltip("Speed along the wall rubs off at this rate (1/s).")]
    public float wallSlideDrag = 6f;

    [Header("Drop Kick")]
    public float dropKickSpeed = 11f;
    public float dropKickUp = 4f;
    [Tooltip("Launch speed given to a zombie you hit (on top of a bit of lift).")]
    public float dropKickLaunch = 11f, dropKickLift = 3.5f;
    public int dropKickDamage = 3;
    [Tooltip("Time on your back after landing before you can move again.")]
    public float dropKickRecover = 0.35f;

    [Header("Zipline")]
    [Tooltip("Hands are this far above your feet on the cable / bar.")]
    public float zipHandHeight = 2f;
    public float zipGrabRadius = 0.9f;
    public float zipBaseSpeed = 9f, zipMaxSpeed = 18f, zipMinSpeed = 5f;
    [Tooltip("Extra speed per unit of downhill slope.")]
    public float zipSlopeSpeed = 30f;
    public float zipAccel = 8f;
    [Tooltip("You slow to this speed coming up to the end post.")]
    public float zipExitSpeed = 6.5f, zipBrake = 25f;

    [Header("Swing Bar")]
    public float barGrabRadius = 0.75f;
    [Tooltip("Bar to feet while hanging (the pendulum's length).")]
    public float barRadius = 1.9f;
    public float barPump = 2.5f;
    public float barLaunchSpeed = 9f, barLaunchUp = 8f;

    [Header("Slide")]
    [Tooltip("A slide out of a sprint surges to this speed.")]
    public float slideSpeed = 8.8f;
    [Tooltip("Landing in a slide (hold crouch in the air) and jumping out of one each add this much speed (m/s)...")]
    public float slideLandBoost = 1.5f;
    public float slideJumpBoost = 0.8f;
    [Tooltip("...but never beyond this. Slopes go faster.")]
    public float slideBoostCap = 10.5f;
    [Tooltip("Straight after a slide on the flat the next surge is weaker; it's back to full after this long, or at once after a jump.")]
    public float slideRecover = 0.9f;
    [Tooltip("Slowdown on the flat (m/s²): it glides at first, then bites.")]
    public float slideGlide = 2.2f, slideFriction = 5.5f;
    public float slideGlideTime = 0.45f;
    [Tooltip("Extra slowdown holding S.")]
    public float slideBrake = 14f;
    [Tooltip("Speed gained per unit of downhill slope (m/s²).")]
    public float slideSlopeAccel = 18f;
    public float slideMaxSpeed = 15f, slideMaxTime = 3f;
    public float slideEndSpeed = 3f;
    [Tooltip("Turning toward where you look, and with A/D (deg/s).")]
    public float slideSteer = 110f, slideCarve = 70f;
    [Tooltip("Sliding off an edge throws you up this fast, like a jump. Off the top of a ramp it's as fast as you were climbing.")]
    public float slideEdgeHop = 2.5f, slideRampMax = 7f;
    public int slideTackleDamage = 1;

    [Header("Grappling Hook")]
    public float hookRange = 28f;
    [Tooltip("Anchor must be at least this far above your feet.")]
    public float hookMinHeight = 1.5f;
    public float hookTravelSpeed = 70f;
    [Tooltip("The rope reels in to this fraction of its starting length, or further if your feet would touch at the bottom of the swing...")]
    public float hookReelFraction = 0.7f;
    [Tooltip("...but never shorter than this. Anchors too low for that can't be swung from.")]
    public float hookMinRope = 2.5f;
    public float hookReelSpeed = 7f;
    [Tooltip("Your feet pass this far above the ground at the bottom of the swing, and are kept this far off it on the way.")]
    public float hookGroundClear = 0.6f;
    [Tooltip("Hooking something from the ground lifts you off it this fast.")]
    public float hookLift = 4.5f;
    public float swingAcceleration = 9f;
    public float hookMaxSpeed = 24f;
    public float hookJumpBoost = 5f;
    [Tooltip("Initial tug toward the anchor when the hook bites (swing).")]
    public float hookYank = 5f;
    [Tooltip("Aim forgiveness: radius of the fallback sphere cast.")]
    public float hookAimAssistRadius = 0.4f;
    [Tooltip("Hitting a wall this far below its top still counts as hooking the ledge.")]
    public float hookLedgeSnap = 2.5f;
    public float hookZipSpeed = 18f;
    public float hookZipAccel = 70f;
    public float hookCooldown = 0.2f;
    [Tooltip("Pressing E this long before there's something to hook still fires.")]
    public float hookBuffer = 0.25f;

    [Header("Paraglider")]
    public float glideMinHeight = 2.5f;
    [Tooltip("Pressing the key this long before the glider can open still opens it.")]
    public float glideBuffer = 0.35f;
    [Tooltip("Flying speed hands off; W adds a little, S takes some off.")]
    public float glideSpeed = 9f, glidePushExtra = 1f, glideSlowExtra = 3.5f;
    [Tooltip("How fast you sink, and how fast holding S.")]
    public float glideSink = 2.2f, glideSlowSink = 1.6f;
    public float glideStrafe = 3f;
    public float glideAccel = 8f;
    [Tooltip("Speed above that bleeds off this fast (m/s², more the faster you go); S brakes this hard.")]
    public float glideDrag = 1.2f, glideBrake = 9f;
    [Tooltip("The heading swings round to where you look at up to this rate (deg/s), easing in and out over this long.")]
    public float glideTurnRate = 170f, glideTurnTime = 0.16f;
    [Tooltip("Looking down this far (degrees) starts a dive; this far is a full one.")]
    public float glideDiveFrom = 20f, glideDiveFull = 60f;
    [Tooltip("Extra sink rate in a full dive, and how much of that height comes back as speed (0-1).")]
    public float glideDiveSink = 6.3f, glideDiveGain = 0.95f;
    [Tooltip("How steeply pulling up climbs: m/s for every m/s above flying speed.")]
    public float glideClimb = 1.3f;
    [Tooltip("How hard an updraft eases you towards its middle (m/s).")]
    public float glideUpdraftPull = 3f;
    [Tooltip("How hard opening the glider brakes a fall (m/s²).")]
    public float glideOpenBrake = 30f;

    [Header("Landing")]
    public float hardLandingSpeed = 9f;
    public float fallDamageSpeed = 14f;
    public float fallDamagePerMetrePerSecond = 7f;
    public float rollBufferTime = 0.4f;
    public float rollTime = 0.6f;
    [Tooltip("Run speed coming out of a safety roll; eases back to normal (see momentumDecay).")]
    public float rollBoostSpeed = 9f;

    [Header("Hang Extras")]
    [Tooltip("Shimmy speeds up / slows down this fast (m/s²).")]
    public float shimmyAccel = 9f;

    public enum Move { None, Climbing, Vaulting, WallRunning, Sliding, Rolling, Grappling, Gliding, Hanging, WallClimbing, DropKicking, Ziplining, Swinging, PoleClimbing, BarHanging }
    public enum Control { Normal, NoGravity, Override }

    public Move State { get; private set; }
    public bool BlocksAim => State != Move.None;
    /// <summary>Sliding / rolling: use the crouched capsule.</summary>
    public bool LowStance => State == Move.Sliding || State == Move.Rolling;
    public float CameraPitch { get; private set; }
    public float CameraRoll { get; private set; }
    public float EyeOffset { get; private set; }
    /// <summary>Extra field of view (degrees): kicks on launches and hits, plus a widening at high speed.</summary>
    public float FovKick => fovKick + speedFov;
    /// <summary>Camera shake (degrees of pitch / roll), added on top of everything else.</summary>
    public float ShakePitch { get; private set; }
    public float ShakeRoll { get; private set; }
    public bool HookTargetValid { get; private set; }

    // ---- For the body you see (RE4ClimbBody) ----
    /// <summary>The gun hand is needed for the scenery (hanging, mantling, vaulting...): the weapon is stowed.</summary>
    public bool HandsBusy => State == Move.Hanging || State == Move.Climbing || State == Move.Vaulting
                             || State == Move.Ziplining || State == Move.Swinging || State == Move.WallClimbing || State == Move.Gliding
                             || State == Move.WallRunning && wallSide > 0f || OnPipe;
    /// <summary>The lip the hands are on (or heading for, mid-hop), at the hold's top height.</summary>
    public Vector3 GripPoint => holdPoint;
    /// <summary>Into the wall at the grip.</summary>
    public Vector3 GripInward => holdInward;
    /// <summary>Where the hands were before the current hop.</summary>
    public Vector3 GripPrev { get; private set; }
    public Vector3 GripPrevInward { get; private set; }
    public bool Hopping => (State == Move.Hanging || OnPipe) && hopping;
    /// <summary>0..1 through the current hop, mantle or vault.</summary>
    public float MoveProgress => State == Move.Hanging || OnPipe
        ? (hopping ? Mathf.Clamp01((Time.time - hopStart) / hopDur) : 1f)
        : Mathf.Clamp01((Time.time - moveStart) / Mathf.Max(moveDur, 1e-3f));

    /// <summary>Seconds the current hop lasts.</summary>
    public float HopTime => hopDur;
    /// <summary>The wall being run along or up: out of it, which side it's on (1 right, -1 left) and the way along it.</summary>
    public Vector3 WallNormal => WallSliding ? wallSlideNormal : State == Move.WallClimbing ? vrNormal : wallNormal;
    public float WallSide => wallSide;
    public Vector3 WallRunDir => runDir;
    /// <summary>Seconds into the run up a wall; stands still while you cling there looking round.</summary>
    public float WallClimbTime => Mathf.Min(Time.time - vrStart, vrDur);
    /// <summary>The zipline trolley's handle bar: its middle, z along the ride.</summary>
    public Transform ZipHandle => zipHandle;
    /// <summary>The bar being swung on: where it's held, the way the swing goes, the angle from straight down and its speed (radians).</summary>
    public Vector3 BarPoint => barPoint;
    public Vector3 BarDir => barDir;
    public float BarAngle => barAngle;
    public float BarSpeed => barOmega;
    /// <summary>What the hook is aimed at or stuck in, and where the launcher's muzzle is.</summary>
    public Vector3 HookPoint => anchor;
    public Vector3 HookMuzzle => HandPos;
    public float HookFiredAt => hookFiredAt;
    public Vector3 SlideDir => slideDir;
    /// <summary>Speed of the slide in progress (m/s), and how hard it's turning (deg/s, + is right).</summary>
    public float SlideSpeed => State == Move.Sliding ? slideSpd : 0f;
    public float SlideTurn => State == Move.Sliding ? slideTurn : 0f;
    /// <summary>
    /// Pushing against a smooth wall on the way down (see <see cref="TryWallSlide"/>), and how fast you're going (m/s).
    /// Not a <see cref="Move"/>: your hands stay free to shoot, and every other move can start from it.
    /// </summary>
    public bool WallSliding { get; private set; }
    public float WallSlideFall { get; private set; }
    /// <summary>On your back after a drop kick.</summary>
    public bool KickLanded => State == Move.DropKicking && dkLandedAt > 0f;
    /// <summary>Shifts the view (world space): hanging from a bar, your head goes with the swing.</summary>
    public Vector3 ViewLean { get; private set; }

    /// <summary>The paraglider's steering handles, just in front of your eyes; the inside one is pulled down in a turn.</summary>
    public Vector3 GliderHandle(float side)
    {
        float pull = Mathf.Clamp(glideBank * side / 45f, -0.4f, 1f) * 0.10f;
        return player.CamPivot.position + transform.forward * 0.36f + transform.right * (0.27f * side) + Vector3.up * (0.13f - pull);
    }

    const int Mask = ~(1 << 2); // everything but Ignore Raycast (the player)

    RE4Player player;
    CharacterController cc;

    float lastGrounded = -10f, jumpPressedAt = -10f, rollPressedAt = -10f;
    bool prevGrounded = true, wallClimbUsed;

    // Climb / vault (scripted movement): one curve that starts at the speed you came in with and ends at exitVel
    Vector3 exitVel, pathFrom, pathTo, pathV0;
    bool offZombie;                    // springing off a zombie: the leap out of it can come right at the top
    float pathVy0, pathApex, pathRise; // feet go up to pathApex over pathRise seconds...
    bool pathFall;                     // ...then drop away under gravity (vaults), instead of settling on the spot
    bool softLanding;                  // the drop off a vault never counts as a hard landing
    float moveStart, moveDur;

    // Velocity going into this frame: what a grab, climb or vault starts from
    Vector3 entryVel, lastTickPos;
    float lastTickDt;

    // Free climb: holdPoint is the lip of the hold (on its front face, at its top height)
    Vector3 holdPoint, holdInward, hopFrom, hopTo, hopVel, hangPos;
    float hopStart, hopDur, regrabAt, hopYaw, hopYawDone, nextCornerTry, nextSideTry, shimmyV, lastGroundY;
    bool hopping;
    bool dropping;                      // let go with crouch, W still down: that W doesn't grab anything on the way

    // Wall run
    Vector3 wallNormal, runDir;
    Vector3 runVel;
    float runSpeed, wallRunStart, lastWallJump = -10f, wallSide, wallLostAt, wallRunEndedAt = -10f;
    bool jumpedThisAir;
    Vector3 lastWallNormal;
    int wallChain;

    // Wall slide
    Vector3 wallSlideNormal;
    float wallSlideTouch = -10f;

    // Vertical wall run
    Vector3 vrNormal;
    float vrStart, vrDur, vrSpeed, vrMinHoldY, vrLostAt, autoGrabUntil = -10f;

    // Vault launch
    Vector3 launchVel;
    float launchStart, vaultEndedAt = -10f;
    bool launching;
    float lungedAt = -10f;

    // Aimed leap
    struct Leap
    {
        public Vector3 vel;             // take-off
        public float time;              // in the air
        public Vector3 feet, mark;      // where your feet end up, and the spot to show
        public bool hang;               // there's a hold there to catch:
        public Vector3 hold, inward;
    }
    Leap leapTo;
    bool leaping, leapMarked;           // leaping: the launch in progress is an aimed one
    float leapUntil = -10f, offWallAt = -10f, wallSlidePushed = -10f;
    Vector3 offWallNormal, leaptFrom, leapMark;

    // Zipline
    RE4Zipline zip;
    float zipS, zipSign, zipSpeed, zipRegrabAt;
    Transform trolley, zipHandle;

    // Swing bar
    RE4Bar bar;
    Vector3 barPoint, barDir;
    float barAngle, barOmega, barStart;

    // Drop kick
    Vector3 dkVel;
    float dkStart, dkLandedAt;
    bool dkHitAny;
    readonly System.Collections.Generic.HashSet<RE4Target> dkHit = new System.Collections.Generic.HashSet<RE4Target>();
    static readonly Collider[] dkCols = new Collider[32];
    AudioSource dkSrc;
    Sfx.Bank kickSfx;

    // Slide / roll
    Vector3 slideDir, rollDir;
    float rollStart, rollSpeed;
    float slideStart, slideFlatSince, slideEndedAt = -10f, slideJumpedAt = -10f;
    float slideSpd, slideSurge, slideSurgeRate, slideGrade, slideTurn, slideRamp;
    int slideChain;
    Vector2 moveInput;

    // Momentum: ground speed held above run speed, easing back down
    float carrySpeed;
    Vector3 airPlanar; // horizontal velocity on the last airborne frame (landing momentum)

    // Grab blending (cables, bars): offset from the hang pose (and the speed it had) that eases away
    Vector3 grabOffset, grabVel;
    float grabBlendStart = -10f, grabBlendDur = 0.25f;

    // Grappling hook
    Vector3 hookTarget, anchor, swingVel;
    float hookFiredAt, hookTravelTime, ropeLength, ropeTarget, groundedSince, hookReadyAt, hookPressedAt = -10f, hookGraceUntil = -10f;
    bool hookAttached, hookPaused;
    LineRenderer rope;
    Transform hookHead;
    AudioSource hookSfx, reelSrc;
    AudioClip hookFireClip, hookTautClip, hookReleaseClip;
    Sfx.Bank hookBiteSfx, poleBiteSfx, poleSwaySfx;
    bool hookTargetPerch, anchorPerch; // hooked a lamp post: it clangs, and sways when you land on top

    // Paraglider
    Vector3 glideDir, glideVel, glideDrift;       // heading; flat velocity asked for; the sideways part of it (A/D, updrafts)
    float glideAir, glideTurn;                    // airspeed; how fast the heading is turning (deg/s)
    float glideStart, glideBank, glideTilt, glideJolt, gliderYaw, glidePressedAt = -10f;
    bool glideMoved, glideBySpace;
    AudioClip gliderOpenClip, gliderCloseClip;
    Transform glider;
    LineRenderer[] gliderLines;
    Transform[] gliderTips;

    float landDip, rollPitch0;
    float fovKick, speedFov, trauma;
    string popup;
    float popupUntil;
    GUIStyle popupStyle, hintStyle;

    void Awake()
    {
        player = GetComponent<RE4Player>();
        cc = GetComponent<CharacterController>();

        rope = new GameObject("GrappleRope").AddComponent<LineRenderer>();
        rope.sharedMaterial = Prims.Unlit(new Color(0.15f, 0.13f, 0.1f));
        rope.positionCount = 2;
        rope.startWidth = 0.012f;
        rope.endWidth = 0.02f;
        rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rope.enabled = false;
        hookHead = Prims.Make(PrimitiveType.Cube, null, Vector3.zero, new Vector3(0.08f, 0.08f, 0.14f),
                              Prims.Lit(new Color(0.4f, 0.4f, 0.42f)), false).transform;
        hookHead.name = "GrappleHook";
        hookHead.gameObject.SetActive(false);

        hookSfx = gameObject.AddComponent<AudioSource>();
        hookSfx.playOnAwake = false;
        hookSfx.spatialBlend = 0f;
        hookSfx.priority = 20;
        reelSrc = gameObject.AddComponent<AudioSource>();
        reelSrc.playOnAwake = false;
        reelSrc.loop = true;
        reelSrc.spatialBlend = 0f;
        reelSrc.priority = 30;
        reelSrc.clip = Sfx.GrappleReel();
        hookFireClip = Sfx.GrappleFire();
        hookTautClip = Sfx.GrappleTaut();
        hookReleaseClip = Sfx.GrappleRelease();
        hookBiteSfx = Sfx.GrappleBite();
        poleBiteSfx = Sfx.PoleBite();
        poleSwaySfx = Sfx.PoleSway();

        BuildGlider();
        // Zipline trolley: a pulley block on the cable, a short strap and a handle bar just ahead of and above your eyes.
        trolley = new GameObject("ZipTrolley").transform;
        var trolleyMat = Prims.Lit(new Color(0.17f, 0.17f, 0.19f));
        Prims.Make(PrimitiveType.Cube, trolley, new Vector3(0f, -0.01f, 0f), new Vector3(0.055f, 0.085f, 0.17f), trolleyMat, false);
        for (int k = -1; k <= 1; k += 2)
            Prims.Make(PrimitiveType.Cylinder, trolley, new Vector3(0f, 0.035f, 0.05f * k), new Vector3(0.07f, 0.012f, 0.07f), RE4WeaponLook.Metal(0.35f, 0.34f, 0.32f), false, Quaternion.Euler(0f, 0f, 90f));
        zipHandle = new GameObject("Handle").transform;
        zipHandle.SetParent(trolley, false);
        zipHandle.localPosition = new Vector3(0f, -0.15f, 0f);
        var across = Quaternion.Euler(0f, 0f, 90f);
        Prims.Make(PrimitiveType.Cube, zipHandle, new Vector3(0f, 0.055f, 0f), new Vector3(0.030f, 0.11f, 0.012f), trolleyMat, false);
        Prims.Make(PrimitiveType.Cylinder, zipHandle, Vector3.zero, new Vector3(0.028f, 0.21f, 0.028f), RE4WeaponLook.Metal(0.30f, 0.30f, 0.31f), false, across);
        var rubber = RE4WeaponLook.Polymer(0.05f, 0.05f, 0.05f);
        for (int side = -1; side <= 1; side += 2)
        {
            Prims.Make(PrimitiveType.Cylinder, zipHandle, new Vector3(0.135f * side, 0f, 0f), new Vector3(0.033f, 0.062f, 0.033f), rubber, false, across);
            Prims.Make(PrimitiveType.Cylinder, zipHandle, new Vector3(0.207f * side, 0f, 0f), new Vector3(0.042f, 0.005f, 0.042f), rubber, false, across);
        }
        foreach (var r in trolley.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trolley.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ main step

    public Control Tick(Vector2 move, ref Vector3 planarVel, ref float vy, float dt)
    {
        // How fast we really moved last frame (planarVel still reads full speed while pushing into a wall).
        Vector3 actual = lastTickDt > 0f ? (transform.position - lastTickPos) / lastTickDt : Vector3.zero;
        lastTickPos = transform.position;
        lastTickDt = dt;
        entryVel = Vector3.ClampMagnitude(new Vector3(planarVel.x, 0f, planarVel.z), new Vector2(actual.x, actual.z).magnitude + 1f);
        entryVel.y = cc.enabled && cc.isGrounded ? 0f : vy;

        Control c = TickInner(move, ref planarVel, ref vy, dt);
        if (!(cc.enabled && cc.isGrounded)) airPlanar = new Vector3(planarVel.x, 0f, planarVel.z);
        UpdateLeapMark();
        UpdateCameraFx(new Vector3(planarVel.x, 0f, planarVel.z).magnitude, dt);
        UpdateRope();
        UpdateGlider();
        UpdateTrolley();
        return c;
    }

    Control TickInner(Vector2 move, ref Vector3 planarVel, ref float vy, float dt)
    {
        float now = Time.time;
        bool input = player.InputLocked;
        bool grounded = cc.enabled && cc.isGrounded;
        float airTime = now - lastGrounded;
        moveInput = move;
        WallSliding = false;

        if (grounded) { lastGrounded = now; lastGroundY = transform.position.y; wallClimbUsed = false; jumpedThisAir = false; wallChain = 0; leaptFrom = Vector3.zero; glidePressedAt = -10f; }
        if (grounded && prevGrounded) softLanding = false;
        if (input && GameInput.JumpPressed) jumpPressedAt = now;
        bool jumpBuffered = now - jumpPressedAt <= jumpBuffer;
        bool jumpHeld = input && GameInput.Jump;
        if (grounded && prevGrounded || jumpHeld || move.y <= 0.1f || State != Move.None) dropping = false; // (brushing a ledge isn't landing)

        // Landing (vy still holds the impact speed this frame)
        if (grounded && !prevGrounded && State != Move.Climbing && State != Move.Vaulting) OnLand(-vy, airTime, ref planarVel);
        prevGrounded = grounded;

        pipeAhead = grounded && State == Move.None && input && !player.IsAiming && !player.ActionLocked && !player.IsSprinting && !player.BuildMode
                    && FindPipe(Flat(transform.forward), out _, out _, out _, out _);

        if (dropping) planarVel -= holdInward * Mathf.Max(0f, Vector3.Dot(planarVel, holdInward)); // nor steer you back in onto the sills below
        if (launching) TickLaunch(grounded, ref planarVel, dt);
        TickCarry(move, grounded, ref planarVel, dt);

        // Grappling hook: fire at whatever the crosshair is on
        UpdateHookTarget();
        if (input && GameInput.GrapplePressed) hookPressedAt = now;
        if (input && HookTargetValid && now - hookPressedAt <= hookBuffer && (hookTargetIsLedge || GameInput.Grapple))
            FireHook();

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
            case Move.Grappling:
                return TickGrapple(move, jumpBuffered, grounded, ref planarVel, ref vy, dt);
            case Move.Gliding:
                return TickGlide(move, jumpBuffered, grounded, ref planarVel, ref vy, dt);
            case Move.Hanging:
                return TickHang(move, jumpBuffered, ref planarVel, ref vy, dt);
            case Move.WallClimbing:
                return TickWallClimb(move, jumpBuffered, grounded, ref planarVel, ref vy, dt);
            case Move.DropKicking:
                return TickDropKick(grounded, ref planarVel, ref vy, dt);
            case Move.Ziplining:
                return TickZipline(jumpBuffered, ref planarVel, ref vy, dt);
            case Move.Swinging:
                return TickBar(move, jumpBuffered, ref planarVel, ref vy, dt);
            case Move.PoleClimbing:
            case Move.BarHanging:
                return TickPipe(move, jumpBuffered, ref planarVel, ref vy, dt);
        }

        if (!input || player.ActionLocked) return Control.Normal;

        // F while sprinting: drop kick.
        if (GameInput.MeleePressed && GameInput.Sprint && move.y > 0.1f && !player.IsAiming
            && new Vector3(planarVel.x, 0f, planarVel.z).magnitude >= 3f)
        {
            StartDropKick(grounded, ref planarVel, ref vy);
            return Control.Normal;
        }

        // Sprinting down a chute: your feet go from under you.
        if (grounded && player.IsSprinting && !jumpBuffered && now - slideEndedAt > 0.3f && OnChute(planarVel))
        {
            BeginSlide(Flat(planarVel), planarVel.magnitude, 1f);
            return TickSlide(jumpBuffered, grounded, ref planarVel, ref vy, dt);
        }

        // Space right after a vault: launch off it, unless there's something to climb right in front (then flow on up it).
        if (jumpBuffered && now - vaultEndedAt <= vaultLaunchWindow)
        {
            if (TryClimbOrVault(planarVel, Flat(transform.forward), !grounded))
            {
                jumpPressedAt = -10f;
                return Control.Override;
            }
            VaultLaunch(ref planarVel, ref vy);
            return Control.Normal;
        }

        // Jump pressed running at a zombie → vault over it.
        if (jumpBuffered && (grounded || now - lastGrounded <= coyoteTime) && TryVaultZombie(planarVel))
        {
            jumpPressedAt = -10f;
            return Control.Override;
        }

        // Jump pressed at a ledge/obstacle → vault or climb instead of jumping.
        if (jumpBuffered && TryClimbOrVault(planarVel, Flat(transform.forward), !grounded))
        {
            jumpPressedAt = -10f;
            return Control.Override;
        }

        // Space still held at a sprint: flow over the next low obstacle too.
        if (holdToVault && grounded && jumpHeld && !jumpBuffered && player.IsSprinting && move.y > 0.5f
            && TryClimbOrVault(planarVel, Flat(transform.forward), false, true))
            return Control.Override;

        // Airborne + holding jump + pushing forward → grab ledges as they come into reach. Ledge assist: also
        // when falling pushing forward, so a jump that comes up a little short still makes it.
        if (!grounded && move.y > 0.1f && (jumpHeld || (vy < 0f && !dropping && move.y > 0.5f && now - lastGrounded > 0.1f && now >= regrabAt))
            && TryClimbOrVault(planarVel, Flat(transform.forward), true))
            return Control.Override;

        // Jump
        if (TryJump(move, jumpBuffered, grounded, ref planarVel, ref vy)) return Control.Normal;

        if (!grounded)
        {
            // Sliding down a wall, or only just off one, and looking away from it: jump where you're looking.
            if (jumpBuffered && now - offWallAt <= leapGrace && LookingAway(offWallNormal))
            {
                LeapOff(offWallNormal, 0f, ref planarVel, ref vy);
                return Control.Normal;
            }
            // S ends a run up a wall, so S and then Space: kick back off it.
            if (jumpBuffered && move.y < -0.5f && now - offWallAt <= leapGrace)
            {
                KickOff(offWallNormal, ref planarVel, ref vy);
                return Control.Normal;
            }

            // Walked off an edge holding crouch: turn round and catch it.
            // (Walking pace only: at a run you're after a slide on the way down.)
            if (GameInput.Crouch && !jumpedThisAir && now - lastGrounded < 0.35f && vy <= 0f
                && new Vector3(planarVel.x, 0f, planarVel.z).magnitude < 4f && TryDropToHang())
                return Control.Override;

            // A cable or a bar within reach of your hands: grab it.
            bool reaching = jumpHeld || move.y > 0.1f || jumpBuffered;
            if (reaching && now >= zipRegrabAt && (TryGrabZipline(planarVel) || TryGrabBar(planarVel)))
            {
                jumpPressedAt = -10f;
                return State == Move.Ziplining ? TickZipline(false, ref planarVel, ref vy, dt)
                                               : TickBar(move, false, ref planarVel, ref vy, dt);
            }

            // Holding Space + forward head-on into a tall wall → run up it (once per airtime). With Shift held
            // this wins over grabbing a low handhold; without, holds come first.
            bool wantClimb = jumpHeld && !wallClimbUsed && move.y > 0.5f && vy > (now < leapUntil ? -8f : -3f);
            if (TryStartWallRun(move, planarVel, wantClimb, ref vy)) return Control.NoGravity;
            if (wantClimb && GameInput.Sprint && TryStartWallClimb(ref vy)) return Control.NoGravity;

            // The hold you leapt for.
            if (TryCatchLeap(move)) return Control.Override;

            // A pole or bar straight ahead, holding Space (or just after a jump): climb it. Off on an aimed leap, only if
            // you keep holding: a quick press goes where the marker was.
            bool aimed = launching && leaping && now - launchStart < 0.25f;
            if (!aimed && (jumpHeld || jumpBuffered || now < pipeReachUntil) && TryGrabPipe()) return Control.Override;

            // Shift (or Space again) in the air: open the glider (after the wall-run checks, so Shift at a wall still runs on / up it).
            if (WantsGlider(planarVel, vy))
            {
                StartGlide(planarVel, vy);
                return Control.NoGravity;
            }

            // Pushing forward into a wall (holding Space, or already falling) → grab a handhold on it.
            if (move.y > 0.1f && (jumpHeld || vy < 0f && !dropping)
                && TryGrabHold(Flat(transform.forward), float.MinValue, jumpHeld ? ledgeAssistUp : 0f))
                return Control.Override;
            if (now < autoGrabUntil && vy < 0f && TryGrabHold(-vrNormal, float.MinValue)) return Control.Override;

            if (wantClimb && TryStartWallClimb(ref vy)) return Control.NoGravity;

            // Nothing to grab and nowhere to run: slide down it.
            if (!dropping && TryWallSlide(move, ref planarVel, ref vy, dt)) return Control.NoGravity;
        }
        return Control.Normal;
    }

    bool TryJump(Vector2 move, bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy)
    {
        float now = Time.time;
        if (!jumpBuffered || !(grounded || now - lastGrounded <= coyoteTime) || vy > 0.1f) return false;
        vy = jumpSpeed;
        if (!TryLunge(move, ref planarVel) && player.IsSprinting) planarVel *= sprintJumpBoost;
        jumpedThisAir = true;
        lastGrounded = -10f;
        jumpPressedAt = -10f;
        pipeReachUntil = now + 0.25f;
        return true;
    }

    // ------------------------------------------------------------------ lunge

    /// <summary>
    /// Jumping with an edge close ahead: take off faster, so it carries further. In the air it's an ordinary jump
    /// (AirMove keeps the speed while you push on, and sheds it if you let go).
    /// </summary>
    bool TryLunge(Vector2 move, ref Vector3 planarVel)
    {
        if (move.y < 0.1f || player.IsAiming || player.IsCrouching || player.IsDashing) return false; // (careful steps stay careful)
        Vector3 dir = Flat(transform.right * move.x + transform.forward * move.y);
        Vector3 plain = planarVel * (player.IsSprinting ? sprintJumpBoost : 1f); // how an ordinary jump would take off
        if (!EdgeAhead(dir) || JumpMeetsBar(plain)) return false;

        float along = Mathf.Max(0f, Vector3.Dot(plain, dir));
        float run = Mathf.InverseLerp(player.walkSpeed, player.runSpeed, along);
        planarVel = dir * Mathf.Max(along, Mathf.Lerp(lungeWalkSpeed, lungeSpeed, run));
        lungedAt = Time.time;
        ShowPopup("LUNGE");
        Punch(6f, 0.15f);
        return true;
    }

    /// <summary>The ground ends close ahead, with a real drop (not a slope, stairs or a crack) and nothing in the way.</summary>
    bool EdgeAhead(Vector3 dir)
    {
        const float step = 0.2f;
        const int gap = 3; // this many samples in a row without ground: wide enough to be worth it
        Vector3 feet = transform.position, at = feet; // at follows the ground, so only a sudden drop counts
        int open = 0;
        for (float d = 0f; d <= lungeEdgeDistance + (gap - 1) * step + 0.01f; d += step)
        {
            at.x = feet.x + dir.x * d;
            at.z = feet.z + dir.z * d;
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var h, 0.5f + lungeMinDrop, Mask, QueryTriggerInteraction.Ignore))
            {
                if (!IsEnemy(h.collider)) at.y = h.point.y;
                open = 0;
            }
            else if (++open == gap)
                return ClearOfScenery(feet + Vector3.up * 0.6f, at + Vector3.up * 0.6f)
                    && ClearOfScenery(feet + Vector3.up * 1.5f, at + Vector3.up * 1.5f);
        }
        return false;
    }

    /// <summary>A plain jump would bring your hands to a swing bar or a cable: a lunge could sail right over it.</summary>
    bool JumpMeetsBar(Vector3 vel)
    {
        const float graze = 0.1f; // near misses count: the real arc bends a little as the speed bleeds off
        float barR = barGrabRadius + graze, zipR = zipGrabRadius + graze;
        for (float t = 0f; t <= 0.9f; t += 0.02f)
        {
            Vector3 hand = HandPoint + vel * t + Vector3.up * ((jumpSpeed + 0.5f * player.gravity * t) * t);
            foreach (var b in RE4Bar.All)
                if ((b.Closest(hand) - hand).sqrMagnitude <= barR * barR) return true;
            foreach (var z in RE4Zipline.All)
            {
                z.Closest(hand, out Vector3 pt);
                if ((pt - hand).sqrMagnitude <= zipR * zipR) return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ climb / vault

    static bool IsEnemy(Collider c) => c.GetComponent<TargetHitbox>() != null;

    bool FindLedge(out Vector3 wallPoint, out Vector3 inward, out float topY) =>
        FindLedge(transform.forward, out wallPoint, out inward, out topY);

    bool FindLedge(Vector3 fwd, out Vector3 wallPoint, out Vector3 inward, out float topY) =>
        FindLedge(fwd, climbCheckDistance, maxClimbHeight, out wallPoint, out inward, out topY);

    bool FindLedge(Vector3 fwd, float reach, float maxH, out Vector3 wallPoint, out Vector3 inward, out float topY)
    {
        wallPoint = inward = Vector3.zero;
        topY = 0f;
        Vector3 feet = transform.position;

        RaycastHit wall = default;
        bool found = false;
        // Up to 2.1 m so thin slabs at head height (fire-escape landings) still count as a wall.
        for (int i = 0; i <= 9; i++)
        {
            float y = 0.3f + 0.2f * i;
            if (Physics.Raycast(feet + Vector3.up * y, fwd, out var h, reach, Mask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(h.normal.y) < 0.3f && Vector3.Angle(-h.normal, fwd) < 50f && !IsEnemy(h.collider))
            {
                wall = h;
                found = true;
                break;
            }
        }
        if (!found || wall.collider.GetComponent<NoGrapple>()) return false; // (nothing to hold on a barricade)

        inward = -wall.normal;
        inward.y = 0f;
        inward.Normalize();

        // Look for the top a few depths in, nearest first, so thin walls (fences, railings) count too.
        for (float d = 0.06f; d <= 0.3f; d += 0.08f)
        {
            Vector3 origin = new Vector3(wall.point.x, feet.y + maxH + 0.3f, wall.point.z) + inward * d;
            if (Physics.CheckSphere(origin, 0.05f, Mask, QueryTriggerInteraction.Ignore)) return false; // wall taller than reach
            if (!Physics.Raycast(origin, Vector3.down, out var top, maxH + 0.3f, Mask, QueryTriggerInteraction.Ignore)
                || top.normal.y < 0.7f || IsEnemy(top.collider))
                continue;
            if (top.point.y < feet.y + minClimbHeight * 0.5f) continue; // past the wall, on the ground beyond

            wallPoint = wall.point;
            topY = top.point.y;
            return true;
        }
        return false;
    }

    static bool HasHeadroom(Vector3 feet, float height = 1.8f)
    {
        const float r = 0.3f;
        return !Physics.CheckCapsule(feet + Vector3.up * (r + 0.05f), feet + Vector3.up * (height - r), r, Mask,
                                     QueryTriggerInteraction.Ignore);
    }

    static readonly Collider[] inTheWay = new Collider[64];

    /// <summary>
    /// Something taller than the ledge at <paramref name="lip"/> stands on it or behind it (a wall, a post), within
    /// <paramref name="far"/> of its face and <paramref name="half"/> either side: going that way would take you through it.
    /// Looks from knee to chest height above the lip. A box, not a ray or a cast: those miss whatever they start inside.
    /// </summary>
    /// <param name="low">(Up to 0.2 over the lip still counts as the top of the obstacle.)</param>
    static bool WallBeyond(Vector3 lip, Vector3 inward, float far, float half, float low = 0.22f, float high = 1.1f)
    {
        const float near = 0.05f;
        int n = Physics.OverlapBoxNonAlloc(lip + inward * ((near + far) * 0.5f) + Vector3.up * ((low + high) * 0.5f),
                                           new Vector3(half, (high - low) * 0.5f, (far - near) * 0.5f), inTheWay,
                                           Quaternion.LookRotation(inward), Mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!IsEnemy(inTheWay[i])) return true;
        return false;
    }

    /// <param name="depth">How thick the obstacle is.</param>
    bool FindVaultLanding(Vector3 wallPoint, Vector3 inward, float topY, out Vector3 land, out float depth)
    {
        land = Vector3.zero;
        depth = 0f;
        for (float d = 0.3f; d <= maxVaultDepth + 0.01f; d += 0.15f)
        {
            Vector3 o = new Vector3(wallPoint.x, topY + 0.2f, wallPoint.z) + inward * d;
            if (Physics.Raycast(o, Vector3.down, out var onTop, 0.5f, Mask, QueryTriggerInteraction.Ignore)
                && onTop.point.y > topY - 0.3f)
                continue; // still on top of the obstacle

            depth = d;
            Vector3 l = o + inward * 0.5f;
            if (!Physics.Raycast(l, Vector3.down, out var g, 6f, Mask, QueryTriggerInteraction.Ignore)) return false;
            land = g.point;
            return land.y < topY - 0.3f && HasHeadroom(land)
                && !WallBeyond(new Vector3(wallPoint.x, topY, wallPoint.z), inward, d + 0.5f, 0.15f);
        }
        return false; // too deep to vault over
    }

    /// <param name="assist">In the air: ledge assist (reach a little further and higher).</param>
    /// <param name="vaultOnly">Only low obstacles you can hop straight over.</param>
    bool TryClimbOrVault(Vector3 planarVel, Vector3 fwd, bool assist = false, bool vaultOnly = false)
    {
        Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
        float hs = hv.magnitude;
        if (TryVaultWindow(planarVel, fwd)) return true;
        // At speed the press can come earlier: otherwise you'd leave the ground first and catch the ledge a beat later.
        float reach = climbCheckDistance + Mathf.Max(assist ? ledgeAssistReach : 0f, Mathf.Min(hs, 8f) * ledgeReachPerSpeed);
        float maxH = maxClimbHeight + (assist ? ledgeAssistUp : 0f);

        Vector3 wallPoint, inward;
        float topY;
        bool found = FindLedge(fwd, reach, maxH, out wallPoint, out inward, out topY);
        // Assist: also the way you're actually moving, if that's not where you're looking.
        if (!found && assist && hs > 1f && Vector3.Angle(hv, fwd) > 10f)
            found = FindLedge(hv / hs, reach, maxH, out wallPoint, out inward, out topY);
        if (!found) return false;
        Vector3 feet = transform.position;
        float h = topY - feet.y;
        if (h < minClimbHeight || h > maxH) return false;
        Vector3 lip = new Vector3(wallPoint.x, topY, wallPoint.z);
        if (RE4Opening.Between(lip - inward * 0.3f, lip + inward * 0.8f) != null) return false; // the sill of a boarded-up window
        float gap = Mathf.Max(0f, Vector3.Dot(wallPoint - feet, inward)); // to the face

        if (h <= maxVaultHeight && hs >= vaultMinSpeed
            && FindVaultLanding(wallPoint, inward, topY, out Vector3 land, out float depth))
        {
            SetGrip(new Vector3(wallPoint.x, topY, wallPoint.z), inward);
            State = Move.Vaulting;
            // Straight through at your running speed: over the middle of the obstacle, then drop off the far side.
            float dist = new Vector2(land.x - feet.x, land.z - feet.z).magnitude;
            float apex = topY + 0.12f, exit = Mathf.Max(hs, 4f);
            float dur = 2f * dist / (new Vector2(entryVel.x, entryVel.z).magnitude + exit);
            float rise = dur * Mathf.Clamp((gap + depth * 0.5f) / Mathf.Max(dist, 0.1f), 0.25f, 0.8f);
            float minRise = 0.1f + 0.1f * Mathf.Max(0f, apex - feet.y); // from a standstill against it: no pop
            if (rise < minRise) { dur *= minRise / rise; rise = minRise; }
            Vector3 exitDir = Flat(inward + hv / hs);
            BeginPath(land, (exitDir == Vector3.zero ? inward : exitDir) * exit, apex, dur, rise, true);
            return true;
        }
        if (vaultOnly) return false;

        Vector3 stand = new Vector3(wallPoint.x, topY, wallPoint.z) + inward * 0.45f;
        if (!HasHeadroom(stand)) return false;
        // A wall can be so thin you'd stand clear behind it. With a floor there, rails and balustrades are fine to climb over.
        bool floor = Physics.Raycast(stand + Vector3.up * 0.3f, Vector3.down, 0.6f, Mask, QueryTriggerInteraction.Ignore);
        if (floor ? WallBeyond(lip, inward, 0.45f, 0.05f, 1.2f, 1.7f) : WallBeyond(lip, inward, 0.45f, 0.05f)) return false;

        SetGrip(new Vector3(wallPoint.x, topY, wallPoint.z), inward);
        State = Move.Climbing;
        // Momentum: a running climb is quicker and comes out over the top still moving.
        float run = Mathf.Clamp01((hs - 3f) / 5f);
        float keep = Mathf.Lerp(1f, climbMomentumKeep, Mathf.InverseLerp(0.6f, 2f, h));
        BeginPath(stand, inward * Mathf.Max(1.5f, hs * keep), topY, (0.25f + 0.15f * h) * Mathf.Lerp(1f, 0.75f, run));
        return true;
    }

    // ------------------------------------------------------------------ windows

    float windowDuck;                      // how far the eyes drop to clear the top of the window you're going through
    static float DuckUnder(RE4Opening o) => Mathf.Clamp(2.25f - o.Height, 0.35f, 0.95f);

    /// <summary>
    /// An open window in front of you (a gap in the wall too low to run through): over the sill and in, or out again.
    /// Works from a standstill, and upstairs, where you come out into thin air. Not past a barricade.
    /// </summary>
    bool TryVaultWindow(Vector3 planarVel, Vector3 fwd)
    {
        Vector3 feet = transform.position, hv = new Vector3(planarVel.x, 0f, planarVel.z);
        float hs = hv.magnitude, reach = climbCheckDistance + Mathf.Min(hs, 8f) * ledgeReachPerSpeed;
        foreach (var o in RE4Opening.All)
        {
            if (!o.Window || o.Blocked) continue;
            float up = o.Foot.y - feet.y, depth = o.Depth(feet), way = depth < 0f ? 1f : -1f, gap = Mathf.Abs(depth) - o.Wall * 0.5f;
            if (up < -0.5f || up > maxVaultHeight || gap > reach || gap < -0.05f) continue;
            Vector3 through = o.In * way;
            float straight = Vector3.Dot(fwd, through);
            if (straight < 0.64f) continue;                                    // within 50° of square on
            float half = o.Width * 0.5f, side = o.Side(feet) + Vector3.Dot(fwd, o.Along) / straight * Mathf.Abs(depth);
            if (Mathf.Abs(side) > half + 0.15f) continue;                      // looking past it
            side = Mathf.Clamp(side, -half + 0.35f, half - 0.35f);
            if (!o.RoomAt(side)) continue;                                     // somebody else is coming through

            // Somewhere to come down: the floor on the other side, or a long drop
            for (float d = 0.7f; d < 1.3f; d += 0.25f)
            {
                Vector3 over = o.At(side, way * (o.Wall * 0.5f + d), 0.3f);
                if (!ClearOfScenery(o.At(side, 0f, 0.3f), over)) break;
                bool floor = Physics.Raycast(over, Vector3.down, out var g, 3f, Mask, QueryTriggerInteraction.Ignore);
                Vector3 land = floor ? g.point : over + Vector3.down * 3f;
                if (floor && !HasHeadroom(land)) continue;

                SetGrip(o.At(side, -way * o.Wall * 0.5f, 0f), through);
                State = Move.Vaulting;
                float dist = new Vector2(land.x - feet.x, land.z - feet.z).magnitude, exit = Mathf.Max(hs, 3.4f);
                float dur = Mathf.Clamp(2f * dist / (new Vector2(entryVel.x, entryVel.z).magnitude + exit), 0.42f, 0.75f);
                BeginPath(land, through * exit, o.Foot.y + 0.06f, dur, dur * Mathf.Clamp((gap + o.Wall * 0.5f) / Mathf.Max(dist, 0.1f), 0.35f, 0.65f), true);
                windowDuck = DuckUnder(o);
                return true;
            }
        }
        return false;
    }

    /// <summary>Hanging from the sill of an open window: pull up and climb in through it.</summary>
    bool TryClimbInWindow()
    {
        foreach (var o in RE4Opening.All)
        {
            if (!o.Window || o.Blocked || Mathf.Abs(o.Foot.y - holdPoint.y) > 0.15f) continue;
            float depth = o.Depth(holdPoint), way = depth < 0f ? 1f : -1f;
            if (Mathf.Abs(depth) > o.Wall * 0.5f + 0.3f || Mathf.Abs(o.Side(holdPoint)) > o.Width * 0.5f - 0.1f || Vector3.Dot(holdInward, o.In * way) < 0.7f) continue;
            if (!TryMantleFromHang(1.5f)) return false;
            windowDuck = DuckUnder(o);
            return true;
        }
        return false;
    }

    static readonly RaycastHit[] pathHits = new RaycastHit[16];

    /// <summary>Nothing but enemies between a and b.</summary>
    static bool ClearOfScenery(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 1e-4f) return true;
        int n = Physics.RaycastNonAlloc(a, d / len, pathHits, len, Mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!IsEnemy(pathHits[i].collider)) return false;
        return true;
    }

    /// <summary>Running at a standing zombie: spring off its shoulders over its head and knock it down.</summary>
    bool TryVaultZombie(Vector3 planarVel)
    {
        Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
        float hs = hv.magnitude;
        if (hs < vaultMinSpeed) return false;
        Vector3 dir = hv / hs, feet = transform.position;

        RE4Target best = null;
        float bestD = zombieVaultRange;
        foreach (var t in RE4Target.All)
        {
            if (!t || !t.IsAlive || t.Crawling || t.IsFlying || t.Ragdolled || t.IsKneeling
                || t.CurrentState == RE4Target.State.Knockdown)
                continue;
            Vector3 to = t.transform.position - feet;
            float dy = to.y;
            to.y = 0f;
            float d = to.magnitude;
            if (d >= bestD || d < 0.3f || Mathf.Abs(dy) > 0.6f || Vector3.Dot(to / d, dir) < 0.85f) continue;
            best = t;
            bestD = d;
        }
        if (!best) return false;

        Vector3 zp = best.transform.position;
        Vector3 probe = zp + dir * zombieVaultLandDistance + Vector3.up * 1.5f;
        if (!Physics.Raycast(probe, Vector3.down, out var g, 3f, Mask, QueryTriggerInteraction.Ignore)
            || IsEnemy(g.collider) || g.normal.y < 0.7f)
            return false;
        Vector3 land = g.point;
        if (Mathf.Abs(land.y - feet.y) > 0.8f || !HasHeadroom(land)) return false;

        // Feet clear the head; the arc (body and head) must be clear of scenery.
        bool ArcClear(float y)
        {
            Vector3 apex = new Vector3(zp.x, y, zp.z);
            return ClearOfScenery(feet + Vector3.up * 1f, apex + Vector3.up * 1f)
                && ClearOfScenery(apex + Vector3.up * 1f, land + Vector3.up * 1f)
                && ClearOfScenery(apex + Vector3.up * 0.2f, apex + Vector3.up * 1.9f);
        }
        float top = zp.y + zombieVaultHeight;
        if (!ArcClear(top) && !ArcClear(top = zp.y + 1.9f)) return false;   // (skim over it under a low ceiling)

        SetGrip(zp + Vector3.up * 1.7f, dir); // a hand on its shoulders
        State = Move.Vaulting;
        // Up and over, and down just the other side: the whole drop is part of the move, so it doesn't sail on.
        float exit = Mathf.Max(hs, 5f), rise = Mathf.Clamp(bestD / hs, 0.3f, 0.42f);
        BeginPath(land, dir * exit, top, rise + Mathf.Sqrt(2f * (top - land.y) / -player.gravity), rise, true);
        offZombie = true;
        best.Knockdown(-dir, 1); // shoved down and back as you push off
        Punch(5f, 0.3f);
        return true;
    }

    static Vector3 Hermite(Vector3 a, Vector3 va, Vector3 b, Vector3 vb, float u)
    {
        float u2 = u * u, u3 = u2 * u;
        return a * (2f * u3 - 3f * u2 + 1f) + va * (u3 - 2f * u2 + u) + b * (3f * u2 - 2f * u3) + vb * (u3 - u2);
    }

    static Vector3 HermiteSlope(Vector3 a, Vector3 va, Vector3 b, Vector3 vb, float u)
    {
        float u2 = u * u;
        return (b - a) * (6f * u - 6f * u2) + va * (3f * u2 - 4f * u + 1f) + vb * (3f * u2 - 2f * u);
    }

    /// <summary>
    /// Start a climb or vault to <paramref name="to"/> (feet on the ground there), coming out at <paramref name="exit"/>.
    /// The curve picks up the velocity we have now, so nothing stops or jerks on the way in, over or out.
    /// </summary>
    /// <param name="apex">Highest the feet go; reached after <paramref name="rise"/> seconds (0: timed to clear the lip).</param>
    /// <param name="fall">Drop off the far side under gravity; if still airborne at the end, normal falling takes over.</param>
    void BeginPath(Vector3 to, Vector3 exit, float apex, float dur, float rise = 0f, bool fall = false)
    {
        float skin = cc.skinWidth; // the controller rests this far above the floor
        pathFrom = transform.position;
        pathTo = to + Vector3.up * skin;
        windowDuck = 0f;
        pathApex = Mathf.Max(apex + skin, pathTo.y);
        pathFall = fall;
        moveDur = dur;
        exitVel = exit;
        offZombie = false;
        softLanding = fall && pathTo.y > pathFrom.y - 1f;
        // Faster than this and the curve would overshoot and double back.
        float mean = Mathf.Max(new Vector2(pathTo.x - pathFrom.x, pathTo.z - pathFrom.z).magnitude, 0.05f) / dur;
        float outRatio = exit.magnitude / mean;
        pathV0 = Vector3.ClampMagnitude(new Vector3(entryVel.x, 0f, entryVel.z), mean * Mathf.Sqrt(Mathf.Clamp(8.4f - outRatio * outRatio, 0f, 6.8f)));
        pathRise = rise > 0f ? rise : dur * 0.75f;
        SetPathLift();
        if (rise <= 0f)
            // Rise sooner until the eyes are above the lip by the time the body gets to it.
            for (float f = 0.65f; f > 0.3f && !PathClearsLip(); f -= 0.1f)
            {
                pathRise = dur * f;
                SetPathLift();
            }

        cc.enabled = false;
        moveStart = Time.time - Time.deltaTime; // take the first step this frame
        transform.position = PathAt(Time.deltaTime, out _);
    }

    void SetPathLift() =>
        pathVy0 = Mathf.Clamp(entryVel.y, -4f, 2.6f * Mathf.Max(0f, pathApex - pathFrom.y) / pathRise);

    bool PathClearsLip()
    {
        for (int i = 1; i <= 12; i++)
        {
            Vector3 p = PathAt(moveDur * i / 12f, out _);
            if (Vector3.Dot(p - holdPoint, holdInward) > -0.2f && p.y + 1.2f < holdPoint.y) return false;
        }
        return true;
    }

    /// <summary>Feet position and velocity <paramref name="t"/> seconds into the climb or vault.</summary>
    Vector3 PathAt(float t, out Vector3 vel)
    {
        float u = Mathf.Clamp01(t / moveDur);
        Vector3 a = new Vector3(pathFrom.x, 0f, pathFrom.z), b = new Vector3(pathTo.x, 0f, pathTo.z);
        Vector3 pos = Hermite(a, pathV0 * moveDur, b, exitVel * moveDur, u);
        vel = HermiteSlope(a, pathV0 * moveDur, b, exitVel * moveDur, u) / moveDur;

        t = Mathf.Min(t, moveDur);
        if (t < pathRise)
        {
            Vector3 lo = Vector3.up * pathFrom.y, hi = Vector3.up * pathApex, lift = Vector3.up * (pathVy0 * pathRise);
            pos.y = Hermite(lo, lift, hi, Vector3.zero, t / pathRise).y;
            vel.y = HermiteSlope(lo, lift, hi, Vector3.zero, t / pathRise).y / pathRise;
        }
        else if (pathFall)
        {
            float f = t - pathRise;
            pos.y = pathApex + 0.5f * player.gravity * f * f;
            vel.y = player.gravity * f;
            if (pos.y <= pathTo.y) { pos.y = pathTo.y; vel.y = 0f; }
        }
        else
        {
            pos.y = Mathf.Lerp(pathApex, pathTo.y, Mathf.SmoothStep(0f, 1f, (t - pathRise) / Mathf.Max(moveDur - pathRise, 1e-3f)));
            vel.y = 0f;
        }
        return pos;
    }

    Control TickScripted(ref Vector3 planarVel, ref float vy)
    {
        float t = Time.time - moveStart;
        Vector3 pos = PathAt(t, out Vector3 vel);
        transform.position = pos;
        planarVel = new Vector3(vel.x, 0f, vel.z);
        vy = 0f;

        // Space pressed during a vault: launch once we're over the top. (Not a climb: there it's usually just a second tap.)
        if (jumpPressedAt > moveStart && Time.time - jumpPressedAt <= jumpBuffer && player.InputLocked && State == Move.Vaulting
            && t >= pathRise && (offZombie || Vector3.Dot(pos - holdPoint, holdInward) > 0f))
        {
            VaultLaunch(ref planarVel, ref vy);
            return Control.Normal;
        }

        if (t >= moveDur)
        {
            if (State == Move.Vaulting) vaultEndedAt = Time.time; // Space just after still launches
            else jumpPressedAt = -10f;                            // a spare tap on the way up a climb isn't a jump off the top either
            Carry(exitVel.magnitude);
            State = Move.None;
            planarVel = exitVel;
            bool falling = pathFall && pos.y > pathTo.y + 0.02f;
            if (falling && !HasHeadroom(pos)) { pos.y = pathTo.y; transform.position = pos; falling = false; }
            vy = falling ? vel.y : -2f;
            prevGrounded = !falling;
            cc.enabled = true;
            cc.Move((exitVel + Vector3.up * vy) * (t - moveDur)); // the rest of this frame, so there's no hitch
            // Crouch held: straight into a slide (off the far side of a vault, that's the landing's job)
            if (!falling && WantsSlide() && exitVel.magnitude >= 3.5f) BeginSlide(Flat(exitVel), exitVel.magnitude, slideLandBoost);
        }
        return Control.Override;
    }


    // ------------------------------------------------------------------ free climb (handholds)

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero; }

    static bool Climbable(Collider c) => !IsEnemy(c) && !c.GetComponent<NoGrapple>() && !c.GetComponent<RE4Perch>()
                                         && !c.GetComponent<RE4SwingBar>();

    /// <summary>
    /// Look for a handhold on the wall at column <paramref name="col"/> (a point on or near the face) with its top
    /// between yMin and yMax, highest first. A hold is anywhere the face steps back (or ends) going up, with a
    /// grippable top: a sill, a trim band, a wall top...
    /// </summary>
    bool FindHold(Vector3 col, Vector3 inward, float yMin, float yMax, out Vector3 hold, out Vector3 holdIn)
    {
        hold = holdIn = Vector3.zero;
        const float step = 0.05f, back = 0.6f, len = 1.2f; // (step: finer than the thinnest hold, a drainpipe's 6 cm clamps)
        Vector3 o = col - inward * back;
        float prevDist = float.MaxValue; // distance to the face one sample above (MaxValue: open air)
        bool prevSolid = false;

        for (float y = yMax + step; y >= yMin - step * 0.5f; y -= step)
        {
            Vector3 origin = new Vector3(o.x, y, o.z);
            bool hit = Physics.Raycast(origin, inward, out var h, len, Mask, QueryTriggerInteraction.Ignore);
            if (hit && (Mathf.Abs(h.normal.y) > 0.4f || !Climbable(h.collider))) hit = false;

            if (hit && y <= yMax + 0.01f && (!prevSolid || prevDist > h.distance + holdMinDepth) && h.distance > 0.05f)
            {
                // The face steps back above this sample: find the hold's top just behind its front edge.
                Vector3 hin = Flat(-h.normal);
                Vector3 down = h.point + hin * 0.03f + Vector3.up * (step + 0.03f);
                if (Physics.Raycast(down, Vector3.down, out var top, step + 0.08f, Mask, QueryTriggerInteraction.Ignore)
                    && top.normal.y > 0.6f && Climbable(top.collider)
                    && top.point.y >= yMin && top.point.y <= yMax
                    && !Physics.CheckSphere(top.point + Vector3.up * 0.12f - hin * 0.05f, 0.06f, Mask,
                                            QueryTriggerInteraction.Ignore))
                {
                    hold = new Vector3(h.point.x, top.point.y, h.point.z);
                    holdIn = hin;
                    return true;
                }
            }
            prevSolid = hit;
            prevDist = hit ? h.distance : float.MaxValue;
        }
        return false;
    }

    /// <summary>Where our feet go to hang from a hold, pushed out from the wall until the body fits.</summary>
    bool HangPose(Vector3 hold, Vector3 inward, out Vector3 pos)
    {
        float r = cc.radius;
        for (float off = r + 0.08f; off <= r + 0.55f; off += 0.1f)
        {
            pos = hold - inward * off;
            pos.y = hold.y - hangHandHeight;
            float cr = r - 0.03f;
            if (!Physics.CheckCapsule(pos + Vector3.up * (cr + 0.05f), pos + Vector3.up * (1.8f - cr - 0.05f), cr, Mask,
                                      QueryTriggerInteraction.Ignore))
                return true;
        }
        pos = Vector3.zero;
        return false;
    }

    bool FindWallAhead(Vector3 fwd, out RaycastHit wall, float extraReach = 0f)
    {
        Vector3 feet = transform.position;
        for (float y = 1.7f; y >= 0.5f; y -= 0.3f)
            if (Physics.Raycast(feet + Vector3.up * y, fwd, out wall, 0.9f + extraReach, Mask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(wall.normal.y) < 0.4f && Vector3.Angle(-Flat(wall.normal), fwd) < 50f && Climbable(wall.collider))
                return true;
        wall = default;
        return false;
    }

    /// <summary>Grab a handhold on the wall in front of us (from the air or the glider).</summary>
    bool TryGrabHold() => TryGrabHold(Flat(transform.forward), float.MinValue);

    bool TryGrabHold(Vector3 fwd, float minY, float extraUp = 0f)
    {
        if (Time.time < regrabAt) return false;
        if (!FindWallAhead(fwd, out var wall, extraUp > 0f ? ledgeAssistReach : 0f)) return false;
        float feetY = transform.position.y;
        if (!FindHold(wall.point, Flat(-wall.normal), Mathf.Max(feetY + grabMinHeight, minY), feetY + grabMaxHeight + extraUp,
                      out Vector3 hold, out Vector3 inw)
            || !HangPose(hold, inw, out Vector3 pos))
            return false;
        CatchHold(hold, inw, pos);
        return true;
    }

    void CatchHold(Vector3 hold, Vector3 inw, Vector3 pos)
    {
        State = Move.Hanging;
        cc.enabled = false;
        jumpPressedAt = -10f;
        // Ease into the hang: longer the further the hands had to reach.
        BeginHop(hold, inw, pos, Mathf.Lerp(0.16f, 0.28f, Vector3.Distance(transform.position, pos) / 0.8f), entryVel);
        GripPrev = hold;
        GripPrevInward = inw;
    }

    void SetGrip(Vector3 lipPoint, Vector3 inward)
    {
        holdPoint = GripPrev = lipPoint;
        holdInward = GripPrevInward = inward;
    }

    /// <param name="v0">Speed we arrive with (a grab from the air), eased out over the hop.</param>
    void BeginHop(Vector3 hold, Vector3 inward, Vector3 pos, float dur, Vector3 v0 = default)
    {
        // Fresh grab from the air: both hands come from where we are, not an old hold.
        GripPrev = State == Move.Hanging && !hopping && holdPoint != Vector3.zero ? holdPoint : hold;
        GripPrevInward = holdInward == Vector3.zero ? inward : holdInward;
        hopYaw = hopYawDone = 0f;
        holdPoint = hold;
        holdInward = inward;
        hopFrom = transform.position;
        hopTo = hangPos = pos;
        hopVel = Vector3.ClampMagnitude(v0, 5f);
        hopStart = Time.time - Time.deltaTime; // take the first step this frame
        hopDur = dur;
        hopping = true;
        shimmyV = 0f;
        transform.position = HopPos(Mathf.Clamp01(Time.deltaTime / dur));
    }

    Vector3 HopPos(float p) => Hermite(hopFrom, hopVel * hopDur, hopTo, Vector3.zero, p)
                               - holdInward * (Mathf.Pow(Mathf.Sin(p * Mathf.PI), 2f) * 0.1f); // swing out from the wall a touch

    /// <summary>Just walked off an edge holding crouch: drop, turn round and hang from it.</summary>
    bool TryDropToHang()
    {
        if (Time.time < regrabAt) return false;
        Vector3 dir = Flat(cc.velocity);
        if (dir == Vector3.zero) dir = Flat(transform.forward);
        // The face under the edge we stepped off faces the way we were walking.
        if (!FindHold(transform.position, -dir, lastGroundY - 0.35f, lastGroundY + 0.1f, out Vector3 hold, out Vector3 inw)
            || !HangPose(hold, inw, out Vector3 pos))
            return false;

        float yaw = Vector3.SignedAngle(Flat(transform.forward), inw, Vector3.up);
        State = Move.Hanging;
        cc.enabled = false;
        jumpPressedAt = -10f;
        BeginHop(hold, inw, pos, 0.35f, entryVel);
        hopYaw = yaw; // turn to face the wall as we drop
        GripPrev = hold;
        GripPrevInward = inw;
        carrySpeed = 0f;
        Punch(0f, 0.2f);
        return true;
    }

    /// <summary>Hand-over-hand (or a leap) to a hold found around <paramref name="col"/>.</summary>
    bool TryHop(Vector3 col, float yMin, float yMax)
    {
        if (!FindHold(col, holdInward, yMin, yMax, out Vector3 hold, out Vector3 inw) || !HangPose(hold, inw, out Vector3 pos))
            return false;
        if (!HopClear(pos)) return false;
        HopTo(hold, inw, pos);
        return true;
    }

    /// <summary>Don't pass through anything on the way (overhangs, the hold we're on seen from below...).</summary>
    bool HopClear(Vector3 pos) =>
        !Physics.Linecast(transform.position + Vector3.up * 1.2f, pos + Vector3.up * 1.2f, Mask, QueryTriggerInteraction.Ignore);

    void HopTo(Vector3 hold, Vector3 inw, Vector3 pos) =>
        BeginHop(hold, inw, pos, climbHopTime * (0.6f + 0.4f * Vector3.Distance(transform.position, pos)));

    /// <summary>
    /// Pull up over the hold onto whatever is behind it: a floor level with the lip, or (maxDrop > 0) one lower
    /// down beyond it, vaulting over a parapet or wall top onto a roof.
    /// </summary>
    bool TryMantleFromHang(float maxDrop)
    {
        float top = holdPoint.y;
        Vector3 lipAbove = holdPoint - holdInward * 0.05f + Vector3.up * 0.3f;
        for (float d = 0.4f; d <= 1.25f; d += 0.15f)
        {
            Vector3 probe = holdPoint + holdInward * d + Vector3.up * 0.6f;
            if (Physics.CheckSphere(probe, 0.05f, Mask, QueryTriggerInteraction.Ignore)) break; // wall carries on up
            if (!Physics.Raycast(probe, Vector3.down, out var floor, 0.6f + maxDrop + 0.35f, Mask, QueryTriggerInteraction.Ignore)
                || floor.normal.y < 0.7f || IsEnemy(floor.collider))
                continue;
            float fy = floor.point.y;
            if (fy > top + 0.35f || fy < top - Mathf.Max(0.3f, maxDrop)) continue;
            Vector3 stand = floor.point;
            if (!HasHeadroom(stand + Vector3.up * 0.02f)) continue;

            // Clear path: over the lip, then down onto the floor.
            Vector3 over = new Vector3(stand.x, Mathf.Max(top, fy) + 0.3f, stand.z);
            if (Physics.Linecast(lipAbove, over, Mask, QueryTriggerInteraction.Ignore)
                || Physics.Linecast(over, stand + Vector3.up * 0.5f, Mask, QueryTriggerInteraction.Ignore))
                continue;

            hopping = false;
            if (RE4Opening.Between(holdPoint - holdInward * 0.45f, stand) != null) return false; // boarded up
            State = Move.Climbing;
            // Lower floor beyond the lip (a parapet): up, across the top, then drop down the far side.
            bool drop = fy < top - 0.3f;
            BeginPath(stand, holdInward * 2f, Mathf.Max(top, fy) + (drop ? 0.1f : 0f), drop ? 0.6f : 0.46f, drop ? 0.36f : 0f, drop);
            return true;
        }
        return false;
    }

    void LetGo(Vector3 vel, float up, ref Vector3 planarVel, ref float vy)
    {
        State = Move.None;
        hopping = false;
        cc.enabled = true;
        prevGrounded = false;
        planarVel = vel;
        vy = up;
        regrabAt = Time.time + 0.35f;
        wallClimbUsed = true;
        lastGrounded = -10f;
    }

    Control TickHang(Vector2 move, bool jumpBuffered, ref Vector3 planarVel, ref float vy, float dt)
    {
        planarVel = Vector3.zero;
        vy = 0f;

        if (hopping)
        {
            float p = Mathf.Clamp01((Time.time - hopStart) / hopDur);
            float sp = Mathf.SmoothStep(0f, 1f, p);
            transform.position = HopPos(p);
            if (hopYaw != 0f)
            {
                // Round a corner: turn the view with the wall.
                player.AddYaw(hopYaw * sp - hopYawDone);
                hopYawDone = hopYaw * sp;
            }
            if (p < 1f) return Control.Override;
            hopping = false;
            if (move.y < -0.5f && jumpPressedAt > hopStart) jumpBuffered = true; // S + Space pushes off, even if S had us hopping down first
        }
        if (!player.InputLocked) return Control.Override;

        Vector3 right = Vector3.Cross(Vector3.up, holdInward);
        float top = holdPoint.y;
        // Back to the wall you're only choosing where to jump: W doesn't climb, and A/D go by the view.
        bool away = LookingAway(-holdInward);
        if (away) move = new Vector2(-move.x, Mathf.Min(move.y, 0f));

        if (GameInput.CrouchPressed)
        {
            LetGo(-holdInward * 0.5f, 0f, ref planarVel, ref vy);
            autoGrabUntil = -10f;
            dropping = true;
            return Control.Normal;
        }

        if (jumpBuffered)
        {
            jumpPressedAt = -10f;
            // Looking away from the wall: jump to what you're looking at.
            if (away)
            {
                LeapOff(-holdInward, 0f, ref planarVel, ref vy);
                return Control.Normal;
            }
            // Shift + Space: pull up (onto the top if there is one) and run up the wall to the next hold.
            if (GameInput.Sprint && move.y >= -0.5f)
            {
                if (TryMantleFromHang(0f)) return Control.Override;
                StartHangWallClimb(ref planarVel, ref vy);
                return Control.NoGravity;
            }
            // Holding S: push off backwards.
            if (move.y < -0.5f)
            {
                LetGo(-holdInward * wallEjectSpeed, wallEjectUp, ref planarVel, ref vy);
                ShowPopup("WALL JUMP");
                Punch(5f, 0.2f);
                return Control.Normal;
            }
            // The hold you're looking at, along this wall or on one that juts out beside it.
            if (FindAimedHold(out Vector3 aimHold, out Vector3 aimIn, out Vector3 aimPos))
            {
                HopTo(aimHold, aimIn, aimPos);
                return Control.Override;
            }
            if (AimLeap(-holdInward, leapSpeed, out Leap beside) && beside.hang)
            {
                TakeOff(-holdInward, beside, ref planarVel, ref vy);
                return Control.Normal;
            }
            // Sideways leap: farthest hold first, so it really is a leap.
            if (Mathf.Abs(move.x) > 0.3f)
            {
                float side = Mathf.Sign(move.x);
                for (float d = climbLeapSide; d >= 0.6f; d -= 0.2f)
                    if (TryHop(holdPoint + right * (side * d), top - 1f, top + 1f)) return Control.Override;
            }
            if (TryClimbInWindow() || TryMantleFromHang(0f) || TryHop(holdPoint, top + 0.3f, top + climbLeapReach) || TryMantleFromHang(1.5f))
                return Control.Override;
            return Control.Override;
        }

        if (move.y > 0.5f && (TryClimbInWindow() || TryMantleFromHang(0f) || TryHop(holdPoint, top + 0.3f, top + climbReachUp) || TryMantleFromHang(1.5f)
                              || TryPipeUp(climbReachUp) || TryHopBeside(move.x, right, top + 0.3f, top + climbReachUp)))
            return Control.Override;
        if (move.y < -0.5f && (TryHopDown(top) || TryPipeDown() || TryHopBeside(move.x, right, top - climbReachDown, top - 0.3f))) return Control.Override;

        // Shimmy along the hold, easing in and out. Ends of the hold (or a corner) stop us.
        shimmyV = Mathf.MoveTowards(shimmyV, Mathf.Abs(move.x) > 0.1f ? move.x * shimmySpeed : 0f, shimmyAccel * dt);
        if (Mathf.Abs(shimmyV) > 0.01f)
        {
            Vector3 col = holdPoint + right * (shimmyV * dt);
            bool blockedSide = Physics.Raycast(transform.position + Vector3.up * 1.2f, right * Mathf.Sign(shimmyV),
                                               cc.radius + 0.05f, Mask, QueryTriggerInteraction.Ignore);
            if (!blockedSide
                && FindHold(col, holdInward, top - 0.25f, top + 0.25f, out Vector3 hold, out Vector3 inw)
                && HangPose(hold, inw, out Vector3 pos)
                && new Vector2(hold.x - holdPoint.x, hold.z - holdPoint.z).magnitude < 0.3f
                && Vector3.Angle(inw, holdInward) < 30f)
            {
                GripPrev = holdPoint;
                GripPrevInward = holdInward;
                holdPoint = hold;
                holdInward = inw;
                hangPos = pos;
            }
            else
            {
                shimmyV = 0f;
                if (Mathf.Abs(move.x) > 0.5f && Time.time >= nextCornerTry)
                {
                    nextCornerTry = Time.time + 0.25f;
                    if (TryCorner(Mathf.Sign(move.x), right, top)) return Control.Override;
                }
            }
        }
        // The hang spot steps in and out around sills and pipes: glide to it.
        transform.position = Vector3.Lerp(transform.position, hangPos, 1f - Mathf.Exp(-20f * dt));
        return Control.Override;
    }

    /// <summary>
    /// At the end of a hold, wrap round the corner of the wall: an inside corner (a wall across our path) or an
    /// outside one (the face ends and turns away). Turns the view with it.
    /// </summary>
    bool TryCorner(float side, Vector3 right, float top)
    {
        Vector3 dir = right * side;
        float y = top - 0.08f;

        // Inside corner: a face ahead of us, facing back along our path.
        Vector3 o = new Vector3(holdPoint.x, y, holdPoint.z) - holdInward * 0.25f;
        if (Physics.Raycast(o, dir, out var w, 1.1f, Mask, QueryTriggerInteraction.Ignore)
            && Vector3.Dot(w.normal, -dir) > 0.7f && Climbable(w.collider))
        {
            Vector3 inw = Flat(-w.normal);
            if (TryCornerHold(w.point - holdInward * 0.25f, inw, top)) return true;
        }

        // Outside corner: from just past the end, look back at the side face.
        for (float d = 0.08f; d <= 0.5f; d += 0.14f)
        {
            Vector3 b = new Vector3(holdPoint.x, y, holdPoint.z) + holdInward * d + dir * 0.7f;
            if (Physics.CheckSphere(b, 0.03f, Mask, QueryTriggerInteraction.Ignore)) break; // the wall just goes on
            if (Physics.Raycast(b, -dir, out var s, 0.9f, Mask, QueryTriggerInteraction.Ignore)
                && Vector3.Dot(s.normal, dir) > 0.7f && Climbable(s.collider))
            {
                Vector3 inw = Flat(-s.normal);
                // Column a little way round the corner, along the new face.
                if (TryCornerHold(s.point + holdInward * 0.3f, inw, top)) return true;
            }
        }
        return false;
    }

    bool TryCornerHold(Vector3 col, Vector3 inward, float top)
    {
        if (!FindHold(col, inward, top - 0.5f, top + 0.5f, out Vector3 hold, out Vector3 inw)
            || !HangPose(hold, inw, out Vector3 pos))
            return false;
        float yaw = Vector3.SignedAngle(holdInward, inw, Vector3.up);
        BeginHop(hold, inw, pos, cornerTime);
        hopYaw = yaw;
        return true;
    }

    /// <summary>Nothing straight up (or down): the nearest hold between those heights to one side (the side you're pushing towards, if you are).</summary>
    bool TryHopBeside(float push, Vector3 right, float yMin, float yMax)
    {
        if (Time.time < nextSideTry) return false;
        nextSideTry = Time.time + 0.1f; // (a lot of looking, for every frame the key is down)
        float first = push < -0.1f ? -1f : 1f;
        for (float d = 0.2f; d <= climbReachSide + 0.01f; d += 0.2f)
            if (TryHop(holdPoint + right * (first * d), yMin, yMax)
                || Mathf.Abs(push) <= 0.1f && TryHop(holdPoint - right * (first * d), yMin, yMax)) return true;
        return false;
    }

    /// <summary>Nearest hold below, scanning down in bands so we don't skip past it to a lower one.</summary>
    bool TryHopDown(float top)
    {
        for (float hi = top - 0.3f; hi > top - climbReachDown; hi -= 0.4f)
            if (TryHop(holdPoint, Mathf.Max(hi - 0.45f, top - climbReachDown), hi)) return true;
        return false;
    }

    // ------------------------------------------------------------------ aimed leap

    /// <summary>The view is turned out from the wall, not just along it.</summary>
    bool LookingAway(Vector3 wallOut) => Vector3.Dot(Flat(player.Cam.transform.forward), wallOut) > 0.25f;

    /// <summary>Jump off a wall to what you're looking at, or as far as you can that way if that's out of reach.</summary>
    /// <param name="speed">Speed you have along the wall, if any: a wall run carries further.</param>
    void LeapOff(Vector3 wallOut, float speed, ref Vector3 planarVel, ref float vy)
    {
        float most = Mathf.Max(leapSpeed, speed);
        if (AimLeap(wallOut, most, out Leap leap))
        {
            TakeOff(wallOut, leap, ref planarVel, ref vy);
            return;
        }
        Vector3 look = player.Cam.transform.forward;
        float tilt = Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg;
        leap.vel = Flat(look) * most + Vector3.up * Mathf.Lerp(4.5f, leapUp, Mathf.InverseLerp(-30f, 15f, tilt));
        TakeOff(wallOut, leap, ref planarVel, ref vy);
    }

    /// <summary>Off the wall. An aimed leap (time > 0) holds its course till it gets there; otherwise it's an ordinary jump from here.</summary>
    void TakeOff(Vector3 wallOut, Leap leap, ref Vector3 planarVel, ref float vy)
    {
        float now = Time.time;
        LetGo(new Vector3(leap.vel.x, 0f, leap.vel.z), leap.vel.y, ref planarVel, ref vy);
        leaping = launching = leap.time > 0f;
        if (leaping)
        {
            vy -= 0.5f * player.gravity * Time.deltaTime; // gravity comes in whole frames: this keeps the arc true at any frame rate
            launchVel = planarVel;
            launchStart = now;
            regrabAt = now + 0.15f;
        }
        leapTo = leap;
        leapUntil = leaping ? now + leap.time + 0.25f : -10f;
        jumpPressedAt = offWallAt = autoGrabUntil = -10f;
        lastWallJump = now;                     // can chain into a wall run...
        lastWallNormal = leaptFrom = wallOut;
        wallChain = Mathf.Max(wallChain, 1);
        jumpedThisAir = true;
        wallClimbUsed = false;                  // ...or a run up the wall you land on
        ShowPopup("WALL JUMP");
        Punch(5f, 0.2f);
    }

    /// <summary>Close to the hold you leapt for: catch it, whatever keys are down. (Shift + forward would rather run; crouch passes it up.)</summary>
    bool TryCatchLeap(Vector2 move)
    {
        if (!leapTo.hang || Time.time > leapUntil || GameInput.Crouch) return false;
        float near = GameInput.Sprint && move.y > 0.5f ? 0.3f : 0.7f;
        if ((leapTo.feet - transform.position).sqrMagnitude > near * near) return false;
        leapTo.hang = false;
        CatchHold(leapTo.hold, leapTo.inward, leapTo.feet);
        return true;
    }

    /// <summary>Works out the leap to what's under the crosshair, or failing that to something just beside it.</summary>
    bool AimLeap(Vector3 wallOut, float most, out Leap leap)
    {
        Transform cam = player.Cam.transform;
        Vector3 eye = cam.position, dir = cam.forward;
        for (int i = 0; i < 2; i++)
        {
            bool found = i == 0 ? Physics.Raycast(eye, dir, out var hit, leapRange, Mask, QueryTriggerInteraction.Ignore)
                                : Physics.SphereCast(eye, leapAimAssist, dir, out hit, leapRange, Mask, QueryTriggerInteraction.Ignore);
            if (!found || IsEnemy(hit.collider) || Vector3.Dot(hit.point - eye, wallOut) < 0.3f) continue; // (not the wall you're on)
            if (LeapTo(hit, eye, Flat(dir), most, out leap)) return true;
        }
        leap = default;
        return false;
    }

    // Heights to look for a hold at, from the spot you're looking at: right there first, then above, then below.
    static readonly Vector2[] holdBands = { new Vector2(-0.35f, 0.6f), new Vector2(0.6f, 1.1f), new Vector2(-1f, -0.35f) };

    bool LeapTo(RaycastHit hit, Vector3 eye, Vector3 ahead, float most, out Leap leap)
    {
        leap = new Leap { feet = hit.point, mark = hit.point };
        bool floor = hit.normal.y > 0.6f;
        if (floor && HasHeadroom(hit.point) && SolveLeap(ref leap, most)) return true;
        if (floor || hit.normal.y < -0.6f)
        {
            // Too high to land on, or you're looking at the underside: go for the edge of it.
            Vector3 level = new Vector3(eye.x, hit.point.y + (floor ? -0.15f : 0.05f), eye.z);
            if (!Physics.Raycast(level, ahead, out hit, leapRange, Mask, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(hit.normal.y) > 0.4f || IsEnemy(hit.collider)) return false;
        }
        Vector3 at = hit.point, inward = Flat(-hit.normal);

        if (Climbable(hit.collider))
            foreach (Vector2 band in holdBands)
            {
                if (!FindHold(at, inward, at.y + band.x, at.y + band.y, out Vector3 hold, out Vector3 inw) || !HangPose(hold, inw, out Vector3 pos))
                    continue;
                leap = new Leap { feet = pos, mark = hold, hang = true, hold = hold, inward = inw };
                if (SolveLeap(ref leap, most)) return true;
            }

        // Nothing to hold on to: up against the wall there, or as near below it as you can get.
        Vector3 spot = at - inward * (cc.radius + 0.1f);
        float highest = transform.position.y - leapUp * leapUp / (2f * player.gravity) - 0.02f, over = Mathf.Max(0f, at.y - 1.4f - highest);
        for (float lower = over; lower <= over + 3f; lower += 0.5f)
        {
            Vector3 head = spot + Vector3.down * lower;
            bool low = Physics.Raycast(head, Vector3.down, out var ground, 1.4f, Mask, QueryTriggerInteraction.Ignore);
            leap = new Leap { feet = low ? ground.point : head + Vector3.down * 1.4f, mark = at + Vector3.down * lower };
            if (SolveLeap(ref leap, most)) return true;
            if (low) break; // that's the ground
        }
        return false;
    }

    /// <summary>The flattest jump that brings your feet to leap.feet with nothing in the way.</summary>
    bool SolveLeap(ref Leap leap, float most)
    {
        float g = -player.gravity;
        Vector3 flat = leap.feet - transform.position;
        float rise = flat.y;
        flat.y = 0f;
        for (float up = 3f; up <= leapUp + 0.01f; up += 0.75f)
        {
            float d = up * up - 2f * g * rise;
            if (d < 0f) continue;                       // doesn't get that high
            float time = (up + Mathf.Sqrt(d)) / g;      // coming down onto it
            Vector3 vel = flat / time;
            if (vel.magnitude > most) continue;
            vel.y = up;
            if (!LeapClear(vel, time)) continue;
            leap.vel = vel;
            leap.time = time;
            return true;
        }
        return false;
    }

    bool LeapClear(Vector3 vel, float time)
    {
        float r = cc.radius - 0.07f;
        for (float t = 0.12f; t < time - 0.08f; t += 0.05f)
        {
            Vector3 feet = transform.position + vel * t + Vector3.up * (0.5f * player.gravity * t * t);
            if (Physics.CheckCapsule(feet + Vector3.up * (r + 0.1f), feet + Vector3.up * (1.75f - r), r, Mask, QueryTriggerInteraction.Ignore))
                return false;
        }
        return true;
    }

    /// <summary>Hanging and facing the wall: the hold on it that you're looking at, if it's another one and within a leap.</summary>
    bool FindAimedHold(out Vector3 hold, out Vector3 inw, out Vector3 pos)
    {
        hold = inw = pos = Vector3.zero;
        Transform cam = player.Cam.transform;
        if (!Physics.Raycast(cam.position, cam.forward, out var hit, 5f, Mask, QueryTriggerInteraction.Ignore)
            || Mathf.Abs(Vector3.Dot(hit.point - holdPoint, holdInward)) > 0.7f) return false;
        Vector2 band = holdBands[0];
        if (!FindHold(hit.point, holdInward, hit.point.y + band.x, hit.point.y + band.y, out hold, out inw)
            || Vector3.Dot(inw, holdInward) < 0.7f || !HangPose(hold, inw, out pos)) return false;
        Vector3 to = hold - holdPoint;
        return to.magnitude > 0.6f && Mathf.Abs(to.y) <= climbLeapReach && new Vector2(to.x, to.z).magnitude <= 3f && HopClear(pos);
    }

    /// <summary>Where Space would take you from the wall you're on, for the marker.</summary>
    void UpdateLeapMark()
    {
        leapMarked = false;
        if (!player.InputLocked || player.ActionLocked) return;
        Vector3 wallOut;
        float most = leapSpeed;
        if (State == Move.Hanging && !hopping) wallOut = -holdInward;
        else if (State == Move.WallClimbing) wallOut = vrNormal;
        else if (State == Move.WallRunning) { wallOut = wallNormal; most = Mathf.Max(most, runSpeed); }
        else if (WallSliding) wallOut = wallSlideNormal;
        else return;

        bool away = LookingAway(wallOut);
        if (!away && State != Move.Hanging) return;
        if (!away && FindAimedHold(out leapMark, out _, out _)) { leapMarked = true; return; }
        if (!AimLeap(wallOut, most, out Leap leap) || !away && !leap.hang) return;
        leapMark = leap.mark;
        leapMarked = true;
    }

    // ------------------------------------------------------------------ wall run

    static bool WallRunnable(RaycastHit h) =>
        Mathf.Abs(h.normal.y) < 0.2f && !IsEnemy(h.collider)
        && !h.collider.GetComponent<NoGrapple>() && !h.collider.GetComponent<RE4Perch>()
        && !h.collider.GetComponent<RE4SwingBar>(); // (no boundary walls / lamp posts)

    /// <summary>Only from a jump (or wall jump), holding Shift + forward, aimed at a wall but not straight into it.</summary>
    /// <param name="upFirst">Leave a wall you're facing alone: you're about to run up it.</param>
    bool TryStartWallRun(Vector2 move, Vector3 planarVel, bool upFirst, ref float vy)
    {
        if (!jumpedThisAir || !GameInput.Sprint || move.y < 0.5f) return false;
        // Chaining: straight after a wall jump you can catch the next wall at once (just not the one you left).
        bool chain = Time.time - lastWallJump < wallChainWindow;
        if (Time.time - lastWallJump < 0.1f || (!chain && Time.time - wallRunEndedAt < 0.4f)) return false;
        Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
        float speed = hv.magnitude;
        if (speed < wallRunMinSpeed) return false;

        Vector3 chest = transform.position + Vector3.up * 1f;
        Vector3 fwd = hv / speed, right = Vector3.Cross(Vector3.up, fwd);
        float reach = cc.radius + 0.55f;
        // Sideways and diagonally ahead, so jumping at a wall at an angle catches it as you arrive.
        Vector3[] dirs = { right, -right, (fwd + right).normalized, (fwd - right).normalized };
        foreach (Vector3 dir in dirs)
        {
            if (!Physics.Raycast(chest, dir, out var h, reach, Mask, QueryTriggerInteraction.Ignore) || !WallRunnable(h))
                continue;
            if (chain && Vector3.Dot(h.normal, lastWallNormal) > 0.7f) continue; // the wall we just jumped off
            if (upFirst && FacingToClimb(h.normal) && Vector3.Dot(h.normal, leaptFrom) <= 0.5f) continue;
            if (!Physics.Raycast(chest + Vector3.up * 0.6f, -h.normal, reach + 0.3f, Mask, QueryTriggerInteraction.Ignore))
                continue; // too short to run on

            Vector3 along = Vector3.ProjectOnPlane(hv, h.normal);
            along.y = 0f;
            if (along.magnitude < speed * 0.3f) continue; // head-on: that's a climb, not a run

            wallNormal = h.normal;
            runDir = along.normalized;
            runSpeed = Mathf.Max(speed, 6.5f);
            runVel = hv;                    // blended toward runDir * runSpeed in TickWallRun
            wallRunStart = Time.time;
            wallLostAt = -1f;
            wallSide = Vector3.Dot(-wallNormal, Vector3.Cross(Vector3.up, runDir)) >= 0f ? 1f : -1f;
            vy = Mathf.Clamp(vy * 0.5f + 1.5f, 0.5f, 4.5f); // soften, don't snap
            if (chain && wallChain > 0)
            {
                // Each link of the chain is a little faster and gets a little lift, so alleys can be climbed.
                wallChain++;
                runSpeed = Mathf.Min(runSpeed + wallChainBonus, Mathf.Max(wallChainMaxSpeed, speed));
                vy = Mathf.Max(vy, 2.5f);
                ShowPopup("WALL RUN x" + wallChain);
                Punch(2f, 0.1f);
            }
            else wallChain = 1;
            State = Move.WallRunning;
            return true;
        }
        return false;
    }

    void EndWallRun()
    {
        State = Move.None;
        wallRunEndedAt = offWallAt = Time.time;
        offWallNormal = wallNormal;
    }

    Control TickWallRun(Vector2 move, bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        float now = Time.time, t = now - wallRunStart;

        if (jumpBuffered && LookingAway(wallNormal))
        {
            EndWallRun();
            LeapOff(wallNormal, runSpeed, ref planarVel, ref vy);
            return Control.Normal;
        }
        if (jumpBuffered)
        {
            planarVel = runDir * (runSpeed * 0.85f) + wallNormal * wallJumpOut;
            vy = wallJumpUp;
            lastWallJump = now;
            lastWallNormal = wallNormal;
            jumpPressedAt = -10f;
            jumpedThisAir = true; // can chain onto the next wall
            Punch(5f, 0.2f);
            EndWallRun();
            offWallAt = -10f; // that was the jump
            return Control.Normal;
        }

        // Keep contact through small gaps (windows, pipes) instead of dropping off at the first miss.
        Vector3 chest = transform.position + Vector3.up * 1f;
        float probe = cc.radius + 0.6f;
        bool touching = (Physics.Raycast(chest, -wallNormal, out var h, probe, Mask, QueryTriggerInteraction.Ignore)
                         || Physics.Raycast(chest + Vector3.up * 0.5f, -wallNormal, out h, probe, Mask,
                                            QueryTriggerInteraction.Ignore))
                        && WallRunnable(h);
        if (touching) wallLostAt = -1f;
        else if (wallLostAt < 0f) wallLostAt = now;
        bool lost = wallLostAt > 0f && now - wallLostAt > wallRunGrace;
        bool bonked = (cc.collisionFlags & CollisionFlags.Above) != 0;

        if (lost || grounded || bonked || t > wallRunMaxTime || move.y < 0.1f && !player.IsQuickTurning || !player.InputLocked)
        {
            EndWallRun();
            return Control.Normal;
        }

        // Follow the wall surface, easing round corners rather than snapping. Ignore faces turned well away
        // (the ends of sills and trim bands face along the run).
        float k = 1f - Mathf.Exp(-15f * dt);
        if (touching && Vector3.Dot(h.normal, wallNormal) > 0.3f) wallNormal = Vector3.Slerp(wallNormal, h.normal, k).normalized;
        Vector3 along = Vector3.ProjectOnPlane(runDir, wallNormal);
        along.y = 0f;
        if (along.sqrMagnitude > 1e-4f) runDir = along.normalized;

        // Gravity ramps smoothly from light to full over the run, with a capped slide speed.
        float p = Mathf.Clamp01(t / wallRunMaxTime);
        vy += player.gravity * Mathf.Lerp(wallRunGravityScale, 1f, p * p) * dt;
        vy = Mathf.Max(vy, -5f);

        // Ease into the run speed along the wall, and hold a steady gap a hand's width off it, so solid sills,
        // lintels and trim bands (checked at chest and head height) don't snag us.
        runVel = Vector3.ProjectOnPlane(runVel, wallNormal);
        runVel.y = 0f;
        runVel = Vector3.Lerp(runVel, runDir * runSpeed, 1f - Mathf.Exp(-wallRunBlend * dt));
        float dist = touching ? h.distance : cc.radius + 0.5f;
        if (Physics.Raycast(transform.position + Vector3.up * 1.7f, -wallNormal, out var hh, cc.radius + 0.6f, Mask,
                            QueryTriggerInteraction.Ignore) && Vector3.Dot(hh.normal, wallNormal) > 0.8f)
            dist = Mathf.Min(dist, hh.distance);
        float stick = Mathf.Clamp((dist - (cc.radius + 0.22f)) * 8f, -2.5f, 4f);
        planarVel = runVel - wallNormal * stick;
        return Control.NoGravity;
    }

    // ------------------------------------------------------------------ wall slide

    /// <summary>Falling and pushing against a smooth wall: friction holds you to a slow slide. Called every frame it lasts.</summary>
    bool TryWallSlide(Vector2 move, ref Vector3 planarVel, ref float vy, float dt)
    {
        if (vy >= 0f || GameInput.Crouch || Time.time - lastGrounded < 0.1f) return false; // (not on the way down a kerb or stairs)
        bool sliding = Time.time - wallSlideTouch <= wallRunGrace; // a moment ago, at least
        Vector3 push = Flat(transform.right * move.x + transform.forward * move.y);
        // Turning round to look behind you, W no longer pushes into the wall: hold on a bit, so there's time to pick a jump.
        bool turned = sliding && (move.y > 0.5f || player.IsQuickTurning) && Vector3.Dot(push, -wallSlideNormal) < 0.5f
                      && Time.time - wallSlidePushed < wallClingTime;
        if (turned) push = -wallSlideNormal;
        if (push == Vector3.zero) return false;

        if (FindSmoothWall(push, out Vector3 n)) { wallSlideNormal = n; wallSlideTouch = Time.time; }
        else if (!sliding) return false;                                  // (a seam or a bit of trim doesn't end it)
        if (Vector3.Dot(push, -wallSlideNormal) < 0.5f) return false;     // brushing past it, not leaning on it
        if (!turned) wallSlidePushed = Time.time;
        offWallAt = Time.time;
        offWallNormal = wallSlideNormal;

        vy = vy < -wallSlideSpeed ? Mathf.MoveTowards(vy, -wallSlideSpeed, wallSlideBrake * dt)
                                  : Mathf.Max(vy + player.gravity * dt, -wallSlideSpeed);
        Vector3 along = Vector3.ProjectOnPlane(planarVel, wallSlideNormal);
        along.y = 0f;
        planarVel = along * Mathf.Exp(-wallSlideDrag * dt) - wallSlideNormal * 1.5f; // just enough to stay against it
        trauma = Mathf.Max(trauma, Mathf.InverseLerp(wallSlideSpeed, 14f, -vy) * 0.4f); // braking hard
        WallSliding = true;
        WallSlideFall = -vy;
        return true;
    }

    /// <summary>A wall we're up against that way, solid and flat from shin to head and as wide as we are.</summary>
    bool FindSmoothWall(Vector3 push, out Vector3 normal)
    {
        normal = Vector3.zero;
        float reach = cc.radius + cc.skinWidth + 0.12f;
        if (!Physics.Raycast(transform.position + Vector3.up, push, out var h, reach * 2f, Mask, QueryTriggerInteraction.Ignore)
            || !Slidable(h)) return false;
        Vector3 n = Flat(h.normal), side = Vector3.Cross(Vector3.up, n) * 0.18f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 from = transform.position + Vector3.up * (i < 2 ? 0.35f : 1.5f) + (i % 2 == 0 ? side : -side);
            if (!Physics.Raycast(from, -n, out h, reach, Mask, QueryTriggerInteraction.Ignore)
                || !Slidable(h) || Vector3.Dot(h.normal, n) < 0.95f) return false;
        }
        normal = n;
        return true;
    }

    /// <summary>Upright and fixed in place. The boundary walls count too, as far up as there's a wall to see.</summary>
    static bool Slidable(RaycastHit h) =>
        Mathf.Abs(h.normal.y) < 0.2f && !IsEnemy(h.collider) && (!h.rigidbody || h.rigidbody.isKinematic)
        && (h.point.y < RE4CityBlock.WallSeen || !h.collider.GetComponent<NoGrapple>());

    // ------------------------------------------------------------------ vertical wall run

    /// <summary>Looking at the wall squarely enough to run up it rather than along it.</summary>
    bool FacingToClimb(Vector3 wallOut) => Vector3.Angle(-Flat(wallOut), Flat(transform.forward)) <= wallClimbFacing;

    /// <summary>From the air: a tall wall straight ahead (the mantle covers short ones).</summary>
    bool TryStartWallClimb(ref float vy)
    {
        Vector3 fwd = Flat(transform.forward);
        if (!FindWallAhead(fwd, out var wall) || !WallRunnable(wall) || !FacingToClimb(wall.normal)) return false;
        Vector3 n = Flat(wall.normal);
        if (Vector3.Dot(n, leaptFrom) > 0.5f) return false; // the wall you just leapt off: only another one gives you a fresh run
        if (!Physics.Raycast(transform.position + Vector3.up * 2.4f, -n, cc.radius + 0.9f, Mask,
                             QueryTriggerInteraction.Ignore))
            return false; // not tall enough to be worth running up
        BeginWallClimb(n, wallClimbSpeed, wallClimbTime, float.MinValue);
        vy = Mathf.Max(vy, wallClimbSpeed);
        return true;
    }

    /// <summary>From hanging: pull up off the hold and do a shorter run to the next one above it.</summary>
    void StartHangWallClimb(ref Vector3 planarVel, ref float vy)
    {
        hopping = false;
        cc.enabled = true;
        prevGrounded = false;
        lastGrounded = -10f;
        regrabAt = 0f;
        BeginWallClimb(-holdInward, hangClimbSpeed, hangClimbTime, holdPoint.y + 0.3f);
        planarVel = Vector3.zero;
        vy = hangClimbSpeed;
    }

    void BeginWallClimb(Vector3 normal, float speed, float dur, float minHoldY)
    {
        vrNormal = normal;
        vrSpeed = speed;
        vrDur = dur;
        vrMinHoldY = minHoldY;
        vrStart = Time.time;
        vrLostAt = -1f;
        wallClimbUsed = true;
        launching = false;
        State = Move.WallClimbing;
    }

    /// <summary>Straight back off the wall.</summary>
    void KickOff(Vector3 wallOut, ref Vector3 planarVel, ref float vy)
    {
        State = Move.None;
        jumpPressedAt = offWallAt = -10f;
        planarVel = wallOut * wallEjectSpeed;
        vy = wallEjectUp;
        lastWallJump = Time.time;
        lastWallNormal = wallOut;
        wallChain = Mathf.Max(wallChain, 1);
        jumpedThisAir = true;
        regrabAt = Time.time + 0.35f;
        ShowPopup("WALL JUMP");
        Punch(5f, 0.2f);
    }

    Control TickWallClimb(Vector2 move, bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        float now = Time.time, t = now - vrStart, p = Mathf.Clamp01(t / vrDur);
        Vector3 fwd = -vrNormal;

        if (!player.InputLocked)
        {
            State = Move.None;
            return Control.Normal;
        }

        // Space: jump to what you're looking at, or holding S, kick straight back off the wall. Otherwise a spare tap: run on.
        bool away = LookingAway(vrNormal);
        if (jumpBuffered && t > 0.08f && away)
        {
            LeapOff(vrNormal, 0f, ref planarVel, ref vy);
            return Control.Normal;
        }
        if (jumpBuffered && t > 0.08f && move.y < -0.5f)
        {
            KickOff(vrNormal, ref planarVel, ref vy);
            return Control.Normal;
        }

        // Top of the wall in reach: mantle it. Looking away, hang from it instead: you're after a jump, not the roof.
        if (away && FindLedge(fwd, out _, out _, out float ledge) && TryGrabHold(fwd, ledge - 0.1f)) return Control.Override;
        if (TryClimbOrVault(Vector3.zero, fwd)) return Control.Override;

        float probe = cc.radius + 0.9f;
        bool touching = (Physics.Raycast(transform.position + Vector3.up * 1f, fwd, out var h, probe, Mask,
                                         QueryTriggerInteraction.Ignore)
                         || Physics.Raycast(transform.position + Vector3.up * 0.3f, fwd, out h, probe, Mask,
                                            QueryTriggerInteraction.Ignore))
                        && WallRunnable(h);
        if (touching) vrLostAt = -1f;
        else if (vrLostAt < 0f) vrLostAt = now;
        bool lost = vrLostAt > 0f && now - vrLostAt > wallRunGrace;
        bool bonked = (cc.collisionFlags & CollisionFlags.Above) != 0;

        // Out of steam while looking round: grab what's there, else cling on a moment so there's time to pick a jump.
        bool spent = p >= 1f, round = player.IsQuickTurning || Vector3.Dot(transform.forward, fwd) < 0.5f;
        bool cling = spent && round && t < vrDur + wallClingTime;
        if (cling && t - dt < vrDur && !lost && !bonked && TryGrabHold(fwd, vrMinHoldY)) return Control.Override;

        if (lost || bonked || spent && !cling || move.y < -0.5f || (grounded && t > 0.15f))
        {
            offWallAt = now;
            offWallNormal = vrNormal;
            State = Move.None;
            // Grab the highest hold in reach (above the one we came from).
            if (TryGrabHold(fwd, vrMinHoldY)) return Control.Override;
            planarVel = vrNormal * 0.5f;
            vy = Mathf.Min(vy, 1.5f);
            if (vrMinHoldY > float.MinValue) autoGrabUntil = now + 1f; // from a hang: catch the hold again on the way down
            return Control.Normal;
        }

        if (touching && Vector3.Dot(h.normal, vrNormal) > 0.7f)
            vrNormal = Vector3.Slerp(vrNormal, Flat(h.normal), 1f - Mathf.Exp(-15f * dt)).normalized;

        // Fast at first, slowing as the legs give out. Hold a small gap off the face so trim doesn't snag.
        vy = cling ? Mathf.MoveTowards(vy, -0.3f, 12f * dt) : vrSpeed * Mathf.Lerp(1f, wallClimbEndFraction, p);
        float dist = touching ? h.distance : cc.radius + 0.5f;
        float stick = Mathf.Clamp((dist - (cc.radius + 0.2f)) * 8f, -2f, 3f);
        // From a hang: don't tuck in under the hold we started on until we're past it.
        if (vrMinHoldY > float.MinValue && transform.position.y < vrMinHoldY) stick = Mathf.Min(stick, 0f);
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        planarVel = fwd * stick + right * (move.x * Vector3.Dot(transform.right, right)); // (A/D go by the view)
        return Control.NoGravity;
    }

    // ------------------------------------------------------------------ zipline

    Vector3 HandPoint => transform.position + Vector3.up * zipHandHeight;
    /// <summary>You let go this far short of the post.</summary>
    const float ZipEndGap = 2.2f;

    bool TryGrabZipline(Vector3 planarVel)
    {
        Vector3 hand = HandPoint;
        foreach (var z in RE4Zipline.All)
        {
            float s = z.Closest(hand, out Vector3 pt);
            if ((pt - hand).sqrMagnitude > zipGrabRadius * zipGrabRadius) continue;

            Vector3 dir = z.Dir;
            Vector3 look = Flat(player.Cam.transform.forward);
            zipSign = Vector3.Dot(look, Flat(dir)) >= 0f ? 1f : -1f;
            if (zipSign > 0f ? s > z.Length - ZipEndGap - 1f : s < ZipEndGap + 1f) continue; // already at that end
            zip = z;
            zipS = s;
            zipSpeed = Mathf.Max(Vector3.Dot(planarVel, dir * zipSign), zipMinSpeed);
            StartGrabBlend(z.At(s) - Vector3.up * zipHandHeight, dir * (zipSign * zipSpeed));
            State = Move.Ziplining;
            cc.enabled = false;
            launching = false;
            Punch(3f, 0.25f);
            return true;
        }
        return false;
    }

    Control TickZipline(bool jumpBuffered, ref Vector3 planarVel, ref float vy, float dt)
    {
        if (!zip) { EndRide(Vector3.zero, 0f, ref planarVel, ref vy); return Control.Normal; }
        Vector3 dir = zip.Dir * zipSign;
        bool input = player.InputLocked;

        // Faster downhill, slower uphill.
        float target = Mathf.Clamp(zipBaseSpeed - dir.y * zipSlopeSpeed, zipMinSpeed, zipMaxSpeed);
        zipSpeed = Mathf.MoveTowards(zipSpeed, target, zipAccel * dt);
        // Brake into the post, so you step off instead of losing half your speed at once.
        float left = zipSign > 0f ? zip.Length - ZipEndGap - zipS : zipS - ZipEndGap;
        zipSpeed = Mathf.Min(zipSpeed, Mathf.Sqrt(zipExitSpeed * zipExitSpeed + 2f * zipBrake * Mathf.Max(left, 0f)));
        Vector3 flat = Flat(dir);

        if (input && jumpBuffered)
        {
            jumpPressedAt = -10f;
            EndRide(flat * zipSpeed, jumpSpeed * 0.8f, ref planarVel, ref vy);
            jumpedThisAir = true;
            Punch(4f, 0.15f);
            return Control.Normal;
        }
        if (input && GameInput.CrouchPressed)
        {
            EndRide(flat * zipSpeed * 0.8f, 0f, ref planarVel, ref vy);
            return Control.Normal;
        }

        float next = zipS + zipSign * zipSpeed * dt;
        float endS = zipSign > 0f ? zip.Length - ZipEndGap : ZipEndGap;
        bool atEnd = zipSign > 0f ? next >= endS : next <= endS;
        Vector3 from = transform.position, to = zip.At(next) - Vector3.up * zipHandHeight + GrabBlend();
        // Something in the way (a wall, a parapet): let go.
        bool blocked = !ClearOfScenery(from + Vector3.up * 1f, to + Vector3.up * 1f + dir * 0.4f)
                       || !ClearOfScenery(from + Vector3.up * 0.2f, to + Vector3.up * 0.2f + dir * 0.4f);
        if (atEnd || blocked)
        {
            EndRide(flat * zipSpeed * (blocked ? 0.2f : 1f), blocked ? 0f : 2f, ref planarVel, ref vy);
            return Control.Normal;
        }
        zipS = next;
        transform.position = to;
        planarVel = flat * zipSpeed;
        vy = 0f;
        return Control.Override;
    }

    /// <summary>Off a zipline or bar: back to the character controller with this velocity.</summary>
    void EndRide(Vector3 vel, float up, ref Vector3 planarVel, ref float vy)
    {
        State = Move.None;
        zip = null;
        bar = null;
        cc.enabled = true;
        prevGrounded = false;
        lastGrounded = -10f;
        planarVel = new Vector3(vel.x, 0f, vel.z);
        vy = up;
        zipRegrabAt = Time.time + 0.5f;
        regrabAt = Time.time + 0.2f;
        wallClimbUsed = false;
    }

    /// <summary>Grabbed something: ease from where we are into the hang pose instead of snapping.</summary>
    void StartGrabBlend(Vector3 pose, Vector3 poseVel, float dur = 0f, float maxVel = 7f)
    {
        grabOffset = transform.position - pose;
        grabVel = Vector3.ClampMagnitude(entryVel - poseVel, maxVel); // the body swings through a little, then settles
        grabBlendDur = Mathf.Max(dur > 0f ? dur : grabBlendTime, 1e-3f);
        grabBlendStart = Time.time - Time.deltaTime;
    }

    Vector3 GrabBlend()
    {
        float k = (Time.time - grabBlendStart) / grabBlendDur;
        return k >= 1f ? Vector3.zero : Hermite(grabOffset, grabVel * grabBlendDur, Vector3.zero, Vector3.zero, k);
    }

    void UpdateTrolley()
    {
        bool on = State == Move.Ziplining && zip;
        if (trolley.gameObject.activeSelf != on) trolley.gameObject.SetActive(on);
        if (!on) return;
        Vector3 dir = zip.Dir * zipSign;
        trolley.position = zip.At(Mathf.Clamp(zipS + zipSign * 0.37f, 0f, zip.Length)) - Vector3.up * 0.06f; // arms out in front
        trolley.rotation = Quaternion.LookRotation(Flat(dir)); // strap hangs straight down
    }

    // ------------------------------------------------------------------ swing bar

    bool TryGrabBar(Vector3 planarVel)
    {
        Vector3 hand = HandPoint;
        foreach (var b in RE4Bar.All)
        {
            Vector3 pt = b.Closest(hand);
            if ((pt - hand).sqrMagnitude > barGrabRadius * barGrabRadius) continue;
            Vector3 ax = b.Axis;
            float along = Vector3.Dot(pt - b.A, ax);
            if (along < 0.3f || along > Vector3.Distance(b.A, b.B) - 0.3f) continue;

            HoldBar(b, pt, new Vector3(planarVel.x, 0f, planarVel.z));
            return true;
        }
        return false;
    }

    void HoldBar(RE4Bar b, Vector3 pt, Vector3 hv)
    {
        // Swing across the bar, the way you were going (or looking).
        Vector3 across = Flat(Vector3.Cross(b.Axis, Vector3.up));
        Vector3 heading = hv.sqrMagnitude > 1f ? hv : Flat(player.Cam.transform.forward);
        if (Vector3.Dot(heading, across) < 0f) across = -across;

        bar = b;
        barPoint = pt;
        barDir = across;
        // Where the body hangs relative to the bar right now, as an angle (0 = straight down).
        Vector3 feet = transform.position - pt;
        barAngle = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(feet, across), -feet.y), -0.8f, 0.8f);
        barOmega = Mathf.Max(Vector3.Dot(hv, across), 3f) / barRadius;
        barStart = Time.time;
        StartGrabBlend(pt + (-Vector3.up * Mathf.Cos(barAngle) + across * Mathf.Sin(barAngle)) * barRadius,
                       (Vector3.up * Mathf.Sin(barAngle) + across * Mathf.Cos(barAngle)) * (barOmega * barRadius));
        State = Move.Swinging;
        cc.enabled = false;
        launching = false;
        Punch(3f, 0.3f);
    }

    Control TickBar(Vector2 move, bool jumpBuffered, ref Vector3 planarVel, ref float vy, float dt)
    {
        if (!bar) { EndRide(Vector3.zero, 0f, ref planarVel, ref vy); return Control.Normal; }
        bool input = player.InputLocked;

        // Pendulum, with W pumping the swing and a little friction.
        float g = -player.gravity;
        barOmega += -(g / barRadius) * Mathf.Sin(barAngle) * dt;
        if (input) barOmega += move.y * barPump * (barOmega >= 0f ? 1f : -1f) * dt;
        barOmega *= Mathf.Exp(-0.25f * dt);
        barAngle += barOmega * dt;
        if (barAngle > 2.2f) { barAngle = 2.2f; barOmega = Mathf.Min(barOmega, 0f); }
        if (barAngle < -2.2f) { barAngle = -2.2f; barOmega = Mathf.Max(barOmega, 0f); }

        Vector3 radial = -Vector3.up * Mathf.Cos(barAngle) + barDir * Mathf.Sin(barAngle);
        Vector3 tangent = (Vector3.up * Mathf.Sin(barAngle) + barDir * Mathf.Cos(barAngle)) * (barOmega * barRadius);

        if (input && jumpBuffered && Time.time - barStart > 0.1f)
        {
            // Let go: thrown along the swing, with a hard kick forward and up.
            jumpPressedAt = -10f;
            Vector3 fwd = barOmega >= 0f ? barDir : -barDir;
            float hs = Mathf.Max(Mathf.Abs(Vector3.Dot(tangent, barDir)), barLaunchSpeed);
            EndRide(fwd * hs, Mathf.Max(tangent.y, 0f) + barLaunchUp, ref planarVel, ref vy);
            jumpedThisAir = true;
            ShowPopup("SWING");
            Punch(8f, 0.3f);
            return Control.Normal;
        }
        if (input && GameInput.CrouchPressed)
        {
            EndRide(new Vector3(tangent.x, 0f, tangent.z), Mathf.Max(tangent.y, 0f), ref planarVel, ref vy);
            return Control.Normal;
        }

        Vector3 pos = barPoint + radial * barRadius + GrabBlend();
        if (!ClearOfScenery(transform.position + Vector3.up * 1f, pos + Vector3.up * 1f))
        {
            // Swung into something: drop.
            EndRide(Vector3.zero, 0f, ref planarVel, ref vy);
            return Control.Normal;
        }
        transform.position = pos;
        planarVel = new Vector3(tangent.x, 0f, tangent.z);
        vy = 0f;
        return Control.Override;
    }

    // ------------------------------------------------------------------ drop kick

    void StartDropKick(bool grounded, ref Vector3 planarVel, ref float vy)
    {
        Vector3 dir = Flat(transform.forward);
        float hs = new Vector3(planarVel.x, 0f, planarVel.z).magnitude;
        dkVel = dir * Mathf.Max(dropKickSpeed, hs * 1.1f);
        planarVel = dkVel;
        vy = grounded ? dropKickUp : Mathf.Max(vy, dropKickUp * 0.5f);
        dkStart = Time.time;
        dkLandedAt = -1f;
        dkHitAny = false;
        dkHit.Clear();
        launching = false;
        carrySpeed = 0f;
        lastGrounded = -10f;
        prevGrounded = false;
        State = Move.DropKicking;
        if (!dkSrc)
        {
            dkSrc = gameObject.AddComponent<AudioSource>();
            dkSrc.playOnAwake = false;
            dkSrc.spatialBlend = 0f;
            dkSrc.priority = 25;
            kickSfx = Sfx.Kick();
        }
    }

    Control TickDropKick(bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        float now = Time.time, t = now - dkStart;
        Vector3 dir = dkVel.sqrMagnitude > 1e-4f ? dkVel.normalized : Flat(transform.forward);

        // On your back after landing: slide to a stop, then spring up.
        if (dkLandedAt > 0f)
        {
            dkVel = Vector3.Lerp(dkVel, Vector3.zero, 1f - Mathf.Exp(-8f * dt));
            planarVel = dkVel;
            if (now - dkLandedAt >= dropKickRecover) State = Move.None;
            return Control.Normal;
        }
        if (t > 1.5f && !grounded) { State = Move.None; return Control.Normal; }
        if (grounded && t > 0.15f)
        {
            dkLandedAt = now;
            landDip = Mathf.Max(landDip, 0.7f);
            dkVel *= 0.5f;
            planarVel = dkVel;
            return Control.Normal;
        }

        // Feet first: anything in front of the boots at hip height gets kicked.
        Vector3 c = transform.position + Vector3.up * 0.9f + dir * 0.55f;
        int n = Physics.OverlapSphereNonAlloc(c, 0.7f, dkCols, Mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var col = dkCols[i];
            var box = col.GetComponent<TargetHitbox>();
            if (box && box.owner)
            {
                if (box.owner.IsAlive)
                {
                    if (!dkHit.Add(box.owner)) continue;
                    Vector3 away = Flat(box.owner.transform.position - transform.position);
                    if (away == Vector3.zero || Vector3.Dot(away, dir) < 0.2f) away = dir;
                    away = (away + dir).normalized;
                    box.owner.DropKick(away * dropKickLaunch + Vector3.up * dropKickLift, dropKickDamage, bowl: true);
                    OnDropKickHit();
                    continue;
                }
            }
            // Corpses and loose props just get booted.
            var rb = col.attachedRigidbody;
            if (rb && !rb.isKinematic) rb.AddForce((dir * 6f + Vector3.up * 2f) * rb.mass, ForceMode.Impulse);
        }

        planarVel = dkVel;
        return Control.Normal;
    }

    void OnDropKickHit()
    {
        if (!dkHitAny)
        {
            // Bounce back off the first body, all your momentum went into it.
            dkHitAny = true;
            dkVel = -dkVel.normalized * 2.5f;
            if (dkSrc) dkSrc.PlayOneShot(kickSfx.Next(), 1f);
            landDip = Mathf.Max(landDip, 0.4f);
        }
        Punch(7f, 0.7f);
        RE4Target.MakeNoise(transform.position, 15f);
    }

    // ------------------------------------------------------------------ vault launch

    void VaultLaunch(ref Vector3 planarVel, ref float vy)
    {
        Vector3 dir = Flat(exitVel);
        Vector3 look = Flat(transform.forward);
        if (dir == Vector3.zero) dir = look;
        else if (Vector3.Dot(look, dir) > 0.3f) dir = Vector3.Slerp(dir, look, 0.5f).normalized;

        float hs = new Vector3(exitVel.x, 0f, exitVel.z).magnitude;
        State = Move.None;
        softLanding = false;
        cc.enabled = true;
        prevGrounded = false;
        lastGrounded = -10f;
        jumpPressedAt = -10f;
        vaultEndedAt = -10f;
        slideEndedAt = -10f;
        jumpedThisAir = true; // can chain into a wall run
        launchVel = dir * Mathf.Max(vaultLaunchSpeed, hs);
        planarVel = launchVel;
        vy = vaultLaunchUp;
        launching = true;
        leaping = false;
        launchStart = Time.time;
        ShowPopup("VAULT LAUNCH");
        Punch(7f, 0.25f);
    }

    /// <summary>Keep the launch speed through the air (normal air control would bleed it off at once).</summary>
    void TickLaunch(bool grounded, ref Vector3 planarVel, float dt)
    {
        float t = Time.time - launchStart;
        if (State != Move.None || (grounded && t > 0.15f) || (t > 0.1f && (cc.collisionFlags & CollisionFlags.Sides) != 0))
        {
            launching = false;
            return;
        }
        if (leaping)
        {
            // On course for what you aimed at: look round all you like.
            if (Time.time > leapUntil) launching = false;
            planarVel = launchVel;
            return;
        }
        // A little steering toward where you look.
        Vector3 look = Flat(transform.forward);
        float speed = launchVel.magnitude * Mathf.Exp(-vaultLaunchDrag * dt);
        Vector3 dir = Vector3.RotateTowards(launchVel.normalized, look, 0.6f * dt, 0f);
        launchVel = dir * speed;
        planarVel = launchVel;
    }

    // ------------------------------------------------------------------ slide / roll / landing

    /// <summary>
    /// Called by RE4Player when crouch is pressed on the ground: slide if you're running, or sit down and go if the
    /// ground is steep enough. False: neither (it's a dodge).
    /// </summary>
    public bool TryStartSlide(Vector3 planarVel, bool sprinting)
    {
        if (State != Move.None || !cc.isGrounded) return false;
        Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
        float v = hv.magnitude;
        if (v >= player.walkSpeed * 1.1f && (sprinting || v > player.runSpeed * 0.95f))
        {
            // Kick off: the full surge if you've run or flown since the last one.
            float fresh = Mathf.Lerp(0.3f, 1f, (Time.time - slideEndedAt) / slideRecover);
            BeginSlide(hv / v, v, Mathf.Max(slideSpeed - v, 0.6f) * fresh);
            return true;
        }
        if (player.IsAiming || !Downhill(out Vector3 down, out float steep) || steep < 0.3f) return false;
        if (v > 0.5f && Vector3.Dot(hv, down) < -0.3f * v) return false; // backing or walking up it
        BeginSlide(v > 0.5f ? (hv / v + down).normalized : down, v, 1.5f);
        return true;
    }

    /// <summary>Slide off that way at that speed, with <paramref name="surge"/> m/s more to come over the next moments (within the cap).</summary>
    void BeginSlide(Vector3 dir, float speed, float surge)
    {
        slideDir = dir == Vector3.zero ? Flat(transform.forward) : dir;
        slideStart = slideFlatSince = Time.time;
        slideSpd = Mathf.Min(speed, slideMaxSpeed);
        slideSurge = Mathf.Clamp(slideBoostCap - slideSpd, 0f, surge);
        slideSurgeRate = slideSurge / 0.12f;
        slideGrade = SlopeAhead(slideDir);
        slideTurn = slideRamp = 0f;
        carrySpeed = 0f;
        launching = false;
        State = Move.Sliding;
        Punch(3f + slideSurge, 0.12f);
    }

    /// <summary>Crouch is held (or was tapped just now) and nothing speaks against going down into a slide.</summary>
    bool WantsSlide() =>
        player.InputLocked && !player.ActionLocked && !player.IsAiming && moveInput.y > -0.1f
        && (GameInput.Crouch || Time.time - rollPressedAt <= 0.15f);

    /// <summary>The ground's fall line underfoot (level, unit length) and its steepness (metres down per metre).</summary>
    bool Downhill(out Vector3 dir, out float steep)
    {
        dir = Vector3.zero;
        steep = 0f;
        if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var h, 1.2f, Mask, QueryTriggerInteraction.Ignore)
            || h.normal.y < 0.55f || h.normal.y > 0.999f || IsEnemy(h.collider)) return false;
        dir = Flat(h.normal);
        steep = Mathf.Sqrt(1f - h.normal.y * h.normal.y) / h.normal.y;
        return dir != Vector3.zero;
    }

    /// <summary>On a sheet-metal chute, heading down it.</summary>
    bool OnChute(Vector3 planarVel) =>
        Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var h, 0.9f, Mask, QueryTriggerInteraction.Ignore)
        && h.normal.y > 0.55f && h.normal.y < 0.97f && Vector3.Dot(Flat(planarVel), Flat(h.normal)) > 0.4f
        && h.collider.GetComponent<RE4Slick>();

    /// <summary>Too low to stand up here: under a duct or a pipe, stay down.</summary>
    public bool NoHeadroom =>
        Physics.SphereCast(transform.position + Vector3.up * 0.85f, 0.25f, Vector3.up, out var h, 0.74f, Mask, QueryTriggerInteraction.Ignore)
        && !IsEnemy(h.collider);

    /// <summary>Rise per metre of the ground ahead (negative downhill). Steps count, so stairs are a slope.</summary>
    float SlopeAhead(Vector3 dir)
    {
        const float d = 0.5f;
        Vector3 o = transform.position + Vector3.up * 0.5f;
        if (!Physics.Raycast(o, Vector3.down, out var a, 1.2f, Mask, QueryTriggerInteraction.Ignore)
            || !Physics.Raycast(o + dir * d, Vector3.down, out var b, 1.7f, Mask, QueryTriggerInteraction.Ignore)
            || IsEnemy(a.collider) || IsEnemy(b.collider))
            return 0f;
        return Mathf.Clamp((b.point.y - a.point.y) / d, -1.2f, 1.2f);
    }

    /// <summary>Hold this much ground speed (if above run speed) for a while after a fast move.</summary>
    void Carry(float speed)
    {
        if (speed > player.runSpeed + 0.3f) carrySpeed = Mathf.Max(carrySpeed, Mathf.Min(speed, momentumMaxCarry));
    }

    /// <summary>
    /// In the air: steer as usual, but don't lose speed above run speed (beyond a slow drag) while still
    /// pushing roughly that way. Called by RE4Player instead of its plain air acceleration.
    /// </summary>
    public Vector3 AirMove(Vector3 vel, Vector3 wish, float accel, float dt)
    {
        Vector3 v = Vector3.Lerp(vel, wish, 1f - Mathf.Exp(-accel * dt));
        float s0 = vel.magnitude, sw = wish.magnitude;
        if (s0 > sw && sw > 0.1f && Vector3.Dot(vel, wish) > 0f)
        {
            float keep = Mathf.MoveTowards(s0, sw, airMomentumDrag * dt);
            if (v.magnitude < keep && v.sqrMagnitude > 1e-4f) v = v.normalized * keep;
        }
        return v;
    }

    /// <summary>Called by RE4Player when crouch is pressed in the air.</summary>
    public void BufferRoll() => rollPressedAt = Time.time;

    Control TickSlide(bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        float now = Time.time, t = now - slideStart;
        bool held = player.InputLocked && GameInput.Crouch, sliding = grounded || t < 0.05f;

        // Steering: you go where you look (not when glancing back), A/D carve, and a slope pulls you round to its fall line.
        float off = Vector3.SignedAngle(slideDir, Flat(transform.forward), Vector3.up);
        float turn = Mathf.Abs(off) < 100f ? Mathf.Clamp(off * 5f, -slideSteer, slideSteer) : 0f;
        turn += moveInput.x * slideCarve;
        bool slope = Downhill(out Vector3 down, out float steep);
        if (grounded && slope)
            turn += Mathf.Sin(Vector3.SignedAngle(slideDir, down, Vector3.up) * Mathf.Deg2Rad)
                    * Mathf.Rad2Deg * slideSlopeAccel * steep / Mathf.Sqrt(1f + steep * steep) / Mathf.Max(slideSpd, 4f);
        slideTurn = Mathf.Lerp(slideTurn, turn, 1f - Mathf.Exp(-9f * dt));
        slideDir = Quaternion.AngleAxis(slideTurn * dt, Vector3.up) * slideDir;

        // Friction on the flat; gravity along the slope speeds you up downhill (ramps, stairs, pitched roofs).
        slideGrade = Mathf.Lerp(slideGrade, SlopeAhead(slideDir), 1f - Mathf.Exp(-10f * dt));
        if (grounded) slideRamp = slope ? -steep * Vector3.Dot(down, slideDir) : 0f; // climbing this steeply (for take-off)
        if (slideGrade < -0.08f) slideFlatSince = now;
        float flat = now - slideFlatSince;
        float sin = slideGrade / Mathf.Sqrt(1f + slideGrade * slideGrade);
        float drag = Mathf.Lerp(slideGlide, slideFriction, (flat - slideGlideTime) / 0.4f);
        if (moveInput.y < -0.1f) drag += slideBrake;
        if (sliding)
        {
            if (slideRamp > 0.15f && moveInput.y >= -0.1f) drag = Mathf.Min(drag, slideGlide); // up a ramp hardly slows you: they're for flying off
            slideSpd += (-sin * slideSlopeAccel * (sin > 0f ? 0.3f : 1f) - drag) * dt;
            float surge = Mathf.Min(slideSurge, slideSurgeRate * dt);
            slideSurge -= surge;
            slideSpd += surge;
        }
        slideSpd = Mathf.Min(slideSpd, slideMaxSpeed);

        bool low = NoHeadroom;
        if (low) slideSpd = Mathf.Max(slideSpd, slideEndSpeed); // keep going till you're out from under it
        planarVel = slideDir * Mathf.Max(slideSpd, 0f);
        SlideTackle();

        if (jumpBuffered && !low && (grounded || now - lastGrounded <= coyoteTime))
        {
            // Over a zombie, or over or up whatever is right in front, as from a run
            if (TryVaultZombie(planarVel) || TryClimbOrVault(planarVel, slideDir))
            {
                jumpPressedAt = -10f;
                return Control.Override;
            }
            vy = jumpSpeed + Mathf.Clamp(slideRamp * slideSpd, 0f, slideRampMax * 0.6f);
            lastGrounded = -10f;
            jumpPressedAt = -10f;
            // A proper slide first, then the leap: that's what adds speed.
            slideJumpedAt = now;
            if (t > 0.12f) planarVel = slideDir * (slideSpd + Mathf.Clamp(slideBoostCap - slideSpd, 0f, slideJumpBoost));
            LeaveGround();
            return Control.Normal;
        }

        // Off an edge (not just a bump or a stair): fly off it with all the speed, like a jump.
        if (!grounded && t > 0.05f
            && !Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, 0.8f, Mask, QueryTriggerInteraction.Ignore))
        {
            float ramp = Mathf.Clamp(slideRamp * slideSpd, 0f, slideRampMax);
            vy = Mathf.Max(vy, Mathf.Max(slideEdgeHop, ramp));
            if (ramp > 3f) Punch(5f, 0.2f);
            slideJumpedAt = now;
            LeaveGround();
            return Control.Normal;
        }

        // Up and running again as soon as running is as fast; holding crouch, stay down to the end.
        bool run = !held && player.InputLocked && GameInput.Sprint && moveInput.y > 0.1f;
        if (!low && t > 0.25f && (slideSpd <= (run ? player.runSpeed : slideEndSpeed) || flat > slideMaxTime))
        {
            EndSlide();
            Carry(slideSpd);
        }
        else if (t > 0.15f && (cc.collisionFlags & CollisionFlags.Sides) != 0
                 && new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude < slideSpd * 0.3f)
            EndSlide(); // slid into a wall
        return Control.Normal;
    }

    void EndSlide()
    {
        State = Move.None;
        slideEndedAt = Time.time;
    }

    void LeaveGround()
    {
        State = Move.None;
        jumpedThisAir = true;  // can chain into a wall run
        slideEndedAt = -10f;   // the next surge is a full one
    }

    /// <summary>Anything standing in front of your feet mid-slide has its legs taken out.</summary>
    void SlideTackle()
    {
        Vector3 c = transform.position + Vector3.up * 0.45f + slideDir * 0.6f;
        int n = Physics.OverlapSphereNonAlloc(c, 0.6f, dkCols, Mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var box = dkCols[i].GetComponent<TargetHitbox>();
            if (!box || !box.owner || !box.owner.IsAlive || box.owner.Ragdolled || box.owner.IsFlying
                || box.owner.Crawling || box.owner.CurrentState == RE4Target.State.Knockdown)
                continue;
            box.owner.DropKick(slideDir * 3f, slideTackleDamage, true);
            if (!dkSrc)
            {
                dkSrc = gameObject.AddComponent<AudioSource>();
                dkSrc.playOnAwake = false;
                dkSrc.spatialBlend = 0f;
                dkSrc.priority = 25;
                kickSfx = Sfx.Kick();
            }
            dkSrc.PlayOneShot(kickSfx.Next(), 0.8f);
            Punch(3f, 0.4f);
            RE4Target.MakeNoise(transform.position, 12f);
        }
    }

    Control TickRoll(ref Vector3 planarVel)
    {
        float p = (Time.time - rollStart) / rollTime;
        // Dip a little through the tuck, then come out at the boost speed (no hitch into the run).
        float speed = Mathf.Lerp(rollSpeed, rollBoostSpeed, Mathf.SmoothStep(0f, 1f, p)) * (1f - 0.12f * Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI));
        rollDir = Vector3.RotateTowards(rollDir, Flat(transform.forward), 1.2f * Time.deltaTime, 0f); // slight steering
        planarVel = rollDir * speed;
        if (p >= 1f)
        {
            State = Move.None;
            Carry(rollBoostSpeed);
            if (WantsSlide()) BeginSlide(rollDir, rollBoostSpeed, 0.5f); // still holding crouch: out of the roll into a slide
        }
        return Control.Normal;
    }

    /// <summary>
    /// Momentum on the ground: after a roll, landing, vault, climb or slide, keep the extra speed (easing back to
    /// run speed) while you keep pushing forward.
    /// </summary>
    void TickCarry(Vector2 move, bool grounded, ref Vector3 planarVel, float dt)
    {
        if (carrySpeed <= 0f) return;
        if (State != Move.None) return; // the move in progress sets its own speed
        if (move.y < 0.1f || player.IsAiming || player.IsCrouching) { carrySpeed = 0f; return; }
        if (!grounded) return; // jumps keep whatever they took off with
        carrySpeed -= (player.IsSprinting ? momentumDecay : momentumDecay * 6f) * dt; // let go of Shift to stop short, on a small deck say
        if (carrySpeed <= player.runSpeed) { carrySpeed = 0f; return; }
        Vector3 hv = new Vector3(planarVel.x, 0f, planarVel.z);
        if (hv.magnitude < carrySpeed && hv.sqrMagnitude > 0.25f) planarVel = hv.normalized * carrySpeed;
    }

    void OnLand(float impact, float airTime, ref Vector3 planarVel)
    {
        if (!softLanding && impact > 5f && OnSomethingSoft())
        {
            if (impact >= hardLandingSpeed) ShowPopup("SOFT LANDING");
            Punch(5f, 0.25f);
            softLanding = true;
        }
        if (softLanding) impact = Mathf.Min(impact, hardLandingSpeed - 0.1f);
        softLanding = false;
        if (State == Move.None && TryLandSliding(impact, airTime)) return;
        if (impact < hardLandingSpeed)
        {
            if (impact > 5f) landDip = Mathf.Max(landDip, 0.3f);
            // Momentum: land running and keep the speed you came in with.
            if (State == Move.None) Carry(airPlanar.magnitude);
            return;
        }

        if (Time.time - rollPressedAt <= rollBufferTime)
        {
            if (State == Move.Grappling) DetachHook(); // the roll replaces the swing
            Vector3 hv = airPlanar;
            rollDir = hv.sqrMagnitude > 0.25f ? hv.normalized : transform.forward;
            rollSpeed = Mathf.Max(hv.magnitude, 4f);
            rollStart = Time.time;
            rollPitch0 = CameraPitch;
            State = Move.Rolling;
            ShowPopup("SAFETY ROLL");
            Punch(4f, 0.35f);
            return;
        }

        landDip = 1f;
        planarVel *= 0.3f;
        carrySpeed = 0f;
        Punch(0f, impact > fallDamageSpeed ? 0.9f : 0.55f);
        if (impact > fallDamageSpeed)
            player.TakeDamage(Mathf.RoundToInt((impact - fallDamageSpeed) * fallDamagePerMetrePerSecond));
    }

    /// <summary>
    /// Come down with crouch held: straight into a slide, with a little extra speed for it. A slope turns part of the
    /// fall into speed along it, and only the rest counts as impact. Too hard a hit and it's up to the safety roll.
    /// </summary>
    bool TryLandSliding(float impact, float airTime)
    {
        if (!WantsSlide()) return false;
        float v = airPlanar.magnitude;
        Vector3 dir = v > 0.5f ? airPlanar / v : Vector3.zero;
        float speed = v, into = impact;
        if (Downhill(out Vector3 down, out float steep) && steep > 0.15f)
        {
            if (dir == Vector3.zero) dir = down;
            float g = steep * Vector3.Dot(down, dir), k = 1f + g * g;       // falls g per metre this way
            into = Mathf.Max(0f, impact - v * g) / Mathf.Sqrt(k);
            if (g > 0f) speed = Mathf.Max(v, (v + impact * g) / k);
        }
        if (speed < 3.5f || into >= fallDamageSpeed) return false;

        // Only a real drop or jump earns the push, not a kerb.
        bool real = airTime > 0.2f && impact > 2.5f;
        float push = Mathf.Max(slideLandBoost, (slideSpeed - speed) * 0.85f) * Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(3f, 7f, impact));
        BeginSlide(dir, speed, real ? push : 0f);
        landDip = Mathf.Max(landDip, 0.2f);
        if (!real) return true;
        slideChain = Time.time - slideJumpedAt < 2.5f ? slideChain + 1 : 1;
        ShowPopup(slideChain > 1 ? "SLIDE x" + slideChain : "SLIDE");
        return true;
    }

    /// <summary>Rubbish bags, a mattress, a taut awning: break any fall. As wide as you are, so catching just the rim counts.</summary>
    bool OnSomethingSoft() =>
        Physics.SphereCast(transform.position + Vector3.up, cc.radius + 0.04f, Vector3.down, out var h, 1f, Mask, QueryTriggerInteraction.Ignore)
        && h.collider.GetComponentInParent<RE4Soft>();

    // ------------------------------------------------------------------ grappling hook

    Vector3 ChestPos => transform.position + Vector3.up * 1.3f;
    Vector3 HandPos => player.Cam.transform.TransformPoint(new Vector3(-0.19f, -0.155f, 0.50f));

    // Target picked by UpdateHookTarget, copied into the active hook by FireHook.
    Vector3 hookTargetNormal, hookTargetLip, hookTargetInward;
    bool hookTargetIsLedge;
    float hookTargetRope;

    // Active hook
    Vector3 anchorNormal, lip, lipInward;
    bool zipToLedge;
    float blockedSince, lipOut, zipNearest, zipNearestAt;

    /// <summary>The marker only shows when E would do something.</summary>
    bool CanFireHook => State != Move.Climbing && State != Move.Vaulting && State != Move.Grappling && State != Move.Ziplining
                        && State != Move.Swinging && State != Move.Hanging && !OnPipe
                        && Time.time >= hookReadyAt && !player.IsAiming && !player.ActionLocked;

    void UpdateHookTarget()
    {
        HookTargetValid = false;
        if (!CanFireHook) return;
        Transform cam = player.Cam.transform;

        // Exact ray first, then a fat ray so near-misses on thin beams / edges still count.
        bool ok = Physics.Raycast(cam.position, cam.forward, out var h, hookRange, Mask, QueryTriggerInteraction.Ignore)
                  && CheckHookHit(h);
        if (!ok && Physics.SphereCast(cam.position, hookAimAssistRadius, cam.forward, out var sh, hookRange, Mask,
                                      QueryTriggerInteraction.Ignore))
            ok = CheckHookHit(sh);
        HookTargetValid = ok;
    }

    bool CheckHookHit(RaycastHit h)
    {
        hookTargetPerch = false;
        if (IsEnemy(h.collider) || h.point == Vector3.zero || h.collider.GetComponent<NoGrapple>()) return false;
        float feetY = transform.position.y;

        // Light pole: zip up and land on its cap, wherever on the pole you hooked.
        var perch = h.collider.GetComponent<RE4Perch>();
        if (perch)
        {
            Vector3 top = perch.Top;
            if (top.y <= feetY + 1f || !HasHeadroom(top + Vector3.up * 0.02f)) return false;
            Vector3 flat = new Vector3(top.x - transform.position.x, 0f, top.z - transform.position.z);
            Vector3 inward = flat.sqrMagnitude > 0.04f ? flat.normalized
                           : new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            hookTargetIsLedge = true;
            hookTargetInward = inward;
            hookTargetLip = top - inward * 0.45f; // TryHookMantle stands us at lip + inward * 0.45 = the cap
            hookTarget = h.point;
            hookTargetNormal = h.normal;
            hookTargetPerch = true;
            return true;
        }

        // Lamp arm: always a swing, never a ledge (too thin to stand on).
        hookTargetIsLedge = !h.collider.GetComponent<RE4SwingBar>()
                            && FindHookLedge(h, out hookTargetLip, out hookTargetInward);
        if (hookTargetIsLedge && hookTargetLip.y > feetY + 1f)
        {
            hookTarget = h.point;
            hookTargetNormal = h.normal;
            return true;
        }
        hookTargetIsLedge = false;
        if (h.point.y <= feetY + hookMinHeight || !RoomToSwing(h, out hookTargetRope)) return false;
        hookTarget = h.point;
        hookTargetNormal = h.normal;
        return true;
    }

    static readonly RaycastHit[] sceneryHits = new RaycastHit[32];

    /// <summary>The first thing along a ray that isn't an enemy.</summary>
    static bool SceneryRay(Vector3 from, Vector3 dir, float dist, out RaycastHit hit)
    {
        hit = default;
        int n = Physics.RaycastNonAlloc(from, dir, sceneryHits, dist, Mask, QueryTriggerInteraction.Ignore);
        bool found = false;
        for (int i = 0; i < n; i++)
            if ((!found || sceneryHits[i].distance < hit.distance) && !IsEnemy(sceneryHits[i].collider))
            {
                hit = sceneryHits[i];
                found = true;
            }
        return found;
    }

    /// <summary>
    /// Could you really swing from here? It has to be high enough over the ground below it for your feet to clear, with
    /// room to come out the far side: a wall you'd fly straight into is no use, one you pass alongside is.
    /// <paramref name="rope"/> is how short to reel in.
    /// </summary>
    bool RoomToSwing(RaycastHit h, out float rope)
    {
        Vector3 n = Mathf.Abs(h.normal.y) < 0.7f ? Flat(h.normal) : Vector3.zero;
        Vector3 under = h.point + n * 0.5f + Vector3.down * 0.05f;
        Vector3 to = new Vector3(under.x - transform.position.x, 0f, under.z - transform.position.z);
        Vector3 dir = to.sqrMagnitude > 1f ? to.normalized : Flat(transform.forward); // right below it: you go the way you're looking

        const float chest = 1.3f, far = 60f;
        float drop = SceneryRay(under, Vector3.down, far, out var ground) ? ground.distance : far;
        float longest = drop - chest - hookGroundClear;
        rope = Mathf.Clamp(Vector3.Distance(ChestPos, h.point) * hookReelFraction, hookMinRope, Mathf.Max(hookMinRope, longest));
        if (longest < hookMinRope) return false;

        Vector3 low = under + Vector3.down * rope;
        if (Physics.CheckSphere(low, 0.3f, Mask, QueryTriggerInteraction.Ignore)) return false;
        if (!SceneryRay(low, dir, 2.5f, out var wall)) return true;
        // Something in the way down there: fine if you'd only slide along it.
        Vector3 along = Flat(wall.normal);
        float into = -Vector3.Dot(dir, along);
        return into < 0.8f && !SceneryRay(low, Flat(dir + along * (into + 0.05f)), 2.5f, out _);
    }

    /// <summary>Is this hit on (or just below) a ledge you could stand on? Returns the lip and the inward direction.</summary>
    bool FindHookLedge(RaycastHit h, out Vector3 lipPoint, out Vector3 inward)
    {
        lipPoint = inward = Vector3.zero;
        Vector3 n = h.normal, p = h.point;

        if (n.y > 0.7f)
        {
            // Top surface: find the edge nearest us by casting horizontally just under the top.
            Vector3 flat = new Vector3(p.x - transform.position.x, 0f, p.z - transform.position.z);
            if (flat.sqrMagnitude < 0.01f) return false;
            inward = flat.normalized;
            lipPoint = p;
            Vector3 o = new Vector3(transform.position.x, p.y - 0.25f, transform.position.z);
            if (Physics.Raycast(o, inward, out var edge, flat.magnitude + 0.3f, Mask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(edge.normal.y) < 0.3f && !IsEnemy(edge.collider)
                && Vector2.Distance(new Vector2(edge.point.x, edge.point.z), new Vector2(p.x, p.z)) < 6f)
            {
                inward = new Vector3(-edge.normal.x, 0f, -edge.normal.z).normalized;
                lipPoint = new Vector3(edge.point.x, p.y, edge.point.z);
            }
        }
        else
        {
            if (!HookFace(h, out Vector3 face, out inward) || !TopAbove(face, inward, out float topY, out bool deep)) return false;
            // The top edge may be set back from a cornice we hit, or stand out past the wall.
            lipPoint = new Vector3(face.x, topY, face.z);
            if (Physics.Raycast(lipPoint - inward - Vector3.up * 0.05f, inward, out var edge, 1.6f, Mask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(edge.normal.y) < 0.3f && Vector3.Dot(-edge.normal, inward) > 0.7f)
                lipPoint = new Vector3(edge.point.x, topY, edge.point.z);
            // A thin wall is only worth it with a roof right behind (a parapet), not a drop.
            if (!deep && !Physics.Raycast(lipPoint + inward * 0.6f + Vector3.up * 0.2f, Vector3.down, 1.5f, Mask, QueryTriggerInteraction.Ignore))
                return false;
        }

        if (HasHeadroom(lipPoint + inward * 0.45f + Vector3.up * 0.02f)) return true;
        // Something's stood just there (a chimney, a billboard's leg): right on the edge, or a step to either side.
        Vector3 edgeLip = lipPoint, right = Vector3.Cross(Vector3.up, inward);
        for (int i = 0; i < 5; i++)
        {
            float side = i == 0 ? 0f : (i % 2 == 0 ? -0.5f : 0.5f) * ((i + 1) / 2);
            lipPoint = edgeLip + right * side - inward * (i == 0 ? 0.25f : 0f);
            Vector3 stand = lipPoint + inward * 0.45f;
            if (HasHeadroom(stand + Vector3.up * 0.02f)
                && Physics.Raycast(edgeLip + right * side + inward * 0.15f + Vector3.up * 0.2f, Vector3.down, out var top, 0.4f, Mask, QueryTriggerInteraction.Ignore)
                && top.normal.y > 0.7f)
                return true;
        }
        return false;
    }

    /// <summary>
    /// The upright face at a hit: the wall itself or, having caught the underside or rim of something that sticks out of a
    /// wall (a cornice, a balcony), the front of that. False: the underside of something free-standing, so swing from it.
    /// </summary>
    bool HookFace(RaycastHit h, out Vector3 face, out Vector3 inward)
    {
        face = h.point;
        inward = Flat(-h.normal);
        if (Mathf.Abs(h.normal.y) < 0.3f) return true;

        Vector3 to = Flat(h.point - transform.position);
        if (to == Vector3.zero) return false;
        if (h.normal.y < 0f && !SceneryRay(h.point + Vector3.down * 0.1f, to, 1f, out _)) return false;
        for (int i = 0; i < 3; i++)
        {
            float dy = i == 0 ? 0.05f : i == 1 ? 0.15f : -0.05f;
            if (!Physics.Raycast(h.point - to * 1.2f + Vector3.up * dy, to, out var f, 1.7f, Mask, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(f.normal.y) > 0.3f || IsEnemy(f.collider))
                continue;
            face = new Vector3(f.point.x, h.point.y, f.point.z);
            inward = Flat(-f.normal);
            return true;
        }
        return false;
    }

    /// <summary>
    /// The highest top within hookLedgeSnap above a point on a wall. False if the wall carries on up.
    /// <paramref name="deep"/>: it's wide enough to stand on.
    /// </summary>
    bool TopAbove(Vector3 face, Vector3 inward, out float topY, out bool deep)
    {
        topY = float.MinValue;
        deep = false;
        for (int i = 0; i < 4; i++)
        {
            float k = 0.08f + 0.123f * i; // to 0.45 m in, where you'll stand: over a cornice, a coping, a parapet
            Vector3 o = face + inward * k + Vector3.up * hookLedgeSnap;
            if (Physics.CheckSphere(o, 0.05f, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (!Physics.Raycast(o, Vector3.down, out var top, hookLedgeSnap + 0.1f, Mask, QueryTriggerInteraction.Ignore)
                || top.normal.y < 0.7f || IsEnemy(top.collider))
                continue;
            if (top.point.y > topY + 0.02f) { topY = top.point.y; deep = false; }
            if (i >= 2 && top.point.y > topY - 0.02f) deep = true;
        }
        return topY > float.MinValue;
    }

    void FireHook()
    {
        State = Move.Grappling;
        anchor = hookTarget;
        anchorNormal = hookTargetNormal;
        zipToLedge = hookTargetIsLedge;
        anchorPerch = hookTargetPerch;
        lip = hookTargetLip;
        lipInward = hookTargetInward;
        ropeTarget = hookTargetRope;
        hookAttached = hookPaused = false;
        hookFiredAt = Time.time;
        hookPressedAt = hookGraceUntil = -10f;
        hookTravelTime = Vector3.Distance(HandPos, anchor) / hookTravelSpeed;
        hookSfx.PlayOneShot(hookFireClip);

        // How far a cornice, sill or awning sticks out below the lip: the way up goes round it.
        lipOut = 0f;
        if (!zipToLedge || anchorPerch) return;
        for (float y = 0.1f; y < 2.5f; y += 0.15f)
            if (Physics.Raycast(lip - lipInward * 1.2f + Vector3.down * y, lipInward, out var h, 1.2f, Mask, QueryTriggerInteraction.Ignore)
                && !IsEnemy(h.collider))
                lipOut = Mathf.Max(lipOut, 1.2f - h.distance);
        lipOut = Mathf.Min(lipOut, 0.8f);
    }

    void DetachHook()
    {
        if (hookAttached) hookSfx.PlayOneShot(hookReleaseClip);
        State = Move.None;
        hookAttached = false;
        hookPressedAt = -10f;
        hookReadyAt = Time.time + hookCooldown;
    }

    /// <summary>Pull ourselves over the lip of the ledge we zipped to.</summary>
    bool TryHookMantle()
    {
        Vector3 stand = lip + lipInward * 0.45f;
        if (!HasHeadroom(stand + Vector3.up * 0.02f)) return false;
        float h = Mathf.Max(0f, lip.y - transform.position.y);

        hookSfx.PlayOneShot(hookReleaseClip, 0.7f);
        if (anchorPerch) hookSfx.PlayOneShot(poleSwaySfx.Next()); // lands on the cap a beat later, then sways
        SetGrip(lip, lipInward);
        hookAttached = false;
        hookReadyAt = Time.time + hookCooldown;
        State = Move.Climbing;
        BeginPath(stand, lipInward * (anchorPerch ? 2f : 3f), lip.y, 0.25f + 0.1f * h);
        return true;
    }

    /// <summary>
    /// A building between you and the anchor. Sills, beams, poles and the like don't count (the rope would slip round
    /// them), and nor do enemies.
    /// </summary>
    bool RopeBlocked(Vector3 from)
    {
        Vector3 d = anchor + anchorNormal * 0.3f - from;
        float len = d.magnitude;
        if (len < 1f || !SceneryRay(from, d / len, len, out var near)) return false;
        float back = SceneryRay(from + d, -d / len, len, out var far) ? far.distance : 0f;
        return len - near.distance - back > 1f;
    }

    Control TickGrapple(Vector2 move, bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        float now = Time.time;

        // Paused, or in the case: hang on, and leave a moment afterwards to get a finger back on E.
        if (dt <= 0f || Time.timeScale == 0f)
        {
            hookGraceUntil = now + 0.75f;
            if (!hookAttached) return Control.Normal;
            hookPaused = true;
            planarVel = new Vector3(swingVel.x, 0f, swingVel.z);
            vy = swingVel.y;
            return Control.NoGravity;
        }
        if (GameInput.Grapple) hookGraceUntil = -10f;

        // Swing: let go of E to drop off. Zip: a tap is enough; press E again to cancel.
        bool cancel = !player.InputLocked
                      || (!zipToLedge && !GameInput.Grapple && now > hookGraceUntil)
                      || (zipToLedge && GameInput.GrapplePressed && now - hookFiredAt > 0.15f);
        if (cancel) { DetachHook(); return Control.Normal; }

        if (!hookAttached)
        {
            if (now - hookFiredAt < hookTravelTime) // hook still flying: you can jump to meet it
            {
                TryJump(move, jumpBuffered, grounded, ref planarVel, ref vy);
                return Control.Normal;
            }
            hookAttached = true;
            jumpBuffered = false; // Space only jumps off a rope you're already on
            jumpPressedAt = -10f;
            Sfx.PlayAt((anchorPerch ? poleBiteSfx : hookBiteSfx).Next(), anchor, 1f, 8f); // heard from where it bit
            hookSfx.PlayOneShot(hookTautClip);
            groundedSince = -1f;
            blockedSince = -1f;
            zipNearest = float.MaxValue;
            zipNearestAt = now;
            swingVel = planarVel + Vector3.up * vy;
            ropeLength = Vector3.Distance(ChestPos, anchor);
            if (!zipToLedge)
            {
                swingVel += (anchor - ChestPos).normalized * hookYank; // initial tug
                if (grounded) swingVel.y = Mathf.Max(swingVel.y, hookLift);
            }
        }
        else if (!hookPaused)
        {
            // Real velocity from last frame, so walls / ceilings we bumped into kill the matching speed.
            swingVel = cc.velocity;
        }
        hookPaused = false;

        Vector3 chest = ChestPos;
        Vector3 vel = swingVel;

        if (jumpBuffered)
        {
            DetachHook();
            jumpPressedAt = -10f;
            Vector3 hv = new Vector3(vel.x, 0f, vel.z);
            planarVel = hv * 1.1f + transform.forward * 1.5f;
            vy = Mathf.Max(vel.y, 0f) + hookJumpBoost;
            return Control.Normal;
        }

        if (zipToLedge)
        {
            float feetY = transform.position.y;
            Vector3 flatToLip = new Vector3(lip.x - chest.x, 0f, lip.z - chest.z);
            float side = Vector3.Dot(flatToLip, lipInward); // > 0: still outside the edge

            // Close enough to the lip: climb over (with your head past anything that sticks out below it).
            float below = lipOut > 0.05f ? 1.5f : maxClimbHeight;
            if (feetY > lip.y - below && side < 1.1f + lipOut && flatToLip.magnitude < 2f + lipOut && TryHookMantle())
                return Control.Override;
            bool bumped = (cc.collisionFlags & CollisionFlags.Sides) != 0;
            // Bumped into a wall just short of it (edge wasn't where we guessed): climb the ledge that's there.
            if (bumped && flatToLip.sqrMagnitude > 0.01f && flatToLip.magnitude < 2.5f
                && FindLedge(flatToLip.normalized, out Vector3 wp, out Vector3 inw, out float topY) && topY > lip.y - 1f)
            {
                lip = new Vector3(wp.x, topY, wp.z);
                lipInward = inw;
                if (TryHookMantle()) return Control.Override;
            }
            // Overshot onto the top: just let go and land.
            if (feetY > lip.y + 0.05f && side < 0f) { DetachHook(); planarVel = lipInward * 3f; vy = 1f; return Control.Normal; }

            // Fly to a point just outside and above the lip.
            float stand = 0.35f + (lipOut > 0.05f ? lipOut + 0.15f : 0f);
            Vector3 pull = lip - lipInward * stand + Vector3.up * 1.5f;
            Vector3 to = pull - chest;
            float d = to.magnitude;
            // Wedged under or behind something: let go rather than hang there.
            if (d < zipNearest - 0.25f) { zipNearest = d; zipNearestAt = now; }
            if (now - zipNearestAt > 0.6f) { DetachHook(); return Control.Normal; }

            Vector3 want = to / Mathf.Max(d, 1e-3f) * Mathf.Min(hookZipSpeed, 4f + d * 5f);
            if (bumped && feetY < lip.y) want.y = Mathf.Max(want.y, 8f);                        // up and over what's in the way
            if ((cc.collisionFlags & CollisionFlags.Above) != 0) want -= lipInward * 6f;        // out from under it
            else if (side < stand && feetY < lip.y) want -= lipInward * Mathf.Min((stand - side) * 8f, 5f);
            vel = Vector3.MoveTowards(vel, want, hookZipAccel * dt);
        }
        else
        {
            Vector3 toAnchor = anchor - chest;
            float dist = toAnchor.magnitude;
            Vector3 dirIn = toAnchor / Mathf.Max(dist, 1e-3f);

            // Round the back of a building for a moment, or reeled in and still stood on the ground: let go.
            if (!RopeBlocked(chest)) blockedSince = -1f;
            else if (blockedSince < 0f) blockedSince = now;
            if (!grounded || vel.y > 0.1f || ropeLength > ropeTarget + 0.05f) groundedSince = -1f;
            else if (groundedSince < 0f) groundedSince = now;
            if (blockedSince > 0f && now - blockedSince > 0.5f || groundedSince > 0f && now - groundedSince > 0.4f)
            {
                DetachHook();
                return Control.Normal;
            }

            // Pendulum: gravity + steering, then the rope stops us moving outward and reels us in.
            vel += Vector3.up * (player.gravity * dt);
            vel += (transform.forward * move.y + transform.right * move.x) * (swingAcceleration * dt);

            ropeLength = Mathf.MoveTowards(ropeLength, ropeTarget, hookReelSpeed * dt);
            if (dist > ropeLength)
            {
                float outward = Vector3.Dot(vel, -dirIn);
                if (outward > 0f) vel += dirIn * outward;
                // Close the gap at a speed proportional to it (frame-rate independent).
                float need = Mathf.Min((dist - ropeLength) * 6f, hookReelSpeed * 2f);
                float inward = Vector3.Dot(vel, dirIn);
                if (inward < need) vel += dirIn * (need - inward);
            }
            vel *= 1f - 0.1f * dt;

            // Skim over the ground instead of dragging along it.
            if (SceneryRay(transform.position + Vector3.up * 0.4f, Vector3.down, 0.4f + hookGroundClear, out var ground) && ground.normal.y > 0.6f)
                vel.y = Mathf.Max(vel.y, (0.4f + hookGroundClear - ground.distance) * 8f);
        }

        vel = Vector3.ClampMagnitude(vel, hookMaxSpeed);
        swingVel = vel;
        planarVel = new Vector3(vel.x, 0f, vel.z);
        vy = vel.y;
        return Control.NoGravity;
    }

    void UpdateRope()
    {
        UpdateReelSound();
        bool show = State == Move.Grappling;
        rope.enabled = show;
        hookHead.gameObject.SetActive(show);
    }

    /// <summary>Ropes end in your hands, so they're drawn once the view has moved.</summary>
    void LateUpdate()
    {
        if (State == Move.Gliding)
            for (int k = 0; k < gliderLines.Length; k++)
            {
                gliderLines[k].SetPosition(0, gliderTips[k].position);
                gliderLines[k].SetPosition(1, GliderHandle(k % 2 == 0 ? -1f : 1f));
            }
        if (State != Move.Grappling) return;

        Vector3 start = HandPos;
        float p = hookAttached ? 1f : Mathf.Clamp01((Time.time - hookFiredAt) / Mathf.Max(hookTravelTime, 1e-3f));
        Vector3 end = Vector3.Lerp(start, anchor, p);
        rope.SetPosition(0, start);
        rope.SetPosition(1, end);
        hookHead.position = end;
        if ((end - start).sqrMagnitude > 1e-4f) hookHead.rotation = Quaternion.LookRotation(end - start);
    }

    /// <summary>Winch loop while hooked: full while reeling in or zipping, a low hum while just swinging.</summary>
    void UpdateReelSound()
    {
        bool on = State == Move.Grappling && hookAttached;
        if (on && !reelSrc.isPlaying) { reelSrc.volume = 0f; reelSrc.Play(); }
        if (!reelSrc.isPlaying) return;
        bool reeling = zipToLedge || ropeLength > ropeTarget + 0.05f;
        float target = on ? (reeling ? 1f : 0.25f) : 0f;
        reelSrc.volume = Mathf.MoveTowards(reelSrc.volume, target, Time.deltaTime * (on ? 6f : 10f));
        float speed = cc.enabled ? cc.velocity.magnitude : 0f;
        reelSrc.pitch = Mathf.Lerp(reelSrc.pitch, (reeling ? 0.9f : 0.7f) + 0.5f * Mathf.Clamp01(speed / hookMaxSpeed), 1f - Mathf.Exp(-8f * Time.deltaTime));
        if (!on && reelSrc.volume <= 0f) reelSrc.Stop();
    }

    // ------------------------------------------------------------------ paraglider

    bool CanDeployGlider() =>
        !Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, glideMinHeight + 0.1f, Mask,
                         QueryTriggerInteraction.Ignore);

    /// <summary>
    /// Shift in the air opens the glider. So does another press of Space, when the jump you're in would end in a fall
    /// that hurts: not with a wall ahead to grab or climb, nor on the way to a roof you'd simply run on from.
    /// A press a little early (still too low, or only just off the edge) is remembered for a moment.
    /// </summary>
    bool WantsGlider(Vector3 planarVel, float vy)
    {
        float now = Time.time;
        if (GameInput.SprintPressed) { glidePressedAt = now; glideBySpace = false; }
        else if (GameInput.JumpPressed) { glidePressedAt = now; glideBySpace = true; }
        if (now - glidePressedAt > glideBuffer || now - lastGrounded <= 0.25f || !CanDeployGlider()) return false;
        if (!glideBySpace) return true;

        if (launching && leaping || now - offWallAt < 0.3f) return false;
        Vector3 at = transform.position + Vector3.up * 0.5f, v = new Vector3(planarVel.x, vy, planarVel.z);
        if (Physics.Raycast(at + Vector3.up * 0.5f, Flat(transform.forward), 2.5f, Mask, QueryTriggerInteraction.Ignore)) return false;
        const float step = 0.1f;
        for (float t = 0f; t < 1.5f; t += step)
        {
            v.y += player.gravity * step;
            Vector3 d = v * step;
            // (a little further than the step, or one that ends just touching something would start the next inside it, and miss it)
            if (Physics.SphereCast(at, 0.3f, d.normalized, out var h, d.magnitude + 0.1f, Mask, QueryTriggerInteraction.Ignore))
                return h.normal.y > 0.6f && vy * Mathf.Abs(vy) + 2f * player.gravity * (transform.position.y - h.point.y) < -fallDamageSpeed * fallDamageSpeed;
            at += d;
        }
        return true;
    }

    void StartGlide(Vector3 planarVel, float vy)
    {
        State = Move.Gliding;
        glideStart = Time.time;
        glidePressedAt = jumpPressedAt = -10f;
        glideVel = new Vector3(planarVel.x, 0f, planarVel.z);
        glideAir = glideVel.magnitude;                                         // it keeps whatever speed you bring
        glideDir = glideAir > 1f ? glideVel / glideAir : transform.forward;
        glideDrift = Vector3.zero;
        glideTurn = glideBank = glideTilt = gliderYaw = 0f;
        glideMoved = false;
        glideJolt = Mathf.InverseLerp(-3f, 16f, -vy);
        Punch(3f + 6f * glideJolt, 0.2f + 0.3f * glideJolt);
        hookSfx.PlayOneShot(gliderOpenClip, 0.6f + 0.4f * glideJolt);
    }

    void StowGlider(bool sound = true)
    {
        State = Move.None;
        if (sound) hookSfx.PlayOneShot(gliderCloseClip);
    }

    /// <summary>
    /// The glider has one airspeed and a heading that swings round to where you look, so turning never costs speed.
    /// Looking down trades height for speed and looking up (or S) trades it back; without extra speed it just sinks slowly.
    /// </summary>
    Control TickGlide(Vector2 move, bool jumpBuffered, bool grounded, ref Vector3 planarVel, ref float vy, float dt)
    {
        // Paused, or in the case: hang there, and carry on afterwards.
        if (dt <= 0f || Time.timeScale == 0f)
        {
            glideMoved = false;
            planarVel = glideVel;
            return Control.NoGravity;
        }
        bool input = player.InputLocked;
        if (grounded)
        {
            StowGlider();
            if (move.y > 0.1f) Carry(glideVel.magnitude); // land running
            return Control.Normal;
        }
        if (input && (GameInput.CrouchPressed || jumpBuffered && jumpPressedAt > glideStart + 0.35f)) // (not on the tail of a double tap)
        {
            jumpPressedAt = glidePressedAt = -10f;
            StowGlider();
            return Control.Normal;
        }

        // Fly into a ledge while pushing forward: grab it.
        if (input && move.y > 0.1f && (TryClimbOrVault(glideVel, transform.forward) || TryGrabHold())) return Control.Override;

        if (glideMoved && (cc.collisionFlags & CollisionFlags.Sides) != 0) GlideHit();

        // Heading: swings round to where you look, easing in and out of the turn. Slower the faster you fly.
        float extra = Mathf.Max(0f, glideAir - (glideSpeed + glidePushExtra));
        float rate = glideTurnRate * Mathf.Lerp(1f, 0.65f, extra / 10f);
        float turn = Mathf.SmoothDampAngle(0f, Vector3.SignedAngle(glideDir, transform.forward, Vector3.up), ref glideTurn, glideTurnTime, rate, dt);
        glideDir = Flat(Quaternion.AngleAxis(turn, Vector3.up) * glideDir);
        glideBank = Mathf.Lerp(glideBank, Mathf.Clamp(glideTurn * 0.28f + move.x * 12f, -45f, 45f), 1f - Mathf.Exp(-9f * dt));

        // What the stick and the view ask for
        float push = Mathf.Max(0f, move.y), brake = Mathf.Max(0f, -move.y);
        float trim = glideSpeed + push * glidePushExtra - brake * glideSlowExtra;
        float sink = Mathf.Lerp(glideSink, glideSlowSink, brake);
        float dive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(glideDiveFrom, glideDiveFull, player.LookPitch)) * (1f - brake);
        float pull = Mathf.Max(Mathf.InverseLerp(5f, 25f, -player.LookPitch), brake * 0.8f);
        float rise = pull * extra * glideClimb;                                // only speed from a dive or a launch lifts you

        // Rising air: carries you up, eases you in towards its middle, and slows you so you can stay in it. W flies on out.
        float lift = RE4Updraft.LiftAt(transform.position + Vector3.up, out float share, out Vector3 inward);
        float air = lift + share * glideSink;
        float inside = Mathf.Clamp01(share * 5f);
        trim *= Mathf.Lerp(1f, Mathf.Lerp(0.45f, 0.85f, push), inside);

        // Height for speed, speed for height (never more back than you put in)
        float climbing = vy - air + sink;
        float traded = climbing < 0f ? glideDiveGain * Mathf.Max(climbing, -dive * glideDiveSink) : Mathf.Min(climbing, rise);
        glideAir += player.gravity * traded / Mathf.Max(glideAir, 5f) * dt;
        if (glideAir < trim) glideAir = Mathf.MoveTowards(glideAir, trim, glideAccel * dt);
        else
        {
            float drag = climbing > 0f && rise > 0f ? 0f : glideDrag + 0.2f * (glideAir - trim); // extra speed lasts
            glideAir = Mathf.MoveTowards(glideAir, trim, Mathf.Max(drag, glideBrake * Mathf.Max(rise > 0f ? 0f : brake, inside * (1f - push))) * dt);
        }

        Vector3 aside = transform.right * (move.x * glideStrafe)
                        + inward * (glideUpdraftPull * Mathf.Clamp01(inward.magnitude * 1.6f) * (1f - 0.7f * push)) / Mathf.Max(inward.magnitude, 0.01f);
        glideDrift = Vector3.MoveTowards(glideDrift, aside, 10f * dt);
        planarVel = glideVel = glideDir * glideAir + glideDrift;

        float want = air - sink - dive * glideDiveSink + rise;
        float grip = vy < want ? (vy < want - 6f && lift <= 0f ? glideOpenBrake : 20f)
                   : vy > 0f ? -player.gravity                                 // thrown upwards: no higher than you'd go without it
                   : 10f;
        vy = Mathf.MoveTowards(vy, want, grip * dt);
        glideTilt = Mathf.Lerp(glideTilt, Mathf.Clamp((want - air + sink) * -2f, -16f, 16f), 1f - Mathf.Exp(-6f * dt));
        glideMoved = true;
        return Control.NoGravity;
    }

    /// <summary>
    /// Into a wall: it takes the speed that was going into it and turns you along it. Head-on, that leaves you
    /// sinking slowly in front of it with the glider still open, until you turn away.
    /// </summary>
    void GlideHit()
    {
        Vector3 into = glideVel - new Vector3(cc.velocity.x, 0f, cc.velocity.z);
        if (into.sqrMagnitude < 0.1f) return;
        into.Normalize();
        glideDrift -= into * Mathf.Max(0f, Vector3.Dot(glideDrift, into));
        float hit = Vector3.Dot(glideDir, into) * glideAir;
        if (hit <= 0f) return;
        if (hit > 4f)
        {
            Punch(0f, 0.4f);
            hookSfx.PlayOneShot(gliderCloseClip, 0.8f);
        }
        Vector3 left = glideDir * glideAir - into * hit;
        glideAir = left.magnitude;
        if (glideAir > 0.5f && Vector3.Angle(left, glideDir) < 75f)
        {
            glideDir = left / glideAir;
            glideTurn = 0f;
        }
    }

    void BuildGlider()
    {
        gliderOpenClip = Sfx.GliderOpen();
        gliderCloseClip = Sfx.GliderClose();

        // Swings about your shoulders. Out in front far enough that you see its front edge and the drooping tips when looking level.
        glider = new GameObject("Paraglider").transform;
        glider.SetParent(transform, false);
        glider.localPosition = new Vector3(0f, 1.5f, 0f);
        Vector3 canopy = new Vector3(0f, 2.0f, 2.1f);

        var cloth = Prims.Lit(new Color(0.85f, 0.42f, 0.1f));
        var trim = Prims.Lit(new Color(0.15f, 0.15f, 0.17f));
        const int segs = 7;
        const float R = 3.2f, step = 13f;
        for (int i = 0; i < segs; i++)
        {
            float a = (i - (segs - 1) * 0.5f) * step;
            float rad = a * Mathf.Deg2Rad;
            var pos = canopy + new Vector3(Mathf.Sin(rad) * R, Mathf.Cos(rad) * R - R, 0f);
            Prims.Make(PrimitiveType.Cube, glider, pos, new Vector3(0.74f, 0.06f, 1.5f), i % 2 == 0 ? cloth : trim,
                       false, Quaternion.Euler(0f, 0f, -a)).name = "Cell";
        }

        // Lines from the canopy down to the handles: three a side, the outermost from the wingtip
        gliderTips = new Transform[6];
        gliderLines = new LineRenderer[6];
        var lineMat = Prims.Unlit(new Color(0.1f, 0.1f, 0.1f));
        for (int k = 0; k < 6; k++)
        {
            float side = k % 2 == 0 ? -1f : 1f, tipA = (3 - k / 2) * step * Mathf.Deg2Rad;
            gliderTips[k] = new GameObject("Tip").transform;
            gliderTips[k].SetParent(glider, false);
            gliderTips[k].localPosition = canopy + new Vector3(Mathf.Sin(tipA) * R * side, Mathf.Cos(tipA) * R - R, 0f);
            var lr = new GameObject("GliderLine").AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMat;
            lr.positionCount = 2;
            lr.startWidth = 0.015f; // thinner towards the handles, close to your eyes
            lr.endWidth = 0.004f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gliderLines[k] = lr;
        }
        glider.gameObject.SetActive(false);
        foreach (var lr in gliderLines) lr.enabled = false;
    }

    void UpdateGlider()
    {
        bool show = State == Move.Gliding;
        if (glider.gameObject.activeSelf != show) glider.gameObject.SetActive(show);
        foreach (var lr in gliderLines) lr.enabled = show;
        if (!show) return;

        // Pops open; points the way you're flying, not the way you look; banks into turns, tips forward to dive and back to climb
        float open = Mathf.SmoothStep(0.2f, 1f, Mathf.Clamp01((Time.time - glideStart) / 0.3f));
        glider.localScale = Vector3.one * open;
        gliderYaw = Mathf.LerpAngle(gliderYaw, Vector3.SignedAngle(transform.forward, glideDir, Vector3.up), 1f - Mathf.Exp(-20f * Time.deltaTime));
        glider.localRotation = Quaternion.Euler(glideTilt, gliderYaw, -glideBank * 0.35f);
    }

    // ------------------------------------------------------------------ camera

    /// <summary>Down before the wall, up again once through it.</summary>
    float Ducking(float p) => windowDuck * Mathf.SmoothStep(0f, 1f, p / 0.22f) * (1f - Mathf.SmoothStep(0f, 1f, (p - 0.68f) / 0.32f));

    void UpdateCameraFx(float speed, float dt)
    {
        float roll = 0f, eye = 0f, pitch = 0f;
        switch (State)
        {
            case Move.Climbing:
            {
                float p = Mathf.Clamp01((Time.time - moveStart) / moveDur);
                pitch = Mathf.Sin(p * Mathf.PI) * 9f;
                eye = -Mathf.Sin(p * Mathf.PI) * 0.2f - Ducking(p);
                break;
            }
            case Move.Vaulting:
            {
                float p = Mathf.Clamp01((Time.time - moveStart) / moveDur);
                roll = Mathf.Sin(p * Mathf.PI) * 6f;
                eye = windowDuck > 0f ? -Ducking(p) : -Mathf.Sin(p * Mathf.PI) * 0.35f; // legs tucked up to the side
                break;
            }
            case Move.WallClimbing:
            {
                float p = Mathf.Clamp01((Time.time - vrStart) / vrDur);
                pitch = -10f * Mathf.Sin(Mathf.Min(p * 2f, 1f) * Mathf.PI * 0.5f) * Mathf.Clamp01(Vector3.Dot(transform.forward, -vrNormal)); // look up the wall
                eye = Mathf.Sin(p * Mathf.PI * 6f) * 0.04f;                         // footfalls
                break;
            }
            case Move.Ziplining:
                pitch = -6f;
                eye = Mathf.Sin(Time.time * 9f) * 0.015f; // the trolley rattling along
                break;
            case Move.Swinging:
                pitch = -Mathf.Rad2Deg * barAngle * 0.42f - 4f; // look up over the bar as you swing up
                break;
            case Move.DropKicking:
            {
                // Lean back as the legs go out, flat on your back on landing, then up.
                float p = Mathf.Clamp01((Time.time - dkStart) / 0.25f);
                pitch = -14f * Mathf.SmoothStep(0f, 1f, p);
                eye = -0.35f * Mathf.SmoothStep(0f, 1f, p);
                roll = 5f;
                if (dkLandedAt > 0f)
                {
                    float r = Mathf.Clamp01((Time.time - dkLandedAt) / dropKickRecover);
                    pitch = -18f * (1f - r);
                    eye = -0.9f * (1f - Mathf.SmoothStep(0f, 1f, r));
                }
                break;
            }
            case Move.WallRunning:
                // Leaning off the wall, whichever way you're looking
                roll = 13f * Mathf.Clamp(Vector3.Dot(-wallNormal, transform.right) * 1.3f, -1f, 1f) * Mathf.SmoothStep(0f, 1f, (Time.time - wallRunStart) / 0.25f);
                break;
            case Move.PoleClimbing when !hopping:
                roll = Mathf.Sin(pipeS * 6.8f) * 1.3f;                              // hand over hand
                eye = Mathf.Sin(pipeS * 13.6f) * 0.015f;
                pitch = Mathf.Clamp(-pipeV * 1.2f, -4f, 5f);
                break;
            case Move.Hanging:
            case Move.PoleClimbing:
            case Move.BarHanging:
                if (hopping && State == Move.Hanging)
                {
                    float p = Mathf.Clamp01((Time.time - hopStart) / hopDur);
                    eye = -Mathf.Sin(p * Mathf.PI) * 0.12f;
                    roll = Vector3.Dot(hopTo - hopFrom, transform.right) * Mathf.Sin(p * Mathf.PI) * -3f;
                }
                else if (hopping) eye = -Mathf.Sin(MoveProgress * Mathf.PI) * 0.10f;
                break;
            case Move.Grappling:
                if (hookAttached)
                {
                    roll = Mathf.Clamp(-Vector3.Dot(swingVel, transform.right) * 1.2f, -14f, 14f); // bank into the swing
                    pitch = 0f;
                }
                break;
            case Move.Gliding:
            {
                float jerk = Mathf.Sin(Mathf.Clamp01((Time.time - glideStart) / 0.45f) * Mathf.PI) * glideJolt; // the harness catching you
                roll = -glideBank * 0.32f;
                pitch = -7f * jerk;
                eye = -0.18f * jerk;
                trauma = Mathf.Max(trauma, Mathf.InverseLerp(13f, 22f, speed) * 0.28f);                         // buffeting in a dive
                break;
            }
            case Move.Sliding:
            {
                roll = 3f - Mathf.Clamp(slideTurn * 0.08f, -9f, 9f);                     // down on your hip, leaning into the turn
                eye = -0.32f;
                pitch = Mathf.Rad2Deg * Mathf.Atan(-slideGrade) * 0.28f;                 // tip over with the slope
                trauma = Mathf.Max(trauma, Mathf.InverseLerp(6f, 15f, slideSpd) * 0.32f); // rattling along
                break;
            }
            case Move.Rolling:
            {
                float p = Mathf.Clamp01((Time.time - rollStart) / rollTime);
                // Forward somersault: half linear, half eased, so it neither snaps in nor whips round mid-roll.
                float e = Mathf.Lerp(p, Mathf.SmoothStep(0f, 1f, p), 0.5f);
                pitch = 360f * e + rollPitch0 * (1f - Mathf.SmoothStep(0f, 1f, p * 3f));
                eye = -Mathf.Sin(p * Mathf.PI) * 0.55f;
                roll = Mathf.Sin(p * Mathf.PI) * 7f; // over the shoulder
                break;
            }
        }

        if (launching || State == Move.None && Time.time - lungedAt < 0.4f)
        {
            float lp = Mathf.Clamp01((Time.time - (launching ? launchStart : lungedAt)) / 0.4f);
            pitch += Mathf.Sin(lp * Mathf.PI) * 6f; // tuck forward into the leap
            eye -= Mathf.Sin(lp * Mathf.PI) * 0.12f;
        }

        // On a bar your head goes with the swing, a forearm's length behind your hands
        Vector3 lean = Vector3.zero;
        if (State == Move.Swinging)
        {
            float cos = Mathf.Cos(barAngle), sin = Mathf.Sin(barAngle);
            lean = Vector3.up * ((cos - 1f) * 1.2f) - barDir * (sin * 1.2f) - (barDir * cos + Vector3.up * sin) * 0.42f - Vector3.up * 0.06f;
        }
        ViewLean = (ViewLean - lean).sqrMagnitude < 1e-8f ? lean : Vector3.Lerp(ViewLean, lean, 1f - Mathf.Exp(-(State == Move.Swinging ? 12f : 6f) * dt));

        landDip = Mathf.MoveTowards(landDip, 0f, dt * 3f);
        eye -= Mathf.Sin(landDip * Mathf.PI * 0.5f) * 0.35f;

        // FOV: kicks fade out; going faster than a sprint widens the view (launches, ziplines, drop kicks).
        fovKick = Mathf.Lerp(fovKick, 0f, 1f - Mathf.Exp(-3f * dt));
        float fast = State == Move.Ziplining ? zipSpeed : speed;
        speedFov = Mathf.Lerp(speedFov, Mathf.Clamp((fast - 7f) * 0.9f, 0f, 12f), 1f - Mathf.Exp(-4f * dt));

        // Shake: trauma squared, smooth noise, fading out.
        trauma = Mathf.MoveTowards(trauma, 0f, dt * 1.6f);
        float sh = trauma * trauma, st = Time.time * 22f;
        ShakePitch = (Mathf.PerlinNoise(st, 0.3f) - 0.5f) * 2f * 5f * sh;
        ShakeRoll = (Mathf.PerlinNoise(0.7f, st) - 0.5f) * 2f * 4f * sh;

        float k = 1f - Mathf.Exp(-12f * dt);
        CameraRoll = Mathf.Lerp(CameraRoll, roll, k);
        EyeOffset = Mathf.Lerp(EyeOffset, eye, k);
        // Wrap first, so coming out of the somersault at ~360° settles forward instead of unwinding backwards.
        if (State != Move.Rolling) CameraPitch = Mathf.DeltaAngle(0f, CameraPitch);
        CameraPitch = State == Move.Rolling ? pitch : Mathf.Lerp(CameraPitch, pitch, k);
    }

    /// <summary>A jolt: widen the view by <paramref name="fov"/> degrees and add camera shake (0..1).</summary>
    void Punch(float fov, float shake)
    {
        fovKick = Mathf.Max(fovKick, fov);
        trauma = Mathf.Clamp01(Mathf.Max(trauma, shake));
    }

    void ShowPopup(string text)
    {
        popup = text;
        popupUntil = Time.unscaledTime + 0.8f;
    }

    void OnGUI()
    {
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;

        // Grapple indicator round the crosshair: yellow = ledge (zip up), green = swing point
        if (HookTargetValid && player.InputLocked)
        {
            var white = Texture2D.whiteTexture;
            GUI.color = hookTargetIsLedge ? new Color(1f, 0.85f, 0.3f, 0.9f) : new Color(0.4f, 1f, 0.5f, 0.85f);
            const float r = 10f, t = 2f, l = 6f;
            GUI.DrawTexture(new Rect(cx - r - l, cy - t * 0.5f, l, t), white);
            GUI.DrawTexture(new Rect(cx + r, cy - t * 0.5f, l, t), white);
            GUI.DrawTexture(new Rect(cx - t * 0.5f, cy - r - l, t, l), white);
            GUI.DrawTexture(new Rect(cx - t * 0.5f, cy + r, t, l), white);
            GUI.color = Color.white;
        }

        // Where Space takes you from the wall: a pale blue diamond
        if (leapMarked)
        {
            Vector3 sp = player.Cam.WorldToScreenPoint(leapMark);
            if (sp.z > 0f)
            {
                var at = new Vector2(sp.x, Screen.height - sp.y);
                Matrix4x4 old = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, at);
                GUI.color = new Color(0.55f, 0.85f, 1f, 0.9f);
                const float r = 8f, t = 2f;
                GUI.DrawTexture(new Rect(at.x - r, at.y - r, 2f * r, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(at.x - r, at.y + r - t, 2f * r, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(at.x - r, at.y - r, t, 2f * r), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(at.x + r - t, at.y - r, t, 2f * r), Texture2D.whiteTexture);
                GUI.matrix = old;
                GUI.color = Color.white;
            }
        }

        if (pipeAhead && player.InputLocked && !RE4PauseMenu.IsPaused) RE4Hud.Prompt("[" + KeyBindings.Label(GameAction.Jump) + "]  Climb");

        string hint = State == Move.Hanging ? "W/S climb   A/D shimmy   Space jump where you look   Shift+Space wall run up   Crouch let go"
                    : State == Move.PoleClimbing ? "W/S climb   Shift faster / slide down   A/D go round   Space climb off / leap where you look   Crouch let go"
                    : State == Move.BarHanging ? "W/S climb   A/D shimmy   Space leap (look away to jump off)   Crouch let go"
                    : State == Move.Gliding ? "Look to steer, down to dive, up to climb   S brake   A/D drift   Space close" : null;
        if (hint != null && player.InputLocked)
        {
            if (hintStyle == null)
                hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            GUI.color = new Color(1f, 1f, 1f, 0.75f);
            GUI.Label(new Rect(cx - 400f, Screen.height - 110f, 800f, 24f), hint, hintStyle);
            GUI.color = Color.white;
        }

        float remain = popupUntil - Time.unscaledTime;
        if (remain <= 0f) return;
        if (popupStyle == null)
            popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.color = new Color(0.6f, 1f, 0.6f, Mathf.Clamp01(remain * 2f));
        GUI.Label(new Rect(cx - 200f, cy - 40f, 400f, 40f), popup, popupStyle);
        GUI.color = Color.white;
    }

    void OnDisable() => ResetState();

    /// <summary>Drop whatever move is in progress (respawn, teleport): back to plain walking, controller on.</summary>
    public void ResetState()
    {
        if (cc) cc.enabled = true;
        if (reelSrc) reelSrc.Stop();
        carrySpeed = 0f;
        slideEndedAt = slideJumpedAt = rollPressedAt = lungedAt = hookPressedAt = hookGraceUntil = glidePressedAt = -10f;
        lastTickDt = 0f;
        prevGrounded = true;
        State = Move.None;
        WallSliding = false;
        hopping = dropping = false;
        launching = leaping = leapMarked = false;
        leapUntil = offWallAt = -10f;
        hookAttached = hookPaused = false;
        if (rope) rope.enabled = false;
        if (hookHead) hookHead.gameObject.SetActive(false);
        if (glider) glider.gameObject.SetActive(false);
        if (trolley) trolley.gameObject.SetActive(false);
        zip = null;
        bar = null;
        pipe = null;
        pipeAhead = false;
        ViewLean = Vector3.zero;
        if (gliderLines != null) foreach (var lr in gliderLines) if (lr) lr.enabled = false;
    }
}
