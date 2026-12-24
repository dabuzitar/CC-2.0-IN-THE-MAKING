"""
The air base, 384 x 160 m. Aircraft follow the measurements in game/scripts/sim/flight/Airfields.cs, so both have to fit together:
the runway lies at y = +58, the taxiway at +20, eight stands at -16 and 37 m apart, the first one at x = -160, the helipad at x = 162.
Between runway and taxiway there is no ground plate: the meadow of the map shows through.
"""

import math
from kit import model
from architecture import *

T = 0.26  # height of all paved surfaces
RUNWAY, TAXI, STANDS = 58, 20, -16
EXITS = (-176, 44, 112, 170)  # links between runway and taxiway
STAND_X = [-160 + 37 * i for i in range(8)]


def runway(m):
    y, h = RUNWAY, 15
    paving(m, -192, y - h - 3.5, 192, y + h + 3.5, T - 0.05, "tarmac_new")
    for x0, x1, c in ((-191.5, -139, "apron"), (-139, 139, "tarmac"), (139, 191.5, "apron")):
        paving(m, x0, y - h, x1, y + h, T, c)
    z = T + 0.01
    # joints between the lanes that the paver laid, and places that were repaired later
    for k in range(1, 4):
        stripe(m, -139, y - h + 7.5 * k, 139, y - h + 7.5 * k, 0.12, z - 0.006, "band_black")
    for x0, y0, w, d in ((-112, 3, 26, 7), (-31, -8, 14, 6.5), (22, 1, 34, 7.2), (88, -14, 18, 7), (64, 7, 9, 5)):
        m.box((w, d, 0.02), (x0 + w / 2, y + y0 + d / 2, z - 0.006), "tarmac_new", bevel=0)
    # rubber where the wheels touch down
    for s in (-1, 1):
        for i in range(13):
            L = 22 + (i * 37 % 29)
            m.box((L, 0.62, 0.02), (s * (116 - (i * 13 % 31)), y - 5.6 + i * 0.93, z - 0.004), "band_black", bevel=0)
    for s in (-1, 1):
        stripe(m, -182, y + s * 14, 182, y + s * 14, 0.8, z)
        for i in range(8):  # threshold
            q = (i - 3.5) * 3.1 + (0.8 if i > 3 else -0.8)
            stripe(m, s * 182, y + q, s * 164, y + q, 1.7, z)
        for q in (-1, 1):  # aiming point and touchdown zone
            stripe(m, s * 110, y + q * 6.6, s * 88, y + q * 6.6, 3.8, z + 0.004)
            for k in range(3):
                stripe(m, s * 134, y + q * (4.6 + k * 1.9), s * 120, y + q * (4.6 + k * 1.9), 1.1, z + 0.004)
        for k in range(3):  # chevrons on the blast pad
            stripe(m, s * 191, y - 12 + k * 9.6, s * 184.5, y - 9 + k * 9.6, 0.7, z, "band_yellow")
            stripe(m, s * 191, y - 6 + k * 9.6, s * 184.5, y - 9 + k * 9.6, 0.7, z, "band_yellow")
    m.digits("09", -152, y, z + 0.008, 11, t=1.1)
    m.digits("27", 152, y, z + 0.008, 11, 180, t=1.1)
    stripe(m, -138, y, 138, y, 0.55, z + 0.006, "line", 18, 12)
    for i in range(14):  # lights along the edges
        for s in (-1, 1):
            m.cyl(0.16, 0.36, (-182 + i * 28, y + s * 16.6, T + 0.1), "lamp", seg=6)
    for s, c in ((-1, "green_lamp"), (1, "red_lamp")):
        for i in range(10):
            m.box((0.3, 0.3, 0.26), (s * 184.6, y - 13.5 + i * 3, T + 0.1), c, bevel=0)
    for s in (-1, 1):  # four lamps show the pilots whether they come in too high
        for i in range(4):
            m.box((1.1, 0.8, 0.7), (s * 104, y - 21.5 - i * 2.2, 0.45), "band_red" if i < 2 else "steam_white", bevel=0.05)
            m.box((0.05, 0.5, 0.3), (s * 104.6, y - 21.5 - i * 2.2, 0.5), "lamp", bevel=0)


def sign(m, x, y, text, turn=0):
    """Lit board beside the taxiway."""
    with m.at(x, y, 0, turn):
        w = 1.0 + 0.75 * len(text)
        m.box((0.3, w, 0.95), (0, 0, 0.85), "band_yellow", bevel=0.03)
        m.box((0.32, w - 0.2, 0.75), (0, 0, 0.85), "band_black", bevel=0)
        for s in (-1, 1):
            m.box((0.1, 0.1, 0.5), (0, s * w * 0.35, 0.25), "steel", bevel=0)
        with m.at(0.17, 0, 0.85):
            digits_up(m, text, 0.45, "band_yellow")


def taxiways(m):
    y, h = TAXI, 7.5
    paving(m, -186, y - h - 0.2, 190, y + h, T - 0.004, "tarmac")
    z = T + 0.008
    stripe(m, -176, y, 180, y, 0.32, z, "band_yellow")
    for q in (h - 0.7, h - 1.15):
        stripe(m, -169, y + q, 186, y + q, 0.16, z, "band_yellow")
    for x0, y0, w, d in ((-70, -5, 22, 5), (30, 0, 15, 5.5), (132, -6, 12, 6)):
        m.box((w, d, 0.02), (x0 + w / 2, y + y0 + d / 2, z - 0.01), "tarmac_new", bevel=0)
    for i in range(16):
        m.cyl(0.14, 0.4, (-170 + i * 23.4, y + h + 1.1, 0.24), "screen", seg=6)
    y0, y1 = y + h - 0.1, RUNWAY - 15 - 3.4
    for x in EXITS:
        w = 7
        # the corners are rounded, so that long aircraft get around them
        area(m, [(x - w - 7, y0), (x + w + 7, y0), (x + w, y0 + 6), (x + w, y1 - 6), (x + w + 7, y1), (x - w - 7, y1), (x - w, y1 - 6), (x - w, y0 + 6)], T - 0.008, "tarmac", 1.0)
        stripe(m, x, y, x, RUNWAY - 9, 0.32, z + 0.002, "band_yellow")
        for k, dash in ((0, 0), (0.55, 0), (1.1, 1.0), (1.65, 1.0)):
            stripe(m, x - w + 0.4, y1 - 5.2 + k, x + w - 0.4, y1 - 5.2 + k, 0.28, z + 0.002, "band_yellow", dash, 0.9)
        for s in (-1, 1):
            m.box((0.5, 0.5, 0.5), (x + s * (w + 1.2), y1 - 4.4, 0.4), "red_lamp", bevel=0)
        sign(m, x - w - 3.4, y1 - 4.4, "09" if x < 0 else "27", 90)


def apron(m):
    z = T + 0.01
    slabs(m, -186, -46, 190, 12.4, 10, 3, T)
    stripe(m, -184, 11.2, 188, 11.2, 0.2, z, "band_yellow")
    for i, x in enumerate(STAND_X):
        stripe(m, x, TAXI, x, STANDS - 10, 0.32, z, "band_yellow")
        stripe(m, x - 2.2, STANDS + 6, x + 2.2, STANDS + 6, 0.32, z, "band_yellow")
        stripe(m, x - 1.4, STANDS - 10, x + 1.4, STANDS - 10, 0.32, z, "band_yellow")
        for s in (-1, 1):  # box of the stand; nobody walks behind the red line
            stripe(m, x + s * 12.5, 3, x + s * 12.5, STANDS - 16, 0.18, z)
            stripe(m, x + s * 12.5, STANDS - 16, x + s * 4.5, STANDS - 22, 0.18, z)
        stripe(m, x - 12.5, 3, x + 12.5, 3, 0.22, z, "band_red", 2.0, 1.2)
        m.box((4.4, 4.4, 0.02), (x + 9.4, 6.9, z - 0.004), "band_black", bevel=0)
        m.digits(str(i + 1), x + 9.4, 6.9, z + 0.008, 3.0, 90, "band_yellow", 0.42)
        stain(m, x + 0.6, STANDS + 1.5, z, 2.0, i)
        stain(m, x - 1.0, STANDS - 8, z, 1.5, i + 20)
        for px, py in ((-6, -4), (6, -4), (0, 5)):
            m.cyl(0.24, 0.02, (x + px, STANDS + py, z), "steel", seg=8)
        if i < 7:  # the strip between two stands: extinguishers, chocks, power carts, ladders
            c = x + 18.5
            for q in (-1, 1):
                stripe(m, c + q * 3.6, -1, c + q * 3.6, -28, 0.14, z, "band_red")
            for k in range(6):
                stripe(m, c - 3.4, -26 + k * 4.4, c + 3.4, -23 + k * 4.4, 0.14, z, "band_red")
            m.box((0.9, 0.7, 1.0), (c - 2.4, -29.6, T + 0.5), "box_red", bevel=0.06)
            if i % 2 == 0:
                power_cart(m, c + 0.6, -20.5, T, 90 + 8 * i)
            else:
                bomb_trolley(m, c, -9, T, 84 + 5 * i, ("guided", "bomb", "big", "medium")[i // 2], (3, 3, 2, 3)[i // 2])
            if i in (1, 4):  # steps for the pilots
                with m.at(c - 1.4, -15, T, 10):
                    m.box((1.0, 0.7, 0.12), (0, 0, 2.3), "band_yellow", bevel=0)
                    for q in range(6):
                        m.box((0.16, 0.66, 0.05), (-0.7 - q * 0.22, 0, 2.1 - q * 0.36), "steel", bevel=0)
                    for q in (-0.33, 0.33):
                        m.box((0.08, 0.08, 2.3), (0.4, q, 1.15), "band_yellow", bevel=0)
                        m.box((2.4, 0.06, 0.12), (-0.8, q, 1.25), "band_yellow", bevel=0, rot=(0, -58, 0))
    # helipad
    x, y = 162, STANDS
    m.cyl(13.4, 0.03, (x, y, z), "tarmac", seg=40)
    for r, c in ((13.0, "steam_white"), (12.3, "tarmac"), (8.4, "band_yellow"), (7.9, "tarmac")):
        m.cyl(r, 0.02, (x, y, z + 0.012 + (13.4 - r) * 0.002), c, seg=40)
    for s in (-1, 1):
        stripe(m, x - 3.6, y + s * 2.2, x + 3.6, y + s * 2.2, 0.9, z + 0.04)
    stripe(m, x, y - 2.2, x, y + 2.2, 0.9, z + 0.04)
    for i in range(12):
        a = math.tau * i / 12
        m.cyl(0.2, 0.16, (x + math.cos(a) * 13.9, y + math.sin(a) * 13.9, T + 0.08), "green_lamp", seg=6)


def tower(m, x, y):
    """Control tower: two floors at its foot, a concrete shaft and a cabin of slanted glass."""
    with m.at(x, y, 0):
        house(m, 18, 13, 2, wall="plaster_grey", bay=3.0, open=0.6, kit=0)
        roof_kit(m, 6, 11, -5.4, 0, 6.86, 4, stairs=False)
        with m.at(9, 0, 0, 0):
            door(m, -3.4, 1.8, 2.3, glass=True, steps=2)
        o = [(math.cos(math.radians(22.5 + 45 * i)), math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
        ring = lambda r: [(a * r, b * r) for a, b in o]
        with m.at(3.6, 0, 0):
            m.plan(ring(3.5), 25.4, (0, 0, 0), "bunker", bevel=0, top=0.86)
            for s in (0, 90, 180, 270):  # the staircase gets light through narrow slits
                with m.at(0, 0, 0, s):
                    for i in range(6):
                        m.box((0.12, 0.7, 1.7), (3.27 - 0.055 * i, 0, 8.7 + i * 2.8), "window", bevel=0)
                    m.box((0.2, 1.5, 17.6), (3.2, 1.9, 15.6), "team2", bevel=0, rot=(0, -0.9, 0)) if s == 0 else None
            m.plan(ring(3.4), 1.7, (0, 0, 23.0), "concrete", bevel=0, top=1.62)
            m.plan(ring(5.9), 0.35, (0, 0, 24.7), "concrete", bevel=0)
            for i in range(8):  # railing of the walkway
                a, b = o[i], o[(i + 1) % 8]
                for h in (0.55, 1.1):
                    L = math.dist(a, b) * 5.75
                    m.box((L, 0.06, 0.06), ((a[0] + b[0]) * 2.875, (a[1] + b[1]) * 2.875, 25.05 + h), "steel", bevel=0, rot=(0, 0, 45 * i + 135))
                m.box((0.07, 0.07, 1.1), (a[0] * 5.75, a[1] * 5.75, 25.6), "steel", bevel=0)
            m.plan(ring(4.2), 0.95, (0, 0, 25.0), "steam_white", bevel=0, top=1.04)
            m.plan(ring(4.36), 2.7, (0, 0, 25.95), "window", bevel=0, top=1.17)
            for a, b in o:
                m.box((0.16, 0.16, 2.85), (a * 4.78, b * 4.78, 27.3), "steam_white", bevel=0, rot=(0, 15.5, math.degrees(math.atan2(b, a))))
            m.plan(ring(5.7), 0.5, (0, 0, 28.65), "steam_white", bevel=0.05)
            m.plan(ring(5.3), 0.12, (0, 0, 29.1), "roofing", bevel=0)
            m.box((2.4, 1.9, 1.0), (-1.9, 1.4, 29.7), "box_grey", bevel=0.05)
            m.box((2.6, 2.6, 0.02), (1.6, 1.2, 29.24), "team2", bevel=0)
            for px, py, h in ((2.9, -2.6, 5.0), (-2.6, -2.9, 3.8), (-3.4, 0.2, 4.4), (0.8, 3.6, 3.2)):
                m.cyl(0.06, h, (px, py, 29.1 + h / 2), "steam_white", seg=5)
            m.mark("beacon", (2.9, -2.6, 34.2))
            with m.part("spinner", (0, -0.6, 29.2)):
                m.cyl(0.3, 1.5, (0, -0.6, 29.9), "steel", seg=8)
                m.box((0.4, 5.4, 1.1), (0.15, -0.6, 31.0), "box_orange", bevel=0.05, rot=(0, -10, 0))
                m.box((0.9, 0.5, 0.4), (1.0, -0.6, 30.5), "dark", bevel=0.03)


def fuel_farm(m, x, y):
    """Three tanks behind a wall that would hold their content, pumps and a filling station for tankers."""
    with m.at(x, y, 0):
        paving(m, -27, -14, 21, 14, 0.16, "concrete2")
        for a, b, w, d in ((-3, 13.6, 48, 0.5), (-3, -13.6, 48, 0.5), (-26.7, 0, 0.5, 27.6), (20.7, 0, 0.5, 27.6)):
            m.box((w, d, 1.7), (a, b, 0.85), "bunker", bevel=0.03)
        for i in range(3):
            px = -18.4 + i * 15.4
            tank_v(m, px, 1.5, 0.16, 6.3, 9.4, "tank_white")
            for k in range(16):  # stairs wind around the tank
                a = math.radians(200 + k * 9)
                m.box((1.0, 0.36, 0.08), (px + math.cos(a) * 6.9, 1.5 + math.sin(a) * 6.9, 0.7 + k * 0.58), "steel", bevel=0, rot=(0, 0, math.degrees(a)))
            m.box((3.0, 0.03, 1.1), (px, 1.5 + 6.34, 6.6), "band_red", bevel=0) if i == 1 else None
            pipe(m, [(px + 2, -5.4, 0.8), (px + 2, -9.6, 0.8), (22.6, -9.6, 0.8)], 0.2, "pipe" if i else "band_yellow")
        with m.at(27, -5, 0):
            m.box((6.4, 5.0, 3.3), (0, 0, 1.65), "brick_pale", bevel=0)
            m.box((7.0, 5.6, 0.3), (0, 0, 3.4), "concrete", bevel=0.03)
            with m.at(0, 2.5, 0, 90):
                door(m, -1.2, canopy=False)
                m.box((0.1, 1.4, 1.0), (0.02, 1.2, 1.7), "window", bevel=0)
        paving(m, 21.5, -1.4, 34, 14, 0.18, "concrete")
        for s in (-1, 1):  # roof above the filling place
            for q in (1.5, 11.5):
                m.box((0.3, 0.3, 5.2), (27.7 + s * 4.6, q, 2.6), "steel", bevel=0)
        m.box((11.4, 13.4, 0.5), (27.7, 6.5, 5.4), "steam_white", bevel=0.05)
        m.box((11.5, 13.5, 0.2), (27.7, 6.5, 5.3), "team2", bevel=0)
        for q in (3.2, 9.8):
            m.box((1.0, 0.8, 1.7), (31.0, q, 1.0), "box_red", bevel=0.05)
        truck(m, 27.2, 6.4, 0.18, 90, "tank_grey", "tank", 9.6)


def magazine(m, x, y):
    """Store for bombs: a concrete vault under earth and grass. Only its front with the steel doors is open."""
    with m.at(x, y, 0):
        earth_bank(m, 23, 25, 6.4, 0, -2.2, 0, "turf", 0.42)
        m.box((17.5, 0.8, 5.2), (0, 9.4, 2.6), "bunker", bevel=0.04)
        for s in (-1, 1):
            m.prism([(0, 0), (0, 5.2), (-6.4, 1.0), (-6.4, 0)], 0.6, (s * 8.6, 9.6, 0), "bunker", bevel=0, rot=(0, 0, -90 - s * 24))
        with m.at(0, 9.8, 0, 90):
            for s in (-1, 1):
                m.box((0.3, 2.3, 3.9), (0.08, s * 1.2, 2.0), "sheet_green", bevel=0.03)
                m.box((0.1, 0.12, 1.5), (0.3, s * 0.35, 2.0), "steel", bevel=0)
            m.box((0.9, 6.0, 0.5), (0.2, 0, 4.4), "concrete", bevel=0.03)
            m.box((0.08, 1.3, 1.3), (0.02, 4.6, 3.3), "box_orange", bevel=0)
        for q in (-6, 1):
            m.cyl(0.35, 1.6, (0, q, 7.0), "steel", seg=10)
            m.cyl(0.6, 0.2, (0, q, 7.8), "steel", seg=10)


@model("airbase", longest=11)
def airbase(m, n):
    runway(m)
    taxiways(m)
    apron(m)
    # behind the stands: two hangars, the squadron, the fire brigade, the tower, fuel, bombs
    for x, number, seed in ((-156, "1", 1), (-101, "2", 2)):
        paving(m, x - 24, -79, x + 24, -45.9, T - 0.01, "concrete")
        arch_hangar(m, x, -63.6, T - 0.01, 45, 31, 15.5, 90, number)
        with m.at(x + 27.1, -65, 0):
            paving(m, -3.6, -13, 4.6, 19, 0.2, "concrete2")
            house(m, 6.6, 23, 1, wall="plaster_grey", fh=3.8, bay=3.2, open=0.55, parapet=0.4, kit=0, z=0.2, blind="W")
            ac(m, 0, -6, 4.0, 1.2)
            ac(m, 0, 5, 4.0, 1.2, 90)
            with m.at(0, 11.5, 0.2, 90):
                door(m, 0, 1.6, 2.2, leaf="sheet_blue")
    jet(m, -101, -61, T, -90)
    with m.at(-46, -66, 0):
        paving(m, -20, -13.6, 24, 20, 0.2, "concrete2")
        house(m, 36, 14, 2, z=0.2, wall="brick_red", bay=3.0, open=0.62, kit=5)
        with m.at(-3, 7, 0.2, 90):
            m.box((1.4, 8.0, 7.6), (0.4, 0, 3.8), "plaster_white", bevel=0)
            m.box((0.1, 5.6, 5.2), (1.12, 0, 4.4), "curtain", bevel=0)
            door(m, 0, 2.6, 2.4, glass=True, steps=2, out=1.1)
            m.box((0.12, 3.4, 1.0), (1.16, 0, 7.0), "team2", bevel=0)
        for i in range(7):
            stripe(m, -15 + i * 2.9, 12.4, -15 + i * 2.9, 17.6, 0.12, 0.21)
        for i, c in ((0, "tank_grey"), (1, "navy"), (3, "steam_white"), (5, "paint_red")):
            car(m, -13.5 + i * 2.9, 15, 0.2, 90 + i, c)
        car(m, 14, 14, 0.2, 4, "olive", True)
        flagpole(m, 9, 12.6, 0.2, 11)
        for i in range(5):
            m.ball(0.9, (-17.4 + i * 1.7, 9.2, 0.6), "leaf", scale=(1, 1, 0.8), seg=8)
    with m.at(3, -65, 0):  # fire station
        paving(m, -13.5, -11, 13.5, 19.1, T - 0.02, "concrete")
        house(m, 25, 13, 1, z=T, wall="brick_red", fh=5.6, sill=3.4, head=4.8, bay=3.1, open=0.7, blind="N", parapet=0.7, kit=6)
        m.box((25.3, 0.5, 0.9), (0, 6.4, T + 5.6), "box_red", bevel=0)
        with m.at(0, 6.5, T, 90):
            for i, up in enumerate((0, 1.0, 0, 0.3)):
                shutter(m, -8.7 + i * 5.8, 4.6, 4.5, "box_red", open=up)
        truck(m, 2.9, 11.2, T, 90, "paint_red", "fire", 10)
        truck(m, -8.4, 13.6, T, 82, "paint_red", "fire", 8.4)
        with m.at(10.2, -3.6, T):  # tower where the hoses dry
            m.box((3.2, 3.2, 11.5), (0, 0, 5.75), "brick_red", bevel=0)
            m.box((3.6, 3.6, 0.35), (0, 0, 11.6), "concrete", bevel=0.03)
            m.box((0.08, 1.4, 6.0), (1.61, 0, 7.0), "window", bevel=0)
    paving(m, 20, -79, 45, -45.9, 0.2, "concrete2")
    tower(m, 32, -64)
    car(m, 39, -50, 0.2, 90, "band_yellow", True)
    fuel_farm(m, 76, -65)
    for x in (126, 151, 176):
        magazine(m, x, -66)
    paving(m, 112, -55.6, 190, -45.9, 0.18, "asphalt")
    bomb_trolley(m, 143, -51, 0.18, 4, "big", 2)
    bomb_trolley(m, 137.4, -51.4, 0.18, 4, "guided", 3)
    tug(m, 148.6, -50.8, 0.18, 4)
    truck(m, 168, -50.6, 0.18, 178, "olive", "flat", 9)
    # aprons are busy places
    truck(m, -141.5, -36.5, T, 172, "tank_grey", "tank", 10)
    tug(m, -66, -37.5, T, 25)
    tug(m, 47, -39, T, 184)
    truck(m, 84, -39.6, T, 2, "olive", "tarp", 8.4)
    truck(m, 6, -41, T, 176, "sheet_white", "box", 7.6)
    car(m, 120, 6.2, T, 0, "band_yellow", True)
    for x, y in ((-181, -44), (-128.6, -45), (-73, -44.6), (-15, -44.4), (47.6, -44.6), (110, -44.4), (187.6, -40)):
        mast_light(m, x, y, T, 21, 90)
    # wind sock, glide path transmitter, radar on the meadow between runway and taxiway
    with m.at(-142, 35, 0):
        for i in range(16):
            a = math.tau * i / 16
            m.box((1.4, 0.35, 0.12), (math.sin(a) * 5, math.cos(a) * 5, 0.05), "steam_white", bevel=0, rot=(0, 0, -math.degrees(a)))
        m.cyl(0.09, 6.4, (0, 0, 3.2), "steam_white", seg=6)
        for i in range(5):
            m.cyl(0.62 - i * 0.08, 0.75, (0.5 + i * 0.75, 0, 6.2 - i * 0.1), "box_orange" if i % 2 == 0 else "steam_white", "x", seg=12, r2=0.54 - i * 0.08)
    with m.at(-76, 35.4, 0):
        lattice(m, 0, 0, 0, 11, 1.3, 0.7, "box_red", 6, 0.14)
        for h in (4.5, 7.4, 10.3):
            m.box((0.4, 2.4, 0.5), (0.55, 0, h), "steam_white", bevel=0.03)
        m.box((3.4, 2.6, 2.5), (-3.6, 0, 1.25), "steam_white", bevel=0.04)
        m.box((3.6, 2.8, 0.14), (-3.6, 0, 2.55), "box_red", bevel=0)
        m.mark("beacon", (0, 0, 11.6))
    with m.at(80, 35.4, 0):
        m.box((4.4, 3.2, 2.7), (-4.6, 0, 1.35), "steam_white", bevel=0.04)
        m.box((4.6, 3.4, 0.14), (-4.6, 0, 2.75), "sheet_dark", bevel=0)
        lattice(m, 0, 0, 0, 7.5, 2.4, 1.7, "steel", 4, 0.16)
        m.box((3.0, 3.0, 0.2), (0, 0, 7.6), "steel", bevel=0)
        with m.part("spinner2", (0, 0, 7.8)):
            m.cyl(0.4, 1.0, (0, 0, 8.3), "steel", seg=10)
            m.hull([(-0.35, 3.6, 1.5, 1.1, 9.7, 3), (0.0, 3.8, 1.7, 1.3, 9.7, 3), (0.28, 3.4, 1.4, 1.0, 9.7, 3)], "box_orange", seg=20, fine=1)
            m.box((1.7, 0.4, 0.3), (1.0, 0, 8.9), "steel", bevel=0, rot=(0, 12, 0))
    e, f = 191.6, 79.6
    wire_fence(m, [(-e, 38), (-e, -f), (e, -f), (e, 38)])
    wire_fence(m, [(-e, f - 0.4), (e, f - 0.4)])


def jet(m, x, y, z, turn):
    """A fighter that is being repaired in the hangar. Only its outline can be seen from outside."""
    with m.at(x, y, z, turn):
        m.hull(
            [(8.2, 0.05, 0.05, 0.05, 2.1), (6.2, 0.5, 0.5, 0.45, 2.1), (3.6, 0.8, 0.95, 0.7, 2.1), (0, 1.3, 0.85, 0.8, 2.1), (-5, 1.35, 0.75, 0.7, 2.1), (-7, 1.0, 0.55, 0.55, 2.1)],
            "sky_mid",
            seg=12,
            fine=1,
        )
        m.ball(0.75, (4.3, 0, 2.75), "canopy", scale=(2.1, 0.75, 0.8), seg=10)
        m.wing((1.6, -4.6, 1.0, 2.1), (-2.6, -4.6, 5.6, 2.1), "sky_light", 0.24)
        m.wing((-5.0, -7.4, 0.9, 2.1), (-6.8, -8.2, 3.4, 2.1), "sky_light", 0.18)
        for s in (-1, 1):
            m.prism([(-3.6, 0), (-6.4, 0), (-7.6, 3.0), (-6.2, 3.0)], 0.12, (0, s * 1.25, 2.6), "sky_mid", bevel=0, rot=(s * -14, 0, 0))
        for px, py in ((5.0, 0), (-1.6, 1.5), (-1.6, -1.5)):
            m.cyl(0.08, 1.2, (px, py, 0.9), "steel", seg=6)
            m.cyl(0.36, 0.24, (px, py, 0.36), "rubber", "y", seg=10)
