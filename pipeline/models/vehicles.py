"""Ground vehicles. Original designs, assembled from the parts in kit.py."""
import math
from kit import model

# ---------------------------------------------------------------- shared pieces
def tracked_hull(m, L, W, h=1.05, deck=1.45, nose=1.5, wheels=6, tw=.62, skirt=.62, skirt_color="camo2", color="camo", stripe=True):
    """Lower and upper hull with sloped front. Returns deck height."""
    m.tracks(L * .97, h, tw, W / 2 - tw / 2, wheels=wheels, skirt=skirt, skirt_color=skirt_color)
    m.prism([(-L/2+.25, .42), (L/2-1.1, .42), (L/2-.12, .98), (L/2-.5, 1.12), (-L/2+.05, 1.12)], W - tw * 2 - .08, (0, 0, 0), "camo2")
    m.prism([(-L/2, h-.02), (L/2-.32, h-.02), (L/2-.22, h+.08), (L/2-nose, deck), (-L/2+.12, deck)], W * .985, (0, 0, 0), color, taper=.94)
    m.lamps(L/2-.36, W * .36, h + .1); m.box((.35, .5, .14), (L/2-.5, W * .36, h + .22), "camo2", mirror=True, rot=(0, 18, 0))
    m.box((1.5, W * .52, .07), (-L/2+1.05, 0, deck + .02), "dark", bevel=.01); m.grille((1.3, W * .5, .06), (-L/2+1.05, 0, deck + .05), n=8)
    m.cyl(.14, .5, (-L/2-.02, W * .3, deck-.25), "gun", "x", seg=10, mirror=True)
    m.box((.1, .3, .2), (-L/2, W * .42, h + .12), "red_lamp", bevel=.02, mirror=True)
    for s in (-1, 1): m.cyl(.09, .26, (L/2-.62, s * .7, .74), "steel", "y", seg=8)
    m.box((L * .3, .12, .1), (L * .02, W * .43, deck + .04), "dark", bevel=.02, mirror=True)
    if stripe: m.box((.5, W * .9, .03), (L/2 - nose - .32, 0, deck + .012), "team", bevel=0)
    return deck

def chassis(m, L, W, axles, r=.62, deck=1.25, tw=.46, frame="dark", guards=True):
    """Truck frame with wheels at the given x positions."""
    m.box((L * .98, W * .42, .3), (0, 0, deck - .28), frame, bevel=.03)
    for x in axles:
        m.wheel(r, tw, (x, W / 2 - tw / 2, r)); m.cyl(.1, W - tw, (x, 0, r), "dark", "y", seg=8)
        if guards: m.prism([(-r*1.25, 0), (-r*.95, .3), (r*.95, .3), (r*1.25, 0), (r*1.1, 0), (r*.85, .2), (-r*.85, .2), (-r*1.1, 0)], tw * 1.15, (x, W / 2 - tw / 2, r * 1.78), "camo2", bevel=0, mirror=True)
    m.box((1.0, .36, .5), ((axles[0] + axles[1]) / 2, W / 2 - .3, deck - .45), "camo2", bevel=.06, mirror=True)

def cab(m, x, W, H=1.75, D=1.9, base=1.15, armoured=False, color="camo"):
    """Driver's cab whose front is at x."""
    if armoured:
        m.prism([(-D, 0), (-.1, 0), (.12, .55), (-.45, H * .62), (-.8, H), (-D, H)], W, (x, 0, base), color, taper=.86)
        m.prism([(-.42, H*.66), (-.72, H*.93), (-.76, H*.93), (-.46, H*.66)], W * .74, (x + .05, 0, base + .02), "glass", bevel=0)
        m.box((.7, .04, .36), (x - 1.05, W * .455, base + H * .7), "glass", bevel=0, mirror=True, rot=(4, 0, 0))
    else:
        m.prism([(-D, 0), (0, 0), (.02, H * .5), (-.22, H * .94), (-.4, H), (-D, H)], W * .97, (x, 0, base), color, taper=.95, bevel=.08)
        m.prism([(.03, H*.52), (-.17, H*.9), (-.2, H*.9), (0, H*.52)], W * .8, (x + .02, 0, base), "glass", bevel=0)
        m.box((D * .4, .04, H * .34), (x - D * .42, W * .478, base + H * .7), "glass", bevel=0, mirror=True)
    m.box((.14, W * .62, .42), (x + .03, 0, base + .36), "dark", bevel=.02)
    for i in range(5): m.box((.05, W * .6, .035), (x + .11, 0, base + .2 + i * .08), "steel", bevel=0)
    m.box((.3, W * 1.0, .32), (x + .1, 0, base - .16), "gun", bevel=.05); m.lamps(x + .22, W * .36, base - .02, .1)
    m.box((.1, .16, .34), (x - .35, W * .56, base + H * .72), "dark", bevel=.02, mirror=True)
    m.box((D * .5, W * .5, .04), (x - D * .55, 0, base + H + .02), "team", bevel=0)
    m.cyl(.05, H + .5, (x - D - .08, W * .4, base + H * .5 + .2), "gun", seg=8)

def rack(m, L, W, z, h=.45, color="camo2"):
    m.box((L, W, .12), (0, 0, z), color); m.box((L, .08, h), (0, W / 2, z + h / 2), color, bevel=.02, mirror=True); m.box((.08, W, h), (-L / 2, 0, z + h / 2), color, bevel=.02)

def roof_kit(m, x, y, z, mg=True):
    m.hatch((x, y, z)); m.hatch((x + .05, -y, z)); m.box((.26, .3, .3), (x + .75, y * .9, z + .14), "gun", bevel=.03); m.box((.04, .2, .16), (x + .89, y * .9, z + .16), "glass", bevel=0)
    if mg: m.machine_gun((x - .1, -y, z + .08))

# ---------------------------------------------------------------- battle tanks
@model("tank_citadel")
def citadel(m, n, L=7.7, W=3.75, heavy=False):
    d = tracked_hull(m, L, W, wheels=7, skirt=.72)
    with m.part("turret", (.1, 0, d)):
        m.cyl(1.35, .14, (.1, 0, d + .05), "camo2", seg=20)
        m.plan([(2.15,.45),(1.25,1.55),(-1.6,1.52),(-2.1,1.2),(-2.1,-1.2),(-1.6,-1.52),(1.25,-1.55),(2.15,-.45)], .78, (.1, 0, d + .1), "camo", bevel=.06, top=.88)
        m.box((1.5, .12, .56), (1.75, 1.02, d + .46), "camo3", rot=(0, 0, -39), bevel=.03, mirror=True)      # cheek armour
        m.box((1.7, .1, .5), (-.55, 1.52, d + .46), "camo2", bevel=.02, mirror=True, rot=(9, 0, 0))
        m.box((.95, 1.1, .04), (-1.15, 0, d + .885), "team", bevel=0)
        m.box((.7, 2.3, .5), (-2.35, 0, d + .48), "camo2", bevel=.04); m.box((.5, 2.1, .3), (-2.35, 0, d + .85), "tarp", bevel=.1)
        roof_kit(m, -.35, .62, d + .92); m.smoke_tubes((-.2, 1.55, d + .7)); m.antenna((-1.75, 1.0, d + .85)); m.antenna((-1.75, -1.0, d + .85), 1.3)
        with m.part("gun", (1.8, 0, d + .5)):
            m.box((.6, .95, .56), (2.05, 0, d + .5), "camo2", bevel=.08); m.barrel(4.1, .12, (2.2, 0, d + .52))

@model("tank_granit")
def granit(m, n):
    L, W = 7.2, 3.6; d = tracked_hull(m, L, W, h=1.0, deck=1.3, nose=1.9, wheels=6, skirt=.55, skirt_color="camo2")
    for i in range(3):
        for k in range(5): m.box((.36, .46, .13), (L/2 - .72 - i * .42, (k - 2) * .52, 1.08 + i * .12), "camo3", rot=(0, 14, 0), bevel=.03)
    for s in (-1, 1): m.cyl(.32, 1.1, (-L/2 - .2, s * .85, 1.32), "camo2", "y", seg=14, bevel=.04)
    with m.part("turret", (.2, 0, d)):
        m.ball(1.55, (.15, 0, d + .02), "camo", scale=(1.12, 1, .56), seg=20, half=True)
        for s in (-1, 1):
            for i in range(4):
                a = math.radians(18 + i * 21) * s
                m.box((.5, .5, .42), (.2 + math.cos(a) * 1.62, math.sin(a) * 1.5, d + .38), "camo3", rot=(0, 24, math.degrees(a)), bevel=.05)
        m.box((.9, 1.4, .05), (-.75, 0, d + .8), "team", bevel=.01, rot=(0, -10, 0)); m.box((.6, 1.9, .5), (-1.55, 0, d + .36), "camo2", bevel=.06)
        m.cyl(.3, .24, (-.05, .55, d + .92), "camo2", seg=14, bevel=.04); m.machine_gun((-.05, .55, d + 1.05)); m.hatch((-.05, -.6, d + .82))
        m.smoke_tubes((.35, 1.35, d + .6), 5); m.box((.35, .4, .36), (1.0, -.62, d + .72), "gun", bevel=.04); m.box((.03, .26, .2), (1.19, -.62, d + .74), "red_lamp", bevel=0); m.antenna((-1.2, .7, d + .7), 1.8)
        with m.part("gun", (1.5, 0, d + .42)):
            m.box((.5, .6, .46), (1.75, 0, d + .42), "camo2", bevel=.1); m.barrel(4.3, .115, (1.9, 0, d + .44))

@model("tank_ironwood")
def ironwood(m, n):
    L, W = 7.2, 3.5; d = tracked_hull(m, L, W, h=1.0, deck=1.38, nose=1.7, wheels=6, skirt=.6)
    m.prism([(0,0),(1.4,-.42),(1.4,-.3),(.02,.13)], W * .7, (L/2-1.72, 0, d + .02), "camo3", bevel=.02)
    with m.part("turret", (0, 0, d)):
        m.cyl(1.25, .14, (0, 0, d + .05), "camo2", seg=20)
        m.plan([(1.9,.28),(1.35,1.2),(.6,1.42),(-1.35,1.3),(-1.75,.85),(-1.75,-.85),(-1.35,-1.3),(.6,-1.42),(1.35,-1.2),(1.9,-.28)], .74, (0, 0, d + .1), "camo", bevel=.05, top=.84)
        m.plan([(2.35,.2),(1.5,1.32),(.85,1.45),(.95,.3)], .5, (0, 0, d + .16), "camo3", bevel=.03, mirror=True, top=.98)
        m.box((.8, 1.5, .04), (-.95, 0, d + .855), "team", bevel=0); m.box((.55, 2.1, .4), (-2.0, 0, d + .45), "camo2", bevel=.05)
        for i in range(5): m.box((.05, 2.0, .05), (-2.3, 0, d + .3 + i * .1), "steel", bevel=0)
        roof_kit(m, -.3, .55, d + .87); m.smoke_tubes((-.6, 1.36, d + .7), 5); m.antenna((-1.5, .8, d + .8))
        with m.part("gun", (1.7, 0, d + .45)): m.box((.5, .7, .5), (1.85, 0, d + .46), "camo2", bevel=.08); m.barrel(3.95, .118, (2.0, 0, d + .47))

@model("tank_civet")
def civet(m, n):
    L, W = 6.3, 3.1; d = tracked_hull(m, L, W, h=.92, deck=1.32, nose=1.9, wheels=5, tw=.52, skirt=.35)
    with m.part("turret", (-.45, 0, d)):
        m.plan([(1.5,.5),(.8,1.15),(-1.1,1.15),(-1.5,.7),(-1.5,-.7),(-1.1,-1.15),(.8,-1.15),(1.5,-.5)], .68, (-.45, 0, d + .06), "camo", bevel=.05, top=.8)
        m.box((.8, 1.0, .04), (-1.0, 0, d + .76), "team", bevel=0); m.crate((.5, 1.6, .36), (-2.1, 0, d + .4)); m.hatch((-.5, .45, d + .76)); m.machine_gun((-.4, -.45, d + .78)); m.smoke_tubes((-.3, 1.1, d + .55), 3); m.antenna((-1.5, .6, d + .7), 1.4)
        with m.part("gun", (.8, 0, d + .4)): m.box((.45, .55, .42), (1.0, 0, d + .42), "camo2", bevel=.06); m.barrel(3.4, .095, (1.15, 0, d + .42), brake=True)

@model("tank_oldguard")
def oldguard(m, n):
    L, W = 6.9, 3.4; d = tracked_hull(m, L, W, h=.98, deck=1.28, nose=1.5, wheels=5, skirt=None)
    m.box((2.2, .55, .12), (-1.2, W * .4, d + .04), "camo2", bevel=.02, mirror=True)
    for s in (-1, 1): m.cyl(.3, 1.0, (-L/2 - .15, s * .75, 1.25), "rust", "y", seg=12, bevel=.04)
    m.crate((.9, .5, .34), (.7, W * .4, d + .2)); m.cyl(.13, 2.4, (-.4, -W * .42, d + .16), "wood", "x", seg=8)
    with m.part("turret", (.25, 0, d)):
        m.ball(1.42, (.2, 0, d), "camo", scale=(1.15, 1, .66), seg=18, half=True); m.box((.7, 1.2, .05), (-.7, 0, d + .82), "team", rot=(0, -18, 0), bevel=.01)
        m.cyl(.34, .3, (-.1, .48, d + .95), "camo2", seg=12, bevel=.05); m.machine_gun((-.1, .48, d + 1.1)); m.hatch((-.05, -.55, d + .86)); m.cyl(.2, .2, (1.05, .55, d + .85), "dark", "x", seg=10)
        with m.part("gun", (1.35, 0, d + .42)): m.ball(.42, (1.45, 0, d + .42), "camo2", seg=12); m.barrel(3.7, .105, (1.6, 0, d + .44), sleeve=False); m.cyl(.17, .5, (4.4, 0, d + .44), "camo2", "x", seg=12)

@model("heavy_rampart")
def rampart(m, n):
    L, W = 8.6, 4.2; d = tracked_hull(m, L, W, h=1.15, deck=1.62, nose=1.7, wheels=7, tw=.72, skirt=.85)
    m.box((L * .72, .2, .6), (-.1, W / 2 + .12, 1.0), "camo3", bevel=.05, mirror=True); m.box((.8, W * .95, .1), (L/2 - 2.2, 0, d + .03), "camo3", bevel=.03)
    with m.part("turret", (-.1, 0, d)):
        m.cyl(1.6, .16, (0, 0, d + .06), "camo2", seg=24)
        m.plan([(2.6,.5),(1.7,1.72),(-1.9,1.75),(-2.7,1.35),(-2.7,-1.35),(-1.9,-1.75),(1.7,-1.72),(2.6,-.5)], .95, (-.1, 0, d + .12), "camo", bevel=.07, top=.88)
        m.box((1.9, .16, .7), (1.95, 1.22, d + .56), "camo3", rot=(0, 0, -42), bevel=.05, mirror=True); m.box((2.5, .14, .6), (-.9, 1.72, d + .56), "camo2", rot=(8, 0, 0), bevel=.04, mirror=True)
        m.box((1.3, 1.5, .05), (-1.5, 0, d + 1.085), "team", bevel=0); m.box((.8, 2.6, .55), (-3.0, 0, d + .6), "camo2", bevel=.05); m.box((.6, 2.4, .35), (-3.0, 0, d + 1.0), "tarp", bevel=.12)
        roof_kit(m, -.3, .7, d + 1.1)
        for s in (-1, 1):  # close-in missile defence
            m.box((.55, .4, .4), (.75, s * 1.35, d + 1.18), "gun", bevel=.05); m.cyl(.1, .5, (1.1, s * 1.35 + .09, d + 1.22), "dark", "x", seg=8); m.cyl(.1, .5, (1.1, s * 1.35 - .09, d + 1.22), "dark", "x", seg=8)
        m.antenna((-2.4, 1.2, d + 1.0), 2.0); m.antenna((-2.4, -1.2, d + 1.0), 2.0); m.smoke_tubes((-1.7, 1.75, d + .85), 5)
        with m.part("gun", (2.2, 0, d + .6)): m.box((.8, 1.05, .66), (2.4, 0, d + .6), "camo2", bevel=.1); m.barrel(5.0, .145, (2.7, 0, d + .62), brake=True)

@model("heavy_monolith")
def monolith(m, n):
    L, W = 8.7, 4.4; d = tracked_hull(m, L, W, h=1.2, deck=1.6, nose=1.4, wheels=7, tw=.78, skirt=.7)
    for i in range(2):
        for k in range(6): m.box((.42, .56, .16), (L/2 - .62 - i * .5, (k - 2.5) * .62, 1.24 + i * .17), "camo3", rot=(0, 18, 0), bevel=.03)
    with m.part("turret", (-.35, 0, d)):
        m.cyl(1.7, .18, (-.35, 0, d + .06), "camo2", seg=24)
        m.plan([(1.9,1.0),(1.4,1.8),(-1.9,1.8),(-2.3,1.4),(-2.3,-1.4),(-1.9,-1.8),(1.4,-1.8),(1.9,-1.0)], 1.35, (-.35, 0, d + .12), "camo", bevel=.09, top=.86)
        for s in (-1, 1):
            for i in range(4): m.box((.62, .16, .8), (-1.6 + i * .78, s * 1.78, d + .72), "camo3", rot=(s * 8, 0, 0), bevel=.05)
        m.box((1.5, 1.7, .05), (-1.4, 0, d + 1.49), "team", bevel=0); m.cyl(.42, .3, (.3, .75, d + 1.55), "camo2", seg=14, bevel=.05); m.machine_gun((.3, .75, d + 1.7), 1.2); m.hatch((-.2, -.8, d + 1.48), .34)
        m.box((.7, 2.8, .7), (-2.85, 0, d + .7), "camo2", bevel=.06); m.antenna((-2.1, 1.3, d + 1.4), 2.2); m.smoke_tubes((.6, 1.8, d + 1.2), 6)
        with m.part("gun", (1.4, 0, d + .72)): m.box((.8, 1.3, .95), (1.7, 0, d + .72), "camo2", bevel=.14); m.cyl(.26, 2.7, (3.1, 0, d + .74), "camo2", "x", seg=16); m.cyl(.34, .8, (4.2, 0, d + .74), "gun", "x", seg=16, bevel=.04); m.cyl(.2, .1, (4.62, 0, d + .74), "dark", "x", seg=14); m.mark("muzzle", (4.75, 0, d + .74))

@model("heavy_basalt")
def basalt(m, n):
    L, W = 8.3, 4.1; d = tracked_hull(m, L, W, h=1.12, deck=1.55, nose=1.9, wheels=6, tw=.7, skirt=.78)
    m.prism([(0,0),(1.6,-.42),(1.6,-.24),(.05,.18)], W * .74, (L/2-1.95, 0, d + .02), "camo3", bevel=.03)
    with m.part("turret", (-.1, 0, d)):
        m.cyl(1.5, .16, (-.1, 0, d + .06), "camo2", seg=24)
        m.plan([(2.3,.2),(1.7,1.35),(.8,1.7),(-1.6,1.62),(-2.2,1.1),(-2.2,-1.1),(-1.6,-1.62),(.8,-1.7),(1.7,-1.35),(2.3,-.2)], .92, (-.1, 0, d + .12), "camo", bevel=.06, top=.85)
        m.plan([(2.9,.25),(1.8,1.5),(1.0,1.75),(1.1,.35)], .62, (-.1, 0, d + .2), "camo3", bevel=.04, mirror=True, top=.98)
        m.box((1.2, 1.4, .05), (-1.35, 0, d + 1.05), "team", bevel=0); m.box((.6, 2.5, .5), (-2.55, 0, d + .55), "camo2", bevel=.05); roof_kit(m, -.3, .65, d + 1.07); m.smoke_tubes((-1.0, 1.68, d + .85), 6); m.antenna((-1.9, 1.0, d + .95), 1.9)
        m.box((.5, .5, .5), (.95, -.85, d + 1.2), "gun", bevel=.06); m.box((.04, .34, .26), (1.21, -.85, d + 1.24), "red_lamp", bevel=0)
        with m.part("gun", (2.0, 0, d + .56)): m.box((.7, 1.0, .62), (2.2, 0, d + .56), "camo2", bevel=.1); m.barrel(4.5, .135, (2.5, 0, d + .58), brake=True)

# ---------------------------------------------------------------- carriers and scouts
def small_turret(m, x, z, gun_len=2.2, missiles=0, size=1.0, r=.05):
    with m.part("turret", (x, 0, z)):
        m.cyl(.75 * size, .1, (x, 0, z + .04), "camo2", seg=16); s = size
        m.plan([(1.05*s,.35*s),(.6*s,.78*s),(-.8*s,.78*s),(-1.05*s,.5*s),(-1.05*s,-.5*s),(-.8*s,-.78*s),(.6*s,-.78*s),(1.05*s,-.35*s)], .56 * s, (x, 0, z + .08), "camo", bevel=.04, top=.78)
        m.box((.62 * s, .7 * s, .03), (x - .35 * s, 0, z + .08 + .56 * s + .01), "team", bevel=0); m.box((.24, .26, .26), (x + .35, .36 * s, z + .62 * s + .14), "gun", bevel=.03); m.box((.03, .16, .14), (x + .48, .36 * s, z + .62 * s + .16), "glass", bevel=0)
        for i in range(missiles): m.box((1.15, .3, .3), (x - .1, -.95 * s - i * .34, z + .45 * s), "camo2", bevel=.03); m.cyl(.1, .04, (x + .49, -.95 * s - i * .34, z + .45 * s), "dark", "x", seg=10)
        m.smoke_tubes((x + .1, .8 * s, z + .4 * s), 3); m.antenna((x - .8 * s, .4 * s, z + .5 * s), 1.4)
        with m.part("gun", (x + .8 * s, 0, z + .36 * s)): m.box((.35, .36, .3), (x + .9 * s, 0, z + .36 * s), "camo2", bevel=.05); m.cyl(r, gun_len, (x + .95 * s + gun_len / 2, 0, z + .37 * s), "gun", "x", seg=8); m.cyl(r * 1.7, .22, (x + .9 * s + gun_len, 0, z + .37 * s), "dark", "x", seg=8); m.mark("muzzle", (x + 1.1 * s + gun_len, 0, z + .37 * s))

@model("ifv_tracked")
def warden(m, n):
    L, W = 6.8, 3.4; m.tracks(L * .96, 1.0, .55, W / 2 - .28, wheels=6, skirt=.6)
    m.prism([(-L/2, .55), (L/2-.7, .5), (L/2, 1.05), (L/2-1.7, 1.75), (-L/2+.15, 1.95), (-L/2, 1.6)], W * .96, (0, 0, 0), "camo", taper=.86, bevel=.05)
    m.lamps(L/2-.3, 1.1, 1.18); m.box((.08, 1.7, 1.05), (-L/2-.02, 0, 1.15), "camo2"); m.box((.5, 1.0, .03), (-L/2+1.0, 0, 1.94), "team", bevel=0)
    m.box((1.8, .12, .5), (.1, W * .47, 1.3), "camo3", mirror=True); m.box((1.5, .12, .5), (-1.8, W * .47, 1.3), "camo3", mirror=True); m.grille((.9, .8, .06), (1.35, -.75, 1.74), 5); m.hatch((1.2, .75, 1.72)); m.crate((.8, .4, .35), (-2.3, 1.1, 2.0), mirror=True)
    small_turret(m, -.2, 1.86, 2.3, missiles=2, size=1.12)

@model("ifv_wheeled")
def strider(m, n):
    L, W = 7.4, 3.1
    for x in (2.55, 1.05, -.75, -2.35): m.wheel(.6, .42, (x, W / 2 - .2, .6))
    m.prism([(-L/2, .75), (L/2-1.1, .6), (L/2, 1.2), (L/2-1.7, 1.9), (-L/2+.1, 2.1), (-L/2, 1.8)], W * .94, (0, 0, 0), "camo", taper=.84, bevel=.05)
    m.box((L * .8, .1, .34), (-.1, W * .47, 1.35), "camo3", mirror=True); m.lamps(L/2-.25, 1.0, 1.32); m.box((.08, 1.6, 1.1), (-L/2-.02, 0, 1.35), "camo2"); m.hatch((1.75, .65, 1.86)); m.grille((.9, .9, .06), (1.8, -.6, 1.87), 5)
    m.box((.55, 1.4, .03), (-2.7, 0, 2.09), "team", bevel=0); m.crate((.9, .35, .3), (-1.7, 1.15, 2.12), mirror=True); m.cyl(.09, 1.0, (1.0, -W * .5, 1.7), "gun", "x", seg=8); small_turret(m, -.35, 2.0, 2.1, size=1.0)

@model("apc")
def packhorse(m, n):
    L, W = 6.4, 3.0
    for x in (2.1, .1, -1.9): m.wheel(.62, .42, (x, W / 2 - .2, .62))
    m.prism([(-L/2, .7), (L/2-.8, .65), (L/2, 1.15), (L/2-1.25, 1.95), (-L/2+.1, 1.95)], W * .94, (0, 0, 0), "camo", taper=.88, bevel=.06)
    for i in range(4): m.box((.34, .05, .22), (-2.3 + i * .85, W * .445, 1.62), "glass", bevel=0, mirror=True, rot=(6, 0, 0))
    m.box((.05, .8, .28), (L/2-.82, .55, 1.62), "glass", bevel=0, rot=(0, -58, 0), mirror=True); m.lamps(L/2-.2, 1.0, 1.25); m.box((.6, 1.5, .03), (-1.0, 0, 1.965), "team", bevel=0); m.box((1.2, .8, .4), (-2.3, 0, 2.1), "tarp", bevel=.12); m.cyl(.45, .16, (-L/2-.12, 0, 1.4), "rubber", "x", seg=14)
    with m.part("turret", (.55, 0, 1.98)):
        m.cyl(.5, .12, (.55, 0, 2.02), "camo2", seg=14); m.box((.08, 1.0, .5), (.98, 0, 2.3), "camo3", bevel=.02); m.box((.6, .07, .42), (.62, .5, 2.26), "camo3", bevel=.02, mirror=True); m.machine_gun((.6, 0, 2.1), 1.1); m.mark("muzzle", (2.1, 0, 2.32))

def car_body(m, L, W, base, roof, color="camo"):
    m.prism([(-L/2, base), (L/2-.15, base), (L/2, base+.42), (L/2-1.35, base+.62), (L/2-1.95, roof), (-L/2+.9, roof), (-L/2+.55, base+.7), (-L/2, base+.68)], W, (0, 0, 0), color, taper=.86, bevel=.05)
    m.prism([(L/2-1.42, base+.66), (L/2-1.9, roof-.06), (L/2-1.94, roof-.06), (L/2-1.46, base+.66)], W * .74, (.03, 0, .02), "glass", bevel=0)
    for x in (.18, -.72): m.box((.66, .04, .32), (x, W * .448, roof - .3), "glass", bevel=0, mirror=True, rot=(8, 0, 0))

@model("scout_car")
def rover(m, n):
    L, W = 5.0, 2.45
    for x in (1.6, -1.55): m.wheel(.52, .36, (x, W / 2 - .12, .52))
    car_body(m, L, W * .94, .62, 1.95); m.box((.2, W * .92, .28), (L/2+.05, 0, .72), "gun"); m.lamps(L/2-.02, .85, 1.0); m.box((.06, 1.1, .24), (L/2+.02, 0, 1.0), "dark", bevel=.01)
    m.box((1.0, 1.9, .3), (-2.0, 0, 1.42), "tarp", bevel=.1); m.cyl(.45, .2, (-L/2-.1, .4, 1.15), "rubber", "x", seg=14); m.box((.8, 1.2, .03), (1.7, 0, 1.3), "team", bevel=0, rot=(0, 10, 0)); m.antenna((-1.4, .9, 1.6), 1.9)
    with m.part("turret", (-.3, 0, 1.96)): m.cyl(.45, .1, (-.3, 0, 2.0), "camo2", seg=14); m.box((.06, .9, .46), (.12, 0, 2.26), "camo3", bevel=.02); m.machine_gun((-.25, 0, 2.06), 1.0); m.mark("muzzle", (1.15, 0, 2.28))

@model("gun_truck")
def gun_truck(m, n):
    L, W = 5.0, 2.2
    for x in (1.6, -1.5): m.wheel(.46, .32, (x, W / 2 - .1, .46))
    m.prism([(-.35, .55), (L/2, .55), (L/2, 1.02), (1.35, 1.16), (.75, 1.82), (-.35, 1.82)], W * .92, (0, 0, 0), "camo", taper=.86, bevel=.06)
    m.prism([(1.26, 1.2), (.8, 1.74), (.76, 1.74), (1.22, 1.2)], W * .72, (.03, 0, .02), "glass", bevel=0); m.box((.7, .04, .36), (.22, W * .425, 1.48), "glass", bevel=0, mirror=True, rot=(7, 0, 0))
    m.box((2.2, W * .9, .14), (-1.45, 0, .82), "camo2"); m.box((2.2, .07, .42), (-1.45, W * .45, 1.06), "camo", mirror=True, bevel=.02); m.box((.07, W * .9, .42), (-2.52, 0, 1.06), "camo", bevel=.02); m.box((.8, 1.4, .03), (1.95, 0, 1.115), "team", bevel=0, rot=(0, 8, 0)); m.lamps(L/2+.01, .78, .86); m.box((.16, W * .95, .2), (L/2+.05, 0, .6), "gun"); m.crate((.5, .5, .35), (-.75, .7, 1.05))
    with m.part("turret", (-1.45, 0, .9)):
        m.cyl(.09, 1.0, (-1.45, 0, 1.4), "gun", seg=8); m.cyl(.42, .08, (-1.45, 0, .93), "dark", seg=12); m.box((.05, 1.1, .7), (-1.0, 0, 2.0), "camo3", bevel=.02, rot=(0, -8, 0)); m.box((.7, .16, .2), (-1.35, 0, 2.0), "gun", bevel=.02); m.cyl(.045, 1.6, (-.3, 0, 2.02), "gun", "x", seg=8); m.box((.28, .3, .26), (-1.4, .24, 1.95), "camo2", bevel=.02); m.mark("muzzle", (.55, 0, 2.02))

@model("scout_armoured")
def outrider(m, n):
    L, W = 5.6, 2.7
    for x in (1.8, -1.7): m.wheel(.62, .42, (x, W / 2 - .14, .62))
    m.prism([(-L/2, .8), (L/2-.7, .7), (L/2, 1.2), (L/2-1.5, 1.8), (-L/2+.5, 1.88), (-L/2, 1.45)], W * .93, (0, 0, 0), "camo", taper=.76, bevel=.05)
    m.prism([(L/2-.98, 1.6), (L/2-1.4, 1.77), (L/2-1.44, 1.77), (L/2-1.02, 1.6)], W * .6, (.06, 0, .03), "glass", bevel=0); m.box((.55, .04, .26), (.75, W * .415, 1.58), "glass", bevel=0, mirror=True, rot=(16, 0, 0)); m.lamps(L/2-.25, .9, 1.3); m.box((1.0, .32, .4), (.05, W * .43, 1.05), "camo2", mirror=True, bevel=.05); m.box((.6, 1.1, .03), (-1.9, 0, 1.885), "team", bevel=0)
    small_turret(m, -.35, 1.84, 1.9, size=.92); m.cyl(.06, 1.2, (-2.1, .8, 2.3), "dark", seg=6); m.box((.2, .5, .3), (-2.1, .8, 2.95), "gun", bevel=.04)

# ---------------------------------------------------------------- builders and haulers
@model("builder")
def builder(m, n):
    L, W = 6.4, 3.5; m.tracks(5.4, 1.05, .62, W / 2 - .3, wheels=6, x=-.3)
    m.box((5.0, 2.5, .8), (-.4, 0, 1.0), "yellow", bevel=.08); m.box((2.2, 1.9, .95), (.9, 0, 1.75), "yellow", bevel=.12); m.grille((1.2, 1.4, .06), (1.1, 0, 2.24), 7); m.box((.08, 1.5, .6), (2.02, 0, 1.75), "dark", bevel=.01)
    m.box((1.7, 1.9, 1.55), (-1.05, 0, 2.15), "camo", bevel=.08, top=(.86, .9)); m.box((.05, 1.45, .75), (-.2, 0, 2.45), "glass", bevel=0, rot=(0, -5, 0)); m.box((1.0, .05, .7), (-1.05, .905, 2.45), "glass", bevel=0, mirror=True, rot=(4, 0, 0)); m.box((1.5, 1.6, .08), (-1.05, 0, 2.97), "team", bevel=.02); m.cyl(.1, .18, (-1.05, .5, 3.1), "hazard", seg=8); m.cyl(.07, .8, (1.6, .7, 2.5), "gun", seg=8)
    m.prism([(0,.1),(.35,0),(.5,.15),(.3,.6),(.32,1.15),(.5,1.45),(.35,1.5),(.1,1.2),(.08,.5)], W * 1.12, (2.55, 0, .05), "steel", bevel=.02)
    for i in range(6): m.box((.05, .3, .22), (3.0, (i - 2.5) * .62, 1.2), "hazard" if i % 2 else "yellow", bevel=0, rot=(0, 0, 0))
    m.box((2.6, .16, .26), (1.5, W / 2 - .02, .75), "yellow", bevel=.03, mirror=True, rot=(0, 5, 0)); m.cyl(.07, 1.2, (2.2, .75, 1.15), "chrome", "x", seg=8, mirror=True, rot=(0, 12, 0))
    with m.part("turret", (-2.5, 0, 1.4)):
        m.cyl(.7, .35, (-2.5, 0, 1.55), "gun", seg=16)
        with m.part("arm", (-2.5, 0, 1.9)):
            m.box((3.6, .3, .36), (-.75, 0, 1.95), "yellow", bevel=.04, rot=(0, -4, 0)); m.box((2.0, .22, .26), (1.55, 0, 2.12), "steel", bevel=.03, rot=(0, -4, 0)); m.cyl(.03, 1.0, (2.5, 0, 1.7), "dark", seg=5); m.box((.2, .2, .22), (2.5, 0, 1.15), "hazard", bevel=.04)

@model("hauler")
def hauler(m, n):
    L, W = 7.0, 2.7; chassis(m, L, W, (2.35, -1.2, -2.5), r=.58, deck=1.2); cab(m, L/2, W * .96, 1.7, 1.8, 1.05)
    m.box((4.5, W * .96, .16), (-1.2, 0, 1.3), "camo2"); m.box((4.5, .08, .75), (-1.2, W * .47, 1.72), "camo", mirror=True, bevel=.02); m.box((.08, W * .94, .75), (-3.42, 0, 1.72), "camo", bevel=.02); m.box((.08, W * .94, 1.1), (1.02, 0, 1.9), "camo", bevel=.02)
    for i in range(5): m.box((.1, .12, .8), (-3.2 + i * 1.0, W * .485, 1.72), "camo2", mirror=True, bevel=.02)
    m.box((.9, .1, .3), (-1.2, W * .485, 1.8), "team", mirror=True, bevel=.02)
    with m.part("cargo", (-1.2, 0, 1.4)):
        for i, (x, y, c) in enumerate(((-2.6, .5, "wood"), (-2.6, -.55, "tarp"), (-1.5, .5, "steel"), (-1.5, -.55, "wood"), (-.4, .5, "tarp"), (-.4, -.55, "hazard"), (-2.0, 0, "wood"), (.4, 0, "steel"))): m.crate((.95, .95, .8), (x, y, 1.8 + (.75 if i > 5 else 0)), c)

@model("hauler_heavy")
def hauler_heavy(m, n):
    L, W = 7.8, 3.5; chassis(m, L, W, (2.7, .1, -1.35, -2.75), r=.78, deck=1.5, tw=.6); cab(m, L/2, W * .8, 1.8, 1.9, 1.4, armoured=True)
    m.prism([(-3.9, 0), (1.6, 0), (2.0, 1.3), (3.2, 1.7), (3.2, 1.85), (1.7, 1.75), (-4.1, 1.5)], W * .98, (-.2, 0, 1.75), "yellow", bevel=.05); m.box((4.6, W * .8, .1), (-1.4, 0, 3.24), "dark", bevel=0)
    for i in range(5): m.box((.16, .14, 1.35), (-3.6 + i * 1.15, W * .5, 2.5), "camo2", mirror=True, bevel=.03)
    m.box((2.0, .06, .5), (-1.4, W * .53, 2.6), "team", mirror=True, bevel=.01)
    with m.part("cargo", (-1.4, 0, 3.0)):
        for i in range(9): m.ball(.75, (-3.1 + (i % 5) * .85, (i % 3 - 1) * .85, 3.2 + .12 * (i % 2)), "rock", scale=(1, 1, .75), seg=7)

@model("hauler_light")
def hauler_light(m, n):
    L, W = 5.4, 2.2; chassis(m, L, W, (1.75, -1.6), r=.46, deck=.95, tw=.32); cab(m, L/2, W * .96, 1.45, 1.6, .8)
    m.box((3.4, W * .96, .12), (-.95, 0, 1.05), "camo2"); m.box((3.4, .06, .35), (-.95, W * .47, 1.25), "team", mirror=True, bevel=.01); m.box((.06, W * .92, .35), (-2.62, 0, 1.25), "camo", bevel=.01)
    with m.part("cargo", (-.95, 0, 1.15)):
        for x, y, c in ((-2.0, .45, "wood"), (-2.0, -.45, "tarp"), (-1.05, .45, "tarp"), (-1.05, -.45, "wood"), (-.1, 0, "steel")): m.crate((.85, .8, .7), (x, y, 1.48), c)

@model("ew_truck")
def ew_truck(m, n):
    L, W = 7.0, 2.8; chassis(m, L, W, (2.3, -1.1, -2.4), r=.6, deck=1.25); cab(m, L/2, W * .96, 1.7, 1.8, 1.1)
    m.box((4.3, W * .98, 1.75), (-1.3, 0, 2.25), "camo", bevel=.07); m.box((1.0, .04, .5), (-.6, W * .495, 2.5), "team", bevel=0, mirror=True); m.box((.9, .05, 1.3), (-2.6, W * .495, 2.1), "camo2", bevel=.02, mirror=True)
    for i in range(3): m.box((.5, .5, .26), (-2.8 + i * .8, -.8, 3.25), "steel", bevel=.04)
    for x in (.4, -3.1):
        for y in (.95, -.95): m.antenna((x, y, 3.1), 2.2)
    m.box((.03, 1.2, .5), (-3.48, 0, 2.6), "screen", bevel=0); m.cyl(.1, 1.0, (-.9, .3, 3.55), "steel", seg=8)
    with m.part("spinner", (-.9, .3, 4.0)):
        m.box((.2, 2.3, .8), (-.9, .3, 4.45), "steel", bevel=.04)
        for i in range(6): m.box((.08, .3, .7), (-.78, .3 - .95 + i * .38, 4.45), "dark", bevel=.01)

# ---------------------------------------------------------------- artillery
@model("mortar_carrier")
def mortar(m, n):
    L, W = 5.9, 3.1; m.tracks(L * .96, .95, .5, W / 2 - .26, wheels=5, skirt=.5)
    m.prism([(-L/2, .55), (L/2-.6, .5), (L/2, 1.0), (L/2-1.3, 1.7), (.3, 1.75), (.3, 1.25), (-L/2+.4, 1.25), (-L/2+.4, 1.75), (-L/2, 1.75)], W * .95, (0, 0, 0), "camo", taper=.92, bevel=.04)
    m.box((3.0, .16, .55), (-1.2, W * .44, 1.5), "camo2", mirror=True); m.lamps(L/2-.25, 1.0, 1.1); m.hatch((1.0, .6, 1.72)); m.box((.6, 1.4, .03), (.6, 0, 1.76), "team", bevel=0); m.antenna((.4, -1.1, 1.7))
    with m.part("turret", (-1.1, 0, 1.2)):
        m.cyl(.8, .16, (-1.1, 0, 1.28), "gun", seg=18); m.box((.6, 1.0, .8), (-1.35, 0, 1.6), "camo2", bevel=.08)
        with m.part("gun", (-1.2, 0, 1.75)): m.cyl(.17, 2.4, (-.2, 0, 1.78), "gun", "x", seg=14); m.cyl(.22, .4, (.8, 0, 1.78), "dark", "x", seg=14); m.box((.7, .5, .44), (-1.2, 0, 1.76), "camo2", bevel=.05); m.mark("muzzle", (1.1, 0, 1.78))

@model("howitzer_tracked")
def thunderhead(m, n):
    L, W = 7.8, 3.7; d = tracked_hull(m, L, W, h=1.05, deck=1.55, nose=1.8, wheels=7, skirt=.45); m.box((.3, 2.4, .8), (-L/2-.2, 0, .9), "steel", bevel=.05)
    with m.part("turret", (-1.1, 0, d)):
        m.plan([(1.8,1.2),(1.4,1.72),(-2.0,1.72),(-2.0,-1.72),(1.4,-1.72),(1.8,-1.2)], 1.6, (-1.1, 0, d + .05), "camo", bevel=.08, top=.9)
        m.box((1.7, 1.8, .05), (-1.6, 0, d + 1.67), "team", bevel=0); m.box((1.4, .1, .8), (-1.6, 1.7, d + .85), "camo2", mirror=True, bevel=.03, rot=(5, 0, 0)); m.crate((.6, 2.6, .8), (-3.4, 0, d + .7)); m.hatch((-.3, .8, d + 1.65)); m.machine_gun((-.3, -.8, d + 1.68)); m.antenna((-2.6, 1.3, d + 1.5), 2.2); m.smoke_tubes((.0, 1.72, d + 1.3), 4)
        with m.part("gun", (.6, 0, d + .8)): m.box((.8, 1.2, .9), (.75, 0, d + .8), "camo2", bevel=.12); m.barrel(5.6, .15, (1.0, 0, d + .85), sleeve=False, brake=True); m.cyl(.23, .8, (3.6, 0, d + .85), "camo2", "x", seg=14, bevel=.03); m.box((1.5, .4, .24), (1.7, 0, d + 1.12), "steel", bevel=.05)

@model("howitzer_wheeled")
def drumfire(m, n):
    L, W = 8.0, 2.9; chassis(m, L, W, (2.9, 1.2, -1.8, -3.1), r=.64, deck=1.3); cab(m, L/2, W * .98, 1.6, 2.0, 1.15, armoured=True)
    m.box((4.8, W * .9, .22), (-1.5, 0, 1.45), "camo2"); m.crate((1.0, 2.4, .8), (1.0, 0, 1.95)); m.box((.35, .5, 1.1), (-3.9, 1.0, .9), "steel", bevel=.05, mirror=True, rot=(0, 20, 0)); m.box((.7, .06, .3), (1.0, 1.22, 2.0), "team", bevel=0, mirror=True)
    with m.part("turret", (-1.9, 0, 1.55)):
        m.cyl(.95, .24, (-1.9, 0, 1.68), "gun", seg=20); m.box((1.5, .22, 1.3), (-1.9, .55, 2.35), "camo", bevel=.06, mirror=True); m.box((.9, 1.5, .5), (-2.6, 0, 2.1), "camo2", bevel=.06); m.box((.5, 1.2, .04), (-2.6, 0, 2.38), "team", bevel=0)
        with m.part("gun", (-1.9, 0, 2.6)): m.box((1.5, .66, .6), (-2.1, 0, 2.6), "camo", bevel=.08); m.barrel(5.6, .14, (-1.4, 0, 2.62), sleeve=False, brake=True); m.box((2.2, .3, .2), (-.3, 0, 2.9), "steel", bevel=.04); m.cyl(.1, 1.6, (-.4, 0, 2.36), "chrome", "x", seg=8)

@model("siege_gun")
def landslide(m, n):
    L, W = 8.2, 3.9; m.tracks(L * .97, 1.15, .7, W / 2 - .35, wheels=7); m.box((L * .94, W - 1.3, .7), (0, 0, .95), "camo2", bevel=.05)
    m.prism([(1.4, 1.1), (L/2, 1.1), (L/2, 1.35), (L/2-1.1, 1.95), (1.4, 1.95)], W * .97, (0, 0, 0), "camo", taper=.92, bevel=.05); m.box((2.2, .8, .3), (-1.0, W * .39, 1.35), "camo", mirror=True); m.box((.35, 3.2, 1.3), (-L/2-.35, 0, .85), "steel", bevel=.06, rot=(0, -12, 0)); m.lamps(L/2, 1.2, 1.3); m.hatch((2.6, .9, 1.93)); m.box((.8, 1.6, .04), (2.6, 0, 1.975), "team", bevel=0)
    with m.part("turret", (-1.0, 0, 1.3)):
        m.cyl(1.05, .2, (-1.0, 0, 1.4), "gun", seg=20); m.box((2.2, .28, 1.5), (-1.3, .72, 2.1), "camo", bevel=.08, mirror=True); m.box((1.2, .05, .5), (-1.4, .88, 2.2), "team", bevel=0, mirror=True)
        with m.part("gun", (-1.3, 0, 2.5)): m.box((2.2, .95, .9), (-1.7, 0, 2.5), "camo2", bevel=.1); m.cyl(.34, 2.6, (.5, 0, 2.55), "camo", "x", seg=18, bevel=.05); m.cyl(.25, 4.2, (3.5, 0, 2.55), "gun", "x", seg=16); m.box((.8, .8, .56), (5.6, 0, 2.55), "gun", bevel=.06); m.cyl(.13, 2.4, (.3, .3, 2.95), "chrome", "x", seg=10, mirror=True); m.mark("muzzle", (6.2, 0, 2.55))

def tube_pack(m, cx, cz, length, cols, rows, r, gap=1.12, color="camo2", nose=None):
    w, h = cols * r * 2 * gap, rows * r * 2 * gap
    m.box((length * .5, w + .12, h + .12), (cx - length * .12, 0, cz), "camo", bevel=.04)
    for i in range(cols):
        for k in range(rows):
            y, z = (i - (cols - 1) / 2) * r * 2 * gap, cz + (k - (rows - 1) / 2) * r * 2 * gap
            m.cyl(r, length, (cx, y, z), color, "x", seg=10); m.cyl(r * .82, .05, (cx + length / 2 + .01, y, z), "dark", "x", seg=10); m.cyl(r * .82, .05, (cx - length / 2 - .01, y, z), "dark", "x", seg=10)
            if nose: m.cyl(r * .7, .3, (cx + length / 2 + .1, y, z), nose, "x", r2=.02, seg=8)
    m.mark("muzzle", (cx + length / 2 + .3, 0, cz))

@model("rockets_light")
def monsoon(m, n):
    L, W = 7.2, 2.7; chassis(m, L, W, (2.4, -1.3, -2.6), r=.58, deck=1.2); cab(m, L/2, W * .96, 1.7, 1.8, 1.05); m.box((4.2, W * .9, .16), (-1.4, 0, 1.36), "camo2"); m.crate((.6, 2.2, .7), (.55, 0, 1.8))
    with m.part("turret", (-2.0, 0, 1.45)):
        m.cyl(.75, .2, (-2.0, 0, 1.55), "gun", seg=18); m.box((1.0, .16, .7), (-2.0, .62, 1.95), "camo2", mirror=True, bevel=.04)
        with m.part("gun", (-2.4, 0, 2.2)): tube_pack(m, -1.55, 2.35, 3.1, 8, 4, .115, nose="warhead"); m.box((.9, 1.6, .04), (-1.9, 0, 2.97), "team", bevel=0)

@model("rockets_heavy")
def cinderfall(m, n):
    L, W = 8.6, 3.0; chassis(m, L, W, (3.0, 1.6, -1.9, -3.2), r=.68, deck=1.35); cab(m, L/2, W * .98, 1.75, 1.8, 1.2); m.box((5.4, W * .92, .18), (-1.5, 0, 1.5), "camo2"); m.box((.8, .4, .6), (1.3, 1.1, 1.0), "camo2", bevel=.05, mirror=True)
    with m.part("turret", (-2.4, 0, 1.6)):
        m.cyl(.95, .24, (-2.4, 0, 1.72), "gun", seg=18); m.box((1.3, .2, .9), (-2.4, .85, 2.15), "camo2", mirror=True, bevel=.05)
        with m.part("gun", (-3.0, 0, 2.5)): tube_pack(m, -1.2, 2.72, 4.9, 4, 2, .27, nose="warhead"); m.box((1.2, 1.9, .05), (-2.0, 0, 3.4), "team", bevel=0); m.box((.3, 2.7, 1.5), (.2, 0, 2.72), "camo2", bevel=.03)

@model("rockets_guided")
def trueflight(m, n):
    L, W = 7.2, 2.8; chassis(m, L, W, (2.4, -1.2, -2.6), r=.62, deck=1.25); cab(m, L/2, W * .98, 1.6, 1.9, 1.1, armoured=True); m.box((4.0, W * .9, .18), (-1.5, 0, 1.4), "camo2")
    with m.part("turret", (-2.0, 0, 1.5)):
        m.cyl(.85, .22, (-2.0, 0, 1.6), "gun", seg=18); m.box((1.1, .18, .8), (-2.1, .85, 2.0), "camo2", mirror=True, bevel=.05)
        with m.part("gun", (-2.7, 0, 2.3)):
            m.box((3.7, 2.1, 1.05), (-1.4, 0, 2.55), "camo", bevel=.05); m.box((1.0, 2.12, .5), (-1.9, 0, 2.6), "team", bevel=0)
            for y in (-.5, .5):
                for z in (2.3, 2.8): m.cyl(.2, .06, (.46, y, z), "dark", "x", seg=14); m.cyl(.13, .08, (.48, y, z), "warhead", "x", seg=10)
            m.mark("muzzle", (.8, 0, 2.55))

def big_missile(m, x, y, z, length, r, body="missile", nose="warhead", fins=True):
    m.cyl(r, length * .74, (x - length * .1, y, z), body, "x", seg=16); m.cyl(r, length * .24, (x + length * .39, y, z), nose, "x", r2=.02, seg=16)
    for k in (-.3, .05, .2): m.cyl(r * 1.03, .06, (x + length * k, y, z), "dark", "x", seg=16)
    m.cyl(r * .7, .2, (x - length * .49, y, z), "dark", "x", seg=12)
    if fins:
        for a in (45, 135, 225, 315): m.box((length * .13, r * 1.6, .05), (x - length * .4, y + math.cos(math.radians(a)) * r * 1.3, z + math.sin(math.radians(a)) * r * 1.3), "dark", bevel=0, rot=(a, 0, 0))

@model("launcher_ballistic")
def long_reach(m, n):
    L, W = 9.6, 3.1; chassis(m, L, W, (3.6, 2.0, -.6, -2.2, -3.8), r=.68, deck=1.35, guards=False); cab(m, L/2, W * .98, 1.35, 1.7, 1.2, armoured=True); m.box((6.8, .5, .8), (-1.2, W * .4, 1.75), "camo", mirror=True, bevel=.06); m.box((1.2, .05, .4), (-1.2, W * .565, 1.8), "team", mirror=True, bevel=0)
    for x in (1.3, -3.0): m.cyl(.14, 1.1, (x, W * .46, .7), "steel", seg=10, mirror=True)
    with m.part("gun", (-4.4, 0, 1.9)):
        m.box((7.2, .8, .3), (-1.1, 0, 1.75), "gun", bevel=.05)
        for x in (-3.6, -1.6, .6): m.box((.3, 1.2, .5), (x, 0, 2.0), "camo2", bevel=.05)
        with m.part("missile"): big_missile(m, -.6, 0, 2.5, 8.2, .5)
        m.mark("muzzle", (3.8, 0, 2.5))

@model("launcher_cruise")
def treetop(m, n):
    L, W = 8.6, 3.0; chassis(m, L, W, (3.0, 1.6, -1.9, -3.3), r=.66, deck=1.3); cab(m, L/2, W * .98, 1.5, 1.8, 1.15, armoured=True); m.box((5.4, W * .92, .18), (-1.5, 0, 1.45), "camo2"); m.box((.9, 2.4, .9), (1.2, 0, 1.95), "camo2", bevel=.06)
    with m.part("turret", (-2.6, 0, 1.55)):
        m.cyl(.9, .2, (-2.6, 0, 1.65), "gun", seg=18)
        with m.part("gun", (-3.5, 0, 2.0)):
            for y in (-.62, .62): m.box((5.6, 1.05, 1.05), (-1.4, y, 2.4), "camo", bevel=.06); m.box((.05, .86, .86), (1.42, y, 2.4), "dark", bevel=.02); m.box((.9, .02, .5), (-1.6, y * 1.87, 2.4), "team", bevel=0); [m.box((.1, 1.1, 1.1), (-3.6 + i * 1.1, y, 2.4), "camo2", bevel=.02) for i in range(5)]
            m.mark("muzzle", (1.7, 0, 2.4))

# ---------------------------------------------------------------- air defence
def dish(m, x, y, z, w=1.5, h=.8):
    m.cyl(.08, .5, (x, y, z + .2), "steel", seg=8)
    with m.part("spinner", (x, y, z + .4)): m.box((.12, w, h), (x + .1, y, z + .8), "camo3", bevel=.04); m.box((.06, w * .9, h * .8), (x + .19, y, z + .8), "dark", bevel=.02); m.box((.4, .2, .2), (x - .15, y, z + .7), "steel", bevel=.03)

@model("aa_tracked")
def skyfence(m, n):
    L, W = 6.9, 3.5; d = tracked_hull(m, L, W, h=1.0, deck=1.4, nose=1.6, wheels=6, skirt=.5)
    with m.part("turret", (-.3, 0, d)):
        m.cyl(1.2, .14, (-.3, 0, d + .06), "camo2", seg=20); m.plan([(1.3,.7),(.9,1.15),(-1.4,1.15),(-1.4,-1.15),(.9,-1.15),(1.3,-.7)], 1.05, (-.3, 0, d + .1), "camo", bevel=.06, top=.82); m.box((.8, 1.1, .04), (-.95, 0, d + 1.17), "team", bevel=0)
        m.cyl(.42, .2, (.85, 0, d + .75), "camo3", "x", seg=16, bevel=.05); dish(m, -1.3, 0, d + 1.1, 1.7, .7); m.antenna((-1.4, .8, d + 1.0))
        with m.part("gun", (-.2, 0, d + .7)):
            for s in (-1, 1): m.box((1.3, .42, .5), (-.1, s * 1.42, d + .72), "camo2", bevel=.06); m.cyl(.055, 2.6, (1.75, s * 1.42 + .1, d + .76), "gun", "x", seg=8); m.cyl(.055, 2.6, (1.75, s * 1.42 - .1, d + .76), "gun", "x", seg=8); m.cyl(.1, .3, (2.95, s * 1.42 + .1, d + .76), "dark", "x", seg=8); m.cyl(.1, .3, (2.95, s * 1.42 - .1, d + .76), "dark", "x", seg=8); m.mark("muzzle", (3.2, s * 1.42, d + .76))

@model("aa_wheeled")
def magpie(m, n):
    L, W = 5.9, 2.5; chassis(m, L, W, (1.9, -1.7), r=.56, deck=1.1, tw=.4); cab(m, L/2, W * .96, 1.55, 1.7, .95); m.box((3.6, W * .94, .16), (-1.1, 0, 1.25), "camo2"); m.box((3.6, .07, .4), (-1.1, W * .46, 1.5), "camo", mirror=True, bevel=.02)
    with m.part("turret", (-1.3, 0, 1.35)):
        m.cyl(.8, .16, (-1.3, 0, 1.42), "gun", seg=16); m.box((.9, 1.0, .8), (-1.45, 0, 1.9), "camo", bevel=.07); m.box((.5, .7, .04), (-1.5, 0, 2.32), "team", bevel=0); m.box((.06, 1.5, .8), (-.75, 0, 2.1), "camo3", bevel=.03, rot=(0, -12, 0)); m.box((.3, .3, .3), (-1.2, 0, 2.5), "gun", bevel=.04)
        with m.part("gun", (-1.1, 0, 2.1)):
            for s in (-1, 1): m.box((.9, .22, .28), (-1.0, s * .72, 2.1), "gun", bevel=.03); m.cyl(.045, 2.2, (.4, s * .72, 2.12), "gun", "x", seg=8); m.cyl(.08, .24, (1.45, s * .72, 2.12), "dark", "x", seg=8); m.mark("muzzle", (1.65, s * .72, 2.12))

@model("sam_short")
def palisade(m, n):
    L, W = 7.0, 3.5; d = tracked_hull(m, L, W, h=1.0, deck=1.45, nose=1.6, wheels=6, skirt=.45)
    with m.part("turret", (-.6, 0, d)):
        m.cyl(1.2, .14, (-.6, 0, d + .06), "camo2", seg=20); m.box((2.0, 1.3, 1.1), (-.7, 0, d + .65), "camo", bevel=.08, top=(.85, .85)); m.box((.8, .8, .04), (-1.0, 0, d + 1.22), "team", bevel=0); m.cyl(.45, .16, (.35, 0, d + .8), "camo3", "x", seg=16, bevel=.04); dish(m, -1.45, 0, d + 1.15, 1.9, .55)
        with m.part("gun", (-.7, 0, d + .8)):
            for s in (-1, 1):
                for k in range(2):
                    for j in range(2): m.box((2.9, .4, .42), (-.35, s * (1.0 + j * .46), d + .55 + k * .48), "camo2", bevel=.03); m.cyl(.14, .04, (1.12, s * (1.0 + j * .46), d + .55 + k * .48), "warhead", "x", seg=10)
                m.mark("muzzle", (1.3, s * 1.2, d + .8))

@model("sam_long")
def highwatch(m, n):
    L, W = 8.4, 3.0; chassis(m, L, W, (2.9, 1.5, -1.9, -3.2), r=.66, deck=1.3); cab(m, L/2, W * .98, 1.55, 1.8, 1.15); m.box((5.2, W * .92, .18), (-1.5, 0, 1.45), "camo2"); m.box((1.0, 2.3, 1.1), (1.0, 0, 2.05), "camo", bevel=.07); dish(m, 1.0, 0, 2.55, 2.1, .9)
    for x in (.2, -3.9): m.cyl(.13, 1.0, (x, W * .5, .65), "steel", seg=10, mirror=True)
    with m.part("turret", (-3.2, 0, 1.55)):
        m.box((1.0, 1.9, .5), (-3.2, 0, 1.8), "gun", bevel=.06)
        for y in (-.5, .5):
            for x in (-3.65, -2.75): m.cyl(.42, 4.6, (x, y, 4.0), "camo", seg=16, bevel=.04); m.cyl(.45, .16, (x, y, 5.2), "camo2", seg=16); m.cyl(.45, .16, (x, y, 2.6), "camo2", seg=16); m.cyl(.36, .06, (x, y, 6.32), "dark", seg=14)
        m.box((1.9, .06, .9), (-3.2, .95, 4.3), "team", bevel=0, mirror=True); m.mark("muzzle", (-3.2, 0, 6.6))
