using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Something thin to climb: a scaffold standard, a ledger, a brace, a handrail, a lattice member, a ladder. Just a line
/// with a thickness, no collider: it never gets in the way of walking, bullets or zombies. Upright ones are climbed like a
/// pole, level ones you hang from (see <see cref="RE4Parkour"/>). Whoever draws the pipe adds it here.
/// </summary>
public sealed class RE4Pipe
{
    public static readonly List<RE4Pipe> All = new List<RE4Pipe>();

    /// <summary>The two ends, A the lower one.</summary>
    public readonly Vector3 A, B;
    public readonly Vector3 Dir;
    public readonly float R, Length;
    /// <summary>Ladders: the side they're climbed from, and half their width. Zero for a plain pipe.</summary>
    public readonly Vector3 Out;
    public readonly float Half;
    /// <summary>Lamp posts: the cap on top, big enough to stand on.</summary>
    public Vector3? Cap;

    /// <summary>Climbed like a pole (steeper than 45°) rather than hung from.</summary>
    public bool Upright => Dir.y > 0.7f;
    /// <summary>Straight enough to go round.</summary>
    public bool Round => Dir.y > 0.95f && Half <= 0f;
    /// <summary>Level, and square to the pipe.</summary>
    public Vector3 Across => Vector3.Cross(Vector3.up, Dir).normalized;

    readonly Vector3 mid;

    RE4Pipe(Vector3 a, Vector3 b, float r, Vector3 outward, float half)
    {
        bool turn = b.y < a.y;
        A = turn ? b : a;
        B = turn ? a : b;
        Length = Vector3.Distance(a, b);
        Dir = (B - A) / Length;
        mid = (a + b) * 0.5f;
        R = r;
        Out = outward;
        Half = half;
    }

    public static void Clear() => All.Clear();

    /// <summary>A pipe from a to b (world space), <paramref name="r"/> in radius. Ones too short to hold on to are left out.</summary>
    public static RE4Pipe Add(Vector3 a, Vector3 b, float r)
    {
        if ((b - a).sqrMagnitude < 0.9f * 0.9f) return null;
        var p = new RE4Pipe(a, b, r, Vector3.zero, 0f);
        All.Add(p);
        return p;
    }

    /// <summary>A ladder up the line from a to b, <paramref name="width"/> across, climbed from the <paramref name="outward"/> side.</summary>
    public static RE4Pipe AddLadder(Vector3 a, Vector3 b, float width, Vector3 outward)
    {
        var p = new RE4Pipe(a, b, 0.02f, outward.normalized, width * 0.5f);
        All.Add(p);
        return p;
    }

    /// <summary>Everything added since there were <paramref name="from"/> of them is turned and set down elsewhere (see RE4CityBlock.Turned).</summary>
    public static void Move(int from, System.Func<Vector3, Vector3> to, Quaternion turn)
    {
        for (int i = from; i < All.Count; i++)
        {
            var p = All[i];
            All[i] = new RE4Pipe(to(p.A), to(p.B), p.R, turn * p.Out, p.Half) { Cap = p.Cap is Vector3 c ? to(c) : (Vector3?)null };
        }
    }

    /// <summary>Quick test: could any of it be within <paramref name="d"/> of p?</summary>
    public bool Near(Vector3 p, float d)
    {
        d += Length * 0.5f;
        return (p - mid).sqrMagnitude < d * d;
    }

    public Vector3 At(float s) => A + Dir * s;
    /// <summary>How far up it is closest to p.</summary>
    public float Along(Vector3 p) => Mathf.Clamp(Vector3.Dot(p - A, Dir), 0f, Length);
    /// <summary>How far up it is at height y (not clamped). Upright pipes only.</summary>
    public float AtHeight(float y) => (y - A.y) / Dir.y;
}
