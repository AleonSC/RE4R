using UnityEngine;

/// <summary>
/// Inside the Stormglass Spire: seven rooms one above the other, wrapped round the lift, each climbed its own way.
/// <para>
/// Up from the lobby and then a hanging garden (planters, a trellis, a leap back off the wall), an archive (run up the
/// shelves, jump the aisle, a ladder), an engine hall (a pole, then hand over hand along a pipe), a turbine shaft (up one
/// wall, across to the other), a cistern (swing bars over the water), a hall of columns (leaps from one to the next) and
/// the suit workshop (racks, a parts rail, one long run up a wall).
/// </para>
/// <para>
/// The way on is a hole in the ceiling, over the north-west corner of one room and the south-east corner of the next, with a
/// landing slung under it: fall off and you end up on the floor of the room you're in. Every room has a door to its deck,
/// on the side the outside climb doesn't use.
/// </para>
/// </summary>
public static partial class RE4CityBlock
{
    /// <summary>Outer walls, and the floors between the rooms.</summary>
    const float SpWall = 0.3f, SpSlab = 0.35f;
    /// <summary>Inside faces of the walls, and the two of the lift shaft that show in the rooms (metres in from the north-west corner).</summary>
    const float In0 = SpWall, In1 = 10f - SpWall, LiftA = 5.76f, LiftB = 4.24f;
    /// <summary>The hole up into the next room, and how high the landing under it is.</summary>
    const float HoleSize = 2.3f, Landing = 9.75f;
    const float SpDoorWide = 1.6f, SpDoorHigh = 2.6f;

    /// <summary>
    /// Frame of one room: a runs east and b south from the glass shaft's north-west corner (0–10), h up from the floor.
    /// </summary>
    readonly struct Bay
    {
        public readonly int K;
        public readonly float Y;

        public Bay(int k) { K = k; Y = 8f + k * LegRise; }

        public Vector3 At(float a, float b, float h) => P(SpireX0 + a, SpireS0 + b, Y + h);

        public void Draw(float a0, float a1, float b0, float b1, float h0, float h1, Material m, float bevel = 0f, bool shadow = false, float tile = 1.5f,
                         RE4Kit.Side skip = RE4Kit.Side.None) =>
            RE4Kit.Box(SpireX0 + a0, SpireS0 + b0, a1 - a0, b1 - b0, h1 - h0, m, Y + h0, tile, false, shadow, skip, bevel);

        public GameObject Solid(float a0, float a1, float b0, float b1, float h0, float h1, Material m)
        {
            IntoWalls(ref a0, ref a1, ref b0, ref b1, h0, h1);
            var go = RE4Kit.Solid(SpireX0 + a0, SpireS0 + b0, a1 - a0, b1 - b0, h1 - h0, Y + h0, m);
            go.name = "Spire";
            return go;
        }

        /// <summary>
        /// What stands against a wall goes on into it (not through it, nor across the doorway): something that ended at the wall's
        /// face would count as thin enough to vault, and you'd come out on the far side of the wall.
        /// </summary>
        void IntoWalls(ref float a0, ref float a1, ref float b0, ref float b1, float h0, float h1)
        {
            if (h1 < 0.3f) return;
            const float skin = 0.02f;
            float near = (K < 0 ? 0.6f : In0) + 0.15f;
            int door = -1;
            float du = 0f;
            if (K >= 0 && K < Legs && h0 < SpDoorHigh) SpireDoor(K, out door, out du);
            // (where the door comes along a and b, whichever way its side is counted)
            Vector3 c = door < 0 ? Vector3.zero : new Leg(door, Y).At(du + SpDoorWide * 0.5f, 0f, 0f) - At(0f, 0f, 0f);
            bool ClearA(float p0, float p1) => p1 < c.x - SpDoorWide * 0.5f || p0 > c.x + SpDoorWide * 0.5f;
            bool ClearB(float p0, float p1) => p1 < -c.z - SpDoorWide * 0.5f || p0 > -c.z + SpDoorWide * 0.5f;
            float oa0 = a0, oa1 = a1, ob0 = b0, ob1 = b1;
            if (oa0 < near && (door != 0 || ClearB(ob0, ob1))) a0 = Mathf.Min(a0, skin);
            if (oa1 > 10f - near && (door != 2 || ClearB(ob0, ob1))) a1 = Mathf.Max(a1, 10f - skin);
            if (ob0 < near && (door != 1 || ClearA(oa0, oa1))) b0 = Mathf.Min(b0, skin);
            if (ob1 > 10f - near && (door != 3 || ClearA(oa0, oa1))) b1 = Mathf.Max(b1, 10f - skin);
        }

        public void Block(float a0, float a1, float b0, float b1, float h0, float h1, Material m, float bevel = 0.02f, float tile = 1.5f)
        {
            Draw(a0, a1, b0, b1, h0, h1, m, bevel, true, tile);
            Solid(a0, a1, b0, b1, h0, h1, m);
        }

        /// <summary>The light along a top edge at h, on the sides named: any of n, e, s, w.</summary>
        public void Edge(float a0, float a1, float b0, float b1, float h, string sides)
        {
            const float o = 0.012f, lo = 0.09f, hi = 0.035f;
            foreach (char c in sides)
                if (c == 'n') Draw(a0 + 0.04f, a1 - 0.04f, b0 - o, b0 + o, h - lo, h - hi, spEdge);
                else if (c == 's') Draw(a0 + 0.04f, a1 - 0.04f, b1 - o, b1 + o, h - lo, h - hi, spEdge);
                else if (c == 'w') Draw(a0 - o, a0 + o, b0 + 0.04f, b1 - 0.04f, h - lo, h - hi, spEdge);
                else Draw(a1 - o, a1 + o, b0 + 0.04f, b1 - 0.04f, h - lo, h - hi, spEdge);
        }

        /// <summary>Something to stand on: a body with a pearl top 12 cm thick, lit along the sides you'd come at it from.</summary>
        public void Step(float a0, float a1, float b0, float b1, float h0, float h1, Material m, string sides, float lip = 0.04f)
        {
            Solid(a0 - lip, a1 + lip, b0 - lip, b1 + lip, h1 - 0.14f, h1, spPearl);
            Draw(a0 - lip, a1 + lip, b0 - lip, b1 + lip, h1 - 0.14f, h1, spPearl, 0.02f, true);
            if (h1 - 0.14f > h0) Block(a0, a1, b0, b1, h0, h1 - 0.14f, m);
            if (h1 - h0 > 0.9f) Clad(a0, a1, b0, b1, h0, h1 - 0.14f, sides);
            Edge(a0 - lip, a1 + lip, b0 - lip, b1 + lip, h1, sides);
        }

        /// <summary>Battens up a body's open sides, with a foot and a seam or two across them.</summary>
        void Clad(float a0, float a1, float b0, float b1, float h0, float h1, string sides)
        {
            const float o = 0.02f, w = 0.03f;
            var bay = this;
            foreach (char c in sides)
            {
                bool alongA = c == 'n' || c == 's';
                float p0 = alongA ? a0 : b0, p1 = alongA ? a1 : b1, f = c == 'n' ? b0 - o : c == 's' ? b1 : c == 'w' ? a0 - o : a1;
                void Strip(float q0, float q1, float y0, float y1, Material m)
                {
                    if (alongA) bay.Draw(q0, q1, f, f + o, y0, y1, m); else bay.Draw(f, f + o, q0, q1, y0, y1, m);
                }
                int n = Mathf.Max(1, Mathf.RoundToInt((p1 - p0) / 0.62f));
                for (int i = 0; i <= n; i++) { float q = Mathf.Lerp(p0, p1 - w, i / (float)n); Strip(q, q + w, h0, h1, spSteel); }
                Strip(p0, p1, h0, h0 + 0.09f, spSteel);
                for (float y = h0 + 0.95f; y < h1 - 0.4f; y += 0.95f) Strip(p0, p1, y, y + 0.025f, spSteel);
            }
        }

        /// <summary>
        /// Something for your fingers along a wall (n, e, s or w; or any other face at <paramref name="face"/>, seen from the
        /// room), from p0 to p1 along it, its top at h.
        /// </summary>
        public void Grip(char wall, float p0, float p1, float h, float face = float.NaN)
        {
            const float d = 0.16f, t = 0.16f;
            if (float.IsNaN(face)) face = wall == 'n' || wall == 'w' ? In0 : In1;
            float f0 = wall == 'n' || wall == 'w' ? face : face - d, f1 = f0 + d;
            if (wall == 'n' || wall == 's') { Block(p0, p1, f0, f1, h - t, h, spPearl); Edge(p0, p1, f0, f1, h, wall == 'n' ? "s" : "n"); }
            else { Block(f0, f1, p0, p1, h - t, h, spPearl); Edge(f0, f1, p0, p1, h, wall == 'w' ? "e" : "w"); }
        }

        /// <summary>Something soft to fall on.</summary>
        public void Soft(float a0, float a1, float b0, float b1, float h0, float h1, Material m)
        {
            var go = Solid(a0, a1, b0, b1, h0, h1, m);
            go.AddComponent<RE4Soft>();
        }

        /// <summary>A pole (or level bar) to climb.</summary>
        public void Bar(float a0, float b0, float h0, float a1, float b1, float h1, float r, Material m) =>
            RE4CityBlock.Bar(At(a0, b0, h0), At(a1, b1, h1), r, m, 10);

        /// <summary>A ladder on a wall, climbed from the <paramref name="outward"/> side.</summary>
        public void Ladder(float a, float b, float h0, float h1, Vector3 outward, Material m)
        {
            Vector3 lo = At(a, b, h0), hi = At(a, b, h1), side = Vector3.Cross(Vector3.up, outward) * 0.23f;
            foreach (float k in new[] { -1f, 1f }) RE4Kit.Tube(lo + side * k, hi + side * k, 0.026f, m, 7);
            for (float y = 0.2f; y < h1 - h0; y += 0.31f) RE4Kit.Tube(lo - side + Vector3.up * y, lo + side + Vector3.up * y, 0.017f, spEdge, 5, true, false);
            RE4Pipe.AddLadder(lo, hi, 0.46f, outward);
        }

        /// <summary>A bar to swing on, along b (or along a), hung from the ceiling.</summary>
        public void Swing(float a0, float b0, float a1, float b1, float h)
        {
            Vector3 a = At(a0, b0, h), b = At(a1, b1, h), d = (b - a).normalized * 0.12f;
            var bar = new GameObject("SwingBar").AddComponent<RE4Bar>();
            bar.A = a;
            bar.B = b;
            RE4Kit.Tube(a - d, b + d, 0.035f, spPearl, 10);
            foreach (var e in new[] { a - d, b + d })
            {
                RE4Kit.Ball(e, 0.07f, spEdge, 10, false);
                RE4Kit.Tube(e, new Vector3(e.x, Y + LegRise - SpSlab, e.z), 0.022f, spDark, 6);
            }
        }
    }

    // ------------------------------------------------------------------ Holes, doors, walls

    /// <summary>The hole in floor k: north-west corner for even ones, south-east for odd.</summary>
    static void SpireHole(int k, out float a0, out float a1, out float b0, out float b1)
    {
        bool nw = (k & 1) == 0;
        a0 = b0 = nw ? In0 : In1 - HoleSize;
        a1 = b1 = nw ? In0 + HoleSize : In1;
        if (k == 0) a0 = b0 = 0.6f;         // (the lobby's walls are thicker)
    }

    /// <summary>The side of hole k you climb out over: n, e, s or w. The others that aren't walls have a rail.</summary>
    static char SpireExit(int k) => k == 0 ? 's' : k == 5 ? 'n' : (k & 1) == 0 ? 'e' : 'w';

    /// <summary>
    /// Room k's door: which side it's in and how far along (as in <see cref="Leg"/>). Always the side of its deck that the climb
    /// outside doesn't use; the first opens on the hall roof.
    /// </summary>
    static void SpireDoor(int k, out int side, out float u)
    {
        side = k == 0 ? 3 : (k + 1) & 3;
        u = side == 2 ? 5.6f : 4f;           // (on the east, the lift is behind the glass before that)
    }

    /// <summary>What's solid of the walls round room k. The outside stays one flat face, for the climbs on it.</summary>
    static void RoomWalls(int k)
    {
        SpireDoor(k, out int door, out float du);
        for (int side = 0; side < 4; side++)
        {
            var f = new Leg(side, 8f + k * LegRise);
            float u0 = (side & 1) == 1 ? 0f : SpWall, u1 = 10f - u0;
            if (side != door) { f.Solid(u0, u1, -SpWall, 0f, 0f, LegRise, spTeal); continue; }
            f.Solid(u0, du, -SpWall, 0f, 0f, LegRise, spTeal);
            f.Solid(du + SpDoorWide, u1, -SpWall, 0f, 0f, LegRise, spTeal);
            f.Solid(du, du + SpDoorWide, -SpWall, 0f, SpDoorHigh, LegRise, spTeal);
            RE4Opening.Add(f.At(du + SpDoorWide * 0.5f, -SpWall * 0.5f, 0f), -f.Out, SpDoorWide, SpDoorHigh, SpWall, false);
        }
    }

    /// <summary>
    /// Floor k (the ceiling of the room below), <paramref name="thick"/> deep, round the lift and the hole, with a rail
    /// along the side of the hole you don't climb out over.
    /// </summary>
    static void RoomFloor(int k, float thick, Material top)
    {
        var r = new Bay(k);
        SpireHole(k, out float a0, out float a1, out float b0, out float b1);
        bool nw = (k & 1) == 0;
        float lo = k == 0 ? 0.6f : In0, hi = 10f - lo;
        void Slab(float p0, float p1, float q0, float q1)
        {
            r.Solid(p0, p1, q0, q1, -thick, 0f, spFloor);
            r.Draw(p0, p1, q0, q1, -0.05f, 0f, top, 0f, true, 3f);
            r.Draw(p0, p1, q0, q1, -thick, -0.05f, spDark, 0f, true, 3f);
        }
        if (nw)
        {
            Slab(a1, LiftA, lo, b1);
            Slab(lo, LiftA, b1, hi);
            Slab(LiftA, hi, LiftB, hi);
        }
        else
        {
            Slab(lo, LiftA, lo, hi);
            Slab(LiftA, a0, LiftB, hi);
            Slab(a0, hi, LiftB, b0);
        }
        // Trim round it, and the light along the edge you come up over
        float ea = nw ? a1 : a0, eb = nw ? b1 : b0;
        char way = SpireExit(k);
        bool overB = way == 's' || way == 'n';
        r.Draw(ea - 0.05f, ea + 0.05f, b0, b1, -thick - 0.03f, 0.004f, spPearl, 0.01f);
        r.Draw(a0, a1, eb - 0.05f, eb + 0.05f, -thick - 0.03f, 0.004f, spPearl, 0.01f);
        float inA = nw ? ea - 0.056f : ea + 0.056f, inB = nw ? eb - 0.056f : eb + 0.056f;
        if (overB) r.Draw(a0 + 0.06f, a1 - 0.06f, inB - 0.006f, inB + 0.006f, -0.11f, -0.04f, spEdge);
        else r.Draw(inA - 0.006f, inA + 0.006f, b0 + 0.06f, b1 - 0.06f, -0.11f, -0.04f, spEdge);
        if (overB) GlassRail(r, nw ? ea : ea - 0.05f, nw ? ea + 0.05f : ea, b0, b1, 0f);
        else GlassRail(r, a0, a1, nw ? eb : eb - 0.05f, nw ? eb + 0.05f : eb, 0f);
    }

    /// <summary>Panels under the ceiling of room k, with a light in every other one: what you see of the room from the street.</summary>
    static void RoomCeiling(int k)
    {
        var r = new Bay(k);
        SpireHole(k + 1, out float a0, out float a1, out float b0, out float b1);
        var glow = k < 3 ? spWarm : k == 5 ? spEdge : spWhite;
        const float h = LegRise - SpSlab, cell = (In1 - In0) / 6f;
        for (int i = 0; i < 6; i++)
            for (int j = 0; j < 6; j++)
            {
                float p0 = In0 + i * cell, p1 = p0 + cell, q0 = In0 + j * cell, q1 = q0 + cell;
                if (p1 > a0 - 0.05f && p0 < a1 + 0.05f && q1 > b0 - 0.05f && q0 < b1 + 0.05f) continue;       // the way up
                if (p1 > LiftA && q0 < LiftB) continue;                                                         // the lift
                r.Draw(p0 + 0.06f, p1 - 0.06f, q0 + 0.06f, q1 - 0.06f, h - 0.05f, h + 0.01f, (i + j) % 2 == 0 ? spTeal : spSteel, 0.015f);
                if ((i + 2 * j) % 3 == 0) r.Draw(p0 + 0.25f, p1 - 0.25f, (q0 + q1) * 0.5f - 0.05f, (q0 + q1) * 0.5f + 0.05f, h - 0.075f, h - 0.05f, glow);
            }
    }

    /// <summary>A waist-high rail of glass, too thin to stand on.</summary>
    static void GlassRail(Bay r, float p0, float p1, float q0, float q1, float h, bool hold = false)
    {
        var go = r.Solid(p0, p1, q0, q1, h, h + 1.05f, spPearl);
        if (!hold) go.AddComponent<NoGrapple>();
        bool alongA = p1 - p0 > q1 - q0;
        r.Draw(p0, p1, q0, q1, h + 1f, h + 1.05f, spPearl, 0.01f);
        r.Draw(p0, p1, q0, q1, h, h + 0.05f, spPearl);
        for (float t = 0f; t <= 1.001f; t += 0.5f)
        {
            float pa = Mathf.Lerp(p0, p1 - 0.05f, alongA ? t : 0f), qb = Mathf.Lerp(q0, q1 - 0.05f, alongA ? 0f : t);
            r.Draw(pa, pa + 0.05f, qb, qb + 0.05f, h, h + 1.02f, spPearl);
        }
        Vector3 mid = r.At((p0 + p1) * 0.5f, (q0 + q1) * 0.5f, h + 0.52f), n = alongA ? Vector3.forward : Vector3.right;
        foreach (float s in new[] { 1f, -1f }) RE4Kit.Panel(mid, n * s, alongA ? p1 - p0 : q1 - q0, 0.95f, spClear);
    }

    /// <summary>
    /// The landing slung under hole k + 1, at the top of room k's climb: <paramref name="sides"/> are the edges you can come at
    /// it from.
    /// </summary>
    static void RoomLanding(Bay r, string sides, Material under)
    {
        SpireHole(r.K + 1, out float a0, out float a1, out float b0, out float b1);
        // Open where you come at it from; under the edge you leave by, a rail flush with that edge, so you can't walk off that side
        const float gap = 0.1f, thick = 0.45f, rail = 0.06f;
        char way = SpireExit(r.K + 1);
        bool even = (r.K & 1) == 0, overB = way == 'n' || way == 's';
        if (even) { a0 += overB ? gap : -rail; b0 += overB ? -rail : gap; }
        else { a1 -= overB ? gap : -rail; b1 -= overB ? -rail : gap; }
        r.Block(a0, a1, b0, b1, Landing - thick, Landing, spPearl, 0.03f);
        r.Draw(a0 + 0.12f, a1 - 0.12f, b0 + 0.12f, b1 - 0.12f, Landing - thick - 0.1f, Landing - thick, under);
        r.Edge(a0, a1, b0, b1, Landing, sides);
        if (overB) GlassRail(r, a0, a1, even ? b0 : b1 - rail, even ? b0 + rail : b1, Landing, true);
        else GlassRail(r, even ? a0 : a1 - rail, even ? a0 + rail : a1, b0, b1, Landing, true);
        // Hung from the ceiling at the corner in the room, bracketed to the walls elsewhere
        float ca = (r.K & 1) == 0 ? a0 + 0.06f : a1 - 0.06f, cb = (r.K & 1) == 0 ? b0 + 0.06f : b1 - 0.06f;
        float wa = (r.K & 1) == 0 ? In1 : In0, wb = wa;
        RE4Kit.Tube(r.At(ca, cb, Landing), r.At(ca, cb, LegRise - SpSlab), 0.022f, spDark, 6);
        RE4Kit.Beam(r.At(wa, cb, Landing - 1.7f), r.At(Mathf.Lerp(wa, ca, 0.6f), cb, Landing - thick), 0.09f, 0.12f, spDark);
        RE4Kit.Beam(r.At(ca, wb, Landing - 1.7f), r.At(ca, Mathf.Lerp(wb, cb, 0.6f), Landing - thick), 0.09f, 0.12f, spDark);
    }

    // ------------------------------------------------------------------ A room

    /// <summary>Room k: walls, floor and lift shaft, the climb, and what it's furnished with (a separate set of meshes, for up close).</summary>
    static void BuildRoom(int k, RE4SpireRooms rooms)
    {
        var r = new Bay(k);
        var climbs = new System.Action<Bay>[] { ClimbGarden, ClimbArchive, ClimbEngine, ClimbTurbine, ClimbCistern, ClimbColumns, ClimbWorkshop };
        var dress = new System.Action<Bay>[] { DressGarden, DressArchive, DressEngine, DressTurbine, DressCistern, DressColumns, DressWorkshop };
        var floors = new[] { spStone, spWood, spSteel, spDark, spStone, spFloor, spFloor };
        RE4Kit.Part("SpireRoom", null, () =>
        {
            RoomWalls(k);
            RoomFloor(k, k == 0 ? 2f : SpSlab, floors[k]);
            RoomCeiling(k);
            ShaftGlass(r.Y, r.Y + LegRise, false);
            climbs[k](r);
        });
        roomParts = new GameObject("SpireMoving").transform;
        var detail = RE4Kit.Part("SpireDetail", null, () => dress[k](r));
        roomParts.SetParent(detail, true);
        var tints = new[]
        {
            new Color(1f, 0.9f, 0.7f), new Color(1f, 0.78f, 0.52f), new Color(1f, 0.72f, 0.5f), new Color(0.6f, 0.82f, 1f),
            new Color(0.55f, 0.9f, 1f), new Color(0.76f, 0.74f, 1f), new Color(0.9f, 0.94f, 1f)
        };
        // One low and one high, at opposite ends
        bool nw = (k & 1) == 0;
        var low = SpireLight(r.At(nw ? 5.2f : 3.2f, nw ? 7.4f : 6.6f, 3.6f), tints[k], 9.5f, 1.5f);
        var high = SpireLight(r.At(nw ? 4.2f : 5f, nw ? 4.4f : 7.2f, 9.6f), tints[k], 9.5f, 1.4f);
        rooms.Add(r.At(5f, 5f, 6f), detail.gameObject, low, high);
        if (k == 5) rooms.SparkBetween(System.Array.ConvertAll(SpireColumns, c => r.At(c.a, c.b, c.h + 0.75f)));
    }

    // ------------------------------------------------------------------ The climbs

    /// <summary>Up from the lobby: two steps against the wall, then back across to the edge of the hole in the ceiling.</summary>
    static void ClimbLobby()
    {
        var r = new Bay(-1);                          // floor at −4, so the hall's (0.17) is at 4.17 here
        const float g = 4.17f;
        r.Step(0.62f, 1.9f, 2.5f, 4.0f, g, g + 1.95f, spTeal, "nes");
        r.Step(0.64f, 2.5f, 0.64f, 1.55f, g + 3.7f, g + 4.05f, spDark, "se");
        foreach (float a in new[] { 0.9f, 2.2f }) RE4Kit.Beam(r.At(a, 0.6f, g + 2.7f), r.At(a, 1.35f, g + 3.7f), 0.08f, 0.1f, spPearl);
        r.Grip('s', 0.7f, 2.5f, 10.5f, 2.6f);
    }

    /// <summary>1, the hanging garden: planters, along a trellis over the door, then a leap back off it to a planter slung in mid-air.</summary>
    static void ClimbGarden(Bay r)
    {
        r.Step(0.36f, 2.3f, 4.5f, 6.4f, 0f, 1.95f, spTeal, "nes");
        r.Step(0.36f, 2.5f, 7.5f, 9.66f, 0f, 3.9f, spTeal, "ne");
        r.Grip('s', 1.1f, 6.6f, 5.86f);
        r.Grip('s', 5.0f, 7.0f, 7.2f);
        r.Step(5.9f, 8.6f, 5.0f, 6.6f, 6.35f, 6.9f, spTeal, "nesw");
        RoomLanding(r, "n", spDark);
        r.Soft(2.9f, 9.3f, 6.6f, 9.0f, 0f, 0.12f, spMoss);
    }

    /// <summary>2, the archive: run up one case, jump the aisle to a taller one, and off that to a ladder.</summary>
    static void ClimbArchive(Bay r)
    {
        ShelfCase(r, 's', 2.3f, 5.6f, 4.4f, 1.2f);       // (with the wall behind, too deep to vault)
        ShelfCase(r, 'w', 4.5f, In1, 5.8f, 1.2f);
        RoomLanding(r, "s", spDark);
        r.Ladder(1.3f, In0 + HoleSize, 4.7f, Landing + 0.05f, Vector3.back, spBrass);
    }

    /// <summary>
    /// A bookcase as solid: against the south or west wall from p0 to p1, its shelves (every 1.45 m or so) standing out far
    /// enough to hold on to.
    /// </summary>
    static void ShelfCase(Bay r, char wall, float p0, float p1, float high, float deep)
    {
        const float set = 0.09f, board = 0.07f;
        bool south = wall == 's';
        void Put(float q0, float q1, float d0, float d1, float h0, float h1, Material m, bool draw)
        {
            // d is measured out from the wall
            float b0 = south ? In1 - d1 : In0 + d0, b1 = south ? In1 - d0 : In0 + d1;
            if (south) { r.Solid(q0, q1, b0, b1, h0, h1, m); if (draw) r.Draw(q0, q1, b0, b1, h0, h1, m, 0.01f, true); }
            else { r.Solid(b0, b1, q0, q1, h0, h1, m); if (draw) r.Draw(b0, b1, q0, q1, h0, h1, m, 0.01f, true); }
        }
        int n = Mathf.RoundToInt(high / 1.45f);
        Put(p0, p1, 0f, deep - set, 0f, high - 0.01f, spWood, false);         // the books
        for (int i = 0; i <= n; i++)
        {
            float h = i == 0 ? 0.12f : high * i / n;
            Put(p0, p1, 0f, deep, h - board, h, spWood, true);
            if (i == 0) continue;
            if (south) r.Edge(p0, p1, In1 - deep, In1, h + 0.03f, "n");
            else r.Edge(In0, In0 + deep, p0, p1, h + 0.03f, "e");
        }
        foreach (float q in new[] { p0, p1 - 0.06f }) Put(q, q + 0.06f, 0f, deep, 0f, high, spWood, true);
        if (south) r.Edge(p0, p1, In1 - deep, In1, high, "ew"); else r.Edge(In0, In0 + deep, p0, p1, high, "ns");
    }

    /// <summary>3, the engine hall: onto the engine, up a pole, over to a gantry, along a pipe hand over hand.</summary>
    static void ClimbEngine(Bay r)
    {
        r.Step(0.4f, 3.42f, 4.4f, 8.2f, 1.91f, 2.05f, spTeal, "nes");       // plates over the cylinders either side of the block
        r.Solid(0.4f, 3.42f, 4.4f, 8.2f, 0f, 1.91f, spSteel);
        r.Draw(0.95f, 2.65f, 4.45f, 8.15f, 0f, 1.91f, spTeal, 0.03f, true);
        r.Bar(2.55f, 5.9f, 2.05f, 2.55f, 5.9f, 7.6f, 0.06f, spCopper);
        r.Step(3.7f, 5.5f, 4.7f, 6.4f, 5.3f, 5.6f, spDark, "nesw");
        r.Bar(4.0f, 7.12f, 7.7f, 9.3f, 7.12f, 7.7f, 0.05f, spCopper);
        r.Bar(7.3f, 7.12f, 9.1f, 9.3f, 7.12f, 9.1f, 0.05f, spCopper);
        RoomLanding(r, "n", spDark);
        r.Soft(6.0f, 9.5f, 5.6f, 8.0f, 0f, 0.12f, spMoss);
    }

    /// <summary>4, the turbine shaft: up the outer wall, across to the casing and up that, then a jump from the top of it.</summary>
    static void ClimbTurbine(Bay r)
    {
        // The casing: eight-sided, its flat west face 3.1 m from the wall
        const float a0 = 3.4f, a1 = 6.8f, b0 = 5.3f, b1 = 8.7f, cut = 0.75f, top = 8.9f;
        RE4Kit.SolidPrism(r.At((a0 + a1) * 0.5f, (b0 + b1) * 0.5f, 0f), r.At((a0 + a1) * 0.5f, (b0 + b1) * 0.5f, top), Vector3.right, Vector3.forward, spTeal,
                          Octagon((a1 - a0) * 0.5f, cut)).name = "Spire";
        r.Grip('w', 6.1f, 8.7f, 5.86f);
        r.Grip('e', 6.05f, 7.95f, 6.5f, a0);
        r.Edge(a0, a1, b0 + cut, b1 - cut, top, "ew");
        r.Edge(a0 + cut, a1 - cut, b0, b1, top, "ns");
        RoomLanding(r, "s", spDark);
        r.Soft(0.5f, 3.2f, 6.3f, 9.4f, 0f, 0.12f, spMoss);
    }

    static Vector2[] Octagon(float half, float cut) => new[]
    {
        V2(-half + cut, -half), V2(half - cut, -half), V2(half, -half + cut), V2(half, half - cut),
        V2(half - cut, half), V2(-half + cut, half), V2(-half, half - cut), V2(-half, -half + cut)
    };

    /// <summary>5, the cistern: over the water on two swing bars.</summary>
    static void ClimbCistern(Bay r)
    {
        r.Step(0.36f, 2.1f, 3.2f, 4.7f, 0f, 2.0f, spTeal, "nes");
        r.Step(0.36f, 2.6f, 0.36f, 1.7f, 3.65f, 4.0f, spDark, "se");
        r.Swing(0.6f, 4.2f, 2.6f, 4.2f, 6.6f);
        r.Step(0.36f, 2.4f, 7.2f, 9.66f, 5.9f, 6.4f, spDark, "ne");
        r.Swing(4.6f, 7.3f, 4.6f, 9.4f, 9.0f);
        RoomLanding(r, "w", spDark);
        // The pool: a rim you can step over, water to your shins
        const float a0 = 0.36f, a1 = 9.6f, b0 = 5.2f, b1 = 9.66f, rim = 0.5f;
        r.Block(a0, a1, b0 - 0.25f, b0, 0f, rim, spPearl);
        r.Block(a1 - 0.1f, a1, b0, b1, 0f, rim, spPearl);
        r.Soft(a0, a1 - 0.1f, b0, b1, 0f, 0.12f, spTeal);
    }

    /// <summary>6, the hall of columns: leaps from ring to ring and cap to cap.</summary>
    static void ClimbColumns(Bay r)
    {
        foreach (var (a, b, h) in SpireColumns)
        {
            r.Solid(a - 0.5f, a + 0.5f, b - 0.5f, b + 0.5f, 0f, h, spCeramic);
        }
        Ring(r, SpireColumns[0], 5.5f, "nesw");
        Ring(r, SpireColumns[1], 6.7f, "nesw");
        RoomLanding(r, "s", spDark);
    }

    /// <summary>Where the columns stand and how tall they are.</summary>
    static readonly (float a, float b, float h)[] SpireColumns = { (5.2f, 8.3f, LegRise - SpSlab), (2.0f, 8.0f, 8.2f), (1.4f, 4.9f, 9f) };

    static void Ring(Bay r, (float a, float b, float h) c, float h, string lit)
    {
        const float o = 0.71f;              // (wider than you can vault)
        r.Block(c.a - o, c.a + o, c.b - o, c.b + o, h - 0.16f, h, spPearl);
        r.Edge(c.a - o, c.a + o, c.b - o, c.b + o, h, lit);
    }

    /// <summary>7, the workshop: up the parts rack, down the rail to a bench on legs, then one long run up the test wall.</summary>
    static void ClimbWorkshop(Bay r)
    {
        r.Step(1.6f, 3.0f, 3.9f, 5.4f, 0f, 2.0f, spTeal, "nes");
        r.Step(0.36f, 1.5f, 3.4f, 7.4f, 0f, 4.1f, spDark, "nes");
        r.Step(0.36f, 1.5f, 5.6f, 7.4f, 4.1f, 6.2f, spDark, "nes");
        RE4Zipline.Create(r.At(0.95f, 6.5f, 6.2f), r.At(8.0f, 5.05f, 4.4f), 3.0f);
        r.Step(6.8f, 9.66f, 4.6f, 6.95f, 4.0f, 4.4f, spDark, "nsw");
        r.Block(7.34f, In1, 7.5f, 7.62f, 0f, Landing - 0.45f, spPearl);
        RoomLanding(r, "n", spDark);
    }
}
