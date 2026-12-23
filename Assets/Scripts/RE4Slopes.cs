using UnityEngine;

/// <summary>
/// Everything in <see cref="RE4CityBlock"/> that's made for sliding: sheet-metal chutes from roof to lower roof, plank
/// ramps to fly off, and slate humps to pump over. They line the street edge of the outer ring, so its lower-to-higher
/// links (stairs, bars, scaffolds) lead into a chute down each time, all the way round.
/// <para>
/// Chutes carry <see cref="RE4Slick"/>: you can run up them, but zombies can't. None is steeper than 31°, so the player
/// keeps their footing; every drop off the end of a ramp comes down on another roof's edge, near enough to grab.
/// </para>
/// </summary>
public static partial class RE4CityBlock
{
    static Material sheet, slate;

    static void BuildSlopes()
    {
        sheet = Prims.Lit(new Color(0.60f, 0.62f, 0.63f));
        RE4Streets.SetGloss(sheet, 0.68f);
        slate = Prims.Lit(new Color(0.17f, 0.19f, 0.22f));
        RE4Streets.SetGloss(slate, 0.4f);
        Sfx.SetSurface(Sfx.Surface.Metal, sheet);

        float N = -RingNear, S = Depth + RingNear, W = -RingNear, E = Width + RingNear;     // street face of each row
        const float Lane = 1.35f;                                                           // middle of the clear lane, in from it

        // ---- Around the ring
        // NW (15) – N1 (10); from N1 to N2 it's a flat gap, one slide-jump wide
        Chute(P(-10f, N - Lane, 15.02f), P(-0.8f, N - Lane, 10.02f), 1.8f, (0.72f, 10f), (0.92f, 10f));
        // N3 (7) → N2 (10): a ramp to jump off, and to land on coming the other way
        Ramp(P(56.9f, N - 1.5f, 7.03f), P(53.1f, N - 1.5f, 8.6f), 2.2f, 7f, 0.9f);
        // N4 (18) – N3 (7): the long one
        Chute(P(90f, N - 1.7f, 18.02f), P(70f, N - 1.7f, 7.02f), 1.9f, (0.36f, 7f), (0.55f, 7f), (0.74f, 7f), (0.92f, 7f));
        Hump(98f, N - 1.7f, 18f, 3f, 1.45f, 2.6f, true);
        // E1 (14) – E2 (8), and a ramp up to E3 (12)
        Chute(P(E + 1.15f, 18f, 14.02f), P(E + 1.15f, 29f, 8.02f), 1.5f, (0.66f, 8f), (0.9f, 8f));
        Ramp(P(E + 1.6f, 49.1f, 8.03f), P(E + 1.6f, 52.9f, 9.65f), 2.2f, 8f, 0.9f);
        // E3 (12) – E4 (5)
        Chute(P(E + 7.72f, 76f, 12.02f), P(E + 7.72f, 89f, 5.02f), 1.5f, (0.56f, 5f), (0.74f, 5f), (0.92f, 5f));
        // SE (16) – S5 (12) – S4 (8)
        Chute(P(135f, S + Lane, 16.02f), P(127.4f, S + Lane, 12.02f), 1.8f, (0.9f, 12f));
        Hump(115f, S + 1.55f, 12f, 2.8f, 1.3f, 2.3f, true);
        Chute(P(108f, S + Lane, 12.02f), P(100.4f, S + Lane, 8.02f), 1.8f, (0.9f, 8f));
        // S3 (16) – S2 (11) – S1 (6), and a ramp up to SW (9)
        Chute(P(52f, S + Lane, 16.02f), P(42.8f, S + Lane, 11.02f), 1.8f, (0.72f, 11f), (0.92f, 11f));
        Chute(P(20f, S + Lane, 11.02f), P(10.8f, S + Lane, 6.02f), 1.8f, (0.72f, 6f), (0.92f, 6f));
        Ramp(P(-1.1f, S + 4.2f, 6.03f), P(-4.9f, S + 4.2f, 7.6f), 1.9f, 6f, 0.9f);
        // W4 (16) → W2 (11): the ski jump, over W3 and off its far side
        SkiJump(W - Lane, 78f);
        // W1 (11) → NW (15): a ramp, through the gap in the parapet
        Hump(W - 1.65f, 9f, 11f, 3f, 1.45f, 2.6f, false);
        Ramp(P(W - 2.2f, -0.8f, 11.03f), P(W - 2.2f, -4.9f, 12.8f), 2.2f, 11f, 0.9f);

        // ---- Down through the block
        // Tenement B2 (12) – market hall (8) – shop E4 (6)
        Chute(P(74.4f, 28f, 12.02f), P(74.4f, 39.2f, 8.02f), 1.8f, (0.9f, 8f));
        Chute(P(74.4f, 62.6f, 8.02f), P(74.4f, 69f, 6.02f), 1.8f);
        // Warehouse (10) down into the construction site
        Chute(P(112.4f, 51f, 10.02f), P(112.4f, 69.5f, 0.2f), 1.8f, (0.3f, 0.15f), (0.72f, 0.15f), (0.9f, 0.15f));
        // Canal Road's corner up to shop E1's roof (5): run up, slide down
        Chute(P(9.05f, 72.4f, 5.06f), P(9.05f, 82.3f, 0.18f), 1.6f, (0.12f, 0.15f), (0.4f, 0.15f), (0.7f, 0.15f));

        // ---- In the streets
        // Over the bus: up one end, down the other
        Vector3 bus = P(83.5f, 91.4f, 0.02f), along = Quaternion.Euler(0f, 74f, 0f) * Vector3.forward;
        Chute(bus - along * 5.3f + Vector3.up * 3.02f, bus - along * 11.4f + Vector3.up * 0.02f, 1.6f, (0.35f, 0.02f), (0.7f, 0.02f));
        Chute(bus + along * 5.34f + Vector3.up * 3.02f, bus + along * 11.4f + Vector3.up * 0.02f, 1.6f, (0.35f, 0.02f), (0.7f, 0.02f));
        // Planks up over the roadblocks
        Ramp(P(125f, 14.4f, 0.03f), P(125f, 11.6f, 1.15f), 1.9f, 0.02f);
        Ramp(P(-4.4f, 15.9f, 0.03f), P(-4.4f, 13.1f, 1.15f), 1.9f, 0.02f);
    }

    /// <summary>
    /// Sheet-metal chute from a down to b (its running surface): solid, slick, folded lips along both sides, on trestles
    /// wherever (share of the way down, height of the floor there) says.
    /// </summary>
    static void Chute(Vector3 a, Vector3 b, float width, params (float t, float foot)[] legs)
    {
        Vector3 d = b - a, dir = d.normalized;
        float len = d.magnitude;
        var q = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 side = q * Vector3.right, up = q * Vector3.up;
        const float body = 0.2f;
        var go = RE4Kit.Solid((a + b) * 0.5f - up * (body * 0.5f), new Vector3(width, body, len), q, sheet);
        go.name = "Chute";
        go.AddComponent<RE4Slick>();

        // Sheets overlapping like roof tiles, each lapped over the next one down
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
        for (int i = 0; i < n; i++)
        {
            Vector3 p = a + dir * (len * i / n), e = a + dir * (len * (i + 1) / n);
            RE4Kit.Beam(p - up * 0.012f, e - up * 0.018f, width, 0.02f, sheet, 1.5f);
            if (i > 0) RE4Kit.Box(p + up * 0.001f, new Vector3(width - 0.02f, 0.014f, 0.07f), q, galv, 1f, false);
        }
        foreach (float k in new[] { -1f, 1f })
        {
            Vector3 o = side * (k * width * 0.5f);
            RE4Kit.Beam(a + o + up * 0.03f, b + o + up * 0.03f, 0.035f, 0.14f, galv, 1.5f, false, true, 0.008f);            // folded lip
            RE4Kit.Beam(a + o * 0.86f - up * 0.1f, b + o * 0.86f - up * 0.1f, 0.07f, 0.16f, steel);                        // stringer
        }
        for (int i = 0; i <= n; i++)                                                                                      // cross members
        {
            Vector3 c = a + dir * Mathf.Clamp(len * i / n, 0.1f, len - 0.1f) - up * 0.1f;
            RE4Kit.Beam(c - side * (width * 0.43f), c + side * (width * 0.43f), 0.06f, 0.08f, steel);
        }
        // Where to get on and off
        if (len > 3f) foreach (var end in new[] { a + dir * 0.12f, b - dir * 0.12f })
            RE4Kit.Box(end + up * 0.003f, new Vector3(width - 0.05f, 0.012f, 0.16f), q, yellow, 1f, false);
        if (len > 5.5f && a.y - Origin.y > 4f) WayDown(a, new Vector3(dir.x, 0f, dir.z).normalized, dir, width);
        foreach (var (t, foot) in legs) Trestle(a + d * t - up * 0.18f, side, width, foot + Origin.y);
    }

    /// <summary>
    /// Marks the top of a chute, which you can't see from the roof it leaves: a yellow hoop to either side, like the
    /// handrails over a fire escape, and arrows painted on the roof.
    /// </summary>
    static void WayDown(Vector3 a, Vector3 flat, Vector3 dir, float width)
    {
        Vector3 up = Vector3.up, side = Vector3.Cross(up, flat);
        foreach (float k in new[] { -1f, 1f })
        {
            Vector3 o = a + side * (k * (width * 0.5f + 0.07f));
            RE4Kit.Pipe(0.024f, yellow, 8, true, o - flat * 0.5f - up * 0.02f, o - flat * 0.5f + up * 0.82f, o - flat * 0.38f + up * 0.97f,
                        o - flat * 0.18f + up * 1.02f, o + dir * 0.35f + up * 0.98f, o + dir * 0.6f + up * 0.8f, o + dir * 0.7f - up * 0.02f);
            RE4Kit.Tube(o - flat * 0.5f + up * 0.45f, o + dir * 0.68f + up * 0.42f, 0.018f, yellow, 6, false);
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 tip = a - flat * (0.75f + 0.75f * i) - up * 0.008f;
            foreach (float k in new[] { -1f, 1f })
            {
                Vector3 back = tip - flat * 0.38f + side * (k * 0.42f);
                RE4Kit.Box((tip + back) * 0.5f, new Vector3(0.15f, 0.012f, (tip - back).magnitude + 0.1f), Quaternion.LookRotation(tip - back, up), yellow, 1f, false);
            }
        }
    }

    /// <summary>A pair of splayed legs with a cross-brace, under the middle of something <paramref name="width"/> wide at c.</summary>
    static void Trestle(Vector3 c, Vector3 side, float width, float foot)
    {
        float h = c.y - foot;
        if (h < 0.25f) return;
        Vector3 F(float k) => new Vector3(c.x, foot, c.z) + side * (k * (width * 0.43f + Mathf.Min(0.35f, h * 0.1f)));
        Vector3 T(float k) => c + side * (k * width * 0.43f);
        foreach (float k in new[] { -1f, 1f })
        {
            RE4Kit.Tube(T(k), F(k), 0.045f, steel, 8);
            RE4Kit.Box(F(k) + Vector3.up * 0.015f, new Vector3(0.24f, 0.03f, 0.24f), Quaternion.LookRotation(side, Vector3.up), steel, 1f);
        }
        if (h < 1f) return;
        RE4Kit.Tube(Vector3.Lerp(T(-1f), F(-1f), 0.12f), Vector3.Lerp(T(1f), F(1f), 0.88f), 0.022f, steel, 6);
        RE4Kit.Tube(Vector3.Lerp(T(1f), F(1f), 0.12f), Vector3.Lerp(T(-1f), F(-1f), 0.88f), 0.022f, steel, 6);
    }

    /// <summary>
    /// Plank ramp from its foot at a up to its lip at b, propped on a frame that stands on <paramref name="foot"/>. The last
    /// <paramref name="over"/> metres stick out over the drop.
    /// </summary>
    static void Ramp(Vector3 a, Vector3 b, float width, float foot, float over = 0f)
    {
        Boards(a, b, width, Mathf.RoundToInt(width / 0.24f), 0.05f, false, 0.2f);
        Vector3 d = b - a, dir = d.normalized;
        var q = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 side = q * Vector3.right, up = q * Vector3.up;
        float y = foot + Origin.y, last = 1f - (over + 0.12f) / d.magnitude;
        foreach (float t in new[] { last * 0.5f, last })
            foreach (float k in new[] { -1f, 1f })
            {
                Vector3 top = a + d * t + side * (k * (width * 0.5f - 0.1f)) - up * 0.06f;
                RE4Kit.Beam(new Vector3(top.x, y, top.z), top, 0.09f, 0.09f, frameWood);
            }
        foreach (float k in new[] { -1f, 1f }) RE4Kit.Beam(a + side * (k * (width * 0.5f - 0.1f)) - up * 0.1f, b + side * (k * (width * 0.5f - 0.1f)) - up * 0.1f, 0.05f, 0.1f, frameWood);
        Vector3 f0 = a + d * last - side * (width * 0.5f - 0.1f), f1 = a + d * last + side * (width * 0.5f - 0.1f);
        RE4Kit.Beam(new Vector3(f0.x, y + 0.12f, f0.z), new Vector3(f1.x, f1.y - 0.2f, f1.z), 0.08f, 0.03f, frameWood);
        RE4Kit.Box(b - dir * 0.1f + up * 0.004f, new Vector3(width - 0.04f, 0.012f, 0.14f), q, yellow, 1f, false);
        // Nothing gets in underneath
        Vector3 prop = a + d * last;
        float h = prop.y - y - 0.35f;
        if (h > 0.2f)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized, c = new Vector3(prop.x, y + h * 0.5f, prop.z) - flat * 0.35f;
            RE4Kit.Solid(c, new Vector3(width - 0.1f, h, 0.7f), Quaternion.LookRotation(flat, Vector3.up), frameWood);
        }
    }

    /// <summary>
    /// Pitched slate roof over a stairwell: <paramref name="run"/> metres up to the ridge and as far down again,
    /// <paramref name="across"/> metres wide, its middle at (x, s). Slide up one side and fly down the other.
    /// </summary>
    static void Hump(float x, float s, float y, float run, float rise, float across, bool alongX)
    {
        Vector3 c = P(x, s, y), f = alongX ? Vector3.right : Vector3.forward, side = alongX ? Vector3.forward : Vector3.right, up = Vector3.up;
        Vector3 e = side * (across * 0.5f);
        RE4Kit.Prism(c - e, c + e, f, up, mid2, 1.5f, true, V2(-run + 0.1f, 0f), V2(run - 0.1f, 0f), V2(0f, rise - 0.05f));
        foreach (float k in new[] { -1f, 1f })
        {
            Vector3 foot = c + f * (k * run) + up * 0.02f, ridge = c + up * rise;
            Vector3 d = ridge - foot, dir = d.normalized;
            var q = Quaternion.LookRotation(dir, up);
            Vector3 n = q * up;
            RE4Kit.Solid((foot + ridge) * 0.5f - n * 0.1f, new Vector3(across + 0.1f, 0.2f, d.magnitude), q, slate).name = "Slates";
            // Courses of slates, each over the one below; joints staggered
            int rows = Mathf.RoundToInt(d.magnitude / 0.24f), cols = Mathf.RoundToInt(across / 0.3f);
            float w = (across + 0.1f) / cols, len = d.magnitude / rows;
            var tilt = q * Quaternion.Euler(2.2f, 0f, 0f);
            for (int r = 0; r < rows; r++)
                for (int i = 0; i <= cols; i++)
                {
                    float at = (i - (r % 2 == 0 ? 0f : 0.5f)) * w, x0 = Mathf.Max(0f, at), x1 = Mathf.Min(across + 0.1f, at + w);
                    if (x1 - x0 < 0.03f) continue;
                    RE4Kit.Box(foot + dir * ((r + 0.5f) * len) + side * ((x0 + x1 - across - 0.1f) * 0.5f) - n * 0.008f, new Vector3(x1 - x0 - 0.008f, 0.014f, len + 0.02f), tilt, slate, 0.8f, false);
                }
        }
        RE4Kit.Prism(c - e * 1.04f + up * (rise - 0.05f), c + e * 1.04f + up * (rise - 0.05f), f, up, galv, 1.5f, false,
                     V2(-0.14f, 0.0f), V2(-0.03f, 0.066f), V2(0.03f, 0.066f), V2(0.14f, 0.0f));
        RE4Kit.Solid(c + up * (rise * 0.25f), alongX ? new Vector3(run * 0.9f, rise * 0.5f, across) : new Vector3(across, rise * 0.5f, run * 0.9f), Quaternion.identity, mid2);
    }

    /// <summary>
    /// W4's roof (16) down over W3 (6) and up again off its far edge, fast enough to clear the gap to W2 (11).
    /// The deck is at (metres on from s0, height): it sweeps from a chute into the kick.
    /// </summary>
    static void SkiJump(float x, float s0)
    {
        const float width = 1.8f;
        var deck = new[] { V2(0f, 16.02f), V2(12f, 9.25f), V2(13.4f, 8.72f), V2(14.8f, 8.5f), V2(16.1f, 8.66f), V2(17.3f, 9.1f), V2(18.5f, 9.75f), V2(19.7f, 10.5f) };
        Vector3 D(int i) => P(x, s0 - deck[i].x, deck[i].y);
        for (int i = 0; i + 1 < deck.Length; i++)
        {
            if (i == 0) Chute(D(0), D(1), width, (0.86f, 6f), (0.985f, 6f));
            else Chute(D(i), D(i + 1), width);
        }
        Vector3 lip = D(7) - D(6);
        RE4Kit.Box(D(7) - lip.normalized * 0.12f + Vector3.up * 0.004f, new Vector3(width - 0.05f, 0.012f, 0.16f), Quaternion.LookRotation(lip, Vector3.up), yellow, 1f, false);
        foreach (int i in new[] { 3, 5, 6 }) Trestle(D(i) - Vector3.up * 0.2f, Vector3.right, width, P(0f, 0f, 6f).y);
        Trestle(D(7) + Vector3.back * 0.12f - Vector3.up * 0.25f, Vector3.right, width, P(0f, 0f, 6f).y);
    }
}
