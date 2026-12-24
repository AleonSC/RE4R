using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Name plaques: a brass-on-green sign on every building with its ID (big) and name, drawn with a built-in
/// 5 × 7 pixel font into a small texture, so no font asset is needed. The lettering glows faintly so it can be read
/// at night. Plaques are decor (no colliders).
/// <para>
/// IDs: inner block A (clock tower), B1–B3 (tenements), C (market hall), D (warehouse), E1–E4 (shops),
/// F (construction site); outer ring R1–R21, numbered clockwise from the north-west corner. Beyond it, a letter for each
/// district and a number (see <see cref="Districts"/>).
/// </para>
/// </summary>
public static class RE4Plaques
{
    /// <summary>Every building's ID and name, in ID order. The README lists the same table.</summary>
    public static readonly (string id, string name)[] Names =
    {
        ("A", "CLOCK TOWER"),
        ("B1", "ASHBY TENEMENT"), ("B2", "CORBETT TENEMENT"), ("B3", "DUNMORE TENEMENT"),
        ("C", "MARKET HALL"),
        ("D", "KESSLER WAREHOUSE"),
        ("E1", "ROSA BAKERY"), ("E2", "PIKE HARDWARE"), ("E3", "LARK BOOKS"), ("E4", "VALE PHARMACY"),
        ("F", "CONSTRUCTION SITE"),
        ("R1", "GRANGER HOUSE"), ("R2", "FENWICK FLATS"), ("R3", "HOLLOWAY COURT"), ("R4", "IVORY LOFTS"),
        ("R5", "JUNIPER HOUSE"), ("R6", "KINGSLEY TOWER"), ("R7", "LARCH BUILDING"), ("R8", "MARLOW COURT"),
        ("R9", "NETTLE HOUSE"), ("R10", "ORCHARD WORKS"), ("R11", "PEMBERTON HALL"), ("R12", "QUILL HOUSE"),
        ("R13", "RAVEN COURT"), ("R14", "SABLE LOFTS"), ("R15", "THORNE HOUSE"), ("R16", "UMBER WORKS"),
        ("R17", "VESPER HOUSE"), ("R18", "WILLOW COURT"), ("R19", "YARDLEY FLATS"), ("R20", "ZEPHYR HOUSE"),
        ("R21", "ABBOTT WORKS"),
    };

    /// <summary>The districts round the ring: every building in one has its letter, a number and the district's name.</summary>
    public static readonly (char letter, string name)[] Districts =
    {
        ('K', "KINGS CIRCUS"), ('H', "HARROW CRESCENT"), ('N', "NEEDLE CORNER"), ('W', "LANTERN WHARF"),
        ('G', "GASWORKS"), ('V', "VIADUCT ROW"), ('P', "BEACON PARK"), ('L', "OLD LANES"),
    };

    public static string NameOf(string id)
    {
        foreach (var (i, n) in Names) if (i == id) return n;
        foreach (var (c, n) in Districts) if (id.Length > 1 && id[0] == c) return n;
        return id;
    }

    const float W = 1.6f, H = W * 80f / 256f;   // plaque face size (texture is 256 × 80)
    static Material frame;

    // ------------------------------------------------------------------ Placement

    /// <summary>
    /// Plaque on a building face. Same face convention as <see cref="RE4Buildings"/>: <c>alongX</c> faces lie at
    /// s = face and run along x; otherwise at x = face along s. <c>outNeg</c>: the face looks north (−s) or west (−x).
    /// <paramref name="a"/> is the plaque's left edge along the face (as seen in plan), y its bottom.
    /// </summary>
    public static void Place(string id, bool alongX, float face, bool outNeg, float a, float y)
    {
        if (frame == null)
        {
            frame = Prims.Lit(new Color(0.55f, 0.42f, 0.2f));
            RE4Streets.SetGloss(frame, 0.7f);
        }

        // Brass frame (a slightly larger slab), then the lettered face on a quad just in front of it
        GameObject f;
        if (alongX) f = RE4Streets.Box(a - 0.05f, outNeg ? face - 0.06f : face, W + 0.1f, 0.06f, H + 0.1f, frame, y - 0.05f, false);
        else f = RE4Streets.Box(outNeg ? face - 0.06f : face, a - 0.05f, 0.06f, W + 0.1f, H + 0.1f, frame, y - 0.05f, false);
        f.name = "Plaque " + id;
        RE4Buildings.AddDecor(f);

        Vector3 n = alongX ? new Vector3(0f, 0f, outNeg ? 1f : -1f) : new Vector3(outNeg ? -1f : 1f, 0f, 0f);
        Vector3 c = alongX
            ? RE4CityBlock.P(a + W * 0.5f, outNeg ? face - 0.061f : face + 0.061f, y + H * 0.5f)
            : RE4CityBlock.P(outNeg ? face - 0.061f : face + 0.061f, a + W * 0.5f, y + H * 0.5f);
        // A quad shows its front toward −Z, so point +Z into the wall.
        var q = Prims.Make(PrimitiveType.Quad, null, c, new Vector3(W, H, 1f), Face(id), false, Quaternion.LookRotation(-n));
        q.name = "Plaque " + id + " " + NameOf(id);
    }

    /// <summary>
    /// Left edge (along the face) for a plaque on a facade of length <paramref name="len"/>: in a gap between
    /// windows (which sit every 3.5 m from 2 m), clear of [block0, block1] (a door or fire escape),
    /// as near the middle as possible. Returns −1 if no gap is free.
    /// </summary>
    public static float Spot(float len, float block0 = -1f, float block1 = -1f, float block2 = -1f, float block3 = -1f)
    {
        float best = -1f, bestD = float.MaxValue;
        for (float wa = 2f; wa + 3.5f + 1.4f < len - 1f; wa += 3.5f)
        {
            float g0 = wa + 1.4f + 0.25f;                       // gap is 2.1 m; plaque 1.6 m centred in it
            bool clash(float b0, float b1) => b1 > b0 && g0 < b1 && g0 + W > b0;
            if (clash(block0, block1) || clash(block2, block3)) continue;
            float d = Mathf.Abs(g0 + W * 0.5f - len * 0.5f);
            if (d < bestD) { bestD = d; best = g0; }
        }
        return best;
    }

    // ------------------------------------------------------------------ Face texture

    static readonly Dictionary<string, Material> faces = new Dictionary<string, Material>();

    static Material Face(string id)
    {
        if (faces.TryGetValue(id, out var m)) return m;
        var tex = Render(id, NameOf(id));
        m = RE4Streets.Textured(tex, Color.white, 0.4f);
        m.EnableKeyword("_EMISSION");
        m.SetTexture("_EmissionMap", tex);
        RE4Surfaces.Timed(m, "_EmissionColor", new Color(0.36f, 0.33f, 0.26f), Color.black);
        faces[id] = m;
        return m;
    }

    static Texture2D Render(string id, string name)
    {
        const int w = 256, h = 80;
        var bg = new Color(0.07f, 0.16f, 0.12f);
        var brass = new Color(0.95f, 0.8f, 0.45f);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int e = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                px[y * w + x] = e < 3 ? brass * 0.8f : e < 5 ? bg * 0.6f : bg;
            }
        DrawText(id, 3, 9, w, h, (x, y) => px[y * w + x] = brass);       // ID, large, near the top
        DrawText(name, 2, 47, w, h, (x, y) => px[y * w + x] = brass);    // name below
        for (int i = 0; i < px.Length; i++) px[i].a = 1f;

        var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4,
        };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>Draws centred text into a w × h image (row 0 at the bottom), its top at row <paramref name="top"/> from the top.</summary>
    internal static void DrawText(string text, int scale, int top, int w, int h, System.Action<int, int> dot)
    {
        int adv = 6 * scale, tw = text.Length * adv - scale;
        int x0 = (w - tw) / 2;
        for (int k = 0; k < text.Length; k++)
        {
            string[] g = Glyph(text[k]);
            for (int gy = 0; gy < 7; gy++)
                for (int gx = 0; gx < 5; gx++)
                {
                    if (g[gy][gx] != '#') continue;
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                        {
                            int x = x0 + k * adv + gx * scale + sx, y = h - 1 - (top + gy * scale + sy);
                            if (x >= 0 && x < w && y >= 0 && y < h) dot(x, y);
                        }
                }
        }
    }

    // ------------------------------------------------------------------ 5 × 7 font

    static Dictionary<char, string[]> font;

    static string[] Glyph(char c)
    {
        if (font == null) BuildFont();
        return font.TryGetValue(char.ToUpperInvariant(c), out var g) ? g : font[' '];
    }

    static void BuildFont()
    {
        font = new Dictionary<char, string[]>();
        void G(char c, params string[] rows) => font[c] = rows;
        G(' ', ".....", ".....", ".....", ".....", ".....", ".....", ".....");
        G('-', ".....", ".....", ".....", "#####", ".....", ".....", ".....");
        G('.', ".....", ".....", ".....", ".....", ".....", ".##..", ".##..");
        G('A', ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#");
        G('B', "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####.");
        G('C', ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###.");
        G('D', "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####.");
        G('E', "#####", "#....", "#....", "####.", "#....", "#....", "#####");
        G('F', "#####", "#....", "#....", "####.", "#....", "#....", "#....");
        G('G', ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".####");
        G('H', "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#");
        G('I', ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###.");
        G('J', "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##..");
        G('K', "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#");
        G('L', "#....", "#....", "#....", "#....", "#....", "#....", "#####");
        G('M', "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#");
        G('N', "#...#", "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#");
        G('O', ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###.");
        G('P', "####.", "#...#", "#...#", "####.", "#....", "#....", "#....");
        G('Q', ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#");
        G('R', "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#");
        G('S', ".####", "#....", "#....", ".###.", "....#", "....#", "####.");
        G('T', "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#..");
        G('U', "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###.");
        G('V', "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#..");
        G('W', "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "#.#.#", ".#.#.");
        G('X', "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#");
        G('Y', "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#..");
        G('Z', "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####");
        G('0', ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###.");
        G('1', "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###.");
        G('2', ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####");
        G('3', "####.", "....#", "....#", ".###.", "....#", "....#", "####.");
        G('4', "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#.");
        G('5', "#####", "#....", "####.", "....#", "....#", "#...#", ".###.");
        G('6', ".###.", "#....", "#....", "####.", "#...#", "#...#", ".###.");
        G('7', "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#...");
        G('8', ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###.");
        G('9', ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###.");
    }
}
