using UnityEngine;

/// <summary>
/// What the trader looks like: a long ragged coat, a hood with two pale eyes in it, a scarf over the mouth, a pack
/// taller than his shoulders with a bedroll and maps, and a lantern with a blue flame held out in front.
/// Built with <see cref="RE4Kit"/>, so he is a handful of meshes (one per material). He faces +z.
/// </summary>
public static class RE4TraderBody
{
    // RE4Kit sorts shapes into 24 m squares: build him in the middle of one so he isn't cut up, then move him back.
    static readonly Vector3 Bench = new Vector3(12f, 0f, 12f);
    static readonly Vector3 Flame = new Vector3(0.37f, 0.9f, 0.4f);

    /// <summary>One cross-section of cloth round the body: an ellipse with folds.</summary>
    static Vector3[] Ring(float y, float rx, float rz, float fold = 0f, float z = 0f)
    {
        const int n = 40;
        var p = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = i * 2f * Mathf.PI / n;
            float r = 1f + fold * (0.6f * Mathf.Sin(a * 8f + y * 2f) + 0.4f * Mathf.Sin(a * 5f - y * 3f + 1f));
            p[i] = Bench + new Vector3(Mathf.Cos(a) * rx * r, y, Mathf.Sin(a) * rz * r + z);
        }
        return p;
    }

    /// <summary>One cross-section of the hood, standing upright and drawn up to a slight peak.</summary>
    static Vector3[] HoodRing(float z, float rx, float ry, float y)
    {
        const int n = 28;
        var p = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = i * 2f * Mathf.PI / n, up = Mathf.Max(0f, Mathf.Sin(a));
            p[i] = Bench + new Vector3(Mathf.Cos(a) * rx * (1f - 0.12f * up), y + Mathf.Sin(a) * ry * (1f + 0.14f * up * up), z);
        }
        return p;
    }

    public static Transform Build(Transform parent, out Light lantern, out Transform halo, out Material haloMat)
    {
        Material Cloth(float r, float g, float b) => RE4Streets.Textured(RE4Surfaces.Burlap(), new Color(r, g, b), 0.08f);
        Material Plain(float r, float g, float b, float gloss) { var m = Prims.Lit(new Color(r, g, b)); RE4Streets.SetGloss(m, gloss); return m; }
        Material Glowing(Color c)
        {
            var m = Prims.Lit(Color.black);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
            return m;
        }
        Material coat = Cloth(0.30f, 0.24f, 0.22f), cape = Cloth(0.34f, 0.22f, 0.40f), blanket = Cloth(0.52f, 0.38f, 0.24f),
                 leather = Plain(0.27f, 0.17f, 0.10f, 0.35f), strap = Plain(0.13f, 0.08f, 0.05f, 0.4f), metal = Plain(0.42f, 0.38f, 0.32f, 0.65f),
                 glove = Plain(0.10f, 0.08f, 0.07f, 0.3f), paper = Plain(0.66f, 0.58f, 0.44f, 0.1f),
                 dark = Plain(0.01f, 0.01f, 0.012f, 0f), eye = Glowing(new Color(1.2f, 0.95f, 0.5f)), flame = Glowing(new Color(0.7f, 1.1f, 2.4f));
        Vector3 At(float x, float y, float z) => Bench + new Vector3(x, y, z);

        // Coat, belt, cape and collar
        RE4Kit.Loft(new[]
        {
            Ring(0.07f, 0.33f, 0.30f, 0.13f), Ring(0.35f, 0.30f, 0.265f, 0.11f), Ring(0.70f, 0.255f, 0.215f, 0.07f), Ring(0.98f, 0.215f, 0.17f, 0.03f),
            Ring(1.20f, 0.23f, 0.175f), Ring(1.38f, 0.235f, 0.16f), Ring(1.50f, 0.15f, 0.12f), Ring(1.58f, 0.09f, 0.09f),
        }, coat, 0.45f, 70f);
        RE4Kit.Loft(new[] { Ring(0.955f, 0.228f, 0.185f), Ring(0.96f, 0.236f, 0.192f), Ring(1.005f, 0.234f, 0.19f), Ring(1.01f, 0.226f, 0.182f) }, strap, 1f, 50f);
        RE4Kit.Box(At(0f, 0.982f, 0.194f), new Vector3(0.065f, 0.055f, 0.014f), Quaternion.identity, metal, 1f, true, RE4Kit.Side.None, 0.005f);
        RE4Kit.Loft(new[]
        {
            Ring(1.13f, 0.335f, 0.245f, 0.09f), Ring(1.27f, 0.32f, 0.225f, 0.06f), Ring(1.40f, 0.275f, 0.19f, 0.02f), Ring(1.49f, 0.18f, 0.145f), Ring(1.57f, 0.12f, 0.12f, 0f, 0.01f),
        }, cape, 0.45f, 70f);
        RE4Kit.Loft(new[] { Ring(1.50f, 0.135f, 0.125f, 0f, 0.01f), Ring(1.56f, 0.145f, 0.14f, 0.04f, 0.015f), Ring(1.62f, 0.125f, 0.125f, 0.03f, 0.02f) }, blanket, 0.4f, 70f);

        // Hood: the outside, then a black inside. In it, a scarf over the nose and the eyes.
        RE4Kit.Loft(new[]
        {
            HoodRing(-0.175f, 0.03f, 0.035f, 1.70f), HoodRing(-0.155f, 0.085f, 0.095f, 1.71f), HoodRing(-0.10f, 0.135f, 0.15f, 1.72f), HoodRing(-0.01f, 0.155f, 0.175f, 1.725f),
            HoodRing(0.07f, 0.15f, 0.178f, 1.725f), HoodRing(0.125f, 0.132f, 0.165f, 1.725f), HoodRing(0.13f, 0.12f, 0.152f, 1.725f),
        }, cape, 0.45f, 70f, false);
        RE4Kit.Blob(At(0f, 1.725f, 0.03f), new Vector3(0.25f, 0.32f, 0.17f), dark, 20);
        RE4Kit.Blob(At(0f, 1.655f, 0.062f), new Vector3(0.2f, 0.15f, 0.16f), blanket, 18, true, null, 0.4f);
        foreach (float side in new[] { -1f, 1f }) RE4Kit.Ball(At(side * 0.036f, 1.755f, 0.112f), 0.0115f, eye, 8, false, 0.7f);

        // Arms: the right one holds the lantern out, the left has hold of the pack's strap
        void Arm(Vector3 shoulder, Vector3 elbow, Vector3 wrist)
        {
            RE4Kit.Ball(shoulder, 0.085f, coat, 14);
            RE4Kit.Tube(shoulder, elbow, 0.08f, coat, 14, false, true, 0.062f, 0.4f);
            RE4Kit.Ball(elbow, 0.063f, coat, 14);
            RE4Kit.Tube(elbow, wrist, 0.062f, coat, 14, true, true, 0.068f, 0.4f);
            Vector3 along = (wrist - elbow).normalized;
            RE4Kit.Blob(wrist + along * 0.05f, new Vector3(0.075f, 0.085f, 0.13f), glove, 12, true, Quaternion.LookRotation(along));
        }
        Arm(At(0.235f, 1.40f, 0f), At(0.34f, 1.15f, 0.06f), At(0.36f, 1.17f, 0.32f));
        Arm(At(-0.235f, 1.40f, 0f), At(-0.33f, 1.13f, 0.09f), At(-0.185f, 1.22f, 0.25f));
        foreach (float side in new[] { -1f, 1f }) RE4Kit.Blob(At(side * 0.12f, 0.05f, 0.1f), new Vector3(0.12f, 0.11f, 0.34f), glove, 12);

        // Pack: body, lid, pockets, bedroll, rolled maps, a pan, and straps over the shoulders
        RE4Kit.Box(At(0f, 1.2f, -0.33f), new Vector3(0.48f, 0.6f, 0.27f), Quaternion.identity, leather, 0.6f, true, RE4Kit.Side.None, 0.03f);
        RE4Kit.Box(At(0f, 1.5f, -0.335f), new Vector3(0.51f, 0.07f, 0.31f), Quaternion.identity, leather, 0.6f, true, RE4Kit.Side.None, 0.025f);
        RE4Kit.Box(At(0f, 1.1f, -0.49f), new Vector3(0.32f, 0.28f, 0.08f), Quaternion.identity, leather, 0.6f, true, RE4Kit.Side.None, 0.02f);
        foreach (float side in new[] { -1f, 1f })
        {
            RE4Kit.Box(At(side * 0.275f, 1.08f, -0.33f), new Vector3(0.09f, 0.28f, 0.2f), Quaternion.identity, leather, 0.6f, true, RE4Kit.Side.None, 0.02f);
            RE4Kit.Box(At(side * 0.13f, 1.33f, -0.475f), new Vector3(0.035f, 0.36f, 0.016f), Quaternion.identity, strap, 1f, true);
            RE4Kit.Box(At(side * 0.13f, 1.27f, -0.486f), new Vector3(0.05f, 0.04f, 0.012f), Quaternion.identity, metal, 1f, true);
            RE4Kit.Pipe(0.017f, strap, 8, true, At(side * 0.15f, 1.48f, -0.2f), At(side * 0.16f, 1.535f, -0.07f), At(side * 0.17f, 1.51f, 0.09f), At(side * 0.18f, 1.38f, 0.205f),
                        At(side * 0.19f, 1.2f, 0.26f), At(side * 0.215f, 1.02f, 0.13f), At(side * 0.21f, 0.98f, -0.2f));
            RE4Kit.Tube(At(side * 0.2f - 0.018f, 1.62f, -0.335f), At(side * 0.2f + 0.018f, 1.62f, -0.335f), 0.098f, strap, 18);
        }
        RE4Kit.Tube(At(-0.36f, 1.62f, -0.335f), At(0.36f, 1.62f, -0.335f), 0.092f, blanket, 18, true, true, -1f, 0.4f);
        RE4Kit.Tube(At(-0.12f, 1.4f, -0.4f), At(-0.2f, 1.92f, -0.47f), 0.026f, paper, 10);
        RE4Kit.Tube(At(-0.05f, 1.4f, -0.41f), At(-0.06f, 1.86f, -0.49f), 0.022f, paper, 10);
        RE4Kit.Tube(At(0.1f, 1.4f, -0.4f), At(0.17f, 1.97f, -0.46f), 0.02f, leather, 10);
        RE4Kit.Lathe(At(-0.325f, 1.06f, -0.33f), Vector3.left, metal, 20, false, true, 1f, new Vector2(0f, 0f), new Vector2(0.095f, 0f), new Vector2(0.11f, 0.035f), new Vector2(0.1f, 0.035f), new Vector2(0.088f, 0.008f), new Vector2(0f, 0.008f));
        RE4Kit.Tube(At(-0.33f, 1.16f, -0.33f), At(-0.33f, 1.36f, -0.33f), 0.01f, metal, 6);

        // Lantern
        Vector3 f = Bench + Flame;
        Vector2 V(float r, float y) => new Vector2(r, y);
        RE4Kit.Lathe(f - Vector3.up * 0.095f, Vector3.up, metal, 16, false, true, 1f, V(0f, 0f), V(0.062f, 0f), V(0.066f, 0.012f), V(0.05f, 0.03f), V(0f, 0.03f));
        RE4Kit.Lathe(f + Vector3.up * 0.075f, Vector3.up, metal, 16, false, true, 1f, V(0f, 0f), V(0.066f, 0f), V(0.066f, 0.01f), V(0.03f, 0.05f), V(0.03f, 0.065f), V(0.012f, 0.075f), V(0f, 0.075f));
        for (int i = 0; i < 4; i++)
        {
            Vector3 o = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward * 0.054f;
            RE4Kit.Tube(f + o - Vector3.up * 0.07f, f + o + Vector3.up * 0.08f, 0.005f, metal, 6, false);
        }
        RE4Kit.Pipe(0.004f, metal, 6, true, f + new Vector3(-0.05f, 0.1f, 0f), f + new Vector3(-0.045f, 0.2f, 0f), f + new Vector3(0f, 0.245f, 0f), f + new Vector3(0.045f, 0.2f, 0f), f + new Vector3(0.05f, 0.1f, 0f));
        RE4Kit.Blob(f + Vector3.up * 0.002f, new Vector3(0.045f, 0.1f, 0.045f), flame, 12, false);

        var root = RE4Kit.Finish();
        root.name = "Body";
        root.SetParent(parent, false);
        root.localPosition = -Bench;

        var lit = new GameObject("Lantern");
        lit.transform.SetParent(root, false);
        lit.transform.localPosition = f;
        lantern = lit.AddComponent<Light>();
        lantern.type = LightType.Point;
        lantern.color = new Color(0.55f, 0.72f, 1f);
        lantern.range = 8f;
        lantern.shadows = LightShadows.None;
        haloMat = RE4Surfaces.Glow(RE4Surfaces.Halo(), new Color(0.35f, 0.55f, 1f, 0.5f));
        halo = Prims.Make(PrimitiveType.Quad, lit.transform, Vector3.zero, Vector3.one, haloMat, false).transform;
        RE4Surfaces.NoShadows(halo.GetComponent<Renderer>());
        return root;
    }
}
