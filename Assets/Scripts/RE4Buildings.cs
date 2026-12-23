using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The city block's buildings. This half has their materials and procedural textures (brick, render, windows, doors,
/// signs, painted adverts); RE4Facades.cs has the geometry.
/// Coordinates are the city block's plan coordinates (x east, s south of the NW corner).
/// <para>
/// Facade pieces are placed relative to a face: <c>alongX</c> faces run east–west (a north or south face at
/// s = <c>face</c>, measured along x); otherwise they run north–south (a west or east face at x = <c>face</c>,
/// measured along s). <c>outNeg</c> means the face looks toward −s (north) or −x (west).
/// </para>
/// </summary>
public static partial class RE4Buildings
{
    public static Texture Brick, Plaster;
    static Material shard, stone, plinth, roof, pipe, door, acUnit, planter, leaves, stripes, iron, timber, flashing, infill, voussoir, voussoir2;
    static Material[] glass, litGlass, signs, frames, blooms, shopGlass, shopLit, adverts;
    static readonly List<GameObject> decor = new List<GameObject>();
    static System.Random rng = new System.Random(42);

    public const float BrickTile = 2f, PlasterTile = 3f;

    // ------------------------------------------------------------------ Materials

    public static void CreateMaterials()
    {
        finished = false;
        faces.Clear();
        decor.Clear();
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
        iron = Prims.Lit(new Color(0.09f, 0.095f, 0.1f));
        RE4Streets.SetGloss(iron, 0.45f);
        timber = RE4Streets.Textured(RE4Surfaces.Planks(), new Color(0.46f, 0.36f, 0.25f), 0.3f);
        shard = Prims.Lit(new Color(0.5f, 0.58f, 0.6f));
        RE4Streets.SetGloss(shard, 0.95f);
        flashing = Prims.Lit(new Color(0.42f, 0.43f, 0.43f));
        RE4Streets.SetGloss(flashing, 0.5f);
        infill = RE4Streets.Textured(Brick, new Color(0.62f, 0.55f, 0.48f), 0.08f);
        voussoir = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.62f, 0.4f, 0.31f), 0.08f);
        voussoir2 = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.52f, 0.32f, 0.25f), 0.08f);
        Sfx.SetSurface(Sfx.Surface.Metal, pipe, iron, acUnit, flashing);
        Sfx.SetSurface(Sfx.Surface.Wood, timber);

        Color[] paint = { new Color(0.72f, 0.70f, 0.64f), new Color(0.12f, 0.19f, 0.16f), new Color(0.27f, 0.17f, 0.11f), new Color(0.36f, 0.41f, 0.43f), new Color(0.34f, 0.10f, 0.09f) };
        frames = new Material[paint.Length];
        for (int i = 0; i < paint.Length; i++) { frames[i] = Prims.Lit(paint[i]); RE4Streets.SetGloss(frames[i], 0.35f); }
        blooms = new[] { Prims.Lit(new Color(0.6f, 0.1f, 0.12f)), Prims.Lit(new Color(0.7f, 0.5f, 0.12f)), Prims.Lit(new Color(0.6f, 0.55f, 0.6f)) };

        shopGlass = new Material[2];
        shopLit = new Material[2];
        for (int i = 0; i < 2; i++)
        {
            shopGlass[i] = RE4Streets.Textured(MakeShopWindow(i, out var glow), Color.white, 0.92f);
            shopLit[i] = new Material(shopGlass[i]);
            shopLit[i].EnableKeyword("_EMISSION");
            shopLit[i].SetTexture("_EmissionMap", glow);
            RE4Surfaces.Timed(shopLit[i], "_EmissionColor", new Color(1f, 0.7f, 0.38f) * 0.9f, new Color(0.1f, 0.08f, 0.05f));
        }
        adverts = new[]
        {
            RE4Streets.Cutout(MakeAdvert(new Color(0.16f, 0.24f, 0.33f), "KESSLER", "HAULAGE", 0), Color.white),
            RE4Streets.Cutout(MakeAdvert(new Color(0.42f, 0.12f, 0.09f), "ROSA", "BREAD DAILY", 1), Color.white),
            RE4Streets.Cutout(MakeAdvert(new Color(0.18f, 0.28f, 0.18f), "VALE", "TONIC WATER", 2), Color.white),
        };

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

        // The four shops by the plaza, then the ones across the streets
        string[] trades = { RE4Plaques.NameOf("E1"), RE4Plaques.NameOf("E2"), RE4Plaques.NameOf("E3"), RE4Plaques.NameOf("E4"),
                            "TAILOR", "BARBER", "GROCER", "PAWNBROKER", "CAFE CORVO", "LAUNDRY" };
        Color[] signCols =
        {
            new Color(0.12f, 0.25f, 0.18f), new Color(0.45f, 0.08f, 0.08f),
            new Color(0.1f, 0.14f, 0.3f), new Color(0.12f, 0.12f, 0.12f),
            new Color(0.2f, 0.12f, 0.22f), new Color(0.1f, 0.2f, 0.28f), new Color(0.16f, 0.24f, 0.1f),
            new Color(0.3f, 0.2f, 0.07f), new Color(0.26f, 0.09f, 0.06f), new Color(0.12f, 0.26f, 0.27f),
        };
        signs = new Material[signCols.Length];
        for (int i = 0; i < signs.Length; i++)
        {
            signs[i] = RE4Streets.Textured(MakeSign(signCols[i], trades[i], i, out var letters), Color.white, 0.4f);
            signs[i].EnableKeyword("_EMISSION");
            signs[i].SetTexture("_EmissionMap", letters);
            RE4Surfaces.Timed(signs[i], "_EmissionColor", i == 3 ? new Color(0.3f, 1.2f, 0.65f) : new Color(1f, 0.75f, 0.42f) * 0.55f, Color.black);
        }
    }

    internal static Material Stone => stone;
    internal static Material RoofMat => roof;
    internal static Material Iron => iron;
    internal static Material Timber => timber;
    internal static Material PipeMat => pipe;
    internal static Material Stripes => stripes;
    internal static Material Leaves => leaves;

    /// <summary>Register an object that never moves, to be folded into the scenery in <see cref="Finish"/>.</summary>
    internal static void AddDecor(GameObject go)
    {
        if (!finished) decor.Add(go);
    }

    static bool finished;

    /// <summary>One of the window textures (0 plain, 1 curtains, 2 blinds).</summary>
    internal static Texture WindowTexture(int i) => glass[i % glass.Length].mainTexture;

    /// <summary>A wall material: the given texture tinted with the building's palette colour.</summary>
    public static Material Wall(Texture tex, Color c) => RE4Streets.Textured(tex, c, 0.08f);

    /// <summary>Once the block is built: raise the walls round their openings and fold all the small fixed pieces together.</summary>
    public static void Finish()
    {
        RaiseWalls();
        foreach (var go in decor)
        {
            var r = go ? go.GetComponent<Renderer>() : null;
            if (!r) continue;
            // Pieces too small, or lying too flat on a wall, for anyone to miss their shadow
            Vector3 s = r.bounds.size;
            float min = Mathf.Min(s.x, Mathf.Min(s.y, s.z)), max = Mathf.Max(s.x, Mathf.Max(s.y, s.z)), mid = s.x + s.y + s.z - min - max;
            if (max < 0.5f || mid < 0.045f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RE4Kit.Absorb(go);
        }
        decor.Clear();
        finished = true;
        RE4Kit.Finish();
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

    /// <summary>
    /// What's behind a shop window: a dim room, shelves of whatever they sold, a counter. Tiles across, so each pane can
    /// show a different stretch. <paramref name="glow"/> is the same with a light left on.
    /// </summary>
    static Texture2D MakeShopWindow(int variant, out Texture2D glow)
    {
        const int w = 512, h = 256;
        var px = new Color[w * h];
        var lit = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                Color back = Color.Lerp(new Color(0.03f, 0.032f, 0.035f), new Color(0.085f, 0.09f, 0.095f), v);
                float light = 0.35f + 0.55f * Mathf.Exp(-(v - 0.85f) * (v - 0.85f) * 9f);
                Color g = back;
                // Two shelves of boxes, jars and bottles, and a counter along the bottom
                for (int row = 0; row < 3; row++)
                {
                    int y0 = row == 0 ? 0 : 58 + (row - 1) * 74;
                    if (y >= y0 && y < y0 + 6) { g = new Color(0.10f, 0.075f, 0.05f); light *= 0.55f; }
                    int slot = x / 16, room = 14 + (int)(34f * Hash(slot, row, 181 + variant)), wide = 9 + (int)(6f * Hash(slot, row, 182));
                    if (y >= y0 + 6 && y < y0 + 6 + room && x % 16 < wide && Hash(slot, row, 183 + variant) > 0.22f)
                    {
                        float t = Hash(slot, row, 184 + variant);
                        Color c = t < 0.3f ? new Color(0.16f, 0.08f, 0.06f) : t < 0.55f ? new Color(0.07f, 0.11f, 0.09f) : t < 0.8f ? new Color(0.17f, 0.14f, 0.09f) : new Color(0.10f, 0.11f, 0.14f);
                        float round = 1f - Mathf.Abs((x % 16) - wide * 0.5f) / wide;
                        bool label = y > y0 + 6 + room / 3 && y < y0 + 6 + room * 2 / 3;
                        g = c * (0.7f + 0.6f * round) * (label ? 1.5f : 1f);
                        light *= label ? 0.8f : 0.45f;
                    }
                }
                float dirt = Fbm(u, v, 6, 5, 186 + variant);
                float diag = Mathf.Repeat(x * 0.5f + y * 0.35f, 128f);
                if (diag < 18f) g += new Color(0.03f, 0.034f, 0.038f) * (1f - diag / 18f);
                g = Color.Lerp(g, new Color(0.17f, 0.165f, 0.15f), Mathf.Clamp01((dirt - 0.45f) * 1.6f) * 0.55f + Mathf.Clamp01(0.1f - v) * 2f);
                g.a = 0.95f - 0.4f * dirt;
                px[y * w + x] = g;
                lit[y * w + x] = Color.white * (light * (1f - 0.5f * dirt));
                lit[y * w + x].a = 1f;
            }
        var tex = RE4Streets.Finish(px, w, h, true);
        RE4Surfaces.GlossFromAlpha(tex);
        glow = RE4Streets.Finish(lit, w, h);
        return tex;
    }

    /// <summary>A sign-painter's advert, half gone: alpha is where paint is left on the bricks.</summary>
    static Texture2D MakeAdvert(Color bg, string title, string line, int seed)
    {
        const int w = 512, h = 320;
        var ink = new float[w * h];
        RE4Plaques.DrawText(title, 10, 44, w, h, (x, y) => ink[y * w + x] = 1f);
        RE4Plaques.DrawText(line, 6, 196, w, h, (x, y) => ink[y * w + x] = 1f);
        // Round the letters off: blur, then cut back at half
        for (int pass = 0; pass < 2; pass++)
        {
            var b = new float[w * h];
            for (int y = 3; y < h - 3; y++)
                for (int x = 3; x < w - 3; x++)
                {
                    float t = 0f;
                    for (int k = -3; k <= 3; k++) t += ink[y * w + x + k] + ink[(y + k) * w + x];
                    b[y * w + x] = t / 14f;
                }
            ink = b;
        }
        var cream = new Color(0.80f, 0.74f, 0.60f);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                int e = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                bool line2 = y > h * 0.44f && y < h * 0.455f && x > 60 && x < w - 60;
                Color c = Color.Lerp(bg, cream, e > 9 && e < 17 || line2 ? 0.9f : Mathf.Clamp01((ink[y * w + x] - 0.42f) * 9f) * 0.92f);
                c *= 0.72f + 0.36f * Fbm(u, v, 6, 5, 191 + seed);
                float gone = 0.62f * Fbm(u, v, 5, 5, 193 + seed) + 0.38f * NoiseXY(u, v, 60, 7, 195 + seed);
                float brick = (y % 10 < 1 || (x + (y / 10 % 2) * 20) % 40 < 1) ? 0.12f : 0f;      // paint goes first from the joints
                c.a = Mathf.Clamp01(0.5f + (0.56f - gone - brick) * 6f);
                px[y * w + x] = c;
            }
        var tex = RE4Streets.Finish(px, w, h, true);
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
