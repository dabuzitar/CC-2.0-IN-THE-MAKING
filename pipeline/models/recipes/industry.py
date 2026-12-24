"""Power stations, supply depot, oil pump, trade centre and research institute in real size. The front looks to +X."""

import math, random
from kit import model
from architecture import *

T = 0.25  # height of paved ground


def boiler(m, x, y, z, stack=46):
    """Steam boiler behind a gas turbine: clad block in a steel frame with platforms, inlet duct and chimney."""
    with m.at(x, y, z):
        m.box((8.4, 15, 15.4), (0, 0, 9.4), "sheet", bevel=0)
        m.prism([(-7.5, 1.7), (-7.5, 17.1), (-13.4, 6.8), (-13.4, 1.7)], 7.4, (0, 0, 0), "sheet_dark", bevel=0, rot=(0, 0, 90))
        for px in (-4.7, 4.7):
            for py in (-7.6, -2.5, 2.5, 7.6):
                m.box((0.36, 0.36, 19), (px, py, 9.5), "steel", bevel=0)
            for h in (6, 11.4, 17.4):
                m.box((1.5, 16.4, 0.14), (px + (0.7 if px > 0 else -0.7), 0, h), "steel", bevel=0)
                for q in (0.55, 1.1):
                    m.box((0.06, 16.4, 0.06), (px + (1.4 if px > 0 else -1.4), 0, h + q), "band_yellow", bevel=0)
        for py in (-7.6, 7.6):
            m.box((9.6, 0.3, 0.3), (0, py, 18.8), "steel", bevel=0)
        for i in range(3):  # drums and pipes on the roof
            m.cyl(0.75, 6.4, (0, -5 + i * 4.6, 18.2), "tank_white", "x", seg=14)
            m.cyl(0.18, 2.4, (2.0, -5 + i * 4.6, 19.8), "pipe", seg=8)
        m.box((5.4, 3.0, 5.0), (0, 8.6, 13.0), "sheet_dark", bevel=0)
        for i in range(7):  # zigzag of stairs
            with m.at(-6.1, 0, 0.6 + i * 2.5):
                m.box((1.0, 5.2, 0.14), (0, 0, 1.2), "steel", bevel=0, rot=(26 if i % 2 else -26, 0, 0))
                m.box((0.06, 5.2, 0.06), (-0.5, 0, 2.2), "band_yellow", bevel=0, rot=(26 if i % 2 else -26, 0, 0))
    chimney(m, x, y + 11.4, z, 1.9, stack, "tank_white", 3)
    for h in (stack * 0.5, stack * 0.86):
        m.cyl(3.0, 0.14, (x, y + 11.4, z + h), "steel", seg=18)
        m.cyl(3.0, 0.08, (x, y + 11.4, z + h + 1.1), "band_yellow", seg=18, cap=False)


@model("power", longest=7)
def power(m, n):
    """80 x 64 m: gas and steam power station with turbine hall, two boilers and chimneys, air coolers, transformers."""
    paving(m, -39, -31, 39, 31, 0.1, "gravel")
    paving(m, -21, -29, 26, 26, T, "concrete")
    paving(m, 24, -8, 40, -1, T, "asphalt")
    paving(m, 24, -30, 30, 0, T, "asphalt")
    # turbine hall with its gate at the front
    hall(m, 45, 21, 13, 1.5, -17, T, "sheet_blue", "sheet", rise=2.4, bay=6.4, vents=4)
    with m.at(24, -17, T):
        shutter(m, 0, 6.0, 7.0, "sheet_white")
        door(m, 6.2, 1.0, 2.1)
        m.box((0.12, 15, 1.6), (0.05, 0, 10.4), "team2", bevel=0)
    for i in range(6):  # air intakes along the hall
        with m.at(-17 + i * 7.2, -28.4, T):
            m.box((4.6, 1.6, 3.4), (0, 0, 2.6), "tank_white", bevel=0.05)
            for q in range(5):
                m.box((4.3, 0.12, 0.34), (0, -0.84, 1.4 + q * 0.6), "dark", bevel=0, rot=(-32, 0, 0))
    for x in (-10, 7.4):
        boiler(m, x, 9.4, T)
    m.box((26, 2.6, 0.4), (-1.3, 18.0, T + 6), "steel", bevel=0)
    # exhaust steam goes to the field of fans
    fan_deck(m, 28.4, 15.4, 0.1, 3, 4, 6.0, 9.6)
    m.cyl(1.5, 9.0, (23.0, -3.2, T + 7.0), "pipe", "y", seg=18)
    m.cyl(1.5, 7.0, (26.4, 1.2, T + 7.0), "pipe", "x", seg=18)
    m.ball(1.56, (23.0, 1.2, T + 7.0), "pipe", seg=14)
    for i in range(4):
        m.cyl(0.9, 24, (20.6 + i * 5.2, 15.4, T + 13.6), "pipe", "y", seg=12)
    # transformers between fire walls, wires to the first pylon
    for i in range(3):
        y = -24 + i * 9.4
        transformer(m, -28.4, y, 0.1, 0, 1.0)
        fire_wall(m, -28.4, y + 4.7, 0.1, 0.4, 5.6)
        m.box((7.4, 0.4, 5.6), (-28.4, y + 4.7, 2.9), "bunker", bevel=0)
        wires(m, (-28.4, y, 5.2), (-35.6, y, 9.4), 3, 2.6, 0.3)
        pipe(m, [(-25.8, y, 2.2), (-21.0, y, 2.2)], 0.3, "tank_grey")
    portal(m, -35.6, -14.6, 0.1, 27, 11.5, 9, 0)
    # water, control room
    for x, y in ((-31, 11.4), (-31, 21.8)):
        tank_v(m, x, y, 0.1, 4.2, 8.6, "tank_white")
    pipe(m, [(-26.6, 16.6, 1.2), (-19, 16.6, 1.2)], 0.24, "pipe")
    house(m, 7.4, 14, 2, 34.4, -20.4, 0.1, wall="brick_pale", bay=2.8, open=0.62, kit=3)
    with m.at(34.4, -13.4, 0.1, 90):
        door(m, 0, 1.4, 2.2, glass=True)
    truck(m, 27.2, -18, T, 90, "band_yellow", "flat", 8)
    car(m, 33, -10.4, 0.12, 8, "steam_white", True)
    for x, y, t in ((37.6, 29.4, 225), (37.6, -29.4, 135), (-37.4, 29.4, 315), (-17.6, 28.4, 315)):
        light_mast(m, x, y, 0.1, 12, t)
    wire_fence(m, [(39.4, -8.6), (39.4, -31.4), (-39.4, -31.4), (-39.4, 31.4), (39.4, 31.4), (39.4, 0)], 0.05)
    guard_house(m, 37.0, 1.4, T, 0, 6.4)


def cooling_tower(m, x, y, z, R=30, H=78):
    """Shell of thin concrete on slanted columns, open at the top, with the falling water inside."""
    foot, waist, mouth = R, R * 0.585, R * 0.64
    lift = 6.5
    with m.at(x, y, z):
        m.cyl(R * 1.06, 1.6, (0, 0, -0.2), "concrete2", seg=56)
        m.cyl(R * 1.01, 0.1, (0, 0, 0.66), "water", seg=56)
        rows = [(lift, foot * 0.965), (H * 0.24, R * 0.83), (H * 0.46, R * 0.68), (H * 0.70, waist), (H * 0.85, R * 0.595), (H, mouth)]
        m.hull([(h, r, r, r, 0) for h, r in rows], "bunker", seg=56, fine=4, axis="z", cap=False)
        m.cyl(mouth * 0.985, 0.3, (0, 0, H - 3.4), "hole", seg=48)
        m.cyl(mouth * 1.02, 1.2, (0, 0, H - 0.5), "concrete", seg=56, cap=False)
        m.cyl(foot * 0.985, 0.9, (0, 0, lift + 0.2), "concrete", seg=56, cap=False)
        m.cyl(foot * 0.86, lift, (0, 0, lift / 2 + 0.3), "dark", seg=40, cap=False)
        for i in range(44):
            a = math.tau * i / 44
            for s in (-1, 1):
                m.box((0.55, 0.55, lift + 0.9), (math.cos(a) * R * 0.985, math.sin(a) * R * 0.985, lift / 2 + 0.3), "concrete", bevel=0, rot=(s * 19, 0, math.degrees(a)))
        for i in range(60):  # ladder in its cage up the shell
            h = lift + 1 + i * (H - lift - 2) / 60
            r = next(r0 + (r1 - r0) * (h - h0) / (h1 - h0) for (h0, r0), (h1, r1) in zip(rows, rows[1:]) if h <= h1) + 0.3
            m.box((0.12, 0.9, 0.12), (r + 0.1, 0, h), "steel", bevel=0)
        m.mark("steam", (0, 0, H))
        for i in range(4):
            a = math.tau * i / 4
            m.box((0.7, 0.7, 0.7), (math.cos(a) * mouth, math.sin(a) * mouth, H + 0.4), "red_lamp", bevel=0.05)
        m.mark("beacon", (mouth, 0, H + 1))


@model("reactor", longest=10)
def reactor(m, n):
    """136 x 104 m: nuclear power station with containment dome, turbine hall, cooling tower, switchyard, offices, double fence."""
    paving(m, -67, -51, 67, 51, 0.1, "gravel")
    paving(m, -4, -44, 58, 46, T, "concrete")
    paving(m, 50, -8, 68, 2, T + 0.02, "asphalt")
    paving(m, 50, -46, 58, 46, T + 0.02, "asphalt")
    stripe(m, 54, -44, 54, 44, 0.2, T + 0.03, "line", 3, 3)
    cooling_tower(m, -35, 16, 0.1)
    # containment: thick concrete, eight buttresses, a shallow dome
    x, y = 22, 24
    with m.at(x, y, T):
        m.cyl(17.4, 3.0, (0, 0, 1.0), "bunker", seg=56)
        m.cyl(16.4, 34, (0, 0, 17), "bunker", seg=56)
        m.cyl(17.0, 1.2, (0, 0, 33.6), "concrete", seg=56)
        m.ball(16.4, (0, 0, 34), "concrete", scale=(1, 1, 0.62), seg=44, half=True)
        for h in (10, 21.5):
            m.cyl(16.7, 0.5, (0, 0, h), "concrete", seg=56)
        for i in range(8):
            a = 22.5 + 45 * i
            m.box((1.8, 2.6, 34), (math.cos(math.radians(a)) * 16.6, math.sin(math.radians(a)) * 16.6, 17), "bunker", bevel=0, rot=(0, 0, a))
        m.cyl(17.3, 0.12, (0, 0, 34.4), "steel", seg=48)
        m.cyl(17.2, 0.08, (0, 0, 35.5), "band_yellow", seg=48, cap=False)
        m.cyl(1.2, 1.0, (0, 0, 44.3), "steel", seg=16)
        with m.at(16.4, 0, 8.4):  # hatch for the large parts
            m.cyl(3.6, 1.6, (0.2, 0, 0), "steel", "x", seg=28)
            m.cyl(3.0, 1.9, (0.2, 0, 0), "band_yellow", "x", seg=28)
            m.box((3.4, 8.6, 0.4), (1.8, 0, -4.1), "steel", bevel=0)
        with m.at(0, 0, 0, 200):
            m.box((0.12, 9.0, 9.0), (16.62, 0, 26), "team2", bevel=0)
    # fuel and control buildings around the dome
    with m.at(x - 20, y + 2, T):
        m.box((13, 24, 23), (-1.6, 0, 11.5), "bunker", bevel=0)
        m.box((13.6, 24.6, 0.7), (-1.6, 0, 23.2), "concrete", bevel=0)
        m.box((12.4, 23.4, 0.1), (-1.6, 0, 23.56), "roof_gravel", bevel=0)
        roof_kit(m, 11, 21, -1.6, 0, 23.6, 5)
        for h in (4.5, 9.5, 14.5):
            for q in (-8, -3, 3, 8):
                m.box((0.1, 1.6, 1.2), (-8.14, q, h), "window", bevel=0)
    house(m, 20, 13, 5, x + 2, y + 21.6, T, wall="concrete", fh=3.8, band=True, glass="curtain", kit=8, blind="S")
    chimney(m, 3.6, 7.6, T, 1.5, 62, "tank_white", 4, "none")
    # turbine hall and the four steam pipes
    hall(m, 58, 27, 19, 20.5, -20, T, "sheet_blue", "sheet", rise=3.0, bay=7.2, vents=5)
    with m.at(49.5, -20, T):
        shutter(m, -5, 7.0, 8.4, "sheet_white")
        m.box((0.12, 19, 2.2), (0.05, 0, 15.2), "team2", bevel=0)
        door(m, 5.4, 1.2, 2.1)
    for i in range(4):
        q = 12 + i * 4.6
        pipe(m, [(q, 10.4, T + 13 + i * 0.4), (q, -3, T + 13 + i * 0.4), (q, -6.6, T + 13 + i * 0.4)], 0.72, "pipe")
        for k in (1.6, 5.4):
            m.box((0.4, 0.4, 12.6), (q, k, T + 6.3), "steel", bevel=0)
    for k in (1.6, 5.4):
        m.box((16, 0.4, 0.4), (19, k, T + 12.0), "steel", bevel=0)
    # cooling water between tower and hall
    for q in (-8, -3.6):
        pipe(m, [(-9.4, q, 1.6), (-3, q, 1.6), (-3, q - 6, 1.6), (0.4, q - 6, 1.6)], 1.25, "pipe")
    with m.at(-33, -34, 0.1):
        m.box((40, 15, 1.2), (0, 0, 0.2), "bunker", bevel=0)
        m.box((38.6, 13.6, 0.1), (0, 0, 0.80), "water", bevel=0)
        for i in range(1, 4):
            m.box((0.6, 14, 1.3), (-20 + i * 10, 0, 0.3), "concrete", bevel=0)
        m.box((38, 0.06, 0.06), (0, -7.2, 1.9), "band_yellow", bevel=0)
    with m.at(-10.4, -34, 0.1):
        m.box((5.6, 15, 6.2), (0, 0, 3.1), "brick_pale", bevel=0)
        m.box((6.2, 15.6, 0.4), (0, 0, 6.3), "concrete", bevel=0)
        for q in (-5, 0, 5):
            m.box((0.1, 2.0, 1.6), (2.82, q, 3.4), "window", bevel=0)
    # switchyard
    for i in range(3):
        q = 3 + i * 17
        transformer(m, q, -39.4, T, 90, 1.25)
        m.box((0.5, 8, 7), (q + 8.5, -39.4, T + 3.5), "bunker", bevel=0)
        wires(m, (q, -40, 6.6), (q, -48.4, 12.4), 3, 3.0, 0.4)
    portal(m, 20, -48.4, 0.1, 56, 14, 18, 90)
    # emergency power, stores of water, offices
    for i in range(2):
        with m.at(43, 14 + i * 12, T):
            m.box((9, 9, 6), (0, 0, 3), "bunker", bevel=0)
            m.box((9.5, 9.5, 0.4), (0, 0, 6.1), "concrete", bevel=0)
            m.box((3, 5, 1.8), (0, 0, 7.1), "dark", bevel=0)
            for q in (-2, 2):
                m.cyl(0.4, 3.4, (3, q, 7.8), "burnt", seg=10)
            with m.at(4.5, 0, 0):
                shutter(m, 0, 3.6, 3.8, "sheet_green", posts=False)
    tank_v(m, -9.6, 44.4, 0.1, 4.4, 10)
    house(m, 9, 24, 3, 61.4, 26, 0.1, wall="plaster_white", bay=3.0, open=0.62, kit=9)
    with m.at(65.9, 26, 0.1):
        door(m, 0, 2.0, 2.3, glass=True)
    parking(m, 61.6, -14.4, 0.1, 4, 0, seed=3, fill=0.8, ground=None)
    parking(m, 61.6, -30, 0.1, 4, 0, seed=5, fill=0.6, ground=None)
    truck(m, 55.8, 12, T, 90, "tank_grey", "tank", 10)
    truck(m, 52.4, -30, T, 270, "steam_white", "box", 9)
    for px, py, t in ((65, 49, 225), (65, -49, 135), (-65, -49, 45), (-65, 49, 315), (0, 49, 270), (-20, -24, 60)):
        mast_light(m, px, py, 0.1, 17, t)
    for d in (0, 3.0):
        a, b = 67.4 - d, 51.4 - d
        wire_fence(m, [(a, -8.6), (a, -b), (-a, -b), (-a, b), (a, b), (a, 2.6)], 0.05, 2.8, 5.5)
    guard_house(m, 61.8, 4.0, T, 0, 8.4)


@model("logistics", longest=8)
def logistics(m, n):
    """88 x 72 m: supply depot with two warehouses and loading docks, container yard with cranes, bays for raw materials."""
    slabs(m, -43.4, -35.4, 43.4, 35.4, 6, 5, T, "concrete2")
    # warehouse with docks, lorries stand with their backs to it
    hall(m, 50, 23, 9.4, -17.6, -22.6, T, "sheet_white", "sheet_dark", rise=2.2, bay=6.3, vents=6, strip=False)
    with m.at(-17.6, -11.1, T, 90):
        m.box((3.6, 48, 0.24), (1.7, 0, 5.4), "sheet_dark", bevel=0)
        m.box((0.12, 48.6, 1.4), (0.08, 0, 7.6), "team2", bevel=0)
        for i in range(8):
            q = -21 + i * 6
            m.box((0.5, 3.4, 1.2), (0.3, q, 0.6), "band_black", bevel=0)
            m.box((0.24, 3.0, 3.1), (0.1, q, 2.75), "box_orange" if i in (2, 5) else "sheet", bevel=0)
            m.box((0.05, 0.9, 0.9), (0.2, q + 2.4, 3.4), "band_yellow", bevel=0)
            with m.at(0.2, q + 2.4, 3.4):
                digits_up(m, str(i + 1), 0.55, "band_black")
            stripe(m, 1, q + 3, 13, q + 3, 0.16, 0.01, "band_yellow")
    for i, (c, load) in enumerate((("steam_white", "box"), ("box_red", "box"), (None, None), ("sheet_blue", "box"), ("olive", "tarp"), (None, None), ("steam_white", "box"), ("olive", "tarp"))):
        if c:
            truck(m, 3.4 - i * 6 + 0.0, -4.6, T, 90, "paint_red" if c == "box_red" else "navy2" if c == "sheet_blue" else c, load, 11)
    # second store, open on one side, with pallets under its roof
    with m.at(-28, 22.6, T):
        for i in range(5):
            for s in (-1, 1):
                m.box((0.4, 0.4, 7.4), (-12.4 + i * 6.2, s * 9.4, 3.7), "steel", bevel=0)
        for s in (-1, 1):
            m.box((28, 10.6, 0.2), (0, s * 5.0, 8.3), "sheet_green", bevel=0, rot=(-s * 9, 0, 0))
        m.box((28, 0.3, 7.0), (0, 10, 3.5), "sheet_green", bevel=0)
        rng = random.Random(5)
        for i in range(8):
            for k in range(4):
                if rng.random() < 0.8:
                    h = rng.choice((1.0, 1.7, 2.4))
                    m.box((2.2, 2.0, h), (-11 + i * 3.1, -6.4 + k * 4.0, h / 2 + 0.12), rng.choice(("wood", "olive", "box_grey", "tarp", "sandbag")), bevel=0.05)
    # container yard under a gantry crane
    stacks(m, 21.4, 23.4, T, 2, 6, 21, 3)
    with m.at(24, 23.4, T):
        for s in (-1, 1):
            m.box((36, 0.3, 0.06), (-2, s * 10.6, 0.03), "steel", bevel=0)
            for q in (-2.6, 2.6):
                m.box((0.7, 0.7, 13), (q, s * 10.6, 6.9), "band_yellow", bevel=0.04)
                m.cyl(0.4, 0.5, (q, s * 10.6, 0.45), "dark", "y", seg=10)
            m.box((6.4, 0.9, 0.9), (0, s * 10.6, 0.9), "band_yellow", bevel=0.04)
            m.box((5.6, 0.5, 0.5), (0, s * 10.6, 9.0), "band_yellow", bevel=0)
        for q in (-1.5, 1.5):
            m.box((0.8, 27, 1.5), (q, 0, 13.6), "band_yellow", bevel=0.04)
        m.box((4.4, 3.2, 1.6), (0, -2.4, 14.8), "tank_grey", bevel=0.06)
        m.box((1.9, 1.7, 2.1), (2.6, -5.2, 11.6), "glass", bevel=0.05)
        for a in (-1, 1):
            for b in (-1, 1):
                m.cyl(0.04, 4.6, (a * 1.0, -2.4 + b * 0.8, 10.6), "wire", seg=4)
        m.box((2.6, 6.0, 0.4), (0, -2.4, 8.2), "band_yellow", bevel=0.03)
        m.mark("beacon", (0, 0, 16.0))
    # mobile crane that turns
    with m.at(3.4, 14, T):
        m.box((8.4, 3.0, 1.0), (0, 0, 1.1), "band_yellow", bevel=0.05)
        wheels(m, (3.0, 1.0, -1.2, -3.2), 1.35, 0.62, 0.4)
        for s in (-1, 1):
            for q in (-3.6, 3.6):
                m.box((0.5, 2.0, 0.35), (q, s * 2.2, 0.9), "dark", bevel=0)
                m.cyl(0.45, 0.2, (q, s * 3.1, 0.1), "dark", seg=10)
    with m.part("crane", (3.4, 14, T + 1.7)):
        with m.at(3.4, 14, T + 1.7):
            m.cyl(1.1, 0.5, (0, 0, 0.2), "dark", seg=16)
            m.box((4.6, 2.6, 1.6), (-0.8, 0, 1.2), "band_yellow", bevel=0.08)
            m.box((1.7, 1.1, 1.8), (1.4, 1.0, 1.6), "glass", bevel=0.06)
            m.box((1.4, 2.6, 1.4), (-3.0, 0, 1.1), "dark", bevel=0.05)
            m.box((17, 0.8, 0.9), (7.4, 0, 6.6), "band_yellow", bevel=0.03, rot=(0, -36, 0))
            m.cyl(0.05, 8.6, (14.2, 0, 7.4), "wire", seg=4)
            m.box((0.5, 0.5, 0.8), (14.2, 0, 3.0), "dark", bevel=0.05)
    # bays for raw materials: this is where the trucks tip their load
    for i, (c, h) in enumerate((("rust", 3.2), ("gravel", 2.6), ("box_orange", 2.9))):
        q = -30.4 + i * 9.2
        with m.at(33.4, q, T):
            m.box((13, 0.6, 3.2), (0, -4.6, 1.6), "bunker", bevel=0)
            m.box((0.6, 9.2, 3.2), (-6.4, 0, 1.6), "bunker", bevel=0)
            for k in range(5):
                rr = 2.6 + (k * 7 % 5) * 0.32
                m.cyl(rr, h * (0.7 + (k % 3) * 0.18), (-3.4 + (k % 3) * 2.4, -1.7 + (k // 2) * 1.9, h * 0.36), "rust" if c == "box_orange" else c, seg=9, r2=0.3, smooth=False)
    m.box((13, 0.6, 3.2), (33.4, -30.4 + 23.0, T + 1.6), "bunker", bevel=0)
    with m.at(37, -1.2, T):  # weighbridge
        m.box((14, 4.0, 0.2), (-5, 0, 0.08), "steel", bevel=0.02)
        for s in (-1, 1):
            m.box((14, 0.16, 0.24), (-5, s * 2.0, 0.2), "band_yellow", bevel=0)
    house(m, 9, 7, 2, 36.6, 7.2, T, wall="brick_red", bay=2.6, open=0.6, kit=2)
    with m.at(36.6, 3.7, T, -90):
        door(m, 0, 1.2, 2.2, glass=True)
    for x, y, t in ((-4, 11, 0), (10.6, 5.4, 70), (-22, 8.6, 200)):  # fork lifts
        with m.at(x, y, T, t):
            m.box((2.2, 1.2, 0.9), (0, 0, 0.75), "box_orange", bevel=0.08)
            m.box((1.1, 1.1, 0.06), (0, 0, 2.1), "dark", bevel=0)
            for a in (-0.5, 0.5):
                for b in (-0.5, 0.5):
                    m.box((0.06, 0.06, 1.1), (a, b, 1.6), "dark", bevel=0)
            m.box((0.12, 1.0, 2.4), (1.2, 0, 1.4), "steel", bevel=0)
            m.box((1.1, 0.12, 0.06), (1.8, 0.3, 0.2), "steel", bevel=0, mirror=True)
            wheels(m, (0.7, -0.7), 0.5, 0.3, 0.2)
    for x, y in ((-42, 8), (12, -34), (42, 33.6), (-42, -34)):
        mast_light(m, x, y, T, 18, math.degrees(math.atan2(-y, -x)))
    wire_fence(m, [(43.6, -8.4), (43.6, -35.6), (-43.6, -35.6), (-43.6, 35.6), (43.6, 35.6), (43.6, 12)], T)


@model("trade", longest=7)
def trade(m, n):
    """64 x 56 m: exchange with a glass tower on a wide base, news band, square with fountain and flags."""
    slabs(m, -31, -27, 31, 27, 5, 4, T, "apron")
    base = rounded(38, 40, 6)
    glass_house(m, base, 2, -10, 0, T, 4.6, "curtain", "steam_white", first="window")
    top = T + 9.4
    with m.at(-10, 0, top):  # gardens on the roof of the base
        for px, py, w, d in ((14.4, -13, 5, 9), (14.4, 13, 5, 9), (0, 17, 20, 3), (0, -17, 20, 3)):
            m.box((w, d, 0.7), (px, py, 1.1), "concrete", bevel=0)
            m.box((w - 0.4, d - 0.4, 0.1), (px, py, 1.46), "turf", bevel=0)
            hedge(m, px - w * 0.36, py, px + w * 0.36, py, 1.5, 0.9, 0.9, int(px + py) % 7)
    tower = rounded(21, 25, 7)
    top = glass_house(m, tower, 6, -13, 0, top + 0.6, 4.1, "curtain", "steam_white", parapet_=1.4)
    with m.at(-13, 0, top):
        m.plan(rounded(13, 15, 5), 3.0, (0, 0, -1.2), "curtain_dark", bevel=0)
        m.plan(rounded(14, 16, 5.4), 0.4, (0, 0, 1.8), "steam_white", bevel=0)
        m.box((6, 6, 0.06), (0, 0, 2.24), "team2", bevel=0)
        m.cyl(0.28, 11, (-3.0, 3.6, 7.4), "steam_white", seg=8, r2=0.08)
        m.mark("beacon", (-3.0, 3.6, 13.2))
        for s in (-1, 1):
            ac(m, 1.8, s * 5.0, 2.2, 1.1)
        dish(m, 3.4, -1.0, 2.2, 1.4, 50, 30)
    # news band and entrance
    with m.at(9.4, 0, T):
        m.box((0.3, 26, 1.7), (0.1, 0, 4.9), "band_black", bevel=0)
        m.box((0.34, 25.6, 1.3), (0.12, 0, 4.9), "screen", bevel=0)
        rng = random.Random(4)
        for i in range(34):
            m.box((0.36, rng.uniform(0.2, 0.7), rng.uniform(0.3, 1.0)), (0.13, -12.4 + i * 0.75, 4.9), rng.choice(("green_lamp", "band_black", "red_lamp", "band_black")), bevel=0)
        m.box((5.0, 11, 0.36), (2.6, 0, 3.7), "steam_white", bevel=0.04)
        for s in (-1, 1):
            m.cyl(0.2, 3.6, (4.6, s * 4.8, 1.8), "chrome", seg=10)
        for q in (-2.4, 0, 2.4):
            with m.at(0.2, q, 0):
                door(m, 0, 1.9, 2.7, glass=True, canopy=False)
        for s in (-1, 1):
            m.box((0.1, 2.2, 7.2), (0.4, s * 16.2, 5.2), "team2", bevel=0)
    # square
    with m.at(21.6, 0, T):
        m.cyl(5.6, 0.6, (0, 0, 0.3), "concrete", seg=36)
        m.cyl(5.1, 0.1, (0, 0, 0.58), "water", seg=36)
        m.cyl(1.5, 1.2, (0, 0, 0.8), "concrete", seg=20, r2=1.1)
        m.cyl(2.3, 0.3, (0, 0, 1.5), "concrete", seg=24)
        m.cyl(2.1, 0.06, (0, 0, 1.64), "water", seg=24)
        m.ball(1.0, (0, 0, 2.6), "gold", seg=16)
        for i in range(8):
            a = math.tau * i / 8
            m.cyl(0.06, 1.3, (math.cos(a) * 3.6, math.sin(a) * 3.6, 1.1), "steam_white", seg=6, r2=0.02)
    for s in (-1, 1):
        for i in range(3):
            with m.at(14 + i * 6.6, s * 13.4, T):
                m.box((3.0, 3.0, 0.6), (0, 0, 0.3), "concrete", bevel=0)
                m.box((2.6, 2.6, 0.1), (0, 0, 0.6), "earth", bevel=0)
                hedge(m, -1.0, 0, 1.0, 0, 0.6, 1.3, 1.6, i + (s > 0) * 3)
        flagpole(m, 28.4, s * 6.4, T, 11)
        flagpole(m, 28.4, s * 9.2, T, 11)
        for i in range(4):
            m.box((1.8, 0.5, 0.45), (15 + i * 3.8, s * 7.6, T + 0.24), "wood", bevel=0.03)
    paving(m, 12, 19, 31.4, 26.8, T + 0.01, "asphalt")
    paving(m, 12, -26.8, 31.4, -19, T + 0.01, "asphalt")
    for x, y, c in ((16, 21, "band_yellow"), (22, 21.2, "band_yellow"), (27.4, 21, "band_black"), (18, -21, "band_black"), (25.4, -21.2, "steam_white")):
        car(m, x, y, T + 0.01, 0, c)
    for x, y, t in ((11, 25.6, 270), (11, -25.6, 90), (30, 16.4, 200), (30, -16.4, 160)):
        lamp_post(m, x, y, T, 8, t)


@model("research", longest=6)
def research(m, n):
    """64 x 56 m: institute with laboratories around a glass hall, a wind tunnel, a vacuum sphere, tanks for liquid gases."""
    paving(m, 8, -4, 32, 4, T, "concrete")
    paving(m, -31, -27, 6, 27, T - 0.02, "concrete")
    house(m, 34, 13, 3, -12, 18.4, T, wall="plaster_white", fh=3.8, band=True, glass="curtain", kit=0)
    house(m, 13, 25, 3, -23, -1.4, T, wall="plaster_white", fh=3.8, band=True, glass="curtain", kit=0)
    z = T + 11.5
    solar(m, -15, 18.4, z, 14, 4, 0)
    ac(m, 0.4, 20.6, z, 1.2)
    ac(m, 0.4, 16.4, z, 1.2)
    roof_kit(m, 10, 12, -23, 4.4, z, 6)
    with m.at(-23, -8.6, z):  # small observatory
        m.cyl(2.9, 1.8, (0, 0, 0.9), "concrete", seg=26)
        m.ball(2.9, (0, 0, 1.8), "tank_white", seg=26, half=True)
        m.box((3.2, 0.9, 0.3), (1.0, 0, 3.8), "dark", bevel=0, rot=(0, 38, 0))
    # round glass hall in the corner of the two wings
    pts = [(math.cos(math.tau * i / 28) * 8.2, math.sin(math.tau * i / 28) * 8.2) for i in range(28)]
    glass_house(m, pts, 4, -9.4, 5.4, T, 4.0, "curtain", "steam_white", roof="steam_white", parapet_=0.4)
    with m.at(-9.4, 5.4, T + 16.6):
        m.cyl(6.6, 2.6, (0, 0, 1.2), "curtain", seg=28, r2=0.6)
        m.cyl(0.7, 0.4, (0, 0, 2.6), "steam_white", seg=16)
        m.cyl(8.0, 0.05, (0, 0, 0.02), "team2", seg=28)
        m.mark("beacon", (0, 0, 3.6))
    with m.at(-1.2, 3.0, T, -12):
        m.box((4.6, 6.4, 0.3), (1.8, 0, 3.6), "steam_white", bevel=0.04)
        for s in (-1, 1):
            m.cyl(0.13, 3.5, (3.8, s * 2.7, 1.75), "chrome", seg=8)
        door(m, 0, 3.0, 2.7, glass=True, canopy=False, out=0.2)
    # wind tunnel: a closed ring of tubes that widen and narrow
    with m.at(12.6, -16.6, T):
        m.box((36, 19, 0.1), (0, 0, 0.0), "gravel", bevel=0)
        L, W, h = 14.5, 6.4, 3.9
        m.hull([(-L, 2.9, 2.9, 2.9, h), (-6, 2.9, 2.9, 2.9, h), (-1.6, 1.5, 1.5, 1.5, h), (3.0, 1.5, 1.5, 1.5, h), (L, 2.5, 2.5, 2.5, h)], "tank_white", seg=24, fine=3, loc=(0, -W, 0))
        m.hull([(-L, 2.9, 2.9, 2.9, h), (-4, 3.0, 3.0, 3.0, h), (4, 2.8, 2.8, 2.8, h), (L, 2.5, 2.5, 2.5, h)], "tank_white", seg=24, fine=2, loc=(0, W, 0))
        for s, r in ((-1, 2.9), (1, 2.5)):
            m.cyl(r, W * 2, (s * L, 0, h), "tank_white", "y", seg=24)
            for k in (-1, 1):
                m.ball(r * 1.03, (s * L, k * W, h), "tank_grey", seg=20)
        for q in (-10, -5.4, 4.4, 9.4):
            for k in (-1, 1):
                m.box((0.7, 3.0, 2.4), (q, k * W, 1.0), "concrete", bevel=0)
        for q in (-8.6, -2.4, 5.0, 10.6):
            m.cyl(3.04, 0.3, (q, W, h), "steel", "x", seg=24)
        m.cyl(3.2, 3.4, (1.0, W, h), "sheet_blue", "x", seg=24)
        m.box((3.4, 2.4, 2.2), (1.0, W + 3.4, 1.2), "box_grey", bevel=0.05)
        m.box((6.4, 5.4, 6.4), (0.7, -W, 3.2), "sheet_white", bevel=0)
        m.box((6.6, 5.6, 0.2), (0.7, -W, 6.5), "sheet_dark", bevel=0)
        m.box((4.2, 0.1, 1.4), (0.7, -W - 2.74, 3.6), "window", bevel=0)
        m.box((0.1, 3.4, 1.0), (3.96, -W, 5.2), "team2", bevel=0)
    # vacuum sphere on legs and tall tanks
    with m.at(-24.4, -20.4, T):
        m.ball(4.6, (0, 0, 6.4), "tank_white", seg=28)
        m.cyl(4.72, 0.3, (0, 0, 6.4), "steel", seg=30)
        for i in range(8):
            a = math.tau * i / 8
            m.cyl(0.22, 6.2, (math.cos(a) * 4.5, math.sin(a) * 4.5, 3.1), "steel", seg=8)
        pipe(m, [(4.2, 0, 6.4), (8.6, 0, 6.4), (8.6, 0, 1.6), (12.0, 0, 1.6)], 0.5, "pipe")
    for i in range(3):
        with m.at(-13.4 + i * 3.6, -24.4, T):
            m.cyl(1.2, 7.4, (0, 0, 4.7), "tank_white", seg=16, bevel=0.2)
            for a in range(3):
                m.box((0.2, 0.2, 1.4), (math.cos(a * 2.1) * 0.9, math.sin(a * 2.1) * 0.9, 0.7), "steel", bevel=0)
            m.box((0.05, 1.3, 1.6), (1.2, 0, 5.4), "sheet_blue", bevel=0)
    parking(m, 19.6, 26.4, 0.02, 8, 0, seed=17, fill=0.7)
    hedge(m, 8.6, 5.4, 8.6, 13, 0, 1.0, 1.1, 2)
    hedge(m, 10, 5.4, 30, 5.4, 0, 1.0, 1.1, 3)
    flagpole(m, 29, -5.4, T, 10)
    for x, y, t in ((30, 6.8, 215), (9, -5.2, 100), (-30, 26, 315), (30, 25.6, 225)):
        lamp_post(m, x, y, 0.02, 7.5, t)


@model("derrick", longest=4)
def derrick(m, n):
    """16 x 16 m: pump jack over an oil well, separator, two tanks, flare."""
    paving(m, -7.8, -7.8, 7.8, 7.8, 0.12, "gravel")
    paving(m, -5.6, -4.6, 4.6, 0.4, T, "concrete2")
    with m.at(-0.6, -2.1, T):
        m.box((9.4, 1.1, 0.35), (-0.2, 0, 0.2), "steel", bevel=0)
        for s in (-1, 1):  # Samson post
            m.box((0.24, 0.2, 6.0), (0.5, s * 0.55, 3.2), "paint_red", bevel=0, rot=(s * 7, 14, 0))
            m.box((0.24, 0.2, 6.0), (1.9, s * 0.55, 3.2), "paint_red", bevel=0, rot=(s * 7, -14, 0))
        m.box((2.6, 1.3, 0.16), (1.2, 0, 3.0), "paint_red", bevel=0)
        m.box((2.2, 1.5, 1.6), (-3.0, 0, 1.2), "paint_red", bevel=0.05)
        m.box((1.1, 1.0, 0.9), (-4.5, 0, 0.8), "dark", bevel=0.05)
        for s in (-1, 1):  # cranks with counterweights
            m.cyl(1.25, 0.24, (-2.7, s * 0.95, 2.0), "paint_red", "y", seg=18)
            m.box((1.5, 0.3, 0.8), (-2.2, s * 1.1, 2.5), "band_yellow", bevel=0.05, rot=(0, -28, 0))
            m.box((0.12, 0.12, 4.0), (-2.5, s * 0.75, 4.2), "steel", bevel=0, rot=(0, 4, 0))
    with m.part("pump", (0.6, -2.1, T + 6.2)):
        with m.at(0.6, -2.1, T + 6.2):
            m.box((7.4, 0.45, 0.6), (0.1, 0, 0.1), "paint_red", bevel=0.03)
            m.box((0.7, 0.9, 0.5), (0, 0, -0.3), "dark", bevel=0.05)
            m.prism([(3.5, 1.5), (4.2, 0.9), (4.6, 0.0), (4.5, -1.2), (4.0, -2.0), (3.6, -0.8)], 0.5, (0, 0, 0), "paint_red", bevel=0.02)
            m.box((0.5, 0.05, 1.0), (1.5, 0.24, 0.1), "team2", bevel=0)
            m.box((1.2, 0.9, 0.5), (-3.3, 0, -0.1), "dark", bevel=0.04)
    with m.at(5.0, -2.1, 0.12):  # well head
        m.cyl(0.7, 0.3, (0, 0, 0.15), "concrete", seg=14)
        m.cyl(0.06, 4.0, (0, 0, 2.8), "chrome", seg=6)
        m.cyl(0.22, 1.5, (0, 0, 0.9), "box_green", seg=10)
        m.cyl(0.34, 0.2, (0, 0, 1.2), "steel", seg=12)
        m.cyl(0.14, 1.6, (0, 0, 0.9), "box_green", "y", seg=8)
        pipe(m, [(0, 0.8, 0.9), (0, 3.4, 0.9), (0, 3.4, 0.5), (-4.0, 3.4, 0.5)], 0.11, "pipe")
    for i in range(2):
        tank_v(m, -4.9 + i * 4.2, 5.0, 0.12, 1.8, 4.6, "tank_white" if i else "tank_grey", rail=False)
    with m.at(3.6, 5.6, 0.12):  # separator
        m.cyl(0.55, 3.4, (0, 0, 1.3), "tank_white", "x", seg=14)
        for s in (-1, 1):
            m.box((0.2, 0.9, 0.9), (s * 1.0, 0, 0.45), "steel", bevel=0)
        pipe(m, [(-1.7, 0, 1.3), (-3.0, 0, 1.3)], 0.1, "band_yellow")
    m.cyl(0.13, 7.6, (6.9, 6.9, 3.9), "steel", seg=8)
    m.cyl(0.26, 0.6, (6.9, 6.9, 7.8), "burnt", seg=10)
    m.mark("flare", (6.9, 6.9, 8.2))
    m.box((1.2, 0.8, 1.7), (-6.6, 0.8, 0.95), "box_grey", bevel=0.04)
    m.mark("beacon", (0.6, -2.1, 7.4))
    wire_fence(m, [(7.6, 1.2), (7.6, 7.6), (-7.6, 7.6), (-7.6, -7.6), (7.6, -7.6), (7.6, -4.4)], 0.05, 1.9, 3.8, False)
