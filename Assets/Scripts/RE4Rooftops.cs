using UnityEngine;

/// <summary>
/// The upper level of <see cref="RE4CityBlock"/>: what stands on the roofs, and the ways between them.
/// <para>
/// Every roof in the outer ring links to the next, all the way round (<see cref="BuildLinks"/>): bridges and stairs to
/// run over, bars to swing on, boards to wall-run, scaffolds to climb, ziplines down, and soft landings where it's a
/// long way. Four crossings tie the ring to the block over the streets. Ducts are waist high (vault them) or hang at
/// 1.35 m (slide under). Nothing sits on the ground lanes that zombies and players use.
/// </para>
/// </summary>
public static partial class RE4CityBlock
{
    static Material plank, galv, tube, netting, cardboard, bagBlack, cloth1, cloth2, cloth3, foam, poster, poster2, solar, rust;
    static Material[] washing;

    static void RoofMaterials()
    {
        plank = RE4Streets.Textured(RE4Surfaces.Planks(), new Color(0.62f, 0.5f, 0.36f), 0.25f);
        galv = Prims.Lit(new Color(0.52f, 0.54f, 0.55f));
        RE4Streets.SetGloss(galv, 0.55f);
        tube = Prims.Lit(new Color(0.42f, 0.4f, 0.37f));
        RE4Streets.SetGloss(tube, 0.5f);
        rust = Prims.Lit(new Color(0.33f, 0.19f, 0.12f));
        yellow = Prims.Lit(new Color(0.8f, 0.56f, 0.06f));
        white = Prims.Lit(new Color(0.75f, 0.74f, 0.7f));
        clay = Prims.Lit(new Color(0.45f, 0.24f, 0.15f));
        cardboard = Prims.Lit(new Color(0.47f, 0.35f, 0.22f));
        bagBlack = Prims.Lit(new Color(0.045f, 0.047f, 0.05f));
        RE4Streets.SetGloss(bagBlack, 0.72f);
        foam = Prims.Lit(new Color(0.55f, 0.5f, 0.42f));
        cloth1 = Prims.Lit(new Color(0.55f, 0.52f, 0.47f));
        cloth2 = Prims.Lit(new Color(0.2f, 0.27f, 0.36f));
        cloth3 = Prims.Lit(new Color(0.42f, 0.14f, 0.12f));
        netting = Prims.Lit(new Color(0.16f, 0.3f, 0.22f));
        washing = new[] { cloth1, cloth2, cloth3, foam };
        solar = Prims.Lit(new Color(0.03f, 0.045f, 0.09f));
        RE4Streets.SetGloss(solar, 0.9f);
        poster = RE4Streets.Textured(Hoarding("SPIN", "FOR LIFE", new Color(0.14f, 0.2f, 0.27f), 0), Color.white, 0.35f);
        poster2 = RE4Streets.Textured(Hoarding("CORVO", "BLACK COFFEE", new Color(0.36f, 0.1f, 0.07f), 1), Color.white, 0.35f);
        Sfx.SetSurface(Sfx.Surface.Wood, plank, cardboard);
        Sfx.SetSurface(Sfx.Surface.Metal, galv, tube, rust, solar, steel);
    }

    /// <summary>A rain-streaked billboard.</summary>
    static Texture2D Hoarding(string title, string line, Color bg, int seed)
    {
        const int w = 512, h = 256;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float sun = Mathf.Clamp01(1f - Mathf.Sqrt((u - 0.5f) * (u - 0.5f) * 3.2f + (v - 0.1f) * (v - 0.1f)) * 1.5f);
                px[y * w + x] = Color.Lerp(bg, bg * 2.2f + new Color(0.12f, 0.08f, 0.03f), sun);
            }
        var ink = new Color(0.85f, 0.8f, 0.68f);
        RE4Plaques.DrawText(title, 14, 40, w, h, (x, y) => px[y * w + x] = ink);
        RE4Plaques.DrawText(line, 5, 176, w, h, (x, y) => px[y * w + x] = ink);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                Color c = px[y * w + x] * (0.65f + 0.45f * RE4Streets.Fbm(u, v, 5, 5, 611 + seed));
                float torn = RE4Streets.Fbm(u, v, 4, 5, 613 + seed);
                if (torn > 0.66f) c = Color.Lerp(c, new Color(0.42f, 0.4f, 0.36f), 0.85f);     // paper gone
                if (x % 128 < 2) c *= 0.7f;                                                     // sheet joins
                c.a = 1f;
                px[y * w + x] = c;
            }
        return RE4Streets.Finish(px, w, h);
    }

    // ------------------------------------------------------------------ Small helpers

    static Vector2 V2(float x, float y) => new Vector2(x, y);

    /// <summary>
    /// Local frame of a strip of roof or a gap: u along it, v across, both in metres from (x0, s0).
    /// <c>alongX</c>: u runs east and v south; otherwise u runs south and v east.
    /// </summary>
    readonly struct Strip
    {
        readonly bool alongX; readonly float x0, s0;
        public Strip(bool alongX, float x0, float s0) { this.alongX = alongX; this.x0 = x0; this.s0 = s0; }
        public Vector3 At(float u, float v, float y) => alongX ? P(x0 + u, s0 + v, y) : P(x0 + v, s0 + u, y);
        public void Box(float u, float v, float lu, float lv, float h, Material m, float y, bool solid = false, float bevel = 0f, float tile = 1.5f)
        {
            if (alongX) RE4Kit.Box(x0 + u, s0 + v, lu, lv, h, m, y, tile, solid, true, RE4Kit.Side.None, bevel);
            else RE4Kit.Box(x0 + v, s0 + u, lv, lu, h, m, y, tile, solid, true, RE4Kit.Side.None, bevel);
        }
        public GameObject Solid(float u, float v, float lu, float lv, float h, Material m, float y) =>
            alongX ? RE4Kit.Solid(x0 + u, s0 + v, lu, lv, h, y, m) : RE4Kit.Solid(x0 + v, s0 + u, lv, lu, h, y, m);
        public void Tube(float u0, float v0, float y0, float u1, float v1, float y1, float r, Material m, int sides = 6, bool caps = true) =>
            RE4Kit.Tube(At(u0, v0, y0), At(u1, v1, y1), r, m, sides, caps);
        /// <summary>A tube to climb.</summary>
        public void Bar(float u0, float v0, float y0, float u1, float v1, float y1, float r, Material m, int sides = 6) =>
            RE4CityBlock.Bar(At(u0, v0, y0), At(u1, v1, y1), r, m, sides);
        public Vector3 Dir(float u, float v) => At(u, v, 0f) - At(0f, 0f, 0f);
    }

    /// <summary>A pipe or pole you can climb or hang from (<see cref="RE4Pipe"/>).</summary>
    static void Bar(Vector3 a, Vector3 b, float r, Material m, int sides = 6)
    {
        RE4Kit.Tube(a, b, r, m, sides);
        RE4Pipe.Add(a, b, r);
    }

    /// <summary>
    /// Boards laid side by side from a to b (their top faces), <paramref name="width"/> across: solid as one, <paramref name="body"/> deep.
    /// </summary>
    static void Boards(Vector3 a, Vector3 b, float width, int boards, float thick = 0.05f, bool cleats = false, float body = 0.1f)
    {
        Vector3 d = (b - a).normalized;
        var q = Quaternion.LookRotation(d, Vector3.up);
        Vector3 side = q * Vector3.right, up = q * Vector3.up;
        float bw = width / boards, len = (b - a).magnitude;
        for (int k = 0; k < boards; k++)
        {
            float t = (k + 0.5f) * bw - width * 0.5f, jog = (RE4Streets.Hash(k, Mathf.RoundToInt(a.x * 7f + a.z * 3f), 621) - 0.5f) * 0.14f;
            RE4Kit.Beam(a + side * t + d * jog - up * (thick * 0.5f + 0.002f * (k % 2)), b + side * t + d * jog - up * (thick * 0.5f + 0.002f * (k % 2)), bw - 0.012f, thick, plank, 1.5f);
        }
        if (cleats)
            for (float t = 0.3f; t < len - 0.1f; t += 0.45f)
                RE4Kit.Box(a + d * t + up * 0.012f, new Vector3(width - 0.08f, 0.024f, 0.05f), q, frameWood, 1f, false);
        RE4Kit.Solid((a + b) * 0.5f - up * (body * 0.5f), new Vector3(width, body, len), q, plank).name = "Boards";
    }

    /// <summary>Scaffold platform, its deck at height y, standing on tubes from <paramref name="foot"/>.</summary>
    static void Scaffold(float x, float s, float w, float d, float y, float foot = 0.02f, bool net = false)
    {
        bool alongX = w > d;
        float len = alongX ? w : d, wide = alongX ? d : w;
        var f = new Strip(alongX, x, s);
        Boards(f.At(0f, wide * 0.5f, y), f.At(len, wide * 0.5f, y), wide, Mathf.RoundToInt(wide / 0.24f), 0.05f, false, 0.22f);  // (deep enough for the climbing checks to find its edge)
        foreach (float u in new[] { 0.08f, len - 0.08f })
            foreach (float v in new[] { 0.05f, wide - 0.05f })
            {
                f.Bar(u, v, foot, u, v, y - 0.06f, 0.026f, tube);
                f.Box(u - 0.09f, v - 0.09f, 0.18f, 0.18f, 0.015f, tube, foot);
            }
        int lifts = Mathf.Max(1, Mathf.RoundToInt((y - foot) / 2.1f));
        float lift = (y - foot - 0.1f) / lifts;
        for (int k = 1; k <= lifts; k++)
        {
            float yy = foot + lift * k;
            foreach (float v in new[] { 0.05f, wide - 0.05f }) f.Bar(-0.1f, v, yy, len + 0.1f, v, yy, 0.024f, tube);
            foreach (float u in new[] { 0.08f, len - 0.08f }) f.Bar(u, -0.1f, yy + 0.05f, u, wide + 0.1f, yy + 0.05f, 0.024f, tube);
            bool flip = k % 2 == 0;
            float vv = k % 2 == 0 ? 0.05f : wide - 0.05f;
            if (k > 1 || foot > 1f) f.Bar(flip ? 0.08f : len - 0.08f, vv, yy - lift, flip ? len - 0.08f : 0.08f, vv, yy, 0.022f, tube, 5);
        }
        if (net && y - foot > 5f)
            RE4Kit.Box(f.At(len * 0.5f, wide + 0.03f, y - 1.7f), alongX ? new Vector3(len, 3f, 0.012f) : new Vector3(0.012f, 3f, len), Quaternion.identity, netting, 1f);
    }

    /// <summary>Flight of open steel steps or a gangway from a up (or down) to b, with handrails. Runs as smooth as a ramp.</summary>
    static void Gangway(Vector3 a, Vector3 b, float width, bool rails = true)
    {
        Vector3 d = b - a, flat = new Vector3(d.x, 0f, d.z);
        float len = d.magnitude;
        var q = Quaternion.LookRotation(d.normalized, Vector3.up);
        Vector3 side = q * Vector3.right, up = q * Vector3.up, dir = d.normalized;
        RE4Kit.Solid((a + b) * 0.5f - up * 0.06f, new Vector3(width, 0.12f, len), q, steel).name = "Gangway";
        foreach (float k in new[] { -1f, 1f })
        {
            Vector3 o = side * (k * (width * 0.5f - 0.03f));
            RE4Kit.Beam(a + o - up * 0.11f, b + o - up * 0.11f, 0.06f, 0.24f, steel);
            if (!rails) continue;
            Vector3 r = side * (k * (width * 0.5f - 0.02f));
            RE4Kit.Tube(a + r + Vector3.up * 0.5f, b + r + Vector3.up * 0.5f, 0.02f, tube, 6);
            Bar(a + r + Vector3.up, b + r + Vector3.up, 0.02f, tube);
            int posts = Mathf.CeilToInt(len / 1.6f);
            for (int i = 0; i <= posts; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)posts) + r; RE4Kit.Tube(p, p + Vector3.up, 0.02f, tube, 6, false); }
        }
        bool steep = Mathf.Abs(d.y) > flat.magnitude * 0.25f;
        float pitch = steep ? 0.27f : 0.5f;
        int n = Mathf.RoundToInt(len / pitch);
        var tread = steep ? Quaternion.LookRotation(flat.normalized, Vector3.up) : q;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = a + dir * ((i + 0.5f) * len / n) - up * 0.012f;
            RE4Kit.Box(p, new Vector3(width - 0.12f, 0.024f, steep ? 0.24f : len / n - 0.012f), tread, galv, 0.7f);
        }
    }

    /// <summary>
    /// Scaffold stair tower: boarded ramps going back and forth between two landings, to run up without stopping.
    /// It fills u0 − 1.3 … u1 + 1.3 along the gap and 2.5 m across from v; the first ramp leaves from the u0 end.
    /// </summary>
    static void StairTower(Strip f, float u0, float u1, float v, float yFrom, float yTo, int runs)
    {
        const float lane = 1.2f, land = 1.3f;
        float wide = lane * 2f + 0.1f, rise = (yTo - yFrom) / runs;
        void Landing(bool atEnd, float y) =>
            Boards(f.At(atEnd ? u1 : u0 - land, v + wide * 0.5f, y), f.At(atEnd ? u1 + land : u0, v + wide * 0.5f, y), wide, 10);
        Landing(false, yFrom);
        for (int k = 0; k < runs; k++)
        {
            bool fwd = k % 2 == 0;
            float vv = v + lane * 0.5f + (fwd ? 0f : lane + 0.1f), y0 = yFrom + k * rise, y1 = y0 + rise;
            Boards(f.At(fwd ? u0 : u1, vv, y0), f.At(fwd ? u1 : u0, vv, y1), lane, 5, 0.05f, true);
            Landing(fwd, y1);
            // Handrail on the open side of the ramp
            float rv = fwd ? v + 0.02f : v + wide - 0.02f;
            f.Tube(fwd ? u0 : u1, rv, y0 + 0.5f, fwd ? u1 : u0, rv, y1 + 0.5f, 0.022f, tube);
            f.Bar(fwd ? u0 : u1, rv, y0 + 1f, fwd ? u1 : u0, rv, y1 + 1f, 0.022f, tube);
        }
        // Standards, ledgers and braces
        float top = yTo + 1.05f;
        foreach (float u in new[] { u0 - land + 0.05f, u0, u1, u1 + land - 0.05f })
            foreach (float vv in new[] { v - 0.04f, v + wide + 0.04f })
            {
                bool outer = u < u0 - 1f || u > u1 + 1f;
                f.Bar(u, vv, 0.02f, u, vv, outer ? yTo - 0.1f : Mathf.Min(top, yTo + (vv > v + 1f ? -0.1f : 1.05f)), 0.026f, tube);
                f.Box(u - 0.1f, vv - 0.1f, 0.2f, 0.2f, 0.016f, tube, 0.02f);
            }
        for (float y = 2.2f; y < yTo - 0.3f; y += 2f)
        {
            foreach (float vv in new[] { v - 0.04f, v + wide + 0.04f }) f.Bar(u0 - land - 0.1f, vv, y, u1 + land + 0.1f, vv, y, 0.023f, tube);
            foreach (float u in new[] { u0 - land + 0.05f, u1 + land - 0.05f }) f.Bar(u, v - 0.14f, y + 0.05f, u, v + wide + 0.14f, y + 0.05f, 0.023f, tube);
            if (y > 4f)
            {
                f.Bar(u0 - land + 0.05f, v + wide + 0.06f, y - 2f, u0, v + wide + 0.06f, y, 0.02f, tube, 5);
                f.Bar(u1, v + wide + 0.06f, y, u1 + land - 0.05f, v + wide + 0.06f, y - 2f, 0.02f, tube, 5);
            }
        }
    }

    // ------------------------------------------------------------------ Things on roofs

    /// <summary>Square sheet-metal duct along u from (u, v), its underside <paramref name="lift"/> above the roof.</summary>
    static void Duct(Strip f, float u, float v, float len, float y, float lift, float size = 0.7f, bool cowl = true)
    {
        f.Box(u, v, len, size, size, galv, y + lift);
        for (float t = 0f; t <= len + 0.01f; t += Mathf.Max(0.8f, len / Mathf.Round(len / 1.2f)))      // flanged joints
            f.Box(u + t - 0.03f, v - 0.03f, 0.06f, size + 0.06f, size + 0.06f, galv, y + lift - 0.03f);
        for (float t = 0.4f; t < len; t += Mathf.Max(1.6f, len - 0.8f))
            foreach (float vv in new[] { v + 0.04f, v + size - 0.1f })
                if (lift > 0.05f) f.Box(u + t, vv, 0.06f, 0.06f, lift, steel, y);
        f.Solid(u, v, len, size, size, galv, y + lift);
        if (!cowl) return;
        // Turned-down ends into the roof
        foreach (float t in new[] { u - 0.02f, u + len - size + 0.02f })
            if (lift > 0.05f && lift < 0.5f) f.Box(t, v + 0.02f, size, size - 0.04f, lift, galv, y);
    }

    /// <summary>
    /// Low roof run: a duct to vault, and one slung high to slide under, between them a clear lane.
    /// </summary>
    static void Hurdle(Strip f, float u, float v, float len, float y) => Duct(Turn(f, u, v), 0f, 0f, len, y, 0.2f);

    static void SlideUnder(Strip f, float u, float v, float len, float y)
    {
        var t = Turn(f, u, v);
        Duct(t, 0f, 0f, len, y, 1.72f, 0.55f);
        // Hazard stripes along the bottom edge
        for (float a = 0.1f; a < len - 0.2f; a += 0.5f) t.Box(a, -0.006f, 0.25f, 0.612f, 0.09f, yellow, y + 1.715f);
    }

    static Material yellow;

    /// <summary>The same frame turned a quarter: u across, v along, from (u, v).</summary>
    static Strip Turn(Strip f, float u, float v)
    {
        Vector3 o = f.At(u, v, 0f) - Origin;
        bool wasX = Mathf.Abs(f.Dir(1f, 0f).x) > 0.5f;
        return new Strip(!wasX, o.x, -o.z);
    }

    /// <summary>Stair head: a brick hut with a steel door and a felted lid; 2.2 m, so it can be climbed.</summary>
    static void StairHead(float x, float s, float w, float d, float y, Material m, bool doorSouth)
    {
        const float h = 2.1f;
        Solid(x, s, w, d, h + 0.1f, m, y);
        RE4Kit.Box(x, s, w, d, h, m, y, Tile(m));
        RE4Kit.Box(x - 0.12f, s - 0.12f, w + 0.24f, d + 0.24f, 0.1f, RE4Buildings.Stone, y + h, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        RE4Kit.Box(x + 0.05f, s + 0.05f, w - 0.1f, d - 0.1f, 0.012f, RE4Buildings.RoofMat, y + h + 0.1f, 4f, false, false);
        float face = doorSouth ? s + d : s, sign = doorSouth ? 1f : -1f, c = x + w * 0.5f;
        void Bit(float a, float la, float o0, float o1, float y0, float hh, Material mm) =>
            RE4Kit.Box(a, Mathf.Min(face + sign * o0, face + sign * o1), la, Mathf.Abs(o1 - o0), hh, mm, y + y0, 1f);
        Bit(c - 0.55f, 1.1f, 0f, 0.05f, 0f, 1.95f, steel);
        Bit(c - 0.46f, 0.92f, 0.05f, 0.07f, 0.06f, 1.82f, rust);
        Bit(c + 0.28f, 0.05f, 0.07f, 0.12f, 0.85f, 0.2f, dark);
        for (int k = 0; k < 4; k++) Bit(c - 0.3f, 0.6f, 0.07f, 0.085f, 1.35f + k * 0.08f, 0.03f, dark);
        Bit(c - 0.09f, 0.18f, 0.05f, 0.2f, 1.96f, 0.1f, galv);
        RE4Kit.Tube(P(x + 0.3f, s + d * 0.5f, y + h), P(x + 0.3f, s + d * 0.5f, y + h + 0.7f), 0.06f, galv, 8);
    }

    /// <summary>Brick chimney stack with clay pots.</summary>
    static void Chimney(float x, float s, float y, Material m, bool alongX, int pots = 3, float h = 1.7f)
    {
        float w = alongX ? 0.45f * pots + 0.3f : 0.7f, d = alongX ? 0.7f : 0.45f * pots + 0.3f;
        Solid(x, s, w, d, h, m, y);
        RE4Kit.Box(x, s, w, d, h - 0.2f, m, y, Tile(m));
        RE4Kit.Box(x - 0.06f, s - 0.06f, w + 0.12f, d + 0.12f, 0.1f, m, y + h - 0.3f, Tile(m), false, true, RE4Kit.Side.None, 0.02f);
        RE4Kit.Box(x - 0.1f, s - 0.1f, w + 0.2f, d + 0.2f, 0.12f, RE4Buildings.Stone, y + h - 0.12f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        for (int k = 0; k < pots; k++)
        {
            float t = 0.375f + 0.45f * k;
            var c = P(alongX ? x + t : x + w * 0.5f, alongX ? s + d * 0.5f : s + t, y + h);
            RE4Kit.Lathe(c, Vector3.up, clay, 10, false, true, 1f, V2(0.15f, 0f), V2(0.12f, 0.12f), V2(0.11f, 0.42f), V2(0.15f, 0.46f), V2(0.15f, 0.54f), V2(0.1f, 0.54f), V2(0.09f, 0.3f));
        }
    }

    static Material clay;

    /// <summary>TV aerial on a pole.</summary>
    static void Aerial(float x, float s, float y, float h, float turn)
    {
        var q = Quaternion.Euler(0f, turn, 0f);
        Vector3 o = P(x, s, y), top = o + Vector3.up * h;
        RE4Kit.Tube(o, top, 0.02f, galv, 6);
        RE4Kit.Tube(top - q * Vector3.forward * 0.7f, top + q * Vector3.forward * 0.8f, 0.012f, galv, 5);
        for (int k = 0; k < 7; k++)
        {
            Vector3 c = top + q * Vector3.forward * (-0.6f + k * 0.21f);
            float l = 0.42f - k * 0.035f;
            RE4Kit.Tube(c - q * Vector3.right * l, c + q * Vector3.right * l, 0.007f, galv, 4);
        }
        foreach (float a in new[] { 0f, 120f, 240f })
            RE4Kit.Tube(o + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.7f + Vector3.up * 0.02f, o + Vector3.up * h * 0.6f, 0.006f, galv, 4, false);
    }

    static void Dish(float x, float s, float y, float turn, float r = 0.45f)
    {
        var q = Quaternion.Euler(-32f, turn, 0f);
        Vector3 o = P(x, s, y), c = o + Vector3.up * 0.75f, f = q * Vector3.forward;
        RE4Kit.Tube(o, c, 0.03f, galv, 6);
        RE4Kit.Lathe(c + f * 0.06f, f, cloth1, 16, true, true, 1f, V2(0f, 0f), V2(r * 0.5f, 0.04f), V2(r, 0.16f));
        RE4Kit.Lathe(c + f * 0.07f, f, cloth1, 16, true, true, 1f, V2(r, 0.155f), V2(r * 0.5f, 0.035f), V2(0f, 0f));
        RE4Kit.Tube(c + f * 0.06f - q * Vector3.up * r * 0.9f + f * 0.12f, c + f * 0.55f, 0.01f, galv, 5);
        RE4Kit.Ball(c + f * 0.55f, 0.045f, dark, 6);
    }

    /// <summary>Washing left out on a line between two poles.</summary>
    static void WashingLine(Strip f, float u, float v, float len, float y, int seed)
    {
        const float h = 2.2f;
        foreach (float a in new[] { u, u + len })
        {
            f.Tube(a, v, y, a, v, y + h + 0.1f, 0.03f, tube);
            f.Tube(a, v - 0.4f, y + h, a, v + 0.4f, y + h, 0.02f, tube);
        }
        foreach (float o in new[] { -0.36f, 0.36f })
        {
            f.Tube(u, v + o, y + h, u + len, v + o, y + h, 0.005f, dark, 4, false);
            for (float t = 0.3f; t < len - 0.8f;)
            {
                float r = RE4Streets.Hash(seed, Mathf.RoundToInt(t * 10f + o * 30f), 631), w = 0.4f + 0.7f * r, drop = 0.6f + 0.6f * RE4Streets.Hash(seed, Mathf.RoundToInt(t * 10f), 632);
                if (r > 0.25f)
                {
                    var m = washing[(int)(r * 97f) % washing.Length];
                    // Two or three hanging folds
                    int folds = Mathf.CeilToInt(w / 0.3f);
                    for (int k = 0; k < folds; k++)
                    {
                        float a0 = u + t + w * k / folds, sway = (k % 2 == 0 ? 1f : -1f) * 0.05f;
                        Vector3 p = f.At(a0, v + o, y + h), q = f.At(a0 + w / folds, v + o, y + h), p1 = f.At(a0, v + o + sway, y + h - drop), q1 = f.At(a0 + w / folds, v + o - sway, y + h - drop + 0.04f);
                        Vector3 n = f.Dir(0f, 1f);
                        RE4Kit.Quad(p, q, q1, p1, n, m, 1f);
                        RE4Kit.Quad(p, q, q1, p1, -n, m, 1f);
                    }
                }
                t += w + 0.15f;
            }
        }
    }

    /// <summary>Row of tilted solar panels.</summary>
    static void SolarRow(Strip f, float u, float v, int count, float y)
    {
        for (int k = 0; k < count; k++)
        {
            float a = u + k * 1.15f;
            Vector3 lo = f.At(a + 0.5f, v, y + 0.18f), hi = f.At(a + 0.5f, v + 1.5f, y + 0.85f);
            RE4Kit.Beam(lo, hi, 1.05f, 0.04f, solar, 1.5f, true);
            Vector3 up = Vector3.Cross(f.Dir(1f, 0f), hi - lo).normalized;
            if (up.y < 0f) up = -up;
            for (int g = 0; g <= 4; g++) RE4Kit.Beam(Vector3.Lerp(lo, hi, g / 4f) + up * 0.022f - f.Dir(0.5f, 0f), Vector3.Lerp(lo, hi, g / 4f) + up * 0.022f + f.Dir(0.5f, 0f), 0.02f, 0.012f, galv, 1f, false, false);
            foreach (float e in new[] { -0.45f, 0.45f }) f.Tube(a + 0.5f + e, v + 1.4f, y, a + 0.5f + e, v + 1.4f, y + 0.8f, 0.02f, galv, 5);
        }
    }

    /// <summary>
    /// Billboard on a steel frame, both sides showing, its foot at height y: a wall to run along where there's no wall.
    /// </summary>
    static void Billboard(Strip f, float u, float v, float len, float y, float h, Material picture, float legsTo)
    {
        f.Solid(u, v, len, 0.16f, h, steel, y);
        f.Box(u, v + 0.02f, len, 0.12f, h, steel, y);
        Vector3 n = f.Dir(0f, 1f);
        foreach (float side in new[] { 1f, -1f })
            RE4Kit.Panel(f.At(u + len * 0.5f, v + 0.08f + side * 0.064f, y + h * 0.5f), n * side, len - 0.16f, h - 0.16f, picture);
        foreach (float yy in new[] { y, y + h - 0.08f }) f.Box(u - 0.03f, v - 0.01f, len + 0.06f, 0.18f, 0.08f, galv, yy, false, 0.012f);
        foreach (float a in new[] { u - 0.03f, u + len - 0.05f }) f.Box(a, v - 0.01f, 0.08f, 0.18f, h, galv, y);
        foreach (float a in new[] { u + len * 0.2f, u + len * 0.8f })
        {
            f.Bar(a, v + 0.08f, legsTo, a, v + 0.08f, y, 0.07f, galv, 8);
            if (y - legsTo > 3f) f.Tube(a, v + 0.08f, y - 2.4f, a + (a < u + len * 0.5f ? 1f : -1f) * len * 0.3f, v + 0.08f, y, 0.04f, galv, 6);
        }
        for (float a = u + 0.8f; a < u + len; a += (len - 1.6f) / 2f)                       // lamps over the top
        {
            f.Tube(a, v + 0.08f, y + h, a, v + 0.6f, y + h + 0.25f, 0.015f, dark, 5);
            RE4Kit.Tube(f.At(a, v + 0.56f, y + h + 0.27f), f.At(a, v + 0.66f, y + h + 0.17f), 0.04f, dark, 8, true, true, 0.09f);
        }
    }

    // ------------------------------------------------------------------ Soft landings

    /// <summary>
    /// Mattresses and flattened cardboard piled w × d and about a metre high: fall on it from anywhere.
    /// </summary>
    static void Mattresses(float x, float s, float w, float d, float y)
    {
        int seed = Mathf.RoundToInt(x * 7f + s * 3f);
        for (int k = 0; k < 4; k++)
        {
            float o = (RE4Streets.Hash(seed, k, 641) - 0.5f) * 0.2f, h = 0.24f;
            RE4Kit.Box(P(x + w * 0.5f + o, s + d * 0.5f - o, y + 0.12f + k * h), new Vector3(w - 0.15f, h - 0.02f, d - 0.15f),
                       Quaternion.Euler(0f, o * 14f, 0f), k == 3 ? cloth1 : k % 2 == 0 ? foam : cardboard, 1f, true, RE4Kit.Side.None, 0.07f);
        }
        for (int k = 0; k < 3; k++)
            RE4Kit.Box(P(x + w * (0.25f + 0.25f * k), s + d * (0.3f + 0.2f * k), y + 0.98f + k * 0.008f), new Vector3(0.9f, 0.012f, 0.7f), Quaternion.Euler(0f, 33f * k + seed, 0f), cardboard, 1f, false);
        var go = Solid(x, s, w, d, 0.94f, foam, y);
        go.name = "Mattresses";
        go.AddComponent<RE4Soft>();
        // White landing cross, to be seen from the roof above
        foreach (float a in new[] { 45f, -45f })
            RE4Kit.Box(P(x + w * 0.5f, s + d * 0.5f, y + 1.01f), new Vector3(1.7f, 0.006f, 0.2f), Quaternion.Euler(0f, a, 0f), white, 1f, false);
    }

    static Material white;

    /// <summary>A heap of rubbish bags, good to fall into.</summary>
    static void RubbishHeap(float x, float s, float w, float d, float y = 0.02f)
    {
        int seed = Mathf.RoundToInt(x * 11f + s * 5f), n = Mathf.RoundToInt(w * d * 4.2f);
        bool models = RE4CityModels.Has("Bag A") && RE4CityModels.Has("Bag B") && RE4CityModels.Has("Carton");
        for (int k = 0; k < n; k++)
        {
            float a = RE4Streets.Hash(seed, k, 651), b = RE4Streets.Hash(seed, k, 652), c = RE4Streets.Hash(seed, k, 653);
            float mid = 1f - Mathf.Max(Mathf.Abs(a - 0.5f), Mathf.Abs(b - 0.5f)) * 1.5f, size = 0.55f + 0.35f * c;
            var at = P(x + 0.2f + a * (w - 0.4f), s + 0.2f + b * (d - 0.4f), y + 0.22f + mid * 0.55f * (0.35f + 0.65f * c));
            var turn = Quaternion.Euler(0f, c * 360f, (a - 0.5f) * 40f);
            if (models)
            {
                if (k % 4 == 3) continue;                                        // (rounder than these: fewer will do)
                if (k % 6 == 5) RE4CityModels.Place("Carton", at - Vector3.up * 0.2f, turn, Vector3.one * (0.9f + 0.4f * b));
                else RE4CityModels.Place(k % 2 == 0 ? "Bag A" : "Bag B", at - turn * Vector3.up * size * 0.36f, turn, Vector3.one * size * (k % 2 == 0 ? 1.6f : 1.9f));
                continue;
            }
            RE4Kit.Blob(at, new Vector3(size, size * 0.72f, size * 0.85f), k % 7 == 3 ? cloth2 : bagBlack, 9, true, turn);
            RE4Kit.Lathe(at + turn * Vector3.up * size * 0.32f, turn * Vector3.up, bagBlack, 6, false, false, 1f, V2(0.05f, 0f), V2(0.025f, 0.05f), V2(0.07f, 0.12f), V2(0f, 0.1f));
        }
        var go = Solid(x + 0.1f, s + 0.1f, w - 0.2f, d - 0.2f, 0.72f, bagBlack, y);
        go.name = "Rubbish";
        go.AddComponent<RE4Soft>();
    }

    // ------------------------------------------------------------------ Market hall roof

    /// <summary>Flat roof light in a raised frame with glazing bars. Low enough to run over.</summary>
    static void Skylight(float x, float s, float w, float d, float y)
    {
        Solid(x, s, w, d, 0.1f, glass, y);
        RE4Kit.Box(x + 0.1f, s + 0.1f, w - 0.2f, d - 0.2f, 0.085f, glass, y, 1.5f, false, false);
        foreach (float ss in new[] { s, s + d - 0.12f }) RE4Kit.Box(x, ss, w, 0.12f, 0.12f, galv, y, 1.5f, false, false, RE4Kit.Side.None, 0.02f);
        foreach (float xx in new[] { x, x + w - 0.12f }) RE4Kit.Box(xx, s + 0.12f, 0.12f, d - 0.24f, 0.12f, galv, y, 1.5f, false, false, RE4Kit.Side.None, 0.02f);
        int n = Mathf.RoundToInt(w / 0.9f);
        for (int k = 1; k < n; k++) RE4Kit.Box(x + w * k / n - 0.02f, s + 0.12f, 0.04f, d - 0.24f, 0.1f, galv, y, 1.5f, false, false);
        RE4Kit.Box(x + 0.12f, s + d * 0.5f - 0.025f, w - 0.24f, 0.05f, 0.105f, galv, y, 1.5f, false, false);
    }

    /// <summary>Square roof lantern: louvred sides between corner posts, a moulded cap.</summary>
    static void Lantern(float x, float s, float size, float h, float y)
    {
        Solid(x, s, size, size, h, dark, y);
        RE4Kit.Box(x + 0.12f, s + 0.12f, size - 0.24f, size - 0.24f, h - 0.1f, dark, y);
        RE4Kit.Box(x - 0.05f, s - 0.05f, size + 0.1f, size + 0.1f, 0.3f, RE4Buildings.Stone, y, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        foreach (float a in new[] { 0f, size - 0.2f })
            foreach (float b in new[] { 0f, size - 0.2f })
                RE4Kit.Box(x + a, s + b, 0.2f, 0.2f, h, frameWood, y);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            float at = side == 0 ? s : side == 1 ? s + size : side == 2 ? x : x + size;
            float outward = side % 2 == 0 ? -1f : 1f;
            for (int k = 0; k < 9; k++)
            {
                float yy = y + 0.42f + k * 0.145f;
                Vector3 c = alongX ? P(x + size * 0.5f, at - outward * 0.07f, yy) : P(at - outward * 0.07f, s + size * 0.5f, yy);
                RE4Kit.Box(c, alongX ? new Vector3(size - 0.4f, 0.02f, 0.16f) : new Vector3(0.16f, 0.02f, size - 0.4f),
                           alongX ? Quaternion.Euler(-outward * 38f, 0f, 0f) : Quaternion.Euler(0f, 0f, -outward * 38f), frameWood, 1f);
            }
        }
        RE4Kit.Box(x - 0.08f, s - 0.08f, size + 0.16f, size + 0.16f, 0.16f, frameWood, y + h - 0.2f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
        RE4Kit.Box(x - 0.16f, s - 0.16f, size + 0.32f, size + 0.32f, 0.04f, galv, y + h - 0.04f, 1.5f);
    }

    // ------------------------------------------------------------------ Shops round the plaza

    /// <summary>Shop windows to the plaza either side of the door, and a working back on Canal Road.</summary>
    static void ShopFace(float x, float w, float h, float door, int i)
    {
        const float s0 = 67.5f, s1 = 80f;
        RE4Buildings.Shopfront(true, s0, true, x + 0.9f, door - 0.5f - x - 0.9f, 0.15f, 2.5f);
        RE4Buildings.Shopfront(true, s0, true, door + 1.7f, x + 10.5f - door - 1.7f, 0.15f, 2.5f);
        RE4Buildings.Shopfront(true, s0, true, x + 12.4f, w - 13.3f, 0.15f, 2.5f);
        RE4Buildings.Drainpipe(true, s0, true, x + 0.15f, h);
        RE4Buildings.Drainpipe(true, s1, false, x + w - 0.4f, h);
        void Win(float a) => RE4Buildings.Window(true, s1, false, x + a, 1.35f, 1.2f, 1.3f);
        switch (i)
        {
            case 0: RE4Buildings.Door(true, s1, false, x + 2.4f); Win(4.8f); Win(7.2f); break;
            case 1: RE4Buildings.RollerDoor(true, s1, false, x + 1.6f, 3.4f, 0.15f, 2.5f); Win(13.2f); break;
            case 2: RE4Buildings.Door(true, s1, false, x + 1.4f); Win(6f); Win(8.6f); Win(11.2f); break;
            default: Win(2f); Win(4.6f); RE4Buildings.Door(true, s1, false, x + 8f); RE4Buildings.RollerDoor(true, s1, false, x + 11f, 4.6f, 0.15f, 3f); break;
        }
    }

    // ------------------------------------------------------------------ Dressing the roofs

    static void BuildRooftops()
    {
        int n = 0;
        foreach (var b in ring) RingRoof(b, n++);

        // Tenements
        float[] xs = { 28f, 53.5f, 79f }, ws = { 22.5f, 22.5f, 16.5f };
        for (int i = 0; i < 3; i++)
        {
            var f = new Strip(true, xs[i], 10f);
            if (i < 2) StairHead(xs[i] + 9.5f, 11.2f, 3f, 2.4f, 12f, high, true);
            Hurdle(f, i == 2 ? 3.4f : 7.6f, 8.2f, 4.6f, 12f);           // (clear of the rifle case on B3)
            if (i < 2) SlideUnder(f, 14f, 6.6f, 5f, 12f);
            Chimney(xs[i] + 0.6f, 22.4f, 12f, high, false);
            Aerial(xs[i] + 1.5f, 18f, 12f, 2.6f, 40f * i);
            Dish(xs[i] + ws[i] - 1.2f, 12f, 12f, 200f + 30f * i);
            if (i != 1) WashingLine(f, 8.5f, 16.6f, 5.5f, 12f, i);
        }
        SolarRow(new Strip(true, 53.5f, 10f), 2.5f, 13.4f, 5, 12f);

        // Market hall: a run of low ducts down the long roof, and the way up to the tenements
        var hall = new Strip(true, 37.5f, 37.5f);
        Hurdle(hall, 13.5f, 3f, 6f, 8f);
        Hurdle(hall, 34f, 6f, 6f, 8f);
        foreach (float x in new[] { 40.5f, 70f }) RoofVent(x, 52f, 8f);

        // Warehouse: ridge ventilators to hop, a stair head, solar panels
        var shed = new Strip(false, 99.5f, 10f);
        for (int k = 0; k < 3; k++) Duct(shed, 6f + 9.5f * k, 9.6f, 5.5f, 10f, 0.2f, 0.8f);
        StairHead(110.6f, 12f, 3f, 2.6f, 10f, mid2, true);
        SlideUnder(shed, 27f, 1.6f, 7f, 10f);
        SolarRow(new Strip(true, 101f, 14f), 0f, 0f, 5, 10f);
        Aerial(113.6f, 48f, 10f, 3f, 70f);

        // Shops: aerials and vents, low enough to run past
        Aerial(12f, 78f, 5f, 2.2f, 10f);
        Dish(42.5f, 78.8f, 4f, 170f);
        Chimney(28.2f, 68.4f, 4f, low, true, 2, 1.2f);
        Chimney(59.6f, 77.5f, 5f, low, false, 2, 1.2f);
        Hurdle(new Strip(true, 62.5f, 67.5f), 2.2f, 2f, 4f, 6f);

        // The clock tower's perch: someone kept watch up here
        Camp(20.6f, 11f, 23.4f);

        // Soft landings in the alleys under the long drops
        RubbishHeap(51f, 12f, 2.2f, 3f);
        RubbishHeap(76.4f, 23.5f, 2.2f, 3f);
        RubbishHeap(25.3f, 20.4f, 2.4f, 2.6f, 0.15f);
        RubbishHeap(89.4f, 29.2f, 2.6f, 2f, 0.15f);
    }

    /// <summary>Clutter for one outer-ring roof: a line of things to vault and slide along the street side, plant at the back.</summary>
    static void RingRoof(RingInfo b, int n)
    {
        bool alongX = b.face == Side.North || b.face == Side.South;
        var f = new Strip(alongX, b.x, b.s);
        float len = alongX ? b.w : b.d;
        bool backLow = b.face == Side.South || b.face == Side.East;      // the back wall is at v = 0
        float V(float fromBack, float size) => backLow ? fromBack : 14f - fromBack - size;
        Material m = b.h >= 14f ? high : b.h <= 7f ? low : mid2;

        if (len > 19f)
        {
            Hurdle(f, len * 0.25f + 3.4f, V(6.4f, 4.4f), 4.4f, b.h);           // (short of the slide lane along the street)
            if (len > 23f) SlideUnder(f, len * 0.73f, V(5.2f, 6.4f), 6.4f, b.h);
        }
        if (len > 34f) Hurdle(f, len * 0.5f, V(6.4f, 4.4f), 4.4f, b.h);
        if (!b.interior && len > 13f)
        {
            Vector3 o = f.At(len * 0.6f, V(0.5f, 2.4f), 0f) - Origin;
            StairHead(o.x, -o.z, alongX ? 3f : 2.4f, alongX ? 2.4f : 3f, b.h, m, b.face != Side.North);
        }
        Vector3 c = f.At(len * 0.12f, V(0.45f, 0.7f), 0f) - Origin;
        if (!b.interior) Chimney(c.x, -c.z, b.h, m, alongX, 2 + n % 3);
        Vector3 a = f.At(len - 0.9f, V(0.8f, 0f), 0f) - Origin, e = f.At(len * 0.88f, V(1.2f, 0f), 0f) - Origin;
        if (n % 2 == 0) Aerial(a.x, -a.z, b.h, 2.2f + 0.3f * (n % 4), 37f * n);
        else Dish(e.x, -e.z, b.h, 53f * n);
        if (n % 4 == 1 && len > 19f) WashingLine(f, len * 0.42f, V(3.6f, 0f), 5f, b.h, n);
        if (n % 4 == 3 && len > 17f && !b.interior) SolarRow(f, len * 0.36f, V(0.7f, 1.6f), 3, b.h);
    }

    /// <summary>A lookout's camp: tarpaulin over a frame, bedroll, crates and a cold brazier.</summary>
    static void Camp(float x, float s, float y)
    {
        Vector3 a = P(x, s, y), b = P(x + 3.2f, s, y), up = Vector3.up;
        foreach (var o in new[] { a, b })
        {
            RE4Kit.Tube(o, o + up * 1.75f, 0.03f, tube, 6);
            RE4Kit.Tube(o + Vector3.back * 2f, o + Vector3.back * 2f + up * 1.15f, 0.03f, tube, 6);
        }
        Vector3 p = a + up * 1.77f + Vector3.left * 0.2f, q = b + up * 1.77f + Vector3.right * 0.2f, d = Vector3.back * 2.2f - up * 0.66f;
        for (int k = 0; k < 6; k++)     // sagging tarp
        {
            float t0 = k / 6f, t1 = (k + 1) / 6f;
            Vector3 S(float t) => -up * (0.22f * Mathf.Sin(t * Mathf.PI));
            foreach (var n in new[] { up, -up }) RE4Kit.Quad(p + (q - p) * t0 + S(t0), p + (q - p) * t0 + d + S(t0) * 0.5f, p + (q - p) * t1 + d + S(t1) * 0.5f, p + (q - p) * t1 + S(t1), n, netting, 1f);
        }
        RE4Kit.Box(x + 0.4f, s + 0.5f, 1.9f, 0.75f, 0.1f, foam, y, 1f, false, true, RE4Kit.Side.None, 0.04f);
        RE4Kit.Blob(P(x + 0.6f, s + 0.88f, y + 0.16f), new Vector3(0.34f, 0.16f, 0.5f), cloth2, 8);
        RE4Kit.Box(x + 2.5f, s + 0.4f, 0.5f, 0.5f, 0.42f, crate, y, 1.2f);
        RE4Kit.Tube(P(x + 2.72f, s + 0.62f, y + 0.42f), P(x + 2.72f, s + 0.62f, y + 0.56f), 0.04f, cloth3, 8);
        RE4Kit.Lathe(P(x + 1.6f, s + 2.9f, y), up, rust, 12, false, true, 1f, V2(0f, 0.06f), V2(0.26f, 0.06f), V2(0.28f, 0.5f), V2(0.25f, 0.5f), V2(0.24f, 0.3f), V2(0f, 0.3f));
    }

    // ------------------------------------------------------------------ Ways between the roofs

    static void BuildLinks()
    {
        RingLinks();
        Crossings();

        // Market hall ↔ tenement B2, up a pair of scaffold decks in the alley
        Scaffold(63f, 32.6f, 3.4f, 2.4f, 9.7f);
        Scaffold(63f, 29.1f, 3.4f, 2f, 11.1f);
        // Boards over the narrow gaps, for a run without a jump
        Boards(P(26f, 73f, 5.08f), P(27.8f, 73f, 4.08f), 0.7f, 3);
        Boards(P(42.9f, 73.6f, 4.06f), P(44.86f, 73.6f, 5.12f), 0.7f, 3);

        TowerClimb();
    }

    /// <summary>
    /// The way up the clock tower from tenement B1's roof: leap the gap to its corner, then climb the broken course of
    /// stones to the top.
    /// </summary>
    static void TowerClimb()
    {
        var w = new RE4Buildings.Facing(false, 25f, false);
        float s = 11.6f;
        for (float y = 13.4f; y < 22.4f; y += 1.45f)
        {
            float a = s + (Mathf.RoundToInt((y - 13.4f) / 1.45f) % 2 == 0 ? 0f : 0.7f);
            w.Box(a, a + 1.5f, 0f, 0.16f, y, y + 0.16f, RE4Buildings.Stone, 1.5f, 0.025f);
            w.Hold(a, a + 1.5f, 0f, 0.16f, y, y + 0.16f, RE4Buildings.Stone);
            foreach (float c in new[] { a + 0.15f, a + 1.2f }) w.Mould(c, c + 0.15f, y - 0.2f, RE4Buildings.Stone, V2(0f, 0f), V2(0.04f, 0f), V2(0.13f, 0.2f), V2(0f, 0.2f));
        }
    }

    /// <summary>Clockwise round the outer ring from its north-west corner; one link over each 6 m side street.</summary>
    static void RingLinks()
    {
        float N = -RingFar, S = Depth + RingNear, W = -RingFar, E = Width + RingNear;   // back wall or face line of each row

        // NW (15) – N1 (10): two decks
        Scaffold(-6.5f, N + 5f, 2.3f, 4f, 11.7f);
        Scaffold(-9.7f, N + 5f, 2.3f, 4f, 13.4f, 0.02f, true);
        Mattresses(-3.4f, N + 8.9f, 2.4f, 2.4f, 10f);
        // N1 (10) – N2 (10): the footbridge, and a billboard to run along beside it
        Billboard(new Strip(true, 20.1f, N + 2.6f), 0f, 0f, 5.8f, 10.2f, 3f, poster, 0.02f);
        // N2 (10) – N3 (7): a bar to swing up on
        RE4Bar.Create(P(51f, N + 4.5f, 10.1f), P(51f, N + 8.5f, 10.1f), 0f);
        Boards(P(46.2f, N + 11.4f, 10.05f), P(48.9f, N + 11.4f, 10.05f), 0.8f, 3);      // springboard, for jumping back down
        // N3 (7) – N4 (18): stair tower up, zipline down
        StairTower(new Strip(false, 87.2f, N + 3f), 0f, 6f, 0f, 7f, 18f, 4);
        Boards(P(83.7f, N + 2.4f, 7.03f), P(87.4f, N + 2.4f, 7.03f), 0.9f, 4);
        Boards(P(89.5f, N + 2.4f, 18.03f), P(90.4f, N + 2.4f, 18.03f), 2.3f, 9);
        RE4Zipline.Create(P(92.5f, N + 9.6f, 18f), P(62f, N + 9.6f, 7f));
        // N4 (18) – NE (13): steel stairs
        Gangway(P(137.6f, N + 6f, 13.05f), P(128.9f, N + 6f, 18.05f), 1.5f);
        // NE (13) – E1 (14): boards
        Boards(P(E + 7f, N + 13.4f, 13.05f), P(E + 7f, -3.6f, 14.05f), 0.96f, 4, 0.05f, true);
        // E1 (14) – E2 (8): decks, and a zipline the length of E2
        Scaffold(E + 2f, 21.4f, 4f, 2.2f, 9.7f);
        Scaffold(E + 2f, 18.3f, 4f, 2.2f, 11.4f, 0.02f, true);
        Scaffold(E + 6.2f, 18.3f, 2.4f, 2.2f, 12.8f);
        RE4Zipline.Create(P(E + 11.6f, 15f, 14f), P(E + 11.6f, 46f, 8f));
        // E2 (8) – E3 (12): bar
        RE4Bar.Create(P(E + 4.5f, 55f, 11.2f), P(E + 8.5f, 55f, 11.2f), 0f);
        // E3 (12) – E4 (5): a long drop onto mattresses, decks back up
        Mattresses(E + 8.6f, 82.6f, 3f, 3f, 5f);
        Scaffold(E + 1.4f, 79.6f, 2.6f, 2.2f, 6.8f);
        Scaffold(E + 1.4f, 76.4f, 2.6f, 2.2f, 8.6f);
        Scaffold(E + 4.2f, 76.4f, 2.6f, 2.2f, 10.3f, 0.02f, true);
        // E4 (5) – SE (16): a board to the fire escape
        Boards(P(145.75f, 93.7f, 5.05f), P(145.75f, 98.9f, 4.48f), 0.72f, 3);
        // SE (16) – S5 (12): bar
        RE4Bar.Create(P(132f, S + 5f, 15.2f), P(132f, S + 9f, 15.2f), 0f);
        // S5 (12) – S4 (8): steel stairs
        Gangway(P(99.6f, S + 7f, 8.05f), P(108.1f, S + 7f, 12.05f), 1.5f);
        // S4 (8) – S3 (16): stair tower up, zipline down
        StairTower(new Strip(false, 72.3f, S + 4f), 0f, 6f, 0f, 8f, 16f, 3);
        Boards(P(74.6f, S + 3.35f, 8.03f), P(78.3f, S + 3.35f, 8.03f), 0.9f, 4);
        Boards(P(71.7f, S + 10.65f, 16.03f), P(72.6f, S + 10.65f, 16.03f), 1.2f, 5);
        RE4Zipline.Create(P(69f, S + 3f, 16f), P(97f, S + 3f, 8f));
        // S3 (16) – S2 (11): bar, or a drop onto mattresses
        RE4Bar.Create(P(49f, S + 5f, 14.2f), P(49f, S + 9f, 14.2f), 0f);
        Mattresses(42.6f, S + 9.8f, 2.8f, 2.8f, 11f);
        // S2 (11) – S1 (6): decks
        Scaffold(14.3f, S + 5f, 2.3f, 4f, 7.7f);
        Scaffold(17.4f, S + 5f, 2.3f, 4f, 9.4f, 0.02f, true);
        // S1 (6) – SW (9): bar
        RE4Bar.Create(P(-7f, S + 5f, 9.1f), P(-7f, S + 9f, 9.1f), 0f);
        Boards(P(-11.8f, S + 11.6f, 9.05f), P(-9.1f, S + 11.6f, 9.05f), 0.8f, 3);       // springboard, for jumping back down
        // SW (9) – W4 (16): decks up, mattresses down
        Scaffold(W + 3f, 97.4f, 4f, 2.2f, 10.8f);
        Scaffold(W + 3f, 94.3f, 4f, 2.2f, 12.6f);
        Scaffold(W + 7.2f, 94.3f, 2.6f, 2.2f, 14.3f, 0.02f, true);
        Mattresses(W + 10.4f, 100.6f, 2.8f, 2.8f, 9f);
        // W4 (16) – W3 (6): stair tower up, zipline over the top of it to W2
        StairTower(new Strip(true, W + 3f, 75.2f), 0f, 6f, 0f, 6f, 16f, 4);
        Boards(P(W + 2.4f, 71.7f, 6.03f), P(W + 2.4f, 75.4f, 6.03f), 0.9f, 4);
        Boards(P(W + 2.4f, 77.5f, 16.03f), P(W + 2.4f, 78.4f, 16.03f), 2.3f, 9);
        RE4Zipline.Create(P(W + 11.2f, 80.6f, 16f), P(W + 11.2f, 40f, 11f));
        // W3 (6) – W2 (11): bar
        RE4Bar.Create(P(W + 4f, 55f, 9.2f), P(W + 8f, 55f, 9.2f), 0f);
        // W2 – W1: footbridge, and a billboard beside it
        Billboard(new Strip(false, W + 2.4f, 26.1f), 0f, 0f, 5.8f, 11.2f, 3f, poster2, 0.02f);
        // W1 (11) – NW (15): bar
        RE4Bar.Create(P(W + 4f, -7f, 14.2f), P(W + 8f, -7f, 14.2f), 0f);
    }

    /// <summary>Over the four streets, between the block and the outer ring.</summary>
    static void Crossings()
    {
        BrokenBridge();
        SwingGantry();
        PipeBridge();
        Overpass();
    }

    /// <summary>Mill Lane: a truss footbridge from W3 to shop E1 with its middle gone. Jump it.</summary>
    static void BrokenBridge()
    {
        const float s = 68.4f, wide = 1.9f;
        void Half(float xa, float xb, float ya, float yb, bool hangEast)
        {
            Vector3 a = P(xa, s + wide * 0.5f, ya), b = P(xb, s + wide * 0.5f, yb);
            Gangway(a, b, wide, false);
            foreach (float side in new[] { s, s + wide })
            {
                Vector3 p = P(xa, side, ya - 0.1f), q = P(xb, side, yb - 0.1f), up = Vector3.up * 1.15f;
                RE4Kit.Beam(p + up, q + up, 0.09f, 0.09f, rust);
                RE4Pipe.Add(p + up, q + up, 0.045f);
                int n = Mathf.RoundToInt((xb - xa) / 1.1f);
                for (int k = 0; k <= n; k++)
                {
                    Vector3 c = Vector3.Lerp(p, q, k / (float)n);
                    RE4Kit.Beam(c, c + up, 0.06f, 0.06f, rust);
                    if (k < n) { Vector3 c1 = Vector3.Lerp(p, q, (k + 1) / (float)n); RE4Kit.Tube(k % 2 == 0 ? c : c + up, k % 2 == 0 ? c1 + up : c1, 0.025f, rust, 5); }
                }
                // Torn ends
                Vector3 end = hangEast ? q : p, dir = hangEast ? Vector3.right : Vector3.left;
                RE4Kit.Beam(end + up, end + up + dir * 0.7f - Vector3.up * 0.35f, 0.08f, 0.08f, rust);
                RE4Kit.Beam(end, end + dir * 0.5f - Vector3.up * 0.7f, 0.06f, 0.18f, rust);
            }
        }
        Half(-10.2f, -3.2f, 6.04f, 5.7f, true);
        Half(0.6f, 10.2f, 5.35f, 5.05f, false);
        foreach (float x in new[] { -5.4f, 6.2f })       // trestles, clear of the lanes
            foreach (float side in new[] { s + 0.1f, s + wide - 0.1f })
            {
                Bar(P(x, side + (side < s + 1f ? -0.35f : 0.35f), 0.02f), P(x, side, 5.1f), 0.08f, rust, 8);
                RE4Kit.Box(x - 0.25f, side + (side < s + 1f ? -0.6f : 0.1f), 0.5f, 0.5f, 0.35f, RE4Buildings.Stone, 0f, 1.5f, true, true, RE4Kit.Side.None, 0.03f);
            }
        foreach (float x in new[] { -5.4f, 6.2f })
            for (int k = 0; k < 2; k++) Bar(P(x, s - 0.1f + k * 2.1f, 1f), P(x, s + wide + 0.1f - k * 2.1f, 4.6f), 0.03f, rust, 5);
    }

    /// <summary>North street: a signal gantry between N2's roof and B1's. Swing onto its catwalk, run along it, swing off.</summary>
    static void SwingGantry()
    {
        const float x0 = 41f, x1 = 45f, y = 11f, half = 4f, wide = 2f, mid = (x0 + x1) * 0.5f;
        // Bars 3 m out from either roof and from the ends of the catwalk
        RE4Bar.Create(P(x0, -7f, 13f), P(x1, -7f, 13f), 0f);
        RE4Bar.Create(P(x0, 7f, 14f), P(x1, 7f, 14f), 0f);
        Gangway(P(mid, -half, y), P(mid, half, y), wide);
        foreach (float x in new[] { x0 - 0.15f, x1 + 0.15f })
        {
            foreach (float s in new[] { -3.2f, 3.2f })
            {
                RE4Kit.Tube(P(x, s, 0f), P(x, s, 14.4f), 0.075f, tube, 8);
                RE4Pipe.Add(P(x, s, 0.4f), P(x, s, 14.4f), 0.1f);
                RE4Kit.Box(P(x, s, 0.2f), new Vector3(0.6f, 0.4f, 0.6f), Quaternion.identity, RE4Buildings.Stone, 1.5f, true, RE4Kit.Side.None, 0.04f);
                RE4Kit.Solid(P(x, s, 5.5f), new Vector3(0.2f, 11f, 0.2f), Quaternion.identity, tube);
            }
            // Lattice down each side, tied to the bars' poles at both ends
            Bar(P(x, -7f, 12.7f), P(x, 7f, 13.7f), 0.045f, tube);
            Bar(P(x, -3.2f, y - 0.2f), P(x, 3.2f, y - 0.2f), 0.045f, tube);
            for (int k = 0; k < 4; k++) RE4Kit.Tube(P(x, -3.2f + k * 1.6f, k % 2 == 0 ? y - 0.2f : 13.2f), P(x, -1.6f + k * 1.6f, k % 2 == 0 ? 13.2f : y - 0.2f), 0.025f, tube, 5);
            Bar(P(x, -3.2f, 1f), P(x, 3.2f, 6f), 0.03f, tube, 5);
            Bar(P(x, 3.2f, 6f), P(x, -3.2f, y - 0.4f), 0.03f, tube, 5);
        }
        foreach (float s in new[] { -3.2f, 0f, 3.2f }) Bar(P(x0 - 0.15f, s, y - 0.2f), P(x1 + 0.15f, s, y - 0.2f), 0.06f, tube, 8);
        // Dead traffic lights under it
        foreach (float x in new[] { x0 + 0.6f, x1 - 0.6f })
        {
            RE4Kit.Tube(P(x, 0f, y - 0.2f), P(x, 0f, 9.2f), 0.03f, tube, 6);
            RE4Kit.Box(P(x, 0f, 8.7f), new Vector3(0.32f, 0.95f, 0.28f), Quaternion.identity, dark, 1f, true, RE4Kit.Side.None, 0.03f);
            for (int k = 0; k < 3; k++)
                RE4Kit.Tube(P(x, -0.15f, 9f - k * 0.3f), P(x, -0.24f, 9f - k * 0.3f), 0.1f, k == 0 ? cloth3 : k == 1 ? yellow : netting, 10);
        }
    }

    /// <summary>East street: a pipe bridge from the warehouse roof to E2, with a valve to vault and a pipe to slide under.</summary>
    static void PipeBridge()
    {
        const float s = 40f, wide = 1.7f, xa = 114.8f, xb = 135.4f, ya = 10.05f, yb = 8.05f;
        float Y(float x) => Mathf.Lerp(ya, yb, (x - xa) / (xb - xa));
        Gangway(P(xa, s + wide * 0.5f, ya), P(xb, s + wide * 0.5f, yb), wide);
        foreach (var (ds, r, m) in new[] { (0.3f, 0.2f, galv), (0.85f, 0.26f, rust), (1.4f, 0.16f, tube) })
        {
            RE4Kit.Tube(P(xa - 0.3f, s + ds, ya - 0.6f), P(xb + 0.3f, s + ds, yb - 0.6f), r, m, 10);
            for (float x = xa + 3f; x < xb; x += 4f) RE4Kit.Tube(P(x - 0.05f, s + ds, Y(x) - 0.6f), P(x + 0.05f, s + ds, Y(x) - 0.6f), r + 0.05f, m, 10);
        }
        foreach (float x in new[] { 120.4f, 129.6f })
        {
            foreach (float ds in new[] { 0.1f, wide - 0.1f })
            {
                float lean = ds < 1f ? -0.5f : 0.5f;
                Bar(P(x, s + ds + lean, 0f), P(x, s + ds, Y(x) - 0.3f), 0.09f, rust, 8);
                RE4Kit.Box(x - 0.3f, s + ds + lean - 0.3f, 0.6f, 0.6f, 0.4f, RE4Buildings.Stone, 0f, 1.5f, true, true, RE4Kit.Side.None, 0.04f);
            }
            for (int k = 0; k < 3; k++)
            {
                float y0 = 0.8f + k * 2.4f, w0 = 0.5f - 0.13f * k, w1 = 0.5f - 0.13f * (k + 1);
                Bar(P(x, s - w0, y0), P(x, s + wide + w1, y0 + 2.3f), 0.03f, rust, 5);
                Bar(P(x, s + wide + w0, y0), P(x, s - w1, y0 + 2.3f), 0.03f, rust, 5);
            }
        }
        // Valve chest across the walkway: vault it
        const float vx = 121.6f;
        float vy = Y(vx + 0.35f);
        RE4Kit.Box(vx, s + 0.1f, 0.7f, wide - 0.2f, 0.9f, galv, vy - 0.02f, 1.5f, true, true, RE4Kit.Side.None, 0.03f);
        foreach (float ds in new[] { 0.55f, 1.15f })
        {
            RE4Kit.Tube(P(vx + 0.35f, s + ds, vy + 0.88f), P(vx + 0.35f, s + ds, vy + 0.95f), 0.03f, dark, 6);
            RE4Kit.Tube(P(vx + 0.35f, s + ds, vy + 0.94f), P(vx + 0.35f, s + ds, vy + 0.965f), 0.17f, cloth3, 12);
        }
        // Pipe over the walkway: slide under it
        const float px = 128.2f;
        float py = Y(px) + 1.72f;
        RE4Kit.Solid(P(px, s + wide * 0.5f, py + 0.35f), new Vector3(0.5f, 0.7f, wide), Quaternion.identity, rust);
        RE4Kit.Tube(P(px, s - 0.1f, py + 0.26f), P(px, s + wide + 0.1f, py + 0.26f), 0.26f, rust, 12);
        foreach (float ds in new[] { -0.1f, wide + 0.1f })
        {
            RE4Kit.Tube(P(px, s + ds, py + 0.26f), P(px, s + ds, py - 1.9f), 0.26f, rust, 12);
            RE4Kit.Ball(P(px, s + ds, py + 0.26f), 0.27f, rust, 12);
        }
        for (float ds = 0.1f; ds < wide - 0.2f; ds += 0.5f) RE4Kit.Tube(P(px, s + ds, py + 0.26f), P(px, s + ds + 0.25f, py + 0.26f), 0.268f, yellow, 12, false, false);
    }

    /// <summary>
    /// Canal Road: a pedestrian overpass from shop E3's roof to the side street between S2 and S3, stairs down at each end.
    /// </summary>
    static void Overpass()
    {
        const float x = 47.4f, wide = 2.2f, y = 5.05f, s0 = 79.8f, s1 = 102f;
        Gangway(P(x + wide * 0.5f, s0, y), P(x + wide * 0.5f, 91f, y + 0.25f), wide);
        Gangway(P(x + wide * 0.5f, 91f, y + 0.25f), P(x + wide * 0.5f, s1, y), wide);
        Gangway(P(x + wide * 0.5f, s1 + 7.4f, 0.04f), P(x + wide * 0.5f, s1 - 0.04f, y), wide);         // down into the side street
        Gangway(P(x + wide + 7.5f, 81.15f, 0.17f), P(x + wide - 0.1f, 81.15f, y), 1.3f);                  // down along the pavement
        foreach (float s in new[] { 82.7f, 98.4f, 101.9f })
            foreach (float px in new[] { x + 0.15f, x + wide - 0.4f })
            {
                RE4Kit.Box(px, s, 0.25f, 0.25f, y - 0.25f, steel, 0f, 1.5f, true, true, RE4Kit.Side.None, 0.02f);
                RE4Kit.Box(px - 0.12f, s - 0.12f, 0.49f, 0.49f, 0.2f, RE4Buildings.Stone, 0f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
                RE4Kit.Beam(P(px + 0.12f, s + 0.1f, y - 1.3f), P(px + 0.12f, s + 1.3f, y - 0.25f), 0.08f, 0.1f, steel);
                RE4Kit.Beam(P(px + 0.12f, s + 0.1f, y - 1.3f), P(px + 0.12f, s - 1.1f, y - 0.25f), 0.08f, 0.1f, steel);
            }
        foreach (float px in new[] { x - 0.02f, x + wide - 0.08f })      // deep edge beams
        {
            RE4Kit.Beam(P(px + 0.05f, s0 + 0.2f, y - 0.32f), P(px + 0.05f, 91f, y - 0.07f), 0.1f, 0.34f, steel);
            RE4Kit.Beam(P(px + 0.05f, 91f, y - 0.07f), P(px + 0.05f, s1, y - 0.32f), 0.1f, 0.34f, steel);
        }
        // Height sign for the traffic that isn't coming
        RE4Kit.Panel(P(x + wide + 0.04f, 88f, y - 0.1f), Vector3.right, 1.2f, 0.36f, yellow);
        RE4Kit.Panel(P(x - 0.04f, 94f, y - 0.1f), Vector3.left, 1.2f, 0.36f, yellow);
    }
}
