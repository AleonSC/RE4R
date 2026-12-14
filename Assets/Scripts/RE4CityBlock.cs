using UnityEngine;

/// <summary>
/// "Block 01 — Market Quarter": the city block from the level design mockup (plan + section).
/// 125 × 90 m. Ground combat route (Mill Lane → plaza → market hall → service yard → alley)
/// with a rooftop parkour layer (shop roofs → hall roof → tenements → clock tower) and 4 grapple points.
///
/// Coordinates follow the plan: x = metres east of the block's NW corner, s = metres south of it.
/// </summary>
public static class RE4CityBlock
{
    /// <summary>World position of the block's north-west corner (block is centred on the world origin).</summary>
    public static readonly Vector3 Origin = new Vector3(-62.5f, 0f, 45f);
    public const float Width = 125f, Depth = 90f;
    /// <summary>The boundary walls stand this far out from the block, past the surrounding streets.</summary>
    public const float StreetMargin = 8f, WallHeight = 50f, WallThickness = 2f;

    public static bool Built { get; private set; }
    /// <summary>South-west corner (Canal Road / Mill Lane), facing north.</summary>
    public static Vector3 PlayerSpawn => P(3f, 86f, 0.1f);

    /// <summary>True if a world point is on the playable side of the boundary walls.</summary>
    public static bool InsideWalls(Vector3 p, float inset = 0.5f) =>
        p.x > Origin.x - StreetMargin + inset && p.x < Origin.x + Width + StreetMargin - inset &&
        p.z < Origin.z + StreetMargin - inset && p.z > Origin.z - Depth - StreetMargin + inset;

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

        // ---- Ground: road all round, raised pavement inside ----
        Box(-8f, -8f, Width + 16f, Depth + 16f, 0.02f, road);
        Box(7f, 7f, 111f, 76f, 0.15f, pavement);

        BuildTower();
        BuildTenements();
        BuildWarehouse();
        BuildPlaza();
        BuildMarketHall();
        BuildShops();
        BuildConstructionSite();
        BuildBoundaryWalls();
        SpawnEnemies();
        Built = true;
    }

    // ------------------------------------------------------------------ Boundary walls

    /// <summary>
    /// 50 m walls just outside the streets. Too tall to climb or grapple over from any roof,
    /// and marked NoGrapple so the hook won't attach to them at all.
    /// </summary>
    static void BuildBoundaryWalls()
    {
        var concrete = Prims.Lit(new Color(0.46f, 0.45f, 0.43f));
        float m = StreetMargin, t = WallThickness, h = WallHeight;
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
