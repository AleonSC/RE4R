using UnityEngine;

/// <summary>
/// What was left in the streets of <see cref="RE4CityBlock"/>: parked and crashed cars, a bus, roadblocks, trees, benches,
/// kiosks, crates and rubbish. Most of it is there to be used: bonnets and barriers to vault, roofs to jump off, heaps to
/// land on. Middle lanes stay clear for running, and for the dead.
/// </summary>
public static partial class RE4CityBlock
{
    static Material[] carPaint;
    static Material tyre, autoGlass, chrome, headlamp, tailLamp, barkMat, soil, sack, kioskPaint, phoneRed, paper, barrelBlue;

    static void PropMaterials()
    {
        Color[] paints =
        {
            new Color(0.21f, 0.24f, 0.27f), new Color(0.36f, 0.08f, 0.06f), new Color(0.50f, 0.49f, 0.45f),
            new Color(0.10f, 0.17f, 0.15f), new Color(0.13f, 0.18f, 0.30f), new Color(0.45f, 0.36f, 0.16f),
        };
        carPaint = new Material[paints.Length];
        for (int i = 0; i < paints.Length; i++) { carPaint[i] = Prims.Lit(paints[i]); RE4Streets.SetGloss(carPaint[i], 0.72f); }
        Material Col(float r, float g, float b, float gloss) { var m = Prims.Lit(new Color(r, g, b)); RE4Streets.SetGloss(m, gloss); return m; }
        tyre = Col(0.035f, 0.035f, 0.037f, 0.2f);
        autoGlass = Col(0.045f, 0.055f, 0.06f, 0.94f);
        chrome = Col(0.45f, 0.46f, 0.47f, 0.8f);
        headlamp = Col(0.75f, 0.76f, 0.72f, 0.9f);
        tailLamp = Col(0.35f, 0.03f, 0.02f, 0.8f);
        barkMat = Col(0.15f, 0.12f, 0.1f, 0.1f);
        RE4Kit.SeenFar.Clear();
        RE4Kit.SeenFar.Add(barkMat);
        soil = Col(0.1f, 0.075f, 0.055f, 0.05f);
        sack = RE4Streets.Textured(RE4Surfaces.Burlap(), new Color(0.55f, 0.48f, 0.36f), 0.05f);
        kioskPaint = Col(0.1f, 0.22f, 0.2f, 0.4f);
        phoneRed = Col(0.42f, 0.05f, 0.04f, 0.55f);
        paper = Col(0.55f, 0.54f, 0.5f, 0.1f);
        barrelBlue = Col(0.1f, 0.2f, 0.33f, 0.45f);
        Sfx.SetSurface(Sfx.Surface.Metal, carPaint);
        Sfx.SetSurface(Sfx.Surface.Metal, chrome, kioskPaint, phoneRed, barrelBlue);
        Sfx.SetSurface(Sfx.Surface.Gravel, sack);
    }

    static void BuildStreetProps()
    {
        // ---- Mill Lane (the lane at x = 3 stays open)
        Car(-6.7f, 37f, 181f, 0);
        Car(-6.6f, 45.5f, 178f, 2);
        Van(-6.5f, 80.5f, 2f, 4);
        Car(-2.6f, 24f, 128f, 1);
        Car(5.9f, 21f, 2f, 3);
        Barriers(-7f, 12.5f, 3, true, 2.4f);
        Tree(8.6f, 25f, 1); Tree(8.6f, 65f, 2);
        Bench(8.7f, 33.5f, false);

        // ---- Canal Road: a bus across the carriageway, with a car up against it to climb by
        Bus(83.5f, 91.4f, 74f);
        Car(76.4f, 88.4f, 40f, 5);
        Car(16f, 96.6f, 91f, 4);
        Car(33.5f, 96.7f, 268f, 1);
        Car(66.5f, 96.6f, 90f, 0);
        Car(29f, 84.4f, 272f, 2);
        Van(107f, 96.4f, 92f, 0);
        Barriers(59f, 86.6f, 4, false, 2.3f);
        Sandbags(63.2f, 92.4f, 3.4f, 0.8f, 1f);
        Tree(88f, 81.9f, 3); Tree(110f, 81.9f, 4);
        PhoneBox(31.6f, 81.9f); PhoneBox(32.7f, 81.9f);

        // ---- North street
        Car(12f, -6.7f, 268f, 3);
        Car(33f, -6.6f, 92f, 5);
        Car(64f, -6.7f, 271f, 0);
        Van(99f, -6.4f, 89f, 2);
        Car(24f, 5.7f, 90f, 1);
        Car(72f, 5.6f, 93f, 4);
        Car(88.5f, 1.2f, 47f, 2);
        Barriers(55f, -4.6f, 4, true, 2.3f);
        Sandbags(105f, 0.4f, 0.8f, 3.6f, 1f);
        BusShelter(29.4f, 7.2f, true);
        Tree(26f, 8.7f, 5); Tree(65.5f, 8.7f, 6); Tree(105f, 8.7f, 7);
        Bench(68f, 8.7f, true);

        // ---- East street
        Car(131.9f, 16f, 1f, 1);
        Car(131.8f, 62f, 179f, 3);
        Car(131.9f, 74.5f, 183f, 0);
        Car(119.3f, 27f, 181f, 5);
        Van(125.2f, 52.5f, 24f, 1);
        Car(122.3f, 57.4f, 312f, 2);
        Barriers(121f, 11f, 4, true, 2.4f);
        Tree(116.4f, 25f, 8); Tree(116.4f, 46f, 9); Tree(116.4f, 66f, 10);
        Bench(116.2f, 49.5f, false);
        BusShelter(115.4f, 68.5f, false);

        // ---- Plaza
        Kiosk(10.6f, 49.6f);
        Bench(24.6f, 45.2f, false); Bench(24.6f, 49.2f, false); Bench(17.9f, 53.3f, true);
        Planter(9.9f, 34f, 1.6f, 1.6f, 11); Planter(35f, 33.2f, 1.6f, 1.6f, 12); Planter(24.4f, 62.6f, 1.6f, 1.6f, 13);
        CafeTable(13.2f, 65.2f); CafeTable(16.1f, 64.7f);

        // ---- Lanes behind the market hall and the shops
        PalletStack(34.2f, 29.6f, 5); PalletStack(49.4f, 35.6f, 3);
        Crate(47.4f, 29.4f, 1.2f, 1.2f, 1.2f, 0.15f); Crate(48.8f, 29.5f, 1.1f, 1.1f, 1.1f, 0.15f); Crate(48f, 29.5f, 1.1f, 1f, 1f, 1.35f);
        Dumpster(56.2f, 29.2f, 2f, 1.4f, 1.6f);
        RubbishHeap(58.6f, 29.2f, 2.4f, 2f, 0.15f);
        Barrel(69.4f, 36.6f, 0.15f); Barrel(70.1f, 36.9f, 0.15f); Barrel(69.9f, 36.2f, 0.15f);
        Dumpster(75.6f, 35.6f, 2f, 1.4f, 1.6f);
        PalletStack(80.4f, 29.6f, 6);
        Crate(56.8f, 63.1f, 1.2f, 1.2f, 1.2f, 0.15f); Barrel(58.6f, 63.4f, 0.15f);
        PalletStack(80.4f, 63.4f, 4);

        // ---- Service yard
        Van(86.6f, 36.8f, 158f, 3);
        PalletStack(83.2f, 55.2f, 7); PalletStack(84.7f, 55.2f, 4);
        Barrel(83.4f, 31f, 0.15f); Barrel(84.1f, 31.3f, 0.15f);

        SideStreets();
        BackAlleys();
        Wires();
        Litter();
    }

    /// <summary>The 6 m streets between the outer buildings: bins and heaps against one wall, the way through left open.</summary>
    static void SideStreets()
    {
        // Under each scaffold and bar there's something to break a fall
        RubbishHeap(-6.4f, -13.6f, 2.2f, 2.8f);
        RubbishHeap(48.3f, -20.6f, 2.2f, 2.6f);
        Dumpster(48.3f, -14f, 2f, 1.4f, 1.6f);
        Crate(20.4f, -13f, 1.3f, 1.3f, 1.3f, 0.02f); Barrel(20.6f, -14.4f, 0.02f);
        RubbishHeap(131f, -13.4f, 2.4f, 2.4f);
        Dumpster(142.4f, 19f, 2f, 1.4f, 1.6f);
        RubbishHeap(142.6f, 53f, 2.6f, 2.2f);
        RubbishHeap(141.6f, 77f, 2.6f, 2.4f);
        Dumpster(136.2f, 95f, 2f, 1.4f, 1.6f);
        RubbishHeap(130f, 109.6f, 2.4f, 2.4f);
        PalletStack(103.2f, 102.4f, 5);
        RubbishHeap(105.4f, 109.8f, 2.4f, 2.6f);
        Crate(76.4f, 111.2f, 1.2f, 1.2f, 1.2f, 0.02f);
        RubbishHeap(50.1f, 109.6f, 1.8f, 3f);
        RubbishHeap(14.4f, 110.4f, 2.4f, 2.4f);
        RubbishHeap(-9.4f, 109.8f, 2.4f, 2.4f);
        Dumpster(-13f, 98.2f, 2f, 1.4f, 1.6f);
        RubbishHeap(-13.4f, 53.2f, 2.6f, 2.2f);
        Crate(-12.4f, 26.6f, 1.3f, 1.3f, 1.3f, 0.02f); Crate(-13.8f, 26.7f, 1.1f, 1.1f, 1.1f, 0.02f);
        RubbishHeap(-13.6f, -8.8f, 2.6f, 2.2f);
    }

    /// <summary>Service alleys behind the ring: hurdles all the way along, with room to get by on the wall side.</summary>
    static void BackAlleys()
    {
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;                                     // north, south, west, east
            float len = alongX ? Width + 40f : Depth + 40f;
            // v = 0 at the buildings' backs, growing toward the quarantine wall
            void Put(float a, float v, float la, float lv, System.Action<float, float> what)
            {
                float across = side == 0 ? -RingFar - v - lv : side == 1 ? Depth + RingFar + v : side == 2 ? -RingFar - v - lv : Width + RingFar + v;
                foreach (float shift in new[] { 0f, 2.8f, -2.8f })                // not across a back door or window
                {
                    float at = -20f + a + shift;
                    if (alongX ? RE4Opening.Fouls(at, across, la, lv) : RE4Opening.Fouls(across, at, lv, la)) continue;
                    if (alongX) what(at, across); else what(across, at);
                    return;
                }
            }
            int k = 0;
            for (float a = 5f + side * 1.7f; a < len - 5f; a += 8.3f, k++)
            {
                switch ((k + side * 2) % 6)
                {
                    case 0: Put(a, 0.5f, 2f, 1.4f, (x, s) => Dumpster(x, s, alongX ? 2f : 1.4f, alongX ? 1.4f : 2f, 1.6f)); break;
                    case 1: Put(a, 0.4f, 0.12f, 3.6f, (x, s) => BoardFence(x, s, alongX ? 0.12f : 3.6f, alongX ? 3.6f : 0.12f, 1.15f)); break;
                    case 2: Put(a, 3.4f, 1.3f, 1.3f, (x, s) => PalletStack(x, s, 5)); break;
                    case 3: Put(a, 0.4f, 2.4f, 2.2f, (x, s) => RubbishHeap(x, s, alongX ? 2.4f : 2.2f, alongX ? 2.2f : 2.4f)); break;
                    case 4: Put(a, 1.8f, 1.2f, 1.2f, (x, s) => { Crate(x, s, 1.2f, 1.2f, 1.2f, 0.02f); Barrel(x + 1.8f, s + 0.5f, 0.02f); }); break;
                    default: Put(a, 1.2f, 0.12f, 3.4f, (x, s) => BoardFence(x, s, alongX ? 0.12f : 3.4f, alongX ? 3.4f : 0.12f, 1.9f)); break;
                }
            }
        }
    }

    // ------------------------------------------------------------------ Vehicles

    /// <summary>Somewhere to build a vehicle: x to its right, y up, z forward from the middle of its footprint.</summary>
    readonly struct Rig
    {
        readonly Vector3 o; readonly Quaternion q;
        public Rig(float x, float s, float heading) { o = P(x, s, 0.02f); q = Quaternion.Euler(0f, heading, 0f); }
        public Vector3 At(float x, float y, float z) => o + q * new Vector3(x, y, z);
        public void Box(float x, float y, float z, float w, float h, float l, Material m, float bevel = 0f, bool shadow = true, float pitch = 0f) =>
            RE4Kit.Box(At(x, y, z), new Vector3(w, h, l), q * Quaternion.Euler(pitch, 0f, 0f), m, 1.5f, shadow, RE4Kit.Side.None, bevel);
        public bool Model(string name, float x, float y, float z) => RE4CityModels.Place(name, o, q, new Vector3(x, y, z));
        public GameObject Solid(float y0, float y1, float z0, float z1, float w, Material m)
        {
            var go = RE4Kit.Solid(At(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(w, y1 - y0, z1 - z0), q, m);
            go.name = "Vehicle";
            return go;
        }
        /// <summary>Panelled skin through sections given as (z, half width, sill, waist, top, half width at the top).</summary>
        public void Shell(Material m, params (float z, float w, float y0, float y1, float y2, float wt)[] c)
        {
            var rings = new Vector3[c.Length][];
            for (int i = 0; i < c.Length; i++)
            {
                var (z, w, y0, y1, y2, wt) = c[i];
                rings[i] = new[]
                {
                    At(-w * 0.93f, y0, z), At(-w, y0 + (y1 - y0) * 0.3f, z), At(-w, y1, z), At(-(w + wt) * 0.5f, y1 + (y2 - y1) * 0.72f, z), At(-wt * 0.86f, y2, z),
                    At(wt * 0.86f, y2, z), At((w + wt) * 0.5f, y1 + (y2 - y1) * 0.72f, z), At(w, y1, z), At(w, y0 + (y1 - y0) * 0.3f, z), At(w * 0.93f, y0, z),
                };
            }
            RE4Kit.Loft(rings, m, 1.5f, 32f);
        }
        public void Wheel(float x, float z, float r, bool flat)
        {
            float side = Mathf.Sign(x), y = flat ? r * 0.82f : r;
            Vector3 c = At(x, y, z), outward = q * Vector3.right * side;
            RE4Kit.Lathe(c - outward * 0.2f, outward, tyre, 16, false, true, 1f, V2(r * 0.7f, 0f), V2(r * 0.96f, 0f), V2(r, 0.03f), V2(r, 0.17f), V2(r * 0.94f, 0.2f), V2(r * 0.62f, 0.2f), V2(r * 0.6f, 0.19f));
            RE4Kit.Lathe(c - outward * 0.01f, outward, chrome, 12, false, true, 1f, V2(r * 0.62f, 0f), V2(r * 0.6f, 0.02f), V2(r * 0.25f, -0.01f), V2(r * 0.22f, 0.03f), V2(0f, 0.035f));
            // Arch: a dark well just proud of the bodywork
            RE4Kit.Lathe(At(x, r + 0.02f, z) - outward * 0.035f, outward, tyre, 18, false, false, 1f, V2(r + 0.07f, 0f), V2(r + 0.07f, 0.05f), V2(r + 0.03f, 0.053f), V2(r + 0.03f, 0.022f), V2(0f, 0.022f));
        }
    }

    /// <summary>
    /// Saloon car, 4.3 × 1.76 m, middle at (x, s), facing <paramref name="heading"/>° (0 = north, 90 = east). Bonnet and boot are
    /// 0.86 m up, the roof 1.4 m.
    /// </summary>
    static void Car(float x, float s, float heading, int paint)
    {
        var r = new Rig(x, s, heading);
        var m = carPaint[paint % carPaint.Length];
        int seed = Mathf.RoundToInt(x * 3f + s * 7f);
        r.Solid(0f, 0.86f, -2.1f, 2.12f, 1.74f, m);
        r.Solid(0.86f, 1.415f, -1.12f, 0.6f, 1.3f, m);
        // From Blender; the estates are a little too big for the space there is
        if (paint % 2 == 0 ? r.Model(new[] { "Car A", "Old estate car cream", "Old estate car blue" }[paint / 2 % 3], paint == 0 ? 1f : 0.95f, paint == 0 ? 0.97f : 0.88f, paint == 0 ? 1f : 0.93f)
                           : r.Model(new[] { "Car B", "Old estate car", "Car C" }[paint / 2 % 3], paint == 3 ? 0.95f : 1f, paint == 3 ? 0.88f : 0.97f, paint == 3 ? 0.93f : 1f)) return;
        r.Shell(m, (-2.12f, 0.76f, 0.34f, 0.62f, 0.80f, 0.72f), (-2.0f, 0.84f, 0.27f, 0.68f, 0.89f, 0.78f), (-1.2f, 0.88f, 0.24f, 0.70f, 0.93f, 0.80f), (0.0f, 0.88f, 0.22f, 0.70f, 0.94f, 0.80f),
                   (0.85f, 0.88f, 0.22f, 0.70f, 0.93f, 0.80f), (1.7f, 0.86f, 0.25f, 0.68f, 0.84f, 0.76f), (2.05f, 0.80f, 0.29f, 0.60f, 0.76f, 0.70f), (2.16f, 0.72f, 0.34f, 0.55f, 0.66f, 0.62f));
        // Cabin: glass all round under a painted roof and pillars
        float cab = -0.25f;
        var glassRings = new Vector3[4][];
        var c = new[] { (z: -1.42f, w: 0.78f, y: 0.93f), (z: -0.86f, w: 0.62f, y: 1.37f), (z: 0.28f, w: 0.62f, y: 1.38f), (z: 1.02f, w: 0.76f, y: 0.93f) };
        for (int i = 0; i < 4; i++)
        {
            float bw = i == 0 || i == 3 ? c[i].w : 0.78f;
            glassRings[i] = new[] { r.At(-bw, 0.9f, c[i].z), r.At(-c[i].w, c[i].y, c[i].z), r.At(c[i].w, c[i].y, c[i].z), r.At(bw, 0.9f, c[i].z) };
        }
        RE4Kit.Loft(glassRings, autoGlass, 1.5f, 20f);
        r.Box(0f, 1.395f, -0.29f, 1.22f, 0.045f, 1.24f, m, 0.02f);
        void Pillar(float x0, float y0, float z0, float x1, float y1, float z1, float w)
        {
            foreach (float k in new[] { -1f, 1f }) RE4Kit.Beam(r.At(k * x0, y0, z0), r.At(k * x1, y1, z1), w, 0.05f, m, 1.5f, false, true, 0.01f);
        }
        Pillar(0.77f, 0.92f, 1.03f, 0.615f, 1.39f, 0.29f, 0.07f);
        Pillar(0.78f, 0.92f, -1.42f, 0.615f, 1.39f, -0.87f, 0.12f);
        Pillar(0.79f, 0.92f, cab, 0.625f, 1.39f, cab, 0.08f);
        Pillar(0.625f, 1.385f, -0.9f, 0.625f, 1.385f, 0.3f, 0.05f);

        // Bumpers, lights, plates, grille
        r.Box(0f, 0.42f, 2.13f, 1.62f, 0.15f, 0.14f, chrome, 0.04f);
        r.Box(0f, 0.44f, -2.11f, 1.6f, 0.15f, 0.14f, chrome, 0.04f);
        r.Box(0f, 0.585f, 2.15f, 0.72f, 0.12f, 0.05f, dark);
        for (int k = 0; k < 4; k++) r.Box(0f, 0.545f + k * 0.026f, 2.178f, 0.7f, 0.008f, 0.01f, chrome, 0f, false);
        foreach (float k in new[] { -1f, 1f })
        {
            RE4Kit.Tube(r.At(k * 0.54f, 0.59f, 2.05f), r.At(k * 0.54f, 0.59f, 2.17f), 0.088f, chrome, 12);
            RE4Kit.Tube(r.At(k * 0.54f, 0.59f, 2.1f), r.At(k * 0.54f, 0.59f, 2.178f), 0.072f, headlamp, 12);
            r.Box(k * 0.6f, 0.68f, -2.06f, 0.24f, 0.13f, 0.14f, tailLamp, 0.02f, false);
            r.Box(k * 0.93f, 0.99f, 0.78f, 0.17f, 0.11f, 0.07f, m, 0.025f);
            // Door cuts, handles and a sill trim
            foreach (float z in new[] { 0.78f, cab, -1.12f }) r.Box(k * 0.882f, 0.56f, z, 0.006f, 0.6f, 0.012f, dark, 0f, false);
            foreach (float z in new[] { -0.1f, -0.98f }) r.Box(k * 0.885f, 0.76f, z, 0.03f, 0.025f, 0.13f, chrome, 0.006f, false);
            r.Box(k * 0.885f, 0.3f, -0.2f, 0.02f, 0.05f, 2.3f, dark, 0f, false);
            r.Wheel(k * 0.9f, 1.33f, 0.31f, (seed + (k > 0 ? 1 : 0)) % 3 == 0);
            r.Wheel(k * 0.9f, -1.3f, 0.31f, (seed + (k > 0 ? 1 : 0)) % 5 == 0);
            r.Box(k * 0.3f, 0.945f, 1.13f, 0.5f, 0.012f, 0.02f, dark, 0f, false);        // wipers
        }
        r.Box(0f, 0.43f, 2.205f, 0.46f, 0.1f, 0.01f, paper, 0f, false);
        r.Box(0f, 0.62f, -2.125f, 0.46f, 0.1f, 0.01f, paper, 0f, false);
        r.Box(0f, 0.2f, 0f, 1.5f, 0.12f, 3.8f, tyre);
    }

    /// <summary>Panel van, 4.9 × 1.95 m and 2.2 m tall.</summary>
    static void Van(float x, float s, float heading, int paint)
    {
        var r = new Rig(x, s, heading);
        var m = carPaint[paint % carPaint.Length];
        r.Solid(0f, 2.2f, -2.4f, 1.3f, 1.9f, m);
        r.Solid(0f, 1.08f, 1.3f, 2.44f, 1.86f, m);
        if (r.Model(new[] { "Ambulance", "Works van", "Delivery van" }[paint % 3], 1f, 1f, 1f)) return;
        r.Shell(m, (-2.44f, 0.9f, 0.4f, 1.5f, 2.08f, 0.82f), (-2.36f, 0.95f, 0.34f, 1.55f, 2.17f, 0.86f), (0.9f, 0.97f, 0.32f, 1.55f, 2.18f, 0.87f), (1.25f, 0.97f, 0.32f, 1.4f, 2.08f, 0.85f),
                   (1.95f, 0.96f, 0.32f, 1.05f, 1.22f, 0.86f), (2.36f, 0.92f, 0.34f, 0.92f, 1.02f, 0.8f), (2.47f, 0.84f, 0.4f, 0.8f, 0.88f, 0.72f));
        // Windscreen, side windows, rear lights
        Vector3 a = r.At(0f, 2.02f, 1.31f), b = r.At(0f, 1.27f, 1.93f);
        RE4Kit.Beam(a, b, 1.5f, 0.03f, autoGlass, 1.5f);
        foreach (float k in new[] { -1f, 1f })
        {
            RE4Kit.Prism(r.At(k * 0.935f, 0f, 0f), r.At(k * 0.985f, 0f, 0f), r.At(0f, 0f, 1f) - r.At(0f, 0f, 0f), Vector3.up, autoGlass, 1.5f, false,
                         V2(0.35f, 1.28f), V2(1.62f, 1.28f), V2(1.2f, 1.86f), V2(0.35f, 1.86f));
            r.Box(k * 1.02f, 1.35f, 1.55f, 0.1f, 0.24f, 0.13f, dark, 0.02f);
            foreach (float z in new[] { 0.25f, 1.62f, -0.95f }) r.Box(k * 0.972f, 0.95f, z, 0.008f, 1.1f, 0.014f, dark, 0f, false);
            r.Box(k * 0.975f, 1.0f, 0.42f, 0.03f, 0.04f, 0.16f, chrome, 0f, false);
            r.Box(k * 0.976f, 1.42f, -1.0f, 0.02f, 0.03f, 1.4f, dark, 0f, false);
            r.Box(k * 0.82f, 1.05f, -2.44f, 0.12f, 0.42f, 0.05f, tailLamp, 0.01f, false);
            RE4Kit.Tube(r.At(k * 0.64f, 0.74f, 2.36f), r.At(k * 0.64f, 0.74f, 2.5f), 0.1f, headlamp, 12);
            r.Wheel(k * 0.99f, 1.6f, 0.34f, k > 0f);
            r.Wheel(k * 0.99f, -1.55f, 0.34f, false);
        }
        r.Box(0f, 1.2f, -2.45f, 0.016f, 1.5f, 0.01f, dark, 0f, false);
        r.Box(0f, 1.52f, -2.452f, 1.35f, 0.42f, 0.02f, autoGlass, 0f, false);
        r.Box(0f, 0.46f, 2.46f, 1.8f, 0.2f, 0.14f, dark, 0.04f);
        r.Box(0f, 0.46f, -2.46f, 1.8f, 0.18f, 0.14f, dark, 0.04f);
        r.Box(0f, 0.66f, 2.48f, 0.9f, 0.14f, 0.03f, dark);
        foreach (float k in new[] { -0.6f, 0.6f }) RE4Kit.Tube(r.At(k, 2.24f, -2f), r.At(k, 2.24f, 0.7f), 0.02f, dark, 6);
        for (float z = -1.8f; z < 0.8f; z += 0.8f) RE4Kit.Tube(r.At(-0.75f, 2.24f, z), r.At(0.75f, 2.24f, z), 0.02f, dark, 6);
        r.Box(0f, 0.28f, 0f, 1.7f, 0.12f, 4.4f, tyre);
    }

    /// <summary>City bus, 10.6 × 2.5 m and 3 m tall, slewed across the road where it stopped.</summary>
    static void Bus(float x, float s, float heading)
    {
        var r = new Rig(x, s, heading);
        var m = carPaint[5]; var trim = carPaint[2];
        r.Solid(0f, 3.0f, -5.3f, 5.34f, 2.46f, m);
        if (r.Model("Abandoned bus", 1f, 1f, 1f)) return;
        r.Shell(m, (-5.3f, 1.16f, 0.36f, 2.5f, 2.9f, 1.02f), (-5.2f, 1.24f, 0.32f, 2.6f, 3.0f, 1.1f), (5.0f, 1.24f, 0.32f, 2.6f, 3.0f, 1.1f), (5.28f, 1.2f, 0.34f, 2.5f, 2.92f, 1.04f), (5.36f, 1.1f, 0.4f, 2.4f, 2.8f, 0.96f));
        foreach (float k in new[] { -1f, 1f })
        {
            for (int i = 0; i < 7; i++)
            {
                bool door = k > 0f && (i == 6 || i == 3);
                float z = -4.5f + i * 1.42f;
                r.Box(k * 1.235f, door ? 1.45f : 1.78f, z, 0.03f, door ? 2.1f : 0.98f, 1.22f, autoGlass, 0f, false);
                r.Box(k * 1.25f, door ? 1.45f : 1.78f, z, 0.012f, door ? 2.1f : 0.98f, 0.03f, dark, 0f, false);
            }
            r.Box(k * 1.245f, 1.1f, 0f, 0.02f, 0.1f, 10.1f, trim, 0f, false);
            r.Box(k * 1.245f, 0.5f, 0f, 0.02f, 0.05f, 10.1f, dark, 0f, false);
            r.Wheel(k * 1.26f, 3.0f, 0.46f, false);
            r.Wheel(k * 1.26f, -2.9f, 0.46f, k > 0f);
            RE4Kit.Tube(r.At(k * 0.86f, 0.78f, 5.3f), r.At(k * 0.86f, 0.78f, 5.4f), 0.12f, headlamp, 12);
            r.Box(k * 0.98f, 0.9f, -5.3f, 0.2f, 0.4f, 0.05f, tailLamp, 0f, false);
            RE4Kit.Tube(r.At(k * 1.15f, 2.5f, 5.3f), r.At(k * 1.42f, 2.3f, 5.55f), 0.02f, dark, 6);
            r.Box(k * 1.42f, 2.1f, 5.55f, 0.2f, 0.4f, 0.06f, dark, 0.02f);
        }
        r.Box(0f, 1.75f, 5.35f, 2.05f, 1.2f, 0.05f, autoGlass, 0f, false);
        r.Box(0f, 1.75f, 5.38f, 0.05f, 1.2f, 0.02f, dark, 0f, false);
        r.Box(0f, 2.6f, 5.34f, 1.6f, 0.26f, 0.05f, dark, 0f, false);
        r.Box(0f, 1.9f, -5.28f, 1.9f, 0.8f, 0.05f, autoGlass, 0f, false);
        r.Box(0f, 0.48f, 5.36f, 2.3f, 0.26f, 0.16f, dark, 0.05f);
        r.Box(0f, 0.48f, -5.3f, 2.3f, 0.26f, 0.16f, dark, 0.05f);
        for (int k = 0; k < 2; k++) r.Box(0f, 3.06f, -2.4f + 4.4f * k, 1.2f, 0.14f, 1.5f, trim, 0.05f);      // roof hatches
        r.Box(0f, 0.28f, 0f, 2.1f, 0.14f, 10f, tyre);
    }

    // ------------------------------------------------------------------ Roadblocks

    /// <summary>A line of concrete barriers from (x, s), 2 m each, a gap of <paramref name="pitch"/> − 2 between them.</summary>
    static void Barriers(float x, float s, int count, bool alongX, float pitch)
    {
        for (int k = 0; k < count; k++)
        {
            float skew = (RE4Streets.Hash(k, Mathf.RoundToInt(x + s), 661) - 0.5f) * 9f;
            Vector3 c = P(x + (alongX ? 1f + k * pitch : 0f), s + (alongX ? 0f : 1f + k * pitch), 0.02f);
            var q = Quaternion.Euler(0f, (alongX ? 90f : 0f) + skew, 0f);
            Vector3 f = q * Vector3.forward, r = q * Vector3.right;
            Vector3 a = c - f * 0.98f, b = c + f * 0.98f;
            RE4Kit.Solid(c + Vector3.up * 0.42f, new Vector3(0.4f, 0.84f, 1.96f), q, RE4Buildings.Stone).name = "Barrier";
            if (RE4CityModels.Place("Concrete barrier", c, q * Quaternion.Euler(0f, k % 3 == 1 ? 90f : -90f, 0f), new Vector3(0.97f, 1.02f, 0.95f))) continue;
            RE4Kit.Prism(a, b, r, Vector3.up, RE4Buildings.Stone, 1.5f, true, V2(-0.3f, 0f), V2(0.3f, 0f), V2(0.3f, 0.09f), V2(0.13f, 0.32f), V2(-0.13f, 0.32f), V2(-0.3f, 0.09f));
            RE4Kit.Prism(a, b, r, Vector3.up, RE4Buildings.Stone, 1.5f, true, V2(-0.13f, 0.32f), V2(0.13f, 0.32f), V2(0.085f, 0.84f), V2(-0.085f, 0.84f));
            for (int i = 0; i < 3; i++)
                foreach (float side in new[] { -1f, 1f })
                    RE4Kit.Beam(a + f * (0.35f + 0.62f * i) + r * (side * 0.122f) + Vector3.up * 0.5f, a + f * (0.62f + 0.62f * i) + r * (side * 0.112f) + Vector3.up * 0.7f, 0.01f, 0.13f, i % 2 == 0 ? yellow : dark, 1f, false, false);
        }
    }

    /// <summary>Sandbag wall filling w × d, h tall.</summary>
    static void Sandbags(float x, float s, float w, float d, float h)
    {
        bool alongX = w > d;
        float len = alongX ? w : d, wide = alongX ? d : w;
        int rows = Mathf.RoundToInt(h / 0.17f), seed = Mathf.RoundToInt(x * 3f + s);
        for (int k = 0; k < rows; k++)
        {
            float taper = 0.03f * k, off = k % 2 == 0 ? 0f : 0.26f;
            for (float a = 0.27f + off; a < len - 0.2f; a += 0.53f)
                foreach (float v in new[] { 0.2f + taper, wide - 0.2f - taper })
                {
                    float t = RE4Streets.Hash(seed + k, Mathf.RoundToInt(a * 20f + v * 7f), 671);
                    RE4Kit.Blob(P(x + (alongX ? a : v), s + (alongX ? v : a), 0.1f + k * 0.165f), new Vector3(0.6f, 0.21f, 0.42f + 0.05f * t), sack, 9, true,
                                Quaternion.Euler(0f, (alongX ? 0f : 90f) + (t - 0.5f) * 16f, (t - 0.5f) * 6f), 0.8f);
                }
        }
        Solid(x + 0.04f, s + 0.04f, w - 0.08f, d - 0.08f, h, sack, 0.02f).name = "Sandbags";
    }

    static void BoardFence(float x, float s, float w, float d, float h)
    {
        bool alongX = w > d;
        float len = alongX ? w : d;
        int n = Mathf.RoundToInt(len / 0.19f);
        for (int k = 0; k < n; k++)
        {
            float a = len * (k + 0.5f) / n, t = RE4Streets.Hash(k, Mathf.RoundToInt(x * 3f + s), 681);
            float top = h - (t > 0.85f ? 0.25f : 0.03f * t);
            RE4Kit.Beam(P(x + (alongX ? a : w * 0.5f), s + (alongX ? d * 0.5f : a), 0.02f), P(x + (alongX ? a : w * 0.5f), s + (alongX ? d * 0.5f : a), top), alongX ? len / n - 0.014f : 0.03f, alongX ? 0.03f : len / n - 0.014f, plank, 1.5f);
        }
        foreach (float y in new[] { 0.3f, h - 0.3f })
            if (alongX) RE4Kit.Box(x, s + d * 0.5f + 0.015f, w, 0.05f, 0.09f, frameWood, y); else RE4Kit.Box(x + w * 0.5f + 0.015f, s, 0.05f, d, 0.09f, frameWood, y);
        Solid(x, s, w, d, h, plank).name = "Fence";
    }

    // ------------------------------------------------------------------ Street furniture

    static void Bench(float x, float s, bool alongX)
    {
        const float len = 1.8f;
        var f = new Strip(alongX, x, s);
        const float g = 0.15f;
        f.Solid(0f, 0f, len, 0.44f, 0.44f, plank, g).name = "Bench";
        if (RE4CityModels.Fit("Park bench", f.At(len * 0.5f, 0.21f, g), Quaternion.Euler(0f, alongX ? 0f : 270f, 0f), new Vector3(len, 0.84f, 0.58f))) return;
        foreach (float a in new[] { 0.2f, len - 0.26f })
        {
            f.Box(a, 0f, 0.06f, 0.45f, 0.06f, RE4Buildings.Iron, g + 0.34f);
            f.Box(a, 0.02f, 0.06f, 0.06f, 0.34f, RE4Buildings.Iron, g);
            f.Box(a, 0.38f, 0.06f, 0.06f, 0.82f, RE4Buildings.Iron, g);
        }
        for (int k = 0; k < 4; k++) f.Box(0f, 0.01f + k * 0.105f, len, 0.085f, 0.035f, plank, g + 0.4f, false, 0.008f);
        for (int k = 0; k < 3; k++) f.Box(0f, 0.34f, len, 0.03f, 0.09f, plank, g + 0.52f + k * 0.11f, false, 0.008f);
    }

    /// <summary>Raised stone bed with a bare tree in it.</summary>
    static void Planter(float x, float s, float w, float d, int seed)
    {
        const float h = 0.6f, g = 0.15f;
        Solid(x, s, w, d, h, RE4Buildings.Stone, g).name = "Planter";
        RE4Kit.Box(x + 0.06f, s + 0.06f, w - 0.12f, d - 0.12f, h - 0.1f, RE4Buildings.Stone, g);
        foreach (float a in new[] { 0f, 1f })
        {
            RE4Kit.Box(x, s + a * (d - 0.24f), w, 0.24f, 0.12f, RE4Buildings.Stone, g + h - 0.12f, 1.5f, false, true, RE4Kit.Side.None, 0.025f);
            RE4Kit.Box(x + a * (w - 0.24f), s + 0.24f, 0.24f, d - 0.48f, 0.12f, RE4Buildings.Stone, g + h - 0.12f, 1.5f, false, true, RE4Kit.Side.None, 0.025f);
        }
        RE4Kit.Box(x + 0.2f, s + 0.2f, w - 0.4f, d - 0.4f, 0.03f, soil, g + h - 0.07f, 1f, false, false);
        Trunk(P(x + w * 0.5f, s + d * 0.5f, g + h - 0.08f), 4.4f, seed);
        for (int k = 0; k < 9; k++)
        {
            float a = RE4Streets.Hash(seed, k, 691), b = RE4Streets.Hash(seed, k, 692);
            if (RE4CityModels.Place(k % 4 == 0 ? "Leafy bush (mound) dry" : k % 2 == 0 ? "Grass clump 1" : "Grass clump 2", x + 0.35f + a * (w - 0.7f), s + 0.35f + b * (d - 0.7f), g + h - 0.05f, 360f * b, k % 4 == 0 ? 0.75f : 0.5f + 0.3f * a)) continue;
            RE4Kit.Blob(P(x + 0.3f + a * (w - 0.6f), s + 0.3f + b * (d - 0.6f), g + h + 0.02f), new Vector3(0.3f, 0.24f, 0.3f) * (0.6f + 0.6f * b), RE4Buildings.Leaves, 7, false);
        }
    }

    /// <summary>Street tree in an iron grille.</summary>
    static void Tree(float x, float s, int seed)
    {
        foreach (float a in new[] { -0.55f, 0.5f })
        {
            RE4Kit.Box(x - 0.55f, s + a, 1.1f, 0.05f, 0.02f, RE4Buildings.Iron, 0.15f, 1f, false, false);
            RE4Kit.Box(x + a, s - 0.5f, 0.05f, 1f, 0.02f, RE4Buildings.Iron, 0.15f, 1f, false, false);
        }
        RE4Kit.Box(x - 0.5f, s - 0.5f, 1f, 1f, 0.008f, soil, 0.15f, 1f, false, false);
        Trunk(P(x, s, 0.15f), 5.6f, seed);
    }

    static void Trunk(Vector3 foot, float h, int seed)
    {
        RE4Kit.Solid(foot + Vector3.up * h * 0.21f, new Vector3(0.24f, h * 0.42f, 0.24f), Quaternion.identity, barkMat).name = "Tree";
        // Bare ones along the streets, a few with leaves left where there's grass
        string kind = h < 5f ? RE4CityModels.Pick(seed, "Small dead tree", "Gnarled dead tree 1")
                    : h < 6.2f ? RE4CityModels.Pick(seed, "Gnarled dead tree 1", "Birch 2", "Small dead tree", "Gnarled dead tree 2")
                    : RE4CityModels.Pick(seed, "Gnarled dead tree 3", "Birch 1", "Gnarled oak 1", "Birch 2", "Gnarled dead tree 2");
        float tall = RE4CityModels.Size(kind).y;
        if (tall > 0f && RE4CityModels.Place(kind, foot - Vector3.up * 0.04f, RE4Streets.Hash(seed, 3, 695) * 360f, h * (kind.StartsWith("Birch") ? 1.45f : 1.2f) / tall)) return;
        var rng = new System.Random(7000 + seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        void Limb(Vector3 a, Vector3 dir, float len, float r, int depth)
        {
            Vector3 mid = a + dir * len * 0.5f + new Vector3(R(-1f, 1f), R(0f, 0.6f), R(-1f, 1f)) * (len * 0.06f), end = a + dir * len + Vector3.up * (len * 0.05f);
            int sides = depth == 0 ? 8 : depth == 1 ? 6 : 4;
            RE4Kit.Tube(a, mid, r, barkMat, sides, false, depth < 3, r * 0.82f);
            RE4Kit.Tube(mid, end, r * 0.82f, barkMat, sides, false, depth < 3, r * 0.6f);
            if (depth == 4) return;
            int n = depth == 0 ? 4 : depth < 3 ? 3 : 2;
            float turn = R(0f, 360f);
            for (int k = 0; k < n; k++)
            {
                Vector3 side = Quaternion.AngleAxis(turn + k * 360f / n + R(-25f, 25f), dir) * Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                float open = R(0.35f, 0.75f);
                Limb(k == 0 || depth > 0 ? end - dir * (len * 0.02f) : Vector3.Lerp(mid, end, R(0.2f, 0.9f)), (dir * (1f - open * 0.5f) + side * open + Vector3.up * 0.12f).normalized, len * R(0.52f, 0.72f), r * R(0.5f, 0.62f), depth + 1);
            }
        }
        RE4Kit.Lathe(foot, Vector3.up, barkMat, 8, true, true, 1f, V2(0.24f, 0f), V2(0.17f, 0.12f), V2(0.14f, 0.3f));
        Limb(foot, (Vector3.up + new Vector3(R(-0.05f, 0.05f), 0f, R(-0.05f, 0.05f))).normalized, h * 0.42f, 0.14f, 0);
    }

    /// <summary>Newspaper kiosk, 2.4 m square; its roof is 2.55 m up.</summary>
    static void Kiosk(float x, float s)
    {
        const float w = 2.4f, h = 2.4f, g = 0.15f;
        Solid(x, s, w, w, h, kioskPaint, g).name = "Kiosk";
        RE4Kit.Box(x + 0.06f, s + 0.06f, w - 0.12f, w - 0.12f, h - 0.1f, kioskPaint, g);
        RE4Kit.Box(x - 0.25f, s - 0.25f, w + 0.5f, w + 0.5f, 0.1f, kioskPaint, g + h - 0.12f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
        RE4Kit.Box(x, s, w, w, 0.06f, galv, g + h - 0.04f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            var f = new RE4Buildings.Facing(alongX, side == 0 ? s + 0.06f : side == 1 ? s + w - 0.06f : side == 2 ? x + 0.06f : x + w - 0.06f, side % 2 == 0);
            float a = (alongX ? x : s) + 0.06f, l = w - 0.12f;
            foreach (float c in new[] { a, a + l - 0.1f }) f.Box(c, c + 0.1f, 0f, 0.05f, g, g + h - 0.12f, kioskPaint, 1.5f, 0.01f);
            f.Box(a, a + l, 0f, 0.07f, g, g + 0.22f, dark);
            if (side == 3)                                         // counter toward the fountain, shutter half down
            {
                f.Box(a + 0.2f, a + l - 0.2f, 0f, 0.012f, g + 0.95f, g + 1.95f, dark, 1.5f, 0f, false);
                f.Box(a + 0.15f, a + l - 0.15f, 0f, 0.32f, g + 0.88f, g + 0.95f, frameWood, 1.5f, 0.01f);
                for (int k = 0; k < 5; k++) f.Box(a + 0.2f, a + l - 0.2f, 0.012f, 0.04f, g + 1.9f - k * 0.09f, g + 1.97f - k * 0.09f, galv, 1.5f, 0f, false);
                for (int k = 0; k < 4; k++) f.Box(a + 0.3f + k * 0.42f, a + 0.6f + k * 0.42f, 0.02f, 0.26f, g + 0.95f, g + 1.02f + 0.03f * (k % 3), paper, 1f, 0f, false);
            }
            else
            {
                f.Panel(a + 0.25f, a + l - 0.25f, 0.012f, g + 0.95f, g + 1.95f, side == 0 ? poster : poster2);
                foreach (float yy in new[] { g + 0.9f, g + 1.95f }) f.Box(a + 0.2f, a + l - 0.2f, 0f, 0.04f, yy, yy + 0.05f, galv, 1.5f, 0f, false);
            }
        }
        RE4Kit.Lathe(P(x + w * 0.5f, s + w * 0.5f, g + h + 0.02f), Vector3.up, galv, 8, false, true, 1f, V2(0.3f, 0f), V2(0.3f, 0.08f), V2(0.1f, 0.16f), V2(0.03f, 0.5f), V2(0f, 0.5f));
    }

    /// <summary>Bus shelter, 4 × 1.4 m: a flat roof 2.45 m up on posts, glass behind.</summary>
    static void BusShelter(float x, float s, bool alongX)
    {
        const float len = 4f, wide = 1.4f, h = 2.3f, g = 0.15f;
        var f = new Strip(alongX, x, s);
        // The glass goes on the building side: south side of a north pavement, west side of an east one
        float back = alongX ? wide - 0.1f : 0.04f;
        f.Box(-0.1f, -0.1f, len + 0.2f, wide + 0.2f, 0.12f, galv, g + h - 0.12f, false, 0.03f);
        f.Solid(-0.1f, -0.1f, len + 0.2f, wide + 0.2f, 0.12f, galv, g + h - 0.12f).name = "Shelter";
        foreach (float a in new[] { 0.05f, len * 0.5f - 0.03f, len - 0.11f })
        {
            f.Box(a, back, 0.06f, 0.06f, h - 0.12f, steel, g);
            if (a != len * 0.5f - 0.03f) f.Box(a, wide - 0.1f - back + 0.04f, 0.06f, 0.06f, h - 0.12f, steel, g);
        }
        foreach (float a in new[] { 0.11f, len * 0.5f + 0.03f })
        {
            f.Box(a, back + 0.022f, len * 0.5f - 0.14f, 0.016f, 1.6f, autoGlass, g + 0.3f);
            foreach (float y in new[] { 0.26f, 1.9f }) f.Box(a, back + 0.01f, len * 0.5f - 0.14f, 0.04f, 0.04f, steel, g + y);
        }
        f.Solid(0f, back, len, 0.07f, h - 0.12f, steel, g).name = "Shelter";
        float seat = alongX ? back - 0.45f : back + 0.12f;
        f.Box(0.4f, seat, len - 0.8f, 0.36f, 0.05f, plank, g + 0.43f, false, 0.01f);
        foreach (float a in new[] { 0.6f, len - 0.66f }) f.Box(a, seat + 0.1f, 0.06f, 0.16f, 0.43f, steel, g);
        f.Solid(0.4f, seat, len - 0.8f, 0.36f, 0.48f, plank, g).name = "Bench";
    }

    static void PhoneBox(float x, float s)
    {
        const float w = 0.86f, h = 2.35f, g = 0.15f;
        Solid(x, s, w, w, h, phoneRed, g).name = "PhoneBox";
        if (RE4CityModels.Place("Phone booth", P(x + w * 0.5f, s + w * 0.5f - 0.25f, g), Quaternion.identity, new Vector3(0.89f, 0.97f, 0.89f))) return;    // (its door hangs open)
        RE4Kit.Box(x + 0.06f, s + 0.06f, w - 0.12f, w - 0.12f, h - 0.3f, autoGlass, g + 0.1f);
        RE4Kit.Box(x, s, w, w, 0.16f, phoneRed, g, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        RE4Kit.Box(x, s, w, w, 0.26f, phoneRed, g + h - 0.34f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
        RE4Kit.Box(x + 0.05f, s + 0.05f, w - 0.1f, w - 0.1f, 0.08f, phoneRed, g + h - 0.08f, 1.5f, false, true, RE4Kit.Side.None, 0.035f);
        foreach (float a in new[] { 0f, w - 0.09f }) foreach (float b in new[] { 0f, w - 0.09f }) RE4Kit.Box(x + a, s + b, 0.09f, 0.09f, h - 0.3f, phoneRed, g);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            var f = new RE4Buildings.Facing(alongX, side == 0 ? s + 0.06f : side == 1 ? s + w - 0.06f : side == 2 ? x + 0.06f : x + w - 0.06f, side % 2 == 0);
            float a = alongX ? x : s;
            for (int k = 1; k < 7; k++) f.Box(a + 0.09f, a + w - 0.09f, 0f, 0.03f, g + 0.16f + k * 0.26f, g + 0.19f + k * 0.26f, phoneRed, 1f, 0f, false);
            foreach (float c in new[] { 0.27f, 0.56f }) f.Box(a + c, a + c + 0.03f, 0f, 0.028f, g + 0.16f, g + h - 0.34f, phoneRed, 1f, 0f, false);
        }
    }

    static void CafeTable(float x, float s)
    {
        const float g = 0.15f;
        Vector3 c = P(x, s, g);
        RE4Kit.Lathe(c, Vector3.up, RE4Buildings.Iron, 14, false, true, 1f, V2(0.24f, 0f), V2(0.22f, 0.03f), V2(0.03f, 0.05f), V2(0.03f, 0.7f), V2(0.36f, 0.71f), V2(0.37f, 0.735f), V2(0f, 0.735f));
        RE4Kit.Solid(c + Vector3.up * 0.37f, new Vector3(0.6f, 0.74f, 0.6f), Quaternion.identity, RE4Buildings.Iron).name = "Table";
        for (int k = 0; k < 2; k++)
        {
            bool down = (k + Mathf.RoundToInt(x)) % 2 == 0;
            var q = Quaternion.Euler(down ? 90f : 0f, 70f + k * 170f, 0f);
            Vector3 o = c + Quaternion.Euler(0f, 70f + k * 170f, 0f) * Vector3.forward * (down ? 0.95f : 0.7f) + (down ? Vector3.up * 0.22f : Vector3.zero);
            foreach (float a in new[] { -0.19f, 0.19f })
            {
                RE4Kit.Tube(o + q * new Vector3(a, 0f, -0.18f), o + q * new Vector3(a, 0.45f, -0.18f), 0.012f, RE4Buildings.Iron, 5);
                RE4Kit.Tube(o + q * new Vector3(a, 0f, 0.2f), o + q * new Vector3(a, 0.88f, 0.22f), 0.012f, RE4Buildings.Iron, 5);
            }
            for (int i = 0; i < 4; i++) RE4Kit.Box(o + q * new Vector3(0f, 0.455f, -0.15f + i * 0.1f), new Vector3(0.42f, 0.02f, 0.08f), q, plank, 1f);
            for (int i = 0; i < 2; i++) RE4Kit.Box(o + q * new Vector3(0f, 0.68f + i * 0.13f, 0.215f), new Vector3(0.42f, 0.08f, 0.02f), q, plank, 1f);
        }
    }

    // ------------------------------------------------------------------ Yard and alley stuff

    /// <summary>Stack of 1.2 m pallets.</summary>
    static void PalletStack(float x, float s, int count)
    {
        float g = x > 7f && x < 118f && s > 7f && s < 83f ? 0.15f : 0.02f;
        Solid(x, s, 1.2f, 1.2f, count * 0.145f, plank, g).name = "Pallets";
        if (RE4CityModels.Has("Pallet"))
        {
            for (int k = 0; k < count; k++)
                RE4CityModels.Fit("Pallet", P(x + 0.6f, s + 0.6f, g + k * 0.145f), Quaternion.Euler(0f, (k * k % 4) * 90f + (RE4Streets.Hash(k, Mathf.RoundToInt(x * 5f + s), 701) - 0.5f) * 8f, 0f), new Vector3(1.2f, 0.145f, 1.2f));
            return;
        }
        for (int k = 0; k < count; k++)
        {
            float y = g + k * 0.145f, o = (RE4Streets.Hash(k, Mathf.RoundToInt(x * 5f + s), 701) - 0.5f) * 0.07f;
            for (int i = 0; i < 7; i++) RE4Kit.Box(x + o + i * 0.181f, s - o, 0.115f, 1.2f, 0.022f, plank, y + 0.123f, 1.5f, false, false);
            for (int i = 0; i < 3; i++)
            {
                RE4Kit.Box(x + o, s - o + i * 0.55f, 1.2f, 0.1f, 0.022f, plank, y, 1.5f, false, false);
                for (int j = 0; j < 3; j++) RE4Kit.Box(x + o + j * 0.55f, s - o + i * 0.55f, 0.1f, 0.1f, 0.1f, frameWood, y + 0.022f, 1.5f, false, false);
            }
        }
        RE4Kit.Box(x + 0.12f, s + 0.12f, 0.96f, 0.96f, count * 0.145f - 0.03f, dark, g, 1f);    // the shadow inside
    }

    static void Barrel(float x, float s, float g)
    {
        var m = Mathf.RoundToInt(x * 7f + s * 3f) % 3 == 0 ? rust : barrelBlue;
        RE4Kit.Lathe(P(x, s, g), Vector3.up, m, 14, false, true, 1f, V2(0f, 0f), V2(0.29f, 0f), V2(0.29f, 0.28f), V2(0.305f, 0.295f), V2(0.29f, 0.31f), V2(0.29f, 0.57f), V2(0.305f, 0.585f), V2(0.29f, 0.6f), V2(0.29f, 0.88f), V2(0.27f, 0.88f), V2(0.265f, 0.86f), V2(0f, 0.86f));
        RE4Kit.Solid(P(x, s, g + 0.44f), new Vector3(0.52f, 0.88f, 0.52f), Quaternion.identity, m).name = "Barrel";
    }

    /// <summary>Cables strung over the streets, sagging, some with dead lanterns on them.</summary>
    static void Wires()
    {
        // Mill Lane, Canal Road, the north and east streets
        Line(P(-10f, 18f, 9.4f), P(10f, 21f, 10.2f), 0.9f, false);
        Line(P(-10f, 40f, 8.6f), P(10f, 23f, 9.2f), 1.1f, false);
        Line(P(30f, 100f, 8.4f), P(33f, 80f, 3.9f), 0.7f, false);
        Line(P(58f, 100f, 9.4f), P(70f, 80f, 5.8f), 0.8f, false);
        Line(P(86f, 100f, 7.2f), P(76f, 80f, 5.7f), 0.7f, false);
        Line(P(60f, -10f, 6.6f), P(58f, 10f, 9.4f), 0.9f, false);
        Line(P(94f, -10f, 11f), P(88f, 10f, 10.4f), 1.1f, false);
        Line(P(135f, 14f, 9f), P(115f, 17f, 8.6f), 0.9f, false);
        Line(P(135f, 64f, 9f), P(115f, 47f, 9.2f), 1.1f, false);
        // Lanterns over the market street and the alleys behind the hall
        Line(P(12f, 67.5f, 4.6f), P(37.5f, 60f, 6.4f), 0.8f, true);
        Line(P(37.5f, 42f, 6.6f), P(23f, 25f, 7.6f), 0.9f, true);
        Line(P(44f, 37.5f, 7f), P(42f, 28.75f, 8.2f), 0.5f, true);
        Line(P(72f, 37.5f, 7f), P(70f, 28.75f, 8.2f), 0.5f, true);
    }

    /// <summary>A cable from a to b, hanging <paramref name="sag"/> below the straight line in the middle, with or without paper lanterns.</summary>
    static void Line(Vector3 a, Vector3 b, float sag, bool lanterns)
    {
        const int n = 12;
        Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
        for (int k = 0; k < n; k++) RE4Kit.Tube(At(k / (float)n), At((k + 1) / (float)n), 0.012f, dark, 4, false, false);
        if (!lanterns) return;
        for (int k = 1; k < 8; k++)
        {
            Vector3 p = At(k / 8f);
            RE4Kit.Tube(p, p + Vector3.down * 0.16f, 0.006f, dark, 4, false, false);
            RE4Kit.Blob(p + Vector3.down * 0.3f, new Vector3(0.26f, 0.3f, 0.26f), k % 3 == 0 ? cloth1 : cloth3, 8);
        }
    }

    /// <summary>Paper, card and leaves blown about the streets.</summary>
    static void Litter()
    {
        var rng = new System.Random(808);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        void Scatter(int n, float x0, float x1, float s0, float s1, float y)
        {
            for (int k = 0; k < n; k++)
            {
                var c = P(R(x0, x1), R(s0, s1), y + 0.012f + 0.004f * (k % 5));
                var q = Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f));
                RE4Kit.Panel(c, q * Vector3.up, R(0.15f, 0.34f), R(0.12f, 0.26f), k % 3 == 0 ? cardboard : paper, false, null, q * Vector3.forward);
            }
        }
        Scatter(40, 8f, 116f, -7f, 6f, 0.02f);
        Scatter(40, 8f, 116f, 84f, 97f, 0.02f);
        Scatter(30, -7f, 6f, 8f, 82f, 0.02f);
        Scatter(30, 119f, 132f, 8f, 82f, 0.02f);
        Scatter(30, 10f, 36f, 32f, 66f, 0.16f);
        Scatter(24, 38f, 98f, 29f, 37f, 0.16f);
    }
}
