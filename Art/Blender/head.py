"""His head: skin, eyes, lashes, brows and a short, rough crop of dark hair."""
from wear import *
from kit import _apply, _object

AXIS = np.array([0.0, 1.72, 0.045])                                         # up the middle of the skull
STRIP = 0.115                                                                # how much of the head's texture is hair, at the bottom
CROWN = np.array([0.012, 1.832, 0.004])
LINE = [(0, 1.7960), (18, 1.7990), (34, 1.8010), (46, 1.7910), (57, 1.7680), (66, 1.7360), (73, 1.7060), (80, 1.7030), (86, 1.7420), (100, 1.7440), (113, 1.7220), (124, 1.6880), (150, 1.6560), (180, 1.6500)]


def over_line(p):
    """How far above the hairline (metres, below it is negative)."""
    a = np.degrees(np.arctan2(np.abs(p[:, 0]), p[:, 2] - AXIS[2]))
    return p[:, 1] - np.interp(a, *zip(*LINE)) - 0.0022 * rough(p, 260, 8)


def face():
    o = piece([0], "Head", 0)
    trim(o, (0, 1.548, 0), (0, -1, 0))
    bm = bmesh.new()                                                         # the arms' skin goes with it
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if abs(v.co.x) > 0.088], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()
    carry(o, "lips", "ears")
    m = o.modifiers.new("s", "SUBSURF")
    m.levels = m.render_levels = 1
    _apply(o)
    p = points(o)
    x, y, z = p.T
    ax = np.abs(x)
    lips, ears = read(o, "lips"), read(o, "ears")
    cheek = 1.6790 + 0.022 * ramp(0.115, 0.065, z) + 0.010 * ramp(0.150, 0.166, z) * ramp(0.020, 0.012, ax)
    beard = ramp(0.004, -0.007, y - cheek - 0.0025 * rough(p, 150, 3)) * ramp(1.588, 1.606, y + 0.05 * (0.13 - z)) * ramp(0.040, 0.058, z) * (1 - ramp(0.25, 0.6, lips)) * (1 - ramp(0.2, 0.6, ears))
    patch = np.exp(-((ax - 0.018) / 0.006) ** 2 - ((y - 1.6520) / 0.006) ** 2)    # thinner beside the chin
    beard = beard * (0.85 - 0.45 * patch)
    beard = np.maximum(beard, 0.95 * ramp(-0.0050, 0.0010, over_line(p)) * (1 - ramp(0.2, 0.6, ears)))
    attribute(o, "beard", beard)
    blood = 0.9 * np.exp(-(np.hypot(ax, y - 1.688) / 0.014) ** 2) * ramp(0.16, 0.175, z) + 0.55 * np.exp(-(np.hypot(ax - 0.048, y - 1.692) / 0.018) ** 2) * ramp(0.09, 0.13, z) + 0.7 * ramp(0.3, 0.8, ears)
    lid = np.exp(-(np.hypot((ax - 0.0300) / 1.5, y - 1.7280) / 0.0098) ** 2) * ramp(0.12, 0.14, z)
    attribute(o, "blood", np.clip(blood + 0.45 * lid, 0, 1))
    attribute(o, "nail", np.zeros(len(p)))
    return o


def eyes():
    o = piece([2, 3], "Eyes", 2)
    return o


def eye_material():
    def draw(N, c, col, r, met, norm):
        dx = N.math("SUBTRACT", N.math("ABSOLUTE", c["px"]), 0.0299)
        dy = N.math("SUBTRACT", c["py"], 1.7283)
        k = N.math("SQRT", N.add(N.mul(dx, dx), N.mul(dy, dy)))
        a = N.math("ARCTAN2", dx, dy)
        ray = N.noise(N.join(N.mul(a, 5.0), N.mul(k, 160.0), N.mul(N.math("SIGN", c["px"]), 3.0)), 1.6, 4, 0.65, 0.4, 3)
        vein = N.step(0.055, 0.0, N.cells(N.vec("ADD", c["pos"], N.vec("SCALE", N.join(c["mid"], c["fine"], c["mid"]), scale=0.004)), 420, "DISTANCE_TO_EDGE"))
        white = N.mix(N.mul(N.step(0.006, 0.0145, k), 0.62), (0.62, 0.58, 0.54), (0.50, 0.24, 0.19))
        white = N.mix(N.mul(vein, N.mul(N.step(0.0065, 0.013, k), 0.45)), white, (0.46, 0.10, 0.08))
        iris = N.mix(N.step(0.32, 0.70, ray), (0.052, 0.075, 0.070), (0.175, 0.215, 0.185))
        iris = N.mix(N.mul(N.step(0.0040, 0.0027, k), 0.75), iris, (0.165, 0.098, 0.040))
        iris = N.mix(N.step(0.0048, 0.0060, k), iris, (0.012, 0.016, 0.017))
        iris = N.mix(N.step(0.00245, 0.00215, k), iris, (0.002, 0.002, 0.002))
        shade = N.mul(N.step(1.7300, 1.7365, c["py"]), 0.55)                 # the upper lid's shadow
        col = N.mix(N.step(0.0063, 0.0058, k), white, iris)
        return N.mix(shade, col, (0.03, 0.02, 0.018)), 0.07, met, norm

    return surface("eye", (0.6, 0.6, 0.6), 0.0, 0.07, scratches=0, dirt=0, vary=0, extra=draw)


def spikes(roots, tips, bends, width, name, flat=0.45, segs=2, sides=3, out=None, strip=(0.0, 1.0, 24)):
    """
    Many tapered hairs or locks at once: from roots to tips, bulging by `bends` half way. Keeps where each point is along
    and across it. They share a strip of texture, from strip[0] to strip[1], as strip[2] different ones side by side.
    """
    n = len(roots)
    width = np.broadcast_to(width, (n,))
    d = tips - roots
    out = np.tile([0.0, 0.0, 1.0], (n, 1)) if out is None else out
    side = np.cross(d, out)
    side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
    P, F, A = [], [], []
    ring = segs * sides
    for s in range(segs):
        t = s / segs
        c = roots + d * t + bends * (4 * t * (1 - t))
        e = d + bends * (4 - 8 * t)
        e /= np.linalg.norm(e, axis=1, keepdims=True)
        up = np.cross(side, e)
        w = width * (1.0 - 0.35 * t) * (0.75 if s == 0 else 1.0)
        for k in range(sides):
            a = 2 * math.pi * k / sides + math.pi / 2
            P.append(c + side * (np.cos(a) * w)[:, None] + up * (np.sin(a) * w * flat)[:, None])
            A.append(np.stack([np.arange(n) * 0.37 + a * width * 0.8, np.full(n, t) * np.linalg.norm(d, axis=1), np.full(n, t)], -1))
    P.append(tips)
    A.append(np.stack([np.arange(n) * 0.37, np.linalg.norm(d, axis=1), np.ones(n)], -1))
    P, A = np.stack(P, 1), np.stack(A, 1)                                   # hairs, points, 3
    U = []                                                                   # each corner's place in its bit of the strip
    for s in range(segs - 1):
        for k in range(sides):
            a, b = s * sides + k, s * sides + (k + 1) % sides
            F.append((a, b, b + sides, a + sides))
            U += [(k / sides, s / segs), ((k + 1) / sides, s / segs), ((k + 1) / sides, (s + 1) / segs), (k / sides, (s + 1) / segs)]
    last = (segs - 1) * sides
    for k in range(sides):
        F.append((last + k, last + (k + 1) % sides, ring))
        U += [(k / sides, 1 - 1 / segs), ((k + 1) / sides, 1 - 1 / segs), ((k + 0.5) / sides, 1.0)]
    me = bpy.data.meshes.new(name)
    m = ring + 1
    co = P.reshape(-1, 3)[:, [0, 2, 1]]
    me.from_pydata(co.tolist(), [], [tuple(i * m + q for q in f) for i in range(n) for f in F])
    U = np.array(U)
    u0, u1, many = strip
    wide = (u1 - u0) / many
    uv = np.empty((n, len(U), 2), np.float32)
    uv[..., 0] = u0 + (np.arange(n) % many)[:, None] * wide + wide * (0.12 + 0.76 * U[:, 0])
    uv[..., 1] = STRIP * (0.04 + 0.90 * U[:, 1])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.ravel())
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    attribute(o, "strand", A.reshape(-1, 3), "FLOAT_VECTOR")
    return o


def brows(skin_):
    rng = np.random.default_rng(4)
    hit = bvh(skin_)
    R, T, C = [], [], []
    for sd in (-1, 1):
        for i in range(300):
            t = rng.uniform(0, 1) ** 0.9
            x = 0.0125 + 0.0420 * t
            mid = 1.7405 + 0.0070 * math.sin(min(t / 0.68, 1) * math.pi / 2) - 0.0075 * max(0, (t - 0.68) / 0.32) ** 1.4 * 0.8
            thick = 0.0046 * (1 - 0.62 * t) * min(1, 0.55 + t * 4)
            y = mid + rng.uniform(-1, 1) * thick
            if sd > 0 and abs(t - 0.74) < 0.035:                             # an old scar through one of them
                continue
            a = hit((sd * x, y, 0.3), (sd * x, y, 0.0))
            lean = np.interp(t, [0, 0.15, 0.5, 1], [68, 42, 18, -12]) + rng.normal(0, 9) - (y - mid) / max(thick, 1e-5) * 13
            l = np.interp(t, [0, 0.2, 0.7, 1], [0.0055, 0.0080, 0.0075, 0.0050]) * rng.uniform(0.75, 1.15)
            dv = np.array([sd * math.cos(math.radians(lean)), math.sin(math.radians(lean)), 0]) * l
            b = hit((*(a + dv)[:2], 0.3), (*(a + dv)[:2], 0.0))
            R.append(a - [0, 0, 0.0004])
            T.append(b + [0, 0, 0.0005])
            C.append([0, 0, 0.0011])
    return spikes(np.array(R), np.array(T), np.array(C), rng.uniform(0.00030, 0.00046, len(R)), "Brows", 0.7, 2, strip=(0.80, 0.90, 10))


def lashes():
    f = B["f"][B["g"] == 4]
    v = B["v"].astype(float)
    rng = np.random.default_rng(5)
    R, T, C = [], [], []
    for q in f:
        p = v[q]
        eye = np.array([np.sign(p[:, 0].mean()) * 0.0297, 1.7281, 0.136])
        k = np.argsort(np.linalg.norm(p - eye, axis=1))
        near = [i for i in range(4) if i in k[:2]]
        if (near[1] - near[0]) % 4 not in (1, 3):
            continue
        a, b = (near[0], near[1]) if (near[1] - near[0]) % 4 == 1 else (near[1], near[0])
        A0, A1, B1, B0 = p[a], p[b], p[(b + 1) % 4], p[(b + 2) % 4]
        lower = p[:, 1].mean() < 1.7281
        for _ in range(3 if lower else 6):
            t = rng.uniform(0, 1)
            r, e = A0 * (1 - t) + A1 * t, B0 * (1 - t) + B1 * t
            l = 0.62 if lower else 0.95
            R.append(r)
            T.append(r + (e - r) * l * rng.uniform(0.75, 1.0) + rng.normal(0, 0.0003, 3))
            C.append([0, 0.0004 if lower else -0.0010, 0.0004])
    return spikes(np.array(R), np.array(T), np.array(C), np.full(len(R), 0.00020), "Lashes", 0.9, 1, strip=(0.90, 1.0, 10))


def hair(skin_):
    """A cap of hair lying on the skull, and locks over it."""
    rng = np.random.default_rng(12)
    cap = skin_.copy()
    cap.data = skin_.data.copy()
    cap.name = "Hair"
    bpy.context.scene.collection.objects.link(cap)
    p = points(cap)
    over = over_line(p)
    drop = (over < -0.0035) | (read(cap, "ears") > 0.25) | ((np.abs(p[:, 0]) > 0.0795) & (p[:, 1] < 1.757) & (p[:, 2] < 0.075))
    bm = bmesh.new()
    bm.from_mesh(cap.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(drop)[0]], context="VERTS")
    bm.to_mesh(cap.data)
    bm.free()
    m = cap.modifiers.new("s", "SUBSURF")
    m.levels = m.render_levels = 1
    _apply(cap)
    p, n = points(cap), outward(cap)
    over = over_line(p)
    y, z = p[:, 1], p[:, 2]

    def tall(p):
        return 0.0022 + 0.0100 * ramp(1.765, 1.822, p[:, 1]) + 0.0035 * ramp(1.800, 1.825, p[:, 1]) * ramp(0.04, 0.13, p[:, 2])

    a = np.arctan2(p[:, 0] - CROWN[0], p[:, 2] - CROWN[2])
    far = np.linalg.norm(p - CROWN, axis=1)
    lie = np.stack([a * 0.09, far, np.zeros(len(p))], -1)
    lumps = np.sin(a * 46 + 5 * rough(p, 60, 2)) * 0.5 + 0.5 * rough(np.stack([a * 0.3, far * 0.12, 0 * a], -1), 330, 6)
    h = tall(p)
    place(cap, p + n * (h * ramp(-0.003, 0.011, over) * (0.80 + 0.22 * lumps) - 0.0006 * ramp(0.002, -0.003, over))[:, None])
    attribute(cap, "strand", lie, "FLOAT_VECTOR")
    # locks
    f = np.array([list(q.vertices)[:3] for q in cap.data.polygons])
    pp, nn, ov = p, n, over
    area = np.array([q.area for q in cap.data.polygons])
    top = ramp(1.755, 1.800, pp[f[:, 0], 1])
    wt = area * (0.55 + 1.5 * top) * (ov[f[:, 0]] > 0.0005)
    pick = rng.choice(len(f), 1150, p=wt / wt.sum())
    u = rng.dirichlet([1, 1, 1], len(pick))
    r = (pp[f[pick]] * u[..., None]).sum(1)
    nr = (nn[f[pick]] * u[..., None]).sum(1)
    nr /= np.linalg.norm(nr, axis=1, keepdims=True)
    # which way it lies: away from the crown, forward on top and a little to one side
    flow = r - CROWN
    flow += np.array([0.020, 0, 0.050]) * ramp(1.785, 1.815, r[:, 1])[:, None]
    flow += rng.normal(0, 0.016, flow.shape)
    flow -= nr * (flow * nr).sum(1, keepdims=True)
    flow /= np.linalg.norm(flow, axis=1, keepdims=True)
    t = ramp(1.765, 1.815, r[:, 1])
    front = ramp(0.105, 0.135, r[:, 2]) * t
    l = (0.0095 + 0.0190 * t + 0.0060 * front) * rng.uniform(0.75, 1.25, len(r))
    lift = tall(r) * (0.95 + 0.35 * rng.uniform(0, 1, len(r))) + 0.0045 * front
    edge = ramp(0.0, 0.010, over_line(r))
    root = r + nr * (tall(r) * 0.35 * edge - 0.0004)[:, None]
    tip = r + flow * l[:, None] + nr * (lift * (0.55 + 0.45 * edge))[:, None] - np.array([0, 0.0030, 0]) * front[:, None]
    # tips follow the skull round
    hit = bvh(skin_)
    for i in range(len(tip)):
        c = np.array([0, min(max(tip[i, 1], 1.70), 1.765), 0.045])
        s = hit(c + unit(tip[i] - c) * 0.3, c)
        gap = np.linalg.norm(tip[i] - c) - np.linalg.norm(s - c)
        want_ = lift[i] * 0.75
        tip[i] = s + unit(tip[i] - c) * (want_ if gap < want_ else min(gap, want_ * 1.8))
    bend = nr * (l * 0.10 + 0.0012 * t)[:, None]
    locks = spikes(root, tip, bend, (0.0016 + 0.0016 * t) * rng.uniform(0.75, 1.2, len(r)), "Locks", 0.55, 3, 3, nr, (0.0, 0.80, 32))
    return cap, locks


def hair_material(name="hair", base=(0.030, 0.0195, 0.0125)):
    def draw(N, c, col, r, met, norm):
        v = N.new("ShaderNodeAttribute", attribute_name="strand").outputs["Vector"]
        a, l, t = N.split(v)
        s = N.noise(N.join(N.mul(a, 1.0), N.mul(l, 0.030), 0.0), 2300, 3, 0.6, 0.0, 2)
        w = N.noise(N.join(N.mul(a, 1.0), N.mul(l, 0.06), 0.0), 420, 3, 0.5, 0.0, 6)
        col = N.mix(N.step(0.42, 0.75, s), col, (0.088, 0.058, 0.036))
        col = N.mix(N.mul(N.step(0.58, 0.32, w), 0.75), col, (0.006, 0.004, 0.003))
        col = N.mix(N.mul(N.step(0.72, 0.80, N.noise(N.join(a, 0.0, 0.0), 700, 1, 0.5, 0.0, 9)), 0.12), col, (0.19, 0.165, 0.145))    # a grey one here and there
        norm = N.bump(N.add(s, N.mul(w, 0.8)), 0.00045, 1.0, norm)
        return col, N.add(0.50, N.mul(s, 0.20)), met, norm

    return surface(name, base, 0.0, 0.5, scratches=0, dirt=0.55, dirt_color=(0.004, 0.003, 0.002), vary=0.15, extra=draw)


def dress(o, m):
    if "stand" not in o.data.attributes:
        attribute(o, "stand", points(o)[:, 1])                               # how high it is, for the dust off the road
    o.data.materials.clear()
    o.data.materials.append(m)
    o.data.polygons.foreach_set("material_index", np.zeros(len(o.data.polygons), np.int32))
    o.data.shade_smooth()
    return o


def build():
    """Everything above the collar as [(object, material)]."""
    s = face()
    cap, locks = hair(s)
    dark = hair_material()
    return [(s, skin("face", True)), (eyes(), eye_material()), (brows(s), dark), (lashes(), dark), (cap, dark), (locks, dark)]


if __name__ == "__main__":
    fresh()
    parts = build()
    for o, m in parts:
        dress(o, m)
    print({o.name: sum(len(q.vertices) - 2 for q in o.data.polygons) for o, _ in parts})
    for m in bpy.data.materials:
        for k in (m.node_tree.nodes if m.use_nodes else ()):
            if k.type == "AMBIENT_OCCLUSION":
                k.samples = 4
    k = sys.argv[2]
    v = dict(a=(-0.55, 0.08, 1), b=(1, 0.15, 0.25), c=(0.12, 0.05, 1), d=(-0.6, 0.6, -1))[k]
    t = (0, 1.715, 0.07) if k != "c" else (0, 1.715, 0.12)
    studio(t, 0.30 if k != "c" else 0.17, v, path=f"{sys.argv[1]}/head_{k}.png", samples=20, res=(800, 800))
