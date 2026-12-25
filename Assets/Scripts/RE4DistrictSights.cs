using UnityEngine;

/// <summary>
/// The parts of the outer districts (RE4Districts) that aren't houses: the ground and the canal dug into it, bridges and
/// boats, the railway viaduct and its train, the gasholder, the park on its hill, church and market square, what stands in
/// the streets, and the ways from roof to roof.
/// </summary>
public static partial class RE4CityBlock
{
    // ------------------------------------------------------------------ Ground and canal

    /// <summary>The hole in the ground the canal is dug in (its banks bend about inside), and how deep its bed is.</summary>
    const float CanalW = 172f, CanalE = 198f, CanalN = -14f, CanalS = 122f, CanalBed = -2.8f, CanalHalf = 5f, Slipway = 14f;

    static readonly Vector2[] canal =      // (s, x of the middle)
    {
        new Vector2(CanalN, 186f), new Vector2(0f, 183.2f), new Vector2(14f, 181f), new Vector2(38f, 186f), new Vector2(62f, 190f), new Vector2(86f, 187f),
        new Vector2(108f, 183f), new Vector2(CanalS, 183f),
    };

    static float CanalAt(float s)
    {
        for (int i = 0; i + 1 < canal.Length; i++)
            if (s <= canal[i + 1].x) return Mathf.Lerp(canal[i].y, canal[i + 1].y, Mathf.InverseLerp(canal[i].x, canal[i + 1].x, s));
        return canal[canal.Length - 1].y;
    }

    /// <summary>Height of the canal's bed: slipways down at both ends.</summary>
    static float BedAt(float s) => Mathf.Lerp(0.02f, CanalBed, Mathf.Min(s - CanalN, CanalS - s) / Slipway);

    /// <summary>Road out to the walls, with a canal cut through the east side of it.</summary>
    static void BuildGround()
    {
        const float m = WallMargin, x0 = -m, x1 = Width + m, s0 = -m, s1 = Depth + m;
        foreach (var (x, s, w, d) in new[] { (x0, s0, x1 - x0, CanalN - s0), (x0, CanalS, x1 - x0, s1 - CanalS), (x0, CanalN, CanalW - x0, CanalS - CanalN), (CanalE, CanalN, x1 - CanalE, CanalS - CanalN) })
        {
            Solid(x, s, w, d, 1.02f, road, -1f);
            Floor(x, s, w, d, 0.02f, road, Tile(road));
        }
        var setts = RE4Streets.Cobbles;
        var bed = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.42f, 0.44f, 0.4f), 0.5f);
        var wall = RE4Buildings.Wall(RE4Buildings.Brick, new Color(0.34f, 0.33f, 0.3f));
        const float deep = 1.2f;
        for (int i = 0; i + 1 < canal.Length; i++)
        {
            float a = canal[i].x, b = canal[i + 1].x, ca = canal[i].y, cb = canal[i + 1].y;
            // The quays
            foreach (var (edge, sign) in new[] { (CanalW, -1f), (CanalE, 1f) })
            {
                Vector2 p = new Vector2(edge, a), q = new Vector2(edge, b), r = new Vector2(cb + sign * CanalHalf, b), t = new Vector2(ca + sign * CanalHalf, a);
                Vector3 foot = P(p.x, p.y, CanalBed - deep);
                Vector2 O(Vector2 v) => new Vector2(v.x - p.x, p.y - v.y);
                RE4Kit.SolidPrism(foot, P(p.x, p.y, 0.02f), Vector3.right, Vector3.forward, setts, O(p), O(q), O(r), O(t)).name = "Quay";
                RE4Kit.Ground(0.02f, setts, 2f, p, q, r, t);
                Vector3 inward = new Vector3(-sign, 0f, 0f);
                RE4Kit.Quad(P(t.x, t.y, BedAt(a) - 0.05f), P(t.x, t.y, 0.02f), P(r.x, r.y, 0.02f), P(r.x, r.y, BedAt(b) - 0.05f), inward, wall, RE4Buildings.BrickTile);
                // Coping along the edge, and old mooring timbers down the face
                Vector3 lift = Vector3.up * 0.06f + Vector3.right * (sign * 0.2f);
                RE4Kit.Beam(P(t.x, t.y, 0.02f) + lift, P(r.x, r.y, 0.02f) + lift, 0.5f, 0.16f, RE4Buildings.Stone, 1.5f, true, true, 0.03f);
                for (float s = a + 3f; s < b; s += 6f)
                    if (BedAt(s) < -2f)
                    {
                        float x = CanalAt(s) + sign * (CanalHalf - 0.1f);
                        RE4Kit.Box(x - 0.11f, s, 0.22f, 0.26f, 2.6f, frameWood, CanalBed, 1.2f);
                    }
            }
            float ya = BedAt(a), yb = BedAt(b);
            int cuts = Mathf.CeilToInt((b - a) / 12f);
            for (int k = 0; k < cuts; k++)
            {
                float s = Mathf.Lerp(a, b, k / (float)cuts), e = Mathf.Lerp(a, b, (k + 1f) / cuts), y0 = Mathf.Lerp(ya, yb, k / (float)cuts), y1 = Mathf.Lerp(ya, yb, (k + 1f) / cuts);
                float c = CanalAt(s), d = CanalAt(e);
                RE4Kit.Quad(P(c - CanalHalf, s, y0), P(c + CanalHalf, s, y0), P(d + CanalHalf, e, y1), P(d - CanalHalf, e, y1), Vector3.up, bed, 4f, false);
            }
        }
        // What's solid about the bed: a slab, and a wedge at each end
        Vector3 west = P(CanalW, 0f), east = P(CanalE, 0f);
        float lo = CanalBed - deep, n1 = CanalN + Slipway, s2 = CanalS - Slipway;
        RE4Kit.SolidPrism(west, east, Vector3.back, Vector3.up, bed, V2(n1, lo), V2(s2, lo), V2(s2, CanalBed), V2(n1, CanalBed)).name = "Canal";
        RE4Kit.SolidPrism(west, east, Vector3.back, Vector3.up, bed, V2(CanalN, lo), V2(n1, lo), V2(n1, CanalBed), V2(CanalN, 0.02f)).name = "Canal";
        RE4Kit.SolidPrism(west, east, Vector3.back, Vector3.up, bed, V2(s2, lo), V2(CanalS, lo), V2(CanalS, 0.02f), V2(s2, CanalBed)).name = "Canal";
        for (int k = 0; k < 11; k++) RE4Surfaces.Puddle(CanalAt(4f + k * 10f) + (k % 3 - 1) * 1.4f, 4f + k * 10f, 2.2f + 0.7f * (k % 4), CanalBed + 0.006f + 0.0004f * (k % 5), 300 + k);
    }

    static void BuildCanalSide()
    {
        // ---- Bridges: a road over it, an iron footbridge, a pair of lock gates
        RoadBridge(55f, 6f);
        IronBridge(20f);
        IronBridge(100f);
        LockGates(80f);
        // ---- Boats left on the mud
        Turned(CanalAt(32f) - 1.6f, 32f, 14f, () => Barge(wine, 0));
        Turned(CanalAt(69f) + 1.7f, 69f, 172f, () => Barge(duck, 1));
        // ---- Ways out
        foreach (var (s, sign) in new[] { (8f, 1f), (45f, -1f), (64f, 1f), (92f, -1f) })
        {
            float x = CanalAt(s) + sign * (CanalHalf - 0.12f);
            Ladder(P(x, s, CanalBed), P(x, s, 0.35f), new Vector3(-sign, 0f, 0f));
        }
        // ---- On the quays
        Crane(180.6f, 66f, 90f);
        Crane(191.8f, 37.5f, 215f);
        foreach (var (x, s, n) in new[] { (173.4f, 11f, 5), (174.6f, 14.8f, 3), (176.4f, 41f, 6), (177.9f, 90.8f, 4), (191.6f, 25f, 5), (193.4f, 93f, 4), (176.2f, 112f, 6) }) PalletStack(x, s, n);
        foreach (var (x, s) in new[] { (173.2f, 7.4f), (175.2f, 37.8f), (176.6f, 38.9f), (196.6f, 57f), (178.6f, 88.4f), (190.6f, 112f) }) Crate(x, s, 1.3f, 1.3f, 1.3f, 0.02f);
        foreach (var (x, s) in new[] { (174.4f, 24f), (175.2f, 24.6f), (174.5f, 25.4f), (194.6f, 28.2f), (195.3f, 28.9f), (181.4f, 72f), (196f, 86f), (192.9f, 104f) }) Barrel(x, s, 0.02f);
        for (float s = 5f; s < 106f; s += 9.5f)
            foreach (float sign in new[] { -1f, 1f })
            {
                if (Mathf.Abs(s - 55f) < 4.5f || Mathf.Abs(s - 80f) < 3f || Mathf.Abs(s - 20f) < 3f || Mathf.Abs(s - 100f) < 3f) continue;
                Vector3 p = P(CanalAt(s) + sign * (CanalHalf + 0.75f), s, 0.02f);
                RE4Kit.Lathe(p, Vector3.up, RE4Buildings.Iron, 10, false, true, 1f, V2(0.16f, 0f), V2(0.12f, 0.08f), V2(0.11f, 0.38f), V2(0.2f, 0.44f), V2(0.2f, 0.52f), V2(0f, 0.56f));
                RE4Kit.Solid(p + Vector3.up * 0.27f, new Vector3(0.26f, 0.54f, 0.26f), Quaternion.identity, RE4Buildings.Iron).name = "Bollard";
            }
        foreach (var (x, s, dx) in new[] { (177.6f, 30f, 1f), (184.2f, 58.4f, 1f), (180.6f, 95f, 1f), (190.2f, 4f, -1f), (194.8f, 46f, -1f), (195.6f, 74f, -1f) }) RE4Streets.Lamp(x - dx * 0.4f, s, dx, 0f);
    }

    /// <summary>A flat brick bridge carrying the side street over: clear underneath, a parapet either side.</summary>
    static void RoadBridge(float s, float wide)
    {
        float c = CanalAt(s), x0 = c - CanalHalf - 0.6f, w = 2f * CanalHalf + 1.2f;
        RE4Kit.Solid(x0, s - wide * 0.5f, w, wide, 0.42f, -0.36f, RE4Streets.Cobbles).name = "Bridge";
        RE4Kit.Box(x0, s - wide * 0.5f, w, wide, 0.42f, RE4Streets.Cobbles, -0.36f, 2f, false, true, RE4Kit.Side.None);
        foreach (float side in new[] { s - wide * 0.5f - 0.35f, s + wide * 0.5f })
        {
            Solid(x0, side, w, 0.35f, 1f, soot, 0f);
            RE4Kit.Box(x0, side, w, 0.35f, 1f, soot, 0f, RE4Buildings.BrickTile);
            RE4Kit.Box(x0 - 0.1f, side - 0.06f, w + 0.2f, 0.47f, 0.12f, RE4Buildings.Stone, 1f, 1.5f, true, true, RE4Kit.Side.None, 0.03f);
            foreach (float x in new[] { x0 - 0.35f, x0 + w - 0.25f })
            {
                RE4Kit.Box(x, side - 0.13f, 0.6f, 0.6f, 1.4f, RE4Buildings.Stone, 0f, 1.5f, true, true, RE4Kit.Side.None, 0.03f);
                RE4Kit.Ball(P(x + 0.3f, side + 0.17f, 1.6f), 0.24f, RE4Buildings.Stone, 10);
            }
            // Flat arch under each edge
            for (int k = 0; k < 10; k++)
            {
                float a = k / 10f, b = (k + 1) / 10f, xa = Mathf.Lerp(x0 + 0.6f, x0 + w - 0.6f, a), xb = Mathf.Lerp(x0 + 0.6f, x0 + w - 0.6f, b);
                float ya = -1.5f + 1.05f * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(a * Mathf.PI))), yb = -1.5f + 1.05f * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(b * Mathf.PI)));
                foreach (float o in new[] { side, side + 0.35f })
                    RE4Kit.Quad(P(xa, o, ya), P(xa, o, 0f), P(xb, o, 0f), P(xb, o, yb), o == side ? Vector3.forward : Vector3.back, soot, RE4Buildings.BrickTile);
                RE4Kit.Quad(P(xa, side, ya), P(xb, side, yb), P(xb, side + 0.35f, yb), P(xa, side + 0.35f, ya), Vector3.down, soot, RE4Buildings.BrickTile);
            }
        }
    }

    /// <summary>A humpbacked iron footbridge: steps up, a level middle, steps down, a lattice of ties each side.</summary>
    static void IronBridge(float s)
    {
        float c = CanalAt(s);
        const float y = 1.5f, wide = 1.7f, half = CanalHalf + 2.6f, flat = 3f;
        Vector3 a = P(c - half, s, 0.05f), b = P(c - flat, s, y), d = P(c + flat, s, y), e = P(c + half, s, 0.05f);
        Gangway(a, b, wide);
        Gangway(b, d, wide);
        Gangway(d, e, wide);
        foreach (float o in new[] { s - wide * 0.5f - 0.08f, s + wide * 0.5f + 0.08f })
            for (int k = 0; k < 12; k++)
            {
                float t0 = -1f + k / 6f, t1 = -1f + (k + 1) / 6f;
                Vector3 p = P(c + t0 * (CanalHalf + 0.1f), o, -0.9f + 1.9f * (1f - t0 * t0)), q = P(c + t1 * (CanalHalf + 0.1f), o, -0.9f + 1.9f * (1f - t1 * t1));
                RE4Kit.Beam(p, q, 0.1f, 0.2f, sage2);
                if (k > 0) RE4Kit.Beam(p, new Vector3(p.x, Mathf.Lerp(y, 0.05f, Mathf.Clamp01((Mathf.Abs(t0) * CanalHalf - flat) / (half - flat))), p.z), 0.05f, 0.08f, sage2);
            }
    }

    static Material sage2;

    /// <summary>Two timber gates shut in a V, with a plank to cross by and their balance beams to vault.</summary>
    static void LockGates(float s)
    {
        float c = CanalAt(s);
        foreach (float sign in new[] { -1f, 1f })
        {
            Vector3 hinge = P(c + sign * CanalHalf, s, 0f), meet = P(c, s - 1.6f, 0f), d = (meet - hinge).normalized, up = Vector3.up;
            Vector3 mid = (hinge + meet) * 0.5f;
            var q = Quaternion.LookRotation(d, up);
            float len = (meet - hinge).magnitude;
            // The lower boards have rotted away: there's a way through underneath
            var gate = new Vector3(0.3f, 0.86f, len);
            RE4Kit.Solid(mid + up * -0.4f, gate, q, frameWood).name = "Lock";
            for (int k = 0; k < 4; k++) RE4Kit.Box(mid + up * (-0.72f + k * 0.21f), new Vector3(0.3f, 0.2f, len), q, frameWood, 1.2f, true, RE4Kit.Side.None, 0.015f, true);
            foreach (float t in new[] { 0.08f, 0.5f, 0.95f }) RE4Kit.Beam(hinge + d * (len * t) + up * CanalBed, hinge + d * (len * t) + up * 0.9f, 0.34f, 0.26f, frameWood, 1.2f);
            Boards(hinge + up * 0.1f, meet + up * 0.1f, 0.8f, 3, 0.05f, false, 0.12f);
            Vector3 side = q * Vector3.right * 0.38f;
            Bar(hinge + up * 1.05f + side, meet + up * 1.05f + side, 0.025f, steel);
            // Balance beam over the quay
            RE4Kit.Beam(hinge + up * 0.95f, hinge - d * 4.4f + up * 0.95f, 0.36f, 0.36f, frameWood, 1.2f, true, true, 0.03f);
            RE4Kit.Box(hinge - d * 4.3f + up * 0.95f, new Vector3(0.38f, 0.38f, 0.5f), q, white, 1.5f, true, RE4Kit.Side.None, 0.03f);
            RE4Kit.Solid(hinge - d * 4.2f + up * 0.4f, new Vector3(0.4f, 0.8f, 0.4f), q, RE4Buildings.Stone);
            RE4Kit.Box(hinge - d * 4.2f + up * 0.4f, new Vector3(0.4f, 0.8f, 0.4f), q, RE4Buildings.Stone, 1.5f);
        }
    }

    /// <summary>A canal boat aground, round plan (0, 0) with its bow to the north. You can run along its roof.</summary>
    static void Barge(Material paint, int seed)
    {
        const float y = CanalBed;
        Vector2[] Plan(float wide) => new[] { V2(-wide, -6.4f), V2(wide, -6.4f), V2(wide, 4.6f), V2(wide * 0.55f, 6f), V2(0f, 6.7f), V2(-wide * 0.55f, 6f), V2(-wide, 4.6f) };
        Vector3 o = P(0f, 0f, y);
        RE4Kit.SolidPrism(o, o + Vector3.up * 0.95f, Vector3.right, Vector3.forward, steel, Plan(1.15f)).name = "Boat";
        RE4Kit.Prism(o, o + Vector3.up * 0.95f, Vector3.right, Vector3.forward, dark, 1.5f, true, Plan(1.15f));
        RE4Kit.Prism(o + Vector3.up * 0.78f, o + Vector3.up * 0.92f, Vector3.right, Vector3.forward, white, 1.5f, false, Plan(1.19f));
        // Cabin, its windows, and the roof
        Solid(-0.92f, -2.8f, 1.84f, 8f, 0.95f, paint, y + 0.95f);
        RE4Kit.Box(-0.92f, -2.8f, 1.84f, 8f, 0.95f, paint, y + 0.95f, 1.5f, false, true, RE4Kit.Side.None, 0.04f);
        RE4Kit.Box(-1f, -2.9f, 2f, 8.2f, 0.07f, dark, y + 1.88f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        for (int k = 0; k < 5; k++)
            foreach (float x in new[] { -0.95f, 0.91f })
            {
                RE4Kit.Box(x, -2.2f + k * 1.5f, 0.04f, 0.62f, 0.42f, gold, y + 1.25f, 1.5f, false, false);
                RE4Kit.Box(x - 0.005f, -2.15f + k * 1.5f, 0.05f, 0.52f, 0.32f, autoGlass, y + 1.3f, 1.5f, false, false);
            }
        RE4Kit.Tube(P(0.45f, 3.6f, y + 1.9f), P(0.45f, 3.6f, y + 2.6f), 0.07f, dark, 8);
        for (int k = 0; k < 4; k++) RE4Kit.Box(-0.6f, -2f + k * 0.55f, 0.75f, 0.42f, 0.24f, k % 2 == 0 ? barrelBlue : crate, y + 1.95f, 1.2f, false, true, RE4Kit.Side.None, 0.02f);
        RE4Kit.Tube(P(-0.7f, -2.5f, y + 2.02f), P(0.6f, 5f, y + 2.02f), 0.035f, frameWood, 6);
        RE4Kit.Tube(P(0f, 6.3f, y + 0.6f), P(0f, 6.9f, y + 1.5f), 0.04f, dark, 6);
        RE4Kit.Beam(P(0f, 6.5f, y + 1.3f), P(0f, 5.4f, y + 1.5f), 0.06f, 0.06f, gold);
        Mattresses(-0.75f, seed == 0 ? 1.4f : 0.2f, 1.5f, 1.6f, y + 1.95f);
    }

    /// <summary>Rungs up from a to b (straight up), climbed from the <paramref name="outward"/> side.</summary>
    static void Ladder(Vector3 a, Vector3 b, Vector3 outward)
    {
        Vector3 side = Vector3.Cross(Vector3.up, outward).normalized * 0.22f;
        foreach (float k in new[] { -1f, 1f }) RE4Kit.Tube(a + side * k, b + side * k, 0.024f, steel, 6);
        for (float y = 0.25f; y < b.y - a.y; y += 0.3f) RE4Kit.Tube(a - side + Vector3.up * y, a + side + Vector3.up * y, 0.015f, steel, 5, false);
        RE4Pipe.AddLadder(a, b, 0.44f, outward);
    }

    /// <summary>Dockside crane: a braced post and a long jib, hook hanging, at (x, s) and pointing <paramref name="deg"/> round from north.</summary>
    static void Crane(float x, float s, float deg)
    {
        Vector3 o = P(x, s, 0.02f), up = Vector3.up, d = Quaternion.Euler(0f, deg, 0f) * Vector3.forward, r = Vector3.Cross(up, d);
        const float h = 7.4f, reach = 7.5f;
        RE4Kit.Lathe(o, up, RE4Buildings.Stone, 12, false, true, 1.5f, V2(1.15f, 0f), V2(1.15f, 0.42f), V2(1.05f, 0.5f), V2(0f, 0.5f));
        RE4Kit.Solid(o + up * 0.25f, new Vector3(1.9f, 0.5f, 1.9f), Quaternion.LookRotation(d), RE4Buildings.Stone).name = "Crane";
        RE4Kit.Solid(o + up * (h * 0.5f), new Vector3(0.34f, h, 0.34f), Quaternion.LookRotation(d), rust).name = "Crane";
        foreach (float i in new[] { -0.16f, 0.16f })
            foreach (float j in new[] { -0.16f, 0.16f }) RE4Kit.Beam(o + r * i + d * j, o + r * i + d * j + up * h, 0.07f, 0.07f, rust);
        for (int k = 0; k < 12; k++)
        {
            float y0 = 0.5f + k * 0.55f, sgn = k % 2 == 0 ? 0.16f : -0.16f;
            foreach (float j in new[] { -0.16f, 0.16f })
            {
                RE4Kit.Beam(o + r * sgn + d * j + up * y0, o - r * sgn + d * j + up * (y0 + 0.55f), 0.03f, 0.05f, rust, 1.5f, false, false);
                RE4Kit.Beam(o + d * sgn + r * j + up * y0, o - d * sgn + r * j + up * (y0 + 0.55f), 0.03f, 0.05f, rust, 1.5f, false, false);
            }
        }
        RE4Pipe.Add(o + up * 0.6f, o + up * h, 0.18f);
        Vector3 tip = o + d * reach + up * (h + 1.2f), root = o + up * (h - 1.6f), top = o + up * h;
        foreach (float i in new[] { -0.2f, 0.2f }) Bar(root + r * i, tip, 0.06f, rust, 8);
        Bar(top, tip, 0.035f, steel);
        for (int k = 1; k < 7; k++) RE4Kit.Tube(Vector3.Lerp(root, tip, k / 7f), Vector3.Lerp(top, tip, k / 7f), 0.03f, rust, 5, false);
        RE4Kit.Tube(tip, tip - up * 4.6f, 0.02f, steel, 5, false);
        RE4Kit.Box(tip - up * 4.8f, new Vector3(0.24f, 0.4f, 0.16f), Quaternion.LookRotation(d), yellow ? yellow : steel, 1.5f, true, RE4Kit.Side.None, 0.03f);
        RE4Kit.Tube(tip - up * 5f, tip - up * 5.3f, 0.035f, steel, 6);
        RE4Kit.Box(o - d * 1f + up * 1.4f, new Vector3(1.3f, 1.5f, 1.2f), Quaternion.LookRotation(d), kioskPaint, 1.5f, true, RE4Kit.Side.None, 0.04f);   // winch house
        RE4Kit.Solid(o - d * 1f + up * 1.4f, new Vector3(1.3f, 1.5f, 1.2f), Quaternion.LookRotation(d), kioskPaint).name = "Crane";
    }

    // ------------------------------------------------------------------ Gasworks

    static void BuildGasworks()
    {
        Vector3 o = P(Gas.x, Gas.y, 0f), up = Vector3.up;
        const float r = 10.8f, tankR = 9.6f, tankH = 6.4f, h = 15f;
        const int n = 12;
        RE4Kit.Ground(0.026f, RE4Streets.Dirt, 5f, V2(160f, 126f), V2(210.5f, 128f), V2(210.5f, 163f), V2(160f, 158f));
        Vector3 At(int k, float rad, float y) => o + Quaternion.Euler(0f, k * 360f / n, 0f) * Vector3.forward * rad + up * y;
        // The tank, half full: sheet iron, riveted in bands
        var ringPts = new Vector2[n];
        for (int k = 0; k < n; k++) { Vector3 p = At(k, tankR, 0f) - o; ringPts[k] = V2(p.x, p.z); }
        RE4Kit.SolidPrism(o, o + up * tankH, Vector3.right, Vector3.forward, rust, ringPts).name = "Gasholder";
        RE4Kit.Lathe(o, up, rust, 36, false, true, 3f, V2(tankR + 0.05f, 0f), V2(tankR + 0.05f, tankH - 0.15f), V2(tankR - 0.4f, tankH), V2(0f, tankH + 0.02f));
        for (float y = 0.9f; y < tankH; y += 1.35f) RE4Kit.Lathe(o + up * y, up, steel, 36, false, false, 1.5f, V2(tankR + 0.05f, 0f), V2(tankR + 0.13f, 0.03f), V2(tankR + 0.13f, 0.13f), V2(tankR + 0.05f, 0.16f));
        // Columns, and the rings that tie them: all of it climbable
        for (int k = 0; k < n; k++)
        {
            Vector3 a = At(k, r, 0f), b = At(k, r, h);
            RE4Kit.Lathe(a, up, steel, 10, false, true, 1.5f, V2(0.34f, 0f), V2(0.34f, 0.5f), V2(0.2f, 0.62f), V2(0.17f, h - 0.4f), V2(0.27f, h - 0.3f), V2(0.27f, h), V2(0f, h));
            RE4Kit.Ball(b + up * 0.28f, 0.28f, steel, 10);
            RE4Kit.Solid(a + up * (h * 0.5f), new Vector3(0.32f, h, 0.32f), Quaternion.Euler(0f, k * 360f / n, 0f), steel).name = "Gasholder";
            RE4Pipe.Add(a + up * 0.6f, b - up * 0.2f, 0.18f);
            foreach (float y in new[] { 5.4f, 10.2f })
            {
                Bar(At(k, r, y), At(k + 1, r, y), 0.07f, steel, 8);
                RE4Kit.Tube(At(k, r, y - 0.7f), At(k + 1, r, y - 0.7f), 0.04f, steel, 6, false);
                for (int j = 0; j < 4; j++)
                    RE4Kit.Tube(Vector3.Lerp(At(k, r, y), At(k + 1, r, y), j / 4f), Vector3.Lerp(At(k, r, y - 0.7f), At(k + 1, r, y - 0.7f), (j + 1) / 4f), 0.02f, steel, 5, false, false);
            }
            for (int j = 0; j < 2; j++) RE4Kit.Tube(At(k + j, r, 5.4f), At(k + 1 - j, r, 9.5f), 0.025f, steel, 5, false);
            // The walk round the top
            Gangway(At(k, r, h), At(k + 1, r, h), 1.1f, false);
            Bar(At(k, r + 0.62f, h + 1f), At(k + 1, r + 0.62f, h + 1f), 0.025f, tube);
            RE4Kit.Tube(At(k, r + 0.62f, h), At(k, r + 0.62f, h + 1f), 0.025f, tube, 6, false);
        }
        Vector3 outward = Quaternion.Euler(0f, 255f, 0f) * Vector3.forward, foot = o + outward * (tankR + 0.2f);
        Ladder(foot + up * 0.05f, foot + up * (tankH + 0.3f), outward);
        outward = (At(5, 1f, 0f) - o).normalized;
        Vector3 inner = o + outward * (r - 0.75f);
        Ladder(inner + up * tankH, inner + up * (h + 0.25f), -outward);
        // Retort house and its stack
        House("G1", 8f, soot, "HWWS", 161f, 144f, 172f, 144f, 172f, 130f, 161f, 130f);
        Stack(166f, 150.5f, 25f);
        foreach (var (x, s) in new[] { (175f, 158f), (178.4f, 159.4f), (200f, 133f) }) RubbishHeap(x, s, 2.4f, 2.4f);
        for (int k = 0; k < 6; k++) Barrel(201f + 0.75f * (k % 3), 150f + 0.8f * (k / 3), 0.02f);
        PalletStack(203.6f, 155f, 5); PalletStack(205f, 155.2f, 3);
        // Pipes from the tank to the house, slung low enough to vault
        foreach (float d in new[] { 0f, 0.7f })
        {
            RE4Kit.Tube(P(172f, 134f + d, 0.75f), P(178.6f, 139.2f + d, 0.75f), 0.24f, rust, 12);
            RE4Kit.Solid(P(175.3f, 136.6f + d, 0.75f), new Vector3(0.46f, 0.46f, 8.4f), Quaternion.LookRotation(P(178.6f, 139.2f) - P(172f, 134f)), rust).name = "Pipe";
        }
    }

    /// <summary>A brick chimney h tall, a ladder up it to a platform round the top.</summary>
    static void Stack(float x, float s, float h)
    {
        Vector3 o = P(x, s, 0f), up = Vector3.up;
        RE4Kit.Box(x - 2.6f, s - 2.6f, 5.2f, 5.2f, 2.6f, wine, 0f, RE4Buildings.BrickTile, true);
        RE4Kit.Box(x - 2.7f, s - 2.7f, 5.4f, 5.4f, 0.2f, RE4Buildings.Stone, 2.6f, 1.5f, true, true, RE4Kit.Side.None, 0.04f);
        RE4Kit.Lathe(o, up, wine, 16, false, true, RE4Buildings.BrickTile, V2(1.55f, 2.8f), V2(1.05f, h - 1.4f), V2(1.3f, h - 1f), V2(1.3f, h - 0.5f), V2(1.1f, h - 0.4f), V2(1.1f, h), V2(0.75f, h), V2(0.75f, h - 0.6f), V2(0f, h - 0.6f));
        foreach (float y in new[] { 8f, 14f, 20f }) { float r = Mathf.Lerp(1.55f, 1.05f, (y - 2.8f) / (h - 4.2f)) + 0.03f; RE4Kit.Lathe(o + up * y, up, steel, 16, false, false, 1.5f, V2(r, 0f), V2(r + 0.03f, 0.02f), V2(r + 0.03f, 0.18f), V2(r, 0.2f)); }
        RE4Kit.SolidFrustum(Octagon(o + up * 2.8f, 1.6f), Octagon(o + up * (h - 0.6f), 1.12f), wine).name = "Stack";
        // Up the south side, a little way off the brick, onto a grating round the neck
        Vector3 front = Vector3.back;
        Ladder(o + front * 1.62f + up * 2.8f, o + front * 1.62f + up * (h - 2.2f), front);
        for (int k = 0; k < 8; k++)
        {
            Vector3 a = o + Quaternion.Euler(0f, 22.5f + k * 45f, 0f) * front * 1.95f, b = o + Quaternion.Euler(0f, 67.5f + k * 45f, 0f) * front * 1.95f, lift = up * (h - 2.9f);
            if (k != 7) Gangway(a + lift, b + lift, 1.1f, false);
            Vector3 a1 = o + (a - o) * 1.27f, b1 = o + (b - o) * 1.27f;
            Bar(a1 + lift + up, b1 + lift + up, 0.022f, tube);
            RE4Kit.Tube(a1 + lift, a1 + lift + up, 0.022f, tube, 6, false);
        }
    }

    static Vector3[] Octagon(Vector3 c, float r)
    {
        var p = new Vector3[8];
        for (int k = 0; k < 8; k++) p[k] = c + Quaternion.Euler(0f, k * 45f + 22.5f, 0f) * Vector3.forward * r;
        return p;
    }

    // ------------------------------------------------------------------ Viaduct

    const float DeckY = 7.2f, DeckHalf = 3.5f;

    /// <summary>The line of the railway across the south side (plan).</summary>
    static readonly Vector2[] railway =
    {
        V2(-85.5f, 170.5f), V2(-50f, 170.5f), V2(-15f, 164f), V2(20f, 155f), V2(55f, 149f), V2(90f, 150.5f), V2(125f, 157f), V2(160f, 165f), V2(210.5f, 170.5f),
    };

    /// <summary>A point on the line, eased round the bends.</summary>
    static Vector2 RailAt(float t)
    {
        int n = railway.Length - 1, i = Mathf.Clamp(Mathf.FloorToInt(t), 0, n - 1);
        float f = t - i;
        Vector2 a = railway[Mathf.Max(0, i - 1)], b = railway[i], c = railway[i + 1], d = railway[Mathf.Min(n, i + 2)];
        return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * (f * f) + (3f * b - a - 3f * c + d) * (f * f * f));
    }

    static void BuildViaduct()
    {
        // Even spans along the curve
        const float want = 11f;
        var at = new System.Collections.Generic.List<Vector2> { railway[0] };
        float run = 0f;
        Vector2 last = railway[0];
        for (float t = 0.01f; t <= railway.Length - 1; t += 0.01f)
        {
            Vector2 p = RailAt(t);
            run += (p - last).magnitude;
            last = p;
            if (run >= want) { at.Add(p); run = 0f; }
        }
        at[at.Count - 1] = railway[railway.Length - 1];
        const int broken = 18, stairsA = 10, stairsB = 24;
        for (int i = 0; i + 1 < at.Count; i++)
        {
            Vector2 a = at[i], d = at[i + 1] - a;
            int k = i;
            bool end = i + 2 == at.Count;
            Turned(a.x, a.y, Bearing(d), () => Span(d.magnitude, k, k == broken, k == stairsA || k == stairsB, end));
        }
        viaduct = at;
        // The last train: three carriages on the south track
        for (int c = 0; c < 3; c++)
        {
            int i = 11 + c;
            float along = 0.5f + c * 0.36f;
            Vector2 p = Vector2.Lerp(at[i], at[i + 1], along), d = (at[i + 1] - at[i]).normalized;
            if (along > 1f) { p = Vector2.Lerp(at[i + 1], at[i + 2], along - 1f); d = (at[i + 2] - at[i + 1]).normalized; }
            int n = c;
            Turned(p.x, p.y, Bearing(d), () => Carriage(n, DeckY + 0.22f, 1.65f, 0f));
        }
        // …and one that went over the side where the arch came down
        Vector2 f = at[broken], fd = (at[broken + 1] - f).normalized, fo = new Vector2(-fd.y, fd.x);
        Vector2 low = f - fd * 5.2f - fo * 5.6f;
        Turned(low.x, low.y, Bearing(fd), () => Carriage(3, -0.7f, 0f, 23f));
    }

    static System.Collections.Generic.List<Vector2> viaduct;

    /// <summary>One arch, from the middle of one pier (x = 0) to the middle of the next (x = len), the line running east.</summary>
    static void Span(float len, int i, bool broken, bool stairs, bool end)
    {
        const float pier = 1f, spring = 3f, rise = 3f, deck = 1f;
        Material m = wine;
        // Pier
        void Pier(float x0, float x1)
        {
            RE4Kit.Box(x0, -DeckHalf, x1 - x0, 2f * DeckHalf, DeckY - deck, m, 0f, RE4Buildings.BrickTile, true);
            RE4Kit.Box(x0 - 0.1f, -DeckHalf - 0.1f, x1 - x0 + 0.2f, 2f * DeckHalf + 0.2f, 0.22f, RE4Buildings.Stone, spring - 0.2f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
            RE4Kit.Box(x0 - 0.1f, -DeckHalf - 0.1f, x1 - x0 + 0.2f, 2f * DeckHalf + 0.2f, 0.5f, RE4Buildings.Stone, 0f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
        }
        Pier(-pier, pier);
        if (end) Pier(len - 0.6f, len + 0.4f);
        float x0 = pier, x1 = len - pier, mid = (x0 + x1) * 0.5f, half = (x1 - x0) * 0.5f;
        float gap0 = 3.2f, gap1 = len - 3.2f;                                 // where the arch came down
        const int cuts = 12;
        for (int k = 0; k < cuts; k++)
        {
            float ta = Mathf.PI * k / cuts, tb = Mathf.PI * (k + 1) / cuts;
            float xa = mid - half * Mathf.Cos(ta), xb = mid - half * Mathf.Cos(tb), ya = spring + rise * Mathf.Sin(ta), yb = spring + rise * Mathf.Sin(tb), top = DeckY - deck + 0.02f;
            if (broken && xb > gap0 && xa < gap1) continue;
            foreach (float side in new[] { -DeckHalf, DeckHalf })
            {
                RE4Kit.Quad(P(xa, side, ya), P(xa, side, top), P(xb, side, top), P(xb, side, yb), side < 0f ? Vector3.forward : Vector3.back, m, RE4Buildings.BrickTile);
                // Ring of voussoirs, proud of the face
                Vector3 pa = P(xa, side * 1.012f, ya), pb = P(xb, side * 1.012f, yb), oa = new Vector3(-Mathf.Cos(ta) / half, Mathf.Sin(ta) / rise, 0f).normalized, ob = new Vector3(-Mathf.Cos(tb) / half, Mathf.Sin(tb) / rise, 0f).normalized;
                RE4Kit.Quad(pa, pa + oa * 0.42f, pb + ob * 0.42f, pb, side < 0f ? Vector3.forward : Vector3.back, k % 2 == 0 ? RE4Buildings.Stone : sandstone, 1.5f, false);
            }
            RE4Kit.Quad(P(xa, -DeckHalf, ya), P(xb, -DeckHalf, yb), P(xb, DeckHalf, yb), P(xa, DeckHalf, ya), new Vector3(Mathf.Cos(ta), -1f, 0f), soot, RE4Buildings.BrickTile);
        }
        foreach (var (a, b, y) in new[] { (x0, x0 + 0.45f, 3.6f), (x0 + 0.45f, x0 + 1.2f, 4.6f), (x1 - 0.45f, x1, 3.6f), (x1 - 1.2f, x1 - 0.45f, 4.6f) })
            RE4Kit.Solid(a, -DeckHalf, b - a, 2f * DeckHalf, DeckY - deck - y, y, m).name = "Viaduct";

        // Deck, parapets and track, in one length or either side of the gap
        float lift = i % 2 * 0.004f;
        const float lap = 0.35f;                                                                       // over the joints on the bends
        void Deck(float a, float b)
        {
            RE4Kit.Solid(a, -DeckHalf, b - a, 2f * DeckHalf, deck, DeckY - deck, RE4Streets.Dirt).name = "Viaduct";
            RE4Kit.Box(a, -DeckHalf, b - a, 2f * DeckHalf, deck, soot, DeckY - deck, RE4Buildings.BrickTile, false, true, RE4Kit.Side.Top);
            RE4Kit.Box(a, -DeckHalf, b - a, 2f * DeckHalf, 0.02f, RE4Streets.Dirt, DeckY - 0.02f + lift, 3f, false, false, ~RE4Kit.Side.Top);
            foreach (float s in new[] { -DeckHalf - 0.12f, DeckHalf - 0.28f })
            {
                bool north = s < 0f;
                float from = a, to = b;
                if (stairs && north) { Wall(from, len * 0.5f + 2.6f, s); from = len * 0.5f + 4.6f; }     // where the stairs come up
                else foreach (var c in keepClear)
                {
                    Vector3 w = P(c.x, c.y);                                                             // (turned back into this span's own measure)
                    Vector3 q = Quaternion.Inverse(spanTurn) * (w - spanAt);
                    float along = q.x, across = -q.z;
                    if (Mathf.Abs(across - s) > 1.6f || along < from + 0.3f || along > to - 0.3f) continue;
                    Wall(from, along - 1f, s);
                    from = along + 1f;
                }
                Wall(from, to, s);
            }
            for (float x = Mathf.Ceil(a / 0.72f) * 0.72f; x < b - 0.2f; x += 0.72f)
                foreach (float t in new[] { -1.65f, 1.65f })
                    RE4Kit.Box(x, t - 1.15f, 0.24f, 2.3f, 0.1f, frameWood, DeckY + lift, 1.2f, false, false, RE4Kit.Side.Bottom);
        }
        void Wall(float a, float b, float s)
        {
            if (b - a < 0.3f) return;
            Solid(a, s, b - a, 0.4f, 0.95f, m, DeckY);
            RE4Kit.Box(a, s, b - a, 0.4f, 0.87f, m, DeckY, RE4Buildings.BrickTile);
            RE4Kit.Box(a, s - 0.05f, b - a, 0.5f, 0.12f, RE4Buildings.Stone, DeckY + 0.85f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        }
        foreach (float s in new[] { -DeckHalf - 0.16f, DeckHalf })
            if (!broken) RE4Kit.Box(0f, s, len, 0.16f, 0.24f, RE4Buildings.Stone, DeckY - 0.75f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        if (!broken) Deck(-lap * 0.5f, len + lap * 0.5f);
        else { Deck(-lap * 0.5f, gap0); Deck(gap1, len + lap * 0.5f); }
        // Rails: over the gap they hang in the air, and will take your weight
        foreach (float t in new[] { -1.65f, 1.65f })
            foreach (float g in new[] { -0.75f, 0.68f })
            {
                if (broken && t > 0f && g > 0f) continue;
                RE4Kit.Box(-lap * 0.5f, t + g, len + lap, 0.07f, 0.13f, steel, DeckY + 0.1f, 1.5f, false, true);
                if (broken) RE4Pipe.Add(P(gap0 - 0.4f, t + g + 0.035f, DeckY + 0.16f), P(gap1 + 0.4f, t + g + 0.035f, DeckY + 0.16f), 0.05f);
            }
        if (broken)
        {
            // What came down, in a heap: up it, under the hole
            foreach (var (x, s, w, d, h, turn) in new[] { (3f, 0.6f, 2.2f, 1.6f, 1.1f, 20f), (5.2f, 1.8f, 1.8f, 2f, 0.8f, -30f), (6.8f, 0.4f, 1.5f, 1.2f, 0.6f, 50f), (4.4f, -1.4f, 1.3f, 1.6f, 0.55f, 10f), (7.6f, 2.2f, 1.2f, 1.1f, 0.5f, 75f) })
            {
                var q = Quaternion.Euler(8f, turn, -7f);
                RE4Kit.Box(P(x, s, h * 0.45f), new Vector3(w, h, d), q, m, RE4Buildings.BrickTile, true, RE4Kit.Side.None, 0.05f);
                RE4Kit.Solid(P(x, s, h * 0.45f), new Vector3(w, h, d), q, m).name = "Rubble";
            }
            var rng = new System.Random(515);
            for (int k = 0; k < 60; k++)
            {
                float x = 1.6f + (float)rng.NextDouble() * 8f, s = -4.2f + (float)rng.NextDouble() * 8.4f, z = 0.12f + 0.22f * (float)rng.NextDouble();
                RE4Kit.Box(P(x, s, z * 0.4f), new Vector3(z * 1.6f, z, z), Quaternion.Euler(0f, k * 47f, k * 13f % 40f), k % 4 == 0 ? RE4Buildings.Stone : m, 1.5f, true, RE4Kit.Side.None, 0.02f);
            }
        }
        if (stairs)
        {
            // Up the north face from the street
            Vector3 a = P(len * 0.5f - 9.6f, -DeckHalf - 1.15f, 0.05f), b = P(len * 0.5f + 2.6f, -DeckHalf - 1.15f, DeckY + 0.02f), c = P(len * 0.5f + 4.7f, -DeckHalf - 1.15f, DeckY + 0.02f);
            Gangway(a, b, 1.7f);
            Gangway(b, c, 1.7f);
            Boards(P(len * 0.5f + 3.6f, -DeckHalf - 0.6f, DeckY + 0.05f), P(len * 0.5f + 3.6f, -DeckHalf + 0.6f, DeckY + 0.05f), 1.9f, 8);
            foreach (float x in new[] { len * 0.5f - 3.5f, len * 0.5f + 2.6f, len * 0.5f + 4.6f })
                foreach (float o in new[] { 0.4f, 1.9f })
                    Bar(P(x, -DeckHalf - o, 0.02f), P(x, -DeckHalf - o, Mathf.Min(DeckY, 0.05f + (x - len * 0.5f + 9.6f) * (DeckY / 12.2f)) - 0.1f), 0.05f, rust, 8);
        }
        else if (i % 3 == 1 && !broken)
        {
            // Lock-up under the arch: boarded front, one leaf open
            RE4Kit.Box(x0, 1.2f, x1 - x0, 0.2f, spring + 0.1f, soot, 0f, RE4Buildings.BrickTile, true);
            for (int k = 0; k < 9; k++)
            {
                float a = x0 + k * (x1 - x0) / 9f, w = (x1 - x0) / 9f, c = (a + w * 0.5f - mid) / half;
                RE4Kit.Box(a, 1.2f, w, 0.2f, rise * Mathf.Sqrt(Mathf.Max(0f, 1f - c * c)), soot, spring + 0.1f, RE4Buildings.BrickTile);
            }
            RE4Kit.Solid(x0, 1.2f, x1 - x0, 0.2f, 2.9f, spring, soot);
            RE4Kit.Box(mid - 1.4f, 1.12f, 2.8f, 0.1f, 2.6f, i % 2 == 0 ? kioskPaint : rust, 0f, 1.5f);
            RE4Kit.Box(mid - 1.55f, 1.08f, 3.1f, 0.14f, 0.2f, RE4Buildings.Stone, 2.6f, 1.5f);
            if (i % 2 == 0) PalletStack(x0 + 0.4f, -0.3f, 4); else { Crate(x1 - 1.6f, -0.4f, 1.2f, 1.2f, 1.2f, 0.02f); Barrel(x1 - 2.4f, 0.4f, 0.02f); }
        }
        if (i % 6 == 4) Signal(len * 0.5f);
    }

    static Vector3 spanAt => RE4Kit.Placed(P(0f, 0f));
    static Quaternion spanTurn => Quaternion.LookRotation(RE4Kit.Placed(P(0f, 0f) + Vector3.forward) - RE4Kit.Placed(P(0f, 0f)), Vector3.up);

    /// <summary>Signal gantry over both tracks, with a bar under it to swing from.</summary>
    static void Signal(float x)
    {
        foreach (float s in new[] { -3f, 3f })
        {
            Bar(P(x, s, DeckY), P(x, s, DeckY + 5.6f), 0.09f, steel, 8);
            RE4Kit.Solid(P(x, s, DeckY + 2.8f), new Vector3(0.18f, 5.6f, 0.18f), Quaternion.identity, steel).name = "Signal";
        }
        foreach (float y in new[] { 5f, 5.5f }) RE4Kit.Beam(P(x, -3.1f, DeckY + y), P(x, 3.1f, DeckY + y), 0.1f, 0.1f, steel);
        for (int k = 0; k < 6; k++) RE4Kit.Beam(P(x, -3f + k, DeckY + (k % 2 == 0 ? 5f : 5.5f)), P(x, -2f + k, DeckY + (k % 2 == 0 ? 5.5f : 5f)), 0.05f, 0.05f, steel);
        RE4Pipe.Add(P(x, -3f, DeckY + 5f), P(x, 3f, DeckY + 5f), 0.06f);
        foreach (float s in new[] { -1.65f, 1.65f })
        {
            RE4Kit.Box(x - 0.12f, s - 0.2f, 0.24f, 0.4f, 1f, dark, DeckY + 5.6f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
            RE4Kit.Ball(P(x - 0.14f, s, DeckY + 6.35f), 0.1f, RedLamp, 8, false);
            RE4Kit.Ball(P(x - 0.14f, s, DeckY + 5.95f), 0.1f, dark, 8, false);
        }
    }

    /// <summary>
    /// Railway carriage 14.6 m long round plan (0, <paramref name="s"/>), its wheels at height y, its east end raised by
    /// <paramref name="pitch"/> degrees about the west one.
    /// </summary>
    static void Carriage(int seed, float y, float s, float pitch)
    {
        const float L = 14.6f, W = 2.8f, H = 2.7f;
        var q = Quaternion.Euler(0f, 0f, pitch);
        Vector3 o = P(0f, s, y) + (pitch > 0f ? q * Vector3.right * (L * 0.5f) : Vector3.zero);
        Material paint = seed % 2 == 0 ? wine2 : sage2;
        void B(float x, float yy, float z, float w, float h, float d, Material m, float bevel = 0f, bool shadow = true) =>
            RE4Kit.Box(o + q * new Vector3(x, yy, z), new Vector3(w, h, d), q, m, 1.5f, shadow, RE4Kit.Side.None, bevel);
        var body = RE4Kit.Solid(o + q * new Vector3(0f, 0.75f + H * 0.5f, 0f), new Vector3(L, H, W), q, paint);
        body.name = "Vehicle";
        B(0f, 0.62f, 0f, L - 0.3f, 0.26f, W - 0.3f, dark);
        B(0f, 1.35f, 0f, L, 1.2f, W, paint, 0.05f);
        B(0f, 1.98f, 0f, L + 0.02f, 0.07f, W + 0.03f, gold, 0f, false);
        B(0f, 2.55f, 0f, L - 0.06f, 1.2f, W - 0.06f, cream2);
        B(0f, 3.2f, 0f, L + 0.1f, 0.14f, W + 0.12f, dark, 0.04f);
        B(0f, 3.38f, 0f, L - 0.1f, 0.26f, W - 0.5f, dark, 0.1f);
        for (int k = 0; k < 9; k++)
        {
            float x = -L * 0.5f + 1.05f + k * (L - 2.1f) / 8f;
            bool door = k == 0 || k == 8 || k == 4;
            foreach (float z in new[] { -1f, 1f })
            {
                B(x, 2.52f, z * (W * 0.5f - 0.02f), door ? 0.6f : 1.05f, 0.78f, 0.05f, autoGlass, 0f, false);
                if (door) { B(x - 0.42f, 2f, z * W * 0.5f, 0.04f, 2.2f, 0.05f, dark, 0f, false); B(x + 0.42f, 2f, z * W * 0.5f, 0.04f, 2.2f, 0.05f, dark, 0f, false); B(x + 0.3f, 1.9f, z * (W * 0.5f + 0.03f), 0.04f, 0.18f, 0.06f, gold, 0f, false); }
            }
        }
        foreach (float x in new[] { -4.9f, 4.9f })
        {
            B(x, 0.42f, 0f, 2.6f, 0.24f, 1.9f, dark);
            foreach (float dx in new[] { -0.85f, 0.85f })
                foreach (float z in new[] { -0.72f, 0.72f })
                    RE4Kit.Lathe(o + q * new Vector3(x + dx, 0.42f, z - 0.05f), q * Vector3.forward, steel, 14, false, true, 1f, V2(0.12f, 0f), V2(0.42f, 0f), V2(0.42f, 0.1f), V2(0.12f, 0.1f));
        }
        foreach (float x in new[] { -L * 0.5f - 0.2f, L * 0.5f + 0.2f })
            foreach (float z in new[] { -0.85f, 0.85f }) RE4Kit.Lathe(o + q * new Vector3(x - 0.18f, 0.72f, z), q * Vector3.right, dark, 10, false, false, 1f, V2(0.08f, 0f), V2(0.08f, 0.32f), V2(0.2f, 0.33f), V2(0.2f, 0.37f), V2(0f, 0.38f));
        for (int k = 0; k < 4; k++) B(-4.5f + k * 3f, 3.56f, 0f, 0.5f, 0.16f, 0.5f, steel, 0.04f);
    }

    static Material wine2, cream2;

    // ------------------------------------------------------------------ Park, square, circus, crescent

    /// <summary>South-west corner: a grassy mound with paths up it and a bandstand on top.</summary>
    static void BuildPark()
    {
        RE4Kit.Ground(0.03f, grass, 4f, V2(-85.5f, 126f), V2(-36f, 126f), V2(-36f, 166f), V2(-85.5f, 166f));
        Vector3 c = P(Hill.x, Hill.y, 0f), up = Vector3.up;
        const int n = 16;
        Vector3[] Ring(float r, float y) { var p = new Vector3[n]; for (int k = 0; k < n; k++) p[k] = c + Quaternion.Euler(0f, k * 360f / n, 0f) * Vector3.forward * r + up * y; return p; }
        Vector3[] a = Ring(18f, -0.2f), b = Ring(11.5f, 1.9f), d = Ring(5.6f, 3.3f);
        RE4Kit.SolidFrustum(a, b, grass).name = "Hill";
        RE4Kit.SolidFrustum(Ring(11.5f, 1.4f), d, grass).name = "Hill";
        RE4Kit.SolidFrustum(b, d, grass).name = "Hill";
        for (int k = 0; k < n; k++)
        {
            int j = (k + 1) % n;
            RE4Kit.Quad(a[k], b[k], b[j], a[j], up, grass, 4f, false);
            RE4Kit.Quad(b[k], d[k], d[j], b[j], up, grass, 4f, false);
        }
        // Steps up two sides, cut from stone
        foreach (float deg in new[] { 60f, 180f, 300f })
        {
            Vector3 o = Quaternion.Euler(0f, deg, 0f) * Vector3.forward;
            var q = Quaternion.LookRotation(o, up);
            for (int k = 0; k < 24; k++)
            {
                float r = 17.6f - k * 0.5f, y = r > 11.5f ? Mathf.Lerp(-0.2f, 1.9f, (18f - r) / 6.5f) : Mathf.Lerp(1.9f, 3.3f, (11.5f - r) / 5.9f);
                RE4Kit.Box(c + o * r + up * (y + 0.0f), new Vector3(2.6f, 0.14f, 0.46f), q, RE4Buildings.Stone, 1.5f, false, RE4Kit.Side.None, 0.02f);
            }
        }
        // Bandstand
        const float floor = 3.75f, tall = 3f;
        RE4Kit.Prism(c + up * 3f, c + up * floor, Vector3.right, Vector3.forward, RE4Buildings.Stone, 1.5f, true, Flat(Octagon(Vector3.zero, 4.4f)));
        RE4Kit.SolidPrism(c + up * 3f, c + up * floor, Vector3.right, Vector3.forward, RE4Buildings.Stone, Flat(Octagon(Vector3.zero, 4.4f))).name = "Bandstand";
        foreach (var (r, y) in new[] { (4.75f, 3.6f), (5.1f, 3.45f) })     // (two steps up to it, all the way round)
        {
            RE4Kit.Prism(c + up * 3f, c + up * y, Vector3.right, Vector3.forward, RE4Buildings.Stone, 1.5f, true, Flat(Octagon(Vector3.zero, r)));
            RE4Kit.SolidPrism(c + up * 3f, c + up * y, Vector3.right, Vector3.forward, RE4Buildings.Stone, Flat(Octagon(Vector3.zero, r))).name = "Bandstand";
        }
        Vector3[] post = Octagon(c, 3.9f), eave = Octagon(c, 4.7f), edge = Octagon(c, 4.9f);
        for (int k = 0; k < 8; k++)
        {
            Vector3 p = post[k] + up * floor, e = post[(k + 1) % 8] + up * floor;
            RE4Kit.Lathe(p, up, sage2, 10, false, true, 1f, V2(0.16f, 0f), V2(0.16f, 0.35f), V2(0.07f, 0.45f), V2(0.06f, tall - 0.3f), V2(0.15f, tall - 0.1f), V2(0.15f, tall));
            RE4Kit.Solid(p + up * tall * 0.5f, new Vector3(0.16f, tall, 0.16f), Quaternion.identity, steel).name = "Bandstand";
            RE4Pipe.Add(p + up * 0.3f, p + up * tall, 0.07f);
            if (k % 3 != 0)
            {
                Bar(p + up * 0.95f, e + up * 0.95f, 0.035f, sage2);
                for (int j = 1; j < 9; j++) RE4Kit.Tube(Vector3.Lerp(p, e, j / 9f), Vector3.Lerp(p, e, j / 9f) + up * 0.95f, 0.012f, sage2, 5, false, false);
            }
            Vector3 lo = eave[k] + up * (floor + tall), hi = eave[(k + 1) % 8] + up * (floor + tall), tip = c + up * (floor + tall + 1.7f);
            RE4Kit.Quad(lo, tip, tip, hi, (lo + hi) * 0.5f - c - up * (floor + tall - 2f), slate, 1.5f);
            RE4Kit.Quad(lo, hi, c + up * (floor + tall), c + up * (floor + tall), Vector3.down, plank, 1.5f);
            RE4Kit.Beam(edge[k] + up * (floor + tall - 0.05f), edge[(k + 1) % 8] + up * (floor + tall - 0.05f), 0.2f, 0.22f, sage2);
        }
        var peak = new Vector3[8];
        for (int k = 0; k < 8; k++) peak[k] = c + (eave[k] - c) * 0.02f + up * (floor + tall + 1.66f);
        for (int k = 0; k < 8; k++) eave[k] += up * (floor + tall - 0.1f);
        RE4Kit.SolidFrustum(eave, peak, slate).name = "Bandstand";
        RE4Kit.Ball(c + up * (floor + tall + 1.95f), 0.24f, gold, 10);
        // Trees, benches, and a railing along the street with gates in it
        foreach (var (x, s, k) in new[] { (-80f, 131f, 61), (-70f, 129f, 62), (-51f, 129.5f, 63), (-41f, 135f, 64), (-40.5f, 148f, 65), (-41f, 160f, 66), (-81f, 146f, 67), (-79f, 160f, 68), (-60f, 163.6f, 69) }) Trunk(P(x, s, 0.03f), 6.4f + 0.3f * (k % 4), k);
        foreach (var (x, s, k) in new[] { (-73f, 150f, 71), (-52f, 141f, 72) }) Trunk(P(x, s, 1.4f), 5.4f, k);
        Bench(-74f, 127.4f, true); Bench(-47f, 127.4f, true); Bench(-38f, 141f, false); Bench(-38f, 154f, false);
        Railings(P(-85.5f, 126f), P(-65f, 126f)); Railings(P(-58f, 126f), P(-36f, 126f));
        Railings(P(-36f, 126f), P(-36f, 143f)); Railings(P(-36f, 149f), P(-36f, 166f));
        RE4Streets.Lamp(-64.2f, 125.4f, 0f, -1f); RE4Streets.Lamp(-35.4f, 150f, 1f, 0f);
    }

    static Vector2[] Flat(Vector3[] p) { var o = new Vector2[p.Length]; for (int i = 0; i < o.Length; i++) o[i] = V2(p[i].x, p[i].z); return o; }

    /// <summary>Iron park railings from a to b, low enough to vault.</summary>
    static void Railings(Vector3 a, Vector3 b)
    {
        Vector3 d = (b - a).normalized, up = Vector3.up;
        float len = (b - a).magnitude;
        var q = Quaternion.LookRotation(d, up);
        RE4Kit.Solid((a + b) * 0.5f + up * 0.55f, new Vector3(0.12f, 1.1f, len), q, RE4Buildings.Iron).name = "Railings";
        RE4Kit.Box((a + b) * 0.5f + up * 0.11f, new Vector3(0.34f, 0.22f, len), q, RE4Buildings.Stone, 1.5f, true, RE4Kit.Side.None, 0.03f);
        foreach (float y in new[] { 0.36f, 1f }) RE4Kit.Beam(a + up * y, b + up * y, 0.035f, 0.045f, RE4Buildings.Iron);
        int n = Mathf.RoundToInt(len / 0.16f);
        for (int i = 0; i <= n; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)n); RE4Kit.Tube(p + up * 0.2f, p + up * 1.18f, i % 14 == 0 ? 0.035f : 0.011f, RE4Buildings.Iron, i % 14 == 0 ? 6 : 4, true, i % 14 == 0); }
    }

    /// <summary>Kings Circus: a column on a stepped island, the road going round it.</summary>
    static void BuildRoundabout()
    {
        Vector3 c = P(Circus.x, Circus.y, 0f), up = Vector3.up;
        RE4Kit.Lathe(c, up, RE4Streets.Paving, 40, false, true, 2.4f, V2(6f, 0f), V2(6f, 0.17f), V2(0f, 0.17f));
        RE4Kit.SolidPrism(c, c + up * 0.17f, Vector3.right, Vector3.forward, RE4Streets.Paving, Flat(Octagon(Vector3.zero, 5.9f))).name = "Sidewalk";
        // Beds of shrubs in four quarters
        for (int k = 0; k < 4; k++)
        {
            var q = Quaternion.Euler(0f, 45f + k * 90f, 0f);
            Vector3 o = c + q * Vector3.forward * 4.3f;
            RE4Kit.Box(o + up * 0.4f, new Vector3(3f, 0.5f, 1.4f), q, RE4Buildings.Stone, 1.5f, true, RE4Kit.Side.None, 0.04f);
            RE4Kit.Solid(o + up * 0.4f, new Vector3(3f, 0.5f, 1.4f), q, RE4Buildings.Stone).name = "Planter";
            if (RE4CityModels.Has("Leafy bush (upright) green"))
                for (int j = 0; j < 4; j++) RE4CityModels.Place(j % 2 == 0 ? "Leafy bush (mound) dry" : "Leafy bush (upright) green", o + q * new Vector3(-1.05f + j * 0.7f, 0.6f, (j % 2 - 0.5f) * 0.4f), 80f * j + 40f * k, 1.05f);
            else for (int j = 0; j < 6; j++) RE4Kit.Blob(o + q * new Vector3(-1.1f + j * 0.44f, 0.72f, (j % 2 - 0.5f) * 0.5f), new Vector3(0.75f, 0.6f, 0.75f), RE4Buildings.Leaves, 8);
        }
        var stone = RE4Buildings.Stone;
        for (int k = 0; k < 3; k++) RE4Kit.Box(c + up * (0.17f + 0.2f + 0.4f * k), new Vector3(3.6f - 0.7f * k, 0.4f, 3.6f - 0.7f * k), Quaternion.identity, stone, 1.5f, true, RE4Kit.Side.None, 0.04f);
        for (int k = 0; k < 3; k++) RE4Kit.Solid(c + up * (0.17f + 0.2f + 0.4f * k), new Vector3(3.6f - 0.7f * k, 0.4f, 3.6f - 0.7f * k), Quaternion.identity, stone).name = "Monument";
        const float h = 13f;
        RE4Kit.Lathe(c, up, stone, 20, false, true, 1.5f, V2(0.95f, 1.37f), V2(0.95f, 1.7f), V2(0.72f, 1.9f), V2(0.6f, h - 1.2f), V2(0.66f, h - 1.1f), V2(0.9f, h - 0.7f), V2(1.15f, h - 0.5f), V2(1.15f, h), V2(0f, h));
        RE4Kit.Solid(c + up * (1.37f + (h - 1.87f) * 0.5f), new Vector3(1.1f, h - 1.87f, 1.1f), Quaternion.identity, stone).name = "Monument";
        RE4Kit.Solid(c + up * (h - 0.25f), new Vector3(2f, 0.5f, 2f), Quaternion.identity, stone).name = "Monument";
        for (int k = 0; k < 6; k++)
        {
            // Bronze bands up the shaft: something to climb by
            float y = 3.2f + k * 1.5f;
            RE4Kit.Lathe(c + up * y, up, gold, 20, false, true, 1.5f, V2(0.6f, 0f), V2(0.82f, 0.06f), V2(0.82f, 0.18f), V2(0.6f, 0.24f));
            RE4Kit.Solid(c + up * (y + 0.12f), new Vector3(1.5f, 0.2f, 1.5f), Quaternion.identity, gold).name = "Monument";
        }
        RE4Kit.Lathe(c + up * h, up, gold, 14, true, true, 1.5f, V2(0.3f, 0f), V2(0.22f, 0.2f), V2(0.5f, 0.7f), V2(0.6f, 1.2f), V2(0.34f, 1.8f), V2(0.1f, 2.2f), V2(0f, 2.6f));     // an urn with a flame
        // Give way: a ring of dashes
        for (int k = 0; k < 40; k++)
        {
            if (k % 2 == 1) continue;
            var q = Quaternion.Euler(0f, k * 9f, 0f);
            RE4Kit.Box(c + q * Vector3.forward * 10f + up * 0.026f, new Vector3(1.1f, 0.006f, 0.14f), q, RE4Streets.PaintWhite, 3f, false, ~RE4Kit.Side.Top);
        }
        Turned(-66.5f, -51f, 205f, () => Car(0f, 0f, 0f, 3));
        Turned(-49.4f, -61f, 20f, () => Van(0f, 0f, 0f, 1));
        Car(-59f, -36.6f, 10f, 5);
        for (int k = 0; k < 6; k++) { Vector2 p = OnCircle(Circus, 14.7f, 128f + k * 44f); RE4Streets.Bollard(p.x, p.y); }
        Trunk(P(-33f, -66.5f, 0.02f), 6f, 81);
    }

    /// <summary>Harrow Crescent: the green the terrace looks onto, the road round it, and a bridge over the way through.</summary>
    static void BuildGreen()
    {
        // Lawn, half round, with railings and big trees
        const int n = 14;
        var lawn = new Vector2[n + 1];
        for (int k = 0; k <= n; k++) lawn[k] = OnCircle(Green, 16.5f, -180f + k * 180f / n);
        RE4Kit.Ground(0.17f, grass, 4f, lawn);
        var o = new Vector2[n + 1];
        for (int k = 0; k <= n; k++) o[k] = V2(lawn[k].x - Green.x, Green.y - lawn[k].y);
        RE4Kit.SolidPrism(P(Green.x, Green.y, 0f), P(Green.x, Green.y, 0.17f), Vector3.right, Vector3.forward, grass, o).name = "Lawn";
        for (int k = 0; k <= n; k++)
        {
            Vector2 a = lawn[k], b = k == n ? lawn[0] : lawn[k + 1];
            RE4Kit.Beam(P(a.x, a.y, 0.1f), P(b.x, b.y, 0.1f), 0.3f, 0.2f, RE4Buildings.Stone, 1.5f, false, true, 0.02f);
            if (k == n || k == 6 || k == 7) continue;          // (a way in, opposite the passage)
            Railings(P(a.x, a.y, 0.12f), P(b.x, b.y, 0.12f));
        }
        foreach (var (x, s, k) in new[] { (52f, -42f, 91), (57.5f, -47.6f, 92), (73f, -42.5f, 93) }) Trunk(P(x, s, 0.17f), 8f, k);
        Bench(56f, -38f, true); Bench(67f, -38f, true);
        Planter(61.5f, -40.5f, 2f, 2f, 94);
        // The road round: a dashed line, and cars parked against the kerb
        for (int k = 0; k < 24; k += 1)
        {
            float deg = -176f + k * 7.3f;
            Vector2 p = OnCircle(Green, 20.6f, deg);
            RE4Kit.Box(P(p.x, p.y, 0.026f), new Vector3(1.5f, 0.006f, 0.13f), Quaternion.Euler(0f, deg + 90f, 0f), RE4Streets.PaintWhite, 3f, false, ~RE4Kit.Side.Top);
        }
        foreach (var (deg, paint) in new[] { (-160f, 0), (-137f, 2), (-66f, 4), (-32f, 1) })
        {
            Vector2 p = OnCircle(Green, 23.4f, deg);
            Car(p.x, p.y, deg + 180f, paint);           // (nose along the kerb)
        }
        // Over the passage in the middle of the terrace
        Vector2 u = OnCircle(Green, 33f, -96f), v = OnCircle(Green, 33f, -84f);
        Gangway(P(u.x - 0.8f, u.y, 12.05f), P(v.x + 0.8f, v.y, 12.05f), 2f);
        // The mews behind
        foreach (var (x, s) in new[] { (36f, -76f), (58.6f, -78.6f), (84f, -77.4f) }) RubbishHeap(x, s, 2.4f, 2.2f);
        Dumpster(46f, -78.9f, 2f, 1.4f, 1.6f);
        Van(88f, -76f, 118f, 0);
        PalletStack(66.5f, -78.8f, 5);
        BoardFence(40f, -77.8f, 0.12f, 3.4f, 1.15f); BoardFence(72.4f, -80f, 0.12f, 3.4f, 1.9f);
    }

    /// <summary>The avenue at Needle Corner: tram lines, trees, and the gate it used to go out by.</summary>
    static void BuildAvenue()
    {
        Turned(154f, -29f, -45f, () =>
        {
            // Local x runs up the avenue, s across it
            RE4Kit.Ground(0.024f, RE4Streets.Cobbles, 2f, V2(3f, -1.7f), V2(66f, -1.7f), V2(66f, 1.7f), V2(3f, 1.7f));
            foreach (float s in new[] { -0.75f, 0.68f }) RE4Kit.Box(2f, s, 64f, 0.07f, 0.02f, steel, 0.022f, 1.5f, false, false, RE4Kit.Side.Bottom);
            foreach (float x in new[] { 12f, 30f, 52f }) RE4Streets.Lamp(x, x == 30f ? -4.5f : 4.5f, 0f, x == 30f ? 1f : -1f);
            foreach (var (x, k) in new[] { (20f, 101), (42f, 102) }) { Tree(x, -4.9f, k); Tree(x + 4f, 4.9f, k + 10); }
            Tram(24f, 0f);
            Barriers(57f, -3.2f, 3, false, 2.3f);
            Sandbags(56f, 2.2f, 0.8f, 3.2f, 1f);
            Car(37f, 3f, 62f, 2);
            Car(47f, -2.9f, 95f, 4);
            // The gate: two steel leaves in a slab of concrete across the corner
            var slab = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.6f, 0.59f, 0.56f), 0.12f);
            RE4Kit.Box(67f, -12.4f, 1.6f, 24.8f, WallSeen + 0.2f, slab, 0f, 4f, true);
            foreach (float s in new[] { -3.7f, 0.1f })
            {
                RE4Kit.Box(66.8f, s, 0.25f, 3.6f, 5.6f, rust, 0f, 2f, false, true, RE4Kit.Side.None, 0.02f);
                for (int k = 0; k < 5; k++) RE4Kit.Box(66.68f, s + 0.15f, 0.14f, 3.3f, 0.16f, steel, 0.5f + k * 1.15f, 1.5f, false, false);
            }
            RE4Kit.Box(66.7f, -4.5f, 0.4f, 0.7f, 6.4f, yellow ? yellow : steel, 0f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
            RE4Kit.Box(66.7f, 3.8f, 0.4f, 0.7f, 6.4f, yellow ? yellow : steel, 0f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
            RE4Kit.Box(66.6f, -4.5f, 0.5f, 9f, 0.8f, slab, 5.8f, 2f, false, true, RE4Kit.Side.None, 0.04f);
            foreach (float s in new[] { -5.2f, 5.2f }) RE4Kit.Ball(P(66.7f, s, 6f), 0.18f, RedLamp, 10, false);
        });
        RE4Kit.Box(148.2f, -29.4f, 1.8f, 0.16f, 0.006f, RE4Streets.PaintWhite, 0.024f, 3f, false, false, ~RE4Kit.Side.Top);
    }

    /// <summary>A single-deck tram, dead on its rails: its roof is 3.3 m up.</summary>
    static void Tram(float x, float s)
    {
        const float L = 10.5f, W = 2.4f;
        void B(float bx, float bs, float w, float d, float h, Material m, float y, float bevel = 0f) => RE4Kit.Box(x + bx, s + bs, w, d, h, m, y, 1.5f, false, true, RE4Kit.Side.None, bevel);
        Solid(x, s - W * 0.5f, L, W, 2.95f, ochre2, 0.35f).name = "Vehicle";
        B(0f, -W * 0.5f, L, W, 1.05f, ochre2, 0.4f, 0.06f);
        B(0.05f, -W * 0.5f + 0.04f, L - 0.1f, W - 0.08f, 1.45f, cream2, 1.45f);
        B(-0.15f, -W * 0.5f - 0.08f, L + 0.3f, W + 0.16f, 0.16f, dark, 2.9f, 0.05f);
        B(0.6f, -W * 0.5f + 0.4f, L - 1.2f, W - 0.8f, 0.24f, dark, 3.06f, 0.08f);
        B(1.6f, -0.9f, 2f, 1.8f, 0.4f, dark, 0.02f); B(6.9f, -0.9f, 2f, 1.8f, 0.4f, dark, 0.02f);
        for (int k = 0; k < 8; k++)
            foreach (float side in new[] { -W * 0.5f + 0.01f, W * 0.5f - 0.05f }) B(0.45f + k * 1.25f, side, 0.95f, 0.05f, 0.95f, autoGlass, 1.68f);
        foreach (float e in new[] { 0.02f, L - 0.06f }) { B(e, -0.95f, 0.05f, 1.9f, 0.95f, autoGlass, 1.68f); B(e, -0.2f, 0.06f, 0.4f, 0.3f, headlamp, 0.9f); }
        RE4Kit.Tube(P(x + 5f, s, 3.25f), P(x + 8.4f, s, 5.4f), 0.03f, steel, 6);
        RE4Kit.Tube(P(x + 8.4f, s - 0.6f, 5.4f), P(x + 8.4f, s + 0.6f, 5.4f), 0.03f, steel, 6);
    }

    static Material ochre2;

    /// <summary>The Old Lanes: cobbles from wall to wall, a market square with a cross in it, a church and its bell tower.</summary>
    static void BuildSquare()
    {
        RE4Kit.Ground(0.025f, RE4Streets.Cobbles, 2f, V2(-85.5f, -31f), V2(-34f, -23.5f), V2(-32f, 0f), V2(-32f, 124f), V2(-85.5f, 124f));
        // Church: nave with a slate roof, a round window, doors onto the square
        const float x0 = -84.5f, x1 = -75f, s0 = 28f, s1 = 54f, h = 8.4f, ridge = 13f;
        House("L11", h, sandstone, "WWWB", x0, s1, x1, s1, x1, s0, x0, s0);
        Vector3 a = P(x0 - 0.3f, s0 - 0.35f, h), b = P(x0 - 0.3f, s1 + 0.35f, h);
        float wide = x1 - x0 + 0.6f;
        var gable = new[] { V2(0f, 0f), V2(wide, 0f), V2(wide * 0.5f, ridge - h) };
        RE4Kit.Prism(a, b, Vector3.right, Vector3.up, slate, 1.5f, true, gable);
        RE4Kit.SolidPrism(a, b, Vector3.right, Vector3.up, slate, gable).name = "CityBlock";
        foreach (float s in new[] { s0 - 0.4f, s1 + 0.1f })
            for (int k = 0; k < 2; k++)
            {
                Vector3 p = P(k == 0 ? x0 - 0.45f : x1 + 0.45f, s + 0.15f, h - 0.1f), q = P((x0 + x1) * 0.5f, s + 0.15f, ridge + 0.15f);
                RE4Kit.Beam(p, q, 0.42f, 0.3f, RE4Buildings.Stone, 1.5f, false, true, 0.03f);
            }
        for (float s = s0 + 2f; s < s1; s += 5.4f) { RE4Kit.Box(x1, s - 0.45f, 1f, 0.9f, 5.2f, sandstone, 0f, RE4Buildings.PlasterTile, true); RE4Kit.Box(x1, s - 0.5f, 1.1f, 1f, 0.16f, RE4Buildings.Stone, 5.2f, 1.5f, true, true, RE4Kit.Side.None, 0.03f); }
        RE4Kit.Box((x0 + x1) * 0.5f - 0.08f, s1 + 0.1f, 0.16f, 0.16f, 1.6f, RE4Buildings.Stone, ridge + 0.1f); RE4Kit.Box((x0 + x1) * 0.5f - 0.45f, s1 + 0.1f, 0.9f, 0.16f, 0.16f, RE4Buildings.Stone, ridge + 1.1f);
        Campanile(-81.5f, 59f, 25f);

        // Market cross in the middle, stalls round it
        Vector3 c = P(-60f, 41f, 0f), up = Vector3.up;
        for (int k = 0; k < 3; k++)
        {
            RE4Kit.Prism(c + up * (0.3f * k), c + up * (0.3f * k + 0.3f), Vector3.right, Vector3.forward, RE4Buildings.Stone, 1.5f, true, Flat(Octagon(Vector3.zero, 2.6f - 0.6f * k)));
            RE4Kit.SolidPrism(c + up * (0.3f * k), c + up * (0.3f * k + 0.3f), Vector3.right, Vector3.forward, RE4Buildings.Stone, Flat(Octagon(Vector3.zero, 2.6f - 0.6f * k))).name = "Cross";
        }
        RE4Kit.Lathe(c + up * 0.9f, up, RE4Buildings.Stone, 12, false, true, 1.5f, V2(0.4f, 0f), V2(0.4f, 0.5f), V2(0.2f, 0.7f), V2(0.15f, 4f), V2(0.34f, 4.2f), V2(0.34f, 4.4f), V2(0f, 4.4f));
        RE4Kit.Solid(c + up * 3f, new Vector3(0.36f, 4.4f, 0.36f), Quaternion.identity, RE4Buildings.Stone).name = "Cross";
        RE4Pipe.Add(c + up * 1.2f, c + up * 5.2f, 0.17f);
        RE4Kit.Ball(c + up * 5.55f, 0.3f, gold, 12);
        foreach (var (x, s, deg, k) in new[] { (-68f, 33f, 20f, 0), (-53f, 34f, -24f, 1), (-68.5f, 49.5f, -12f, 2), (-53.5f, 48f, 16f, 3), (-60f, 27.5f, 4f, 4), (-60.5f, 54.5f, 176f, 5) }) Turned(x, s, deg, () => Stall(k));
        CafeTable(-49.6f, 43f); CafeTable(-50.2f, 38f); CafeTable(-71f, 41.5f);
        Barrel(-64.6f, 35f, 0.02f); Barrel(-55.6f, 46f, 0.02f); Crate(-66f, 53f, 1.2f, 1.2f, 1.2f, 0.02f); Crate(-57f, 31f, 1.1f, 1.1f, 1.1f, 0.02f);
        // The lanes
        foreach (var (x, s) in new[] { (-61.5f, -16f), (-59.5f, 14.6f), (-57.6f, 80f), (-57.6f, 108f), (-43f, 27.8f), (-40f, 99.4f) }) RubbishHeap(x, s, 2.2f, 1.9f);
        foreach (var (x, s) in new[] { (-62.4f, -8f), (-55.4f, 66f), (-60.6f, 98.6f), (-38f, 54.6f), (-40f, 76.4f) }) { Barrel(x, s, 0.02f); Barrel(x + 0.8f, s + 0.4f, 0.02f); }
        PalletStack(-59.4f, 4.6f, 4); PalletStack(-55f, 100f, 3); PalletStack(-37f, 27.4f, 5);
        BoardFence(-62.6f, 95.2f, 3.2f, 0.12f, 1.15f); BoardFence(-44f, 53.2f, 0.12f, 2.8f, 1.15f);
        // Lanterns zigzagging over the square and the main lane
        Line(P(-75f, 34f, 7.4f), P(-46f, 32f, 6.4f), 1.2f, true);
        Line(P(-46f, 42f, 6.3f), P(-75f, 46f, 7.4f), 1.2f, true);
        Line(P(-75f, 52f, 7.2f), P(-47.4f, 59f, 8f), 1.2f, true);
        Line(P(-62.4f, 11f, 6f), P(-53.4f, 11f, 6f), 0.4f, true);
        Line(P(-65f, 86f, 5.6f), P(-48f, 85f, 6.4f), 0.5f, true);
        Line(P(-65f, 109f, 6f), P(-52f, 110f, 5.8f), 0.5f, true);
        Line(P(-65.6f, -14f, 5f), P(-56f, -13f, 6f), 0.4f, true);
        foreach (var (x, s, dx, ds) in new[] { (-74.2f, 32f, 1f, 0f), (-47.2f, 56f, -1f, 0f) }) RE4Streets.Lamp(x + dx * 0.6f, s, dx, ds);
    }

    /// <summary>Bell tower 5.6 m square, open at the top where the bell hangs: string courses all the way up to climb by.</summary>
    static void Campanile(float cx, float cs, float h)
    {
        const float w = 5.6f;
        float x = cx - w * 0.5f, s = cs - w * 0.5f, belfry = h - 6f;
        RE4Buildings.Body(x, s, w, w, belfry, sandstone, 3);
        RE4Buildings.Trim(x, s, w, w, belfry, true, true, RE4Buildings.Cornice.Full);
        RE4Buildings.Roof(x, s, w, w, belfry, false);
        foreach (float y in new[] { 5.5f, 11f, 15f })
        {
            RE4Buildings.Window(false, x + w, false, cs - 0.7f, y, 1.4f, 2.2f);
            RE4Buildings.Window(true, s + w, false, cx - 0.7f, y, 1.4f, 2.2f);
        }
        for (float y = 2.4f; y < belfry - 1f; y += 1.5f)                                                 // ledges between the courses
        {
            float a = Mathf.RoundToInt(y / 1.5f) % 2 == 0 ? 0.5f : 1.5f;
            var east = new RE4Buildings.Facing(false, x + w, false);
            east.Box(s + a, s + a + 1.2f, 0f, 0.17f, y, y + 0.16f, RE4Buildings.Stone, 1.5f, 0.02f);
            east.Hold(s + a, s + a + 1.2f, 0f, 0.17f, y, y + 0.16f, RE4Buildings.Stone);
        }
        // Belfry: four corner piers, arches between them, a pyramid of slates
        const float pier = 1.1f, tall = 3.6f;
        foreach (float px in new[] { x, x + w - pier })
            foreach (float ps in new[] { s, s + w - pier }) RE4Kit.Box(px, ps, pier, pier, tall, sandstone, belfry, RE4Buildings.PlasterTile, true);
        RE4Kit.Box(x - 0.2f, s - 0.2f, w + 0.4f, w + 0.4f, 0.5f, RE4Buildings.Stone, belfry + tall, 1.5f, true, true, RE4Kit.Side.None, 0.05f);
        Vector3[] foot = { P(x - 0.1f, s - 0.1f, belfry + tall + 0.5f), P(x + w + 0.1f, s - 0.1f, belfry + tall + 0.5f), P(x + w + 0.1f, s + w + 0.1f, belfry + tall + 0.5f), P(x - 0.1f, s + w + 0.1f, belfry + tall + 0.5f) };
        Vector3 tip = P(cx, cs, h + 0.6f);
        var peak = new Vector3[4];
        for (int k = 0; k < 4; k++)
        {
            Vector3 a = foot[k], b = foot[(k + 1) % 4];
            peak[k] = Vector3.Lerp(tip, a, 0.03f);
            RE4Kit.Quad(a, tip, tip, b, (a + b) * 0.5f - P(cx, cs, belfry), slate, 1.5f);
        }
        RE4Kit.SolidFrustum(foot, peak, slate).name = "CityBlock";
        RE4Kit.Tube(tip - Vector3.up * 0.2f, tip + Vector3.up * 1.8f, 0.04f, gold, 6);
        RE4Kit.Ball(tip + Vector3.up * 0.5f, 0.2f, gold, 10);
        Vector3 hang = P(cx, cs, belfry + tall);
        RE4Kit.Lathe(hang - Vector3.up * 2.1f, Vector3.up, gold, 18, true, true, 1.5f, V2(0.95f, 0f), V2(0.8f, 0.2f), V2(0.62f, 0.6f), V2(0.52f, 1.1f), V2(0.3f, 1.4f), V2(0f, 1.46f));
        RE4Kit.Beam(P(x + pier, cs, belfry + tall - 0.45f), P(x + w - pier, cs, belfry + tall - 0.45f), 0.24f, 0.26f, frameWood, 1.2f, true);
    }

    /// <summary>A market stall round plan (0, 0): counter, frame, striped canvas with room under it, what's left of the stock.</summary>
    static void Stall(int seed)
    {
        const float w = 3.2f, d = 1.9f;
        Solid(-w * 0.5f, 0f, w, 0.9f, 0.95f, crate, 0.02f).name = "Stall";
        // From Blender: its awning is where the cloth below is
        bool model = seed % 3 != 2 && RE4CityModels.Fit("Market stall", P(0f, 0.1f, 0.02f), Quaternion.Euler(0f, 180f, 0f), new Vector3(w + 0.4f, 2.76f, d + 0.6f));
        if (!model) Boards(w, d);
        Vector3 a = P(-w * 0.5f - 0.2f, -d * 0.5f - 0.2f, 2.8f), b = P(w * 0.5f + 0.2f, -d * 0.5f - 0.2f, 2.8f), e = P(w * 0.5f + 0.2f, d * 0.5f + 0.4f, 2.25f), f = P(-w * 0.5f - 0.2f, d * 0.5f + 0.4f, 2.25f);
        var canvas = seed % 2 == 0 ? RE4Buildings.Stripes : seed % 4 == 1 ? cloth2 : cloth1;
        if (!model) RE4Kit.Quad(a, b, e, f, Vector3.up, canvas, 1.6f);
        if (!model) RE4Kit.Quad(a - Vector3.up * 0.02f, b - Vector3.up * 0.02f, e - Vector3.up * 0.02f, f - Vector3.up * 0.02f, Vector3.down, canvas, 1.6f);
        if (!model) RE4Kit.Quad(f, e, e - Vector3.up * 0.28f, f - Vector3.up * 0.28f, Vector3.back, canvas, 1.6f, false);
        Vector3 run = (e + f) * 0.5f - (a + b) * 0.5f;
        var cloth = RE4Kit.Solid((a + e) * 0.5f - Vector3.up * 0.03f, new Vector3(w + 0.4f, 0.05f, run.magnitude), Quaternion.LookRotation(run.normalized, Vector3.up), canvas);
        cloth.name = "Awning";
        cloth.AddComponent<RE4Soft>();
        for (int k = 0; k < 4 && !model; k++)
        {
            float x = -1.25f + k * 0.72f;
            RE4Kit.Box(x, 0.16f, 0.58f, 0.5f, 0.2f, crate, 0.95f, 1.2f, false, true, RE4Kit.Side.None, 0.015f);
            for (int j = 0; j < 5; j++) RE4Kit.Ball(P(x + 0.12f + 0.17f * (j % 3), 0.28f + 0.2f * (j / 3), 1.16f), 0.075f, (k + seed) % 3 == 0 ? coral : (k + seed) % 3 == 1 ? ochre : sage, 6, false);
        }
    }

    static void Boards(float w, float d)
    {
        RE4Kit.Box(-w * 0.5f, 0.05f, w, 0.8f, 0.85f, crate, 0.02f, 1.2f);
        RE4Kit.Box(-w * 0.5f - 0.05f, 0f, w + 0.1f, 0.9f, 0.08f, plank, 0.87f, 1.5f, false, true, RE4Kit.Side.None, 0.01f);
        foreach (float x in new[] { -w * 0.5f, w * 0.5f })
            foreach (float s in new[] { -d * 0.5f, d * 0.5f }) Bar(P(x, s, 0.02f), P(x, s, s < 0f ? 2.7f : 2.3f), 0.035f, frameWood, 6);
    }

    // ------------------------------------------------------------------ The ring road

    /// <summary>
    /// The four streets round the block bend and narrow too: an island in the middle of each corner to go round, and kerbs
    /// that swell out into the carriageway with trees and parking bays between them.
    /// </summary>
    static void BuildRingRoad()
    {
        // Islands at the corners, each with something different on it (none at the south-west: you start there)
        Island(-0.6f, -0.6f, 3.1f, 0); Island(125.6f, -0.6f, 3.1f, 1); Island(125.6f, 90.8f, 3.1f, 2);
        // Kerbs swelling out from alternate sides, so that no street runs straight through
        const float n0 = -8f, n1 = 7.1f, s0 = 83.1f, s1 = 98.1f, w0 = -8f, w1 = 7.1f, e0 = 118.1f, e1 = 133f;
        BuildOut(true, n0, 1f, 17.5f, 11.5f, 0); BuildOut(true, n1, -1f, 50f, 13f, 1); BuildOut(true, n0, 1f, 73f, 12f, 2); BuildOut(true, n1, -1f, 91f, 11f, 3);
        BuildOut(true, s1, -1f, 19f, 11f, 4); BuildOut(true, s0, 1f, 42f, 13f, 5); BuildOut(true, s1, -1f, 87f, 12f, 6); BuildOut(true, s0, 1f, 103f, 10f, 7);
        BuildOut(false, w0, 1f, 25f, 8.6f, 8); BuildOut(false, w1, -1f, 37f, 11f, 9); BuildOut(false, w0, 1f, 53f, 12f, 10);
        BuildOut(false, e1, -1f, 19.5f, 11f, 11); BuildOut(false, e0, 1f, 31f, 7.4f, 12); BuildOut(false, e1, -1f, 45f, 12f, 13); BuildOut(false, e0, 1f, 61f, 12f, 14);
    }

    /// <summary>
    /// A piece of pavement built out into the road from the kerb line at <paramref name="kerb"/> (towards <paramref name="sign"/>),
    /// from a for len metres along the street: a tree, somewhere to sit or a bed of shrubs, bollards at the corners.
    /// </summary>
    static void BuildOut(bool alongX, float kerb, float sign, float a, float len, int seed)
    {
        const float deep = 3.9f, taper = 2.4f, y = 0.15f;
        Vector2 At(float along, float off) => alongX ? V2(a + along, kerb + sign * off) : V2(kerb + sign * off, a + along);
        Vector2[] c = { At(0f, 0f), At(taper, deep), At(len - taper, deep), At(len, 0f) }, o = new Vector2[4];
        for (int i = 0; i < 4; i++) o[i] = V2(c[i].x - c[0].x, c[0].y - c[i].y);
        Vector3 foot = P(c[0].x, c[0].y);
        RE4Kit.SolidPrism(foot, foot + Vector3.up * y, Vector3.right, Vector3.forward, RE4Streets.Paving, o).name = "Sidewalk";
        RE4Kit.Ground(y, RE4Streets.Paving, 2.4f, c);
        for (int i = 0; i < 3; i++) RE4Kit.Beam(P(c[i].x, c[i].y, 0.08f), P(c[i + 1].x, c[i + 1].y, 0.08f), 0.26f, 0.17f, RE4Streets.KerbStone, 1f, false, true, 0.02f);
        foreach (float along in new[] { taper + 0.3f, len - taper - 0.3f }) { Vector2 b = At(along, deep - 0.45f); RE4Streets.Bollard(b.x, b.y); }
        float mid = len * 0.5f;
        if (seed % 3 == 1 && len > 10f)
        {
            // A long bed with two trees in it: to vault, or to run along
            Vector2 p = At(mid - 2.6f, 1.5f), q = At(mid + 2.6f, 2.9f);
            Planter(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Abs(q.x - p.x), Mathf.Abs(q.y - p.y), 140 + seed);
            return;
        }
        Vector2 t = At(mid, 2.1f), s = At(mid + (seed % 2 == 0 ? 2.3f : -2.3f), 2.2f);
        Tree(t.x, t.y, 150 + seed);
        if (len > 9f) Bench(s.x, s.y, alongX);
    }

    static void Island(float x, float s, float r, int kind)
    {
        Vector3 c = P(x, s, 0f), up = Vector3.up;
        RE4Kit.Lathe(c, up, RE4Streets.KerbStone, 32, false, true, 1f, V2(r, 0f), V2(r, 0.165f), V2(r - 0.25f, 0.165f));
        RE4Kit.Lathe(c, up, RE4Streets.Cobbles, 32, false, false, 2f, V2(r - 0.25f, 0.16f), V2(0f, 0.16f));
        RE4Kit.SolidPrism(c, c + up * 0.16f, Vector3.right, Vector3.forward, RE4Streets.Cobbles, Flat(Octagon(Vector3.zero, r))).name = "Sidewalk";
        for (int k = 0; k < 20; k++)
        {
            var q = Quaternion.Euler(0f, k * 18f, 0f);
            RE4Kit.Box(c + q * Vector3.forward * (r + 0.55f) + up * 0.026f, new Vector3(0.6f, 0.006f, 0.12f), q, RE4Streets.PaintWhite, 3f, false, ~RE4Kit.Side.Top);
        }
        switch (kind)
        {
            case 0:         // a clock on a post
                RE4Kit.Lathe(c + up * 0.16f, up, sage2, 12, false, true, 1f, V2(0.55f, 0f), V2(0.55f, 0.3f), V2(0.3f, 0.45f), V2(0.24f, 1.2f), V2(0.13f, 1.35f), V2(0.11f, 3.9f), V2(0.24f, 4.05f), V2(0f, 4.05f));
                RE4Kit.Box(c + up * 4.65f, new Vector3(0.9f, 0.95f, 0.9f), Quaternion.identity, sage2, 1f, true, RE4Kit.Side.None, 0.06f);
                RE4Kit.Solid(c + up * 4.65f, new Vector3(0.9f, 0.95f, 0.9f), Quaternion.identity, sage2).name = "Clock";
                RE4Kit.Solid(c + up * 2.1f, new Vector3(0.3f, 4f, 0.3f), Quaternion.identity, sage2).name = "Clock";
                RE4Pipe.Add(c + up * 0.6f, c + up * 4.1f, 0.12f);
                for (int k = 0; k < 4; k++) { Vector3 d = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward; RE4Kit.Lathe(c + up * 4.68f + d * 0.445f, d, white, 20, false, false, 1f, V2(0.36f, 0f), V2(0.36f, 0.02f), V2(0f, 0.02f)); RE4Kit.Beam(c + up * 4.68f + d * 0.48f, c + up * 4.93f + d * 0.48f, 0.03f, 0.03f, dark, 1.5f, false, false); RE4Kit.Beam(c + up * 4.68f + d * 0.48f, c + up * 4.7f + d * 0.48f + Vector3.Cross(up, d) * 0.18f, 0.03f, 0.03f, dark, 1.5f, false, false); }
                RE4Kit.Lathe(c + up * 5.12f, up, sage2, 4, false, true, 1f, V2(0.7f, 0f), V2(0.1f, 0.5f), V2(0f, 0.8f));
                break;
            case 1:         // a big plane tree in a round bed
                RE4Kit.Lathe(c, up, RE4Buildings.Stone, 20, false, true, 1.5f, V2(1.5f, 0.1f), V2(1.5f, 0.55f), V2(1.2f, 0.6f), V2(1.2f, 0.5f), V2(0f, 0.5f));
                RE4Kit.SolidPrism(c, c + up * 0.58f, Vector3.right, Vector3.forward, RE4Buildings.Stone, Flat(Octagon(Vector3.zero, 1.5f))).name = "Planter";
                Trunk(c + up * 0.5f, 7.6f, 121);
                break;
            default:        // an old field gun on a plinth
            {
                var q = Quaternion.Euler(0f, -45f, 0f);
                RE4Kit.Box(c + up * 0.45f, new Vector3(1.9f, 0.6f, 2.7f), q, RE4Buildings.Stone, 1.5f, true, RE4Kit.Side.None, 0.05f);
                RE4Kit.Solid(c + up * 0.45f, new Vector3(1.9f, 0.6f, 2.7f), q, RE4Buildings.Stone).name = "Monument";
                Vector3 m = c + up * 1.35f, f = q * Quaternion.Euler(-16f, 0f, 0f) * Vector3.forward;
                RE4Kit.Lathe(m - f * 0.9f, f, dark, 14, false, true, 1f, V2(0f, -0.14f), V2(0.1f, -0.1f), V2(0.2f, 0f), V2(0.2f, 0.7f), V2(0.15f, 0.75f), V2(0.11f, 2.1f), V2(0.15f, 2.15f), V2(0.15f, 2.3f), V2(0.07f, 2.3f), V2(0.07f, 1.6f));
                foreach (float k in new[] { -0.55f, 0.55f }) RE4Kit.Lathe(c + up * 1.25f + q * Vector3.right * k, q * Vector3.right, frameWood, 16, false, true, 1f, V2(0.38f, -0.05f), V2(0.5f, -0.05f), V2(0.5f, 0.05f), V2(0.38f, 0.05f));
                foreach (float k in new[] { -0.55f, 0.55f }) for (int j = 0; j < 4; j++) { Vector3 d = q * Quaternion.Euler(j * 45f, 0f, 0f) * Vector3.up * 0.4f; RE4Kit.Tube(c + up * 1.25f + q * Vector3.right * k - d, c + up * 1.25f + q * Vector3.right * k + d, 0.03f, frameWood, 5, false); }
                RE4Kit.Tube(c + up * 1.25f - q * Vector3.right * 0.6f, c + up * 1.25f + q * Vector3.right * 0.6f, 0.06f, dark, 8);
                RE4Kit.Beam(m - f * 0.5f - up * 0.25f, c + up * 0.8f - q * Vector3.forward * 1.25f, 0.3f, 0.12f, frameWood);
                RE4Kit.Solid(c + up * 1.2f, new Vector3(1f, 0.9f, 1.2f), q, dark).name = "Monument";
                break;
            }
        }
    }

    // ------------------------------------------------------------------ From roof to roof

    /// <summary>
    /// Ways between roofs, from (x0, s0) at height y0 to (x1, s1) at y1, each end on the edge of its roof: G steel steps,
    /// B boards, Z a zipline (downhill, its ends a little way in). Whatever stands on the roofs keeps clear of the ends.
    /// </summary>
    static readonly (char kind, float x0, float s0, float y0, float x1, float s1, float y1)[] Links =
    {
        // Over the back lanes, from the ring
        ('G', 15f, -24f, 10f, 15f, -34f, 7f),               // N1 – H10
        ('G', 127.5f, -24f, 18f, 127.5f, -34f, 12f),        // N4 – H15
        ('G', 148.2f, -24f, 13f, 148.2f, -34f, 18f),        // NE – N1
        ('G', 149f, 45f, 8f, 159f, 45f, 11f),               // E2 – W2
        ('G', 149f, 72f, 12f, 159f, 72f, 14f),              // E3 – W3
        ('G', 149f, 90f, 5f, 159f, 90f, 7f),                // E4 – W4
        ('G', 126f, 114f, 12f, 126f, 124f, 9f),             // S5 – V7
        ('Z', 60f, 113.2f, 16f, 60f, 130f, 9f),               // S3 – V5
        ('G', 28f, 114f, 11f, 28f, 124f, 12f),              // S2 – V4
        ('G', 10.5f, 114f, 6f, 10.5f, 124f, 8f),                  // S1 – V2
        ('G', -24f, 92f, 16f, -34f, 92f, 10f),              // W4 – L5
        ('G', -24f, 62f, 6f, -34f, 62f, 12f),               // W3 – L4
        ('G', -24f, 40f, 11f, -34f, 40f, 7f),               // W2 – L3
        ('B', -24f, 12f, 11f, -27.4f, 12f, 11.4f),          // W1 – L2: the middle is missing
        ('B', -34f, 12f, 11f, -30.8f, 12f, 11.2f),
        // Round the outside, clockwise from the circus
        ('G', -37f, -54.4f, 12f, -37f, -62.9f, 13f),        // K6 – K5
        ('G', -37.6f, -42.7f, 12f, -42.8f, -37.5f, 9f),     // K6 – K7
        ('G', -24f, -42f, 12f, -18f, -42f, 9f),             // K6 – H9
        ('B', 2f, -40f, 9.02f, 6f, -40f, 7.02f),            // H9 – H10
        ('B', 17f, -40f, 7f, 24.3f, -40.5f, 9f),            // H10 – H1
        ('G', 99.1f, -71f, 12f, 88f, -64.2f, 10f),          // H16 – H6
        ('Z', 132.5f, -44f, 12f, 127.5f, -66f, 9f),             // H15 – H17
        ('G', 147f, -72f, 15f, 154f, -72f, 11f),            // H18 – N2
        ('Z', 163.5f, -47f, 18f, 175f, -36f, 14f),          // N1 – N3
        ('Z', 166f, -24f, 14f, 166f, -2f, 9f),              // N3 – W1
        ('B', 165f, 17f, 9f, 165f, 21f, 11f),               // W1 – W2
        ('Z', 168f, 63f, 14f, 166f, 44f, 11f),              // W3 – W2
        ('G', 154f, 128f, 11f, 160.2f, 123f, 12f),          // V8 – W5
        ('B', 131f, 131f, 9f, 137f, 131f, 11f),             // V7 – V8
        ('G', 101f, 132f, 14f, 109f, 132f, 9f),             // V6 – V7
        ('G', 71f, 127.6f, 9f, 79f, 127.6f, 14f),               // V5 – V6
        ('G', 45f, 130f, 12f, 53f, 130f, 9f),               // V4 – V5
        ('G', 14f, 131f, 8f, 21f, 131f, 12f),               // V2 – V4
        ('B', -8f, 131f, 10f, -3f, 131f, 8f),               // V1 – V2
        ('G', -34f, 119f, 8f, -30f, 126f, 10f),             // L6 – V1
        ('B', -44f, 97f, 10f, -44f, 102f, 8f),              // L5 – L6
        ('G', -40f, 24.3f, 11f, -40f, 30.5f, 7f),           // L2 – L3
        ('G', -45f, 0.4f, 9f, -45f, 5.6f, 11f),             // L1 – L2
        ('B', -45f, -24f, 9f, -45f, -19f, 9f),              // K7 – L1
        // Up onto the railway
        ('B', -9f, 152.9f, 7f, -7.6f, 158.7f, 7.25f),       // V3
        ('B', 54.4f, 138f, 9f, 54.4f, 145.6f, 7.25f),           // V5
        ('B', 86f, 160.6f, 8f, 86.3f, 153.9f, 7.25f),       // V12
        ('B', 145f, 151.4f, 6f, 143.7f, 157.6f, 7.25f),     // V9
    };

    static void BuildRoofLinks()
    {
        foreach (var l in Links)
        {
            Vector3 a = P(l.x0, l.s0, l.y0), b = P(l.x1, l.s1, l.y1), d = b - a;
            d.y = 0f;
            d = d.normalized * 0.4f;
            Vector3 up = Vector3.up * 0.04f;
            if (l.kind == 'Z') { RE4Zipline.Create(a, b); continue; }
            // At the higher end it levels out before the edge: over the cornice, not up against it
            Vector3 p = a - d + up, q = b + d + up;
            void Lay(Vector3 from, Vector3 to, bool cleats)
            {
                if (l.kind == 'G') Gangway(from, to, 1.6f);
                else Boards(from, to, 0.96f, 4, 0.05f, cleats);
            }
            if (Mathf.Abs(l.y1 - l.y0) > 0.3f)
            {
                Vector3 knee = l.y1 > l.y0 ? b - d * 2.2f + up : a + d * 2.2f + up;
                if (l.y1 > l.y0) { Lay(knee, q, false); q = knee; } else { Lay(p, knee, false); p = knee; }
            }
            Lay(p, q, Mathf.Abs(l.y1 - l.y0) > 0.6f);
        }
        // Where it's too far to jump: bars to swing on, decks to climb, something soft underneath
        RE4Bar.Create(P(-44f, 75.6f, 13.3f), P(-40f, 75.6f, 13.3f), 0f);                                  // L4 – L5
        Scaffold(-42f, 51.6f, 4f, 2.2f, 8.7f); Scaffold(-42f, 54.6f, 4f, 2.2f, 10.4f, 0.02f, true);        // L3 – L4
        Scaffold(162f, 106.6f, 4f, 2.2f, 8.7f); Scaffold(166.6f, 106.6f, 2.4f, 2.2f, 10.4f, 0.02f, true);  // W4 – W5
        Scaffold(164f, -61f, 2.6f, 2.2f, 12.7f); Scaffold(164f, -58.4f, 2.6f, 2.2f, 14.4f); Scaffold(167f, -58.4f, 2.6f, 2.2f, 16.2f, 0.02f, true);   // N2 – N1
        Mattresses(170.5f, -66.4f, 2.8f, 2.8f, 11f);
        Mattresses(141f, 145f, 2.8f, 2.8f, 6f);                                                            // V8 – V9
        foreach (var (x, s) in new[] { (-38f, 54f), (164f, 81f), (105f, 133.4f), (133f, 135f), (50f, 133f), (17.6f, 133f), (-41f, -21.6f), (12.8f, -56f), (157f, -59f) }) RubbishHeap(x, s, 2.4f, 2.2f);
    }

    // ------------------------------------------------------------------ All of it

    static void BuildSights()
    {
        Material Paint(float r, float g, float b, float gloss) { var m = Prims.Lit(new Color(r, g, b)); RE4Streets.SetGloss(m, gloss); return m; }
        sage2 = Paint(0.12f, 0.2f, 0.16f, 0.45f);
        wine2 = Paint(0.26f, 0.06f, 0.06f, 0.6f);
        cream2 = Paint(0.62f, 0.56f, 0.42f, 0.5f);
        ochre2 = Paint(0.5f, 0.3f, 0.07f, 0.55f);
        Sfx.SetSurface(Sfx.Surface.Metal, sage2, wine2, cream2, ochre2, gold);

        BuildRoundabout();
        BuildGreen();
        BuildAvenue();
        BuildCanalSide();
        BuildGasworks();
        BuildViaduct();
        BuildPark();
        BuildSquare();
        BuildRingRoad();
        BuildRoofLinks();
        DistrictProps();
    }

    /// <summary>What was left standing about in the outer streets.</summary>
    static void DistrictProps()
    {
        // North: the back street between the circus and the mews
        Car(-14f, -60.6f, 88f, 2); Car(3f, -56.4f, 272f, 4); Barriers(-30f, -60.6f, 3, true, 2.3f);
        Car(112f, -57f, 60f, 0); Van(128f, -56.4f, 268f, 3); Car(143f, -57f, 95f, 1);
        Crate(20.5f, -56f, 1.2f, 1.2f, 1.2f, 0.02f); Barrel(22.4f, -55.2f, 0.02f);
        Dumpster(104f, -54f, 2f, 1.4f, 1.6f); PalletStack(149.6f, -66f, 5); Barrel(150.4f, -58f, 0.02f);
        // East
        Car(184f, -18f, 100f, 5); Car(200.5f, -40.8f, 92f, 3); Van(178f, 119f, 60f, 1); PalletStack(188.4f, -17f, 4);
        Barriers(162f, -14.4f, 3, true, 2.3f);
        // South: along the viaduct
        Car(30f, 158.4f, 74f, 0); Car(74f, 144f, 94f, 2); Car(116f, 163.2f, 104f, 4); Van(-2f, 141f, 88f, 2); Car(133.6f, 141f, 2f, 1);
        Barriers(46.6f, 143f, 2, true, 2.2f); Sandbags(104f, 146f, 0.8f, 3f, 1f); Dumpster(-24f, 140.4f, 2f, 1.4f, 1.6f);
        PalletStack(-31.6f, 150f, 6); Crate(48f, 146.6f, 1.2f, 1.2f, 1.2f, 0.02f);
        foreach (var (x, s, k) in new[] { (18f, 141f, 131), (-32f, 141.6f, 132), (75f, 163f, 133), (100f, 166f, 134) }) Trunk(P(x, s, 0.02f), 5.8f, k);
        foreach (var (x, s, dx, ds) in new[] { (-6f, 157f, 0f, -1f), (32f, 147.5f, 0f, -1f), (73f, 154.8f, 0f, 1f), (118f, 151.6f, 0f, -1f) }) RE4Streets.Lamp(x, s, dx, ds);
        // Old Lanes
        Van(-66f, 122.6f, 84f, 4);
        ScatterLitter(40, -30f, 140f, -62f, -54f, 0.02f, 1); ScatterLitter(40, -30f, 150f, 139f, 146f, 0.02f, 2); ScatterLitter(40, -74f, -48f, 26f, 60f, 0.03f, 3);
        ScatterLitter(30, 174f, 180f, -8f, 116f, 0.03f, 4); ScatterLitter(24, -76f, -42f, -72f, -44f, 0.03f, 5); ScatterLitter(24, 42f, 84f, -34f, -28f, 0.02f, 6);
        // Rain
        var rng = new System.Random(199);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int id = 400;
        void Wet(int n, float x0, float x1, float s0, float s1, float y) { for (int k = 0; k < n; k++, id++) RE4Surfaces.Puddle(R(x0, x1), R(s0, s1), R(0.7f, 2.1f), y + 0.0004f * (id % 8), id); }
        Wet(6, -28f, 16f, -61f, -56f, 0.0295f); Wet(5, 104f, 148f, -60f, -54f, 0.0295f); Wet(5, -26f, 10f, 139f, 143f, 0.0295f); Wet(6, 24f, 126f, 146f, 148f, 0.0295f);
        Wet(6, -72f, -50f, 28f, 56f, 0.034f); Wet(4, -63f, -58f, 78f, 116f, 0.034f); Wet(5, 173f, 179f, 0f, 110f, 0.032f); Wet(6, 40f, 86f, -32f, -28f, 0.0295f);
        Wet(5, 152f, 156f, -10f, 116f, 0.0295f); Wet(5, -31f, -27f, -10f, 116f, 0.0295f); Wet(4, -70f, -46f, -50f, -46f, 0.0295f);
    }

    static void ScatterLitter(int n, float x0, float x1, float s0, float s1, float y, int seed)
    {
        var rng = new System.Random(808 + seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (int k = 0; k < n; k++)
        {
            var q = Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f));
            RE4Kit.Panel(P(R(x0, x1), R(s0, s1), y + 0.012f + 0.004f * (k % 5)), q * Vector3.up, R(0.15f, 0.34f), R(0.12f, 0.26f), k % 3 == 0 ? cardboard : paper, false, null, q * Vector3.forward);
        }
    }

    /// <summary>The dead of the outer districts: they only wake up when you reach them.</summary>
    static void DistrictDead(System.Func<float, float, RE4Target> z)
    {
        foreach (var (x, s) in new[]
        {
            (-60f, -47f), (-48f, -66f), (60f, -66f), (80f, -61f), (40f, -56f), (5f, -58f), (176f, -56f), (168f, -12f), (176f, 48f), (189f, 76f), (195.5f, 100f),
            (178f, 162f), (30f, 150f), (92f, 144.6f), (-20f, 141f), (-50f, 158f), (-64f, 131f), (-66f, 38f), (-56f, 50f), (-60f, 88f), (-61f, -12f),
        }) z(x, s);
        RE4Target.CreateZombie(P(CanalAt(50f), 50f, CanalBed), 180f, 77).aggroRange = 14f;
    }
}
