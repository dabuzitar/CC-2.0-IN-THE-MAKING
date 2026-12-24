"""
Military buildings. Sizes follow sizeX and sizeY in game/data/buildings (one cell is 4 m).
The front, where new units come out, is +X. Marks: smoke, steam (chimneys and cooling towers), flare, light (lamps at night), beacon, flag, muzzle.
Parts that move: spinner, dish, crane, pump, turret, gun, door_l, door_r, missile.
"""

import math
from kit import model, PAINT as KIT


# ---------------------------------------------------------------- ground and small things
def yard(m, w, d, color="apron", h=0.14, rim="gravel", margin=0.9):
    """Levelled ground: a rim of gravel and a paved surface."""
    m.box((w - 0.2, d - 0.2, h + 1.0), (0, 0, h / 2 - 0.5), rim, bevel=0.10)
    m.box((w - 0.2 - margin * 2, d - 0.2 - margin * 2, 0.07), (0, 0, h + 0.015), color, bevel=0)
    return h + 0.05


def patch(m, w, d, x, y, z, color="tarmac", turn=0):
    m.box((w, d, 0.03), (x, y, z), color, bevel=0, rot=(0, 0, turn))


def line(m, w, d, x, y, z, color="line", turn=0):
    m.box((w, d, 0.012), (x, y, z + 0.02), color, bevel=0, rot=(0, 0, turn))


def road(m, w, d, x, y, z):
    """Asphalt with white edges, along X."""
    patch(m, w, d, x, y, z)
    for s in (-1, 1):
        line(m, w, 0.12, x, y + s * (d / 2 - 0.25), z)


def lamp_post(m, x, y, z=0.2, h=6, turn=0):
    with m.at(x, y, z, turn):
        m.cyl(0.09, h, (0, 0, h / 2), "steel", seg=8, r2=0.055)
        m.box((1.1, 0.10, 0.08), (0.5, 0, h), "steel", bevel=0.02)
        m.box((0.55, 0.24, 0.07), (0.95, 0, h - 0.05), "dark", bevel=0.02)
        m.box((0.48, 0.18, 0.03), (0.95, 0, h - 0.10), "lamp", bevel=0)
        m.mark("light", (0.95, 0, h - 0.2))


def light_mast(m, x, y, z, h=13, turn=0):
    """Tall mast with a crown of floodlights."""
    with m.at(x, y, z, turn):
        m.cyl(0.17, h, (0, 0, h / 2), "steel", seg=8, r2=0.09)
        m.box((0.2, 2.2, 0.14), (0, 0, h), "steel", bevel=0.02)
        for t in (-0.85, -0.28, 0.28, 0.85):
            m.box((0.22, 0.46, 0.34), (0.16, t, h + 0.12), "dark", bevel=0.03, rot=(0, 28, 0))
            m.box((0.03, 0.38, 0.27), (0.27, t, h + 0.07), "lamp", bevel=0, rot=(0, 28, 0))
        m.mark("light", (0.4, 0, h))
        m.mark("beacon", (0, 0, h + 0.5))


def flagpole(m, x, y, z, h=8):
    m.cyl(0.07, h, (x, y, z + h / 2), "chrome", seg=8, r2=0.04)
    m.ball(0.11, (x, y, z + h), "gold", seg=8)
    m.cyl(0.3, 0.16, (x, y, z + 0.08), "slab", seg=12)
    m.mark("flag", (x, y, z + h - 0.15))


def pipe(m, pts, r=0.12, color="pipe"):
    """Pipe through a list of points with rounded corners."""
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        for k, axis in enumerate("xyz"):
            if abs(a[k] - b[k]) > 1e-3:
                m.cyl(r, abs(a[k] - b[k]), tuple((p + q) / 2 for p, q in zip(a, b)), color, axis, seg=10)
                break
        if i:
            m.ball(r * 1.05, a, color, seg=8)


def lattice(m, x, y, z, h, w0, w1, color="steel", bays=5, t=0.10):
    """Tower of steel bars; w0 is its width at the foot, w1 at the top."""
    for sx in (-1, 1):
        for sy in (-1, 1):
            d = (w0 - w1) / 2
            L = math.sqrt(h * h + 2 * d * d)
            a = math.degrees(math.atan2(d, h))
            m.box((t, t, L), (x + sx * (w0 + w1) / 4, y + sy * (w0 + w1) / 4, z + h / 2), color, bevel=0, rot=(sy * a, -sx * a, 0))
    for i in range(bays):
        f0, f1 = i / bays, (i + 1) / bays
        a, b = w0 + (w1 - w0) * f0, w0 + (w1 - w0) * f1
        hz = h / bays
        L = math.hypot((a + b) / 2, hz)
        q = math.degrees(math.atan2(hz, (a + b) / 2))
        w = (a + b) / 4
        zc = z + h * (f0 + f1) / 2
        for s in (-1, 1):
            m.box((L, t * 0.55, t * 0.55), (x, y + s * w, zc), color, bevel=0, rot=(0, q * (1 if i % 2 else -1), 0))
            m.box((t * 0.55, L, t * 0.55), (x + s * w, y, zc), color, bevel=0, rot=(q * (-1 if i % 2 else 1), 0, 0))
            m.box((b, t * 0.6, t * 0.6), (x, y + s * b / 2, z + h * f1), color, bevel=0)
            m.box((t * 0.6, b, t * 0.6), (x + s * b / 2, y, z + h * f1), color, bevel=0)


def container(m, x, y, z, color="box_red", turn=0, L=6.0):
    with m.at(x, y, z, turn):
        m.box((L, 2.4, 2.5), (0, 0, 1.29), color, bevel=0.03)
        m.box((L + 0.04, 0.12, 0.12), (0, 1.17, 0.08), "dark", bevel=0, mirror=True)
        m.box((L + 0.04, 0.12, 0.12), (0, 1.17, 2.5), "dark", bevel=0, mirror=True)
        for s in (-1, 1):
            m.box((0.14, 0.14, 2.5), (s * (L / 2 - 0.05), 1.17, 1.29), "dark", bevel=0, mirror=True)
        for t in (-0.7, -0.25, 0.25, 0.7):
            m.cyl(0.03, 2.3, (L / 2 + 0.04, t, 1.29), "steel", seg=6)


def barrel(m, x, y, z, color="box_red"):
    m.cyl(0.3, 0.9, (x, y, z + 0.45), color, seg=12, bevel=0.02)
    m.cyl(0.31, 0.04, (x, y, z + 0.3), "dark", seg=12)
    m.cyl(0.31, 0.04, (x, y, z + 0.62), "dark", seg=12)


def crates(m, x, y, z, turn=0):
    with m.at(x, y, z, turn):
        m.box((1.3, 1.1, 0.12), (0, 0, 0.06), "wood", bevel=0)
        m.box((1.1, 0.95, 0.75), (0, 0, 0.5), "olive", bevel=0.03)
        m.box((1.12, 0.1, 0.76), (0, 0.25, 0.5), "dark", bevel=0, mirror=True)
        m.box((0.9, 0.8, 0.5), (0.05, 0.05, 1.13), "wood", bevel=0.03)


def ac(m, x, y, z, s=1.0, turn=0):
    """Air conditioner with a fan on top."""
    with m.at(x, y, z, turn, s):
        m.box((1.7, 1.2, 0.95), (0, 0, 0.55), "box_grey", bevel=0.04)
        m.box((1.72, 0.9, 0.5), (0, 0, 0.5), "dark", bevel=0)
        m.cyl(0.45, 0.08, (0, 0, 1.05), "dark", seg=16)
        m.cyl(0.36, 0.10, (0, 0, 1.05), "steel", seg=5)
        m.box((1.5, 1.0, 0.1), (0, 0, 0.05), "dark", bevel=0)


def roof_clutter(m, w, d, x, y, z, seed=1):
    """Ducts, vents, hatches and coolers as they stand on every flat roof."""
    ac(m, x - w * 0.24, y - d * 0.2, z, 0.95, 90 * (seed % 2))
    ac(m, x + w * 0.20, y + d * 0.24, z, 0.8, 90 * ((seed + 1) % 2))
    m.box((w * 0.34, 0.5, 0.42), (x + w * 0.02, y - d * 0.02, z + 0.32), "sheet", bevel=0.03)
    m.box((0.5, d * 0.22, 0.42), (x + w * 0.19, y + d * 0.09, z + 0.32), "sheet", bevel=0.03)
    for i in range(4):
        m.cyl(0.10, 0.55, (x - w * 0.34 + i * w * 0.12, y + d * 0.34 - (i % 2) * d * 0.10, z + 0.27), "steel", seg=8)
        m.cyl(0.17, 0.06, (x - w * 0.34 + i * w * 0.12, y + d * 0.34 - (i % 2) * d * 0.10, z + 0.56), "dark", seg=8)
    m.box((0.9, 0.9, 0.28), (x + w * 0.30, y - d * 0.30, z + 0.14), "dark", bevel=0.03)


def fence(m, w, d, z, gap=0.35, h=2.2, x=0, y=0):
    """Wire fence with bent tops; open at the front."""
    a, b = w / 2 - 0.4, d / 2 - 0.4
    runs = [((-a, -b), (a, -b)), ((-a, b), (a, b)), ((-a, -b), (-a, b)), ((a, -b), (a, -b * gap)), ((a, b * gap), (a, b))]
    for (x0, y0), (x1, y1) in runs:
        L = math.dist((x0, y0), (x1, y1))
        n = max(1, round(L / 2.8))
        t = math.degrees(math.atan2(y1 - y0, x1 - x0))
        with m.at(x + x0, y + y0, z, t):
            for i in range(n + 1):
                m.cyl(0.045, h, (L * i / n, 0, h / 2), "steel", seg=5)
                m.box((0.05, 0.05, 0.5), (L * i / n, 0.14, h + 0.2), "steel", bevel=0, rot=(-35, 0, 0))
            for q in (0.08, 0.5, 0.95, 1.4, 1.85, 2.15):
                m.box((L, 0.018, 0.022), (L / 2, 0, q), "wire", bevel=0)
            for q in (0.1, 0.24):
                m.box((L, 0.018, 0.022), (L / 2, q, h + q * 1.35), "wire", bevel=0)


def twalls(m, x0, y0, x1, y1, z, h=2.8, color="slab"):
    """Row of concrete slabs against blast."""
    L = math.dist((x0, y0), (x1, y1))
    n = max(1, round(L / 1.5))
    t = math.degrees(math.atan2(y1 - y0, x1 - x0))
    with m.at(x0, y0, z, t):
        for i in range(n):
            m.box((L / n - 0.06, 0.24, h), (L * (i + 0.5) / n, 0, h / 2), color, bevel=0.03)
            m.box((L / n - 0.06, 0.9, 0.3), (L * (i + 0.5) / n, 0, 0.15), color, bevel=0.04)


def hesco(m, x0, y0, x1, y1, z, rows=1, s=1.1):
    """Wire baskets filled with earth, the walls of every field camp."""
    L = math.dist((x0, y0), (x1, y1))
    n = max(1, round(L / s))
    t = math.degrees(math.atan2(y1 - y0, x1 - x0))
    with m.at(x0, y0, z, t):
        for r in range(rows):
            for i in range(n - r):
                px = L * (i + 0.5 + r * 0.5) / n
                m.box((L / n - 0.05, s, s * 1.05), (px, 0, s * (0.52 + r * 1.05)), "sandbag", bevel=0.07)
                m.box((L / n - 0.16, s * 0.86, 0.06), (px, 0, s * (1.05 + r * 1.05)), "earth", bevel=0.02)
                m.box((0.025, s * 1.02, s * 1.05), (px - L / n / 2, 0, s * (0.52 + r * 1.05)), "steel", bevel=0)


def sandbags(m, pts, z, rows=3):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        L = math.dist((x0, y0), (x1, y1))
        n = max(1, int(L / 0.62))
        a = math.degrees(math.atan2(y1 - y0, x1 - x0))
        for r in range(rows):
            for i in range(n - (r % 2)):
                t = (i + 0.5 + (r % 2) * 0.5) / n
                m.box((0.62, 0.38, 0.23), (x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, z + 0.11 + r * 0.21), "sandbag", bevel=0.08, rot=(0, 0, a))


def lorry(m, x, y, z, turn=0, color="olive", load="tarp"):
    """Parked army lorry."""
    with m.at(x, y, z, turn):
        m.box((7.0, 0.9, 0.3), (0, 0, 0.85), "dark", bevel=0.02)
        m.box((1.9, 2.3, 1.7), (2.5, 0, 1.85), color, bevel=0.12, top=(0.86, 0.92))
        m.box((0.05, 1.9, 0.7), (3.42, 0, 2.2), "glass", bevel=0, rot=(0, -8, 0))
        m.box((0.5, 2.2, 0.6), (3.55, 0, 1.15), color, bevel=0.08)
        m.box((4.4, 2.35, 0.2), (-1.2, 0, 1.15), color, bevel=0.02)
        if load == "tank":
            m.cyl(1.05, 4.2, (-1.2, 0, 2.25), "olive", "x", seg=18, bevel=0.12)
            m.box((3.6, 0.5, 0.1), (-1.2, 0, 3.3), "steel", bevel=0)
        else:
            m.box((4.4, 2.35, 1.6), (-1.2, 0, 2.05), load, bevel=0.22)
        for px in (2.3, -1.4, -2.6):
            m.cyl(0.5, 0.36, (px, 0.98, 0.5), "rubber", "y", seg=14, mirror=True)
            m.cyl(0.24, 0.38, (px, 0.98, 0.5), "olive_dark", "y", seg=8, mirror=True)
        m.lamps(3.82, 0.8, 1.15, 0.1)


def generator(m, x, y, z, turn=0):
    with m.at(x, y, z, turn):
        m.box((3.6, 1.5, 1.7), (0, 0, 1.0), "olive", bevel=0.06)
        m.box((3.7, 1.6, 0.16), (0, 0, 0.12), "dark", bevel=0)
        m.box((1.1, 1.52, 0.9), (1.1, 0, 1.1), "dark", bevel=0)
        m.cyl(0.09, 0.9, (-1.2, 0.4, 2.2), "burnt", seg=8)
        m.box((0.5, 1.52, 0.5), (-1.1, 0, 1.2), "olive_dark", bevel=0)


def tank_v(m, x, y, z, r, h, color="tank_white", rail=True):
    """Standing storage tank with a ladder, a rim and pipes."""
    m.cyl(r, h, (x, y, z + h / 2), color, seg=26, bevel=0.03)
    m.cyl(r * 0.99, h * 0.06 + r * 0.10, (x, y, z + h + r * 0.05), color, seg=26, r2=r * 0.25)
    m.cyl(r * 1.10, 0.12, (x, y, z + 0.06), "slab", seg=26)
    m.cyl(r * 1.012, 0.10, (x, y, z + h * 0.66), "steel", seg=26)
    m.cyl(r * 1.012, 0.10, (x, y, z + h * 0.33), "steel", seg=26)
    m.box((0.06, 0.06, h + 0.5), (x + r + 0.16, y - 0.2, z + h / 2 + 0.2), "steel", bevel=0)
    m.box((0.06, 0.06, h + 0.5), (x + r + 0.16, y + 0.2, z + h / 2 + 0.2), "steel", bevel=0)
    for i in range(int(h / 0.42)):
        m.box((0.05, 0.4, 0.04), (x + r + 0.16, y, z + 0.3 + i * 0.42), "steel", bevel=0)
    if rail:
        for i in range(12):
            m.cyl(0.025, 0.7, (x + math.cos(i * math.tau / 12) * r * 0.97, y + math.sin(i * math.tau / 12) * r * 0.97, z + h + 0.35), "steel", seg=4)
        for i in range(12):
            m.box(
                (r * 0.52, 0.03, 0.03),
                (x + math.cos((i + 0.5) * math.tau / 12) * r * 0.94, y + math.sin((i + 0.5) * math.tau / 12) * r * 0.94, z + h + 0.68),
                "steel",
                bevel=0,
                rot=(0, 0, math.degrees((i + 0.5) * math.tau / 12) + 90),
            )


def tank_h(m, x, y, z, r, L, color="tank_white", turn=0):
    with m.at(x, y, z, turn):
        m.hull(
            [
                (L / 2, r * 0.1, r * 0.1, r * 0.1, r + 0.5),
                (L / 2 - r * 0.2, r * 0.8, r * 0.8, r * 0.8, r + 0.5),
                (L / 2 - r * 0.5, r, r, r, r + 0.5),
                (-L / 2 + r * 0.5, r, r, r, r + 0.5),
                (-L / 2 + r * 0.2, r * 0.8, r * 0.8, r * 0.8, r + 0.5),
                (-L / 2, r * 0.1, r * 0.1, r * 0.1, r + 0.5),
            ],
            color,
            seg=18,
            fine=1,
        )
        for s in (-1, 1):
            m.box((0.3, r * 1.8, r * 0.9 + 0.3), (s * L * 0.3, 0, r * 0.45), "slab", bevel=0.03)
        m.cyl(0.18, 0.3, (0, 0, r * 2 + 0.6), "steel", seg=8)


def insulator(m, x, y, z, h=1.0, rot=(0, 0, 0)):
    with m.at(x, y, z):
        m.cyl(0.05, h, (0, 0, h / 2), "steel", seg=6)
        for i in range(5):
            m.cyl(0.15 - 0.012 * i, 0.07, (0, 0, h * (0.14 + 0.17 * i)), "insulator", seg=10, r2=0.09)


def dish(m, x, y, z, r, tilt=48, yaw=0, name=None, color="steam_white"):
    """Parabolic antenna on its mount. With a name it turns."""
    import bmesh

    t = math.radians(tilt)
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    cz = z + r * 1.15

    def build():
        bm = bmesh.new()
        rings = []
        N = 28
        for i in range(6):
            q = i / 5
            rr = q * r
            h = q * q * r * 0.30
            rings.append(
                [bm.verts.new((math.cos(a * math.tau / N) * rr, math.sin(a * math.tau / N) * rr, h)) for a in range(N)]
                if i
                else [bm.verts.new((0, 0, 0))]
            )
        back = [[bm.verts.new((v.co.x * 1.015, v.co.y * 1.015, v.co.z - 0.035 * r - 0.02)) for v in ring] for ring in rings]
        for face, sets in ((1, rings), (-1, back)):
            for k in range(N):
                f = [sets[0][0], sets[1][k], sets[1][(k + 1) % N]]
                bm.faces.new(f if face > 0 else f[::-1])
                for i in range(1, 5):
                    f = [sets[i][k], sets[i + 1][k], sets[i + 1][(k + 1) % N], sets[i][(k + 1) % N]]
                    bm.faces.new(f if face > 0 else f[::-1])
        for k in range(N):
            bm.faces.new([rings[5][k], back[5][k], back[5][(k + 1) % N], rings[5][(k + 1) % N]])
        for f in bm.faces:
            f.smooth = True
        return bm

    def head():
        m.box((r * 0.42, r * 0.34, r * 0.5), (x - c * r * 0.10, y - s * r * 0.10, z + r * 0.92), "tank_grey", bevel=0.04, rot=(0, 0, yaw))
        m._emit(build, (x, y, cz), (0, 90 - tilt, yaw), color)
        ax, ay, az = math.cos(t) * c, math.cos(t) * s, math.sin(t)
        fx, fy, fz = x + ax * r * 0.82, y + ay * r * 0.82, cz + az * r * 0.82
        m.cyl(r * 0.07, r * 0.16, (fx, fy, fz), "dark", seg=10, rot=(0, 90 - tilt, yaw))
        for a in (0, 120, 240):
            # three thin legs from the rim to the receiver
            u = math.radians(a)
            e = (math.cos(u) * r * 0.92, math.sin(u) * r * 0.92, r * 0.25)
            th = math.radians(90 - tilt)
            ex, ey, ez = e[0] * math.cos(th) + e[2] * math.sin(th), e[1], -e[0] * math.sin(th) + e[2] * math.cos(th)
            p = (x + ex * c - ey * s, y + ex * s + ey * c, cz + ez)
            q = (fx, fy, fz)
            L = math.dist(p, q)
            mid = tuple((i + j) / 2 for i, j in zip(p, q))
            dx, dy, dz = (q[0] - p[0]) / L, (q[1] - p[1]) / L, (q[2] - p[2]) / L
            m.cyl(0.018 * r + 0.012, L, mid, "steel", seg=5, rot=(0, math.degrees(math.acos(max(-1, min(1, dz)))), math.degrees(math.atan2(dy, dx))))
        for i in range(6):
            a = i * math.tau / 6

    m.cyl(r * 0.24, r * 0.55, (x, y, z + r * 0.275), "tank_grey", seg=16, r2=r * 0.16)
    m.cyl(r * 0.36, 0.12, (x, y, z + 0.06), "slab", seg=16)
    if name:
        with m.part(name, (x, y, z + r * 0.5)):
            head()
    else:
        head()


def radome(m, x, y, z, r, base=0.5):
    m.cyl(r * 0.78, base, (x, y, z + base / 2), "slab", seg=20)
    m.ball(r, (x, y, z + base + r * 0.72), "steam_white", seg=22)
    for a in (-0.45, 0.05, 0.55, 1.0):
        m.cyl(r * math.cos(a) * 1.006, 0.03, (x, y, z + base + r * 0.72 + math.sin(a) * r), "tank_grey", seg=22)


# ---------------------------------------------------------------- walls and halls
FACE = dict(E=0, N=90, W=180, S=270)


def wall(m, x, y, z, face):
    return m.at(x, y, z, FACE[face])  # inside: X points out of the wall, Y runs along it


def window_row(m, y0, y1, z, n, w=1.2, h=1.3, frame="tank_white", lit="window"):
    for i in range(n):
        t = y0 + (y1 - y0) * (i + 0.5) / n
        m.box((0.10, w + 0.20, h + 0.20), (0.01, t, z), frame, bevel=0)
        m.box((0.11, w, h), (0.025, t, z), lit, bevel=0)
        m.box((0.13, 0.06, h), (0.03, t, z), frame, bevel=0)
        m.box((0.22, w + 0.34, 0.09), (0.06, t, z - h / 2 - 0.13), "slab", bevel=0)


def windows(m, x0, x1, y, z, n, w=0.9, h=0.8, axis="x", color="window"):
    """Plain row of windows. axis x: the wall runs along X at the given y. Used by the city as well."""
    for i in range(n):
        t = x0 + (x1 - x0) * (i + 0.5) / n
        if axis == "x":
            m.box((w, 0.08, h), (t, y, z), color, bevel=0)
            m.box((w + 0.16, 0.1, 0.08), (t, y, z - h / 2 - 0.06), "concrete2", bevel=0)
        else:
            m.box((0.08, w, h), (y, t, z), color, bevel=0)
            m.box((0.1, w + 0.16, 0.08), (y, t, z - h / 2 - 0.06), "concrete2", bevel=0)


def window_band(m, y0, y1, z, h=1.3, lit="window", parts=None):
    """Continuous strip of glass with thin posts."""
    L = y1 - y0
    n = parts or max(2, round(L / 1.5))
    m.box((0.10, L, h), (0.02, (y0 + y1) / 2, z), lit, bevel=0)
    for i in range(n + 1):
        m.box((0.16, 0.09, h + 0.1), (0.04, y0 + L * i / n, z), "dark", bevel=0)
    m.box((0.24, L + 0.2, 0.12), (0.06, (y0 + y1) / 2, z + h / 2 + 0.06), "slab", bevel=0)
    m.box((0.24, L + 0.2, 0.12), (0.06, (y0 + y1) / 2, z - h / 2 - 0.06), "slab", bevel=0)


def entry(m, y=0, w=1.2, h=2.2, canopy=True, color="sheet_dark"):
    m.box((0.14, w + 0.3, h + 0.18), (0.0, y, h / 2 + 0.05), "dark", bevel=0)
    m.box((0.12, w, h), (0.05, y, h / 2), color, bevel=0)
    m.box((0.05, 0.12, 0.05), (0.13, y + w * 0.32, h * 0.48), "chrome", bevel=0)
    if canopy:
        m.box((1.1, w + 0.9, 0.12), (0.5, y, h + 0.32), "slab", bevel=0.02)
        m.box((0.3, 0.4, 0.08), (0.6, y, h + 0.22), "lamp", bevel=0)


def gate(m, y, w, h, color="sheet_white", marks=True):
    """Roller door for vehicles."""
    m.box((0.16, w + 0.6, h + 0.4), (0.0, y, h / 2 + 0.15), "steel", bevel=0.03)
    n = int(h / 0.34)
    for i in range(n):
        m.box((0.10, w, h / n - 0.05), (0.06, y, h * (i + 0.5) / n), "tank_grey" if color == "grey" else color, bevel=0.015)
    m.box((0.36, w + 0.5, 0.42), (0.14, y, h + 0.30), "sheet_dark", bevel=0.04)
    if marks:
        for s in (-1, 1):
            m.cyl(0.13, 1.1, (0.55, y + s * (w / 2 + 0.35), 0.55), "band_yellow", seg=10)
            m.cyl(0.135, 0.2, (0.55, y + s * (w / 2 + 0.35), 0.6), "dark", seg=10)


def ladder(m, y, h):
    m.box((0.05, 0.05, h), (0.16, y - 0.22, h / 2), "steel", bevel=0)
    m.box((0.05, 0.05, h), (0.16, y + 0.22, h / 2), "steel", bevel=0)
    for i in range(int(h / 0.4)):
        m.box((0.04, 0.44, 0.04), (0.16, y, 0.3 + i * 0.4), "steel", bevel=0)


def parapet(m, w, d, x, y, z, color="slab", h=0.6, t=0.26, trim=None):
    for s in (-1, 1):
        m.box((w, t, h), (x, y + s * (d - t) / 2, z + h / 2), color, bevel=0.02)
        m.box((t, d - t * 2, h), (x + s * (w - t) / 2, y, z + h / 2), color, bevel=0.02)
        m.box((w + 0.08, t + 0.10, 0.08), (x, y + s * (d - t) / 2, z + h + 0.03), trim or "tank_grey", bevel=0)
        m.box((t + 0.10, d + 0.08, 0.08), (x + s * (w - t) / 2, y, z + h + 0.03), trim or "tank_grey", bevel=0)


def block(
    m,
    w,
    d,
    h,
    x,
    y,
    z,
    color="slab_tan",
    floors=2,
    nx=4,
    ny=4,
    win=(1.3, 1.25),
    roof="roofing",
    trim=None,
    sides="ENWS",
    seed=1,
    clutter=True,
    band=False,
    lit="window",
):
    """Flat-roofed building with rows of windows on the chosen sides."""
    m.box((w, d, h), (x, y, z + h / 2), color, bevel=0.04)
    m.box((w + 0.16, d + 0.16, 0.7), (x, y, z + 0.35), "slab_dark", bevel=0.02)
    m.box((w - 0.3, d - 0.3, 0.06), (x, y, z + h + 0.02), roof, bevel=0)
    parapet(m, w + 0.1, d + 0.1, x, y, z + h, color, trim=trim)
    fh = h / floors
    for f in range(floors):
        q = fh * (f + 0.55)
        if f:
            m.box((w + 0.10, d + 0.10, 0.16), (x, y, z + fh * f), "slab", bevel=0)
        for s in sides:
            L, off = (d, w / 2) if s in "EW" else (w, d / 2)
            k = ny if s in "EW" else nx
            px, py = {"E": (x + off, y), "W": (x - off, y), "N": (x, y + off), "S": (x, y - off)}[s]
            with wall(m, px, py, z, s):
                (window_band(m, -L / 2 + 0.8, L / 2 - 0.8, q, win[1], lit) if band else window_row(m, -L / 2 + 0.4, L / 2 - 0.4, q, k, *win, lit=lit))
    if clutter:
        roof_clutter(m, w, d, x, y, z + h, seed)


def shed(m, L, W, H, x, y, z, color="sheet", roof="sheet_dark", rise=None, turn=0, lights=4, vents=3, over=0.4, plinth=0.8):
    """Steel hall with a pitched roof. Its ridge runs along local X."""
    rise = rise or W * 0.15
    a = math.degrees(math.atan2(rise, W / 2))
    S = math.hypot(rise, W / 2) + over
    with m.at(x, y, z, turn):
        m.box((L, W, H), (0, 0, H / 2), color, bevel=0.02)
        m.box((L + 0.14, W + 0.14, plinth), (0, 0, plinth / 2), "slab", bevel=0.02)
        m.prism([(-W / 2, 0), (W / 2, 0), (0, rise)], L, (0, 0, H - 0.01), color, bevel=0, rot=(0, 0, 90))
        for s in (-1, 1):
            cy, cz = s * (S / 2) * math.cos(math.radians(a)), H + rise - (S / 2) * math.sin(math.radians(a))
            m.box((L + over * 2, S, 0.14), (0, cy, cz + 0.07), roof, bevel=0, rot=(-s * a, 0, 0))
            ey = s * S * math.cos(math.radians(a))
            ez = H + rise - S * math.sin(math.radians(a))
            m.box((L + over * 2, 0.20, 0.18), (0, ey, ez), "steel", bevel=0.02)
            for i in range(lights):
                px = -L / 2 + L * (i + 0.5) / lights
                m.box((L / lights * 0.30, S * 0.52, 0.06), (px, cy * 1.02, cz + 0.15), "window", bevel=0, rot=(-s * a, 0, 0))
                m.box((L / lights * 0.30 + 0.14, S * 0.52 + 0.14, 0.04), (px, cy * 1.02, cz + 0.145), "steel", bevel=0, rot=(-s * a, 0, 0))
            for q in (-1, 1):
                m.cyl(0.07, H, (q * (L / 2 - 0.2), s * (W / 2 + 0.1), H / 2), "steel", seg=6)
        m.box((L + over * 2, 0.5, 0.12), (0, 0, H + rise + 0.10), "steel", bevel=0)
        for i in range(vents):
            px = -L / 2 + L * (i + 0.5) / vents
            m.cyl(0.28, 0.45, (px, 0, H + rise + 0.3), "steel", seg=12)
            m.ball(0.40, (px, 0, H + rise + 0.72), "pipe", scale=(1, 1, 0.8), seg=12)


def saw_roof(m, L, W, n, h, x, y, z, color="sheet_dark"):
    """Row of slanted roofs with upright glass, as on old factories. The glass looks to -X."""
    s = L / n
    for i in range(n):
        px = x - L / 2 + s * i
        m.prism([(0, 0), (s, 0), (0.12, h)], W, (px, y, z), color, bevel=0)
        m.box((0.08, W - 0.6, h * 0.74), (px + 0.05, y, z + h * 0.48), "window", bevel=0)
        for k in range(7):
            m.box((0.14, 0.10, h * 0.8), (px + 0.04, y - W / 2 + 0.3 + (W - 0.6) * k / 6, z + h * 0.48), "steel", bevel=0)
        m.box((0.3, W + 0.2, 0.1), (px + 0.12, y, z + h), "steel", bevel=0)


def badge(m, x, y, z, w=2.4, d=2.4):
    """Painted square on a roof in the colour of the army."""
    m.box((w, d, 0.02), (x, y, z), "team2", bevel=0)


def chimney(m, x, y, z, r, h, color="slab", bands=2, mark="smoke"):
    m.cyl(r, h, (x, y, z + h / 2), color, seg=20, r2=r * 0.72)
    m.cyl(r * 1.5, 0.5, (x, y, z + 0.25), "slab_dark", seg=8)
    for i in range(bands):
        f = 1 - (0.05 + i * 0.13)
        m.cyl(r * (1 - 0.28 * f) * 1.02 + 0.02, h * 0.055, (x, y, z + h * f), "band_red", seg=20)
    m.cyl(r * 0.72 * 0.8, 0.06, (x, y, z + h + 0.01), "hole", seg=16)
    m.cyl(r * 1.35, 0.08, (x, y, z + h * 0.72), "steel", seg=16)
    for i in range(8):
        m.cyl(0.025, 0.8, (x + math.cos(i * 0.785) * r * 1.3, y + math.sin(i * 0.785) * r * 1.3, z + h * 0.72 + 0.4), "steel", seg=4)
    m.mark(mark, (x, y, z + h + 0.2))
    m.mark("beacon", (x + r * 0.8, y, z + h * 0.98))


# ---------------------------------------------------------------- command and economy
@model("hq", longest=5)
def hq(m, n):
    """Joint command post: hardened concrete, a glazed operations room, antennas for everything."""
    z = yard(m, 24, 24)
    block(m, 13.5, 16, 7.4, -3.6, 0, z, "slab_tan", 2, 5, 6, seed=1)
    block(m, 8.6, 10.4, 3.4, -5.2, 0, z + 7.4, "slab", 1, 4, 5, clutter=False)
    # operations room that looks over the whole base
    m.plan(
        [(3.0, 1.25), (1.25, 3.0), (-1.25, 3.0), (-3.0, 1.25), (-3.0, -1.25), (-1.25, -3.0), (1.25, -3.0), (3.0, -1.25)],
        0.5,
        (-4.4, 0, z + 10.8),
        "slab",
        bevel=0.04,
    )
    m.plan(
        [(2.9, 1.2), (1.2, 2.9), (-1.2, 2.9), (-2.9, 1.2), (-2.9, -1.2), (-1.2, -2.9), (1.2, -2.9), (2.9, -1.2)],
        1.7,
        (-4.4, 0, z + 11.3),
        "window",
        bevel=0,
        top=1.14,
    )
    for i in range(8):
        a = math.radians(22.5 + 45 * i)
        m.box((0.12, 0.12, 1.8), (-4.4 + math.cos(a) * 3.32, math.sin(a) * 3.32, z + 12.15), "dark", bevel=0, rot=(0, 13, math.degrees(a)))
    m.plan(
        [(3.9, 1.6), (1.6, 3.9), (-1.6, 3.9), (-3.9, 1.6), (-3.9, -1.6), (-1.6, -3.9), (1.6, -3.9), (3.9, -1.6)],
        0.35,
        (-4.4, 0, z + 13.0),
        "slab",
        bevel=0.05,
    )
    badge(m, -4.4, 0, z + 13.37, 3.2, 3.2)
    lattice(m, -9.2, 6.0, z + 7.4, 11, 1.5, 0.5, bays=6)
    m.cyl(0.05, 3, (-9.2, 6.0, z + 19.6), "steel", seg=6)
    m.mark("beacon", (-9.2, 6.0, z + 21.2))
    m.cyl(0.75, 0.3, (-8.7, 6.0, z + 14.4), "steam_white", "x", seg=16)
    m.cyl(0.6, 0.3, (-9.2, 5.4, z + 16.2), "steam_white", "y", seg=16)
    for i in range(4):
        m.box((0.05, 1.8 - i * 0.3, 0.05), (-9.2, 6.0, z + 18.6 + i * 0.6), "steel", bevel=0)
    radome(m, 0.6, 5.6, z + 7.45, 1.35, 0.3)
    dish(m, -8.8, -6.0, z + 7.45, 1.5, 44, 205, "dish")
    m.antenna((0.8, -5.2, z + 7.4), 5.0)
    m.antenna((1.6, -6.4, z + 7.4), 4.0)
    # entrance
    with wall(m, 3.15, 0, z, "E"):
        m.box((0.14, 4.6, 2.9), (0.02, 0, 1.5), "glass", bevel=0)
        for t in (-2.3, -1.15, 0, 1.15, 2.3):
            m.box((0.2, 0.10, 2.9), (0.06, t, 1.5), "tank_white", bevel=0)
        m.box((3.4, 6.4, 0.34), (1.7, 0, 3.4), "slab", bevel=0.05)
        m.box((3.44, 6.44, 0.10), (1.7, 0, 3.62), "team2", bevel=0)
        m.box((0.45, 0.45, 3.3), (3.0, 2.7, 1.65), "slab", bevel=0.04, mirror=True)
        m.box((3.6, 5.6, 0.12), (1.8, 0, 0.06), "slab_dark", bevel=0.02)
        m.box((0.4, 1.2, 0.1), (1.7, 0, 3.2), "lamp", bevel=0)
    twalls(m, 8.4, -11, 8.4, -4.6, z)
    twalls(m, 8.4, 4.6, 8.4, 11, z)
    patch(m, 7.6, 7.2, 7.6, 0, z + 0.02)
    line(m, 4.2, 0.14, 6.8, 0, z)
    m.box((1.7, 1.7, 2.5), (10.4, 5.4, z + 1.25), "sheet_white", bevel=0.04)
    m.box((1.74, 1.3, 0.8), (10.4, 5.4, z + 1.75), "window", bevel=0)
    m.box((2.1, 2.1, 0.16), (10.4, 5.4, z + 2.6), "sheet_dark", bevel=0.02)
    m.box((0.12, 7.4, 0.12), (10.8, 0.4, z + 1.1), "steam_white", bevel=0)
    for i in range(5):
        m.box((0.14, 0.7, 0.14), (10.8, -2.8 + i * 1.5, z + 1.1), "band_red", bevel=0)
    m.box((0.3, 0.3, 1.2), (10.8, 4.2, z + 0.6), "band_yellow", bevel=0.03)
    generator(m, -9.6, -10.6, z)
    tank_h(m, -4.6, -10.6, z, 0.75, 3.6)
    lorry(m, 1.0, 10.4, z, 180)
    crates(m, 6.6, -8.8, z, 20)
    crates(m, 6.4, -10.4, z, -10)
    flagpole(m, 10.4, -3.6, z, 9)
    lamp_post(m, 11, -11, z, 6, 135)
    lamp_post(m, 11, 11, z, 6, 225)
    lamp_post(m, -11, -11, z, 6, 45)


@model("power", longest=4)
def power(m, n):
    """Power station: boiler house with two chimneys, turbine hall, transformers and the first pylon of the line."""
    z = yard(m, 20, 20)
    shed(m, 14, 6.6, 6.2, -1.6, -5.6, z, "sheet_tan", "sheet_dark", lights=5, vents=5)
    with wall(m, -1.6, -8.9, z, "S"):
        window_band(m, -6.2, 6.2, 4.2, 1.5, parts=9)
        entry(m, -4.6)
    with wall(m, 5.4, -5.6, z, "E"):
        gate(m, 0, 3.0, 3.4)
    m.box((6.6, 7.6, 11.6), (-5.4, 2.2, z + 5.8), "sheet_blue", bevel=0.04)
    m.box((6.8, 7.8, 1.0), (-5.4, 2.2, z + 0.5), "slab", bevel=0.03)
    m.box((6.9, 7.9, 0.3), (-5.4, 2.2, z + 11.7), "steel", bevel=0.03)
    m.box((3.4, 5.4, 1.5), (-5.4, 2.2, z + 12.5), "sheet_dark", bevel=0.05)
    m.box((3.6, 5.6, 0.14), (-5.4, 2.2, z + 13.3), "steel", bevel=0)
    badge(m, -5.4, 2.2, z + 13.4, 2.2, 2.2)
    for f in range(4):
        m.box((7.7, 0.9, 0.08), (-5.4, 6.4, z + 2.6 + f * 2.6), "steel", bevel=0)
        m.box((7.7, 0.04, 0.05), (-5.4, 6.84, z + 3.5 + f * 2.6), "yellow", bevel=0)
        m.box((3.0, 0.06, 0.12), (-6.0, 6.6, z + 1.35 + f * 2.6), "steel", bevel=0, rot=(0, -41 if f % 2 else 41, 0))
        m.box((0.10, 5.2, 0.9), (-2.06, 2.2, z + 3.6 + f * 2.3), "dark", bevel=0)
        for px in (-9.2, -5.4, -1.6):
            m.box((0.08, 0.08, 0.9), (px, 6.84, z + 3.05 + f * 2.6), "yellow", bevel=0)
    chimney(m, -8.0, 8.2, z, 0.85, 17.5)
    chimney(m, -4.8, 8.2, z, 0.85, 17.5)
    for px in (-8.0, -4.8):
        m.box((1.1, 1.8, 1.1), (px, 6.9, z + 8.4), "sheet", bevel=0.04)
    pipe(m, [(-2.0, 0.4, z + 8.4), (0.8, 0.4, z + 8.4), (0.8, -4.6, z + 8.4)], 0.30, "pipe")
    pipe(m, [(-2.0, 1.6, z + 7.4), (1.6, 1.6, z + 7.4), (1.6, -4.4, z + 7.4)], 0.22, "copper")
    for y in (-1.6, 1.4):
        m.box((0.14, 0.14, 8.0), (1.2, y, z + 4.0), "steel", bevel=0)
    # transformer yard with its portal
    patch(m, 9.0, 9.6, 5.2, 4.6, z + 0.01, "gravel")
    for i in range(2):
        with m.at(4.2, 2.6 + i * 4.4, z):
            m.box((2.6, 1.7, 2.1), (0, 0, 1.25), "tank_grey", bevel=0.06)
            m.box((3.0, 2.1, 0.2), (0, 0, 0.1), "slab", bevel=0.02)
            for j in range(7):
                m.box((0.10, 0.55, 1.6), (-1.0 + j * 0.33, 1.08, 1.25), "box_grey", bevel=0)
            for j in range(7):
                m.box((0.10, 0.55, 1.6), (-1.0 + j * 0.33, -1.08, 1.25), "box_grey", bevel=0)
            m.cyl(0.32, 1.7, (-0.5, 0, 2.75), "tank_grey", "x", seg=14, bevel=0.04)
            for k in (-0.2, 0.4, 1.0):
                insulator(m, k, 0.0, 2.3 if k > 0.2 else 2.95, 1.0)
    for y in (0.6, 9.0):
        m.box((0.20, 0.20, 6.4), (7.4, y, z + 3.2), "steel", bevel=0)
    m.box((0.24, 8.6, 0.24), (7.4, 4.8, z + 6.4), "steel", bevel=0)
    for i in range(6):
        y = 1.5 + i * 1.35
        insulator(m, 7.4, y, z + 5.2, 1.05)
        m.cyl(0.022, 3.1, (6.0, y, z + 4.6), "wire", "x", seg=4, rot=(0, -24, 0))
    lattice(m, 9.0, 8.8, z, 13, 1.7, 0.45, bays=6, t=0.09)
    for i in range(3):
        m.box((0.14, 4.6 - i * 0.9, 0.14), (9.0, 8.8 - 0.0, z + 9.4 + i * 1.7), "steel", bevel=0)
    for i in range(3):
        for s in (-1, 1):
            insulator(m, 9.0, 8.8 + s * (2.1 - i * 0.45), z + 8.5 + i * 1.7, 0.85)
    tank_v(m, 8.0, -8.0, z, 1.25, 3.0)
    pipe(m, [(6.9, -8.0, z + 0.4), (5.6, -8.0, z + 0.4)], 0.1, "band_yellow")
    lamp_post(m, 9.4, -3.6, z, 6, 180)
    fence(m, 9.6, 10.2, z, 0, 1.9, 5.2, 4.8)


@model("reactor", longest=6)
def reactor(m, n):
    """Nuclear power station: two cooling towers with their steam, the concrete dome of the reactor, a turbine hall."""
    z = yard(m, 32, 28)
    for y in (6.8, -6.8):
        with m.at(-9.0, y, z):
            m.hull(
                [(1.4, 5.9, 5.9, 5.9, 0), (5, 4.9, 4.9, 4.9, 0), (10, 4.0, 4.0, 4.0, 0), (14.5, 3.75, 3.75, 3.75, 0), (19, 4.05, 4.05, 4.05, 0)],
                "slab",
                seg=36,
                fine=3,
                axis="z",
                cap=False,
            )
            m.cyl(3.98, 0.10, (0, 0, 18.4), "hole", seg=36)
            m.cyl(4.12, 0.35, (0, 0, 18.9), "slab_dark", seg=36, cap=False)
            m.cyl(6.3, 0.5, (0, 0, 0.2), "slab_dark", seg=36)
            m.cyl(5.7, 0.1, (0, 0, 0.5), "water", seg=36)
            for i in range(24):
                a = math.tau * i / 24
                m.box((0.22, 0.22, 1.7), (math.cos(a) * 5.95, math.sin(a) * 5.95, 0.95), "slab", bevel=0, rot=(0, 0, math.degrees(a)))
                m.box((0.16, 0.16, 1.9), (math.cos(a + 0.13) * 5.95, math.sin(a + 0.13) * 5.95, 0.95), "slab", bevel=0, rot=(34, 0, math.degrees(a)))
            m.mark("steam", (0, 0, 19.2))
            m.mark("beacon", (4.1, 0, 19.2))
    # reactor building
    with m.at(4.4, 5.8, z):
        m.cyl(4.3, 8.4, (0, 0, 4.2), "slab", seg=40)
        m.ball(4.3, (0, 0, 8.4), "slab", scale=(1, 1, 0.72), seg=36, half=True)
        m.cyl(4.42, 0.45, (0, 0, 8.35), "slab_dark", seg=40)
        m.cyl(4.42, 0.3, (0, 0, 2.6), "slab_dark", seg=40)
        for i in range(8):
            m.box((0.55, 0.5, 8.4), (math.cos(i * math.tau / 8) * 4.3, math.sin(i * math.tau / 8) * 4.3, 4.2), "slab", bevel=0.03, rot=(0, 0, i * 45))
        m.cyl(0.5, 0.5, (0, 0, 11.6), "steel", seg=14)
        m.cyl(1.3, 0.3, (4.5, 0, 1.6), "steel", "x", seg=20)
        m.cyl(1.05, 0.4, (4.5, 0, 1.6), "band_yellow", "x", seg=20)
        m.box((0.06, 1.6, 1.6), (4.45, 0, 5.4), "team2", bevel=0)
    block(m, 5.4, 7.0, 6.6, 11.6, 7.0, z, "slab_tan", 2, 3, 4, seed=2)
    m.box((4.0, 3.2, 5.0), (8.4, 6.0, z + 2.5), "slab", bevel=0.05)
    # turbine hall, stack, transformers
    shed(m, 16, 7.6, 7.4, 5.6, -5.4, z, "sheet_blue", "sheet_dark", lights=6, vents=5)
    with wall(m, 5.6, -9.2, z, "S"):
        window_band(m, -7.2, 7.2, 5.2, 1.4, parts=11)
    with wall(m, 13.6, -5.4, z, "E"):
        gate(m, 0, 4.0, 4.4)
    chimney(m, 0.2, 0.6, z, 0.5, 21, "steam_white", 3, "none")
    for i in range(3):
        pipe(m, [(2.0 + i * 1.3, 2.0, z + 3.4 + i * 0.5), (2.0 + i * 1.3, -1.8, z + 3.4 + i * 0.5)], 0.26, "pipe")
    pipe(m, [(-3.0, 6.8, z + 0.8), (0.2, 6.8, z + 0.8)], 0.42, "pipe")
    pipe(m, [(-3.0, -6.8, z + 0.8), (-1.8, -6.8, z + 0.8), (-1.8, -5.4, z + 0.8)], 0.42, "pipe")
    for i in range(3):
        with m.at(1.4 + i * 4.2, -11.4, z):
            m.box((2.4, 1.6, 1.9), (0, 0, 1.1), "tank_grey", bevel=0.06)
            for j in range(6):
                m.box((0.10, 0.5, 1.5), (-0.9 + j * 0.36, -1.0, 1.1), "box_grey", bevel=0)
            for k in (-0.7, 0, 0.7):
                insulator(m, k, 0, 2.05, 0.9)
    m.box((12, 0.16, 0.16), (5.6, -12.8, z + 5.2), "steel", bevel=0)
    for x in (-0.4, 5.6, 11.6):
        m.box((0.16, 0.16, 5.2), (x, -12.8, z + 2.6), "steel", bevel=0)
    for i in range(9):
        insulator(m, 0.6 + i * 1.25, -12.8, z + 4.2, 0.95)
    fence(m, 32, 28, z, 0.2, 2.4)
    tank_v(m, 14.0, 1.4, z, 1.2, 3.6)
    light_mast(m, 14.6, -12.6, z, 11, 135)
    light_mast(m, 14.6, 12.4, z, 11, 225)
    flagpole(m, 14.6, 4.2, z, 8)


@model("logistics", longest=5)
def logistics(m, n):
    """Supply depot: warehouse with ramps, stacked containers, a yard crane."""
    z = yard(m, 24, 20)
    shed(m, 12.5, 9.4, 5.2, -4.9, -4.0, z, "sheet_tan", "sheet_dark", lights=4, vents=4)
    with wall(m, 1.35, -4.0, z, "E"):
        m.box((1.5, 8.8, 1.1), (0.75, 0, 0.55), "slab", bevel=0.04)
        m.box((2.2, 9.0, 0.14), (1.1, 0, 4.5), "sheet_dark", bevel=0.02, rot=(0, 7, 0))
        for y in (-2.9, 0, 2.9):
            with m.at(0, 0, 1.0):
                gate(m, y, 2.2, 2.7, marks=False)
            m.box((0.2, 0.5, 0.5), (1.52, y - 0.7, 0.7), "rubber", bevel=0.03)
            m.box((0.2, 0.5, 0.5), (1.52, y + 0.7, 0.7), "rubber", bevel=0.03)
        m.box((0.08, 5.0, 0.6), (0.12, 0, 5.4), "team2", bevel=0)
    lorry(m, 6.6, -6.9, z, 180 + 180)
    lorry(m, 6.6, -4.0, z, 0, load="sheet_green")
    block(m, 7.4, 5.0, 3.6, -7.2, 6.4, z, "slab_tan", 1, 4, 3, seed=2)
    stack = [
        ("box_red", "box_grey", "box_green"),
        ("box_orange", "sheet_blue", None),
        ("box_grey", "box_red", "sheet_tan"),
        ("box_green", None, None),
    ]
    for i, col in enumerate(stack):
        for k, c in enumerate(col):
            if c:
                container(m, 1.4 + (i % 2) * 6.4, 8.0 - (i // 2) * 2.7, z + k * 2.56, c)
    with m.part("crane", (10.4, 1.0, z)):
        m.cyl(0.5, 0.5, (10.4, 1.0, z + 0.25), "yellow", seg=16)
        m.box((0.7, 0.7, 9.0), (10.4, 1.0, z + 4.6), "yellow", bevel=0.05)
        m.box((1.5, 1.3, 1.5), (10.2, 1.0, z + 8.6), "glass", bevel=0.06)
        m.box((12.5, 0.5, 0.6), (5.6, 1.0, z + 9.9), "yellow", bevel=0.04)
        m.box((2.2, 1.0, 1.1), (12.2, 1.0, z + 9.6), "slab", bevel=0.05)
        m.box((0.3, 0.3, 2.0), (10.4, 1.0, z + 11.0), "yellow", bevel=0)
        for x, zz, L, q in ((6.6, z + 11.0, 7.8, -14), (11.6, z + 11.1, 2.6, 34)):
            m.cyl(0.03, L, (x, 1.0, zz), "wire", "x", seg=4, rot=(0, q, 0))
        m.cyl(0.03, 4.0, (2.6, 1.0, z + 7.7), "wire", seg=4)
        m.box((1.8, 0.5, 0.3), (2.6, 1.0, z + 5.6), "band_yellow", bevel=0.02)
    # forklift and pallets
    with m.at(4.2, 1.6, z, 30):
        m.box((1.7, 1.1, 0.8), (0, 0, 0.65), "yellow", bevel=0.08)
        m.box((0.1, 0.9, 2.3), (0.95, 0, 1.3), "dark", bevel=0)
        m.box((0.9, 0.12, 0.06), (1.45, 0.25, 0.25), "steel", bevel=0, mirror=True)
        m.box((1.1, 1.0, 0.08), (-0.1, 0, 2.05), "dark", bevel=0)
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.box((0.06, 0.06, 1.1), (sx * 0.45 - 0.1, sy * 0.45, 1.5), "dark", bevel=0)
        for sx in (-1, 1):
            m.cyl(0.28, 0.22, (sx * 0.55, 0.5, 0.28), "rubber", "y", seg=10, mirror=True)
    crates(m, 2.6, 1.0, z, 10)
    crates(m, -0.4, 1.8, z, -20)
    crates(m, -2.0, 1.7, z, 70)
    lamp_post(m, 11, -9.2, z, 7, 135)
    lamp_post(m, -11, 9.0, z, 6, 315)
    flagpole(m, 11.0, 8.6, z, 8)
    for i in range(0):
        line(m, 0.14, 5.6, 4.2 + i * 2.9, -5.6, z + 0.02, "band_yellow")


@model("derrick", longest=3)
def derrick(m, n):
    """Oil field: a nodding pump at the well, a drilling tower behind it, tanks and a gas flare."""
    z = yard(m, 8, 8, "gravel", rim="earth", margin=0.5)
    lattice(m, -1.9, 1.6, z + 1.4, 12.5, 2.7, 0.8, "steel", 6, 0.13)
    m.box((3.5, 3.5, 0.22), (-1.9, 1.6, z + 1.35), "steel", bevel=0.03)
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.box((0.26, 0.26, 1.4), (-1.9 + sx * 1.5, 1.6 + sy * 1.5, z + 0.7), "yellow", bevel=0.02)
    m.box((1.3, 1.3, 0.3), (-1.9, 1.6, z + 13.9), "yellow", bevel=0.04)
    m.cyl(0.07, 11.5, (-1.9, 1.6, z + 7.4), "chrome", seg=6)
    m.box((0.6, 0.5, 0.9), (-1.9, 1.6, z + 7.8), "band_yellow", bevel=0.05)
    m.box((1.0, 0.9, 1.5), (-0.6, 2.4, z + 2.2), "sheet_white", bevel=0.04)
    m.mark("beacon", (-1.9, 1.6, z + 14.3))
    m.box((1.32, 0.02, 0.8), (-1.9, 0.92, z + 12.9), "team2", bevel=0)
    m.box((5.0, 1.3, 0.35), (0.6, -1.5, z + 0.17), "slab", bevel=0.03)
    for s in (-1, 1):
        for q in (-1, 1):
            m.box((0.20, 0.20, 3.7), (0.7 + s * 0.62, -1.5 + q * 0.5, z + 2.0), "steel", bevel=0.02, rot=(-q * 7, -s * 19, 0))
    m.box((1.2, 1.0, 0.9), (-1.5, -1.5, z + 0.8), "box_green", bevel=0.05)
    m.cyl(0.62, 0.20, (-1.1, -1.5, z + 1.35), "dark", "y", seg=16)
    m.box((0.34, 1.0, 1.7), (-0.75, -1.5, z + 1.5), "band_yellow", bevel=0.05, rot=(0, 24, 0))
    with m.part("pump", (0.7, -1.5, z + 3.75)):
        m.box((4.6, 0.30, 0.46), (0.75, -1.5, z + 3.8), "yellow", bevel=0.04)
        m.prism([(0, -1.05), (0.5, -0.85), (0.68, 0), (0.5, 0.75), (0, 0.8)], 0.40, (2.85, -1.5, z + 3.8), "yellow", bevel=0.03)
        m.box((0.5, 0.7, 0.5), (-1.4, -1.5, z + 3.75), "steel", bevel=0.04)
        m.box((0.10, 0.10, 2.3), (-1.2, -1.05, z + 2.6), "steel", bevel=0)
        m.box((0.10, 0.10, 2.3), (-1.2, -1.95, z + 2.6), "steel", bevel=0)
        m.cyl(0.028, 2.6, (3.3, -1.5, z + 2.4), "chrome", seg=5)
    m.cyl(0.24, 1.1, (3.3, -1.5, z + 0.55), "rust", seg=12)
    for h in (0.5, 0.95):
        m.cyl(0.36, 0.10, (3.3, -1.5, z + h), "steel", seg=12)
    m.cyl(0.09, 0.8, (3.3, -1.1, z + 0.75), "band_red", "y", seg=8)
    pipe(m, [(3.3, -1.1, z + 0.45), (3.3, 1.0, z + 0.45), (2.6, 1.0, z + 0.45)], 0.10, "copper")
    tank_v(m, 1.9, 2.4, z, 0.95, 2.5, "tank_grey", False)
    m.cyl(0.10, 5.0, (3.3, 3.2, z + 2.5), "rust", seg=8)
    m.mark("flare", (3.3, 3.2, z + 5.0))
    barrel(m, 0.2, 3.2, z, "box_red")
    barrel(m, 0.85, 3.35, z, "box_green")


@model("trade", longest=4)
def trade(m, n):
    """Exchange: glass tower over a trading hall, prices running along the front."""
    z = yard(m, 20, 20, "slab")
    m.box((12.5, 13.5, 4.4), (-2.6, 0, z + 2.2), "slab", bevel=0.05)
    parapet(m, 12.6, 13.6, -2.6, 0, z + 4.4)
    for face, x, y, L in (("E", 3.65, 0, 12), ("N", -2.6, 6.75, 11), ("S", -2.6, -6.75, 11), ("W", -8.85, 0, 12)):
        with wall(m, x, y, z, face):
            m.box((0.12, L, 3.1), (0.02, 0, 1.75), "curtain", bevel=0)
            for i in range(9):
                m.box((0.36, 0.16, 4.2), (0.14, -L / 2 + L * i / 8, 2.1), "slab", bevel=0.02)
    m.box((8.0, 8.0, 12.6), (-3.4, 0, z + 10.6), "curtain", bevel=0.10)
    for i in range(7):
        m.box((8.18, 8.18, 0.16), (-3.4, 0, z + 4.6 + i * 2.1), "tank_white", bevel=0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.box((0.3, 0.3, 12.8), (-3.4 + sx * 3.98, sy * 3.98, z + 10.7), "tank_white", bevel=0.03)
    m.box((8.5, 8.5, 0.5), (-3.4, 0, z + 17.1), "slab", bevel=0.05)
    roof_clutter(m, 7, 7, -3.4, 0, z + 17.35, 3)
    badge(m, -3.4, 0, z + 17.38, 3, 3)
    m.antenna((-6.4, 3.0, z + 17.3), 4.5)
    m.mark("beacon", (-6.4, 3.0, z + 21.8))
    with wall(m, 3.65, 0, z, "E"):
        m.box((3.0, 9.4, 0.3), (1.6, 0, 3.7), "slab", bevel=0.04)
        m.box((0.30, 9.4, 1.1), (3.0, 0, 4.35), "dark", bevel=0.03)
        m.box((0.06, 9.0, 0.8), (3.17, 0, 4.35), "screen", bevel=0)
        for i in range(13):
            m.box(
                (0.05, 0.16, 0.14 + 0.34 * ((i * 7) % 5) / 4), (3.21, -4.1 + i * 0.68, 4.3), "green_lamp" if (i * 5) % 7 > 2 else "red_lamp", bevel=0
            )
        for t in (-4.2, -1.4, 1.4, 4.2):
            m.cyl(0.18, 3.6, (2.8, t, 1.8), "slab", seg=12)
    m.cyl(1.9, 0.5, (7.4, 0, z + 0.25), "slab_dark", seg=28, bevel=0.05)
    m.cyl(1.7, 0.05, (7.4, 0, z + 0.5), "water", seg=28)
    m.cyl(0.5, 1.1, (7.4, 0, z + 0.8), "slab", seg=14, r2=0.25)
    m.ball(0.62, (7.4, 0, z + 1.9), "gold", seg=16)
    for y in (-7.6, 7.6):
        m.box((3.4, 1.6, 0.5), (6.6, y, z + 0.25), "slab_dark", bevel=0.04)
        m.box((3.2, 1.4, 0.1), (6.6, y, z + 0.5), "turf", bevel=0)
        for i in range(3):
            m.ball(0.55, (5.6 + i, y, z + 0.95), "leaf", scale=(1, 1, 0.85), seg=8)
    for y in (-4.6, 4.6):
        flagpole(m, 9.0, y, z, 7.5)
    lamp_post(m, 9, 9, z, 5, 225)
    lamp_post(m, 9, -9, z, 5, 135)


# ---------------------------------------------------------------- troops
@model("barracks", longest=4)
def barracks(m, n):
    """Quarters for a company: a two-storey block, a corrugated hut, a watchtower and the drill ground."""
    z = yard(m, 20, 16, "gravel")
    patch(m, 8.4, 8.0, 4.6, -1.0, z + 0.01, "tarmac")
    for i in range(5):
        line(m, 0.1, 7.0, 1.8 + i * 1.4, -1.0, z + 0.02)
    block(m, 10.5, 5.6, 6.2, -4.2, 4.4, z, "slab_tan", 2, 6, 3, clutter=False)
    m.prism([(-3.1, 0), (3.1, 0), (0, 1.5)], 11.3, (-4.2, 4.4, z + 6.4), "sheet_green", bevel=0, rot=(0, 0, 90))
    m.box((11.4, 0.3, 0.16), (-4.2, 4.4, z + 7.9), "steel", bevel=0)
    with wall(m, 1.05, 4.4, z, "E"):
        entry(m, 0)
        m.box((0.08, 2.2, 0.9), (0.08, 0, 5.2), "team2", bevel=0)
    with wall(m, -4.2, 1.6, z, "S"):
        entry(m, -2.4)
        entry(m, 2.4)
    # round hut of ribbed steel
    with m.at(-4.6, -4.4, z):
        pts = [(math.cos(math.pi * i / 12) * 2.7, math.sin(math.pi * i / 12) * 2.9) for i in range(13)]
        m.prism(pts, 9.0, (0, 0, 0), "sheet_green", bevel=0, rot=(0, 0, 90))
        for i in range(9):
            m.prism([(p[0] * 1.015, p[1] * 1.015) for p in pts], 0.10, (-4.4 + i * 1.1, 0, 0), "steel", bevel=0, rot=(0, 0, 90))
        with m.at(4.5, 0, 0):
            gate(m, 0, 2.2, 2.2, marks=False)
        m.box((0.05, 1.2, 0.5), (4.53, 0, 2.55), "window", bevel=0)
        m.cyl(0.12, 1.0, (-2.6, 0.8, 3.1), "burnt", seg=8)
        m.mark("smoke", (-2.6, 0.8, 3.7))
    # watchtower
    with m.at(7.6, -5.8, z):
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.box((0.16, 0.16, 5.2), (sx * 0.85, sy * 0.85, 2.6), "wood", bevel=0, rot=(sy * 3, -sx * 3, 0))
        for s in (-1, 1):
            m.box((2.3, 0.08, 0.08), (0, s * 0.95, 2.4), "wood", bevel=0, rot=(0, 50 * s, 0))
        m.box((2.2, 2.2, 0.14), (0, 0, 5.2), "wood", bevel=0)
        for s in (-1, 1):
            m.box((2.2, 0.08, 0.9), (0, s * 1.06, 5.7), "sandbag", bevel=0.02)
        for s in (-1, 1):
            m.box((0.08, 2.2, 0.9), (s * 1.06, 0, 5.7), "sandbag", bevel=0.02)
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.box((0.1, 0.1, 2.1), (sx * 1.0, sy * 1.0, 6.2), "wood", bevel=0)
        m.box((2.8, 2.8, 0.12), (0, 0, 7.3), "sheet_green", bevel=0, top=(0.6, 0.6))
        m.cyl(0.2, 0.26, (1.1, 0.4, 6.4), "dark", "x", seg=12)
        m.cyl(0.16, 0.04, (1.25, 0.4, 6.4), "lamp", "x", seg=12)
        m.mark("light", (1.3, 0.4, 6.4))
        ladder(m, 0, 5.2)
    lorry(m, 4.6, 5.6, z, 0)
    m.box((3.2, 3.0, 0.1), (4.8, -6.2, z + 2.5), "net_green", bevel=0.03, rot=(5, 0, 0))
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.cyl(0.05, 2.5, (4.8 + sx * 1.5, -6.2 + sy * 1.4, z + 1.25), "wood", seg=5)
    crates(m, 4.4, -6.2, z)
    crates(m, 5.6, -6.4, z, 80)
    for i in range(3):
        m.box((0.14, 2.4, 0.14), (-9.2, -6 + i * 2.6, z + 0.7 + (i % 2) * 0.5), "wood", bevel=0)
    flagpole(m, 8.8, 0, z, 8.5)
    hesco(m, 9.2, 2.6, 9.2, 7.4, z, 1)
    hesco(m, 9.2, -2.2, 9.2, -4.4, z, 1)
    lamp_post(m, 2.2, 1.2, z, 6, 270)


@model("factory", longest=5)
def factory(m, n):
    """Tank works: old brick hall with a saw-tooth roof, a wide gate, an overhead crane."""
    z = yard(m, 28, 24)
    H = 7.2
    m.box((17.6, 14, H), (-3.6, -3.4, z + H / 2), "brick_red", bevel=0.03)
    m.box((17.8, 14.2, 0.9), (-3.6, -3.4, z + 0.45), "slab_dark", bevel=0.02)
    m.box((17.9, 14.3, 0.4), (-3.6, -3.4, z + H), "slab", bevel=0.03)
    saw_roof(m, 17.4, 13.8, 5, 2.3, -3.6, -3.4, z + H + 0.15)
    for face, y in (("N", 3.6), ("S", -10.4)):
        with wall(m, -3.6, y, z, face):
            for i in range(6):
                m.box((0.3, 0.55, H), (0.1, -8.5 + i * 3.4, H / 2), "brick_red", bevel=0.02)
            for i in range(5):
                m.box((0.10, 2.4, 3.6), (0.02, -6.8 + i * 3.4, 4.1), "window", bevel=0)
                for t in (-0.6, 0, 0.6):
                    m.box((0.13, 0.06, 3.6), (0.03, -6.8 + i * 3.4 + t, 4.1), "dark", bevel=0)
                for t in (-1.2, 0, 1.2):
                    m.box((0.13, 2.4, 0.06), (0.03, -6.8 + i * 3.4, 4.1 + t), "dark", bevel=0)
    with wall(m, 5.2, -3.4, z, "E"):
        gate(m, 0, 7.4, 5.6, "sheet_white")
        m.box((0.12, 8.6, 0.8), (0.12, 0, 6.75), "team2", bevel=0)
        m.box((0.5, 9.0, 0.12), (0.3, 0, 7.4), "slab", bevel=0.02)
    road(m, 8.4, 8.2, 9.4, -3.4, z + 0.01)
    for i in range(5):
        for s in (-1, 1):
            m.box((0.8, 0.28, 0.02), (5.9 + i * 1.6, -3.4 + s * 4.0, z + 0.05), "band_yellow" if i % 2 else "band_black", bevel=0)
    block(m, 12, 5.8, 6.4, -6.4, 8.0, z, "slab_tan", 2, 7, 3, seed=2, band=True)
    for x in (1.4, 3.4):
        chimney(m, x, 3.4 + 1.2, z, 0.62, 13.5, "brick_red", 0)
    # half-finished hull on its stand and the crane that lifts it
    with m.at(6.6, 8.2, z):
        m.box((4.6, 1.5, 0.4), (0, 0, 0.2), "steel", bevel=0.02)
        m.box((4.8, 2.0, 0.9), (0, 0, 1.0), "box_red", bevel=0.12, top=(0.86, 0.9))
        m.cyl(0.85, 0.2, (-0.2, 0, 1.5), "hole", seg=20)
        for i in range(6):
            m.cyl(0.32, 0.2, (-1.8 + i * 0.72, 1.1, 0.75), "dark", "y", seg=12, mirror=True)
    with m.part("crane", (11.8, 8.4, z)):
        m.cyl(0.6, 0.6, (11.8, 8.4, z + 0.3), "slab", seg=16)
        m.box((0.8, 0.8, 8.4), (11.8, 8.4, z + 4.4), "yellow", bevel=0.05)
        m.box((9.6, 0.55, 0.65), (8.6, 8.4, z + 8.9), "yellow", bevel=0.04)
        m.box((1.7, 0.95, 1.1), (12.9, 8.4, z + 8.6), "slab", bevel=0.05)
        m.box((1.2, 1.2, 1.4), (11.6, 8.4, z + 7.4), "glass", bevel=0.06)
        m.box((0.8, 0.8, 0.35), (6.0, 8.4, z + 8.5), "dark", bevel=0.04)
        m.cyl(0.03, 4.2, (6.0, 8.4, z + 6.3), "wire", seg=4)
        m.box((0.4, 0.3, 0.5), (6.0, 8.4, z + 4.2), "band_yellow", bevel=0.04)
    for i in range(4):
        m.cyl(0.2, 5.6, (9.8, 3.6 + i * 0.45, z + 0.22 + (i % 2) * 0.38), "steel", "x", seg=8)
    for i in range(4):
        m.box((2.6, 1.6, 0.12), (4.6, 5.4, z + 0.1 + i * 0.14), "steel", bevel=0, rot=(0, 0, i * 3))
    container(m, 9.6, -10.2, z, "sheet_blue")
    container(m, 9.6, -10.2, z + 2.56, "box_grey")
    tank_h(m, -10.4, 4.6 + 0.0, z, 0.7, 3.0)
    lamp_post(m, 13, -11, z, 7, 135)
    lamp_post(m, 13, 2.2, z, 7, 180)
    lamp_post(m, -13, 11, z, 7, 315)
    flagpole(m, 13, 11, z, 8.5)


@model("research", longest=4)
def research(m, n):
    """Laboratories: white panels and glass, a test dome, cold gas tanks, and a bunker door nobody talks about."""
    z = yard(m, 20, 20, "slab")
    m.box((9.4, 13.4, 4.2), (-4.0, 0, z + 2.1), "tank_white", bevel=0.06)
    m.box((9.0, 9.4, 3.6), (-4.4, -1.4, z + 6.0), "tank_white", bevel=0.06)
    parapet(m, 9.5, 13.5, -4.0, 0, z + 4.2, "tank_white")
    parapet(m, 9.1, 9.5, -4.4, -1.4, z + 7.8, "tank_white")
    for face, x, y, L, q in (
        ("E", 0.70, 0, 12.4, 2.4),
        ("N", -4.0, 6.7, 8.4, 2.4),
        ("S", -4.0, -6.7, 8.4, 2.4),
        ("W", -8.7, 0, 12.4, 2.4),
        ("E", 0.10, -1.4, 8.6, 6.3),
        ("N", -4.4, 3.3, 8.2, 6.3),
        ("S", -4.4, -6.1, 8.2, 6.3),
    ):
        with wall(m, x, y, z, face):
            m.box((0.12, L, 1.7), (0.02, 0, q), "curtain_dark", bevel=0)
            m.box((0.4, L + 0.5, 0.10), (0.18, 0, q + 0.95), "tank_white", bevel=0)
    with wall(m, 0.7, 4.4, z, "E"):
        m.box((1.6, 3.2, 0.16), (0.8, 0, 3.0), "tank_white", bevel=0.03)
        m.box((0.16, 2.2, 2.6), (0.04, 0, 1.4), "glass", bevel=0)
        m.box((0.06, 2.6, 0.36), (1.62, 0, 3.0), "team2", bevel=0)
    roof_clutter(m, 8, 8, -4.4, -1.4, z + 7.85, 1)
    lattice(m, -7.4, 5.0, z + 4.2, 7.5, 1.0, 0.4, bays=5, t=0.07)
    m.mark("beacon", (-7.4, 5.0, z + 12))
    dish(m, -3.6, 5.0, z + 4.25, 0.95, 46, 60, "dish")
    # test dome with its ring
    with m.at(5.6, 4.6, z):
        m.cyl(3.5, 1.5, (0, 0, 0.75), "slab", seg=36, bevel=0.05)
        m.ball(3.3, (0, 0, 1.5), "steam_white", scale=(1, 1, 0.9), seg=32, half=True)
        for a in (0.3, 0.65, 1.0):
            m.cyl(3.32 * math.cos(a), 0.06, (0, 0, 1.5 + math.sin(a) * 2.98), "tank_grey", seg=32)
        for i in range(10):
            m.box(
                (0.4, 0.9, 1.0),
                (math.cos(i * math.tau / 10) * 3.6, math.sin(i * math.tau / 10) * 3.6, 0.8),
                "tank_grey",
                bevel=0.05,
                rot=(0, 0, i * 36),
            )
        m.cyl(0.4, 0.4, (0, 0, 4.5), "screen", seg=16)
    # high-voltage tower
    with m.at(7.4, -2.6, z):
        m.cyl(1.1, 0.4, (0, 0, 0.2), "slab_dark", seg=20)
        for i in range(9):
            m.cyl(0.55 - 0.03 * i, 0.16, (0, 0, 0.7 + i * 0.42), "insulator", seg=18, r2=0.36)
        m.cyl(0.30, 4.2, (0, 0, 2.4), "steel", seg=12)
        m.ball(1.05, (0, 0, 5.0), "chrome", scale=(1, 1, 0.42), seg=22)
        m.ball(0.45, (0, 0, 5.5), "chrome", seg=14)
    for i in range(3):
        tank_v(m, 2.8 + i * 2.0, -7.6, z, 0.75, 3.8, "steam_white", False)
        pipe(m, [(2.8 + i * 2.0, -6.8, z + 3.2), (2.8 + i * 2.0, -6.0, z + 3.2)], 0.08)
    pipe(m, [(0.8, -6.0, z + 3.2), (6.9, -6.0, z + 3.2)], 0.11, "pipe")
    with m.at(3.6, -3.4, z):
        m.prism([(-1.6, 0), (1.9, 0), (1.3, 1.9), (-1.6, 1.9)], 3.0, (0, 0, 0), "slab_dark", bevel=0.08)
        m.box((0.14, 2.0, 1.6), (1.70, 0, 0.85), "steel", bevel=0.03, rot=(0, -17, 0))
        for i in range(4):
            m.box((0.05, 0.28, 1.5), (1.80, -0.8 + i * 0.54, 0.85), "band_yellow" if i % 2 else "band_black", bevel=0, rot=(0, -17, 0))
        m.box((0.1, 0.5, 0.16), (1.45, 0, 1.85), "red_lamp", bevel=0)
    flagpole(m, 9.0, 0.6, z, 7.5)
    lamp_post(m, 9, 9, z, 5, 225)
    lamp_post(m, 9, -9, z, 5, 135)
    lamp_post(m, -9, 9, z, 5, 315)


# ---------------------------------------------------------------- air base and shipyard
def hangar(m, x, y, z, W, D, H, turn=0, number="1", color="sheet", roof="sheet_dark"):
    """Aircraft hangar with an arched roof; its sliding doors stand half open. The opening looks to +X."""
    side = H * 0.42
    arc = (
        [(-W / 2, 0), (-W / 2, side)]
        + [(-math.cos(math.pi * i / 14) * W / 2, side + math.sin(math.pi * i / 14) * (H - side)) for i in range(1, 14)]
        + [(W / 2, side), (W / 2, 0)]
    )
    with m.at(x, y, z, turn):
        m.prism(arc, D, (0, 0, 0), roof, bevel=0, rot=(0, 0, 90))
        m.box((D - 0.1, W + 0.12, side), (0, 0, side / 2), color, bevel=0.02)
        m.box((D + 0.1, W + 0.3, 0.7), (0, 0, 0.35), "slab", bevel=0.02)
        for i in range(7):
            m.prism([(p[0] * 1.012, p[1] * 1.012) for p in arc], 0.16, (-D / 2 + 0.1 + (D - 0.2) * i / 6, 0, 0), "steel", bevel=0, rot=(0, 0, 90))
        # front: arched wall, dark inside, door leaves on their rails
        inner = [(p[0] * 0.965, p[1] * 0.965) for p in arc]
        m.prism(inner, 0.10, (D / 2 + 0.04, 0, 0), color, bevel=0, rot=(0, 0, 90))
        dh = side + (H - side) * 0.42
        m.box((0.12, W * 0.84, dh), (D / 2 + 0.06, 0, dh / 2), "hole", bevel=0)
        m.box((0.5, W * 0.94, 0.36), (D / 2 + 0.22, 0, dh + 0.12), "steel", bevel=0.02)
        for t in (-0.36, -0.225, 0.225, 0.36):
            pw = W * 0.142
            m.box((0.12, pw, dh), (D / 2 + (0.20 if abs(t) > 0.3 else 0.36), t * W, dh / 2), "sheet_white", bevel=0.02)
            m.box((0.05, pw * 0.5, 0.7), (D / 2 + (0.28 if abs(t) > 0.3 else 0.44), t * W, dh * 0.68), "window", bevel=0)
            m.box((0.05, pw * 0.96, 0.3), (D / 2 + (0.28 if abs(t) > 0.3 else 0.44), t * W, 0.4), "band_yellow", bevel=0)
        m.box((0.08, W * 0.30, 1.1), (D / 2 + 0.14, 0, dh + 1.1), "team2", bevel=0)
        with m.at(D / 2 + 0.20, 0, dh + 1.1, 0):
            for ch in number:
                for s in m.DIGITS[ch]:
                    m.box(
                        (0.02, 0.5 if s in "agd" else 0.12, 0.12 if s in "agd" else 0.42),
                        (
                            0,
                            {"a": 0, "g": 0, "d": 0, "b": 0.2, "c": 0.2, "e": -0.2, "f": -0.2}[s],
                            {"a": 0.4, "g": 0, "d": -0.4, "b": 0.2, "c": -0.2, "e": -0.2, "f": 0.2}[s],
                        ),
                        "steam_white",
                        bevel=0,
                    )
        for t in (-0.25, 0.25):
            m.box((D * 0.7, 1.2, 0.3), (0, t * W, H * 0.90), "steel", bevel=0.02, rot=(-t * 52, 0, 0))
        m.box((D * 0.66, 2.4, 2.9), (-D * 0.08, W / 2 + 1.2, 1.45), "slab_tan", bevel=0.03)
        m.box((D * 0.7, 2.8, 0.16), (-D * 0.08, W / 2 + 1.25, 2.98), "sheet_dark", bevel=0)
        with m.at(-D * 0.08, W / 2 + 2.4, 0, 90):
            window_row(m, -D * 0.28, D * 0.28, 1.7, 3)
            entry(m, 0, canopy=False)


@model("airbase", longest=9)
def airbase(m, n):
    """Runway in the back (y = +15.6), taxiway, eight stands (y = -7.3), two hangars and the tower. Positions follow AirSystem.FrameOf."""
    m.box((103.6, 51.6, 1.14), (0, 0, -0.43), "gravel", bevel=0.10)
    z = 0.16
    m.box((102.6, 50.6, 0.06), (0, 0, z), "turf", bevel=0)
    z = 0.20
    ry = 15.6
    # runway
    m.box((101, 14.4, 0.04), (0, ry, z - 0.01), "gravel", bevel=0)
    m.box((100, 12.6, 0.05), (0, ry, z), "tarmac", bevel=0)
    t = z + 0.03
    for s in (-1, 1):
        line(m, 97, 0.22, 0, ry + s * 5.6, t - 0.02)
        for i in range(8):
            if i not in ():
                line(m, 4.6, 0.62, s * 46.2, ry - 4.55 + i * 1.3, t - 0.02)
        for q in (-1, 1):
            line(m, 3.4, 0.9, s * 27, ry + q * 2.9, t - 0.02)
        for q in (-1, 1):
            for k in (0, 1):
                line(m, 2.6, 0.30, s * 21, ry + q * (2.5 + k * 0.55), t - 0.02)
        for i in range(4):
            patch(m, 13 + i * 2.6, 0.34, s * (25 - i * 0.8), ry - 1.9 + i * 1.22 + (i % 2) * 0.3, t - 0.012, "band_black")
    m.digits("09", -40.0, ry, t + 0.004, 3.8)
    m.digits("27", 40.0, ry, t + 0.004, 3.8, 180)
    for i in range(9):
        line(m, 4.2, 0.28, -31 + i * 7.75, ry, t - 0.015)
    for i in range(18):
        for s in (-1, 1):
            m.box((0.16, 0.16, 0.16), (-49 + i * 5.76, ry + s * 6.7, z + 0.08), "lamp", bevel=0)
    for s, c in ((-1, "green_lamp"), (1, "red_lamp")):
        for i in range(9):
            m.box((0.16, 0.16, 0.14), (s * 50.4, ry - 5 + i * 1.25, z + 0.08), c, bevel=0)
    for i in range(4):
        m.box((0.5, 0.3, 0.3), (-33, ry - 8.4 - i * 0.7, z + 0.2), "band_red" if i < 2 else "steam_white", bevel=0.03)
    # taxiway with three links to the runway
    m.box((99, 5.6, 0.05), (0, 1.9, z), "tarmac", bevel=0)
    line(m, 96, 0.16, 0, 1.9, t - 0.02, "band_yellow")
    for x in (-46.4, 3.0, 46.4):
        m.box((5.6, 5.8, 0.05), (x, 7.0, z), "tarmac", bevel=0)
        line(m, 0.16, 12, x, 7.4, t - 0.015, "band_yellow")
        for k in (0, 1):
            line(m, 4.6, 0.14, x, 8.0 + k * 0.4, t - 0.012, "band_yellow")
    # apron and stands
    m.box((101.6, 24.2, 0.05), (0, -13.0, z + 0.002), "apron", bevel=0)
    t = z + 0.032
    for i in range(8):
        x = -45.57 + 79.38 * (i + 0.5) / 8
        line(m, 0.14, 13.0, x, -5.2, t - 0.02, "band_yellow")
        line(m, 1.6, 0.14, x, -10.4, t - 0.018, "band_yellow")
        line(m, 0.10, 11.2, x - 4.96, -7.6, t - 0.02)
        m.digits(str(i + 1), x + 3.2, -12.0, t + 0.001, 1.5, 90, "band_yellow", 0.14)
        m.cyl(0.16, 0.03, (x + 1.5, -7.2, t), "steel", seg=8)
        patch(m, 1.6, 3.2, x, -6.4, t - 0.014, "tarmac")
        if i % 2:
            m.box((1.3, 0.7, 0.7), (x + 4.0, -12.9, z + 0.45), "band_yellow", bevel=0.05)
            m.box((0.9, 0.5, 0.3), (x + 4.0, -12.9, z + 0.95), "dark", bevel=0.03)
    line(m, 0.10, 11.2, -45.57 + 79.38 + 0.0, -7.6, t - 0.02)
    hangar(m, -35.0, -20.0, z, 21, 10.4, 8.6, 90, "1")
    hangar(m, -9.6, -20.0, z, 21, 10.4, 8.6, 90, "2", "sheet_tan")
    # squadron building, fuel, fire station
    block(m, 13, 6.4, 6.0, 11.6, -21.4, z, "slab_tan", 2, 6, 3, seed=1, band=True)
    for i in range(2):
        tank_v(m, 23.6 + i * 4.6, -22.4, z, 1.9, 3.6)
    m.box((10.4, 6.0, 0.5), (25.9, -22.4, z + 0.1), "slab_dark", bevel=0.05)
    pipe(m, [(23.6, -20.4, z + 0.5), (23.6, -17.6, z + 0.5), (30.4, -17.6, z + 0.5)], 0.13, "band_yellow")
    lorry(m, 24.6, -15.4, z, 180, "tank_grey", "tank")
    # control tower
    with m.at(42.4, -19.6, z):
        block(m, 9.0, 8.4, 4.4, 0, 0, 0, "slab_tan", 1, 4, 4, clutter=False)
        o = [(1.7, 0.7), (0.7, 1.7), (-0.7, 1.7), (-1.7, 0.7), (-1.7, -0.7), (-0.7, -1.7), (0.7, -1.7), (1.7, -0.7)]
        m.plan(o, 10.4, (0, 0, 4.2), "slab", bevel=0.05, top=0.88)
        for i in range(4):
            m.box((0.05, 0.7, 0.9), (1.62 - 0.02 * i, 0, 6.0 + i * 2.2), "window", bevel=0)
        m.plan([(a * 1.55, b * 1.55) for a, b in o], 0.9, (0, 0, 14.0), "slab", bevel=0.05, top=1.25)
        m.plan([(a * 1.75, b * 1.75) for a, b in o], 2.1, (0, 0, 14.95), "glass", bevel=0, top=1.18)
        for i in range(8):
            a = math.radians(22.5 + 45 * i)
            m.box((0.13, 0.13, 2.3), (math.cos(a) * 3.48, math.sin(a) * 3.48, 16.0), "tank_white", bevel=0, rot=(0, 13.5, math.degrees(a)))
        m.plan([(a * 2.25, b * 2.25) for a, b in o], 0.4, (0, 0, 17.05), "slab", bevel=0.06)
        m.cyl(3.6, 0.05, (0, 0, 15.0), "steel", seg=24)
        for i in range(0):
            m.cyl(0.03, 0.8, (math.cos(i * math.tau / 16) * 3.5, math.sin(i * math.tau / 16) * 3.5, 15.3), "steel", seg=4)
        badge(m, 0, 0, 17.47, 2.4, 2.4)
        m.antenna((1.6, 1.6, 17.4), 3.6)
        m.antenna((-1.8, 1.2, 17.4), 2.8)
        m.antenna((-1.2, -1.9, 17.4), 3.2)
        m.mark("beacon", (1.6, 1.6, 21))
        with m.part("spinner", (0, 0, 17.5)):
            m.cyl(0.16, 1.0, (0, 0, 18.0), "steel", seg=8)
            m.box((0.35, 3.6, 0.8), (0.1, 0, 18.9), "steam_white", bevel=0.06, rot=(0, -12, 0))
            m.box((0.5, 0.3, 0.3), (0.7, 0, 18.4), "dark", bevel=0.03)
    with m.at(33.6, -21.4, z):
        m.box((5.6, 6.4, 4.2), (0, 0, 2.1), "brick_red", bevel=0.03)
        m.box((5.9, 6.7, 0.3), (0, 0, 4.3), "slab", bevel=0.03)
    with m.at(33.6, -18.2, z, 90):
        for y in (-1.35, 1.35):
            gate(m, y, 2.1, 3.0, "box_red", marks=False)
    # small vehicles, bomb trolleys, lights, wind sock, fence
    with m.at(-22.4, -14.2, z, 90):
        m.box((2.6, 1.3, 0.22), (0, 0, 0.5), "band_yellow", bevel=0.03)
        for sx in (-1, 1):
            m.cyl(0.24, 0.16, (sx * 0.9, 0.62, 0.26), "rubber", "y", seg=10, mirror=True)
        for d in (-0.4, 0, 0.4):
            m.ordnance("bomb", (0, d, 0.82), 2.0, mirror=False)
    with m.at(2.6, -14.6, z, 70):
        m.box((2.6, 1.3, 0.22), (0, 0, 0.5), "band_yellow", bevel=0.03)
        for sx in (-1, 1):
            m.cyl(0.24, 0.16, (sx * 0.9, 0.62, 0.26), "rubber", "y", seg=10, mirror=True)
        m.ordnance("medium", (0, 0, 0.95), 3.2, mirror=True)
        m.ordnance("guided", (0, 0.4, 0.85), 2.6)
    with m.at(16, -14.8, z, 180):
        m.box((2.4, 1.5, 0.8), (0, 0, 0.7), "band_yellow", bevel=0.1)
        m.box((0.9, 1.3, 0.7), (-0.4, 0, 1.4), "glass", bevel=0.08)
        for sx in (-1, 1):
            m.cyl(0.36, 0.26, (sx * 0.75, 0.7, 0.36), "rubber", "y", seg=12, mirror=True)
    lorry(m, 48.2, -12.4, z, 90)
    for x in (-47.6, -22.4, 3.4, 30.0):
        light_mast(m, x, -14.4, z, 13, 90)
    m.cyl(0.06, 4.6, (-22, 8.0, z + 2.3), "steam_white", seg=6)
    for i in range(5):
        m.cyl(
            0.36 - i * 0.05,
            0.5,
            (-21.6 + i * 0.5, 8.0, z + 4.5 - i * 0.06),
            "box_orange" if i % 2 == 0 else "steam_white",
            "x",
            seg=12,
            r2=0.31 - i * 0.05,
        )
    for x0, y0, x1, y1 in ((-51.4, -25.4, 51.4, -25.4), (-51.4, -25.4, -51.4, -1.5), (51.4, -25.4, 51.4, -1.5)):
        L = math.dist((x0, y0), (x1, y1))
        k = round(L / 4)
        with m.at(x0, y0, z, math.degrees(math.atan2(y1 - y0, x1 - x0))):
            for i in range(k + 1):
                m.cyl(0.045, 2.2, (L * i / k, 0, 1.1), "steel", seg=5)
            for q in (0.5, 1.1, 1.65, 2.15):
                m.box((L, 0.018, 0.022), (L / 2, 0, q), "wire", bevel=0)
    flagpole(m, 36.8, -14.6, z, 9)


@model("shipyard", longest=6)
def shipyard(m, n):
    """Dock with a gantry crane above the basin, workshops behind it."""
    m.box((27.8, 23.8, 1.5), (0, 0, -0.35), "slab", bevel=0.12)
    z = 0.42
    m.box((27.0, 23.0, 0.05), (0, 0, z), "apron", bevel=0)
    z += 0.03
    shed(m, 13.0, 8.6, 7.0, -6.6, -6.4, z, "sheet_blue", "sheet_dark", lights=5, vents=4)
    with wall(m, -0.1, -6.4, z, "E"):
        gate(m, 0, 5.4, 5.4)
        m.box((0.1, 6.0, 0.8), (0.1, 0, 6.6), "team2", bevel=0)
    with wall(m, -6.6, -10.7, z, "S"):
        window_band(m, -5.8, 5.8, 5.0, 1.3, parts=9)
    block(m, 9.4, 5.6, 6.0, -8.2, 7.6, z, "slab_tan", 2, 5, 3, seed=2)
    # basin
    m.box((14.4, 7.6, 0.06), (6.8, 2.4, z + 0.01), "water", bevel=0)
    for s in (-1, 1):
        m.box((14.8, 0.55, 0.55), (6.6, 2.4 + s * 3.95, z + 0.15), "slab_dark", bevel=0.05)
    m.box((0.55, 8.4, 0.55), (-0.6, 2.4, z + 0.15), "slab_dark", bevel=0.05)
    for i in range(4):
        for s in (-1, 1):
            m.cyl(0.24, 0.55, (1.4 + i * 3.6, 2.4 + s * 4.6, z + 0.3), "dark", seg=10, r2=0.16)
    for i in range(4):
        for s in (-1, 1):
            m.box((0.10, 0.10, 1.3), (0.6 + i * 3.4, 2.4 + s * 3.62, z + 0.05), "rubber", bevel=0)
    # gantry crane on rails
    for s in (-1, 1):
        m.box((14, 0.14, 0.12), (6.8, 2.4 + s * 5.1, z + 0.05), "steel", bevel=0)
    for s in (-1, 1):
        for x in (5.2, 9.2):
            m.box(
                (0.62, 0.62, 11.0),
                (x + (0.5 if x < 7 else -0.5) * 0.5, 2.4 + s * 5.1, z + 5.7),
                "band_yellow",
                bevel=0.05,
                rot=(0, 3 if x < 7 else -3, 0),
            )
            m.box((1.0, 0.8, 0.7), (x, 2.4 + s * 5.1, z + 0.4), "dark", bevel=0.05)
        m.box((4.6, 0.5, 0.5), (7.2, 2.4 + s * 5.1, z + 3.2), "band_yellow", bevel=0.04)
    for x in (6.2, 8.2):
        m.box((0.6, 13.8, 1.3), (x, 2.4, z + 11.6), "band_yellow", bevel=0.05)
    m.box((2.8, 2.0, 1.2), (7.2, 3.4, z + 12.6), "tank_grey", bevel=0.06)
    m.box((1.5, 1.4, 1.5), (7.2, -1.8, z + 10.2), "glass", bevel=0.06)
    for d in (-0.5, 0.5):
        m.cyl(0.03, 5.4, (7.2 + d, 3.4, z + 9.2), "wire", seg=4)
    m.box((1.8, 0.6, 0.5), (7.2, 3.4, z + 6.4), "band_yellow", bevel=0.05)
    m.box((0.04, 5.0, 0.8), (8.54, 2.4, z + 11.6), "team2", bevel=0)
    m.mark("beacon", (7.2, 8.8, z + 12.6))
    for i in range(4):
        m.box((3.6, 2.2, 0.1), (10.6 + (i % 2) * 0.2, -6.6, z + 0.1 + i * 0.12), "rust", bevel=0)
    for i in range(4):
        m.cyl(0.26, 5.4, (10.4, -9.2 + i * 0.56, z + 0.26 + (i % 2) * 0.4), "rust", "x", seg=10)
    container(m, 4.2, -9.4, z, "box_red")
    crates(m, 4.0, -7.0, z, 20)
    lorry(m, 11.0, 9.8, z, 180)
    lamp_post(m, 13, -11, z, 8, 135)
    lamp_post(m, 1.2, 10.6, z, 8, 270)
    flagpole(m, -13, 11, z, 9)
    m.mark("smoke", (-11, -6.4, z + 8.8))


# ---------------------------------------------------------------- missiles
def rim(m, r0, r1, h, x, y, z, color, seg=40):
    """Ring with a hole in the middle: inner wall, top and outer wall."""
    import bmesh

    def build():
        bm = bmesh.new()
        rows = [
            [bm.verts.new((math.cos(math.tau * i / seg) * r, math.sin(math.tau * i / seg) * r, q)) for i in range(seg)]
            for r, q in ((r0, 0), (r0, h), (r1, h), (r1 + h * 0.15, 0))
        ]
        for a, b in zip(rows, rows[1:]):
            for i in range(seg):
                f = bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
                f.smooth = False
        bm.normal_update()
        for f in bm.faces:
            c = f.calc_center_median()
            up = f.normal.z
            out = f.normal.x * c.x + f.normal.y * c.y
            if (abs(up) > 0.7 and up < 0) or (abs(up) <= 0.7 and (out > 0) == (math.hypot(c.x, c.y) < r0 + 0.01)):
                f.normal_flip()
        return bm

    m._emit(build, (x, y, z), (0, 0, 0), color)


def bunker(m, x, y, z, turn=0, L=6.4, W=5.6):
    """Ammunition store under a mound of earth; its concrete front looks to +X."""
    with m.at(x, y, z, turn):
        m.hull(
            [(L / 2 - 0.3, W / 2, 2.7, 0.1, 0, 2.6), (-L * 0.2, W / 2 + 0.3, 2.7, 0.1, 0, 2.4), (-L / 2, W * 0.34, 0.5, 0.1, 0, 2.0)],
            "turf",
            seg=22,
            fine=3,
        )
        m.prism(
            [(-W / 2 - 0.7, 0), (W / 2 + 0.7, 0), (W / 2 - 0.3, 2.9), (-W / 2 + 0.3, 2.9)],
            0.5,
            (L / 2 - 0.1, 0, 0),
            "slab",
            bevel=0.05,
            rot=(0, 0, 90),
        )
        m.box((0.16, 2.4, 2.1), (L / 2 + 0.18, 0, 1.1), "sheet_green", bevel=0.03)
        m.box((0.5, 3.0, 0.3), (L / 2 + 0.3, 0, 2.35), "slab_dark", bevel=0.04)
        m.cyl(0.16, 0.7, (0, 0, 3.0), "steel", seg=10)
        for t in (-1.0, 1.0):
            m.box((0.05, 0.5, 2.0), (L / 2 + 0.27, t, 1.1), "band_yellow", bevel=0)


@model("missile_complex", longest=5)
def missile_complex(m, n):
    """Launch site: four sloping launchers with cruise missiles, eight upright shafts, stores under earth."""
    z = yard(m, 24, 24, "apron")
    fence(m, 24, 24, z)
    bunker(m, -7.6, 7.2, z)
    bunker(m, -7.6, 0.6, z)
    # upright shafts under armoured lids
    m.box((10.6, 6.4, 0.7), (4.6, 6.4, z + 0.35), "slab", bevel=0.08)
    m.box((10.0, 5.8, 0.1), (4.6, 6.4, z + 0.72), "slab_dark", bevel=0)
    for i in range(4):
        for k in range(2):
            x, y = 1.0 + i * 2.4, 5.1 + k * 2.6
            m.box((2.0, 2.0, 0.26), (x, y, z + 0.84), "tank_grey", bevel=0.07)
            m.cyl(0.72, 0.12, (x, y, z + 1.02), "steel", seg=22)
            m.cyl(0.5, 0.06, (x, y, z + 1.10), "tank_grey", seg=20)
            for sx in (-1, 1):
                for sy in (-1, 1):
                    m.box((0.22, 0.10, 0.05), (x + sx * 0.8, y + sy * 0.8, z + 0.99), "band_yellow", bevel=0)
            m.box((0.3, 1.2, 0.16), (x - 1.0, y, z + 0.95), "dark", bevel=0.02)
    # two launchers with four tubes each
    for y in (-3.4, -8.2):
        with m.at(3.6, y, z):
            m.box((6.6, 3.2, 0.4), (0, 0, 0.2), "slab", bevel=0.05)
            m.box((4.6, 2.4, 0.5), (-0.4, 0, 0.75), "olive_dark", bevel=0.05)
            for s in (-1, 1):
                m.box((0.4, 0.3, 2.6), (1.0, s * 0.95, 1.7), "steel", bevel=0.03, rot=(0, -14, 0))
            for s in (-1, 1):
                for k in (0, 1):
                    q = math.radians(28)
                    up = 2.0 + k * 1.02
                    cx, cz = 0.1 - math.sin(q) * k * 1.0, up
                    m.box((5.8, 0.94, 0.94), (cx, s * 0.52, cz), "olive", bevel=0.05, rot=(0, -28, 0))
                    ex, ez = cx + math.cos(q) * 2.92, cz + math.sin(q) * 2.92
                    m.box((0.08, 0.78, 0.78), (ex, s * 0.52, ez), "band_red" if k else "steam_white", bevel=0.03, rot=(0, -28, 0))
                    for d in (-2.0, 0, 2.0):
                        m.box((0.12, 1.0, 1.0), (cx + math.cos(q) * d, s * 0.52, cz + math.sin(q) * d), "olive_dark", bevel=0, rot=(0, -28, 0))
            m.box((1.0, 0.02, 0.5), (-1.2, 1.24, 0.8), "team2", bevel=0, mirror=True)
    m.mark("muzzle", (6.4, -5.8, z + 3.8))
    block(m, 6.6, 4.8, 3.4, -7.4, -7.0, z, "slab", 1, 3, 2, seed=1)
    badge(m, -7.4, -7.0, z + 3.46, 1.4, 1.4)
    dish(m, -9.4, -3.2, z, 1.2, 48, 30, "dish")
    lattice(m, -3.0, -10.2, z, 8, 1.1, 0.4, bays=5, t=0.07)
    m.mark("beacon", (-3.0, -10.2, z + 8.3))
    generator(m, -2.4, -4.4, z, 90)
    light_mast(m, 10.8, 10.8, z, 10, 225)
    light_mast(m, 10.8, -10.8, z, 10, 135)
    flagpole(m, 10.8, 1.6, z, 7.5)


@model("nuclear_silo", longest=5)
def nuclear_silo(m, n):
    """Shaft of an intercontinental missile: two armoured doors slide apart, the white tip waits below."""
    z = yard(m, 24, 24, "gravel")
    fence(m, 24, 24, z, 0.3, 2.6)
    road(m, 6.4, 5.6, 8.4, 0, z + 0.01)
    cx = 2.0
    m.cyl(8.0, 0.22, (cx, 0, z + 0.10), "apron", seg=44)
    m.cyl(6.4, 0.5, (cx, 0, z + 0.28), "slab", seg=44, bevel=0.06)
    rim(m, 3.35, 5.3, 1.25, cx, 0, z + 0.30, "slab")
    m.cyl(3.4, 0.06, (cx, 0, z + 0.50), "hole", seg=40)
    for i in range(24):
        a = i * 15
        m.box(
            (0.95, 0.66, 0.04),
            (cx + math.cos(math.radians(a)) * 4.75, math.sin(math.radians(a)) * 4.75, z + 1.57),
            "band_yellow" if i % 2 else "band_black",
            bevel=0,
            rot=(0, 0, a),
        )
    for i in range(16):
        m.cyl(0.16, 0.14, (cx + math.cos(i * math.tau / 16) * 3.85, math.sin(i * math.tau / 16) * 3.85, z + 1.6), "steel", seg=8)
    with m.part("missile", (cx, 0, z + 0.5)):
        m.hull(
            [
                (0, 0.95, 0.95, 0.95, 0),
                (0.45, 0.90, 0.90, 0.90, 0),
                (0.85, 0.62, 0.62, 0.62, 0),
                (1.05, 0.30, 0.30, 0.30, 0),
                (1.10, 0.04, 0.04, 0.04, 0),
            ],
            "steam_white",
            seg=22,
            fine=2,
            axis="z",
            loc=(cx, 0, z + 0.46),
        )
        m.cyl(0.965, 0.14, (cx, 0, z + 0.64), "band_black", seg=22)
        for i in range(6):
            m.box((0.16, 0.16, 1.0), (cx + math.cos(i * math.tau / 6) * 2.3, math.sin(i * math.tau / 6) * 2.3, z + 0.8), "band_yellow", bevel=0)
    for name, s in (("door_l", 1), ("door_r", -1)):
        with m.part(name, (cx, s * 3.4, z + 1.6)):
            pts = [(math.cos(math.radians(a)) * 3.75, s * abs(math.sin(math.radians(a))) * 3.75) for a in range(0, 181, 12)]
            m.plan(pts, 0.55, (cx, s * 0.03, z + 1.60), "tank_grey", bevel=0.07)
            m.plan([(x * 0.80, y * 0.80 + s * 0.22) for x, y in pts], 0.16, (cx, s * 0.03, z + 2.13), "steel", bevel=0.04)
            for i in range(3):
                m.box((5.2 - i * 1.2, 0.26, 0.14), (cx, s * (0.7 + i * 0.95), z + 2.33), "tank_grey", bevel=0.03)
            m.box((6.6, 0.30, 0.05), (cx, s * 0.24, z + 2.16), "band_yellow", bevel=0)
            m.box((1.5, 0.8, 0.05), (cx, s * 1.65, z + 2.32), "team2", bevel=0)
            for q in (-1, 1):
                m.cyl(0.16, 0.5, (cx + q * 2.4, s * 2.7, z + 2.2), "chrome", "y", seg=8)
    for s in (-1, 1):
        for q in (-1, 1):
            m.box((0.24, 6.2, 0.16), (cx + q * 2.4, s * 5.0, z + 0.62), "steel", bevel=0)
        for q in (-1, 1):
            m.box((0.5, 0.5, 1.0), (cx + q * 2.4, s * 8.0, z + 0.5), "band_yellow", bevel=0.05)
    # exhaust grids, hatch, control bunker, antennas
    for s in (-1, 1):
        m.box((2.0, 2.2, 0.5), (cx - 6.6, s * 2.0, z + 0.25), "slab_dark", bevel=0.05)
        for i in range(6):
            m.box((1.7, 0.12, 0.1), (cx - 6.6, s * 2.0 - 0.8 + i * 0.32, z + 0.54), "steel", bevel=0)
    m.cyl(0.8, 0.5, (cx + 5.6, 6.2, z + 0.3), "slab", seg=16)
    m.cyl(0.62, 0.16, (cx + 5.6, 6.2, z + 0.62), "steel", seg=16)
    m.box((0.5, 0.08, 0.1), (cx + 5.6, 6.2, z + 0.74), "band_yellow", bevel=0)
    bunker(m, -8.0, 7.6, z, 0, 6.0, 5.4)
    block(m, 5.4, 5.8, 3.4, -8.2, -6.6, z, "slab", 1, 3, 3, seed=1)
    badge(m, -8.2, -6.6, z + 3.46, 1.4, 1.4)
    lattice(m, -8.6, -1.6, z, 9, 1.2, 0.4, bays=6, t=0.08)
    m.mark("beacon", (-8.6, -1.6, z + 9.4))
    m.cyl(0.5, 2.2, (-4.8, -10.2, z + 1.1), "steam_white", seg=16, r2=0.1)
    m.cyl(0.5, 2.2, (-2.6, -10.2, z + 1.1), "steam_white", seg=16, r2=0.1)
    tank_h(m, -4.2, 10.4, z, 0.6, 3.0)
    for a in (40, 140, 220, 320):
        lamp_post(m, cx + math.cos(math.radians(a)) * 9.2, math.sin(math.radians(a)) * 9.8, z, 6.5, a + 180)
    for s in (-1, 1):
        m.cyl(0.14, 1.3, (8.6, s * 2.9, z + 0.65), "red_lamp", seg=8)
    m.mark("muzzle", (cx, 0, z + 1.4))
    flagpole(m, 11, 4.4, z, 7.5)


# ---------------------------------------------------------------- intelligence
@model("radar", longest=4)
def radar(m, n):
    """Long-range radar: a turning antenna wall on a steel tower, a second set under a white dome."""
    z = yard(m, 16, 16, "gravel")
    fence(m, 16, 16, z, 0.3, 2.0)
    block(m, 6.2, 4.8, 3.5, -3.6, -4.4, z, "slab_tan", 1, 3, 3, seed=2)
    m.box((5.4, 5.4, 0.5), (2.4, 2.0, z + 0.25), "slab", bevel=0.06)
    lattice(m, 2.4, 2.0, z + 0.4, 7.2, 3.9, 2.6, "steel", 4, 0.20)
    m.box((3.6, 3.6, 0.24), (2.4, 2.0, z + 7.7), "steel", bevel=0.03)
    for s in (-1, 1):
        m.box((3.6, 0.04, 0.05), (2.4, 2.0 + s * 1.78, z + 8.7), "band_yellow", bevel=0)
        m.box((0.04, 3.6, 0.05), (2.4 + s * 1.78, 2.0, z + 8.7), "band_yellow", bevel=0)
        for q in (-1, 0, 1):
            m.box((0.05, 0.05, 0.95), (2.4 + q * 1.78, 2.0 + s * 1.78, z + 8.25), "band_yellow", bevel=0)
    with m.at(4.4, 2.0, z + 0.4):
        ladder(m, 0, 7.4)
    with m.part("spinner", (2.4, 2.0, z + 7.9)):
        m.cyl(0.75, 0.9, (2.4, 2.0, z + 8.3), "tank_grey", seg=20, bevel=0.04)
        m.box((1.5, 2.6, 0.8), (2.1, 2.0, z + 9.1), "tank_grey", bevel=0.08)
        with m.at(2.9, 2.0, z + 11.2):
            m.box((0.45, 10.0, 4.4), (0, 0, 0), "steam_white", bevel=0.06, rot=(0, -9, 0))
            m.box((0.10, 9.6, 4.0), (0.24, 0, 0.03), "box_grey", bevel=0, rot=(0, -9, 0))
            for q in (-1.5, -0.75, 0, 0.75, 1.5):
                m.box((0.14, 9.7, 0.05), (0.30 - (q * 0.158), 0, q), "dark", bevel=0)
            for i in range(9):
                m.box((0.14, 0.05, 4.1), (0.28, -4.8 + i * 1.2, 0), "dark", bevel=0, rot=(0, -9, 0))
            for s in (-1, 1):
                m.box((0.16, 0.16, 3.6), (-0.7, s * 2.4, -0.6), "steel", bevel=0, rot=(0, 17, 0))
            m.box((0.25, 8.6, 0.25), (-0.42, 0, 1.2), "steel", bevel=0)
            m.box((0.5, 5.0, 0.34), (0.1, 0, 2.5), "team2", bevel=0.05, rot=(0, -9, 0))
        m.mark("beacon", (2.9, 2.0, z + 13.8))
    m.box((3.4, 3.4, 2.2), (-4.4, 3.8, z + 1.1), "slab", bevel=0.05)
    radome(m, -4.4, 3.8, z + 2.2, 2.2, 0.4)
    generator(m, 5.0, -5.4, z, 0)
    tank_h(m, 1.2, -6.0, z, 0.5, 2.4)
    pipe(m, [(-0.4, -4.4, z + 0.3), (2.4, -4.4, z + 0.3), (2.4, -0.6, z + 0.3)], 0.10, "dark")
    lamp_post(m, 7, 7, z, 6, 225)
    m.antenna((-6, -6, z + 3.5), 4)
    flagpole(m, 7, -2.8, z, 7)


@model("intel_centre", longest=4)
def intel_centre(m, n):
    """Listening post: a black glass cube without windows, white domes and a field of dishes."""
    z = yard(m, 20, 20, "slab")
    m.box((10.4, 11.6, 7.6), (-3.4, 0, z + 3.8), "curtain_dark", bevel=0.10)
    for i in range(5):
        m.box((10.56, 11.76, 0.14), (-3.4, 0, z + 0.4 + i * 1.86), "dark", bevel=0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.box((0.24, 0.24, 7.7), (-3.4 + sx * 5.2, sy * 5.8, z + 3.85), "steel", bevel=0.03)
    m.box((10.8, 12.0, 0.4), (-3.4, 0, z + 7.75), "slab_dark", bevel=0.05)
    roof_clutter(m, 8, 9, -2.6, 0, z + 7.95, 1)
    radome(m, -6.4, 3.4, z + 7.9, 1.7, 0.4)
    radome(m, -6.4, -3.0, z + 7.9, 1.3, 0.4)
    badge(m, -1.2, 3.4, z + 7.97, 2.0, 2.0)
    lattice(m, 0.4, -4.4, z + 7.9, 8, 1.1, 0.4, bays=6, t=0.07)
    m.mark("beacon", (0.4, -4.4, z + 16.4))
    for i in range(4):
        m.box((0.05, 1.5 - i * 0.25, 0.05), (0.4, -4.4, z + 13 + i * 0.8), "steel", bevel=0)
    with wall(m, 1.8, 0, z, "E"):
        m.box((2.4, 4.4, 0.3), (1.2, 0, 3.2), "slab", bevel=0.04)
        m.box((0.16, 3.0, 2.7), (0.04, 0, 1.4), "glass", bevel=0)
        for s in (-1, 1):
            m.box((0.3, 0.3, 3.1), (2.1, s * 1.9, 1.55), "slab", bevel=0.03)
        m.box((0.08, 3.4, 0.4), (2.42, 0, 3.2), "team2", bevel=0)
    dish(m, 5.8, 6.2, z, 2.0, 46, 30, "dish")
    dish(m, 5.8, -6.2, z, 2.0, 46, -30, "dish2")
    radome(m, 1.6, 7.8, z, 1.2, 0.4)
    radome(m, 1.6, -7.8, z, 1.2, 0.4)
    twalls(m, 9.0, -9, 9.0, -3.2, z, 2.2)
    twalls(m, 9.0, 3.2, 9.0, 9, z, 2.2)
    generator(m, -6.6, 8.2, z)
    ac(m, -4, -8.0, z, 1.4)
    ac(m, -7, -8.0, z, 1.4)
    lamp_post(m, 8.4, 2.4, z, 5.5, 180)
    flagpole(m, 8.4, -2.4, z, 7.5)


@model("satellite_uplink", longest=4)
def satellite_uplink(m, n):
    """Ground station: one giant dish that follows its satellite, two smaller ones, the control building."""
    z = yard(m, 20, 20, "gravel")
    block(m, 5.6, 9.4, 3.8, -6.4, 0, z, "slab_tan", 1, 3, 5, seed=1)
    m.cyl(3.4, 0.7, (2.6, 0, z + 0.35), "slab", seg=32, bevel=0.06)
    m.cyl(2.2, 3.0, (2.6, 0, z + 2.2), "steam_white", seg=28, r2=1.5)
    m.box((0.10, 1.0, 2.0), (4.5, 0, z + 1.7), "sheet_dark", bevel=0, rot=(0, -12, 0))
    for i in range(3):
        m.cyl(2.3 - i * 0.2, 0.08, (2.6, 0, z + 1.4 + i * 1.0), "tank_grey", seg=28)
    dish(m, 2.6, 0, z + 2.2, 5.6, 50, 20, "spinner")
    m.cyl(2.6, 0.1, (2.6, 0, z + 3.7), "steel", seg=24)
    m.mark("beacon", (2.6, 0, z + 12.6))
    dish(m, 7.2, 7.2, z, 1.7, 44, 60, "dish")
    dish(m, 7.2, -7.2, z, 1.7, 44, -30, "dish2")
    radome(m, -1.4, 7.8, z, 1.3, 0.4)
    pipe(m, [(-3.6, 0, z + 0.4), (-0.8, 0, z + 0.4)], 0.24, "dark")
    generator(m, -1.6, -7.8, z)
    tank_h(m, 2.2, -8.4, z, 0.5, 2.4)
    m.antenna((-8.4, 4.2, z + 3.8), 4.5)
    fence(m, 20, 20, z, 0.25, 2.0)
    lamp_post(m, 9, 1.6, z, 6, 180)
    lamp_post(m, -9, -9, z, 6, 45)
    flagpole(m, 9, -2.6, z, 7.5)
    m.box((0.08, 3.2, 0.7), (-3.52, 0, z + 3.2), "team2", bevel=0)


# ---------------------------------------------------------------- defences
def hesco_ring(m, r, z, gap=(150, 210), s=1.15, rows=1):
    """Round wall of earth baskets with an opening at the back."""
    n = max(8, round(math.tau * r / (s + 0.06)))
    for k in range(rows):
        for i in range(n):
            a = 360 * (i + 0.5 * (k % 2)) / n
            if gap[0] < a % 360 < gap[1]:
                continue
            with m.at(math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r, z + k * s, a):
                m.box((s, s * 1.02, s), (0, 0, s / 2), "sandbag", bevel=0.09)
                m.box((s * 0.82, s * 0.84, 0.08), (0, 0, s + 0.01), "earth", bevel=0.03)
                m.box((0.03, 0.04, s * 1.02), (s / 2 + 0.01, s * 0.5, s / 2), "steel", bevel=0)
                m.box((0.03, s, 0.03), (s / 2 + 0.01, 0, s * 0.66), "steel", bevel=0)
                m.box((0.03, s, 0.03), (s / 2 + 0.01, 0, s * 0.33), "steel", bevel=0)


def field(m, w, d, color="gravel"):
    """Flat place for a gun or launcher: beaten earth with a rim of gravel."""
    m.box((w - 0.3, d - 0.3, 1.1), (0, 0, -0.42), "earth", bevel=0.12)
    m.box((w - 1.3, d - 1.3, 0.06), (0, 0, 0.14), color, bevel=0)
    return 0.17


def ammo(m, x, y, z, turn=0, color="olive"):
    with m.at(x, y, z, turn):
        for i in range(3):
            m.box((1.1, 0.42, 0.34), (0, -0.5 + i * 0.5, 0.17), color, bevel=0.03)
        for i in range(2):
            m.box((1.1, 0.42, 0.34), (0.04, -0.25 + i * 0.5, 0.52), color, bevel=0.03)
        for s in (-1, 1):
            for i in range(3):
                m.box((0.06, 0.43, 0.35), (s * 0.34, -0.5 + i * 0.5, 0.17), "dark", bevel=0)


def net(m, x, y, z, w, d, h, color="net_green", turn=0):
    """Camouflage net on poles."""
    with m.at(x, y, z, turn):
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.cyl(0.05, h, (sx * w * 0.46, sy * d * 0.46, h / 2), "wood", seg=5)
        m.cyl(0.05, h * 1.22, (0, 0, h * 0.61), "wood", seg=5)
        for q in (0, 180):
            m.prism([(0, 0), (w * 0.52, -h * 0.22), (w * 0.52, -h * 0.22 - 0.05), (0, -0.05)], d, (0, 0, h * 1.22), color, bevel=0, rot=(0, 0, q))


@model("gun_post", longest=3)
def gun_post(m, n):
    """Twin automatic cannon with its own tracking radar behind earth baskets."""
    z = field(m, 8, 8)
    hesco_ring(m, 3.12, z)
    m.cyl(1.75, 0.34, (0, 0, z + 0.17), "slab", seg=26, bevel=0.05)
    for i in range(4):
        m.box(
            (0.5, 0.34, 0.2),
            (math.cos(i * math.tau / 4 + 0.78) * 1.85, math.sin(i * math.tau / 4 + 0.78) * 1.85, z + 0.1),
            "steel",
            bevel=0.03,
            rot=(0, 0, i * 90 + 45),
        )
    ammo(m, -1.9, 1.5, z, 40)
    ammo(m, -1.9, -1.6, z, -30)
    with m.part("turret", (0, 0, z + 0.34)):
        m.cyl(1.32, 0.26, (0, 0, z + 0.47), "gunmetal" if "gunmetal" in KIT else "gun", seg=26)
        m.plan(
            [(1.05, 0.42), (0.55, 0.82), (-1.0, 0.82), (-1.35, 0.5), (-1.35, 0), (1.05, 0)],
            1.25,
            (0, 0, z + 0.60),
            "olive",
            bevel=0.05,
            top=0.86,
            mirror=True,
        )
        m.box((0.9, 1.0, 0.06), (-0.35, 0, z + 1.87), "olive_dark", bevel=0)
        m.box((0.55, 0.55, 0.03), (-0.55, 0, z + 1.92), "team2", bevel=0)
        for s in (-1, 1):
            m.box((1.5, 0.46, 0.72), (-0.15, s * 1.12, z + 1.15), "olive_dark", bevel=0.05)
            m.box((0.5, 0.5, 0.5), (-0.55, s * 1.12, z + 1.72), "olive", bevel=0.05)
            for i in range(4):
                m.box((0.05, 0.48, 0.5), (-0.6 + i * 0.3, s * 1.12, z + 1.18), "olive", bevel=0)
        m.cyl(0.10, 0.55, (-0.75, 0, z + 2.1), "steel", seg=8)
        m.box((0.34, 1.0, 0.62), (-0.70, 0, z + 2.62), "olive", bevel=0.05, rot=(0, -8, 0))
        m.box((0.04, 0.88, 0.5), (-0.52, 0, z + 2.64), "dark", bevel=0, rot=(0, -8, 0))
        m.box((0.34, 0.36, 0.34), (0.45, 0, z + 2.05), "dark", bevel=0.04)
        m.cyl(0.10, 0.04, (0.63, 0.07, z + 2.07), "lens", "x", seg=10)
        with m.part("gun", (0.35, 0, z + 1.2)):
            for s in (-1, 1):
                m.box((0.9, 0.30, 0.40), (0.75, s * 1.12, z + 1.2), "gun", bevel=0.04)
                m.cyl(0.095, 1.1, (1.65, s * 1.12, z + 1.22), "gun", "x", seg=10)
                m.cyl(0.062, 1.9, (2.95, s * 1.12, z + 1.22), "gun", "x", seg=10)
                m.cyl(0.10, 0.34, (3.92, s * 1.12, z + 1.22), "dark", "x", seg=10)
                for i in range(5):
                    m.cyl(0.105, 0.05, (1.3 + i * 0.2, s * 1.12, z + 1.22), "dark", "x", seg=10)
            m.mark("muzzle", (4.15, 1.12, z + 1.22))
            m.mark("muzzle", (4.15, -1.12, z + 1.22))


@model("missile_post", longest=3)
def missile_post(m, n):
    """Small bunker with a remote mount for four guided missiles."""
    z = field(m, 8, 8)
    m.plan(
        [(2.3, 1.2), (1.4, 2.2), (-1.8, 2.2), (-2.3, 1.7), (-2.3, -1.7), (-1.8, -2.2), (1.4, -2.2), (2.3, -1.2)],
        1.45,
        (0, 0, z),
        "slab",
        bevel=0.08,
        top=0.90,
    )
    m.plan(
        [(2.35, 1.25), (1.45, 2.25), (-1.85, 2.25), (-2.35, 1.75), (-2.35, -1.75), (-1.85, -2.25), (1.45, -2.25), (2.35, -1.25)],
        0.30,
        (0, 0, z + 1.42),
        "slab_dark",
        bevel=0.06,
    )
    m.box((0.12, 1.7, 0.26), (2.12, 0, z + 0.98), "hole", bevel=0)
    for s in (-1, 1):
        m.box((0.8, 0.12, 0.26), (0.2, s * 2.06, z + 0.98), "hole", bevel=0)
    with m.at(-2.12, 0, z, 180):
        m.box((0.14, 0.9, 1.25), (0.02, 0, 0.62), "sheet_green", bevel=0.02)
        m.box((0.5, 1.4, 0.12), (0.2, 0, 1.36), "slab", bevel=0.02)
    hesco(m, 3.2, -2.9, 3.2, 2.9, z, 1, 0.95)
    sandbags(m, [(-1.6, -2.95), (2.0, -2.95)], z, 3)
    sandbags(m, [(-1.6, 2.95), (2.0, 2.95)], z, 3)
    ammo(m, -3.0, 2.2, z, 90)
    m.antenna((-1.5, 1.5, z + 1.7), 2.4)
    with m.part("turret", (0, 0, z + 1.7)):
        m.cyl(0.72, 0.16, (0, 0, z + 1.8), "dark", seg=20)
        m.box((0.75, 0.62, 0.85), (-0.1, 0, z + 2.25), "olive", bevel=0.07)
        m.box((0.5, 0.5, 0.03), (-0.15, 0, z + 2.69), "team2", bevel=0)
        m.cyl(0.07, 0.5, (-0.1, 0, z + 2.9), "steel", seg=8)
        m.box((0.42, 0.52, 0.36), (-0.06, 0, z + 3.25), "olive_dark", bevel=0.05)
        m.cyl(0.11, 0.05, (0.17, 0.11, z + 3.28), "lens", "x", seg=12)
        m.cyl(0.07, 0.05, (0.17, -0.13, z + 3.26), "lens", "x", seg=10)
        with m.part("gun", (0, 0, z + 2.35)):
            m.box((0.3, 1.1, 0.22), (0, 0, z + 2.35), "steel", bevel=0.03)
            for s in (-1, 1):
                for k in (0, 1):
                    m.box((2.0, 0.40, 0.40), (0.15, s * 0.72, z + 2.14 + k * 0.44), "olive", bevel=0.04)
                    m.cyl(0.15, 0.05, (1.17, s * 0.72, z + 2.14 + k * 0.44), "dark", "x", seg=12)
                    m.cyl(0.15, 0.05, (-0.87, s * 0.72, z + 2.14 + k * 0.44), "burnt", "x", seg=12)
                    for d in (-0.6, 0.15, 0.9):
                        m.box((0.07, 0.43, 0.43), (d, s * 0.72, z + 2.14 + k * 0.44), "olive_dark", bevel=0)
            m.mark("muzzle", (1.4, 0.72, z + 2.36))
            m.mark("muzzle", (1.4, -0.72, z + 2.36))


@model("sam_site", longest=3)
def sam_site(m, n):
    """Long-range air defence: four large canisters on a tilting frame, a flat radar on a lorry, generator."""
    z = field(m, 12, 12)
    hesco(m, 5.2, -4.6, 5.2, 4.6, z)
    hesco(m, -1.6, 5.2, 4.0, 5.2, z)
    hesco(m, -1.6, -5.2, 4.0, -5.2, z)
    m.box((6.6, 4.6, 0.16), (0.6, 0, z + 0.05), "slab", bevel=0.03)
    for s in (-1, 1):
        m.box((0.4, 2.0, 0.16), (0.6 + s * 1.7, 0, z + 0.28), "steel", bevel=0.03)
        for q in (-1, 1):
            m.cyl(0.24, 0.10, (0.6 + s * 1.7, q * 1.9, z + 0.16), "steel", seg=12)
        for q in (-1, 1):
            m.box((0.16, 1.0, 0.16), (0.6 + s * 1.7, q * 1.4, z + 0.30), "olive_dark", bevel=0.02)
    # radar vehicle with a turning flat antenna
    with m.at(-3.7, 3.3, z, 0):
        m.box((3.6, 1.9, 0.5), (0, 0, 0.75), "olive_dark", bevel=0.05)
        m.box((1.5, 1.8, 1.3), (-0.9, 0, 1.6), "olive", bevel=0.06)
        for sx in (-1.2, -0.3, 1.2):
            m.cyl(0.42, 0.3, (sx, 0.86, 0.42), "rubber", "y", seg=14, mirror=True)
    with m.part("spinner", (-2.9, 3.3, z + 1.0)):
        m.cyl(0.36, 0.5, (-2.9, 3.3, z + 1.25), "steel", seg=14)
        m.box((0.34, 2.2, 2.3), (-2.8, 3.3, z + 2.6), "olive", bevel=0.06, rot=(0, -20, 0))
        m.box((0.05, 1.9, 1.9), (-2.60, 3.3, z + 2.66), "olive_dark", bevel=0, rot=(0, -20, 0))
        for q in (-0.7, -0.35, 0, 0.35, 0.7):
            m.box((0.06, 1.86, 0.03), (-2.57 - q * 0.36, 3.3, z + 2.66 + q * 0.95), "olive", bevel=0, rot=(0, -20, 0))
        m.box((0.3, 0.9, 0.3), (-3.2, 3.3, z + 3.9), "olive", bevel=0.04)
    with m.at(-3.8, -3.3, z):
        generator(m, 0, 0, 0)
        m.cyl(0.09, 5.0, (1.3, 1.4, 2.5), "steel", seg=8, r2=0.05)
        m.cyl(0.3, 0.16, (1.36, 1.4, 4.6), "steam_white", "x", seg=14)
    pipe(m, [(-2.0, -3.3, z + 0.1), (-0.4, -3.3, z + 0.1), (-0.4, -1.0, z + 0.1)], 0.06, "rubber")
    pipe(m, [(-1.9, 3.3, z + 0.1), (-0.4, 3.3, z + 0.1), (-0.4, 1.0, z + 0.1)], 0.06, "rubber")
    ammo(m, 3.4, -3.9, z, 10)
    for i in range(2):
        m.box((0.5, 0.5, 0.5), (-0.6 + i * 0.7, 4.0, z + 0.25), "olive", bevel=0.04)
    with m.part("turret", (0.6, 0, z + 0.3)):
        m.cyl(1.35, 0.30, (0.6, 0, z + 0.48), "dark", seg=26)
        m.box((2.8, 1.7, 0.34), (0.6, 0, z + 0.78), "olive_dark", bevel=0.05)
        m.box((0.34, 0.28, 1.5), (0.0, 0.98, z + 1.55), "olive", bevel=0.05, mirror=True)
        m.box((0.9, 1.0, 0.75), (-0.9, 0, z + 1.25), "olive", bevel=0.05)
        m.box((0.6, 0.6, 0.03), (-0.9, 0, z + 1.65), "team2", bevel=0)
        for s in (-1, 1):
            m.cyl(0.09, 1.5, (1.0, s * 0.62, z + 1.5), "chrome", "x", seg=10, rot=(0, -52, 0))
        with m.part("gun", (0, 0, z + 2.0)):
            m.box((4.6, 1.5, 0.18), (0.9, 0, z + 1.86), "olive_dark", bevel=0.03)
            for s in (-1, 1):
                for k in (0, 1):
                    cz = z + 2.42 + k * 0.95
                    m.box((5.2, 0.88, 0.88), (0.95, s * 0.47, cz), "olive", bevel=0.04)
                    m.box((0.07, 0.78, 0.78), (3.57, s * 0.47, cz), "olive_dark", bevel=0.02)
                    m.box((0.03, 0.30, 0.30), (3.61, s * 0.47, cz), "band_yellow", bevel=0)
                    m.box((0.07, 0.78, 0.78), (-1.67, s * 0.47, cz), "dark", bevel=0.02)
                    for j in range(5):
                        m.box((0.10, 0.93, 0.93), (-1.4 + j * 1.17, s * 0.47, cz), "olive_dark", bevel=0)
            m.box((1.1, 0.03, 0.5), (0.9, 0.93, z + 2.9), "team2", bevel=0, mirror=True)
            m.mark("muzzle", (3.8, 0.47, z + 2.9))
            m.mark("muzzle", (3.8, -0.47, z + 2.9))


@model("interceptor_site", longest=3)
def interceptor_site(m, n):
    """Defence against ballistic missiles: eight upright tubes on two launch vehicles and a very large radar."""
    z = field(m, 12, 12)
    m.box((10.6, 10.6, 0.05), (0, 0, z + 0.01), "slab", bevel=0)
    hesco(m, 5.25, -5.0, 5.25, 5.0, z, 1, 1.0)
    for y in (-2.9, 0.6):
        with m.at(1.2, y, z):
            m.box((6.4, 1.5, 0.34), (-0.2, 0, 0.95), "olive_dark", bevel=0.04)
            m.box((1.7, 2.3, 1.5), (2.55, 0, 1.6), "olive", bevel=0.12, top=(0.84, 0.92))
            m.box((0.05, 1.9, 0.62), (3.36, 0, 1.95), "glass", bevel=0, rot=(0, -9, 0))
            m.lamps(3.42, 0.8, 1.15, 0.09)
            for x in (2.5, 1.3, -1.4, -2.6):
                m.cyl(0.52, 0.36, (x, 1.0, 0.52), "rubber", "y", seg=16, mirror=True)
            for x in (2.5, 1.3, -1.4, -2.6):
                m.cyl(0.24, 0.38, (x, 1.0, 0.52), "olive_dark", "y", seg=8, mirror=True)
            for x in (0.2, -3.2):
                m.cyl(0.10, 1.0, (x, 1.35, 0.5), "steel", seg=8, mirror=True)
            for x in (0.2, -3.2):
                m.box((0.5, 0.5, 0.06), (x, 1.35, 0.04), "steel", bevel=0, mirror=True)
            m.box((1.0, 2.0, 0.9), (0.95, 0, 1.55), "olive", bevel=0.05)
            m.box((0.7, 0.7, 0.03), (0.95, 0, 2.02), "team2", bevel=0)
            for sx in (-0.52, 0.52):
                for sy in (-0.52, 0.52):
                    m.cyl(0.47, 5.0, (-2.1 + sx, sy, 3.6), "olive", seg=20, bevel=0.04)
                    m.cyl(0.50, 0.12, (-2.1 + sx, sy, 5.7), "olive_dark", seg=20)
                    m.cyl(0.50, 0.12, (-2.1 + sx, sy, 3.6), "olive_dark", seg=20)
                    m.cyl(0.50, 0.12, (-2.1 + sx, sy, 1.6), "olive_dark", seg=20)
                    m.cyl(0.40, 0.05, (-2.1 + sx, sy, 6.12), "dark", seg=18)
            m.box((0.3, 2.2, 0.3), (-0.95, 0, 3.0), "steel", bevel=0.03)
            m.mark("muzzle", (-2.1, 0, 6.5))
    with m.part("spinner", (-1.6, 4.0, z + 0.8)):
        m.cyl(0.7, 0.4, (-1.6, 4.0, z + 1.0), "dark", seg=22)
        m.box((1.0, 2.4, 0.9), (-1.7, 4.0, z + 1.6), "olive", bevel=0.07)
        m.box((0.5, 3.4, 3.0), (-1.45, 4.0, z + 3.4), "olive", bevel=0.08, rot=(0, -14, 0))
        m.box((0.05, 3.0, 2.6), (-1.18, 4.0, z + 3.46), "tank_grey", bevel=0, rot=(0, -14, 0))
        for q in (-1.0, -0.5, 0, 0.5, 1.0):
            m.box((0.06, 3.0, 0.03), (-1.15 - q * 0.25, 4.0, z + 3.46 + q), "olive_dark", bevel=0, rot=(0, -14, 0))
        for q in (-1.0, -0.5, 0, 0.5, 1.0):
            m.box((0.06, 0.03, 2.56), (-1.15, 4.0 + q, z + 3.46), "olive_dark", bevel=0, rot=(0, -14, 0))
    m.box((2.4, 2.2, 0.8), (-1.6, 4.0, z + 0.4), "slab_dark", bevel=0.05)
    m.box((2.4, 2.0, 2.0), (-4.2, 3.8, z + 1.0), "olive", bevel=0.06)
    m.box((0.05, 1.0, 0.5), (-2.97, 3.6, z + 1.4), "screen", bevel=0)
    m.antenna((-4.9, 4.4, z + 2.0), 3.2)
    generator(m, 2.4, 4.1, z)
    lamp_post(m, -5.0, -5.0, z, 4.5, 45)


@model("coastal_battery", longest=3)
def coastal_battery(m, n):
    """Heavy gun on a concrete fortress at the shore with ship-killing missiles at its sides."""
    z = field(m, 12, 12, "gravel")
    m.plan([(4.9, 3.0), (3.0, 4.9), (-4.9, 4.9), (-4.9, -4.9), (3.0, -4.9), (4.9, -3.0)], 1.7, (0, 0, z), "slab", bevel=0.12, top=0.90)
    m.cyl(2.75, 0.22, (0.2, 0, z + 1.76), "slab_dark", seg=34)
    m.box((2.2, 3.0, 1.4), (-3.1, 0, z + 2.3), "slab", bevel=0.10)
    m.box((0.06, 2.3, 0.32), (-1.98, 0, z + 2.55), "hole", bevel=0)
    m.antenna((-3.6, 1.0, z + 3.0), 2.6)
    for i in range(4):
        m.box((0.6, 0.10, 0.06), (4.1 - i * 0.02, -1.2 + i * 0.8, z + 0.3), "steel", bevel=0)
    with m.at(-4.55, 0, z, 180):
        m.box((0.14, 1.1, 1.3), (0.05, 0, 0.65), "sheet_green", bevel=0.02)
    with m.part("dish", (-3.1, -0.8, z + 3.0)):
        m.cyl(0.10, 0.7, (-3.1, -0.8, z + 3.3), "steel", seg=8)
        m.box((0.2, 1.5, 0.55), (-3.0, -0.8, z + 3.8), "steam_white", bevel=0.04)
    with m.part("turret", (0.2, 0, z + 1.8)):
        m.cyl(2.3, 0.26, (0.2, 0, z + 1.96), "dark", seg=34)
        m.plan(
            [(2.2, 0.75), (1.4, 1.7), (-1.6, 1.8), (-2.1, 1.2), (-2.1, 0), (2.2, 0)],
            1.75,
            (0.2, 0, z + 2.08),
            "navy_grey" if "navy_grey" in KIT else "tank_grey",
            bevel=0.07,
            top=0.82,
            mirror=True,
        )
        m.box((1.0, 1.0, 0.03), (-0.4, 0, z + 3.86), "team2", bevel=0)
        m.box((0.6, 0.7, 0.4), (-1.1, 0.6, z + 4.0), "tank_grey", bevel=0.05)
        m.cyl(0.18, 0.22, (0.5, -0.7, z + 3.92), "dark", seg=12)
        for s in (-1, 1):
            for k in (0, 1):
                m.cyl(0.30, 3.0, (-0.2, s * (2.12 + k * 0.02), z + 2.65 + k * 0.64), "olive", "x", seg=14, rot=(0, -9, 0), bevel=0.03)
                for d in (-1.1, 0, 1.1):
                    m.cyl(0.33, 0.10, (-0.2 + d, s * (2.12 + k * 0.02), z + 2.65 + k * 0.64 + d * 0.158), "olive_dark", "x", seg=14, rot=(0, -9, 0))
        with m.part("gun", (1.6, 0, z + 2.85)):
            m.ball(0.62, (2.05, 0, z + 2.85), "tank_grey", seg=16)
            m.cyl(0.30, 1.2, (2.8, 0, z + 2.88), "tank_grey", "x", seg=16, r2=0.24)
            m.cyl(0.185, 4.4, (5.0, 0, z + 2.88), "gun", "x", seg=16, r2=0.155)
            m.cyl(0.25, 0.55, (4.4, 0, z + 2.88), "gun", "x", seg=16, bevel=0.03)
            m.cyl(0.24, 0.5, (7.1, 0, z + 2.88), "dark", "x", seg=14)
            m.mark("muzzle", (7.45, 0, z + 2.88))
    lamp_post(m, -5.2, 5.2, z, 4, 315)
    ammo(m, -5.2, -2.8, z, 90)


@model("strongpoint", longest=3)
def strongpoint(m, n):
    """Fighting bunker: thick concrete with firing slits on all sides, buried in sandbags and nets."""
    z = field(m, 12, 12)
    o = [(4.0, 1.7), (1.7, 4.0), (-1.7, 4.0), (-4.0, 1.7), (-4.0, -1.7), (-1.7, -4.0), (1.7, -4.0), (4.0, -1.7)]
    m.plan([(x * 1.12, y * 1.12) for x, y in o], 0.8, (0, 0, z - 0.1), "earth", bevel=0.10, top=0.92)
    m.plan(o, 1.5, (0, 0, z), "slab", bevel=0.06, top=0.95)
    m.plan([(x * 0.86, y * 0.86) for x, y in o], 0.46, (0, 0, z + 1.48), "hole", bevel=0)
    m.plan([(x * 1.0, y * 1.0) for x, y in o], 0.75, (0, 0, z + 1.92), "slab", bevel=0.10, top=0.88)
    m.plan([(x * 0.74, y * 0.74) for x, y in o], 0.14, (0, 0, z + 2.64), "earth", bevel=0.05, top=0.9)
    m.plan([(x * 0.60, y * 0.60) for x, y in o], 0.10, (0, 0, z + 2.74), "turf", bevel=0.04, top=0.88)
    for a in range(8):
        with m.at(0, 0, z, a * 45 + 22.5):
            m.box((0.55, 0.7, 0.56), (3.75, 0, 1.70), "slab", bevel=0.04)
    for a in (0, 90, 270):
        with m.at(0, 0, z, a):
            m.cyl(0.055, 1.3, (4.0, 0.3, 1.70), "gun", "x", seg=8)
            m.box((0.5, 0.16, 0.2), (3.5, 0.3, 1.70), "dark", bevel=0.02)
            m.mark("muzzle", (4.7, 0.3, 1.7))
    m.box((0.9, 0.9, 0.03), (-1.2, 0, z + 2.85), "team2", bevel=0)
    m.hatch((1.2, 0.9, z + 2.84), 0.42)
    m.antenna((-1.8, 1.4, z + 2.8), 2.8)
    m.cyl(0.14, 0.5, (0.8, -1.3, z + 3.05), "steel", seg=10)
    m.ball(0.18, (0.8, -1.3, z + 3.3), "steel", seg=8, scale=(1, 1, 0.6))
    sandbags(m, [(5.1, -3.2), (5.1, 3.2)], z, 4)
    sandbags(m, [(-2.6, 5.1), (3.0, 5.1)], z, 4)
    sandbags(m, [(-2.6, -5.1), (3.0, -5.1)], z, 4)
    sandbags(m, [(3.4, 4.8), (4.9, 3.5)], z, 3)
    sandbags(m, [(3.4, -4.8), (4.9, -3.5)], z, 3)
    hesco(m, -5.2, 2.2, -5.2, 5.0, z, 1, 1.0)
    hesco(m, -5.2, -5.0, -5.2, -2.2, z, 1, 1.0)
    with m.at(-3.85, 0, z, 180):
        m.box((0.2, 1.2, 1.4), (0.0, 0, 0.7), "sheet_green", bevel=0.03)
        m.box((1.0, 1.8, 0.2), (0.4, 0, 1.55), "slab", bevel=0.04)
    ammo(m, -4.6, -1.4, z, 90)
    for s in (-1, 1):
        m.box((0.10, 0.10, 1.7), (5.6, s * 4.9, z + 0.35), "steel", bevel=0, rot=(45, 0, 0))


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
