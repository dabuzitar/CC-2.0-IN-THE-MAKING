"""
Soldiers, drawn a little larger than life so they stay readable from above.
Parts: body, leg_l, leg_r (swing while walking) and gun (arms with the weapon, follow the aim).
Every file holds one soldier; the game shows teams of one to three (see UnitRenderer).
"""
import math
from kit import model

HIP, SHOULDER, HEAD = .92, 1.44, 1.68


def body(m, cloth="camo", vest="camo2", helmet="camo2", pack=True, face=True, legs="camo"):
    m.box((.24, .36, .2), (0, 0, HIP + .02), legs, bevel=.05)
    m.loft([(HIP + .05, .13, .19, 0), (HIP + .28, .15, .21, 0), (SHOULDER - .04, .15, .25, 0), (SHOULDER + .07, .08, .12, 0)], cloth, axis="z", seg=10, square=3)
    m.box((.32, .44, .36), (.01, 0, HIP + .33), vest, bevel=.06); m.box((.1, .34, .13), (.18, 0, HIP + .2), vest, bevel=.03)
    for s in (-1, 1): m.box((.12, .11, .16), (.17, s * .13, HIP + .22), vest, bevel=.03)
    m.cyl(.06, .12, (0, 0, SHOULDER + .1), "skin", seg=8); m.ball(.125, (.01, 0, HEAD), "skin", scale=(1, .88, 1.1), seg=10)
    m.ball(.165, (-.005, 0, HEAD + .035), helmet, scale=(1.1, .98, .95), seg=12, half=True); m.box((.09, .22, .025), (.15, 0, HEAD + .05), helmet, bevel=.01)
    m.box((.05, .2, .06), (.125, 0, HEAD + .015), "dark", bevel=.02)
    m.box((.07, .05, .2), (-.02, .245, SHOULDER - .1), "team", bevel=.01, mirror=True); m.box((.16, .16, .03), (-.02, .0, HEAD + .185), "team", bevel=.01)
    if pack: m.box((.2, .32, .38), (-.24, 0, HIP + .36), vest, bevel=.06); m.cyl(.07, .34, (-.24, 0, HIP + .6), "tarp", "y", seg=8)
    for side, s in (("leg_l", 1), ("leg_r", -1)):
        with m.part(side, (0, s * .1, HIP)):
            m.loft([(HIP + .02, .1, .095, 0), (HIP * .55, .075, .075, .01), (.16, .062, .06, -.01)], legs, axis="z", seg=8, loc=(0, s * .1, 0), square=2.4); m.box((.1, .13, .13), (.05, s * .1, HIP * .53), "dark", bevel=.03); m.box((.3, .12, .13), (.04, s * .1, .065), "boot", bevel=.03); m.box((.13, .12, .16), (-.03, s * .1, .16), "boot", bevel=.02)


def arm(m, a, b, color, r=.055):
    """Limb between two points."""
    from mathutils import Vector
    a, b = Vector(a), Vector(b); d = b - a
    yaw = math.degrees(math.atan2(d.y, d.x)); pitch = math.degrees(math.atan2(-d.z, math.hypot(d.x, d.y)))
    m.cyl(r, d.length, (a + b) / 2, color, "x", seg=8, rot=(0, pitch, yaw))


def arms(m, right, left, sleeve="camo", glove="dark"):
    """Two bent arms that end at the given grip points."""
    for shoulder, hand, s in (((0, -.24, SHOULDER - .06), right, -1), ((0, .24, SHOULDER - .06), left, 1)):
        elbow = ((shoulder[0] + hand[0]) / 2 - .03, (shoulder[1] + hand[1]) / 2 + s * .09, (shoulder[2] + hand[2]) / 2 - .13)
        arm(m, shoulder, elbow, sleeve, .062); arm(m, elbow, hand, sleeve, .05); m.ball(.055, hand, glove, seg=7)


def rifle(m, length=.95, scope=False, silencer=False, big=False):
    y, z = -.1, SHOULDER - .12
    m.box((.3, .05, .1), (.22, y, z), "gun", bevel=.01); m.box((.26, .045, .09), (-.02, y, z - .02), "gun", bevel=.01); m.cyl(.018 if not big else .028, length * .62, (.36 + length * .25, y, z + .01), "gun", "x", seg=6); m.box((.24, .05, .07), (.46, y, z), "dark", bevel=.01); m.box((.05, .035, .16), (.24, y, z - .12), "dark", bevel=.01, rot=(0, 14, 0)); m.box((.05, .035, .1), (.1, y, z - .09), "dark", bevel=.01)
    if scope: m.cyl(.026, .2, (.22, y, z + .09), "dark", "x", seg=7)
    if silencer: m.cyl(.03, .24, (.42 + length * .56, y, z + .01), "dark", "x", seg=7)
    if big: m.box((.16, .16, .14), (.2, y + .1, z - .08), "camo2", bevel=.02)
    m.mark("muzzle", (.5 + length * .56, y, z + .01)); arms(m, (.1, y - .01, z - .08), (.46, y + .03, z - .05))


def tube(m, length, r, color="tarp", sight=True, nose="warhead"):
    y, z = -.2, SHOULDER + .14
    m.cyl(r, length, (.12, y, z), color, "x", seg=12); m.cyl(r * 1.25, .1, (.12 - length / 2, y, z), "dark", "x", seg=12); m.cyl(r * 1.16, .08, (.12 + length / 2, y, z), "dark", "x", seg=12)
    if nose: m.cyl(r * .85, .2, (.2 + length / 2, y, z), nose, "x", r2=.02, seg=10)
    if sight: m.box((.18, .1, .16), (.16, y + r + .06, z + .03), "gun", bevel=.02)
    m.box((.04, .04, .14), (.24, y, z - r - .05), "dark", bevel=0); m.mark("muzzle", (.3 + length / 2, y, z)); arms(m, (.22, y, z - r - .1), (.42, y + .06, z - r - .03))


def gun_part(m): return m.part("gun", (0, 0, SHOULDER - .06))


@model("inf_rifle")
def rifleman(m, n):
    body(m)
    with gun_part(m): rifle(m)


@model("inf_guard")
def guard(m, n):
    body(m, vest="camo3"); m.box((.34, .5, .08), (.01, 0, SHOULDER - .02), "camo3", bevel=.03); m.cyl(.035, .1, (.12, .07, HEAD + .14), "green_lamp", "x", seg=8)
    with gun_part(m): rifle(m, 1.0, scope=True, big=True)


@model("inf_militia")
def militia(m, n):
    body(m, cloth="tarp", vest="wood", helmet="tarp", pack=False, legs="grey"); m.loft([(HEAD - .16, .15, .17, 0), (HEAD - .06, .16, .17, 0)], "team", axis="z", seg=10)
    with gun_part(m): rifle(m, .9)


@model("inf_rocket")
def rocketeer(m, n):
    body(m); [m.cyl(.045, .6, (-.36, s * .09, HIP + .42), "tarp", seg=8) for s in (-1, 1)]
    with gun_part(m): tube(m, 1.25, .062)


@model("inf_guided")
def guided(m, n):
    body(m, vest="camo3")
    with gun_part(m): tube(m, 1.15, .1, "camo2", nose=None); m.box((.24, .2, .24), (.1, -.02, SHOULDER + .14), "gun", bevel=.03); m.box((.03, .12, .12), (.23, -.02, SHOULDER + .16), "glass", bevel=0)


@model("inf_aa")
def air_watch(m, n):
    body(m); m.box((.05, .3, .05), (-.36, 0, HIP + .85), "steel", bevel=0); m.antenna((-.34, .12, HIP + .5), .7)
    with gun_part(m): tube(m, 1.5, .055, "camo2", nose="missile"); m.box((.03, .24, .18), (.7, -.2, SHOULDER + .28), "steel", bevel=0)


@model("inf_commando")
def commando(m, n):
    body(m, cloth="dark", vest="gun", helmet="dark", pack=False, legs="dark"); m.box((.07, .07, .05), (.17, .04, HEAD + .1), "gun", bevel=.01); m.box((.07, .07, .05), (.17, -.04, HEAD + .1), "gun", bevel=.01); m.box((.02, .05, .035), (.21, .04, HEAD + .1), "green_lamp", bevel=0, mirror=True)
    with gun_part(m): rifle(m, 1.0, scope=True, silencer=True)


@model("inf_marine")
def marine(m, n):
    body(m, cloth="camo3", vest="navy2", helmet="navy"); m.cyl(.09, .42, (-.33, 0, HIP + .4), "yellow", seg=10)
    with gun_part(m): rifle(m, 1.1, big=True)


@model("inf_engineer")
def engineer(m, n):
    body(m, cloth="camo", vest="hazard", helmet="yellow", pack=True); m.box((.33, .45, .04), (.01, 0, HIP + .36), "line", bevel=0)
    with gun_part(m):
        y, z = -.24, SHOULDER - .36; m.box((.42, .14, .26), (.1, y, z - .2), "steel", bevel=.03); m.box((.16, .04, .04), (.1, y, z - .03), "dark", bevel=0); arm(m, (0, -.24, SHOULDER - .06), (.04, -.3, SHOULDER - .32), "camo", .062); arm(m, (.04, -.3, SHOULDER - .32), (.1, y, z), "camo", .05); arm(m, (0, .24, SHOULDER - .06), (.05, .32, SHOULDER - .34), "camo", .062); arm(m, (.05, .32, SHOULDER - .34), (.26, .2, SHOULDER - .32), "camo", .05); m.box((.05, .3, .22), (.34, .14, SHOULDER - .3), "dark", bevel=.02); m.box((.02, .24, .16), (.31, .14, SHOULDER - .3), "screen", bevel=0); m.mark("muzzle", (.4, 0, SHOULDER - .3))


@model("civilian_a", "civilian_b", "civilian_c", "civilian_d")
def civilian(m, n):
    from kit import paint
    import random
    rnd = random.Random(n); k = "abcd".index(n[-1])
    shirts = [(.62, .16, .14), (.16, .30, .55), (.82, .78, .66), (.20, .42, .30)]; trousers = [(.14, .16, .22), (.32, .28, .22), (.10, .10, .11), (.38, .34, .30)]; hair = [(.06, .05, .04), (.25, .15, .08), (.45, .33, .18), (.08, .07, .07)]
    paint("shirt", *shirts[k]); paint("trouser", *trousers[k]); paint("hair", *hair[k])
    m.box((.2, .3, .16), (0, 0, HIP), "trouser", bevel=.05); m.loft([(HIP, .11, .16, 0), (HIP + .3, .12, .17, 0), (SHOULDER - .03, .12, .21, 0), (SHOULDER + .06, .06, .1, 0)], "shirt", axis="z", seg=9, square=2.8); m.cyl(.05, .12, (0, 0, SHOULDER + .08), "skin", seg=7); m.ball(.12, (.01, 0, HEAD), "skin", scale=(1, .88, 1.12), seg=9); m.ball(.135, (-.02, 0, HEAD + .03), "hair", scale=(1, .95, 1), seg=9, half=True)
    if k in (1, 3): m.box((.12, .26, .34), (-.17, 0, HIP + .3), "hazard" if k == 1 else "navy2", bevel=.05)
    for s in (-1, 1): arm(m, (0, s * .21, SHOULDER - .05), (.02, s * .25, HIP + .22), "shirt", .05); arm(m, (.02, s * .25, HIP + .22), (.1, s * .23, HIP - .02), "skin", .04)
    for side, s in (("leg_l", 1), ("leg_r", -1)):
        with m.part(side, (0, s * .08, HIP)): m.loft([(HIP, .085, .08, 0), (.45, .065, .065, 0), (.1, .055, .055, 0)], "trouser", axis="z", seg=7, loc=(0, s * .08, 0)); m.box((.24, .1, .1), (.04, s * .08, .05), "boot", bevel=.03)


@model("car_a", "car_b", "car_c", "car_d", "car_bus")
def cars(m, n):
    from kit import paint
    colors = {"car_a": (.55, .08, .07), "car_b": (.75, .77, .78), "car_c": (.10, .22, .42), "car_d": (.78, .58, .12), "car_bus": (.82, .80, .74)}
    paint("body", *colors[n], 0, .35, .28)
    if n == "car_bus":
        L, W, H = 9.0, 2.4, 2.7; m.box((L, W, H - .5), (0, 0, .5 + (H - .5) / 2), "body", bevel=.16); m.box((L * .92, W + .03, .75), (0, 0, 1.95), "glass", bevel=0); m.box((.04, W * .86, 1.1), (L / 2, 0, 1.75), "glass", bevel=0); m.box((L * .96, W + .04, .22), (0, 0, 1.15), "copper", bevel=0)
        for x in (3.0, -2.6): m.wheel(.45, .3, (x, W / 2 - .14, .45))
        m.lamps(L / 2, .85, .85, .1); m.box((.05, .3, .14), (-L / 2, .85, .9), "red_lamp", bevel=0, mirror=True); return
    van = n == "car_d"; L, W = 4.2, 1.8
    m.prism([(-L / 2, .35), (L / 2, .35), (L / 2 + .02, .7), (L / 2 - .15, .85), (L / 2 - 1.15, .95), (-L / 2 + .1, .98), (-L / 2, .8)], W, (0, 0, 0), "body", bevel=.08)
    m.prism([(L / 2 - 1.2, .9), (L / 2 - 1.85, 1.42), (-L / 2 + (.25 if van else .95), 1.46), (-L / 2 + (.12 if van else .3), .95)], W * .88, (0, 0, 0), "glass", bevel=.05, taper=.84); m.box((L * (.52 if van else .3), W * .7, .05), (-.15 - (.35 if van else 0), 0, 1.46), "body", bevel=.02)
    for x in (1.3, -1.3): m.wheel(.32, .22, (x, W / 2 - .08, .32))
    m.lamps(L / 2 - .02, .62, .68, .09); m.box((.05, .3, .12), (-L / 2, .62, .75), "red_lamp", bevel=0, mirror=True)
