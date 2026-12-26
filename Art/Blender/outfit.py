"""Finishes his clothes: seams and stitching, collar, zip, pockets, cuffs, a shirt underneath."""
from kit import _apply, _object
from head import *
from head import AXIS

ARM_Y, ARM_Z = JOINT["RightArm"][0][1], JOINT["RightArm"][0][2]


def hung(folder, name):
    """A garment settled earlier by clothes.py."""
    with bpy.data.libraries.load(os.path.join(folder, name.lower() + ".blend")) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith(name)]
    o = dst.objects[0]
    bpy.context.scene.collection.objects.link(o)
    return o


def weigh(o, src):
    """Gives a part the bone weights of the nearest bit of `src`."""
    i = nearest(points(src), points(o))
    names = {g.index: g.name for g in src.vertex_groups}
    o.vertex_groups.clear()
    into = {}
    for v, j in enumerate(i):
        for g in src.data.vertices[j].groups:
            n = names[g.group]
            if n not in into:
                into[n] = o.vertex_groups.new(name=n)
            into[n].add([v], g.weight, "REPLACE")
    return o


def even(o, x):
    """Bone weights round the body: the arms leave the collar alone, the hem hangs from the hips more than the thighs, and nothing changes suddenly."""
    names = [g.name for g in o.vertex_groups]
    w = np.zeros((len(o.data.vertices), len(names)))
    for i, v in enumerate(o.data.vertices):
        for g in v.groups:
            w[i, g.group] = g.weight
    k = {n: i for i, n in enumerate(names)}
    for sd in ("Right", "Left"):
        if sd + "UpLeg" in k:
            w[:, k["Hips"]] += 0.65 * w[:, k[sd + "UpLeg"]]
            w[:, k[sd + "UpLeg"]] *= 0.35
        keep = ramp(0.125, 0.185, np.abs(x))
        w[:, k[sd + "Shoulder"]] += (1 - keep) * w[:, k[sd + "Arm"]]
        w[:, k[sd + "Arm"]] *= keep
    e = np.empty(len(o.data.edges) * 2, np.int32)
    o.data.edges.foreach_get("vertices", e)
    e = np.concatenate([e.reshape(-1, 2), e.reshape(-1, 2)[:, ::-1]])
    c = np.bincount(e[:, 0], minlength=len(w))[:, None]
    for _ in range(6):
        s = np.zeros_like(w)
        np.add.at(s, e[:, 0], w[e[:, 1]])
        w = 0.5 * w + 0.5 * s / c
    o.vertex_groups.clear()
    for j, n in enumerate(names):
        i = np.nonzero(w[:, j] > 0.004)[0]
        if len(i):
            g = o.vertex_groups.new(name=n)
            for v in i:
                g.add([int(v)], w[v, j], "REPLACE")


def panel(hit, A, B, ray, lift, out, mat_thick=0.0012, name="panel"):
    """A patch lying on a surface: `ray(a, b)` gives a line from outside to inside for each spot of the grid A x B(a)."""
    P = np.array([[hit(*ray(a, b)) for a, b in zip(ra, rb)] for ra, rb in zip(A, B)])
    N = np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    o = np.array([[out(a, b) for a, b in zip(ra, rb)] for ra, rb in zip(A, B)])
    N *= np.where((N * o).sum(2, keepdims=True) < 0, -1, 1)
    for _ in range(3):                                                        # not every wrinkle shows through a stiffer piece
        for ax in (0, 1):
            Q = np.pad(P, [(1, 1) if a == ax else (0, 0) for a in range(3)], mode="edge")
            s = [slice(None)] * 3
            lo, hi = list(s), list(s)
            lo[ax], hi[ax] = slice(0, -2), slice(2, None)
            M = (Q[tuple(lo)] + Q[tuple(hi)]) / 2
            e = np.ones(P.shape[:2], bool)
            if ax == 0:
                e[0] = e[-1] = False
            else:
                e[:, 0] = e[:, -1] = False
            P = np.where(e[..., None], P * 0.5 + M * 0.5, P)
    T = P + N * lift
    s = shell2(T, N, lift + mat_thick)
    s.name = name
    return s


def shell2(T, N, thick, bev=0.0008):
    m, n, _ = T.shape
    bm = bmesh.new()
    top = [[bm.verts.new(V(*map(float, T[j, i]))) for i in range(n)] for j in range(m)]
    low = [[bm.verts.new(V(*map(float, T[j, i] - N[j, i] * thick))) for i in range(n)] for j in range(m)]
    for j in range(m - 1):
        for i in range(n - 1):
            bm.faces.new((top[j][i], top[j][i + 1], top[j + 1][i + 1], top[j + 1][i]))
            bm.faces.new((low[j][i], low[j + 1][i], low[j + 1][i + 1], low[j][i + 1]))
    edge = [(0, i) for i in range(n)] + [(j, n - 1) for j in range(1, m)] + [(m - 1, i) for i in range(n - 2, -1, -1)] + [(j, 0) for j in range(m - 2, 0, -1)]
    for a, b in zip(edge, edge[1:] + edge[:1]):
        bm.faces.new((top[a[0]][a[1]], low[a[0]][a[1]], low[b[0]][b[1]], top[b[0]][b[1]]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = _object(bm)
    return bevel(o, bev, 2, 45) if bev else o


def grid(a0, a1, b0, b1, na, nb):
    """Rows of (a, b): b0 and b1 may be functions of a."""
    f = lambda q: q if callable(q) else (lambda a: q)
    a = np.linspace(a0, a1, na)
    lo, hi = np.array([f(b0)(x) for x in a]), np.array([f(b1)(x) for x in a])
    t = np.linspace(0, 1, nb)[:, None]
    return np.tile(a, (nb, 1)), lo * (1 - t) + hi * t


def snap(hit, a, b, r, o_):
    """A press stud on a surface, facing `o_`."""
    q = hit(a, b)
    s = lathe([(-0.001, 0), (-0.001, r), (0.0008, r), (0.0018, r * 0.82), (0.0013, r * 0.55), (0.0016, 0)], 0, 0, 18)
    M = np.array(Vector((0, 0, 1)).rotation_difference(Vector(o_)).to_matrix())
    place(s, points(s) @ M.T + q)
    return s


FRONT = lambda x, y: ((x, y, 0.45), (x, y, 0.0))
AHEAD = lambda a, b: np.array([0, 0, 1.0])


def jacket_parts(folder):
    o = hung(folder, "Jacket")
    trim(o, (0, 1.574, 0.028), (0, 1, 0.42), lambda x, y, z: abs(x) < 0.13 and y > 1.45)
    r = read(o, "rest").astype(float)
    x, y, z = r.T
    ax, end = np.abs(x), WRIST + 0.008
    # the solver bunches it up across the chest: ease that out, there and at the hem
    relax(o, 34, 0.5, 1 - 0.92 * ramp(1.24, 1.29, y) * ramp(1.455, 1.42, y) * ramp(0.235, 0.20, ax), True)
    relax(o, 12, 0.5, 1 - 0.8 * ramp(TAIL + 0.05, TAIL + 0.02, y) * (ax < 0.3), True)
    relax(o, 40, 0.5, 1 - 0.95 * ramp(1.15, 1.10, y) * ramp(0.060, 0.030, ax) * (z < 0), True)
    th = np.arctan2(z - ARM_Z, ARM_Y - y)
    hole = ax - (0.214 - (1.53 - y) * 0.24)
    torso = ax < 0.30
    seam(o, "a", th * 0.055, ax, ramp(SHOULDER + 0.040, SHOULDER + 0.050, ax))
    seam(o, "b", hole, np.arctan2(z - ARM_Z, y - 1.44) * 0.09, ramp(1.335, 1.350, y) * (ax < 0.35))
    line = np.where(z > 0.01, 1.446 - 0.10 * ax, 1.424)
    seam(o, "c", y - line, x, (hole < -0.001) * ramp(0.010, 0.012, np.where(z > 0.0, ax, 1.0)))
    seam(o, "d", z - 0.012, y, ramp(1.345, 1.330, y) * (ax > 0.09))
    seam(o, "e", y - (TAIL + 0.030), np.arctan2(x, z) * 0.17, torso * (y < 1.12))
    seam(o, "f", ax - (end - 0.056), th * 0.045, (ax > 0.5).astype(float))
    seam(o, "g", x, y, (z < 0) * ramp(1.420, 1.410, y) * ramp(TAIL + 0.028, TAIL + 0.034, y))
    seam(o, "h", ax - 0.0165, y, (z > 0.03) * 1.0)
    # forearm reinforcement, sewn on over the elbow
    ell = np.hypot((ax - 0.505) / 0.085, (np.arctan2(y - ARM_Y, -(z - ARM_Z))) / 0.95)
    seam(o, "i", (ell - 1) * 0.070, np.arctan2((ax - 0.505) / 0.085, np.arctan2(y - ARM_Y, -(z - ARM_Z)) / 0.95) * 0.075, (ax > 0.38) * (ax < 0.64))
    p, n = points(o), outward(o)
    raised = 0.0011 * ramp(1.012, 0.985, ell) * (ax > 0.38) + 0.0010 * ramp(-0.0008, 0.0008, y - line) * torso * ramp(1.35, 1.36, y) * (hole < 0)
    place(o, p + n * raised[:, None])
    even(o, x)
    surf = bvh(o)
    out = []

    def add(q, mat):
        weigh(q, o)
        out.append((q, mat))
        return q

    # ---- collar: from the neck edge up, over and down
    bm = bmesh.new()
    bm.from_mesh(o.data)
    ring = {v for e in bm.edges if e.is_boundary for v in e.verts if v.co.z > 1.50 and abs(v.co.x) < 0.13}
    P = np.array([[v.co.x, v.co.z, v.co.y] for v in ring])
    bm.free()
    c = np.array([0, 0, P[:, 2].mean()])
    a = np.arctan2(P[:, 0], P[:, 2] - c[2])
    k = np.argsort(a)
    a, P = a[k], P[k]
    a, P = np.concatenate([a - 2 * np.pi, a, a + 2 * np.pi]), np.concatenate([P, P, P])
    gap = math.radians(13)
    A = np.linspace(gap, 2 * math.pi - gap, 61)
    E = np.stack([np.interp(A, a, P[:, i]) for i in range(3)], -1)
    for _ in range(6):
        E[1:-1] = E[1:-1] * 0.5 + (E[:-2] + E[2:]) * 0.25
    R = np.stack([np.sin(A), 0 * A, np.cos(A)], -1)
    front = np.exp(-((np.minimum(A, 2 * np.pi - A) - gap) / 0.42) ** 2)[:, None]
    rows = []
    for u, w, leaf in ((0.0010, -0.012, 0), (0.0012, 0.004, 0), (0.0022, 0.020, 0), (0.0060, 0.0285, 0), (0.0115, 0.0285, 0.05), (0.0170, 0.0205, 0.25), (0.0215, 0.0080, 0.55), (0.0255, -0.0060, 0.85), (0.0285, -0.0170, 1.0)):
        q = E + R * u + np.array([0, w, 0]) - np.array([0, 0.020, 0]) * front * leaf + R * front * leaf * 0.004
        q += np.stack([np.sign(np.sin(A)) * 0.008, 0 * A, 0 * A], -1) * front * leaf
        rows.append(q)
    T = np.array(rows)
    N = np.cross(np.gradient(T, axis=1), np.gradient(T, axis=0))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    if (N[-2, 30] @ R[30]) < 0:
        N = -N
    col = shell2(T + N * 0.0008, N, 0.0024, 0.0007)
    m = col.modifiers.new("s", "SUBSURF")
    m.levels = m.render_levels = 1
    _apply(col)
    q = points(col)
    col_e = nearest(T.reshape(-1, 3), q)
    j, i = np.unravel_index(col_e, T.shape[:2])
    t = np.linspace(0, len(A) - 1, 900)
    edge = np.stack([np.interp(t, np.arange(len(A)), T[-1][:, b]) for b in range(3)], -1)
    down = np.linalg.norm(edge[nearest(edge, q)] - q, axis=1)
    seam(col, "a", down - 0.0045, A[i] * 0.075, (j > 4).astype(float))
    add(col, "leather")
    # all of it goes where the neck's edge goes (evened out along it), not the shoulders under it
    names = {g.index: g.name for g in o.vertex_groups}
    w = np.zeros((len(E), len(names)))
    for r_, v in enumerate(nearest(points(o), E)):
        for g in o.data.vertices[v].groups:
            w[r_, g.group] = g.weight
    for _ in range(40):
        w[1:-1] = w[1:-1] * 0.5 + (w[:-2] + w[2:]) * 0.25
    col.vertex_groups.clear()
    for g in np.nonzero(w.max(0) > 0.01)[0]:
        k = col.vertex_groups.new(name=names[g])
        for v, c in enumerate(i):
            k.add([v], w[c, g], "REPLACE")

    # ---- zip, with its slider
    low, top = TAIL + 0.004, float(E[[0, -1], 1].mean()) - 0.004
    ga, gb = grid(-0.0085, 0.0085, low, top, 7, 90)
    add(panel(surf, ga, gb, FRONT, 0.0020, AHEAD), "zip")
    s = surf(*FRONT(0, top - 0.030))
    sl = join([box(0, 0, 0, 0.0095, 0.0130, 0.0048), box(0, 0.0010, 0.0036, 0.0036, 0.0090, 0.0030), move(box(0, -0.0170, 0, 0.0062, 0.0260, 0.0014), (0, -0.002, 0.0046), -7)], "slider")
    bevel(sl, 0.0009, 2)
    place(sl, points(sl) + s + [0, 0, 0.0040])
    add(sl, "steel")

    # ---- pockets: a flap on the chest, slanted welts at the waist
    for sd in (-1, 1):
        ga, gb = grid(0.062, 0.140, lambda a: 1.338 - 0.016 * (1 - abs((a - 0.101) / 0.039)), 1.386, 15, 9)
        q = panel(surf, ga * sd, gb, FRONT, 0.0032, AHEAD)
        f = points(q)
        dx, dy = np.abs(f[:, 0]) - 0.101, f[:, 1]
        edge = np.minimum(0.039 - np.abs(dx), np.minimum(1.386 - dy, dy - (1.338 - 0.016 * (1 - np.abs(dx / 0.039)))))
        seam(q, "a", edge - 0.0045, np.where(np.abs(dx) > 0.034, dy, dx), np.ones(len(f)))
        add(q, "leather")
        st = snap(surf, *FRONT(sd * 0.101, 1.3345), 0.0052, (0, 0.05, 1))
        place(st, points(st) + [0, 0, 0.0040])
        add(st, "steel")
        c0, c1 = np.array([0.088, 1.190]), np.array([0.142, 1.085])
        e = unit(c1 - c0)
        w = np.array([-e[1], e[0]])

        def slant(u, v, sd=sd, c0=c0, e=e, w=w):
            q = c0 + e * u + w * v
            return (sd * q[0], q[1], 0.45), (sd * q[0] * 0.75, q[1], 0.0)

        ga, gb = grid(0, float(np.linalg.norm(c1 - c0)), -0.0095, 0.0095, 26, 7)
        q = panel(surf, ga, gb, slant, 0.0026, AHEAD)
        f = points(q)
        g = np.stack([np.abs(f[:, 0]), f[:, 1]], -1) - c0
        seam(q, "a", 0.0095 - np.abs(g @ w) - 0.0028, g @ e, np.ones(len(f)))
        add(q, "leather")

    # ---- a tab and stud on each cuff, straps at the hips
    pe = points(o)
    cuff = np.abs(pe[:, 0]).max()
    for sd in (-1, 1):
        def round_(a, b, sd=sd):
            d = np.array([0, math.cos(a), -math.sin(a)])
            c = np.array([sd * b, ARM_Y - 0.003, ARM_Z])
            return c + d * 0.12, c

        ga, gb = grid(math.radians(22), math.radians(112), lambda a: cuff - 0.041 + 0.010 * ramp(math.radians(40), math.radians(22), a), lambda a: cuff - 0.017 - 0.010 * ramp(math.radians(40), math.radians(22), a), 18, 7)
        q = panel(surf, ga, gb, round_, 0.0028, lambda a, b: np.array([0, math.cos(a), -math.sin(a)]))
        f = points(q)
        an = np.arctan2(-(f[:, 2] - ARM_Z), f[:, 1] - ARM_Y)
        seam(q, "a", 0.012 - np.abs(np.abs(f[:, 0]) - (cuff - 0.029)) - 0.0030, an * 0.045, ramp(0.30, 0.45, an))
        add(q, "leather")
        a_, b_ = round_(math.radians(38), cuff - 0.029)
        st = snap(surf, a_, b_, 0.0052, a_ - b_)
        place(st, points(st) + unit(a_ - b_) * 0.0030)
        add(st, "steel")

        def flank(a, b, sd=sd):
            d = np.array([sd * math.sin(a), 0, math.cos(a)])
            return np.array([0, b, 0.015]) + d * 0.4, np.array([0, b, 0.015])

        ga, gb = grid(math.radians(52), math.radians(112), TAIL + 0.006, TAIL + 0.027, 20, 6)
        q = panel(surf, ga, gb, flank, 0.0026, lambda a, b, sd=sd: np.array([sd * math.sin(a), 0, math.cos(a)]))
        f = points(q)
        seam(q, "a", 0.0105 - np.abs(f[:, 1] - TAIL - 0.0165) - 0.0030, np.arctan2(np.abs(f[:, 0]), f[:, 2]) * 0.18, np.ones(len(f)))
        add(q, "leather")
        bk = side([(-0.0165, -0.0145, 0.003), (0.0165, -0.0145, 0.003), (0.0165, 0.0145, 0.003), (-0.0165, 0.0145, 0.003)], 0.0024)
        cut(bk, side([(-0.0125, -0.0105, 0.002), (0.0125, -0.0105, 0.002), (0.0125, 0.0105, 0.002), (-0.0125, 0.0105, 0.002)], 0.02))
        slices(bk, "z", [0.0])
        bevel(bk, 0.0007, 2)
        bk = join([bk, box(0, 0, -0.0145, 0.0030, 0.0030, 0.0040)], "buckle")
        a_, b_ = flank(math.radians(66), TAIL + 0.0165)
        g = surf(a_, b_)
        ang = math.radians(66)
        M = np.array([[sd * math.sin(ang), 0, math.cos(ang) * -1 * sd], [0, 1, 0], [math.cos(ang), 0, math.sin(ang)]])
        f = points(bk)
        place(bk, f @ M.T + g + unit(a_ - b_) * 0.0042)
        add(bk, "steel")
    rim_in(o, 0.0035, 0.022)
    ridges(o)
    for q, m in out:
        if m == "leather":
            ridges(q, 0.0022, 1)
    return [(o, "leather")] + out


def shirt():
    o = piece([1], "Shirt", 1)
    trim(o, (0, 1.492, 0), (0, -1, 0))                                       # only the neck of it shows
    for sd in (-1, 1):
        trim(o, (sd * 0.088, 0, 0), (sd, 0, 0))
    trim(o, (0, 1.578, 0.040), (0, 1, 0.75))
    p, n = points(o), outward(o)
    place(o, p + n * 0.0026)
    return [(rim_in(o, 0.0020, 0.006), "shirt")]


def jeans_parts(folder):
    o = hung(folder, "Jeans")
    r = read(o, "rest").astype(float)
    x, y, z = r.T
    ax = np.abs(x)
    cz = -0.005
    relax(o, 30, 0.5, 1 - 0.9 * ramp(HEM + 0.045, HEM + 0.010, y), True)       # tidier hems than the solver leaves
    trim(o, (0, TAIL + 0.075, 0), (0, 1, 0))
    p = points(o)
    place(o, p - outward(o) * (0.014 * ramp(TAIL - 0.006, TAIL + 0.022, p[:, 1]))[:, None])     # the jacket hangs over the top
    x, y, z = read(o, "rest").astype(float).T
    ax = np.abs(x)
    out_ = np.arctan2(z - cz, ax - HIP)
    in_ = np.arctan2(z - cz, HIP - ax)
    cut_ = HEM - 0.036
    seam(o, "a", out_ * 0.075, y, ramp(WAIST - 0.045, WAIST - 0.055, y))
    seam(o, "b", in_ * 0.075, y, ramp(0.900, 0.880, y))
    seam(o, "c", np.hypot(ax - 0.175, y - (WAIST - 0.02)) - 0.082, np.arctan2(y - WAIST, ax - 0.175) * 0.082, (z > 0.0) * ramp(WAIST - 0.03, WAIST - 0.04, y) * (ax < 0.172))
    d = sdf.outline(ax, y, [(0.036, 1.040), (0.036, 0.930), (0.080, 0.905), (0.124, 0.930), (0.124, 1.040)])
    seam(o, "d", -d, np.where((ax < 0.045) | (ax > 0.115), y, ax), (z < -0.02) * (y < 1.036))
    seam(o, "e", y - (cut_ + 0.018), out_ * 0.078, (y < 0.4).astype(float))
    seam(o, "f", x, y, ramp(0.88, 0.89, y))
    worn = 0.9 * np.exp(-((y - 0.575) / 0.075) ** 2) * ramp(0.0, 0.05, z) + 0.55 * np.exp(-((y - 0.78) / 0.11) ** 2) * ramp(0.02, 0.07, z) + 0.35 * np.exp(-((y - 0.93) / 0.07) ** 2) * ramp(-0.05, -0.09, z)
    p, n = points(o), outward(o)
    attribute(o, "worn", np.clip(worn, 0, 1))
    place(o, p + n * (0.0009 * ramp(0.0006, -0.0006, d) * (z < -0.02))[:, None])
    return [(ridges(rim_in(o, 0.0026, 0.018)), "denim")]


def cloth_materials():
    materials()
    lines = tuple("abcdefghi")
    brown = dict(edge=(0.245, 0.140, 0.075), wear=0.50, dirt=0.55, dirt_color=(0.022, 0.012, 0.007), vary=0.24, grain="leather", grain_size=0.0019, grain_depth=0.00008, scratches=0.40)
    surface("leather", (0.092, 0.043, 0.020), 0.0, 0.50, **brown, ridge="ridge", extra=stitched((0.0028,), names=lines, groove=0.0011, deep=0.0007, thread=(0.30, 0.19, 0.10), pitch=0.0042, fade=(0.215, 0.120, 0.062)))
    bare_steel("steel", (0.36, 0.33, 0.28), 0.34)

    def teeth(N, c, col, r, met, norm):
        a = N.math("ABSOLUTE", c["px"])
        mid = N.step(0.0036, 0.0031, a)
        f = N.math("FRACT", N.add(N.mul(c["py"], 1 / 0.0030), N.mul(N.math("GREATER_THAN", c["px"], 0.0), 0.5)))
        t = N.mul(N.mul(N.step(0.08, 0.22, f), N.step(0.72, 0.58, f)), mid)
        col = N.mix(t, col, (0.44, 0.36, 0.22))
        return col, N.lerp(t, r, 0.32), N.lerp(t, met, 1.0), N.bump(t, 0.0008, 1.0, norm)

    surface("zip", (0.020, 0.014, 0.011), 0.0, 0.8, grain="weave", grain_size=0.0014, grain_depth=0.00015, scratches=0, extra=teeth)

    def rib(N, c, col, r, met, norm):
        w = N.math("SINE", N.mul(N.math("ARCTAN2", c["px"], N.math("SUBTRACT", c["pz"], 0.03)), 190.0))
        return N.mix(N.mul(N.step(0.2, -0.8, w), 0.4), col, (0.02, 0.02, 0.022)), r, met, N.bump(w, 0.0005, 1.0, norm)

    surface("shirt", (0.060, 0.062, 0.066), 0.0, 0.88, scratches=0, dirt=0.4, vary=0.16, extra=rib)

    def denim(N, c, col, r, met, norm):
        val = lambda k: N.new("ShaderNodeAttribute", attribute_name=k).outputs["Fac"]
        slub = N.noise(N.vec("MULTIPLY", c["pos"], (1.0, 1.0, 0.05)), 900, 3, 0.6, 0.0, 4)
        weft = N.noise(N.vec("MULTIPLY", c["pos"], (0.12, 0.12, 1.0)), 1500, 2, 0.6, 0.0, 5)
        tex = N.add(N.mul(slub, 0.6), N.mul(weft, 0.4))
        w = N.mul(val("worn"), N.add(0.45, N.mul(c["big"], 0.9)))
        col = N.mix(N.mul(w, 0.62), col, (0.150, 0.190, 0.255))
        col = N.mix(N.mul(N.step(0.42, 0.74, tex), 0.50), col, (0.135, 0.170, 0.235))
        col = N.mix(N.mul(N.step(0.55, 0.30, tex), 0.45), col, (0.008, 0.012, 0.024))
        return col, r, met, N.bump(tex, 0.00035, 1.0, norm)

    surface("denim", (0.026, 0.040, 0.078), 0.0, 0.86, edge=(0.170, 0.205, 0.265), wear=0.30, ridge="ridge", dirt=0.45, dirt_color=(0.010, 0.012, 0.018), scratches=0, vary=0.18, tint=[(0.36, 0.13, "stand", (0.082, 0.066, 0.048), 0.62)],
            extra=stitched((0.0026, 0.0078), names=tuple("abcdef"), groove=0.0011, deep=0.0007, thread=(0.42, 0.205, 0.060), pitch=0.0042, fade=(0.135, 0.165, 0.22), extra=denim))


if __name__ == "__main__":
    fresh()
    folder, shots = sys.argv[1:3]
    cloth_materials()
    parts = jacket_parts(folder) + shirt() + jeans_parts(folder)
    for q, m in glove() + [(fingers(), "skin")] + boot():
        if q.name.startswith(("upper", "sole")) or m in ("eyelet", "lace"):
            place(q, points(q) + [HIP, 0, 0])
        k = mirror(q)
        parts += [(q, m), (k, m)]
    skin("skin")
    parts += build()
    n = 0
    for o, m in parts:
        dress(o, m if not isinstance(m, str) else MATS.get(m) or bpy.data.materials[m])
        n += sum(len(q.vertices) - 2 for q in o.data.polygons)
    print("triangles", n)
    for m in bpy.data.materials:
        for k in (m.node_tree.nodes if m.use_nodes else ()):
            if k.type == "AMBIENT_OCCLUSION":
                k.samples = 3
    k = sys.argv[3]
    t, s, v, r = dict(front=((0, 0.93, 0), (1.95, 1.95), (0.25, 0.08, 1), (1000, 1000)), back=((0, 0.93, 0), (1.95, 1.95), (-0.35, 0.15, -1), (1000, 1000)), chest=((0, 1.42, 0.05), 0.75, (0.3, 0.12, 1), (1000, 800)), sleeve=((0.55, 1.48, 0.03), 0.62, (0.25, 0.75, -0.45), (1000, 700)),
                      legs=((0, 0.45, 0), (1.0, 1.0), (0.45, 0.3, 1), (900, 900)))[k]
    studio(t, s, v, path=f"{shots}/fit_{k}.png", samples=16, res=r)
