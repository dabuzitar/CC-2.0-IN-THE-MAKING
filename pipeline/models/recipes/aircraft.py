"""
Jets and bombers. Drawn in metres of real aircraft, then made smaller for the battlefield with m.scale().
Nose points to +X, wheels stand on z = 0. Shapes follow the usual layouts of their classes, details are our own.
"""

import math
from kit import model


# ---------------------------------------------------------------- shared parts
def two(top, belly, split=-0.3):
    return lambda c, n: belly if n.z < split else top


def patches(a, b, belly, size=1.0, seed=0.0, cut=0.35):
    """Two-tone camouflage with soft, wandering borders; the belly stays light."""

    def pick(c, n):
        if n.z < -0.45:
            return belly
        x, y = c.x / size, c.y / size
        return (
            b if math.sin(x * 0.62 + seed) + math.sin(y * 0.85 + x * 0.37 + seed * 2.1) * 0.8 + math.sin(x * 1.3 - y * 0.7 + seed) * 0.35 > cut else a
        )

    return pick


def nosed(x, paint, cone="radome"):
    return lambda c, n: cone if c.x > x else (paint(c, n) if callable(paint) else paint)


def plate(m, a, b, y, w, color="hole", mirror=True, lift=0.012):
    """Flat piece between two points (x, z), for example the dark mouth of an air intake."""
    (x1, z1), (x2, z2) = a, b
    L = math.hypot(x1 - x2, z1 - z2)
    t = -math.degrees(math.atan2(z1 - z2, x1 - x2))
    m.box((L, w, 0.02), ((x1 + x2) / 2 + lift, y, (z1 + z2) / 2), color, bevel=0, rot=(0, t, 0), mirror=mirror)


def nacelle(m, pts, y, w, color, bevel=0.12, mirror=True, rot=(0, 0, 0)):
    """Box-shaped engine housing; its first two points are the edge of the intake."""
    m.prism(pts, w, (0, y, 0), color, bevel=bevel, mirror=mirror)
    (a, b) = pts[:2]
    k = 0.09
    p = (a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k)
    q = (b[0] + (a[0] - b[0]) * k, b[1] + (a[1] - b[1]) * k)
    plate(m, p, q, y, w * 0.8, mirror=mirror, lift=0.02)


def glass(m, rings, frames=(), color="canopy", seats=(), frame="dark"):
    """Cockpit glass with metal bows. Rings as in hull()."""
    m.hull(rings, color, seg=18, fine=3)
    for x in frames:
        for a, b in zip(rings, rings[1:]):
            if b[0] <= x <= a[0]:
                t = (a[0] - x) / (a[0] - b[0])
                r = [p + (q - p) * t for p, q in zip(a, b)]
                g = 0.018
                m.hull([(x + 0.035, r[1] + g, r[2] + g, r[3], r[4]), (x - 0.035, r[1] + g, r[2] + g, r[3], r[4])], frame, seg=18, fine=1)
                break


def gear(m, nx, nz, mx, my, mz, rn=0.30, rm=0.42, twin=False, tandem=False, pivot=None):
    """Landing gear, hidden in flight."""
    with m.part("gear", (0, 0, pivot or nz)):
        m.cyl(0.055, nz - rn, (nx, 0, (nz + rn) / 2), "white", seg=8)
        m.cyl(0.03, 0.7, (nx + 0.22, 0, nz - 0.35), "steel", seg=6, rot=(0, 34, 0))
        for y in (-0.13, 0.13) if twin else (0,):
            m.cyl(rn, 0.16, (nx, y, rn), "rubber", "y", seg=16, bevel=0.03)
            m.cyl(rn * 0.55, 0.18, (nx, y, rn), "white", "y", seg=10)
        m.box((0.8, 0.03, 0.34), (nx - 0.1, 0.28, nz - 0.12), "white", bevel=0, mirror=True)
        m.box((0.05, 0.16, 0.12), (nx + 0.06, 0, nz - 0.45), "lamp", bevel=0)
        m.cyl(0.085, mz - rm, (mx, my, (mz + rm) / 2), "white", seg=8, mirror=True)
        m.cyl(0.045, 0.9, (mx, my - 0.22, mz - 0.4), "steel", seg=6, mirror=True, rot=(-24, 0, 0))
        m.box((1.0, 0.03, 0.5), (mx, my + 0.24, mz - 0.18), "white", bevel=0, mirror=True, rot=(8, 0, 0))
        for x in (mx - rm * 1.05, mx + rm * 1.05) if tandem else (mx,):
            for d in (-0.2, 0.2) if twin else (0.12,):
                m.cyl(rm, 0.26, (x, my + d, rm), "rubber", "y", seg=18, mirror=True, bevel=0.04)
                m.cyl(rm * 0.55, 0.28, (x, my + d, rm), "white", "y", seg=12, mirror=True)


def band(m, root, tip, f0, f1, color="team", up=False, mirror=True):
    """Stripe in the colour of the army, painted on a wing between two shares of its length."""

    def at(f):
        a = [p + (q - p) * f for p, q in zip(root, tip)]
        a[4] = a[4] * 1.12 + 0.012
        return tuple(a)

    a, b = at(f0), at(f1)
    m.aero([a, b], color, up=up, mirror=mirror, rough=True)


def fins(m, y, root, tip, cant=0, color="sky_mid", stripe=(0.80, 0.95), flap=0.74, mark="team"):
    """Pair of fins. root and tip: (x front, x back, height, 0, thickness); cant leans them outwards."""
    lean = math.tan(math.radians(cant)) * (tip[2] - root[2])
    a, b = (*root[:3], y, root[4]), (*tip[:3], y + lean, tip[4])
    m.aero([a, b], color, up=True, flap=flap)
    if stripe:
        band(m, a, b, *stripe, color=mark, up=True)


def fin(m, root, tip, color="sky_mid", stripe=(0.80, 0.95), flap=0.74):
    a, b = (*root[:3], 0, root[4]), (*tip[:3], 0, tip[4])
    m.aero([a, b], color, up=True, mirror=False, flap=flap)
    if stripe:
        band(m, a, b, *stripe, up=True, mirror=False)


def pylon(m, x, y, z0, z1, length=1.3, color="sky_mid"):
    m.box((length, 0.07, z0 - z1), (x, y, (z0 + z1) / 2), color, bevel=0.01, top=(1.25, 1), mirror=True)


def blade(m, x, z, y=0, h=0.22, color="dark"):
    m.prism([(0, 0), (-0.12, h), (-0.26, h), (-0.3, 0)], 0.025, (x, y, z), color, bevel=0)


def lights(m, tipx, tipy, tipz, tailx, tailz):
    m.light((tipx, tipy, tipz), "green_lamp", 0.06)
    m.light((tipx, -tipy, tipz), "red_lamp", 0.06)
    m.light((tailx, 0, tailz), "lamp", 0.05)


# ---------------------------------------------------------------- fighters
@model("jet_stormcrow")
def stormcrow(m, n):
    """Nimble single-engine fighter: bubble canopy, intake under the chin, wings that grow out of the body."""
    top = two("sky_mid", "sky_light")
    m.hull(
        [
            (7.3, 0.02, 0.02, 0.02, 2.12),
            (6.5, 0.22, 0.22, 0.20, 2.12),
            (5.3, 0.43, 0.46, 0.42, 2.16),
            (4.2, 0.56, 0.58, 0.52, 2.2),
            (2.6, 0.74, 0.66, 0.62, 2.2, 2.4),
            (0.4, 0.92, 0.62, 0.70, 2.18, 2.7),
            (-2.6, 0.90, 0.62, 0.70, 2.14, 2.5),
            (-4.8, 0.72, 0.62, 0.62, 2.12, 2.2),
            (-6.1, 0.60, 0.58, 0.58, 2.12),
        ],
        nosed(5.75, lambda c, n: "sky_light" if n.z < -0.3 else "sky_dark" if c.x < 3.6 else "sky_mid"),
        seg=24,
    )
    m.cyl(0.022, 1.0, (7.7, 0, 2.12), "steel", "x", seg=6)
    m.cyl(0.045, 0.3, (7.25, 0, 2.12), "steel", "x", r2=0.02, seg=8)
    glass(
        m,
        [
            (4.95, 0.05, 0.04, 0.05, 2.56),
            (4.45, 0.30, 0.34, 0.1, 2.58),
            (3.5, 0.43, 0.62, 0.1, 2.62),
            (2.6, 0.42, 0.56, 0.1, 2.66),
            (1.7, 0.26, 0.30, 0.1, 2.70),
            (0.9, 0.10, 0.08, 0.05, 2.76),
        ],
        frames=(2.35,),
    )
    m.hull([(1.7, 0.24, 0.26, 0.2, 2.7), (0.2, 0.3, 0.2, 0.3, 2.66), (-1.6, 0.22, 0.22, 0.3, 2.66), (-3.0, 0.16, 0.2, 0.3, 2.72)], "sky_dark", seg=12)
    # chin intake, its splitter, and the belly behind it
    m.hull(
        [
            (2.75, 0.52, 0.30, 0.36, 1.42, 3.2),
            (1.6, 0.56, 0.36, 0.40, 1.44, 3.0),
            (-0.4, 0.58, 0.40, 0.34, 1.52, 2.8),
            (-2.8, 0.42, 0.30, 0.2, 1.62, 2.5),
        ],
        "sky_light",
        seg=18,
    )
    m.hull([(2.80, 0.44, 0.22, 0.28, 1.42, 3.2), (2.70, 0.44, 0.22, 0.28, 1.42, 3.2)], "hole", seg=18, fine=1)
    m.box((1.6, 1.0, 0.05), (2.3, 0, 1.78), "sky_mid", bevel=0.01)
    m.plan([(4.1, 0.42), (2.7, 0.92), (1.5, 1.42), (0.6, 1.42), (0.6, 0), (4.1, 0)], 0.08, (0, 0, 2.18), "sky_dark", bevel=0.02, mirror=True)
    r, t = (1.55, -2.62, 0.85, 2.2, 0.20), (-1.72, -2.72, 4.62, 2.2, 0.055)
    m.aero([r, t], top, flap=0.76)
    band(m, r, t, 0.80, 0.92)
    m.cyl(0.055, 2.0, (-2.0, 4.74, 2.2), "sky_light", "x", seg=8, mirror=True)
    m.ordnance("short", (-1.75, 4.90, 2.2))
    r, t = (-4.5, -6.75, 0.70, 2.06, 0.12), (-6.05, -7.25, 2.80, 1.86, 0.04)
    m.aero([r, t], top)
    m.box((2.6, 0.34, 0.42), (-5.3, 0.74, 2.1), "sky_mid", bevel=0.08, mirror=True)
    m.hull(
        [(-1.9, 0.05, 0.05, 0.2, 2.72), (-3.2, 0.16, 0.22, 0.3, 2.76), (-5.8, 0.17, 0.24, 0.3, 2.72), (-6.9, 0.12, 0.14, 0.14, 2.78)],
        "sky_dark",
        seg=12,
    )
    fin(m, (-3.0, -6.25, 2.86, 0, 0.20), (-5.35, -6.75, 5.05, 0, 0.07), "sky_dark")
    m.box((0.9, 0.05, 0.5), (-5.0, 0.52, 1.42), "sky_mid", bevel=0.01, rot=(20, 0, 0), mirror=True)
    m.exhaust(-7.05, 0, 2.12, 0.56, 1.3)
    m.cyl(0.60, 0.5, (-6.15, 0, 2.12), "burnt", "x", seg=18)
    pylon(m, -0.4, 1.85, 2.1, 1.78, 1.6)
    m.ordnance("tank", (-0.3, 1.85, 1.46), 4.6, r=0.29)
    pylon(m, -1.0, 2.95, 2.12, 1.92, 1.2)
    m.ordnance("guided", (-1.0, 2.95, 1.76), 2.7)
    pylon(m, -1.4, 3.75, 2.14, 2.0, 1.1)
    m.ordnance("medium", (-1.4, 3.75, 1.88), 3.3)
    m.cyl(0.13, 1.6, (2.0, 0.72, 1.28), "sky_dark", "x", seg=10)
    m.ball(0.13, (2.85, 0.72, 1.28), "glass", seg=8)
    blade(m, 1.0, 2.86)
    m.box((0.5, 0.02, 0.1), (3.4, 0.60, 2.36), "gun", bevel=0)
    lights(m, -1.8, 4.7, 2.28, -6.9, 2.8)
    gear(m, 1.75, 1.35, -1.0, 1.08, 1.7, 0.24, 0.36)
    m.scale(0.74)


@model("jet_eagle")
def eagle(m, n):
    """Big twin-engine fighter: box intakes beside the cockpit, broad wing, two tall fins."""
    top = two("sky_dark", "sky_dark")
    z = 2.55
    m.hull(
        [
            (9.7, 0.02, 0.02, 0.02, z - 0.12),
            (8.7, 0.32, 0.32, 0.32, z - 0.1),
            (7.2, 0.58, 0.58, 0.56, z - 0.04),
            (5.6, 0.70, 0.70, 0.70, z),
            (3.4, 0.78, 0.74, 0.76, z, 2.4),
            (0.8, 1.0, 0.62, 0.72, z, 3),
            (-3.2, 1.1, 0.52, 0.62, z, 3.4),
            (-6.6, 1.0, 0.42, 0.5, z, 3.2),
            (-8.0, 0.4, 0.28, 0.3, z, 2.6),
        ],
        nosed(8.05, top),
        seg=24,
    )
    m.cyl(0.022, 0.9, (10.0, 0, z - 0.12), "steel", "x", seg=6)
    glass(
        m,
        [
            (6.75, 0.05, 0.05, 0.05, z + 0.52),
            (6.1, 0.36, 0.40, 0.1, z + 0.54),
            (5.0, 0.50, 0.74, 0.1, z + 0.56),
            (3.9, 0.50, 0.72, 0.1, z + 0.58),
            (2.8, 0.34, 0.42, 0.1, z + 0.60),
            (1.8, 0.12, 0.1, 0.05, z + 0.62),
        ],
        frames=(5.75, 4.25, 2.9),
    )
    nacelle(m, [(4.75, z + 0.62), (3.85, z - 0.86), (-1.0, z - 0.92), (-7.0, z - 0.62), (-7.0, z + 0.5), (0.5, z + 0.62)], 1.42, 1.18, top)
    m.plan([(2.4, 2.0), (1.4, 2.35), (-4.0, 2.35), (-4.0, 1.6), (2.4, 1.6)], 0.16, (0, 0, z + 0.42), "sky_dark", bevel=0.03, mirror=True)
    r, t = (1.75, -4.15, 2.05, z + 0.5, 0.32), (-2.75, -4.55, 6.55, z + 0.46, 0.08)
    m.aero([r, (-1.6, -4.4, 5.2, z + 0.48, 0.14), t], top, flap=0.76)
    band(m, (-1.6, -4.4, 5.2, z + 0.48, 0.14), t, 0.25, 0.75)
    m.cyl(0.62, 2.6, (-6.6, 0.74, z), "sky_dark", "x", seg=18, mirror=True)
    m.box((4.6, 0.5, 0.5), (-6.4, 1.62, z + 0.18), "sky_dark", bevel=0.1, mirror=True)
    m.exhaust(-9.35, 0.74, z, 0.60, 1.5)
    m.cyl(0.63, 0.5, (-7.95, 0.74, z), "burnt", "x", seg=18, mirror=True)
    m.aero([(-6.2, -9.05, 1.9, z + 0.16, 0.14), (-7.4, -9.7, 3.4, z + 0.14, 0.08), (-8.3, -9.9, 4.25, z + 0.13, 0.05)], top)
    fins(m, 1.66, (-4.6, -8.0, z + 0.4, 0, 0.16), (-7.1, -8.45, z + 3.25, 0, 0.06), 0, "sky_dark")
    m.cyl(0.06, 0.9, (-7.9, 1.66, z + 3.3), "sky_mid", "x", seg=6, mirror=True)
    # tanks close to the body carry two rows of weapons
    m.hull(
        [(2.6, 0.05, 0.1, 0.1, z - 0.2), (1.4, 0.30, 0.5, 0.42, z - 0.3), (-3.2, 0.32, 0.5, 0.45, z - 0.3), (-5.6, 0.1, 0.2, 0.2, z - 0.2)],
        "sky_dark",
        seg=14,
        loc=(0, 2.05, 0),
        mirror=True,
    )
    for i in range(3):
        m.ordnance("guided", (1.4 - i * 2.4, 2.42, z - 0.75), 2.2, r=0.13)
        m.ordnance("bomb", (0.6 - i * 2.3, 2.02, z - 1.0), 2.0, r=0.13)
    pylon(m, -1.6, 3.6, z + 0.4, z - 0.2, 1.8, "sky_dark")
    m.ordnance("tank", (-1.3, 3.6, z - 0.55), 5.4, r=0.33)
    m.ordnance("medium", (-1.6, 3.28, z + 0.05), 3.4)
    m.ordnance("short", (-1.4, 3.92, z + 0.05), 2.8)
    m.cyl(0.16, 1.9, (3.4, 1.55, z - 1.12), "sky_mid", "x", seg=10)
    m.ball(0.16, (4.4, 1.55, z - 1.12), "glass", seg=8)
    blade(m, 1.4, z + 0.62)
    blade(m, -1.0, z + 0.54)
    m.box((2.2, 0.9, 0.05), (-0.8, 0, z + 0.54), "sky_mid", bevel=0.02)
    lights(m, -2.9, 6.6, z + 0.5, -8.0, z + 0.2)
    gear(m, 5.0, 1.8, -1.6, 1.55, 1.85, 0.29, 0.44, pivot=1.8)
    m.scale(0.72)


def flanker(m, L, pal, seed, span, mouth_y=1.36, stinger=True):
    """Family of fighters with a blended body, engines in separate housings below it and two fins."""
    top = patches(*pal, size=2.1, seed=seed)
    a, b, belly = pal
    z = 2.75
    m.hull(
        [
            (10.7 * L, 0.02, 0.02, 0.02, z - 0.62),
            (9.4 * L, 0.34, 0.32, 0.34, z - 0.50),
            (7.9 * L, 0.58, 0.56, 0.58, z - 0.24),
            (6.0 * L, 0.70, 0.78, 0.70, z + 0.02),
            (4.0 * L, 0.76, 0.82, 0.62, z + 0.14),
            (1.6 * L, 0.95, 0.60, 0.42, z + 0.18),
            (-2.0 * L, 1.1, 0.42, 0.34, z + 0.16),
            (-6.0 * L, 0.74, 0.32, 0.30, z + 0.10),
            (-9.0 * L, 0.30, 0.24, 0.24, z + 0.02),
            ((-11.2 if stinger else -9.2) * L, 0.10, 0.10, 0.10, z),
        ],
        nosed(8.7 * L, top, "radome_light"),
        seg=24,
    )
    m.cyl(0.02, 1.1, (11.1 * L, 0, z - 0.62), "steel", "x", seg=6)
    m.ball(0.17, (7.55 * L, 0.28, z + 0.50), "glass", seg=10)
    glass(
        m,
        [
            (7.1 * L, 0.05, 0.04, 0.05, z + 0.50),
            (6.5 * L, 0.36, 0.36, 0.1, z + 0.56),
            (5.5 * L, 0.47, 0.62, 0.1, z + 0.64),
            (4.5 * L, 0.44, 0.52, 0.1, z + 0.74),
            (3.4 * L, 0.2, 0.14, 0.1, z + 0.86),
        ],
        frames=(6.05 * L, 4.2 * L),
    )
    m.plan(
        [(6.0 * L, 0.55), (3.4 * L, 1.25), (1.4 * L, 2.05), (-5.8 * L, 2.25), (-6.8 * L, 2.1), (-6.8 * L, 0), (6.0 * L, 0)],
        0.34,
        (0, 0, z - 0.16),
        top,
        bevel=0.06,
        mirror=True,
        top=0.95,
    )
    nacelle(
        m,
        [(2.5 * L, z - 0.10), (1.75 * L, z - 1.32), (-2.6 * L, z - 1.30), (-8.3 * L, z - 0.72), (-8.3 * L, z + 0.30), (-1.0 * L, z + 0.12)],
        mouth_y,
        1.14,
        two(a, belly, -0.5),
    )
    r, t = (1.1 * L, -4.7 * L, 2.0, z + 0.06, 0.32), (-3.4 * L, -5.1 * L, span, z + 0.02, 0.09)
    m.aero([r, t], top, flap=0.77)
    band(m, r, t, 0.78, 0.90)
    m.cyl(0.06, 2.3, (-4.0 * L, span + 0.1, z + 0.02), a, "x", seg=8, mirror=True)
    m.ordnance("short", (-3.7 * L, span + 0.26, z + 0.02))
    m.aero([(-6.2 * L, -9.0 * L, 2.2, z - 0.1, 0.14), (-8.4 * L, -10.0 * L, 4.9, z - 0.14, 0.05)], top)
    m.box((4.4 * L, 0.42, 0.5), (-6.6 * L, 2.05, z - 0.06), a, bevel=0.1, mirror=True)
    m.cyl(0.60, 2.0, (-8.4 * L, mouth_y, z - 0.22), "burnt", "x", seg=18, mirror=True)
    m.exhaust(-10.1 * L, mouth_y, z - 0.22, 0.58, 1.4)
    pylon(m, -1.4 * L, 3.3, z, z - 0.45, 1.6, a)
    m.ordnance("radar", (-1.3 * L, 3.3, z - 0.65), 4.0)
    pylon(m, -2.4 * L, 4.8, z, z - 0.35, 1.3, a)
    m.ordnance("medium", (-2.3 * L, 4.8, z - 0.5), 3.4)
    m.ordnance("radar", (0.2, 0, z - 0.55), 4.2, mirror=False)
    m.box((1.4, 0.5, 0.06), (-3.0 * L, 0, z + 0.60), b, bevel=0.02)
    blade(m, 2.0 * L, z + 0.76)
    lights(m, -3.6 * L, span + 0.06, z + 0.1, (-11.2 if stinger else -9.2) * L, z + 0.1)
    return top, z


@model("jet_northwind")
def northwind(m, n):
    """Long, drooping nose, blended body and engines far apart: a heavy fighter with great reach."""
    L = 1.0
    top, z = flanker(m, L, ("east_light", "east_blue", "east_belly"), 1.7, 7.2)
    fins(m, 2.12, (-5.0, -8.5, z + 0.1, 0, 0.16), (-7.7, -9.2, z + 3.25, 0, 0.06), 0, "east_light")
    m.prism([(-5.6, 0), (-7.4, -1.1), (-8.2, -1.1), (-8.0, 0)], 0.07, (0, 2.12, z - 0.1), "east_blue", bevel=0.01, mirror=True)
    gear(m, 5.4, 2.1, -1.4, 2.05, 2.1, 0.33, 0.5, pivot=2.0)
    m.scale(0.68)


@model("jet_fulcrum")
def fulcrum(m, n):
    """Compact, tough relative with fins that lean outwards."""
    L = 0.80
    top, z = flanker(m, L, ("east_light", "east_dark", "east_belly"), 4.1, 5.7, 1.30, False)
    fins(m, 2.05, (-3.6, -6.8, z + 0.1, 0, 0.16), (-6.3, -7.6, z + 2.65, 0, 0.06), 8, "east_light")
    m.box((2.2, 0.06, 0.55), (-3.4, 2.0, z + 0.28), "east_dark", bevel=0.02, mirror=True)
    gear(m, 4.2, 2.0, -1.2, 1.75, 2.1, 0.30, 0.46, pivot=2.0)
    m.scale(0.72)


@model("jet_delta")
def delta(m, n):
    """Modern delta wing with small foreplanes, two engines side by side and a single fin."""
    top = two("sky_mid", "sky_light")
    z = 2.3
    m.hull(
        [
            (7.9, 0.02, 0.02, 0.02, z - 0.10),
            (7.0, 0.27, 0.28, 0.27, z - 0.08),
            (5.6, 0.50, 0.52, 0.50, z),
            (4.0, 0.64, 0.62, 0.60, z + 0.05),
            (2.0, 0.80, 0.56, 0.70, z + 0.06, 2.4),
            (-1.0, 0.98, 0.50, 0.72, z + 0.04, 2.8),
            (-4.6, 1.02, 0.46, 0.62, z, 2.8),
            (-6.4, 0.90, 0.42, 0.44, z, 2.6),
        ],
        nosed(6.35, top),
        seg=24,
    )
    m.cyl(0.02, 0.8, (8.25, 0, z - 0.10), "steel", "x", seg=6)
    m.cyl(0.035, 1.6, (6.0, 0.40, z + 0.62), "sky_dark", "x", seg=8, rot=(0, -9, 0))
    m.ball(0.13, (5.75, 0, z + 0.60), "glass", seg=8)
    glass(
        m,
        [
            (5.5, 0.05, 0.04, 0.05, z + 0.46),
            (4.9, 0.32, 0.36, 0.1, z + 0.50),
            (4.0, 0.43, 0.62, 0.1, z + 0.54),
            (3.0, 0.38, 0.46, 0.1, z + 0.60),
            (1.9, 0.14, 0.1, 0.1, z + 0.68),
        ],
        frames=(4.45, 2.9),
    )
    m.hull([(2.2, 0.18, 0.16, 0.2, z + 0.62), (0, 0.24, 0.2, 0.3, z + 0.56), (-3.0, 0.2, 0.2, 0.3, z + 0.50)], "sky_mid", seg=12)
    # half-round intakes below the cheeks
    m.hull(
        [
            (3.1, 0.34, 0.44, 0.48, z - 0.26, 2.6),
            (1.6, 0.42, 0.50, 0.56, z - 0.26, 2.6),
            (-1.6, 0.40, 0.46, 0.52, z - 0.22, 2.6),
            (-4.0, 0.2, 0.3, 0.4, z - 0.1),
        ],
        "sky_mid",
        seg=16,
        loc=(0, 0.82, 0),
        mirror=True,
    )
    m.hull([(3.15, 0.27, 0.36, 0.40, z - 0.26, 2.6), (3.05, 0.27, 0.36, 0.40, z - 0.26, 2.6)], "hole", seg=16, fine=1, loc=(0, 0.82, 0), mirror=True)
    r, t = (2.0, -4.7, 0.85, z - 0.18, 0.26), (-3.5, -4.75, 5.3, z - 0.22, 0.06)
    m.aero([r, t], top, flap=0.84)
    band(m, r, t, 0.82, 0.92)
    m.cyl(0.05, 1.8, (-4.1, 5.38, z - 0.22), "sky_light", "x", seg=8, mirror=True)
    m.ordnance("short", (-3.8, 5.52, z - 0.22))
    m.aero([(4.0, 2.3, 0.72, z + 0.28, 0.09), (2.6, 2.05, 2.0, z + 0.30, 0.03)], "sky_mid")
    fin(m, (-2.2, -5.6, z + 0.42, 0, 0.20), (-5.0, -6.3, z + 2.95, 0, 0.07), "sky_mid")
    m.cyl(0.07, 0.8, (-5.7, 0, z + 3.0), "sky_dark", "x", seg=8)
    m.exhaust(-7.35, 0.50, z, 0.46, 1.2)
    m.cyl(0.5, 0.7, (-6.3, 0.50, z), "burnt", "x", seg=16, mirror=True)
    pylon(m, -1.4, 1.9, z - 0.25, z - 0.62, 1.5)
    m.ordnance("tank", (-1.0, 1.9, z - 0.92), 4.6, r=0.30)
    pylon(m, -2.2, 3.1, z - 0.25, z - 0.55, 1.3)
    m.ordnance("guided", (-2.0, 3.1, z - 0.72), 2.8)
    m.ordnance("medium", (-2.9, 4.2, z - 0.52), 3.0)
    lights(m, -3.9, 5.4, z - 0.15, -5.9, z + 0.5)
    blade(m, 0.8, z + 0.76)
    gear(m, 3.2, 1.55, -1.9, 1.35, 1.7, 0.26, 0.38, twin=True, pivot=1.5)
    m.scale(0.74)


@model("jet_swiftlet")
def swiftlet(m, n):
    """Slim light fighter with a needle nose, short wings and a missile on each tip."""
    top = patches("sky_light", "east_blue", "sky_belly", 1.3, 0.6, 0.5)
    z = 1.95
    m.hull(
        [
            (7.4, 0.02, 0.02, 0.02, z - 0.10),
            (6.4, 0.17, 0.18, 0.17, z - 0.08),
            (4.8, 0.36, 0.40, 0.36, z),
            (3.2, 0.50, 0.52, 0.48, z + 0.04),
            (1.4, 0.74, 0.50, 0.52, z + 0.02, 2.6),
            (-1.0, 0.78, 0.46, 0.52, z, 2.8),
            (-4.0, 0.74, 0.44, 0.48, z, 2.6),
            (-6.0, 0.62, 0.38, 0.38, z, 2.4),
        ],
        nosed(6.0, top),
        seg=22,
    )
    m.cyl(0.018, 1.1, (7.8, 0, z - 0.10), "steel", "x", seg=6)
    glass(
        m,
        [
            (4.6, 0.04, 0.04, 0.05, z + 0.34),
            (4.1, 0.27, 0.30, 0.1, z + 0.38),
            (3.3, 0.36, 0.52, 0.1, z + 0.42),
            (2.4, 0.32, 0.40, 0.1, z + 0.46),
            (1.3, 0.12, 0.1, 0.1, z + 0.50),
        ],
        frames=(3.75, 2.3),
    )
    m.hull([(1.6, 0.16, 0.16, 0.2, z + 0.44), (-1.5, 0.2, 0.18, 0.3, z + 0.42), (-4.0, 0.14, 0.16, 0.2, z + 0.42)], "sky_light", seg=10)
    nacelle(m, [(1.95, z + 0.34), (1.75, z - 0.36), (-0.6, z - 0.42), (-0.6, z + 0.36)], 0.86, 0.34, "sky_light", 0.08)
    r, t = (0.9, -1.7, 0.74, z - 0.16, 0.13), (-0.75, -1.65, 3.95, z - 0.16, 0.045)
    m.plan([(2.9, 0.5), (0.9, 1.05), (0.6, 1.05), (0.6, 0.4)], 0.06, (0, 0, z - 0.18), "sky_light", bevel=0.01, mirror=True)
    m.aero([r, t], top, flap=0.74)
    band(m, r, t, 0.74, 0.90)
    m.cyl(0.06, 2.2, (-1.0, 4.04, z - 0.16), "sky_light", "x", seg=8, mirror=True)
    m.ordnance("short", (-0.7, 4.18, z - 0.16), 2.9)
    m.aero([(-4.4, -6.0, 0.70, z - 0.22, 0.09), (-5.5, -6.3, 2.15, z - 0.30, 0.03)], top)
    fin(m, (-2.9, -5.6, z + 0.38, 0, 0.14), (-4.9, -6.0, z + 2.3, 0, 0.05), "sky_light")
    m.exhaust(-6.7, 0.34, z, 0.32, 0.9)
    m.cyl(0.35, 0.5, (-6.0, 0.34, z), "burnt", "x", seg=14, mirror=True)
    m.ordnance("tank", (-0.2, 0, z - 0.82), 4.4, mirror=False, r=0.28)
    pylon(m, -0.4, 1.75, z - 0.2, z - 0.45, 1.1, "sky_light")
    m.ordnance("bomb", (-0.4, 1.75, z - 0.62), 2.0)
    m.ordnance("bomb", (-0.8, 2.7, z - 0.5), 1.8)
    lights(m, -1.0, 4.0, z - 0.06, -5.9, z + 0.4)
    gear(m, 3.0, 1.45, -0.9, 1.25, 1.65, 0.24, 0.33, pivot=1.4)
    m.scale(0.72)


# ---------------------------------------------------------------- stealth aircraft
def chined(m, rings, color, belly=None):
    """Body with a sharp edge along both sides: (x, half width, height above, depth below, z of the edge)."""
    top = [(0, 1), (0.42, 0.84), (0.80, 0.40), (1, 0)]

    def build_side(sign):
        import bmesh

        bm = bmesh.new()
        rows = []
        for x, w, up, down, z in rings:
            h = up if sign > 0 else -down
            prof = [(-a, b) for a, b in top[::-1]] + top[1:]
            rows.append([bm.verts.new((x, a * w, z + b * h)) for a, b in prof])
        for p, q in zip(rows, rows[1:]):
            for i in range(len(p) - 1):
                try:
                    bm.faces.new((p[i], p[i + 1], q[i + 1], q[i]) if sign < 0 else (p[i + 1], p[i], q[i], q[i + 1]))
                except ValueError:
                    pass
        for e in (rows[0], rows[-1]):
            try:
                bm.faces.new(e)
            except ValueError:
                pass
        bm.normal_update()
        for f in bm.faces:
            f.smooth = True
            if f.normal.z * sign < -0.02:
                f.normal_flip()
        return bm

    m._emit(lambda: build_side(1), (0, 0, 0), (0, 0, 0), color)
    m._emit(lambda: build_side(-1), (0, 0, 0), (0, 0, 0), belly or color)


def edges(m, a, b, z, w=0.10, color="edge"):
    """Lighter strip along an edge, as on aircraft with radar-absorbing coating. a and b: (x, y)."""
    L = math.hypot(a[0] - b[0], a[1] - b[1])
    t = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))
    m.box((L, w, 0.02), ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, z), color, bevel=0, rot=(0, 0, t), mirror=True)


@model("stealth_nightglass")
def nightglass(m, n):
    """Single-engine stealth fighter: diamond nose, bays inside the body, two leaning fins."""
    z = 2.15
    top = two("stealth", "stealth")
    chined(
        m,
        [
            (7.7, 0.02, 0.02, 0.02, z),
            (6.8, 0.34, 0.24, 0.20, z),
            (5.4, 0.72, 0.48, 0.38, z + 0.02),
            (4.0, 1.0, 0.60, 0.56, z + 0.06),
            (2.6, 1.55, 0.66, 0.72, z + 0.10),
            (0.5, 1.75, 0.70, 0.86, z + 0.10),
            (-2.5, 1.72, 0.66, 0.84, z + 0.06),
            (-5.0, 1.45, 0.56, 0.66, z + 0.02),
            (-6.4, 0.95, 0.50, 0.52, z),
        ],
        "stealth",
        "stealth2",
    )
    glass(
        m,
        [
            (5.55, 0.05, 0.04, 0.05, z + 0.36),
            (4.9, 0.34, 0.36, 0.1, z + 0.42),
            (3.9, 0.47, 0.62, 0.1, z + 0.50),
            (2.9, 0.42, 0.48, 0.1, z + 0.60),
            (1.9, 0.2, 0.14, 0.1, z + 0.70),
        ],
        frames=(4.35,),
        frame="stealth2",
    )
    m.hull(
        [(2.4, 0.3, 0.22, 0.3, z + 0.6), (0, 0.5, 0.24, 0.4, z + 0.56), (-3.5, 0.5, 0.2, 0.4, z + 0.48), (-6.0, 0.5, 0.14, 0.3, z + 0.32)],
        "stealth2",
        seg=14,
    )
    m.prism([(3.55, z + 0.52), (2.95, z - 0.34), (1.4, z - 0.40), (1.4, z + 0.56)], 0.62, (0, 1.28, 0), "stealth", bevel=0.06, mirror=True)
    plate(m, (3.5, z + 0.44), (3.02, z - 0.26), 1.28, 0.50)
    m.box((0.34, 0.12, 0.3), (3.4, 0.93, z + 0.1), "stealth2", bevel=0.06, mirror=True)
    r, t = (1.7, -3.3, 1.5, z + 0.04, 0.26), (-1.55, -2.85, 5.35, z + 0.02, 0.06)
    m.aero([r, t], top, flap=0.78)
    band(m, r, t, 0.84, 0.92, "team2")
    edges(m, (1.65, 1.6), (-1.5, 5.3), z + 0.10)
    m.aero([(-3.9, -6.6, 1.35, z - 0.02, 0.15), (-5.6, -7.1, 3.45, z - 0.04, 0.05)], top)
    edges(m, (-3.95, 1.45), (-5.6, 3.4), z + 0.06, 0.08)
    fins(m, 1.42, (-2.8, -5.7, z + 0.38, 0, 0.16), (-4.9, -6.3, z + 2.45, 0, 0.06), 21, "stealth", (0.84, 0.94), mark="team2")
    m.exhaust(-7.55, 0, z, 0.56, 1.4, 16)
    m.cyl(0.62, 0.6, (-6.4, 0, z), "burnt", "x", seg=20)
    m.box((3.6, 0.02, 0.5), (0.4, 0.52, z - 0.77), "stealth", bevel=0, mirror=True)
    edges(m, (2.3, 0.12), (2.3, 0.9), z - 0.74, 0.05)
    m.box((0.42, 0.34, 0.16), (6.0, 0, z - 0.40), "glass", bevel=0.05)
    lights(m, -2.0, 5.36, z + 0.06, -6.2, z + 0.5)
    gear(m, 4.0, 1.7, -1.1, 1.35, 1.8, 0.27, 0.42, pivot=1.7)
    m.scale(0.74)


@model("stealth_paleowl")
def paleowl(m, n):
    """Long stealth fighter with diamond wings and a tail of only two broad fins."""
    z = 2.3
    C, D = "stealth", "stealth2"
    chined(
        m,
        [
            (10.6, 0.02, 0.02, 0.02, z),
            (9.2, 0.40, 0.26, 0.22, z),
            (7.4, 0.74, 0.52, 0.42, z + 0.03),
            (5.4, 0.95, 0.74, 0.54, z + 0.06),
            (3.4, 1.2, 0.62, 0.60, z + 0.08),
            (0.5, 2.0, 0.52, 0.66, z + 0.08),
            (-3.0, 2.3, 0.46, 0.62, z + 0.04),
            (-6.4, 1.9, 0.30, 0.40, z),
            (-8.4, 0.9, 0.12, 0.16, z),
        ],
        C,
        D,
    )
    glass(
        m,
        [
            (8.0, 0.05, 0.04, 0.05, z + 0.38),
            (7.3, 0.36, 0.38, 0.1, z + 0.44),
            (6.2, 0.48, 0.66, 0.1, z + 0.52),
            (5.0, 0.42, 0.50, 0.1, z + 0.62),
            (3.8, 0.16, 0.12, 0.1, z + 0.70),
        ],
        frames=(6.75,),
        frame=D,
    )
    m.hull(
        [
            (3.2, 0.36, 0.22, 0.3, z + 0.22),
            (1.6, 0.56, 0.50, 0.4, z + 0.26),
            (-1.6, 0.60, 0.56, 0.4, z + 0.24),
            (-4.6, 0.56, 0.36, 0.3, z + 0.14),
            (-7.4, 0.50, 0.10, 0.1, z + 0.05),
        ],
        C,
        seg=16,
        loc=(0, 1.42, 0),
        mirror=True,
    )
    nacelle(m, [(3.4, z + 0.02), (2.8, z - 0.66), (0.6, z - 0.72), (0.6, z)], 1.45, 0.86, D, 0.08)
    m.box((2.0, 0.78, 0.04), (-6.6, 1.42, z + 0.26), "burnt", bevel=0, mirror=True, rot=(0, -4, 0))
    m.mark("jet", (-7.7, 1.42, z + 0.1))
    m.mark("jet", (-7.7, -1.42, z + 0.1))
    m.box((0.05, 0.72, 0.16), (-7.55, 1.42, z + 0.08), "hole", bevel=0, mirror=True)
    r, t = (2.6, -5.2, 1.9, z + 0.06, 0.34), (-2.1, -2.9, 6.6, z + 0.03, 0.05)
    m.aero([r, t], two(C, D), flap=0.82)
    band(m, r, t, 0.80, 0.90, "team2")
    edges(m, (2.5, 2.0), (-2.05, 6.5), z + 0.12)
    fins(m, 1.75, (-4.2, -8.0, z + 0.20, 0, 0.18), (-7.5, -8.7, z + 2.05, 0, 0.06), 48, C, (0.82, 0.93), flap=0, mark="team2")
    m.plan([(-7.6, 0.1), (-8.9, 0.75), (-7.9, 1.5), (-9.0, 2.2), (-7.0, 2.3), (-6.4, 0.1)], 0.07, (0, 0, z), D, bevel=0.01, mirror=True)
    m.box((3.4, 0.02, 0.9), (2.0, 0.0, z - 0.62), C, bevel=0)
    lights(m, -2.4, 6.6, z + 0.08, -8.6, z + 0.1)
    gear(m, 5.4, 1.9, -1.6, 1.75, 1.9, 0.30, 0.46, pivot=1.8)
    m.scale(0.64)


@model("stealth_heron")
def heron(m, n):
    """Black, made of flat faces only: nothing on it throws a radar beam back."""
    z = 2.2
    C, D = "night", "night2"
    # flat facets: a pyramid over a flat, swept body
    import bmesh

    def facets():
        bm = bmesh.new()
        P = lambda x, y, h: bm.verts.new((x, y, h))
        nose, top, ca, cb = P(9.8, 0, z), P(3.6, 0, z + 1.62), P(5.6, 0, z + 1.12), P(-2.2, 0, z + 0.98)
        tail = P(-6.6, 0, z + 0.10)
        bot = P(4.0, 0, z - 0.42)
        botb = P(-4.6, 0, z - 0.34)
        for s in (1, -1):
            sh, wr, wb = P(3.0, s * 2.05, z + 0.50), P(-3.0, s * 3.0, z + 0.30), P(-5.6, s * 2.1, z + 0.08)
            e1, e2 = P(4.6, s * 1.55, z + 0.02), P(0.2, s * 3.6, z + 0.02)
            ck = P(5.0, s * 0.86, z + 0.74)
            for f in (
                (nose, ck, ca),
                (nose, e1, ck),
                (ca, ck, top),
                (ck, sh, top),
                (ck, e1, sh),
                (e1, e2, sh),
                (sh, e2, wr),
                (top, sh, cb),
                (sh, wr, cb),
                (wr, wb, cb),
                (wb, tail, cb),
                (e2, wb, wr),
                (nose, bot, e1),
                (bot, e2, e1),
                (bot, botb, e2),
                (botb, wb, e2),
                (botb, tail, wb),
            ):
                try:
                    bm.faces.new(f)
                except ValueError:
                    pass
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm

    m._emit(facets, (0, 0, 0), (0, 0, 0), C)
    for a, b, w in (((6.0, 0.36, z + 0.92), (4.0, 0.62, z + 1.24), 0.62),):
        m.box((1.5, 0.05, 0.5), (4.72, 0.72, z + 1.06), "canopy", bevel=0, mirror=True, rot=(38, 14, 20))
        m.box((1.0, 0.62, 0.04), (5.72, 0, z + 1.12), "canopy", bevel=0, rot=(0, 24, 0))
    m.box((1.3, 0.9, 0.05), (2.0, 1.55, z + 0.86), "hole", bevel=0, mirror=True, rot=(-26, 8, 0))
    m.box((1.32, 0.06, 0.07), (2.0, 1.55, z + 0.90), "gun", bevel=0, mirror=True, rot=(-26, 8, 0))
    m.box((0.3, 1.9, 0.05), (-5.2, 1.5, z + 0.24), "burnt", bevel=0, mirror=True, rot=(0, 10, 12))
    r, t = (0.9, -4.4, 2.7, z + 0.04, 0.26), (-5.4, -7.3, 6.7, z + 0.0, 0.05)
    m.aero([r, t], two(C, D), flap=0.80, rough=True)
    band(m, r, t, 0.84, 0.92, "team2")
    edges(m, (0.85, 2.8), (-5.35, 6.65), z + 0.08, 0.08, "stealth2")
    fins(m, 0.55, (-5.0, -8.0, z + 0.22, 0, 0.16), (-8.6, -10.0, z + 2.7, 0, 0.06), 41, C, (0.84, 0.93), flap=0.70, mark="team2")
    m.plan([(-5.4, 0), (-7.8, 0.0), (-6.4, 1.6), (-7.5, 2.7), (-4.2, 3.0)], 0.08, (0, 0, z - 0.02), D, bevel=0.01, mirror=True)
    m.mark("jet", (-6.4, 1.5, z + 0.2))
    m.mark("jet", (-6.4, -1.5, z + 0.2))
    for y in (-0.2, 0.2):
        m.cyl(0.02, 0.9, (10.0, y, z), "steel", "x", seg=6)
    m.ball(0.2, (6.7, 0, z + 0.74), "glass", seg=8)
    lights(m, -5.9, 6.7, z + 0.05, -9.8, z + 0.3)
    gear(m, 5.6, 1.9, -1.4, 1.75, 2.0, 0.28, 0.42, pivot=1.8)
    m.scale(0.64)


# ---------------------------------------------------------------- ground attack
@model("attack_mauler")
def mauler(m, n):
    """Slow, armoured tank hunter: straight wing full of weapons, engines high behind it, a huge gun in the nose."""
    top = two("sky_mid", "sky_light")
    z = 2.5
    m.hull(
        [
            (7.6, 0.10, 0.10, 0.16, z - 0.22),
            (7.0, 0.36, 0.32, 0.42, z - 0.18),
            (5.6, 0.56, 0.60, 0.60, z - 0.05),
            (3.6, 0.64, 0.74, 0.66, z, 2.4),
            (0.4, 0.66, 0.66, 0.64, z, 2.6),
            (-3.0, 0.54, 0.52, 0.5, z + 0.1, 2.4),
            (-6.0, 0.32, 0.32, 0.30, z + 0.28),
            (-8.2, 0.10, 0.12, 0.12, z + 0.42),
        ],
        top,
        seg=22,
    )
    m.cyl(0.19, 1.5, (7.7, 0.06, z - 0.42), "gun", "x", seg=12)
    m.mark("muzzle", (8.6, 0.06, z - 0.42))
    for i in range(7):
        a = math.tau * i / 7
        m.cyl(0.04, 0.5, (8.5, 0.06 + math.cos(a) * 0.11, z - 0.42 + math.sin(a) * 0.11), "steel", "x", seg=6)
    m.cyl(0.23, 0.3, (7.0, 0.06, z - 0.42), "dark", "x", seg=12)
    glass(
        m,
        [
            (6.1, 0.05, 0.04, 0.05, z + 0.44),
            (5.5, 0.36, 0.40, 0.1, z + 0.48),
            (4.5, 0.47, 0.70, 0.1, z + 0.54),
            (3.6, 0.42, 0.52, 0.1, z + 0.62),
            (2.7, 0.16, 0.12, 0.1, z + 0.68),
        ],
        frames=(5.0, 3.7),
    )
    m.hull([(3.0, 0.2, 0.16, 0.2, z + 0.6), (0.5, 0.28, 0.2, 0.3, z + 0.54), (-3.0, 0.2, 0.18, 0.3, z + 0.48)], "sky_mid", seg=10)
    r, k, t = (1.7, -1.2, 0.6, z - 0.42, 0.42), (1.65, -1.2, 3.5, z - 0.40, 0.40), (1.0, -0.75, 8.6, z + 0.24, 0.18)
    m.aero([r, k, (1.1, -0.85, 8.0, z + 0.16, 0.22), t], top, flap=0.72)
    band(m, (1.65, -1.2, 3.5, z - 0.40, 0.40), (1.1, -0.85, 8.0, z + 0.16, 0.22), 0.78, 0.92)
    m.prism([(2.4, 0.10), (2.2, -0.34), (-1.0, -0.40), (-1.5, 0)], 0.62, (0, 2.95, z - 0.45), "sky_light", bevel=0.14, mirror=True)
    # engines on short arms
    m.hull(
        [
            (-0.7, 0.60, 0.60, 0.60, z + 1.45),
            (-1.3, 0.72, 0.72, 0.72, z + 1.45),
            (-2.8, 0.70, 0.70, 0.70, z + 1.45),
            (-4.0, 0.46, 0.46, 0.46, z + 1.5),
        ],
        "sky_mid",
        seg=20,
        loc=(0, 1.32, 0),
        mirror=True,
    )
    m.cyl(0.55, 0.05, (-0.72, 1.32, z + 1.45), "hole", "x", seg=20, mirror=True)
    m.cyl(0.17, 0.4, (-0.75, 1.32, z + 1.45), "steel", "x", r2=0.02, seg=10, mirror=True)
    m.exhaust(-4.45, 1.32, z + 1.52, 0.42, 0.8)
    m.box((1.7, 0.9, 0.26), (-2.4, 0.72, z + 0.92), "sky_mid", bevel=0.08, mirror=True, rot=(38, 0, 0))
    m.aero([(-6.3, -8.1, 0.15, z + 0.38, 0.20), (-6.4, -8.0, 2.75, z + 0.38, 0.16)], top, flap=0.68)
    fins(m, 2.8, (-6.1, -8.2, z - 0.1, 0, 0.15), (-6.7, -8.2, z + 2.3, 0, 0.10), 0, "sky_mid", (0.76, 0.92))
    m.box((1.9, 0.16, 0.4), (-7.15, 2.8, z - 0.1), "sky_mid", bevel=0.05, mirror=True)
    for y, kind, zz in ((1.35, "bomb", 0.95), (2.2, "guided", 0.95), (4.2, "ground", 0.86), (5.1, "rockets", 0.82), (6.0, "short", 0.70)):
        pylon(m, 0.3, y, z - 0.4 + max(0, y - 3.5) * 0.11, z - zz + 0.16 + max(0, y - 3.5) * 0.11, 1.4, "sky_mid")
        m.ordnance(kind, (0.4, y, z - zz + max(0, y - 3.5) * 0.11))
    m.ordnance("ground", (0.4, 4.0, z - 1.12))
    m.ordnance("ground", (0.4, 4.42, z - 1.08))
    m.cyl(0.14, 1.7, (4.0, 0.78, z - 0.55), "sky_dark", "x", seg=10)
    lights(m, 0.4, 8.6, z + 0.3, -8.1, z + 0.55)
    blade(m, 1.2, z + 0.74)
    gear(m, 4.8, 1.75, 0.3, 2.95, 1.9, 0.33, 0.48, pivot=1.8)
    m.scale(0.62)


@model("attack_firefinch")
def firefinch(m, n):
    """Jump jet: big half-round intakes, wing on the shoulders, four nozzles that turn."""
    top = two("sky_mid", "sky_light")
    z = 1.95
    m.hull(
        [
            (7.0, 0.02, 0.02, 0.02, z - 0.02),
            (6.2, 0.26, 0.26, 0.24, z),
            (5.0, 0.50, 0.54, 0.46, z + 0.06),
            (3.6, 0.66, 0.74, 0.60, z + 0.10),
            (1.8, 0.92, 0.74, 0.72, z + 0.08, 2.4),
            (-0.8, 0.88, 0.70, 0.70, z + 0.08, 2.5),
            (-3.4, 0.52, 0.50, 0.48, z + 0.14),
            (-5.8, 0.24, 0.28, 0.24, z + 0.28),
            (-7.6, 0.06, 0.08, 0.08, z + 0.36),
        ],
        nosed(6.35, top, "sky_dark"),
        seg=22,
    )
    m.cyl(0.018, 0.9, (7.4, 0, z), "steel", "x", seg=6)
    glass(
        m,
        [
            (5.35, 0.05, 0.04, 0.05, z + 0.46),
            (4.8, 0.34, 0.40, 0.1, z + 0.50),
            (3.9, 0.46, 0.72, 0.1, z + 0.56),
            (3.0, 0.42, 0.56, 0.1, z + 0.64),
            (2.0, 0.16, 0.12, 0.1, z + 0.76),
        ],
        frames=(4.3,),
    )
    m.hull([(2.3, 0.3, 0.2, 0.3, z + 0.66), (0, 0.36, 0.22, 0.4, z + 0.62), (-3.0, 0.22, 0.2, 0.3, z + 0.48)], "sky_dark", seg=12)
    m.hull(
        [
            (2.75, 0.30, 0.60, 0.62, z + 0.06, 2.4),
            (2.2, 0.42, 0.68, 0.68, z + 0.06, 2.4),
            (0.6, 0.40, 0.62, 0.62, z + 0.06, 2.4),
            (-1.4, 0.1, 0.4, 0.4, z + 0.06),
        ],
        "sky_mid",
        seg=18,
        loc=(0, 0.82, 0),
        mirror=True,
    )
    m.hull([(2.82, 0.24, 0.50, 0.52, z + 0.06, 2.4), (2.72, 0.24, 0.50, 0.52, z + 0.06, 2.4)], "hole", seg=18, fine=1, loc=(0, 0.86, 0), mirror=True)
    for x in (0.75, -1.55):
        m.cyl(0.30, 0.42, (x, 1.12, z - 0.32), "burnt", "x", r2=0.26, seg=14, mirror=True, rot=(0, 24, 14))
        m.cyl(0.23, 0.03, (x - 0.22, 1.18, z - 0.42), "hole", "x", seg=12, mirror=True, rot=(0, 24, 14))
    m.mark("jet", (-1.9, 1.2, z - 0.4))
    m.mark("jet", (-1.9, -1.2, z - 0.4))
    r, t = (1.5, -2.2, 0.6, z + 0.74, 0.30), (-1.3, -2.6, 4.6, z + 0.12, 0.08)
    m.aero([r, t], top, flap=0.74)
    band(m, r, t, 0.80, 0.92)
    m.aero([(-4.8, -6.5, 0.22, z + 0.32, 0.12), (-6.0, -6.9, 2.1, z - 0.06, 0.04)], top)
    fin(m, (-3.4, -6.4, z + 0.50, 0, 0.18), (-5.6, -6.7, z + 2.0, 0, 0.06), "sky_mid")
    pylon(m, -0.3, 1.6, z + 0.6, z + 0.0, 1.3)
    m.ordnance("rockets", (-0.2, 1.6, z - 0.22))
    pylon(m, -0.7, 2.45, z + 0.45, z - 0.05, 1.2)
    m.ordnance("guided", (-0.6, 2.45, z - 0.20), 2.6)
    pylon(m, -1.1, 3.3, z + 0.34, z - 0.08, 1.1)
    m.ordnance("bomb", (-1.0, 3.3, z - 0.22), 2.0)
    m.cyl(0.13, 2.6, (0.2, 0.42, z - 0.82), "sky_dark", "x", seg=10, mirror=True)
    m.cyl(0.04, 0.8, (1.8, 0.42, z - 0.82), "gun", "x", seg=6)
    m.mark("muzzle", (2.3, 0.42, z - 0.82))
    lights(m, -1.8, 4.62, z + 0.2, -7.5, z + 0.46)
    gear(m, 3.2, 1.35, -1.9, 0, 1.4, 0.28, 0.38, pivot=1.3)
    m.cyl(0.05, 0.9, (-1.4, 3.7, z - 0.3), "steel", seg=6, mirror=True)
    m.cyl(0.16, 0.1, (-1.4, 3.7, z - 0.78), "rubber", "y", seg=10, mirror=True)
    m.scale(0.74)


# ---------------------------------------------------------------- bombers
@model("bomber_cloudbreaker")
def cloudbreaker(m, n):
    """Huge swept-wing bomber with eight engines in four pairs."""
    top = two("night", "sky_dark")
    z = 4.3
    m.hull(
        [
            (24.0, 0.10, 0.10, 0.10, z - 0.55),
            (23.0, 0.85, 0.80, 0.85, z - 0.40),
            (20.5, 1.35, 1.45, 1.35, z),
            (15, 1.45, 1.55, 1.50, z, 2.4),
            (0, 1.45, 1.55, 1.50, z, 2.6),
            (-12, 1.35, 1.4, 1.25, z + 0.1, 2.4),
            (-20, 0.8, 0.95, 0.75, z + 0.55),
            (-24.0, 0.35, 0.42, 0.35, z + 0.9),
        ],
        nosed(23.0, top, "night2"),
        seg=26,
        fine=2,
    )
    m.box((1.5, 2.0, 0.55), (20.6, 0, z + 1.08), "glass", bevel=0.1, rot=(0, 26, 0))
    m.box((1.0, 0.05, 0.5), (19.6, 1.28, z + 0.92), "glass", bevel=0, mirror=True, rot=(-22, 0, 0))
    m.box((1.0, 1.3, 0.7), (22.2, 0, z - 1.05), "night2", bevel=0.2)
    m.ball(0.35, (22.7, 0.5, z - 1.05), "glass", seg=10, mirror=True)
    r, k, t = (8.6, -1.6, 1.2, z + 1.05, 1.15), (-1.8, -6.6, 14.0, z + 0.95, 0.55), (-11.6, -14.2, 27.5, z + 0.35, 0.20)
    m.aero([r, k, t], top, flap=0.76)
    band(m, k, t, 0.66, 0.80)
    for y, x in ((9.6, 4.0), (18.0, -3.8)):
        m.box((4.6, 0.22, 1.2), (x - 2.0, y, z + 0.35), "night", bevel=0.04, mirror=True, top=(0.8, 1), shift=(-1.0, 0))
        for d in (-0.72, 0.72):
            m.hull(
                [
                    (x + 2.1, 0.56, 0.56, 0.56, z - 0.55),
                    (x + 1.4, 0.68, 0.68, 0.68, z - 0.55),
                    (x - 1.2, 0.62, 0.62, 0.62, z - 0.5),
                    (x - 2.8, 0.36, 0.36, 0.36, z - 0.42),
                ],
                "sky_dark",
                seg=16,
                fine=2,
                loc=(0, y + d, 0),
                mirror=True,
            )
            m.cyl(0.50, 0.06, (x + 2.10, y + d, z - 0.55), "hole", "x", seg=16, mirror=True)
            m.cyl(0.15, 0.4, (x + 2.1, y + d, z - 0.55), "steel", "x", r2=0.03, seg=8, mirror=True)
            m.cyl(0.34, 0.5, (x - 2.95, y + d, z - 0.42), "burnt", "x", r2=0.40, seg=14, mirror=True)
        m.mark("jet", (x - 3.6, y, z - 0.42))
        m.mark("jet", (x - 3.6, -y, z - 0.42))
    m.hull(
        [(-6.4, 0.1, 0.1, 0.1, z + 0.1), (-8.2, 0.46, 0.46, 0.46, z + 0.1), (-11.6, 0.46, 0.46, 0.46, z + 0.1), (-14.4, 0.08, 0.08, 0.08, z + 0.1)],
        "sky_dark",
        seg=12,
        fine=2,
        loc=(0, 21.8, 0),
        mirror=True,
    )
    m.aero([(-17.6, -22.8, 0.5, z + 0.95, 0.55), (-22.4, -24.6, 8.4, z + 0.95, 0.16)], top, flap=0.7)
    fin(m, (-14.6, -22.6, z + 1.3, 0, 0.7), (-21.6, -24.2, z + 8.2, 0, 0.26), "night", (0.80, 0.92))
    m.box((8.5, 1.6, 0.06), (3.0, 0, z - 1.50), "night2", bevel=0)
    m.box((1.6, 1.2, 0.5), (11.5, 0, z + 1.5), "night2", bevel=0.18)
    pylon(m, 3.0, 5.2, z + 0.7, z - 0.2, 5.0, "night")
    for d in (-0.45, 0.45):
        m.ordnance("cruise", (3.6, 5.2 + d, z - 0.55), 5.6, r=0.30)
        m.ordnance("cruise", (2.6, 5.2 + d, z - 1.1), 5.6, r=0.30)
    for x in (16, 10, 4, -6):
        blade(m, x, z + 1.55, h=0.5)
    lights(m, -12.6, 27.6, z + 0.5, -24.0, z + 1.4)
    gear(m, 9.5, 3.0, -7.0, 1.3, 3.1, 0.62, 0.62, twin=True, pivot=3.0)
    m.scale(0.335)


@model("bomber_bear")
def bear(m, n):
    """Giant silver bomber with four engines, each turning two propellers against each other."""
    z = 4.2
    C = two("silver", "silver")
    m.hull(
        [
            (23.5, 0.30, 0.30, 0.30, z - 0.3),
            (22.6, 0.95, 0.90, 0.95, z - 0.15),
            (20.0, 1.42, 1.5, 1.42, z),
            (12, 1.45, 1.5, 1.45, z),
            (-10, 1.4, 1.42, 1.36, z),
            (-18, 0.95, 1.05, 0.9, z + 0.35),
            (-22.5, 0.55, 0.6, 0.55, z + 0.75),
            (-23.4, 0.2, 0.25, 0.25, z + 0.8),
        ],
        C,
        seg=26,
        fine=2,
    )
    m.cyl(0.10, 2.6, (24.4, 0, z + 0.1), "steel", "x", seg=8, rot=(0, -5, 0))
    m.ball(0.62, (22.9, 0, z - 0.42), "glass", seg=14)
    for i in range(6):
        a = math.radians(-60 + 24 * i)
        m.box((1.0, 0.5, 0.05), (20.8, math.sin(a) * 1.34, z + math.cos(a) * 1.38), "glass", bevel=0, rot=(-math.degrees(a), 10, 0))
    r, k, t = (7.6, 0.6, 1.2, z + 0.35, 1.1), (-1.6, -6.4, 13.0, z + 0.3, 0.62), (-9.2, -11.8, 25.2, z - 0.1, 0.22)
    m.aero([r, k, t], C, flap=0.76)
    band(m, k, t, 0.62, 0.76)
    # engine housings stretch far behind the wing and hold the wheels
    for i, (y, x) in enumerate(((6.6, 3.8), (13.6, -2.4))):
        m.hull(
            [
                (x + 3.8, 0.34, 0.34, 0.34, z - 0.05),
                (x + 3.2, 0.62, 0.60, 0.72, z - 0.08),
                (x, 0.72, 0.70, 0.95, z - 0.1),
                (x - 4.6, 0.66, 0.6, 0.8, z - 0.05),
                ((x - 9.5) if i == 0 else (x - 7.0), 0.12, 0.12, 0.14, z + 0.05),
            ],
            C,
            seg=16,
            fine=2,
            loc=(0, y, 0),
            mirror=True,
        )
        m.box((0.5, 0.8, 0.3), (x + 3.2, y, z - 0.76), "hole", bevel=0.1, mirror=True)
        m.cyl(0.16, 0.7, (x + 0.6, y + 0.72, z - 0.2), "burnt", "x", seg=8, mirror=True)
        for s in (1, -1):
            for j, dx in enumerate((3.95, 4.55)):
                name = "propeller" if (i, s, j) == (0, 1, 0) else f"propeller_{i * 4 + (0 if s > 0 else 2) + j}"
                with m.part(name, (x + dx, s * y, z - 0.05)):
                    m.cyl(0.36, 0.5, (x + dx, s * y, z - 0.05), "steel", "x", seg=12, r2=0.36 if j == 0 else 0.12)
                    for q in range(4):
                        a = 90 * q + 45 * j
                        m.box(
                            (0.07, 0.34, 2.6),
                            (x + dx, s * y - math.sin(math.radians(a)) * 1.4, z - 0.05 + math.cos(math.radians(a)) * 1.4),
                            "dark",
                            bevel=0,
                            rot=(a, 0, 0),
                        )
                        m.box(
                            (0.075, 0.35, 0.25),
                            (x + dx, s * y - math.sin(math.radians(a)) * 2.6, z - 0.05 + math.cos(math.radians(a)) * 2.6),
                            "band_yellow",
                            bevel=0,
                            rot=(a, 0, 0),
                        )
    m.aero([(-15.8, -20.4, 0.5, z + 0.75, 0.5), (-19.6, -22.0, 7.2, z + 0.75, 0.16)], C, flap=0.7)
    fin(m, (-12.8, -20.2, z + 1.2, 0, 0.7), (-19.4, -22.2, z + 7.6, 0, 0.24), "silver", (0.78, 0.92))
    m.box((1.0, 0.7, 0.7), (-23.3, 0, z + 0.85), "glass", bevel=0.15)
    m.cyl(0.05, 1.2, (-24.2, 0.2, z + 0.7), "gun", "x", seg=6, mirror=True)
    m.hull([(3.0, 0.4, 0.3, 0.5, z - 1.4), (0, 1.1, 0.4, 0.75, z - 1.4), (-3.0, 0.4, 0.3, 0.5, z - 1.4)], "radome_light", seg=16, fine=2)
    m.ordnance("cruise", (4.0, 3.4, z - 0.9), 6.0, r=0.4)
    m.ordnance("cruise", (-2.0, 9.8, z - 0.7), 6.0, r=0.4)
    for x in (15, 6, -4):
        blade(m, x, z + 1.5, h=0.6)
    lights(m, -10.4, 25.3, z, -23.6, z + 1.2)
    gear(m, 15.5, 2.9, -2.6, 6.6, 3.2, 0.6, 0.75, twin=True, tandem=True, pivot=2.9)
    m.scale(0.335)


@model("bomber_manta")
def manta(m, n):
    """Flying wing without fins: a bat-shaped body that radar cannot find."""
    z = 2.9
    C, D = "night", "night2"
    m.aero(
        [(9.6, -7.9, 0.02, z, 1.75), (6.6, -5.0, 4.6, z, 1.55), (3.1, -8.2, 9.8, z, 0.95), (-1.4, -3.95, 16.5, z, 0.42), (-7.3, -9.1, 25.3, z, 0.12)],
        two(C, D),
    )
    m.hull(
        [
            (8.0, 0.3, 0.10, 0.2, z + 0.1),
            (6.2, 1.5, 1.05, 0.4, z + 0.2),
            (3.2, 2.1, 1.55, 0.5, z + 0.2),
            (-1.0, 1.7, 1.15, 0.5, z + 0.2),
            (-5.2, 0.7, 0.35, 0.3, z + 0.15),
            (-7.4, 0.1, 0.06, 0.1, z + 0.05),
        ],
        C,
        seg=22,
    )
    m.box((1.2, 1.7, 0.5), (5.35, 0, z + 1.36), "canopy", bevel=0.12, rot=(0, 27, 0))
    m.box((1.0, 0.06, 0.46), (4.75, 1.12, z + 1.36), "canopy", bevel=0, mirror=True, rot=(-24, 0, -20))
    m.box((1.25, 0.07, 0.08), (5.35, 0, z + 1.62), D, bevel=0, rot=(0, 27, 0))
    # engines on the back: jagged intakes, flat outlets far from the edge
    m.hull(
        [(3.4, 1.15, 0.45, 0.3, z + 0.55), (2.0, 1.45, 0.75, 0.4, z + 0.55), (-1.6, 1.35, 0.60, 0.4, z + 0.5), (-4.6, 1.2, 0.10, 0.2, z + 0.35)],
        C,
        seg=18,
        loc=(0, 4.0, 0),
        mirror=True,
    )
    m.box((0.5, 1.05, 0.42), (3.35, 3.45, z + 0.82), "hole", bevel=0, mirror=True, rot=(0, 20, 26))
    m.box((0.5, 1.05, 0.42), (3.35, 4.55, z + 0.78), "hole", bevel=0, mirror=True, rot=(0, 20, -26))
    m.box((2.0, 2.0, 0.05), (-4.6, 4.1, z + 0.52), "burnt", bevel=0, mirror=True, rot=(0, -7, 0))
    m.box((0.8, 1.8, 0.06), (-3.5, 4.1, z + 0.72), "hole", bevel=0, mirror=True, rot=(0, -9, 0))
    for a, b in (((9.3, 0.35), (-7.2, 25.0)),):
        edges(m, a, b, z + 0.16, 0.30, "stealth2")
    edges(m, (-7.9, 0.2), (-4.9, 4.6), z + 0.12, 0.22, "stealth2")
    edges(m, (-4.9, 4.8), (-8.2, 9.7), z + 0.12, 0.22, "stealth2")
    edges(m, (-8.1, 10.0), (-3.9, 16.4), z + 0.10, 0.22, "stealth2")
    edges(m, (-4.0, 16.7), (-9.0, 24.5), z + 0.08, 0.22, "stealth2")
    m.plan([(-4.9, 19.0), (-6.7, 21.7), (-7.6, 21.7), (-5.8, 19.0)], 0.03, (0, 0, z + 0.17), "team2", bevel=0, mirror=True)
    m.box((6.4, 1.9, 0.05), (-0.6, 1.3, z - 0.82), D, bevel=0, mirror=True)
    m.mark("jet", (-5.6, 4.1, z + 0.5))
    m.mark("jet", (-5.6, -4.1, z + 0.5))
    m.light((-7.8, 25.2, z + 0.1), "green_lamp", 0.12)
    m.light((-7.8, -25.2, z + 0.1), "red_lamp", 0.12)
    gear(m, 5.6, 2.2, -1.6, 5.2, 2.4, 0.5, 0.6, twin=True, tandem=True, pivot=2.2)
    m.scale(0.36)


# ---------------------------------------------------------------- from the last hangar
@model("visitor_craft")
def visitor(m, n):
    """Nobody admits that it exists: a black triangle that hums."""
    z = 1.4
    m.plan([(5.2, 0), (4.9, 0.5), (-3.6, 4.6), (-4.2, 4.3), (-3.7, 0)], 0.5, (0, 0, z), "night2", bevel=0.06, top=0.72, mirror=True, shift=(-0.1, 0))
    m.plan([(5.2, 0), (4.9, 0.5), (-3.6, 4.6), (-4.2, 4.3), (-3.7, 0)], 0.36, (0, 0, z), "night", bevel=0.06, top=0.66, mirror=True, rot=(180, 0, 0))
    m.ball(1.25, (-0.6, 0, z + 0.32), "night", scale=(1.5, 1.05, 0.5), seg=22)
    m.hull(
        [(1.9, 0.1, 0.1, 0.1, z + 0.62), (1.1, 0.5, 0.34, 0.2, z + 0.60), (0, 0.56, 0.40, 0.2, z + 0.62), (-1.0, 0.2, 0.12, 0.1, z + 0.66)],
        "canopy",
        seg=16,
    )
    for x, y in ((3.9, 0), (-3.2, 3.7), (-3.2, -3.7)):
        m.cyl(0.50, 0.10, (x, y, z - 0.30), "steel", seg=20)
        m.cyl(0.38, 0.12, (x, y, z - 0.33), "screen", seg=18)
        m.mark("jet", (x, y, z - 0.4))
    m.cyl(1.05, 0.12, (-0.6, 0, z - 0.36), "steel", seg=26)
    m.cyl(0.85, 0.14, (-0.6, 0, z - 0.39), "screen", seg=24)
    m.mark("muzzle", (-0.6, 0, z - 0.5))
    for k in range(8):
        t = (k + 0.5) / 8
        m.box((0.34, 0.05, 0.05), (4.9 - 8.5 * t, 0.5 + 4.1 * t, z + 0.02), "screen", bevel=0, mirror=True, rot=(0, 0, 154))
    m.box((1.6, 0.5, 0.03), (-2.6, 1.4, z + 0.44), "team2", bevel=0, mirror=True, rot=(0, 0, -26))
    with m.part("gear", (0, 0, 1)):
        for x, y in ((2.8, 0), (-2.4, 1.9), (-2.4, -1.9)):
            m.cyl(0.06, z - 0.3, (x, y, (z - 0.3) / 2), "steel", seg=8)
            m.cyl(0.26, 0.06, (x, y, 0.03), "dark", seg=12)


# ---------------------------------------------------------------- helicopters
def rotor(m, x, y, z, r, blades=4, chord=0.5, name="rotor", start=0.0, tip="band_yellow", color="dark"):
    """Hub with hinges and thin, slightly drooping blades; the second part is the shimmering disc in flight."""
    with m.part(name, (x, y, z)):
        m.cyl(0.30, 0.22, (x, y, z), "gun", seg=14, bevel=0.04)
        m.cyl(0.16, 0.5, (x, y, z + 0.08), "steel", seg=10)
        for i in range(blades):
            a = start + 360 / blades * i
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            at = lambda q, h=0: (x + c * r * q, y + s * r * q, z + h)
            m.box((r * 0.15, 0.20, 0.14), at(0.085), "gun", bevel=0.03, rot=(0, 0, a))
            m.box((0.34, 0.34, 0.20), at(0.13), "steel", bevel=0.05, rot=(0, 0, a))
            m.box((r * 0.82, chord, 0.055), at(0.58, 0.02), color, bevel=0, rot=(3, 0.8, a))
            m.box(
                (r * 0.82, chord * 0.22, 0.075),
                (x + c * r * 0.58 - s * chord * 0.36, y + s * r * 0.58 + c * chord * 0.36, z + 0.02),
                "petal",
                bevel=0,
                rot=(3, 0.8, a),
            )
            if tip:
                m.box((r * 0.045, chord * 1.01, 0.06), at(0.965, -0.06), tip, bevel=0, rot=(3, 0.8, a))
    with m.part(name + "_blur", (x, y, z)):
        m.cyl(r * 1.0, 0.01, (x, y, z + 0.02), "dark", seg=40)


def tail_rotor(m, x, y, z, r=1.4, blades=4, chord=0.24):
    with m.part("tail_rotor", (x, y, z)):
        m.cyl(0.13, 0.34, (x, y, z), "gun", "y", seg=10)
        for i in range(blades):
            a = 360 / blades * i + 20
            q = math.radians(a)
            m.box((r * 0.9, 0.035, chord), (x + math.cos(q) * r * 0.55, y + 0.1, z + math.sin(q) * r * 0.55), "dark", bevel=0, rot=(0, -a, 0))
            m.box((r * 0.1, 0.04, chord), (x + math.cos(q) * r * 0.95, y + 0.1, z + math.sin(q) * r * 0.95), "band_yellow", bevel=0, rot=(0, -a, 0))


def bows(m, pts, w, xs, color, t=0.07):
    """Metal frames around flat cockpit glass whose side view is pts."""

    def height(x, top):
        zs = []
        for (x1, z1), (x2, z2) in zip(pts, pts[1:] + pts[:1]):
            if min(x1, x2) <= x <= max(x1, x2) and abs(x1 - x2) > 1e-4:
                zs.append(z1 + (z2 - z1) * (x - x1) / (x2 - x1))
        return (max(zs) if top else min(zs)) if zs else 0

    for x in xs:
        a, b = height(x, False), height(x, True)
        m.box((t, w * 1.03, b - a + 0.03), (x, 0, (a + b) / 2), color, bevel=0)


def rack(m, x, y, z, color="olive_dark"):
    """Four guided missiles on one hanger."""
    m.box((1.1, 0.16, 0.34), (x, y, z), color, bevel=0.03, mirror=True)
    for dy in (-0.19, 0.19):
        for dz in (-0.16, 0.16):
            m.cyl(0.09, 1.5, (x + 0.05, y + dy, z + dz - 0.1), "olive", "x", seg=9, mirror=True)
            m.cyl(0.09, 0.14, (x + 0.86, y + dy, z + dz - 0.1), "glass", "x", r2=0.05, seg=9, mirror=True)
            m.cyl(0.093, 0.05, (x + 0.5, y + dy, z + dz - 0.1), "band_yellow", "x", seg=9, mirror=True)
            for a in (45, 135):
                m.box((0.22, 0.42, 0.012), (x - 0.55, y + dy, z + dz - 0.1), "olive_dark", bevel=0, rot=(a, 0, 0), mirror=True)


def rocket_pod(m, x, y, z, r=0.21, length=1.7, color="olive"):
    m.cyl(r, length, (x, y, z), color, "x", seg=16, mirror=True, bevel=0.02)
    m.cyl(r * 0.93, 0.03, (x + length / 2 + 0.005, y, z), "hole", "x", seg=16, mirror=True)
    for i in range(13):
        a = i * 2.4
        q = r * 0.8 * math.sqrt((i + 0.4) / 13)
        m.cyl(
            r * 0.13,
            0.05,
            (x + length / 2 + 0.02, y + math.cos(a) * q, z + math.sin(a) * q),
            "steel" if i % 3 else "band_yellow",
            "x",
            seg=5,
            mirror=True,
        )


@model("heli_dragonfly")
def dragonfly(m, n):
    """Tandem two-seat gunship: slim, stepped cockpit, gun below the nose, missiles on stub wings."""
    C, D, z = "olive", "olive_dark", 2.0
    m.hull(
        [
            (5.7, 0.22, 0.20, 0.26, z - 0.15, 2.6),
            (5.1, 0.42, 0.40, 0.48, z - 0.08, 3),
            (3.2, 0.52, 0.50, 0.66, z, 3.4),
            (0.4, 0.60, 0.86, 0.72, z + 0.05, 3.2),
            (-2.2, 0.54, 0.84, 0.56, z + 0.15, 3),
            (-4.0, 0.32, 0.46, 0.36, z + 0.35, 2.6),
            (-7.2, 0.20, 0.26, 0.26, z + 0.62, 2.4),
            (-8.6, 0.14, 0.22, 0.2, z + 0.75),
        ],
        C,
        seg=20,
    )
    P = [(5.0, z + 0.30), (4.05, z + 1.02), (3.15, z + 1.10), (2.75, z + 1.58), (1.55, z + 1.66), (0.75, z + 1.05), (0.75, z + 0.30)]
    m.prism(P, 0.90, (0, 0, 0), "glass", bevel=0.04, taper=0.80)
    bows(m, P, 0.92, (4.05, 3.15, 2.72, 1.62), D)
    m.box((3.9, 0.94, 0.07), (2.9, 0, z + 0.42), D, bevel=0.01)
    for x, h in ((3.55, 0.62), (1.95, 1.18)):
        m.pilot((x, 0, z + h - 0.28), k=0.8)
    # sensors in the nose, gun below
    m.box((0.5, 0.74, 0.34), (5.75, 0, z - 0.02), D, bevel=0.08)
    m.cyl(0.24, 0.5, (5.98, 0.30, z - 0.02), "gun", seg=14)
    m.cyl(0.24, 0.5, (5.98, -0.30, z - 0.02), "gun", seg=14)
    m.box((0.03, 0.28, 0.26), (6.22, 0.30, z - 0.02), "glass", bevel=0)
    m.box((0.03, 0.28, 0.26), (6.22, -0.30, z - 0.02), "screen", bevel=0)
    m.ball(0.17, (5.9, 0, z + 0.34), "gun", seg=10)
    m.hull(
        [(4.5, 0.06, 0.1, 0.1, z - 0.52), (3.9, 0.22, 0.32, 0.22, z - 0.48), (0.6, 0.25, 0.34, 0.24, z - 0.48), (-0.4, 0.08, 0.12, 0.12, z - 0.45)],
        C,
        seg=12,
        loc=(0, 0.60, 0),
        mirror=True,
    )
    with m.part("turret", (3.6, 0, z - 0.8)):
        m.box((0.6, 0.3, 0.34), (3.6, 0, z - 0.86), "gun", bevel=0.05)
        m.cyl(0.055, 1.9, (4.6, 0, z - 0.98), "gun", "x", seg=8)
        m.cyl(0.085, 0.2, (5.45, 0, z - 0.98), "dark", "x", seg=8)
        m.box((0.5, 0.5, 0.1), (3.6, 0, z - 0.66), D, bevel=0.02)
        m.mark("muzzle", (5.7, 0, z - 0.98))
    # engines with cooled exhausts
    m.hull(
        [
            (1.15, 0.30, 0.32, 0.32, z + 1.02, 2.6),
            (0.8, 0.40, 0.42, 0.40, z + 1.02, 2.8),
            (-1.2, 0.40, 0.40, 0.38, z + 1.02, 2.8),
            (-2.0, 0.30, 0.32, 0.32, z + 1.02),
        ],
        D,
        seg=16,
        loc=(0, 0.98, 0),
        mirror=True,
    )
    m.cyl(0.26, 0.05, (1.16, 0.98, z + 1.02), "hole", "x", seg=14, mirror=True)
    m.cyl(0.1, 0.22, (1.2, 0.98, z + 1.02), "steel", "x", r2=0.02, seg=8, mirror=True)
    m.box((1.0, 0.34, 0.52), (-2.1, 1.20, z + 1.06), "burnt", bevel=0.08, mirror=True, rot=(0, 0, -20))
    m.box((0.05, 0.24, 0.4), (-2.62, 1.36, z + 1.06), "hole", bevel=0, mirror=True, rot=(0, 0, -20))
    m.mark("smoke", (-2.8, 1.3, z + 1.1))
    m.box((3.4, 0.8, 0.42), (-0.6, 0, z + 1.06), D, bevel=0.12, top=(0.8, 0.7))
    m.box((1.0, 0.5, 0.5), (0.1, 0, z + 1.38), D, bevel=0.1, top=(0.6, 0.6))
    # stub wings with weapons
    m.aero([(0.95, -0.35, 0.5, z + 0.22, 0.20), (0.75, -0.30, 2.65, z + 0.16, 0.14)], C)
    m.box((0.34, 0.05, 0.16), (0.3, 2.68, z + 0.18), "team", bevel=0, mirror=True)
    m.box((0.7, 0.1, 0.3), (0.25, 1.55, z + 0.02), D, bevel=0.02, mirror=True)
    m.box((0.7, 0.1, 0.3), (0.25, 2.25, z), D, bevel=0.02, mirror=True)
    rocket_pod(m, 0.3, 1.55, z - 0.30)
    rack(m, 0.15, 2.28, z - 0.22)
    # tail
    m.prism([(-7.0, z + 0.7), (-8.3, z + 2.55), (-9.05, z + 2.55), (-8.75, z + 0.62)], 0.20, (0, 0, 0), C, bevel=0.04)
    m.prism([(-8.02, z + 2.1), (-8.3, z + 2.5), (-9.0, z + 2.5), (-8.95, z + 2.1)], 0.215, (0, 0, 0), "team", bevel=0)
    m.aero([(-7.9, -8.8, 0.1, z + 0.72, 0.12), (-8.0, -8.75, 1.62, z + 0.72, 0.08)], C)
    tail_rotor(m, -8.55, 0.34, z + 2.3, 1.38)
    m.box((0.05, 0.03, 0.5), (-6.0, 0.24, z + 0.6), "team2", bevel=0, mirror=True)
    m.cyl(0.07, 0.9, (2.1, 1.0, z - 0.95), "steel", seg=8, mirror=True, rot=(-14, 18, 0))
    m.box((1.2, 0.16, 0.2), (1.6, 0.75, z - 0.72), C, bevel=0.05, mirror=True, rot=(0, 24, 0))
    m.wheel(0.34, 0.24, (2.3, 1.12, 0.34))
    m.cyl(0.05, 1.0, (-8.1, 0, z - 0.0), "steel", seg=6, rot=(0, -14, 0))
    m.cyl(0.2, 0.14, (-8.25, 0, 0.72 + z - 1.5), "rubber", "y", seg=12)
    m.cyl(0.1, 0.15, (-8.25, 0, 0.72 + z - 1.5), "steel", "y", seg=8)
    blade(m, -3.4, z + 0.85, color=D)
    blade(m, -5.0, z + 0.82, color=D)
    m.antenna((-2.6, 0, z + 0.9), 0.9)
    lights(m, 0.5, 2.72, z + 0.25, -9.0, z + 2.6)
    rotor(m, 0.1, 0, z + 2.02, 7.2, 4, 0.52, start=33)
    m.scale(0.60)


@model("heli_gryphon")
def gryphon(m, n):
    """Heavy assault helicopter: two bubble cockpits one above the other, drooping wings, room for eight soldiers."""
    z = 2.15
    C = patches("east_green", "east_brown", "east_belly", 1.5, 2.2, 0.3)
    D = "olive_dark"
    m.hull(
        [
            (6.7, 0.20, 0.16, 0.22, z - 0.42),
            (6.2, 0.46, 0.36, 0.44, z - 0.36),
            (4.9, 0.62, 0.52, 0.72, z - 0.20, 2.4),
            (3.0, 0.76, 0.80, 0.90, z, 2.7),
            (0.2, 0.90, 1.02, 0.98, z + 0.02, 2.8),
            (-2.4, 0.74, 0.92, 0.78, z + 0.18, 2.6),
            (-4.4, 0.34, 0.46, 0.40, z + 0.62),
            (-8.2, 0.20, 0.26, 0.26, z + 0.92),
            (-9.4, 0.16, 0.2, 0.2, z + 1.0),
        ],
        C,
        seg=22,
    )
    for x, h, s in ((5.0, 0.30, 0.60), (3.5, 0.92, 0.64)):
        m.ball(s, (x, 0, z + h - 0.06), "glass", scale=(1.30, 0.92, 0.95), seg=16)
        m.hull([(x + 0.06, s * 0.94, s * 0.97, 0.1, z + h - 0.06), (x - 0.02, s * 0.94, s * 0.97, 0.1, z + h - 0.06)], D, seg=16, fine=1)
        m.pilot((x - 0.1, 0, z + h - 0.4), k=0.8)
    m.box((0.24, 0.5, 0.22), (5.72, 0, z + 0.16), "glass", bevel=0.04, rot=(0, -20, 0))
    m.box((1.2, 0.05, 1.35), (0.9, 0.90, z + 0.02), D, bevel=0.02, mirror=True)
    for i in range(3):
        m.cyl(0.20, 0.06, (-0.35 - i * 0.62, 0.88 - i * 0.05, z + 0.34), "glass", "y", seg=14, mirror=True)
    # engines side by side on the roof
    m.hull(
        [(2.3, 0.30, 0.32, 0.30, z + 1.28), (1.9, 0.42, 0.42, 0.38, z + 1.28), (-1.4, 0.42, 0.40, 0.38, z + 1.25), (-2.4, 0.3, 0.3, 0.3, z + 1.2)],
        C,
        seg=16,
        loc=(0, 0.46, 0),
        mirror=True,
    )
    m.ball(0.34, (2.36, 0.46, z + 1.28), "gun", seg=12, mirror=True)
    m.box((3.4, 0.9, 0.5), (-1.4, 0, z + 1.42), C, bevel=0.14, top=(0.7, 0.7))
    m.cyl(0.25, 0.55, (-1.6, 0.98, z + 1.25), "burnt", "y", seg=14, mirror=True)
    m.cyl(0.21, 0.06, (-1.6, 1.26, z + 1.25), "hole", "y", seg=12, mirror=True)
    m.mark("smoke", (-1.8, 1.4, z + 1.3))
    m.aero([(1.5, -0.9, 0.8, z + 0.30, 0.30), (0.8, -0.85, 3.2, z - 0.55, 0.16)], C)
    m.box((1.5, 0.08, 0.55), (0.0, 3.24, z - 0.78), D, bevel=0.02, mirror=True)
    for y, h in ((1.65, -0.28), (2.40, -0.54)):
        m.box((0.8, 0.09, 0.3), (0.2, y, z + h), D, bevel=0.02, mirror=True)
        rocket_pod(m, 0.2, y, z + h - 0.42, 0.25, 2.0, "east_green")
    for h in (-0.92, -1.14):
        m.cyl(0.085, 1.9, (0.1, 3.36, z + h), "olive", "x", seg=9, mirror=True)
        m.cyl(0.085, 0.16, (1.13, 3.36, z + h), "band_red", "x", r2=0.03, seg=9, mirror=True)
    # tail
    m.prism([(-8.0, z + 0.85), (-9.6, z + 2.95), (-10.5, z + 2.95), (-10.0, z + 0.8)], 0.26, (0, 0, 0), C, bevel=0.05)
    m.prism([(-9.25, z + 2.45), (-9.62, z + 2.9), (-10.45, z + 2.9), (-10.36, z + 2.45)], 0.275, (0, 0, 0), "team", bevel=0)
    m.aero([(-7.6, -8.9, 0.15, z + 0.98, 0.16), (-7.9, -8.8, 1.75, z + 1.02, 0.08)], C)
    tail_rotor(m, -10.05, 0.38, z + 2.75, 1.75, 3, 0.30)
    m.box((0.06, 0.03, 0.55), (-6.4, 0.27, z + 0.82), "team2", bevel=0, mirror=True)
    with m.part("turret", (5.7, 0, z - 0.8)):
        m.ball(0.30, (5.75, 0, z - 0.84), "gun", seg=12)
        m.cyl(0.13, 1.2, (6.5, 0, z - 0.94), "gun", "x", seg=10)
        m.cyl(0.15, 0.1, (7.0, 0, z - 0.94), "dark", "x", seg=10)
        m.mark("muzzle", (7.3, 0, z - 0.94))
    m.box((0.6, 0.22, 0.22), (4.8, 0.48, z - 0.66), D, bevel=0.05, mirror=True)
    m.cyl(0.06, 0.9, (4.0, 0, z - 1.25), "steel", seg=8)
    m.wheel(0.28, 0.18, (4.05, 0.16, 0.28))
    m.cyl(0.08, 1.0, (-1.2, 1.15, z - 1.15), "steel", seg=8, mirror=True, rot=(16, 0, 0))
    m.wheel(0.42, 0.28, (-1.2, 1.32, 0.42))
    m.cyl(0.05, 1.2, (-8.9, 0, z + 0.4), "steel", seg=6, rot=(0, 24, 0))
    blade(m, -5.2, z + 1.15, color=D)
    lights(m, 0, 3.3, z - 0.5, -10.4, z + 3.0)
    rotor(m, 0.1, 0, z + 2.35, 8.5, 5, 0.58, start=18, tip="band_yellow")
    m.scale(0.58)


@model("heli_gadfly")
def gadfly(m, n):
    """Small egg-shaped scout helicopter with a gun and rockets on a plank."""
    z = 1.45
    C, D = "night", "night2"
    m.hull(
        [
            (2.15, 0.10, 0.10, 0.10, z - 0.05),
            (1.85, 0.44, 0.40, 0.46, z - 0.02),
            (1.1, 0.68, 0.74, 0.72, z + 0.04),
            (0.1, 0.74, 0.92, 0.78, z + 0.08),
            (-0.9, 0.62, 0.80, 0.60, z + 0.18),
            (-1.7, 0.30, 0.40, 0.30, z + 0.42),
            (-2.4, 0.17, 0.2, 0.18, z + 0.55),
            (-4.6, 0.11, 0.13, 0.13, z + 0.72),
        ],
        lambda c, n: "glass" if (c.x > 0.55 and c.z > z - 0.28 and not (abs(c.y) < 0.05)) else C,
        seg=24,
        fine=4,
    )
    m.hull([(1.98, 0.06, 0.60, 0.4, z), (1.4, 0.06, 0.78, 0.4, z), (0.6, 0.06, 0.98, 0.4, z)], D, seg=8, fine=2)
    m.box((0.06, 1.46, 1.3), (0.52, 0, z + 0.2), D, bevel=0.05)
    m.box((1.0, 0.05, 0.62), (-0.1, 0.76, z + 0.18), "hole", bevel=0.02, mirror=True)
    m.pilot((0.75, 0.3, z - 0.2), k=0.8)
    m.pilot((0.75, -0.3, z - 0.2), k=0.8)
    m.box((1.3, 0.6, 0.34), (-0.35, 0, z + 0.98), C, bevel=0.12, top=(0.7, 0.7))
    m.cyl(0.13, 0.4, (-1.5, 0, z + 0.08), "burnt", "x", seg=10)
    m.cyl(0.1, 0.05, (-1.71, 0, z + 0.08), "hole", "x", seg=10)
    m.prism([(-3.9, z + 0.3), (-4.5, z + 1.85), (-4.95, z + 1.85), (-4.9, z + 0.3)], 0.07, (0, 0, 0), C, bevel=0.01)
    m.prism([(-4.40, z + 1.55), (-4.5, z + 1.82), (-4.93, z + 1.82), (-4.92, z + 1.55)], 0.08, (0, 0, 0), "team", bevel=0)
    m.box((0.42, 1.5, 0.04), (-4.55, 0, z + 1.88), C, bevel=0)
    m.box((0.4, 0.04, 0.28), (-4.55, 0.74, z + 1.86), "team2", bevel=0, mirror=True)
    tail_rotor(m, -4.6, 0.2, z + 0.85, 0.68, 2, 0.14)
    m.box((0.32, 3.0, 0.10), (0.2, 0, z - 0.52), D, bevel=0.02)
    rocket_pod(m, 0.25, 1.42, z - 0.76, 0.14, 1.5, "olive")
    m.cyl(0.09, 1.5, (0.9, 0.98, z - 0.62), "gun", "x", seg=9, mirror=True)
    m.cyl(0.11, 0.5, (0.2, 0.98, z - 0.62), "dark", "x", seg=9, mirror=True)
    m.mark("muzzle", (1.8, 0.98, z - 0.62))
    m.cyl(0.045, 3.0, (0.25, 0.95, 0.07), "steel", "x", seg=8, mirror=True)
    m.cyl(0.045, 0.5, (1.9, 0.95, 0.17), "steel", "x", seg=8, mirror=True, rot=(0, -28, 0))
    for x in (0.95, -0.45):
        m.cyl(0.04, 1.05, (x, 0.80, z - 0.93), "steel", seg=6, mirror=True, rot=(-20, 0, 0))
    m.ball(0.12, (1.9, 0, z - 0.42), "glass", seg=8)
    lights(m, 0, 0.78, z + 0.5, -4.95, z + 1.2)
    rotor(m, -0.05, 0, z + 1.42, 4.15, 6, 0.19, start=12)
    m.scale(0.82)


@model("heli_stork")
def stork(m, n):
    """Heavy transport with two big rotors that turn against each other."""
    z = 1.95
    C, D = "olive", "olive_dark"
    m.hull(
        [
            (7.7, 0.40, 0.34, 0.40, z - 0.35, 2.6),
            (7.2, 0.92, 0.74, 0.80, z - 0.20, 3),
            (6.0, 1.22, 1.06, 1.12, z, 4),
            (4.5, 1.26, 1.16, 1.20, z, 5),
            (-4.8, 1.26, 1.16, 1.20, z, 5),
            (-6.8, 1.20, 1.14, 0.50, z + 0.1, 4.5),
            (-7.6, 0.95, 1.0, 0.1, z + 0.25, 4),
        ],
        C,
        seg=24,
    )
    m.prism([(7.62, z + 0.02), (6.85, z + 0.86), (6.0, z + 1.12), (5.95, z + 0.3), (6.9, z - 0.05)], 1.96, (0, 0, 0), "glass", bevel=0.05, taper=0.84)
    m.box((1.9, 0.10, 0.10), (6.75, 0, z + 0.60), D, bevel=0.01, rot=(0, 46, 0))
    m.box((0.10, 2.0, 0.10), (6.88, 0, z + 0.84), D, bevel=0.01)
    m.box((0.9, 0.05, 0.55), (6.0, 1.21, z + 0.42), "glass", bevel=0.02, mirror=True, rot=(0, 0, 0))
    m.box((0.7, 0.05, 0.4), (7.1, 0.86, z - 0.35), "glass", bevel=0.02, mirror=True, rot=(0, 0, -36))
    # front pylon and the tall rear one
    m.hull(
        [
            (6.2, 0.30, 0.10, 0.2, z + 1.15, 2.6),
            (5.0, 0.62, 0.80, 0.2, z + 1.15, 2.8),
            (3.8, 0.60, 0.92, 0.2, z + 1.15, 2.8),
            (2.0, 0.34, 0.28, 0.2, z + 1.15, 2.6),
            (0.6, 0.3, 0.14, 0.2, z + 1.15, 2.6),
        ],
        C,
        seg=16,
    )
    m.box((7.6, 0.55, 0.26), (-1.2, 0, z + 1.24), D, bevel=0.08)
    m.prism([(-3.2, z + 1.0), (-5.2, z + 2.75), (-6.4, z + 2.95), (-7.9, z + 2.85), (-7.9, z + 1.0)], 0.86, (0, 0, 0), C, bevel=0.22, taper=0.7)
    m.prism([(-7.0, z + 2.05), (-6.8, z + 2.6), (-7.93, z + 2.6), (-7.93, z + 2.05)], 0.885, (0, 0, 0), "team", bevel=0)
    m.hull(
        [
            (-4.0, 0.34, 0.36, 0.36, z + 1.55),
            (-4.4, 0.46, 0.46, 0.46, z + 1.55),
            (-6.6, 0.44, 0.44, 0.44, z + 1.55),
            (-7.3, 0.32, 0.32, 0.32, z + 1.55),
        ],
        D,
        seg=16,
        loc=(0, 1.05, 0),
        mirror=True,
    )
    m.ball(0.34, (-3.95, 1.05, z + 1.55), "gun", seg=12, mirror=True)
    m.cyl(0.32, 0.5, (-7.5, 1.05, z + 1.55), "burnt", "x", seg=14, mirror=True)
    m.cyl(0.26, 0.06, (-7.76, 1.05, z + 1.55), "hole", "x", seg=12, mirror=True)
    m.mark("smoke", (-7.9, 1.05, z + 1.6))
    # fuel tanks along the sides, round windows, open ramp
    m.hull(
        [
            (4.1, 0.10, 0.2, 0.2, z - 0.72),
            (3.3, 0.42, 0.50, 0.46, z - 0.72, 3),
            (-3.4, 0.42, 0.50, 0.46, z - 0.72, 3),
            (-4.4, 0.1, 0.2, 0.2, z - 0.72),
        ],
        C,
        seg=14,
        fine=2,
        loc=(0, 1.42, 0),
        mirror=True,
    )
    for x in (3.3, 1.6, -0.1, -1.8, -3.5):
        m.cyl(0.21, 0.05, (x, 1.265, z + 0.42), "glass", "y", seg=14, mirror=True)
        m.cyl(0.25, 0.03, (x, 1.262, z + 0.42), D, "y", seg=14, mirror=True)
    m.box((1.0, 0.05, 1.55), (4.75, 1.255, z - 0.1), "hole", bevel=0.02, mirror=True)
    m.box((0.9, 0.06, 0.7), (4.75, 1.27, z - 0.55), D, bevel=0.02, mirror=True)
    m.box((1.9, 2.1, 0.10), (-7.5, 0, z - 0.78), D, bevel=0.02, rot=(0, -24, 0))
    m.box((0.08, 2.0, 1.2), (-6.9, 0, z - 0.05), "hole", bevel=0)
    m.box((0.9, 0.04, 0.5), (0.6, 1.285, z + 0.82), "team", bevel=0, mirror=True)
    m.machine_gun((4.75, 1.3, z - 0.2), 0.8)
    m.mark("muzzle", (5.9, 1.4, z + 0.02))
    m.cyl(0.05, 1.0, (1.5, 1.4, z + 0.98), "steel", "x", seg=6, mirror=True)
    m.wheel(0.34, 0.24, (3.4, 1.45, 0.34))
    m.wheel(0.34, 0.24, (3.4, 1.12, 0.34))
    m.wheel(0.34, 0.24, (-4.4, 1.45, 0.34))
    m.cyl(0.09, 0.6, (3.4, 1.28, 0.7), "steel", seg=8, mirror=True)
    m.cyl(0.09, 0.6, (-4.4, 1.45, 0.7), "steel", seg=8, mirror=True)
    lights(m, 0, 1.9, z - 0.6, -7.95, z + 2.4)
    m.cyl(0.22, 0.6, (4.6, 0, z + 2.1), "gun", seg=10)
    m.cyl(0.22, 0.5, (-6.4, 0, z + 3.05), "gun", seg=10)
    rotor(m, 4.6, 0, z + 2.45, 8.9, 3, 0.80, start=20)
    rotor(m, -6.4, 0, z + 3.35, 8.9, 3, 0.80, name="rotor_2", start=80)
    m.scale(0.52)


# ---------------------------------------------------------------- drones
def propeller(m, x, z, r=0.6, y=0, blades=3, name="propeller"):
    with m.part(name, (x, y, z)):
        m.cyl(0.13, 0.36, (x - 0.05, y, z), "gun", "x", r2=0.04, seg=10, rot=(0, 180, 0))
        for i in range(blades):
            a = 360 / blades * i
            q = math.radians(a)
            m.box((0.05, 0.17, r * 0.94), (x, y - math.sin(q) * r * 0.5, z + math.cos(q) * r * 0.5), "dark", bevel=0, rot=(a, 0, 0))
            m.box((0.055, 0.175, r * 0.1), (x, y - math.sin(q) * r * 0.94, z + math.cos(q) * r * 0.94), "band_yellow", bevel=0, rot=(a, 0, 0))


@model("drone_albatross")
def albatross(m, n):
    """Reconnaissance drone for a whole day in the air: whale-shaped head, very long white wings, engine on its back."""
    z = 1.75
    C, W = "sky_dark", "round"
    m.hull(
        [
            (6.6, 0.06, 0.06, 0.06, z - 0.1),
            (6.0, 0.56, 0.62, 0.50, z),
            (4.4, 0.82, 1.02, 0.66, z + 0.02),
            (2.4, 0.74, 0.86, 0.66, z),
            (-1.0, 0.62, 0.62, 0.60, z),
            (-4.4, 0.50, 0.5, 0.5, z + 0.05),
            (-6.6, 0.24, 0.26, 0.26, z + 0.15),
        ],
        C,
        seg=22,
    )
    m.cyl(0.02, 0.9, (6.9, 0, z - 0.1), "steel", "x", seg=6)
    m.hull(
        [(-1.9, 0.46, 0.50, 0.3, z + 0.84), (-2.4, 0.58, 0.62, 0.3, z + 0.84), (-5.0, 0.50, 0.54, 0.3, z + 0.84), (-6.6, 0.36, 0.38, 0.3, z + 0.84)],
        C,
        seg=18,
    )
    m.cyl(0.43, 0.05, (-1.92, 0, z + 0.92), "hole", "x", seg=16)
    m.exhaust(-7.0, 0, z + 0.86, 0.34, 0.7, mirror=False)
    r, t = (0.7, -1.2, 0.5, z - 0.34, 0.24), (-0.95, -1.6, 19.6, z - 0.02, 0.06)
    m.aero([r, t], W, flap=0.78)
    band(m, r, t, 0.80, 0.87)
    m.aero([(-4.6, -6.6, 0.3, z + 0.4, 0.16), (-6.3, -7.3, 2.0, z + 2.3, 0.06)], W, flap=0.72)
    band(m, (-4.6, -6.6, 0.3, z + 0.4, 0.16), (-6.3, -7.3, 2.0, z + 2.3, 0.06), 0.78, 0.94)
    m.hull(
        [(3.2, 0.2, 0.1, 0.16, z - 0.62), (2.4, 0.4, 0.2, 0.32, z - 0.62), (0.9, 0.4, 0.2, 0.32, z - 0.62), (0.2, 0.1, 0.1, 0.1, z - 0.6)],
        "sky_mid",
        seg=14,
    )
    m.ball(0.34, (4.7, 0, z - 0.66), "glass", seg=14)
    m.light((-1.2, 19.6, z), "green_lamp", 0.10)
    m.light((-1.2, -19.6, z), "red_lamp", 0.10)
    blade(m, 1.0, z + 0.74)
    gear(m, 4.2, 1.2, -1.6, 1.6, 1.35, 0.26, 0.36, twin=True, pivot=1.2)
    m.scale(0.31)


@model("drone_kite")
def kite(m, n):
    """Armed propeller drone with an upturned tail."""
    z = 1.35
    C = "sky_light"
    m.hull(
        [
            (4.1, 0.06, 0.06, 0.06, z + 0.06),
            (3.7, 0.36, 0.44, 0.32, z + 0.08),
            (2.7, 0.44, 0.60, 0.38, z + 0.06),
            (1.2, 0.38, 0.42, 0.38, z),
            (-1.6, 0.34, 0.34, 0.34, z),
            (-3.6, 0.30, 0.32, 0.32, z + 0.02),
            (-4.2, 0.2, 0.22, 0.22, z + 0.04),
        ],
        C,
        seg=20,
    )
    r, t = (0.65, -0.45, 0.3, z + 0.18, 0.16), (0.15, -0.35, 8.5, z + 0.42, 0.05)
    m.aero([r, t], C, flap=0.76)
    band(m, r, t, 0.78, 0.86)
    for s in (1,):
        m.aero([(-3.1, -4.0, 0.15, z - 0.1, 0.10), (-3.6, -4.2, 1.65, z - 1.05, 0.04)], C, flap=0.7)
    fin(m, (-2.9, -4.1, z + 0.25, 0, 0.12), (-3.7, -4.3, z + 1.3, 0, 0.05), C, (0.66, 0.90))
    m.box((0.8, 0.34, 0.24), (-2.3, 0, z + 0.42), "sky_mid", bevel=0.08)
    m.box((0.05, 0.24, 0.14), (-1.89, 0, z + 0.42), "hole", bevel=0)
    m.ball(0.26, (3.0, 0, z - 0.46), "glass", seg=14)
    m.cyl(0.28, 0.14, (3.0, 0, z - 0.32), "sky_mid", seg=14)
    m.box((0.6, 0.3, 0.1), (3.95, 0, z - 0.1), "gun", bevel=0.03)
    for y in (1.4, 2.2):
        m.box((0.5, 0.06, 0.22), (0.05, y, z + 0.06), "sky_mid", bevel=0.01, mirror=True)
        m.ordnance("ground", (0.1, y, z - 0.16), 1.64, r=0.09)
    m.mark("muzzle", (1.0, 1.4, z - 0.16))
    m.light((-0.1, 8.5, z + 0.44), "green_lamp", 0.06)
    m.light((-0.1, -8.5, z + 0.44), "red_lamp", 0.06)
    blade(m, 1.4, z + 0.40)
    propeller(m, -4.42, z + 0.04, 1.1, blades=2)
    gear(m, 2.6, 1.05, -0.5, 0.75, 1.1, 0.18, 0.24, pivot=1.05)
    m.scale(0.52)


@model("drone_condor")
def condor(m, n):
    """Heavy strike drone with six weapons below its wings."""
    z = 1.75
    C, D = "sky_mid", "sky_light"
    m.hull(
        [
            (5.3, 0.08, 0.08, 0.08, z + 0.06),
            (4.8, 0.48, 0.56, 0.42, z + 0.10),
            (3.6, 0.58, 0.78, 0.50, z + 0.08),
            (1.8, 0.50, 0.56, 0.50, z),
            (-1.6, 0.46, 0.46, 0.46, z),
            (-4.0, 0.42, 0.46, 0.44, z + 0.02),
            (-5.0, 0.26, 0.3, 0.3, z + 0.06),
        ],
        two(C, D),
        seg=22,
    )
    r, t = (0.95, -0.75, 0.4, z + 0.20, 0.24), (0.15, -0.50, 10.0, z + 0.55, 0.07)
    m.aero([r, t], two(C, D), flap=0.76)
    band(m, r, t, 0.80, 0.87)
    m.aero([(-3.5, -4.9, 0.2, z + 0.2, 0.14), (-4.4, -5.1, 2.4, z + 2.25, 0.05)], C, flap=0.7)
    band(m, (-3.5, -4.9, 0.2, z + 0.2, 0.14), (-4.4, -5.1, 2.4, z + 2.25, 0.05), 0.74, 0.92)
    fin(m, (-3.9, -4.9, z - 0.3, 0, 0.1), (-4.5, -5.0, z - 1.25, 0, 0.05), C, None)
    m.box((1.3, 0.46, 0.34), (-2.7, 0, z + 0.54), D, bevel=0.1)
    m.box((0.05, 0.34, 0.2), (-2.04, 0, z + 0.56), "hole", bevel=0)
    m.ball(0.33, (4.0, 0, z - 0.62), "glass", seg=16)
    m.cyl(0.36, 0.16, (4.0, 0, z - 0.44), C, seg=16)
    m.hull(
        [(2.2, 0.1, 0.1, 0.1, z - 0.52), (1.8, 0.26, 0.1, 0.18, z - 0.52), (0.2, 0.26, 0.1, 0.18, z - 0.52), (-0.2, 0.1, 0.1, 0.1, z - 0.52)],
        "radome_light",
        seg=12,
    )
    pylon(m, 0.2, 1.7, z + 0.2, z - 0.12, 1.2, C)
    m.ordnance("guided", (0.2, 1.7, z - 0.30), 3.1, r=0.16)
    pylon(m, 0.15, 2.9, z + 0.24, z - 0.04, 1.1, C)
    m.ordnance("ground", (0.2, 2.72, z - 0.18), 1.7, r=0.09)
    m.ordnance("ground", (0.2, 3.08, z - 0.18), 1.7, r=0.09)
    pylon(m, 0.1, 4.3, z + 0.28, z + 0.06, 0.9, C)
    m.ordnance("ground", (0.15, 4.3, z - 0.08), 1.7, r=0.09)
    m.mark("muzzle", (1.4, 2.9, z - 0.2))
    m.light((-0.2, 10.0, z + 0.57), "green_lamp", 0.07)
    m.light((-0.2, -10.0, z + 0.57), "red_lamp", 0.07)
    blade(m, 1.6, z + 0.56)
    propeller(m, -5.25, z + 0.06, 1.45, blades=4)
    gear(m, 3.5, 1.35, -0.6, 1.0, 1.45, 0.22, 0.32, pivot=1.35)
    m.scale(0.56)


@model("drone_swarm")
def thornbug(m, n):
    """Cheap one-way drone: a flying wedge with a charge in the nose and a buzzing engine behind."""
    z = 0.42
    C = "sky_light"
    m.aero([(1.55, -1.25, 0.0, z, 0.26), (1.0, -1.25, 0.32, z, 0.20), (-0.75, -1.35, 1.75, z, 0.06)], two(C, "sky_belly"))
    m.hull(
        [
            (2.1, 0.03, 0.03, 0.03, z),
            (1.75, 0.17, 0.19, 0.17, z),
            (0.8, 0.21, 0.24, 0.2, z),
            (-1.0, 0.19, 0.22, 0.18, z),
            (-1.5, 0.13, 0.14, 0.14, z),
        ],
        C,
        seg=16,
    )
    m.cyl(0.174, 0.06, (1.7, 0, z), "band_red", "x", seg=14)
    m.aero([(-0.6, -1.4, -0.34, 0, 0.05), (-0.95, -1.45, 0.46, 0, 0.03)], C, up=True, loc=(0, 1.72, z), mirror=True)
    m.aero([(-0.86, -1.44, 0.22, 0, 0.05), (-0.95, -1.45, 0.44, 0, 0.04)], "team", up=True, loc=(0, 1.72, z), mirror=True, rough=True)
    m.box((0.32, 0.3, 0.2), (-1.45, 0, z + 0.12), "gun", bevel=0.04)
    m.cyl(0.05, 0.34, (-1.45, 0.22, z + 0.1), "steel", "y", seg=8, mirror=True)
    with m.part("propeller", (-1.72, 0, z)):
        m.cyl(0.06, 0.12, (-1.7, 0, z), "gun", "x", seg=8)
        m.box((0.03, 0.08, 0.9), (-1.74, 0, z), "wood", bevel=0, rot=(24, 0, 0))
    m.box((0.6, 0.5, 0.02), (0.2, 0.45, z + 0.115), "team2", bevel=0, mirror=True, rot=(0, 0, -30))
    m.scale(0.58)
