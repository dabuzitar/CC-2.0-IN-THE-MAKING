"""
The shape of the mushroom cloud, sculpted from a few curves instead of simulated: a ring of smoke that rolls outwards and
down, a dome above it, the stem that feeds it and the wave of dust on the ground. Every curve below can be changed.
Lengths are the units of the recipe "nuke" in simulate.py, time runs from 0 to 1.
"""
import numpy as np

RNG = np.random.default_rng(5)


# ---------------------------------------------------------------- noise
def cells(n, count, seed):
    """Puffy noise that repeats without a seam: round balls (1 on top) with sharp creases (0) between them."""
    rng = np.random.default_rng(seed); at = rng.random((count, count, count, 3)); ax = (np.arange(n) + .5) / n * count
    X = np.stack(np.meshgrid(ax, ax, ax, indexing="ij"), -1).astype(np.float32); base = np.floor(X).astype(int); best = np.full((n, n, n), 9, np.float32)
    for d in np.ndindex(3, 3, 3):
        c = base + np.array(d) - 1; m = c % count; p = c + at[m[..., 0], m[..., 1], m[..., 2]]; best = np.minimum(best, ((X - p) ** 2).sum(-1))
    return np.sqrt(np.clip(1 - best / .78, 0, 1)).astype(np.float32)


class Noise:
    """Four sizes of puffs in one table that repeats every PERIOD units."""
    PERIOD = 12.0

    def __init__(self, n=128):
        self.n = n; self.layers = [cells(n, c, 11 + c) for c in (5, 11, 23, 43)]

    def __call__(self, P, layer, scale=1.0, shift=0.0):
        n = self.n; q = P * (scale * n / self.PERIOD) + shift * n; i = np.floor(q).astype(np.int32); f = (q - i).astype(np.float32); i %= n; j = (i + 1) % n; t = self.layers[layer]
        x0, y0, z0 = i[..., 0], i[..., 1], i[..., 2]; x1, y1, z1 = j[..., 0], j[..., 1], j[..., 2]; fx, fy, fz = f[..., 0], f[..., 1], f[..., 2]
        a = t[x0, y0, z0] * (1 - fx) + t[x1, y0, z0] * fx; b = t[x0, y1, z0] * (1 - fx) + t[x1, y1, z0] * fx; c = t[x0, y0, z1] * (1 - fx) + t[x1, y0, z1] * fx; d = t[x0, y1, z1] * (1 - fx) + t[x1, y1, z1] * fx
        return (a * (1 - fy) + b * fy) * (1 - fz) + (c * (1 - fy) + d * fy) * fz


grow = lambda t, k: 1 - np.exp(-max(t, 0) / k)
smooth = lambda a, b, v: (lambda q: q * q * (3 - 2 * q))(np.clip((v - a) / (b - a), 0, 1))
def melt(a, b, k):  # the larger of the two, with a soft seam
    h = np.clip(.5 + .5 * (a - b) / k, 0, 1); return b * (1 - h) + a * h + k * h * (1 - h)


class Mushroom:
    box = (25, 25, 25.5)

    def __init__(self, res):
        self.h = self.box[0] / res; self.noise = Noise(); nx, ny, nz = (int(round(s / self.h)) for s in self.box)
        x, y, z = ((np.arange(n) + .5) * self.h for n in (nx, ny, nz)); x = x - self.box[0] / 2; y = y - self.box[1] / 2
        self.X, self.Y, self.Z = (a.astype(np.float32) for a in np.meshgrid(x, y, z, indexing="ij")); self.R = np.hypot(self.X, self.Y); self.origin = (-self.box[0] / 2, -self.box[1] / 2, 0)

    def at(self, t):
        """Smoke and fire at the time t, as two blocks of numbers."""
        X, Y, Z, R, noise = self.X, self.Y, self.Z, self.R, self.noise
        # ----- the curves
        ball = 3.5 * grow(t, .022)                                      # the first fireball
        high = 1.0 + 13.6 * grow(t - .015, .30) ** 1.15 + 1.6 * t       # height of the rolling ring
        ring = 5.0 * grow(t - .03, .24) + .9 * t                        # its radius
        tube = ball * .92 + .75 * grow(t - .05, .3)                     # its thickness
        roll = 5.2 * grow(t - .01, .30) + .9 * t                        # how far it has turned
        # ----- cap: the ring with a dome above it
        dr, dz = R - ring, (Z - high) / .86; rho = np.hypot(dr, dz) / tube; cap = 1 - rho
        wide = ring + tube * .80; dome = 1 - np.sqrt((R / wide) ** 2 + ((Z - high - tube * .12) / (tube * np.where(Z > high, 1.12, .42))) ** 2); cap = melt(cap, dome, .22)
        # ----- stem
        climb = np.clip((Z) / max(high, .1), 0, 1.2); stand = smooth(.02, .10, t); thin = 1.45 + .75 * grow(t, .3)
        foot = 2.9 * np.exp(-Z / 1.7) * (1 + .4 * t); throat = 2.1 * smooth(.55, 1.05, climb) * smooth(.05, .3, t); r_stem = (thin + foot + throat) * stand + 1e-3
        stem = (1 - R / r_stem) * (r_stem / 3.2); stem = np.where(Z > high + tube * .3, -9, stem)
        # ----- dust on the ground
        out = 2.6 + 7.4 * grow(t, .22); low = .95 + 1.35 * grow(t, .4); skirt = (1 - np.sqrt(((R - out * .86) / (1.7 + 1.5 * t)) ** 2 + (Z / low) ** 2)) * .55 * smooth(0, .03, t)
        rough = melt(melt(cap, stem, .10), skirt, .08); near = (rough > -.62)
        # ----- lumps; they turn with the ring, climb with the stem and creep outwards with the dust
        idx = np.nonzero(near); x, y, z, r = X[idx], Y[idx], Z[idx], R[idx]; u = rough[idx]; c, s, k = cap[idx], stem[idx], skirt[idx]
        turn = np.arctan2(dz[idx], dr[idx]) + roll * .85; away = 3.4 * rho[idx] ** .5;  # no shear between the layers, or the balls would be drawn out into leaves
        ex, ey = x / np.maximum(r, 1e-3), y / np.maximum(r, 1e-3); ref = 5.2 + away * np.cos(turn)
        rolled = np.stack([ex * ref, ey * ref, away * np.sin(turn)], -1)
        # near the axis the ring's own coordinates run together in one point, so the top of the dome gets plain ones that spread outwards
        wider = 1 / (1.0 + .9 * grow(t - .03, .35)); top = np.stack([x * wider * 1.25, y * wider * 1.25, (z - high) * .8 - .42 * roll], -1); edge = smooth(.30, .85, r / max(ring + .35 * tube, .5))[:, None]
        spin = 1.3 * t + z * .05; sx, sy = x * np.cos(spin) - y * np.sin(spin), x * np.sin(spin) + y * np.cos(spin); up = 15 * grow(t, .34)
        lifted = np.stack([sx * 1.5, sy * 1.5, (z - up) * .62], -1); crept = np.stack([x * (1 - .55 * out / 10) + ex * 2, y * (1 - .55 * out / 10) + ey * 2, z * 1.1 - 3 * t], -1)
        m = np.exp(np.stack([c, s, k], -1) * 14); m /= m.sum(-1, keepdims=True)
        rest = lifted * m[..., 1:2] + crept * m[..., 2:]
        def puffs(layer, shift=0.0):  # two sets of coordinates are blended by their result, never by their place, or the balls would smear
            a, b = noise(rolled * m[..., :1] + rest, layer, shift=shift), noise(top * m[..., :1] + rest, layer, shift=shift); e = edge[:, 0]; return a * e + b * (1 - e)
        big, mid, small, fine = puffs(0), puffs(1, .31), puffs(2, .57), puffs(3, .13)
        lumps = .56 * (big - .60) + .34 * (mid - .60) + .17 * (small - .60) + .08 * (fine - .60)
        amount = m[..., 0] * (.62 + .75 * grow(t, .1)) + m[..., 1] * .52 + m[..., 2] * .62
        old = smooth(.55, 1.0, t); hold = m[..., 0] + .35 * m[..., 1] + .5 * m[..., 2]; v = u + lumps * amount - (.34 * old * (1 - big) + .10 * old) * hold
        solid = smooth(0, .11, v); fade = m[..., 0] + m[..., 1] * (.92 - .45 * old) + m[..., 2] * (.62 * (1 - smooth(.25, .95, t)))
        smoke = solid * fade * (1 - .45 * old)
        # ----- heat: first everywhere, then only between the lumps, on the underside of the cap and in the upper stem
        gap = np.clip(1.25 - .95 * big - .50 * mid - .15 * small, 0, 1); below = .5 - .5 * np.clip((z - high) / max(tube, .1), -1, 1); inner = np.exp(-((r - ring * .55) / (tube * 1.1)) ** 2)
        first = np.exp(-(t / .055) ** 1.4); crack = np.exp(-(t / .22) ** 1.5); glow = np.exp(-(t / .34) ** 2)
        heat = first * 1.25 + crack * smooth(.10, .62, gap) * 1.05 + glow * below * inner * smooth(.05, .5, gap + .25) * .75
        heat *= m[..., 0] + m[..., 1] * .55 * smooth(.25, .9, z / max(high, .1)) + m[..., 2] * .12 * first; heat *= smooth(0, .2, v + .05)
        D, F = np.zeros_like(X), np.zeros_like(X); D[idx] = smoke; F[idx] = np.clip(heat, 0, 1.6)
        soft = smooth(0, 1.6, self.box[2] - Z) * smooth(0, 1.2, self.box[0] / 2 - np.maximum(np.abs(X), np.abs(Y))); return D * soft, F * soft
