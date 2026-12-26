using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// You, inside the suit: the Blender player (Player.fbx, <see cref="RE4Models"/>) hung on the figure's joints and cut up by
/// limb, since the suit covers you a limb at a time. Without the file the clothes are the hulls BuildClothes makes.
/// </summary>
public partial class RE4SuitFigure
{
    SkinnedMeshRenderer[] wearer;                                        // by limb, then the body

    static Mesh[] wear;                                         // the same for every figure
    static Material[][] wearLooks;

    // The figure's joints, in this order: hips, chest, head, then left and right shoulder, elbow, hand, thigh, knee, foot
    const int Joints = 15, JShoulder = 3, JElbow = 5, JHand = 7, JThigh = 9, JKnee = 11, JFoot = 13;

    bool BuildWearer()
    {
        if (wearer != null) return true;
        if (wear == null) CutWearer();
        if (wear.Length == 0) return false;
        var bones = new Transform[Joints];
        bones[0] = hips; bones[1] = chest; bones[2] = head;
        for (int i = 0; i < 2; i++)
        {
            bones[JShoulder + i] = shoulder[i]; bones[JElbow + i] = elbow[i]; bones[JHand + i] = hand[i];
            bones[JThigh + i] = thigh[i]; bones[JKnee + i] = knee[i]; bones[JFoot + i] = foot[i];
        }
        wearer = new SkinnedMeshRenderer[wear.Length];
        for (int i = 0; i < wear.Length; i++)
        {
            wearer[i] = RigParts.Skin(transform, wear[i], wearLooks[i], bones);
            wearer[i].rootBone = hips;
        }
        Refresh();
        return true;
    }

    /// <summary>Makes the six pieces, on the figure's joints. None if there's no model.</summary>
    static void CutWearer()
    {
        wear = new Mesh[0];
        var skins = RE4Models.Skins("Player");
        if (skins == null) return;

        // ---- where the model has the figure's joints: it stands with its arms out, the figure's hang; and it's built a little differently
        // (a skin may only know the bones that move it: the head has no feet)
        Vector3 At(string bone)
        {
            foreach (var s in skins) { int i = s.Bone(bone); if (i >= 0) return s.joints[i]; }
            Debug.LogWarning($"Model 'Player' has no bone '{bone}'. Using the plain clothes in the suit.");
            return Vector3.zero;
        }
        var rest = new Matrix4x4[Joints];
        Vector3 up = At("RightUpLeg"), sh = At("RightArm");
        rest[0] = Matrix4x4.Translate(V(0f, up.y + 0.04f, 0f));
        rest[1] = Matrix4x4.Translate(V(0f, sh.y - 0.27f, sh.z));
        rest[2] = Matrix4x4.Translate(V(0f, sh.y + 0.15f, sh.z + 0.012f));
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "Left" : "Right";
            Vector3 a = At(side + "Arm"), e = At(side + "ForeArm"), w = At(side + "Hand"), h = At(side + "UpLeg"), k = At(side + "Leg"), f = At(side + "Foot");
            if (w == Vector3.zero || f == Vector3.zero) return;
            var turn = Quaternion.Euler(0f, 0f, i == 0 ? -90f : 90f);
            // (a joint's own lengths are the figure's: 0.30 and 0.27 down the arm, 0.45 and 0.43 down the leg)
            rest[JShoulder + i] = Matrix4x4.TRS(a, turn, V(1f, (e - a).magnitude / 0.30f, 1f));
            rest[JElbow + i] = Matrix4x4.TRS(e, turn, V(1f, (w - e).magnitude / 0.27f, 1f));
            rest[JHand + i] = Matrix4x4.TRS(w, turn, Vector3.one);
            rest[JThigh + i] = Matrix4x4.TRS(h, Quaternion.identity, V(1f, (k - h).magnitude / 0.45f, 1f));
            rest[JKnee + i] = Matrix4x4.TRS(k, Quaternion.identity, V(1f, (f - k).magnitude / 0.43f, 1f));
            rest[JFoot + i] = Matrix4x4.Translate(V(f.x, 0.08f, f.z));
        }
        var binds = Array.ConvertAll(rest, m => m.inverse);

        // ---- pieces
        var made = new Piece[Body + 1];
        for (int i = 0; i < made.Length; i++) made[i] = new Piece();
        foreach (var s in skins)
        {
            var map = Array.ConvertAll(s.bones, JointsOf);
            var bend = Relaxed(s);
            var w = new BoneWeight[s.v.Length];
            var share = new float[s.v.Length * made.Length];    // how much of a corner belongs to each piece
            var sum = new float[Joints];
            for (int i = 0; i < w.Length; i++)
            {
                Array.Clear(sum, 0, Joints);
                var b = s.w[i];
                Vector3 v = Vector3.zero, n = Vector3.zero, t = Vector3.zero;
                void Bone(int bone, float k)
                {
                    if (k <= 0f) return;
                    var (first, second, part) = map[bone];
                    sum[first] += k * part;
                    if (part < 1f) sum[second] += k * (1f - part);
                    share[i * made.Length + PieceOf(s.bones[bone])] += k;
                    if (!bend[bone].HasValue) { v += s.v[i] * k; n += s.n[i] * k; t += (Vector3)s.tan[i] * k; return; }
                    var m = bend[bone].Value;
                    v += m.MultiplyPoint3x4(s.v[i]) * k; n += m.MultiplyVector(s.n[i]) * k; t += m.MultiplyVector(s.tan[i]) * k;
                }
                Bone(b.boneIndex0, b.weight0); Bone(b.boneIndex1, b.weight1); Bone(b.boneIndex2, b.weight2); Bone(b.boneIndex3, b.weight3);
                s.v[i] = v; s.n[i] = n.normalized; t = t.normalized;
                s.tan[i] = new Vector4(t.x, t.y, t.z, s.tan[i].w);
                w[i] = Heaviest(sum);
            }
            bool head = s.name == "Player_Head";                // (the collar goes with the jacket, though the neck moves it)
            foreach (var p in made) p.Begin(s.v.Length);
            for (int i = 0; i < s.tri.Length; i += 3)
            {
                int a = s.tri[i], b = s.tri[i + 1], c = s.tri[i + 2], best = 0;
                float most = -1f, body = 0f;
                for (int k = 0; k < made.Length; k++)
                {
                    float of = share[a * made.Length + k] + share[b * made.Length + k] + share[c * made.Length + k];
                    if (of > most) { most = of; best = k; }
                    if (k == Body) body = of;
                }
                if (best == HeadLimb && !head) best = Body;
                made[best].Add(s, w, a, b, c);
                // The body keeps a stump of each limb, for when the suit has the rest of it
                if (best < HeadLimb && body > 0.45f) made[Body].Add(s, w, a, b, c);
            }
            foreach (var p in made) p.End(s.look);
        }
        wear = Array.ConvertAll(made, p => p.Finish(binds));
        wearLooks = Array.ConvertAll(made, p => p.looks.ToArray());
    }

    sealed class Piece
    {
        public readonly List<Material> looks = new List<Material>();
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector4> tan = new List<Vector4>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<BoneWeight> w = new List<BoneWeight>();
        readonly List<List<int>> tris = new List<List<int>>();
        int[] mine;                                             // where each corner of the skin being cut has gone, plus 1
        List<int> now;

        public void Begin(int corners) { mine = new int[corners]; now = new List<int>(); }

        public void Add(RE4Models.Skin s, BoneWeight[] weights, int a, int b, int c)
        {
            now.Add(Corner(a)); now.Add(Corner(b)); now.Add(Corner(c));
            int Corner(int i)
            {
                if (mine[i] > 0) return mine[i] - 1;
                v.Add(s.v[i]); n.Add(s.n[i]); tan.Add(s.tan[i]); uv.Add(s.uv[i]); w.Add(weights[i]);
                mine[i] = v.Count;
                return v.Count - 1;
            }
        }

        public void End(Material look) { if (now.Count > 0) { tris.Add(now); looks.Add(look); } }

        public Mesh Finish(Matrix4x4[] binds)
        {
            var mesh = new Mesh { name = "Wearer", indexFormat = RE4Models.Format(v.Count), subMeshCount = tris.Count };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTangents(tan); mesh.SetUVs(0, uv);
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.boneWeights = w.ToArray();
            mesh.bindposes = binds;
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static int SideOf(string bone) => bone.StartsWith("Right") ? 1 : 0;

    static int PieceOf(string bone) =>
        bone == "Neck" || bone == "Head" ? HeadLimb :
        bone.EndsWith("Leg") || bone.Contains("Foot") || bone.Contains("Toe") ? Legs + SideOf(bone) :
        bone.EndsWith("Arm") || bone.Contains("Hand") ? Arms + SideOf(bone) : Body;

    /// <summary>Which joint of the figure a bone goes with, or which two and how much with the first.</summary>
    static (int, int, float) JointsOf(string bone)
    {
        int i = SideOf(bone);
        switch (bone)
        {
            case "Hips": return (0, 0, 1f);
            case "Spine": return (0, 1, 0.6f);
            case "Spine1": return (1, 0, 0.85f);
            case "Neck": return (2, 1, 0.5f);
            case "Head": return (2, 2, 1f);
        }
        int j = bone.EndsWith("ForeArm") ? JElbow : bone.EndsWith("Arm") ? JShoulder : bone.Contains("Hand") ? JHand :
                bone.EndsWith("UpLeg") ? JThigh : bone.EndsWith("Leg") ? JKnee : bone.Contains("Foot") || bone.Contains("Toe") ? JFoot : -1;
        return j < 0 ? (1, 1, 1f) : (j + i, j + i, 1f);
    }

    /// <summary>How each finger bone moves to bring the flat hands to rest, in the model's space; null for the other bones.</summary>
    static Matrix4x4?[] Relaxed(RE4Models.Skin s)
    {
        var bend = new Matrix4x4?[s.bones.Length];
        string[] digits = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        var pos = new Vector3[4];
        var rot = new Quaternion[3];
        for (int side = 0; side < 2; side++)
        {
            string name = side == 0 ? "LeftHand" : "RightHand";
            int hand = s.Bone(name);
            if (hand < 0) continue;
            // The game's hands: fingers along z, the back of it up, thumb at -x of the right one
            var there = Matrix4x4.TRS(s.joints[hand], Quaternion.Euler(0f, side == 0 ? -90f : 90f, 0f), Vector3.one);
            for (int d = 0; d < 5; d++)
            {
                HandPose.Bones(d, HandPose.Relaxed.v, d * 5, pos, rot);
                var digit = RE4BodyMesh.Digits[d];
                for (int k = 0; k < 3; k++)
                {
                    int bone = s.Bone(name + digits[d] + (k + 1));
                    if (bone < 0) continue;
                    Vector3 p = pos[k], was = digit.P[k];
                    Quaternion q = rot[k], turned = digit.R[k];
                    if (side == 0) { p = RE4BodyMesh.Mirror(p); was = RE4BodyMesh.Mirror(was); q = RE4BodyMesh.Mirror(q); turned = RE4BodyMesh.Mirror(turned); }
                    bend[bone] = there * Matrix4x4.TRS(p, q, Vector3.one) * Matrix4x4.TRS(was, turned, Vector3.one).inverse * there.inverse;
                }
            }
        }
        return bend;
    }

    static BoneWeight Heaviest(float[] sum)
    {
        int Next() { int best = 0; for (int i = 1; i < sum.Length; i++) if (sum[i] > sum[best]) best = i; return best; }
        var w = new BoneWeight();
        w.boneIndex0 = Next(); w.weight0 = sum[w.boneIndex0]; sum[w.boneIndex0] = 0f;
        w.boneIndex1 = Next(); w.weight1 = sum[w.boneIndex1]; sum[w.boneIndex1] = 0f;
        w.boneIndex2 = Next(); w.weight2 = sum[w.boneIndex2]; sum[w.boneIndex2] = 0f;
        w.boneIndex3 = Next(); w.weight3 = sum[w.boneIndex3];
        float all = w.weight0 + w.weight1 + w.weight2 + w.weight3;
        w.weight0 /= all; w.weight1 /= all; w.weight2 /= all; w.weight3 /= all;
        return w;
    }
}
