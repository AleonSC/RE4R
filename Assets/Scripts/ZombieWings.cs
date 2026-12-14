using UnityEngine;

/// <summary>
/// Bat wings grown out of a flier zombie's arms (RE4Target.flier). Three long finger bones sprout from each hand,
/// and a leathery membrane is stretched every frame between the arm, the fingers and the flank, so the wing
/// moves with the arm animation (ZombieBody flaps the arms). Fingers fan open in flight, half-fold in the dive
/// and tuck back along the forearm when grounded or dead. No colliders: shoot the body.
/// </summary>
[DefaultExecutionOrder(100)] // after ZombieBody has posed the bones
public class ZombieWings : MonoBehaviour
{
    // membrane vertices, per wing
    const int S = 0, E = 1, Wr = 2, K1 = 3, F1 = 4, K2 = 5, F2 = 6, K3 = 7, F3 = 8, M12 = 9, M23 = 10, M3B = 11, B = 12, R = 13, NV = 14;
    static readonly int[] Tris =
    {
        Wr, K1, K2,  K1, F1, M12,  K1, M12, K2,  K2, M12, F2,
        Wr, K2, K3,  K2, F2, M23,  K2, M23, K3,  K3, M23, F3,
        Wr, K3, M3B, K3, F3, M3B,  Wr, M3B, B,   Wr, B, E,
        E, B, R,     E, R, S,
    };
    // Flat layout of a spread right wing (x out, y forward): used for UVs and to keep every triangle's winding consistent.
    static readonly Vector2[] Layout =
    {
        new Vector2(0.1f, 0f), new Vector2(0.45f, 0.1f), new Vector2(0.75f, 0.05f), new Vector2(0.95f, 0f), new Vector2(1.35f, -0.15f),
        new Vector2(0.9f, -0.12f), new Vector2(1.15f, -0.55f), new Vector2(0.8f, -0.2f), new Vector2(0.85f, -0.8f),
        new Vector2(1.15f, -0.3f), new Vector2(0.95f, -0.6f), new Vector2(0.55f, -0.65f), new Vector2(0.12f, -0.6f), new Vector2(0.12f, -0.25f),
    };
    static readonly float[] FingerLen = { 0.62f, 0.56f, 0.48f };
    static readonly float[] SpreadAng = { 18f, 52f, 92f };   // degrees from the hand's axis toward its back (-Z)
    static readonly float[] FoldAng = { 158f, 164f, 170f };  // tucked back along the forearm
    static readonly float[] Sides = { 1f, -1f };             // A (right, +x) then B

    RE4Target target;
    ZombieRig rig;
    readonly Transform[,] knuckle = new Transform[2, 3], mid = new Transform[2, 3], tip = new Transform[2, 3];
    Mesh mesh;
    MeshRenderer rend;
    Vector3[] verts;
    readonly Vector3[] p = new Vector3[NV];
    float spread, sweep, deadT;
    static Material membraneMat, fingerMat, eyeMat, haloMat;
    /// <summary>Fliers' eye colour: an eerie cyan that reads in the dark and doesn't clash with the orange/red/yellow telegraphs.</summary>
    public static readonly Color EyeColor = new Color(0.45f, 1f, 0.95f);
    readonly System.Collections.Generic.List<Transform> halos = new System.Collections.Generic.List<Transform>(), eyeCaps = new System.Collections.Generic.List<Transform>();

    public void Init(RE4Target owner, ZombieRig bones)
    {
        target = owner;
        rig = bones;
        if (!membraneMat)
        {
            var skin = ZombieBuilder.SkinMaterial;
            membraneMat = new Material(skin) { color = skin.color * new Color(0.55f, 0.36f, 0.34f, 1f) };
            fingerMat = new Material(skin) { color = skin.color * new Color(0.72f, 0.6f, 0.56f, 1f) };
            eyeMat = Prims.Unlit(EyeColor); // full bright whatever the lighting
            haloMat = Prims.Unlit(new Color(EyeColor.r, EyeColor.g, EyeColor.b, 0.85f));
            haloMat.mainTexture = GlowTexture();
        }

        // glowing eyes: an unlit cap over each eyeball and a soft camera-facing halo that stays visible far off in the dark
        foreach (var eye in rig.eyes)
        {
            eyeCaps.Add(Prims.Make(PrimitiveType.Sphere, eye, new Vector3(0f, 0f, 0.004f), Vector3.one * 0.031f, eyeMat, false).transform);
            var h = Prims.Make(PrimitiveType.Quad, eye, new Vector3(0f, 0f, 0.02f), Vector3.one * 0.12f, haloMat, false).transform;
            var r = h.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            halos.Add(h);
        }

        // finger bones: two tapering segments each, a hooked claw at the wrist
        for (int w = 0; w < 2; w++)
        {
            float s = Sides[w];
            var hand = w == 0 ? rig.handA : rig.handB;
            for (int i = 0; i < 3; i++)
            {
                float L = FingerLen[i], l1 = L * 0.55f, l2 = L * 0.45f;
                var k = new GameObject("WingFinger").transform;
                k.SetParent(hand, false);
                k.localPosition = new Vector3(s * (0.012f - i * 0.012f), -0.06f, -0.01f);
                Prims.Make(PrimitiveType.Capsule, k, new Vector3(0f, -l1 * 0.5f, 0f), new Vector3(0.024f, l1 * 0.5f, 0.024f), fingerMat, false);
                var m = new GameObject("WingJoint").transform;
                m.SetParent(k, false);
                m.localPosition = new Vector3(0f, -l1, 0f);
                Prims.Make(PrimitiveType.Capsule, m, new Vector3(0f, -l2 * 0.5f, 0f), new Vector3(0.015f, l2 * 0.5f, 0.015f), fingerMat, false);
                var t = new GameObject("WingTip").transform;
                t.SetParent(m, false);
                t.localPosition = new Vector3(0f, -l2, 0f);
                knuckle[w, i] = k; mid[w, i] = m; tip[w, i] = t;
            }
            Prims.Make(PrimitiveType.Capsule, hand, new Vector3(s * 0.035f, -0.03f, 0.03f), new Vector3(0.018f, 0.04f, 0.018f), fingerMat, false,
                       Quaternion.Euler(-50f, 0f, s * 35f)); // thumb claw
        }

        // membrane: one mesh for both wings, each triangle twice (front and back faces)
        var go = new GameObject("WingMembrane");
        go.transform.SetParent(transform, false);
        rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = membraneMat;
        mesh = new Mesh { name = "WingMembrane" };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;

        verts = new Vector3[NV * 4];
        var uv = new Vector2[NV * 4];
        var tri = new int[Tris.Length * 4];
        int n = 0;
        for (int w = 0; w < 2; w++)
        {
            for (int face = 0; face < 2; face++)
            {
                int vb = (w * 2 + face) * NV;
                for (int v = 0; v < NV; v++) uv[vb + v] = Layout[v] * 0.6f + new Vector2(0.15f, 0.55f);
                for (int t = 0; t < Tris.Length; t += 3)
                {
                    int a = Tris[t], b = Tris[t + 1], c = Tris[t + 2];
                    Vector2 la = Layout[a], lb = Layout[b], lc = Layout[c];
                    float area = (lb.x - la.x) * (lc.y - la.y) - (lc.x - la.x) * (lb.y - la.y);
                    bool flip = (area < 0f) ^ (Sides[w] < 0f) ^ (face == 1);
                    tri[n++] = vb + a; tri[n++] = vb + (flip ? c : b); tri[n++] = vb + (flip ? b : c);
                }
            }
        }
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.triangles = tri;
        mesh.bounds = new Bounds(new Vector3(0f, 1.3f, 0f), Vector3.one * 5f);
    }

    void LateUpdate()
    {
        if (!target) return;
        float dt = Time.deltaTime;
        if (target.IsAlive) deadT = 0f;
        else if ((deadT += dt) > 5f) return; // the corpse has settled

        // eye halos face the camera and grow with distance so they stay a visible spark
        var cam = Camera.main;
        bool lit = target.IsAlive;
        foreach (var c in eyeCaps)
            if (c.gameObject.activeSelf != lit) c.gameObject.SetActive(lit);
        foreach (var h in halos)
        {
            if (h.gameObject.activeSelf != lit) h.gameObject.SetActive(lit);
            if (!lit || !cam) continue;
            float d = Vector3.Distance(cam.transform.position, h.position);
            h.rotation = cam.transform.rotation;
            float size = Mathf.Clamp(0.08f + d * 0.008f, 0.08f, 0.45f);
            Vector3 ps = h.parent.lossyScale;
            h.localScale = new Vector3(size / ps.x, size / ps.y, size / ps.z);
        }

        var st = target.CurrentState;
        bool open = target.IsAlive && (target.IsFlying || target.IsDiving || (st == RE4Target.State.Windup && target.flier && !target.Grounded));
        spread = Mathf.MoveTowards(spread, open ? 1f : 0f, dt * 2.2f);
        sweep = Mathf.MoveTowards(sweep, target.IsDiving ? 1f : 0f, dt * 3f);
        float sp = Mathf.SmoothStep(0f, 1f, spread) * (1f - 0.45f * sweep);
        float flex = Mathf.Sin(Time.time * 6.5f + 1.2f); // a little trailing ripple in the fingers

        for (int w = 0; w < 2; w++)
        {
            float s = Sides[w];
            for (int i = 0; i < 3; i++)
            {
                float a = Mathf.Lerp(FoldAng[i], SpreadAng[i], sp);
                knuckle[w, i].localRotation = Quaternion.Euler(a, 0f, s * (i - 1) * 3f * (1f - sp));
                mid[w, i].localRotation = Quaternion.Euler(sp * (6f + i * 4f + flex * 4f), 0f, 0f);
            }
        }

        if (!rend.isVisible && Time.frameCount % 6 != 0) return;

        var root = transform;
        for (int w = 0; w < 2; w++)
        {
            float s = Sides[w];
            Transform sh = w == 0 ? rig.shA : rig.shB, el = w == 0 ? rig.elA : rig.elB, hand = w == 0 ? rig.handA : rig.handB;
            Transform hip = w == 0 ? rig.hipA : rig.hipB;
            p[S] = sh.position;
            p[E] = el.position;
            p[Wr] = hand.position;
            p[K1] = mid[w, 0].position; p[F1] = tip[w, 0].position;
            p[K2] = mid[w, 1].position; p[F2] = tip[w, 1].position;
            p[K3] = mid[w, 2].position; p[F3] = tip[w, 2].position;
            p[R] = rig.spine.TransformPoint(new Vector3(s * 0.15f, 0.4f, -0.05f));
            Vector3 waist = rig.spine.TransformPoint(new Vector3(s * 0.15f, 0.08f, -0.06f));
            Vector3 thigh = hip.TransformPoint(new Vector3(s * 0.03f, -0.24f, -0.04f));
            p[B] = Vector3.Lerp(Vector3.Lerp(waist, p[R], 0.5f), thigh, sp); // tucked up the flank when folded
            // scalloped trailing edge between the finger tips
            float scal = 0.1f + 0.12f * sp;
            p[M12] = Scallop(p[F1], p[F2], p[Wr], scal);
            p[M23] = Scallop(p[F2], p[F3], p[Wr], scal);
            p[M3B] = Scallop(p[F3], p[B], p[E], scal);

            for (int face = 0; face < 2; face++)
            {
                int vb = (w * 2 + face) * NV;
                for (int v = 0; v < NV; v++) verts[vb + v] = root.InverseTransformPoint(p[v]);
            }
        }
        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    /// <summary>Soft round falloff for the eye halos.</summary>
    static Texture2D GlowTexture()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = new Vector2(x - n * 0.5f + 0.5f, y - n * 0.5f + 0.5f).magnitude / (n * 0.5f);
                float a = Mathf.Clamp01(1f - r);
                px[y * n + x] = new Color(1f, 1f, 1f, a * a * a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Vector3 Scallop(Vector3 a, Vector3 b, Vector3 toward, float k)
    {
        Vector3 m = (a + b) * 0.5f;
        return m + (toward - m) * k;
    }
}
