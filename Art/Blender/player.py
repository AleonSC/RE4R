"""
The player: a rigged full body, and the arms and legs seen in first person.

    python clothes.py CLOTH jeans jacket                 hangs the clothes (minutes)
    python player.py CLOTH PARTS jacket|legs|head|arm|leg  models, bakes and thins out one set of parts
    python player.py CLOTH PARTS rig limbs                 puts them together: Player.fbx, Player.blend; PlayerArm*.fbx, PlayerLeg*.fbx
"""
import time

from outfit import *
from outfit import _apply, _object

HERE = os.path.dirname(os.path.abspath(__file__))
SIZES = dict(jacket=2048, legs=2048, head=2048, arm=2048, leg=1024)
SETS = dict(jacket="PlayerJacket", legs="PlayerLegs", head="PlayerHead", arm="PlayerArm", leg="PlayerLeg")


# ---------------------------------------------------------------------------------------------- bones


def share(o, table):
    """Sets bone weights from {bone: value for each point}: the four strongest, adding up to one."""
    names = list(table)
    w = np.stack([np.broadcast_to(table[k], (len(o.data.vertices),)) for k in names], -1).astype(float)
    if len(names) > 4:
        w[w < np.sort(w, axis=1)[:, -4:-3]] = 0
    w[w < 0.01] = 0
    s = w.sum(1, keepdims=True)
    assert (s > 0).all(), f"{o.name}: {int((s <= 0).sum())} points follow no bone"
    w /= s
    o.vertex_groups.clear()
    for j, k in enumerate(names):
        i = np.nonzero(w[:, j])[0]
        if len(i):
            g = o.vertex_groups.new(name=k)
            for a, v in zip(i.tolist(), w[i, j].tolist()):
                g.add([a], v, "REPLACE")
    return o


def shares(o):
    t = {g.name: np.zeros(len(o.data.vertices)) for g in o.vertex_groups}
    names = {g.index: g.name for g in o.vertex_groups}
    for i, v in enumerate(o.data.vertices):
        for g in v.groups:
            t[names[g.group]][i] = g.weight
    return t


def foot_bones(o, shin, foot, toe=None):
    y, z = points(o)[:, 1:].T
    up = ramp(ANKLE - 0.012, ANKLE + 0.055, y)
    k = ramp(JOINT["RightToeBase"][0][2] - 0.016, JOINT["RightToeBase"][0][2] + 0.016, z) if toe else 0 * y
    t = {shin: up, foot: (1 - up) * (1 - k)}
    if toe:
        t[toe] = (1 - up) * k
    return share(o, t)


def armature(name, bones):
    """`bones`: {name: (head, tail, parent)} in the game's axes."""
    a = bpy.data.objects.new(name, bpy.data.armatures.new(name))
    bpy.context.scene.collection.objects.link(a)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = a
    a.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (h, t, _) in bones.items():
        b = a.data.edit_bones.new(n)
        b.head, b.tail = V(*map(float, h)), V(*map(float, t))
    for n, (_, _, p) in bones.items():
        if p:
            a.data.edit_bones[n].parent = a.data.edit_bones[p]
    bpy.ops.object.mode_set(mode="OBJECT")
    a.show_in_front = True
    a.data.display_type = "STICK"
    return a


def bind(a, objs):
    for o in objs:
        o.parent = a
        m = o.modifiers.new("Armature", "ARMATURE")
        m.object = a


# ---------------------------------------------------------------------------------------------- the sets of parts
# Each is a list of (object, material, how to unwrap it, how much texture it gets, how many triangles to leave)


def halves(o, z0, legs=False):
    """Front and back (and which leg or sleeve), as a number for each face; hems turned in are apart."""
    c = np.empty(len(o.data.polygons) * 3, np.float32)
    o.data.polygons.foreach_get("center", c)
    x, z, y = c.reshape(-1, 3).T
    rim = np.zeros(len(x), np.int32)
    if "rim" in o.data.attributes:
        o.data.attributes["rim"].data.foreach_get("value", rim)
    if legs:
        k = (x > 0) * 2 + (z > z0)
    else:
        arm = np.abs(x) > 0.214 - (1.53 - y) * 0.24
        k = np.where(arm, 2 + 2 * (x > 0) + (z > ARM_Z), z > z0)
    return k + 10 * rim


def jacket_set(cloth):
    out = []
    for i, (o, m) in enumerate(jacket_parts(cloth)):
        out.append((o, m, halves(o, 0.012), 1.0, 26000) if i == 0 else (o, m, "smart", 1.5 if m == "steel" else 1.1, 0.3 if m == "leather" else 0.45))
    for o, m in shirt():
        weigh(o, out[0][0])
        out.append((o, m, halves(o, 0.03), 0.7, 900))
    return out


def boot_set(toe=True):
    out = []
    for o, m in boot():
        if o.name.startswith("upper"):
            trim(o, (0, 0.225, 0), (0, 1, 0))                         # what's inside the trouser leg isn't needed
        place(o, points(o) + [HIP, 0, 0])
        foot_bones(o, "RightLeg", "RightFoot", "RightToeBase" if toe else None)
        n = dict(bootleather=5200, sole=2600, lace=0.45, eyelet=0.5)[m]
        out.append((o, m, "smart", dict(bootleather=1.3, sole=0.8).get(m, 1.0), n))
    return out


def legs_set(cloth):
    o, m = jeans_parts(cloth)[0]
    return [(o, m, halves(o, -0.005, True), 1.0, 17000)] + boot_set()


def hand_set(budget=9000):
    out = glove()
    g = out[0][0]
    f = fingers()
    for q, _ in out[1:]:
        weigh(q, g)
    return [(g, "glove", "smart", 1.3, budget)] + [(q, m, "smart", 1.1, 0.6) for q, m in out[1:]] + [(f, "skin", "smart", 1.3, int(budget * 0.7))]


def seen(o, rays=48, near=()):
    """Drops faces from which there's no way out (the inside of the mouth, behind the eyes)."""
    from mathutils.bvhtree import BVHTree

    bm = bmesh.new()
    bm.from_mesh(o.data)
    all_ = bm.copy()
    for q in near:
        all_.from_mesh(q.data)
    t = BVHTree.FromBMesh(all_)
    all_.free()
    rng = np.random.default_rng(1)
    d = rng.normal(size=(rays, 3))
    d = [Vector(v / np.linalg.norm(v)) for v in d]
    ok = set()
    for f in bm.faces:
        c = f.calc_center_median() + f.normal * 0.0002
        if any(v.dot(f.normal) > 0.05 and t.ray_cast(c, v, 0.4)[0] is None for v in d):
            ok.add(f)
    for _ in range(2):
        ok |= {g for f in ok for e in f.edges for g in e.link_faces}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in ok], context="FACES")
    bm.to_mesh(o.data)
    bm.free()
    return o


def head_set(_):
    out = []
    parts = build()
    s = parts[0][0]
    seen(s, near=[parts[1][0]])
    e = parts[1][0]
    bm = bmesh.new()
    bm.from_mesh(e.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < 0.1355], context="VERTS")
    bm.to_mesh(e.data)
    bm.free()
    p = points(s)                                                            # nor the scalp under the hair
    bm = bmesh.new()
    bm.from_mesh(s.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero((over_line(p) > 0.018) & (read(s, "ears") < 0.05) & ~((np.abs(p[:, 0]) > 0.070) & (p[:, 1] < 1.765)))[0]], context="VERTS")
    bm.to_mesh(s.data)
    bm.free()
    even(s, points(s)[:, 0])
    for o, m in parts:
        n = o.name.split(".")[0]
        if n != "Head":
            share(o, {"Head": np.ones(len(o.data.vertices))})
        how = dict(Head="own", Eyes="smart", Hair=(points(o)[[q.vertices[0] for q in o.data.polygons], 0] > 0).astype(int)).get(n, "strip")
        out.append((o, m, how, dict(Head=2.1, Eyes=3.0, Hair=0.9).get(n, 1), dict(Head=17000, Eyes=0.5, Hair=5000).get(n, 1.0)))
    return out + hand_set()


def dome(o, near, step, rounds=5):
    """Closes the open edge whose points pass `near`, bulging along `step`."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    ring = [e for e in bm.edges if e.is_boundary and all(near(v.co.x, v.co.z, v.co.y) for v in e.verts)]
    vs = list({v for e in ring for v in e.verts})
    c = sum((v.co for v in vs), Vector((0, 0, 0))) / len(vs)
    step = V(*step)
    for i in range(1, rounds + 1):
        a0, a = (i - 1) / rounds * math.pi / 2, i / rounds * math.pi / 2
        r = bmesh.ops.extrude_edge_only(bm, edges=ring)
        ring = [g for g in r["geom"] if isinstance(g, bmesh.types.BMEdge) and g.is_boundary]
        for v in {v for e in ring for v in e.verts}:
            flat = v.co - c - step * math.sin(a0)
            v.co = c + step * math.sin(a) + flat * (max(math.cos(a), 0.04) / max(math.cos(a0), 0.04))
    bmesh.ops.holes_fill(bm, edges=ring, sides=0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    return o


def arm_set(cloth):
    """The right arm in the hand's own space, on the bones the game's arms use."""
    out = []
    for i, (o, m) in enumerate(jacket_parts(cloth)):
        if points(o)[:, 0].max() < 0.45:
            kill(o)
            continue
        if i == 0:
            trim(o, (0.245, 0, 0), (-1, 0, 0))
            dome(o, lambda x, y, z: x < 0.2455, (-0.045, 0, 0))
        k = halves(o, 0.0) if i == 0 else "smart"
        out.append((o, m, k, 1.0 if i == 0 else 1.2, 15000 if i == 0 else 0.6))
    out += hand_set(12000)
    for o, *_ in out:
        t = shares(o)
        q = to_hand(points(o))
        z, elbow = q[:, 2], -0.27
        w = {f"{d}{k}": t.get(f"RightHand{d}{k}", 0 * z) for d in body.DIGITS for k in (1, 2, 3)}
        rest = np.maximum(1 - sum(w.values()), 0)
        wrist = ramp(0.012, -0.034, z)
        upper, twist = ramp(elbow + 0.055, elbow - 0.055, z), ramp(elbow + 0.03, -0.07, z)
        far = z < -0.034
        w["Hand"] = np.where(far, 0, rest * (1 - wrist))
        w["Twist"] = np.where(far, (1 - upper) * twist, rest * wrist)
        w["Fore"] = np.where(far, (1 - upper) * (1 - twist), 0)
        w["Upper"] = np.where(far, upper, 0)
        share(o, w)
        place(o, q)
    return out


def leg_set(cloth):
    """The right leg from the hip: z down it, y out of the front."""
    o, m = jeans_parts(cloth)[0]
    # the right half, by where it was cut from (the legs touch where they hang), kept on its own side
    trim(o, (0, 1.012, 0), (0, 1, 0))
    r = read(o, "rest")[:, 0]
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(r < -1e-4)[0]], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()
    x, y, _ = points(o).T
    relax(o, 90, 0.5, 1 - ramp(0.085, 0.045, x) * ramp(0.80, 0.86, y) * (y < 1.0118), True)     # no creases where it'll be closed
    bm = bmesh.new()
    bm.from_mesh(o.data)
    for v in bm.verts:
        v.co.x = max(v.co.x, 0.003)
    top = 1.012 - 1e-4
    ring = [e for e in bm.edges if e.is_boundary and all(v.co.z > 0.7 for v in e.verts)]
    lid = [e for e in ring if all(v.co.z > top for v in e.verts)]
    fly = [e for e in ring if e not in lid]
    for e in fly:
        for v in e.verts:
            v.co.x = 0.003
    ends = [v for v in {v for e in lid for v in e.verts} if any(e in fly for e in v.link_edges)]
    assert len(ends) == 2, len(ends)
    across = bm.edges.new(ends)
    mark = bm.faces.layers.int["rim"]
    for i, loop in enumerate((lid, fly)):                                    # two flat faces: on top, and where the other leg would be
        r = bmesh.ops.triangle_fill(bm, edges=[*loop, across], use_beauty=True)
        for g in r["geom"]:
            if isinstance(g, bmesh.types.BMFace):
                g[mark] = 2 + i
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    y = points(o)[:, 1]
    knee = JOINT["RightLeg"][0][1]
    shin = ramp(knee + 0.075, knee - 0.075, y)
    share(o, {"Thigh": 1 - shin, "Shin": shin})
    out = [(o, m, halves(o, -0.005, True), 1.0, 9000)]
    for q, *r in boot_set(False):
        t = shares(q)
        none = np.zeros(len(q.data.vertices))
        share(q, {"Shin": t.get("RightLeg", none), "Foot": t.get("RightFoot", none)})
        out.append((q, *r))
    for q, *_ in out:
        x, y, z = points(q).T
        attribute(q, "stand", y)                                             # (it's laid along z here, but the dust is for its hem and boot)
        place(q, np.stack([x - HIP, z, JOINT["RightUpLeg"][0][1] - y], -1))
    return out


# ---------------------------------------------------------------------------------------------- unwrapping, baking, thinning


def flat_pack(parts, strip):
    """Unwraps the parts, sizes and packs their islands into one square, and joins them. Faces remember their part."""
    smart = []
    for i, (o, how, dens) in enumerate(parts):
        me = o.data
        a = me.attributes.new("part", "INT", "FACE")
        a.data.foreach_set("value", np.full(len(me.polygons), i, np.int32))
        if isinstance(how, str) and how in ("own", "strip"):
            continue
        for l in list(me.uv_layers):
            me.uv_layers.remove(l)
        me.uv_layers.new(name="UVMap")
        if isinstance(how, str):
            smart.append(o)
            continue
        bm = bmesh.new()
        bm.from_mesh(me)
        for e in bm.edges:
            e.seam = len({int(how[f.index]) for f in e.link_faces}) > 1
        bm.to_mesh(me)
        bm.free()
        only([o])
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.002)
        bpy.ops.object.mode_set(mode="OBJECT")
    if smart:
        only(smart)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.002, area_weight=0.3, correct_aspect=True, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    strips = [p[0] for p in parts if isinstance(p[1], str) and p[1] == "strip"]    # these are laid out already
    o = join([p[0] for p in parts if p[0] not in strips], "all")
    only([o])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    dens = np.array([p[2] for p in parts])
    uv = uvs(o) * dens[np.repeat(part_ids(o), loop_counts(o))][:, None]
    me = o.data
    me.calc_loop_triangles()
    t = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("loops", t)
    a, b, c = uv[t.reshape(-1, 3)].transpose(1, 0, 2)
    area = np.abs((b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0]).sum() / 2
    put_uvs(o, uv * math.sqrt(0.6 / area))                                   # about the size it'll end up, so the margins are too
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="AXIS_ALIGNED", margin_method="ADD", margin=0.0022, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    if strip:
        put_uvs(o, uvs(o) * [1, 1 - strip] + [0, strip])
    if strips:
        o = join([o, *strips], "all")
    uv = uvs(o)
    assert uv.min() > -1e-3 and uv.max() < 1.001, (uv.min(0), uv.max(0))
    return o


def only(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


def uvs(o):
    a = np.empty(len(o.data.loops) * 2, np.float32)
    o.data.uv_layers["UVMap"].data.foreach_get("uv", a)
    return a.reshape(-1, 2)


def put_uvs(o, a):
    o.data.uv_layers["UVMap"].data.foreach_set("uv", a.astype(np.float32).ravel())


def loop_counts(o):
    n = np.empty(len(o.data.polygons), np.int32)
    o.data.polygons.foreach_get("loop_total", n)
    return n


def part_ids(o):
    a = np.empty(len(o.data.polygons), np.int32)
    o.data.attributes["part"].data.foreach_get("value", a)
    return a


def thin(o, goals, hard):
    """Splits the joined mesh into its parts, thins each to its number of triangles (or fraction), and joins them again."""
    out = []
    for i, g in enumerate(goals):
        q = copy(o)
        bm = bmesh.new()
        bm.from_mesh(q.data)
        l = bm.faces.layers.int["part"]
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[l] != i], context="FACES")
        bmesh.ops.triangulate(bm, faces=bm.faces)
        n = len(bm.faces)
        bm.to_mesh(q.data)
        bm.free()
        r = g / n if g > 1 else g
        if r < 1:
            m = q.modifiers.new("d", "DECIMATE")
            m.ratio = r
            m.use_collapse_triangulate = True
        q.data.shade_smooth()
        _apply(q)
        if hard[i]:
            q.data.set_sharp_from_angle(angle=math.radians(50))
        w = q.modifiers.new("w", "WEIGHTED_NORMAL")
        w.mode = "FACE_AREA"
        w.weight = 50
        w.keep_sharp = True
        _apply(q)
        out.append(q)
    kill(o)
    return join(out, "thin")


def make(what, cloth, folder):
    t0 = time.time()
    fresh()
    cloth_materials()
    skin("skin")
    parts = dict(jacket=jacket_set, legs=legs_set, head=head_set, arm=arm_set, leg=leg_set)[what](cloth)
    for o, m, *_ in parts:
        dress(o, m if not isinstance(m, str) else MATS.get(m) or bpy.data.materials[m])
    print(f"{what}: modelled {time.time() - t0:.0f} s, {sum(len(q.vertices) - 2 for o, *_ in parts for q in o.data.polygons)} triangles", flush=True)
    hard = [m not in ("leather", "denim", "shirt", "glove", "skin", "bootleather") and isinstance(m, str) for _, m, *_ in parts]
    goals = [p[4] for p in parts]
    o = flat_pack([(o, how, d) for o, _, how, d, _ in parts], STRIP if what == "head" else 0.0)
    o.name = o.data.name = SETS[what]
    print(f"  unwrapped {time.time() - t0:.0f} s", flush=True)
    bake_maps(SETS[what], [o], SIZES[what])
    print(f"  baked {time.time() - t0:.0f} s", flush=True)
    o = thin(o, goals, hard)
    for a in list(o.data.attributes):
        if a.name not in ("position", "UVMap", "custom_normal", "sharp_face", "sharp_edge", "material_index") and not a.is_internal and not a.is_required:
            o.data.attributes.remove(a)
    share(o, shares(o))
    o.name = o.data.name = SETS[what]
    os.makedirs(folder, exist_ok=True)
    keep(os.path.join(folder, what + ".blend"))
    print(f"  {len(o.data.polygons)} triangles, {time.time() - t0:.0f} s", flush=True)


# ---------------------------------------------------------------------------------------------- putting it together


def keep(path):
    from build_weapons import keep as k

    k(path)


def fetch(folder, what):
    with bpy.data.libraries.load(os.path.join(folder, what + ".blend")) as (src, dst):
        dst.objects = [SETS[what]]
    o = dst.objects[0]
    bpy.context.scene.collection.objects.link(o)
    return o


def pick(o, test, name):
    """The faces whose middle passes, as a new object."""
    q = copy(o)
    c = np.empty(len(q.data.polygons) * 3, np.float32)
    q.data.polygons.foreach_get("center", c)
    x, z, y = c.reshape(-1, 3).T
    k = test(x, y, z)
    n = np.empty(len(q.data.loops) * 3, np.float32)
    q.data.corner_normals.foreach_get("vector", n)
    bm = bmesh.new()
    bm.from_mesh(q.data)
    l = [bm.loops.layers.float.new(f"n{i}") for i in range(3)]
    n = n.reshape(-1, 3)
    for f in bm.faces:
        for lp in f.loops:
            for i in range(3):
                lp[l[i]] = float(n[lp.index][i])
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not k[f.index]], context="FACES")
    bm.to_mesh(q.data)
    bm.free()
    renormal(q)
    q.name = q.data.name = name
    return q


def renormal(q):
    a = []
    for i in range(3):
        v = np.empty(len(q.data.loops), np.float32)
        q.data.attributes[f"n{i}"].data.foreach_get("value", v)
        a.append(v)
    for i in range(3):
        q.data.attributes.remove(q.data.attributes[f"n{i}"])
    q.data.normals_split_custom_set(np.stack(a, -1).tolist())


def other_side(o, name):
    """The left one, sharing the right one's texture."""
    q = copy(o)
    n = np.empty(len(q.data.loops) * 3, np.float32)
    q.data.corner_normals.foreach_get("vector", n)
    n = n.reshape(-1, 3) * [-1, 1, 1]
    p = points(q)
    place(q, p * [-1, 1, 1])
    a = [q.data.attributes.new(f"n{i}", "FLOAT", "CORNER") for i in range(3)]
    for i in range(3):
        a[i].data.foreach_set("value", n[:, i].astype(np.float32))
    q.data.flip_normals()
    renormal(q)
    for g in [g for g in q.vertex_groups if g.name.startswith("Left")]:
        q.vertex_groups.remove(g)
    for g in q.vertex_groups:
        g.name = g.name.replace("Right", "Left")
    q.name = q.data.name = name
    return q


def rig(folder):
    """The three sets on one skeleton with the usual humanoid names."""
    fresh()
    jacket, legs, head = (fetch(folder, k) for k in ("jacket", "legs", "head"))
    extra = {}                                                               # boots and hands were made once: give him the other ones
    for o, bones in ((legs, ("RightFoot", "RightToeBase")), (head, [b for b in BONES if b.startswith(("RightHand", "RightForeArm"))])):
        k = loose(o, bones)
        q = pick(o, lambda x, y, z: k, "side")
        extra[o.name] = other_side(q, "left")
        kill(q)
    legs, head = join([legs, extra["PlayerLegs"]], "Player_Legs"), join([head, extra["PlayerHead"]], "Player_Head")
    jacket.name = jacket.data.name = "Player_Jacket"
    objs = [jacket, legs, head]
    up = {str(b): str(p) for b, p in zip(B["bones"], B["parents"])}
    order = []
    while len(order) < len(BONES):
        order += [b for b in BONES if b not in order and (not up[b] or up[b] in order)]
    a = armature("Player", {b: (*JOINT[b], up[b]) for b in order})
    for o in objs:
        missing = {g.name for g in o.vertex_groups} - set(BONES)
        assert not missing, missing
    bind(a, objs)
    export(os.path.join(OUT, "Player.fbx"), [a, *objs], True)
    print("Player:", {o.name: len(o.data.polygons) for o in objs}, len(a.data.bones), "bones", flush=True)
    keep(os.path.join(HERE, "Player.blend"))


def limbs(folder):
    """The first-person arms and legs, on the game's own bones."""
    for what, name, bones in (("arm", "PlayerArm", arm_bones()), ("leg", "PlayerLeg", leg_bones())):
        for side in ("Right", "Left"):
            fresh()
            o = fetch(folder, what)
            if side == "Left":
                q = other_side(o, "q")
                kill(o)
                o = q
                bones = {n: (np.asarray(h) * [-1, 1, 1], np.asarray(t) * [-1, 1, 1], p) for n, (h, t, p) in bones.items()}
            o.name = o.data.name = f"{name}{side}_Mesh"
            a = armature(name + side, bones)
            bind(a, [o])
            export(os.path.join(OUT, f"{name}{side}.fbx"), [a, o], True)
            keep(os.path.join(folder, f"{name}{side}.blend"))
            print(name + side, len(o.data.polygons), "triangles", len(a.data.bones), "bones", flush=True)


def loose(o, bones):
    """For each face: does it belong to a separate piece that `bones` (among others) move? True for boots and gloves, not for jeans or face."""
    from collections import deque

    bm = bmesh.new()
    bm.from_mesh(o.data)
    t = shares(o)
    w = sum(t[b] for b in bones if b in t) > 0.3
    pos = {}
    for v in bm.verts:                                                       # pieces hold together where points coincide, split or not
        pos.setdefault(tuple(round(c, 6) for c in v.co), []).append(v)
    seen_, res = set(), np.zeros(len(bm.faces), bool)
    for s in bm.verts:
        if s in seen_:
            continue
        seen_.add(s)
        todo, got = deque([s]), [s]
        while todo:
            v = todo.popleft()
            for k in [e.other_vert(v) for e in v.link_edges] + pos[tuple(round(c, 6) for c in v.co)]:
                if k not in seen_:
                    seen_.add(k)
                    todo.append(k)
                    got.append(k)
        if np.mean([w[v.index] for v in got]) > 0.25 or np.mean([v.co.z for v in got]) < 0.30:
            for v in got:
                for f in v.link_faces:
                    res[f.index] = True
    bm.free()
    return res


def arm_bones():
    e, s = -0.27, -0.56
    b = {"Upper": ((0, 0, s), (0, 0, e), None), "Fore": ((0, 0, e), (0, 0, 0), "Upper"), "Twist": ((0, 0, e), (0, 0, -0.002), "Fore"), "Hand": ((0, 0, 0), (0, 0, 0.08), "Fore")}
    for d in body.DIGITS:
        j, _ = body.digit_joints(d)
        for k in range(3):
            b[f"{d}{k + 1}"] = (j[k], j[k + 1], f"{d}{k}" if k else "Hand")
    return b


def leg_bones():
    return {"Thigh": ((0, 0, 0), (0, 0, 0.46), None), "Shin": ((0, 0, 0.46), (0, 0, 0.92), "Thigh"), "Foot": ((0, 0, 0.92), (0, 0.13, 0.98), "Shin")}


if __name__ == "__main__":
    cloth, folder, *what = sys.argv[1:]
    for w in what:
        rig(folder) if w == "rig" else limbs(folder) if w == "limbs" else make(w, cloth, folder)
