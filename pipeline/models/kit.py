"""
Building blocks for every 3D model in the game. Runs inside Blender (see build_models.py).

Directions: +X is forward, +Z is up, 1 unit is 1 metre.
Every face carries its material in vertex data, so all models share one material in the game:
  colour RGB   base colour (sRGB numbers, as in a paint program)
  colour A     0 = plain, 0.04 = ribbed sheet metal, 0.07 = concrete with joints, 0.10 = small panels (aircraft, missiles),
               0.115 = large plates (ships), 0.25 = wall with windows, 0.5 = camouflage of the army, 0.75 = glass wall, 1 = team colour
  UV 1         metallic, roughness
  UV 2         glow, ambient shadow
"""
import bpy, bmesh, math, random
from contextlib import contextmanager
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

PLAIN, SHEET, BLOCK, PANEL, PLATE, CAMO, TEAM = 0.0, 0.04, 0.07, 0.10, 0.115, 0.5, 1.0
# name: (red, green, blue, kind, metallic, roughness, glow)
PAINT = {
    "camo": (.78, .78, .78, CAMO, .05, .62, 0), "camo2": (.60, .60, .60, CAMO, .05, .66, 0), "camo3": (.92, .92, .92, CAMO, .05, .6, 0),
    "team": (.95, .95, .95, TEAM, .1, .45, 0), "team2": (.65, .65, .65, TEAM, .1, .5, 0),
    "steel": (.42, .44, .46, PLAIN, .75, .42, 0), "dark": (.10, .105, .11, PLAIN, .3, .6, 0), "gun": (.17, .18, .19, PLAIN, .7, .38, 0),
    "rubber": (.055, .055, .06, PLAIN, 0, .9, 0), "track": (.13, .12, .11, PLAIN, .45, .7, 0), "chrome": (.72, .74, .76, PLAIN, .95, .2, 0),
    "glass": (.05, .09, .13, PLAIN, .5, .08, 0), "canopy": (.16, .13, .05, PLAIN, .8, .08, 0), "lamp": (1, .93, .75, PLAIN, 0, .3, 1.6),
    "red_lamp": (1, .12, .08, PLAIN, 0, .3, 2.2), "green_lamp": (.2, 1, .45, PLAIN, 0, .3, 1.8), "screen": (.25, .75, 1, PLAIN, 0, .3, 1.4),
    "engine": (1, .45, .12, PLAIN, 0, .5, 2.6), "window": (.10, .14, .19, PLAIN, .45, .12, .5),
    "concrete": (.56, .55, .52, PLAIN, 0, .86, 0), "concrete2": (.43, .43, .42, PLAIN, 0, .88, 0), "asphalt": (.17, .17, .18, PLAIN, 0, .92, 0),
    "line": (.86, .86, .82, PLAIN, 0, .7, 0), "yellow": (.89, .66, .10, PLAIN, 0, .6, 0), "hazard": (.84, .36, .08, PLAIN, 0, .6, 0),
    "white": (.86, .87, .87, PLAIN, .05, .5, 0), "grey": (.52, .54, .56, PLAIN, .1, .6, 0), "navy": (.40, .45, .50, PLAIN, .2, .52, 0), "navy2": (.28, .32, .36, PLAIN, .2, .6, 0),
    "wood": (.36, .24, .14, PLAIN, 0, .82, 0), "sandbag": (.55, .47, .33, PLAIN, 0, .95, 0), "brick": (.47, .25, .18, PLAIN, 0, .88, 0), "rust": (.40, .22, .12, PLAIN, .3, .8, 0),
    "skin": (.66, .47, .35, PLAIN, 0, .65, 0), "boot": (.09, .08, .07, PLAIN, 0, .8, 0), "missile": (.80, .81, .80, PLAIN, .2, .45, 0), "warhead": (.72, .15, .11, PLAIN, .2, .5, 0),
    "leaf": (.17, .30, .09, PLAIN, 0, .85, 0), "bark": (.22, .16, .11, PLAIN, 0, .95, 0), "rock": (.42, .40, .37, PLAIN, 0, .92, 0), "water": (.06, .19, .24, PLAIN, .3, .08, 0),
    "tarp": (.33, .34, .24, PLAIN, 0, .95, 0), "copper": (.24, .50, .43, PLAIN, .2, .6, 0), "gold": (.84, .62, .22, PLAIN, .85, .3, 0),
    # aircraft in the colours they really have
    "sky_light": (.58, .61, .63, PANEL, .12, .52, 0), "sky_mid": (.45, .48, .51, PANEL, .12, .52, 0), "sky_dark": (.33, .36, .39, PANEL, .12, .52, 0), "sky_belly": (.66, .69, .71, PANEL, .1, .55, 0),
    "stealth": (.36, .38, .40, PANEL, .35, .40, 0), "stealth2": (.29, .31, .33, PANEL, .35, .42, 0), "night": (.20, .21, .225, PANEL, .2, .5, 0), "night2": (.155, .165, .18, PANEL, .2, .52, 0), "edge": (.50, .51, .50, PANEL, .1, .6, 0),
    "east_light": (.56, .65, .71, PANEL, .1, .5, 0), "east_blue": (.36, .47, .57, PANEL, .1, .5, 0), "east_dark": (.27, .35, .43, PANEL, .1, .5, 0), "east_green": (.33, .39, .30, PANEL, .05, .62, 0), "east_brown": (.45, .38, .28, PANEL, .05, .62, 0), "east_belly": (.60, .69, .74, PANEL, .1, .55, 0),
    "silver": (.70, .72, .74, PANEL, .72, .34, 0), "olive": (.30, .31, .22, PANEL, .05, .68, 0), "olive_dark": (.21, .225, .165, PANEL, .05, .7, 0), "radome": (.24, .25, .27, PLAIN, .05, .6, 0), "radome_light": (.66, .68, .69, PLAIN, .05, .55, 0),
    "burnt": (.30, .27, .25, PLAIN, .85, .36, 0), "petal": (.20, .19, .19, PLAIN, .8, .42, 0), "hole": (.02, .02, .022, PLAIN, 0, .95, 0), "seat": (.13, .14, .12, PLAIN, 0, .9, 0), "visor": (.55, .38, .10, PLAIN, .8, .1, 0),
    # missiles and bombs
    "round": (.80, .81, .80, PANEL, .15, .45, 0), "round_grey": (.56, .58, .60, PANEL, .2, .48, 0), "bomb": (.27, .29, .21, PANEL, .05, .66, 0), "bomb_grey": (.47, .49, .50, PANEL, .15, .55, 0), "band_yellow": (.86, .68, .12, PLAIN, 0, .55, 0), "band_brown": (.40, .24, .12, PLAIN, 0, .6, 0), "band_black": (.07, .07, .075, PLAIN, 0, .6, 0), "band_red": (.62, .11, .08, PLAIN, 0, .55, 0),
    # buildings
    "sheet": (.60, .61, .60, SHEET, .35, .55, 0), "sheet_dark": (.36, .39, .41, SHEET, .35, .55, 0), "sheet_green": (.33, .38, .31, SHEET, .25, .6, 0), "sheet_tan": (.63, .56, .44, SHEET, .2, .62, 0), "sheet_blue": (.30, .39, .47, SHEET, .3, .55, 0), "sheet_white": (.80, .81, .80, SHEET, .2, .5, 0), "sheet_rust": (.42, .29, .21, SHEET, .3, .75, 0),
    "slab": (.60, .585, .55, BLOCK, 0, .88, 0), "slab_dark": (.42, .42, .41, BLOCK, 0, .9, 0), "slab_tan": (.66, .59, .47, BLOCK, 0, .9, 0), "apron": (.55, .545, .525, BLOCK, 0, .92, 0), "tarmac": (.20, .20, .205, PLAIN, 0, .93, 0), "roofing": (.30, .30, .30, BLOCK, 0, .95, 0), "gravel": (.47, .45, .41, PLAIN, 0, .98, 0), "earth": (.36, .29, .21, PLAIN, 0, 1.0, 0), "turf": (.27, .33, .16, PLAIN, 0, .98, 0),
    "pipe": (.62, .64, .65, PLAIN, .7, .35, 0), "tank_white": (.82, .83, .82, PLATE, .15, .42, 0), "tank_grey": (.55, .57, .58, PLATE, .3, .45, 0), "wire": (.30, .31, .32, PLAIN, .6, .5, 0), "insulator": (.42, .20, .12, PLAIN, .1, .3, 0),
    "curtain": (.17, .25, .31, .75, .55, .16, 0), "curtain_dark": (.09, .11, .13, .75, .6, .14, 0), "curtain_bronze": (.28, .22, .15, .75, .55, .18, 0),
    "net_green": (.25, .30, .17, PLAIN, 0, .98, 0), "net_tan": (.50, .43, .29, PLAIN, 0, .98, 0), "brick_red": (.45, .25, .19, BLOCK, 0, .9, 0), "box_red": (.45, .16, .12, SHEET, .25, .6, 0), "box_green": (.18, .32, .24, SHEET, .25, .6, 0), "box_orange": (.66, .34, .12, SHEET, .25, .6, 0), "box_grey": (.50, .52, .53, SHEET, .25, .6, 0),
    "oil": (.025, .022, .02, PLAIN, .4, .10, 0), "coal": (.06, .06, .062, PLAIN, 0, .9, 0), "steam_white": (.88, .89, .88, PLAIN, 0, .6, 0),
    "lens": (.10, .05, .16, PLAIN, .6, .06, 0), "gunmetal": (.13, .135, .14, PLAIN, .7, .42, 0), "navy_grey": (.42, .46, .49, PLATE, .1, .6, 0),
    # ships
    "rubber_tile": (.062, .066, .072, PLATE, .1, .62, 0), "bronze": (.52, .36, .17, PLAIN, .85, .35, 0),
    "hull": (.47, .50, .53, PLATE, .15, .55, 0), "hull_dark": (.33, .36, .39, PLATE, .15, .6, 0), "deck": (.27, .29, .31, PLATE, .05, .85, 0), "waterline": (.36, .10, .08, PLAIN, 0, .7, 0), "super": (.55, .58, .60, PLATE, .12, .55, 0),
}

def paint(name, r, g, b, kind=PLAIN, metal=0, rough=.8, glow=0): PAINT[name] = (r, g, b, kind, metal, rough, glow)

class Part:
    """One movable piece of a model, such as the hull or the turret."""
    def __init__(self, name, pivot, parent=None):
        self.name, self.pivot, self.parent = name, Vector(pivot), parent
        self.bm = bmesh.new()
        self.col = self.bm.loops.layers.float_color.new("Col")
        self.uv1 = self.bm.loops.layers.uv.new("Mat")
        self.uv2 = self.bm.loops.layers.uv.new("Fx")
        self.shade = {}

class Model:
    def __init__(self, name):
        self.name, self.parts, self.marks = name, [], []
        self.now = None
        self.jitter = random.Random(name)
        self.frame = Matrix.Identity(4)
        self.begin("body")

    def begin(self, name, pivot=(0, 0, 0), parent=None):
        p = Part(name, self.frame @ Vector(pivot), parent); self.parts.append(p); self.now = p; return p

    @contextmanager
    def at(self, x=0, y=0, z=0, turn=0, k=1, tilt=0):
        """Everything inside is built around this point, turned to the left by so many degrees, tilted about X and k times as big."""
        old = self.frame
        self.frame = old @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Scale(k, 4)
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
    def _add(self, tmp, mat, color, smooth=False, vary=.035):
        """Copies a temporary mesh into the current part with one paint."""
        p = self.now
        k = 1 + self.jitter.uniform(-vary, vary)
        tmp.transform(self.frame @ mat)
        if callable(color): tmp.normal_update()
        else: r, g, b, kind, metal, rough, glow = PAINT[color]
        vmap = {}
        for v in tmp.verts: vmap[v] = p.bm.verts.new(v.co - p.pivot)
        for f in tmp.faces:
            try: nf = p.bm.faces.new([vmap[v] for v in f.verts])
            except ValueError: continue
            nf.smooth = f.smooth or smooth
            # a function may choose the paint of every face from its middle and its direction
            if callable(color): r, g, b, kind, metal, rough, glow = PAINT[color(f.calc_center_median(), f.normal)]
            for l in nf.loops:
                l[p.col] = (min(1, r * k), min(1, g * k), min(1, b * k), kind)
                l[p.uv1].uv = (metal, 1 - rough)   # glTF flips V
                l[p.uv2].uv = (glow, 0)
        tmp.free()

    @staticmethod
    def _mat(loc, rot, scale=(1, 1, 1)):
        return Matrix.Translation(Vector(loc)) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*scale, 1))

    def _mirrored(self, mirror, loc, rot, make):
        make(Matrix.Identity(4))
        if mirror: make(Matrix.Diagonal((1, -1, 1, 1)))

    def _emit(self, build, loc, rot, color, mirror=False, smooth=False, scale=(1, 1, 1)):
        for flip in ((False, True) if mirror else (False,)):
            tmp = build()
            m = self._mat(loc, rot, scale)
            if flip:
                m = Matrix.Diagonal((1, -1, 1, 1)) @ m
                bmesh.ops.reverse_faces(tmp, faces=tmp.faces)
            self._add(tmp, m, color, smooth)

    def box(self, size, loc, color, bevel=.04, rot=(0, 0, 0), top=(1, 1), shift=(0, 0), mirror=False, seg=1):
        """Block. top scales the upper face, shift moves it, which gives sloped armour."""
        sx, sy, sz = size
        def build():
            bm = bmesh.new()
            bmesh.ops.create_cube(bm, size=1)
            for v in bm.verts:
                if v.co.z > 0: v.co.x = v.co.x * top[0] + shift[0] / sx; v.co.y = v.co.y * top[1] + shift[1] / sy
                v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
            b = min(bevel, min(sx, sy, sz) * .45 * min(1, *top))
            if b > .004: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, segments=seg, affect="EDGES", profile=.6)
            return bm
        self._emit(build, loc, rot, color, mirror)

    def prism(self, pts, width, loc, color, bevel=.04, rot=(0, 0, 0), mirror=False, taper=1.0):
        """Side outline (x, z) extruded along Y. taper narrows the points with the highest z."""
        zs = [p[1] for p in pts]; lo, hi = min(zs), max(zs)
        def build():
            bm = bmesh.new()
            rows = []
            for s in (-.5, .5):
                rows.append([bm.verts.new((x, s * width * (1 + (taper - 1) * (z - lo) / max(1e-6, hi - lo)), z)) for x, z in pts])
            n = len(pts)
            bm.faces.new(rows[0]); bm.faces.new(rows[1][::-1])
            for i in range(n): bm.faces.new((rows[0][(i + 1) % n], rows[0][i], rows[1][i], rows[1][(i + 1) % n]))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if bevel > .004: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
            return bm
        self._emit(build, loc, rot, color, mirror)

    def plan(self, pts, height, loc, color, bevel=.04, top=1.0, rot=(0, 0, 0), mirror=False, shift=(0, 0)):
        """Outline seen from above (x, y) extruded upwards. top scales the upper outline."""
        def build():
            bm = bmesh.new()
            a = [bm.verts.new((x, y, 0)) for x, y in pts]
            b = [bm.verts.new((x * top + shift[0], y * top + shift[1], height)) for x, y in pts]
            n = len(pts)
            bm.faces.new(a[::-1]); bm.faces.new(b)
            for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if bevel > .004: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
            return bm
        self._emit(build, loc, rot, color, mirror)

    def cyl(self, r, h, loc, color, axis="z", r2=None, seg=16, mirror=False, bevel=0, rot=(0, 0, 0), cap=True, smooth=True):
        """Cylinder or cone centred on loc."""
        turn = {"z": (0, 0, 0), "x": (0, 90, 0), "y": (90, 0, 0)}[axis]
        def build():
            bm = bmesh.new()
            bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
            if bevel > .004:
                bmesh.ops.bevel(bm, geom=[e for e in bm.edges if any(len(f.verts) > 4 for f in e.link_faces)], offset=bevel, segments=1, affect="EDGES")
            for f in bm.faces: f.smooth = smooth and len(f.verts) == 4
            bm.transform(Euler([math.radians(a) for a in turn]).to_matrix().to_4x4())
            return bm
        self._emit(build, loc, rot, color, mirror)

    def ball(self, r, loc, color, scale=(1, 1, 1), seg=12, half=False, mirror=False, rot=(0, 0, 0)):
        def build():
            bm = bmesh.new()
            bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(6, seg // 2 + 2), radius=r)
            if half: bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -r * .05], context="VERTS")
            for f in bm.faces: f.smooth = True
            return bm
        self._emit(build, loc, rot, color, mirror, scale=scale)

    def loft(self, rings, color, seg=14, square=2.0, mirror=False, loc=(0, 0, 0), rot=(0, 0, 0), cap=True, axis="x", smooth=True):
        """Smooth body through cross sections (x, half width, half height, centre z). square 2 is round, 4 is boxy."""
        def build():
            bm = bmesh.new(); loops = []
            for ring in rings:
                x, w, h, z = ring[:4]; sq = ring[4] if len(ring) > 4 else square
                loop = []
                for i in range(seg):
                    a = math.tau * i / seg
                    c, s = math.cos(a), math.sin(a)
                    y = math.copysign(abs(c) ** (2 / sq), c) * w; zz = math.copysign(abs(s) ** (2 / sq), s) * h + z
                    loop.append(bm.verts.new((x, y, zz) if axis == "x" else (y, zz, x) if axis == "z" else (y, x, zz)))
                loops.append(loop)
            for a, b in zip(loops, loops[1:]):
                for i in range(seg):
                    f = bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i])); f.smooth = smooth
            if cap: bm.faces.new(loops[0][::-1]); bm.faces.new(loops[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm
        self._emit(build, loc, rot, color, mirror)

    def wing(self, root, tip, color, thick=.12, mirror=True, bevel=0):
        """Flat wing. root and tip are (x front, x back, y, z)."""
        def build():
            bm = bmesh.new()
            (a, b, y0, z0), (c, d, y1, z1) = root, tip
            t0, t1 = thick, thick * .35
            def section(f, r, y, z, t):
                m = f + (r - f) * .35
                return [bm.verts.new(p) for p in ((f, y, z), (m, y, z + t / 2), (r, y, z), (m, y, z - t / 2))]
            s0, s1 = section(a, b, y0, z0, t0), section(c, d, y1, z1, t1)
            for i in range(4): bm.faces.new((s0[i], s0[(i + 1) % 4], s1[(i + 1) % 4], s1[i]))
            bm.faces.new(s0[::-1]); bm.faces.new(s1)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm
        self._emit(build, (0, 0, 0), (0, 0, 0), color, mirror)

    def hull(self, rings, color, seg=20, fine=3, loc=(0, 0, 0), rot=(0, 0, 0), mirror=False, cap=True, axis="x"):
        """Smooth body like that of an aircraft. Rings: (x, half width, height above, depth below, centre z, squareness), joined by a soft curve."""
        rows = [tuple(r) + (2.0,) * (6 - len(r)) for r in rings]; n = len(rows); full = []
        def soft(a, b, c, d, t, ha, hb, hc):
            """Curve through b and c that never overshoots."""
            s0, s1, s2 = (b - a) / ha if ha else 0, (c - b) / hb, (d - c) / hc if hc else 0
            def slope(p, q): return 0 if p * q <= 0 else 2 * p * q / (p + q)
            m0 = slope(s0, s1) if ha else s1; m1 = slope(s1, s2) if hc else s1
            t2, t3 = t * t, t * t * t
            return (2 * t3 - 3 * t2 + 1) * b + (t3 - 2 * t2 + t) * hb * m0 + (-2 * t3 + 3 * t2) * c + (t3 - t2) * hb * m1
        for i in range(n - 1):
            a, b, c, d = rows[max(0, i - 1)], rows[i], rows[i + 1], rows[min(n - 1, i + 2)]
            for k in range(fine):
                t = k / fine
                full.append([b[0] + (c[0] - b[0]) * t] + [soft(a[j], b[j], c[j], d[j], t, b[0] - a[0], c[0] - b[0], d[0] - c[0]) for j in range(1, 6)])
        full.append(rows[-1])
        def build():
            bm = bmesh.new(); loops = []
            for x, w, up, down, z, sq in full:
                loop = []
                for i in range(seg):
                    a = math.tau * (i + .5) / seg; c, s = math.cos(a), math.sin(a)
                    y = math.copysign(abs(c) ** (2 / sq), c) * max(w, .004); zz = math.copysign(abs(s) ** (2 / sq), s) * max(up if s > 0 else down, .004) + z
                    loop.append(bm.verts.new((x, y, zz) if axis == "x" else (y, zz, x)))
                loops.append(loop)
            for a, b in zip(loops, loops[1:]):
                for i in range(seg): bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i])).smooth = True
            if cap: bm.faces.new(loops[0][::-1]); bm.faces.new(loops[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm
        self._emit(build, loc, rot, color, mirror)

    PROFILE = (0, .012, .05, .14, .30, .52, .76, 1.0)
    def aero(self, sections, color, mirror=True, up=False, loc=(0, 0, 0), rot=(0, 0, 0), flap=0, flap_color="hole", rough=False):
        """Wing or fin with a real profile. Sections from root to tip: (x front, x back, distance out, height, thickness).
        up=True turns it into a fin: distance is the height then, and height the shift sideways. flap: where the control surfaces begin (0..1)."""
        cs = (0, .03, .2, .55, 1.0) if rough else self.PROFILE
        def half(c): return 5 * (.2969 * math.sqrt(c) - .1260 * c - .3516 * c * c + .2843 * c ** 3 - .1036 * c ** 4)
        def spot(s, c, side):
            f, b, o, h, t = s; q = side * half(c) * t / 1.0
            return (f + (b - f) * c, q + h, o) if up else (f + (b - f) * c, o, h + q)
        def build():
            bm = bmesh.new(); rows = []
            for s in sections: rows.append([bm.verts.new(spot(s, c, 1)) for c in cs] + [bm.verts.new(spot(s, c, -1)) for c in cs[-2:0:-1]])
            n = len(rows[0])
            for a, b in zip(rows, rows[1:]):
                for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i])).smooth = True
            bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            return bm
        self._emit(build, loc, rot, color, mirror)
        if flap:  # gaps of the control surfaces
            def gaps():
                bm = bmesh.new()
                for side in ((1, -1) if up else (1,)):
                    for a, b in zip(sections, sections[1:]):
                        wa, wb = .022 / max(.2, abs(a[1] - a[0])), .022 / max(.2, abs(b[1] - b[0]))
                        q = [Vector(spot(a, flap, side)), Vector(spot(a, flap + wa, side)), Vector(spot(b, flap + wb, side)), Vector(spot(b, flap, side))]
                        lift = Vector((0, side * .006, 0) if up else (0, 0, side * .006)); bm.faces.new([bm.verts.new(v + lift) for v in q])
                bm.normal_update()
                for f in bm.faces:
                    if (f.normal.y if up else f.normal.z) * (1 if not up else (1 if f.calc_center_median().y > sections[0][3] else -1)) < 0: f.normal_flip()
                return bm
            self._emit(gaps, loc, rot, flap_color, mirror)

    # ----- things that many models share -----------------------------------
    def exhaust(self, x, y, z, r, length=.9, petals=14, mirror=True, color="petal", glow=True):
        """Jet nozzle: ring of petals, dark inside, a hint of fire deep in it."""
        mir = mirror and y != 0
        self.cyl(r * 1.04, length * .4, (x + length * .55, y, z), "burnt", "x", seg=18, mirror=mir, cap=False)
        def build():
            bm = bmesh.new()
            for i in range(petals):
                a0, a1 = math.tau * (i + .08) / petals, math.tau * (i + .92) / petals
                v = [bm.verts.new((px, math.cos(a) * pr, math.sin(a) * pr)) for px, pr, a in ((length * .4, r * 1.03, a0), (length * .4, r * 1.03, a1), (0, r * .80, a1), (0, r * .80, a0))]
                bm.faces.new(v)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            for f in bm.faces:
                c = f.calc_center_median(); c.x = 0
                if f.normal.dot(c) < 0: f.normal_flip()
            return bm
        self._emit(build, (x, y, z), (0, 0, 0), color, mir)
        self.cyl(r * .79, length * .5, (x + length * .27, y, z), "hole", "x", r2=r * .93, seg=18, mirror=mir)
        self.cyl(r * .5, .03, (x + .02, y, z), "burnt", "x", seg=14, mirror=mir)
        if glow: self.cyl(r * .3, .035, (x + .01, y, z), "engine", "x", seg=12, mirror=mir)
        self.mark("jet", (x - .1, y, z))
        if mir: self.mark("jet", (x - .1, -y, z))

    def ordnance(self, kind, loc, length=None, mirror=True, r=None, rot=(0, 0, 0)):
        """Missiles, bombs and tanks that hang below aircraft, in the colours of the real things."""
        x, y, z = loc; k = dict(mirror=mirror, rot=rot)
        L, R = {"short": (2.9, .065), "medium": (3.7, .09), "ground": (2.5, .15), "radar": (4.2, .13), "bomb": (2.2, .14), "guided": (3.0, .14), "big": (3.9, .23), "tank": (5.2, .33), "rockets": (1.9, .2), "cruise": (4.4, .26), "small": (1.8, .1)}[kind]
        L, R = length or L, r or R; body = {"short": "round_grey", "medium": "round", "ground": "olive", "radar": "round", "bomb": "bomb", "guided": "bomb", "big": "bomb", "tank": "sky_light", "rockets": "olive", "cruise": "round_grey", "small": "bomb_grey"}[kind]
        def fins(px, span, chord, color="round_grey", sweep=.5):
            for a in (45, 135):
                self.box((chord, span * 2, .018), (px, y, z), color, bevel=0, rot=(a, 0, 0), mirror=mirror)
        if kind in ("bomb", "guided", "big", "small"):
            self.hull([(x + L * .5, .01, .01, .01, z), (x + L * .40, R * .62, R * .62, R * .62, z), (x + L * .22, R, R, R, z), (x - L * .12, R, R, R, z), (x - L * .34, R * .6, R * .6, R * .6, z), (x - L * .5, R * .42, R * .42, R * .42, z)], body, seg=10, fine=1, mirror=mirror)
            self.cyl(R * 1.02, .06, (x + L * .27, y, z) if False else (x + L * .27, y, z), "band_yellow", "x", seg=10, mirror=mirror)
            fins(x - L * .42, R * (1.7 if kind == "bomb" else 1.45), L * .16, "bomb" if kind == "bomb" else "bomb_grey")
            if kind != "bomb": self.cyl(R * .56, L * .1, (x + L * .46, y, z), "bomb_grey", "x", r2=R * .3, seg=10, mirror=mirror); fins(x + L * .36, R * 1.25, L * .06, "bomb_grey")
        elif kind == "tank":
            self.hull([(x + L * .5, .01, .01, .01, z), (x + L * .30, R * .8, R * .8, R * .8, z), (x + L * .08, R, R, R, z), (x - L * .16, R, R, R, z), (x - L * .5, .03, .03, .03, z)], body, seg=12, fine=2, mirror=mirror); self.box((.5, .02, R * 2.6), (x - L * .42, y, z), body, bevel=0, mirror=mirror)
        elif kind == "rockets":
            self.cyl(R, L, (x, y, z), body, "x", seg=14, mirror=mirror); self.cyl(R * .9, .03, (x + L / 2, y, z), "hole", "x", seg=14, mirror=mirror)
            for i in range(7):
                a = math.tau * i / 6; q = 0 if i == 6 else R * .58
                self.cyl(R * .2, .05, (x + L / 2 + .02, y + math.cos(a) * q, z + math.sin(a) * q), "band_yellow" if i % 2 else "steel", "x", seg=6, mirror=mirror)
        elif kind == "cruise":
            self.hull([(x + L * .5, .02, .02, .05, z), (x + L * .38, R * .9, R * .8, R * .6, z), (x - L * .40, R, R * .85, R * .65, z), (x - L * .5, R * .6, R * .5, R * .5, z)], body, seg=12, fine=1, mirror=mirror); fins(x - L * .44, R * 1.5, L * .08)
        else:
            self.cyl(R, L * .86, (x - L * .07, y, z), body, "x", seg=10, mirror=mirror); self.cyl(R, L * .14, (x + L * .43, y, z), "radome_light" if kind in ("medium", "radar") else "steel", "x", r2=R * .15, seg=10, mirror=mirror)
            self.cyl(R * 1.03, .06, (x + L * .16, y, z), "band_yellow", "x", seg=10, mirror=mirror); self.cyl(R * 1.03, .06, (x - L * .22, y, z), "band_brown", "x", seg=10, mirror=mirror)
            fins(x - L * .43, R * 3.0, L * .09); fins(x + L * (.30 if kind == "short" else .02), R * 2.6, L * .07)

    def pilot(self, loc, look=1, k=1.0):
        """Helmet, shoulders and seat behind the glass."""
        x, y, z = loc
        self.box((.30 * k, .46 * k, .72 * k), (x - .22 * k, y, z + .12 * k), "seat", bevel=.04, rot=(0, -12, 0)); self.box((.26 * k, .44 * k, .34 * k), (x, y, z + .05 * k), "olive_dark", bevel=.08)
        self.ball(.135 * k, (x + .02 * k, y, z + .36 * k), "sky_light", seg=8); self.box((.06 * k, .2 * k, .1 * k), (x + .13 * k, y, z + .36 * k), "visor", bevel=.02)

    def light(self, loc, color="red_lamp", r=.05): self.ball(r, loc, color, seg=6)

    def scale(self, k):
        """Makes the finished model bigger or smaller."""
        for p in self.parts:
            p.pivot *= k
            for v in p.bm.verts: v.co *= k
        self.marks = [(n, pos * k, owner) for n, pos, owner in self.marks]

    def wheel(self, r, w, loc, mirror=True, hub="camo2"):
        """Tyre with tread, steel rim and hub."""
        x, y, z = loc
        self.cyl(r, w, loc, "rubber", "y", seg=20, mirror=mirror, bevel=r * .15)
        for i in range(12): t = i * math.tau / 12; self.box((r * .20, w * .96, r * .05), (x + math.cos(t) * r * .985, y, z + math.sin(t) * r * .985), "rubber", bevel=0, rot=(0, 90 - math.degrees(t), 0), mirror=mirror)
        self.cyl(r * .60, w * 1.03, loc, hub, "y", seg=16, mirror=mirror); self.cyl(r * .46, w * 1.05, loc, "dark", "y", seg=14, mirror=mirror); self.cyl(r * .40, w * 1.08, loc, hub, "y", seg=8, mirror=mirror); self.cyl(r * .17, w * 1.18, loc, hub, "y", seg=8, mirror=mirror)

    def tracks(self, length, height, width, y, x=0, wheels=6, r=None, skirt=None, skirt_color="camo2", rollers=3):
        """Pair of tracks: links all the way around, road wheels, sprocket and idler. skirt is the share of the height that is covered."""
        L, h = length, height; R = h * .33; zc = h - R; flat = L / 2 - h * .62; wr = r or h * .33
        arc = [math.radians(-52 + 142 * i / 5) for i in range(6)]
        pts = [(-flat, .03), (flat, .03)] + [(L / 2 - R + math.cos(t) * R, zc + math.sin(t) * R) for t in arc] + [(-(L / 2 - R + math.cos(t) * R), zc + math.sin(t) * R) for t in arc[::-1]]
        self.prism([(x + px * .985, .05 + pz * .92) for px, pz in pts], width * .84, (0, y, 0), "hole", bevel=0, mirror=True)
        loop = pts + pts[:1]; total = sum(math.dist(p, q) for p, q in zip(loop, loop[1:])); n = int(total / .235); step = total / n; at = step / 2
        for p, q in zip(loop, loop[1:]):
            d = math.dist(p, q); turn = -math.degrees(math.atan2(q[1] - p[1], q[0] - p[0]))
            while at < d: k = at / d; self.box((step * .80, width, .075), (x + p[0] + (q[0] - p[0]) * k, y, p[1] + (q[1] - p[1]) * k), "track", bevel=0, rot=(0, turn, 0), mirror=True); at += step
            at -= d
        for i in range(wheels):
            px = x - flat * .97 + 1.94 * flat * i / (wheels - 1); at_ = (px, y, wr + .07)
            self.cyl(wr, width * 1.02, at_, "rubber", "y", seg=16, mirror=True); self.cyl(wr * .78, width * 1.06, at_, "camo2", "y", seg=14, mirror=True); self.cyl(wr * .52, width * 1.08, at_, "dark", "y", seg=12, mirror=True); self.cyl(wr * .30, width * 1.16, at_, "camo2", "y", seg=8, mirror=True)
        for s in (-1, 1): c = (x + s * (L / 2 - R), y, zc); self.cyl(R * .90, width * 1.02, c, "steel" if s < 0 else "camo2", "y", seg=11 if s < 0 else 16, mirror=True, smooth=s > 0); self.cyl(R * .60, width * 1.07, c, "camo2", "y", seg=12, mirror=True); self.cyl(R * .28, width * 1.16, c, "dark", "y", seg=8, mirror=True)
        for i in range(rollers): self.cyl(h * .085, width * 1.02, (x - flat * .62 + 1.24 * flat * i / max(1, rollers - 1), y, h - .13), "dark", "y", seg=8, mirror=True)
        if skirt:
            sh = h * skirt; n = max(3, int(length / 1.15)); pl = length * .93 / n
            for i in range(n):
                px = x - length * .465 + pl * (i + .5); self.box((pl - .04, .07, sh), (px, y + width / 2 + .09, h - sh / 2 + .08), skirt_color, bevel=.02, mirror=True); self.box((pl - .06, .035, h * .16), (px, y + width / 2 + .08, h - sh + .05), "rubber", bevel=0, mirror=True)
                for q in (-.32, .32): self.box((.07, .03, .07), (px + pl * q, y + width / 2 + .135, h - .06), "dark", bevel=0, mirror=True)

    def barrel(self, length, r, loc, color="camo2", brake=None, sleeve=True, tip="gun"):
        """Gun barrel: heat sleeve in sections, bore evacuator, muzzle."""
        x, y, z = loc
        self.cyl(r * 1.10, length, (x + length / 2, y, z), color, "x", seg=14, r2=r * .90)
        self.cyl(r * 1.55, length * .13, (x + length * .06, y, z), color, "x", seg=14, bevel=.02)
        if sleeve:
            self.cyl(r * 1.55, length * .15, (x + length * .47, y, z), color, "x", seg=14, bevel=.03)
            for k0, k1 in ((.15, .27), (.285, .385), (.56, .70), (.715, .85)): self.cyl(r * 1.24, length * (k1 - k0), (x + length * (k0 + k1) / 2, y, z), color, "x", seg=14)
            for k in (.15, .277, .385, .56, .707, .85): self.cyl(r * 1.32, .05, (x + length * k, y, z), "dark", "x", seg=14)
        if brake:
            for k in (0, 1): self.box((r * 1.8, r * 3.5, r * 2.5), (x + length - r * (1.1 + k * 2.4), y, z), tip, bevel=.02)
            self.cyl(r * 1.15, r * 5, (x + length - r * 2.3, y, z), tip, "x", seg=12)
        else: self.cyl(r * 1.25, r * 2.2, (x + length - r, y, z), tip, "x", seg=14)
        self.cyl(r * .62, .03, (x + length + .012, y, z), "hole", "x", seg=12); self.mark("muzzle", (x + length + .1, y, z))

    def hatch(self, loc, r=.28):
        """Round hatch with a hinge, a handle and three periscopes in front."""
        x, y, z = loc; self.cyl(r * 1.12, .06, (x, y, z + .02), "camo2", seg=18); self.cyl(r, .07, (x, y, z + .07), "camo", bevel=.02, seg=18); self.box((r * .5, .10, .07), (x - r * 1.05, y, z + .07), "dark", bevel=0); self.box((r * .7, .05, .04), (x, y, z + .125), "dark", bevel=0)
        for q in (-38, 0, 38): t = math.radians(q); self.box((.10, .17, .10), (x + math.cos(t) * r * 1.35, y + math.sin(t) * r * 1.35, z + .05), "camo2", bevel=0, rot=(0, 0, q)); self.box((.02, .14, .06), (x + math.cos(t) * (r * 1.35 + .05), y + math.sin(t) * (r * 1.35 + .05), z + .06), "lens", bevel=0, rot=(0, 0, q))
    def antenna(self, loc, h=1.6): self.cyl(.018, h, (loc[0], loc[1], loc[2] + h / 2), "dark", seg=5); self.cyl(.05, .14, (loc[0], loc[1], loc[2] + .07), "dark", seg=6)
    def lamps(self, x, y, z, r=.09, guard=False):
        self.cyl(r * 1.35, .14, (x - .05, y, z), "dark", "x", seg=12, mirror=True); self.cyl(r, .05, (x + .035, y, z), "lamp", "x", seg=12, mirror=True)
        if guard: self.box((.03, r * 3.2, .03), (x + .12, y, z + r * 1.7), "dark", bevel=0, mirror=True); [self.box((.03, .03, r * 3.4), (x + .12, y + q * r * 1.5, z), "dark", bevel=0, mirror=True) for q in (-1, 1)]
    def grille(self, size, loc, n=6, axis="x", color="dark"):
        sx, sy, sz = size; self.box(size, loc, color, bevel=.01)
        for i in range(n):
            t = (i + .5) / n - .5
            if axis == "x": self.box((sx / n * .45, sy * .96, .05), (loc[0] + sx * t, loc[1], loc[2] + sz / 2 + .01), "steel", bevel=0)
            else: self.box((sx * .96, sy / n * .45, .05), (loc[0], loc[1] + sy * t, loc[2] + sz / 2 + .01), "steel", bevel=0)
    def smoke_tubes(self, loc, n=4, side=1):
        """Smoke grenade dischargers on both sides of a turret."""
        x, y, z = loc; self.box((n * .15 + .05, .06, .16), (x + (n - 1) * .075, y - .05, z - .04), "camo2", bevel=0, mirror=True)
        for i in range(n): self.cyl(.062, .34, (x + i * .15, y + .05, z + .05), "camo2", seg=8, rot=(-42, 26, 0), mirror=True); self.cyl(.045, .02, (x + i * .15 + .075, y + .155, z + .175), "hole", seg=8, rot=(-42, 26, 0), mirror=True)
    def crate(self, size, loc, color="camo2", mirror=False):
        """Stowage box with a lid, straps and a latch."""
        self.box(size, loc, color, bevel=.04, mirror=mirror); sx, sy, sz = size; x, y, z = loc
        self.box((sx * 1.03, sy * 1.03, sz * .06), (x, y, z + sz * .26), "dark", bevel=0, mirror=mirror)
        for q in (-.28, .28): self.box((sx * .07, sy * 1.045, sz * 1.02), (x + sx * q, y, z), "dark", bevel=0, mirror=mirror)
    def machine_gun(self, loc, length=.9, shield=False):
        """Machine gun on a pintle with its ammunition box, grips and, if wanted, a gun shield."""
        x, y, z = loc
        self.cyl(.055, .32, (x, y, z), "dark", seg=8); self.box((.62, .11, .16), (x + .02, y, z + .22), "gunmetal", bevel=.02); self.box((.30, .13, .05), (x + .06, y, z + .32), "gunmetal", bevel=0); self.cyl(.045, length * .55, (x + .33 + length * .27, y, z + .235), "gunmetal", "x", seg=8); self.cyl(.026, length, (x + .33 + length / 2, y, z + .235), "gunmetal", "x", seg=8); self.cyl(.042, .10, (x + .33 + length, y, z + .235), "gunmetal", "x", seg=8)
        self.box((.24, .17, .22), (x + .08, y + .16, z + .20), "olive", bevel=.02); self.box((.05, .20, .05), (x - .34, y, z + .24), "dark", bevel=0)
        if shield: self.box((.03, .30, .46), (x + .36, y + .24, z + .30), "camo", bevel=.01, rot=(0, -10, 0)); self.box((.03, .30, .46), (x + .36, y - .24, z + .30), "camo", bevel=.01, rot=(0, -10, 0)); self.box((.03, .78, .14), (x + .33, y, z + .56), "camo", bevel=0, rot=(0, -10, 0))

    DIGITS = {"0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc", "7": "abc", "8": "abcdefg", "9": "abcdfg"}

    def digits(self, text, x, y, z, h, turn=0, color="line", t=.22):
        """Large numbers painted on the ground or a deck. They are read from the direction of -X when turn is 0."""
        w = h * .5
        with self.at(x, y, z, turn):
            for i, ch in enumerate(text):
                oy = ((len(text) - 1) / 2 - i) * w * 1.6
                for s in self.DIGITS[ch]:
                    px, py, sx, sy = {"a": (h / 2, 0, t, w), "b": (h / 4, -w / 2, h / 2, t), "c": (-h / 4, -w / 2, h / 2, t), "d": (-h / 2, 0, t, w), "e": (-h / 4, w / 2, h / 2, t), "f": (h / 4, w / 2, h / 2, t), "g": (0, 0, t, w)}[s]; self.box((sx + t * .5, sy + t * .5, .012), (px, oy + py, 0), color, bevel=0)

    def number(self, text, x, y, z, h=.26, color="line", turn=0, lean=0):
        """Number painted on both sides of a vehicle or ship. turn follows a wall that runs inwards to the front, lean one that leans outwards."""
        w, t = h * .5, h * .15
        for side in (1, -1):
            with self.at(x, side * y, z, -side * turn, tilt=-side * lean):
                for i, ch in enumerate(text):
                    c = -side * (i - (len(text) - 1) / 2) * w * 1.75
                    for s in self.DIGITS[ch]: dx, dz, sx, sz = {"a": (0, h / 2, w, t), "g": (0, 0, w, t), "d": (0, -h / 2, w, t), "b": (w / 2, h / 4, t, h / 2), "c": (w / 2, -h / 4, t, h / 2), "e": (-w / 2, -h / 4, t, h / 2), "f": (-w / 2, h / 4, t, h / 2)}[s]; self.box((sx + t * .6, .012 + h * .02, sz + t * .6), (c - side * dx, 0, dz), color, bevel=0)

    # ----- output ---------------------------------------------------------
    def triangles(self): return sum(len(f.verts) - 2 for p in self.parts for f in p.bm.faces)

    def _shadows(self, rays=20, reach=None):
        """Soft contact shadows, stored per corner."""
        verts, polys, base = [], [], 0
        for p in self.parts:
            p.bm.verts.ensure_lookup_table()
            for i, v in enumerate(p.bm.verts): v.index = i; verts.append(v.co + p.pivot)
            polys += [[v.index + base for v in f.verts] for f in p.bm.faces]
            base += len(p.bm.verts)
        if not polys: return
        lo = Vector([min(v[i] for v in verts) for i in range(3)]); hi = Vector([max(v[i] for v in verts) for i in range(3)])
        size = (hi - lo).length; reach = reach or min(size * .28, 9)
        # ground plane
        n = len(verts); s = size * 2
        verts += [Vector((-s, -s, lo.z - .02)), Vector((s, -s, lo.z - .02)), Vector((s, s, lo.z - .02)), Vector((-s, s, lo.z - .02))]
        polys.append([n, n + 1, n + 2, n + 3])
        tree = BVHTree.FromPolygons(verts, polys)
        rnd = random.Random(7); dirs = []
        for i in range(rays):  # even spread over the hemisphere
            z = math.sqrt((i + .5) / rays); a = i * 2.399963; q = math.sqrt(1 - z * z); dirs.append(Vector((math.cos(a) * q, math.sin(a) * q, z)))
        for p in self.parts:
            if p.name == "leaves": continue  # leaf cards bring their own shading
            p.bm.normal_update()
            cache = {}
            for f in p.bm.faces:
                nrm = f.normal
                t = nrm.orthogonal(); b = nrm.cross(t)
                c = f.calc_center_median()
                for l in f.loops:
                    key = (l.vert.index, round(nrm.x, 1), round(nrm.y, 1), round(nrm.z, 1))
                    ao = cache.get(key)
                    if ao is None:
                        o = l.vert.co.lerp(c, .08) + p.pivot + nrm * .02
                        hit = 0
                        for d in dirs:
                            w = t * d.x + b * d.y + nrm * d.z
                            r = tree.ray_cast(o, w, reach)
                            if r[0] is not None: hit += 1 - .75 * r[3] / reach
                        ao = cache[key] = 1 - hit / rays
                    u = l[p.uv2].uv
                    l[p.uv2].uv = (u[0], 1 - max(.12, ao))

    def subdivide(self, longest):
        """Splits big faces so that shadows have enough points to live on."""
        for p in self.parts:
            for _ in range(4):
                edges = [e for e in p.bm.edges if e.calc_length() > longest]
                if not edges: break
                bmesh.ops.subdivide_edges(p.bm, edges=edges, cuts=1, use_grid_fill=True)

    def export(self, path, shadows=True, longest=None):
        if longest: self.subdivide(longest)
        if shadows: self._shadows()
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mat = bpy.data.materials.new("model"); objs = {}
        root = bpy.data.objects.new(self.name, None); bpy.context.scene.collection.objects.link(root)
        for p in self.parts:
            if not p.bm.faces and p.name == "body" and len(self.parts) == 1: raise RuntimeError(self.name + " is empty")
            if p.bm.faces:
                bmesh.ops.triangulate(p.bm, faces=[f for f in p.bm.faces if len(f.verts) > 4])
                mesh = bpy.data.meshes.new(p.name); p.bm.to_mesh(mesh)
                mesh.materials.append(mat)
                ob = bpy.data.objects.new(p.name, mesh)
                mesh.color_attributes.active_color_index = 0; mesh.color_attributes.render_color_index = 0
            else: ob = bpy.data.objects.new(p.name, None)
            bpy.context.scene.collection.objects.link(ob); objs[p.name] = (ob, p)
        for name, (ob, p) in objs.items():
            if p.parent and p.parent in objs:
                ob.parent = objs[p.parent][0]; ob.location = p.pivot - objs[p.parent][1].pivot
            else: ob.parent = root; ob.location = p.pivot
        for i, (name, pos, owner) in enumerate(self.marks):
            e = bpy.data.objects.new(f"{name}_{i}", None); bpy.context.scene.collection.objects.link(e)
            ob, p = objs[owner]; e.parent = ob; e.location = pos - p.pivot
        tri = self.triangles()
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True, export_apply=False, export_vertex_color="ACTIVE", export_all_vertex_colors=False,
                                  export_materials="EXPORT", export_animations=False, export_skins=False, export_morph=False, export_lights=False, export_cameras=False)
        for p in self.parts: p.bm.free()
        return tri
