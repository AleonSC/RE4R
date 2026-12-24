using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The geometry half of <see cref="RE4Buildings"/>. A building is a plain solid block to bump into; what you see is a
/// skin raised round real openings (<see cref="RaiseWalls"/>), with windows set back into it, moulded cornices, quoins,
/// balconies, shopfronts and pipes.
/// Ledges you could grip (sills, lintels, floor bands, cornices, pipe clamps, balconies) are solid from 1.8 m up, so
/// they work as handholds (see RE4Parkour) without changing the paths zombies take at street level.
/// </summary>
public static partial class RE4Buildings
{
    const float HoldMinY = 1.8f, Reveal = 0.16f;
    /// <summary>Windows sit this far apart upstairs, and at street level (where the name plaques go between them).</summary>
    public const float WindowPitch = 2.6f, StreetPitch = 3.5f;

    public enum Cornice { None, Thin, Full }
    enum Head { Lintel, Keystone, Voussoirs, Hood, Pediment }

    /// <summary>One building's taste in trim.</summary>
    sealed class Style { public Head head = Head.Lintel, first = Head.Lintel; public Material frame; public bool quoins, corbels; }

    sealed class Opening { public float a0, a1, y0, y1, depth; public Material lining; }

    /// <summary>A flat stretch of outside wall, waiting to be raised round its openings.</summary>
    sealed class Face
    {
        public Facing w;
        public float a0, a1, y0, y1, tile;
        public Material m;
        public Style style;
        public bool plinth;
        public readonly List<Opening> openings = new List<Opening>();
    }

    static List<Face> faces = new List<Face>();
    static readonly Style plain = new Style();

    /// <summary>
    /// A wall face and the measurements used on it: a = along the face (x or s in plan), o = out from it, y = up.
    /// </summary>
    internal readonly struct Facing
    {
        public readonly bool alongX, outNeg;
        public readonly float at;
        public Facing(bool alongX, float at, bool outNeg) { this.alongX = alongX; this.at = at; this.outNeg = outNeg; }

        public Vector3 Out => alongX ? new Vector3(0f, 0f, outNeg ? 1f : -1f) : new Vector3(outNeg ? -1f : 1f, 0f, 0f);
        public Vector3 Along => alongX ? Vector3.right : Vector3.back;

        public Vector3 P(float a, float o, float y)
        {
            float f = outNeg ? at - o : at + o;
            return alongX ? RE4CityBlock.P(a, f, y) : RE4CityBlock.P(f, a, y);
        }

        RE4Kit.Side Back => alongX ? (outNeg ? RE4Kit.Side.South : RE4Kit.Side.North) : (outNeg ? RE4Kit.Side.East : RE4Kit.Side.West);

        public void Box(float a0, float a1, float o0, float o1, float y0, float y1, Material m, float tile = 1.5f, float bevel = 0f, bool shadow = true, bool back = false)
        {
            float f = outNeg ? at - o1 : at + o0;
            var skip = back ? RE4Kit.Side.None : Back;
            if (alongX) RE4Kit.Box(a0, f, a1 - a0, o1 - o0, y1 - y0, m, y0, tile, false, shadow, skip, bevel);
            else RE4Kit.Box(f, a0, o1 - o0, a1 - a0, y1 - y0, m, y0, tile, false, shadow, skip, bevel);
        }

        /// <summary>Something to stand on or grip: solid only from <see cref="HoldMinY"/> up.</summary>
        public void Hold(float a0, float a1, float o0, float o1, float y0, float y1, Material m)
        {
            if (y0 >= HoldMinY) Solid(a0, a1, o0, o1, y0, y1, m);
        }

        public GameObject Solid(float a0, float a1, float o0, float o1, float y0, float y1, Material m)
        {
            float f = outNeg ? at - o1 : at + o0;
            var go = alongX ? RE4Kit.Solid(a0, f, a1 - a0, o1 - o0, y1 - y0, y0, m) : RE4Kit.Solid(f, a0, o1 - o0, a1 - a0, y1 - y0, y0, m);
            go.name = "Facade";
            return go;
        }

        /// <summary>Flat shape (outline in metres along / up from (a, y)) standing out from o0 to o1.</summary>
        public void Plate(float a, float y, float o0, float o1, Material m, bool shadow, params Vector2[] outline) =>
            RE4Kit.Prism(P(a, o0, y), P(a, o1, y), Along, Vector3.up, m, 1.5f, shadow, outline);

        /// <summary>Moulding of a given section (out, up) running along the face.</summary>
        public void Mould(float a0, float a1, float y, Material m, params Vector2[] section) =>
            RE4Kit.Prism(P(a0, 0f, y), P(a1, 0f, y), Out, Vector3.up, m, 1.5f, true, section);

        public void Tube(float a0, float o0, float y0, float a1, float o1, float y1, float r, Material m, int sides = 6, bool caps = false, bool shadow = true) =>
            RE4Kit.Tube(P(a0, o0, y0), P(a1, o1, y1), r, m, sides, caps, shadow);

        public void Panel(float a0, float a1, float o, float y0, float y1, Material m, bool shadow = false, Rect? uv = null) =>
            RE4Kit.Panel(P((a0 + a1) * 0.5f, o, (y0 + y1) * 0.5f), Out, a1 - a0, y1 - y0, m, shadow, uv);
    }

    static Vector2 V(float x, float y) => new Vector2(x, y);

    // ------------------------------------------------------------------ Bodies and walls

    /// <summary>
    /// A building: one solid block, and four walls and a top to look at. <paramref name="seed"/> picks its trim.
    /// </summary>
    public static GameObject Body(float x, float s, float w, float d, float h, Material m, int seed)
    {
        var go = RE4Kit.Solid(x, s, w, d, h, 0f, m);
        go.name = "CityBlock";
        Walls(x, s, w, d, h, m, seed);
        RE4Kit.Box(x, s, w, d, 0.1f, m, h - 0.1f, TileOf(m), false, true, ~RE4Kit.Side.Top);
        return go;
    }

    internal static float TileOf(Material m) => m.mainTexture == Brick ? BrickTile : m.mainTexture == Plaster ? PlasterTile : 1.5f;

    /// <summary>Just the four outside walls (a hollow building provides its own colliders and insides).</summary>
    public static void Walls(float x, float s, float w, float d, float h, Material m, int seed)
    {
        var style = StyleFor(seed);
        for (int i = 0; i < 4; i++)
        {
            bool alongX = i < 2, outNeg = i % 2 == 0;
            faces.Add(new Face
            {
                w = new Facing(alongX, alongX ? (outNeg ? s : s + d) : (outNeg ? x : x + w), outNeg),
                a0 = alongX ? x : s, a1 = alongX ? x + w : s + d, y0 = 0f, y1 = h, m = m, tile = TileOf(m), style = style,
            });
        }
        if (style.quoins) Quoins(x, s, w, d, h);
    }

    /// <summary>
    /// The walls <paramref name="build"/> puts up are finished on the spot, on their own: for buildings turned to an angle
    /// (see RE4Kit.Turned), whose walls mustn't be mistaken for anyone else's.
    /// </summary>
    internal static void OwnWalls(System.Action build)
    {
        var rest = faces;
        faces = new List<Face>();
        try { build(); RaiseWalls(); }
        finally { faces = rest; }
    }

    /// <summary>
    /// One wall of a building of any shape: from plan (0, 0) to (len, 0), its outside to the south. Mouldings run its whole
    /// length and stop dead at the corners, which want a pier over them (<see cref="Pier"/>).
    /// </summary>
    internal static void SideWall(float len, float h, Material m, int seed, bool plinth, bool bands, Cornice cornice, float storey = 3f)
    {
        var w = new Facing(true, 0f, false);
        faces.Add(new Face { w = w, a0 = 0f, a1 = len, y0 = 0f, y1 = h, m = m, tile = TileOf(m), style = StyleFor(seed), plinth = plinth });
        if (bands)
            for (int k = 1; k < Mathf.CeilToInt(h / storey); k++)
            {
                float y = storey * k + 0.25f;
                if (y + 0.75f >= h - 0.6f) continue;
                w.Mould(0f, len, 0f, stone, V(0f, y - 0.03f), V(0.03f, y), V(0.06f, y + 0.03f), V(0.06f, y + 0.12f), V(0f, y + 0.15f));
                w.Hold(0f, len, 0f, 0.06f, y, y + 0.15f, stone);
            }
        if (cornice == Cornice.Full)
        {
            w.Mould(0f, len, 0f, stone, V(0f, h - 0.86f), V(0.05f, h - 0.83f), V(0.05f, h - 0.78f), V(0f, h - 0.76f));
            w.Mould(0f, len, 0f, stone, V(0f, h - 0.58f), V(0.07f, h - 0.52f), V(0.21f, h - 0.44f), V(0.25f, h - 0.4f), V(0.25f, h - 0.26f), V(0.21f, h - 0.2f), V(0f, h - 0.2f));
            w.Mould(0f, len, 0f, stone, V(0f, h - 0.2f), V(0.12f, h - 0.2f), V(0.12f, h), V(0f, h));
            w.Hold(0f, len, 0f, 0.25f, h - 0.5f, h - 0.2f, stone);
            w.Hold(0f, len, 0f, 0.12f, h - 0.2f, h, stone);
            int n = Mathf.RoundToInt(len / 0.8f);
            for (int k = 0; k <= n; k++)
            {
                float a = 0.1f + (len - 0.32f) * k / n;
                w.Mould(a, a + 0.12f, h - 0.76f, stone, V(0f, 0f), V(0.05f, 0.02f), V(0.18f, 0.24f), V(0.18f, 0.31f), V(0f, 0.31f));
            }
        }
        else if (cornice == Cornice.Thin)
        {
            w.Mould(0f, len, 0f, stone, V(0f, h - 0.3f), V(0.05f, h - 0.25f), V(0.1f, h - 0.18f), V(0.1f, h), V(0f, h));
            w.Hold(0f, len, 0f, 0.1f, h - 0.25f, h, stone);
        }
    }

    /// <summary>A round stone pier up the corner of a building, for the mouldings either side to run into.</summary>
    internal static void Pier(Vector3 foot, float h, bool grand)
    {
        if (grand)
            RE4Kit.Lathe(foot, Vector3.up, stone, 10, false, true, 1.5f, V(0.36f, 0f), V(0.36f, 0.7f), V(0.26f, 0.8f), V(0.24f, h - 0.95f), V(0.34f, h - 0.9f), V(0.34f, h - 0.78f), V(0.24f, h - 0.74f),
                         V(0.26f, h - 0.6f), V(0.46f, h - 0.42f), V(0.46f, h - 0.2f), V(0.3f, h - 0.18f), V(0.3f, h + 0.62f), V(0.36f, h + 0.66f), V(0.3f, h + 0.8f), V(0f, h + 0.92f));
        else RE4Kit.Lathe(foot, Vector3.up, stone, 8, false, true, 1.5f, V(0.2f, 0f), V(0.2f, h - 0.3f), V(0.26f, h - 0.2f), V(0.26f, h + 0.02f), V(0f, h + 0.04f));
    }

    static Style StyleFor(int seed)
    {
        var st = new Style { frame = frames[seed % frames.Length] };
        switch (seed % 5)
        {
            case 0: st.head = Head.Keystone; st.first = Head.Pediment; st.quoins = true; break;
            case 1: st.head = st.first = Head.Voussoirs; break;
            case 2: st.head = st.first = Head.Hood; st.corbels = true; break;
            case 3: st.head = st.first = Head.Keystone; st.corbels = true; break;
            default: st.head = Head.Lintel; st.first = Head.Hood; st.quoins = true; break;
        }
        return st;
    }

    /// <summary>Cut an opening in the wall at (a, y), its sides <paramref name="depth"/> deep. Null if there's no wall there.</summary>
    static Face Cut(Facing w, float a0, float a1, float y0, float y1, float depth, Material lining = null)
    {
        foreach (var f in faces)
        {
            if (f.w.alongX != w.alongX || f.w.outNeg != w.outNeg || Mathf.Abs(f.w.at - w.at) > 0.02f) continue;
            if (a0 < f.a0 - 0.01f || a1 > f.a1 + 0.01f || y0 < f.y0 - 0.01f || y1 > f.y1 + 0.01f) continue;
            f.openings.Add(new Opening { a0 = a0, a1 = a1, y0 = y0, y1 = y1, depth = depth, lining = lining });
            return f;
        }
        return null;
    }

    /// <summary>Something has already been cut in the wall within this patch of it.</summary>
    static bool Taken(Facing w, float a0, float a1, float y0, float y1)
    {
        foreach (var f in faces)
        {
            if (f.w.alongX != w.alongX || f.w.outNeg != w.outNeg || Mathf.Abs(f.w.at - w.at) > 0.02f || a1 < f.a0 || a0 > f.a1) continue;
            foreach (var o in f.openings) if (o.a1 > a0 && o.a0 < a1 && o.y1 > y0 && o.y0 < y1) return true;
        }
        return false;
    }

    /// <summary>A plain way through the wall (its solid parts and insides are up to the caller).</summary>
    public static void Doorway(bool alongX, float face, bool outNeg, float a, float width, float y0, float height, float depth) =>
        Cut(new Facing(alongX, face, outNeg), a, a + width, y0, y0 + height, depth);

    static void AddCut(List<float> cuts, float v)
    {
        foreach (float c in cuts) if (Mathf.Abs(c - v) < 0.002f) return;
        cuts.Add(v);
    }

    /// <summary>Every wall as a grid of panels between its openings, all sharing corners so there are no cracks.</summary>
    static void RaiseWalls()
    {
        var ca = new List<float>();
        var cy = new List<float>();
        foreach (var f in faces)
        {
            var w = f.w;
            ca.Clear(); cy.Clear();
            ca.Add(f.a0); AddCut(ca, f.a1); cy.Add(f.y0); AddCut(cy, f.y1);
            foreach (var o in f.openings) { AddCut(ca, o.a0); AddCut(ca, o.a1); AddCut(cy, o.y0); AddCut(cy, o.y1); }
            int spans = Mathf.CeilToInt((f.a1 - f.a0) / 7f);
            for (int i = 1; i < spans; i++) AddCut(ca, Mathf.Lerp(f.a0, f.a1, i / (float)spans));
            ca.Sort(); cy.Sort();

            for (int i = 0; i + 1 < ca.Count; i++)
                for (int j = 0; j + 1 < cy.Count; j++)
                {
                    float ma = (ca[i] + ca[i + 1]) * 0.5f, my = (cy[j] + cy[j + 1]) * 0.5f;
                    bool open = false;
                    foreach (var o in f.openings) open |= ma > o.a0 && ma < o.a1 && my > o.y0 && my < o.y1;
                    if (!open)
                        RE4Kit.Quad(w.P(ca[i], 0f, cy[j]), w.P(ca[i], 0f, cy[j + 1]), w.P(ca[i + 1], 0f, cy[j + 1]), w.P(ca[i + 1], 0f, cy[j]), w.Out, f.m, f.tile);
                }
            foreach (var o in f.openings)
            {
                float d = -o.depth;
                var m = o.lining ? o.lining : f.m;
                RE4Kit.Quad(w.P(o.a0, 0f, o.y0), w.P(o.a0, 0f, o.y1), w.P(o.a0, d, o.y1), w.P(o.a0, d, o.y0), w.Along, m, f.tile);
                RE4Kit.Quad(w.P(o.a1, 0f, o.y0), w.P(o.a1, 0f, o.y1), w.P(o.a1, d, o.y1), w.P(o.a1, d, o.y0), -w.Along, m, f.tile);
                RE4Kit.Quad(w.P(o.a0, 0f, o.y1), w.P(o.a1, 0f, o.y1), w.P(o.a1, d, o.y1), w.P(o.a0, d, o.y1), Vector3.down, m, f.tile);
                RE4Kit.Quad(w.P(o.a0, 0f, o.y0), w.P(o.a1, 0f, o.y0), w.P(o.a1, d, o.y0), w.P(o.a0, d, o.y0), Vector3.up, o.y0 > 0.3f ? stone : m, f.tile);
            }
            if (!f.plinth) continue;
            // Foot of the wall, broken at the doors
            var stops = new List<(float a, float b)>();
            foreach (var o in f.openings) if (o.y0 < 0.7f) stops.Add((o.a0 - 0.16f, o.a1 + 0.16f));
            stops.Sort((p, q) => p.a.CompareTo(q.a));
            float from = f.a0 - (w.alongX ? 0.06f : 0f), end = f.a1 + (w.alongX ? 0.06f : 0f);
            stops.Add((end, end));
            foreach (var (a, b) in stops)
            {
                if (a - from > 0.05f) w.Mould(from, a, 0f, plinth, V(0f, 0f), V(0.06f, 0f), V(0.06f, 0.62f), V(0f, 0.7f));
                from = Mathf.Max(from, b);
            }
        }
        faces.Clear();
    }

    // ------------------------------------------------------------------ Windows

    /// <summary>A window: glass and frame set back in the wall, stone sill and head; now and then an AC unit or a flower box.</summary>
    public static void Window(bool alongX, float face, bool outNeg, float a, float y, float aw = 1.4f, float h = 1.6f)
    {
        double r = rng.NextDouble(), extra = rng.NextDouble();
        Window(new Facing(alongX, face, outNeg), a, y, aw, h, r, extra);
    }

    static Material Pane(Facing w, float a, float y, double r)
    {
        // One window in nine is lit
        bool lit = Hash(Mathf.RoundToInt(a * 10f + w.at * 7f), Mathf.RoundToInt(y * 10f) + (w.outNeg ? 500 : 0) + (w.alongX ? 1000 : 0), 141) > 0.89f;
        return (lit ? litGlass : glass)[r < 0.55 ? 0 : r < 0.8 ? 1 : 2];
    }

    static void Window(Facing w, float a, float y, float aw, float h, double r, double extra)
    {
        var f = Cut(w, a, a + aw, y, y + h, Reveal);
        var st = f != null ? f.style : plain;
        Sash(w, a, y, aw, h, f != null ? -Reveal : 0f, Pane(w, a, y, r), st.frame ? st.frame : frames[0]);

        w.Box(a - 0.12f, a + aw + 0.12f, 0f, 0.16f, y - 0.1f, y, stone, 1.5f, 0.015f);
        w.Hold(a - 0.12f, a + aw + 0.12f, 0f, 0.16f, y - 0.1f, y, stone);
        if (st.corbels)
            foreach (float c in new[] { a - 0.02f, a + aw - 0.1f })
                w.Mould(c, c + 0.12f, y - 0.24f, stone, V(0f, 0f), V(0.03f, 0f), V(0.12f, 0.14f), V(0f, 0.14f));
        HeadStone(w, a, y + h, aw, y < 5f ? st.first : st.head);

        if (extra < 0.1) WindowUnit(w, a + aw - 0.72f, y + 0.05f);
        else if (extra < 0.18 && y > 2f) FlowerBox(w, a + 0.05f, y, aw - 0.1f);
    }

    /// <summary>
    /// A window with no glass left in it, right through the wall of a hollow building: a way in. Splintered frame, a few
    /// teeth of glass, and its shutters thrown back so you can tell it from the others at a glance.
    /// (The solid parts and the inside half of the wall are up to the caller.)
    /// </summary>
    public static void OpenWindow(bool alongX, float face, bool outNeg, float a, float y, float aw, float h)
    {
        var w = new Facing(alongX, face, outNeg);
        var f = Cut(w, a, a + aw, y, y + h, 0.2f);
        var st = f != null ? f.style : plain;
        var paint = st.frame ? st.frame : frames[0];
        w.Box(a - 0.12f, a + aw + 0.12f, 0f, 0.16f, y - 0.1f, y, stone, 1.5f, 0.015f);
        w.Hold(a - 0.12f, a + aw + 0.12f, 0f, 0.16f, y - 0.1f, y, stone);
        HeadStone(w, a, y + h, aw, y < 5f ? st.first : st.head);
        Broken(w, a, y, aw, h, -Reveal, 0.05f, paint);

        // Shutters: a frame and slats, flat against the wall
        const float leaf = 0.42f;
        foreach (float s0 in new[] { a - 0.06f - leaf, a + aw + 0.06f })
        {
            float s1 = s0 + leaf;
            w.Box(s0, s0 + 0.06f, 0.012f, 0.05f, y, y + h, paint, 0.6f, 0f, false);
            w.Box(s1 - 0.06f, s1, 0.012f, 0.05f, y, y + h, paint, 0.6f, 0f, false);
            foreach (float r in new[] { y, y + h * 0.5f - 0.03f, y + h - 0.06f }) w.Box(s0 + 0.06f, s1 - 0.06f, 0.012f, 0.05f, r, r + 0.06f, paint, 0.6f, 0f, false);
            int n = Mathf.RoundToInt(h / 0.13f);
            for (int k = 1; k < n; k++) w.Box(s0 + 0.06f, s1 - 0.06f, 0.012f, 0.034f, y + h * k / n - 0.04f, y + h * k / n + 0.02f, paint, 0.6f, 0f, false);
        }
    }

    /// <summary>What's left round the edge of a smashed window: the sill right through the wall, a frame <paramref name="rim"/> wide, and glass teeth.</summary>
    static void Broken(Facing w, float a, float y, float aw, float h, float o, float rim, Material paint)
    {
        w.Box(a, a + aw, -0.43f, 0.01f, y - 0.04f, y + 0.006f, stone, 1.5f);
        w.Box(a, a + rim, o - 0.045f, o + 0.07f, y, y + h, paint, 0.6f, 0f, false, true);
        w.Box(a + aw - rim, a + aw, o - 0.045f, o + 0.07f, y, y + h, paint, 0.6f, 0f, false, true);
        w.Box(a + rim, a + aw - rim, o - 0.045f, o + 0.068f, y + h - rim, y + h, paint, 0.6f, 0f, false, true);
        w.Box(a + rim, a + aw - rim, o - 0.02f, o + 0.068f, y + 0.006f, y + 0.035f, paint, 0.6f, 0f, false, true);
        int seed = Mathf.RoundToInt(a * 10f + w.at * 7f + y * 3f);
        float x0 = a + rim, x1 = a + aw - rim, y0 = y + 0.035f, y1 = y + h - rim;
        void Tooth(float x, float yy, float lx, float ly, float skew) =>       // a triangle standing on the frame at (x, yy)
            w.Plate(x, yy, o + 0.02f, o + 0.028f, shard, false, ly * lx > 0f ? new[] { V(0f, 0f), V(lx, 0f), V(skew, ly) } : new[] { V(0f, 0f), V(skew, ly), V(lx, 0f) });
        for (int k = 0; k < 7; k++)
        {
            float t = Hash(seed, k, 191), u = Hash(seed, k, 192);
            if (k < 3) Tooth(Mathf.Lerp(x0, x1 - 0.3f, (k + t * 0.7f) / 3f), y0, 0.1f + 0.16f * u, 0.05f + 0.12f * t, 0.14f * t);
            else if (k < 5) Tooth(Mathf.Lerp(x0, x1 - 0.3f, (k - 3 + t * 0.7f) / 2f), y1, 0.12f + 0.16f * u, -0.08f - 0.2f * t, 0.16f * u);
            else
            {
                float side = k == 5 ? x0 : x1, into = k == 5 ? 1f : -1f, yy = Mathf.Lerp(y0, y1 - 0.4f, t);
                var pts = new[] { V(0f, 0f), V(into * (0.07f + 0.1f * u), 0.14f), V(0f, 0.32f) };
                if (into < 0f) System.Array.Reverse(pts);
                w.Plate(side, yy, o + 0.02f, o + 0.028f, shard, false, pts);
            }
        }
    }

    /// <summary>A ground-floor window behind bars: this one is no way in.</summary>
    static void BarredWindow(Facing w, float a, float y, float aw, float h, double r)
    {
        Window(w, a, y, aw, h, r, 1.0);
        foreach (float yy in new[] { y + 0.12f, y + h * 0.5f, y + h - 0.12f }) w.Box(a - 0.04f, a + aw + 0.04f, 0.045f, 0.06f, yy - 0.02f, yy + 0.02f, iron, 1f, 0f, false);
        int n = Mathf.RoundToInt(aw / 0.17f);
        for (int k = 0; k <= n; k++) w.Tube(Mathf.Lerp(a + 0.03f, a + aw - 0.03f, k / (float)n), 0.052f, y + 0.02f, Mathf.Lerp(a + 0.03f, a + aw - 0.03f, k / (float)n), 0.052f, y + h - 0.03f, 0.011f, iron, 5, false, false);
    }

    /// <summary>The stone sill of an opening <paramref name="thick"/> deep through a wall, its top at height y.</summary>
    public static void Sill(bool alongX, float face, bool outNeg, float a, float width, float y, float thick)
    {
        var w = new Facing(alongX, face, outNeg);
        w.Box(a - 0.05f, a + width + 0.05f, 0f, 0.12f, y - 0.12f, y + 0.006f, stone, 1.5f, 0.015f);
        w.Box(a, a + width, -thick - 0.04f, 0f, y - 0.06f, y + 0.006f, stone, 1.5f, 0f, true, true);
    }

    /// <summary>Timber window: glass, frame, a mullion and a transom, lined up with the ones painted on the glass texture.</summary>
    static void Sash(Facing w, float a, float y, float aw, float h, float o, Material pane, Material frame)
    {
        float rim = aw * 13f / 224f, sideH = h * 13f / 256f, bar = aw * 5.5f / 224f, cross = y + h * 0.7f, mid = a + aw * 0.5f, a1 = a + aw, y1 = y + h;
        w.Panel(a, a1, o + 0.012f, y, y1, pane, true);
        w.Box(a, a + rim, o, o + 0.07f, y, y1, frame, 0.6f, 0f, false);
        w.Box(a1 - rim, a1, o, o + 0.07f, y, y1, frame, 0.6f, 0f, false);
        w.Box(a + rim, a1 - rim, o, o + 0.068f, y, y + sideH, frame, 0.6f, 0f, false);
        w.Box(a + rim, a1 - rim, o, o + 0.068f, y1 - sideH, y1, frame, 0.6f, 0f, false);
        w.Box(mid - bar, mid + bar, o, o + 0.045f, y + sideH, y1 - sideH, frame, 0.6f, 0f, false);
        w.Box(a + rim, a1 - rim, o, o + 0.055f, cross - bar, cross + bar, frame, 0.6f, 0f, false);
    }

    /// <summary>What sits over the top of a window, its underside at height y.</summary>
    static void HeadStone(Facing w, float a, float y, float aw, Head kind)
    {
        float a0 = a - 0.1f, a1 = a + aw + 0.1f, mid = a + aw * 0.5f, deep = 0.08f;
        switch (kind)
        {
            case Head.Voussoirs:                               // splayed bricks on end
            {
                const int n = 9;
                float half = aw * 0.5f + 0.02f, splay = 1.18f, top = 0.27f;
                for (int k = 0; k < n; k++)
                {
                    float t0 = -half + 2f * half * k / n + 0.008f, t1 = -half + 2f * half * (k + 1) / n - 0.008f, o = k == n / 2 ? 0.1f : 0.075f;
                    float up = k == n / 2 ? top + 0.05f : top;
                    w.Plate(mid, y, 0f, o, k % 2 == 0 ? voussoir : voussoir2, false, V(t0, 0f), V(t1, 0f), V(t1 * splay, up), V(t0 * splay, up));
                }
                break;
            }
            case Head.Hood:
            case Head.Pediment:
                deep = 0.17f;
                w.Box(a0, a1, 0f, 0.06f, y, y + 0.16f, stone, 1.5f);
                foreach (float c in new[] { a0 - 0.02f, a1 - 0.12f })
                    w.Mould(c, c + 0.14f, y - 0.16f, stone, V(0f, 0f), V(0.04f, 0.02f), V(0.13f, 0.32f), V(0f, 0.32f));
                w.Mould(a0 - 0.08f, a1 + 0.08f, y + 0.16f, stone, V(0f, 0f), V(0.11f, 0f), V(0.17f, 0.05f), V(0.17f, 0.1f), V(0f, 0.13f));
                if (kind == Head.Pediment)
                {
                    float half = aw * 0.5f + 0.18f;
                    w.Plate(mid, y + 0.27f, 0f, 0.07f, stone, false, V(-half + 0.1f, 0f), V(half - 0.1f, 0f), V(0f, 0.36f));
                    foreach (float side in new[] { -1f, 1f })
                        w.Plate(mid, y + 0.27f, 0f, 0.16f, stone, true, V(side * half, 0f), V(side * half, 0.07f), V(0f, 0.46f), V(0f, 0.36f));
                }
                w.Hold(a0, a1, 0f, deep, y + 0.16f, y + 0.28f, stone);
                return;
            case Head.Keystone:
                w.Box(a0, a1, 0f, 0.08f, y, y + 0.2f, stone, 1.5f, 0.012f);
                w.Plate(mid, y - 0.05f, 0f, 0.13f, stone, false, V(-0.09f, 0f), V(0.09f, 0f), V(0.14f, 0.31f), V(-0.14f, 0.31f));
                break;
            default:
                w.Box(a0, a1, 0f, 0.08f, y, y + 0.16f, stone, 1.5f, 0.012f);
                break;
        }
        w.Hold(a0, a1, 0f, deep, y, y + 0.12f, stone);
    }

    static void WindowUnit(Facing w, float a, float y)
    {
        w.Box(a, a + 0.62f, -0.1f, 0.5f, y, y + 0.42f, acUnit, 1f, 0.02f);
        w.Hold(a, a + 0.62f, 0.05f, 0.5f, y, y + 0.42f, acUnit);
        RE4Kit.Tube(w.P(a + 0.24f, 0.495f, y + 0.21f), w.P(a + 0.24f, 0.507f, y + 0.21f), 0.16f, iron, 12, true, false);
        for (int k = 0; k < 5; k++) w.Box(a + 0.44f, a + 0.58f, 0.5f, 0.508f, y + 0.08f + k * 0.06f, y + 0.1f + k * 0.06f, iron, 1f, 0f, false);
        foreach (float c in new[] { a + 0.08f, a + 0.5f })
            w.Mould(c, c + 0.03f, y - 0.3f, iron, V(0f, 0f), V(0.04f, 0f), V(0.45f, 0.27f), V(0.45f, 0.3f), V(0f, 0.3f));
    }

    static void FlowerBox(Facing w, float a, float y, float len)
    {
        w.Box(a, a + len, 0.16f, 0.36f, y - 0.05f, y + 0.15f, planter, 1f, 0.01f);
        w.Hold(a, a + len, 0.16f, 0.36f, y - 0.05f, y + 0.15f, planter);
        for (int k = 0; k < 9; k++)
        {
            float t = Hash(k, Mathf.RoundToInt(a * 10f), 151), at = a + 0.08f + (len - 0.16f) * k / 8f;
            RE4Kit.Ball(w.P(at, 0.26f + 0.05f * (t - 0.5f), y + 0.17f + 0.06f * t), 0.07f + 0.05f * t, leaves, 6, false, 1.2f);
            if (t > 0.45f) RE4Kit.Ball(w.P(at + 0.03f, 0.31f, y + 0.27f + 0.05f * t), 0.032f, blooms[(int)(t * 97f) % blooms.Length], 5, false);
        }
    }

    /// <summary>
    /// Row of windows across a face, one row per floor (floor f sits at <paramref name="storey"/> × f m, sills
    /// <paramref name="sill"/> above that), skipping [skip0, skip1] on the ground and anything already cut in the wall.
    /// <paramref name="balconies"/>: the share of upstairs windows that open onto one.
    /// </summary>
    public static void WindowRows(bool alongX, float face, bool outNeg, float start, float len, int floors,
                                  int firstFloor = 0, float skip0 = 0f, float skip1 = 0f, float balconies = 0f,
                                  float storey = 3f, float sill = 1f, float tall = 1.6f)
    {
        var w = new Facing(alongX, face, outNeg);
        for (int f = firstFloor; f < floors; f++)
        {
            int k = 0;
            for (float a = start + 2f; a + 1.4f < start + len - 1f; a += f == 0 ? StreetPitch : WindowPitch, k++)
            {
                if (f == 0 && a + 1.4f > skip0 && a < skip1) continue;
                double r = rng.NextDouble(), extra = rng.NextDouble();
                float y = storey * f;
                bool balcony = f > 0 && k % 2 == 0 && Hash(Mathf.RoundToInt(start * 3f + face * 5f) + k, f, 161) < balconies * 2f
                               && !Taken(w, a - 0.7f, a + 2.1f, y, y + 3f);
                if (balcony) Balcony(w, a, y + 0.34f, r);
                else if (!Taken(w, a - 0.3f, a + 1.7f, y + sill, y + sill + tall)) Window(w, a, y + sill, 1.4f, tall, r, extra);
            }
        }
    }

    /// <summary>
    /// Windows on a side or back wall that used to be blank: fewer, some bricked up or boarded over.
    /// Nothing between [skip0, skip1] along the wall. <paramref name="ground"/>: a row at street level as well, behind bars.
    /// </summary>
    public static void BackWindows(bool alongX, float face, bool outNeg, float start, float len, float h, float skip0 = 0f, float skip1 = 0f, bool ground = false,
                                   float storey = 3f, float sill = 1.1f)
    {
        var w = new Facing(alongX, face, outNeg);
        int seed = Mathf.RoundToInt(start * 13f + face * 7f + (outNeg ? 3f : 0f));
        for (int f = ground ? 0 : 1; storey * f + sill + 1.9f < h; f++)
        {
            int k = 0;
            for (float a = start + 2.3f; a + 1.2f < start + len - (f == 0 ? 2.4f : 1.2f); a += WindowPitch, k++)
            {
                if (f > 0 && a + 1.3f > skip0 && a < skip1) continue;
                float t = Hash(k + seed, f, 171), y = storey * f + sill;
                if (t < 0.07f || Taken(w, a - 0.6f, a + 1.7f, y - 0.4f, y + 1.8f)) continue;
                if (t < 0.21f) Blind(w, a, y, 1.1f, 1.4f, t < 0.14f);
                else if (f == 0) BarredWindow(w, a, y, 1.1f, 1.4f, Hash(k + seed, f, 172));
                else Window(w, a, y, 1.1f, 1.4f, Hash(k + seed, f, 172), t > 0.92f ? 0.05 : 1.0);
            }
        }
    }

    /// <summary>A window nobody looks out of: bricked up, or boarded over.</summary>
    static void Blind(Facing w, float a, float y, float aw, float h, bool boards)
    {
        var f = Cut(w, a, a + aw, y, y + h, 0.09f);
        w.Box(a - 0.1f, a + aw + 0.1f, 0f, 0.12f, y - 0.1f, y, stone, 1.5f, 0.012f);
        w.Hold(a - 0.1f, a + aw + 0.1f, 0f, 0.12f, y - 0.1f, y, stone);
        HeadStone(w, a, y + h, aw, Head.Lintel);
        if (f == null) return;
        if (!boards) { RE4Kit.Quad(w.P(a, -0.09f, y), w.P(a, -0.09f, y + h), w.P(a + aw, -0.09f, y + h), w.P(a + aw, -0.09f, y), w.Out, infill, BrickTile); return; }
        RE4Kit.Quad(w.P(a, -0.09f, y), w.P(a, -0.09f, y + h), w.P(a + aw, -0.09f, y + h), w.P(a + aw, -0.09f, y), w.Out, iron, 1f);
        for (int k = 0; k < 5; k++)
        {
            float yy = y + 0.14f + k * (h - 0.28f) / 4f, tilt = (Hash(k, Mathf.RoundToInt(a * 10f), 173) - 0.5f) * 0.14f;
            RE4Kit.Beam(w.P(a - 0.06f, 0.02f, yy - tilt), w.P(a + aw + 0.06f, 0.02f, yy + tilt), 0.03f, 0.2f, timber);
        }
    }

    /// <summary>
    /// Balcony outside a pair of glazed doors: a stone slab on scrolled brackets (solid: a place to land), with an iron
    /// railing you can swing straight over. Its floor is at height y.
    /// </summary>
    static void Balcony(Facing w, float a, float y, double r)
    {
        const float aw = 1.4f, h = 2.26f, deep = 1f;
        float a0 = a - 0.6f, a1 = a + aw + 0.6f;
        var f = Cut(w, a, a + aw, y, y + h, Reveal);
        var st = f != null ? f.style : plain;
        Sash(w, a, y, aw, h, f != null ? -Reveal : 0f, Pane(w, a, y, r), st.frame ? st.frame : frames[0]);
        HeadStone(w, a, y + h, aw, st.head);

        w.Box(a0, a1, 0f, deep, y - 0.14f, y, stone, 1.5f, 0.02f);
        w.Mould(a0 + 0.05f, a1 - 0.05f, y - 0.22f, stone, V(0f, 0f), V(0.82f, 0f), V(0.92f, 0.08f), V(0f, 0.08f));
        w.Solid(a0, a1, 0f, deep, y - 0.2f, y, stone);
        foreach (float c in new[] { a0 + 0.2f, a1 - 0.36f })
        {
            w.Mould(c, c + 0.16f, y - 0.62f, stone, V(0f, 0f), V(0.1f, 0f), V(0.3f, 0.14f), V(0.62f, 0.4f), V(0f, 0.4f));
            RE4Kit.Tube(w.P(c - 0.01f, 0.56f, y - 0.28f), w.P(c + 0.17f, 0.56f, y - 0.28f), 0.07f, stone, 8, true, false);
        }

        // Railing: a rail, a foot rail and bars that belly outward
        float ra = a0 + 0.05f, rb = a1 - 0.05f, ro = deep - 0.06f;
        foreach (float yy in new[] { y + 0.94f, y + 0.08f })
        {
            float t = yy > y + 0.5f ? 0.024f : 0.014f;
            w.Tube(ra, 0f, yy, ra, ro, yy, t, iron, 5);
            w.Tube(rb, 0f, yy, rb, ro, yy, t, iron, 5);
            w.Tube(ra, ro, yy, rb, ro, yy, t, iron, 5);
        }
        void Bar(float aa, float oo, Vector2 belly)
        {
            w.Tube(aa, oo, y + 0.08f, aa + belly.x, oo + belly.y, y + 0.34f, 0.009f, iron, 4);
            w.Tube(aa + belly.x, oo + belly.y, y + 0.34f, aa, oo, y + 0.94f, 0.009f, iron, 4);
        }
        int n = Mathf.RoundToInt((rb - ra) / 0.15f);
        for (int k = 1; k < n; k++) Bar(Mathf.Lerp(ra, rb, k / (float)n), ro, V(0f, 0.05f));
        for (int k = 1; k < 6; k++) { Bar(ra, ro * k / 6f, V(-0.05f, 0f)); Bar(rb, ro * k / 6f, V(0.05f, 0f)); }
        foreach (float c in new[] { ra, rb }) { w.Tube(c, ro, y, c, ro, y + 1f, 0.022f, iron, 5); RE4Kit.Ball(w.P(c, ro, y + 1.02f), 0.038f, iron, 6); }
    }

    // ------------------------------------------------------------------ Mouldings

    /// <summary>
    /// Plinth at the foot, a stone band between floors (each <paramref name="storey"/> high; tall ones get a second band
    /// over the windows, so there's always a next handhold) and a cornice at the roofline, on all four faces.
    /// </summary>
    public static void Trim(float x, float s, float w, float d, float h, bool hasPlinth, bool bands, Cornice cornice, float storey = 3f)
    {
        if (hasPlinth)
            foreach (var f in faces)
                if (Mathf.Abs(f.y1 - h) < 0.01f && (f.w.alongX ? Mathf.Abs(f.a0 - x) < 0.01f && (Mathf.Abs(f.w.at - s) < 0.01f || Mathf.Abs(f.w.at - s - d) < 0.01f)
                                                                : Mathf.Abs(f.a0 - s) < 0.01f && (Mathf.Abs(f.w.at - x) < 0.01f || Mathf.Abs(f.w.at - x - w) < 0.01f)))
                    f.plinth = true;
        if (bands)
            for (int k = 0; k < 2 * Mathf.CeilToInt(h / storey); k++)
            {
                float y = k % 2 == 0 ? storey * (k / 2) + 0.25f : storey * (k / 2) + (storey + 2.85f) * 0.5f;
                if (k == 0 || (k % 2 == 1 && storey < 3.4f) || y + (k % 2 == 0 ? 0.75f : 0.2f) >= h - 0.6f - (k % 2 == 0 ? 0f : 0.27f)) continue;
                Course(x, s, w, d, stone, V(0f, y - 0.03f), V(0.03f, y), V(0.06f, y + 0.03f), V(0.06f, y + 0.12f), V(0f, y + 0.15f));
                Holds(x, s, w, d, 0.06f, y, 0.15f, stone);
            }
        if (cornice == Cornice.Full)
        {
            Course(x, s, w, d, stone, V(0f, h - 0.86f), V(0.05f, h - 0.83f), V(0.05f, h - 0.78f), V(0f, h - 0.76f));
            Course(x, s, w, d, stone, V(0f, h - 0.58f), V(0.07f, h - 0.52f), V(0.1f, h - 0.5f), V(0.21f, h - 0.44f), V(0.25f, h - 0.4f), V(0.25f, h - 0.26f),
                   V(0.21f, h - 0.2f), V(0.12f, h - 0.2f), V(0.12f, h), V(0f, h));
            Holds(x, s, w, d, 0.25f, h - 0.5f, 0.3f, stone);
            Holds(x, s, w, d, 0.12f, h - 0.2f, 0.2f, stone);
            // Brackets under it
            for (int i = 0; i < 4; i++)
            {
                bool alongX = i < 2, outNeg = i % 2 == 0;
                var fc = new Facing(alongX, alongX ? (outNeg ? s : s + d) : (outNeg ? x : x + w), outNeg);
                float a0 = alongX ? x : s, len = alongX ? w : d;
                int n = Mathf.RoundToInt(len / 0.8f);
                for (int k = 0; k <= n; k++)
                {
                    float a = a0 + 0.1f + (len - 0.32f) * k / n;
                    fc.Mould(a, a + 0.12f, h - 0.76f, stone, V(0f, 0f), V(0.05f, 0.02f), V(0.18f, 0.24f), V(0.18f, 0.31f), V(0f, 0.31f));
                }
            }
        }
        else if (cornice == Cornice.Thin)
        {
            Course(x, s, w, d, stone, V(0f, h - 0.3f), V(0.05f, h - 0.25f), V(0.1f, h - 0.18f), V(0.1f, h), V(0f, h));
            Holds(x, s, w, d, 0.1f, h - 0.25f, 0.25f, stone);
        }
    }

    /// <summary>
    /// A moulding carried right round a building with mitred corners. The section is (out from the wall, height), from the bottom up.
    /// </summary>
    public static void Course(float x, float s, float w, float d, Material m, params Vector2[] section)
    {
        Vector3[] outs = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        Vector3 Corner(int c, Vector2 p)
        {
            float o = p.x;
            switch (c % 4)
            {
                case 0: return RE4CityBlock.P(x - o, s - o, p.y);
                case 1: return RE4CityBlock.P(x + w + o, s - o, p.y);
                case 2: return RE4CityBlock.P(x + w + o, s + d + o, p.y);
                default: return RE4CityBlock.P(x - o, s + d + o, p.y);
            }
        }
        for (int side = 0; side < 4; side++)
        {
            float len = side % 2 == 0 ? w : d;
            int parts = Mathf.CeilToInt(len / 14f);          // keep each piece near its own lamps
            for (int i = 0; i + 1 < section.Length; i++)
            {
                Vector2 p = section[i], q = section[i + 1], e = q - p;
                Vector3 a0 = Corner(side, p), a1 = Corner(side + 1, p), b0 = Corner(side, q), b1 = Corner(side + 1, q);
                Vector3 facing = outs[side] * e.y - Vector3.up * e.x;
                for (int k = 0; k < parts; k++)
                {
                    float t0 = k / (float)parts, t1 = (k + 1) / (float)parts;
                    RE4Kit.Quad(Vector3.Lerp(a0, a1, t0), Vector3.Lerp(b0, b1, t0), Vector3.Lerp(b0, b1, t1), Vector3.Lerp(a0, a1, t1), facing, m, 1.5f);
                }
            }
        }
    }

    /// <summary>Handholds all the way round: a ledge o deep (N/S ones run past the corners to meet the others).</summary>
    static void Holds(float x, float s, float w, float d, float o, float y, float h, Material m)
    {
        for (int i = 0; i < 4; i++)
        {
            bool alongX = i < 2, outNeg = i % 2 == 0;
            var f = new Facing(alongX, alongX ? (outNeg ? s : s + d) : (outNeg ? x : x + w), outNeg);
            if (alongX) f.Hold(x - o, x + w + o, 0f, o, y, y + h, m);
            else f.Hold(s, s + d, 0f, o, y, y + h, m);
        }
    }

    /// <summary>Dressed stones up the corners, long and short by turns.</summary>
    static void Quoins(float x, float s, float w, float d, float h)
    {
        const float o = 0.035f, step = 0.42f;
        int n = Mathf.FloorToInt((h - 1.7f) / step);
        for (int c = 0; c < 4; c++)
            for (int k = 0; k < n; k++)
            {
                float lx = (k + c) % 2 == 0 ? 0.62f : 0.36f, ls = (k + c) % 2 == 0 ? 0.36f : 0.62f, y = 0.74f + k * step;
                float x0 = c == 0 || c == 3 ? x - o : x + w + o - lx, s0 = c < 2 ? s - o : s + d + o - ls;
                RE4Kit.Box(x0, s0, lx, ls, step - 0.03f, stone, y, 1.5f, false, false, RE4Kit.Side.None, 0.012f);
            }
    }

    // ------------------------------------------------------------------ Roofs, doors, pipes, shops

    /// <summary>Tar-and-gravel roofing on a flat roof at height h, with a flashed kerb round the edge.</summary>
    public static void Roof(float x, float s, float w, float d, float h, bool kerb = true, bool deck = true)
    {
        int nx = Mathf.CeilToInt(w / 14f), ns = Mathf.CeilToInt(d / 14f);
        for (int i = 0; i < nx && deck; i++)
            for (int j = 0; j < ns; j++)
                RE4Kit.Box(x + w * i / nx, s + d * j / ns, w / nx, d / ns, 0.006f, roof, h, 4f, false, false, ~RE4Kit.Side.Top);
        if (!kerb) return;
        float k = deck ? 0.2f : 0.42f;                   // (over a hollow building it caps the walls too)
        RE4Kit.Box(x, s, w, k, 0.07f, flashing, h, 1.5f, false, false);
        RE4Kit.Box(x, s + d - k, w, k, 0.07f, flashing, h, 1.5f, false, false);
        RE4Kit.Box(x, s + k, k, d - 2f * k, 0.07f, flashing, h, 1.5f, false, false);
        RE4Kit.Box(x + w - k, s + k, k, d - 2f * k, 0.07f, flashing, h, 1.5f, false, false);
    }

    /// <summary>Panelled door set back between pilasters under a hood, with a lamp and a step; its left edge at a.</summary>
    public static void Door(bool alongX, float face, bool outNeg, float a, float y0 = 0.15f)
    {
        const float aw = 1.2f, h = 2.3f;
        var w = new Facing(alongX, face, outNeg);
        var f = Cut(w, a, a + aw, y0, y0 + h, Reveal, stone);
        w.Panel(a, a + aw, f != null ? -Reveal + 0.01f : 0.02f, y0, y0 + h, door, true);
        Surround(w, a, aw, y0, h);
        w.Box(a - 0.25f, a + aw + 0.25f, 0f, 0.42f, y0 - 0.15f, y0 + 0.06f, stone, 1.5f, 0.02f);
        w.Box(a - 0.1f, a + aw + 0.1f, -Reveal, 0.3f, y0 + 0.02f, y0 + 0.12f, stone, 1.5f, 0.015f);
    }

    /// <summary>Stone frame round a doorway: pilasters, and a hood on brackets.</summary>
    static void Surround(Facing w, float a, float aw, float y0, float h)
    {
        foreach (float c in new[] { a - 0.2f, a + aw })
        {
            w.Box(c, c + 0.2f, 0f, 0.07f, y0, y0 + h + 0.05f, stone, 1.5f, 0.012f);
            w.Box(c - 0.02f, c + 0.22f, 0f, 0.1f, 0f, y0 + 0.28f, stone, 1.5f, 0.012f);
            w.Mould(c + 0.02f, c + 0.18f, y0 + h - 0.28f, stone, V(0f, 0f), V(0.08f, 0f), V(0.24f, 0.3f), V(0f, 0.3f));
        }
        w.Box(a - 0.2f, a + aw + 0.2f, 0f, 0.09f, y0 + h, y0 + h + 0.16f, stone, 1.5f);
        w.Mould(a - 0.3f, a + aw + 0.3f, y0 + h + 0.16f, stone, V(0f, 0f), V(0.26f, 0f), V(0.34f, 0.06f), V(0.34f, 0.1f), V(0f, 0.18f));
        w.Hold(a - 0.3f, a + aw + 0.3f, 0f, 0.34f, y0 + h + 0.16f, y0 + h + 0.3f, stone);
    }

    /// <summary>The stone frame for a way in without a door.</summary>
    public static void Portal(bool alongX, float face, bool outNeg, float a, float width, float height) =>
        Surround(new Facing(alongX, face, outNeg), a, width, 0f, height);

    /// <summary>
    /// Drainpipe from the roof's hopper head to the pavement. Its clamps are wide enough to climb by.
    /// </summary>
    public static void Drainpipe(bool alongX, float face, bool outNeg, float a, float h)
    {
        var w = new Facing(alongX, face, outNeg);
        float c = a + 0.06f, top = h - 0.8f;
        w.Tube(c, 0.1f, 0.42f, c, 0.1f, top, 0.055f, pipe, 8);
        w.Tube(c, 0.1f, 0.42f, c, 0.26f, 0.22f, 0.055f, pipe, 8, true);
        RE4Kit.Ball(w.P(c, 0.1f, 0.42f), 0.058f, pipe, 8, false);
        w.Mould(c - 0.15f, c + 0.15f, h - 0.86f, pipe, V(0f, 0f), V(0.16f, 0f), V(0.26f, 0.2f), V(0.26f, 0.32f), V(0f, 0.32f));
        for (float y = 1.9f; y < top - 0.5f; y += 1.3f)
        {
            w.Tube(c, 0.1f, y - 0.05f, c, 0.1f, y + 0.09f, 0.075f, pipe, 8, true, false);
            w.Box(c - 0.24f, c + 0.24f, 0f, 0.12f, y, y + 0.06f, pipe, 1f, 0.01f);
            w.Hold(c - 0.24f, c + 0.24f, 0f, 0.12f, y, y + 0.06f, pipe);
        }
    }

    /// <summary>Painted shop sign on a face, in a moulded frame.</summary>
    public static void Sign(bool alongX, float face, bool outNeg, float a, float len, float y, int variant)
    {
        var w = new Facing(alongX, face, outNeg);
        var m = signs[variant % signs.Length];
        w.Box(a, a + len, 0f, 0.16f, y, y + 0.5f, iron, 1.5f);
        w.Panel(a + 0.03f, a + len - 0.03f, 0.163f, y + 0.02f, y + 0.48f, m);
        w.Box(a - 0.04f, a + len + 0.04f, 0f, 0.22f, y + 0.5f, y + 0.56f, stone, 1.5f, 0.01f);
        w.Box(a - 0.04f, a + len + 0.04f, 0f, 0.19f, y - 0.05f, y, stone, 1.5f, 0.01f);
        for (float t = a + 0.8f; t < a + len - 0.4f; t += (len - 1.6f) / Mathf.Max(1f, Mathf.Round((len - 1.6f) / 2.2f)))
        {
            w.Tube(t, 0.16f, y + 0.52f, t, 0.42f, y + 0.66f, 0.012f, iron, 5);
            RE4Kit.Tube(w.P(t, 0.4f, y + 0.67f), w.P(t, 0.47f, y + 0.57f), 0.03f, iron, 8, true, false, 0.075f);
        }
    }

    /// <summary>
    /// How many panes a shop window <paramref name="len"/> long is split into.
    /// </summary>
    public static int Panes(float len) => Mathf.Max(1, Mathf.RoundToInt(len / 1.3f));

    /// <summary>
    /// Shop window between a and a + len: panelled stall riser, big panes in a painted frame, a fascia over the top.
    /// <paramref name="smashed"/> panes from number <paramref name="first"/> on are broken out: a way in.
    /// </summary>
    public static void Shopfront(bool alongX, float face, bool outNeg, float a, float len, float y0, float h, float riser = 0.5f, int first = 0, int smashed = 0)
    {
        var w = new Facing(alongX, face, outNeg);
        var f = Cut(w, a, a + len, y0 + riser, y0 + h, Reveal);
        var paint = f != null && f.style.frame ? f.style.frame : frames[0];
        float o = f != null ? -Reveal : 0f;
        int panes = Panes(len);
        int seed = Mathf.Abs(Mathf.RoundToInt(a * 10f + face * 3f));
        bool lit = Hash(seed, 3, 177) > 0.6f;
        float pw = len / panes, y = y0 + riser, y1 = y0 + h;
        for (int k = 0; k < panes; k++)
        {
            float p = a + k * pw, shift = Hash(seed, k, 178) * 0.6f;
            bool gone = k >= first && k < first + smashed;
            if (!gone) w.Panel(p, p + pw, o + 0.01f, y, y1, (lit ? shopLit : shopGlass)[(seed + k) % shopGlass.Length], true, new Rect(shift, 0f, 0.4f, 1f));
            if (!gone) w.Box(p, p + pw, o, o + 0.09f, y1 - 0.42f, y1 - 0.36f, paint, 0.6f, 0f, false);
            if (k > 0 && !(gone && k > first)) w.Box(p - 0.03f, p + 0.03f, o, o + 0.08f, y, y1, paint, 0.6f, 0f, false);
            w.Box(p + 0.1f, p + pw - 0.1f, 0f, 0.1f, y0 + 0.1f, y - 0.1f, paint, 0.6f, 0.02f, false);
        }
        w.Box(a, a + 0.06f, o, o + 0.1f, y, y1, paint, 0.6f, 0f, false);
        w.Box(a + len - 0.06f, a + len, o, o + 0.1f, y, y1, paint, 0.6f, 0f, false);
        if (smashed > 0) Broken(w, a + first * pw, y, smashed * pw, y1 - y, o, 0.05f, paint);
        w.Box(a - 0.05f, a + len + 0.05f, 0f, 0.075f, y0, y - 0.04f, paint, 0.6f, 0f, false);
        w.Box(a - 0.1f, a + len + 0.1f, 0f, 0.17f, y - 0.05f, y + 0.02f, stone, 1.5f, 0.01f);
        w.Box(a - 0.1f, a + len + 0.1f, 0f, 0.1f, y1, y1 + 0.14f, paint, 0.6f, 0.01f);
        w.Hold(a - 0.1f, a + len + 0.1f, 0f, 0.1f, y1, y1 + 0.12f, paint);
    }

    /// <summary>
    /// Striped canvas shop awning: slopes down from the wall at y + 0.28 to its front bar at y, with a scalloped edge.
    /// Stretched tight enough to stand on.
    /// </summary>
    public static void AwningOn(bool alongX, float face, bool outNeg, float a, float len, float depth, float y)
    {
        var w = new Facing(alongX, face, outNeg);
        const float rise = 0.28f;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.4f));
        int parts = Mathf.CeilToInt(len / 6f);
        for (int k = 0; k < parts; k++)
        {
            float a0 = a + len * k / parts, a1 = a + len * (k + 1) / parts;
            Vector3 p = w.P(a0, 0.02f, y + rise), q = w.P(a1, 0.02f, y + rise), r = w.P(a1, depth, y), t = w.P(a0, depth, y);
            RE4Kit.Quad(p, q, r, t, Vector3.up, stripes, 1.6f);
            RE4Kit.Quad(p + Vector3.down * 0.02f, q + Vector3.down * 0.02f, r + Vector3.down * 0.02f, t + Vector3.down * 0.02f, Vector3.down, stripes, 1.6f);
        }
        for (int k = 0; k < n; k++)
        {
            float a0 = a + k * len / n, step = len / n, drop = 0.27f;
            w.Plate(a0, y, depth - 0.015f, depth, stripes, false, V(0f, -drop + 0.07f), V(step * 0.2f, -drop + 0.02f), V(step * 0.5f, -drop), V(step * 0.8f, -drop + 0.02f), V(step, -drop + 0.07f), V(step, 0.01f), V(0f, 0.01f));
        }
        foreach (float c in new[] { a + 0.04f, a + len - 0.04f })
        {
            w.Tube(c, depth - 0.03f, y - 0.02f, c, 0.02f, y - 0.5f, 0.016f, iron, 5);
            RE4Kit.Prism(w.P(c - 0.01f, 0f, 0f), w.P(c + 0.01f, 0f, 0f), w.Out, Vector3.up, stripes, 1.6f, false, V(0.02f, y + rise), V(depth, y), V(0.02f, y));
        }
        w.Tube(a, depth - 0.02f, y - 0.01f, a + len, depth - 0.02f, y - 0.01f, 0.02f, iron, 5, true);
        // Solid canvas, a little below the drawn one at the wall so boots sink into it
        Vector3 back = w.P(a + len * 0.5f, 0f, y + rise - 0.03f), front = w.P(a + len * 0.5f, depth, y - 0.03f), run = front - back;
        var go = RE4Kit.Solid((back + front) * 0.5f + Vector3.down * 0.02f, new Vector3(len, 0.05f, run.magnitude), Quaternion.LookRotation(run.normalized, Vector3.up), stripes);
        go.name = "Awning";
        go.AddComponent<RE4Soft>();
    }

    /// <summary>Striped stall cloth stretched over (x, s, w, d) at height y, with a scalloped edge.</summary>
    public static void Cloth(float x, float s, float w, float d, float y)
    {
        RE4Kit.Box(x, s, w, d, 0.03f, stripes, y, 1.6f);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            var f = new Facing(alongX, side == 0 ? s : side == 1 ? s + d : side == 2 ? x : x + w, side % 2 == 0);
            float len = alongX ? w : d, from = alongX ? x : s;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.4f));
            for (int k = 0; k < n; k++)
            {
                float a = from + k * len / n, st = len / n, drop = k % 2 == 0 ? 0.26f : 0.21f;
                f.Plate(a, y, -0.02f, 0f, stripes, false, V(0f, -drop + 0.08f), V(st * 0.2f, -drop + 0.02f), V(st * 0.5f, -drop), V(st * 0.8f, -drop + 0.02f), V(st, -drop + 0.08f), V(st, 0.02f), V(0f, 0.02f));
            }
        }
    }

    /// <summary>Corrugated roller door in its own recess, with side channels and the drum box over it.</summary>
    public static void RollerDoor(bool alongX, float face, bool outNeg, float a, float len, float y, float h)
    {
        var w = new Facing(alongX, face, outNeg);
        bool cut = Cut(w, a, a + len, y, y + h, 0.14f) != null;
        float o = cut ? -0.14f : 0f;
        w.Box(a - 0.16f, a, 0f, 0.07f, y, y + h, pipe);
        w.Box(a + len, a + len + 0.16f, 0f, 0.07f, y, y + h, pipe);
        w.Box(a - 0.16f, a + len + 0.16f, 0f, 0.3f, y + h, y + h + 0.36f, pipe, 1.5f, 0.03f);
        w.Hold(a - 0.16f, a + len + 0.16f, 0f, 0.3f, y + h, y + h + 0.36f, pipe);
        int n = Mathf.RoundToInt(h / 0.12f), parts = Mathf.CeilToInt(len / 6f);
        for (int p = 0; p < parts; p++)
        {
            float a0 = a + len * p / parts, a1 = a + len * (p + 1) / parts;
            for (int k = 0; k < n; k++)
            {
                float y0 = y + k * h / n, y1 = y0 + h / n;
                w.Mould(a0, a1, y0, acUnit, V(o, 0f), V(o + 0.03f, 0.02f), V(o + 0.045f, (y1 - y0) * 0.5f), V(o + 0.03f, y1 - y0 - 0.02f), V(o, y1 - y0));
            }
        }
        w.Box(a, a + len, o, o + 0.07f, y, y + 0.1f, pipe);
        for (int k = 0; k < 2; k++) w.Box(a + len * (0.35f + 0.3f * k) - 0.12f, a + len * (0.35f + 0.3f * k) + 0.12f, o, o + 0.1f, y + 0.12f, y + 0.18f, iron);
    }

    /// <summary>A painted advert fading off a blank wall, len × h, its lower left corner at (a, y).</summary>
    public static void Advert(bool alongX, float face, bool outNeg, float a, float len, float y, float h, int which) =>
        new Facing(alongX, face, outNeg).Panel(a, a + len, 0.006f, y, y + h, adverts[which % adverts.Length]);

    /// <summary>Flat strip standing out from the wall between y0 and y1, with a base and a cap.</summary>
    public static void Pilaster(bool alongX, float face, bool outNeg, float a, float width, float y0, float y1, Material m)
    {
        var w = new Facing(alongX, face, outNeg);
        w.Box(a, a + width, 0f, 0.09f, y0, y1, m, TileOf(m), 0.012f);
        w.Box(a - 0.05f, a + width + 0.05f, 0f, 0.13f, y0, y0 + 0.55f, stone, 1.5f, 0.015f);
        w.Mould(a - 0.05f, a + width + 0.05f, y1 - 0.24f, stone, V(0f, 0f), V(0.1f, 0f), V(0.16f, 0.1f), V(0.16f, 0.24f), V(0f, 0.24f));
    }

    /// <summary>
    /// Rounds off the square top corners of a way through a wall: solid to look at between the arch and the lintel at
    /// height <paramref name="top"/>, <paramref name="thick"/> deep, with a ring of dressed stones on the outside.
    /// </summary>
    public static void Arch(bool alongX, float face, bool outNeg, float a, float width, float top, float rise, float thick, Material m)
    {
        var w = new Facing(alongX, face, outNeg);
        const int n = 14;
        float half = width * 0.5f, mid = a + half, tile = TileOf(m);
        Vector2 At(int k, float grow) { float t = Mathf.PI * k / n; return V(-Mathf.Cos(t) * (half + grow), top - rise + Mathf.Sin(t) * (rise + grow)); }
        for (int k = 0; k < n; k++)
        {
            Vector2 p = At(k, 0f), q = At(k + 1, 0f);
            foreach (float o in new[] { 0f, -thick })
                RE4Kit.Quad(w.P(mid + p.x, o, p.y), w.P(mid + p.x, o, top), w.P(mid + q.x, o, top), w.P(mid + q.x, o, q.y), o < 0f ? -w.Out : w.Out, m, tile);
            Vector3 inward = w.P(mid, 0f, top - rise) - w.P(mid + (p.x + q.x) * 0.5f, 0f, (p.y + q.y) * 0.5f);
            RE4Kit.Quad(w.P(mid + p.x, 0f, p.y), w.P(mid + q.x, 0f, q.y), w.P(mid + q.x, -thick, q.y), w.P(mid + p.x, -thick, p.y), inward, m, tile);
            Vector2 p1 = At(k, 0.34f), q1 = At(k + 1, 0.34f);
            w.Plate(mid, 0f, 0f, k % 2 == 0 ? 0.05f : 0.07f, stone, false, p, q, q1, p1);
        }
        w.Plate(mid, top - 0.06f, 0f, 0.13f, stone, false, V(-0.16f, 0f), V(0.16f, 0f), V(0.24f, 0.5f), V(-0.24f, 0.5f));
        foreach (float c in new[] { a - 0.34f, a + width })          // imposts and jambs
        {
            w.Box(c, c + 0.34f, 0f, 0.05f, 0f, top - rise, stone, 1.5f);
            w.Box(c - 0.04f, c + 0.38f, 0f, 0.12f, top - rise - 0.16f, top - rise, stone, 1.5f, 0.015f);
        }
    }

    /// <summary>A blind arch: a shallow recess in the wall, for walls with nothing else to say.</summary>
    public static void Recess(bool alongX, float face, bool outNeg, float a, float width, float y0, float top, float rise, Material m)
    {
        var w = new Facing(alongX, face, outNeg);
        const float deep = 0.12f;
        if (Cut(w, a, a + width, y0, top, deep) == null) return;
        RE4Kit.Quad(w.P(a, -deep, y0), w.P(a, -deep, top), w.P(a + width, -deep, top), w.P(a + width, -deep, y0), w.Out, m, TileOf(m));
        Arch(alongX, face, outNeg, a, width, top, rise, deep, m);
        w.Box(a - 0.05f, a + width + 0.05f, 0f, 0.1f, y0 - 0.12f, y0, stone, 1.5f, 0.015f);
    }
}
