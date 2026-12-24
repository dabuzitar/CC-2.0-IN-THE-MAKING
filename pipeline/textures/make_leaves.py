"""
Puts scanned leaves, twigs and blades of grass together to whole branches: the leaf atlas that trees, bushes and grass wear.

    python -I pipeline/textures/make_leaves.py tools/surfaces game/textures/leaves.webp

4 x 2 tiles:  0 broad leaves  1 broad leaves, lighter  2 needles  3 snowy needles
              4 palm frond    5 shrub                  6 acacia   7 grass
Needles, frond and grass grow from the lower edge of their tile to the upper one, the others in all directions from the middle.
The scans come from ambientCG.com (CC0). To use your own, put a picture with the same tiles at game/custom/textures/leaves.webp.
"""

import math, os, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ambient import fetch

TILE = 512  # pixels of a tile in the finished picture
K = 2  # drawn so many times larger
S = TILE * K


def sprites(root, asset, least=0.002):
    """Every leaf of a scan on its own, standing upright with the stalk down, as numbers 0..1 (colour in linear light, alpha)."""
    fetch(root, asset, ("_Color", "_Opacity"))
    home = os.path.join(root, asset)
    pick = lambda part: next(os.path.join(home, f) for f in os.listdir(home) if part in f)
    rgb = (np.asarray(Image.open(pick("_Color")).convert("RGB"), np.float32) / 255) ** 2.2
    a = np.asarray(Image.open(pick("_Opacity")).convert("L"), np.float32) / 255
    names, n = ndimage.label(a > 0.5)
    out = []
    for i, box in enumerate(ndimage.find_objects(names)):
        own = names[box] == i + 1
        if own.sum() < least * a.size:
            continue
        cut = np.dstack([rgb[box], a[box] * own])
        y, x = np.nonzero(own)
        pts = np.stack([x - x.mean(), y - y.mean()])
        val, vec = np.linalg.eigh(np.cov(pts))
        turn = math.degrees(math.atan2(vec[1, 1], vec[0, 1]))  # long axis
        side = int(max(cut.shape[:2]) * 1.5)
        big = np.zeros((side, side, 4), np.float32)
        oy, ox = (side - cut.shape[0]) // 2, (side - cut.shape[1]) // 2
        big[oy : oy + cut.shape[0], ox : ox + cut.shape[1]] = cut
        big[..., :3] *= big[..., 3:]
        big = np.clip(ndimage.rotate(big, turn - 90, reshape=False, order=1), 0, None)
        m = big[..., 3] > 0.4
        ys, xs = np.nonzero(m)
        big = big[ys.min() : ys.max() + 1, xs.min() : xs.max() + 1]
        # the stalk is the thin end
        w = (big[..., 3] > 0.4).sum(1)
        q = max(1, len(w) // 7)
        if w[:q].mean() < w[-q:].mean():
            big = big[::-1, ::-1]
        out.append(big)
    return out


class Tile:
    """Picture of one branch. Things drawn later lie on top and throw a soft shadow on what is below."""

    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)
        self.rgb = np.zeros((S, S, 3), np.float32)
        self.a = np.zeros((S, S), np.float32)

    def put(self, sprite, x, y, angle, length, light=1.0, slim=1.0, shadow=0.42, tint=(1, 1, 1)):
        """Lays a sprite with its stalk at (x, y). angle 0 points up, positive to the right."""
        h, w = sprite.shape[:2]
        L = max(3, int(length))
        W = max(2, int(length * w / h * slim))
        size = Image.BOX if L < h else Image.BILINEAR
        turned = lambda c: np.asarray(Image.fromarray(sprite[..., c]).resize((W, L), size).rotate(-math.degrees(angle), Image.BILINEAR, expand=True))
        big = np.stack([turned(c) for c in range(4)], -1)
        # turned about its middle, so the stalk lies half a length away from there
        x0 = int(x + math.sin(angle) * L / 2 - big.shape[1] / 2)
        y0 = int(y - math.cos(angle) * L / 2 - big.shape[0] / 2)
        u0, v0 = max(0, -x0), max(0, -y0)
        u1, v1 = min(big.shape[1], S - x0), min(big.shape[0], S - y0)
        if u0 >= u1 or v0 >= v1:
            return
        cut = big[v0:v1, u0:u1]
        at = (slice(y0 + v0, y0 + v1), slice(x0 + u0, x0 + u1))
        al = np.clip(cut[..., 3], 0, 1)
        d = max(1, int(length * 0.05))
        dark = ndimage.uniform_filter(np.roll(al, (d, d), (0, 1)), max(2, d * 2))
        self.rgb[at] *= (1 - shadow * dark)[..., None]
        self.rgb[at] = self.rgb[at] * (1 - al)[..., None] + cut[..., :3] * light * np.array(tint, np.float32)
        self.a[at] = self.a[at] * (1 - al) + al

    def twig(self, pts, width, color=(0.055, 0.038, 0.024)):
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 2))
            for i in range(n):
                t = i / n
                x, y, r = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, max(1, width * (1 - 0.5 * t))
                a, b = slice(max(0, int(y - r)), max(0, int(y + r + 1))), slice(max(0, int(x - r)), max(0, int(x + r + 1)))
                self.rgb[a, b] = color
                self.a[a, b] = 1

    def done(self, target):
        """Brings the average to the wanted colour (sRGB), spreads it under the clear parts and makes the final size."""
        m = self.a > 0.5
        mean = self.rgb[m].mean(0)
        self.rgb *= (np.array(target) ** 2.2 / np.maximum(mean, 1e-4))
        # the rim of a scanned leaf has some of the white paper in it, so rim and surroundings take the colour from further inside
        inside = ndimage.binary_erosion(m, iterations=2)
        far, near = ndimage.distance_transform_edt(~inside, return_indices=True)
        full = np.where(inside[..., None], self.rgb, self.rgb[near[0], near[1]] * 0.9)
        away = np.clip((far - 6) / 30, 0, 1)[..., None]
        full = full * (1 - away) + self.rgb[inside].mean(0) * 0.9 * away
        small = lambda v: v.reshape(TILE, K, TILE, K).mean((1, 3))
        rgb = np.stack([small(full[..., c]) for c in range(3)], -1)
        return np.dstack([np.clip(rgb, 0, 1) ** (1 / 2.2), small(self.a)])


def branches(seed, sets, length, twigs, target, reach=0.46, dense=0.40, slim=1.0):
    """End of a bough: a few long branches and many short twigs in a ragged cloud with small holes, dark below and bright on top."""
    t = Tile(seed)
    rng = t.rng
    leaves = []

    def twig(x, y, a, L, base, width):
        pts, turn, n = [(x, y)], rng.uniform(-0.6, 0.6), max(2, int(L / (length * dense)))
        for k in range(n):
            a += turn / n
            x, y = x + math.sin(a) * L / n, y - math.cos(a) * L / n
            pts.append((x, y))
            f = (k + 1) / n
            for side in (-1, 1):
                leaves.append((base + 0.25 * rng.random(), x, y, a + side * rng.uniform(0.45, 1.25), length * rng.uniform(0.62, 1.12) * (1.08 - 0.25 * f)))
        leaves.append((base + 0.25, x, y, a, length * 0.95))
        t.twig(pts, width)

    for i in range(9):
        a = math.tau * (i + rng.uniform(-0.3, 0.3)) / 9
        twig(S / 2, S / 2, a, S * reach * rng.uniform(0.72, 1.0), 0.1, 4)
    # the edge has bays and capes, so that no two sides of the cloud look alike
    wave = [(rng.uniform(0.06, 0.13), k, rng.uniform(0, math.tau)) for k in (2, 3, 5)]
    for i in range(twigs):
        a = i * 2.39996
        rim = 0.84 + sum(w * math.sin(k * a + q) for w, k, q in wave)
        r = S * reach * rim * math.sqrt((i + 0.5) / twigs)
        twig(S / 2 + math.sin(a) * r, S / 2 - math.cos(a) * r, a + rng.normal(0, 0.8), S * rng.uniform(0.07, 0.13), 0.1 + 0.65 * rng.random(), 3)
    for depth, x, y, a, L in sorted(leaves, key=lambda l: l[0]):
        pick = sets[rng.integers(len(sets))]
        t.put(pick[rng.integers(len(pick))], x, y, a, L, (0.34 + 0.86 * depth) * rng.uniform(0.82, 1.18), slim, 0.40, (rng.uniform(0.9, 1.12), 1, rng.uniform(0.85, 1.1)))
    return t.done(target)


def needles(seed, twigs, target, snow=0.0):
    """Branch of a fir or spruce seen from above: twigs on both sides, short at the tip."""
    t = Tile(seed)
    rng = t.rng
    for layer, light in ((0, 0.45), (1, 0.78), (2, 1.12)):
        t.twig([(S / 2, S), (S / 2, S * 0.08)], 7)
        for i in range(13):
            f = i / 12
            y = S * (0.99 - 0.86 * f) + rng.uniform(-12, 12)
            L = S * (0.50 * (1 - f) ** 0.75 + 0.13) * (1.05 - 0.14 * layer) * rng.uniform(0.85, 1.08)
            for side in (-1, 1):
                t.put(twigs[rng.integers(len(twigs))], S / 2, y, side * (rng.uniform(0.80, 1.05) - 0.25 * f), L, light * rng.uniform(0.85, 1.15), 1.25, 0.35)
        t.put(twigs[0], S / 2, S * 0.24, rng.uniform(-0.1, 0.1), S * 0.22, light, 1.3, 0.3)
    if snow:
        lumps = ndimage.gaussian_filter(rng.standard_normal((S, S)), 15)
        fine = ndimage.gaussian_filter(rng.standard_normal((S, S)), 4)
        mask = np.clip(lumps / lumps.std() + 0.7 * fine / fine.std() + snow, 0, 1)[..., None] * 0.9
        mean = t.rgb[t.a > 0.5].mean()
        t.rgb = t.rgb * (1 - mask) + mask * mean * 6.5 * (0.88 + 0.12 * ndimage.gaussian_filter(rng.standard_normal((S, S)), 3)[..., None])
    return t.done(target)


def frond(seed, blades, target):
    """Palm leaf: a rib with long narrow blades on both sides."""
    t = Tile(seed)
    rng = t.rng
    t.twig([(S / 2, S), (S / 2, 0)], 9, (0.16, 0.16, 0.05))
    n = 62
    for i in range(n):
        f = i / (n - 1)
        y = S * (1 - f)
        L = S * 0.50 * math.sin(math.pi * min(1, f * 0.84 + 0.12)) ** 0.6
        for side in (-1, 1):
            t.put(blades[rng.integers(len(blades))], S / 2, y, side * rng.uniform(0.95, 1.2) * (1 - 0.35 * f), L * rng.uniform(0.86, 1.05), rng.uniform(0.62, 1.2), 0.62, 0.35)
    return t.done(target)


def grass(seed, green, dry, target):
    """A loose clump of thin blades, some of them dead."""
    t = Tile(seed)
    rng = t.rng
    n = 130
    fresh = lambda b: (lambda c: c[1] > c[0] * 1.02 and c[1] > c[2] * 1.7)(b[b[..., 3] > 0.8][:, :3].mean(0))
    green = [b[int(b.shape[0] * 0.06) :] for b in green if fresh(b)] or green  # without the dry tips
    for i in range(n):
        f = i / n
        x = S * (0.5 + rng.normal(0, 0.11))
        lean = (x / S - 0.5) * 2.6 + rng.normal(0, 0.26)
        old = rng.random() < 0.2
        pick = dry if old else green
        light = (0.35 + 0.8 * f) * rng.uniform(0.8, 1.2)
        t.put(pick[rng.integers(len(pick))], x, S * 1.0, lean, S * rng.uniform(0.42, 0.92) * math.cos(min(1.1, abs(lean))) ** 0.4, light, rng.uniform(0.2, 0.36), 0.3, (1.5, 1.12, 0.62) if old else (1, 1, 1))
    return t.done(target)


def one(job):
    """Draws one tile. Every tile only loads the scans it needs."""
    root, i = job
    g = lambda name, least=0.002: sprites(root, name, least)
    blades = lambda: [b for b in g("Foliage001", 0.001) + g("Foliage006", 0.001) if b.shape[0] > 5 * b.shape[1]]
    if i == 0:
        beech = g("LeafSet024")
        return branches(1, [beech, g("LeafSet001"), beech], 0.058 * S, 105, (0.27, 0.35, 0.14))
    if i == 1:
        return branches(2, [g("LeafSet024"), g("LeafSet022")], 0.054 * S, 110, (0.34, 0.42, 0.17))
    if i == 2:
        return needles(3, g("LeafSet019", 0.004), (0.19, 0.27, 0.15))
    if i == 3:
        return needles(4, g("LeafSet019", 0.004), (0.46, 0.51, 0.49), 0.3)
    if i == 4:
        return frond(5, blades(), (0.31, 0.40, 0.17))
    if i == 5:
        return branches(6, [g("LeafSet013"), g("LeafSet001")], 0.050 * S, 120, (0.31, 0.36, 0.18))
    if i == 6:
        return branches(7, [g("LeafSet002")], 0.084 * S, 85, (0.33, 0.38, 0.18))
    grown = blades()
    return grass(8, grown, grown, (0.33, 0.37, 0.17))


def main(root, out):
    with ProcessPoolExecutor(8) as pool:
        tiles = list(pool.map(one, [(root, i) for i in range(8)]))
    atlas = np.vstack([np.hstack(tiles[:4]), np.hstack(tiles[4:])])
    Image.fromarray((np.clip(atlas, 0, 1) * 255 + 0.5).astype(np.uint8)).save(out, quality=92, alpha_quality=95, exact=True)
    print("leaves", atlas.shape, "covered", [round(float((t[..., 3] > 0.5).mean()), 2) for t in tiles])


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
