using UnityEngine;

/// <summary>
/// "Block 01 — Market Quarter": the city block from the level design mockup (plan + section).
/// 125 × 90 m. Ground combat route (Mill Lane → plaza → market hall → service yard → alley)
/// with a rooftop parkour layer (shop roofs → hall roof → tenements → clock tower) and 4 grapple points.
/// An outer ring of buildings lines the far side of the surrounding streets, backed by a service alley
/// and the 50 m boundary walls.
///
/// Coordinates follow the plan: x = metres east of the block's NW corner, s = metres south of it.
/// </summary>
public static class RE4CityBlock
{
    /// <summary>World position of the block's north-west corner (block is centred on the world origin).</summary>
    public static readonly Vector3 Origin = new Vector3(-62.5f, 0f, 45f);
    public const float Width = 125f, Depth = 90f;
    /// <summary>Width of the streets that ring the block.</summary>
    public const float StreetMargin = 8f;
    /// <summary>The outer ring of buildings stands between these distances out from the block.</summary>
    public const float RingNear = 10f, RingFar = 24f;
    /// <summary>The boundary walls stand this far out from the block, behind the outer ring's back alley.</summary>
    public const float WallMargin = 30f, WallHeight = 50f, WallThickness = 2f;

    public static bool Built { get; private set; }
    /// <summary>South-west corner (Canal Road / Mill Lane), facing north.</summary>
    public static Vector3 PlayerSpawn => P(3f, 86f, 0.1f);

    /// <summary>True if a world point is on the playable side of the boundary walls.</summary>
    public static bool InsideWalls(Vector3 p, float inset = 0.5f) =>
        p.x > Origin.x - WallMargin + inset && p.x < Origin.x + Width + WallMargin - inset &&
        p.z < Origin.z + WallMargin - inset && p.z > Origin.z - Depth - WallMargin + inset;

    /// <summary>True if a world point is inside the block's footprint (plus a margin).</summary>
    public static bool Contains(Vector3 p, float margin = 5f) =>
        p.x > Origin.x - margin && p.x < Origin.x + Width + margin &&
        p.z < Origin.z + margin && p.z > Origin.z - Depth - margin;

    /// <summary>Plan coordinates → world position (at height y).</summary>
    public static Vector3 P(float x, float s, float y = 0f) => Origin + new Vector3(x, y, -s);

    static Material road, pavement, low, mid, mid2, high, tower, glass, dark, steel, crate, awning, window, water;

    /// <summary>Solid box: north-west corner at (x, s), w wide (east), d deep (south), h tall, starting at height y.</summary>
    static GameObject Box(float x, float s, float w, float d, float h, Material m, float y = 0f, bool collide = true)
    {
        var go = Prims.Make(PrimitiveType.Cube, null, P(x + w * 0.5f, s + d * 0.5f, y + h * 0.5f),
                            new Vector3(w, h, d), m, collide);
        go.name = "CityBlock";
        return go;
    }

    public static void Build()
    {
        road = Prims.Lit(new Color(0.32f, 0.32f, 0.33f));
        pavement = Prims.Lit(new Color(0.72f, 0.7f, 0.66f));
        low = Prims.Lit(new Color(0.79f, 0.76f, 0.71f));   // 4–6 m
        mid = Prims.Lit(new Color(0.74f, 0.71f, 0.66f));   // 8 m
        mid2 = Prims.Lit(new Color(0.66f, 0.63f, 0.58f));  // 10 m
        high = Prims.Lit(new Color(0.43f, 0.4f, 0.36f));   // 12 m
        tower = Prims.Lit(new Color(0.25f, 0.23f, 0.2f));  // 24 m
        glass = Prims.Lit(new Color(0.75f, 0.82f, 0.87f));
        dark = Prims.Lit(new Color(0.14f, 0.14f, 0.15f));
        steel = Prims.Lit(new Color(0.3f, 0.32f, 0.36f));
        crate = Prims.Lit(new Color(0.5f, 0.38f, 0.22f));
        awning = Prims.Lit(new Color(0.76f, 0.25f, 0.05f));
        window = Prims.Lit(new Color(0.18f, 0.22f, 0.27f));
        water = Prims.Lit(new Color(0.55f, 0.7f, 0.8f));

        // ---- Ground: road out to the walls, raised pavement inside ----
        Box(-WallMargin, -WallMargin, Width + 2f * WallMargin, Depth + 2f * WallMargin, 0.02f, road);
        Box(7f, 7f, 111f, 76f, 0.15f, pavement);

        BuildTower();
        BuildTenements();
        BuildWarehouse();
        BuildPlaza();
        BuildMarketHall();
        BuildShops();
        BuildConstructionSite();
        BuildOuterRing();
        BuildBoundaryWalls();
        SpawnEnemies();
        Built = true;
    }

    // ------------------------------------------------------------------ Outer ring (across the streets)

    enum Side { North, South, West, East }

    /// <summary>
    /// A row of buildings on each side, across the street from the block, with 6 m cross-streets
    /// through to the back alley. Corner buildings fill the four corners.
    /// <c>Side</c> passed to <see cref="RingBuilding"/> is the direction its street face points.
    /// Each entry is (start, length, height); start/length run along the side (x for N/S, s for W/E).
    /// </summary>
    static void BuildOuterRing()
    {
        float n = RingNear, f = RingFar;

        // Corners (14 × 14)
        RingBuilding(-f, -f, f - n, f - n, 15f, high, Side.South, fireEscape: false);
        RingBuilding(Width + n, -f, f - n, f - n, 13f, mid2, Side.South, fireEscape: false);
        RingBuilding(-f, Depth + n, f - n, f - n, 9f, mid, Side.North, fireEscape: false);
        RingBuilding(Width + n, Depth + n, f - n, f - n, 16f, tower, Side.North, fireEscape: true);

        // North row (faces south onto the north street)
        Row(Side.North, new[] { (-4f, 24f, 10f), (26f, 22f, 10f), (54f, 30f, 7f), (90f, 39f, 18f) });
        // South row (faces north onto Canal Road)
        Row(Side.South, new[] { (-4f, 18f, 6f), (20f, 26f, 11f), (52f, 20f, 16f), (78f, 24f, 8f), (108f, 21f, 12f) });
        // West row (faces east onto Mill Lane)
        Row(Side.West, new[] { (-4f, 30f, 11f), (32f, 20f, 11f), (58f, 14f, 6f), (78f, 16f, 16f) });
        // East row (faces west onto the east street)
        Row(Side.East, new[] { (-4f, 22f, 14f), (24f, 28f, 8f), (58f, 18f, 12f), (82f, 12f, 5f) });

        // Footbridges over two cross-streets between equal-height roofs (grapple across the rest)
        Box(20f, -18f, 6f, 2f, 0.3f, steel, 10f);        // north row, 10 m roofs
        Box(-18f, 26f, 2f, 6f, 0.3f, steel, 11f);        // west row, 11 m roofs
    }

    static void Row(Side side, (float start, float len, float h)[] blds)
    {
        Material[] mats = { mid, high, low, mid2 };
        for (int i = 0; i < blds.Length; i++)
        {
            var (a, len, h) = blds[i];
            var m = h >= 14f ? high : h <= 7f ? low : mats[(i + (int)side) % mats.Length];
            bool fe = h >= 9f && i % 2 == 0;
            float dep = RingFar - RingNear;
            switch (side) // each row faces back toward the block
            {
                case Side.North: RingBuilding(a, -RingFar, len, dep, h, m, Side.South, fe); break;
                case Side.South: RingBuilding(a, Depth + RingNear, len, dep, h, m, Side.North, fe); break;
                case Side.West: RingBuilding(-RingFar, a, dep, len, h, m, Side.East, fe); break;
                case Side.East: RingBuilding(Width + RingNear, a, dep, len, h, m, Side.West, fe); break;
            }
        }
    }

    /// <summary>
    /// One outer-ring building: body, pavement strip and windows on the street face, rooftop clutter,
    /// and optionally a fire-escape staircase (2.2 m steps) up the street face to the roof.
    /// </summary>
    static void RingBuilding(float x, float s, float w, float d, float h, Material m, Side face, bool fireEscape)
    {
        Box(x, s, w, d, h, m);
        int floors = Mathf.Max(1, Mathf.FloorToInt((h - 1f) / 3f));

        // Pavement + windows on the street face
        switch (face)
        {
            case Side.North:
                Box(x, s - 2f, w, 2f, 0.15f, pavement);
                Windows(x, w, s, north: true, floors: floors);
                break;
            case Side.South:
                Box(x, s + d, w, 2f, 0.15f, pavement);
                Windows(x, w, s + d, north: false, floors: floors);
                break;
            case Side.West:
                Box(x - 2f, s, 2f, d, 0.15f, pavement);
                WindowsEW(s, d, x, west: true, floors: floors);
                break;
            case Side.East:
                Box(x + w, s, 2f, d, 0.15f, pavement);
                WindowsEW(s, d, x + w, west: false, floors: floors);
                break;
        }

        // Rooftop clutter: AC unit, vent, and a water tank on the taller ones
        Box(x + w * 0.25f, s + d * 0.3f, 2f, 1.5f, 1.2f, mid2, h);
        Box(x + w * 0.65f, s + d * 0.6f, 1f, 1f, 0.8f, dark, h);
        if (h >= 12f) Box(x + w * 0.5f, s + d * 0.2f, 2.5f, 2.5f, 2.5f, water, h + 0.6f);
        // Parapet on the street edge
        switch (face)
        {
            case Side.North: Box(x, s - 0.01f, w, 0.3f, 0.6f, m, h); break;
            case Side.South: Box(x, s + d - 0.29f, w, 0.3f, 0.6f, m, h); break;
            case Side.West: Box(x - 0.01f, s, 0.3f, d, 0.6f, m, h); break;
            case Side.East: Box(x + w - 0.29f, s, 0.3f, d, 0.6f, m, h); break;
        }

        if (!fireEscape) return;
        // Steps against the street face, climbing toward the building's start; top step reaches the roof.
        int steps = Mathf.CeilToInt(h / 2.2f);
        for (int i = 0; i < steps; i++)
        {
            float sh = Mathf.Min(2.2f * (i + 1), h);
            float along = 1.5f * (steps - 1 - i) + 1f;
            switch (face)
            {
                case Side.North: Box(x + along, s - 1.5f, 1.5f, 1.5f, sh, steel); break;
                case Side.South: Box(x + along, s + d, 1.5f, 1.5f, sh, steel); break;
                case Side.West: Box(x - 1.5f, s + along, 1.5f, 1.5f, sh, steel); break;
                case Side.East: Box(x + w, s + along, 1.5f, 1.5f, sh, steel); break;
            }
        }
    }

    /// <summary>Decorative window grid on an east or west facade (no colliders).</summary>
    static void WindowsEW(float s, float d, float faceX, bool west, int floors)
    {
        float xOff = west ? faceX - 0.1f : faceX;
        for (int f = 0; f < floors; f++)
            for (float ws = s + 2f; ws + 1.4f < s + d - 1f; ws += 3.5f)
                Box(xOff, ws, 0.1f, 1.4f, 1.8f, window, 1.2f + f * 3f, false);
    }

    // ------------------------------------------------------------------ Boundary walls

    /// <summary>
    /// 50 m walls behind the outer ring's service alley. Too tall to climb or grapple over from any roof,
    /// and marked NoGrapple so the hook won't attach to them at all.
    /// </summary>
    static void BuildBoundaryWalls()
    {
        var concrete = Prims.Lit(new Color(0.46f, 0.45f, 0.43f));
        float m = WallMargin, t = WallThickness, h = WallHeight;
        var walls = new[]
        {
            Box(-m - t, -m - t, t, Depth + 2f * (m + t), h, concrete),         // west
            Box(Width + m, -m - t, t, Depth + 2f * (m + t), h, concrete),      // east
            Box(-m, -m - t, Width + 2f * m, t, h, concrete),                   // north
            Box(-m, Depth + m, Width + 2f * m, t, h, concrete),                // south
        };
        foreach (var w in walls)
        {
            w.name = "BoundaryWall";
            w.AddComponent<NoGrapple>();
        }
    }

    // ------------------------------------------------------------------ A: clock tower (24 m)

    static void BuildTower()
    {
        Box(10f, 10f, 15f, 15f, 23.4f, tower);
        // Low lip round the roof: the sniper perch. Grapple G1 targets it.
        Box(10f, 10f, 15f, 0.4f, 0.6f, tower, 23.4f);
        Box(10f, 24.6f, 15f, 0.4f, 0.6f, tower, 23.4f);
        Box(10f, 10.4f, 0.4f, 14.2f, 0.6f, tower, 23.4f);
        Box(24.6f, 10.4f, 0.4f, 14.2f, 0.6f, tower, 23.4f);
        // Clock faces (decor)
        Box(15f, 24.95f, 5f, 0.15f, 5f, glass, 16f, false);
        Box(24.95f, 15f, 0.15f, 5f, 5f, glass, 16f, false);
    }

    // ------------------------------------------------------------------ B: tenements (12 m, 3 m gaps)

    static void BuildTenements()
    {
        float[] xs = { 28f, 53.5f, 79f };
        float[] ws = { 22.5f, 22.5f, 16.5f };
        for (int i = 0; i < 3; i++)
        {
            Box(xs[i], 10f, ws[i], 18.75f, 12f, high);
            Windows(xs[i], ws[i], 10f, north: true, floors: 4);
            Windows(xs[i], ws[i], 28.75f, north: false, floors: 4);
            // Rooftop AC units: cover for the rooftop fight
            Box(xs[i] + 4f, 14f, 2f, 1.5f, 1.2f, mid2, 12f);
            Box(xs[i] + ws[i] - 7f, 22f, 2f, 1.5f, 1.2f, mid2, 12f);
        }

        // B2 water tower (grapple G2)
        Box(69.5f, 22.5f, 3f, 3f, 3f, water, 13f);
        foreach (var (lx, ls) in new[] { (69.6f, 22.6f), (72.25f, 22.6f), (69.6f, 25.25f), (72.25f, 25.25f) })
            Box(lx, ls, 0.25f, 0.25f, 1f, steel, 12f);

        // Fire-escape stack in the wall-run alley: 2.2 m steps up to the B3 roof
        for (int i = 0; i < 5; i++)
            Box(95.5f, 26f - i * 1.5f, 1.5f, 1.5f, 2.2f * (i + 1), steel);
    }

    /// <summary>Decorative window grid on a north or south facade (no colliders).</summary>
    static void Windows(float x, float w, float faceS, bool north, int floors)
    {
        float sOff = north ? faceS - 0.1f : faceS; // just outside the wall
        for (int f = 0; f < floors; f++)
            for (float wx = x + 2f; wx + 1.4f < x + w - 1f; wx += 3.5f)
                Box(wx, sOff, 1.4f, 0.1f, 1.8f, window, 1.2f + f * 3f, false);
    }

    // ------------------------------------------------------------------ D: warehouse (10 m)

    static void BuildWarehouse()
    {
        Box(99.5f, 10f, 15.5f, 41.25f, 10f, mid2);
        // Loading dock + crates on the south side
        Box(101f, 51.25f, 12f, 2f, 1.2f, pavement);
        Box(102f, 51.5f, 1.2f, 1.2f, 1.2f, crate, 1.2f);
        Box(110f, 51.5f, 1.2f, 1.2f, 1.2f, crate, 1.2f);
    }

    // ------------------------------------------------------------------ Plaza

    static void BuildPlaza()
    {
        // Fountain: low basin rim (vaultable), water, centre column
        Box(15f, 43.75f, 8f, 0.5f, 0.8f, mid);
        Box(15f, 51.25f, 8f, 0.5f, 0.8f, mid);
        Box(15f, 44.25f, 0.5f, 7f, 0.8f, mid);
        Box(22.5f, 44.25f, 0.5f, 7f, 0.8f, mid);
        Box(15.5f, 44.25f, 7f, 7f, 0.4f, water);
        Box(18.4f, 47.15f, 1.2f, 1.2f, 2.6f, mid);

        // Barricades = cover
        Box(29f, 40.75f, 5.5f, 1.5f, 1.1f, mid2);
        Box(10.5f, 59.5f, 6.5f, 1.5f, 1.1f, mid2);
        Box(29.5f, 55.75f, 1.5f, 5.5f, 1.1f, mid2);
    }

    // ------------------------------------------------------------------ C: market hall (8 m, hollow)

    static void BuildMarketHall()
    {
        const float x0 = 37.5f, x1 = 82.5f, s0 = 37.5f, s1 = 62.5f, h = 8f, t = 0.5f, archH = 4.5f;

        Box(x0, s0, x1 - x0, t, h, mid);          // north wall
        Box(x0, s1 - t, x1 - x0, t, h, mid);      // south wall

        // East wall with a 6 m opening onto the service yard
        Box(x1 - t, s0, t, 9.5f, h, mid);
        Box(x1 - t, 53f, t, s1 - 53f, h, mid);
        Box(x1 - t, 47f, t, 6f, h - archH, mid, archH);

        // West wall with three arches onto the plaza
        float[] solidFrom = { s0, 44.5f, 52f, 59.5f };
        float[] solidTo = { 40.5f, 48f, 55.5f, s1 };
        for (int i = 0; i < solidFrom.Length; i++) Box(x0, solidFrom[i], t, solidTo[i] - solidFrom[i], h, mid);
        foreach (float a in new[] { 40.5f, 48f, 55.5f }) Box(x0, a, t, 4f, h - archH, mid, archH);

        // Roof with skylight strips, and the lantern (grapple G3)
        Box(x0, s0, x1 - x0, s1 - s0, 0.4f, mid, h - 0.4f);
        foreach (float sx in new[] { 42.5f, 53.75f, 65f })
            Box(sx, 56f, 8.75f, 3.75f, 0.1f, glass, h);
        Box(58.5f, 48.5f, 3f, 3f, 2f, dark, h);

        // Market stalls: cover in the aisles
        Box(44f, 41f, 6f, 2f, 1.2f, crate);
        Box(44f, 55f, 6f, 2f, 1.2f, crate);
        Box(54f, 52f, 2f, 6f, 1.2f, crate);
        Box(66f, 41f, 6f, 2f, 1.2f, crate);
        Box(66f, 55f, 6f, 2f, 1.2f, crate);
        Box(74f, 42f, 2f, 3f, 1.2f, crate);
    }

    // ------------------------------------------------------------------ E: shops (4–6 m)

    static void BuildShops()
    {
        float[] xs = { 10f, 27.5f, 45f, 62.5f };
        float[] ws = { 16.25f, 16.25f, 16.25f, 17.5f };
        float[] hs = { 5f, 4f, 5f, 6f };
        for (int i = 0; i < 4; i++)
        {
            Box(xs[i], 67.5f, ws[i], 12.5f, hs[i], low);
            Box(xs[i], 66f, ws[i], 1.5f, 0.15f, awning, 3f, false);  // awning (decor)
            Windows(xs[i], ws[i], 67.5f, north: true, floors: 1);
        }

        // Way up from Canal Road: dumpster → crate → E1 roof
        Box(21f, 80f, 2f, 1.5f, 1.6f, dark);
        Box(23f, 80f, 2f, 1.5f, 3.2f, crate);
    }

    // ------------------------------------------------------------------ F: construction site

    static void BuildConstructionSite()
    {
        // Low fence on the street sides
        Box(84.5f, 79.6f, 30.5f, 0.2f, 1f, steel);
        Box(114.8f, 58.75f, 0.2f, 21f, 1f, steel);

        // Stacked container tiers: 2.2 / 4.4 / 6.6 m, a climbable staircase
        Box(88f, 66f, 6f, 2.5f, 2.2f, awning);
        Box(94f, 66f, 6f, 2.5f, 4.4f, water);
        Box(100f, 66f, 6f, 2.5f, 6.6f, crate);

        // Crane: mast, jib (grapple G4 at the far end), hook block
        Box(100.2f, 72f, 1.6f, 1.6f, 20f, awning);
        Box(86f, 72.3f, 27f, 1f, 1f, awning, 20f);
        Box(111.6f, 72.4f, 0.8f, 0.8f, 1f, dark, 16f);
        Box(111.95f, 72.75f, 0.1f, 0.1f, 3f, dark, 17f, false);
    }

    // ------------------------------------------------------------------ Zombies (beats 1–4)

    static void SpawnEnemies()
    {
        int variant = 20;

        RE4Target Z(float x, float s)
        {
            var t = RE4Target.CreateZombie(P(x, s), Random.Range(0f, 360f), variant++);
            t.aggroRange = 14f; // only wake up when you reach their beat
            return t;
        }

        // 1 Street entry (Mill Lane)
        Z(2f, 44f);
        Z(3f, 52f);
        // 2 Plaza ambush
        Z(14f, 40f);
        Z(26f, 52f);
        Z(18f, 62f);
        // 3 Market hall
        Z(50f, 47f);
        Z(62f, 52f);
        Z(74f, 47f);
        // 4 Service yard
        Z(88f, 44f);
        Z(92f, 50f);
    }
}
