"""
Jets and bombers. Drawn in metres of real aircraft, then made smaller for the battlefield with m.scale().
Nose points to +X, wheels stand on z = 0. Shapes follow the usual layouts of their classes, details are our own.
"""
import math
from kit import model


# ---------------------------------------------------------------- shared parts
def two(top, belly, split=-.3): return lambda c, n: belly if n.z < split else top

def patches(a, b, belly, size=1.0, seed=0.0, cut=.35):
    """Two-tone camouflage with soft, wandering borders; the belly stays light."""
    def pick(c, n):
        if n.z < -.45: return belly
        x, y = c.x / size, c.y / size
        return b if math.sin(x * .62 + seed) + math.sin(y * .85 + x * .37 + seed * 2.1) * .8 + math.sin(x * 1.3 - y * .7 + seed) * .35 > cut else a
    return pick

def nosed(x, paint, cone="radome"): return lambda c, n: cone if c.x > x else (paint(c, n) if callable(paint) else paint)

def plate(m, a, b, y, w, color="hole", mirror=True, lift=.012):
    """Flat piece between two points (x, z), for example the dark mouth of an air intake."""
    (x1, z1), (x2, z2) = a, b; L = math.hypot(x1 - x2, z1 - z2); t = -math.degrees(math.atan2(z1 - z2, x1 - x2))
    m.box((L, w, .02), ((x1 + x2) / 2 + lift, y, (z1 + z2) / 2), color, bevel=0, rot=(0, t, 0), mirror=mirror)

def nacelle(m, pts, y, w, color, bevel=.12, mirror=True, rot=(0, 0, 0)):
    """Box-shaped engine housing; its first two points are the edge of the intake."""
    m.prism(pts, w, (0, y, 0), color, bevel=bevel, mirror=mirror); (a, b) = pts[:2]; k = .09
    p = (a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k); q = (b[0] + (a[0] - b[0]) * k, b[1] + (a[1] - b[1]) * k); plate(m, p, q, y, w * .8, mirror=mirror, lift=.02)

def glass(m, rings, frames=(), color="canopy", seats=(), frame="dark"):
    """Cockpit glass with metal bows. Rings as in hull()."""
    m.hull(rings, color, seg=18, fine=3)
    xs = [r[0] for r in rings]
    for x in frames:
        for a, b in zip(rings, rings[1:]):
            if b[0] <= x <= a[0]:
                t = (a[0] - x) / (a[0] - b[0]); r = [p + (q - p) * t for p, q in zip(a, b)]; g = .018
                m.hull([(x + .035, r[1] + g, r[2] + g, r[3], r[4]), (x - .035, r[1] + g, r[2] + g, r[3], r[4])], frame, seg=18, fine=1); break

def gear(m, nx, nz, mx, my, mz, rn=.30, rm=.42, twin=False, tandem=False, pivot=None):
    """Landing gear, hidden in flight."""
    with m.part("gear", (0, 0, pivot or nz)):
        m.cyl(.055, nz - rn, (nx, 0, (nz + rn) / 2), "white", seg=8); m.cyl(.03, .7, (nx + .22, 0, nz - .35), "steel", seg=6, rot=(0, 34, 0))
        for y in ((-.13, .13) if twin else (0,)): m.cyl(rn, .16, (nx, y, rn), "rubber", "y", seg=16, bevel=.03); m.cyl(rn * .55, .18, (nx, y, rn), "white", "y", seg=10)
        m.box((.8, .03, .34), (nx - .1, .28, nz - .12), "white", bevel=0, mirror=True); m.box((.05, .16, .12), (nx + .06, 0, nz - .45), "lamp", bevel=0)
        m.cyl(.085, mz - rm, (mx, my, (mz + rm) / 2), "white", seg=8, mirror=True); m.cyl(.045, .9, (mx, my - .22, mz - .4), "steel", seg=6, mirror=True, rot=(-24, 0, 0)); m.box((1.0, .03, .5), (mx, my + .24, mz - .18), "white", bevel=0, mirror=True, rot=(8, 0, 0))
        for x in ((mx - rm * 1.05, mx + rm * 1.05) if tandem else (mx,)):
            for d in ((-.2, .2) if twin else (.12,)): m.cyl(rm, .26, (x, my + d, rm), "rubber", "y", seg=18, mirror=True, bevel=.04); m.cyl(rm * .55, .28, (x, my + d, rm), "white", "y", seg=12, mirror=True)

def band(m, root, tip, f0, f1, color="team", up=False, mirror=True):
    """Stripe in the colour of the army, painted on a wing between two shares of its length."""
    def at(f): a = [p + (q - p) * f for p, q in zip(root, tip)]; a[4] = a[4] * 1.12 + .012; return tuple(a)
    a, b = at(f0), at(f1); m.aero([a, b], color, up=up, mirror=mirror, rough=True)

def fins(m, y, root, tip, cant=0, color="sky_mid", stripe=(.80, .95), flap=.74, mark="team"):
    """Pair of fins. root and tip: (x front, x back, height, 0, thickness); cant leans them outwards."""
    lean = math.tan(math.radians(cant)) * (tip[2] - root[2]); a, b = (*root[:3], y, root[4]), (*tip[:3], y + lean, tip[4])
    m.aero([a, b], color, up=True, flap=flap)
    if stripe: band(m, a, b, *stripe, color=mark, up=True)

def fin(m, root, tip, color="sky_mid", stripe=(.80, .95), flap=.74):
    a, b = (*root[:3], 0, root[4]), (*tip[:3], 0, tip[4]); m.aero([a, b], color, up=True, mirror=False, flap=flap)
    if stripe: band(m, a, b, *stripe, up=True, mirror=False)

def pylon(m, x, y, z0, z1, length=1.3, color="sky_mid"): m.box((length, .07, z0 - z1), (x, y, (z0 + z1) / 2), color, bevel=.01, top=(1.25, 1), mirror=True)

def blade(m, x, z, y=0, h=.22, color="dark"): m.prism([(0, 0), (-.12, h), (-.26, h), (-.3, 0)], .025, (x, y, z), color, bevel=0)

def lights(m, tipx, tipy, tipz, tailx, tailz):
    m.light((tipx, tipy, tipz), "green_lamp", .06); m.light((tipx, -tipy, tipz), "red_lamp", .06); m.light((tailx, 0, tailz), "lamp", .05)


# ---------------------------------------------------------------- fighters
@model("jet_stormcrow")
def stormcrow(m, n):
    """Nimble single-engine fighter: bubble canopy, intake under the chin, wings that grow out of the body."""
    top = two("sky_mid", "sky_light"); dark = two("sky_dark", "sky_light")
    m.hull([(7.3, .02, .02, .02, 2.12), (6.5, .22, .22, .20, 2.12), (5.3, .43, .46, .42, 2.16), (4.2, .56, .58, .52, 2.2), (2.6, .74, .66, .62, 2.2, 2.4), (.4, .92, .62, .70, 2.18, 2.7), (-2.6, .90, .62, .70, 2.14, 2.5), (-4.8, .72, .62, .62, 2.12, 2.2), (-6.1, .60, .58, .58, 2.12)], nosed(5.75, lambda c, n: "sky_light" if n.z < -.3 else "sky_dark" if c.x < 3.6 else "sky_mid"), seg=24)
    m.cyl(.022, 1.0, (7.7, 0, 2.12), "steel", "x", seg=6); m.cyl(.045, .3, (7.25, 0, 2.12), "steel", "x", r2=.02, seg=8)
    glass(m, [(4.95, .05, .04, .05, 2.56), (4.45, .30, .34, .1, 2.58), (3.5, .43, .62, .1, 2.62), (2.6, .42, .56, .1, 2.66), (1.7, .26, .30, .1, 2.70), (.9, .10, .08, .05, 2.76)], frames=(2.35,)); m.hull([(1.7, .24, .26, .2, 2.7), (.2, .3, .2, .3, 2.66), (-1.6, .22, .22, .3, 2.66), (-3.0, .16, .2, .3, 2.72)], "sky_dark", seg=12)
    # chin intake, its splitter, and the belly behind it
    m.hull([(2.75, .52, .30, .36, 1.42, 3.2), (1.6, .56, .36, .40, 1.44, 3.0), (-.4, .58, .40, .34, 1.52, 2.8), (-2.8, .42, .30, .2, 1.62, 2.5)], "sky_light", seg=18); m.hull([(2.80, .44, .22, .28, 1.42, 3.2), (2.70, .44, .22, .28, 1.42, 3.2)], "hole", seg=18, fine=1); m.box((1.6, 1.0, .05), (2.3, 0, 1.78), "sky_mid", bevel=.01)
    m.plan([(4.1, .42), (2.7, .92), (1.5, 1.42), (.6, 1.42), (.6, 0), (4.1, 0)], .08, (0, 0, 2.18), "sky_dark", bevel=.02, mirror=True)
    r, t = (1.55, -2.62, .85, 2.2, .20), (-1.72, -2.72, 4.62, 2.2, .055)
    m.aero([r, t], top, flap=.76); band(m, r, t, .80, .92); m.cyl(.055, 2.0, (-2.0, 4.74, 2.2), "sky_light", "x", seg=8, mirror=True); m.ordnance("short", (-1.75, 4.90, 2.2))
    r, t = (-4.5, -6.75, .70, 2.06, .12), (-6.05, -7.25, 2.80, 1.86, .04); m.aero([r, t], top); m.box((2.6, .34, .42), (-5.3, .74, 2.1), "sky_mid", bevel=.08, mirror=True)
    m.hull([(-1.9, .05, .05, .2, 2.72), (-3.2, .16, .22, .3, 2.76), (-5.8, .17, .24, .3, 2.72), (-6.9, .12, .14, .14, 2.78)], "sky_dark", seg=12); fin(m, (-3.0, -6.25, 2.86, 0, .20), (-5.35, -6.75, 5.05, 0, .07), "sky_dark"); m.box((.9, .05, .5), (-5.0, .52, 1.42), "sky_mid", bevel=.01, rot=(20, 0, 0), mirror=True)
    m.exhaust(-7.05, 0, 2.12, .56, 1.3); m.cyl(.60, .5, (-6.15, 0, 2.12), "burnt", "x", seg=18)
    pylon(m, -.4, 1.85, 2.1, 1.78, 1.6); m.ordnance("tank", (-.3, 1.85, 1.46), 4.6, r=.29); pylon(m, -1.0, 2.95, 2.12, 1.92, 1.2); m.ordnance("guided", (-1.0, 2.95, 1.76), 2.7); pylon(m, -1.4, 3.75, 2.14, 2.0, 1.1); m.ordnance("medium", (-1.4, 3.75, 1.88), 3.3)
    m.cyl(.13, 1.6, (2.0, .72, 1.28), "sky_dark", "x", seg=10); m.ball(.13, (2.85, .72, 1.28), "glass", seg=8); blade(m, 1.0, 2.86); m.box((.5, .02, .1), (3.4, .60, 2.36), "gun", bevel=0)
    lights(m, -1.8, 4.7, 2.28, -6.9, 2.8); gear(m, 1.75, 1.35, -1.0, 1.08, 1.7, .24, .36); m.scale(.74)


@model("jet_eagle")
def eagle(m, n):
    """Big twin-engine fighter: box intakes beside the cockpit, broad wing, two tall fins."""
    top = two("sky_dark", "sky_dark"); z = 2.55
    m.hull([(9.7, .02, .02, .02, z - .12), (8.7, .32, .32, .32, z - .1), (7.2, .58, .58, .56, z - .04), (5.6, .70, .70, .70, z), (3.4, .78, .74, .76, z, 2.4), (.8, 1.0, .62, .72, z, 3), (-3.2, 1.1, .52, .62, z, 3.4), (-6.6, 1.0, .42, .5, z, 3.2), (-8.0, .4, .28, .3, z, 2.6)], nosed(8.05, top), seg=24)
    m.cyl(.022, .9, (10.0, 0, z - .12), "steel", "x", seg=6)
    glass(m, [(6.75, .05, .05, .05, z + .52), (6.1, .36, .40, .1, z + .54), (5.0, .50, .74, .1, z + .56), (3.9, .50, .72, .1, z + .58), (2.8, .34, .42, .1, z + .60), (1.8, .12, .1, .05, z + .62)], frames=(5.75, 4.25, 2.9))
    nacelle(m, [(4.75, z + .62), (3.85, z - .86), (-1.0, z - .92), (-7.0, z - .62), (-7.0, z + .5), (.5, z + .62)], 1.42, 1.18, top); m.plan([(2.4, 2.0), (1.4, 2.35), (-4.0, 2.35), (-4.0, 1.6), (2.4, 1.6)], .16, (0, 0, z + .42), "sky_dark", bevel=.03, mirror=True)
    r, t = (1.75, -4.15, 2.05, z + .5, .32), (-2.75, -4.55, 6.55, z + .46, .08); m.aero([r, (-1.6, -4.4, 5.2, z + .48, .14), t], top, flap=.76); band(m, (-1.6, -4.4, 5.2, z + .48, .14), t, .25, .75)
    m.cyl(.62, 2.6, (-6.6, .74, z), "sky_dark", "x", seg=18, mirror=True); m.box((4.6, .5, .5), (-6.4, 1.62, z + .18), "sky_dark", bevel=.1, mirror=True); m.exhaust(-9.35, .74, z, .60, 1.5); m.cyl(.63, .5, (-7.95, .74, z), "burnt", "x", seg=18, mirror=True)
    m.aero([(-6.2, -9.05, 1.9, z + .16, .14), (-7.4, -9.7, 3.4, z + .14, .08), (-8.3, -9.9, 4.25, z + .13, .05)], top)
    fins(m, 1.66, (-4.6, -8.0, z + .4, 0, .16), (-7.1, -8.45, z + 3.25, 0, .06), 0, "sky_dark"); m.cyl(.06, .9, (-7.9, 1.66, z + 3.3), "sky_mid", "x", seg=6, mirror=True)
    # tanks close to the body carry two rows of weapons
    m.hull([(2.6, .05, .1, .1, z - .2), (1.4, .30, .5, .42, z - .3), (-3.2, .32, .5, .45, z - .3), (-5.6, .1, .2, .2, z - .2)], "sky_dark", seg=14, loc=(0, 2.05, 0), mirror=True)
    for i in range(3): m.ordnance("guided", (1.4 - i * 2.4, 2.42, z - .75), 2.2, r=.13); m.ordnance("bomb", (.6 - i * 2.3, 2.02, z - 1.0), 2.0, r=.13)
    pylon(m, -1.6, 3.6, z + .4, z - .2, 1.8, "sky_dark"); m.ordnance("tank", (-1.3, 3.6, z - .55), 5.4, r=.33); m.ordnance("medium", (-1.6, 3.28, z + .05), 3.4); m.ordnance("short", (-1.4, 3.92, z + .05), 2.8)
    m.cyl(.16, 1.9, (3.4, 1.55, z - 1.12), "sky_mid", "x", seg=10); m.ball(.16, (4.4, 1.55, z - 1.12), "glass", seg=8); blade(m, 1.4, z + .62); blade(m, -1.0, z + .54); m.box((2.2, .9, .05), (-.8, 0, z + .54), "sky_mid", bevel=.02)
    lights(m, -2.9, 6.6, z + .5, -8.0, z + .2); gear(m, 5.0, 1.8, -1.6, 1.55, 1.85, .29, .44, pivot=1.8); m.scale(.72)


def flanker(m, L, pal, seed, span, mouth_y=1.36, stinger=True):
    """Family of fighters with a blended body, engines in separate housings below it and two fins."""
    top = patches(*pal, size=2.1, seed=seed); a, b, belly = pal; z = 2.75
    m.hull([(10.7 * L, .02, .02, .02, z - .62), (9.4 * L, .34, .32, .34, z - .50), (7.9 * L, .58, .56, .58, z - .24), (6.0 * L, .70, .78, .70, z + .02), (4.0 * L, .76, .82, .62, z + .14), (1.6 * L, .95, .60, .42, z + .18), (-2.0 * L, 1.1, .42, .34, z + .16), (-6.0 * L, .74, .32, .30, z + .10), (-9.0 * L, .30, .24, .24, z + .02), ((-11.2 if stinger else -9.2) * L, .10, .10, .10, z)], nosed(8.7 * L, top, "radome_light"), seg=24)
    m.cyl(.02, 1.1, (11.1 * L, 0, z - .62), "steel", "x", seg=6); m.ball(.17, (7.55 * L, .28, z + .50), "glass", seg=10)
    glass(m, [(7.1 * L, .05, .04, .05, z + .50), (6.5 * L, .36, .36, .1, z + .56), (5.5 * L, .47, .62, .1, z + .64), (4.5 * L, .44, .52, .1, z + .74), (3.4 * L, .2, .14, .1, z + .86)], frames=(6.05 * L, 4.2 * L))
    m.plan([(6.0 * L, .55), (3.4 * L, 1.25), (1.4 * L, 2.05), (-5.8 * L, 2.25), (-6.8 * L, 2.1), (-6.8 * L, 0), (6.0 * L, 0)], .34, (0, 0, z - .16), top, bevel=.06, mirror=True, top=.95)
    nacelle(m, [(2.5 * L, z - .10), (1.75 * L, z - 1.32), (-2.6 * L, z - 1.30), (-8.3 * L, z - .72), (-8.3 * L, z + .30), (-1.0 * L, z + .12)], mouth_y, 1.14, two(a, belly, -.5))
    r, t = (1.1 * L, -4.7 * L, 2.0, z + .06, .32), (-3.4 * L, -5.1 * L, span, z + .02, .09); m.aero([r, t], top, flap=.77); band(m, r, t, .78, .90); m.cyl(.06, 2.3, (-4.0 * L, span + .1, z + .02), a, "x", seg=8, mirror=True); m.ordnance("short", (-3.7 * L, span + .26, z + .02))
    m.aero([(-6.2 * L, -9.0 * L, 2.2, z - .1, .14), (-8.4 * L, -10.0 * L, 4.9, z - .14, .05)], top); m.box((4.4 * L, .42, .5), (-6.6 * L, 2.05, z - .06), a, bevel=.1, mirror=True)
    m.cyl(.60, 2.0, (-8.4 * L, mouth_y, z - .22), "burnt", "x", seg=18, mirror=True); m.exhaust(-10.1 * L, mouth_y, z - .22, .58, 1.4)
    pylon(m, -1.4 * L, 3.3, z, z - .45, 1.6, a); m.ordnance("radar", (-1.3 * L, 3.3, z - .65), 4.0); pylon(m, -2.4 * L, 4.8, z, z - .35, 1.3, a); m.ordnance("medium", (-2.3 * L, 4.8, z - .5), 3.4); m.ordnance("radar", (.2, 0, z - .55), 4.2, mirror=False)
    m.box((1.4, .5, .06), (-3.0 * L, 0, z + .60), b, bevel=.02); blade(m, 2.0 * L, z + .76); lights(m, -3.6 * L, span + .06, z + .1, (-11.2 if stinger else -9.2) * L, z + .1)
    return top, z


@model("jet_northwind")
def northwind(m, n):
    """Long, drooping nose, blended body and engines far apart: a heavy fighter with great reach."""
    L = 1.0; top, z = flanker(m, L, ("east_light", "east_blue", "east_belly"), 1.7, 7.2)
    fins(m, 2.12, (-5.0, -8.5, z + .1, 0, .16), (-7.7, -9.2, z + 3.25, 0, .06), 0, "east_light"); m.prism([(-5.6, 0), (-7.4, -1.1), (-8.2, -1.1), (-8.0, 0)], .07, (0, 2.12, z - .1), "east_blue", bevel=.01, mirror=True); gear(m, 5.4, 2.1, -1.4, 2.05, 2.1, .33, .5, pivot=2.0); m.scale(.68)


@model("jet_fulcrum")
def fulcrum(m, n):
    """Compact, tough relative with fins that lean outwards."""
    L = .80; top, z = flanker(m, L, ("east_light", "east_dark", "east_belly"), 4.1, 5.7, 1.30, False)
    fins(m, 2.05, (-3.6, -6.8, z + .1, 0, .16), (-6.3, -7.6, z + 2.65, 0, .06), 8, "east_light"); m.box((2.2, .06, .55), (-3.4, 2.0, z + .28), "east_dark", bevel=.02, mirror=True); gear(m, 4.2, 2.0, -1.2, 1.75, 2.1, .30, .46, pivot=2.0); m.scale(.72)


@model("jet_delta")
def delta(m, n):
    """Modern delta wing with small foreplanes, two engines side by side and a single fin."""
    top = two("sky_mid", "sky_light"); z = 2.3
    m.hull([(7.9, .02, .02, .02, z - .10), (7.0, .27, .28, .27, z - .08), (5.6, .50, .52, .50, z), (4.0, .64, .62, .60, z + .05), (2.0, .80, .56, .70, z + .06, 2.4), (-1.0, .98, .50, .72, z + .04, 2.8), (-4.6, 1.02, .46, .62, z, 2.8), (-6.4, .90, .42, .44, z, 2.6)], nosed(6.35, top), seg=24)
    m.cyl(.02, .8, (8.25, 0, z - .10), "steel", "x", seg=6); m.cyl(.035, 1.6, (6.0, .40, z + .62), "sky_dark", "x", seg=8, rot=(0, -9, 0)); m.ball(.13, (5.75, 0, z + .60), "glass", seg=8)
    glass(m, [(5.5, .05, .04, .05, z + .46), (4.9, .32, .36, .1, z + .50), (4.0, .43, .62, .1, z + .54), (3.0, .38, .46, .1, z + .60), (1.9, .14, .1, .1, z + .68)], frames=(4.45, 2.9)); m.hull([(2.2, .18, .16, .2, z + .62), (0, .24, .2, .3, z + .56), (-3.0, .2, .2, .3, z + .50)], "sky_mid", seg=12)
    # half-round intakes below the cheeks
    m.hull([(3.1, .34, .44, .48, z - .26, 2.6), (1.6, .42, .50, .56, z - .26, 2.6), (-1.6, .40, .46, .52, z - .22, 2.6), (-4.0, .2, .3, .4, z - .1)], "sky_mid", seg=16, loc=(0, .82, 0), mirror=True); m.hull([(3.15, .27, .36, .40, z - .26, 2.6), (3.05, .27, .36, .40, z - .26, 2.6)], "hole", seg=16, fine=1, loc=(0, .82, 0), mirror=True)
    r, t = (2.0, -4.7, .85, z - .18, .26), (-3.5, -4.75, 5.3, z - .22, .06); m.aero([r, t], top, flap=.84); band(m, r, t, .82, .92); m.cyl(.05, 1.8, (-4.1, 5.38, z - .22), "sky_light", "x", seg=8, mirror=True); m.ordnance("short", (-3.8, 5.52, z - .22))
    m.aero([(4.0, 2.3, .72, z + .28, .09), (2.6, 2.05, 2.0, z + .30, .03)], "sky_mid"); fin(m, (-2.2, -5.6, z + .42, 0, .20), (-5.0, -6.3, z + 2.95, 0, .07), "sky_mid"); m.cyl(.07, .8, (-5.7, 0, z + 3.0), "sky_dark", "x", seg=8)
    m.exhaust(-7.35, .50, z, .46, 1.2); m.cyl(.5, .7, (-6.3, .50, z), "burnt", "x", seg=16, mirror=True); pylon(m, -1.4, 1.9, z - .25, z - .62, 1.5); m.ordnance("tank", (-1.0, 1.9, z - .92), 4.6, r=.30); pylon(m, -2.2, 3.1, z - .25, z - .55, 1.3); m.ordnance("guided", (-2.0, 3.1, z - .72), 2.8); m.ordnance("medium", (-2.9, 4.2, z - .52), 3.0)
    lights(m, -3.9, 5.4, z - .15, -5.9, z + .5); blade(m, .8, z + .76); gear(m, 3.2, 1.55, -1.9, 1.35, 1.7, .26, .38, twin=True, pivot=1.5); m.scale(.74)


@model("jet_swiftlet")
def swiftlet(m, n):
    """Slim light fighter with a needle nose, short wings and a missile on each tip."""
    top = patches("sky_light", "east_blue", "sky_belly", 1.3, .6, .5); z = 1.95
    m.hull([(7.4, .02, .02, .02, z - .10), (6.4, .17, .18, .17, z - .08), (4.8, .36, .40, .36, z), (3.2, .50, .52, .48, z + .04), (1.4, .74, .50, .52, z + .02, 2.6), (-1.0, .78, .46, .52, z, 2.8), (-4.0, .74, .44, .48, z, 2.6), (-6.0, .62, .38, .38, z, 2.4)], nosed(6.0, top), seg=22); m.cyl(.018, 1.1, (7.8, 0, z - .10), "steel", "x", seg=6)
    glass(m, [(4.6, .04, .04, .05, z + .34), (4.1, .27, .30, .1, z + .38), (3.3, .36, .52, .1, z + .42), (2.4, .32, .40, .1, z + .46), (1.3, .12, .1, .1, z + .50)], frames=(3.75, 2.3)); m.hull([(1.6, .16, .16, .2, z + .44), (-1.5, .2, .18, .3, z + .42), (-4.0, .14, .16, .2, z + .42)], "sky_light", seg=10)
    nacelle(m, [(1.95, z + .34), (1.75, z - .36), (-.6, z - .42), (-.6, z + .36)], .86, .34, "sky_light", .08); r, t = (.9, -1.7, .74, z - .16, .13), (-.75, -1.65, 3.95, z - .16, .045)
    m.plan([(2.9, .5), (.9, 1.05), (.6, 1.05), (.6, .4)], .06, (0, 0, z - .18), "sky_light", bevel=.01, mirror=True); m.aero([r, t], top, flap=.74); band(m, r, t, .74, .90); m.cyl(.06, 2.2, (-1.0, 4.04, z - .16), "sky_light", "x", seg=8, mirror=True); m.ordnance("short", (-.7, 4.18, z - .16), 2.9)
    m.aero([(-4.4, -6.0, .70, z - .22, .09), (-5.5, -6.3, 2.15, z - .30, .03)], top); fin(m, (-2.9, -5.6, z + .38, 0, .14), (-4.9, -6.0, z + 2.3, 0, .05), "sky_light"); m.exhaust(-6.7, .34, z, .32, .9); m.cyl(.35, .5, (-6.0, .34, z), "burnt", "x", seg=14, mirror=True)
    m.ordnance("tank", (-.2, 0, z - .82), 4.4, mirror=False, r=.28); pylon(m, -.4, 1.75, z - .2, z - .45, 1.1, "sky_light"); m.ordnance("bomb", (-.4, 1.75, z - .62), 2.0); m.ordnance("bomb", (-.8, 2.7, z - .5), 1.8); lights(m, -1.0, 4.0, z - .06, -5.9, z + .4); gear(m, 3.0, 1.45, -.9, 1.25, 1.65, .24, .33, pivot=1.4); m.scale(.72)


# ---------------------------------------------------------------- stealth aircraft
def chined(m, rings, color, belly=None):
    """Body with a sharp edge along both sides: (x, half width, height above, depth below, z of the edge)."""
    top = [(0, 1), (.42, .84), (.80, .40), (1, 0)]
    def build_side(sign):
        import bmesh
        bm = bmesh.new(); rows = []
        for x, w, up, down, z in rings:
            h = up if sign > 0 else -down; prof = [(-a, b) for a, b in top[::-1]] + top[1:]
            rows.append([bm.verts.new((x, a * w, z + b * h)) for a, b in prof])
        for p, q in zip(rows, rows[1:]):
            for i in range(len(p) - 1):
                try: bm.faces.new((p[i], p[i + 1], q[i + 1], q[i]) if sign < 0 else (p[i + 1], p[i], q[i], q[i + 1]))
                except ValueError: pass
        for e in (rows[0], rows[-1]):
            try: bm.faces.new(e)
            except ValueError: pass
        bm.normal_update()
        for f in bm.faces:
            f.smooth = True
            if f.normal.z * sign < -.02: f.normal_flip()
        return bm
    m._emit(lambda: build_side(1), (0, 0, 0), (0, 0, 0), color); m._emit(lambda: build_side(-1), (0, 0, 0), (0, 0, 0), belly or color)

def edges(m, a, b, z, w=.10, color="edge"):
    """Lighter strip along an edge, as on aircraft with radar-absorbing coating. a and b: (x, y)."""
    L = math.hypot(a[0] - b[0], a[1] - b[1]); t = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0])); m.box((L, w, .02), ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, z), color, bevel=0, rot=(0, 0, t), mirror=True)


@model("stealth_nightglass")
def nightglass(m, n):
    """Single-engine stealth fighter: diamond nose, bays inside the body, two leaning fins."""
    z = 2.15; top = two("stealth", "stealth")
    chined(m, [(7.7, .02, .02, .02, z), (6.8, .34, .24, .20, z), (5.4, .72, .48, .38, z + .02), (4.0, 1.0, .60, .56, z + .06), (2.6, 1.55, .66, .72, z + .10), (.5, 1.75, .70, .86, z + .10), (-2.5, 1.72, .66, .84, z + .06), (-5.0, 1.45, .56, .66, z + .02), (-6.4, .95, .50, .52, z)], "stealth", "stealth2")
    glass(m, [(5.55, .05, .04, .05, z + .36), (4.9, .34, .36, .1, z + .42), (3.9, .47, .62, .1, z + .50), (2.9, .42, .48, .1, z + .60), (1.9, .2, .14, .1, z + .70)], frames=(4.35,), frame="stealth2"); m.hull([(2.4, .3, .22, .3, z + .6), (0, .5, .24, .4, z + .56), (-3.5, .5, .2, .4, z + .48), (-6.0, .5, .14, .3, z + .32)], "stealth2", seg=14)
    m.prism([(3.55, z + .52), (2.95, z - .34), (1.4, z - .40), (1.4, z + .56)], .62, (0, 1.28, 0), "stealth", bevel=.06, mirror=True); plate(m, (3.5, z + .44), (3.02, z - .26), 1.28, .50); m.box((.34, .12, .3), (3.4, .93, z + .1), "stealth2", bevel=.06, mirror=True)
    r, t = (1.7, -3.3, 1.5, z + .04, .26), (-1.55, -2.85, 5.35, z + .02, .06); m.aero([r, t], top, flap=.78); band(m, r, t, .84, .92, "team2"); edges(m, (1.65, 1.6), (-1.5, 5.3), z + .10); m.aero([(-3.9, -6.6, 1.35, z - .02, .15), (-5.6, -7.1, 3.45, z - .04, .05)], top); edges(m, (-3.95, 1.45), (-5.6, 3.4), z + .06, .08)
    fins(m, 1.42, (-2.8, -5.7, z + .38, 0, .16), (-4.9, -6.3, z + 2.45, 0, .06), 21, "stealth", (.84, .94), mark="team2"); m.exhaust(-7.55, 0, z, .56, 1.4, 16); m.cyl(.62, .6, (-6.4, 0, z), "burnt", "x", seg=20)
    m.box((3.6, .02, .5), (.4, .52, z - .77), "stealth", bevel=0, mirror=True); edges(m, (2.3, .12), (2.3, .9), z - .74, .05); m.box((.42, .34, .16), (6.0, 0, z - .40), "glass", bevel=.05); lights(m, -2.0, 5.36, z + .06, -6.2, z + .5)
    gear(m, 4.0, 1.7, -1.1, 1.35, 1.8, .27, .42, pivot=1.7); m.scale(.74)


@model("stealth_paleowl")
def paleowl(m, n):
    """Long stealth fighter with diamond wings and a tail of only two broad fins."""
    z = 2.3; C, D = "stealth", "stealth2"
    chined(m, [(10.6, .02, .02, .02, z), (9.2, .40, .26, .22, z), (7.4, .74, .52, .42, z + .03), (5.4, .95, .74, .54, z + .06), (3.4, 1.2, .62, .60, z + .08), (.5, 2.0, .52, .66, z + .08), (-3.0, 2.3, .46, .62, z + .04), (-6.4, 1.9, .30, .40, z), (-8.4, .9, .12, .16, z)], C, D)
    glass(m, [(8.0, .05, .04, .05, z + .38), (7.3, .36, .38, .1, z + .44), (6.2, .48, .66, .1, z + .52), (5.0, .42, .50, .1, z + .62), (3.8, .16, .12, .1, z + .70)], frames=(6.75,), frame=D)
    m.hull([(3.2, .36, .22, .3, z + .22), (1.6, .56, .50, .4, z + .26), (-1.6, .60, .56, .4, z + .24), (-4.6, .56, .36, .3, z + .14), (-7.4, .50, .10, .1, z + .05)], C, seg=16, loc=(0, 1.42, 0), mirror=True); nacelle(m, [(3.4, z + .02), (2.8, z - .66), (.6, z - .72), (.6, z)], 1.45, .86, D, .08); m.box((2.0, .78, .04), (-6.6, 1.42, z + .26), "burnt", bevel=0, mirror=True, rot=(0, -4, 0)); m.mark("jet", (-7.7, 1.42, z + .1)); m.mark("jet", (-7.7, -1.42, z + .1)); m.box((.05, .72, .16), (-7.55, 1.42, z + .08), "hole", bevel=0, mirror=True)
    r, t = (2.6, -5.2, 1.9, z + .06, .34), (-2.1, -2.9, 6.6, z + .03, .05); m.aero([r, t], two(C, D), flap=.82); band(m, r, t, .80, .90, "team2"); edges(m, (2.5, 2.0), (-2.05, 6.5), z + .12)
    fins(m, 1.75, (-4.2, -8.0, z + .20, 0, .18), (-7.5, -8.7, z + 2.05, 0, .06), 48, C, (.82, .93), flap=0, mark="team2"); m.plan([(-7.6, .1), (-8.9, .75), (-7.9, 1.5), (-9.0, 2.2), (-7.0, 2.3), (-6.4, .1)], .07, (0, 0, z), D, bevel=.01, mirror=True)
    m.box((3.4, .02, .9), (2.0, .0, z - .62), C, bevel=0); lights(m, -2.4, 6.6, z + .08, -8.6, z + .1); gear(m, 5.4, 1.9, -1.6, 1.75, 1.9, .30, .46, pivot=1.8); m.scale(.64)


@model("stealth_heron")
def heron(m, n):
    """Black, made of flat faces only: nothing on it throws a radar beam back."""
    z = 2.2; C, D = "night", "night2"
    # flat facets: a pyramid over a flat, swept body
    import bmesh
    from mathutils import Vector
    def facets():
        bm = bmesh.new(); P = lambda x, y, h: bm.verts.new((x, y, h))
        nose, top, ca, cb = P(9.8, 0, z), P(3.6, 0, z + 1.62), P(5.6, 0, z + 1.12), P(-2.2, 0, z + .98); tail = P(-6.6, 0, z + .10); bot = P(4.0, 0, z - .42); botb = P(-4.6, 0, z - .34)
        for s in (1, -1):
            sh, wr, wb = P(3.0, s * 2.05, z + .50), P(-3.0, s * 3.0, z + .30), P(-5.6, s * 2.1, z + .08); e1, e2 = P(4.6, s * 1.55, z + .02), P(.2, s * 3.6, z + .02); ck = P(5.0, s * .86, z + .74)
            for f in ((nose, ck, ca), (nose, e1, ck), (ca, ck, top), (ck, sh, top), (ck, e1, sh), (e1, e2, sh), (sh, e2, wr), (top, sh, cb), (sh, wr, cb), (wr, wb, cb), (wb, tail, cb), (e2, wb, wr), (nose, bot, e1), (bot, e2, e1), (bot, botb, e2), (botb, wb, e2), (botb, tail, wb)):
                try: bm.faces.new(f)
                except ValueError: pass
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm
    m._emit(facets, (0, 0, 0), (0, 0, 0), C)
    for a, b, w in (((6.0, .36, z + .92), (4.0, .62, z + 1.24), .62), ): m.box((1.5, .05, .5), (4.72, .72, z + 1.06), "canopy", bevel=0, mirror=True, rot=(38, 14, 20)); m.box((1.0, .62, .04), (5.72, 0, z + 1.12), "canopy", bevel=0, rot=(0, 24, 0))
    m.box((1.3, .9, .05), (2.0, 1.55, z + .86), "hole", bevel=0, mirror=True, rot=(-26, 8, 0)); m.box((1.32, .06, .07), (2.0, 1.55, z + .90), "gun", bevel=0, mirror=True, rot=(-26, 8, 0)); m.box((.3, 1.9, .05), (-5.2, 1.5, z + .24), "burnt", bevel=0, mirror=True, rot=(0, 10, 12))
    r, t = (.9, -4.4, 2.7, z + .04, .26), (-5.4, -7.3, 6.7, z + .0, .05); m.aero([r, t], two(C, D), flap=.80, rough=True); band(m, r, t, .84, .92, "team2"); edges(m, (.85, 2.8), (-5.35, 6.65), z + .08, .08, "stealth2")
    fins(m, .55, (-5.0, -8.0, z + .22, 0, .16), (-8.6, -10.0, z + 2.7, 0, .06), 41, C, (.84, .93), flap=.70, mark="team2"); m.plan([(-5.4, 0), (-7.8, .0), (-6.4, 1.6), (-7.5, 2.7), (-4.2, 3.0)], .08, (0, 0, z - .02), D, bevel=.01, mirror=True); m.mark("jet", (-6.4, 1.5, z + .2)); m.mark("jet", (-6.4, -1.5, z + .2))
    for y in (-.2, .2): m.cyl(.02, .9, (10.0, y, z), "steel", "x", seg=6)
    m.ball(.2, (6.7, 0, z + .74), "glass", seg=8); lights(m, -5.9, 6.7, z + .05, -9.8, z + .3); gear(m, 5.6, 1.9, -1.4, 1.75, 2.0, .28, .42, pivot=1.8); m.scale(.64)


# ---------------------------------------------------------------- ground attack
@model("attack_mauler")
def mauler(m, n):
    """Slow, armoured tank hunter: straight wing full of weapons, engines high behind it, a huge gun in the nose."""
    top = two("sky_mid", "sky_light"); z = 2.5
    m.hull([(7.6, .10, .10, .16, z - .22), (7.0, .36, .32, .42, z - .18), (5.6, .56, .60, .60, z - .05), (3.6, .64, .74, .66, z, 2.4), (.4, .66, .66, .64, z, 2.6), (-3.0, .54, .52, .5, z + .1, 2.4), (-6.0, .32, .32, .30, z + .28), (-8.2, .10, .12, .12, z + .42)], top, seg=22)
    m.cyl(.19, 1.5, (7.7, .06, z - .42), "gun", "x", seg=12); m.mark("muzzle", (8.6, .06, z - .42))
    for i in range(7): a = math.tau * i / 7; m.cyl(.04, .5, (8.5, .06 + math.cos(a) * .11, z - .42 + math.sin(a) * .11), "steel", "x", seg=6)
    m.cyl(.23, .3, (7.0, .06, z - .42), "dark", "x", seg=12)
    glass(m, [(6.1, .05, .04, .05, z + .44), (5.5, .36, .40, .1, z + .48), (4.5, .47, .70, .1, z + .54), (3.6, .42, .52, .1, z + .62), (2.7, .16, .12, .1, z + .68)], frames=(5.0, 3.7)); m.hull([(3.0, .2, .16, .2, z + .6), (.5, .28, .2, .3, z + .54), (-3.0, .2, .18, .3, z + .48)], "sky_mid", seg=10)
    r, k, t = (1.7, -1.2, .6, z - .42, .42), (1.65, -1.2, 3.5, z - .40, .40), (1.0, -.75, 8.6, z + .24, .18); m.aero([r, k, (1.1, -.85, 8.0, z + .16, .22), t], top, flap=.72); band(m, (1.65, -1.2, 3.5, z - .40, .40), (1.1, -.85, 8.0, z + .16, .22), .78, .92)
    m.prism([(2.4, .10), (2.2, -.34), (-1.0, -.40), (-1.5, 0)], .62, (0, 2.95, z - .45), "sky_light", bevel=.14, mirror=True)
    # engines on short arms
    m.hull([(-.7, .60, .60, .60, z + 1.45), (-1.3, .72, .72, .72, z + 1.45), (-2.8, .70, .70, .70, z + 1.45), (-4.0, .46, .46, .46, z + 1.5)], "sky_mid", seg=20, loc=(0, 1.32, 0), mirror=True); m.cyl(.55, .05, (-.72, 1.32, z + 1.45), "hole", "x", seg=20, mirror=True); m.cyl(.17, .4, (-.75, 1.32, z + 1.45), "steel", "x", r2=.02, seg=10, mirror=True); m.exhaust(-4.45, 1.32, z + 1.52, .42, .8); m.box((1.7, .9, .26), (-2.4, .72, z + .92), "sky_mid", bevel=.08, mirror=True, rot=(38, 0, 0))
    m.aero([(-6.3, -8.1, .15, z + .38, .20), (-6.4, -8.0, 2.75, z + .38, .16)], top, flap=.68); fins(m, 2.8, (-6.1, -8.2, z - .1, 0, .15), (-6.7, -8.2, z + 2.3, 0, .10), 0, "sky_mid", (.76, .92)); m.box((1.9, .16, .4), (-7.15, 2.8, z - .1), "sky_mid", bevel=.05, mirror=True)
    for y, kind, zz in ((1.35, "bomb", .95), (2.2, "guided", .95), (4.2, "ground", .86), (5.1, "rockets", .82), (6.0, "short", .70)): pylon(m, .3, y, z - .4 + max(0, y - 3.5) * .11, z - zz + .16 + max(0, y - 3.5) * .11, 1.4, "sky_mid"); m.ordnance(kind, (.4, y, z - zz + max(0, y - 3.5) * .11))
    m.ordnance("ground", (.4, 4.0, z - 1.12)); m.ordnance("ground", (.4, 4.42, z - 1.08)); m.cyl(.14, 1.7, (4.0, .78, z - .55), "sky_dark", "x", seg=10); lights(m, .4, 8.6, z + .3, -8.1, z + .55); blade(m, 1.2, z + .74)
    gear(m, 4.8, 1.75, .3, 2.95, 1.9, .33, .48, pivot=1.8); m.scale(.62)


@model("attack_firefinch")
def firefinch(m, n):
    """Jump jet: big half-round intakes, wing on the shoulders, four nozzles that turn."""
    top = two("sky_mid", "sky_light"); z = 1.95
    m.hull([(7.0, .02, .02, .02, z - .02), (6.2, .26, .26, .24, z), (5.0, .50, .54, .46, z + .06), (3.6, .66, .74, .60, z + .10), (1.8, .92, .74, .72, z + .08, 2.4), (-.8, .88, .70, .70, z + .08, 2.5), (-3.4, .52, .50, .48, z + .14), (-5.8, .24, .28, .24, z + .28), (-7.6, .06, .08, .08, z + .36)], nosed(6.35, top, "sky_dark"), seg=22); m.cyl(.018, .9, (7.4, 0, z), "steel", "x", seg=6)
    glass(m, [(5.35, .05, .04, .05, z + .46), (4.8, .34, .40, .1, z + .50), (3.9, .46, .72, .1, z + .56), (3.0, .42, .56, .1, z + .64), (2.0, .16, .12, .1, z + .76)], frames=(4.3,)); m.hull([(2.3, .3, .2, .3, z + .66), (0, .36, .22, .4, z + .62), (-3.0, .22, .2, .3, z + .48)], "sky_dark", seg=12)
    m.hull([(2.75, .30, .60, .62, z + .06, 2.4), (2.2, .42, .68, .68, z + .06, 2.4), (.6, .40, .62, .62, z + .06, 2.4), (-1.4, .1, .4, .4, z + .06)], "sky_mid", seg=18, loc=(0, .82, 0), mirror=True); m.hull([(2.82, .24, .50, .52, z + .06, 2.4), (2.72, .24, .50, .52, z + .06, 2.4)], "hole", seg=18, fine=1, loc=(0, .86, 0), mirror=True)
    for x in (.75, -1.55): m.cyl(.30, .42, (x, 1.12, z - .32), "burnt", "x", r2=.26, seg=14, mirror=True, rot=(0, 24, 14)); m.cyl(.23, .03, (x - .22, 1.18, z - .42), "hole", "x", seg=12, mirror=True, rot=(0, 24, 14))
    m.mark("jet", (-1.9, 1.2, z - .4)); m.mark("jet", (-1.9, -1.2, z - .4))
    r, t = (1.5, -2.2, .6, z + .74, .30), (-1.3, -2.6, 4.6, z + .12, .08); m.aero([r, t], top, flap=.74); band(m, r, t, .80, .92); m.aero([(-4.8, -6.5, .22, z + .32, .12), (-6.0, -6.9, 2.1, z - .06, .04)], top); fin(m, (-3.4, -6.4, z + .50, 0, .18), (-5.6, -6.7, z + 2.0, 0, .06), "sky_mid")
    pylon(m, -.3, 1.6, z + .6, z + .0, 1.3); m.ordnance("rockets", (-.2, 1.6, z - .22)); pylon(m, -.7, 2.45, z + .45, z - .05, 1.2); m.ordnance("guided", (-.6, 2.45, z - .20), 2.6); pylon(m, -1.1, 3.3, z + .34, z - .08, 1.1); m.ordnance("bomb", (-1.0, 3.3, z - .22), 2.0); m.cyl(.13, 2.6, (.2, .42, z - .82), "sky_dark", "x", seg=10, mirror=True); m.cyl(.04, .8, (1.8, .42, z - .82), "gun", "x", seg=6); m.mark("muzzle", (2.3, .42, z - .82))
    lights(m, -1.8, 4.62, z + .2, -7.5, z + .46); gear(m, 3.2, 1.35, -1.9, 0, 1.4, .28, .38, pivot=1.3); m.cyl(.05, .9, (-1.4, 3.7, z - .3), "steel", seg=6, mirror=True); m.cyl(.16, .1, (-1.4, 3.7, z - .78), "rubber", "y", seg=10, mirror=True); m.scale(.74)


# ---------------------------------------------------------------- bombers
@model("bomber_cloudbreaker")
def cloudbreaker(m, n):
    """Huge swept-wing bomber with eight engines in four pairs."""
    top = two("night", "sky_dark"); z = 4.3
    m.hull([(24.0, .10, .10, .10, z - .55), (23.0, .85, .80, .85, z - .40), (20.5, 1.35, 1.45, 1.35, z), (15, 1.45, 1.55, 1.50, z, 2.4), (0, 1.45, 1.55, 1.50, z, 2.6), (-12, 1.35, 1.4, 1.25, z + .1, 2.4), (-20, .8, .95, .75, z + .55), (-24.0, .35, .42, .35, z + .9)], nosed(23.0, top, "night2"), seg=26, fine=2)
    m.box((1.5, 2.0, .55), (20.6, 0, z + 1.08), "glass", bevel=.1, rot=(0, 26, 0)); m.box((1.0, .05, .5), (19.6, 1.28, z + .92), "glass", bevel=0, mirror=True, rot=(-22, 0, 0)); m.box((1.0, 1.3, .7), (22.2, 0, z - 1.05), "night2", bevel=.2); m.ball(.35, (22.7, .5, z - 1.05), "glass", seg=10, mirror=True)
    r, k, t = (8.6, -1.6, 1.2, z + 1.05, 1.15), (-1.8, -6.6, 14.0, z + .95, .55), (-11.6, -14.2, 27.5, z + .35, .20); m.aero([r, k, t], top, flap=.76); band(m, k, t, .66, .80)
    for y, x in ((9.6, 4.0), (18.0, -3.8)):
        m.box((4.6, .22, 1.2), (x - 2.0, y, z + .35), "night", bevel=.04, mirror=True, top=(.8, 1), shift=(-1.0, 0))
        for d in (-.72, .72): m.hull([(x + 2.1, .56, .56, .56, z - .55), (x + 1.4, .68, .68, .68, z - .55), (x - 1.2, .62, .62, .62, z - .5), (x - 2.8, .36, .36, .36, z - .42)], "sky_dark", seg=16, fine=2, loc=(0, y + d, 0), mirror=True); m.cyl(.50, .06, (x + 2.10, y + d, z - .55), "hole", "x", seg=16, mirror=True); m.cyl(.15, .4, (x + 2.1, y + d, z - .55), "steel", "x", r2=.03, seg=8, mirror=True); m.cyl(.34, .5, (x - 2.95, y + d, z - .42), "burnt", "x", r2=.40, seg=14, mirror=True)
        m.mark("jet", (x - 3.6, y, z - .42)); m.mark("jet", (x - 3.6, -y, z - .42))
    m.hull([(-6.4, .1, .1, .1, z + .1), (-8.2, .46, .46, .46, z + .1), (-11.6, .46, .46, .46, z + .1), (-14.4, .08, .08, .08, z + .1)], "sky_dark", seg=12, fine=2, loc=(0, 21.8, 0), mirror=True)
    m.aero([(-17.6, -22.8, .5, z + .95, .55), (-22.4, -24.6, 8.4, z + .95, .16)], top, flap=.7); fin(m, (-14.6, -22.6, z + 1.3, 0, .7), (-21.6, -24.2, z + 8.2, 0, .26), "night", (.80, .92)); m.box((8.5, 1.6, .06), (3.0, 0, z - 1.50), "night2", bevel=0); m.box((1.6, 1.2, .5), (11.5, 0, z + 1.5), "night2", bevel=.18)
    pylon(m, 3.0, 5.2, z + .7, z - .2, 5.0, "night")
    for d in (-.45, .45): m.ordnance("cruise", (3.6, 5.2 + d, z - .55), 5.6, r=.30); m.ordnance("cruise", (2.6, 5.2 + d, z - 1.1), 5.6, r=.30)
    for x in (16, 10, 4, -6): blade(m, x, z + 1.55, h=.5)
    lights(m, -12.6, 27.6, z + .5, -24.0, z + 1.4); gear(m, 9.5, 3.0, -7.0, 1.3, 3.1, .62, .62, twin=True, pivot=3.0); m.scale(.335)


@model("bomber_bear")
def bear(m, n):
    """Giant silver bomber with four engines, each turning two propellers against each other."""
    z = 4.2; C = two("silver", "silver")
    m.hull([(23.5, .30, .30, .30, z - .3), (22.6, .95, .90, .95, z - .15), (20.0, 1.42, 1.5, 1.42, z), (12, 1.45, 1.5, 1.45, z), (-10, 1.4, 1.42, 1.36, z), (-18, .95, 1.05, .9, z + .35), (-22.5, .55, .6, .55, z + .75), (-23.4, .2, .25, .25, z + .8)], C, seg=26, fine=2); m.cyl(.10, 2.6, (24.4, 0, z + .1), "steel", "x", seg=8, rot=(0, -5, 0)); m.ball(.62, (22.9, 0, z - .42), "glass", seg=14)
    for i in range(6): a = math.radians(-60 + 24 * i); m.box((1.0, .5, .05), (20.8, math.sin(a) * 1.34, z + math.cos(a) * 1.38), "glass", bevel=0, rot=(-math.degrees(a), 10, 0))
    r, k, t = (7.6, .6, 1.2, z + .35, 1.1), (-1.6, -6.4, 13.0, z + .3, .62), (-9.2, -11.8, 25.2, z - .1, .22); m.aero([r, k, t], C, flap=.76); band(m, k, t, .62, .76)
    # engine housings stretch far behind the wing and hold the wheels
    for i, (y, x) in enumerate(((6.6, 3.8), (13.6, -2.4))):
        m.hull([(x + 3.8, .34, .34, .34, z - .05), (x + 3.2, .62, .60, .72, z - .08), (x, .72, .70, .95, z - .1), (x - 4.6, .66, .6, .8, z - .05), ((x - 9.5) if i == 0 else (x - 7.0), .12, .12, .14, z + .05)], C, seg=16, fine=2, loc=(0, y, 0), mirror=True); m.box((.5, .8, .3), (x + 3.2, y, z - .76), "hole", bevel=.1, mirror=True); m.cyl(.16, .7, (x + .6, y + .72, z - .2), "burnt", "x", seg=8, mirror=True)
        for s in (1, -1):
            for j, dx in enumerate((3.95, 4.55)):
                name = "propeller" if (i, s, j) == (0, 1, 0) else f"propeller_{i * 4 + (0 if s > 0 else 2) + j}"
                with m.part(name, (x + dx, s * y, z - .05)):
                    m.cyl(.36, .5, (x + dx, s * y, z - .05), "steel", "x", seg=12, r2=.36 if j == 0 else .12)
                    for q in range(4): a = 90 * q + 45 * j; m.box((.07, .34, 2.6), (x + dx, s * y - math.sin(math.radians(a)) * 1.4, z - .05 + math.cos(math.radians(a)) * 1.4), "dark", bevel=0, rot=(a, 0, 0)); m.box((.075, .35, .25), (x + dx, s * y - math.sin(math.radians(a)) * 2.6, z - .05 + math.cos(math.radians(a)) * 2.6), "band_yellow", bevel=0, rot=(a, 0, 0))
    m.aero([(-15.8, -20.4, .5, z + .75, .5), (-19.6, -22.0, 7.2, z + .75, .16)], C, flap=.7); fin(m, (-12.8, -20.2, z + 1.2, 0, .7), (-19.4, -22.2, z + 7.6, 0, .24), "silver", (.78, .92)); m.box((1.0, .7, .7), (-23.3, 0, z + .85), "glass", bevel=.15); m.cyl(.05, 1.2, (-24.2, .2, z + .7), "gun", "x", seg=6, mirror=True)
    m.hull([(3.0, .4, .3, .5, z - 1.4), (0, 1.1, .4, .75, z - 1.4), (-3.0, .4, .3, .5, z - 1.4)], "radome_light", seg=16, fine=2); m.ordnance("cruise", (4.0, 3.4, z - .9), 6.0, r=.4); m.ordnance("cruise", (-2.0, 9.8, z - .7), 6.0, r=.4)
    for x in (15, 6, -4): blade(m, x, z + 1.5, h=.6)
    lights(m, -10.4, 25.3, z, -23.6, z + 1.2); gear(m, 15.5, 2.9, -2.6, 6.6, 3.2, .6, .75, twin=True, tandem=True, pivot=2.9); m.scale(.335)


@model("bomber_manta")
def manta(m, n):
    """Flying wing without fins: a bat-shaped body that radar cannot find."""
    z = 2.9; C, D = "night", "night2"
    outline = [(9.6, 0), (-7.4, 25.6), (-9.2, 24.6), (-3.8, 16.6), (-8.4, 9.9), (-4.8, 4.7), (-8.0, 0)]
    m.aero([(9.6, -7.9, .02, z, 1.75), (6.6, -5.0, 4.6, z, 1.55), (3.1, -8.2, 9.8, z, .95), (-1.4, -3.95, 16.5, z, .42), (-7.3, -9.1, 25.3, z, .12)], two(C, D))
    m.hull([(8.0, .3, .10, .2, z + .1), (6.2, 1.5, 1.05, .4, z + .2), (3.2, 2.1, 1.55, .5, z + .2), (-1.0, 1.7, 1.15, .5, z + .2), (-5.2, .7, .35, .3, z + .15), (-7.4, .1, .06, .1, z + .05)], C, seg=22)
    m.box((1.2, 1.7, .5), (5.35, 0, z + 1.36), "canopy", bevel=.12, rot=(0, 27, 0)); m.box((1.0, .06, .46), (4.75, 1.12, z + 1.36), "canopy", bevel=0, mirror=True, rot=(-24, 0, -20)); m.box((1.25, .07, .08), (5.35, 0, z + 1.62), D, bevel=0, rot=(0, 27, 0))
    # engines on the back: jagged intakes, flat outlets far from the edge
    m.hull([(3.4, 1.15, .45, .3, z + .55), (2.0, 1.45, .75, .4, z + .55), (-1.6, 1.35, .60, .4, z + .5), (-4.6, 1.2, .10, .2, z + .35)], C, seg=18, loc=(0, 4.0, 0), mirror=True); m.box((.5, 1.05, .42), (3.35, 3.45, z + .82), "hole", bevel=0, mirror=True, rot=(0, 20, 26)); m.box((.5, 1.05, .42), (3.35, 4.55, z + .78), "hole", bevel=0, mirror=True, rot=(0, 20, -26)); m.box((2.0, 2.0, .05), (-4.6, 4.1, z + .52), "burnt", bevel=0, mirror=True, rot=(0, -7, 0)); m.box((.8, 1.8, .06), (-3.5, 4.1, z + .72), "hole", bevel=0, mirror=True, rot=(0, -9, 0))
    for (a, b) in (((9.3, .35), (-7.2, 25.0)), ): edges(m, a, b, z + .16, .30, "stealth2")
    edges(m, (-7.9, .2), (-4.9, 4.6), z + .12, .22, "stealth2"); edges(m, (-4.9, 4.8), (-8.2, 9.7), z + .12, .22, "stealth2"); edges(m, (-8.1, 10.0), (-3.9, 16.4), z + .10, .22, "stealth2"); edges(m, (-4.0, 16.7), (-9.0, 24.5), z + .08, .22, "stealth2")
    m.plan([(-4.9, 19.0), (-6.7, 21.7), (-7.6, 21.7), (-5.8, 19.0)], .03, (0, 0, z + .17), "team2", bevel=0, mirror=True); m.box((6.4, 1.9, .05), (-.6, 1.3, z - .82), D, bevel=0, mirror=True); m.mark("jet", (-5.6, 4.1, z + .5)); m.mark("jet", (-5.6, -4.1, z + .5))
    m.light((-7.8, 25.2, z + .1), "green_lamp", .12); m.light((-7.8, -25.2, z + .1), "red_lamp", .12); gear(m, 5.6, 2.2, -1.6, 5.2, 2.4, .5, .6, twin=True, tandem=True, pivot=2.2); m.scale(.36)


# ---------------------------------------------------------------- from the last hangar
@model("visitor_craft")
def visitor(m, n):
    """Nobody admits that it exists: a black triangle that hums."""
    z = 1.4
    m.plan([(5.2, 0), (4.9, .5), (-3.6, 4.6), (-4.2, 4.3), (-3.7, 0)], .5, (0, 0, z), "night2", bevel=.06, top=.72, mirror=True, shift=(-.1, 0)); m.plan([(5.2, 0), (4.9, .5), (-3.6, 4.6), (-4.2, 4.3), (-3.7, 0)], .36, (0, 0, z), "night", bevel=.06, top=.66, mirror=True, rot=(180, 0, 0))
    m.ball(1.25, (-.6, 0, z + .32), "night", scale=(1.5, 1.05, .5), seg=22); m.hull([(1.9, .1, .1, .1, z + .62), (1.1, .5, .34, .2, z + .60), (0, .56, .40, .2, z + .62), (-1.0, .2, .12, .1, z + .66)], "canopy", seg=16)
    for x, y in ((3.9, 0), (-3.2, 3.7), (-3.2, -3.7)): m.cyl(.50, .10, (x, y, z - .30), "steel", seg=20); m.cyl(.38, .12, (x, y, z - .33), "screen", seg=18); m.mark("jet", (x, y, z - .4))
    m.cyl(1.05, .12, (-.6, 0, z - .36), "steel", seg=26); m.cyl(.85, .14, (-.6, 0, z - .39), "screen", seg=24); m.mark("muzzle", (-.6, 0, z - .5))
    for k in range(8): t = (k + .5) / 8; m.box((.34, .05, .05), (4.9 - 8.5 * t, .5 + 4.1 * t, z + .02), "screen", bevel=0, mirror=True, rot=(0, 0, 154))
    m.box((1.6, .5, .03), (-2.6, 1.4, z + .44), "team2", bevel=0, mirror=True, rot=(0, 0, -26))
    with m.part("gear", (0, 0, 1)):
        for x, y in ((2.8, 0), (-2.4, 1.9), (-2.4, -1.9)): m.cyl(.06, z - .3, (x, y, (z - .3) / 2), "steel", seg=8); m.cyl(.26, .06, (x, y, .03), "dark", seg=12)


# ---------------------------------------------------------------- helicopters
def rotor(m, x, y, z, r, blades=4, chord=.5, name="rotor", start=0.0, tip="band_yellow", color="dark"):
    """Hub with hinges and thin, slightly drooping blades; the second part is the shimmering disc in flight."""
    with m.part(name, (x, y, z)):
        m.cyl(.30, .22, (x, y, z), "gun", seg=14, bevel=.04); m.cyl(.16, .5, (x, y, z + .08), "steel", seg=10)
        for i in range(blades):
            a = start + 360 / blades * i; c, s = math.cos(math.radians(a)), math.sin(math.radians(a)); at = lambda q, h=0: (x + c * r * q, y + s * r * q, z + h)
            m.box((r * .15, .20, .14), at(.085), "gun", bevel=.03, rot=(0, 0, a)); m.box((.34, .34, .20), at(.13), "steel", bevel=.05, rot=(0, 0, a))
            m.box((r * .82, chord, .055), at(.58, .02), color, bevel=0, rot=(3, .8, a)); m.box((r * .82, chord * .22, .075), (x + c * r * .58 - s * chord * .36, y + s * r * .58 + c * chord * .36, z + .02), "petal", bevel=0, rot=(3, .8, a))
            if tip: m.box((r * .045, chord * 1.01, .06), at(.965, -.06), tip, bevel=0, rot=(3, .8, a))
    with m.part(name + "_blur", (x, y, z)): m.cyl(r * 1.0, .01, (x, y, z + .02), "dark", seg=40)


def tail_rotor(m, x, y, z, r=1.4, blades=4, chord=.24):
    with m.part("tail_rotor", (x, y, z)):
        m.cyl(.13, .34, (x, y, z), "gun", "y", seg=10)
        for i in range(blades):
            a = 360 / blades * i + 20; q = math.radians(a); m.box((r * .9, .035, chord), (x + math.cos(q) * r * .55, y + .1, z + math.sin(q) * r * .55), "dark", bevel=0, rot=(0, -a, 0)); m.box((r * .1, .04, chord), (x + math.cos(q) * r * .95, y + .1, z + math.sin(q) * r * .95), "band_yellow", bevel=0, rot=(0, -a, 0))


def bows(m, pts, w, xs, color, t=.07):
    """Metal frames around flat cockpit glass whose side view is pts."""
    def height(x, top):
        zs = []
        for (x1, z1), (x2, z2) in zip(pts, pts[1:] + pts[:1]):
            if min(x1, x2) <= x <= max(x1, x2) and abs(x1 - x2) > 1e-4: zs.append(z1 + (z2 - z1) * (x - x1) / (x2 - x1))
        return (max(zs) if top else min(zs)) if zs else 0
    for x in xs: a, b = height(x, False), height(x, True); m.box((t, w * 1.03, b - a + .03), (x, 0, (a + b) / 2), color, bevel=0)


def rack(m, x, y, z, color="olive_dark"):
    """Four guided missiles on one hanger."""
    m.box((1.1, .16, .34), (x, y, z), color, bevel=.03, mirror=True)
    for dy in (-.19, .19):
        for dz in (-.16, .16):
            m.cyl(.09, 1.5, (x + .05, y + dy, z + dz - .1), "olive", "x", seg=9, mirror=True); m.cyl(.09, .14, (x + .86, y + dy, z + dz - .1), "glass", "x", r2=.05, seg=9, mirror=True); m.cyl(.093, .05, (x + .5, y + dy, z + dz - .1), "band_yellow", "x", seg=9, mirror=True)
            for a in (45, 135): m.box((.22, .42, .012), (x - .55, y + dy, z + dz - .1), "olive_dark", bevel=0, rot=(a, 0, 0), mirror=True)


def rocket_pod(m, x, y, z, r=.21, length=1.7, color="olive"):
    m.cyl(r, length, (x, y, z), color, "x", seg=16, mirror=True, bevel=.02); m.cyl(r * .93, .03, (x + length / 2 + .005, y, z), "hole", "x", seg=16, mirror=True)
    for i in range(13):
        a = i * 2.4; q = r * .8 * math.sqrt((i + .4) / 13); m.cyl(r * .13, .05, (x + length / 2 + .02, y + math.cos(a) * q, z + math.sin(a) * q), "steel" if i % 3 else "band_yellow", "x", seg=5, mirror=True)


@model("heli_dragonfly")
def dragonfly(m, n):
    """Tandem two-seat gunship: slim, stepped cockpit, gun below the nose, missiles on stub wings."""
    C, D, z = "olive", "olive_dark", 2.0
    m.hull([(5.7, .22, .20, .26, z - .15, 2.6), (5.1, .42, .40, .48, z - .08, 3), (3.2, .52, .50, .66, z, 3.4), (.4, .60, .86, .72, z + .05, 3.2), (-2.2, .54, .84, .56, z + .15, 3), (-4.0, .32, .46, .36, z + .35, 2.6), (-7.2, .20, .26, .26, z + .62, 2.4), (-8.6, .14, .22, .2, z + .75)], C, seg=20)
    P = [(5.0, z + .30), (4.05, z + 1.02), (3.15, z + 1.10), (2.75, z + 1.58), (1.55, z + 1.66), (.75, z + 1.05), (.75, z + .30)]
    m.prism(P, .90, (0, 0, 0), "glass", bevel=.04, taper=.80); bows(m, P, .92, (4.05, 3.15, 2.72, 1.62), D); m.box((3.9, .94, .07), (2.9, 0, z + .42), D, bevel=.01)
    for x, h in ((3.55, .62), (1.95, 1.18)): m.pilot((x, 0, z + h - .28), k=.8)
    # sensors in the nose, gun below
    m.box((.5, .74, .34), (5.75, 0, z - .02), D, bevel=.08); m.cyl(.24, .5, (5.98, .30, z - .02), "gun", seg=14); m.cyl(.24, .5, (5.98, -.30, z - .02), "gun", seg=14); m.box((.03, .28, .26), (6.22, .30, z - .02), "glass", bevel=0); m.box((.03, .28, .26), (6.22, -.30, z - .02), "screen", bevel=0); m.ball(.17, (5.9, 0, z + .34), "gun", seg=10)
    m.hull([(4.5, .06, .1, .1, z - .52), (3.9, .22, .32, .22, z - .48), (.6, .25, .34, .24, z - .48), (-.4, .08, .12, .12, z - .45)], C, seg=12, loc=(0, .60, 0), mirror=True)
    with m.part("turret", (3.6, 0, z - .8)): m.box((.6, .3, .34), (3.6, 0, z - .86), "gun", bevel=.05); m.cyl(.055, 1.9, (4.6, 0, z - .98), "gun", "x", seg=8); m.cyl(.085, .2, (5.45, 0, z - .98), "dark", "x", seg=8); m.box((.5, .5, .1), (3.6, 0, z - .66), D, bevel=.02); m.mark("muzzle", (5.7, 0, z - .98))
    # engines with cooled exhausts
    m.hull([(1.15, .30, .32, .32, z + 1.02, 2.6), (.8, .40, .42, .40, z + 1.02, 2.8), (-1.2, .40, .40, .38, z + 1.02, 2.8), (-2.0, .30, .32, .32, z + 1.02)], D, seg=16, loc=(0, .98, 0), mirror=True); m.cyl(.26, .05, (1.16, .98, z + 1.02), "hole", "x", seg=14, mirror=True); m.cyl(.1, .22, (1.2, .98, z + 1.02), "steel", "x", r2=.02, seg=8, mirror=True)
    m.box((1.0, .34, .52), (-2.1, 1.20, z + 1.06), "burnt", bevel=.08, mirror=True, rot=(0, 0, -20)); m.box((.05, .24, .4), (-2.62, 1.36, z + 1.06), "hole", bevel=0, mirror=True, rot=(0, 0, -20)); m.mark("smoke", (-2.8, 1.3, z + 1.1)); m.box((3.4, .8, .42), (-.6, 0, z + 1.06), D, bevel=.12, top=(.8, .7)); m.box((1.0, .5, .5), (.1, 0, z + 1.38), D, bevel=.1, top=(.6, .6))
    # stub wings with weapons
    m.aero([(.95, -.35, .5, z + .22, .20), (.75, -.30, 2.65, z + .16, .14)], C); m.box((.34, .05, .16), (.3, 2.68, z + .18), "team", bevel=0, mirror=True); m.box((.7, .1, .3), (.25, 1.55, z + .02), D, bevel=.02, mirror=True); m.box((.7, .1, .3), (.25, 2.25, z), D, bevel=.02, mirror=True); rocket_pod(m, .3, 1.55, z - .30); rack(m, .15, 2.28, z - .22)
    # tail
    m.prism([(-7.0, z + .7), (-8.3, z + 2.55), (-9.05, z + 2.55), (-8.75, z + .62)], .20, (0, 0, 0), C, bevel=.04); m.prism([(-8.02, z + 2.1), (-8.3, z + 2.5), (-9.0, z + 2.5), (-8.95, z + 2.1)], .215, (0, 0, 0), "team", bevel=0); m.aero([(-7.9, -8.8, .1, z + .72, .12), (-8.0, -8.75, 1.62, z + .72, .08)], C); tail_rotor(m, -8.55, .34, z + 2.3, 1.38); m.box((.05, .03, .5), (-6.0, .24, z + .6), "team2", bevel=0, mirror=True)
    m.cyl(.07, .9, (2.1, 1.0, z - .95), "steel", seg=8, mirror=True, rot=(-14, 18, 0)); m.box((1.2, .16, .2), (1.6, .75, z - .72), C, bevel=.05, mirror=True, rot=(0, 24, 0)); m.wheel(.34, .24, (2.3, 1.12, .34)); m.cyl(.05, 1.0, (-8.1, 0, z - .0), "steel", seg=6, rot=(0, -14, 0)); m.cyl(.2, .14, (-8.25, 0, .72 + z - 1.5), "rubber", "y", seg=12); m.cyl(.1, .15, (-8.25, 0, .72 + z - 1.5), "steel", "y", seg=8)
    blade(m, -3.4, z + .85, color=D); blade(m, -5.0, z + .82, color=D); m.antenna((-2.6, 0, z + .9), .9); lights(m, .5, 2.72, z + .25, -9.0, z + 2.6)
    rotor(m, .1, 0, z + 2.02, 7.2, 4, .52, start=33); m.scale(.60)


@model("heli_gryphon")
def gryphon(m, n):
    """Heavy assault helicopter: two bubble cockpits one above the other, drooping wings, room for eight soldiers."""
    z = 2.15; C = patches("east_green", "east_brown", "east_belly", 1.5, 2.2, .3); D = "olive_dark"
    m.hull([(6.7, .20, .16, .22, z - .42), (6.2, .46, .36, .44, z - .36), (4.9, .62, .52, .72, z - .20, 2.4), (3.0, .76, .80, .90, z, 2.7), (.2, .90, 1.02, .98, z + .02, 2.8), (-2.4, .74, .92, .78, z + .18, 2.6), (-4.4, .34, .46, .40, z + .62), (-8.2, .20, .26, .26, z + .92), (-9.4, .16, .2, .2, z + 1.0)], C, seg=22)
    for x, h, s in ((5.0, .30, .60), (3.5, .92, .64)): m.ball(s, (x, 0, z + h - .06), "glass", scale=(1.30, .92, .95), seg=16); m.hull([(x + .06, s * .94, s * .97, .1, z + h - .06), (x - .02, s * .94, s * .97, .1, z + h - .06)], D, seg=16, fine=1); m.pilot((x - .1, 0, z + h - .4), k=.8)
    m.box((.24, .5, .22), (5.72, 0, z + .16), "glass", bevel=.04, rot=(0, -20, 0)); m.box((1.2, .05, 1.35), (.9, .90, z + .02), D, bevel=.02, mirror=True)
    for i in range(3): m.cyl(.20, .06, (-.35 - i * .62, .88 - i * .05, z + .34), "glass", "y", seg=14, mirror=True)
    # engines side by side on the roof
    m.hull([(2.3, .30, .32, .30, z + 1.28), (1.9, .42, .42, .38, z + 1.28), (-1.4, .42, .40, .38, z + 1.25), (-2.4, .3, .3, .3, z + 1.2)], C, seg=16, loc=(0, .46, 0), mirror=True); m.ball(.34, (2.36, .46, z + 1.28), "gun", seg=12, mirror=True); m.box((3.4, .9, .5), (-1.4, 0, z + 1.42), C, bevel=.14, top=(.7, .7)); m.cyl(.25, .55, (-1.6, .98, z + 1.25), "burnt", "y", seg=14, mirror=True); m.cyl(.21, .06, (-1.6, 1.26, z + 1.25), "hole", "y", seg=12, mirror=True); m.mark("smoke", (-1.8, 1.4, z + 1.3))
    m.aero([(1.5, -.9, .8, z + .30, .30), (.8, -.85, 3.2, z - .55, .16)], C); m.box((1.5, .08, .55), (.0, 3.24, z - .78), D, bevel=.02, mirror=True)
    for y, h in ((1.65, -.28), (2.40, -.54)): m.box((.8, .09, .3), (.2, y, z + h), D, bevel=.02, mirror=True); rocket_pod(m, .2, y, z + h - .42, .25, 2.0, "east_green")
    for h in (-.92, -1.14): m.cyl(.085, 1.9, (.1, 3.36, z + h), "olive", "x", seg=9, mirror=True); m.cyl(.085, .16, (1.13, 3.36, z + h), "band_red", "x", r2=.03, seg=9, mirror=True)
    # tail
    m.prism([(-8.0, z + .85), (-9.6, z + 2.95), (-10.5, z + 2.95), (-10.0, z + .8)], .26, (0, 0, 0), C, bevel=.05); m.prism([(-9.25, z + 2.45), (-9.62, z + 2.9), (-10.45, z + 2.9), (-10.36, z + 2.45)], .275, (0, 0, 0), "team", bevel=0); m.aero([(-7.6, -8.9, .15, z + .98, .16), (-7.9, -8.8, 1.75, z + 1.02, .08)], C); tail_rotor(m, -10.05, .38, z + 2.75, 1.75, 3, .30); m.box((.06, .03, .55), (-6.4, .27, z + .82), "team2", bevel=0, mirror=True)
    with m.part("turret", (5.7, 0, z - .8)): m.ball(.30, (5.75, 0, z - .84), "gun", seg=12); m.cyl(.13, 1.2, (6.5, 0, z - .94), "gun", "x", seg=10); m.cyl(.15, .1, (7.0, 0, z - .94), "dark", "x", seg=10); m.mark("muzzle", (7.3, 0, z - .94))
    m.box((.6, .22, .22), (4.8, .48, z - .66), D, bevel=.05, mirror=True)
    m.cyl(.06, .9, (4.0, 0, z - 1.25), "steel", seg=8); m.wheel(.28, .18, (4.05, .16, .28)); m.cyl(.08, 1.0, (-1.2, 1.15, z - 1.15), "steel", seg=8, mirror=True, rot=(16, 0, 0)); m.wheel(.42, .28, (-1.2, 1.32, .42)); m.cyl(.05, 1.2, (-8.9, 0, z + .4), "steel", seg=6, rot=(0, 24, 0))
    blade(m, -5.2, z + 1.15, color=D); lights(m, 0, 3.3, z - .5, -10.4, z + 3.0); rotor(m, .1, 0, z + 2.35, 8.5, 5, .58, start=18, tip="band_yellow"); m.scale(.58)


@model("heli_gadfly")
def gadfly(m, n):
    """Small egg-shaped scout helicopter with a gun and rockets on a plank."""
    z = 1.45; C, D = "night", "night2"
    m.hull([(2.15, .10, .10, .10, z - .05), (1.85, .44, .40, .46, z - .02), (1.1, .68, .74, .72, z + .04), (.1, .74, .92, .78, z + .08), (-.9, .62, .80, .60, z + .18), (-1.7, .30, .40, .30, z + .42), (-2.4, .17, .2, .18, z + .55), (-4.6, .11, .13, .13, z + .72)], lambda c, n: "glass" if (c.x > .55 and c.z > z - .28 and not (abs(c.y) < .05)) else C, seg=24, fine=4)
    m.hull([(1.98, .06, .60, .4, z), (1.4, .06, .78, .4, z), (.6, .06, .98, .4, z)], D, seg=8, fine=2); m.box((.06, 1.46, 1.3), (.52, 0, z + .2), D, bevel=.05); m.box((1.0, .05, .62), (-.1, .76, z + .18), "hole", bevel=.02, mirror=True); m.pilot((.75, .3, z - .2), k=.8); m.pilot((.75, -.3, z - .2), k=.8)
    m.box((1.3, .6, .34), (-.35, 0, z + .98), C, bevel=.12, top=(.7, .7)); m.cyl(.13, .4, (-1.5, 0, z + .08), "burnt", "x", seg=10); m.cyl(.1, .05, (-1.71, 0, z + .08), "hole", "x", seg=10)
    m.prism([(-3.9, z + .3), (-4.5, z + 1.85), (-4.95, z + 1.85), (-4.9, z + .3)], .07, (0, 0, 0), C, bevel=.01); m.prism([(-4.40, z + 1.55), (-4.5, z + 1.82), (-4.93, z + 1.82), (-4.92, z + 1.55)], .08, (0, 0, 0), "team", bevel=0); m.box((.42, 1.5, .04), (-4.55, 0, z + 1.88), C, bevel=0); m.box((.4, .04, .28), (-4.55, .74, z + 1.86), "team2", bevel=0, mirror=True); tail_rotor(m, -4.6, .2, z + .85, .68, 2, .14)
    m.box((.32, 3.0, .10), (.2, 0, z - .52), D, bevel=.02); rocket_pod(m, .25, 1.42, z - .76, .14, 1.5, "olive"); m.cyl(.09, 1.5, (.9, .98, z - .62), "gun", "x", seg=9, mirror=True); m.cyl(.11, .5, (.2, .98, z - .62), "dark", "x", seg=9, mirror=True); m.mark("muzzle", (1.8, .98, z - .62))
    m.cyl(.045, 3.0, (.25, .95, .07), "steel", "x", seg=8, mirror=True); m.cyl(.045, .5, (1.9, .95, .17), "steel", "x", seg=8, mirror=True, rot=(0, -28, 0))
    for x in (.95, -.45): m.cyl(.04, 1.05, (x, .80, z - .93), "steel", seg=6, mirror=True, rot=(-20, 0, 0))
    m.ball(.12, (1.9, 0, z - .42), "glass", seg=8); lights(m, 0, .78, z + .5, -4.95, z + 1.2); rotor(m, -.05, 0, z + 1.42, 4.15, 6, .19, start=12); m.scale(.82)


@model("heli_stork")
def stork(m, n):
    """Heavy transport with two big rotors that turn against each other."""
    z = 1.95; C, D = "olive", "olive_dark"
    m.hull([(7.7, .40, .34, .40, z - .35, 2.6), (7.2, .92, .74, .80, z - .20, 3), (6.0, 1.22, 1.06, 1.12, z, 4), (4.5, 1.26, 1.16, 1.20, z, 5), (-4.8, 1.26, 1.16, 1.20, z, 5), (-6.8, 1.20, 1.14, .50, z + .1, 4.5), (-7.6, .95, 1.0, .1, z + .25, 4)], C, seg=24)
    m.prism([(7.62, z + .02), (6.85, z + .86), (6.0, z + 1.12), (5.95, z + .3), (6.9, z - .05)], 1.96, (0, 0, 0), "glass", bevel=.05, taper=.84); m.box((1.9, .10, .10), (6.75, 0, z + .60), D, bevel=.01, rot=(0, 46, 0)); m.box((.10, 2.0, .10), (6.88, 0, z + .84), D, bevel=.01); m.box((.9, .05, .55), (6.0, 1.21, z + .42), "glass", bevel=.02, mirror=True, rot=(0, 0, 0)); m.box((.7, .05, .4), (7.1, .86, z - .35), "glass", bevel=.02, mirror=True, rot=(0, 0, -36))
    # front pylon and the tall rear one
    m.hull([(6.2, .30, .10, .2, z + 1.15, 2.6), (5.0, .62, .80, .2, z + 1.15, 2.8), (3.8, .60, .92, .2, z + 1.15, 2.8), (2.0, .34, .28, .2, z + 1.15, 2.6), (.6, .3, .14, .2, z + 1.15, 2.6)], C, seg=16); m.box((7.6, .55, .26), (-1.2, 0, z + 1.24), D, bevel=.08)
    m.prism([(-3.2, z + 1.0), (-5.2, z + 2.75), (-6.4, z + 2.95), (-7.9, z + 2.85), (-7.9, z + 1.0)], .86, (0, 0, 0), C, bevel=.22, taper=.7); m.prism([(-7.0, z + 2.05), (-6.8, z + 2.6), (-7.93, z + 2.6), (-7.93, z + 2.05)], .885, (0, 0, 0), "team", bevel=0)
    m.hull([(-4.0, .34, .36, .36, z + 1.55), (-4.4, .46, .46, .46, z + 1.55), (-6.6, .44, .44, .44, z + 1.55), (-7.3, .32, .32, .32, z + 1.55)], D, seg=16, loc=(0, 1.05, 0), mirror=True); m.ball(.34, (-3.95, 1.05, z + 1.55), "gun", seg=12, mirror=True); m.cyl(.32, .5, (-7.5, 1.05, z + 1.55), "burnt", "x", seg=14, mirror=True); m.cyl(.26, .06, (-7.76, 1.05, z + 1.55), "hole", "x", seg=12, mirror=True); m.mark("smoke", (-7.9, 1.05, z + 1.6))
    # fuel tanks along the sides, round windows, open ramp
    m.hull([(4.1, .10, .2, .2, z - .72), (3.3, .42, .50, .46, z - .72, 3), (-3.4, .42, .50, .46, z - .72, 3), (-4.4, .1, .2, .2, z - .72)], C, seg=14, fine=2, loc=(0, 1.42, 0), mirror=True)
    for x in (3.3, 1.6, -.1, -1.8, -3.5): m.cyl(.21, .05, (x, 1.265, z + .42), "glass", "y", seg=14, mirror=True); m.cyl(.25, .03, (x, 1.262, z + .42), D, "y", seg=14, mirror=True)
    m.box((1.0, .05, 1.55), (4.75, 1.255, z - .1), "hole", bevel=.02, mirror=True); m.box((.9, .06, .7), (4.75, 1.27, z - .55), D, bevel=.02, mirror=True); m.box((1.9, 2.1, .10), (-7.5, 0, z - .78), D, bevel=.02, rot=(0, -24, 0)); m.box((.08, 2.0, 1.2), (-6.9, 0, z - .05), "hole", bevel=0); m.box((.9, .04, .5), (.6, 1.285, z + .82), "team", bevel=0, mirror=True)
    m.machine_gun((4.75, 1.3, z - .2), .8); m.mark("muzzle", (5.9, 1.4, z + .02)); m.cyl(.05, 1.0, (1.5, 1.4, z + .98), "steel", "x", seg=6, mirror=True)
    m.wheel(.34, .24, (3.4, 1.45, .34)); m.wheel(.34, .24, (3.4, 1.12, .34)); m.wheel(.34, .24, (-4.4, 1.45, .34)); m.cyl(.09, .6, (3.4, 1.28, .7), "steel", seg=8, mirror=True); m.cyl(.09, .6, (-4.4, 1.45, .7), "steel", seg=8, mirror=True)
    lights(m, 0, 1.9, z - .6, -7.95, z + 2.4); m.cyl(.22, .6, (4.6, 0, z + 2.1), "gun", seg=10); m.cyl(.22, .5, (-6.4, 0, z + 3.05), "gun", seg=10)
    rotor(m, 4.6, 0, z + 2.45, 8.9, 3, .80, start=20); rotor(m, -6.4, 0, z + 3.35, 8.9, 3, .80, name="rotor_2", start=80); m.scale(.52)


# ---------------------------------------------------------------- drones
def propeller(m, x, z, r=.6, y=0, blades=3, name="propeller"):
    with m.part(name, (x, y, z)):
        m.cyl(.13, .36, (x - .05, y, z), "gun", "x", r2=.04, seg=10, rot=(0, 180, 0))
        for i in range(blades): a = 360 / blades * i; q = math.radians(a); m.box((.05, .17, r * .94), (x, y - math.sin(q) * r * .5, z + math.cos(q) * r * .5), "dark", bevel=0, rot=(a, 0, 0)); m.box((.055, .175, r * .1), (x, y - math.sin(q) * r * .94, z + math.cos(q) * r * .94), "band_yellow", bevel=0, rot=(a, 0, 0))


@model("drone_albatross")
def albatross(m, n):
    """Reconnaissance drone for a whole day in the air: whale-shaped head, very long white wings, engine on its back."""
    z = 1.75; C, W = "sky_dark", "round"
    m.hull([(6.6, .06, .06, .06, z - .1), (6.0, .56, .62, .50, z), (4.4, .82, 1.02, .66, z + .02), (2.4, .74, .86, .66, z), (-1.0, .62, .62, .60, z), (-4.4, .50, .5, .5, z + .05), (-6.6, .24, .26, .26, z + .15)], C, seg=22); m.cyl(.02, .9, (6.9, 0, z - .1), "steel", "x", seg=6)
    m.hull([(-1.9, .46, .50, .3, z + .84), (-2.4, .58, .62, .3, z + .84), (-5.0, .50, .54, .3, z + .84), (-6.6, .36, .38, .3, z + .84)], C, seg=18); m.cyl(.43, .05, (-1.92, 0, z + .92), "hole", "x", seg=16); m.exhaust(-7.0, 0, z + .86, .34, .7, mirror=False)
    r, t = (.7, -1.2, .5, z - .34, .24), (-.95, -1.6, 19.6, z - .02, .06); m.aero([r, t], W, flap=.78); band(m, r, t, .80, .87); m.aero([(-4.6, -6.6, .3, z + .4, .16), (-6.3, -7.3, 2.0, z + 2.3, .06)], W, flap=.72); band(m, (-4.6, -6.6, .3, z + .4, .16), (-6.3, -7.3, 2.0, z + 2.3, .06), .78, .94)
    m.hull([(3.2, .2, .1, .16, z - .62), (2.4, .4, .2, .32, z - .62), (.9, .4, .2, .32, z - .62), (.2, .1, .1, .1, z - .6)], "sky_mid", seg=14); m.ball(.34, (4.7, 0, z - .66), "glass", seg=14); m.light((-1.2, 19.6, z), "green_lamp", .10); m.light((-1.2, -19.6, z), "red_lamp", .10); blade(m, 1.0, z + .74)
    gear(m, 4.2, 1.2, -1.6, 1.6, 1.35, .26, .36, twin=True, pivot=1.2); m.scale(.31)


@model("drone_kite")
def kite(m, n):
    """Armed propeller drone with an upturned tail."""
    z = 1.35; C = "sky_light"
    m.hull([(4.1, .06, .06, .06, z + .06), (3.7, .36, .44, .32, z + .08), (2.7, .44, .60, .38, z + .06), (1.2, .38, .42, .38, z), (-1.6, .34, .34, .34, z), (-3.6, .30, .32, .32, z + .02), (-4.2, .2, .22, .22, z + .04)], C, seg=20); r, t = (.65, -.45, .3, z + .18, .16), (.15, -.35, 8.5, z + .42, .05); m.aero([r, t], C, flap=.76); band(m, r, t, .78, .86)
    for s in (1,): m.aero([(-3.1, -4.0, .15, z - .1, .10), (-3.6, -4.2, 1.65, z - 1.05, .04)], C, flap=.7)
    fin(m, (-2.9, -4.1, z + .25, 0, .12), (-3.7, -4.3, z + 1.3, 0, .05), C, (.66, .90)); m.box((.8, .34, .24), (-2.3, 0, z + .42), "sky_mid", bevel=.08); m.box((.05, .24, .14), (-1.89, 0, z + .42), "hole", bevel=0)
    m.ball(.26, (3.0, 0, z - .46), "glass", seg=14); m.cyl(.28, .14, (3.0, 0, z - .32), "sky_mid", seg=14); m.box((.6, .3, .1), (3.95, 0, z - .1), "gun", bevel=.03)
    for y in (1.4, 2.2): m.box((.5, .06, .22), (.05, y, z + .06), "sky_mid", bevel=.01, mirror=True); m.ordnance("ground", (.1, y, z - .16), 1.64, r=.09)
    m.mark("muzzle", (1.0, 1.4, z - .16)); m.light((-.1, 8.5, z + .44), "green_lamp", .06); m.light((-.1, -8.5, z + .44), "red_lamp", .06); blade(m, 1.4, z + .40); propeller(m, -4.42, z + .04, 1.1, blades=2); gear(m, 2.6, 1.05, -.5, .75, 1.1, .18, .24, pivot=1.05); m.scale(.52)


@model("drone_condor")
def condor(m, n):
    """Heavy strike drone with six weapons below its wings."""
    z = 1.75; C, D = "sky_mid", "sky_light"
    m.hull([(5.3, .08, .08, .08, z + .06), (4.8, .48, .56, .42, z + .10), (3.6, .58, .78, .50, z + .08), (1.8, .50, .56, .50, z), (-1.6, .46, .46, .46, z), (-4.0, .42, .46, .44, z + .02), (-5.0, .26, .3, .3, z + .06)], two(C, D), seg=22); r, t = (.95, -.75, .4, z + .20, .24), (.15, -.50, 10.0, z + .55, .07); m.aero([r, t], two(C, D), flap=.76); band(m, r, t, .80, .87)
    m.aero([(-3.5, -4.9, .2, z + .2, .14), (-4.4, -5.1, 2.4, z + 2.25, .05)], C, flap=.7); band(m, (-3.5, -4.9, .2, z + .2, .14), (-4.4, -5.1, 2.4, z + 2.25, .05), .74, .92); fin(m, (-3.9, -4.9, z - .3, 0, .1), (-4.5, -5.0, z - 1.25, 0, .05), C, None); m.box((1.3, .46, .34), (-2.7, 0, z + .54), D, bevel=.1); m.box((.05, .34, .2), (-2.04, 0, z + .56), "hole", bevel=0)
    m.ball(.33, (4.0, 0, z - .62), "glass", seg=16); m.cyl(.36, .16, (4.0, 0, z - .44), C, seg=16); m.hull([(2.2, .1, .1, .1, z - .52), (1.8, .26, .1, .18, z - .52), (.2, .26, .1, .18, z - .52), (-.2, .1, .1, .1, z - .52)], "radome_light", seg=12)
    pylon(m, .2, 1.7, z + .2, z - .12, 1.2, C); m.ordnance("guided", (.2, 1.7, z - .30), 3.1, r=.16); pylon(m, .15, 2.9, z + .24, z - .04, 1.1, C); m.ordnance("ground", (.2, 2.72, z - .18), 1.7, r=.09); m.ordnance("ground", (.2, 3.08, z - .18), 1.7, r=.09); pylon(m, .1, 4.3, z + .28, z + .06, .9, C); m.ordnance("ground", (.15, 4.3, z - .08), 1.7, r=.09)
    m.mark("muzzle", (1.4, 2.9, z - .2)); m.light((-.2, 10.0, z + .57), "green_lamp", .07); m.light((-.2, -10.0, z + .57), "red_lamp", .07); blade(m, 1.6, z + .56); propeller(m, -5.25, z + .06, 1.45, blades=4); gear(m, 3.5, 1.35, -.6, 1.0, 1.45, .22, .32, pivot=1.35); m.scale(.56)


@model("drone_swarm")
def thornbug(m, n):
    """Cheap one-way drone: a flying wedge with a charge in the nose and a buzzing engine behind."""
    z = .42; C = "sky_light"
    m.aero([(1.55, -1.25, .0, z, .26), (1.0, -1.25, .32, z, .20), (-.75, -1.35, 1.75, z, .06)], two(C, "sky_belly")); m.hull([(2.1, .03, .03, .03, z), (1.75, .17, .19, .17, z), (.8, .21, .24, .2, z), (-1.0, .19, .22, .18, z), (-1.5, .13, .14, .14, z)], C, seg=16); m.cyl(.174, .06, (1.7, 0, z), "band_red", "x", seg=14)
    m.aero([(-.6, -1.4, -.34, 0, .05), (-.95, -1.45, .46, 0, .03)], C, up=True, loc=(0, 1.72, z), mirror=True); m.aero([(-.86, -1.44, .22, 0, .05), (-.95, -1.45, .44, 0, .04)], "team", up=True, loc=(0, 1.72, z), mirror=True, rough=True); m.box((.32, .3, .2), (-1.45, 0, z + .12), "gun", bevel=.04); m.cyl(.05, .34, (-1.45, .22, z + .1), "steel", "y", seg=8, mirror=True)
    with m.part("propeller", (-1.72, 0, z)): m.cyl(.06, .12, (-1.7, 0, z), "gun", "x", seg=8); m.box((.03, .08, .9), (-1.74, 0, z), "wood", bevel=0, rot=(24, 0, 0))
    m.box((.6, .5, .02), (.2, .45, z + .115), "team2", bevel=0, mirror=True, rot=(0, 0, -30)); m.scale(.58)
