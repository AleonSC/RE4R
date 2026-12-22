using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared surface looks: normal maps made from the procedural textures' height, wood / grime / clock-face textures,
/// soft additive glows (lamp cones, halos), standing puddles, and materials that change between night and day.
/// </summary>
public static class RE4Surfaces
{
    // ------------------------------------------------------------------ Relief

    static readonly Dictionary<Texture, Texture2D> bumps = new Dictionary<Texture, Texture2D>();
    static readonly HashSet<Texture> glossInAlpha = new HashSet<Texture>();

    /// <summary>
    /// Give an albedo texture relief: <paramref name="height"/> holds one value per texel (0–1),
    /// <paramref name="depth"/> how many texels tall that range is. Materials made with
    /// <see cref="RE4Streets.Textured"/> pick the normal map up by themselves.
    /// </summary>
    public static void AddRelief(Texture albedo, float[] height, int w, int h, float depth)
    {
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            int up = ((y + 1) % h) * w, down = ((y + h - 1) % h) * w, row = y * w;
            for (int x = 0; x < w; x++)
            {
                int l = (x + w - 1) % w, r = (x + 1) % w;
                float dx = (height[row + l] - height[row + r]) * 0.5f * depth;
                float dy = (height[down + x] - height[up + x]) * 0.5f * depth;
                float k = 1f / Mathf.Sqrt(dx * dx + dy * dy + 1f);
                px[row + x] = new Color32((byte)((dx * k * 0.5f + 0.5f) * 255f + 0.5f), (byte)((dy * k * 0.5f + 0.5f) * 255f + 0.5f),
                                          (byte)((k * 0.5f + 0.5f) * 255f + 0.5f), 255);
            }
        }
        // Linear data: a normal map must not go through sRGB
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true)
        {
            wrapMode = albedo.wrapMode, filterMode = FilterMode.Trilinear, anisoLevel = 8,
        };
        t.SetPixels32(px);
        t.Apply(true, true);
        bumps[albedo] = t;
    }

    /// <summary>This texture's alpha is its shine (scaled by the material's gloss) rather than opacity.</summary>
    public static void GlossFromAlpha(Texture albedo) => glossInAlpha.Add(albedo);

    /// <summary>Hook a texture's normal and gloss maps up to a material that shows it.</summary>
    public static void Dress(Material m, Texture tex, float gloss)
    {
        if (!tex) return;
        if (bumps.TryGetValue(tex, out var b) && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", b);
            m.EnableKeyword("_NORMALMAP");
        }
        if (glossInAlpha.Contains(tex) && m.HasProperty("_GlossMapScale"))
        {
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.SetFloat("_GlossMapScale", gloss);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
    }

    // ------------------------------------------------------------------ Night and day

    static readonly List<(Material m, string prop, Color night, Color day)> timed = new List<(Material, string, Color, Color)>();

    /// <summary>A material colour that differs between night and day (lit windows, signs).</summary>
    public static void Timed(Material m, string prop, Color night, Color day)
    {
        timed.Add((m, prop, night, day));
        m.SetColor(prop, RE4TimeOfDay.Daytime ? day : night);
    }

    /// <summary>Called by <see cref="RE4TimeOfDay"/> when night falls or day breaks.</summary>
    public static void OnTimeOfDay(bool isDay)
    {
        timed.RemoveAll(t => !t.m);
        foreach (var (m, prop, night, day) in timed) m.SetColor(prop, isDay ? day : night);
    }

    /// <summary>
    /// Lamp brightness that reads the same in either colour space: a Gamma project adds light on
    /// display-encoded values, which makes everything away from the lamp much dimmer.
    /// </summary>
    public static float Lamp(float intensity) =>
        QualitySettings.activeColorSpace == ColorSpace.Gamma ? intensity * 1.6f : intensity;

    // ------------------------------------------------------------------ Soft glows

    static Shader glowShader;
    static Texture2D halo, shaft;

    /// <summary>Unlit, light-adding, see-through material (Resources/RE4Glow): lamp cones, halos, drifting air.</summary>
    public static Material Glow(Texture tex, Color c)
    {
        if (!glowShader) glowShader = Resources.Load<Shader>("RE4Glow");
        var m = glowShader && glowShader.isSupported ? new Material(glowShader) : Prims.Unlit(c);
        m.color = c;
        m.mainTexture = tex;
        return m;
    }

    /// <summary>Round falloff, bright in the middle.</summary>
    public static Texture2D Halo()
    {
        if (halo) return halo;
        const int s = 64;
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * s + x] = new Color(1f, 1f, 1f, k * k * k);
            }
        return halo = Soft(px, s, s);
    }

    /// <summary>Strip that is bright along its middle (u) and fades out toward the top (v = 1).</summary>
    public static Texture2D Shaft()
    {
        if (shaft) return shaft;
        const int w = 32, h = 64;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f), v = (y + 0.5f) / h;
                float k = 1f - u * u;
                px[y * w + x] = new Color(1f, 1f, 1f, k * k * Mathf.Pow(1f - v, 1.6f));
            }
        return shaft = Soft(px, w, h);
    }

    static Texture2D Soft(Color[] px, int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>
    /// A cone of lit haze under a lamp: a few crossed strips, widest at the bottom, so it looks round from any side.
    /// </summary>
    public static GameObject LightCone(Transform parent, Vector3 top, Vector3 dir, float length, float r0, float r1, Material m)
    {
        const int strips = 4;
        var v = new Vector3[strips * 4];
        var uv = new Vector2[strips * 4];
        var tri = new int[strips * 6];
        for (int i = 0; i < strips; i++)
        {
            float a = Mathf.PI * i / strips;
            var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v[i * 4] = -side * r0; v[i * 4 + 1] = side * r0;
            v[i * 4 + 2] = -side * r1 + Vector3.up * length; v[i * 4 + 3] = side * r1 + Vector3.up * length;
            uv[i * 4] = new Vector2(0f, 0f); uv[i * 4 + 1] = new Vector2(1f, 0f);
            uv[i * 4 + 2] = new Vector2(0f, 1f); uv[i * 4 + 3] = new Vector2(1f, 1f);
            int t = i * 6, q = i * 4;
            tri[t] = q; tri[t + 1] = q + 2; tri[t + 2] = q + 1; tri[t + 3] = q + 1; tri[t + 4] = q + 2; tri[t + 5] = q + 3;
        }
        var mesh = new Mesh { name = "LightCone", vertices = v, uv = uv, triangles = tri };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = new GameObject("LightCone");
        if (parent) go.transform.SetParent(parent, false);
        go.transform.position = top;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        NoShadows(r);
        return go;
    }

    public static void NoShadows(Renderer r)
    {
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ------------------------------------------------------------------ Torch beam

    static Texture2D torch;

    /// <summary>
    /// What the flashlight throws: a bright, slightly uneven middle, a dimmer reflector ring, and a long soft edge.
    /// (Spot light cookies use the alpha.)
    /// </summary>
    public static Texture2D TorchBeam()
    {
        if (torch) return torch;
        const int s = 256;
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Exp(-r * r * 9f);
                float spill = 0.34f * (1f - Smooth(0.35f, 0.97f, r));
                float ring = 0.07f * Mathf.Exp(-(r - 0.56f) * (r - 0.56f) * 300f);
                float a = core * 0.72f + spill + ring;
                a *= 0.93f + 0.14f * RE4Streets.Fbm((dx + 1f) * 0.5f, (dy + 1f) * 0.5f, 5, 3, 301);
                a *= 1f - Smooth(0.9f, 0.99f, r);
                px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        return torch = Soft(px, s, s);
    }

    static float Smooth(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3f - 2f * x);
    }

    // ------------------------------------------------------------------ Textures

    const int Size = 256;
    static Texture2D grime, planks, burlap, clock;

    /// <summary>Near white with smudges and faint scratches; every plain-coloured material carries it, so nothing looks like bare plastic.</summary>
    public static Texture2D Grime()
    {
        if (grime) return grime;
        const int s = 128;
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (float)s, v = y / (float)s;
                float c = 1f - 0.20f * RE4Streets.Fbm(u, v, 3, 5, 311);
                float blot = RE4Streets.Fbm(u, v, 5, 4, 313);
                c -= 0.16f * Smooth(0.55f, 0.75f, blot);
                c += 0.03f * (RE4Streets.Hash(x, y, 315) - 0.5f);
                px[y * s + x] = new Color(c, c * 0.99f, c * 0.97f, 1f);
            }
        grime = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        grime.SetPixels(px);
        grime.Apply(true, true);
        return grime;
    }

    /// <summary>Rough sawn planks running along u, six to a repeat, with grain, knots, gaps and nail heads. Near white: tint it.</summary>
    public static Texture2D Planks()
    {
        if (planks) return planks;
        const int n = 6;
        var px = new Color[Size * Size];
        var hgt = new float[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                int row = y * n / Size;
                float ly = y * n / (float)Size - row;
                float edge = Mathf.Min(ly, 1f - ly);
                float shift = RE4Streets.Hash(row, 3, 321);
                float uu = Mathf.Repeat(u + shift, 1f);
                float grain = Grain(uu, v, row);
                float c = 0.78f + 0.22f * RE4Streets.Hash(row, 1, 323) - 0.22f * grain;
                float knot = 0f;
                for (int k = 0; k < 2; k++)
                {
                    float kx = RE4Streets.Hash(row, 10 + k, 325), ky = 0.3f + 0.4f * RE4Streets.Hash(row, 20 + k, 325);
                    float dx = (uu - kx) * 9f, dy = (ly - ky) * 1.6f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    knot = Mathf.Max(knot, 1f - Smooth(0.06f, 0.28f, d));
                }
                c *= 1f - 0.5f * knot;
                float gap = 1f - Smooth(0.01f, 0.07f, edge);
                c *= 1f - 0.8f * gap;
                float nx = Mathf.Min(Mathf.Abs(u - 0.04f), Mathf.Abs(u - 0.96f)) * Size, ny = Mathf.Min(Mathf.Abs(ly - 0.25f), Mathf.Abs(ly - 0.75f)) * Size / n;
                bool nail = nx * nx + ny * ny < 3f;
                if (nail) c *= 0.35f;
                c += 0.04f * (RE4Streets.Hash(x, y, 327) - 0.5f);
                px[y * Size + x] = new Color(c, c * 0.95f, c * 0.86f, nail ? 0.9f : 0.35f + 0.3f * grain);
                hgt[y * Size + x] = (1f - gap) * (0.8f - 0.25f * grain) + 0.1f * RE4Streets.Hash(row, 5, 329) + (nail ? 0.1f : 0f);
            }
        planks = RE4Streets.Finish(px, Size, Size, true);
        AddRelief(planks, hgt, Size, Size, 5f);
        GlossFromAlpha(planks);
        return planks;

        float Grain(float u, float v, int seed)
        {
            // Long fibres: noise stretched along the plank, bent a little
            float bend = RE4Streets.Noise(u, v, 4, 331 + seed) * 0.03f;
            float a = Stretch(u, v + bend, 3, 96, 333 + seed), b = Stretch(u, v + bend, 8, 192, 335 + seed);
            return Mathf.Clamp01(a * 0.65f + b * 0.35f);
        }
    }

    /// <summary>Tileable value noise with separate cell counts along u and v.</summary>
    static float Stretch(float u, float v, int fx, int fy, int seed)
    {
        float x = Mathf.Repeat(u, 1f) * fx, y = Mathf.Repeat(v, 1f) * fy;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float tx = x - x0, ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        int xa = x0 % fx, xb = (x0 + 1) % fx, ya = y0 % fy, yb = (y0 + 1) % fy;
        return Mathf.Lerp(Mathf.Lerp(RE4Streets.Hash(xa, ya, seed), RE4Streets.Hash(xb, ya, seed), tx),
                          Mathf.Lerp(RE4Streets.Hash(xa, yb, seed), RE4Streets.Hash(xb, yb, seed), tx), ty);
    }

    /// <summary>Coarse sacking: a woven thread pattern. Near white: tint it.</summary>
    public static Texture2D Burlap()
    {
        if (burlap) return burlap;
        const int s = 128, threads = 32;
        var px = new Color[s * s];
        var hgt = new float[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float fx = Mathf.Repeat(x * threads / (float)s, 1f), fy = Mathf.Repeat(y * threads / (float)s, 1f);
                int cx = x * threads / s, cy = y * threads / s;
                bool over = (cx + cy) % 2 == 0;
                float t = over ? Mathf.Sin(fy * Mathf.PI) : Mathf.Sin(fx * Mathf.PI);
                float dirt = RE4Streets.Fbm(x / (float)s, y / (float)s, 4, 4, 341);
                float c = 0.62f + 0.28f * t + 0.1f * RE4Streets.Hash(cx, over ? 0 : cy, 343) - 0.35f * Smooth(0.45f, 0.75f, dirt);
                px[y * s + x] = new Color(c, c * 0.97f, c * 0.9f, 1f);
                hgt[y * s + x] = t;
            }
        burlap = RE4Streets.Finish(px, s, s);
        AddRelief(burlap, hgt, s, s, 1.6f);
        return burlap;
    }

    /// <summary>Round clock face: numerals as bars, minute ticks, hands stopped at 4:44. Clear outside the circle.</summary>
    public static Texture2D ClockFace()
    {
        if (clock) return clock;
        const int s = 512;
        var px = new Color[s * s];
        var ink = new Color(0.06f, 0.06f, 0.07f);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy), deg = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 360f);
                float stain = RE4Streets.Fbm(x / (float)s, y / (float)s, 4, 5, 351);
                Color c = new Color(0.93f, 0.88f, 0.74f) * (0.78f + 0.3f * stain);
                float hourOff = Mathf.Abs(Mathf.DeltaAngle(deg, Mathf.Round(deg / 30f) * 30f)) * Mathf.Deg2Rad * r;
                float minOff = Mathf.Abs(Mathf.DeltaAngle(deg, Mathf.Round(deg / 6f) * 6f)) * Mathf.Deg2Rad * r;
                bool quarter = Mathf.RoundToInt(deg / 30f) % 3 == 0;
                bool dark = r > 0.95f || r > 0.875f && r < 0.89f || r > 0.89f && minOff < 0.006f
                            || r > 0.66f && r < 0.84f && (quarter ? Mathf.Abs(hourOff - 0.026f) < 0.014f : hourOff < 0.016f)
                            || r < 0.05f || Hand(dx, dy, 264f, 0.80f, 0.022f, 0.16f) || Hand(dx, dy, 142f, 0.50f, 0.036f, 0.12f);
                if (dark) c = ink;
                c.a = r < 0.985f ? 1f : 0f;
                px[y * s + x] = c;
            }
        clock = RE4Streets.Finish(px, s, s, true);
        clock.wrapMode = TextureWrapMode.Clamp;
        return clock;

        // Tapered hand pointing `deg` clockwise from 12, with a short tail
        bool Hand(float x, float y, float deg, float len, float half, float tail)
        {
            float sn = Mathf.Sin(deg * Mathf.Deg2Rad), cs = Mathf.Cos(deg * Mathf.Deg2Rad);
            float along = x * sn + y * cs, off = Mathf.Abs(x * cs - y * sn);
            return along > -tail && along < len && off < half * (along > 0f ? 1f - 0.75f * along / len : 1f);
        }
    }

    // ------------------------------------------------------------------ Puddles

    static Material puddle;

    /// <summary>
    /// Standing water lying on the ground at plan (x, s): dark, mirror-smooth, with a ragged edge that no two share.
    /// Drawn just after solid things, so it still takes shadows.
    /// </summary>
    public static void Puddle(float x, float s, float size, float y, int seed)
    {
        if (!puddle)
        {
            puddle = Prims.Lit(new Color(0.035f, 0.04f, 0.045f, 0.82f));
            puddle.mainTexture = Texture2D.whiteTexture;
            RE4Streets.SetGloss(puddle, 0.96f);
            puddle.SetFloat("_Mode", 3f);
            puddle.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            puddle.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            puddle.SetInt("_ZWrite", 0);
            puddle.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            puddle.renderQueue = 2460;
        }
        const int n = 28;
        var v = new Vector3[n + 1];
        var uv = new Vector2[n + 1];
        var nr = new Vector3[n + 1];
        var tri = new int[n * 3];
        nr[n] = Vector3.up;
        float stretch = 0.55f + 0.4f * RE4Streets.Hash(seed, 1, 361), turn = RE4Streets.Hash(seed, 2, 361) * Mathf.PI;
        for (int i = 0; i < n; i++)
        {
            float a = i * 2f * Mathf.PI / n, u = i / (float)n;
            float r = size * (0.55f + 0.9f * (RE4Streets.Noise(u, 0f, 5, 363 + seed) - 0.5f) + 0.35f * (RE4Streets.Noise(u, 0f, 11, 367 + seed) - 0.5f));
            float px = Mathf.Cos(a) * r, pz = Mathf.Sin(a) * r * stretch;
            v[i] = new Vector3(px * Mathf.Cos(turn) - pz * Mathf.Sin(turn), 0f, px * Mathf.Sin(turn) + pz * Mathf.Cos(turn));
            nr[i] = Vector3.up;
            tri[i * 3] = n; tri[i * 3 + 1] = (i + 1) % n; tri[i * 3 + 2] = i;
        }
        var mesh = new Mesh { name = "Puddle", vertices = v, normals = nr, uv = uv, triangles = tri };
        mesh.RecalculateBounds();
        var go = new GameObject("Puddle");
        go.transform.position = RE4CityBlock.P(x, s, y);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = puddle;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
