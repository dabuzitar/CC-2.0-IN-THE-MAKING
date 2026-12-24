"""Paints the leaders: python make_portraits.py <game folder> [face number ...]

Everybody is invented. leaders.txt describes each face in one line; change a word there and run this again.
Three pictures are made per leader: calm, mouth open (speaking) and eyes closed (blinking).
"""

import colorsys, random, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SIZE, S = 384, 3
N = SIZE * S
SKIN = ["#f3d3bd", "#eec4a5", "#e3b18d", "#d59f77", "#c58a60", "#b0754c", "#96603c", "#7c4c2f", "#653c26", "#50301f"]
HAIR = {
    "black": "#1b1613",
    "darkbrown": "#33231a",
    "brown": "#523725",
    "lightbrown": "#7d5a37",
    "blonde": "#c39a5c",
    "red": "#8f4422",
    "grey": "#86847f",
    "silver": "#b9b7b1",
    "white": "#e2dfd8",
}


def rgb(h):
    if isinstance(h, str):
        return np.array([int(h[i : i + 2], 16) / 255 for i in (1, 3, 5)], np.float32)
    return np.asarray(h, np.float32)


def tone(c, light=1.0, sat=1.0):
    h, l, s = colorsys.rgb_to_hls(*np.clip(rgb(c), 0, 1))
    return rgb(colorsys.hls_to_rgb(h, min(1, l * light), min(1, s * sat)))


def curve(points, closed=True, steps=14):
    """Smooth line through all points."""
    p = [np.array(q, float) for q in points]
    n = len(p)
    out = []
    for i in range(n if closed else n - 1):
        a, b, c, d = (p[(i + k) % n] if closed else p[min(max(i + k, 0), n - 1)] for k in (-1, 0, 1, 2))
        for t in np.linspace(0, 1, steps, endpoint=False):
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t**3))
    if not closed:
        out.append(p[-1])
    return [(x * S, y * S) for x, y in out]


class Mask(np.ndarray):
    """A picture-sized mask that remembers which part of it is used, so small details cost little time."""

    win = None

    def __array_finalize__(self, other):
        self.win = None


def window(m):
    if getattr(m, "win", None) is not None:
        return m.win
    rows, cols = np.flatnonzero(m.max(1) > 0.002), np.flatnonzero(m.max(0) > 0.002)
    if len(rows) == 0:
        return slice(0, 1), slice(0, 1)
    return slice(rows[0], rows[-1] + 1), slice(cols[0], cols[-1] + 1)


class Painter:
    def __init__(self):
        self.rgb = np.zeros((N, N, 3), np.float32)
        self.a = np.zeros((N, N), np.float32)

    def mask(self, *shapes, blur=0.0, smooth=True):
        todo, box = [], []
        for sh in shapes:
            if sh[0] == "oval":
                _, x, y, rx, ry = sh
                todo.append(("e", [((x - rx) * S, (y - ry) * S, (x + rx) * S, (y + ry) * S)]))
                box += [((x - rx) * S, (y - ry) * S), ((x + rx) * S, (y + ry) * S)]
            elif sh[0] == "line":
                pts = curve(sh[1], False)
                w = max(1, int(sh[2] * S))
                todo.append(("l", pts, w))
                box += [(x + k * w, y + k * w) for x, y in pts for k in (-1, 1)]
            elif sh[0] == "taper":  # thick at the start, thin at the end
                pts = curve(sh[1], False, 24)
                es = []
                for k, (x, y) in enumerate(pts):
                    q = (sh[2] + (sh[3] - sh[2]) * k / len(pts)) * S / 2
                    es.append((x - q, y - q, x + q, y + q))
                todo.append(("e", es))
                box += [e[:2] for e in es] + [e[2:] for e in es]
            else:
                pts = curve(sh) if smooth else [(x * S, y * S) for x, y in sh]
                todo.append(("p", pts))
                box += pts
        edge = blur * S * 3 + 3
        xs, ys = [q[0] for q in box], [q[1] for q in box]
        x0, x1 = int(np.clip(min(xs) - edge, 0, N - 2)), int(np.clip(max(xs) + edge, 2, N))
        y0, y1 = int(np.clip(min(ys) - edge, 0, N - 2)), int(np.clip(max(ys) + edge, 2, N))
        x1, y1 = max(x1, x0 + 1), max(y1, y0 + 1)
        im = Image.new("L", (x1 - x0, y1 - y0))
        d = ImageDraw.Draw(im)
        mv = lambda pts: [(x - x0, y - y0) for x, y in pts]
        for t in todo:
            if t[0] == "e":
                for e in t[1]:
                    d.ellipse([e[0] - x0, e[1] - y0, e[2] - x0, e[3] - y0], fill=255)
            elif t[0] == "l":
                d.line(mv(t[1]), fill=255, width=t[2], joint="curve")
            else:
                d.polygon(mv(t[1]), fill=255)
        if blur:
            im = im.filter(ImageFilter.GaussianBlur(blur * S))
        out = np.zeros((N, N), np.float32).view(Mask)
        out[y0:y1, x0:x1] = np.asarray(im, np.float32) / 255
        out.win = (slice(y0, y1), slice(x0, x1))
        return out

    def paint(self, mask, color, alpha=1.0, clip=None):
        w = window(mask)
        m = np.asarray(mask[w]) * alpha
        if clip is not None:
            m = m * np.asarray(clip[w])
        part = self.rgb[w]
        part += (rgb(color) - part) * m[..., None]
        if clip is None:
            q = self.a[w]
            q += (1 - q) * m

    def shade(self, mask, factor, clip=None):
        w = window(mask)
        m = np.asarray(mask[w])
        if clip is not None:
            m = m * np.asarray(clip[w])
        part = self.rgb[w]
        part *= 1 + (np.asarray(factor, np.float32) - 1) * m[..., None]

    def solid(self, mask, color, depth=0.42, soft=13, light=(-9, -8)):
        """Paints a shape and gives it volume: bright towards the lamp at the upper left, dark on the other side."""
        self.paint(mask, color)
        (ys, xs), q = window(mask), 4  # the soft light is computed in a small picture
        edge = int(soft * S * 2.5) + 40
        h, w = ys.stop - ys.start, xs.stop - xs.start
        big = Image.new("L", ((w + 2 * edge) // q * q, (h + 2 * edge) // q * q))
        m = np.asarray(mask[ys, xs])
        big.paste(Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8)), (edge, edge))
        small = big.resize((big.width // q, big.height // q), Image.BOX).filter(ImageFilter.GaussianBlur(soft * S / q))
        b = np.asarray(small, np.float32)

        def moved(dx, dy):
            return (
                np.asarray(Image.fromarray(np.roll(np.roll(b, round(dy / q), 0), round(dx / q), 1)).resize(big.size, Image.BILINEAR), np.float32)[
                    edge : edge + h, edge : edge + w
                ]
                / 255
            )

        dx, dy = light[0] * S, light[1] * S
        part = self.rgb[ys, xs]
        part *= 1 - depth * (np.clip(1 - moved(dx, dy), 0, 1) * m)[..., None]
        part *= 1 + depth * 0.55 * (np.clip(0.75 - moved(-dx, -dy), 0, 1) * m)[..., None]


def hair_strands(p, mask, color, r, flow, count=230, spread=0.35):
    w = window(mask)
    y0, x0 = w[0].start, w[1].start
    size = (w[1].stop - x0, w[0].stop - y0)
    im, im2 = Image.new("L", size), Image.new("L", size)
    d, d2 = ImageDraw.Draw(im), ImageDraw.Draw(im2)
    ys, xs = np.nonzero(np.asarray(mask[w])[::6, ::6] > 0.5)
    if len(ys) == 0:
        return
    for _ in range(count):
        k = r.randrange(len(ys))
        x, y = (xs[k] * 6 + x0) / S, (ys[k] * 6 + y0) / S
        pts = [(x, y)]
        for _ in range(9):
            a = flow(x, y) + r.uniform(-spread, spread) * 0.4
            x += np.cos(a) * 4.2
            y += np.sin(a) * 4.2
            pts.append((x, y))
        (d if r.random() < 0.5 else d2).line([(a * S - x0, b * S - y0) for a, b in pts], fill=r.randrange(90, 230), width=r.choice((1, 2, 2, 3)))
    soft = ImageFilter.GaussianBlur(0.8)
    part = p.rgb[w]
    m = np.asarray(mask[w])
    for picture, f in ((im, 1.45), (im2, 0.66)):
        part *= 1 + (f - 1) * (np.asarray(picture.filter(soft), np.float32) / 255 * m)[..., None]


def portrait(spec, mouth=0.0, closed=False):
    r = random.Random(spec["face"] * 7919 + 13)
    p = Painter()
    woman = spec["sex"] == "f"
    skin = tone(SKIN[spec["skin"]], r.uniform(0.97, 1.03))
    dark = spec["skin"] / 9
    hair = tone(HAIR[spec["hair"]], r.uniform(0.9, 1.1))
    brow = tone(hair, 0.62 if spec["hair"] in ("blonde", "grey", "silver", "white") else 0.9)
    age = spec["age"]
    old = np.clip((age - 38) / 32, 0, 1)
    style, dress = spec["style"], spec["dress"]
    color, accent = rgb(spec["color"]), rgb(spec["accent"])
    X, Y = 192, 158
    W = (57 if woman else 61) + r.uniform(-3, 3.5) + spec["wide"] * 4
    up, down = 80 + r.uniform(-2, 3), (76 if woman else 80) + r.uniform(-3, 3)
    jaw = (0.70 if woman else 0.83) + r.uniform(-0.05, 0.05) + spec["wide"] * 0.03
    chin = (0.27 if woman else 0.38) + r.uniform(-0.04, 0.05)
    half = [(0.50, -0.94), (0.84, -0.68), (0.985, -0.27), (0.98, 0.10), (0.92, 0.40), (jaw, 0.68), (chin, 0.95)]
    face = (
        [(X, Y - up)]
        + [(X + a * W, Y + b * (up if b < 0 else down)) for a, b in half]
        + [(X, Y + down)]
        + [(X - a * W, Y + b * (up if b < 0 else down)) for a, b in reversed(half)]
    )
    at = lambda a, b: (X + a * W, Y + b * (up if b < 0 else down))

    # ----- hair behind the head
    back = {
        "long": [
            at(-1.12, -0.7),
            at(0, -1.14),
            at(1.12, -0.7),
            at(1.34, 0.3),
            at(1.36, 1.25),
            at(0.7, 1.55),
            at(-0.7, 1.55),
            at(-1.36, 1.25),
            at(-1.34, 0.3),
        ],
        "wavy": [
            at(-1.14, -0.7),
            at(0, -1.15),
            at(1.14, -0.7),
            at(1.42, 0.0),
            at(1.30, 0.6),
            at(1.46, 1.05),
            at(0.6, 1.3),
            at(-0.6, 1.3),
            at(-1.46, 1.05),
            at(-1.30, 0.6),
            at(-1.42, 0.0),
        ],
        "bob": [
            at(-1.12, -0.7),
            at(0, -1.13),
            at(1.12, -0.7),
            at(1.30, 0.1),
            at(1.22, 0.78),
            at(0.6, 0.86),
            at(-0.6, 0.86),
            at(-1.22, 0.78),
            at(-1.30, 0.1),
        ],
        "braids": [
            at(-1.10, -0.7),
            at(0, -1.12),
            at(1.10, -0.7),
            at(1.26, 0.3),
            at(1.30, 1.5),
            at(0.8, 1.6),
            at(-0.8, 1.6),
            at(-1.30, 1.5),
            at(-1.26, 0.3),
        ],
        "afro": [
            at(-1.36, -0.45),
            at(-0.95, -1.12),
            at(0, -1.36),
            at(0.95, -1.12),
            at(1.36, -0.45),
            at(1.30, 0.2),
            at(0.9, 0.5),
            at(-0.9, 0.5),
            at(-1.30, 0.2),
        ],
    }.get(style)
    flow_side = lambda x, y: np.pi / 2 + (0.35 if x > X else -0.35) * (1 - min(1, max(0, (y - Y + 60) / 90)))
    if back:
        m = p.mask(back)
        p.solid(m, tone(hair, 0.72))
        hair_strands(p, m, hair, r, flow_side if style != "afro" else lambda x, y: r.uniform(0, 6.3), 300)
    if style == "bun":
        m = p.mask(("oval", X, Y - up * 1.16, 27, 23))
        p.solid(m, tone(hair, 0.85))
        hair_strands(p, m, hair, r, lambda x, y: 0.2, 40)

    # ----- neck and clothes
    nw = 26 if woman else 34
    sw = (112 if woman else 138) + spec["wide"] * 8
    top = Y + down + 24
    neck = p.mask(
        [
            (X - nw, Y + 40),
            (X + nw, Y + 40),
            (X + nw + 2, top - 4),
            (X + nw + 26, top + 16),
            (X + 20, top + 62),
            (X - 20, top + 62),
            (X - nw - 26, top + 16),
            (X - nw - 2, top - 4),
        ]
    )
    p.solid(neck, tone(skin, 0.95), 0.4, 11)
    body = [
        (X - nw - 6, top - 6),
        (X - sw * 0.62, top + 16),
        (X - sw * 0.95, top + 42),
        (X - sw - 14, top + 92),
        (X - sw - 20, 430),
        (X + sw + 20, 430),
        (X + sw + 14, top + 92),
        (X + sw * 0.95, top + 42),
        (X + sw * 0.62, top + 16),
        (X + nw + 6, top - 6),
        (X + 12, top + 26),
        (X, top + 34),
        (X - 12, top + 26),
    ]
    clothes(p, spec, r, X, top, nw, sw, body, color, accent, skin, woman)
    p.shade(p.mask(("oval", X + 5, Y + down + 8, nw + 9, 19), blur=8), 0.52, neck)  # shadow of the chin

    # ----- ears, head
    if style not in ("scarf", "ghutra", "long", "wavy", "bob") and not dress.startswith("veil"):
        for side in (-1, 1):
            e = p.mask(("oval", X + side * W * 1.03, Y + 8, 8.5, 16))
            p.solid(e, tone(skin, 0.94), 0.35, 5)
            p.shade(p.mask(("oval", X + side * W * 1.04, Y + 7, 4, 9), blur=2), 0.66, e)
            if woman:
                p.paint(p.mask(("oval", X + side * W * 1.04, Y + 27, 3.2, 3.6)), accent * 0.5 + rgb("#e8d9a0") * 0.5)
    head = p.mask(face)
    p.solid(head, skin, 0.46, 17, (-10, -7))
    s = lambda *a, **k: p.mask(*a, **k)
    warm = tone(skin, 0.86, 1.35) * np.array([1.08, 0.88, 0.86])
    for side in (-1, 1):
        p.paint(s(("oval", X + side * W * 0.55, Y + 26, 17, 13), blur=9), warm, 0.42 if woman else 0.28, head)
    p.shade(s(("oval", X - 12, Y - 48, 30, 17), blur=12), 1.13, head)  # light on the forehead
    p.shade(
        s([(X + W * 0.35, Y + 12), (X + W * 0.95, Y + 2), (X + W * 0.86, Y + 56), (X + W * 0.42, Y + 46)], blur=9), 0.80, head
    )  # cheek away from the lamp
    p.shade(s(("oval", X, Y + down * 0.72, 15, 5), blur=5), 0.80, head)  # below the lip
    p.shade(s(("oval", X - 2, Y + down * 0.90, 13, 7), blur=6), 1.10, head)

    # ----- eyes
    ex, ey = W * 0.435, Y - 3 + r.uniform(-1.5, 1.5)
    ew, eh = (12.4 if woman else 11.6) + r.uniform(-0.8, 0.8), (6.8 if woman else 5.9) * spec["eye"] * (1 - old * 0.12)
    tilt = r.uniform(-1.2, 0.8)
    iris = rgb(spec["iris"])
    for side in (-1, 1):
        cx = X + side * ex
        q = lambda a, b: (cx + side * a, ey + b)
        p.shade(s(("oval", cx, ey - 4, 17, 11), blur=6), 0.74 if not woman else 0.80, head)
        if closed:
            p.paint(s(("oval", cx, ey - 0.5, ew + 1, eh + 1), blur=1.2), tone(skin, 0.93), 0.9, head)
            p.paint(s(("line", [q(-ew, 1.5), q(-2, 5.0), q(ew * 0.6, 4.0), q(ew + 1, tilt + 0.5)], 2.6)), tone(brow, 0.6), 0.9)
        else:
            shape = [
                q(-ew, 1.4),
                q(-ew * 0.45, -eh * 0.86),
                q(ew * 0.25, -eh),
                q(ew * 0.78, -eh * 0.55),
                q(ew + 0.6, tilt),
                q(ew * 0.5, eh * 0.62),
                q(-ew * 0.35, eh * 0.70),
            ]
            white = s(shape)
            p.paint(white, "#ece7e1")
            p.shade(s(("oval", cx, ey - eh, ew + 3, eh * 0.95), blur=2), 0.62, white)
            ir = 6.3
            gx = cx - 0.8
            p.paint(s(("oval", gx, ey - 0.6, ir, ir)), tone(iris, 0.55), 1, white)
            p.paint(s(("oval", gx, ey - 0.2, ir - 1.3, ir - 1.3), blur=0.8), tone(iris, 1.15), 0.95, white)
            p.paint(s(("oval", gx, ey - 0.6, 2.9, 2.9)), "#080607", 1, white)
            p.paint(s(("oval", gx - 2.2, ey - 3.0, 1.7, 1.5), blur=0.25), "#ffffff", 0.95, white)
            p.paint(s(("oval", gx + 2.4, ey + 2.2, 1.6, 1.1), blur=0.6), "#ffffff", 0.30, white)
            p.paint(
                s(
                    (
                        "line",
                        [
                            q(-ew - 0.5, 1.8),
                            q(-ew * 0.45, -eh * 0.88),
                            q(ew * 0.25, -eh - 0.2),
                            q(ew * 0.8, -eh * 0.55),
                            q(ew + (3.2 if woman else 1.2), tilt - (1.8 if woman else 0)),
                        ],
                        3.0 if woman else 2.0,
                    )
                ),
                tone(brow, 0.42),
                0.95,
            )
            p.paint(s(("line", [q(-ew * 0.5, eh * 0.75), q(ew * 0.4, eh * 0.70), q(ew, tilt + 0.6)], 1.2), blur=0.4), tone(skin, 0.45), 0.6)
        p.paint(
            s(("line", [q(-ew * 0.85, -eh - 1.6), q(0, -eh - 4.6), q(ew * 0.95, -eh - 1.2)], 1.6), blur=0.7),
            tone(skin, 0.52),
            0.55 * spec["lid"],
            head,
        )
        if old > 0.25:
            p.paint(s(("line", [q(-ew * 0.8, eh + 4), q(0, eh + 7.0), q(ew * 0.8, eh + 4)], 1.8), blur=1.3), tone(skin, 0.6), 0.45 * old, head)
        if old > 0.4:
            for k in (-1, 0.6):
                p.paint(s(("line", [q(ew + 5, k * 2), q(ew + 11, k * 5 - 0.5)], 1.0), blur=0.6), tone(skin, 0.6), 0.5 * old, head)
        by = ey - (21 if woman else 18.5) - r.uniform(0, 1.0)
        th = 3.0 if woman else 5.6
        arch = 5.5 if woman else 3.0
        m = s(
            (
                "taper",
                [(cx - side * 13, by + 0.9), (cx - side * 3, by - arch * 0.55), (cx + side * 6, by - arch * 0.8), (cx + side * 16.5, by + 2.9)],
                th,
                th * 0.35,
            ),
            blur=0.8,
        )
        p.paint(m, brow, 0.90, head)

    # ----- nose and mouth
    ny = Y + 28 + r.uniform(-2, 2)
    nose = (9.6 if woman else 11.4) + spec["nose"]
    p.shade(s([(X + 3, Y - 8), (X + 7, Y + 6), (X + nose + 1, ny - 3), (X + nose - 1, ny + 4), (X + 3, ny + 2)], blur=3), 0.72, head)
    p.shade(s(("line", [(X - 2.5, Y - 12), (X - 2, Y + 8), (X - 2, ny - 7)], 5), blur=2.6), 1.17, head)
    p.shade(s(("oval", X - 2.5, ny - 3.5, 5, 4), blur=2), 1.17, head)
    for side in (-1, 1):
        p.paint(s(("oval", X + side * nose * 0.52, ny + 3.4, 3.1, 1.7), blur=0.7), tone(skin, 0.30), 0.85, head)
        p.paint(
            s(("line", [(X + side * (nose - 1.5), ny - 5), (X + side * (nose + 0.6), ny + 0.5), (X + side * (nose - 2.2), ny + 4)], 1.5), blur=0.8),
            tone(skin, 0.52),
            0.65,
            head,
        )
        p.paint(
            s(("line", [(X + side * (nose + 4), ny - 1), (X + side * (nose + 11), ny + 9), (X + side * (nose + 13), ny + 20)], 2.0), blur=1.6),
            tone(skin, 0.60),
            0.18 + 0.50 * old,
            head,
        )
    p.shade(s(("oval", X, ny + 9, 8, 4), blur=3), 0.84, head)
    my = Y + down * 0.575 + 1.5
    mw = (17.5 if woman else 20) + r.uniform(-1.5, 1.5)
    smile = r.uniform(-0.8, 2.0) - old
    lips = rgb(spec["lips"]) if woman else skin * 0.80 * 0.62 + rgb("#8f4a45") * 0.38
    o = mouth * 8.5
    full = (1.18 if woman else 0.92) + dark * 0.35
    beard(p, spec, r, X, Y, W, up, down, jaw, hair, head, ny, my, mw, at)
    upper = [
        (X - mw, my - smile),
        (X - mw * 0.45, my - 4.2 * full),
        (X - 3.6, my - 5.4 * full),
        (X, my - 4.2 * full),
        (X + 3.6, my - 5.4 * full),
        (X + mw * 0.45, my - 4.2 * full),
        (X + mw, my - smile),
        (X + mw * 0.5, my + 0.6),
        (X, my + 1),
        (X - mw * 0.5, my + 0.6),
    ]
    lower = [
        (X - mw, my - smile),
        (X - mw * 0.5, my + o + 0.2),
        (X, my + o + 0.8),
        (X + mw * 0.5, my + o + 0.2),
        (X + mw, my - smile),
        (X + mw * 0.55, my + o + 6.0 * full),
        (X, my + o + 8.0 * full),
        (X - mw * 0.55, my + o + 6.0 * full),
    ]
    if mouth:
        gap = s(
            [
                (X - mw * 0.92, my - smile),
                (X, my - 1.5),
                (X + mw * 0.92, my - smile),
                (X + mw * 0.5, my + o + 1.6),
                (X, my + o + 2.4),
                (X - mw * 0.5, my + o + 1.6),
            ]
        )
        p.paint(gap, "#2a0f10")
        p.paint(s(("oval", X, my + o + 3.5, mw * 0.55, 4.4), blur=1), "#8c4544", 0.9, gap)
        p.paint(
            s([(X - mw * 0.62, my - 2), (X + mw * 0.62, my - 2), (X + mw * 0.52, my + 3.4), (X, my + 4.2), (X - mw * 0.52, my + 3.4)], blur=0.4),
            "#ebe5dc",
            1,
            gap,
        )
    p.paint(s(upper, blur=0.5), tone(lips, 0.86))
    p.paint(s(lower, blur=0.5), lips)
    p.shade(s(("oval", X - 3, my + o + 3.6 * full, mw * 0.36, 1.9), blur=1.6), 1.30, head)
    if not mouth:
        p.paint(
            s(
                (
                    "line",
                    [(X - mw - 0.5, my - smile), (X - mw * 0.4, my + 0.9), (X, my + 0.4), (X + mw * 0.4, my + 0.9), (X + mw + 0.5, my - smile)],
                    1.5,
                ),
                blur=0.45,
            ),
            tone(lips, 0.32),
            0.9,
        )
    if old > 0.45:
        for k in range(3):
            p.paint(
                s(("line", [(X - 27 + k * 2, Y - 47 - k * 7.5), (X, Y - 49.5 - k * 7.5), (X + 27 - k * 2, Y - 47 - k * 7.5)], 1.3), blur=0.9),
                tone(skin, 0.62),
                0.42 * old,
                head,
            )
    front_hair(p, spec, r, X, Y, W, up, down, hair, color, accent, head, face, at, flow_side, woman)
    if spec["glasses"]:
        frame = rgb(r.choice(("#1d1815", "#1d1815", "#3b2618", "#4a4f57")))
        for side in (-1, 1):
            cx = X + side * ex
            box = [
                (cx - 17, ey - 9.5),
                (cx - 9, ey - 12.5),
                (cx + 9, ey - 12.5),
                (cx + 17, ey - 9.5),
                (cx + 16.5, ey + 6),
                (cx + 8, ey + 12.5),
                (cx - 8, ey + 12.5),
                (cx - 16.5, ey + 6),
            ]
            a = s(box)
            inner = s([(cx + (x - cx) * 0.85, ey + (y - ey) * 0.81) for x, y in box])
            p.paint(inner, "#dfeaf5", 0.05)
            p.paint(s([(cx - 12, ey + 7), (cx - 3, ey - 11), (cx + 3, ey - 11), (cx - 6, ey + 9)], blur=1), "#ffffff", 0.12, inner)
            p.paint(np.clip(a - inner, 0, 1), frame)
            p.paint(s(("line", [(cx + side * 16.5, ey - 6), (X + side * W * 1.0, ey - 4)], 2.4)), frame)
        p.paint(s(("line", [(X - ex + 16.5, ey - 4), (X, ey - 7), (X + ex - 16.5, ey - 4)], 2.4)), frame)
    out = np.dstack([np.clip(p.rgb, 0, 1), np.clip(p.a, 0, 1)])
    # only the part that matters: the head fills the picture
    return Image.fromarray((out * 255).round().astype(np.uint8), "RGBA").crop((39 * S, 24 * S, 345 * S, 330 * S)).resize((SIZE, SIZE), Image.LANCZOS)


def beard(p, spec, r, X, Y, W, up, down, jaw, hair, head, ny, my, mw, at):
    kind = spec["beard"]
    if kind == "none":
        return
    c = tone(hair, 0.92)
    s = p.mask
    if kind in ("stubble", "full", "short"):
        area = (
            s(
                [
                    at(-0.99, 0.02),
                    at(-0.90, 0.30),
                    at(-0.62, 0.42),
                    at(-0.40, 0.40),
                    at(0, 0.36),
                    at(0.40, 0.40),
                    at(0.62, 0.42),
                    at(0.90, 0.30),
                    at(0.99, 0.02),
                    at(1.06, 0.5),
                    at(0.9, 1.0),
                    at(0, 1.2),
                    at(-0.9, 1.0),
                    at(-1.06, 0.5),
                ],
                blur=2.4 if kind != "stubble" else 5,
            )
            * head
        )
        hole = s(("oval", X, my + 2, mw * 1.10, 9.5), blur=2.5)
        area = area * (1 - hole * 0.92)
        grain = (
            np.asarray(
                Image.fromarray((np.random.default_rng(spec["face"]).random((N // 2, N // 2)) * 255).astype(np.uint8)).resize((N, N), Image.BILINEAR),
                np.float32,
            )
            / 255
        )
        p.paint(area * (0.62 + 0.38 * grain) if kind != "stubble" else area * grain, c, {"stubble": 0.36, "short": 0.72, "full": 0.96}[kind], head)
        if kind == "full":
            low = s(
                [
                    at(-0.92, 0.42),
                    at(-0.5, 0.62),
                    at(0, 0.80),
                    at(0.5, 0.62),
                    at(0.92, 0.42),
                    at(0.86, 0.92),
                    at(0.4, 1.24),
                    at(0, 1.32),
                    at(-0.4, 1.24),
                    at(-0.86, 0.92),
                ],
                blur=1.5,
            )
            low = low * (1 - hole)
            p.solid(low, c, 0.35, 9)
            hair_strands(p, low, c, r, lambda x, y: np.pi / 2 + (x - X) * 0.006, 160)
    if kind in ("moustache", "goatee", "full", "short"):
        m = s(
            [
                (X, my - 9.5),
                (X + 9, my - 11),
                (X + mw * 0.95, my - 4.5),
                (X + mw * 1.16, my + 1.5),
                (X + mw * 0.6, my - 3.0),
                (X, my - 4.2),
                (X - mw * 0.6, my - 3.0),
                (X - mw * 1.16, my + 1.5),
                (X - mw * 0.95, my - 4.5),
                (X - 9, my - 11),
            ],
            blur=0.9,
        )
        p.paint(m, c, 0.95)
        hair_strands(p, m, c, r, lambda x, y: np.pi / 2 - (X - x) * 0.05, 40)
    if kind == "goatee":
        g = s(("oval", X, my + 21, 13, 11), blur=2)
        p.paint(g, c, 0.9)
        hair_strands(p, g, c, r, lambda x, y: np.pi / 2, 40)


def front_hair(p, spec, r, X, Y, W, up, down, hair, color, accent, head, face, at, flow_side, woman):
    style = spec["style"]
    s = p.mask
    part = -0.35 if r.random() < 0.6 else 0.30

    def cap(points, strands=260, flow=None, blur=0.8, depth=0.42):
        m = s(points, blur=blur)
        p.shade(s([(x + 2, y + 6) for x, y in points], blur=4), 0.70, head * (1 - m))
        p.solid(m, hair, depth, 12)
        hair_strands(p, m, hair, r, flow or (lambda x, y: np.pi / 2 + (x - (X + part * W)) * 0.016), strands)
        return m

    sweep = lambda x, y: (0.15 if x > X + part * W else np.pi - 0.15) + (y - (Y - up)) * (0.010 if x > X + part * W else -0.010)
    if style == "short":
        cap(
            [
                at(-1.05, 0.02),
                at(-1.10, -0.42),
                at(-0.92, -0.92),
                at(-0.35, -1.14),
                at(0.40, -1.14),
                at(0.94, -0.92),
                at(1.10, -0.42),
                at(1.05, 0.02),
                at(0.95, -0.22),
                at(0.90, -0.52),
                at(0.42, -0.72),
                at(part, -0.76),
                at(-0.62, -0.62),
                at(-0.90, -0.48),
                at(-0.95, -0.22),
            ],
            flow=sweep,
        )
    elif style == "slick":
        cap(
            [
                at(-1.03, 0.0),
                at(-1.05, -0.45),
                at(-0.86, -0.95),
                at(-0.3, -1.12),
                at(0.3, -1.12),
                at(0.86, -0.95),
                at(1.05, -0.45),
                at(1.03, 0.0),
                at(0.95, -0.25),
                at(0.84, -0.60),
                at(0.4, -0.82),
                at(0, -0.78),
                at(-0.4, -0.82),
                at(-0.84, -0.60),
                at(-0.95, -0.25),
            ],
            flow=lambda x, y: -np.pi / 2 + (x - X) * 0.012,
        )
    elif style == "receding":
        cap(
            [
                at(-1.05, 0.05),
                at(-1.09, -0.40),
                at(-0.90, -0.88),
                at(-0.4, -1.07),
                at(0.4, -1.07),
                at(0.90, -0.88),
                at(1.09, -0.40),
                at(1.05, 0.05),
                at(0.96, -0.20),
                at(0.90, -0.55),
                at(0.66, -0.93),
                at(0.22, -0.82),
                at(-0.22, -0.82),
                at(-0.66, -0.93),
                at(-0.90, -0.55),
                at(-0.96, -0.20),
            ],
            200,
            lambda x, y: -np.pi / 2 + (x - X) * 0.015,
        )
    elif style == "bald":
        for a in (-1, 1):
            m = s([at(a * 1.06, 0.06), at(a * 1.10, -0.28), at(a * 0.97, -0.62), at(a * 0.90, -0.42), at(a * 0.95, -0.10)], blur=1.8)
            p.paint(m, hair, 0.85)
            hair_strands(p, m, hair, r, lambda x, y: np.pi / 2, 40)
        p.shade(s(("oval", X - 17, Y - up * 0.80, 17, 9), blur=6), 1.28, head)
    elif style in ("buzz", "crew"):
        t = 1.045 if style == "buzz" else 1.10
        m = s(
            [
                at(-1.03, -0.02),
                at(-1.06, -0.45),
                at(-0.86, -0.92),
                at(-0.35, -t),
                at(0.35, -t),
                at(0.86, -0.92),
                at(1.06, -0.45),
                at(1.03, -0.02),
                at(0.94, -0.30),
                at(0.86, -0.60),
                at(0.45, -0.76),
                at(0, -0.79),
                at(-0.45, -0.76),
                at(-0.86, -0.60),
                at(-0.94, -0.30),
            ],
            blur=1.6,
        )
        p.solid(m, hair, 0.38, 12)
        hair_strands(p, m, hair, r, lambda x, y: r.uniform(0, 6.3), 420, 1.5)
    elif style in ("curly", "afro"):
        k = 1.0 if style == "curly" else 1.14
        base = [
            at(-1.08 * k, 0.0),
            at(-1.16 * k, -0.45),
            at(-0.95 * k, -0.98),
            at(-0.38, -1.20 * k),
            at(0.38, -1.20 * k),
            at(0.95 * k, -0.98),
            at(1.16 * k, -0.45),
            at(1.08 * k, 0.0),
            at(0.94, -0.28),
            at(0.84, -0.58),
            at(0.40, -0.74),
            at(0, -0.77),
            at(-0.40, -0.74),
            at(-0.84, -0.58),
            at(-0.94, -0.28),
        ]
        m = s(base, blur=1)
        p.solid(m, hair, 0.42, 12)
        for _ in range(230):
            x, y = r.uniform(X - W * 1.2, X + W * 1.2), r.uniform(Y - up * 1.4, Y)
            c = r.uniform(2.4, 5)
            a = r.uniform(0, 6.3)
            p.shade(s(("line", [(x + c * np.cos(a + q), y + c * np.sin(a + q)) for q in (0, 1.4, 2.8, 4.0)], 1.3)), r.choice((1.35, 0.70)), m)
    elif style in ("long", "wavy", "bob", "braids"):
        cap(
            [
                at(-1.16, 0.50),
                at(-1.22, -0.30),
                at(-0.98, -0.92),
                at(-0.36, -1.16),
                at(0.40, -1.16),
                at(0.98, -0.92),
                at(1.22, -0.30),
                at(1.16, 0.50),
                at(0.98, 0.10),
                at(0.90, -0.40),
                at(0.40, -0.74),
                at(part, -0.92),
                at(-0.60, -0.70),
                at(-0.92, -0.34),
                at(-0.98, 0.10),
            ],
            340,
            lambda x, y: np.pi / 2 + np.clip((x - (X + part * W)) * -0.012, -0.8, 0.8) * (1 if y < Y - 20 else 0.1),
        )
        if style == "braids":
            for a in np.linspace(-1.24, 1.24, 14):
                if abs(a) < 0.95:
                    continue
                for k in range(16):
                    x, y = at(a, -0.2 + k * 0.115)
                    p.shade(s(("oval", x, y, 3.2, 3.6), blur=0.5), 1.30 if k % 2 else 0.72, np.clip(p.a, 0, 1) * (1 - head))
    elif style in ("bun", "tied"):
        cap(
            [
                at(-1.04, 0.0),
                at(-1.08, -0.45),
                at(-0.90, -0.95),
                at(-0.34, -1.12),
                at(0.34, -1.12),
                at(0.90, -0.95),
                at(1.08, -0.45),
                at(1.04, 0.0),
                at(0.93, -0.30),
                at(0.80, -0.62),
                at(0.40, -0.82),
                at(0, -0.86),
                at(-0.40, -0.82),
                at(-0.80, -0.62),
                at(-0.93, -0.30),
            ],
            flow=lambda x, y: -np.pi / 2 + (x - X) * 0.02,
        )
    elif style == "pixie":
        cap(
            [
                at(-1.06, 0.12),
                at(-1.14, -0.42),
                at(-0.94, -0.94),
                at(-0.35, -1.17),
                at(0.40, -1.17),
                at(0.96, -0.94),
                at(1.14, -0.42),
                at(1.06, 0.12),
                at(0.95, -0.15),
                at(0.88, -0.38),
                at(0.55, -0.50),
                at(0.10, -0.60),
                at(-0.45, -0.80),
                at(-0.84, -0.60),
                at(-0.95, -0.15),
            ],
            flow=lambda x, y: 0.5 + (y - Y) * 0.004,
        )
    elif style == "scarf":
        cloth = tone(color, 1.0, 0.85)
        m = s(
            [
                at(-1.20, 0.4),
                at(-1.26, -0.4),
                at(-0.98, -1.04),
                at(-0.3, -1.24),
                at(0.3, -1.24),
                at(0.98, -1.04),
                at(1.26, -0.4),
                at(1.20, 0.4),
                at(1.10, 1.0),
                at(0.62, 1.42),
                at(-0.62, 1.42),
                at(-1.10, 1.0),
            ]
        )
        hole = s(
            [
                at(0, -0.80),
                at(0.55, -0.70),
                at(0.88, -0.32),
                at(0.92, 0.20),
                at(0.78, 0.66),
                at(0.40, 0.97),
                at(0, 1.04),
                at(-0.40, 0.97),
                at(-0.78, 0.66),
                at(-0.92, 0.20),
                at(-0.88, -0.32),
                at(-0.55, -0.70),
            ],
            blur=0.7,
        )
        m = m * (1 - hole)
        p.solid(m, cloth, 0.42, 12)
        for k in range(9):
            a = r.uniform(-1, 1)
            p.shade(
                s(("line", [at(a * 1.2, -0.9 + abs(a) * 0.4), at(a * 1.32, 0.1), at(a * 1.0, 0.9), at(a * 0.3, 1.32)], 2.5), blur=2),
                r.choice((0.74, 1.2)),
                m,
            )
        p.shade(
            s(
                [
                    at(0, -0.72),
                    at(0.5, -0.62),
                    at(0.8, -0.3),
                    at(0.84, 0.2),
                    at(0.94, 0.2),
                    at(0.9, -0.4),
                    at(0.5, -0.8),
                    at(0, -0.86),
                    at(-0.5, -0.8),
                    at(-0.9, -0.4),
                    at(-0.94, 0.2),
                    at(-0.84, 0.2),
                    at(-0.8, -0.3),
                    at(-0.5, -0.62),
                ],
                blur=3,
            ),
            0.70,
            head * (1 - m),
        )
    elif style == "ghutra":
        cloth = rgb("#f1efea")
        m = s(
            [
                at(-1.20, 1.55),
                at(-1.34, 0.4),
                at(-1.16, -0.55),
                at(-0.86, -1.02),
                at(-0.3, -1.17),
                at(0.3, -1.17),
                at(0.86, -1.02),
                at(1.16, -0.55),
                at(1.34, 0.4),
                at(1.20, 1.55),
                at(0.92, 1.1),
                at(0.98, 0.3),
                at(0.90, -0.40),
                at(0.50, -0.70),
                at(0, -0.76),
                at(-0.50, -0.70),
                at(-0.90, -0.40),
                at(-0.98, 0.3),
                at(-0.92, 1.1),
            ]
        )
        p.shade(
            s([at(-0.95, 0.2), at(-0.86, -0.42), at(0, -0.70), at(0.86, -0.42), at(0.95, 0.2), at(0.8, -0.2), at(0, -0.5), at(-0.8, -0.2)], blur=4),
            0.72,
            head,
        )
        p.solid(m, cloth, 0.36, 11)
        if spec["face"] % 2:
            yy, xx = np.mgrid[0:N, 0:N]
            p.paint(m * (((xx + yy) // (3 * S) % 2 == 0) & ((xx - yy) // (3 * S) % 2 == 0)), "#a3202a", 0.62, m)
        for k in range(10):
            a = r.choice((-1, 1)) * r.uniform(0.95, 1.3)
            p.shade(s(("line", [at(a, -0.3), at(a * 1.03, 0.5), at(a * 0.95, 1.4)], 2), blur=1.6), r.choice((0.78, 1.10)), m)
        for k, y in enumerate((-0.86, -0.78)):
            p.solid(
                s(("line", [at(-0.99, y + 0.18), at(-0.5, y - 0.04), at(0, y - 0.09), at(0.5, y - 0.04), at(0.99, y + 0.18)], 5.4)), "#17130f", 0.5, 4
            )
    elif style == "turban":
        cloth = tone(color, 1.05, 0.7)
        m = s(
            [
                at(-1.10, -0.18),
                at(-1.34, -0.62),
                at(-1.12, -1.22),
                at(-0.4, -1.52),
                at(0.4, -1.52),
                at(1.12, -1.22),
                at(1.34, -0.62),
                at(1.10, -0.18),
                at(0.86, -0.42),
                at(0.35, -0.70),
                at(0, -0.80),
                at(-0.35, -0.70),
                at(-0.86, -0.42),
            ]
        )
        p.shade(s(("oval", X, Y - up * 0.52, W * 0.9, 9), blur=5), 0.74, head * (1 - m))
        p.solid(m, cloth, 0.42, 12)
        for k in range(7):
            y = -0.55 - k * 0.14
            p.shade(s(("line", [at(-1.25, y + 0.05), at(-0.3, y - 0.36 + k * 0.03), at(0.45, y - 0.24), at(1.25, y + 0.22)], 2.0), blur=1.2), 0.66, m)
    elif style == "headwrap":
        cloth = tone(color, 1.05)
        m = s(
            [
                at(-1.08, -0.12),
                at(-1.20, -0.60),
                at(-1.02, -1.10),
                at(-0.62, -1.58),
                at(0.05, -1.72),
                at(0.80, -1.50),
                at(1.16, -1.05),
                at(1.20, -0.58),
                at(1.08, -0.12),
                at(0.90, -0.46),
                at(0.45, -0.72),
                at(0, -0.78),
                at(-0.45, -0.72),
                at(-0.90, -0.46),
            ]
        )
        p.shade(s(("oval", X, Y - up * 0.56, W * 0.9, 8), blur=5), 0.76, head * (1 - m))
        p.solid(m, cloth, 0.42, 13)
        for k in range(8):
            a = -1 + k * 0.28
            p.paint(
                s(("line", [at(a - 0.2, -0.5 - 0.25 * (1 - a * a)), at(a + 0.15, -1.1), at(a * 0.5 + 0.35, -1.6)], 3.2), blur=0.6), accent, 0.62, m
            )
            p.shade(s(("line", [at(a, -0.5 - 0.25 * (1 - a * a)), at(a + 0.32, -1.1), at(a * 0.5 + 0.5, -1.6)], 1.8), blur=1.2), 0.66, m)
        k = s(("oval", X + W * 0.62, Y - up * 1.28, 19, 15))
        p.solid(k, cloth, 0.45, 7)
    elif style == "kufi":
        m0 = s([at(-1.04, 0.0), at(-1.05, -0.5), at(1.05, -0.5), at(1.04, 0.0), at(0.94, -0.3), at(-0.94, -0.3)], blur=1.5) * (1 - head * 0.75)
        p.paint(m0, hair, 0.8)
        cloth = tone(accent if accent.mean() < 0.9 else color, 0.95)
        m = s(
            [
                at(-1.05, -0.48),
                at(-1.02, -1.02),
                at(-0.6, -1.27),
                at(0, -1.32),
                at(0.6, -1.27),
                at(1.02, -1.02),
                at(1.05, -0.48),
                at(0.5, -0.66),
                at(0, -0.72),
                at(-0.5, -0.66),
            ]
        )
        p.shade(s(("oval", X, Y - up * 0.56, W * 0.85, 7), blur=5), 0.78, head * (1 - m))
        p.solid(m, cloth, 0.42, 10)
        for k in range(15):
            a = -0.98 + k * 0.14
            y = -0.62 - 0.08 * (1 - a * a)
            p.paint(s([at(a - 0.05, y - 0.10), at(a, y - 0.19), at(a + 0.05, y - 0.10), at(a, y - 0.02)], smooth=False), rgb("#e9d9a3"), 0.85, m)
    if spec["cap"]:
        m0 = s(
            [at(-1.04, 0.05), at(-1.06, -0.45), at(-0.95, -0.40), at(-0.95, 0.0)],
            [at(1.04, 0.05), at(1.06, -0.45), at(0.95, -0.40), at(0.95, 0.0)],
            blur=1.5,
        )
        p.paint(m0, hair, 0.85)
        cloth = tone(spec["coat"], 1.0)
        if spec["cap"] == "peaked":
            crown = s(
                [at(-1.12, -0.62), at(-1.42, -1.10), at(-1.1, -1.42), at(0, -1.62), at(1.1, -1.42), at(1.42, -1.10), at(1.12, -0.62), at(0, -0.80)]
            )
            p.solid(crown, cloth, 0.42, 12)
            band_ = s([at(-1.12, -0.50), at(-1.13, -0.78), at(0, -0.98), at(1.13, -0.78), at(1.12, -0.50), at(0, -0.68)])
            p.solid(band_, tone(color, 0.85), 0.4, 8)
            peak = s([at(-1.0, -0.52), at(0, -0.72), at(1.0, -0.52), at(0.66, -0.30), at(0, -0.24), at(-0.66, -0.30)])
            p.shade(s(("oval", X, Y - up * 0.22, W * 0.8, 9), blur=5), 0.60, head * (1 - peak))
            p.solid(peak, "#15140f", 0.55, 6)
            p.shade(s(("line", [at(-0.6, -0.40), at(0, -0.36), at(0.4, -0.40)], 2.5), blur=1.6), 2.6, peak)
            p.solid(s(("oval", X, Y - up * 1.04, 8.5, 9.5)), "#d9b65a", 0.5, 4)
            p.paint(s(("oval", X, Y - up * 1.04, 4.4, 5)), color)
        else:
            m = s(
                [
                    at(-1.12, -0.45),
                    at(-1.18, -0.85),
                    at(-0.8, -1.24),
                    at(0.1, -1.36),
                    at(1.05, -1.16),
                    at(1.44, -0.70),
                    at(1.30, -0.36),
                    at(1.04, -0.42),
                    at(0.5, -0.66),
                    at(-0.5, -0.66),
                ]
            )
            p.shade(s(("oval", X, Y - up * 0.50, W * 0.85, 8), blur=5), 0.74, head * (1 - m))
            p.solid(m, tone(color, 0.8, 0.8), 0.45, 12)
            p.solid(s(("oval", X - W * 0.45, Y - up * 0.90, 8, 8)), "#d9b65a", 0.5, 4)
    if spec["flower"]:
        x, y = at(-0.98, -0.42)
        for k in range(5):
            a = k * 1.2566
            p.solid(s(("oval", x + 7 * np.cos(a), y + 7 * np.sin(a), 6.6, 6.6)), "#f6f1ec" if spec["face"] % 2 else "#e2566a", 0.28, 4)
        p.paint(s(("oval", x, y, 3.8, 3.8)), "#eebc3c")


def clothes(p, spec, r, X, top, nw, sw, body, color, accent, skin, woman):
    s = p.mask
    dress = spec["dress"]
    coat = rgb(spec["coat"])
    m = s(body)
    fold = lambda pts, f, w=5: p.shade(s(("line", pts, w), blur=4), f, m)

    def pin(x, y):
        p.solid(s(("oval", x, y, 4.2, 4.2)), color, 0.3, 3)
        p.paint(s(("oval", x, y, 1.8, 1.8)), accent)

    if dress in ("suit", "sash", "blazer", "chain"):
        p.solid(m, coat, 0.46, 15)
        v = 80 if not woman else 70
        shirt = (
            s(
                [
                    (X - nw - 3, top - 7),
                    (X - nw * 0.4, top + 40),
                    (X, top + v),
                    (X + nw * 0.4, top + 40),
                    (X + nw + 3, top - 7),
                    (X + 13, top + 24),
                    (X, top + 30),
                    (X - 13, top + 24),
                ],
                smooth=False,
            )
            if not woman
            else s([(X - nw - 2, top - 2), (X, top + v), (X + nw + 2, top - 2), (X + 14, top + 26), (X - 14, top + 26)], smooth=False)
        )
        p.solid(shirt, spec["shirt"], 0.22, 8)
        if not woman:
            tie = rgb(spec["tie"])
            knot = s([(X - 8, top + 20), (X + 8, top + 20), (X + 5.5, top + 33), (X - 5.5, top + 33)], smooth=False)
            blade = s([(X - 5, top + 33), (X + 5, top + 33), (X + 13, 392), (X - 13, 392)], smooth=False)
            for side in (-1, 1):
                c = s(
                    [(X + side * (nw + 3), top - 8), (X + side * 3, top + 21), (X + side * 17, top + 38), (X + side * (nw + 9), top + 8)],
                    smooth=False,
                )
                p.shade(np.roll(c, 3 * S, 0), 0.75, shirt)
                p.solid(c, tone(spec["shirt"], 1.03), 0.16, 6)
            p.shade(np.roll(blade, 2 * S, 1), 0.72, shirt)
            p.solid(blade, tie, 0.35, 6)
            p.solid(knot, tone(tie, 0.92), 0.4, 4)
            if spec["face"] % 3 == 0:
                for k in range(9):
                    y = top + 36 + k * 12
                    p.paint(s([(X - 16, y + 10), (X + 16, y), (X + 16, y + 3.4), (X - 16, y + 13.4)], smooth=False), tone(tie, 1.5), 0.7, blade)
        for side in (-1, 1):
            l = s(
                [
                    (X + side * (nw + 5), top - 9),
                    (X + side * (nw + 23), top + 15),
                    (X + side * (nw + 31), top + 46),
                    (X + side * (nw + 16), top + 52),
                    (X + side * (nw + 20), top + 62),
                    (X + side * 3, top + v + 26),
                    (X + side, top + v),
                ],
                smooth=False,
            )
            p.shade(np.roll(l, 3 * S, 0) if side < 0 else np.roll(np.roll(l, 3 * S, 0), 2 * S, 1), 0.70, m * (1 - shirt))
            p.solid(l, tone(coat, 1.12), 0.36, 9)
        if woman and spec["face"] % 2 == 0:
            for k in range(15):
                a = np.pi * (0.10 + 0.80 * k / 14)
                p.solid(s(("oval", X + np.cos(a) * (nw - 2), top + 6 + np.sin(a) * 20, 2.9, 2.9)), "#f4efe6", 0.45, 2)
        fold([(X - sw * 0.75, top + 40), (X - sw * 0.62, top + 92), (X - sw * 0.7, 390)], 0.72)
        fold([(X + sw * 0.72, top + 40), (X + sw * 0.60, top + 92), (X + sw * 0.68, 390)], 0.66)
        if dress != "chain":
            pin(X - nw - 24, top + 34)
        if dress == "sash":
            b = s([(X + sw * 0.52, top + 8), (X + sw * 0.72, top + 18), (X - sw * 0.30, 396), (X - sw * 0.62, 396)], smooth=False)
            p.solid(b, color, 0.34, 8)
            c = s([(X + sw * 0.59, top + 11), (X + sw * 0.65, top + 15), (X - sw * 0.41, 396), (X - sw * 0.51, 396)], smooth=False)
            p.paint(c, accent)
        if dress == "chain":
            for k in range(19):
                a = np.pi * k / 18
                p.solid(s(("oval", X + np.cos(a) * (sw * 0.62), top + 14 + np.sin(a) * 92, 6.2, 5.2)), "#d3b057", 0.55, 3)
    elif dress in ("uniform", "tunic"):
        p.solid(m, coat, 0.46, 15)
        closed_ = dress == "tunic"
        if closed_:
            for side in (-1, 1):
                p.solid(
                    s(
                        [(X + side, top + 22), (X + side * (nw + 4), top - 10), (X + side * (nw + 9), top + 6), (X + side * 5, top + 40)],
                        smooth=False,
                    ),
                    tone(coat, 1.15),
                    0.35,
                    6,
                )
            for k in range(4):
                p.solid(s(("oval", X, top + 52 + k * 24, 3.2, 3.2)), tone(coat, 0.6), 0.5, 2)
            pin(X - 48, top + 44)
        else:
            shirt = s([(X - nw - 3, top - 7), (X, top + 66), (X + nw + 3, top - 7), (X + 12, top + 24), (X - 12, top + 24)], smooth=False)
            p.solid(shirt, "#d9d4c1", 0.25, 8)
            p.solid(s([(X - 7, top + 20), (X + 7, top + 20), (X + 8, top + 70), (X - 8, top + 70)], smooth=False), tone(coat, 0.45), 0.4, 5)
            for side in (-1, 1):
                p.solid(
                    s(
                        [
                            (X + side * (nw + 4), top - 9),
                            (X + side * (nw + 24), top + 16),
                            (X + side * (nw + 22), top + 44),
                            (X + side * 2, top + 78),
                            (X + side, top + 62),
                        ],
                        smooth=False,
                    ),
                    tone(coat, 1.12),
                    0.36,
                    8,
                )
                p.solid(
                    s(
                        [
                            (X + side * (nw + 10), top + 12),
                            (X + side * (nw + 18), top + 20),
                            (X + side * (nw + 13), top + 36),
                            (X + side * (nw + 4), top + 28),
                        ],
                        smooth=False,
                    ),
                    color,
                    0.3,
                    3,
                )
            for side in (-1, 1):
                e = s(
                    [
                        (X + side * sw * 0.52, top + 6),
                        (X + side * sw * 0.90, top + 26),
                        (X + side * sw * 0.96, top + 40),
                        (X + side * sw * 0.50, top + 20),
                    ],
                    smooth=False,
                )
                p.solid(e, tone(color, 0.8), 0.35, 5)
                for q in (0.60, 0.72, 0.84):
                    p.solid(s(("oval", X + side * sw * q, top + 14 + (q - 0.52) * 46, 3.2, 3.2)), "#e3c263", 0.5, 2)
            for row in range(3):
                for k in range(4 - (row == 0)):
                    x, y = X + 40 + k * 15, top + 62 + row * 8
                    c = colorsys.hsv_to_rgb(r.random(), 0.65, 0.75)
                    p.paint(s([(x, y), (x + 14, y), (x + 14, y + 7), (x, y + 7)], smooth=False), c)
                    p.paint(s([(x + 5, y), (x + 9, y), (x + 9, y + 7), (x + 5, y + 7)], smooth=False), tone(c, 1.5))
        fold([(X - sw * 0.72, top + 44), (X - sw * 0.62, 390)], 0.72)
        fold([(X + sw * 0.72, top + 44), (X + sw * 0.62, 390)], 0.66)
    elif dress == "thobe":
        p.solid(m, "#efece4", 0.30, 15)
        p.solid(
            s([(X - nw - 4, top - 10), (X + nw + 4, top - 10), (X + nw + 3, top + 10), (X, top + 24), (X - nw - 3, top + 10)]), "#f6f4ee", 0.25, 6
        )
        p.paint(s(("line", [(X, top + 22), (X, 392)], 1.6)), "#c5c0b2", 0.9)
        for side in (-1, 1):
            c = (
                s(
                    [
                        (X + side * (nw + 24), top + 2),
                        (X + side * sw * 0.95, top + 40),
                        (X + side * (sw + 24), 430),
                        (X + side * 34, 430),
                        (X + side * 40, top + 90),
                    ]
                )
                * m
            )
            p.solid(c, coat, 0.45, 12)
            p.paint(s(("line", [(X + side * (nw + 22), top + 2), (X + side * 41, top + 88), (X + side * 35, 392)], 6)), "#cfa84e")
            p.paint(s(("line", [(X + side * (nw + 22), top + 2), (X + side * 41, top + 88), (X + side * 35, 392)], 1.4)), "#8a6a26")
    elif dress in ("sherwani", "djellaba", "gho"):
        p.solid(m, coat, 0.42, 15)
        g = rgb("#dcbf73")
        if dress == "gho":
            for k in range(-9, 10):
                p.paint(s(("line", [(X + k * 17, top - 10), (X + k * 19, 392)], 1.6)), color, 0.65, m)
            for k in range(8):
                p.paint(s(("line", [(X - 190, top + k * 17), (X + 190, top + k * 17)], 1.6)), accent, 0.55, m)
            p.solid(
                s([(X - nw - 8, top - 10), (X - nw + 6, top - 12), (X + 12, 330), (X + 40, 400), (X + 4, 400), (X - 20, 330)], smooth=False),
                "#f4f1ea",
                0.3,
                6,
            )
        else:
            c = s([(X - nw - 5, top - 14), (X + nw + 5, top - 14), (X + nw + 6, top + 6), (X, top + 22), (X - nw - 6, top + 6)])
            p.solid(c, tone(coat, 1.12), 0.35, 6)
            p.shade(s(("line", [(X, top + 20), (X, 392)], 2.4), blur=1), 0.55, m)
            for k in range(6):
                p.solid(s(("oval", X + (0 if dress == "sherwani" else 0), top + 34 + k * 19, 3.0, 3.0)), g, 0.5, 2)
            if dress == "djellaba":
                for side in (-1, 1):
                    p.paint(s(("line", [(X + side * 7, top + 18), (X + side * 9, 392)], 2.4)), g, 0.85, m)
                    p.solid(
                        s(
                            [
                                (X + side * (nw + 2), top - 12),
                                (X + side * (nw + 40), top + 16),
                                (X + side * (nw + 26), top + 46),
                                (X + side * (nw + 4), top + 16),
                            ]
                        ),
                        tone(coat, 1.10),
                        0.4,
                        9,
                    )
        fold([(X - sw * 0.7, top + 44), (X - sw * 0.55, 390)], 0.74)
        fold([(X + sw * 0.7, top + 44), (X + sw * 0.55, 390)], 0.68)
    elif dress in ("robe", "print"):
        p.solid(m, tone(color, 0.92) if dress == "print" else coat, 0.40, 15)
        g = accent if dress == "print" else rgb("#e2c878")
        for _ in range(46 if dress == "print" else 0):
            x, y = r.uniform(X - sw - 10, X + sw + 10), r.uniform(top, 390)
            q = r.uniform(4, 9)
            for k in range(6):
                a = k * 1.047
                p.paint(s(("oval", x + q * np.cos(a), y + q * np.sin(a), q * 0.42, q * 0.42)), accent, 0.75, m)
            p.paint(s(("oval", x, y, q * 0.40, q * 0.40)), "#f0dfae", 0.85, m)
        cut = s([(X - nw - 4, top - 4), (X, top + (40 if woman else 34)), (X + nw + 4, top - 4), (X, top + 20)])
        p.solid(cut, skin * 0.95, 0.3, 6)
        for w_, c in ((13, tone(g, 0.7)), (9, g), (3, tone(g, 0.6))):
            p.paint(
                s(("line", [(X - nw - 8, top - 6), (X - 14, top + 34), (X, top + 46), (X + 14, top + 34), (X + nw + 8, top - 6)], w_)), c, 0.95, m
            )
        if dress == "robe":
            for k in range(7):
                p.paint(s(("oval", X, top + 58 + k * 13, 7 - k * 0.5, 5)), g, 0.85)
                p.paint(s(("oval", X, top + 58 + k * 13, 3, 2.2)), coat)
        for k in (-0.8, -0.55, 0.55, 0.8):
            fold([(X + sw * k, top + 26), (X + sw * k * 0.86, top + 90), (X + sw * k * 0.95, 390)], 0.70 if k > 0 else 0.78, 6)
    elif dress in ("sari", "veil"):
        blouse = tone(accent, 0.8)
        p.solid(m, blouse, 0.4, 14)
        cut = s([(X - nw - 4, top - 4), (X, top + 34), (X + nw + 4, top - 4), (X, top + 18)])
        p.solid(cut, skin * 0.95, 0.3, 6)
        d = s(
            [(X - nw - 14, top - 8), (X - sw * 0.9, top + 26), (X - sw - 20, 430), (X + sw * 0.5, 430), (X + 10, top + 92), (X - 20, top + 40)]
        ) * np.maximum(m, 0)
        p.solid(d, color, 0.40, 12)
        p.paint(s(("line", [(X - nw - 12, top - 6), (X - 18, top + 42), (X + 14, top + 92), (X + sw * 0.52, 400)], 7)), "#dfbe67", 1, m)
        for k in range(5):
            fold([(X - 50 - k * 20, top + 8 + k * 5), (X - 38 - k * 14, top + 84), (X - 10 - k * 10, 395)], r.choice((0.70, 1.18)), 4)
    elif dress == "island":
        p.solid(m, tone(color, 0.95), 0.38, 15)
        for _ in range(34):
            x, y, a, q = r.uniform(X - sw - 10, X + sw + 10), r.uniform(top, 392), r.uniform(0, 6.3), r.uniform(12, 22)
            for k in (-0.7, -0.35, 0, 0.35, 0.7):
                p.paint(
                    s(("taper", [(x, y), (x + q * np.cos(a + k), y + q * np.sin(a + k))], 4.2, 0.8)),
                    "#f2efe2" if spec["face"] % 2 else tone(accent, 1.1),
                    0.72,
                    m,
                )
        cut = s([(X - nw - 4, top - 6), (X, top + 46), (X + nw + 4, top - 6), (X, top + 22)], smooth=False)
        p.solid(cut, skin * 0.95, 0.3, 6)
        for side in (-1, 1):
            c = s(
                [(X + side * (nw + 3), top - 9), (X + side * 2, top + 44), (X + side * 26, top + 42), (X + side * (nw + 18), top + 8)], smooth=False
            )
            p.shade(np.roll(c, 3 * S, 0), 0.7, m)
            p.solid(c, tone(color, 1.08), 0.3, 6)


def read(file):
    """face country sex skin hair style dress [key=value ...]"""
    out = {}
    for line in Path(file).read_text(encoding="utf-8").splitlines():
        line = line.split("//")[0].strip()
        if not line:
            continue
        w = line.split()
        face = int(w[0])
        d = {
            "face": face,
            "country": w[1],
            "sex": w[2],
            "skin": int(w[3]),
            "hair": w[4],
            "style": w[5],
            "dress": w[6],
            "age": 52,
            "beard": "none",
            "glasses": False,
            "cap": "",
            "flower": False,
            "coat": "#1f2733",
            "shirt": "#eef0f3",
            "tie": "#8f2430",
            "iris": "#4a2f1d",
            "lips": "#a94d50",
            "eye": 1.0,
            "lid": 1.0,
            "nose": 0.0,
            "wide": 0.0,
            "color": "#2a5caa",
            "accent": "#e8c860",
        }
        for x in w[7:]:
            k, _, v = x.partition("=")
            d[k] = True if v == "" else type(d[k])(float(v)) if isinstance(d[k], (int, float)) and not isinstance(d[k], bool) else v
        out[face] = d
    return out


def job(args):
    spec, folder = args
    for end, mouth, closed in (("", 0, False), ("_open", 1, False), ("_blink", 0, True)):
        portrait(spec, mouth, closed).save(Path(folder, f"leader_{spec['face']:02d}{end}.webp"), quality=88, method=4)
    return spec["face"]


if __name__ == "__main__":
    game = Path(sys.argv[1])
    folder = game / "portraits"
    folder.mkdir(exist_ok=True)
    (folder / ".gdignore").touch()
    specs = read(Path(__file__).with_name("leaders.txt"))
    want = [int(a) for a in sys.argv[2:]] or sorted(specs)
    with ProcessPoolExecutor(10) as pool:
        done = list(pool.map(job, [(specs[f], folder) for f in want]))
    print("portraits:", len(done), "leaders")
