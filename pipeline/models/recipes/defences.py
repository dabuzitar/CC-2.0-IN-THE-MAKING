"""
Missile silos and fixed defences in real size. The front looks to +X.
Turrets and guns are built looking straight along +X: the game turns and lifts them.
Marks: muzzle (barrel or tube that fires), rail (missiles, where a gun stands beside them).
"""

import math, random
import bmesh
from mathutils import Vector
from kit import model
from architecture import *

T = 0.25  # height of paved ground


# ---------------------------------------------------------------- parts
def ground(m, w, d, color="gravel"):
    """Levelled place of gravel or beaten earth with worn edges."""
    a, b = w / 2, d / 2
    c = min(a, b) * 0.16
    m.plan([(a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c), (-a + c, -b), (a - c, -b)], 1.1, (0, 0, -0.98), color, bevel=0)
    return 0.12


def banks(m, w, d, h, out, x=0, y=0, z=0.0, color="turf", sides="+x-x+y-y"):
    """Sloping earth around a raised platform of w x d."""
    a, b, A, B = w / 2, d / 2, w / 2 + out, d / 2 + out
    for side in ("+x", "-x", "+y", "-y"):
        if side not in sides:
            continue
        s = 1 if side[0] == "+" else -1
        q = [(s * a, -b, h), (s * a, b, h), (s * A, B, -0.6), (s * A, -B, -0.6)] if side[1] == "x" else [(a, s * b, h), (-a, s * b, h), (-A, s * B, -0.6), (A, s * B, -0.6)]
        if s < 0:
            q = q[::-1]

        def build(q=q):
            bm = bmesh.new()
            n = 6
            top = [Vector(q[0]).lerp(Vector(q[1]), i / n) for i in range(n + 1)]
            low = [Vector(q[3]).lerp(Vector(q[2]), i / n) for i in range(n + 1)]
            rng = random.Random(len(sides) + int(w))
            rows = [[bm.verts.new(p) for p in top]]
            for f in (0.35, 0.7):
                rows.append([bm.verts.new(t.lerp(l, f) + Vector((0, 0, rng.uniform(-0.14, 0.2)))) for t, l in zip(top, low)])
            rows.append([bm.verts.new(p) for p in low])
            for r0, r1 in zip(rows, rows[1:]):
                for i in range(n):
                    bm.faces.new((r0[i], r1[i], r1[i + 1], r0[i + 1])).smooth = True
            return bm

        m._emit(build, (x, y, z), (0, 0, 0), color)


def pierced(m, w, d, r, z, h, color="concrete", inner="bunker_dark", seg=40):
    """Thick plate with a round shaft in its middle."""
    a, b = w / 2, d / 2
    turns = sorted({round(math.tau * i / seg, 6) for i in range(seg)} | {round(math.atan2(sy * b, sx * a) % math.tau, 6) for sx in (-1, 1) for sy in (-1, 1)})

    def edge(t):
        c, s = math.cos(t), math.sin(t)
        k = min(a / abs(c) if abs(c) > 1e-6 else 1e9, b / abs(s) if abs(s) > 1e-6 else 1e9)
        return c * k, s * k

    def build(part):
        bm = bmesh.new()
        n = len(turns)
        for i in range(n):
            t, u = turns[i], turns[(i + 1) % n]
            (x0, y0), (x1, y1) = edge(t), edge(u)
            i0, i1 = (math.cos(t) * r, math.sin(t) * r), (math.cos(u) * r, math.sin(u) * r)
            v = lambda p, q: bm.verts.new((p[0], p[1], q))
            if part == "in":
                bm.faces.new((v(i1, h), v(i1, 0), v(i0, 0), v(i0, h)))
            else:
                bm.faces.new((v(i0, h), v((x0, y0), h), v((x1, y1), h), v(i1, h)))
                bm.faces.new((v((x0, y0), h), v((x0, y0), 0), v((x1, y1), 0), v((x1, y1), h)))
        return bm

    m._emit(lambda: build("out"), (0, 0, z), (0, 0, 0), color)
    m._emit(lambda: build("in"), (0, 0, z), (0, 0, 0), inner)


def collar(m, r0, r1, z, h, seg=40, color="concrete2"):
    """Raised ring around a shaft with a painted warning edge."""

    def build():
        bm = bmesh.new()
        for i in range(seg):
            t, u = math.tau * i / seg, math.tau * (i + 1) / seg
            p = lambda a, r, q: bm.verts.new((math.cos(a) * r, math.sin(a) * r, q))
            bm.faces.new((p(t, r0, h), p(t, r1, h), p(u, r1, h), p(u, r0, h)))
            bm.faces.new((p(t, r1, h), p(t, r1 + h * 0.3, 0), p(u, r1 + h * 0.3, 0), p(u, r1, h)))
            bm.faces.new((p(u, r0, h), p(u, r0, -1), p(t, r0, -1), p(t, r0, h)))
        return bm

    m._emit(build, (0, 0, z), (0, 0, 0), color)
    n = 28
    for i in range(n):
        a = 360 * i / n
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        q = r1 - 0.32
        m.box((0.46, q * math.tau / n * 0.98, 0.03), (c * q, s * q, z + h + 0.012), "band_yellow" if i % 2 else "band_black", bevel=0, rot=(0, 0, a))


def lids(m, R, z, h):
    """Two armoured halves on rails that slide apart along Y. In front of them lies the open shaft."""
    for name, s in (("door_l", 1), ("door_r", -1)):
        k = R * 0.42
        pts = [(-R, 0), (R, 0), (R, k), (k, R), (-k, R), (-R, k)]
        pts = [(x, s * y) for x, y in pts]
        if s < 0:
            pts = pts[::-1]
        with m.part(name, (0, s * R * 0.5, z)):
            m.plan(pts, h * 0.72, (0, s * 0.02, z + 0.06), "tank_grey", bevel=h * 0.10)
            m.plan([(x * 0.80, y * 0.80 + s * R * 0.06) for x, y in pts], h * 0.28, (0, s * 0.02, z + h * 0.76), "concrete2", bevel=h * 0.06)
            for i in range(3):
                m.box((R * (1.42 - i * 0.30), R * 0.07, h * 0.16), (0, s * R * (0.20 + i * 0.22), z + h * 1.06), "tank_grey", bevel=0.02)
            m.box((R * 1.92, R * 0.075, 0.03), (0, s * R * 0.05, z + h * 0.80), "band_yellow", bevel=0)
            m.box((R * 0.55, R * 0.30, 0.03), (0, s * R * 0.42, z + h * 1.055), "team2", bevel=0)
            for q in (-1, 1):
                m.box((R * 0.20, R * 0.62, h * 0.34), (q * R * 0.94, s * R * 0.30, z + h * 0.22), "steel", bevel=0.02)
                m.cyl(R * 0.045, R * 0.5, (q * R * 0.42, s * R * 0.9, z + h * 0.45), "chrome", "y", seg=8)
    for q in (-1, 1):
        for s in (-1, 1):
            m.box((R * 0.075, R * 1.5, 0.12), (q * R * 0.94, s * R * 1.42, z + 0.05), "steel", bevel=0)
            m.box((R * 0.26, R * 1.6, 0.10), (q * R * 0.94, s * R * 1.42, z - 0.02), "concrete2", bevel=0)
            m.box((R * 0.3, 0.4, h * 0.6), (q * R * 0.94, s * R * 2.2, z + h * 0.3), "band_yellow", bevel=0.03)


def nose(m, r, z, h, color="steam_white", bands=("band_black", "band_red")):
    """The upper end of the missile that waits in the shaft."""
    with m.part("missile", (0, 0, z)):
        L = h
        m.cyl(r, L * 0.45, (0, 0, z + L * 0.225), color, seg=22)
        m.cyl(r, L * 0.33, (0, 0, z + L * 0.615), color, seg=22, r2=r * 0.62)
        m.cyl(r * 0.62, L * 0.17, (0, 0, z + L * 0.865), "round_grey", seg=22, r2=r * 0.24)
        m.ball(r * 0.25, (0, 0, z + L * 0.945), "round_grey", seg=12)
        for i, b in enumerate(bands):
            m.cyl(r * 1.012, 0.13, (0, 0, z + L * (0.16 + 0.17 * i)), b, seg=22)


def hatch_cell(m, x, y, z, s=2.6, turn=0, number=None):
    """Upright launch tube under a small armoured flap."""
    with m.at(x, y, z, turn):
        m.box((s * 1.35, s * 1.35, 0.5), (0, 0, 0.25), "concrete2", bevel=0.05)
        m.box((s, s, 0.30), (0, 0, 0.66), "tank_grey", bevel=0.08)
        m.cyl(s * 0.34, 0.10, (0, 0, 0.85), "steel", seg=18)
        m.cyl(s * 0.26, 0.06, (0, 0, 0.91), "tank_grey", seg=18)
        m.box((0.26, s * 0.8, 0.34), (-s * 0.56, 0, 0.72), "dark", bevel=0.03)
        for a in (-1, 1):
            m.cyl(0.07, s * 0.5, (-s * 0.30, a * s * 0.36, 0.86), "chrome", "x", seg=8)
            for b in (-1, 1):
                m.box((0.34, 0.12, 0.02), (a * s * 0.42, b * s * 0.42, 0.82), "band_yellow", bevel=0)


def guarded(m, w, d, gate=9.0, double=True, h=2.5):
    """Double security fence with a gap for the road on +X."""
    a, b = w / 2, d / 2
    wire_fence(m, [(a, -gate / 2), (a, -b), (-a, -b), (-a, b), (a, b), (a, gate / 2)], 0.0, h)
    if double:
        i = 2.6
        wire_fence(m, [(a - i, -gate / 2), (a - i, -b + i), (-a + i, -b + i), (-a + i, b - i), (a - i, b - i), (a - i, gate / 2)], 0.0, h * 0.8, barbed=False)


def hesco_arc(m, r, z, gap=(150, 210), s=1.25, rows=1, x=0, y=0):
    """Round wall of earth baskets with an opening at the back."""
    n = max(8, round(math.tau * r / (s + 0.05)))
    for k in range(rows):
        for i in range(n):
            a = 360 * (i + 0.5 * (k % 2)) / n
            if gap[0] < a % 360 < gap[1]:
                continue
            with m.at(x + math.cos(math.radians(a)) * r, y + math.sin(math.radians(a)) * r, z + k * s, a):
                m.box((s, s * 1.0, s), (0, 0, s / 2), "sandbag", bevel=0.08)
                m.box((s * 0.84, s * 0.84, 0.07), (0, 0, s + 0.01), "earth", bevel=0)
                m.box((0.03, 0.04, s), (s / 2 + 0.01, s * 0.49, s / 2), "steel", bevel=0)
                for q in (0.33, 0.66):
                    m.box((0.03, s, 0.03), (s / 2 + 0.01, 0, s * q), "steel", bevel=0)


def boxes(m, x, y, z, turn=0, n=3, long=1.2):
    """Stacked ammunition boxes."""
    with m.at(x, y, z, turn):
        for i in range(n):
            for k in range(2 if i < n - 1 else 1):
                m.box((long, 0.42, 0.34), (0.04 * k, (i - (n - 1) / 2) * 0.48 + 0.2 * k, 0.17 + k * 0.35), "olive" if (i + k) % 3 else "olive_dark", bevel=0.02)


def trailer(m, x, y, z, L, W=2.6, turn=0, axles=2, legs=True):
    """Low military trailer; its deck lies 1.15 m above the ground."""
    with m.at(x, y, z, turn):
        m.box((L, W, 0.26), (0, 0, 1.02), "olive_dark", bevel=0.02)
        m.box((L * 0.96, 0.5, 0.3), (0, 0, 0.80), "dark", bevel=0)
        wheels(m, [-L * 0.30 + i * 1.25 for i in range(axles)], W * 0.40, 0.5, 0.36)
        m.box((1.8, 0.24, 0.18), (L / 2 + 0.8, 0, 0.75), "steel", bevel=0)
        if legs:
            for q in (-0.44, 0.40):
                for s in (-1, 1):
                    m.box((0.18, 1.1, 0.18), (L * q, s * (W / 2 + 0.4), 0.9), "olive", bevel=0)
                    m.cyl(0.09, 0.9, (L * q, s * (W / 2 + 0.9), 0.5), "chrome", seg=8)
                    m.cyl(0.34, 0.08, (L * q, s * (W / 2 + 0.9), 0.05), "steel", seg=12)


def cabin(m, x, y, z, turn=0, L=6.0, color="olive", roof="team2", net=None):
    """Command shelter on a lorry: windowless box with coolers, ladder and masts."""
    with m.at(x, y, z, turn):
        truck(m, 0, 0, 0, 0, color, "flat", 9.0)
        m.box((5.9, 2.5, 2.3), (-1.4, 0, 2.5), color, bevel=0.05)
        for i in range(5):
            m.box((0.08, 2.54, 2.2), (-4.1 + i * 1.3, 0, 2.5), "olive_dark", bevel=0)
        m.box((0.06, 0.9, 1.8), (-4.38, 0, 2.4), "olive_dark", bevel=0)
        m.box((1.0, 1.5, 0.6), (1.0, 0, 3.8), "box_grey", bevel=0.03)
        m.cyl(0.4, 0.06, (1.0, 0, 4.13), "dark", seg=14)
        m.box((1.8, 1.2, 0.03), (-1.8, 0, 3.67), roof, bevel=0)
        m.antenna((-3.8, 0.9, 3.65), 4.2)
        m.antenna((-3.8, -0.9, 3.65), 3.0)


def cable(m, pts, r=0.07):
    pipe(m, [(x, y, z) for x, y, z in pts], r, "rubber")


def panel_radar(m, w, h, tilt=20, rows=9, color="olive", face="olive_dark"):
    """Flat antenna that looks to +X, its lower edge at the origin; ribs on its back."""
    t = math.radians(tilt)
    ux, uz = -math.sin(t), math.cos(t)  # up along the face
    nx, nz = math.cos(t), math.sin(t)  # out of the face
    P = lambda u, o: (ux * u + nx * o, uz * u + nz * o)
    x, z = P(h / 2, 0)
    m.box((0.34, w, h), (x, 0, z), color, bevel=0.05, rot=(0, -tilt, 0))
    x, z = P(h / 2, 0.19)
    m.box((0.06, w * 0.95, h * 0.94), (x, 0, z), face, bevel=0, rot=(0, -tilt, 0))
    for i in range(rows):
        x, z = P(h * (0.06 + 0.88 * (i + 0.5) / rows), 0.24)
        m.box((0.05, w * 0.93, h * 0.94 / rows * 0.45), (x, 0, z), "tank_grey" if color != "olive" else "olive", bevel=0, rot=(0, -tilt, 0))
    for i in range(4):
        x, z = P(h / 2, -0.26)
        m.box((0.22, 0.12, h * 0.96), (x, -w * 0.42 + w * 0.28 * i, z), "olive_dark", bevel=0, rot=(0, -tilt, 0))


def canisters(m, L, s, rows=2, cols=2, tail=0.30, color="olive"):
    """Pack of launch tubes along +X around the origin (the axle). Returns the height of every tube."""
    out = []
    for r in range(rows):
        for c in range(cols):
            y, z = (c - (cols - 1) / 2) * s * 1.06, 0.35 + s * 0.5 + r * s * 1.05
            x = L * (0.5 - tail)
            m.box((L, s, s), (x, y, z), color, bevel=0.04)
            m.box((0.06, s * 0.9, s * 0.9), (x + L / 2 + 0.02, y, z), "olive_dark", bevel=0)
            m.cyl(s * 0.36, 0.05, (x + L / 2 + 0.05, y, z), "steam_white", "x", seg=16)
            m.box((0.06, s * 0.9, s * 0.9), (x - L / 2 - 0.02, y, z), "dark", bevel=0)
            for i in range(6):
                m.box((0.11, s * 1.05, s * 1.05), (x - L / 2 + 0.2 + (L - 0.4) * i / 5, y, z), "olive_dark", bevel=0)
            m.box((0.5, 0.02, 0.16), (x + L * 0.30, y + s * 0.53, z + 0.1), "band_yellow", bevel=0)
            m.mark("muzzle", (x + L / 2 + 0.3, y, z))
            out.append(z)
    m.box((L * 0.86, s * cols * 1.02, 0.22), (L * (0.5 - tail), 0, 0.22), "olive_dark", bevel=0.02)
    return out


# ---------------------------------------------------------------- silos
@model("missile_complex", longest=5)
def missile_complex(m, n):
    """88 x 72 m: central shaft with sliding lids, eight launch cells around it, two stores under earth, launch lorries, control house, radar."""
    slabs(m, -43, -35, 43, 35, 6, 5, T, "concrete2")
    # raised platform with the shaft
    w, h = 27.0, 1.7
    pierced(m, w, w, 1.75, T - 0.02, h, "concrete")
    z = T + h
    m.cyl(1.9, 0.06, (0, 0, T + 0.05), "hole", seg=30)
    collar(m, 1.72, 2.9, z - 0.02, 0.45, 32)
    lids(m, 2.5, z + 0.46, 0.8)
    nose(m, 0.62, T + 0.1, 2.0, "round_grey")
    for s in (-1, 1):
        for i in range(4):
            hatch_cell(m, -9.6 + i * 6.4, s * 10.4, z, 2.7, 90 * s)
        m.box((0.5, w, 0.5), (s * (w / 2 - 0.2), 0, z - 0.1), "band_yellow", bevel=0.02)
        m.box((w, 0.5, 0.5), (0, s * (w / 2 - 0.2), z - 0.1), "band_yellow", bevel=0.02)
        for i in range(5):  # steps and exhaust grids
            m.box((0.45, 3.0, h * (1 - i / 5)), (s * (w / 2 + 0.25 + i * 0.45), 7.5, T + h * (1 - i / 5) / 2), "concrete", bevel=0)
        m.box((3.4, 2.2, 0.3), (s * 8.6, 0, z + 0.1), "bunker_dark", bevel=0.03)
        for i in range(8):
            m.box((0.12, 2.0, 0.1), (s * 8.6 - 1.4 + i * 0.4, 0, z + 0.28), "steel", bevel=0)
        for q in (-1, 1):
            m.cyl(0.1, 2.2, (s * 12.6, q * 12.6, z + 1.1), "steel", seg=6)
            m.box((0.4, 0.4, 0.36), (s * 12.6, q * 12.6, z + 2.3), "red_lamp", bevel=0.03)
    m.mark("muzzle", (0, 0, z + 1.6))
    # stores under earth, their doors look to the platform
    for y in (-20.5, 20.5):
        magazine(m, -31, y, -90, 0.82)
        bomb_trolley(m, -17.6, y + 4, T, 10, "big", 3)
    pipe(m, [(-20, 5, T + 0.2), (-16, 5, T + 0.2), (-13.4, 5, T + 1.4)], 0.22, "pipe")
    # launch lorries: one with its tube raised, one ready to drive, one being loaded
    for y, up in ((22, 58), (-22, 58)):
        m.box((21, 7.6, 0.05), (29, y, T + 0.03), "tarmac", bevel=0)
        for s in (-1, 1):
            stripe(m, 19, y + s * 3.6, 39.4, y + s * 3.6, 0.2, T + 0.07, "band_yellow")
        transporter(m, 28.6, y, T + 0.05, 0, 15.5, "olive", 0.82, up)
    transporter(m, 2, -28.6, T, 180, 15.5, "olive", 0.82, 0)
    # control house, radar on its roof, dish, mast
    house(m, 17, 10, 2, 3, 28.4, T, wall="plaster_olive", bay=2.9, open=0.42, kit=3)
    with m.at(3, 23.3, T, -90):
        door(m, 0, 1.6, 2.3, "sheet_green", steps=1)
    dish(m, -10.6, 28, T, 2.9, 44, 20, "dish")
    m.cyl(2.2, 0.8, (-10.6, 28, T + 0.4), "concrete2", seg=20)
    lattice(m, 16.6, 29.6, T, 21, 2.0, 0.7, "steel", 8, 0.13)
    m.mark("beacon", (16.6, 29.6, T + 21.4))
    for i in range(3):
        m.box((0.3, 1.5, 0.9), (17.0, 29.6, 8 + i * 5), "steam_white", bevel=0.03)
    for i in range(2):
        generator(m, -8 + i * 5.4, -31.6 + 0.2, T, 0)
    # crane for loading the shaft
    column_crane(m, 17.4, 6.4, T, 11, 19, "crane", "band_yellow")
    road_y = 4.6
    m.box((24, 2 * road_y, 0.05), (31, 0, T + 0.02), "tarmac", bevel=0)
    stripe(m, 20, 0, 42.6, 0, 0.18, T + 0.06, "line", 2.4, 2.0)
    guard_house(m, 39.4, 6.8, T, 0, 11)
    wall_line(m, [(43.6, -7.6), (43.6, -35.6), (-43.6, -35.6), (-43.6, 35.6), (43.6, 35.6), (43.6, 8.8)], 2.8, color="bunker")
    for x, y in ((41.4, 33.6), (41.4, -33.6), (-15.4, 33.6), (-15.4, -33.6)):
        mast_light(m, x, y, T, 17, math.degrees(math.atan2(-y, -x)))
    flagpole(m, 36.6, -8.6, T, 12)


@model("nuclear_silo", longest=5)
def nuclear_silo(m, n):
    """80 x 80 m: the shaft of an intercontinental missile in a raised concrete platform, banks of earth, double fence, watch towers, transporter."""
    g = ground(m, 76, 76, "gravel")
    # platform with banks and ramp
    w, h = 38.0, 3.0
    pierced(m, w, w, 2.75, 0.0, h, "concrete")
    m.cyl(2.9, 0.06, (0, 0, 0.18), "hole", seg=36)
    banks(m, w, w, h, 6.0)
    for i in range(1, 4):  # joints between the slabs
        for s in (-1, 1):
            q = -w / 2 + w * i / 4
            if abs(q) > 5:
                m.box((w, 0.08, 0.02), (0, q, h + 0.004), "dark", bevel=0)
                m.box((0.08, w, 0.02), (q, 0, h + 0.004), "dark", bevel=0)
    m.prism([(w / 2 - 0.2, h + 0.012), (w / 2 - 0.2, -0.4), (33, -0.4), (33, 0.2)], 8.4, (0, 0, 0), "tarmac", bevel=0)
    m.box((8, 8.4, 1.1), (36.4, 0, -0.34), "tarmac", bevel=0)
    for s in (-1, 1):
        m.prism([(w / 2 - 0.4, h + 0.55), (w / 2 - 0.4, -0.4), (33, -0.4), (33, 0.8)], 0.5, (0, s * 4.4, 0), "bunker", bevel=0)
    collar(m, 2.72, 4.6, h, 0.65, 44)
    lids(m, 4.0, h + 0.66, 1.25)
    nose(m, 1.08, 0.24, 3.0)
    for i in range(20):
        a = math.tau * i / 20
        m.cyl(0.13, 0.12, (math.cos(a) * 3.3, math.sin(a) * 3.3, h + 0.71), "steel", seg=8)
    # exhaust shafts, crew hatch, pipes, instruments
    for s in (-1, 1):
        m.box((4.6, 5.2, 0.7), (s * 11.4, 0, h + 0.3), "bunker", bevel=0.05)
        for i in range(12):
            m.box((0.16, 4.7, 0.12), (s * 11.4 - 1.95 + i * 0.355, 0, h + 0.7), "steel", bevel=0)
        for q in (-1, 1):
            m.cyl(0.14, 1.5, (s * 17.6, q * 17.6, h + 0.75), "steel", seg=8)
            m.box((0.5, 0.5, 0.42), (s * 17.6, q * 17.6, h + 1.6), "red_lamp", bevel=0.04)
    m.cyl(1.5, 0.9, (12.6, 12.4, h + 0.4), "bunker", seg=22, bevel=0.05)
    m.cyl(1.15, 0.24, (12.6, 12.4, h + 0.96), "tank_grey", seg=22, bevel=0.03)
    m.cyl(0.5, 0.06, (12.6, 12.4, h + 1.2), "band_yellow", seg=14)
    m.box((3.4, 2.4, 2.5), (-13.4, 13.2, h + 1.25), "bunker", bevel=0.05)
    m.box((0.12, 1.1, 2.0), (-11.66, 13.2, h + 1.0), "sheet_green", bevel=0)
    m.box((3.9, 2.9, 0.24), (-13.4, 13.2, h + 2.6), "concrete", bevel=0.02)
    for i in range(3):
        m.cyl(0.42, 2.0, (-14.6 + i * 1.3, -13.8, h + 1.0), "tank_white", seg=14, bevel=0.05)
    pipe(m, [(-13.4, -12.8, h + 0.3), (-13.4, -6, h + 0.3), (-5.2, -4.6, h + 0.3)], 0.16, "pipe")
    m.cyl(5.9, 0.02, (0, 0, h + 0.006), "stain", seg=30)
    for a in range(0, 360, 30):  # painted ring
        with m.at(0, 0, h + 0.016, a):
            m.box((0.3, 3.0, 0.02), (16.6, 0, 0), "paint_white", bevel=0)
    m.mark("muzzle", (0, 0, h + 2.4))
    # road around the platform with transporter, crane lorry and service cars
    m.box((58, 8.0, 0.06), (3, -31.4, g + 0.01), "tarmac", bevel=0)
    m.box((8.0, 28, 0.06), (32.6, -17, g + 0.02), "tarmac", bevel=0)
    transporter(m, 4, -31.2, g + 0.05, 0, 23, "tank_grey", 1.25, 0)
    truck(m, -17.4, -31.4, g + 0.05, 0, "olive", "box", 9.4)
    car(m, 26, -32.4, g + 0.05, 180, "olive", True)
    # control bunker under earth, generators, fuel, mast, radio cones
    magazine(m, -30.6, 25.6, -180 - 0, 0.62)
    house(m, 13, 8, 1, 8, 31, g, wall="bunker", fh=3.8, sill=1.6, head=2.5, bay=3.0, open=0.3, kit=5, trim="bunker_dark")
    with m.at(8, 26.9, g, -90):
        door(m, 2.6, 1.3, 2.2, "sheet_green")
        door(m, -3.4, 2.4, 2.6, "sheet_green", canopy=False)
    m.box((5, 3, 0.05), (8, 31, g + 4.4), "team2", bevel=0)
    generator(m, -2.8, 32.4, g, 90)
    generator(m, -6.4, 32.4, g, 90)
    for i in range(2):
        tank_h(m, 22.6, 28.6 + i * 3.6, g, 1.15, 7.0)
    lattice(m, -33.2, 0, g, 27, 2.6, 0.8, "steel", 10, 0.15)
    m.mark("beacon", (-33.2, 0, g + 27.4))
    for i in range(4):
        m.box((1.2, 0.3, 0.9), (-33.2, 0.5, 8 + i * 5.4), "steam_white", bevel=0.03)
    for i, (x, y) in enumerate(((-32, -13), (-32, -20))):
        m.cyl(1.7, 0.5, (x, y, g + 0.2), "concrete2", seg=18)
        m.cyl(1.2, 5.0, (x, y, g + 2.9), "radome_light", seg=18, r2=0.12)
    dish(m, -31.6, 11.6, g, 1.9, 40, 160, "dish")
    # guards
    for x, y, t in ((34.4, 34.4, 225), (-34.4, -34.4, 45)):
        watch_tower(m, x, y, 0, 9, t)
    guard_house(m, 36.0, 6.6, 0.2, 0, 10)
    guarded(m, 79, 79, 10.5)
    for x, y in ((34.4, -36), (-36, 34.6), (20, 22), (-22, -22)):
        mast_light(m, x, y, 0, 15, math.degrees(math.atan2(-y, -x)))
    flagpole(m, 30.6, 8.4, g, 11)


# ---------------------------------------------------------------- against aircraft and missiles
@model("sam_site", longest=4)
def sam_site(m, n):
    """40 x 40 m: two launchers behind earth banks, turning radar, command shelter under a net, generators, reload lorry."""
    g = ground(m, 38.6, 38.6)
    # horseshoes of earth around both launchers
    for s in (-1, 1):
        with m.at(8.2, s * 9.4, 0):
            earth_bank(m, 4.6, 17.4, 2.7, 8.8, 0, 0, "turf", 0.36)
            earth_bank(m, 14.0, 4.2, 2.7, 1.6, s * 8.0, 0, "turf", 0.36)
            m.box((13.6, 8.6, 0.24), (-0.4, 0, g + 0.02), "concrete2", bevel=0.03)
            trailer(m, -0.4, 0, g + 0.12, 9.6, 2.7, 0, 2)
            m.box((2.0, 2.2, 1.2), (-4.0, 0, g + 1.9), "olive", bevel=0.05)
            m.box((1.0, 2.24, 0.5), (-3.8, 0, g + 2.0), "dark", bevel=0)
            with m.part("turret" if s > 0 else "turret_2", (0.6, 0, g + 1.3)):
                m.cyl(1.25, 0.34, (0.6, 0, g + 1.42), "dark", seg=24)
                m.box((3.2, 2.0, 0.34), (0.4, 0, g + 1.72), "olive_dark", bevel=0.03)
                for q in (-1, 1):
                    m.box((1.0, 0.2, 1.1), (-0.7, q * 0.92, g + 2.2), "olive", bevel=0.03)
                    m.cyl(0.10, 2.1, (1.0, q * 0.62, g + 2.35), "chrome", "x", seg=8, rot=(0, -32, 0))
                m.box((0.9, 0.9, 0.02), (1.4, 0, g + 1.91), "team2", bevel=0)
                with m.part("gun" if s > 0 else "gun_2", (-0.7, 0, g + 2.5)):
                    with m.at(-0.7, 0, g + 2.5):
                        canisters(m, 6.1, 1.08)
            boxes(m, -5.8, s * 3.4, g, 90, 3)
    # turning radar on its lorry
    with m.at(-9.6, 11.4, g):
        truck(m, 0, 0, 0, 0, "olive", "flat", 10)
        for q in (-3.4, 1.0):
            for s in (-1, 1):
                m.box((0.2, 1.2, 0.2), (q, s * 1.7, 0.9), "olive", bevel=0)
                m.cyl(0.10, 0.9, (q, s * 2.2, 0.5), "chrome", seg=8)
                m.cyl(0.36, 0.08, (q, s * 2.2, 0.05), "steel", seg=12)
        m.box((2.0, 2.1, 2.0), (0.4, 0, 2.4), "olive", bevel=0.05)
        m.cyl(0.55, 2.2, (-2.6, 0, 2.5), "olive_dark", seg=16)
    with m.part("spinner", (-12.2, 11.4, g + 3.6)):
        m.cyl(0.9, 0.4, (-12.2, 11.4, g + 3.7), "dark", seg=20)
        m.box((1.2, 2.2, 0.9), (-12.4, 11.4, g + 4.3), "olive", bevel=0.05)
        with m.at(-11.7, 11.4, g + 4.2):
            panel_radar(m, 5.4, 3.3, 14, 9)
            m.box((0.24, 3.6, 0.5), (-0.95, 0, 3.6), "olive_dark", bevel=0.03)
    # command shelter under a net, telescopic mast, generators
    cabin(m, -10.8, -8.4, g, 0)
    camouflage(m, -12.4, -8.4, g, 13, 9.0, 5.0, 0, 7)
    lattice(m, -16.6, -1.2, g, 11, 0.9, 0.4, "steel", 6, 0.08)
    for i in range(4):
        m.box((0.2, 1.4, 0.1), (-16.6, 0.0, g + 7 + i * 1.0), "steel", bevel=0)
    m.mark("beacon", (-16.6, -1.2, g + 11.3))
    generator(m, -8.0, 0.4, g, 0)
    generator(m, -8.0, 3.2, g, 0)
    cable(m, [(-6.0, 1.6, g + 0.05), (-2.6, 1.6, g + 0.05), (-2.6, 8.6, g + 0.05), (2, 8.6, g + 0.05)])
    cable(m, [(-6.0, 1.2, g + 0.05), (-2.6, 1.2, g + 0.05), (-2.6, -8.6, g + 0.05), (2, -8.6, g + 0.05)])
    cable(m, [(-9.8, 1.8, g + 0.05), (-12.4, 1.8, g + 0.05), (-12.4, 9.0, g + 0.05)])
    # reload lorry with four canisters
    with m.at(-6.4, -16.0, g, 0):
        truck(m, 0, 0, 0, 0, "olive", "flat", 10.5)
        for r in range(2):
            for q in (-0.56, 0.56):
                m.box((6.1, 1.04, 1.0), (-1.6, q, 1.95 + r * 1.06), "olive", bevel=0.04)
                for i in range(5):
                    m.box((0.1, 1.1, 1.04), (-4.4 + i * 1.4, q, 1.95 + r * 1.06), "olive_dark", bevel=0)
    twalls(m, -18.6, 5.6, -18.6, 17.6, g, 3.0)
    twalls(m, -18.6, -17.6, -18.6, -4.6, g, 3.0)
    lamp_post(m, -1.6, 17.6, g, 7, 240)
    lamp_post(m, -1.6, -12.2, g, 7, 60)


@model("interceptor_site", longest=4)
def interceptor_site(m, n):
    """48 x 40 m: two launch lorries with eight tubes each, a very large flat radar, cooling and power units, a turning radar on a tower."""
    slabs(m, -23.4, -19.4, 23.4, 19.4, 4, 3, T, "concrete2")
    for s in (-1, 1):
        with m.at(10.4, s * 9.8, T):
            m.box((17, 6.6, 0.05), (0, 0, 0.02), "tarmac", bevel=0)
            for q in (-1, 1):
                stripe(m, -8.2, q * 3.1, 8.2, q * 3.1, 0.18, 0.06, "band_yellow")
            m.box((11.0, 1.5, 0.45), (0, 0, 1.1), "dark", bevel=0)
            m.box((2.5, 2.7, 2.0), (4.4, 0, 2.2), "olive", bevel=0.10, top=(0.84, 0.94), shift=(-0.12, 0))
            m.box((0.06, 2.3, 0.85), (5.6, 0, 2.6), "glass", bevel=0, rot=(0, -8, 0))
            m.box((1.0, 2.74, 0.6), (4.5, 0, 2.6), "glass", bevel=0)
            m.box((7.6, 2.7, 0.24), (-1.6, 0, 1.45), "olive_dark", bevel=0)
            wheels(m, (4.4, 2.9, -2.4, -3.8), 1.15, 0.62, 0.45)
            for px in (1.6, -5.0):
                for q in (-1, 1):
                    m.box((0.2, 1.3, 0.2), (px, q * 1.8, 1.1), "olive", bevel=0)
                    m.cyl(0.11, 1.1, (px, q * 2.4, 0.6), "chrome", seg=8)
                    m.cyl(0.42, 0.08, (px, q * 2.4, 0.06), "steel", seg=12)
            m.box((1.3, 2.5, 1.5), (2.2, 0, 2.4), "olive", bevel=0.05)
            m.box((0.9, 1.2, 0.03), (2.2, 0, 3.17), "team2", bevel=0)
            # eight tubes, raised by 68 degrees
            up = 68
            c, q = math.cos(math.radians(up)), math.sin(math.radians(up))
            for row in range(2):
                for col in range(4):
                    y = (col - 1.5) * 0.66
                    ox, oz = -4.7 - q * row * 0.70, 1.75 + c * row * 0.70
                    mx, mz = ox + c * 3.4, oz + q * 3.4
                    m.cyl(0.30, 6.8, (mx, y, mz), "olive", "x", seg=14, rot=(0, -up, 0))
                    m.cyl(0.24, 0.05, (ox + c * 6.82, y, oz + q * 6.82), "steam_white", "x", seg=14, rot=(0, -up, 0))
                    for f in (0.12, 0.5, 0.88):
                        m.box((0.16, 0.66, 0.68), (ox + c * 6.8 * f, y, oz + q * 6.8 * f), "olive_dark", bevel=0, rot=(0, -up, 0))
                    m.mark("muzzle", (ox + c * 7.1, y, oz + q * 7.1))
            m.box((6.0, 2.0, 0.2), (-4.2 + c * 3.0, 0, 1.4 + q * 3.0), "olive_dark", bevel=0, rot=(0, -up, 0))
            for a in (-1, 1):
                m.cyl(0.13, 3.6, (-1.9, a * 1.2, 2.9), "chrome", "x", seg=10, rot=(0, 44, 0))
    # the big radar: a trailer of 13 m that looks at the sky
    with m.at(-6.5, 0, T, 0):
        trailer(m, -2.4, 0, 0, 13.0, 3.0, 0, 3)
        m.box((8.2, 2.9, 2.4), (-4.6, 0, 2.4), "olive", bevel=0.05)
        for i in range(6):
            m.box((0.1, 2.94, 2.3), (-8.4 + i * 1.5, 0, 2.4), "olive_dark", bevel=0)
        with m.at(1.4, 0, 1.2):
            panel_radar(m, 4.6, 3.9, 24, 11, "olive", "tank_grey")
        m.box((2.6, 2.6, 0.03), (-5.6, 0, 3.62), "team2", bevel=0)
    for i, (x, w, c) in enumerate(((-17.4, 6.4, "olive"), (-17.4, 6.4, "olive_dark"), (-9.2, 6.4, "olive"))):
        y = (-14.6, -10.0, -14.6)[i]
        with m.at(x, y, T):
            trailer(m, 0, 0, 0, 8.2, 2.6, 180, 2, False)
            m.box((7.6, 2.5, 2.3), (0, 0, 2.3), c, bevel=0.05)
            if i < 2:
                for k in range(4):
                    m.cyl(0.62, 0.1, (-2.7 + k * 1.8, 0, 3.5), "dark", seg=16)
                    m.cyl(0.5, 0.12, (-2.7 + k * 1.8, 0, 3.5), "steel", seg=5)
            else:
                m.box((1.6, 1.2, 0.5), (1.8, 0, 3.7), "box_grey", bevel=0.03)
                m.antenna((-3.2, 0.8, 3.4), 4.0)
            for k in range(3):
                m.box((1.4, 2.54, 1.0), (-2.4 + k * 2.2, 0, 2.3), "dark", bevel=0)
    for k in range(3):
        cable(m, [(-13.0, -10.0 + k * 0.3, T + 0.07), (-11.6 + k * 0.2, -10.0 + k * 0.3, T + 0.07), (-11.6 + k * 0.2, -1.6, T + 0.07)], 0.09)
    # turning radar on a tower
    lattice(m, -17.6, 11.4, T, 7.0, 3.4, 2.6, "steel", 3, 0.18)
    m.box((3.6, 3.6, 0.24), (-17.6, 11.4, T + 7.0), "steel", bevel=0)
    with m.part("spinner", (-17.6, 11.4, T + 7.1)):
        m.cyl(0.8, 0.7, (-17.6, 11.4, T + 7.5), "dark", seg=18)
        with m.at(-17.1, 11.4, T + 7.8):
            panel_radar(m, 5.6, 2.6, 10, 7, "tank_grey", "steam_white")
    m.mark("beacon", (-17.6, 11.4, T + 11.4))
    generator(m, -10.4, 13.4, T, 0)
    boxes(m, -5.4, 14.6, T, 0, 3)
    hesco(m, 22.4, -18.4, 22.4, 18.4, T, 2, 1.35)
    wire_fence(m, [(22.6, 19.4), (-23.4, 19.4), (-23.4, -19.4), (22.6, -19.4)], T, 2.4)
    for x, y in ((-2.0, 17.8), (-2.0, -17.8)):
        mast_light(m, x, y, T, 12, math.degrees(math.atan2(-y, -x)))


@model("coastal_battery", longest=4)
def coastal_battery(m, n):
    """40 x 40 m: a 130-mm gun on a concrete fortress in the dunes, a magazine, a fire-control tower and a lorry with sea missiles."""
    g = 0.02
    h = 3.4
    # fortress with banks of earth towards the sea
    m.plan([(13, 5.5), (8, 12), (-9, 12), (-9, -9.0), (8, -9.0), (13, -4.5)], h, (0, 0, 0), "bunker", bevel=0.10, top=0.97)
    for x, y, w, d, t in ((13.6, 0.6, 7.6, 15, 0), (9.4, 11.6, 13, 6.4, -38), (9.4, -9.4, 13, 6.4, 38)):
        earth_bank(m, w, d, h * 0.80, x, y, 0, "turf", 0.40, t)
    m.cyl(5.2, 0.30, (4.4, 0.6, h + 0.14), "concrete2", seg=40, bevel=0.03)
    for i in range(24):
        a = math.tau * i / 24
        m.cyl(0.11, 0.1, (4.4 + math.cos(a) * 4.7, 0.6 + math.sin(a) * 4.7, h + 0.33), "steel", seg=6)
    for y in (-5.8, 7.6):
        for x in (-6.4, -2.4):
            m.box((1.8, 0.14, 0.5), (x, y + (3.35 if y < 0 else 4.4) * (-1 if y < 0 else 1), 2.2), "hole", bevel=0)
    # magazine block with armoured doors at the back, ladder, hoist
    m.box((7.6, 15.6, 3.2), (-5.0, 1.4, h + 1.6), "bunker", bevel=0.08)
    m.box((8.4, 16.4, 0.35), (-5.0, 1.4, h + 3.3), "concrete", bevel=0.03)
    m.box((3.6, 3.6, 0.04), (-5.0, 5.4, h + 3.5), "team2", bevel=0)
    m.box((0.1, 9.0, 0.42), (-1.18, 1.4, h + 2.1), "hole", bevel=0)
    with m.at(-8.86, 1.4, 0, 180):
        door(m, -4.6, 2.6, 2.7, "sheet_green", out=0.2)
        door(m, 4.0, 1.2, 2.1, "sheet_green", out=0.2)
    for i in range(9):  # stairs along the side
        m.box((0.7, 1.6, 0.38 * (i + 1)), (-14.6 + i * 0.68, -7.4, 0.19 * (i + 1)), "concrete", bevel=0)
    # fire control: concrete tower with a turning radar
    m.box((3.6, 3.6, 8.4), (-6.6, -4.0, h + 1.6), "bunker", bevel=0.07)
    m.box((4.4, 4.4, 1.7), (-6.6, -4.0, h + 6.5), "window", bevel=0)
    for s in (-1, 1):
        for q in (-1, 1):
            m.box((0.3, 0.3, 1.8), (-6.6 + s * 2.1, -4.0 + q * 2.1, h + 6.5), "bunker", bevel=0)
    m.box((5.0, 5.0, 0.4), (-6.6, -4.0, h + 7.5), "bunker", bevel=0.05)
    with m.part("dish", (-6.6, -4.0, h + 7.8)):
        m.cyl(0.3, 1.0, (-6.6, -4.0, h + 8.2), "dark", seg=12)
        with m.at(-6.4, -4.0, h + 8.5):
            panel_radar(m, 4.4, 1.3, 6, 4, "tank_grey", "steam_white")
    m.antenna((-8.4, -2.4, h + 7.7), 4.0)
    m.antenna((-8.4, -5.6, h + 7.7), 3.0)
    # gun turret
    z = h + 0.3
    with m.part("turret", (4.4, 0.6, z)):
        with m.at(4.4, 0.6, z):
            m.cyl(3.0, 0.4, (0, 0, 0.2), "dark", seg=36)
            m.plan([(3.4, 0.9), (2.3, 2.3), (-2.9, 2.5), (-3.8, 1.7), (-3.8, 0), (3.4, 0)], 2.9, (0, 0, 0.36), "navy_grey", bevel=0.08, top=0.84, mirror=True)
            m.box((2.0, 2.0, 0.03), (-1.2, 0, 3.28), "team2", bevel=0)
            m.box((1.3, 1.3, 0.8), (-1.9, 1.1, 3.6), "navy_grey", bevel=0.06)
            m.cyl(0.16, 0.05, (-1.22, 1.1, 3.7), "lens", "x", seg=12)
            m.cyl(0.42, 0.24, (0.9, -1.1, 3.35), "dark", seg=14)
            for q in range(4):
                m.box((0.05, 0.4, 0.05), (-3.72, 0.8, 0.8 + q * 0.5), "steel", bevel=0)
            for s in (-1, 1):
                m.box((1.8, 0.08, 1.0), (-1.6, s * 2.32, 1.7), "tank_grey", bevel=0.02)
            with m.part("gun", (2.4, 0, 1.75)):
                m.ball(0.95, (2.9, 0, 1.75), "navy_grey", seg=18, scale=(0.9, 1.05, 1))
                m.cyl(0.42, 1.8, (4.1, 0, 1.78), "navy_grey", "x", seg=18, r2=0.34)
                m.cyl(0.25, 6.6, (7.6, 0, 1.78), "gun", "x", seg=18, r2=0.185)
                m.cyl(0.33, 0.9, (6.6, 0, 1.78), "gun", "x", seg=18, bevel=0.03)
                m.cyl(0.30, 0.7, (10.7, 0, 1.78), "dark", "x", seg=16)
                m.mark("muzzle", (11.2, 0, 1.78))
    # lorry with four sea missiles in tubes
    with m.at(-1.6, 15.8, g):
        truck(m, 0, 0, 0, 0, "olive", "flat", 11)
        up = 32
        c, q = math.cos(math.radians(up)), math.sin(math.radians(up))
        for row in range(2):
            for col in (-0.62, 0.62):
                ox, oz = -4.9 - q * row * 1.1, 1.9 + c * row * 1.1
                m.cyl(0.50, 6.4, (ox + c * 3.2, col, oz + q * 3.2), "olive", "x", seg=18, rot=(0, -up, 0), bevel=0.03)
                m.cyl(0.42, 0.06, (ox + c * 6.42, col, oz + q * 6.42), "band_red", "x", seg=16, rot=(0, -up, 0))
                for f in (0.08, 0.36, 0.64, 0.92):
                    m.cyl(0.55, 0.16, (ox + c * 6.4 * f, col, oz + q * 6.4 * f), "olive_dark", "x", seg=18, rot=(0, -up, 0))
                m.mark("rail", (ox + c * 6.8, col, oz + q * 6.8))
        for s in (-1, 1):
            m.cyl(0.12, 2.6, (-1.0, s * 0.95, 2.6), "chrome", "x", seg=8, rot=(0, -58, 0))
    camouflage(m, -13.4, 9.4, g, 8, 8, 4.0, 0, 3, "net_tan")
    boxes(m, -13.4, 9.4, g, 90, 4)
    generator(m, -13.6, -13.4, g, 0)
    truck(m, -4, -15.4, g, 0, "olive", "tarp", 9)
    hesco(m, -18.4, -6, -18.4, 6, g, 1, 1.3)
    lamp_post(m, -10.6, 14.6, g, 7, 300)
    lamp_post(m, -10.6, -10.8, g, 7, 60)


# ---------------------------------------------------------------- small posts
@model("gun_post", longest=4)
def gun_post(m, n):
    """16 x 16 m: twin 35-mm cannon with its own radar in a ring of earth baskets."""
    g = 0.02
    hesco_arc(m, 6.4, g, (158, 202), 1.3)
    m.cyl(3.3, 0.3, (0, 0, g + 0.1), "concrete2", seg=30, bevel=0.03)
    for a in (45, 135, 225, 315):  # legs of the mount
        with m.at(0, 0, g + 0.25, a):
            m.box((2.6, 0.34, 0.26), (1.6, 0, 0.35), "olive_dark", bevel=0.03)
            m.cyl(0.10, 0.5, (2.8, 0, 0.3), "chrome", seg=8)
            m.cyl(0.38, 0.08, (2.8, 0, 0.05), "steel", seg=12)
    boxes(m, -3.6, 3.2, g, 45, 4)
    boxes(m, -3.6, -3.2, g, -45, 4)
    with m.at(-4.6, 0, g, 90):
        generator(m, 0, 0, 0)
    camouflage(m, -4.2, 3.4, g, 5.0, 4.4, 2.9, 40, 4)
    lamp_post(m, -6.6, -3.0, g, 5, 30)
    z = g + 0.25
    with m.part("turret", (0, 0, z + 0.4)):
        with m.at(0, 0, z):
            m.cyl(1.45, 0.34, (0, 0, 0.62), "dark", seg=28)
            m.plan([(1.35, 0.5), (0.7, 0.95), (-1.2, 0.95), (-1.7, 0.6), (-1.7, 0), (1.35, 0)], 1.35, (0, 0, 0.78), "olive", bevel=0.05, top=0.86, mirror=True)
            m.box((1.1, 1.2, 0.05), (-0.4, 0, 2.15), "olive_dark", bevel=0)
            m.box((0.7, 0.7, 0.03), (-0.6, 0, 2.19), "team2", bevel=0)
            for s in (-1, 1):
                m.box((1.9, 0.55, 0.85), (-0.2, s * 1.32, 1.45), "olive_dark", bevel=0.05)
                m.box((0.7, 0.6, 0.62), (-0.7, s * 1.32, 2.1), "olive", bevel=0.05)
                for i in range(4):
                    m.box((0.05, 0.57, 0.6), (-0.8 + i * 0.36, s * 1.32, 1.5), "olive", bevel=0)
            m.cyl(0.13, 0.7, (-0.95, 0, 2.45), "steel", seg=8)
            m.box((0.34, 1.5, 0.75), (-0.9, 0, 3.1), "olive", bevel=0.05, rot=(0, -8, 0))
            m.box((0.05, 1.36, 0.62), (-0.71, 0, 3.12), "dark", bevel=0, rot=(0, -8, 0))
            m.box((0.45, 0.5, 0.45), (0.6, 0, 2.4), "dark", bevel=0.04)
            m.cyl(0.13, 0.05, (0.84, 0.09, 2.42), "lens", "x", seg=10)
            with m.part("gun", (0.4, 0, 1.55)):
                for s in (-1, 1):
                    m.box((1.2, 0.36, 0.5), (0.9, s * 1.32, 1.55), "gun", bevel=0.04)
                    m.cyl(0.12, 1.5, (2.1, s * 1.32, 1.58), "gun", "x", seg=10)
                    m.cyl(0.075, 2.4, (3.9, s * 1.32, 1.58), "gun", "x", seg=10)
                    m.cyl(0.13, 0.42, (5.1, s * 1.32, 1.58), "dark", "x", seg=10)
                    for i in range(6):
                        m.cyl(0.135, 0.06, (1.55 + i * 0.22, s * 1.32, 1.58), "dark", "x", seg=10)
                    m.mark("muzzle", (5.4, s * 1.32, 1.58))


@model("missile_post", longest=4)
def missile_post(m, n):
    """16 x 16 m: concrete pillbox with a remote mount for four guided missiles, trench and nets."""
    g = 0.02
    o = [(3.6, 1.9), (2.1, 3.4), (-2.8, 3.4), (-3.6, 2.6), (-3.6, -2.6), (-2.8, -3.4), (2.1, -3.4), (3.6, -1.9)]
    m.plan([(x * 1.35 + 0.3, y * 1.4) for x, y in o], 1.3, (0, 0, g - 0.3), "turf", bevel=0.12, top=0.80)
    m.plan(o, 2.35, (0, 0, g), "bunker", bevel=0.09, top=0.93)
    m.plan([(x * 1.02, y * 1.02) for x, y in o], 0.55, (0, 0, g + 2.25), "bunker_dark", bevel=0.10, top=0.94)
    m.box((0.2, 2.7, 0.36), (3.43, 0, g + 1.62), "hole", bevel=0)
    m.box((0.5, 3.1, 0.2), (3.55, 0, g + 1.92), "bunker", bevel=0.03)
    for s in (-1, 1):
        m.box((1.4, 0.2, 0.36), (-0.4, s * 3.26, g + 1.62), "hole", bevel=0)
    with m.at(-3.42, 0, g, 180):
        m.box((0.3, 1.2, 1.9), (0.05, 0, 0.95), "sheet_green", bevel=0.02)
        m.box((1.4, 2.2, 0.25), (0.6, 0, 2.05), "bunker", bevel=0.03)
        for s in (-1, 1):
            m.box((2.6, 0.4, 1.9), (1.2, s * 1.2, 0.95), "bunker", bevel=0.03)
    hesco(m, 6.9, -6.0, 6.9, 6.0, g, 1, 1.25)
    hesco(m, 0.6, 6.9, 6.0, 6.9, g, 1, 1.25)
    hesco(m, 0.6, -6.9, 6.0, -6.9, g, 1, 1.25)
    sandbags(m, [(-5.6, -4.0), (-5.6, -6.4), (-2.0, -6.6)], g, 4)
    boxes(m, -6.0, 4.8, g, 90, 4, 1.5)
    camouflage(m, -5.2, 4.8, g, 4.8, 4.6, 2.8, 0, 9)
    for s in (-1, 1):  # tank traps in front
        for i in range(2):
            with m.at(7.2 - i * 2.8, s * (4.0 if i else 0.0) + s * 1.6, g + (1.35 if not i else 0.5), 20 + 50 * i):
                if i:
                    m.box((1.9, 0.18, 0.18), (0, 0, 0), "steel", bevel=0, rot=(0, 45, 0))
                    m.box((1.9, 0.18, 0.18), (0, 0, 0), "steel", bevel=0, rot=(0, -45, 0))
                    m.box((0.18, 1.9, 0.18), (0, 0, 0), "steel", bevel=0, rot=(45, 0, 0))
    m.antenna((-2.3, 2.2, g + 2.8), 3.0)
    z = g + 2.8
    with m.part("turret", (0.2, 0, z)):
        with m.at(0.2, 0, z):
            m.cyl(1.0, 0.2, (0, 0, 0.1), "dark", seg=22)
            m.box((1.1, 0.9, 1.0), (-0.1, 0, 0.7), "olive", bevel=0.07)
            m.box((0.6, 0.6, 0.03), (-0.2, 0, 1.22), "team2", bevel=0)
            m.cyl(0.09, 0.6, (-0.1, 0, 1.5), "steel", seg=8)
            m.box((0.55, 0.7, 0.45), (-0.06, 0, 1.95), "olive_dark", bevel=0.05)
            m.cyl(0.14, 0.05, (0.24, 0.16, 1.97), "lens", "x", seg=12)
            m.cyl(0.09, 0.05, (0.24, -0.18, 1.97), "lens", "x", seg=10)
            with m.part("gun", (0, 0, 0.8)):
                m.box((0.4, 1.7, 0.3), (0, 0, 0.8), "steel", bevel=0.03)
                for s in (-1, 1):
                    for k in (0, 1):
                        q = 0.55 + k * 0.52
                        m.box((2.4, 0.46, 0.46), (0.25, s * 1.0, q), "olive", bevel=0.04)
                        m.cyl(0.18, 0.05, (1.47, s * 1.0, q), "dark", "x", seg=12)
                        m.cyl(0.18, 0.05, (-0.97, s * 1.0, q), "burnt", "x", seg=12)
                        for d in (-0.6, 0.25, 1.1):
                            m.box((0.08, 0.5, 0.5), (d, s * 1.0, q), "olive_dark", bevel=0)
                    m.mark("muzzle", (1.7, s * 1.0, 0.8))


@model("strongpoint", longest=4)
def strongpoint(m, n):
    """24 x 24 m: two-storey blockhouse with firing slits all around, sandbagged roof, ring of earth baskets, trench, wire."""
    g = 0.02
    k = lambda r, c: [(r, c), (c, r), (-c, r), (-r, c), (-r, -c), (-c, -r), (c, -r), (r, -c)]
    m.plan(k(7.6, 3.6), 1.5, (0, 0, g - 0.3), "turf", bevel=0.12, top=0.82)
    m.plan(k(5.4, 2.5), 3.1, (0, 0, g), "bunker", bevel=0.10, top=0.965)
    m.plan(k(5.7, 2.6), 0.45, (0, 0, g + 3.0), "bunker_dark", bevel=0.06)
    m.plan(k(3.9, 1.8), 2.4, (0, 0, g + 3.4), "bunker", bevel=0.09, top=0.95)
    m.plan(k(4.4, 2.0), 0.42, (0, 0, g + 5.75), "bunker_dark", bevel=0.07)
    m.plan(k(3.9, 1.8), 0.05, (0, 0, g + 6.16), "gravel", bevel=0)
    for a in range(8):
        w = 45 * a
        with m.at(0, 0, g, w):
            r, r2 = (5.33, 3.84) if a % 2 == 0 else (5.50, 4.0)
            m.box((0.24, 2.3 if a % 2 == 0 else 1.7, 0.36), (r, 0, 1.85), "hole", bevel=0)
            m.box((0.5, 2.7 if a % 2 == 0 else 2.0, 0.18), (r + 0.08, 0, 2.12), "bunker_dark", bevel=0.02)
            m.box((0.2, 1.6, 0.34), (r2 - 0.06, 0, 4.85), "hole", bevel=0)
            m.box((0.4, 1.9, 0.16), (r2, 0, 5.1), "bunker_dark", bevel=0.02)
            if a in (0, 2, 6, 1, 7):
                m.cyl(0.05, 1.5, (r + 0.6, 0.3, 1.85), "gun", "x", seg=8)
                m.cyl(0.09, 0.5, (r + 0.25, 0.3, 1.85), "dark", "x", seg=8)
                m.mark("muzzle", (r + 1.4, 0.3, 1.85))
    with m.at(-5.3, 0, g, 180):
        m.box((0.3, 1.3, 2.0), (0.0, 0, 1.0), "sheet_green", bevel=0.03)
        m.box((1.6, 2.4, 0.24), (0.7, 0, 2.2), "bunker", bevel=0.03)
        for s in (-1, 1):
            m.box((2.8, 0.45, 2.1), (1.3, s * 1.2, 1.05), "bunker", bevel=0.03)
    # roof: sandbags, machine gun, badge, antennas, search light
    sandbags(m, [(3.2, -1.7), (3.2, 1.7), (1.6, 3.2), (-1.6, 3.2)], g + 6.2, 3)
    sandbags(m, [(3.2, -1.7), (1.6, -3.2), (-1.6, -3.2)], g + 6.2, 3)
    m.box((1.9, 1.9, 0.03), (-1.4, 0, g + 6.24), "team2", bevel=0)
    m.cyl(0.06, 1.0, (2.2, 0, g + 6.7), "steel", seg=6)
    m.cyl(0.05, 1.7, (2.9, 0, g + 7.25), "gun", "x", seg=8)
    m.box((0.7, 0.24, 0.26), (2.0, 0, g + 7.25), "gun", bevel=0.02)
    m.cyl(0.3, 0.34, (0.4, 2.2, g + 7.1), "dark", "x", seg=14)
    m.cyl(0.26, 0.05, (0.6, 2.2, g + 7.1), "lamp", "x", seg=14)
    m.cyl(0.05, 0.8, (0.4, 2.2, g + 6.6), "steel", seg=6)
    m.hatch((0.4, -1.6, g + 6.2), 0.5)
    m.antenna((-2.6, 1.8, g + 6.2), 4.5)
    m.antenna((-2.6, -1.8, g + 6.2), 3.4)
    # outer ring
    hesco_arc(m, 10.2, g, (164, 196), 1.35)
    for a in (20, 70, 110, 250, 290, 340):
        with m.at(math.cos(math.radians(a)) * 8.6, math.sin(math.radians(a)) * 8.6, g, a + 90):
            boxes(m, 0, 0, 0, 0, 2)
    camouflage(m, -7.6, 4.6, g, 4.6, 4.6, 3.0, 45, 2)
    camouflage(m, -7.6, -4.6, g, 4.6, 4.6, 3.0, -45, 5, "net_tan")
    lamp_post(m, -10.8, 3.0, g, 6, 330)
