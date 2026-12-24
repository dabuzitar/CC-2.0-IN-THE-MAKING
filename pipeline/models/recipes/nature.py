"""
Trees, rocks, raw materials and everything that flies through the air as a projectile.

Trees have two parts. The stem uses the normal model material. "leaves" is made of cards that wear the
leaf atlas (pipeline/textures/make_leaves.py): 4 x 2 pictures of whole branches, in this order:
  0 broad leaves   1 broad leaves, lighter   2 needles   3 snowy needles
  4 palm frond     5 shrub                   6 acacia    7 grass
For leaves, UV 1 is the atlas position, UV 2 is (sway strength, shadow), colour is a tint.
"""

import math, random
from contextlib import contextmanager
import bmesh
from mathutils import Vector, noise
from kit import model, paint


def card(m, center, w, h, tile, right, up, tint=1.0, sway=1.0, shade=1.0, normal=None):
    """One leaf card with the picture of a whole branch. normal is the side the light sees, whatever way the card itself is turned."""
    p = m.now
    c, r, u = Vector(center) - p.pivot, Vector(right).normalized(), Vector(up).normalized()
    n = Vector(normal).normalized() if normal is not None else r.cross(u)
    tx, ty = tile % 4, tile // 4
    v = []
    for a, b in ((0, 0), (1, 0), (1, 1), (0, 1)):
        q = p.bm.verts.new(c + r * (a - 0.5) * w + u * (b - 0.5) * h)
        q[p.nrm] = n
        v.append((q, ((tx + 0.01 + a * 0.98) / 4, (ty + 0.01 + (1 - b) * 0.98) / 2)))
    f = p.bm.faces.new([q for q, _ in v])
    f.smooth = True
    for l, (_, uv) in zip(f.loops, v):
        l[p.col] = (tint, tint, tint, 1)
        l[p.uv1].uv = (uv[0], 1 - uv[1])
        l[p.uv2].uv = (sway, 1 - shade)


def bough(m, c, r, tile, size, count, rnd, middle, flat=0.8, low=-0.45, dark=1.0):
    """
    Leaves around the end of one branch. The cards lie on a ball around c, dense on top and open below.
    Every bough has its own light and dark side, which makes a crown look like a crown and not like a cabbage.
    """
    c, middle = Vector(c), Vector(middle)
    for i in range(count):
        z = 1 - (1 - low) * (i + 0.5) / count
        a = i * 2.39996 + rnd.uniform(-0.45, 0.45)
        q = math.sqrt(max(0, 1 - z * z))
        d = Vector((math.cos(a) * q, math.sin(a) * q, z))
        k = rnd.uniform(0.62, 1.0)
        pos = c + Vector((d.x, d.y, d.z * flat)) * r * k
        face = (d + Vector([rnd.uniform(-0.55, 0.55) for _ in range(3)])).normalized()
        right = face.cross(Vector((0, 0, 1)))
        right = right.normalized() if right.length > 0.1 else Vector((1, 0, 0))
        up = right.cross(face)
        roll = rnd.uniform(0, math.tau)
        away = pos - middle
        light = d * 0.9 + (away.normalized() if away.length > 0.01 else d) * 0.55 + Vector((0, 0, 0.25))
        s = size * rnd.uniform(0.82, 1.18)
        card(
            m,
            pos,
            s,
            s,
            tile,
            right * math.cos(roll) + up * math.sin(roll),
            up * math.cos(roll) - right * math.sin(roll),
            rnd.uniform(0.84, 1.14),
            0.35 + 0.65 * k,
            max(0.22, min(1, (0.62 + 0.42 * z) * (0.55 + 0.45 * k) * dark + 0.06)),
            light,
        )


def trunk(m, h, r, boughs=(), color="bark", lean=(0, 0)):
    """Stem with a wide foot; a branch leads to every bough."""
    m.loft(
        [(0, r * 1.7, r * 1.7, 0), (h * 0.07, r * 1.1, r * 1.1, lean[1] * 0.1), (h * 0.55, r * 0.75, r * 0.75, lean[1] * 0.5), (h, r * 0.3, r * 0.3, lean[1])],
        color,
        axis="z",
        seg=8,
    )
    for i, (x, y, z) in enumerate(boughs):
        z0 = min(h * 0.92, max(h * 0.32, z - 1.5 - 0.55 * math.hypot(x, y)))
        a, b = Vector((0, 0, z0)), Vector((x, y, z)) * 0.9 + Vector((0, 0, z0)) * 0.1
        L = (b - a).length
        if L < 0.8:
            continue
        d = (b - a) / L
        q = d.to_track_quat("Z", "Y").to_euler()
        m.cyl(r * 0.36, L, tuple((a + b) / 2), color, seg=5, r2=r * 0.10, rot=tuple(math.degrees(v) for v in q))


@contextmanager
def leaves(m):
    with m.part("leaves", (0, 0, 0)) as p:
        p.nrm = p.bm.verts.layers.float_vector.new("Light")
        yield p


def crown(m, rnd, stem, boughs, tile, size, middle, count=11, flat=0.8, low=-0.45):
    """Tree with a stem and boughs (x, y, z, radius)."""
    trunk(m, *stem, [b[:3] for b in boughs])
    top, foot = max(b[2] for b in boughs), min(b[2] for b in boughs)
    with leaves(m):
        for x, y, z, r in boughs:
            dark = 0.78 + 0.22 * (z - foot) / max(0.1, top - foot)
            bough(m, (x, y, z), r, tile if isinstance(tile, int) else rnd.choice(tile), size, count, rnd, middle, flat, low, dark)


def ring(rnd, n, far, z, r, turn=0.0, loose=0.35):
    """Boughs in a circle around the stem, none exactly like the next."""
    out = []
    for i in range(n):
        a = turn + math.tau * (i + rnd.uniform(-0.22, 0.22)) / n
        f = far * rnd.uniform(1 - loose * 0.6, 1 + loose * 0.3)
        out.append((math.cos(a) * f, math.sin(a) * f, z + rnd.uniform(-loose, loose) * 1.6, r * rnd.uniform(0.84, 1.14)))
    return out


# ---------------------------------------------------------------- trees in real height
@model("tree_broadleaf")
def broadleaf(m, n):
    """Old oak, 13 m high and 11 m wide."""
    r = random.Random(4)
    boughs = [(0.4, 0.2, 10.9, 2.3)] + ring(r, 4, 2.3, 9.9, 2.2) + ring(r, 6, 3.7, 7.7, 2.0, 0.4) + ring(r, 4, 2.6, 5.9, 1.7, 1.0)
    crown(m, r, (9.6, 0.42), boughs, 0, 2.9, (0, 0, 7.2))


@model("tree_broadleaf_b")
def broadleaf_b(m, n):
    """Tall ash, 16 m high and 8 m wide."""
    r = random.Random(9)
    boughs = [(0.1, -0.2, 14.0, 1.8)] + ring(r, 3, 1.5, 12.5, 1.9) + ring(r, 4, 2.3, 10.5, 2.0, 0.6) + ring(r, 5, 2.7, 8.2, 1.9, 0.2) + ring(r, 3, 1.9, 6.0, 1.5, 0.9)
    crown(m, r, (13.0, 0.34), boughs, 1, 2.7, (0, 0, 9.0), 10)


@model("tree_cypress")
def cypress(m, n):
    """Slim dark column, 13 m high."""
    r = random.Random(n)
    trunk(m, 11, 0.24)
    with leaves(m):
        for i in range(13):
            t = i / 12
            w = 1.25 * math.sin(math.pi * min(1, 0.16 + 0.84 * (1 - t))) ** 0.7 + 0.12
            z = 1.6 + t * 10.4
            for k in range(6 if i < 11 else 4):
                a = k * math.tau / 6 + i * 0.52 + r.uniform(-0.2, 0.2)
                d = Vector((math.cos(a), math.sin(a), 0))
                card(m, d * w * 0.55 + Vector((0, 0, z)), 1.5, 2.5, 2, Vector((-d.y, d.x, 0)), Vector((0, 0, 1)) + d * 0.16, r.uniform(0.72, 0.95), 0.2 + 0.5 * t, 0.62 + 0.36 * t, d + Vector((0, 0, 0.35)))


@model("tree_acacia")
def acacia(m, n):
    """Umbrella thorn, 8 m high and 12 m wide."""
    r = random.Random(n)
    boughs = [(0, 0, 7.2, 2.3)] + ring(r, 5, 2.9, 6.9, 2.1) + ring(r, 6, 4.6, 6.3, 1.7, 0.5)
    crown(m, r, (6.0, 0.30), boughs, 6, 2.6, (0, 0, 4.4), 9, 0.26, -0.2)


def palm_tree(m, n, h, lean, fronds, size):
    r = random.Random(n)
    steps = 9
    for i in range(steps):
        t = i / (steps - 1)
        m.cyl(
            0.25 - 0.08 * t, h / steps * 1.08, (lean * t * t, 0, h * (t * 0.89 + 0.055)), "bark", seg=8, r2=0.22 - 0.08 * t, rot=(0, lean * t * 9, 0)
        )
    for i in range(6):
        m.ball(0.17, (lean + math.cos(i * 1.05) * 0.28, math.sin(i * 1.05) * 0.28, h * 0.93), "wood", seg=6)
    with leaves(m):
        for i in range(fronds):
            a = i * 2.39996 + r.uniform(-0.12, 0.12)
            rise = 1.25 - 1.55 * i / fronds + r.uniform(-0.1, 0.1)
            d = Vector((math.cos(a), math.sin(a), rise)).normalized()
            at = Vector((lean, 0, h * 0.985))
            side = d.cross(Vector((0, 0, 1))).normalized()
            for k in range(4):
                dd = (d + Vector((0, 0, -0.34 * k - 0.05 * k * k))).normalized()
                frond(m, at + dd * size * 0.125, size * 0.36, size * 0.255, side, dd, k, r.uniform(0.85, 1.12), 0.62 + 0.38 * max(0, 1 - i / fronds))
                at += dd * size * 0.25


def frond(m, center, w, h, right, up, part, tint, shade):
    """One quarter of a palm leaf, folded along its rib, so that the leaf can bend."""
    p = m.now
    c, r, u = Vector(center), Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    n = n if n.z > 0 else -n
    rows = []
    for k in (0, 1):
        row = []
        for i in (0, 1, 2):
            t = i / 2
            q = p.bm.verts.new(c + r * (t - 0.5) * w + u * (k - 0.5) * h - n * (0.16 * w * abs(2 * t - 1)))
            q[p.nrm] = (n + r * (t - 0.5) * 0.9 + Vector((0, 0, 0.3))).normalized()
            row.append((q, ((0.01 + t * 0.98) / 4, (1.99 - (part + k) / 4 * 0.98) / 2)))
        rows.append(row)
    for i in (0, 1):
        quad = [rows[0][i], rows[0][i + 1], rows[1][i + 1], rows[1][i]]
        f = p.bm.faces.new([q for q, _ in quad])
        f.smooth = True
        for l, (_, uv) in zip(f.loops, quad):
            l[p.col] = (tint, tint, tint, 1)
            l[p.uv1].uv = (uv[0], 1 - uv[1])
            l[p.uv2].uv = (0.3 + 0.3 * part, 1 - shade)


@model("tree_palm")
def palm(m, n):
    """Date palm, 12 m high."""
    palm_tree(m, n, 10.5, 1.3, 22, 4.2)


@model("tree_palm_jungle")
def palm_jungle(m, n):
    """Oil palm, 9 m high, with undergrowth at its foot."""
    palm_tree(m, n, 7.4, 0.5, 20, 4.6)
    r = random.Random(n)
    with leaves(m):
        for x, y, z, q in ring(r, 4, 1.7, 0.8, 1.1):
            bough(m, (x, y, z), q, 5, 1.9, 6, r, (0, 0, 0), 0.7, 0.0, 0.8)


def conifer(m, n, tile, h, layers, w):
    """Spruce: whorls of drooping branches, wide below, dense, with a pointed top."""
    r = random.Random(n)
    trunk(m, h * 0.96, 0.30)
    with leaves(m):
        for i in range(layers):
            t = i / (layers - 1)
            z = h * (0.10 + 0.84 * t)
            far = w * (1 - t) ** 0.88 + 0.30
            count = max(4, round(8 - 4 * t))
            for k in range(count):
                a = (k + r.uniform(-0.18, 0.18)) * math.tau / count + i * 0.83
                L = far * r.uniform(0.84, 1.12)
                droop = 0.34 - 0.62 * t + r.uniform(-0.08, 0.08)
                d = Vector((math.cos(a), math.sin(a), -droop)).normalized()
                side = Vector((-math.sin(a), math.cos(a), r.uniform(-0.22, 0.22)))
                light = Vector((math.cos(a) * 0.75, math.sin(a) * 0.75, 0.75))
                card(m, Vector((0, 0, z)) + d * L * 0.52, L * 1.02 + 0.35, L * 1.06, tile, side, d, r.uniform(0.80, 1.12), 0.25 + 0.4 * t, 0.42 + 0.56 * t, light)
        for a in (0, 1.05, 2.1):
            card(m, (0, 0, h * 0.965), 0.85, 1.7, tile, (math.cos(a), math.sin(a), 0), (0, 0, 1), 1, 0.6, 1, (0, 0, 1))


@model("tree_pine")
def pine(m, n):
    conifer(m, n, 2, 16.5, 15, 3.3)


@model("tree_snow_pine")
def snow_pine(m, n):
    conifer(m, n, 3, 15.0, 14, 3.1)


@model("tree_shrub")
def shrub_tree(m, n):
    """Olive tree or large thorn bush, 5 m high."""
    r = random.Random(n)
    boughs = [(0.2, 0, 4.0, 1.3)] + ring(r, 5, 1.6, 3.2, 1.3) + ring(r, 3, 1.1, 2.3, 1.0, 0.5)
    crown(m, r, (3.2, 0.26), boughs, 5, 1.75, (0, 0, 2.2), 8, 0.8)


@model("bush")
def bush(m, n):
    r = random.Random(n)
    with leaves(m):
        for x, y, z, q in [(0, 0, 0.95, 0.85)] + ring(r, 3, 0.8, 0.6, 0.75):
            bough(m, (x, y, z), q, 5, 1.35, 7, r, (0, 0, -0.4), 0.8, -0.1, 0.95)
    m.cyl(0.07, 0.8, (0, 0, 0.3), "bark", seg=5)


def stone(m, r, loc, seed, squash=0.72, color="rock"):
    def build():
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r)
        for v in bm.verts:
            q = noise.noise(v.co / r * 1.1 + Vector((seed * 7.3, seed * 3.1, 0))) * 0.38 + noise.noise(v.co / r * 2.7 + Vector((seed, 9, 0))) * 0.16
            v.co *= 1 + q
            v.co.z *= squash
        return bm

    m._emit(build, loc, (0, 0, seed * 77), color)


@model("rock_a", "rock_b", "rock_c")
def rock(m, n):
    k = "abc".index(n[-1])
    stone(m, 1.0, (0, 0, 0.25), k + 1)
    if k:
        stone(m, 0.55, (1.0, 0.5, 0.12), k + 5)
    if k == 2:
        stone(m, 0.4, (-0.7, -0.9, 0.08), 11)
        stone(m, 0.3, (0.5, -1.1, 0.05), 14)


@model("material_ore", "material_crate", "material_scrap")
def material(m, n):
    """Raw materials on the ground, shown several times per field."""
    paint("ore", 0.74, 0.42, 0.16, 0, 0.55, 0.45)
    paint("ore2", 0.30, 0.52, 0.60, 0, 0.5, 0.35)
    if n.endswith("ore"):
        stone(m, 0.95, (0, 0, 0.3), 3, 0.8, "ore")
        stone(m, 0.6, (0.9, 0.4, 0.2), 4, 0.8, "rock")
        stone(m, 0.55, (-0.6, 0.8, 0.2), 5, 0.8, "ore")
        for i in range(3):
            m.box(
                (0.22, 0.22, 1.0),
                (0.2 + i * 0.25 - 0.5, -0.2 + i * 0.1, 0.9),
                "ore2",
                bevel=0.06,
                rot=(18 * (i - 1), 22 * (i - 1), 40 * i),
                top=(0.3, 0.3),
            )
    elif n.endswith("crate"):
        m.crate((1.5, 1.3, 1.1), (0, 0, 0.55), "wood")
        m.crate((1.1, 1.1, 0.9), (0.2, 0.1, 1.55), "hazard")
        m.crate((1.0, 1.0, 0.8), (1.3, -0.5, 0.4), "tarp")
    else:
        for x, y, c in ((0, 0, "navy2"), (0.75, 0.1, "rust"), (0.35, 0.7, "yellow")):
            m.cyl(0.34, 1.0, (x, y, 0.5), c, seg=12, bevel=0.04)
        m.box((1.6, 0.3, 0.3), (-0.8, -0.5, 0.2), "rust", bevel=0.03, rot=(0, 0, 30))
        m.box((1.4, 0.12, 0.7), (-0.7, 0.5, 0.35), "steel", bevel=0.02, rot=(20, 0, -20))


# ---------------------------------------------------------------- wreckage and parachutes
@model("debris_a", "debris_b", "debris_c")
def debris(m, n):
    k = "abc".index(n[-1])
    if k == 0:
        m.box((0.7, 0.5, 0.08), (0, 0, 0), "dark", bevel=0.02, rot=(20, 10, 0))
        m.box((0.3, 0.3, 0.3), (0.2, 0, 0.1), "gun", bevel=0.05)
    elif k == 1:
        m.box((0.6, 0.5, 0.4), (0, 0, 0), "concrete2", bevel=0.12, rot=(20, 30, 10))
        m.cyl(0.03, 0.8, (0.1, 0, 0.2), "rust", seg=5, rot=(30, 20, 0))
    else:
        m.cyl(0.32, 0.2, (0, 0, 0), "rubber", seg=12, bevel=0.05)
        m.cyl(0.14, 0.22, (0, 0, 0), "steel", seg=8)


@model("parachute")
def parachute(m, n):
    m.ball(2.2, (0, 0, 4.2), "team", scale=(1, 1, 0.62), seg=16, half=True)
    m.ball(2.12, (0, 0, 4.15), "white", scale=(1, 1, 0.6), seg=16, half=True)
    for a in [i * math.tau / 8 for i in range(8)]:
        m.cyl(
            0.015,
            4.0,
            (math.cos(a) * 1.02, math.sin(a) * 1.02, 2.5),
            "white",
            seg=4,
            rot=(math.degrees(-math.sin(a)) * 0.52, math.degrees(math.cos(a)) * 0.52, 0),
        )
