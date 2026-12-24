"""
Ground vehicles in real proportions (metres). Original designs, assembled from the parts in kit.py. Front is +X.
Parts that move: turret, gun, spinner, arm, cargo, missile. Marks: muzzle, smoke. The paints camo, camo2 and camo3 take the
colours of the army that owns the vehicle; team and team2 its bright colour, used sparingly.
"""

import math
from kit import model


# ---------------------------------------------------------------- things that hang on every vehicle
def tools(m, x, y, z, turn=0):
    """Shovel, axe and crowbar in their brackets, along X."""
    with m.at(x, y, z, turn):
        m.cyl(0.022, 1.0, (0, 0, 0.03), "wood", "x", seg=6)
        m.box((0.30, 0.19, 0.03), (0.62, 0, 0.03), "gunmetal", bevel=0)
        m.cyl(0.02, 0.85, (-0.05, 0.13, 0.03), "wood", "x", seg=6)
        m.box((0.12, 0.24, 0.04), (0.40, 0.15, 0.03), "gunmetal", bevel=0)
        m.cyl(0.016, 1.3, (0, -0.12, 0.03), "gunmetal", "x", seg=5)
        for q in (-0.35, 0.22):
            m.box((0.05, 0.36, 0.06), (q, 0.01, 0.03), "dark", bevel=0)


def jerry(m, x, y, z, n=2, turn=0, color="olive"):
    with m.at(x, y, z, turn):
        for i in range(n):
            q = (i - (n - 1) / 2) * 0.21
            m.box((0.17, 0.34, 0.46), (q, 0, 0.23), color, bevel=0.03)
            m.box((0.03, 0.24, 0.30), (q + 0.085, 0, 0.22), "olive_dark", bevel=0)
            m.box((0.03, 0.20, 0.05), (q, 0, 0.49), color, bevel=0)


def bags(m, x, y, z, L, W, seed=0):
    """Rucksacks, rolled nets and tarpaulins, tied down."""
    n = max(2, int(W / 0.5))
    for i in range(n):
        q = (i + 0.5) / n
        t = (i * 7 + seed * 3) % 5
        if t in (0, 3):
            m.cyl(0.15, L * 0.92, (x, y - W / 2 + W * q, z + 0.15), "net_green" if t else "tarp", "x", seg=8, bevel=0.03)
            for s in (-1, 1):
                m.cyl(0.158, 0.04, (x + s * L * 0.24, y - W / 2 + W * q, z + 0.15), "dark", "x", seg=8)
        else:
            m.box(
                (L * 0.74, W / n * 0.86, 0.34 if t == 1 else 0.26),
                (x, y - W / 2 + W * q, z + (0.17 if t == 1 else 0.13)),
                "tarp" if t == 2 else "olive",
                bevel=0.09,
            )
            m.box((L * 0.76, 0.05, 0.35 if t == 1 else 0.27), (x, y - W / 2 + W * q, z + (0.17 if t == 1 else 0.13)), "dark", bevel=0)


def basket(m, x, y, z, L, W, H=0.42, fill=0, color="camo2"):
    """Stowage basket of steel bars behind a turret."""
    m.box((L, W, 0.04), (x, y, z), color, bevel=0)
    for h in (0.5, 1):
        m.box((L, 0.035, 0.035), (x, y + W / 2, z + H * h), color, bevel=0)
        m.box((L, 0.035, 0.035), (x, y - W / 2, z + H * h), color, bevel=0)
        m.box((0.035, W, 0.035), (x - L / 2, y, z + H * h), color, bevel=0)
    for i in range(6):
        m.box((0.03, 0.03, H), (x - L / 2, y - W / 2 + W * i / 5, z + H / 2), color, bevel=0)
    for s in (-1, 1):
        m.box((0.03, 0.03, H), (x + L * 0.3, y + s * W / 2, z + H / 2), color, bevel=0)
    bags(m, x, y, z + 0.02, L, W * 0.94, fill)


def links(m, x, y, z, n=5, turn=0, lean=0):
    """Spare track links, bolted on as extra armour."""
    with m.at(x, y, z, turn):
        for i in range(n):
            m.box((0.17, 0.56, 0.08), ((i - (n - 1) / 2) * 0.20, 0, 0), "track", bevel=0.015, rot=(lean, 0, 0))


def rope(m, x0, x1, y, z, mirror=True, color="gunmetal"):
    m.cyl(0.028, abs(x1 - x0), ((x0 + x1) / 2, y, z), color, "x", seg=5, mirror=mirror)
    for q in (x0, x1):
        m.cyl(0.07, 0.04, (q, y, z), color, seg=8, mirror=mirror)


def optic(m, x, y, z, w=0.34, d=0.38, h=0.32, color="camo2", eyes=1):
    """Armoured sight with its lens to the front."""
    m.box((d, w, h), (x, y, z + h / 2), color, bevel=0.03)
    m.box((d * 0.5, w * 1.12, 0.04), (x + d * 0.32, y, z + h + 0.01), color, bevel=0)
    if eyes == 1:
        m.box((0.02, w * 0.70, h * 0.58), (x + d / 2 + 0.005, y, z + h * 0.5), "lens", bevel=0)
    else:
        m.cyl(h * 0.27, 0.03, (x + d / 2 + 0.005, y + w * 0.20, z + h * 0.52), "lens", "x", seg=12)
        m.cyl(h * 0.18, 0.03, (x + d / 2 + 0.005, y - w * 0.24, z + h * 0.52), "lens", "x", seg=10)


def panorama(m, x, y, z, k=1.0):
    """Commander's independent sight: a drum on a neck."""
    m.cyl(0.17 * k, 0.22 * k, (x, y, z + 0.11 * k), "camo2", seg=14)
    m.cyl(0.20 * k, 0.36 * k, (x, y, z + 0.38 * k), "camo", seg=16, bevel=0.03)
    m.box((0.03, 0.22 * k, 0.20 * k), (x + 0.195 * k, y, z + 0.40 * k), "lens", bevel=0)


def cupola(m, x, y, z, r=0.38, gun=True, shield=False):
    """Commander's hatch with a ring of periscopes and a machine gun."""
    m.cyl(r * 1.05, 0.15, (x, y, z + 0.075), "camo2", seg=20, bevel=0.02)
    m.cyl(r * 0.80, 0.08, (x, y, z + 0.19), "camo", seg=18, bevel=0.02)
    m.box((r, 0.05, 0.04), (x, y, z + 0.25), "dark", bevel=0)
    for i in range(8):
        a = math.radians(i * 45)
        m.box((0.09, 0.20, 0.11), (x + math.cos(a) * r * 0.96, y + math.sin(a) * r * 0.96, z + 0.17), "camo2", bevel=0, rot=(0, 0, i * 45))
        m.box(
            (0.02, 0.16, 0.07),
            (x + math.cos(a) * (r * 0.96 + 0.045), y + math.sin(a) * (r * 0.96 + 0.045), z + 0.175),
            "lens",
            bevel=0,
            rot=(0, 0, i * 45),
        )
    if gun:
        m.machine_gun((x + r * 0.75, y, z + 0.24), 1.15, shield)


def aerial(m, x, y, z, h=2.2):
    m.cyl(0.055, 0.16, (x, y, z + 0.08), "dark", seg=8)
    m.cyl(0.035, 0.22, (x, y, z + 0.24), "gunmetal", seg=6)
    m.cyl(0.013, h, (x, y, z + 0.3 + h / 2), "dark", seg=4)


def bricks(m, x, y, z, nx, ny, size=(0.40, 0.46, 0.11), lean=0, turn=0, mirror=False, color="camo3", step=(0.43, 0.49), rise=0):
    """Reactive armour: rows of boxes."""
    for i in range(nx):
        for k in range(ny):
            m.box(size, (x + i * step[0], y + (k - (ny - 1) / 2) * step[1], z + i * rise), color, bevel=0.025, rot=(0, lean, turn), mirror=mirror)


def flash(m, x, y, z, w=0.55, h=0.30, rot=0):
    m.box((w, 0.014, h), (x, y, z), "team", bevel=0, mirror=True, rot=(rot, 0, 0))


def roof_flash(m, x, z, w=0.8, d=0.8, y=0):
    m.box((w, d, 0.012), (x, y, z), "team", bevel=0)


# ---------------------------------------------------------------- hulls
def tank_hull(
    m, L, W, h=1.05, deck=1.42, nose=1.7, wheels=7, tw=0.62, skirt=0.62, skirt_color="camo2", rollers=3, vents="grille", kit=True, color="camo"
):
    """Lower hull, sloping front, fenders with tools and boxes, engine deck. Returns the height of the deck."""
    b = W - tw * 2 - 0.06
    m.tracks(L * 0.985, h, tw, W / 2 - tw / 2, wheels=wheels, skirt=skirt, skirt_color=skirt_color, rollers=rollers)
    m.prism(
        [(-L / 2 + 0.34, 0.44), (L / 2 - 1.05, 0.44), (L / 2 - 0.10, 0.90), (L / 2 - 0.05, 1.02), (-L / 2 + 0.02, 1.02)],
        b,
        (0, 0, 0),
        "camo2",
        bevel=0.03,
    )
    m.prism(
        [(-L / 2, h - 0.05), (L / 2 - 0.30, h - 0.05), (L / 2 - 0.08, h + 0.03), (L / 2 - nose, deck), (-L / 2 + 0.12, deck)],
        W * 0.985,
        (0, 0, 0),
        color,
        taper=0.955,
        bevel=0.03,
    )
    for s in (-1, 1):
        m.box((0.62, tw + 0.06, 0.035), (L / 2 - 0.06, s * (W / 2 - tw / 2), h - 0.02), color, bevel=0, rot=(0, 22, 0))
        m.box((0.03, tw, 0.26), (L / 2 + 0.22, s * (W / 2 - tw / 2), h - 0.24), "rubber", bevel=0)
        m.box((0.03, tw, 0.36), (-L / 2 - 0.04, s * (W / 2 - tw / 2), h - 0.22), "rubber", bevel=0)
    m.box((0.26, 0.34, 0.22), (L / 2 - 0.46, W * 0.335, h + 0.15), color, bevel=0.03, mirror=True)
    m.lamps(L / 2 - 0.32, W * 0.335, h + 0.16, 0.075, guard=True)
    for s in (-1, 1):
        m.cyl(0.09, 0.30, (L / 2 - 0.30, s * 0.62, 0.82), "gunmetal", "y", seg=8)
    m.box((0.06, b * 0.55, 0.10), (L / 2 - 0.24, 0, 0.72), "camo2", bevel=0.02)
    m.hatch((L / 2 - nose - 0.34, 0, deck + 0.005), 0.30)
    ex = -L / 2 + 1.18
    m.box((2.0, b * 0.96, 0.05), (ex, 0, deck + 0.015), "camo2", bevel=0.015)
    for s in (-1, 1):
        if vents == "grille":
            m.grille((0.95, b * 0.38, 0.05), (ex - 0.34, s * b * 0.235, deck + 0.055), n=8)
            m.grille((0.55, b * 0.38, 0.05), (ex + 0.56, s * b * 0.235, deck + 0.055), n=5)
        else:
            m.cyl(b * 0.19, 0.07, (ex - 0.30, s * b * 0.235, deck + 0.05), "camo2", seg=20)
            m.cyl(b * 0.165, 0.08, (ex - 0.30, s * b * 0.235, deck + 0.052), "hole", seg=18)
            for a in (0, 45, 90, 135):
                m.box((b * 0.33, 0.035, 0.03), (ex - 0.30, s * b * 0.235, deck + 0.10), "camo2", bevel=0, rot=(0, 0, a))
            m.grille((0.60, b * 0.40, 0.05), (ex + 0.62, s * b * 0.235, deck + 0.055), n=5)
    m.box((0.10, b * 0.92, 0.46), (-L / 2 + 0.01, 0, h - 0.26), "camo2", bevel=0.02)
    m.grille((0.05, b * 0.42, 0.30), (-L / 2 - 0.045, 0, h - 0.22), n=6, axis="y")
    m.cyl(0.11, 0.34, (-L / 2 - 0.08, b * 0.38, h - 0.10), "burnt", "x", seg=12, mirror=True)
    m.cyl(0.085, 0.02, (-L / 2 - 0.255, b * 0.38, h - 0.10), "hole", "x", seg=12, mirror=True)
    m.box((0.05, 0.22, 0.11), (-L / 2 - 0.02, W * 0.43, h + 0.13), "red_lamp", bevel=0.015, mirror=True)
    for s in (-1, 1):
        m.cyl(0.09, 0.26, (-L / 2 - 0.10, s * 0.55, 0.66), "gunmetal", "y", seg=8)
    if kit:
        rope(m, -L * 0.16, L * 0.24, W * 0.455, deck + 0.03)
        tools(m, L * 0.10, -W * 0.395, deck + 0.01)
        m.crate((1.05, 0.40, 0.27), (-L * 0.20, W * 0.395, deck + 0.13), mirror=True)
        m.crate((0.62, 0.36, 0.22), (L * 0.02, W * 0.40, deck + 0.11))
    return deck


def armour_box(m, L, W, side, z0=0, taper=0.86, color="camo"):
    """One-piece armoured body from its side view."""
    m.prism(side, W, (0, 0, z0), color, taper=taper, bevel=0.045)


def truck(m, L, W, axles, r=0.60, deck=1.22, tw=0.44, spare=True, tank=True, x_cab=0):
    """Lorry frame: rails, axles with their wheels, mudguards, fuel tank, spare wheel, rear lamps."""
    for s in (-1, 1):
        m.box((L * 0.97, 0.13, 0.26), (0, s * W * 0.17, deck - 0.24), "dark", bevel=0.02)
    for i in range(6):
        m.box((0.12, W * 0.34, 0.18), (-L * 0.44 + L * 0.88 * i / 5, 0, deck - 0.24), "dark", bevel=0)
    for x in axles:
        m.wheel(r, tw, (x, W / 2 - tw / 2, r))
        m.cyl(0.09, W - tw, (x, 0, r), "dark", "y", seg=8)
        m.ball(0.21, (x, 0, r), "dark", seg=8)
        m.prism(
            [
                (-r * 1.28, -0.10),
                (-r * 1.02, 0.24),
                (-r * 0.55, 0.36),
                (r * 0.55, 0.36),
                (r * 1.02, 0.24),
                (r * 1.28, -0.10),
                (r * 1.18, -0.12),
                (r * 0.94, 0.17),
                (r * 0.5, 0.28),
                (-r * 0.5, 0.28),
                (-r * 0.94, 0.17),
                (-r * 1.18, -0.12),
            ],
            tw * 1.12,
            (x, W / 2 - tw / 2, r * 1.72),
            "camo2",
            bevel=0,
            mirror=True,
        )
    gx = (axles[0] + axles[1]) / 2 if axles[0] - axles[1] > 2.2 else (axles[-2] + axles[-3]) / 2 if len(axles) > 3 else axles[1] - r * 2.1
    if tank:
        m.cyl(0.30, 1.0, (gx, W / 2 - 0.36, deck - 0.42), "olive", "x", seg=16, bevel=0.04)
        for q in (-0.3, 0.3):
            m.box((0.05, 0.62, 0.64), (gx + q, W / 2 - 0.36, deck - 0.42), "dark", bevel=0)
        m.box((0.75, 0.42, 0.46), (gx, -W / 2 + 0.30, deck - 0.42), "olive_dark", bevel=0.04)
        m.cyl(0.11, 0.7, (gx, -W / 2 + 0.60, deck - 0.50), "steel", "x", seg=10)
    m.box((0.10, W * 0.92, 0.16), (-L / 2 + 0.06, 0, deck - 0.42), "dark", bevel=0.02)
    m.box((0.05, 0.30, 0.12), (-L / 2 - 0.01, W * 0.37, deck - 0.42), "red_lamp", bevel=0, mirror=True)
    m.box((0.03, tw, 0.40), (-L / 2 + 0.16, W / 2 - tw / 2, deck - 0.56), "rubber", bevel=0, mirror=True)


def cab(m, x, W, H=1.75, D=1.95, base=1.12, armoured=False, color="camo", hatch=True, stack=True, dark="camo2"):
    """Driver's cab whose front is at x: windscreen in two panes, doors, mirrors, steps, grille, bumper with lamps."""
    top = base + H
    if armoured:
        m.prism(
            [(-D, 0), (-0.06, 0), (0.10, 0.42), (-0.12, H * 0.52), (-0.62, H * 0.97), (-0.78, H), (-D, H)],
            W * 0.97,
            (x, 0, base),
            color,
            taper=0.90,
            bevel=0.05,
        )
        lean = math.degrees(math.atan2(0.50, H * 0.45))
        for s in (-1, 1):
            m.box((0.05, W * 0.355, H * 0.36), (x - 0.335, s * W * 0.20, base + H * 0.745), "dark", bevel=0, rot=(0, -lean, 0))
            m.box((0.05, W * 0.315, H * 0.29), (x - 0.310, s * W * 0.20, base + H * 0.750), "glass", bevel=0, rot=(0, -lean, 0))
            m.box((0.42, 0.05, 0.32), (x - 1.12, s * W * 0.466, base + H * 0.73), "dark", bevel=0, rot=(s * 3, 0, 0))
            m.box((0.34, 0.06, 0.24), (x - 1.12, s * W * 0.468, base + H * 0.73), "glass", bevel=0, rot=(s * 3, 0, 0))
    else:
        m.prism(
            [(-D, 0), (-0.04, 0), (0.03, 0.30), (0.03, H * 0.46), (-0.17, H * 0.92), (-0.32, H), (-D, H)],
            W * 0.97,
            (x, 0, base),
            color,
            taper=0.955,
            bevel=0.07,
        )
        lean = math.degrees(math.atan2(0.20, H * 0.46))
        for s in (-1, 1):
            m.box((0.05, W * 0.415, H * 0.38), (x - 0.055, s * W * 0.222, base + H * 0.69), "dark", bevel=0, rot=(0, -lean, 0))
            m.box((0.05, W * 0.375, H * 0.32), (x - 0.035, s * W * 0.222, base + H * 0.69), "glass", bevel=0, rot=(0, -lean, 0))
            m.box((0.70, 0.04, H * 0.36), (x - 0.72, s * W * 0.479, base + H * 0.69), "dark", bevel=0, rot=(s * 1.3, 0, 0))
            m.box((0.60, 0.05, H * 0.29), (x - 0.72, s * W * 0.480, base + H * 0.69), "glass", bevel=0, rot=(s * 1.3, 0, 0))
            m.box((0.02, 0.03, H * 0.28), (x + 0.00, s * W * 0.10, base + H * 0.66), "dark", bevel=0, rot=(0, -lean, 24 * s))
        m.box((0.26, W * 0.86, 0.05), (x + 0.02, 0, top - 0.03), dark, bevel=0.01, rot=(0, 14, 0))
    for s in (-1, 1):
        for q in (-1.17, -0.27):
            m.box((0.025, 0.03, H * 0.80), (x + q, s * W * 0.487, base + H * 0.42), "dark", bevel=0)
        m.box((0.14, 0.04, 0.04), (x - 1.05, s * W * 0.495, base + H * 0.40), "dark", bevel=0)
        m.box((0.52, 0.20, 0.05), (x - 0.72, s * W * 0.47, base - 0.16), "dark", bevel=0)
        m.box((0.50, 0.18, 0.05), (x - 0.72, s * W * 0.46, base - 0.46), "dark", bevel=0)
        m.box((0.05, 0.36, 0.04), (x - 0.10, s * W * 0.55, top - 0.22), "dark", bevel=0)
        m.box((0.09, 0.21, 0.44), (x - 0.12, s * W * 0.60, top - 0.46), "dark", bevel=0.02)
        m.box((0.02, 0.17, 0.38), (x - 0.17, s * W * 0.60, top - 0.46), "chrome", bevel=0)
    m.box((0.06, W * 0.60, 0.40), (x + 0.06, 0, base + 0.27), "dark", bevel=0.02)
    for i in range(5):
        m.box((0.05, W * 0.56, 0.03), (x + 0.10, 0, base + 0.12 + i * 0.075), dark, bevel=0)
    m.box((0.30, W * 0.98, 0.30), (x + 0.11, 0, base - 0.20), "dark", bevel=0.05)
    m.box((0.05, W * 0.30, 0.16), (x + 0.28, 0, base - 0.20), "gunmetal", bevel=0.01)
    m.lamps(x + 0.27, W * 0.385, base - 0.18, 0.10)
    m.box((0.04, 0.14, 0.08), (x + 0.27, W * 0.455, base + 0.06), "band_yellow", bevel=0, mirror=True)
    for s in (-1, 1):
        m.cyl(0.07, 0.06, (x + 0.31, s * 0.42, base - 0.30), "gunmetal", "y", seg=8)
    if hatch:
        m.hatch((x - D * 0.62, W * 0.20, top), 0.30)
    if stack:
        m.cyl(0.075, H * 0.95, (x - D - 0.12, -W * 0.40, base + H * 0.62), "burnt", seg=10)
        m.cyl(0.11, H * 0.5, (x - D - 0.12, -W * 0.40, base + H * 0.55), "dark", seg=10)
        m.cyl(0.13, 0.55, (x - D - 0.14, W * 0.38, base + H * 0.55), dark, seg=12)
        m.cyl(0.16, 0.10, (x - D - 0.14, W * 0.38, base + H * 0.55 + 0.32), "dark", seg=12)


# ---------------------------------------------------------------- battle tanks
@model("tank_citadel")
def citadel(m, n, L=7.8, W=3.66):
    """Low, wide turret with flat angled armour, turbine engine, seven road wheels."""
    d = tank_hull(m, L, W, h=1.04, deck=1.40, nose=2.0, wheels=7, skirt=0.66)
    with m.part("turret", (0.1, 0, d)):
        m.cyl(1.22, 0.10, (0.1, 0, d + 0.04), "dark", seg=28)
        m.plan(
            [(2.02, 0.44), (1.10, 1.62), (-1.30, 1.66), (-2.32, 1.40), (-2.32, 0), (2.02, 0)],
            0.72,
            (0.1, 0, d + 0.09),
            "camo",
            bevel=0.05,
            top=0.92,
            mirror=True,
        )
        m.plan(
            [(2.10, 0.46), (1.14, 1.70), (-0.30, 1.72), (-0.30, 1.30), (0.9, 1.2), (1.75, 0.40)],
            0.50,
            (0.1, 0, d + 0.16),
            "camo3",
            bevel=0.04,
            mirror=True,
            top=0.97,
        )
        m.box((1.5, 0.05, 0.5), (-1.0, 1.60, d + 0.45), "camo2", bevel=0.02, mirror=True, rot=(7, 0, 0))
        m.crate((0.95, 0.22, 0.40), (-1.25, 1.70, d + 0.48), mirror=True)
        for s in (-1, 0, 1):
            m.box((1.15, 0.03, 0.03), (-1.60, s * 0.62, d + 0.825), "dark", bevel=0)
        for x in (-2.0, -1.05):
            m.box((0.03, 1.9, 0.03), (x, 0, d + 0.825), "dark", bevel=0)
        basket(m, -2.62, 0, d + 0.22, 0.78, 2.75, 0.46, 1)
        optic(m, 0.78, -0.92, d + 0.80, 0.46, 0.52, 0.30)
        panorama(m, 0.46, 0.92, d + 0.80)
        cupola(m, -0.30, -0.62, d + 0.81, 0.40, shield=True)
        m.hatch((-0.30, 0.66, d + 0.81), 0.32)
        m.machine_gun((0.22, 0.78, d + 0.85), 0.95)
        m.smoke_tubes((0.62, 1.60, d + 0.62), 4)
        aerial(m, -2.05, 1.18, d + 0.80, 2.4)
        aerial(m, -2.05, -1.18, d + 0.80, 1.7)
        m.cyl(0.02, 0.5, (-1.95, 0, d + 1.05), "dark", seg=5)
        m.box((0.10, 0.10, 0.10), (-1.95, 0, d + 1.32), "dark", bevel=0)
        roof_flash(m, -1.52, d + 0.826, 0.72, 0.95)
        flash(m, -0.75, 1.735, d + 0.46, 0.5, 0.24, 0)
        m.number("214", -1.95, 1.545, d + 0.52)
        with m.part("gun", (1.75, 0, d + 0.46)):
            m.box((0.55, 0.92, 0.54), (1.98, 0, d + 0.46), "camo2", bevel=0.06)
            m.box((0.35, 0.50, 0.40), (2.36, 0, d + 0.47), "camo2", bevel=0.08)
            m.cyl(0.045, 0.26, (2.36, 0.33, d + 0.50), "gunmetal", "x", seg=8)
            m.barrel(4.15, 0.098, (2.35, 0, d + 0.48))
            m.box((0.12, 0.10, 0.08), (6.35, 0, d + 0.62), "dark", bevel=0)


@model("tank_granit")
def granit(m, n):
    """Low round turret covered with reactive bricks, autoloader, fuel drums at the back."""
    L, W = 7.0, 3.56
    d = tank_hull(m, L, W, h=0.98, deck=1.24, nose=2.1, wheels=6, tw=0.58, skirt=0.46, vents="fans")
    bricks(m, L / 2 - 0.92, 0, 1.085, 3, 6, (0.40, 0.44, 0.10), lean=8, step=(-0.43, 0.47), rise=0.058)
    bricks(m, 1.6, W / 2 + 0.02, 0.80, 3, 1, (0.62, 0.10, 0.44), mirror=True, step=(-0.68, 1))
    m.box((1.7, 0.10, 0.035), (L / 2 - 1.95, 0, d + 0.06), "camo2", bevel=0)
    for s in (-1, 1):
        m.cyl(0.29, 1.02, (-L / 2 - 0.28, s * 0.82, 1.24), "olive", "y", seg=18, bevel=0.03)
        for q in (-0.3, 0.3):
            m.cyl(0.30, 0.04, (-L / 2 - 0.28, s * 0.82 + q, 1.24), "dark", "y", seg=18)
    m.cyl(0.11, 2.7, (-L / 2 - 0.10, 0, 0.78), "wood", "y", seg=9)
    with m.part("turret", (0.15, 0, d)):
        m.cyl(1.16, 0.10, (0.15, 0, d + 0.04), "dark", seg=26)
        m.hull(
            [
                (1.62, 0.55, 0.22, 0.10, d + 0.14, 2.6),
                (1.10, 1.24, 0.46, 0.10, d + 0.14, 2.6),
                (0.10, 1.50, 0.60, 0.10, d + 0.14, 2.6),
                (-0.85, 1.34, 0.55, 0.10, d + 0.14, 2.6),
                (-1.55, 0.92, 0.34, 0.10, d + 0.14, 2.8),
            ],
            "camo",
            seg=22,
            fine=2,
            loc=(0.15, 0, 0),
        )
        for s in (-1, 1):
            for i, (a, rr) in enumerate(((14, 1.75), (31, 1.74), (48, 1.68), (66, 1.62))):
                t = math.radians(a) * s
                m.box(
                    (0.30, 0.47, 0.40),
                    (0.15 + math.cos(t) * rr, math.sin(t) * rr * 0.98, d + 0.36),
                    "camo3",
                    bevel=0.03,
                    rot=(0, 14, math.degrees(t)),
                )
                m.box(
                    (0.02, 0.40, 0.33),
                    (0.15 + math.cos(t) * (rr + 0.155), math.sin(t) * (rr + 0.155) * 0.98, d + 0.34),
                    "camo2",
                    bevel=0,
                    rot=(0, 14, math.degrees(t)),
                )
            bricks(m, 0.55, s * 0.62, d + 0.735, 2, 1, (0.34, 0.34, 0.07), step=(-0.38, 1))
            m.crate((0.85, 0.30, 0.38), (-1.05, s * 1.36, d + 0.36))
        m.cyl(0.22, 0.95, (-1.62, 0, d + 0.52), "camo2", "y", seg=14, bevel=0.03)
        basket(m, -1.75, 0, d + 0.16, 0.46, 1.7, 0.30, 2)
        cupola(m, -0.22, -0.58, d + 0.70, 0.40)
        m.hatch((-0.12, 0.60, d + 0.69), 0.32)
        optic(m, 0.72, -0.60, d + 0.56, 0.40, 0.50, 0.34)
        for s in (-1, 1):
            m.box((0.22, 0.34, 0.30), (1.32, s * 0.52, d + 0.58), "gunmetal", bevel=0.03)
            m.box((0.02, 0.24, 0.20), (1.435, s * 0.52, d + 0.58), "red_lamp", bevel=0)
        m.smoke_tubes((0.10, 1.52, d + 0.60), 5)
        aerial(m, -1.15, 0.85, d + 0.60, 2.0)
        m.cyl(0.018, 0.55, (-1.05, -0.35, d + 0.95), "dark", seg=5)
        roof_flash(m, -0.88, d + 0.735, 0.50, 0.80)
        m.number("537", -1.05, 1.525, d + 0.36, 0.22)
        with m.part("gun", (1.45, 0, d + 0.40)):
            m.ball(0.36, (1.62, 0, d + 0.40), "camo2", seg=14, scale=(1, 1.1, 0.8))
            m.barrel(4.45, 0.096, (1.80, 0, d + 0.42))


@model("tank_ironwood")
def ironwood(m, n):
    """Arrow-shaped add-on armour in front of a square turret, large engine fans."""
    L, W = 7.5, 3.70
    d = tank_hull(m, L, W, h=1.02, deck=1.38, nose=1.9, wheels=7, skirt=0.58, vents="fans")
    m.box((1.5, W * 0.95, 0.10), (L / 2 - 1.15, 0, h_at(L, 1.02, 1.38, 1.9, 1.15) + 0.06), "camo3", bevel=0.03, rot=(0, 10.7, 0))
    m.box((2.3, 0.09, 0.55), (1.85, W / 2 + 0.06, 0.78), "camo3", bevel=0.03, mirror=True)
    with m.part("turret", (0, 0, d)):
        m.cyl(1.20, 0.10, (0, 0, d + 0.04), "dark", seg=28)
        m.plan(
            [(1.45, 0.52), (1.18, 1.34), (-1.55, 1.40), (-2.25, 1.22), (-2.25, 0), (1.45, 0)],
            0.74,
            (0, 0, d + 0.09),
            "camo",
            bevel=0.04,
            top=0.95,
            mirror=True,
        )
        for s in (-1, 1):
            m.prism([(0, 0.10), (0.95, 0.37), (0, 0.66)], 1.22, (1.32, s * 0.92, d + 0.08), "camo3", bevel=0.02, rot=(0, 0, -s * 24))
            m.box((1.9, 0.16, 0.52), (-0.35, s * 1.50, d + 0.46), "camo3", bevel=0.04, rot=(s * 5, 0, 0))
            for q in (-0.45, 0.15):
                m.box((0.03, 0.18, 0.54), (-0.35 + q, s * 1.505, d + 0.46), "dark", bevel=0, rot=(s * 5, 0, 0))
        basket(m, -2.55, 0, d + 0.20, 0.62, 2.35, 0.46, 3)
        for i in range(3):
            m.box((0.04, 1.9, 0.02), (-1.6 - i * 0.22, 0, d + 0.845), "dark", bevel=0)
        optic(m, 0.62, -0.86, d + 0.82, 0.48, 0.60, 0.34)
        panorama(m, 0.05, -0.30, d + 0.82, 1.05)
        cupola(m, -0.55, -0.70, d + 0.82, 0.38, gun=False)
        m.hatch((-0.62, 0.62, d + 0.82), 0.32)
        m.machine_gun((-0.10, 0.72, d + 0.86), 1.05)
        m.smoke_tubes((-0.85, 1.42, d + 0.72), 4)
        aerial(m, -2.0, 1.0, d + 0.82, 2.3)
        aerial(m, -2.0, -1.0, d + 0.82, 2.3)
        roof_flash(m, -1.32, d + 0.838, 0.50, 0.95)
        flash(m, -0.05, 1.60, d + 0.48, 0.42, 0.24, 0)
        m.number("33", -1.92, 1.385, d + 0.48)
        with m.part("gun", (1.45, 0, d + 0.46)):
            m.box((0.60, 0.74, 0.50), (1.70, 0, d + 0.46), "camo2", bevel=0.06)
            m.cyl(0.045, 0.3, (2.05, 0.28, d + 0.50), "gunmetal", "x", seg=8)
            m.barrel(4.6, 0.100, (2.0, 0, d + 0.47))


def h_at(L, h, deck, nose, back):
    """Height of the sloping front this far behind the nose."""
    return h + 0.03 + (deck - h - 0.03) * (back - 0.08) / (nose - 0.08)


@model("tank_civet")
def civet(m, n):
    """Light tank: small, narrow, quick; turret far back."""
    L, W = 6.2, 3.05
    d = tank_hull(m, L, W, h=0.90, deck=1.30, nose=2.1, wheels=6, tw=0.48, skirt=0.36, kit=False)
    m.box((1.2, 1.6, 0.05), (L / 2 - 1.25, 0, 1.17), "camo2", bevel=0.02, rot=(0, 11, 0))
    tools(m, 0.9, -W * 0.38, d)
    m.crate((0.9, 0.34, 0.24), (0.6, W * 0.38, d + 0.12))
    with m.part("turret", (-0.45, 0, d)):
        m.cyl(1.0, 0.10, (-0.45, 0, d + 0.04), "dark", seg=24)
        m.plan(
            [(1.45, 0.34), (0.72, 1.16), (-1.20, 1.14), (-1.65, 0.82), (-1.65, 0), (1.45, 0)],
            0.62,
            (-0.45, 0, d + 0.09),
            "camo",
            bevel=0.04,
            top=0.84,
            mirror=True,
        )
        bricks(m, 0.52, 1.02, d + 0.40, 3, 1, (0.44, 0.08, 0.36), mirror=True, step=(-0.48, 1), turn=0)
        basket(m, -2.30, 0, d + 0.16, 0.50, 1.8, 0.36, 2)
        cupola(m, -0.72, -0.44, d + 0.72, 0.34)
        m.hatch((-0.72, 0.46, d + 0.72), 0.29)
        optic(m, 0.28, 0.48, d + 0.70, 0.36, 0.40, 0.28)
        m.smoke_tubes((-0.20, 1.08, d + 0.56), 4)
        aerial(m, -1.75, 0.65, d + 0.66, 2.0)
        roof_flash(m, -1.34, d + 0.725, 0.42, 0.80)
        m.number("81", -1.35, 1.10, d + 0.38, 0.22)
        with m.part("gun", (0.80, 0, d + 0.38)):
            m.box((0.42, 0.56, 0.42), (0.98, 0, d + 0.38), "camo2", bevel=0.06)
            m.barrel(3.65, 0.082, (1.15, 0, d + 0.40), brake=True)


@model("tank_oldguard")
def oldguard(m, n):
    """Post-war tank: egg-shaped turret, five big road wheels, logs and drums."""
    L, W = 6.6, 3.35
    d = tank_hull(m, L, W, h=0.96, deck=1.22, nose=1.35, wheels=5, tw=0.58, skirt=None, rollers=0, kit=False)
    m.box((L * 0.82, 0.56, 0.03), (-0.05, W / 2 - 0.30, 0.985), "camo2", bevel=0, mirror=True)
    m.crate((1.0, 0.44, 0.26), (-1.6, W * 0.405, 1.13), mirror=True)
    m.crate((0.7, 0.42, 0.22), (0.15, W * 0.405, 1.11), "olive")
    tools(m, 0.3, -W * 0.40, 1.02)
    rope(m, -0.6, 1.7, W * 0.47, 1.03)
    links(m, L / 2 - 0.62, 0, 1.16, 6, 90, 0)
    for s in (-1, 1):
        m.cyl(0.27, 0.98, (-L / 2 - 0.24, s * 0.74, 1.20), "sheet_rust" if s > 0 else "olive", "y", seg=16, bevel=0.03)
    m.cyl(0.12, 2.9, (-L / 2 - 0.05, 0, 0.74), "wood", "y", seg=9)
    with m.part("turret", (0.25, 0, d)):
        m.cyl(1.08, 0.10, (0.25, 0, d + 0.03), "dark", seg=26)
        m.hull(
            [
                (1.42, 0.42, 0.20, 0.10, d + 0.24, 2.1),
                (0.95, 0.96, 0.46, 0.16, d + 0.24, 2.1),
                (0.10, 1.28, 0.62, 0.16, d + 0.24, 2.1),
                (-0.75, 1.12, 0.56, 0.16, d + 0.24, 2.1),
                (-1.40, 0.56, 0.30, 0.12, d + 0.24, 2.1),
            ],
            "camo",
            seg=26,
            fine=3,
            loc=(0.25, 0, 0),
        )
        cupola(m, -0.15, -0.46, d + 0.80, 0.36)
        m.hatch((-0.10, 0.48, d + 0.80), 0.30)
        m.box((0.32, 0.34, 0.32), (1.22, -0.50, d + 0.62), "gunmetal", bevel=0.05)
        m.cyl(0.13, 0.04, (1.39, -0.50, d + 0.62), "lens", "x", seg=14)
        m.cyl(0.16, 0.22, (-0.62, 0, d + 0.84), "camo2", seg=12)
        m.cyl(0.018, 1.6, (-0.2, 1.13, d + 0.56), "steel", "x", seg=5, mirror=True)
        bags(m, -1.30, 0, d + 0.36, 0.5, 1.3, 1)
        aerial(m, -0.90, 0.60, d + 0.62, 1.8)
        roof_flash(m, -0.62, d + 0.838, 0.30, 0.62)
        m.number("19", 0.35, 1.285, d + 0.32, 0.30)
        with m.part("gun", (1.45, 0, d + 0.36)):
            m.ball(0.34, (1.55, 0, d + 0.36), "camo2", seg=14)
            m.barrel(3.95, 0.088, (1.65, 0, d + 0.38), sleeve=False)
            m.cyl(0.135, 0.50, (5.05, 0, d + 0.38), "camo2", "x", seg=14, bevel=0.03)


@model("heavy_rampart")
def rampart(m, n):
    """Heaviest of the western school: thick modules, two active-defence launchers, very long gun."""
    L, W = 8.5, 4.15
    d = tank_hull(m, L, W, h=1.14, deck=1.56, nose=2.0, wheels=7, tw=0.70, skirt=0.80)
    m.box((L * 0.74, 0.14, 0.72), (-0.10, W / 2 + 0.12, 0.92), "camo3", bevel=0.05, mirror=True)
    for i in range(6):
        m.box((0.03, 0.16, 0.74), (-2.6 + i * 1.02, W / 2 + 0.125, 0.92), "dark", bevel=0, mirror=True)
    bricks(m, L / 2 - 1.05, 0, 1.30, 3, 6, (0.42, 0.54, 0.12), lean=10.5, step=(-0.45, 0.57), rise=0.085)
    with m.part("turret", (-0.1, 0, d)):
        m.cyl(1.45, 0.12, (-0.1, 0, d + 0.05), "dark", seg=30)
        m.plan(
            [(2.35, 0.50), (1.45, 1.78), (-1.80, 1.84), (-2.85, 1.52), (-2.85, 0), (2.35, 0)],
            0.88,
            (-0.1, 0, d + 0.10),
            "camo",
            bevel=0.05,
            top=0.92,
            mirror=True,
        )
        m.plan(
            [(2.62, 0.50), (1.56, 1.94), (-0.2, 1.98), (-0.2, 1.40), (1.1, 1.3), (2.1, 0.42)],
            0.62,
            (-0.1, 0, d + 0.18),
            "camo3",
            bevel=0.05,
            mirror=True,
            top=0.96,
        )
        m.box((1.7, 0.10, 0.60), (-1.45, 1.84, d + 0.52), "camo2", bevel=0.03, mirror=True, rot=(6, 0, 0))
        basket(m, -3.25, 0, d + 0.26, 0.85, 3.0, 0.55, 4)
        optic(m, 0.95, -1.05, d + 0.98, 0.55, 0.60, 0.38)
        panorama(m, 0.55, 1.02, d + 0.98, 1.25)
        cupola(m, -0.55, -0.72, d + 0.99, 0.44, shield=True)
        m.hatch((-0.55, 0.78, d + 0.99), 0.34)
        m.machine_gun((0.05, 0.92, d + 1.02), 1.1)
        m.smoke_tubes((0.65, 1.80, d + 0.84), 5)
        aerial(m, -2.6, 1.25, d + 0.98, 2.6)
        aerial(m, -2.6, -1.25, d + 0.98, 2.6)
        for s in (-1, 1):
            m.box((0.62, 0.46, 0.30), (-1.55, s * 1.42, d + 1.12), "camo2", bevel=0.05)
            m.cyl(0.12, 0.46, (-1.30, s * 1.52, d + 1.30), "gunmetal", "y", seg=10)
            for q in (-0.12, 0.12):
                m.cyl(0.085, 0.42, (-1.36 + q, s * 1.66, d + 1.30), "dark", "y", seg=10)
            m.box((0.05, 0.34, 0.30), (0.30, s * 1.62, d + 1.05), "radome", bevel=0.02, rot=(0, 0, s * 40))
        roof_flash(m, -2.05, d + 1.00, 0.80, 1.10)
        flash(m, -1.45, 1.90, d + 0.52, 0.60, 0.30, 6)
        m.number("107", -2.45, 1.66, d + 0.62, 0.30)
        with m.part("gun", (2.1, 0, d + 0.54)):
            m.box((0.70, 1.04, 0.62), (2.32, 0, d + 0.54), "camo2", bevel=0.08)
            m.box((0.45, 0.56, 0.46), (2.80, 0, d + 0.56), "camo2", bevel=0.09)
            m.cyl(0.05, 0.3, (2.80, 0.38, d + 0.58), "gunmetal", "x", seg=8)
            m.barrel(5.2, 0.122, (2.8, 0, d + 0.57), brake=True)


@model("heavy_monolith")
def monolith(m, n):
    """Assault tank with a high turret and a short gun of enormous calibre."""
    L, W = 8.4, 4.30
    d = tank_hull(m, L, W, h=1.18, deck=1.55, nose=1.75, wheels=7, tw=0.76, skirt=0.62, vents="fans")
    bricks(m, L / 2 - 0.95, 0, 1.33, 2, 7, (0.44, 0.50, 0.14), lean=13, step=(-0.48, 0.54), rise=0.11)
    bricks(m, 2.6, W / 2 + 0.08, 0.96, 6, 1, (0.78, 0.13, 0.56), mirror=True, step=(-0.86, 1))
    with m.part("turret", (-0.35, 0, d)):
        m.cyl(1.55, 0.14, (-0.35, 0, d + 0.06), "dark", seg=30)
        m.plan(
            [(1.75, 0.95), (1.25, 1.72), (-1.75, 1.76), (-2.25, 1.35), (-2.25, 0), (1.75, 0)],
            1.25,
            (-0.35, 0, d + 0.12),
            "camo",
            bevel=0.08,
            top=0.88,
            mirror=True,
        )
        for s in (-1, 1):
            bricks(m, 0.75, s * 1.76, d + 0.50, 4, 1, (0.60, 0.13, 0.44), step=(-0.66, 1))
            bricks(m, 0.75, s * 1.70, d + 0.98, 4, 1, (0.60, 0.13, 0.40), step=(-0.66, 1))
            m.box((0.14, 0.62, 0.85), (1.40, s * 1.02, d + 0.72), "camo3", bevel=0.05, rot=(0, 0, s * 38))
        cupola(m, 0.15, 0.74, d + 1.38, 0.44, shield=True)
        m.hatch((-0.35, -0.78, d + 1.38), 0.36)
        optic(m, 0.75, -0.70, d + 1.36, 0.50, 0.58, 0.38)
        basket(m, -2.85, 0, d + 0.30, 0.72, 2.7, 0.62, 2)
        m.cyl(0.26, 0.20, (-1.35, 0.4, d + 1.46), "camo2", seg=16)
        m.smoke_tubes((0.10, 1.66, d + 1.30), 6)
        aerial(m, -2.05, 1.15, d + 1.34, 2.6)
        aerial(m, -2.05, -1.15, d + 1.34, 2.0)
        links(m, -2.15, 0, d + 0.95, 5, 90)
        roof_flash(m, -1.45, d + 1.382, 0.80, 1.10, -0.3)
        m.number("900", -1.75, 1.60, d + 1.24, 0.26)
        with m.part("gun", (1.3, 0, d + 0.72)):
            m.box((0.60, 1.32, 0.92), (1.60, 0, d + 0.72), "camo2", bevel=0.12)
            m.cyl(0.46, 0.50, (2.05, 0, d + 0.74), "camo2", "x", seg=20, bevel=0.06)
            m.cyl(0.27, 2.5, (3.3, 0, d + 0.74), "camo2", "x", seg=20, r2=0.24)
            for q in (2.6, 3.3, 4.0):
                m.cyl(0.30, 0.10, (q, 0, d + 0.74), "dark", "x", seg=20)
            m.cyl(0.36, 0.72, (4.55, 0, d + 0.74), "gunmetal", "x", seg=20, bevel=0.05)
            m.cyl(0.21, 0.03, (4.92, 0, d + 0.74), "hole", "x", seg=18)
            m.box((0.95, 0.34, 0.16), (2.5, 0, d + 1.10), "camo3", bevel=0.04)
            m.mark("muzzle", (5.05, 0, d + 0.74))


@model("heavy_basalt")
def basalt(m, n):
    """Crew in the hull, a slim unmanned turret full of sensors on top."""
    L, W = 8.3, 4.05
    d = tank_hull(m, L, W, h=1.10, deck=1.52, nose=2.5, wheels=7, tw=0.66, skirt=0.74)
    bricks(m, L / 2 - 1.30, 0, 1.305, 2, 5, (0.55, 0.60, 0.11), lean=9.5, step=(-0.58, 0.64), rise=0.10)
    m.box((L * 0.42, 0.16, 0.66), (1.55, W / 2 + 0.13, 0.92), "camo3", bevel=0.05, mirror=True)
    for i in range(5):
        m.box((L * 0.34, 0.03, 0.05), (-2.3, W / 2 + 0.10, 0.55 + i * 0.13), "dark", bevel=0, mirror=True)
    m.hatch((L / 2 - 2.9, 0.72, d), 0.32)
    m.hatch((L / 2 - 2.9, -0.72, d), 0.32)
    with m.part("turret", (-0.6, 0, d)):
        m.cyl(1.30, 0.12, (-0.6, 0, d + 0.05), "dark", seg=28)
        m.plan(
            [(2.30, 0.30), (1.55, 0.98), (-1.2, 1.22), (-2.45, 1.05), (-2.45, 0), (2.30, 0)],
            0.92,
            (-0.6, 0, d + 0.10),
            "camo",
            bevel=0.05,
            top=0.80,
            mirror=True,
        )
        m.plan(
            [(2.05, 0.60), (1.25, 1.34), (-1.6, 1.46), (-1.6, 1.10), (1.0, 0.95), (1.7, 0.55)],
            0.44,
            (-0.6, 0, d + 0.12),
            "camo3",
            bevel=0.04,
            mirror=True,
            top=0.95,
        )
        for i in range(5):
            m.cyl(0.085, 0.62, (-0.15 - i * 0.26, 1.42, d + 0.24), "gunmetal", "y", seg=10, mirror=True)
        for s in (-1, 1):
            m.box((0.06, 0.40, 0.30), (0.95, s * 0.82, d + 0.66), "radome", bevel=0.02, rot=(0, -10, s * 38))
            m.box((0.40, 0.06, 0.30), (-1.5, s * 1.08, d + 0.66), "radome", bevel=0.02, rot=(s * 10, 0, 0))
        panorama(m, -0.65, 0.45, d + 1.00, 1.35)
        m.box((0.50, 0.36, 0.34), (-1.05, -0.42, d + 1.18), "camo2", bevel=0.05)
        m.machine_gun((-0.75, -0.42, d + 1.24), 1.2)
        optic(m, 0.60, -0.45, d + 0.96, 0.44, 0.52, 0.34)
        m.crate((0.7, 1.9, 0.40), (-2.85, 0, d + 0.55))
        aerial(m, -2.6, 0.75, d + 0.92, 2.3)
        m.cyl(0.03, 0.9, (-2.3, -0.60, d + 1.45), "dark", seg=5)
        m.box((0.14, 0.14, 0.14), (-2.3, -0.60, d + 1.92), "dark", bevel=0)
        roof_flash(m, -1.85, d + 1.028, 0.65, 0.95)
        m.number("46", -2.30, 1.045, d + 0.62, 0.26)
        with m.part("gun", (1.4, 0, d + 0.54)):
            m.box((0.80, 0.74, 0.56), (1.70, 0, d + 0.54), "camo2", bevel=0.08)
            m.box((0.60, 0.42, 0.40), (2.25, 0, d + 0.56), "camo", bevel=0.08)
            m.barrel(5.0, 0.115, (2.4, 0, d + 0.56))


# ---------------------------------------------------------------- carriers and scouts
def small_turret(m, x, z, gun_len=2.2, missiles=0, k=1.0, r=0.045, twin=False, num=""):
    """Two-man turret with an automatic cannon, sights and, if wanted, missile boxes at the side."""
    with m.part("turret", (x, 0, z)):
        m.cyl(0.86 * k, 0.08, (x, 0, z + 0.03), "dark", seg=22)
        m.plan(
            [(1.10 * k, 0.30 * k), (0.62 * k, 0.82 * k), (-0.82 * k, 0.86 * k), (-1.22 * k, 0.60 * k), (-1.22 * k, 0), (1.10 * k, 0)],
            0.58 * k,
            (x, 0, z + 0.07),
            "camo",
            bevel=0.035,
            top=0.80,
            mirror=True,
        )
        m.plan(
            [(1.16 * k, 0.34 * k), (0.66 * k, 0.90 * k), (-0.5 * k, 0.92 * k), (-0.5 * k, 0.6 * k), (0.5 * k, 0.55 * k)],
            0.34 * k,
            (x, 0, z + 0.09),
            "camo3",
            bevel=0.03,
            top=0.94,
            mirror=True,
        )
        t = z + 0.07 + 0.58 * k
        optic(m, x + 0.42 * k, -0.34 * k, t - 0.02, 0.30, 0.36, 0.28, eyes=2)
        panorama(m, x - 0.05, 0.34 * k, t, 0.78)
        m.hatch((x - 0.46 * k, -0.30 * k, t), 0.27)
        roof_flash(m, x - 0.78 * k, t + 0.008, 0.34 * k, 0.62 * k, 0.12)
        m.smoke_tubes((x + 0.05, 0.80 * k, z + 0.46 * k), 4)
        aerial(m, x - 0.95 * k, 0.42 * k, t - 0.04, 1.9)
        for i in range(missiles):
            cz = z + 0.30 + (i % 2) * 0.30
            cy = -0.98 * k - (i // 2) * 0.32
            m.box((1.30, 0.28, 0.28), (x - 0.05, cy, cz), "camo2", bevel=0.02)
            m.cyl(0.105, 0.03, (x + 0.61, cy, cz), "dark", "x", seg=12)
            for q in (-0.45, 0.35):
                m.box((0.05, 0.30, 0.30), (x + q, cy, cz), "dark", bevel=0)
        if num:
            m.number(num, x - 0.70 * k, 0.80 * k, z + 0.30 * k, 0.22)
        with m.part("gun", (x + 0.86 * k, 0, z + 0.34 * k)):
            gx, gz = x + 0.90 * k, z + 0.35 * k
            m.box((0.42, 0.40, 0.34), (gx, 0, gz), "camo2", bevel=0.05)
            for s in (-1, 1) if twin else (0,):
                m.cyl(r * 1.9, 0.55, (gx + 0.42, s * 0.14, gz + 0.01), "gunmetal", "x", seg=12)
                m.cyl(r, gun_len, (gx + 0.15 + gun_len / 2, s * 0.14, gz + 0.01), "gunmetal", "x", seg=10)
                m.cyl(r * 1.8, 0.24, (gx + 0.05 + gun_len, s * 0.14, gz + 0.01), "gunmetal", "x", seg=10)
                m.cyl(r * 0.8, 0.02, (gx + 0.18 + gun_len, s * 0.14, gz + 0.01), "hole", "x", seg=8)
            m.cyl(0.022, 0.7, (gx + 0.5, 0.20 if not twin else 0, gz + 0.10), "gunmetal", "x", seg=6)
            m.mark("muzzle", (gx + 0.3 + gun_len, 0, gz + 0.01))


def side_kit(m, L, W, z, y=None):
    """Stowage along the sides of a carrier."""
    y = y or W * 0.47
    m.crate((1.0, 0.28, 0.34), (-L * 0.22, y, z), mirror=True)
    bags(m, L * 0.04, y, z - 0.16, 0.95, 0.30, 1)
    jerry(m, -L * 0.40, y, z - 0.20, 2)
    rope(m, -0.2, L * 0.24, y - 0.02, z + 0.22)
    tools(m, L * 0.10, -y, z + 0.10)


@model("ifv_tracked")
def warden(m, n):
    """Tracked infantry fighting vehicle: sloped sides, add-on plates, turret with cannon and two missiles."""
    L, W = 6.6, 3.30
    m.tracks(L * 0.97, 1.0, 0.53, W / 2 - 0.27, wheels=6, skirt=0.52)
    m.prism([(-L / 2 + 0.15, 0.48), (L / 2 - 0.95, 0.48), (L / 2 - 0.1, 1.0), (-L / 2, 1.0)], W - 1.16, (0, 0, 0), "camo2", bevel=0.02)
    armour_box(
        m,
        L,
        W * 0.97,
        [(-L / 2, 0.95), (L / 2 - 0.22, 0.95), (L / 2 - 0.05, 1.08), (L / 2 - 1.95, 1.78), (-L / 2 + 0.20, 1.98), (-L / 2, 1.55)],
        taper=0.84,
    )
    m.box((1.5, 0.07, 0.52), (0.6, W * 0.475, 1.33), "camo3", mirror=True, rot=(10, 0, 0), bevel=0.02)
    m.box((1.5, 0.07, 0.52), (-0.98, W * 0.475, 1.38), "camo3", mirror=True, rot=(10, 0, 0), bevel=0.02)
    m.box((1.0, 0.07, 0.52), (-2.30, W * 0.475, 1.40), "camo3", mirror=True, rot=(10, 0, 0), bevel=0.02)
    m.lamps(L / 2 - 0.34, 1.10, 1.23, 0.075, guard=True)
    m.box((1.0, W * 0.8, 0.05), (L / 2 - 0.82, 0, 1.36), "camo2", bevel=0.01, rot=(0, 20.5, 0))
    m.grille((1.0, 0.85, 0.05), (1.35, -0.72, 1.83), 7)
    m.hatch((1.35, 0.72, 1.80), 0.29)
    m.cyl(0.09, 0.5, (1.9, -1.33, 1.62), "burnt", "x", seg=10)
    m.box((0.10, 1.7, 1.10), (-L / 2 - 0.02, 0, 1.18), "camo2", bevel=0.03)
    m.box((0.04, 0.7, 0.85), (-L / 2 - 0.09, 0.20, 1.18), "camo", bevel=0.02)
    m.box((0.05, 0.20, 0.10), (-L / 2 - 0.02, 1.30, 1.42), "red_lamp", bevel=0, mirror=True)
    m.crate((0.85, 0.42, 0.34), (-2.55, 1.02, 2.10), mirror=True)
    bags(m, -1.95, 0, 1.96, 0.7, 1.4, 2)
    links(m, L / 2 - 1.15, 0, 1.52, 4, 90, 0)
    jerry(m, -L / 2 - 0.15, -1.15, 0.95, 1, 90)
    small_turret(m, -0.25, 1.88, 2.35, missiles=2, k=1.12, num="52")


@model("ifv_wheeled")
def strider(m, n):
    """Eight-wheeled fighting vehicle with a boat-shaped nose."""
    L, W = 7.2, 2.95
    for x in (2.45, 1.10, -0.85, -2.20):
        m.wheel(0.58, 0.40, (x, W / 2 - 0.18, 0.58))
    m.box((L * 0.8, W * 0.55, 0.34), (-0.1, 0, 0.66), "dark", bevel=0.03)
    armour_box(
        m,
        L,
        W * 0.92,
        [
            (-L / 2, 0.85),
            (-L / 2 + 0.15, 0.62),
            (L / 2 - 1.15, 0.60),
            (L / 2 - 0.02, 1.14),
            (L / 2 - 0.02, 1.26),
            (L / 2 - 1.95, 1.86),
            (-L / 2 + 0.12, 2.02),
            (-L / 2, 1.75),
        ],
        taper=0.82,
    )
    for x in (2.45, 1.10, -0.85, -2.20):
        m.prism(
            [(-0.78, 0), (-0.60, 0.30), (0.60, 0.30), (0.78, 0), (0.70, 0), (0.54, 0.23), (-0.54, 0.23), (-0.70, 0)],
            0.44,
            (x, W / 2 - 0.18, 1.02),
            "camo2",
            bevel=0,
            mirror=True,
        )
    m.box((1.0, 0.05, 0.34), (0.12, W * 0.455, 1.46), "camo3", bevel=0.02, mirror=True, rot=(12, 0, 0))
    m.box((1.3, 0.05, 0.34), (-1.60, W * 0.455, 1.48), "camo3", bevel=0.02, mirror=True, rot=(12, 0, 0))
    m.box((0.62, 0.06, 0.62), (0.95, W * 0.452, 1.36), "camo2", bevel=0.02, mirror=True, rot=(12, 0, 0))
    m.lamps(L / 2 - 0.42, 1.02, 1.36, 0.075, guard=True)
    m.box((0.92, 1.7, 0.04), (L / 2 - 0.92, 0, 1.52), "camo2", bevel=0.01, rot=(0, 17, 0))
    m.hatch((1.55, 0.62, 1.86), 0.29)
    m.grille((0.85, 0.80, 0.05), (1.55, -0.62, 1.885), 6)
    m.cyl(0.10, 1.05, (0.45, -W * 0.47, 1.78), "burnt", "x", seg=12)
    m.cyl(0.15, 0.70, (0.45, -W * 0.47, 1.78), "dark", "x", seg=12)
    m.box((0.10, 1.7, 1.12), (-L / 2 - 0.02, 0, 1.36), "camo2", bevel=0.03)
    m.box((0.05, 0.18, 0.10), (-L / 2 - 0.02, 1.12, 1.60), "red_lamp", bevel=0, mirror=True)
    m.cyl(0.24, 0.16, (-L / 2 - 0.08, 0.9, 0.80), "gunmetal", "x", seg=10, mirror=True)
    m.crate((0.80, 0.36, 0.30), (-2.55, 1.0, 2.16), mirror=True)
    bags(m, -1.85, 0, 2.02, 0.65, 1.4, 4)
    jerry(m, -3.15, 0, 2.02, 3)
    rope(m, -0.5, 1.0, W * 0.40, 1.92)
    flash(m, -2.35, W * 0.462, 1.46, 0.40, 0.24, 12)
    small_turret(m, -0.35, 1.96, 2.15, missiles=0, k=1.02, num="74")


@model("apc")
def packhorse(m, n):
    """Simple carrier on six wheels, open gunner's ring with shield."""
    L, W = 6.4, 2.75
    for x in (2.05, 0.05, -1.75):
        m.wheel(0.60, 0.40, (x, W / 2 - 0.17, 0.60))
    m.box((L * 0.8, W * 0.5, 0.32), (0, 0, 0.68), "dark", bevel=0.03)
    armour_box(
        m,
        L,
        W * 0.92,
        [
            (-L / 2, 0.82),
            (L / 2 - 0.55, 0.78),
            (L / 2 - 0.02, 1.02),
            (L / 2 - 0.02, 1.34),
            (L / 2 - 0.95, 1.55),
            (L / 2 - 1.42, 2.12),
            (-L / 2 + 0.06, 2.12),
        ],
        taper=0.89,
    )
    for x in (2.05, 0.05, -1.75):
        m.prism(
            [(-0.80, 0), (-0.62, 0.30), (0.62, 0.30), (0.80, 0), (0.72, 0), (0.55, 0.23), (-0.55, 0.23), (-0.72, 0)],
            0.44,
            (x, W / 2 - 0.17, 1.04),
            "camo2",
            bevel=0,
            mirror=True,
        )
    for s in (-1, 1):
        m.box((0.05, 0.92, 0.42), (L / 2 - 1.16, s * 0.50, 1.82), "dark", bevel=0, rot=(0, -50, 0))
        m.box((0.05, 0.80, 0.32), (L / 2 - 1.14, s * 0.50, 1.83), "glass", bevel=0, rot=(0, -50, 0))
        m.box((0.62, 0.05, 0.40), (1.10, s * W * 0.438, 1.80), "dark", bevel=0, rot=(s * 5, 0, 0))
        m.box((0.50, 0.06, 0.29), (1.10, s * W * 0.440, 1.80), "glass", bevel=0, rot=(s * 5, 0, 0))
        m.box((0.78, 0.05, 1.05), (1.10, s * W * 0.447, 1.40), "camo2", bevel=0.02, rot=(s * 5, 0, 0))
        for i in range(4):
            m.box((0.34, 0.05, 0.20), (0.10 - i * 0.85, s * W * 0.438, 1.80), "glass", bevel=0, rot=(s * 5, 0, 0))
    m.box((0.06, 1.2, 0.30), (L / 2 - 0.01, 0, 1.18), "dark", bevel=0.02)
    for i in range(4):
        m.box((0.05, 1.14, 0.025), (L / 2 + 0.03, 0, 1.08 + i * 0.07), "camo2", bevel=0)
    m.lamps(L / 2 - 0.02, 1.02, 1.20, 0.09, guard=True)
    m.box((0.24, W * 0.86, 0.24), (L / 2 + 0.08, 0, 0.88), "dark", bevel=0.04)
    m.cyl(0.13, 0.5, (L / 2 + 0.20, 0, 0.92), "gunmetal", "y", seg=10)
    m.box((0.05, 1.5, 1.05), (-L / 2 + 0.0, 0, 1.45), "camo2", bevel=0.02)
    m.cyl(0.44, 0.22, (-L / 2 - 0.12, 0.35, 1.48), "rubber", "x", seg=18, bevel=0.06)
    m.cyl(0.24, 0.24, (-L / 2 - 0.12, 0.35, 1.48), "camo2", "x", seg=12)
    m.hatch((1.0, 0.58, 2.12), 0.28)
    m.hatch((-1.55, 0, 2.12), 0.34)
    bags(m, -2.55, 0, 2.12, 0.8, 1.7, 3)
    jerry(m, -0.75, 0.92, 2.12, 2)
    tools(m, -0.4, -1.02, 2.12)
    aerial(m, -2.95, 1.0, 2.08, 1.9)
    aerial(m, 1.35, -0.95, 2.08, 1.6)
    roof_flash(m, -0.80, 2.13, 0.45, 0.75, 0.15)
    m.number("68", -2.35, W * 0.44, 1.46, 0.26)
    m.cyl(0.07, 1.1, (0.1, -W * 0.44, 1.98), "burnt", "x", seg=8)
    with m.part("turret", (0.35, 0, 2.14)):
        m.cyl(0.56, 0.10, (0.35, 0, 2.18), "dark", seg=20)
        m.cyl(0.48, 0.04, (0.35, 0, 2.23), "hole", seg=18)
        for a in (-52, 52, -100, 100, 180):
            t = math.radians(a)
            m.box((0.05, 0.62, 0.44), (0.35 + math.cos(t) * 0.60, math.sin(t) * 0.60, 2.44), "camo3", bevel=0.015, rot=(0, -6, a))
        m.ball(0.14, (0.18, 0, 2.62), "tarp", seg=8)
        m.box((0.26, 0.40, 0.34), (0.16, 0, 2.38), "tarp", bevel=0.08)
        m.machine_gun((0.62, 0, 2.28), 1.25)
        m.box((0.03, 0.42, 0.36), (0.98, 0.30, 2.50), "camo3", bevel=0.01)
        m.box((0.03, 0.42, 0.36), (0.98, -0.30, 2.50), "camo3", bevel=0.01)
        m.mark("muzzle", (2.35, 0, 2.52))


@model("scout_car")
def rover(m, n):
    """Wide patrol car: flat bonnet, slanted back, gunner behind a shield."""
    L, W = 4.9, 2.25
    for x in (1.62, -1.62):
        m.wheel(0.49, 0.34, (x, W / 2 - 0.12, 0.49))
    m.box((L * 0.86, W * 0.5, 0.28), (0, 0, 0.58), "dark", bevel=0.03)
    m.prism(
        [(-L / 2, 0.74), (L / 2 - 0.10, 0.74), (L / 2, 0.86), (L / 2 - 0.02, 1.10), (0.98, 1.24), (0.52, 1.80), (-0.95, 1.84), (-L / 2, 1.22)],
        W * 0.90,
        (0, 0, 0),
        "camo",
        taper=0.93,
        bevel=0.04,
    )
    for x in (1.62, -1.62):
        m.prism(
            [(-0.70, 0), (-0.52, 0.34), (0.52, 0.34), (0.70, 0), (0.62, 0), (0.46, 0.27), (-0.46, 0.27), (-0.62, 0)],
            0.40,
            (x, W / 2 - 0.15, 0.80),
            "camo2",
            bevel=0,
            mirror=True,
        )
        m.cyl(0.50, 0.10, (x, W * 0.432, 0.56), "hole", "y", seg=20, mirror=True)
    for s in (-1, 1):
        m.box((0.04, 0.86, 0.46), (0.765, s * 0.47, 1.52), "dark", bevel=0, rot=(0, -39.5, 0))
        m.box((0.04, 0.76, 0.37), (0.785, s * 0.47, 1.525), "glass", bevel=0, rot=(0, -39.5, 0))
        for x, w in ((0.10, 0.74), (-0.72, 0.70)):
            m.box((w, 0.04, 0.84), (x, s * W * 0.452, 1.33), "camo2", bevel=0.015, rot=(s * 4, 0, 0))
            m.box((w * 0.84, 0.05, 0.32), (x, s * W * 0.440, 1.56), "glass", bevel=0, rot=(s * 4, 0, 0))
            m.box((0.13, 0.05, 0.04), (x - w * 0.30, s * W * 0.462, 1.26), "dark", bevel=0)
        m.box((0.05, 0.30, 0.03), (0.62, s * W * 0.50, 1.42), "dark", bevel=0)
        m.box((0.07, 0.16, 0.24), (0.60, s * W * 0.55, 1.48), "dark", bevel=0.02)
    m.box((0.05, 1.15, 0.28), (L / 2 + 0.0, 0, 0.97), "dark", bevel=0.01)
    for i in range(7):
        m.box((0.05, 0.05, 0.27), (L / 2 + 0.03, (i - 3) * 0.165, 0.97), "camo2", bevel=0)
    m.lamps(L / 2 - 0.02, 0.80, 0.98, 0.085)
    m.box((0.20, W * 0.92, 0.20), (L / 2 + 0.06, 0, 0.70), "dark", bevel=0.03)
    m.cyl(0.09, 0.7, (L / 2 + 0.12, 0, 0.72), "gunmetal", "y", seg=10)
    m.box((0.95, 1.35, 0.03), (1.55, 0, 1.19), "camo2", bevel=0.01, rot=(0, 5.5, 0))
    m.grille((0.42, 0.8, 0.04), (1.80, 0, 1.18), 5)
    m.cyl(0.055, 0.95, (0.92, -W * 0.45, 1.55), "dark", seg=8)
    bags(m, -1.75, 0, 1.38, 0.8, 1.5, 1)
    m.cyl(0.40, 0.22, (-L / 2 - 0.10, -0.25, 1.12), "rubber", "x", seg=18, bevel=0.05)
    m.cyl(0.22, 0.24, (-L / 2 - 0.10, -0.25, 1.12), "camo2", "x", seg=10)
    jerry(m, -L / 2 - 0.10, 0.55, 0.84, 2, 90)
    m.box((0.04, 0.14, 0.10), (-L / 2 + 0.0, 0.95, 0.95), "red_lamp", bevel=0, mirror=True)
    aerial(m, -2.1, 0.88, 1.30, 2.0)
    flash(m, -1.42, W * 0.452, 1.20, 0.30, 0.22)
    roof_flash(m, -0.72, 1.85, 0.30, 0.9)
    with m.part("turret", (-0.12, 0, 1.84)):
        m.cyl(0.50, 0.08, (-0.12, 0, 1.87), "dark", seg=20)
        m.box((0.24, 0.40, 0.34), (-0.28, 0, 2.08), "tarp", bevel=0.08)
        m.ball(0.13, (-0.28, 0, 2.34), "olive", seg=8)
        m.machine_gun((0.12, 0, 1.96), 1.1)
        m.box((0.03, 0.42, 0.44), (0.50, 0.31, 2.18), "camo3", bevel=0.01, rot=(0, -6, 12))
        m.box((0.03, 0.42, 0.44), (0.50, -0.31, 2.18), "camo3", bevel=0.01, rot=(0, -6, -12))
        for s in (-1, 1):
            m.box((0.62, 0.03, 0.36), (-0.12, s * 0.52, 2.10), "camo3", bevel=0.01)
        m.mark("muzzle", (1.65, 0, 2.20))


@model("gun_truck")
def gun_truck(m, n):
    """Civilian pickup with a heavy machine gun bolted to the bed."""
    L, W = 5.0, 1.95
    for x in (1.62, -1.45):
        m.wheel(0.42, 0.28, (x, W / 2 - 0.09, 0.42))
    m.box((L * 0.9, W * 0.5, 0.2), (0, 0, 0.50), "dark", bevel=0.02)
    m.prism(
        [(-0.48, 0.52), (L / 2 - 0.10, 0.50), (L / 2, 0.64), (L / 2 - 0.04, 0.98), (1.22, 1.10), (0.62, 1.70), (-0.40, 1.72), (-0.48, 1.10)],
        W * 0.95,
        (0, 0, 0),
        "camo",
        taper=0.90,
        bevel=0.05,
    )
    m.box((2.05, W * 0.94, 0.10), (-1.48, 0, 0.72), "camo2", bevel=0)
    m.box((2.05, 0.07, 0.46), (-1.48, W * 0.44, 0.92), "camo", bevel=0.03, mirror=True)
    m.box((0.07, W * 0.92, 0.46), (-2.49, 0, 0.92), "camo", bevel=0.03)
    for x in (1.62, -1.45):
        m.prism(
            [(-0.60, 0), (-0.44, 0.30), (0.44, 0.30), (0.60, 0), (0.53, 0), (0.39, 0.24), (-0.39, 0.24), (-0.53, 0)],
            0.10,
            (x, W * 0.485, 0.66),
            "camo2",
            bevel=0,
            mirror=True,
        )
        m.cyl(0.45, 0.06, (x, W * 0.468, 0.50), "hole", "y", seg=18, mirror=True)
    m.box((0.04, W * 0.76, 0.56), (0.945, 0, 1.40), "glass", bevel=0, rot=(0, -45, 0))
    for s in (-1, 1):
        m.box((0.66, 0.04, 0.36), (0.12, s * W * 0.446, 1.42), "glass", bevel=0, rot=(s * 5, 0, 0))
        m.box((0.02, 0.03, 0.95), (-0.28, s * W * 0.478, 1.0), "dark", bevel=0)
        m.box((0.02, 0.03, 0.60), (0.62, s * W * 0.478, 0.84), "dark", bevel=0)
        m.box((0.12, 0.04, 0.03), (-0.14, s * W * 0.485, 1.08), "chrome", bevel=0)
        m.box((0.08, 0.18, 0.13), (0.74, s * W * 0.53, 1.22), "dark", bevel=0.02)
    m.box((0.05, 0.95, 0.20), (L / 2 - 0.01, 0, 0.82), "dark", bevel=0.01)
    for i in range(3):
        m.box((0.04, 0.92, 0.025), (L / 2 + 0.02, 0, 0.76 + i * 0.06), "chrome", bevel=0)
    m.lamps(L / 2 - 0.05, 0.74, 0.82, 0.08)
    m.box((0.16, W * 0.96, 0.18), (L / 2 + 0.05, 0, 0.55), "dark", bevel=0.04)
    m.box((0.04, 0.10, 0.16), (-2.52, 0.80, 0.92), "red_lamp", bevel=0, mirror=True)
    for s in (-1, 1):
        m.cyl(0.025, 0.62, (-0.52, s * 0.78, 1.42), "dark", seg=6)
    m.cyl(0.025, 1.56, (-0.52, 0, 1.76), "dark", "y", seg=6)
    m.crate((0.42, 0.60, 0.28), (-0.82, 0.55, 0.92), "olive")
    bags(m, -0.80, -0.42, 0.78, 0.42, 0.8, 2)
    jerry(m, -2.22, 0.62, 0.77, 2, 90)
    m.box((0.80, 1.1, 0.02), (1.75, 0, 1.075), "team2", bevel=0, rot=(0, 6, 0))
    with m.part("turret", (-1.52, 0, 0.78)):
        m.cyl(0.40, 0.06, (-1.52, 0, 0.80), "dark", seg=16)
        m.cyl(0.07, 0.95, (-1.52, 0, 1.25), "gunmetal", seg=10)
        for a in (0.5, 2.6, 4.7):
            m.box(
                (0.05, 0.05, 0.62),
                (-1.52 + math.cos(a) * 0.19, math.sin(a) * 0.19, 1.02),
                "gunmetal",
                bevel=0,
                rot=(math.degrees(math.sin(a)) * -0.5, math.degrees(math.cos(a)) * 0.5, 0),
            )
        m.box((0.95, 0.16, 0.22), (-1.30, 0, 1.80), "gunmetal", bevel=0.02)
        m.cyl(0.06, 0.9, (-0.42, 0, 1.82), "gunmetal", "x", seg=10)
        m.cyl(0.034, 1.7, (0.05, 0, 1.82), "gunmetal", "x", seg=8)
        m.cyl(0.06, 0.16, (0.88, 0, 1.82), "gunmetal", "x", seg=8)
        m.box((0.30, 0.22, 0.32), (-1.28, 0.22, 1.72), "olive", bevel=0.02)
        m.box((0.04, 0.46, 0.62), (-0.88, 0.33, 1.86), "camo2", bevel=0.01, rot=(0, -8, 0))
        m.box((0.04, 0.46, 0.62), (-0.88, -0.33, 1.86), "camo2", bevel=0.01, rot=(0, -8, 0))
        for s in (-1, 1):
            m.cyl(0.02, 0.5, (-1.92, s * 0.13, 1.80), "dark", "x", seg=5)
        m.mark("muzzle", (1.05, 0, 1.82))


@model("scout_armoured")
def outrider(m, n):
    """Armoured scout: four large wheels, keel-shaped hull, sensor mast."""
    L, W = 5.5, 2.45
    for x in (1.72, -1.62):
        m.wheel(0.60, 0.40, (x, W / 2 - 0.15, 0.60))
    m.box((L * 0.75, W * 0.45, 0.30), (0, 0, 0.72), "dark", bevel=0.03)
    m.prism(
        [
            (-L / 2, 0.95),
            (-L / 2 + 0.55, 0.68),
            (L / 2 - 0.95, 0.68),
            (L / 2, 1.10),
            (L / 2 - 0.02, 1.20),
            (L / 2 - 1.55, 1.78),
            (-L / 2 + 0.50, 1.92),
            (-L / 2, 1.50),
        ],
        W * 0.90,
        (0, 0, 0),
        "camo",
        taper=0.74,
        bevel=0.04,
    )
    for s in (-1, 1):
        m.box((0.05, 0.66, 0.30), (L / 2 - 1.36, s * 0.36, 1.70), "dark", bevel=0, rot=(0, -66, 0))
        m.box((0.05, 0.56, 0.22), (L / 2 - 1.35, s * 0.36, 1.715), "glass", bevel=0, rot=(0, -66, 0))
        m.box((0.60, 0.05, 0.72), (0.55, s * W * 0.405, 1.34), "camo2", bevel=0.02, rot=(s * 15, 0, 0))
        m.box((0.36, 0.05, 0.20), (0.55, s * W * 0.392, 1.55), "glass", bevel=0, rot=(s * 15, 0, 0))
        m.prism(
            [(-0.82, 0), (-0.62, 0.32), (0.62, 0.32), (0.82, 0), (0.74, 0), (0.55, 0.25), (-0.55, 0.25), (-0.74, 0)],
            0.44,
            (1.72, s * (W / 2 - 0.15), 1.04),
            "camo2",
            bevel=0,
        )
        m.prism(
            [(-0.82, 0), (-0.62, 0.32), (0.62, 0.32), (0.82, 0), (0.74, 0), (0.55, 0.25), (-0.55, 0.25), (-0.74, 0)],
            0.44,
            (-1.62, s * (W / 2 - 0.15), 1.04),
            "camo2",
            bevel=0,
        )
    m.lamps(L / 2 - 0.32, 0.86, 1.28, 0.075, guard=True)
    m.grille((0.75, 0.95, 0.05), (-1.75, 0, 1.925), 6)
    m.crate((0.70, 0.34, 0.28), (-0.55, W * 0.435, 1.30), mirror=True)
    m.cyl(0.06, 1.1, (-1.4, W * 0.37, 1.70), "burnt", "x", seg=8)
    m.box((0.06, 0.9, 0.7), (-L / 2 + 0.06, 0, 1.24), "camo2", bevel=0.02)
    m.cyl(0.36, 0.20, (-L / 2 - 0.06, 0, 1.24), "rubber", "x", seg=16, bevel=0.05)
    jerry(m, -2.35, 0.62, 1.62, 1)
    rope(m, -0.2, 0.9, W * 0.36, 1.80)
    m.cyl(0.035, 1.05, (-2.05, -0.45, 2.4), "gunmetal", seg=8)
    m.box((0.26, 0.44, 0.28), (-2.02, -0.45, 3.02), "camo2", bevel=0.03)
    m.cyl(0.085, 0.03, (-1.88, -0.36, 3.04), "lens", "x", seg=12)
    m.cyl(0.06, 0.03, (-1.88, -0.56, 3.04), "lens", "x", seg=10)
    small_turret(m, -0.25, 1.84, 1.95, k=0.90, num="21")


# ---------------------------------------------------------------- builders, haulers, special vehicles
@model("builder")
def builder(m, n):
    """Armoured bulldozer with a crane at the back."""
    W = 3.35
    m.tracks(4.9, 1.15, 0.58, W / 2 - 0.29, wheels=6, x=-0.45, rollers=2)
    m.box((4.7, 2.15, 0.62), (-0.45, 0, 0.92), "dark", bevel=0.05)
    m.box((2.35, 1.65, 1.02), (0.88, 0, 1.72), "yellow", bevel=0.07)
    m.box((0.08, 1.38, 0.78), (2.07, 0, 1.70), "dark", bevel=0.01)
    for i in range(6):
        m.box((0.06, 1.34, 0.04), (2.12, 0, 1.38 + i * 0.13), "yellow", bevel=0)
    for s in (-1, 1):
        m.box((1.2, 0.05, 0.60), (1.0, s * 0.84, 1.68), "dark", bevel=0)
        for i in range(6):
            m.box((0.05, 0.06, 0.56), (0.50 + i * 0.20, s * 0.85, 1.68), "yellow", bevel=0)
        m.cyl(0.07, 1.0, (0.55, s * 0.55, 2.55), "burnt", seg=10) if s > 0 else m.cyl(0.15, 0.42, (0.62, -0.5, 2.40), "dark", seg=14)
        m.box((3.6, 0.56, 0.05), (-0.55, s * (W / 2 - 0.29), 1.21), "yellow", bevel=0)
        m.crate((0.8, 0.42, 0.34), (-1.9, s * (W / 2 - 0.30), 1.41), "yellow")
    m.box((1.62, 1.72, 0.95), (-0.98, 0, 1.70), "yellow", bevel=0.05)
    m.box((1.50, 1.62, 0.95), (-1.0, 0, 2.55), "dark", bevel=0.04, top=(0.94, 0.94))
    m.box((0.05, 1.36, 0.70), (-0.265, 0, 2.55), "glass", bevel=0)
    m.box((1.1, 0.05, 0.66), (-1.0, 0.80, 2.55), "glass", bevel=0, mirror=True)
    m.box((0.05, 1.3, 0.62), (-1.74, 0, 2.55), "glass", bevel=0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.box((0.09, 0.09, 1.0), (-1.0 + sx * 0.72, sy * 0.77, 2.55), "yellow", bevel=0)
    m.box((1.75, 1.82, 0.10), (-1.0, 0, 3.07), "yellow", bevel=0.03)
    m.box((0.8, 0.9, 0.02), (-1.0, 0, 3.13), "team", bevel=0)
    m.cyl(0.09, 0.18, (-1.55, 0.62, 3.21), "hazard", seg=10)
    for s in (-1, 1):
        m.box((0.10, 0.24, 0.16), (-0.20, s * 0.65, 3.02), "lamp", bevel=0.02)
    # curved blade, push arms, rams, ripper
    m.prism(
        [
            (0.02, 0.12),
            (0.10, 0.02),
            (0.24, 0.06),
            (0.06, 0.42),
            (0.02, 0.82),
            (0.12, 1.18),
            (0.34, 1.42),
            (0.24, 1.46),
            (-0.02, 1.24),
            (-0.10, 0.82),
        ],
        W * 1.10,
        (2.72, 0, 0.04),
        "gunmetal",
        bevel=0.01,
    )
    m.box((0.06, W * 1.10, 0.16), (2.92, 0, 0.13), "steel", bevel=0)
    for i in range(11):
        m.box((0.05, 0.30, 0.16), (2.70, (i - 5) * 0.33, 1.18), "band_yellow" if i % 2 else "band_black", bevel=0)
    for s in (-1, 1):
        m.box((2.7, 0.17, 0.28), (1.35, s * (W / 2 + 0.10), 0.66), "yellow", bevel=0.03, rot=(0, 4, 0))
        m.cyl(0.085, 1.0, (1.95, s * 0.62, 1.42), "yellow", "x", seg=10, rot=(0, 26, 0))
        m.cyl(0.05, 0.8, (2.42, s * 0.62, 1.14), "chrome", "x", seg=8, rot=(0, 26, 0))
    with m.part("turret", (-2.45, 0, 1.4)):
        m.cyl(0.52, 0.55, (-2.45, 0, 1.50), "yellow", seg=18, bevel=0.03)
        m.cyl(0.60, 0.10, (-2.45, 0, 1.24), "dark", seg=18)
        with m.part("arm", (-2.45, 0, 1.85)):
            m.box((0.5, 0.42, 0.5), (-2.45, 0, 1.95), "yellow", bevel=0.04)
            m.box((3.4, 0.24, 0.30), (-0.90, 0, 3.35), "yellow", bevel=0.03, rot=(0, -4, 0))
            m.box((0.30, 0.26, 1.5), (-2.48, 0, 2.70), "yellow", bevel=0.03)
            m.box((2.2, 0.17, 0.20), (1.6, 0, 3.52), "dark", bevel=0.02, rot=(0, -4, 0))
            m.cyl(0.07, 1.7, (-1.9, 0, 2.75), "chrome", "x", seg=8, rot=(0, -48, 0))
            m.cyl(0.022, 1.5, (2.62, 0, 2.85), "wire", seg=5)
            m.box((0.22, 0.20, 0.28), (2.62, 0, 2.02), "band_yellow", bevel=0.04)
            m.cyl(0.05, 0.20, (2.62, 0, 1.82), "gunmetal", seg=8)


@model("hauler")
def hauler(m, n):
    """Army lorry with drop sides."""
    L, W = 7.0, 2.5
    truck(m, L, W, (2.35, -1.15, -2.45), r=0.58, deck=1.15)
    cab(m, L / 2, W, 1.72, 1.85, 1.10)
    m.box((4.55, W, 0.12), (-1.18, 0, 1.24), "camo2", bevel=0.01)
    for s in (-1, 1):
        m.box((4.5, 0.06, 0.66), (-1.18, s * W * 0.49, 1.63), "camo", bevel=0.015)
        for i in range(5):
            m.box((0.10, 0.10, 0.78), (-3.38 + i * 1.10, s * W * 0.505, 1.62), "camo2", bevel=0)
        for k in range(3):
            m.box((4.45, 0.02, 0.03), (-1.18, s * W * 0.505, 1.42 + k * 0.21), "camo2", bevel=0)
        if s > 0:
            flash(m, -1.75, W * 0.508, 1.64, 0.55, 0.30)
    m.box((0.06, W * 0.96, 0.66), (-3.42, 0, 1.63), "camo", bevel=0.015)
    m.box((0.08, W * 0.96, 1.15), (1.05, 0, 1.86), "camo2", bevel=0.02)
    m.cyl(0.45, 0.24, (1.28, 0.30, 1.90), "rubber", "x", seg=18, bevel=0.05)
    with m.part("cargo", (-1.2, 0, 1.3)):
        for x, y, z, c in (
            (-2.75, 0.55, 1.70, "wood"),
            (-2.75, -0.55, 1.70, "olive"),
            (-1.65, 0.55, 1.70, "olive"),
            (-1.65, -0.55, 1.70, "wood"),
            (-0.50, 0.55, 1.70, "box_red"),
            (-0.50, -0.55, 1.70, "wood"),
            (-2.2, 0, 2.52, "olive"),
            (0.35, 0, 1.70, "olive"),
        ):
            m.crate((0.98, 0.98, 0.80), (x, y, z), c)


@model("hauler_heavy")
def hauler_heavy(m, n):
    """Mining lorry: giant wheels, V-shaped body, cab at the side."""
    W = 3.4
    for x in (2.55, -0.95, -2.75):
        m.wheel(0.88, 0.62, (x, W / 2 - 0.30, 0.88), hub="yellow")
    for x in (2.55, -0.95, -2.75):
        m.cyl(0.13, W - 0.6, (x, 0, 0.88), "dark", "y", seg=10)
    for s in (-1, 1):
        m.box((7.0, 0.22, 0.42), (-0.1, s * 0.52, 1.30), "dark", bevel=0.03)
    m.box((1.9, W * 0.92, 0.16), (2.75, 0, 1.92), "yellow", bevel=0.03)
    m.box((1.6, 1.2, 1.0), (2.9, -0.72, 1.45), "yellow", bevel=0.06)
    m.box((0.08, 2.0, 0.92), (3.75, 0, 1.38), "dark", bevel=0.02)
    for i in range(6):
        m.box((0.05, 1.95, 0.04), (3.80, 0, 1.02 + i * 0.15), "yellow", bevel=0)
    m.box((0.26, W * 0.96, 0.34), (3.82, 0, 0.82), "yellow", bevel=0.05)
    m.lamps(3.90, 1.30, 1.10, 0.11)
    m.box((1.45, 1.35, 1.35), (2.75, 0.82, 2.66), "yellow", bevel=0.05)
    m.box((0.05, 1.15, 0.72), (3.49, 0.82, 2.82), "glass", bevel=0)
    m.box((1.05, 0.05, 0.66), (2.78, 1.50, 2.82), "glass", bevel=0)
    m.box((1.05, 0.05, 0.66), (2.78, 0.14, 2.82), "glass", bevel=0)
    for i in range(3):
        m.box((0.04, 0.04, 0.9), (2.0 + i * 0.85, -W * 0.45, 2.44), "yellow", bevel=0)
    m.box((1.8, 0.04, 0.04), (2.85, -W * 0.45, 2.88), "yellow", bevel=0)
    m.cyl(0.32, 0.55, (2.55, -0.75, 2.25), "dark", seg=16)
    m.cyl(0.08, 1.1, (2.0, -0.40, 2.55), "burnt", seg=10)
    m.box((0.9, 0.20, 0.06), (3.45, -1.15, 1.70), "dark", bevel=0, rot=(0, 48, 0))
    m.prism(
        [(-3.95, 0.55), (-3.0, 0.18), (1.25, 0), (1.70, 0.95), (3.35, 1.58), (3.35, 1.70), (1.55, 1.55), (-4.15, 1.42)],
        W * 0.98,
        (0, 0, 1.68),
        "yellow",
        bevel=0.03,
        taper=1.0,
    )
    for i in range(5):
        m.box((0.14, 0.12, 1.30), (-3.4 + i * 1.02, W * 0.497, 2.42), "yellow", bevel=0.02, mirror=True, rot=(0, 5, 0))
    m.box((4.9, W * 0.84, 0.10), (-1.30, 0, 3.12), "hole", bevel=0, rot=(0, 1.2, 0))
    flash(m, -1.95, W * 0.492, 2.62, 0.80, 0.42)
    for s in (-1, 1):
        m.cyl(0.09, 1.1, (0.6, s * 0.55, 1.50), "chrome", seg=8, rot=(0, -24, 0))
    with m.part("cargo", (-1.3, 0, 3.05)):
        m.hull(
            [
                (1.45, 1.1, 0.20, 0.1, 3.10, 2.2),
                (0.4, 1.30, 0.72, 0.1, 3.10, 2.2),
                (-1.4, 1.34, 0.84, 0.1, 3.10, 2.2),
                (-3.0, 1.26, 0.62, 0.1, 3.10, 2.2),
                (-3.9, 0.95, 0.15, 0.1, 3.10, 2.2),
            ],
            "rock",
            seg=16,
            fine=2,
        )
        for i in range(8):
            m.ball(0.30 + 0.08 * (i % 3), (-3.2 + i * 0.52, ((i * 5) % 7 - 3) * 0.27, 3.62 + 0.10 * (i % 2)), "rock", seg=7, scale=(1, 0.9, 0.7))


@model("hauler_light")
def hauler_light(m, n):
    """Small two-axle lorry with a canvas-strapped load."""
    L, W = 5.4, 2.05
    truck(m, L, W, (1.75, -1.55), r=0.46, deck=0.92, tw=0.32, tank=False)
    cab(m, L / 2, W, 1.52, 1.60, 0.84, hatch=False, stack=False)
    m.box((3.45, W, 0.10), (-0.94, 0, 1.0), "camo2", bevel=0.01)
    for s in (-1, 1):
        m.box((3.4, 0.05, 0.38), (-0.94, s * W * 0.49, 1.24), "camo", bevel=0.01)
        for i in range(5):
            m.box((0.07, 0.08, 0.46), (-2.58 + i * 0.82, s * W * 0.505, 1.23), "camo2", bevel=0)
    m.box((0.05, W * 0.96, 0.38), (-2.64, 0, 1.24), "camo", bevel=0.01)
    m.box((0.06, W * 0.92, 0.85), (0.78, 0, 1.45), "camo2", bevel=0.01)
    flash(m, -1.0, W * 0.506, 1.25, 0.50, 0.22)
    m.cyl(0.20, 0.9, (0.2, -W / 2 + 0.30, 0.60), "olive", "x", seg=12)
    with m.part("cargo", (-0.95, 0, 1.06)):
        for x, y, z, c in (
            (-2.05, 0.45, 1.44, "wood"),
            (-2.05, -0.45, 1.44, "olive"),
            (-1.10, 0.45, 1.44, "olive"),
            (-1.10, -0.45, 1.44, "wood"),
            (-0.12, 0, 1.44, "box_red"),
            (-1.55, 0, 2.12, "olive"),
        ):
            m.crate((0.84, 0.84, 0.68), (x, y, z), c)


@model("ew_truck")
def ew_truck(m, n):
    """Electronic warfare: a cabin full of transmitters, a forest of antennas, a turning array."""
    L, W = 7.0, 2.5
    truck(m, L, W, (2.35, -1.05, -2.35), r=0.58, deck=1.15)
    cab(m, L / 2, W, 1.72, 1.85, 1.10)
    m.box((4.3, W, 1.95), (-1.25, 0, 2.25), "camo", bevel=0.05)
    m.box((4.34, W + 0.04, 0.10), (-1.25, 0, 1.36), "camo2", bevel=0)
    for s in (-1, 1):
        m.box((0.85, 0.05, 1.45), (-2.55, s * W * 0.502, 2.15), "camo2", bevel=0.015)
        m.box((0.10, 0.06, 0.05), (-2.25, s * W * 0.512, 2.10), "dark", bevel=0)
        for i in range(3):
            m.box((0.55, 0.05, 0.36), (-1.40 + i * 0.75, s * W * 0.502, 2.72), "dark", bevel=0)
        for i in range(3):
            for k in range(4):
                m.box((0.52, 0.06, 0.03), (-1.40 + i * 0.75, s * W * 0.505, 2.60 + k * 0.08), "camo", bevel=0)
        if s > 0:
            flash(m, -0.30, W * 0.507, 2.05, 0.55, 0.30)
    m.box((0.05, 1.0, 1.5), (-3.41, 0, 2.15), "camo2", bevel=0.02)
    m.box((0.6, 1.0, 0.05), (-3.65, 0, 1.12), "dark", bevel=0, rot=(0, -30, 0))
    for i in range(3):
        m.box((0.62, 0.52, 0.30), (-2.85 + i * 0.78, -0.82, 3.36), "box_grey", bevel=0.03)
    for i in range(3):
        m.cyl(0.20, 0.04, (-2.85 + i * 0.78, -0.82, 3.52), "dark", seg=12)
    for x, y, h in ((0.65, 0.95, 2.6), (0.65, -0.95, 2.2), (-3.15, 0.95, 2.6), (-3.15, -0.45, 1.6)):
        aerial(m, x, y, 3.22, h)
    for x, y in ((0.15, 0.55), (0.15, -0.35)):
        m.cyl(0.05, 0.75, (x, y, 3.55), "steel", seg=8)
        m.cyl(0.26, 0.20, (x, y, 3.95), "radome", seg=16, bevel=0.04)
    m.cyl(0.13, 0.9, (-1.35, 0.45, 3.62), "steel", seg=12)
    for q in (0.55, -3.2):
        m.cyl(0.05, 0.95, (q, W * 0.46, 0.62), "steel", seg=8, mirror=True)
    with m.part("spinner", (-1.35, 0.45, 4.05)):
        m.box((0.34, 0.5, 0.34), (-1.35, 0.45, 4.20), "camo2", bevel=0.04)
        m.box((0.16, 2.5, 1.0), (-1.25, 0.45, 4.80), "camo", bevel=0.03)
        m.box((0.03, 2.4, 0.9), (-1.155, 0.45, 4.80), "dark", bevel=0)
        for i in range(9):
            for k in range(3):
                m.box((0.10, 0.16, 0.20), (-1.10, 0.45 - 1.06 + i * 0.265, 4.50 + k * 0.30), "radome_light", bevel=0.01)


@model("convoy_truck")
def convoy_truck(m, n):
    """Civilian road train with a sea container: the trade that is worth protecting or attacking."""
    W = 2.4
    x = 4.6
    for q in (3.65, 0.75):
        m.wheel(0.50, 0.32 if q > 3 else 0.56, (q, W / 2 - (0.18 if q > 3 else 0.28), 0.50), hub="chrome")
    for q in (-2.6, -3.75, -4.9):
        m.wheel(0.50, 0.56, (q, W / 2 - 0.28, 0.50), hub="steel")
    for s in (-1, 1):
        m.box((4.6, 0.12, 0.24), (2.4, s * 0.42, 0.84), "dark", bevel=0.01)
    for s in (-1, 1):
        m.box((8.6, 0.13, 0.30), (-1.75, s * 0.42, 1.08), "box_grey", bevel=0.01)
    # cab with sleeper and wind deflector
    m.prism(
        [(-2.15, 0), (-0.05, 0), (0.05, 0.35), (0.02, 1.15), (-0.20, 1.92), (-0.48, 2.30), (-2.15, 2.42)],
        W,
        (x, 0, 0.72),
        "tank_white",
        taper=0.97,
        bevel=0.08,
    )
    m.prism([(-2.1, 0), (-0.62, 0), (-1.35, 0.62), (-2.1, 0.68)], W * 0.86, (x, 0, 3.05), "tank_white", bevel=0.06, taper=0.90)
    m.box((0.05, W * 0.84, 0.72), (x - 0.10, 0, 2.18), "dark", bevel=0, rot=(0, -16, 0))
    m.box((0.05, W * 0.78, 0.64), (x - 0.08, 0, 2.18), "glass", bevel=0, rot=(0, -16, 0))
    m.box((0.05, W * 0.72, 0.50), (x + 0.05, 0, 1.30), "dark", bevel=0.02)
    for i in range(5):
        m.box((0.05, W * 0.70, 0.04), (x + 0.08, 0, 1.12 + i * 0.10), "chrome", bevel=0)
    m.box((0.26, W * 1.0, 0.42), (x + 0.08, 0, 0.66), "box_grey", bevel=0.07)
    m.lamps(x + 0.22, W * 0.38, 0.70, 0.11)
    for s in (-1, 1):
        m.box((0.72, 0.05, 0.62), (x - 0.72, s * W * 0.492, 2.15), "glass", bevel=0)
        for q in (-1.16, -0.26):
            m.box((0.02, 0.05, 1.9), (x + q, s * W * 0.498, 1.72), "dark", bevel=0)
        m.box((0.12, 0.05, 0.04), (x - 1.05, s * W * 0.505, 1.62), "dark", bevel=0)
        m.box((2.1, 0.04, 0.16), (x - 1.08, s * W * 0.502, 1.18), "team2", bevel=0)
        m.box((0.10, 0.20, 0.52), (x - 0.02, s * W * 0.58, 2.35), "dark", bevel=0.02)
        m.cyl(0.26, 1.2, (2.1, s * 0.92, 0.78), "chrome", "x", seg=16, bevel=0.03)
        m.cyl(0.07, 1.5, (2.32, s * 0.98, 2.35), "chrome", seg=10)
        for i in range(2):
            m.box((0.14, 0.10, 0.06), (x - 0.55, s * (0.35 + i * 0.35), 3.12), "band_yellow", bevel=0)
    m.prism(
        [(-0.62, 0), (-0.46, 0.22), (0.46, 0.22), (0.62, 0), (0.54, 0), (0.40, 0.16), (-0.40, 0.16), (-0.54, 0)],
        0.36,
        (3.65, W / 2 - 0.18, 0.92),
        "dark",
        bevel=0,
        mirror=True,
    )
    # container
    c = "box_red"
    m.box((7.6, W + 0.04, 2.5), (-1.95, 0, 2.50), c, bevel=0.02)
    for s in (-1, 1):
        for q in (1.28, 3.74):
            m.box((7.66, 0.12, 0.13), (-1.95, s * W * 0.485, q), "dark", bevel=0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.box((0.13, 0.13, 2.5), (-1.95 + sx * 3.77, sy * W * 0.485, 2.5), "dark", bevel=0)
    for t in (-0.75, -0.30, 0.30, 0.75):
        m.cyl(0.025, 2.3, (-5.79, t, 2.5), "steel", seg=6)
    m.box((0.03, 0.03, 2.3), (-5.78, 0, 2.5), "dark", bevel=0)
    m.box((2.2, 0.02, 0.75), (-1.6, W * 0.512, 2.65), "team2", bevel=0, mirror=True)
    for s in (-1, 1):
        m.box((0.05, 0.22, 0.12), (-6.02, s * 0.95, 1.02), "red_lamp", bevel=0)
    m.box((0.08, W * 0.94, 0.14), (-5.95, 0, 0.92), "band_yellow", bevel=0)
    for s in (-1, 1):
        m.cyl(0.07, 0.75, (0.6, s * 0.75, 0.62), "steel", seg=8)


# ---------------------------------------------------------------- artillery
def recoil(m, x, z, L=1.6, r=0.075):
    for s in (-1, 1):
        m.cyl(r, L, (x, s * r * 2.1, z), "camo2", "x", seg=10, bevel=0.01)
    for s in (-1, 1):
        m.cyl(r * 0.55, L * 1.3, (x + L * 0.2, s * r * 2.1, z), "chrome", "x", seg=8)


def spade(m, x, W, z=0.75):
    m.box((0.12, W, 0.78), (x, 0, z), "camo2", bevel=0.03, rot=(0, -10, 0))
    for s in (-1, 1):
        m.box((0.55, 0.14, 0.16), (x + 0.32, s * W * 0.32, z + 0.22), "gunmetal", bevel=0.02, rot=(0, 14, 0))
    for i in range(5):
        m.box((0.16, 0.12, 0.24), (x - 0.05, (i - 2) * W * 0.22, z - 0.46), "gunmetal", bevel=0)


@model("mortar_carrier")
def mortar(m, n):
    """Tracked carrier, open at the top, with a heavy automatic mortar."""
    L, W = 5.8, 3.0
    m.tracks(L * 0.97, 0.98, 0.48, W / 2 - 0.25, wheels=5, skirt=0.48, rollers=0)
    m.prism([(-L / 2 + 0.1, 0.48), (L / 2 - 0.85, 0.48), (L / 2 - 0.08, 0.98), (-L / 2, 0.98)], W - 1.05, (0, 0, 0), "camo2", bevel=0.02)
    m.prism(
        [
            (-L / 2, 0.94),
            (L / 2 - 0.15, 0.94),
            (L / 2 - 0.04, 1.06),
            (L / 2 - 1.35, 1.78),
            (0.55, 1.82),
            (0.55, 1.30),
            (-L / 2 + 0.25, 1.30),
            (-L / 2 + 0.25, 1.10),
            (-L / 2, 1.10),
        ],
        W * 0.96,
        (0, 0, 0),
        "camo",
        taper=0.93,
        bevel=0.03,
    )
    m.box((3.15, 0.13, 0.80), (-1.20, W * 0.435, 1.45), "camo", bevel=0.03, mirror=True)
    m.box((0.12, W * 0.86, 0.60), (-L / 2 + 0.14, 0, 1.38), "camo2", bevel=0.03)
    m.box((3.0, W * 0.78, 0.05), (-1.18, 0, 1.22), "dark", bevel=0)
    m.lamps(L / 2 - 0.30, 1.02, 1.18, 0.075, guard=True)
    m.hatch((1.05, 0.62, 1.82), 0.29)
    m.grille((0.85, 0.80, 0.05), (1.05, -0.60, 1.85), 6)
    links(m, L / 2 - 0.78, 0, 1.46, 4, 90)
    side_kit(m, L, W, 1.62, W * 0.53)
    aerial(m, 0.70, -1.15, 1.80, 2.0)
    roof_flash(m, 0.72, 1.83, 0.22, 1.3)
    m.number("15", -0.4, W * 0.503, 1.42, 0.26)
    for i in range(6):
        m.cyl(0.075, 0.62, (-2.45 + (i % 3) * 0.20, 0.95 if i < 3 else -0.95, 1.56), "olive", seg=10)
        m.cyl(0.05, 0.12, (-2.45 + (i % 3) * 0.20, 0.95 if i < 3 else -0.95, 1.92), "band_yellow", seg=8, r2=0.02)
    with m.part("turret", (-1.0, 0, 1.24)):
        m.cyl(0.92, 0.12, (-1.0, 0, 1.31), "dark", seg=24)
        m.box((0.55, 0.16, 0.85), (-1.15, 0.46, 1.72), "camo2", bevel=0.04, mirror=True)
        m.box((0.45, 0.5, 0.42), (-1.70, 0, 1.58), "camo2", bevel=0.05)
        m.box((0.26, 0.30, 0.26), (-0.80, 0.62, 1.90), "gunmetal", bevel=0.03)
        with m.part("gun", (-1.12, 0, 1.95)):
            m.box((0.75, 0.44, 0.40), (-1.25, 0, 1.95), "camo2", bevel=0.05)
            m.cyl(0.125, 2.15, (0.05, 0, 1.97), "gunmetal", "x", seg=16)
            m.cyl(0.155, 0.45, (-0.70, 0, 1.97), "camo2", "x", seg=16)
            m.cyl(0.15, 0.12, (1.08, 0, 1.97), "gunmetal", "x", seg=16)
            m.cyl(0.095, 0.02, (1.15, 0, 1.97), "hole", "x", seg=14)
            recoil(m, -0.55, 1.76, 0.8, 0.05)
            m.mark("muzzle", (1.35, 0, 1.97))


@model("howitzer_tracked")
def thunderhead(m, n):
    """Self-propelled howitzer: a house-sized turret and a very long barrel resting in its clamp."""
    L, W = 7.8, 3.50
    d = tank_hull(m, L, W, h=1.05, deck=1.50, nose=2.0, wheels=7, tw=0.55, skirt=0.40, kit=False)
    spade(m, -L / 2 - 0.25, 2.5)
    for s in (-1, 1):
        m.box((0.10, 0.10, 1.05), (L / 2 - 1.75, s * 0.34, d + 0.42), "camo2", bevel=0, rot=(s * -15, 0, 0))
    m.box((0.12, 0.52, 0.10), (L / 2 - 1.75, 0, d + 0.92), "camo2", bevel=0.02)
    tools(m, 1.6, -W * 0.40, d)
    rope(m, 0.4, 2.4, W * 0.44, d + 0.03)
    with m.part("turret", (-1.1, 0, d)):
        m.cyl(1.40, 0.10, (-1.1, 0, d + 0.04), "dark", seg=28)
        m.plan(
            [(1.90, 0.90), (1.45, 1.64), (-2.15, 1.70), (-2.15, 0), (1.90, 0)], 1.50, (-1.1, 0, d + 0.09), "camo", bevel=0.05, top=0.91, mirror=True
        )
        t = d + 1.59
        for s in (-1, 1):
            m.box((0.85, 0.06, 1.0), (-0.75, s * 1.62, d + 0.82), "camo2", bevel=0.02, rot=(s * 4.5, 0, 0))
            m.box((0.10, 0.07, 0.05), (-0.45, s * 1.66, d + 0.85), "dark", bevel=0)
            m.crate((1.0, 0.26, 0.55), (-1.95, s * 1.70, d + 0.78))
            m.box((0.03, 0.05, 0.95), (-1.38, s * 1.655, d + 0.8), "dark", bevel=0)
            for i in range(4):
                m.box((0.05, 0.03, 0.05), (0.10, s * 1.55, d + 0.35 + i * 0.28), "dark", bevel=0)
        m.crate((0.65, 2.6, 0.85), (-3.62, 0, d + 0.72))
        for i in range(3):
            m.box((0.04, 1.0, 0.03), (-1.9 + i * 0.3, 0, t + 0.01), "dark", bevel=0)
        cupola(m, -0.40, -0.78, t, 0.38)
        m.hatch((-0.40, 0.78, t), 0.32)
        optic(m, 0.35, 0.85, t - 0.05, 0.40, 0.46, 0.30)
        m.smoke_tubes((0.30, 1.52, d + 1.32), 4)
        aerial(m, -2.95, 1.25, t - 0.04, 2.5)
        aerial(m, -2.95, -1.25, t - 0.04, 2.5)
        bags(m, -2.6, 0, t, 0.7, 1.8, 3)
        roof_flash(m, -1.45, t + 0.008, 0.75, 1.1)
        m.number("301", -1.15, 1.625, d + 1.22, 0.30)
        with m.part("gun", (0.75, 0, d + 0.80)):
            m.box((0.65, 1.05, 0.85), (0.80, 0, d + 0.80), "camo2", bevel=0.09)
            m.box((0.50, 0.62, 0.55), (1.25, 0, d + 0.82), "camo2", bevel=0.08)
            recoil(m, 1.95, d + 1.10, 1.5, 0.08)
            m.barrel(5.7, 0.118, (1.2, 0, d + 0.84), sleeve=False, brake=True)
            m.cyl(0.20, 0.85, (3.85, 0, d + 0.84), "camo2", "x", seg=16, bevel=0.04)
            for q in (2.6, 3.3, 4.5):
                m.cyl(0.150, 0.05, (q, 0, d + 0.84), "dark", "x", seg=14)


@model("howitzer_wheeled")
def drumfire(m, n):
    """Lorry with a long howitzer at the back that drops its spade before it fires."""
    L, W = 8.2, 2.55
    truck(m, L, W, (2.95, 1.55, -1.75, -3.05), r=0.60, deck=1.20)
    cab(m, L / 2, W, 1.42, 2.1, 1.06, armoured=True)
    m.box((4.9, W * 0.96, 0.16), (-1.55, 0, 1.30), "camo2", bevel=0.02)
    m.crate((0.95, W * 0.94, 0.95), (1.25, 0, 1.86))
    m.crate((0.75, 0.5, 0.55), (0.35, 0.92, 1.66), mirror=True)
    spade(m, -L / 2 - 0.15, 1.9, 0.85)
    for s in (-1, 1):
        m.cyl(0.09, 1.0, (0.55, s * W * 0.46, 0.72), "steel", seg=10)
    flash(m, 1.25, W * 0.482, 1.92, 0.50, 0.30)
    with m.part("turret", (-1.95, 0, 1.38)):
        m.cyl(0.92, 0.20, (-1.95, 0, 1.48), "dark", seg=24)
        m.box((1.35, 0.20, 1.50), (-1.95, 0.55, 2.28), "camo", bevel=0.05, mirror=True, top=(0.7, 1))
        m.box((0.8, 0.45, 0.55), (-2.45, 0.95, 1.90), "camo2", bevel=0.05)
        m.box((0.34, 0.34, 0.40), (-1.45, 0.92, 2.20), "gunmetal", bevel=0.04)
        m.box((0.6, 0.5, 0.08), (-2.15, -0.98, 1.72), "dark", bevel=0.02)
        m.box((0.10, 0.5, 0.5), (-2.45, -0.98, 1.98), "dark", bevel=0.02)
        with m.part("gun", (-1.95, 0, 2.86)):
            m.box((1.7, 0.56, 0.50), (-2.15, 0, 2.86), "camo2", bevel=0.06)
            m.box((0.45, 0.66, 0.62), (-2.90, 0, 2.86), "gunmetal", bevel=0.05)
            recoil(m, -0.70, 3.14, 1.6, 0.085)
            m.box((2.4, 0.34, 0.16), (-0.55, 0, 2.66), "camo2", bevel=0.03)
            m.barrel(5.7, 0.112, (-1.4, 0, 2.88), sleeve=False, brake=True)
            for q in (0.7, 1.7, 2.8):
                m.cyl(0.142, 0.05, (q, 0, 2.88), "dark", "x", seg=14)


@model("siege_gun")
def landslide(m, n):
    """Gigantic gun on an open carriage. Everything about it is barrel."""
    L, W = 8.2, 3.55
    m.tracks(L * 0.985, 1.12, 0.64, W / 2 - 0.32, wheels=7, rollers=4)
    m.prism(
        [(-L / 2 + 0.2, 0.50), (L / 2 - 0.9, 0.50), (L / 2 - 0.1, 1.0), (L / 2 - 0.1, 1.12), (-L / 2, 1.12)], W - 1.34, (0, 0, 0), "camo2", bevel=0.03
    )
    m.box((L * 0.90, 0.62, 0.05), (-0.05, W / 2 - 0.32, 1.17), "camo2", bevel=0, mirror=True)
    m.prism(
        [(1.55, 1.10), (L / 2 - 0.05, 1.10), (L / 2, 1.24), (L / 2 - 0.75, 1.98), (1.55, 2.04)], W * 0.97, (0, 0, 0), "camo", taper=0.93, bevel=0.04
    )
    for s in (-1, 1):
        m.box((0.05, 0.62, 0.32), (L / 2 - 0.46, s * 0.72, 1.68), "dark", bevel=0, rot=(0, -45, 0))
    for s in (-1, 1):
        m.box((0.05, 0.54, 0.24), (L / 2 - 0.44, s * 0.72, 1.69), "glass", bevel=0, rot=(0, -45, 0))
    m.hatch((2.55, 0.85, 2.02), 0.32)
    m.hatch((2.55, -0.85, 2.02), 0.32)
    m.lamps(L / 2 - 0.12, 1.30, 1.34, 0.085, guard=True)
    m.crate((1.3, 0.55, 0.42), (-0.2, W * 0.41, 1.42), mirror=True)
    m.crate((1.1, 0.50, 0.36), (1.0 - 2.6, W * 0.41, 1.40), mirror=True)
    spade(m, -L / 2 - 0.35, 3.1, 0.80)
    roof_flash(m, 1.95, 2.05, 0.40, 1.5)
    m.number("203", 2.6, W * 0.478, 1.55, 0.32)
    aerial(m, 1.75, 1.35, 2.0, 2.4)
    with m.part("turret", (-1.05, 0, 1.18)):
        m.cyl(1.05, 0.16, (-1.05, 0, 1.26), "dark", seg=26)
        m.prism([(-1.45, 0), (0.95, 0), (0.55, 1.05), (0.10, 1.40), (-0.55, 1.35)], 0.22, (-1.05, 0.68, 1.34), "camo", bevel=0.04, mirror=True)
        m.box((0.60, 0.42, 0.60), (-1.55, 1.05, 1.70), "camo2", bevel=0.05)
        m.box((0.5, 0.5, 0.10), (-2.1, 1.05, 1.50), "dark", bevel=0.02)
        m.box((0.10, 0.5, 0.5), (-2.35, 1.05, 1.78), "dark", bevel=0.02)
        m.box((1.7, 0.55, 0.16), (-2.4, -0.98, 1.55), "steel", bevel=0.03, rot=(0, -8, 0))
        m.cyl(0.13, 0.8, (-2.4, -0.98, 1.72), "olive", "x", seg=14)
        m.cyl(0.13, 0.28, (-1.88, -0.98, 1.80), "olive", "x", seg=14, r2=0.02)
        with m.part("gun", (-1.35, 0, 2.42)):
            m.box((1.7, 0.86, 0.74), (-1.90, 0, 2.42), "camo2", bevel=0.08)
            m.box((0.38, 0.98, 0.88), (-2.75, 0, 2.42), "gunmetal", bevel=0.06)
            m.cyl(0.36, 2.2, (0.05, 0, 2.45), "camo2", "x", seg=22, bevel=0.04)
            recoil(m, 0.15, 2.95, 2.0, 0.12)
            m.box((2.6, 0.5, 0.20), (0.1, 0, 2.04), "camo2", bevel=0.04)
            m.cyl(0.275, 5.6, (3.7, 0, 2.45), "camo2", "x", seg=20, r2=0.215)
            for i in range(5):
                m.cyl(0.30 - 0.012 * i, 0.10, (1.4 + i * 1.05, 0, 2.45), "dark", "x", seg=20)
            m.cyl(0.27, 0.28, (6.42, 0, 2.45), "gunmetal", "x", seg=20, bevel=0.03)
            m.cyl(0.165, 0.02, (6.57, 0, 2.45), "hole", "x", seg=18)
            m.mark("muzzle", (6.8, 0, 2.45))


def tube_pack(m, cx, cz, length, cols, rows, r, gap=1.10, color="camo2", frame="camo"):
    """Bundle of launch tubes in a frame."""
    w, h = cols * r * 2 * gap, rows * r * 2 * gap
    for k in (-0.34, 0.02, 0.38):
        m.box((0.10, w + 0.12, h + 0.12), (cx + length * k, 0, cz), frame, bevel=0.02)
    for s in (-1, 1):
        for q in (-1, 1):
            m.box((length * 0.8, 0.06, 0.06), (cx, s * (w / 2 + 0.03), cz + q * (h / 2 + 0.03)), frame, bevel=0)
    for i in range(cols):
        for k in range(rows):
            y, z = (i - (cols - 1) / 2) * r * 2 * gap, cz + (k - (rows - 1) / 2) * r * 2 * gap
            m.cyl(r, length, (cx, y, z), color, "x", seg=10)
            m.cyl(r * 0.80, 0.03, (cx + length / 2 + 0.005, y, z), "hole", "x", seg=10)
            m.cyl(r * 0.62, 0.05, (cx + length / 2 + 0.01, y, z), "olive", "x", seg=8, r2=r * 0.2)
            m.cyl(r * 0.80, 0.03, (cx - length / 2 - 0.005, y, z), "hole", "x", seg=10)
    m.mark("muzzle", (cx + length / 2 + 0.3, 0, cz))


@model("rockets_light")
def monsoon(m, n):
    """Forty tubes on a six-wheeled lorry."""
    L, W = 7.2, 2.5
    truck(m, L, W, (2.45, -1.15, -2.45), r=0.58, deck=1.15)
    cab(m, L / 2, W, 1.72, 1.85, 1.10)
    m.box((4.4, W * 0.96, 0.13), (-1.35, 0, 1.25), "camo2", bevel=0.01)
    m.cyl(0.44, 0.24, (1.10, 0, 1.80), "rubber", "x", seg=18, bevel=0.05)
    m.crate((0.5, 0.45, 0.42), (0.55, 0.92, 1.52), mirror=True)
    for s in (-1, 1):
        m.box((0.55, 0.10, 0.10), (-3.45, s * 0.8, 0.92), "steel", bevel=0.01, rot=(0, 40, 0))
    with m.part("turret", (-2.0, 0, 1.32)):
        m.cyl(0.72, 0.22, (-2.0, 0, 1.43), "dark", seg=22)
        m.box((0.95, 0.14, 0.62), (-2.0, 0.52, 1.80), "camo2", bevel=0.03, mirror=True, top=(0.6, 1))
        m.box((0.34, 0.5, 0.34), (-1.35, 0.82, 1.72), "camo2", bevel=0.03)
        m.box((0.24, 0.24, 0.30), (-1.30, 0.82, 2.02), "gunmetal", bevel=0.03)
        with m.part("gun", (-2.35, 0, 2.05)):
            m.box((2.6, 1.3, 0.12), (-1.75, 0, 1.96), "camo2", bevel=0.02)
            tube_pack(m, -1.55, 2.42, 3.2, 10, 4, 0.092)
            m.box((0.55, 1.9, 0.012), (-1.55, 0, 2.855), "team", bevel=0)


@model("rockets_heavy")
def cinderfall(m, n):
    """Twelve large tubes on an eight-wheeled carrier."""
    L, W = 8.6, 2.85
    truck(m, L, W, (3.15, 1.85, -1.65, -2.95), r=0.66, deck=1.28, tw=0.50)
    cab(m, L / 2, W, 1.62, 1.7, 1.18, hatch=True)
    m.box((5.6, W * 0.96, 0.15), (-1.45, 0, 1.38), "camo2", bevel=0.02)
    m.crate((0.85, W * 0.9, 0.85), (1.75, 0, 1.90))
    m.crate((0.9, 0.42, 0.5), (0.6, W * 0.39, 1.72), mirror=True)
    for s in (-1, 1):
        m.cyl(0.11, 1.05, (-3.95, s * W * 0.42, 0.78), "steel", seg=10)
    for s in (-1, 1):
        m.cyl(0.20, 0.06, (-3.95, s * W * 0.42, 0.24), "steel", seg=12)
    aerial(m, 1.55, 1.1, 2.32, 2.2)
    with m.part("turret", (-2.35, 0, 1.46)):
        m.cyl(0.95, 0.20, (-2.35, 0, 1.56), "dark", seg=24)
        m.box((1.3, 0.16, 0.75), (-2.45, 0.72, 1.98), "camo2", bevel=0.04, mirror=True, top=(0.6, 1))
        m.box((0.42, 0.5, 0.42), (-1.35, -1.05, 1.86), "camo2", bevel=0.03)
        with m.part("gun", (-3.0, 0, 2.25)):
            m.box((4.4, 1.6, 0.14), (-1.35, 0, 2.16), "camo2", bevel=0.02)
            tube_pack(m, -1.15, 2.78, 5.0, 4, 3, 0.185)
            for s in (-1, 1):
                m.cyl(0.09, 1.3, (-1.6, s * 0.55, 2.02), "chrome", "x", seg=8, rot=(0, 8, 0))
            m.box((0.75, 1.35, 0.012), (-1.15, 0, 3.465), "team", bevel=0)


@model("rockets_guided")
def trueflight(m, n):
    """Armoured lorry with one sealed pod of six guided rockets."""
    L, W = 7.2, 2.45
    truck(m, L, W, (2.45, -1.10, -2.40), r=0.60, deck=1.18)
    cab(m, L / 2, W, 1.68, 2.0, 1.12, armoured=True)
    m.box((4.2, W * 0.96, 0.15), (-1.40, 0, 1.28), "camo2", bevel=0.02)
    m.crate((0.60, W * 0.92, 0.80), (0.90, 0, 1.78))
    m.crate((0.7, 0.40, 0.42), (0.20, W * 0.40, 1.58), mirror=True)
    aerial(m, 0.85, 1.0, 2.16, 2.0)
    tools(m, -1.2, -W * 0.43, 1.37)
    with m.part("turret", (-2.05, 0, 1.36)):
        m.cyl(0.86, 0.20, (-2.05, 0, 1.46), "dark", seg=24)
        m.box((1.1, 0.18, 0.80), (-2.25, 0.95, 1.90), "camo2", bevel=0.05, mirror=True, top=(0.6, 1))
        with m.part("gun", (-2.7, 0, 2.1)):
            m.box((4.0, 2.05, 0.14), (-1.35, 0, 1.96), "camo2", bevel=0.02)
            m.box((3.9, 1.55, 1.0), (-1.30, 0, 2.55), "camo", bevel=0.05)
            for q in (-1.75, -0.7, 0.35, 1.4):
                m.box((0.09, 1.62, 1.07), (-1.30 + q, 0, 2.55), "camo2", bevel=0.01)
            for s in (-1, 1):
                m.box((3.9, 0.12, 1.15), (-1.30, s * 0.95, 2.52), "camo2", bevel=0.03)
            for i in range(3):
                for k in range(2):
                    y, z = (i - 1) * 0.49, 2.32 + k * 0.47
                    m.cyl(0.20, 0.04, (0.665, y, z), "camo2", "x", seg=16)
                    m.cyl(0.165, 0.05, (0.675, y, z), "dark", "x", seg=14)
                    m.box((0.02, 0.05, 0.30), (0.71, y, z), "band_yellow", bevel=0)
                    m.cyl(0.165, 0.05, (-3.26, y, z), "burnt", "x", seg=14)
            m.box((0.62, 1.0, 0.012), (-1.30, 0, 3.057), "team", bevel=0)
            m.mark("muzzle", (0.95, 0, 2.55))


def big_missile(m, x, y, z, length, r, body="olive", nose="olive_dark", fins=True):
    """Ballistic missile lying on its launcher; x is the middle."""
    a = length / 2
    m.hull(
        [
            (a, 0.03, 0.03, 0.03, 0),
            (a - r * 0.8, r * 0.34, r * 0.34, r * 0.34, 0),
            (a - r * 2.4, r * 0.72, r * 0.72, r * 0.72, 0),
            (a - r * 4.6, r, r, r, 0),
            (-a + r * 1.2, r, r, r, 0),
            (-a, r * 0.88, r * 0.88, r * 0.88, 0),
        ],
        body,
        seg=22,
        fine=2,
        loc=(x, y, z),
    )
    m.hull(
        [(a + 0.004, 0.032, 0.032, 0.032, 0), (a - r * 0.8, r * 0.35, r * 0.35, r * 0.35, 0), (a - r * 1.9, r * 0.63, r * 0.63, r * 0.63, 0)],
        nose,
        seg=22,
        fine=2,
        loc=(x, y, z),
    )
    for k in (-0.32, -0.05, 0.16):
        m.cyl(r * 1.02, 0.05, (x + length * k, y, z), "dark", "x", seg=22)
    m.cyl(r * 1.012, 0.16, (x + length * 0.05, y, z), "band_yellow", "x", seg=22)
    m.cyl(r * 0.62, 0.30, (x - a - 0.10, y, z), "burnt", "x", seg=16, r2=r * 0.45)
    m.box((length * 0.55, 0.10, 0.06), (x - length * 0.08, y, z + r), "olive_dark", bevel=0.01)
    if fins:
        for q in (45, 135, 225, 315):
            m.box(
                (r * 1.5, r * 1.0, 0.05),
                (x - a + r * 0.9, y + math.cos(math.radians(q)) * r * 1.35, z + math.sin(math.radians(q)) * r * 1.35),
                "olive_dark",
                bevel=0,
                rot=(q, 0, 0),
            )


@model("launcher_ballistic")
def long_reach(m, n):
    """Ten-wheeled erector with one ballistic missile. It raises the missile upright before launch."""
    L, W = 9.8, 2.85
    for x in (3.95, 2.55, -0.55, -2.05, -3.55):
        m.wheel(0.66, 0.48, (x, W / 2 - 0.24, 0.66))
    for x in (3.95, 2.55, -0.55, -2.05, -3.55):
        m.cyl(0.09, W - 0.5, (x, 0, 0.66), "dark", "y", seg=8)
    m.box((L * 0.97, W * 0.50, 0.52), (-0.05, 0, 1.12), "camo2", bevel=0.04)
    m.box((L * 0.60, W * 0.98, 0.14), (-1.65, 0, 1.44), "camo2", bevel=0.02)
    cab(m, L / 2, W * 0.96, 1.40, 1.75, 1.10, armoured=True, stack=False)
    m.box((1.35, W * 0.94, 0.75), (2.25, 0, 1.78), "camo", bevel=0.05)
    m.grille((0.9, 1.4, 0.05), (2.25, 0, 2.17), 7)
    for s in (-1, 1):
        m.box((6.3, 0.42, 0.62), (-1.55, s * W * 0.415, 1.82), "camo", bevel=0.05)
        for i in range(6):
            m.box((0.03, 0.44, 0.60), (-3.9 + i * 1.05, s * W * 0.418, 1.82), "dark", bevel=0)
        for i in range(5):
            m.box((0.10, 0.04, 0.05), (-3.4 + i * 1.05, s * W * 0.565, 1.86), "dark", bevel=0)
        m.box((0.55, 0.46, 0.40), (0.98, s * W * 0.40, 0.82), "olive_dark", bevel=0.04)
        for q in (0.35, -4.55):
            m.cyl(0.12, 1.0, (q, s * W * 0.43, 0.82), "steel", seg=10)
        for q in (0.35, -4.55):
            m.cyl(0.24, 0.07, (q, s * W * 0.43, 0.30), "steel", seg=14)
    flash(m, 0.95, W * 0.575, 1.86, 0.50, 0.30)
    m.number("08", -0.35, W * 0.572, 1.86, 0.30)
    m.box((0.10, 0.8, 0.8), (-4.88, 0, 1.55), "gunmetal", bevel=0.03)
    m.lamps(L / 2 + 0.2, 1.05, 0.92, 0.09)
    with m.part("gun", (-4.45, 0, 1.75)):
        m.box((7.4, 0.30, 0.26), (-0.85, 0.28, 1.86), "camo2", bevel=0.03)
        m.box((7.4, 0.30, 0.26), (-0.85, -0.28, 1.86), "camo2", bevel=0.03)
        for q in (-3.6, -1.7, 0.4, 2.2):
            m.box((0.16, 1.25, 0.34), (q, 0, 2.02), "camo2", bevel=0.03)
        for q in (-2.7, 0.9):
            m.cyl(0.62, 0.12, (q, 0, 2.58), "camo2", "x", seg=20)
        m.box((0.30, 1.35, 0.30), (-4.55, 0, 1.92), "gunmetal", bevel=0.04)
        with m.part("missile"):
            big_missile(m, -0.55, 0, 2.58, 7.9, 0.47)
        m.mark("muzzle", (3.6, 0, 2.58))
    for s in (-1, 1):
        m.cyl(0.13, 2.2, (-2.6, s * 0.42, 1.66), "chrome", "x", seg=10, rot=(0, 3, 0))


@model("launcher_cruise")
def treetop(m, n):
    """Eight-wheeled launcher with two box containers for cruise missiles."""
    L, W = 8.6, 2.75
    truck(m, L, W, (3.10, 1.75, -1.75, -3.05), r=0.64, deck=1.24, tw=0.48)
    cab(m, L / 2, W, 1.55, 1.75, 1.16, armoured=True)
    m.box((5.5, W * 0.96, 0.16), (-1.50, 0, 1.36), "camo2", bevel=0.02)
    m.crate((0.90, W * 0.92, 0.95), (1.50, 0, 1.94))
    m.crate((0.8, 0.42, 0.5), (0.45, W * 0.40, 1.70), mirror=True)
    for s in (-1, 1):
        for q in (0.0, -4.05):
            m.cyl(0.11, 1.0, (q, s * W * 0.43, 0.76), "steel", seg=10)
    for s in (-1, 1):
        for q in (0.0, -4.05):
            m.cyl(0.21, 0.06, (q, s * W * 0.43, 0.24), "steel", seg=12)
    aerial(m, 1.25, 1.1, 2.40, 2.4)
    with m.part("turret", (-2.65, 0, 1.44)):
        m.cyl(0.90, 0.18, (-2.65, 0, 1.53), "dark", seg=24)
        m.box((1.2, 0.16, 0.60), (-2.85, 0.55, 1.84), "camo2", bevel=0.04, mirror=True)
        with m.part("gun", (-3.55, 0, 1.95)):
            m.box((5.0, 1.7, 0.16), (-1.45, 0, 1.92), "camo2", bevel=0.02)
            for y in (-0.57, 0.57):
                m.box((5.9, 1.02, 1.02), (-1.35, y, 2.54), "camo", bevel=0.05)
                for i in range(6):
                    m.box((0.11, 1.09, 1.09), (-3.95 + i * 1.04, y, 2.54), "camo2", bevel=0.01)
                m.box((0.06, 0.90, 0.90), (1.62, y, 2.54), "camo2", bevel=0.03)
                m.cyl(0.37, 0.05, (1.65, y, 2.54), "dark", "x", seg=20)
                m.box((0.03, 0.05, 0.70), (1.685, y, 2.54), "band_yellow", bevel=0)
                m.box((0.06, 0.80, 0.80), (-4.32, y, 2.54), "burnt", bevel=0.03)
                m.box((0.55, 0.60, 0.012), (-1.60, y, 3.057), "team", bevel=0)
            m.number("12", -0.35, 1.086, 2.62, 0.30)
            m.mark("muzzle", (1.95, 0, 2.54))


# ---------------------------------------------------------------- air defence
def radar_plate(m, x, y, z, w=1.7, h=0.72, tilt=8, neck=0.5):
    """Search radar that turns all the time."""
    m.cyl(0.11, neck, (x, y, z + neck / 2), "camo2", seg=12)
    with m.part("spinner", (x, y, z + neck)):
        q = z + neck
        m.box((0.40, 0.46, 0.26), (x, y, q + 0.12), "camo2", bevel=0.04)
        m.box((0.13, w, h), (x + 0.10, y, q + 0.30 + h / 2), "camo", bevel=0.03, rot=(0, -tilt, 0))
        m.box((0.03, w * 0.94, h * 0.86), (x + 0.175, y, q + 0.31 + h / 2), "dark", bevel=0, rot=(0, -tilt, 0))
        for q2 in (-0.3, -0.1, 0.1, 0.3):
            m.box((0.04, w * 0.92, 0.025), (x + 0.19 - q2 * 0.14, y, q + 0.31 + h / 2 + q2 * h), "camo2", bevel=0, rot=(0, -tilt, 0))
        m.box((0.10, w * 0.6, 0.08), (x + 0.02, y, q + 0.36 + h), "camo2", bevel=0.02)
        for s in (-1, 1):
            m.box((0.26, 0.05, 0.05), (x - 0.10, y + s * w * 0.30, q + 0.30), "camo2", bevel=0, rot=(0, 35, 0))


def tracker(m, x, y, z, r=0.40):
    """Fire-control radar: a round dish in a housing."""
    m.box((0.34, r * 1.9, r * 1.9), (x - 0.12, y, z), "camo2", bevel=0.08)
    m.cyl(r, 0.14, (x + 0.10, y, z), "radome_light", "x", seg=22, r2=r * 0.82)
    m.cyl(r * 1.05, 0.06, (x + 0.04, y, z), "camo2", "x", seg=22)


@model("aa_tracked")
def skyfence(m, n):
    """Anti-aircraft tank: twin cannon at the sides, search radar behind, tracking radar in front."""
    L, W = 7.0, 3.35
    d = tank_hull(m, L, W, h=1.0, deck=1.36, nose=1.7, wheels=6, tw=0.55, skirt=0.44)
    with m.part("turret", (-0.3, 0, d)):
        m.cyl(1.16, 0.10, (-0.3, 0, d + 0.04), "dark", seg=26)
        m.plan(
            [(1.30, 0.52), (0.92, 0.98), (-1.30, 1.02), (-1.55, 0.78), (-1.55, 0), (1.30, 0)],
            1.10,
            (-0.3, 0, d + 0.09),
            "camo",
            bevel=0.05,
            top=0.86,
            mirror=True,
        )
        tracker(m, 1.08, 0, d + 0.66, 0.42)
        radar_plate(m, -1.42, 0, d + 1.17, 1.9, 0.70)
        cupola(m, -0.55, -0.42, d + 1.18, 0.33, gun=False)
        optic(m, 0.28, 0.42, d + 1.16, 0.34, 0.40, 0.30)
        m.smoke_tubes((-0.95, 0.98, d + 0.90), 4)
        aerial(m, -1.55, 0.62, d + 1.10, 1.9)
        roof_flash(m, 0.18, d + 1.198, 0.30, 0.55, -0.35)
        m.number("77", -1.35, 0.985, d + 0.55, 0.28)
        m.crate((0.42, 1.5, 0.50), (-2.05, 0, d + 0.52))
        with m.part("gun", (-0.25, 0, d + 0.72)):
            for s in (-1, 1):
                y = s * 1.38
                m.box((1.65, 0.44, 0.62), (-0.25, y, d + 0.72), "camo", bevel=0.05)
                m.box((0.55, 0.48, 0.40), (-0.75, y, d + 0.62), "camo2", bevel=0.04)
                m.cyl(0.30, 0.24, (-0.25, s * 1.10, d + 0.72), "camo2", "y", seg=18)
                m.box((0.35, 0.30, 0.34), (0.72, y, d + 0.74), "camo2", bevel=0.05)
                for q in (-0.10, 0.10):
                    m.cyl(0.078, 0.95, (1.20, y + q, d + 0.76), "gunmetal", "x", seg=10)
                    m.cyl(0.045, 2.4, (2.1, y + q, d + 0.76), "gunmetal", "x", seg=9)
                    m.cyl(0.085, 0.30, (3.28, y + q, d + 0.76), "gunmetal", "x", seg=10)
                    for i in range(4):
                        m.cyl(0.088, 0.03, (0.9 + i * 0.16, y + q, d + 0.76), "dark", "x", seg=10)
                m.mark("muzzle", (3.55, y, d + 0.76))


@model("aa_wheeled")
def magpie(m, n):
    """Lorry with a twin 23 mm gun on the bed, crew behind a shield."""
    L, W = 6.0, 2.3
    truck(m, L, W, (1.95, -1.65), r=0.54, deck=1.05, tw=0.38)
    cab(m, L / 2, W, 1.60, 1.70, 1.0, stack=True)
    m.box((3.7, W * 0.98, 0.12), (-1.10, 0, 1.15), "camo2", bevel=0.01)
    for s in (-1, 1):
        m.box((3.65, 0.05, 0.34), (-1.10, s * W * 0.48, 1.38), "camo", bevel=0.01)
    m.box((0.05, W * 0.94, 0.34), (-2.92, 0, 1.38), "camo", bevel=0.01)
    m.crate((0.45, 1.4, 0.42), (0.48, 0, 1.44), "olive")
    for s in (-1, 1):
        m.crate((0.55, 0.32, 0.28), (-2.55, s * 0.82, 1.36), "olive")
    flash(m, -0.35, W * 0.492, 1.39, 0.42, 0.20)
    with m.part("turret", (-1.25, 0, 1.22)):
        m.cyl(0.72, 0.10, (-1.25, 0, 1.27), "dark", seg=22)
        for a in (35, 145):
            m.box((1.3, 0.10, 0.10), (-1.25, 0, 1.36), "camo2", bevel=0.01, rot=(0, 0, a))
        m.box((0.40, 0.60, 0.50), (-1.30, 0, 1.62), "camo2", bevel=0.04)
        m.box((0.36, 0.36, 0.06), (-1.95, 0.30, 1.60), "dark", bevel=0.02)
        m.box((0.07, 0.36, 0.40), (-2.13, 0.30, 1.80), "dark", bevel=0.02)
        m.box((0.22, 0.20, 0.22), (-1.35, 0.52, 2.15), "gunmetal", bevel=0.03)
        m.cyl(0.07, 0.03, (-1.23, 0.52, 2.17), "lens", "x", seg=10)
        with m.part("gun", (-1.2, 0, 1.92)):
            for s in (-1, 1):
                m.box((1.05, 0.15, 0.22), (-1.10, s * 0.34, 1.92), "gunmetal", bevel=0.02)
                m.cyl(0.055, 0.85, (-0.15, s * 0.34, 1.94), "gunmetal", "x", seg=10)
                m.cyl(0.034, 1.9, (0.55, s * 0.34, 1.94), "gunmetal", "x", seg=8)
                m.cyl(0.065, 0.26, (1.52, s * 0.34, 1.94), "gunmetal", "x", seg=8, r2=0.09)
                m.cyl(0.24, 0.20, (-1.15, s * 0.62, 1.92), "olive", "y", seg=18)
                m.box((0.04, 0.62, 0.74), (-0.62, s * 0.62, 2.02), "camo", bevel=0.01, rot=(0, -10, 0))
                m.mark("muzzle", (1.75, s * 0.34, 1.94))


@model("sam_short")
def palisade(m, n):
    """Short-range missile tank: eight ready tubes, search radar and tracking radar on one turret."""
    L, W = 7.0, 3.35
    d = tank_hull(m, L, W, h=1.0, deck=1.40, nose=1.7, wheels=6, tw=0.55, skirt=0.40)
    with m.part("turret", (-0.6, 0, d)):
        m.cyl(1.16, 0.10, (-0.6, 0, d + 0.04), "dark", seg=26)
        m.box((1.95, 1.32, 1.25), (-0.65, 0, d + 0.72), "camo", bevel=0.07, top=(0.88, 0.88))
        m.box((1.2, 0.04, 0.7), (-0.65, 0.665, d + 0.72), "camo2", bevel=0.02, mirror=True, rot=(3, 0, 0))
        tracker(m, 0.46, 0, d + 0.92, 0.46)
        radar_plate(m, -1.35, 0, d + 1.34, 2.1, 0.62)
        optic(m, 0.10, 0.36, d + 1.33, 0.30, 0.36, 0.26, eyes=2)
        m.hatch((-0.45, -0.32, d + 1.345), 0.27)
        m.smoke_tubes((-0.9, 0.74, d + 1.10), 4)
        aerial(m, -1.45, 0.52, d + 1.32, 1.6)
        roof_flash(m, -0.80, d + 1.352, 0.26, 0.60, 0.22)
        m.crate((0.5, 1.1, 0.52), (-1.95, 0, d + 0.56))
        with m.part("gun", (-0.7, 0, d + 0.85)):
            for s in (-1, 1):
                m.cyl(0.24, 0.34, (-0.65, s * 0.76, d + 0.85), "camo2", "y", seg=16)
                for k in range(2):
                    for j in range(2):
                        y, z = s * (1.10 + j * 0.40), d + 0.62 + k * 0.44
                        m.box((3.0, 0.36, 0.38), (-0.35, y, z), "camo2", bevel=0.02)
                        m.cyl(0.145, 0.03, (1.165, y, z), "dark", "x", seg=14)
                        m.box((0.02, 0.04, 0.24), (1.185, y, z), "band_yellow", bevel=0)
                        m.cyl(0.145, 0.03, (-1.865, y, z), "burnt", "x", seg=14)
                for q in (-1.45, -0.35, 0.75):
                    m.box((0.09, 0.86, 0.90), (q, s * 1.30, d + 0.84), "camo", bevel=0.01)
                m.box((0.40, 0.012, 0.24), (-0.90, s * 1.70, d + 0.86), "team", bevel=0)
                m.mark("muzzle", (1.4, s * 1.25, d + 0.85))


@model("sam_long")
def highwatch(m, n):
    """Heavy missile battery: four tall tubes that stand upright, engagement radar behind the cab."""
    L, W = 8.6, 2.80
    truck(m, L, W, (3.10, 1.75, -1.75, -3.05), r=0.64, deck=1.24, tw=0.48)
    cab(m, L / 2, W, 1.55, 1.75, 1.16)
    m.box((5.5, W * 0.96, 0.16), (-1.50, 0, 1.36), "camo2", bevel=0.02)
    m.box((1.25, W * 0.92, 1.15), (1.35, 0, 2.02), "camo", bevel=0.05)
    m.box((0.62, 0.04, 0.85), (1.35, W * 0.465, 1.98), "camo2", bevel=0.02, mirror=True)
    radar_plate(m, 1.35, 0, 2.60, 2.0, 1.15, 14, 0.30)
    for s in (-1, 1):
        for q in (0.25, -4.05):
            m.cyl(0.11, 1.0, (q, s * W * 0.47, 0.74), "steel", seg=10)
    for s in (-1, 1):
        for q in (0.25, -4.05):
            m.cyl(0.23, 0.06, (q, s * W * 0.47, 0.24), "steel", seg=12)
    for q in (0.25, -4.05):
        m.box((0.12, W * 1.0, 0.14), (q, 0, 1.10), "camo2", bevel=0.01)
    with m.part("turret", (-3.05, 0, 1.46)):
        m.box((1.35, 1.95, 0.34), (-3.05, 0, 1.62), "gunmetal", bevel=0.05)
        m.box((0.35, 1.5, 3.4), (-2.05, 0, 3.10), "camo2", bevel=0.04)
        for s in (-1, 1):
            m.cyl(0.09, 1.7, (-1.45, s * 0.5, 2.10), "chrome", seg=8, rot=(0, -36, 0))
        for y in (-0.49, 0.49):
            for x in (-3.55, -2.57):
                m.cyl(0.42, 5.0, (x, y, 4.28), "camo", seg=20, bevel=0.03)
                for q in (2.1, 3.4, 4.7, 6.1):
                    m.cyl(0.455, 0.14, (x, y, q), "camo2", seg=20)
                m.cyl(0.36, 0.05, (x, y, 6.80), "dark", seg=18)
                m.cyl(0.44, 0.10, (x, y, 6.72), "camo2", seg=20)
        flash(m, -3.05, 0.945, 5.4, 1.0, 0.40)
        m.mark("muzzle", (-3.05, 0, 7.1))
