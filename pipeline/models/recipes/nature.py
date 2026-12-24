"""
Trees, rocks, raw materials and everything that flies through the air as a projectile.

Trees have two parts. "trunk" uses the normal model material. "leaves" is made of cards that use the
leaf texture atlas (pipeline/textures/make_textures.py): 4 x 2 tiles, in this order:
  0 broad leaves   1 broad leaves, lighter   2 needles   3 snowy needles
  4 palm frond     5 shrub                   6 acacia    7 grass
For leaves, UV 1 is the atlas position, UV 2 is (sway strength, shadow), colour is a tint.
"""

import math, random
import bmesh
from mathutils import Vector, noise
from kit import model, paint


def card(m, center, w, h, tile, right, up, tint=1.0, sway=1.0, shade=1.0, bend=0.0):
    """One textured quad, optionally folded along the middle so it has some volume."""
    p = m.now
    c, r, u = Vector(center) - p.pivot, Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    tx, ty = tile % 4, tile // 4
    cols = 3 if bend else 2
    rows = [[], []]
    for i in range(cols):
        t = i / (cols - 1)
        fold = bend * (1 - abs(2 * t - 1)) if bend else 0
        for k in (0, 1):
            rows[k].append(
                (p.bm.verts.new(c + r * (t - 0.5) * w + u * (k - 0.5) * h + n * fold), ((tx + 0.02 + t * 0.96) / 4, (ty + 0.02 + (1 - k) * 0.96) / 2))
            )
    for i in range(cols - 1):
        quad = [rows[0][i], rows[0][i + 1], rows[1][i + 1], rows[1][i]]
        f = p.bm.faces.new([q[0] for q in quad])
        f.smooth = True
        for l, (_, uv) in zip(f.loops, quad):
            l[p.col] = (tint, tint, tint, 1)
            l[p.uv1].uv = (uv[0], 1 - uv[1])
            l[p.uv2].uv = (sway, 1 - shade)


def crown(m, center, radius, count, tile, size, rnd, flat=1.0):
    """Cloud of leaf cards on an ellipsoid. Cards near the bottom and inside are darker."""
    cx, cy, cz = center
    for i in range(count):
        z = 1 - 2 * (i + 0.5) / count
        a = i * 2.39996 + rnd.uniform(-0.3, 0.3)
        q = math.sqrt(max(0, 1 - z * z))
        k = rnd.uniform(0.62, 1.0)
        d = Vector((math.cos(a) * q, math.sin(a) * q, z))
        pos = Vector((cx + d.x * radius * k, cy + d.y * radius * k, cz + d.z * radius * flat * k))
        side = d.cross(Vector((0, 0, 1)))
        side = side.normalized() if side.length > 0.1 else Vector((1, 0, 0))
        up = (side.cross(d) * -1 + d * rnd.uniform(-0.2, 0.5) + Vector((0, 0, 0.35))).normalized()
        s = size * rnd.uniform(0.8, 1.25)
        card(
            m,
            pos,
            s,
            s,
            tile,
            side + Vector((0, 0, rnd.uniform(-0.3, 0.3))),
            up,
            rnd.uniform(0.78, 1.12),
            0.4 + 0.6 * k,
            max(0.35, min(1, 0.55 + 0.5 * d.z * 0.7 + (k - 0.6) * 0.5)),
            s * 0.12,
        )


def trunk(m, h, r, lean=(0, 0), color="bark", branches=0, rnd=None):
    m.loft(
        [(0, r * 1.5, r * 1.5, 0), (h * 0.12, r, r, lean[1] * 0.1), (h * 0.6, r * 0.7, r * 0.7, lean[1] * 0.5), (h, r * 0.35, r * 0.35, lean[1])],
        color,
        axis="z",
        seg=7,
    )
    for i in range(branches):
        a = i * 2.4
        L = h * 0.4
        z = h * (0.55 + 0.12 * i)
        m.cyl(
            r * 0.3,
            L,
            (math.cos(a) * L * 0.36, math.sin(a) * L * 0.36, z + L * 0.3),
            color,
            seg=5,
            r2=r * 0.12,
            rot=(math.degrees(math.sin(a)) * -0.8, math.degrees(math.cos(a)) * 0.8, 0),
        )


def leaves(m):
    return m.part("leaves", (0, 0, 0))


@model("tree_broadleaf", "tree_broadleaf_b")
def broadleaf(m, n):
    r = random.Random(n)
    b = n.endswith("b")
    trunk(m, 3.6 if b else 3.0, 0.26, branches=3)
    with leaves(m):
        crown(m, (0, 0, 5.2 if b else 4.5), 2.3 if b else 2.1, 30, 1 if b else 0, 2.2, r, 1.1)
        for a in range(3):
            crown(m, (math.cos(a * 2.1) * 1.4, math.sin(a * 2.1) * 1.4, (4.0 if b else 3.5) + r.uniform(-0.3, 0.6)), 1.4, 12, 0, 1.7, r, 0.8)


@model("tree_cypress")
def cypress(m, n):
    r = random.Random(n)
    trunk(m, 2.4, 0.18)
    with leaves(m):
        for i in range(6):
            t = i / 5
            crown(m, (0, 0, 1.5 + t * 5.6), (1.0 - t * 0.75) * (1 if i else 0.85), 9 if i < 5 else 5, 0, 1.25 - t * 0.45, r, 1.2)


@model("tree_acacia")
def acacia(m, n):
    r = random.Random(n)
    trunk(m, 3.8, 0.2, branches=4)
    with leaves(m):
        for a, d, z in ((0, 0, 4.7), (0.4, 1.7, 4.3), (2.5, 1.8, 4.4), (4.5, 1.6, 4.2)):
            crown(m, (math.cos(a) * d, math.sin(a) * d, z), 1.7, 14, 6, 1.8, r, 0.3)


def palm_tree(m, n, h, lean, fronds, size):
    r = random.Random(n)
    for i in range(7):
        t = i / 6
        m.cyl(0.2 - 0.06 * t, h / 6 * 1.02, (lean * t * t, 0, h * (t * 0.86 + 0.07)), "bark", seg=7, r2=0.18 - 0.06 * t, rot=(0, lean * t * 12, 0))
    for i in range(4):
        m.ball(0.16, (lean + math.cos(i * 1.6) * 0.2, math.sin(i * 1.6) * 0.2, h * 0.92), "wood", seg=6)
    with leaves(m):
        for i in range(fronds):
            a = i * math.tau / fronds + r.uniform(-0.15, 0.15)
            drop = r.uniform(-0.15, 0.75)
            d = Vector((math.cos(a), math.sin(a), 0.55 - drop)).normalized()
            start = Vector((lean, 0, h * 0.97))
            side = d.cross(Vector((0, 0, 1))).normalized()
            for k in range(3):
                dd = (d + Vector((0, 0, -0.42 * k))).normalized()
                c = start + dd * size * 0.19
                card_seg(m, c, size * 0.42, size * 0.38, 4, side, dd, k, r.uniform(0.85, 1.1))
                start += dd * size * 0.38


def card_seg(m, center, w, h, tile, right, up, seg, tint):
    """One third of a frond, so that it can bend."""
    p = m.now
    c, r, u = Vector(center), Vector(right).normalized(), Vector(up).normalized()
    n = r.cross(u)
    tx, ty = tile % 4, tile // 4
    v = []
    for k in (0, 1):
        for i in (0, 1, 2):
            t = i / 2
            v.append(
                (
                    p.bm.verts.new(c + r * (t - 0.5) * w + u * (k - 0.5) * h - n * (0.12 * w * abs(2 * t - 1))),
                    ((tx + 0.02 + t * 0.96) / 4, (ty + 0.98 - (seg + k) / 3 * 0.96) / 2),
                )
            )
    for i in (0, 1):
        quad = [v[i], v[i + 1], v[i + 4], v[i + 3]]
        f = p.bm.faces.new([q[0] for q in quad])
        f.smooth = True
        for l, (_, uv) in zip(f.loops, quad):
            l[p.col] = (tint, tint, tint, 1)
            l[p.uv1].uv = (uv[0], 1 - uv[1])
            l[p.uv2].uv = (0.3 + 0.35 * seg, 0.2 - 0.1 * seg)


@model("tree_palm")
def palm(m, n):
    palm_tree(m, n, 6.0, 0.9, 11, 3.0)


@model("tree_palm_jungle")
def palm_jungle(m, n):
    palm_tree(m, n, 5.0, 0.5, 9, 2.8)
    r = random.Random(n)
    with leaves(m):
        crown(m, (0, 0, 0.9), 1.5, 10, 5, 1.6, r, 0.5)


def conifer(m, n, tile, h, layers, w):
    r = random.Random(n)
    trunk(m, h * 0.95, 0.2)
    with leaves(m):
        for i in range(layers):
            t = i / (layers - 1)
            z = h * (0.2 + 0.76 * t)
            rad = w * (1 - t) ** 0.85 + 0.22
            cards = max(4, int(8 * (1 - t * 0.5)))
            for k in range(cards):
                a = k * math.tau / cards + i * 0.7
                d = Vector((math.cos(a), math.sin(a), -0.38)).normalized()
                side = Vector((-math.sin(a), math.cos(a), 0))
                card(
                    m,
                    Vector((0, 0, z)) + d * rad * 0.55,
                    rad * 1.15 + 0.3,
                    rad * 1.2 + 0.25,
                    tile,
                    side,
                    Vector((-d.x, -d.y, -d.z)),
                    r.uniform(0.8, 1.1),
                    0.3 + 0.4 * t,
                    0.5 + 0.5 * t,
                    0.12,
                )
        card(m, (0, 0, h * 1.0), 0.7, 1.4, tile, (1, 0, 0), (0, 0, 1), 1, 0.6, 1)
        card(m, (0, 0, h * 1.0), 0.7, 1.4, tile, (0, 1, 0), (0, 0, 1), 1, 0.6, 1)


@model("tree_pine")
def pine(m, n):
    conifer(m, n, 2, 7.6, 9, 2.1)


@model("tree_snow_pine")
def snow_pine(m, n):
    conifer(m, n, 3, 7.0, 9, 2.0)


@model("tree_shrub")
def shrub_tree(m, n):
    r = random.Random(n)
    trunk(m, 1.4, 0.12, branches=3)
    with leaves(m):
        crown(m, (0, 0, 1.9), 1.3, 16, 5, 1.4, r, 0.7)


@model("bush")
def bush(m, n):
    r = random.Random(n)
    with leaves(m):
        crown(m, (0, 0, 0.55), 0.95, 13, 5, 1.15, r, 0.7)
    m.cyl(0.05, 0.5, (0, 0, 0.2), "bark", seg=5)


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
