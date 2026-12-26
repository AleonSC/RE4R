using System;
using UnityEngine;

/// <summary>
/// How a hand is held: for each digit (thumb first) a sideways spread, a roll across the palm (mostly the thumb's) and
/// the bend of its three joints, in degrees. Poses are for the right hand; the left one mirrors them.
/// </summary>
public class HandPose
{
    public readonly float[] v = new float[25];

    public ref float this[int digit, int k] => ref v[digit * 5 + k];

    /// <summary>All four fingers bent the same, fanned out by <paramref name="fan"/>, and the thumb.</summary>
    public static HandPose Of(float a, float b, float c, float fan, float thumbSpread, float thumbRoll, float t0, float t1, float t2)
    {
        var p = new HandPose();
        for (int i = 1; i < 5; i++)
        {
            p[i, 0] = fan * (i - 2.2f);
            float k = 1f + (i - 2f) * 0.10f;                    // the little finger always curls a bit more
            p[i, 2] = a * k; p[i, 3] = b * k; p[i, 4] = c * k;
        }
        p[0, 0] = thumbSpread; p[0, 1] = thumbRoll; p[0, 2] = t0; p[0, 3] = t1; p[0, 4] = t2;
        return p;
    }

    public static readonly HandPose Relaxed = Of(20f, 30f, 16f, 1.5f, 2f, 14f, 4f, 10f, 14f);
    public static readonly HandPose Open = Of(-4f, 12f, 7f, 5f, -12f, 4f, -6f, 0f, 2f);
    public static readonly HandPose Flat = Of(-3f, 5f, 3f, 4.5f, -14f, -4f, -4f, 2f, 4f);
    public static readonly HandPose Fist = Of(72f, 92f, 52f, 0f, 8f, 42f, 12f, 34f, 42f);

    public void Set(HandPose o) => Array.Copy(o.v, v, v.Length);
    public HandPose Copy() { var p = new HandPose(); p.Set(this); return p; }
    public void Mix(HandPose a, HandPose b, float t) { for (int i = 0; i < v.Length; i++) v[i] = a.v[i] + (b.v[i] - a.v[i]) * t; }

    /// <summary>One digit's bones in the right hand's space: where each joint and the tip are, and how each bone is turned.</summary>
    public static void Bones(int digit, float[] v, int at, Vector3[] pos, Quaternion[] rot)
    {
        var d = RE4BodyMesh.Digits[digit];
        rot[0] = Root(d, v, at);
        rot[1] = rot[0] * Quaternion.Inverse(d.R[0]) * d.R[1] * Quaternion.Euler(v[at + 3], 0f, 0f);
        rot[2] = rot[1] * Quaternion.Inverse(d.R[1]) * d.R[2] * Quaternion.Euler(v[at + 4], 0f, 0f);
        pos[0] = d.P[0];
        for (int k = 0; k < 3; k++) pos[k + 1] = pos[k] + rot[k] * new Vector3(0f, 0f, d.L[k]);
    }
    public static Quaternion Root(RE4BodyMesh.Digit d, float[] v, int at) =>
        Quaternion.AngleAxis(v[at + 1], Vector3.forward) * Quaternion.AngleAxis(v[at], Vector3.up) * d.R[0] * Quaternion.Euler(v[at + 2], 0f, 0f);

    // ------------------------------------------------------------------ closing the hand on things
    // "solid" is a signed distance to the thing being held, in the right hand's space.

    static readonly Vector3[] pos = new Vector3[4];
    static readonly Quaternion[] rot = new Quaternion[3];
    static readonly float[] most = { 88f, 105f, 68f };

    /// <summary>Closes the fingers from <paramref name="first"/> on, joint by joint from the knuckles out, until each bone touches.</summary>
    public HandPose Close(Func<Vector3, float> solid, int first = 1, float start = -6f, float grip = 0.0012f)
    {
        for (int i = first; i < 5; i++)
        {
            this[i, 2] = start; this[i, 3] = 4f; this[i, 4] = 3f;
            for (int k = 0; k < 3; k++)
                for (float a = this[i, 2 + k]; a <= most[k]; a += 2f)
                {
                    this[i, 2 + k] = a;
                    if (Depth(i, k, solid) > grip) break;
                }
        }
        return this;
    }

    /// <summary>How far a digit sinks into something, from bone k out.</summary>
    float Depth(int i, int k, Func<Vector3, float> solid)
    {
        var d = RE4BodyMesh.Digits[i];
        Bones(i, v, i * 5, pos, rot);
        float deep = -1f;
        for (int b = k; b < 3; b++)
            for (float t = 0.4f; t < 1.05f; t += 0.3f)
                deep = Mathf.Max(deep, Mathf.Lerp(d.r[b], d.r[b + 1], t) + (b == d.free ? 0.0010f : 0f) - solid(Vector3.Lerp(pos[b], pos[b + 1], t)));
        return deep;
    }

    /// <summary>Bends one digit so that its tip gets to a spot without going through what's held.</summary>
    public HandPose Touch(int i, Vector3 spot, Func<Vector3, float> solid)
    {
        bool thumb = i == 0;
        float[] lo = thumb ? new[] { -35f, -15f, -25f, -8f, -5f } : new[] { -16f, 0f, -10f, 0f, 0f };
        float[] hi = thumb ? new[] { 30f, 75f, 30f, 55f, 65f } : new[] { 16f, 0f, 80f, 95f, 60f };
        float best = Cost();
        for (float step = 16f; step > 0.4f; step *= 0.6f)
            for (int round = 0; round < 6; round++)
            {
                bool better = false;
                for (int k = 0; k < 5; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float was = this[i, k];
                        this[i, k] = Mathf.Clamp(was + s * step, lo[k], hi[k]);
                        float c = Cost();
                        if (c < best - 1e-9f) { best = c; better = true; } else this[i, k] = was;
                    }
                if (!better) break;
            }
        return this;

        float Cost()
        {
            float deep = Mathf.Max(0f, Depth(i, thumb ? 1 : 0, solid) - 0.0008f);
            float bend = 0f;
            for (int k = 0; k < 5; k++) bend += this[i, k] * this[i, k];
            float uneven = this[i, 4] - this[i, 3] * 0.65f;               // the last two joints bend together
            return (pos[3] - spot).sqrMagnitude + deep * deep * 6f + bend * 2e-9f + uneven * uneven * 8e-9f;
        }
    }

    public static float Box(Vector3 p, Vector3 half, float round)
    {
        float x = Mathf.Abs(p.x) - half.x + round, y = Mathf.Abs(p.y) - half.y + round, z = Mathf.Abs(p.z) - half.z + round;
        float ox = Mathf.Max(x, 0f), oy = Mathf.Max(y, 0f), oz = Mathf.Max(z, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy + oz * oz) + Mathf.Min(Mathf.Max(x, Mathf.Max(y, z)), 0f) - round;
    }
}

/// <summary>One of your arms: hand, fingers and sleeve, placed by where the hand is.</summary>
public class RE4ArmRig
{
    public readonly bool left;
    public readonly Transform root, hand;
    readonly Transform upper, fore, twist;
    readonly Transform[] digits = new Transform[15];

    public RE4ArmRig(Transform parent, bool left)
    {
        this.left = left;
        root = RigParts.Root(parent, left ? "LeftArm" : "RightArm");
        upper = RigParts.Bone(root, "Upper"); fore = RigParts.Bone(root, "Fore"); twist = RigParts.Bone(root, "Twist"); hand = RigParts.Bone(root, "Hand");
        var bones = new Transform[RE4BodyMesh.ArmBones];
        bones[RE4BodyMesh.BUpper] = upper; bones[RE4BodyMesh.BFore] = fore; bones[RE4BodyMesh.BTwist] = twist; bones[RE4BodyMesh.BHand] = hand;
        for (int i = 0; i < 15; i++)
        {
            var d = RE4BodyMesh.Digits[i / 3];
            var b = RigParts.Bone(i % 3 == 0 ? hand : digits[i - 1], "Digit");
            Vector3 p = i % 3 == 0 ? d.P[0] : new Vector3(0f, 0f, d.L[i % 3 - 1]);
            b.localPosition = left ? RE4BodyMesh.Mirror(p) : p;
            bones[RE4BodyMesh.BDigits + i] = digits[i] = b;
        }
        var (mesh, look) = RE4BodyMesh.Arm(left);
        RigParts.Skin(root, mesh, look, bones);
        Pose(HandPose.Relaxed);
    }

    public bool Shown { get => root.gameObject.activeSelf; set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); } }

    public void Pose(HandPose p)
    {
        for (int i = 0; i < 5; i++)
        {
            var d = RE4BodyMesh.Digits[i];
            Turn(i * 3, HandPose.Root(d, p.v, i * 5));
            Turn(i * 3 + 1, Quaternion.Inverse(d.R[0]) * d.R[1] * Quaternion.Euler(p[i, 3], 0f, 0f));
            Turn(i * 3 + 2, Quaternion.Inverse(d.R[1]) * d.R[2] * Quaternion.Euler(p[i, 4], 0f, 0f));
        }
    }
    void Turn(int i, Quaternion q) => digits[i].localRotation = left ? RE4BodyMesh.Mirror(q) : q;

    /// <summary>
    /// Puts the hand at a spot and the arm behind it, everything <paramref name="scale"/> times life size. The elbow
    /// goes out towards <paramref name="pole"/>. If the shoulder is out of reach it comes along (it's never in view).
    /// <paramref name="holding"/> (0-1): the hand is closed on something, so the wrist stays nearly straight and the elbow
    /// goes wherever that takes it.
    /// </summary>
    public void Place(Vector3 shoulder, Vector3 wrist, Quaternion turn, Vector3 pole, float scale, float holding = 0f)
    {
        float l1 = RE4BodyMesh.UpperArm * scale, l2 = RE4BodyMesh.Forearm * scale;
        Vector3 d = wrist - shoulder;
        float reach = (l1 + l2) * 0.985f;
        if (d.magnitude > reach) shoulder = wrist - d.normalized * reach;
        Vector3 elbow = RigParts.Bend(shoulder, wrist, l1, l2, pole);
        if (holding > 0f)
        {
            Vector3 along = (wrist - elbow) / l2;
            elbow = wrist - Vector3.Slerp(along, Unbent(along, turn), holding) * l2;
            shoulder = elbow + (shoulder - elbow).normalized * l1;
        }

        root.position = wrist;
        root.localScale = Vector3.one * scale;
        hand.position = wrist;
        hand.rotation = turn;

        // The thumb is on the inside of the elbow when the forearm isn't twisted
        Vector3 out1 = Out(elbow - shoulder), out2 = Out(wrist - elbow);
        Vector3 Out(Vector3 along) { var o = Vector3.ProjectOnPlane(elbow - (shoulder + wrist) * 0.5f, along); if (o.sqrMagnitude < 1e-6f) o = Vector3.ProjectOnPlane(pole, along); return left ? -o : o; }
        upper.position = shoulder;
        upper.rotation = Quaternion.LookRotation(elbow - shoulder, Vector3.Cross(elbow - shoulder, out1));
        Quaternion straight = Quaternion.LookRotation(wrist - elbow, Vector3.Cross(wrist - elbow, out2));
        Quaternion rel = Quaternion.Inverse(straight) * turn;
        float roll = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(rel.z, rel.w) * Mathf.Rad2Deg);
        // The forearm takes most of the twist, but no more than a sleeve can without wringing: the rest goes up the arm.
        // Towards half a turn, where left and right meet, the whole arm turns with the hand, so nothing jumps there.
        float far = 180f - Mathf.Abs(roll), most = Mathf.Min(65f, far * 0.75f);
        float rest = roll - Mathf.Clamp(roll * 0.7f, -most, most);
        most = Mathf.Min(45f, far * 0.5f);
        upper.rotation *= Quaternion.Euler(0f, 0f, rest - Mathf.Clamp(rest, -most, most));
        fore.position = twist.position = elbow;
        fore.rotation = straight * Quaternion.Euler(0f, 0f, rest);
        twist.rotation = straight * Quaternion.Euler(0f, 0f, roll);
    }

    // How far a wrist bends with something in the hand, in degrees: towards the little finger, the thumb, the palm, and back
    const float ToLittle = 28f, ToThumb = 14f, ToPalm = 32f, Back = 42f;

    /// <summary>The way the forearm runs (elbow to wrist) with the wrist bent no further than it goes.</summary>
    Vector3 Unbent(Vector3 along, Quaternion turn)
    {
        Vector3 a = Quaternion.Inverse(turn) * along;                 // in the hand: z to the fingers, y out of its back
        float x = left ? -a.x : a.x, off = Mathf.Sqrt(x * x + a.y * a.y);
        if (off < 1e-4f) return along;
        float side = x / off / (x < 0f ? ToLittle : ToThumb), up = a.y / off / (a.y > 0f ? ToPalm : Back);
        float most = 1f / Mathf.Sqrt(side * side + up * up), bend = Mathf.Atan2(off, a.z) * Mathf.Rad2Deg;
        bend = most * (float)Math.Tanh(bend / most) * Mathf.Deg2Rad;  // eases up to the limit, so the elbow never jerks
        float s = Mathf.Sin(bend) / off;
        return turn * new Vector3(a.x * s, a.y * s, Mathf.Cos(bend));
    }
}

/// <summary>One of your legs: jeans and boot, placed by hip and ankle.</summary>
public class RE4LegRig
{
    public readonly Transform root;
    readonly Transform thigh, shin, foot;

    public RE4LegRig(Transform parent, bool left)
    {
        root = RigParts.Root(parent, left ? "LeftLeg" : "RightLeg");
        thigh = RigParts.Bone(root, "Thigh"); shin = RigParts.Bone(root, "Shin"); foot = RigParts.Bone(root, "Foot");
        var (mesh, look) = RE4BodyMesh.Leg(left);
        RigParts.Skin(root, mesh, look, new[] { thigh, shin, foot });
    }

    public bool Shown { get => root.gameObject.activeSelf; set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); } }

    /// <summary>Hip and ankle, how the foot is turned (z to the toes, y up the shin) and which way the knee points.</summary>
    public void Place(Vector3 hip, Vector3 ankle, Quaternion turn, Vector3 knee)
    {
        const float l1 = RE4BodyMesh.Thigh, l2 = RE4BodyMesh.Shin;
        Vector3 d = ankle - hip;
        if (d.magnitude > (l1 + l2) * 0.995f) ankle = hip + d.normalized * ((l1 + l2) * 0.995f);
        Vector3 k = RigParts.Bend(hip, ankle, l1, l2, knee);
        Vector3 front = Vector3.ProjectOnPlane(knee, ankle - hip);
        root.position = hip;
        thigh.position = hip;
        thigh.rotation = Quaternion.LookRotation(k - hip, front);
        shin.position = k;
        shin.rotation = Quaternion.LookRotation(ankle - k, front);
        foot.position = ankle;
        foot.rotation = turn;
    }
}

static class RigParts
{
    public static Transform Root(Transform parent, string name)
    {
        var t = new GameObject(name) { layer = 2 }.transform;
        t.SetParent(parent, false);
        return t;
    }
    public static Transform Bone(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }
    public static SkinnedMeshRenderer Skin(Transform root, Mesh mesh, Material[] mats, Transform[] bones)
    {
        var go = new GameObject("Skin") { layer = 2 };
        go.transform.SetParent(root, false);
        var r = go.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = mesh;
        r.sharedMaterials = mats;
        r.bones = bones;
        r.rootBone = root;
        r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.2f);
        r.quality = SkinQuality.Bone4;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    /// <summary>The middle joint of a two-bone limb from a to b, bent out towards <paramref name="pole"/>.</summary>
    public static Vector3 Bend(Vector3 a, Vector3 b, float l1, float l2, Vector3 pole)
    {
        Vector3 d = b - a;
        float dist = d.magnitude;
        Vector3 dir = dist > 1e-4f ? d / dist : Vector3.down;
        dist = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-4f);
        float cos = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
        Vector3 side = Vector3.ProjectOnPlane(pole, dir);
        if (side.sqrMagnitude < 1e-6f) side = Vector3.ProjectOnPlane(Vector3.forward, dir);
        return a + dir * (l1 * cos) + side.normalized * (l1 * Mathf.Sqrt(1f - cos * cos));
    }
}
