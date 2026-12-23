"""
Military buildings. Sizes follow sizeX and sizeY in game/data/buildings (one cell is 4 m).
The front, where new units come out, is +X. Marks: smoke (chimneys), light (lamps at night), flag, muzzle.
"""
import math
from kit import model


# ---------------------------------------------------------------- shared pieces
def pad(m, w, d, color="concrete", h=.24, edge="hazard", front=True):
    """Foundation slab with expansion joints and a marked entrance."""
    m.box((w - .5, d - .5, h + .8), (0, 0, h / 2 - .4), color, bevel=.08)
    for i in range(1, int(w / 4)): m.box((.07, d - .7, .012), (-w / 2 + i * 4, 0, h + .004), "concrete2", bevel=0)
    for i in range(1, int(d / 4)): m.box((w - .7, .07, .012), (0, -d / 2 + i * 4, h + .004), "concrete2", bevel=0)
    if front:
        for i in range(int(d * .5 / .9)): m.box((.5, .42, .014), (w / 2 - .62, -d * .25 + (i + .5) * .9, h + .006), edge if i % 2 else "line", bevel=0)
    return h


def lamp_post(m, x, y, z=.24, h=5, turn=0):
    dx, dy = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    m.cyl(.08, h, (x, y, z + h / 2), "steel", seg=7, r2=.05); m.box((.9, .16, .1), (x + dx * .45, y + dy * .45, z + h), "steel", bevel=.02, rot=(0, 0, turn)); m.box((.5, .18, .04), (x + dx * .7, y + dy * .7, z + h - .07), "lamp", bevel=0, rot=(0, 0, turn)); m.mark("light", (x + dx * .7, y + dy * .7, z + h - .2))


def flagpole(m, x, y, z, h=7): m.cyl(.07, h, (x, y, z + h / 2), "chrome", seg=8, r2=.04); m.ball(.11, (x, y, z + h), "gold", seg=8); m.mark("flag", (x, y, z + h - .15))


def windows(m, x0, x1, y, z, n, w=.9, h=.8, axis="x", color="window"):
    """Row of windows on a wall. axis x: wall runs along X at the given y."""
    for i in range(n):
        t = x0 + (x1 - x0) * (i + .5) / n
        if axis == "x": m.box((w, .08, h), (t, y, z), color, bevel=0); m.box((w + .16, .1, .08), (t, y, z - h / 2 - .06), "concrete2", bevel=0)
        else: m.box((.08, w, h), (y, t, z), color, bevel=0); m.box((.1, w + .16, .08), (y, t, z - h / 2 - .06), "concrete2", bevel=0)


def ac(m, x, y, z, s=1.0): m.box((1.3 * s, 1.0 * s, .7 * s), (x, y, z + .35 * s), "grey", bevel=.05); m.cyl(.36 * s, .05, (x, y, z + .72 * s), "dark", seg=12); m.cyl(.1 * s, .07, (x, y, z + .74 * s), "steel", seg=6)


def duct(m, a, b, r=.16, color="steel"):
    (x0, y0, z0), (x1, y1, z1) = a, b
    L = math.dist(a, b); m.box((abs(x1 - x0) + r * 2, abs(y1 - y0) + r * 2, abs(z1 - z0) + r * 2), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), color, bevel=.03)


def parapet(m, w, d, x, y, z, color="camo2", h=.45, t=.22):
    m.box((w, t, h), (x, y - d / 2 + t / 2, z + h / 2), color, bevel=.02); m.box((w, t, h), (x, y + d / 2 - t / 2, z + h / 2), color, bevel=.02); m.box((t, d - t * 2, h), (x - w / 2 + t / 2, y, z + h / 2), color, bevel=.02); m.box((t, d - t * 2, h), (x + w / 2 - t / 2, y, z + h / 2), color, bevel=.02)


def hall(m, L, W, H, x, y, z, color="camo", roof="camo2", ribs=6, arch=.3):
    """Industrial hall along X with a rounded roof."""
    m.box((L, W, H), (x, y, z + H / 2), color, bevel=.04)
    pts = [(math.cos(math.pi * i / 10) * W * .515, math.sin(math.pi * i / 10) * H * arch + H) for i in range(11)]
    m.prism([(p[0], p[1]) for p in pts], L + .3, (x, y, z), roof, bevel=0, rot=(0, 0, 90))
    for i in range(ribs + 1):
        px = x - L / 2 + L * i / ribs
        m.box((.22, W + .24, H), (px, y, z + H / 2), "camo2", bevel=.02)
        for k in range(10):
            a, b = pts[k], pts[k + 1]; mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            m.box((.2, math.dist(a, b) + .04, .12), (px, y + mid[0], z + mid[1] + .05), "camo3", bevel=0, rot=(math.degrees(math.atan2(b[1] - a[1], b[0] - a[0])), 0, 0))


def door(m, x, y, z, w, h, color="grey", stripes=True):
    """Roll-up gate that faces +X."""
    m.box((.24, w + .5, h + .3), (x, y, z + h / 2 + .1), "camo2", bevel=.03)
    for i in range(int(h / .42)): m.box((.1, w, .36), (x + .1, y, z + .22 + i * .42), color, bevel=.02)
    if stripes:
        for s in (-1, 1):
            for i in range(int(h / .7)): m.box((.12, .16, .35), (x + .1, y + s * (w / 2 + .16), z + .35 + i * .7), "hazard" if i % 2 else "yellow", bevel=0)


def tank_v(m, x, y, z, r, h, color="white", band="team"):
    m.cyl(r, h, (x, y, z + h / 2), color, seg=20, bevel=.08); m.cyl(r * .55, .12, (x, y, z + h + .05), "grey", seg=14); m.cyl(r * 1.012, h * .12, (x, y, z + h * .72), band, seg=20); m.box((.1, .4, h), (x + r + .05, y, z + h / 2), "steel", bevel=0)


def tank_h(m, x, y, z, r, L, color="white"): m.cyl(r, L, (x, y, z + r + .3), color, "x", seg=18, bevel=.18); [m.box((.3, r * 1.7, .5), (x + s * L * .3, y, z + .25), "concrete2", bevel=.03) for s in (-1, 1)]


def sandbags(m, pts, z, rows=2):
    """Wall of sandbags along a line of points."""
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        L = math.dist((x0, y0), (x1, y1)); n = max(1, int(L / .62)); a = math.degrees(math.atan2(y1 - y0, x1 - x0))
        for r in range(rows):
            for i in range(n - (r % 2)):
                t = (i + .5 + (r % 2) * .5) / n
                m.box((.62, .36, .24), (x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, z + .12 + r * .22), "sandbag", bevel=.08, rot=(0, 0, a))


def fence(m, w, d, z, gap=.4, h=1.7):
    """Perimeter fence that stays open at the front."""
    x, y = w / 2 - .5, d / 2 - .5
    runs = [((-x, -y), (x, -y)), ((-x, y), (x, y)), ((-x, -y), (-x, y)), ((x, -y), (x, -y * gap)), ((x, y * gap), (x, y))]
    for (x0, y0), (x1, y1) in runs:
        L = math.dist((x0, y0), (x1, y1)); n = max(1, int(L / 2.4)); a = math.degrees(math.atan2(y1 - y0, x1 - x0))
        for i in range(n + 1): t = i / n; m.cyl(.045, h, (x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, z + h / 2), "steel", seg=5)
        for k in (.35, .7, 1.05, 1.4, 1.65): m.box((L, .02, .025), ((x0 + x1) / 2, (y0 + y1) / 2, z + k), "steel", bevel=0, rot=(0, 0, a))


def dish(m, x, y, z, r, tilt=48, yaw=0, name="spinner", color="white", spin=True):
    """Parabolic antenna on a turning mount."""
    m.cyl(r * .2, r * .7, (x, y, z + r * .35), "grey", seg=12)
    with m.part(name, (x, y, z + r * .7)):
        cz = z + r * 1.1; t = math.radians(tilt); c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        m.box((r * .5, r * .5, r * .5), (x, y, z + r * .85), "grey", bevel=.05, rot=(0, 0, yaw))
        import bmesh
        from mathutils import Matrix
        def build():
            bm = bmesh.new(); rings = []
            for i in range(6):
                q = i / 5; rr = q * r; h = q * q * r * .32
                rings.append([bm.verts.new((math.cos(a * math.tau / 20) * rr, math.sin(a * math.tau / 20) * rr, h)) for a in range(20)] if i else [bm.verts.new((0, 0, 0))])
            back = [[bm.verts.new((v.co.x * 1.02, v.co.y * 1.02, v.co.z - .06 * r - .03)) for v in ring] for ring in rings]
            for face, sets in ((1, rings), (-1, back)):
                for k in range(20):
                    f = [sets[0][0], sets[1][k], sets[1][(k + 1) % 20]]; bm.faces.new(f if face > 0 else f[::-1])
                    for i in range(1, 5):
                        f = [sets[i][k], sets[i + 1][k], sets[i + 1][(k + 1) % 20], sets[i][(k + 1) % 20]]; bm.faces.new(f if face > 0 else f[::-1])
            for k in range(20): bm.faces.new([rings[5][k], back[5][k], back[5][(k + 1) % 20], rings[5][(k + 1) % 20]])
            for f in bm.faces: f.smooth = True
            return bm
        m._emit(build, (x, y, cz), (0, 90 - tilt, yaw), color)
        ax, ay, az = math.cos(t) * c, math.cos(t) * s, math.sin(t)
        m.cyl(.05 * r, r * .85, (x + ax * r * .42, y + ay * r * .42, cz + az * r * .42), "steel", seg=6, rot=(0, 90 - tilt, yaw)); m.ball(r * .1, (x + ax * r * .86, y + ay * r * .86, cz + az * r * .86), "red_lamp", seg=8)


# ---------------------------------------------------------------- economy
@model("hq", longest=5)
def hq(m, n):
    z = pad(m, 24, 24)
    m.box((13, 15, 5), (-3, 0, z + 2.5), "camo", bevel=.12); parapet(m, 13.2, 15.2, -3, 0, z + 5, h=.55); m.box((8, 9, 3.4), (-4.4, 0, z + 6.7), "camo", bevel=.12); parapet(m, 8.2, 9.2, -4.4, 0, z + 8.4, h=.4)
    m.plan([(2.6, 0), (1.3, 2.25), (-1.3, 2.25), (-2.6, 0), (-1.3, -2.25), (1.3, -2.25)], 2.4, (-4.2, 0, z + 8.4), "camo2", bevel=.05, top=1.18)
    for a in range(6): m.box((.06, 2.3, 1.0), (-4.2 + math.cos(math.radians(a * 60 + 30)) * 2.52, math.sin(math.radians(a * 60 + 30)) * 2.52, z + 9.95), "window", bevel=0, rot=(0, 7, a * 60 + 30))
    m.cyl(3.2, .3, (-4.2, 0, z + 10.95), "camo2", seg=6, rot=(0, 0, 0)); m.box((3.0, 3.0, .05), (-4.2, 0, z + 11.13), "team", bevel=0)
    windows(m, -9, 3, 7.56, z + 1.7, 7); windows(m, -9, 3, -7.56, z + 1.7, 7); windows(m, -9, 3, 7.56, z + 3.7, 7); windows(m, -9, 3, -7.56, z + 3.7, 7); windows(m, -6.5, 6.5, 3.56, z + 3.8, 7, axis="y"); windows(m, -7.6, -1.2, 4.56, z + 6.9, 4); windows(m, -7.6, -1.2, -4.56, z + 6.9, 4); windows(m, -4, 4, -.36, z + 6.9, 4, axis="y")
    m.box((2.6, 6, .3), (4.6, 0, z + 3), "camo2", bevel=.05); m.box((.4, .4, 3), (5.6, 2.6, z + 1.5), "concrete", bevel=.04, mirror=True); m.box((.1, 3.4, 2.3), (3.58, 0, z + 1.2), "glass", bevel=0); m.box((3, 5.2, .16), (5.2, 0, z + .08), "concrete2", bevel=.02); m.box((.1, 7, .7), (5.95, 0, z + 3.1), "team", bevel=.02)
    door(m, 3.6, 5.2, z, 2.6, 2.7); door(m, 3.6, -5.2, z, 2.6, 2.7); ac(m, 1.2, 5, z + 5.0); ac(m, 1.2, -5.4, z + 5.0); ac(m, -8.3, 5.4, z + 5.0, 1.2); m.crate((2.2, 1.2, 1.2), (8.6, 8.6, z + .6), "tarp"); m.crate((1.4, 1.4, 1.1), (8.3, -9.2, z + .55), "wood"); m.crate((1.4, 1.4, 1.1), (9.8, -9.0, z + .55), "camo2")
    dish(m, -8.6, -5.4, z + 5.0, 1.5, 42, 200, "dish"); m.antenna((-1.2, 3.6, z + 8.5), 4.5); m.antenna((-1.2, -3.6, z + 8.5), 3.6); m.cyl(.1, 4.5, (-4.2, 0, z + 13.2), "steel", seg=8, r2=.04); m.ball(.12, (-4.2, 0, z + 15.5), "red_lamp", seg=8)
    flagpole(m, 9.4, 4.6, z, 8); lamp_post(m, 10.6, -10.8, z, 5, 135); lamp_post(m, 10.6, 10.8, z, 5, 225); lamp_post(m, -10.8, -10.8, z, 5, 45); sandbags(m, [(7.6, 5.4), (7.6, 7.6), (5.4, 7.6)], z, 3); sandbags(m, [(7.6, -5.4), (7.6, -7.6), (5.4, -7.6)], z, 3); m.box((3.6, 1.6, .012), (8.5, 0, z + .01), "team", bevel=0)


@model("power", longest=4)
def power(m, n):
    z = pad(m, 16, 16); hall(m, 8.5, 6.4, 3.6, -2.4, -3.4, z, ribs=5); door(m, 1.9, -3.4, z, 2.4, 2.6)
    for i, x in enumerate((-5.2, -2.6)): m.cyl(.62, 7.6, (x, -5.6, z + 5.2), "concrete", seg=16, r2=.5); m.cyl(.64, .5, (x, -5.6, z + 8.3), "hazard", seg=16); m.cyl(.63, .5, (x, -5.6, z + 7.3), "white", seg=16); m.cyl(.42, .05, (x, -5.6, z + 9.02), "dark", seg=14); m.mark("smoke", (x, -5.6, z + 9.1))
    for i in range(3):  # transformers
        x = -5.4 + i * 3.5; m.box((2.2, 2.0, 1.9), (x, 4.0, z + 1.05), "camo2", bevel=.08); m.grille((1.9, .3, 1.4), (x, 5.15, z + 1.0), 6); m.box((2.0, 1.4, .06), (x, 4, z + 2.03), "team", bevel=0)
        for k in (-.6, 0, .6): m.cyl(.12, .8, (x + k, 4, z + 2.4), "rust", seg=8); m.cyl(.18, .06, (x + k, 4, z + 2.3), "rust", seg=8); m.cyl(.18, .06, (x + k, 4, z + 2.55), "rust", seg=8); m.ball(.1, (x + k, 4, z + 2.85), "chrome", seg=6)
    for y in (2.3, 6.3): [m.cyl(.09, 5.2, (x, y, z + 2.6), "steel", seg=7) for x in (-7, 5)]; m.box((12.4, .1, .1), (-1, y, z + 5.1), "steel", bevel=0)
    m.box((.1, 4.2, .1), (-7, 4.3, z + 5.1), "steel", bevel=0); m.box((.1, 4.2, .1), (5, 4.3, z + 5.1), "steel", bevel=0); duct(m, (2.2, -1.2, z + .5), (2.2, 3.2, z + .5), .2, "copper"); duct(m, (-6, -.1, z + .5), (2.2, -.1, z + .5), .2, "copper"); tank_v(m, 5.4, -4.6, z, 1.3, 2.8); m.box((1.4, 2.4, 2), (5.4, .2, z + 1), "camo", bevel=.05); m.box((.06, 1.6, .7), (6.12, .2, z + 1.3), "screen", bevel=0); lamp_post(m, 6.9, 6.9, z, 4.6, 225); ac(m, -4.4, -3.4, z + 4.7, .9)


@model("logistics", longest=5)
def logistics(m, n):
    z = pad(m, 24, 20); hall(m, 11, 9, 4.4, -5.4, -4.2, z, ribs=6); m.box((4.0, 5.4, .06), (-5.4, -4.2, z + 5.76), "team", bevel=0)
    for y in (-6.4, -2.0): door(m, .2, y, z, 3.2, 3.2); m.box((2.4, 3.4, .9), (1.4, y, z + .45), "concrete2", bevel=.05)
    m.box((7, 5.4, 3.4), (-7.2, 5.6, z + 1.7), "camo", bevel=.08); parapet(m, 7.1, 5.5, -7.2, 5.6, z + 3.4); windows(m, 3.4, 7.8, -3.66, z + 2, 3, axis="y"); ac(m, -8, 5.4, z + 3.4); m.box((.1, 3.6, .7), (-3.62, 5.6, z + 3.0), "team", bevel=.02)
    for i in range(3):  # containers
        for k in range(2 if i < 2 else 1):
            c = ("rust", "navy2", "hazard", "copper", "tarp")[(i * 2 + k) % 5]; m.box((5.6, 2.1, 2.1), (4.6, 7.6 - i * 2.5, z + 1.06 + k * 2.12), c, bevel=.05); [m.box((.08, 2.14, 2.0), (4.6 - 2.4 + j * .6, 7.6 - i * 2.5, z + 1.06 + k * 2.12), c, bevel=0) for j in range(9)]
    with m.part("crane", (7.6, 0, z)):  # gantry
        for x in (3.4, 9.6):
            for y in (8.9, .3): m.box((.35, .35, 6.6), (x, y, z + 3.3), "yellow", bevel=.03)
            m.box((.4, 9, .45), (x, 4.6, z + 6.6), "yellow", bevel=.03)
        m.box((7.2, .5, .5), (6.5, 5.0, z + 7.0), "yellow", bevel=.03); m.box((1.3, 1.2, .8), (6.0, 5.0, z + 6.6), "hazard", bevel=.05); m.cyl(.04, 1.8, (6.0, 5.0, z + 5.4), "dark", seg=5)
    m.box((8.6, 6.4, .02), (6.9, -5.4, z + .012), "asphalt", bevel=0); [m.box((.14, 6.0, .02), (3.4 + i * 2.8, -5.4, z + .024), "line", bevel=0) for i in range(3)]; m.box((1.6, 1.6, 2.2), (10.2, -8.4, z + 1.1), "camo2", bevel=.05); m.box((.05, 1.0, .7), (11.02, -8.4, z + 1.5), "window", bevel=0); lamp_post(m, 11, .2, z, 5.4, 180); lamp_post(m, -11, 9, z, 5, 315); m.crate((1.2, 1.2, 1), (2.6, .6, z + .5), "wood"); m.crate((1.2, 1.2, 1), (1.2, .9, z + .5), "wood"); m.crate((1.0, 1.0, .9), (1.9, .8, z + 1.45), "tarp")


@model("derrick", longest=3)
def derrick(m, n):
    z = pad(m, 8, 8, front=False); m.box((4.6, 1.5, .5), (-.4, 0, z + .25), "concrete2", bevel=.04); m.box((1.5, 1.2, 1.3), (-2.4, 0, z + 1.1), "camo", bevel=.06); m.cyl(.75, .3, (-1.7, .85, z + 1.5), "steel", "y", seg=16, mirror=True)
    for s in (-1, 1): m.box((.22, .22, 4.6), (.3 + s * .85, .55, z + 2.4), "team2", bevel=.02, rot=(7, -s * 20, 0), mirror=True)
    with m.part("pump", (.3, 0, z + 4.7)): m.box((5.4, .42, .52), (.2, 0, z + 4.75), "team", bevel=.05); m.prism([(0, -1.2), (.55, -.95), (.75, 0), (.55, .8), (0, .9)], .5, (2.75, 0, z + 4.75), "yellow", bevel=.04); m.box((.9, .9, .8), (-2.6, 0, z + 4.5), "steel", bevel=.05); m.cyl(.03, 3.6, (3.3, 0, z + 2.6), "chrome", seg=5)
    m.cyl(.28, 1.2, (3.3, 0, z + .6), "rust", seg=12); m.cyl(.4, .2, (3.3, 0, z + 1.0), "steel", seg=12); m.cyl(.13, 3.0, (3.3, -1.7, z + .35), "copper", "y", seg=8); tank_v(m, 1.4, -2.6, z, .95, 2.2); tank_v(m, -1.0, -2.7, z, .8, 1.8); m.cyl(.09, 3.2, (-3.2, 2.9, z + 1.6), "rust", seg=8); m.mark("flare", (-3.2, 2.9, z + 3.3)); m.crate((1, .8, .7), (1.8, 2.9, z + .35), "wood")


@model("trade", longest=4)
def trade(m, n):
    z = pad(m, 20, 20); m.box((11, 12, 3.2), (-2.4, 0, z + 1.6), "camo3", bevel=.08); parapet(m, 11.2, 12.2, -2.4, 0, z + 3.2, "concrete")
    m.plan([(3.6, 3.6), (-3.6, 3.6), (-3.6, -3.6), (3.6, -3.6)], 7.4, (-3.2, 0, z + 3.2), "glass", bevel=.05, top=.86)
    for i in range(6): k = 1 - .14 * i / 6; m.box((7.3 * k, 7.3 * k, .16), (-3.2, 0, z + 3.9 + i * 1.12), "concrete", bevel=0)
    for s in (-1, 1): m.box((.3, .3, 7.5), (-3.2 + 3.3, s * 3.3, z + 6.9), "chrome", bevel=.03, rot=(s * 3.6, -3.6, 0)); m.box((.3, .3, 7.5), (-3.2 - 3.3, s * 3.3, z + 6.9), "chrome", bevel=.03, rot=(s * 3.6, 3.6, 0))
    m.box((4.6, 4.6, .5), (-3.2, 0, z + 10.8), "camo2", bevel=.06); m.box((3.6, 3.6, .05), (-3.2, 0, z + 11.08), "team", bevel=0); m.cyl(.06, 3, (-3.2, 0, z + 12.5), "steel", seg=6)
    windows(m, -7.6, 2.8, 6.06, z + 1.7, 7, 1.0, 1.5); windows(m, -7.6, 2.8, -6.06, z + 1.7, 7, 1.0, 1.5); m.box((.1, 8.6, 2.2), (3.16, 0, z + 1.3), "glass", bevel=0); m.box((2.4, 9, .22), (4.2, 0, z + 2.8), "concrete", bevel=.03); m.box((.1, 7, .8), (5.4, 0, z + 3.3), "screen", bevel=0); m.box((.16, 7.3, 1.05), (5.3, 0, z + 3.3), "dark", bevel=.02)
    for i in range(6): m.box((.07, .14, .5 + .3 * ((i * 7) % 4) / 3), (5.47, -2.8 + i * 1.12, z + 3.25), "green_lamp" if i % 3 else "red_lamp", bevel=0)
    m.cyl(1.7, .5, (7.2, 0, z + .25), "concrete2", seg=24, bevel=.06); m.cyl(1.5, .05, (7.2, 0, z + .5), "water", seg=24); m.ball(.75, (7.2, 0, z + 1.5), "copper", seg=14); m.cyl(.1, 1, (7.2, 0, z + .8), "gold", seg=8); flagpole(m, 8.4, 5.4, z, 7); flagpole(m, 8.4, -5.4, z, 7); lamp_post(m, 9, 9, z, 4.4, 225); lamp_post(m, 9, -9, z, 4.4, 135); ac(m, -7, 4.6, z + 3.2); ac(m, -7, -4.6, z + 3.2)


# ---------------------------------------------------------------- offence
@model("barracks", longest=4)
def barracks(m, n):
    z = pad(m, 20, 16)
    for y in (-3.9, 3.9):
        m.box((11, 5.2, 3.4), (-3.4, y, z + 1.7), "camo", bevel=.06); m.prism([(-3.0, 0), (3.0, 0), (0, 1.6)], 11.6, (-3.4, y, z + 3.4), "camo2", bevel=.03, rot=(0, 0, 90)); windows(m, -8.4, 1.6, y + 2.64, z + 1.9, 6); windows(m, -8.4, 1.6, y - 2.64, z + 1.9, 6); m.box((.1, 1.4, 2.2), (2.14, y, z + 1.1), "dark", bevel=0); m.box((1.0, 2.0, .16), (2.6, y, z + 2.5), "camo2", bevel=.02); m.box((3.4, .08, 1.3), (-3.4, y + 1.6, z + 4.2), "team", bevel=0, rot=(-61 + 90 - 0, 0, 0)); m.box((3.4, .08, 1.3), (-3.4, y - 1.6, z + 4.2), "team", bevel=0, rot=(61 - 90, 0, 0)); m.box((.5, .5, .8), (-6.6, y, z + 5.0), "brick", bevel=.03); m.mark("smoke", (-6.6, y, z + 5.5))
    m.box((3.2, 3.6, .14), (5.6, 0, z + 3.2), "tarp", bevel=.04, rot=(0, 5, 0)); [m.cyl(.06, 3.1, (5.6 + sx * 1.45, sy * 1.6, z + 1.6), "steel", seg=6) for sx in (-1, 1) for sy in (-1, 1)]; m.box((1.6, .7, .7), (5.6, .7, z + .4), "wood", bevel=.03); m.crate((.9, .9, .7), (5.2, -.9, z + .35), "camo2")
    flagpole(m, 8.2, 0, z, 6.5); sandbags(m, [(8.6, 3.4), (8.6, 6.6), (6.2, 6.6)], z, 3); sandbags(m, [(8.6, -3.4), (8.6, -6.6), (6.2, -6.6)], z, 3); [m.box((.12, 1.6, .12), (-9.2, -5.4 + i * 1.4, z + .9 + (i % 2) * .3), "wood", bevel=.02) for i in range(3)]; lamp_post(m, 9.2, 7.2, z, 4.6, 225); m.box((.06, 1.0, 1.2), (6.9, -5.4, z + 1.4), "line", bevel=0); m.cyl(.3, .04, (6.94, -5.4, z + 1.5), "warhead", "x", seg=14)


@model("factory", longest=5)
def factory(m, n):
    z = pad(m, 28, 24); hall(m, 17, 13, 6.0, -3.8, -3.6, z, ribs=7, arch=.26); door(m, 4.8, -3.6, z, 7.6, 5.0); m.box((7, 6.6, .06), (-3.8, -3.6, z + 7.62), "team", bevel=0)
    m.box((14, 5.6, 4.4), (-5.4, 7.6, z + 2.2), "camo", bevel=.08); parapet(m, 14.1, 5.7, -5.4, 7.6, z + 4.4); windows(m, -12, 1.4, 10.46, z + 2.8, 8); windows(m, 5.4, 9.8, 1.66, z + 2.6, 3, axis="y"); [ac(m, -10 + i * 3.4, 7.6, z + 4.4, 1.1) for i in range(3)]
    for x in (-10.8, -8.6): m.cyl(.55, 5.0, (x, 1.6, z + 8.2), "brick", seg=14, r2=.45); m.cyl(.36, .05, (x, 1.6, z + 10.72), "dark", seg=12); m.mark("smoke", (x, 1.6, z + 10.8))
    for i in range(4): m.box((1.4, 7, .6), (-9.6 + i * 3.7, -3.6, z + 7.55), "glass", bevel=.05)
    with m.part("crane", (9.6, 8.2, z)):
        m.box((1.0, 1.0, 7.4), (9.6, 8.2, z + 3.7), "yellow", bevel=.05); m.box((9.4, .6, .6), (7.2, 8.2, z + 7.6), "yellow", bevel=.05); m.box((1.4, 1.1, 1.1), (10.8, 8.2, z + 7.2), "hazard", bevel=.05); m.cyl(.04, 3.2, (3.6, 8.2, z + 5.8), "dark", seg=5); m.box((.3, .3, .4), (3.6, 8.2, z + 4.1), "steel", bevel=.04); m.box((1.0, .9, .9), (9.6, 8.2, z + 6.6), "glass", bevel=.05)
    m.box((8.0, 8.4, .02), (9.2, -3.6, z + .012), "asphalt", bevel=0)
    for i in range(5):
        for s in (-1, 1): m.box((.9, .3, .022), (6 + i * 1.6, -3.6 + s * 4.3, z + .014), "hazard" if i % 2 else "line", bevel=0)
    m.box((1.2, 2.2, .5), (4.6, 4.2, z + .25), "track", bevel=.05); m.box((2.4, .5, .5), (7.4, 4.6, z + .25), "steel", bevel=.05); m.crate((1.4, 1.4, 1.2), (12.0, 5.4, z + .6), "wood"); m.crate((1.4, 1.4, 1.2), (12.2, 10, z + .6), "tarp"); tank_h(m, -9.8, -10.7, z, .75, 4.2); tank_h(m, -4.4, -10.7, z, .75, 4.2); lamp_post(m, 13, -10.9, z, 5.6, 135); lamp_post(m, 13, 2.2, z, 5.6, 180); m.box((.12, 6.4, .9), (5.0, -3.6, z + 5.9), "team", bevel=.02)


@model("airbase", longest=6)
def airbase(m, n):
    """Runway at y = +8.64, six stands at y = -6.4 (see AirSystem.FrameOf)."""
    z = pad(m, 48, 32, front=False); ry = 8.64
    m.box((47, 8.2, .05), (0, ry, z + .02), "asphalt", bevel=0); [m.box((2.0, .34, .02), (-21 + i * 3.8, ry, z + .05), "line", bevel=0) for i in range(12)]; m.box((46, .18, .02), (0, ry - 3.7, z + .05), "line", bevel=0); m.box((46, .18, .02), (0, ry + 3.7, z + .05), "line", bevel=0)
    for s in (-1, 1): [m.box((2.6, .42, .022), (s * 21.6, ry - 2.6 + i * .86, z + .05), "line", bevel=0) for i in range(7) if i != 3]
    for i in range(12):
        for s in (-1, 1): m.box((.2, .2, .12), (-22 + i * 4, ry + s * 4.3, z + .08), "lamp", bevel=0)
    m.box((46, 7.2, .04), (0, 1.0, z + .015), "concrete2", bevel=0); m.box((44, .16, .02), (0, 2.6, z + .045), "yellow", bevel=0)
    for i in range(6):
        x = -18.92 + 37.84 * (i + .5) / 6
        m.box((5.4, 9.2, .04), (x, -6.4, z + .015), "asphalt", bevel=0); m.box((.12, 8.6, .02), (x, -5.4, z + .045), "yellow", bevel=0); m.cyl(.9, .02, (x, -6.4, z + .045), "yellow", seg=20); m.cyl(.72, .022, (x, -6.4, z + .046), "asphalt", seg=20); m.box((.1, 9.2, .022), (x - 2.95, -6.4, z + .045), "line", bevel=0); m.box((1.2, .6, .5), (x + 2.1, -10.4, z + .27), "yellow", bevel=.05)
    # blast walls and shelters behind the stands
    for i in range(3):
        x = -15.0 + i * 11.4; m.box((9.6, 4.0, 3.0), (x, -13.6, z + 1.5), "camo", bevel=.05); m.prism([(math.cos(math.pi * k / 8) * 2.15, math.sin(math.pi * k / 8) * 1.3) for k in range(9)], 9.8, (x, -13.6, z + 2.9), "camo2", bevel=0, rot=(0, 0, 0)) if False else m.box((9.7, 4.1, .3), (x, -13.6, z + 3.1), "camo2", bevel=.08); m.box((7.4, .12, 2.5), (x, -11.56, z + 1.25), "grey", bevel=.02); [m.box((.1, .16, 2.5), (x - 3.4 + k * 1.36, -11.5, z + 1.25), "steel", bevel=0) for k in range(6)]; m.box((3.4, 2.2, .05), (x, -13.6, z + 3.28), "team", bevel=0)
    # control tower
    tx, ty = 20.6, -12.6; m.box((4.2, 5.0, 3.0), (tx, ty, z + 1.5), "camo", bevel=.06); m.box((2.2, 2.2, 5.0), (tx, ty, z + 5.0), "camo3", bevel=.06); m.plan([(2.1, .87), (.87, 2.1), (-.87, 2.1), (-2.1, .87), (-2.1, -.87), (-.87, -2.1), (.87, -2.1), (2.1, -.87)], 1.5, (tx, ty, z + 7.3), "glass", bevel=.03, top=1.14); m.cyl(2.5, .24, (tx, ty, z + 8.9), "camo2", seg=16); m.cyl(2.0, .3, (tx, ty, z + 7.2), "camo2", seg=16); m.box((2.2, 2.2, .05), (tx, ty, z + 9.05), "team", bevel=0)
    with m.part("spinner", (tx, ty, z + 9.2)): m.cyl(.07, .6, (tx, ty, z + 9.4), "steel", seg=6); m.box((.12, 2.0, .6), (tx, ty, z + 9.9), "white", bevel=.03)
    windows(m, 19, 22.4, ty + 2.56, z + 1.8, 3); tank_h(m, 21.0, -5.2, z, .7, 3.4); m.box((1.8, 1.2, 1.0), (21.6, -8.4, z + .5), "hazard", bevel=.05); lamp_post(m, -23, -15, z, 6, 45); lamp_post(m, 23, -1.4, z, 6, 180); lamp_post(m, -23, 1.4, z, 6, 0); m.cyl(.05, 3.4, (-22.6, 14.6, z + 1.7), "steel", seg=6); m.cyl(.28, 1.4, (-21.9, 14.6, z + 3.3), "hazard", "x", r2=.14, seg=10)


@model("shipyard", longest=5)
def shipyard(m, n):
    z = pad(m, 28, 24, front=False, h=.5); hall(m, 12, 9, 6.4, -7.0, -6.0, z, ribs=5); door(m, -.9, -6.0, z, 5.4, 4.8); m.box((6, 4.6, .06), (-7.0, -6.0, z + 8.36), "team", bevel=0); m.box((9, 5.4, 3.6), (-8.4, 7.4, z + 1.8), "camo", bevel=.08); parapet(m, 9.1, 5.5, -8.4, 7.4, z + 3.6); windows(m, -12.4, -4.4, 4.66, z + 2.1, 5); windows(m, 5.2, 9.6, -3.86, z + 2.1, 3, axis="y")
    m.box((14, 7.4, .06), (6.6, 2.4, z + .02), "water", bevel=0); m.box((14.4, .5, .7), (6.6, 6.3, z + .2), "concrete2", bevel=.05); m.box((14.4, .5, .7), (6.6, -1.5, z + .2), "concrete2", bevel=.05)
    for x in (2.4, 10.4): [m.box((.6, .6, 9.6), (x, y, z + 4.8), "team2", bevel=.05) for y in (7.6, -2.8)]; m.box((.8, 11.2, .8), (x, 2.4, z + 9.6), "team2", bevel=.05)
    m.box((13, .9, .9), (6.4, 2.4, z + 10.3), "yellow", bevel=.05); m.box((1.8, 1.6, 1.2), (7.0, 2.4, z + 9.6), "hazard", bevel=.06); m.cyl(.05, 4.2, (7.0, 2.4, z + 7.0), "dark", seg=5); m.box((.5, .5, .5), (7.0, 2.4, z + 4.8), "steel", bevel=.05)
    for i in range(4): m.cyl(.22, .6, (1.6 + i * 3.4, 9.6, z + .3), "dark", seg=10)
    m.crate((1.6, 1.4, 1.2), (12, -6, z + .6), "wood"); m.crate((1.6, 1.4, 1.2), (12, -8, z + .6), "tarp"); [m.cyl(.24, 5, (6.4, -9 + i * .5, z + .24 + (i == 1) * .4), "rust", "x", seg=10) for i in range(3)]; lamp_post(m, 13, 10.8, z, 6, 225); lamp_post(m, 13, -10.8, z, 6, 135); m.cyl(.5, 3, (-12.4, -10.6, z + 8.0), "steel", seg=12); m.mark("smoke", (-12.4, -10.6, z + 9.6))


@model("research", longest=4)
def research(m, n):
    z = pad(m, 20, 20); m.box((9, 13, 4.2), (-4.2, 0, z + 2.1), "white", bevel=.1); parapet(m, 9.1, 13.1, -4.2, 0, z + 4.2, "grey"); m.box((.1, 11.6, .8), (.34, 0, z + 3.0), "window", bevel=0); m.box((.1, 11.6, .8), (.34, 0, z + 1.4), "window", bevel=0); windows(m, -8.2, -.4, 6.56, z + 2.2, 4, 1.2, 1.6); windows(m, -8.2, -.4, -6.56, z + 2.2, 4, 1.2, 1.6)
    m.cyl(4.2, 1.0, (4.4, 3.4, z + .5), "grey", seg=28, bevel=.08); m.ball(3.9, (4.4, 3.4, z + 1.0), "white", scale=(1, 1, .92), seg=26, half=True); [m.box((.12, 8.0, .1), (4.4, 3.4, z + 4.62), "grey", bevel=0, rot=(0, 0, a)) for a in ()]; m.cyl(3.98, .5, (4.4, 3.4, z + 1.7), "team", seg=28, r2=3.88)
    m.cyl(1.3, 5.8, (5.4, -5.2, z + 2.9), "white", seg=20, bevel=.1); m.cyl(1.34, .5, (5.4, -5.2, z + 4.6), "screen", seg=20); m.cyl(1.34, .3, (5.4, -5.2, z + 1.4), "hazard", seg=20); tank_v(m, 2.0, -6.8, z, .9, 3.0); tank_v(m, 2.0, -4.6, z, .9, 3.0); duct(m, (2.0, -5.7, z + 3.3), (5.4, -5.7, z + 3.3), .14, "copper"); duct(m, (.2, -5.7, z + 3.3), (2, -5.7, z + 3.3), .14, "copper")
    m.box((3.2, 3.2, 3.0), (-5.4, 0, z + 5.7), "grey", bevel=.08); m.box((2.6, 2.6, .05), (-5.4, 0, z + 7.23), "team", bevel=0); [ac(m, -2.2, y, z + 4.2) for y in (-4.6, -2.6, 2.6, 4.6)]; m.antenna((-7.6, 5.2, z + 4.4), 4.2); m.antenna((-7.6, -5.2, z + 4.4), 5.0); m.box((3.0, .1, 2.2), (4.4, 7.3, z + 1.1), "dark", bevel=0); lamp_post(m, 9, 9, z, 4.6, 225); lamp_post(m, 9, -9, z, 4.6, 135); flagpole(m, 8.6, -1.0, z, 6.4)


@model("missile_complex", longest=5)
def missile_complex(m, n):
    z = pad(m, 24, 24); fence(m, 24, 24, z); m.box((7, 6, 3.0), (-7.4, 7.2, z + 1.5), "concrete", bevel=.1, top=(.88, .88)); m.box((.1, 1.4, 2.0), (-3.86, 7.2, z + 1.0), "dark", bevel=0, rot=(0, -8, 0)); m.box((4.6, 3.8, .05), (-7.4, 7.2, z + 3.03), "team", bevel=0); m.antenna((-9.4, 8.6, z + 3.0), 4.4); dish(m, -5.6, 5.8, z + 3.0, 1.1, 50, -30, "dish")
    for ix in range(2):
        for iy in range(3):
            x, y = 1.0 + ix * 6.0, -7.4 + iy * 5.4; m.box((4.6, 4.2, .5), (x, y, z + .25), "concrete2", bevel=.06); m.box((3.6, 3.2, .2), (x, y, z + .55), "camo", bevel=.05)
            for s in (-1, 1): m.box((1.5, 2.6, .16), (x + s * .82, y, z + .72), "steel", bevel=.03); [m.box((.16, 2.62, .17), (x + s * (.35 + k * .45), y, z + .73), "hazard" if k % 2 else "dark", bevel=0) for k in range(3)]
            m.cyl(.1, .5, (x + 2.0, y + 1.8, z + .7), "red_lamp", seg=8)
    m.box((6.4, 4.4, 2.6), (-7.8, -3.0, z + 1.3), "camo", bevel=.08); parapet(m, 6.5, 4.5, -7.8, -3.0, z + 2.6); ac(m, -8.4, -3.0, z + 2.6); m.box((.06, 3.2, .6), (-4.56, -3, z + 1.7), "window", bevel=0); tank_h(m, -7.8, -8.4, z, .8, 4.6, "hazard"); m.box((1.6, 9, .9), (-3.4, -7, z + .45), "sandbag", bevel=.3); [m.box((.3, 8.4, .06), (4.0, -2.0, z + .03), "steel", bevel=0) for _ in (0,)]; lamp_post(m, 10.8, 10.4, z, 6, 225); lamp_post(m, 10.8, -10.4, z, 6, 135); lamp_post(m, -10.8, -10.8, z, 6, 45); m.mark("muzzle", (4, -2, z + 1))


@model("nuclear_silo", longest=5)
def nuclear_silo(m, n):
    z = pad(m, 24, 24); fence(m, 24, 24, z, .35, 2.0); m.cyl(6.6, .7, (2.0, 0, z + .35), "concrete2", seg=36, bevel=.12); m.cyl(5.0, .5, (2.0, 0, z + .8), "concrete", seg=36, bevel=.08)
    for i in range(18): a = i * 20; m.box((1.2, .8, .06), (2.0 + math.cos(math.radians(a)) * 5.8, math.sin(math.radians(a)) * 5.8, z + .72), "hazard" if i % 2 else "dark", bevel=0, rot=(0, 0, a))
    m.cyl(3.5, .06, (2.0, 0, z + 1.06), "dark", seg=32); m.mark("muzzle", (2, 0, z + 1.4))
    for name, s in (("door_l", 1), ("door_r", -1)):
        with m.part(name, (2.0, s * 3.4, z + 1.2)):
            pts = [(math.cos(math.radians(a)) * 3.4, s * abs(math.sin(math.radians(a))) * 3.4) for a in range(0, 181, 15)]; m.plan(pts, .42, (2.0, s * .04, z + 1.08), "camo2", bevel=.04); m.box((4.4, .5, .12), (2.0, s * 1.0, z + 1.56), "yellow", bevel=.02); m.box((2.8, .5, .12), (2.0, s * 2.3, z + 1.56), "team", bevel=.02)
    m.box((6, 8, 3.4), (-7.8, 5.2, z + 1.7), "concrete", bevel=.14, top=(.86, .9)); m.box((3.8, 5.6, .05), (-7.8, 5.2, z + 3.43), "team", bevel=0); m.box((.12, 2.0, 2.2), (-4.72, 5.2, z + 1.1), "dark", bevel=0, rot=(0, -8, 0)); m.box((.14, 2.6, .3), (-4.6, 5.2, z + 2.6), "red_lamp", bevel=.02); m.antenna((-9.6, 7.6, z + 3.4), 5); m.antenna((-6.0, 7.8, z + 3.4), 3.6)
    m.box((5, 5, 2.4), (-8.4, -5.4, z + 1.2), "camo", bevel=.08); parapet(m, 5.1, 5.1, -8.4, -5.4, z + 2.4); ac(m, -9, -5.4, z + 2.4, 1.2); tank_v(m, -3.8, -8.6, z, 1.1, 3.0, "white", "hazard"); tank_v(m, -6.4 + 5.2, -9.2, z, .9, 2.6, "white", "hazard"); m.box((8, .4, .4), (-4, -1.2, z + .3), "copper", bevel=.05)
    for a in (35, 145, 215, 325): lamp_post(m, 2 + math.cos(math.radians(a)) * 8.6, math.sin(math.radians(a)) * 10.4, z, 5.5, a + 180)
    m.cyl(.14, 1.2, (8.8, 0, z + .6), "red_lamp", seg=8)


# ---------------------------------------------------------------- intelligence
@model("radar", longest=4)
def radar(m, n):
    z = pad(m, 16, 16); m.box((6.4, 5.2, 3.2), (-3.4, -3.6, z + 1.6), "camo", bevel=.08); parapet(m, 6.5, 5.3, -3.4, -3.6, z + 3.2); windows(m, -5.6, -1.8, -.16, .24, 0); m.box((.06, 3.4, .8), (-.16, -3.6, z + 2.0), "window", bevel=0); ac(m, -4.4, -4.0, z + 3.2); m.box((2.0, 2.0, .05), (-2.0, -3.4, z + 3.24), "team", bevel=0)
    for sx in (-1, 1):
        for sy in (-1, 1): m.box((.32, .32, 7.4), (1.6 + sx * 1.5, 2.4 + sy * 1.5, z + 3.6), "camo2", bevel=.03, rot=(sy * 6, -sx * 6, 0))
    for h, w in ((1.6, 3.3), (3.6, 2.9), (5.6, 2.4)): [m.box((w, .14, .14), (1.6, 2.4 + s * w * .47, z + h), "steel", bevel=0) for s in (-1, 1)]; [m.box((.14, w, .14), (1.6 + s * w * .47, 2.4, z + h), "steel", bevel=0) for s in (-1, 1)]
    m.cyl(1.7, .4, (1.6, 2.4, z + 7.2), "camo2", seg=18, bevel=.05)
    with m.part("spinner", (1.6, 2.4, z + 7.4)):
        m.cyl(.4, .9, (1.6, 2.4, z + 7.8), "gun", seg=12); m.box((.5, 9.4, .4), (1.4, 2.4, z + 8.5), "steel", bevel=.04)
        for i in range(9): t = (i - 4) * 1.02; m.box((.16, .96, 3.2 - abs(i - 4) * .22), (1.9 - (i - 4) ** 2 * .035 + .3, 2.4 + t, z + 10.0), "white", bevel=.03, rot=(0, -12, -(i - 4) * 4)); m.box((.1, .1, 1.6), (1.5, 2.4 + t, z + 9.2), "steel", bevel=0)
        m.box((1.8, .16, .16), (3.0, 2.4, z + 8.7), "steel", bevel=0, rot=(0, -18, 0)); m.box((.4, .6, .5), (3.9, 2.4, z + 9.0), "team", bevel=.05)
    m.ball(1.3, (-4.8, 4.8, z + 1.7), "white", seg=18); m.cyl(1.0, 1.0, (-4.8, 4.8, z + .5), "grey", seg=16); m.box((2, 1.2, 1.4), (4.8, -5.4, z + .7), "camo2", bevel=.06); lamp_post(m, 7, 7, z, 4.6, 225); m.antenna((-6, -5.6, z + 3.2), 3.8)


@model("intel_centre", longest=4)
def intel_centre(m, n):
    z = pad(m, 20, 20); m.plan([(6.2, 0), (3.1, 5.4), (-3.1, 5.4), (-6.2, 0), (-3.1, -5.4), (3.1, -5.4)], 4.6, (-1.6, 0, z), "camo2", bevel=.1, top=.92); m.plan([(4.2, 0), (2.1, 3.6), (-2.1, 3.6), (-4.2, 0), (-2.1, -3.6), (2.1, -3.6)], 3.0, (-1.6, 0, z + 4.6), "camo", bevel=.08, top=.9)
    for a in range(6): x, y = -1.6 + math.cos(math.radians(a * 60 + 30)) * 5.2, math.sin(math.radians(a * 60 + 30)) * 5.2; m.box((.08, 4.6, .5), (x, y, z + 3.1), "screen", bevel=0, rot=(0, -5, a * 60 + 30)); m.box((.08, 4.6, .3), (x * 1.015, y * 1.015, z + 1.5), "window", bevel=0, rot=(0, -5, a * 60 + 30))
    m.cyl(2.2, .05, (-1.6, 0, z + 7.63), "team", seg=6); m.cyl(.2, 6.0, (-1.6, 0, z + 10.4), "steel", seg=8, r2=.06); [m.box((.06, 1.5 - i * .3, .06), (-1.6, 0, z + 9.4 + i * 1.1), "steel", bevel=0) for i in range(4)]; m.ball(.12, (-1.6, 0, z + 13.4), "red_lamp", seg=8)
    dish(m, 5.6, 6.0, z, 1.7, 46, 40, "dish"); dish(m, 5.6, -6.0, z, 1.7, 46, -40, "dish2"); [m.ball(.9, (-7.4, y, z + 1.2), "white", seg=14) for y in (-6.2, 0, 6.2)]; [m.cyl(.6, .6, (-7.4, y, z + .3), "grey", seg=12) for y in (-6.2, 0, 6.2)]; m.box((3.0, 3.0, 2.6), (4.8, 0, z + 1.3), "camo2", bevel=.08); m.box((.1, 1.6, 1.9), (6.34, 0, z + .95), "dark", bevel=0); m.box((.12, 2.2, .3), (6.36, 0, z + 2.2), "team", bevel=0); lamp_post(m, 9, 9, z, 4.6, 225); lamp_post(m, 9, -9, z, 4.6, 135); flagpole(m, 8.8, 3.2, z, 6.2)


@model("satellite_uplink", longest=4)
def satellite_uplink(m, n):
    z = pad(m, 20, 20); m.box((6.4, 9, 3.2), (-6.0, 0, z + 1.6), "white", bevel=.08); parapet(m, 6.5, 9.1, -6, 0, z + 3.2, "grey"); m.box((.06, 7.4, .8), (-2.76, 0, z + 2.0), "window", bevel=0); m.box((3, 4, .05), (-6, 0, z + 3.24), "team", bevel=0); [ac(m, -7.6, y, z + 3.2) for y in (-3, 3)]
    m.cyl(3.0, 1.0, (3.2, 0, z + .5), "concrete2", seg=24, bevel=.08); m.cyl(1.8, 2.6, (3.2, 0, z + 2.0), "white", seg=20, r2=1.3); dish(m, 3.2, 0, z + 2.6, 5.0, 50, 20, "spinner"); dish(m, 6.6, 7.0, z, 1.6, 44, 60, "dish"); dish(m, 6.6, -7.0, z, 1.6, 44, -30, "dish2"); duct(m, (-2.8, 0, z + .4), (1, 0, z + .4), .22, "copper"); m.box((2.2, 1.6, 1.8), (-1.0, 7.4, z + .9), "camo2", bevel=.06); m.antenna((-8.6, 3.8, z + 3.2), 4.4); lamp_post(m, 9.2, 0, z, 4.6, 180); lamp_post(m, -9, -9, z, 4.6, 45)


# ---------------------------------------------------------------- defence
def ring(m, r, z, h=.9, gap=0):
    """Low round concrete wall."""
    for i in range(16):
        a = i * 22.5
        if gap and abs((a + 180) % 360 - 180) < gap: continue
        m.box((.6, r * .42, h), (math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r, z + h / 2), "concrete", bevel=.08, rot=(0, 0, a), top=(.6, 1))


@model("gun_post", longest=3)
def gun_post(m, n):
    z = pad(m, 8, 8, front=False); ring(m, 3.0, z); m.cyl(1.5, .7, (0, 0, z + .35), "concrete2", seg=20, bevel=.06); m.box((1, 1, .02), (-2.9, -2.9, z + .02), "team", bevel=0)
    with m.part("turret", (0, 0, z + .7)):
        m.cyl(1.25, .24, (0, 0, z + .82), "gun", seg=20); m.plan([(1.5, .5), (.8, 1.2), (-1.3, 1.2), (-1.6, .6), (-1.6, 0), (1.5, 0)], 1.35, (0, 0, z + .92), "camo", bevel=.05, top=.8, mirror=True); m.box((1.2, 1.3, .05), (-.4, 0, z + 2.3), "team", bevel=0); m.box((.4, .4, .36), (.4, .75, z + 2.4), "gun", bevel=.04); m.box((.04, .28, .2), (.62, .75, z + 2.42), "red_lamp", bevel=0); m.box((.7, .8, .6), (-1.7, 0, z + 1.5), "camo2", bevel=.05)
        with m.part("gun", (.9, 0, z + 1.6)): m.box((.8, .9, .5), (1.2, 0, z + 1.6), "camo2", bevel=.06); [m.cyl(.075, 3.0, (2.9, s * .24, z + 1.62), "gun", "x", seg=8) for s in (-1, 1)]; [m.cyl(.13, .4, (4.3, s * .24, z + 1.62), "dark", "x", seg=8) for s in (-1, 1)]; m.mark("muzzle", (4.6, 0, z + 1.62))


@model("missile_post", longest=3)
def missile_post(m, n):
    z = pad(m, 8, 8, front=False); m.box((4.4, 4.4, 1.3), (0, 0, z + .65), "concrete", bevel=.2, top=(.8, .8)); sandbags(m, [(2.9, -2.4), (2.9, 2.4)], z, 3); sandbags(m, [(-2.4, -3.0), (2.4, -3.0)], z, 2); sandbags(m, [(-2.4, 3.0), (2.4, 3.0)], z, 2)
    with m.part("turret", (0, 0, z + 1.3)):
        m.cyl(.9, .2, (0, 0, z + 1.4), "gun", seg=18); m.box((1.0, .9, 1.2), (-.1, 0, z + 2.0), "camo", bevel=.08); m.box((.7, .6, .04), (-.1, 0, z + 2.62), "team", bevel=0); m.cyl(.08, .6, (-.1, 0, z + 2.8), "steel", seg=6); m.box((.36, .5, .36), (0, 0, z + 3.1), "gun", bevel=.05); m.box((.03, .34, .2), (.19, 0, z + 3.12), "glass", bevel=0)
        with m.part("gun", (0, 0, z + 2.2)): [m.box((2.2, .5, .5), (.2, s * (.78 + k * .56), z + 2.2), "camo2", bevel=.04) for s in (-1, 1) for k in (0, 1)]; [m.cyl(.17, .05, (1.32, s * (.78 + k * .56), z + 2.2), "warhead", "x", seg=10) for s in (-1, 1) for k in (0, 1)]; m.mark("muzzle", (1.6, .8, z + 2.2))


@model("sam_site", longest=3)
def sam_site(m, n):
    z = pad(m, 12, 12, front=False); ring(m, 4.7, z, 1.1); m.cyl(2.0, .6, (0, 0, z + .3), "concrete2", seg=22, bevel=.06); m.box((1.6, 1.2, 1.5), (-4.6, -4.4, z + .75), "camo2", bevel=.06); m.box((1.6, 1.6, .02), (4.4, -4.4, z + .02), "team", bevel=0)
    m.cyl(.1, 2.4, (-4.2, 4.2, z + 1.2), "steel", seg=8)
    with m.part("spinner", (-4.2, 4.2, z + 2.4)): m.box((.14, 2.0, 1.0), (-4.2, 4.2, z + 3.0), "white", bevel=.04); m.box((.06, 1.8, .8), (-4.1, 4.2, z + 3.0), "dark", bevel=0)
    with m.part("turret", (0, 0, z + .6)):
        m.cyl(1.7, .24, (0, 0, z + .72), "gun", seg=22); m.box((1.2, .3, 1.8), (-.4, 1.35, z + 1.6), "camo", bevel=.06, mirror=True); m.box((1.0, 1.0, .9), (-1.6, 0, z + 1.2), "camo2", bevel=.06); m.box((.7, .7, .04), (-1.6, 0, z + 1.67), "team", bevel=0)
        with m.part("gun", (-.4, 0, z + 2.2)):
            for s in (-1, 1):
                for k in (0, 1): m.box((4.2, .74, .74), (.4, s * .46, z + 1.95 + k * .8), "camo", bevel=.05); m.box((.05, .58, .58), (2.52, s * .46, z + 1.95 + k * .8), "warhead", bevel=.02); [m.box((.1, .78, .78), (-1.4 + j * 1.2, s * .46, z + 1.95 + k * .8), "camo2", bevel=0) for j in range(4)]
            m.box((1.4, .04, .7), (.4, .85, z + 2.4), "team", bevel=0, mirror=True); m.mark("muzzle", (2.8, 0, z + 2.4))


@model("interceptor_site", longest=3)
def interceptor_site(m, n):
    z = pad(m, 12, 12, front=False); fence(m, 12, 12, z, .2, 1.4)
    for x in (-1.6, 1.8):
        for y in (-2.0, 2.0):
            m.box((2.8, 3.2, .5), (x, y, z + .25), "concrete2", bevel=.05)
            for sx in (-.65, .65):
                for sy in (-.75, .75): m.cyl(.5, 3.6, (x + sx, y + sy, z + 2.1), "camo", seg=16, bevel=.05); m.cyl(.54, .18, (x + sx, y + sy, z + 3.4), "camo2", seg=16); m.cyl(.42, .06, (x + sx, y + sy, z + 3.92), "dark", seg=14); m.cyl(.52, .3, (x + sx, y + sy, z + 2.4), "team", seg=16)
    m.mark("muzzle", (0, 0, z + 4.2)); m.cyl(.7, .5, (-4.4, 4.0, z + .25), "concrete2", seg=16)
    with m.part("spinner", (-4.4, 4.0, z + .5)): m.cyl(.2, 1.2, (-4.4, 4.0, z + 1.1), "steel", seg=8); m.plan([(.3, 1.3), (-.3, 1.3), (-.3, -1.3), (.3, -1.3)], 2.2, (-4.3, 4.0, z + 1.6), "white", bevel=.05, top=.9); m.box((.05, 2.0, 1.6), (-3.98, 4.0, z + 2.7), "dark", bevel=0)
    m.box((1.6, 2.4, 1.6), (-4.4, -3.6, z + .8), "camo", bevel=.06); m.box((.05, 1.6, .5), (-3.58, -3.6, z + 1.1), "screen", bevel=0)


@model("coastal_battery", longest=3)
def coastal_battery(m, n):
    z = pad(m, 12, 12, front=False); m.box((9.6, 9.6, 1.6), (-.3, 0, z + .8), "concrete", bevel=.3, top=(.84, .84)); m.box((2.6, 2.0, 1.2), (-3.2, -2.6, z + 2.1), "concrete2", bevel=.1); m.box((.06, 1.4, .3), (-1.88, -2.6, z + 2.3), "dark", bevel=0)
    with m.part("turret", (0, 0, z + 1.6)):
        m.cyl(2.1, .3, (0, 0, z + 1.75), "gun", seg=24); m.plan([(2.3, .8), (1.2, 1.8), (-2.0, 1.8), (-2.4, 1.0), (-2.4, 0), (2.3, 0)], 1.7, (0, 0, z + 1.9), "camo", bevel=.07, top=.78, mirror=True); m.box((1.8, 1.8, .05), (-.5, 0, z + 3.63), "team", bevel=0); m.box((.8, .9, .5), (-1.4, 0, z + 3.8), "camo2", bevel=.06)
        for s in (-1, 1): [m.cyl(.26, 2.6, (-.6, s * (2.15 + k * .56), z + 2.6), "tarp", "x", seg=12, rot=(0, -10, 0)) for k in (0, 1)]
        with m.part("gun", (1.6, 0, z + 2.7)): m.box((1.2, 1.1, .8), (2.0, 0, z + 2.7), "camo2", bevel=.1); m.cyl(.2, 5.0, (4.6, 0, z + 2.75), "gun", "x", seg=14); m.cyl(.3, 1.0, (3.0, 0, z + 2.75), "camo2", "x", seg=14, bevel=.04); m.cyl(.27, .5, (6.9, 0, z + 2.75), "dark", "x", seg=14); m.mark("muzzle", (7.3, 0, z + 2.75))
    lamp_post(m, -5, 5, z, 3.6, 315)


@model("strongpoint", longest=3)
def strongpoint(m, n):
    z = pad(m, 12, 12, front=False); o = [(4.4, 1.8), (1.8, 4.4), (-1.8, 4.4), (-4.4, 1.8), (-4.4, -1.8), (-1.8, -4.4), (1.8, -4.4), (4.4, -1.8)]
    m.plan(o, 1.5, (0, 0, z), "concrete", bevel=.12, top=.93); m.plan([(x * .8, y * .8) for x, y in o], .5, (0, 0, z + 1.45), "dark", bevel=0); m.plan([(x * .98, y * .98) for x, y in o], .8, (0, 0, z + 1.95), "concrete", bevel=.12, top=.86)
    for a in range(8): m.box((.5, .5, .5), (math.cos(math.radians(a * 45 + 22.5)) * 4.15, math.sin(math.radians(a * 45 + 22.5)) * 4.15, z + 1.7), "concrete2", bevel=.05, rot=(0, 0, a * 45 + 22.5))
    m.box((2.6, 2.6, .05), (0, 0, z + 2.77), "team", bevel=0); m.hatch((1.6, 1.2, z + 2.78), .4); m.antenna((-1.8, 1.8, z + 2.7), 2.6); sandbags(m, [(5.2, -3.6), (5.2, 3.6)], z, 3); sandbags(m, [(-3.6, 5.2), (3.6, 5.2)], z, 3); sandbags(m, [(-3.6, -5.2), (3.6, -5.2)], z, 3); m.box((.1, 1.2, 1.2), (-4.2, 0, z + .7), "steel", bevel=.02); m.mark("muzzle", (4.6, 0, z + 1.8))


@model("oil_well", longest=3)
def oil_well(m, n):
    m.cyl(3.0, .3, (0, 0, -.02), "rust", seg=22, r2=2.4); m.cyl(1.9, .1, (.3, .2, .16), "dark", seg=20); m.box((2.2, 2.2, .4), (0, 0, .2), "concrete2", bevel=.05); m.cyl(.3, 1.1, (0, 0, .9), "rust", seg=12); m.cyl(.48, .16, (0, 0, 1.0), "steel", seg=12); m.cyl(.48, .16, (0, 0, 1.45), "steel", seg=12); m.cyl(.1, 1.2, (0, 0, 1.2), "hazard", "y", seg=8); m.cyl(.34, .06, (0, .62, 1.2), "warhead", "y", seg=14); [m.box((.14, .14, 1.0), (sx * 2.4, sy * 2.4, .5), "hazard", bevel=.02) for sx in (-1, 1) for sy in (-1, 1)]


@model("scaffold", longest=None)
def scaffold(m, n):
    """One 4 x 4 x 3 m frame. The game repeats it around buildings under construction."""
    for sx in (-1, 1):
        for sy in (-1, 1): m.cyl(.11, 3, (sx * 1.95, sy * 1.95, 1.5), "yellow", seg=6)
    for h in (1.5, 2.95):
        for s in (-1, 1): m.cyl(.07, 3.9, (0, s * 1.95, h), "yellow", "x", seg=5); m.cyl(.07, 3.9, (s * 1.95, 0, h), "yellow", "y", seg=5)
    m.box((3.8, .9, .09), (0, 1.45, 1.5), "wood", bevel=0); m.box((3.8, .9, .09), (0, -1.45, 2.9), "wood", bevel=0); m.cyl(.06, 4.9, (0, 1.95, 1.5), "steel", "x", seg=5, rot=(0, 37, 0)); m.cyl(.06, 4.9, (0, -1.95, 1.5), "steel", "x", seg=5, rot=(0, -37, 0)); m.cyl(.06, 4.9, (1.95, 0, 1.5), "steel", "y", seg=5, rot=(37, 0, 0)); m.cyl(.06, 4.9, (-1.95, 0, 1.5), "steel", "y", seg=5, rot=(-37, 0, 0))


@model("control_point", longest=3)
def control_point(m, n):
    """Marker in the middle of cities and trade routes."""
    m.cyl(3.2, .5, (0, 0, .1), "concrete2", seg=28, bevel=.08); m.cyl(2.4, .5, (0, 0, .5), "concrete", seg=28, bevel=.08); m.cyl(1.0, 1.2, (0, 0, 1.2), "concrete2", seg=8, bevel=.06); m.cyl(.16, 9, (0, 0, 6.0), "chrome", seg=10, r2=.08); m.ball(.24, (0, 0, 10.5), "gold", seg=10); m.mark("flag", (0, 0, 10.2))
    for a in range(4): m.box((.9, .5, .5), (math.cos(math.radians(a * 90 + 45)) * 2.7, math.sin(math.radians(a * 90 + 45)) * 2.7, .6), "concrete", bevel=.06, rot=(0, 0, a * 90 + 45)); m.mark("light", (math.cos(math.radians(a * 90 + 45)) * 2.7, math.sin(math.radians(a * 90 + 45)) * 2.7, 1.2))
