"""
Everything that flies towards a target: missiles, rockets, bombs and shells. All point to +X, their middle is at 0.
Drawn in metres of real weapons of that kind; data/flights/flights.json makes them bigger, so that they can be seen from above.
"""

import math
from kit import model


def fins(m, x, r, span, chord, sweep=0.5, tip=0.5, n=4, at=45, color="round_grey", t=0.018):
    """Fins around the body. sweep: how far the front edge runs back, tip: length of the outer edge (both as a share of the chord)."""
    f, b = x + chord / 2, x - chord / 2
    for i in range(n):
        m.prism(
            [(f, r * 0.9), (f - sweep * chord, r + span), (f - (sweep + tip) * chord, r + span), (b, r * 0.9)],
            t,
            (0, 0, 0),
            color,
            bevel=0,
            rot=(at + 360 / n * i, 0, 0),
        )


def tube(m, x0, x1, r, color, seg=18):
    m.cyl(r, abs(x1 - x0), ((x0 + x1) / 2, 0, 0), color, "x", seg=seg)


def ring(m, x, r, color, w=0.06, seg=18):
    m.cyl(r * 1.012, w, (x, 0, 0), color, "x", seg=seg)


def nose(m, x, r, length, color, blunt=0.08, seg=18):
    """Pointed, slightly curved tip that starts at x."""
    m.hull(
        [(x + length * k, *(max(0.004, r * max(blunt * (k > 0.7), (1 - k**1.8) ** 0.85)),) * 3, 0) for k in (1, 0.94, 0.8, 0.55, 0.28, 0)],
        color,
        seg=seg,
        fine=1,
    )


def back(m, x, r, glow=True):
    """Rocket nozzle and the point where flame and smoke begin."""
    m.cyl(r * 0.80, 0.10, (x - 0.04, 0, 0), "burnt", "x", seg=14)
    m.cyl(r * 0.62, 0.11, (x - 0.05, 0, 0), "hole", "x", seg=14)
    if glow:
        m.cyl(r * 0.5, 0.115, (x - 0.05, 0, 0), "engine", "x", seg=12)
    m.mark("tail", (x - 0.1, 0, 0))


def stripe(m, x, L, r, a=0, color="band_black", w=0.03):
    m.box((L, w, 0.012), (x, -math.sin(math.radians(a)) * r, math.cos(math.radians(a)) * r), color, bevel=0, rot=(a, 0, 0))


# ---------------------------------------------------------------- against aircraft
@model("shot_air_short")
def air_short(m, n):
    """Heat-seeking missile with small steering fins right behind its glass eye."""
    r = 0.0635
    tube(m, -1.45, 1.22, r, "round_grey")
    m.ball(r, (1.24, 0, 0), "glass", scale=(1.3, 1, 1), seg=12)
    tube(m, 1.05, 1.24, r * 1.02, "steel")
    ring(m, 0.55, r, "band_yellow", 0.05)
    ring(m, -0.25, r, "band_brown", 0.05)
    fins(m, 0.95, r, 0.16, 0.26, 0.8, 0.1)
    fins(m, -1.20, r, 0.25, 0.46, 0.45, 0.5)
    back(m, -1.45, r)


@model("shot_air_long")
def air_long(m, n):
    """Radar missile with a pointed white cap."""
    r = 0.09
    tube(m, -1.82, 1.15, r, "round")
    nose(m, 1.15, r, 0.66, "radome_light")
    ring(m, 0.85, r, "band_yellow", 0.05)
    ring(m, -0.35, r, "band_brown", 0.05)
    fins(m, 0.15, r, 0.19, 0.40, 0.85, 0.1, color="round")
    fins(m, -1.55, r, 0.22, 0.30, 0.5, 0.45, color="round_grey")
    back(m, -1.82, r)
    stripe(m, 0.4, 0.5, r, 40)


@model("shot_manpad")
def manpad(m, n):
    r = 0.036
    tube(m, -0.72, 0.62, r, "olive")
    nose(m, 0.62, r, 0.13, "steel")
    ring(m, 0.35, r, "band_yellow", 0.04)
    fins(m, 0.42, r, 0.05, 0.08, 0.3, 0.7, color="steel", t=0.008)
    fins(m, -0.66, r, 0.06, 0.1, 0.3, 0.7, color="steel", t=0.008)
    back(m, -0.72, r)


@model("shot_sam_short")
def sam_short(m, n):
    """Quick missile of mobile air defence."""
    r = 0.115
    tube(m, -1.4, 0.95, r, "round")
    nose(m, 0.95, r, 0.5, "radome")
    ring(m, 0.8, r, "steel", 0.06)
    ring(m, 0.35, r, "band_yellow", 0.06)
    ring(m, -0.4, r, "band_brown", 0.06)
    fins(m, 0.72, r, 0.17, 0.24, 0.7, 0.25, color="round_grey")
    fins(m, -1.15, r, 0.28, 0.42, 0.5, 0.45, color="round_grey")
    back(m, -1.4, r)
    stripe(m, -0.1, 0.7, r, 30)


@model("shot_sam_long")
def sam_long(m, n):
    """Big anti-aircraft missile, five metres long."""
    r = 0.205
    tube(m, -2.62, 1.65, r, "round", 22)
    nose(m, 1.65, r, 1.0, "radome_light", seg=22)
    ring(m, 1.62, r, "steel", 0.05)
    ring(m, 1.0, r, "band_yellow", 0.09)
    ring(m, -0.2, r, "band_brown", 0.09)
    ring(m, -1.9, r, "team2", 0.22)
    fins(m, -2.2, r, 0.27, 0.62, 0.62, 0.36, color="round_grey", t=0.03)
    m.box((2.6, 0.05, 0.05), (-0.7, 0, r), "round_grey", bevel=0.01)
    back(m, -2.62, r)
    for a in (20, 200):
        stripe(m, 0.3, 0.9, r, a, w=0.05)


@model("shot_interceptor")
def interceptor(m, n):
    """Two-stage missile that meets its target near space: a slim killer on a powerful motor."""
    r = 0.20
    tube(m, -3.1, 0.55, r, "round", 22)
    m.cyl(r, 0.5, (0.8, 0, 0), "steel", "x", r2=0.15, seg=22)
    tube(m, 1.05, 1.95, 0.15, "round_grey", 20)
    nose(m, 1.95, 0.15, 1.15, "radome", 0.05, 20)
    ring(m, 0.52, r, "band_brown", 0.10)
    ring(m, -2.2, r, "team2", 0.25)
    m.box((3.0, 0.06, 0.05), (-1.4, 0, r), "round_grey", bevel=0.01)
    m.cyl(r, 0.45, (-3.25, 0, 0), "burnt", "x", r2=0.30, seg=20, rot=(0, 180, 0))
    fins(m, -2.75, r, 0.20, 0.45, 0.5, 0.5, color="round_grey", t=0.03)
    back(m, -3.42, 0.27)


# ---------------------------------------------------------------- against tanks, radars and ships
@model("shot_antitank")
def antitank(m, n):
    """Guided missile of soldiers and light vehicles."""
    r = 0.066
    tube(m, -0.55, 0.42, r, "olive")
    m.ball(r, (0.43, 0, 0), "glass", scale=(1.2, 1, 1), seg=12)
    ring(m, 0.30, r, "band_yellow", 0.035)
    ring(m, -0.1, r, "band_brown", 0.035)
    fins(m, 0.02, r, 0.11, 0.12, 0.2, 0.7, n=8, at=22, color="olive_dark", t=0.008)
    fins(m, -0.48, r, 0.12, 0.12, 0.3, 0.65, color="olive_dark", t=0.008)
    back(m, -0.55, r)


@model("shot_laser_missile")
def laser_missile(m, n):
    """Tank hunter of helicopters and drones."""
    r = 0.089
    tube(m, -0.82, 0.60, r, "olive")
    m.cyl(r, 0.17, (0.68, 0, 0), "steel", "x", r2=0.062, seg=18)
    m.ball(0.062, (0.77, 0, 0), "glass", seg=12)
    ring(m, 0.42, r, "band_yellow", 0.045)
    ring(m, 0.0, r, "band_brown", 0.045)
    fins(m, 0.52, r, 0.055, 0.12, 0.4, 0.5, color="olive_dark", t=0.01)
    fins(m, -0.62, r, 0.11, 0.34, 0.35, 0.6, color="olive_dark", t=0.01)
    back(m, -0.82, r)


@model("shot_ground_missile")
def ground_missile(m, n):
    """Heavy missile of attack aircraft: thick, with four long delta fins and a television eye."""
    r = 0.152
    tube(m, -1.22, 0.95, r, "round_grey")
    m.hull([(1.24, 0.02, 0.02, 0.02, 0), (1.18, 0.10, 0.10, 0.10, 0), (1.06, 0.14, 0.14, 0.14, 0), (0.95, r, r, r, 0)], "glass", seg=18, fine=1)
    ring(m, 0.96, r, "steel", 0.05)
    ring(m, 0.55, r, "band_yellow", 0.06)
    ring(m, -0.35, r, "band_brown", 0.06)
    fins(m, -0.45, r, 0.21, 1.35, 0.86, 0.13, color="round_grey", t=0.02)
    fins(m, -1.12, r, 0.20, 0.15, 0.0, 0.95, color="olive_dark", t=0.02)
    back(m, -1.22, r)


@model("shot_radar_hunter")
def radar_hunter(m, n):
    """Very fast missile that flies down the beam of a radar."""
    r = 0.127
    tube(m, -2.05, 1.35, r, "round")
    nose(m, 1.35, r, 0.75, "radome", 0.03)
    ring(m, 1.0, r, "band_yellow", 0.06)
    ring(m, -0.5, r, "band_brown", 0.06)
    fins(m, 0.22, r, 0.42, 0.62, 0.72, 0.06, color="round", t=0.02)
    fins(m, -1.75, r, 0.24, 0.42, 0.35, 0.55, color="round_grey", t=0.02)
    back(m, -2.05, r)
    stripe(m, 0.8, 0.5, r, 45)


@model("shot_ship_killer")
def ship_killer(m, n):
    """Sea-skimming missile with short wings and an air intake below."""
    r = 0.172
    tube(m, -1.75, 1.55, r, "round", 20)
    nose(m, 1.55, r, 0.55, "radome", 0.12, 20)
    ring(m, 1.52, r, "steel", 0.05)
    ring(m, 0.95, r, "band_yellow", 0.07)
    fins(m, 0.05, r, 0.29, 0.62, 0.55, 0.42, color="round", t=0.03)
    fins(m, -1.5, r, 0.2, 0.3, 0.45, 0.5, color="round_grey", t=0.03)
    m.box((0.7, 0.20, 0.13), (-0.5, 0, -r - 0.02), "round_grey", bevel=0.04, top=(0.7, 1))
    m.box((0.03, 0.15, 0.09), (-0.14, 0, -r - 0.03), "hole", bevel=0)
    tube(m, -2.35, -1.75, r * 0.96, "round_grey", 20)
    fins(m, -2.15, r, 0.17, 0.28, 0.4, 0.6, color="round_grey", t=0.03)
    back(m, -2.35, r)


@model("shot_torpedo")
def torpedo(m, n):
    r = 0.267
    m.hull(
        [(2.9, 0.10, 0.10, 0.10, 0), (2.82, 0.20, 0.20, 0.20, 0), (2.6, r, r, r, 0), (-2.0, r, r, r, 0), (-2.7, 0.10, 0.10, 0.10, 0)],
        "olive_dark",
        seg=20,
        fine=2,
    )
    ring(m, 2.2, r, "band_red", 0.14)
    ring(m, 1.4, r, "steel", 0.05)
    ring(m, -0.6, r, "steel", 0.05)
    fins(m, -2.45, 0.14, 0.20, 0.36, 0.3, 0.6, color="copper", t=0.03)
    m.cyl(0.24, 0.12, (-2.78, 0, 0), "gold", "x", seg=8)
    m.mark("tail", (-2.9, 0, 0))


# ---------------------------------------------------------------- cruise and ballistic missiles
@model("shot_cruise")
def cruise(m, n):
    """Small unmanned aircraft with a warhead: folding wings, jet engine, flies below the radar."""
    r = 0.26
    m.hull(
        [
            (2.95, 0.03, 0.03, 0.03, 0),
            (2.85, 0.12, 0.12, 0.12, 0),
            (2.5, 0.22, 0.22, 0.22, 0),
            (2.0, r, r, r, 0),
            (-2.0, r, r, r, 0),
            (-2.75, 0.19, 0.19, 0.19, 0),
        ],
        "round_grey",
        seg=20,
        fine=2,
    )
    ring(m, 1.75, r, "band_yellow", 0.08)
    ring(m, 0.6, r, "steel", 0.03)
    ring(m, -1.2, r, "steel", 0.03)
    m.aero([(0.28, -0.16, 0.2, 0.02, 0.07), (0.16, -0.20, 1.34, 0.02, 0.035)], "round_grey")
    m.prism([(-1.0, -0.24), (-1.2, -0.46), (-1.95, -0.46), (-2.1, -0.22)], 0.26, (0, 0, 0), "round_grey", bevel=0.05)
    m.box((0.03, 0.2, 0.17), (-1.12, 0, -0.37), "hole", bevel=0, rot=(0, 30, 0))
    fins(m, -2.45, 0.19, 0.33, 0.28, 0.35, 0.6, color="round_grey", t=0.025)
    ring(m, -1.9, r, "team2", 0.16)
    back(m, -2.75, 0.17, glow=False)
    m.box((0.6, 0.012, 0.10), (1.2, 0.262, 0), "band_black", bevel=0, mirror=True)


@model("shot_air_cruise")
def air_cruise(m, n):
    """Angular cruise missile that aircraft carry; hard to see on radar."""
    m.loft(
        [(2.15, 0.02, 0.03, 0), (1.75, 0.20, 0.15, 0), (1.1, 0.30, 0.22, 0), (-1.3, 0.30, 0.23, 0), (-2.1, 0.17, 0.14, 0.02)],
        "stealth",
        seg=12,
        square=5,
        smooth=False,
    )
    m.aero([(0.35, -0.18, 0.26, 0.12, 0.06), (-0.35, -0.72, 1.22, 0.12, 0.03)], "stealth2")
    m.prism([(-1.35, 0.10), (-1.75, 0.72), (-2.05, 0.72), (-2.0, 0.10)], 0.03, (0, 0, 0), "stealth2", bevel=0)
    m.box((0.4, 0.3, 0.1), (1.6, 0, 0.10), "glass", bevel=0.02, rot=(0, 18, 0))
    m.box((0.5, 0.24, 0.08), (-0.9, 0, -0.24), "hole", bevel=0)
    m.box((0.12, 0.62, 0.47), (0.9, 0, 0), "band_yellow", bevel=0)
    m.box((0.2, 0.615, 0.465), (-1.0, 0, 0), "team2", bevel=0)
    back(m, -2.1, 0.12, glow=False)


@model("shot_ballistic")
def ballistic(m, n):
    """Seven metres long, climbs to the edge of space and falls faster than any gun can follow."""
    r = 0.46
    tube(m, -3.3, 0.7, r, "olive", 26)
    nose(m, 0.7, r, 2.95, "olive_dark", 0.03, 26)
    ring(m, 0.68, r, "steel", 0.05, 26)
    ring(m, -0.2, r, "band_yellow", 0.10, 26)
    ring(m, -2.4, r, "team2", 0.26, 26)
    m.box((3.7, 0.10, 0.07), (-1.3, 0, r), "olive_dark", bevel=0.01)
    m.box((3.7, 0.10, 0.07), (-1.3, 0, -r), "olive_dark", bevel=0.01)
    fins(m, -2.95, r, 0.42, 0.66, 0.55, 0.4, color="olive_dark", t=0.05)
    tube(m, -3.55, -3.3, r * 0.9, "steel", 24)
    back(m, -3.55, 0.36)
    for a in (60, 240):
        stripe(m, -0.8, 0.9, r, a, "round", 0.07)


@model("shot_icbm")
def icbm(m, n):
    """Intercontinental missile: three stages, a cable duct along the side, a pointed cover over the warheads."""
    tube(m, -9.0, -2.6, 0.84, "round", 30)
    m.cyl(0.84, 0.8, (-2.2, 0, 0), "round_grey", "x", r2=0.67, seg=30)
    tube(m, -1.8, 2.0, 0.67, "round", 28)
    ring(m, 1.95, 0.67, "band_black", 0.25, 28)
    tube(m, 2.0, 4.6, 0.65, "round", 28)
    m.cyl(0.65, 0.5, (4.85, 0, 0), "steel", "x", r2=0.66, seg=28)
    nose(m, 5.1, 0.66, 3.5, "round_grey", 0.05, 28)
    ring(m, -8.6, 0.84, "steel", 0.5, 30)
    ring(m, -2.65, 0.84, "band_black", 0.30, 30)
    ring(m, -6.0, 0.84, "team", 0.55, 30)
    m.box((9.8, 0.22, 0.16), (-3.0, 0, 0.82), "round_grey", bevel=0.03)
    m.box((9.4, 0.16, 0.12), (-3.0, 0.80, 0.1), "round_grey", bevel=0.02)
    for i in range(3):
        m.box((0.55, 0.02, 0.42), (-4.6 + i * 0.75, -0.835, 0.15), "band_black", bevel=0)
    m.box((1.6, 0.02, 0.5), (3.2, 0.648, 0), "team", bevel=0, mirror=True)
    for y, z in ((0.38, 0.38), (0.38, -0.38), (-0.38, 0.38), (-0.38, -0.38)):
        m.cyl(0.22, 0.7, (-9.25, y, z), "burnt", "x", r2=0.34, seg=16, rot=(0, 180, 0))
        m.cyl(0.30, 0.04, (-9.60, y, z), "engine", "x", seg=14)
    m.mark("tail", (-9.7, 0, 0))


@model("shot_icbm_heavy")
def icbm_heavy(m, n):
    """The heaviest missile there is, with chequered measuring marks and a bulky head."""
    paint = "east_green"
    tube(m, -10.4, -1.2, 1.42, paint, 34)
    ring(m, -1.25, 1.42, "band_black", 0.4, 34)
    tube(m, -1.0, 4.2, 1.42, paint, 34)
    m.cyl(1.42, 0.7, (4.55, 0, 0), "round_grey", "x", r2=1.16, seg=34)
    tube(m, 4.9, 7.0, 1.16, "round", 30)
    nose(m, 7.0, 1.16, 3.6, "round", 0.16, 30)
    for i in range(12):
        if i % 2:
            m.box(
                (0.9, 0.76, 0.03),
                (-9.7, -math.sin(math.tau * i / 12) * 1.42, math.cos(math.tau * i / 12) * 1.42),
                "round",
                bevel=0,
                rot=(360 / 12 * i, 0, 0),
            )
            m.box(
                (0.7, 0.6, 0.03),
                (5.8, -math.sin(math.tau * i / 12) * 1.16, math.cos(math.tau * i / 12) * 1.16),
                "band_black",
                bevel=0,
                rot=(360 / 12 * i, 0, 0),
            )
    ring(m, -5.0, 1.42, "team", 0.7, 34)
    m.box((13.0, 0.3, 0.2), (-3.4, 0, 1.42), "olive_dark", bevel=0.03)
    m.box((13.0, 0.3, 0.2), (-3.4, 0, -1.42), "olive_dark", bevel=0.03)
    ring(m, 1.5, 1.42, "steel", 0.12, 34)
    for i in range(4):
        a = math.tau * (i + 0.5) / 4
        m.cyl(0.36, 1.0, (-10.8, math.cos(a) * 0.72, math.sin(a) * 0.72), "burnt", "x", r2=0.60, seg=18, rot=(0, 180, 0))
        m.cyl(0.54, 0.05, (-11.3, math.cos(a) * 0.72, math.sin(a) * 0.72), "engine", "x", seg=16)
    m.mark("tail", (-11.4, 0, 0))


@model("shot_glider")
def glider(m, n):
    """Wedge that rides its own shock wave; the edges glow with heat."""
    m.aero([(3.2, -2.6, 0, 0, 0.75), (1.4, -2.6, 0.45, 0, 0.50), (-1.9, -2.7, 1.35, -0.04, 0.10)], "night2", rough=True)
    m.hull([(3.3, 0.04, 0.04, 0.04, 0), (2.2, 0.24, 0.22, 0.12, 0), (0, 0.46, 0.42, 0.16, 0), (-2.5, 0.50, 0.46, 0.18, 0)], "night", seg=16)
    m.box((0.06, 0.06, 0.05), (3.28, 0, 0), "engine", bevel=0)
    for i in range(7):
        t = (i + 0.5) / 7
        m.box((0.62, 0.05, 0.05), (3.1 - 4.9 * t, 0.04 + 1.26 * t**1.15, 0), "engine", bevel=0, rot=(0, 0, 164.5), mirror=True)
    m.prism([(-1.7, 0.2), (-2.3, 0.9), (-2.7, 0.9), (-2.6, 0.2)], 0.05, (0, 0.72, 0), "night2", bevel=0, mirror=True)
    m.box((0.4, 0.5, 0.02), (-1.4, 0, 0.47), "team", bevel=0)
    back(m, -2.6, 0.22, glow=False)


@model("shot_rod")
def rod(m, n):
    """A telegraph pole of tungsten."""
    tube(m, -3.0, 2.4, 0.15, "steel", 14)
    m.cyl(0.15, 0.9, (2.85, 0, 0), "engine", "x", r2=0.02, seg=14)
    m.cyl(0.155, 1.0, (1.95, 0, 0), "engine", "x", seg=14)
    fins(m, -2.7, 0.15, 0.22, 0.5, 0.4, 0.6, color="gun", t=0.03)
    m.mark("tail", (-3.0, 0, 0))


# ---------------------------------------------------------------- bombs
def bomb_body(m, L, r, color="bomb", tail=0.42, seg=20):
    m.hull(
        [
            (L * 0.5, 0.012, 0.012, 0.012, 0),
            (L * 0.47, r * 0.36, r * 0.36, r * 0.36, 0),
            (L * 0.38, r * 0.74, r * 0.74, r * 0.74, 0),
            (L * 0.22, r, r, r, 0),
            (-L * 0.04, r, r, r, 0),
            (-L * 0.26, r * 0.72, r * 0.72, r * 0.72, 0),
            (-L * 0.5, r * tail, r * tail, r * tail, 0),
        ],
        color,
        seg=seg,
        fine=2,
    )


@model("shot_bomb")
def iron_bomb(m, n):
    """Plain falling bomb, drops in long rows."""
    r = 0.137
    bomb_body(m, 2.2, r)
    ring(m, 0.62, r * 0.97, "band_yellow", 0.05)
    fins(m, -0.86, r * 0.5, 0.13, 0.40, 0.45, 0.5, color="bomb", t=0.012)
    m.cyl(0.03, 0.08, (1.12, 0, 0), "steel", "x", seg=8)
    m.mark("tail", (-1.1, 0, 0))


@model("shot_guided_bomb")
def guided_bomb(m, n):
    """The same bomb with an eye in front and wings that unfold behind."""
    r = 0.137
    bomb_body(m, 2.3, r)
    ring(m, 0.55, r, "band_yellow", 0.05)
    tube(m, 1.02, 1.52, 0.066, "bomb_grey", 14)
    m.ball(0.075, (1.58, 0, 0), "glass", scale=(1.3, 1, 1), seg=12)
    fins(m, 1.22, 0.062, 0.13, 0.22, 0.3, 0.6, color="bomb_grey", t=0.012)
    tube(m, -1.75, -1.05, 0.085, "bomb_grey", 14)
    fins(m, -1.42, 0.08, 0.36, 0.50, 0.45, 0.35, color="bomb_grey", t=0.014)
    m.mark("tail", (-1.8, 0, 0))


@model("shot_sat_bomb")
def sat_bomb(m, n):
    """One ton that steers itself by satellite: a girdle with four narrow strakes and a tail with moving fins."""
    r = 0.229
    bomb_body(m, 3.3, r, "bomb_grey", tail=0.62, seg=22)
    m.cyl(0.05, 0.12, (1.68, 0, 0), "steel", "x", seg=10, r2=0.03)
    ring(m, 0.98, r * 0.985, "band_yellow", 0.06)
    ring(m, 0.86, r * 0.99, "band_yellow", 0.06)
    # the girdle around the belly holds the strakes
    for x in (0.62, 0.14, -0.34):
        ring(m, x, r * 1.012, "round_grey", 0.045, 22)
    for a in (35, 145, 215, 325):
        y, z = math.cos(math.radians(a)), math.sin(math.radians(a))
        m.prism(
            [(0.78, r * 0.98), (0.60, r + 0.085), (-0.44, r + 0.085), (-0.52, r * 0.98)],
            0.018,
            (0, 0, 0),
            "round_grey",
            bevel=0,
            rot=(a - 90, 0, 0),
        )
    # tail kit: a smooth cone that carries the antenna, and four fins
    m.hull([(-1.02, 0.172, 0.172, 0.172, 0), (-1.30, 0.158, 0.158, 0.158, 0), (-1.95, 0.13, 0.13, 0.13, 0)], "round_grey", seg=20, fine=2)
    ring(m, -1.06, 0.176, "steel", 0.03, 20)
    fins(m, -1.64, 0.13, 0.24, 0.42, 0.45, 0.5, color="round_grey", t=0.018)
    m.cyl(0.045, 0.02, (-1.18, 0, 0.165), "white", seg=10)
    m.mark("tail", (-1.95, 0, 0))


@model("shot_small_bomb")
def small_bomb(m, n):
    """Slim glider with wings that swing out into a diamond; eight of them fit where one large bomb used to hang."""
    m.hull(
        [
            (0.90, 0.012, 0.012, 0.012, 0),
            (0.82, 0.045, 0.045, 0.045, 0),
            (0.60, 0.085, 0.085, 0.080, 0, 2.2),
            (0.30, 0.095, 0.095, 0.090, 0, 2.6),
            (-0.62, 0.095, 0.095, 0.090, 0, 2.6),
            (-0.80, 0.078, 0.078, 0.076, 0, 2.2),
            (-0.90, 0.060, 0.060, 0.060, 0),
        ],
        "round_grey",
        seg=18,
        fine=2,
    )
    ring(m, 0.52, 0.090, "band_yellow", 0.035)
    # wing box on the back, front pair swept back, rear pair swept forward, joined at the tips
    m.box((0.62, 0.11, 0.05), (-0.08, 0, 0.115), "bomb_grey", bevel=0.015)
    for front, back, tip in ((0.20, 0.11, -0.09), (-0.30, -0.38, -0.10)):
        m.wing((front, back, 0.03, 0.145), (tip, tip - 0.06, 0.66, 0.145), "bomb_grey", thick=0.02)
    fins(m, -0.78, 0.065, 0.11, 0.14, 0.15, 0.75, color="bomb_grey", t=0.012)
    m.mark("tail", (-0.92, 0, 0))


@model("shot_deep_bomb")
def deep_bomb(m, n):
    """One ton with a thick steel nose instead of a fuse: goes through two metres of concrete before it explodes."""
    r = 0.185
    m.hull(
        [
            (1.32, 0.03, 0.03, 0.03, 0),
            (1.24, 0.09, 0.09, 0.09, 0),
            (0.92, 0.155, 0.155, 0.155, 0),
            (0.45, r, r, r, 0),
            (-0.95, r, r, r, 0),
            (-1.15, 0.165, 0.165, 0.165, 0),
        ],
        "bomb_grey",
        seg=22,
        fine=2,
    )
    ring(m, 0.32, r, "band_yellow", 0.05)
    ring(m, 0.20, r, "band_yellow", 0.05)
    # seeker with a small ring tail in front, large wings behind
    tube(m, 1.24, 1.74, 0.075, "round_grey", 14)
    m.ball(0.082, (1.79, 0, 0), "glass", scale=(1.3, 1, 1), seg=12)
    fins(m, 1.46, 0.07, 0.20, 0.26, 0.35, 0.55, color="round_grey", t=0.014)
    tube(m, -1.95, -1.10, 0.135, "round_grey", 16)
    fins(m, -1.56, 0.13, 0.44, 0.74, 0.42, 0.38, color="round_grey", t=0.018)
    m.mark("tail", (-1.98, 0, 0))


@model("shot_deep_bomb_heavy")
def deep_bomb_heavy(m, n):
    """Two and a half tons, made from the barrel of a heavy gun: very long, very narrow, for shelters thirty metres down."""
    r = 0.185
    m.hull(
        [
            (2.35, 0.03, 0.03, 0.03, 0),
            (2.24, 0.085, 0.085, 0.085, 0),
            (1.80, 0.150, 0.150, 0.150, 0),
            (1.15, r, r, r, 0),
            (-1.85, r, r, r, 0),
            (-2.05, 0.165, 0.165, 0.165, 0),
        ],
        "bomb",
        seg=24,
        fine=2,
    )
    for x in (0.95, 0.80):
        ring(m, x, r, "band_yellow", 0.06, 24)
    for x in (0.35, -0.55, -1.45):
        ring(m, x, r * 1.01, "steel", 0.05, 24)
    m.box((0.95, 0.014, 0.085), (-0.10, r * 1.005, 0), "band_yellow", bevel=0, mirror=True)
    tube(m, 2.24, 2.78, 0.085, "bomb_grey", 16)
    m.ball(0.092, (2.84, 0, 0), "glass", scale=(1.3, 1, 1), seg=14)
    fins(m, 2.48, 0.08, 0.22, 0.28, 0.35, 0.55, color="bomb_grey", t=0.016)
    tube(m, -2.95, -2.0, 0.145, "bomb_grey", 18)
    fins(m, -2.48, 0.14, 0.50, 0.82, 0.40, 0.42, color="bomb_grey", t=0.02)
    m.mark("tail", (-2.98, 0, 0))


@model("shot_deep_bomb_giant")
def deep_bomb_giant(m, n):
    """Fourteen tons, six metres long. Only the flying wing can lift it, and no bunker is deep enough."""
    r = 0.40
    m.hull(
        [
            (3.10, 0.04, 0.04, 0.04, 0),
            (3.00, 0.13, 0.13, 0.13, 0),
            (2.62, 0.26, 0.26, 0.26, 0),
            (1.95, 0.365, 0.365, 0.365, 0),
            (1.20, r, r, r, 0),
            (-2.10, r, r, r, 0),
            (-2.75, 0.33, 0.33, 0.33, 0),
            (-3.10, 0.24, 0.24, 0.24, 0),
        ],
        "round_grey",
        seg=30,
        fine=2,
    )
    for x in (1.10, 0.88):
        ring(m, x, r, "band_yellow", 0.09, 30)
    for x in (0.30, -0.80, -1.90):
        ring(m, x, r * 1.006, "steel", 0.05, 30)
    m.hull([(3.11, 0.042, 0.042, 0.042, 0), (3.0, 0.134, 0.134, 0.134, 0), (2.78, 0.212, 0.212, 0.212, 0)], "bomb", seg=26, fine=2)
    # short wings in the middle and four grids that steer it through its long fall
    fins(m, 0.10, r, 0.34, 1.35, 0.42, 0.42, color="bomb_grey", t=0.05)
    for k in range(4):
        a = 45 + 90 * k
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        for i in range(5):  # upright bars of the grid
            u = r * 0.72 + 0.12 * i
            m.box((0.16, 0.42, 0.016), (-2.72, -s * u, c * u), "bomb_grey", bevel=0, rot=(a, 0, 0))
        for v in (-0.21, -0.105, 0, 0.105, 0.21):  # bars across
            u = r * 0.72 + 0.24
            m.box((0.16, 0.016, 0.50), (-2.72, -s * u + c * v, c * u + s * v), "bomb_grey", bevel=0, rot=(a, 0, 0))
    m.box((1.5, 0.014, 0.15), (-0.55, r * 1.004, 0), "band_black", bevel=0, mirror=True)
    m.mark("tail", (-3.12, 0, 0))


@model("shot_fire_bomb")
def fire_bomb(m, n):
    """Thin silver canister full of burning jelly. It has no fins and tumbles."""
    r = 0.235
    m.hull(
        [
            (1.65, 0.02, 0.02, 0.02, 0),
            (1.45, 0.13, 0.13, 0.13, 0),
            (0.8, r, r, r, 0),
            (-0.8, r, r, r, 0),
            (-1.45, 0.13, 0.13, 0.13, 0),
            (-1.65, 0.02, 0.02, 0.02, 0),
        ],
        "silver",
        seg=22,
        fine=2,
    )
    ring(m, 0.5, r, "band_red", 0.09)
    ring(m, -0.5, r, "band_red", 0.09)
    m.cyl(0.05, 0.06, (0.95, 0, r * 0.9), "steel", seg=10)
    m.cyl(0.05, 0.06, (-0.95, 0, r * 0.9), "steel", seg=10)
    m.mark("tail", (-1.6, 0, 0))


@model("shot_scatter_bomb")
def scatter_bomb(m, n):
    """Container that opens in the air and spills hundreds of small charges."""
    r = 0.20
    m.hull(
        [(1.2, 0.05, 0.05, 0.05, 0), (1.1, 0.15, 0.15, 0.15, 0), (0.8, r, r, r, 0), (-0.75, r, r, r, 0), (-1.0, 0.15, 0.15, 0.15, 0)],
        "olive",
        seg=20,
        fine=2,
    )
    ring(m, 0.55, r, "band_yellow", 0.06)
    ring(m, 0.25, r, "steel", 0.03)
    ring(m, -0.4, r, "steel", 0.03)
    for a in (0, 120, 240):
        stripe(m, -0.05, 1.4, r, a, "band_black", 0.015)
    fins(m, -0.95, 0.15, 0.22, 0.40, 0.3, 0.7, color="olive_dark", t=0.015)
    m.mark("tail", (-1.2, 0, 0))


@model("shot_bomblet")
def bomblet(m, n):
    m.cyl(0.06, 0.22, (0, 0, 0), "band_yellow", "x", seg=8)
    m.cyl(0.09, 0.06, (-0.14, 0, 0), "steel", "x", seg=8, r2=0.05)


@model("shot_dark_bomb")
def dark_bomb(m, n):
    """Spreads threads of graphite that switch off power stations."""
    r = 0.20
    m.hull(
        [(1.2, 0.04, 0.04, 0.04, 0), (1.0, 0.14, 0.14, 0.14, 0), (0.7, r, r, r, 0), (-0.8, r, r, r, 0), (-1.05, 0.15, 0.15, 0.15, 0)],
        "bomb_grey",
        seg=20,
        fine=2,
    )
    ring(m, 0.5, r, "screen", 0.06)
    ring(m, -0.2, r, "band_black", 0.25)
    fins(m, -0.95, 0.15, 0.22, 0.40, 0.3, 0.7, color="stealth2", t=0.015)
    m.mark("tail", (-1.2, 0, 0))


@model("shot_tac_nuke")
def tac_nuke(m, n):
    """Small atomic bomb for fighters: slim, silver, with a dark red nose."""
    r = 0.17
    m.hull(
        [(1.85, 0.03, 0.03, 0.03, 0), (1.7, 0.10, 0.10, 0.10, 0), (1.15, r, r, r, 0), (-1.0, r, r, r, 0), (-1.7, 0.12, 0.12, 0.12, 0)],
        "silver",
        seg=22,
        fine=2,
    )
    m.hull([(1.87, 0.032, 0.032, 0.032, 0), (1.70, 0.105, 0.105, 0.105, 0), (1.45, 0.148, 0.148, 0.148, 0)], "band_red", seg=22, fine=2)
    ring(m, 0.9, r, "steel", 0.04)
    ring(m, -0.2, r, "band_black", 0.05)
    ring(m, -0.9, r, "steel", 0.04)
    fins(m, -1.42, 0.13, 0.22, 0.46, 0.55, 0.4, color="round_grey", t=0.02)
    m.box((0.5, 0.012, 0.08), (0.3, r, 0), "band_black", bevel=0, mirror=True)
    m.mark("tail", (-1.75, 0, 0))


# ---------------------------------------------------------------- shells and rockets
@model("shot_shell")
def shell(m, n):
    r = 0.0775
    m.hull(
        [
            (0.46, 0.008, 0.008, 0.008, 0),
            (0.40, 0.022, 0.022, 0.022, 0),
            (0.22, 0.055, 0.055, 0.055, 0),
            (0, r, r, r, 0),
            (-0.40, r, r, r, 0),
            (-0.44, 0.066, 0.066, 0.066, 0),
        ],
        "olive_dark",
        seg=14,
        fine=1,
    )
    ring(m, -0.32, r * 1.03, "gold", 0.04, 14)
    ring(m, 0.02, r, "band_yellow", 0.03, 14)
    m.mark("tail", (-0.45, 0, 0))


@model("shot_mortar")
def mortar(m, n):
    m.hull(
        [
            (0.34, 0.01, 0.01, 0.01, 0),
            (0.24, 0.045, 0.045, 0.045, 0),
            (0.1, 0.06, 0.06, 0.06, 0),
            (-0.12, 0.035, 0.035, 0.035, 0),
            (-0.3, 0.02, 0.02, 0.02, 0),
        ],
        "olive_dark",
        seg=12,
        fine=1,
    )
    ring(m, 0.12, 0.06, "band_yellow", 0.03, 12)
    fins(m, -0.27, 0.02, 0.04, 0.09, 0.2, 0.8, n=6, color="steel", t=0.006)
    m.mark("tail", (-0.32, 0, 0))


@model("shot_rocket")
def rocket(m, n):
    """Unguided rocket of launch pods and lorries."""
    r = 0.061
    tube(m, -1.1, 0.85, r, "olive", 14)
    nose(m, 0.85, r, 0.45, "bomb_grey", 0.1, 14)
    ring(m, 0.8, r, "band_yellow", 0.05, 14)
    ring(m, -0.2, r, "band_brown", 0.05, 14)
    fins(m, -1.0, r, 0.13, 0.24, 0.5, 0.5, color="steel", t=0.01)
    back(m, -1.1, r)


@model("shot_rocket_heavy")
def rocket_heavy(m, n):
    """Heavy rocket, as thick as a tree trunk."""
    r = 0.135
    tube(m, -1.9, 1.25, r, "olive", 18)
    nose(m, 1.25, r, 0.8, "olive_dark", 0.06, 18)
    ring(m, 1.2, r, "steel", 0.05)
    ring(m, 0.8, r, "band_yellow", 0.07)
    ring(m, -0.4, r, "band_brown", 0.07)
    fins(m, -1.68, r, 0.19, 0.36, 0.5, 0.45, color="steel", t=0.015)
    back(m, -1.9, r)


@model("shot_grenade_rocket")
def grenade_rocket(m, n):
    """Shoulder-fired rocket with a thick cone for a head."""
    m.hull(
        [
            (0.50, 0.01, 0.01, 0.01, 0),
            (0.42, 0.02, 0.02, 0.02, 0),
            (0.16, 0.046, 0.046, 0.046, 0),
            (0.0, 0.044, 0.044, 0.044, 0),
            (-0.14, 0.02, 0.02, 0.02, 0),
        ],
        "olive",
        seg=14,
        fine=1,
    )
    tube(m, -0.55, -0.1, 0.02, "steel", 10)
    fins(m, -0.48, 0.02, 0.09, 0.1, 0.4, 0.6, color="steel", t=0.006)
    back(m, -0.55, 0.03)
