"""
Paints every texture of the game from code, so nothing has to be licensed.

    python pipeline/make.py textures [ground|leaves|noise|fire|smoke|fx ...]

Ground textures tile seamlessly. <name>.webp holds colour plus height (alpha),
<name>_n.webp holds the surface normal (red, green), roughness (blue) and crevice shadow (alpha).
To use your own, replace the two files in game/textures/ground.
"""

import os, sys, math
import numpy as np
from concurrent.futures import ProcessPoolExecutor
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../../game/textures"))
N = 512


# ---------------------------------------------------------------- helpers
def save(path, img, quality=93):
    os.makedirs(os.path.dirname(os.path.join(OUT, path)), exist_ok=True)
    Image.fromarray(np.clip(img * 255 + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(OUT, path + ".webp"), quality=quality, method=4, exact=True)


def spectral(shape, beta, seed, lo=0.0, hi=1e9):
    """Seamless noise with a 1/f^beta spectrum, scaled to 0..1."""
    rng = np.random.default_rng(seed)
    f = np.sqrt(sum(np.square(a) for a in np.meshgrid(*[np.fft.fftfreq(n) * n for n in shape], indexing="ij")))
    f[(0,) * len(shape)] = 1
    amp = f ** (-beta) * (f >= lo) * (f <= hi)
    amp[(0,) * len(shape)] = 0
    v = np.fft.ifftn(np.fft.fftn(rng.standard_normal(shape)) * amp).real
    a, b = np.percentile(v, [0.5, 99.5])
    return np.clip((v - a) / (b - a), 0, 1)


def cells(n, count, seed, jitter=1.0):
    """Seamless Worley pattern: distance to the nearest and second nearest point, plus the id of the cell."""
    rng = np.random.default_rng(seed)
    g = int(math.sqrt(count))
    s = n / g
    px = (np.arange(g)[None, :] + 0.5 + (rng.random((g, g)) - 0.5) * jitter) * s
    py = (np.arange(g)[:, None] + 0.5 + (rng.random((g, g)) - 0.5) * jitter) * s
    yy, xx = np.mgrid[0:n, 0:n]
    cx, cy = (xx // s).astype(int), (yy // s).astype(int)
    d1 = np.full((n, n), 1e9)
    d2 = d1.copy()
    ident = np.zeros((n, n), int)
    for oy in (-2, -1, 0, 1, 2):
        for ox in (-2, -1, 0, 1, 2):
            gx, gy = cx + ox, cy + oy
            ix, iy = gx % g, gy % g
            d = np.hypot(px[iy, ix] + (gx - ix) * s - xx, py[iy, ix] + (gy - iy) * s - yy)
            near = d < d1
            d2 = np.where(near, d1, np.minimum(d2, d))
            ident = np.where(near, iy * g + ix, ident)
            d1 = np.where(near, d, d1)
    return d1 / s, d2 / s, ident


def blur(a, r):
    f = np.fft.fftfreq(a.shape[0])[:, None] ** 2 + np.fft.fftfreq(a.shape[1])[None, :] ** 2
    return np.fft.ifft2(np.fft.fft2(a) * np.exp(-f * 2 * (math.pi * r) ** 2)).real


def ramp(t, stops):
    """Colour ramp: list of (position, (r, g, b))."""
    p = [s[0] for s in stops]
    return np.stack([np.interp(t, p, [s[1][c] for s in stops]) for c in range(3)], -1)


def finish(name, color, height, rough, strength=2.0):
    h = np.clip(height, 0, 1)
    k = strength * N / 256
    # large light and dark patches would show the repetition from high up: the shader paints its own, which never repeat
    if name not in ("asphalt", "paving"):
        light = color.mean(-1)
        low = blur(light, N / 14)
        color = color * ((light.mean() / np.maximum(low, 0.02)) ** 0.85)[..., None]
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k
    nz = 1 / np.sqrt(dx * dx + dy * dy + 1)
    ao = np.clip(1 - (blur(h, 9) - h) * 2.2, 0.35, 1)
    save("ground/" + name, np.dstack([np.clip(color, 0, 1), h]))
    save("ground/" + name + "_n", np.dstack([-dx * nz * 0.5 + 0.5, -dy * nz * 0.5 + 0.5, np.clip(rough, 0.05, 1) * np.ones_like(h), ao]))


# ---------------------------------------------------------------- ground
def grass(name, dark, mid, light, dry, dryness, blades=26000, length=15, seed=1):
    rng = np.random.default_rng(seed)
    s = 2
    size = N * s
    img = Image.new("RGB", (size, size), tuple(int(c * 255) for c in np.array(dark) * 0.55))
    hi = Image.new("L", (size, size), 40)
    d, dh = ImageDraw.Draw(img), ImageDraw.Draw(hi)
    patch = spectral((64, 64), 1.6, seed + 5)
    lay = np.sort(rng.random(blades))
    for i in range(blades):
        x, y = rng.random(2) * size
        a = rng.random() * math.tau
        L = length * s * rng.uniform(0.5, 1.3)
        t = lay[i]
        p = patch[int(y / size * 64), int(x / size * 64)]
        c = np.array(dark) * (1 - t) + np.array(mid) * t if t < 0.6 else np.array(mid) * (1 - (t - 0.6) / 0.4) + np.array(light) * (t - 0.6) / 0.4
        if rng.random() < dryness * (0.4 + 1.2 * p):
            c = c * 0.25 + np.array(dry) * 0.75
        c = tuple(int(v * 255) for v in np.clip(c * rng.uniform(0.82, 1.16), 0, 1))
        q = int(60 + 190 * t)
        x1, y1 = x + math.cos(a) * L, y + math.sin(a) * L
        mx, my = (x + x1) / 2 + rng.uniform(-3, 3) * s, (y + y1) / 2 + rng.uniform(-3, 3) * s
        for ox in (0, -size, size) if x < L or x > size - L else (0,):
            for oy in (0, -size, size) if y < L or y > size - L else (0,):
                pts = [(x + ox, y + oy), (mx + ox, my + oy), (x1 + ox, y1 + oy)]
                d.line(pts, fill=c, width=s + 1)
                dh.line(pts, fill=q, width=s + 1)
    col = np.asarray(img.resize((N, N), Image.LANCZOS)) / 255.0
    h = np.asarray(hi.resize((N, N), Image.LANCZOS)) / 255.0
    tone = spectral((N, N), 1.7, seed + 9)[..., None]
    finish(name, col * (0.82 + 0.36 * tone), h * 0.8 + 0.2 * spectral((N, N), 1.5, seed + 3), 0.92 - 0.12 * h, 1.5)


def dirt(name, dark, light, stones, stone_color, seed, cracks=0.0):
    a = spectral((N, N), 1.35, seed)
    b = spectral((N, N), 0.7, seed + 1)
    t = np.clip(a * 0.7 + b * 0.45 - 0.08, 0, 1)
    col = ramp(t, [(0, np.array(dark) * 0.8), (0.4, dark), (1, light)])
    h = a * 0.45 + b * 0.2
    rough = 0.95 - 0.1 * b
    for k, (cnt, amount) in enumerate(((900, stones), (3600, stones * 1.2))):
        d1, d2, ident = cells(N, cnt, seed + 20 + k)
        rng = np.random.default_rng(seed + 40 + k)
        on = (rng.random(ident.max() + 1) < amount)[ident]
        size = (rng.uniform(0.18, 0.42, ident.max() + 1))[ident]
        q = np.clip(1 - (d1 / size) ** 2, 0, 1) * on
        m = np.clip(q * 5, 0, 1)
        shade = (rng.uniform(0.7, 1.25, ident.max() + 1))[ident]
        col = col * (1 - m[..., None]) + np.array(stone_color) * (shade * (0.62 + 0.5 * np.sqrt(q)))[..., None] * m[..., None]
        h = h * (1 - m) + (h + 0.25 + 0.3 * np.sqrt(q) / (k + 1)) * m
        rough = rough * (1 - m) + 0.72 * m
    if cracks:
        d1, d2, _ = cells(N, 70, seed + 60)
        w = np.clip(1 - (d2 - d1 + (b - 0.5) * 0.1) * 9, 0, 1) * cracks
        col *= (1 - 0.6 * w)[..., None]
        h -= w * 0.35
    finish(name, col, h, rough, 2.2)


def rock(name, dark, light, seed, layers=0.5):
    """Weathered bedrock: worn slabs with relief, thin wandering cracks and broken stones."""
    a = spectral((N, N), 1.8, seed)
    b = spectral((N, N), 1.15, seed + 1)
    g = spectral((N, N), 0.3, seed + 2)
    bend = spectral((N, N), 2.3, seed + 4) * 0.85 + b * 0.15
    line = np.abs(((bend * 5) % 1) - 0.5) * 2
    crack = np.clip((line - 0.93) / 0.07, 0, 1) * np.clip(a * 1.9 - 0.5, 0, 1)
    # steps of worn layers: flat on top, steep at the edge
    level = (a * 0.75 + b * 0.25) * 5
    step = np.floor(level) + np.clip((level % 1 - 0.72) / 0.28, 0, 1) ** 1.5
    h = 0.12 + 0.085 * step * (0.6 + layers) + 0.16 * b + 0.06 * g - 0.22 * crack
    relief = blur(h, 0.8)
    slope = np.clip(((np.roll(relief, 2, 0) - np.roll(relief, -2, 0)) + (np.roll(relief, 2, 1) - np.roll(relief, -2, 1))) * 5, -0.5, 0.5)
    t = np.clip(0.3 + (b - 0.5) * 0.55 + (a - 0.5) * 0.3 + (g - 0.5) * 0.3, 0, 1)
    col = ramp(t, [(0, dark), (0.5, np.array(dark) * 0.4 + np.array(light) * 0.6), (1, light)]) * (1 - 0.5 * crack + slope * 0.9)[..., None]
    for k, (cnt, share) in enumerate(((700, 0.10), (4000, 0.20))):
        d1, d2, ident = cells(N, cnt, seed + 20 + k)
        rng = np.random.default_rng(seed + 30 + k)
        on = (rng.random(ident.max() + 1) < share)[ident]
        gap = rng.uniform(0.12, 0.5, ident.max() + 1)[ident]
        q = np.clip((d2 - d1 - gap) * 2.6, 0, 1) * on
        m = np.clip(q * 6, 0, 1)
        shade = rng.uniform(0.72, 1.18, ident.max() + 1)[ident]
        under = blur(m, 2.2) * (1 - m)
        col = col * (1 - 0.45 * under)[..., None]
        col = col * (1 - m[..., None]) + np.array(light) * (shade * (0.72 + 0.3 * q))[..., None] * m[..., None]
        h = h * (1 - m) + (h + 0.10 + 0.12 * np.sqrt(q) / (k + 1)) * m
    finish(name, col, h, 0.9 - 0.1 * b, 2.6)


def sand(name, dark, light, seed, ripples=0.55):
    yy, xx = np.mgrid[0:N, 0:N] / N
    a = spectral((N, N), 1.8, seed)
    g = spectral((N, N), 0.15, seed + 1)
    w = np.sin((yy * 15 + xx * 2 + a * 2.4) * math.tau) * 0.5 + 0.5
    w = w**1.6
    h = 0.3 + w * 0.3 * ripples + a * 0.25 + g * 0.12
    t = np.clip(0.25 + w * 0.3 * ripples + a * 0.4 + (g - 0.5) * 0.35, 0, 1)
    finish(name, ramp(t, [(0, dark), (1, light)]), h, 0.93 - 0.08 * g, 1.6)


def snow(name, seed):
    a = spectral((N, N), 1.9, seed)
    g = spectral((N, N), 0.5, seed + 1)
    t = np.clip(a * 0.75 + g * 0.25, 0, 1)
    finish(name, ramp(t, [(0, (0.70, 0.77, 0.86)), (0.5, (0.86, 0.90, 0.95)), (1, (0.97, 0.98, 1.0))]), a * 0.7 + g * 0.16, 0.62 - 0.2 * g, 1.3)


def gravel(name, dark, light, seed):
    d1, d2, ident = cells(N, 2500, seed)
    rng = np.random.default_rng(seed)
    k = rng.random(ident.max() + 1)[ident]
    dome = np.clip(1 - d1 * 1.35, 0, 1) ** 0.6
    b = spectral((N, N), 0.6, seed + 1)
    gap = np.clip((d2 - d1) * 5, 0, 1)
    col = ramp(np.clip(k * 0.8 + b * 0.2, 0, 1), [(0, dark), (1, light)]) * (0.35 + 0.65 * gap * dome)[..., None]
    finish(name, col, dome * gap * (0.6 + 0.4 * k), 0.88, 2.6)


def asphalt(name, seed):
    g = spectral((N, N), 0.05, seed)
    a = spectral((N, N), 1.7, seed + 1)
    d1, d2, _ = cells(N, 25, seed + 2)
    crack = np.clip(1 - np.abs(d2 - d1 + (a - 0.5) * 0.12) * 60, 0, 1) * (spectral((N, N), 2, seed + 4) > 0.55)
    col = ramp(np.clip(0.2 + g * 0.5 + a * 0.35, 0, 1), [(0, (0.13, 0.13, 0.135)), (1, (0.33, 0.33, 0.335))]) * (1 - 0.45 * crack)[..., None]
    finish(name, col, 0.4 + g * 0.3 - crack * 0.3, 0.88 - 0.1 * a, 1.0)


def paving(name, seed):
    yy, xx = np.mgrid[0:N, 0:N]
    n = 8
    s = N // n
    row = yy // s
    xo = (xx + (row % 2) * s // 2) % N
    ex = np.minimum(xo % s, s - xo % s)
    ey = np.minimum(yy % s, s - yy % s)
    e = np.minimum(ex, ey)
    joint = np.clip((e - 1.2) / 2.2, 0, 1)
    rng = np.random.default_rng(seed)
    tone = rng.uniform(0.82, 1.12, (n, n))[row % n, (xo // s) % n]
    b = spectral((N, N), 0.9, seed + 1)
    a = spectral((N, N), 1.7, seed + 2)
    finish(
        name,
        ramp(np.clip(b * 0.5 + a * 0.4, 0, 1), [(0, (0.44, 0.43, 0.41)), (1, (0.68, 0.66, 0.62))]) * (tone * (0.45 + 0.55 * joint))[..., None],
        0.3 + joint * 0.45 + b * 0.12,
        0.84 - 0.1 * b,
        2.0,
    )


GROUND = {
    "grass": lambda n: grass(n, (0.14, 0.18, 0.07), (0.25, 0.31, 0.14), (0.40, 0.45, 0.23), (0.56, 0.50, 0.30), 0.22, seed=1),
    "dry_grass": lambda n: grass(n, (0.26, 0.24, 0.10), (0.46, 0.42, 0.20), (0.66, 0.60, 0.33), (0.74, 0.64, 0.38), 0.5, seed=2),
    "lush_grass": lambda n: grass(n, (0.08, 0.16, 0.06), (0.17, 0.29, 0.11), (0.32, 0.43, 0.19), (0.46, 0.46, 0.24), 0.12, 30000, 17, seed=3),
    "steppe_grass": lambda n: grass(n, (0.24, 0.23, 0.12), (0.41, 0.39, 0.22), (0.58, 0.54, 0.33), (0.66, 0.57, 0.36), 0.38, 19000, 13, seed=4),
    "alpine_grass": lambda n: grass(n, (0.14, 0.18, 0.10), (0.25, 0.30, 0.17), (0.39, 0.43, 0.27), (0.50, 0.46, 0.32), 0.24, 24000, 11, seed=5),
    "dirt": lambda n: dirt(n, (0.27, 0.20, 0.13), (0.46, 0.36, 0.25), 0.16, (0.48, 0.45, 0.41), 11),
    "dry_dirt": lambda n: dirt(n, (0.47, 0.37, 0.25), (0.70, 0.58, 0.41), 0.10, (0.62, 0.56, 0.47), 12, 0.55),
    "red_dirt": lambda n: dirt(n, (0.42, 0.20, 0.11), (0.64, 0.34, 0.20), 0.12, (0.56, 0.38, 0.29), 13, 0.2),
    "frozen_dirt": lambda n: dirt(n, (0.31, 0.30, 0.29), (0.52, 0.51, 0.50), 0.18, (0.60, 0.62, 0.64), 14),
    "rock": lambda n: rock(n, (0.27, 0.26, 0.24), (0.53, 0.51, 0.47), 21),
    "pale_rock": lambda n: rock(n, (0.48, 0.44, 0.37), (0.78, 0.73, 0.64), 22, 0.9),
    "red_rock": lambda n: rock(n, (0.42, 0.21, 0.13), (0.72, 0.42, 0.28), 23, 1.0),
    "dark_rock": lambda n: rock(n, (0.13, 0.13, 0.135), (0.34, 0.34, 0.35), 24, 0.3),
    "sand": lambda n: sand(n, (0.62, 0.50, 0.33), (0.86, 0.75, 0.56), 31),
    "snow": lambda n: snow(n, 32),
    "gravel": lambda n: gravel(n, (0.28, 0.27, 0.25), (0.62, 0.60, 0.56), 33),
    "asphalt": lambda n: asphalt(n, 41),
    "paving": lambda n: paving(n, 42),
}


# ---------------------------------------------------------------- leaves
def leaf_atlas():
    S, k = 256, 4
    atlas = Image.new("RGBA", (S * 4, S * 2), (0, 0, 0, 0))
    rng = np.random.default_rng(3)

    def tile(draw_fn, i):
        im = Image.new("RGBA", (S * k, S * k), (0, 0, 0, 0))
        draw_fn(ImageDraw.Draw(im), S * k)
        im = im.resize((S, S), Image.LANCZOS)
        atlas.paste(im, ((i % 4) * S, (i // 4) * S))

    def col(c, v=0.16):
        return tuple(int(np.clip(x * rng.uniform(1 - v, 1 + v), 0, 1) * 255) for x in c) + (255,)

    def leaf(d, x, y, a, L, w, c):
        pts = [
            (
                x + math.cos(a) * L * t + math.cos(a + math.pi / 2) * w * s * math.sin(math.pi * t**0.8),
                y + math.sin(a) * L * t + math.sin(a + math.pi / 2) * w * s * math.sin(math.pi * t**0.8),
            )
            for s, ts in ((1, np.linspace(0, 1, 9)), (-1, np.linspace(1, 0, 9)))
            for t in ts
        ]
        d.polygon(pts, fill=c)
        d.line([(x, y), (x + math.cos(a) * L * 0.95, y + math.sin(a) * L * 0.95)], fill=tuple(int(v * 0.7) for v in c[:3]) + (255,), width=3)

    def broad(c0, c1, n=150, L=0.15, w=0.045):
        def fn(d, s):
            for _ in range(7):
                a = rng.random() * math.tau
                d.line([(s / 2, s / 2), (s / 2 + math.cos(a) * s * 0.36, s / 2 + math.sin(a) * s * 0.36)], fill=(70, 52, 34, 255), width=9)
            for i in range(n):
                t = i / n
                r = (1 - t) ** 0.6 * 0.40 * s
                a = rng.random() * math.tau
                c = np.array(c0) * (1 - t) + np.array(c1) * t
                leaf(d, s / 2 + math.cos(a) * r, s / 2 + math.sin(a) * r, a + rng.uniform(-1, 1), L * s * rng.uniform(0.6, 1.05), w * s, col(c))

        return fn

    def needles(c0, c1, white=0):
        def fn(d, s):
            d.line([(s / 2, s * 0.98), (s / 2, s * 0.04)], fill=(80, 58, 38, 255), width=12)
            for side in range(2):
                for i in range(20):
                    y = s * (0.94 - i * 0.044)
                    L = s * (0.44 - i * 0.017)
                    sx = 1 if side else -1
                    ex, ey = s / 2 + sx * L, y - L * 0.34
                    d.line([(s / 2, y), (ex, ey)], fill=(78, 60, 40, 255), width=6)
                    for j in range(26):
                        t = j / 26
                        x0, y0 = s / 2 + (ex - s / 2) * t, y + (ey - y) * t
                        q = rng.random()
                        c = np.array(c0) * (1 - q) + np.array(c1) * q
                        if white and rng.random() < white:
                            c = np.array((0.90, 0.94, 0.98))
                        for u in (-1, 1):
                            a = math.atan2(ey - y, ex - s / 2) + u * rng.uniform(0.5, 0.95)
                            d.line([(x0, y0), (x0 + math.cos(a) * s * 0.055, y0 + math.sin(a) * s * 0.055)], fill=col(c), width=5)

        return fn

    def frond(d, s):
        d.line([(s / 2, s), (s / 2, 0)], fill=(120, 116, 60, 255), width=16)
        for i in range(74):
            t = i / 73
            y = s * (1 - t)
            L = s * 0.47 * (math.sin(math.pi * min(1, t * 0.86 + 0.1)) ** 0.6)
            for u in (-1, 1):
                leaf(
                    d,
                    s / 2,
                    y,
                    (0 if u > 0 else math.pi) - u * rng.uniform(0.45, 0.7),
                    L * rng.uniform(0.9, 1.05),
                    s * 0.012,
                    col((0.20 + 0.12 * t, 0.36 + 0.1 * t, 0.10)),
                )

    def blades(d, s):
        for i in range(90):
            x = s * rng.uniform(0.12, 0.88)
            h = s * rng.uniform(0.45, 0.96)
            b = (x / s - 0.5) * s * rng.uniform(0.1, 0.8)
            w = s * 0.012
            c = col((0.36, 0.44, 0.17) if rng.random() < 0.7 else (0.60, 0.54, 0.28), 0.2)
            d.polygon([(x - w, s), (x + w, s), (x + b * 0.4 + w * 0.5, s - h * 0.6), (x + b, s - h), (x + b * 0.4 - w * 0.5, s - h * 0.6)], fill=c)

    tile(broad((0.09, 0.17, 0.04), (0.32, 0.44, 0.13)), 0)
    tile(broad((0.13, 0.20, 0.05), (0.46, 0.53, 0.18), 170, 0.12, 0.036), 1)
    tile(needles((0.07, 0.15, 0.08), (0.17, 0.28, 0.14)), 2)
    tile(needles((0.12, 0.19, 0.13), (0.24, 0.33, 0.22), 0.5), 3)
    tile(frond, 4)
    tile(broad((0.13, 0.18, 0.07), (0.40, 0.44, 0.20), 190, 0.10, 0.03), 5)
    tile(broad((0.16, 0.20, 0.06), (0.42, 0.46, 0.18), 260, 0.06, 0.02), 6)
    tile(blades, 7)
    a = np.asarray(atlas).astype(float) / 255
    rgb, al = a[..., :3].copy(), a[..., 3]
    for _ in range(10):  # spread colour under transparent pixels so that no dark rims appear
        m = (al > 0.02).astype(float)
        fill = np.stack(
            [np.asarray(Image.fromarray((rgb[..., c] * m * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(4))) / 255.0 for c in range(3)], -1
        )
        w = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(4))) / 255.0
        rgb = np.where((al > 0.02)[..., None], rgb, fill / np.maximum(w, 0.02)[..., None])
        al = np.where(al > 0.02, al, np.where(w > 0.02, 0, al))
        break
    save("leaves", np.dstack([rgb, a[..., 3]]), 95)


# ---------------------------------------------------------------- noise
def noises():
    save(
        "noise",
        np.dstack([spectral((512, 512), 1.7, 1), spectral((512, 512), 1.2, 2), spectral((512, 512), 0.8, 3), spectral((512, 512), 2.1, 4)]),
        97,
    )
    h = sum(spectral((512, 512), b, s, lo) * w for b, s, lo, w in ((1.5, 5, 4, 0.7), (1.1, 6, 10, 0.3)))
    k = 7.0
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k
    nz = 1 / np.sqrt(dx * dx + dy * dy + 1)
    save("water", np.dstack([-dx * nz * 0.5 + 0.5, -dy * nz * 0.5 + 0.5, h, spectral((512, 512), 1.0, 8)]), 97)
    # camouflage: three hard-edged zones, softened by a pixel or two
    a, b = spectral((512, 512), 2.0, 11, 3), spectral((512, 512), 2.0, 12, 3)
    e = lambda t, x: np.clip((x - t) * 26 + 0.5, 0, 1)
    d1, d2, ident = cells(512, 900, 5, 0.9)
    r = np.random.default_rng(1)
    q = r.random(ident.max() + 1)
    near = np.array([blur(a, 3)[ident == i].mean() if (ident == i).any() else 0.5 for i in range(ident.max() + 1)])[ident]
    save("camo", np.dstack([e(0.56, a), e(0.60, b), (near > 0.55) * 1.0, (q[ident] > 0.62) * 1.0]), 97)


def billows():
    """Rolling smoke for the trails: round heads of three sizes. Red and green hold the slope, blue the height."""
    n = 512
    warp = [spectral((n, n), 2.2, s, 2) - 0.5 for s in (71, 72)]
    h = np.zeros((n, n))
    for count, seed, w in ((49, 5, 0.56), (225, 6, 0.30), (1024, 7, 0.14)):
        d, _, _ = cells(n, count, seed)
        yy, xx = np.mgrid[0:n, 0:n]
        k = 70 / math.sqrt(count) * 7
        d = d[(yy + warp[0] * k).astype(int) % n, (xx + warp[1] * k).astype(int) % n]
        h += np.sqrt(np.clip(1 - (blur(d, 1.2) / 0.86) ** 2, 0, 1)) * w
    h = h * 0.82 + spectral((n, n), 1.9, 73, 3) * 0.18
    lo, hi = np.percentile(h, (3, 99))
    h = blur(np.clip((h - lo) / (hi - lo), 0, 1), 0.8)
    k = 7.0
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k
    nz = 1 / np.sqrt(dx * dx + dy * dy + 1)
    save("billows", np.dstack([-dx * nz * 0.5 + 0.5, -dy * nz * 0.5 + 0.5, h]), 95)


# ---------------------------------------------------------------- volumetric fire and smoke
_VOL = None


def volume():
    global _VOL
    if _VOL is None:
        _VOL = (spectral((128,) * 3, 2.35, 21).astype(np.float32), spectral((128,) * 3, 1.75, 22).astype(np.float32))
    return _VOL


def sample(v, x, y, z):
    """Smooth lookup in a wrapping volume."""
    n = v.shape[0]
    x, y, z = (np.mod(c, 1) * n for c in (x, y, z))
    i, j, k = x.astype(np.int32), y.astype(np.int32), z.astype(np.int32)
    fx, fy, fz = x - i, y - j, z - k
    i1, j1, k1 = (i + 1) % n, (j + 1) % n, (k + 1) % n
    i, j, k = i % n, j % n, k % n
    return ((v[i, j, k] * (1 - fx) + v[i1, j, k] * fx) * (1 - fy) + (v[i, j1, k] * (1 - fx) + v[i1, j1, k] * fx) * fy) * (1 - fz) + (
        (v[i, j, k1] * (1 - fx) + v[i1, j, k1] * fx) * (1 - fy) + (v[i, j1, k1] * (1 - fx) + v[i1, j1, k1] * fx) * fy
    ) * fz


def puff(size, t, seed, steps=40):
    """Ray-marched explosion cloud at age t (0..1): light from above, heat, light from the side, opacity."""
    big, small = volume()
    q = (np.arange(size) + 0.5) / size * 2 - 1
    X, Y = np.meshgrid(q, -q)
    X, Y = X.astype(np.float32), Y.astype(np.float32)
    s = seed * 0.173
    grow = 0.30 + 0.58 * (1 - (1 - t) ** 2.6)
    rise = 0.10 * t

    def dens(x, y, z):
        y = y - rise + 0.02
        r = np.sqrt(x * x + y * y + z * z)
        w = 0.19 + 0.05 * t
        f = (
            sample(big, x * 0.34 + s, y * 0.34 - t * 0.10, z * 0.34 + s * 2) * 0.62
            + sample(small, x * 0.62 - s, y * 0.62 - t * 0.22, z * 0.62) * 0.38
        )
        edge = grow * (0.62 + 0.78 * f) - r
        erode = np.clip((t - 0.42) / 0.58, 0, 1)
        return np.clip(edge / w * 1.9, 0, 1) * np.clip(1 - erode * (1.55 - f * 1.25), 0, 1), f

    T = np.ones((size, size), np.float32)
    top = np.zeros_like(T)
    side = np.zeros_like(T)
    heat = np.zeros_like(T)
    dz = 2 / steps
    sig = 15.0 * (1 - 0.35 * t)
    cool = np.clip(1 - t * 1.75, 0, 1)
    for i in range(steps):
        z = 1 - dz * (i + 0.5)
        m = (X * X + Y * Y + z * z < 1.02) & (T > 0.015)
        if not m.any():
            continue
        x, y, zz = X[m], Y[m], np.full(m.sum(), z, np.float32)
        d, f = dens(x, y, zz)
        a = 1 - np.exp(-d * sig * dz)
        lt = np.zeros_like(d)
        ls = np.zeros_like(d)
        for k, st in enumerate((0.07, 0.17, 0.34)):
            lt += dens(x - 0.25 * st, y + st, zz + 0.35 * st)[0] * (0.08, 0.12, 0.2)[k]
            ls += dens(x + st, y + 0.3 * st, zz + 0.2 * st)[0] * (0.08, 0.12, 0.2)[k]
        r = np.sqrt(x * x + (y - rise) ** 2 + zz * zz) / grow
        hot = np.clip(cool * 1.5 + (1 - r) * 0.55 * (1 - t) - (1 - f) * 1.15 * (0.35 + t), 0, 1)
        tr = T[m] * a
        top[m] += tr * np.exp(-lt * 9)
        side[m] += tr * np.exp(-ls * 9)
        heat[m] += tr * hot
        T[m] *= 1 - a
    al = 1 - T
    k = 1 / np.maximum(al, 0.02)
    fade = np.clip((1.0 - np.sqrt(X * X + Y * Y)) * 9, 0, 1)
    return np.dstack([top * k, heat * k, side * k, al * fade])


def _puff(a):
    return puff(*a)


def wisp(a):
    """Thin smoke: soft and torn, so that many of them blend into one cloud. Same channels as puff()."""
    size, seed = a
    steps = 44
    big, small = volume()
    q = (np.arange(size) + 0.5) / size * 2 - 1
    X, Y = np.meshgrid(q, -q)
    X, Y = X.astype(np.float32), Y.astype(np.float32)
    s = seed * 0.173

    def dens(x, y, z):
        f = sample(big, x * 0.30 + s, y * 0.30 - s, z * 0.30 + s * 2) * 0.58 + sample(small, x * 0.55 - s, y * 0.55, z * 0.55 + s) * 0.42
        r = np.sqrt(x * x + y * y + z * z)
        return np.clip((1 - r * 1.06) * 1.25 + (f - 0.52) * 2.1, 0, 1) * np.clip((1 - r) * 3.2, 0, 1)

    T = np.ones((size, size), np.float32)
    top = np.zeros_like(T)
    side = np.zeros_like(T)
    dz = 2 / steps
    for i in range(steps):
        z = 1 - dz * (i + 0.5)
        m = X * X + Y * Y + z * z < 1
        if not m.any():
            continue
        x, y, zz = X[m], Y[m], np.full(m.sum(), z, np.float32)
        a_ = 1 - np.exp(-dens(x, y, zz) * 3.4 * dz)
        lt = sum(dens(x - 0.25 * st, y + st, zz + 0.35 * st) * w for st, w in ((0.10, 0.12), (0.25, 0.2), (0.5, 0.3)))
        ls = sum(dens(x + st, y + 0.3 * st, zz + 0.2 * st) * w for st, w in ((0.10, 0.12), (0.25, 0.2), (0.5, 0.3)))
        tr = T[m] * a_
        top[m] += tr * np.exp(-lt * 3.2)
        side[m] += tr * np.exp(-ls * 3.2)
        T[m] *= 1 - a_
    al = 1 - T
    k = 1 / np.maximum(al, 0.02)
    soft = np.clip(al / 0.1, 0, 1)
    return np.dstack([(top * k) * soft + 0.8 * (1 - soft), np.zeros_like(T), (side * k) * soft + 0.7 * (1 - soft), np.clip(al * 1.12, 0, 1)])


def flip(name, grid, size, seed, pool, t0=0.0, t1=1.0):
    jobs = [(size, t0 + (t1 - t0) * i / (grid * grid - 1), seed) for i in range(grid * grid)]
    frames = list(pool.map(_puff, jobs, chunksize=2))
    save(name, np.concatenate([np.concatenate(frames[r * grid : (r + 1) * grid], 1) for r in range(grid)], 0), 94)


def fire(pool):
    flip("fx_fire", 6, 224, 1, pool)


def smoke(pool):
    save(
        "fx_smoke",
        (lambda f: np.concatenate([np.concatenate(f[:2], 1), np.concatenate(f[2:], 1)], 0))(list(pool.map(wisp, [(256, s) for s in (3, 9, 14, 23)]))),
        94,
    )


# ---------------------------------------------------------------- small effects
def fx():
    """2 x 4 tiles: glow, star flash, muzzle flash (side), ring, dirt burst, spark, water splash, scorch mark."""
    S = 256
    q = (np.arange(S) + 0.5) / S * 2 - 1
    X, Y = np.meshgrid(q, -q)
    R = np.hypot(X, Y)
    A = np.arctan2(Y, X)
    one = np.ones_like(R)
    n1, n2 = spectral((S, S), 1.6, 51), spectral((S, S), 1.0, 52)
    fade = np.clip((1 - R) * 5, 0, 1)
    pol = lambda n, f, r: n[(np.mod(r * S, S)).astype(int), (np.mod(A / math.tau * f, 1) * (S - 1)).astype(int)]
    tiles = []
    g = np.clip(1 - R, 0, 1) ** 2.4
    tiles.append(np.dstack([one, one, one, g]))
    rays = pol(n2, 1, 0.1 * one) ** 2
    star = np.clip(1.15 - R / (0.35 + 0.75 * rays), 0, 1) ** 1.5 + np.clip(1 - R * 2.2, 0, 1)
    tiles.append(np.dstack([one, one, one, np.clip(star, 0, 1) * fade]))
    w = 0.05 + 0.25 * np.clip((X + 1) / 2, 0, 1) ** 0.7 * np.clip(1.05 - (X + 1) / 2, 0, 1) ** 0.6 * 2.2
    mf = np.clip(1 - np.abs(Y + (n1 - 0.5) * 0.16) / w, 0, 1) * np.clip((X + 1) * 6, 0, 1) * np.clip((1 - X) * 2.4 - n2 * 0.9, 0, 1)
    tiles.append(np.dstack([one, one, one, np.clip(mf * 1.5, 0, 1)]))
    tiles.append(
        np.dstack(
            [one, one, one, np.exp(-(((R - 0.82) / 0.055) ** 2)) * (0.6 + 0.4 * pol(n1, 3, 0.3 * one)) + np.exp(-(((R - 0.72) / 0.13) ** 2)) * 0.28]
        )
    )
    up = np.clip((Y + 1) / 2, 0, 1)
    jets = pol(n2, 2, 0.4 * one)
    spread = np.clip(1 - np.abs(X) / (0.12 + 0.8 * up * (0.5 + 0.5 * jets)), 0, 1)
    dirt = spread * np.clip(1.15 - up / (0.45 + 0.75 * jets), 0, 1) * np.clip(n2 * 2.2 - 0.35, 0, 1) * np.clip(up * 9, 0, 1)
    tiles.append(
        np.dstack(
            [
                0.55 + 0.45 * n1,
                0.55 + 0.45 * n1,
                0.55 + 0.45 * n1,
                np.clip(dirt * 2.2, 0, 1) * np.clip((1 - np.abs(X)) * 6, 0, 1) * np.clip((1 - Y) * 5, 0, 1),
            ]
        )
    )
    tiles.append(np.dstack([one, one, one, np.exp(-((Y / 0.10) ** 2)) * np.clip(1 - np.abs(X), 0, 1) ** 0.7]))
    col = np.clip(1 - np.abs(X) / (0.16 + 0.3 * (1 - up) + 0.12 * n1), 0, 1) * np.clip(1.1 - up / (0.6 + 0.4 * n2), 0, 1)
    tiles.append(np.dstack([0.85 + 0.15 * n1, 0.9 + 0.1 * n1, one, np.clip(col * 1.8, 0, 1) * np.clip(n2 * 1.8 - 0.2, 0, 1) * np.clip(up * 8, 0, 1)]))
    edge = R + (pol(n1, 2, 0.5 * one) - 0.5) * 0.5 + (n1 - 0.5) * 0.3
    tiles.append(np.dstack([one * 0.5, one * 0.5, one * 0.5, np.clip((0.72 - edge) * 3, 0, 1) * (0.65 + 0.35 * n2)]))
    save("fx_small", np.concatenate([np.concatenate(tiles[:4], 1), np.concatenate(tiles[4:], 1)], 0), 96)


def _ground(n):
    GROUND[n](n)
    return n


if __name__ == "__main__":
    want = sys.argv[1:] or ["ground", "leaves", "noise", "billows", "fire", "smoke", "fx"]
    with ProcessPoolExecutor(8) as pool:
        if "ground" in want:
            print("ground", len(list(pool.map(_ground, GROUND))))
        jobs = [pool.submit(f) for k, f in (("leaves", leaf_atlas), ("noise", noises), ("billows", billows), ("fx", fx)) if k in want]
        if "fire" in want:
            fire(pool)
        if "smoke" in want:
            smoke(pool)
        for j in jobs:
            j.result()
    print("textures done")
