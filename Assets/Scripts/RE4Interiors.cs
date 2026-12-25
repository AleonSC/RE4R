using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fit-out for the enterable outer-ring buildings: wall finishes with skirting, floor coverings, ceilings,
/// lights, windows seen from inside, and furniture. The ground floor is a shop/bar; each upper storey is a
/// flat, an office or a storeroom.
/// <para>
/// Works in the interior's local frame (see <c>RE4CityBlock.Interior</c>): a = metres along the street face,
/// c = metres in from the back (alley) wall. The back strip c &lt; 2.4 m holds the ramps and stays clear.
/// Big pieces (sofas, beds, desks, racks…) are solid; small ones (chairs, stools, lamps, books) are decor.
/// </para>
/// </summary>
public static partial class RE4Interiors
{
    public struct Frame
    {
        public float x, s, w, d;
        public bool alongX, south, east;
    }

    const float T = 0.4f, RampW = 2f, Slab = 0.3f, DoorW = 2.4f, DoorH = 3f, Floor0 = 0.15f;
    /// <summary>Furniture stays at c ≥ this (clear of the ramp strip).</summary>
    const float Clear = T + RampW + 0.8f;

    // ------------------------------------------------------------------ The shell

    /// <summary>Heights above each floor: a window's sill, and how tall it is. Low enough to vault.</summary>
    public const float Sill = 0.95f, Tall = 1.5f;
    /// <summary>Foot and top of the shop windows' glass, above the street.</summary>
    public const float ShopSill = 1f, ShopTop = 2.65f;
    /// <summary>Lengths of the shop windows left (from 1.5 m) and right (from 2 m past the middle) of the front door.</summary>
    public static float LeftShop(float len) => len * 0.5f - 5.45f;
    public static float RightShop(float len) => len * 0.5f - 3.5f;
    /// <summary>The shop counter starts here and stops short of the smashed pane.</summary>
    public const float CounterAt = 1.25f;
    public static float Counter(float len) => Mathf.Min(3f, len * 0.5f - 7.5f);

    /// <summary>A hole in a wall (open), or a window you only see daylight through.</summary>
    public struct Hole { public float a0, a1, y0, y1; public bool open, door; }

    /// <summary>
    /// The doors and windows of one hollow building. Walls: 0 front, 1 back (measured along the street), 2 the end
    /// where that starts, 3 the far end (measured in from the back). Heights are from the street.
    /// </summary>
    public sealed class Shell
    {
        public float len, dep, storey;
        public int storeys;
        public readonly List<Hole>[] walls = { new List<Hole>(), new List<Hole>(), new List<Hole>(), new List<Hole>() };

        void Add(int wall, float a, float width, float y, float height, bool open, bool door = false) =>
            walls[wall].Add(new Hole { a0 = a, a1 = a + width, y0 = y, y1 = y + height, open = open, door = door });

        public static Shell Plan(float len, float dep, int storeys, float storey)
        {
            var sh = new Shell { len = len, dep = dep, storeys = storeys, storey = storey };
            sh.Add(0, len * 0.5f - DoorW * 0.5f, DoorW, 0f, DoorH, true, true);      // onto the street
            sh.Add(1, len - DoorW - 1f, DoorW, 0f, DoorH, true, true);               // onto the alley

            // Shop windows: the last pane of the left one and the middle two of the right one are out
            void Shop(float a, float width, int first, int count)
            {
                int panes = RE4Buildings.Panes(width);
                float pw = width / panes;
                for (int k = 0; k < panes; k++)
                    if (k < first || k >= first + count) sh.Add(0, a + k * pw, pw, ShopSill, ShopTop - ShopSill, false);
                sh.Add(0, a + first * pw, pw * count, ShopSill, ShopTop - ShopSill, true);
            }
            float left = LeftShop(len), right = RightShop(len);
            Shop(1.5f, left, RE4Buildings.Panes(left) - 1, 1);
            Shop(len * 0.5f + 2f, right, RE4Buildings.Panes(right) / 2 - 1, 2);

            sh.Add(1, 9f, 1.5f, ShopSill, 1.6f, true);                               // back: past the foot of the ramp
            sh.Add(2, dep * 0.5f + 1.6f, 1.5f, ShopSill, 1.6f, true);                // side street

            // Upstairs: every third window on the street side is open, to climb in at or jump out of
            for (int k = 1; k < storeys; k++)
            {
                int i = 0;
                for (float a = 2f; a + 1.4f < len - 1f; a += RE4Buildings.WindowPitch, i++)
                    sh.Add(0, a, 1.4f, storey * k + Sill, Tall, i % 3 == 1);
            }
            return sh;
        }

        /// <summary>Every open window: (wall, hole).</summary>
        public void EachWindow(System.Action<int, Hole> what)
        {
            for (int i = 0; i < 4; i++)
                foreach (var o in walls[i]) if (o.open && !o.door) what(i, o);
        }

        /// <summary>The solid parts of a wall within [a0, a1] × [y0, y1], as rectangles round its open holes.</summary>
        public IEnumerable<(float a0, float a1, float y0, float y1)> Solid(int wall, float a0, float a1, float y0, float y1)
        {
            var cuts = new List<float> { a0, a1 };
            foreach (var o in walls[wall])
                if (o.open && o.y1 > y0 && o.y0 < y1)
                    foreach (float c in new[] { o.a0, o.a1 }) if (c > a0 && c < a1) cuts.Add(c);
            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float mid = (cuts[i] + cuts[i + 1]) * 0.5f, from = y0;
                if (cuts[i + 1] - cuts[i] < 0.005f) continue;
                var over = walls[wall].FindAll(o => o.open && o.a0 < mid && o.a1 > mid && o.y1 > y0 && o.y0 < y1);
                over.Sort((p, q) => p.y0.CompareTo(q.y0));
                foreach (var o in over)
                {
                    if (o.y0 - from > 0.005f) yield return (cuts[i], cuts[i + 1], from, o.y0);
                    from = Mathf.Max(from, o.y1);
                }
                if (y1 - from > 0.005f) yield return (cuts[i], cuts[i + 1], from, y1);
            }
        }

        /// <summary>An open window on the storey at y looks onto [a0, a1] along a wall: keep furniture out of the way.</summary>
        public bool Opens(int wall, float a0, float a1, float y)
        {
            foreach (var o in walls[wall])
                if (o.open && o.a1 > a0 - 0.15f && o.a0 < a1 + 0.15f && o.y0 > y - 0.3f && o.y0 < y + 2f) return true;
            return false;
        }
    }

    static Shell shell;

    enum Use { Shop, Flat, Office, Store }

    static bool made;
    static Material paintShop, paintOffice, wallpaper, skirting, ceiling, boards, lino, concreteFloor, rug,
                    wood, darkWood, fabric, fabric2, sheet, blanket, metal, black, screen, bulb, panel,
                    cardboard, barrel, whiteboard, rail, fridge, leaves;
    static Material[] bottles, books, pictures, daylight;

    static Frame F;
    static System.Random rng = new System.Random(5);

    // ------------------------------------------------------------------ Materials

    static void MakeMaterials()
    {
        if (made) return;
        made = true;
        Material Tex(Texture t, Color c, float g = 0.15f) => RE4Streets.Textured(t, c, g);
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

        var plaster = RE4Buildings.Plaster;
        paintShop = Tex(plaster, new Color(0.86f, 0.8f, 0.66f), 0.1f);
        paintOffice = Tex(plaster, new Color(0.8f, 0.83f, 0.8f), 0.1f);
        wallpaper = Tex(MakeWallpaper(), Color.white, 0.1f);
        skirting = Col(0.3f, 0.2f, 0.13f, 0.4f);
        ceiling = Tex(plaster, new Color(0.93f, 0.92f, 0.9f), 0.05f);
        boards = Tex(MakeBoards(), Color.white, 0.35f);
        lino = Tex(MakeLino(), Color.white, 0.45f);
        concreteFloor = Tex(RE4Streets.Concrete.mainTexture, new Color(0.85f, 0.85f, 0.85f), 0.2f);
        rug = Tex(MakeRug(), Color.white, 0.02f);
        wood = Col(0.5f, 0.33f, 0.2f, 0.35f);
        darkWood = Col(0.28f, 0.18f, 0.11f, 0.4f);
        Sfx.SetSurface(Sfx.Surface.Wood, boards, wood, darkWood);
        fabric = Col(0.25f, 0.33f, 0.4f, 0.05f);
        fabric2 = Col(0.5f, 0.22f, 0.15f, 0.05f);
        sheet = Col(0.9f, 0.9f, 0.86f, 0.05f);
        blanket = Col(0.55f, 0.45f, 0.3f, 0.05f);
        metal = Col(0.55f, 0.57f, 0.6f, 0.5f);
        black = Col(0.06f, 0.06f, 0.07f, 0.6f);
        screen = Glow(new Color(0.35f, 0.5f, 0.6f), 0.8f);
        bulb = Glow(new Color(1f, 0.9f, 0.7f), 2f);
        panel = Glow(new Color(0.92f, 0.95f, 1f), 1.2f);
        cardboard = Col(0.6f, 0.45f, 0.28f, 0.05f);
        barrel = Col(0.2f, 0.35f, 0.55f, 0.4f);
        whiteboard = Col(0.95f, 0.95f, 0.95f, 0.7f);
        rail = Col(0.15f, 0.15f, 0.16f, 0.5f);
        fridge = Col(0.85f, 0.86f, 0.86f, 0.6f);
        leaves = Col(0.22f, 0.42f, 0.18f, 0.1f);

        bottles = new[] { Col(0.15f, 0.4f, 0.15f, 0.8f), Col(0.45f, 0.25f, 0.1f, 0.8f), Col(0.75f, 0.75f, 0.7f, 0.8f), Col(0.5f, 0.1f, 0.12f, 0.8f) };
        books = new[] { Col(0.5f, 0.12f, 0.1f), Col(0.12f, 0.25f, 0.45f), Col(0.2f, 0.4f, 0.2f), Col(0.7f, 0.6f, 0.4f), Col(0.15f, 0.15f, 0.15f) };
        pictures = new[] { Col(0.3f, 0.45f, 0.55f), Col(0.6f, 0.5f, 0.3f), Col(0.35f, 0.5f, 0.3f), Col(0.55f, 0.3f, 0.35f) };
        daylight = new Material[3];
        for (int i = 0; i < 3; i++)
        {
            // Windows from inside: the same frames, glowing with daylight (moonlight at night).
            var tex = RE4Buildings.WindowTexture(i);
            var m = Tex(tex, new Color(0.9f, 0.92f, 0.95f), 0.8f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            RE4Surfaces.Timed(m, "_EmissionColor", new Color(0.12f, 0.17f, 0.26f), new Color(0.9f, 0.95f, 1f) * 1.8f);
            daylight[i] = m;
        }
    }

    // ------------------------------------------------------------------ Local-frame helpers

    /// <summary>Box in the local frame: along [a, a + la], depth [c, c + lc], height [y, y + h].</summary>
    static GameObject B(float a, float c, float la, float lc, float h, Material m, float y, bool solid = false, float tile = 0f)
    {
        float x, s, w, d;
        if (F.alongX) { x = F.x + a; s = F.south ? F.s + c : F.s + F.d - c - lc; w = la; d = lc; }
        else { x = F.east ? F.x + c : F.x + F.w - c - lc; s = F.s + a; w = lc; d = la; }
        var go = RE4Streets.Box(x, s, w, d, h, m, y, solid, tile);
        go.name = solid ? "Furniture" : "InteriorDecor";
        if (!solid) RE4Buildings.AddDecor(go);
        return go;
    }

    /// <summary>Invisible collider: one solid block standing in for a detailed piece.</summary>
    static void Solid(float a, float c, float la, float lc, float h, float y)
    {
        var go = B(a, c, la, lc, h, black, y, true);
        go.GetComponent<Renderer>().enabled = false;
    }

    /// <summary>Upright cylinder centred at (a, c), diameter dia, height h from y.</summary>
    static void Cyl(float a, float c, float dia, float h, Material m, float y)
    {
        Vector3 p = LP(a, c, y + h * 0.5f);
        var go = Prims.Make(PrimitiveType.Cylinder, null, p, new Vector3(dia, h * 0.5f, dia), m, false);
        go.name = "InteriorDecor";
        RE4Buildings.AddDecor(go);
    }

    static Vector3 LP(float a, float c, float y) => F.alongX
        ? RE4CityBlock.P(F.x + a, F.south ? F.s + c : F.s + F.d - c, y)
        : RE4CityBlock.P(F.east ? F.x + c : F.x + F.w - c, F.s + a, y);

    static float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);

    // ------------------------------------------------------------------ Entry point

    /// <summary>
    /// Fit out one interior; its size, storeys, doors and windows are those of <paramref name="plan"/>.
    /// </summary>
    public static void Furnish(Frame frame, Shell plan, int variant)
    {
        MakeMaterials();
        F = frame;
        shell = plan;
        float len = plan.len, dep = plan.dep, storey = plan.storey;
        int n = plan.storeys;

        for (int k = 0; k < n; k++)
        {
            float y = k == 0 ? Floor0 : k * storey;
            float top = (k + 1) * storey - Slab;
            Use use = UseOf(k, variant);
            int pick = variant * 5 + k;

            // Floor, ceiling (both clear of the ramp strip and its hole), walls
            Material floor = use == Use.Flat ? boards : use == Use.Office ? lino : use == Use.Store ? concreteFloor : boards;
            float ftile = use == Use.Office ? 1.2f : use == Use.Store ? 4f : 2f;
            B(T, T + RampW, len - 2f * T, dep - 2f * T - RampW, 0.006f, floor, y, false, ftile);
            B(T, T + RampW, len - 2f * T, dep - 2f * T - RampW, 0.006f, ceiling, top - 0.006f, false, 3f);

            Material wall = use == Use.Shop ? paintShop : use == Use.Flat ? wallpaper : use == Use.Office ? paintOffice : null;
            if (wall != null) Walls(len, dep, y, top, wall);

            InnerWindows(len, dep, y, top);

            switch (use)
            {
                case Use.Shop: Shop(len, dep, y, pick); break;
                case Use.Flat: if (!FlatModels(len, dep, y, pick)) Flat(len, dep, y); break;
                case Use.Office: if (!OfficeModels(len, dep, y, pick)) Office(len, dep, y); break;
                case Use.Store: Store(len, dep, y); break;
            }

            if (use == Use.Office)
            {
                for (float a = len * 0.25f; a < len - 2f; a += len * 0.25f)
                    B(a - 0.6f, dep * 0.5f, 1.2f, 0.6f, 0.04f, panel, top - 0.04f);
            }
            else Pendant(len * 0.5f, dep * 0.5f, y + storey - 0.7f, top);
        }
    }

    // ------------------------------------------------------------------ Shell finishes

    /// <summary>Wall lining with a skirting board on all four inner faces, round the doors and open windows.</summary>
    static void Walls(float len, float dep, float y, float top, Material m)
    {
        const float th = 0.02f, sk = 0.04f, skH = 0.12f;
        for (int wall = 0; wall < 4; wall++)
        {
            bool street = wall < 2;
            float from = street ? T : T + th, to = street ? len - T : dep - T - th;
            foreach (var (a0, a1, y0, y1) in shell.Solid(wall, from, to, y, top))
            {
                bool skirt = y0 < y + 0.01f;
                switch (wall)
                {
                    case 0: B(a0, dep - T - th, a1 - a0, th, y1 - y0, m, y0, false, 3f); if (skirt) B(a0, dep - T - sk, a1 - a0, sk, skH, skirting, y0); break;
                    case 1: B(a0, T, a1 - a0, th, y1 - y0, m, y0, false, 3f); if (skirt) B(a0, T, a1 - a0, sk, skH, skirting, y0); break;
                    case 2: B(T, a0, th, a1 - a0, y1 - y0, m, y0, false, 3f); if (skirt) B(T, a0, sk, a1 - a0, skH, skirting, y0); break;
                    default: B(len - T - th, a0, th, a1 - a0, y1 - y0, m, y0, false, 3f); if (skirt) B(len - T - sk, a0, sk, a1 - a0, skH, skirting, y0); break;
                }
            }
        }
    }

    /// <summary>The street-face windows that still have their glass, seen from inside: daylight, and an inner sill.</summary>
    static void InnerWindows(float len, float dep, float y, float top)
    {
        foreach (var o in shell.walls[0])
        {
            if (o.y0 < y || o.y1 > top) continue;
            if (!o.open) RE4Streets.Upright(B(o.a0, dep - T - 0.06f, o.a1 - o.a0, 0.035f, o.y1 - o.y0, daylight[rng.Next(3)], o.y0));
            if (!o.open && o.y0 > ShopTop) B(o.a0 - 0.1f, dep - T - 0.2f, o.a1 - o.a0 + 0.2f, 0.18f, 0.05f, wood, o.y0 - 0.05f);
        }
    }

    /// <summary>Pendant light under the ceiling: cord, shade and glowing bulb (the storey's point light sits here).</summary>
    static void Pendant(float a, float c, float y, float top)
    {
        B(a - 0.01f, c - 0.01f, 0.02f, 0.02f, top - y - 0.15f, rail, y + 0.15f);
        Cyl(a, c, 0.45f, 0.18f, darkWood, y + 0.05f);
        Cyl(a, c, 0.14f, 0.1f, bulb, y - 0.02f);
    }

    // ------------------------------------------------------------------ Furniture

    /// <summary>Chair facing +c (faceSign 1) or −c (−1): seat, back, legs as one block.</summary>
    static void Chair(float a, float c, float y, int faceSign, Material m)
    {
        B(a - 0.22f, c - 0.22f, 0.44f, 0.44f, 0.05f, m, y + 0.43f);
        B(a - 0.2f, c - 0.2f, 0.04f, 0.04f, 0.43f, m, y);
        B(a + 0.16f, c - 0.2f, 0.04f, 0.04f, 0.43f, m, y);
        B(a - 0.2f, c + 0.16f, 0.04f, 0.04f, 0.43f, m, y);
        B(a + 0.16f, c + 0.16f, 0.04f, 0.04f, 0.43f, m, y);
        float bc = faceSign > 0 ? c - 0.22f : c + 0.18f;
        B(a - 0.22f, bc, 0.44f, 0.04f, 0.45f, m, y + 0.48f);
    }

    /// <summary>
    /// Bookcase standing against an end wall (at a = <paramref name="wall"/>, the far end if <paramref name="farEnd"/>),
    /// running from c to c + width, <paramref name="depth"/> deep, filled with books.
    /// </summary>
    static void Bookcase(float wall, bool farEnd, float c, float width, float depth, float h, int levels, float y)
    {
        float a = farEnd ? wall - depth : wall;
        B(a, c, depth, 0.04f, h, darkWood, y);                         // sides
        B(a, c + width - 0.04f, depth, 0.04f, h, darkWood, y);
        B(farEnd ? wall - 0.02f : wall, c, 0.02f, width, h, darkWood, y); // back
        for (int i = 0; i <= levels; i++)
        {
            float sy = y + 0.08f + i * (h - 0.12f) / levels;
            B(a, c + 0.04f, depth, width - 0.08f, 0.03f, darkWood, sy);
            if (i == levels) continue;
            for (float p = c + 0.06f; p < c + width - 0.12f; )
            {
                float bw = R(0.03f, 0.07f), bh = R(0.2f, 0.28f);
                B(a + 0.03f, p, depth - 0.06f, bw, bh, books[rng.Next(books.Length)], sy + 0.03f);
                p += bw + 0.005f;
                if (rng.NextDouble() < 0.06) p += R(0.1f, 0.3f);
            }
        }
        Solid(a, c, depth, width, h, y);
    }

    /// <summary>Framed picture on an end wall (a = <paramref name="wall"/>), centred-ish at c, <paramref name="size"/> wide.</summary>
    static void Picture(float wall, float c, float y, float size, bool farEnd)
    {
        float hh = size * 0.75f;
        B(farEnd ? wall - 0.03f : wall, c, 0.03f, size, hh, darkWood, y);
        B(farEnd ? wall - 0.04f : wall + 0.03f, c + 0.05f, 0.01f, size - 0.1f, hh - 0.1f,
          pictures[rng.Next(pictures.Length)], y + 0.05f);
    }

    /// <summary>Ground floor: a corner shop/bar. Counter (built by the shell), back bar, stools, café tables, fridge.</summary>
    static void Shop(float len, float dep, float y, int pick)
    {
        float ca = CounterAt, cl = Counter(len), front = dep - T;
        // Counter top + front panel over the shell's counter block
        B(ca - 0.05f, front - 1.65f, cl + 0.1f, 0.9f, 0.05f, darkWood, y + 1.1f);
        B(ca, front - 1.62f, cl, 0.02f, 1.1f, wood, y);
        // Back bar: shelves of bottles across the shop window
        for (int i = 0; i < 3; i++)
        {
            float sy = y + 1.1f + i * 0.45f;
            B(ca, front - 0.3f, cl, 0.28f, 0.03f, darkWood, sy);
            for (float p = ca + 0.1f; p < ca + cl - 0.1f; p += R(0.12f, 0.2f))
                Cyl(p, front - 0.15f, 0.07f, R(0.22f, 0.32f), bottles[rng.Next(bottles.Length)], sy + 0.03f);
        }
        if (ShopModels(len, dep, y, pick)) return;
        // Stools along the counter
        for (float a = ca + 0.4f; a < ca + cl - 0.2f; a += 0.75f)
        {
            Cyl(a, front - 2.15f, 0.06f, 0.7f, metal, y);
            Cyl(a, front - 2.15f, 0.38f, 0.06f, darkWood, y + 0.7f);
        }
        // Café tables with chairs, clear of the door and the room's centre
        foreach (var (ta, tc) in new[] { (len * 0.85f, dep * 0.8f), (len * 0.88f, dep * 0.45f) })
        {
            Cyl(ta, tc, 0.08f, 0.72f, metal, y);
            Cyl(ta, tc, 0.8f, 0.04f, wood, y + 0.72f);
            Chair(ta, tc - 0.65f, y, 1, wood);
            Chair(ta, tc + 0.65f, y, -1, wood);
        }
        // Fridge by the left end wall
        B(T + 0.05f, front - 1.5f, 0.7f, 0.7f, 1.9f, fridge, y, true);
        B(T + 0.75f, front - 1.4f, 0.02f, 0.04f, 0.6f, metal, y + 1f);
        Picture(len - T, dep * 0.4f, y + 1.5f, 0.8f, true);
        Picture(T, dep * 0.45f, y + 1.4f, 1.0f, false);
    }

    /// <summary>A flat: sofa, TV and rug by the front wall, dining chairs round the shell's table, bed and wardrobe at the far end.</summary>
    static void Flat(float len, float dep, float y)
    {
        float front = dep - T;
        // Living area
        B(1f, front - 3.8f, 3.2f, 3.7f, 0.008f, rug, y + 0.006f);
        B(1.4f, front - 0.95f, 2.4f, 0.85f, 0.45f, fabric, y);                     // seat
        B(1.4f, front - 0.3f, 2.4f, 0.25f, 0.95f, fabric, y);                      // back
        B(1.2f, front - 0.95f, 0.22f, 0.9f, 0.65f, fabric, y);                     // arms
        B(3.8f, front - 0.95f, 0.22f, 0.9f, 0.65f, fabric, y);
        Solid(1.2f, front - 0.95f, 2.8f, 0.9f, 0.65f, y);
        B(1.9f, front - 2.2f, 1.4f, 0.6f, 0.4f, wood, y, true);                    // coffee table
        B(1.7f, front - 3.7f, 1.8f, 0.45f, 0.5f, darkWood, y, true);               // TV stand
        B(1.95f, front - 3.55f, 1.3f, 0.06f, 0.75f, black, y + 0.5f);              // TV
        B(2f, front - 3.49f, 1.2f, 0.01f, 0.65f, screen, y + 0.55f);
        // Dining chairs round the shell's table (at 0.3 len, 0.55 dep, 2.5 × 1.2)
        float ta = len * 0.3f, tc = dep * 0.55f;
        Chair(ta + 0.7f, tc - 0.45f, y, 1, wood);
        Chair(ta + 1.8f, tc - 0.45f, y, 1, wood);
        Chair(ta + 0.7f, tc + 1.65f, y, -1, wood);
        Chair(ta + 1.8f, tc + 1.65f, y, -1, wood);
        // Bedroom corner: bed against the far end wall, nightstand, wardrobe
        float fe = len - T;
        B(fe - 2.1f, Clear, 2.05f, 1.6f, 0.4f, darkWood, y);                       // frame
        B(fe - 2.0f, Clear + 0.05f, 1.9f, 1.5f, 0.18f, sheet, y + 0.4f);           // mattress
        B(fe - 1.6f, Clear + 0.06f, 1.2f, 1.48f, 0.06f, blanket, y + 0.58f);       // blanket
        B(fe - 0.55f, Clear + 0.15f, 0.45f, 1.2f, 0.12f, sheet, y + 0.58f);        // pillows
        B(fe - 0.08f, Clear, 0.06f, 1.6f, 1.1f, darkWood, y);                      // headboard
        Solid(fe - 2.1f, Clear, 2.1f, 1.6f, 0.6f, y);
        B(fe - 0.5f, Clear + 1.7f, 0.45f, 0.45f, 0.55f, wood, y, true);            // nightstand
        Cyl(fe - 0.28f, Clear + 1.92f, 0.12f, 0.3f, bulb, y + 0.55f);              // bedside lamp
        B(fe - 0.65f, dep * 0.65f, 0.6f, 1.8f, 2.1f, wood, y, true);               // wardrobe
        B(fe - 0.66f, dep * 0.65f + 0.88f, 0.01f, 0.04f, 1.8f, darkWood, y + 0.1f);
        Bookcase(T + 0.02f, false, Clear, 1.6f, 0.35f, 2f, 5, y);                 // on the left end wall
        Picture(T, dep * 0.6f, y + 1.4f, 0.9f, false);
        Picture(fe, dep * 0.45f, y + 1.3f, 0.7f, true);
    }

    /// <summary>An office: desks with monitors under the windows, filing cabinets, a whiteboard and a water cooler.</summary>
    static void Office(float len, float dep, float y)
    {
        float front = dep - T;
        for (float a = 1.9f; a + 1.6f < len - 1f; a += RE4Buildings.WindowPitch)
        {
            if (shell.Opens(0, a, a + 1.6f, y)) continue;                          // nothing in front of an open window
            B(a, front - 0.85f, 1.6f, 0.8f, 0.04f, wood, y + 0.72f);               // desk top
            B(a, front - 0.85f, 0.04f, 0.8f, 0.72f, metal, y);
            B(a + 1.56f, front - 0.85f, 0.04f, 0.8f, 0.72f, metal, y);
            Solid(a, front - 0.85f, 1.6f, 0.8f, 0.76f, y);
            B(a + 0.55f, front - 0.45f, 0.5f, 0.05f, 0.33f, black, y + 0.85f);    // monitor
            B(a + 0.58f, front - 0.46f, 0.44f, 0.01f, 0.28f, screen, y + 0.88f);
            B(a + 0.76f, front - 0.42f, 0.08f, 0.08f, 0.1f, black, y + 0.76f);
            B(a + 0.5f, front - 0.75f, 0.45f, 0.15f, 0.02f, black, y + 0.76f);    // keyboard
            Chair(a + 0.8f, front - 1.35f, y, 1, black);
        }
        // Filing cabinets along the far end wall
        float fe = len - T;
        for (int i = 0; i < 4; i++)
        {
            float c = Clear + i * 0.55f;
            B(fe - 0.65f, c, 0.62f, 0.5f, 1.3f, metal, y);
            for (int dr = 0; dr < 3; dr++)
                B(fe - 0.67f, c + 0.2f, 0.02f, 0.1f, 0.03f, black, y + 0.3f + dr * 0.42f);
        }
        Solid(fe - 0.65f, Clear, 0.62f, 2.2f, 1.3f, y);
        // Whiteboard on the left end wall, water cooler in the corner
        B(T + 0.01f, dep * 0.45f, 0.03f, 2.4f, 1.2f, metal, y + 1f);
        B(T + 0.03f, dep * 0.45f + 0.05f, 0.01f, 2.3f, 1.1f, whiteboard, y + 1.05f);
        B(T + 0.1f, Clear, 0.35f, 0.35f, 1f, fridge, y, true);
        Cyl(T + 0.275f, Clear + 0.175f, 0.28f, 0.4f, barrel, y + 1f);
        // A potted plant
        Cyl(len * 0.5f, dep * 0.3f, 0.4f, 0.4f, darkWood, y);
        Cyl(len * 0.5f, dep * 0.3f, 0.6f, 0.7f, leaves, y + 0.4f);
    }

    /// <summary>A storeroom: racking along both end walls, a pallet of boxes and some drums.</summary>
    static void Store(float len, float dep, float y)
    {
        foreach (float a in new[] { T + 0.05f, len - T - 1.05f })
            Rack(a, Clear, 1f, dep - T - 1f - Clear, y);
        // Pallet of boxes
        float pa = len * 0.45f, pc = dep - T - 2.4f;
        if (!PalletModels(pa, pc, y))
        {
            B(pa, pc, 1.2f, 1.0f, 0.14f, wood, y, true);
            for (int i = 0; i < 4; i++)
                B(pa + 0.05f + (i % 2) * 0.57f, pc + 0.05f + (i / 2) * 0.47f, 0.53f, 0.43f, 0.45f, cardboard, y + 0.14f);
            B(pa + 0.25f, pc + 0.2f, 0.6f, 0.5f, 0.4f, cardboard, y + 0.59f);
        }
        Solid(pa, pc, 1.2f, 1f, 0.99f, y);
        // Drums
        float da = len * 0.82f;
        while (da > len * 0.4f && shell.Opens(0, da - 1.6f, da + 0.3f, y)) da -= 0.4f;
        for (int i = 0; i < 3; i++) Cyl(da - i * 0.65f, dep - T - 0.6f, 0.58f, 0.9f, barrel, y);
        Solid(da - 1.6f, dep - T - 0.9f, 1.9f, 0.6f, 0.9f, y);
    }

    /// <summary>Steel pallet racking: uprights, three shelves, boxes; one solid block for collision.</summary>
    static void Rack(float a, float c, float la, float lc, float y)
    {
        for (float p = c; p < c + lc; p += Mathf.Max(1.2f, lc / 4f))
        {
            B(a, p, 0.06f, 0.06f, 2.4f, barrel, y);
            B(a + la - 0.06f, p, 0.06f, 0.06f, 2.4f, barrel, y);
        }
        B(a, c + lc - 0.06f, 0.06f, 0.06f, 2.4f, barrel, y);
        B(a + la - 0.06f, c + lc - 0.06f, 0.06f, 0.06f, 2.4f, barrel, y);
        for (int i = 0; i < 3; i++)
        {
            float sy = y + 0.15f + i * 0.8f;
            B(a, c, la, lc, 0.04f, metal, sy);
            for (float p = c + 0.1f; p < c + lc - 0.5f; p += R(0.5f, 0.8f))
            {
                if (rng.NextDouble() < 0.2) continue;
                float bw = R(0.35f, 0.5f), bh = R(0.25f, 0.6f);
                if (!Fit("Carton", a + 0.1f, p, la - 0.2f, bw, bh, sy + 0.04f, PlusA)) B(a + 0.1f, p, la - 0.2f, bw, bh, cardboard, sy + 0.04f);
            }
        }
        Solid(a, c, la, lc, 2.4f, y);
    }

    // ------------------------------------------------------------------ Textures

    const int Size = 256;
    static float Hash(int x, int y, int seed) => RE4Streets.Hash(x, y, seed);
    static float Fbm(float u, float v, int f, int o, int seed) => RE4Streets.Fbm(u, v, f, o, seed);

    /// <summary>Oak floorboards: 12 boards across a 2 m repeat, staggered butt joints, grain.</summary>
    static Texture2D MakeBoards()
    {
        const int rows = 12, bh = Size / rows;
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int row = y / bh;
                int off = (int)(Hash(row, 0, 141) * Size);
                int sx = (x + off) % Size;
                int plank = sx / (Size / 2);
                float u = x / (float)Size, v = y / (float)Size;
                float tone = 0.85f + 0.2f * Hash(row, plank, 142);
                float grain = RE4Streets.Noise(u, v, 4, 143) * 0.5f + Fbm(u * 1f, v, 32, 2, 144) * 0.5f;
                float g = 0.9f + 0.15f * Mathf.Sin((v * 60f + grain * 6f) * 6.283f) * 0.5f;
                Color c = new Color(0.6f, 0.42f, 0.26f) * tone * g;
                if (y % bh == 0 || sx % (Size / 2) == 0) c *= 0.45f;                // gaps
                c *= 0.95f + 0.05f * Hash(x, y, 145);
                c.a = 1f;
                px[y * Size + x] = c;
            }
        return RE4Streets.Finish(px, Size, Size);
    }

    /// <summary>Office lino: 4 × 4 tiles per 1.2 m repeat, two tones with speckle.</summary>
    static Texture2D MakeLino()
    {
        const int tile = Size / 4;
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool alt = ((x / tile) + (y / tile)) % 2 == 0;
                float c = alt ? 0.72f : 0.62f;
                c += 0.05f * (Hash(x, y, 151) - 0.5f);
                if (Hash(x, y, 152) > 0.97f) c -= 0.1f;
                if (x % tile == 0 || y % tile == 0) c *= 0.85f;
                px[y * Size + x] = new Color(c * 0.97f, c, c * 0.96f);
            }
        return RE4Streets.Finish(px, Size, Size);
    }

    /// <summary>Striped wallpaper with a small repeating motif (1 m repeat at the 3 m wall tile → 3 per tile).</summary>
    static Texture2D MakeWallpaper()
    {
        var px = new Color[Size * Size];
        var baseCol = new Color(0.72f, 0.66f, 0.52f);
        var stripe = new Color(0.58f, 0.5f, 0.38f);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int sx = x % 32;
                Color c = sx < 10 ? stripe : baseCol;
                // Diamonds in the wide stripe
                int dx = Mathf.Abs(sx - 21), dy = Mathf.Abs((y % 32) - 16);
                if (sx >= 12 && dx + dy < 5) c = stripe * 0.9f;
                c *= 0.93f + 0.07f * Fbm(x / (float)Size, y / (float)Size, 8, 3, 161);
                c.a = 1f;
                px[y * Size + x] = c;
            }
        return RE4Streets.Finish(px, Size, Size);
    }

    /// <summary>Patterned rug with a border.</summary>
    static Texture2D MakeRug()
    {
        var px = new Color[Size * Size];
        var red = new Color(0.5f, 0.12f, 0.1f);
        var cream = new Color(0.85f, 0.78f, 0.6f);
        var blue = new Color(0.12f, 0.18f, 0.35f);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int e = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y, Size - 1 - y));
                Color c;
                if (e < 6) c = blue;
                else if (e < 10) c = cream;
                else if (e < 26) c = (((x + y) / 8) % 2 == 0) ? blue : red;
                else if (e < 30) c = cream;
                else
                {
                    int cx = Mathf.Abs(x - Size / 2), cy = Mathf.Abs(y - Size / 2);
                    c = (cx + cy) % 40 < 6 ? cream : red;
                }
                c *= 0.88f + 0.12f * Hash(x, y, 171);
                c.a = 1f;
                px[y * Size + x] = c;
            }
        var t = RE4Streets.Finish(px, Size, Size);
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }
}
