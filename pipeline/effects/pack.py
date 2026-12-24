"""
Turns the simulated pictures of one effect into the sheet the game uses.

    python pack.py <work folder> <recipe> <game folder> [--frame=384]

Written files, all replaceable:
    textures/fx/<recipe>.webp        8 x 8 pictures: light from above, heat, light from the side, opacity
    textures/fx/<recipe>_flow.png    where every spot moves until the next picture; the game uses it for smooth slow motion
    textures/fx/sheets.json          size, foot point and timing of every sheet
"""

import glob, json, os, sys

os.environ["OPENCV_IO_ENABLE_OPENEXR"] = "1"
import cv2
import numpy as np
from PIL import Image

work, name, game = sys.argv[1:4]
opt = dict(a[2:].split("=") for a in sys.argv[4:] if a.startswith("--"))
FRAME = int(opt.get("frame", 384))
FLOW = 64
info = json.load(open(os.path.join(work, "info.json")))
raw = [cv2.imread(f, cv2.IMREAD_UNCHANGED).astype(np.float32) for f in sorted(glob.glob(os.path.join(work, "f*.exr")))]
if len(raw) < 16:
    sys.exit(f"{name}: only {len(raw)} pictures")
# the renderer leaves grain in thin smoke; colours are still multiplied with the opacity here, so a slight blur is safe
raw = [cv2.GaussianBlur(np.nan_to_num(r), (0, 0), 0.8 * r.shape[0] / 512) for r in raw]

if info["loop"]:
    n = len(raw) * 8 // 9
    over = len(raw) - n
    raw = [raw[i] if i >= over else raw[i] * (i / over) + raw[n + i] * (1 - i / over) for i in range(n)]

S = raw[0].shape[0]
q = (np.arange(S) + 0.5) / S * 2 - 1
X, Y = np.meshgrid(np.abs(q), np.abs(q))
smooth = lambda v: v * v * (3 - 2 * v)
rim = smooth(np.clip((1 - np.maximum(X, Y)) / 0.13, 0, 1))  # nothing may end at the edge of the picture
solid = [r[..., 3] > 0.5 for r in raw]
pick = lambda c: np.concatenate([r[..., c][m] / r[..., 3][m] for r, m in zip(raw, solid) if m.any()])
top, side = np.percentile(pick(2), 99.3), np.percentile(pick(0), 99.3)
burning = np.concatenate([(r[..., 1] / np.maximum(r[..., 3], 0.05))[r[..., 3] > 0.1] for r in raw[: len(raw) // 3]])
hot = np.percentile(burning, 90) if info["fire"] else 1
frames, grey = [], []
for r in raw:
    a = np.clip(r[..., 3], 0, 1)
    k = 1 / np.maximum(a, 0.03)
    t, s = np.clip(r[..., 2] * k / top, 0, 1), np.clip(r[..., 0] * k / side, 0, 1)
    h = 1 - np.exp(-np.maximum(r[..., 1], 0) * k / hot * 2.2) if info["fire"] else np.zeros_like(a)
    # spread the light into the empty surroundings, so that no dark rims appear when the picture gets smaller
    w = np.clip(a * 6, 0, 1)
    blur = cv2.GaussianBlur(np.dstack([t * w, h * w, s * w, w]), (0, 0), S / 40)
    fill = blur[..., :3] / np.maximum(blur[..., 3:], 0.02)
    w = w[..., None]
    rgb = np.dstack([t, h, s]) * w + np.where(blur[..., 3:] > 0.02, fill, [0.7, 0, 0.7]) * (1 - w)
    rgb[..., 0], rgb[..., 2] = np.sqrt(np.clip(rgb[..., 0], 0, 1)), np.sqrt(np.clip(rgb[..., 2], 0, 1))  # more steps in the dark parts
    out = np.dstack([rgb, a * rim]).astype(np.float32)
    frames.append(np.clip(cv2.resize(out, (FRAME, FRAME), interpolation=cv2.INTER_AREA), 0, 1))
    grey.append((np.clip(cv2.resize(a * (0.35 + 0.4 * t + 0.5 * h), (256, 256), interpolation=cv2.INTER_AREA), 0, 1) * 255).astype(np.uint8))

grid = 4 if info["times"] else 8
frames = frames[: grid * grid]
sheet = np.concatenate([np.concatenate(frames[y * grid : (y + 1) * grid], 1) for y in range(grid)], 0)
folder = os.path.join(game, "textures", "fx")
os.makedirs(folder, exist_ok=True)
Image.fromarray((sheet * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, name + ".webp"), quality=90, method=5, exact=True, alpha_quality=95)

spread = 0.0
if grid == 8:
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    flows = []
    for i in range(64):
        a, b = grey[i], grey[(i + 1) % 64 if info["loop"] else min(63, i + 1)]
        f = dis.calc(a, b, None)
        w = cv2.GaussianBlur((np.maximum(a, b) > 6).astype(np.float32), (0, 0), 5)[..., None]
        f = cv2.GaussianBlur(f * w, (0, 0), 2.2) / 256
        flows.append(cv2.resize(f, (FLOW, FLOW), interpolation=cv2.INTER_AREA))
    spread = float(np.percentile(np.abs(np.stack(flows)), 99.8)) + 1e-4
    flat = [np.clip(f / spread * 0.5 + 0.5, 0, 1) for f in flows]
    big = np.concatenate([np.concatenate(flat[y * 8 : (y + 1) * 8], 1) for y in range(8)], 0)
    Image.fromarray((np.dstack([big, np.zeros(big.shape[:2])]) * 255 + 0.5).astype(np.uint8)).save(
        os.path.join(folder, name + "_flow.png"), optimize=True
    )

path = os.path.join(folder, "sheets.json")
sheets = json.load(open(path)) if os.path.exists(path) else {}
sheets[name] = {"foot": round(info["foot"], 4), "pace": info["pace"], "loop": info["loop"], "flow": round(spread, 5)}
json.dump(dict(sorted(sheets.items())), open(path, "w", newline="\n"), indent=1)
print(
    f"SHEET {name}: {len(frames)} pictures, {os.path.getsize(os.path.join(folder, name + '.webp')) // 1024} kB, fastest motion {spread:.3f}, light {top:.2f}/{side:.2f}, heat {hot:.2f}"
)
