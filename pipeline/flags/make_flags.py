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
from math import cos, sin, pi, hypot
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
    def p(self, c, pts): self.d.polygon([(x * S, y * S) for x, y in pts], fill=c)
    def o(self, c, x, y, rx, ry=None): ry = ry or rx; self.d.ellipse([(x - rx) * S, (y - ry) * S, (x + rx) * S, (y + ry) * S], fill=c)
    def l(self, c, pts, w):
        self.d.line([(x * S, y * S) for x, y in pts], fill=c, width=max(1, round(w * S)), joint="curve")
        for x, y in (pts[0], pts[-1]): self.o(c, x, y, w / 2)

    def bg(self, c): self.d.rectangle([0, 0, 1.5 * S, S], fill=c)
    def bg2(self): self.p("#f1c92c", [(.95, 0), (1.5, 0), (1.5, .35), (.55, 1), (0, 1), (0, .65)])
    def rect(self, c, x, y, w, h): self.p(c, [(x, y), (x + w, y), (x + w, y + h), (x, y + h)])

    def split(self, args):
        colors = [a for a in args if isinstance(a, str)]
        sizes = [a for a in args if not isinstance(a, str)] or [1] * len(colors)
        t, at, out = sum(sizes), 0, []
        for c, s in zip(colors, sizes): out.append((c, at / t, (at + s) / t)); at += s
        return out

    def h(self, *a):
        for c, f, t in self.split(a): self.rect(c, 0, f, 1.5, t - f + .002)
    def v(self, *a):
        for c, f, t in self.split(a): self.rect(c, 1.5 * f, 0, 1.5 * (t - f) + .002, 1)
    def stripes(self, n, a, b):
        for i in range(int(n)): self.rect(b if i % 2 else a, 0, i / n, 1.5, 1 / n + .002)
    def quarters(self, a, b, c, d): self.rect(a, 0, 0, .75, .5); self.rect(b, .75, 0, .75, .5); self.rect(c, 0, .5, .75, .5); self.rect(d, .75, .5, .75, .5)
    def poly(self, c, *pts): self.p(c, pts)
    def tri(self, c, depth): self.p(c, [(0, 0), (depth, .5), (0, 1)])
    def frame(self, c, w): self.rect(c, 0, 0, 1.5, w); self.rect(c, 0, 1 - w, 1.5, w); self.rect(c, 0, 0, w, 1); self.rect(c, 1.5 - w, 0, w, 1)
    def cross(self, c, w, x): self.rect(c, x - w / 2, 0, w, 1); self.rect(c, 0, .5 - w / 2, 1.5, w)
    def bandu(self, c, w): k = w * .6; self.p(c, [(0, 1 - k), (1.5 - k * 1.5, 0), (1.5, 0), (1.5, k), (k * 1.5, 1), (0, 1)])
    def bandd(self, c, w): k = w * .6; self.p(c, [(0, 0), (k * 1.5, 0), (1.5, 1 - k), (1.5, 1), (1.5 - k * 1.5, 1), (0, k)])
    def salt(self, c, w): self.bandu(c, w); self.bandd(c, w)
    def serrate(self, c, depth, n):
        n = int(n); pts = [(0, 0)]
        for i in range(n): pts += [(depth - .12, i / n), (depth + .06, (i + .5) / n)]
        self.p(c, pts + [(depth - .12, 1), (0, 1)])

    # ----- simple figures
    def disc(self, c, x, y, r): self.o(c, x, y, r)
    def oval(self, c, x, y, w, h): self.o(c, x, y, w / 2 * 1.4, h)
    def ring(self, c, x, y, r, w): self.d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], outline=c, width=round(w * S))
    def diamond(self, c, x, y, w, h): self.p(c, [(x, y - h), (x + w, y), (x, y + h), (x - w, y)])
    def spikes(self, x, y, r, n, inner, turn=0): n = int(n); return [(x + (r if i % 2 == 0 else r * inner) * sin(i * pi / n + turn), y - (r if i % 2 == 0 else r * inner) * cos(i * pi / n + turn)) for i in range(2 * n)]
    def star(self, c, x, y, r, n=5): self.p(c, self.spikes(x, y, r, n, {4: .34, 5: .382, 6: .5, 7: .5, 8: .55}.get(int(n), .66)))
    def starline(self, c, x, y, r, n, w): p = self.spikes(x, y, r, n, .52 if n > 5 else .382); self.l(c, p + p[:2], w)
    def sun(self, c, x, y, r, n):
        n = int(n)
        for i in range(n):
            a = i * 2 * pi / n; b = pi / n * .62
            self.p(c, [(x + r * .62 * sin(a - b), y - r * .62 * cos(a - b)), (x + r * 1.12 * sin(a), y - r * 1.12 * cos(a)), (x + r * .62 * sin(a + b), y - r * .62 * cos(a + b))])
        self.o(c, x, y, r * .56)
    def rays(self, c, x, y, n):
        n = int(n) * 2
        for i in range(0, n, 2): a, b = i * 2 * pi / n, pi / n * .62; self.p(c, [(x, y), (x + 1.4 * sin(a - b), y - 1.4 * cos(a - b)), (x + 1.4 * sin(a + b), y - 1.4 * cos(a + b))])
    def crescent(self, c, x, y, r, dx, dy):
        mask = Image.new("L", self.img.size, 0); d = ImageDraw.Draw(mask)
        d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=255)
        q = r * .8; x2, y2 = x + dx * r * .4, y + dy * r * .4
        d.ellipse([(x2 - q) * S, (y2 - q) * S, (x2 + q) * S, (y2 + q) * S], fill=0)
        self.img.paste(Image.new("RGB", self.img.size, c), (0, 0), mask)
    def moon(self, c, x, y, r): self.crescent(c, x, y, r, 1, 0)
    def moonup(self, c, x, y, r): self.crescent(c, x, y, r, 0, -1)
    def ring5(self, c, n, x, y, R, r):
        for i in range(int(n)): a = i * 2 * pi / n; self.star(c, x + R * sin(a), y - R * cos(a), r)
    def arc5(self, c, n, x, y, R, r):
        for i in range(int(n)): a = (i / (n - 1) - .5) * pi * .82; self.star(c, x + R * sin(a), y - R * cos(a), r)
    def row(self, c, n, x1, y1, x2, y2, r, points=5):
        for i in range(int(n)): t = i / (n - 1); self.star(c, x1 + (x2 - x1) * t, y1 + (y2 - y1) * t, r, points)
    def beads(self, c, x, y1, y2, n, r):
        for i in range(int(n)): y = y1 + (y2 - y1) * i / (n - 1); self.p(c, [(x, y - r), (x + r * .8, y), (x, y + r), (x - r * .8, y)])
    def check(self, a, b, x, y, size, n):
        n = int(n); s = size / n
        for i in range(n):
            for j in range(n): self.rect(b if (i + j) % 2 else a, x - size / 2 + i * s, y - size / 2 + j * s, s + .001, s + .001)
    def yin(self, a, b, x, y, r):
        self.o(b, x, y, r); self.d.pieslice([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], 180, 360, fill=a)
        self.o(a, x - r / 2, y, r / 2); self.o(b, x + r / 2, y, r / 2)

    # ----- emblems, drawn in a box from -1 to 1
    def e(self, c, x, y, r, pts, mirror=False):
        self.p(c, [(x + a * r, y + b * r) for a, b in pts])
        if mirror: self.p(c, [(x - a * r, y + b * r) for a, b in pts])

    def bird(self, c, x, y, r):
        for i, (l, a) in enumerate(((1, -62), (.98, -44), (.92, -27), (.82, -10), (.68, 8))):
            t = a * pi / 180; ex, ey = l * cos(t), l * sin(t) * .95 + .1; nx, ny = -sin(t) * .1, cos(t) * .1
            self.e(c, x, y, r, [(.1, -.12 + i * .09), (ex + nx * -1, ey - ny), (ex * 1.04, ey), (ex + nx, ey + ny), (.1, .1 + i * .09)], True)
        self.e(c, x, y, r, [(-.17, -.4), (.17, -.4), (.24, .1), (.13, .5), (-.13, .5), (-.24, .1)])
        self.o(c, x, y - .52 * r, .17 * r); self.e(c, x, y, r, [(.1, -.6), (.36, -.5), (.1, -.42)])
        self.e(c, x, y, r, [(-.1, .4), (.1, .4), (.3, .95), (0, .84), (-.3, .95)])
    def wing(self, c, x, y, r): self.e(c, x, y, r, [(0, .3), (.12, -.05), (.45, -.32), (1, -.38), (.72, -.05), (.4, .2), (.12, .38)], True); self.o(c, x, y + .02 * r, .16 * r)
    def bear(self, c, x, y, r):
        self.o(c, x - .55 * r, y - .55 * r, .27 * r); self.o(c, x + .55 * r, y - .55 * r, .27 * r); self.o(c, x, y, .78 * r, .74 * r)
        dark = "#3a2a10"
        self.o(dark, x - .3 * r, y - .14 * r, .09 * r); self.o(dark, x + .3 * r, y - .14 * r, .09 * r); self.o(dark, x, y + .2 * r, .19 * r, .13 * r); self.l(dark, [(x - .22 * r, y + .5 * r), (x, y + .42 * r), (x + .22 * r, y + .5 * r)], .07 * r)
    def lily(self, c, x, y, r):
        self.e(c, x, y, r, [(0, -1), (.24, -.45), (.2, .2), (0, .45), (-.2, .2), (-.24, -.45)])
        self.e(c, x, y, r, [(.22, .2), (.3, -.3), (.6, -.58), (.86, -.42), (.92, -.05), (.72, .12), (.66, -.12), (.48, -.05), (.42, .3)], True)
        self.e(c, x, y, r, [(-.5, .22), (.5, .22), (.5, .4), (-.5, .4)]); self.e(c, x, y, r, [(0, .3), (.18, .6), (.34, .92), (0, .78), (-.34, .92), (-.18, .6)])
    def lotus(self, c, x, y, r):
        def petal(a, l, w):
            t = a * pi / 180; ux, uy = sin(t), -cos(t); vx, vy = cos(t), sin(t)
            self.e(c, x, y + .35 * r, r, [(0, 0), (ux * l * .45 + vx * w, uy * l * .45 + vy * w), (ux * l, uy * l), (ux * l * .45 - vx * w, uy * l * .45 - vy * w)])
        for a, l, w in ((0, 1.25, .2), (-36, 1.15, .17), (36, 1.15, .17), (-68, 1.08, .14), (68, 1.08, .14)): petal(a, l, w)
        self.e(c, x, y, r, [(-.8, .5), (.8, .5), (.45, .72), (-.45, .72)])
    def leaf(self, c, x, y, r):
        # a fern: curved stem with paired leaves
        for i in range(15):
            t = i / 14; px, py = x + (-.55 + 1.1 * t) * r, y + (.95 - 1.7 * t - .25 * sin(t * pi)) * r
            l = (.62 * sin(pi * (t * .86 + .12)) + .04) * r
            for s in (-1, 1): a = -.55 + s * .95; self.p(c, [(px - .035 * r, py), (px + l * cos(a) * 1.0, py + l * sin(a)), (px + .055 * r, py + .05 * r)])
        self.l(c, [(x + (-.55 + 1.1 * t / 12) * r, y + (.95 - 1.7 * t / 12 - .25 * sin(t / 12 * pi)) * r) for t in range(13)], .05 * r)
    def tree(self, c, x, y, r):
        self.e(c, x, y, r, [(-.1, 0), (.1, 0), (.16, .85), (.42, 1), (-.42, 1), (-.16, .85)])
        for a, b, q in ((0, -.55, .42), (-.45, -.25, .37), (.45, -.25, .37), (-.2, -.1, .3), (.2, -.1, .3)): self.o(c, x + a * r, y + b * r, q * r)
    def pine(self, c, x, y, r):
        for i in range(4): b = -1 + i * .42; w = .32 + i * .19; self.e(c, x, y, r, [(0, b), (w, b + .56), (w * .4, b + .48), (-w * .4, b + .48), (-w, b + .56)])
        self.e(c, x, y, r, [(-.09, .6), (.09, .6), (.09, 1), (-.09, 1)])
    def palm(self, c, x, y, r):
        self.l(c, [(x + .12 * r, y + .98 * r), (x + .1 * r, y + .5 * r), (x, y - .2 * r)], .12 * r)
        for a in (-172, -138, -90, -42, -8): t = a * pi / 180; ex, ey = cos(t), sin(t) * .75 + .18; m = (ex * .55, ey * .55 - .32); self.e(c, x, y - .2 * r, r, [(0, -.05), (m[0], m[1] - .1), (ex, ey), (m[0] * .95, m[1] + .16), (0, .08)])
        self.e(c, x, y, r, [(-.4, .92), (.6, .92), (.75, 1), (-.55, 1)])
    def clover(self, c, x, y, r):
        for a in (0, 120, 240):
            t = a * pi / 180; ux, uy = sin(t), -cos(t); vx, vy = cos(t), sin(t)
            for s in (-1, 1): self.o(c, x + (ux * .56 + vx * s * .21) * r, y + (uy * .56 + vy * s * .21 - .1) * r, .25 * r)
            self.e(c, x, y, r, [(0, -.1), (ux * .5 + vx * .4, uy * .5 + vy * .4 - .1), (ux * .5 - vx * .4, uy * .5 - vy * .4 - .1)])
        self.l(c, [(x, y), (x + .1 * r, y + .6 * r), (x + .3 * r, y + r)], .11 * r)
    def cactus(self, c, x, y, r):
        w = .24 * r; self.l(c, [(x, y - .85 * r), (x, y + .95 * r)], w * 1.25)
        self.l(c, [(x, y + .35 * r), (x - .55 * r, y + .35 * r), (x - .55 * r, y - .3 * r)], w); self.l(c, [(x, y + .1 * r), (x + .55 * r, y + .1 * r), (x + .55 * r, y - .5 * r)], w)
    def crown(self, c, x, y, r):
        self.e(c, x, y, r, [(-.85, .6), (-1, -.45), (-.5, .05), (0, -.75), (.5, .05), (1, -.45), (.85, .6)]); self.e(c, x, y, r, [(-.85, .7), (.85, .7), (.85, .9), (-.85, .9)])
        for a, b in ((-1, -.5), (0, -.82), (1, -.5)): self.o(c, x + a * r, y + b * r, .13 * r)
    def castle(self, c, x, y, r):
        for a, t in ((-.62, -.55), (0, -.95), (.62, -.55)):
            self.e(c, x + a * r, y, r, [(-.26, t + .2), (.26, t + .2), (.26, .9), (-.26, .9)])
            for k in (-.26, -.06, .14): self.e(c, x + a * r, y, r, [(k, t), (k + .12, t), (k + .12, t + .22), (k, t + .22)])
        self.e(c, x, y, r, [(-.9, .1), (.9, .1), (.9, .9), (-.9, .9)])
    def temple(self, c, x, y, r):
        self.e(c, x, y, r, [(-1.25, .75), (1.25, .75), (1.25, .95), (-1.25, .95)]); self.e(c, x, y, r, [(-1.05, .5), (1.05, .5), (1.05, .7), (-1.05, .7)])
        for a, h in ((-.75, -.15), (0, -.95), (.75, -.15)): self.e(c, x + a * r, y, r, [(-.26, .45), (-.2, h + .5), (0, h), (.2, h + .5), (.26, .45)])
    def arch(self, c, x, y, r):
        self.e(c, x, y, r, [(-.8, .8), (.8, .8), (.8, 0), (-.8, 0)]); self.o(c, x, y - .02 * r, .55 * r, .6 * r)
        for s in (-1, 1): self.e(c, x + s * .95 * r, y, r, [(-.1, .8), (.1, .8), (.1, -.5), (0, -.85), (-.1, -.5)])
        self.e(c, x, y, r, [(-.03, -.5), (.03, -.5), (.03, -.95), (-.03, -.95)])
    def mountain(self, c, x, y, r): self.e(c, x, y, r, [(-1.2, .75), (-.5, -.35), (-.25, -.02), (.18, -.85), (.62, 0), (.8, -.2), (1.3, .75)])
    def waves(self, c, x, y, r):
        for k in (-.42, 0, .42): self.l(c, [(x + (i / 24 * 2 - 1) * r, y + (k * .7) * min(r, .3) + .035 * min(1, r * 5) * sin(i / 24 * 2 * pi * max(2, round(r * 8)))) for i in range(25)], .035 * min(1, r * 5))
    def flame(self, c, x, y, r): self.e(c, x, y, r, [(.05, -1), (.42, -.45), (.62, .1), (.5, .62), (.15, .95), (-.2, .95), (-.55, .62), (-.6, .1), (-.38, -.25), (-.25, .1), (-.12, -.4)])
    def laurel(self, c, x, y, r):
        for s in (-1, 1):
            for i in range(7):
                a = (200 - i * 27) * pi / 180; px, py = x + s * .88 * r * sin(a) * -1 * -1, y - .88 * r * cos(a)
                t = a + .5; l = .3 * r; q = .1 * r; ux, uy = s * sin(t), -cos(t)
                self.p(c, [(px - ux * l * .5, py - uy * l * .5), (px + uy * q, py - ux * q), (px + ux * l * .6, py + uy * l * .6), (px - uy * q, py + ux * q)])
            self.l(c, [(x + s * .88 * r * sin((200 - i * 9) * pi / 180), y - .88 * r * cos((200 - i * 9) * pi / 180)) for i in range(20)], .035 * r)
    def shield(self, c, x, y, r): self.e(c, x, y, r, [(-.8, -.95), (.8, -.95), (.8, 0), (.68, .4), (.4, .75), (0, 1.05), (-.4, .75), (-.68, .4), (-.8, 0)])
    def anchor(self, c, x, y, r):
        self.ring(c, x, y - .72 * r, .24 * r, .1 * r); self.l(c, [(x, y - .5 * r), (x, y + .85 * r)], .15 * r); self.l(c, [(x - .42 * r, y - .3 * r), (x + .42 * r, y - .3 * r)], .13 * r)
        self.l(c, [(x + .78 * r * sin(a * pi / 180), y + .1 * r + .78 * r * cos(a * pi / 180)) for a in range(-72, 73, 8)], .15 * r)
        for s in (-1, 1): self.e(c, x + s * .74 * r, y + .3 * r, r, [(-.22, .12), (0, -.32), (.22, .12)])
    def sword(self, c, x, y, r): self.l(c, [(x - r, y + .05 * r), (x - .2 * r, y + .02 * r), (x + .5 * r, y - .06 * r), (x + .95 * r, y - .24 * r)], .09 * r); self.l(c, [(x - .72 * r, y - .16 * r), (x - .72 * r, y + .24 * r)], .08 * r); self.o(c, x - r, y + .05 * r, .08 * r)
    def keys(self, c, x, y, r):
        for s in (-1, 1): self.l(c, [(x - s * .6 * r, y - .7 * r), (x + s * .55 * r, y + .55 * r)], .13 * r); self.ring(c, x + s * .66 * r, y + .7 * r, .28 * r, .1 * r); self.l(c, [(x - s * .55 * r, y - .62 * r), (x - s * .85 * r, y - .35 * r)], .12 * r); self.l(c, [(x - s * .32 * r, y - .38 * r), (x - s * .58 * r, y - .12 * r)], .11 * r)
    def gear(self, c, x, y, r):
        hole = self.img.getpixel((int(x * S), int(y * S)))
        for i in range(12): a = i * pi / 6; self.p(c, [(x + q * r * sin(a + b), y - q * r * cos(a + b)) for q, b in ((.75, -.16), (1.04, -.1), (1.04, .1), (.75, .16))])
        self.o(c, x, y, .84 * r); self.o("#%02x%02x%02x" % hole, x, y, .55 * r)


def value(word):
    if word.startswith("#"): return word
    if "," in word: a, b = word.split(","); return float(a), float(b)
    return float(word)


def main(game, only):
    folder = Path(game, "flags"); folder.mkdir(exist_ok=True)
    made, bad = 0, []
    for line in (HERE / "flags.txt").read_text("utf8").splitlines():
        if not line.strip() or line.startswith("#"): continue
        name, spec = line.split(":", 1)
        if only and name not in only: continue
        f = Flag()
        for part in spec.split(";"):
            word, *args = part.split()
            try: getattr(f, word)(*[value(a) for a in args])
            except Exception as e: bad.append(f"{name}: '{part.strip()}' {type(e).__name__} {e}")
        f.img.resize((OUT_W, OUT_H), Image.LANCZOS).save(folder / f"{name}.webp", quality=92, method=4)
        made += 1
    have = {p.stem for p in Path(game, "data/countries").rglob("*.json")}
    drawn = {p.stem for p in folder.glob("*.webp")}
    print(f"flags: {made} drawn; countries without a flag: {sorted(have - drawn) or 'none'}; flags without a country: {sorted(drawn - have) or 'none'}")
    for b in bad: print("  PROBLEM", b)


main(sys.argv[1], sys.argv[2:])
