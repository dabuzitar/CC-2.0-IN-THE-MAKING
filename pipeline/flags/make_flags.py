"""Draws all flags from flags.txt: python make_flags.py <game folder> [country ...]

Shapes (the flag is 1.5 wide and 1 high; colours like #c42a32):
  bg c                         whole flag
  h c c c [sizes]              horizontal stripes          v c c c [sizes]   vertical stripes
  stripes n c c                n thin stripes              quarters c c c c  four fields
  rect c x y w h               box                         poly c x,y x,y .. any shape
  tri c depth                  triangle at the pole        frame c width     border
  cross c width x              cross with its post at x    salt c width      diagonal cross
  bandu / bandd c width        diagonal band up / down     serrate c depth n toothed edge
  disc, ring, oval, diamond, star (points), starline, sun (rays), rays, moon, moonup
  ring5 / arc5 c n x y R r     stars in a circle / an arc  row c n x1 y1 x2 y2 r [points]  stars in a line
  beads c x y1 y2 n r, check c c x y size n, yin c c x y r
  emblems c x y r: bird wing bear lily lotus leaf tree pine palm clover cactus crown castle temple arch
                   mountain waves flame laurel shield anchor sword keys gear
"""

import sys
from math import cos, sin, pi
from pathlib import Path
from PIL import Image, ImageDraw

HERE = Path(__file__).parent
OUT_W, OUT_H, FINE = 384, 256, 4
S = OUT_H * FINE


class Flag:
    def __init__(self):
        self.img = Image.new("RGB", (int(1.5 * S), S), "#808080")
        self.d = ImageDraw.Draw(self.img)

    # ----- basics
    def p(self, c, pts):
        self.d.polygon([(x * S, y * S) for x, y in pts], fill=c)

    def o(self, c, x, y, rx, ry=None):
        ry = ry or rx
        self.d.ellipse([(x - rx) * S, (y - ry) * S, (x + rx) * S, (y + ry) * S], fill=c)

    def l(self, c, pts, w):
        self.d.line([(x * S, y * S) for x, y in pts], fill=c, width=max(1, round(w * S)), joint="curve")
        for x, y in (pts[0], pts[-1]):
            self.o(c, x, y, w / 2)

    def bg(self, c):
        self.d.rectangle([0, 0, 1.5 * S, S], fill=c)

    def bg2(self):
        self.p("#f1c92c", [(0.95, 0), (1.5, 0), (1.5, 0.35), (0.55, 1), (0, 1), (0, 0.65)])

    def rect(self, c, x, y, w, h):
        self.p(c, [(x, y), (x + w, y), (x + w, y + h), (x, y + h)])

    def split(self, args):
        colors = [a for a in args if isinstance(a, str)]
        sizes = [a for a in args if not isinstance(a, str)] or [1] * len(colors)
        t, at, out = sum(sizes), 0, []
        for c, s in zip(colors, sizes):
            out.append((c, at / t, (at + s) / t))
            at += s
        return out

    def h(self, *a):
        for c, f, t in self.split(a):
            self.rect(c, 0, f, 1.5, t - f + 0.002)

    def v(self, *a):
        for c, f, t in self.split(a):
            self.rect(c, 1.5 * f, 0, 1.5 * (t - f) + 0.002, 1)

    def stripes(self, n, a, b):
        for i in range(int(n)):
            self.rect(b if i % 2 else a, 0, i / n, 1.5, 1 / n + 0.002)

    def quarters(self, a, b, c, d):
        self.rect(a, 0, 0, 0.75, 0.5)
        self.rect(b, 0.75, 0, 0.75, 0.5)
        self.rect(c, 0, 0.5, 0.75, 0.5)
        self.rect(d, 0.75, 0.5, 0.75, 0.5)

    def poly(self, c, *pts):
        self.p(c, pts)

    def tri(self, c, depth):
        self.p(c, [(0, 0), (depth, 0.5), (0, 1)])

    def frame(self, c, w):
        self.rect(c, 0, 0, 1.5, w)
        self.rect(c, 0, 1 - w, 1.5, w)
        self.rect(c, 0, 0, w, 1)
        self.rect(c, 1.5 - w, 0, w, 1)

    def cross(self, c, w, x):
        self.rect(c, x - w / 2, 0, w, 1)
        self.rect(c, 0, 0.5 - w / 2, 1.5, w)

    def bandu(self, c, w):
        k = w * 0.6
        self.p(c, [(0, 1 - k), (1.5 - k * 1.5, 0), (1.5, 0), (1.5, k), (k * 1.5, 1), (0, 1)])

    def bandd(self, c, w):
        k = w * 0.6
        self.p(c, [(0, 0), (k * 1.5, 0), (1.5, 1 - k), (1.5, 1), (1.5 - k * 1.5, 1), (0, k)])

    def salt(self, c, w):
        self.bandu(c, w)
        self.bandd(c, w)

    def serrate(self, c, depth, n):
        n = int(n)
        pts = [(0, 0)]
        for i in range(n):
            pts += [(depth - 0.12, i / n), (depth + 0.06, (i + 0.5) / n)]
        self.p(c, pts + [(depth - 0.12, 1), (0, 1)])

    # ----- simple figures
    def disc(self, c, x, y, r):
        self.o(c, x, y, r)

    def oval(self, c, x, y, w, h):
        self.o(c, x, y, w / 2 * 1.4, h)

    def ring(self, c, x, y, r, w):
        self.d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], outline=c, width=round(w * S))

    def diamond(self, c, x, y, w, h):
        self.p(c, [(x, y - h), (x + w, y), (x, y + h), (x - w, y)])

    def spikes(self, x, y, r, n, inner, turn=0):
        n = int(n)
        return [
            (x + (r if i % 2 == 0 else r * inner) * sin(i * pi / n + turn), y - (r if i % 2 == 0 else r * inner) * cos(i * pi / n + turn))
            for i in range(2 * n)
        ]

    def star(self, c, x, y, r, n=5):
        self.p(c, self.spikes(x, y, r, n, {4: 0.34, 5: 0.382, 6: 0.5, 7: 0.5, 8: 0.55}.get(int(n), 0.66)))

    def starline(self, c, x, y, r, n, w):
        p = self.spikes(x, y, r, n, 0.52 if n > 5 else 0.382)
        self.l(c, p + p[:2], w)

    def sun(self, c, x, y, r, n):
        n = int(n)
        for i in range(n):
            a = i * 2 * pi / n
            b = pi / n * 0.62
            self.p(
                c,
                [
                    (x + r * 0.62 * sin(a - b), y - r * 0.62 * cos(a - b)),
                    (x + r * 1.12 * sin(a), y - r * 1.12 * cos(a)),
                    (x + r * 0.62 * sin(a + b), y - r * 0.62 * cos(a + b)),
                ],
            )
        self.o(c, x, y, r * 0.56)

    def rays(self, c, x, y, n):
        n = int(n) * 2
        for i in range(0, n, 2):
            a, b = i * 2 * pi / n, pi / n * 0.62
            self.p(c, [(x, y), (x + 1.4 * sin(a - b), y - 1.4 * cos(a - b)), (x + 1.4 * sin(a + b), y - 1.4 * cos(a + b))])

    def crescent(self, c, x, y, r, dx, dy):
        mask = Image.new("L", self.img.size, 0)
        d = ImageDraw.Draw(mask)
        d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=255)
        q = r * 0.8
        x2, y2 = x + dx * r * 0.4, y + dy * r * 0.4
        d.ellipse([(x2 - q) * S, (y2 - q) * S, (x2 + q) * S, (y2 + q) * S], fill=0)
        self.img.paste(Image.new("RGB", self.img.size, c), (0, 0), mask)

    def moon(self, c, x, y, r):
        self.crescent(c, x, y, r, 1, 0)

    def moonup(self, c, x, y, r):
        self.crescent(c, x, y, r, 0, -1)

    def ring5(self, c, n, x, y, R, r):
        for i in range(int(n)):
            a = i * 2 * pi / n
            self.star(c, x + R * sin(a), y - R * cos(a), r)

    def arc5(self, c, n, x, y, R, r):
        for i in range(int(n)):
            a = (i / (n - 1) - 0.5) * pi * 0.82
            self.star(c, x + R * sin(a), y - R * cos(a), r)

    def row(self, c, n, x1, y1, x2, y2, r, points=5):
        for i in range(int(n)):
            t = i / (n - 1)
            self.star(c, x1 + (x2 - x1) * t, y1 + (y2 - y1) * t, r, points)

    def beads(self, c, x, y1, y2, n, r):
        for i in range(int(n)):
            y = y1 + (y2 - y1) * i / (n - 1)
            self.p(c, [(x, y - r), (x + r * 0.8, y), (x, y + r), (x - r * 0.8, y)])

    def check(self, a, b, x, y, size, n):
        n = int(n)
        s = size / n
        for i in range(n):
            for j in range(n):
                self.rect(b if (i + j) % 2 else a, x - size / 2 + i * s, y - size / 2 + j * s, s + 0.001, s + 0.001)

    def yin(self, a, b, x, y, r):
        self.o(b, x, y, r)
        self.d.pieslice([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], 180, 360, fill=a)
        self.o(a, x - r / 2, y, r / 2)
        self.o(b, x + r / 2, y, r / 2)

    # ----- emblems, drawn in a box from -1 to 1
    def e(self, c, x, y, r, pts, mirror=False):
        self.p(c, [(x + a * r, y + b * r) for a, b in pts])
        if mirror:
            self.p(c, [(x - a * r, y + b * r) for a, b in pts])

    def bird(self, c, x, y, r):
        for i, (l, a) in enumerate(((1, -62), (0.98, -44), (0.92, -27), (0.82, -10), (0.68, 8))):
            t = a * pi / 180
            ex, ey = l * cos(t), l * sin(t) * 0.95 + 0.1
            nx, ny = -sin(t) * 0.1, cos(t) * 0.1
            self.e(c, x, y, r, [(0.1, -0.12 + i * 0.09), (ex + nx * -1, ey - ny), (ex * 1.04, ey), (ex + nx, ey + ny), (0.1, 0.1 + i * 0.09)], True)
        self.e(c, x, y, r, [(-0.17, -0.4), (0.17, -0.4), (0.24, 0.1), (0.13, 0.5), (-0.13, 0.5), (-0.24, 0.1)])
        self.o(c, x, y - 0.52 * r, 0.17 * r)
        self.e(c, x, y, r, [(0.1, -0.6), (0.36, -0.5), (0.1, -0.42)])
        self.e(c, x, y, r, [(-0.1, 0.4), (0.1, 0.4), (0.3, 0.95), (0, 0.84), (-0.3, 0.95)])

    def wing(self, c, x, y, r):
        self.e(c, x, y, r, [(0, 0.3), (0.12, -0.05), (0.45, -0.32), (1, -0.38), (0.72, -0.05), (0.4, 0.2), (0.12, 0.38)], True)
        self.o(c, x, y + 0.02 * r, 0.16 * r)

    def bear(self, c, x, y, r):
        self.o(c, x - 0.55 * r, y - 0.55 * r, 0.27 * r)
        self.o(c, x + 0.55 * r, y - 0.55 * r, 0.27 * r)
        self.o(c, x, y, 0.78 * r, 0.74 * r)
        dark = "#3a2a10"
        self.o(dark, x - 0.3 * r, y - 0.14 * r, 0.09 * r)
        self.o(dark, x + 0.3 * r, y - 0.14 * r, 0.09 * r)
        self.o(dark, x, y + 0.2 * r, 0.19 * r, 0.13 * r)
        self.l(dark, [(x - 0.22 * r, y + 0.5 * r), (x, y + 0.42 * r), (x + 0.22 * r, y + 0.5 * r)], 0.07 * r)

    def lily(self, c, x, y, r):
        self.e(c, x, y, r, [(0, -1), (0.24, -0.45), (0.2, 0.2), (0, 0.45), (-0.2, 0.2), (-0.24, -0.45)])
        self.e(
            c,
            x,
            y,
            r,
            [(0.22, 0.2), (0.3, -0.3), (0.6, -0.58), (0.86, -0.42), (0.92, -0.05), (0.72, 0.12), (0.66, -0.12), (0.48, -0.05), (0.42, 0.3)],
            True,
        )
        self.e(c, x, y, r, [(-0.5, 0.22), (0.5, 0.22), (0.5, 0.4), (-0.5, 0.4)])
        self.e(c, x, y, r, [(0, 0.3), (0.18, 0.6), (0.34, 0.92), (0, 0.78), (-0.34, 0.92), (-0.18, 0.6)])

    def lotus(self, c, x, y, r):
        def petal(a, l, w):
            t = a * pi / 180
            ux, uy = sin(t), -cos(t)
            vx, vy = cos(t), sin(t)
            self.e(
                c,
                x,
                y + 0.35 * r,
                r,
                [(0, 0), (ux * l * 0.45 + vx * w, uy * l * 0.45 + vy * w), (ux * l, uy * l), (ux * l * 0.45 - vx * w, uy * l * 0.45 - vy * w)],
            )

        for a, l, w in ((0, 1.25, 0.2), (-36, 1.15, 0.17), (36, 1.15, 0.17), (-68, 1.08, 0.14), (68, 1.08, 0.14)):
            petal(a, l, w)
        self.e(c, x, y, r, [(-0.8, 0.5), (0.8, 0.5), (0.45, 0.72), (-0.45, 0.72)])

    def leaf(self, c, x, y, r):
        # a fern: curved stem with paired leaves
        for i in range(15):
            t = i / 14
            px, py = x + (-0.55 + 1.1 * t) * r, y + (0.95 - 1.7 * t - 0.25 * sin(t * pi)) * r
            l = (0.62 * sin(pi * (t * 0.86 + 0.12)) + 0.04) * r
            for s in (-1, 1):
                a = -0.55 + s * 0.95
                self.p(c, [(px - 0.035 * r, py), (px + l * cos(a) * 1.0, py + l * sin(a)), (px + 0.055 * r, py + 0.05 * r)])
        self.l(c, [(x + (-0.55 + 1.1 * t / 12) * r, y + (0.95 - 1.7 * t / 12 - 0.25 * sin(t / 12 * pi)) * r) for t in range(13)], 0.05 * r)

    def tree(self, c, x, y, r):
        self.e(c, x, y, r, [(-0.1, 0), (0.1, 0), (0.16, 0.85), (0.42, 1), (-0.42, 1), (-0.16, 0.85)])
        for a, b, q in ((0, -0.55, 0.42), (-0.45, -0.25, 0.37), (0.45, -0.25, 0.37), (-0.2, -0.1, 0.3), (0.2, -0.1, 0.3)):
            self.o(c, x + a * r, y + b * r, q * r)

    def pine(self, c, x, y, r):
        for i in range(4):
            b = -1 + i * 0.42
            w = 0.32 + i * 0.19
            self.e(c, x, y, r, [(0, b), (w, b + 0.56), (w * 0.4, b + 0.48), (-w * 0.4, b + 0.48), (-w, b + 0.56)])
        self.e(c, x, y, r, [(-0.09, 0.6), (0.09, 0.6), (0.09, 1), (-0.09, 1)])

    def palm(self, c, x, y, r):
        self.l(c, [(x + 0.12 * r, y + 0.98 * r), (x + 0.1 * r, y + 0.5 * r), (x, y - 0.2 * r)], 0.12 * r)
        for a in (-172, -138, -90, -42, -8):
            t = a * pi / 180
            ex, ey = cos(t), sin(t) * 0.75 + 0.18
            m = (ex * 0.55, ey * 0.55 - 0.32)
            self.e(c, x, y - 0.2 * r, r, [(0, -0.05), (m[0], m[1] - 0.1), (ex, ey), (m[0] * 0.95, m[1] + 0.16), (0, 0.08)])
        self.e(c, x, y, r, [(-0.4, 0.92), (0.6, 0.92), (0.75, 1), (-0.55, 1)])

    def clover(self, c, x, y, r):
        for a in (0, 120, 240):
            t = a * pi / 180
            ux, uy = sin(t), -cos(t)
            vx, vy = cos(t), sin(t)
            for s in (-1, 1):
                self.o(c, x + (ux * 0.56 + vx * s * 0.21) * r, y + (uy * 0.56 + vy * s * 0.21 - 0.1) * r, 0.25 * r)
            self.e(c, x, y, r, [(0, -0.1), (ux * 0.5 + vx * 0.4, uy * 0.5 + vy * 0.4 - 0.1), (ux * 0.5 - vx * 0.4, uy * 0.5 - vy * 0.4 - 0.1)])
        self.l(c, [(x, y), (x + 0.1 * r, y + 0.6 * r), (x + 0.3 * r, y + r)], 0.11 * r)

    def cactus(self, c, x, y, r):
        w = 0.24 * r
        self.l(c, [(x, y - 0.85 * r), (x, y + 0.95 * r)], w * 1.25)
        self.l(c, [(x, y + 0.35 * r), (x - 0.55 * r, y + 0.35 * r), (x - 0.55 * r, y - 0.3 * r)], w)
        self.l(c, [(x, y + 0.1 * r), (x + 0.55 * r, y + 0.1 * r), (x + 0.55 * r, y - 0.5 * r)], w)

    def crown(self, c, x, y, r):
        self.e(c, x, y, r, [(-0.85, 0.6), (-1, -0.45), (-0.5, 0.05), (0, -0.75), (0.5, 0.05), (1, -0.45), (0.85, 0.6)])
        self.e(c, x, y, r, [(-0.85, 0.7), (0.85, 0.7), (0.85, 0.9), (-0.85, 0.9)])
        for a, b in ((-1, -0.5), (0, -0.82), (1, -0.5)):
            self.o(c, x + a * r, y + b * r, 0.13 * r)

    def castle(self, c, x, y, r):
        for a, t in ((-0.62, -0.55), (0, -0.95), (0.62, -0.55)):
            self.e(c, x + a * r, y, r, [(-0.26, t + 0.2), (0.26, t + 0.2), (0.26, 0.9), (-0.26, 0.9)])
            for k in (-0.26, -0.06, 0.14):
                self.e(c, x + a * r, y, r, [(k, t), (k + 0.12, t), (k + 0.12, t + 0.22), (k, t + 0.22)])
        self.e(c, x, y, r, [(-0.9, 0.1), (0.9, 0.1), (0.9, 0.9), (-0.9, 0.9)])

    def temple(self, c, x, y, r):
        self.e(c, x, y, r, [(-1.25, 0.75), (1.25, 0.75), (1.25, 0.95), (-1.25, 0.95)])
        self.e(c, x, y, r, [(-1.05, 0.5), (1.05, 0.5), (1.05, 0.7), (-1.05, 0.7)])
        for a, h in ((-0.75, -0.15), (0, -0.95), (0.75, -0.15)):
            self.e(c, x + a * r, y, r, [(-0.26, 0.45), (-0.2, h + 0.5), (0, h), (0.2, h + 0.5), (0.26, 0.45)])

    def arch(self, c, x, y, r):
        self.e(c, x, y, r, [(-0.8, 0.8), (0.8, 0.8), (0.8, 0), (-0.8, 0)])
        self.o(c, x, y - 0.02 * r, 0.55 * r, 0.6 * r)
        for s in (-1, 1):
            self.e(c, x + s * 0.95 * r, y, r, [(-0.1, 0.8), (0.1, 0.8), (0.1, -0.5), (0, -0.85), (-0.1, -0.5)])
        self.e(c, x, y, r, [(-0.03, -0.5), (0.03, -0.5), (0.03, -0.95), (-0.03, -0.95)])

    def mountain(self, c, x, y, r):
        self.e(c, x, y, r, [(-1.2, 0.75), (-0.5, -0.35), (-0.25, -0.02), (0.18, -0.85), (0.62, 0), (0.8, -0.2), (1.3, 0.75)])

    def waves(self, c, x, y, r):
        for k in (-0.42, 0, 0.42):
            self.l(
                c,
                [
                    (x + (i / 24 * 2 - 1) * r, y + (k * 0.7) * min(r, 0.3) + 0.035 * min(1, r * 5) * sin(i / 24 * 2 * pi * max(2, round(r * 8))))
                    for i in range(25)
                ],
                0.035 * min(1, r * 5),
            )

    def flame(self, c, x, y, r):
        self.e(
            c,
            x,
            y,
            r,
            [
                (0.05, -1),
                (0.42, -0.45),
                (0.62, 0.1),
                (0.5, 0.62),
                (0.15, 0.95),
                (-0.2, 0.95),
                (-0.55, 0.62),
                (-0.6, 0.1),
                (-0.38, -0.25),
                (-0.25, 0.1),
                (-0.12, -0.4),
            ],
        )

    def laurel(self, c, x, y, r):
        for s in (-1, 1):
            for i in range(7):
                a = (200 - i * 27) * pi / 180
                px, py = x + s * 0.88 * r * sin(a) * -1 * -1, y - 0.88 * r * cos(a)
                t = a + 0.5
                l = 0.3 * r
                q = 0.1 * r
                ux, uy = s * sin(t), -cos(t)
                self.p(
                    c,
                    [
                        (px - ux * l * 0.5, py - uy * l * 0.5),
                        (px + uy * q, py - ux * q),
                        (px + ux * l * 0.6, py + uy * l * 0.6),
                        (px - uy * q, py + ux * q),
                    ],
                )
            self.l(
                c, [(x + s * 0.88 * r * sin((200 - i * 9) * pi / 180), y - 0.88 * r * cos((200 - i * 9) * pi / 180)) for i in range(20)], 0.035 * r
            )

    def shield(self, c, x, y, r):
        self.e(c, x, y, r, [(-0.8, -0.95), (0.8, -0.95), (0.8, 0), (0.68, 0.4), (0.4, 0.75), (0, 1.05), (-0.4, 0.75), (-0.68, 0.4), (-0.8, 0)])

    def anchor(self, c, x, y, r):
        self.ring(c, x, y - 0.72 * r, 0.24 * r, 0.1 * r)
        self.l(c, [(x, y - 0.5 * r), (x, y + 0.85 * r)], 0.15 * r)
        self.l(c, [(x - 0.42 * r, y - 0.3 * r), (x + 0.42 * r, y - 0.3 * r)], 0.13 * r)
        self.l(c, [(x + 0.78 * r * sin(a * pi / 180), y + 0.1 * r + 0.78 * r * cos(a * pi / 180)) for a in range(-72, 73, 8)], 0.15 * r)
        for s in (-1, 1):
            self.e(c, x + s * 0.74 * r, y + 0.3 * r, r, [(-0.22, 0.12), (0, -0.32), (0.22, 0.12)])

    def sword(self, c, x, y, r):
        self.l(c, [(x - r, y + 0.05 * r), (x - 0.2 * r, y + 0.02 * r), (x + 0.5 * r, y - 0.06 * r), (x + 0.95 * r, y - 0.24 * r)], 0.09 * r)
        self.l(c, [(x - 0.72 * r, y - 0.16 * r), (x - 0.72 * r, y + 0.24 * r)], 0.08 * r)
        self.o(c, x - r, y + 0.05 * r, 0.08 * r)

    def keys(self, c, x, y, r):
        for s in (-1, 1):
            self.l(c, [(x - s * 0.6 * r, y - 0.7 * r), (x + s * 0.55 * r, y + 0.55 * r)], 0.13 * r)
            self.ring(c, x + s * 0.66 * r, y + 0.7 * r, 0.28 * r, 0.1 * r)
            self.l(c, [(x - s * 0.55 * r, y - 0.62 * r), (x - s * 0.85 * r, y - 0.35 * r)], 0.12 * r)
            self.l(c, [(x - s * 0.32 * r, y - 0.38 * r), (x - s * 0.58 * r, y - 0.12 * r)], 0.11 * r)

    def gear(self, c, x, y, r):
        hole = self.img.getpixel((int(x * S), int(y * S)))
        for i in range(12):
            a = i * pi / 6
            self.p(c, [(x + q * r * sin(a + b), y - q * r * cos(a + b)) for q, b in ((0.75, -0.16), (1.04, -0.1), (1.04, 0.1), (0.75, 0.16))])
        self.o(c, x, y, 0.84 * r)
        self.o("#%02x%02x%02x" % hole, x, y, 0.55 * r)


def value(word):
    if word.startswith("#"):
        return word
    if "," in word:
        a, b = word.split(",")
        return float(a), float(b)
    return float(word)


def main(game, only):
    folder = Path(game, "flags")
    folder.mkdir(exist_ok=True)
    made, bad = 0, []
    for line in (HERE / "flags.txt").read_text("utf8").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        name, spec = line.split(":", 1)
        if only and name not in only:
            continue
        f = Flag()
        for part in spec.split(";"):
            word, *args = part.split()
            try:
                getattr(f, word)(*[value(a) for a in args])
            except Exception as e:
                bad.append(f"{name}: '{part.strip()}' {type(e).__name__} {e}")
        f.img.resize((OUT_W, OUT_H), Image.LANCZOS).save(folder / f"{name}.webp", quality=92, method=4)
        made += 1
    have = {p.stem for p in Path(game, "data/countries").rglob("*.json")}
    drawn = {p.stem for p in folder.glob("*.webp")}
    print(
        f"flags: {made} drawn; countries without a flag: {sorted(have - drawn) or 'none'}; flags without a country: {sorted(drawn - have) or 'none'}"
    )
    for b in bad:
        print("  PROBLEM", b)


main(sys.argv[1], sys.argv[2:])
