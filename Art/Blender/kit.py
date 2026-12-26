"""
Modelling kit for the game's Blender models: shapes, materials, texture baking, FBX export and preview renders.

Everything is given in the game's own (Unity) axes and in metres: x right, y up, z where the weapon points.
`V` turns that into Blender's axes, and the FBX export turns it back, so a point at (0, 0.02, 0.16) here is at
(0, 0.02, 0.16) in Unity too.
"""
import math
import os
import random

import bpy  # first: it brings the other Blender modules with it
import addon_utils
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageFile, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(REPO, "Assets", "Resources", "Models")

addon_utils.enable("cycles")
addon_utils.enable("io_scene_fbx")


def V(x, y, z):
    return Vector((x, z, y))


def fresh():
    """An empty file, in metres."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    addon_utils.enable("cycles")
    addon_utils.enable("io_scene_fbx")
    s = bpy.context.scene
    s.unit_settings.system = "METRIC"
    s.unit_settings.scale_length = 1.0
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Medium High Contrast"
    MATS.clear()


# ---------------------------------------------------------------------------------------------- outlines


def fillet(pts, seg=5):
    """Rounds the corners of a closed outline. Points are (a, b) or (a, b, radius)."""
    n = len(pts)
    out = []
    for i in range(n):
        p = pts[i]
        r = p[2] if len(p) > 2 else 0.0
        c = Vector((p[0], p[1]))
        if r <= 0:
            out.append((c.x, c.y))
            continue
        a, b = Vector(pts[i - 1][:2]), Vector(pts[(i + 1) % n][:2])
        u, v = (a - c), (b - c)
        lu, lv = u.length, v.length
        u.normalize()
        v.normalize()
        ang = u.angle(v)
        if ang > math.pi - 0.02:
            out.append((c.x, c.y))
            continue
        cut = min(r / math.tan(ang / 2), lu * 0.49, lv * 0.49)
        rr = cut * math.tan(ang / 2)
        mid = (u + v).normalized() * (rr / math.sin(ang / 2)) + c
        s, e = c + u * cut - mid, c + v * cut - mid
        a0, a1 = math.atan2(s.y, s.x), math.atan2(e.y, e.x)
        d = (a1 - a0 + math.pi) % (2 * math.pi) - math.pi
        k = max(2, int(math.ceil(seg * abs(d) / (math.pi / 2))) + 1)
        for j in range(k + 1):
            t = a0 + d * j / k
            out.append((mid.x + math.cos(t) * rr, mid.y + math.sin(t) * rr))
    # drop doubles
    clean = []
    for q in out:
        if not clean or math.hypot(q[0] - clean[-1][0], q[1] - clean[-1][1]) > 1e-6:
            clean.append(q)
    if math.hypot(clean[0][0] - clean[-1][0], clean[0][1] - clean[-1][1]) < 1e-6:
        clean.pop()
    return clean


def spline(pts, per=6, closed=False):
    """Catmull-Rom through points of any dimension."""
    P = [np.array(p, float) for p in pts]
    n = len(P)
    out = []
    last = n if closed else n - 1
    for i in range(last):
        if closed:
            p0, p1, p2, p3 = P[(i - 1) % n], P[i], P[(i + 1) % n], P[(i + 2) % n]
        else:
            p1, p2 = P[i], P[i + 1]
            p0 = P[i - 1] if i > 0 else 2 * p1 - p2
            p3 = P[i + 2] if i + 2 < n else 2 * p2 - p1
        for j in range(per):
            t = j / per
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    if not closed:
        out.append(P[-1])
    return [tuple(q) for q in out]


# ---------------------------------------------------------------------------------------------- shapes


def _object(bm, name="part"):
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def rot(pitch=0.0, yaw=0.0, roll=0.0):
    """Unity's Quaternion.Euler(pitch, yaw, roll), as a function on (x, y, z)."""
    p, w, r = (math.radians(a) for a in (pitch, yaw, roll))

    def f(q):
        x, y, z = q
        x, y = x * math.cos(r) - y * math.sin(r), x * math.sin(r) + y * math.cos(r)
        y, z = y * math.cos(p) - z * math.sin(p), y * math.sin(p) + z * math.cos(p)
        x, z = x * math.cos(w) + z * math.sin(w), -x * math.sin(w) + z * math.cos(w)
        return x, y, z

    return f


def move(o, at=(0, 0, 0), pitch=0.0, yaw=0.0, roll=0.0, scale=1.0):
    """Turns a part about the origin, then shifts it. Both in game axes."""
    f = rot(pitch, yaw, roll)
    s = scale if isinstance(scale, (tuple, list)) else (scale,) * 3
    for v in o.data.vertices:
        x, y, z = f((v.co.x * s[0], v.co.z * s[1], v.co.y * s[2]))
        v.co = V(x + at[0], y + at[1], z + at[2])
    o.data.update()
    if s[0] * s[1] * s[2] < 0:
        o.data.flip_normals()
    return o


def copy(o):
    c = o.copy()
    c.data = o.data.copy()
    bpy.context.scene.collection.objects.link(c)
    return c


def mirror(o):
    """The same part on the other side of the weapon."""
    return move(copy(o), scale=(-1, 1, 1))


def side(profile, w, x=0.0, seg=5):
    """A side view, (z, y[, corner radius]), cut from a slab `w` thick across x."""
    pts = fillet(profile, seg)
    bm = bmesh.new()
    a = [bm.verts.new(V(x - w / 2, y, z)) for z, y in pts]
    b = [bm.verts.new(V(x + w / 2, y, z)) for z, y in pts]
    n = len(pts)
    bm.faces.new(a)
    bm.faces.new(b)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    return _object(bm)


def front(profile, z0, z1, seg=5, scale0=1.0, at0=(0, 0)):
    """A cross-section, (x, y[, corner radius]), pushed along z from z0 to z1. `scale0` tapers the z0 end round `at0`."""
    pts = fillet(profile, seg)
    bm = bmesh.new()
    a = [bm.verts.new(V(at0[0] + (x - at0[0]) * scale0, at0[1] + (y - at0[1]) * scale0, z0)) for x, y in pts]
    b = [bm.verts.new(V(x, y, z1)) for x, y in pts]
    n = len(pts)
    bm.faces.new(a)
    bm.faces.new(b)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    return _object(bm)


def top(profile, y0, y1, seg=5):
    """A plan view, (x, z[, corner radius]), from y0 up to y1."""
    pts = fillet(profile, seg)
    bm = bmesh.new()
    a = [bm.verts.new(V(x, y0, z)) for x, z in pts]
    b = [bm.verts.new(V(x, y1, z)) for x, z in pts]
    n = len(pts)
    bm.faces.new(a)
    bm.faces.new(b)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    return _object(bm)


def box(x, y, z, w, h, d, pitch=0.0, yaw=0.0, roll=0.0):
    """Same arguments as RE4WeaponLook.Box: middle, then full width, height and depth."""
    o = front([(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], -d / 2, d / 2)
    return move(o, (x, y, z), pitch, yaw, roll)


def lathe(profile, x=0.0, y=0.0, n=32, axis="z", at=0.0, closed=False):
    """
    Turned part. `profile` is (along, radius) from one end to the other; radius 0 closes an end, `closed` joins the
    last point to the first (tubes). Along z at (x, y); axis "x" or "y" stands it on that axis through the same names.
    """
    bm = bmesh.new()
    rings = []

    def place(l, r, t):
        c, s = math.cos(t) * r, math.sin(t) * r
        if axis == "z":
            return V(x + c, y + s, at + l)
        if axis == "x":
            return V(at + l, x + c, y + s)
        return V(x + c, at + l, y + s)

    for l, r in profile:
        if r <= 1e-7:
            rings.append([bm.verts.new(place(l, 0, 0))])
        else:
            rings.append([bm.verts.new(place(l, r, 2 * math.pi * i / n)) for i in range(n)])
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    for a, b in pairs:
        for i in range(n):
            j = (i + 1) % n
            q = [a[i % len(a)], a[j % len(a)], b[j % len(b)], b[i % len(b)]]
            f = []
            for v in q:
                if v not in f:
                    f.append(v)
            if len(f) > 2:
                try:
                    bm.faces.new(f)
                except ValueError:
                    pass
    if not closed:
        for r in (rings[0], rings[-1]):
            if len(r) > 1:
                bm.faces.new(r)
    return _object(bm)


def rod(x, y, z0, z1, r, n=24, axis="z"):
    return lathe([(z0, r), (z1, r)], x, y, n, axis)


def tube(x, y, z0, z1, r, inner, n=28, depth=None, axis="z"):
    """A bar with a hole in its z1 end, `depth` deep (right through if not given)."""
    if depth is None:
        return lathe([(z0, inner), (z0, r), (z1, r), (z1, inner)], x, y, n, axis, closed=True)
    return lathe([(z0, 0), (z0, r), (z1, r), (z1, inner), (z1 - depth, inner), (z1 - depth, 0)], x, y, n, axis)


def ring_section(hw, hh, power=2.0, n=28):
    """A squarish oval: power 2 is an ellipse, higher is boxier."""
    out = []
    for i in range(n):
        t = 2 * math.pi * i / n
        c, s = math.cos(t), math.sin(t)
        out.append((math.copysign(abs(c) ** (2 / power), c) * hw, math.copysign(abs(s) ** (2 / power), s) * hh))
    return out


def loft(sections, n=28, per=4, caps=True):
    """
    A smooth body through cross-sections along a path: each is dict(at=(x, y, z), hw, hh[, power, pitch, yaw, dent]).
    The section's height lies along y and its width along x before it is pitched.
    `sections` run along the path; `per` steps are put between each two.
    """
    keys = []
    for s in sections:
        keys.append((*s["at"], s["hw"], s["hh"], s.get("power", 2.4), s.get("pitch", 0.0), s.get("yaw", 0.0), s.get("egg", 0.0), s.get("flat", 0.0)))
    path = spline(keys, per) if per > 1 else keys
    bm = bmesh.new()
    rings = []
    for x, y, z, hw, hh, pw, pitch, yaw, egg, flat in path:
        f = rot(pitch, yaw)
        r = []
        for a, b in ring_section(max(hw, 1e-4), max(hh, 1e-4), max(pw, 1.6), n):
            a *= 1.0 + egg * b / max(hh, 1e-4)
            q = f((a, b, 0.0))
            r.append(bm.verts.new(V(q[0] + x, q[1] + y, q[2] + z)))
        rings.append(r)
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if caps:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    return _object(bm)


def wire(points, r, n=10, per=6, closed=False, flat=1.0):
    """A round bar bent through points; `flat` squashes it."""
    pts = [Vector(V(*p)) for p in (spline(points, per, closed) if per > 1 else points)]
    m = len(pts)
    bm = bmesh.new()
    rings = []
    up = None
    for i, p in enumerate(pts):
        a = pts[(i - 1) % m] if closed or i > 0 else p
        b = pts[(i + 1) % m] if closed or i < m - 1 else p
        d = (b - a).normalized()
        if up is None:
            up = d.orthogonal().normalized()
        up = (up - d * up.dot(d)).normalized()
        s = d.cross(up)
        rr = r(i / (m - 1)) if callable(r) else r
        rings.append([bm.verts.new(p + up * math.cos(2 * math.pi * k / n) * rr + s * math.sin(2 * math.pi * k / n) * rr * flat) for k in range(n)])
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    for a, b in pairs:
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if not closed:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    return _object(bm)


def ball(x, y, z, r, n=24, squash=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=n, v_segments=n // 2, radius=r)
    for v in bm.verts:
        v.co = Vector((v.co.x * squash[0], v.co.y * squash[2], v.co.z * squash[1])) + V(x, y, z)
    return _object(bm)


# ---------------------------------------------------------------------------------------------- cutting and joining


def _apply(o):
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    old = o.data
    o.modifiers.clear()
    o.data = me
    bpy.data.meshes.remove(old)
    return o


def kill(*objs):
    for o in objs:
        me = o.data
        bpy.data.objects.remove(o)
        if me and me.users == 0:
            bpy.data.meshes.remove(me)


def _bool(o, tools, op, keep=False):
    for t in tools:
        m = o.modifiers.new("b", "BOOLEAN")
        m.operation = op
        m.solver = "EXACT"
        m.object = t
        _apply(o)
    if not keep:
        kill(*tools)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=2e-5)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.5), verts=bm.verts, edges=bm.edges)
    bm.to_mesh(o.data)
    bm.free()
    return o


def cut(o, *tools, keep=False):
    return _bool(o, tools, "DIFFERENCE", keep)


def fuse(o, *tools, keep=False):
    return _bool(o, tools, "UNION", keep)


def common(o, *tools, keep=False):
    return _bool(o, tools, "INTERSECT", keep)


def slices(o, axis, at):
    """Extra edges round the part where x, y or z is each of `at`: keeps big faces with holes or teeth simple."""
    n = V(*[1.0 if a == axis else 0.0 for a in "xyz"])
    bm = bmesh.new()
    bm.from_mesh(o.data)
    for v in at:
        bmesh.ops.bisect_plane(bm, geom=[*bm.faces, *bm.edges, *bm.verts], dist=1e-7, plane_co=n * v, plane_no=n)
    bm.to_mesh(o.data)
    bm.free()
    return o


def bevel(o, w=0.0008, seg=2, angle=32):
    """Rounds the edges. Where that's too wide for the detail and faces fold over, it tries narrower."""
    me = o.data
    best, least = None, 1e9
    start = _folded(me)
    for k in (1.0, 0.6, 0.35, 0.2):
        c = copy(o)
        _bevel(c, w * k, seg if k > 0.5 else min(seg, 2), angle)
        bad = _folded(c.data)
        if bad < least - 1e-7:
            if best:
                kill(best)
            best, least = c, bad
        else:
            kill(c)
        if least <= start + 2e-7:
            break
    o.data = best.data
    bpy.data.objects.remove(best)
    bpy.data.meshes.remove(me)
    return o


def _folded(me):
    """How much area (square metres) is covered twice when the faces are split into triangles: a hole beside a narrow bridge filled in, say."""
    me.calc_loop_triangles()
    got = {}
    for t in me.loop_triangles:
        p = me.polygons[t.polygon_index]
        if len(p.vertices) > 4:
            got[p.index] = got.get(p.index, 0.0) + abs(t.normal.dot(p.normal)) * t.area
    return sum(max(0.0, a - me.polygons[i].area * 1.002) for i, a in got.items())


def _bevel(o, w, seg, angle):
    m = o.modifiers.new("v", "BEVEL")
    m.width = w
    m.segments = seg
    m.limit_method = "ANGLE"
    m.angle_limit = math.radians(angle)
    m.use_clamp_overlap = True
    m.miter_outer = "MITER_ARC"
    m.harden_normals = False
    return _apply(o)


def inflate(o, d):
    """Every point out along its normal."""
    n = [v.normal.copy() for v in o.data.vertices]
    for v, k in zip(o.data.vertices, n):
        v.co += k * d
    o.data.update()
    return o


def inlay(body, outline, face, proud=0.0008, at=(0, 0, 0), pitch=0.0, deep=0.004):
    """A panel that follows the side of `body`: its outline is (z, y[, r]) about `at`, `face` the side (-1 left, 1 right)."""
    c = inflate(copy(body), proud)
    k = move(side(outline, 0.05, face * (0.025 + deep)), (0, 0, 0), pitch)
    move(k, (0, at[1], at[2]))
    return common(c, k)


def join(objs, name):
    """One object from many, keeping their materials."""
    objs = [o for o in objs if o]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    o.data.name = name
    return o


# ---------------------------------------------------------------------------------------------- materials
# Each is a node tree that bakes down to colour, metalness, occlusion, smoothness and a normal map.

MATS = {}
AO_RAYS = 16           # fewer while drafting


class Nodes:
    """Shorthand for building a node tree."""

    def __init__(self, tree):
        self.t = tree
        self.x = 0

    def new(self, kind, **kw):
        n = self.t.nodes.new(kind)
        self.x += 40
        n.location = (self.x, -self.x % 400)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def put(self, sock, v):
        if v is None:
            return
        if hasattr(v, "is_output") or isinstance(v, bpy.types.NodeSocket):
            self.t.links.new(v, sock)
        elif isinstance(v, (tuple, list)):
            sock.default_value = (*v, 1.0) if len(v) == 3 and len(sock.default_value) == 4 else v
        else:
            sock.default_value = v

    def math(self, op, a, b=None, c=None, clamp=False):
        n = self.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, v in enumerate((a, b, c)):
            self.put(n.inputs[i], v)
        return n.outputs[0]

    def mul(self, a, b):
        return self.math("MULTIPLY", a, b)

    def add(self, a, b):
        return self.math("ADD", a, b)

    def step(self, lo, hi, x):
        n = self.new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        self.put(n.inputs["Value"], x)
        # falling steps are done by swapping the outputs
        if isinstance(lo, (int, float)) and isinstance(hi, (int, float)) and lo > hi:
            lo, hi = hi, lo
            n.inputs["To Min"].default_value, n.inputs["To Max"].default_value = 1.0, 0.0
        self.put(n.inputs["From Min"], lo)
        self.put(n.inputs["From Max"], hi)
        return n.outputs["Result"]

    def mix(self, f, a, b, blend="MIX"):
        n = self.new("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        self.put(n.inputs[0], f)
        self.put(n.inputs[6], a)
        self.put(n.inputs[7], b)
        return n.outputs[2]

    def lerp(self, f, a, b):
        n = self.new("ShaderNodeMix", data_type="FLOAT")
        self.put(n.inputs[0], f)
        self.put(n.inputs[2], a)
        self.put(n.inputs[3], b)
        return n.outputs[0]

    def vec(self, op, a, b=None, scale=None):
        n = self.new("ShaderNodeVectorMath", operation=op)
        self.put(n.inputs[0], a)
        if b is not None:
            self.put(n.inputs[1], b)
        if scale is not None:
            self.put(n.inputs["Scale"], scale)
        return n.outputs["Value"] if op in ("DOT_PRODUCT", "LENGTH", "DISTANCE") else n.outputs[0]

    def split(self, v):
        n = self.new("ShaderNodeSeparateXYZ")
        self.put(n.inputs[0], v)
        return n.outputs[0], n.outputs[1], n.outputs[2]

    def join(self, x, y, z):
        n = self.new("ShaderNodeCombineXYZ")
        for i, v in enumerate((x, y, z)):
            self.put(n.inputs[i], v)
        return n.outputs[0]

    def noise(self, p, scale, detail=4.0, rough=0.55, warp=0.0, seed=0.0):
        n = self.new("ShaderNodeTexNoise", noise_dimensions="4D")
        self.put(n.inputs["Vector"], p)
        n.inputs["W"].default_value = seed
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        n.inputs["Distortion"].default_value = warp
        return n.outputs["Fac"] if "Fac" in n.outputs else n.outputs[0]

    def cells(self, p, scale, feature="F1", rand=1.0):
        n = self.new("ShaderNodeTexVoronoi", feature=feature)
        self.put(n.inputs["Vector"], p)
        n.inputs["Scale"].default_value = scale
        n.inputs["Randomness"].default_value = rand
        return n.outputs["Distance"]

    def ao(self, dist, inside=False, name=""):
        n = self.new("ShaderNodeAmbientOcclusion", inside=inside, samples=AO_RAYS, only_local=False, label=name)
        n.inputs["Distance"].default_value = dist
        return n.outputs["AO"]

    def bump(self, height, dist, strength=1.0, normal=None):
        n = self.new("ShaderNodeBump")
        self.put(n.inputs["Height"], height)
        n.inputs["Distance"].default_value = dist
        n.inputs["Strength"].default_value = strength
        if normal is not None:
            self.put(n.inputs["Normal"], normal)
        return n.outputs[0]


def text_mask(lines, px=64, spacing=1.15, font="DejaVuSans-Bold.ttf", border=False):
    """White text on black, as a Blender image. Returns it with its width / height."""
    if isinstance(lines, str):
        lines = [lines]
    for p in ("/usr/share/fonts/truetype/dejavu/", "/usr/share/fonts/truetype/liberation/", ""):
        try:
            f = ImageFont.truetype(p + font, px)
            break
        except OSError:
            f = None
    if f is None:
        f = ImageFont.load_default(px)
    w = max(int(f.getlength(s)) for s in lines) + px
    h = int(px * spacing * len(lines)) + px // 2
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    for i, s in enumerate(lines):
        d.text((px // 2, px // 4 + int(i * px * spacing)), s, 255, font=f)
    if border:
        d.rectangle((3, 3, w - 4, h - 4), outline=255, width=max(3, px // 12))
    return np_image("text", np.asarray(im, np.float32)[::-1] / 255.0), w / h


def np_image(name, a, color=False):
    """A Blender image from an array, bottom row first."""
    h, w = a.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True, float_buffer=False)
    if not color:
        img.colorspace_settings.name = "Non-Color"
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = a[..., None] if a.ndim == 2 else a[..., :3]
    if a.ndim == 3 and a.shape[2] == 4:
        px[..., 3] = a[..., 3]
    img.pixels.foreach_set(px.ravel())
    img.pack()
    return img


class Mark:
    """Lettering on the side of a part: `face` is the side it's on (-1 left, 1 right, 2 top), engraved or painted."""

    def __init__(self, lines, z, y, height, face=-1, color=(0.75, 0.75, 0.72), deep=0.0, strength=0.9, border=False, flip=False, pitch=0.0):
        self.img, self.ratio = text_mask(lines, border=border)
        n = 1 if isinstance(lines, str) else len(lines)
        self.h = height * (n * 1.15 + 0.5)
        self.w = self.h * self.ratio
        self.z, self.y, self.face, self.color, self.deep, self.strength, self.pitch = z, y, face, color, deep, strength, pitch


def surface(name, base, metal=0.0, rough=0.5, *, edge=None, edge_rough=None, edge_metal=None, wear=0.5, wear_size=0.0011, dirt=0.35,
            dirt_color=(0.035, 0.028, 0.02), vary=0.12, grain=None, grain_size=0.0012, grain_depth=0.00015, scratches=0.25, wood=None,
            marks=(), glow=None, glow_power=3.0, dust=0.0, extra=None, tint=None, ridge=None):
    """
    A worn, handled surface.
    edge: colour rubbed bare along the corners. wear: how much of it, wear_size: how far in from the corner.
    ridge: a point attribute saying where it's worn, for cloth (whose own thinness would otherwise count as a corner).
    grain: None, "cast" (fine sand), "stipple", "checker" (cut diamonds), "knurl", "brush" (along z), "leather", "weave".
    """
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    N = Nodes(m.node_tree)
    m.node_tree.nodes.clear()
    out = N.new("ShaderNodeOutputMaterial")
    b = N.new("ShaderNodeBsdfPrincipled")
    N.t.links.new(b.outputs[0], out.inputs[0])
    geo = N.new("ShaderNodeNewGeometry")
    pos = geo.outputs["Position"]          # (x, z, y) in game terms
    nrm = geo.outputs["Normal"]
    px, pz, py = N.split(pos)
    nx, nz, ny = N.split(nrm)
    seed = (sum(ord(c) for c in name) % 97) * 0.37

    big = N.noise(pos, 28, 4, 0.55, 0.3, seed)
    mid = N.noise(pos, 160, 5, 0.6, 0.0, seed + 3)
    fine = N.noise(pos, 1100, 3, 0.6, 0.0, seed + 7)

    col = N.new("ShaderNodeRGB").outputs[0]
    col.default_value = (*base, 1)
    height, depth = None, 0.0

    if wood:
        # Long grain along `wood` ("z" for stocks, "y" for grips), rings showing where the part curves through them
        def along(k, slack=1.0):
            return N.vec("MULTIPLY", pos, (1.0, k, slack) if wood == "z" else (1.0, slack, k))

        warp = N.noise(along(0.045), 55, 3, 0.5, 0.0, seed)
        ring = N.math("FRACT", N.add(N.mul(N.add(px, N.mul(py if wood == "z" else pz, 0.55)), 95), N.mul(warp, 5.5)))
        ring = N.mul(N.step(0.0, 0.72, ring), N.step(1.0, 0.86, ring))
        streak = N.noise(along(0.03), 420, 5, 0.65, 0.4, seed + 5)
        pores = N.step(0.60, 0.70, N.noise(along(0.035), 1500, 2, 0.5, 0.0, seed + 9))
        dark = tuple(c * 0.34 for c in base)
        light = tuple(min(1, c * 1.42) for c in base)
        col = N.mix(ring, dark, col)
        col = N.mix(N.mul(N.step(0.42, 0.68, streak), 0.55), col, light)
        col = N.mix(N.mul(N.step(0.55, 0.35, streak), 0.5), col, dark)
        col = N.mix(N.mul(pores, 0.55), col, tuple(c * 0.22 for c in base))
        height, depth = N.math("SUBTRACT", N.mul(streak, 0.35), N.mul(pores, 0.8)), 0.00010

    col = N.mix(1.0, col, _grey(N, big, 1 - vary, 1 + vary), "MULTIPLY")
    col = N.mix(1.0, col, _grey(N, mid, 1 - vary * 0.6, 1 + vary * 0.6), "MULTIPLY")
    r = N.add(rough, N.mul(N.math("SUBTRACT", big, 0.5), 0.28))
    r = N.add(r, N.mul(N.math("SUBTRACT", mid, 0.5), 0.20))

    if grain == "cast":
        height, depth = N.add(fine, N.mul(mid, 0.6)), grain_depth
    elif grain == "brush":
        g = N.noise(N.vec("MULTIPLY", pos, (1.0, 0.02, 1.0)), 2600, 2, 0.5, 0.0, seed)
        height, depth = g, grain_depth
        r = N.add(r, N.mul(N.math("SUBTRACT", g, 0.5), 0.18))
    elif grain == "stipple":
        c = N.cells(pos, 1.0 / grain_size)
        height, depth = N.step(0.62, 0.12, c), grain_depth
        col = N.mix(N.mul(N.step(0.35, 0.65, c), 0.45), col, tuple(c * 0.45 for c in base))
    elif grain in ("checker", "knurl"):
        u = N.mul(N.add(pz, py), 0.7071 / grain_size)
        w = N.mul(N.math("SUBTRACT", N.mul(pz, 0.62), N.mul(py, 1.0)), 0.85 / grain_size)
        if grain == "knurl":                                                # round a bar along z
            a = N.mul(N.math("ARCTAN2", px, py), 7.0)
            u, w = N.add(N.mul(pz, 1 / grain_size), a), N.math("SUBTRACT", N.mul(pz, 1 / grain_size), a)
        tri = [N.math("ABSOLUTE", N.math("SUBTRACT", N.mul(N.math("FRACT", k), 2.0), 1.0)) for k in (u, w)]
        height = N.math("SUBTRACT", 1.0, N.math("MAXIMUM", *tri))
        height, depth = N.step(0.0, 0.55, height), grain_depth
        col = N.mix(N.mul(N.math("SUBTRACT", 1.0, height), 0.55), col, tuple(c * 0.25 for c in base))
    elif grain == "leather":
        c = N.cells(N.vec("ADD", pos, N.vec("SCALE", _color_noise(N, pos, 300), scale=0.0012)), 1.0 / grain_size, "DISTANCE_TO_EDGE")
        height = N.step(0.0, 0.16, c)
        col = N.mix(N.mul(N.math("SUBTRACT", 1.0, height), 0.4), col, tuple(k * 0.45 for k in base))
        height, depth = N.add(height, N.mul(mid, 1.2)), grain_depth
    elif grain == "weave":
        s = 2 * math.pi / grain_size
        a, c = N.math("SINE", N.mul(N.add(pz, N.mul(px, 0.3)), s)), N.math("SINE", N.mul(N.add(py, px), s))
        height, depth = N.mul(a, c), grain_depth
        col = N.mix(N.mul(N.step(0.2, -0.6, height), 0.4), col, tuple(k * 0.5 for k in base))

    met = N.new("ShaderNodeValue").outputs[0]
    met.default_value = metal

    # Hairline scratches, mostly lengthways
    if scratches > 0:
        s1 = N.noise(N.vec("ADD", N.vec("MULTIPLY", pos, (1.0, 0.05, 0.9)), (3.1, 0, 0)), 700, 1, 0.4, 0.15, seed + 1)
        s2 = N.noise(N.join(N.add(px, N.mul(pz, 0.8)), N.mul(N.math("SUBTRACT", pz, py), 0.06), N.add(py, N.mul(pz, 0.55))), 800, 1, 0.4, 0.1, seed + 2)
        line = N.add(N.step(0.70, 0.76, s1), N.step(0.71, 0.77, s2))
        line = N.mul(N.mul(line, N.step(0.45, 0.62, big)), scratches)
        line = N.math("MINIMUM", line, 1.0)
        bright = edge or tuple(min(1, c * 2.0 + 0.02) for c in base)
        col = N.mix(line, col, bright)
        r = N.lerp(line, r, 0.38 if metal > 0.4 else min(1, rough + 0.1))

    if edge is not None and wear > 0:
        if ridge:
            rim = N.new("ShaderNodeAttribute", attribute_name=ridge).outputs["Fac"]
        else:
            rim = N.math("SUBTRACT", 1.0, N.ao(wear_size, True, "RIM"))          # how much of the inside is near another face
        chip = N.math("SUBTRACT", N.add(N.mul(mid, 0.9), N.mul(big, 0.7)), 0.8)
        rim = N.step(0.50 - 0.36 * wear, 0.78 - 0.36 * wear, N.add(rim, N.mul(chip, 1.1)))
        rim = N.mul(rim, min(1.0, 0.45 + 0.5 * wear))
        col = N.mix(rim, col, edge)
        r = N.lerp(rim, r, edge_rough if edge_rough is not None else 0.32)
        met = N.lerp(rim, met, edge_metal if edge_metal is not None else (1.0 if metal > 0.4 else metal))

    if dirt > 0:
        hole = N.math("SUBTRACT", 1.0, N.ao(0.006, name="HOLE"))
        grime = N.mul(N.step(0.30, 0.85, N.add(hole, N.mul(N.math("SUBTRACT", mid, 0.5), 0.5))), dirt)
        col = N.mix(grime, col, dirt_color)
        r = N.lerp(grime, r, 0.85)
        met = N.lerp(grime, met, metal * 0.3)

    if dust > 0:
        lie = N.mul(N.step(0.1, 0.9, ny), N.step(0.45, 0.75, N.add(N.mul(big, 0.6), N.mul(mid, 0.45))))
        col = N.mix(N.mul(lie, dust), col, (0.30, 0.26, 0.20))
        r = N.lerp(N.mul(lie, dust), r, 0.9)

    norm = None
    for k in marks:
        a = math.radians(k.pitch)
        if k.face == 2:                                                      # read from above, along z
            u = N.add(N.mul(N.math("SUBTRACT", px, k.y), 1 / k.w), 0.5)
            v = N.add(N.mul(N.math("SUBTRACT", pz, k.z), 1 / k.h), 0.5)
            on = N.math("GREATER_THAN", ny, 0.6)
        else:
            dz, dy = N.math("SUBTRACT", pz, k.z), N.math("SUBTRACT", py, k.y)
            if k.pitch:
                dz, dy = N.add(N.mul(dz, math.cos(a)), N.mul(dy, math.sin(a))), N.math("SUBTRACT", N.mul(dy, math.cos(a)), N.mul(dz, math.sin(a)))
            # seen from the left (-x) the muzzle is on the viewer's left
            u = N.add(N.mul(dz, k.face / k.w), 0.5)
            v = N.add(N.mul(dy, 1 / k.h), 0.5)
            on = N.math("GREATER_THAN", N.mul(nx, float(k.face)), 0.6)
        t = N.new("ShaderNodeTexImage", image=k.img, extension="CLIP", interpolation="Cubic")
        N.put(t.inputs[0], N.join(u, v, 0.0))
        letter = N.mul(N.mul(t.outputs[0], t.outputs[1]), on)
        worn = N.mul(N.mul(letter, k.strength), N.step(0.25, 0.42, mid))
        col = N.mix(worn, col, k.color)
        r = N.lerp(worn, r, 0.6)
        if k.deep:
            norm = N.bump(letter, k.deep, 1.0, norm)
            norm.node.invert = True

    if tint:
        for lo, hi, axis, c, amount in tint:                                 # colour that comes in along an axis, or by a point attribute
            v = {"x": px, "y": py, "z": pz}.get(axis) or N.new("ShaderNodeAttribute", attribute_name=axis).outputs["Fac"]
            col = N.mix(N.mul(N.step(lo, hi, N.add(v, N.mul(N.math("SUBTRACT", mid, 0.5), abs(hi - lo) * 0.8))), amount), col, c)
    if extra:
        col, r, met, norm = extra(N, dict(pos=pos, px=px, py=py, pz=pz, nx=nx, ny=ny, nz=nz, big=big, mid=mid, fine=fine), col, r, met, norm)

    if height is not None:
        norm = N.bump(height, depth, 1.0, norm)
    r = N.math("MINIMUM", N.math("MAXIMUM", r, 0.06), 1.0)
    N.put(b.inputs["Base Color"], col)
    N.put(b.inputs["Roughness"], r)
    N.put(b.inputs["Metallic"], met)
    if norm is not None:
        N.put(b.inputs["Normal"], norm)
    if glow:
        N.put(b.inputs["Emission Color"], glow)
        b.inputs["Emission Strength"].default_value = glow_power
    MATS[name] = m
    return m


def _grey(N, f, lo, hi):
    v = N.lerp(f, lo, hi)
    n = N.new("ShaderNodeCombineColor")
    for i in range(3):
        N.put(n.inputs[i], v)
    return n.outputs[0]


def _color_noise(N, p, scale):
    n = N.new("ShaderNodeTexNoise")
    N.put(n.inputs["Vector"], p)
    n.inputs["Scale"].default_value = scale
    c = n.outputs["Color"]
    return N.vec("SUBTRACT", c, (0.5, 0.5, 0.5))


# The finishes most weapons share

STEEL = (0.52, 0.51, 0.49)


def gunmetal(name="gunmetal", base=(0.060, 0.062, 0.068), rough=0.40, wear=0.55, **k):
    k.setdefault("edge", (0.50, 0.49, 0.47))
    k.setdefault("edge_metal", 1.0)
    return surface(name, base, 0.80, rough, wear=wear, grain=k.pop("grain", "cast"), grain_depth=k.pop("grain_depth", 0.00003), **k)


def bare_steel(name="steel", base=STEEL, rough=0.30, **k):
    return surface(name, base, 1.0, rough, grain=k.pop("grain", "brush"), grain_depth=k.pop("grain_depth", 0.00002), dirt=k.pop("dirt", 0.55), vary=0.10, **k)


def polymer(name="polymer", base=(0.022, 0.022, 0.024), rough=0.58, **k):
    k.setdefault("edge", tuple(min(1, c * 3.2 + 0.015) for c in base))
    k.setdefault("wear", 0.30)
    k.setdefault("edge_rough", 0.45)
    return surface(name, base, 0.0, rough, grain=k.pop("grain", "cast"), grain_depth=k.pop("grain_depth", 0.00006), scratches=k.pop("scratches", 0.14), **k)


def rubber(name="rubber", base=(0.014, 0.014, 0.015), **k):
    return surface(name, base, 0.0, 0.82, grain=k.pop("grain", "cast"), grain_depth=0.00008, scratches=0.0, dust=k.pop("dust", 0.12), **k)


def walnut(name="walnut", base=(0.165, 0.072, 0.030), rough=0.42, **k):
    k.setdefault("edge", (0.30, 0.165, 0.080))
    k.setdefault("wear", 0.30)
    k.setdefault("edge_rough", 0.6)
    k.setdefault("wear_size", 0.0022)
    return surface(name, base, 0.0, rough, wood=k.pop("along", "z"), scratches=k.pop("scratches", 0.18), dirt=k.pop("dirt", 0.55), vary=0.16, **k)


def brass(name="brass", base=(0.60, 0.40, 0.14), **k):
    return surface(name, base, 1.0, 0.30, grain=None, dirt=0.5, vary=0.12, **k)


def painted(name, base, rough=0.5, wear=0.5, **k):
    """Enamel over metal, chipped at the corners."""
    k.setdefault("edge", (0.30, 0.29, 0.27))
    return surface(name, base, 0.0, rough, edge_metal=0.9, wear=wear, grain=k.pop("grain", "cast"), grain_depth=k.pop("grain_depth", 0.00004), **k)


def glass(name="glass", base=(0.02, 0.035, 0.055)):
    return surface(name, base, 0.0, 0.07, scratches=0.0, dirt=0.25, vary=0.02)


def lamp(name, color, power=3.0):
    return surface(name, color, 0.0, 0.35, scratches=0.0, dirt=0.0, vary=0.0, glow=color, glow_power=power)


# ---------------------------------------------------------------------------------------------- a model


class Model:
    """
    One asset. Parts are added to the current group; each group is one object in the FBX (a moving part: slide, trigger,
    magazine) with its pivot where it turns or slides from. `socket`s are empties: where the hands and the muzzle are.
    """

    def __init__(self, name):
        self.name = name
        self.groups, self.pivots, self.sockets, self.order = {}, {}, {}, []
        self.spare = set()                                                   # parts that aren't seen in normal use
        self.group("Body")

    def group(self, name, pivot=(0, 0, 0)):
        if name not in self.groups:
            self.groups[name] = []
            self.order.append(name)
            self.pivots[name] = pivot
        self.now = name
        return self

    def add(self, o, mat, bev=0.0008, seg=2, angle=32):
        if bev:
            bevel(o, bev, seg, angle)
        o.data.materials.clear()
        o.data.materials.append(mat)
        for p in o.data.polygons:
            p.material_index = 0
        self.groups[self.now].append(o)
        return o

    def both(self, o, mat, bev=0.0008, seg=2, angle=32):
        """The part, and its mirror image on the other side."""
        self.add(o, mat, bev, seg, angle)
        self.add(mirror(o), mat, 0)
        return o

    def socket(self, name, at, pitch=0.0, yaw=0.0):
        self.sockets[name] = (at, pitch, yaw)

    # ---- small fittings

    def screw(self, x, y, z, r, mat, face=-1, proud=0.0006, slot=True, hexed=False, pitch=0.0):
        """A screw head on the side of the weapon; `x` is where the surface is."""
        prof = [(-0.003, 0), (-0.003, r), (proud * 0.35, r), (proud, r * 0.86), (proud, 0)]
        o = lathe(prof, 0, 0, 20, "x")
        if hexed:
            o = cut(o, move(lathe([(-proud, r * 0.52), (proud * 3, r * 0.52)], 0, 0, 6, "x"), pitch=pitch))
        elif slot:
            o = cut(o, move(box(proud, 0, 0, proud * 2.4, r * 0.34, r * 3), pitch=pitch))
        if face < 0:
            move(o, scale=(-1, 1, 1))
        move(o, (x, y, z))
        return self.add(o, mat, 0)

    def pin(self, x, y, z, r, mat, face=-1, proud=0.0004):
        o = lathe([(-0.002, 0), (-0.002, r), (proud * 0.3, r), (proud, r * 0.8), (proud, 0)], 0, 0, 16, "x")
        if face < 0:
            move(o, scale=(-1, 1, 1))
        return self.add(move(o, (x, y, z)), mat, 0)

    def rail(self, y, z0, z1, mat, x=0.0, w=0.0212, h=0.0095, pitch=0.0101, slot=0.0052, down=False):
        """A Picatinny rail whose base sits at `y`."""
        s = -1 if down else 1
        prof = [(-w * 0.37, 0), (w * 0.37, 0), (w * 0.37, h * 0.32), (w * 0.5, h * 0.55), (w * 0.5, h * 0.70), (w * 0.37, h), (-w * 0.37, h), (-w * 0.5, h * 0.70), (-w * 0.5, h * 0.55), (-w * 0.37, h * 0.32)]
        o = front([(x + a, y + s * b) for a, b in prof], z0, z1)
        n = int((z1 - z0 - slot) / pitch)
        first = (z0 + z1) / 2 - (n - 1) * pitch / 2
        teeth = [box(x, y + s * h * 0.86, first + i * pitch, w * 1.3, h * 0.72, slot) for i in range(n)]
        if teeth:
            o = cut(o, join(teeth, "slots"))
        return self.add(o, mat, 0.0004, 1)

    # ---- finishing

    def finish(self, tex=2048, samples=3, bake=True, uv_margin=0.003):
        """Joins the groups, unwraps them onto one texture and bakes it."""
        self.objects = []
        for g in self.order:
            if not self.groups[g]:
                continue
            o = join(self.groups[g], f"{self.name}_{g}")
            smooth(o)
            o.hide_render = g in self.spare
            self.objects.append(o)
        unwrap(self.objects, uv_margin)
        self.tris = sum(len(o.data.polygons) for o in self.objects)
        if bake:
            self.maps = bake_maps(self.name, self.objects, tex, samples)
        for o in self.objects:
            o.hide_render = o.name[len(self.name) + 1:] in self.spare
        # Pivots, and a root to hang it all from
        self.root = bpy.data.objects.new(self.name, None)
        self.root.empty_display_size = 0.05
        bpy.context.scene.collection.objects.link(self.root)
        for o, g in zip(self.objects, [g for g in self.order if self.groups[g]]):
            p = V(*self.pivots[g])
            o.data.transform(Matrix.Translation(-p))
            o.location = p
            o.parent = self.root
        self.empties = []
        for n, (at, pitch, yaw) in self.sockets.items():
            e = bpy.data.objects.new(f"{self.name}_{n}", None)
            e.empty_display_type = "ARROWS"
            e.empty_display_size = 0.02
            e.location = V(*at)
            e.rotation_euler = (-math.radians(pitch), 0, -math.radians(yaw))
            e.parent = self.root
            bpy.context.scene.collection.objects.link(e)
            self.empties.append(e)
        bpy.context.view_layer.update()
        return self


def smooth(o, angle=40):
    """Rounded edges, flat faces: normals weighted by face size, then triangles."""
    me = o.data
    bad = _folded(me) * 1e6
    if bad > 1.0:
        print(f"  warning: {o.name}: {bad:.1f} square mm of faces fold over themselves", flush=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-7)
    bm.to_mesh(me)
    bm.free()
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(angle))
    w = o.modifiers.new("w", "WEIGHTED_NORMAL")
    w.mode = "FACE_AREA"
    w.weight = 50
    w.keep_sharp = True
    t = o.modifiers.new("t", "TRIANGULATE")
    t.keep_custom_normals = True
    _apply(o)


def unwrap(objs, margin=0.003, angle=66, keep=()):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        for n in [l.name for l in o.data.uv_layers if l.name not in keep]:
            o.data.uv_layers.remove(o.data.uv_layers[n])
        o.data.uv_layers.new(name="UVMap")
        o.data.uv_layers["UVMap"].active = o.data.uv_layers["UVMap"].active_render = True
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin, area_weight=0.3, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="AXIS_ALIGNED", margin_method="ADD", margin=margin, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------------------------------------- baking


def _bake(objs, img, kind, samples, margin):
    s = bpy.context.scene
    s.cycles.samples = samples
    s.cycles.use_denoising = False
    s.render.bake.margin = margin
    s.render.bake.margin_type = "ADJACENT_FACES"
    s.render.bake.use_clear = False
    s.render.bake.use_selected_to_active = False
    mats = {m for o in objs for m in o.data.materials}
    tex = {}
    for m in mats:
        t = m.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = img
        m.node_tree.nodes.active = t
        tex[m] = t
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.bake(type=kind)
    for m, t in tex.items():
        m.node_tree.nodes.remove(t)


def _show(mats, pick):
    """Makes the materials shine with `pick(nodes, principled)` so that it can be baked. Returns how to undo it."""
    undo = []
    for m in mats:
        t = m.node_tree
        b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
        out = next(n for n in t.nodes if n.type == "OUTPUT_MATERIAL")
        had = set(t.nodes)
        N = Nodes(t)
        e = N.new("ShaderNodeEmission")
        N.put(e.inputs[0], pick(N, b, m))
        t.links.new(e.outputs[0], out.inputs[0])
        undo.append((t, b, out, had))

    def back():
        for t, b, out, had in undo:
            t.links.new(b.outputs[0], out.inputs[0])
            for n in set(t.nodes) - had:
                t.nodes.remove(n)

    return back


def _feed(sock):
    """What goes into a socket: the link, or its value as a colour."""
    if sock.is_linked:
        return sock.links[0].from_socket
    v = sock.default_value
    return tuple(v)[:3] if hasattr(v, "__len__") else float(v)


def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)


def to_srgb(a):
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * np.clip(a, 0, None) ** (1 / 2.4) - 0.055)


def save(path, a, scale=1.0):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im = Image.fromarray(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8)[::-1])
    if scale != 1.0:
        size = (int(im.width * scale), int(im.height * scale))
        im = Image.merge(im.mode, [c.resize(size, Image.BOX) for c in im.split()])      # (channel by channel: alpha is smoothness)
    if path.endswith(".jpg"):
        ImageFile.MAXBLOCK = max(ImageFile.MAXBLOCK, im.width * im.height * 4)          # (or Pillow runs out of room on busy little ones)
        im.save(path, quality=94, subsampling=0, optimize=True)
    else:
        im.save(path, optimize=True)
    return path


def bake_maps(name, objs, size, samples=3, folder=None):
    """
    Bakes the objects' materials to <name>_Color, <name>_Mask (metal, occlusion, -, smoothness: what Unity's Standard
    shader wants in its metallic and occlusion slots) and <name>_Normal, plus <name>_Glow if anything shines.
    """
    folder = folder or OUT
    real = objs
    objs = [copy(o) for o in objs]
    apart = [o for o in objs if o.hide_render]                          # not there in normal use: they may stand right where another part is
    for o in apart:
        o.data.transform(Matrix.Translation((1, 0, 0)))
    objs = [join(objs, "bake")]                                         # as one, or each part's edge would run over its neighbours
    for o in real:
        o.hide_render = True
    mats = {m for o in objs for m in o.data.materials}
    margin = max(4, size // 128)
    for m in mats if apart else ():                                     # (the paint goes by position: as if they hadn't moved)
        t = m.node_tree
        for g in [n for n in t.nodes if n.type == "NEW_GEOMETRY"]:
            to = [l.to_socket for l in g.outputs["Position"].links]
            half, whole, back = (t.nodes.new("ShaderNodeVectorMath") for _ in range(3))
            half.inputs[1].default_value = (0.5, 0, 0)
            whole.operation = "SNAP"
            whole.inputs[1].default_value = (1, 0, 0)
            back.operation = "SUBTRACT"
            t.links.new(g.outputs["Position"], half.inputs[0])
            t.links.new(half.outputs[0], whole.inputs[0])
            t.links.new(g.outputs["Position"], back.inputs[0])
            t.links.new(whole.outputs[0], back.inputs[1])
            for k in to:
                t.links.new(back.outputs[0], k)
    glows = {m for m in mats if next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value > 0}

    def run(res, kind="EMIT", n=samples, pick=None):
        img = bpy.data.images.new("bake", res, res, alpha=False, float_buffer=True)
        img.colorspace_settings.name = "Non-Color"
        back = _show(mats, pick) if pick else None
        _bake(objs, img, kind, n, margin)
        if back:
            back()
        a = pixels(img)[..., :3].copy()
        bpy.data.images.remove(img)
        return a

    # Corners, crannies and occlusion need many rays: work them out once, at half size, then paint from that
    def masks(N, b, m):
        t = m.node_tree
        find = lambda k: next((n.outputs["AO"] for n in t.nodes if n.type == "AMBIENT_OCCLUSION" and n.label == k), 1.0)
        a = N.ao(m.get("ao", 0.035))
        a.node.samples = 32
        return N.join(find("RIM"), find("HOLE"), a)

    for m in mats:
        for n in m.node_tree.nodes:
            if n.type == "AMBIENT_OCCLUSION":
                n.samples = 32
    three = run(size // 2, n=1, pick=masks)
    img = np_image("masks", three, True)
    img.colorspace_settings.name = "Non-Color"
    for m in mats:
        t = m.node_tree
        old = [n for n in t.nodes if n.type == "AMBIENT_OCCLUSION"]
        if not old:
            continue
        N = Nodes(t)
        tex = N.new("ShaderNodeTexImage", image=img)
        parts = dict(zip(("RIM", "HOLE"), N.split(tex.outputs[0])))
        for n in old:
            if n.label in parts:
                for l in list(n.outputs["AO"].links):
                    t.links.new(parts[n.label], l.to_socket)
            t.nodes.remove(n)

    color = run(size, pick=lambda N, b, m: _feed(b.inputs["Base Color"]))
    both = run(size, pick=lambda N, b, m: N.join(_feed(b.inputs["Metallic"]), _feed(b.inputs["Roughness"]), 0.0))
    nrm = run(size, "NORMAL")
    if glows:
        glow = run(size, n=1, pick=lambda N, b, m: _feed(b.inputs["Emission Color"]) if m in glows else (0, 0, 0))
    big = np.asarray(Image.fromarray(np.clip(three[..., 2] * 255, 0, 255).astype(np.uint8)).resize((size, size), Image.BICUBIC), np.float32) / 255
    flat = nrm.sum(-1) < 0.05
    nrm[flat] = (0.5, 0.5, 1.0)

    color = color * (0.45 + 0.55 * big[..., None])                   # some of it in the paint: it shows under any light
    mask = np.stack([both[..., 0], big, np.zeros_like(big), 1.0 - both[..., 1]], -1)
    paths = {
        "Color": save(os.path.join(folder, f"{name}_Color.jpg"), to_srgb(color)),
        "Mask": save(os.path.join(folder, f"{name}_Mask.png"), mask, 0.5),
        "Normal": save(os.path.join(folder, f"{name}_Normal.jpg"), nrm),
    }
    if glows:
        paths["Glow"] = save(os.path.join(folder, f"{name}_Glow.png"), to_srgb(glow), 0.5)
    kill(*objs)
    for o in real:
        o.hide_render = False
    wear_baked(name, real, paths)
    return paths


def wear_baked(name, objs, paths):
    """Swaps the working materials for one that uses the baked textures."""
    m = baked_material(name, paths)
    for o in objs:
        for p in o.data.polygons:
            p.material_index = 0
        o.data.materials.clear()
        o.data.materials.append(m)


def baked_material(name, paths):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")

    def tex(k, srgb):
        n = t.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(paths[k], check_existing=False)
        n.image.name = os.path.basename(paths[k])
        n.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
        n.image.alpha_mode = "CHANNEL_PACKED"
        return n

    c, k, n = tex("Color", True), tex("Mask", False), tex("Normal", False)
    t.links.new(c.outputs[0], b.inputs["Base Color"])
    s = t.nodes.new("ShaderNodeSeparateColor")
    t.links.new(k.outputs[0], s.inputs[0])
    t.links.new(s.outputs[0], b.inputs["Metallic"])
    inv = t.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    t.links.new(k.outputs[1], inv.inputs[1])
    t.links.new(inv.outputs[0], b.inputs["Roughness"])
    nm = t.nodes.new("ShaderNodeNormalMap")
    t.links.new(n.outputs[0], nm.inputs["Color"])
    t.links.new(nm.outputs[0], b.inputs["Normal"])
    if "Glow" in paths:
        g = tex("Glow", True)
        t.links.new(g.outputs[0], b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = 2.5
    for i, nd in enumerate(t.nodes):
        nd.location = (i % 4 * 300 - 900, 300 - i // 4 * 300)
    return m


# ---------------------------------------------------------------------------------------------- out


def export(path, objs, armature=False):
    """FBX for Unity: metres, z forward, nothing left to rotate or scale on import."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"EMPTY", "MESH", "ARMATURE"}, global_scale=1.0, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="Z", axis_up="Y", bake_space_transform=not armature, mesh_smooth_type="OFF",
        use_mesh_modifiers=True, use_tspace=False, add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=False,
        path_mode="RELATIVE", embed_textures=False, use_custom_props=False)
    return path


def studio(target, size, view=(-0.8, 0.45, 0.35), lens=85, dark=True, res=(1400, 800), samples=48, path=None, fit=1.12, backdrop=True):
    """A quick product shot. `view`: from where, in game axes (left of the weapon is what the player sees)."""
    s = bpy.context.scene
    keep = set(bpy.data.objects)
    target = V(*target)
    d = V(*view).normalized()
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = lens
    s.collection.objects.link(cam)
    fov = 2 * math.atan(18 / lens)
    if isinstance(size, (tuple, list)):                                      # how wide and how tall it looks
        size = max(size[0], size[1] * res[0] / res[1])
    dist = size * fit / 2 / math.tan(fov / 2)
    cam.location = target + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    cam.data.clip_start = 0.001
    s.camera = cam
    right = cam.rotation_euler.to_matrix() @ Vector((1, 0, 0))
    up = cam.rotation_euler.to_matrix() @ Vector((0, 1, 0))

    def light(off, w, h, power, color=(1, 1, 1)):
        l = bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))
        l.data.shape = "RECTANGLE"
        l.data.size, l.data.size_y = w * size, h * size
        l.data.energy = power * size * size
        l.data.color = color
        l.location = target + (right * off[0] + up * off[1] + d * off[2]) * size
        l.rotation_euler = (target - l.location).to_track_quat("-Z", "Y").to_euler()
        s.collection.objects.link(l)

    light((-0.9, 1.3, 1.0), 1.2, 0.9, 34, (1, 0.97, 0.92))
    light((1.5, 0.3, 0.9), 0.5, 1.4, 13, (0.80, 0.90, 1))
    light((0.3, 1.0, -1.3), 1.8, 0.5, 26, (0.92, 0.96, 1))
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    N = Nodes(w.node_tree)
    g = N.new("ShaderNodeTexCoord").outputs["Generated"]
    _, _, h = N.split(g)
    room = N.mix(N.step(-0.3, 0.9, h), (0.10, 0.105, 0.115), (0.55, 0.60, 0.68))
    path_n = N.new("ShaderNodeLightPath")
    N.put(bg.inputs[0], N.mix(path_n.outputs["Is Camera Ray"], room, (0.13, 0.135, 0.145) if dark else (0.6, 0.62, 0.65)))
    bg.inputs[1].default_value = 1.0
    s.world = w
    s.render.resolution_x, s.render.resolution_y = res
    s.render.resolution_percentage = 100
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.render.film_transparent = False
    s.render.image_settings.file_format = "PNG"
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o in set(bpy.data.objects) - keep:
        bpy.data.objects.remove(o)
    return path
