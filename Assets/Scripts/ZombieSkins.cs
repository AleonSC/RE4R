using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Painted textures and materials for the zombies: dead mottled skin, four faces, raw flesh, torn shirts and trousers,
/// eyes, and a palette for the small stuff. One brush paints colour, shine (alpha) and height (normal map) together.
/// Everything is made once and shared.
/// </summary>
public static class ZombieSkins
{
    /// <summary>Cells of the palette texture.</summary>
    public enum Bit { Bone, Tooth, RotTooth, Blood, Cavity, Gum, Leather, Sole, Metal, Nail, HairBlack, HairBrown, HairGrey, HairAsh, Button, Lace }
    const int BitGrid = 4;

    // ---------------------------------------------------------------- brush
    class Paint
    {
        public readonly int W, H;
        public readonly Color[] P;    // rgb + shine
        public readonly float[] Z;    // height, in texels
        /// <summary>How much the brush raises (+) or digs (-) the surface where it is fully opaque.</summary>
        public float dz;
        readonly System.Random rng;

        public Paint(int w, int h, Color fill, int seed)
        {
            W = w; H = h; P = new Color[w * h]; Z = new float[w * h]; rng = new System.Random(seed);
            for (int i = 0; i < P.Length; i++) P[i] = fill;
        }
        /// <summary>A copy to paint something different on top of.</summary>
        public Paint(Paint from, int seed)
        {
            W = from.W; H = from.H; P = (Color[])from.P.Clone(); Z = (float[])from.Z.Clone(); rng = new System.Random(seed);
        }
        public float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        void Mix(int x, int y, Color c, float a)
        {
            x = ((x % W) + W) % W; y = ((y % H) + H) % H;
            int i = y * W + x;
            P[i] = Color.Lerp(P[i], c, a);
            Z[i] += dz * a;
        }
        public void Blob(float cx, float cy, float rad, Color c, float a, float stretchY = 1f)
        {
            int rx = Mathf.CeilToInt(rad), ry = Mathf.CeilToInt(rad * stretchY), ix = (int)cx, iy = (int)cy;
            for (int dy = -ry; dy <= ry; dy++)
                for (int dx = -rx; dx <= rx; dx++)
                {
                    float ey = dy / stretchY, d = Mathf.Sqrt(dx * dx + ey * ey) / rad;
                    if (d < 1f) Mix(ix + dx, iy + dy, c, a * (1f - d) * (1f + d)); // rounded, not a cone
                }
        }
        public void Dot(float cx, float cy, float rad, Color c, float a)
        {
            int r0 = Mathf.CeilToInt(rad + 1f), ix = Mathf.RoundToInt(cx), iy = Mathf.RoundToInt(cy);
            for (int dy = -r0; dy <= r0; dy++)
                for (int dx = -r0; dx <= r0; dx++)
                {
                    float k = Mathf.Clamp01(rad + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    if (k > 0f) Mix(ix + dx, iy + dy, c, a * k);
                }
        }
        public void Stroke(float x0, float y0, float x1, float y1, float w, Color c, float a)
        {
            float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            int n = Mathf.Max(1, (int)(len / Mathf.Max(0.75f, w * 0.5f)));
            for (int i = 0; i <= n; i++) Dot(Mathf.Lerp(x0, x1, i / (float)n), Mathf.Lerp(y0, y1, i / (float)n), w * 0.5f, c, a);
        }
        public void Vein(float x, float y, int len, float w, Color c, float a, float ang = -1f)
        {
            if (ang < 0f) ang = R(0f, 6.283f);
            for (int i = 0; i < len; i++)
            {
                ang += R(-0.45f, 0.45f);
                float nx = x + Mathf.Cos(ang) * 3f, ny = y + Mathf.Sin(ang) * 3f;
                Stroke(x, y, nx, ny, w * (1f - i / (float)len) + 0.4f, c, a);
                x = nx; y = ny;
                if (R(0f, 1f) < 0.07f) Vein(x, y, (int)(len * 0.4f), w * 0.6f, c, a, ang + R(-1f, 1f));
            }
        }
        /// <summary>Blood that has run down (v grows downward on every body part): a wandering trickle ending in a bead.</summary>
        public void Drip(float x, float y, float len, float w, Color c, float a)
        {
            float ly = 0f;
            while (ly < len)
            {
                float nx = x + R(-1.2f, 1.2f), step = R(3f, 7f);
                Stroke(x, y + ly, nx, y + ly + step, w * R(0.7f, 1.1f), c, a);
                x = nx; ly += step;
            }
            Dot(x, y + len, w * 0.9f, c, a);
        }
        /// <summary>Repaints every texel from its position (0-1), colour and height.</summary>
        public void Each(Func<float, float, Color, float, (Color, float)> f)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    (P[i], Z[i]) = f((x + 0.5f) / W, (y + 0.5f) / H, P[i], Z[i]);
                }
        }
        public void Grain(float amt, float height = 0f)
        {
            for (int i = 0; i < P.Length; i++)
            {
                float n = R(-0.5f, 0.5f);
                var c = P[i];
                P[i] = new Color(c.r + n * amt, c.g + n * amt, c.b + n * amt, c.a);
                Z[i] += n * height;
            }
        }
        /// <summary>Turns the painting into texture bytes (the slow part, safe on any thread).</summary>
        public Paint Finish(bool normals = true, float depth = 1f)
        {
            Colour = new Color32[P.Length];
            for (int i = 0; i < P.Length; i++) Colour[i] = P[i];
            if (!normals) return this;
            Normal = new Color32[P.Length];
            for (int y = 0; y < H; y++)
            {
                int up = ((y + 1) % H) * W, dn = ((y + H - 1) % H) * W, row = y * W;
                for (int x = 0; x < W; x++)
                {
                    float dx = (Z[row + (x + W - 1) % W] - Z[row + (x + 1) % W]) * 0.5f * depth, dy = (Z[dn + x] - Z[up + x]) * 0.5f * depth;
                    float k = 1f / Mathf.Sqrt(dx * dx + dy * dy + 1f);
                    Normal[row + x] = new Color32((byte)((dx * k * 0.5f + 0.5f) * 255f + 0.5f), (byte)((dy * k * 0.5f + 0.5f) * 255f + 0.5f), (byte)((k * 0.5f + 0.5f) * 255f + 0.5f), 255);
                }
            }
            return this;
        }
        Color32[] Colour, Normal;
        public Texture2D Tex(bool mips = true) => Make(Colour, mips, false);
        public Texture2D NormalMap() => Make(Normal, true, true);
        Texture2D Make(Color32[] px, bool mips, bool linear)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, mips, linear)
            { wrapMode = TextureWrapMode.Repeat, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, anisoLevel = mips ? 4 : 1 };
            t.SetPixels32(px);
            t.Apply(mips, true);
            return t;
        }
    }

    /// <summary>Colour from hex plus how shiny it is (0 dry - 1 wet).</summary>
    static Color C(int hex, float shine = 0.3f) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, shine);
    static float N(float x, float y, float z) => ZombieBuilder.Noise(x, y, z);

    // ---------------------------------------------------------------- skin
    static readonly Color SkinBase = C(0x86817a, 0.34f), Livid = C(0x5d4752, 0.36f), Rot = C(0x596150, 0.3f), Sallow = C(0x9c957f, 0.3f), Dirt = C(0x2f261c, 0.12f);
    static readonly Color Fresh = C(0x5e0a08, 0.86f), Dried = C(0x34100b, 0.42f), Vein = C(0x3d3a55, 0.36f);

    static Paint BodySkin()
    {
        var p = new Paint(512, 512, SkinBase, 99);
        Color[] pal = { Livid, Sallow, Rot, C(0x755a4a), Dirt };
        float[] pa = { 0.42f, 0.35f, 0.36f, 0.3f, 0.3f };
        for (int i = 0; i < 300; i++) { p.dz = p.R(-0.5f, 0.5f); p.Blob(p.R(0, 512), p.R(0, 512), p.R(6, 52), pal[i % 5], pa[i % 5]); }
        p.dz = 0.8f;
        for (int i = 0; i < 34; i++) p.Vein(p.R(0, 512), p.R(0, 512), (int)p.R(14, 46), p.R(1f, 2.2f), Vein, 0.4f);
        for (int i = 0; i < 90; i++)
        {   // sores and scratches
            float x = p.R(0, 512), y = p.R(0, 512), r = p.R(1.5f, 6f);
            if (i % 3 == 0) { p.dz = -1.2f; float a = p.R(0f, 6.28f); p.Stroke(x, y, x + Mathf.Cos(a) * r * 6f, y + Mathf.Sin(a) * r * 6f, 1.6f, Dried, 0.7f); continue; }
            p.dz = 0.5f; p.Blob(x, y, r * 2.2f, C(0x7d5138), 0.45f);
            p.dz = -1.6f; p.Blob(x, y, r, C(0x4a120d, 0.6f), 0.8f);
        }
        p.dz = 0f;
        p.Grain(0.05f, 0.5f);
        return p;
    }

    /// <summary>
    /// A face, painted in head space: x and y are metres from the middle of the head, the same numbers the sculpt uses.
    /// </summary>
    static void FaceCommon(Paint p)
    {
        float G(float x, float y, float cx, float cy, float sx, float sy) { x = (x - cx) / sx; y = (y - cy) / sy; return Mathf.Exp(-x * x - y * y); }
        p.Each((u, v, c, z) =>
        {
            ZombieBuilder.FaceAt(u, v, out float x, out float y, out float front);
            float ax = Mathf.Abs(x), n = N(x * 60f, y * 60f, front * 3f), n2 = N(x * 160f + 7f, y * 160f, front * 9f);
            c = Color.Lerp(c, Sallow, 0.35f * N(x * 30f, y * 30f, 5f + front));
            c = Color.Lerp(c, Rot, 0.6f * Mathf.Clamp01(N(x * 22f + 9f, y * 22f, front * 2f) * 2f - 0.9f));
            c = Color.Lerp(c, Livid, 0.75f * Mathf.Clamp01(N(x * 26f, y * 26f + 5f, front * 2f + 3f) * 2f - 0.95f));
            if (front > 0f)
            {
                // sunken, bruised eyes; hollow cheeks; grime in every fold
                float socket = G(ax, y, 0.031f, 0.008f, 0.023f, 0.019f);
                c = Color.Lerp(c, C(0x2b1719, 0.42f), Mathf.Clamp01(socket * 1.15f * front));
                c = Color.Lerp(c, C(0x5b2a26, 0.5f), 0.6f * G(ax, y, 0.031f, -0.007f, 0.017f, 0.006f) * front);     // red lower lids
                c = Color.Lerp(c, C(0x3f2c2b), 0.62f * G(ax, y, 0.049f, -0.045f, 0.018f, 0.024f) * front);          // cheeks
                c = Color.Lerp(c, C(0x3a2a24), 0.5f * G(ax, y, 0.0115f, -0.008f, 0.006f, 0.016f) * front);          // sides of the nose
                c = Color.Lerp(c, C(0x120807, 0.5f), G(ax, y, 0.0065f, -0.0275f, 0.0042f, 0.0034f) * front);        // nostrils
                float fold = Mathf.Abs(ax - (0.016f + (-0.024f - y) * 0.52f));                                      // nose-to-mouth folds
                if (y < -0.022f && y > -0.058f) { float k = Mathf.Exp(-fold * fold / 6e-6f) * front; c = Color.Lerp(c, C(0x35231f), 0.6f * k); z -= 1.6f * k; }
                // cracked lips, black at the seam
                float lip = G(ax, y, 0f, -0.053f, 0.03f, 0.0085f) * front;
                c = Color.Lerp(c, C(0x44201c, 0.5f), Mathf.Clamp01(lip * 1.2f));
                z -= lip * 2f * Mathf.Clamp01(N(x * 420f, y * 40f, 1f) * 3f - 1.7f);
                // forehead creases and crow's feet
                float crease = Mathf.Sin((y + 0.004f * N(x * 40f, 3f, 0f) + ax * ax * 1.5f) * 620f);
                float fore = Mathf.Clamp01((y - 0.036f) / 0.012f) * Mathf.Clamp01((0.084f - y) / 0.014f) * Mathf.Clamp01((0.06f - ax) / 0.02f) * front;
                z += crease * 1.1f * fore;
                c = Color.Lerp(c, C(0x4b3d33), 0.4f * fore * Mathf.Clamp01(-crease));
            }
            c = Color.Lerp(c, C(0x4a3b33), 0.55f * Mathf.Clamp01((-0.082f - y) / 0.03f));                           // under the chin
            z += (n - 0.5f) * 5f + (n2 - 0.5f) * 2.4f;
            float shade = 0.86f + 0.28f * n2;
            return (new Color(c.r * shade, c.g * shade, c.b * shade, c.a), z);
        });
    }

    static Paint Face(int model, Paint common)
    {
        const int S = 512;
        var p = new Paint(common, 60 + model);
        // pixel position of a point on the face (metres)
        Vector2 At(float x, float y) { ZombieBuilder.FaceUV(x, y, out float u, out float v); return new Vector2(u * S, v * S); }
        float mm = S / 0.24f * 0.001f; // texels per millimetre, vertically

        p.dz = 1.2f;
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 5; i++)
            {
                var t = At(s * p.R(0.045f, 0.066f), p.R(-0.01f, 0.07f));
                p.Vein(t.x, t.y, (int)p.R(10, 26), p.R(1.4f, 2.4f), Vein, 0.55f);
            }
        for (int i = 0; i < 16; i++)
        {   // sores
            var t = At(p.R(-0.066f, 0.066f), p.R(-0.1f, 0.08f)); float r = p.R(2f, 7f);
            p.dz = 0.6f; p.Blob(t.x, t.y, r * 2.2f, C(0x6f4030), 0.5f);
            p.dz = -2f; p.Blob(t.x, t.y, r, C(0x4a100c, 0.66f), 0.85f);
        }

        // it has been eating: blood round the mouth, down the chin and neck
        p.dz = 0.5f;
        int smear = model == 1 ? 60 : model == 3 ? 44 : 30;
        for (int i = 0; i < smear; i++)
        {
            float x = p.R(-0.04f, 0.04f); var t = At(x, -0.054f - Mathf.Abs(p.R(-0.012f, 0.03f)) + (i % 7 == 0 ? 0.02f : 0f));
            p.Blob(t.x, t.y, p.R(3f, 12f), i % 3 == 0 ? Dried : Fresh, 0.5f, p.R(0.8f, 1.6f));
        }
        p.dz = 0.9f;
        for (int i = 0; i < 9; i++) { var t = At(p.R(-0.03f, 0.032f), -0.055f); p.Drip(t.x, t.y, p.R(10f, 58f) * mm, p.R(1.2f, 3f) * mm, Fresh, 0.9f); }

        // scalp: stubble and dirt under the hair, so the locks don't grow out of bare skin
        var hair = C(model == 1 ? 0x3b352e : model == 3 ? 0x2c211a : 0x1d1713, 0.3f);
        p.dz = 0f;
        p.Each((u, v, c, z) =>
        {
            ZombieBuilder.FaceAt(u, v, out float x, out float y, out float front);
            float k = ZombieBuilder.Scalp(model, x, y, front);
            if (k <= 0f) return (c, z);
            float strand = N(u * 260f, v * 34f, 2f);
            return (Color.Lerp(c, hair, k * (0.55f + 0.45f * strand)), z + (strand - 0.5f) * 3f * k);
        });

        p.dz = -2.2f;
        void Gash(float x0, float y0, float x1, float y1, float w)
        {
            Vector2 a = At(x0, y0), b = At(x1, y1); float bx = (a.x + b.x) * 0.5f + p.R(-6f, 6f), by = (a.y + b.y) * 0.5f + p.R(-6f, 6f);
            var bruise = C(0x4a2226, 0.4f);
            float keep = p.dz; p.dz = 1.2f;
            p.Stroke(a.x, a.y, bx, by, w * 3.2f * mm, bruise, 0.35f); p.Stroke(bx, by, b.x, b.y, w * 3.2f * mm, bruise, 0.35f);
            p.dz = keep;
            p.Stroke(a.x, a.y, bx, by, w * mm, Fresh, 0.9f); p.Stroke(bx, by, b.x, b.y, w * mm, Fresh, 0.9f);
            p.Stroke(a.x, a.y, bx, by, w * 0.4f * mm, C(0x200303, 0.8f), 0.9f); p.Stroke(bx, by, b.x, b.y, w * 0.4f * mm, C(0x200303, 0.8f), 0.9f);
            p.dz = 0.8f; p.Drip(bx, by, p.R(14f, 40f) * mm, 1.6f * mm, Fresh, 0.85f); p.Drip(b.x, b.y, p.R(10f, 30f) * mm, 1.3f * mm, Fresh, 0.85f);
            p.dz = keep;
        }
        if (model == 0) { Gash(-0.052f, 0.06f, -0.012f, 0.036f, 5f); Gash(0.03f, -0.02f, 0.055f, -0.034f, 3f); }
        if (model == 1) { Gash(0.02f, 0.085f, 0.05f, 0.04f, 4f); Gash(-0.06f, -0.01f, -0.03f, -0.03f, 3f); }
        if (model == 2) { Gash(-0.022f, 0.045f, -0.045f, -0.024f, 3.5f); }                    // through the eye
        if (model == 3) { Gash(0.012f, 0.07f, 0.034f, 0.03f, 5f); Gash(-0.05f, -0.05f, -0.03f, -0.085f, 4f); }
        p.dz = 0f;
        p.Grain(0.035f, 0.5f);
        return p;
    }

    // ---------------------------------------------------------------- cloth
    static Paint ClothBump()
    {
        var p = new Paint(512, 512, Color.gray, 21);
        // long pulled creases over a fine weave; tiles (noise on a wrapped lattice)
        float W(float u, float v, float fu, float fv, float o)
        {
            float a = N(u * fu, v * fv, o), b = N((u - 1f) * fu, v * fv, o), c = N(u * fu, (v - 1f) * fv, o), d = N((u - 1f) * fu, (v - 1f) * fv, o);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
        p.Each((u, v, c, z) =>
        {
            float bend = W(u, v, 5f, 5f, 3f) * 0.35f;
            float a = 1f - Mathf.Abs(W(Mathf.Repeat(u + bend, 1f), v, 7f, 5f, 1f) * 2f - 1f), b = 1f - Mathf.Abs(W(u, Mathf.Repeat(v + bend, 1f), 16f, 9f, 8f) * 2f - 1f);
            float weave = Mathf.Sin(u * 804f) * Mathf.Sin(v * 804f);
            return (c, Mathf.Pow(a, 5f) * 13f + Mathf.Pow(b, 4f) * 4.5f + weave * 0.22f);
        });
        return p;
    }

    /// <summary>What a shirt has been through: sweat, mud, blood from the mouth down the front and round each wound.</summary>
    static void Wear(Paint p, int seed)
    {
        for (int i = 0; i < 130; i++) p.Blob(p.R(0, 512), p.R(0, 512), p.R(10, 64), i % 3 != 0 ? C(0x33281a, 0.08f) : C(0x7b7058, 0.06f), i % 3 != 0 ? 0.3f : 0.14f);
        for (int i = 0; i < 26; i++) p.Blob(p.R(0, 512), p.R(420, 530), p.R(14, 50), C(0x231b12, 0.1f), 0.5f);      // filthy hem
        var soaked = C(0x3a0705, 0.5f); var dry = C(0x2b0c08, 0.16f);
        for (int i = 0; i < 22; i++) p.Blob(256 + p.R(-46, 46), p.R(0, 120), p.R(12, 44), i % 3 == 0 ? dry : soaked, 0.6f, p.R(1f, 2f));
        for (int i = 0; i < 16; i++) p.Drip(256 + p.R(-60, 60), p.R(20, 110), p.R(40, 210), p.R(2f, 7f), i % 2 == 0 ? soaked : dry, 0.8f);
        int spots = 3 + seed % 3;
        for (int i = 0; i < spots; i++)
        {
            float x = p.R(0, 512), y = p.R(120, 420), r = p.R(18, 52);
            p.Blob(x, y, r, soaked, 0.9f); p.Blob(x, y, r * 0.5f, C(0x1d0302, 0.7f), 0.8f);
            for (int k = 0; k < 4; k++) p.Drip(x + p.R(-r, r) * 0.6f, y, p.R(30, 120), p.R(2f, 4.5f), soaked, 0.75f);
        }
        for (int i = 0; i < 70; i++) p.Dot(p.R(0, 512), p.R(0, 400), p.R(0.8f, 3.4f), soaked, 0.8f);              // spatter
        p.Grain(0.05f);
    }

    static Paint Shirt(int kind)
    {
        Paint p;
        switch (kind)
        {
            case 0: // plaid flannel
                p = new Paint(512, 512, C(0x54606a, 0.1f), 7);
                for (int x = 0; x < 512; x += 64)
                {
                    var dark = C(0x161c24, 0.08f); var red = C(0x6a2422, 0.08f);
                    for (int k = 0; k < 26; k++) { p.Stroke(x + k, 0, x + k, 512, 1, dark, 0.5f); p.Stroke(0, x + k, 512, x + k, 1, dark, 0.38f); }
                    for (int k = 0; k < 4; k++) { p.Stroke(x + 42 + k, 0, x + 42 + k, 512, 1, red, 0.6f); p.Stroke(0, x + 42 + k, 512, x + 42 + k, 1, red, 0.6f); }
                }
                break;
            case 1: // yellowed work shirt with a pocket
                p = new Paint(512, 512, C(0x8f8770, 0.1f), 17);
                p.Stroke(306, 120, 350, 120, 2, C(0x4c4636, 0.1f), 0.8f); p.Stroke(306, 120, 306, 176, 2, C(0x4c4636, 0.1f), 0.8f);
                p.Stroke(350, 120, 350, 176, 2, C(0x4c4636, 0.1f), 0.8f); p.Stroke(306, 176, 328, 188, 2, C(0x4c4636, 0.1f), 0.8f); p.Stroke(328, 188, 350, 176, 2, C(0x4c4636, 0.1f), 0.8f);
                break;
            case 2: // striped
                p = new Paint(512, 512, C(0x7f7a72, 0.1f), 27);
                for (int x = 0; x < 512; x += 16) for (int k = 0; k < 5; k++) p.Stroke(x + k, 0, x + k, 512, 1, C(0x2b3b4e, 0.08f), 0.75f);
                break;
            default: // dark green canvas
                p = new Paint(512, 512, C(0x3b4232, 0.12f), 37);
                for (int i = 0; i < 60; i++) p.Blob(p.R(0, 512), p.R(0, 512), p.R(20, 80), C(0x565c44, 0.1f), 0.3f);
                break;
        }
        // button placket down the middle of the front
        p.Stroke(248, 0, 248, 512, 1.5f, C(0x15110d, 0.1f), 0.5f); p.Stroke(266, 0, 266, 512, 1.5f, C(0x15110d, 0.1f), 0.35f);
        Wear(p, kind);
        return p;
    }

    static Paint Trousers(int kind)
    {
        var p = new Paint(256, 256, kind == 0 ? C(0x2a3240, 0.1f) : kind == 1 ? C(0x3c342a, 0.1f) : C(0x24242a, 0.1f), 3 + kind);
        if (kind == 0) for (int i = -256; i < 256; i += 2) p.Stroke(i, 0, i + 256, 256, 0.8f, C(0x6d7f99, 0.1f), 0.14f);
        for (int i = 0; i < 70; i++) p.Blob(p.R(0, 256), p.R(0, 256), p.R(6, 36), i % 2 == 0 ? C(0x3d3020, 0.08f) : C(0x7c8288, 0.08f), i % 2 == 0 ? 0.32f : 0.1f);
        for (int i = 0; i < 24; i++) p.Blob(p.R(0, 256), p.R(205, 262), p.R(8, 30), C(0x2c2217, 0.1f), 0.6f);       // mud up from the cuffs
        for (int i = 0; i < 10; i++) { float x = p.R(0, 256), y = p.R(0, 200), r = p.R(5, 17); p.Blob(x, y, r, C(0x330705, 0.45f), 0.8f); p.Drip(x, y, p.R(10, 60), 2.5f, C(0x330705, 0.45f), 0.7f); }
        p.Grain(0.05f);
        return p;
    }

    static Paint Flesh()
    {
        var p = new Paint(256, 256, C(0x4a0c0a, 0.7f), 5);
        Color[] cs = { C(0x7a1a14, 0.8f), C(0x250303, 0.75f), C(0x95382e, 0.7f), C(0x5a1a12, 0.7f), C(0xa58058, 0.6f) };
        for (int i = 0; i < 170; i++)
        {   // muscle fibres, with a little yellow fat
            float x = p.R(0, 256), y = p.R(0, 256), a = p.R(-0.5f, 0.5f) + 1.57f, l = p.R(14, 46);
            p.dz = p.R(-2f, 2.4f);
            p.Stroke(x, y, x + Mathf.Cos(a) * l, y + Mathf.Sin(a) * l, p.R(1.5f, 6f), cs[i % 11 == 0 ? 4 : i % 4], 0.6f);
        }
        p.dz = 0f;
        p.Grain(0.05f, 0.4f);
        return p;
    }

    /// <summary>u = 0.5, v = 0.5 is the middle of the iris. Milky, bloodshot, with a pinprick pupil.</summary>
    static Paint EyeBall()
    {
        var p = new Paint(128, 128, C(0xa9a68c, 0.95f), 9);
        for (int i = 0; i < 26; i++) p.Blob(p.R(0, 128), p.R(0, 128), p.R(8, 26), i % 2 == 0 ? C(0x8a4a3a, 0.95f) : C(0x9d9668, 0.95f), 0.4f);
        for (int i = 0; i < 34; i++) { float a = p.R(0f, 6.28f); p.Vein(64 + Mathf.Cos(a) * 60f, 64 + Mathf.Sin(a) * 60f, 9, 0.9f, C(0x7a1410, 0.95f), 0.7f, Mathf.Repeat(a + 3.14f, 6.28f)); }
        p.Dot(64, 64, 20, C(0x3a4038, 0.97f), 0.9f); p.Dot(64, 64, 17.5f, C(0x9fae9f, 0.97f), 0.95f);
        for (int i = 0; i < 40; i++) { float a = i / 40f * 6.283f; p.Stroke(64 + Mathf.Cos(a) * 6f, 64 + Mathf.Sin(a) * 6f, 64 + Mathf.Cos(a) * 16f, 64 + Mathf.Sin(a) * 16f, 1f, i % 2 == 0 ? C(0x74836f, 0.97f) : C(0xbcc6b2, 0.97f), 0.5f); }
        p.Dot(64, 64, 4.6f, C(0x0a0b09, 0.97f), 1f);
        return p;
    }

    static Paint Palette()
    {
        const int s = 16;
        var p = new Paint(s * BitGrid, s * BitGrid, Color.black, 12);
        Color[] c =
        {
            C(0xa3906a, 0.42f), C(0xb3a272, 0.62f), C(0x4a3a20, 0.4f), C(0x450705, 0.88f),
            C(0x0c0303, 0.35f), C(0x55201c, 0.5f), C(0x2a1e15, 0.45f), C(0x14110f, 0.12f),
            C(0x7d735e, 0.72f), C(0x4b4229, 0.55f), C(0x15110e, 0.3f), C(0x32241a, 0.28f),
            C(0x5b564e, 0.26f), C(0x3d372f, 0.26f), C(0x1b1714, 0.5f), C(0x393026, 0.15f),
        };
        for (int i = 0; i < c.Length; i++)
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {   // lighter toward the top of the cell: parts pick their own spot, so no two teeth match
                    float k = 0.72f + 0.5f * y / s;
                    p.P[((i / BitGrid) * s + y) * p.W + (i % BitGrid) * s + x] = new Color(c[i].r * k, c[i].g * k, c[i].b * k, c[i].a);
                }
        return p;
    }

    /// <summary>Where in the palette a bit is; k (0-1) goes from its darker to its lighter end.</summary>
    public static Vector2 BitUV(Bit b, float k = 0.5f) =>
        new Vector2(((int)b % BitGrid + 0.5f) / BitGrid, ((int)b / BitGrid + 0.15f + 0.7f * Mathf.Clamp01(k)) / BitGrid);

    // ---------------------------------------------------------------- materials
    public const int Models = 4;
    static Material flesh, bits, eye, blood;
    static readonly Material[] skins = new Material[Models], faces = new Material[Models], shirts = new Material[4], pants = new Material[3];
    static readonly Dictionary<int, Material[]> sets = new Dictionary<int, Material[]>();
    // greenish, waxy, jaundiced, dark with rot
    static readonly Color[] Tones = { new Color(0.9f, 0.96f, 0.88f), new Color(1f, 0.94f, 0.93f), new Color(0.98f, 0.95f, 0.85f), new Color(0.74f, 0.72f, 0.7f) };

    public static Material SkinMaterial { get { Ensure(); return skins[0]; } }
    public static Material BloodMaterial { get { Ensure(); return blood; } }
    public static Material FleshMaterial { get { Ensure(); return flesh; } }
    public static Material BitsMaterial { get { Ensure(); return bits; } }

    static void SetF(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }

    static Material Mat(Color c, float smooth, Texture2D tex, Texture2D nrm = null, float bump = 1f, bool shineInAlpha = true)
    {
        var m = Prims.Lit(c);
        m.mainTexture = tex;
        if (nrm)
        {
            m.SetTexture("_BumpMap", nrm);
            m.EnableKeyword("_NORMALMAP");
            SetF(m, "_BumpScale", bump);
        }
        SetF(m, "_Smoothness", smooth);
        SetF(m, "_Glossiness", smooth);
        SetF(m, "_Metallic", 0f);
        if (tex && shineInAlpha && m.HasProperty("_GlossMapScale"))
        {
            SetF(m, "_SmoothnessTextureChannel", 1f);
            SetF(m, "_GlossMapScale", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
        return m;
    }

    /// <summary>Runs independent jobs on every core. They must not touch Unity objects.</summary>
    public static void InParallel(params Action[] jobs)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        foreach (var j in jobs) j(); // no threads there
#else
        System.Threading.Tasks.Parallel.Invoke(jobs);
#endif
    }

    /// <summary>Paints everything. The slowest part of the first zombie, so do it while loading.</summary>
    public static void Ensure()
    {
        if (blood) return;
        Paint skin = null, fl = null, cloth = null, pal = null, ball = null;
        Paint[] face = new Paint[Models], shirt = new Paint[shirts.Length], pant = new Paint[pants.Length];
        InParallel(
            () =>
            {
                var common = new Paint(512, 512, SkinBase, 5);
                FaceCommon(common);
                InParallel(() => face[0] = Face(0, common).Finish(), () => face[1] = Face(1, common).Finish(), () => face[2] = Face(2, common).Finish(), () => face[3] = Face(3, common).Finish());
            },
            () => skin = BodySkin().Finish(), () => cloth = ClothBump().Finish(),
            () => shirt[0] = Shirt(0).Finish(false), () => shirt[1] = Shirt(1).Finish(false), () => shirt[2] = Shirt(2).Finish(false), () => shirt[3] = Shirt(3).Finish(false),
            () => { fl = Flesh().Finish(); for (int i = 0; i < pant.Length; i++) pant[i] = Trousers(i).Finish(false); pal = Palette().Finish(false); ball = EyeBall().Finish(false); });

        Texture2D skinT = skin.Tex(), skinN = skin.NormalMap(), clothN = cloth.NormalMap();
        for (int i = 0; i < Models; i++)
        {
            skins[i] = Mat(Tones[i], 0.34f, skinT, skinN);
            faces[i] = Mat(Tones[i], 0.34f, face[i].Tex(), face[i].NormalMap());
        }
        flesh = Mat(Color.white, 0.7f, fl.Tex(), fl.NormalMap());
        for (int i = 0; i < shirts.Length; i++) shirts[i] = Mat(Color.white, 0.1f, shirt[i].Tex(), clothN, 0.9f);
        for (int i = 0; i < pants.Length; i++) pants[i] = Mat(Color.white, 0.1f, pant[i].Tex(), clothN, 0.8f);
        bits = Mat(Color.white, 0.4f, pal.Tex(false));
        eye = Mat(Color.white, 0.95f, ball.Tex());
        eye.EnableKeyword("_EMISSION");
        eye.SetColor("_EmissionColor", new Color(0.055f, 0.06f, 0.045f)); // just enough to catch your own eye in the dark
        eye.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        blood = Mat(new Color(0.21f, 0.014f, 0.012f), 0.9f, null);
    }

    /// <summary>Which of the bodies a variant wears.</summary>
    public static int ModelOf(int variant) => Mathf.Abs(variant) % Models;

    /// <summary>Materials in ZM order for a variant: body, shirt and trousers cycle at different rates, so a crowd doesn't repeat itself.</summary>
    public static Material[] For(int variant)
    {
        Ensure();
        variant = Mathf.Abs(variant);
        int model = ModelOf(variant), shirt = (variant + variant / 4) % shirts.Length, pant = (variant / 2 + variant / 8 + model) % pants.Length;
        int key = model + shirt * 8 + pant * 64;
        if (sets.TryGetValue(key, out var r) && r[0]) return r;
        r = new Material[(int)ZM.Count];
        r[(int)ZM.Skin] = skins[model]; r[(int)ZM.Face] = faces[model]; r[(int)ZM.Flesh] = flesh;
        r[(int)ZM.Shirt] = shirts[shirt]; r[(int)ZM.Denim] = pants[pant]; r[(int)ZM.Bits] = bits; r[(int)ZM.Eye] = eye;
        return sets[key] = r;
    }
}
