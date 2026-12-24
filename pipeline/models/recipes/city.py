"""
City buildings in five regional styles: western, eastern, desert, oriental, tropical.
File names are <building>_<style>, for example city_house_desert. Walls painted with a FACADE or GLASS
paint get their windows from the model shader, so they stay cheap and light up at night.
"""

import math
import kit
from kit import model, paint
from recipe_buildings import ac, container, flagpole, lattice, parapet, shed, windows, tank_v

FACADE, GLASS = 0.25, 0.75
STYLES = {
    # wall colours, trim, roof colour, flat roof?
    "western": dict(
        walls=[(0.62, 0.36, 0.27), (0.80, 0.74, 0.62), (0.72, 0.70, 0.66), (0.55, 0.47, 0.40)],
        trim=(0.88, 0.86, 0.80),
        roof=(0.36, 0.17, 0.13),
        flat=False,
        glass=(0.30, 0.42, 0.50),
    ),
    "eastern": dict(
        walls=[(0.66, 0.66, 0.62), (0.72, 0.62, 0.48), (0.56, 0.60, 0.62), (0.74, 0.70, 0.58)],
        trim=(0.82, 0.82, 0.80),
        roof=(0.20, 0.33, 0.30),
        flat=False,
        glass=(0.28, 0.36, 0.42),
    ),
    "desert": dict(
        walls=[(0.80, 0.68, 0.50), (0.86, 0.80, 0.70), (0.74, 0.58, 0.42), (0.88, 0.84, 0.76)],
        trim=(0.92, 0.88, 0.80),
        roof=(0.70, 0.58, 0.43),
        flat=True,
        glass=(0.30, 0.44, 0.46),
    ),
    "oriental": dict(
        walls=[(0.84, 0.82, 0.77), (0.70, 0.70, 0.68), (0.78, 0.68, 0.56), (0.60, 0.58, 0.56)],
        trim=(0.52, 0.13, 0.10),
        roof=(0.19, 0.21, 0.23),
        flat=False,
        glass=(0.26, 0.40, 0.46),
    ),
    "tropical": dict(
        walls=[(0.86, 0.72, 0.44), (0.52, 0.72, 0.70), (0.86, 0.60, 0.50), (0.80, 0.82, 0.74)],
        trim=(0.94, 0.94, 0.90),
        roof=(0.42, 0.24, 0.16),
        flat=False,
        glass=(0.28, 0.46, 0.50),
    ),
}


def colours(m, name):
    """Registers wall0..3, facade0..3, trim, roof and glasswall for the style in the model name."""
    style = name.rsplit("_", 1)[1]
    s = STYLES[style]
    for i, w in enumerate(s["walls"]):
        paint(f"wall{i}", *w, kit.PLAIN, 0, 0.85)
        paint(f"facade{i}", *w, FACADE, 0, 0.85)
    paint("trim", *s["trim"], kit.PLAIN, 0, 0.8)
    paint("roof", *s["roof"], kit.PLAIN, 0.05, 0.75)
    paint("glasswall", *s["glass"], GLASS, 0.55, 0.16)
    paint("lawn", 0.22, 0.34, 0.13, kit.PLAIN, 0, 0.95)
    paint("paving", 0.60, 0.57, 0.52, kit.PLAIN, 0, 0.9)
    return style, s


def styled(*names, longest=None):
    """Registers one recipe for all five styles."""

    def wrap(fn):
        return model(*[f"{n}_{s}" for n in names for s in STYLES], longest=longest)(fn)

    return wrap


def gable(m, L, W, h, x, y, z, color="roof", over=0.4, axis="x"):
    """Pitched roof with the ridge along the axis."""
    m.prism(
        [(-W / 2 - over, -0.05), (W / 2 + over, -0.05), (0.12, h), (-0.12, h)],
        L + over * 1.6,
        (x, y, z),
        color,
        bevel=0.03,
        rot=(0, 0, 90 if axis == "x" else 0),
    )


def hip(m, L, W, h, x, y, z, color="roof", over=0.5):
    m.box((L + over * 2, W + over * 2, h), (x, y, z + h / 2), color, bevel=0.04, top=(max(0.05, 1 - 1.5 * h / L), 0.1))


def eaves(m, L, W, h, x, y, z, color="roof"):
    """Curved roof with raised corners."""
    a, b = L / 2 + 0.9, W / 2 + 0.9
    import bmesh

    def build():
        bm = bmesh.new()
        n = 4
        rows = []
        for k in range(5):
            t = k / 4
            sx, sy = a * (1 - t * 0.62), b * (1 - t * 0.92)
            zz = h * (t**1.5)
            ring = []
            for (x0, y0), (x1, y1) in (((-sx, -sy), (sx, -sy)), ((sx, -sy), (sx, sy)), ((sx, sy), (-sx, sy)), ((-sx, sy), (-sx, -sy))):
                for i in range(n):
                    u = i / n
                    lift = (1 - t) ** 2 * 0.55 * abs(2 * u - 1) ** 3
                    ring.append(bm.verts.new((x0 + (x1 - x0) * u, y0 + (y1 - y0) * u, zz + lift)))
            rows.append(ring)
        c = len(rows[0])
        for p, q in zip(rows, rows[1:]):
            for i in range(c):
                bm.faces.new((p[i], p[(i + 1) % c], q[(i + 1) % c], q[i]))
        bm.faces.new(rows[-1])
        bm.faces.new(rows[0][::-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm

    m._emit(build, (x, y, z), (0, 0, 0), color)
    m.box((L * 0.42, 0.28, 0.3), (x, y, z + h + 0.1), "trim", bevel=0.05)


def dome(m, r, x, y, z, color="copper", drum=1.2, spire=True):
    m.cyl(r * 1.02, drum, (x, y, z + drum / 2), "trim", seg=24)
    for a in range(10):
        m.box(
            (0.05, r * 0.2, drum * 0.6),
            (x + math.cos(a * math.tau / 10) * r * 1.02, y + math.sin(a * math.tau / 10) * r * 1.02, z + drum / 2),
            "window",
            bevel=0,
            rot=(0, 0, a * 36),
        )
    m.ball(r, (x, y, z + drum), color, scale=(1, 1, 0.95), seg=24, half=True)
    if spire:
        m.cyl(0.12, 1.8, (x, y, z + drum + r + 0.6), "gold", seg=8, r2=0.02)
        m.ball(0.2, (x, y, z + drum + r + 0.2), "gold", seg=8)


def roof_for(m, style, s, L, W, x, y, z, big=False):
    if style == "desert":
        parapet(m, L + 0.1, W + 0.1, x, y, z, "wall1", 0.7)
        m.cyl(0.55, 1.1, (x - L * 0.25, y + W * 0.2, z + 0.9), "white", seg=12)
        m.box((0.9, 0.9, 0.3), (x - L * 0.25, y + W * 0.2, z + 0.2), "steel", bevel=0.02)
    elif style == "oriental":
        eaves(m, L, W, 1.9 if not big else 2.8, x, y, z)
    elif style == "tropical":
        hip(m, L, W, 1.6 if not big else 2.4, x, y, z, over=0.8)
    else:
        gable(m, L, W, 2.0 if not big else 2.8, x, y, z)


@styled("city_house", longest=4)
def house(m, n):
    style, s = colours(m, n)
    k = m.jitter.randrange(4)
    m.box((7.6, 7.6, 0.16), (0, 0, 0.02), "lawn", bevel=0)
    m.box((3.4, 1.2, 0.18), (2.1, 0.3, 0.03), "paving", bevel=0)
    L, W, H = 5.0, 5.4, 4.6
    m.box((L, W, H), (-0.6, 0.2, H / 2), f"wall{k}", bevel=0.05)
    m.box((L + 0.1, W + 0.1, 0.3), (-0.6, 0.2, 0.15), "trim", bevel=0.02)
    m.box((L + 0.08, W + 0.08, 0.16), (-0.6, 0.2, 2.4), "trim", bevel=0.02)
    for y in (-1.5, 1.8):
        windows(m, y - 0.01, y + 0.01, 1.92, 3.5, 1, axis="y")
        windows(m, y - 0.01, y + 0.01, -3.12, 3.5, 1, axis="y")
    windows(m, -1.71, -1.7, 1.92, 1.4, 1, 1.3, 1.1, axis="y")
    windows(m, -2.8, 1.6, 2.92, 1.4, 2)
    windows(m, -2.8, 1.6, 2.92, 3.5, 2)
    windows(m, -2.8, 1.6, -2.52, 1.4, 2)
    windows(m, -2.8, 1.6, -2.52, 3.5, 2)
    m.box((0.1, 1.0, 2.0), (1.93, 0.6, 1.0), "wood", bevel=0.02)
    m.box((0.9, 1.7, 0.12), (2.3, 0.6, 2.2), "roof", bevel=0.02)
    roof_for(m, style, s, L, W, -0.6, 0.2, H)
    if style in ("western", "eastern"):
        m.box((0.6, 0.6, 1.8), (-1.8, 1.5, H + 1.6), "brick", bevel=0.03)
        m.mark("smoke", (-1.8, 1.5, H + 2.6))
    if style == "tropical":
        m.box((1.8, 5.4, 0.1), (2.6, 0.2, 2.5), "roof", bevel=0.02, rot=(0, 6, 0))
        for y in (-2.2, 2.6):
            m.cyl(0.07, 2.4, (3.3, y, 1.2), "trim", seg=6)
    for i in range(6):
        if i not in (2, 3):
            m.box((0.08, 0.9, 0.8), (3.6, -3.2 + i * 1.25, 0.45), "wood" if style != "desert" else "wall1", bevel=0.01)
    m.ball(0.7, (-3.2, -3.1, 0.5), "leaf", seg=8, scale=(1, 1, 0.8))
    m.ball(0.5, (2.8, 3.1, 0.4), "leaf", seg=8)


@styled("city_shop", longest=4)
def shop(m, n):
    style, s = colours(m, n)
    k = m.jitter.randrange(4)
    m.box((7.8, 7.8, 0.16), (0, 0, 0.02), "paving", bevel=0)
    H = 4.6
    m.box((6.2, 6.6, H), (-0.5, 0, H / 2), f"wall{k}", bevel=0.05)
    m.box((0.1, 5.8, 2.0), (2.62, 0, 1.25), "glass", bevel=0)
    for i in range(5):
        m.box((0.14, 0.1, 2.0), (2.63, -2.9 + i * 1.45, 1.25), "trim", bevel=0)
    c = ("hazard", "navy", "copper", "warhead")[k]
    for i in range(8):
        m.box((1.3, 0.74, 0.06), (3.15, -2.6 + i * 0.745, 2.55), c if i % 2 else "white", bevel=0, rot=(0, 16, 0))
    m.box((0.16, 4.6, 0.8), (2.66, 0, 3.4), c, bevel=0.03)
    m.box((0.04, 3.6, 0.34), (2.76, 0, 3.4), "lamp", bevel=0)
    windows(m, -2.8, 1.8, 3.32, 3.3, 3)
    windows(m, -2.8, 1.8, -3.32, 3.3, 3)
    parapet(m, 6.3, 6.7, -0.5, 0, H, "trim", 0.5)
    ac(m, -1.6, 1.4, H, 0.8)
    ac(m, -1.6, -1.2, H, 0.8)
    m.crate((0.7, 0.7, 0.5), (3.2, 2.9, 0.35), "wood")
    if style == "oriental":
        eaves(m, 3.0, 4.6, 1.2, -0.4, 0, H + 0.4)


@styled("city_apartment", longest=6)
def apartment(m, n):
    style, s = colours(m, n)
    k = m.jitter.randrange(4)
    m.box((11.6, 11.6, 0.16), (0, 0, 0.02), "paving", bevel=0)
    m.box((3.0, 10.6, 0.2), (4.1, 0, 0.04), "lawn", bevel=0)
    L, W, H = 7.0, 10.0, 19.2 if style != "desert" else 16.0
    m.box((L, W, H), (-1.6, 0, H / 2), f"facade{k}", bevel=0.05)
    m.box((L + 0.16, W + 0.16, 1.0), (-1.6, 0, 0.5), "trim", bevel=0.03)
    for f in range(1, int(H / 3.2)):
        z = f * 3.2
        for y in (-3.3, 0, 3.3):
            m.box((1.2, 2.3, 0.14), (2.4, y, z + 0.1), "trim", bevel=0.02)
            m.box((0.06, 2.3, 0.75), (2.98, y, z + 0.5), "glass" if style == "western" else f"wall{(k + 1) % 4}", bevel=0.01)
    parapet(m, L + 0.1, W + 0.1, -1.6, 0, H, "trim", 0.6)
    m.box((2.4, 3.0, 2.2), (-2.4, 0, H + 1.1), f"wall{k}", bevel=0.05)
    ac(m, -3.6, 3.2, H)
    ac(m, -0.6, -3.2, H)
    m.cyl(0.7, 1.6, (-0.2, 3.4, H + 1.2), "steel" if style != "desert" else "white", seg=12)
    m.box((0.1, 1.8, 2.3), (1.92, 0, 1.2), "glass", bevel=0)
    m.box((1.6, 2.8, 0.16), (2.6, 0, 2.6), "trim", bevel=0.02)
    if style in ("oriental",):
        eaves(m, L * 0.6, W * 0.5, 1.8, -1.6, 0, H + 2.1)
    if style == "eastern":
        gable(m, W, L, 2.2, -1.6, 0, H, axis="y")
    for y in (-4.2, 4.2):
        m.ball(0.8, (4.4, y, 0.7), "leaf", seg=8)


@styled("city_office", longest=6)
def office(m, n):
    style, s = colours(m, n)
    k = m.jitter.randrange(4)
    m.box((11.6, 11.6, 0.16), (0, 0, 0.02), "paving", bevel=0)
    H = 25.0
    m.box((9.4, 9.4, 4.4), (0, 0, 2.2), "trim", bevel=0.06)
    m.box((0.1, 7.0, 2.8), (4.7, 0, 1.7), "glass", bevel=0)
    m.box((8.4, 8.4, H - 4.4), (0, 0, 4.4 + (H - 4.4) / 2), "glasswall" if k % 2 else f"facade{k}", bevel=0.06)
    for sx in (-1, 1):
        m.box((0.5, 0.5, H - 4), (sx * 4.1, 4.1, 4.4 + (H - 4) / 2), "trim", bevel=0.04, mirror=True)
    m.box((8.8, 8.8, 0.7), (0, 0, H + 0.2), "trim", bevel=0.05)
    m.box((3.6, 5.2, 2.2), (-1, 0, H + 1.5), f"wall{k}", bevel=0.05)
    ac(m, 2.4, 2.2, H + 0.5, 1.2)
    ac(m, 2.4, -2.2, H + 0.5, 1.2)
    m.antenna((-2.4, 1.8, H + 2.5), 4.0)
    m.box((2.0, 5.0, 0.18), (5.2, 0, 3.4), "trim", bevel=0.03)
    m.box((0.06, 3.4, 1.0), (4.26, 0, H - 1.6), "lamp", bevel=0)


@styled("city_tower", longest=8)
def tower(m, n):
    style, s = colours(m, n)
    m.box((11.6, 11.6, 0.16), (0, 0, 0.02), "paving", bevel=0)
    m.box((10.6, 10.6, 5.0), (0, 0, 2.5), "trim", bevel=0.08)
    m.box((10.64, 8.4, 3.2), (0, 0, 1.9), "glass", bevel=0)
    m.box((8.4, 10.64, 3.2), (0, 0, 1.9), "glass", bevel=0)
    if style in ("western", "tropical"):
        m.box((8.4, 8.4, 26), (0, 0, 18), "glasswall", bevel=0.08)
        m.box((6.8, 6.8, 12), (0, 0, 37), "glasswall", bevel=0.08)
        for sx in (-1, 1):
            m.box((0.36, 0.36, 26), (sx * 4.2, 4.2, 18), "trim", bevel=0.03, mirror=True)
        m.box((7.1, 7.1, 0.6), (0, 0, 43.2), "trim", bevel=0.05)
        m.box((3.4, 3.4, 2.4), (0, 0, 44.6), "grey", bevel=0.05)
        m.cyl(0.16, 8, (0, 0, 49.5), "steel", seg=8, r2=0.04)
        m.ball(0.16, (0, 0, 53.6), "red_lamp", seg=8)
    elif style == "eastern":
        m.box((8.6, 8.6, 24), (0, 0, 17), "facade0", bevel=0.08)
        m.box((6.4, 6.4, 8), (0, 0, 33), "facade3", bevel=0.08)
        m.box((4.2, 4.2, 5), (0, 0, 39.5), "facade3", bevel=0.06)
        m.cyl(1.6, 5, (0, 0, 44.4), "roof", seg=8, r2=0.1)
        m.ball(0.4, (0, 0, 47), "gold", seg=8)
        for sx in (-1, 1):
            m.box((1.4, 1.4, 2.6), (sx * 3.4, 3.4, 30.2), "trim", bevel=0.05, mirror=True, top=(0.3, 0.3))
    elif style == "desert":
        m.loft(
            [(5, 4.3, 4.3, 0, 3.0), (20, 3.7, 3.7, 0, 3.0), (34, 2.8, 2.8, 0, 2.6), (43, 1.7, 1.7, 0, 2.2), (46, 0.5, 0.5, 0, 2)],
            "glasswall",
            axis="z",
            seg=24,
            smooth=True,
        )
        for r0, z in ((4.05, 14), (3.5, 24), (2.7, 35)):
            m.cyl(r0, 0.4, (0, 0, z), "trim", seg=28)
        m.cyl(0.14, 7, (0, 0, 49), "gold", seg=8, r2=0.03)
    else:
        for i in range(5):
            w = 8.6 - i * 0.9
            m.box((w, w, 6.6), (0, 0, 8.4 + i * 7.2), "facade0" if i % 2 else "glasswall", bevel=0.06)
            m.box((w + 1.1, w + 1.1, 0.5), (0, 0, 11.95 + i * 7.2), "roof", bevel=0.05, top=(0.9, 0.9))
            m.box((w + 0.5, w + 0.5, 0.24), (0, 0, 11.6 + i * 7.2), "trim", bevel=0.02)
        eaves(m, 3.6, 3.6, 2.4, 0, 0, 41.2)
        m.cyl(0.14, 5, (0, 0, 46), "gold", seg=8, r2=0.03)
    ac(m, 4.0, 4.0, 5.0)
    ac(m, -4.0, -4.0, 5.0)


@styled("city_school", longest=5)
def school(m, n):
    style, s = colours(m, n)
    m.box((15.6, 15.6, 0.16), (0, 0, 0.02), "paving", bevel=0)
    m.box((6.6, 9.0, 0.18), (3.6, -2.4, 0.03), "copper", bevel=0)
    m.box((6.0, 0.1, 0.19), (3.6, -2.4, 0.035), "line", bevel=0)
    m.cyl(1.2, 0.19, (3.6, -2.4, 0.036), "line", seg=20)
    m.cyl(1.08, 0.192, (3.6, -2.4, 0.037), "copper", seg=20)
    m.box((5.0, 14.0, 6.6), (-4.6, 0, 3.3), "facade1", bevel=0.06)
    m.box((7.6, 4.4, 5.2), (2.0, 4.8, 2.6), "facade3", bevel=0.06)
    m.box((5.2, 14.2, 0.5), (-4.6, 0, 0.25), "trim", bevel=0.02)
    if style in ("desert",):
        parapet(m, 5.1, 14.1, -4.6, 0, 6.6, "trim")
        parapet(m, 7.7, 4.5, 2, 4.8, 5.2, "trim")
        dome(m, 1.6, -4.6, 0, 6.6, "copper", 0.8)
    else:
        gable(m, 14, 5, 2.0, -4.6, 0, 6.6, axis="y")
        gable(m, 7.6, 4.4, 1.6, 2.0, 4.8, 5.2)
    m.box((1.8, 1.8, 3.6), (-4.6, 0, 8.6), "trim", bevel=0.05)
    m.cyl(0.7, 0.06, (-3.66, 0, 9.4), "white", "x", seg=18)
    m.box((0.06, 0.06, 0.5), (-3.6, 0, 9.6), "dark", bevel=0)
    hip(m, 1.8, 1.8, 1.3, -4.6, 0, 10.4, over=0.2)
    m.box((0.1, 2.0, 2.4), (-2.06, 0, 1.2), "glass", bevel=0)
    flagpole(m, 0.2, 0.8, 0.1, 6)
    m.box((0.1, 3.6, 0.7), (-2.04, 0, 3.0), "lamp", bevel=0)
    for x, y in ((6.8, 6.8), (6.8, -7.0), (-0.8, -7.0)):
        m.ball(0.9, (x, y, 0.7), "leaf", seg=8)


@styled("city_hospital", longest=5)
def hospital(m, n):
    style, s = colours(m, n)
    paint("cross", 0.05, 0.48, 0.24)
    paint("facadew", 0.88, 0.89, 0.88, FACADE, 0, 0.7)
    m.box((15.6, 15.6, 0.16), (0, 0, 0.02), "paving", bevel=0)
    m.box((7.4, 13.4, 12.8), (-3.2, 0, 6.4), "facadew", bevel=0.08)
    m.box((6.4, 7.0, 6.4), (3.6, 2.8, 3.2), "facadew", bevel=0.08)
    parapet(m, 7.5, 13.5, -3.2, 0, 12.8, "trim")
    parapet(m, 6.5, 7.1, 3.6, 2.8, 6.4, "trim")
    m.cyl(2.7, 0.1, (-3.2, 3.0, 12.9), "asphalt", seg=24)
    m.cyl(2.4, 0.11, (-3.2, 3.0, 12.91), "line", seg=24)
    m.cyl(2.2, 0.12, (-3.2, 3.0, 12.915), "asphalt", seg=24)
    m.box((0.4, 2.0, 0.13), (-3.8, 3.0, 12.92), "line", bevel=0)
    m.box((0.4, 2.0, 0.13), (-2.6, 3.0, 12.92), "line", bevel=0)
    m.box((1.0, 0.4, 0.13), (-3.2, 3.0, 12.92), "line", bevel=0)
    for x, y, rot in ((0.56, -3.6, 0), (-3.2, 6.78, 90)):
        m.box((0.1, 2.2, 0.7), (x, y, 10.6), "cross", bevel=0.01, rot=(0, 0, rot))
        m.box((0.1, 0.7, 2.2), (x, y, 10.6), "cross", bevel=0.01, rot=(0, 0, rot))
    m.box((3.4, 3.6, 0.3), (5.4, -3.4, 3.2), "trim", bevel=0.04)
    for y in (-4.9, -1.9):
        m.cyl(0.14, 3.1, (6.7, y, 1.6), "trim", seg=8)
    m.box((0.1, 2.6, 2.3), (0.54, -3.4, 1.2), "glass", bevel=0)
    m.box((0.12, 2.8, 0.5), (7.1, -3.4, 3.2), "red_lamp", bevel=0.02)
    ac(m, -4.6, -4.4, 12.8, 1.2)
    ac(m, -2.0, -4.4, 12.8, 1.2)
    m.box((2.6, 2.4, 2.2), (-3.2, -1.6, 13.9), "trim", bevel=0.05)
    flagpole(m, 6.8, 7.0, 0.1, 6)


@styled("city_landmark", longest=5)
def landmark(m, n):
    style, s = colours(m, n)
    m.box((15.8, 15.8, 0.16), (0, 0, 0.02), "paving", bevel=0)
    for i in range(3):
        m.box((13.6 - i * 0.8, 13.6 - i * 0.8, 0.3), (0, 0, 0.25 + i * 0.3), "concrete", bevel=0.04)
    z = 1.0
    if style in ("western", "eastern"):
        m.box((9.4, 9.4, 7), (-0.8, 0, z + 3.5), "wall1", bevel=0.08)
        m.box((9.8, 9.8, 0.7), (-0.8, 0, z + 7.2), "trim", bevel=0.06)
        for i in range(6):
            m.cyl(0.36, 6.2, (5.0, -4.0 + i * 1.6, z + 3.1), "trim", seg=14, bevel=0.04)
        m.box((2.2, 9.6, 0.8), (4.8, 0, z + 6.6), "trim", bevel=0.05)
        m.prism([(-5, 0), (5, 0), (0, 1.9)], 2.2, (4.8, 0, z + 7.0), "trim", bevel=0.05, rot=(0, 0, 90))
        windows(m, -4.4, 2.8, 4.76, z + 3.6, 5, 0.8, 2.8)
        windows(m, -4.4, 2.8, -4.76, z + 3.6, 5, 0.8, 2.8)
        m.box((0.1, 1.6, 3.2), (3.95, 0, z + 1.6), "wood", bevel=0.02)
        dome(m, 3.0, -0.8, 0, z + 7.4, "copper" if style == "western" else "gold", 2.4)
        if style == "eastern":
            for sx in (-1, 1):
                for sy in (-1, 1):
                    dome(m, 1.1, -0.8 + sx * 3.4, sy * 3.4, z + 7.4, "copper", 1.6)
    elif style == "desert":
        m.box((10.4, 10.4, 6.4), (0, 0, z + 3.2), "wall1", bevel=0.08)
        parapet(m, 10.6, 10.6, 0, 0, z + 6.4, "trim", 0.8)
        dome(m, 3.6, 0, 0, z + 6.4, "wall3", 1.8)
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.cyl(0.8, 13, (sx * 5.6, sy * 5.6, z + 6.5), "wall1", seg=12, r2=0.6)
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.cyl(1.0, 0.5, (sx * 5.6, sy * 5.6, z + 10.4), "trim", seg=12)
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.ball(0.75, (sx * 5.6, sy * 5.6, z + 13.0), "copper", seg=12, scale=(1, 1, 1.3))
        for i in range(3):
            m.box((0.12, 1.7, 4.0), (5.22, -3.0 + i * 3.0, z + 2.2), "window", bevel=0.02)
            m.cyl(0.85, 0.12, (5.22, -3.0 + i * 3.0, z + 4.2), "window", "x", seg=16)
            windows(m, -3.8, 3.8, 5.24, z + 3, 3, 1.2, 3.0)
            windows(m, -3.8, 3.8, -5.24, z + 3, 3, 1.2, 3.0)
    elif style == "oriental":
        for i, (w, h) in enumerate(((10.4, 4.0), (8.0, 3.4), (5.8, 3.0))):
            base = z + (0, 5.6, 10.4)[i]
            m.box((w, w, h), (0, 0, base + h / 2), "wall0", bevel=0.05)
            for sx in (-1, 1):
                for k in range(5):
                    m.cyl(0.24, h, (sx * (w / 2 + 0.1), -w / 2 + k * w / 4, base + h / 2), "trim", seg=10)
            for sy in (-1, 1):
                for k in range(3):
                    m.box((w / 6, 0.1, h * 0.6), (-w / 3 + k * w / 3, sy * (w / 2 + 0.02), base + h * 0.5), "window", bevel=0)
            eaves(m, w + 1.0, w + 1.0, 1.7, 0, 0, base + h)
        m.cyl(0.16, 3, (0, 0, z + 16.6), "gold", seg=8, r2=0.04)
    else:
        m.box((10.4, 7.2, 6.2), (-0.8, 0, z + 3.1), "wall0", bevel=0.08)
        gable(m, 10.4, 7.2, 3.4, -0.8, 0, z + 6.2, over=0.6)
        m.box((3.0, 3.0, 12), (4.2, 0, z + 6), "wall3", bevel=0.08)
        m.box((3.3, 3.3, 0.4), (4.2, 0, z + 8.0), "trim", bevel=0.03)
        hip(m, 3.0, 3.0, 3.6, 4.2, 0, z + 12, over=0.3)
        for h in (6.0, 10.2):
            m.box((0.1, 1.0, 1.8), (5.74, 0, z + h), "window", bevel=0.02)
        m.cyl(0.8, 0.08, (5.74, 0, z + 3.9), "glass", "x", seg=18)
        m.box((0.1, 1.6, 2.6), (5.74, 0, z + 1.3), "wood", bevel=0.02)
        windows(m, -5.4, 2.0, 3.66, z + 3.2, 5, 0.8, 2.6)
        windows(m, -5.4, 2.0, -3.66, z + 3.2, 5, 0.8, 2.6)
    flagpole(m, 7.0, 6.6, 0.1, 6)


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
