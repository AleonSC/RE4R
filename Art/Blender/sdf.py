"""
Sculpting by distance: shapes as numpy functions of points (n, 3) in game axes giving the distance to the surface
(negative inside), joined smoothly and then meshed as an even net of quads settled onto the surface.
"""
import numpy as np
from kit import V, bmesh, bpy, fillet, math


def join(a, b, k):
    """Union with the crease filled in over k metres."""
    h = np.maximum(k - np.abs(a - b), 0.0)
    return np.minimum(a, b) - h * h / (4 * k)


def carve(a, b, k):
    """a without b, the edge rounded over k."""
    return -join(-a, b, k)


def smoothstep(lo, hi, x):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def bump(x, w):
    return np.exp(-(x / w) ** 2)


def bar(p, a, b, ra, rb=None):
    """Round-ended bar whose thickness changes from a to b."""
    rb = ra if rb is None else rb
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = b - a
    h = np.clip((p - a) @ d / max(d @ d, 1e-12), 0, 1)
    return np.linalg.norm(p - a - h[:, None] * d, axis=1) - ra - (rb - ra) * h


def blob(p, at, r):
    """Ellipsoid (near enough a distance)."""
    q = (p - np.asarray(at)) / np.asarray(r)
    k = np.linalg.norm(q, axis=1)
    g = np.linalg.norm(q / np.asarray(r), axis=1)
    return k * (k - 1) / np.maximum(g, 1e-9)


def block(p, half, r):
    q = np.abs(p) - np.asarray(half) + r
    return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(axis=1), 0) - r


def outline(u, v, pts, seg=6):
    """Signed distance in the plane to a closed outline of (u, v[, corner radius])."""
    P = np.array(fillet(pts, seg))
    best = np.full(len(u), 1e9)
    inside = np.zeros(len(u), bool)
    for i in range(len(P)):
        a, b = P[i - 1], P[i]
        e = b - a
        wu, wv = u - a[0], v - a[1]
        t = np.clip((wu * e[0] + wv * e[1]) / max(e @ e, 1e-14), 0, 1)
        best = np.minimum(best, (wu - e[0] * t) ** 2 + (wv - e[1] * t) ** 2)
        c = (a[1] > v) != (b[1] > v)
        if e[1] != 0:
            inside ^= c & (u < a[0] + (v - a[1]) * e[0] / e[1])
    return np.sqrt(best) * np.where(inside, -1, 1)


def slab(p, pts, half, r):
    """A side view (z, y) with rounded edges; `half` (a number or one per point) is half its thickness across x."""
    d = outline(p[:, 2], p[:, 1], pts)
    qx, qy = d + r, np.abs(p[:, 0]) - half + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def mesh(f, lo, hi, cell, name="sculpt", settle=4):
    """Surface nets over f, then every point is moved onto the surface."""
    lo, hi = np.asarray(lo, float), np.asarray(hi, float)
    n = np.ceil((hi - lo) / cell).astype(int) + 1
    ax = [lo[k] + np.arange(n[k]) * cell for k in range(3)]
    # coarse pass first: only cells near the surface are worked out in full
    G = np.empty(n, np.float32)
    B = 24
    for i in range(0, n[0], B):
        for j in range(0, n[1], B):
            for k in range(0, n[2], B):
                a, b, c = ax[0][i:i + B], ax[1][j:j + B], ax[2][k:k + B]
                mid = np.array([[a.mean(), b.mean(), c.mean()]])
                m = float(f(mid)[0])
                if abs(m) > 1.4 * cell * B:                         # (distances are only roughly right: be generous)
                    G[i:i + B, j:j + B, k:k + B] = m
                    continue
                X = np.stack(np.meshgrid(a, b, c, indexing="ij"), -1).reshape(-1, 3)
                G[i:i + B, j:j + B, k:k + B] = f(X).reshape(len(a), len(b), len(c))
    s = G < 0
    c = [slice(None, -1), slice(1, None)]
    corners = {(i, j, k): G[c[i], c[j], c[k]] for i in (0, 1) for j in (0, 1) for k in (0, 1)}
    total = np.zeros((*[m - 1 for m in n], 3), np.float64)
    count = np.zeros([m - 1 for m in n], np.int32)
    for axis in range(3):
        for u in (0, 1):
            for w in (0, 1):
                a = [0, 0, 0]
                a[(axis + 1) % 3], a[(axis + 2) % 3] = u, w
                b = list(a)
                b[axis] = 1
                ga, gb = corners[tuple(a)], corners[tuple(b)]
                x = (ga < 0) != (gb < 0)
                t = np.where(x, ga / np.where(ga == gb, 1, ga - gb), 0)
                for d in range(3):
                    total[..., d] += np.where(x, a[d] + (t if d == axis else 0), 0)
                count += x
    on = count > 0
    ident = np.full(on.shape, -1, np.int64)
    ident[on] = np.arange(on.sum())
    idx = np.argwhere(on)
    P = lo + (idx + total[on] / count[on][:, None]) * cell
    quads = []
    for axis in range(3):
        u, w = (axis + 1) % 3, (axis + 2) % 3
        sl = lambda d, t: tuple(slice(t if k == d else 0, (n[k] - 1 + t) if k == d else n[k]) for k in range(3))
        A, Bb = s[sl(axis, 0)], s[sl(axis, 1)]
        e = np.argwhere(A != Bb)
        e = e[(e[:, u] > 0) & (e[:, w] > 0) & (e[:, u] < n[u] - 1) & (e[:, w] < n[w] - 1)]
        inside = A[tuple(e.T)]
        o = np.eye(3, dtype=int)
        q = np.stack([ident[tuple((e - du * o[u] - dw * o[w]).T)] for du, dw in ((0, 0), (1, 0), (1, 1), (0, 1))], -1)
        q[~inside] = q[~inside][:, ::-1]
        quads.append(q)
    Q = np.concatenate(quads)
    Q = Q[(Q >= 0).all(1)]
    N = None
    h = cell * 0.25
    for k in range(settle):
        N = gradient(f, P, h)
        P = P - N * np.clip(f(P), -cell * 0.5, cell * 0.5)[:, None]
    me = bpy.data.meshes.new(name)
    co = P[:, [0, 2, 1]]
    me.from_pydata(co.tolist(), [], Q.tolist())
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    return o


def gradient(f, P, h):
    g = np.stack([f(P + h * e) - f(P - h * e) for e in np.eye(3)], -1) / (2 * h)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 0.35)
