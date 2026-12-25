using UnityEngine;

/// <summary>
/// Street-level detail for the city block: procedural ground textures (asphalt, paving slabs, cobbles,
/// concrete, dirt) with world-space UVs, plus kerbs, gutters, drains, lane markings, crosswalks,
/// manholes, repair patches, street lamps, bollards, hydrants and bins.
/// Everything flat is decor only (no colliders); posts, bollards, hydrants and bins are solid.
/// Coordinates are the city block's plan coordinates (x east, s south of the NW corner).
/// </summary>
public static class RE4Streets
{
    public static Material Asphalt, Paving, Cobbles, Concrete, Dirt;
    internal static Material KerbStone => kerb;
    internal static Material GutterStone => gutter;
    internal static Material PaintWhite => paintWhite;
    internal static Material PaintYellow => paintYellow;
    static Material kerb, gutter, patch, paintWhite, paintYellow, iron, grate, lampPost, lampGlow, hydrant, bin;

    const float Kerb = 0.25f, KerbH = 0.165f, GutterW = 0.4f;
    /// <summary>Flat decals sit this high (road top is at 0.02).</summary>
    const float RoadY = 0.02f, DecalH = 0.008f;
    /// <summary>Paint sits a little higher so it always shows over repair patches.</summary>
    const float PaintY = RoadY + 0.003f;

    // ------------------------------------------------------------------ Materials

    public static void CreateMaterials()
    {
        // (Street textures carry their shine in the alpha: it has been raining.)
        Asphalt = Textured(MakeAsphalt(), Color.white, 0.8f);
        Paving = Textured(MakePaving(), Color.white, 0.8f);
        Cobbles = Textured(MakeCobbles(), Color.white, 0.8f);
        Concrete = Textured(MakeConcrete(), Color.white, 0.15f);
        Dirt = Textured(MakeDirt(), Color.white, 0.8f);
        Sfx.SetSurface(Sfx.Surface.Gravel, Dirt);
        kerb = Textured(Concrete.mainTexture, new Color(0.95f, 0.94f, 0.9f), 0.1f);
        gutter = Textured(Concrete.mainTexture, new Color(0.62f, 0.61f, 0.6f), 0.15f);
        patch = Textured(Asphalt.mainTexture, new Color(0.78f, 0.78f, 0.8f), 0.7f);

        var wear = MakePaintWear();
        paintWhite = Cutout(wear, new Color(0.88f, 0.88f, 0.85f));
        paintYellow = Cutout(wear, new Color(0.9f, 0.7f, 0.15f));

        iron = Prims.Lit(new Color(0.16f, 0.15f, 0.15f));
        SetGloss(iron, 0.35f);
        grate = Textured(MakeGrate(), Color.white, 0.3f);
        lampPost = Prims.Lit(new Color(0.12f, 0.16f, 0.14f));
        lampGlow = Prims.Lit(new Color(1f, 0.93f, 0.78f));
        lampGlow.EnableKeyword("_EMISSION");
        RE4Surfaces.Timed(lampGlow, "_EmissionColor", new Color(1f, 0.8f, 0.52f) * 2.6f, new Color(0.10f, 0.09f, 0.07f));
        hydrant = Prims.Lit(new Color(0.7f, 0.12f, 0.08f));
        bin = Prims.Lit(new Color(0.15f, 0.25f, 0.18f));
        Sfx.SetSurface(Sfx.Surface.Metal, lampPost, iron, grate, hydrant, bin); // lamp caps, manholes, drains, bins
    }

    internal static Material Textured(Texture tex, Color tint, float gloss)
    {
        var m = Prims.Lit(tint);
        m.mainTexture = tex;
        SetGloss(m, gloss);
        RE4Surfaces.Dress(m, tex, gloss);
        return m;
    }

    internal static void SetGloss(Material m, float g)
    {
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", g);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", g);
    }

    /// <summary>Alpha-tested material (Standard shader cutout mode) for worn road paint.</summary>
    internal static Material Cutout(Texture tex, Color c)
    {
        var m = Textured(tex, c, 0.25f);
        m.SetFloat("_Mode", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = 2450;
        return m;
    }

    // ------------------------------------------------------------------ Geometry helpers

    /// <summary>Box with its NW corner at plan (x, s); world-space UVs at <paramref name="tile"/> metres per texture repeat.</summary>
    public static GameObject Box(float x, float s, float w, float d, float h, Material m, float y = 0f,
                                 bool collide = true, float tile = 0f)
    {
        var go = Prims.Make(PrimitiveType.Cube, null, RE4CityBlock.P(x + w * 0.5f, s + d * 0.5f, y + h * 0.5f),
                            new Vector3(w, h, d), m, collide);
        go.name = "Street";
        if (tile > 0f) WorldUV(go, tile);
        if (!collide) RE4Buildings.AddDecor(go);
        return go;
    }

    /// <summary>Flat non-colliding decal lying on a surface at height y.</summary>
    static GameObject Decal(float x, float s, float w, float d, Material m, float y = RoadY, float tile = 0f) =>
        Box(x, s, w, d, DecalH, m, y, false, tile);

    /// <summary>
    /// Replaces the object's cube mesh with a copy whose UVs are projected from world space
    /// (top/bottom from XZ, sides from the horizontal axis and Y), so textures keep their real-world scale
    /// and line up across neighbouring pieces.
    /// </summary>
    public static void WorldUV(GameObject go, float tile)
    {
        var mf = go.GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(mf.sharedMesh);
        var v = mesh.vertices;
        var n = mesh.normals;
        var uv = new Vector2[v.Length];
        var tan = new Vector4[v.Length];   // normal maps need to know which way u and v run
        var t = go.transform;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = t.TransformPoint(v[i]);
            Vector3 nn = t.TransformDirection(n[i]);
            float ax = Mathf.Abs(nn.x), ay = Mathf.Abs(nn.y), az = Mathf.Abs(nn.z);
            Vector2 q = ay >= ax && ay >= az ? new Vector2(p.x, p.z)
                      : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            uv[i] = q / tile;

            Vector3 du = ax >= az && ay < ax ? Vector3.forward : Vector3.right, dv = ay >= ax && ay >= az ? Vector3.forward : Vector3.up;
            Vector3 lt = t.InverseTransformDirection(du);
            tan[i] = new Vector4(lt.x, lt.y, lt.z, Vector3.Dot(Vector3.Cross(nn, du), dv) < 0f ? -1f : 1f);
        }
        mesh.uv = uv;
        mesh.tangents = tan;
        mf.sharedMesh = mesh;
    }

    static Mesh upright;

    /// <summary>
    /// Swap a box's mesh for a unit cube whose four sides all show their texture whole, upright and the right way round
    /// (the built-in cube turns some of them): for windows, doors and signs.
    /// </summary>
    public static GameObject Upright(GameObject go)
    {
        if (!upright)
        {
            var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            var v = new Vector3[24]; var n = new Vector3[24]; var uv = new Vector2[24]; var tan = new Vector4[24]; var tri = new int[36];
            for (int f = 0; f < 6; f++)
            {
                Vector3 d = dirs[f], up = f < 4 ? Vector3.up : Vector3.forward, r = Vector3.Cross(up, -d);
                float w = Vector3.Dot(Vector3.Cross(d, r), up) < 0f ? -1f : 1f;
                for (int k = 0; k < 4; k++)   // bottom left, top left, top right, bottom right as you look at it
                {
                    float a = k >= 2 ? 1f : 0f, b = k == 1 || k == 2 ? 1f : 0f;
                    v[f * 4 + k] = d * 0.5f + r * (a - 0.5f) + up * (b - 0.5f);
                    n[f * 4 + k] = d;
                    uv[f * 4 + k] = new Vector2(a, b);
                    tan[f * 4 + k] = new Vector4(r.x, r.y, r.z, w);
                }
                int q = f * 4, t = f * 6;
                tri[t] = q; tri[t + 1] = q + 1; tri[t + 2] = q + 2; tri[t + 3] = q; tri[t + 4] = q + 2; tri[t + 5] = q + 3;
            }
            upright = new Mesh { name = "UprightCube", vertices = v, normals = n, uv = uv, tangents = tan, triangles = tri };
        }
        go.GetComponent<MeshFilter>().sharedMesh = upright;
        return go;
    }

    // ------------------------------------------------------------------ Sidewalks

    [System.Flags] public enum Edge { None = 0, N = 1, S = 2, W = 4, E = 8, All = 15 }

    /// <summary>
    /// A raised paved sidewalk: solid slab with a kerb round its edges, and a gutter (with drains)
    /// along the given road-facing edges.
    /// </summary>
    public static GameObject Sidewalk(float x, float s, float w, float d, Edge gutters, Material surface = null,
                                      float tile = 2.4f)
    {
        var go = RE4Kit.Solid(x, s, w, d, 0.15f, 0f, surface ?? Paving);
        go.name = "Sidewalk";
        RE4CityBlock.Floor(x, s, w, d, 0.15f, surface ?? Paving, tile);

        // Kerbstones: N/S run the full width, W/E fit between them so the tops never overlap.
        const float o = 0.02f;
        Box(x - o, s - o, w + 2f * o, Kerb + o, KerbH, kerb, 0f, false, 1f);
        Box(x - o, s + d - Kerb, w + 2f * o, Kerb + o, KerbH, kerb, 0f, false, 1f);
        Box(x - o, s + Kerb, Kerb + o, d - 2f * Kerb, KerbH, kerb, 0f, false, 1f);
        Box(x + w - Kerb, s + Kerb, Kerb + o, d - 2f * Kerb, KerbH, kerb, 0f, false, 1f);

        if ((gutters & Edge.N) != 0) Gutter(x, s - o - GutterW, w, true);
        if ((gutters & Edge.S) != 0) Gutter(x, s + d + o, w, true);
        if ((gutters & Edge.W) != 0) Gutter(x - o - GutterW, s, d, false);
        if ((gutters & Edge.E) != 0) Gutter(x + w + o, s, d, false);
        return go;
    }

    /// <summary>Gutter strip on the road along a kerb, with a storm drain every ~18 m.</summary>
    static void Gutter(float x, float s, float len, bool alongX)
    {
        if (alongX) Decal(x, s, len, GutterW, gutter, RoadY, 1f);
        else Decal(x, s, GutterW, len, gutter, RoadY, 1f);
        for (float a = 6f; a < len - 1f; a += 18f)
        {
            if (alongX) Decal(x + a, s + 0.02f, 0.9f, GutterW - 0.04f, grate, RoadY + 0.002f);
            else Decal(x + 0.02f, s + a, GutterW - 0.04f, 0.9f, grate, RoadY + 0.002f);
        }
    }

    // ------------------------------------------------------------------ Streets

    /// <summary>
    /// Markings and street furniture for the four streets ringing the block.
    /// The block's sidewalk spans (in0, in0)–(in1x, in1s); the outer ring's sidewalks stop <paramref name="outer"/> metres out.
    /// </summary>
    public static void BuildStreets(float in0, float in1x, float in1s, float outer)
    {
        float W = RE4CityBlock.Width, D = RE4CityBlock.Depth;
        float n0 = -outer, n1 = in0;           // north street (s range)
        float s0 = in1s, s1 = D + outer;       // south street (s range)
        float w0 = -outer, w1 = in0;           // west street (x range)
        float e0 = in1x, e1 = W + outer;       // east street (x range)

        // Centre lines along the straight runs between the intersections
        CentreLine(in0, (n0 + n1) * 0.5f, in1x - in0, true, dashed: false);
        CentreLine(in0, (s0 + s1) * 0.5f, in1x - in0, true, dashed: true);
        CentreLine((w0 + w1) * 0.5f, in0, in1s - in0, false, dashed: true);
        CentreLine((e0 + e1) * 0.5f, in0, in1s - in0, false, dashed: false);

        // Zebra crossings at both ends of every street, with stop lines
        Crossing(in0 + 0.8f, n0, n1, true, stopAfter: true);
        Crossing(in1x - 3.8f, n0, n1, true, stopAfter: false);
        Crossing(in0 + 0.8f, s0, s1, true, stopAfter: true);
        Crossing(in1x - 3.8f, s0, s1, true, stopAfter: false);
        Crossing(in0 + 0.8f, w0, w1, false, stopAfter: true);
        Crossing(in1s - 3.8f, w0, w1, false, stopAfter: false);
        Crossing(in0 + 0.8f, e0, e1, false, stopAfter: true);
        Crossing(in1s - 3.8f, e0, e1, false, stopAfter: false);

        // Manholes down the middle of each street, a little off the centre line
        for (float a = in0 + 14f; a < in1x - 8f; a += 27f)
        {
            Manhole(a, (n0 + n1) * 0.5f + 1.8f);
            Manhole(a + 9f, (s0 + s1) * 0.5f - 1.8f);
        }
        for (float a = in0 + 12f; a < in1s - 8f; a += 25f)
        {
            Manhole((w0 + w1) * 0.5f - 1.8f, a + 6f);
            Manhole((e0 + e1) * 0.5f + 1.8f, a);
        }

        // Asphalt repair patches and the odd pothole fill
        var rng = new System.Random(7);
        System.Func<float, float, float> R = (lo, hi) => lo + (float)rng.NextDouble() * (hi - lo);
        // Each patch sits at a slightly different height (all below the paint) so overlaps never flicker.
        float py = RoadY - 0.004f;
        for (int i = 0; i < 6; i++)
        {
            Decal(R(in0 + 6f, in1x - 10f), R(n0 + 1f, n1 - 4f), R(1.5f, 4f), R(1f, 2.5f), patch, py += 0.0003f, 6f);
            Decal(R(in0 + 6f, in1x - 10f), R(s0 + 1f, s1 - 4f), R(1.5f, 4f), R(1f, 2.5f), patch, py += 0.0003f, 6f);
        }
        for (int i = 0; i < 4; i++)
        {
            Decal(R(w0 + 1f, w1 - 4f), R(in0 + 6f, in1s - 10f), R(1f, 2.5f), R(1.5f, 4f), patch, py += 0.0003f, 6f);
            Decal(R(e0 + 1f, e1 - 4f), R(in0 + 6f, in1s - 10f), R(1f, 2.5f), R(1.5f, 4f), patch, py += 0.0003f, 6f);
        }
    }

    static void CentreLine(float x, float s, float len, bool alongX, bool dashed)
    {
        const float lw = 0.15f;
        if (!dashed)
        {
            // Double solid yellow
            foreach (float off in new[] { -0.2f, 0.2f })
            {
                if (alongX) Decal(x + 6f, s + off - lw * 0.5f, len - 12f, lw, paintYellow, PaintY, 3f);
                else Decal(x + off - lw * 0.5f, s + 6f, lw, len - 12f, paintYellow, PaintY, 3f);
            }
            return;
        }
        for (float a = 6f; a + 3f <= len - 6f; a += 7f)
        {
            if (alongX) Decal(x + a, s - lw * 0.5f, 3f, lw, paintWhite, PaintY, 3f);
            else Decal(x - lw * 0.5f, s + a, lw, 3f, paintWhite, PaintY, 3f);
        }
    }

    /// <summary>
    /// Zebra crossing 3 m wide starting at <paramref name="a"/> along the street, spanning the road from c0 to c1.
    /// A stop line sits 1.2 m past it on the half of the road traffic approaches from.
    /// </summary>
    static void Crossing(float a, float c0, float c1, bool alongX, bool stopAfter)
    {
        const float len = 3f, stripe = 0.5f, gap = 0.6f;
        for (float c = c0 + 0.8f; c + stripe <= c1 - 0.8f; c += stripe + gap)
        {
            if (alongX) Decal(a, c, len, stripe, paintWhite, PaintY, 3f);
            else Decal(c, a, stripe, len, paintWhite, PaintY, 3f);
        }
        float sa = stopAfter ? a + len + 1.2f : a - 1.2f - 0.35f;
        float mid = (c0 + c1) * 0.5f;
        // Traffic keeps right: stop line on one half for each end.
        float h0 = stopAfter ? mid + 0.3f : c0 + 0.5f, h1 = stopAfter ? c1 - 0.5f : mid - 0.3f;
        if (alongX) Decal(sa, h0, 0.35f, h1 - h0, paintWhite, PaintY, 3f);
        else Decal(h0, sa, h1 - h0, 0.35f, paintWhite, PaintY, 3f);
    }

    static void Manhole(float x, float s)
    {
        var lid = Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, RoadY + 0.006f),
                             new Vector3(0.8f, 0.006f, 0.8f), iron, false);
        lid.name = "Manhole";
        var rim = Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, RoadY + 0.004f),
                             new Vector3(0.95f, 0.004f, 0.95f), gutter, false);
        rim.name = "Manhole";
        // Cast-iron ribs across the lid
        for (int i = -1; i <= 1; i++)
            Box(x - 0.3f, s + i * 0.18f - 0.02f, 0.6f, 0.04f, 0.006f, gutter, RoadY + 0.008f, false);
    }

    // ------------------------------------------------------------------ Street furniture

    /// <summary>Lamp post on a sidewalk at plan (x, s), its arm reaching out over the road in direction (dx, ds).</summary>
    public static void Lamp(float x, float s, float dx, float ds)
    {
        const float h = 6f, y0 = 0.15f;
        var post = Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, y0 + h * 0.5f),
                              new Vector3(0.14f, h * 0.5f, 0.14f), lampPost, true);
        post.name = "LampPost";
        // Flat cap on top: grapple the pole to zip up and stand on it.
        var cap = Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, y0 + h + 0.03f),
                             new Vector3(0.6f, 0.04f, 0.6f), lampPost, false);
        cap.name = "LampPost";
        var capCol = cap.AddComponent<BoxCollider>();
        capCol.size = new Vector3(1f, 2f, 1f);   // cylinder mesh bounds (a capsule collider would round it into a ball)
        Vector3 perchTop = RE4CityBlock.P(x, s, y0 + h + 0.07f);
        post.AddComponent<RE4Perch>().Top = perchTop;
        cap.AddComponent<RE4Perch>().Top = perchTop;
        RE4Pipe.Add(RE4CityBlock.P(x, s, y0), RE4CityBlock.P(x, s, y0 + h), 0.07f).Cap = perchTop;
        Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, y0 + 0.4f),
                   new Vector3(0.26f, 0.4f, 0.26f), lampPost, false).name = "LampPost";   // base
        // Arm + head
        Vector3 top = RE4CityBlock.P(x, s, y0 + h - 0.1f);
        Vector3 dir = new Vector3(dx, 0f, -ds).normalized;
        // Arm + head are solid swing points: hold E on them to swing out over the road.
        var arm = Prims.Make(PrimitiveType.Cube, null, top + dir * 0.7f, new Vector3(0.08f, 0.08f, 1.4f), lampPost, true,
                             Quaternion.LookRotation(dir));
        arm.name = "LampPost";
        arm.AddComponent<RE4SwingBar>();
        var head = Prims.Make(PrimitiveType.Cube, null, top + dir * 1.45f - Vector3.up * 0.1f,
                              new Vector3(0.35f, 0.15f, 0.6f), lampPost, true, Quaternion.LookRotation(dir));
        head.name = "LampPost";
        head.AddComponent<RE4SwingBar>();
        Prims.Make(PrimitiveType.Cube, null, top + dir * 1.45f - Vector3.up * 0.19f, new Vector3(0.28f, 0.03f, 0.5f),
                   lampGlow, false, Quaternion.LookRotation(dir)).name = "LampPost";

        // A small pool of light under the head: enough to see by, not enough to light the street
        var light = new GameObject("StreetLamp").AddComponent<Light>();
        light.type = LightType.Spot;
        light.transform.SetPositionAndRotation(top + dir * 1.45f - Vector3.up * 0.25f, Quaternion.Euler(90f, 0f, 0f));
        light.color = new Color(1f, 0.74f, 0.43f);
        light.spotAngle = 96f;
        light.range = 12f;
        light.intensity = RE4Surfaces.Lamp(2.6f);
        light.shadows = LightShadows.None;

        // The haze it lights up, and a halo round the head. A few lamps have a dying tube.
        if (!coneMat)
        {
            coneMat = RE4Surfaces.Glow(RE4Surfaces.Shaft(), Color.white);
            RE4Surfaces.Timed(coneMat, "_Color", new Color(1f, 0.72f, 0.4f, 0.06f), Color.clear);
            haloMat = RE4Surfaces.Glow(RE4Surfaces.Halo(), Color.white);
            RE4Surfaces.Timed(haloMat, "_Color", new Color(1f, 0.72f, 0.4f, 0.55f), Color.clear);
        }
        var cone = RE4Surfaces.LightCone(null, light.transform.position, Vector3.down, 5.6f, 0.16f, 3.2f, coneMat).GetComponent<Renderer>();
        var glowDot = Prims.Make(PrimitiveType.Quad, null, light.transform.position, Vector3.one * 1.5f, haloMat, false);
        glowDot.name = "LampHalo";
        RE4Surfaces.NoShadows(glowDot.GetComponent<Renderer>());
        var life = light.gameObject.AddComponent<RE4LampLife>();
        life.cone = cone;
        life.halo = glowDot.GetComponent<Renderer>();
        life.dying = Hash(Mathf.RoundToInt(x * 10f), Mathf.RoundToInt(s * 10f), 77) > 0.82f;

        // The lamp buzzes: heard walking under it, and plainly when you're stood on top of the post.
        if (!lampHum) lampHum = Sfx.LampHum();
        var hum = light.gameObject.AddComponent<AudioSource>();
        hum.clip = lampHum;
        hum.loop = true;
        hum.spatialBlend = 1f;
        hum.rolloffMode = AudioRolloffMode.Logarithmic;
        hum.minDistance = 0.8f;
        hum.maxDistance = 7f;
        hum.dopplerLevel = 0f;
        hum.priority = 230;
        hum.time = Random.Range(0f, lampHum.length * 0.9f);
        hum.pitch = Random.Range(0.98f, 1.02f); // ballasts never quite agree
        hum.Play();
    }

    static AudioClip lampHum;
    static Material coneMat, haloMat;

    public static void Bollard(float x, float s)
    {
        Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, 0.15f + 0.45f), new Vector3(0.2f, 0.45f, 0.2f),
                   lampPost, true).name = "Bollard";
        Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, 0.15f + 0.82f), new Vector3(0.22f, 0.03f, 0.22f),
                   kerb, false).name = "Bollard";
    }

    public static void Hydrant(float x, float s)
    {
        var body = Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, 0.15f + 0.35f), new Vector3(0.24f, 0.35f, 0.24f),
                              hydrant, true);
        body.name = "Hydrant";
        if (RE4CityModels.Place("Hydrant", x, s, 0.15f, x * 40f, 1.1f)) { body.GetComponent<Renderer>().enabled = false; return; }
        Prims.Make(PrimitiveType.Sphere, null, RE4CityBlock.P(x, s, 0.15f + 0.7f), new Vector3(0.26f, 0.18f, 0.26f),
                   hydrant, false).name = "Hydrant";
        Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, 0.15f + 0.45f), new Vector3(0.12f, 0.2f, 0.12f),
                   hydrant, false, Quaternion.Euler(0f, 0f, 90f)).name = "Hydrant";
    }

    public static void Bin(float x, float s)
    {
        var body = Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, 0.15f + 0.45f), new Vector3(0.5f, 0.45f, 0.5f),
                              bin, true);
        body.name = "Bin";
        if (RE4CityModels.Place("Trash Can", RE4CityBlock.P(x, s, 0.15f), Quaternion.Euler(0f, x * 40f, 0f), new Vector3(0.95f, 1.18f, 0.95f)))
        {
            body.GetComponent<Renderer>().enabled = false;
            RE4CityModels.Place("Bag B", x + 0.03f, s, 0.62f, s * 30f, 0.95f);          // full
            return;
        }
        Prims.Make(PrimitiveType.Cylinder, null, RE4CityBlock.P(x, s, 0.15f + 0.92f), new Vector3(0.54f, 0.03f, 0.54f),
                   iron, false).name = "Bin";
    }

    // ------------------------------------------------------------------ Procedural textures

    const int Size = 512;

    internal static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    /// <summary>Tileable value noise: u, v in [0, 1) with <paramref name="freq"/> cells per repeat.</summary>
    internal static float Noise(float u, float v, int freq, int seed)
    {
        float x = u * freq, y = v * freq;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int xa = Wrap(x0, freq), xb = Wrap(x0 + 1, freq), ya = Wrap(y0, freq), yb = Wrap(y0 + 1, freq);
        float a = Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx);
        float b = Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx);
        return Mathf.Lerp(a, b, fy);
    }

    static int Wrap(int i, int n) => ((i % n) + n) % n;

    /// <summary>Tileable fractal noise in roughly [0, 1].</summary>
    internal static float Fbm(float u, float v, int freq, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += Noise(u, v, freq << o, seed + o * 31) * amp;
            norm += amp;
            amp *= 0.5f;
        }
        return sum / norm;
    }

    internal static Texture2D Finish(Color[] px, int w, int h, bool alpha = false)
    {
        var t = new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 8,
        };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>A street texture with its relief, and its shine in the alpha.</summary>
    static Texture2D Finish(Color[] px, float[] height, float depth)
    {
        var t = Finish(px, Size, Size, true);
        RE4Surfaces.AddRelief(t, height, Size, Size, depth);
        RE4Surfaces.GlossFromAlpha(t);
        return t;
    }

    static int Idx(int x, int y) => ((y % Size + Size) % Size) * Size + ((x % Size + Size) % Size);

    static Texture2D MakeAsphalt()
    {
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float rough = Fbm(u, v, 8, 5, 11);
                float c = 0.22f + 0.07f * (rough - 0.5f) + 0.05f * (Noise(u, v, 2, 12) - 0.5f);
                float r = Hash(x, y, 13);
                if (r > 0.92f) c += 0.13f * Hash(x, y, 14);      // light aggregate
                else if (r < 0.06f) c -= 0.05f;                  // pits
                c += 0.025f * (Hash(x, y, 15) - 0.5f);
                float damp = Mathf.Clamp01((0.62f - rough) * 3f);                          // hollows hold water
                hgt[y * Size + x] = 0.5f * rough + 0.5f * Hash(x, y, 13) * (1f - 0.6f * damp);
                px[y * Size + x] = new Color(c, c, c * 1.03f, 0.42f + 0.42f * damp);
            }

        var rng = new System.Random(3);
        // Oil stains
        for (int i = 0; i < 3; i++)
        {
            int cx = rng.Next(Size), cy = rng.Next(Size), rad = 18 + rng.Next(30);
            for (int y = -rad; y <= rad; y++)
                for (int x = -rad; x <= rad; x++)
                {
                    float d = Mathf.Sqrt(x * x + y * y) / rad;
                    if (d >= 1f) continue;
                    float k = (1f - d) * (1f - d) * 0.35f * (0.6f + 0.4f * Hash(x, y, 16));
                    int id = Idx(cx + x, cy + y);
                    float shine = px[id].a;
                    px[id] *= 1f - k;
                    px[id].a = shine;
                }
        }
        // Cracks: wandering dark lines
        for (int i = 0; i < 7; i++)
        {
            float x = rng.Next(Size), y = rng.Next(Size), ang = (float)rng.NextDouble() * 6.283f;
            int steps = 60 + rng.Next(140);
            for (int k = 0; k < steps; k++)
            {
                ang += ((float)rng.NextDouble() - 0.5f) * 0.6f;
                x += Mathf.Cos(ang);
                y += Mathf.Sin(ang);
                Darken(px, (int)x, (int)y, 0.55f);
                hgt[Idx((int)x, (int)y)] = -0.6f;
                hgt[Idx((int)x + 1, (int)y)] = -0.3f;
                Darken(px, (int)x + 1, (int)y, 0.85f);
                Darken(px, (int)x, (int)y + 1, 0.85f);
            }
        }
        return Finish(px, hgt, 1.6f);
    }

    static void Darken(Color[] px, int x, int y, float k)
    {
        int id = Idx(x, y);
        px[id] = new Color(px[id].r * k, px[id].g * k, px[id].b * k, px[id].a);
    }

    /// <summary>Square slabs (4 × 4 per repeat, 0.6 m at the default 2.4 m tile) in a half-offset bond.</summary>
    static Texture2D MakePaving()
    {
        const int slab = Size / 4;
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int row = y / slab;
                int sx = x + (row % 2) * slab / 2;
                int col = (sx / slab) % 4;
                int lx = sx % slab, ly = y % slab;
                int e = Mathf.Min(Mathf.Min(lx, slab - 1 - lx), Mathf.Min(ly, slab - 1 - ly));
                float u = x / (float)Size, v = y / (float)Size;
                float c;
                // Slabs sit a little proud, each tipped its own way, with rounded edges
                float tipX = Hash(col, row, 27) - 0.5f, tipY = Hash(col, row, 28) - 0.5f;
                float grit = Fbm(u, v, 32, 3, 29);
                hgt[y * Size + x] = Mathf.Clamp01((e - 1) / 5f) * 0.75f + (tipX * lx + tipY * ly) / slab * 0.6f + 0.18f * grit + 0.06f * Hash(x, y, 24);
                float damp = Mathf.Clamp01((Fbm(u, v, 5, 3, 30) - 0.42f) * 4f);
                if (e < 3) c = 0.30f + 0.06f * Hash(x, y, 21);                       // grout
                else
                {
                    c = 0.60f + 0.11f * (Hash(col, row, 22) - 0.5f);                   // per-slab tone
                    c += 0.06f * (Fbm(u, v, 16, 4, 23) - 0.5f);
                    c += 0.03f * (Hash(x, y, 24) - 0.5f);
                    if (e < 8) c -= (8 - e) * 0.007f;                                   // worn edges
                    if (Hash(col, row, 25) > 0.85f)                                     // the odd stained slab
                        c -= 0.08f * Fbm(u, v, 8, 3, 26);
                }
                c *= 1f - 0.2f * damp;
                px[y * Size + x] = new Color(c, c * 0.98f, c * 0.94f, (e < 3 ? 0.35f : 0.45f) + 0.4f * damp);
            }
        return Finish(px, hgt, 5f);
    }

    /// <summary>Granite setts in running bond (16 rows × 8 per repeat; 2 m tile → 25 × 12.5 cm).</summary>
    static Texture2D MakeCobbles()
    {
        const int rows = 16, cols = 8, rh = Size / rows, cw = Size / cols;
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int row = y / rh;
                int sx = x + (row % 2) * cw / 2;
                int col = (sx / cw) % cols;
                float lx = (sx % cw) / (float)cw, ly = (y % rh) / (float)rh;
                // Rounded stone: distance from the stone's centre in a squircle metric
                float dx = Mathf.Abs(lx - 0.5f) * 2f, dy = Mathf.Abs(ly - 0.5f) * 2f;
                float d = Mathf.Pow(Mathf.Pow(dx, 6f) + Mathf.Pow(dy, 4f), 1f / 6f);
                float u = x / (float)Size, v = y / (float)Size;
                float tone = Hash(col, row, 31);
                hgt[y * Size + x] = Mathf.Max(0f, 1f - Mathf.Pow(d, 5f)) * (0.8f + 0.3f * Hash(col, row, 36))
                                    + (Hash(col, row, 37) - 0.5f) * 0.5f * lx + 0.12f * Fbm(u, v, 32, 3, 33);
                Color c;
                if (d > 0.93f)
                {
                    float j = 0.22f + 0.05f * Hash(x, y, 32);                            // joint
                    c = new Color(j, j * 0.97f, j * 0.9f);
                }
                else
                {
                    float g = 0.42f + 0.16f * (tone - 0.5f) + 0.06f * (Fbm(u, v, 32, 3, 33) - 0.5f);
                    g += 0.05f * (Hash(x, y, 34) - 0.5f);
                    g *= 1f - 0.35f * Mathf.Pow(d, 4f);                                  // domed shading
                    float warm = Hash(col, row, 35) * 0.06f;
                    c = new Color(g + warm, g + warm * 0.4f, g - warm * 0.3f);
                }
                c.a = d > 0.93f ? 0.7f : 0.52f + 0.25f * tone;                           // worn smooth; water in the joints
                px[y * Size + x] = c;
            }
        return Finish(px, hgt, 7f);
    }

    /// <summary>Concrete with a control joint along the tile edges (kerbstones at 1 m, yard slabs at 4 m).</summary>
    static Texture2D MakeConcrete()
    {
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float cloud = Fbm(u, v, 4, 6, 41);
                float c = 0.6f + 0.13f * (cloud - 0.5f) + 0.04f * (Hash(x, y, 42) - 0.5f);
                bool pit = Hash(x, y, 43) > 0.97f;
                hgt[y * Size + x] = cloud + 0.12f * Hash(x, y, 42) - (pit ? 0.35f : 0f);
                if (pit) c -= 0.08f;                                                     // air pockets
                int e = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y, Size - 1 - y));
                if (e < 2) c *= 0.6f;
                else if (e < 5) c *= 0.9f;
                if (e < 3) hgt[y * Size + x] -= 0.8f;
                px[y * Size + x] = new Color(c, c * 0.99f, c * 0.96f);
            }
        var t = Finish(px, Size, Size);
        RE4Surfaces.AddRelief(t, hgt, Size, Size, 2.2f);
        return t;
    }

    static Texture2D MakeDirt()
    {
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float n = Fbm(u, v, 6, 6, 51);
                hgt[y * Size + x] = n + 0.16f * Hash(x / 3, y / 3, 55);
                var c = Color.Lerp(new Color(0.33f, 0.27f, 0.2f), new Color(0.5f, 0.44f, 0.34f), n);
                float r = Hash(x, y, 52);
                if (r > 0.9f) c = Color.Lerp(c, new Color(0.58f, 0.57f, 0.55f), 0.7f * Hash(x, y, 53)); // gravel
                else if (r < 0.05f) c *= 0.75f;
                float damp = Mathf.Clamp01((0.42f - Fbm(u, v, 4, 3, 54)) * 8f);              // damp patches
                c *= 1f - 0.35f * damp;
                c.a = 0.12f + 0.6f * damp;
                px[y * Size + x] = c;
            }
        return Finish(px, hgt, 7f);
    }

    /// <summary>White with a noisy alpha: worn, chipped paint for the cutout shader.</summary>
    static Texture2D MakePaintWear()
    {
        const int s = 256;
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (float)s, v = y / (float)s;
                float a = 0.5f + (Fbm(u, v, 8, 5, 61) - 0.38f) * 4f + 0.2f * (Hash(x, y, 62) - 0.5f);
                float b = 0.9f + 0.1f * Hash(x, y, 63);
                px[y * s + x] = new Color(b, b, b, Mathf.Clamp01(a));
            }
        var t = new Texture2D(s, s, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8,
        };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>Storm-drain grate: dark slots between iron bars.</summary>
    static Texture2D MakeGrate()
    {
        const int w = 64, h = 32;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool frame = x < 3 || x >= w - 3 || y < 3 || y >= h - 3;
                bool bar = (x % 6) < 2;
                float c = frame ? 0.2f : bar ? 0.17f : 0.03f;
                c += 0.03f * Hash(x, y, 71);
                px[y * w + x] = new Color(c, c * 0.95f, c * 0.9f);
            }
        var t = new Texture2D(w, h, TextureFormat.RGB24, true) { filterMode = FilterMode.Bilinear, anisoLevel = 4 };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }
}
