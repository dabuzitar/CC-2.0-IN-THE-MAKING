"""
Soldiers, drawn a little larger than life so they stay readable from above.
Parts: body, leg_l, leg_r (swing while walking) and gun (arms with the weapon, follow the aim).
Every file holds one soldier; the game shows teams of one to three (see UnitRenderer).
"""

import math
from kit import model

HIP, SHOULDER, HEAD = 0.92, 1.44, 1.68


def body(m, cloth="camo", vest="camo2", helmet="camo2", pack=True, face=True, legs="camo"):
    m.box((0.24, 0.36, 0.2), (0, 0, HIP + 0.02), legs, bevel=0.05)
    m.loft(
        [(HIP + 0.05, 0.13, 0.19, 0), (HIP + 0.28, 0.15, 0.21, 0), (SHOULDER - 0.04, 0.15, 0.25, 0), (SHOULDER + 0.07, 0.08, 0.12, 0)],
        cloth,
        axis="z",
        seg=10,
        square=3,
    )
    m.box((0.32, 0.44, 0.36), (0.01, 0, HIP + 0.33), vest, bevel=0.06)
    m.box((0.1, 0.34, 0.13), (0.18, 0, HIP + 0.2), vest, bevel=0.03)
    for s in (-1, 1):
        m.box((0.12, 0.11, 0.16), (0.17, s * 0.13, HIP + 0.22), vest, bevel=0.03)
    m.cyl(0.06, 0.12, (0, 0, SHOULDER + 0.1), "skin", seg=8)
    m.ball(0.125, (0.01, 0, HEAD), "skin", scale=(1, 0.88, 1.1), seg=10)
    m.ball(0.165, (-0.005, 0, HEAD + 0.035), helmet, scale=(1.1, 0.98, 0.95), seg=12, half=True)
    m.box((0.09, 0.22, 0.025), (0.15, 0, HEAD + 0.05), helmet, bevel=0.01)
    m.box((0.05, 0.2, 0.06), (0.125, 0, HEAD + 0.015), "dark", bevel=0.02)
    m.box((0.07, 0.05, 0.2), (-0.02, 0.245, SHOULDER - 0.1), "team", bevel=0.01, mirror=True)
    m.box((0.16, 0.16, 0.03), (-0.02, 0.0, HEAD + 0.185), "team", bevel=0.01)
    if pack:
        m.box((0.2, 0.32, 0.38), (-0.24, 0, HIP + 0.36), vest, bevel=0.06)
        m.cyl(0.07, 0.34, (-0.24, 0, HIP + 0.6), "tarp", "y", seg=8)
    for side, s in (("leg_l", 1), ("leg_r", -1)):
        with m.part(side, (0, s * 0.1, HIP)):
            m.loft(
                [(HIP + 0.02, 0.1, 0.095, 0), (HIP * 0.55, 0.075, 0.075, 0.01), (0.16, 0.062, 0.06, -0.01)],
                legs,
                axis="z",
                seg=8,
                loc=(0, s * 0.1, 0),
                square=2.4,
            )
            m.box((0.1, 0.13, 0.13), (0.05, s * 0.1, HIP * 0.53), "dark", bevel=0.03)
            m.box((0.3, 0.12, 0.13), (0.04, s * 0.1, 0.065), "boot", bevel=0.03)
            m.box((0.13, 0.12, 0.16), (-0.03, s * 0.1, 0.16), "boot", bevel=0.02)


def arm(m, a, b, color, r=0.055):
    """Limb between two points."""
    from mathutils import Vector

    a, b = Vector(a), Vector(b)
    d = b - a
    yaw = math.degrees(math.atan2(d.y, d.x))
    pitch = math.degrees(math.atan2(-d.z, math.hypot(d.x, d.y)))
    m.cyl(r, d.length, (a + b) / 2, color, "x", seg=8, rot=(0, pitch, yaw))


def arms(m, right, left, sleeve="camo", glove="dark"):
    """Two bent arms that end at the given grip points."""
    for shoulder, hand, s in (((0, -0.24, SHOULDER - 0.06), right, -1), ((0, 0.24, SHOULDER - 0.06), left, 1)):
        elbow = ((shoulder[0] + hand[0]) / 2 - 0.03, (shoulder[1] + hand[1]) / 2 + s * 0.09, (shoulder[2] + hand[2]) / 2 - 0.13)
        arm(m, shoulder, elbow, sleeve, 0.062)
        arm(m, elbow, hand, sleeve, 0.05)
        m.ball(0.055, hand, glove, seg=7)


def rifle(m, length=0.95, scope=False, silencer=False, big=False):
    y, z = -0.1, SHOULDER - 0.12
    m.box((0.3, 0.05, 0.1), (0.22, y, z), "gun", bevel=0.01)
    m.box((0.26, 0.045, 0.09), (-0.02, y, z - 0.02), "gun", bevel=0.01)
    m.cyl(0.018 if not big else 0.028, length * 0.62, (0.36 + length * 0.25, y, z + 0.01), "gun", "x", seg=6)
    m.box((0.24, 0.05, 0.07), (0.46, y, z), "dark", bevel=0.01)
    m.box((0.05, 0.035, 0.16), (0.24, y, z - 0.12), "dark", bevel=0.01, rot=(0, 14, 0))
    m.box((0.05, 0.035, 0.1), (0.1, y, z - 0.09), "dark", bevel=0.01)
    if scope:
        m.cyl(0.026, 0.2, (0.22, y, z + 0.09), "dark", "x", seg=7)
    if silencer:
        m.cyl(0.03, 0.24, (0.42 + length * 0.56, y, z + 0.01), "dark", "x", seg=7)
    if big:
        m.box((0.16, 0.16, 0.14), (0.2, y + 0.1, z - 0.08), "camo2", bevel=0.02)
    m.mark("muzzle", (0.5 + length * 0.56, y, z + 0.01))
    arms(m, (0.1, y - 0.01, z - 0.08), (0.46, y + 0.03, z - 0.05))


def tube(m, length, r, color="tarp", sight=True, nose="warhead"):
    y, z = -0.2, SHOULDER + 0.14
    m.cyl(r, length, (0.12, y, z), color, "x", seg=12)
    m.cyl(r * 1.25, 0.1, (0.12 - length / 2, y, z), "dark", "x", seg=12)
    m.cyl(r * 1.16, 0.08, (0.12 + length / 2, y, z), "dark", "x", seg=12)
    if nose:
        m.cyl(r * 0.85, 0.2, (0.2 + length / 2, y, z), nose, "x", r2=0.02, seg=10)
    if sight:
        m.box((0.18, 0.1, 0.16), (0.16, y + r + 0.06, z + 0.03), "gun", bevel=0.02)
    m.box((0.04, 0.04, 0.14), (0.24, y, z - r - 0.05), "dark", bevel=0)
    m.mark("muzzle", (0.3 + length / 2, y, z))
    arms(m, (0.22, y, z - r - 0.1), (0.42, y + 0.06, z - r - 0.03))


def gun_part(m):
    return m.part("gun", (0, 0, SHOULDER - 0.06))


@model("inf_rifle")
def rifleman(m, n):
    body(m)
    with gun_part(m):
        rifle(m)


@model("inf_guard")
def guard(m, n):
    body(m, vest="camo3")
    m.box((0.34, 0.5, 0.08), (0.01, 0, SHOULDER - 0.02), "camo3", bevel=0.03)
    m.cyl(0.035, 0.1, (0.12, 0.07, HEAD + 0.14), "green_lamp", "x", seg=8)
    with gun_part(m):
        rifle(m, 1.0, scope=True, big=True)


@model("inf_militia")
def militia(m, n):
    body(m, cloth="tarp", vest="wood", helmet="tarp", pack=False, legs="grey")
    m.loft([(HEAD - 0.16, 0.15, 0.17, 0), (HEAD - 0.06, 0.16, 0.17, 0)], "team", axis="z", seg=10)
    with gun_part(m):
        rifle(m, 0.9)


@model("inf_rocket")
def rocketeer(m, n):
    body(m)
    for s in (-1, 1):
        m.cyl(0.045, 0.6, (-0.36, s * 0.09, HIP + 0.42), "tarp", seg=8)
    with gun_part(m):
        tube(m, 1.25, 0.062)


@model("inf_guided")
def guided(m, n):
    body(m, vest="camo3")
    with gun_part(m):
        tube(m, 1.15, 0.1, "camo2", nose=None)
        m.box((0.24, 0.2, 0.24), (0.1, -0.02, SHOULDER + 0.14), "gun", bevel=0.03)
        m.box((0.03, 0.12, 0.12), (0.23, -0.02, SHOULDER + 0.16), "glass", bevel=0)


@model("inf_aa")
def air_watch(m, n):
    body(m)
    m.box((0.05, 0.3, 0.05), (-0.36, 0, HIP + 0.85), "steel", bevel=0)
    m.antenna((-0.34, 0.12, HIP + 0.5), 0.7)
    with gun_part(m):
        tube(m, 1.5, 0.055, "camo2", nose="missile")
        m.box((0.03, 0.24, 0.18), (0.7, -0.2, SHOULDER + 0.28), "steel", bevel=0)


@model("inf_commando")
def commando(m, n):
    body(m, cloth="dark", vest="gun", helmet="dark", pack=False, legs="dark")
    m.box((0.07, 0.07, 0.05), (0.17, 0.04, HEAD + 0.1), "gun", bevel=0.01)
    m.box((0.07, 0.07, 0.05), (0.17, -0.04, HEAD + 0.1), "gun", bevel=0.01)
    m.box((0.02, 0.05, 0.035), (0.21, 0.04, HEAD + 0.1), "green_lamp", bevel=0, mirror=True)
    with gun_part(m):
        rifle(m, 1.0, scope=True, silencer=True)


@model("inf_marine")
def marine(m, n):
    body(m, cloth="camo3", vest="navy2", helmet="navy")
    m.cyl(0.09, 0.42, (-0.33, 0, HIP + 0.4), "yellow", seg=10)
    with gun_part(m):
        rifle(m, 1.1, big=True)


@model("inf_engineer")
def engineer(m, n):
    body(m, cloth="camo", vest="hazard", helmet="yellow", pack=True)
    m.box((0.33, 0.45, 0.04), (0.01, 0, HIP + 0.36), "line", bevel=0)
    with gun_part(m):
        y, z = -0.24, SHOULDER - 0.36
        m.box((0.42, 0.14, 0.26), (0.1, y, z - 0.2), "steel", bevel=0.03)
        m.box((0.16, 0.04, 0.04), (0.1, y, z - 0.03), "dark", bevel=0)
        arm(m, (0, -0.24, SHOULDER - 0.06), (0.04, -0.3, SHOULDER - 0.32), "camo", 0.062)
        arm(m, (0.04, -0.3, SHOULDER - 0.32), (0.1, y, z), "camo", 0.05)
        arm(m, (0, 0.24, SHOULDER - 0.06), (0.05, 0.32, SHOULDER - 0.34), "camo", 0.062)
        arm(m, (0.05, 0.32, SHOULDER - 0.34), (0.26, 0.2, SHOULDER - 0.32), "camo", 0.05)
        m.box((0.05, 0.3, 0.22), (0.34, 0.14, SHOULDER - 0.3), "dark", bevel=0.02)
        m.box((0.02, 0.24, 0.16), (0.31, 0.14, SHOULDER - 0.3), "screen", bevel=0)
        m.mark("muzzle", (0.4, 0, SHOULDER - 0.3))


@model("civilian_a", "civilian_b", "civilian_c", "civilian_d")
def civilian(m, n):
    from kit import paint

    k = "abcd".index(n[-1])
    shirts = [(0.62, 0.16, 0.14), (0.16, 0.30, 0.55), (0.82, 0.78, 0.66), (0.20, 0.42, 0.30)]
    trousers = [(0.14, 0.16, 0.22), (0.32, 0.28, 0.22), (0.10, 0.10, 0.11), (0.38, 0.34, 0.30)]
    hair = [(0.06, 0.05, 0.04), (0.25, 0.15, 0.08), (0.45, 0.33, 0.18), (0.08, 0.07, 0.07)]
    paint("shirt", *shirts[k])
    paint("trouser", *trousers[k])
    paint("hair", *hair[k])
    m.box((0.2, 0.3, 0.16), (0, 0, HIP), "trouser", bevel=0.05)
    m.loft(
        [(HIP, 0.11, 0.16, 0), (HIP + 0.3, 0.12, 0.17, 0), (SHOULDER - 0.03, 0.12, 0.21, 0), (SHOULDER + 0.06, 0.06, 0.1, 0)],
        "shirt",
        axis="z",
        seg=9,
        square=2.8,
    )
    m.cyl(0.05, 0.12, (0, 0, SHOULDER + 0.08), "skin", seg=7)
    m.ball(0.12, (0.01, 0, HEAD), "skin", scale=(1, 0.88, 1.12), seg=9)
    m.ball(0.135, (-0.02, 0, HEAD + 0.03), "hair", scale=(1, 0.95, 1), seg=9, half=True)
    if k in (1, 3):
        m.box((0.12, 0.26, 0.34), (-0.17, 0, HIP + 0.3), "hazard" if k == 1 else "navy2", bevel=0.05)
    for s in (-1, 1):
        arm(m, (0, s * 0.21, SHOULDER - 0.05), (0.02, s * 0.25, HIP + 0.22), "shirt", 0.05)
        arm(m, (0.02, s * 0.25, HIP + 0.22), (0.1, s * 0.23, HIP - 0.02), "skin", 0.04)
    for side, s in (("leg_l", 1), ("leg_r", -1)):
        with m.part(side, (0, s * 0.08, HIP)):
            m.loft([(HIP, 0.085, 0.08, 0), (0.45, 0.065, 0.065, 0), (0.1, 0.055, 0.055, 0)], "trouser", axis="z", seg=7, loc=(0, s * 0.08, 0))
            m.box((0.24, 0.1, 0.1), (0.04, s * 0.08, 0.05), "boot", bevel=0.03)


@model("car_a", "car_b", "car_c", "car_d", "car_bus")
def cars(m, n):
    from kit import paint

    colors = {
        "car_a": (0.55, 0.08, 0.07),
        "car_b": (0.75, 0.77, 0.78),
        "car_c": (0.10, 0.22, 0.42),
        "car_d": (0.78, 0.58, 0.12),
        "car_bus": (0.82, 0.80, 0.74),
    }
    paint("body", *colors[n], 0, 0.35, 0.28)
    if n == "car_bus":
        L, W, H = 9.0, 2.4, 2.7
        m.box((L, W, H - 0.5), (0, 0, 0.5 + (H - 0.5) / 2), "body", bevel=0.16)
        m.box((L * 0.92, W + 0.03, 0.75), (0, 0, 1.95), "glass", bevel=0)
        m.box((0.04, W * 0.86, 1.1), (L / 2, 0, 1.75), "glass", bevel=0)
        m.box((L * 0.96, W + 0.04, 0.22), (0, 0, 1.15), "copper", bevel=0)
        for x in (3.0, -2.6):
            m.wheel(0.45, 0.3, (x, W / 2 - 0.14, 0.45))
        m.lamps(L / 2, 0.85, 0.85, 0.1)
        m.box((0.05, 0.3, 0.14), (-L / 2, 0.85, 0.9), "red_lamp", bevel=0, mirror=True)
        return
    van = n == "car_d"
    L, W = 4.2, 1.8
    m.prism(
        [(-L / 2, 0.35), (L / 2, 0.35), (L / 2 + 0.02, 0.7), (L / 2 - 0.15, 0.85), (L / 2 - 1.15, 0.95), (-L / 2 + 0.1, 0.98), (-L / 2, 0.8)],
        W,
        (0, 0, 0),
        "body",
        bevel=0.08,
    )
    m.prism(
        [(L / 2 - 1.2, 0.9), (L / 2 - 1.85, 1.42), (-L / 2 + (0.25 if van else 0.95), 1.46), (-L / 2 + (0.12 if van else 0.3), 0.95)],
        W * 0.88,
        (0, 0, 0),
        "glass",
        bevel=0.05,
        taper=0.84,
    )
    m.box((L * (0.52 if van else 0.3), W * 0.7, 0.05), (-0.15 - (0.35 if van else 0), 0, 1.46), "body", bevel=0.02)
    for x in (1.3, -1.3):
        m.wheel(0.32, 0.22, (x, W / 2 - 0.08, 0.32))
    m.lamps(L / 2 - 0.02, 0.62, 0.68, 0.09)
    m.box((0.05, 0.3, 0.12), (-L / 2, 0.62, 0.75), "red_lamp", bevel=0, mirror=True)
