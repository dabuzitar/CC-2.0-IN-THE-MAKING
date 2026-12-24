"""
Building blocks for every 3D model in the game. Runs inside Blender (see build_models.py).

Directions: +X is forward, +Z is up, 1 unit is 1 metre.
Every face carries its material in vertex data, so all models share one material in the game:
  colour RGB   base colour (sRGB numbers, as in a paint program)
  colour A     0 = plain, 0.04 = ribbed sheet metal, 0.07 = concrete with joints, 0.10 = small panels (aircraft, missiles),
               0.115 = large plates (ships), 0.25 = wall with windows, 0.5 = camouflage of the army, 0.75 = glass wall, 1 = team colour,
               photographed surfaces of buildings: 0.13 = concrete, 0.145 = concrete with the marks of boards, 0.16 = asphalt,
               0.175 = brick, 0.19 = plaster, 0.205 = gravel
  UV 1         metallic, roughness
  UV 2         glow, ambient shadow
"""

import bpy, bmesh, math, random
from contextlib import contextmanager
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

PLAIN, SHEET, BLOCK, PANEL, PLATE, CAMO, TEAM = 0.0, 0.04, 0.07, 0.10, 0.115, 0.5, 1.0
CAST, BOARD, ASPHALT, BRICK, PLASTER, GRAVEL = 0.13, 0.145, 0.16, 0.175, 0.19, 0.205
TURF, SOIL, CLOTH, PLANKS = 0.2125, 0.2185, 0.2245, 0.2305
NET, SHINGLES, TILES = 0.42, 0.385, 0.2365
# house fronts with windows drawn by the shader, one bay 2.4 m wide and one floor 3.2 m high
FACADE, OLD, BRICKWORK, PANEL_BLOCK, RIBBON = 0.25, 0.28, 0.31, 0.34, 0.36
FINS, GLASS, BANDS = 0.70, 0.75, 0.80
# name: (red, green, blue, kind, metallic, roughness, glow)
PAINT = {
    "camo": (0.78, 0.78, 0.78, CAMO, 0.05, 0.62, 0),
    "camo2": (0.60, 0.60, 0.60, CAMO, 0.05, 0.66, 0),
    "camo3": (0.92, 0.92, 0.92, CAMO, 0.05, 0.6, 0),
    "team": (0.95, 0.95, 0.95, TEAM, 0.1, 0.45, 0),
    "team2": (0.65, 0.65, 0.65, TEAM, 0.1, 0.5, 0),
    "steel": (0.42, 0.44, 0.46, PLAIN, 0.75, 0.42, 0),
    "dark": (0.10, 0.105, 0.11, PLAIN, 0.3, 0.6, 0),
    "gun": (0.17, 0.18, 0.19, PLAIN, 0.7, 0.38, 0),
    "rubber": (0.055, 0.055, 0.06, PLAIN, 0, 0.9, 0),
    "track": (0.13, 0.12, 0.11, PLAIN, 0.45, 0.7, 0),
    "chrome": (0.72, 0.74, 0.76, PLAIN, 0.95, 0.2, 0),
    "glass": (0.05, 0.09, 0.13, PLAIN, 0.5, 0.08, 0),
    "canopy": (0.16, 0.13, 0.05, PLAIN, 0.8, 0.08, 0),
    "lamp": (1, 0.93, 0.75, PLAIN, 0, 0.3, 1.6),
    "red_lamp": (1, 0.12, 0.08, PLAIN, 0, 0.3, 2.2),
    "green_lamp": (0.2, 1, 0.45, PLAIN, 0, 0.3, 1.8),
    "screen": (0.25, 0.75, 1, PLAIN, 0, 0.3, 1.4),
    "engine": (1, 0.45, 0.12, PLAIN, 0, 0.5, 2.6),
    "window": (0.10, 0.14, 0.19, PLAIN, 0.45, 0.12, 0.5),
    "concrete": (0.56, 0.55, 0.52, CAST, 0, 0.86, 0),
    "concrete2": (0.43, 0.43, 0.42, CAST, 0, 0.88, 0),
    "asphalt": (0.17, 0.17, 0.18, ASPHALT, 0, 0.92, 0),
    "line": (0.86, 0.86, 0.82, PLAIN, 0, 0.7, 0),
    "yellow": (0.89, 0.66, 0.10, PLAIN, 0, 0.6, 0),
    "hazard": (0.84, 0.36, 0.08, PLAIN, 0, 0.6, 0),
    "white": (0.86, 0.87, 0.87, PLAIN, 0.05, 0.5, 0),
    "grey": (0.52, 0.54, 0.56, PLAIN, 0.1, 0.6, 0),
    "navy": (0.40, 0.45, 0.50, PLAIN, 0.2, 0.52, 0),
    "navy2": (0.28, 0.32, 0.36, PLAIN, 0.2, 0.6, 0),
    "wood": (0.36, 0.24, 0.14, PLANKS, 0, 0.82, 0),
    "sandbag": (0.47, 0.42, 0.33, CLOTH, 0, 0.95, 0),
    "brick": (0.47, 0.25, 0.18, BRICK, 0, 0.88, 0),
    "rust": (0.40, 0.22, 0.12, PLAIN, 0.3, 0.8, 0),
    "skin": (0.66, 0.47, 0.35, PLAIN, 0, 0.65, 0),
    "boot": (0.09, 0.08, 0.07, PLAIN, 0, 0.8, 0),
    "missile": (0.80, 0.81, 0.80, PLAIN, 0.2, 0.45, 0),
    "warhead": (0.72, 0.15, 0.11, PLAIN, 0.2, 0.5, 0),
    "leaf": (0.17, 0.30, 0.09, PLAIN, 0, 0.85, 0),
    "bark": (0.22, 0.16, 0.11, PLAIN, 0, 0.95, 0),
    "rock": (0.42, 0.40, 0.37, PLAIN, 0, 0.92, 0),
    "water": (0.06, 0.19, 0.24, PLAIN, 0.3, 0.08, 0),
    "tarp": (0.33, 0.34, 0.24, PLAIN, 0, 0.95, 0),
    "copper": (0.24, 0.50, 0.43, PLAIN, 0.2, 0.6, 0),
    "gold": (0.84, 0.62, 0.22, PLAIN, 0.85, 0.3, 0),
    # aircraft in the colours they really have
    "sky_light": (0.58, 0.61, 0.63, PANEL, 0.12, 0.52, 0),
    "sky_mid": (0.45, 0.48, 0.51, PANEL, 0.12, 0.52, 0),
    "sky_dark": (0.33, 0.36, 0.39, PANEL, 0.12, 0.52, 0),
    "sky_belly": (0.66, 0.69, 0.71, PANEL, 0.1, 0.55, 0),
    "stealth": (0.36, 0.38, 0.40, PANEL, 0.35, 0.40, 0),
    "stealth2": (0.29, 0.31, 0.33, PANEL, 0.35, 0.42, 0),
    "night": (0.20, 0.21, 0.225, PANEL, 0.2, 0.5, 0),
    "night2": (0.155, 0.165, 0.18, PANEL, 0.2, 0.52, 0),
    "edge": (0.50, 0.51, 0.50, PANEL, 0.1, 0.6, 0),
    "east_light": (0.56, 0.65, 0.71, PANEL, 0.1, 0.5, 0),
    "east_blue": (0.36, 0.47, 0.57, PANEL, 0.1, 0.5, 0),
    "east_dark": (0.27, 0.35, 0.43, PANEL, 0.1, 0.5, 0),
    "east_green": (0.33, 0.39, 0.30, PANEL, 0.05, 0.62, 0),
    "east_brown": (0.45, 0.38, 0.28, PANEL, 0.05, 0.62, 0),
    "east_belly": (0.60, 0.69, 0.74, PANEL, 0.1, 0.55, 0),
    "silver": (0.70, 0.72, 0.74, PANEL, 0.72, 0.34, 0),
    "olive": (0.30, 0.31, 0.22, PANEL, 0.05, 0.68, 0),
    "olive_dark": (0.21, 0.225, 0.165, PANEL, 0.05, 0.7, 0),
    "radome": (0.24, 0.25, 0.27, PLAIN, 0.05, 0.6, 0),
    "radome_light": (0.66, 0.68, 0.69, PLAIN, 0.05, 0.55, 0),
    "burnt": (0.30, 0.27, 0.25, PLAIN, 0.85, 0.36, 0),
    "petal": (0.20, 0.19, 0.19, PLAIN, 0.8, 0.42, 0),
    "hole": (0.02, 0.02, 0.022, PLAIN, 0, 0.95, 0),
    "seat": (0.13, 0.14, 0.12, PLAIN, 0, 0.9, 0),
    "visor": (0.55, 0.38, 0.10, PLAIN, 0.8, 0.1, 0),
    # missiles and bombs
    "round": (0.80, 0.81, 0.80, PANEL, 0.15, 0.45, 0),
    "round_grey": (0.56, 0.58, 0.60, PANEL, 0.2, 0.48, 0),
    "bomb": (0.27, 0.29, 0.21, PANEL, 0.05, 0.66, 0),
    "bomb_grey": (0.47, 0.49, 0.50, PANEL, 0.15, 0.55, 0),
    "band_yellow": (0.86, 0.68, 0.12, PLAIN, 0, 0.55, 0),
    "band_brown": (0.40, 0.24, 0.12, PLAIN, 0, 0.6, 0),
    "band_black": (0.07, 0.07, 0.075, PLAIN, 0, 0.6, 0),
    "band_red": (0.62, 0.11, 0.08, PLAIN, 0, 0.55, 0),
    # buildings
    "sheet": (0.60, 0.61, 0.60, SHEET, 0.35, 0.55, 0),
    "sheet_dark": (0.36, 0.39, 0.41, SHEET, 0.35, 0.55, 0),
    "sheet_green": (0.33, 0.38, 0.31, SHEET, 0.25, 0.6, 0),
    "sheet_tan": (0.63, 0.56, 0.44, SHEET, 0.2, 0.62, 0),
    "sheet_blue": (0.30, 0.39, 0.47, SHEET, 0.3, 0.55, 0),
    "sheet_white": (0.80, 0.81, 0.80, SHEET, 0.2, 0.5, 0),
    "sheet_rust": (0.42, 0.29, 0.21, SHEET, 0.3, 0.75, 0),
    "slab": (0.60, 0.585, 0.55, BLOCK, 0, 0.88, 0),
    "slab_dark": (0.42, 0.42, 0.41, BLOCK, 0, 0.9, 0),
    "slab_tan": (0.66, 0.59, 0.47, BLOCK, 0, 0.9, 0),
    "apron": (0.55, 0.545, 0.525, BLOCK, 0, 0.92, 0),
    "tarmac": (0.235, 0.235, 0.24, ASPHALT, 0, 0.93, 0),
    "tarmac_new": (0.165, 0.165, 0.17, ASPHALT, 0, 0.92, 0),
    "roofing": (0.30, 0.30, 0.30, CAST, 0, 0.95, 0),
    "roof_gravel": (0.46, 0.45, 0.43, GRAVEL, 0, 0.98, 0),
    "gravel": (0.47, 0.45, 0.41, GRAVEL, 0, 0.98, 0),
    "bunker": (0.55, 0.54, 0.50, BOARD, 0, 0.92, 0),
    "bunker_dark": (0.40, 0.40, 0.375, BOARD, 0, 0.94, 0),
    "plaster_white": (0.80, 0.79, 0.75, PLASTER, 0, 0.85, 0),
    "plaster_sand": (0.72, 0.64, 0.50, PLASTER, 0, 0.88, 0),
    "plaster_grey": (0.58, 0.59, 0.58, PLASTER, 0, 0.86, 0),
    "plaster_olive": (0.42, 0.43, 0.33, PLASTER, 0, 0.88, 0),
    "earth": (0.36, 0.28, 0.20, SOIL, 0, 1.0, 0),
    "turf": (0.27, 0.32, 0.15, TURF, 0, 0.98, 0),
    "pipe": (0.62, 0.64, 0.65, PLAIN, 0.7, 0.35, 0),
    "tank_white": (0.82, 0.83, 0.82, PLATE, 0.15, 0.42, 0),
    "tank_grey": (0.55, 0.57, 0.58, PLATE, 0.3, 0.45, 0),
    "wire": (0.30, 0.31, 0.32, PLAIN, 0.6, 0.5, 0),
    "insulator": (0.42, 0.20, 0.12, PLAIN, 0.1, 0.3, 0),
    "curtain": (0.17, 0.25, 0.31, 0.75, 0.55, 0.16, 0),
    "curtain_dark": (0.09, 0.11, 0.13, 0.75, 0.6, 0.14, 0),
    "curtain_bronze": (0.28, 0.22, 0.15, 0.75, 0.55, 0.18, 0),
    "net_green": (0.30, 0.30, 0.30, NET, 0, 0.98, 0),
    "net_tan": (0.40, 0.40, 0.40, NET, 0, 0.98, 0),
    "brick_red": (0.50, 0.27, 0.20, BRICK, 0, 0.9, 0),
    "brick_pale": (0.62, 0.53, 0.42, BRICK, 0, 0.9, 0),
    "brick_dark": (0.33, 0.21, 0.17, BRICK, 0, 0.9, 0),
    "box_red": (0.45, 0.16, 0.12, SHEET, 0.25, 0.6, 0),
    "box_green": (0.18, 0.32, 0.24, SHEET, 0.25, 0.6, 0),
    "box_orange": (0.66, 0.34, 0.12, SHEET, 0.25, 0.6, 0),
    "box_grey": (0.50, 0.52, 0.53, SHEET, 0.25, 0.6, 0),
    "stain": (0.44, 0.43, 0.41, CAST, 0, 0.7, 0),
    "paint_red": (0.50, 0.05, 0.035, PLAIN, 0.2, 0.38, 0),
    "paint_white": (0.80, 0.81, 0.80, PLAIN, 0.1, 0.42, 0),
    "box_blue_plain": (0.16, 0.30, 0.46, PLAIN, 0.2, 0.45, 0),
    "skylight": (0.62, 0.68, 0.70, PLAIN, 0.1, 0.25, 0.5),
    "oil": (0.025, 0.022, 0.02, PLAIN, 0.4, 0.10, 0),
    "coal": (0.06, 0.06, 0.062, PLAIN, 0, 0.9, 0),
    "steam_white": (0.88, 0.89, 0.88, PLAIN, 0, 0.6, 0),
    "lens": (0.10, 0.05, 0.16, PLAIN, 0.6, 0.06, 0),
    "gunmetal": (0.13, 0.135, 0.14, PLAIN, 0.7, 0.42, 0),
    "navy_grey": (0.42, 0.46, 0.49, PLATE, 0.1, 0.6, 0),
    # ships
    "rubber_tile": (0.062, 0.066, 0.072, PLATE, 0.1, 0.62, 0),
    "bronze": (0.52, 0.36, 0.17, PLAIN, 0.85, 0.35, 0),
    "hull": (0.47, 0.50, 0.53, PLATE, 0.15, 0.55, 0),
    "hull_dark": (0.33, 0.36, 0.39, PLATE, 0.15, 0.6, 0),
    "deck": (0.27, 0.29, 0.31, PLATE, 0.05, 0.85, 0),
    "waterline": (0.36, 0.10, 0.08, PLAIN, 0, 0.7, 0),
    "super": (0.55, 0.58, 0.60, PLATE, 0.12, 0.55, 0),
}


def paint(name, r, g, b, kind=PLAIN, metal=0, rough=0.8, glow=0):
    PAINT[name] = (r, g, b, kind, metal, rough, glow)


class Part:
    """One movable piece of a model, such as the hull or the turret."""

    def __init__(self, name, pivot, parent=None):
        self.name, self.pivot, self.parent = name, Vector(pivot), parent
        self.bm = bmesh.new()
        self.col = self.bm.loops.layers.float_color.new("Col")
        self.uv1 = self.bm.loops.layers.uv.new("Mat")
        self.uv2 = self.bm.loops.layers.uv.new("Fx")
        self.shade = {}
        self.nrm = None  # layer with a light direction for every corner, only for leaves


class Model:
    def __init__(self, name):
        self.name, self.parts, self.marks = name, [], []
        self.now = None
        self.jitter = random.Random(name)
        self.frame = Matrix.Identity(4)
        self.begin("body")

    def begin(self, name, pivot=(0, 0, 0), parent=None):
        p = Part(name, self.frame @ Vector(pivot), parent)
        self.parts.append(p)
        self.now = p
        return p

    @contextmanager
    def at(self, x=0, y=0, z=0, turn=0, k=1, tilt=0):
        """Everything inside is built around this point, turned to the left by so many degrees, tilted about X and k times as big."""
        old = self.frame
        self.frame = (
            old
            @ Matrix.Translation((x, y, z))
            @ Matrix.Rotation(math.radians(turn), 4, "Z")
            @ Matrix.Rotation(math.radians(tilt), 4, "X")
            @ Matrix.Scale(k, 4)
        )
        yield
        self.frame = old

    @contextmanager
    def part(self, name, pivot=(0, 0, 0), parent=None):
        old = self.now
        self.begin(name, pivot, parent if parent is not None else (old.name if old and old.name != "body" else None))
        yield self.now
        self.now = old

    def mark(self, name, pos):
        """Named point, for example where a shell leaves the barrel."""
        self.marks.append((name, self.frame @ Vector(pos), self.now.name))

    # ----- adding geometry ------------------------------------------------
    def _add(self, tmp, mat, color, smooth=False, vary=0.035):
        """Copies a temporary mesh into the current part with one paint."""
        p = self.now
        k = 1 + self.jitter.uniform(-vary, vary)
        tmp.transform(self.frame @ mat)
        if callable(color):
            tmp.normal_update()
        else:
            r, g, b, kind, metal, rough, glow = PAINT[color]
        vmap = {}
        for v in tmp.verts:
            vmap[v] = p.bm.verts.new(v.co - p.pivot)
        for f in tmp.faces:
            try:
                nf = p.bm.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            nf.smooth = f.smooth or smooth
            # a function may choose the paint of every face from its middle and its direction
            if callable(color):
                r, g, b, kind, metal, rough, glow = PAINT[color(f.calc_center_median(), f.normal)]
            for l in nf.loops:
                l[p.col] = (min(1, r * k), min(1, g * k), min(1, b * k), kind)
                l[p.uv1].uv = (metal, 1 - rough)  # glTF flips V
                l[p.uv2].uv = (glow, 0)
        tmp.free()

    @staticmethod
    def _mat(loc, rot, scale=(1, 1, 1)):
        return Matrix.Translation(Vector(loc)) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*scale, 1))

    def _mirrored(self, mirror, loc, rot, make):
        make(Matrix.Identity(4))
        if mirror:
            make(Matrix.Diagonal((1, -1, 1, 1)))

    def _emit(self, build, loc, rot, color, mirror=False, smooth=False, scale=(1, 1, 1)):
        for flip in (False, True) if mirror else (False,):
            tmp = build()
            m = self._mat(loc, rot, scale)
            if flip:
                m = Matrix.Diagonal((1, -1, 1, 1)) @ m
                bmesh.ops.reverse_faces(tmp, faces=tmp.faces)
            self._add(tmp, m, color, smooth)

    def box(self, size, loc, color, bevel=0.04, rot=(0, 0, 0), top=(1, 1), shift=(0, 0), mirror=False, seg=1):
        """Block. top scales the upper face, shift moves it, which gives sloped armour."""
        sx, sy, sz = size

        def build():
            bm = bmesh.new()
            bmesh.ops.create_cube(bm, size=1)
            for v in bm.verts:
                if v.co.z > 0:
                    v.co.x = v.co.x * top[0] + shift[0] / sx
                    v.co.y = v.co.y * top[1] + shift[1] / sy
                v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
            b = min(bevel, min(sx, sy, sz) * 0.45 * min(1, *top))
            if b > 0.004:
                bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, segments=seg, affect="EDGES", profile=0.6)
            return bm

        self._emit(build, loc, rot, color, mirror)

    def prism(self, pts, width, loc, color, bevel=0.04, rot=(0, 0, 0), mirror=False, taper=1.0):
        """Side outline (x, z) extruded along Y. taper narrows the points with the highest z."""
        zs = [p[1] for p in pts]
        lo, hi = min(zs), max(zs)

        def build():
            bm = bmesh.new()
            rows = []
            for s in (-0.5, 0.5):
                rows.append([bm.verts.new((x, s * width * (1 + (taper - 1) * (z - lo) / max(1e-6, hi - lo)), z)) for x, z in pts])
            n = len(pts)
            bm.faces.new(rows[0])
            bm.faces.new(rows[1][::-1])
            for i in range(n):
                bm.faces.new((rows[0][(i + 1) % n], rows[0][i], rows[1][i], rows[1][(i + 1) % n]))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if bevel > 0.004:
                bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
            return bm

        self._emit(build, loc, rot, color, mirror)

    def plan(self, pts, height, loc, color, bevel=0.04, top=1.0, rot=(0, 0, 0), mirror=False, shift=(0, 0)):
        """Outline seen from above (x, y) extruded upwards. top scales the upper outline."""

        def build():
            bm = bmesh.new()
            a = [bm.verts.new((x, y, 0)) for x, y in pts]
            b = [bm.verts.new((x * top + shift[0], y * top + shift[1], height)) for x, y in pts]
            n = len(pts)
            bm.faces.new(a[::-1])
            bm.faces.new(b)
            for i in range(n):
                bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if bevel > 0.004:
                bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
            return bm

        self._emit(build, loc, rot, color, mirror)

    def cyl(self, r, h, loc, color, axis="z", r2=None, seg=16, mirror=False, bevel=0, rot=(0, 0, 0), cap=True, smooth=True):
        """Cylinder or cone centred on loc."""
        turn = {"z": (0, 0, 0), "x": (0, 90, 0), "y": (90, 0, 0)}[axis]

        def build():
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
            if bevel > 0.004:
                bmesh.ops.bevel(
                    bm, geom=[e for e in bm.edges if any(len(f.verts) > 4 for f in e.link_faces)], offset=bevel, segments=1, affect="EDGES"
                )
            for f in bm.faces:
                f.smooth = smooth and len(f.verts) == 4
            bm.transform(Euler([math.radians(a) for a in turn]).to_matrix().to_4x4())
            return bm

        self._emit(build, loc, rot, color, mirror)

    def ball(self, r, loc, color, scale=(1, 1, 1), seg=12, half=False, mirror=False, rot=(0, 0, 0)):
        def build():
            bm = bmesh.new()
            bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(6, seg // 2 + 2), radius=r)
            if half:
                bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -r * 0.05], context="VERTS")
            for f in bm.faces:
                f.smooth = True
            return bm

        self._emit(build, loc, rot, color, mirror, scale=scale)

    def loft(self, rings, color, seg=14, square=2.0, mirror=False, loc=(0, 0, 0), rot=(0, 0, 0), cap=True, axis="x", smooth=True):
        """Smooth body through cross sections (x, half width, half height, centre z). square 2 is round, 4 is boxy."""

        def build():
            bm = bmesh.new()
            loops = []
            for ring in rings:
                x, w, h, z = ring[:4]
                sq = ring[4] if len(ring) > 4 else square
                loop = []
                for i in range(seg):
                    a = math.tau * i / seg
                    c, s = math.cos(a), math.sin(a)
                    y = math.copysign(abs(c) ** (2 / sq), c) * w
                    zz = math.copysign(abs(s) ** (2 / sq), s) * h + z
                    loop.append(bm.verts.new((x, y, zz) if axis == "x" else (y, zz, x) if axis == "z" else (y, x, zz)))
                loops.append(loop)
            for a, b in zip(loops, loops[1:]):
                for i in range(seg):
                    f = bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
                    f.smooth = smooth
            if cap:
                bm.faces.new(loops[0][::-1])
                bm.faces.new(loops[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm

        self._emit(build, loc, rot, color, mirror)

    def wing(self, root, tip, color, thick=0.12, mirror=True, bevel=0):
        """Flat wing. root and tip are (x front, x back, y, z)."""

        def build():
            bm = bmesh.new()
            (a, b, y0, z0), (c, d, y1, z1) = root, tip
            t0, t1 = thick, thick * 0.35

            def section(f, r, y, z, t):
                m = f + (r - f) * 0.35
                return [bm.verts.new(p) for p in ((f, y, z), (m, y, z + t / 2), (r, y, z), (m, y, z - t / 2))]

            s0, s1 = section(a, b, y0, z0, t0), section(c, d, y1, z1, t1)
            for i in range(4):
                bm.faces.new((s0[i], s0[(i + 1) % 4], s1[(i + 1) % 4], s1[i]))
            bm.faces.new(s0[::-1])
            bm.faces.new(s1)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm

        self._emit(build, (0, 0, 0), (0, 0, 0), color, mirror)

    def hull(self, rings, color, seg=20, fine=3, loc=(0, 0, 0), rot=(0, 0, 0), mirror=False, cap=True, axis="x"):
        """Smooth body like that of an aircraft. Rings: (x, half width, height above, depth below, centre z, squareness), joined by a soft curve."""
        rows = [tuple(r) + (2.0,) * (6 - len(r)) for r in rings]
        n = len(rows)
        full = []

        def soft(a, b, c, d, t, ha, hb, hc):
            """Curve through b and c that never overshoots."""
            s0, s1, s2 = (b - a) / ha if ha else 0, (c - b) / hb, (d - c) / hc if hc else 0

            def slope(p, q):
                return 0 if p * q <= 0 else 2 * p * q / (p + q)

            m0 = slope(s0, s1) if ha else s1
            m1 = slope(s1, s2) if hc else s1
            t2, t3 = t * t, t * t * t
            return (2 * t3 - 3 * t2 + 1) * b + (t3 - 2 * t2 + t) * hb * m0 + (-2 * t3 + 3 * t2) * c + (t3 - t2) * hb * m1

        for i in range(n - 1):
            a, b, c, d = rows[max(0, i - 1)], rows[i], rows[i + 1], rows[min(n - 1, i + 2)]
            for k in range(fine):
                t = k / fine
                full.append(
                    [b[0] + (c[0] - b[0]) * t] + [soft(a[j], b[j], c[j], d[j], t, b[0] - a[0], c[0] - b[0], d[0] - c[0]) for j in range(1, 6)]
                )
        full.append(rows[-1])

        def build():
            bm = bmesh.new()
            loops = []
            for x, w, up, down, z, sq in full:
                loop = []
                for i in range(seg):
                    a = math.tau * (i + 0.5) / seg
                    c, s = math.cos(a), math.sin(a)
                    y = math.copysign(abs(c) ** (2 / sq), c) * max(w, 0.004)
                    zz = math.copysign(abs(s) ** (2 / sq), s) * max(up if s > 0 else down, 0.004) + z
                    loop.append(bm.verts.new((x, y, zz) if axis == "x" else (y, zz, x)))
                loops.append(loop)
            for a, b in zip(loops, loops[1:]):
                for i in range(seg):
                    bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i])).smooth = True
            if cap:
                bm.faces.new(loops[0][::-1])
                bm.faces.new(loops[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm

        self._emit(build, loc, rot, color, mirror)

    PROFILE = (0, 0.012, 0.05, 0.14, 0.30, 0.52, 0.76, 1.0)

    def aero(self, sections, color, mirror=True, up=False, loc=(0, 0, 0), rot=(0, 0, 0), flap=0, flap_color="hole", rough=False):
        """Wing or fin with a real profile. Sections from root to tip: (x front, x back, distance out, height, thickness).
        up=True turns it into a fin: distance is the height then, and height the shift sideways. flap: where the control surfaces begin (0..1)."""
        cs = (0, 0.03, 0.2, 0.55, 1.0) if rough else self.PROFILE

        def half(c):
            return 5 * (0.2969 * math.sqrt(c) - 0.1260 * c - 0.3516 * c * c + 0.2843 * c**3 - 0.1036 * c**4)

        def spot(s, c, side):
            f, b, o, h, t = s
            q = side * half(c) * t / 1.0
            return (f + (b - f) * c, q + h, o) if up else (f + (b - f) * c, o, h + q)

        def build():
            bm = bmesh.new()
            rows = []
            for s in sections:
                rows.append([bm.verts.new(spot(s, c, 1)) for c in cs] + [bm.verts.new(spot(s, c, -1)) for c in cs[-2:0:-1]])
            n = len(rows[0])
            for a, b in zip(rows, rows[1:]):
                for i in range(n):
                    bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i])).smooth = True
            bm.faces.new(rows[0][::-1])
            bm.faces.new(rows[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm

        self._emit(build, loc, rot, color, mirror)
        if flap:  # gaps of the control surfaces

            def gaps():
                bm = bmesh.new()
                for side in (1, -1) if up else (1,):
                    for a, b in zip(sections, sections[1:]):
                        wa, wb = 0.022 / max(0.2, abs(a[1] - a[0])), 0.022 / max(0.2, abs(b[1] - b[0]))
                        q = [
                            Vector(spot(a, flap, side)),
                            Vector(spot(a, flap + wa, side)),
                            Vector(spot(b, flap + wb, side)),
                            Vector(spot(b, flap, side)),
                        ]
                        lift = Vector((0, side * 0.006, 0) if up else (0, 0, side * 0.006))
                        bm.faces.new([bm.verts.new(v + lift) for v in q])
                bm.normal_update()
                for f in bm.faces:
                    if (f.normal.y if up else f.normal.z) * (1 if not up else (1 if f.calc_center_median().y > sections[0][3] else -1)) < 0:
                        f.normal_flip()
                return bm

            self._emit(gaps, loc, rot, flap_color, mirror)

    # ----- things that many models share -----------------------------------
    def exhaust(self, x, y, z, r, length=0.9, petals=14, mirror=True, color="petal", glow=True):
        """Jet nozzle: ring of petals, dark inside, a hint of fire deep in it."""
        mir = mirror and y != 0
        self.cyl(r * 1.04, length * 0.4, (x + length * 0.55, y, z), "burnt", "x", seg=18, mirror=mir, cap=False)

        def build():
            bm = bmesh.new()
            for i in range(petals):
                a0, a1 = math.tau * (i + 0.08) / petals, math.tau * (i + 0.92) / petals
                v = [
                    bm.verts.new((px, math.cos(a) * pr, math.sin(a) * pr))
                    for px, pr, a in ((length * 0.4, r * 1.03, a0), (length * 0.4, r * 1.03, a1), (0, r * 0.80, a1), (0, r * 0.80, a0))
                ]
                bm.faces.new(v)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            for f in bm.faces:
                c = f.calc_center_median()
                c.x = 0
                if f.normal.dot(c) < 0:
                    f.normal_flip()
            return bm

        self._emit(build, (x, y, z), (0, 0, 0), color, mir)
        self.cyl(r * 0.79, length * 0.5, (x + length * 0.27, y, z), "hole", "x", r2=r * 0.93, seg=18, mirror=mir)
        self.cyl(r * 0.5, 0.03, (x + 0.02, y, z), "burnt", "x", seg=14, mirror=mir)
        if glow:
            self.cyl(r * 0.3, 0.035, (x + 0.01, y, z), "engine", "x", seg=12, mirror=mir)
        self.mark("jet", (x - 0.1, y, z))
        if mir:
            self.mark("jet", (x - 0.1, -y, z))

    def ordnance(self, kind, loc, length=None, mirror=True, r=None, rot=(0, 0, 0)):
        """Missiles, bombs and tanks that hang below aircraft, in the colours of the real things."""
        x, y, z = loc
        L, R = {
            "short": (2.9, 0.065),
            "medium": (3.7, 0.09),
            "ground": (2.5, 0.15),
            "radar": (4.2, 0.13),
            "bomb": (2.2, 0.14),
            "guided": (3.0, 0.14),
            "big": (3.9, 0.23),
            "tank": (5.2, 0.33),
            "rockets": (1.9, 0.2),
            "cruise": (4.4, 0.26),
            "small": (1.8, 0.1),
        }[kind]
        L, R = length or L, r or R
        body = {
            "short": "round_grey",
            "medium": "round",
            "ground": "olive",
            "radar": "round",
            "bomb": "bomb",
            "guided": "bomb",
            "big": "bomb",
            "tank": "sky_light",
            "rockets": "olive",
            "cruise": "round_grey",
            "small": "bomb_grey",
        }[kind]

        def fins(px, span, chord, color="round_grey", sweep=0.5):
            for a in (45, 135):
                self.box((chord, span * 2, 0.018), (px, y, z), color, bevel=0, rot=(a, 0, 0), mirror=mirror)

        if kind in ("bomb", "guided", "big", "small"):
            self.hull(
                [
                    (x + L * 0.5, 0.01, 0.01, 0.01, z),
                    (x + L * 0.40, R * 0.62, R * 0.62, R * 0.62, z),
                    (x + L * 0.22, R, R, R, z),
                    (x - L * 0.12, R, R, R, z),
                    (x - L * 0.34, R * 0.6, R * 0.6, R * 0.6, z),
                    (x - L * 0.5, R * 0.42, R * 0.42, R * 0.42, z),
                ],
                body,
                seg=10,
                fine=1,
                mirror=mirror,
            )
            self.cyl(R * 1.02, 0.06, (x + L * 0.27, y, z), "band_yellow", "x", seg=10, mirror=mirror)
            fins(x - L * 0.42, R * (1.7 if kind == "bomb" else 1.45), L * 0.16, "bomb" if kind == "bomb" else "bomb_grey")
            if kind != "bomb":
                self.cyl(R * 0.56, L * 0.1, (x + L * 0.46, y, z), "bomb_grey", "x", r2=R * 0.3, seg=10, mirror=mirror)
                fins(x + L * 0.36, R * 1.25, L * 0.06, "bomb_grey")
        elif kind == "tank":
            self.hull(
                [
                    (x + L * 0.5, 0.01, 0.01, 0.01, z),
                    (x + L * 0.30, R * 0.8, R * 0.8, R * 0.8, z),
                    (x + L * 0.08, R, R, R, z),
                    (x - L * 0.16, R, R, R, z),
                    (x - L * 0.5, 0.03, 0.03, 0.03, z),
                ],
                body,
                seg=12,
                fine=2,
                mirror=mirror,
            )
            self.box((0.5, 0.02, R * 2.6), (x - L * 0.42, y, z), body, bevel=0, mirror=mirror)
        elif kind == "rockets":
            self.cyl(R, L, (x, y, z), body, "x", seg=14, mirror=mirror)
            self.cyl(R * 0.9, 0.03, (x + L / 2, y, z), "hole", "x", seg=14, mirror=mirror)
            for i in range(7):
                a = math.tau * i / 6
                q = 0 if i == 6 else R * 0.58
                self.cyl(
                    R * 0.2,
                    0.05,
                    (x + L / 2 + 0.02, y + math.cos(a) * q, z + math.sin(a) * q),
                    "band_yellow" if i % 2 else "steel",
                    "x",
                    seg=6,
                    mirror=mirror,
                )
        elif kind == "cruise":
            self.hull(
                [
                    (x + L * 0.5, 0.02, 0.02, 0.05, z),
                    (x + L * 0.38, R * 0.9, R * 0.8, R * 0.6, z),
                    (x - L * 0.40, R, R * 0.85, R * 0.65, z),
                    (x - L * 0.5, R * 0.6, R * 0.5, R * 0.5, z),
                ],
                body,
                seg=12,
                fine=1,
                mirror=mirror,
            )
            fins(x - L * 0.44, R * 1.5, L * 0.08)
        else:
            self.cyl(R, L * 0.86, (x - L * 0.07, y, z), body, "x", seg=10, mirror=mirror)
            self.cyl(
                R, L * 0.14, (x + L * 0.43, y, z), "radome_light" if kind in ("medium", "radar") else "steel", "x", r2=R * 0.15, seg=10, mirror=mirror
            )
            self.cyl(R * 1.03, 0.06, (x + L * 0.16, y, z), "band_yellow", "x", seg=10, mirror=mirror)
            self.cyl(R * 1.03, 0.06, (x - L * 0.22, y, z), "band_brown", "x", seg=10, mirror=mirror)
            fins(x - L * 0.43, R * 3.0, L * 0.09)
            fins(x + L * (0.30 if kind == "short" else 0.02), R * 2.6, L * 0.07)

    def pilot(self, loc, look=1, k=1.0):
        """Helmet, shoulders and seat behind the glass."""
        x, y, z = loc
        self.box((0.30 * k, 0.46 * k, 0.72 * k), (x - 0.22 * k, y, z + 0.12 * k), "seat", bevel=0.04, rot=(0, -12, 0))
        self.box((0.26 * k, 0.44 * k, 0.34 * k), (x, y, z + 0.05 * k), "olive_dark", bevel=0.08)
        self.ball(0.135 * k, (x + 0.02 * k, y, z + 0.36 * k), "sky_light", seg=8)
        self.box((0.06 * k, 0.2 * k, 0.1 * k), (x + 0.13 * k, y, z + 0.36 * k), "visor", bevel=0.02)

    def light(self, loc, color="red_lamp", r=0.05):
        self.ball(r, loc, color, seg=6)

    def scale(self, k):
        """Makes the finished model bigger or smaller."""
        for p in self.parts:
            p.pivot *= k
            for v in p.bm.verts:
                v.co *= k
        self.marks = [(n, pos * k, owner) for n, pos, owner in self.marks]

    def wheel(self, r, w, loc, mirror=True, hub="camo2"):
        """Tyre with tread, steel rim and hub."""
        x, y, z = loc
        self.cyl(r, w, loc, "rubber", "y", seg=20, mirror=mirror, bevel=r * 0.15)
        for i in range(12):
            t = i * math.tau / 12
            self.box(
                (r * 0.20, w * 0.96, r * 0.05),
                (x + math.cos(t) * r * 0.985, y, z + math.sin(t) * r * 0.985),
                "rubber",
                bevel=0,
                rot=(0, 90 - math.degrees(t), 0),
                mirror=mirror,
            )
        self.cyl(r * 0.60, w * 1.03, loc, hub, "y", seg=16, mirror=mirror)
        self.cyl(r * 0.46, w * 1.05, loc, "dark", "y", seg=14, mirror=mirror)
        self.cyl(r * 0.40, w * 1.08, loc, hub, "y", seg=8, mirror=mirror)
        self.cyl(r * 0.17, w * 1.18, loc, hub, "y", seg=8, mirror=mirror)

    def tracks(self, length, height, width, y, x=0, wheels=6, r=None, skirt=None, skirt_color="camo2", rollers=3):
        """Pair of tracks: links all the way around, road wheels, sprocket and idler. skirt is the share of the height that is covered."""
        L, h = length, height
        R = h * 0.33
        zc = h - R
        flat = L / 2 - h * 0.62
        wr = r or h * 0.33
        arc = [math.radians(-52 + 142 * i / 5) for i in range(6)]
        pts = (
            [(-flat, 0.03), (flat, 0.03)]
            + [(L / 2 - R + math.cos(t) * R, zc + math.sin(t) * R) for t in arc]
            + [(-(L / 2 - R + math.cos(t) * R), zc + math.sin(t) * R) for t in arc[::-1]]
        )
        self.prism([(x + px * 0.985, 0.05 + pz * 0.92) for px, pz in pts], width * 0.84, (0, y, 0), "hole", bevel=0, mirror=True)
        loop = pts + pts[:1]
        total = sum(math.dist(p, q) for p, q in zip(loop, loop[1:]))
        n = int(total / 0.235)
        step = total / n
        at = step / 2
        for p, q in zip(loop, loop[1:]):
            d = math.dist(p, q)
            turn = -math.degrees(math.atan2(q[1] - p[1], q[0] - p[0]))
            while at < d:
                k = at / d
                self.box(
                    (step * 0.80, width, 0.075),
                    (x + p[0] + (q[0] - p[0]) * k, y, p[1] + (q[1] - p[1]) * k),
                    "track",
                    bevel=0,
                    rot=(0, turn, 0),
                    mirror=True,
                )
                at += step
            at -= d
        for i in range(wheels):
            px = x - flat * 0.97 + 1.94 * flat * i / (wheels - 1)
            at_ = (px, y, wr + 0.07)
            self.cyl(wr, width * 1.02, at_, "rubber", "y", seg=16, mirror=True)
            self.cyl(wr * 0.78, width * 1.06, at_, "camo2", "y", seg=14, mirror=True)
            self.cyl(wr * 0.52, width * 1.08, at_, "dark", "y", seg=12, mirror=True)
            self.cyl(wr * 0.30, width * 1.16, at_, "camo2", "y", seg=8, mirror=True)
        for s in (-1, 1):
            c = (x + s * (L / 2 - R), y, zc)
            self.cyl(R * 0.90, width * 1.02, c, "steel" if s < 0 else "camo2", "y", seg=11 if s < 0 else 16, mirror=True, smooth=s > 0)
            self.cyl(R * 0.60, width * 1.07, c, "camo2", "y", seg=12, mirror=True)
            self.cyl(R * 0.28, width * 1.16, c, "dark", "y", seg=8, mirror=True)
        for i in range(rollers):
            self.cyl(h * 0.085, width * 1.02, (x - flat * 0.62 + 1.24 * flat * i / max(1, rollers - 1), y, h - 0.13), "dark", "y", seg=8, mirror=True)
        if skirt:
            sh = h * skirt
            n = max(3, int(length / 1.15))
            pl = length * 0.93 / n
            for i in range(n):
                px = x - length * 0.465 + pl * (i + 0.5)
                self.box((pl - 0.04, 0.07, sh), (px, y + width / 2 + 0.09, h - sh / 2 + 0.08), skirt_color, bevel=0.02, mirror=True)
                self.box((pl - 0.06, 0.035, h * 0.16), (px, y + width / 2 + 0.08, h - sh + 0.05), "rubber", bevel=0, mirror=True)
                for q in (-0.32, 0.32):
                    self.box((0.07, 0.03, 0.07), (px + pl * q, y + width / 2 + 0.135, h - 0.06), "dark", bevel=0, mirror=True)

    def barrel(self, length, r, loc, color="camo2", brake=None, sleeve=True, tip="gun"):
        """Gun barrel: heat sleeve in sections, bore evacuator, muzzle."""
        x, y, z = loc
        self.cyl(r * 1.10, length, (x + length / 2, y, z), color, "x", seg=14, r2=r * 0.90)
        self.cyl(r * 1.55, length * 0.13, (x + length * 0.06, y, z), color, "x", seg=14, bevel=0.02)
        if sleeve:
            self.cyl(r * 1.55, length * 0.15, (x + length * 0.47, y, z), color, "x", seg=14, bevel=0.03)
            for k0, k1 in ((0.15, 0.27), (0.285, 0.385), (0.56, 0.70), (0.715, 0.85)):
                self.cyl(r * 1.24, length * (k1 - k0), (x + length * (k0 + k1) / 2, y, z), color, "x", seg=14)
            for k in (0.15, 0.277, 0.385, 0.56, 0.707, 0.85):
                self.cyl(r * 1.32, 0.05, (x + length * k, y, z), "dark", "x", seg=14)
        if brake:
            for k in (0, 1):
                self.box((r * 1.8, r * 3.5, r * 2.5), (x + length - r * (1.1 + k * 2.4), y, z), tip, bevel=0.02)
            self.cyl(r * 1.15, r * 5, (x + length - r * 2.3, y, z), tip, "x", seg=12)
        else:
            self.cyl(r * 1.25, r * 2.2, (x + length - r, y, z), tip, "x", seg=14)
        self.cyl(r * 0.62, 0.03, (x + length + 0.012, y, z), "hole", "x", seg=12)
        self.mark("muzzle", (x + length + 0.1, y, z))

    def hatch(self, loc, r=0.28):
        """Round hatch with a hinge, a handle and three periscopes in front."""
        x, y, z = loc
        self.cyl(r * 1.12, 0.06, (x, y, z + 0.02), "camo2", seg=18)
        self.cyl(r, 0.07, (x, y, z + 0.07), "camo", bevel=0.02, seg=18)
        self.box((r * 0.5, 0.10, 0.07), (x - r * 1.05, y, z + 0.07), "dark", bevel=0)
        self.box((r * 0.7, 0.05, 0.04), (x, y, z + 0.125), "dark", bevel=0)
        for q in (-38, 0, 38):
            t = math.radians(q)
            self.box((0.10, 0.17, 0.10), (x + math.cos(t) * r * 1.35, y + math.sin(t) * r * 1.35, z + 0.05), "camo2", bevel=0, rot=(0, 0, q))
            self.box(
                (0.02, 0.14, 0.06),
                (x + math.cos(t) * (r * 1.35 + 0.05), y + math.sin(t) * (r * 1.35 + 0.05), z + 0.06),
                "lens",
                bevel=0,
                rot=(0, 0, q),
            )

    def antenna(self, loc, h=1.6):
        self.cyl(0.018, h, (loc[0], loc[1], loc[2] + h / 2), "dark", seg=5)
        self.cyl(0.05, 0.14, (loc[0], loc[1], loc[2] + 0.07), "dark", seg=6)

    def lamps(self, x, y, z, r=0.09, guard=False):
        self.cyl(r * 1.35, 0.14, (x - 0.05, y, z), "dark", "x", seg=12, mirror=True)
        self.cyl(r, 0.05, (x + 0.035, y, z), "lamp", "x", seg=12, mirror=True)
        if guard:
            self.box((0.03, r * 3.2, 0.03), (x + 0.12, y, z + r * 1.7), "dark", bevel=0, mirror=True)
            for q in (-1, 1):
                self.box((0.03, 0.03, r * 3.4), (x + 0.12, y + q * r * 1.5, z), "dark", bevel=0, mirror=True)

    def grille(self, size, loc, n=6, axis="x", color="dark"):
        sx, sy, sz = size
        self.box(size, loc, color, bevel=0.01)
        for i in range(n):
            t = (i + 0.5) / n - 0.5
            if axis == "x":
                self.box((sx / n * 0.45, sy * 0.96, 0.05), (loc[0] + sx * t, loc[1], loc[2] + sz / 2 + 0.01), "steel", bevel=0)
            else:
                self.box((sx * 0.96, sy / n * 0.45, 0.05), (loc[0], loc[1] + sy * t, loc[2] + sz / 2 + 0.01), "steel", bevel=0)

    def smoke_tubes(self, loc, n=4, side=1):
        """Smoke grenade dischargers on both sides of a turret."""
        x, y, z = loc
        self.box((n * 0.15 + 0.05, 0.06, 0.16), (x + (n - 1) * 0.075, y - 0.05, z - 0.04), "camo2", bevel=0, mirror=True)
        for i in range(n):
            self.cyl(0.062, 0.34, (x + i * 0.15, y + 0.05, z + 0.05), "camo2", seg=8, rot=(-42, 26, 0), mirror=True)
            self.cyl(0.045, 0.02, (x + i * 0.15 + 0.075, y + 0.155, z + 0.175), "hole", seg=8, rot=(-42, 26, 0), mirror=True)

    def crate(self, size, loc, color="camo2", mirror=False):
        """Stowage box with a lid, straps and a latch."""
        self.box(size, loc, color, bevel=0.04, mirror=mirror)
        sx, sy, sz = size
        x, y, z = loc
        self.box((sx * 1.03, sy * 1.03, sz * 0.06), (x, y, z + sz * 0.26), "dark", bevel=0, mirror=mirror)
        for q in (-0.28, 0.28):
            self.box((sx * 0.07, sy * 1.045, sz * 1.02), (x + sx * q, y, z), "dark", bevel=0, mirror=mirror)

    def machine_gun(self, loc, length=0.9, shield=False):
        """Machine gun on a pintle with its ammunition box, grips and, if wanted, a gun shield."""
        x, y, z = loc
        self.cyl(0.055, 0.32, (x, y, z), "dark", seg=8)
        self.box((0.62, 0.11, 0.16), (x + 0.02, y, z + 0.22), "gunmetal", bevel=0.02)
        self.box((0.30, 0.13, 0.05), (x + 0.06, y, z + 0.32), "gunmetal", bevel=0)
        self.cyl(0.045, length * 0.55, (x + 0.33 + length * 0.27, y, z + 0.235), "gunmetal", "x", seg=8)
        self.cyl(0.026, length, (x + 0.33 + length / 2, y, z + 0.235), "gunmetal", "x", seg=8)
        self.cyl(0.042, 0.10, (x + 0.33 + length, y, z + 0.235), "gunmetal", "x", seg=8)
        self.box((0.24, 0.17, 0.22), (x + 0.08, y + 0.16, z + 0.20), "olive", bevel=0.02)
        self.box((0.05, 0.20, 0.05), (x - 0.34, y, z + 0.24), "dark", bevel=0)
        if shield:
            self.box((0.03, 0.30, 0.46), (x + 0.36, y + 0.24, z + 0.30), "camo", bevel=0.01, rot=(0, -10, 0))
            self.box((0.03, 0.30, 0.46), (x + 0.36, y - 0.24, z + 0.30), "camo", bevel=0.01, rot=(0, -10, 0))
            self.box((0.03, 0.78, 0.14), (x + 0.33, y, z + 0.56), "camo", bevel=0, rot=(0, -10, 0))

    DIGITS = {
        "0": "abcdef",
        "1": "bc",
        "2": "abged",
        "3": "abgcd",
        "4": "fgbc",
        "5": "afgcd",
        "6": "afgedc",
        "7": "abc",
        "8": "abcdefg",
        "9": "abcdfg",
    }

    def digits(self, text, x, y, z, h, turn=0, color="line", t=0.22):
        """Large numbers painted on the ground or a deck. They are read from the direction of -X when turn is 0."""
        w = h * 0.5
        with self.at(x, y, z, turn):
            for i, ch in enumerate(text):
                oy = ((len(text) - 1) / 2 - i) * w * 1.6
                for s in self.DIGITS[ch]:
                    px, py, sx, sy = {
                        "a": (h / 2, 0, t, w),
                        "b": (h / 4, -w / 2, h / 2, t),
                        "c": (-h / 4, -w / 2, h / 2, t),
                        "d": (-h / 2, 0, t, w),
                        "e": (-h / 4, w / 2, h / 2, t),
                        "f": (h / 4, w / 2, h / 2, t),
                        "g": (0, 0, t, w),
                    }[s]
                    self.box((sx + t * 0.5, sy + t * 0.5, 0.012), (px, oy + py, 0), color, bevel=0)

    def number(self, text, x, y, z, h=0.26, color="line", turn=0, lean=0):
        """Number painted on both sides of a vehicle or ship. turn follows a wall that runs inwards to the front, lean one that leans outwards."""
        w, t = h * 0.5, h * 0.15
        for side in (1, -1):
            with self.at(x, side * y, z, -side * turn, tilt=-side * lean):
                for i, ch in enumerate(text):
                    c = -side * (i - (len(text) - 1) / 2) * w * 1.75
                    for s in self.DIGITS[ch]:
                        dx, dz, sx, sz = {
                            "a": (0, h / 2, w, t),
                            "g": (0, 0, w, t),
                            "d": (0, -h / 2, w, t),
                            "b": (w / 2, h / 4, t, h / 2),
                            "c": (w / 2, -h / 4, t, h / 2),
                            "e": (-w / 2, -h / 4, t, h / 2),
                            "f": (-w / 2, h / 4, t, h / 2),
                        }[s]
                        self.box((sx + t * 0.6, 0.012 + h * 0.02, sz + t * 0.6), (c - side * dx, 0, dz), color, bevel=0)

    # ----- output ---------------------------------------------------------
    def triangles(self):
        return sum(len(f.verts) - 2 for p in self.parts for f in p.bm.faces)

    def _shadows(self, rays=20, reach=None):
        """Soft contact shadows, stored per corner."""
        verts, polys, base = [], [], 0
        for p in self.parts:
            p.bm.verts.ensure_lookup_table()
            for i, v in enumerate(p.bm.verts):
                v.index = i
                verts.append(v.co + p.pivot)
            polys += [[v.index + base for v in f.verts] for f in p.bm.faces]
            base += len(p.bm.verts)
        if not polys:
            return
        lo = Vector([min(v[i] for v in verts) for i in range(3)])
        hi = Vector([max(v[i] for v in verts) for i in range(3)])
        size = (hi - lo).length
        reach = reach or min(size * 0.28, 9)
        # ground plane
        n = len(verts)
        s = size * 2
        verts += [Vector((-s, -s, lo.z - 0.02)), Vector((s, -s, lo.z - 0.02)), Vector((s, s, lo.z - 0.02)), Vector((-s, s, lo.z - 0.02))]
        polys.append([n, n + 1, n + 2, n + 3])
        tree = BVHTree.FromPolygons(verts, polys)
        dirs = []
        for i in range(rays):  # even spread over the hemisphere
            z = math.sqrt((i + 0.5) / rays)
            a = i * 2.399963
            q = math.sqrt(1 - z * z)
            dirs.append(Vector((math.cos(a) * q, math.sin(a) * q, z)))
        for p in self.parts:
            if p.name == "leaves":
                continue  # leaf cards bring their own shading
            p.bm.normal_update()
            cache = {}
            for f in p.bm.faces:
                nrm = f.normal
                t = nrm.orthogonal()
                b = nrm.cross(t)
                c = f.calc_center_median()
                for l in f.loops:
                    key = (l.vert.index, round(nrm.x, 1), round(nrm.y, 1), round(nrm.z, 1))
                    ao = cache.get(key)
                    if ao is None:
                        o = l.vert.co.lerp(c, 0.08) + p.pivot + nrm * 0.02
                        hit = 0
                        for d in dirs:
                            w = t * d.x + b * d.y + nrm * d.z
                            r = tree.ray_cast(o, w, reach)
                            if r[0] is not None:
                                hit += 1 - 0.75 * r[3] / reach
                        ao = cache[key] = 1 - hit / rays
                    u = l[p.uv2].uv
                    l[p.uv2].uv = (u[0], 1 - max(0.12, ao))

    def subdivide(self, longest):
        """Splits big faces so that shadows have enough points to live on."""
        for p in self.parts:
            for _ in range(4):
                edges = [e for e in p.bm.edges if e.calc_length() > longest]
                if not edges:
                    break
                bmesh.ops.subdivide_edges(p.bm, edges=edges, cuts=1, use_grid_fill=True)

    def export(self, path, shadows=True, longest=None):
        if longest:
            self.subdivide(longest)
        if shadows:
            self._shadows()
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mat = bpy.data.materials.new("model")
        objs = {}
        root = bpy.data.objects.new(self.name, None)
        bpy.context.scene.collection.objects.link(root)
        for p in self.parts:
            if not p.bm.faces and p.name == "body" and len(self.parts) == 1:
                raise RuntimeError(self.name + " is empty")
            if p.bm.faces:
                bmesh.ops.triangulate(p.bm, faces=[f for f in p.bm.faces if len(f.verts) > 4])
                mesh = bpy.data.meshes.new(p.name)
                p.bm.to_mesh(mesh)
                mesh.materials.append(mat)
                ob = bpy.data.objects.new(p.name, mesh)
                mesh.color_attributes.active_color_index = 0
                mesh.color_attributes.render_color_index = 0
                if p.nrm:
                    mesh.normals_split_custom_set_from_vertices([tuple(v[p.nrm]) for v in p.bm.verts])
            else:
                ob = bpy.data.objects.new(p.name, None)
            bpy.context.scene.collection.objects.link(ob)
            objs[p.name] = (ob, p)
        for name, (ob, p) in objs.items():
            if p.parent and p.parent in objs:
                ob.parent = objs[p.parent][0]
                ob.location = p.pivot - objs[p.parent][1].pivot
            else:
                ob.parent = root
                ob.location = p.pivot
        for i, (name, pos, owner) in enumerate(self.marks):
            e = bpy.data.objects.new(f"{name}_{i}", None)
            bpy.context.scene.collection.objects.link(e)
            ob, p = objs[owner]
            e.parent = ob
            e.location = pos - p.pivot
        tri = self.triangles()
        bpy.ops.export_scene.gltf(
            filepath=path,
            export_format="GLB",
            export_yup=True,
            export_apply=False,
            export_vertex_color="ACTIVE",
            export_all_vertex_colors=False,
            export_materials="EXPORT",
            export_animations=False,
            export_skins=False,
            export_morph=False,
            export_lights=False,
            export_cameras=False,
        )
        for p in self.parts:
            p.bm.free()
        return tri
