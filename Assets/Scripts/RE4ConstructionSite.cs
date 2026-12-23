using UnityEngine;

/// <summary>
/// Detail for the construction site (F) in the block's south-east corner, x 84.5–115, s 58.75–79.6:
/// corrugated, stacked-looking containers, a lattice tower crane with cab, counterweights and hook,
/// a half-built concrete frame you can climb (pallets → stacked formwork → first-floor slab), scaffolding,
/// a site cabin, a skip, materials, cones, floodlights and a mesh fence.
/// The original gameplay colliders (container stairs, crane mast and jib, fence) are kept as they were and
/// only their renderers are swapped for the detailed versions, so climbing and grapple point G4 are unchanged.
/// The mast's lattice, the scaffold and the floodlight masts can be climbed (<see cref="RE4Pipe"/>).
/// Coordinates are the city block's plan coordinates (x east, s south of the NW corner, y up).
/// </summary>
public static class RE4ConstructionSite
{
    static Material corrugated, craneYellow, concrete, dark, steel, glass, hazard, mesh, wood, ply, brick,
                    bags, sand, gravel, cone, white, redLight, lamp, cabin, rebar, puddle, toilet, skipMat,
                    sign, rubble;
    static Material[] containerCols;

    // ------------------------------------------------------------------ Entry point

    /// <summary>
    /// Build the site. Pass the existing gameplay colliders; their renderers are hidden and replaced by detail.
    /// </summary>
    public static void Build(GameObject[] containers, GameObject mast, GameObject jib, GameObject[] fences)
    {
        MakeMaterials();
        foreach (var go in containers) Hide(go);
        foreach (var go in fences) Hide(go);
        Hide(mast);
        Hide(jib);

        Containers();
        Crane();
        Fence();
        ConcreteFrame();
        Scaffold();
        Cabin();
        Materials();
        Floodlight(86f, 64.5f, new Vector3(1f, -0.45f, -0.5f));
        Floodlight(113.6f, 78.5f, new Vector3(-1f, -0.5f, 0.7f));
    }

    static void Hide(GameObject go)
    {
        var r = go.GetComponent<Renderer>();
        if (r) r.enabled = false;
    }

    // ------------------------------------------------------------------ Materials

    static void MakeMaterials()
    {
        Material Col(float r, float g, float b, float gloss = 0.2f)
        {
            var m = Prims.Lit(new Color(r, g, b));
            RE4Streets.SetGloss(m, gloss);
            return m;
        }
        Material Glow(Color c, float k)
        {
            var m = Prims.Lit(c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * k);
            return m;
        }

        var corr = MakeCorrugated();
        corrugated = RE4Streets.Textured(corr, Color.white, 0.3f);
        containerCols = new[]
        {
            RE4Streets.Textured(corr, new Color(0.8f, 0.38f, 0.1f), 0.3f),    // orange
            RE4Streets.Textured(corr, new Color(0.16f, 0.3f, 0.55f), 0.3f),   // blue
            RE4Streets.Textured(corr, new Color(0.55f, 0.17f, 0.12f), 0.3f),  // rust red
            RE4Streets.Textured(corr, new Color(0.2f, 0.4f, 0.25f), 0.3f),    // green
            RE4Streets.Textured(corr, new Color(0.62f, 0.62f, 0.6f), 0.3f),   // grey
        };
        craneYellow = Col(0.9f, 0.68f, 0.08f, 0.35f);
        concrete = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.85f, 0.84f, 0.8f), 0.1f);
        dark = Col(0.12f, 0.12f, 0.13f, 0.4f);
        steel = Col(0.45f, 0.47f, 0.5f, 0.55f);
        glass = Col(0.25f, 0.32f, 0.38f, 0.9f);
        hazard = RE4Streets.Textured(MakeHazard(), Color.white, 0.3f);
        mesh = RE4Streets.Cutout(MakeMesh(), new Color(0.6f, 0.62f, 0.64f));
        wood = Col(0.55f, 0.4f, 0.24f, 0.1f);
        ply = Col(0.72f, 0.58f, 0.36f, 0.1f);
        brick = RE4Streets.Textured(RE4Buildings.Brick, new Color(0.75f, 0.45f, 0.35f), 0.1f);
        bags = Col(0.78f, 0.74f, 0.62f, 0.05f);
        sand = RE4Streets.Textured(RE4Streets.Dirt.mainTexture, new Color(1.6f, 1.45f, 1.1f), 0.02f);
        gravel = RE4Streets.Textured(RE4Streets.Asphalt.mainTexture, new Color(1.7f, 1.65f, 1.6f), 0.05f);
        cone = Col(0.95f, 0.35f, 0.05f, 0.3f);
        white = Col(0.92f, 0.92f, 0.9f, 0.3f);
        redLight = Glow(new Color(1f, 0.1f, 0.05f), 3f);
        lamp = Glow(new Color(1f, 0.95f, 0.85f), 4f);
        cabin = Col(0.85f, 0.86f, 0.82f, 0.3f);
        rebar = Col(0.35f, 0.22f, 0.15f, 0.3f);
        puddle = Col(0.05f, 0.05f, 0.06f, 0.95f);
        toilet = Col(0.15f, 0.35f, 0.65f, 0.4f);
        skipMat = Col(0.85f, 0.6f, 0.1f, 0.3f);
        sign = RE4Streets.Textured(MakeSign(), Color.white, 0.3f);
        rubble = RE4Streets.Textured(RE4Streets.Concrete.mainTexture, new Color(0.7f, 0.66f, 0.6f), 0.05f);

        // Footstep sounds for what you can stand on here
        Sfx.SetSurface(Sfx.Surface.Metal, corrugated, steel, craneYellow, skipMat, mesh);
        Sfx.SetSurface(Sfx.Surface.Metal, containerCols);
        Sfx.SetSurface(Sfx.Surface.Wood, wood, ply);
        Sfx.SetSurface(Sfx.Surface.Gravel, sand, gravel, rubble, bags);
    }

    // ------------------------------------------------------------------ Helpers

    /// <summary>Decor box (no collider): NW corner at (x, s), w east, d south, h up from y.</summary>
    static void D(float x, float s, float w, float d, float h, Material m, float y, float tile = 0f) =>
        RE4Kit.Box(x, s, w, d, h, m, y, tile > 0f ? tile : 1.5f, false, Mathf.Max(w, Mathf.Max(d, h)) >= 0.5f);

    /// <summary>Solid, visible box.</summary>
    static void S(float x, float s, float w, float d, float h, Material m, float y, float tile = 0f) =>
        RE4Kit.Box(x, s, w, d, h, m, y, tile > 0f ? tile : 1.5f, true);

    /// <summary>Invisible collider standing in for a cluster of decor.</summary>
    static void Block(float x, float s, float w, float d, float h, float y)
    {
        RE4Kit.Solid(x, s, w, d, h, y, dark).name = "Site";
    }

    static Vector3 P(float x, float s, float y) => RE4CityBlock.P(x, s, y);

    /// <summary>Square-section bar between two world points (decor).</summary>
    static void Strut(Vector3 a, Vector3 b, float t, Material m)
    {
        Vector3 d = b - a;
        Vector3 up = Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.right : Vector3.up;
        RE4Kit.Box((a + b) * 0.5f, new Vector3(t, t, d.magnitude), Quaternion.LookRotation(d, up), m);
    }

    /// <summary>Cylinder (decor) centred at a world point, axis along <paramref name="axis"/>.</summary>
    static void Cyl(Vector3 c, float dia, float len, Vector3 axis, Material m)
    {
        axis.Normalize();
        RE4Kit.Tube(c - axis * (len * 0.5f), c + axis * (len * 0.5f), dia * 0.5f, m, dia > 0.5f ? 16 : dia > 0.12f ? 10 : 6);
    }

    static void Blob(Vector3 c, Vector3 size, Material m)
    {
        RE4Kit.Blob(c, size, m, size.magnitude > 1.2f ? 16 : 10);
    }

    // ------------------------------------------------------------------ Containers

    /// <summary>
    /// The three container "stairs" (2.2 / 4.4 / 6.6 m, x 88–106, s 66–68.5) drawn as stacks of 2.2 m units:
    /// corrugated walls, top and bottom rails, corner castings, and locking bars on every exposed end.
    /// </summary>
    static void Containers()
    {
        int[][] tiers = { new[] { 0 }, new[] { 1, 2 }, new[] { 3, 4, 2 } };
        const float s0 = 66f, dep = 2.5f, th = 2.2f;
        for (int i = 0; i < 3; i++)
        {
            float x0 = 88f + 6f * i;
            for (int j = 0; j < tiers[i].Length; j++)
            {
                float y = j * th;
                var m = containerCols[tiers[i][j]];
                D(x0, s0, 6f, dep, th, m, y, 2.4f);
                // Rails along the long sides
                foreach (float ry in new[] { y, y + th - 0.14f })
                {
                    D(x0, s0 - 0.03f, 6f, 0.03f, 0.14f, m, ry);
                    D(x0, s0 + dep, 6f, 0.03f, 0.14f, m, ry);
                }
                // Corner castings
                foreach (float cx in new[] { x0 - 0.02f, x0 + 5.84f })
                    foreach (float cs in new[] { s0 - 0.03f, s0 + dep - 0.15f })
                        foreach (float cy in new[] { y, y + th - 0.16f })
                            D(cx, cs, 0.18f, 0.18f, 0.16f, dark, cy);
                // Doors on exposed ends: west end of the first, any tier above its neighbour, east end of the last
                if (i == 0 || j >= i) Doors(x0, s0, dep, y, th, m, west: true);
                if (i == 2) Doors(x0 + 6f, s0, dep, y, th, m, west: false);
            }
        }
    }

    static void Doors(float xFace, float s0, float dep, float y, float th, Material m, bool west)
    {
        float o = west ? -0.04f : 0f;
        D(xFace + o, s0 + dep * 0.5f - 0.015f, 0.04f, 0.03f, th - 0.3f, dark, y + 0.15f);           // centre seam
        foreach (float bs in new[] { 0.35f, 0.9f, 1.6f, 2.15f })
        {
            D(xFace + (west ? -0.07f : 0f), s0 + bs, 0.07f, 0.05f, th - 0.25f, steel, y + 0.12f);  // locking bars
            D(xFace + (west ? -0.09f : 0f), s0 + bs - 0.04f, 0.09f, 0.13f, 0.05f, steel, y + 0.95f); // handles
        }
    }

    // ------------------------------------------------------------------ Crane

    /// <summary>
    /// Lattice tower crane over the original mast (x 100.2–101.8, s 72–73.6, 20 m) and jib (x 86–113, y 20–21):
    /// braced mast with ladder, triangular jib, cab, apex with ties, counterweights, trolley, hook and warning lights.
    /// </summary>
    static void Crane()
    {
        const float mx = 100.2f, ms = 72f, mw = 1.6f, mh = 20f, t = 0.12f;
        // Footing
        S(99f, 70.8f, 4f, 4f, 0.25f, concrete, 0.15f, 4f);

        // Mast: corner chords, then per section a horizontal and a diagonal on each face
        float[] cxs = { mx + t / 2, mx + mw - t / 2 }, css = { ms + t / 2, ms + mw - t / 2 };
        foreach (float cx in cxs)
            foreach (float cs in css)
            {
                Strut(P(cx, cs, 0.4f), P(cx, cs, mh), t, craneYellow);
                RE4Pipe.Add(P(cx, cs, 0.4f), P(cx, cs, mh), t * 0.5f);
            }
        void Rung(Vector3 a, Vector3 b)
        {
            Strut(a, b, 0.06f, craneYellow);
            RE4Pipe.Add(a, b, 0.03f);
        }
        int sections = 12;
        float sh = (mh - 0.4f) / sections;
        for (int k = 0; k < sections; k++)
        {
            float y0 = 0.4f + k * sh, y1 = y0 + sh;
            bool flip = k % 2 == 0;
            // North and south faces (vary in x), west and east faces (vary in s)
            foreach (float cs in css)
            {
                Rung(P(cxs[0], cs, y1), P(cxs[1], cs, y1));
                Strut(P(cxs[flip ? 0 : 1], cs, y0), P(cxs[flip ? 1 : 0], cs, y1), 0.05f, craneYellow);
            }
            foreach (float cx in cxs)
            {
                Rung(P(cx, css[0], y1), P(cx, css[1], y1));
                Strut(P(cx, css[flip ? 0 : 1], y0), P(cx, css[flip ? 1 : 0], y1), 0.05f, craneYellow);
            }
        }
        // Ladder up the inside
        float la = mx + 0.55f, ls = ms + mw * 0.5f;
        Strut(P(la, ls - 0.2f, 0.4f), P(la, ls - 0.2f, mh), 0.04f, steel);
        Strut(P(la, ls + 0.2f, 0.4f), P(la, ls + 0.2f, mh), 0.04f, steel);
        for (float ry = 0.7f; ry < mh; ry += 0.35f)
            Strut(P(la, ls - 0.2f, ry), P(la, ls + 0.2f, ry), 0.025f, steel);

        // Slewing ring and cab
        D(mx - 0.1f, ms - 0.1f, mw + 0.2f, mw + 0.2f, 0.3f, dark, mh - 0.3f);
        S(101.8f, 72.05f, 1.5f, 1.5f, 1.7f, craneYellow, 18.2f);
        D(103.29f, 72.2f, 0.02f, 1.2f, 1f, glass, 18.75f);                 // front window
        D(102f, 72.03f, 1.1f, 0.02f, 0.8f, glass, 18.9f);                  // side windows
        D(102f, 73.55f, 1.1f, 0.02f, 0.8f, glass, 18.9f);

        // Jib: two bottom chords and a top chord, zig-zag lacing on all three faces
        const float j0 = 86f, j1 = 113f, jy = 20f;
        float sA = 72.35f, sB = 73.25f, sTop = 72.8f, yTop = 20.95f, yBot = jy + 0.05f;
        Strut(P(j0, sA, yBot), P(j1, sA, yBot), 0.1f, craneYellow);
        Strut(P(j0, sB, yBot), P(j1, sB, yBot), 0.1f, craneYellow);
        Strut(P(j0, sTop, yTop), P(j1, sTop, yTop), 0.1f, craneYellow);
        for (float x = j0; x < j1 - 0.5f; x += 1f)
        {
            float xm = x + 0.5f, xn = x + 1f;
            Strut(P(x, sA, yBot), P(xm, sTop, yTop), 0.05f, craneYellow);
            Strut(P(xm, sTop, yTop), P(xn, sA, yBot), 0.05f, craneYellow);
            Strut(P(x, sB, yBot), P(xm, sTop, yTop), 0.05f, craneYellow);
            Strut(P(xm, sTop, yTop), P(xn, sB, yBot), 0.05f, craneYellow);
            Strut(P(x, sA, yBot), P(xn, sB, yBot), 0.04f, craneYellow);
        }
        // Walkway grating along the jib
        D(j0, sA + 0.1f, j1 - j0, 0.7f, 0.03f, steel, jy + 0.02f);

        // Apex (cat head) above the mast, with ties out to both arms
        Vector3 apex = P(101f, 72.8f, 25f);
        foreach (float cx in cxs)
            foreach (float cs in css)
                Strut(P(cx, cs, 21f), apex, 0.1f, craneYellow);
        Strut(apex, P(89f, sTop, yTop), 0.05f, dark);
        Strut(apex, P(110f, sTop, yTop), 0.05f, dark);

        // Counterweights hanging under the short (west) arm
        for (int i = 0; i < 3; i++)
            D(86.3f + i * 0.85f, 72.4f, 0.8f, 0.8f, 1.5f, concrete, 18.45f, 2f);
        D(86.1f, 72.3f, 2.8f, 1f, 0.12f, dark, 19.95f);

        // Trolley over the hook, hook below the existing block (x 111.6–112.4, y 16–17)
        D(111.3f, 72.45f, 1.4f, 0.7f, 0.35f, dark, 19.6f);
        D(111.55f, 72.35f, 0.9f, 0.05f, 0.75f, craneYellow, 16.1f);        // sheave plates
        D(111.55f, 73.2f, 0.9f, 0.05f, 0.75f, craneYellow, 16.1f);
        D(111.95f, 72.75f, 0.1f, 0.1f, 0.55f, steel, 15.45f);              // shank
        D(111.95f, 72.75f, 0.35f, 0.1f, 0.1f, steel, 15.35f);              // hook
        D(112.2f, 72.75f, 0.1f, 0.1f, 0.3f, steel, 15.35f);
        D(111.55f, 72.73f, 0.9f, 0.14f, 0.14f, hazard, 16.85f);            // striped weight

        // Warning lights at the jib tips and apex
        Blob(P(86.1f, sTop, 21.15f), Vector3.one * 0.25f, redLight);
        Blob(P(112.9f, sTop, 21.15f), Vector3.one * 0.25f, redLight);
        Blob(apex + Vector3.up * 0.2f, Vector3.one * 0.3f, redLight);
    }

    // ------------------------------------------------------------------ Fence

    /// <summary>Mesh fence over the two original 1 m fence colliders: posts on concrete feet, rails, mesh, signs.</summary>
    static void Fence()
    {
        // South side: x 84.5–115 at s 79.6–79.8; east side: s 58.75–79.75 at x 114.8–115
        for (float x = 84.6f; x <= 115f; x += 2.5f) Post(x, 79.7f);
        for (float s = 58.85f; s <= 79.7f; s += 2.5f) Post(114.9f, s);
        D(84.5f, 79.69f, 30.5f, 0.02f, 0.95f, mesh, 0.15f, 0.5f);
        D(114.89f, 58.75f, 0.02f, 21f, 0.95f, mesh, 0.15f, 0.5f);
        foreach (float ry in new[] { 0.2f, 1.08f })
        {
            D(84.5f, 79.67f, 30.5f, 0.05f, 0.04f, steel, ry);
            D(114.87f, 58.75f, 0.05f, 21f, 0.04f, steel, ry);
        }
        // Warning signs facing the streets
        D(92f, 79.82f, 1f, 0.02f, 0.7f, sign, 0.3f);
        D(106f, 79.82f, 1f, 0.02f, 0.7f, sign, 0.3f);
        D(115.02f, 66f, 0.02f, 1f, 0.7f, sign, 0.3f);
    }

    static void Post(float x, float s)
    {
        D(x - 0.3f, s - 0.12f, 0.6f, 0.24f, 0.12f, concrete, 0.15f, 1f);
        D(x - 0.025f, s - 0.025f, 0.05f, 0.05f, 1.05f, steel, 0.15f);
    }

    // ------------------------------------------------------------------ Concrete frame

    /// <summary>
    /// A half-built frame at x 86–94, s 71–78.5: ground slab, 3 × 3 columns, the first-floor slab poured over
    /// the west two-thirds (solid, 3.9 m) with rebar mesh and formwork over the rest, starter bars sticking up.
    /// Climb up via a brick pallet (1.15 m) and a stack of formwork panels (2.3 m) on its north side.
    /// </summary>
    static void ConcreteFrame()
    {
        const float x0 = 86f, x1 = 94f, s0 = 71f, s1 = 78.5f, gy = 0.4f, fy = 3.9f, slabT = 0.3f;
        S(x0, s0, x1 - x0, s1 - s0, gy - 0.15f, concrete, 0.15f, 4f);

        float[] cx = { 86.2f, 89.8f, 93.4f }, cs = { 71.2f, 74.55f, 77.9f };
        for (int i = 0; i < 3; i++)
            foreach (float s in cs)
            {
                float top = i < 2 ? fy - slabT : fy + 1.2f;             // east line stands proud of the slab
                S(cx[i], s, 0.4f, 0.4f, top - gy, concrete, gy, 2f);
                StarterBars(cx[i], s, i < 2 ? fy : top);
            }

        // Poured slab over the west two bays (solid), formwork + rebar mesh over the east bay (decor)
        S(x0, s0, 90.2f - x0, s1 - s0, slabT, concrete, fy - slabT, 4f);
        D(90.2f, s0, x1 - 90.2f, s1 - s0, 0.05f, ply, fy - slabT - 0.05f);
        D(90.2f, s0 - 0.05f, x1 - 90.2f, 0.05f, 0.35f, ply, fy - slabT);
        D(90.2f, s1, x1 - 90.2f, 0.05f, 0.35f, ply, fy - slabT);
        D(x1, s0, 0.05f, s1 - s0, 0.35f, ply, fy - slabT);
        for (float x = 90.4f; x < x1; x += 0.3f) D(x, s0, 0.02f, s1 - s0, 0.02f, rebar, fy - 0.15f);
        for (float s = s0 + 0.2f; s < s1; s += 0.3f) D(90.2f, s, x1 - 90.2f, 0.02f, 0.02f, rebar, fy - 0.13f);

        // Props under the slabs
        for (float x = 87.4f; x < x1 - 0.5f; x += 1.2f)
            for (float s = 72.4f; s < s1 - 0.4f; s += 1.6f)
            {
                if (Mathf.Abs(x - 89.95f) < 0.5f) continue;
                D(x, s, 0.06f, 0.06f, fy - slabT - gy - 0.05f, steel, gy);
                D(x - 0.1f, s - 0.1f, 0.26f, 0.26f, 0.03f, steel, fy - slabT - 0.08f);
            }

        // Way up: brick pallet → stacked formwork panels → slab
        BrickPallet(87f, 69.8f, 1.0f);
        S(88.2f, 69.8f, 1.2f, 1.2f, 2.15f, ply, 0.15f);
        for (float y = 0.4f; y < 2.3f; y += 0.25f) D(88.18f, 69.78f, 1.24f, 1.24f, 0.02f, wood, y);

        // Hazard tape along the open edges of the slab
        D(x0, s0 - 0.02f, 90.2f - x0, 0.02f, 0.08f, hazard, fy + 0.9f);
        for (float x = x0 + 0.05f; x < 90.2f; x += 2f) D(x, s0 + 0.05f, 0.05f, 0.05f, 1f, steel, fy);
    }

    static void StarterBars(float x, float s, float y)
    {
        foreach (float ox in new[] { 0.06f, 0.32f })
            foreach (float os in new[] { 0.06f, 0.32f })
                D(x + ox, s + os, 0.025f, 0.025f, 0.8f, rebar, y);
    }

    // ------------------------------------------------------------------ Scaffold

    /// <summary>Scaffold along the frame's south face: standards, ledgers and braces to climb, boards to stand on at two lifts.</summary>
    static void Scaffold()
    {
        const float x0 = 86f, x1 = 93.8f, sIn = 78.65f, sOut = 79.4f;
        for (float x = x0; x <= x1 + 0.01f; x += 1.95f)
        {
            D(x, sIn, 0.05f, 0.05f, 5.2f, steel, 0.15f);
            D(x, sOut, 0.05f, 0.05f, 5.2f, steel, 0.15f);
            D(x - 0.1f, sIn - 0.1f, 0.25f, 0.25f, 0.03f, steel, 0.15f);
            D(x - 0.1f, sOut - 0.1f, 0.25f, 0.25f, 0.03f, steel, 0.15f);
            foreach (float s in new[] { sIn, sOut }) RE4Pipe.Add(P(x + 0.025f, s + 0.025f, 0.15f), P(x + 0.025f, s + 0.025f, 5.35f), 0.025f);
        }
        foreach (float y in new[] { 1.95f, 3.9f, 5.0f })
        {
            foreach (float s in new[] { sIn, sOut }) RE4Pipe.Add(P(x0, s + 0.025f, y + 0.025f), P(x1 + 0.05f, s + 0.025f, y + 0.025f), 0.025f);
            D(x0, sIn, x1 - x0 + 0.05f, 0.05f, 0.05f, steel, y);
            D(x0, sOut, x1 - x0 + 0.05f, 0.05f, 0.05f, steel, y);
        }
        foreach (float y in new[] { 1.9f, 3.85f })
        {
            for (float s = sIn + 0.05f; s < sOut - 0.1f; s += 0.24f) D(x0, s, x1 - x0, 0.22f, 0.05f, ply, y);
            D(x0, sOut + 0.05f, x1 - x0, 0.03f, 0.15f, ply, y + 0.05f);    // toe board
            RE4Kit.Solid(x0, sIn + 0.05f, x1 - x0, sOut - sIn - 0.05f, 0.22f, y - 0.17f, ply);
        }
        for (float x = x0; x < x1 - 1f; x += 3.9f)
            Strut(P(x, sOut + 0.08f, 0.2f), P(x + 3.9f, sOut + 0.08f, 3.9f), 0.05f, steel);
    }

    // ------------------------------------------------------------------ Cabin, toilet, skip

    static void Cabin()
    {
        // Site office (solid) with windows, door, steps and a door light
        S(107.5f, 60f, 6f, 2.6f, 2.6f, cabin, 0.15f);
        D(107.4f, 59.9f, 6.2f, 2.8f, 0.12f, dark, 2.75f);                 // roof
        D(107.4f, 59.9f, 6.2f, 2.8f, 0.2f, dark, 0.15f);                  // skids
        foreach (float wx in new[] { 108.2f, 110.6f })
            D(wx, 59.97f, 1.4f, 0.03f, 0.9f, glass, 1.3f);
        D(112.2f, 59.96f, 0.9f, 0.04f, 2.05f, steel, 0.35f);              // door
        S(111.9f, 59.1f, 1.5f, 0.8f, 0.2f, steel, 0.15f);                 // step
        Blob(P(112.65f, 59.9f, 2.55f), new Vector3(0.25f, 0.12f, 0.12f), lamp);
        var l = new GameObject("SiteLight").AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.9f, 0.75f);
        l.intensity = 1.6f;
        l.range = 8f;
        l.shadows = LightShadows.None;
        l.transform.position = P(112.65f, 59.4f, 2.4f);

        // Portable toilet
        S(113.65f, 63f, 1f, 1.1f, 2.2f, toilet, 0.15f);
        D(113.6f, 62.95f, 1.1f, 1.2f, 0.1f, white, 2.35f);
        D(113.75f, 62.97f, 0.8f, 0.03f, 1.9f, white, 0.3f);

        // Skip: solid body, striped ends, rubble heaped above the rim
        S(86f, 59.5f, 4f, 2f, 1.1f, skipMat, 0.15f);
        D(85.97f, 59.5f, 0.03f, 2f, 0.3f, hazard, 0.9f, 1f);
        D(90f, 59.5f, 0.03f, 2f, 0.3f, hazard, 0.9f, 1f);
        var rng = new System.Random(9);
        for (int i = 0; i < 14; i++)
        {
            float rx = 86.3f + (float)rng.NextDouble() * 3.2f, rs = 59.7f + (float)rng.NextDouble() * 1.4f;
            float rw = 0.2f + (float)rng.NextDouble() * 0.5f;
            if (i % 3 == 0) D(rx, rs, rw * 2f, 0.12f, 0.06f, wood, 1.25f + (float)rng.NextDouble() * 0.2f);
            else D(rx, rs, rw, rw * 0.8f, rw * 0.5f, rubble, 1.2f);
        }
    }

    // ------------------------------------------------------------------ Materials and clutter

    static void Materials()
    {
        // Sand and gravel heaps
        Blob(P(92.3f, 60.9f, 0.15f), new Vector3(3f, 1.3f, 2.4f), sand);
        Blob(P(95.6f, 61.3f, 0.15f), new Vector3(2.4f, 1f, 2f), gravel);

        // Bricks and cement on pallets
        BrickPallet(97.8f, 60f, 0.95f);
        BrickPallet(99.2f, 60f, 0.75f);
        D(101f, 60f, 1.2f, 1f, 0.14f, wood, 0.15f);
        for (int layer = 0; layer < 5; layer++)
            for (int b = 0; b < 3; b++)
            {
                bool rotate = layer % 2 == 1;
                if (!rotate) D(101.05f, 60.03f + b * 0.32f, 1.1f, 0.3f, 0.12f, bags, 0.29f + layer * 0.12f);
                else D(101.05f + b * 0.37f, 60.03f, 0.35f, 0.94f, 0.12f, bags, 0.29f + layer * 0.12f);
            }
        Block(101f, 60f, 1.2f, 1f, 0.75f, 0.15f);

        // Rebar bundle on timber sleepers
        foreach (float sx in new[] { 88.5f, 92f, 95.5f }) D(sx, 63.1f, 0.15f, 0.7f, 0.12f, wood, 0.15f);
        for (int i = 0; i < 12; i++)
            D(88f, 63.2f + (i % 6) * 0.08f, 8f, 0.025f, 0.025f, rebar, 0.27f + (i / 6) * 0.03f);

        // Pipe stack
        for (int i = 0; i < 3; i++) Cyl(P(100f, 63.3f + i * 0.5f, 0.4f), 0.5f, 5f, Vector3.right, steel);
        for (int i = 0; i < 2; i++) Cyl(P(100f, 63.55f + i * 0.5f, 0.83f), 0.5f, 5f, Vector3.right, steel);
        Block(97.5f, 63.05f, 5f, 1.5f, 0.95f, 0.15f);

        // Timber planks
        S(103.5f, 69.5f, 4f, 0.8f, 0.4f, wood, 0.15f);
        for (float y = 0.23f; y < 0.55f; y += 0.08f) D(103.48f, 69.48f, 4.04f, 0.84f, 0.01f, dark, y);

        // Cable drum lying on its side
        Cyl(P(106.5f, 76.5f, 0.85f), 1.4f, 0.9f, Vector3.forward, ply);
        Cyl(P(106.5f, 76.5f, 0.85f), 0.9f, 0.92f, Vector3.forward, dark);
        Block(105.8f, 76.05f, 1.4f, 0.9f, 1.4f, 0.15f);

        // Wheelbarrow
        D(96.2f, 75.7f, 0.9f, 0.6f, 0.3f, toilet, 0.5f);
        Cyl(P(97.25f, 76f, 0.35f), 0.4f, 0.08f, Vector3.forward, dark);
        D(95.3f, 75.72f, 1.6f, 0.04f, 0.04f, steel, 0.55f);
        D(95.3f, 76.24f, 1.6f, 0.04f, 0.04f, steel, 0.55f);

        // Concrete barriers along part of the yard side
        foreach (float bx in new[] { 103f, 106.2f })
        {
            S(bx, 58.85f, 3f, 0.6f, 0.8f, concrete, 0.15f, 2f);
            D(bx, 58.83f, 3f, 0.02f, 0.2f, hazard, 0.65f, 1f);
        }

        // Cones: the open west edge and round the hook's drop zone
        foreach (float s in new[] { 60f, 63f, 69.5f, 72f, 75f, 78f }) Cone(85.2f, s);
        foreach (var (x, s) in new[] { (110.4f, 71.6f), (113f, 71.6f), (110.4f, 74.2f), (113f, 74.2f) }) Cone(x, s);

        // Puddles
        D(91f, 64.5f, 2f, 1.1f, 0.004f, puddle, 0.156f);
        D(96.8f, 74.3f, 2.4f, 1.5f, 0.004f, puddle, 0.156f);
        D(109f, 65.2f, 1.6f, 1.2f, 0.004f, puddle, 0.156f);
    }

    static void BrickPallet(float x, float s, float h)
    {
        S(x, s, 1.2f, 1f, h, brick, 0.15f, 2f);
        D(x - 0.02f, s - 0.02f, 1.24f, 1.04f, 0.14f, wood, 0.15f);
        D(x - 0.02f, s + 0.3f, 1.24f, 0.03f, h - 0.1f, white, 0.2f);       // banding straps
        D(x - 0.02f, s + 0.7f, 1.24f, 0.03f, h - 0.1f, white, 0.2f);
    }

    static void Cone(float x, float s)
    {
        D(x - 0.2f, s - 0.2f, 0.4f, 0.4f, 0.04f, cone, 0.15f);
        Cyl(P(x, s, 0.5f), 0.22f, 0.7f, Vector3.up, cone);
        Cyl(P(x, s, 0.55f), 0.24f, 0.12f, Vector3.up, white);
    }

    // ------------------------------------------------------------------ Floodlights

    /// <summary>Lighting tower: generator, mast, a bar of lamps and a real spotlight aimed along <paramref name="aim"/>.</summary>
    static void Floodlight(float x, float s, Vector3 aim)
    {
        S(x - 0.5f, s - 0.4f, 1f, 0.8f, 1f, skipMat, 0.15f);
        D(x - 0.05f, s - 0.05f, 0.1f, 0.1f, 6f, steel, 1.15f);
        RE4Pipe.Add(P(x, s, 1.15f), P(x, s, 6.9f), 0.05f);
        Vector3 head = P(x, s, 7.1f);
        Vector3 dir = aim.normalized;
        Vector3 across = Vector3.Cross(Vector3.up, new Vector3(dir.x, 0f, dir.z).normalized);
        Strut(head - across * 0.8f, head + across * 0.8f, 0.08f, steel);
        for (int i = -1; i <= 1; i += 2)
        {
            var go = Prims.Make(PrimitiveType.Cube, null, head + across * (0.45f * i) + dir * 0.1f,
                                new Vector3(0.6f, 0.45f, 0.12f), lamp, false, Quaternion.LookRotation(dir));
            go.name = "SiteDecor";
            RE4Buildings.AddDecor(go);
        }
        var l = new GameObject("Floodlight").AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = new Color(1f, 0.95f, 0.85f);
        l.intensity = 3f;
        l.range = 35f;
        l.spotAngle = 80f;
        l.shadows = LightShadows.None;
        l.transform.SetPositionAndRotation(head + dir * 0.3f, Quaternion.LookRotation(dir));
    }

    // ------------------------------------------------------------------ Textures

    const int Size = 128;
    static float Hash(int x, int y, int seed) => RE4Streets.Hash(x, y, seed);

    /// <summary>Corrugated steel: 8 ribs per repeat (0.3 m at 2.4 m), near white, with rust streaks and dents.</summary>
    static Texture2D MakeCorrugated()
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float rib = Mathf.Sin(u * 8f * 6.2832f);
                float c = 0.88f + 0.12f * rib;
                c *= 0.92f + 0.08f * RE4Streets.Fbm(u, v, 4, 4, 181);
                float rust = RE4Streets.Fbm(u, v, 8, 3, 182);
                Color col = new Color(c, c, c);
                if (rust > 0.62f) col = Color.Lerp(col, new Color(0.55f, 0.3f, 0.18f), (rust - 0.62f) * 2.5f);
                col *= 0.97f + 0.03f * Hash(x, y, 183);
                col.a = 1f;
                px[y * Size + x] = col;
            }
        return RE4Streets.Finish(px, Size, Size);
    }

    /// <summary>Yellow and black diagonal hazard stripes.</summary>
    static Texture2D MakeHazard()
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool yellow = ((x + y) / 16) % 2 == 0;
                Color c = yellow ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.08f, 0.08f, 0.08f);
                c *= 0.92f + 0.08f * Hash(x, y, 191);
                c.a = 1f;
                px[y * Size + x] = c;
            }
        return RE4Streets.Finish(px, Size, Size);
    }

    /// <summary>Chain-link mesh: diagonal wires, alpha 0 in the gaps (for the cutout shader).</summary>
    static Texture2D MakeMesh()
    {
        const int n = 64;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int a = (x + y) % 16, b = (x - y + 64) % 16;
                bool wire = a < 2 || b < 2;
                px[y * n + x] = new Color(1f, 1f, 1f, wire ? 1f : 0f);
            }
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4,
        };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>Warning sign: yellow board, black border, black triangle with a yellow exclamation mark.</summary>
    static Texture2D MakeSign()
    {
        const int w = 128, h = 96;
        var px = new Color[w * h];
        var yel = new Color(0.95f, 0.78f, 0.12f);
        var blk = new Color(0.06f, 0.06f, 0.06f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = yel;
                if (x < 5 || x >= w - 5 || y < 5 || y >= h - 5) c = blk;
                // Triangle: apex at top centre, base near the bottom (row 0 is the bottom)
                float ty = (y - 14f) / 66f;                                  // 0 at base, 1 at apex
                float half = (1f - ty) * 40f;
                if (ty >= 0f && ty <= 1f && Mathf.Abs(x - w / 2f) < half)
                {
                    c = blk;
                    bool bar = Mathf.Abs(x - w / 2f) < 4f && y > 34 && y < 64;
                    bool dot = Mathf.Abs(x - w / 2f) < 4f && y > 22 && y < 29;
                    if (bar || dot) c = yel;
                }
                c *= 0.94f + 0.06f * Hash(x, y, 201);
                c.a = 1f;
                px[y * w + x] = c;
            }
        var t = RE4Streets.Finish(px, w, h);
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }
}
