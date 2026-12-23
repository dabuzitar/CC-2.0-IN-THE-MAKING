"""Warships. The water line is z = 0, the bow points to +X."""
import math
from kit import model


def hull(m, L, W, deck, draft=1.2, bow=.36, color="navy", flare=1.12, sheer=.5, stern=.86):
    """Ship hull with a raked bow. Returns nothing; the deck is at z = deck."""
    h = W / 2
    def ring(share, z): return [(L * .5 * (1 if z > 0 else .9), 0), (L * (.5 - bow * .45), h * .62 * share), (L * (.5 - bow), h * share), (-L * .42, h * share), (-L * .5, h * stern * share)]
    top, low = ring(1, 1), ring(1 / flare * .9, 0)
    import bmesh
    def build():
        bm = bmesh.new()
        def loop(pts, z, rise): return [bm.verts.new((x, y, z + (rise * max(0, (x / L + .1)) ** 2 * 3 if rise else 0))) for x, y in pts] + [bm.verts.new((x, -y, z + (rise * max(0, (x / L + .1)) ** 2 * 3 if rise else 0))) for x, y in reversed(pts[1:])]
        a, b = loop(low, -draft, 0), loop(top, deck, sheer)
        n = len(a)
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
        bm.faces.new(b); bm.faces.new(a[::-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm
    m._emit(build, (0, 0, 0), (0, 0, 0), color)
    # trim and deck planks end where the bow gets narrow
    front, back = L * (.49 - bow), -L * .42
    m.box((front - back, W * .012 + .04, .16), ((front + back) / 2, h * .985, deck * .55), "navy2", bevel=0, mirror=True)
    m.box((front - back, W * .9, .05), ((front + back) / 2, 0, deck + .02), "concrete2", bevel=0)
    for i in range(int(L / 2.2)):  # railing posts
        x = -L * .44 + i * 2.2
        if x < L * .22: m.box((.05, .05, .6), (x, h * .94, deck + .3), "steel", bevel=0, mirror=True)
    m.box((L * .62, .03, .03), (-L * .13, h * .94, deck + .6), "steel", bevel=0, mirror=True)


def deck_gun(m, x, z, size=1.0, name="turret"):
    with m.part(name, (x, 0, z)):
        m.cyl(.8 * size, .16, (x, 0, z + .08), "navy2", seg=18); m.plan([(1.1 * size, .35 * size), (.5 * size, .72 * size), (-.8 * size, .72 * size), (-.95 * size, 0)], .85 * size, (x, 0, z + .14), "navy", bevel=.03, top=.72, mirror=True)
        with m.part("gun" if name == "turret" else name + "_gun", (x + .7 * size, 0, z + .55 * size)): m.cyl(.09 * size, 2.3 * size, (x + 1.8 * size, 0, z + .58 * size), "gun", "x", seg=10); m.cyl(.13 * size, .4 * size, (x + 1.0 * size, 0, z + .58 * size), "navy2", "x", seg=10); m.mark("muzzle", (x + 3.0 * size, 0, z + .58 * size))


def bridge_windows(m, x, w, z, h=.4): m.box((.06, w, h), (x, 0, z), "glass", bevel=0)


def radar_mast(m, x, z, h=3.2):
    m.prism([(-.5, 0), (.5, 0), (.16, h), (-.16, h)], .7, (x, 0, z), "navy2", bevel=.04, taper=.4)
    m.box((.1, 1.6, .1), (x, 0, z + h * .7), "steel", bevel=0); m.antenna((x, .7, z + h * .7), 1.0); m.antenna((x, -.7, z + h * .7), 1.0)
    with m.part("spinner", (x, 0, z + h)): m.cyl(.08, .3, (x, 0, z + h + .1), "steel", seg=8); m.box((.12, 1.7, .5), (x, 0, z + h + .4), "grey", bevel=.03); m.box((.05, 1.5, .36), (x + .09, 0, z + h + .4), "dark", bevel=0)


def launchers(m, x, y, z, n=2, angle=0):
    for i in range(n): m.cyl(.2, 2.0, (x + i * .1, y + i * .46, z + .35), "navy2", "x", seg=10, rot=(0, -14, angle), mirror=True); m.cyl(.15, .06, (x + i * .1 + 1.0, y + i * .46, z + .6), "warhead", "x", seg=10, rot=(0, -14, angle), mirror=True)


def cells(m, x, z, nx=4, ny=4, s=.42):
    m.box((nx * s * 1.24, ny * s * 1.24, .14), (x, 0, z + .06), "navy2", bevel=.02)
    for i in range(nx):
        for k in range(ny): m.box((s, s, .05), (x + (i - (nx - 1) / 2) * s * 1.15, (k - (ny - 1) / 2) * s * 1.15, z + .15), "grey", bevel=.02)


def close_in(m, x, y, z): m.cyl(.3, .3, (x, y, z + .15), "navy2", seg=10); m.ball(.3, (x, y, z + .62), "white", scale=(1, 1, 1.3), seg=10); m.cyl(.06, .8, (x + .5, y, z + .45), "gun", "x", seg=6)


@model("boat_cutter")
def cutter(m, n):
    L, W = 10.5, 2.9; hull(m, L, W, .95, sheer=.6)
    m.box((3.2, 2.0, 1.1), (-.3, 0, 1.5), "navy", bevel=.08, top=(.9, .92)); m.box((1.9, 1.7, .95), (.1, 0, 2.5), "navy", bevel=.08, top=(.82, .9)); bridge_windows(m, 1.0, 1.4, 2.65); m.box((1.3, .05, .36), (.1, .82, 2.65), "glass", bevel=0, mirror=True); m.box((1.0, 1.2, .04), (0, 0, 3.0), "team", bevel=0)
    radar_mast(m, -.6, 2.95, 1.6); m.crate((1.0, 1.0, .6), (-3.0, 0, 1.3), "tarp"); m.box((1.6, .1, .5), (-3.9, 1.1, 1.2), "team", bevel=0, mirror=True); deck_gun(m, 2.9, 1.25, .8); m.mark("wake", (-L / 2, 0, 0))


@model("boat_raider")
def raider(m, n):
    L, W = 7.4, 2.2; hull(m, L, W, .7, .7, bow=.46, sheer=.5); m.box((1.7, 1.5, .8), (-.5, 0, 1.1), "navy", bevel=.1, top=(.8, .86)); m.box((.05, 1.2, .4), (.32, 0, 1.25), "glass", bevel=0, rot=(0, -24, 0)); m.box((.9, 1.0, .04), (-.6, 0, 1.52), "team", bevel=0)
    m.cyl(.24, .9, (-3.4, .5, .9), "dark", seg=10, mirror=True, bevel=.05); m.cyl(.16, 1.8, (-1.9, .85, 1.0), "tarp", "x", seg=8, mirror=True, rot=(0, -8, 0)); m.antenna((-1.1, .5, 1.5), 1.6); deck_gun(m, 1.7, .95, .55); m.mark("wake", (-L / 2, 0, 0))


@model("ship_corvette")
def corvette(m, n):
    L, W = 16, 3.7; hull(m, L, W, 1.35); m.box((5.6, 2.9, 1.3), (-.5, 0, 2.0), "navy", bevel=.08, top=(.94, .9)); m.box((3.0, 2.5, 1.2), (.5, 0, 3.2), "navy", bevel=.08, top=(.86, .88)); bridge_windows(m, 1.9, 2.0, 3.45); m.box((1.8, .05, .4), (.6, 1.17, 3.45), "glass", bevel=0, mirror=True)
    m.prism([(-.8, 0), (.7, 0), (.4, 1.2), (-.7, 1.2)], 1.2, (-2.0, 0, 2.6), "navy2", bevel=.06, taper=.8); m.box((.8, .9, .1), (-2.1, 0, 3.82), "dark", bevel=0); m.box((1.4, 1.5, .04), (.5, 0, 3.83), "team", bevel=0); radar_mast(m, -.4, 3.8, 2.2); launchers(m, -4.6, .5, 1.4, 2, 28); close_in(m, -6.2, 0, 1.4); m.box((1.6, .06, .6), (-5.4, 1.62, .9), "team", bevel=0, mirror=True); deck_gun(m, 4.4, 1.6); m.mark("wake", (-L / 2, 0, 0))


@model("ship_frigate")
def frigate(m, n):
    L, W = 21, 4.4; hull(m, L, W, 1.6); m.box((9.0, 3.6, 1.5), (-1.0, 0, 2.35), "navy", bevel=.1, top=(.95, .88)); m.box((3.8, 3.1, 1.5), (1.7, 0, 3.8), "navy", bevel=.1, top=(.84, .86)); bridge_windows(m, 3.4, 2.4, 4.1, .45); m.box((2.2, .05, .42), (1.8, 1.42, 4.1), "glass", bevel=0, mirror=True); m.box((1.8, 1.7, .04), (1.6, 0, 4.57), "team", bevel=0)
    m.prism([(-1.2, 0), (1.1, 0), (.6, 1.7), (-1.0, 1.7)], 1.6, (-2.4, 0, 3.0), "navy2", bevel=.08, taper=.78); m.box((1.1, 1.1, .12), (-2.6, 0, 4.72), "dark", bevel=0); radar_mast(m, .6, 4.5, 3.0); cells(m, 5.4, 1.75, 3, 4); launchers(m, -.6, .4, 3.0, 2, 90)
    m.box((3.0, 3.2, 1.7), (-5.2, 0, 2.4), "navy", bevel=.1, top=(.9, .9)); m.box((.05, 2.0, 1.3), (-6.68, 0, 2.3), "dark", bevel=0); m.box((3.6, 3.6, .05), (-8.5, 0, 1.68), "asphalt", bevel=0); m.cyl(1.2, .02, (-8.5, 0, 1.72), "line", seg=24); m.cyl(1.05, .025, (-8.5, 0, 1.722), "asphalt", seg=24); close_in(m, -5.2, 0, 3.25); deck_gun(m, 7.4, 1.95, 1.1); m.mark("wake", (-L / 2, 0, 0))


@model("ship_destroyer")
def destroyer(m, n):
    L, W = 24.5, 5.0; hull(m, L, W, 1.8, flare=1.2); m.box((11.0, 4.3, 1.7), (-.6, 0, 2.6), "navy", bevel=.1, top=(.95, .84)); m.plan([(2.6, .9), (1.6, 1.9), (-1.8, 1.9), (-2.4, 1.4), (-2.4, 0), (2.6, 0)], 2.6, (2.4, 0, 3.4), "navy", bevel=.05, top=.76, mirror=True)
    m.box((.05, 2.0, .45), (4.35, 0, 5.1), "glass", bevel=0, rot=(0, -13, 0)); m.box((2.4, .05, .42), (2.5, 1.62, 5.1), "glass", bevel=0, mirror=True, rot=(11, 0, 0)); m.cyl(.7, .05, (3.65, 1.62, 4.25), "grey", "y", seg=8, mirror=True, rot=(0, 0, -44)); m.box((1.9, 1.7, .04), (2.2, 0, 6.02), "team", bevel=0)
    for x in (-1.6, -4.4): m.prism([(-1.1, 0), (1.0, 0), (.5, 1.7), (-.9, 1.7)], 1.9, (x, 0, 3.3), "navy2", bevel=.08, taper=.72); m.box((1.0, 1.1, .12), (x - .2, 0, 5.02), "dark", bevel=0)
    radar_mast(m, .9, 5.9, 3.4); cells(m, 6.7, 1.95, 4, 5); cells(m, -6.6, 3.0, 3, 5, .4); m.box((3.2, 3.8, 1.6), (-6.6, 0, 2.4), "navy", bevel=.08, top=(.95, .9)); m.box((4.0, 4.2, .05), (-10.1, 0, 1.88), "asphalt", bevel=0); m.cyl(1.4, .02, (-10.1, 0, 1.92), "line", seg=24); m.cyl(1.24, .025, (-10.1, 0, 1.922), "asphalt", seg=24)
    close_in(m, 4.9, 0, 3.4); close_in(m, -3.0, 1.4, 3.4); close_in(m, -3.0, -1.4, 3.4); launchers(m, -2.9, .2, 3.4, 2, 90); m.box((2.2, .06, .8), (-7.5, 2.2, 1.0), "team", bevel=0, mirror=True); deck_gun(m, 9.0, 2.3, 1.25); m.mark("wake", (-L / 2, 0, 0))


def submarine(m, L, r, sail, missiles):
    z = -.15
    m.loft([(L * .5, .05, .05, z), (L * .47, r * .5, r * .5, z), (L * .38, r * .9, r * .9, z), (L * .25, r, r, z), (-L * .22, r, r, z), (-L * .38, r * .6, r * .6, z), (-L * .48, r * .14, r * .14, z)], "navy2", seg=20)
    m.box((L * .6, r * .8, .1), (0, 0, z + r * .97), "dark", bevel=.03); m.prism([(-1.7, 0), (1.5, 0), (1.15, sail), (-1.4, sail)], .8, (L * .16, 0, z + r * .9), "navy2", bevel=.12, taper=.8); m.wing((L * .16 + .6, L * .16 - .5, .3, z + r + sail * .55), (L * .16 + .2, L * .16 - .5, 1.7, z + r + sail * .55), "navy2", .14)
    m.cyl(.07, 1.3, (L * .16 + .3, 0, z + r + sail + .3), "steel", seg=6); m.cyl(.1, .9, (L * .16 - .3, .12, z + r + sail + .2), "dark", seg=6); m.box((.8, .5, .04), (L * .16 - .1, 0, z + r * .9 + sail + .01), "team", bevel=0)
    for a in (45, 135, 225, 315): m.box((1.0, r * 1.5, .1), (-L * .42, math.cos(math.radians(a)) * r * .8, z + math.sin(math.radians(a)) * r * .8), "navy2", bevel=.02, rot=(a, 0, 0))
    if missiles:
        for i in range(5):
            for s in (-1, 1): m.cyl(.3, .06, (-L * .02 - i * .8, s * .36, z + r + .04), "navy", seg=12)
    m.cyl(.5, .16, (-L * .495, 0, z), "copper", "x", seg=10); m.mark("wake", (-L / 2, 0, 0)); m.mark("muzzle", (L / 2, 0, -.5))


@model("sub_deepwater")
def deepwater(m, n): submarine(m, 20, 1.45, 1.9, True)


@model("sub_stillwater")
def stillwater(m, n): submarine(m, 15.5, 1.2, 1.5, False)


def carrier(m, L, W, deck, half, slots, ramp, big):
    """Flat-top. The runway lies at y = +4.6 and the aircraft stands at y = -4 (see AirSystem.FrameOf)."""
    hull(m, L * .96, W * .62, deck - 1.4, 1.6, bow=.3, color="navy", flare=1.3, sheer=0)
    b, s, w = L * .5, -L * .5, W * .5
    outline = [(b, 1.5), (b * .8, w * .72), (b * .45, w), (s * .55, w), (s, w * .86), (s, -w * .8), (s * .5, -w), (b * .55, -w), (b * .86, -w * .6), (b, -1.0)]
    m.plan(outline, .7, (0, 0, deck - .72), "navy2", bevel=.05); m.plan([(x * .995, y * .985) for x, y in outline], .03, (0, 0, deck - .015), "asphalt", bevel=0)
    m.box((L * .88, .12, .02), (-L * .04, 4.6, deck + .02), "line", bevel=0); m.box((L * .8, .14, .02), (-L * .08, 7.0 if big else 6.6, deck + .02), "yellow", bevel=0); m.box((L * .9, .14, .02), (-L * .03, 2.1, deck + .02), "yellow", bevel=0)
    for i in range(int(L * .8 / 3)): m.box((1.4, .22, .021), (-L * .42 + i * 3, 4.6, deck + .022), "line", bevel=0)
    for i in range(slots):
        x = -half * .86 + half * 1.72 * (i + .5) / slots
        m.box((.1, 5.2, .02), (x - half * .86 / slots, -4.2, deck + .02), "line", bevel=0)
    for x in (L * .2, -L * .2): m.box((4.2, 3.6, .02), (x, -w + 1.6, deck + .018), "concrete2", bevel=0)
    # island
    ix = L * .06
    m.box((8.0 if big else 6.0, 2.2, 2.2), (ix, -w + 1.0, deck + 1.1), "navy", bevel=.1, top=(.94, .92)); m.box((5.4 if big else 4.0, 2.0, 1.6), (ix + .4, -w + 1.0, deck + 3.0), "navy", bevel=.1, top=(.9, .9)); m.box((3.4, 2.2, 1.0), (ix + .8, -w + 1.0, deck + 4.2), "navy", bevel=.08, top=(.9, .9))
    m.box((.05, 1.7, .5), (ix + 2.5, -w + 1.0, deck + 4.3), "glass", bevel=0); m.box((2.8, .05, .5), (ix + .8, -w + 2.08, deck + 4.3), "glass", bevel=0); m.box((2.4, .05, .4), (ix + .6, -w + 2.0, deck + 3.1), "glass", bevel=0); m.box((2.2, .05, 1.2), (ix - 1.8, -w + 2.11, deck + 1.2), "team", bevel=0); m.box((2.2, 1.4, .04), (ix + .8, -w + 1.0, deck + 4.72), "team", bevel=0)
    m.prism([(-.6, 0), (.6, 0), (.3, 1.4), (-.4, 1.4)], 1.0, (ix - 1.6, -w + 1.0, deck + 3.6), "navy2", bevel=.05);
    with m.part("mast", (ix + .2, -w + 1.0, deck + 4.6)): m.cyl(.12, 3.0, (ix + .2, -w + 1.0, deck + 6.0), "steel", seg=8); m.box((.08, 2.0, .08), (ix + .2, -w + 1.0, deck + 6.6), "steel", bevel=0)
    with m.part("spinner", (ix + .2, -w + 1.0, deck + 7.5)): m.box((.14, 2.2, .7), (ix + .3, -w + 1.0, deck + 7.8), "grey", bevel=.03)
    if ramp: m.prism([(-3.5, 0), (0, 0), (0, 1.1)], W * .5, (b - .4, 2.4, deck - .02), "asphalt", bevel=0)
    for x, y in ((b * .77, -w * .71), (s * .92, -w * .74), (s * .92, w * .74)): m.box((1.3, 1.3, .5), (x, y, deck - .5), "navy2", bevel=.05); m.ball(.34, (x, y, deck + .2), "white", scale=(1, 1, 1.3), seg=10); m.cyl(.07, .9, (x + .5, y, deck + .1), "gun", "x", seg=6)
    m.mark("muzzle", (b * .8, -w * .7, deck + .4)); m.mark("wake", (-L / 2, 0, 0))


@model("carrier_sovereign")
def sovereign(m, n): carrier(m, 50, 17.5, 5.75, 13 * 1.7, 6, False, True)


@model("carrier_seabridge")
def seabridge(m, n): carrier(m, 42, 16, 5.2, 11 * 1.7, 5, True, False)
