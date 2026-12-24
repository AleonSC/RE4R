using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A place on a held weapon for one of your hands: this transform is where the wrist goes, <see cref="pose"/> how the
/// fingers close on it. While the weapon is out, <see cref="RE4ClimbBody"/> keeps the hand there.
/// The fingers are fitted when the weapon is built, by closing them on the shape being held.
/// </summary>
public class RE4Grip : MonoBehaviour
{
    /// <summary>Grips on weapons that are out now, newest last.</summary>
    public static readonly List<RE4Grip> Active = new List<RE4Grip>();

    public bool left;
    /// <summary>If two things want the same hand, the higher one gets it.</summary>
    public int rank;
    public HandPose pose;
    /// <summary>The same with the trigger pulled; null if this hand isn't on one.</summary>
    public HandPose squeezed;
    /// <summary>Where the elbow goes, from the hand, in the weapon's space.</summary>
    public Vector3 elbow;
    /// <summary>Seconds the hand takes to get here from wherever it was.</summary>
    public float reach = 0.16f;
    /// <summary>This hand comes to the weapon by itself; it isn't brought up with it.</summary>
    public bool joins;
    /// <summary>No time for that: the hand is on it now.</summary>
    [NonSerialized] public bool snap;
    /// <summary>0-1: how far the trigger is pulled just now.</summary>
    [NonSerialized] public float pull;
    /// <summary>Where the hand goes instead (reloading): offset in the weapon's space, and how open it is.</summary>
    [NonSerialized] public Vector3 away;
    [NonSerialized] public float open;
    /// <summary>Tells grips apart (1, 2, 3...).</summary>
    [NonSerialized] public int id;
    static int count;

    void OnEnable() => Active.Add(this);
    void OnDisable() { Active.Remove(this); pull = open = 0f; away = Vector3.zero; snap = false; }

    public static RE4Grip Find(bool left)
    {
        RE4Grip best = null;
        for (int i = Active.Count - 1; i >= 0; i--)
            if (Active[i].left == left && (!best || Active[i].rank > best.rank)) best = Active[i];
        return best;
    }

    // ------------------------------------------------------------------ fitting hands to things

    // Fleshy spots of the palm that rest on whatever is held: x, y, z, thickness
    static readonly Vector4[] Palm =
    {
        new Vector4(-0.026f, -0.0130f, 0.033f, 0.0150f), new Vector4(-0.018f, -0.0090f, 0.076f, 0.0118f), new Vector4(0.012f, -0.0095f, 0.072f, 0.0115f),
        new Vector4(0.021f, -0.0095f, 0.037f, 0.0140f),
    };

    /// <summary>
    /// Hand closed round an upright handle at <paramref name="pos"/> (its middle; y runs up the handle, z is where the
    /// weapon points), from the right with the right hand. <paramref name="half"/>: half its width and depth;
    /// <paramref name="turn"/>: how far the wrist is swung out behind it; <paramref name="slant"/>: how far the handle
    /// lies across the palm. <paramref name="trigger"/>: the front of the trigger, in the weapon's space.
    /// </summary>
    public static RE4Grip Handle(Transform weapon, Vector3 pos, Quaternion rot, Vector2 half, bool left, Vector3 elbow, Vector3? trigger = null,
                                 float turn = 24f, float slant = 14f, Vector3? thumb = null, float seat = 0.026f)
    {
        Vector3 box = new Vector3(half.x, 0.075f, half.y), over = new Vector3(0.0125f, 0.016f, 0.11f), overAt = new Vector3(0f, 0.071f, 0.03f);
        float Solid(Vector3 p)
        {
            float d = HandPose.Box(p, box, Mathf.Min(half.x, half.y) * 0.7f);
            return trigger.HasValue ? Mathf.Min(d, HandPose.Box(p - overAt, over, 0.004f)) : d;       // the frame over the trigger
        }
        // The back of the hand faces out to the side, the thumb up; then it's turned to sit behind the handle
        var q = Quaternion.AngleAxis(-turn, Vector3.up) * Quaternion.LookRotation(Vector3.forward, Vector3.right) * Quaternion.Euler(0f, -slant, 0f);
        Vector3 at = new Vector3(half.x + 0.05f, 0.015f, Mathf.Max(half.y - seat, 0.019f - half.y)) - q * new Vector3(0f, 0f, 0.0895f);
        at = Seat(at, q, Vector3.left, Solid);

        var inv = Quaternion.Inverse(q);
        float InHand(Vector3 p) => Solid(at + q * p);
        var pose = HandPose.Relaxed.Copy();
        Vector3 tip = thumb ?? new Vector3(-half.x - 0.0095f, 0.046f, half.y * 0.45f);
        pose.Touch(0, inv * (tip - at), InHand);
        pose.Close(InHand, trigger.HasValue ? 2 : 1);
        HandPose pulled = null;
        if (trigger.HasValue)
        {
            Vector3 on = Quaternion.Inverse(rot) * (trigger.Value - pos) + new Vector3(0.002f, 0f, 0.0105f);   // the pad in front of it
            pose.Touch(1, inv * (on - at), InHand);
            pulled = pose.Copy().Touch(1, inv * (on + new Vector3(-0.001f, -0.0015f, -0.0075f) - at), InHand);
        }
        return Make(weapon, pos, rot, left, at, q, pose, pulled, elbow);
    }

    /// <summary>
    /// The other hand on a pistol that's already held with <see cref="Handle"/>: palm against the open side of the grip,
    /// fingers over the fingers there, thumb pointing forward along the frame.
    /// </summary>
    public static RE4Grip Support(Transform weapon, Vector3 pos, Quaternion rot, Vector2 half, Vector3 elbow)
    {
        // Seen as a right hand on a mirrored gun: the first hand's fingertips are on this side
        Vector3 box = new Vector3(half.x, 0.06f, half.y), fingers = new Vector3(half.x + 0.016f, 0.033f, half.y * 0.5f + 0.012f), at0 = new Vector3(0f, 0.004f, half.y * 0.5f + 0.008f);
        Vector3 over = new Vector3(0.0125f, 0.020f, 0.11f), overAt = new Vector3(0f, 0.071f, 0.03f);
        float Solid(Vector3 p) => Mathf.Min(HandPose.Box(p, box, 0.010f), Mathf.Min(HandPose.Box(p - at0, fingers, 0.012f), HandPose.Box(p - overAt, over, 0.004f)));
        var q = Quaternion.AngleAxis(-34f, Vector3.up) * Quaternion.LookRotation(Vector3.forward, Vector3.right) * Quaternion.Euler(0f, -10f, 0f);
        Vector3 at = Seat(new Vector3(half.x + 0.06f, 0.004f, half.y + 0.006f) - q * new Vector3(0f, 0f, 0.0895f), q, Vector3.left, Solid);
        var inv = Quaternion.Inverse(q);
        float InHand(Vector3 p) => Solid(at + q * p);
        var pose = HandPose.Relaxed.Copy();
        pose.Touch(0, inv * (new Vector3(half.x + 0.011f, 0.061f, half.y + 0.040f) - at), InHand);
        pose.Close(InHand);
        return Make(weapon, pos, rot, true, at, q, pose, null, elbow);
    }

    /// <summary>
    /// Hand under a barrel or fore-end that runs along z at <paramref name="pos"/>: palm below it, fingers up the far side,
    /// thumb up the near one.
    /// </summary>
    public static RE4Grip Under(Transform weapon, Vector3 pos, Vector2 half, bool left, Vector3 elbow, float turn = 42f, float roll = -8f)
    {
        var box = new Vector3(half.x, half.y, 0.2f);
        float Solid(Vector3 p) => HandPose.Box(p, box, Mathf.Min(half.x, half.y) * 0.6f);
        float t = turn * Mathf.Deg2Rad;
        var q = Quaternion.AngleAxis(roll, Vector3.forward) * Quaternion.LookRotation(new Vector3(-Mathf.Cos(t), 0f, Mathf.Sin(t)), Vector3.down);
        Vector3 at = Quaternion.AngleAxis(roll, Vector3.forward) * new Vector3(half.x * 0.55f, -half.y - 0.06f, 0f) - q * new Vector3(0f, 0f, 0.070f);
        at = Seat(at, q, Quaternion.AngleAxis(roll, Vector3.forward) * Vector3.up, Solid);
        var inv = Quaternion.Inverse(q);
        float InHand(Vector3 p) => Solid(at + q * p);
        var pose = HandPose.Relaxed.Copy();
        pose.Touch(0, inv * (new Vector3(half.x + 0.0095f, half.y * 0.5f, 0.045f) - at), InHand);
        pose.Close(InHand);
        return Make(weapon, pos, Quaternion.identity, left, at, q, pose, null, elbow);
    }

    /// <summary>
    /// An open hand pressed against something at <paramref name="at"/> (weapon space): the palm faces along
    /// <paramref name="press"/>, the fingers point along <paramref name="fingers"/>.
    /// </summary>
    public static RE4Grip Pressed(Transform weapon, Vector3 at, Vector3 press, Vector3 fingers, bool left, Vector3 elbow)
    {
        var q = Quaternion.LookRotation(Vector3.ProjectOnPlane(fingers, press), -press);
        // the middle of the palm, not the wrist, goes on the spot
        Vector3 wrist = at - q * new Vector3(0f, -0.0125f, 0.066f);
        var pose = HandPose.Flat.Copy();
        pose.Mix(pose, HandPose.Relaxed, 0.35f);
        var g = Make(weapon, Vector3.zero, Quaternion.identity, false, wrist, q, pose, null, elbow);
        g.left = left; g.joins = true;                                            // (placed as it is: nothing to mirror)
        g.name = left ? "LeftPalm" : "RightPalm";
        return g;
    }

    /// <summary>Moves a hand in towards the thing until its palm rests on it.</summary>
    static Vector3 Seat(Vector3 at, Quaternion q, Vector3 towards, Func<Vector3, float> solid)
    {
        for (int i = 0; i < 40; i++)
        {
            float gap = 9f;
            foreach (var s in Palm) gap = Mathf.Min(gap, solid(at + q * (Vector3)s) - s.w);
            gap += 0.0025f;                                                      // flesh gives a little
            at += towards * Mathf.Clamp(gap, -0.02f, 0.02f);
            if (Mathf.Abs(gap) < 0.0002f) break;
        }
        return at;
    }

    /// <summary><paramref name="at"/> and <paramref name="q"/> are for the right hand; the left one mirrors them across the weapon.</summary>
    static RE4Grip Make(Transform weapon, Vector3 pos, Quaternion rot, bool left, Vector3 at, Quaternion q, HandPose pose, HandPose pulled, Vector3 elbow)
    {
        var go = new GameObject(left ? "LeftGrip" : "RightGrip");
        go.SetActive(false);
        go.transform.SetParent(weapon, false);
        go.transform.localPosition = pos + rot * (left ? RE4BodyMesh.Mirror(at) : at);
        go.transform.localRotation = rot * (left ? RE4BodyMesh.Mirror(q) : q);
        var g = go.AddComponent<RE4Grip>();
        g.id = ++count;
        g.left = left; g.pose = pose; g.squeezed = pulled; g.elbow = elbow;
        go.SetActive(true);
        return g;
    }
}
