"""
The player's body, from MakeHuman's base mesh and shape targets (released under CC0): blended into one man, then posed and
sized so that arms, hands and legs sit exactly on the skeleton the game animates (RE4BodyMesh, RE4ArmRig).

    python body.py FOLDER        makes body.npz from MakeHuman's data (needed once; the result is kept beside this file)

Everything here is in the game's axes: metres, x to the player's right, y up, z ahead. He stands in a T: arms out along x,
palms down, legs straight, soles at y = 0.
"""
import gzip
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
FILE = os.path.join(HERE, "body.npz")

UPPER, FORE, THIGH, SHIN, SOLE = 0.29, 0.27, 0.46, 0.46, 0.097

# Digit joints in the right hand's own space (wrist at 0, z to the fingertips, y out of the back, thumb at -x)
FINGERS = {                                      # knuckle x, y, z, yaw, lengths of the three bones
    "Index": (-0.0300, 0.0020, 0.0900, -6.0, 0.0430, 0.0255, 0.0195),
    "Middle": (-0.0095, 0.0045, 0.0945, -1.0, 0.0475, 0.0295, 0.0205),
    "Ring": (0.0110, 0.0030, 0.0895, 4.5, 0.0435, 0.0275, 0.0200),
    "Pinky": (0.0295, -0.0015, 0.0790, 11.0, 0.0345, 0.0205, 0.0180),
}
THUMB = dict(base=(-0.0180, -0.0090, 0.0180), mcp=(-0.0450, -0.0160, 0.0500), dir=(-0.46, -0.10, 0.88), len=(0.0330, 0.0250), up=(-0.62, 0.76, -0.10))
DIGITS = ("Thumb", "Index", "Middle", "Ring", "Pinky")


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def digit_joints(name):
    """The four joints of a digit of the right hand, and which way its nail faces."""
    if name == "Thumb":
        d = unit(THUMB["dir"])
        b, m = np.array(THUMB["base"]), np.array(THUMB["mcp"])
        return np.array([b, m, m + d * THUMB["len"][0], m + d * sum(THUMB["len"])]), unit(THUMB["up"])
    x, y, z, yaw, *l = FINGERS[name]
    a = np.radians(yaw)
    d = np.array([np.sin(a), 0, np.cos(a)])
    p = [np.array([x, y, z])]
    for k in l:
        p.append(p[-1] + d * k)
    return np.array(p), np.array([0.0, 1.0, 0.0])


def frame(d, up):
    """Columns: side, up, along."""
    z = unit(d)
    y = np.asarray(up, float)
    y = unit(y - z * (y @ z))
    return np.stack([np.cross(y, z), y, z], 1)


# ---------------------------------------------------------------------------------------------- MakeHuman's files

SHAPE = {                                         # what makes him him
    "macrodetails/caucasian-male-young": 1.0,
    "macrodetails/universal-male-young-averagemuscle-averageweight": 0.45,
    "macrodetails/universal-male-young-maxmuscle-averageweight": 0.55,
    "macrodetails/proportions/male-young-averagemuscle-averageweight-idealproportions": 0.35,
    "head/head-rectangular": 0.45, "head/head-age-incr": 0.42, "head/head-fat-decr": 0.35,
    "chin/chin-width-incr": 0.35, "chin/chin-prominent-incr": 0.25, "chin/chin-cleft-incr": 0.25, "chin/chin-bones-incr": 0.40,
    "nose/nose-hump-incr": 0.45, "nose/nose-width1-incr": 0.25, "nose/nose-point-down": 0.15, "nose/nose-scale-vert-incr": 0.15, "nose/nose-width3-decr": 0.10,
    "eyebrows/eyebrows-trans-down": 0.40, "eyebrows/eyebrows-trans-forward": 0.35, "eyebrows/eyebrows-angle-down": 0.15,
    "mouth/mouth-scale-horiz-incr": 0.20, "mouth/mouth-upperlip-height-decr": 0.30, "mouth/mouth-lowerlip-height-decr": 0.15,
    "cheek/l-cheek-bones-incr": 0.40, "cheek/r-cheek-bones-incr": 0.40, "cheek/l-cheek-volume-decr": 0.30, "cheek/r-cheek-volume-decr": 0.30,
    "eyes/l-eye-height2-decr": 0.25, "eyes/r-eye-height2-decr": 0.25, "eyes/l-eye-scale-decr": 0.12, "eyes/r-eye-scale-decr": 0.12,
    "ears/l-ear-wing-decr": 0.25, "ears/r-ear-wing-decr": 0.25,
    "neck/neck-scale-horiz-incr": 0.15,
    "hands/l-hand-fingers-diameter-incr": 0.55, "hands/r-hand-fingers-diameter-incr": 0.55,
}


def read(folder):
    """Base mesh, shaped: points (decimetres, MakeHuman's axes), faces, uvs, groups, joints and Mixamo weights."""
    v, vt, f, ft, g, now = [], [], [], [], [], ""
    for line in open(os.path.join(folder, "3dobjs", "base.obj")):
        p = line.split()
        if not p:
            continue
        if p[0] == "v":
            v.append([float(a) for a in p[1:4]])
        elif p[0] == "vt":
            vt.append([float(a) for a in p[1:3]])
        elif p[0] == "g":
            now = p[1]
        elif p[0] == "f":
            c = [q.split("/") for q in p[1:]]
            c += [c[2]] * (4 - len(c))
            f.append([int(q[0]) - 1 for q in c])
            ft.append([int(q[1]) - 1 for q in c])
            g.append(now)
    v = np.array(v)
    for name, k in SHAPE.items():
        with gzip.open(os.path.join(folder, "targets", name + ".target.gz"), "rt") as s:
            for line in s:
                if line[0] in "#\n":
                    continue
                i, x, y, z = line.split()
                v[int(i)] += k * np.array([float(x), float(y), float(z)])
    groups = json.load(open(os.path.join(folder, "mesh_metadata", "basemesh_vertex_groups.json")))
    rig = json.load(open(os.path.join(folder, "rigs", "standard", "rig.mixamo.json")))["bones"]
    w = json.load(open(os.path.join(folder, "rigs", "standard", "weights.mixamo.json")))["weights"]

    def spot(e):
        if e["strategy"] == "CUBE":
            a, b = groups[e["cube_name"]][0]
            return v[a:b + 1].mean(0)
        return v[e["vertex_indices"]].mean(0)

    bones = list(rig)
    joints = np.array([[spot(rig[b]["head"]), spot(rig[b]["tail"])] for b in bones])
    weight = np.zeros((len(v), len(bones)), np.float32)
    for j, b in enumerate(bones):
        for i, x in w.get(b, []):
            weight[int(i), j] = x
    return v, np.array(vt), np.array(f), np.array(ft), np.array(g), [b.split(":")[1] for b in bones], [rig[b]["parent"].split(":")[-1] for b in bones], joints, weight


def painted(folder, what, vt, f, ft, n):
    """How much each point is part of something MakeHuman has a mask picture of: fingernails, lips, ears."""
    from PIL import Image

    im = np.asarray(Image.open(os.path.join(folder, "textures", f"mpfb_{what}.jpg")).convert("L"), np.float32) / 255
    h, w = im.shape
    got = np.zeros(n)
    u = vt[ft]
    x = np.clip((u[..., 0] * w).astype(int), 0, w - 1)
    y = np.clip(((1 - u[..., 1]) * h).astype(int), 0, h - 1)
    np.maximum.at(got, f, im[y, x])
    return got


def normals(v, f):
    n = np.zeros_like(v)
    c = np.cross(v[f[:, 2]] - v[f[:, 0]], v[f[:, 3]] - v[f[:, 1]])
    for k in range(4):
        np.add.at(n, f[:, k], c)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def fit(folder):
    v, vt, f, ft, g, bones, parents, J, W = read(folder)
    flip = np.array([-1.0, 1.0, 1.0])                                      # he faces +z in both; his right is +x in the game
    v, J = v * flip, J * flip
    ix = {b: i for i, b in enumerate(bones)}
    head = lambda b: J[ix[b], 0]
    tail = lambda b: J[ix[b], 1]
    leg = np.mean([np.linalg.norm(head(s + "UpLeg") - head(s + "Leg")) + np.linalg.norm(head(s + "Leg") - head(s + "Foot")) for s in ("Left", "Right")])
    s = (THIGH + SHIN) / leg
    ground = SOLE + THIGH + SHIN
    hip = (head("LeftUpLeg") + head("RightUpLeg")) / 2
    move = np.array([0, ground, 0]) - s * hip * [0, 1, 1]
    up = 0.96 * s                                                          # the game's legs are long: a little less body above them keeps him a man of 1.83 m
    raise_ = np.array([0, ground, 0]) - up * hip * [0, 1, 1]
    skin = np.unique(f[g == "body"])
    nail, lips, ears = (painted(folder, k, vt, f, ft, len(v)) for k in ("fingernails", "lips", "ears"))
    outer = np.zeros(len(v), bool)
    outer[skin] = True
    lips, ears = lips * outer, ears * outer
    N = -normals(v, f)                                                      # outward: the game's axes are left-handed
    # A transform for every bone: source frame, target frame, scale along and across
    A, B = {}, {}
    where = {b: up * J[ix[b]] + raise_ for b in bones}                        # joints in the end

    def put(b, src, ref, dst, dref, across=s):
        d0, d1 = src[1] - src[0], dst[1] - dst[0]
        F0, F1 = frame(d0, ref), frame(d1, dref)
        M = F1 @ np.diag([across, across, np.linalg.norm(d1) / np.linalg.norm(d0)]) @ F0.T
        A[b], B[b] = M, dst[0] - M @ src[0]
        where[b] = np.array(dst)

    for b in bones:
        A[b], B[b] = np.eye(3) * up, raise_
    twist = {}
    for side, m in (("Right", 1.0), ("Left", -1.0)):
        flipx = np.array([m, 1, 1])
        ahead = np.array([0, 0, 1.0])
        # legs, straight down
        h, k, a = head(side + "UpLeg"), head(side + "Leg"), head(side + "Foot")
        H = up * h + raise_
        K, F = H - [0, THIGH, 0], H - [0, THIGH + SHIN, 0]
        put(side + "UpLeg", (h, k), ahead, (H, K), ahead)
        put(side + "Leg", (k, a), ahead, (K, F), ahead)
        for b in ("Foot", "ToeBase"):
            A[side + b], B[side + b] = np.eye(3) * s, F - s * a
            where[side + b] = s * J[ix[side + b]] + F - s * a
        # arms, straight out
        p, e, w = head(side + "Arm"), head(side + "ForeArm"), head(side + "Hand")
        P = up * p + raise_
        out = np.array([m, 0, 0])
        E, H = P + out * UPPER, P + out * (UPPER + FORE)
        put(side + "Arm", (p, e), ahead, (P, E), ahead)
        put(side + "ForeArm", (e, w), ahead, (E, H), ahead)
        # hand: its own space, then out along the arm (thumb ahead, back up)
        R = np.array([[0, 0, 1.0], [0, 1.0, 0], [-1.0, 0, 0]])

        def out_(q):
            return (R @ np.asarray(q, float)) * flipx

        idx, mid, ring, little = (head(side + "Hand" + d + "1") for d in ("Index", "Middle", "Ring", "Pinky"))
        back = np.cross(idx - little, mid - w) * m
        jm = digit_joints("Middle")[0][0]
        hs = 0.5 * (s + np.linalg.norm(jm) / np.linalg.norm(mid - w))
        put(side + "Hand", (w, mid), back, (H, H + out_(jm)), [0, 1, 0], hs)
        # how far the wrist is turned against the forearm, to be shared out along it
        b1 = A[side + "ForeArm"] @ unit(back)
        b1 -= out * (b1 @ out)
        b1 = unit(b1)
        twist[side] = np.degrees(np.arctan2(np.cross(b1, [0, 1, 0]) @ out, b1[1])), E, out
        for d in DIGITS:
            q, face = digit_joints(d)
            q = np.array([H + out_(x) for x in q])
            q[3] += unit(q[3] - q[2]) * 0.008                                # the bone ends inside the fingertip
            face = out_(face)
            js = [head(f"{side}Hand{d}{i}") for i in (1, 2, 3)] + [tail(f"{side}Hand{d}3")]
            tip = f"{side}Hand{d}3"
            mine = np.where((nail > 0.5) & (W[:, ix[tip]] > 0.5))[0]
            nn = unit(N[mine].mean(0))
            print(side, d, len(mine), "nail points; lengths", [round(float(np.linalg.norm(js[i + 1] - js[i])) * s * 1000, 1) for i in range(3)], "->", [round(float(np.linalg.norm(q[i + 1] - q[i])) * 1000, 1) for i in range(3)])
            for i in range(3):
                put(f"{side}Hand{d}{i + 1}", (js[i], js[i + 1]), nn, (q[i], q[i + 1]), face, hs * (0.97 if d != "Thumb" else 1.0))
    print("scale", round(s, 4), "twist", {k: round(float(t[0]), 1) for k, t in twist.items()})
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    out = np.zeros_like(v)
    for b, i in ix.items():
        on = W[:, i] > 0
        q = v[on] @ A[b].T + B[b]
        if b.endswith("ForeArm"):
            ang, E, d = twist[b[:-7]]
            t = np.clip(((q - E) @ d) / FORE, 0, 1)
            a = np.radians(ang) * t
            r = q - E
            q = E + r * np.cos(a)[:, None] + np.cross(d, r) * np.sin(a)[:, None] + d * ((r @ d) * (1 - np.cos(a)))[:, None]
        out[on] += W[on, i, None] * q
    none = W.sum(1) < 0.5
    out[none] = v[none] * up + raise_
    print("height", round(float(out[skin][:, 1].max()), 3), "lowest", round(float(out[skin][:, 1].min()), 3), "wrist", where["RightHand"][0].round(3))
    keep = np.array([k == "body" or k in ("helper-l-eye", "helper-r-eye", "helper-tights") or "eyelashes" in k for k in g])
    return dict(v=out.astype(np.float32), vt=vt.astype(np.float32), f=f[keep].astype(np.int32), ft=ft[keep].astype(np.int32), g=np.array([4 if "lashes" in k else {"b": 0, "t": 1, "l": 2, "r": 3}[k[0] if k == "body" else k[7]] for k in g[keep]], np.int8),
                bones=np.array(bones), parents=np.array(parents), joints=np.array([where[b] for b in bones], np.float32), w=W.astype(np.float16), nail=nail.astype(np.float16), lips=lips.astype(np.float16), ears=ears.astype(np.float16))


def load():
    d = np.load(FILE)
    return {k: d[k] for k in d.files}


if __name__ == "__main__":
    np.savez_compressed(FILE, **fit(sys.argv[1]))
    print(os.path.getsize(FILE) // 1024, "KB")
