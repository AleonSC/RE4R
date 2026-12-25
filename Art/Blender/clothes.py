"""The player's jacket and jeans: cut from a stocking of his body, then hung on him with Blender's cloth solver so the folds are real."""
import sys

import body
from kit import *
from kit import _apply, _object

B = body.load()
BONES = [str(b) for b in B["bones"]]
JOINT = {b: B["joints"][i] for i, b in enumerate(BONES)}
HIP, ANKLE, SHOULDER = JOINT["RightUpLeg"][0][0], JOINT["RightFoot"][0][1], JOINT["RightArm"][0][0]
HEM, WAIST, TAIL = body.SOLE + 0.056, 1.085, 1.005                          # jeans' hem and top, jacket's hem
CUFF = 0.031                                                                # sleeves end this far short of the wrist
WRIST = JOINT["RightHand"][0][0]


def piece(kinds, name, levels=0, weights=True):
    """Part of the body data as an object, with a vertex group for every bone."""
    f = B["f"][np.isin(B["g"], kinds)]
    u = np.unique(f)
    r = np.full(len(B["v"]), -1)
    r[u] = np.arange(len(u))
    me = bpy.data.meshes.new(name)
    me.from_pydata([V(*map(float, p)) for p in B["v"][u]], [], [tuple(int(a) for a in dict.fromkeys(q)) for q in r[f].tolist()])
    me.update()
    uv = me.uv_layers.new(name="UVMap")                                      # MakeHuman's own layout
    order = []
    for q, t in zip(f.tolist(), B["ft"][np.isin(B["g"], kinds)].tolist()):
        seen = {}
        for a, b in zip(q, t):
            seen.setdefault(a, b)
        order += seen.values()
    uv.data.foreach_set("uv", np.asarray(B["vt"][order], np.float32).ravel())
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if weights:
        for j, b in enumerate(BONES):
            w = B["w"][u, j]
            if w.max() > 0:
                g = o.vertex_groups.new(name=b)
                for i in np.nonzero(w > 0.001)[0]:
                    g.add([int(i)], float(w[i]), "REPLACE")
    if levels:
        m = o.modifiers.new("s", "SUBSURF")
        m.levels = m.render_levels = levels
        _apply(o)
    return o


def points(o):
    """An object's points in the game's axes."""
    a = np.empty(len(o.data.vertices) * 3, np.float32)
    o.data.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)[:, [0, 2, 1]].astype(float)


def place(o, p):
    o.data.vertices.foreach_set("co", np.asarray(p, np.float32)[:, [0, 2, 1]].ravel())
    o.data.update()


def outward(o):
    a = np.empty(len(o.data.vertices) * 3, np.float32)
    o.data.vertices.foreach_get("normal", a)
    return a.reshape(-1, 3)[:, [0, 2, 1]].astype(float)


def trim(o, at, no, region=None, snap=1e-6, tip=None):
    """
    Cuts away what's beyond a plane (game axes): only faces whose middle passes `region`, if given, and only what hangs
    together with the point nearest `tip`, if that's given.
    """
    bm = bmesh.new()
    bm.from_mesh(o.data)
    faces = [f for f in bm.faces if region is None or region(*[f.calc_center_median()[k] for k in (0, 2, 1)])]
    if tip is not None:
        a, d = V(*at), V(*no)
        ok = {f for f in faces if any((v.co - a).dot(d) > 0 for v in f.verts)}
        t = V(*tip)
        todo = [min(ok, key=lambda f: (f.calc_center_median() - t).length)]
        got = set(todo)
        while todo:
            f = todo.pop()
            for e in f.edges:
                for g in e.link_faces:
                    if g in ok and g not in got:
                        got.add(g)
                        todo.append(g)
        faces = list(got)
    geom = list({e for f in faces for e in (*f.edges, *f.verts)}) + faces
    bmesh.ops.bisect_plane(bm, geom=geom, dist=snap, plane_co=V(*at), plane_no=V(*no), clear_outer=True)
    bm.to_mesh(o.data)
    bm.free()
    return o


def attribute(o, name, values, kind="FLOAT"):
    a = o.data.attributes.get(name) or o.data.attributes.new(name, kind, "POINT")
    v = np.asarray(values, np.float32)
    a.data.foreach_set("value" if kind == "FLOAT" else "vector", v.ravel())
    return a


def read(o, name):
    a = o.data.attributes[name]
    k = 3 if a.data_type == "FLOAT_VECTOR" else 1
    v = np.empty(len(a.data) * k, np.float32)
    a.data.foreach_get("vector" if k == 3 else "value", v)
    return v.reshape(-1, 3) if k == 3 else v


def ramp(a, b, x):
    t = np.clip((np.asarray(x) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rough(p, scale, seed=0):
    """Smooth noise in about -1..1."""
    rng = np.random.default_rng(seed)
    out = np.zeros(len(p))
    for _ in range(9):
        out += np.sin(p @ (rng.normal(size=3) * scale) + rng.uniform(0, 6.3))
    return out / 4.5


def hang(o, colliders, pins, goal, frames=48, mass=0.35, stiff=30, bend=3.0, gravity=0.6, gap=0.0025, own=True, shear=12, substeps=7, air=1.0, settle=14):
    """
    Lets a garment settle. `pins`: how firmly each point is held (0..1), `goal`: where each held point has got to by the end.
    """
    s = bpy.context.scene
    s.frame_start, s.frame_end = 1, frames
    s.gravity = (0, 0, -9.81)
    start = points(o)
    o.shape_key_add(name="Basis")
    k = o.shape_key_add(name="end")
    k.data.foreach_set("co", np.asarray(goal, np.float32)[:, [0, 2, 1]].ravel())
    k.value = 0
    k.keyframe_insert("value", frame=2)
    k.value = 1
    k.keyframe_insert("value", frame=frames - settle)
    g = o.vertex_groups.new(name="__pin")
    for w in np.unique(np.round(pins, 2)):
        if w > 0:
            g.add(np.nonzero(np.round(pins, 2) == w)[0].tolist(), float(w), "REPLACE")
    for c in colliders:
        m = c.modifiers.new("c", "COLLISION")
        c.collision.thickness_outer = gap
        c.collision.thickness_inner = 0.02
        c.collision.cloth_friction = 12
        c.collision.damping = 0.6
    m = o.modifiers.new("cloth", "CLOTH")
    t = m.settings
    t.quality, t.mass, t.air_damping = substeps, mass, air
    t.tension_stiffness = t.compression_stiffness = stiff
    t.shear_stiffness, t.bending_stiffness = shear, bend
    t.tension_damping = t.compression_damping = t.shear_damping = 12
    t.bending_damping = 1.0
    t.vertex_group_mass = "__pin"
    t.pin_stiffness = 1.0
    t.effector_weights.gravity = gravity
    q = m.collision_settings
    q.use_collision, q.collision_quality, q.distance_min = True, 3, gap
    q.use_self_collision, q.self_distance_min, q.self_friction = own, gap * 1.1, 6
    m.point_cache.frame_start, m.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        s.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    e = o.evaluated_get(dg)
    a = np.empty(len(e.data.vertices) * 3, np.float32)
    e.data.vertices.foreach_get("co", a)
    p = a.reshape(-1, 3)[:, [0, 2, 1]].astype(float)
    o.modifiers.clear()
    o.shape_key_clear()
    o.vertex_groups.remove(o.vertex_groups["__pin"])
    place(o, p)
    for c in colliders:
        c.modifiers.clear()
    s.frame_set(1)
    print(f"  {o.name}: settled; moved {np.linalg.norm(p - start, axis=1).mean() * 1000:.1f} mm on average, {np.linalg.norm(p - start, axis=1).max() * 1000:.0f} at most", flush=True)
    return o


def relax(o, n, k=0.5, keep=None, hems=False):
    """A little smoothing, except where `keep` says. `hems`: open edges only follow themselves, so they don't creep."""
    p = points(o)
    e = np.empty(len(o.data.edges) * 2, np.int32)
    o.data.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    e = np.concatenate([e, e[:, ::-1]])                                      # (who moves, towards whom)
    if hems:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        rim = np.zeros(len(p), bool)
        rim[[v.index for v in bm.verts if v.is_boundary]] = True
        open_ = {(a.verts[i].index, a.verts[1 - i].index) for a in bm.edges if a.is_boundary for i in (0, 1)}
        bm.free()
        e = np.array([q for q in e.tolist() if not rim[q[0]] or tuple(q) in open_])
    c = np.maximum(np.bincount(e[:, 0], minlength=len(p)), 1).astype(float)
    w = k if keep is None else k * (1 - keep)[:, None]
    for _ in range(n):
        s = np.zeros_like(p)
        np.add.at(s, e[:, 0], p[e[:, 1]])
        p += w * (s / c[:, None] - p)
    place(o, p)
    return o


def dummy(boots=True):
    """What the clothes hang on: his body, with something the size of a boot round each shin."""
    c = piece([1], "dummy", 1, False)
    out = [c]
    if boots:
        for sd in (-1, 1):
            out.append(loft([dict(at=(sd * HIP, y, z), hw=w, hh=h, power=2.2, pitch=-90) for y, z, w, h in ((0.02, 0.03, 0.044, 0.10), (0.08, 0.02, 0.044, 0.085), (0.12, 0.0, 0.046, 0.060), (0.18, -0.008, 0.049, 0.057), (0.27, -0.012, 0.056, 0.062), (0.285, -0.012, 0.050, 0.055))], 32, 4))
    return out


def jeans():
    o = piece([1], "Jeans", 2)
    trim(o, (0, WAIST, 0), (0, 1, 0))
    trim(o, (0, HEM - 0.036, 0), (0, -1, 0))                                # cut long: the extra goes into the folds
    p = points(o)
    attribute(o, "rest", p, "FLOAT_VECTOR")
    x, y, z = p.T
    # cloth bridges the hollows of the body: smooth them out before giving it room
    edge = np.maximum(ramp(0.55, 0.45, y), ramp(WAIST - 0.03, WAIST - 0.005, y))
    relax(o, 45, 0.5, keep=edge)
    relax(o, 260, 0.5, keep=np.maximum(edge, 1 - ramp(0.075, 0.045, np.abs(x)) * ramp(0.86, 0.90, y) * ramp(0.02, -0.02, z)))
    q, n = points(o), outward(o)
    sd = np.sign(x)
    ease = 0.0060 + 0.0085 * ramp(1.05, 0.92, y)
    q = q + n * ease[:, None]
    # straight cut from the knee down: round and roomy, over the boots
    cx, cz = sd * HIP, -0.012 * ramp(0.60, 0.35, y) + 0.004 * ramp(0.75, 0.55, y) * ramp(0.35, 0.55, y)
    dx, dz = q[:, 0] - cx, q[:, 2] - cz
    r = np.hypot(dx, dz)
    want = np.interp(y, [0.10, 0.20, 0.45, 0.56, 0.70], [0.0790, 0.0785, 0.0770, 0.0760, 0.0700])
    r2 = np.maximum(r, r + (want - r) * ramp(0.72, 0.50, y))
    q[:, 0], q[:, 2] = cx + dx * r2 / r, cz + dz * r2 / r
    q += n * (rough(p, 55, 1) * 0.0014 + rough(p, 22, 5) * 0.0016)[:, None]
    place(o, q)
    cut = HEM - 0.036
    pins = np.where(y > WAIST - 0.035, 1.0, 0.0) + 0.9 * ramp(cut + 0.030, cut + 0.022, y)
    goal = q.copy()
    goal[:, 1] += 0.036 * (y < 0.5)
    goal[:, 2] += 0.004 * (y < 0.5)
    c = dummy()
    hang(o, c, pins, goal, mass=0.35, stiff=28, bend=1.1, gravity=0.8, frames=46, substeps=6)
    kill(*c)
    return relax(o, 1, 0.35)


def jacket():
    o = piece([1], "Jacket", 2)
    trim(o, (0, TAIL - 0.030, 0), (0, -1, 0))
    trim(o, (0, 1.600, 0.03), (0, 1, 0.28), lambda x, y, z: abs(x) < 0.12)
    for sd in (-1, 1):
        trim(o, (sd * (WRIST + 0.008), 0, 0), (sd, 0, 0), lambda x, y, z: abs(x) > 0.5)
    p = points(o)
    attribute(o, "rest", p, "FLOAT_VECTOR")
    x, y, z = p.T
    ax = np.abs(x)
    arm = ramp(SHOULDER - 0.02, SHOULDER + 0.07, ax)
    relax(o, 60, 0.5, keep=np.maximum(arm, np.maximum(ramp(1.52, 1.56, y), ramp(TAIL + 0.02, TAIL - 0.02, y))))
    q, n = points(o), outward(o)
    q = q + n * 0.0105
    # cut straight from the chest to the hem
    cz = np.interp(y, [1.00, 1.10, 1.25, 1.40], [0.018, 0.020, 0.018, 0.008])
    rx = np.interp(y, [0.98, 1.08, 1.20, 1.32, 1.42], [0.192, 0.184, 0.180, 0.180, 0.172])
    rz = np.interp(y, [0.98, 1.08, 1.20, 1.32, 1.42], [0.134, 0.130, 0.130, 0.132, 0.126])
    k = (np.abs(q[:, 0] / rx) ** 2.3 + np.abs((q[:, 2] - cz) / rz) ** 2.3) ** (1 / 2.3)
    grow = np.maximum(1.0, 1.0 / np.maximum(k, 0.3))
    grow = 1 + (grow - 1) * (1 - ramp(0.13, 0.19, ax) * ramp(1.28, 1.36, y)) * ramp(1.43, 1.33, y)
    q[:, 0], q[:, 2] = q[:, 0] * grow, cz + (q[:, 2] - cz) * grow
    # sleeves: a tube, narrowing to the cuff
    ey, ez = JOINT["RightArm"][0][1], JOINT["RightArm"][0][2]
    cy = ey + np.interp(ax, [0.2, 0.3, 0.45, 0.55, 0.65, 0.76], [-0.012, -0.010, -0.006, -0.006, -0.005, -0.003])
    dy, dz = q[:, 1] - cy, q[:, 2] - ez
    r = np.hypot(dy, dz)
    want = np.interp(ax, [0.20, 0.30, 0.46, 0.52, 0.62, 0.735, 0.79], [0.080, 0.0730, 0.0660, 0.0660, 0.0600, 0.0445, 0.0430])
    r2 = np.maximum(r, r + (want - r) * ramp(SHOULDER + 0.03, SHOULDER + 0.12, ax))
    q[:, 1], q[:, 2] = cy + dy * r2 / r, ez + dz * r2 / r
    # the front hangs flat between the pecs, the back spans the shoulder blades
    q += n * (rough(p, 30, 2) * 0.0020)[:, None]
    place(o, q)
    end = WRIST + 0.008
    pins = np.where(ax > end - 0.030, 1.0, 0.0) + np.where((y > 1.572) & (ax < 0.12), 1.0, 0.0) + np.where((y < TAIL - 0.030 + 0.034) & (ax < 0.4), 0.9, 0.0)
    goal = q.copy()
    goal[:, 0] -= np.sign(x) * (CUFF + 0.008) * (ax > 0.5)
    low = (y < 1.1) & (ax < 0.4)
    goal[:, 1] += 0.030 * low
    goal[:, 0] -= x * 0.03 * low                                             # the waistband draws in a little
    c = dummy(False)
    hang(o, c, pins, goal, mass=0.6, stiff=60, bend=14.0, gravity=0.7, gap=0.003, shear=35, frames=42, substeps=6)
    kill(*c)
    return relax(o, 2, 0.4)


if __name__ == "__main__":
    out = sys.argv[1]
    for n in sys.argv[2:]:
        fresh()
        o = dict(jeans=jeans, jacket=jacket)[n]()
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, n + ".blend"), compress=True)
        print(n, len(o.data.polygons), "faces")
