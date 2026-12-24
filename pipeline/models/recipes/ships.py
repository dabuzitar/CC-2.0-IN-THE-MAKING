"""
Warships. The water line is z = 0, the bow points to +X. Moving parts: turret, gun, spinner, dish. Marks: muzzle, wake, light, beacon.
Aircraft carriers follow AirSystem.FrameOf: the runway lies at y = +0.375 x radius, the stands at y = -0.28 x radius,
the deck at 0.52 x height (values from game/data/units/navy.json).
"""

import math
import bmesh
from kit import model


class Body:
    """Steel hull. edge(x) gives half the width of the deck, top(x) its height."""

    def __init__(self, m, L, W, deck, draft=1.4, sheer=0.8, color="hull", floor="deck", stem=0.90, bow=2.3, stern=0.16):
        self.L, self.W, self.deck, self.sheer, self.bow, self.stern = L, W, deck, sheer, bow, stern
        H = L / 2
        water = lambda t: (
            W / 2 * (0.93 * max(0, 1 - max(0, (t + 0.15) / (stem + 0.15)) ** 1.8) if t > -0.15 else 0.93 * (1 - 0.12 * ((-0.15 - t) / 0.85) ** 2))
        )
        self.water = lambda x: water(x / H)
        ts = [-1, -0.8, -0.55, -0.3, -0.05, 0.15, 0.32, 0.48, 0.62, 0.74, 0.83, stem, 0.95, 1]

        def build():
            bm = bmesh.new()
            rows = []
            for t in ts:
                x = t * H
                up = self.top(x)
                wide = self.edge(x)
                wl = water(t)
                low = (
                    -draft * (1 - max(0, (t - 0.55) / (stem - 0.55)) ** 2 if t < stem else 0) * (1 - 0.55 * max(0, (-0.55 - t) / 0.45))
                    if t < stem
                    else up * (t - stem) / (1 - stem)
                )
                pts = [
                    (0, low),
                    (wl * 0.78, low * 0.86 if low < 0 else low),
                    (wl, max(low, 0)),
                    (wl + (wide - wl) * 0.10, max(low, 0.34)),
                    (wl + (wide - wl) * 0.52, low + (up - low) * 0.62 if low > 0 else up * 0.60),
                    (wide, up),
                ]
                rows.append([[bm.verts.new((x, s * y, z)) for y, z in pts] for s in (1, -1)])
            for (a, b), (c, d) in zip(rows, rows[1:]):
                for i in range(5):
                    for p, q, flip in ((a, c, False), (b, d, True)):
                        f = [p[i], q[i], q[i + 1], p[i + 1]]
                        bm.faces.new(f if flip else f[::-1])
            a, b = rows[0]
            bm.faces.new(a + b[::-1])
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            for f in bm.faces:
                f.smooth = abs(f.normal.x) < 0.9
            return bm

        m._emit(build, (0, 0, 0), (0, 0, 0), lambda c, n: "waterline" if c.z < 0.06 else "band_black" if c.z < 0.30 and c.x < H * stem else color)

        def cover():
            bm = bmesh.new()
            left = [bm.verts.new((t * H, self.edge(t * H), self.top(t * H))) for t in ts]
            right = [bm.verts.new((t * H, -self.edge(t * H), self.top(t * H))) for t in ts]
            for i in range(len(ts) - 1):
                bm.faces.new((right[i], right[i + 1], left[i + 1], left[i]))
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            for f in bm.faces:
                if f.normal.z < 0:
                    f.normal_flip()
            return bm

        m._emit(cover, (0, 0, 0.01), (0, 0, 0), floor)
        m.mark("wake", (-H, 0, 0))

    def top(self, x):
        return self.deck + self.sheer * max(0, x / (self.L / 2)) ** 2.4

    def edge(self, x):
        t = x / (self.L / 2)
        return self.W / 2 * (max(0, 1 - ((t - 0.08) / 0.92) ** self.bow) if t > 0.08 else 1 - self.stern * ((-0.5 - t) / 0.5) ** 2 if t < -0.5 else 1)

    def paint(self, m, text, x, h):
        """Hull number near the bow. It follows the slope of the plates."""
        up = self.top(x)
        flare = (self.edge(x) - self.water(x)) * 0.48 / (up * 0.40)
        y = lambda q: self.edge(q) - (self.edge(q) - self.water(q)) * 0.48 * 0.52
        m.number(
            text, x, y(x) + 0.035, up * 0.79, h, turn=math.degrees(math.atan2(y(x - 0.6) - y(x + 0.6), 1.2)), lean=math.degrees(math.atan(flare))
        )

    def rails(self, m, x0, x1, h=0.62, step=1.5):
        """Railing along both edges of the deck."""
        n = max(1, round((x1 - x0) / step))
        xs = [x0 + (x1 - x0) * i / n for i in range(n + 1)]
        for s in (-1, 1):
            pts = [(x, s * (self.edge(x) - 0.08), self.top(x)) for x in xs]
            for x, y, z in pts:
                m.box((0.04, 0.04, h), (x, y, z + h / 2), "super", bevel=0)
            for (x, y, z), (u, v, w) in zip(pts, pts[1:]):
                L = math.dist((x, y), (u, v))
                for k in (0.52, 1):
                    m.box(
                        (L, 0.022, 0.022),
                        ((x + u) / 2, (y + v) / 2, (z + w) / 2 + h * k),
                        "super",
                        bevel=0,
                        rot=(0, -math.degrees(math.atan2(w - z, L)), math.degrees(math.atan2(v - y, u - x))),
                    )

    def bollards(self, m, xs):
        for x in xs:
            for s in (-1, 1):
                for q in (-0.12, 0.12):
                    m.cyl(0.07, 0.22, (x + q, s * (self.edge(x) - 0.32), self.top(x) + 0.11), "dark", seg=8, mirror=False)

    def anchor(self, m):
        x = self.L * 0.40
        y = self.edge(x) * 0.80
        for s in (-1, 1):
            m.box((0.10, 0.10, 0.50), (x, s * y, self.top(x) * 0.66), "dark", bevel=0.02)
            m.box((0.42, 0.10, 0.12), (x, s * y, self.top(x) * 0.66 - 0.24), "dark", bevel=0.02)
        for s in (-1, 1):
            m.cyl(0.20, 0.20, (self.L * 0.36, s * 0.38, self.top(self.L * 0.36) + 0.10), "hull_dark", seg=12)
            m.box((1.7, 0.05, 0.05), (self.L * 0.36 + 0.85, s * 0.38, self.top(self.L * 0.39) + 0.06), "dark", bevel=0, rot=(0, -3, 0))


# ---------------------------------------------------------------- pieces of a warship
def level(m, outline, h, z, x=0, y=0, color="super", top=0.95, glass=None, mullions=1.0, roof="hull_dark"):
    """One storey with sloping walls. glass = (height above the floor, height of the band of windows)."""
    m.plan(outline, h, (x, y, z), color, bevel=0.03, top=top)
    k = top
    m.plan([(a * k * 0.97, b * k * 0.95) for a, b in outline], 0.03, (x, y, z + h - 0.008), roof, bevel=0)
    if glass:
        a, b = glass
        k0 = 1 - (1 - top) * a / h
        ring = [(p * (k0 + 0.006), q * (k0 + 0.010)) for p, q in outline]
        m.plan(ring, b, (x, y, z + a), "glass", bevel=0, top=1 - (1 - top) * b / h)
        for (p, q), (r, s) in zip(ring, ring[1:] + ring[:1]):
            L = math.dist((p, q), (r, s))
            n = int(L / (0.62 * mullions))
            for i in range(n + 1):
                t = i / max(1, n)
                m.box((0.07, 0.07, b + 0.04), (x + (p + (r - p) * t) * 0.998, y + (q + (s - q) * t) * 0.998, z + a + b / 2), color, bevel=0)


def oct_(a, b, c=0.35, back=None):
    """Outline with cut corners: a = half length, b = half width."""
    back = c if back is None else back
    return [
        (a, b - b * c),
        (a - b * c, b),
        (-a + b * back, b),
        (-a, b - b * back),
        (-a, -b + b * back),
        (-a + b * back, -b),
        (a - b * c, -b),
        (a, -b + b * c),
    ]


def doors(m, x, y, z, n=2, step=2.0):
    for i in range(n):
        m.box((0.46, 0.035, 0.82), (x + i * step, y, z + 0.46), "hull_dark", bevel=0.01, mirror=True)


def vents(m, x, y, z, n=3, step=0.7):
    for i in range(n):
        m.box((0.46, 0.03, 0.32), (x + i * step, y, z), "dark", bevel=0, mirror=True)


def raft(m, x, y, z, n=3):
    for i in range(n):
        m.cyl(0.17, 0.62, (x + i * 0.76, y, z + 0.20), "steam_white", "x", seg=10, bevel=0.04, mirror=True)
    for i in range(n):
        m.box((0.06, 0.40, 0.20), (x + i * 0.76, y, z + 0.10), "hull_dark", bevel=0, mirror=True)


def satcom(m, x, y, z, r=0.42, mirror=True):
    m.cyl(r * 0.45, r * 0.7, (x, y, z + r * 0.35), "super", seg=12, mirror=mirror)
    m.ball(r, (x, y, z + r * 1.45), "steam_white", seg=16, mirror=mirror)


def deck_gun(m, x, z, k=1.0, long=1.0, turn=0):
    """Gun turret with the flat faces of a modern warship."""
    with m.part("turret", (x, 0, z)):
        m.cyl(0.92 * k, 0.16 * k, (x, 0, z + 0.08 * k), "hull_dark", seg=24)
        m.plan(
            [(1.25 * k, 0.30 * k), (0.62 * k, 0.74 * k), (-0.72 * k, 0.78 * k), (-1.05 * k, 0.52 * k), (-1.05 * k, 0), (1.25 * k, 0)],
            0.92 * k,
            (x, 0, z + 0.15 * k),
            "super",
            bevel=0.03,
            top=0.70,
            mirror=True,
        )
        m.box((0.30 * k, 0.36 * k, 0.03), (x - 0.35 * k, 0, z + 1.075 * k), "hull_dark", bevel=0)
        with m.part("gun", (x + 0.55 * k, 0, z + 0.60 * k)):
            m.box((0.40 * k, 0.34 * k, 0.36 * k), (x + 0.82 * k, 0, z + 0.60 * k), "hull_dark", bevel=0.04)
            L = 2.5 * k * long
            m.cyl(0.105 * k, L * 0.42, (x + 0.95 * k + L * 0.21, 0, z + 0.61 * k), "super", "x", seg=12)
            m.cyl(0.068 * k, L, (x + 0.95 * k + L / 2, 0, z + 0.61 * k), "gunmetal", "x", seg=12)
            m.cyl(0.088 * k, 0.18 * k, (x + 0.95 * k + L, 0, z + 0.61 * k), "gunmetal", "x", seg=12)
            m.mark("muzzle", (x + 1.2 * k + L, 0, z + 0.61 * k))


def close_in(m, x, y, z, k=1.0, turn=0):
    """Close-in defence gun: white dome over a many-barrelled cannon."""
    with m.at(x, y, z, turn, k):
        m.cyl(0.36, 0.24, (0, 0, 0.12), "hull_dark", seg=16)
        m.box((0.50, 0.52, 0.42), (-0.04, 0, 0.45), "steam_white", bevel=0.05)
        m.cyl(0.23, 0.58, (0, 0, 0.94), "steam_white", seg=16)
        m.ball(0.23, (0, 0, 1.23), "steam_white", seg=14, half=True)
        m.cyl(0.085, 0.95, (0.60, 0, 0.50), "gunmetal", "x", seg=8)
        m.cyl(0.12, 0.16, (0.42, 0, 0.50), "dark", "x", seg=10)
        m.cyl(0.105, 0.05, (0.98, 0, 0.50), "dark", "x", seg=10)
        m.box((0.34, 0.16, 0.28), (-0.10, 0.32, 0.40), "hull_dark", bevel=0.03)


def cells(m, x, z, nx=4, ny=4, s=0.46, y=0):
    """Vertical launchers: a field of small armoured lids."""
    m.box((nx * s * 1.12 + 0.22, ny * s * 1.12 + 0.22, 0.18), (x, y, z + 0.06), "super", bevel=0.03)
    for i in range(nx):
        for k in range(ny):
            px, py = x + (i - (nx - 1) / 2) * s * 1.12, y + (k - (ny - 1) / 2) * s * 1.12
            m.box((s, s, 0.06), (px, py, z + 0.17), "hull_dark" if (i + k) % 2 else "hull", bevel=0.02)
            m.box((s * 0.5, 0.05, 0.03), (px, py, z + 0.21), "dark", bevel=0)


def canisters(m, x, z, k=1.0, side=1, n=2, turn=72):
    """Racks of ship-killing missiles that point across the deck."""
    with m.at(x, 0, z, turn * side, k):
        for q in (-0.7, 0.7):
            m.box((0.12, 1.1, 0.5), (q, 0, 0.26), "hull_dark", bevel=0.02, rot=(0, 0, 0))
        for i in range(n):
            for j in range(2):
                m.cyl(0.21, 2.5, (0, (i - (n - 1) / 2) * 0.50, 0.62 + j * 0.48), "super", "x", seg=14, rot=(0, -14, 0))
                for q in (-1.1, 0, 1.1):
                    m.cyl(0.235, 0.07, (q, (i - (n - 1) / 2) * 0.50, 0.62 + j * 0.48 + q * 0.245), "hull_dark", "x", seg=14, rot=(0, -14, 0))
                m.cyl(0.17, 0.03, (1.225, (i - (n - 1) / 2) * 0.50, 0.62 + j * 0.48 + 0.302), "band_red", "x", seg=12, rot=(0, -14, 0))


def boat(m, x, y, z, k=1.0, mirror=True):
    """Rubber boat in its cradle with a small crane."""
    for s in (-1, 1) if mirror else (1,):
        with m.at(x, s * y, z, 0, k):
            m.hull(
                [(1.45, 0.05, 0.10, 0.05, 0.42), (1.0, 0.34, 0.18, 0.16, 0.36), (0.2, 0.44, 0.16, 0.20, 0.34), (-1.2, 0.42, 0.16, 0.20, 0.34)],
                "box_orange",
                seg=14,
                fine=2,
            )
            m.box((1.7, 0.52, 0.12), (-0.25, 0, 0.47), "dark", bevel=0.03)
            m.box((0.34, 0.38, 0.34), (-0.1, 0, 0.64), "hull_dark", bevel=0.04)
            m.box((0.26, 0.30, 0.34), (-1.30, 0, 0.52), "gunmetal", bevel=0.05)
            for q in (-0.8, 0.6):
                m.box((0.10, 0.70, 0.24), (q, 0, 0.12), "super", bevel=0.02)
            m.cyl(0.06, 1.3, (-1.65, -s * 0.45, 0.65), "super", seg=8)
            m.cyl(0.045, 1.7, (-0.9, -s * 0.20, 1.32), "super", "x", seg=8, rot=(0, -8, 0))


def mast(m, x, z, h=4, w=1.0, radar=2.0, flat=True, y=0):
    """Pyramid mast with yards, a turning search radar and a crown of antennas."""
    m.box((w, w * 0.92, h), (x, y, z + h / 2), "super", bevel=0.04, top=(0.38, 0.38))
    for f, l in ((0.55, 1.7), (0.80, 1.25)):
        m.box((0.07, l * w * 1.5, 0.07), (x, y, z + h * f), "super", bevel=0)
        for s in (-1, 1):
            m.cyl(0.015, 0.75, (x, y + s * l * w * 0.72, z + h * f + 0.38), "dark", seg=4)
        for s in (-1, 1):
            m.box((0.12, 0.14, 0.16), (x, y + s * l * w * 0.45, z + h * f + 0.12), "hull_dark", bevel=0.02)
    if flat:
        with m.part("spinner", (x, y, z + h)):
            m.cyl(0.14, 0.26, (x, y, z + h + 0.13), "hull_dark", seg=12)
            m.box((0.20, radar, 0.52), (x + 0.06, y, z + h + 0.54), "steam_white", bevel=0.04, rot=(0, -7, 0))
            m.box((0.03, radar * 0.92, 0.42), (x + 0.175, y, z + h + 0.55), "tank_grey", bevel=0, rot=(0, -7, 0))
            m.box((0.24, 0.24, 0.20), (x - 0.16, y, z + h + 0.40), "hull_dark", bevel=0.02)
    m.cyl(0.03, 1.6, (x - w * 0.3, y, z + h * 0.9 + 0.8), "super", seg=6)
    m.mark("beacon", (x - w * 0.3, y, z + h * 0.9 + 1.65))


def funnel(m, x, z, L=2.0, W=1.8, h=1.8, y=0):
    m.box((L, W, h), (x, y, z + h / 2), "super", bevel=0.06, top=(0.78, 0.74), shift=(-0.12, 0))
    m.box((L * 0.74, W * 0.68, 0.22), (x - 0.12, y, z + h + 0.06), "burnt", bevel=0.03)
    for q in (-1, 1):
        for s in (-1, 1):
            m.cyl(W * 0.16, 0.30, (x - 0.12 + q * L * 0.20, y + s * W * 0.16, z + h + 0.20), "dark", seg=12)
    for q in (-1, 1):
        for s in (-1, 1):
            m.cyl(W * 0.13, 0.02, (x - 0.12 + q * L * 0.20, y + s * W * 0.16, z + h + 0.36), "hole", seg=12)
    for s in (-1, 1):
        m.box((L * 0.5, 0.04, h * 0.30), (x - 0.05, y + s * W * 0.455, z + h * 0.42), "dark", bevel=0, rot=(s * 7, 0, 0))
    m.mark("smoke", (x - 0.12, y, z + h + 0.4))


def pad(m, x, z, r=1.6, w=None):
    """Helicopter deck with its markings."""
    w = w or r * 1.25
    m.box((r * 2.5, w * 2, 0.03), (x, 0, z + 0.02), "roofing", bevel=0)
    for i in range(24):
        a = i * math.tau / 24
        m.box((r * 0.27, 0.09, 0.012), (x + math.cos(a) * r, math.sin(a) * r, z + 0.045), "line", bevel=0, rot=(0, 0, math.degrees(a) + 90))
    m.box((r * 0.16, r * 0.70, 0.012), (x + r * 0.28, 0, z + 0.045), "line", bevel=0)
    m.box((r * 0.16, r * 0.70, 0.012), (x - r * 0.28, 0, z + 0.045), "line", bevel=0)
    m.box((r * 0.56, r * 0.16, 0.012), (x, 0, z + 0.045), "line", bevel=0)
    m.box((r * 2.5, 0.07, 0.012), (x, 0, z + 0.043), "line", bevel=0)
    for s in (-1, 1):
        m.box((r * 2.5, 0.07, 0.012), (x, s * (w - 0.05), z + 0.043), "line", bevel=0)


def hangar_door(m, x, W, H, z):
    m.box((0.06, W, H), (x, 0, z + H / 2), "hull_dark", bevel=0.02)
    for i in range(6):
        m.box((0.05, W * 0.97, 0.035), (x - 0.04, 0, z + H * (i + 1) / 7), "super", bevel=0)
    m.box((0.14, W + 0.3, 0.16), (x - 0.04, 0, z + H + 0.08), "super", bevel=0.02)


# ---------------------------------------------------------------- boats
@model("boat_cutter", longest=4)
def cutter(m, n):
    """Patrol cutter: high bow, glazed wheelhouse, 30 mm gun, rubber boat at the stern."""
    L, W = 13.0, 3.3
    b = Body(m, L, W, 1.10, 0.9, 0.85)
    d = 1.11
    b.rails(m, -6.0, 5.2, 0.55, 1.25)
    b.anchor(m)
    b.bollards(m, (-5.4, 2.6))
    level(m, oct_(2.35, 1.22, 0.3, 0.1), 1.12, d, -0.35, top=0.94)
    doors(m, -1.6, 1.20, d, 2, 1.7)
    level(m, oct_(1.35, 1.10, 0.45, 0.15), 0.98, d + 1.12, 0.25, top=0.88, glass=(0.42, 0.38), mullions=0.8)
    m.box((0.35, 2.3, 0.06), (1.55, 0, d + 2.04), "super", bevel=0.02)
    m.box((0.9, 0.9, 0.012), (0.0, 0, d + 2.13), "team", bevel=0)
    mast(m, -0.65, d + 2.1, 1.7, 0.55, 1.25)
    m.cyl(0.09, 0.22, (0.95, 0.65, d + 2.2), "lamp", "x", seg=10)
    m.cyl(0.13, 0.20, (0.85, 0.65, d + 2.2), "dark", "x", seg=10)
    funnel(m, -2.15, d + 1.12, 0.9, 1.1, 0.75)
    raft(m, -1.4, 1.02, d + 1.12, 2)
    boat(m, -4.2, 0, d, 0.92, False)
    m.box((3.6, 0.03, 0.42), (-1.2, W * 0.478, 0.72), "team2", bevel=0, mirror=True, rot=(0, 0, 0))
    b.paint(m, "418", 3.75, 0.55)
    deck_gun(m, 3.35, b.top(3.35), 0.62, 1.0)
    m.mark("light", (1.1, 0.65, d + 2.2))


@model("boat_raider", longest=3)
def raider(m, n):
    """Low, very fast attack boat with torpedo tubes and three outboard engines."""
    L, W = 9.0, 2.35
    b = Body(m, L, W, 0.72, 0.6, 0.62, stern=0.05)
    d = 0.73
    level(m, oct_(1.35, 0.86, 0.55, 0.1), 0.62, d, -0.15, top=0.80, glass=(0.26, 0.26), mullions=0.9, roof="super")
    m.box((1.0, 1.1, 0.03), (-1.9, 0, d + 0.02), "hull_dark", bevel=0)
    m.box((1.5, 0.16, 0.32), (-1.95, 0.92, d + 0.16), "super", bevel=0.04, mirror=True)
    m.box((0.62, 0.5, 0.36), (-1.35, 0, d + 0.20), "dark", bevel=0.06)
    for y in (-0.62, 0, 0.62):
        m.box((0.52, 0.38, 0.62), (-L / 2 - 0.02, y, d + 0.22), "gunmetal", bevel=0.09)
        m.box((0.24, 0.22, 0.70), (-L / 2 - 0.10, y, d - 0.40), "dark", bevel=0.03)
        m.box((0.40, 0.30, 0.02), (-L / 2 - 0.02, y, d + 0.54), "team2", bevel=0)
    for s in (-1, 1):
        m.cyl(0.17, 2.5, (-1.1, s * 0.98, d + 0.34), "hull_dark", "x", seg=12, rot=(0, -4, s * 5), bevel=0.02)
        m.cyl(0.13, 0.03, (0.16, s * 0.87, d + 0.43), "band_red", "x", seg=10, rot=(0, -4, s * 5))
    m.box((0.10, 1.5, 0.10), (-1.15, 0, d + 1.12), "super", bevel=0.02)
    for s in (-1, 1):
        m.box((0.08, 0.08, 0.75), (-1.15, s * 0.72, d + 0.76), "super", bevel=0)
    m.cyl(0.16, 0.16, (-1.15, 0.32, d + 1.24), "steam_white", seg=12, bevel=0.03)
    m.cyl(0.012, 1.7, (-1.15, -0.45, d + 2.0), "dark", seg=4)
    m.cyl(0.012, 1.3, (-1.15, 0.66, d + 1.8), "dark", seg=4)
    deck_gun(m, 1.75, b.top(1.75) + 0.02, 0.46, 0.9)
    b.paint(m, "07", 1.6, 0.34)
    m.box((0.7, 0.8, 0.012), (-0.35, 0, d + 0.635), "team", bevel=0)
    b.bollards(m, (2.6,))


# ---------------------------------------------------------------- warships
@model("ship_corvette", longest=5)
def corvette(m, n):
    """Missile corvette with sloping sides, eight ship-killers amidships."""
    L, W = 22.0, 4.7
    b = Body(m, L, W, 1.62, 1.3, 1.0)
    d = 1.63
    b.rails(m, -10.4, 8.4)
    b.anchor(m)
    b.bollards(m, (-9.6, -6.0, 4.8))
    m.prism([(0, 0), (0.45, 0), (0.12, 0.42)], 3.0, (5.6, 0, b.top(5.6)), "super", bevel=0)
    level(m, oct_(3.9, 1.98, 0.25, 0.1), 1.35, d, 0.4, top=0.93)
    level(m, oct_(2.35, 1.72, 0.5, 0.2), 1.28, d + 1.35, 1.35, top=0.86, glass=(0.52, 0.40))
    m.box((0.5, 3.7, 0.08), (3.15, 0, d + 2.60), "super", bevel=0.02)
    m.box((1.3, 1.4, 0.012), (0.75, 0, d + 2.675), "team", bevel=0)
    doors(m, -1.9, 1.93, d, 3, 2.1)
    vents(m, -1.0, 1.92, d + 0.95, 3, 2.1)
    mast(m, 0.35, d + 2.63, 3.1, 1.15, 2.0)
    satcom(m, -0.85, 1.05, d + 1.35, 0.36)
    funnel(m, -2.25, d + 1.35, 1.6, 1.6, 1.15)
    raft(m, 0.1, 1.62, d + 1.35, 1)
    canisters(m, -4.75, d, 0.95, 1, 2)
    canisters(m, -5.85, d, 0.95, -1, 2)
    boat(m, -3.45, 1.55, d, 0.82)
    level(m, oct_(0.95, 1.15, 0.3), 0.95, d, -8.1, top=0.9)
    close_in(m, -8.1, 0, d + 0.95)
    m.box((2.3, 0.03, 0.62), (-0.8, W * 0.488, 1.02), "team2", bevel=0, mirror=True)
    b.paint(m, "526", 6.6, 0.78)
    deck_gun(m, 6.75, b.top(6.75), 0.84)
    for s in (-1, 1):
        m.cyl(0.012, 2.6, (-9.6, s * 1.3, d + 1.3), "dark", seg=4)
    m.mark("light", (-10.4, 0, d + 1.2))


@model("ship_frigate", longest=6)
def frigate(m, n):
    """Escort ship: launch cells in front of the bridge, helicopter deck with hangar behind."""
    L, W = 30.0, 5.9
    b = Body(m, L, W, 1.95, 1.7, 1.25)
    d = 1.96
    b.rails(m, -14.3, 11.6)
    b.anchor(m)
    b.bollards(m, (-13.4, -9.0, 6.4, 9.0))
    m.prism([(0, 0), (0.55, 0), (0.14, 0.5)], 3.6, (8.6, 0, b.top(8.6)), "super", bevel=0)
    level(m, oct_(7.0, 2.52, 0.22, 0.06), 1.5, d, -1.4, top=0.95)
    level(m, oct_(2.9, 2.20, 0.5, 0.2), 1.35, d + 1.5, 2.1, top=0.94)
    level(m, oct_(2.35, 2.02, 0.55, 0.2), 1.25, d + 2.85, 2.3, top=0.86, glass=(0.50, 0.42))
    m.box((0.55, 4.6, 0.08), (4.0, 0, d + 4.04), "super", bevel=0.02)
    m.box((1.7, 1.7, 0.012), (1.6, 0, d + 4.115), "team", bevel=0)
    doors(m, -6.6, 2.46, d, 5, 2.4)
    vents(m, -5.6, 2.45, d + 1.05, 4, 2.4)
    for i in range(4):
        m.cyl(0.17, 0.05, (4.2 - i * 1.0, 2.16, d + 2.35), "glass", "y", seg=10, mirror=True)
    mast(m, 1.0, d + 4.07, 4.0, 1.5, 2.6)
    satcom(m, 2.9, 1.35, d + 4.07, 0.30)
    satcom(m, -1.35, 1.75, d + 1.5, 0.46)
    funnel(m, -2.9, d + 1.5, 2.4, 2.1, 1.75)
    canisters(m, -0.55, d + 1.5, 0.95, 1, 2)
    boat(m, -4.6, 2.05, d + 1.5, 0.85)
    raft(m, 0.1, 2.15, d + 2.85, 0)
    raft(m, -6.4, 2.2, d + 1.5, 2)
    cells(m, 6.55, b.top(6.55) - 0.02, 4, 4, 0.50)
    level(m, oct_(1.55, 2.4, 0.1, 0.05), 1.05, d + 1.5, -6.75, top=0.95)
    hangar_door(m, -8.38, 3.3, 2.2, d)
    close_in(m, -6.9, 0, d + 2.55)
    pad(m, -11.6, d, 1.95, 2.35)
    m.box((3.0, 0.03, 0.80), (-3.0, W * 0.489, 1.24), "team2", bevel=0, mirror=True)
    b.paint(m, "231", 9.4, 0.98)
    deck_gun(m, 9.95, b.top(9.95), 0.98)
    for s in (-1, 1):
        for i in range(0):
            m.cyl(0.23, 1.0, (0.4 - i * 0.1, s * (1.95), d + 1.75 + i * 0.4), "hull_dark", "y", seg=10)
    m.mark("light", (-14.2, 0, d + 1.2))
    m.mark("light", (4.2, 0, d + 3.9))


@model("ship_destroyer", longest=6)
def destroyer(m, n):
    """Guided-missile destroyer: tall bridge block with flat radar faces, two fields of launch cells, two funnels."""
    L, W = 36.0, 6.9
    b = Body(m, L, W, 2.25, 2.0, 1.55)
    d = 2.26
    b.rails(m, -17.2, 14.0)
    b.anchor(m)
    b.bollards(m, (-16.2, -11.5, 8.0, 11.2))
    m.prism([(0, 0), (0.6, 0), (0.15, 0.55)], 4.0, (10.6, 0, b.top(10.6)), "super", bevel=0)
    level(m, oct_(8.6, 2.95, 0.2, 0.06), 1.6, d, -1.2, top=0.95)
    block = [(2.7, 0.95), (1.45, 2.45), (-1.6, 2.45), (-2.7, 1.35), (-2.7, -1.35), (-1.6, -2.45), (1.45, -2.45), (2.7, -0.95)]
    level(m, block, 3.1, d + 1.6, 3.6, top=0.84)
    level(m, [(p * 0.86, q * 0.86) for p, q in block], 1.2, d + 4.7, 3.55, top=0.90, glass=(0.46, 0.44))
    m.box((0.5, 5.4, 0.09), (5.3, 0, d + 4.75), "super", bevel=0.02)
    for s in (-1, 1):
        for x, y, a in ((5.42, s * 1.62, s * 50), (1.52, s * 1.80, s * 134)):
            with m.at(x, y, d + 3.35, a):
                m.cyl(0.86, 0.07, (0, 0, 0), "radome_light", "x", seg=8, rot=(0, -9, 0))
                m.cyl(0.93, 0.05, (-0.02, 0, 0), "hull_dark", "x", seg=8, rot=(0, -9, 0))
    m.box((1.9, 1.9, 0.012), (3.0, 0, d + 5.915), "team", bevel=0)
    doors(m, -7.6, 2.90, d, 6, 2.5)
    vents(m, -6.6, 2.89, d + 1.12, 5, 2.5)
    mast(m, 2.0, d + 5.9, 4.4, 1.5, 2.4)
    satcom(m, 4.25, 1.25, d + 5.9, 0.34)
    satcom(m, 0.3, 2.15, d + 1.6, 0.50)
    funnel(m, -0.9, d + 1.6, 2.5, 2.4, 2.0)
    funnel(m, -5.3, d + 1.6, 2.5, 2.4, 2.0)
    mast(m, -3.0, d + 1.6, 3.2, 1.0, 1.7, False)
    canisters(m, -7.35, d + 1.6, 1.0, 1, 2)
    boat(m, -2.9, 2.4, d + 1.6, 0.92)
    raft(m, -6.6, 2.55, d + 1.6, 2)
    cells(m, 8.55, b.top(8.55) - 0.02, 5, 6, 0.50)
    level(m, oct_(1.75, 2.75, 0.1, 0.05), 0.55, d + 1.6, -8.9, top=0.97)
    cells(m, -8.9, d + 2.15, 4, 7, 0.46)
    hangar_door(m, -9.90, 1.7, 1.35, d)
    close_in(m, 6.75, 0, d + 1.6, 1.1)
    close_in(m, -6.9, 1.95, d + 1.6, 1.0, 90)
    pad(m, -13.7, d, 2.3, 2.75)
    m.box((3.6, 0.03, 0.95), (-3.4, W * 0.490, 1.42), "team2", bevel=0, mirror=True)
    b.paint(m, "88", 11.4, 1.25)
    deck_gun(m, 12.1, b.top(12.1), 1.14)
    m.mark("light", (-17.0, 0, d + 1.2))
    m.mark("light", (5.6, 0, d + 4.6))


# ---------------------------------------------------------------- submarines
def submarine(m, L, r, sail, missiles, text):
    """Black teardrop hull with rubber tiles, sail with masts, rudders in an X."""
    z = -0.20
    m.hull(
        [
            (L * 0.5, r * 0.10, r * 0.10, r * 0.10, z),
            (L * 0.485, r * 0.42, r * 0.42, r * 0.42, z),
            (L * 0.45, r * 0.72, r * 0.72, r * 0.72, z),
            (L * 0.38, r * 0.95, r * 0.95, r * 0.95, z),
            (L * 0.28, r, r, r, z),
            (-L * 0.20, r, r, r, z),
            (-L * 0.34, r * 0.78, r * 0.78, r * 0.78, z),
            (-L * 0.46, r * 0.30, r * 0.30, r * 0.30, z),
            (-L * 0.5, r * 0.12, r * 0.12, r * 0.12, z),
        ],
        "rubber_tile",
        seg=28,
        fine=3,
    )
    m.box((L * 0.62, r * 0.66, 0.10), (-L * 0.01, 0, z + r * 0.985), "dark", bevel=0.03)
    s0 = L * 0.15
    m.loft(
        [
            (s0 + 2.0, 0.06, 0.5, z + r + 0.3),
            (s0 + 1.5, 0.34, 0.6, z + r + 0.3),
            (s0 + 0.2, 0.50, 0.6, z + r + 0.3),
            (s0 - 1.7, 0.16, 0.6, z + r + 0.3),
        ],
        "rubber_tile",
        seg=14,
    )
    m.plan(
        [(2.0, 0), (1.6, 0.30), (0.7, 0.47), (-0.6, 0.42), (-1.9, 0.06), (-1.9, -0.06), (-0.6, -0.42), (0.7, -0.47), (1.6, -0.30)],
        sail,
        (s0, 0, z + r * 0.90),
        "rubber_tile",
        bevel=0.05,
        top=0.93,
    )
    top = z + r * 0.90 + sail
    m.box((0.75, 0.5, 0.04), (s0 + 0.75, 0, top), "hole", bevel=0)
    m.box((0.9, 0.52, 0.012), (s0 - 0.45, 0, top + 0.012), "team", bevel=0)
    for q in (-0.10, 0.10):
        m.box((0.04, 0.26, 0.16), (s0 + 1.64, q, top - 0.22), "glass", bevel=0)
    for i, (q, h, c, w) in enumerate(
        ((0.35, 1.35, "tank_grey", 0.085), (0.05, 1.0, "dark", 0.10), (-0.28, 1.6, "steel", 0.06), (-0.62, 0.75, "tank_grey", 0.13))
    ):
        m.cyl(w, h, (s0 + q, (i % 2 - 0.5) * 0.22, top + h / 2), c, seg=10)
        if i in (0, 3):
            m.box((w * 2.6, w * 2.4, w * 3), (s0 + q, (i % 2 - 0.5) * 0.22, top + h), c, bevel=0.02)
    for s in (-1, 1):
        m.box((0.9, 1.35, 0.09), (s0 + 0.45, s * 1.05, z + r * 0.9 + sail * 0.58), "rubber_tile", bevel=0.03)
    for a in (45, 135, 225, 315):
        m.box(
            (1.15, r * 1.05, 0.10),
            (-L * 0.425, math.cos(math.radians(a)) * r * 0.98, z + math.sin(math.radians(a)) * r * 0.98),
            "rubber_tile",
            bevel=0.03,
            rot=(a, 0, 0),
        )
    if missiles:
        for i in range(6):
            for s in (-1, 1):
                [
                    m.cyl(0.34, 0.05, (-L * 0.03 - i * 0.92, s * 0.40, z + r + 0.045), "rubber_tile", seg=18),
                    m.cyl(0.37, 0.03, (-L * 0.03 - i * 0.92, s * 0.40, z + r + 0.04), "hole", seg=18),
                ]
    for q in (L * 0.33, -L * 0.30):
        m.cyl(0.22, 0.04, (q, 0, z + r + 0.055), "rubber_tile", seg=14)
    for i in range(3):
        m.box((0.16, 0.05, 0.05), (L * 0.40 - i * 0.5, 0, z + r * (0.99 if i else 0.97)), "steel", bevel=0)
    m.cyl(0.16, 0.5, (-L * 0.505, 0, z), "bronze", "x", seg=12)
    for k in range(7):
        m.box(
            (0.10, 0.82, 0.30),
            (-L * 0.507, math.cos(k * math.tau / 7) * 0.46, z + math.sin(k * math.tau / 7) * 0.46),
            "bronze",
            bevel=0,
            rot=(math.degrees(k * math.tau / 7), 0, 0),
        )
    m.number(text, s0 - 0.35, 0.455, z + r * 0.9 + sail * 0.58, 0.40)
    m.mark("wake", (-L / 2, 0, 0))
    m.mark("muzzle", (L / 2, 0, -0.5))


@model("sub_deepwater", longest=5)
def deepwater(m, n):
    submarine(m, 27, 1.75, 2.15, True, "709")


@model("sub_stillwater", longest=5)
def stillwater(m, n):
    submarine(m, 20, 1.40, 1.75, False, "32")


# ---------------------------------------------------------------- aircraft carriers
def carrier(m, L, W, radius, height, slots, ramp, text):
    """Flat-top. Island on a balcony at the right edge, lifts, catapults or ski-jump, arresting wires."""
    deck, half, ry, sy = height * 0.52, radius * 1.7, radius * 0.375, -radius * 0.28
    b, s, w = L / 2, -L / 2, W / 2
    b0 = Body(m, L * 0.97, W * 0.66, deck - 1.5, 2.4, 0, floor="hull_dark", bow=2.0)
    ix = L * 0.10
    il = L * 0.15
    # balconies carry the deck out over the sides
    out = [
        (b, w * 0.42),
        (b * 0.84, w * 0.80),
        (b * 0.50, w),
        (s * 0.70, w),
        (s * 0.96, w * 0.84),
        (s, w * 0.70),
        (s, -w * 0.72),
        (s * 0.92, -w * 0.86),
        (s * 0.55, -w * 0.92),
        (ix - il * 0.85, -w * 0.92),
        (ix - il * 0.62, -w - 1.9),
        (ix + il * 0.62, -w - 1.9),
        (ix + il * 0.85, -w * 0.92),
        (b * 0.62, -w * 0.90),
        (b * 0.88, -w * 0.62),
        (b, -w * 0.40),
    ]
    m.plan(out, 1.0, (0, 0, deck - 1.02), "hull", bevel=0.05)
    m.plan([(x * 0.93, y * 0.80) for x, y in out], 0.9, (0, 0, deck - 1.9), "hull_dark", bevel=0, top=1.10)
    m.plan([(x * 0.996, y * 0.990) for x, y in out], 0.03, (0, 0, deck - 0.025), "roofing", bevel=0)
    t = deck + 0.012
    for (x0, y0), (x1, y1) in zip(out, out[1:] + out[:1]):  # nets around the edge
        D = math.dist((x0, y0), (x1, y1))
        a = math.degrees(math.atan2(y1 - y0, x1 - x0))
        with m.at(x0, y0, deck - 0.14, a):
            m.box((D, 0.55, 0.03), (D / 2, -0.30, 0), "hull_dark", bevel=0)
            for i in range(max(1, int(D / 1.6))):
                m.box((0.04, 0.55, 0.05), (D * (i + 0.5) / max(1, int(D / 1.6)), -0.30, 0.02), "super", bevel=0)
    # runway, wires, catapults, stands
    for q in (-1, 1):
        m.box((L * 0.92, 0.22, 0.014), (-L * 0.02, ry + q * 2.9, t), "line", bevel=0)
    n = int(L * 0.82 / 3.4)
    for i in range(n):
        m.box((1.8, 0.24, 0.014), (-L * 0.42 + i * 3.4, ry, t), "line", bevel=0)
    for q in (-1, 1):
        m.box((L * 0.86, 0.12, 0.014), (-L * 0.02, ry + q * 3.35, t), "band_red" if q < 0 else "band_yellow", bevel=0)
    for i in range(4):
        m.cyl(0.035, 6.2, (s * 0.62 + i * 1.9, ry, t + 0.05), "gunmetal", "y", seg=5)
    for i in range(4):
        for q in (-1, 1):
            m.box((0.42, 0.42, 0.10), (s * 0.62 + i * 1.9, ry + q * 3.2, t + 0.03), "band_yellow", bevel=0.02)
    if ramp:
        m.prism(
            [(-L * 0.16, 0), (0, 0), (0, 1.75), (-L * 0.05, 0.80), (-L * 0.11, 0.18)],
            W * 0.50,
            (b - 0.15, ry * 0.62, deck - 0.03),
            "roofing",
            bevel=0,
        )
    else:
        for y in (ry - 1.2, ry + 1.2):
            m.box((L * 0.30, 0.12, 0.014), (b * 0.62, y, t + 0.004), "dark", bevel=0)
        m.box((0.10, 3.4, 1.5), (b * 0.24, ry, t + 0.55), "steel", bevel=0.02, rot=(0, -52, 0))
        for i in range(5):
            m.box((0.04, 0.05, 1.5), (b * 0.24 - 0.06, ry - 1.4 + i * 0.7, t + 0.55), "dark", bevel=0, rot=(0, -52, 0))
    for i in range(slots):
        x = -half * 0.86 + half * 1.72 * (i + 0.5) / slots
        g = half * 0.86 / slots
        m.box((0.10, radius * 0.56, 0.014), (x - g, sy, t), "line", bevel=0)
        m.box((0.12, 2.6, 0.014), (x, sy + radius * 0.20, t + 0.002), "band_yellow", bevel=0)
        for q in (-1, 1):
            for e in (-1.5, 1.0):
                m.cyl(0.10, 0.02, (x + q * 1.1, sy + e, t), "gunmetal", seg=8)
        m.digits(str(i + 1), x + g * 0.62, sy - radius * 0.24, t + 0.002, 1.0, 90, "band_yellow", 0.10)
    m.box((0.10, radius * 0.56, 0.014), (half * 0.86, sy, t), "line", bevel=0)
    for x in (-L * 0.33, L * 0.30):
        m.box((5.6, 4.4, 0.02), (x, -w * 0.92 + 2.4, t - 0.004), "tank_grey", bevel=0)
        for i in range(7):
            for q in (-1, 1):
                m.box(
                    (0.8, 0.16, 0.014), (x - 2.4 + i * 0.8, -w * 0.92 + 2.4 + q * 2.2, t + 0.008), "band_yellow" if i % 2 else "band_black", bevel=0
                )
        for i in range(6):
            for q in (-1, 1):
                m.box((0.16, 0.72, 0.014), (x + q * 2.8, -w * 0.92 + 0.45 + i * 0.78, t + 0.008), "band_yellow" if i % 2 else "band_black", bevel=0)
    m.digits(text, b * 0.86, -w * 0.10, t + 0.004, 3.6, 0, "line", 0.40)
    # island
    y = -w - 0.55
    k = 1.0 if L > 60 else 0.84
    m.box((il * 1.05, 2.5, 0.10), (ix, y, deck + 0.03), "hull_dark", bevel=0)
    level(m, oct_(il * 0.50, 1.25, 0.35, 0.2), 2.3 * k, deck, ix, y, top=0.97)
    level(m, oct_(il * 0.40, 1.20, 0.4, 0.2), 1.6 * k, deck + 2.3 * k, ix + il * 0.06, y, top=0.95, glass=(0.70, 0.36))
    level(m, oct_(il * 0.29, 1.32, 0.5, 0.3), 1.4 * k, deck + 3.9 * k, ix + il * 0.12, y, top=0.90, glass=(0.42, 0.55))
    z = deck + 5.3 * k
    m.box((il * 0.40, 1.6, 0.012), (ix + il * 0.08, y, z + 0.02), "team", bevel=0)
    m.box((3.2, 0.03, 1.3), (ix - il * 0.24, y + 1.245, deck + 1.35 * k), "team2", bevel=0)
    funnel(m, ix - il * 0.26, deck + 3.9 * k, 2.6, 1.7, 1.7 * k, y)
    mast(m, ix + il * 0.10, z, 4.6 * k, 1.35, 3.0, True, y)
    for q, e in ((-0.44, 0.5), (0.31, -0.7), (0.31, 0.7)):
        satcom(m, ix + q * il, y + e, deck + 2.3 * k if abs(q) > 0.40 else z, 0.42, False)
    with m.part("dish", (ix - il * 0.05, y, z)):
        m.cyl(0.10, 0.8, (ix - il * 0.05, y, z + 0.4), "super", seg=8)
        m.box((0.20, 2.6, 0.9), (ix - il * 0.05 + 0.08, y, z + 1.2), "steam_white", bevel=0.04, rot=(0, -9, 0))
        m.box((0.03, 2.4, 0.75), (ix - il * 0.05 + 0.20, y, z + 1.22), "tank_grey", bevel=0, rot=(0, -9, 0))
    # self-defence, boats, deck vehicles, landing lights
    for x, q, a in ((b * 0.80, -w * 0.88, -40), (s * 0.94, -w * 0.92, 215), (s * 0.94, w * 0.96, 145), (b * 0.72, w * 1.02, 40)):
        m.box((2.4, 2.2, 0.5), (x, q, deck - 1.0), "super", bevel=0.05)
        close_in(m, x, q, deck - 0.75, 1.15, a)
    for x in (-L * 0.12, -L * 0.02):
        m.box((1.7, 0.5, 0.9), (x, w * 0.985, deck - 1.65), "dark", bevel=0.03)
        m.hull(
            [(x + 0.8, 0.05, 0.1, 0.1, 0), (x + 0.5, 0.3, 0.2, 0.3, 0), (x - 0.6, 0.3, 0.2, 0.3, 0), (x - 0.8, 0.2, 0.2, 0.25, 0)],
            "box_orange",
            seg=12,
            fine=1,
            loc=(0, w * 0.985 + 0.12, deck - 1.55),
        )
    for x, q, a in ((ix - il * 0.8, sy - radius * 0.40, 20), (ix + il * 0.9, sy - radius * 0.38, -30), (s * 0.82, sy + 1.0, 80)):
        with m.at(x, q, t, a):
            m.box((1.7, 1.0, 0.5), (0, 0, 0.42), "band_yellow", bevel=0.06)
            m.box((0.4, 0.8, 0.3), (-0.4, 0, 0.75), "dark", bevel=0.04)
            for e in (-0.55, 0.55):
                m.cyl(0.22, 0.16, (e, 0.48, 0.22), "rubber", "y", seg=10, mirror=True)
    with m.at(ix - il * 0.72, -w * 0.92, t, 90):
        m.box((2.6, 1.3, 0.7), (0, 0, 0.55), "band_yellow", bevel=0.06)
        m.box((3.0, 0.22, 0.26), (0.9, 0, 1.5), "band_yellow", bevel=0.03, rot=(0, -24, 0))
        for e in (-0.8, 0.8):
            m.cyl(0.30, 0.22, (e, 0.62, 0.30), "rubber", "y", seg=10, mirror=True)
    m.box((0.3, 1.7, 0.5), (s * 0.40, w + 0.15, deck + 0.15), "dark", bevel=0.03)
    for i in range(5):
        m.box((0.05, 0.16, 0.16), (s * 0.40 - 0.17, w - 0.5 + i * 0.33, deck + 0.18), "green_lamp" if i != 2 else "band_yellow", bevel=0)
    for f in (-0.42, -0.2, 0, 0.2, 0.42):
        for q in (-1, 1):
            m.mark("light", (L * f, ry + q * 3, deck + 0.3))
    for f in (-0.45, -0.24, 0.40):
        m.cyl(0.02, 5.0, (L * f, -w * 0.95, deck + 1.6), "dark", seg=4, rot=(28, 0, 0))
    b0.paint(m, text, b * 0.66, 1.5)
    m.box((L * 0.2, 0.03, 0.8), (-L * 0.16, W * 0.33 + 0.02, (deck - 1.5) * 0.72), "team2", bevel=0, mirror=True)
    m.mark("muzzle", (b * 0.84, -w * 0.9, deck + 0.4))
    m.mark("wake", (-L / 2, 0, 0))


@model("carrier_sovereign", longest=8)
def sovereign(m, n):
    carrier(m, 68, 22.5, 16, 13, 6, False, "71")


@model("carrier_seabridge", longest=8)
def seabridge(m, n):
    carrier(m, 55, 19.5, 13.5, 11.5, 4, True, "15")
