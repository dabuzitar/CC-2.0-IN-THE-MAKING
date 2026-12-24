"""
Turns photographed surfaces into the detail that buildings wear: concrete, asphalt, sheet metal, brick, plaster, gravel, grass, soil, cloth, wood, roof tiles.

    python -I pipeline/textures/make_surfaces.py tools/surfaces game/textures/surface

The photographs come from ambientCG.com (CC0, free for every use). Each one lies in a folder of its own in tools/surfaces.
<name>.webp    colour compared with its own average (half grey = unchanged), so that a recipe still chooses the paint
<name>_n.webp  red, green = direction of the surface, blue = roughness compared with the average, alpha = height
To use your own, put two pictures with the same names into game/custom/textures/surface.
"""

import glob, os, sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ambient import fetch

N = 512
PARTS = ("_Color", "_NormalGL", "_Roughness", "_Displacement")
# name in the game: (photograph, how much of its colour, how strong its relief)
SURFACES = {
    "cast": ("Concrete034", 1.6, 1.0),
    "worn": ("Concrete036", 1.0, 1.0),
    "board": ("Concrete048", 1.2, 1.0),
    "asphalt": ("Asphalt031", 0.8, 0.9),
    "sheet": ("CorrugatedSteel005", 1.0, 0.0),
    "brick": ("Bricks085", 0.6, 1.0),
    "plaster": ("PaintedPlaster017", 1.5, 1.0),
    "gravel": ("Gravel041", 1.0, 1.0),
    "turf": ("Grass004", 1.0, 1.0),
    "soil": ("Ground103", 1.5, 1.0),
    "cloth": ("Fabric066", 1.4, 1.0),
    "planks": ("Planks021", 1.0, 1.0),
    "tiles": ("RoofingTiles012B", 0.32, 1.0),
    "shingles": ("RoofingTiles003", 0.35, 1.0),
}


def smooth(v, radius):
    """Soft picture of a seamless tile."""
    f = np.fft.fftfreq(N)
    k = np.exp(-2 * (np.pi * radius) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))
    return np.fft.ifft2(np.fft.fft2(v) * k).real


def read(root, asset, part, mode):
    found = glob.glob(os.path.join(root, asset, f"*_{part}.jpg"))
    return np.asarray(Image.open(found[0]).convert(mode).resize((N, N), Image.LANCZOS), np.float32) / 255 if found else None


def main(root, out):
    os.makedirs(out, exist_ok=True)
    for name, (asset, colour, relief) in SURFACES.items():
        fetch(root, asset, PARTS)
        c = read(root, asset, "Color", "RGB") ** 2.2
        # very large stains would show the tile, so the average is taken from the surroundings and only partly removed
        broad = np.stack([smooth(c[..., i], N / 5) for i in range(3)], -1)
        ratio = c / (broad * 0.65 + c.mean((0, 1)) * 0.35)
        ratio = 1 + (ratio - 1) * colour
        Image.fromarray((np.clip(ratio * 0.5, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, name + ".webp"), quality=90)
        n = read(root, asset, "NormalGL", "RGB")
        r = read(root, asset, "Roughness", "L")
        h = read(root, asset, "Displacement", "L")
        n = np.full((N, N, 3), 0.5, np.float32) if n is None else n
        r = np.full((N, N), 0.5, np.float32) if r is None else np.clip(0.5 + (r - r.mean()), 0, 1)
        h = np.full((N, N), 0.5, np.float32) if h is None else (h - h.min()) / max(1e-3, h.max() - h.min())
        d = np.dstack([0.5 + (n[..., 0] - 0.5) * relief, 0.5 + (n[..., 1] - 0.5) * relief, r, h])
        Image.fromarray((np.clip(d, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, name + "_n.webp"), quality=92, exact=True)
        print(name, "from", asset)


main(sys.argv[1], sys.argv[2])
