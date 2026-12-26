"""What else he wears and shows: boots, gloves, hands. Modelled for the right side in the game's axes; the left is the mirror image."""
import sdf
from clothes import *
from kit import _apply, _object

WY, WZ = JOINT["RightHand"][0][1], JOINT["RightHand"][0][2]


# ---------------------------------------------------------------------------------------------- seams

def seam(o, name, d, s, on):
    """A line of stitching: at each point, how far across it is (d), how far along (s) and whether it's there at all."""
    attribute(o, name, np.stack([np.clip(d, -1, 1), s, np.clip(on, 0, 1)], -1), "FLOAT_VECTOR")


def stitched(rows, groove=0.0012, deep=0.0006, thread=(0.30, 0.17, 0.07), pitch=0.0036, names=(), fade=None, extra=None):
    """Draws seams kept by `seam`. rows: how far each line of thread is from the join."""

    def draw(N, c, col, r, met, norm):
        for name in names:
            v = N.new("ShaderNodeAttribute", attribute_name=name).outputs["Vector"]
            d, s, on = N.split(v)
            on = N.step(0.45, 0.55, on)
            a = N.math("ABSOLUTE", d)
            line = N.mul(N.step(groove, groove * 0.2, a), on)
            lip = N.mul(N.mul(N.step(groove * 3.2, groove * 1.2, a), N.math("SUBTRACT", 1.0, line)), on)
            col = N.mix(N.mul(line, 0.75), col, (0.012, 0.009, 0.007))
            if fade:
                col = N.mix(N.mul(lip, N.mul(N.step(0.35, 0.7, c["mid"]), 0.55)), col, fade)
            height = N.math("SUBTRACT", N.mul(lip, 0.35), line)
            for off in rows:
                k = N.math("ABSOLUTE", N.math("SUBTRACT", d, off))
                f = N.math("FRACT", N.mul(s, 1.0 / pitch))
                dash = N.mul(N.step(0.0, 0.14, f), N.step(0.80, 0.66, f))
                t = N.mul(N.mul(N.step(0.00062, 0.00028, k), dash), on)
                dip = N.mul(N.step(0.0022, 0.0004, k), on)
                col = N.mix(N.mul(dip, 0.35), col, (0.02, 0.015, 0.010))
                col = N.mix(t, col, thread)
                r = N.lerp(t, r, 0.75)
                height = N.add(height, N.math("SUBTRACT", N.mul(t, 0.9), N.mul(dip, 0.45)))
            norm = N.bump(height, deep, 1.0, norm)
        if extra:
            col, r, met, norm = extra(N, c, col, r, met, norm)
        return col, r, met, norm

    return draw


# ---------------------------------------------------------------------------------------------- boots

SOLE = [(-0.0270, -0.0800, 0.02), (0.0270, -0.0800, 0.02), (0.0345, -0.0300, 0.05), (0.0350, 0.0300, 0.05), (0.0500, 0.0850, 0.05), (0.0490, 0.1300, 0.04), (0.0290, 0.1750, 0.03), (-0.0060, 0.1875, 0.03), (-0.0330, 0.1760, 0.025), (-0.0440, 0.1350, 0.04),
        (-0.0430, 0.0900, 0.05), (-0.0320, 0.0300, 0.05), (-0.0340, -0.0300, 0.05)]


def _upper(p):
    x, y, z = p.T
    d = sdf.blob(p, (0.0, 0.056, -0.032), (0.0340, 0.046, 0.0410))
    d = sdf.join(d, sdf.bar(p, (0.0, 0.058, -0.015), (0.003, 0.046, 0.080), 0.0335, 0.0335), 0.03)
    d = sdf.join(d, sdf.blob(p, (0.0035, 0.043, 0.098), (0.0455, 0.030, 0.0580)), 0.025)
    d = sdf.join(d, sdf.blob(p, (-0.0020, 0.045, 0.134), (0.0405, 0.0325, 0.0465)), 0.02)
    d = sdf.join(d, sdf.bar(p, (0.0, 0.100, -0.004), (0.002, 0.058, 0.080), 0.0365, 0.0300), 0.035)
    t = np.clip((y - 0.07) / 0.17, 0, 1)
    rx, rz, cz = 0.0385 + 0.0110 * t, 0.0500 + 0.0050 * t, -0.0060 - 0.0050 * t
    k = np.hypot(x / rx, (z - cz) / rz)
    shaft = (k - 1) * np.minimum(rx, rz)
    shaft = np.maximum(shaft, 0.070 - y)
    d = sdf.join(d, shaft, 0.030)
    # a tongue in the gap, with the two sides standing proud of it
    face = sdf.smoothstep(0.052, 0.066, y) * sdf.smoothstep(0.012, 0.030, z) * sdf.smoothstep(0.098, 0.088, z)
    side = sdf.smoothstep(0.0090, 0.0112, np.abs(x))
    d = d + 0.0030 * face * (1 - side)
    stay = sdf.smoothstep(0.0295, 0.0278, np.abs(x)) * side * face
    d = d - 0.0014 * stay
    # overlaid toe cap and heel counter, a padded top
    cap = z - (0.116 - 9.0 * x * x + 0.10 * (y - 0.05))
    d = d - 0.0015 * sdf.smoothstep(-0.0010, 0.0010, cap)
    heel = -(z - (-0.024 + 0.26 * (y - 0.03)))
    d = d - 0.0014 * sdf.smoothstep(-0.0010, 0.0010, heel) * sdf.smoothstep(0.118, 0.115, y)
    d = d - 0.0045 * sdf.bump(y - 0.212, 0.013) - 0.0030 * sdf.bump(y - 0.182, 0.010)
    # creases where the foot bends
    for zz, a in ((0.082, 0.0016), (0.093, 0.0013), (0.071, 0.0011)):
        d = d + a * sdf.bump(z - zz - 0.10 * x - 0.15 * (y - 0.06), 0.0030) * sdf.smoothstep(0.075, 0.060, y) * sdf.smoothstep(0.030, 0.045, y)
    for yy, a in ((0.118, 0.0022), (0.134, 0.0026), (0.151, 0.0022)):
        d = d + a * sdf.bump(y - yy - 0.18 * z + 0.05 * x, 0.0045) * sdf.smoothstep(0.016, 0.026, np.abs(x) + np.maximum(-z, 0) * 0.5)
    d = -sdf.join(-d, y - 0.0225, 0.004)                                      # flat where it meets the sole
    return -sdf.join(-d, 0.226 - y, 0.004)


def _sole(p):
    x, y, z = p.T
    o = sdf.outline(x, z, SOLE)
    d = o - 0.0010 * sdf.bump(y - 0.0290, 0.0030) + 0.05 * np.maximum(0.012 - y, 0)
    h = 0.0295
    toe = 0.010 * sdf.smoothstep(0.120, 0.190, z) ** 2                        # toe spring
    q = np.maximum(d, np.maximum(y - h, toe - y))
    q = np.where((d > 0) & (y > h), np.hypot(d, y - h), q)
    arch = np.maximum(np.maximum(y - 0.0125, z - 0.030), -0.022 - z)
    q = sdf.carve(q, arch, 0.004)
    # tread: bars across, notched at the edge
    w = np.abs(((z + 0.5) / 0.0150) % 1.0 - 0.5) * 0.0150
    lug = np.maximum(np.maximum(w - 0.0024, y - 0.0085 - toe), -(o + 0.0120))
    q = sdf.carve(q, lug, 0.0012)
    cross = np.maximum(np.maximum(np.abs(x - 0.001) - 0.0026, y - 0.0065 - toe), o + 0.010)
    q = sdf.carve(q, cross, 0.0012)
    line = np.maximum(np.abs(y - 0.0205) - 0.0009, -(o + 0.0012))
    return sdf.carve(q, line, 0.0006)


def reach(f, at, along, far=0.2):
    """Where a line from outside meets the surface, and which way it faces there."""
    a = unit(along)
    p = np.asarray(at, float) + a * far
    for _ in range(60):
        k = float(f(p[None])[0])
        p = p - a * k * 0.8
        if abs(k) < 1e-6:
            break
    return p, unit(sdf.gradient(f, p[None], 1e-4)[0])


unit = body.unit


def boot():
    """Right boot: parts as [(object, material name)], about the ankle's foot on the ground."""
    up = sdf.mesh(_upper, (-0.066, 0.016, -0.090), (0.066, 0.236, 0.200), 0.0024, "upper")
    so = sdf.mesh(_sole, (-0.066, -0.006, -0.094), (0.066, 0.038, 0.202), 0.0021, "sole")
    p = points(up)
    x, y, z = p.T
    low = ramp(0.032, 0.036, y)
    cap = z - (0.116 - 9.0 * x * x + 0.10 * (y - 0.05))
    seam(up, "a", -cap, np.where(np.abs(x) > 0.030, y * np.sign(x), x), low)
    heel = -(z - (-0.024 + 0.26 * (y - 0.03)))
    seam(up, "b", -heel, np.where(y > 0.110, z, y), low * ramp(0.121, 0.119, y))
    face = ramp(0.050, 0.056, y) * ramp(0.004, 0.010, z) * ramp(0.102, 0.098, z)
    seam(up, "c", np.abs(x) - 0.0288, np.where(y > 0.10, y, z), face)
    welt = points(so)
    seam(so, "a", welt[:, 1] - 0.0250, np.arctan2(welt[:, 0], welt[:, 2] - 0.05) * 0.075, ramp(0.0, 0.002, welt[:, 1] - 0.018))
    out = [(up, "bootleather"), (so, "sole")]
    # eyelets and laces
    rows = []
    for at, along in (((0, 0.034, 0.052), (0, 0.90, 0.44)), ((0, 0.040, 0.040), (0, 0.80, 0.60)), ((0, 0.050, 0.026), (0, 0.72, 0.70)), ((0, 0.064, 0.010), (0, 0.60, 0.80)), ((0, 0.092, -0.004), (0, 0.42, 0.91)), ((0, 0.122, -0.008), (0, 0.15, 1.0)), ((0, 0.146, -0.009), (0, 0.05, 1.0)), ((0, 0.170, -0.010), (0, 0, 1.0))):
        r = []
        for sd in (-1, 1):
            q, n = reach(_upper, (sd * 0.0168, *at[1:]), along)
            r.append((q, n))
            ring = lathe([(-0.0010, 0.0014), (-0.0010, 0.0030), (0.0006, 0.0032), (0.0011, 0.0026), (0.0008, 0.0015)], 0, 0, 14, closed=True)
            m = Vector((0, 0, 1)).rotation_difference(Vector(n))
            pt = points(ring)
            M = np.array(m.to_matrix())
            place(ring, pt @ M.T + q)
            out.append((ring, "eyelet"))
        rows.append(r)
    lift = 0.0016

    def strand(a, b, high):
        (p0, n0), (p1, n1) = a, b
        mid = [p0 * (1 - t) + p1 * t for t in (0.22, 0.5, 0.78)]
        n = unit(n0 + n1)
        pts = [p0 - n0 * 0.001, p0 + n0 * lift + (p1 - p0) * 0.04]
        for k, q in enumerate(mid):
            g, _ = reach(_upper, q - n * 0.02, n, 0.1)
            pts.append(g + n * (0.0022 + high * (0.0022 if k == 1 else 0.0008)))
        pts += [p1 + n1 * lift - (p1 - p0) * 0.04, p1 - n1 * 0.001]
        w = wire([tuple(q) for q in pts], 0.0016, 7, 4)
        out.append((w, "lace"))

    strand(rows[0][0], rows[0][1], 0.0)
    for a, b in zip(rows, rows[1:]):
        strand(a[0], b[1], 0.0)
        strand(a[1], b[0], 1.0)
    return out


# ---------------------------------------------------------------------------------------------- hands

def to_hand(p):
    """The right hand's own space, as the game has it."""
    return np.stack([-(p[:, 2] - WZ), p[:, 1] - WY, p[:, 0] - WRIST], -1)


def from_hand(q):
    return np.stack([q[:, 2] + WRIST, q[:, 1] + WY, WZ - q[:, 0]], -1)


CUTS = {}                                                                    # fingerless: where each glove finger stops, along its bones
for _d in body.DIGITS:
    _j, _ = body.digit_joints(_d)
    _a, _b = (_j[1], _j[2]) if _d == "Thumb" else (_j[0], _j[1])
    CUTS[_d] = (_a + (_b - _a) * (0.62 if _d == "Thumb" else 0.80), unit(_b - _a), _a)


def digit_of(q, within=None):
    """Which digit each point of the hand belongs to, by the bone it's nearest; -1 if that's further than `within`."""
    best, who = np.full(len(q), 1e9), np.full(len(q), -1)
    for i, d in enumerate(body.DIGITS):
        j, _ = body.digit_joints(d)
        j = j[1:] if d == "Thumb" else j
        for a, b in zip(j, j[1:]):
            t = np.clip((q - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
            k = np.linalg.norm(q - a - t[:, None] * (b - a), axis=1)
            on = k < best
            best[on], who[on] = k[on], i
    if within:
        who[best > within] = -1
    return who


def _digit_cut(o):
    """Cuts every digit off at its glove's edge."""
    for i, d in enumerate(body.DIGITS):
        c, n, root = CUTS[d]
        no = n
        at, no = from_hand(c[None])[0], np.array([no[2], no[1], -no[0]])

        end = body.digit_joints(d)[0][3]
        reach_ = 0.0200 if d == "Thumb" else 0.0400

        def mine(x, y, z, c=c, n=n, end=end, reach_=reach_):
            q = to_hand(np.array([[x, y, z]]))[0]
            t = np.clip((q - c) @ (end - c) / ((end - c) @ (end - c)), -0.2, 1)
            return np.linalg.norm(q - c - t * (end - c)) < reach_

        trim(o, at, no, mine, 0.0004, from_hand(end[None])[0])


def nearest(p, q):
    """For each of q, the number of the closest of p."""
    from mathutils.kdtree import KDTree

    t = KDTree(len(p))
    for k, v in enumerate(p):
        t.insert(Vector(v), k)
    t.balance()
    return np.array([t.find(Vector(v))[1] for v in q])


def ridges(o, size=0.006, soft=2):
    """Marks where a piece of cloth is worn: 1 on folds and edges as sharp as `size` (their radius), 0 where it's flat."""
    p, n = points(o), outward(o)
    e = np.empty(len(o.data.edges) * 2, np.int32)
    o.data.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    e = np.concatenate([e, e[:, ::-1]])
    d = p[e[:, 0]] - p[e[:, 1]]
    k = 2 * (d * n[e[:, 0]]).sum(1) / np.maximum((d * d).sum(1), 1e-9)          # how much the surface curves away along each edge
    c = np.maximum(np.bincount(e[:, 0], minlength=len(p)), 1)
    r = np.bincount(e[:, 0], k, len(p)) / c
    for _ in range(soft):
        r = 0.5 * r + 0.5 * np.bincount(e[:, 0], r[e[:, 1]], len(p)) / c
    attribute(o, "ridge", np.clip(r * size, 0, 1))
    return o


def carry(o, *names):
    """Gives an uncut, unsmoothed piece of the body what the body data knows of its points."""
    i = np.unique(B["f"][B["g"] == 0])
    k = i[nearest(B["v"][i], points(o))]
    for n in names:
        attribute(o, n, B[n][k])


def right_hand(levels):
    """The skin of the right hand and wrist, with how much each point is nail, knuckle or crease."""
    o = piece([0], "Hand", 0)
    trim(o, (WRIST - 0.075, 0, 0), (-1, 0, 0))
    carry(o, "nail")
    if levels:
        m = o.modifiers.new("s", "SUBSURF")
        m.levels = m.render_levels = levels
        _apply(o)
    return o


def glove():
    """The right glove: leather over the hand, fingers cut off, a moulded guard over the knuckles, a strap round the wrist."""
    o = right_hand(2)
    o.name = "Glove"
    trim(o, (WRIST - 0.052, 0, 0), (-1, 0, 0))
    _digit_cut(o)
    p, n = points(o), outward(o)
    q, nq = to_hand(p), np.stack([-n[:, 2], n[:, 1], n[:, 0]], -1)
    x, y, z = q.T
    back = ramp(0.15, 0.55, nq[:, 1])
    who = digit_of(q)
    thick = np.full(len(q), 0.0014)
    # rolled hems at the fingers
    hem = np.full(len(q), 1.0)
    for i, d in enumerate(body.DIGITS):
        c, a, root = CUTS[d]
        k = (c - q) @ a
        near = (who == i) & (k < 0.03)
        hem = np.where(near, np.minimum(hem, np.maximum(k, 0)), hem)
    thick += 0.0008 * ramp(0.0052, 0.0040, hem)
    # knuckle guard: a pad with a hump for each knuckle
    zz = z - (0.0905 - 4.2 * (x + 0.006) ** 2)
    pad = ramp(-0.0225, -0.0195, zz) * ramp(0.0145, 0.0115, zz) * back * ramp(-0.046, -0.043, x) * ramp(0.041, 0.038, x) * (who != 0)
    valley = sum(np.exp(-((x - c) / 0.0026) ** 2) for c in (-0.0200, 0.0005, 0.0200))
    thick += pad * (0.0022 - 0.0016 * np.minimum(valley, 1))
    # padded bars down the back of the hand
    for c in (-0.0215, -0.0065, 0.0085, 0.0225):
        lane = np.abs(x - c * (0.62 + 0.38 * z / 0.07))
        thick += 0.0012 * ramp(0.0052, 0.0036, lane) * ramp(0.0180, 0.0215, z) * ramp(0.0640, 0.0610, z) * back
    # and a palm patch
    palm = ramp(-0.15, -0.45, nq[:, 1])
    patch = ramp(0.0195, 0.0225, z) * ramp(0.0730, 0.0700, z) * ramp(-0.030, -0.027, x) * ramp(0.036, 0.033, x) * palm
    thick += 0.0009 * patch
    place(o, p + n * thick[:, None])
    g = lambda d, s, on, name: seam(o, name, d, s, on)
    g(np.maximum(np.maximum(-0.0225 - zz, zz - 0.0145), np.abs(x + 0.0025) - 0.0435), np.where(np.abs(x + 0.0025) > 0.040, z, x), back * (who != 0) * ramp(0.012, 0.009, np.abs(zz + 0.004) - 0.0185 + 0.004), "a")
    g(hem - 0.0052, np.where(who == 0, x + z, np.arctan2(y, x) * 0.009), (hem < 0.02).astype(float), "b")
    g(np.maximum(np.maximum(0.0195 - z, z - 0.0730), np.abs(x - 0.003) - 0.0330), np.where(np.abs(x - 0.003) > 0.030, z, x), palm * ramp(0.090, 0.085, z), "c")
    rim_in(o, 0.0024, 0.010)
    out = [(o, "glove")]
    # strap: a band that follows the wrist
    tree = bvh(o)
    def band(z0, z1, a0, a1, lift, mat, n=44, m=4):
        pts = []
        for j in range(m + 1):
            zz = z0 + (z1 - z0) * j / m
            row = []
            for i in range(n + 1):
                a = a0 + (a1 - a0) * i / n
                d = np.array([math.sin(a), math.cos(a), 0])
                c = np.array([0.001, -0.002, zz])
                h = tree(from_hand((c + d * 0.09)[None])[0], from_hand((c)[None])[0])
                row.append(to_hand(h[None])[0] + d * lift)
            pts.append(row)
        s = shell(np.array([[from_hand(np.array(r)) for r in pts]])[0], 0.0022)
        out.append((s, mat))
        return s
    band(-0.0180, 0.0060, 0, 2 * math.pi, 0.0018, "strap", 64)
    band(-0.0165, 0.0045, math.radians(-38), math.radians(52), 0.0042, "strap", 22)
    band(-0.0150, 0.0030, math.radians(28), math.radians(47), 0.0056, "tab", 6)
    return out


def bvh(o):
    """A function that finds where a line from a to b first meets the object."""
    from mathutils.bvhtree import BVHTree

    bm = bmesh.new()
    bm.from_mesh(o.data)
    t = BVHTree.FromBMesh(bm)
    bm.free()

    def hit(a, b):
        a, b = V(*map(float, a)), V(*map(float, b))
        h, n, _, _ = t.ray_cast(a, (b - a).normalized(), 1.0)
        if h is None:
            h = t.find_nearest(b)[0]
        return np.array([h.x, h.z, h.y])

    return hit


def shell(grid, thick, closed=False):
    """A sheet through a grid of points (rows, columns, 3), given thickness inwards (towards decreasing normal)."""
    m, n, _ = grid.shape
    du = np.gradient(grid, axis=1)
    dv = np.gradient(grid, axis=0)
    N = np.cross(du, dv)
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    c = grid.reshape(-1, 3).mean(0)
    bm = bmesh.new()
    top = [[bm.verts.new(V(*grid[j, i])) for i in range(n)] for j in range(m)]
    low = [[bm.verts.new(V(*(grid[j, i] - N[j, i] * thick))) for i in range(n)] for j in range(m)]
    for j in range(m - 1):
        for i in range(n - 1):
            bm.faces.new((top[j][i], top[j][i + 1], top[j + 1][i + 1], top[j + 1][i]))
            bm.faces.new((low[j][i], low[j + 1][i], low[j + 1][i + 1], low[j][i + 1]))
    edge = [(0, i) for i in range(n)] + [(j, n - 1) for j in range(1, m)] + [(m - 1, i) for i in range(n - 2, -1, -1)] + [(j, 0) for j in range(m - 2, 0, -1)]
    for a, b in zip(edge, edge[1:] + edge[:1]):
        bm.faces.new((top[a[0]][a[1]], low[a[0]][a[1]], low[b[0]][b[1]], top[b[0]][b[1]]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bevel(_object(bm), min(thick * 0.4, 0.0009), 2, 40)


def rim_in(o, thick, deep):
    """Turns every open edge inwards: a hem's thickness, then a strip up the inside."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.normal_update()
    mark = bm.faces.layers.int.get("rim") or bm.faces.layers.int.new("rim")
    for d, inward in ((0.0, thick), (deep, 0.0005)):
        edges = [e for e in bm.edges if e.is_boundary]
        vs = {v for e in edges for v in e.verts}
        into = {}
        for v in vs:
            s = Vector((0, 0, 0))
            for f in v.link_faces:
                s += (f.calc_center_median() - v.co) * f.calc_area()
            s -= v.normal * s.dot(v.normal)
            into[v] = (s.normalized() if s.length > 1e-12 else s, v.normal.copy())
        for _ in range(12):                                                  # even, all the way round
            soft = {}
            for v, (s, n) in into.items():
                near = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
                soft[v] = ((s * 2 + sum((into[k][0] for k in near), Vector((0, 0, 0)))).normalized(), (n * 2 + sum((into[k][1] for k in near), Vector((0, 0, 0)))).normalized())
            into = soft
        r = bmesh.ops.extrude_edge_only(bm, edges=edges)
        new = [g for g in r["geom"] if isinstance(g, bmesh.types.BMVert)]
        for g in r["geom"]:
            if isinstance(g, bmesh.types.BMFace):
                g[mark] = 1
        where = {tuple(round(c, 7) for c in v.co): k for v, k in into.items()}
        if d == 0:
            keep = {}
        for v in new:
            k = where.get(tuple(round(c, 7) for c in v.co))
            if not k:
                continue
            if d == 0:
                v.co -= k[1] * inward
                keep[tuple(round(c, 7) for c in v.co)] = k
            else:
                k = keep.get(tuple(round(c, 7) for c in v.co), k)
                v.co += k[0] * deep
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    return o


def fingers():
    """What the glove leaves bare, and a little of what it doesn't."""
    out = []
    whole = right_hand(2)
    for i, d in enumerate(body.DIGITS):
        o = copy(whole)
        c, n, root = CUTS[d]
        c = c - n * 0.007
        end = body.digit_joints(d)[0][3]
        p = to_hand(points(o))
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.verts.ensure_lookup_table()
        ok = (p - c) @ n > 0
        t = np.clip((p - c) @ (end - c) / ((end - c) @ (end - c)), -0.2, 1)
        ok &= np.linalg.norm(p - c - t[:, None] * (end - c), axis=1) < (0.0200 if d == "Thumb" else 0.0400)
        todo = [int(np.argmin(np.linalg.norm(p - end, axis=1) + ~ok))]
        got = set(todo)
        while todo:
            v = bm.verts[todo.pop()]
            for e in v.link_edges:
                k = e.other_vert(v).index
                if ok[k] and k not in got:
                    got.add(k)
                    todo.append(k)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index not in got], context="VERTS")
        bm.to_mesh(o.data)
        bm.free()
        out.append(o)
    kill(whole)
    o = join(out, "Fingers")
    q = to_hand(points(o))
    blood = np.zeros(len(q))
    for d in body.DIGITS:
        j, up = body.digit_joints(d)
        for k, (r, s) in enumerate(((0.009, 0.7), (0.007, 0.6), (0.010, 0.8))):
            c = j[k + 1] + (up * 0.006 if k < 2 else 0)
            blood = np.maximum(blood, s * np.exp(-(np.linalg.norm(q - c, axis=1) / r) ** 2))
    attribute(o, "blood", blood)
    return o


# ---------------------------------------------------------------------------------------------- what they're made of

def materials():
    leather = dict(grain="leather", grain_size=0.0016, grain_depth=0.00014, scratches=0.35)
    surface("bootleather", (0.070, 0.036, 0.018), 0.0, 0.50, edge=(0.21, 0.125, 0.070), wear=0.62, wear_size=0.0024, dirt=0.6, vary=0.22, **leather, tint=[(0.075, 0.030, "stand", (0.105, 0.085, 0.060), 0.55)],
            extra=stitched((0.0024, 0.0052), names=("a", "b", "c"), thread=(0.33, 0.24, 0.13), fade=(0.20, 0.12, 0.068)))
    surface("sole", (0.018, 0.017, 0.016), 0.0, 0.80, edge=(0.060, 0.056, 0.050), wear=0.5, wear_size=0.0018, grain="cast", grain_depth=0.0001, scratches=0.2, dirt=0.8, dirt_color=(0.080, 0.064, 0.045), extra=stitched((0.0,), names=("a",), groove=0.0001, thread=(0.36, 0.27, 0.15), pitch=0.0048))
    surface("lace", (0.045, 0.030, 0.018), 0.0, 0.88, grain="weave", grain_size=0.0009, grain_depth=0.00018, scratches=0, dirt=0.5)
    brass("eyelet")
    surface("glove", (0.060, 0.034, 0.020), 0.0, 0.52, edge=(0.17, 0.105, 0.064), wear=0.55, wear_size=0.0016, dirt=0.6, vary=0.20, grain="leather", grain_size=0.0015, grain_depth=0.00012, scratches=0.3, extra=stitched((-0.0018,), names=("a", "b", "c"), groove=0.0007, deep=0.00045, thread=(0.20, 0.13, 0.075), pitch=0.0028, fade=(0.15, 0.092, 0.056)))
    surface("strap", (0.022, 0.020, 0.018), 0.0, 0.72, grain="weave", grain_size=0.0014, grain_depth=0.0002, scratches=0, dirt=0.4, edge=(0.08, 0.07, 0.06), wear=0.3)
    surface("tab", (0.060, 0.034, 0.020), 0.0, 0.5, edge=(0.17, 0.105, 0.064), wear=0.5, grain="leather", grain_size=0.0015, grain_depth=0.00012)


def skin(name, beard=False):
    """Weathered skin. Uses the points' nail, lips, blood and beard values where they have them."""

    def draw(N, c, col, r, met, norm):
        val = lambda k: N.new("ShaderNodeAttribute", attribute_name=k).outputs["Fac"]
        pos = c["pos"]
        blotch = N.noise(pos, 70, 4, 0.6, 0.2, 11)
        col = N.mix(N.mul(N.step(0.45, 0.72, blotch), 0.22), col, (0.52, 0.215, 0.150))
        col = N.mix(N.mul(N.step(0.55, 0.30, blotch), 0.18), col, (0.42, 0.255, 0.165))
        blood = val("blood")
        col = N.mix(N.mul(blood, 0.50), col, (0.50, 0.150, 0.105))
        speck = N.cells(pos, 260)
        col = N.mix(N.mul(N.step(0.16, 0.05, speck), N.mul(N.step(0.55, 0.65, c["big"]), 0.35)), col, (0.20, 0.095, 0.055))
        # pores and fine lines
        pore = N.cells(pos, 1500)
        lines = N.cells(N.vec("ADD", pos, N.vec("SCALE", N.join(c["mid"], c["fine"], c["big"]), scale=0.002)), 900, "DISTANCE_TO_EDGE")
        norm = N.bump(N.add(N.step(0.05, 0.30, pore), N.mul(N.step(0.0, 0.10, lines), 0.8)), 0.00005 if beard else 0.00009, 1.0, norm)
        r = N.add(r, N.mul(N.math("SUBTRACT", c["mid"], 0.5), 0.16))
        if beard:
            b = val("beard")
            dots = N.step(0.46, 0.20, N.cells(N.vec("MULTIPLY", pos, (1, 1, 0.55)), 1250))
            shade = N.mul(b, N.add(0.38, N.mul(dots, 0.62)))
            col = N.mix(N.mul(shade, 0.80), col, (0.060, 0.042, 0.034))
            norm = N.bump(N.mul(dots, b), 0.00018, 1.0, norm)
            r = N.lerp(b, r, 0.62)
            lips = val("lips")
            col = N.mix(N.mul(N.step(0.30, 0.75, lips), 0.70), col, (0.36, 0.115, 0.088))
            r = N.lerp(N.step(0.35, 0.75, lips), r, 0.40)
        nail = val("nail")
        on = N.step(0.42, 0.60, nail)
        rim = N.mul(N.step(0.20, 0.42, nail), N.step(0.68, 0.50, nail))
        col = N.mix(on, col, (0.56, 0.33, 0.255))
        r = N.lerp(on, r, 0.30)
        col = N.mix(N.mul(rim, 0.75), col, (0.050, 0.032, 0.022))
        # grime
        smear = N.mul(N.step(0.55, 0.78, N.add(N.mul(c["big"], 0.55), N.mul(c["mid"], 0.5))), 0.55 if not beard else 0.30)
        col = N.mix(smear, col, (0.115, 0.070, 0.045))
        return col, r, met, norm

    return surface(name, (0.47, 0.262, 0.178), 0.0, 0.47, scratches=0.0, dirt=0.30, dirt_color=(0.16, 0.075, 0.050), vary=0.08, extra=draw)


if __name__ == "__main__":
    out = sys.argv[1]
    for n in sys.argv[2:]:
        fresh()
        materials()
        parts = boot() if n == "boot" else glove() + [(fingers(), "skin")]
        skin("skin")
        for o, m in parts:
            o.data.materials.clear()
            o.data.materials.append(MATS.get(m) or bpy.data.materials[m])
            for q in o.data.polygons:
                q.material_index = 0
            o.data.shade_smooth()
        print(n, {o.name: len(o.data.polygons) for o, _ in parts[:3]}, sum(len(o.data.polygons) for o, _ in parts))
        kit_ao = [setattr(k, "samples", 4) for m in bpy.data.materials if m.use_nodes for k in m.node_tree.nodes if k.type == "AMBIENT_OCCLUSION"]
        if n == "boot":
            for k, v in (("a", (-0.9, 0.5, 0.9)), ("b", (0.9, 0.35, -0.5))):
                studio((0, 0.10, 0.05), (0.34, 0.25), v, path=f"{out}/boot_{k}.png", samples=16, res=(900, 700))
        else:
            for k, v in (("a", (0.35, 1, 0.1)), ("b", (0.4, -0.9, 0.35))):
                studio((WRIST + 0.05, WY, WZ), 0.26, v, path=f"{out}/glove_{k}.png", samples=16, res=(900, 700))
