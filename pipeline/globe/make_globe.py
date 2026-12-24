"""Draws the planet of the menu: python make_globe.py <countries.geojson> <game folder>

The outlines come from Natural Earth, which is in the public domain. They are bent by smooth random
fields first, so the coastlines and borders of this world are its own. Results in game/globe:
  ids.png      number of the country in red + green, distance to the nearest border in blue
  map.webp     colours of land and sea, alpha = land
  places.json  number, position and size of every country
"""

import json, re, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

W, H = 4096, 2048
SRC = 2  # the outlines are drawn larger than the result
HERE = Path(__file__).parent
OWN_CODES = {"KOS": "XKX", "PSX": "PSE", "SDS": "SSD", "SOL": "SOM", "CYN": "CYP", "ALD": "FIN"}
OVERSEAS = {"DN1": "DNK", "US1": "USA", "GB1": "GBR", "FR1": "FRA", "NL1": "NLD", "AU1": "AUS", "NZ1": "NZL", "FI1": "FIN", "CH1": "CHN"}
MISSING = {"SMR": (43.94, 12.46), "TUV": (-8.5, 179.2), "VAT": (41.9, 12.45), "NRU": (-0.53, 166.9), "MCO": (43.74, 7.42), "KIR": (1.4, 173.0)}
BEND = 1.75  # how far this world is bent away from the real one: 0 = real map, 1 = slightly, 2.5 = hardly recognisable
ISLANDS_AT_LEAST, INLAND_AT_LEAST = 7.5, 5.0  # radius in points, so that tiny states can be clicked


def smooth(rng, shape, cells):
    """Random waves that fit together at the left and right edge."""
    h, w = shape
    gy, gx = max(2, cells // 2), cells
    grid = rng.random((gy + 3, gx)) * 2 - 1
    y, x = np.linspace(0, gy, h, endpoint=False), np.linspace(0, gx, w, endpoint=False)
    yi, xi = y.astype(int), x.astype(int)
    fy, fx = y - yi, x - xi
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    a = grid[yi][:, xi] * (1 - fx) + grid[yi][:, (xi + 1) % gx] * fx
    b = grid[yi + 1][:, xi] * (1 - fx) + grid[yi + 1][:, (xi + 1) % gx] * fx
    return (a * (1 - fy)[:, None] + b * fy[:, None]).astype(np.float32)


def ball(rng, shape, size):
    """Random waves on the surface of the ball itself, so nothing is stretched at the poles. size = waves around the planet."""
    h, w = shape
    f = size / np.pi / 2
    n = int(np.ceil(2 * f)) + 3
    grid = rng.random((n, n, n)).astype(np.float32) * 2 - 1
    lat = (0.5 - (np.arange(h) + 0.5) / h) * np.pi
    lon = ((np.arange(w) + 0.5) / w * 2 - 1) * np.pi
    p = [np.outer(np.cos(lat), np.sin(lon)), np.repeat(np.sin(lat)[:, None], w, 1), np.outer(np.cos(lat), np.cos(lon))]
    i, k = [], []
    for a in p:
        a = (a + 1) * f
        j = a.astype(np.int32)
        u = (a - j).astype(np.float32)
        i.append(j)
        k.append(u * u * (3 - 2 * u))
    out = np.zeros(shape, np.float32)
    for x in (0, 1):
        for y in (0, 1):
            for z in (0, 1):
                out += grid[i[0] + x, i[1] + y, i[2] + z] * (k[0] if x else 1 - k[0]) * (k[1] if y else 1 - k[1]) * (k[2] if z else 1 - k[2])
    return out


def blur(a, r):
    """Fast box blur, applied three times, wraps around the planet."""
    for _ in range(3):
        p = np.concatenate([a[:, -r - 1 :], a, a[:, :r]], 1).cumsum(1, dtype=np.float64)
        a = ((p[:, 2 * r + 1 :] - p[:, : -2 * r - 1]) / (2 * r + 1)).astype(np.float32)
        p = np.concatenate([np.repeat(a[:1], r + 1, 0), a, np.repeat(a[-1:], r, 0)], 0).cumsum(0, dtype=np.float64)
        a = ((p[2 * r + 1 :] - p[: -2 * r - 1]) / (2 * r + 1)).astype(np.float32)
    return a


def near(mask, reach):
    """Distance to the nearest marked point, up to a limit."""
    d = np.where(mask, 0, reach).astype(np.float32)
    for _ in range(int(reach)):
        old = d
        for dy, dx, c in ((0, 1, 1), (0, -1, 1), (1, 0, 1), (-1, 0, 1), (1, 1, 1.414), (1, -1, 1.414), (-1, 1, 1.414), (-1, -1, 1.414)):
            s = np.roll(old, dx, 1)
            if dy:
                s = np.roll(s, dy, 0)
                s[0 if dy > 0 else -1] = reach
            d = np.minimum(d, s + c)
    return np.minimum(d, reach)


def main(source, game):
    shapes = json.loads((HERE / "shapes.json").read_text())
    countries = {}
    for f in Path(game, "data/countries").rglob("*.json"):
        got = json.loads(re.sub(r"^\s*//.*$", "", f.read_text("utf8"), flags=re.M))
        for c in got if isinstance(got, list) else [got]:
            countries[c["id"]] = c
    biomes = {}
    for f in Path(game, "data/biomes").rglob("*.json"):
        got = json.loads(re.sub(r"^\s*//.*$", "", f.read_text("utf8"), flags=re.M))
        for b in got if isinstance(got, list) else [got]:
            biomes[b["id"]] = b
    ids = {c: i + 1 for i, c in enumerate(sorted(countries))}
    by_code = {code: ids[c] for c, code in shapes.items()}

    # draw all outlines, large areas first so that enclaves stay visible
    img = Image.new("I", (W * SRC, H * SRC), 0)
    draw = ImageDraw.Draw(img)
    rings = []
    for f in json.loads(Path(source).read_text("utf8"))["features"]:
        p = f["properties"]
        code = p.get("ADM0_A3", "")
        code = OWN_CODES.get(code, code)
        if code not in by_code:
            code = p.get("ISO_A3_EH", "")
        if code not in by_code:
            code = OVERSEAS.get(p.get("SOV_A3", ""), "")
        number = by_code.get(code, 5000)  # 5000: land that belongs to nobody
        g = f["geometry"]
        for poly in g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]:
            for k, ring in enumerate(poly):
                pts = [((x + 180) / 360 * W * SRC, (90 - y) / 180 * H * SRC) for x, y, *_ in ring]
                xs, ys = [q[0] for q in pts], [q[1] for q in pts]
                rings.append(((max(xs) - min(xs)) * (max(ys) - min(ys)), k > 0, number, pts))
    rings.sort(key=lambda r: -r[0])
    for _, hole, number, pts in rings:
        draw.polygon(pts, fill=0 if hole else number)
    src = np.asarray(img).astype(np.int32)

    # bend the world
    rng = np.random.default_rng(2031)
    lat = (0.5 - (np.arange(H) + 0.5) / H) * np.pi
    calm = np.clip(np.cos(lat) * 1.6, 0.12, 1)[:, None]  # less movement near the poles
    dx = (
        BEND
        * (smooth(rng, (H, W), 14) * 3.1 + smooth(rng, (H, W), 34) * 1.5 + smooth(rng, (H, W), 130) * 0.42 + smooth(rng, (H, W), 420) * 0.14)
        * calm
    )
    dy = (
        BEND
        * (smooth(rng, (H, W), 12) * 2.6 + smooth(rng, (H, W), 34) * 1.3 + smooth(rng, (H, W), 130) * 0.42 + smooth(rng, (H, W), 420) * 0.14)
        * calm
    )
    X, Y = np.meshgrid(np.arange(W), np.arange(H))
    sx = np.round((X + 0.5 + dx / 360 * W) * SRC).astype(int) % (W * SRC)
    sy = np.clip(np.round((Y + 0.5 + dy / 180 * H) * SRC).astype(int), 0, H * SRC - 1)
    world = src[sy, sx]

    # make sure that every country can be found
    def moved(la, lo):
        """Where a point of the real world lies on the bent map."""
        x, y = (lo + 180) / 360 * W, (90 - la) / 180 * H
        qx, qy = x, y
        for _ in range(12):
            i, j = int(np.clip(qy, 0, H - 1)), int(qx) % W
            qx, qy = x - dx[i, j] / 360 * W, y - dy[i, j] / 180 * H
        return qx % W, np.clip(qy, 2, H - 3)

    area = np.bincount(world.ravel().clip(0, 5000), minlength=5001)
    centre = {}
    full = np.bincount(src.ravel().clip(0, 5000), minlength=5001)
    ys, xs = np.nonzero((src > 0) & (src < 5000))
    v = src[ys, xs]
    for c, n in ids.items():
        code = shapes[c]
        if full[n]:
            m = v == n
            # one of its own points close to the middle
            mx, my = np.median(xs[m]), np.median(ys[m])
            k = np.argmin((xs[m] - mx) ** 2 + (ys[m] - my) ** 2)
            centre[c] = moved(90 - ys[m][k] / SRC / H * 180, xs[m][k] / SRC / W * 360 - 180)
        elif code in MISSING:
            centre[c] = moved(*MISSING[code])
        else:
            print("no outline for", c, code)
    for c, (cx, cy) in centre.items():
        n = ids[c]
        around = world[int(np.clip(cy - 12, 0, H - 1)) : int(cy + 13), np.arange(int(cx) - 12, int(cx) + 13) % W]
        island = np.mean((around == 0) | (around == n)) > 0.7
        want = ISLANDS_AT_LEAST if island else INLAND_AT_LEAST
        if area[n] >= want * want * 3.1:
            continue
        r = int(want + 3)
        for yy in range(int(cy) - r, int(cy) + r + 1):
            if not 0 <= yy < H:
                continue
            for xx in range(int(cx) - r, int(cx) + r + 1):
                a = np.arctan2(yy - cy, xx - cx)
                stretch = max(0.35, np.cos((0.5 - yy / H) * np.pi))
                wob = want * (1 + 0.22 * np.sin(3 * a + n) + 0.12 * np.sin(5 * a + 2.0 * n))
                if ((xx - cx) * stretch) ** 2 + (yy - cy) ** 2 < wob * wob:
                    world[yy, xx % W] = n
    area = np.bincount(world.ravel().clip(0, 5000), minlength=5001)
    lost = [c for c, n in ids.items() if area[n] == 0]
    if lost:
        print("LOST", lost)

    land = world > 0
    own = np.where(world < 5000, world, 0)
    # borders: a point whose neighbour belongs to someone else
    edge = (np.roll(world, 1, 1) != world) | (np.roll(world, -1, 1) != world)
    edge[1:] |= world[1:] != world[:-1]
    edge[:-1] |= world[1:] != world[:-1]
    dist = near(edge, 16) / 16
    out = np.zeros((H, W, 3), np.uint8)
    out[..., 0] = own & 255
    out[..., 1] = own >> 8
    out[..., 2] = np.round(dist * 255)
    folder = Path(game, "globe")
    folder.mkdir(exist_ok=True)
    (folder / ".gdignore").touch()
    Image.fromarray(out).save(folder / "ids.png", optimize=True)

    # colours: climate of each country, mixed softly across the borders
    table = np.zeros((5001, 3), np.float32)
    table[5000] = (0.55, 0.56, 0.5)
    hexa = lambda s: np.array([int(s[i : i + 2], 16) / 255 for i in (1, 3, 5)], np.float32)
    for c, n in ids.items():
        table[n] = hexa(biomes[countries[c]["biome"]]["mapColor"])
    n1, n2, n3 = ball(rng, (H, W), 60), ball(rng, (H, W), 200), ball(rng, (H, W), 700)
    paint = table[world]
    # cold countries are green in the south: grass, then pine forest, then tundra, and snow only in the far north
    cold = np.zeros(5001, bool)
    cold[[n for c, n in ids.items() if countries[c]["biome"] == "arctic"]] = True
    where = np.nonzero(cold[world])
    north = np.abs(90 - (where[0] + 0.5) / H * 180) + n1[where] * 4 + n2[where] * 2
    steps = [(46, "#7f9b52"), (53, "#4f7d45"), (60, "#5c7a50"), (66, "#a3ab8c"), (71, "#dde7ee")]
    paint[where] = np.stack([np.interp(north, [d for d, _ in steps], [hexa(h)[k] for _, h in steps]) for k in range(3)], -1)
    mask = blur(land.astype(np.float32), 14) + 1e-4
    color = np.stack([blur(paint[..., k] * land, 14) / mask for k in range(3)], -1)
    ridge = sum(k * (1 - np.abs(ball(rng, (H, W), n)) * 1.7).clip(0, 1) ** 2 for n, k in ((110, 0.40), (230, 0.33), (480, 0.27)))
    belts = np.clip(ball(rng, (H, W), 26) * 1.5 + ball(rng, (H, W), 11) * 0.7 + 0.1, 0, 1)
    high = np.clip(ridge * 1.25 - 0.42, 0, 1) * (0.18 + 0.82 * belts) * np.clip(near(~land, 16) / 16, 0, 1)
    slope = np.roll(high, 2, 1) - np.roll(high, -2, 1) + np.roll(high, 2, 0) - np.roll(high, -2, 0)
    color = color * (1 + n2[..., None] * 0.14 + n3[..., None] * 0.12)
    color += (np.array([0.50, 0.44, 0.36]) - color) * (high * 0.6)[..., None]
    color *= (1 + np.clip(slope * 1.5, -0.4, 0.4))[..., None]
    deg = np.abs(90 - (Y + 0.5) / H * 180) + n1 * 5 + n2 * 3
    snow = np.clip((deg - 61) / 9, 0, 1) + np.clip(high * 2.2 - 1.25 + (deg - 25) / 130, 0, 1)
    color += (np.array([0.93, 0.96, 1.0]) - color) * np.clip(snow, 0, 1)[..., None]
    shore = blur(land.astype(np.float32), 9)
    shelf = blur(land.astype(np.float32), 40)
    deep, mid, light = np.array([0.018, 0.070, 0.165]), np.array([0.030, 0.165, 0.300]), np.array([0.110, 0.420, 0.520])
    sea = deep + (mid - deep) * np.clip(shelf * 2.4 + n1 * 0.2 + 0.1, 0, 1)[..., None]
    sea = sea + (light - sea) * np.clip(shore * 1.9 - 0.08, 0, 1)[..., None]
    ice = np.clip((deg - 72) / 4, 0, 1)
    sea = sea + (np.array([0.86, 0.92, 0.97]) - sea) * ice[..., None]
    soft = blur(land.astype(np.float32), 1)[..., None]
    rgb = np.clip(sea * (1 - soft) + color * soft, 0, 1)
    rgba = np.dstack([rgb, np.clip(land.astype(np.float32), 0, 1)])
    Image.fromarray(np.round(rgba * 255).astype(np.uint8)).save(
        folder / "map.webp", quality=88, method=4, exact=True
    )  # exact: keep the colours of the sea, where alpha is 0

    # lights of the cities: clusters of small dots, more of them in strong countries
    night = np.zeros((H, W), np.float32)
    for c, n in ids.items():
        yy, xx = np.nonzero(world == n)
        power = countries[c]["power"]
        cold = np.clip((66 - np.abs(90 - (yy + 0.5) / H * 180)) / 14, 0.02, 1)
        weight = cold * (0.35 + 0.65 * (dist[yy, xx] < 0.6)) * (1 - high[yy, xx]) ** 2
        towns = min(int(3 + np.sqrt(area[n]) * (0.10 + power * 0.07)), 90)
        for k in rng.choice(len(yy), towns, p=weight / weight.sum()):
            spread = rng.random() ** 2 * (3 + power * 2.2) + 1.2
            m = int(6 + spread * 7)
            py, px = np.round(yy[k] + rng.normal(0, spread, m)).astype(int), np.round(xx[k] + rng.normal(0, spread, m)).astype(int) % W
            ok = (py >= 0) & (py < H)
            py, px = py[ok], px[ok]
            ok = land[py, px]
            np.maximum.at(night, (py[ok], px[ok]), rng.random(ok.sum()) ** 1.5 * 0.8 + 0.2)
    night = np.clip(night * 0.75 + blur(night, 1) * 2.2 + blur(night, 4) * 1.6, 0, 1)
    Image.fromarray(np.round(night * 255).astype(np.uint8)).save(folder / "lights.webp", quality=82, method=4)

    # middle of the largest part of every country
    places = {}
    for c, n in ids.items():
        m = world == n
        yy, xx = np.nonzero(m)
        cx, cy = centre[c]
        rel = (xx - cx + W / 2) % W - W / 2
        # the point that is furthest from the border, but not too far from the middle
        score = dist[yy, xx] * 16 - np.hypot(rel * np.cos((0.5 - yy / H) * np.pi), yy - cy) * 0.12
        k = int(np.argmax(score))
        size = np.sqrt(np.sum(np.cos((0.5 - yy / H) * np.pi)) / np.pi) * 360 / W
        places[c] = {
            "index": n,
            "lat": round(90 - (yy[k] + 0.5) / H * 180, 3),
            "lon": round((xx[k] + 0.5) / W * 360 - 180, 3),
            "size": round(float(size), 2),
        }
    (folder / "places.json").write_text(json.dumps(places, indent=0))
    print("globe:", len(places), "countries, smallest", min(places, key=lambda c: area[ids[c]]), int(min(area[n] for n in ids.values())), "points")


main(sys.argv[1], sys.argv[2])
