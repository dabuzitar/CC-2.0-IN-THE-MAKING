"""Jets, bombers, helicopters and drones. Original shapes. Nose points to +X, wheels stand on z = 0."""
import math
from kit import model

GEAR = 1.05  # height of the fuselage centre line above the ground


def gear(m, nose_x, main_x, main_y, z=GEAR, r=.24):
    """Landing gear, hidden in flight."""
    with m.part("gear", (0, 0, z)):
        m.cyl(.05, z - r, (nose_x, 0, (z + r) / 2), "steel", seg=7); m.cyl(r * .8, .14, (nose_x, 0, r * .8), "rubber", "y", seg=12)
        m.cyl(.06, z - r, (main_x, main_y, (z + r) / 2), "steel", seg=7, mirror=True); m.cyl(r, .18, (main_x, main_y, r), "rubber", "y", seg=12, mirror=True)


def nozzle(m, x, y, z, r, mirror=True):
    m.cyl(r, .7, (x, y, z), "gun", "x", r2=r * .86, seg=14, mirror=mirror and y != 0)
    m.cyl(r * .8, .05, (x - .3, y, z), "dark", "x", seg=14, mirror=mirror and y != 0)
    m.mark("jet", (x - .4, y, z))
    if mirror and y: m.mark("jet", (x - .4, -y, z))


def canopy(m, x, z, length, w=.42, h=.42):
    m.loft([(x + length / 2, .04, .03, z), (x + length * .22, w * .8, h * .75, z + .04), (x - length * .1, w, h, z + .06), (x - length / 2, w * .5, h * .4, z + .02)], "canopy", seg=14)
    m.box((.05, w * 1.7, .06), (x + length * .02, 0, z + h * .93), "dark", bevel=0)


def store(m, x, y, z, length=2.2, r=.09, color="missile", nose="warhead"):
    """A missile or bomb below the wing."""
    m.box((length * .4, .06, .16), (x, y, z + r + .07), "camo2", bevel=.01, mirror=True)
    m.cyl(r, length, (x, y, z), color, "x", seg=8, mirror=True); m.cyl(r, r * 3.4, (x + length / 2 + r * 1.7, y, z), nose, "x", r2=.01, seg=8, mirror=True)
    m.box((.3, r * 5, .02), (x - length * .42, y, z), "dark", bevel=0, mirror=True); m.box((.3, .02, r * 5), (x - length * .42, y, z), "dark", bevel=0, mirror=True)


def roundels(m, x, y, z, size=.5):
    m.box((size, size * 1.7, .02), (x, y, z), "team", bevel=0, mirror=True)


# ---------------------------------------------------------------- fighters
@model("jet_stormcrow")
def stormcrow(m, n):
    """Heavy twin-engine fighter with a broad body."""
    z = GEAR + .2
    m.loft([(5.6, .03, .03, z - .05), (4.7, .22, .22, z), (3.4, .42, .44, z + .08), (1.8, .56, .55, z + .1), (-.4, .75, .5, z), (-3.4, .72, .42, z), (-4.2, .5, .32, z)], "camo", square=2.6)
    m.cyl(.03, .7, (5.8, 0, z - .05), "dark", "x", seg=6)
    canopy(m, 2.7, z + .42, 2.2)
    m.prism([(1.7, -.42), (1.95, .42), (-2.6, .4), (-2.6, -.36)], .62, (0, .98, z), "camo", bevel=.08, mirror=True); m.box((.05, .5, .62), (1.83, .98, z), "dark", bevel=0, mirror=True, rot=(0, 16, 0))
    m.wing((1.1, -2.3, 1.1, z + .12), (-1.35, -2.35, 3.25, z + .05), "camo", .16); m.wing((-.2, -.75, 2.0, z + .16), (-1.2, -1.5, 3.0, z + .12), "team", .05)
    m.wing((-2.6, -4.3, .9, z), (-3.9, -4.75, 2.25, z - .05), "camo2", .1)
    for s in (-1, 1): m.prism([(-1.9, 0), (-3.9, 1.75), (-4.5, 1.75), (-4.1, 0)], .09, (0, s * .98, z + .35), "camo", bevel=.02, rot=(-s * 9, 0, 0))
    m.box((.55, .11, .5), (-4.0, 1.18, z + 1.75), "team", bevel=0, mirror=True)
    nozzle(m, -4.35, .48, z, .4); store(m, -.6, 2.0, z - .35); store(m, -1.1, 2.75, z - .3, 1.9); roundels(m, -1.1, 1.75, z + .22); gear(m, 3.3, -1.3, 1.0, z)


@model("jet_northwind")
def northwind(m, n):
    """Long-nosed fighter with a blended wing and small canards."""
    z = GEAR + .15
    m.loft([(5.9, .03, .03, z - .15), (4.8, .2, .2, z - .08), (3.5, .4, .42, z + .06), (2.0, .5, .55, z + .16), (.4, .5, .42, z + .1), (-3.8, .3, .25, z + .05), (-5.0, .12, .12, z)], "camo", square=2.2)
    canopy(m, 3.0, z + .45, 1.9)
    m.plan([(3.2, .3), (1.6, .95), (-2.6, 1.3), (-3.6, 1.25), (-3.6, 0), (3.2, 0)], .2, (0, 0, z - .02), "camo", bevel=.03, mirror=True)
    m.prism([(1.5, -.55), (1.7, -.05), (-3.9, .18), (-3.9, -.38)], .72, (0, .85, z), "camo2", bevel=.1, mirror=True); m.box((.05, .58, .42), (1.55, .85, z - .3), "dark", bevel=0, mirror=True, rot=(0, 20, 0))
    m.wing((1.0, -2.6, 1.0, z + .1), (-1.5, -2.6, 3.25, z + .05), "camo", .15); m.wing((2.6, 1.8, .7, z + .15), (1.85, 1.5, 1.6, z + .15), "camo2", .06); m.wing((-3.0, -4.4, 1.0, z), (-4.0, -4.7, 2.2, z), "camo2", .09)
    for s in (-1, 1): m.prism([(-2.0, 0), (-3.6, 1.8), (-4.3, 1.8), (-3.9, 0)], .09, (0, s * 1.05, z + .15), "camo", bevel=.02)
    m.box((.6, .11, .45), (-3.85, 1.05, z + 1.55), "team", bevel=0, mirror=True); m.wing((-.4, -1.0, 2.1, z + .15), (-1.4, -1.75, 3.05, z + .11), "team", .05)
    nozzle(m, -4.2, .85, z - .08, .38); store(m, -.4, 1.9, z - .3, 2.4); store(m, -1.3, 2.8, z - .25, 1.9); gear(m, 3.0, -1.5, 1.1, z)


@model("jet_swiftlet")
def swiftlet(m, n):
    """Small single-engine delta."""
    z = GEAR
    m.loft([(4.6, .03, .03, z), (3.6, .2, .2, z + .02), (2.4, .36, .38, z + .06), (.8, .45, .46, z + .08), (-2.6, .42, .42, z + .02), (-3.6, .32, .32, z)], "camo", square=2.2)
    m.cyl(.025, .7, (4.9, 0, z), "dark", "x", seg=6); canopy(m, 2.1, z + .36, 1.7, .36, .36)
    m.prism([(1.3, -.32), (1.45, .28), (-.8, .25), (-.8, -.3)], .3, (0, .55, z), "camo2", bevel=.08, mirror=True); m.box((.05, .24, .4), (1.38, .55, z), "dark", bevel=0, mirror=True, rot=(0, 14, 0))
    m.wing((1.2, -2.8, .4, z - .05), (-2.0, -2.8, 2.65, z - .08), "camo", .14); m.wing((2.1, 1.4, .4, z + .2), (1.4, 1.1, 1.3, z + .2), "camo2", .05); m.wing((-.9, -1.4, 1.6, z - .02), (-1.9, -2.2, 2.4, z - .05), "team", .05)
    m.prism([(-1.2, 0), (-3.0, 1.75), (-3.7, 1.75), (-3.4, 0)], .1, (0, 0, z + .35), "camo", bevel=.02); m.box((.6, .12, .5), (-3.2, 0, z + 1.8), "team", bevel=0)
    nozzle(m, -3.75, 0, z, .36); store(m, -1.0, 1.6, z - .3, 1.8, .08); store(m, -2.0, 2.55, z - .1, 1.6, .06); gear(m, 2.2, -1.2, .8, z, .2)


def stealth_body(m, z, L=5.4, w=1.05, color="camo"):
    m.prism([(L, 0), (L * .55, .28), (0, .5), (-L * .6, .3), (-L * .78, .02), (-L * .6, -.28), (0, -.4), (L * .55, -.22)], w, (0, 0, z), color, bevel=.1, taper=.55)


@model("stealth_nightglass")
def nightglass(m, n):
    """Faceted twin-tail stealth fighter."""
    z = GEAR + .15
    m.plan([(5.3, 0), (4.2, .38), (2.4, .95), (-2.9, 1.35), (-3.9, 1.1), (-4.1, 0)], .3, (0, 0, z - .02), "camo", bevel=.0, top=.72, mirror=True, shift=(0, 0)); m.plan([(5.3, 0), (4.2, .38), (2.4, .95), (-2.9, 1.35), (-3.9, 1.1), (-4.1, 0)], .3, (0, 0, z), "camo2", bevel=.0, top=.8, mirror=True, rot=(180, 0, 0))
    stealth_body(m, z + .05, 4.7, .95); canopy(m, 2.5, z + .36, 2.1, .36, .34)
    m.wing((1.5, -2.6, 1.1, z), (-1.9, -2.7, 3.2, z), "camo", .14); m.wing((-2.6, -4.0, 1.1, z), (-4.0, -4.7, 2.3, z), "camo2", .08)
    for s in (-1, 1): m.prism([(-1.9, 0), (-3.4, 1.35), (-4.1, 1.2), (-3.6, 0)], .07, (0, s * 1.2, z + .2), "camo", bevel=.01, rot=(-s * 28, 0, 0))
    m.box((1.2, .04, .4), (1.5, .98, z - .05), "dark", bevel=0, mirror=True, rot=(0, 0, 9)); m.wing((-1.0, -1.5, 2.0, z + .05), (-1.95, -2.35, 3.0, z + .04), "team2", .04)
    m.box((.7, .8, .16), (-4.0, .5, z), "gun", bevel=.03, mirror=True); m.mark("jet", (-4.4, .5, z)); m.mark("jet", (-4.4, -.5, z)); gear(m, 3.0, -1.4, 1.0, z)


@model("stealth_paleowl")
def paleowl(m, n):
    """Broad, flat stealth fighter with widely spaced engines."""
    z = GEAR + .15
    stealth_body(m, z, 5.3, .8); canopy(m, 3.1, z + .33, 1.8, .36, .34)
    m.plan([(3.8, .2), (2.2, 1.3), (-2.4, 1.65), (-3.6, 1.3), (-3.6, .1)], .24, (0, 0, z - .05), "camo", bevel=.02, top=.94, mirror=True); m.prism([(1.4, -.4), (1.7, .08), (-3.6, .2), (-3.6, -.3)], .72, (0, .95, z), "camo2", bevel=.1, mirror=True); m.box((.05, .56, .36), (1.6, .95, z - .16), "dark", bevel=0, mirror=True, rot=(0, 24, 0))
    m.wing((1.3, -2.4, 1.4, z + .02), (-1.6, -2.6, 3.25, z), "camo", .14); m.wing((-2.4, -3.9, 1.4, z), (-3.7, -4.6, 2.5, z), "camo2", .08)
    for s in (-1, 1): m.prism([(-2.0, 0), (-3.1, 1.2), (-3.9, 1.2), (-3.5, 0)], .07, (0, s * 1.4, z + .15), "camo", bevel=.01, rot=(-s * 24, 0, 0))
    m.wing((-.8, -1.35, 2.2, z + .06), (-1.65, -2.2, 3.05, z + .04), "team", .04); nozzle(m, -3.9, .95, z - .03, .34); gear(m, 3.0, -1.4, 1.1, z)


@model("stealth_heron")
def heron(m, n):
    """Slim stealth fighter with canards and a long body."""
    z = GEAR + .15
    stealth_body(m, z, 5.7, .92); canopy(m, 3.3, z + .36, 2.0, .36, .36)
    m.plan([(3.5, .2), (2.2, .95), (-3.4, 1.15), (-4.3, .9), (-4.3, .1)], .26, (0, 0, z - .06), "camo", bevel=.02, top=.92, mirror=True); m.box((1.5, .45, .55), (1.7, .72, z - .08), "camo2", bevel=.1, mirror=True); m.box((.05, .36, .42), (2.46, .72, z - .08), "dark", bevel=0, mirror=True)
    m.wing((2.7, 1.5, .8, z + .12), (1.7, 1.2, 2.0, z + .16), "camo2", .06); m.wing((.6, -3.0, 1.0, z), (-2.4, -3.2, 3.2, z - .02), "camo", .14)
    for s in (-1, 1): m.prism([(-2.6, 0), (-3.7, 1.25), (-4.5, 1.2), (-4.1, 0)], .07, (0, s * .95, z + .18), "camo", bevel=.01, rot=(-s * 26, 0, 0))
    m.wing((-1.4, -1.95, 2.0, z + .05), (-2.35, -2.8, 3.0, z + .03), "team", .04); nozzle(m, -4.5, .45, z, .34); gear(m, 3.0, -1.6, .9, z)


# ---------------------------------------------------------------- ground attack
@model("attack_mauler")
def mauler(m, n):
    """Slow, armoured tank hunter with straight wings and engines above the body."""
    z = GEAR + .3
    m.loft([(5.0, .18, .18, z - .1), (4.4, .36, .38, z - .04), (3.0, .48, .56, z + .06), (.5, .5, .55, z + .04), (-2.6, .34, .38, z + .06), (-4.6, .16, .18, z + .12)], "camo", square=2.8)
    m.cyl(.14, 1.1, (5.2, 0, z - .2), "gun", "x", seg=10); m.cyl(.17, .3, (4.75, 0, z - .2), "dark", "x", seg=10); m.mark("muzzle", (5.8, 0, z - .2)); canopy(m, 3.1, z + .5, 1.8, .4, .42)
    m.wing((1.2, -.7, .4, z - .15), (.6, -.6, 3.25, z), "camo", .24); m.box((1.7, .24, .3), (.1, 1.75, z - .25), "camo2", bevel=.1, mirror=True); m.wing((.95, .2, 2.5, z + .02), (.75, .1, 3.0, z + .04), "team", .08)
    m.cyl(.5, 1.9, (-1.7, .82, z + .72), "camo2", "x", seg=16, mirror=True, bevel=.08); m.cyl(.4, .05, (-.73, .82, z + .72), "dark", "x", seg=16, mirror=True); m.cyl(.33, .3, (-2.75, .82, z + .72), "gun", "x", r2=.26, seg=14, mirror=True); m.mark("jet", (-2.95, .82, z + .72)); m.mark("jet", (-2.95, -.82, z + .72))
    m.box((.9, .16, .4), (-1.7, .45, z + .45), "camo", bevel=.03, mirror=True); m.wing((-3.7, -4.7, .1, z + .2), (-3.85, -4.65, 1.9, z + .2), "camo", .12)
    m.prism([(-3.5, -.2), (-3.8, 1.1), (-4.5, 1.1), (-4.8, -.2)], .1, (0, 1.9, z + .3), "camo2", bevel=.02, mirror=True); m.box((.5, .12, .35), (-4.15, 1.9, z + 1.15), "team", bevel=0, mirror=True)
    for y in (1.1, 2.4, 2.85): store(m, .2, y, z - .5, 1.7, .1, "tarp", "yellow")
    gear(m, 3.6, .1, 1.75, z)


@model("attack_firefinch")
def firefinch(m, n):
    """Compact swept-wing strike jet."""
    z = GEAR + .1
    m.loft([(4.4, .05, .05, z - .1), (3.7, .28, .28, z - .04), (2.4, .42, .46, z + .06), (.6, .5, .5, z + .06), (-2.4, .4, .38, z + .08), (-3.8, .18, .2, z + .12)], "camo", square=2.5); canopy(m, 2.4, z + .42, 1.8, .38, .4)
    m.prism([(1.5, -.4), (1.6, .2), (-2.2, .22), (-2.4, -.3)], .5, (0, .66, z), "camo2", bevel=.1, mirror=True); m.box((.05, .36, .42), (1.56, .66, z - .1), "dark", bevel=0, mirror=True)
    m.wing((.9, -1.0, .8, z + .22), (-.8, -1.7, 2.85, z + .12), "camo", .16); m.wing((.05, -.45, 1.7, z + .24), (-.6, -1.2, 2.6, z + .18), "team", .06); m.wing((-2.8, -3.8, .2, z + .2), (-3.6, -4.2, 1.6, z + .1), "camo2", .09); m.prism([(-2.0, 0), (-3.4, 1.5), (-4.1, 1.5), (-3.8, 0)], .11, (0, 0, z + .3), "camo", bevel=.02); m.box((.6, .13, .4), (-3.65, 0, z + 1.6), "team", bevel=0)
    m.cyl(.26, .4, (-2.4, .66, z - .05), "gun", "x", r2=.2, seg=12, mirror=True); m.mark("jet", (-2.7, .66, z - .05)); m.mark("jet", (-2.7, -.66, z - .05)); store(m, 0, 1.4, z - .25, 1.8, .1, "tarp", "yellow"); store(m, -.5, 2.2, z - .2, 1.7, .08); gear(m, 2.4, -.8, .9, z)


# ---------------------------------------------------------------- bombers
@model("bomber_cloudbreaker")
def cloudbreaker(m, n):
    """Large swept-wing bomber with four engines."""
    z = GEAR + .75
    m.loft([(8.0, .08, .08, z - .15), (7.0, .5, .5, z - .05), (5.0, .82, .85, z + .05), (0, .92, .92, z + .05), (-4.5, .7, .7, z + .2), (-7.6, .2, .24, z + .55)], "camo", square=2.3, seg=18)
    m.box((.7, .9, .3), (6.4, 0, z + .5), "glass", bevel=.05, rot=(0, 24, 0)); m.box((.6, .04, .24), (5.7, .72, z + .5), "glass", bevel=0, mirror=True)
    m.wing((2.6, -1.2, .7, z + .3), (-2.8, -4.0, 6.4, z + .1), "camo", .36); m.wing((-1.75, -2.55, 4.7, z + .25), (-2.75, -3.7, 6.0, z + .18), "team", .12)
    for y, x in ((2.4, .5), (3.9, -.9)):
        m.box((1.0, .12, .4), (x - .2, y, z - .05), "camo2", bevel=.03, mirror=True); m.cyl(.42, 2.0, (x + .2, y, z - .42), "camo2", "x", seg=14, mirror=True, bevel=.06); m.cyl(.34, .05, (x + 1.22, y, z - .42), "dark", "x", seg=14, mirror=True); m.cyl(.3, .3, (x - .92, y, z - .42), "gun", "x", r2=.22, seg=12, mirror=True); m.mark("jet", (x - 1.2, y, z - .42)); m.mark("jet", (x - 1.2, -y, z - .42))
    m.wing((-5.6, -7.0, .2, z + .5), (-7.2, -8.0, 2.8, z + .5), "camo2", .16); m.prism([(-4.8, 0), (-7.0, 2.7), (-8.0, 2.7), (-7.6, 0)], .16, (0, 0, z + .6), "camo", bevel=.03); m.box((.8, .18, .8), (-7.2, 0, z + 2.7), "team", bevel=0); m.box((3.6, .9, .06), (.6, 0, z - .9), "dark", bevel=0)
    gear(m, 5.4, -.4, .9, z, .34)


@model("bomber_manta")
def manta(m, n):
    """Flying wing."""
    z = GEAR + .3
    outline = [(3.6, 0), (2.9, .7), (-2.4, 6.0), (-3.3, 5.6), (-1.6, 3.6), (-2.8, 2.4), (-1.7, 1.3), (-2.9, 0)]
    m.plan(outline, .3, (0, 0, z), "camo", bevel=0, top=.86, mirror=True, shift=(-.05, 0)); m.plan(outline, .22, (0, 0, z), "camo2", bevel=0, top=.86, mirror=True, rot=(180, 0, 0))
    m.loft([(3.2, .1, .06, z + .15), (2.3, .65, .42, z + .24), (.6, .9, .56, z + .24), (-1.6, .5, .26, z + .2), (-2.5, .1, .06, z + .15)], "camo", seg=16); m.box((.5, .9, .12), (2.05, 0, z + .62), "glass", bevel=.03, rot=(0, 28, 0)); m.box((.06, .34, .2), (1.85, .45, z + .5), "glass", bevel=0, mirror=True)
    m.loft([(1.5, .5, .2, z + .3), (.2, .55, .26, z + .32), (-1.7, .4, .1, z + .26)], "camo2", seg=12, loc=(0, 1.55, 0), mirror=True); m.box((.06, .8, .22), (1.5, 1.55, z + .34), "dark", bevel=0, mirror=True); m.box((.7, .7, .05), (-1.75, 1.5, z + .28), "gun", bevel=0, mirror=True)
    m.plan([(-1.35, 4.2), (-2.35, 5.3), (-2.7, 5.15), (-1.8, 4.05)], .02, (0, 0, z + .28), "team2", bevel=0, mirror=True); m.mark("jet", (-2.3, 1.5, z + .3)); m.mark("jet", (-2.3, -1.5, z + .3)); gear(m, 2.0, -.9, 1.5, z, .3)


# ---------------------------------------------------------------- helicopters
def rotor(m, x, y, z, r, blades=4, chord=.3, name="rotor"):
    with m.part(name, (x, y, z)):
        m.cyl(.16, .34, (x, y, z), "gun", seg=10, bevel=.03)
        for i in range(blades):
            a = 360 / blades * i
            m.box((r, chord, .05), (x + math.cos(math.radians(a)) * r * .52, y + math.sin(math.radians(a)) * r * .52, z + .08), "dark", bevel=0, rot=(3, 0, a))
            m.box((r * .08, chord * 1.02, .055), (x + math.cos(math.radians(a)) * r * .97, y + math.sin(math.radians(a)) * r * .97, z + .08), "yellow", bevel=0, rot=(3, 0, a))
    with m.part(name + "_blur", (x, y, z)): m.cyl(r * 1.02, .01, (x, y, z + .1), "dark", seg=36)


def tail_rotor(m, x, y, z, r=.8):
    with m.part("tail_rotor", (x, y, z)):
        m.cyl(.08, .2, (x, y, z), "gun", "y", seg=8)
        for a in (0, 90, 180, 270): m.box((r, .03, .14), (x + math.cos(math.radians(a)) * r * .5, y, z + math.sin(math.radians(a)) * r * .5), "dark", bevel=0, rot=(0, -a, 0))


def pod(m, x, y, z, length=1.3, r=.2):
    m.cyl(r, length, (x, y, z), "camo2", "x", seg=12, mirror=True, bevel=.03); m.cyl(r * .82, .03, (x + length / 2 + .01, y, z), "dark", "x", seg=12, mirror=True)


@model("heli_dragonfly")
def dragonfly(m, n):
    """Tandem two-seat gunship."""
    z = 1.35
    m.loft([(3.4, .1, .12, z - .1), (2.9, .34, .36, z), (1.7, .46, .58, z + .16), (.2, .55, .68, z + .16), (-1.2, .42, .46, z + .22), (-2.6, .22, .26, z + .32), (-5.0, .14, .18, z + .42)], "camo", square=3)
    m.prism([(2.9, .24), (2.35, .72), (1.5, .8), (1.35, 1.12), (.4, 1.2), (.3, .5)], .62, (0, 0, z), "canopy", bevel=.05, taper=.7); m.box((.06, .66, .1), (1.42, 0, z + .85), "camo", bevel=0)
    m.cyl(.34, 1.9, (-.5, .6, z + .62), "camo2", "x", seg=14, mirror=True, bevel=.06); m.cyl(.24, .3, (-1.55, .66, z + .62), "gun", "x", seg=10, mirror=True); m.cyl(.26, .04, (.46, .6, z + .62), "dark", "x", seg=12, mirror=True); m.box((1.1, .7, .3), (-.2, 0, z + .92), "camo2", bevel=.08)
    m.wing((.4, -.5, .4, z + .05), (.1, -.5, 1.9, z - .05), "camo", .14); pod(m, 0, 1.15, z - .32)
    for y in (1.62, 1.86):
        for dz in (-.16, -.38): m.cyl(.07, 1.3, (.05, y, z + dz), "tarp", "x", seg=7, mirror=True)
    m.box((.5, .12, .4), (-3.6, .15, z + .4), "team", bevel=0, mirror=True); m.prism([(-4.6, 0), (-5.3, 1.35), (-5.75, 1.35), (-5.3, 0)], .12, (0, 0, z + .4), "camo", bevel=.02); m.wing((-4.5, -5.1, .1, z + .35), (-4.7, -5.2, 1.1, z + .35), "camo2", .06); tail_rotor(m, -5.45, .22, z + 1.6)
    with m.part("turret", (2.5, 0, z - .35)): m.ball(.24, (2.5, 0, z - .42), "gun", seg=10); m.cyl(.05, 1.2, (3.2, 0, z - .5), "gun", "x", seg=7); m.mark("muzzle", (3.9, 0, z - .5))
    m.ball(.16, (3.35, 0, z + .12), "glass", seg=8); m.cyl(.05, 1.0, (.9, .55, z - .75), "steel", seg=6, mirror=True, rot=(-18, 0, 0)); m.cyl(.24, .16, (.9, .75, .24), "rubber", "y", seg=12, mirror=True); m.cyl(.16, .1, (-4.6, 0, .75), "rubber", "y", seg=10); m.cyl(.04, .8, (-4.5, 0, 1.2), "steel", seg=6)
    rotor(m, -.1, 0, z + 1.35, 4.3)


@model("heli_gryphon")
def gryphon(m, n):
    """Heavy assault helicopter with two bubble cockpits and a troop cabin."""
    z = 1.5
    m.loft([(3.9, .12, .14, z - .25), (3.3, .42, .42, z - .1), (2.0, .62, .72, z + .06), (.2, .78, .84, z + .1), (-1.6, .66, .7, z + .16), (-3.2, .26, .32, z + .42), (-5.8, .16, .2, z + .55)], "camo", square=2.8)
    m.ball(.42, (2.95, 0, z + .42), "canopy", scale=(1.25, .9, .9)); m.ball(.46, (2.0, 0, z + .8), "canopy", scale=(1.25, .95, .9)); m.box((.9, .04, .8), (.2, .79, z + .1), "camo2", bevel=0, mirror=True)
    for i in range(2): m.cyl(.13, .05, (-.7 + i * .5, .76, z + .35), "glass", "y", seg=12, mirror=True)
    m.cyl(.32, 2.2, (.1, .42, z + 1.02), "camo2", "x", seg=14, mirror=True, bevel=.06); m.cyl(.24, .05, (1.23, .42, z + 1.02), "dark", "x", seg=12, mirror=True); m.cyl(.2, .3, (-1.0, .6, z + 1.02), "gun", "x", seg=10, mirror=True)
    m.wing((.6, -.7, .6, z + .2), (.1, -.6, 2.4, z - .25), "camo", .18); pod(m, 0, 1.3, z - .28, 1.5, .24); pod(m, -.05, 1.9, z - .38, 1.5, .24); m.cyl(.07, 1.4, (0, 2.4, z - .4), "tarp", "x", seg=7, mirror=True)
    m.box((.6, .12, .45), (-4.2, .18, z + .52), "team", bevel=0, mirror=True); m.prism([(-5.2, 0), (-6.1, 1.55), (-6.6, 1.55), (-6.2, 0)], .14, (0, 0, z + .5), "camo", bevel=.02); m.wing((-5.0, -5.7, .1, z + .55), (-5.3, -5.8, 1.3, z + .6), "camo2", .07); tail_rotor(m, -6.25, .24, z + 1.9, .9)
    with m.part("turret", (3.2, 0, z - .5)): m.ball(.24, (3.2, 0, z - .52), "gun", seg=10); m.cyl(.09, 1.0, (3.75, 0, z - .58), "gun", "x", seg=8); m.mark("muzzle", (4.4, 0, z - .58))
    m.cyl(.22, .16, (2.4, .3, .22), "rubber", "y", seg=12, mirror=True); m.cyl(.05, .7, (2.4, .3, .6), "steel", seg=6, mirror=True); m.cyl(.3, .2, (-.9, .95, .3), "rubber", "y", seg=12, mirror=True); m.cyl(.06, .8, (-.9, .85, .75), "steel", seg=6, mirror=True, rot=(12, 0, 0)); rotor(m, .1, 0, z + 1.6, 4.9, 5, .34)


@model("heli_gadfly")
def gadfly(m, n):
    """Small egg-shaped scout helicopter."""
    z = 1.2
    m.loft([(2.0, .1, .12, z), (1.6, .5, .52, z + .02), (.7, .7, .78, z + .12), (-.4, .6, .68, z + .16), (-1.3, .28, .32, z + .28), (-3.8, .1, .12, z + .4)], "camo", square=2.2); m.ball(.72, (.95, 0, z + .2), "canopy", scale=(1.15, .92, .88), seg=14); m.box((1.1, .06, .1), (1.1, 0, z + .84), "camo", bevel=.02, rot=(0, 18, 0))
    m.box((.9, .5, .3), (-.2, 0, z + .92), "camo2", bevel=.08); m.box((.5, .1, .28), (-2.6, .1, z + .36), "team", bevel=0, mirror=True); m.prism([(-3.3, -.3), (-3.8, .9), (-4.1, .9), (-3.9, -.3)], .08, (0, 0, z + .4), "camo", bevel=.01); m.wing((-3.2, -3.6, .05, z + .4), (-3.3, -3.6, .7, z + .4), "camo2", .05); tail_rotor(m, -3.85, .14, z + .9, .55)
    m.box((.24, 1.9, .08), (.1, 0, z - .28), "camo2", bevel=.01); pod(m, .1, .95, z - .42, 1.1, .18); m.cyl(.05, 1.4, (.5, .62, z - .42), "gun", "x", seg=7, mirror=True); m.mark("muzzle", (1.3, .62, z - .42))
    m.cyl(.04, 2.6, (.2, .72, .06), "steel", "x", seg=6, mirror=True); m.cyl(.035, .9, (.8, .6, .5), "steel", seg=6, mirror=True, rot=(-14, 0, 0)); m.cyl(.035, .9, (-.4, .6, .5), "steel", seg=6, mirror=True, rot=(-14, 0, 0)); rotor(m, .1, 0, z + 1.2, 3.5, 5, .22)


@model("heli_stork")
def stork(m, n):
    """Transport helicopter with sliding doors."""
    z = 1.45
    m.loft([(4.2, .3, .3, z - .15), (3.6, .72, .72, z), (2.4, .92, .95, z + .12), (-1.4, .92, .95, z + .12), (-2.8, .42, .5, z + .42), (-6.0, .16, .2, z + .62)], "camo", square=3.4); m.prism([(4.15, .05), (3.45, .78), (3.4, .78), (4.05, .02)], 1.3, (0, 0, z), "glass", bevel=0); m.box((.6, .04, .5), (3.05, .9, z + .42), "glass", bevel=0, mirror=True)
    m.box((1.5, .05, 1.3), (.9, .93, z + .1), "dark", bevel=0, mirror=True); m.box((1.4, .06, 1.35), (-.6, .95, z + .1), "camo2", bevel=.02, mirror=True)
    for i in range(3): m.box((.34, .03, .34), (-1.05 + i * .45, .985, z + .42), "glass", bevel=0, mirror=True)
    m.cyl(.36, 2.2, (.2, .5, z + 1.2), "camo2", "x", seg=14, mirror=True, bevel=.06); m.cyl(.26, .05, (1.33, .5, z + 1.2), "dark", "x", seg=12, mirror=True); m.box((2.6, .7, .3), (.1, 0, z + 1.18), "camo", bevel=.08); m.box((.8, 1.2, .03), (2.2, 0, z + 1.08), "team", bevel=0)
    m.prism([(-5.4, 0), (-6.3, 1.5), (-6.9, 1.5), (-6.4, 0)], .16, (0, 0, z + .6), "camo", bevel=.02); m.wing((-5.3, -6.0, .1, z + .62), (-5.6, -6.1, 1.5, z + .62), "camo2", .08); tail_rotor(m, -6.45, .26, z + 2.0, 1.0); m.box((.7, .14, .4), (-4.4, .2, z + .52), "team", bevel=0, mirror=True)
    for x, y in ((2.6, .8), (-1.6, .95)): m.cyl(.28, .2, (x, y, .28), "rubber", "y", seg=12, mirror=True); m.cyl(.06, .6, (x, y - .1, .7), "steel", seg=6, mirror=True)
    m.machine_gun((1.4, .95, z - .1), .8); m.mark("muzzle", (2.6, .95, z + .1)); rotor(m, .2, 0, z + 1.75, 5.2, 4, .36)


# ---------------------------------------------------------------- drones
def propeller(m, x, z, r=.6):
    with m.part("propeller", (x, 0, z)): m.cyl(.08, .2, (x, 0, z), "gun", "x", seg=8); m.box((.04, r * 2, .12), (x - .05, 0, z), "dark", bevel=0); m.box((.04, .12, r * 2), (x - .05, 0, z), "dark", bevel=0)


@model("drone_albatross")
def albatross(m, n):
    """Long-winged reconnaissance drone."""
    z = .8
    m.loft([(2.5, .1, .1, z + .08), (2.1, .32, .34, z + .12), (1.2, .34, .36, z + .12), (-.6, .26, .26, z + .04), (-2.4, .14, .14, z)], "camo", square=2.2); m.wing((.5, -.35, .2, z + .1), (-.1, -.45, 4.3, z + .24), "camo", .12); m.wing((.1, -.32, 3.2, z + .24), (0, -.4, 3.8, z + .26), "team", .06)
    for s in (-1, 1): m.prism([(-1.9, 0), (-2.4, .95), (-2.8, .95), (-2.6, 0)], .05, (0, s * .1, z + .05), "camo2", bevel=0, rot=(-s * 40, 0, 0))
    m.ball(.2, (1.9, 0, z - .24), "glass", seg=10); m.cyl(.18, .5, (-2.3, 0, z + .24), "gun", "x", seg=10); gear(m, 1.6, -.3, .55, z, .13)


@model("drone_kite")
def kite(m, n):
    """Armed propeller drone."""
    z = .75
    m.loft([(2.2, .08, .08, z), (1.8, .28, .3, z + .05), (.8, .3, .32, z + .06), (-1.2, .24, .24, z + .04), (-2.1, .16, .16, z + .02)], "camo", square=2.3); m.wing((.4, -.4, .2, z + .1), (.1, -.35, 3.5, z + .16), "camo", .12); m.wing((.3, -.35, 2.4, z + .15), (.2, -.34, 2.9, z + .17), "team", .07)
    m.cyl(.045, 1.9, (-1.4, .8, z + .06), "camo2", "x", seg=8, mirror=True); m.prism([(-2.0, 0), (-2.35, .8), (-2.7, .8), (-2.6, 0)], .05, (0, .8, z + .05), "camo", bevel=0, mirror=True); m.box((.4, 1.6, .05), (-2.5, 0, z + .82), "camo2", bevel=0); m.ball(.17, (1.6, 0, z - .25), "glass", seg=10)
    m.cyl(.06, 1.0, (.1, 1.3, z - .12), "tarp", "x", seg=7, mirror=True); m.cyl(.06, 1.0, (.1, 1.75, z - .1), "tarp", "x", seg=7, mirror=True); m.mark("muzzle", (.8, 1.4, z - .1)); propeller(m, -2.2, z + .02, .55); gear(m, 1.3, -.3, .6, z, .13)


@model("drone_condor")
def condor(m, n):
    """Heavy strike drone."""
    z = .95
    m.loft([(3.3, .12, .12, z + .1), (2.8, .42, .46, z + .16), (1.6, .42, .48, z + .14), (-.8, .34, .36, z + .06), (-3.0, .2, .2, z)], "camo", square=2.3); m.wing((.7, -.5, .25, z + .12), (.1, -.45, 5.0, z + .26), "camo", .17); m.wing((.3, -.42, 3.6, z + .26), (.2, -.42, 4.3, z + .28), "team", .09)
    for s in (-1, 1): m.prism([(-2.3, 0), (-2.9, 1.2), (-3.4, 1.2), (-3.2, 0)], .07, (0, s * .12, z + .05), "camo2", bevel=0, rot=(-s * 38, 0, 0))
    m.ball(.26, (2.5, 0, z - .28), "glass", seg=10)
    for y in (1.2, 1.75, 2.4): m.cyl(.09, 1.4, (.1, y, z - .16), "tarp", "x", seg=7, mirror=True); m.cyl(.09, .24, (.92, y, z - .16), "yellow", "x", r2=.02, seg=7, mirror=True)
    m.mark("muzzle", (1.0, 1.7, z - .16)); propeller(m, -3.15, z, .75); gear(m, 2.0, -.4, .75, z, .17)


@model("drone_swarm")
def thornbug(m, n):
    """Cheap one-way drone."""
    z = .22
    m.plan([(.95, 0), (.7, .12), (-.55, .95), (-.75, .95), (-.6, .15), (-.75, 0)], .1, (0, 0, z), "camo", bevel=0, top=.9, mirror=True); m.cyl(.12, 1.4, (.1, 0, z + .08), "camo2", "x", seg=8); m.cyl(.12, .3, (.95, 0, z + .08), "warhead", "x", r2=.02, seg=8); m.box((.2, .04, .3), (-.65, .9, z + .15), "team", bevel=0, mirror=True); m.box((.05, .5, .06), (-.75, 0, z + .08), "dark", bevel=0)
