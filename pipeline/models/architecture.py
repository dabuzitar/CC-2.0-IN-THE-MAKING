"""
Parts of buildings, shared by all recipes: ground, fences, tanks, antennas, walls with windows, halls, hangars, vehicles.
Everything is in real size: a floor is 3.4 m high, a door 2.1 m, a lorry 2.5 m wide.
"""

import math, random
from mathutils import Matrix
from kit import PAINT as KIT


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

    def back():
        """Ribs behind the reflector and the hub that holds them."""
        bm = bmesh.new()
        N, w = 12 if r < 9 else 20, 0.008 * r + 0.03
        curve = lambda q: q * q * r * 0.30 - 0.035 * r - 0.02
        for i in range(N):
            a = math.tau * i / N
            ca, sa = math.cos(a), math.sin(a)
            rows = []
            for q in (0.16, 0.4, 0.65, 0.97):
                deep = r * (0.13 * (1 - q) + 0.012)
                rows.append([bm.verts.new((ca * q * r - sa * k * w, sa * q * r + ca * k * w, curve(q) - e)) for k, e in ((-1, 0), (1, 0), (1, deep), (-1, deep))])
            for f, g in zip(rows, rows[1:]):
                for k in range(4):
                    bm.faces.new((f[k], f[(k + 1) % 4], g[(k + 1) % 4], g[k]))
            bm.faces.new(rows[0][::-1])
            bm.faces.new(rows[-1])
        for q in (0.55, 0.95):
            ring = [[bm.verts.new((math.cos(a) * u, math.sin(a) * u, v)) for a in (math.tau * i / 28 for i in range(28))] for u, v in ((q * r - w, curve(q)), (q * r + w, curve(q)), (q * r + w, curve(q) - w * 2.4), (q * r - w, curve(q) - w * 2.4))]
            for k in range(4):
                for i in range(28):
                    bm.faces.new((ring[k][i], ring[k][(i + 1) % 28], ring[(k + 1) % 4][(i + 1) % 28], ring[(k + 1) % 4][i]))
        bmesh.ops.create_cone(bm, segments=20, radius1=r * 0.20, radius2=r * 0.24, depth=r * 0.22, cap_ends=True, matrix=Matrix.Translation((0, 0, curve(0.1) - r * 0.12)))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm

    def head():
        if r > 2.4:
            m._emit(back, (x, y, cz), (0, 90 - tilt, yaw), "tank_grey")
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


# ---------------------------------------------------------------- ground in real size
def paving(m, x0, y0, x1, y1, top=0.25, color="apron", bevel=0.05):
    """Paved ground. Its sides reach one metre down, so that no gap shows where the land is uneven."""
    m.box((x1 - x0, y1 - y0, top + 1.0), ((x0 + x1) / 2, (y0 + y1) / 2, (top - 1.0) / 2), color, bevel=bevel)


def slabs(m, x0, y0, x1, y1, nx, ny, top=0.25, color="apron"):
    """Paved ground poured in fields that all have a slightly different age and colour."""
    for i in range(nx):
        for k in range(ny):
            a, b = x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * k / ny
            paving(m, a + 0.02, b + 0.02, a + (x1 - x0) / nx - 0.02, b + (y1 - y0) / ny - 0.02, top, color, 0.03)


def stripe(m, x0, y0, x1, y1, w, z, color="line", dash=0, gap=0):
    """Painted line between two points, dashed if wanted."""
    L, t = math.dist((x0, y0), (x1, y1)), math.degrees(math.atan2(y1 - y0, x1 - x0))
    with m.at(x0, y0, z, t):
        at = 0
        while at < L - 0.01:
            d = min(dash or L, L - at)
            m.box((d, w, 0.024), (at + d / 2, 0, 0.004), color, bevel=0)
            at += d + gap


def area(m, pts, z, color, h=0.03):
    """Painted or paved area with any outline."""
    m.plan(pts, h, (0, 0, z - h + 0.016), color, bevel=0)


def stain(m, x, y, z, r, seed=1, color="stain"):
    """Old oil on concrete."""
    rng = random.Random(seed)
    for i in range(3):
        a, q = rng.uniform(0, 6.3), rng.uniform(0, r * 0.7)
        k = r * rng.uniform(0.35, 0.8)
        m.cyl(k, 0.02, (x + math.cos(a) * q, y + math.sin(a) * q * 0.7, z + 0.002 + i * 0.003), color, seg=11, smooth=False)


def wire_fence(m, pts, z=0.0, h=2.4, step=4.5, barbed=True):
    """Fence along a list of points: posts, rails, wires, bent tops with barbed wire."""
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        L = math.dist((x0, y0), (x1, y1))
        n = max(1, round(L / step))
        with m.at(x0, y0, z, math.degrees(math.atan2(y1 - y0, x1 - x0))):
            for i in range(n + 1):
                m.box((0.09, 0.09, h + 0.4), (L * i / n, 0, h / 2 - 0.2), "steel", bevel=0)
                if barbed:
                    m.box((0.06, 0.06, 0.55), (L * i / n, 0.16, h + 0.2), "steel", bevel=0, rot=(-38, 0, 0))
            for q in (0.1, 0.7, 1.3, 1.9, h):
                m.box((L, 0.03, 0.03), (L / 2, 0, q), "wire", bevel=0)
            if barbed:
                for q in (0.16, 0.32):
                    m.box((L, 0.03, 0.03), (L / 2, q, h + q * 1.25), "wire", bevel=0)


def earth_bank(m, w, d, h, x, y, z=0, color="turf", top=0.45, turn=0):
    """Heap of earth with sloping sides."""
    m.box((w, d, h + 0.6), (x, y, z + (h - 0.6) / 2), color, bevel=min(h, w, d) * 0.22, seg=2, top=(top, top), rot=(0, 0, turn))


# ---------------------------------------------------------------- houses in real size
def roof_kit(m, w, d, x, y, z, seed=1, stairs=True, big=1.0):
    """What stands on flat roofs: coolers, ducts, the head of the staircase, skylights, pipes."""
    rng = random.Random(seed * 7 + 3)
    nx, ny = max(1, int(w / 5.2)), max(1, int(d / 4.6))
    cells = [(i, k) for i in range(nx) for k in range(ny)]
    rng.shuffle(cells)

    def spot(c):
        return x - w / 2 + w * (c[0] + 0.5) / nx + rng.uniform(-0.4, 0.4), y - d / 2 + d * (c[1] + 0.5) / ny + rng.uniform(-0.3, 0.3)

    if stairs and len(cells) > 2:
        px, py = spot(cells.pop())
        m.box((3.4, 2.7, 2.5), (px, py, z + 1.25), "plaster_grey", bevel=0)
        m.box((3.7, 3.0, 0.16), (px, py, z + 2.56), "concrete2", bevel=0)
        m.box((0.08, 1.0, 2.05), (px + 1.72, py, z + 1.06), "sheet_dark", bevel=0)
    for i, c in enumerate(cells[: max(2, int(len(cells) * 0.62))]):
        px, py = spot(c)
        kind = i % 5
        if kind in (0, 3):  # cooler with one or two fans
            t = rng.choice((0, 90))
            with m.at(px, py, z, t, big):
                m.box((2.9, 1.7, 0.16), (0, 0, 0.2), "dark", bevel=0)
                m.box((2.7, 1.5, 1.35), (0, 0, 0.95), "box_grey", bevel=0.05)
                m.box((2.72, 1.1, 0.8), (0, 0, 0.85), "dark", bevel=0)
                for q in (-0.66, 0.66):
                    m.cyl(0.52, 0.12, (q, 0, 1.66), "dark", seg=14)
                    m.cyl(0.40, 0.14, (q, 0, 1.66), "steel", seg=5, smooth=False)
        elif kind == 1:  # duct with a bend
            L = min(w * 0.3, 6)
            m.box((L, 0.7, 0.6), (px, py, z + 0.55), "sheet", bevel=0.04)
            m.box((0.7, 0.72, 0.9), (px - L / 2, py, z + 0.45), "sheet", bevel=0.04)
            for q in (-0.3, 0.3):
                m.box((0.12, 0.9, 0.3), (px + L * q, py, z + 0.15), "dark", bevel=0)
        elif kind == 2:  # skylight
            m.box((1.9, 1.9, 0.4), (px, py, z + 0.2), "concrete", bevel=0)
            m.box((1.6, 1.6, 0.35), (px, py, z + 0.52), "window", bevel=0.12, top=(0.6, 0.6))
        else:  # pipes
            for q in range(3):
                m.cyl(0.13, 0.9, (px + q * 0.8 - 0.8, py + (q % 2) * 0.6, z + 0.45), "steel", seg=8)
                m.cyl(0.24, 0.1, (px + q * 0.8 - 0.8, py + (q % 2) * 0.6, z + 0.95), "dark", seg=8)


def house(
    m,
    w,
    d,
    floors=2,
    x=0,
    y=0,
    z=0,
    wall="plaster_sand",
    fh=3.4,
    bay=3.2,
    open=0.5,
    sill=0.95,
    head=2.45,
    glass="window",
    base="concrete2",
    trim="concrete",
    frame="tank_white",
    parapet=0.9,
    roof="roof_gravel",
    blind="",
    band=False,
    kit=1,
    turn=0,
):
    """Building with a flat roof. Its windows lie deep in the wall, as the wall is made of piers and bands in front of the glass.
    bay: distance of the windows, open: share of it that is glass, blind: sides without windows, band: glass in long strips, kit: 0 = empty roof."""
    with m.at(x, y, z, turn):
        H = floors * fh
        m.box((w - 0.56, d - 0.56, H - 0.1), (0, 0, H / 2), glass, bevel=0)
        for s in "ENWS":
            L, off = (d, w / 2) if s in "EW" else (w, d / 2)
            n = max(1, round(L / bay))
            b = L / n
            g = b - 0.14 if band else b * open
            with m.at(*{"E": (off, 0), "W": (-off, 0), "N": (0, off), "S": (0, -off)}[s], 0, FACE[s]):
                m.box((0.42, L + 0.12, 1.1), (-0.15, 0, 0.0), base, bevel=0)
                if s in blind:
                    m.box((0.3, L, H + parapet), (-0.15, 0, (H + parapet) / 2), wall, bevel=0)
                    continue
                for f in range(floors + 1):
                    lo = (f - 1) * fh + head if f else 0
                    hi = f * fh + sill if f < floors else H + parapet
                    m.box((0.3, L, hi - lo), (-0.15, 0, (lo + hi) / 2), wall, bevel=0)
                for f in range(floors):
                    mid, high = f * fh + (sill + head) / 2, head - sill
                    for i in range(n + 1):
                        edge = i in (0, n)
                        pw = (b - g) / 2 if edge else b - g
                        yy = -L / 2 + i * b + (0 if not edge else pw / 2 if i == 0 else -pw / 2)
                        if edge and band:
                            pw, yy = 0.5, -L / 2 + i * b + (0.25 if i == 0 else -0.25)
                        m.box((0.3 if not band or edge else 0.18, pw, high), (-0.15, yy, mid), wall if not band or edge else frame, bevel=0)
                    for i in range(0 if band else n):
                        yy = -L / 2 + (i + 0.5) * b
                        m.box((0.26, g + 0.16, 0.08), (-0.02, yy, f * fh + sill + 0.03), trim, bevel=0)
                        m.box((0.07, 0.08, high), (-0.25, yy, mid), frame, bevel=0)
                        m.box((0.07, g, 0.07), (-0.25, yy, mid + high * 0.22), frame, bevel=0)
                    if band:
                        m.box((0.2, L, 0.09), (0.0, 0, f * fh + sill + 0.03), trim, bevel=0)
        for s in (-1, 1):
            m.box((w + 0.14, 0.46, 0.09), (0, s * (d / 2 - 0.17), H + parapet + 0.03), trim, bevel=0)
            m.box((0.46, d + 0.14, 0.09), (s * (w / 2 - 0.17), 0, H + parapet + 0.03), trim, bevel=0)
        m.box((w - 0.5, d - 0.5, 0.12), (0, 0, H + 0.0), roof, bevel=0)
        if kit:
            roof_kit(m, w - 1.6, d - 1.6, 0, 0, H + 0.06, kit)


def door(m, y=0, w=1.0, h=2.1, leaf="sheet_dark", canopy=True, glass=False, steps=0, out=0.0):
    """Door in the wall X = 0 with frame, roof and steps. glass: entrance with two glazed leaves."""
    m.box((0.22, w + 0.34, h + 0.2), (out + 0.02, y, h / 2 + 0.08), "tank_grey" if glass else "dark", bevel=0)
    m.box((0.2, w, h), (out + 0.05, y, h / 2 + 0.02), "window" if glass else leaf, bevel=0)
    if glass:
        m.box((0.24, 0.08, h), (out + 0.05, y, h / 2), "tank_white", bevel=0)
    else:
        m.box((0.24, 0.10, 0.06), (out + 0.06, y + w * 0.34, 1.02), "chrome", bevel=0)
    if canopy:
        m.box((1.5, w + 1.2, 0.14), (out + 0.7, y, h + 0.42), "concrete", bevel=0.02)
        m.box((0.5, 0.5, 0.05), (out + 0.7, y, h + 0.32), "lamp", bevel=0)
    for i in range(steps):
        m.box((0.36 * (steps - i), w + 1.0, 0.17), (out + 0.18 * (steps - i), y, 0.085 + 0.17 * i), "concrete", bevel=0)


def shutter(m, y, w=4.2, h=4.4, color="sheet_white", posts=True, open=0.0, out=0.0):
    """Roller door for lorries. open: share that is rolled up."""
    m.box((0.3, w + 0.7, h + 0.5), (out, y, h / 2 + 0.2), "steel", bevel=0.03)
    m.box((0.34, w, h), (out, y, h / 2), "hole", bevel=0)
    n = max(3, round(h * (1 - open) / 0.36))
    for i in range(n):
        q = (h * (1 - open)) / n
        m.box((0.14, w, q - 0.05), (out + 0.16, y, h * open + q * (i + 0.5)), color, bevel=0)
    m.box((0.6, w + 0.6, 0.6), (out + 0.24, y, h + 0.35), "sheet_dark", bevel=0.05)
    if posts:
        for s in (-1, 1):
            m.cyl(0.14, 1.1, (out + 0.9, y + s * (w / 2 + 0.4), 0.55), "band_yellow", seg=8)
            m.cyl(0.147, 0.22, (out + 0.9, y + s * (w / 2 + 0.4), 0.68), "band_black", seg=8)


def hall(m, L, W, H, x=0, y=0, z=0, wall="sheet", roof="sheet_dark", rise=None, turn=0, bay=6.0, plinth="concrete2", vents=2, lights=True, strip=True, ridge=True):
    """Steel hall with a pitched roof; its ridge runs along local X. Columns, gutters, rainwater pipes, a band of windows under the roof."""
    rise = rise or W * 0.10
    a = math.degrees(math.atan2(rise, W / 2))
    S = math.hypot(rise, W / 2) + 0.5
    ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
    n = max(2, round(L / bay))
    with m.at(x, y, z, turn):
        m.box((L, W, H), (0, 0, H / 2), wall, bevel=0)
        m.box((L + 0.24, W + 0.24, 2.2), (0, 0, 0.2), plinth, bevel=0.02)
        m.prism([(-W / 2, 0), (W / 2, 0), (0, rise)], L, (0, 0, H - 0.01), wall, bevel=0, rot=(0, 0, 90))
        for s in (-1, 1):
            cy, cz = s * (S / 2) * ca, H + rise - (S / 2) * sa
            m.box((L + 1.0, S, 0.16), (0, cy, cz + 0.08), roof, bevel=0, rot=(-s * a, 0, 0))
            ey, ez = s * S * ca, H + rise - S * sa
            m.box((L + 1.0, 0.24, 0.22), (0, ey, ez), "tank_grey", bevel=0)
            for i in range(n + 1):
                px = -L / 2 + 0.15 + (L - 0.3) * i / n
                m.box((0.28, 0.24, H), (px, s * (W / 2 + 0.06), H / 2), "steel", bevel=0)
                if i % 2:
                    m.cyl(0.09, H - 0.1, (px + 0.35, s * (W / 2 + 0.16), H / 2), "tank_grey", seg=6)
            for i in range(n):
                px = -L / 2 + L * (i + 0.5) / n
                if strip:
                    m.box((L / n - 0.7, 0.12, 1.2), (px, s * (W / 2 + 0.03), H - 1.2), "window", bevel=0)
                    m.box((0.08, 0.16, 1.2), (px, s * (W / 2 + 0.04), H - 1.2), "tank_grey", bevel=0)
                if lights and i % 2 == 0:
                    m.box((1.3, S * 0.62, 0.05), (px, cy * 1.0, cz + 0.17), "skylight", bevel=0, rot=(-s * a, 0, 0))
        if ridge:  # raised ventilation along the ridge
            m.box((L * 0.84, 2.2, 0.7), (0, 0, H + rise + 0.2), "dark", bevel=0)
            m.prism([(-1.7, 0), (1.7, 0), (0, 0.55)], L * 0.86, (0, 0, H + rise + 0.62), roof, bevel=0, rot=(0, 0, 90))
        else:
            m.box((L + 1.0, 0.7, 0.14), (0, 0, H + rise + 0.10), "tank_grey", bevel=0)
        for i in range(vents):
            px = -L / 2 + L * (i + 0.5) / vents
            for s in (-1, 1):
                cy, cz = s * W * 0.31, H + rise * (1 - 0.62) + 0.1
                m.cyl(0.42, 0.7, (px, cy, cz + 0.3), "steel", seg=12)
                m.ball(0.62, (px, cy, cz + 0.95), "pipe", scale=(1, 1, 0.75), seg=12)


def arch_hangar(m, x, y, z, W=44, D=32, H=15, turn=0, number="1", shell="sheet", wall="sheet_white", inside=True, door_h=None):
    """Aircraft hangar with an arched roof. It is hollow; its sliding doors stand half open. The opening looks to local +X."""
    side, dh, dw, K = H * 0.36, door_h or H * 0.62, W * 0.86, 18
    outer = [(-W / 2, 0), (-W / 2, side)]
    outer += [(-math.cos(math.pi * i / K) * W / 2, side + math.sin(math.pi * i / K) * (H - side)) for i in range(1, K)] + [(W / 2, side), (W / 2, 0)]
    t = 0.7
    inner = [((W / 2 - t) * px / (W / 2), pz * (H - t) / H if pz else 0) for px, pz in outer]
    with m.at(x, y, z, turn):
        m.prism(outer + inner[::-1], D, (0, 0, 0), shell, bevel=0, rot=(0, 0, 90))
        m.prism(inner, 0.4, (-D / 2 + 0.3, 0, 0), wall, bevel=0, rot=(0, 0, 90))
        gate_ = [(dw / 2, 0), (dw / 2, dh), (-dw / 2, dh), (-dw / 2, 0)]
        m.prism(outer + gate_, 0.4, (D / 2 - 0.25, 0, 0), wall, bevel=0, rot=(0, 0, 90))
        for s in (-1, 1):
            m.box((D + 0.2, 0.9, 1.0), (0, s * W / 2, 0.3), "concrete2", bevel=0.03)
        n = round(D / 4.4)
        for i in range(n + 1):  # steel ribs carry the roof
            ribs = [(px * 1.008, pz * 1.012) for px, pz in outer]
            m.prism(ribs + outer[::-1], 0.32, (-D / 2 + 0.16 + (D - 0.32) * i / n, 0, 0), "steel", bevel=0, rot=(0, 0, 90))
        m.box((D * 0.86, 1.5, 0.6), (0, 0, H + 0.2), "dark", bevel=0)
        m.box((D * 0.88, 2.3, 0.16), (0, 0, H + 0.58), "sheet_dark", bevel=0.03)
        for k in (-1, 1):
            for i in range(3):
                px, py, pz = -D * 0.3 + D * 0.3 * i, k * W * 0.25, side + math.sin(math.acos(0.5)) * (H - side)
                m.box((2.6, 4.2, 0.08), (px, py, pz + 0.08), "skylight", bevel=0, rot=(-k * math.degrees(math.atan((H - side) / (W / 2) * 0.577)), 0, 0))
        # rail and leaves of the doors; the two in the middle are pushed behind the others
        m.box((0.9, W * 0.98, 0.5), (D / 2 + 0.35, 0, dh + 0.25), "steel", bevel=0.03)
        m.box((1.6, W * 0.98, 0.06), (D / 2 + 0.5, 0, 0.02), "steel", bevel=0)
        lw = dw / 6
        for k in (-1, 1):
            for pos, off in ((2.5, 0.72), (2.18, 0.46), (1.62, 0.2)):
                m.box((0.2, lw - 0.06, dh - 0.1), (D / 2 + off, k * pos * lw, dh / 2), wall, bevel=0)
                m.box((0.06, lw * 0.7, 1.0), (D / 2 + off + 0.1, k * pos * lw, dh * 0.72), "window", bevel=0)
                m.box((0.06, lw - 0.1, 0.55), (D / 2 + off + 0.1, k * pos * lw, 0.32), "band_yellow", bevel=0)
        m.box((0.1, W * 0.42, 1.9), (D / 2 + 0.06, 0, dh + 1.75), "team2", bevel=0)
        with m.at(D / 2 + 0.13, 0, dh + 1.75):
            digits_up(m, number, 1.35)
        if inside:
            paving(m, -D / 2 + 0.3, -W / 2 + 0.7, D / 2, W / 2 - 0.7, 0.03, "concrete")
            for k in (-0.26, 0, 0.26):
                m.box((D * 0.8, 0.35, 0.12), (0, k * W, H * (0.80 if k else 0.90)), "lamp", bevel=0)
            for i in range(4):
                m.box((1.8, 0.9, 1.1), (-D / 2 + 1.4, -W * 0.32 + i * W * 0.21, 0.55), ("box_red", "box_grey", "band_yellow", "box_green")[i], bevel=0.04)
            m.mark("light", (D * 0.2, 0, H * 0.6))


def digits_up(m, text, h, color="steam_white"):
    """Upright numbers on a wall that looks to +X."""
    w, t = h * 0.5, h * 0.16
    for i, ch in enumerate(text):
        o = (i - (len(text) - 1) / 2) * w * 1.7
        for s in m.DIGITS[ch]:
            flat = s in "agd"
            py = 0 if flat else w / 2 if s in "bc" else -w / 2
            pz = {"a": h / 2, "g": 0, "d": -h / 2}.get(s, h / 4 if s in "bf" else -h / 4)
            m.box((0.03, (w if flat else 0) + t, (0 if flat else h / 2) + t), (0, o + py, pz), color, bevel=0)


# ---------------------------------------------------------------- vehicles that stand around
def wheels(m, xs, y, r=0.5, w=0.34):
    for px in xs:
        m.cyl(r, w, (px, y, r), "rubber", "y", seg=12, mirror=True)
        m.cyl(r * 0.5, w + 0.04, (px, y, r), "tank_grey", "y", seg=8, mirror=True)


def truck(m, x, y, z, turn=0, color="olive", load="tarp", long=9.0):
    """Lorry with three axles. load: tarp, tank, box, flat, crane, fire."""
    with m.at(x, y, z, turn):
        f = long / 2
        m.box((long - 0.6, 1.0, 0.28), (-0.2, 0, 0.95), "dark", bevel=0)
        m.box((2.2, 2.45, 1.95), (f - 1.25, 0, 1.95), color, bevel=0.10, top=(0.88, 0.94), shift=(-0.1, 0))
        m.box((0.06, 2.0, 0.85), (f - 0.22, 0, 2.35), "glass", bevel=0, rot=(0, -7, 0))
        m.box((0.9, 2.48, 0.6), (f - 1.15, 0, 2.35), "glass", bevel=0)
        m.box((0.4, 2.4, 0.5), (f - 0.12, 0, 0.95), "dark", bevel=0.05)
        m.box((0.05, 0.4, 0.2), (f + 0.09, 0.85, 1.0), "lamp", bevel=0, mirror=True)
        b, c = long - 2.9, -1.45 + 0.1
        if load == "tank":
            m.loft([(c - b / 2, 0.9, 0.7, 2.15), (c - b / 2 + 0.3, 1.18, 0.95, 2.15), (c + b / 2 - 0.3, 1.18, 0.95, 2.15), (c + b / 2, 0.9, 0.7, 2.15)], color, seg=16, square=2.6)
            m.box((b * 0.8, 0.7, 0.1), (c, 0, 3.12), "steel", bevel=0)
            for q in (-0.25, 0.25):
                m.cyl(0.3, 0.2, (c + b * q, 0, 3.2), "steel", seg=10)
            m.box((b, 2.3, 0.2), (c, 0, 1.15), "dark", bevel=0)
        elif load == "box":
            m.box((b, 2.5, 2.6), (c, 0, 2.5), "sheet_white" if color != "olive" else "olive_dark", bevel=0.05)
        elif load == "flat":
            m.box((b, 2.5, 0.22), (c, 0, 1.25), "wood", bevel=0)
        elif load == "fire":
            m.box((b, 2.5, 2.1), (c, 0, 2.15), color, bevel=0.06)
            for q in (-0.28, 0.05, 0.36):
                m.box((b * 0.24, 2.54, 1.1), (c + b * q, 0, 2.05), "tank_grey", bevel=0)
            m.box((b * 1.1, 0.7, 0.18), (c + 0.4, 0, 3.4), "chrome", bevel=0)
            m.box((0.3, 1.7, 0.2), (f - 1.2, 0, 3.05), "screen", bevel=0.04)
            m.cyl(0.12, 1.2, (c + b / 2 - 0.4, 0, 3.5), "box_red", "x", seg=8)
        else:
            m.box((b, 2.5, 0.75), (c, 0, 1.5), color, bevel=0.02)
            m.box((b - 0.05, 2.46, 1.5), (c, 0, 2.55), load, bevel=0.2)
        wheels(m, (f - 1.35, -f + 2.7, -f + 1.4), 1.05, 0.52)


def car(m, x, y, z, turn=0, color="tank_grey", pickup=False):
    with m.at(x, y, z, turn):
        m.box((4.7, 1.85, 0.7), (0, 0, 0.72), color, bevel=0.14, seg=2)
        if pickup:
            m.box((1.7, 1.7, 0.75), (0.35, 0, 1.4), "glass", bevel=0.12, top=(0.72, 0.86))
            m.box((1.2, 1.5, 0.06), (0.35, 0, 1.79), color, bevel=0)
            m.box((1.9, 1.5, 0.1), (-1.3, 0, 1.08), "dark", bevel=0)
        else:
            m.box((2.6, 1.66, 0.66), (-0.25, 0, 1.36), "glass", bevel=0.16, top=(0.68, 0.84))
            m.box((1.6, 1.38, 0.05), (-0.25, 0, 1.70), color, bevel=0)
        m.box((0.05, 0.36, 0.14), (2.34, 0.62, 0.78), "lamp", bevel=0, mirror=True)
        wheels(m, (1.45, -1.45), 0.80, 0.34, 0.24)


def tug(m, x, y, z, turn=0):
    """Flat tractor that pulls aircraft."""
    with m.at(x, y, z, turn):
        m.box((4.4, 2.2, 0.75), (0, 0, 0.75), "band_yellow", bevel=0.10)
        m.box((1.3, 1.5, 0.9), (0.7, 0, 1.5), "glass", bevel=0.06, top=(0.85, 0.9))
        m.box((1.4, 1.6, 0.08), (0.7, 0, 1.98), "band_yellow", bevel=0)
        m.box((4.5, 2.24, 0.16), (0, 0, 0.62), "band_black", bevel=0)
        m.box((2.4, 0.14, 0.12), (3.3, 0, 0.45), "steel", bevel=0)
        wheels(m, (1.4, -1.4), 0.95, 0.46, 0.36)


def bomb_trolley(m, x, y, z, turn=0, kind="bomb", count=3):
    with m.at(x, y, z, turn):
        m.box((3.4, 1.7, 0.18), (0, 0, 0.62), "band_yellow", bevel=0.03)
        m.box((1.4, 0.1, 0.1), (2.3, 0, 0.5), "steel", bevel=0)
        wheels(m, (1.1, -1.1), 0.72, 0.28, 0.18)
        for i in range(count):
            m.ordnance(kind, (0, (i - (count - 1) / 2) * 0.5, 0.92), mirror=False)


def power_cart(m, x, y, z, turn=0):
    with m.at(x, y, z, turn):
        m.box((2.6, 1.4, 1.1), (0, 0, 0.95), "band_yellow", bevel=0.06)
        m.box((1.0, 1.42, 0.6), (0.5, 0, 0.95), "dark", bevel=0)
        m.cyl(0.07, 0.5, (-0.9, 0.3, 1.7), "burnt", seg=6)
        m.box((1.2, 0.08, 0.08), (1.8, 0, 0.45), "steel", bevel=0)
        wheels(m, (0.85, -0.85), 0.6, 0.26, 0.16)


def mast_light(m, x, y, z, h=20, turn=0):
    """High mast with a ring of floodlights, as on aprons, harbours and depots."""
    with m.at(x, y, z, turn):
        m.cyl(0.55, 0.9, (0, 0, 0.3), "concrete2", seg=10)
        m.cyl(0.26, h, (0, 0, h / 2), "tank_grey", seg=10, r2=0.13)
        m.box((0.3, 3.6, 0.2), (0, 0, h), "steel", bevel=0)
        m.box((1.0, 3.4, 0.08), (-0.3, 0, h - 1.0), "steel", bevel=0)
        for q in (-1.4, -0.47, 0.47, 1.4):
            m.box((0.34, 0.74, 0.56), (0.24, q, h + 0.22), "dark", bevel=0.03, rot=(0, 30, 0))
            m.box((0.05, 0.64, 0.46), (0.40, q, h + 0.13), "lamp", bevel=0, rot=(0, 30, 0))
        m.mark("light", (0.6, 0, h))
        m.mark("beacon", (0, 0, h + 0.8))


# ---------------------------------------------------------------- things that stand in yards
def wall_line(m, pts, h=2.6, t=0.3, color="bunker", z=0.0, step=4.0):
    """Concrete wall around a site, with posts and a coping."""
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        L = math.dist((x0, y0), (x1, y1))
        n = max(1, round(L / step))
        with m.at(x0, y0, z, math.degrees(math.atan2(y1 - y0, x1 - x0))):
            m.box((L, t, h + 0.6), (L / 2, 0, (h - 0.6) / 2), color, bevel=0)
            m.box((L + 0.1, t + 0.18, 0.14), (L / 2, 0, h + 0.05), "concrete", bevel=0)
            for i in range(n + 1):
                m.box((0.5, t + 0.24, h + 0.2), (L * i / n, 0, h / 2), color, bevel=0)


def guard_house(m, x, y, z, turn=0, gate_=7.0):
    """Booth with windows all around, a barrier, a stop line and posts against cars. The barrier lies to local -Y."""
    with m.at(x, y, z, turn):
        m.box((3.4, 3.0, 0.3), (0, 0, 0.15), "concrete", bevel=0.03)
        m.box((2.8, 2.4, 2.5), (0, 0, 1.5), "plaster_white", bevel=0)
        m.box((2.84, 2.44, 0.95), (0, 0, 1.95), "window", bevel=0)
        for s in (-1, 1):
            for q in (-1, 1):
                m.box((0.2, 0.2, 2.5), (s * 1.34, q * 1.14, 1.5), "plaster_white", bevel=0)
        m.box((3.6, 3.2, 0.24), (0, 0, 2.85), "team2", bevel=0.03)
        m.box((0.7, 0.7, 0.45), (0.4, 0.2, 3.15), "box_grey", bevel=0.03)
        m.box((0.5, 0.5, 1.1), (0, -2.2, 0.55), "band_yellow", bevel=0.04)
        for i in range(8):
            m.box((0.14, gate_ / 8, 0.16), (0, -2.2 - gate_ * (i + 0.5) / 8, 1.02), "band_red" if i % 2 else "steam_white", bevel=0)
        stripe(m, 1.3, -2.4, 1.3, -2.2 - gate_, 0.4, 0.02)


def bollards(m, x0, y0, x1, y1, n, z):
    for i in range(n):
        q = (i + 0.5) / n
        m.cyl(0.15, 0.95, (x0 + (x1 - x0) * q, y0 + (y1 - y0) * q, z + 0.47), "steel", seg=8)
        m.cyl(0.156, 0.14, (x0 + (x1 - x0) * q, y0 + (y1 - y0) * q, z + 0.78), "band_yellow", seg=8)


def hedge(m, x0, y0, x1, y1, z, h=1.0, w=1.0, seed=1):
    """Cut hedge, a little uneven."""
    rng = random.Random(seed)
    L, t = math.dist((x0, y0), (x1, y1)), math.degrees(math.atan2(y1 - y0, x1 - x0))
    n = max(1, round(L / 1.6))
    with m.at(x0, y0, z, t):
        for i in range(n):
            k = rng.uniform(0.9, 1.08)
            m.box((L / n * 1.06, w * k, h * k), (L * (i + 0.5) / n, 0, h * k / 2), "leaf", bevel=0.18, rot=(0, 0, rng.uniform(-3, 3)))


def parking(m, x, y, z, n=8, turn=0, deep=5.4, width=2.7, seed=1, fill=0.6, ground="asphalt"):
    """Row of parking bays with cars; they open to local -Y."""
    rng = random.Random(seed)
    colors = ("tank_grey", "steam_white", "navy", "band_black", "paint_red", "sky_dark", "paint_white", "navy2")
    with m.at(x, y, z, turn):
        w = n * width
        if ground:
            paving(m, -w / 2 - 0.4, -deep - 6.2, w / 2 + 0.4, 0.4, 0.02, ground)
        for i in range(n + 1):
            stripe(m, -w / 2 + i * width, -deep, -w / 2 + i * width, 0, 0.12, 0.03)
        for i in range(n):
            if rng.random() < fill:
                car(m, -w / 2 + (i + 0.5) * width + rng.uniform(-0.1, 0.1), -deep / 2 + rng.uniform(-0.2, 0.3), 0.02, 90 * rng.choice((1, -1)) + rng.uniform(-2, 2), rng.choice(colors), rng.random() < 0.2)


def helipad(m, x, y, z, r=10):
    m.cyl(r, 0.04, (x, y, z + 0.01), "tarmac", seg=36)
    for q, c in ((0.97, "steam_white"), (0.90, "tarmac"), (0.62, "band_yellow"), (0.58, "tarmac")):
        m.cyl(r * q, 0.02, (x, y, z + 0.035 + (1 - q) * 0.03), c, seg=36)
    k = r / 13.4
    for s in (-1, 1):
        stripe(m, x - 3.6 * k, y + s * 2.2 * k, x + 3.6 * k, y + s * 2.2 * k, 0.9 * k, z + 0.07)
    stripe(m, x, y - 2.2 * k, x, y + 2.2 * k, 0.9 * k, z + 0.07)
    for i in range(10):
        a = math.tau * i / 10
        m.cyl(0.14, 0.14, (x + math.cos(a) * r * 1.04, y + math.sin(a) * r * 1.04, z + 0.07), "green_lamp", seg=6)


def transformer(m, x, y, z, turn=0, k=1.0):
    """Power transformer: tank, radiators, oil drum on top, three bushings."""
    with m.at(x, y, z, turn, k):
        m.box((6.4, 4.2, 0.4), (0, 0, 0.2), "concrete", bevel=0.03)
        m.box((4.4, 2.2, 3.0), (0, 0, 1.95), "tank_grey", bevel=0.10)
        for s in (-1, 1):
            for i in range(9):
                m.box((0.10, 0.75, 2.3), (-1.8 + i * 0.45, s * 1.55, 1.9), "box_grey", bevel=0)
        m.cyl(0.42, 3.0, (-0.2, 0.8, 4.05), "tank_grey", "x", seg=12)
        for i in range(3):
            m.cyl(0.12, 1.7, (-1.4 + i * 1.4, -0.5, 4.2), "insulator", seg=8, r2=0.07)
            for q in range(5):
                m.cyl(0.24 - q * 0.02, 0.09, (-1.4 + i * 1.4, -0.5, 3.65 + q * 0.28), "insulator", seg=10)
        m.box((0.7, 0.5, 1.5), (2.5, 0.6, 1.3), "box_grey", bevel=0.03)


def fire_wall(m, x, y, z, d=6, h=5.5):
    m.box((0.4, d, h), (x, y, z + h / 2), "bunker", bevel=0)


def portal(m, x, y, z, w, h, n=6, turn=0):
    """Steel gate of a switchyard with insulators and wires."""
    with m.at(x, y, z, turn):
        for s in (-1, 1):
            lattice(m, 0, s * w / 2, 0, h, 1.1, 0.7, "steel", 5, 0.12)
        for q in (-0.35, 0.35):
            m.box((0.12, w, 0.12), (q, 0, h - 0.1), "steel", bevel=0)
            m.box((0.12, w, 0.12), (q, 0, h - 0.9), "steel", bevel=0)
        for i in range(int(w / 1.2)):
            m.box((0.8, 0.08, 0.08), (0, -w / 2 + 0.6 + i * 1.2, h - 0.5), "steel", bevel=0, rot=(0, 45 if i % 2 else -45, 0))
        for i in range(n):
            q = -w / 2 + w * (i + 0.5) / n
            m.cyl(0.05, 1.5, (0, q, h - 1.7), "steel", seg=5)
            for j in range(4):
                m.cyl(0.2, 0.09, (0, q, h - 1.2 - j * 0.32), "insulator", seg=8)


def wires(m, a, b, n, w, sag=0.6, t=0.05):
    """n sagging wires from the line through a to the line through b; they lie w apart along Y."""
    for i in range(n):
        q = -w / 2 + w * (i + 0.5) / n
        pts = [(a[0] + (b[0] - a[0]) * k / 4, a[1] + (b[1] - a[1]) * k / 4 + q, a[2] + (b[2] - a[2]) * k / 4 - sag * math.sin(math.pi * k / 4)) for k in range(5)]
        for p, r in zip(pts, pts[1:]):
            L = math.dist(p, r)
            m.box((L, t, t), tuple((u + v) / 2 for u, v in zip(p, r)), "wire", bevel=0, rot=(0, -math.degrees(math.asin((r[2] - p[2]) / L)), math.degrees(math.atan2(r[1] - p[1], r[0] - p[0]))))


def fan_deck(m, x, y, z, nx, ny, s=6.0, h=9.0, color="sheet"):
    """Air cooler on columns, seen from above as a field of large fans; pitched rows of ribs under a wind wall."""
    with m.at(x, y, z):
        w, d = nx * s, ny * s
        for i in range(nx + 1):
            for k in range(ny + 1):
                m.box((0.45, 0.45, h), (-w / 2 + i * s, -d / 2 + k * s, h / 2), "steel", bevel=0)
        for i in range(nx):
            for k in (0, ny):
                m.box((s * 1.3, 0.2, 0.2), (-w / 2 + (i + 0.5) * s, -d / 2 + k * s, h * 0.5), "steel", bevel=0, rot=(0, 52 if (i + k) % 2 else -52, 0))
        m.box((w + 0.6, d + 0.6, 0.5), (0, 0, h), "dark", bevel=0)
        for s_, (a, b, L, W) in enumerate(((0, d / 2, w, 0.25), (0, -d / 2, w, 0.25), (w / 2, 0, 0.25, d), (-w / 2, 0, 0.25, d))):
            m.box((L + 0.3, W + 0.3, 2.6), (a, b, h + 1.2), color, bevel=0)
        for i in range(nx):
            for k in range(ny):
                px, py = -w / 2 + (i + 0.5) * s, -d / 2 + (k + 0.5) * s
                m.cyl(s * 0.45, 1.1, (px, py, h + 1.0), "tank_grey", seg=20, cap=False)
                m.cyl(s * 0.44, 0.1, (px, py, h + 0.8), "hole", seg=20)
                for q in range(6):
                    m.box((s * 0.38, 0.55, 0.07), (px + math.cos(q * math.tau / 6) * s * 0.23, py + math.sin(q * math.tau / 6) * s * 0.23, h + 1.2), "tank_white", bevel=0, rot=(14, 0, q * 60))
                m.cyl(s * 0.07, 0.4, (px, py, h + 1.25), "steel", seg=8)
        for i in range(1, nx):
            m.box((0.7, d, 0.1), (-w / 2 + i * s, 0, h + 1.75), "steel", bevel=0)


def pipe_rack(m, x0, y0, x1, y1, z, h=5.0, n=4, r=0.22):
    """Bridge of steel that carries a bundle of pipes. Runs along X or along Y."""
    L, t = math.dist((x0, y0), (x1, y1)), math.degrees(math.atan2(y1 - y0, x1 - x0))
    k = max(1, round(L / 6))
    with m.at(x0, y0, z, t):
        for i in range(k + 1):
            for s in (-1, 1):
                m.box((0.3, 0.3, h + 0.8), (L * i / k, s * 1.5, (h + 0.8) / 2), "steel", bevel=0)
            m.box((0.24, 3.2, 0.3), (L * i / k, 0, h - 0.15), "steel", bevel=0)
        for i in range(n):
            q = -1.1 + 2.2 * i / max(1, n - 1)
            m.cyl(r * (1.3 if i == 1 else 0.8), L + 1, (L / 2, q, h + r), ("pipe", "tank_grey", "band_yellow", "pipe")[i % 4], "x", seg=10)


def stacks(m, x, y, z, nx, ny, seed=1, high=3, turn=0, L=12.2):
    """Containers in rows, up to 'high' on top of each other."""
    rng = random.Random(seed)
    colors = ("box_red", "box_green", "sheet_blue", "box_orange", "box_grey", "sheet_rust", "sheet_white", "sheet_green")
    with m.at(x, y, z, turn):
        for i in range(nx):
            for k in range(ny):
                for f in range(rng.choice((1, 2, 2, 3, 3)) if high > 2 else rng.randint(1, high)):
                    if f < high:
                        container(m, (i - (nx - 1) / 2) * (L + 0.9), (k - (ny - 1) / 2) * 2.75, f * 2.62, rng.choice(colors), 0, L)


def solar(m, x, y, z, nx, ny, turn=0, k=1.0):
    """Rows of solar panels on a roof."""
    with m.at(x, y, z, turn, k):
        for i in range(ny):
            m.box((nx * 1.1, 1.75, 0.08), (0, (i - (ny - 1) / 2) * 2.6, 0.55), "curtain_dark", bevel=0, rot=(22, 0, 0))
            m.box((nx * 1.1 + 0.1, 0.08, 0.12), (0, (i - (ny - 1) / 2) * 2.6 - 0.82, 0.26), "chrome", bevel=0)
            m.box((nx * 1.1, 0.1, 0.8), (0, (i - (ny - 1) / 2) * 2.6 + 0.7, 0.4), "steel", bevel=0)


def rounded(w, d, r, n=5):
    """Outline of a rectangle with round corners."""
    pts = []
    for cx, cy, a in ((w / 2 - r, d / 2 - r, 0), (-w / 2 + r, d / 2 - r, 90), (-w / 2 + r, -d / 2 + r, 180), (w / 2 - r, -d / 2 + r, 270)):
        for i in range(n + 1):
            q = math.radians(a + 90 * i / n)
            pts.append((cx + math.cos(q) * r, cy + math.sin(q) * r))
    return pts


def grow(pts, d):
    """The same outline, d metres larger on every side (for convex outlines around the origin)."""
    out = []
    for i, p in enumerate(pts):
        a, b = pts[i - 1], pts[(i + 1) % len(pts)]
        nx, ny = b[1] - a[1], a[0] - b[0]
        L = math.hypot(nx, ny) or 1
        out.append((p[0] + nx / L * d, p[1] + ny / L * d))
    return out


def glass_house(m, pts, floors, x=0, y=0, z=0, fh=3.8, glass="curtain", slab="concrete", turn=0, roof="roof_gravel", parapet_=0.9, first=None):
    """Modern building with any outline: glass from floor to ceiling between thin slabs."""
    with m.at(x, y, z, turn):
        m.plan(grow(pts, 0.25), 0.5, (0, 0, -0.15), "concrete2", bevel=0)
        for f in range(floors):
            m.plan(pts, fh - 0.45, (0, 0, f * fh + 0.2), first if first and f == 0 else glass, bevel=0)
            m.plan(grow(pts, 0.45), 0.45, (0, 0, (f + 1) * fh - 0.25), slab, bevel=0)
        top = floors * fh + 0.2
        m.plan(grow(pts, 0.45), parapet_, (0, 0, top), slab, bevel=0)
        m.plan(grow(pts, 0.05), 0.06, (0, 0, top + parapet_ - 0.03), roof, bevel=0)
    return z + floors * fh + 0.2 + parapet_


# ---------------------------------------------------------------- army things
def gable_roof(m, L, W, x, y, z, rise=3.0, color="sheet_dark", wall="plaster_sand", over=0.6, turn=0):
    """Pitched roof on top of a house; its ridge runs along local X."""
    a = math.degrees(math.atan2(rise, W / 2))
    S = math.hypot(rise, W / 2) + over
    ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
    with m.at(x, y, z, turn):
        m.prism([(-W / 2, 0), (W / 2, 0), (0, rise)], L, (0, 0, -0.02), wall, bevel=0, rot=(0, 0, 90))
        for s in (-1, 1):
            m.box((L + 2 * over, S, 0.16), (0, s * (S / 2) * ca, rise - (S / 2) * sa + 0.08), color, bevel=0, rot=(-s * a, 0, 0))
            m.box((L + 2 * over, 0.2, 0.18), (0, s * S * ca, rise - S * sa), "tank_grey", bevel=0)
        m.box((L + 2 * over, 0.6, 0.14), (0, 0, rise + 0.10), "tank_grey", bevel=0)


def watch_tower(m, x, y, z, h=8.0, turn=0):
    """Guard tower: steel legs, cabin with windows all around, search light, ladder."""
    with m.at(x, y, z, turn):
        lattice(m, 0, 0, 0, h, 3.0, 2.3, "steel", 3, 0.18)
        m.box((3.4, 3.4, 0.25), (0, 0, h), "steel", bevel=0)
        m.box((2.8, 2.8, 1.1), (0, 0, h + 0.65), "sheet_green", bevel=0)
        m.box((2.7, 2.7, 1.0), (0, 0, h + 1.65), "window", bevel=0)
        for s in (-1, 1):
            for q in (-1, 1):
                m.box((0.16, 0.16, 2.2), (s * 1.36, q * 1.36, h + 1.2), "sheet_green", bevel=0)
        m.box((3.9, 3.9, 0.22), (0, 0, h + 2.3), "sheet_green", bevel=0.04)
        m.box((1.0, 1.0, 0.04), (0, 0, h + 2.43), "team2", bevel=0)
        m.cyl(0.32, 0.4, (1.5, 0, h + 2.7), "dark", "x", seg=12)
        m.cyl(0.27, 0.05, (1.72, 0, h + 2.7), "lamp", "x", seg=12)
        for i in range(int(h / 0.45)):
            m.box((0.05, 0.5, 0.05), (-1.75, 0, 0.3 + i * 0.45), "steel", bevel=0)


def tank_dummy(m, x, y, z, turn=0, color="olive", barrel=True, turret=True, bare=False):
    """Battle tank as it stands in a yard; bare: only the hull, in red primer."""
    c = "rust" if bare else color
    d = "rust" if bare else "olive_dark"
    with m.at(x, y, z, turn):
        m.prism([(-3.4, 0.55), (3.0, 0.55), (3.7, 1.1), (2.6, 1.5), (-3.5, 1.5)], 2.1, (0, 0, 0), c, bevel=0)
        m.box((6.6, 3.5, 0.36), (-0.2, 0, 1.36), c, bevel=0)
        for s in (-1, 1):
            m.prism([(-3.3, 0.35), (-2.6, 0.02), (2.4, 0.02), (3.4, 0.6), (3.2, 1.05), (-3.4, 1.05)], 0.6, (0, s * 1.46, 0), "track", bevel=0)
            for i in range(6):
                m.cyl(0.33, 0.12, (-2.3 + i * 0.93, s * 1.78, 0.42), "dark", "y", seg=10)
        if turret:
            m.plan([(1.7, 0.7), (0.7, 1.45), (-1.7, 1.4), (-2.2, 1.0), (-2.2, -1.0), (-1.7, -1.4), (0.7, -1.45), (1.7, -0.7)], 0.75, (-0.2, 0, 1.55), d if bare else c, bevel=0, top=0.86)
            m.cyl(0.32, 0.12, (-0.9, 0.5, 2.36), d, seg=10)
            if barrel:
                m.cyl(0.085, 4.6, (3.7, 0, 1.92), "gun" if not bare else "rust", "x", seg=8)
                m.cyl(0.13, 0.8, (3.4, 0, 1.92), "gun" if not bare else "rust", "x", seg=8)


def column_crane(m, x, y, z, h=14, reach=20, name="crane", color="band_yellow", slab_=True):
    """Tower crane: only its upper part turns."""
    if slab_:
        m.box((4.6, 4.6, 0.6), (x, y, z + 0.3), "concrete", bevel=0.03)
    lattice(m, x, y, z + 0.5, h, 1.7, 1.7, color, max(4, round(h / 2.2)), 0.16)
    with m.part(name, (x, y, z + h + 0.5)):
        with m.at(x, y, z + h + 0.5):
            m.cyl(1.2, 0.5, (0, 0, 0.25), "steel", seg=16)
            m.box((1.7, 1.7, 1.8), (0, 0, 1.3), color, bevel=0.05)
            m.box((1.3, 1.2, 1.7), (1.2, -1.3, 1.2), "glass", bevel=0.05)
            lattice(m, 0, 0, 2.2, 4.4, 1.3, 0.4, color, 3, 0.13)
            for s in (-1, 1):
                m.box((reach, 0.16, 0.16), (reach / 2, s * 0.6, 2.3), color, bevel=0)
            m.box((reach, 0.16, 0.16), (reach / 2, 0, 3.4), color, bevel=0)
            n = round(reach / 1.5)
            for i in range(n):
                for s in (-1, 1):
                    m.box((1.8, 0.09, 0.09), ((i + 0.5) * reach / n, s * 0.3, 2.85), color, bevel=0, rot=(s * 28, 38 if i % 2 else -38, 0))
            m.box((6.4, 1.3, 0.3), (-3.4, 0, 2.3), color, bevel=0)
            m.box((2.0, 1.7, 1.8), (-5.6, 0, 1.7), "concrete2", bevel=0.04)
            L = math.hypot(reach * 0.72, 3.2)
            m.box((L, 0.07, 0.07), (reach * 0.36, 0, 5.0), "wire", bevel=0, rot=(0, math.degrees(math.atan2(3.2, reach * 0.72)), 0))
            m.box((7.0, 0.07, 0.07), (-2.8, 0, 4.6), "wire", bevel=0, rot=(0, -36, 0))
            q = reach * 0.68
            m.box((1.1, 1.3, 0.4), (q, 0, 2.05), "steel", bevel=0)
            m.cyl(0.04, h * 0.45, (q, 0, 2.0 - h * 0.225), "wire", seg=4)
            m.box((0.4, 0.4, 0.7), (q, 0, 1.8 - h * 0.45), "dark", bevel=0.04)


def missile_body(m, L, r, color="tank_white", nose="round_grey", fins_=True):
    """Ballistic missile lying along X, its middle at the origin."""
    m.hull([(L / 2, 0.02, 0.02, 0.02, 0), (L / 2 - r * 1.2, r * 0.5, r * 0.5, r * 0.5, 0), (L / 2 - r * 3.4, r, r, r, 0), (-L / 2 + 0.2, r, r, r, 0), (-L / 2, r * 0.92, r * 0.92, r * 0.92, 0)], color, seg=16, fine=2)
    for q, c in ((0.24, "band_black"), (-0.06, "band_black"), (-0.38, "band_yellow")):
        m.cyl(r * 1.015, 0.16, (L * q, 0, 0), c, "x", seg=16)
    m.cyl(r * 0.62, 0.5, (-L / 2 - 0.2, 0, 0), "burnt", "x", seg=12)
    if fins_:
        for a in (45, 135):
            m.box((L * 0.09, r * 4.0, 0.05), (-L * 0.45, 0, 0), "round_grey", bevel=0, rot=(a, 0, 0))


def transporter(m, x, y, z, turn=0, L=17, tube="olive", r=1.0, up=0):
    """Heavy lorry with many axles that carries a missile in its tube. up: how far the tube is raised, in degrees."""
    with m.at(x, y, z, turn):
        m.box((L, 1.7, 0.6), (0, 0, 1.15), "dark", bevel=0)
        m.box((2.4, 3.0, 1.9), (L / 2 - 1.2, 0, 2.1), "olive", bevel=0.10, top=(0.84, 0.94), shift=(-0.15, 0))
        m.box((0.06, 2.6, 0.8), (L / 2 - 0.12, 0, 2.5), "glass", bevel=0, rot=(0, -9, 0))
        m.box((1.0, 3.04, 0.6), (L / 2 - 1.0, 0, 2.45), "glass", bevel=0)
        m.box((L * 0.72, 3.0, 0.24), (-L * 0.12, 0, 1.5), "olive_dark", bevel=0)
        n = round(L / 2.4)
        wheels(m, [L / 2 - 1.4 - i * (L - 2.6) / (n - 1) for i in range(n)], 1.3, 0.72, 0.5)
        for s in (-1, 1):
            m.box((1.6, 0.5, 0.8), (L * 0.18, s * 1.3, 1.1), "olive", bevel=0.04)
        K = L * 0.9
        with m.at(-L / 2 + 0.6, 0, 2.7):
            m.cyl(r, K, (math.cos(math.radians(up)) * K / 2, 0, math.sin(math.radians(up)) * K / 2), tube, "x", seg=18, rot=(0, -up, 0), bevel=0.05)
            for q in (0.06, 0.34, 0.62, 0.92):
                m.cyl(r * 1.06, 0.3, (math.cos(math.radians(up)) * K * q, 0, math.sin(math.radians(up)) * K * q), "olive_dark", "x", seg=18, rot=(0, -up, 0))
            if up:
                m.cyl(0.2, K * 0.5, (K * 0.3 * math.cos(math.radians(up)) + 1.4, 0, K * 0.16), "chrome", "x", seg=10, rot=(0, -up * 0.55, 0))


def magazine(m, x, y, turn=0, k=1.0):
    """Store for ammunition: a concrete vault under earth and grass. Only its front with the steel doors is open; it looks to local +Y."""
    with m.at(x, y, 0, turn, k):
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


def camouflage(m, x, y, z, w, d, h, turn=0, seed=1, color="net_green"):
    """Camouflage net in the colours of the country: held up by poles, sagging between them, pegged down around its rim."""
    import bmesh
    from mathutils import noise, Vector

    rng = random.Random(seed)
    nx, ny = max(6, round(w / 0.7)), max(6, round(d / 0.7))
    px, py = max(1, round(w / 4.2)), max(1, round(d / 4.2))
    poles = [
        (-w / 2 + w * (i + 0.5) / px + rng.uniform(-0.3, 0.3), -d / 2 + d * (k + 0.5) / py + rng.uniform(-0.3, 0.3), h * rng.uniform(0.90, 1.0))
        for i in range(px)
        for k in range(py)
    ]

    def height(u, v):
        X, Y = -w / 2 + w * u, -d / 2 + d * v
        near = min(math.hypot(X - p[0], Y - p[1]) for p in poles)
        top = sum(p[2] / (0.2 + math.hypot(X - p[0], Y - p[1]) ** 2) for p in poles) / sum(1 / (0.2 + math.hypot(X - p[0], Y - p[1]) ** 2) for p in poles)
        q = top * (0.86 + 0.14 * math.exp(-near * 0.75))
        # straight ropes lead from the outer poles down to the pegs, with folds between them
        rim = min(1, min(u, 1 - u) * w / 2.4) * min(1, min(v, 1 - v) * d / 2.4)
        q *= rim**0.7
        fold = 0.14 * (1 - rim) * math.sin((X + Y) * 3.1) + 0.20 * noise.noise(Vector((X * 0.6, Y * 0.6, seed)))
        out = 1 + 0.03 * math.sin((X - Y) * 2.2)
        return X * out, Y * out, max(0.03, q + fold * min(1, q))

    grid = [[height(i / nx, k / ny) for k in range(ny + 1)] for i in range(nx + 1)]

    def build():
        bm = bmesh.new()
        v = [[bm.verts.new(p) for p in row] for row in grid]
        for i in range(nx):
            for k in range(ny):
                a, b, c, e = v[i][k], v[i + 1][k], v[i + 1][k + 1], v[i][k + 1]
                for t in ((a, b, c), (a, c, e)) if (i + k) % 2 else ((a, b, e), (b, c, e)):
                    bm.faces.new(t)
        return bm

    with m.at(x, y, z, turn):
        m._emit(build, (0, 0, 0), (0, 0, 0), color, smooth=True)
        for q in poles:
            m.cyl(0.05, q[2], (q[0], q[1], q[2] / 2), "steel", seg=5)
        for i in range(0, nx + 1, 3):  # pegs and ropes
            for s in (0, ny):
                X, Y, Z = grid[i][s]
                m.box((0.05, 0.9, 0.05), (X, Y + (0.35 if s else -0.35), 0.12), "sandbag", bevel=0, rot=(-14 if s else 14, 0, 0))
