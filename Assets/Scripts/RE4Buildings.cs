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
    static Material[] glass, signs;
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
        door = RE4Streets.Textured(MakeDoor(), Color.white, 0.25f);
        acUnit = Prims.Lit(new Color(0.78f, 0.78f, 0.76f));
        planter = Prims.Lit(new Color(0.45f, 0.26f, 0.16f));
        leaves = Prims.Lit(new Color(0.22f, 0.4f, 0.16f));
        stripes = RE4Streets.Textured(MakeStripes(), Color.white, 0.1f);

        glass = new Material[3];
        for (int i = 0; i < glass.Length; i++)
            glass[i] = RE4Streets.Textured(MakeWindow(i), Color.white, 0.85f);

        Color[] signCols =
        {
            new Color(0.12f, 0.25f, 0.18f), new Color(0.45f, 0.08f, 0.08f),
            new Color(0.1f, 0.14f, 0.3f), new Color(0.12f, 0.12f, 0.12f),
        };
        signs = new Material[signCols.Length];
        for (int i = 0; i < signs.Length; i++)
            signs[i] = RE4Streets.Textured(MakeSign(signCols[i], i), Color.white, 0.3f);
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
        F(alongX, face, outNeg, a, aw, 0f, 0.05f, y, h, glass[r < 0.55 ? 0 : r < 0.8 ? 1 : 2]);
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
        F(alongX, face, outNeg, a, 1.2f, 0f, 0.1f, y0, 2.3f, door);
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
        F(alongX, face, outNeg, a, len, 0f, 0.3f, y, 0.5f, signs[variant % signs.Length]);
    }

    /// <summary>Striped shop awning (north face at s = face), with a hanging valance.</summary>
    public static void Awning(float x, float face, float w, float depth, float y)
    {
        F(true, face, true, x, w, 0f, depth, y, 0.12f, stripes, 1.6f);
        F(true, face - depth, true, x, w, 0f, 0.04f, y - 0.28f, 0.3f, stripes, 1.6f);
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
                    float m = 0.95f + 0.05f * Hash(x, y, 81);                            // mortar
                    c = new Color(m * 1.05f, m * 1.05f, m);
                }
                else
                {
                    float tone = 0.8f + 0.25f * Hash(col, row, 82);
                    if (Hash(col, row, 83) > 0.92f) tone *= 0.75f;                       // over-fired bricks
                    tone += 0.08f * (Fbm(u, v, 16, 3, 84) - 0.5f) + 0.06f * (Hash(x, y, 85) - 0.5f);
                    int e = Mathf.Min(Mathf.Min(lx - 3, bw - 1 - lx), Mathf.Min(ly - 3, bh - 1 - ly));
                    if (e < 2) tone *= 0.9f;
                    float hue = Hash(col, row, 86) * 0.1f;
                    c = new Color(tone * 1.12f, tone * (0.86f - hue), tone * (0.74f - hue));
                }
                // Soot and weathering across the wall
                c *= 0.9f + 0.12f * Fbm(u, v, 4, 4, 87);
                c.a = 1f;
                px[y * Size + x] = c;
            }
        return RE4Streets.Finish(px, Size, Size);
    }

    /// <summary>Weathered render with grain, patchy repairs and vertical rain streaks.</summary>
    static Texture2D MakePlaster()
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float c = 0.95f + 0.1f * (Fbm(u, v, 4, 6, 91) - 0.5f) + 0.05f * (Hash(x, y, 92) - 0.5f);
                // Streaks: noise stretched vertically (sampled on a coarse v grid, fine u grid)
                float streak = NoiseXY(u, v, 64, 3, 93);
                float streak2 = NoiseXY(u, v, 6, 2, 94);
                c -= 0.07f * Mathf.Max(0f, streak - 0.6f) * 2.5f * streak2;
                float pt = Mathf.Clamp01((Fbm(u, v, 3, 3, 95) - 0.6f) / 0.12f);
                c += 0.04f * pt * pt * (3f - 2f * pt);                                     // patched render
                px[y * Size + x] = new Color(c, c * 0.985f, c * 0.96f);
            }
        return RE4Streets.Finish(px, Size, Size);
    }

    /// <summary>Window: off-white frame, centre mullion and transom, sky-tinted glass. 1 = curtains, 2 = blinds.</summary>
    static Texture2D MakeWindow(int variant)
    {
        const int w = 112, h = 128;
        var px = new Color[w * h];
        var frame = new Color(0.88f, 0.87f, 0.83f);
        var curtain = variant == 1 ? new Color(0.55f, 0.18f, 0.14f) : new Color(0.85f, 0.8f, 0.68f);
        int transom = (int)(h * 0.7f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool isFrame = x < 6 || x >= w - 6 || y < 6 || y >= h - 6 ||
                               Mathf.Abs(x - w / 2) < 2 || Mathf.Abs(y - transom) < 2;
                Color c;
                if (isFrame) c = frame * (0.95f + 0.05f * Hash(x, y, 101));
                else
                {
                    float t = y / (float)h;
                    c = Color.Lerp(new Color(0.08f, 0.1f, 0.13f), new Color(0.38f, 0.45f, 0.52f), t * t);
                    // Diagonal sky reflection
                    float diag = (x + y * 0.8f) % 90f;
                    if (diag < 14f) c += new Color(0.12f, 0.13f, 0.14f) * (1f - diag / 14f);
                    if (variant == 1)
                    {
                        // Curtains drawn to each side of each pane, below the transom
                        int pane = x < w / 2 ? x - 6 : x - w / 2 - 2;
                        int paneW = w / 2 - 8;
                        float fold = 0.85f + 0.15f * Mathf.Sin(x * 0.9f);
                        if (y < transom && (pane < paneW * 0.3f || pane > paneW * 0.7f)) c = curtain * fold;
                    }
                    else if (variant == 2 && y > h * 0.35f && (y / 4) % 2 == 0)
                        c = curtain * (0.9f + 0.05f * Hash(x, y, 102));                    // blinds
                }
                c.a = 1f;
                px[y * w + x] = c;
            }
        var tex = RE4Streets.Finish(px, w, h);
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    /// <summary>Shop sign: coloured board, cream border and blocky "lettering".</summary>
    static Texture2D MakeSign(Color bg, int seed)
    {
        const int w = 256, h = 48;
        var px = new Color[w * h];
        var ink = new Color(0.93f, 0.88f, 0.72f);
        var r = new System.Random(200 + seed);
        var glyph = new bool[w, h];
        int letters = 6 + r.Next(5), lw = 14, gap = 6;
        int x0 = (w - letters * (lw + gap)) / 2;
        for (int k = 0; k < letters; k++)
        {
            int gx = x0 + k * (lw + gap);
            // Each letter: a few random strokes on a 3 × 5 grid
            for (int cy = 0; cy < 5; cy++)
                for (int cx = 0; cx < 3; cx++)
                {
                    bool on = cx == 0 || r.NextDouble() < 0.45;
                    if (!on) continue;
                    for (int yy = 0; yy < 5; yy++)
                        for (int xx = 0; xx < 5; xx++)
                        {
                            int px0 = gx + cx * 5 + xx - 1, py0 = 11 + cy * 5 + yy;
                            if (px0 >= 0 && px0 < w && py0 < h) glyph[px0, py0] = true;
                        }
                }
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool border = x < 4 || x >= w - 4 || y < 4 || y >= h - 4;
                bool inner = !border && (x < 7 || x >= w - 7 || y < 7 || y >= h - 7);
                Color c = border ? bg * 0.6f : inner || glyph[x, y] ? ink : bg;
                c *= 0.92f + 0.08f * Hash(x, y, 111 + seed);
                c.a = 1f;
                px[y * w + x] = c;
            }
        var tex = RE4Streets.Finish(px, w, h);
        tex.wrapMode = TextureWrapMode.Clamp;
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

    /// <summary>Painted timber door with four raised panels.</summary>
    static Texture2D MakeDoor()
    {
        const int w = 64, h = 128;
        var px = new Color[w * h];
        var paint = new Color(0.16f, 0.24f, 0.2f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = paint * (0.9f + 0.1f * Hash(x / 2, y / 8, 131));
                // Panels: 2 columns × 2 rows, recessed edges darker
                int px0 = x < w / 2 ? x - 8 : x - w / 2 - 4, pw = w / 2 - 12;
                int py0 = y < h / 2 ? y - 10 : y - h / 2 - 4, ph = h / 2 - 14;
                if (px0 >= 0 && px0 < pw && py0 >= 0 && py0 < ph)
                {
                    int e = Mathf.Min(Mathf.Min(px0, pw - 1 - px0), Mathf.Min(py0, ph - 1 - py0));
                    if (e < 2) c *= 0.6f;
                    else if (e < 4) c *= 1.15f;
                }
                if (x >= 52 && x < 56 && y >= 58 && y < 66) c = new Color(0.75f, 0.65f, 0.3f);   // handle
                c.a = 1f;
                px[y * w + x] = c;
            }
        var tex = RE4Streets.Finish(px, w, h);
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }
}
