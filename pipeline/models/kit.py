"""
Building blocks for every 3D model in the game. Runs inside Blender (see build_models.py).

Directions: +X is forward, +Z is up, 1 unit is 1 metre.
Every face carries its material in vertex data, so all models share one material in the game:
  colour RGB   base colour (sRGB numbers, as in a paint program)
  colour A     0 = plain, 0.25 = wall with windows, 0.5 = camouflage of the army, 0.75 = glass wall, 1 = team colour
  UV 1         metallic, roughness
  UV 2         glow, ambient shadow
"""
import bpy, bmesh, math, random
from contextlib import contextmanager
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

PLAIN, CAMO, TEAM = 0.0, 0.5, 1.0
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
        self.begin("body")

    def begin(self, name, pivot=(0, 0, 0), parent=None):
        p = Part(name, pivot, parent); self.parts.append(p); self.now = p; return p

    @contextmanager
    def part(self, name, pivot=(0, 0, 0), parent=None):
        old = self.now
        self.begin(name, pivot, parent if parent is not None else (old.name if old and old.name != "body" else None))
        yield self.now
        self.now = old

    def mark(self, name, pos):
        """Named point, for example where a shell leaves the barrel."""
        self.marks.append((name, Vector(pos), self.now.name))

    # ----- adding geometry ------------------------------------------------
    def _add(self, tmp, mat, color, smooth=False, vary=.035):
        """Copies a temporary mesh into the current part with one paint."""
        p = self.now
        r, g, b, kind, metal, rough, glow = PAINT[color]
        k = 1 + self.jitter.uniform(-vary, vary)
        tmp.transform(mat)
        vmap = {}
        for v in tmp.verts: vmap[v] = p.bm.verts.new(v.co - p.pivot)
        for f in tmp.faces:
            try: nf = p.bm.faces.new([vmap[v] for v in f.verts])
            except ValueError: continue
            nf.smooth = f.smooth or smooth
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

    # ----- things that many models share -----------------------------------
    def wheel(self, r, w, loc, mirror=True, hub="steel"):
        x, y, z = loc
        self.cyl(r, w, loc, "rubber", "y", seg=18, mirror=mirror, bevel=r * .13)
        self.cyl(r * .56, w * 1.06, loc, hub, "y", seg=12, mirror=mirror, bevel=.02)
        self.cyl(r * .2, w * 1.2, loc, "dark", "y", seg=8, mirror=mirror)

    def tracks(self, length, height, width, y, x=0, wheels=6, r=None, skirt=None, skirt_color="camo2"):
        """Pair of tracks with road wheels; skirt is the share of the height that is covered."""
        h = height; R = h / 2
        a = length / 2 - R
        pts = []
        for i in range(7): t = -math.pi / 2 + math.pi * i / 6; pts.append((x + a + math.cos(t) * R, R + math.sin(t) * R * (1 if t < 0 else .98)))
        for i in range(7): t = math.pi / 2 + math.pi * i / 6; pts.append((x - a + math.cos(t) * R, R + math.sin(t) * R))
        self.prism(pts, width, (0, y, 0), "track", bevel=.02, mirror=True)
        n = int(length / .34)
        for i in range(n):  # track links
            px = x - a + (2 * a) * (i + .5) / n
            self.box((.12, width * 1.04, .06), (px, y, .02), "track", bevel=0, mirror=True)
            self.box((.12, width * 1.04, .06), (px, y, h - .01), "track", bevel=0, mirror=True)
        wr = r or h * .36
        for i in range(wheels):
            px = x - a * .92 + 1.84 * a * i / (wheels - 1)
            self.cyl(wr, width * 1.12, (px, y, wr + .06), "rubber", "y", seg=14, mirror=True)
            self.cyl(wr * .62, width * 1.18, (px, y, wr + .06), "camo2", "y", seg=10, mirror=True)
        for s in (-1, 1): self.cyl(R * .72, width * 1.12, (x + s * a, y, R), "steel", "y", seg=12, mirror=True)
        if skirt:
            sh = h * skirt; n = max(3, int(length / 1.25)); pl = length * .94 / n
            for i in range(n):
                self.box((pl - .05, .07, sh), (x - length * .47 + pl * (i + .5), y + width / 2 + .07, h - sh / 2 + .08), skirt_color, bevel=.02, mirror=True)

    def barrel(self, length, r, loc, color="camo2", brake=None, sleeve=True, tip="gun"):
        x, y, z = loc
        self.cyl(r, length, (x + length / 2, y, z), color, "x", seg=12)
        if sleeve:
            self.cyl(r * 1.45, length * .16, (x + length * .48, y, z), color, "x", seg=12, bevel=.015)
            for k in (.2, .34, .66, .8): self.cyl(r * 1.12, .05, (x + length * k, y, z), "dark", "x", seg=12)
        if brake: self.box((r * 5, r * 3.4, r * 2.6), (x + length - r * 1.6, y, z), tip, bevel=.02)
        else: self.cyl(r * 1.2, r * 3, (x + length - r, y, z), tip, "x", seg=12)
        self.mark("muzzle", (x + length + .1, y, z))

    def hatch(self, loc, r=.28): self.cyl(r, .09, loc, "camo2", bevel=.03, seg=14); self.cyl(r * .3, .06, (loc[0] - r * .5, loc[1], loc[2] + .06), "dark", seg=6)
    def antenna(self, loc, h=1.6): self.cyl(.018, h, (loc[0], loc[1], loc[2] + h / 2), "dark", seg=5); self.cyl(.05, .14, (loc[0], loc[1], loc[2] + .07), "dark", seg=6)
    def lamps(self, x, y, z, r=.09): self.cyl(r * 1.25, .08, (x - .02, y, z), "dark", "x", seg=10, mirror=True); self.cyl(r, .06, (x + .02, y, z), "lamp", "x", seg=10, mirror=True)
    def grille(self, size, loc, n=6, axis="x", color="dark"):
        sx, sy, sz = size; self.box(size, loc, color, bevel=.01)
        for i in range(n):
            t = (i + .5) / n - .5
            if axis == "x": self.box((sx / n * .45, sy * .96, .05), (loc[0] + sx * t, loc[1], loc[2] + sz / 2 + .01), "steel", bevel=0)
            else: self.box((sx * .96, sy / n * .45, .05), (loc[0], loc[1] + sy * t, loc[2] + sz / 2 + .01), "steel", bevel=0)
    def smoke_tubes(self, loc, n=4, side=1):
        for i in range(n): self.cyl(.06, .3, (loc[0] + i * .14, loc[1], loc[2]), "dark", seg=8, rot=(-38, 28, 0), mirror=True)
    def crate(self, size, loc, color="camo2", mirror=False):
        self.box(size, loc, color, bevel=.04, mirror=mirror); sx, sy, sz = size
        self.box((sx * 1.02, sy * .12, sz * 1.02), loc, "dark", bevel=0, mirror=mirror)
    def machine_gun(self, loc, length=.9):
        x, y, z = loc
        self.cyl(.06, .3, (x, y, z), "dark", seg=8); self.box((.5, .12, .16), (x + .05, y, z + .2), "gun", bevel=.02); self.cyl(.03, length, (x + .3 + length / 2, y, z + .22), "gun", "x", seg=7)
        self.box((.2, .22, .18), (x, y + .17, z + .18), "camo2", bevel=.02)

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
