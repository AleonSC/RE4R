using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How the Stormglass Spire looks: its materials, the glass skin and what hangs on it, the masts, the decks, and the
/// furniture and machinery of the rooms inside (their floors, walls and climbs are in RE4SpireInside).
/// </summary>
public static partial class RE4CityBlock
{
    static Material spPane, spWood, spBooks, spBrass, spCopper, spCeramic, spMoss, spSoil, spWater, spWarm, spWhite, spRed, spScreen, spStone, spCloth, spSteel, spRust, spWarn;
    /// <summary>What a room's moving parts hang from while its furniture is being made.</summary>
    static Transform roomParts;

    static void SpireLookMaterials()
    {
        Material Lit(float r, float g, float b, float gloss, float metal = 0f)
        {
            var m = Prims.Lit(new Color(r, g, b));
            RE4Streets.SetGloss(m, gloss);
            if (metal > 0f) m.SetFloat("_Metallic", metal);
            return m;
        }
        spPane = RE4Surfaces.Glow(PaneSheen(), Color.white);
        RE4Surfaces.Timed(spPane, "_Color", new Color(0.4f, 0.62f, 0.85f, 0.1f), new Color(0.5f, 0.74f, 0.9f, 0.42f));
        spWood = RE4Streets.Textured(RE4Surfaces.Planks(), new Color(0.5f, 0.32f, 0.21f), 0.35f);
        spBooks = RE4Streets.Textured(BookSpines(), Color.white, 0.2f);
        spBrass = Lit(0.62f, 0.47f, 0.2f, 0.72f, 0.45f);
        spCopper = Lit(0.62f, 0.33f, 0.2f, 0.7f, 0.45f);
        spSteel = Lit(0.4f, 0.43f, 0.46f, 0.6f, 0.4f);
        spWarn = Lit(0.72f, 0.5f, 0.08f, 0.45f);
        spRust = Lit(0.5f, 0.12f, 0.08f, 0.4f);
        spCeramic = Lit(0.8f, 0.78f, 0.72f, 0.85f);
        spMoss = RE4Streets.Textured(RE4Streets.Dirt.mainTexture, new Color(0.3f, 0.55f, 0.24f), 0.05f);
        spSoil = RE4Streets.Textured(RE4Streets.Dirt.mainTexture, new Color(0.42f, 0.32f, 0.24f), 0.05f);
        spStone = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.62f, 0.64f, 0.62f), 0.4f);
        spCloth = Lit(0.2f, 0.17f, 0.34f, 0.15f);
        spWater = Glowing(new Color(0.02f, 0.12f, 0.16f), new Color(0.02f, 0.1f, 0.13f), new Color(0.02f, 0.07f, 0.09f));
        RE4Streets.SetGloss(spWater, 0.96f);
        spWarm = Glowing(new Color(0.9f, 0.7f, 0.45f), new Color(1f, 0.68f, 0.36f) * 2.4f, new Color(1f, 0.7f, 0.4f) * 1.2f);
        spWhite = Glowing(new Color(0.8f, 0.86f, 0.9f), new Color(0.78f, 0.9f, 1f) * 2f, new Color(0.8f, 0.9f, 1f) * 1.1f);
        spRed = Glowing(new Color(0.5f, 0.05f, 0.04f), new Color(1f, 0.12f, 0.07f) * 4f, new Color(1f, 0.12f, 0.07f) * 1.4f);
        spScreen = Glowing(new Color(0.02f, 0.05f, 0.06f), Color.white * 1.5f, Color.white * 1.1f);
        spScreen.SetTexture("_EmissionMap", Readout());
        Sfx.SetSurface(Sfx.Surface.Metal, spSteel, spCopper, spBrass);
    }

    /// <summary>Light lying across glass: slanting bands, no two panes the same. 8 × 4 panes to the picture.</summary>
    static Texture2D PaneSheen()
    {
        const int n = 256, nx = 8, ny = 4;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int cx = x * nx / n, cy = y * ny / n;
                float u = x * nx / (float)n - cx, v = y * ny / (float)n - cy;
                float shift = RE4Streets.Hash(cx, cy, 731) * 0.7f, tone = 0.45f + 0.55f * RE4Streets.Hash(cx, cy, 733);
                float s = Mathf.Repeat((u + v * 1.5f) * 0.55f + shift, 1f);
                float band = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.36f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.58f, s)));
                float a = tone * (0.45f + 0.35f * v) + 0.4f * band * tone;
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        return RE4Streets.Finish(px, n, n, true);
    }

    /// <summary>A shelf of books, spine out: 2 m by 0.5 m.</summary>
    static Texture2D BookSpines()
    {
        const int w = 512, h = 128;
        var px = new Color[w * h];
        var cols = new[] { new Color(0.35f, 0.12f, 0.1f), new Color(0.12f, 0.2f, 0.27f), new Color(0.15f, 0.25f, 0.17f), new Color(0.42f, 0.32f, 0.18f),
                           new Color(0.24f, 0.17f, 0.3f), new Color(0.5f, 0.46f, 0.38f), new Color(0.18f, 0.15f, 0.14f) };
        int x = 0, k = 0;
        while (x < w)
        {
            int wide = Mathf.Min(w - x, 9 + (int)(RE4Streets.Hash(k, 1, 741) * 13f)), tall = (int)(h * (0.72f + 0.26f * RE4Streets.Hash(k, 2, 741)));
            Color c = cols[(int)(RE4Streets.Hash(k, 3, 741) * 6.99f)] * (0.75f + 0.5f * RE4Streets.Hash(k, 4, 741));
            bool gilt = RE4Streets.Hash(k, 5, 741) > 0.45f, gap = RE4Streets.Hash(k, 6, 741) > 0.93f;
            for (int i = 0; i < wide; i++)
                for (int y = 0; y < h; y++)
                {
                    float round = 1f - 0.55f * Mathf.Pow(Mathf.Abs((i + 0.5f) / wide * 2f - 1f), 3f);
                    bool line = gilt && (Mathf.Abs(y - tall * 0.82f) < 2f || Mathf.Abs(y - tall * 0.2f) < 2f);
                    Color p = gap || y > tall ? new Color(0.03f, 0.025f, 0.02f) : (line ? new Color(0.62f, 0.5f, 0.26f) : c) * round;
                    p.a = 1f;
                    px[y * w + x + i] = p;
                }
            x += wide;
            k++;
        }
        return RE4Streets.Finish(px, w, h);
    }

    /// <summary>An instrument screen: a trace, a grid and columns of figures too small to read.</summary>
    static Texture2D Readout()
    {
        const int n = 128;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                Color c = new Color(0.01f, 0.03f, 0.05f);
                if (x % 16 == 0 || y % 16 == 0) c = new Color(0.02f, 0.08f, 0.12f);
                float trace = 0.64f + 0.13f * Mathf.Sin(u * 19f) * Mathf.Sin(u * 7f + 1f) + 0.05f * Mathf.Sin(u * 61f);
                if (v > 0.42f && Mathf.Abs(v - trace) < 0.014f) c = new Color(0.45f, 0.85f, 1f);
                if (v > 0.06f && v < 0.36f && (y / 5) % 2 == 0 && RE4Streets.Hash(x / 3, y / 5, 751) > 0.45f && u % 0.34f < 0.27f) c = new Color(0.45f, 0.4f, 0.75f);
                if (v > 0.93f) c = new Color(0.3f, 0.28f, 0.6f);
                c.a = 1f;
                px[y * n + x] = c;
            }
        return RE4Streets.Finish(px, n, n);
    }

    // ------------------------------------------------------------------ The skin

    static readonly float[] paneU = { 0.8f, 2.4f, 4f, 5.6f, 7.2f, 8.8f }, paneH = { 2.6f, 5.6f, 8.6f };

    /// <summary>
    /// The glass round room k: clear panes set back between fins, crossed by rails, with a pearl band at every floor. Nothing
    /// stands out more than 8 cm, so it isn't in the way of the climbs.
    /// </summary>
    static void RoomSkin(int k)
    {
        SpireDoor(k, out int door, out float du);
        for (int side = 0; side < 4; side++)
        {
            var f = new Leg(side, 8f + k * LegRise);
            const float top = 11.45f, back = -0.06f;
            float from = side == 2 ? LiftB - 0.05f : 0f;                   // the east face hides the back of the lift
            void Pane(float u0, float u1, float h0, float h1)
            {
                Vector3 mid = f.At((u0 + u1) * 0.5f, back, (h0 + h1) * 0.5f);
                var uv = new Rect((u0 - 0.8f) / 12.8f + side * 0.375f, h0 / 11.45f + k * 0.25f, (u1 - u0) / 12.8f, (h1 - h0) / 11.45f);
                RE4Kit.Panel(mid, f.Out, u1 - u0, h1 - h0, spPane, false, uv);        // (seen from both sides)
            }
            if (side == door)
            {
                Pane(0f, du, 0f, top);
                Pane(du + SpDoorWide, 10f, 0f, top);
                Pane(du, du + SpDoorWide, SpDoorHigh, top);
                // Door frame, right through the wall, with light round it
                foreach (float u in new[] { du - 0.04f, du + SpDoorWide - 0.06f }) f.Draw(u, u + 0.1f, -SpWall - 0.02f, 0.07f, 0f, SpDoorHigh + 0.1f, spPearl, 0.015f);
                f.Draw(du - 0.04f, du + SpDoorWide + 0.04f, -SpWall - 0.02f, 0.07f, SpDoorHigh - 0.02f, SpDoorHigh + 0.12f, spPearl, 0.015f);
                foreach (float v in new[] { -SpWall - 0.035f, 0.07f })
                {
                    f.Draw(du + 0.02f, du + SpDoorWide - 0.02f, v, v + 0.015f, SpDoorHigh + 0.02f, SpDoorHigh + 0.07f, spEdge, 0f, false);
                    foreach (float u in new[] { du - 0.005f, du + SpDoorWide - 0.025f }) f.Draw(u, u + 0.03f, v, v + 0.015f, 0.1f, SpDoorHigh, spEdge, 0f, false);
                }
                f.Draw(du, du + SpDoorWide, -SpWall, 0.05f, 0f, 0.012f, spDark, 0f, false);
            }
            else Pane(from, 10f, 0f, top);
            if (side == 2) f.Draw(0f, from, -0.2f, back + 0.02f, 0f, top, spGlass, 0f, true, 12f);
            // Between one room's glass and the next, a dark band; and one at your feet
            f.Draw(from, 10f, -0.2f, back + 0.015f, 10.15f, top, spGlass, 0f, true, 12f);
            if (side != door) f.Draw(from, 10f, -0.2f, back + 0.015f, 0.1f, 0.62f, spGlass, 0f, true, 12f);
            else
            {
                f.Draw(from, du, -0.2f, back + 0.015f, 0.1f, 0.62f, spGlass, 0f, true, 12f);
                f.Draw(du + SpDoorWide, 10f, -0.2f, back + 0.015f, 0.1f, 0.62f, spGlass, 0f, true, 12f);
            }
            foreach (float h in new[] { 0.62f, 10.15f }) if (h > 1f || side != door) f.Draw(0f, 10f, -0.22f, 0.03f, h - 0.03f, h + 0.03f, spPearl);

            foreach (float u in paneU) f.Draw(u - 0.035f, u + 0.035f, -SpWall + 0.02f, 0.06f, side == door && (u == du || Mathf.Abs(u - du - SpDoorWide) < 0.01f) ? SpDoorHigh : 0.1f, top, spPearl, 0f, true);
            foreach (float h in paneH)
            {
                if (side == door && h < SpDoorHigh + 0.1f)
                {
                    f.Draw(0f, du, -0.22f, 0.03f, h - 0.04f, h + 0.04f, spPearl);
                    f.Draw(du + SpDoorWide, 10f, -0.22f, 0.03f, h - 0.04f, h + 0.04f, spPearl);
                }
                else f.Draw(0f, 10f, -0.22f, 0.03f, h - 0.04f, h + 0.04f, spPearl);
            }
            // Corner post, foot and head
            f.Draw(-0.03f, 0.22f, -0.22f, 0.03f, 0f, top, spPearl, 0.02f);
            f.Draw(9.78f, 10.03f, -0.22f, 0.03f, 0f, top, spPearl, 0.02f);
            if (side == door) { f.Draw(0f, du, -SpWall, 0.02f, 0f, 0.1f, spDark); f.Draw(du + SpDoorWide, 10f, -SpWall, 0.02f, 0f, 0.1f, spDark); }
            else f.Draw(0f, 10f, -SpWall, 0.02f, 0f, 0.1f, spDark);
            f.Draw(-0.035f, 10.035f, -SpWall, 0.035f, top, 12f, spPearl);
            f.Draw(0.1f, 9.9f, 0.03f, 0.045f, top + 0.12f, top + 0.2f, spDark, 0f, false);
            // Blades over the top panes, for shade
            for (int i = 0; i < 4; i++) f.Draw(0.25f, 9.75f, 0.005f, 0.075f, 9.1f + i * 0.55f, 9.13f + i * 0.55f, spSteel, 0f, false);
        }
    }

    /// <summary>
    /// The lift shaft where it passes through a room (or the lobby), in glass, from y0 to y1; <paramref name="door"/> leaves the way
    /// into the car open on the west side.
    /// </summary>
    static void ShaftGlass(float y0, float y1, bool door)
    {
        const float t = 0.14f, wide = 2f, high = 2.7f;
        const float x = ShaftX - t, s = SpireS0 + SpWall, s1 = ShaftS + ShaftSize, east = SpireX1 - SpWall, d0 = ShaftS + (ShaftSize - wide) * 0.5f, d1 = d0 + wide;
        void Hard(float bx, float bs, float bw, float bd, float y, float h)
        {
            var go = Solid(bx, bs, bw, bd, h, spClear, y);
            go.AddComponent<NoGrapple>();
        }
        void Sheet(bool west, float a0, float a1, float h0, float h1)
        {
            Vector3 mid = west ? P(x + t * 0.5f, (a0 + a1) * 0.5f, (h0 + h1) * 0.5f) : P((a0 + a1) * 0.5f, s1 + t * 0.5f, (h0 + h1) * 0.5f);
            RE4Kit.Panel(mid, west ? Vector3.left : Vector3.back, a1 - a0, h1 - h0, spClear);
        }
        void Post(float px, float ps, float w, float d, float h0, float h1) => RE4Kit.Box(px, ps, w, d, h1 - h0, spPearl, h0, 1.5f, false, true);
        if (door)
        {
            Hard(x, s, t, d0 - s, y0, y1 - y0);
            Hard(x, d1, t, s1 + t - d1, y0, y1 - y0);
            Hard(x, d0, t, wide, y0 + high, y1 - y0 - high);
            Sheet(true, s, d0, y0, y1);
            Sheet(true, d1, s1 + t, y0, y1);
            Sheet(true, d0, d1, y0 + high, y1);
            Post(x - 0.02f, d0 - 0.07f, t + 0.04f, 0.09f, y0, y0 + high + 0.1f);
            Post(x - 0.02f, d1 - 0.02f, t + 0.04f, 0.09f, y0, y0 + high + 0.1f);
            RE4Kit.Box(x - 0.02f, d0 - 0.07f, t + 0.04f, wide + 0.14f, 0.12f, spPearl, y0 + high);
            RE4Kit.Box(x - 0.035f, d0, 0.015f, wide, 0.05f, spEdge, y0 + high + 0.03f, 1.5f, false, false);
            foreach (float e in new[] { d0 - 0.055f, d1 + 0.005f }) RE4Kit.Box(x - 0.035f, e, 0.015f, 0.05f, high, spEdge, y0, 1.5f, false, false);
        }
        else
        {
            Hard(x, s, t, s1 + t - s, y0, y1 - y0);
            Sheet(true, s, s1 + t, y0, y1);
        }
        Hard(x + t, s1, east - x - t, t, y0, y1 - y0);
        Sheet(false, x + t, east, y0, y1);
        Post(x - 0.01f, s1 - 0.01f, t + 0.02f, t + 0.02f, y0, y1);
        for (float y = y0 + 2.9f; y < y1 - 0.5f; y += 2.9f)
        {
            RE4Kit.Box(x + 0.02f, s, t - 0.04f, s1 - s, 0.07f, spPearl, y);
            RE4Kit.Box(x + t, s1 + 0.02f, east - x - t, t - 0.04f, 0.07f, spPearl, y);
        }
        Post(x + 0.02f, s, t - 0.04f, 0.06f, y0, y1);
        Post(east - 0.06f, s1 + 0.02f, 0.06f, t - 0.04f, y0, y1);
        Post(65.55f, s1 + 0.03f, 0.05f, t - 0.06f, y0, y1);
        // The car's rails, and a light every few metres up the back
        foreach (float rs in new[] { ShaftS + 0.35f, s1 - 0.4f }) RE4Kit.Box(ShaftX + ShaftSize + 0.06f, rs, 0.12f, 0.06f, y1 - y0, spSteel, y0, 1.5f, false, false);
        for (float y = y0 + 1f; y < y1; y += 2f) RE4Kit.Box(ShaftX + ShaftSize + 0.07f, ShaftS + 0.41f, 0.08f, ShaftSize - 0.81f, 0.06f, spDark, y, 1.5f, false, false);
        for (float y = y0 + 2f; y < y1; y += 4f) RE4Kit.Box(ShaftX + ShaftSize + 0.05f, ShaftS + 1.2f, 0.02f, 1f, 0.08f, spEdge, y, 1.5f, false, false);
    }
    // ------------------------------------------------------------------ Bits and pieces

    /// <summary>A bushy plant in a heap of leaves, <paramref name="size"/> across.</summary>
    static void Bush(Vector3 at, float size, int seed, int lumps = 4)
    {
        for (int i = 0; i < lumps; i++)
        {
            float a = i * 2.4f + seed, r = i == 0 ? 0f : size * 0.3f, k = 0.75f + 0.5f * RE4Streets.Hash(seed, i, 761);
            RE4Kit.Blob(at + new Vector3(Mathf.Cos(a) * r, size * (0.28f + 0.2f * RE4Streets.Hash(seed, i, 763)), Mathf.Sin(a) * r),
                        new Vector3(size * 0.62f * k, size * 0.6f * k, size * 0.62f * k), RE4Buildings.Leaves, 7, true, Quaternion.Euler(20f * i, 70f * i, 0f), 0.7f);
        }
    }

    /// <summary>A few long leaves arching out of one spot.</summary>
    static void Fronds(Vector3 at, float len, int n, int seed)
    {
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.6f * RE4Streets.Hash(seed, i, 765)) * 360f / n, l = len * (0.7f + 0.5f * RE4Streets.Hash(seed, i, 767));
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Vector3 p = at + d * l * 0.35f + Vector3.up * l * 0.62f, q = at + d * l * 0.8f + Vector3.up * l * 0.5f;
            RE4Kit.Beam(at, p, 0.05f, 0.012f, RE4Buildings.Leaves, 0.6f, false, false);
            RE4Kit.Beam(p, q, 0.075f, 0.012f, RE4Buildings.Leaves, 0.6f, false, false);
        }
    }

    /// <summary>Something trailing down from <paramref name="at"/>.</summary>
    static void Trailer(Vector3 at, float len, int seed)
    {
        Vector3 end = at + new Vector3(0.12f * (RE4Streets.Hash(seed, 1, 769) - 0.5f), -len, 0.12f * (RE4Streets.Hash(seed, 2, 769) - 0.5f));
        RE4Kit.Tube(at, end, 0.012f, RE4Buildings.Leaves, 4, false, false);
        int n = Mathf.CeilToInt(len / 0.28f);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = Vector3.Lerp(at, end, (i + 0.5f) / n);
            float a = RE4Streets.Hash(seed, i, 771) * 360f, w = 0.16f + 0.1f * RE4Streets.Hash(seed, i, 773);
            RE4Kit.Box(p, new Vector3(w * 1.5f, 0.012f, w), Quaternion.Euler(28f, a, 14f), RE4Buildings.Leaves, 0.6f, false);
        }
    }

    /// <summary>A screen in a slim case, facing <paramref name="to"/>.</summary>
    static void Screen(Vector3 at, Vector3 to, float w, float h)
    {
        var q = Quaternion.LookRotation(to);
        RE4Kit.Box(at, new Vector3(w + 0.06f, h + 0.06f, 0.05f), q, spDark, 1f, false, RE4Kit.Side.None, 0.01f);
        RE4Kit.Panel(at + to.normalized * 0.027f, to.normalized, w, h, spScreen, false, null, q * Vector3.up);
    }

    /// <summary>A round table and its stools (solid).</summary>
    static void Table(Vector3 at, float r, int stools, Material top)
    {
        RE4Kit.Tube(at, at + Vector3.up * 0.03f, r * 0.6f, spDark, 14);
        RE4Kit.Tube(at, at + Vector3.up * 0.72f, 0.05f, spSteel, 8);
        RE4Kit.Tube(at + Vector3.up * 0.72f, at + Vector3.up * 0.77f, r, top, 20);
        RE4Kit.Tube(at + Vector3.up * 0.735f, at + Vector3.up * 0.755f, r + 0.012f, spPearl, 20, true, false);
        RE4Kit.Solid(at + Vector3.up * 0.385f, new Vector3(r * 1.5f, 0.77f, r * 1.5f), Quaternion.identity, top);
        for (int i = 0; i < stools; i++)
        {
            Vector3 p = at + Quaternion.Euler(0f, 360f * i / stools + 30f, 0f) * Vector3.forward * (r + 0.42f);
            RE4Kit.Tube(p, p + Vector3.up * 0.42f, 0.03f, spSteel, 6);
            RE4Kit.Tube(p, p + Vector3.up * 0.02f, 0.16f, spSteel, 10);
            RE4Kit.Lathe(p + Vector3.up * 0.41f, Vector3.up, spCloth, 12, true, true, 1f, V2(0f, 0f), V2(0.19f, 0.01f), V2(0.2f, 0.05f), V2(0.15f, 0.085f), V2(0f, 0.09f));
        }
    }

    /// <summary>A lamp on a cord.</summary>
    static void Pendant(Vector3 from, float drop, Material shade, Material glow, float r = 0.22f)
    {
        Vector3 p = from + Vector3.down * drop;
        RE4Kit.Tube(p, from, 0.01f, spDark, 4, false, false);
        RE4Kit.Lathe(p, Vector3.down, shade, 14, true, false, 1f, V2(0.03f, 0f), V2(r * 0.55f, 0.05f), V2(r, r * 0.75f), V2(r * 0.94f, r * 0.75f), V2(r * 0.5f, 0.07f));
        RE4Kit.Ball(p + Vector3.down * r * 0.5f, r * 0.42f, glow, 9, false);
    }

    /// <summary>A crate with straps, solid.</summary>
    static void SpireCrate(Bay r, float a, float b, float h, float w, float tall, Material m)
    {
        r.Block(a, a + w, b, b + w, h, h + tall, m, 0.03f);
        foreach (float t in new[] { 0.2f, 0.72f }) r.Draw(a + w * t, a + w * t + 0.07f, b - 0.008f, b + w + 0.008f, h, h + tall + 0.008f, spDark);
        r.Draw(a - 0.006f, a + w + 0.006f, b - 0.006f, b + w + 0.006f, h + tall * 0.42f, h + tall * 0.46f, spEdge);
    }

    // ------------------------------------------------------------------ The rooms' furniture

    /// <summary>1: a garden up through the whole height, beds, a small tree, vines from everything, and water running down a rill.</summary>
    static void DressGarden(Bay r)
    {
        // Earth and growth on the planters you climb (cleared where you land)
        void Bed(float a0, float a1, float b0, float b1, float h, int seed)
        {
            r.Draw(a0, a1, b0, b1, h, h + 0.02f, spSoil);
            for (int i = 0; i < 5; i++)
            {
                float t = (i + 0.5f) / 5f;
                bool along = a1 - a0 > b1 - b0;
                Vector3 p = r.At(along ? Mathf.Lerp(a0, a1, t) : (a0 + a1) * 0.5f, along ? (b0 + b1) * 0.5f : Mathf.Lerp(b0, b1, t), h);
                if ((i & 1) == 0) Bush(p, 0.42f, seed + i, 3); else Fronds(p, 0.6f, 7, seed + i);
            }
        }
        Bed(0.36f, 0.72f, 4.5f, 6.4f, 1.95f, 11);
        Bed(0.36f, 0.66f, 7.5f, 9.6f, 3.9f, 21);
        Bed(6.0f, 8.5f, 5.05f, 5.35f, 6.9f, 31);
        for (int i = 0; i < 9; i++) Trailer(r.At(6.0f + i * 0.32f, 6.66f, 6.35f), 0.7f + 1.1f * RE4Streets.Hash(i, 1, 775), i);
        for (int i = 0; i < 6; i++) Trailer(r.At(5.86f + 0.02f * i, 5.1f + i * 0.28f, 6.4f), 0.5f + 0.9f * RE4Streets.Hash(i, 3, 775), 40 + i);
        foreach (var (a, b) in new[] { (6.0f, 5.1f), (8.5f, 5.1f), (6.0f, 6.5f), (8.5f, 6.5f) }) RE4Kit.Tube(r.At(a, b, 6.9f), r.At(a, b, LegRise - SpSlab), 0.018f, spSteel, 5, false);
        // Trellis behind the holds over the door
        for (float a = 1.2f; a < 7f; a += 0.55f) RE4Kit.Tube(r.At(a, 9.66f, 3.95f), r.At(a, 9.66f, 8.4f), 0.018f, spWood, 5, false);
        for (float h = 4.4f; h < 8.4f; h += 0.8f) RE4Kit.Tube(r.At(1.2f, 9.65f, h), r.At(6.7f, 9.65f, h), 0.014f, spWood, 5, false);
        for (int i = 0; i < 12; i++) Trailer(r.At(1.25f + i * 0.46f, 9.6f, 8.4f), 0.8f + 2.0f * RE4Streets.Hash(i, 5, 775), 60 + i);
        // A bed on the floor with a small tree, a rill round it
        r.Block(3.1f, 5.6f, 4.5f, 5.0f, 0f, 0.5f, spStone);
        r.Draw(3.2f, 5.5f, 4.6f, 4.9f, 0.5f, 0.52f, spSoil);
        for (int i = 0; i < 5; i++) Bush(r.At(3.45f + i * 0.45f, 4.75f, 0.48f), 0.55f, 81 + i, 3);
        r.Block(8.3f, 9.6f, 4.35f, 5.5f, 0f, 0.42f, spStone);      // (low enough to step over, not vault: the lift's behind it)
        r.Draw(8.4f, 9.5f, 4.45f, 5.4f, 0.42f, 0.44f, spSoil);
        Vector3 root = r.At(8.95f, 4.9f, 0.37f);
        RE4Kit.Pipe(0.07f, spWood, 7, true, root, root + new Vector3(0.1f, 0.9f, 0.05f), root + new Vector3(-0.05f, 1.7f, 0.1f), root + new Vector3(0.12f, 2.5f, -0.05f));
        for (int i = 0; i < 9; i++)
        {
            float t = i * 2.4f;
            RE4Kit.Blob(root + new Vector3(Mathf.Cos(t) * 0.42f, 2.3f + 0.11f * i, Mathf.Sin(t) * 0.42f), new Vector3(0.75f, 0.55f, 0.75f), RE4Buildings.Leaves, 8, true, Quaternion.Euler(0f, 50f * i, 12f), 0.7f);
        }
        for (int i = 0; i < 26; i++)
            RE4Kit.Beam(r.At(3f + 6.2f * RE4Streets.Hash(i, 1, 777), 6.7f + 2.2f * RE4Streets.Hash(i, 2, 777), 0.1f),
                        r.At(3f + 6.2f * RE4Streets.Hash(i, 1, 777) + 0.06f, 6.7f + 2.2f * RE4Streets.Hash(i, 2, 777), 0.28f + 0.16f * RE4Streets.Hash(i, 3, 777)), 0.03f, 0.01f, RE4Buildings.Leaves, 0.5f, false, false);
        r.Draw(2.72f, 2.84f, 4.5f, 9.6f, 0f, 0.03f, spWater);
        // Water down a pane of slate beside the lift
        r.Draw(3.9f, 5.5f, 0.32f, 0.42f, 0.35f, 9f, spDark);
        r.Draw(4.0f, 5.4f, 0.42f, 0.435f, 0.35f, 8.9f, spWater);
        for (int i = 0; i < 7; i++) r.Draw(4.05f + i * 0.2f, 4.08f + i * 0.2f, 0.436f, 0.442f, 0.4f, 8.8f, spClear);
        r.Block(3.8f, 5.6f, 0.32f, 1.0f, 0f, 0.3f, spStone);
        r.Draw(3.9f, 5.5f, 0.45f, 0.9f, 0.3f, 0.31f, spWater);
        for (int i = 0; i < 3; i++) Pendant(r.At(3.6f, 3.4f + i * 2.1f, LegRise - SpSlab), 2.2f + 0.7f * i, spBrass, spWarm);
    }

    /// <summary>2: books to the ceiling, a reading table, a globe, and maps on rollers.</summary>
    static void DressArchive(Bay r)
    {
        void Books(char wall, float p0, float p1, float high, float deep)
        {
            int n = Mathf.RoundToInt(high / 1.45f);
            const float set = 0.09f;
            for (int i = 0; i < n; i++)
            {
                float h0 = i == 0 ? 0.12f : high * i / n, h1 = high * (i + 1) / n - 0.07f, mid = (h0 + h1) * 0.5f;
                // Two rows to a bay, with a thin board between them
                foreach (var (y0, y1) in new[] { (h0, mid - 0.02f), (mid + 0.02f, h1) })
                {
                    float w = p1 - p0 - 0.12f, u = RE4Streets.Hash(i, (int)(y0 * 10f), 781);
                    Vector3 c = wall == 's' ? r.At((p0 + p1) * 0.5f, In1 - deep + set - 0.004f, (y0 + y1) * 0.5f) : r.At(In0 + deep - set + 0.004f, (p0 + p1) * 0.5f, (y0 + y1) * 0.5f);
                    RE4Kit.Panel(c, wall == 's' ? Vector3.forward : Vector3.right, w, y1 - y0, spBooks, false, new Rect(u, 0f, w / 2f, 1f));
                }
                if (wall == 's') r.Draw(p0, p1, In1 - deep + 0.04f, In1 - deep + 0.1f, mid - 0.02f, mid + 0.02f, spWood);
                else r.Draw(In0 + deep - 0.1f, In0 + deep - 0.04f, p0, p1, mid - 0.02f, mid + 0.02f, spWood);
            }
            // Uprights, and a brass rail along the front
            for (float p = p0 + 1.1f; p < p1 - 0.5f; p += 1.1f)
                if (wall == 's') r.Draw(p - 0.025f, p + 0.025f, In1 - deep + 0.03f, In1 - deep + 0.1f, 0f, high, spWood);
                else r.Draw(In0 + deep - 0.1f, In0 + deep - 0.03f, p - 0.025f, p + 0.025f, 0f, high, spWood);
        }
        Books('s', 2.3f, 5.6f, 4.4f, 1.2f);
        Books('w', 4.5f, In1, 5.8f, 1.2f);
        // More of them out of reach along the lift and under the landing, behind glass
        for (int i = 0; i < 4; i++)
        {
            float h = 0.25f + i * 0.62f;
            r.Draw(2.9f, 5.5f, 0.32f, 1.33f, h - 0.05f, h, spWood);
            RE4Kit.Panel(r.At(4.2f, 1.29f, h + 0.27f), Vector3.back, 2.5f, 0.52f, spBooks, false, new Rect(0.13f * i, 0f, 1.25f, 1f));
            RE4Kit.Panel(r.At(4.2f, 0.33f, h + 0.27f), Vector3.forward, 2.5f, 0.52f, spWood);
        }
        r.Solid(2.85f, 5.55f, 0.32f, 1.4f, 0f, 2.75f, spWood);
        r.Draw(2.85f, 5.55f, 0.32f, 1.37f, 2.68f, 2.75f, spWood, 0.01f);
        foreach (float a in new[] { 2.85f, 4.17f, 5.48f }) r.Draw(a, a + 0.07f, 0.32f, 1.37f, 0f, 2.7f, spWood);
        // Reading table, lamps, open books, chairs
        r.Block(2.6f, 4.9f, 4.7f, 5.8f, 0.68f, 0.76f, spWood);
        r.Solid(2.7f, 4.8f, 4.8f, 5.7f, 0f, 0.7f, spWood);
        foreach (float a in new[] { 2.75f, 4.65f }) r.Draw(a, a + 0.1f, 4.85f, 5.65f, 0f, 0.68f, spWood);
        foreach (float a in new[] { 3.1f, 4.4f })
        {
            RE4Kit.Tube(r.At(a, 5.25f, 0.76f), r.At(a, 5.25f, 1.12f), 0.02f, spBrass, 7);
            RE4Kit.Lathe(r.At(a, 5.25f, 1.22f), Vector3.down, spTeal, 12, true, false, 1f, V2(0.02f, 0f), V2(0.13f, 0.04f), V2(0.17f, 0.13f), V2(0.15f, 0.13f), V2(0.05f, 0.05f));
            RE4Kit.Ball(r.At(a, 5.25f, 1.12f), 0.055f, spWarm, 8, false);
        }
        for (int i = 0; i < 5; i++)
            RE4Kit.Box(r.At(2.95f + i * 0.4f, 5.0f + 0.4f * (i & 1), 0.79f), new Vector3(0.24f, 0.05f, 0.31f), Quaternion.Euler(0f, 23f * i, 0f), i % 3 == 0 ? spCloth : i % 3 == 1 ? spCeramic : spWood, 0.6f, false, RE4Kit.Side.None, 0.01f);
        foreach (var (a, b, y) in new[] { (3.1f, 4.35f, 0f), (4.3f, 4.3f, 12f), (3.7f, 6.2f, 180f) })
        {
            var q = Quaternion.Euler(0f, y, 0f);
            Vector3 p = r.At(a, b, 0f);
            RE4Kit.Box(p + Vector3.up * 0.44f, new Vector3(0.42f, 0.06f, 0.42f), q, spCloth, 1f, false, RE4Kit.Side.None, 0.02f);
            RE4Kit.Box(p + q * new Vector3(0f, 0.72f, 0.2f), new Vector3(0.42f, 0.5f, 0.04f), q, spWood, 1f, false, RE4Kit.Side.None, 0.01f);
            foreach (float x in new[] { -0.18f, 0.18f }) foreach (float z in new[] { -0.18f, 0.18f }) RE4Kit.Tube(p + q * new Vector3(x, 0f, z), p + q * new Vector3(x, 0.43f, z), 0.018f, spWood, 5, false);
        }
        // Globe in a brass ring
        Vector3 g = r.At(8.9f, 4.95f, 0f);
        r.Solid(8.5f, 9.3f, 4.55f, 5.35f, 0f, 1.3f, spWood);
        RE4Kit.Lathe(g, Vector3.up, spWood, 12, false, true, 1f, V2(0.32f, 0f), V2(0.32f, 0.05f), V2(0.06f, 0.12f), V2(0.05f, 0.5f), V2(0.1f, 0.56f));
        RE4Kit.Ball(g + Vector3.up * 1.0f, 0.36f, spTeal, 18);
        for (int i = 0; i < 24; i++)
        {
            float t0 = i * 15f, t1 = t0 + 15f;
            Vector3 q(float t) => g + Vector3.up * 1.0f + Quaternion.Euler(0f, 30f, 0f) * new Vector3(Mathf.Cos(t * Mathf.Deg2Rad), Mathf.Sin(t * Mathf.Deg2Rad), 0f) * 0.42f;
            RE4Kit.Tube(q(t0), q(t1), 0.018f, spBrass, 5, false);
        }
        foreach (var (y, e, s) in new[] { (30f, 20f, 0.36f), (130f, 5f, 0.42f), (215f, 28f, 0.3f), (300f, -22f, 0.34f) })
            RE4Kit.Blob(g + Vector3.up * 1.0f + Quaternion.Euler(e, y, 0f) * Vector3.forward * 0.335f, new Vector3(s, s * 0.7f, 0.07f), spBrass, 8, false, Quaternion.Euler(e, y, 0f));
        // The ladder's rail, and the rest of it below the bracket
        r.Draw(0.35f, 2.55f, 2.44f, 2.52f, Landing - 0.62f, Landing - 0.55f, spBrass);
        for (int i = 0; i < 4; i++) Pendant(r.At(3.2f + (i & 1) * 1.6f, 3.2f + i * 1.7f, LegRise - SpSlab), 3f + 1.1f * (i % 3), spTeal, spWarm, 0.26f);
    }

    /// <summary>3: a big standing engine, its flywheel turning, pipes everywhere, gauges, and a duct along the wall.</summary>
    static void DressEngine(Bay r)
    {
        // Engine: cylinders down both sides of the block, a walkway of pearl down the middle that you climb onto
        for (int i = 0; i < 4; i++)
        {
            float b = 4.95f + i * 0.9f;
            foreach (float a in new[] { 0.76f, 2.92f })
            {
                float o = a < 1f ? -0.06f : 0.12f;
                RE4Kit.Lathe(r.At(a + o, b, 0.35f), Vector3.up, spSteel, 14, false, true, 1f, V2(0.3f, 0f), V2(0.3f, 0.25f), V2(0.34f, 0.27f), V2(0.34f, 0.33f), V2(0.28f, 0.35f), V2(0.28f, 0.7f),
                             V2(0.33f, 0.72f), V2(0.33f, 0.78f), V2(0.28f, 0.8f), V2(0.28f, 1.1f), V2(0.33f, 1.12f), V2(0.33f, 1.24f), V2(0.12f, 1.34f), V2(0f, 1.34f));
                RE4Kit.Tube(r.At(a + o, b, 1.65f), r.At(a + o, b, 1.72f), 0.06f, spWarm, 8, true, false);
            }
        }
        for (int i = 0; i < 8; i++) r.Draw(0.5f + (i & 1) * 2.4f, 0.8f + (i & 1) * 2.4f, 4.7f + (i / 2) * 0.9f, 4.8f + (i / 2) * 0.9f, 2.05f, 2.056f, spEdge);
        RE4Kit.Pipe(0.09f, spCopper, 10, true, r.At(0.5f, 8.0f, 1.2f), r.At(0.5f, 8.7f, 1.2f), r.At(0.5f, 8.7f, 5.4f), r.At(0.5f, 6.0f, 5.4f), r.At(0.5f, 6.0f, 9.0f), r.At(0.5f, 9.4f, 9.0f));
        RE4Kit.Pipe(0.14f, spSteel, 10, true, r.At(0.6f, 9.35f, 0f), r.At(0.6f, 9.35f, 7.2f), r.At(4.2f, 9.35f, 7.2f), r.At(4.2f, 9.35f, 11.6f));
        RE4Kit.Pipe(0.06f, spCopper, 8, true, r.At(0.9f, 9.45f, 0f), r.At(0.9f, 9.45f, 6.6f), r.At(6.8f, 9.45f, 6.6f), r.At(6.8f, 9.45f, 3.2f), r.At(9.4f, 9.45f, 3.2f));
        r.Solid(0.36f, 1.0f, 9.1f, 9.66f, 0f, 7.2f, spSteel);
        // Flanges, valves and gauges
        foreach (var (a, b, h) in new[] { (0.6f, 9.35f, 1.4f), (0.6f, 9.35f, 4.6f), (4.2f, 9.35f, 8.6f), (4.2f, 9.35f, 10.6f) })
            RE4Kit.Tube(r.At(a, b, h), r.At(a, b, h + 0.12f), 0.2f, spDark, 12);
        void Valve(Vector3 c, Vector3 axis, float s)
        {
            var q = Quaternion.LookRotation(axis);
            RE4Kit.Tube(c - axis * 0.2f, c, 0.025f, spSteel, 6);
            for (int i = 0; i < 12; i++)
                RE4Kit.Tube(c + q * new Vector3(Mathf.Cos(i * 0.5236f), Mathf.Sin(i * 0.5236f), 0f) * s, c + q * new Vector3(Mathf.Cos(i * 0.5236f + 0.5236f), Mathf.Sin(i * 0.5236f + 0.5236f), 0f) * s, 0.018f, spRust, 5, false);
            foreach (float k in new[] { 0f, 60f, 120f }) { Vector3 d = q * Quaternion.Euler(0f, 0f, k) * Vector3.right * s; RE4Kit.Tube(c - d, c + d, 0.012f, spRust, 4, false); }
        }
        Valve(r.At(0.6f, 9.05f, 2.4f), Vector3.forward, 0.2f);
        Valve(r.At(6.8f, 9.25f, 4.6f), Vector3.forward, 0.16f);
        Valve(r.At(0.78f, 8.7f, 3.4f), Vector3.right, 0.17f);
        for (int i = 0; i < 5; i++)
        {
            Vector3 c = r.At(6.9f + (i % 3) * 0.42f, 9.58f, 1.5f + (i / 3) * 0.42f);
            RE4Kit.Tube(c, c + Vector3.forward * 0.07f, 0.16f, spBrass, 14, true, false);
            RE4Kit.Tube(c + Vector3.forward * 0.07f, c + Vector3.forward * 0.075f, 0.13f, spCeramic, 14, true, false);
            Vector3 hand = Quaternion.Euler(0f, 0f, 40f + i * 63f) * Vector3.up;
            RE4Kit.Beam(c + Vector3.forward * 0.08f - hand * 0.03f, c + Vector3.forward * 0.08f + hand * 0.1f, 0.012f, 0.004f, spDark, 1f, false, false);
        }
        r.Draw(6.6f, 8.2f, 9.62f, 9.67f, 1.2f, 2.2f, spTeal);
        // Plates on the floor, and a line you don't cross round the machinery
        for (float a = 0.45f; a < 9.6f; a += 1.3f) r.Draw(a, a + 0.025f, 4.3f, 9.68f, 0f, 0.004f, spDark);
        for (float b = 4.4f; b < 9.6f; b += 1.3f) r.Draw(0.32f, 9.68f, b, b + 0.025f, 0f, 0.004f, spDark);
        for (int i = 0; i < 14; i++) r.Draw(3.72f, 3.84f, 4.5f + i * 0.28f, 4.66f + i * 0.28f, 0.004f, 0.008f, spWarn);
        for (int i = 0; i < 12; i++) r.Draw(0.45f + i * 0.28f, 0.61f + i * 0.28f, 8.5f, 8.62f, 0.004f, 0.008f, spWarn);
        // Flywheel, in a pit rail
        var wheel = RE4Kit.Part("Flywheel", null, () =>
        {
            RE4Kit.Lathe(new Vector3(0f, -0.14f, 0f), Vector3.up, spSteel, 28, false, false, 1f, V2(1.0f, 0f), V2(1.25f, 0f), V2(1.25f, 0.28f), V2(1.0f, 0.28f), V2(1.0f, 0f));
            for (int i = 0; i < 6; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward;
                RE4Kit.Beam(d * 0.1f, d * 1.02f, 0.13f, 0.1f, spCopper, 1.5f, false, false);
            }
            RE4Kit.Tube(new Vector3(0f, -0.3f, 0f), new Vector3(0f, 0.3f, 0f), 0.17f, spBrass, 14);
        });
        wheel.position = r.At(4.75f, 3.55f - 0.12f, 1.42f);
        wheel.rotation = Quaternion.Euler(90f, 0f, 0f);
        wheel.gameObject.AddComponent<RE4Spin>().degreesPerSecond = 70f;
        wheel.SetParent(roomParts, true);
        r.Solid(3.5f, 5.72f, 3.25f, 3.65f, 0f, 2.7f, spSteel);
        foreach (float a in new[] { 3.46f, 5.62f }) r.Draw(a, a + 0.08f, 3.2f, 3.68f, 0f, 1.6f, spDark);
        r.Draw(3.46f, 5.7f, 3.2f, 3.68f, 0f, 0.14f, spDark);
        // Under the gantry, grating and hangers; and a duct with a grille
        foreach (var (a, b) in new[] { (3.75f, 4.75f), (5.45f, 4.75f), (3.75f, 6.35f), (5.45f, 6.35f) }) RE4Kit.Tube(r.At(a, b, 5.6f), r.At(a, b, LegRise - SpSlab), 0.02f, spSteel, 5, false);
        foreach (float a in new[] { 4.15f, 6.4f, 8.7f }) RE4Kit.Tube(r.At(a, 7.12f, 7.7f), r.At(a, 7.12f, LegRise - SpSlab), 0.016f, spDark, 5, false);
        r.Draw(9.1f, 9.66f, 4.4f, 9.6f, 5.2f, 5.9f, spSteel, 0.03f);
        for (float b = 4.9f; b < 9.4f; b += 1.1f) { r.Draw(9.08f, 9.68f, b, b + 0.06f, 5.18f, 5.92f, spDark); r.Draw(9.09f, 9.1f, b + 0.25f, b + 0.85f, 5.35f, 5.75f, spDark); }
        for (int i = 0; i < 3; i++) Pendant(r.At(3.3f + i * 2f, 8.2f, LegRise - SpSlab), 2.6f, spDark, spWarm, 0.28f);
    }

    /// <summary>4: the turbine in its casing, blades turning behind glass, coils round it, and dials on the wall.</summary>
    static void DressTurbine(Bay r)
    {
        const float a0 = 3.4f, b0 = 5.3f, b1 = 8.7f, cut = 0.75f, top = 8.9f, ca = 5.1f, cb = 7f;
        Vector3 c = r.At(ca, cb, 0f);
        void Shell(float h0, float h1, float half, Material m, bool shadow = true) =>
            RE4Kit.Prism(c + Vector3.up * h0, c + Vector3.up * h1, Vector3.right, Vector3.forward, m, 2f, shadow, Octagon(half, cut * half / 1.7f));
        Shell(0f, 1.2f, 1.7f, spTeal);
        Shell(5.2f, top - 0.12f, 1.7f, spTeal);
        Shell(top - 0.12f, top, 1.72f, spPearl);
        foreach (float h in new[] { 0f, 1.12f, 5.12f }) Shell(h, h + 0.16f, 1.73f, spPearl);
        // The window: corner posts, glass between, the rotor inside
        var o = Octagon(1.7f, cut);
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = c + new Vector3(o[i].x, 0f, o[i].y), q = c + new Vector3(o[(i + 1) & 7].x, 0f, o[(i + 1) & 7].y), n = ((p + q) * 0.5f - c).normalized;
            RE4Kit.Tube(p + Vector3.up * 1.2f, p + Vector3.up * 5.2f, 0.05f, spPearl, 7, false);
            RE4Kit.Panel((p + q) * 0.5f + Vector3.up * 3.2f, n, (q - p).magnitude, 4f, spClear);
        }
        r.Draw(a0 - 0.004f, a0 + 0.05f, b0 + cut, b1 - cut, 1.2f, 5.2f, spTeal);
        for (float h = 1.8f; h < 8.6f; h += 1.15f) if (h < 5.9f || h > 6.6f) r.Draw(a0 - 0.012f, a0 + 0.01f, b0 + cut + 0.25f, b1 - cut - 0.25f, h, h + 0.05f, spEdge);
        var rotor = RE4Kit.Part("Rotor", null, () =>
        {
            RE4Kit.Lathe(Vector3.zero, Vector3.up, spSteel, 16, true, false, 1f, V2(0f, 0f), V2(0.3f, 0.05f), V2(0.34f, 1f), V2(0.22f, 2.2f), V2(0.34f, 3.2f), V2(0.28f, 3.95f), V2(0f, 4f));
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 9; i++)
                {
                    var q = Quaternion.Euler(0f, i * 40f + j * 13f, 0f);
                    RE4Kit.Box(q * new Vector3(0f, 0.5f + j * 1f, 0.82f), new Vector3(0.3f, 0.025f, 1.0f), q * Quaternion.Euler(0f, 0f, 32f), j % 2 == 0 ? spCopper : spPearl, 1f, false);
                }
        });
        rotor.position = c + Vector3.up * 1.2f;
        rotor.gameObject.AddComponent<RE4Spin>().degreesPerSecond = 46f;
        rotor.SetParent(roomParts, true);
        r.Draw(ca - 0.9f, ca + 0.9f, cb - 0.9f, cb + 0.9f, 1.19f, 1.21f, spEdge);
        // On top: a grating with light under it, and a hatch
        RE4Kit.Tube(c + Vector3.up * top, c + Vector3.up * (top + 0.012f), 0.95f, spEdge, 24, true, false);
        for (int i = -4; i <= 4; i++) RE4Kit.Box(c + new Vector3(i * 0.2f, top + 0.02f, 0f), new Vector3(0.05f, 0.02f, 1.85f), Quaternion.identity, spDark, 1f, false);
        // Coils on the shell's shoulders, cables up to the ceiling
        for (int i = 0; i < 4; i++)
        {
            float t = 45f + i * 90f;
            Vector3 p = c + Quaternion.Euler(0f, t, 0f) * Vector3.forward * 1.92f;
            if (i == 2 || i == 3) p = c + Quaternion.Euler(0f, t, 0f) * Vector3.forward * 1.86f;
            RE4Kit.Tube(p, p + Vector3.up * 1.0f, 0.13f, spDark, 9);
            for (int j = 0; j < 6; j++) RE4Kit.Tube(p + Vector3.up * (0.12f + j * 0.14f), p + Vector3.up * (0.2f + j * 0.14f), 0.19f, spCopper, 12, true, false);
        }
        foreach (float a in new[] { 7.05f, 7.2f }) RE4Kit.Pipe(0.05f, spDark, 7, false, r.At(a, 5.6f, 0f), r.At(a, 5.6f, 3.4f), r.At(9.5f, 5.6f, 3.4f + (a - 7f)), r.At(9.5f, 5.6f, 11.6f));
        // The wall you run up: a ladder of light, and a padded floor under it
        for (float h = 1f; h < 5.2f; h += 1.05f) r.Draw(0.31f, 0.33f, 6.3f, 8.5f, h, h + 0.05f, spEdge);
        r.Draw(0.3f, 0.325f, 6.1f, 8.7f, 0.1f, 5.4f, spTeal);
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) r.Draw(0.55f + i * 0.88f, 1.38f + i * 0.88f, 6.35f + j * 1.01f, 7.31f + j * 1.01f, 0.1f, 0.14f, spCloth, 0.02f);
        // Control desk by the north wall
        r.Block(3.0f, 5.5f, 0.32f, 0.95f, 0f, 0.95f, spDark);
        r.Draw(2.95f, 5.55f, 0.3f, 1.0f, 0.95f, 1.0f, spPearl, 0.015f);
        for (int i = 0; i < 3; i++) Screen(r.At(3.45f + i * 0.8f, 0.5f, 1.4f), new Vector3(0f, 0.12f, -1f), 0.7f, 0.5f);
        for (int i = 0; i < 14; i++) r.Draw(3.15f + i * 0.16f, 3.22f + i * 0.16f, 0.78f, 0.85f, 1.0f, 1.02f, i % 4 == 1 ? spWarm : i % 3 == 0 ? spRed : spWhite);
        for (int i = 0; i < 2; i++) r.Draw(3.0f + i * 2.4f, 3.12f + i * 2.4f, 4.4f, 9.4f, LegRise - SpSlab - 0.06f, LegRise - SpSlab, spWhite);
    }

    /// <summary>5: rainwater from the roof, held in a pool and tanks; a stream falling into it, pipes and a pump.</summary>
    static void DressCistern(Bay r)
    {
        r.Draw(0.36f, 9.5f, 5.2f, 9.66f, 0.12f, 0.36f, spWater);
        r.Draw(0.36f, 9.5f, 4.94f, 5.21f, rimLight, rimLight + 0.02f, spEdge);
        for (int i = 0; i < 5; i++) r.Draw(1.0f + i * 1.9f, 1.3f + i * 1.9f, 5.21f, 5.225f, 0.2f, 0.3f, spWhite);
        // Tanks along the south wall, and one over the pump
        foreach (var (a, b, rad, h0, h1) in new[] { (3.5f, 8.95f, 0.62f, 0.1f, 4.2f), (5.0f, 8.95f, 0.62f, 0.1f, 5.0f), (6.5f, 8.95f, 0.62f, 0.1f, 3.6f) })
        {
            float len = h1 - h0;
            RE4Kit.Lathe(r.At(a, b, h0), Vector3.up, spPearl, 20, true, true, 1.5f, V2(rad, 0f), V2(rad, len - 0.3f), V2(rad * 0.8f, len - 0.08f), V2(0f, len));
            for (float h = 0.6f; h < len - 0.4f; h += 0.9f) RE4Kit.Tube(r.At(a, b, h0 + h), r.At(a, b, h0 + h + 0.06f), rad + 0.02f, spSteel, 20, true, false);
            r.Draw(a - 0.03f, a + 0.03f, b - rad - 0.03f, b - rad + 0.02f, h0 + 0.5f, h0 + (len - 0.8f) * 0.75f, spWater);
            r.Draw(a - 0.05f, a - 0.03f, b - rad - 0.035f, b - rad + 0.02f, h0 + 0.5f, h1 - 0.8f, spEdge);
            r.Solid(a - 0.5f, a + 0.5f, b - 0.5f, b + 0.6f, 0f, h1 - 0.15f, spPearl);
        }
        RE4Kit.Pipe(0.08f, spCopper, 9, true, r.At(3.5f, 9.0f, 4.1f), r.At(3.5f, 9.0f, 5.5f), r.At(6.5f, 9.0f, 5.5f), r.At(6.5f, 9.0f, 3.5f));
        RE4Kit.Tube(r.At(5.0f, 9.0f, 4.9f), r.At(5.0f, 9.0f, 5.5f), 0.08f, spCopper, 9, false);
        // The spout: a funnel in the ceiling, water falling from it into the pool
        Vector3 f = r.At(7.6f, 6.1f, LegRise - SpSlab);
        RE4Kit.Lathe(f, Vector3.down, spSteel, 18, false, true, 1f, V2(0.7f, 0f), V2(0.7f, 0.12f), V2(0.18f, 0.7f), V2(0.18f, 1.1f), V2(0.14f, 1.1f), V2(0.14f, 0.7f));
        RE4Kit.Tube(f + Vector3.down * 1.05f, r.At(7.6f, 6.1f, 0.36f), 0.1f, spClear, 10, false, false, 0.17f);
        RE4Kit.Tube(f + Vector3.down * 1.05f, r.At(7.6f, 6.1f, 0.36f), 0.05f, spPane, 8, false, false, 0.09f);
        for (int i = 0; i < 3; i++) RE4Kit.Lathe(r.At(7.6f, 6.1f, 0.365f + 0.004f * i), Vector3.up, spClear, 24, false, false, 1f, V2(0.3f + i * 0.35f, 0f), V2(0.36f + i * 0.35f, 0.008f));
        // Pump: motor, coupling and a wheel, on the step you climb
        RE4Kit.Tube(r.At(2.16f, 3.95f, 0.6f), r.At(2.34f, 3.95f, 0.6f), 0.34f, spCopper, 18);
        RE4Kit.Pipe(0.09f, spCopper, 9, true, r.At(2.25f, 3.95f, 0.6f), r.At(2.5f, 3.95f, 0.6f), r.At(2.5f, 4.8f, 0.6f), r.At(2.5f, 5.6f, 0.2f));
        r.Draw(0.36f, 2.1f, 3.1f, 3.2f, 0.3f, 1.4f, spCopper);
        for (int i = 0; i < 4; i++) RE4Kit.Tube(r.At(0.6f + i * 0.42f, 3.14f, 0.5f), r.At(0.6f + i * 0.42f, 3.04f, 0.5f), 0.12f, spDark, 10, true, false);
        // Reeds and lilies
        for (int i = 0; i < 7; i++) Fronds(r.At(8.6f + 0.6f * RE4Streets.Hash(i, 1, 785), 6.6f + i * 0.42f, 0.2f), 0.9f, 6, 90 + i);
        for (int i = 0; i < 9; i++) RE4Kit.Tube(r.At(1.0f + 0.75f * i, 6.0f + 1.6f * RE4Streets.Hash(i, 2, 785), 0.362f), r.At(1.0f + 0.75f * i, 6.0f + 1.6f * RE4Streets.Hash(i, 2, 785), 0.372f), 0.13f + 0.1f * RE4Streets.Hash(i, 3, 785), RE4Buildings.Leaves, 10, true, false);
        foreach (var (a, b) in new[] { (0.5f, 1.6f), (2.5f, 1.6f) }) RE4Kit.Tube(r.At(a, b, 4f), r.At(a, b, LegRise - SpSlab), 0.02f, spSteel, 5, false);
        foreach (var (a, b) in new[] { (2.3f, 7.3f), (2.3f, 9.5f) }) RE4Kit.Tube(r.At(a, b, 6.4f), r.At(a, b, LegRise - SpSlab), 0.02f, spSteel, 5, false);
        r.Draw(3.2f, 5.6f, 0.31f, 0.36f, 3.2f, 6.2f, spTeal);
        for (int i = 0; i < 6; i++) r.Draw(3.35f + i * 0.38f, 3.55f + i * 0.38f, 0.36f, 0.38f, 3.5f, 3.7f + 0.4f * i, spWhite);     // how full it is
    }

    const float rimLight = 0.5f;

    /// <summary>6: columns like great insulators, copper crowns, a bus bar overhead, and sparks between them (RE4SpireRooms).</summary>
    static void DressColumns(Bay r)
    {
        for (int i = 0; i < SpireColumns.Length; i++)
        {
            var (a, b, h) = SpireColumns[i];
            Vector3 c = r.At(a, b, 0f);
            // A stack of ceramic sheds, as wide as the solid is square
            var prof = new List<Vector2> { V2(0.56f, 0f), V2(0.56f, 0.3f), V2(0.46f, 0.36f) };
            for (float y = 0.5f; y < h - 0.35f; y += 0.42f)
            {
                prof.Add(V2(0.4f, y));
                prof.Add(V2(0.55f, y + 0.14f));
                prof.Add(V2(0.53f, y + 0.2f));
                prof.Add(V2(0.41f, y + 0.24f));
            }
            prof.Add(V2(0.42f, h - 0.12f));
            RE4Kit.Lathe(c, Vector3.up, spCeramic, 18, true, true, 1f, prof.ToArray());
            RE4Kit.Lathe(c, Vector3.up, spDark, 18, false, true, 1f, V2(0.66f, 0f), V2(0.66f, 0.12f), V2(0.56f, 0.2f));
            for (int j = 0; j < 4; j++) r.Draw(a - 0.5f + (j & 1) * 0.94f, a - 0.44f + (j & 1) * 0.94f, b - 0.5f + (j >> 1) * 0.94f, b - 0.44f + (j >> 1) * 0.94f, 0f, h, spCopper);
            if (h > 11f) continue;
            r.Draw(a - 0.52f, a + 0.52f, b - 0.52f, b + 0.52f, h - 0.14f, h, spPearl, 0.02f, true);
            r.Edge(a - 0.52f, a + 0.52f, b - 0.52f, b + 0.52f, h, "nesw");
        }
        // Standing round the room, out of the way: two half-height ones with copper crowns
        foreach (var (a, b, h) in new[] { (8.9f, 4.75f, 2.4f), (4.9f, 1.0f, 3.4f) })
        {
            Vector3 c = r.At(a, b, 0f);
            for (float y = 0.1f; y < h; y += 0.3f) RE4Kit.Lathe(c + Vector3.up * y, Vector3.up, spCeramic, 14, true, true, 1f, V2(0.2f, 0f), V2(0.34f, 0.12f), V2(0.32f, 0.17f), V2(0.2f, 0.3f));
            RE4Kit.Ball(c + Vector3.up * (h + 0.3f), 0.42f, spCopper, 18, true, 0.6f);
            r.Solid(a - 0.3f, a + 0.3f, b - 0.3f, b + 0.3f, 0f, h + 0.45f, spCeramic);
        }
        // Bus bars under the ceiling, dropping to each column
        for (int i = 0; i < 3; i++)
        {
            float o = i * 0.22f;
            r.Draw(1.2f + o, 1.27f + o, 2.7f, 9.5f, LegRise - SpSlab - 0.55f, LegRise - SpSlab - 0.42f, spCopper);
            r.Draw(1.2f, 9.5f, 8.6f + o, 8.67f + o, LegRise - SpSlab - 0.4f, LegRise - SpSlab - 0.27f, spCopper);
        }
        for (float a = 2.6f; a < 9.5f; a += 1.6f) RE4Kit.Tube(r.At(a, 8.85f, LegRise - SpSlab - 0.4f), r.At(a, 8.85f, LegRise - SpSlab), 0.07f, spCeramic, 9, false);
        // Cabinets with lights, and a warning floor round each column
        for (int i = 0; i < 3; i++)
        {
            r.Block(2.9f + i * 0.62f, 3.48f + i * 0.62f, 0.32f, 1.38f, 0f, 2.1f, spDark, 0.02f);
            for (int j = 0; j < 9; j++) r.Draw(2.98f + i * 0.62f + (j % 3) * 0.14f, 3.05f + i * 0.62f + (j % 3) * 0.14f, 1.38f, 1.39f, 1.3f + (j / 3) * 0.18f, 1.34f + (j / 3) * 0.18f, (i + j) % 4 == 0 ? spWarm : spWhite);
            r.Draw(2.96f + i * 0.62f, 3.42f + i * 0.62f, 1.38f, 1.388f, 0.2f, 1.1f, spSteel);
        }
        // Switchgear up the wall to the landing (its back is where the holds outside begin)
        r.Solid(0.36f, 2.6f, 0.32f, 1.0f, 0f, Landing - 0.45f, spDark);
        r.Draw(0.36f, 2.6f, 0.32f, 0.7f, 0f, Landing - 0.45f, spDark, 0f, true);
        for (int i = 0; i <= 4; i++) r.Draw(0.36f, 2.6f, 0.7f, 1.0f, i * 2.3f, i * 2.3f + 0.1f, spPearl, 0.01f);
        foreach (float a in new[] { 0.36f, 2.52f }) r.Draw(a, a + 0.08f, 0.7f, 1.0f, 0f, Landing - 0.45f, spPearl, 0.01f);
        for (int i = 0; i < 3; i++)
        {
            float a = 0.85f + i * 0.62f;
            r.Draw(a - 0.05f, a + 0.05f, 0.82f, 0.88f, 0.1f, Landing - 0.45f, spCopper);
            for (int j = 0; j < 8; j++) RE4Kit.Tube(r.At(a, 0.7f, 0.7f + j * 1.15f), r.At(a, 0.82f, 0.7f + j * 1.15f), 0.07f, spCeramic, 9, true, false);
        }
        for (int i = 0; i < 4; i++) r.Draw(0.5f + i * 0.55f, 0.62f + i * 0.55f, 0.7f, 0.71f, 1.9f, 1.95f, i % 2 == 0 ? spWarm : spEdge);
        foreach (var (a, b, h) in SpireColumns)
            for (int i = 0; i < 12; i++)
            {
                var q = Quaternion.Euler(0f, i * 30f, 0f);
                RE4Kit.Box(r.At(a, b, 0.004f) + q * Vector3.forward * 0.95f, new Vector3(0.26f, 0.006f, 0.09f), q, i % 2 == 0 ? yellow : spDark, 1f, false);
            }
    }

    /// <summary>7: where the suit was made: benches, tools, half-finished parts on racks and stands, an arm over the bench.</summary>
    static void DressWorkshop(Bay r)
    {
        void Rack(float b0, float b1, float h0, float h1)
        {
            // Open shelves drawn over the dark back of the rack
            for (float h = h0 + 0.1f; h < h1 - 0.3f; h += 0.66f) r.Draw(1.36f, 1.56f, b0, b1, h, h + 0.04f, spPearl);
        }
        Rack(5.5f, 7.36f, 0f, 3.9f);
        Rack(5.64f, 7.36f, 4.1f, 6.0f);
        // Drawers of parts, no two rows alike
        Material[] bins = { spPearl, spTeal, spWarn, spSteel, spCloth, spCopper };
        void Drawers(float b0, float b1, float h0, float h1, int seed)
        {
            int n = Mathf.RoundToInt((b1 - b0) / 0.36f);
            for (int row = 0; h0 + row * 0.33f + 0.3f < h1; row++)
                for (int i = 0; i < n; i++)
                {
                    float q0 = b0 + (b1 - b0) * i / n + 0.012f, q1 = b0 + (b1 - b0) * (i + 1) / n - 0.012f, y = h0 + row * 0.33f;
                    float pick = RE4Streets.Hash(seed + row, i, 793);
                    r.Draw(1.5f, 1.535f, q0, q1, y + 0.015f, y + 0.315f, bins[pick < 0.45f ? 3 : pick < 0.65f ? 1 : (int)(pick * 5.99f)]);
                    r.Draw(1.535f, 1.55f, q0 + 0.09f, q1 - 0.09f, y + 0.21f, y + 0.235f, spDark);
                }
        }
        Drawers(3.46f, 5.44f, 2.12f, 3.9f, 5);
        Drawers(5.5f, 7.34f, 1.75f, 3.9f, 25);
        Drawers(5.64f, 7.34f, 4.16f, 6.05f, 45);
        // Boots, gauntlets and shells along them
        void Boot(Vector3 p, float yaw, Material m)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            RE4Kit.Blob(p + q * new Vector3(0f, 0.07f, 0.07f), new Vector3(0.13f, 0.14f, 0.32f), m, 9, false, q);
            RE4Kit.Lathe(p + Vector3.up * 0.08f, Vector3.up, m, 10, true, false, 1f, V2(0.06f, 0f), V2(0.08f, 0.16f), V2(0.1f, 0.34f), V2(0.085f, 0.36f), V2(0.05f, 0.3f));
            RE4Kit.Tube(p + Vector3.up * 0.25f, p + Vector3.up * 0.275f, 0.094f, spEdge, 10, true, false);
        }
        void Glove(Vector3 p, float yaw, Material m)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            RE4Kit.Lathe(p, Vector3.up, m, 10, true, false, 1f, V2(0.075f, 0f), V2(0.06f, 0.16f), V2(0.045f, 0.24f));
            RE4Kit.Box(p + Vector3.up * 0.3f, new Vector3(0.1f, 0.12f, 0.045f), q, m, 1f, false, RE4Kit.Side.None, 0.015f);
            for (int i = 0; i < 4; i++) RE4Kit.Tube(p + q * new Vector3(-0.036f + i * 0.024f, 0.35f, 0f), p + q * new Vector3(-0.04f + i * 0.027f, 0.44f, 0.012f), 0.011f, m, 5, true, false);
            RE4Kit.Tube(p + q * new Vector3(0f, 0.3f, 0.02f), p + q * new Vector3(0f, 0.3f, 0.03f), 0.025f, spWhite, 8, true, false);
        }
        void Helm(Vector3 p, float yaw, Material m)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            RE4Kit.Blob(p + Vector3.up * 0.17f, new Vector3(0.23f, 0.31f, 0.27f), m, 12, false, q);
            RE4Kit.Box(p + q * new Vector3(0f, 0.18f, 0.125f), new Vector3(0.17f, 0.03f, 0.03f), q, spWhite, 1f, false, RE4Kit.Side.None, 0.008f);
            RE4Kit.Tube(p, p + Vector3.up * 0.05f, 0.09f, spDark, 10, true, false);
        }
        for (int i = 0; i < 3; i++)
        {
            Boot(r.At(1.66f, 5.75f + i * 0.5f, 0.8f), 90f, i == 1 ? spSteel : spPearl);
            Glove(r.At(1.66f, 5.8f + i * 0.5f, 1.46f), 90f, i == 2 ? spTeal : spPearl);
        }
        // They stand on brackets out from the rack
        r.Draw(1.5f, 1.86f, 5.5f, 7.36f, 0.74f, 0.8f, spDark);
        r.Draw(1.5f, 1.86f, 5.5f, 7.36f, 1.4f, 1.46f, spDark);
        r.Solid(1.5f, 1.86f, 5.46f, 7.36f, 0f, 1.5f, spDark);
        // Bench under the south window with a chest shell on it, tools, a vice
        r.Block(6.2f, 7.2f, 7.3f, 9.2f, 0f, 0.92f, spDark);
        r.Draw(6.15f, 7.25f, 7.25f, 9.25f, 0.92f, 0.98f, spWood, 0.01f);
        Vector3 s = r.At(6.75f, 8.5f, 0.98f);
        RE4Kit.Lathe(s, Vector3.up, spPearl, 14, true, true, 1f, V2(0.17f, 0f), V2(0.2f, 0.14f), V2(0.27f, 0.34f), V2(0.24f, 0.48f), V2(0.12f, 0.55f), V2(0.1f, 0.53f));
        RE4Kit.Tube(s + new Vector3(-0.255f, 0.32f, 0f), s + new Vector3(-0.285f, 0.32f, 0f), 0.07f, spWhite, 14, true, false);
        foreach (float k in new[] { -1f, 1f }) RE4Kit.Blob(s + new Vector3(0f, 0.42f, k * 0.3f), new Vector3(0.24f, 0.2f, 0.22f), spTeal, 10, true);
        Helm(r.At(6.6f, 7.75f, 0.98f), -80f, spPearl);
        for (int i = 0; i < 6; i++) RE4Kit.Box(r.At(6.4f + 0.12f * i, 9.05f - 0.06f * (i % 3), 1.0f), new Vector3(0.03f, 0.03f, 0.24f), Quaternion.Euler(0f, 14f * i, 0f), i % 2 == 0 ? spSteel : spCopper, 1f, false);
        // An arm reaching over it from the floor
        RE4Kit.Tube(r.At(5.75f, 8.9f, 0f), r.At(5.75f, 8.9f, 0.5f), 0.22f, spDark, 14);
        RE4Kit.Pipe(0.085f, spPearl, 10, true, r.At(5.75f, 8.9f, 0.5f), r.At(5.6f, 8.8f, 1.8f), r.At(6.4f, 8.5f, 2.5f), r.At(6.7f, 8.5f, 1.95f));
        foreach (var j in new[] { r.At(5.6f, 8.8f, 1.8f), r.At(6.4f, 8.5f, 2.5f) }) RE4Kit.Ball(j, 0.14f, spDark, 12);
        RE4Kit.Tube(r.At(6.7f, 8.5f, 1.95f), r.At(6.73f, 8.5f, 1.72f), 0.03f, spWarm, 8, true, false, 0.008f);
        r.Solid(5.5f, 6.0f, 8.6f, 9.2f, 0f, 1.6f, spDark);
        // Alcove behind the test wall: a frame standing with only its legs and spine done
        Vector3 v = r.At(8.7f, 8.7f, 0f);
        RE4Kit.Tube(v, v + Vector3.up * 0.12f, 0.6f, spDark, 22);
        RE4Kit.Lathe(v + Vector3.up * 0.12f, Vector3.up, spEdge, 22, false, false, 1f, V2(0.5f, 0f), V2(0.5f, 0.012f), V2(0.44f, 0.012f));
        r.Solid(8.25f, 9.15f, 8.25f, 9.15f, 0f, 0.12f, spDark);
        r.Solid(8.45f, 8.95f, 8.45f, 8.95f, 0.12f, 1.9f, spSteel);
        foreach (float k in new[] { -0.13f, 0.13f })
        {
            Boot(v + new Vector3(0f, 0.13f, k), 270f, spPearl);
            RE4Kit.Lathe(v + new Vector3(0f, 0.5f, k), Vector3.up, spPearl, 10, true, true, 1f, V2(0.07f, 0f), V2(0.085f, 0.12f), V2(0.105f, 0.38f), V2(0.09f, 0.46f));
        }
        RE4Kit.Blob(v + Vector3.up * 1.0f, new Vector3(0.28f, 0.2f, 0.38f), spDark, 10);
        for (int i = 0; i < 6; i++) RE4Kit.Tube(v + Vector3.up * (1.1f + i * 0.085f), v + Vector3.up * (1.165f + i * 0.085f), 0.045f, i % 2 == 0 ? spSteel : spCopper, 8);
        RE4Kit.Tube(v + new Vector3(0f, 1.55f, -0.26f), v + new Vector3(0f, 1.55f, 0.26f), 0.03f, spSteel, 7);
        Helm(v + Vector3.up * 1.62f, 270f, spTeal);
        for (int i = 0; i < 3; i++) r.Draw(7.7f + i * 0.7f, 7.76f + i * 0.7f, 7.63f, 7.64f, 0.3f, 2.6f, spEdge);
        // The test wall: struck plates and a scale of light
        for (int i = 0; i < 5; i++) for (int j = 0; j < 2; j++) r.Draw(7.45f + j * 1.12f, 8.5f + j * 1.12f, 7.48f, 7.5f, 4.5f + i * 0.97f, 5.42f + i * 0.97f, (i + j) % 2 == 0 ? spTeal : spDark, 0.01f);
        for (float h = 5f; h < 9.2f; h += 0.5f) r.Draw(7.36f, 7.36f + (Mathf.Abs(h % 1f) < 0.1f ? 0.3f : 0.18f), 7.465f, 7.48f, h, h + 0.04f, spEdge);
        foreach (var (a, b) in new[] { (6.9f, 4.7f), (6.9f, 6.85f), (9.5f, 6.85f) }) RE4Kit.Tube(r.At(a, b, 0f), r.At(a, b, 4.0f), 0.06f, spSteel, 8);
        // Crates to one side, drawings on the glass of the lift, tubes of light over the bench
        SpireCrate(r, 4.7f, 0.5f, 0f, 0.8f, 0.8f, spPearl);
        SpireCrate(r, 3.9f, 0.4f, 0f, 0.62f, 0.62f, spTeal);
        SpireCrate(r, 4.8f, 0.6f, 0.8f, 0.5f, 0.5f, spTeal);
        for (int i = 0; i < 3; i++) Screen(r.At(5.7f, 1.5f + i * 0.95f, 1.6f), Vector3.left, 0.8f, 0.6f);
        foreach (float a in new[] { 3.4f, 5.4f })
        {
            r.Draw(a, a + 0.09f, 4.6f, 9.2f, 8.3f, 8.36f, spWhite);
            foreach (float b in new[] { 4.9f, 8.9f }) RE4Kit.Tube(r.At(a + 0.045f, b, 8.36f), r.At(a + 0.045f, b, LegRise - SpSlab), 0.008f, spDark, 4, false, false);
        }
    }

    // ------------------------------------------------------------------ Lobby and base

    /// <summary>The lobby: a desk with a model of the spire on it, seats, an index of the rooms beside the lift, light in the ceiling.</summary>
    static void DressLobby()
    {
        var r = new Bay(-1);
        const float g = 4.168f, c = 10f;                       // hall floor and lobby ceiling here
        // Ceiling, round the lift and the way up
        r.Draw(2.6f, LiftA, 0.6f, 2.6f, c - 0.1f, c, spDark, 0f, true, 3f);
        r.Draw(0.6f, LiftA, 2.6f, 9.4f, c - 0.1f, c, spDark, 0f, true, 3f);
        r.Draw(LiftA, 9.4f, LiftB, 9.4f, c - 0.1f, c, spDark, 0f, true, 3f);
        r.Draw(2.55f, 2.62f, 0.6f, 2.62f, c - 0.14f, c + 0.01f, spPearl);
        r.Draw(0.6f, 2.62f, 2.55f, 2.62f, c - 0.14f, c + 0.01f, spPearl);
        for (int k = 0; k < 24; k++)
        {
            var q = Quaternion.Euler(0f, k * 15f, 0f);
            RE4Kit.Box(r.At(4f, 6.3f, c - 0.13f) + q * Vector3.forward * 1.7f, new Vector3(0.44f, 0.05f, 0.08f), q, spWhite, 1f, false);
            RE4Kit.Box(r.At(4f, 6.3f, c - 0.13f) + q * Vector3.forward * 1.2f, new Vector3(0.31f, 0.05f, 0.03f), q, spEdge, 1f, false);
        }
        for (int i = 0; i < 4; i++) r.Draw(6.4f + i * 0.8f, 6.46f + i * 0.8f, 4.5f, 9.2f, c - 0.13f, c - 0.1f, spWarm);
        // Floor: pale stone with dark bands, and a line of light from each door to the lift
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++)
            if (!(i > 1 && j < 1)) r.Draw(0.72f + i * 2.2f, 2.8f + i * 2.2f, 0.72f + j * 2.2f, 2.8f + j * 2.2f, g, g + 0.003f, (i + j) % 2 == 0 ? spStone : spFloor, 0f, false, 3f);
        r.Draw(0.1f, 5.6f, 5.87f, 5.93f, g + 0.003f, g + 0.007f, spEdge);
        r.Draw(5.6f, 5.66f, 2.4f, 7.13f, g + 0.003f, g + 0.007f, spEdge);
        r.Draw(5.6f, 9.9f, 7.07f, 7.13f, g + 0.003f, g + 0.007f, spEdge);
        // Desk, and on it the spire itself, a metre and a half tall
        r.Block(2.2f, 5.0f, 8.0f, 8.7f, g, g + 1.0f, spTeal, 0.03f);
        r.Block(2.1f, 5.1f, 7.9f, 8.8f, g + 1.0f, g + 1.06f, spPearl, 0.015f);
        for (int i = 0; i < 13; i++) r.Draw(2.3f + i * 0.2f, 2.34f + i * 0.2f, 7.97f, 8.0f, g + 0.1f, g + 0.94f, spPearl);
        r.Draw(2.15f, 5.05f, 7.885f, 7.9f, g + 1.015f, g + 1.045f, spEdge);
        Vector3 m = r.At(4.4f, 8.35f, g + 1.06f);
        RE4Kit.Tube(m, m + Vector3.up * 0.04f, 0.26f, spDark, 20);
        RE4Kit.Box(m + Vector3.up * 0.64f, new Vector3(0.15f, 1.2f, 0.15f), Quaternion.identity, spClear, 1f, false);
        for (int i = 0; i <= 7; i++) RE4Kit.Box(m + Vector3.up * (0.05f + i * 0.17f), new Vector3(0.155f, 0.012f, 0.155f), Quaternion.identity, i == 7 ? spEdge : spPearl, 1f, false);
        for (int i = 0; i < 4; i++)
        {
            Vector3 d = Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward * 0.2f;
            RE4Kit.Tube(m + d, m + d + Vector3.up * 1.36f, 0.008f, spPearl, 5, false);
            RE4Kit.Tube(m + d + Vector3.up * 1.36f, m + Vector3.up * 1.85f, 0.008f, spPearl, 5, false);
        }
        RE4Kit.Ball(m + Vector3.up * 1.86f, 0.02f, spBeacon, 8, false);
        Screen(r.At(2.8f, 8.35f, g + 1.32f), new Vector3(0f, 0.1f, 1f), 0.6f, 0.4f);
        Screen(r.At(3.5f, 8.35f, g + 1.32f), new Vector3(0f, 0.1f, 1f), 0.6f, 0.4f);
        // Behind it, slats of wood with light between
        for (int i = 0; i < 22; i++) r.Draw(1.1f + i * 0.24f, 1.2f + i * 0.24f, 9.32f, 9.4f, g, c - 0.1f, spWood);
        for (int i = 0; i < 5; i++) r.Draw(1.24f + i * 1.2f, 1.3f + i * 1.2f, 9.38f, 9.395f, g + 0.3f, c - 0.4f, spWarm);
        // Which room is which: seven bars beside the lift door, one lit panel each
        r.Draw(6.6f, 9.0f, LiftB + 0.01f, LiftB + 0.07f, g + 0.7f, g + 3.6f, spDark, 0.01f);
        Material[] themes = { spMoss, spWood, spCopper, spTeal, spWater, spCeramic, spPearl };
        for (int i = 0; i < 7; i++)
        {
            float h = g + 0.85f + i * 0.38f;
            r.Draw(6.75f, 7.25f, LiftB + 0.07f, LiftB + 0.085f, h, h + 0.3f, themes[i]);
            for (int j = 0; j <= i; j++) r.Draw(7.4f + j * 0.12f, 7.46f + j * 0.12f, LiftB + 0.07f, LiftB + 0.08f, h + 0.04f, h + 0.26f, spEdge);
            r.Draw(8.4f, 8.85f, LiftB + 0.07f, LiftB + 0.08f, h + 0.02f, h + 0.05f, spWhite);
        }
        // Seats and planters
        foreach (float a in new[] { 6.3f })
        {
            r.Block(a, a + 2.4f, 8.55f, 9.3f, g, g + 0.3f, spDark, 0.02f);
            for (int i = 0; i < 3; i++) r.Draw(a + 0.02f + i * 0.8f, a + 0.78f + i * 0.8f, 8.5f, 9.3f, g + 0.3f, g + 0.46f, spCloth, 0.04f);
            r.Solid(a, a + 2.4f, 8.5f, 9.3f, g + 0.3f, g + 0.46f, spCloth);
            for (int i = 0; i < 3; i++) r.Draw(a + 0.02f + i * 0.8f, a + 0.78f + i * 0.8f, 9.16f, 9.36f, g + 0.46f, g + 0.95f, spCloth, 0.04f);
        }
        foreach (var (a, b, k) in new[] { (9.0f, 4.75f, 1), (1.05f, 8.4f, 2) })
        {
            RE4Kit.Lathe(r.At(a, b, g), Vector3.up, spPearl, 16, true, true, 1f, V2(0.22f, 0f), V2(0.34f, 0.3f), V2(0.36f, 0.6f), V2(0.31f, 0.6f), V2(0.3f, 0.52f), V2(0f, 0.52f));
            r.Solid(a - 0.28f, a + 0.28f, b - 0.28f, b + 0.28f, g, g + 0.62f, spPearl);
            Fronds(r.At(a, b, g + 0.5f), 1.5f, 11, k);
            Bush(r.At(a, b, g + 0.45f), 0.5f, k, 3);
        }
        // Panelled walls: battens, and a rail at head height (not over the doors)
        foreach (float b in new[] { 0.9f, 1.8f, 2.7f, 3.6f, 7.8f, 8.7f }) r.Draw(0.6f, 0.625f, b, b + 0.05f, g, c - 0.1f, spSteel);
        foreach (float b in new[] { 4.6f, 5.1f, 8.95f }) r.Draw(9.375f, 9.4f, b, b + 0.05f, g, c - 0.1f, spSteel);
        for (float a = 2.8f; a < 5.6f; a += 0.9f) r.Draw(a, a + 0.05f, 0.6f, 0.625f, g, c - 0.1f, spSteel);
        r.Draw(2.62f, 5.7f, 0.6f, 0.63f, g + 2.2f, g + 2.26f, spPearl);
        r.Draw(2.62f, 5.7f, 0.63f, 0.64f, g + 2.215f, g + 2.245f, spEdge);
        // Lights up the wall by the climb
        r.Draw(0.6f, 0.62f, 2.6f, 4.2f, g + 2.2f, c - 0.2f, spWood);
        for (int i = 0; i < 3; i++) r.Draw(0.62f, 0.635f, 2.8f + i * 0.55f, 2.84f + i * 0.55f, g + 2.3f, c - 0.4f, spEdge);
        SpireLight(r.At(4f, 6f, c - 0.9f), new Color(0.86f, 0.88f, 1f), 9f, 1.7f);
        SpireLight(r.At(1.6f, 2.0f, c + 0.6f), new Color(0.78f, 0.74f, 1f), 5f, 1.2f);
    }

    /// <summary>The lobby from the hall: the walls panelled between ribs, a line of light round them, and a bolt on the two with no door.</summary>
    static void DressLobbyOutside()
    {
        const float len = SpireX1 - SpireX0, g = 0.15f, top = 7.9f, rail = 3.62f;
        foreach (Side side in new[] { Side.North, Side.South, Side.West, Side.East })
        {
            // u runs east or south along the wall, d out from it
            void Draw(float u0, float u1, float h0, float h1, float d0, float d1, Material m, float bevel = 0f)
            {
                float a = side == Side.North || side == Side.West ? -d1 : len + d0;
                if (side == Side.North || side == Side.South) RE4Kit.Box(SpireX0 + u0, SpireS0 + a, u1 - u0, d1 - d0, h1 - h0, m, h0, 1.5f, false, false, RE4Kit.Side.None, bevel);
                else RE4Kit.Box(SpireX0 + a, SpireS0 + u0, d1 - d0, u1 - u0, h1 - h0, m, h0, 1.5f, false, false, RE4Kit.Side.None, bevel);
            }
            float d0 = side == Side.West ? 4.4f : side == Side.East ? 5.6f : 99f, d1 = d0 + 3f;    // the doorway
            const int bays = 6;
            for (int i = 0; i <= bays; i++)
            {
                float u = i * len / bays, foot = u > d0 - 0.4f && u < d1 + 0.4f ? rail : g;
                Draw(Mathf.Max(0f, u - 0.07f), Mathf.Min(len, u + 0.07f), foot, top, 0f, 0.07f, spPearl, 0.015f);
                if (i == bays) break;
                float v0 = u + 0.16f, v1 = u + len / bays - 0.16f;
                Draw(v0, v1, rail + 0.28f, top - 0.15f, 0f, 0.03f, spPane);
                if (v1 < d0 - 0.25f || v0 > d1 + 0.25f)
                {
                    Draw(v0, v1, 0.62f, rail - 0.2f, 0f, 0.03f, spDark, 0.012f);
                    Draw(v0, v1, 1.95f, 1.99f, 0.03f, 0.04f, spSteel);
                }
            }
            foreach (var (u0, u1) in d0 > len ? new[] { (0f, len) } : new[] { (0f, d0 - 0.25f), (d1 + 0.25f, len) }) Draw(u0, u1, g, 0.5f, 0f, 0.1f, spSteel, 0.02f);
            Draw(0f, len, rail, rail + 0.16f, 0f, 0.1f, spPearl, 0.02f);
            Draw(0f, len, rail + 0.05f, rail + 0.1f, 0.1f, 0.115f, spEdge);
            if (d0 < len) continue;
            // The bolt, on a dark plate
            float c = len * 0.5f, m = 5.75f;
            Draw(c - 1.15f, c + 1.15f, m - 1.5f, m + 1.5f, 0.07f, 0.13f, spDark, 0.03f);
            Vector3 way = side == Side.South ? Vector3.back : Vector3.forward;                     // (plan south is -z)
            Vector3 right = Vector3.Cross(way, Vector3.up), at = P(SpireX0 + c, side == Side.South ? SpireS1 : SpireS0, m) + way * 0.13f;
            RE4Kit.Prism(at, at + way * 0.05f, right, Vector3.up, spEdge, 1f, false, V2(-0.05f, 1.2f), V2(0.55f, 1.2f), V2(0.2f, 0.2f), V2(-0.55f, -0.12f));
            RE4Kit.Prism(at, at + way * 0.05f, right, Vector3.up, spEdge, 1f, false, V2(0.55f, 0.12f), V2(-0.3f, -1.25f), V2(-0.12f, -0.2f), V2(-0.12f, 0.12f));
        }
    }

    /// <summary>Where it comes up through the hall's roof: a plinth, flanges round the masts, plant and ducts, and a canopy over the door.</summary>
    static void SpireBase()
    {
        SpireDoor(0, out int door, out float du);
        for (int side = 0; side < 4; side++)
        {
            var f = new Leg(side, 8f);
            // A sill, bolted down, and a gutter round it: too low to trip on
            void Sill(float u0, float u1)
            {
                f.Draw(u0, u1, 0.02f, 0.08f, 0f, 0.34f, spPearl, 0.015f);
                f.Draw(u0, u1, 0.08f, 0.3f, 0.001f, 0.05f, spDark, 0.01f);
                for (float u = u0 + 0.3f; u < u1 - 0.1f; u += 0.8f) f.Draw(u, u + 0.08f, 0.08f, 0.1f, 0.1f, 0.18f, spSteel, 0f, false);
            }
            if (side != door) { Sill(-0.08f, 10.08f); continue; }
            Sill(-0.08f, du - 0.06f);
            Sill(du + SpDoorWide + 0.06f, 10.08f);
            // The canopy, a mat and two lamps
            f.Draw(du - 0.5f, du + SpDoorWide + 0.5f, 0f, 1.5f, 2.85f, 2.95f, spPearl, 0.02f);
            f.Draw(du - 0.4f, du + SpDoorWide + 0.4f, 0.1f, 1.4f, 2.83f, 2.851f, spWhite, 0f, false);
            f.Lip(du - 0.45f, du + SpDoorWide + 0.45f, 1.5f, 2.97f);
            foreach (float u in new[] { du - 0.4f, du + SpDoorWide + 0.4f }) RE4Kit.Tube(f.At(u, 0.04f, 3.9f), f.At(u, 1.4f, 2.95f), 0.02f, spSteel, 6);
            f.Draw(du + 0.1f, du + SpDoorWide - 0.1f, 0.35f, 1.4f, 0.001f, 0.02f, spCloth, 0f, false);
        }
        foreach (var m in mastAt)
        {
            RE4Kit.Box(m.x - 0.5f, m.y - 0.5f, 1f, 1f, 0.1f, spDark, 8f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
            RE4Kit.Box(m.x - 0.36f, m.y - 0.36f, 0.72f, 0.72f, 0.12f, spPearl, 8.1f, 1.5f, false, true, RE4Kit.Side.None, 0.02f);
            foreach (float a in new[] { -0.42f, 0.42f }) foreach (float b in new[] { -0.42f, 0.42f }) RE4Kit.Tube(P(m.x + a, m.y + b, 8.1f), P(m.x + a, m.y + b, 8.17f), 0.045f, spSteel, 6);
        }
        // Plant on the east side: a chiller with two fans, and pipes from it into the wall
        var e = new Leg(2, 8f);
        e.Block(6.4f, 9.4f, 1.0f, 2.3f, 0.12f, 1.35f, spPearl);
        e.Solid(6.4f, 9.4f, 1.0f, 2.3f, 0f, 0.12f, spPearl);
        for (float u = 6.5f; u < 9.3f; u += 0.16f) e.Draw(u, u + 0.09f, 2.3f, 2.315f, 0.3f, 1.15f, spDark, 0f, false);
        foreach (float u in new[] { 7.2f, 8.6f })
        {
            RE4Kit.Lathe(e.At(u, 1.65f, 1.35f), Vector3.up, spDark, 20, false, true, 1f, V2(0.52f, 0f), V2(0.52f, 0.14f), V2(0.47f, 0.14f), V2(0.47f, 0.02f), V2(0f, 0.02f));
            var fan = RE4Kit.Part("SpireFan", null, () =>
            {
                for (int i = 0; i < 5; i++) RE4Kit.Box(Quaternion.Euler(0f, i * 72f, 0f) * new Vector3(0f, 0f, 0.24f), new Vector3(0.17f, 0.012f, 0.4f), Quaternion.Euler(0f, i * 72f, 0f) * Quaternion.Euler(0f, 0f, 24f), spSteel, 1f, false);
                RE4Kit.Tube(Vector3.down * 0.03f, Vector3.up * 0.04f, 0.07f, spDark, 10);
            });
            fan.position = e.At(u, 1.65f, 1.44f);
            fan.gameObject.AddComponent<RE4Spin>().degreesPerSecond = 260f;
        }
        foreach (float u in new[] { 6.7f, 7.0f }) RE4Kit.Pipe(0.07f, spCopper, 8, true, e.At(u, 1.05f, 0.6f), e.At(u, 0.5f, 0.6f), e.At(u, 0.5f, 3.6f + (u - 6.7f)), e.At(u, 0.02f, 3.6f + (u - 6.7f)));
        // Cable trays across the roof to the masts, and warning lamps on the corners
        var n = new Leg(3, 8f);
        RE4Kit.Pipe(0.05f, spDark, 7, true, n.At(0.7f, 0.12f, 0.09f), n.At(0.7f, 3.9f, 0.09f), n.At(-3.8f, 3.9f, 0.09f));
        RE4Kit.Pipe(0.05f, spDark, 7, true, n.At(9.3f, 0.12f, 0.09f), n.At(9.3f, 3.9f, 0.09f), n.At(13.8f, 3.9f, 0.09f));
    }

    // ------------------------------------------------------------------ Decks

    /// <summary>
    /// Deck k's second side (the first belongs to the climb on from it): sheltered under the deck above, with the door in, glass
    /// along its edge, and something different on each.
    /// </summary>
    static void SpireDeck(int k)
    {
        var f = LegAt(k);
        var g = new Leg(k + 1, f.Y);                      // the same deck seen from round the corner
        g.Floor(0f, 14f - DeckOut, 0f, DeckOut);
        g.FloorEnd(10f, 0f, DeckOut);
        Soffit(g, 0f, 10f);
        // Glass along the outer edge, round from the corner, and across the end
        void Rail(float u0, float u1, float v0, float v1)
        {
            g.Solid(u0, u1, v0, v1, 0f, 1.05f, spPearl);
            bool along = u1 - u0 > v1 - v0;
            float len = along ? u1 - u0 : v1 - v0;
            int n = Mathf.RoundToInt(len / 1.9f);
            g.Draw(u0, u1, v0, v1, 1.0f, 1.06f, spPearl, 0.015f);
            for (int i = 0; i <= n; i++)
            {
                float t = Mathf.Lerp(0f, len - 0.06f, i / (float)n), uu = along ? u0 + t : u0, vv = along ? v0 : v0 + t;
                g.Draw(uu, uu + 0.06f, vv, vv + 0.06f, 0f, 1.02f, spPearl);
            }
            Vector3 mid = g.At((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, 0.52f);
            foreach (float s in new[] { 1f, -1f }) RE4Kit.Panel(mid, (along ? g.Out : g.Along) * s, len, 0.9f, spClear);
        }
        Rail(-3.9f, 9.94f, DeckOut - 0.1f, DeckOut - 0.04f);
        Rail(9.88f, 9.94f, 0.05f, DeckOut - 0.1f);
        // Which deck this is, in light on a plate by the glass: a bar for each
        g.Draw(0.86f, 3.3f, 0.005f, 0.05f, 1.45f, 2.55f, spTeal, 0.015f);
        for (int i = 0; i < k; i++) g.Draw(1.06f + i * 0.35f, 1.26f + i * 0.35f, 0.05f, 0.065f, 1.6f, 2.4f, spEdge, 0f, false);
        for (float u = 0.6f; u < 9.6f; u += 1.8f) g.Draw(u, u + 0.5f, DeckOut - 0.24f, DeckOut - 0.18f, 0.002f, 0.02f, spWhite, 0f, false);

        void Planter(float u0, float u1, float v0, float v1, float h, int seed)
        {
            g.Block(u0, u1, v0, v1, 0f, h, spPearl);
            g.Draw(u0 + 0.05f, u1 - 0.05f, v0 + 0.05f, v1 - 0.05f, h, h + 0.01f, spSoil, 0f, false);
            int n = Mathf.RoundToInt((u1 - u0) / 0.5f);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = g.At(u0 + (i + 0.5f) * (u1 - u0) / n, (v0 + v1) * 0.5f, h - 0.04f);
                if ((i + seed) % 3 == 0) Fronds(p, 0.8f, 8, seed + i); else Bush(p, 0.55f, seed + i, 3);
            }
        }
        void Bench(float u0, float u1, float v0, float v1)
        {
            g.Block(u0, u1, v0, v1, 0.36f, 0.45f, spWood, 0.015f);
            g.Solid(u0 + 0.1f, u1 - 0.1f, v0 + 0.05f, v1 - 0.05f, 0f, 0.36f, spDark);
            foreach (float u in new[] { u0 + 0.15f, u1 - 0.25f }) g.Draw(u, u + 0.1f, v0 + 0.04f, v1 - 0.04f, 0f, 0.36f, spDark);
        }
        switch (k)
        {
            case 1:     // a lookout: telescope, bench, and a map of what you can see
            {
                Vector3 t = g.At(2.4f, 3.1f, 0f), eye = t + Vector3.up * 1.35f, way = (g.Out + Vector3.down * 0.12f).normalized;
                for (int i = 0; i < 3; i++) RE4Kit.Tube(t + Quaternion.Euler(0f, 120f * i, 0f) * Vector3.forward * 0.34f, eye + Vector3.down * 0.1f, 0.022f, spWood, 6);
                RE4Kit.Tube(eye - way * 0.4f, eye + way * 0.35f, 0.055f, spBrass, 12);
                RE4Kit.Tube(eye + way * 0.35f, eye + way * 0.62f, 0.075f, spPearl, 12);
                RE4Kit.Ball(eye, 0.07f, spDark, 9);
                Bench(3.2f, 5.0f, 0.1f, 0.6f);
                Planter(8.0f, 9.7f, 0.1f, 0.8f, 0.5f, 3);
                g.Block(7.2f, 8.4f, 3.3f, 3.75f, 0f, 0.8f, spTeal);
                RE4Kit.Box(g.At(7.8f, 3.45f, 0.92f), new Vector3(Mathf.Abs(g.Along.x) * 1.2f + Mathf.Abs(g.Out.x) * 0.5f, 0.04f, Mathf.Abs(g.Along.z) * 1.2f + Mathf.Abs(g.Out.z) * 0.5f), Quaternion.identity, spScreen, 1f, false);
                break;
            }
            case 2:     // a tea terrace
                Table(g.At(1.6f, 2.7f, 0f), 0.42f, 3, spWood);
                Table(g.At(8.3f, 2.6f, 0f), 0.42f, 3, spWood);
                Planter(6.4f, 9.4f, 0.1f, 0.65f, 0.6f, 7);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 prev = g.At(0.2f, 0.2f + i * 3.5f, 3.3f);
                    for (int j = 1; j <= 12; j++)
                    {
                        float x = j / 12f;
                        Vector3 p = g.At(0.2f + 9.5f * x, 0.2f + i * 3.5f, 3.3f - 0.9f * Mathf.Sin(Mathf.PI * Mathf.Repeat(x * 2f, 1f)) * 0.5f);
                        RE4Kit.Tube(prev, p, 0.008f, spDark, 4, false, false);
                        RE4Kit.Ball(p + Vector3.down * 0.05f, 0.045f, spWarm, 7, false);
                        prev = p;
                    }
                    foreach (float u in new[] { 0.2f, 9.7f }) RE4Kit.Tube(g.At(u, 0.2f + i * 3.5f, 0f), g.At(u, 0.2f + i * 3.5f, 3.35f), 0.03f, spSteel, 7);
                }
                break;
            case 3:     // cold frames, a rain barrel and a wall of pots
                for (int j = 0; j < 2; j++)
                {
                    float u = 6.3f + j * 1.7f;
                    g.Solid(u, u + 1.5f, 0.1f, 1.1f, 0f, 1.5f, spWood);
                    foreach (float h in new[] { 0.1f, 0.75f })
                    {
                        g.Draw(u, u + 1.5f, 0.1f, 1.1f, h, h + 0.14f, spWood, 0.01f);
                        for (int i = 0; i < 4; i++) Bush(g.At(u + 0.2f + i * 0.37f, 0.6f, h + 0.1f), 0.42f, j * 9 + i, 2);
                    }
                    foreach (float uu in new[] { u, u + 1.45f }) foreach (float v in new[] { 0.1f, 1.05f }) g.Draw(uu, uu + 0.05f, v, v + 0.05f, 0f, 1.5f, spPearl);
                    g.Draw(u, u + 1.5f, 0.1f, 1.1f, 1.46f, 1.5f, spPearl);
                    RE4Kit.Panel(g.At(u + 0.75f, 1.09f, 0.8f), g.Out, 1.5f, 1.3f, spClear);
                }
                RE4Kit.Lathe(g.At(0.45f, 0.45f, 0f), Vector3.up, spWood, 16, true, true, 1f, V2(0.27f, 0f), V2(0.34f, 0.4f), V2(0.27f, 0.85f), V2(0.24f, 0.85f), V2(0.24f, 0.78f), V2(0f, 0.78f));
                RE4Kit.Tube(g.At(0.45f, 0.45f, 0.78f), g.At(0.45f, 0.45f, 0.79f), 0.24f, spWater, 14, true, false);
                g.Solid(0.18f, 0.72f, 0.18f, 0.72f, 0f, 0.85f, spWood);
                Planter(0.2f, 3.2f, 3.2f, 3.75f, 0.45f, 13);
                break;
            case 4:     // signals: a dish on a tripod, cabinets, a reel of cable
            {
                Vector3 t = g.At(8.4f, 2.2f, 0f);
                for (int i = 0; i < 3; i++) RE4Kit.Tube(t + Quaternion.Euler(0f, 120f * i, 0f) * Vector3.forward * 0.5f, t + Vector3.up * 1.2f, 0.035f, spSteel, 7);
                Dish(t + Vector3.up * 1.35f, (g.Out + Vector3.up * 0.9f + g.Along * 0.3f).normalized, 0.75f);
                g.Solid(8.05f, 8.75f, 1.85f, 2.55f, 0f, 1.6f, spSteel);
                for (int i = 0; i < 3; i++)
                {
                    float u = 6.2f + i * 0.75f;
                    g.Block(u, u + 0.7f, 0.1f, 0.65f, 0f, 1.7f, spDark);
                    for (int j = 0; j < 6; j++) g.Draw(u + 0.1f + (j % 3) * 0.12f, u + 0.16f + (j % 3) * 0.12f, 0.65f, 0.66f, 1.2f + (j / 3) * 0.16f, 1.25f + (j / 3) * 0.16f, (i + j) % 3 == 0 ? spWarm : spWhite, 0f, false);
                    g.Draw(u + 0.08f, u + 0.62f, 0.65f, 0.66f, 0.15f, 1.0f, spSteel, 0f, false);
                }
                Vector3 c = g.At(2.6f, 0.75f, 0.42f);
                RE4Kit.Tube(c - g.Along * 0.3f, c + g.Along * 0.3f, 0.24f, spCopper, 16);
                foreach (float s in new[] { -0.33f, 0.33f }) RE4Kit.Tube(c + g.Along * (s - 0.03f), c + g.Along * (s + 0.03f), 0.42f, spWood, 18);
                g.Solid(2.24f, 2.96f, 0.4f, 1.1f, 0f, 0.84f, spWood);
                break;
            }
            case 5:     // somewhere to sit: two sofas round a bowl of light
                foreach (float v in new[] { 0.12f, 3.08f })
                {
                    g.Solid(1.2f, 3.6f, v, v + 0.75f, 0f, 0.45f, spCloth);
                    g.Draw(1.2f, 3.6f, v, v + 0.75f, 0.08f, 0.3f, spDark, 0.02f);
                    for (int i = 0; i < 3; i++) g.Draw(1.22f + i * 0.8f, 1.98f + i * 0.8f, v + 0.02f, v + 0.73f, 0.3f, 0.45f, spCloth, 0.04f);
                    float bv = v < 1f ? v : v + 0.57f;
                    g.Block(1.2f, 3.6f, bv, bv + 0.18f, 0.45f, 0.85f, spCloth, 0.05f);
                }
                RE4Kit.Lathe(g.At(2.4f, 2.45f, 0f), Vector3.up, spStone, 20, true, true, 1f, V2(0.16f, 0f), V2(0.2f, 0.12f), V2(0.36f, 0.4f), V2(0.38f, 0.48f), V2(0.33f, 0.48f), V2(0.26f, 0.38f), V2(0f, 0.36f));
                RE4Kit.Blob(g.At(2.4f, 2.45f, 0.42f), new Vector3(0.52f, 0.13f, 0.52f), spWarm, 12, false);
                g.Solid(2.12f, 2.68f, 2.17f, 2.73f, 0f, 0.48f, spStone);
                Planter(7.6f, 9.7f, 0.1f, 0.75f, 0.5f, 17);
                Planter(8.9f, 9.7f, 3.0f, 3.75f, 0.5f, 19);
                break;
            default:    // the weather: a mast of instruments, a screen of readings, spares
            {
                Vector3 t = g.At(8.2f, 1.9f, 0f);
                RE4Kit.Tube(t, t + Vector3.up * 0.12f, 0.36f, spDark, 16);
                RE4Kit.Tube(t, t + Vector3.up * 3.2f, 0.045f, spPearl, 9);
                g.Solid(8.0f, 8.4f, 1.7f, 2.1f, 0f, 2f, spPearl);
                RE4Kit.Tube(t + Vector3.up * 2.6f - g.Along * 0.5f, t + Vector3.up * 2.6f + g.Along * 0.5f, 0.02f, spSteel, 6);
                for (int i = 0; i < 5; i++) RE4Kit.Tube(t + Vector3.up * (1.5f + i * 0.09f), t + Vector3.up * (1.55f + i * 0.09f), 0.13f, spPearl, 14, true, false);
                RE4Kit.Tube(t + Vector3.up * 2.62f + g.Along * 0.5f, t + Vector3.up * 2.85f + g.Along * 0.5f, 0.05f, spCopper, 9);
                var cups = RE4Kit.Part("SpireCups", null, () =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 d = Quaternion.Euler(0f, 120f * i, 0f) * Vector3.forward;
                        RE4Kit.Tube(Vector3.zero, d * 0.32f, 0.01f, spSteel, 5);
                        RE4Kit.Ball(d * 0.36f, 0.06f, spRed, 9, false);
                    }
                });
                cups.position = t + Vector3.up * 3.24f;
                cups.gameObject.AddComponent<RE4Spin>().degreesPerSecond = 210f;
                g.Block(6.3f, 7.3f, 0.1f, 0.6f, 0f, 1.0f, spDark);
                Screen(g.At(6.8f, 0.4f, 1.42f), g.Out + Vector3.up * 0.1f, 0.9f, 0.6f);
                foreach (var (u, v, w) in new[] { (1.2f, 0.15f, 0.8f), (2.1f, 0.15f, 0.65f), (0.9f, 3.0f, 0.7f) })
                {
                    g.Block(u, u + w, v, v + w, 0f, w, spPearl);
                    g.Draw(u - 0.005f, u + w + 0.005f, v - 0.005f, v + w + 0.005f, w * 0.42f, w * 0.47f, spEdge, 0f, false);
                }
                break;
            }
        }
    }

    /// <summary>The underside of a deck: ribs across it, a line of light, and brackets back to the glass.</summary>
    static void Soffit(Leg g, float u0, float u1)
    {
        for (float u = u0 + 0.4f; u < u1; u += 1.6f)
        {
            g.Draw(u - 0.05f, u + 0.05f, 0.05f, DeckOut - 0.2f, -DeckThick - 0.16f, -DeckThick, spDark);
            RE4Kit.Beam(g.At(u, 0.05f, -DeckThick - 1.3f), g.At(u, 2.5f, -DeckThick - 0.12f), 0.07f, 0.12f, spPearl);
            g.Draw(u - 0.09f, u + 0.09f, 0f, 0.07f, -DeckThick - 1.45f, -DeckThick - 0.05f, spPearl);
        }
        g.Draw(u0 + 0.3f, u1 - 0.3f, 3.1f, 3.16f, -DeckThick - 0.19f, -DeckThick - 0.16f, spWhite, 0f, false);
    }

    // ------------------------------------------------------------------ The two bare sides

    /// <summary>A dish on its back, looking <paramref name="way"/>, with its horn on three legs.</summary>
    static void Dish(Vector3 c, Vector3 way, float r)
    {
        RE4Kit.Lathe(c, way, spPearl, 22, true, true, 1f, V2(0.05f, -0.04f), V2(r * 0.5f, r * 0.06f), V2(r, r * 0.3f), V2(r * 1.02f, r * 0.32f), V2(r * 0.97f, r * 0.31f), V2(r * 0.5f, r * 0.09f), V2(0f, 0.01f));
        Vector3 horn = c + way * r * 0.95f, side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
        for (int i = 0; i < 3; i++)
            RE4Kit.Tube(c + way * r * 0.29f + Quaternion.AngleAxis(120f * i, way) * side * r * 0.94f, horn, 0.012f, spSteel, 5, false);
        RE4Kit.Tube(horn - way * 0.07f, horn + way * 0.06f, 0.05f, spDark, 9);
    }

    /// <summary>What hangs on the two sides of storey k that have no deck: nothing further out than 1.6 m.</summary>
    static void BareSides(int k)
    {
        var a = new Leg(k + 2, 8f + k * LegRise);
        var b = new Leg(k + 3, 8f + k * LegRise);
        switch (k)
        {
            case 0: Boxes(a, 5.4f, 41); Lantern(b); break;
            case 1: Cradle(a); Boxes(b, 3.4f, 43); break;
            case 2: Dishes(a); Turbines(b); break;
            case 3: Ducts(a, 1.0f); Dishes(b); break;
            case 4: Boxes(a, 3.4f, 47); Cradle(b); break;
            case 5: Turbines(a); Conduit(b); break;        // (b is where you come gliding in off the updraft)
            default: Dishes(a); Boxes(b, 3.4f, 53); break;
        }
    }

    /// <summary>A glass bay over the door on the roof, with a light in it for every room, one above the other.</summary>
    static void Lantern(Leg f)
    {
        const float u0 = 3.35f, u1 = 6.25f, v = 0.95f, lo = 3.1f, hi = 7.6f;
        f.Solid(u0, u1, 0f, v, lo, hi, spPearl);
        f.Draw(u0 - 0.05f, u1 + 0.05f, 0f, v + 0.05f, lo, lo + 0.14f, spPearl, 0.02f);
        f.Draw(u0 - 0.05f, u1 + 0.05f, 0f, v + 0.05f, hi - 0.14f, hi, spPearl, 0.02f);
        for (int i = 0; i < 4; i++)
        {
            float u = Mathf.Lerp(u0, u1 - 0.07f, i / 3f);
            f.Draw(u, u + 0.07f, v - 0.07f, v, lo, hi, spPearl, 0.01f);
        }
        RE4Kit.Panel(f.At((u0 + u1) * 0.5f, v - 0.03f, (lo + hi) * 0.5f), f.Out, u1 - u0, hi - lo - 0.28f, spClear);
        foreach (float s in new[] { 1f, -1f }) RE4Kit.Panel(f.At(s > 0f ? u1 - 0.02f : u0 + 0.02f, v * 0.5f, (lo + hi) * 0.5f), f.Along * s, v, hi - lo - 0.28f, spClear);
        for (int i = 0; i < Legs; i++)
        {
            float h = lo + 0.42f + i * 0.58f, w = 1.15f - 0.13f * i;
            f.Draw((u0 + u1) * 0.5f - w, (u0 + u1) * 0.5f + w, 0.4f, 0.5f, h, h + 0.16f, i % 2 == 0 ? spEdge : spWarm, 0f, false);
            f.Draw((u0 + u1) * 0.5f - w - 0.06f, (u0 + u1) * 0.5f + w + 0.06f, 0.36f, 0.54f, h - 0.04f, h, spDark, 0f, false);
        }
        f.Draw((u0 + u1) * 0.5f - 0.04f, (u0 + u1) * 0.5f + 0.04f, 0.42f, 0.48f, lo + 0.14f, hi - 0.14f, spSteel, 0f, false);
    }

    /// <summary>Air ducts and pipes up the glass, with a louvred box they run into.</summary>
    static void Ducts(Leg f, float u)
    {
        const float top = 10.2f;
        float o = u < 5f ? 1f : -1f, x0 = Mathf.Min(u, u + 0.8f), low = f.Y < 9f ? 0f : 0.4f;
        f.Solid(x0, x0 + 0.8f, 0f, 0.6f, low, top, spSteel);
        f.Draw(x0, x0 + 0.8f, 0.12f, 0.6f, low, top, spSteel, 0.02f);
        for (float h = low + 0.1f; h < top; h += 1.65f)
        {
            f.Draw(x0 - 0.05f, x0 + 0.85f, 0.08f, 0.65f, h, h + 0.09f, spDark);
            f.Draw(x0 + 0.1f, x0 + 0.18f, 0f, 0.12f, h, h + 0.09f, spDark);
            f.Draw(x0 + 0.62f, x0 + 0.7f, 0f, 0.12f, h, h + 0.09f, spDark);
        }
        float b0 = o > 0f ? x0 + 2.6f : x0 - 4.0f;
        f.Block(b0, b0 + 2.2f, 0.08f, 0.8f, 6.0f, 7.6f, spPearl);
        for (float h = 6.15f; h < 7.5f; h += 0.13f) f.Draw(b0 + 0.12f, b0 + 2.08f, 0.8f, 0.83f, h, h + 0.05f, spDark, 0f, false);
        f.Draw(o > 0f ? x0 + 0.8f : b0 + 2.2f, o > 0f ? b0 : x0, 0.2f, 0.55f, 6.5f, 7.0f, spSteel, 0.02f);
        for (int i = 0; i < 3; i++)
        {
            float p = x0 + 0.4f + o * (0.75f + i * 0.2f);
            RE4Kit.Pipe(0.055f, i == 1 ? spCopper : spDark, 7, true, f.At(p, 0.16f, low), f.At(p, 0.16f, 4.6f + i * 0.2f), f.At(p + o * (1.2f - i * 0.2f), 0.16f, 4.6f + i * 0.2f), f.At(p + o * (1.2f - i * 0.2f), 0.16f, 6f));
        }
    }

    /// <summary>Conduit flat against the fins, with nothing to catch on.</summary>
    static void Conduit(Leg f)
    {
        for (int i = 0; i < 4; i++)
        {
            float u = 1.1f + i * 0.16f, turn = 4.4f + i * 0.16f, far = 6.4f - i * 0.16f;
            RE4Kit.Pipe(0.045f, i % 2 == 0 ? spCopper : spDark, 7, true, f.At(u, 0.1f, 0.3f), f.At(u, 0.1f, turn), f.At(far, 0.1f, turn), f.At(far, 0.1f, 10.1f));
        }
        foreach (float h in new[] { 1.2f, 2.8f }) f.Draw(1.0f, 1.68f, 0.04f, 0.16f, h, h + 0.07f, spPearl);
        foreach (float u in new[] { 2.6f, 4.4f }) f.Draw(u, u + 0.07f, 0.04f, 0.16f, 4.32f, 4.96f, spPearl);
        foreach (float h in new[] { 6.4f, 8.2f, 9.6f }) f.Draw(5.82f, 6.5f, 0.04f, 0.16f, h, h + 0.07f, spPearl);
        f.Draw(0.98f, 1.7f, 0.03f, 0.16f, 0.1f, 0.4f, spDark, 0.01f);
    }

    /// <summary>A cradle for cleaning the glass, on two cables from a rail.</summary>
    static void Cradle(Leg f)
    {
        const float u0 = 3.0f, u1 = 6.4f, h = 3.6f;
        f.Block(u0, u1, 0.35f, 1.3f, h - 0.1f, h, spSteel);
        f.Lip(u0, u1, 1.3f, h);
        foreach (float y in new[] { 0.5f, 1.0f })
        {
            RE4Kit.Tube(f.At(u0, 1.27f, h + y), f.At(u1, 1.27f, h + y), 0.02f, spWarn, 6);
            foreach (float u in new[] { u0, u1 }) RE4Kit.Tube(f.At(u, 0.4f, h + y), f.At(u, 1.27f, h + y), 0.02f, spWarn, 6);
        }
        for (float u = u0; u <= u1 + 0.01f; u += 0.85f) RE4Kit.Tube(f.At(u, 1.27f, h), f.At(u, 1.27f, h + 1f), 0.02f, spWarn, 6);
        f.Solid(u0, u1, 1.24f, 1.3f, h, h + 1f, spSteel);
        f.Draw(3.0f, 6.4f, 1.3f, 1.31f, h + 0.02f, h + 0.18f, spWarn, 0f, false);
        foreach (float u in new[] { u0 + 0.25f, u1 - 0.25f })
        {
            f.Draw(u - 0.15f, u + 0.15f, 0.5f, 0.85f, h, h + 0.5f, spDark, 0.02f);
            RE4Kit.Tube(f.At(u, 0.68f, h + 0.5f), f.At(u, 0.68f, 10.7f), 0.012f, spDark, 5, false);
            f.Draw(u - 0.12f, u + 0.12f, 0f, 0.8f, 10.65f, 10.8f, spPearl);
            RE4Kit.Tube(f.At(u - 0.06f, 0.68f, 10.6f), f.At(u + 0.06f, 0.68f, 10.6f), 0.12f, spDark, 12);
        }
        f.Draw(0.6f, 9.4f, 0.3f, 0.42f, 10.8f, 10.95f, spSteel);
        for (float u = 0.8f; u < 9.4f; u += 1.6f) f.Draw(u - 0.05f, u + 0.05f, 0f, 0.36f, 10.8f, 10.92f, spDark);
        // Bucket, squeegee, and the clean swathe it leaves
        RE4Kit.Tube(f.At(4.4f, 0.9f, h), f.At(4.4f, 0.9f, h + 0.3f), 0.13f, spTeal, 12, true, true, 0.16f);
        RE4Kit.Tube(f.At(5.0f, 0.5f, h + 0.02f), f.At(5.5f, 0.42f, h + 1.4f), 0.015f, spWood, 5);
        f.Draw(5.2f, 5.75f, 0.38f, 0.42f, h + 1.38f, h + 1.44f, spDark);
        RE4Kit.Panel(f.At(4.7f, 0.02f, 7.2f), f.Out, 3.2f, 6.2f, spClear);
    }

    /// <summary>Dishes of three sizes on arms from the fins.</summary>
    static void Dishes(Leg f)
    {
        foreach (var (u, h, r, up, along) in new[] { (2.4f, 7.4f, 0.75f, 0.5f, -0.35f), (5.6f, 5.2f, 0.55f, 0.25f, 0.4f), (7.2f, 7.9f, 0.62f, 0.7f, 0.2f), (3.9f, 3.4f, 0.42f, 0.1f, -0.1f) })
        {
            Vector3 way = (f.Out + Vector3.up * up + f.Along * along).normalized, c = f.At(u, 0.62f, h);
            RE4Kit.Tube(f.At(u, 0.05f, h - 0.5f), c - Vector3.up * 0.05f, 0.035f, spSteel, 7);
            RE4Kit.Tube(f.At(u, 0.05f, h + 0.15f), c, 0.028f, spSteel, 7);
            f.Draw(u - 0.09f, u + 0.09f, 0f, 0.08f, h - 0.65f, h + 0.3f, spDark, 0.01f);
            RE4Kit.Ball(c, 0.09f, spDark, 10);
            Dish(c + way * 0.08f, way, r);
        }
        RE4Kit.Pipe(0.02f, spDark, 5, false, f.At(2.4f, 0.1f, 6.8f), f.At(2.4f, 0.1f, 2.6f), f.At(7.2f, 0.1f, 2.6f), f.At(7.2f, 0.1f, 7.2f));
        foreach (float u in new[] { 8.7f, 8.95f }) { RE4Kit.Tube(f.At(u, 0.5f, 3f), f.At(u, 0.5f, 9.5f - (u - 8.7f) * 6f), 0.02f, spPearl, 6); foreach (float h in new[] { 3.4f, 6f }) RE4Kit.Tube(f.At(u, 0.05f, h), f.At(u, 0.5f, h), 0.02f, spSteel, 5); }
    }

    /// <summary>Two small wind turbines that turn on upright shafts.</summary>
    static void Turbines(Leg f)
    {
        foreach (var (u, h, spin) in new[] { (2.8f, 2.6f, 95f), (7.2f, 5.6f, -80f) })
        {
            const float tall = 3f, rad = 0.52f, v = 0.85f;
            foreach (float y in new[] { h - 0.12f, h + tall + 0.12f })
            {
                RE4Kit.Tube(f.At(u - 0.5f, 0.03f, y), f.At(u, v, y), 0.035f, spPearl, 7);
                RE4Kit.Tube(f.At(u + 0.5f, 0.03f, y), f.At(u, v, y), 0.035f, spPearl, 7);
                RE4Kit.Tube(f.At(u, v, y - 0.09f), f.At(u, v, y + 0.09f), 0.09f, spDark, 12);
            }
            var t = RE4Kit.Part("SpireTurbine", null, () =>
            {
                RE4Kit.Tube(Vector3.zero, Vector3.up * tall, 0.04f, spSteel, 9);
                for (int i = 0; i < 3; i++)
                {
                    const int n = 9;
                    var rings = new Vector3[n + 1][];
                    for (int j = 0; j <= n; j++)
                    {
                        float y = j / (float)n;
                        var q = Quaternion.Euler(0f, i * 120f + y * 110f, 0f);
                        float r = rad * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.9f, y)));
                        Vector3 c = Vector3.up * (0.08f + y * (tall - 0.16f)) + q * Vector3.forward * r;
                        Vector3 x = q * Vector3.right * 0.13f, z = q * Vector3.forward * 0.014f;
                        rings[j] = new[] { c - x, c + z, c + x, c - z };
                    }
                    RE4Kit.Loft(rings, spPearl, 1f, 60f, true, true);
                    foreach (float y in new[] { 0.25f, 0.75f })
                    {
                        var q = Quaternion.Euler(0f, i * 120f + y * 110f, 0f);
                        float r = rad * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.9f, y)));
                        RE4Kit.Tube(Vector3.up * (0.08f + y * (tall - 0.16f)), Vector3.up * (0.08f + y * (tall - 0.16f)) + q * Vector3.forward * r, 0.016f, spSteel, 5);
                    }
                }
            });
            t.position = f.At(u, v, h);
            t.gameObject.AddComponent<RE4Spin>().degreesPerSecond = spin;
        }
    }

    /// <summary>Window boxes across the glass, spilling over. The first is at height h, two more above it.</summary>
    static void Boxes(Leg f, float h, int seed)
    {
        for (int row = 0; row < 3; row++)
        {
            float y = h + row * 2.2f, u0 = row == 1 ? 4.2f : 0.9f, u1 = row == 1 ? 9.1f : 5.6f;
            if (y > 10f) break;
            f.Block(u0, u1, 0.05f, 0.55f, y - 0.42f, y, spPearl);
            f.Draw(u0 + 0.05f, u1 - 0.05f, 0.1f, 0.5f, y, y + 0.01f, spSoil, 0f, false);
            f.Lip(u0 + 0.05f, u1 - 0.05f, 0.56f, y);
            foreach (float u in new[] { u0 + 0.4f, u1 - 0.4f }) RE4Kit.Beam(f.At(u, 0.02f, y - 0.9f), f.At(u, 0.45f, y - 0.42f), 0.06f, 0.08f, spDark);
            int n = Mathf.RoundToInt((u1 - u0) / 0.55f);
            for (int i = 0; i < n; i++)
            {
                float u = u0 + (i + 0.5f) * (u1 - u0) / n;
                if ((i + row) % 3 == 1) Fronds(f.At(u, 0.3f, y), 0.7f, 7, seed + row * 20 + i); else Bush(f.At(u, 0.3f, y - 0.06f), 0.5f, seed + row * 20 + i, 3);
                if (i % 2 == 0) Trailer(f.At(u, 0.56f, y - 0.02f), 0.6f + 0.9f * RE4Streets.Hash(seed + row, i, 787), seed + i);
            }
        }
    }

    // ------------------------------------------------------------------ The top

    /// <summary>The storm room's furniture: consoles at the windows, racks, a jar of lightning, and a pattern round the stand.</summary>
    static void DressStormRoom()
    {
        var r = new Bay(Legs);              // a runs from −4 here: the room hangs out to the west
        // Desk along the west windows
        r.Block(-3.45f, -2.75f, 1.2f, 8.4f, 0f, 0.78f, spTeal);
        r.Draw(-3.5f, -2.65f, 1.15f, 8.45f, 0.78f, 0.84f, spPearl, 0.015f, true);
        r.Solid(-3.5f, -2.65f, 1.15f, 8.45f, 0.78f, 0.84f, spPearl);
        r.Draw(-2.66f, -2.645f, 1.2f, 8.4f, 0.795f, 0.825f, spEdge);
        for (int i = 0; i < 6; i++)
        {
            Screen(r.At(-3.25f, 1.85f + i * 1.16f, 1.22f), new Vector3(1f, 0.1f, 0f), 0.95f, 0.55f);
            r.Draw(-2.98f, -2.78f, 1.5f + i * 1.16f, 2.1f + i * 1.16f, 0.84f, 0.86f, spDark, 0.005f);
            for (int j = 0; j < 5; j++) r.Draw(-2.95f, -2.9f, 1.55f + i * 1.16f + j * 0.11f, 1.6f + i * 1.16f + j * 0.11f, 0.86f, 0.868f, j == i % 5 ? spWarm : spWhite);
        }
        foreach (float b in new[] { 2.6f, 4.9f, 7.2f })
        {
            Vector3 p = r.At(-2.1f, b, 0f);
            RE4Kit.Tube(p, p + Vector3.up * 0.44f, 0.035f, spSteel, 8);
            RE4Kit.Tube(p, p + Vector3.up * 0.03f, 0.24f, spDark, 14);
            RE4Kit.Box(p + Vector3.up * 0.47f, new Vector3(0.44f, 0.08f, 0.44f), Quaternion.identity, spCloth, 1f, true, RE4Kit.Side.None, 0.03f);
            RE4Kit.Box(p + new Vector3(0.2f, 0.8f, 0f), new Vector3(0.05f, 0.5f, 0.4f), Quaternion.Euler(0f, 0f, -6f), spCloth, 1f, true, RE4Kit.Side.None, 0.02f);
        }
        // Racks along the north
        for (int i = 0; i < 4; i++)
        {
            float a = -2.2f + i * 0.78f;
            r.Block(a, a + 0.72f, 0.42f, 1.0f, 0f, 2.1f, spDark);
            for (int j = 0; j < 7; j++)
            {
                r.Draw(a + 0.05f, a + 0.67f, 1.0f, 1.01f, 0.2f + j * 0.26f, 0.4f + j * 0.26f, spSteel);
                r.Draw(a + 0.5f, a + 0.54f, 1.01f, 1.018f, 0.27f + j * 0.26f, 0.31f + j * 0.26f, (i * 3 + j) % 5 == 0 ? spWarm : spWhite);
                r.Draw(a + 0.58f, a + 0.62f, 1.01f, 1.018f, 0.27f + j * 0.26f, 0.31f + j * 0.26f, (i + j) % 3 == 0 ? spEdge : spWhite);
            }
        }
        // The jar: a bolt that was caught, still in there
        Vector3 c = r.At(3.6f, 1.5f, 0f);
        r.Solid(3.0f, 4.2f, 0.9f, 2.1f, 0f, 3.1f, spSteel);
        RE4Kit.Lathe(c, Vector3.up, spPearl, 22, false, true, 1f, V2(0.62f, 0f), V2(0.62f, 0.4f), V2(0.52f, 0.46f), V2(0.52f, 0.52f), V2(0f, 0.52f));
        RE4Kit.Lathe(c + Vector3.up * 2.6f, Vector3.up, spPearl, 22, false, true, 1f, V2(0f, 0f), V2(0.52f, 0f), V2(0.52f, 0.06f), V2(0.62f, 0.12f), V2(0.62f, 0.4f), V2(0f, 0.5f));
        RE4Kit.Tube(c + Vector3.up * 0.52f, c + Vector3.up * 2.6f, 0.48f, spClear, 22, false, false);
        for (int i = 0; i < 6; i++) { Vector3 d = Quaternion.Euler(0f, 60f * i, 0f) * Vector3.forward * 0.55f; RE4Kit.Tube(c + d + Vector3.up * 0.4f, c + d + Vector3.up * 2.7f, 0.022f, spCopper, 7, false); }
        Vector3 prev = c + Vector3.up * 0.55f;
        for (int i = 1; i <= 9; i++)
        {
            Vector3 p = c + new Vector3(0.22f * (RE4Streets.Hash(i, 1, 791) - 0.5f), 0.55f + i * 0.225f, 0.22f * (RE4Streets.Hash(i, 2, 791) - 0.5f));
            RE4Kit.Tube(prev, p, 0.022f, spBeacon, 6, false, false);
            prev = p;
        }
        RE4Kit.Pipe(0.06f, spCopper, 8, true, c + Vector3.up * 3.05f, c + Vector3.up * 5.5f, r.At(3.6f, 0.45f, 5.5f), r.At(3.6f, 0.45f, 8.9f));
        // Rings in the floor round the stand, and a spoke to each corner
        Vector3 m = r.At(0.9f, 5f, 0.013f);
        foreach (var (rad, n) in new[] { (2.05f, 40), (2.7f, 48) })
            for (int i = 0; i < n; i++)
            {
                if (rad > 2.5f && i % 4 == 0) continue;
                var q = Quaternion.Euler(0f, i * 360f / n, 0f);
                RE4Kit.Box(m + q * Vector3.forward * rad, new Vector3(rad * 6.2832f / n * 0.94f, 0.006f, 0.05f), q, rad > 2.5f ? spPearl : spEdge, 1f, false);
            }
        for (int i = 0; i < 12; i++)
        {
            var q = Quaternion.Euler(0f, i * 30f, 0f);
            RE4Kit.Box(m + q * Vector3.forward * 2.38f, new Vector3(0.04f, 0.006f, 0.42f), q, spPearl, 1f, false);
        }
        // Ceiling: ribs out from over the stand, and long lights
        for (int i = 0; i < 16; i++)
        {
            var q = Quaternion.Euler(0f, 11.25f + i * 22.5f, 0f);
            RE4Kit.Box(r.At(0.9f, 5f, RoomHeight - 0.05f) + q * Vector3.forward * 2.6f, new Vector3(0.06f, 0.1f, 0.7f), q, spPearl, 1f, false);
        }
        foreach (float b in new[] { 1.2f, 8.8f }) r.Draw(-3f, 5.2f, b - 0.05f, b + 0.05f, RoomHeight - 0.05f, RoomHeight, spWhite);
        r.Draw(6.2f, 9.2f, 6.5f, 6.6f, RoomHeight - 0.05f, RoomHeight, spWhite);
        // Under it all: the hanging floor has ribs, brackets and lights below like the decks
        Soffit(new Leg(0, SpireTop), 0f, 10f);
        // Terrace: planters either side of the door, clear of the climb and the cables
        var south = new Leg(3, SpireTop);
        foreach (float u in new[] { 11.0f })
        {
            south.Block(u, u + 1.6f, 0.1f, 0.6f, 0f, 0.5f, spPearl);
            for (int i = 0; i < 3; i++) Fronds(south.At(u + 0.3f + i * 0.5f, 0.35f, 0.45f), 0.8f, 8, 70 + i);
        }
    }

    /// <summary>
    /// The storm collector: three great rings about the needle, one inside another, each turning at its own slow pace.
    /// </summary>
    static void SpireRings(Vector3 centre)
    {
        void Ring(float r, float tilt, float yaw, float speed, Material m)
        {
            var hold = new GameObject("StormRing").transform;
            hold.position = centre;
            hold.rotation = Quaternion.Euler(tilt, yaw, 0f);
            var ring = RE4Kit.Part("Ring", hold, () =>
            {
                RE4Kit.Lathe(Vector3.down * 0.14f, Vector3.up, m, 64, false, true, 2f, V2(r - 0.16f, 0f), V2(r + 0.1f, 0f), V2(r + 0.16f, 0.14f), V2(r + 0.1f, 0.28f), V2(r - 0.16f, 0.28f), V2(r - 0.16f, 0f));
                int n = Mathf.RoundToInt(r * 5f);
                for (int i = 0; i < n; i++)
                {
                    var q = Quaternion.Euler(0f, i * 360f / n, 0f);
                    bool node = i % 5 == 0;
                    RE4Kit.Box(q * Vector3.forward * (r + 0.165f), new Vector3(r * 6.2832f / n * 0.7f, 0.05f, 0.03f), q, spEdge, 1f, false);
                    if (!node) continue;
                    RE4Kit.Box(q * Vector3.forward * r, new Vector3(0.3f, 0.42f, 0.46f), q, spDark, 1f, false, RE4Kit.Side.None, 0.04f);
                    RE4Kit.Tube(q * Vector3.forward * (r - 0.2f), q * Vector3.forward * (r - 0.75f), 0.035f, spCopper, 7, true, false, 0.012f);
                }
            });
            ring.gameObject.AddComponent<RE4Spin>().degreesPerSecond = speed;
        }
        Ring(4.7f, 12f, 20f, 7f, spPearl);
        Ring(3.6f, -24f, 75f, -10f, spTeal);
        Ring(2.6f, 38f, 140f, 14f, spPearl);
    }
}

/// <summary>
/// Keeps the inside of the spire cheap: each room's furniture and lamps are switched off while you're too far away to see them.
/// Also throws the odd spark across the hall of columns.
/// </summary>
public class RE4SpireRooms : MonoBehaviour
{
    sealed class Room
    {
        public Vector3 middle;
        public GameObject detail;
        public Light[] lamps;
        public bool on = true;
    }

    const float Near = 70f;
    readonly List<Room> rooms = new List<Room>();
    Vector3[] sparks;
    int sparkRoom;
    float nextLook, nextSpark;

    public void Add(Vector3 middle, GameObject detail, params Light[] lamps) =>
        rooms.Add(new Room { middle = middle, detail = detail, lamps = lamps });

    /// <summary>Points that sparks jump between, in the room added last.</summary>
    public void SparkBetween(params Vector3[] points) { sparks = points; sparkRoom = rooms.Count - 1; }

    void Update()
    {
        var cam = Camera.main;
        if (!cam) return;
        Vector3 eye = cam.transform.position;
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.2f;
            foreach (var r in rooms)
            {
                bool on = (eye - r.middle).sqrMagnitude < Near * Near * (r.on ? 1.1f : 1f);
                if (on == r.on) continue;
                r.on = on;
                if (r.detail) r.detail.SetActive(on);
                foreach (var l in r.lamps) if (l) l.enabled = on;
            }
        }
        if (sparks == null || Time.time < nextSpark || !rooms[sparkRoom].on) return;
        nextSpark = Time.time + Random.Range(0.25f, 1.6f);
        int a = Random.Range(0, sparks.Length), b = (a + Random.Range(1, sparks.Length)) % sparks.Length;
        RE4Lightning.Strike(sparks[a], sparks[b], 0.16f, 0.22f, new Color(0.72f, 0.7f, 1f), 1);
    }
}
