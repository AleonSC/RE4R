using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A way into (and out of) a hollow building: a door, an arch or a window with no glass left in it. The city lists
/// every one here as it is built. The player vaults through the windows (RE4Parkour), zombies walk through the doors
/// and climb through the windows (ZombieNav, RE4Target), and either can be boarded up (<see cref="RE4Barricade"/>).
/// </summary>
public sealed class RE4Opening
{
    public static readonly List<RE4Opening> All = new List<RE4Opening>();
    static readonly List<RE4Opening> boarded = new List<RE4Opening>();

    /// <summary>Goes up whenever a barricade is put up or comes down (the zombies' routes need working out again).</summary>
    public static int Version { get; private set; }
    public static bool AnyBlocked => boarded.Count > 0;

    /// <summary>Middle of its foot, halfway through the wall: on a window's sill, on a door's threshold.</summary>
    public readonly Vector3 Foot;
    /// <summary>Flat unit vectors: from the outside in, and along the wall (to the right, looking in).</summary>
    public readonly Vector3 In, Along;
    public readonly float Width, Height, Wall;
    public readonly bool Window;

    public RE4Barricade Barricade { get; private set; }
    public bool Blocked => Barricade && Barricade.Standing;

    readonly List<RE4Target> climbers = new List<RE4Target>();
    /// <summary>A zombie is halfway through it.</summary>
    public bool Busy
    {
        get
        {
            climbers.RemoveAll(c => !c || !c.isActiveAndEnabled || c.ClimbingThrough != this);
            return climbers.Count > 0;
        }
    }
    /// <summary>There's room to climb through <paramref name="side"/> along from the middle.</summary>
    public bool RoomAt(float side)
    {
        if (!Busy) return true;
        foreach (var c in climbers) if (Mathf.Abs(Side(c.transform.position) - side) < 0.95f) return false;
        return true;
    }
    public void Climb(RE4Target who) => climbers.Add(who);

    RE4Opening(Vector3 foot, Vector3 inward, float width, float height, float wall, bool window)
    {
        Foot = foot; In = inward; Along = Vector3.Cross(Vector3.up, inward);
        Width = width; Height = height; Wall = wall; Window = window;
    }

    /// <summary>Forget the last city's (called before building a new one).</summary>
    public static void Clear() { All.Clear(); boarded.Clear(); Version++; }

    public static RE4Opening Add(Vector3 foot, Vector3 inward, float width, float height, float wall, bool window)
    {
        var o = new RE4Opening(foot, inward, width, height, wall, window);
        All.Add(o);
        return o;
    }

    /// <summary>Everything added since there were <paramref name="from"/> of them is turned and set down elsewhere (see RE4CityBlock.Turned).</summary>
    public static void Move(int from, System.Func<Vector3, Vector3> to, Quaternion turn)
    {
        for (int i = from; i < All.Count; i++)
        {
            var o = All[i];
            All[i] = new RE4Opening(to(o.Foot), turn * o.In, o.Width, o.Height, o.Wall, o.Window);
        }
    }

    public void Board(RE4Barricade b)
    {
        Barricade = b;
        if (!boarded.Contains(this)) boarded.Add(this);
        Version++;
    }

    public void Unboard()
    {
        Barricade = null;
        boarded.Remove(this);
        Version++;
    }

    // ------------------------------------------------------------------ Measuring

    /// <summary>How far inside the middle of the wall p is (negative: outside).</summary>
    public float Depth(Vector3 p) => Vector3.Dot(p - Foot, In);
    /// <summary>How far along the wall from the middle of the opening p is.</summary>
    public float Side(Vector3 p) => Vector3.Dot(p - Foot, Along);
    /// <summary>The point <paramref name="side"/> along, <paramref name="depth"/> in and <paramref name="up"/> from its foot.</summary>
    public Vector3 At(float side, float depth, float up) => Foot + Along * side + In * depth + Vector3.up * up;

    /// <summary>Someone whose feet are at p is on the storey this opens onto (or on the ground under its sill).</summary>
    public bool Level(Vector3 p) => p.y > Foot.y - 1.7f && p.y < Foot.y + 0.9f;

    /// <summary>Going straight from a to b (feet) would take you through it.</summary>
    public bool Crosses(Vector3 a, Vector3 b)
    {
        float da = Depth(a), db = Depth(b);
        if (da > 0f == db > 0f) return false;
        Vector3 p = Vector3.Lerp(a, b, da / (da - db));
        return Mathf.Abs(Side(p)) < Width * 0.5f + 0.1f && Level(p);
    }

    /// <summary>The barricaded opening between a and b (feet), if there is one.</summary>
    public static RE4Opening Between(Vector3 a, Vector3 b)
    {
        for (int i = 0; i < boarded.Count; i++)
            if (boarded[i].Blocked && boarded[i].Crosses(a, b)) return boarded[i];
        return null;
    }

    /// <summary>The opening someone at p, looking along <paramref name="look"/>, is standing at, or null.</summary>
    public static RE4Opening Facing(Vector3 p, Vector3 look, float reach = 2.2f)
    {
        look.y = 0f;
        look.Normalize();
        RE4Opening best = null;
        float bestD = float.MaxValue;
        foreach (var o in All)
        {
            float depth = o.Depth(p), side = o.Side(p);
            if (Mathf.Abs(depth) > reach + o.Wall * 0.5f || Mathf.Abs(side) > o.Width * 0.5f + 0.9f || !o.Level(p)) continue;
            Vector3 to = o.Foot + o.Along * Mathf.Clamp(side, -o.Width * 0.4f, o.Width * 0.4f) - p;
            to.y = 0f;
            float d = to.magnitude;
            if (d > 0.3f && Vector3.Dot(to / d, look) < 0.6f) continue;
            if (d < bestD) { bestD = d; best = o; }
        }
        return best;
    }

    /// <summary>
    /// The ground just inside and outside of any way in lies within this patch of plan (x, s, w, d): keep clutter off it.
    /// </summary>
    public static bool Fouls(float x, float s, float w, float d, float clear = 0.45f)
    {
        foreach (var o in All)
        {
            if (o.Foot.y > 2.5f) continue;
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 p = o.At(0f, k * (o.Wall * 0.5f + 0.7f), 0f) - RE4CityBlock.Origin;
                float hx = Mathf.Abs(o.Along.x) * o.Width * 0.5f + clear, hs = Mathf.Abs(o.Along.z) * o.Width * 0.5f + clear;
                if (p.x + hx > x && p.x - hx < x + w && -p.z + hs > s && -p.z - hs < s + d) return true;
            }
        }
        return false;
    }
}
