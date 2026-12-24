"""Draws the mouse pointers of the battlefield -> game/icons/pointer_*.png

The middle of a picture is its hot spot, only the arrow points with its tip. Put your own pictures with the same
names into game/custom/icons to replace them.
"""

import math, os, sys
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/icons")
N, S = 48, 8  # finished size, and how much larger it is drawn
RED, ORANGE, GREEN, CYAN, WHITE = (255, 62, 44), (255, 158, 48), (110, 255, 96), (92, 214, 255), (238, 242, 246)


class Sheet:
    def __init__(self):
        self.im = Image.new("L", (N * S, N * S))
        self.d = ImageDraw.Draw(self.im)

    def poly(self, *p, on=255):
        self.d.polygon([(x * S, y * S) for x, y in p], fill=on)

    def ring(self, r, w, a=0, b=360):
        c = N / 2
        self.d.arc([(c - r) * S, (c - r) * S, (c + r) * S, (c + r) * S], a, b, fill=255, width=round(w * S))

    def dot(self, r, on=255):
        c = N / 2
        self.d.ellipse([(c - r) * S, (c - r) * S, (c + r) * S, (c + r) * S], fill=on)

    def spoke(self, angle, r0, r1, w0, w1):
        """Wedge that runs from r0 to r1 in this direction."""
        c, a = N / 2, math.radians(angle)
        u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        self.poly(*[(c + u[0] * r + v[0] * w / 2, c + u[1] * r + v[1] * w / 2) for r, w in ((r0, w0), (r1, w1), (r1, -w1), (r0, -w0))])

    def head(self, angle, tip, back, w):
        """Arrow head whose tip lies at this distance from the middle."""
        c, a = N / 2, math.radians(angle)
        u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        k = tip + (back - tip) * 0.68
        self.poly(*[(c + u[0] * r + v[0] * s, c + u[1] * r + v[1] * s) for r, s in ((tip, 0), (back, w), (k, 0), (back, -w))])

    def finish(self, color, name):
        """Dark rim for every background, and a little light from above."""
        rim = self.im.filter(ImageFilter.MaxFilter(2 * round(1.5 * S) + 1)).filter(ImageFilter.GaussianBlur(S * 0.35))
        shade = Image.linear_gradient("L").resize(self.im.size)
        light = Image.composite(
            Image.new("RGB", self.im.size, tuple(int(c * 0.74) for c in color)),
            Image.new("RGB", self.im.size, tuple(min(255, int(c + (255 - c) * 0.30)) for c in color)),
            shade,
        )
        out = Image.new("RGBA", self.im.size, (8, 10, 13, 0))
        out.putalpha(rim.point(lambda v: int(v * 0.92)))
        out.paste(light, (0, 0), self.im)
        out.resize((N, N), Image.LANCZOS).save(os.path.join(OUT, f"pointer_{name}.png"))
        print("pointer_" + name)


def arrow(s):
    s.poly((3, 2), (3, 32), (10.5, 25.5), (16, 38), (21.5, 35.6), (16, 23.6), (26, 23.2))


def attack(s):
    for a in (0, 90, 180, 270):
        s.spoke(a, 21, 9, 5.2, 1.6)
    s.ring(15, 2.6, 18, 72)
    s.ring(15, 2.6, 108, 162)
    s.ring(15, 2.6, 198, 252)
    s.ring(15, 2.6, 288, 342)
    s.dot(2.2)


def target(s):
    s.ring(20, 2.4)
    s.ring(11, 2.0)
    for a in (0, 90, 180, 270):
        s.spoke(a, 23, 14, 3.0, 3.0)
    for a in (45, 135, 225, 315):
        s.head(a, 13, 20, 4.2)
    s.dot(2.0)


def select(s):
    a, b, w = 6, 16, 3.4
    for x, y in ((0, 0), (1, 0), (0, 1), (1, 1)):
        m = lambda p: tuple((N - q if f else q) for q, f in zip(p, (x, y)))
        s.poly(m((a, a)), m((b, a)), m((b, a + w)), m((a + w, a + w)), m((a + w, b)), m((a, b)))
    s.dot(2.0)


def move(s):
    for a in (0, 90, 180, 270):
        s.head(a, 6, 18.5, 6.4)


def use(s):
    s.ring(19, 3.0, -58, 238)
    s.poly((20.6, 3), (27.4, 3), (27.4, 21), (34, 21), (24, 33), (14, 21), (20.6, 21))


def no(s):
    s.ring(19, 4.2)
    s.d.line([(11.5 * S, 11.5 * S), (36.5 * S, 36.5 * S)], fill=255, width=round(4.2 * S))


POINTERS = {
    "arrow": (arrow, WHITE),
    "attack": (attack, RED),
    "target": (target, ORANGE),
    "select": (select, GREEN),
    "move": (move, GREEN),
    "use": (use, CYAN),
    "no": (no, RED),
}

if __name__ == "__main__":
    for name in sys.argv[1:] or POINTERS:
        draw, color = POINTERS[name]
        s = Sheet()
        draw(s)
        s.finish(color, name)
