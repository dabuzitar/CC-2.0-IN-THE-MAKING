"""
Military buildings. Sizes follow sizeX and sizeY in game/data/buildings (one cell is 4 m).
The front, where new units come out, is +X. Marks: smoke, steam (chimneys and cooling towers), flare, light (lamps at night), beacon, flag, muzzle.
Parts that move: spinner, dish, crane, pump, turret, gun, door_l, door_r, missile.
"""

import math
from kit import model, PAINT as KIT
from architecture import *


# ---------------------------------------------------------------- places on the map
@model("oil_well", longest=3)
def oil_well(m, n):
    """Free oil source: a leaking wellhead in a black pool. Easy to see from far away."""
    m.cyl(3.7, 0.34, (0, 0, -0.10), "earth", seg=30, r2=3.2)
    m.plan(
        [
            (2.7, 0.5),
            (2.3, 1.7),
            (1.0, 2.6),
            (-0.7, 2.3),
            (-2.0, 2.5),
            (-2.7, 1.0),
            (-2.2, -0.4),
            (-2.7, -1.6),
            (-1.3, -2.5),
            (0.4, -2.2),
            (1.8, -2.6),
            (2.5, -1.2),
        ],
        0.05,
        (0, 0, 0.075),
        "oil",
        bevel=0.02,
    )
    m.box((1.7, 1.7, 0.42), (0, 0, 0.14), "slab", bevel=0.05)
    m.cyl(0.34, 0.5, (0, 0, 0.55), "rust", seg=16)
    m.cyl(0.55, 0.14, (0, 0, 0.82), "steel", seg=18)
    for i in range(8):
        m.cyl(0.05, 0.2, (math.cos(i * math.tau / 8) * 0.45, math.sin(i * math.tau / 8) * 0.45, 0.82), "dark", seg=6)
    m.cyl(0.24, 1.5, (0, 0, 1.5), "band_red", seg=14)
    m.box((0.62, 0.62, 0.5), (0, 0, 1.35), "band_red", bevel=0.06)
    m.cyl(0.13, 1.7, (0, 0, 1.75), "band_red", "y", seg=12)
    m.cyl(0.13, 1.2, (0, 0, 1.35), "steel", "x", seg=12)
    m.cyl(0.36, 0.12, (0, 0, 2.28), "steel", seg=16)
    m.cyl(0.05, 0.34, (0, 0, 2.5), "chrome", seg=8)
    for x, y, q, ax in ((0, 0.95, 1.75, "y"), (0, -0.95, 1.75, "y"), (0.70, 0, 1.35, "x"), (0, 0, 2.68, "z")):
        m.cyl(0.30, 0.05, (x, y, q), "band_yellow", ax, seg=16)
        m.cyl(0.20, 0.07, (x, y, q), "hole", ax, seg=14)
    pipe(m, [(-0.6, 0, 1.35), (-1.7, 0, 1.35), (-1.7, 0, 0.25), (-3.0, 0, 0.25)], 0.11, "rust")
    for x, y, c in ((2.5, 2.4, "box_red"), (3.0, 1.75, "box_red"), (2.35, -2.6, "box_green")):
        barrel(m, x, y, 0.02, c)
    m.cyl(0.3, 0.9, (-2.6, 2.6, 0.34), "rust", "x", seg=12)
    for i in range(12):
        a = i * math.tau / 12
        if i not in (0, 1):
            m.box((0.10, 0.10, 1.1), (math.cos(a) * 3.45, math.sin(a) * 3.45, 0.55), "band_yellow" if i % 2 else "band_black", bevel=0)
    m.box((0.06, 1.5, 0.9), (3.35, -0.9, 1.5), "band_yellow", bevel=0.02, rot=(0, 0, -15))
    m.box((0.03, 1.3, 0.7), (3.40, -0.91, 1.5), "band_black", bevel=0, rot=(0, 0, -15))
    for s in (-1, 1):
        m.cyl(0.045, 1.5, (3.35, -0.9 + s * 0.55, 0.75), "steel", seg=6)
    m.hull(
        [(0, 0.30, 0.30, 0.30, 0), (0.12, 0.30, 0.30, 0.30, 0), (0.45, 0.12, 0.12, 0.12, 0), (0.62, 0.02, 0.02, 0.02, 0)],
        "band_yellow",
        seg=12,
        fine=1,
        axis="z",
        loc=(3.45, -0.9, 1.18),
    )


@model("scaffold", longest=None)
def scaffold(m, n):
    """One 4 x 4 x 3 m frame. The game repeats it around buildings under construction."""
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.cyl(0.11, 3, (sx * 1.95, sy * 1.95, 1.5), "yellow", seg=6)
    for h in (1.5, 2.95):
        for s in (-1, 1):
            m.cyl(0.07, 3.9, (0, s * 1.95, h), "yellow", "x", seg=5)
            m.cyl(0.07, 3.9, (s * 1.95, 0, h), "yellow", "y", seg=5)
    m.box((3.8, 0.9, 0.09), (0, 1.45, 1.5), "wood", bevel=0)
    m.box((3.8, 0.9, 0.09), (0, -1.45, 2.9), "wood", bevel=0)
    m.cyl(0.06, 4.9, (0, 1.95, 1.5), "steel", "x", seg=5, rot=(0, 37, 0))
    m.cyl(0.06, 4.9, (0, -1.95, 1.5), "steel", "x", seg=5, rot=(0, -37, 0))
    m.cyl(0.06, 4.9, (1.95, 0, 1.5), "steel", "y", seg=5, rot=(37, 0, 0))
    m.cyl(0.06, 4.9, (-1.95, 0, 1.5), "steel", "y", seg=5, rot=(-37, 0, 0))


@model("control_point", longest=3)
def control_point(m, n):
    """Memorial in the middle of every city: steps, a stone column, a flag that shows who rules here."""
    for i, (r, h) in enumerate(((3.6, 0.24), (3.1, 0.24), (2.6, 0.24))):
        m.cyl(r, 0.30, (0, 0, 0.06 + i * h), "slab", seg=36, bevel=0.04)
    m.box((1.9, 1.9, 1.5), (0, 0, 1.45), "slab_tan", bevel=0.07)
    m.box((2.2, 2.2, 0.22), (0, 0, 2.25), "slab", bevel=0.05)
    m.box((2.1, 2.1, 0.25), (0, 0, 0.82), "slab", bevel=0.05)
    for a in (0, math.pi / 2, math.pi, -math.pi / 2):
        m.box((0.05, 1.2, 0.7), (math.cos(a) * 0.97, math.sin(a) * 0.97, 1.5), "gold", bevel=0.02, rot=(0, 0, math.degrees(a)))
    m.box((1.15, 1.15, 5.6), (0, 0, 5.1), "slab_tan", bevel=0.05, top=(0.66, 0.66))
    m.box((0.80, 0.80, 0.7), (0, 0, 8.2), "gold", bevel=0.03, top=(0.05, 0.05))
    m.cyl(0.06, 3.6, (0, 0, 10.0), "chrome", seg=8)
    m.ball(0.16, (0, 0, 11.8), "gold", seg=10)
    m.mark("flag", (0, 0, 11.6))
    for a in range(4):
        q = math.radians(a * 90 + 45)
        m.cyl(0.34, 0.5, (math.cos(q) * 3.0, math.sin(q) * 3.0, 0.62), "slab_dark", seg=14, r2=0.46)
        m.ball(0.44, (math.cos(q) * 3.0, math.sin(q) * 3.0, 1.0), "leaf", seg=10, scale=(1, 1, 0.75))
        m.mark("light", (math.cos(q) * 3.0, math.sin(q) * 3.0, 1.6))
