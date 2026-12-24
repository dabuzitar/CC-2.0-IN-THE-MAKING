"""Headquarters, radar station, intelligence centre and space centre in real size. The front looks to +X."""

import math
from kit import model
from architecture import *

T = 0.25  # height of paved ground


@model("hq", longest=7)
def hq(m, n):
    """80 x 72 m: ministry with two wings around a drive, command floor and antennas on the roof, helipad, bunker, wall and guards."""
    paving(m, -39, -35, -8, 35, T, "concrete2")
    slabs(m, -8, -34, 16, 34, 3, 8, T, "concrete")
    paving(m, 14, -5.5, 39.6, 5.5, T - 0.03, "tarmac")
    m.cyl(12.6, 1.0, (18, 0, T - 0.52), "tarmac", seg=48)
    m.cyl(7.2, 1.0, (18, 0, T - 0.38), "concrete", seg=40)
    m.cyl(6.9, 0.2, (18, 0, T + 0.10), "turf", seg=40)
    flagpole(m, 18, 0, T + 0.1, 15)
    for i in range(10):
        a = math.tau * i / 10
        hedge(m, 18 + math.cos(a) * 5.4, math.sin(a) * 5.4, 18 + math.cos(a + 0.42) * 5.4, math.sin(a + 0.42) * 5.4, T + 0.15, 0.7, 0.7, i)
    # main building, four floors, with the command floor on top
    house(m, 16, 48, 4, -18, 0, T, wall="plaster_sand", bay=3.2, open=0.5, kit=0)
    z = T + 13.6
    house(m, 9, 22, 1, -18.6, 0, z, wall="concrete", fh=3.6, glass="curtain", band=True, sill=0.5, head=2.9, parapet=0.4, kit=0, base="concrete")
    o = [(math.cos(math.radians(22.5 + 45 * i)), math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
    with m.at(-18.6, 0, z + 3.6):
        m.plan([(a * 3.9, b * 3.9) for a, b in o], 1.0, (0, 0, 0), "concrete", bevel=0)
        m.plan([(a * 4.0, b * 4.0) for a, b in o], 1.9, (0, 0, 1.0), "window", bevel=0, top=1.12)
        m.plan([(a * 5.1, b * 5.1) for a, b in o], 0.35, (0, 0, 2.9), "steam_white", bevel=0.04)
        m.plan([(a * 2.5, b * 2.5) for a, b in o], 0.05, (0, 0, 3.24), "team2", bevel=0)
    roof_kit(m, 14, 9, -18, 17.4, z + 0.06, 3, stairs=True)
    lattice(m, -18.5, -17.2, z, 17, 2.4, 0.8, "steel", 9, 0.16)
    m.mark("beacon", (-18.5, -17.2, z + 17.6))
    m.cyl(0.05, 4.4, (-18.5, -17.2, z + 19), "steam_white", seg=5)
    for h, a in ((8, 20), (10.5, 200), (13, 110)):
        with m.at(-18.5 + math.cos(math.radians(a)) * 0.9, -17.2 + math.sin(math.radians(a)) * 0.9, z + h, a):
            m.cyl(0.75, 0.4, (0.3, 0, 0), "steam_white", "x", seg=14)
    radome(m, -13.6, -19.6, z, 2.4)
    dish(m, -23, -12.5, z, 2.1, 42, 200)
    dish(m, -13.2, 13.6, z, 1.6, 50, 40)
    # entrance hall behind six columns
    with m.at(-10, 0, T):
        m.box((5.4, 17, 0.5), (2.4, 0, 0.25), "concrete", bevel=0)
        for i in range(3):
            m.box((0.5, 17, 0.17 * (3 - i)), (5.3 + i * 0.42, 0, 0.17 * (3 - i) / 2), "concrete", bevel=0)
        for i in range(6):
            m.cyl(0.5, 9.0, (4.2, -7 + i * 2.8, 5.0), "plaster_white", seg=16, r2=0.44)
            m.box((1.3, 1.3, 0.35), (4.2, -7 + i * 2.8, 0.65), "plaster_white", bevel=0)
            m.box((1.25, 1.25, 0.35), (4.2, -7 + i * 2.8, 9.6), "plaster_white", bevel=0)
        m.box((5.8, 17.4, 1.3), (2.6, 0, 10.4), "plaster_white", bevel=0)
        m.prism([(-9, 0), (9, 0), (0, 2.4)], 5.6, (2.6, 0, 11.05), "plaster_white", bevel=0, rot=(0, 0, 90))
        m.cyl(1.0, 0.1, (5.42, 0, 12.0), "team2", "x", seg=20)
        m.box((0.2, 12, 6.4), (0.1, 0, 4.0), "curtain", bevel=0)
        with m.at(0.1, 0, 0.45):
            door(m, 0, 3.0, 2.7, glass=True, canopy=False, out=0.1)
        for s in (-1, 1):  # banners in the colours of the country
            m.box((0.08, 2.0, 7.0), (0.3, s * 11.4, 8.0), "team2", bevel=0)
    # wings
    for s in (-1, 1):
        house(m, 24, 12, 3, 3.6, s * 26, T, wall="plaster_sand", bay=3.2, open=0.5, kit=7 + s)
        with m.at(15.6, s * 26, T):
            door(m, 0, 1.8, 2.3, glass=True, steps=1)
        stripe(m, -8, s * 19.4, 14, s * 19.4, 0.3, T + 0.01)
        hedge(m, -6.5, s * 18.6, 13.5, s * 18.6, T, 0.8, 0.9, 4 + s)
    # helipad in one corner, cars in the other
    paving(m, 17.4, -33, 37, -13.4, T - 0.02, "concrete")
    helipad(m, 27.2, -23.2, T, 9.0)
    parking(m, 27.4, 32.6, T - 0.03, 7, 0, seed=4, fill=0.7)
    for x, y in ((21.5, 15.6), (25.4, 15.8)):
        car(m, x, y, T - 0.02, 0, "band_black")
    # behind the house: power for emergencies, bunker, signal lorry
    for i in range(2):
        generator(m, -33.6, -28 + i * 4.6, T, 90)
    tank_h(m, -33, -17.6, T, 1.2, 6.0, "tank_white", 90)
    with m.at(-33.4, 15, T):
        earth_bank(m, 10, 15, 3.4, 0, 1.6, 0, "turf", 0.5)
        m.box((7.6, 0.7, 3.6), (0, -6.4, 1.8), "bunker", bevel=0.04)
        with m.at(0, -6.75, 0, -90):
            m.box((0.4, 4.2, 3.0), (0.1, 0, 1.5), "sheet_dark", bevel=0.05)
            m.box((0.5, 4.8, 0.3), (0.1, 0, 3.1), "band_yellow", bevel=0)
        for q in (-2, 2):
            m.cyl(0.3, 1.2, (q, 2.2, 3.7), "steel", seg=8)
    truck(m, -31.6, -8, T, 90, "olive", "box", 8.4)
    crates(m, -35.4, 2.0, T, 20)
    crates(m, -33.6, 3.0, T, 80)
    for x, y, t in ((37, 33.4, 215), (37, -33.4, 145), (-37.4, 33, 315), (-37.4, -33, 45)):
        light_mast(m, x, y, T, 13, t)
    wall_line(m, [(38.8, -6.6), (38.8, -35), (-39, -35), (-39, 35), (38.8, 35), (38.8, 6.6)], 2.7)
    guard_house(m, 36.6, 8.6, T, 0, 5.6)
    guard_house(m, 36.6, -8.6, T, 180, 5.6)
    bollards(m, 33.2, -5.2, 33.2, 5.2, 7, T - 0.03)


@model("radar", longest=5)
def radar(m, n):
    """48 x 48 m: bunker with the large turning antenna, a white radar dome on a steel tower, cabins, power, fence."""
    paving(m, -23.4, -23.4, 23.4, 23.4, 0.12, "gravel")
    paving(m, 2, -4.4, 24, 4.4, 0.2, "asphalt")
    paving(m, -18, -13, 6, 11, 0.24, "concrete")
    # bunker that carries the antenna
    with m.at(-7, -1.4, 0.24):
        m.box((16, 14, 4.6), (0, 0, 2.3), "bunker", bevel=0)
        m.box((11, 10, 3.6), (0, 0, 6.4), "bunker", bevel=0)
        m.box((16.4, 14.4, 0.4), (0, 0, 4.7), "concrete", bevel=0)
        m.box((12.6, 11.6, 0.5), (0, 0, 8.3), "concrete", bevel=0)
        for q in (-3.4, 0, 3.4):
            m.box((0.1, 1.3, 0.8), (8.0, q, 3.2), "window", bevel=0)
            m.box((0.1, 1.3, 0.8), (5.5, q, 7.2), "window", bevel=0)
        for s in (-1, 1):
            for q in (-4.6, 0, 4.6):
                m.box((1.3, 0.1, 0.8), (q, s * 7.0, 3.2), "window", bevel=0)
        with m.at(8, 5.0, 0):
            door(m, 0, 1.1, 2.1)
        ac(m, 6.4, -5.2, 4.9, 0.9)
        ac(m, -6.4, 5.4, 4.9, 0.9, 90)
        for s, L in ((-1, 12.6), (1, 12.6)):  # railing
            for h in (0.5, 1.05):
                m.box((L, 0.05, 0.05), (0, s * 5.75, 8.5 + h), "steel", bevel=0)
                m.box((0.05, 11.5, 0.05), (s * 6.25, 0, 8.5 + h), "steel", bevel=0)
        for i in range(10):
            m.box((0.08, 1.0, 0.08), (5.7, -3.6 + 0.0, 0.4 + i * 0.45), "steel", bevel=0)
        m.box((2.2, 2.0, 0.05), (-3.4, 3.4, 8.58), "team2", bevel=0)
    with m.part("spinner", (-7, -1.4, 8.8)):
        with m.at(-7, -1.4, 8.8):
            m.cyl(1.5, 1.6, (0, 0, 0.8), "tank_grey", seg=20, r2=1.15)
            m.box((3.4, 3.0, 1.3), (-0.4, 0, 2.2), "tank_grey", bevel=0.08)
            m.box((2.2, 1.6, 0.8), (-2.6, 0, 2.4), "box_grey", bevel=0.05)
            # curved reflector out of narrow strips, on a frame of steel
            N = 17
            for i in range(N):
                q = (i - (N - 1) / 2) / ((N - 1) / 2)
                m.box((0.14, 0.92, 7.0), (1.0 + 1.5 * q * q, q * 7.4, 6.2), "box_orange" if abs(i - 8) > 6 else "tank_white", bevel=0, rot=(0, -11, q * -21))
            for h in (3.6, 6.2, 8.8):
                for s in (-1, 1):
                    m.box((0.18, 7.6, 0.2), (0.95 + (h - 6.2) * -0.2, s * 3.7, h), "steel", bevel=0, rot=(0, 0, s * -10))
            for s in (-1, 1):
                m.box((0.22, 0.22, 6.0), (-0.2, s * 2.2, 5.0), "steel", bevel=0, rot=(0, 12, 0))
                m.box((3.4, 0.16, 0.16), (2.4, s * 1.2, 3.1), "steel", bevel=0, rot=(0, -10, s * 12))
            m.box((0.8, 2.4, 0.7), (4.2, 0, 3.5), "dark", bevel=0.05)
    # dome on a tower
    with m.at(13, 13.4, 0.12):
        m.box((9, 9, 0.5), (0, 0, 0.2), "concrete", bevel=0.03)
        lattice(m, 0, 0, 0.4, 14, 6.4, 4.6, "steel", 5, 0.26)
        m.box((7.4, 7.4, 0.35), (0, 0, 14.5), "steel", bevel=0)
        m.cyl(3.3, 1.0, (0, 0, 15.1), "tank_grey", seg=24)
        m.ball(4.6, (0, 0, 18.6), "tank_white", seg=26)
        for i in range(8):
            a = math.tau * i / 8
            m.box((0.07, 0.07, 1.1), (math.cos(a) * 3.6, math.sin(a) * 3.6, 15.2), "steel", bevel=0)
        m.mark("beacon", (0, 0, 23.6))
        for i in range(13):  # stairs that turn around the tower
            a = i * 90
            with m.at(0, 0, 0.8 + i * 1.05, a):
                m.box((5.2, 0.7, 0.10), (0, 3.6, 0.5), "steel", bevel=0, rot=(0, -11, 0))
                m.box((5.2, 0.05, 0.05), (0, 3.95, 1.5), "steel", bevel=0, rot=(0, -11, 0))
    container(m, 14, -14, 0.14, "sheet_green", 0, 9)
    container(m, 14, -18, 0.14, "sheet_tan", 0, 9)
    generator(m, 4.6, -18, 0.14, 0)
    generator(m, -1.0, -18, 0.14, 0)
    tank_h(m, -9.4, -18.4, 0.14, 1.1, 5.4, "tank_white")
    dish(m, -16.4, 16.6, 0.14, 2.6, 38, 130)
    pipe(m, [(-14.6, 15, 0.4), (-7, 15, 0.4), (-7, 6, 0.4)], 0.12, "dark")
    truck(m, 17.4, 1.6, 0.2, 180, "olive", "box", 8)
    car(m, 9.4, -2.2, 0.2, 0, "olive", True)
    for x, y, t in ((21.4, 21.4, 225), (-21.4, -21.4, 45), (-21.4, 21.4, 315)):
        light_mast(m, x, y, 0.12, 12, t)
    wire_fence(m, [(23.4, -4.8), (23.4, -23.4), (-23.4, -23.4), (-23.4, 23.4), (23.4, 23.4), (23.4, 4.8)], 0.1)


@model("intel_centre", longest=6)
def intel_centre(m, n):
    """64 x 56 m: block of dark glass without a single window that opens, its roof full of coolers, white domes over listening antennas."""
    paving(m, -31, -27, 31, 27, T, "concrete2")
    paving(m, 14, -5, 31.6, 5, T + 0.02, "asphalt")
    with m.at(-9, 1.6, T):
        m.box((32, 27, 1.4), (0, 0, 0.7), "bunker", bevel=0)
        m.box((31, 26, 14.4), (0, 0, 8.4), "curtain_dark", bevel=0)
        for h in (5.4, 9.4):
            m.box((31.3, 26.3, 0.3), (0, 0, h), "dark", bevel=0)
        m.box((31.8, 26.8, 1.5), (0, 0, 16.1), "concrete", bevel=0)
        m.box((30.8, 25.8, 0.1), (0, 0, 16.84), "roofing", bevel=0)
        for s in (-1, 1):  # corner towers with stairs
            m.box((4.4, 4.4, 18.6), (s * 14.4, s * -12.0, 9.3), "bunker", bevel=0)
            m.box((4.7, 4.7, 0.3), (s * 14.4, s * -12.0, 18.7), "concrete", bevel=0)
        for i in range(3):
            for k in range(2):
                with m.at(-8.6 + i * 6.4, -6.2 + k * 4.6, 16.9):
                    m.box((5.4, 3.4, 0.2), (0, 0, 0.3), "steel", bevel=0)
                    m.box((5.2, 3.2, 2.0), (0, 0, 1.5), "box_grey", bevel=0.05)
                    m.box((5.24, 2.6, 1.0), (0, 0, 1.4), "dark", bevel=0)
                    for q in (-1.6, 0, 1.6):
                        m.cyl(0.68, 0.16, (q, 0, 2.56), "dark", seg=14)
                        m.cyl(0.54, 0.18, (q, 0, 2.56), "steel", seg=5, smooth=False)
        for x, y, r in ((-9.6, 7.6, 2.5), (-3.2, 8.4, 1.8)):
            radome(m, x, y, 16.9, r)
        dish(m, 4.6, 7.4, 16.9, 2.4, 40, 60)
        dish(m, 10.6, 7.8, 16.9, 1.6, 55, 160)
        m.box((4.6, 4.6, 0.06), (10.6, -4.6, 16.9), "team2", bevel=0)
        for q, h in ((0, 7), (1.6, 5.2), (3.2, 6)):
            m.cyl(0.05, h, (13.4, 1.0 + q, 16.8 + h / 2), "steam_white", seg=5)
        m.mark("beacon", (13.4, 1.0, 24.0))
        with m.at(15.5, -2.4, 0):  # concrete lock as the only entrance
            m.box((7.4, 8.4, 4.2), (3.4, 0, 2.1), "bunker", bevel=0)
            m.box((8.4, 9.4, 0.4), (3.4, 0, 4.3), "concrete", bevel=0)
            with m.at(7.1, 0, 0):
                door(m, 0, 2.0, 2.4, glass=True, canopy=False)
                m.box((0.1, 5.4, 0.8), (0.04, 0, 3.4), "team2", bevel=0)
    # listening antennas
    for x, y, r, h in ((21.6, 18.4, 6.4, 2.6), (22.6, -17.4, 5.0, 2.2), (10.2, 21.6, 3.6, 1.8)):
        m.cyl(r * 0.9, h, (x, y, T + h / 2), "concrete", seg=30)
        m.cyl(r * 0.94, 0.3, (x, y, T + h), "steel", seg=30)
        m.ball(r, (x, y, T + h + r * 0.66), "tank_white", seg=26)
        with m.at(x - r * 0.9, y, T, 180):
            door(m, 0, 0.9, 1.9, canopy=False)
    for i in range(4):
        generator(m, -28.0, -21 + i * 4.2, T, 0)
    tank_h(m, -27.6, -1.6, T, 1.2, 5.6, "tank_white", 90)
    for i in range(12):  # ring of thin aerials
        a = math.tau * i / 12
        m.cyl(0.06, 8.0, (-27.4 + math.cos(a) * 2.8, 21.6 + math.sin(a) * 2.8, T + 4), "steam_white", seg=5)
    m.cyl(3.2, 0.1, (-27.4, 21.6, T + 0.04), "gravel", seg=24)
    m.cyl(0.4, 2.4, (-27.4, 21.6, T + 1.2), "steam_white", seg=10)
    parking(m, 2.0, -20.4, T, 7, 180, seed=8, fill=0.8, ground=None)
    car(m, 25.4, 2.0, T + 0.02, 180, "band_black")
    for x, y, t in ((29, 25.4, 225), (29, -25.4, 135), (-29.4, -25.4, 45), (-20, 25.6, 315)):
        light_mast(m, x, y, T, 13, t)
    wall_line(m, [(31, -5.4), (31, -27), (-31, -27), (-31, 27), (31, 27), (31, 5.4)], 3.0)
    guard_house(m, 29.2, 7.4, T, 0, 4.6)


@model("satellite_uplink", longest=7)
def satellite_uplink(m, n):
    """88 x 72 m: space centre with a 30 m antenna, two smaller ones, mission control behind curved glass, a rocket on its plinth."""
    paving(m, 8, -35, 43, -4, T, "concrete")
    paving(m, 10, -4, 44, 5, T - 0.02, "asphalt")
    stripe(m, 11, 0.5, 43.5, 0.5, 0.2, T, "line", 3, 2.4)
    # large antenna on its round house
    x, y = -21, -8
    m.cyl(17.4, 1.2, (x, y, T - 0.5), "concrete", seg=48)
    m.cyl(16.8, 0.05, (x, y, T + 0.11), "gravel", seg=48)
    m.cyl(9.0, 1.2, (x, y, T - 0.35), "concrete", seg=36)
    m.cyl(6.6, 6.0, (x, y, T + 3), "bunker", seg=32)
    m.cyl(7.2, 0.6, (x, y, T + 6.2), "concrete", seg=32)
    for i in range(8):
        a = math.tau * (i + 0.5) / 8
        m.box((0.2, 1.4, 1.2), (x + math.cos(a) * 6.55, y + math.sin(a) * 6.55, T + 3.8), "window", bevel=0, rot=(0, 0, math.degrees(a)))
    m.cyl(5.4, 0.5, (x, y, T + 6.6), "steel", seg=32)
    dish(m, x, y, T + 6.7, 13.6, 46, 24, color="tank_white")
    for s in (-1, 1):  # fork that carries the dish
        a = math.radians(24 + s * 90)
        m.box((3.0, 1.2, 12.0), (x + math.cos(a) * 3.4, y + math.sin(a) * 3.4, T + 12.6), "tank_grey", bevel=0.1, rot=(0, 0, 24), top=(0.6, 1))
    m.mark("beacon", (x, y, T + 36))
    for px, py, r, yaw in ((-34, 23, 5.6, 40), (-17, 24, 5.6, 40)):
        m.cyl(6.4, 1.0, (px, py, T - 0.4), "concrete", seg=30)
        dish(m, px, py, T + 0.1, r, 52, yaw, color="tank_white")
        container(m, px + 6.8, py - 3.4, T - 0.15, "sheet_white", 90, 5)
    pipe(m, [(-27, 18.6, 0.4), (-27, 10, 0.4)], 0.14, "dark")
    # mission control
    pts = [(math.cos(a) * 15.5, math.sin(a) * 9.4) for a in (math.tau * i / 40 for i in range(40))]
    top = glass_house(m, pts, 3, 25, -21, T, 4.2, "curtain", "steam_white")
    with m.at(25, -21, top):
        m.cyl(4.4, 1.6, (-3.4, 0, 0.7), "steam_white", seg=30)
        m.cyl(4.5, 0.9, (-3.4, 0, 0.9), "window", seg=30)
        m.cyl(4.9, 0.3, (-3.4, 0, 1.6), "steam_white", seg=30)
        m.cyl(3.0, 0.05, (-3.4, 0, 1.78), "team2", seg=30)
        dish(m, 6.0, 3.0, 0, 1.6, 45, 60)
        dish(m, 6.4, -2.8, 0, 1.2, 60, 200)
        ac(m, 2.6, 4.4, 0, 1.1, 20)
        ac(m, 2.4, -4.6, 0, 1.1, -20)
        ac(m, -10, 2.2, 0, 1.1)
        ac(m, -10, -2.2, 0, 1.1)
    with m.at(25, -11.2, T, 90):
        m.box((3.4, 8.0, 0.3), (1.2, 0, 3.8), "steam_white", bevel=0.05)
        for s in (-1, 1):
            m.cyl(0.14, 3.7, (2.6, s * 3.4, 1.85), "chrome", seg=8)
        door(m, 0, 3.4, 2.7, glass=True, canopy=False)
    # rocket on its plinth
    x, y = 27, 21
    m.cyl(11.6, 1.1, (x, y, T - 0.45), "concrete", seg=40)
    m.cyl(8.6, 0.06, (x, y, T + 0.12), "turf", seg=40)
    m.cyl(4.4, 0.9, (x, y, T + 0.4), "concrete", seg=24)
    with m.at(x, y, T + 0.8):
        for i in range(4):
            a = math.tau * (i + 0.5) / 4
            m.box((0.4, 0.4, 2.4), (math.cos(a) * 1.7, math.sin(a) * 1.7, 1.2), "steel", bevel=0)
            m.cyl(0.62, 1.6, (math.cos(a) * 0.9, math.sin(a) * 0.9, 1.7), "burnt", seg=14, r2=0.32)
        m.hull([(2.2, 1.9, 1.9, 1.9, 0), (2.6, 1.95, 1.95, 1.95, 0), (17.5, 1.95, 1.95, 1.95, 0), (18.6, 1.5, 1.5, 1.5, 0), (25.4, 1.5, 1.5, 1.5, 0), (28.8, 0.75, 0.75, 0.75, 0), (30.4, 0.06, 0.06, 0.06, 0)], "tank_white", seg=26, fine=3, axis="z")
        for h, k, c in ((5.0, 1.97, "band_black"), (9.4, 1.97, "band_black"), (16.4, 1.97, "band_black"), (19.4, 1.52, "band_black"), (12.4, 1.97, "team2"), (24.6, 1.53, "band_red")):
            m.cyl(k, 0.9 if c != "team2" else 2.4, (0, 0, h), c, seg=26, cap=False)
        for i in range(4):
            a = 45 + 90 * i
            with m.at(0, 0, 0, a):
                m.prism([(1.8, 2.4), (3.6, 2.0), (3.6, 3.4), (1.8, 7.0)], 0.16, (0, 0, 0), "band_black", bevel=0)
        for i in range(2):
            m.cyl(0.62, 11.0, (0, (i * 2 - 1) * 2.5, 8.4), "tank_white", seg=16)
            m.cyl(0.62, 1.6, (0, (i * 2 - 1) * 2.5, 14.7), "band_red", seg=16, r2=0.06)
    m.mark("light", (x + 6, y, 8))
    for i in range(6):
        a = math.tau * i / 6
        m.box((0.5, 0.5, 0.4), (x + math.cos(a) * 7.4, y + math.sin(a) * 7.4, T + 0.3), "lamp", bevel=0.05)
    hedge(m, 13.6, 10.2, 13.6, 32, 0, 1.0, 1.1, 5)
    parking(m, 1.4, 33, T - 0.03, 8, 0, seed=12, fill=0.75)
    parking(m, 1.4, 9.4, T - 0.03, 8, 180, seed=13, fill=0.6)
    for i in range(3):
        flagpole(m, 41, 8 + i * 2.4, T, 9)
    for px, py, t in ((41.6, -33.4, 135), (9.6, -33.6, 45), (41.6, 33, 225), (-40, -33, 45)):
        light_mast(m, px, py, 0.1, 13, t)
    wire_fence(m, [(43.4, -5), (43.4, -35.4), (-43.4, -35.4), (-43.4, 35.4), (43.4, 35.4), (43.4, 6)], 0.0)
    guard_house(m, 40.4, 6.6, T, 0, 5.0)
