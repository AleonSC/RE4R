using UnityEngine;

/// <summary>
/// The Stormglass Spire: a slender glass tower in the middle of the city, up through the market hall's roof, caged in
/// four masts that lean together over the top.
/// <para>
/// L-shaped decks wind up it clockwise, 12 m apart, each covering two sides. The way up from one to the next is over the
/// first of its two sides, which the deck above leaves open, and every one asks for something else: ledges, a wall run
/// and a pole, swing bars, a zipline and wall climbs, an updraft, leaps between holds, then wall to wall. Anything
/// to hold on to has a glowing edge. A lift inside (<see cref="RE4Lift"/>) goes straight from the hall to the top room,
/// where the suit is (<see cref="RE4SuitStand"/>).
/// </para>
/// </summary>
public static partial class RE4CityBlock
{
    /// <summary>The glass shaft, in plan coordinates.</summary>
    const float SpireX0 = 57.5f, SpireX1 = 67.5f, SpireS0 = 40f, SpireS1 = 50f;
    /// <summary>Hall roof to the first deck, deck to deck, and how far they stand out.</summary>
    const float LegRise = 12f, DeckOut = 4f, DeckThick = 0.5f;
    const int Legs = 7;
    /// <summary>Floor of the top room.</summary>
    public const float SpireTop = 8f + Legs * LegRise;
    const float RoomHeight = 9f;
    /// <summary>The lift shaft, in the north-east corner of the glass one.</summary>
    const float ShaftX = 63.4f, ShaftS = 40.7f, ShaftSize = 3.4f;

    static Material spGlass, spClear, spPearl, spTeal, spDark, spEdge, spFloor, spBeacon;

    static void SpireMaterials()
    {
        var face = CurtainWall(out var lit);
        spGlass = RE4Streets.Textured(face, Color.white, 0.88f);
        spGlass.EnableKeyword("_EMISSION");
        spGlass.SetTexture("_EmissionMap", lit);
        RE4Surfaces.Timed(spGlass, "_EmissionColor", new Color(0.62f, 0.78f, 1f) * 0.9f, new Color(0.04f, 0.05f, 0.06f));
        spPearl = Prims.Lit(new Color(0.74f, 0.77f, 0.79f));
        RE4Streets.SetGloss(spPearl, 0.62f);
        spTeal = Prims.Lit(new Color(0.055f, 0.15f, 0.175f));
        RE4Streets.SetGloss(spTeal, 0.75f);
        spDark = Prims.Lit(new Color(0.05f, 0.06f, 0.075f));
        RE4Streets.SetGloss(spDark, 0.5f);
        spFloor = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.36f, 0.42f, 0.45f), 0.55f);
        spEdge = Glowing(new Color(0.35f, 0.3f, 0.6f), new Color(0.72f, 0.62f, 1f) * 2.6f, new Color(0.72f, 0.62f, 1f) * 1.1f);
        spBeacon = Glowing(new Color(0.8f, 0.85f, 1f), new Color(0.75f, 0.8f, 1f) * 6f, new Color(0.75f, 0.8f, 1f) * 2.5f);
        // Glass you can see through: thin, additive, so it reads as a sheen
        spClear = RE4Surfaces.Glow(Texture2D.whiteTexture, Color.white);
        RE4Surfaces.Timed(spClear, "_Color", new Color(0.35f, 0.55f, 0.75f, 0.035f), new Color(0.6f, 0.8f, 0.9f, 0.07f));
        Sfx.SetSurface(Sfx.Surface.Metal, spPearl, spTeal, spDark, spEdge);
    }

    static Material Glowing(Color c, Color night, Color day)
    {
        var m = Prims.Lit(c);
        m.EnableKeyword("_EMISSION");
        RE4Surfaces.Timed(m, "_EmissionColor", night, day);
        return m;
    }

    /// <summary>Dark glass between slim pearl bars, 8 × 4 panes to the repeat (1.5 × 3 m each); <paramref name="glow"/> has the lit ones.</summary>
    static Texture2D CurtainWall(out Texture2D glow)
    {
        const int n = 512, nx = 8, ny = 4, cw = n / nx, ch = n / ny;
        var px = new Color[n * n];
        var lit = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int cx = x / cw, cy = y / ch, lx = x % cw, ly = y % ch;
                bool bar = lx < 3 || ly < 5, spandrel = ly >= 5 && ly < 26;
                float cloud = RE4Streets.Fbm(x / (float)n, y / (float)n, 3, 5, 701), tone = 0.75f + 0.5f * RE4Streets.Hash(cx, cy, 703);
                Color c = bar ? new Color(0.5f, 0.54f, 0.56f) : spandrel ? new Color(0.045f, 0.1f, 0.115f)
                        : Color.Lerp(new Color(0.05f, 0.13f, 0.155f), new Color(0.13f, 0.27f, 0.3f), cloud * ly / ch) * tone;
                c.a = 1f;
                px[y * n + x] = c;
                float on = RE4Streets.Hash(cx, cy, 705);
                lit[y * n + x] = !bar && !spandrel && on > 0.8f ? Color.white * (0.25f + 0.75f * ly / ch) * (on > 0.93f ? 1f : 0.4f) : Color.black;
            }
        glow = RE4Streets.Finish(lit, n, n);
        return RE4Streets.Finish(px, n, n);
    }

    // ------------------------------------------------------------------ One side of the spire

    /// <summary>
    /// Frame of one leg of the climb: u runs along the side it starts on (clockwise seen from above), v out from the glass,
    /// h up from the deck it starts on, all in metres. The glass is at v = 0 for u 0–10; the deck above has its edge at
    /// v = 0 for u 10–14.
    /// </summary>
    readonly struct Leg
    {
        readonly float x0, s0, ux, us, vx, vs;
        public readonly float Y;

        /// <param name="side">0 west, 1 north, 2 east, 3 south.</param>
        public Leg(int side, float y)
        {
            side &= 3;
            x0 = side == 0 || side == 1 ? SpireX0 : SpireX1;
            s0 = side == 0 || side == 3 ? SpireS1 : SpireS0;
            ux = side == 1 ? 1f : side == 3 ? -1f : 0f;
            us = side == 0 ? -1f : side == 2 ? 1f : 0f;
            vx = side == 0 ? -1f : side == 2 ? 1f : 0f;
            vs = side == 1 ? -1f : side == 3 ? 1f : 0f;
            Y = y;
        }

        public Vector3 At(float u, float v, float h) => P(x0 + ux * u + vx * v, s0 + us * u + vs * v, Y + h);
        public Vector3 Along => new Vector3(ux, 0f, -us);
        public Vector3 Out => new Vector3(vx, 0f, -vs);

        void Rect(float u0, float u1, float v0, float v1, out float x, out float s, out float w, out float d)
        {
            float xa = x0 + ux * u0 + vx * v0, xb = x0 + ux * u1 + vx * v1, sa = s0 + us * u0 + vs * v0, sb = s0 + us * u1 + vs * v1;
            x = Mathf.Min(xa, xb); s = Mathf.Min(sa, sb);
            w = Mathf.Abs(xb - xa); d = Mathf.Abs(sb - sa);
        }

        public void Draw(float u0, float u1, float v0, float v1, float h0, float h1, Material m, float bevel = 0f, bool shadow = true, float tile = 1.5f)
        {
            Rect(u0, u1, v0, v1, out float x, out float s, out float w, out float d);
            RE4Kit.Box(x, s, w, d, h1 - h0, m, Y + h0, tile, false, shadow, RE4Kit.Side.None, bevel);
        }

        public GameObject Solid(float u0, float u1, float v0, float v1, float h0, float h1, Material m)
        {
            Rect(u0, u1, v0, v1, out float x, out float s, out float w, out float d);
            var go = RE4Kit.Solid(x, s, w, d, h1 - h0, Y + h0, m);
            go.name = "Spire";
            return go;
        }

        /// <summary>A solid block.</summary>
        public void Block(float u0, float u1, float v0, float v1, float h0, float h1, Material m, float bevel = 0.03f, float tile = 1.5f)
        {
            Draw(u0, u1, v0, v1, h0, h1, m, bevel, true, tile);
            Solid(u0, u1, v0, v1, h0, h1, m);
        }

        /// <summary>The light along a lip, facing out (from u0 to u1) at its top edge.</summary>
        public void Lip(float u0, float u1, float v, float h) => Draw(u0, u1, v - 0.02f, v + 0.02f, h - 0.09f, h - 0.03f, spEdge, 0f, false);
        /// <summary>The same along the end of something, facing back or on along the side.</summary>
        public void EndLip(float u, float v0, float v1, float h) => Draw(u - 0.02f, u + 0.02f, v0, v1, h - 0.09f, h - 0.03f, spEdge, 0f, false);

        /// <summary>A ledge standing out from the glass (or on its own), its top at h, lit round the edge, on a bracket.</summary>
        public void Shelf(float u0, float u1, float v0, float v1, float h, float thick = 0.35f, bool bracket = true)
        {
            Block(u0, u1, v0, v1, h - thick, h, spPearl);
            Lip(u0 + 0.05f, u1 - 0.05f, v1 + 0.005f, h);
            EndLip(u0 - 0.005f, v0 + 0.05f, v1 - 0.05f, h);
            EndLip(u1 + 0.005f, v0 + 0.05f, v1 - 0.05f, h);
            if (!bracket || v0 > 0.01f) return;
            foreach (float u in new[] { u0 + 0.3f, u1 - 0.3f })
                RE4Kit.Beam(At(u, 0f, h - thick - Mathf.Min(1.2f, v1 * 0.7f)), At(u, v1 * 0.8f, h - thick), 0.08f, 0.1f, spDark);
        }

        /// <summary>Something for your fingers: a bar of pearl 16 cm deep across the wall at v, with light along it.</summary>
        public void Grip(float u0, float u1, float h, float v = 0f)
        {
            Block(u0, u1, v, v + 0.16f, h - 0.16f, h, spPearl, 0.02f);
            Draw(u0 + 0.04f, u1 - 0.04f, v + 0.155f, v + 0.17f, h - 0.1f, h - 0.05f, spEdge, 0f, false);
        }

        /// <summary>A pole or bar to climb.</summary>
        public void Bar(float u0, float v0, float h0, float u1, float v1, float h1, float r = 0.045f) =>
            RE4CityBlock.Bar(At(u0, v0, h0), At(u1, v1, h1), r, spPearl, 8);

        /// <summary>A swing bar on two arms from the glass, square to it.</summary>
        public void Swing(float u, float h, float v0 = 0.5f, float v1 = 3.7f)
        {
            Vector3 a = At(u, v0, h), b = At(u, v1, h);
            var go = new GameObject("SwingBar");
            var bar = go.AddComponent<RE4Bar>();
            bar.A = a;
            bar.B = b;
            RE4Kit.Tube(At(u, 0f, h), At(u, v1 + 0.1f, h), 0.035f, spPearl, 10);
            RE4Kit.Ball(At(u, v1 + 0.12f, h), 0.075f, spEdge, 10, false);
            foreach (float k in new[] { -0.9f, 0.9f }) RE4Kit.Tube(At(u + k, 0f, h + 1.3f), At(u, v0 - 0.12f, h), 0.025f, spDark, 6);
            RE4Kit.Tube(At(u, 0f, h + 2.4f), At(u, v1 + 0.05f, h + 0.03f), 0.014f, spDark, 5);
        }

        /// <summary>Floor of a deck, its top at h = 0: teal above and below, a pearl edge with the light in it.</summary>
        public void Floor(float u0, float u1, float v0, float v1, bool lipOut = true)
        {
            Solid(u0, u1, v0, v1, -DeckThick, 0f, spFloor);
            Draw(u0, u1, v0, v1, -0.06f, 0f, spFloor, 0f, true, 4f);
            Draw(u0 + 0.05f, u1 - 0.05f, v0, v1 - 0.05f, -DeckThick, -0.06f, spTeal);
            Draw(u0, u1, v1 - 0.12f, v1 + 0.02f, -DeckThick - 0.05f, -0.0f, spPearl, 0.02f);
            if (lipOut) Lip(u0 + 0.05f, u1 - 0.05f, v1 + 0.025f, -0.06f);
        }

        /// <summary>Edge of a deck's floor facing back (or on) along the side, where you leave it or land on it.</summary>
        public void FloorEnd(float u, float v0, float v1)
        {
            Draw(u - 0.06f, u + 0.06f, v0, v1, -DeckThick - 0.05f, 0.002f, spPearl, 0.01f);
            Draw(u - 0.075f, u + 0.075f, v0 + 0.05f, v1 - 0.05f, -0.16f, -0.1f, spEdge, 0f, false);
            for (float v = v0 + 0.15f; v < v1 - 0.3f; v += 0.6f) Draw(u - 0.28f, u + 0.28f, v, v + 0.3f, 0.001f, 0.005f, yellow, 0f, false);
        }
    }

    static Leg LegAt(int k) => new Leg(k, 8f + k * LegRise);

    // ------------------------------------------------------------------ The whole thing

    static void BuildSpire()
    {
        SpireMaterials();
        SpireShaft();
        SpireMasts();
        for (int k = 1; k < Legs; k++) SpireDeck(k);
        LegLedges(LegAt(0));
        LegWallRun(LegAt(1));
        LegSwingBars(LegAt(2));
        LegCable(LegAt(3));
        LegUpdraft(LegAt(4));
        LegLeaps(LegAt(5));
        LegWallToWall(LegAt(6));
        SpireRoom();
        SpireCrown();

        // Down again, fast. (They drop steeply, so they start right at the edge: any further in and your legs catch on it.)
        RE4Zipline.Create(P(20.5f, 20.5f, 23.4f), P(53.7f, 52.6f, SpireTop));       // to the clock tower
        RE4Zipline.Create(P(62.5f, 58.3f, SpireTop), P(62.5f, 106f, 16f));        // to the roofs across Canal Road
    }

    /// <summary>The glass shaft from the hall floor to the top room, the lift shaft in it, and the lobby at its foot.</summary>
    static void SpireShaft()
    {
        const float x0 = SpireX0, x1 = SpireX1, s0 = SpireS0, s1 = SpireS1, lobby = 6f, wall = 0.6f;
        // Solid all the way up but for the lift shaft: four blocks round it
        void Ring(float y, float h)
        {
            Solid(x0, s0, ShaftX - x0, s1 - s0, h, spTeal, y);
            Solid(ShaftX + ShaftSize, s0, x1 - ShaftX - ShaftSize, s1 - s0, h, spTeal, y);
            Solid(ShaftX, s0, ShaftSize, ShaftS - s0, h, spTeal, y);
            Solid(ShaftX, ShaftS + ShaftSize, ShaftSize, s1 - ShaftS - ShaftSize, h, spTeal, y);
        }
        Ring(lobby, SpireTop - lobby);

        // The glass, in storeys
        for (float y = lobby; y < SpireTop - 0.1f; y += 12f)
        {
            float h = Mathf.Min(12f, SpireTop - y);
            RE4Kit.Box(x0, s0, x1 - x0, s1 - s0, h, spGlass, y, 12f, false, true, RE4Kit.Side.Top | RE4Kit.Side.Bottom);
        }
        // Slim ribs up it (too shallow to hold on to) and a band at every deck
        foreach (float a in new[] { 0.02f, 3.32f, 6.62f, 9.92f })
        {
            RE4Kit.Box(x0 + a, s0 - 0.03f, 0.06f, s1 - s0 + 0.06f, SpireTop - 8f, spPearl, 8f, 1.5f, false, false);
            RE4Kit.Box(x0 - 0.03f, s0 + a, x1 - x0 + 0.06f, 0.06f, SpireTop - 8f, spPearl, 8f, 1.5f, false, false);
        }
        for (int k = 1; k < Legs; k++)
            RE4Kit.Box(x0 - 0.035f, s0 - 0.035f, x1 - x0 + 0.07f, s1 - s0 + 0.07f, 0.5f, spPearl, 8f + k * LegRise - 0.5f, 1.5f, false, false);

        // Lift shaft lining, with a light running up its back
        foreach (var (lx, ls, lw, ld) in new[] { (ShaftX, ShaftS, 0.02f, ShaftSize), (ShaftX + ShaftSize - 0.02f, ShaftS, 0.02f, ShaftSize),
                                                 (ShaftX, ShaftS, ShaftSize, 0.02f), (ShaftX, ShaftS + ShaftSize - 0.02f, ShaftSize, 0.02f) })
            RE4Kit.Box(lx, ls, lw, ld, SpireTop - lobby, spDark, lobby, 3f, false, false);
        for (float y = lobby + 1f; y < SpireTop - 1f; y += 4f)
            RE4Kit.Box(ShaftX + 0.02f, ShaftS + ShaftSize - 0.05f, ShaftSize - 0.04f, 0.03f, 0.12f, spEdge, y, 1.5f, false, false);

        // ---- Lobby, open to the hall west and east
        const float doorW = 3f, doorH = 3.2f, west = 44.4f, east = 45.6f;
        void Wall(float x, float s, float w, float d, float h, float y = 0f)
        {
            Solid(x, s, w, d, h, spTeal, y);
            RE4Kit.Box(x, s, w, d, h, spTeal, y, 3f);
        }
        void DoorWall(float x, float door, bool outNeg)
        {
            Wall(x, s0, wall, door - s0, lobby);
            Wall(x, door + doorW, wall, s1 - door - doorW, lobby);
            Wall(x, door, wall, doorW, lobby - doorH, doorH);
            RE4Opening.Add(P(x + wall * 0.5f, door + doorW * 0.5f, 0.15f), outNeg ? Vector3.right : Vector3.left, doorW, doorH - 0.15f, wall, false);
            float f = outNeg ? x - 0.05f : x + wall;
            RE4Kit.Box(f, door - 0.25f, 0.05f, 0.25f, doorH + 0.25f, spPearl, 0f);
            RE4Kit.Box(f, door + doorW, 0.05f, 0.25f, doorH + 0.25f, spPearl, 0f);
            RE4Kit.Box(f, door, 0.05f, doorW, 0.25f, spPearl, doorH);
            RE4Kit.Box(outNeg ? x - 0.06f : x + wall + 0.02f, door, 0.04f, doorW, 0.06f, spEdge, doorH + 0.02f, 1.5f, false, false);
        }
        DoorWall(x0, west, true);
        DoorWall(x1 - wall, east, false);
        Wall(x0 + wall, s0, x1 - x0 - 2f * wall, wall, lobby);
        Wall(x0 + wall, s1 - wall, x1 - x0 - 2f * wall, wall, lobby);
        Wall(x0 + wall, s0 + wall, x1 - x0 - 2f * wall, s1 - s0 - 2f * wall, 0.03f, 0.13f);
        RE4Kit.Box(x0 + wall, s0 + wall, x1 - x0 - 2f * wall, s1 - s0 - 2f * wall, 0.012f, spFloor, 0.155f, 4f, false, false);
        RE4Kit.Box(x0 + wall, s0 + wall, x1 - x0 - 2f * wall, s1 - s0 - 2f * wall, 0.1f, spDark, lobby - 0.1f, 3f, false, false);
        // Lit lines across the floor to the lift, and a ring of light in the ceiling
        RE4Kit.Box(x0 + 0.1f, west + doorW * 0.5f - 0.03f, 4.2f, 0.06f, 0.004f, spEdge, 0.168f, 1.5f, false, false);
        for (int k = 0; k < 24; k++)
        {
            var q = Quaternion.Euler(0f, k * 15f, 0f);
            RE4Kit.Box(P(60.8f, 46.2f, lobby - 0.13f) + q * Vector3.forward * 1.7f, new Vector3(0.44f, 0.05f, 0.08f), q, spEdge, 1f, false);
        }
        SpireLight(P(60.8f, 46f, lobby - 0.8f), new Color(0.78f, 0.82f, 1f), 9f, 1.7f);

        // Lift shaft walls at both ends, its doorway to the west
        ShaftWalls(0.15f, lobby);
        RE4Lift.Create(P(ShaftX + ShaftSize * 0.5f, ShaftS + ShaftSize * 0.5f, 0.17f), SpireTop + 0.02f - 0.17f, ShaftSize - 0.2f, Vector3.left,
                       spPearl, spTeal, spDark, spEdge, spClear);
    }

    /// <summary>Walls round the lift shaft where it comes into a room, from y0 to y1, with its doorway on the west side.</summary>
    static void ShaftWalls(float y0, float y1)
    {
        const float t = 0.14f, door = 2f, high = 2.7f, x = ShaftX, s = ShaftS, z = ShaftSize, a = (z - door) * 0.5f;
        void Wall(float bx, float bs, float bw, float bd, float h, float y)
        {
            Solid(bx, bs, bw, bd, h, spTeal, y);
            RE4Kit.Box(bx, bs, bw, bd, h, spTeal, y, 3f);
        }
        Wall(x - t, s, t, a, y1 - y0, y0);
        Wall(x - t, s + a + door, t, z - a - door + t, y1 - y0, y0);
        Wall(x - t, s + a, t, door, y1 - y0 - high, y0 + high);
        Wall(x, s + z, SpireX1 - x - 0.6f, t, y1 - y0, y0);
        RE4Kit.Box(x - t - 0.02f, s + a, 0.03f, door, 0.05f, spEdge, y0 + high + 0.03f, 1.5f, false, false);
        foreach (float ss in new[] { s + a - 0.05f, s + a + door }) RE4Kit.Box(x - t - 0.02f, ss, 0.03f, 0.05f, high + 0.08f, spEdge, y0, 1.5f, false, false);
    }

    static Light SpireLight(Vector3 at, Color c, float range, float power)
    {
        var l = new GameObject("SpireLight").AddComponent<Light>();
        l.type = LightType.Point;
        l.transform.position = at;
        l.color = c;
        l.range = range;
        l.intensity = RE4Surfaces.Lamp(power);
        l.shadows = LightShadows.None;
        return l;
    }

    /// <summary>Four masts just off the decks' corners. Over the top room they lean in and meet.</summary>
    static void SpireMasts()
    {
        const float half = 0.25f, o = DeckOut + half;
        Vector3 peak = P(62.5f, 45f, SpireTop + 44f);
        foreach (float x in new[] { SpireX0 - o, SpireX1 + o })
            foreach (float s in new[] { SpireS0 - o, SpireS1 + o })
            {
                float foot = SpireTop + RoomHeight + 1.5f;
                Solid(x - half, s - half, half * 2f, half * 2f, foot, spPearl);
                for (float y = 0f; y < foot - 0.1f; y += LegRise)
                {
                    float h = Mathf.Min(LegRise, foot - y);
                    RE4Kit.Box(x - half, s - half, half * 2f, half * 2f, h, spPearl, y, 1.5f, false, true, RE4Kit.Side.Top | RE4Kit.Side.Bottom, 0f);
                    RE4Kit.Box(x - half - 0.03f, s - half - 0.03f, half * 2f + 0.06f, half * 2f + 0.06f, 0.35f, spDark, y + 7.6f, 1.5f);
                }
                Vector3 a = P(x, s, foot - 0.1f), b = Vector3.Lerp(a, peak, 0.93f);
                RE4Kit.Loft(new[] { Square(a, 0.25f, 0.25f), Square(Vector3.Lerp(a, b, 0.5f), 0.2f, 0.34f), Square(b, 0.07f, 0.12f) }, spPearl, 1.5f, 10f);
                // A vane inside each: a blade of glass from the mast to the middle
                Vector3 mid = P(62.5f, 45f, foot + 6f);
                for (int k = 0; k < 5; k++)
                {
                    float t = 0.12f + k * 0.15f;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    RE4Kit.Beam(p, Vector3.Lerp(p, new Vector3(mid.x, p.y + 2.4f, mid.z), 0.55f), 0.05f, 0.34f - 0.04f * k, spTeal);
                }
            }
        // Cables between them, corner to corner, past every deck
        for (int k = 0; k < Legs; k++)
        {
            float y0 = 9f + k * LegRise, y1 = y0 + LegRise - 1.5f;
            var c = new[] { (SpireX0 - o, SpireS0 - o), (SpireX1 + o, SpireS0 - o), (SpireX1 + o, SpireS1 + o), (SpireX0 - o, SpireS1 + o) };
            int side = (k + 2) & 3;     // over the far side from the climb
            var (ax, a_s) = c[side];
            var (bx, bs) = c[(side + 1) & 3];
            RE4Kit.Tube(P(ax, a_s, y0), P(bx, bs, y1), 0.02f, spDark, 5, false);
            RE4Kit.Tube(P(ax, a_s, y1), P(bx, bs, y0), 0.02f, spDark, 5, false);
        }
    }

    static Vector3[] Square(Vector3 c, float w, float d) =>
        new[] { c + new Vector3(-w, 0f, -d), c + new Vector3(-w, 0f, d), c + new Vector3(w, 0f, d), c + new Vector3(w, 0f, -d) };

    /// <summary>Deck k's second side (the first belongs to the climb on from it): sheltered under the deck above.</summary>
    static void SpireDeck(int k)
    {
        var f = LegAt(k);
        var g = new Leg(k + 1, f.Y);                      // the same deck seen from round the corner
        g.Floor(0f, 14f - DeckOut, 0f, DeckOut);
        g.FloorEnd(10f, 0f, DeckOut);
        // A bench with something growing in it, against the glass
        g.Block(4.5f, 8.5f, 0f, 0.7f, 0f, 0.45f, spPearl);
        for (int i = 0; i < 9; i++)
            RE4Kit.Blob(g.At(4.8f + i * 0.42f, 0.35f, 0.58f), new Vector3(0.6f, 0.45f + 0.25f * RE4Streets.Hash(i, k, 711), 0.55f), RE4Buildings.Leaves, 8);
        // Which deck this is, in light on the glass: a bar for each
        for (int i = 0; i < k; i++) g.Draw(1f + i * 0.35f, 1.2f + i * 0.35f, 0f, 0.04f, 1.6f, 2.6f, spEdge, 0f, false);
    }

    // ------------------------------------------------------------------ The seven legs

    /// <summary>The wall under the deck above, from height h up: carries the glass on past the corner.</summary>
    static void Fin(Leg f, float h, float u0 = 10f, float u1 = 14f)
    {
        f.Solid(u0, u1, -0.4f, 0f, h, LegRise - DeckThick, spTeal);
        f.Draw(u0, u1, -0.4f, 0f, h, LegRise - DeckThick, spGlass, 0f, true, 12f);
        foreach (float u in new[] { u0, u1 - 0.08f }) f.Draw(u, u + 0.08f, -0.42f, 0.02f, h, LegRise - DeckThick, spPearl);
        f.Draw(u0, u1, -0.42f, 0.02f, h - 0.1f, h, spPearl);
        f.EndLip(u0, -0.35f, -0.05f, h);
    }

    /// <summary>1, west: three ledges, then holds up to the first deck.</summary>
    static void LegLedges(Leg f)
    {
        f.Block(1f, 3.6f, 0f, 2f, 0f, 2.1f, spTeal);
        f.Shelf(0.95f, 3.65f, 0f, 2.05f, 2.15f, 0.25f, false);
        f.Shelf(4f, 7.2f, 0f, 1.7f, 4.25f);
        f.Shelf(7.6f, 11.8f, 0f, 1.7f, 6.4f);
        Fin(f, 6.4f, 10f, 12f);
        f.Grip(8.6f, 11.8f, 8.3f);
        f.Grip(9.4f, 11.8f, 9.6f);
        f.Grip(9.4f, 11.8f, 10.8f);
        // Slung over the roof on the way in from the hall's south-west corner: slide under
        SlideUnder(new Strip(true, 37.5f, 37.5f), 16.7f, 13.4f, 4.6f, 8f);
    }

    /// <summary>2, north: run along the glass where the floor is missing, then up a pole.</summary>
    static void LegWallRun(Leg f)
    {
        f.Floor(0f, 4f, 0f, DeckOut);
        f.FloorEnd(4f, 0f, DeckOut);
        f.Floor(9.4f, 14f, 0f, DeckOut);
        f.FloorEnd(9.4f, 0f, DeckOut);
        for (float u = 4.3f; u < 9f; u += 1.1f) f.Draw(u, u + 0.7f, 0f, 0.025f, 1.4f, 1.48f, spEdge, 0f, false);     // the line to take
        foreach (float u in new[] { 11f, 13f })
        {
            f.Bar(u, 0.62f, 0f, u, 0.62f, 13.2f, 0.05f);
            f.Draw(u - 0.14f, u + 0.14f, 0.48f, 0.76f, 0f, 0.05f, spDark);
            f.Draw(u - 0.04f, u + 0.04f, 0f, 0.6f, 12.95f, 13.03f, spDark);
            RE4Kit.Ball(f.At(u, 0.62f, 13.25f), 0.08f, spEdge, 10, false);
        }
        Mattresses(61.6f, 37.7f, 5f, 2.2f, 8f);          // on the hall roof, under the gap
    }

    /// <summary>3, east: two swing bars over the drop, then hand over hand up a rack of bars.</summary>
    static void LegSwingBars(Leg f)
    {
        f.Floor(0f, 3f, 0f, DeckOut);
        f.FloorEnd(3f, 0f, DeckOut);
        f.Floor(10f, 14f, 0f, DeckOut);
        f.FloorEnd(10f, 0f, DeckOut);
        f.Swing(5.1f, 2.6f);
        f.Swing(9f, 4.2f);
        f.Shelf(11.2f, 14f, 0.7f, 3.8f, 5f);
        foreach (float u in new[] { 11.35f, 13.85f })
            foreach (float v in new[] { 0.85f, 3.65f }) f.Draw(u - 0.06f, u + 0.06f, v - 0.06f, v + 0.06f, 0f, 4.65f, spDark);
        for (float h = 7f; h < 11.8f; h += 1.5f) f.Bar(10.6f, 0.36f, h, 13.8f, 0.36f, h, 0.04f);
        foreach (float u in new[] { 10.6f, 13.8f }) f.Bar(u, 0.36f, 5f, u, 0.36f, 12.9f, 0.04f);
    }

    /// <summary>4, south: up two blocks to a zipline over the drop, then run up the glass from hold to hold.</summary>
    static void LegCable(Leg f)
    {
        f.Floor(0f, 4.4f, 0f, DeckOut);
        f.FloorEnd(4.4f, 0f, DeckOut);
        f.Floor(10f, 14f, 0f, DeckOut);
        f.FloorEnd(10f, 0f, DeckOut);
        f.Block(2.2f, 4.2f, 2f, 3.9f, 0f, 1.95f, spTeal);
        f.Shelf(2.15f, 4.25f, 1.95f, 3.95f, 2.15f, 0.2f, false);
        f.Shelf(0.1f, 1.9f, 1.9f, 3.95f, 4.3f);
        foreach (float u in new[] { 0.2f, 1.8f }) f.Draw(u - 0.06f, u + 0.06f, 3.75f, 3.87f, 0f, 3.95f, spDark);
        f.Shelf(0.6f, 3.9f, 0f, 1.6f, 6.45f);
        f.Shelf(10f, 14f, 0f, DeckOut - 0.1f, 3.9f);
        foreach (float u in new[] { 10.2f, 13.8f }) f.Draw(u - 0.08f, u + 0.08f, 3.6f, 3.76f, 0f, 3.55f, spDark);
        RE4Zipline.Create(f.At(2f, 0.9f, 6.45f), f.At(11.3f, 1.6f, 3.9f));     // (ends short: you fly on from it)
        Fin(f, 3.9f);
        f.Grip(10.1f, 13.9f, 8.3f);
        f.Grip(10.1f, 13.9f, 10.5f);
    }

    /// <summary>5, west: jump off the edge over the blower hung below it, open the paraglider and be blown up to the next deck.</summary>
    static void LegUpdraft(Leg f)
    {
        f.Floor(0f, 14f, 0f, DeckOut);
        for (int i = 0; i < 3; i++) f.Draw(5f + i * 1.2f, 5.6f + i * 1.2f, DeckOut - 1.1f, DeckOut - 0.2f, 0.001f, 0.006f, yellow, 0f, false);
        const float u = 6.5f, v = 8.2f, low = -5.2f, r = 3f, pad = 3.7f;
        f.Block(u - pad, u + pad, v - pad, v + pad, low - 0.4f, low, spTeal);
        f.Lip(u - pad, u + pad, v + pad, low);
        foreach (float a in new[] { u - pad + 0.2f, u + pad - 0.2f })
        {
            RE4Kit.Beam(f.At(a, v - pad + 0.1f, low - 0.2f), f.At(a, DeckOut - 0.2f, -DeckThick), 0.16f, 0.2f, spPearl);
            RE4Kit.Tube(f.At(a, v + pad - 0.2f, low), f.At(a, DeckOut - 0.1f, -0.3f), 0.04f, spDark, 6);
        }
        RE4Updraft.Create(f.At(u, v, low), r, 24f, 11f);
        // Back up to the deck, if you land on it instead
        Vector3 foot = f.At(u - 3.2f, DeckOut + 0.5f, low), head = f.At(u - 3.2f, DeckOut + 0.5f, 1.1f);
        RE4CityBlock.Bar(foot, head, 0.05f, spPearl, 8);
        RE4Kit.Tube(head - Vector3.up * 0.2f, f.At(u - 3.2f, DeckOut, 0.9f), 0.03f, spDark, 6);
    }

    /// <summary>6, north: up the glass from one set of holds across to the next.</summary>
    static void LegLeaps(Leg f)
    {
        f.Floor(0f, 14f, 0f, DeckOut);
        foreach (float h in new[] { 2.1f, 3.5f, 4.9f }) f.Grip(0.8f, 2.6f, h);
        foreach (float h in new[] { 4.9f, 6.3f, 7.7f }) f.Grip(4.4f, 6.2f, h);
        foreach (float h in new[] { 7.7f, 9.2f, 10.7f }) f.Grip(h < 8f ? 8f : 9.3f, 11.6f, h);
        Fin(f, 7f, 10f, 12f);
        // A line of light from set to set
        f.Draw(2.8f, 4.2f, 0f, 0.025f, 4.78f, 4.84f, spEdge, 0f, false);
        f.Draw(6.4f, 7.8f, 0f, 0.025f, 7.58f, 7.64f, spEdge, 0f, false);
        Mattresses(64.6f, 36.3f, 2.6f, 2.6f, f.Y);
    }

    /// <summary>7, east: off the glass onto a screen facing it and back, up a pole, and one last run up the wall.</summary>
    static void LegWallToWall(Leg f)
    {
        f.Floor(0f, 3.2f, 0f, DeckOut);
        f.FloorEnd(3.2f, 0f, DeckOut);
        f.Floor(10.4f, 14f, 0f, DeckOut);
        f.FloorEnd(10.4f, 0f, DeckOut);
        // The screen, on arms from the glass above head height
        f.Solid(5.2f, 11.4f, 3.7f, 3.9f, -0.6f, 6f, spTeal);
        f.Draw(5.2f, 11.4f, 3.7f, 3.9f, -0.6f, 6f, spGlass, 0f, true, 12f);
        foreach (float u in new[] { 5.12f, 11.32f }) f.Draw(u, u + 0.16f, 3.68f, 3.92f, -0.7f, 6.1f, spPearl, 0.02f);
        f.Draw(5.12f, 11.48f, 3.68f, 3.92f, 6f, 6.14f, spPearl, 0.02f);
        foreach (float u in new[] { 5.2f, 11.4f }) RE4Kit.Tube(f.At(u, 0f, 6.8f), f.At(u, 3.8f, 6.05f), 0.05f, spDark, 6);
        for (float u = 3.4f; u < 6.4f; u += 1.1f) f.Draw(u, u + 0.7f, 0f, 0.025f, 1.4f, 1.48f, spEdge, 0f, false);
        for (float u = 6.8f; u < 9.6f; u += 1.1f) f.Draw(u, u + 0.7f, 3.675f, 3.7f, 2f, 2.08f, spEdge, 0f, false);
        // Pole up to a ledge, and the wall under the top deck
        f.Bar(12.2f, 2.6f, 0f, 12.2f, 2.6f, 9f, 0.05f);
        RE4Kit.Ball(f.At(12.2f, 2.6f, 9.05f), 0.08f, spEdge, 10, false);
        f.Shelf(10f, 14f, 0f, 1.9f, 7.8f);
        Fin(f, 7.8f);
        f.Grip(10.1f, 13.9f, 10.4f);
    }

    // ------------------------------------------------------------------ The top

    /// <summary>The storm room: glass all round, the suit on its stand in the middle, a terrace along the south side.</summary>
    static void SpireRoom()
    {
        const float x0 = SpireX0 - DeckOut, x1 = SpireX1, s0 = SpireS0, s1 = SpireS1, y = SpireTop, h = RoomHeight;
        var south = new Leg(3, y);        // the climb comes up at the terrace's east end

        // Floor: the west side hangs out over the drop. The lift comes up through the shaft it leaves open.
        void Slab(float x, float s, float w, float d)
        {
            Solid(x, s, w, d, DeckThick, spFloor, y - DeckThick);
            RE4Kit.Box(x, s, w, d, 0.05f, spFloor, y - 0.05f, 4f, false, true);
            RE4Kit.Box(x, s, w, d, DeckThick - 0.05f, spTeal, y - DeckThick, 3f);
        }
        Slab(x0, s0, SpireX0 - x0, s1 - s0);
        RE4Kit.Box(SpireX0, s0, ShaftX - SpireX0, s1 - s0, 0.012f, spFloor, y, 4f, false, false);
        RE4Kit.Box(ShaftX, ShaftS + ShaftSize, x1 - ShaftX, s1 - ShaftS - ShaftSize, 0.012f, spFloor, y, 4f, false, false);

        // Terrace, and a launch deck out from the middle of it
        south.Floor(0f, 14f, 0f, DeckOut, false);
        south.FloorEnd(0f, 0f, DeckOut);
        Slab(58.5f, s1 + DeckOut, 8f, 4.5f);
        Slab(x0 - 0.65f, 52.65f, 0.65f, 0.75f);     // under the post of the cable to the clock tower, clear of the way to it
        foreach (float x in new[] { 58.5f, 66.38f }) RE4Kit.Box(x, s1 + DeckOut, 0.12f, 4.5f, 0.06f, spEdge, y - 0.01f, 1.5f, false, false);
        RE4Kit.Box(58.5f, s1 + DeckOut + 4.38f, 8f, 0.12f, 0.06f, spEdge, y - 0.01f, 1.5f, false, false);
        for (int k = 0; k < 4; k++)
            RE4Kit.Prism(P(62.5f, 55f + k * 0.85f, y + 0.002f), P(62.5f, 55f + k * 0.85f, y + 0.008f), Vector3.right, Vector3.back, spEdge, 1f, false,
                         V2(-1.2f, 0f), V2(0f, 0.8f), V2(1.2f, 0f), V2(1.2f, 0.25f), V2(0f, 1.05f), V2(-1.2f, 0.25f));

        // Walls: a low sill, then glass between ribs. Doorway to the terrace.
        const float sill = 0.5f, door0 = 57f, door1 = 60.4f, doorH = 3.2f;
        void Glazed(bool alongX, float at, float a0, float a1, float y0, float y1)
        {
            if (a1 - a0 < 0.05f) return;
            float th = 0.16f, c = at - th * 0.5f;
            var go = alongX ? Solid(a0, c, a1 - a0, th, y1 - y0, glass, y + y0) : Solid(c, a0, th, a1 - a0, y1 - y0, glass, y + y0);
            go.AddComponent<NoGrapple>();
            Vector3 mid = alongX ? P((a0 + a1) * 0.5f, at, y + (y0 + y1) * 0.5f) : P(at, (a0 + a1) * 0.5f, y + (y0 + y1) * 0.5f);
            Vector3 n = alongX ? Vector3.forward : Vector3.right;
            foreach (float k in new[] { 1f, -1f }) RE4Kit.Panel(mid, n * k, a1 - a0, y1 - y0, spClear);
        }
        void Side(bool alongX, float at, float a0, float a1)
        {
            Glazed(alongX, at, a0, a1, sill, h);
            if (alongX) { Solid(a0, at - 0.15f, a1 - a0, 0.3f, sill, spPearl, y); RE4Kit.Box(a0, at - 0.15f, a1 - a0, 0.3f, sill, spPearl, y, 1.5f); }
            else { Solid(at - 0.15f, a0, 0.3f, a1 - a0, sill, spPearl, y); RE4Kit.Box(at - 0.15f, a0, 0.3f, a1 - a0, sill, spPearl, y, 1.5f); }
        }
        void Ribs(bool alongX, float at, float a0, float a1)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / 2.3f));
            for (int k = 0; k <= n; k++)
            {
                float a = Mathf.Lerp(a0, a1, k / (float)n);
                if (alongX) RE4Kit.Box(a - 0.06f, at - 0.18f, 0.12f, 0.36f, h, spPearl, y);
                else RE4Kit.Box(at - 0.18f, a - 0.06f, 0.36f, 0.12f, h, spPearl, y);
            }
            foreach (float hh in new[] { 3.3f, 6.2f })
                if (alongX) RE4Kit.Box(a0, at - 0.1f, a1 - a0, 0.2f, 0.08f, spPearl, y + hh);
                else RE4Kit.Box(at - 0.1f, a0, 0.2f, a1 - a0, 0.08f, spPearl, y + hh);
        }
        const float e = 0.2f;
        Side(true, s0 + e, x0, x1);
        Side(false, x0 + e, s0, s1);
        Side(false, x1 - e, s0, s1);
        Side(true, s1 - e, x0, door0);
        Side(true, s1 - e, door1, x1);
        Glazed(true, s1 - e, door0, door1, doorH, h);
        Ribs(true, s0 + e, x0, x1);
        Ribs(false, x0 + e, s0, s1);
        Ribs(false, x1 - e, s0, s1);
        Ribs(true, s1 - e, x0, door0);
        Ribs(true, s1 - e, door1, x1);
        RE4Kit.Box(door0, s1 - e - 0.12f, door1 - door0, 0.24f, 0.12f, spPearl, y + doorH);
        RE4Kit.Box(door0, s1 - e + 0.13f, door1 - door0, 0.02f, 0.05f, spEdge, y + doorH + 0.03f, 1.5f, false, false);
        ShaftWalls(y, y + 4.2f);
        Solid(ShaftX - 0.14f, s0, x1 - ShaftX + 0.14f, ShaftS + ShaftSize + 0.14f - s0, 0.3f, spTeal, y + 4.2f);
        RE4Kit.Box(ShaftX - 0.14f, s0, x1 - ShaftX + 0.14f, ShaftS + ShaftSize + 0.14f - s0, 0.3f, spTeal, y + 4.2f, 3f);

        // Roof: a dark slab with a ring of light over the stand
        Box(x0 - 0.3f, s0 - 0.3f, x1 - x0 + 0.6f, s1 - s0 + 0.6f, 0.6f, spTeal, y + h);
        RE4Kit.Box(x0 - 0.4f, s0 - 0.4f, x1 - x0 + 0.8f, s1 - s0 + 0.8f, 0.18f, spPearl, y + h + 0.42f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
        for (int k = 0; k < 32; k++)
        {
            var q = Quaternion.Euler(0f, k * 11.25f, 0f);
            foreach (float r in new[] { 2.2f, 3f })
                RE4Kit.Box(P(58.4f, 45f, y + h - 0.06f) + q * Vector3.forward * r, new Vector3(r * 0.19f, 0.06f, 0.07f), q, spEdge, 1f, false);
        }
        SpireLight(P(58.4f, 45f, y + 6.8f), new Color(0.74f, 0.74f, 1f), 13f, 1.5f);
        SpireLight(P(62.5f, 53.4f, y + 3.4f), new Color(0.74f, 0.8f, 1f), 11f, 1.1f);

        // A ladder from the terrace to the roof
        Vector3 lo = P(66.6f, s1 + 0.12f, y), hi = P(66.6f, s1 + 0.12f, y + h + 0.62f);
        foreach (float k in new[] { -0.22f, 0.22f }) RE4Kit.Tube(lo + Vector3.right * k, hi + Vector3.right * k + Vector3.up * 0.9f, 0.025f, spPearl, 6);
        for (float a = 0.3f; a < h + 0.6f; a += 0.32f) RE4Kit.Tube(lo + new Vector3(-0.22f, a, 0f), lo + new Vector3(0.22f, a, 0f), 0.016f, spPearl, 5);
        RE4Pipe.AddLadder(lo, hi, 0.44f, Vector3.back);

        RE4SuitStand.Create(P(58.4f, 45f, y + 0.012f), Vector3.back, spPearl, spTeal, spEdge);
    }

    /// <summary>Over the room: glass steps drawing in to a needle where the masts meet, with a light that beats at the tip.</summary>
    static void SpireCrown()
    {
        float y = SpireTop + RoomHeight + 0.6f;
        for (int k = 0; k < 5; k++)
        {
            float half = 4.4f - k * 0.85f, h = 4.2f - 0.25f * k;
            Solid(62.5f - half, 45f - half, half * 2f, half * 2f, h, spTeal, y);
            RE4Kit.Box(62.5f - half, 45f - half, half * 2f, half * 2f, h, spGlass, y, 12f, false, true, RE4Kit.Side.Bottom);
            RE4Kit.Box(62.5f - half - 0.1f, 45f - half - 0.1f, half * 2f + 0.2f, half * 2f + 0.2f, 0.25f, spPearl, y + h - 0.25f, 1.5f, false, true, RE4Kit.Side.None, 0.03f);
            RE4Kit.Box(62.5f - half - 0.11f, 45f - half - 0.11f, half * 2f + 0.22f, half * 2f + 0.22f, 0.05f, spEdge, y + h - 0.16f, 1.5f, false, false);
            y += h;
        }
        Vector3 foot = P(62.5f, 45f, y), tip = P(62.5f, 45f, SpireTop + 50f);
        RE4Kit.Tube(foot, tip, 0.35f, spPearl, 12, true, true, 0.05f);
        RE4Kit.Ball(tip, 0.45f, spBeacon, 14, false);
        RE4Beacon.Create(tip);
    }
}

/// <summary>The light at the tip of the spire: beats slowly, and now and then lightning finds it.</summary>
public class RE4Beacon : MonoBehaviour
{
    Transform halo;
    Material mat;
    float nextStrike;
    Sfx.Bank thunder;

    public static void Create(Vector3 at)
    {
        var go = new GameObject("SpireBeacon");
        go.transform.position = at;
        go.AddComponent<RE4Beacon>();
    }

    void Start()
    {
        mat = RE4Surfaces.Glow(RE4Surfaces.Halo(), Color.clear);
        halo = Prims.Make(PrimitiveType.Quad, transform, Vector3.zero, Vector3.one * 16f, mat, false).transform;
        RE4Surfaces.NoShadows(halo.GetComponent<Renderer>());
        thunder = Sfx.Thunder();
        nextStrike = Time.time + Random.Range(15f, 40f);
    }

    void Update()
    {
        var cam = Camera.main;
        if (!cam) return;
        halo.rotation = cam.transform.rotation;
        bool day = RE4TimeOfDay.Daytime;
        float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f), 3f);
        mat.color = new Color(0.72f, 0.74f, 1f, (0.12f + 0.38f * beat) * (day ? 0.5f : 1f));
        if (day || Time.time < nextStrike) return;
        nextStrike = Time.time + Random.Range(25f, 70f);
        Vector3 from = transform.position + new Vector3(Random.Range(-45f, 45f), Random.Range(70f, 110f), Random.Range(-45f, 45f));
        RE4Lightning.Strike(from, transform.position, 0.9f, 0.45f, new Color(0.8f, 0.82f, 1f), 3);
        float far = Vector3.Distance(cam.transform.position, transform.position);
        Sfx.Play2D(thunder.Next(), Mathf.Clamp(1.1f - far / 260f, 0.25f, 0.8f));
    }
}
