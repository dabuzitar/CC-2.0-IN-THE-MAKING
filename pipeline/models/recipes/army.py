"""Barracks, vehicle works and shipyard in real size. The front looks to +X: that is where soldiers, vehicles and ships come out."""

import math, random
from kit import model
from architecture import *

T = 0.25  # height of paved ground


@model("barracks", longest=6)
def barracks(m, n):
    """80 x 56 m: two blocks for the soldiers, mess, drill square with flag, obstacle course, lorries, water tower."""
    paving(m, -39, -27, 14, 27, T - 0.05, "concrete2")
    paving(m, -14, -9.6, 39.8, 9.6, T, "asphalt")
    paving(m, 14, -27, 34, -9.4, T, "asphalt")
    for s in (-1, 1):
        house(m, 40, 12.6, 3, -14.6, s * 19.4, T, wall="plaster_sand", bay=2.9, open=0.5, kit=0, parapet=0.1, trim="concrete")
        gable_roof(m, 40, 12.6, -14.6, s * 19.4, T + 10.4, 3.4, "sheet_green", "plaster_sand")
        for i in range(5):  # dormers
            with m.at(-30.6 + i * 8, s * 19.4, T + 10.4, 90 * s):
                m.box((2.6, 1.7, 1.6), (3.6, 0, 1.3), "plaster_sand", bevel=0)
                m.box((0.1, 1.1, 0.9), (4.92, 0, 1.4), "window", bevel=0)
                m.box((3.2, 2.1, 0.14), (3.5, 0, 2.18), "sheet_green", bevel=0)
        for i in (0, 1):  # stairs from the square
            with m.at(-24.6 + i * 20, s * 13.1, T, -90 * s):
                door(m, 0, 1.7, 2.3, glass=True, steps=2)
        for i in range(3):
            m.box((0.9, 0.9, 2.0), (-28 + i * 13, s * 21.4, T + 13.2), "brick_red", bevel=0)
        with m.at(5.4, s * 19.4, T):
            m.box((0.1, 2.4, 6.6), (0.05, 0, 5.4), "team2", bevel=0)
    # drill square
    z = T + 0.012
    for s in (-1, 1):
        stripe(m, -12, s * 8.4, 26, s * 8.4, 0.2, z)
    for x in (-12, 26):
        stripe(m, x, -8.4, x, 8.4, 0.2, z)
    for i in range(4):
        stripe(m, -10, -5.4 + i * 3.6, 24, -5.4 + i * 3.6, 0.1, z, "line", 0.8, 0.8)
    m.cyl(3.0, 0.02, (-20.4, 0, T - 0.03), "steam_white", seg=30)
    m.cyl(2.8, 0.02, (-20.4, 0, T - 0.02), "team2", seg=30)
    flagpole(m, -20.4, 0, T - 0.04, 14)
    with m.at(-25.6, 0, T - 0.05):  # stand for the officers
        m.box((2.6, 8, 0.8), (0, 0, 0.4), "concrete", bevel=0)
        m.box((3.0, 8.6, 0.16), (0, 0, 3.6), "team2", bevel=0.03)
        for a in (-1, 1):
            for b in (-1, 1):
                m.cyl(0.07, 3.0, (a * 1.2, b * 3.9, 2.1), "steel", seg=6)
    # mess hall with kitchen
    house(m, 9.4, 21, 1, -33.6, 0, T, wall="brick_red", fh=4.4, sill=1.2, head=3.2, bay=3.4, open=0.62, kit=4)
    chimney(m, -36.4, 8.0, T, 0.5, 9.4, "brick_red", 0)
    # obstacle course on sand
    with m.at(24.4, 18.8, 0):
        m.box((28, 14.6, 1.1), (0, 0, -0.42), "sandbag", bevel=0.05)
        for i, h in enumerate((1.4, 2.2, 3.0)):
            m.box((0.3, 4.0, h), (-10.6 + i * 4.2, 4.2, h / 2), "wood", bevel=0)
        for i in range(5):
            m.box((0.24, 4.0, 0.24), (3.6 + i * 1.7, 4.2, 0.9 + 0.25 * (i % 2)), "wood", bevel=0)
            for q in (-1.8, 1.8):
                m.box((0.2, 0.2, 1.1), (3.6 + i * 1.7, 4.2 + q, 0.5), "wood", bevel=0)
        for q in (-5.4, -1.0):  # frame for ropes
            m.box((0.3, 0.3, 5.6), (-9.4, q, 2.8), "wood", bevel=0)
        m.box((0.3, 5.4, 0.3), (-9.4, -3.2, 5.5), "wood", bevel=0)
        for i in range(4):
            m.cyl(0.05, 5.2, (-9.4, -4.8 + i * 1.05, 2.8), "sandbag", seg=5)
        for i in range(6):  # beams
            m.box((3.2, 0.24, 0.24), (-5.4 + i * 3.0, -3.2 + (i % 2) * 1.0, 0.6 + 0.12 * i), "wood", bevel=0, rot=(0, 0, 14 if i % 2 else -14))
        for i in range(7):  # net above the ground
            m.box((0.05, 3.6, 0.05), (5.0 + i * 1.1, -4.6, 0.7), "wire", bevel=0)
            m.box((6.6, 0.05, 0.05), (8.3, -6.4 + i * 0.6, 0.7), "wire", bevel=0)
    # lorries in a row, water tower, guard
    for i in range(4):
        stripe(m, 17.4 + i * 4.6, -25.6, 17.4 + i * 4.6, -14, 0.14, z)
        if i < 3:
            truck(m, 19.7 + i * 4.6, -20.4, T, 90, "olive", "tarp", 8.6)
    car(m, 10.4, -11.6, T - 0.04, 4, "olive", True)
    car(m, 36.6, -13.4, 0.1, 90, "olive", True)
    with m.at(36.2, -22.6, 0):
        lattice(m, 0, 0, 0, 11, 4.4, 3.4, "steel", 4, 0.2)
        m.cyl(2.7, 3.4, (0, 0, 12.8), "tank_white", seg=22, bevel=0.05)
        m.cyl(2.8, 1.1, (0, 0, 15.0), "sheet_green", seg=22, r2=0.2)
        m.box((0.05, 2.4, 1.6), (2.68, 0, 12.9), "team2", bevel=0)
        m.mark("beacon", (0, 0, 15.9))
    for x, y, t in ((37.4, 10.4, 200), (-7, 10.6, 270), (-7, -10.6, 90), (12.4, -26, 60)):
        light_mast(m, x, y, 0.1, 10, t)
    m.mark("light", (9, 0, 6))
    wire_fence(m, [(39.6, -7.4), (39.6, -27.6), (-39.6, -27.6), (-39.6, 27.6), (39.6, 27.6), (39.6, 7.4)], 0.0)
    guard_house(m, 37.4, 6.6, T, 0, 10.4)


@model("factory", longest=8)
def factory(m, n):
    """104 x 80 m: assembly hall under a saw-tooth roof, high bay with two gates, paint shop, crane yard with hulls and turrets, siding."""
    slabs(m, -51.4, -39.4, 51.4, 39.4, 7, 5, T, "concrete2")
    # assembly hall: eight roof teeth with glass to the north
    L, W, H = 62, 43, 13
    with m.at(-19, -10, T):
        m.box((L, W, H), (0, 0, H / 2), "sheet", bevel=0)
        m.box((L + 0.3, W + 0.3, 3.0), (0, 0, 0.6), "brick_red", bevel=0)
        k = 8
        s = L / k
        for i in range(k):
            x = -L / 2 + i * s
            m.prism([(x, 0), (x, 4.0), (x + 0.5, 4.2), (x + s, 0)], W, (0, 0, H), "sheet_dark", bevel=0)
            m.box((0.16, W - 1.6, 2.7), (x - 0.04, 0, H + 2.0), "skylight", bevel=0)
            for q in range(9):
                m.box((0.2, 0.14, 2.8), (x - 0.08, -W / 2 + W * (q + 0.5) / 9, H + 2.0), "steel", bevel=0)
            for q in (-13, 0, 13):
                m.cyl(0.55, 0.9, (x + s * 0.62, q, H + 2.1), "steel", seg=12)
                m.ball(0.8, (x + s * 0.62, q, H + 2.8), "pipe", scale=(1, 1, 0.75), seg=12)
        for i in range(11):
            for q in (-1, 1):
                m.box((0.4, 0.3, H), (-L / 2 + 0.3 + (L - 0.6) * i / 10, q * (W / 2 + 0.1), H / 2), "steel", bevel=0)
        for i in range(10):
            for q in (-1, 1):
                m.box((L / 10 - 0.9, 0.14, 2.2), (-L / 2 + L * (i + 0.5) / 10, q * (W / 2 + 0.04), 8.6), "window", bevel=0)
    # high bay at the front, one gate is open and a new tank rolls out
    with m.at(22, -10, T):
        m.box((20, 43, 19), (0, 0, 9.5), "sheet_blue", bevel=0)
        m.box((20.4, 43.4, 0.8), (0, 0, 19.2), "sheet_dark", bevel=0)
        m.box((19.6, 42.6, 0.1), (0, 0, 19.62), "roofing", bevel=0)
        m.box((20.3, 43.3, 2.2), (0, 0, 0.6), "concrete2", bevel=0)
        roof_kit(m, 17, 38, 0, 0, 19.66, 12, big=1.3)
        m.box((7, 7, 0.06), (3.0, 9.4, 19.7), "team2", bevel=0)
        with m.at(10, 0, 0):
            for q, up in ((-11, 0.0), (11, 0.72)):
                m.box((0.7, 13.6, 12.6), (0.1, q, 6.3), "steel", bevel=0)
                m.box((0.74, 12.4, 11.6), (0.12, q, 5.8), "hole", bevel=0)
                for i in range(6):
                    h = 11.6 * (1 - up) / 6
                    m.box((0.3, 12.4, h - 0.08), (0.42, q, 11.6 * up + h * (i + 0.5)), "sheet_white", bevel=0)
                for s in (-1, 1):
                    for i in range(6):
                        m.box((0.5, 0.7, 1.0), (0.5, q + s * 6.6, 0.5 + i), "band_yellow" if i % 2 else "band_black", bevel=0)
            m.box((0.16, 30, 2.6), (0.1, 0, 15.6), "team2", bevel=0)
            for q, d in ((-11, "1"), (11, "2")):
                with m.at(0.2, q, 15.6):
                    digits_up(m, d, 1.9)
            door(m, 0, 1.4, 2.2)
            for s in (-1, 1):
                m.mark("light", (4, s * 11, 9))
    tank_dummy(m, 33.4, 1.0, T, 0)
    for q in (-21, 1):  # lanes out of the gates
        for s in (-1, 1):
            stripe(m, 33, q + s * 5.8, 51, q + s * 5.8, 0.24, T + 0.012, "band_yellow")
    # paint shop with ducts and chimney
    hall(m, 40, 16.4, 9, -30.4, 28.4, T, "sheet_white", "sheet", rise=1.8, bay=5.7, vents=4)
    for i in range(3):
        pipe(m, [(-44 + i * 12, 22.0, T + 11.2), (-44 + i * 12, 16.0, T + 11.2)], 0.6, "sheet")
        m.cyl(0.9, 2.2, (-44 + i * 12, 25.4, T + 11.6), "steel", seg=14)
    chimney(m, -6.4, 21.4, T, 1.3, 29, "brick_red", 0)
    with m.at(-10.4, 28.4, T):
        shutter(m, 0, 5.4, 5.6, "sheet_green")
    # crane yard: hulls in primer, turrets on trestles, plates, track links
    column_crane(m, 10.6, 25.6, T, 15, 23)
    for i, (x, y, t) in enumerate(((22, 21, 90), (28, 21, 90), (22, 31.4, 90))):
        tank_dummy(m, x, y, T, t, bare=True, turret=False)
    for i in range(3):
        with m.at(28.4 + i * 4.4, 32.6, T):
            for q in (-0.9, 0.9):
                m.box((2.8, 0.2, 0.8), (0, q, 0.4), "wood", bevel=0)
            m.plan([(1.7, 0.7), (0.7, 1.45), (-1.7, 1.4), (-2.2, 0), (-1.7, -1.4), (0.7, -1.45), (1.7, -0.7)], 0.75, (0, 0, 0.8), "rust", bevel=0, top=0.86)
    for i in range(5):
        m.box((6.4, 2.4, 0.3), (0.4, 31 + (i % 2) * 3.2, T + 0.3 + (i // 2) * 0.42), "tank_grey" if i % 2 else "rust", bevel=0)
    for i in range(4):
        m.cyl(0.9, 0.62, (1.0 + i * 2.1, 36.4, T + 0.9), "track", "y", seg=14)
    # finished tanks wait in a row
    for i in range(4):
        tank_dummy(m, 46.4, 15.4 + i * 6.0, T, 0, ("olive", "olive", "olive", "olive")[i])
    # siding along the back with flat wagons
    for q in (-36.6, -35.2):
        m.box((102, 0.12, 0.2), (0, q, T + 0.1), "steel", bevel=0)
    for i in range(50):
        m.box((0.3, 2.6, 0.14), (-50 + i * 2.05, -35.9, T + 0.02), "wood", bevel=0)
    for i in range(3):
        with m.at(-36 + i * 15.4, -35.9, T):
            m.box((13.6, 2.8, 0.3), (0, 0, 1.3), "dark", bevel=0)
            for q in (-4.8, 4.8):
                m.box((2.6, 2.0, 0.5), (q, 0, 0.8), "dark", bevel=0)
                for w in (-0.9, 0.9):
                    m.cyl(0.42, 1.7, (q + w, 0, 0.5), "steel", "y", seg=12)
        if i < 2:
            tank_dummy(m, -36 + i * 15.4, -35.9, T + 1.44, 0)
        else:
            stacks(m, -36 + i * 15.4, -35.9, T + 1.44, 1, 1, 5, 1)
    # offices
    house(m, 13, 22, 3, 44, -24.6, T, wall="brick_red", bay=2.9, open=0.6, kit=7, band=False)
    with m.at(50.5, -24.6, T):
        door(m, 0, 2.2, 2.4, glass=True, steps=1)
    parking(m, 42.4, -8.6, T - 0.02, 5, 0, seed=21, fill=0.8, ground=None)
    truck(m, 38.6, 24, T, 90, "olive", "flat", 10)
    for x, y in ((50, 37.8), (-50, 37.8), (-50, -38), (50, -38.4), (4, 16.6)):
        mast_light(m, x, y, T, 19, math.degrees(math.atan2(-y, -x)))
    wall_line(m, [(51.6, -8.0), (51.6, -39.6), (-51.6, -39.6), (-51.6, 39.6), (51.6, 39.6), (51.6, 12)], 2.6, color="brick_red")


@model("shipyard", longest=8)
def shipyard(m, n):
    """96 x 72 m: a hull on its blocks under a portal crane, two halls, a turning crane on the quay, plates and sections."""
    slabs(m, -47.4, -35.4, 46, 35.4, 6, 5, T, "concrete")
    m.box((3.0, 71, 3.4), (46.4, 0, -1.0), "bunker", bevel=0)  # quay wall
    for i in range(12):
        m.cyl(0.32, 0.7, (46.6, -33 + i * 6, T + 0.9), "band_yellow", seg=10)
        m.box((0.7, 1.5, 2.2), (48.0, -30 + i * 5.6, -0.5), "rubber", bevel=0.1)
    # rails for the portal crane and the slipway of the ship
    for q in (-15, 15):
        m.box((92, 0.5, 0.06), (-0.6, q, T + 0.02), "steel", bevel=0)
    for q in (-3, 0, 3):
        m.box((86, 0.4, 0.08), (3.4, q, T + 0.03), "steel", bevel=0)
    # ship under construction, 58 m: finished astern, frames showing at the bow
    keel = 1.9
    with m.at(10, 0, T + keel, 0):
        for i in range(13):
            m.box((1.4, 2.6, keel), (-26 + i * 4.2, 0, -keel / 2), "wood" if i % 2 else "concrete2", bevel=0)
            if 1 < i < 11:
                for s in (-1, 1):
                    m.box((0.5, 0.5, keel + 1.8), (-26 + i * 4.2, s * 3.6, -keel / 2 + 0.6), "steel", bevel=0, rot=(s * 14, 0, 0))
        m.hull([(28, 0.10, 0.1, 0.1, 3.0, 2), (24, 1.1, 0.4, 2.4, 3.2, 2.2), (14, 3.6, 0.4, 3.1, 3.2, 2.8), (-10, 4.6, 0.4, 3.2, 3.2, 3.4), (-24, 4.2, 0.4, 2.4, 3.2, 3.0), (-28, 3.8, 0.4, 1.4, 3.2, 2.6)], "waterline", seg=26, fine=2)
        m.hull([(31, 0.12, 0.2, 0.2, 7.4, 2), (26, 1.9, 1.5, 3.6, 6.2, 2.2), (14, 4.5, 1.4, 2.6, 5.8, 3.0), (-10, 5.0, 1.2, 2.4, 5.6, 4.0), (-24, 4.7, 1.2, 2.4, 5.6, 4.0), (-28.4, 4.4, 1.2, 2.2, 5.6, 4.0)], "hull", seg=26, fine=2)
        m.box((36, 8.4, 0.2), (-9, 0, 6.86), "deck", bevel=0)
        m.box((13, 7.0, 3.0), (-3, 0, 8.4), "super", bevel=0.05, top=(0.94, 0.94))
        m.box((8, 5.6, 2.8), (-2.4, 0, 11.2), "rust", bevel=0.05, top=(0.9, 0.92))
        m.box((0.1, 4.6, 0.9), (1.5, 0, 11.6), "hole", bevel=0)
        m.box((9, 6.2, 2.4), (-17.4, 0, 8.1), "super", bevel=0.05)
        lattice(m, -4.6, 0, 12.5, 6, 1.8, 0.7, "steel", 4, 0.12)
        for i in range(6):  # open frames of the bow
            q = 15 + i * 1.8
            m.box((0.16, 7.2 - i * 0.7, 0.2), (q, 0, 8.6), "rust", bevel=0)
            for s in (-1, 1):
                m.box((0.16, 0.2, 1.9), (q, s * (3.6 - i * 0.35), 7.8), "rust", bevel=0)
        for s in (-1, 1):  # scaffolds along the sides
            for i in range(9):
                m.box((0.12, 0.12, 9.6), (-22 + i * 4.6, s * 6.6, 2.9), "steel", bevel=0)
                m.box((0.12, 0.12, 9.6), (-22 + i * 4.6, s * 5.5, 2.9), "steel", bevel=0)
            for h in (0.6, 2.8, 5.0, 7.0):
                m.box((37.4, 1.3, 0.1), (-3.6, s * 6.05, h), "wood", bevel=0)
                m.box((37.4, 0.06, 0.06), (-3.6, s * 6.65, h + 1.0), "band_yellow", bevel=0)
        with m.at(-28.8, 0, 1.7):  # propeller and rudder
            for s in (-1, 1):
                m.cyl(0.3, 1.2, (0, s * 2.0, 0), "bronze", "x", seg=10)
                for b in range(5):
                    a = math.tau * b / 5
                    m.box((0.12, 0.8, 1.3), (-0.3, s * 2.0 + math.sin(a) * 0.8, math.cos(a) * 0.8), "bronze", bevel=0.03, rot=(-math.degrees(a), 0, 18))
        m.mark("smoke", (-17, 0, 9.6))
    # portal crane, 30 m wide and 34 m high
    with m.at(4, 0, T):
        for s in (-1, 1):
            for q in (-4.4, 4.4):
                m.box((1.3, 1.5, 30), (q * 0.62, s * 15, 16), "box_blue_plain", bevel=0.06, rot=(0, (4.4 - abs(q)) + (3.4 if q > 0 else -3.4), 0))
            m.box((12.6, 1.8, 1.6), (0, s * 15, 1.6), "box_blue_plain", bevel=0.05)
            for q in (-4.6, -2.8, 2.8, 4.6):
                m.cyl(0.55, 0.7, (q, s * 15, 0.6), "dark", "y", seg=12)
            m.box((6.6, 1.3, 1.2), (0, s * 15, 17), "box_blue_plain", bevel=0.04)
        for q in (-2.0, 2.0):
            m.box((1.5, 42, 3.0), (q, 0, 32.4), "box_blue_plain", bevel=0.05)
            m.box((0.1, 30, 2.0), (q + (0.8 if q > 0 else -0.8), 0, 32.4), "team2", bevel=0)
            m.box((0.05, 42, 0.05), (q * 1.4, 0, 35.0), "band_yellow", bevel=0)
        for s in (-1, 1):
            m.box((5.4, 1.4, 2.6), (0, s * 20.4, 32.4), "box_blue_plain", bevel=0.05)
        m.box((5.2, 5.0, 2.2), (0, 4.6, 35.0), "tank_grey", bevel=0.06)
        m.box((2.2, 2.4, 2.6), (0, -13.0, 29.4), "glass", bevel=0.05)
        for a in (-1, 1):
            for b in (-1, 1):
                m.cyl(0.05, 16, (a * 0.9, 4.6 + b * 1.2, 23.2), "wire", seg=4)
        m.box((2.6, 3.4, 0.7), (0, 4.6, 15.2), "band_yellow", bevel=0.05)
        m.mark("beacon", (0, 20.4, 34.6))
        m.box((0.6, 0.6, 0.6), (0, 20.4, 34.0), "red_lamp", bevel=0)
    # halls
    hall(m, 30, 16, 15, -31.4, 26, T, "sheet_blue", "sheet", rise=2.0, bay=6, vents=3)
    with m.at(-16.4, 26, T):
        shutter(m, 0, 10.0, 11.0, "sheet_white", open=0.35)
        m.box((0.12, 11, 1.5), (0.05, 0, 13.4), "team2", bevel=0)
    hall(m, 34, 16, 11, -29.4, -26, T, "sheet", "sheet_dark", rise=2.0, bay=5.7, vents=4)
    with m.at(-12.4, -26, T):
        shutter(m, -3.4, 5.6, 6.6, "sheet_green")
        door(m, 4.4, 1.1, 2.1)
    # quay crane
    column_crane(m, 35.4, 26, T, 17, 24)
    # section of a hull, plates, pipes, a spare propeller
    with m.at(8, 27, T):
        for s in (-1, 1):
            m.box((8, 0.2, 5.4), (0, s * 4.4, 3.6), "rust", bevel=0)
        m.box((8, 9, 0.2), (0, 0, 0.9), "rust", bevel=0)
        m.box((8, 9, 0.2), (0, 0, 3.7), "rust", bevel=0)
        for i in range(6):
            m.box((0.14, 8.8, 0.5), (-3.6 + i * 1.44, 0, 1.2), "rust", bevel=0)
            m.box((0.14, 0.5, 5.2), (-3.6 + i * 1.44, 4.1, 3.6), "rust", bevel=0, mirror=True)
    for i in range(6):
        m.box((9, 3.0, 0.2), (3 + (i % 2) * 0.4, -23 - (i // 3) * 4.4, T + 0.3 + (i % 3) * 0.3), "rust" if i % 2 else "tank_grey", bevel=0)
    for i in range(10):
        m.cyl(0.35, 8, (15.4, -21.6 - (i % 5) * 0.74, T + 0.4 + (i // 5) * 0.64), "pipe", "x", seg=10)
    with m.at(22.6, 28, T + 0.3):
        m.cyl(0.55, 1.1, (0, 0, 0.7), "bronze", seg=14)
        for b in range(5):
            a = math.tau * b / 5
            m.box((2.0, 1.4, 0.16), (math.cos(a) * 1.5, math.sin(a) * 1.5, 0.7), "bronze", bevel=0.05, rot=(22, 0, math.degrees(a)))
    stacks(m, 33, -28, T, 1, 3, 9, 2, 90)
    house(m, 8, 12, 2, 24.6, -28.4, T, wall="plaster_white", bay=2.7, open=0.62, kit=4)
    truck(m, -4.4, -18.6, T, 0, "band_yellow", "flat", 10)
    car(m, 40, -14, T, 90, "steam_white", True)
    for x, y in ((-45.6, 0), (43, 17), (43, -17.6), (-8, 33.6), (-8, -33.6)):
        mast_light(m, x, y, T, 18, math.degrees(math.atan2(-y, -x)))
