using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Facade detail for the city block's buildings: procedural brick and plaster textures, framed windows
/// (sills, lintels, curtains/blinds, the odd AC unit or flower box), floor bands, plinths, cornices, doors,
/// drainpipes, roofing, shop signs and striped awnings.
/// Mostly decor without colliders. Ledges you could grip (sills, lintels, AC units, flower boxes, floor bands,
/// cornices) are solid from 1.8 m up, so they work as free-climb handholds (see RE4Parkour) without
/// changing ground-level paths.
/// Coordinates are the city block's plan coordinates (x east, s south of the NW corner).
/// <para>
/// Facade pieces are placed relative to a face: <c>alongX</c> faces run east–west (a north or south face at
/// s = <c>face</c>, measured along x); otherwise they run north–south (a west or east face at x = <c>face</c>,
/// measured along s). <c>outNeg</c> means the face looks toward −s (north) or −x (west).
/// </para>
/// </summary>
public static class RE4Buildings
{
    public static Texture Brick, Plaster;
    static Material stone, plinth, roof, pipe, door, acUnit, planter, leaves, stripes;
    static Material[] glass, litGlass, signs;
    static readonly List<GameObject> decor = new List<GameObject>();
    static System.Random rng = new System.Random(42);

    public const float BrickTile = 2f, PlasterTile = 3f;

    // ------------------------------------------------------------------ Materials

    public static void CreateMaterials()
    {
        Brick = MakeBrick();
        Plaster = MakePlaster();
        stone = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.98f, 0.95f, 0.88f), 0.1f);
        plinth = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.62f, 0.6f, 0.57f), 0.1f);
        roof = RE4Streets.Textured(RE4Streets.Asphalt.mainTexture, new Color(1.25f, 1.22f, 1.18f), 0.05f);
        pipe = Prims.Lit(new Color(0.2f, 0.22f, 0.22f));
        RE4Streets.SetGloss(pipe, 0.4f);
        door = RE4Streets.Textured(MakeDoor(), Color.white, 0.85f);
        acUnit = Prims.Lit(new Color(0.62f, 0.62f, 0.58f));
        planter = Prims.Lit(new Color(0.45f, 0.26f, 0.16f));
        leaves = Prims.Lit(new Color(0.22f, 0.4f, 0.16f));
        stripes = RE4Streets.Textured(MakeStripes(), Color.white, 0.1f);

        glass = new Material[3];
        litGlass = new Material[3];
        for (int i = 0; i < glass.Length; i++)
        {
            glass[i] = RE4Streets.Textured(MakeWindow(i, out var glow), Color.white, 0.9f);
            // The same windows with someone (or something) at home
            litGlass[i] = new Material(glass[i]);
            litGlass[i].EnableKeyword("_EMISSION");
            litGlass[i].SetTexture("_EmissionMap", glow);
            RE4Surfaces.Timed(litGlass[i], "_EmissionColor", new Color(1f, 0.72f, 0.38f) * (i == 2 ? 0.8f : 1.15f), new Color(0.12f, 0.09f, 0.05f));
        }

        Color[] signCols =
        {
            new Color(0.12f, 0.25f, 0.18f), new Color(0.45f, 0.08f, 0.08f),
            new Color(0.1f, 0.14f, 0.3f), new Color(0.12f, 0.12f, 0.12f),
        };
        signs = new Material[signCols.Length];
        for (int i = 0; i < signs.Length; i++)
        {
            signs[i] = RE4Streets.Textured(MakeSign(signCols[i], RE4Plaques.NameOf("E" + (i + 1)), i, out var letters), Color.white, 0.4f);
            signs[i].EnableKeyword("_EMISSION");
            signs[i].SetTexture("_EmissionMap", letters);
            RE4Surfaces.Timed(signs[i], "_EmissionColor", i == 3 ? new Color(0.3f, 1.2f, 0.65f) : new Color(1f, 0.75f, 0.42f) * 0.55f, Color.black);
        }
    }

    /// <summary>Register a decor object for static batching in <see cref="Finish"/>.</summary>
    internal static void AddDecor(GameObject go) => decor.Add(go);

    /// <summary>One of the window textures (0 plain, 1 curtains, 2 blinds).</summary>
    internal static Texture WindowTexture(int i) => glass[i % glass.Length].mainTexture;

    /// <summary>A wall material: the given texture tinted with the building's palette colour.</summary>
    public static Material Wall(Texture tex, Color c) => RE4Streets.Textured(tex, c, 0.08f);

    /// <summary>Static-batch all facade decor (thousands of small, never-moving boxes) once the block is built.</summary>
    public static void Finish()
    {
        // Pieces too small, or lying too flat on a wall, for anyone to miss their shadow: every caster is drawn again
        // for each light and cascade, so thousands of sills and trims would cost more than the rest of the frame.
        foreach (var go in decor)
        {
            var r = go ? go.GetComponent<Renderer>() : null;
            if (!r) continue;
            Vector3 s = r.bounds.size;
            float min = Mathf.Min(s.x, Mathf.Min(s.y, s.z)), max = Mathf.Max(s.x, Mathf.Max(s.y, s.z)), mid = s.x + s.y + s.z - min - max;
            if (max < 0.5f || mid < 0.045f || go.name == "Facade" && min < 0.13f)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (decor.Count > 0) StaticBatchingUtility.Combine(decor.ToArray(), new GameObject("FacadeBatchRoot"));
        decor.Clear();
    }

    // ------------------------------------------------------------------ Placement helpers

    const float HoldMinY = 1.8f;

    /// <summary>Decor box on a face: along [a, a + aw], from o0 to o1 metres out from the face, height [y, y + h].</summary>
    static GameObject F(bool alongX, float face, bool outNeg, float a, float aw, float o0, float o1,
                        float y, float h, Material m, float tile = 0f, bool hold = false)
    {
        // Handholds get a collider, but only above head height so zombie pathing at street level is unchanged.
        bool collide = hold && y >= HoldMinY;
        GameObject go;
        if (alongX) go = RE4Streets.Box(a, outNeg ? face - o1 : face + o0, aw, o1 - o0, h, m, y, collide, tile);
        else go = RE4Streets.Box(outNeg ? face - o1 : face + o0, a, o1 - o0, aw, h, m, y, collide, tile);
        go.name = "Facade";
        decor.Add(go);
        return go;
    }


    // ------------------------------------------------------------------ Facade pieces

    /// <summary>Window opening: glass with frame, stone sill and lintel; now and then an AC unit or a flower box.</summary>
    public static void Window(bool alongX, float face, bool outNeg, float a, float y, float aw = 1.4f, float h = 1.6f)
    {
        double r = rng.NextDouble();
        // One window in nine is lit (picked by position, so the ledges below stay exactly as they were)
        bool lit = Hash(Mathf.RoundToInt(a * 10f + face * 7f), Mathf.RoundToInt(y * 10f) + (outNeg ? 500 : 0) + (alongX ? 1000 : 0), 141) > 0.89f;
        RE4Streets.Upright(F(alongX, face, outNeg, a, aw, 0f, 0.05f, y, h, (lit ? litGlass : glass)[r < 0.55 ? 0 : r < 0.8 ? 1 : 2]));
        F(alongX, face, outNeg, a - 0.12f, aw + 0.24f, 0f, 0.16f, y - 0.1f, 0.1f, stone, 0f, true);   // sill
        F(alongX, face, outNeg, a - 0.1f, aw + 0.2f, 0f, 0.08f, y + h, 0.12f, stone, 0f, true);       // lintel

        double extra = rng.NextDouble();
        if (extra < 0.1)                                                                     // AC unit
            F(alongX, face, outNeg, a + aw - 0.72f, 0.62f, 0.05f, 0.5f, y + 0.05f, 0.42f, acUnit, 0f, true);
        else if (extra < 0.18 && y > 2f)                                                     // flower box
        {
            F(alongX, face, outNeg, a + 0.05f, aw - 0.1f, 0.16f, 0.36f, y - 0.05f, 0.2f, planter, 0f, true);
            F(alongX, face, outNeg, a + 0.08f, aw - 0.16f, 0.18f, 0.34f, y + 0.15f, 0.14f, leaves);
        }
    }

    /// <summary>Row of windows across a face, one row per floor (floor f sits at 3f m), skipping [skip0, skip1].</summary>
    public static void WindowRows(bool alongX, float face, bool outNeg, float start, float len, int floors,
                                  int firstFloor = 0, float skip0 = 0f, float skip1 = 0f)
    {
        for (int f = firstFloor; f < floors; f++)
            for (float a = start + 2f; a + 1.4f < start + len - 1f; a += 3.5f)
            {
                if (f == 0 && a + 1.4f > skip0 && a < skip1) continue;
                Window(alongX, face, outNeg, a, 1f + f * 3f);
            }
    }

    public enum Cornice { None, Thin, Full }

    /// <summary>
    /// Plinth at the foot, a stone band between floors and a cornice at the roofline, on all four faces.
    /// N/S pieces run past the corners by their own depth so they meet the E/W ones without overlapping.
    /// </summary>
    public static void Trim(float x, float s, float w, float d, float h, bool hasPlinth, bool bands, Cornice cornice)
    {
        for (int i = 0; i < 4; i++)
        {
            bool alongX = i < 2, outNeg = i % 2 == 0;
            float face = alongX ? (outNeg ? s : s + d) : (outNeg ? x : x + w);
            float a = alongX ? x : s, len = alongX ? w : d;

            if (hasPlinth) Band(alongX, face, outNeg, a, len, 0.05f, 0f, 0.7f, plinth);
            if (bands)
                for (int f = 1; 3f * f + 1f < h - 0.6f; f++)
                    Band(alongX, face, outNeg, a, len, 0.06f, 3f * f + 0.25f, 0.15f, stone);
            if (cornice == Cornice.Full)
            {
                Band(alongX, face, outNeg, a, len, 0.25f, h - 0.5f, 0.3f, stone);
                Band(alongX, face, outNeg, a, len, 0.12f, h - 0.2f, 0.2f, stone);
            }
            else if (cornice == Cornice.Thin) Band(alongX, face, outNeg, a, len, 0.1f, h - 0.25f, 0.25f, stone);
        }
    }

    /// <summary>Horizontal band o deep across a whole face (N/S faces overhang the corners by o).</summary>
    static void Band(bool alongX, float face, bool outNeg, float a, float len, float o, float y, float h, Material m) =>
        F(alongX, face, outNeg, alongX ? a - o : a, alongX ? len + 2f * o : len, 0f, o, y, h, m, 1f, true);

    /// <summary>Tar-and-gravel roofing on a flat roof at height h.</summary>
    public static void Roof(float x, float s, float w, float d, float h)
    {
        var go = RE4Streets.Box(x, s, w, d, 0.006f, roof, h, false, 4f);
        go.name = "Facade";
        decor.Add(go);
    }

    /// <summary>Panelled door with a stone surround and step, its left edge at a.</summary>
    public static void Door(bool alongX, float face, bool outNeg, float a, float y0 = 0.15f)
    {
        F(alongX, face, outNeg, a - 0.15f, 1.5f, 0f, 0.08f, y0, 2.45f, stone);
        RE4Streets.Upright(F(alongX, face, outNeg, a, 1.2f, 0f, 0.1f, y0, 2.3f, door));
        F(alongX, face, outNeg, a - 0.2f, 1.6f, 0f, 0.4f, y0, 0.12f, stone);
    }

    /// <summary>Drainpipe from the roof's hopper head down to the pavement.</summary>
    public static void Drainpipe(bool alongX, float face, bool outNeg, float a, float h)
    {
        F(alongX, face, outNeg, a, 0.12f, 0.02f, 0.14f, 0.15f, h - 0.6f, pipe);
        F(alongX, face, outNeg, a - 0.06f, 0.24f, 0f, 0.22f, h - 0.75f, 0.28f, pipe);
    }

    /// <summary>Painted shop sign on a face.</summary>
    public static void Sign(bool alongX, float face, bool outNeg, float a, float len, float y, int variant)
    {
        RE4Streets.Upright(F(alongX, face, outNeg, a, len, 0f, 0.3f, y, 0.5f, signs[variant % signs.Length]));
    }

    /// <summary>Striped shop awning (north face at s = face), with a hanging valance.</summary>
    public static void Awning(float x, float face, float w, float depth, float y)
    {
        F(true, face, true, x, w, 0f, depth, y, 0.12f, stripes, 1.6f);
        F(true, face - depth, true, x, w, 0f, 0.04f, y - 0.28f, 0.3f, stripes, 1.6f);
    }

    /// <summary>Striped stall cloth stretched over (x, s, w, d) at height y, with a scalloped edge.</summary>
    public static void Cloth(float x, float s, float w, float d, float y)
    {
        void Piece(float px, float ps, float pw, float pd, float ph, float py)
        {
            var go = RE4Streets.Box(px, ps, pw, pd, ph, stripes, py, false, 1.6f);
            go.name = "Facade";
            decor.Add(go);
        }
        Piece(x, s, w, d, 0.03f, y);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            float len = alongX ? w : d;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.4f));
            for (int k = 0; k < n; k++)
            {
                float a = k * len / n, drop = k % 2 == 0 ? 0.26f : 0.19f;
                if (alongX) Piece(x + a, side == 0 ? s : s + d - 0.02f, len / n, 0.02f, drop, y - drop);
                else Piece(side == 2 ? x : x + w - 0.02f, s + a, 0.02f, len / n, drop, y - drop);
            }
        }
    }

    /// <summary>Corrugated roller door on a face.</summary>
    public static void RollerDoor(bool alongX, float face, bool outNeg, float a, float len, float y, float h)
    {
        F(alongX, face, outNeg, a - 0.2f, len + 0.4f, 0f, 0.06f, y, h + 0.25f, pipe);
        for (float yy = y + 0.1f; yy < y + h; yy += 0.22f)
            F(alongX, face, outNeg, a, len, 0f, 0.09f, yy, 0.16f, acUnit);
    }

    // ------------------------------------------------------------------ Procedural textures

    const int Size = 512;
    static float Hash(int x, int y, int seed) => RE4Streets.Hash(x, y, seed);
    static float Fbm(float u, float v, int freq, int oct, int seed) => RE4Streets.Fbm(u, v, freq, oct, seed);

    /// <summary>Tileable value noise with separate cell counts across (fx) and down (fy): stretched streaks.</summary>
    static float NoiseXY(float u, float v, int fx, int fy, int seed)
    {
        float x = u * fx, y = v * fy;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float tx = x - x0, ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        int xa = x0 % fx, xb = (x0 + 1) % fx, ya = y0 % fy, yb = (y0 + 1) % fy;
        float a = Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), tx);
        float b = Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), tx);
        return Mathf.Lerp(a, b, ty);
    }

    /// <summary>Running-bond brick, 8 × 32 per repeat (0.25 × 0.0625 m at 2 m), near white so the tint sets the colour.</summary>
    static Texture2D MakeBrick()
    {
        const int cols = 8, rows = 32, bw = Size / cols, bh = Size / rows;
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int row = y / bh;
                int sx = x + (row % 2) * bw / 2;
                int col = (sx / bw) % cols;
                int lx = sx % bw, ly = y % bh;
                float u = x / (float)Size, v = y / (float)Size;
                Color c;
                if (lx < 3 || ly < 3)
                {
                    float m = 0.78f + 0.08f * Hash(x, y, 81);                            // mortar
                    c = new Color(m * 1.04f, m * 1.02f, m * 0.97f);
                    hgt[y * Size + x] = 0.12f * Hash(x, y, 81);
                }
                else
                {
                    float tone = 0.8f + 0.25f * Hash(col, row, 82);
                    if (Hash(col, row, 83) > 0.92f) tone *= 0.75f;                       // over-fired bricks
                    tone += 0.08f * (Fbm(u, v, 16, 3, 84) - 0.5f) + 0.06f * (Hash(x, y, 85) - 0.5f);
                    int e = Mathf.Min(Mathf.Min(lx - 3, bw - 1 - lx), Mathf.Min(ly - 3, bh - 1 - ly));
                    if (e < 2) tone *= 0.9f;
                    hgt[y * Size + x] = 0.62f + 0.3f * Hash(col, row, 88) * lx / bw + 0.16f * Fbm(u, v, 48, 2, 89) - (e < 1 ? 0.25f : 0f)
                                        - (Hash(x / 3, y / 2, 90) > 0.985f ? 0.4f : 0f);              // chips
                    float hue = Hash(col, row, 86) * 0.1f;
                    c = new Color(tone * 1.12f, tone * (0.86f - hue), tone * (0.74f - hue));
                }
                // Soot and weathering across the wall, and rain runs down it
                c *= 0.80f + 0.30f * Fbm(u, v, 4, 4, 87);
                c *= 1f - 0.16f * Mathf.Max(0f, NoiseXY(u, v, 24, 2, 97) - 0.55f) * 2.2f;
                c.a = 1f;
                px[y * Size + x] = c;
            }
        var t = RE4Streets.Finish(px, Size, Size);
        RE4Surfaces.AddRelief(t, hgt, Size, Size, 2.6f);
        return t;
    }

    /// <summary>Weathered render with grain, patchy repairs and vertical rain streaks.</summary>
    static Texture2D MakePlaster()
    {
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float cloud = Fbm(u, v, 4, 6, 91);
                float c = 0.92f + 0.24f * (cloud - 0.5f) + 0.05f * (Hash(x, y, 92) - 0.5f);
                // Streaks: noise stretched vertically (sampled on a coarse v grid, fine u grid)
                float streak = NoiseXY(u, v, 64, 3, 93);
                float streak2 = NoiseXY(u, v, 6, 2, 94);
                c -= 0.22f * Mathf.Max(0f, streak - 0.55f) * 2.5f * streak2;
                float pt = Mathf.Clamp01((Fbm(u, v, 3, 3, 95) - 0.6f) / 0.12f);
                pt = pt * pt * (3f - 2f * pt);
                c += 0.04f * pt;                                                           // patched render
                float h = 0.8f * cloud + 0.25f * Fbm(u, v, 48, 2, 96) + 0.05f * Hash(x, y, 92) + 0.12f * pt;
                // Fine cracks where two noises cross, wider ones gone dark
                float crack = Mathf.Abs(Fbm(u, v, 5, 4, 98) - 0.5f);
                if (crack < 0.004f && Fbm(u, v, 3, 2, 99) > 0.55f) { c *= 0.84f; h -= 0.3f; }
                hgt[y * Size + x] = h;
                px[y * Size + x] = new Color(c, c * 0.975f, c * 0.935f);
            }
        var t = RE4Streets.Finish(px, Size, Size);
        RE4Surfaces.AddRelief(t, hgt, Size, Size, 3.2f);
        return t;
    }

    /// <summary>
    /// Window: peeling off-white frame, centre mullion and transom, dark glass with a sky reflection and grime in the corners.
    /// 1 = curtains, 2 = blinds. <paramref name="glow"/> is what shines through when there's a light on inside.
    /// </summary>
    static Texture2D MakeWindow(int variant, out Texture2D glow)
    {
        const int w = 224, h = 256;
        var px = new Color[w * h];
        var lit = new Color[w * h];
        var hgt = new float[w * h];
        var frame = new Color(0.80f, 0.78f, 0.72f);
        var curtain = variant == 1 ? new Color(0.42f, 0.13f, 0.10f) : new Color(0.72f, 0.68f, 0.57f);
        int transom = (int)(h * 0.7f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                int rim = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                int bar = Mathf.Min(Mathf.Abs(x - w / 2), Mathf.Abs(y - transom));
                int i = y * w + x;
                if (rim < 13 || bar < 5)
                {
                    // Paint, flaked off to grey timber here and there
                    float flake = Fbm(u, v, 14, 4, 103 + variant);
                    Color c = frame * (0.86f + 0.14f * Hash(x, y, 101));
                    bool bare = flake > 0.64f;
                    if (bare) c = new Color(0.36f, 0.32f, 0.27f) * (0.8f + 0.4f * NoiseXY(u, v, 40, 6, 104));
                    c *= 0.72f + 0.28f * v + 0.1f * Fbm(u, v, 5, 3, 105);
                    c.a = 0.25f;
                    px[i] = c;
                    lit[i] = Color.black;
                    float round = rim < 13 ? Mathf.Min(rim, 12 - rim) / 6f : (5 - bar) / 5f;
                    hgt[i] = 0.6f + 0.5f * Mathf.Clamp01(round * 2f) - (bare ? 0.12f : 0f);
                    continue;
                }
                Color g = Color.Lerp(new Color(0.035f, 0.045f, 0.055f), new Color(0.16f, 0.20f, 0.24f), v * v);
                float diag = Mathf.Repeat(x * 0.5f + y * 0.4f, 90f);
                if (diag < 14f) g += new Color(0.05f, 0.055f, 0.06f) * (1f - diag / 14f);
                // Room behind: brightest at the bulb up in the middle, furniture dark along the bottom
                float bulbX = u - 0.5f, bulbY = v - 0.72f;
                float room = 0.30f + 0.9f * Mathf.Exp(-(bulbX * bulbX * 3f + bulbY * bulbY * 6f));
                if (v < 0.16f + 0.22f * Noise1(u, 7, 107 + variant)) room *= 0.18f;
                bool cloth = false;
                if (variant == 1)
                {
                    int pane = x < w / 2 ? x - 13 : x - w / 2 - 5, paneW = w / 2 - 18;      // curtains to each side of each pane
                    float fold = 0.72f + 0.28f * Mathf.Sin(x * 0.42f + Mathf.Sin(y * 0.02f) * 2f);
                    if (y < transom && (pane < paneW * 0.3f || pane > paneW * 0.7f)) { g = curtain * fold; room *= 0.35f * fold; cloth = true; }
                }
                else if (variant == 2 && y > h * 0.35f && (y / 8) % 2 == 0)
                {
                    g = curtain * (0.75f + 0.15f * ((y % 8) / 8f));                          // blinds
                    room *= 0.12f;
                    cloth = true;
                }
                float dirt = Mathf.Clamp01(1f - (Mathf.Min(rim - 13, bar - 5) / 26f)) * 0.7f + 0.45f * Fbm(u, v, 6, 4, 108);
                g = Color.Lerp(g, new Color(0.20f, 0.19f, 0.16f), dirt * 0.4f);
                g.a = (cloth ? 0.75f : 0.95f) - 0.35f * dirt;
                px[i] = g;
                float k = room * (1f - 0.45f * dirt);
                lit[i] = (cloth && variant == 1 ? new Color(1f, 0.55f, 0.42f) : Color.white) * k;
                lit[i].a = 1f;
            }
        var tex = RE4Streets.Finish(px, w, h, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        RE4Surfaces.AddRelief(tex, hgt, w, h, 4f);
        RE4Surfaces.GlossFromAlpha(tex);
        glow = RE4Streets.Finish(lit, w, h);
        glow.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    static float Noise1(float u, int freq, int seed) => RE4Streets.Noise(u, 0.5f / freq, freq, seed);

    /// <summary>Shop sign: a weathered painted board with a cream border and the shop's name; <paramref name="letters"/> glows at night.</summary>
    static Texture2D MakeSign(Color bg, string name, int seed, out Texture2D letters)
    {
        const int w = 1024, h = 48;
        var px = new Color[w * h];
        var lit = new Color[w * h];
        var ink = new Color(0.93f, 0.88f, 0.72f);
        var glyph = new bool[w * h];
        RE4Plaques.DrawText(name, 4, 6, w, h, (x, y) => glyph[y * w + x] = true);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int e = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                bool on = glyph[y * w + x];
                float u = x / (float)w, v = y / (float)h;
                Color c = e < 3 ? bg * 0.5f : e < 5 || on ? ink : bg;
                float wear = Fbm(u * 0.999f, v * 0.047f, 64, 4, 111 + seed);
                c *= 0.75f + 0.3f * wear + 0.06f * Hash(x, y, 113);
                if (wear > 0.68f) c = Color.Lerp(c, new Color(0.35f, 0.3f, 0.25f), 0.6f);     // paint gone
                c.a = 1f;
                px[y * w + x] = c;
                lit[y * w + x] = on ? Color.white * (0.7f + 0.3f * wear) : Color.black;
            }
        var tex = RE4Streets.Finish(px, w, h);
        tex.wrapMode = TextureWrapMode.Clamp;
        letters = RE4Streets.Finish(lit, w, h);
        letters.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    /// <summary>Faded red and cream awning stripes (8 per repeat).</summary>
    static Texture2D MakeStripes()
    {
        const int w = 128, h = 16;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool red = (x / 16) % 2 == 0;
                Color c = red ? new Color(0.72f, 0.18f, 0.1f) : new Color(0.9f, 0.86f, 0.75f);
                c *= 0.9f + 0.1f * Hash(x, y, 121);
                c.a = 1f;
                px[y * w + x] = c;
            }
        return RE4Streets.Finish(px, w, h);
    }

    /// <summary>Painted timber door: four panels, chipped paint showing wood, scuffs at the foot, brass handle.</summary>
    static Texture2D MakeDoor()
    {
        const int w = 128, h = 256;
        var px = new Color[w * h];
        var hgt = new float[w * h];
        var paint = new Color(0.13f, 0.20f, 0.17f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float grain = NoiseXY(u, v, 48, 4, 131);
                Color c = paint * (0.8f + 0.25f * grain);
                float z = 0.6f + 0.1f * grain;
                // Panels: 2 columns × 2 rows, each with a bevel round it
                int px0 = x < w / 2 ? x - 16 : x - w / 2 - 8, pw = w / 2 - 24;
                int py0 = y < h / 2 ? y - 20 : y - h / 2 - 8, ph = h / 2 - 28;
                int e = Mathf.Min(Mathf.Min(px0, pw - 1 - px0), Mathf.Min(py0, ph - 1 - py0));
                if (e >= 0)
                {
                    z += e < 4 ? -0.12f * e : e < 10 ? -0.48f + 0.07f * (e - 4) : -0.06f;
                    if (e < 3) c *= 0.55f;
                }
                float chip = Fbm(u, v, 10, 4, 133) + (v < 0.12f ? 0.12f - v : 0f);
                if (chip > 0.66f) { c = new Color(0.33f, 0.25f, 0.17f) * (0.7f + 0.5f * grain); z -= 0.08f; }
                c *= 0.75f + 0.35f * Mathf.Clamp01(v * 4f);                                 // grime off the street
                c.a = 0.4f;
                float hx = x - 109, hy = y - 124, knob = hx * hx + hy * hy;
                if (x >= 103 && x < 115 && y >= 108 && y < 142) { c = new Color(0.42f, 0.34f, 0.16f); c.a = 0.75f; z = 0.8f; }
                if (knob < 30f) { c = new Color(0.72f, 0.6f, 0.3f); c.a = 0.9f; z = 1.2f - knob / 60f; }
                px[y * w + x] = c;
                hgt[y * w + x] = z;
            }
        var tex = RE4Streets.Finish(px, w, h, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        RE4Surfaces.AddRelief(tex, hgt, w, h, 5f);
        RE4Surfaces.GlossFromAlpha(tex);
        return tex;
    }
}
