"""
Town buildings in five regional styles: western, eastern, desert, oriental, tropical. Each stands on its own plot, in real size,
and its front looks to +X. Houses and shops have plots of 32 x 16 m, everything else has 32 x 32 m.
File names are <building>_<style>; <building>_<style>_b, _c, _d are further versions, so that a street does not repeat itself.
Walls painted with FACADE, OLD, BRICKWORK, PANEL_BLOCK, RIBBON or one of the glasses get their windows from the model shader:
one bay is 2.4 m wide and one floor 3.2 m high, so the corners of such walls lie on multiples of 2.4 m.
"""

import math, random
import bmesh
import kit
from kit import model, paint
from architecture import FACE, ac, bollards, car, container, dish, flagpole, gable_roof, grow, hedge, helipad, lamp_post, lattice, parking, rounded, shed, solar, tank_v, truck, windows

BAY, FLOOR = 2.4, 3.2
STYLES = {
    "western": dict(
        walls=[(0.52, 0.30, 0.22), (0.74, 0.68, 0.56), (0.70, 0.69, 0.66), (0.58, 0.45, 0.33)],
        trim=(0.80, 0.78, 0.72),
        roofs=[(0.46, 0.21, 0.14), (0.20, 0.21, 0.23), (0.40, 0.19, 0.13), (0.27, 0.25, 0.24)],
        glass=(0.13, 0.20, 0.25),
        flats=(kit.BRICKWORK, kit.OLD, kit.FACADE),
        tile=kit.TILES,
        shape="gable",
        lawn=(0.25, 0.31, 0.13),
    ),
    "eastern": dict(
        walls=[(0.66, 0.65, 0.60), (0.70, 0.58, 0.38), (0.55, 0.61, 0.64), (0.67, 0.50, 0.41)],
        trim=(0.78, 0.78, 0.75),
        roofs=[(0.17, 0.29, 0.25), (0.36, 0.17, 0.13), (0.30, 0.32, 0.34), (0.22, 0.27, 0.33)],
        glass=(0.12, 0.18, 0.22),
        flats=(kit.PANEL_BLOCK, kit.PANEL_BLOCK, kit.OLD),
        tile=kit.SHEET,
        shape="gable",
        lawn=(0.24, 0.29, 0.13),
    ),
    "desert": dict(
        walls=[(0.74, 0.61, 0.43), (0.80, 0.73, 0.62), (0.66, 0.51, 0.36), (0.80, 0.76, 0.68)],
        trim=(0.84, 0.79, 0.69),
        roofs=[(0.58, 0.49, 0.37), (0.62, 0.55, 0.44), (0.52, 0.44, 0.34), (0.60, 0.52, 0.41)],
        glass=(0.13, 0.22, 0.24),
        flats=(kit.FACADE, kit.OLD, kit.FACADE),
        tile=kit.CAST,
        shape="flat",
        lawn=(0.52, 0.43, 0.30),
    ),
    "oriental": dict(
        walls=[(0.78, 0.76, 0.71), (0.64, 0.64, 0.62), (0.70, 0.60, 0.48), (0.53, 0.51, 0.49)],
        trim=(0.70, 0.67, 0.62),
        roofs=[(0.16, 0.18, 0.21), (0.21, 0.22, 0.23), (0.14, 0.19, 0.25), (0.25, 0.22, 0.20)],
        glass=(0.11, 0.19, 0.23),
        flats=(kit.FACADE, kit.PANEL_BLOCK, kit.FACADE),
        tile=kit.TILES,
        shape="curved",
        lawn=(0.24, 0.31, 0.14),
    ),
    "tropical": dict(
        walls=[(0.80, 0.64, 0.36), (0.44, 0.64, 0.62), (0.79, 0.52, 0.42), (0.73, 0.75, 0.67)],
        trim=(0.84, 0.84, 0.80),
        roofs=[(0.44, 0.22, 0.13), (0.36, 0.20, 0.14), (0.45, 0.46, 0.46), (0.30, 0.35, 0.32)],
        glass=(0.12, 0.22, 0.25),
        flats=(kit.FACADE, kit.FACADE, kit.OLD),
        tile=kit.TILES,
        shape="hip",
        lawn=(0.22, 0.33, 0.12),
    ),
}


def styled(*names, versions=1):
    """Registers one recipe for all styles and versions."""

    def wrap(fn):
        return model(*[f"{n}_{s}" + ("_" + "abcd"[v] if v else "") for n in names for s in STYLES for v in range(versions)])(fn)

    return wrap


def colours(m, name):
    """Registers the paints of the style in the model name. Returns the style, its data and the number of the version."""
    words = name.split("_")
    style = next(w for w in words if w in STYLES)
    v = "abcd".index(words[-1]) if words[-1] in "abcd" else 0
    s = STYLES[style]
    for i in range(4):
        w = s["walls"][(i + v) % 4]
        paint(f"wall{i}", *w, kit.BRICK if style == "western" and (i + v) % 4 == 0 else kit.PLASTER, 0, 0.87)
        paint(f"facade{i}", *w, kit.FACADE, 0, 0.86)
        paint(f"old{i}", *w, kit.OLD, 0, 0.86)
        paint(f"flat{i}", *w, s["flats"][v % 3], 0, 0.87)
        paint(f"ribbon{i}", *w, kit.RIBBON, 0, 0.84)
    paint("trim", *s["trim"], kit.PLASTER, 0, 0.82)
    metal = s["tile"] == kit.SHEET
    paint("tiles", *s["roofs"][v], s["tile"], 0.25 if metal else 0, 0.6 if metal else 0.82)
    for word, k in (("glasswall", kit.GLASS), ("glassfins", kit.FINS), ("glassbands", kit.BANDS)):
        paint(word, *s["glass"], k, 0.6, 0.12)
    paint("lawn", *s["lawn"], kit.SOIL if style == "desert" else kit.TURF, 0, 0.98)
    paint("hedge", 0.13, 0.20, 0.07, kit.TURF, 0, 0.95)
    paint("path", 0.50, 0.47, 0.42, kit.CAST, 0, 0.92)
    paint("pool", 0.08, 0.36, 0.44, kit.PLAIN, 0.2, 0.07)
    paint("tar", 0.24, 0.24, 0.24, kit.CAST, 0, 0.95)
    return style, s, v


# ---------------------------------------------------------------- roofs
def slopes(m, faces, color, x, y, z, turn=0):
    """Thin roof made of any flat pieces, given as lists of corners seen from outside."""

    def build():
        bm = bmesh.new()
        for pts in faces:
            up = [bm.verts.new(p) for p in pts]
            low = [bm.verts.new((p[0], p[1], p[2] - 0.16)) for p in pts]
            bm.faces.new(up)
            bm.faces.new(low[::-1])
            for i in range(len(pts)):
                k = (i + 1) % len(pts)
                bm.faces.new((low[i], low[k], up[k], up[i]))
        return bm

    with m.at(x, y, z, turn):
        m._emit(build, (0, 0, 0), (0, 0, 0), color)


def gable(m, L, W, x, y, z, rise, wall="wall0", turn=0, over=0.5):
    """Pitched roof, the ridge along local X, with gutters and a line of ridge tiles."""
    a, b, d = L / 2 + over, W / 2 + over, rise * over / (W / 2)
    with m.at(x, y, z, turn):
        m.prism([(-W / 2, 0), (W / 2, 0), (0, rise - 0.12)], L, (0, 0, 0), wall, bevel=0, rot=(0, 0, 90))
        slopes(m, [[(-a, -b, -d), (a, -b, -d), (a, 0, rise), (-a, 0, rise)], [(a, b, -d), (-a, b, -d), (-a, 0, rise), (a, 0, rise)]], "tiles", 0, 0, 0.10)
        m.box((2 * a, 0.34, 0.14), (0, 0, rise + 0.12), "tiles", bevel=0)
        m.box((2 * a, 0.16, 0.14), (0, b, -d), "trim", bevel=0, mirror=True)


def hip(m, L, W, x, y, z, rise, turn=0, over=0.6):
    """Roof that slopes to all four sides."""
    a, b, d = L / 2 + over, W / 2 + over, rise * over / (W / 2)
    r = max(0.05, (L - W) / 2)
    e = [(-a, -b, -d), (a, -b, -d), (a, b, -d), (-a, b, -d)]
    p, q = (-r, 0, rise), (r, 0, rise)
    with m.at(x, y, z, turn):
        slopes(m, [[e[0], e[1], q, p], [e[1], e[2], q], [e[2], e[3], p, q], [e[3], e[0], p]], "tiles", 0, 0, 0.10)
        m.box((2 * r + 0.3, 0.34, 0.14), (0, 0, rise + 0.10), "tiles", bevel=0)
        m.box((2 * a, 0.16, 0.16), (0, b, -d), "trim", bevel=0, mirror=True)
        for s in (-1, 1):
            m.box((0.16, 2 * b, 0.16), (s * a, 0, -d), "trim", bevel=0)
        m.box((2 * a - 0.2, 2 * b - 0.2, 0.05), (0, 0, -d - 0.02), "trim", bevel=0)


def curved(m, L, W, x, y, z, rise, turn=0, over=0.9):
    """Roof that swings up towards its corners, with a heavy ridge."""
    a, b = L / 2 + over, W / 2 + over
    r = max(0.6, (L - W) / 2 + W * 0.18)

    def build():
        bm = bmesh.new()
        n, steps, rows = 5, 5, []
        for k in range(steps + 1):
            t = k / steps
            sx, sy = a + (r - a) * t, b * (1 - t) + 0.10 * t
            ring = []
            for (x0, y0), (x1, y1) in (((-sx, -sy), (sx, -sy)), ((sx, -sy), (sx, sy)), ((sx, sy), (-sx, sy)), ((-sx, sy), (-sx, -sy))):
                for i in range(n):
                    u = i / n
                    lift = (1 - t) ** 2 * 0.62 * abs(2 * u - 1) ** 3
                    ring.append(bm.verts.new((x0 + (x1 - x0) * u, y0 + (y1 - y0) * u, rise * t**1.45 + lift)))
            rows.append(ring)
        c = len(rows[0])
        for p, q in zip(rows, rows[1:]):
            for i in range(c):
                bm.faces.new((p[i], p[(i + 1) % c], q[(i + 1) % c], q[i]))
        bm.faces.new(rows[0][::-1])
        bm.faces.new(rows[-1])
        return bm

    with m.at(x, y, z, turn):
        m._emit(build, (0, 0, 0), (0, 0, 0), "tiles")
        m.box((2 * r + 0.5, 0.42, 0.42), (0, 0, rise + 0.16), "tiles", bevel=0)
        for s in (-1, 1):
            m.box((0.3, 0.5, 0.8), (s * (r + 0.2), 0, rise + 0.35), "tiles", bevel=0)


def flat(m, L, W, x, y, z, h=0.8, floor_="roof_gravel", wall="trim", turn=0):
    """Flat roof with a low wall around it."""
    with m.at(x, y, z, turn):
        m.box((L - 0.3, W - 0.3, 0.12), (0, 0, 0.03), floor_, bevel=0)
        for s in (-1, 1):
            m.box((L + 0.12, 0.3, h), (0, s * (W / 2 - 0.09), h / 2), wall, bevel=0)
            m.box((0.3, W + 0.12, h), (s * (L / 2 - 0.09), 0, h / 2), wall, bevel=0)


def roof(m, style, L, W, x, y, z, rise, wall="wall0", turn=0):
    shape = STYLES[style]["shape"]
    if shape == "gable":
        gable(m, L, W, x, y, z, rise, wall, turn)
    elif shape == "hip":
        hip(m, L, W, x, y, z, rise * 0.8, turn, 0.9)
    elif shape == "curved":
        curved(m, L, W, x, y, z, rise * 0.95, turn)
    else:
        flat(m, L, W, x, y, z, 0.9, "tiles", wall, turn)


def on_roof(m, L, W, x, y, z, seed=1, style="western", big=1.0):
    """What stands on flat roofs: head of the stairs, coolers, vents, water tanks, dishes."""
    r = random.Random(seed)
    with m.at(x, y, z):
        m.box((2.6 * big, 4.2 * big, 2.5), (-L * 0.16, W * r.uniform(-0.12, 0.12), 1.25), "wall1", bevel=0)
        m.box((2.9 * big, 4.5 * big, 0.16), (-L * 0.16, W * 0.0, 2.56), "trim", bevel=0)
        ac(m, L * 0.24, -W * 0.26, 0, 1.25 * big)
        ac(m, L * 0.22, W * 0.22, 0, 1.05 * big, 90)
        m.box((0.7, W * 0.30, 0.6), (L * 0.10, -W * 0.05, 0.34), "sheet", bevel=0)
        for i in range(3):
            m.cyl(0.16, 0.7, (-L * 0.34, -W * 0.34 + i * W * 0.16, 0.35), "steel", seg=6)
        if style in ("desert", "tropical"):
            for i in range(3):
                m.cyl(0.75, 1.5, (-L * 0.32, W * (0.18 + 0.10 * i), 1.15), "white" if style == "desert" else "box_blue_plain", seg=10)
                m.box((1.3, 1.3, 0.4), (-L * 0.32, W * (0.18 + 0.10 * i), 0.2), "steel", bevel=0)
        else:
            m.antenna((-L * 0.10, W * 0.05, 2.6), 3.2)
        dish(m, L * 0.32, W * 0.02, 0, 0.7, 40, r.uniform(0, 360))


# ---------------------------------------------------------------- parts of houses
def window(m, y, z, w=1.2, h=1.35, shutters=False):
    """Window in the wall X = 0: frame, glass, cross, sill."""
    m.box((0.12, w + 0.18, h + 0.18), (0, y, z), "white", bevel=0)
    m.box((0.16, w, h), (0, y, z), "window", bevel=0)
    m.box((0.19, 0.07, h), (0, y, z), "white", bevel=0)
    m.box((0.36, w + 0.3, 0.08), (0.02, y, z - h / 2 - 0.10), "trim", bevel=0)
    if shutters:
        for s in (-1, 1):
            m.box((0.12, w * 0.5, h), (0.02, y + s * (w * 0.76 + 0.08), z), "shutter", bevel=0)


def storey(m, x0, x1, y0, y1, z, h, color, sides="ENWS", spots=None, size=(1.2, 1.35), shutters=False):
    """One floor of a house between these lines with its windows. spots: places of the windows along each side, in metres from its middle."""
    m.box((x1 - x0, y1 - y0, h), ((x0 + x1) / 2, (y0 + y1) / 2, z + h / 2), color, bevel=0)
    for s in sides:
        L = (y1 - y0) if s in "EW" else (x1 - x0)
        at = {"E": (x1, (y0 + y1) / 2), "W": (x0, (y0 + y1) / 2), "N": ((x0 + x1) / 2, y1), "S": ((x0 + x1) / 2, y0)}[s]
        places = (spots or {}).get(s, (-L * 0.27, L * 0.27) if L > 5 else (0,))
        with m.at(at[0], at[1], z, FACE[s]):
            for q in places:
                window(m, q, h * 0.55, *size, shutters)


def front_door(m, x, y, z, turn=0, roof_=True):
    with m.at(x, y, z, turn):
        m.box((0.2, 1.3, 2.4), (0, 0, 1.2), "white", bevel=0)
        m.box((0.26, 1.0, 2.1), (0, 0, 1.08), "door", bevel=0)
        m.box((1.2, 1.7, 0.2), (0.6, 0, 0.10), "trim", bevel=0)
        if roof_:
            m.box((1.5, 2.2, 0.14), (0.7, 0, 2.62), "tiles", bevel=0, rot=(0, 9, 0))
            for s in (-1, 1):
                m.box((0.12, 0.12, 2.5), (1.25, s * 0.9, 1.25), "white", bevel=0)


def chimney(m, x, y, z, h=1.8, smoke=False):
    m.box((0.75, 0.95, h), (x, y, z + h / 2), "brick_red", bevel=0)
    m.box((0.95, 1.15, 0.16), (x, y, z + h), "trim", bevel=0)
    for s in (-0.22, 0.22):
        m.cyl(0.13, 0.4, (x, y + s, z + h + 0.26), "rust", seg=6)
    if smoke:
        m.mark("smoke", (x, y, z + h + 0.6))


def dormer(m, x, y, z, turn=0, w=1.7):
    """Window that stands in a sloping roof."""
    with m.at(x, y, z, turn):
        m.box((2.4, w, 1.5), (-0.9, 0, 0.55), "wall1", bevel=0)
        with m.at(0.31, 0, 0):
            window(m, 0, 0.62, w - 0.6, 1.0)
        slopes(m, [[(-2.6, -w * 0.68, 1.15), (0.6, -w * 0.68, 1.15), (0.6, 0, 1.95), (-2.6, 0, 1.95)], [(0.6, w * 0.68, 1.15), (-2.6, w * 0.68, 1.15), (-2.6, 0, 1.95), (0.6, 0, 1.95)]], "tiles", 0, 0, 0.1)


def garage(m, x, y, z, style, w=3.4, d=6.2, turn=0):
    with m.at(x, y, z, turn):
        m.box((d, w, 2.7), (0, 0, 1.35), "wall1", bevel=0)
        m.box((0.12, w - 0.7, 2.2), (d / 2 + 0.02, 0, 1.12), "white", bevel=0)
        for i in range(4):
            m.box((0.16, w - 0.7, 0.04), (d / 2 + 0.03, 0, 0.45 + i * 0.5), "grey", bevel=0)
        if style in ("western", "eastern"):
            gable(m, d, w, 0, 0, 2.7, 1.3, "wall1", 0, 0.3)
        else:
            m.box((d + 0.4, w + 0.4, 0.2), (0, 0, 2.78), "trim", bevel=0)


def plank_fence(m, x0, y0, x1, y1, h=1.7, color="wood", z=0.1):
    L = math.hypot(x1 - x0, y1 - y0)
    with m.at((x0 + x1) / 2, (y0 + y1) / 2, z, math.degrees(math.atan2(y1 - y0, x1 - x0))):
        m.box((L, 0.07, h), (0, 0, h / 2 + 0.05), color, bevel=0)
        n = max(2, round(L / 2.6))
        for i in range(n + 1):
            m.box((0.13, 0.15, h + 0.18), (-L / 2 + L * i / n, 0, h / 2 + 0.06), color, bevel=0)


def border(m, style, back=-15.8, front=15.6, gaps=()):
    """What parts one plot from the next. gaps: openings in the front, as (from, to)."""
    y = 7.85
    if style == "desert" or style == "oriental":
        h, c, cap = (2.1, "wall0", "trim") if style == "desert" else (1.7, "wall1", "tiles")
        for s in (-1, 1):
            m.box((front - back, 0.26, h), ((front + back) / 2, s * y, h / 2), c, bevel=0)
            m.box((front - back, 0.42, 0.14), ((front + back) / 2, s * y, h + 0.05), cap, bevel=0)
        m.box((0.26, 2 * y, h), (back, 0, h / 2), c, bevel=0)
        marks = sorted(gaps) + [(y, y)]
        at = -y
        for a, b in marks:
            if a - at > 0.3:
                m.box((0.26, a - at, h), (front, (a + at) / 2, h / 2), c, bevel=0)
                m.box((0.42, a - at + 0.1, 0.14), (front, (a + at) / 2, h + 0.05), cap, bevel=0)
            at = b
        return
    for s in (-1, 1):
        plank_fence(m, back, s * y, 2.0, s * y)
    plank_fence(m, back, -y, back, y)
    r = random.Random(len(gaps) + 3)
    if style == "western":
        for s in (-1, 1):
            hedge(m, 2.4, s * (y - 0.3), front, s * (y - 0.3), 0.1, 0.9, 0.7, 5 + s)
    at = -y
    for a, b in sorted(gaps) + [(y, y)]:
        if a - at > 0.8:
            if style == "western":
                hedge(m, front, at + 0.2, front, a - 0.2, 0.1, 0.8, 0.6, r.randrange(99))
            else:
                plank_fence(m, front, at, front, a, 1.0, "white" if style == "tropical" else "wood")
        at = b


def garden(m, style, r, pool=False):
    """Back garden: terrace with table and chairs, shed, beds or a pool."""
    m.box((3.4, 6.0, 0.10), (-6.2, -1.0, 0.13), "path" if style != "tropical" else "wood", bevel=0)
    m.cyl(0.65, 0.06, (-6.3, -1.4, 0.95), "white", seg=10)
    m.cyl(0.05, 0.8, (-6.3, -1.4, 0.55), "steel", seg=5)
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        m.box((0.45, 0.45, 0.5), (-6.3 + math.cos(a) * 1.15, -1.4 + math.sin(a) * 1.15, 0.42), "wood", bevel=0)
    m.cyl(1.5, 0.5, (-6.3, -1.4, 2.55), r.choice(("white", "hazard", "navy", "sandbag")), seg=8, r2=0.05)
    if pool:
        m.box((4.6, 8.4, 0.12), (-10.6, -1.8, 0.13), "path", bevel=0)
        m.box((3.4, 7.0, 0.10), (-10.6, -1.8, 0.16), "pool", bevel=0)
        for k in range(2):
            m.box((1.8, 0.7, 0.3), (-7.9, -4.4 + k * 1.1, 0.32), "white", bevel=0)
    elif style in ("western", "eastern", "oriental"):
        for k in range(3):
            m.box((3.6, 0.9, 0.16), (-12.6, -5.6 + k * 1.35, 0.16), "earth", bevel=0)
            for i in range(6):
                m.ball(0.24, (-14.0 + i * 0.58, -5.6 + k * 1.35, 0.32), "hedge", seg=5)
    if style in ("western", "eastern"):
        m.box((2.6, 2.0, 2.0), (-13.6, 5.6, 1.05), "wood", bevel=0)
        gable(m, 2.6, 2.0, -13.6, 5.6, 2.05, 0.7, "wood", 0, 0.25)


# ---------------------------------------------------------------- houses
@styled("city_house", versions=4)
def house(m, n):
    """Family house with front garden, drive, terrace and back garden."""
    style, s, v = colours(m, n)
    r = random.Random(v * 7 + len(style))
    paint("shutter", *[(0.10, 0.22, 0.16), (0.12, 0.18, 0.30), (0.34, 0.10, 0.08), (0.24, 0.17, 0.11)][v], kit.PLAIN, 0, 0.7)
    paint("door", *[(0.33, 0.08, 0.06), (0.08, 0.16, 0.26), (0.22, 0.14, 0.08), (0.07, 0.22, 0.17)][v], kit.PLAIN, 0, 0.5)
    m.box((31.8, 15.8, 0.24), (0, 0, 0), "lawn", bevel=0)
    H = 2.9
    sh = style in ("western", "tropical") and v != 2
    if style == "desert" and v != 2:
        # courtyard house: rooms on three sides, one tower room, roof terraces
        m.box((9, 15.2, 0.1), (11.2, 0, 0.13), "path", bevel=0)
        storey(m, -3, 6, -7.4, 1.0, 0.1, 3.4, "wall0", "EWN", None, (0.9, 1.5))
        flat(m, 9, 8.4, 1.5, -3.2, 3.5, 0.9, "tiles", "wall0")
        storey(m, -10, -3, -7.4, 7.4, 0.1, 3.4, "wall0", "EW", {"E": (3.8,), "W": (-4.6, 0, 4.6)}, (0.9, 1.5))
        flat(m, 7, 14.8, -6.5, 0, 3.5, 0.9, "tiles", "wall0")
        storey(m, -9.8, -3.2, -7.2 if v else 1.0, -1.0 if v else 7.2, 3.5, 3.1, "wall0", "ENWS", None, (0.9, 1.4))
        flat(m, 6.6, 6.2, -6.5, -4.1 if v else 4.1, 6.6, 0.8, "tiles", "wall0")
        m.cyl(0.6, 1.2, (-7.6, -4.0 if v else 4.6, 7.5), "white", seg=10)
        dish(m, 3.4, -5.4, 3.6, 0.6, 40, 60)
        m.box((4.6, 0.1, 0.1), (1.6, 3.2, 2.7), "wood", bevel=0)
        m.box((6.0, 4.6, 0.08), (0.2, 3.6, 2.8), "sandbag", bevel=0)
        for q in ((3.0, 5.8), (3.0, 1.4), (-2.6, 5.8)):
            m.cyl(0.08, 2.7, (*q, 1.45), "wood", seg=5)
        for i in range(7):
            m.box((0.5, 1.0, 0.24), (4.2 - i * 0.5, 1.6, 0.24 + i * 0.48), "wall0", bevel=0)
        front_door(m, 6.02, -3.2, 0.1, 0, False)
        car(m, 11.4, 3.6, 0.18, 0, "white")
        border(m, style, gaps=[(1.4, 5.8)])
        return
    if v == 0:  # ridge along the street, garage beside the house
        storey(m, -3.6, 5.4, -7.0, 3.2, 0.1, H, "wall0", "ENWS", {"E": (-3.4, 3.4), "W": (-3.0, 0.4, 3.2), "N": (), "S": (0,)}, (1.3, 1.4), sh)
        storey(m, -3.6, 5.4, -7.0, 3.2, 0.1 + H, H - 0.2, "wall0", "ENWS", {"E": (-3.4, 0, 3.4), "W": (-3.0, 3.0), "N": (0,), "S": (0,)}, (1.2, 1.3), sh)
        roof(m, style, 10.2, 9.0, 0.9, -1.9, 0.1 + 2 * H - 0.2, 3.6, "wall0", 90)
        front_door(m, 5.42, -1.9, 0.1)
        garage(m, -0.6, 5.4, 0.1, style)
        if style in ("western", "eastern"):
            chimney(m, -0.6, -5.2, 0.1 + 2 * H + 1.6, 2.6, style == "eastern")
            for q in (-4.4, 0.6):
                dormer(m, 3.6, q, 0.1 + 2 * H + 0.7)
        m.box((13.0, 3.2, 0.08), (9.2, 5.4, 0.14), "path", bevel=0)
        m.box((9.8, 1.3, 0.08), (10.6, -1.9, 0.14), "path", bevel=0)
        car(m, 8.0, 5.4, 0.2, 0, "tank_grey")
        border(m, style, gaps=[(-2.7, -1.1), (3.6, 7.2)])
        garden(m, style, r)
    elif v == 1:  # corner house with a wing towards the street and a pool
        storey(m, -4.4, 4.0, -3.4, 7.0, 0.1, H, "wall0", "ENWS", {"E": (3.2,), "W": (-3, 0, 3), "N": (-2, 2), "S": (0,)}, (1.5, 1.5), sh)
        storey(m, -4.4, 4.0, -3.4, 7.0, 0.1 + H, H - 0.2, "wall0", "ENWS", {"E": (-3.2, 0.2, 3.4), "W": (-3, 3), "N": (0,), "S": (0,)}, (1.2, 1.3), sh)
        storey(m, 4.0, 8.2, -3.4, 2.0, 0.1, H, "wall0", "ENS", {"E": (-1.2, 1.2), "N": (), "S": (0,)}, (1.3, 1.5), sh)
        if STYLES[style]["shape"] == "curved":
            curved(m, 10.4, 8.4, -0.2, 1.8, 0.1 + 2 * H - 0.2, 3.0, 90)
            curved(m, 5.6, 5.4, 6.2, -0.7, 0.1 + H, 1.7, 0, 0.7)
        else:
            hip(m, 10.4, 8.4, -0.2, 1.8, 0.1 + 2 * H - 0.2, 2.9, 90, 0.7)
            hip(m, 5.8, 5.4, 6.0, -0.7, 0.1 + H, 1.7, 0, 0.5)
        front_door(m, 4.02, 3.4, 0.1)
        m.box((3.2, 4.2, 2.5), (-6.0, 4.4, 1.35), "glass", bevel=0)
        for q in (2.4, 3.8, 5.2, 6.4):
            m.box((3.3, 0.1, 2.6), (-6.0, q, 1.4), "white", bevel=0)
        m.box((3.5, 4.5, 0.12), (-6.0, 4.4, 2.7), "white", bevel=0)
        m.box((11.0, 3.4, 0.08), (10.2, -5.6, 0.14), "path", bevel=0)
        m.box((11.0, 1.3, 0.08), (10.0, 3.4, 0.14), "path", bevel=0)
        car(m, 9.6, -5.6, 0.2, 180, "paint_red")
        border(m, style, gaps=[(-7.4, -3.8), (2.6, 4.2)])
        garden(m, style, r, True)
    elif v == 2:  # modern house of white blocks
        w = "wall1" if style in ("desert", "tropical") else "plaster_white"
        storey(m, -4.6, 5.0, -6.8, 5.0, 0.1, 3.0, w, "ENS", {"E": (-3.6,), "N": (-2,), "S": (-2.4, 2)}, (2.2, 1.6))
        m.box((0.16, 7.2, 2.5), (-4.62, -1.6, 1.4), "window", bevel=0)
        for i in range(6):
            m.box((0.22, 0.08, 2.5), (-4.62, -5.2 + i * 1.44, 1.4), "dark", bevel=0)
        m.box((10.4, 7.6, 3.0), (2.0, -3.0, 4.65), w, bevel=0)
        m.box((0.16, 6.2, 2.1), (7.22, -3.0, 4.7), "window", bevel=0)
        for i in range(5):
            m.box((0.22, 0.08, 2.1), (7.22, -6.1 + i * 1.55, 4.7), "dark", bevel=0)
        m.box((4.0, 0.12, 2.6), (0.0, 0.86, 4.6), "wood", bevel=0)
        flat(m, 9.6, 11.8, 0.2, -0.9, 3.1, 0.4, "roof_gravel", w)
        flat(m, 10.4, 7.6, 2.0, -3.0, 6.15, 0.4, "roof_gravel", w)
        if style == "oriental":
            curved(m, 10.4, 7.6, 2.0, -3.0, 6.5, 2.0)
        else:
            solar(m, 1.6, -3.0, 6.3, 2, 2, 0, 0.8)
        for i in range(2):
            m.cyl(0.12, 3.0, (6.8, -6.2 + i * 6.4, 1.6), "dark", seg=6)
        front_door(m, 5.02, 2.6, 0.1, 0, False)
        m.box((6.4, 3.6, 0.2), (8.0, 5.9, 2.7), w, bevel=0)
        for q in (5.2, 10.8):
            m.box((0.2, 0.2, 2.6), (q, 7.4, 1.4), "dark", bevel=0)
        m.box((10.6, 5.0, 0.08), (10.4, 4.9, 0.14), "path", bevel=0)
        car(m, 9.0, 5.8, 0.2, 180, "dark")
        border(m, style, gaps=[(2.4, 7.4)])
        garden(m, style, r, True)
    else:  # two houses under one roof line, gables to the street
        for t in (-1, 1):
            y0, y1 = (0.05, 7.0) if t > 0 else (-7.0, -0.05)
            c = "wall0" if t > 0 else "wall1"
            side = "N" if t > 0 else "S"
            storey(m, -4.4, 5.2, y0, y1, 0.1, H, c, "EW" + side, {"E": (t * 1.4,), "W": (-1.6, 1.6), side: (0,)}, (1.5, 1.5), sh)
            storey(m, -4.4, 5.2, y0, y1, 0.1 + H, H - 0.2, c, "EW" + side, {"E": (-1.6, 1.6), "W": (-1.6, 1.6), side: (-2, 2)}, (1.2, 1.3), sh)
            roof(m, style, 9.6, 6.95, 0.4, t * 3.52, 0.1 + 2 * H - 0.2, 3.4, c, 0)
            front_door(m, 5.22, t * 1.6, 0.1)
            if STYLES[style]["shape"] == "gable":
                with m.at(5.2, t * 3.52, 2 * H):
                    window(m, 0, 1.1, 0.9, 1.0)
                chimney(m, -2.2, t * 1.2, 0.1 + 2 * H + 1.2, 2.2)
            m.box((10.4, 2.8, 0.08), (10.4, t * 6.0, 0.14), "path", bevel=0)
            m.box((10.4, 1.1, 0.08), (10.4, t * 1.6, 0.14), "path", bevel=0)
            m.box((3.2, 6.0, 0.10), (-6.1, t * 3.9, 0.13), "path", bevel=0)
            m.box((2.0, 1.7, 1.9), (-13.8, t * 5.9, 1.0), "wood", bevel=0)
            m.box((2.3, 2.0, 0.12), (-13.8, t * 5.9, 2.0), "tar", bevel=0, rot=(0, 5, 0))
        car(m, 10.0, 6.0, 0.2, 0, "navy")
        car(m, 9.0, -6.0, 0.2, 180, "white")
        plank_fence(m, -15.8, 0, -4.5, 0, 1.5)
        border(m, style, gaps=[(-7.4, -4.6), (-2.2, 2.2), (4.6, 7.4)])


# ---------------------------------------------------------------- street fronts with shops
def shop_front(m, y0, y1, color, sign, x=0.0, awning=True):
    """Ground floor of a shop in the wall X = x: glass, posts, sign, awning, door."""
    w, y = y1 - y0, (y0 + y1) / 2
    with m.at(x, y, 0.1):
        m.box((0.24, w, 3.1), (0.02, 0, 1.55), "trim", bevel=0)
        m.box((0.3, w - 0.6, 2.2), (0.03, 0, 1.25), "window", bevel=0)
        n = max(2, round(w / 1.6))
        for i in range(n + 1):
            m.box((0.36, 0.09, 2.2), (0.03, -w / 2 + 0.3 + (w - 0.6) * i / n, 1.25), "dark", bevel=0)
        m.box((0.34, w - 0.6, 0.35), (0.03, 0, 0.3), sign, bevel=0)
        m.box((0.40, w - 0.5, 0.56), (0.06, 0, 2.78), sign, bevel=0)
        m.box((0.44, w * 0.5, 0.26), (0.06, 0, 2.78), "lamp", bevel=0)
        if awning:
            k = max(4, round(w / 0.8))
            for i in range(k):
                m.box((1.7, w / k, 0.05), (0.95, -w / 2 + w * (i + 0.5) / k, 2.32), color if i % 2 else "white", bevel=0, rot=(0, 15, 0))


def balcony(m, x, y, z, w=3.6, d=1.3, front="glass", slab="trim"):
    m.box((d, w, 0.16), (x + d / 2, y, z + 0.02), slab, bevel=0)
    m.box((0.07, w, 0.95), (x + d - 0.04, y, z + 0.55), front, bevel=0)
    for s in (-1, 1):
        m.box((d, 0.07, 0.95), (x + d / 2, y + s * (w / 2 - 0.04), z + 0.55), front, bevel=0)


def back_yard(m, style, r, x0=-15.6, x1=0.0):
    """Paved yard behind a row of shops: garages, bins, parked cars, washing."""
    m.box((x1 - x0, 15.8, 0.08), ((x0 + x1) / 2, 0, 0.14), "asphalt", bevel=0)
    for i in range(4):
        with m.at(x0 + 2.9, -5.7 + i * 3.1, 0.15):
            m.box((5.4, 3.0, 2.5), (0, 0, 1.25), "wall1", bevel=0)
            m.box((0.12, 2.4, 2.1), (2.72, 0, 1.06), ("white", "navy", "box_green", "grey")[i], bevel=0)
    m.box((5.8, 12.8, 0.14), (x0 + 2.9, -1.05, 2.72), "tar", bevel=0)
    car(m, x1 - 3.4, 5.6, 0.2, 90, r.choice(("white", "navy", "paint_red", "tank_grey")))
    car(m, x1 - 3.4, -5.4, 0.2, 90, r.choice(("white", "dark", "box_green", "tank_grey")))
    for i in range(3):
        m.box((0.9, 1.2, 1.15), (x0 + 6.8, 5.0 + i * 0.95 - 0.6, 0.7), ("box_green", "navy", "grey")[i], bevel=0.04)


@styled("city_shop", versions=3)
def shop(m, n):
    """Shops with flats above. Its walls reach the borders of the plot, so that neighbours form one street front."""
    style, s, v = colours(m, n)
    r = random.Random(v * 5 + 2)
    m.box((31.8, 15.98, 0.24), (0, 0, 0), "path", bevel=0)
    signs = [("hazard", "navy"), ("copper", "warhead"), ("navy", "hazard")][v]
    cloth = ("box_red", "box_green", "box_blue_plain")[v]
    x0, x1 = 2.4, 14.4
    if v == 0:  # one house over the whole width, four floors and a steep roof
        H = 4 * FLOOR
        m.box((x1 - x0, 14.4, H), ((x0 + x1) / 2, 0, H / 2), "old0", bevel=0)
        for q in (-1, 1):
            m.box((x1 - x0 + 0.1, 0.8, H), ((x0 + x1) / 2, q * 7.59, H / 2), "trim", bevel=0)
        for i, y in enumerate((-4.9, 0, 4.9)):
            shop_front(m, y - 2.3, y + 2.3, cloth, signs[i % 2], x1)
        m.box((x1 - x0 + 0.7, 16, 0.34), ((x0 + x1) / 2, 0, H + 0.1), "trim", bevel=0)
        for f in (1, 2, 3):
            for y in (-4.8, 4.8):
                balcony(m, x1, y, f * FLOOR + 0.1, 2.3, 0.8, "dark")
        if STYLES[style]["shape"] == "flat":
            flat(m, 12, 16, 8.4, 0, H + 0.2, 0.9, "tiles", "trim")
            on_roof(m, 11, 14, 8.4, 0, H + 0.3, 3, style)
        else:
            roof(m, style, 15.9, 12, 8.4, 0, H + 0.2, 4.4, "wall0", 90)
            if STYLES[style]["shape"] == "gable":
                for y in (-4.8, 0, 4.8):
                    dormer(m, 12.4, y, H + 1.4)
                for y in (-7.2, 7.2):
                    chimney(m, 8.4, y, H + 3.6, 2.4)
    elif v == 1:  # a low and a high neighbour with flat roofs
        for y0, y1, floors, c in ((-7.2, 0, 5, "facade0"), (0, 7.2, 3, "facade2")):
            H = floors * FLOOR
            m.box((x1 - x0, y1 - y0, H), ((x0 + x1) / 2, (y0 + y1) / 2, H / 2), c, bevel=0)
            edge = -7.6 if y0 < 0 else 7.6
            m.box((x1 - x0, 0.8, H), ((x0 + x1) / 2, edge, H / 2), "wall0" if y0 < 0 else "wall2", bevel=0)
            shop_front(m, y0 + (0.2 if y0 == 0 else -0.6), y1 - (0.2 if y1 == 0 else -0.6), cloth, signs[0 if y0 else 1], x1)
            mid = (y0 + y1) / 2 + (-0.4 if y0 < 0 else 0.4)
            flat(m, x1 - x0, 8.0, (x0 + x1) / 2, mid, H, 0.8, "tar", "trim")
            for f in range(1, floors):
                balcony(m, x1, mid, f * FLOOR + 0.1, 4.6, 1.2, "glass")
            on_roof(m, 10.5, 6.6, (x0 + x1) / 2, mid, H + 0.1, floors, style, 0.72)
        if style in ("western", "oriental", "tropical"):  # tables of a café
            for i in range(3):
                with m.at(17.0 - 0.9, -6.0 + i * 2.2, 0.1):
                    m.cyl(0.45, 0.06, (0, 0, 0.8), "white", seg=8)
    else:  # three narrow houses of different height
        for i, (y0, y1, floors, c) in enumerate(((-7.2, -2.4, 4, "old0"), (-2.4, 2.4, 3, "old1"), (2.4, 7.2, 4, "old2"))):
            H = floors * FLOOR
            y, w = (y0 + y1) / 2, y1 - y0
            m.box((x1 - x0 - (0.3 if i == 1 else 0), w, H), ((x0 + x1) / 2, y, H / 2), c, bevel=0)
            if i != 1:
                m.box((x1 - x0, 0.8, H), ((x0 + x1) / 2, 7.6 if i else -7.6, H / 2), "wall0" if i == 0 else "wall2", bevel=0)
            shop_front(m, y0 + 0.15, y1 - 0.15, cloth, signs[i % 2], x1 - (0.15 if i == 1 else 0), i != 1)
            yy, ww = (y + (0 if i == 1 else 0.4 * (1 if i else -1))), w + (0 if i == 1 else 0.8)
            if STYLES[style]["shape"] == "flat":
                flat(m, x1 - x0, ww, (x0 + x1) / 2, yy, H, 0.9, "tiles", "trim")
                m.cyl(0.6, 1.3, (5.0, yy, H + 0.8), "white", seg=10)
                ac(m, 9.0, yy, H + 0.1)
            else:
                roof(m, style, x1 - x0, ww - 0.1, (x0 + x1) / 2, yy, H, 3.6, ("wall0", "wall1", "wall2")[i], 0)
                chimney(m, 5.4, yy, H + 2.6, 2.0)
    back_yard(m, style, r, -15.8, 2.2)


# ---------------------------------------------------------------- blocks of flats
@styled("city_apartment", versions=3)
def apartment(m, n):
    style, s, v = colours(m, n)
    r = random.Random(v * 11 + 5)
    m.box((31.8, 31.8, 0.24), (0, 0, 0), "lawn", bevel=0)
    rail = {"western": "glass", "eastern": "wall1", "desert": "wall1", "oriental": "white", "tropical": "white"}[style]
    if v == 0:  # long block of eight floors
        x0, x1, H = 0.0, 12.0, 8 * FLOOR
        m.box((12, 28.8, H), (6, 0, H / 2), "flat0", bevel=0)
        m.box((12.2, 29.0, 0.7), (6, 0, 0.35), "concrete2", bevel=0)
        for f in range(1, 8):
            for y in (-9.6, 0, 9.6):
                balcony(m, x1, y, f * FLOOR + 0.1, 4.6, 1.4, rail if (f + int(y)) % 5 else "wall2")
        for y in (-7.2, 7.2):  # stairs behind, entrances in front
            m.box((2.4, 4.8, H + 2.6), (-1.2, y, (H + 2.6) / 2), "wall1", bevel=0)
            for f in range(8):
                m.box((0.12, 1.6, 1.5), (-2.42, y, f * FLOOR + 2.0), "window", bevel=0)
            m.box((0.3, 2.6, 2.6), (x1 + 0.02, y * 0.66, 1.35), "window", bevel=0)
            m.box((2.4, 3.8, 0.2), (x1 + 1.1, y * 0.66, 2.9), "trim", bevel=0)
            m.box((4.0, 2.0, 0.06), (x1 + 2.0, y * 0.66, 0.15), "path", bevel=0)
        flat(m, 12, 28.8, 6, 0, H, 0.9, "tar", "trim")
        on_roof(m, 11, 20, 6, 4, H + 0.1, 2, style)
        ac(m, 8.4, -11, H + 0.1, 1.2)
        if style == "oriental":
            curved(m, 8, 6, 5, -7, H + 0.6, 2.2, 90)
        parking(m, -8.6, 0, 0.13, 10, -90, 5.4, 2.7, 3 + v, 0.6)
        m.box((3.0, 31.6, 0.06), (-13.9, 0, 0.13), "asphalt", bevel=0)
    elif v == 1:  # old block around a courtyard, five floors
        H = 5 * FLOOR
        m.box((12, 28.8, H), (8.4, 0, H / 2), "old0", bevel=0)
        m.box((16.8, 12, H), (-6.0, 8.4, H / 2), "old1", bevel=0)
        for i in range(4):
            shop_front(m, -13.6 + i * 7.0, -7.6 + i * 7.0, ("box_red", "box_green", "box_blue_plain", "hazard")[i], ("navy", "hazard", "copper", "warhead")[i], 14.4, i % 2 == 0)
        for f in (1, 2, 3, 4):
            for y in (-12, -4.8, 4.8, 12):
                balcony(m, 14.4, y, f * FLOOR + 0.1, 2.3, 0.9, "dark")
        m.box((12.5, 29.4, 0.4), (8.4, 0, H + 0.1), "trim", bevel=0)
        m.box((17.0, 12.5, 0.4), (-6.2, 8.4, H + 0.1), "trim", bevel=0)
        if STYLES[style]["shape"] == "flat":
            flat(m, 12.2, 29, 8.4, 0, H + 0.3, 0.9, "tiles", "trim")
            flat(m, 16.8, 12.2, -6.0, 8.4, H + 0.3, 0.9, "tiles", "trim")
            on_roof(m, 11, 20, 8.4, -3, H + 0.4, 5, style)
            on_roof(m, 14, 10, -6, 8.4, H + 0.4, 6, style)
        else:
            roof(m, style, 28.8, 12, 8.4, 0, H + 0.3, 4.6, "wall0", 90)
            roof(m, style, 22.0, 12, -3.4, 8.4, H + 0.28, 4.5, "wall1", 0)
            if STYLES[style]["shape"] == "gable":
                for i in range(5):
                    dormer(m, 12.4, -11.6 + i * 5.8, H + 1.6)
                for y in (-12.4, -4, 5):
                    chimney(m, 8.4, y, H + 3.8, 2.6)
        m.box((14.4, 1.6, 0.06), (-5.6, -2.0, 0.15), "path", bevel=0)
        m.box((5.0, 5.0, 0.12), (-8.6, -9.0, 0.12), "sandbag", bevel=0)
        for k in (-1, 1):  # swing and slide
            m.box((0.1, 0.1, 2.3), (-8.6 + k * 1.3, -10.2, 1.3), "paint_red", bevel=0)
        m.box((2.8, 0.1, 0.1), (-8.6, -10.2, 2.4), "paint_red", bevel=0)
        m.box((3.0, 0.8, 0.1), (-8.4, -7.8, 1.2), "box_blue_plain", bevel=0, rot=(0, 32, 0))
        parking(m, -3.2, -13.0, 0.13, 6, 180, 5.0, 2.6, 4, 0.7)
    else:  # two towers of ten floors on a common base
        m.box((14.4, 28.8, FLOOR), (4.8, 0, FLOOR / 2), "trim", bevel=0)
        for i in range(4):
            shop_front(m, -13.8 + i * 7.0, -7.6 + i * 7.0, ("box_blue_plain", "box_red", "hazard", "box_green")[i], ("warhead", "navy", "copper", "navy")[i], 12.0, False)
        flat(m, 14.4, 28.8, 4.8, 0, FLOOR, 0.6, "roof_gravel", "trim")
        for t in (-1, 1):
            H = (10 if t > 0 else 9) * FLOOR
            m.box((12, 12, H), (3.6, t * 8.4, H / 2), "flat0" if t > 0 else "flat2", bevel=0)
            for f in range(2, int(H / FLOOR)):
                balcony(m, 9.6, t * 12.0, f * FLOOR + 0.1, 4.6, 1.3, rail)
                balcony(m, 9.6, t * 4.8, f * FLOOR + 0.1, 4.6, 1.3, rail)
            flat(m, 12, 12, 3.6, t * 8.4, H, 0.9, "tar", "trim")
            on_roof(m, 10, 10, 3.6, t * 8.4, H + 0.1, 4 + t, style, 0.9)
            if style == "oriental":
                curved(m, 5, 4, 1.8, t * 8.4, H + 2.7, 1.4, 90)
        parking(m, -8.0, 0, 0.13, 10, -90, 5.4, 2.7, 9, 0.7)
        m.box((3.0, 31.6, 0.06), (-13.3, 0, 0.13), "asphalt", bevel=0)
    for y in (-14.6, 14.6):
        lamp_post(m, 15.0, y, 0.1, 5, 180)


# ---------------------------------------------------------------- offices
def lobby(m, x, y, w=8.0, h=3.6):
    """Glazed entrance hall with a wide canopy on posts."""
    m.box((0.5, w, h), (x + 0.1, y, h / 2 + 0.1), "window", bevel=0)
    for i in range(6):
        m.box((0.6, 0.1, h), (x + 0.1, y - w / 2 + w * i / 5, h / 2 + 0.1), "steel", bevel=0)
    m.box((4.4, w + 2.0, 0.34), (x + 2.2, y, h + 0.3), "trim", bevel=0)
    for s in (-1, 1):
        m.cyl(0.16, h + 0.1, (x + 3.8, y + s * w / 2, h / 2 + 0.1), "steel", seg=8)


def planters(m, x, y0, y1, n):
    for i in range(n):
        y = y0 + (y1 - y0) * i / max(1, n - 1)
        m.box((1.5, 2.6, 0.7), (x, y, 0.45), "concrete", bevel=0.04)
        m.box((1.2, 2.3, 0.7), (x, y, 0.95), "hedge", bevel=0.12)


@styled("city_office", versions=3)
def office(m, n):
    style, s, v = colours(m, n)
    m.box((31.8, 31.8, 0.24), (0, 0, 0), "path", bevel=0)
    if v == 0:  # stone and long windows
        H = 11 * FLOOR
        m.box((19.2, 24.0, H - FLOOR), (-2.4, 0, FLOOR + (H - FLOOR) / 2), "ribbon1", bevel=0)
        m.box((17.6, 22.4, FLOOR), (-2.4, 0, FLOOR / 2), "window", bevel=0)
        for i in range(6):
            m.box((0.7, 0.7, FLOOR), (6.7, -11.6 + i * 4.64, FLOOR / 2), "trim", bevel=0)
            m.box((0.34, 0.5, H - FLOOR), (7.3, -11.6 + i * 4.64, FLOOR + (H - FLOOR) / 2), "trim", bevel=0)
        for y in (-11.75, 11.75):
            for x in (-11.0, -2.4, 6.2):
                m.box((2.3, 0.8, H), (x, y, H / 2), "trim", bevel=0)
        flat(m, 19.4, 24.2, -2.4, 0, H, 1.1)
        m.box((8, 14, 2.6), (-4.4, 0, H + 1.3), "sheet", bevel=0)
        for i in range(3):
            m.cyl(1.3, 0.5, (-4.4, -4.4 + i * 4.4, H + 2.8), "dark", seg=14)
        on_roof(m, 16, 18, -2.4, 0, H + 0.1, 8, style)
        lobby(m, 7.0, 0)
        m.box((0.14, 7.0, 1.3), (7.55, 0, H - 1.2), "lamp", bevel=0)
    elif v == 1:  # slab of glass with a tower of stairs
        H = 12 * FLOOR
        m.box((12, 24, H), (1.2, 0, H / 2), "glasswall", bevel=0)
        m.box((4.8, 9.6, H + 5), (-7.2, 0, (H + 5) / 2), "concrete", bevel=0)
        m.box((4.9, 1.2, H - 4), (-7.2, 0, H / 2), "window", bevel=0)
        for f in (0, 4, 8, 12):
            m.box((12.5, 24.5, 0.5), (1.2, 0, max(0.3, f * FLOOR)), "trim", bevel=0)
        flat(m, 12.4, 24.4, 1.2, 0, H + 0.2, 1.2)
        ac(m, 3.6, -7, H + 0.3, 1.7)
        ac(m, 3.6, 7, H + 0.3, 1.7)
        m.box((5, 8, 2.4), (0, 0, H + 1.4), "sheet_dark", bevel=0)
        m.box((7.2, 12, 2 * FLOOR), (10.8 - 1.2, -8.4 + 2.4, FLOOR), "glassbands", bevel=0)
        flat(m, 7.4, 12.2, 9.6, -6, 2 * FLOOR, 0.6)
        solar(m, 9.6, -6, 2 * FLOOR + 0.1, 2, 2, 0, 0.9)
        lobby(m, 7.2, 6.2, 6.0)
        parking(m, -13, 0, 0.13, 11, -90, 5.0, 2.6, 6, 0.7)
    else:  # stepped block with roof gardens
        steps = ((-12, 12, -12, 12, 0, 4, "old2"), (-9.6, 7.2, -9.6, 9.6, 4, 8, "old2"), (-7.2, 4.8, -7.2, 7.2, 8, 12, "old2"))
        for x0, x1, y0, y1, f0, f1, c in steps:
            m.box((x1 - x0, y1 - y0, (f1 - f0) * FLOOR), ((x0 + x1) / 2, (y0 + y1) / 2, (f0 + f1) / 2 * FLOOR), c, bevel=0)
            flat(m, x1 - x0 + 0.3, y1 - y0 + 0.3, (x0 + x1) / 2, (y0 + y1) / 2, f1 * FLOOR, 0.9, "tar" if f1 == 12 else "path")
        for z, a, b in ((4 * FLOOR, 9.8, 9.0), (8 * FLOOR, 6.2, 7.0)):
            for i in range(4):
                m.box((1.3, 2.4, 1.2), (a, -b + i * b * 2 / 3, z + 0.65), "hedge", bevel=0.1)
        on_roof(m, 10, 12, -1.2, 0, 12 * FLOOR + 0.1, 3, style)
        lobby(m, 12.0, 0, 7.0)
        for y in (-8.6, 8.6):
            shop_front(m, y - 3.2, y + 3.2, "navy", "navy", 12.0, False)
        if style in ("western", "eastern"):
            m.cyl(0.12, 7, (-1.2, 0, 12 * FLOOR + 6), "steel", seg=6, r2=0.03)
    planters(m, 13.8, -13.4, -8.4, 2)
    planters(m, 13.8, 8.4, 13.4, 2)
    for i in range(3):
        flagpole(m, 14.6, -2.4 + i * 2.4, 0.1, 9)


# ---------------------------------------------------------------- high-rises
def podium(m, style, r):
    """Two floors with shops around the foot of a high-rise."""
    m.box((31.8, 31.8, 0.24), (0, 0, 0), "path", bevel=0)
    m.box((28.8, 28.8, 2 * FLOOR), (0, 0, FLOOR), "glassbands", bevel=0)
    m.box((29.4, 29.4, 0.5), (0, 0, FLOOR + 0.1), "trim", bevel=0)
    flat(m, 29.2, 29.2, 0, 0, 2 * FLOOR, 1.0, "path")
    for s, t in ((14.4, 0), (14.4, 180)):
        with m.at(0, 0, 0, t):
            for i in range(4):
                m.box((0.2, 5.0, 0.7), (s + 0.12, -10.6 + i * 7.1, 3.0), ("hazard", "navy", "copper", "warhead")[i], bevel=0)
    for i in range(4):
        m.box((1.4, 3.0, 1.1), (12.6, -11.2 + i * 7.4, 2 * FLOOR + 0.6), "hedge", bevel=0.12)
        m.box((1.4, 3.0, 1.1), (-12.6, -11.2 + i * 7.4, 2 * FLOOR + 0.6), "hedge", bevel=0.12)
    lobby(m, 14.4, 0, 6.4)


def crown(m, x, y, z, w, d, mast=12.0):
    """Technical floor, cranes for the window cleaners, mast with lights."""
    m.box((w, d, 3.4), (x, y, z + 1.7), "sheet_dark", bevel=0)
    m.box((w + 0.5, d + 0.5, 0.3), (x, y, z + 3.4), "trim", bevel=0)
    for i in range(3):
        m.cyl(min(w, d) * 0.12, 0.6, (x - w * 0.28 + i * w * 0.28, y - d * 0.2, z + 3.8), "dark", seg=12)
    m.box((3.0, 0.5, 0.5), (x + w * 0.42, y + d * 0.3, z + 4.2), "hazard", bevel=0)
    if mast:
        lattice(m, x, y + d * 0.2, z + 3.4, mast * 0.5, 1.2, 0.7, "steel", 3, 0.12)
        m.cyl(0.14, mast * 0.5, (x, y + d * 0.2, z + 3.4 + mast * 0.75), "white", seg=6, r2=0.05)
        m.mark("beacon", (x, y + d * 0.2, z + 3.6 + mast))


@styled("city_tower", versions=3)
def tower(m, n):
    style, s, v = colours(m, n)
    r = random.Random(v + 3)
    podium(m, style, r)
    base = 2 * FLOOR
    if v == 0 and style in ("western", "eastern"):  # glass with rounded corners
        H = 25 * FLOOR
        m.plan(rounded(21.6, 21.6, 4.0, 5), H, (0, 0, base), "glasswall", bevel=0)
        for f in (8, 16):
            m.plan(grow(rounded(21.6, 21.6, 4.0, 5), 0.25), 2.6, (0, 0, base + f * FLOOR), "trim", bevel=0)
        m.plan(grow(rounded(21.6, 21.6, 4.0, 5), 0.15), 1.6, (0, 0, base + H), "trim", bevel=0)
        m.plan(rounded(20.8, 20.8, 3.8, 5), 0.1, (0, 0, base + H + 0.9), "roof_gravel", bevel=0)
        crown(m, 0, 0, base + H + 1.0, 12, 12)
    elif v == 0 and style == "desert":  # like a sail
        H = 27 * FLOOR
        arc = [(9.6 - 0.074 * y * y, y) for y in [-11.4 + 22.8 * i / 12 for i in range(13)]]
        back = [(-7.2 + 0.022 * y * y, y) for y in (10.4, 5, 0, -5, -10.4)]
        m.plan(arc + back, H, (0, 0, base), "glasswall", bevel=0, top=0.62, shift=(-3.0, 0))
        for f in (6, 12, 18, 24):
            k = 1 - 0.38 * f / 27
            m.plan([(x * k * 1.03, y * k * 1.03) for x, y in arc + back], 0.8, (-3.0 * f / 27, 0, base + f * FLOOR), "trim", bevel=0)
        m.plan([(x * 0.62 * 1.04, y * 0.62 * 1.04) for x, y in arc + back], 1.6, (-3.0, 0, base + H - 0.2), "trim", bevel=0)
        m.plan([(x * 0.62 * 0.95, y * 0.62 * 0.95) for x, y in arc + back], 0.1, (-3.0, 0, base + H + 1.35), "path", bevel=0)
        m.box((4, 6, 2.6), (-2.6, 0, base + H + 2.6), "sheet_dark", bevel=0)
        ac(m, 0.4, 3.4, base + H + 1.4, 1.3)
        m.box((1.0, 1.0, H + 16), (-6.6, 0, base + (H + 16) / 2 - 1), "trim", bevel=0)
        m.mark("beacon", (-6.6, 0, base + H + 15.4))
    elif v == 0 and style == "oriental":  # five tiers with curved roofs
        w, z = 21.6, base
        for i in range(5):
            h = 5 * FLOOR
            m.box((w, w, h), (0, 0, z + h / 2), "facade0" if i % 2 else "glasswall", bevel=0)
            for sx in (-1, 1):
                for sy in (-1, 1):
                    m.box((1.0, 1.0, h), (sx * w / 2, sy * w / 2, z + h / 2), "trim", bevel=0)
            z += h
            slopes(m, [[(-w / 2 - 1.6, -w / 2 - 1.6, 0), (w / 2 + 1.6, -w / 2 - 1.6, 0), (w / 2 - 1.2, -w / 2 + 1.2, 1.7), (-w / 2 + 1.2, -w / 2 + 1.2, 1.7)]], "tiles", 0, 0, z)
            for t in (90, 180, 270):
                slopes(m, [[(-w / 2 - 1.6, -w / 2 - 1.6, 0), (w / 2 + 1.6, -w / 2 - 1.6, 0), (w / 2 - 1.2, -w / 2 + 1.2, 1.7), (-w / 2 + 1.2, -w / 2 + 1.2, 1.7)]], "tiles", 0, 0, z, t)
            m.box((w - 2.4, w - 2.4, 1.6), (0, 0, z + 0.8), "trim", bevel=0)
            z += FLOOR * 0.0
            w -= 2.4
        curved(m, w + 1, w + 1, 0, 0, z + 1.4, 5.0, 0, 1.4)
        m.cyl(0.25, 9, (0, 0, z + 10), "gold", seg=8, r2=0.05)
        m.mark("beacon", (0, 0, z + 14.6))
    elif v == 0:  # round, white balconies on every floor
        ring = [(math.cos(a) * 10.4, math.sin(a) * 10.4) for a in [i * math.tau / 20 for i in range(20)]]
        H = 25 * FLOOR
        m.plan(ring, H, (0, 0, base), "glasswall", bevel=0)
        for f in range(1, 26):
            k = 1.10 + 0.05 * math.sin(f * 0.55)
            m.plan([(x * k, y * k) for x, y in ring], 0.9, (0, 0, base + f * FLOOR - 0.15), "white", bevel=0)
        m.plan([(x * 0.9, y * 0.9) for x, y in ring], 0.15, (0, 0, base + H + 0.8), "path", bevel=0)
        m.cyl(3.4, 0.25, (3.0, 0, base + H + 0.95), "pool", seg=18)
        crown(m, -4.2, 0, base + H + 0.8, 6, 9, 9)
    elif v == 1:  # stone tower that becomes slimmer in steps
        z = base
        for w, floors in ((24.0, 9), (19.2, 9), (14.4, 6)):
            h = floors * FLOOR
            m.box((w, w, h), (0, 0, z + h / 2), "old1" if style != "tropical" else "facade3", bevel=0)
            k = round(w / 4.8)
            for i in range(k + 1):
                q = -w / 2 + i * w / k
                for t in range(4):
                    with m.at(0, 0, 0, t * 90):
                        m.box((0.44, 0.7, h + 0.8), (w / 2 + 0.1, q if 0 < i < k else q * 0.985, z + h / 2 + 0.4), "trim", bevel=0)
            flat(m, w + 0.3, w + 0.3, 0, 0, z + h, 1.0, "tar")
            z += h
        if style == "desert":
            m.ball(5.4, (0, 0, z + 0.4), "copper", seg=20, half=True)
            m.cyl(0.2, 7, (0, 0, z + 8.6), "gold", seg=6, r2=0.04)
        elif style == "oriental":
            curved(m, 12, 12, 0, 0, z + 0.8, 5.2, 0, 1.6)
        else:
            m.box((9.6, 9.6, 6.4), (0, 0, z + 3.2), "facade1", bevel=0)
            m.box((10.0, 10.0, 0.6), (0, 0, z + 6.6), "trim", bevel=0)
            m.cyl(4.6, 7.5, (0, 0, z + 10.6), "copper" if style == "western" else "tiles", seg=8, r2=0.5)
            m.cyl(0.18, 9, (0, 0, z + 18.2), "gold", seg=6, r2=0.04)
            m.mark("beacon", (0, 0, z + 22.8))
    else:  # two slabs of different height side by side
        a, b = 27 * FLOOR, 21 * FLOOR
        m.box((9.6, 14.4, a), (-4.8, -4.8, base + a / 2), "glassfins", bevel=0)
        m.box((9.6, 14.4, b), (4.8, 4.8, base + b / 2), "glassbands", bevel=0)
        m.box((3.0, 6.0, a + 2), (-0.2, 5.0 - 9.8, base + a / 2 + 1), "concrete", bevel=0)
        for x, y, h in ((-4.8, -4.8, a), (4.8, 4.8, b)):
            flat(m, 9.9, 14.7, x, y, base + h, 1.6)
            m.box((5, 8, 2.8), (x, y, base + h + 1.4), "sheet_dark", bevel=0)
            ac(m, x + 3, y + 5.2, base + h + 0.1, 1.4)
        m.cyl(0.16, 11, (-4.8, -6, base + a + 8), "white", seg=6, r2=0.05)
        m.mark("beacon", (-4.8, -6, base + a + 13.6))


# ---------------------------------------------------------------- public buildings
@styled("city_school")
def school(m, n):
    style, s, v = colours(m, n)
    paint("court", 0.46, 0.17, 0.12, kit.ASPHALT, 0, 0.9)
    paint("court2", 0.12, 0.27, 0.20, kit.ASPHALT, 0, 0.9)
    m.box((31.8, 31.8, 0.24), (0, 0, 0), "lawn", bevel=0)
    H = 3 * FLOOR
    m.box((9.6, 28.8, H), (-9.6, 0, H / 2), "flat1" if style != "western" else "flat0", bevel=0)
    m.box((14.4, 9.6, 2 * FLOOR), (2.4, 9.6, FLOOR), "flat3", bevel=0)
    if STYLES[style]["shape"] == "flat":
        flat(m, 9.8, 29, -9.6, 0, H, 0.9, "tiles", "trim")
        flat(m, 14.6, 9.8, 2.4, 9.6, 2 * FLOOR, 0.9, "tiles", "trim")
        on_roof(m, 9, 20, -9.6, 0, H + 0.1, 3, style)
    else:
        roof(m, style, 28.8, 9.6, -9.6, 0, H + 0.1, 3.6, "wall1", 90)
        roof(m, style, 17.0, 9.6, 1.4, 9.6, 2 * FLOOR + 0.1, 3.2, "wall3", 0)
    # clock over the entrance
    m.box((3.2, 4.0, H + 3.4), (-5.2, 0, (H + 3.4) / 2), "trim", bevel=0)
    m.cyl(1.05, 0.1, (-3.56, 0, H + 1.9), "white", "x", seg=20)
    m.box((0.06, 0.1, 0.8), (-3.48, 0, H + 2.2), "dark", bevel=0)
    m.box((0.06, 0.6, 0.1), (-3.48, 0.25, H + 1.9), "dark", bevel=0)
    hip(m, 4.0, 3.2, -5.2, 0, H + 3.4, 2.0, 90, 0.4)
    m.box((0.24, 2.6, 2.7), (-3.56, 0, 1.5), "window", bevel=0)
    m.box((2.6, 4.4, 0.2), (-2.4, 0, 3.0), "trim", bevel=0)
    m.box((11.6, 2.4, 0.06), (2.6, 0, 0.15), "path", bevel=0)
    m.box((8.0, 14.0, 0.06), (-0.4, -8.6, 0.14), "asphalt", bevel=0)
    # sports ground
    m.box((9.4, 15.4, 0.08), (10.6, -7.6, 0.14), "court2", bevel=0)
    m.box((8.0, 14.0, 0.10), (10.6, -7.6, 0.14), "court", bevel=0)
    for q in (-14.6, -7.6, -0.6):
        m.box((8.0, 0.1, 0.12), (10.6, q, 0.14), "line", bevel=0)
    for q in (6.6, 14.6):
        m.box((0.1, 14.0, 0.12), (q, -7.6, 0.14), "line", bevel=0)
    m.cyl(1.8, 0.11, (10.6, -7.6, 0.14), "line", seg=24)
    m.cyl(1.68, 0.12, (10.6, -7.6, 0.14), "court", seg=24)
    for q, t in ((-14.4, 1), (-0.8, -1)):
        m.cyl(0.08, 3.2, (10.6, q, 1.7), "steel", seg=6)
        m.box((1.8, 0.08, 1.1), (10.6, q + t * 0.5, 3.4), "white", bevel=0)
    for i in range(6):
        m.box((0.05, 1.4, 0.8), (4.0 + i * 0.6, 3.0, 0.5), "steel", bevel=0)
    m.box((4.0, 2.2, 0.08), (5.5, 3.0, 2.1), "sheet_blue", bevel=0)
    flagpole(m, 1.6, 2.4, 0.1, 9)


@styled("city_hospital")
def hospital(m, n):
    style, s, v = colours(m, n)
    paint("cross", 0.03, 0.42, 0.20, kit.PLAIN, 0, 0.5, 0.45)
    paint("ward", 0.78, 0.79, 0.78, kit.RIBBON, 0, 0.75)
    paint("ward2", 0.74, 0.74, 0.71, kit.FACADE, 0, 0.8)
    m.box((31.8, 31.8, 0.24), (0, 0, 0), "asphalt", bevel=0)
    m.box((9.0, 31.4, 0.27), (-11.2, 0, 0), "lawn", bevel=0)
    H = 7 * FLOOR
    m.box((12, 28.8, H), (-6.0, 0, H / 2), "ward", bevel=0)
    for y in (-14.5, 0, 14.5):
        m.box((12.3, 1.3, H + 1.0), (-6.0, y, (H + 1) / 2), "plaster_white", bevel=0)
    flat(m, 12.2, 29, -6, 0, H, 1.0)
    m.box((9.6, 19.2, 3 * FLOOR), (4.8, 4.8, 1.5 * FLOOR), "ward2", bevel=0)
    flat(m, 9.8, 19.4, 4.8, 4.8, 3 * FLOOR, 0.9)
    helipad(m, 4.8, 7.6, 3 * FLOOR + 0.55, 4.6)
    m.box((8.6, 9.4, 0.4), (4.8, 7.6, 3 * FLOOR + 0.35), "concrete", bevel=0)
    m.box((4, 6, 2.8), (-6, 5, H + 1.5), "sheet", bevel=0)
    for i in range(3):
        ac(m, -6 + (i - 1) * 3.4, -7, H + 0.1, 1.5)
    solar(m, -6, -11.4, H + 0.1, 2, 1, 0, 0.8)
    for x, y, t in ((0.1, -9.0, 0), (-6.0, -15.2, -90), (-6.0, 15.2, 90)):
        with m.at(x, y, H - 3.6, t):
            m.box((0.2, 3.6, 1.1), (0.1, 0, 0), "cross", bevel=0)
            m.box((0.2, 1.1, 3.6), (0.1, 0, 0), "cross", bevel=0)
    # covered bay for ambulances
    m.box((8.4, 8.4, 0.4), (5.4, -9.6, 4.0), "trim", bevel=0)
    m.box((0.2, 8.0, 0.8), (9.7, -9.6, 4.0), "warhead", bevel=0)
    for q in (-13.2, -6.0):
        m.cyl(0.2, 3.8, (9.0, q, 2.0), "white", seg=8)
    m.box((0.3, 6.4, 2.8), (0.06, -9.6, 1.6), "window", bevel=0)
    for y in (-11.4, -8.0):
        with m.at(6.6, y, 0.14):
            m.box((5.4, 2.1, 1.9), (0, 0, 1.45), "paint_white", bevel=0.08)
            m.box((5.5, 2.14, 0.34), (0, 0, 1.2), "warhead", bevel=0)
            m.box((1.0, 1.8, 0.8), (2.4, 0, 1.8), "window", bevel=0.04)
            m.box((0.3, 1.2, 0.2), (1.3, 0, 2.5), "box_blue_plain", bevel=0)
            for q in (-1.7, 1.7):
                m.cyl(0.4, 0.26, (q, 0.95, 0.4), "rubber", "y", seg=10, mirror=True)
    lobby(m, 9.6, 6.0, 7.0)
    parking(m, 13.4, -9.6, 0.13, 4, 90, 4.6, 2.6, 2, 0.7)
    hedge(m, 15.4, -1.0, 15.4, 15.2, 0.1, 0.8, 0.8, 4)


def columns(m, x, y0, y1, n, z, h, r=0.5, color="trim"):
    for i in range(n):
        y = y0 + (y1 - y0) * i / (n - 1)
        m.cyl(r, h, (x, y, z + h / 2), color, seg=12, r2=r * 0.86)
        m.box((r * 2.5, r * 2.5, 0.35), (x, y, z + 0.17), color, bevel=0)
        m.box((r * 2.6, r * 2.6, 0.4), (x, y, z + h - 0.2), color, bevel=0)


def dome(m, r, x, y, z, color="copper", drum=1.2, spire=True, ribs=0):
    m.cyl(r * 1.03, drum, (x, y, z + drum / 2), "trim", seg=24)
    for a in range(12):
        with m.at(x, y, z, a * 30):
            m.box((0.1, r * 0.24, drum * 0.62), (r * 1.03, 0, drum * 0.5), "window", bevel=0)
    m.ball(r, (x, y, z + drum), color, scale=(1, 1, 1.08), seg=24, half=True)
    if spire:
        m.cyl(r * 0.16, r * 0.42, (x, y, z + drum + r * 1.2), "trim", seg=10)
        m.cyl(r * 0.05, r * 0.7, (x, y, z + drum + r * 1.7), "gold", seg=8, r2=0.02)


@styled("city_landmark")
def landmark(m, n):
    """Town hall or temple, the pride of every city."""
    style, s, v = colours(m, n)
    paint("stone", *s["walls"][1], kit.PLASTER, 0, 0.85)
    m.box((31.8, 31.8, 0.24), (0, 0, 0), "path", bevel=0)
    for i in range(5):
        m.box((28.4 - i * 0.8, 28.4 - i * 0.8, 0.22), (0, 0, 0.2 + i * 0.2), "concrete", bevel=0)
    z = 1.1
    if style in ("western", "eastern"):
        m.box((18, 24, 11), (-2.4, 0, z + 5.5), "stone", bevel=0)
        for f, h in ((2.6, 2.6), (7.6, 2.8)):
            for side, at, L, k in (("N", (-2.4, 12.0), 16, 5), ("S", (-2.4, -12.0), 16, 5), ("W", (-11.4, 0), 22, 7)):
                with m.at(at[0], at[1], z, FACE[side]):
                    for i in range(k):
                        q = -L / 2 + L * (i + 0.5) / k
                        window(m, q, f, 1.4, h)
        m.box((18.6, 24.6, 0.8), (-2.4, 0, z + 11.2), "trim", bevel=0)
        m.box((18.4, 24.4, 0.5), (-2.4, 0, z + 5.2), "trim", bevel=0)
        columns(m, 10.4, -7.5, 7.5, 6, z, 9.0, 0.62)
        m.box((4.6, 18.4, 1.3), (8.8, 0, z + 9.6), "trim", bevel=0)
        m.prism([(-9.2, 0), (9.2, 0), (0, 3.2)], 4.6, (8.8, 0, z + 10.2), "trim", bevel=0, rot=(0, 0, 90))
        for q in (-5, 0, 5):
            m.box((0.24, 2.0, 4.4), (6.64, q, z + 2.3), "wood", bevel=0)
        flat(m, 18.4, 24.4, -2.4, 0, z + 11.5, 1.0, "tar")
        if style == "western":
            m.box((8, 8, 2.4), (-2.4, 0, z + 12.6), "stone", bevel=0)
            columns(m, 1.0, -2.8, 2.8, 4, z + 13.8, 4.0, 0.3)
            dome(m, 4.6, -2.4, 0, z + 13.8, "copper", 5.0)
        else:
            dome(m, 4.4, -2.4, 0, z + 12.0, "gold", 5.0)
            for sx in (-1, 1):
                for sy in (-1, 1):
                    dome(m, 2.0, -2.4 + sx * 6.6, sy * 8.6, z + 12.0, "copper", 3.4)
    elif style == "desert":
        m.box((20, 20, 10), (-1.6, 0, z + 5), "stone", bevel=0)
        for side in "ENWS":
            at = {"E": (8.4, 0), "W": (-11.6, 0), "N": (-1.6, 10), "S": (-1.6, -10)}[side]
            with m.at(at[0], at[1], z, FACE[side]):
                for i in range(5):
                    q = -7.6 + i * 3.8
                    m.box((0.24, 1.8, 4.6), (0.02, q, 3.0), "window", bevel=0)
                    m.cyl(0.9, 0.24, (0.02, q, 5.3), "window", "x", seg=16)
                    m.box((0.4, 0.5, 7.4), (0.08, q + 1.9, 3.7), "trim", bevel=0)
                m.box((0.5, 20.2, 0.7), (0.08, 0, 8.2), "trim", bevel=0)
        m.box((1.2, 6.0, 9.0), (8.6, 0, z + 4.5), "trim", bevel=0)
        m.box((1.3, 3.0, 5.0), (8.7, 0, z + 2.5), "wood", bevel=0)
        m.cyl(1.5, 1.3, (8.7, 0, z + 5.0), "wood", "x", seg=18)
        flat(m, 20.2, 20.2, -1.6, 0, z + 10, 1.0, "tiles", "trim")
        dome(m, 6.4, -1.6, 0, z + 10.2, "wall3", 3.0)
        for sx in (-1, 1):
            for sy in (-1, 1):
                x, y = -1.6 + sx * 11.4, sy * 11.6
                m.cyl(1.25, 17, (x, y, z + 8.5), "stone", seg=12, r2=1.05)
                m.cyl(1.75, 0.5, (x, y, z + 17.2), "trim", seg=12)
                m.cyl(0.85, 5, (x, y, z + 19.8), "stone", seg=12)
                m.cyl(1.25, 0.4, (x, y, z + 22.4), "trim", seg=12)
                m.ball(1.05, (x, y, z + 22.8), "copper", seg=12, scale=(1, 1, 1.4))
                m.cyl(0.08, 1.6, (x, y, z + 24.8), "gold", seg=6, r2=0.02)
    elif style == "oriental":
        paint("pillar", 0.42, 0.08, 0.05, kit.PLAIN, 0, 0.5)
        base = z
        for w, h in ((21, 5.4), (16, 4.4), (11.5, 4.0)):
            m.box((w - 3, w - 3, h), (0, 0, base + h / 2), "wall0", bevel=0)
            k = max(4, round(w / 3.4))
            for t in range(4):
                with m.at(0, 0, 0, t * 90):
                    for i in range(k):
                        q = -w / 2 + 0.6 + (w - 1.2) * i / (k - 1)
                        m.cyl(0.32, h, (w / 2 - 0.5, q, base + h / 2), "pillar", seg=8)
                    for i in range(k - 1):
                        q = -w / 2 + 0.6 + (w - 1.2) * (i + 0.5) / (k - 1)
                        m.box((0.16, 1.7, h * 0.62), (w / 2 - 1.46, q, base + h * 0.45), "window" if i % 2 else "wood", bevel=0)
                    m.box((0.4, w - 0.6, 0.6), (w / 2 - 0.5, 0, base + h - 0.4), "gold", bevel=0)
            curved(m, w, w, 0, 0, base + h, 3.0 if w > 12 else 4.6, 0, 1.9)
            base += h + (2.4 if w > 12 else 4.6)
        m.cyl(0.22, 4.5, (0, 0, base + 1.9), "gold", seg=8, r2=0.05)
        for y in (-5, 5):
            m.box((1.4, 1.4, 1.0), (13.0, y, 0.7), "concrete", bevel=0.05)
            m.box((0.9, 0.9, 1.6), (13.0, y, 2.0), "concrete2", bevel=0.2)
    else:
        m.box((22, 14, 9), (-3.0, 0, z + 4.5), "wall0", bevel=0)
        for side, sy in (("N", 7.0), ("S", -7.0)):
            with m.at(-3.0, sy, z, FACE[side]):
                for i in range(6):
                    q = -9 + i * 3.6
                    window(m, q, 4.6, 1.3, 3.6)
                    m.box((0.9, 0.7, 7.6), (0.3, q + 1.8, 3.8), "trim", bevel=0)
        gable(m, 22, 14, -3.0, 0, z + 9, 6.0, "wall0", 0, 0.7)
        for sy in (-1, 1):
            m.box((6.2, 5.4, 19), (9.2, sy * 5.2, z + 9.5), "wall3", bevel=0)
            for h in (6.2, 12.4, 18.8):
                m.box((6.6, 5.8, 0.5), (9.2, sy * 5.2, z + h), "trim", bevel=0)
            with m.at(12.3, sy * 5.2, z):
                window(m, 0, 9.6, 1.5, 3.0)
                window(m, 0, 15.8, 1.5, 3.2)
            hip(m, 6.2, 5.4, 9.2, sy * 5.2, z + 19, 5.5, 0, 0.4)
            m.cyl(0.08, 2.2, (9.2, sy * 5.2, z + 25.6), "gold", seg=6)
        m.box((0.6, 5.2, 12), (11.6, 0, z + 6), "wall0", bevel=0)
        m.cyl(1.5, 0.3, (11.9, 0, z + 9.0), "glass", "x", seg=20)
        m.box((0.3, 2.6, 4.4), (11.95, 0, z + 2.2), "wood", bevel=0)
    for y in (-13.4, 13.4):
        flagpole(m, 14.2, y, 0.1, 10)
        lamp_post(m, 14.4, y * 0.55, 0.1, 4.6, 180)


@model("route_strait", "route_canal", "route_port", "route_pass", "route_pipeline", "route_bridge", longest=3)
def route(m, n):
    """Set piece that shows what kind of trade route is being fought over."""
    kind = n[6:]
    if kind == "strait":  # lighthouse with its keeper's house and a traffic radar
        m.plan(
            [(4.6, 1.2), (3.4, 3.7), (0.4, 4.5), (-3.2, 3.9), (-4.7, 1.0), (-4.2, -2.9), (-1.2, -4.5), (2.8, -4.0)],
            0.7,
            (0, 0, -0.1),
            "slab_dark",
            bevel=0.12,
            top=0.93,
        )
        m.cyl(2.3, 0.9, (0.9, 0, 1.0), "slab", seg=28, bevel=0.06)
        for i in range(8):
            z0 = 1.45 + i * 1.62
            r = lambda z: 1.72 - (z - 1.45) * 0.052
            m.cyl(r(z0), 1.62, (0.9, 0, z0 + 0.81), "tank_white" if i % 4 != 2 else "band_red", seg=28, r2=r(z0 + 1.62))
        for i, a in enumerate((10, 100, 190, 280, 10)):
            z = 3.2 + i * 2.3
            c, q = math.cos(math.radians(a)), math.sin(math.radians(a))
            m.box((0.10, 0.46, 0.80), (0.9 + c * (1.70 - (z - 1.45) * 0.052), q * (1.70 - (z - 1.45) * 0.052), z), "window", bevel=0, rot=(0, 0, a))
        m.box((0.12, 0.9, 1.9), (2.62, 0, 2.4), "sheet_dark", bevel=0.02)
        m.cyl(1.75, 0.22, (0.9, 0, 14.5), "slab", seg=28, bevel=0.03)
        for i in range(14):
            a = i * math.tau / 14
            m.box((0.05, 0.05, 0.85), (0.9 + math.cos(a) * 1.66, math.sin(a) * 1.66, 15.0), "steel", bevel=0)
            for h in (0, 0.4):
                m.box(
                    (0.75, 0.035, 0.035),
                    (0.9 + math.cos(a + 0.224) * 1.62, math.sin(a + 0.224) * 1.62, 15.0 + h),
                    "steel",
                    bevel=0,
                    rot=(0, 0, math.degrees(a + 0.224) + 90),
                )
        m.cyl(0.92, 0.5, (0.9, 0, 14.86), "band_red", seg=20)
        m.cyl(0.82, 1.35, (0.9, 0, 15.75), "glass", seg=16)
        m.cyl(0.34, 1.0, (0.9, 0, 15.75), "lamp", seg=12)
        for i in range(8):
            m.box((0.05, 0.05, 1.4), (0.9 + math.cos(i * math.tau / 8) * 0.84, math.sin(i * math.tau / 8) * 0.84, 15.75), "band_red", bevel=0)
        m.cyl(1.02, 0.62, (0.9, 0, 16.72), "band_red", seg=20, r2=0.16)
        m.ball(0.18, (0.9, 0, 17.1), "band_red", seg=10)
        m.cyl(0.03, 1.4, (0.9, 0, 17.8), "chrome", seg=6)
        with m.at(-2.4, -0.4, 0.55, 90):
            shed(m, 4.6, 2.9, 2.2, 0, 0, 0, "tank_white", "brick_red", lights=0, vents=1)
        lattice(m, -2.5, 3.0, 0.6, 5.6, 1.0, 0.6, "steel", 4, 0.07)
        with m.part("spinner", (-2.5, 3.0, 6.4)):
            m.cyl(0.12, 0.4, (-2.5, 3.0, 6.4), "steel", seg=8)
            m.box((0.22, 2.3, 0.34), (-2.5, 3.0, 6.7), "tank_white", bevel=0.04)
        m.mark("beacon", (0.9, 0, 15.8))
        m.mark("flag", (0.9, 0, 18.4))
    elif kind == "port":  # container crane over a stack of boxes
        m.box((9.2, 9.2, 0.4), (0, 0, 0.1), "apron", bevel=0.05)
        for y in (-3.4, 3.4):
            m.box((9.0, 0.14, 0.06), (0, y, 0.33), "steel", bevel=0)
        for x in (-2.3, 2.3):
            for y in (-3.4, 3.4):
                m.box((0.55, 0.55, 9.2), (x, y, 5.2), "band_red", bevel=0.04)
                m.box((1.5, 0.5, 0.5), (x, y, 0.62), "steel", bevel=0.05)
                for q in (-0.45, 0.45):
                    m.cyl(0.24, 0.3, (x + q, y, 0.46), "dark", "y", seg=12)
            m.box((0.45, 7.3, 0.6), (x, 0, 9.7), "band_red", bevel=0.04)
            m.box((0.30, 7.6, 0.30), (x, 0, 5.0), "band_red", bevel=0.03)
            m.box((0.26, 5.0, 0.26), (x, 0, 7.4), "band_red", bevel=0.03, rot=(40, 0, 0))
        for y in (-3.4, 3.4):
            m.box((4.6, 0.45, 0.55), (0, y, 9.7), "band_red", bevel=0.04)
            m.box((4.6, 0.3, 0.3), (0, y, 3.2), "band_red", bevel=0.03)
        for x in (-1.0, 1.0):
            m.box((0.34, 17.5, 0.55), (x, 3.2, 10.4), "band_red", bevel=0.03)
            for i in range(9):
                m.box((0.10, 1.9, 0.10), (x, -4.6 + i * 1.75, 10.95), "steel", bevel=0, rot=(28 if i % 2 else -28, 0, 0))
        for i in range(7):
            m.box((2.1, 0.16, 0.16), (0, -5.0 + i * 2.4, 10.4), "band_red", bevel=0)
        for x in (-1.0, 1.0):
            m.box((0.22, 0.22, 4.4), (x, 1.2, 12.6), "band_red", bevel=0.02, rot=(0, -x * 13, 0))
        for e, q in ((11.2, 1), (-5.0, -1)):
            L = math.hypot(e - 1.2, 4.0)
            for x in (-0.8, 0.8):
                m.cyl(0.055, L, (x, (e + 1.2) / 2, 12.6), "steel", seg=6, rot=(-math.degrees(math.atan2(e - 1.2, -4.0)), 0, 0))
        m.box((2.2, 2.6, 1.7), (0, -3.6, 11.4), "sheet_white", bevel=0.05)
        m.box((1.3, 1.5, 1.2), (0, 6.2, 9.5), "sheet_white", bevel=0.05)
        m.box((1.1, 0.05, 0.7), (0, 6.98, 9.5), "glass", bevel=0)
        m.box((1.9, 1.3, 0.3), (0, 4.4, 10.0), "hull_dark", bevel=0.03)
        for x in (-0.7, 0.7):
            for y in (-0.3, 0.3):
                m.cyl(0.03, 4.6, (x, 4.4 + y, 7.6), "dark", seg=4)
        container(m, 0, 4.4, 2.9, "box_green", 0, 4.6)
        for x, y, z, c in ((-0.3, -1.6, 0.3, "box_red"), (0.2, -1.6, 2.7, "box_grey"), (0, 1.1, 0.3, "box_orange")):
            container(m, x, y, z, c, 0, 4.4)
        m.mark("beacon", (0, 1.2, 14.9))
        m.mark("light", (0, 8.6, 10.0))
        m.mark("light", (0, -5.2, 10.0))
        flagpole(m, 4.2, -4.2, 0.3, 7)
    elif kind == "canal":  # lock with two leaves, control tower and a walkway
        for s in (-1, 1):
            m.box((8.6, 1.9, 5.2), (0, s * 3.6, 1.0), "slab", bevel=0.08)
            m.box((8.7, 0.5, 0.25), (0, s * 2.85, 3.68), "slab", bevel=0.03)
            for i in range(5):
                m.box((0.16, 0.06, 4.2), (-3.4 + i * 1.7, s * 2.63, 1.3), "dark", bevel=0)
            for i in range(9):
                m.box((0.05, 0.05, 0.9), (-4.0 + i * 1.0, s * 2.75, 4.2), "band_yellow", bevel=0)
            for h in (0, 0.42):
                m.box((8.0, 0.04, 0.04), (0, s * 2.75, 4.2 + h), "band_yellow", bevel=0)
            for x in (-3.4, 3.2):
                m.cyl(0.20, 0.5, (x, s * 3.7, 3.85), "dark", seg=12, bevel=0.03)
            with m.at(0.5, s * 2.6, 0, -s * 72):
                m.box((3.0, 0.5, 4.4), (1.35, 0, 1.5), "gunmetal", bevel=0.03)
                for i in range(5):
                    for q in (-1, 1):
                        m.box((3.0, 0.16, 0.22), (1.35, q * 0.30, -0.2 + i * 0.95), "steel", bevel=0.02)
                m.box((3.0, 0.7, 0.08), (1.35, 0, 3.78), "steel", bevel=0)
                for i in range(4):
                    m.box((0.04, 0.04, 0.8), (0.2 + i * 0.75, 0.3, 4.2), "band_yellow", bevel=0)
                m.box((2.7, 0.04, 0.04), (1.35, 0.3, 4.6), "band_yellow", bevel=0)
            m.box((1.6, 0.3, 0.3), (-0.5, s * 3.3, 4.0), "band_yellow", bevel=0.03, rot=(0, 0, s * 24))
            m.box((0.9, 0.9, 0.7), (-1.4, s * 3.7, 4.0), "hull_dark", bevel=0.05)
        m.box((2.3, 1.7, 3.6), (2.6, 3.7, 5.4), "tank_white", bevel=0.05)
        m.box((2.9, 2.3, 1.5), (2.6, 3.7, 7.9), "glass", bevel=0.03)
        m.box((3.2, 2.6, 0.28), (2.6, 3.7, 8.75), "slab", bevel=0.04)
        m.box((3.0, 2.4, 0.20), (2.6, 3.7, 7.2), "slab", bevel=0.03)
        for a in (-1, 0, 1):
            for b in (-1, 1):
                m.box((0.08, 0.08, 1.5), (2.6 + a * 1.42, 3.7 + b * 1.12, 7.9), "tank_white", bevel=0)
        m.box((0.05, 0.7, 1.6), (1.43, 3.7, 4.5), "sheet_dark", bevel=0)
        for s in (-1, 1):
            m.cyl(0.09, 2.6, (-3.6, s * 3.0, 4.9), "steel", seg=8)
            m.box((0.3, 0.4, 1.0), (-3.6, s * 3.0, 6.3), "dark", bevel=0.04)
            m.cyl(0.12, 0.05, (-3.77, s * 3.0, 6.55), "red_lamp", "x", seg=10)
            m.cyl(0.12, 0.05, (-3.77, s * 3.0, 6.12), "green_lamp", "x", seg=10)
        flagpole(m, 2.6, 3.7, 8.8, 4)
        m.mark("beacon", (1.4, 3.0, 9.1))
        m.mark("light", (-3.7, 3.0, 6.3))
        m.mark("light", (-3.7, -3.0, 6.3))
    elif kind == "pipeline":  # pumping station
        m.box((9.4, 9.4, 0.24), (0, 0, 0.08), "gravel", bevel=0.03)
        m.box((7.2, 5.0, 0.14), (0, -0.6, 0.22), "slab", bevel=0.03)
        for y in (-2.2, -0.7, 0.8):
            m.cyl(0.42, 9.8, (0, y, 1.25), "tank_white" if y < 0 else "band_yellow", "x", seg=18)
            for x in (-2.6, 0, 2.6):
                for q in (-0.12, 0.12):
                    m.cyl(0.58, 0.16, (x + q, y, 1.25), "steel", "x", seg=18)
            for x in (-3.8, -1.3, 1.3, 3.8):
                m.box((0.3, 0.9, 0.9), (x, y, 0.62), "slab", bevel=0.03)
            for x in (-2.6, 2.6):
                m.box((0.6, 0.6, 0.5), (x, y, 1.85), "hull_dark", bevel=0.05)
                m.cyl(0.09, 0.7, (x, y, 2.35), "steel", seg=8)
                m.cyl(0.40, 0.07, (x, y, 2.72), "band_red", seg=18)
                m.cyl(0.30, 0.075, (x, y, 2.72), "dark", seg=18)
        for y in (-2.2, -0.7, 0.8):
            m.cyl(0.30, 1.7, (0, y, 2.0), "tank_white", seg=14)
        m.cyl(0.34, 3.9, (0, -0.7, 2.85), "tank_white", "y", seg=14)
        shed(m, 5.4, 2.6, 2.5, -1.2, 3.0, 0.2, "sheet_white", "sheet_dark", lights=2, vents=2)
        tank_v(m, 3.4, 3.0, 0.2, 1.05, 3.4)
        lattice(m, 3.7, -3.7, 0.2, 9.0, 1.1, 0.5, "steel", 6, 0.07)
        m.cyl(0.12, 10.2, (3.7, -3.7, 5.3), "gunmetal", seg=10)
        m.cyl(0.22, 0.7, (3.7, -3.7, 10.6), "burnt", seg=10)
        m.mark("flare", (3.7, -3.7, 10.95))
        flagpole(m, -4.1, -4.0, 0.2, 6)
        m.mark("beacon", (3.4, 3.0, 4.4))
        m.mark("light", (0, 4.4, 2.9))
        for x, y, L, a in ((0, -4.6, 9.2, 0), (0, 4.6, 9.2, 0), (-4.6, 0, 9.2, 90), (4.6, 0, 9.2, 90)):
            for i in range(3):
                m.box((L, 0.03, 0.03), (x, y, 0.5 + i * 0.45), "steel", bevel=0, rot=(0, 0, a))
            for i in range(6):
                m.box((0.07, 0.07, 1.7), (x + (0 if a else -L / 2 + i * L / 5), y + (-L / 2 + i * L / 5 if a else 0), 0.9), "steel", bevel=0)
    else:
        # a gate over the road; its posts reach down to the bed of a river
        y = 7.4
        steel = kind == "bridge"
        for s in (-1, 1):
            m.box((2.6, 2.2, 13.2), (0, s * y, -6.4), "slab", bevel=0.10)
            if steel:
                for q in (-0.9, 0.9):
                    m.box((0.42, 0.42, 7.6), (q, s * y, 4.0), "gunmetal", bevel=0.03)
                for i in range(4):
                    m.box((0.16, 0.16, 2.4), (0, s * y, 1.2 + i * 1.7), "gunmetal", bevel=0, rot=(0, 50 if i % 2 else -50, 0))
                for i in range(5):
                    m.box((2.0, 0.3, 0.16), (0, s * y, 0.5 + i * 1.7), "gunmetal", bevel=0)
            else:
                m.box((2.2, 1.9, 6.6), (0, s * y, 3.5), "slab_tan", bevel=0.06)
                m.box((2.6, 2.3, 0.3), (0, s * y, 6.9), "slab", bevel=0.04)
                for q in (-1, 1):
                    m.box((0.06, 0.9, 0.8), (q * 1.12, s * y, 4.9), "window", bevel=0)
                m.box((0.07, 0.9, 1.9), (1.12, s * y, 1.25), "sheet_dark", bevel=0)
            with m.at(2.6, s * (y - 1.0), 0.1, 0):
                m.box((1.5, 1.2, 2.2), (0, s * 0.8, 1.1), "sheet_white", bevel=0.05)
                m.box((1.54, 1.24, 0.8), (0, s * 0.8, 1.55), "glass", bevel=0)
                m.box((1.8, 1.5, 0.12), (0, s * 0.8, 2.26), "hull_dark", bevel=0.02)
            m.box((0.35, 0.35, 1.0), (4.2, s * (y - 1.4), 0.55), "band_yellow", bevel=0.04)
            m.box((0.09, 4.9, 0.14), (4.2, s * (y - 3.8), 1.02), "tank_white", bevel=0)
            for i in range(5):
                m.box((0.10, 0.5, 0.15), (4.2, s * (y - 1.9 - i * 1.0), 1.02), "band_red", bevel=0)
            for i in range(1):
                m.box((1.6, 0.55, 0.8), (-3.0, s * (y - 0.6), 0.4), "slab", bevel=0.10)
        for q in (-0.9, 0.9):
            for h in (6.9, 7.9):
                m.box((0.26, 15.4, 0.26), (q, 0, h), "gunmetal", bevel=0.02)
            for i in range(10):
                m.box((0.12, 1.75, 0.12), (q, -6.6 + i * 1.47, 7.4), "gunmetal", bevel=0, rot=(36 if i % 2 else -36, 0, 0))
        for i in range(8):
            m.box((1.9, 0.12, 0.12), (0, -7 + i * 2.0, 7.95), "gunmetal", bevel=0)
        for q in (-1, 1):
            m.box((0.14, 3.2, 1.3), (1.08, q * 3.0, 7.4), "box_green" if steel else "hull_dark", bevel=0.03)
        for q in (-1, 1):
            for i in range(2):
                m.box((0.02, 2.2, 0.14), (1.16, q * 3.0, 7.6 - i * 0.4), "line", bevel=0)
        for q in range(7):
            m.box((0.3, 0.5, 0.16), (1.0, q * 1.5 - 4.5, 6.72), "lamp", bevel=0)
        flagpole(m, 0, y, 8.0, 4)
        m.mark("beacon", (0, -y, 8.3))
        m.mark("light", (1.2, 3.0, 6.6))
        m.mark("light", (1.2, -3.0, 6.6))
