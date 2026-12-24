using UnityEngine;

/// <summary>
/// The towers over the wall: a dozen solid skyscrapers with roofs to land on. Only someone flying gets out there; the
/// boundary's unseen upper part (<see cref="OpenSky"/>) keeps everyone else in the city.
/// </summary>
public static partial class RE4CityBlock
{
    /// <summary>Flying is held to this far from the middle of the city, and this high.</summary>
    public const float SkyRadius = 330f, SkyTop = 230f;

    enum Style { Stepped, Slab, Octagon, Twin, Garden }

    /// <summary>North-west corner, footprint, height, look. (Plan coordinates; the walls run from -88 to 213 and -88 to 178.)</summary>
    static readonly (float x, float s, float w, float d, float h, Style style)[] scrapers =
    {
        (-14f, -134f, 20f, 20f, 96f, Style.Stepped), (52f, -122f, 24f, 16f, 66f, Style.Slab), (126f, -148f, 20f, 20f, 128f, Style.Octagon),
        (232f, -34f, 16f, 24f, 82f, Style.Slab), (248f, 38f, 22f, 22f, 150f, Style.Stepped), (230f, 116f, 20f, 18f, 58f, Style.Garden),
        (122f, 198f, 18f, 18f, 104f, Style.Octagon), (36f, 202f, 40f, 16f, 88f, Style.Twin), (-34f, 216f, 20f, 18f, 62f, Style.Garden),
        (-118f, 118f, 18f, 18f, 72f, Style.Slab), (-134f, 34f, 20f, 20f, 118f, Style.Octagon), (-120f, -40f, 18f, 22f, 60f, Style.Garden),
    };

    /// <summary>Where you'd stand on each skyscraper's roof (world space).</summary>
    public static readonly System.Collections.Generic.List<Vector3> Rooftops = new System.Collections.Generic.List<Vector3>();

    static GameObject[] skyBarrier;

    /// <summary>Let the way over the walls open (flying), or shut it again.</summary>
    public static void OpenSky(bool open)
    {
        if (skyBarrier == null) return;
        foreach (var b in skyBarrier) if (b && b.activeSelf == open) b.SetActive(!open);
    }

    static bool NearScraper(float x, float s, float w, float d, float gap)
    {
        foreach (var t in scrapers)
            if (x < t.x + t.w + gap && x + w > t.x - gap && s < t.s + t.d + gap && s + d > t.s - gap) return true;
        return false;
    }

    /// <summary>Out over the wall: something to stand on or fly into, but not to hook or climb.</summary>
    static GameObject Outside(float x, float s, float w, float d, float h, Material m, float y = 0f)
    {
        var go = RE4Kit.Solid(x, s, w, d, h, y, m);
        go.name = "Skyscraper";
        go.AddComponent<NoGrapple>();
        return go;
    }

    static Material[] scraperMats;

    static void BuildSkyscrapers()
    {
        Rooftops.Clear();
        scraperMats = new Material[4];
        Color[] warm = { new Color(1f, 0.78f, 0.46f), new Color(0.8f, 0.88f, 1f), new Color(1f, 0.7f, 0.4f), new Color(0.92f, 0.9f, 0.8f) };
        for (int i = 0; i < scraperMats.Length; i++)
        {
            var face = ScraperFace(i, out var glow);
            var m = scraperMats[i] = RE4Streets.Textured(face, Color.white, i % 2 == 1 ? 0.8f : 0.25f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", glow);
            RE4Surfaces.Timed(m, "_EmissionColor", warm[i] * 1.25f, warm[i] * 0.05f);
        }
        RE4Kit.InSquaresOf(60f, () =>
        {
            for (int i = 0; i < scrapers.Length; i++) Skyscraper(i);
        });
    }

    static void Skyscraper(int i)
    {
        var (x, s, w, d, h, style) = scrapers[i];
        var m = scraperMats[i % 4];
        void Block(float bx, float bs, float bw, float bd, float y, float bh, Material mat)
        {
            Outside(bx, bs, bw, bd, bh, mat, y);
            for (float a = 0f; a < bh - 0.1f; a += 48f)
                RE4Kit.Box(bx, bs, bw, bd, Mathf.Min(48f, bh - a), mat, y + a, 12f, false, false, RE4Kit.Side.Top | RE4Kit.Side.Bottom);
            Deck(bx, bs, bw, bd, y + bh);
        }
        // Flat roof with a low parapet all round
        void Deck(float bx, float bs, float bw, float bd, float y)
        {
            RE4Kit.Box(bx, bs, bw, bd, 0.05f, RE4Buildings.RoofMat, y - 0.045f, 4f, false, false, ~RE4Kit.Side.Top);
            foreach (var (px, ps, pw, pd) in new[] { (bx - 0.1f, bs - 0.1f, bw + 0.2f, 0.45f), (bx - 0.1f, bs + bd - 0.35f, bw + 0.2f, 0.45f),
                                                     (bx - 0.1f, bs + 0.35f, 0.45f, bd - 0.7f), (bx + bw - 0.35f, bs + 0.35f, 0.45f, bd - 0.7f) })
            {
                Outside(px, ps, pw, pd, 0.6f, RE4Buildings.Stone, y);
                RE4Kit.Box(px, ps, pw, pd, 1.1f, RE4Buildings.Stone, y - 0.5f, 1.5f, false, false, RE4Kit.Side.None, 0.04f);
            }
        }
        void Mast(float mx, float ms, float y, float tall)
        {
            Vector3 a = P(mx, ms, y), b = a + Vector3.up * tall;
            RE4Kit.Tube(a, b, 0.22f, steel, 8, true, false, 0.05f);
            foreach (float t in new[] { 0.35f, 0.6f, 0.8f }) RE4Kit.Tube(Vector3.Lerp(a, b, t) - Vector3.right * 0.9f, Vector3.Lerp(a, b, t) + Vector3.right * 0.9f, 0.05f, steel, 5, true, false);
            RE4Kit.Ball(b, 0.3f, RedLamp, 8, false);
        }
        float cx = x + w * 0.5f, cs = s + d * 0.5f;
        switch (style)
        {
            case Style.Stepped:
            {
                Block(x, s, w, d, 0f, h * 0.55f, m);
                Block(x + 2.5f, s + 2.5f, w - 5f, d - 5f, h * 0.55f, h * 0.27f, m);
                Block(x + 5f, s + 5f, w - 10f, d - 10f, h * 0.82f, h * 0.18f, m);
                foreach (float a in new[] { x + 0.6f, x + w * 0.5f - 0.3f, x + w - 1.2f })      // ribs up the street sides
                    foreach (float b in new[] { s - 0.3f, s + d }) RE4Kit.Box(a, b, 0.6f, 0.3f, h * 0.55f, RE4Buildings.Stone, 0f, 1.5f, false, false);
                Mast(x + 6.2f, s + 6.2f, h, 16f);
                Rooftops.Add(P(cx + 1.5f, cs + 1.5f, h));
                break;
            }
            case Style.Slab:
            {
                Block(x, s, w, d, 0f, h, m);
                bool alongX = w > d;
                for (float a = 1.4f; a < (alongX ? w : d) - 1f; a += 3f)                          // fins the whole way up
                    foreach (float side in new[] { -0.45f, alongX ? d : w })
                        if (alongX) RE4Kit.Box(x + a, s + side, 0.25f, 0.45f, h + 1.4f, RE4Buildings.Stone, 0f, 1.5f, false, false);
                        else RE4Kit.Box(x + side, s + a, 0.45f, 0.25f, h + 1.4f, RE4Buildings.Stone, 0f, 1.5f, false, false);
                Helipad(cx, cs, h);
                StairHeadOut(x + 1f, s + 1f, h);
                Rooftops.Add(P(cx, cs, h + 0.1f));
                break;
            }
            case Style.Octagon:
            {
                float r = w * 0.5f / Mathf.Cos(Mathf.PI / 8f);
                var ring = new Vector2[8];
                for (int k = 0; k < 8; k++) { float a = (k + 0.5f) * Mathf.PI / 4f; ring[k] = V2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }
                Vector3 foot = P(cx, cs), top = P(cx, cs, h);
                var go = RE4Kit.SolidPrism(foot, top, Vector3.right, Vector3.forward, m, ring);
                go.name = "Skyscraper";
                go.AddComponent<NoGrapple>();
                for (int k = 0; k < 8; k++)
                {
                    Vector2 p = ring[k], q = ring[(k + 1) % 8];
                    Vector3 a = new Vector3(p.x, 0f, p.y), b = new Vector3(q.x, 0f, q.y), n = (a + b).normalized;
                    for (float y = 0f; y < h - 0.1f; y += 48f)
                    {
                        float y1 = Mathf.Min(h, y + 48f);
                        RE4Kit.Quad(foot + a + Vector3.up * y, foot + a + Vector3.up * y1, foot + b + Vector3.up * y1, foot + b + Vector3.up * y, n, m, 12f, false);
                    }
                    RE4Kit.Beam(foot + a, foot + a + Vector3.up * (h + 0.7f), 0.5f, 0.5f, RE4Buildings.Stone, 1.5f, false, false);
                    RE4Kit.Beam(top + a + Vector3.up * 0.35f, top + b + Vector3.up * 0.35f, 0.4f, 0.8f, RE4Buildings.Stone, 1.5f, false, false);
                    RE4Kit.Solid(top + (a + b) * 0.5f + Vector3.up * 0.3f, new Vector3(0.4f, 0.6f, (b - a).magnitude), Quaternion.LookRotation(b - a), RE4Buildings.Stone).AddComponent<NoGrapple>();
                }
                RE4Kit.Prism(top - Vector3.up * 0.05f, top + Vector3.up * 0.004f, Vector3.right, Vector3.forward, RE4Buildings.RoofMat, 4f, false, ring);
                // A drum in the middle, and the mast on it
                Outside(cx - 2.6f, cs - 2.6f, 5.2f, 5.2f, 3.4f, unit, h);
                RE4Kit.Tube(top, top + Vector3.up * 3.4f, 3f, unit, 16, true, false);
                RE4Kit.Tube(top + Vector3.up * 3f, top + Vector3.up * 3.2f, 3.15f, steel, 16, true, false);
                Mast(cx, cs, h + 3.4f, 14f);
                Rooftops.Add(P(cx + 5.6f, cs, h));
                break;
            }
            case Style.Twin:
            {
                const float each = 14f;
                Block(x, s, each, d, 0f, h, m);
                Block(x + w - each, s, each, d, 0f, h, m);
                foreach (float y in new[] { h * 0.45f, h * 0.76f })                               // bridges between them
                {
                    Outside(x + each, s + d * 0.5f - 2f, w - 2f * each, 4f, 0.5f, steel, y);
                    RE4Kit.Box(x + each, s + d * 0.5f - 2f, w - 2f * each, 4f, 0.5f, steel, y, 1.5f, false, false);
                    foreach (float o in new[] { -2f, 1.9f })
                    {
                        RE4Kit.Box(x + each, s + d * 0.5f + o, w - 2f * each, 0.1f, 0.1f, steel, y + 1.5f, 1.5f, false, false);
                        for (float a = 0f; a < w - 2f * each - 0.5f; a += 2f)
                            RE4Kit.Tube(P(x + each + a, s + d * 0.5f + o + 0.05f, y + 0.5f), P(x + each + a + 2f, s + d * 0.5f + o + 0.05f, y + 1.5f), 0.05f, steel, 5, false, false);
                    }
                }
                StairHeadOut(x + 1f, s + 1f, h);
                Helipad(x + w - each * 0.5f, cs, h);
                Rooftops.Add(P(x + w - each * 0.5f, cs, h + 0.1f));
                Rooftops.Add(P(x + each * 0.5f, cs + 2f, h));
                break;
            }
            default:
            {
                Block(x, s, w, d, 0f, h, m);
                // Raised beds with trees, a pergola and a pond somebody kept
                foreach (var (bx, bs, bw, bd) in new[] { (1.2f, 1.2f, w * 0.4f, 3.2f), (w * 0.55f, 1.2f, w * 0.35f, 3.2f), (1.2f, d - 4.4f, w * 0.5f, 3.2f) })
                {
                    Outside(x + bx, s + bs, bw, bd, 0.55f, RE4Buildings.Stone, h);
                    RE4Kit.Box(x + bx, s + bs, bw, bd, 0.55f, RE4Buildings.Stone, h, 1.5f, false, false, RE4Kit.Side.None, 0.04f);
                    for (float a = 0.8f; a < bw - 0.4f; a += 1.5f)
                    {
                        float k = RE4Streets.Hash(Mathf.RoundToInt(a * 10f), i, 811), tall = 1.6f + 1.8f * k;
                        Vector3 o = P(x + bx + a, s + bs + bd * (0.3f + 0.4f * k), h + 0.5f);
                        RE4Kit.Tube(o, o + Vector3.up * tall, 0.09f, frameWood, 6, false, false, 0.05f);
                        for (int b = 0; b < 3; b++)
                            RE4Kit.Blob(o + Vector3.up * (tall + 0.25f * b) + Quaternion.Euler(0f, 120f * b + 90f * k, 0f) * Vector3.forward * 0.45f, new Vector3(1.6f, 1.1f, 1.5f), RE4Buildings.Leaves, 8, false);
                    }
                }
                for (float a = 0f; a < 5f; a += 1.6f)
                    foreach (float b in new[] { 0f, 3f }) RE4Kit.Box(x + w - 7.5f + a, s + d - 6f + b, 0.14f, 0.14f, 2.6f, frameWood, h, 1.5f, false, false);
                for (float a = -0.2f; a < 5.2f; a += 0.5f) RE4Kit.Box(x + w - 7.5f + a, s + d - 6.3f, 0.09f, 3.8f, 0.14f, frameWood, h + 2.6f, 1.5f, false, false);
                RE4Kit.Box(x + w * 0.5f - 0.5f, s + d * 0.42f, 4.4f, 2.6f, 0.16f, RE4Buildings.Stone, h, 1.5f, false, false, RE4Kit.Side.None, 0.03f);
                RE4Kit.Box(x + w * 0.5f - 0.3f, s + d * 0.42f + 0.2f, 4f, 2.2f, 0.01f, glass, h + 0.16f, 1.5f, false, false);
                Rooftops.Add(P(x + 4f, cs + 0.5f, h));
                break;
            }
        }
    }

    static Material redLamp;
    static Material RedLamp => redLamp ? redLamp : redLamp = Glowing(new Color(0.5f, 0.06f, 0.05f), new Color(1f, 0.12f, 0.08f) * 4f, new Color(1f, 0.12f, 0.08f) * 1.2f);

    static void Helipad(float cx, float cs, float y)
    {
        Vector3 c = P(cx, cs, y);
        Outside(cx - 4.6f, cs - 4.6f, 9.2f, 9.2f, 0.1f, RE4Buildings.RoofMat, y);
        RE4Kit.Box(cx - 4.6f, cs - 4.6f, 9.2f, 9.2f, 0.1f, RE4Streets.Asphalt, y, 6f, false, false);
        for (int k = 0; k < 36; k++)
        {
            var q = Quaternion.Euler(0f, k * 10f, 0f);
            RE4Kit.Box(c + Vector3.up * 0.105f + q * Vector3.forward * 3.7f, new Vector3(0.66f, 0.008f, 0.22f), q, white, 1.5f, false);
        }
        foreach (float k in new[] { -1f, 1f }) RE4Kit.Box(cx + k * 1.1f - 0.2f, cs - 1.6f, 0.4f, 3.2f, 0.008f, white, y + 0.101f, 1.5f, false, false);
        RE4Kit.Box(cx - 1.1f, cs - 0.2f, 2.2f, 0.4f, 0.008f, white, y + 0.101f, 1.5f, false, false);
        foreach (float a in new[] { -4.4f, 4.4f })
            foreach (float b in new[] { -4.4f, 4.4f }) RE4Kit.Ball(P(cx + a, cs + b, y + 0.2f), 0.13f, RedLamp, 8, false);
    }

    static void StairHeadOut(float x, float s, float y)
    {
        Outside(x, s, 3f, 2.4f, 2.4f, mid2, y);
        RE4Kit.Box(x, s, 3f, 2.4f, 2.3f, mid2, y, RE4Buildings.BrickTile, false, false);
        RE4Kit.Box(x - 0.1f, s - 0.1f, 3.2f, 2.6f, 0.12f, RE4Buildings.Stone, y + 2.3f, 1.5f, false, false);
        RE4Kit.Box(x + 0.9f, s + 2.4f, 1.1f, 0.05f, 1.95f, rust, y, 1.5f, false, false);
    }

    /// <summary>
    /// Facades to fly close to, 12 m to the repeat, four storeys: 0 stone with deep windows, 1 bands of glass, 2 brick piers,
    /// 3 pale panels. <paramref name="glow"/> has the windows with a light on.
    /// </summary>
    static Texture2D ScraperFace(int kind, out Texture2D glow)
    {
        const int n = 512, floors = 4, fh = n / floors;
        int cols = kind == 1 ? 4 : kind == 3 ? 6 : 8, cw = n / cols;
        Color wall = kind == 0 ? new Color(0.4f, 0.37f, 0.33f) : kind == 1 ? new Color(0.2f, 0.23f, 0.26f) : kind == 2 ? new Color(0.33f, 0.2f, 0.16f) : new Color(0.52f, 0.52f, 0.5f);
        var px = new Color[n * n];
        var lit = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int cx = x / cw, cy = y / fh, lx = x % cw, ly = y % fh;
                bool win = kind == 1 ? ly > 34 && ly < 118 && lx > 2
                         : kind == 3 ? ly > 26 && ly < 112 && lx > 14 && lx < cw - 14
                         : ly > 30 && ly < 104 && lx > 15 && lx < cw - 15;
                bool frame = win && (kind != 1 && (lx < 18 || lx > cw - 19) || kind != 1 && Mathf.Abs(ly - 72) < 2 || kind != 1 && Mathf.Abs(lx - cw / 2) < 1.5f);
                float grime = RE4Streets.Fbm(x / (float)n, y / (float)n, 4, 5, 821 + kind);
                bool sill = !win && ly > 22 && ly <= 30 && kind != 1, joint = kind == 3 && (lx < 2 || ly < 2) || kind == 0 && (ly % 32 < 1);
                Color c = win ? frame ? wall * 0.45f : Color.Lerp(new Color(0.05f, 0.07f, 0.09f), new Color(0.16f, 0.21f, 0.26f), grime * ly / fh)
                              : wall * (0.72f + 0.55f * grime) * (sill ? 1.3f : joint ? 0.6f : 1f);
                c.a = 1f;
                px[y * n + x] = c;
                float on = RE4Streets.Hash(cx, cy, 831 + kind);
                lit[y * n + x] = win && !frame && on > 0.74f ? Color.white * (0.3f + 0.7f * (ly - 26) / 90f) * (on > 0.9f ? 1f : 0.45f) : Color.black;
            }
        glow = RE4Streets.Finish(lit, n, n);
        return RE4Streets.Finish(px, n, n);
    }

    /// <summary>The city floor from above: dark blocks between streets with lamps along them, one block of 60 m to the repeat.</summary>
    static Texture2D CityFloor(out Texture2D glow)
    {
        const int n = 256;
        var px = new Color[n * n];
        var lit = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool street = x < 34 || y < 34;
                float g = RE4Streets.Fbm(x / (float)n, y / (float)n, 5, 4, 841);
                float c = street ? 0.1f + 0.05f * g : 0.13f + 0.12f * g;
                px[y * n + x] = new Color(c, c, c * 1.03f);
                float lamp = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float at = 34f + 27f + k * 55f;
                    foreach (var (lx, ly) in new[] { (at, 5f), (5f, at), (at, 29f), (29f, at) })
                        lamp += Mathf.Exp(-((x - lx) * (x - lx) + (y - ly) * (y - ly)) / 60f);
                }
                lit[y * n + x] = Color.white * Mathf.Clamp01(lamp) * (street ? 1f : 0.35f);
            }
        glow = RE4Streets.Finish(lit, n, n);
        return RE4Streets.Finish(px, n, n);
    }
}
