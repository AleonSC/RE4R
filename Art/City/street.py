"""
What the new street models are built with, on top of ../Blender/kit.py: bodywork, panels that follow it, wheels, weathered
paint, and signwriting. Same axes as the kit: x right, y up, z forward, in metres.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Blender"))
import kit
from kit import V, box, copy, cut, common, front, inflate, join, kill, lathe, mirror, move, rod, side, slices, top, tube, wire  # noqa: F401

# ---------------------------------------------------------------------------------------------- shapes


def shaped(profile, w, narrow, ys=(), zs=(), round_=0.05, seg=3, angle=25):
    """Bodywork: a side view (z, y[, radius]), `w` wide, then narrowed: `narrow(y, z)` is how much of the width is left."""
    b = side(profile, w)
    slices(b, "y", ys)
    slices(b, "z", zs)
    for v in b.data.vertices:
        v.co.x *= narrow(v.co.z, v.co.y)
    b.data.update()
    return kit._bevel(b, round_, seg, angle) if round_ else b


def panel_side(body, outline, proud, face, deep=0.25, reach=1.6):
    """A skin over one side of `body` (-1 left, 1 right), cut to an outline of (z, y[, radius])."""
    lo = 0.3
    return common(inflate(copy(body), proud), side(outline, reach - lo, face * (reach + lo) / 2))


def panel_front(body, outline, proud, z0, z1):
    """A skin over the front or back of `body`, cut to an outline of (x, y[, radius]); only what's between z0 and z1."""
    return common(inflate(copy(body), proud), front(outline, z0, z1))


def grown(outline, d):
    """An outline a little bigger all round its middle."""
    c = [sum(p[i] for p in outline) / len(outline) for i in (0, 1)]
    out = []
    for p in outline:
        q = [p[i] + math.copysign(d, p[i] - c[i]) for i in (0, 1)]
        out.append((*q, *([p[2] + d] if len(p) > 2 else [])))
    return out


def wheel(x, y, z, r, w, face, n=22, spokes=False):
    """Tyre and hub, on an axle along x: `face` is the side the hub shows on. Returns them apart."""
    t = lathe([(-w / 2, r * 0.60), (-w / 2, r * 0.88), (-w * 0.38, r * 0.985), (-w * 0.2, r), (w * 0.2, r), (w * 0.38, r * 0.985), (w / 2, r * 0.88), (w / 2, r * 0.60)], 0, 0, n, "x", closed=True)
    h = lathe([(w * 0.42, r * 0.62), (w * 0.44, r * 0.58), (w * 0.24, r * 0.50), (w * 0.20, r * 0.34), (w * 0.34, r * 0.28), (w * 0.38, r * 0.14), (w * 0.38, 0)], 0, 0, n, "x")
    b = [move(lathe([(w * 0.18, 0.022), (w * 0.30, 0.020), (w * 0.30, 0)], 0, 0, 6, "x"), (0, math.cos(a) * r * 0.42, math.sin(a) * r * 0.42)) for a in np.arange(5) * math.tau / 5]
    h = join([h] + b, "hub")
    for o in (t, h):
        if face < 0:
            move(o, scale=(-1, 1, 1))
        move(o, (x, y, z))
    return t, h


# ---------------------------------------------------------------------------------------------- pictures


def font(size, bold=True):
    for n in ("LiberationSans-Bold.ttf", "DejaVuSans-Bold.ttf") if bold else ("LiberationSans-Regular.ttf", "DejaVuSans.ttf"):
        for d in ("/usr/share/fonts/truetype/liberation/", "/usr/share/fonts/truetype/dejavu/", ""):
            try:
                return ImageFont.truetype(d + n, size)
            except OSError:
                pass
    return ImageFont.load_default(size)


class Sheet:
    """
    A picture laid over one face of a model: signwriting, stripes, door gaps. Drawn in metres: (across, up) from the
    lower left corner at (a0, b0). Clear where nothing is drawn.
    """

    def __init__(self, face, a0, a1, b0, b1, res=300):
        self.face, self.a0, self.a1, self.b0, self.b1, self.res = face, a0, a1, b0, b1, res
        self.im = Image.new("RGBA", (int((a1 - a0) * res), int((b1 - b0) * res)), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def at(self, a, b):
        """Reads the right way round from outside: the left side of a vehicle has its front on the left."""
        u = (a - self.a0) / (self.a1 - self.a0)
        if self.face in ("left", "front"):
            u = 1 - u
        return u * self.im.width, (1 - (b - self.b0) / (self.b1 - self.b0)) * self.im.height

    def line(self, pts, w, color):
        self.d.line([self.at(*p) for p in pts], fill=color, width=max(1, int(w * self.res)), joint="curve")

    def rect(self, a0, b0, a1, b1, color):
        p, q = self.at(a0, b0), self.at(a1, b1)
        self.d.rectangle([min(p[0], q[0]), min(p[1], q[1]), max(p[0], q[0]), max(p[1], q[1])], fill=color)

    def shape(self, pts, color):
        self.d.polygon([self.at(*p) for p in pts], fill=color)

    def text(self, words, a, b, height, color, narrow=False, tilt=0, mirror_=False, face=None):
        f = face or font(int(height * self.res * 1.38))
        l, t, r, bt = f.getbbox(words)
        im = Image.new("RGBA", (r - l + 8, bt - t + 8), (0, 0, 0, 0))
        ImageDraw.Draw(im).text((4 - l, 4 - t), words, font=f, fill=color)
        if narrow:
            im = im.resize((int(im.width * 0.76), im.height), Image.LANCZOS)
        if mirror_:
            im = im.transpose(Image.FLIP_LEFT_RIGHT)
        if tilt:
            im = im.rotate(tilt, expand=True, resample=Image.BICUBIC)
        x, y = self.at(a, b)
        self.im.alpha_composite(im, (max(0, int(x - im.width / 2)), max(0, int(y - im.height / 2))))

    def image(self):
        a = np.asarray(self.im, np.float32)[::-1] / 255
        a = np.dstack([np.where(a[..., :3] <= 0.04045, a[..., :3] / 12.92, ((a[..., :3] + 0.055) / 1.055) ** 2.4), a[..., 3]])
        img = kit.np_image("sheet", a, True)
        img.colorspace_settings.name = "Non-Color"
        img.alpha_mode = "CHANNEL_PACKED"
        return img


FACES = {"left": (-1, "x", "z"), "right": (1, "x", "z"), "front": (1, "z", "x"), "back": (-1, "z", "x"), "top": (1, "y", "z")}

# ---------------------------------------------------------------------------------------------- paint


def paint(name, base, rough=0.45, metal=0.0, *, rust=0.0, dirt=0.5, wear=0.4, chip=(0.30, 0.29, 0.27), sheets=(), high=2.0, low=0.0, fade=0.25,
          bumps=0.0, bump_size=30, glow=None, streaks=0.5, dust=0.35, vary=0.10, inside=None):
    """
    A surface that has been left out in the street. `rust`: patches of it, more towards the ground. `dirt`: thrown up from
    the road and run down from above. `wear`: paint gone from the corners, down to `chip`. `high`: how tall the thing is.
    """
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    N = kit.Nodes(m.node_tree)
    m.node_tree.nodes.clear()
    out, b = N.new("ShaderNodeOutputMaterial"), N.new("ShaderNodeBsdfPrincipled")
    N.t.links.new(b.outputs[0], out.inputs[0])
    geo = N.new("ShaderNodeNewGeometry")
    pos, nrm = geo.outputs["Position"], geo.outputs["Normal"]
    px, pz, py = N.split(pos)
    nx, nz, ny = N.split(nrm)
    seed = (sum(ord(c) for c in name) % 97) * 0.37
    broad, mid, fine = N.noise(pos, 1.7, 5, 0.6, 0.2, seed), N.noise(pos, 9, 5, 0.62, 0.0, seed + 3), N.noise(pos, 70, 4, 0.6, 0.0, seed + 7)
    col = N.new("ShaderNodeRGB").outputs[0]
    col.default_value = (*base, 1)
    pale = tuple(c * (1 - fade) + 0.42 * fade for c in base)
    col = N.mix(N.mul(N.step(0.2, 1.0, ny), N.step(0.35, 0.65, broad)), col, pale)                 # bleached on top
    for s in sheets:
        sign, axis, across = FACES[s.face]
        c = {"x": (nx, px), "z": (nz, pz), "y": (ny, py)}
        a = {"x": px, "z": pz}[across]
        u = N.mul(N.math("SUBTRACT", a, s.a0), 1 / (s.a1 - s.a0))
        if s.face in ("left", "front"):
            u = N.math("SUBTRACT", 1.0, u)
        up = px if s.face == "top" else py
        v = N.mul(N.math("SUBTRACT", up, s.b0), 1 / (s.b1 - s.b0))
        t = N.new("ShaderNodeTexImage", image=s.image(), extension="CLIP", interpolation="Linear")
        N.put(t.inputs[0], N.join(u, v, 0.0))
        on = N.mul(t.outputs[1], N.math("GREATER_THAN", N.mul(c[axis][0], float(sign)), 0.55))
        col = N.mix(on, col, t.outputs[0])
    col = N.mix(1.0, col, kit._grey(N, broad, 1 - vary, 1 + vary), "MULTIPLY")
    col = N.mix(1.0, col, kit._grey(N, mid, 1 - vary * 0.6, 1 + vary * 0.6), "MULTIPLY")
    r = N.add(rough, N.mul(N.math("SUBTRACT", mid, 0.5), 0.25))
    met = N.new("ShaderNodeValue").outputs[0]
    met.default_value = metal
    height = None
    if wear > 0:
        rim = N.math("SUBTRACT", 1.0, N.ao(0.012, True, "RIM"))
        rim = N.step(0.62 - 0.3 * wear, 0.85 - 0.3 * wear, N.add(rim, N.mul(N.math("SUBTRACT", N.add(N.mul(mid, 0.8), N.mul(fine, 0.6)), 0.7), 1.3)))
        col = N.mix(rim, col, chip)
        r = N.lerp(rim, r, 0.5)
        met = N.lerp(rim, met, 0.6 if metal < 0.5 else 1.0)
        nick = N.mul(N.step(0.66, 0.70, N.add(N.mul(fine, 0.6), N.mul(mid, 0.4))), wear)
        col = N.mix(nick, col, chip)
    if rust > 0:
        toward = N.lerp(N.step(low + high * 0.45, low, py), 0.0, 0.16)
        where = N.add(N.add(N.mul(broad, 0.55), N.mul(mid, 0.45)), toward)
        k = N.step(0.72 - 0.2 * rust, 0.76 - 0.2 * rust, where)
        edge = N.step(0.66 - 0.2 * rust, 0.74 - 0.2 * rust, where)
        tone = N.mix(N.step(0.35, 0.65, fine), (0.145, 0.052, 0.018), (0.052, 0.022, 0.012))
        col = N.mix(N.mul(edge, 0.45), col, (0.21, 0.10, 0.04))
        col = N.mix(k, col, tone)
        r = N.lerp(k, r, 0.92)
        met = N.lerp(k, met, 0.05)
        height = N.mul(k, fine)
    if streaks > 0:                                                                                 # rain has run down the sides
        run = N.noise(N.vec("MULTIPLY", pos, (1.0, 1.0, 0.045)), 16, 4, 0.6, 0.0, seed + 11)
        upright = N.math("SUBTRACT", 1.0, N.math("ABSOLUTE", ny))
        k = N.mul(N.mul(N.step(0.50, 0.70, run), N.step(0.25, 0.9, upright)), streaks * 0.5)
        col = N.mix(k, col, (0.045, 0.038, 0.030))
    if dirt > 0:
        splash = N.add(N.step(low + high * 0.36, low + high * 0.02, py), N.mul(N.math("SUBTRACT", mid, 0.5), 0.9))
        hole = N.math("SUBTRACT", 1.0, N.ao(0.06, name="HOLE"))
        k = N.math("ADD", N.mul(N.step(0.15, 1.0, splash), 0.85 * dirt), N.mul(N.step(0.35, 0.9, hole), 0.8 * dirt), clamp=True)
        col = N.mix(k, col, (0.060, 0.049, 0.036))
        r = N.lerp(k, r, 0.93)
        met = N.mul(met, N.math("SUBTRACT", 1.0, k))
    if dust > 0:
        k = N.mul(N.mul(N.step(0.35, 0.95, ny), N.step(0.38, 0.66, N.add(N.mul(broad, 0.5), N.mul(fine, 0.5)))), dust)
        col = N.mix(k, col, (0.17, 0.145, 0.11))
        r = N.lerp(k, r, 0.92)
    if bumps:
        grain = N.add(N.mul(N.noise(pos, bump_size, 6, 0.65, 0.0, seed + 5), 1.0), N.mul(fine, 0.25))
        height = grain if height is None else N.add(grain, height)
    if height is not None:
        N.put(b.inputs["Normal"], N.bump(height, bumps or 0.0025, 1.0))
    N.put(b.inputs["Base Color"], col)
    N.put(b.inputs["Roughness"], N.math("MINIMUM", N.math("MAXIMUM", r, 0.08), 1.0))
    N.put(b.inputs["Metallic"], met)
    if glow:
        N.put(b.inputs["Emission Color"], glow)
        b.inputs["Emission Strength"].default_value = 1.0
    m["ao"] = min(0.5, 0.12 + high * 0.14)
    return m


class Thing:
    """One model: parts and what they're made of, joined and baked at the end."""

    def __init__(self, name):
        self.name, self.parts = name, []

    def put(self, o, mat, inner=None):
        """`inner`: another material, and which faces have it (a test of their middle, in game axes)."""
        o.data.materials.clear()
        o.data.materials.append(mat)
        for p in o.data.polygons:
            p.material_index = 0
        if inner:
            o.data.materials.append(inner[0])
            for p in o.data.polygons:
                c = p.center
                p.material_index = int(bool(inner[1](c.x, c.z, c.y)))
        self.parts.append(o)
        return o

    def both(self, o, mat):
        self.put(o, mat)
        self.put(mirror(o), mat)

    def finish(self, tex, folder, samples=3):
        o = self.object = join(self.parts, self.name)
        kit.smooth(o, 35)
        kit.unwrap([o], 0.002)
        self.tris = len(o.data.polygons)
        self.maps = kit.bake_maps(self.name, [o], tex, samples, folder)
        return self


def loose_heap(w, d, y, high, nx, nz, seed):
    """The top of a heap of rubbish `w` × `d`, its rim at `y` and its middle `high` above that."""
    import random
    r = random.Random(seed)
    bm = bmesh.new()
    grid = []
    for i in range(nx + 1):
        row = []
        for k in range(nz + 1):
            u, v = i / nx * 2 - 1, k / nz * 2 - 1
            rim = max(abs(u), abs(v)) > 0.999
            h = high * (1 - u * u) ** 0.6 * (1 - v * v) ** 0.6
            j = 0 if rim else 0.05
            row.append(bm.verts.new(V(u * w / 2 + r.uniform(-j, j) * 0.6, y + h + (0 if rim else r.uniform(-1, 1) * 0.045), v * d / 2 + r.uniform(-j, j) * 0.6)))
        grid.append(row)
    for i in range(nx):
        for k in range(nz):
            f = bm.faces.new((grid[i][k], grid[i][k + 1], grid[i + 1][k + 1], grid[i + 1][k]))
    o = kit._object(bm)
    if sum(p.normal.z * p.area for p in o.data.polygons) < 0:
        o.data.flip_normals()
    return o
