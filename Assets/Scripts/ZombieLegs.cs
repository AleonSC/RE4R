using UnityEngine;

/// <summary>
/// Makes the feet stick to the ground. Each foot is planted at a spot in the world and stays there until it is that
/// foot's turn to step; the legs are then bent (two-bone IK) to reach from the hips to wherever the feet are.
/// Steps are timed by the distance walked, land on whatever is there (kerbs, stairs), and also happen on their own when
/// the body turns on the spot or is shoved off balance.
/// </summary>
public class ZombieLegs
{
    /// <summary>How this zombie walks. R / L: right and left leg.</summary>
    public struct Stride
    {
        /// <summary>Metres per full cycle (two steps), and the share of it each foot spends on the ground.</summary>
        public float length, dutyR, dutyL;
        /// <summary>How high the feet come up, how far the toes point out (degrees) and hang down while lifted.</summary>
        public float liftR, liftL, toeR, toeL, hangR, hangL;
        /// <summary>When the left foot lands, as a share of the cycle after the right (0.5 = even).</summary>
        public float left;
    }

    class Foot
    {
        public Transform hip, knee, ankle;
        public float side;
        public Vector3 pos, from, to, normal = Vector3.up;
        public float yaw, fromYaw, u = 1f, dur = 0.3f, lift, hang, pitch;
        public bool probed;
        public bool Down => u >= 1f;
    }

    const float Thigh = 0.44f, Shin = 0.43f, Sole = 0.073f, Ball = 0.142f, Heel = -0.065f, Reach = (Thigh + Shin) * 0.992f;

    readonly Transform root, visual, hips;
    readonly Foot[] feet = new Foot[2];
    /// <summary>Place in the walk cycle, 0 to 1: the right foot lands at 0.</summary>
    public float Phase { get; private set; }
    /// <summary>Set for the frame a foot comes down: 0 none, 1 right, 2 left.</summary>
    public int Landed { get; private set; }
    /// <summary>Where the feet rest: half the distance between them, and how far ahead of the body each stands.</summary>
    public float width = 0.1f, aheadR, aheadL, kneesIn;
    /// <summary>Seconds a recovery step takes (shorter = more urgent).</summary>
    public float stepTime = 0.3f;
    bool moving;
    float drop, scale = 1f;
    Vector3 lastRoot;
    static readonly RaycastHit[] Buf = new RaycastHit[16];

    public ZombieLegs(Transform root, Transform visual, ZombieRig rig)
    {
        this.root = root; this.visual = visual; hips = rig.hips;
        feet[0] = new Foot { hip = rig.hipA, knee = rig.kneeA, ankle = rig.ankleA, side = 1f };
        feet[1] = new Foot { hip = rig.hipB, knee = rig.kneeB, ankle = rig.ankleB, side = -1f };
    }

    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static Vector3 Dir(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
    static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    Vector3 Home(Foot f, Vector3 at, float yaw)
    {
        Vector3 fwd = Dir(yaw), right = new Vector3(fwd.z, 0f, -fwd.x);
        return at + (right * (f.side * width) + fwd * (f.side > 0f ? aheadR : aheadL)) * scale;
    }

    /// <summary>Feet together under the body (spawned, teleported).</summary>
    public void Reset()
    {
        scale = visual.lossyScale.y;
        lastRoot = root.position;
        float yaw = root.eulerAngles.y;
        foreach (var f in feet) { f.pos = f.to = Home(f, root.position, yaw); f.pos.y = root.position.y; f.yaw = yaw; f.u = 1f; f.pitch = 0f; f.normal = Vector3.up; }
        moving = false; drop = 0f;
    }

    /// <summary>Plants the feet where the current pose has them (getting up off the ground).</summary>
    public void PlantHere()
    {
        Reset();
        foreach (var f in feet)
        {
            Vector3 a = f.ankle.position;
            if (Flat(a - root.position) < 0.8f) f.pos = new Vector3(a.x, root.position.y, a.z);
        }
    }

    /// <summary>Highest thing to stand on under p, near the height the body is at.</summary>
    static float Ground(Vector3 p, float around, out Vector3 normal)
    {
        normal = Vector3.up;
        float best = float.NegativeInfinity;
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, around + 0.55f, p.z), Vector3.down, Buf, 1.1f, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (Buf[i].point.y > best && !Buf[i].collider.TryGetComponent<TargetHitbox>(out _)) { best = Buf[i].point.y; normal = Buf[i].normal; }
        if (normal.y < 0.7f) normal = Vector3.up;
        return float.IsNegativeInfinity(best) ? around : best;
    }

    void Begin(Foot f, float dur, float lift, float hang)
    {
        f.u = 0f; f.dur = Mathf.Max(0.1f, dur); f.lift = lift; f.hang = hang; f.probed = false;
        f.from = f.pos; f.fromYaw = f.yaw;
    }

    /// <summary>Moves the feet on by dt. walk: stepping along; otherwise standing, shuffling only as needed.</summary>
    /// <param name="cheap">Far away: don't feel for the ground under each step.</param>
    public void Tick(float dt, Vector3 vel, float yawRate, bool walk, in Stride s, bool cheap)
    {
        Landed = 0;
        Vector3 at = root.position;
        if ((at - lastRoot).sqrMagnitude > 4f) Reset();
        lastRoot = at;
        float yaw = root.eulerAngles.y, speed = Flat(vel);
        float cycle = Mathf.Clamp(s.length / Mathf.Max(speed, 0.05f), 0.36f, 2.8f);

        if (walk && !moving)
        {   // set off with whichever foot is further behind
            Vector3 fwd = speed > 0.05f ? vel / speed : Dir(yaw);
            bool right = Vector3.Dot(feet[0].pos - at, fwd) < Vector3.Dot(feet[1].pos - at, fwd);
            Phase = Mathf.Repeat(right ? s.dutyR - 0.02f : s.left + s.dutyL - 0.02f, 1f);
        }
        moving = walk;
        if (walk) Phase = Mathf.Repeat(Phase + dt / cycle, 1f);

        for (int i = 0; i < 2; i++)
        {
            Foot f = feet[i], other = feet[1 - i];
            float duty = i == 0 ? s.dutyR : s.dutyL, lift = i == 0 ? s.liftR : s.liftL, hang = i == 0 ? s.hangR : s.hangL, toe = (i == 0 ? s.toeR : -s.toeL);
            float left = (1f - f.u) * f.dur;                                    // seconds until this foot lands
            Vector3 home = Home(f, at + vel * (f.Down ? 0f : left), yaw + yawRate * (f.Down ? 0f : left));
            float off = Flat(f.pos - home), twist = Mathf.Abs(Mathf.DeltaAngle(f.yaw, yaw + toe));

            if (f.Down)
            {
                if (walk)
                {
                    float p = Mathf.Repeat(Phase - (i == 0 ? 0f : s.left), 1f);
                    if (p >= duty && p < duty + (1f - duty) * 0.6f) Begin(f, (1f - p) * cycle, lift, hang);
                    else if (off > (duty * s.length * 0.5f + 0.3f) * scale && other.Down) Begin(f, 0.2f, lift, hang); // left behind
                }
                else if ((off > 0.12f * scale || twist > 32f) && (other.Down && off >= Flat(other.pos - Home(other, at, yaw)) - 0.02f || off > 0.5f * scale))
                    Begin(f, off > 0.35f ? stepTime * 0.75f : stepTime, Mathf.Max(0.035f, lift * 0.7f), hang * 0.5f);
            }
            if (f.Down) continue;

            // land ahead of where the body will be, so the foot is under it halfway through its time on the ground
            left = (1f - f.u) * f.dur;
            float landYaw = yaw + Mathf.Clamp(yawRate * left, -40f, 40f) + toe;
            Vector3 lead = walk ? vel * (left + duty * cycle * 0.5f) : vel * Mathf.Min(left + 0.08f, 0.25f), to = Home(f, at, landYaw - toe) + lead;
            float y = f.probed ? f.to.y : at.y;
            f.to = new Vector3(to.x, y, to.z);
            f.u += dt / f.dur;
            if (!f.probed && f.u > 0.35f)
            {
                f.probed = true;
                f.to.y = cheap ? at.y : Ground(f.to, at.y, out f.normal);
            }
            if (f.u >= 1f)
            {
                f.u = 1f; f.pos = f.to; f.yaw = landYaw; f.pitch = 0f; Landed = i + 1;
                continue;
            }
            float e = Mathf.Lerp(f.u, Ease(f.u), 0.8f), up = Mathf.Sin(Mathf.PI * Mathf.Pow(f.u, 0.8f));
            f.pos = Vector3.Lerp(f.from, f.to, e);
            f.pos.y = Mathf.Lerp(f.from.y, f.to.y, Ease(f.to.y > f.from.y ? f.u * 1.9f : f.u * 1.9f - 0.9f)) + f.lift * scale * up;
            f.yaw = f.fromYaw + Mathf.DeltaAngle(f.fromYaw, landYaw) * e;
            // peels off heel first, toes hanging, then the toes come up to land on the heel
            f.pitch = Mathf.Lerp(f.hang * Mathf.Sin(Mathf.PI * Mathf.Min(1f, f.u * 1.35f)), -13f, Ease((f.u - 0.6f) / 0.35f) * Mathf.Clamp01(f.lift / 0.05f)) * (1f - Ease((f.u - 0.94f) / 0.06f));
        }
    }

    /// <summary>Ankle position (in the visual's space) for a foot standing at p, rolled over the ball (pitch up) or the heel.</summary>
    static Vector3 Ankle(Vector3 p, Quaternion flat, float pitch, out Quaternion rot)
    {
        rot = flat * Quaternion.Euler(pitch, 0f, 0f);
        var pivot = new Vector3(0f, 0f, pitch > 0f ? Ball : Heel);
        return p + flat * pivot - rot * new Vector3(0f, -Sole, pivot.z);
    }

    /// <summary>Bends the legs to reach the feet, over the pose already on the bones. w: 0 leaves that pose alone.</summary>
    public void Solve(float w, float dt)
    {
        if (w <= 0f) { drop = 0f; return; }
        float rootYaw = root.eulerAngles.y;
        Quaternion hipsRot = hips.localRotation;
        var target = new Vector3Pair(); var flat = new QuatPair(); float need = 0f;
        for (int i = 0; i < 2; i++)
        {
            var f = feet[i];
            Vector3 p = visual.InverseTransformPoint(f.pos);
            Quaternion q = Quaternion.Euler(0f, f.yaw - rootYaw, 0f);
            if (f.Down && f.normal.y < 0.999f) q = Quaternion.FromToRotation(Vector3.up, Quaternion.Euler(0f, -rootYaw, 0f) * f.normal) * q;
            target[i] = p; flat[i] = q;
            if (!f.Down) continue;
            // sink the hips if a planted foot is out of reach even up on its toes
            Vector3 joint = hips.localPosition + hipsRot * f.hip.localPosition, a = Ankle(p, q, 32f, out _);
            float h = Flat(joint - a), v = Mathf.Sqrt(Mathf.Max(0.04f, Reach * Reach - h * h));
            need = Mathf.Max(need, joint.y - (a.y + v));
        }
        drop = Mathf.Lerp(drop, Mathf.Clamp(need, 0f, 0.4f), 1f - Mathf.Exp(-16f * dt));
        hips.localPosition += Vector3.down * (drop * w);

        for (int i = 0; i < 2; i++)
        {
            var f = feet[i];
            Vector3 joint = hips.localPosition + hipsRot * f.hip.localPosition;
            float pitch = f.pitch;
            Vector3 a = Ankle(target[i], flat[i], pitch, out var footRot);
            if ((a - joint).sqrMagnitude > Reach * Reach && pitch < 55f)
            {   // come up onto the toes just as far as it takes
                float lo = Mathf.Max(0f, pitch), hi = 58f;
                for (int k = 0; k < 6; k++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if ((Ankle(target[i], flat[i], mid, out _) - joint).sqrMagnitude > Reach * Reach) lo = mid; else hi = mid;
                }
                a = Ankle(target[i], flat[i], hi, out footRot);
            }
            Vector3 d = a - joint;
            float len = Mathf.Clamp(d.magnitude, 0.2f, Reach);
            d = d.normalized;
            Vector3 fwd = flat[i] * Vector3.forward + new Vector3(-f.side * kneesIn, 0f, 0f);
            fwd = (fwd - d * Vector3.Dot(fwd, d)).normalized;
            float cosA = Mathf.Clamp((Thigh * Thigh + len * len - Shin * Shin) / (2f * Thigh * len), -1f, 1f), sinA = Mathf.Sqrt(1f - cosA * cosA);
            float bend = 180f - Mathf.Acos(Mathf.Clamp((Thigh * Thigh + Shin * Shin - len * len) / (2f * Thigh * Shin), -1f, 1f)) * Mathf.Rad2Deg;
            Quaternion thigh = Quaternion.LookRotation(fwd * cosA - d * sinA, -(d * cosA + fwd * sinA)), shin = Quaternion.Euler(bend, 0f, 0f);
            Quaternion hipQ = Quaternion.Inverse(hipsRot) * thigh, ankleQ = Quaternion.Inverse(thigh * shin) * footRot;
            if (w < 1f)
            {
                hipQ = Quaternion.Slerp(f.hip.localRotation, hipQ, w);
                shin = Quaternion.Slerp(f.knee.localRotation, shin, w);
                ankleQ = Quaternion.Slerp(f.ankle.localRotation, ankleQ, w);
            }
            f.hip.localRotation = hipQ; f.knee.localRotation = shin; f.ankle.localRotation = ankleQ;
        }
    }

    // two of something without allocating an array every frame
    struct Vector3Pair { Vector3 a, b; public Vector3 this[int i] { get => i == 0 ? a : b; set { if (i == 0) a = value; else b = value; } } }
    struct QuatPair { Quaternion a, b; public Quaternion this[int i] { get => i == 0 ? a : b; set { if (i == 0) a = value; else b = value; } } }
}
