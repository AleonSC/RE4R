using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The city beyond the outer ring, out to the quarantine wall: streets that bend, fork and circle instead of running square.
/// <para>
/// Clockwise from the north-west corner: Kings Circus (a roundabout), Harrow Crescent (a curved terrace round a green),
/// Needle Corner (two wedge-shaped buildings where an avenue comes in at 45°), Lantern Wharf (a drained canal, 2.8 m deep,
/// with bridges over it), the gasworks, Viaduct Row (a railway on arches winding through the south side), Beacon Park (a
/// hill) and the Old Lanes (crooked alleys round a market square). RE4DistrictSights builds what isn't a house.
/// </para>
/// <para>
/// Buildings here are any shape with corners (<see cref="House"/>), or a building from the ring set down at an angle
/// (<see cref="Turned"/>).
/// </para>
/// </summary>
public static partial class RE4CityBlock
{
    static Material stucco, ochre, coral, duck, sage, cream, soot, wine, sandstone, grass, gold;

    static void DistrictMaterials()
    {
        Material Render(float r, float g, float b) => RE4Buildings.Wall(RE4Buildings.Plaster, new Color(r, g, b));
        Material Bricks(float r, float g, float b) => RE4Buildings.Wall(RE4Buildings.Brick, new Color(r, g, b));
        stucco = Render(0.84f, 0.83f, 0.79f);
        cream = Render(0.80f, 0.74f, 0.60f);
        ochre = Render(0.76f, 0.62f, 0.42f);
        coral = Render(0.72f, 0.52f, 0.43f);
        duck = Render(0.50f, 0.60f, 0.62f);
        sage = Render(0.58f, 0.61f, 0.51f);
        sandstone = Render(0.72f, 0.64f, 0.50f);
        soot = Bricks(0.36f, 0.33f, 0.31f);
        wine = Bricks(0.60f, 0.49f, 0.43f);
        grass = RE4Streets.Textured(RE4Streets.Dirt.mainTexture, new Color(0.42f, 0.55f, 0.26f), 0.1f);
        gold = Prims.Lit(new Color(0.72f, 0.55f, 0.22f));
        RE4Streets.SetGloss(gold, 0.75f);
        Sfx.SetSurface(Sfx.Surface.Gravel, grass);
    }

    // ------------------------------------------------------------------ Building at an angle

    static readonly List<GameObject> made = new List<GameObject>();

    /// <summary>
    /// Whatever <paramref name="build"/> builds round plan (0, 0) is set down at (x, s) instead, turned <paramref name="deg"/>
    /// clockwise seen from above: what's drawn, what's solid, and every pipe, bar, zipline and way in.
    /// </summary>
    static void Turned(float x, float s, float deg, System.Action build)
    {
        var scene = SceneManager.GetActiveScene();
        int objects = scene.rootCount, pipes = RE4Pipe.All.Count, ways = RE4Opening.All.Count;
        Vector3 from = P(0f, 0f), to = P(x, s);
        var q = Quaternion.Euler(0f, deg, 0f);
        Vector3 Put(Vector3 p) => to + q * (p - from);

        RE4Kit.Turned(from, to, q, () => RE4Buildings.OwnWalls(build));
        RE4Pipe.Move(pipes, Put, q);
        RE4Opening.Move(ways, Put, q);
        scene.GetRootGameObjects(made);
        for (int i = objects; i < made.Count; i++)
        {
            var go = made[i];
            if (go.GetComponent<RE4Target>()) continue;          // (already where it should be: see Interior)
            go.transform.SetPositionAndRotation(Put(go.transform.position), q * go.transform.rotation);
            if (go.TryGetComponent<RE4Perch>(out var perch)) perch.Top = Put(perch.Top);
            if (go.TryGetComponent<RE4Bar>(out var bar)) { bar.A = Put(bar.A); bar.B = Put(bar.B); }
            if (go.TryGetComponent<RE4Zipline>(out var zip)) { zip.A = Put(zip.A); zip.B = Put(zip.B); }
        }
        made.Clear();
    }

    static float Bearing(Vector2 along) => Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
    static Vector2 OnCircle(Vector2 c, float r, float deg) => c + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;

    // ------------------------------------------------------------------ Houses

    /// <summary>Roofs links land on: nothing stands within r of these (plan x, s, r).</summary>
    static readonly List<Vector3> keepClear = new List<Vector3>();

    static int houses;
    /// <summary>How far the pavement comes out from a house.</summary>
    static float kerbOut = 2f;

    /// <summary>Plan corners of everything <see cref="House"/> has built, for whoever wants to know where there's room.</summary>
    internal static readonly List<(string id, Vector2[] at, float h)> Lots = new List<(string, Vector2[], float)>();

    /// <summary>
    /// A solid building of any outward-bulging shape: <paramref name="at"/> gives its corners in plan (x, s, x, s, …), going
    /// round either way. One letter in <paramref name="sides"/> for the side after each corner:
    /// S shops, H a front door, W windows, E a fire escape (all four onto a pavement), B the back, N up against a neighbour.
    /// </summary>
    static void House(string id, float h, Material m, string sides, params float[] at)
    {
        int n = at.Length / 2, seed = houses++;
        var p = new Vector2[n];
        for (int i = 0; i < n; i++) p[i] = new Vector2(at[i * 2], at[i * 2 + 1]);
        float area = 0f;
        for (int i = 0; i < n; i++) area += p[i].x * p[(i + 1) % n].y - p[(i + 1) % n].x * p[i].y;
        if (area > 0f)                                            // the outside has to be on the right, going round
        {
            var q = new Vector2[n];
            var k = new char[n];
            for (int i = 0; i < n; i++) { q[i] = p[n - 1 - i]; k[i] = sides[(2 * n - 2 - i) % n]; }
            p = q;
            sides = new string(k);
        }
        Lots.Add((id, p, h));

        Vector2[] World(Vector2[] c) { var o = new Vector2[n]; for (int i = 0; i < n; i++) o[i] = new Vector2(c[i].x - p[0].x, p[0].y - c[i].y); return o; }
        Vector3 foot = P(p[0].x, p[0].y);
        RE4Kit.SolidPrism(foot, foot + Vector3.up * h, Vector3.right, Vector3.forward, m, World(p)).name = "CityBlock";
        RE4Kit.Ground(h + 0.004f, RE4Buildings.RoofMat, 4f, p);

        // Pavement: the same shape, two metres out along the sides on a street
        var pave = new Vector2[n];
        bool paved = false;
        for (int i = 0; i < n; i++)
        {
            int b = (i + n - 1) % n;
            Vector2 d0 = (p[i] - p[b]).normalized, d1 = (p[(i + 1) % n] - p[i]).normalized;
            Vector2 o0 = new Vector2(-d0.y, d0.x) * (Street(sides[b]) ? kerbOut : 0f), o1 = new Vector2(-d1.y, d1.x) * (Street(sides[i]) ? kerbOut : 0f);
            paved |= Street(sides[i]);
            float cross = d0.x * d1.y - d0.y * d1.x;
            Vector2 gap = p[i] + o1 - (p[i] + o0);
            Vector2 c = Mathf.Abs(cross) < 0.05f ? p[i] + (o0.sqrMagnitude > o1.sqrMagnitude ? o0 : o1) : p[i] + o0 + d0 * ((gap.x * d1.y - gap.y * d1.x) / cross);
            Vector2 off = c - p[i];
            pave[i] = off.magnitude > 3.6f ? p[i] + off.normalized * 3.6f : c;
        }
        if (paved)
        {
            RE4Kit.SolidPrism(foot, foot + Vector3.up * 0.15f, Vector3.right, Vector3.forward, RE4Streets.Paving, World(pave)).name = "Sidewalk";
            RE4Kit.Ground(0.15f, RE4Streets.Paving, 2.4f, pave);
        }

        int front = 0;
        float best = -1f;
        for (int i = 0; i < n; i++)
        {
            float l = (p[(i + 1) % n] - p[i]).magnitude * (sides[i] == 'S' || sides[i] == 'H' ? 2f : Street(sides[i]) ? 1.5f : 1f);
            if (l > best) { best = l; front = i; }
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Vector2 a = p[i], run = p[j] - a, d = run.normalized;
            float len = run.magnitude;
            char kind = sides[i];
            Vector2 k0 = pave[i] - a, k1 = pave[j] - a;
            bool named = i == front;
            var here = p;
            Turned(a.x, a.y, Bearing(run), () =>
            {
                BreaksIn(a, d, len);
                Front(kind, len, h, m, seed, named ? id : null);
                if (!Street(kind)) return;
                float u0 = Vector2.Dot(k0, d), u1 = Vector2.Dot(k1, d);
                RE4Kit.Box(u0, kerbOut - 0.25f, u1 - u0, 0.27f, 0.165f, RE4Streets.KerbStone, 0f, 1f, false, false);
                RE4Kit.Box(u0, kerbOut + 0.02f, u1 - u0, 0.4f, 0.008f, RE4Streets.GutterStone, 0.02f, 1f, false, false);
                if (named && len > 9f) RE4Streets.Lamp(len * (seed % 2 == 0 ? 0.28f : 0.72f), Mathf.Min(1.5f, kerbOut - 0.35f), 0f, 1f);
            });
            Vector2 before = (a - p[(i + n - 1) % n]).normalized;
            if (kind == 'N' || sides[(i + n - 1) % n] == 'N' ? Street(kind) || Street(sides[(i + n - 1) % n]) : Vector2.Dot(before, d) < 0.995f)
                RE4Buildings.Pier(P(a.x, a.y), h, h >= 7f && (Street(kind) || Street(sides[(i + n - 1) % n])));
        }
        Vector2 f0 = p[front], fd = (p[(front + 1) % n] - f0).normalized;
        var local = new Vector2[n];
        for (int i = 0; i < n; i++) { Vector2 v = p[i] - f0; local[i] = new Vector2(Vector2.Dot(v, fd), v.y * fd.x - v.x * fd.y); }
        Turned(f0.x, f0.y, Bearing(fd), () => Clutter(local, h, m, seed, f0, fd));
    }

    /// <summary>Which parts of the parapet along this side of a house a bridge or a zipline comes over: they're broken down.</summary>
    static void BreaksIn(Vector2 a, Vector2 d, float len)
    {
        breaks.Clear();
        foreach (var c in keepClear)
        {
            Vector2 v = new Vector2(c.x, c.y) - a;
            float along = Vector2.Dot(v, d);
            if (Mathf.Abs(v.y * d.x - v.x * d.y) < 1.2f && along > 0.5f && along < len - 0.5f) breaks.Add((along, -0.14f, 1.1f));
        }
    }

    static bool Street(char side) => side == 'S' || side == 'H' || side == 'W' || side == 'E';

    /// <summary>One side of a house, from plan (0, 0) to (len, 0) with the street to the south.</summary>
    static void Front(char kind, float len, float h, Material m, int seed, string id)
    {
        bool street = Street(kind);
        RE4Buildings.SideWall(len, h, m, seed, kind != 'N', kind != 'N' && len > 2f, kind == 'N' ? RE4Buildings.Cornice.None : h < 5f ? RE4Buildings.Cornice.Thin : RE4Buildings.Cornice.Full);
        int floors = Mathf.Max(1, Mathf.FloorToInt((h - 1f) / 3f));
        if (kind == 'B')
        {
            if (len > 4.5f) RE4Buildings.BackWindows(true, 0f, false, 0f, len, h, ground: true, storey: 3f, sill: 1.1f);
            if (len > 6f) RE4Buildings.Drainpipe(true, 0f, false, 0.7f, h);
        }
        if (!street) return;

        bool shop = kind == 'S' && len > 7.5f, escape = kind == 'E' && len > 8f;
        float sign = 0.75f;
        if (shop)
        {
            RE4Buildings.Door(true, 0f, false, 0.8f);
            int bays = Mathf.Max(1, Mathf.FloorToInt((len - 3.8f + 1.8f) / 7f));
            float bay = Mathf.Min(5.2f, len - 4.2f);
            for (int k = 0; k < bays; k++)
            {
                RE4Buildings.Shopfront(true, 0f, false, 2.8f + k * 7f, bay, 0.15f, 2.5f);
                RE4Buildings.AwningOn(true, 0f, false, 2.7f + k * 7f, bay + 0.2f, 1.3f, 2.72f);
            }
            RE4Buildings.Sign(true, 0f, false, 2.8f, Mathf.Min(10f, len - 4f), 3.2f, 4 + shopSign++);
            sign = 2.8f + bay + 0.1f;
        }
        else if (kind == 'H' && len > 4f) { RE4Buildings.Door(true, 0f, false, 0.8f); sign = 3.65f; }
        if (escape) sign = len - 2.6f;
        if (len > 6f) RE4Buildings.Drainpipe(true, 0f, false, len - 0.75f, h);
        if (len > 4.4f) RE4Buildings.WindowRows(true, 0f, false, 0.2f, len - 0.4f, floors, shop ? 1 : 0, balconies: escape ? 0f : 0.22f);
        if (id != null && sign + 1.7f < len) RE4Plaques.Place(id, true, 0f, false, sign, 1.35f);
        Parapet(0.3f, -0.29f, len - 0.6f, 0.3f, m, h);
        if (!escape) return;
        int steps = Mathf.CeilToInt(h / 2.2f);
        for (int i = 0; i < steps && 1.5f * i + 2.5f < len; i++) FireEscapeStep(1.5f * (steps - 1 - i) + 0.6f, 0f, Mathf.Min(2.2f * (i + 1), h), 0f, 1f, 1f, 0f);
    }

    /// <summary>
    /// What stands on a house's roof, square to its front (which runs along s = 0, the roof behind it): huts, ducts to vault
    /// and slide under, vents, tanks, aerials. The two metres along the front stay clear to run along.
    /// </summary>
    static void Clutter(Vector2[] roof, float h, Material m, int seed, Vector2 origin, Vector2 along)
    {
        var rng = new System.Random(4000 + seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Vector2 lo = roof[0], hi = roof[0];
        foreach (var c in roof) { lo = Vector2.Min(lo, c); hi = Vector2.Max(hi, c); }
        var taken = new List<Rect>();
        bool Inside(Vector2 c)
        {
            for (int i = 0; i < roof.Length; i++)
            {
                Vector2 a = roof[i], e = (roof[(i + 1) % roof.Length] - a).normalized;
                if (Vector2.Dot(c - a, new Vector2(-e.y, e.x)) > -0.5f) return false;
            }
            return true;
        }
        void Try(float w, float d, System.Action<float, float> put)
        {
            for (int k = 0; k < 14; k++)
            {
                float x = R(lo.x + 0.5f, hi.x - w - 0.5f), s = R(lo.y + 0.5f, -2.4f - d);
                if (hi.x - lo.x < w + 1f || -2.4f - d < lo.y + 0.5f) return;
                if (!Inside(new Vector2(x, s)) || !Inside(new Vector2(x + w, s)) || !Inside(new Vector2(x, s + d)) || !Inside(new Vector2(x + w, s + d))) continue;
                var spot = new Rect(x - 1.2f, s - 1.2f, w + 2.4f, d + 2.4f);
                bool free = true;
                foreach (var t in taken) free &= !t.Overlaps(spot);
                foreach (var c in keepClear)
                {
                    Vector2 v = new Vector2(c.x, c.y) - origin, q = new Vector2(Vector2.Dot(v, along), v.y * along.x - v.x * along.y);
                    free &= q.x < x - c.z || q.x > x + w + c.z || q.y < s - c.z || q.y > s + d + c.z;
                }
                if (!free) continue;
                taken.Add(new Rect(x, s, w, d));
                put(x, s);
                return;
            }
        }
        float size = (hi.x - lo.x) * (hi.y - lo.y);
        if (h > 5f && size > 110f) Try(3f, 2.4f, (x, s) => StairHead(x, s, 3f, 2.4f, h, m, true));
        if (h >= 12f && size > 150f) Try(2.5f, 2.5f, (x, s) => WaterTank(x, s, 2.5f, 2.5f, h + 0.6f, 0.6f));
        if (size > 90f) Try(4.4f, 0.7f, (x, s) => Hurdle(new Strip(true, x, s), 0f, 0f, 4.4f, h));
        if (size > 200f) Try(0.7f, 5f, (x, s) => Duct(new Strip(false, x, s), 0f, 0f, 5f, h, seed % 2 == 0 ? 0.2f : 1.35f));
        Try(2f, 1.5f, (x, s) => AcUnit(x, s, h));
        Try(1f, 1f, (x, s) => RoofVent(x, s, h));
        if (seed % 3 == 0 && size > 130f) Try(5f, 1.2f, (x, s) => WashingLine(new Strip(true, x, s), 0f, 0.6f, 5f, h, seed));
        if (seed % 3 == 1 && size > 130f) Try(5.4f, 1.7f, (x, s) => SolarRow(new Strip(true, x, s), 0f, 0f, 3, h));
        if (seed % 2 == 0) Try(2.2f, 0.8f, (x, s) => Chimney(x, s, h, m, true, 2 + seed % 3));
        if (seed % 2 == 1) Try(0.6f, 0.6f, (x, s) => Aerial(x + 0.3f, s + 0.3f, h, 2.2f + 0.2f * (seed % 5), 37f * seed));
        else Try(0.8f, 0.8f, (x, s) => Dish(x + 0.4f, s + 0.4f, h, 53f * seed));
    }

    /// <summary>
    /// A building like the ring's that you can go into (at least 18 m long and 14 deep): its front runs from (x, s) for
    /// <paramref name="len"/> metres at <paramref name="deg"/>, the street on its right-hand side going that way.
    /// </summary>
    static void Hall(string id, float x, float s, float deg, float len, float h, Material m, float deep = 14f)
    {
        var a = new Vector2(x, s);
        Vector2 d = OnCircle(Vector2.zero, 1f, deg), o = new Vector2(-d.y, d.x);
        Lots.Add((id, new[] { a, a + d * len, a + d * len - o * deep, a - o * deep }, h));
        int seed = houses++;
        Turned(x, s, deg, () =>
        {
            BreaksIn(a, d, len);
            RingBuilding(0f, -deep, len, deep, h, m, Side.South, false, true);
            var b = ring[ring.Count - 1];
            ring.RemoveAt(ring.Count - 1);
            RingRoof(b, seed);
            RE4Plaques.Place(id, true, 0f, false, len * 0.5f - 3.75f, 1.35f);
            RE4Streets.Lamp(len * 0.5f + 1.9f, 1.5f, 0f, 1f);
        });
    }

    // ------------------------------------------------------------------ The districts

    static readonly Vector2 Circus = new Vector2(-58f, -58f), Green = new Vector2(62.5f, -36f), Hill = new Vector2(-62f, 146f), Gas = new Vector2(187f, 145f);

    static void BuildDistricts()
    {
        Lots.Clear();
        keepClear.Clear();
        houses = 100;
        DistrictMaterials();
        foreach (var l in Links)
        {
            float r = l.kind == 'Z' ? 1.9f : 1.3f;
            keepClear.Add(new Vector3(l.x0, l.s0, r));
            keepClear.Add(new Vector3(l.x1, l.s1, r));
        }

        BuildCircus();
        BuildCrescent();
        BuildNeedle();
        BuildWharf();
        BuildViaductRow();
        BuildOldLanes();
        BuildSights();
    }

    /// <summary>North-west corner: seven buildings round a circle, three streets out of it.</summary>
    static void BuildCircus()
    {
        Material[] mats = { sandstone, stucco, cream, sandstone, stucco };
        float[] hs = { 13f, 10f, 16f, 10f, 13f };
        const float a0 = 103f, step = 48.8f;
        for (int k = 0; k < 5; k++)
        {
            float a = a0 + k * step, b = a + step;
            Vector2 p = OnCircle(Circus, 16f, a), q = OnCircle(Circus, 16f, b), u = OnCircle(Circus, 27f, b), v = OnCircle(Circus, 27f, a);
            House("K" + (k + 1), hs[k], mats[k], (k == 2 ? "E" : k % 2 == 0 ? "S" : "H") + (k < 4 ? "N" : "W") + "B" + (k > 0 ? "N" : "W"), p.x, p.y, q.x, q.y, u.x, u.y, v.x, v.y);
        }
        // Either side of the street in from the ring's corner
        House("K6", 12f, wine, "SWWWH", -42.4f, -54.4f, -24f, -54.4f, -24f, -36f, -30.9f, -36f, -44.4f, -49.5f);
        House("K7", 9f, ochre, "HWWWS", -54.4f, -42.4f, -54.4f, -24f, -36f, -24f, -36f, -30.9f, -49.5f, -44.4f);
    }

    /// <summary>North: a curved white terrace round a green, a mews behind it, and plainer streets either side.</summary>
    static void BuildCrescent()
    {
        float[] hs = { 9f, 10f, 10f, 12f, 12f, 10f, 10f, 9f };
        for (int k = 0; k < 8; k++)
        {
            float a = -180f + k * 21f + (k >= 4 ? 12f : 0f), b = a + 21f;
            Vector2 p = OnCircle(Green, 27f, a), q = OnCircle(Green, 27f, b), u = OnCircle(Green, 38.5f, b), v = OnCircle(Green, 38.5f, a);
            bool last = k == 3 || k == 7, first = k == 0 || k == 4;
            House("H" + (k + 1), hs[k], k % 3 == 1 ? cream : stucco, "H" + (last ? "B" : "N") + "B" + (first ? "B" : "N"), p.x, p.y, q.x, q.y, u.x, u.y, v.x, v.y);
        }
        // West of it
        Hall("H9", -18f, -34f, 0f, 20f, 9f, wine);
        House("H10", 7f, sage, "SWHB", 6f, -34f, 18f, -34f, 15f, -50f, 6f, -50f);
        House("H11", 11f, soot, "SNBW", -27f, -65f, -11f, -65f, -11f, -84f, -27f, -84f);
        House("H12", 8f, coral, "HWBN", -11f, -65f, 4f, -65f, 6f, -84f, -11f, -84f);
        House("H13", 14f, mid2, "SWBW", 10f, -65f, 23f, -67f, 31f, -84f, 10f, -84f);
        // The mews: lock-ups against the wall
        for (int k = 0; k < 4; k++) Lockup(38f + k * 13f + (k > 1 ? 1f : 0f), -85.3f, 9.6f, 4.6f, 3.3f, k);
        // East of it
        House("H14", 8f, ochre, "SBHW", 107f, -34f, 121f, -34f, 121f, -50f, 110f, -50f);
        Hall("H15", 125f, -34f, 0f, 18f, 12f, soot);
        House("H16", 12f, cream, "WNBB", 101f, -67f, 116f, -63f, 116f, -84f, 93f, -84f);
        House("H17", 9f, wine, "SNBN", 116f, -63f, 133f, -62f, 133f, -84f, 116f, -84f);
        House("H18", 15f, sandstone, "EWBN", 133f, -62f, 147f, -62f, 147f, -84f, 133f, -84f);
    }

    /// <summary>North-east corner: an avenue at 45° cuts the blocks to points.</summary>
    static void BuildNeedle()
    {
        House("N1", 18f, sandstone, "WSHW", 146f, -34f, 150.5f, -34f, 172f, -55.5f, 146f, -55.5f);
        House("N2", 11f, wine, "HSBBW", 154f, -62f, 178.5f, -62f, 189f, -72.5f, 189f, -84f, 154f, -84f);
        House("N3", 14f, soot, "SHEW", 159f, -25.5f, 180f, -46.5f, 180f, -21f, 159f, -21f);
        House("N4", 9f, stucco, "SBBHW", 186f, -52.5f, 198f, -64.5f, 209.5f, -64.5f, 209.5f, -45f, 186f, -45f);
        Hall("N5", 186f, -23f, 0f, 23f, 10f, mid2);
    }

    /// <summary>East: warehouses along both quays of the canal.</summary>
    static void BuildWharf()
    {
        House("W1", 9f, soot, "SWWH", 159f, 17f, 171f, 17f, 171f, -9f, 159f, -9f);
        Hall("W2", 159f, 21f, 90f, 28f, 11f, wine);
        House("W3", 14f, soot, "HWWS", 159f, 76f, 178f, 76f, 180.5f, 61f, 159f, 61f);
        House("W4", 7f, mid2, "HWWS", 159f, 105f, 174f, 105f, 177f, 84f, 159f, 84f);
        House("W5", 12f, coral, "HWWE", 159f, 123f, 173f, 123f, 173f, 110f, 159f, 110f);
        House("W6", 10f, wine, "BHWH", 209.5f, -13f, 195f, -13f, 191.5f, 8f, 209.5f, 8f);
        House("W7", 13f, mid2, "BWSH", 209.5f, 13f, 192f, 13f, 197f, 36f, 209.5f, 36f);
        House("W8", 8f, duck, "BHSW", 209.5f, 41f, 198f, 41f, 200f, 50.5f, 209.5f, 50.5f);
        House("W9", 11f, soot, "BWSH", 209.5f, 60f, 200f, 60f, 197.5f, 82f, 209.5f, 82f);
        House("W10", 7f, cream, "BHHW", 209.5f, 88f, 196.5f, 88f, 194f, 108f, 209.5f, 108f);
        House("W11", 10f, wine, "BWSH", 209.5f, 112f, 194f, 112f, 194f, 126f, 209.5f, 126f);
    }

    /// <summary>South: the back lane, then the street that follows the viaduct round, houses squeezed between and behind.</summary>
    static void BuildViaductRow()
    {
        House("V1", 10f, wine, "SWHW", -30f, 124f, -8f, 124f, -8f, 138f, -30f, 138f);
        House("V2", 8f, sage, "SWHW", -3f, 124f, 14f, 124f, 14f, 138f, -3f, 138f);
        House("V3", 7f, soot, "HWWW", -28f, 144f, 13f, 144f, 13f, 148.2f, -28f, 157f);
        House("V4", 12f, cream, "SWHW", 21f, 124f, 45f, 124f, 45f, 141.5f, 21f, 145.5f);
        Hall("V5", 71f, 124f, 180f, 18f, 9f, mid2);
        House("V6", 14f, coral, "SWHW", 79f, 124f, 101f, 124f, 101f, 142.5f, 79f, 141f);
        House("V7", 9f, soot, "EWHW", 109f, 124f, 131f, 124f, 131f, 148.5f, 109f, 144.5f);
        House("V8", 11f, ochre, "SWHW", 137f, 124f, 154f, 124f, 154f, 138f, 137f, 138f);
        House("V9", 6f, wine, "HWHW", 137f, 143.5f, 154f, 143.5f, 154f, 153.2f, 137f, 149.8f);
        // Beyond it, backs to the wall
        House("V10", 9f, duck, "HWBW", 24f, 164f, 44f, 160.5f, 44f, 175f, 24f, 175f);
        House("V11", 13f, wine, "SWBW", 49.5f, 159.5f, 71f, 159.5f, 71f, 175f, 49.5f, 175f);
        House("V12", 8f, stucco, "SWBW", 76.5f, 159.8f, 97f, 161.5f, 97f, 175f, 76.5f, 175f);
        House("V13", 11f, soot, "HWBW", 102f, 163f, 122f, 167f, 122f, 175f, 102f, 175f);
    }

    /// <summary>West: crooked alleys round a market square, a church along one side of it.</summary>
    static void BuildOldLanes()
    {
        kerbOut = 0.8f;
        House("L1", 9f, coral, "HSWW", -56f, -19f, -34f, -19f, -34f, -1f, -57f, 2f);
        House("L2", 11f, ochre, "WSHW", -54f, 7f, -34f, 4f, -34f, 25f, -51f, 23f);
        House("L3", 7f, duck, "HSWS", -46f, 30f, -34f, 31f, -34f, 51f, -44f, 50f);
        House("L4", 12f, cream, "WEWH", -47f, 57f, -34f, 58f, -34f, 72f, -51f, 73f);
        Hall("L5", -34f, 97f, -90f, 18f, 10f, sage);
        House("L6", 8f, wine, "HSWW", -53f, 102f, -34f, 102f, -34f, 121f, -51f, 121f);
        House("L7", 7f, sage, "BHSB", -84.5f, -25f, -64f, -25f, -66f, -6f, -84.5f, -4f);
        House("L8", 10f, stucco, "WHWB", -84.5f, 1f, -65f, -1f, -61f, 18f, -84.5f, 20f);
        House("L9", 9f, ochre, "WHWB", -84.5f, 73f, -63f, 75f, -69f, 92f, -84.5f, 93f);
        House("L10", 11f, coral, "HSWB", -84.5f, 98f, -68f, 97f, -62f, 121f, -84.5f, 121f);
        kerbOut = 2f;
    }

    /// <summary>A row of lock-up garages, low enough to climb: north-west corner, w along the wall, d deep.</summary>
    static void Lockup(float x, float s, float w, float d, float h, int seed)
    {
        Solid(x, s, w, d, h, soot);
        RE4Kit.Box(x, s, w, d, h, soot, 0f, RE4Buildings.BrickTile);
        RE4Kit.Box(x - 0.15f, s - 0.1f, w + 0.3f, d + 0.35f, 0.14f, RE4Buildings.RoofMat, h, 4f, false, true, RE4Kit.Side.None, 0.02f);
        for (int k = 0; k < 3; k++)
        {
            float a = x + 0.35f + k * (w - 0.3f) / 3f, dw = (w - 0.3f) / 3f - 0.4f;
            var paint = (k + seed) % 3 == 0 ? kioskPaint : (k + seed) % 3 == 1 ? rust : barrelBlue;
            RE4Kit.Box(a, s + d, dw, 0.03f, 2.3f, paint, 0f, 1.5f, false, false);
            for (float y = 0.15f; y < 2.2f; y += 0.2f) RE4Kit.Box(a, s + d + 0.03f, dw, 0.02f, 0.05f, paint, y, 1.5f, false, false);
            RE4Kit.Box(a - 0.1f, s + d, dw + 0.2f, 0.08f, 0.14f, RE4Buildings.Stone, 2.3f, 1.5f, false, false);
        }
    }
}
