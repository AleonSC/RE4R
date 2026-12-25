using UnityEngine;

/// <summary>
/// "Block 01 — Market Quarter": the city block from the level design mockup (plan + section).
/// 125 × 90 m. Ground combat route (Mill Lane → plaza → market hall → service yard → alley)
/// with a rooftop parkour layer (shop roofs → hall roof → tenements → clock tower) and 4 grapple points.
/// An outer ring of buildings lines the far side of the surrounding streets, backed by a service alley
/// and the boundary walls. In the middle stands the Stormglass Spire (RE4Spire.cs), and over the walls are
/// skyscrapers to fly to (RE4Skyscrapers.cs).
///
/// Coordinates follow the plan: x = metres east of the block's NW corner, s = metres south of it.
/// </summary>
public static partial class RE4CityBlock
{
    /// <summary>World position of the block's north-west corner (block is centred on the world origin).</summary>
    public static readonly Vector3 Origin = new Vector3(-62.5f, 0f, 45f);
    public const float Width = 125f, Depth = 90f;
    /// <summary>Width of the streets that ring the block.</summary>
    public const float StreetMargin = 8f;
    /// <summary>The outer ring of buildings stands between these distances out from the block.</summary>
    public const float RingNear = 10f, RingFar = 24f;
    /// <summary>The boundary walls stand this far out from the block, beyond the outer districts.</summary>
    public const float WallMargin = 86f, WallHeight = 260f, WallThickness = 2f;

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

    static Material road, pavement, low, mid, mid2, high, tower, glass, dark, steel, crate, awning, window, water, unit, frameWood, tank;

    /// <summary>Box to look at, solid unless <paramref name="collide"/> is false: north-west corner at (x, s), w wide (east), d deep (south), h tall, starting at height y.</summary>
    static GameObject Box(float x, float s, float w, float d, float h, Material m, float y = 0f, bool collide = true)
    {
        RE4Kit.Box(x, s, w, d, h, m, y, Tile(m));
        return collide ? Solid(x, s, w, d, h, m, y) : null;
    }

    /// <summary>The same box to bump into only, for things drawn in more detail than they collide.</summary>
    static GameObject Solid(float x, float s, float w, float d, float h, Material m, float y = 0f)
    {
        var go = RE4Kit.Solid(x, s, w, d, h, y, m);
        go.name = "CityBlock";
        return go;
    }

    /// <summary>Metres per texture repeat.</summary>
    static float Tile(Material m) => m == road ? 6f : m == pavement ? 2.4f : m == low || m == mid ? RE4Buildings.PlasterTile
        : m == mid2 || m == high || m == tower ? RE4Buildings.BrickTile : m == crate ? 1.2f : 1.5f;

    /// <summary>A big flat floor laid in 15 m squares, so each part is lit by the street lamps nearest to it.</summary>
    internal static void Floor(float x, float s, float w, float d, float y, Material m, float tile)
    {
        int nx = Mathf.CeilToInt(w / 15f), ns = Mathf.CeilToInt(d / 15f);
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ns; j++)
                RE4Kit.Box(x + w * i / nx, s + d * j / ns, w / nx, d / ns, 0.02f, m, y - 0.02f, tile, false, false, ~RE4Kit.Side.Top);
    }

    public static void Build()
    {
        RE4Opening.Clear();
        RE4Pipe.Clear();
        RE4Streets.CreateMaterials();
        road = RE4Streets.Asphalt;
        pavement = RE4Streets.Paving;
        RE4Buildings.CreateMaterials();
        low = RE4Buildings.Wall(RE4Buildings.Plaster, new Color(0.79f, 0.76f, 0.71f));   // 4–6 m, render
        mid = RE4Buildings.Wall(RE4Buildings.Plaster, new Color(0.74f, 0.71f, 0.66f));   // 8 m, render
        mid2 = RE4Buildings.Wall(RE4Buildings.Brick, new Color(0.66f, 0.63f, 0.58f));    // 10 m, brick
        high = RE4Buildings.Wall(RE4Buildings.Brick, new Color(0.43f, 0.4f, 0.36f));     // 12 m, brick
        tower = RE4Buildings.Wall(RE4Buildings.Brick, new Color(0.3f, 0.27f, 0.24f));    // 24 m, brick
        unit = Prims.Lit(new Color(0.6f, 0.6f, 0.58f));                                   // rooftop plant
        glass = Prims.Lit(new Color(0.16f, 0.2f, 0.23f));   // skylights
        RE4Streets.SetGloss(glass, 0.92f);
        dark = Prims.Lit(new Color(0.14f, 0.14f, 0.15f));
        steel = Prims.Lit(new Color(0.3f, 0.32f, 0.36f));
        crate = RE4Streets.Textured(RE4Surfaces.Planks(), new Color(0.5f, 0.37f, 0.22f), 0.45f);
        frameWood = RE4Streets.Textured(RE4Surfaces.Planks(), new Color(0.36f, 0.26f, 0.16f), 0.45f);
        tank = RE4Streets.Textured(RE4Surfaces.Planks(), new Color(0.40f, 0.31f, 0.23f), 0.5f);
        RE4Streets.SetGloss(steel, 0.45f);
        awning = Prims.Lit(new Color(0.76f, 0.25f, 0.05f));
        window = Prims.Lit(new Color(0.18f, 0.22f, 0.27f));
        water = Prims.Lit(new Color(0.55f, 0.7f, 0.8f));
        RoofMaterials();
        PropMaterials();

        // ---- Ground: road out to the walls, raised pavement inside ----
        BuildGround();
        RE4Streets.Sidewalk(7f, 7f, 111f, 76f, RE4Streets.Edge.All);
        BuildGroundDetail();

        BuildTower();
        BuildTenements();
        BuildWarehouse();
        BuildPlaza();
        BuildMarketHall();
        BuildSpire();
        BuildShops();
        BuildConstructionSite();
        BuildRooftopRoutes();
        BuildOuterRing();
        BuildRooftops();
        BuildLinks();
        BuildSlopes();
        BuildStreetProps();
        BuildDistricts();
        LeftBehind();
        BuildBoundaryWalls();
        BuildSkyscrapers();
        BuildSkyline();
        BuildPuddles();
        SpawnEnemies();
        RE4Buildings.Finish();
        Built = true;
    }

    // ------------------------------------------------------------------ Street detail

    /// <summary>
    /// Surfaces inside the block (cobbled plaza, concrete yard and hall floor, dirt construction site),
    /// road markings, and street furniture along the block's sidewalk.
    /// </summary>
    static void BuildGroundDetail()
    {
        const float top = 0.15f, h = 0.006f;
        Floor(9f, 30f, 28.5f, 36f, top + h, RE4Streets.Cobbles, 2f);           // plaza
        Floor(82.5f, 29f, 17f, 29.75f, top + h, RE4Streets.Concrete, 4f);      // service yard
        Floor(38f, 38f, 44f, 24f, top + h, RE4Streets.Concrete, 4f);           // market hall floor
        Floor(84.5f, 58.75f, 30.5f, 20.85f, top + h, RE4Streets.Dirt, 5f);     // construction site
        var dirtArea = new Bounds(P(99.75f, 69.175f, top), new Vector3(30.5f, 1f, 20.85f));
        Sfx.SetSurfaceZone(dirtArea, Sfx.Surface.Gravel); // decal has no collider: footsteps check the area

        RE4Streets.BuildStreets(7f, 118f, 83f, StreetMargin);

        // Lamps 0.6 m in from the kerb every 20 m, arms out over the road
        for (float a = 15f; a <= 95f; a += 20f)
        {
            RE4Streets.Lamp(a, 7.6f, 0f, -1f);
            RE4Streets.Lamp(a, 82.4f, 0f, 1f);
        }
        for (float a = 15f; a <= 75f; a += 20f)
        {
            RE4Streets.Lamp(7.6f, a, -1f, 0f);
            RE4Streets.Lamp(117.4f, a, 1f, 0f);
        }

        // Bollards guarding the four corners
        foreach (var (cx, cs, dx, ds) in new[] { (7f, 7f, 1f, 1f), (118f, 7f, -1f, 1f), (7f, 83f, 1f, -1f), (118f, 83f, -1f, -1f) })
        {
            RE4Streets.Bollard(cx + dx * 0.6f, cs + ds * 2f);
            RE4Streets.Bollard(cx + dx * 1.3f, cs + ds * 1.3f);
            if (dx < 0f || ds > 0f) RE4Streets.Bollard(cx + dx * 2f, cs + ds * 0.6f);   // (a chute comes down at the south-west one)
        }

        RE4Streets.Hydrant(7.6f, 28f);
        RE4Streets.Hydrant(60f, 82.4f);
        RE4Streets.Hydrant(117.4f, 40f);
        RE4Streets.Hydrant(62f, 7.6f);
        RE4Streets.Bin(26.6f, 82.4f);
        RE4Streets.Bin(7.6f, 45f);
        RE4Streets.Bin(117.4f, 62f);
        RE4Streets.Bin(45f, 7.6f);
    }

    // ------------------------------------------------------------------ Outer ring (across the streets)

    enum Side { North, South, West, East }

    /// <summary>
    /// A row of buildings on each side, across the street from the block, with 6 m cross-streets
    /// through to the districts behind. Corner buildings fill the four corners.
    /// <c>Side</c> passed to <see cref="RingBuilding"/> is the direction its street face points.
    /// Each entry is (start, length, height); start/length run along the side (x for N/S, s for W/E).
    /// </summary>
    static void BuildOuterRing()
    {
        ring.Clear();
        shopSign = 0;
        float n = RingNear, f = RingFar;

        // Corners (14 × 14)
        RingBuilding(-f, -f, f - n, f - n, 15f, high, Side.South, fireEscape: false);
        RingBuilding(Width + n, -f, f - n, f - n, 13f, mid2, Side.South, fireEscape: false);
        RingBuilding(-f, Depth + n, f - n, f - n, 9f, mid, Side.North, fireEscape: false);
        RingBuilding(Width + n, Depth + n, f - n, f - n, 16f, tower, Side.North, fireEscape: true);

        // North row (faces south onto the north street)
        // (start, length, height, interior)
        Row(Side.North, new[] { (-4f, 24f, 10f, false), (26f, 22f, 10f, true), (54f, 30f, 7f, true), (90f, 39f, 18f, false) });
        // South row (faces north onto Canal Road)
        Row(Side.South, new[] { (-4f, 18f, 6f, false), (20f, 26f, 11f, true), (52f, 20f, 16f, true), (78f, 24f, 8f, true), (108f, 21f, 12f, false) });
        // West row (faces east onto Mill Lane)
        Row(Side.West, new[] { (-4f, 30f, 11f, true), (32f, 20f, 11f, true), (58f, 14f, 6f, false), (78f, 16f, 16f, false) });
        // East row (faces west onto the east street)
        Row(Side.East, new[] { (-4f, 22f, 14f, false), (24f, 28f, 8f, true), (58f, 18f, 12f, true), (82f, 12f, 5f, false) });

        // Footbridges over two cross-streets between equal-height roofs (grapple across the rest)
        Box(19.6f, -18f, 6.8f, 2f, 0.14f, steel, 10f);   // north row, 10 m roofs
        Box(-18f, 25.6f, 2f, 6.8f, 0.14f, steel, 11f);   // west row, 11 m roofs

        RingPlaques();
    }

    struct RingInfo { public float x, s, w, d, h; public Side face; public bool fireEscape, interior, shop; }
    static readonly System.Collections.Generic.List<RingInfo> ring = new System.Collections.Generic.List<RingInfo>();

    /// <summary>
    /// Name plaques for the outer ring, numbered R1–R21 clockwise from the north-west corner.
    /// Each goes on the street face at eye height, in a gap between windows clear of the door and fire escape;
    /// if there is none, on the end wall at the building's start, by the street.
    /// </summary>
    static void RingPlaques()
    {
        float Key(RingInfo b)
        {
            float ang = Mathf.Atan2(b.s + b.d * 0.5f - Depth * 0.5f, b.x + b.w * 0.5f - Width * 0.5f);
            return Mathf.Repeat(ang + 2.6f, 2f * Mathf.PI);
        }
        ring.Sort((p, q) => Key(p).CompareTo(Key(q)));
        const float y = 1.35f;
        for (int i = 0; i < ring.Count; i++)
        {
            var b = ring[i];
            string id = "R" + (i + 1);
            bool alongX = b.face == Side.North || b.face == Side.South;
            bool outNeg = b.face == Side.North || b.face == Side.West;
            float fc = b.face == Side.North ? b.s : b.face == Side.South ? b.s + b.d : b.face == Side.West ? b.x : b.x + b.w;
            float a0 = alongX ? b.x : b.s, len = alongX ? b.w : b.d;

            float d0 = -1f, d1 = -1f, f0 = -1f, f1 = -1f;
            if (b.interior) { d0 = len * 0.5f - 1.35f; d1 = len * 0.5f + 1.35f; }
            else if (!b.fireEscape) { d0 = 0.45f; d1 = 1.95f; }
            if (b.fireEscape) { f0 = 0f; f1 = 1f + 1.5f * Mathf.CeilToInt(b.h / 2.2f) + 0.3f; }

            float spot = b.interior ? len * 0.5f - 3.75f : b.shop ? (len > 11.5f ? 2.6f + Mathf.Min(5.2f, len - 4f) + 0.1f : -1f) : RE4Plaques.Spot(len, d0, d1, f0, f1);
            if (b.shop && spot + 1.7f > len) spot = -1f;
            if (spot >= 0f) { RE4Plaques.Place(id, alongX, fc, outNeg, a0 + spot, y); continue; }

            // End wall at the start of the street face, 0.6 m in from the street corner
            if (alongX)
                RE4Plaques.Place(id, false, b.x, true, b.face == Side.North ? b.s + 0.6f : b.s + b.d - 2.2f, y);
            else
                RE4Plaques.Place(id, true, b.s, true, b.face == Side.West ? b.x + 0.6f : b.x + b.w - 2.2f, y);
        }
    }

    static void Row(Side side, (float start, float len, float h, bool interior)[] blds)
    {
        Material[] mats = { mid, high, low, mid2 };
        for (int i = 0; i < blds.Length; i++)
        {
            var (a, len, h, inside) = blds[i];
            var m = h >= 14f ? high : h <= 7f ? low : mats[(i + (int)side) % mats.Length];
            bool fe = h >= 9f && i % 2 == 0 && !inside; // interiors have their own stairs to the roof
            float dep = RingFar - RingNear;
            switch (side) // each row faces back toward the block
            {
                case Side.North: RingBuilding(a, -RingFar, len, dep, h, m, Side.South, fe, inside); break;
                case Side.South: RingBuilding(a, Depth + RingNear, len, dep, h, m, Side.North, fe, inside); break;
                case Side.West: RingBuilding(-RingFar, a, dep, len, h, m, Side.East, fe, inside); break;
                case Side.East: RingBuilding(Width + RingNear, a, dep, len, h, m, Side.West, fe, inside); break;
            }
        }
    }

    /// <summary>
    /// One outer-ring building: body, pavement strip and windows on the street face, rooftop clutter,
    /// and optionally a fire-escape staircase (2.2 m steps) up the street face to the roof,
    /// or an enterable interior.
    /// </summary>
    static void RingBuilding(float x, float s, float w, float d, float h, Material m, Side face, bool fireEscape,
                             bool interior = false)
    {
        int id = ring.Count;
        bool corner = Mathf.Abs(w - d) < 0.01f && w > 13.9f && w < 14.1f && (x < -RingNear || x > Width) && (s < -RingNear || s > Depth);
        bool shop = !interior && !fireEscape && !corner;
        RE4Interiors.Shell shell = null;
        if (interior) { shell = Interior(x, s, w, d, h, m, face); RE4Buildings.Walls(x, s, w, d, h, m, id); }
        else RE4Buildings.Body(x, s, w, d, h, m, id);
        ring.Add(new RingInfo { x = x, s = s, w = w, d = d, h = h, face = face, fireEscape = fireEscape, interior = interior, shop = shop });
        // Windows are 3 m apart up a solid building; on a hollow one they line up with the real floors inside.
        int floors = interior ? shell.storeys : Mathf.Max(1, Mathf.FloorToInt((h - 1f) / 3f));
        int first = interior || shop ? 1 : 0; // shop windows at street level instead
        float storey = interior ? shell.storey : 3f, sill = interior ? RE4Interiors.Sill : 1f;

        // Facade: render/brick trim, roofing, a front door (solid buildings), drainpipes at the street corners
        RE4Buildings.Trim(x, s, w, d, h, hasPlinth: true, bands: true, cornice: RE4Buildings.Cornice.Full, storey: storey);
        RE4Buildings.Roof(x, s, w, d, h, true, !interior);
        bool alongX = face == Side.North || face == Side.South;
        bool outNeg = face == Side.North || face == Side.West;
        float fc = face == Side.North ? s : face == Side.South ? s + d : face == Side.West ? x : x + w;
        float back = face == Side.North ? s + d : face == Side.South ? s : face == Side.West ? x + w : x;
        float a0 = alongX ? x : s, len = alongX ? w : d;
        if (interior)
        {
            // Ways in at the front and back, and shop windows either side of the front one (the plaque goes in the gap)
            const float doorW = 2.4f, doorH = 3f;
            float front = a0 + len * 0.5f - doorW * 0.5f, rear = a0 + len - doorW - 1f;
            RE4Buildings.Doorway(alongX, fc, outNeg, front, doorW, 0f, doorH, 0.2f);
            RE4Buildings.Portal(alongX, fc, outNeg, front, doorW, doorH);
            RE4Buildings.Doorway(alongX, back, !outNeg, rear, doorW, 0f, doorH, 0.2f);
            RE4Buildings.Portal(alongX, back, !outNeg, rear, doorW, doorH);
            // A pane at the near end of the left one and two in the middle of the right one are smashed: ways in
            float left = RE4Interiors.LeftShop(len), right = RE4Interiors.RightShop(len), riser = RE4Interiors.ShopSill - 0.15f;
            RE4Buildings.Shopfront(alongX, fc, outNeg, a0 + 1.5f, left, 0.15f, 2.5f, riser, RE4Buildings.Panes(left) - 1, 1);
            RE4Buildings.Shopfront(alongX, fc, outNeg, a0 + len * 0.5f + 2f, right, 0.15f, 2.5f, riser, RE4Buildings.Panes(right) / 2 - 1, 2);
            shell.EachWindow((wall, o) =>
            {
                if (wall == 0 && o.y0 < 2f) return;    // (a shop pane)
                if (wall == 0) RE4Buildings.OpenWindow(alongX, fc, outNeg, a0 + o.a0, o.y0, o.a1 - o.a0, o.y1 - o.y0);
                else if (wall == 1) RE4Buildings.OpenWindow(alongX, back, !outNeg, a0 + o.a0, o.y0, o.a1 - o.a0, o.y1 - o.y0);
                else
                {
                    // Measured from the back wall inside, from the north or west corner outside
                    bool backFirst = face == Side.South || face == Side.East;
                    float from = alongX ? s : x, deep = alongX ? d : w;
                    RE4Buildings.OpenWindow(!alongX, wall == 2 ? a0 : a0 + len, wall == 2, backFirst ? from + o.a0 : from + deep - o.a1, o.y0, o.a1 - o.a0, o.y1 - o.y0);
                }
            });
            RE4Buildings.AwningOn(alongX, fc, outNeg, a0 + 1.35f, left + 0.3f, 1.3f, 2.72f);
            RE4Buildings.AwningOn(alongX, fc, outNeg, a0 + len * 0.5f + 1.95f, right + 0.2f, 1.3f, 2.72f);
        }
        else if (shop)
        {
            RE4Buildings.Door(alongX, fc, outNeg, a0 + 0.6f);
            int bays = Mathf.Max(1, Mathf.FloorToInt((len - 3.4f + 1.8f) / 7f));
            float bayW = Mathf.Min(5.2f, len - 4f);
            for (int k = 0; k < bays; k++)
            {
                float a = a0 + 2.6f + k * 7f;
                RE4Buildings.Shopfront(alongX, fc, outNeg, a, bayW, 0.15f, 2.5f);
                RE4Buildings.AwningOn(alongX, fc, outNeg, a - 0.1f, bayW + 0.2f, 1.3f, 2.72f);
            }
            RE4Buildings.Sign(alongX, fc, outNeg, a0 + 2.6f, Mathf.Min(10f, len - 3.6f), 3.2f, 4 + shopSign++);
        }
        else if (!fireEscape) RE4Buildings.Door(alongX, fc, outNeg, a0 + 0.6f);
        RE4Buildings.Drainpipe(alongX, fc, outNeg, a0 + 0.2f, h);
        RE4Buildings.Drainpipe(alongX, fc, outNeg, a0 + len - 0.32f, h);
        RE4Buildings.Drainpipe(alongX, back, !outNeg, a0 + 0.5f, h);

        // Pavement + windows on the street face
        switch (face)
        {
            case Side.North: RE4Streets.Sidewalk(x, s - 2f, w, 2f, RE4Streets.Edge.N); break;
            case Side.South: RE4Streets.Sidewalk(x, s + d, w, 2f, RE4Streets.Edge.S); break;
            case Side.West: RE4Streets.Sidewalk(x - 2f, s, 2f, d, RE4Streets.Edge.W); break;
            case Side.East: RE4Streets.Sidewalk(x + w, s, 2f, d, RE4Streets.Edge.E); break;
        }
        RE4Buildings.WindowRows(alongX, fc, outNeg, a0, len, floors, first, balconies: fireEscape ? 0f : 0.22f, storey: storey, sill: sill,
                                tall: interior ? RE4Interiors.Tall : 1.6f);

        // The other three sides: windows (some long since bricked up, the ones at street level barred), and the odd painted advert
        RE4Buildings.BackWindows(alongX, back, !outNeg, a0, len, h, ground: true, storey: storey, sill: sill + 0.1f);
        float b0 = alongX ? s : x, dep = alongX ? d : w;
        for (int end = 0; end < 2; end++)
        {
            float at = end == 0 ? a0 : a0 + len;
            bool advert = h >= 10f && (id + end) % 3 == 0;
            if (advert) RE4Buildings.Advert(!alongX, at, end == 0, b0 + 2.4f, 8.8f, Mathf.Min(4.4f, h - 6.6f), 5.5f, id / 3);
            RE4Buildings.BackWindows(!alongX, at, end == 0, b0, dep, h, advert ? b0 + 0.1f : 0f, advert ? b0 + dep : 0f, true, storey, sill + 0.1f);
        }

        // Rooftop clutter: AC unit, vent, and a water tank on the taller ones
        bool runUp = face == Side.North && h < 7f;              // S1: out of the way of the ramp across to SW
        AcUnit(x + w * (runUp ? 0.79f : 0.25f), s + d * (runUp ? 0.32f : 0.3f), h);
        RoofVent(x + w * 0.65f, s + d * 0.6f, h);
        if (h >= 12f) WaterTank(x + w * 0.5f, s + d * 0.2f, 2.5f, 2.5f, h + 0.6f, 0.6f);
        // Parapet on the street edge
        switch (face)
        {
            case Side.North: Parapet(x, s - 0.01f, w, 0.3f, m, h); break;
            case Side.South: Parapet(x, s + d - 0.29f, w, 0.3f, m, h); break;
            case Side.West: Parapet(x - 0.01f, s, 0.3f, d, m, h); break;
            case Side.East: Parapet(x + w - 0.29f, s, 0.3f, d, m, h); break;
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
                case Side.North: FireEscapeStep(x + along, s - 1.5f, sh, 0f, -1f, 1f, 0f); break;
                case Side.South: FireEscapeStep(x + along, s + d, sh, 0f, 1f, 1f, 0f); break;
                case Side.West: FireEscapeStep(x - 1.5f, s + along, sh, -1f, 0f, 0f, 1f); break;
                case Side.East: FireEscapeStep(x + w, s + along, sh, 1f, 0f, 0f, 1f); break;
            }
        }
    }

    static int shopSign;

    /// <summary>Where a link leaves over a parapet, the wall is broken open: middle of the gap and half its width.</summary>
    static readonly (float x, float s, float r)[] Openings =
    {
        (-18f, -10f, 2f), (142f, -10f, 0.9f), (43f, -10f, 1.9f),           // NW – W1, NE – E1, N2 – the signal gantry
        (-12.2f, -10f, 1.2f),                                              // NW – the ramp from W1
        (-10f, 69.35f, 1.15f), (135f, 40.85f, 1.05f), (-19f, 100f, 2.2f),  // W3 – broken bridge, E2 – pipe bridge, SW – W4
    };

    static readonly System.Collections.Generic.List<(float x, float s, float r)> openings = new System.Collections.Generic.List<(float, float, float)>(Openings);
    /// <summary>The same for the building being put up at an angle, measured in its own frame.</summary>
    static readonly System.Collections.Generic.List<(float x, float s, float r)> breaks = new System.Collections.Generic.List<(float, float, float)>();

    /// <summary>Low wall along a roof edge with a stone coping.</summary>
    static void Parapet(float x, float s, float w, float d, Material m, float y)
    {
        bool alongX = w > d;
        float a = alongX ? x : s, end = a + (alongX ? w : d), across = (alongX ? s + d * 0.5f : x + w * 0.5f);
        foreach (var o in RE4Kit.IsTurned ? breaks : openings)
        {
            float at = alongX ? o.x : o.s;
            if (Mathf.Abs((alongX ? o.s : o.x) - across) > 0.4f || at < a || at > end) continue;
            if (alongX) { Parapet(x, s, at - o.r - x, d, m, y); Parapet(at + o.r, s, end - at - o.r, d, m, y); }
            else { Parapet(x, s, w, at - o.r - s, m, y); Parapet(x, at + o.r, w, end - at - o.r, m, y); }
            return;
        }
        Solid(x, s, w, d, 0.6f, m, y);
        RE4Kit.Box(x, s, w, d, 0.54f, m, y, Tile(m));
        const float lip = 0.05f;
        int n = Mathf.CeilToInt((end - a) / 1.2f);       // one stone at a time
        for (int i = 0; i < n; i++)
        {
            if (alongX) RE4Kit.Box(x + w * i / n + 0.004f, s - lip, w / n - 0.008f, d + 2f * lip, 0.08f, RE4Buildings.Stone, y + 0.53f, 1.5f, false, true, RE4Kit.Side.None, 0.015f);
            else RE4Kit.Box(x - lip, s + d * i / n + 0.004f, w + 2f * lip, d / n - 0.008f, 0.08f, RE4Buildings.Stone, y + 0.53f, 1.5f, false, true, RE4Kit.Side.None, 0.015f);
        }
    }

    // ------------------------------------------------------------------ Interiors

    static int interiorVariant = 60;

    /// <summary>
    /// A hollow outer-ring building you can walk into: front door on the street, back door on the alley,
    /// a floor every ~4 m, switchback ramps up the back wall (alternating between two bays) and a roof hatch.
    /// Each storey gets a lamp and some cover; the ground floor has a zombie. Some of the windows are open (see
    /// <see cref="RE4Interiors.Shell"/>): those and the doors go on the list of ways in (<see cref="RE4Opening"/>).
    /// Needs a length (along the street) of at least 18 m.
    /// Local frame: a = metres along the street face, c = metres in from the back (alley) wall.
    /// </summary>
    static RE4Interiors.Shell Interior(float x, float s, float w, float d, float h, Material m, Side face)
    {
        bool alongX = face == Side.North || face == Side.South;
        float len = alongX ? w : d, dep = alongX ? d : w;
        const float t = 0.4f, slab = 0.3f, rampW = 2f, run = 6f, floor0 = 0.15f;

        // Local rect → Box
        GameObject L(float a, float c, float la, float lc, float hh, Material mat, float y = 0f, bool collide = true) =>
            alongX ? Box(x + a, face == Side.South ? s + c : s + d - c - lc, la, lc, hh, mat, y, collide)
                   : Box(face == Side.East ? x + c : x + w - c - lc, s + a, lc, la, hh, mat, y, collide);
        void Hard(float a, float c, float la, float lc, float hh, Material mat, float y = 0f)      // solid, unseen
        {
            if (alongX) Solid(x + a, face == Side.South ? s + c : s + d - c - lc, la, lc, hh, mat, y);
            else Solid(face == Side.East ? x + c : x + w - c - lc, s + a, lc, la, hh, mat, y);
        }
        // Local point → world
        Vector3 LP(float a, float c, float y) => alongX
            ? P(x + a, face == Side.South ? s + c : s + d - c, y)
            : P(face == Side.East ? x + c : x + w - c, s + a, y);

        // Storeys: n levels above the ground, the last being the roof.
        int n = Mathf.Max(1, Mathf.RoundToInt(h / 4f));
        float storey = h / n;

        // The four walls, built round the doors and the open windows. The outer half of their thickness is drawn with
        // the rest of the facade (RE4Buildings.Walls); this is the inner half.
        const float half = 0.2f;
        var shell = RE4Interiors.Shell.Plan(len, dep, n, storey);
        for (int wall = 0; wall < 4; wall++)
        {
            bool street = wall < 2;                    // front or back; the ends fit in between
            float from = street ? 0f : t, to = street ? len : dep - t, inset = street ? half : 0f;
            foreach (var (a0, a1, y0, y1) in shell.Solid(wall, from, to, 0f, h))
            {
                if (street) Hard(a0, wall == 0 ? dep - t : 0f, a1 - a0, t, y1 - y0, m, y0);
                else Hard(wall == 2 ? 0f : len - t, a0, t, a1 - a0, y1 - y0, m, y0);
            }
            foreach (var (a0, a1, y0, y1) in shell.Solid(wall, from + inset, to - inset, 0f, h))
            {
                if (street) L(a0, wall == 0 ? dep - t : half, a1 - a0, t - half, y1 - y0, m, y0, false);
                else L(wall == 2 ? half : len - t, a0, t - half, a1 - a0, y1 - y0, m, y0, false);
            }
            foreach (var o in shell.walls[wall])
            {
                if (!o.open) continue;
                float mid = (o.a0 + o.a1) * 0.5f, foot = o.door ? 0.02f : o.y0;
                Vector3 at = wall == 0 ? LP(mid, dep - t * 0.5f, foot) : wall == 1 ? LP(mid, t * 0.5f, foot) : LP(wall == 2 ? t * 0.5f : len - t * 0.5f, mid, foot);
                Vector3 inward = wall == 0 ? LP(0f, 0f, 0f) - LP(0f, 1f, 0f) : wall == 1 ? LP(0f, 1f, 0f) - LP(0f, 0f, 0f)
                               : (LP(1f, 0f, 0f) - LP(0f, 0f, 0f)) * (wall == 2 ? 1f : -1f);
                RE4Opening.Add(at, inward, o.a1 - o.a0, o.y1 - foot, t, !o.door);
            }
        }
        L(t, t, len - 2f * t, dep - 2f * t, floor0, pavement); // ground floor
        (float a0, float a1) Bay(int k) => (k % 2 == 1) ? (1.5f, 1.5f + run) : (2.5f + run, 2.5f + 2f * run);

        for (int k = 1; k <= n; k++)
        {
            float yTop = k * storey, yBot = k == 1 ? floor0 : (k - 1) * storey;
            var (a0, a1) = Bay(k);

            // Slab at yTop with a stairwell hole over this storey's ramp (the roof hatch when k == n)
            Material deck = k == n ? RE4Buildings.RoofMat : pavement;
            L(t, t + rampW, len - 2f * t, dep - 2f * t - rampW, slab, deck, yTop - slab);
            L(t, t, a0 - t, rampW, slab, deck, yTop - slab);
            L(a1, t, len - t - a1, rampW, slab, deck, yTop - slab);

            // Ramp up the back wall
            Vector3 bot = LP(a0, t + rampW * 0.5f, yBot), top = LP(a1, t + rampW * 0.5f, yTop);
            Vector3 dir = top - bot;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Vector3 mid = (bot + top) * 0.5f - Vector3.up * 0.15f, plate = new Vector3(rampW, 0.3f, dir.magnitude);
            RE4Kit.Solid(mid, plate, rot, steel).name = "CityBlock";
            RE4Kit.Box(mid, plate, rot, steel);
            for (float r = 0.3f; r < dir.magnitude - 0.1f; r += 0.36f)                 // treads
                RE4Kit.Box(bot + dir.normalized * r + rot * Vector3.up * 0.008f, new Vector3(rampW - 0.14f, 0.016f, 0.05f), rot, dark, 1.5f, false);
            UnderStairs(LP(a0, t, yBot), LP(a1, t, yBot) - LP(a0, t, yBot), LP(a0, t + rampW - 0.04f, yBot) - LP(a0, t, yBot), yTop - yBot);

            // Handrail on the ramp's open side (decor), and a guard rail round the hole it rises through
            Vector3 side = (LP(0f, 1f, 0f) - LP(0f, 0f, 0f)) * (rampW * 0.5f - 0.05f);
            RE4Kit.Tube(bot + side + Vector3.up * 0.95f, top + side + Vector3.up * 0.95f, 0.025f, dark, 6);
            foreach (var p in new[] { bot, top, (bot + top) * 0.5f })
                RE4Kit.Tube(p + side, p + side + Vector3.up * 0.95f, 0.02f, dark, 6, false);
            for (float ra = a0; ra <= a1 + 0.01f; ra += (a1 - a0) / 4f)
                RE4Kit.Tube(LP(ra, t + rampW - 0.03f, yTop), LP(ra, t + rampW - 0.03f, yTop + 1f), 0.02f, dark, 6, false);
            foreach (float ry in new[] { 0.5f, 1f })
            {
                RE4Kit.Tube(LP(a0 - 0.03f, t + rampW - 0.03f, yTop + ry), LP(a1, t + rampW - 0.03f, yTop + ry), 0.022f, dark, 6);
                RE4Kit.Tube(LP(a0 - 0.03f, t, yTop + ry), LP(a0 - 0.03f, t + rampW, yTop + ry), 0.022f, dark, 6);
            }
        }

        // Finishes, lights and furniture for each storey
        RE4Interiors.Furnish(new RE4Interiors.Frame
        {
            x = x, s = s, w = w, d = d, alongX = alongX, south = face == Side.South, east = face == Side.East,
        }, shell, interiorVariant);

        // Per storey: lamp + cover (kept off the ramp strip and the door lines)
        for (int k = 0; k < n; k++)
        {
            float y = k == 0 ? floor0 : k * storey;
            if (RE4Interiors.Cover(k, interiorVariant, y))
            {
                Hard(len * 0.3f, dep * 0.55f, 2.5f, 1.2f, 0.9f, crate, y);
                Hard(len * 0.65f, dep * 0.4f, 0.6f, 3f, 2f, dark, y);
            }
            else
            {
                L(len * 0.3f, dep * 0.55f, 2.5f, 1.2f, 0.9f, crate, y);         // table
                L(len * 0.65f, dep * 0.4f, 0.6f, 3f, 2f, dark, y);              // shelving
            }
            if (k == 0) L(RE4Interiors.CounterAt, dep - t - 1.6f, RE4Interiors.Counter(len), 0.8f, 1.1f, mid2, y); // counter by the front

            var lamp = new GameObject("InteriorLamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.82f, 0.6f);
            lamp.intensity = 1.1f;
            lamp.range = 4.5f;   // a dim spot, not a lit room
            lamp.shadows = LightShadows.None;
            lamp.transform.position = LP(len * 0.5f, dep * 0.5f, y + storey - 0.7f);
        }

        // Something waiting inside
        var z = RE4Target.CreateZombie(RE4Kit.Placed(LP(len * 0.75f, dep * 0.6f, floor0)), Random.Range(0f, 360f), interiorVariant++);
        z.aggroRange = 10f;
        return shell;
    }

    /// <summary>
    /// The space under a flight of stairs, plastered in from the floor to the ramp: nothing can get in there and stand
    /// with its head through the steps. From the corner at the foot of the ramp: along it, across it, and how far it rises.
    /// </summary>
    static void UnderStairs(Vector3 foot, Vector3 along, Vector3 across, float rise)
    {
        const float sunk = 0.15f;                           // its top edge is hidden in the thickness of the ramp
        float run = along.magnitude, from = run * sunk / rise;
        var outline = new[] { new Vector2(from, 0f), new Vector2(run, 0f), new Vector2(run, rise - sunk) };
        RE4Kit.Prism(foot, foot + across, along / run, Vector3.up, low, Tile(low), true, outline);
        RE4Kit.SolidPrism(foot, foot + across, along / run, Vector3.up, low, outline).name = "CityBlock";
    }

    // ------------------------------------------------------------------ Boundary walls

    /// <summary>Quarantine wall: how much of the 50 m barrier you can see.</summary>
    public const float WallSeen = 15f;

    /// <summary>
    /// The way out is blocked behind the outer ring's service alley: a concrete quarantine wall, 15 m tall to look at.
    /// Unseen, it carries on up past the top of the spire, so there's no climbing, gliding or grappling over it from any
    /// roof (it's marked NoGrapple). Only that upper part gives way, to someone flying (<see cref="OpenSky"/>).
    /// </summary>
    static void BuildBoundaryWalls()
    {
        var concrete = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.66f, 0.65f, 0.62f), 0.12f);
        var coping = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.45f, 0.44f, 0.42f), 0.12f);
        float m = WallMargin, t = WallThickness, W = Width + 2f * m, D = Depth + 2f * m;
        GameObject[] Four(float y, float h)
        {
            var four = new[]
            {
                Solid(-m - t, -m - t, t, D + 2f * t, h, concrete, y),       // west
                Solid(Width + m, -m - t, t, D + 2f * t, h, concrete, y),    // east
                Solid(-m, -m - t, W, t, h, concrete, y),                    // north
                Solid(-m, Depth + m, W, t, h, concrete, y),                 // south
            };
            foreach (var w in four)
            {
                w.name = "BoundaryWall";
                w.AddComponent<NoGrapple>();
            }
            return four;
        }
        Four(0f, WallSeen + 0.5f);
        skyBarrier = Four(WallSeen + 0.5f, WallHeight - WallSeen - 0.5f);
        foreach (var w in skyBarrier) w.layer = 2;      // (shots go through what you can't see)

        void Look(float x, float s, float w, float d, float hh, Material mat, float y)
        {
            // In lengths of 16 m or so, each lit by the lamps nearest it
            int n = Mathf.CeilToInt(Mathf.Max(w, d) / 16f);
            for (int i = 0; i < n; i++)
                if (w > d) RE4Kit.Box(x + w * i / n, s, w / n, d, hh, mat, y, 4f, false, true, RE4Kit.Side.East | RE4Kit.Side.West);
                else RE4Kit.Box(x, s + d * i / n, w, d / n, hh, mat, y, 4f, false, true, RE4Kit.Side.North | RE4Kit.Side.South);
        }
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side >= 2;
            float len = alongX ? W : D, inner = side == 0 || side == 2 ? -m : alongX ? Depth + m : Width + m;
            float sign = side == 0 || side == 2 ? -1f : 1f;                      // which way is out
            // Everything below is placed `a` along the wall and from o0 to o1 metres outward from its inner face
            void Piece(float a, float la, float o0, float o1, float y, float hh, Material mat)
            {
                float lo = Mathf.Min(inner + sign * o0, inner + sign * o1), dep = Mathf.Abs(o1 - o0);
                if (la < 2f) RE4Kit.Box(alongX ? -m + a : lo, alongX ? lo : -m + a, alongX ? la : dep, alongX ? dep : la, hh, mat, y, 4f);
                else if (alongX) Look(-m + a, lo, la, dep, hh, mat, y);
                else Look(lo, -m + a, dep, la, hh, mat, y);
            }
            Piece(-t, len + 2f * t, 0f, t, 0f, WallSeen, concrete);
            Piece(-t, len + 2f * t, -0.25f, t, WallSeen, 0.5f, coping);
            Piece(0f, len, -0.35f, 0f, 0f, 1.1f, coping);
            for (float a = 4f; a < len - 1f; a += 8f)
            {
                Piece(a, 0.9f, -0.35f, 0f, 1.1f, WallSeen - 1.1f, concrete);     // buttress
                Piece(a + 0.4f, 0.09f, 0.4f, 0.49f, WallSeen + 0.5f, 1.5f, steel);  // wire posts
            }
            for (int k = 0; k < 4; k++) Piece(0f, len, 0.43f, 0.46f, WallSeen + 0.8f + k * 0.35f, 0.03f, steel);
        }
    }

    /// <summary>
    /// The rest of the city over the wall: plain blocks with a few lit windows, near enough to stand out against the
    /// sky and far enough for the haze to do the detailing.
    /// </summary>
    static void BuildSkyline()
    {
        var face = SkylineFace(out var glow);
        var mats = new Material[3];
        Color[] tints = { new Color(0.42f, 0.38f, 0.35f), new Color(0.5f, 0.48f, 0.45f), new Color(0.34f, 0.32f, 0.33f) };
        for (int i = 0; i < 3; i++)
        {
            mats[i] = RE4Streets.Textured(face, tints[i], 0.1f);
            mats[i].EnableKeyword("_EMISSION");
            mats[i].SetTexture("_EmissionMap", glow);
            RE4Surfaces.Timed(mats[i], "_EmissionColor", new Color(1f, 0.74f, 0.42f) * 1.4f, Color.black);
        }
        const float far = 2400f;
        var ground = RE4Streets.Textured(CityFloor(out var lamps), new Color(0.7f, 0.7f, 0.7f), 0.1f);
        ground.EnableKeyword("_EMISSION");
        ground.SetTexture("_EmissionMap", lamps);
        RE4Surfaces.Timed(ground, "_EmissionColor", new Color(1f, 0.66f, 0.34f) * 1.1f, Color.black);
        // (in four pieces: the canal is dug through the middle)
        const float w0 = Width * 0.5f - far * 0.5f, n0 = Depth * 0.5f - far * 0.5f;
        foreach (var (lx, ls, lw, ld) in new[] { (w0, n0, far, CanalN - n0), (w0, CanalS, far, n0 + far - CanalS), (w0, CanalN, CanalW - w0, CanalS - CanalN), (CanalE, CanalN, w0 + far - CanalE, CanalS - CanalN) })
        {
            RE4Kit.Quad(P(lx, ls, -0.1f), P(lx + lw, ls, -0.1f), P(lx + lw, ls + ld, -0.1f), P(lx, ls + ld, -0.1f), Vector3.up, ground, 60f, false);
            var land = Outside(lx, ls, lw, ld, 1f, ground, -1.1f);
            land.name = "Skyline";
        }

        var rng = new System.Random(77);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side >= 2;
            float len = alongX ? Width : Depth;
            for (int rank = 0; rank < 2; rank++)
                for (float a = -WallMargin - 30f; a < len + WallMargin + 30f;)
                {
                    float w = R(12f, 26f), d = R(12f, 20f), h = rank == 0 ? R(14f, 27f) : R(24f, 48f);
                    float off = WallMargin + WallThickness + (rank == 0 ? R(8f, 16f) : R(44f, 70f));
                    float c = side == 0 ? -off - d : side == 1 ? Width + off : side == 2 ? -off - d : Depth + off;
                    var m = mats[rng.Next(3)];
                    bool top = rng.NextDouble() < 0.5;                          // stair head or tank on the roof
                    float bw = R(3f, 6f), bx = a + R(1f, w - 7f), bh = R(2f, 4.5f);
                    if (alongX ? !NearScraper(a, c, w, d, 4f) : !NearScraper(c, a, d, w, 4f))
                    {
                        if (alongX) FarBlock(a, c, w, d, h, m); else FarBlock(c, a, d, w, h, m);
                        if (top && alongX) FarBlock(bx, c + 3f, bw, 4f, bh, mats[0], h);
                        else if (top) FarBlock(c + 3f, bx, 4f, bw, bh, mats[0], h);
                    }
                    a += w + R(1f, 9f);
                }
        }
        // Beyond them, for whoever sees over: the city going on into the haze. Solid as far out as anyone can fly.
        RE4Kit.InSquaresOf(220f, () =>
        {
            foreach (var (off, deep, lo, hi) in new[] { (74f, 26f, 18f, 58f), (138f, 40f, 16f, 70f), (230f, 70f, 20f, 90f), (370f, 110f, 25f, 120f), (570f, 160f, 30f, 150f) })   // (how far beyond the wall)
                for (int side = 0; side < 4; side++)
                {
                    bool alongX = side >= 2;
                    float len = alongX ? Width : Depth, edge = WallMargin + off, run = alongX ? edge + deep : edge;
                    for (float a = -run; a < len + run;)
                    {
                        float size = off < 200f ? 1f : off < 400f ? 1.7f : 2.6f;
                        float w = R(14f, 30f) * size, d = R(14f, 24f) * size, h = R(lo, hi) * R(0.6f, 1f), o = edge + R(0f, deep - 10f);
                        float c = side == 0 || side == 2 ? -o - d : alongX ? Depth + o : Width + o;
                        float x = alongX ? a : c, s = alongX ? c : a, bw = alongX ? w : d, bd = alongX ? d : w;
                        var m = mats[rng.Next(3)];
                        if (!NearScraper(x, s, bw, bd, 5f))
                        {
                            if (off < 200f) Outside(x, s, bw, bd, h, m);
                            FarLook(x, s, bw, bd, h, m);
                        }
                        a += w + R(4f, 16f) * size;
                    }
                }
        });
    }

    /// <summary>A plain block over the wall, solid.</summary>
    static void FarBlock(float x, float s, float w, float d, float h, Material m, float y = 0f)
    {
        Outside(x, s, w, d, h, m, y);
        FarLook(x, s, w, d, h, m, y);
    }

    /// <summary>Its sides, and a roof without windows in it (they're looked down on from the spire).</summary>
    static void FarLook(float x, float s, float w, float d, float h, Material m, float y = 0f)
    {
        RE4Kit.Box(x, s, w, d, h, m, y, 24f, false, false, RE4Kit.Side.Bottom | RE4Kit.Side.Top);
        RE4Kit.Box(x, s, w, d, 0.05f, RE4Buildings.RoofMat, y + h - 0.05f, 8f, false, false, ~RE4Kit.Side.Top);
    }

    /// <summary>A far facade: 8 × 8 windows a repeat (3 m each at 24 m); <paramref name="glow"/> has the few that are lit.</summary>
    static Texture2D SkylineFace(out Texture2D glow)
    {
        const int n = 256, cells = 8, c = n / cells;
        var px = new Color[n * n];
        var lit = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int cx = x / c, cy = y / c, lx = x % c, ly = y % c;
                bool win = lx >= 10 && lx < 22 && ly >= 9 && ly < 25;
                float wall = 0.8f + 0.3f * RE4Streets.Fbm(x / (float)n, y / (float)n, 4, 4, 401);
                float w = win ? 0.16f : wall * (ly < 3 ? 0.85f : 1f);
                px[y * n + x] = new Color(w, w, w * (win ? 1.15f : 0.97f));
                float on = RE4Streets.Hash(cx, cy, 403);
                lit[y * n + x] = win && on > 0.93f ? Color.white * (0.4f + 0.6f * ly / 25f) : Color.black;
            }
        glow = RE4Streets.Finish(lit, n, n);
        return RE4Streets.Finish(px, n, n);
    }

    /// <summary>Rain left standing in the streets, the plaza, the yard and on a few roofs.</summary>
    static void BuildPuddles()
    {
        var rng = new System.Random(99);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int id = 0;
        void Scatter(int count, float x0, float x1, float s0, float s1, float y, float lo, float hi)
        {
            for (int i = 0; i < count; i++, id++)
                RE4Surfaces.Puddle(R(x0, x1), R(s0, s1), R(lo, hi), y + 0.0004f * (id % 8), id);
        }
        const float road = 0.0295f, inner = 0.158f;
        Scatter(9, 10f, 115f, -6f, 5.5f, road, 0.7f, 2.2f);      // north street
        Scatter(9, 10f, 115f, 85f, 96f, road, 0.7f, 2.2f);       // Canal Road
        Scatter(8, -6f, 5.5f, 10f, 80f, road, 0.7f, 2.2f);       // Mill Lane
        Scatter(8, 119f, 131f, 10f, 80f, road, 0.7f, 2.2f);      // east street
        Scatter(7, 11f, 35f, 32f, 42f, inner, 0.5f, 1.3f);       // plaza, either side of the fountain
        Scatter(6, 11f, 28f, 54f, 65f, inner, 0.5f, 1.3f);
        Scatter(7, 84f, 97f, 31f, 57f, inner, 0.5f, 1.5f);       // service yard
        Scatter(6, 86f, 112f, 60f, 78f, inner, 0.5f, 1.4f);      // construction site
        Scatter(6, 40f, 80f, 40f, 54f, 8.009f, 0.6f, 1.8f);      // market hall roof
        Scatter(3, 30f, 48f, 12f, 27f, 12.009f, 0.5f, 1.4f);     // tenement roofs
        Scatter(3, 56f, 68f, 12f, 27f, 12.009f, 0.5f, 1.4f);
    }

    // ------------------------------------------------------------------ A: clock tower (24 m)

    static void BuildTower()
    {
        RE4Buildings.Body(10f, 10f, 15f, 15f, 23.4f, tower, 0);
        // Low lip round the roof: the sniper perch. Grapple G1 targets it.
        Box(10f, 10f, 15f, 0.4f, 0.6f, tower, 23.4f);
        Box(10f, 24.6f, 15f, 0.4f, 0.6f, tower, 23.4f);
        Box(10f, 10.4f, 0.4f, 14.2f, 0.6f, tower, 23.4f);
        Box(24.6f, 10.4f, 0.4f, 14.2f, 0.6f, tower, 23.4f);
        // Facade: brick with a heavy cornice under the lip, tall windows, a door on the plaza side
        RE4Buildings.Trim(10f, 10f, 15f, 15f, 23.4f, hasPlinth: true, bands: false, cornice: RE4Buildings.Cornice.Full);
        RE4Buildings.Roof(10.4f, 10.4f, 14.2f, 14.2f, 23.4f, false);
        foreach (float y in new[] { 5f, 10f })
        {
            RE4Buildings.Window(true, 10f, true, 16.8f, y, 1.4f, 2.6f);     // north
            RE4Buildings.Window(false, 10f, true, 16.8f, y, 1.4f, 2.6f);    // west
        }
        RE4Buildings.Window(true, 10f, true, 16.8f, 16.5f, 1.4f, 2.6f);
        RE4Buildings.Window(false, 10f, true, 16.8f, 16.5f, 1.4f, 2.6f);
        RE4Buildings.Door(true, 25f, false, 16.9f);
        RE4Plaques.Place("A", true, 25f, false, 19f, 1.35f);
        // Clock faces (decor)
        var dial = RE4Streets.Cutout(RE4Surfaces.ClockFace(), Color.white);
        dial.EnableKeyword("_EMISSION");
        dial.SetTexture("_EmissionMap", RE4Surfaces.ClockFace());
        RE4Surfaces.Timed(dial, "_EmissionColor", new Color(1f, 0.8f, 0.5f) * 0.75f, Color.black);   // lit from behind at night
        var surround = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.7f, 0.68f, 0.63f), 0.15f);
        foreach (var n in new[] { Vector3.back, Vector3.right })       // plaza side, east side
        {
            Vector3 c = P(17.5f, 17.5f, 18.5f) + n * 7.5f;
            Prims.Make(PrimitiveType.Cylinder, null, c + n * 0.06f, new Vector3(5.7f, 0.12f, 5.7f), surround, false,
                       Quaternion.FromToRotation(Vector3.up, n)).name = "Clock";
            Prims.Make(PrimitiveType.Quad, null, c + n * 0.19f, new Vector3(5f, 5f, 1f), dial, false, Quaternion.LookRotation(-n)).name = "Clock";
        }
        // Updraft vent at the tower's foot: paraglide in and ride it up past the roof.
        RE4Updraft.Create(P(17.5f, 31f, 0.15f), 4.5f, 32f);
    }

    // ------------------------------------------------------------------ B: tenements (12 m, 3 m gaps)

    static void BuildTenements()
    {
        float[] xs = { 28f, 53.5f, 79f };
        float[] ws = { 22.5f, 22.5f, 16.5f };
        for (int i = 0; i < 3; i++)
        {
            RE4Buildings.Body(xs[i], 10f, ws[i], 18.75f, 12f, high, i == 1 ? 1 : 3 + 5 * i);
            float door = xs[i] + ws[i] * 0.5f - 0.6f;
            RE4Buildings.WindowRows(true, 10f, true, xs[i], ws[i], 4, balconies: i == 1 ? 0f : 0.3f);
            RE4Buildings.WindowRows(true, 28.75f, false, xs[i], ws[i], 4, 0, door - 0.4f, door + 1.6f, balconies: 0.25f);
            if (i > 0) RE4Buildings.BackWindows(false, xs[i], true, 10f, 18.75f, 12f);
            if (i < 2) RE4Buildings.BackWindows(false, xs[i] + ws[i], false, 10f, 18.75f, 12f);
            RE4Buildings.Trim(xs[i], 10f, ws[i], 18.75f, 12f, hasPlinth: true, bands: true, cornice: RE4Buildings.Cornice.Thin);
            RE4Buildings.Roof(xs[i], 10f, ws[i], 18.75f, 12f);
            RE4Buildings.Door(true, 28.75f, false, door);
            string tid = "B" + (i + 1);
            RE4Plaques.Place(tid, true, 10f, true, xs[i] + RE4Plaques.Spot(ws[i]), 1.35f);
            RE4Plaques.Place(tid, true, 28.75f, false, xs[i] + RE4Plaques.Spot(ws[i], door - xs[i] - 0.15f, door - xs[i] + 1.35f), 1.35f);
            RE4Buildings.Drainpipe(true, 10f, true, xs[i] + 0.2f, 12f);
            RE4Buildings.Drainpipe(true, 28.75f, false, xs[i] + 0.2f, 12f);
            // Rooftop AC units: cover for the rooftop fight
            AcUnit(xs[i] + 4f, 14f, 12f);
            AcUnit(xs[i] + ws[i] - 7f, 22f, 12f);
        }

        // B2 water tower (grapple G2)
        WaterTank(69.5f, 22.5f, 3f, 3f, 13f, 1f);

        // Fire-escape stack in the wall-run alley: 2.2 m steps up to the B3 roof
        for (int i = 0; i < 5; i++)
            FireEscapeStep(95.5f, 26f - i * 1.5f, 2.2f * (i + 1), 1f, 0f, 0f, 1f);
    }

    /// <summary>
    /// Rooftop water tank filling a <paramref name="size"/> m square at (x, s), its underside at height y on legs of
    /// <paramref name="legs"/> m. Collides as the same plain box as before; drawn as a round barrel of staves with iron
    /// hoops, a shallow lid with a hatch, a ladder and a feed pipe.
    /// </summary>
    static void WaterTank(float x, float s, float size, float h, float y, float legs)
    {
        Solid(x, s, size, size, h, tank, y);
        float cx = x + size * 0.5f, cs = s + size * 0.5f, r = size * 0.5f;
        GameObject Round(float yy, float d, float hh, Material m)
        {
            var go = Prims.Make(PrimitiveType.Cylinder, null, P(cx, cs, yy + hh * 0.5f), new Vector3(d, hh * 0.5f, d), m, false);
            go.name = "WaterTank";
            RE4Buildings.AddDecor(go);
            return go;
        }
        var body = Round(y + 0.12f, size * 0.96f, h - 0.32f, tank);
        body.GetComponent<MeshFilter>().sharedMesh = Barrel();
        for (int k = 0; k < 5; k++) Round(y + 0.25f + k * (h - 0.75f) / 4f, size * 0.975f, 0.06f, steel);
        Round(y, size * 0.98f, 0.12f, frameWood);
        Round(y + h - 0.2f, size, 0.08f, steel);
        Round(y + h - 0.12f, size * 0.8f, 0.07f, steel);
        Round(y + h - 0.05f, size * 0.5f, 0.05f, steel);
        foreach (var (lx, ls) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
            Box(cx + lx * r * 0.62f - 0.1f, cs + ls * r * 0.62f - 0.1f, 0.2f, 0.2f, legs, steel, y - legs, false);
        for (int k = 0; k < 2; k++)
        {
            Box(cx - r * 0.75f, cs + (k * 2 - 1) * r * 0.62f - 0.06f, r * 1.5f, 0.12f, 0.14f, steel, y - 0.14f, false);
            Box(cx - 0.22f + k * 0.4f, s - 0.02f, 0.04f, 0.04f, h + legs, steel, y - legs, false);                 // ladder
        }
        RE4Pipe.AddLadder(P(cx, s, y - legs), P(cx, s, y + h), 0.4f, Vector3.forward);
        for (float yy = y - legs + 0.3f; yy < y + h; yy += 0.32f) Box(cx - 0.22f, s - 0.01f, 0.44f, 0.025f, 0.025f, steel, yy, false);
        Box(cx + r * 0.3f, cs - 0.06f, 0.12f, 0.12f, legs, dark, y - legs, false);
    }

    static Mesh barrel;

    /// <summary>The built-in cylinder with its texture turned so planks run up the sides.</summary>
    static Mesh Barrel()
    {
        if (barrel) return barrel;
        const int n = 32;
        var v = new Vector3[(n + 1) * 2]; var nr = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var tan = new Vector4[v.Length];
        var tri = new int[n * 6];
        for (int i = 0; i <= n; i++)
        {
            float a = i * 2f * Mathf.PI / n;
            var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            for (int k = 0; k < 2; k++)
            {
                v[i * 2 + k] = d * 0.5f + Vector3.up * (k * 2f - 1f);
                nr[i * 2 + k] = d;
                uv[i * 2 + k] = new Vector2(k * 1.6f, i * 5f / n);
                tan[i * 2 + k] = new Vector4(0f, 1f, 0f, 1f);                    // u runs up; v round to the left
            }
            if (i == n) break;
            int q = i * 2, t = i * 6;
            tri[t] = q; tri[t + 1] = q + 2; tri[t + 2] = q + 1; tri[t + 3] = q + 1; tri[t + 4] = q + 2; tri[t + 5] = q + 3;
        }
        // Handedness of the normal map: is v's direction n × u, or the other way?
        float w = Vector3.Dot(Vector3.Cross(nr[0], Vector3.up), v[2] - v[0]) < 0f ? -1f : 1f;
        for (int i = 0; i < tan.Length; i++) tan[i].w = w;
        barrel = new Mesh { name = "Barrel", vertices = v, normals = nr, uv = uv, tangents = tan, triangles = tri };
        barrel.RecalculateBounds();
        return barrel;
    }

    static Material copper;
    static Material Copper => copper ? copper : copper = Prims.Lit(new Color(0.72f, 0.42f, 0.22f));

    /// <summary>
    /// 2 x 1.5 m rooftop AC condenser at (x, s) on a roof at height y. Same 1.2 m collider as before (hidden,
    /// still cover); drawn as a cabinet on steel skids with finned coil sides, a spinning top fan behind a grille,
    /// an access panel and refrigerant lines running into the roof.
    /// </summary>
    static void AcUnit(float x, float s, float y)
    {
        const float W = 2f, D = 1.5f, H = 1.2f;
        Solid(x, s, W, D, H, unit, y);

        // Skids and cabinet
        Box(x + 0.05f, s + 0.15f, W - 0.1f, 0.12f, 0.12f, steel, y, false);
        Box(x + 0.05f, s + D - 0.27f, W - 0.1f, 0.12f, 0.12f, steel, y, false);
        Box(x + 0.05f, s + 0.05f, W - 0.1f, D - 0.1f, 0.1f, unit, y + 0.12f, false);   // base pan
        Box(x + 0.1f, s + 0.1f, W - 0.2f, D - 0.2f, 0.88f, dark, y + 0.22f, false);    // coil core
        foreach (var (cx, cs) in new[] { (x + 0.05f, s + 0.05f), (x + W - 0.15f, s + 0.05f), (x + 0.05f, s + D - 0.15f), (x + W - 0.15f, s + D - 0.15f) })
            Box(cx, cs, 0.1f, 0.1f, 0.88f, unit, y + 0.22f, false);                      // corner posts
        Box(x + 0.05f, s + 0.05f, W - 0.1f, D - 0.1f, 0.1f, unit, y + 1.1f, false);     // lid

        // Coil fins on the long sides
        for (int k = 0; k < 14; k++)
        {
            float fx = x + 0.22f + k * (W - 0.44f) / 13f;
            Box(fx, s + 0.08f, 0.025f, 0.04f, 0.84f, steel, y + 0.24f, false);
            Box(fx, s + D - 0.12f, 0.025f, 0.04f, 0.84f, steel, y + 0.24f, false);
        }
        // Access panel + louvres on one short end, a plain panel on the other
        Box(x + 0.05f, s + 0.12f, 0.06f, D - 0.24f, 0.86f, unit, y + 0.23f, false);
        for (int k = 0; k < 3; k++)
            Box(x + 0.03f, s + 0.4f, 0.03f, D - 0.8f, 0.03f, dark, y + 0.75f + k * 0.08f, false);
        Box(x + W - 0.11f, s + 0.12f, 0.06f, D - 0.24f, 0.86f, unit, y + 0.23f, false);

        // Fan: dark well in the lid, guard ring + bars, spinning blades
        var c = P(x + W * 0.5f, s + D * 0.5f, y + H);
        RE4Kit.Tube(c, c + Vector3.up * 0.006f, 0.575f, dark, 20, true, false);
        var fan = new GameObject("CityBlock").transform;
        fan.position = c + Vector3.up * 0.03f;
        for (int k = 0; k < 3; k++)
            Prims.Make(PrimitiveType.Cube, fan, Vector3.zero, new Vector3(1f, 0.015f, 0.2f), steel, false,
                       Quaternion.Euler(0f, k * 60f, 0f) * Quaternion.Euler(18f, 0f, 0f));
        Prims.Make(PrimitiveType.Cylinder, fan, Vector3.zero, new Vector3(0.18f, 0.03f, 0.18f), dark, false);
        fan.gameObject.AddComponent<RE4Spin>().degreesPerSecond = 540f;
        for (int k = 0; k < 24; k++)
        {
            var rot = Quaternion.Euler(0f, k * 15f, 0f);
            RE4Kit.Box(c + Vector3.up * 0.07f + rot * (Vector3.forward * 0.58f), new Vector3(0.16f, 0.025f, 0.025f), rot, steel, 1f, false);
        }
        for (int k = 0; k < 2; k++)
            RE4Kit.Box(c + Vector3.up * 0.08f, new Vector3(1.16f, 0.02f, 0.025f), Quaternion.Euler(0f, 45f + k * 90f, 0f), steel, 1f, false);

        // Refrigerant lines out of the access end, down into the roof
        foreach (float o in new[] { 0.55f, 0.7f })
        {
            Box(x - 0.35f, s + o, 0.33f, 0.05f, 0.05f, Copper, y + 0.4f, false);
            Box(x - 0.35f, s + o, 0.05f, 0.05f, 0.42f, Copper, y, false);
        }
    }

    /// <summary>
    /// 1 m rooftop vent at (x, s) on a roof at height y. Same 0.8 m collider as before (hidden, still works as
    /// cover); drawn as a louvred steel housing on a curb with an overhanging cap and a small exhaust stack.
    /// </summary>
    static void RoofVent(float x, float s, float y)
    {
        Solid(x, s, 1f, 1f, 0.8f, dark, y);

        Box(x - 0.05f, s - 0.05f, 1.1f, 1.1f, 0.12f, unit, y, false);                 // curb
        Box(x + 0.05f, s + 0.05f, 0.9f, 0.9f, 0.6f, dark, y + 0.12f, false);          // housing
        for (int k = 0; k < 4; k++)                                                   // louvres, all four sides
        {
            float ly = y + 0.2f + k * 0.12f;
            Box(x + 0.1f, s + 0.01f, 0.8f, 0.06f, 0.04f, steel, ly, false);
            Box(x + 0.1f, s + 0.93f, 0.8f, 0.06f, 0.04f, steel, ly, false);
            Box(x + 0.01f, s + 0.1f, 0.06f, 0.8f, 0.04f, steel, ly, false);
            Box(x + 0.93f, s + 0.1f, 0.06f, 0.8f, 0.04f, steel, ly, false);
        }
        Box(x - 0.05f, s - 0.05f, 1.1f, 1.1f, 0.06f, steel, y + 0.72f, false);       // cap
        Box(x + 0.25f, s + 0.25f, 0.5f, 0.5f, 0.02f, unit, y + 0.78f, false);         // cap ridge

        // Exhaust stack with a rain hat
        var pipe = P(x + 0.75f, s + 0.75f, y + 1.05f);
        RE4Kit.Tube(pipe - Vector3.up * 0.25f, pipe + Vector3.up * 0.25f, 0.07f, steel, 10);
        RE4Kit.Lathe(pipe + Vector3.up * 0.27f, Vector3.up, steel, 10, false, true, 1f, new Vector2(0f, 0f), new Vector2(0.15f, 0f), new Vector2(0.15f, 0.02f), new Vector2(0f, 0.09f));
    }

    /// <summary>
    /// One 1.5 m fire-escape step at (x, s) whose landing is at height <paramref name="h"/>.
    /// Collision is just the landing (a 0.25 m slab, bottom ~1.95 m up on the first step) so you can walk
    /// underneath; RE4Parkour's ledge check reaches 2.1 m so the slab edge is still climbable. What you see
    /// is a steel frame: slatted landing, corner posts, a railing on the street side and a ladder on the side facing the next step down. (ox, os) points away from the wall; (lx, ls) toward the lower step.
    /// </summary>
    static void FireEscapeStep(float x, float s, float h, float ox, float os, float lx, float ls)
    {
        const float W = 1.5f, half = W * 0.5f;
        Solid(x, s, W, W, 0.25f, steel, h - 0.25f);

        float cx = x + half, cs = s + half;
        // Box from a centre point in (x, s)
        void C(float px, float ps, float sx, float ss, float hh, float y) =>
            Box(px - sx * 0.5f, ps - ss * 0.5f, sx, ss, hh, steel, y, false);

        // Landing: perimeter frame + slats running out from the wall (gaps show daylight through)
        float ly = h - 0.08f;
        C(cx, s + 0.04f, W, 0.08f, 0.08f, ly);
        C(cx, s + W - 0.04f, W, 0.08f, 0.08f, ly);
        C(x + 0.04f, cs, 0.08f, W, 0.08f, ly);
        C(x + W - 0.04f, cs, 0.08f, W, 0.08f, ly);
        for (int k = 1; k < 8; k++)
        {
            float t = -half + k * W / 8f;
            if (ox != 0f) C(cx, cs + t, W, 0.09f, 0.04f, h - 0.04f);
            else C(cx + t, cs, 0.09f, W, 0.04f, h - 0.04f);
        }
        // Underside cross-beams
        if (ox != 0f) { C(cx, cs, W, 0.06f, 0.15f, h - 0.23f); }
        else { C(cx, cs, 0.06f, W, 0.15f, h - 0.23f); }

        // Corner posts down to the ground
        foreach (var (px, ps) in new[] { (x + 0.04f, s + 0.04f), (x + W - 0.04f, s + 0.04f), (x + 0.04f, s + W - 0.04f), (x + W - 0.04f, s + W - 0.04f) })
            C(px, ps, 0.08f, 0.08f, h, 0f);
        // Horizontal ties between landings, every 2.2 m
        for (float y = 2.2f; y < h - 0.5f; y += 2.2f)
        {
            C(cx + ox * (half - 0.04f), cs + os * (half - 0.04f), ox != 0f ? 0.06f : W, os != 0f ? 0.06f : W, 0.06f, y);
            C(cx + lx * (half - 0.04f), cs + ls * (half - 0.04f), lx != 0f ? 0.06f : W, ls != 0f ? 0.06f : W, 0.06f, y);
        }

        // Railing on the street side: posts, mid rail, top rail
        float rx = cx + ox * (half - 0.03f), rs = cs + os * (half - 0.03f);
        float rw = ox != 0f ? 0.05f : W, rd = os != 0f ? 0.05f : W;
        C(rx, rs, rw, rd, 0.05f, h + 0.95f);
        C(rx, rs, rw, rd, 0.04f, h + 0.5f);
        for (int k = 0; k <= 3; k++)
        {
            float t = -half + 0.03f + k * (W - 0.06f) / 3f;
            C(rx + os * t, rs + ox * t, 0.04f, 0.04f, 1f, h);
        }

        // Ladder on the face toward the lower step, from the lower landing (or ground) up to this one
        float y0 = Mathf.Max(0f, h - 2.2f);
        float fx = cx + lx * (half + 0.03f), fs = cs + ls * (half + 0.03f);
        for (int side = -1; side <= 1; side += 2)
            C(fx + ls * side * 0.25f, fs + lx * side * 0.25f, 0.04f, 0.04f, h + 0.9f - y0, y0);
        for (float y = y0 + 0.3f; y < h; y += 0.3f)
            C(fx, fs, ls != 0f ? 0.54f : 0.03f, lx != 0f ? 0.54f : 0.03f, 0.03f, y);
    }

    // ------------------------------------------------------------------ D: warehouse (10 m)

    static void BuildWarehouse()
    {
        RE4Buildings.Body(99.5f, 10f, 15.5f, 41.25f, 10f, mid2, 6);
        RE4Buildings.Trim(99.5f, 10f, 15.5f, 41.25f, 10f, hasPlinth: true, bands: false, cornice: RE4Buildings.Cornice.Full);
        RE4Buildings.Roof(99.5f, 10f, 15.5f, 41.25f, 10f);
        RE4Buildings.RollerDoor(true, 51.25f, false, 103f, 8f, 1.2f, 3.8f);   // behind the loading dock
        RE4Plaques.Place("D", false, 115f, false, 30f, 1.35f);                // on the east street
        for (float a = 13f; a < 48f; a += 4.5f)                               // clerestory windows
        {
            RE4Buildings.Window(false, 99.5f, true, a, 6.5f);
            RE4Buildings.Window(false, 115f, false, a, 6.5f);
        }
        // Loading dock + crates on the south side
        Box(101f, 51.25f, 12f, 2f, 1.2f, pavement);
        Crate(102f, 51.5f, 1.2f, 1.2f, 1.2f, 1.2f);
        Crate(110f, 51.5f, 1.2f, 1.2f, 1.2f, 1.2f);
    }

    // ------------------------------------------------------------------ Plaza

    static void BuildPlaza()
    {
        // Fountain: low basin rim (vaultable), water, centre column. Coping stones overhang the rim a little.
        var stone = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.86f, 0.82f, 0.74f), 0.2f);
        void Stone(float x, float s, float w, float d, float h, float y = 0f, bool solid = true)
        {
            RE4Kit.Box(x, s, w, d, h, stone, y, 2f, solid, true, RE4Kit.Side.None, solid ? 0f : 0.025f);
        }
        Stone(15f, 43.75f, 8f, 0.5f, 0.8f);
        Stone(15f, 51.25f, 8f, 0.5f, 0.8f);
        Stone(15f, 44.25f, 0.5f, 7f, 0.8f);
        Stone(22.5f, 44.25f, 0.5f, 7f, 0.8f);
        foreach (float s in new[] { 43.68f, 51.18f }) Stone(14.93f, s, 8.14f, 0.64f, 0.1f, 0.715f, false);
        foreach (float x in new[] { 14.93f, 22.43f }) Stone(x, 44.32f, 0.64f, 6.86f, 0.1f, 0.715f, false);
        Stone(14.9f, 43.65f, 8.2f, 8.2f, 0.28f, 0f, false);                                // plinth
        var pool = Prims.Lit(new Color(0.03f, 0.055f, 0.055f));
        pool.mainTexture = Texture2D.whiteTexture;
        RE4Streets.SetGloss(pool, 0.97f);
        Box(15.5f, 44.25f, 7f, 7f, 0.55f, pool);
        // Column: the same solid post as before, drawn as a stepped pedestal, two bowls and a finial
        Solid(18.4f, 47.15f, 1.2f, 1.2f, 2.6f, mid);
        Stone(18f, 46.75f, 2f, 2f, 0.75f, 0f, false);
        var axis = P(19f, 47.75f, 0f);
        Vector2 V(float r, float y) => new Vector2(r, y);
        RE4Kit.Lathe(axis, Vector3.up, stone, 24, false, true, 2f, V(0.6f, 0.75f), V(0.6f, 0.83f), V(0.5f, 0.9f), V(0.36f, 0.96f));
        RE4Kit.Lathe(axis, Vector3.up, stone, 20, true, true, 2f, V(0.36f, 0.96f), V(0.3f, 1.05f), V(0.36f, 1.2f), V(0.27f, 1.38f), V(0.24f, 1.5f), V(0.4f, 1.6f));
        RE4Kit.Lathe(axis, Vector3.up, stone, 28, true, true, 2f, V(0.4f, 1.6f), V(0.75f, 1.62f), V(1.02f, 1.68f), V(1.15f, 1.77f), V(1.18f, 1.83f), V(1.1f, 1.84f), V(1.0f, 1.78f), V(0f, 1.74f));
        RE4Kit.Lathe(axis, Vector3.up, pool, 24, false, false, 2f, V(1.06f, 1.805f), V(0f, 1.805f));
        RE4Kit.Lathe(axis, Vector3.up, stone, 16, true, true, 2f, V(0.24f, 1.75f), V(0.17f, 1.88f), V(0.21f, 2.02f), V(0.13f, 2.2f), V(0.3f, 2.27f));
        RE4Kit.Lathe(axis, Vector3.up, stone, 20, true, true, 2f, V(0.3f, 2.27f), V(0.44f, 2.32f), V(0.47f, 2.38f), V(0.4f, 2.37f), V(0.11f, 2.33f));
        RE4Kit.Lathe(axis, Vector3.up, stone, 14, true, true, 2f, V(0.11f, 2.33f), V(0.1f, 2.44f), V(0.17f, 2.56f), V(0.15f, 2.68f), V(0.05f, 2.8f), V(0f, 2.84f));
        // Water still trickles off the upper bowl
        var trickle = RE4Surfaces.Glow(RE4Surfaces.Halo(), Color.white);
        RE4Surfaces.Timed(trickle, "_Color", new Color(0.5f, 0.65f, 0.85f, 0.16f), new Color(0.75f, 0.8f, 0.85f, 0.3f));
        for (int k = 0; k < 8; k++)
        {
            var side = Quaternion.Euler(0f, k * 45f + 11f, 0f);
            for (int q = 0; q < 2; q++)
            {
                var strand = Prims.Make(PrimitiveType.Quad, null, P(19f, 47.75f, 1.12f) + side * (Vector3.forward * 1.16f),
                                        new Vector3(0.07f, 1.6f, 1f), trickle, false, side * Quaternion.Euler(0f, q * 90f, 0f));
                strand.name = "Fountain";
                RE4Surfaces.NoShadows(strand.GetComponent<Renderer>());
            }
        }

        // Barricades = cover: brick, capped with stone
        foreach (var (x, s, w, d) in new[] { (29f, 40.75f, 5.5f, 1.5f), (10.5f, 59.5f, 6.5f, 1.5f), (29.5f, 55.75f, 1.5f, 5.5f) })
        {
            Box(x, s, w, d, 1.1f, mid2);
            Stone(x - 0.06f, s - 0.06f, w + 0.12f, d + 0.12f, 0.12f, 0.985f, false);
        }

        // Updraft by the market hall's west wall: open the glider (Shift) and ride it up to the roofs
        RE4Updraft.Create(P(33f, 48f), 4.2f, 18f);
    }

    // ------------------------------------------------------------------ C: market hall (8 m, hollow)

    static void BuildMarketHall()
    {
        const float x0 = 37.5f, x1 = 82.5f, s0 = 37.5f, s1 = 62.5f, h = 8f, t = 0.5f, archH = 4.5f;

        // The outside of every wall is drawn as one skin; each piece here is solid, and drawn from 0.2 m in.
        const float skin = 0.2f;
        void Wall(float x, float s, float w, float d, float hh, float y = 0f)
        {
            if (w < 0.01f || d < 0.01f) return;
            Solid(x, s, w, d, hh, mid, y);
            float a = Mathf.Max(x, x0 + skin), b = Mathf.Min(x + w, x1 - skin), c = Mathf.Max(s, s0 + skin), e = Mathf.Min(s + d, s1 - skin);
            RE4Kit.Box(a, c, b - a, e - c, hh, mid, y, Tile(mid));
        }
        RE4Buildings.Walls(x0, s0, x1 - x0, s1 - s0, h, mid, 4);
        // Long walls: two of the nine bays on each side have lost their window, and you can climb through
        const float bay = 4.5f, bay0 = x0 + 1.95f, bayW = 2.5f, sill = 0.95f, bayTop = 3.9f;
        bool Broken(bool north, int k) => north ? k == 1 || k == 7 : k == 2 || k == 6;
        foreach (bool north in new[] { true, false })
        {
            float s = north ? s0 : s1 - t, from = x0;
            for (int k = 0; k < 9; k++)
            {
                if (!Broken(north, k)) continue;
                float a = bay0 + bay * k;
                Wall(from, s, a - from, t, h);
                Wall(a, s, bayW, t, sill);
                Wall(a, s, bayW, t, h - bayTop, bayTop);
                from = a + bayW;
                RE4Opening.Add(P(a + bayW * 0.5f, s + t * 0.5f, sill), north ? Vector3.back : Vector3.forward, bayW, bayTop - sill, t, true);
            }
            Wall(from, s, x1 - from, t, h);
        }

        // East wall with a 6 m opening onto the service yard
        Wall(x1 - t, s0, t, 9.5f, h);
        Wall(x1 - t, 53f, t, s1 - 53f, h);
        Wall(x1 - t, 47f, t, 6f, h - archH, archH);
        RE4Buildings.Doorway(false, x1, false, 47f, 6f, 0f, archH, skin);
        RE4Opening.Add(P(x1 - t * 0.5f, 50f, 0.15f), Vector3.left, 6f, archH - 0.15f, t, false);
        RE4Buildings.Arch(false, x1, false, 47f, 6f, archH, 0.9f, t, mid);

        // West wall with three arches onto the plaza
        float[] solidFrom = { s0, 44.5f, 52f, 59.5f };
        float[] solidTo = { 40.5f, 48f, 55.5f, s1 };
        for (int i = 0; i < solidFrom.Length; i++) Wall(x0, solidFrom[i], t, solidTo[i] - solidFrom[i], h);
        foreach (float a in new[] { 40.5f, 48f, 55.5f })
        {
            Wall(x0, a, t, 4f, h - archH, archH);
            RE4Buildings.Doorway(false, x0, true, a, 4f, 0f, archH, skin);
            RE4Opening.Add(P(x0 + t * 0.5f, a + 2f, 0.15f), Vector3.right, 4f, archH - 0.15f, t, false);
            RE4Buildings.Arch(false, x0, true, a, 4f, archH, 1.2f, t, mid);
        }

        // Roof with skylight strips, and the lantern (grapple G3). The spire comes up through a hole in the middle.
        foreach (var (a, c, w, d) in new[] { (x0, s0, x1 - x0, SpireS0 - s0), (x0, SpireS1, x1 - x0, s1 - SpireS1),
                                             (x0, SpireS0, SpireX0 - x0, SpireS1 - SpireS0), (SpireX1, SpireS0, x1 - SpireX1, SpireS1 - SpireS0) })
        {
            Solid(a, c, w, d, 0.4f, mid, h - 0.4f);
            float a0 = Mathf.Max(a, x0 + skin), a1 = Mathf.Min(a + w, x1 - skin), c0 = Mathf.Max(c, s0 + skin), c1 = Mathf.Min(c + d, s1 - skin);
            int n = Mathf.CeilToInt((a1 - a0) / 15f);
            for (int i = 0; i < n; i++)
                RE4Kit.Box(a0 + (a1 - a0) * i / n, c0, (a1 - a0) / n, c1 - c0, 0.4f, mid, h - 0.4f, Tile(mid), false, true,
                           RE4Kit.Side.North | RE4Kit.Side.South | RE4Kit.Side.East | RE4Kit.Side.West);
            RE4Buildings.Roof(a, c, w, d, h, false);
        }
        foreach (float sx in new[] { 42.5f, 53.75f, 65f }) Skylight(sx, 56f, 8.75f, 3.75f, h);
        Lantern(41f, 44.5f, 3f, 2f, h);

        // Facade: cornice, roofing and a row of high windows on the long walls
        RE4Buildings.Trim(x0, s0, x1 - x0, s1 - s0, h, hasPlinth: false, bands: false, cornice: RE4Buildings.Cornice.Full);
        RE4Buildings.Roof(x0, s0, x1 - x0, s1 - s0, h, true, false);
        RE4Plaques.Place("C", false, x0, true, 44.7f, 1.35f);                 // plaza side, between arches
        for (float a = x0 + 3f; a + 1.4f < x1 - 2f; a += 4.5f)
        {
            RE4Buildings.Window(true, s0, true, a, 5f, 1.4f, 1.5f);
            RE4Buildings.Window(true, s1, false, a, 5f, 1.4f, 1.5f);
        }
        // Long walls: a pier between each pair of windows, and an arch under each, blind but for the broken ones
        for (int k = 0; k < 10; k++)
            foreach (bool north in new[] { true, false })
            {
                float face = north ? s0 : s1, a = bay0 + bay * k;
                RE4Buildings.Pilaster(true, face, north, a - 1.3f, 0.6f, 0f, h - 0.8f, mid);
                if (k == 9) continue;
                if (!Broken(north, k)) { RE4Buildings.Recess(true, face, north, a, bayW, 0.75f, bayTop, 1.05f, low); continue; }
                RE4Buildings.Doorway(true, face, north, a, bayW, sill, bayTop - sill, skin);
                RE4Buildings.Arch(true, face, north, a, bayW, bayTop, 1.05f, t, mid);
                RE4Buildings.Sill(true, face, north, a, bayW, sill, t);
            }

        // Market stalls: cover in the aisles
        Stall(44f, 41f, 6f, 2f, 0);
        Stall(44f, 55f, 6f, 2f, 1);
        Stall(54f, 52f, 2f, 6f, 2);
        Stall(69f, 41f, 4f, 2f, 3);
        Stall(66f, 55f, 6f, 2f, 4);
        Stall(74f, 42f, 2f, 3f, 5);

        // Iron trusses and hanging lamps under the roof
        for (float x = x0 + 5f; x < x1 - 3f; x += 7f)
        {
            bool cut = x > SpireX0 && x < SpireX1;      // the spire's in the way: just the length south of it
            float from = cut ? SpireS1 : s0 + t;
            Box(x - 0.09f, from, 0.18f, s1 - t - from, 0.22f, steel, h - 0.75f, false);
            Box(x - 0.06f, from, 0.12f, s1 - t - from, 0.12f, steel, h - 1.6f, false);
            for (float s = cut ? SpireS1 + 1f : s0 + 2f; s < s1 - 1f; s += 3f)
            {
                Box(x - 0.04f, s, 0.08f, 0.08f, 0.8f, steel, h - 1.55f, false);
                RE4Kit.Tube(P(x, s, h - 1.5f), P(x, s + 1.5f, h - 0.75f), 0.03f, steel, 5, false);
                if (s + 3f < s1 - 0.5f) RE4Kit.Tube(P(x, s + 3f, h - 1.5f), P(x, s + 1.5f, h - 0.75f), 0.03f, steel, 5, false);
            }
        }
        foreach (var (x, s) in new[] { (45f, 50f), (62.5f, 54f), (73f, 50f) }) HallLamp(x, s, h);
    }

    /// <summary>
    /// Market stall: the solid counter is the same 1.2 m block as before, dressed as a boarded table with a cloth-topped
    /// frame over it and crates of whatever was on sale.
    /// </summary>
    static void Stall(float x, float s, float w, float d, int seed)
    {
        var rng = new System.Random(500 + seed);
        bool stands = RE4CityModels.Has("Fruit stand");
        if (stands) Solid(x, s, w, d, 1.2f, crate); else Box(x, s, w, d, 1.2f, crate);
        if (!stands) Box(x - 0.08f, s - 0.08f, w + 0.16f, d + 0.16f, 0.06f, frameWood, 1.17f, false);
        foreach (float px in new[] { x - 0.02f, x + w - 0.08f })
            foreach (float ps in new[] { s - 0.02f, s + d - 0.08f })
                Box(px, ps, 0.1f, 0.1f, 2.75f, frameWood, 0f, false);
        bool alongX = w > d;
        float len = alongX ? w : d;
        if (stands)
        {
            // Sloping racks of fruit, back to back
            int n = Mathf.RoundToInt(len * 0.5f);
            for (int k = 0; k < n * 2; k++)
            {
                float a = len * (k / 2) / n;
                if (alongX) FitBox("Fruit stand", x + a, s + (k % 2) * d * 0.5f, len / n, d * 0.5f, 1.2f, 0.15f, k % 2 == 0 ? 0f : 180f);
                else FitBox("Fruit stand", x + (k % 2) * w * 0.5f, s + a, w * 0.5f, len / n, 1.2f, 0.15f, k % 2 == 0 ? 270f : 90f);
            }
        }
        else for (float a = 0.25f; a < len - 0.8f; a += 0.95f)
        {
            if (rng.NextDouble() < 0.2) continue;
            float cx = x + (alongX ? a : 0.35f), cs = s + (alongX ? 0.35f : a), cw = alongX ? 0.75f : 1.2f, cd = alongX ? 1.2f : 0.75f;
            Box(cx, cs, cw, cd, 0.2f, crate, 1.23f, false);
            Material goods = Produce[rng.Next(Produce.Length)];
            for (int k = 0; k < 14; k++)
            {
                float gx = cx + 0.1f + (float)rng.NextDouble() * (cw - 0.2f), gs = cs + 0.1f + (float)rng.NextDouble() * (cd - 0.2f);
                float g = 0.13f + 0.05f * (float)rng.NextDouble();
                RE4Kit.Ball(P(gx, gs, 1.43f + 0.04f * (float)rng.NextDouble()), g * 0.5f, goods, 7, false);
            }
        }
        // Striped cloth, sagging to the front
        RE4Buildings.Cloth(x - 0.35f, s - 0.35f, w + 0.7f, d + 0.7f, 2.72f);
    }

    static Material[] produce;
    static Material[] Produce
    {
        get
        {
            if (produce != null && produce[0]) return produce;
            Color[] c = { new Color(0.46f, 0.12f, 0.06f), new Color(0.42f, 0.33f, 0.08f), new Color(0.2f, 0.27f, 0.09f), new Color(0.36f, 0.25f, 0.15f) };
            produce = new Material[c.Length];
            for (int i = 0; i < c.Length; i++) produce[i] = Prims.Lit(c[i]);
            return produce;
        }
    }

    /// <summary>Enamel shade on a long flex under the hall roof, with a warm pool of light below it.</summary>
    static void HallLamp(float x, float s, float roof)
    {
        const float y = 4.6f;
        Box(x - 0.015f, s - 0.015f, 0.03f, 0.03f, roof - 0.4f - y, dark, y, false);
        RE4Kit.Lathe(P(x, s, y - 0.14f), Vector3.up, dark, 16, true, true, 1f, new Vector2(0.4f, 0f), new Vector2(0.37f, 0.05f), new Vector2(0.2f, 0.14f), new Vector2(0.1f, 0.24f), new Vector2(0.06f, 0.36f), new Vector2(0f, 0.38f));
        RE4Kit.Lathe(P(x, s, y - 0.14f), Vector3.up, dark, 16, true, false, 1f, new Vector2(0.06f, 0.2f), new Vector2(0.19f, 0.13f), new Vector2(0.36f, 0.05f), new Vector2(0.4f, 0f));
        var bulb = Prims.Lit(new Color(1f, 0.9f, 0.7f));
        bulb.EnableKeyword("_EMISSION");
        bulb.SetColor("_EmissionColor", new Color(1f, 0.75f, 0.45f) * 2.5f);
        var b = Prims.Make(PrimitiveType.Sphere, null, P(x, s, y - 0.16f), new Vector3(0.2f, 0.16f, 0.2f), bulb, false);
        b.name = "HallLamp";
        RE4Surfaces.NoShadows(b.GetComponent<Renderer>());
        var l = new GameObject("HallLamp").AddComponent<Light>();
        l.type = LightType.Spot;
        l.transform.SetPositionAndRotation(P(x, s, y - 0.2f), Quaternion.Euler(90f, 0f, 0f));
        l.color = new Color(1f, 0.74f, 0.45f);
        l.spotAngle = 130f;
        l.range = 13f;
        l.intensity = RE4Surfaces.Lamp(1.9f);
        l.shadows = LightShadows.None;
    }

    // ------------------------------------------------------------------ E: shops (4–6 m)

    static void BuildShops()
    {
        float[] xs = { 10f, 27.5f, 45f, 62.5f };
        float[] ws = { 16.25f, 16.25f, 16.25f, 17.5f };
        float[] hs = { 5f, 4f, 5f, 6f };
        for (int i = 0; i < 4; i++)
        {
            RE4Buildings.Body(xs[i], 67.5f, ws[i], 12.5f, hs[i], low, new[] { 2, 9, 5, 12 }[i]);
            float door = xs[i] + ws[i] * 0.5f - 0.6f;
            RE4Buildings.AwningOn(true, 67.5f, true, xs[i] + 0.4f, ws[i] - 0.8f, 1.5f, 2.92f);
            RE4Buildings.Sign(true, 67.5f, true, xs[i] + 2f, ws[i] - 4f, 3.3f, i);
            RE4Buildings.Trim(xs[i], 67.5f, ws[i], 12.5f, hs[i], hasPlinth: true, bands: false, cornice: RE4Buildings.Cornice.Thin);
            RE4Buildings.Roof(xs[i], 67.5f, ws[i], 12.5f, hs[i]);
            RE4Buildings.Door(true, 67.5f, true, door);
            RE4Plaques.Place("E" + (i + 1), true, 67.5f, true,
                             xs[i] + RE4Plaques.Spot(ws[i], door - xs[i] - 0.15f, door - xs[i] + 1.35f), 1.35f);
            ShopFace(xs[i], ws[i], hs[i], door, i);
        }

        // Way up from Canal Road: dumpster → crate → E1 roof
        Dumpster(21f, 80f, 2f, 1.5f, 1.6f);
        Crate(23f, 80f, 2f, 1.5f, 3.2f, 0f);
    }

    /// <summary>Plank crate with a timber frame and braces round every side.</summary>
    static void Crate(float x, float s, float w, float d, float h, float y)
    {
        if (RE4CityModels.Has("Crate"))
        {
            Solid(x, s, w, d, h, crate, y);
            int n = Mathf.Max(1, Mathf.RoundToInt(h / ((w + d) * 0.5f)));       // a tall one is a few, one on another
            for (int k = 0; k < n; k++) FitBox("Crate", x, s, w, d, h / n, y + k * h / n, 90f * (Mathf.RoundToInt(x * 7f + s) + k));
            return;
        }
        Box(x, s, w, d, h, crate, y);
        const float b = 0.12f, o = 0.03f;
        void Bar(float bx, float bs, float bw, float bd, float bh, float by) => Box(bx, bs, bw, bd, bh, frameWood, by, false);
        foreach (float yy in new[] { y, y + h * 0.5f - b * 0.5f, y + h - b })
        {
            Bar(x - o, s - o, w + 2f * o, b, b, yy);
            Bar(x - o, s + d - b + o, w + 2f * o, b, b, yy);
            Bar(x - o, s - o, b, d + 2f * o, b, yy);
            Bar(x + w - b + o, s - o, b, d + 2f * o, b, yy);
        }
        foreach (float px in new[] { x - o, x + w - b + o })
            foreach (float ps in new[] { s - o, s + d - b + o })
                Bar(px, ps, b, b, h, y);
    }

    /// <summary>Steel skip bin: ribbed sides, a split lid propped a little open and castors. Same solid block as before.</summary>
    static void Dumpster(float x, float s, float w, float d, float h)
    {
        var paint = Prims.Lit(new Color(0.13f, 0.22f, 0.17f));
        RE4Streets.SetGloss(paint, 0.4f);
        Solid(x, s, w, d, h, paint);
        if (FitBox((Mathf.RoundToInt(x + s) & 1) == 0 ? "Dumpster" : "Dumpster Blue", x, s, w, d, h, 0f, w >= d ? 180f : 90f)) return;
        Box(x + 0.04f, s + 0.04f, w - 0.08f, d - 0.08f, h - 0.28f, paint, 0.16f, false);
        for (float a = 0.1f; a < w - 0.1f; a += 0.36f) Box(x + a, s + d - 0.05f, 0.08f, 0.06f, h - 0.36f, paint, 0.2f, false);
        Box(x, s, w, d, 0.09f, paint, h - 0.2f, false);
        for (int k = 0; k < 2; k++)
            RE4Kit.Box(P(x + w * (0.25f + 0.5f * k), s + d * 0.5f, h - 0.06f), new Vector3(w * 0.48f, 0.05f, d), Quaternion.Euler(k == 0 ? -3f : 2f, 0f, 0f), dark);
        foreach (float px in new[] { x + 0.15f, x + w - 0.35f })
            foreach (float ps in new[] { s + 0.15f, s + d - 0.3f })
                Box(px, ps, 0.2f, 0.12f, 0.16f, dark, 0f, false);
    }

    // ------------------------------------------------------------------ F: construction site

    static void BuildConstructionSite()
    {
        // Low fence on the street sides
        var fences = new[]
        {
            Solid(84.5f, 79.6f, 30.5f, 0.2f, 1f, steel),
            Solid(114.8f, 58.75f, 0.2f, 21f, 1f, steel),
        };

        // Stacked container tiers: 2.2 / 4.4 / 6.6 m, a climbable staircase
        var containers = new[]
        {
            Solid(88f, 66f, 6f, 2.5f, 2.2f, awning),
            Solid(94f, 66f, 6f, 2.5f, 4.4f, water),
            Solid(100f, 66f, 6f, 2.5f, 6.6f, crate),
        };

        // Crane: mast, jib (grapple G4 at the far end), hook block
        var mast = Solid(100.2f, 72f, 1.6f, 1.6f, 20f, awning);
        var jib = Solid(86f, 72.3f, 27f, 1f, 1f, awning, 20f);
        Box(111.6f, 72.4f, 0.8f, 0.8f, 1f, dark, 16f);
        Box(111.95f, 72.75f, 0.1f, 0.1f, 3f, dark, 17f, false);

        // Detail: these colliders stay as they are; the site draws detailed versions over them
        RE4ConstructionSite.Build(containers, mast, jib, fences);
        RE4Plaques.Place("F", true, 79.84f, false, 98.4f, 0.4f);              // on the south fence
    }

    // ------------------------------------------------------------------ Ziplines and swing bars

    /// <summary>
    /// Fast ways between the roofs: three ziplines (tower → hall, B3 → hall, warehouse → shop E4) and
    /// scaffold swing bars over the tenement gaps and from shop E3 up onto the market hall.
    /// </summary>
    static void BuildRooftopRoutes()
    {
        // (Posts stand near the roof edges, so a rider's feet clear the edge they leave over.)
        RE4Zipline.Create(P(24f, 24f, 23.4f), P(52f, 46f, 8f));       // clock tower roof → market hall roof
        RE4Zipline.Create(P(86.5f, 27f, 12f), P(76f, 42f, 8f));       // B3 roof → hall roof (NE)
        RE4Zipline.Create(P(104f, 49.5f, 10f), P(72f, 73f, 6f));      // warehouse roof → shop E4 roof

        RE4Bar.Create(P(52f, 17f, 14.2f), P(52f, 21f, 14.2f), 0f);    // over the B1 / B2 gap
        RE4Bar.Create(P(77.5f, 14f, 14.2f), P(77.5f, 18f, 14.2f), 0f); // over the B2 / B3 gap
        RE4Bar.Create(P(48f, 65f, 8f), P(54f, 65f, 8f), 0f);          // shop E3 roof → swing up onto the hall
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
        // Fliers perched on the clock tower: they take off when you come near
        if (RE4Target.FliersEnabled)
        foreach (var (fx, fs) in new[] { (12.5f, 12.5f), (22.5f, 22.5f) })
        {
            var f = RE4Target.CreateZombie(P(fx, fs, 23.4f), Random.Range(0f, 360f), variant++, flier: true);
            f.aggroRange = 30f;
        }
        // 4 Service yard
        Z(88f, 44f);
        Z(92f, 50f);
        // The districts beyond the ring
        DistrictDead(Z);
    }
}
