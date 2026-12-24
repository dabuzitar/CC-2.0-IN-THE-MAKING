"""
Ground vehicles in real proportions (metres). Original designs, assembled from the parts in kit.py. Front is +X.
Parts that move: turret, gun, spinner, arm, cargo, missile. Marks: muzzle, smoke. The paints camo, camo2 and camo3 take the
colours of the army that owns the vehicle; team and team2 its bright colour, used sparingly.
"""
import math
from kit import model


# ---------------------------------------------------------------- things that hang on every vehicle
def tools(m, x, y, z, turn=0):
    """Shovel, axe and crowbar in their brackets, along X."""
    with m.at(x, y, z, turn):
        m.cyl(.022, 1.0, (0, 0, .03), "wood", "x", seg=6); m.box((.30, .19, .03), (.62, 0, .03), "gunmetal", bevel=0); m.cyl(.02, .85, (-.05, .13, .03), "wood", "x", seg=6); m.box((.12, .24, .04), (.40, .15, .03), "gunmetal", bevel=0); m.cyl(.016, 1.3, (0, -.12, .03), "gunmetal", "x", seg=5); [m.box((.05, .36, .06), (q, .01, .03), "dark", bevel=0) for q in (-.35, .22)]

def jerry(m, x, y, z, n=2, turn=0, color="olive"):
    with m.at(x, y, z, turn):
        for i in range(n): q = (i - (n - 1) / 2) * .21; m.box((.17, .34, .46), (q, 0, .23), color, bevel=.03); m.box((.03, .24, .30), (q + .085, 0, .22), "olive_dark", bevel=0); m.box((.03, .20, .05), (q, 0, .49), color, bevel=0)

def bags(m, x, y, z, L, W, seed=0):
    """Rucksacks, rolled nets and tarpaulins, tied down."""
    n = max(2, int(W / .5))
    for i in range(n):
        q = (i + .5) / n; t = (i * 7 + seed * 3) % 5
        if t in (0, 3): m.cyl(.15, L * .92, (x, y - W / 2 + W * q, z + .15), "net_green" if t else "tarp", "x", seg=8, bevel=.03); [m.cyl(.158, .04, (x + s * L * .24, y - W / 2 + W * q, z + .15), "dark", "x", seg=8) for s in (-1, 1)]
        else: m.box((L * .74, W / n * .86, .34 if t == 1 else .26), (x, y - W / 2 + W * q, z + (.17 if t == 1 else .13)), "tarp" if t == 2 else "olive", bevel=.09); m.box((L * .76, .05, .35 if t == 1 else .27), (x, y - W / 2 + W * q, z + (.17 if t == 1 else .13)), "dark", bevel=0)

def basket(m, x, y, z, L, W, H=.42, fill=0, color="camo2"):
    """Stowage basket of steel bars behind a turret."""
    m.box((L, W, .04), (x, y, z), color, bevel=0)
    for h in (.5, 1): m.box((L, .035, .035), (x, y + W / 2, z + H * h), color, bevel=0); m.box((L, .035, .035), (x, y - W / 2, z + H * h), color, bevel=0); m.box((.035, W, .035), (x - L / 2, y, z + H * h), color, bevel=0)
    for i in range(6): m.box((.03, .03, H), (x - L / 2, y - W / 2 + W * i / 5, z + H / 2), color, bevel=0)
    for s in (-1, 1): m.box((.03, .03, H), (x + L * .3, y + s * W / 2, z + H / 2), color, bevel=0)
    bags(m, x, y, z + .02, L, W * .94, fill)

def links(m, x, y, z, n=5, turn=0, lean=0):
    """Spare track links, bolted on as extra armour."""
    with m.at(x, y, z, turn): [m.box((.17, .56, .08), ((i - (n - 1) / 2) * .20, 0, 0), "track", bevel=.015, rot=(lean, 0, 0)) for i in range(n)]

def rope(m, x0, x1, y, z, mirror=True, color="gunmetal"): m.cyl(.028, abs(x1 - x0), ((x0 + x1) / 2, y, z), color, "x", seg=5, mirror=mirror); [m.cyl(.07, .04, (q, y, z), color, seg=8, mirror=mirror) for q in (x0, x1)]

def optic(m, x, y, z, w=.34, d=.38, h=.32, color="camo2", eyes=1):
    """Armoured sight with its lens to the front."""
    m.box((d, w, h), (x, y, z + h / 2), color, bevel=.03); m.box((d * .5, w * 1.12, .04), (x + d * .32, y, z + h + .01), color, bevel=0)
    if eyes == 1: m.box((.02, w * .70, h * .58), (x + d / 2 + .005, y, z + h * .5), "lens", bevel=0)
    else: m.cyl(h * .27, .03, (x + d / 2 + .005, y + w * .20, z + h * .52), "lens", "x", seg=12); m.cyl(h * .18, .03, (x + d / 2 + .005, y - w * .24, z + h * .52), "lens", "x", seg=10)

def panorama(m, x, y, z, k=1.0):
    """Commander's independent sight: a drum on a neck."""
    m.cyl(.17 * k, .22 * k, (x, y, z + .11 * k), "camo2", seg=14); m.cyl(.20 * k, .36 * k, (x, y, z + .38 * k), "camo", seg=16, bevel=.03); m.box((.03, .22 * k, .20 * k), (x + .195 * k, y, z + .40 * k), "lens", bevel=0)

def cupola(m, x, y, z, r=.38, gun=True, shield=False):
    """Commander's hatch with a ring of periscopes and a machine gun."""
    m.cyl(r * 1.05, .15, (x, y, z + .075), "camo2", seg=20, bevel=.02); m.cyl(r * .80, .08, (x, y, z + .19), "camo", seg=18, bevel=.02); m.box((r, .05, .04), (x, y, z + .25), "dark", bevel=0)
    for i in range(8): a = math.radians(i * 45); m.box((.09, .20, .11), (x + math.cos(a) * r * .96, y + math.sin(a) * r * .96, z + .17), "camo2", bevel=0, rot=(0, 0, i * 45)); m.box((.02, .16, .07), (x + math.cos(a) * (r * .96 + .045), y + math.sin(a) * (r * .96 + .045), z + .175), "lens", bevel=0, rot=(0, 0, i * 45))
    if gun: m.machine_gun((x + r * .75, y, z + .24), 1.15, shield)

def aerial(m, x, y, z, h=2.2): m.cyl(.055, .16, (x, y, z + .08), "dark", seg=8); m.cyl(.035, .22, (x, y, z + .24), "gunmetal", seg=6); m.cyl(.013, h, (x, y, z + .3 + h / 2), "dark", seg=4)

def bricks(m, x, y, z, nx, ny, size=(.40, .46, .11), lean=0, turn=0, mirror=False, color="camo3", step=(.43, .49), rise=0):
    """Reactive armour: rows of boxes."""
    for i in range(nx):
        for k in range(ny): m.box(size, (x + i * step[0], y + (k - (ny - 1) / 2) * step[1], z + i * rise), color, bevel=.025, rot=(0, lean, turn), mirror=mirror)

def flash(m, x, y, z, w=.55, h=.30, rot=0): m.box((w, .014, h), (x, y, z), "team", bevel=0, mirror=True, rot=(rot, 0, 0))
def roof_flash(m, x, z, w=.8, d=.8, y=0): m.box((w, d, .012), (x, y, z), "team", bevel=0)


# ---------------------------------------------------------------- hulls
def tank_hull(m, L, W, h=1.05, deck=1.42, nose=1.7, wheels=7, tw=.62, skirt=.62, skirt_color="camo2", rollers=3, vents="grille", kit=True, color="camo"):
    """Lower hull, sloping front, fenders with tools and boxes, engine deck. Returns the height of the deck."""
    b = W - tw * 2 - .06; m.tracks(L * .985, h, tw, W / 2 - tw / 2, wheels=wheels, skirt=skirt, skirt_color=skirt_color, rollers=rollers)
    m.prism([(-L / 2 + .34, .44), (L / 2 - 1.05, .44), (L / 2 - .10, .90), (L / 2 - .05, 1.02), (-L / 2 + .02, 1.02)], b, (0, 0, 0), "camo2", bevel=.03); m.prism([(-L / 2, h - .05), (L / 2 - .30, h - .05), (L / 2 - .08, h + .03), (L / 2 - nose, deck), (-L / 2 + .12, deck)], W * .985, (0, 0, 0), color, taper=.955, bevel=.03)
    for s in (-1, 1): m.box((.62, tw + .06, .035), (L / 2 - .06, s * (W / 2 - tw / 2), h - .02), color, bevel=0, rot=(0, 22, 0)); m.box((.03, tw, .26), (L / 2 + .22, s * (W / 2 - tw / 2), h - .24), "rubber", bevel=0); m.box((.03, tw, .36), (-L / 2 - .04, s * (W / 2 - tw / 2), h - .22), "rubber", bevel=0)
    m.box((.26, .34, .22), (L / 2 - .46, W * .335, h + .15), color, bevel=.03, mirror=True); m.lamps(L / 2 - .32, W * .335, h + .16, .075, guard=True); [m.cyl(.09, .30, (L / 2 - .30, s * .62, .82), "gunmetal", "y", seg=8) for s in (-1, 1)]; m.box((.06, b * .55, .10), (L / 2 - .24, 0, .72), "camo2", bevel=.02)
    m.hatch((L / 2 - nose - .34, 0, deck + .005), .30); ex = -L / 2 + 1.18; m.box((2.0, b * .96, .05), (ex, 0, deck + .015), "camo2", bevel=.015)
    for s in (-1, 1):
        if vents == "grille": m.grille((.95, b * .38, .05), (ex - .34, s * b * .235, deck + .055), n=8); m.grille((.55, b * .38, .05), (ex + .56, s * b * .235, deck + .055), n=5)
        else: m.cyl(b * .19, .07, (ex - .30, s * b * .235, deck + .05), "camo2", seg=20); m.cyl(b * .165, .08, (ex - .30, s * b * .235, deck + .052), "hole", seg=18); [m.box((b * .33, .035, .03), (ex - .30, s * b * .235, deck + .10), "camo2", bevel=0, rot=(0, 0, a)) for a in (0, 45, 90, 135)]; m.grille((.60, b * .40, .05), (ex + .62, s * b * .235, deck + .055), n=5)
    m.box((.10, b * .92, .46), (-L / 2 + .01, 0, h - .26), "camo2", bevel=.02); m.grille((.05, b * .42, .30), (-L / 2 - .045, 0, h - .22), n=6, axis="y"); m.cyl(.11, .34, (-L / 2 - .08, b * .38, h - .10), "burnt", "x", seg=12, mirror=True); m.cyl(.085, .02, (-L / 2 - .255, b * .38, h - .10), "hole", "x", seg=12, mirror=True); m.box((.05, .22, .11), (-L / 2 - .02, W * .43, h + .13), "red_lamp", bevel=.015, mirror=True); [m.cyl(.09, .26, (-L / 2 - .10, s * .55, .66), "gunmetal", "y", seg=8) for s in (-1, 1)]
    if kit:
        rope(m, -L * .16, L * .24, W * .455, deck + .03); tools(m, L * .10, -W * .395, deck + .01); m.crate((1.05, .40, .27), (-L * .20, W * .395, deck + .13), mirror=True); m.crate((.62, .36, .22), (L * .02, W * .40, deck + .11))
    return deck

def armour_box(m, L, W, side, z0=0, taper=.86, color="camo"):
    """One-piece armoured body from its side view."""
    m.prism(side, W, (0, 0, z0), color, taper=taper, bevel=.045)

def truck(m, L, W, axles, r=.60, deck=1.22, tw=.44, spare=True, tank=True, x_cab=0):
    """Lorry frame: rails, axles with their wheels, mudguards, fuel tank, spare wheel, rear lamps."""
    for s in (-1, 1): m.box((L * .97, .13, .26), (0, s * W * .17, deck - .24), "dark", bevel=.02)
    for i in range(6): m.box((.12, W * .34, .18), (-L * .44 + L * .88 * i / 5, 0, deck - .24), "dark", bevel=0)
    for x in axles:
        m.wheel(r, tw, (x, W / 2 - tw / 2, r)); m.cyl(.09, W - tw, (x, 0, r), "dark", "y", seg=8); m.ball(.21, (x, 0, r), "dark", seg=8)
        m.prism([(-r * 1.28, -.10), (-r * 1.02, .24), (-r * .55, .36), (r * .55, .36), (r * 1.02, .24), (r * 1.28, -.10), (r * 1.18, -.12), (r * .94, .17), (r * .5, .28), (-r * .5, .28), (-r * .94, .17), (-r * 1.18, -.12)], tw * 1.12, (x, W / 2 - tw / 2, r * 1.72), "camo2", bevel=0, mirror=True)
    gx = (axles[0] + axles[1]) / 2 if axles[0] - axles[1] > 2.2 else (axles[-2] + axles[-3]) / 2 if len(axles) > 3 else axles[1] - r * 2.1
    if tank: m.cyl(.30, 1.0, (gx, W / 2 - .36, deck - .42), "olive", "x", seg=16, bevel=.04); [m.box((.05, .62, .64), (gx + q, W / 2 - .36, deck - .42), "dark", bevel=0) for q in (-.3, .3)]; m.box((.75, .42, .46), (gx, -W / 2 + .30, deck - .42), "olive_dark", bevel=.04); m.cyl(.11, .7, (gx, -W / 2 + .60, deck - .50), "steel", "x", seg=10)
    m.box((.10, W * .92, .16), (-L / 2 + .06, 0, deck - .42), "dark", bevel=.02); m.box((.05, .30, .12), (-L / 2 - .01, W * .37, deck - .42), "red_lamp", bevel=0, mirror=True); m.box((.03, tw, .40), (-L / 2 + .16, W / 2 - tw / 2, deck - .56), "rubber", bevel=0, mirror=True)

def cab(m, x, W, H=1.75, D=1.95, base=1.12, armoured=False, color="camo", hatch=True, stack=True, dark="camo2"):
    """Driver's cab whose front is at x: windscreen in two panes, doors, mirrors, steps, grille, bumper with lamps."""
    top = base + H
    if armoured:
        m.prism([(-D, 0), (-.06, 0), (.10, .42), (-.12, H * .52), (-.62, H * .97), (-.78, H), (-D, H)], W * .97, (x, 0, base), color, taper=.90, bevel=.05); lean = math.degrees(math.atan2(.50, H * .45))
        for s in (-1, 1): m.box((.05, W * .355, H * .36), (x - .335, s * W * .20, base + H * .745), "dark", bevel=0, rot=(0, -lean, 0)); m.box((.05, W * .315, H * .29), (x - .310, s * W * .20, base + H * .750), "glass", bevel=0, rot=(0, -lean, 0)); m.box((.42, .05, .32), (x - 1.12, s * W * .466, base + H * .73), "dark", bevel=0, rot=(s * 3, 0, 0)); m.box((.34, .06, .24), (x - 1.12, s * W * .468, base + H * .73), "glass", bevel=0, rot=(s * 3, 0, 0))
    else:
        m.prism([(-D, 0), (-.04, 0), (.03, .30), (.03, H * .46), (-.17, H * .92), (-.32, H), (-D, H)], W * .97, (x, 0, base), color, taper=.955, bevel=.07); lean = math.degrees(math.atan2(.20, H * .46))
        for s in (-1, 1): m.box((.05, W * .415, H * .38), (x - .055, s * W * .222, base + H * .69), "dark", bevel=0, rot=(0, -lean, 0)); m.box((.05, W * .375, H * .32), (x - .035, s * W * .222, base + H * .69), "glass", bevel=0, rot=(0, -lean, 0)); m.box((.70, .04, H * .36), (x - .72, s * W * .479, base + H * .69), "dark", bevel=0, rot=(s * 1.3, 0, 0)); m.box((.60, .05, H * .29), (x - .72, s * W * .480, base + H * .69), "glass", bevel=0, rot=(s * 1.3, 0, 0)); m.box((.02, .03, H * .28), (x + .00, s * W * .10, base + H * .66), "dark", bevel=0, rot=(0, -lean, 24 * s))
        m.box((.26, W * .86, .05), (x + .02, 0, top - .03), dark, bevel=.01, rot=(0, 14, 0))
    for s in (-1, 1):
        for q in (-1.17, -.27): m.box((.025, .03, H * .80), (x + q, s * W * .487, base + H * .42), "dark", bevel=0)
        m.box((.14, .04, .04), (x - 1.05, s * W * .495, base + H * .40), "dark", bevel=0); m.box((.52, .20, .05), (x - .72, s * W * .47, base - .16), "dark", bevel=0); m.box((.50, .18, .05), (x - .72, s * W * .46, base - .46), "dark", bevel=0)
        m.box((.05, .36, .04), (x - .10, s * W * .55, top - .22), "dark", bevel=0); m.box((.09, .21, .44), (x - .12, s * W * .60, top - .46), "dark", bevel=.02); m.box((.02, .17, .38), (x - .17, s * W * .60, top - .46), "chrome", bevel=0)
    m.box((.06, W * .60, .40), (x + .06, 0, base + .27), "dark", bevel=.02); [m.box((.05, W * .56, .03), (x + .10, 0, base + .12 + i * .075), dark, bevel=0) for i in range(5)]
    m.box((.30, W * .98, .30), (x + .11, 0, base - .20), "dark", bevel=.05); m.box((.05, W * .30, .16), (x + .28, 0, base - .20), "gunmetal", bevel=.01); m.lamps(x + .27, W * .385, base - .18, .10); m.box((.04, .14, .08), (x + .27, W * .455, base + .06), "band_yellow", bevel=0, mirror=True); [m.cyl(.07, .06, (x + .31, s * .42, base - .30), "gunmetal", "y", seg=8) for s in (-1, 1)]
    if hatch: m.hatch((x - D * .62, W * .20, top), .30)
    if stack: m.cyl(.075, H * .95, (x - D - .12, -W * .40, base + H * .62), "burnt", seg=10); m.cyl(.11, H * .5, (x - D - .12, -W * .40, base + H * .55), "dark", seg=10); m.cyl(.13, .55, (x - D - .14, W * .38, base + H * .55), dark, seg=12); m.cyl(.16, .10, (x - D - .14, W * .38, base + H * .55 + .32), "dark", seg=12)


# ---------------------------------------------------------------- battle tanks
@model("tank_citadel")
def citadel(m, n, L=7.8, W=3.66):
    """Low, wide turret with flat angled armour, turbine engine, seven road wheels."""
    d = tank_hull(m, L, W, h=1.04, deck=1.40, nose=2.0, wheels=7, skirt=.66)
    with m.part("turret", (.1, 0, d)):
        m.cyl(1.22, .10, (.1, 0, d + .04), "dark", seg=28); m.plan([(2.02, .44), (1.10, 1.62), (-1.30, 1.66), (-2.32, 1.40), (-2.32, 0), (2.02, 0)], .72, (.1, 0, d + .09), "camo", bevel=.05, top=.92, mirror=True); m.plan([(2.10, .46), (1.14, 1.70), (-.30, 1.72), (-.30, 1.30), (.9, 1.2), (1.75, .40)], .50, (.1, 0, d + .16), "camo3", bevel=.04, mirror=True, top=.97)
        m.box((1.5, .05, .5), (-1.0, 1.60, d + .45), "camo2", bevel=.02, mirror=True, rot=(7, 0, 0)); m.crate((.95, .22, .40), (-1.25, 1.70, d + .48), mirror=True); [m.box((1.15, .03, .03), (-1.60, s * .62, d + .825), "dark", bevel=0) for s in (-1, 0, 1)]; [m.box((.03, 1.9, .03), (x, 0, d + .825), "dark", bevel=0) for x in (-2.0, -1.05)]
        basket(m, -2.62, 0, d + .22, .78, 2.75, .46, 1); optic(m, .78, -.92, d + .80, .46, .52, .30); panorama(m, .46, .92, d + .80); cupola(m, -.30, -.62, d + .81, .40, shield=True); m.hatch((-.30, .66, d + .81), .32); m.machine_gun((.22, .78, d + .85), .95)
        m.smoke_tubes((.62, 1.60, d + .62), 4); aerial(m, -2.05, 1.18, d + .80, 2.4); aerial(m, -2.05, -1.18, d + .80, 1.7); m.cyl(.02, .5, (-1.95, 0, d + 1.05), "dark", seg=5); m.box((.10, .10, .10), (-1.95, 0, d + 1.32), "dark", bevel=0); roof_flash(m, -1.52, d + .826, .72, .95); flash(m, -.75, 1.735, d + .46, .5, .24, 0); m.number("214", -1.95, 1.545, d + .52)
        with m.part("gun", (1.75, 0, d + .46)): m.box((.55, .92, .54), (1.98, 0, d + .46), "camo2", bevel=.06); m.box((.35, .50, .40), (2.36, 0, d + .47), "camo2", bevel=.08); m.cyl(.045, .26, (2.36, .33, d + .50), "gunmetal", "x", seg=8); m.barrel(4.15, .098, (2.35, 0, d + .48)); m.box((.12, .10, .08), (6.35, 0, d + .62), "dark", bevel=0)

@model("tank_granit")
def granit(m, n):
    """Low round turret covered with reactive bricks, autoloader, fuel drums at the back."""
    L, W = 7.0, 3.56; d = tank_hull(m, L, W, h=.98, deck=1.24, nose=2.1, wheels=6, tw=.58, skirt=.46, vents="fans")
    bricks(m, L / 2 - .92, 0, 1.085, 3, 6, (.40, .44, .10), lean=8, step=(-.43, .47), rise=.058); bricks(m, 1.6, W / 2 + .02, .80, 3, 1, (.62, .10, .44), mirror=True, step=(-.68, 1)); m.box((1.7, .10, .035), (L / 2 - 1.95, 0, d + .06), "camo2", bevel=0)
    for s in (-1, 1): m.cyl(.29, 1.02, (-L / 2 - .28, s * .82, 1.24), "olive", "y", seg=18, bevel=.03); [m.cyl(.30, .04, (-L / 2 - .28, s * .82 + q, 1.24), "dark", "y", seg=18) for q in (-.3, .3)]
    m.cyl(.11, 2.7, (-L / 2 - .10, 0, .78), "wood", "y", seg=9)
    with m.part("turret", (.15, 0, d)):
        m.cyl(1.16, .10, (.15, 0, d + .04), "dark", seg=26); m.hull([(1.62, .55, .22, .10, d + .14, 2.6), (1.10, 1.24, .46, .10, d + .14, 2.6), (.10, 1.50, .60, .10, d + .14, 2.6), (-.85, 1.34, .55, .10, d + .14, 2.6), (-1.55, .92, .34, .10, d + .14, 2.8)], "camo", seg=22, fine=2, loc=(.15, 0, 0))
        for s in (-1, 1):
            for i, (a, rr) in enumerate(((14, 1.75), (31, 1.74), (48, 1.68), (66, 1.62))): t = math.radians(a) * s; m.box((.30, .47, .40), (.15 + math.cos(t) * rr, math.sin(t) * rr * .98, d + .36), "camo3", bevel=.03, rot=(0, 14, math.degrees(t))); m.box((.02, .40, .33), (.15 + math.cos(t) * (rr + .155), math.sin(t) * (rr + .155) * .98, d + .34), "camo2", bevel=0, rot=(0, 14, math.degrees(t)))
            bricks(m, .55, s * .62, d + .735, 2, 1, (.34, .34, .07), step=(-.38, 1)); m.crate((.85, .30, .38), (-1.05, s * 1.36, d + .36))
        m.cyl(.22, .95, (-1.62, 0, d + .52), "camo2", "y", seg=14, bevel=.03); basket(m, -1.75, 0, d + .16, .46, 1.7, .30, 2); cupola(m, -.22, -.58, d + .70, .40); m.hatch((-.12, .60, d + .69), .32); optic(m, .72, -.60, d + .56, .40, .50, .34)
        for s in (-1, 1): m.box((.22, .34, .30), (1.32, s * .52, d + .58), "gunmetal", bevel=.03); m.box((.02, .24, .20), (1.435, s * .52, d + .58), "red_lamp", bevel=0)
        m.smoke_tubes((.10, 1.52, d + .60), 5); aerial(m, -1.15, .85, d + .60, 2.0); m.cyl(.018, .55, (-1.05, -.35, d + .95), "dark", seg=5); roof_flash(m, -.88, d + .735, .50, .80); m.number("537", -1.05, 1.525, d + .36, .22)
        with m.part("gun", (1.45, 0, d + .40)): m.ball(.36, (1.62, 0, d + .40), "camo2", seg=14, scale=(1, 1.1, .8)); m.barrel(4.45, .096, (1.80, 0, d + .42))

@model("tank_ironwood")
def ironwood(m, n):
    """Arrow-shaped add-on armour in front of a square turret, large engine fans."""
    L, W = 7.5, 3.70; d = tank_hull(m, L, W, h=1.02, deck=1.38, nose=1.9, wheels=7, skirt=.58, vents="fans"); m.box((1.5, W * .95, .10), (L / 2 - 1.15, 0, h_at(L, 1.02, 1.38, 1.9, 1.15) + .06), "camo3", bevel=.03, rot=(0, 10.7, 0)); m.box((2.3, .09, .55), (1.85, W / 2 + .06, .78), "camo3", bevel=.03, mirror=True)
    with m.part("turret", (0, 0, d)):
        m.cyl(1.20, .10, (0, 0, d + .04), "dark", seg=28); m.plan([(1.45, .52), (1.18, 1.34), (-1.55, 1.40), (-2.25, 1.22), (-2.25, 0), (1.45, 0)], .74, (0, 0, d + .09), "camo", bevel=.04, top=.95, mirror=True)
        for s in (-1, 1): m.prism([(0, .10), (.95, .37), (0, .66)], 1.22, (1.32, s * .92, d + .08), "camo3", bevel=.02, rot=(0, 0, -s * 24)); m.box((1.9, .16, .52), (-.35, s * 1.50, d + .46), "camo3", bevel=.04, rot=(s * 5, 0, 0)); [m.box((.03, .18, .54), (-.35 + q, s * 1.505, d + .46), "dark", bevel=0, rot=(s * 5, 0, 0)) for q in (-.45, .15)]
        basket(m, -2.55, 0, d + .20, .62, 2.35, .46, 3); [m.box((.04, 1.9, .02), (-1.6 - i * .22, 0, d + .845), "dark", bevel=0) for i in range(3)]; optic(m, .62, -.86, d + .82, .48, .60, .34); panorama(m, .05, -.30, d + .82, 1.05); cupola(m, -.55, -.70, d + .82, .38, gun=False); m.hatch((-.62, .62, d + .82), .32); m.machine_gun((-.10, .72, d + .86), 1.05)
        m.smoke_tubes((-.85, 1.42, d + .72), 4); aerial(m, -2.0, 1.0, d + .82, 2.3); aerial(m, -2.0, -1.0, d + .82, 2.3); roof_flash(m, -1.32, d + .838, .50, .95); flash(m, -.05, 1.60, d + .48, .42, .24, 0); m.number("33", -1.92, 1.385, d + .48)
        with m.part("gun", (1.45, 0, d + .46)): m.box((.60, .74, .50), (1.70, 0, d + .46), "camo2", bevel=.06); m.cyl(.045, .3, (2.05, .28, d + .50), "gunmetal", "x", seg=8); m.barrel(4.6, .100, (2.0, 0, d + .47))

def h_at(L, h, deck, nose, back):
    """Height of the sloping front this far behind the nose."""
    return h + .03 + (deck - h - .03) * (back - .08) / (nose - .08)

@model("tank_civet")
def civet(m, n):
    """Light tank: small, narrow, quick; turret far back."""
    L, W = 6.2, 3.05; d = tank_hull(m, L, W, h=.90, deck=1.30, nose=2.1, wheels=6, tw=.48, skirt=.36, kit=False); m.box((1.2, 1.6, .05), (L / 2 - 1.25, 0, 1.17), "camo2", bevel=.02, rot=(0, 11, 0)); tools(m, .9, -W * .38, d); m.crate((.9, .34, .24), (.6, W * .38, d + .12))
    with m.part("turret", (-.45, 0, d)):
        m.cyl(1.0, .10, (-.45, 0, d + .04), "dark", seg=24); m.plan([(1.45, .34), (.72, 1.16), (-1.20, 1.14), (-1.65, .82), (-1.65, 0), (1.45, 0)], .62, (-.45, 0, d + .09), "camo", bevel=.04, top=.84, mirror=True); bricks(m, .52, 1.02, d + .40, 3, 1, (.44, .08, .36), mirror=True, step=(-.48, 1), turn=0)
        basket(m, -2.30, 0, d + .16, .50, 1.8, .36, 2); cupola(m, -.72, -.44, d + .72, .34); m.hatch((-.72, .46, d + .72), .29); optic(m, .28, .48, d + .70, .36, .40, .28); m.smoke_tubes((-.20, 1.08, d + .56), 4); aerial(m, -1.75, .65, d + .66, 2.0); roof_flash(m, -1.34, d + .725, .42, .80); m.number("81", -1.35, 1.10, d + .38, .22)
        with m.part("gun", (.80, 0, d + .38)): m.box((.42, .56, .42), (.98, 0, d + .38), "camo2", bevel=.06); m.barrel(3.65, .082, (1.15, 0, d + .40), brake=True)

@model("tank_oldguard")
def oldguard(m, n):
    """Post-war tank: egg-shaped turret, five big road wheels, logs and drums."""
    L, W = 6.6, 3.35; d = tank_hull(m, L, W, h=.96, deck=1.22, nose=1.35, wheels=5, tw=.58, skirt=None, rollers=0, kit=False)
    m.box((L * .82, .56, .03), (-.05, W / 2 - .30, .985), "camo2", bevel=0, mirror=True); m.crate((1.0, .44, .26), (-1.6, W * .405, 1.13), mirror=True); m.crate((.7, .42, .22), (.15, W * .405, 1.11), "olive"); tools(m, .3, -W * .40, 1.02); rope(m, -.6, 1.7, W * .47, 1.03); links(m, L / 2 - .62, 0, 1.16, 6, 90, 0)
    for s in (-1, 1): m.cyl(.27, .98, (-L / 2 - .24, s * .74, 1.20), "sheet_rust" if s > 0 else "olive", "y", seg=16, bevel=.03)
    m.cyl(.12, 2.9, (-L / 2 - .05, 0, .74), "wood", "y", seg=9)
    with m.part("turret", (.25, 0, d)):
        m.cyl(1.08, .10, (.25, 0, d + .03), "dark", seg=26); m.hull([(1.42, .42, .20, .10, d + .24, 2.1), (.95, .96, .46, .16, d + .24, 2.1), (.10, 1.28, .62, .16, d + .24, 2.1), (-.75, 1.12, .56, .16, d + .24, 2.1), (-1.40, .56, .30, .12, d + .24, 2.1)], "camo", seg=26, fine=3, loc=(.25, 0, 0))
        cupola(m, -.15, -.46, d + .80, .36); m.hatch((-.10, .48, d + .80), .30); m.box((.32, .34, .32), (1.22, -.50, d + .62), "gunmetal", bevel=.05); m.cyl(.13, .04, (1.39, -.50, d + .62), "lens", "x", seg=14); m.cyl(.16, .22, (-.62, 0, d + .84), "camo2", seg=12); m.cyl(.018, 1.6, (-.2, 1.13, d + .56), "steel", "x", seg=5, mirror=True); bags(m, -1.30, 0, d + .36, .5, 1.3, 1); aerial(m, -.90, .60, d + .62, 1.8); roof_flash(m, -.62, d + .838, .30, .62); m.number("19", .35, 1.285, d + .32, .30)
        with m.part("gun", (1.45, 0, d + .36)): m.ball(.34, (1.55, 0, d + .36), "camo2", seg=14); m.barrel(3.95, .088, (1.65, 0, d + .38), sleeve=False); m.cyl(.135, .50, (5.05, 0, d + .38), "camo2", "x", seg=14, bevel=.03)

@model("heavy_rampart")
def rampart(m, n):
    """Heaviest of the western school: thick modules, two active-defence launchers, very long gun."""
    L, W = 8.5, 4.15; d = tank_hull(m, L, W, h=1.14, deck=1.56, nose=2.0, wheels=7, tw=.70, skirt=.80); m.box((L * .74, .14, .72), (-.10, W / 2 + .12, .92), "camo3", bevel=.05, mirror=True); [m.box((.03, .16, .74), (-2.6 + i * 1.02, W / 2 + .125, .92), "dark", bevel=0, mirror=True) for i in range(6)]; bricks(m, L / 2 - 1.05, 0, 1.30, 3, 6, (.42, .54, .12), lean=10.5, step=(-.45, .57), rise=.085)
    with m.part("turret", (-.1, 0, d)):
        m.cyl(1.45, .12, (-.1, 0, d + .05), "dark", seg=30); m.plan([(2.35, .50), (1.45, 1.78), (-1.80, 1.84), (-2.85, 1.52), (-2.85, 0), (2.35, 0)], .88, (-.1, 0, d + .10), "camo", bevel=.05, top=.92, mirror=True); m.plan([(2.62, .50), (1.56, 1.94), (-.2, 1.98), (-.2, 1.40), (1.1, 1.3), (2.1, .42)], .62, (-.1, 0, d + .18), "camo3", bevel=.05, mirror=True, top=.96); m.box((1.7, .10, .60), (-1.45, 1.84, d + .52), "camo2", bevel=.03, mirror=True, rot=(6, 0, 0))
        basket(m, -3.25, 0, d + .26, .85, 3.0, .55, 4); optic(m, .95, -1.05, d + .98, .55, .60, .38); panorama(m, .55, 1.02, d + .98, 1.25); cupola(m, -.55, -.72, d + .99, .44, shield=True); m.hatch((-.55, .78, d + .99), .34); m.machine_gun((.05, .92, d + 1.02), 1.1); m.smoke_tubes((.65, 1.80, d + .84), 5); aerial(m, -2.6, 1.25, d + .98, 2.6); aerial(m, -2.6, -1.25, d + .98, 2.6)
        for s in (-1, 1): m.box((.62, .46, .30), (-1.55, s * 1.42, d + 1.12), "camo2", bevel=.05); m.cyl(.12, .46, (-1.30, s * 1.52, d + 1.30), "gunmetal", "y", seg=10); [m.cyl(.085, .42, (-1.36 + q, s * 1.66, d + 1.30), "dark", "y", seg=10) for q in (-.12, .12)]; m.box((.05, .34, .30), (.30, s * 1.62, d + 1.05), "radome", bevel=.02, rot=(0, 0, s * 40))
        roof_flash(m, -2.05, d + 1.00, .80, 1.10); flash(m, -1.45, 1.90, d + .52, .60, .30, 6); m.number("107", -2.45, 1.66, d + .62, .30)
        with m.part("gun", (2.1, 0, d + .54)): m.box((.70, 1.04, .62), (2.32, 0, d + .54), "camo2", bevel=.08); m.box((.45, .56, .46), (2.80, 0, d + .56), "camo2", bevel=.09); m.cyl(.05, .3, (2.80, .38, d + .58), "gunmetal", "x", seg=8); m.barrel(5.2, .122, (2.8, 0, d + .57), brake=True)

@model("heavy_monolith")
def monolith(m, n):
    """Assault tank with a high turret and a short gun of enormous calibre."""
    L, W = 8.4, 4.30; d = tank_hull(m, L, W, h=1.18, deck=1.55, nose=1.75, wheels=7, tw=.76, skirt=.62, vents="fans"); bricks(m, L / 2 - .95, 0, 1.33, 2, 7, (.44, .50, .14), lean=13, step=(-.48, .54), rise=.11); bricks(m, 2.6, W / 2 + .08, .96, 6, 1, (.78, .13, .56), mirror=True, step=(-.86, 1))
    with m.part("turret", (-.35, 0, d)):
        m.cyl(1.55, .14, (-.35, 0, d + .06), "dark", seg=30); m.plan([(1.75, .95), (1.25, 1.72), (-1.75, 1.76), (-2.25, 1.35), (-2.25, 0), (1.75, 0)], 1.25, (-.35, 0, d + .12), "camo", bevel=.08, top=.88, mirror=True)
        for s in (-1, 1): bricks(m, .75, s * 1.76, d + .50, 4, 1, (.60, .13, .44), step=(-.66, 1)); bricks(m, .75, s * 1.70, d + .98, 4, 1, (.60, .13, .40), step=(-.66, 1)); m.box((.14, .62, .85), (1.40, s * 1.02, d + .72), "camo3", bevel=.05, rot=(0, 0, s * 38))
        cupola(m, .15, .74, d + 1.38, .44, shield=True); m.hatch((-.35, -.78, d + 1.38), .36); optic(m, .75, -.70, d + 1.36, .50, .58, .38); basket(m, -2.85, 0, d + .30, .72, 2.7, .62, 2); m.cyl(.26, .20, (-1.35, .4, d + 1.46), "camo2", seg=16); m.smoke_tubes((.10, 1.66, d + 1.30), 6); aerial(m, -2.05, 1.15, d + 1.34, 2.6); aerial(m, -2.05, -1.15, d + 1.34, 2.0); links(m, -2.15, 0, d + .95, 5, 90); roof_flash(m, -1.45, d + 1.382, .80, 1.10, -.3); m.number("900", -1.75, 1.60, d + 1.24, .26)
        with m.part("gun", (1.3, 0, d + .72)): m.box((.60, 1.32, .92), (1.60, 0, d + .72), "camo2", bevel=.12); m.cyl(.46, .50, (2.05, 0, d + .74), "camo2", "x", seg=20, bevel=.06); m.cyl(.27, 2.5, (3.3, 0, d + .74), "camo2", "x", seg=20, r2=.24); [m.cyl(.30, .10, (q, 0, d + .74), "dark", "x", seg=20) for q in (2.6, 3.3, 4.0)]; m.cyl(.36, .72, (4.55, 0, d + .74), "gunmetal", "x", seg=20, bevel=.05); m.cyl(.21, .03, (4.92, 0, d + .74), "hole", "x", seg=18); m.box((.95, .34, .16), (2.5, 0, d + 1.10), "camo3", bevel=.04); m.mark("muzzle", (5.05, 0, d + .74))

@model("heavy_basalt")
def basalt(m, n):
    """Crew in the hull, a slim unmanned turret full of sensors on top."""
    L, W = 8.3, 4.05; d = tank_hull(m, L, W, h=1.10, deck=1.52, nose=2.5, wheels=7, tw=.66, skirt=.74); bricks(m, L / 2 - 1.30, 0, 1.305, 2, 5, (.55, .60, .11), lean=9.5, step=(-.58, .64), rise=.10); m.box((L * .42, .16, .66), (1.55, W / 2 + .13, .92), "camo3", bevel=.05, mirror=True); [m.box((L * .34, .03, .05), (-2.3, W / 2 + .10, .55 + i * .13), "dark", bevel=0, mirror=True) for i in range(5)]; m.hatch((L / 2 - 2.9, .72, d), .32); m.hatch((L / 2 - 2.9, -.72, d), .32)
    with m.part("turret", (-.6, 0, d)):
        m.cyl(1.30, .12, (-.6, 0, d + .05), "dark", seg=28); m.plan([(2.30, .30), (1.55, .98), (-1.2, 1.22), (-2.45, 1.05), (-2.45, 0), (2.30, 0)], .92, (-.6, 0, d + .10), "camo", bevel=.05, top=.80, mirror=True); m.plan([(2.05, .60), (1.25, 1.34), (-1.6, 1.46), (-1.6, 1.10), (1.0, .95), (1.7, .55)], .44, (-.6, 0, d + .12), "camo3", bevel=.04, mirror=True, top=.95)
        for i in range(5): m.cyl(.085, .62, (-.15 - i * .26, 1.42, d + .24), "gunmetal", "y", seg=10, mirror=True)
        for s in (-1, 1): m.box((.06, .40, .30), (.95, s * .82, d + .66), "radome", bevel=.02, rot=(0, -10, s * 38)); m.box((.40, .06, .30), (-1.5, s * 1.08, d + .66), "radome", bevel=.02, rot=(s * 10, 0, 0))
        panorama(m, -.65, .45, d + 1.00, 1.35); m.box((.50, .36, .34), (-1.05, -.42, d + 1.18), "camo2", bevel=.05); m.machine_gun((-.75, -.42, d + 1.24), 1.2); optic(m, .60, -.45, d + .96, .44, .52, .34); m.crate((.7, 1.9, .40), (-2.85, 0, d + .55)); aerial(m, -2.6, .75, d + .92, 2.3); m.cyl(.03, .9, (-2.3, -.60, d + 1.45), "dark", seg=5); m.box((.14, .14, .14), (-2.3, -.60, d + 1.92), "dark", bevel=0); roof_flash(m, -1.85, d + 1.028, .65, .95); m.number("46", -2.30, 1.045, d + .62, .26)
        with m.part("gun", (1.4, 0, d + .54)): m.box((.80, .74, .56), (1.70, 0, d + .54), "camo2", bevel=.08); m.box((.60, .42, .40), (2.25, 0, d + .56), "camo", bevel=.08); m.barrel(5.0, .115, (2.4, 0, d + .56))


# ---------------------------------------------------------------- carriers and scouts
def small_turret(m, x, z, gun_len=2.2, missiles=0, k=1.0, r=.045, twin=False, num=""):
    """Two-man turret with an automatic cannon, sights and, if wanted, missile boxes at the side."""
    with m.part("turret", (x, 0, z)):
        m.cyl(.86 * k, .08, (x, 0, z + .03), "dark", seg=22); m.plan([(1.10 * k, .30 * k), (.62 * k, .82 * k), (-.82 * k, .86 * k), (-1.22 * k, .60 * k), (-1.22 * k, 0), (1.10 * k, 0)], .58 * k, (x, 0, z + .07), "camo", bevel=.035, top=.80, mirror=True); m.plan([(1.16 * k, .34 * k), (.66 * k, .90 * k), (-.5 * k, .92 * k), (-.5 * k, .6 * k), (.5 * k, .55 * k)], .34 * k, (x, 0, z + .09), "camo3", bevel=.03, top=.94, mirror=True); t = z + .07 + .58 * k
        optic(m, x + .42 * k, -.34 * k, t - .02, .30, .36, .28, eyes=2); panorama(m, x - .05, .34 * k, t, .78); m.hatch((x - .46 * k, -.30 * k, t), .27); roof_flash(m, x - .78 * k, t + .008, .34 * k, .62 * k, .12); m.smoke_tubes((x + .05, .80 * k, z + .46 * k), 4); aerial(m, x - .95 * k, .42 * k, t - .04, 1.9)
        for i in range(missiles):
            cz = z + .30 + (i % 2) * .30; cy = -.98 * k - (i // 2) * .32; m.box((1.30, .28, .28), (x - .05, cy, cz), "camo2", bevel=.02); m.cyl(.105, .03, (x + .61, cy, cz), "dark", "x", seg=12); [m.box((.05, .30, .30), (x + q, cy, cz), "dark", bevel=0) for q in (-.45, .35)]
        if num: m.number(num, x - .70 * k, .80 * k, z + .30 * k, .22)
        with m.part("gun", (x + .86 * k, 0, z + .34 * k)):
            gx, gz = x + .90 * k, z + .35 * k; m.box((.42, .40, .34), (gx, 0, gz), "camo2", bevel=.05)
            for s in ((-1, 1) if twin else (0,)): m.cyl(r * 1.9, .55, (gx + .42, s * .14, gz + .01), "gunmetal", "x", seg=12); m.cyl(r, gun_len, (gx + .15 + gun_len / 2, s * .14, gz + .01), "gunmetal", "x", seg=10); m.cyl(r * 1.8, .24, (gx + .05 + gun_len, s * .14, gz + .01), "gunmetal", "x", seg=10); m.cyl(r * .8, .02, (gx + .18 + gun_len, s * .14, gz + .01), "hole", "x", seg=8)
            m.cyl(.022, .7, (gx + .5, .20 if not twin else 0, gz + .10), "gunmetal", "x", seg=6); m.mark("muzzle", (gx + .3 + gun_len, 0, gz + .01))

def side_kit(m, L, W, z, y=None):
    """Stowage along the sides of a carrier."""
    y = y or W * .47; m.crate((1.0, .28, .34), (-L * .22, y, z), mirror=True); bags(m, L * .04, y, z - .16, .95, .30, 1); jerry(m, -L * .40, y, z - .20, 2); rope(m, -.2, L * .24, y - .02, z + .22); tools(m, L * .10, -y, z + .10)

@model("ifv_tracked")
def warden(m, n):
    """Tracked infantry fighting vehicle: sloped sides, add-on plates, turret with cannon and two missiles."""
    L, W = 6.6, 3.30; m.tracks(L * .97, 1.0, .53, W / 2 - .27, wheels=6, skirt=.52); m.prism([(-L / 2 + .15, .48), (L / 2 - .95, .48), (L / 2 - .1, 1.0), (-L / 2, 1.0)], W - 1.16, (0, 0, 0), "camo2", bevel=.02)
    armour_box(m, L, W * .97, [(-L / 2, .95), (L / 2 - .22, .95), (L / 2 - .05, 1.08), (L / 2 - 1.95, 1.78), (-L / 2 + .20, 1.98), (-L / 2, 1.55)], taper=.84); m.box((1.5, .07, .52), (.6, W * .475, 1.33), "camo3", mirror=True, rot=(10, 0, 0), bevel=.02); m.box((1.5, .07, .52), (-.98, W * .475, 1.38), "camo3", mirror=True, rot=(10, 0, 0), bevel=.02); m.box((1.0, .07, .52), (-2.30, W * .475, 1.40), "camo3", mirror=True, rot=(10, 0, 0), bevel=.02)
    m.lamps(L / 2 - .34, 1.10, 1.23, .075, guard=True); m.box((1.0, W * .8, .05), (L / 2 - .82, 0, 1.36), "camo2", bevel=.01, rot=(0, 20.5, 0)); m.grille((1.0, .85, .05), (1.35, -.72, 1.83), 7); m.hatch((1.35, .72, 1.80), .29); m.cyl(.09, .5, (1.9, -1.33, 1.62), "burnt", "x", seg=10); m.box((.10, 1.7, 1.10), (-L / 2 - .02, 0, 1.18), "camo2", bevel=.03); m.box((.04, .7, .85), (-L / 2 - .09, .20, 1.18), "camo", bevel=.02); m.box((.05, .20, .10), (-L / 2 - .02, 1.30, 1.42), "red_lamp", bevel=0, mirror=True)
    m.crate((.85, .42, .34), (-2.55, 1.02, 2.10), mirror=True); bags(m, -1.95, 0, 1.96, .7, 1.4, 2); links(m, L / 2 - 1.15, 0, 1.52, 4, 90, 0); jerry(m, -L / 2 - .15, -1.15, .95, 1, 90); small_turret(m, -.25, 1.88, 2.35, missiles=2, k=1.12, num="52")

@model("ifv_wheeled")
def strider(m, n):
    """Eight-wheeled fighting vehicle with a boat-shaped nose."""
    L, W = 7.2, 2.95; [m.wheel(.58, .40, (x, W / 2 - .18, .58)) for x in (2.45, 1.10, -.85, -2.20)]; m.box((L * .8, W * .55, .34), (-.1, 0, .66), "dark", bevel=.03)
    armour_box(m, L, W * .92, [(-L / 2, .85), (-L / 2 + .15, .62), (L / 2 - 1.15, .60), (L / 2 - .02, 1.14), (L / 2 - .02, 1.26), (L / 2 - 1.95, 1.86), (-L / 2 + .12, 2.02), (-L / 2, 1.75)], taper=.82); [m.prism([(-.78, 0), (-.60, .30), (.60, .30), (.78, 0), (.70, 0), (.54, .23), (-.54, .23), (-.70, 0)], .44, (x, W / 2 - .18, 1.02), "camo2", bevel=0, mirror=True) for x in (2.45, 1.10, -.85, -2.20)]
    m.box((1.0, .05, .34), (.12, W * .455, 1.46), "camo3", bevel=.02, mirror=True, rot=(12, 0, 0)); m.box((1.3, .05, .34), (-1.60, W * .455, 1.48), "camo3", bevel=.02, mirror=True, rot=(12, 0, 0)); m.box((.62, .06, .62), (.95, W * .452, 1.36), "camo2", bevel=.02, mirror=True, rot=(12, 0, 0)); m.lamps(L / 2 - .42, 1.02, 1.36, .075, guard=True); m.box((.92, 1.7, .04), (L / 2 - .92, 0, 1.52), "camo2", bevel=.01, rot=(0, 17, 0)); m.hatch((1.55, .62, 1.86), .29); m.grille((.85, .80, .05), (1.55, -.62, 1.885), 6)
    m.cyl(.10, 1.05, (.45, -W * .47, 1.78), "burnt", "x", seg=12); m.cyl(.15, .70, (.45, -W * .47, 1.78), "dark", "x", seg=12); m.box((.10, 1.7, 1.12), (-L / 2 - .02, 0, 1.36), "camo2", bevel=.03); m.box((.05, .18, .10), (-L / 2 - .02, 1.12, 1.60), "red_lamp", bevel=0, mirror=True); m.cyl(.24, .16, (-L / 2 - .08, .9, .80), "gunmetal", "x", seg=10, mirror=True); m.crate((.80, .36, .30), (-2.55, 1.0, 2.16), mirror=True); bags(m, -1.85, 0, 2.02, .65, 1.4, 4); jerry(m, -3.15, 0, 2.02, 3); rope(m, -.5, 1.0, W * .40, 1.92); flash(m, -2.35, W * .462, 1.46, .40, .24, 12)
    small_turret(m, -.35, 1.96, 2.15, missiles=0, k=1.02, num="74")

@model("apc")
def packhorse(m, n):
    """Simple carrier on six wheels, open gunner's ring with shield."""
    L, W = 6.4, 2.75; [m.wheel(.60, .40, (x, W / 2 - .17, .60)) for x in (2.05, .05, -1.75)]; m.box((L * .8, W * .5, .32), (0, 0, .68), "dark", bevel=.03)
    armour_box(m, L, W * .92, [(-L / 2, .82), (L / 2 - .55, .78), (L / 2 - .02, 1.02), (L / 2 - .02, 1.34), (L / 2 - .95, 1.55), (L / 2 - 1.42, 2.12), (-L / 2 + .06, 2.12)], taper=.89); [m.prism([(-.80, 0), (-.62, .30), (.62, .30), (.80, 0), (.72, 0), (.55, .23), (-.55, .23), (-.72, 0)], .44, (x, W / 2 - .17, 1.04), "camo2", bevel=0, mirror=True) for x in (2.05, .05, -1.75)]
    for s in (-1, 1): m.box((.05, .92, .42), (L / 2 - 1.16, s * .50, 1.82), "dark", bevel=0, rot=(0, -50, 0)); m.box((.05, .80, .32), (L / 2 - 1.14, s * .50, 1.83), "glass", bevel=0, rot=(0, -50, 0)); m.box((.62, .05, .40), (1.10, s * W * .438, 1.80), "dark", bevel=0, rot=(s * 5, 0, 0)); m.box((.50, .06, .29), (1.10, s * W * .440, 1.80), "glass", bevel=0, rot=(s * 5, 0, 0)); m.box((.78, .05, 1.05), (1.10, s * W * .447, 1.40), "camo2", bevel=.02, rot=(s * 5, 0, 0)); [m.box((.34, .05, .20), (.10 - i * .85, s * W * .438, 1.80), "glass", bevel=0, rot=(s * 5, 0, 0)) for i in range(4)]
    m.box((.06, 1.2, .30), (L / 2 - .01, 0, 1.18), "dark", bevel=.02); [m.box((.05, 1.14, .025), (L / 2 + .03, 0, 1.08 + i * .07), "camo2", bevel=0) for i in range(4)]; m.lamps(L / 2 - .02, 1.02, 1.20, .09, guard=True); m.box((.24, W * .86, .24), (L / 2 + .08, 0, .88), "dark", bevel=.04); m.cyl(.13, .5, (L / 2 + .20, 0, .92), "gunmetal", "y", seg=10); m.box((.05, 1.5, 1.05), (-L / 2 + .0, 0, 1.45), "camo2", bevel=.02); m.wheel(.44, .24, (-L / 2 - .0, 0, 1.45), mirror=False) if False else m.cyl(.44, .22, (-L / 2 - .12, .35, 1.48), "rubber", "x", seg=18, bevel=.06); m.cyl(.24, .24, (-L / 2 - .12, .35, 1.48), "camo2", "x", seg=12)
    m.hatch((1.0, .58, 2.12), .28); m.hatch((-1.55, 0, 2.12), .34); bags(m, -2.55, 0, 2.12, .8, 1.7, 3); jerry(m, -.75, .92, 2.12, 2); tools(m, -.4, -1.02, 2.12); aerial(m, -2.95, 1.0, 2.08, 1.9); aerial(m, 1.35, -.95, 2.08, 1.6); roof_flash(m, -.80, 2.13, .45, .75, .15); m.number("68", -2.35, W * .44, 1.46, .26); m.cyl(.07, 1.1, (.1, -W * .44, 1.98), "burnt", "x", seg=8)
    with m.part("turret", (.35, 0, 2.14)):
        m.cyl(.56, .10, (.35, 0, 2.18), "dark", seg=20); m.cyl(.48, .04, (.35, 0, 2.23), "hole", seg=18)
        for a in (-52, 52, -100, 100, 180): t = math.radians(a); m.box((.05, .62, .44), (.35 + math.cos(t) * .60, math.sin(t) * .60, 2.44), "camo3", bevel=.015, rot=(0, -6, a))
        m.ball(.14, (.18, 0, 2.62), "tarp", seg=8); m.box((.26, .40, .34), (.16, 0, 2.38), "tarp", bevel=.08); m.machine_gun((.62, 0, 2.28), 1.25); m.box((.03, .42, .36), (.98, .30, 2.50), "camo3", bevel=.01); m.box((.03, .42, .36), (.98, -.30, 2.50), "camo3", bevel=.01); m.mark("muzzle", (2.35, 0, 2.52))

@model("scout_car")
def rover(m, n):
    """Wide patrol car: flat bonnet, slanted back, gunner behind a shield."""
    L, W = 4.9, 2.25; [m.wheel(.49, .34, (x, W / 2 - .12, .49)) for x in (1.62, -1.62)]; m.box((L * .86, W * .5, .28), (0, 0, .58), "dark", bevel=.03)
    m.prism([(-L / 2, .74), (L / 2 - .10, .74), (L / 2, .86), (L / 2 - .02, 1.10), (.98, 1.24), (.52, 1.80), (-.95, 1.84), (-L / 2, 1.22)], W * .90, (0, 0, 0), "camo", taper=.93, bevel=.04)
    for x in (1.62, -1.62): m.prism([(-.70, 0), (-.52, .34), (.52, .34), (.70, 0), (.62, 0), (.46, .27), (-.46, .27), (-.62, 0)], .40, (x, W / 2 - .15, .80), "camo2", bevel=0, mirror=True); m.cyl(.50, .10, (x, W * .432, .56), "hole", "y", seg=20, mirror=True)
    for s in (-1, 1):
        m.box((.04, .86, .46), (.765, s * .47, 1.52), "dark", bevel=0, rot=(0, -39.5, 0)); m.box((.04, .76, .37), (.785, s * .47, 1.525), "glass", bevel=0, rot=(0, -39.5, 0))
        for x, w in ((.10, .74), (-.72, .70)): m.box((w, .04, .84), (x, s * W * .452, 1.33), "camo2", bevel=.015, rot=(s * 4, 0, 0)); m.box((w * .84, .05, .32), (x, s * W * .440, 1.56), "glass", bevel=0, rot=(s * 4, 0, 0)); m.box((.13, .05, .04), (x - w * .30, s * W * .462, 1.26), "dark", bevel=0)
        m.box((.05, .30, .03), (.62, s * W * .50, 1.42), "dark", bevel=0); m.box((.07, .16, .24), (.60, s * W * .55, 1.48), "dark", bevel=.02)
    m.box((.05, 1.15, .28), (L / 2 + .0, 0, .97), "dark", bevel=.01); [m.box((.05, .05, .27), (L / 2 + .03, (i - 3) * .165, .97), "camo2", bevel=0) for i in range(7)]; m.lamps(L / 2 - .02, .80, .98, .085); m.box((.20, W * .92, .20), (L / 2 + .06, 0, .70), "dark", bevel=.03); m.cyl(.09, .7, (L / 2 + .12, 0, .72), "gunmetal", "y", seg=10); m.box((.95, 1.35, .03), (1.55, 0, 1.19), "camo2", bevel=.01, rot=(0, 5.5, 0)); m.grille((.42, .8, .04), (1.80, 0, 1.18), 5); m.cyl(.055, .95, (.92, -W * .45, 1.55), "dark", seg=8)
    bags(m, -1.75, 0, 1.38, .8, 1.5, 1); m.cyl(.40, .22, (-L / 2 - .10, -.25, 1.12), "rubber", "x", seg=18, bevel=.05); m.cyl(.22, .24, (-L / 2 - .10, -.25, 1.12), "camo2", "x", seg=10); jerry(m, -L / 2 - .10, .55, .84, 2, 90); m.box((.04, .14, .10), (-L / 2 + .0, .95, .95), "red_lamp", bevel=0, mirror=True); aerial(m, -2.1, .88, 1.30, 2.0); flash(m, -1.42, W * .452, 1.20, .30, .22); roof_flash(m, -.72, 1.85, .30, .9)
    with m.part("turret", (-.12, 0, 1.84)):
        m.cyl(.50, .08, (-.12, 0, 1.87), "dark", seg=20); m.box((.24, .40, .34), (-.28, 0, 2.08), "tarp", bevel=.08); m.ball(.13, (-.28, 0, 2.34), "olive", seg=8); m.machine_gun((.12, 0, 1.96), 1.1); m.box((.03, .42, .44), (.50, .31, 2.18), "camo3", bevel=.01, rot=(0, -6, 12)); m.box((.03, .42, .44), (.50, -.31, 2.18), "camo3", bevel=.01, rot=(0, -6, -12)); [m.box((.62, .03, .36), (-.12, s * .52, 2.10), "camo3", bevel=.01) for s in (-1, 1)]; m.mark("muzzle", (1.65, 0, 2.20))

@model("gun_truck")
def gun_truck(m, n):
    """Civilian pickup with a heavy machine gun bolted to the bed."""
    L, W = 5.0, 1.95; [m.wheel(.42, .28, (x, W / 2 - .09, .42)) for x in (1.62, -1.45)]; m.box((L * .9, W * .5, .2), (0, 0, .50), "dark", bevel=.02)
    m.prism([(-.48, .52), (L / 2 - .10, .50), (L / 2, .64), (L / 2 - .04, .98), (1.22, 1.10), (.62, 1.70), (-.40, 1.72), (-.48, 1.10)], W * .95, (0, 0, 0), "camo", taper=.90, bevel=.05); m.box((2.05, W * .94, .10), (-1.48, 0, .72), "camo2", bevel=0); m.box((2.05, .07, .46), (-1.48, W * .44, .92), "camo", bevel=.03, mirror=True); m.box((.07, W * .92, .46), (-2.49, 0, .92), "camo", bevel=.03)
    for x in (1.62, -1.45): m.prism([(-.60, 0), (-.44, .30), (.44, .30), (.60, 0), (.53, 0), (.39, .24), (-.39, .24), (-.53, 0)], .10, (x, W * .485, .66), "camo2", bevel=0, mirror=True); m.cyl(.45, .06, (x, W * .468, .50), "hole", "y", seg=18, mirror=True)
    m.box((.04, W * .76, .56), (.945, 0, 1.40), "glass", bevel=0, rot=(0, -45, 0))
    for s in (-1, 1): m.box((.66, .04, .36), (.12, s * W * .446, 1.42), "glass", bevel=0, rot=(s * 5, 0, 0)); m.box((.02, .03, .95), (-.28, s * W * .478, 1.0), "dark", bevel=0); m.box((.02, .03, .60), (.62, s * W * .478, .84), "dark", bevel=0); m.box((.12, .04, .03), (-.14, s * W * .485, 1.08), "chrome", bevel=0); m.box((.08, .18, .13), (.74, s * W * .53, 1.22), "dark", bevel=.02)
    m.box((.05, .95, .20), (L / 2 - .01, 0, .82), "dark", bevel=.01); [m.box((.04, .92, .025), (L / 2 + .02, 0, .76 + i * .06), "chrome", bevel=0) for i in range(3)]; m.lamps(L / 2 - .05, .74, .82, .08); m.box((.16, W * .96, .18), (L / 2 + .05, 0, .55), "dark", bevel=.04); m.box((.04, .10, .16), (-2.52, .80, .92), "red_lamp", bevel=0, mirror=True); [m.cyl(.025, .62, (-.52, s * .78, 1.42), "dark", seg=6) for s in (-1, 1)]; m.cyl(.025, 1.56, (-.52, 0, 1.76), "dark", "y", seg=6)
    m.crate((.42, .60, .28), (-.82, .55, .92), "olive"); bags(m, -.80, -.42, .78, .42, .8, 2); jerry(m, -2.22, .62, .77, 2, 90); m.box((.80, 1.1, .02), (1.75, 0, 1.075), "team2", bevel=0, rot=(0, 6, 0))
    with m.part("turret", (-1.52, 0, .78)):
        m.cyl(.40, .06, (-1.52, 0, .80), "dark", seg=16); m.cyl(.07, .95, (-1.52, 0, 1.25), "gunmetal", seg=10); [m.box((.05, .05, .62), (-1.52 + math.cos(a) * .19, math.sin(a) * .19, 1.02), "gunmetal", bevel=0, rot=(math.degrees(math.sin(a)) * -.5, math.degrees(math.cos(a)) * .5, 0)) for a in (.5, 2.6, 4.7)]
        m.box((.95, .16, .22), (-1.30, 0, 1.80), "gunmetal", bevel=.02); m.cyl(.06, .9, (-.42, 0, 1.82), "gunmetal", "x", seg=10); m.cyl(.034, 1.7, (.05, 0, 1.82), "gunmetal", "x", seg=8); m.cyl(.06, .16, (.88, 0, 1.82), "gunmetal", "x", seg=8); m.box((.30, .22, .32), (-1.28, .22, 1.72), "olive", bevel=.02); m.box((.04, .46, .62), (-.88, .33, 1.86), "camo2", bevel=.01, rot=(0, -8, 0)); m.box((.04, .46, .62), (-.88, -.33, 1.86), "camo2", bevel=.01, rot=(0, -8, 0)); [m.cyl(.02, .5, (-1.92, s * .13, 1.80), "dark", "x", seg=5) for s in (-1, 1)]; m.mark("muzzle", (1.05, 0, 1.82))

@model("scout_armoured")
def outrider(m, n):
    """Armoured scout: four large wheels, keel-shaped hull, sensor mast."""
    L, W = 5.5, 2.45; [m.wheel(.60, .40, (x, W / 2 - .15, .60)) for x in (1.72, -1.62)]; m.box((L * .75, W * .45, .30), (0, 0, .72), "dark", bevel=.03)
    m.prism([(-L / 2, .95), (-L / 2 + .55, .68), (L / 2 - .95, .68), (L / 2, 1.10), (L / 2 - .02, 1.20), (L / 2 - 1.55, 1.78), (-L / 2 + .50, 1.92), (-L / 2, 1.50)], W * .90, (0, 0, 0), "camo", taper=.74, bevel=.04)
    for s in (-1, 1): m.box((.05, .66, .30), (L / 2 - 1.36, s * .36, 1.70), "dark", bevel=0, rot=(0, -66, 0)); m.box((.05, .56, .22), (L / 2 - 1.35, s * .36, 1.715), "glass", bevel=0, rot=(0, -66, 0)); m.box((.60, .05, .72), (.55, s * W * .405, 1.34), "camo2", bevel=.02, rot=(s * 15, 0, 0)); m.box((.36, .05, .20), (.55, s * W * .392, 1.55), "glass", bevel=0, rot=(s * 15, 0, 0)); m.prism([(-.82, 0), (-.62, .32), (.62, .32), (.82, 0), (.74, 0), (.55, .25), (-.55, .25), (-.74, 0)], .44, (1.72, s * (W / 2 - .15), 1.04), "camo2", bevel=0); m.prism([(-.82, 0), (-.62, .32), (.62, .32), (.82, 0), (.74, 0), (.55, .25), (-.55, .25), (-.74, 0)], .44, (-1.62, s * (W / 2 - .15), 1.04), "camo2", bevel=0)
    m.lamps(L / 2 - .32, .86, 1.28, .075, guard=True); m.grille((.75, .95, .05), (-1.75, 0, 1.925), 6); m.crate((.70, .34, .28), (-.55, W * .435, 1.30), mirror=True); m.cyl(.06, 1.1, (-1.4, W * .37, 1.70), "burnt", "x", seg=8); m.box((.06, .9, .7), (-L / 2 + .06, 0, 1.24), "camo2", bevel=.02); m.cyl(.36, .20, (-L / 2 - .06, 0, 1.24), "rubber", "x", seg=16, bevel=.05); jerry(m, -2.35, .62, 1.62, 1); rope(m, -.2, .9, W * .36, 1.80); m.cyl(.035, 1.05, (-2.05, -.45, 2.4), "gunmetal", seg=8); m.box((.26, .44, .28), (-2.02, -.45, 3.02), "camo2", bevel=.03); m.cyl(.085, .03, (-1.88, -.36, 3.04), "lens", "x", seg=12); m.cyl(.06, .03, (-1.88, -.56, 3.04), "lens", "x", seg=10)
    small_turret(m, -.25, 1.84, 1.95, k=.90, num="21")


# ---------------------------------------------------------------- builders, haulers, special vehicles
@model("builder")
def builder(m, n):
    """Armoured bulldozer with a crane at the back."""
    L, W = 6.2, 3.35; m.tracks(4.9, 1.15, .58, W / 2 - .29, wheels=6, x=-.45, rollers=2); m.box((4.7, 2.15, .62), (-.45, 0, .92), "dark", bevel=.05); m.box((2.35, 1.65, 1.02), (.88, 0, 1.72), "yellow", bevel=.07); m.box((.08, 1.38, .78), (2.07, 0, 1.70), "dark", bevel=.01); [m.box((.06, 1.34, .04), (2.12, 0, 1.38 + i * .13), "yellow", bevel=0) for i in range(6)]
    for s in (-1, 1): m.box((1.2, .05, .60), (1.0, s * .84, 1.68), "dark", bevel=0); [m.box((.05, .06, .56), (.50 + i * .20, s * .85, 1.68), "yellow", bevel=0) for i in range(6)]; m.cyl(.07, 1.0, (.55, s * .55, 2.55), "burnt", seg=10) if s > 0 else m.cyl(.15, .42, (.62, -.5, 2.40), "dark", seg=14); m.box((3.6, .56, .05), (-.55, s * (W / 2 - .29), 1.21), "yellow", bevel=0); m.crate((.8, .42, .34), (-1.9, s * (W / 2 - .30), 1.41), "yellow")
    m.box((1.62, 1.72, .95), (-.98, 0, 1.70), "yellow", bevel=.05); m.box((1.50, 1.62, .95), (-1.0, 0, 2.55), "dark", bevel=.04, top=(.94, .94)); m.box((.05, 1.36, .70), (-.265, 0, 2.55), "glass", bevel=0); m.box((1.1, .05, .66), (-1.0, .80, 2.55), "glass", bevel=0, mirror=True); m.box((.05, 1.3, .62), (-1.74, 0, 2.55), "glass", bevel=0); [m.box((.09, .09, 1.0), (-1.0 + sx * .72, sy * .77, 2.55), "yellow", bevel=0) for sx in (-1, 1) for sy in (-1, 1)]; m.box((1.75, 1.82, .10), (-1.0, 0, 3.07), "yellow", bevel=.03); m.box((.8, .9, .02), (-1.0, 0, 3.13), "team", bevel=0); m.cyl(.09, .18, (-1.55, .62, 3.21), "hazard", seg=10); [m.box((.10, .24, .16), (-.20, s * .65, 3.02), "lamp", bevel=.02) for s in (-1, 1)]
    # curved blade, push arms, rams, ripper
    m.prism([(.02, .12), (.10, .02), (.24, .06), (.06, .42), (.02, .82), (.12, 1.18), (.34, 1.42), (.24, 1.46), (-.02, 1.24), (-.10, .82)], W * 1.10, (2.72, 0, .04), "gunmetal", bevel=.01); m.box((.06, W * 1.10, .16), (2.92, 0, .13), "steel", bevel=0); [m.box((.05, .30, .16), (2.70, (i - 5) * .33, 1.18), "band_yellow" if i % 2 else "band_black", bevel=0) for i in range(11)]
    for s in (-1, 1): m.box((2.7, .17, .28), (1.35, s * (W / 2 + .10), .66), "yellow", bevel=.03, rot=(0, 4, 0)); m.cyl(.085, 1.0, (1.95, s * .62, 1.42), "yellow", "x", seg=10, rot=(0, 26, 0)); m.cyl(.05, .8, (2.42, s * .62, 1.14), "chrome", "x", seg=8, rot=(0, 26, 0))
    with m.part("turret", (-2.45, 0, 1.4)):
        m.cyl(.52, .55, (-2.45, 0, 1.50), "yellow", seg=18, bevel=.03); m.cyl(.60, .10, (-2.45, 0, 1.24), "dark", seg=18)
        with m.part("arm", (-2.45, 0, 1.85)): m.box((.5, .42, .5), (-2.45, 0, 1.95), "yellow", bevel=.04); m.box((3.4, .24, .30), (-.90, 0, 3.35), "yellow", bevel=.03, rot=(0, -4, 0)); m.box((.30, .26, 1.5), (-2.48, 0, 2.70), "yellow", bevel=.03); m.box((2.2, .17, .20), (1.6, 0, 3.52), "dark", bevel=.02, rot=(0, -4, 0)); m.cyl(.07, 1.7, (-1.9, 0, 2.75), "chrome", "x", seg=8, rot=(0, -48, 0)); m.cyl(.022, 1.5, (2.62, 0, 2.85), "wire", seg=5); m.box((.22, .20, .28), (2.62, 0, 2.02), "band_yellow", bevel=.04); m.cyl(.05, .20, (2.62, 0, 1.82), "gunmetal", seg=8)

@model("hauler")
def hauler(m, n):
    """Army lorry with drop sides."""
    L, W = 7.0, 2.5; truck(m, L, W, (2.35, -1.15, -2.45), r=.58, deck=1.15); cab(m, L / 2, W, 1.72, 1.85, 1.10); m.box((4.55, W, .12), (-1.18, 0, 1.24), "camo2", bevel=.01)
    for s in (-1, 1): m.box((4.5, .06, .66), (-1.18, s * W * .49, 1.63), "camo", bevel=.015); [m.box((.10, .10, .78), (-3.38 + i * 1.10, s * W * .505, 1.62), "camo2", bevel=0) for i in range(5)]; [m.box((4.45, .02, .03), (-1.18, s * W * .505, 1.42 + k * .21), "camo2", bevel=0) for k in range(3)]; flash(m, -1.75, W * .508, 1.64, .55, .30) if s > 0 else None
    m.box((.06, W * .96, .66), (-3.42, 0, 1.63), "camo", bevel=.015); m.box((.08, W * .96, 1.15), (1.05, 0, 1.86), "camo2", bevel=.02); m.cyl(.45, .24, (1.28, .30, 1.90), "rubber", "x", seg=18, bevel=.05)
    with m.part("cargo", (-1.2, 0, 1.3)):
        for x, y, z, c in ((-2.75, .55, 1.70, "wood"), (-2.75, -.55, 1.70, "olive"), (-1.65, .55, 1.70, "olive"), (-1.65, -.55, 1.70, "wood"), (-.50, .55, 1.70, "box_red"), (-.50, -.55, 1.70, "wood"), (-2.2, 0, 2.52, "olive"), (.35, 0, 1.70, "olive")): m.crate((.98, .98, .80), (x, y, z), c)

@model("hauler_heavy")
def hauler_heavy(m, n):
    """Mining lorry: giant wheels, V-shaped body, cab at the side."""
    L, W = 7.8, 3.4; [m.wheel(.88, .62, (x, W / 2 - .30, .88), hub="yellow") for x in (2.55, -.95, -2.75)]; [m.cyl(.13, W - .6, (x, 0, .88), "dark", "y", seg=10) for x in (2.55, -.95, -2.75)]; [m.box((7.0, .22, .42), (-.1, s * .52, 1.30), "dark", bevel=.03) for s in (-1, 1)]
    m.box((1.9, W * .92, .16), (2.75, 0, 1.92), "yellow", bevel=.03); m.box((1.6, 1.2, 1.0), (2.9, -.72, 1.45), "yellow", bevel=.06); m.box((.08, 2.0, .92), (3.75, 0, 1.38), "dark", bevel=.02); [m.box((.05, 1.95, .04), (3.80, 0, 1.02 + i * .15), "yellow", bevel=0) for i in range(6)]; m.box((.26, W * .96, .34), (3.82, 0, .82), "yellow", bevel=.05); m.lamps(3.90, 1.30, 1.10, .11)
    m.box((1.45, 1.35, 1.35), (2.75, .82, 2.66), "yellow", bevel=.05); m.box((.05, 1.15, .72), (3.49, .82, 2.82), "glass", bevel=0); m.box((1.05, .05, .66), (2.78, 1.50, 2.82), "glass", bevel=0); m.box((1.05, .05, .66), (2.78, .14, 2.82), "glass", bevel=0); [m.box((.04, .04, .9), (2.0 + i * .85, -W * .45, 2.44), "yellow", bevel=0) for i in range(3)]; m.box((1.8, .04, .04), (2.85, -W * .45, 2.88), "yellow", bevel=0); m.cyl(.32, .55, (2.55, -.75, 2.25), "dark", seg=16); m.cyl(.08, 1.1, (2.0, -.40, 2.55), "burnt", seg=10); m.box((.9, .20, .06), (3.45, -1.15, 1.70), "dark", bevel=0, rot=(0, 48, 0))
    m.prism([(-3.95, .55), (-3.0, .18), (1.25, 0), (1.70, .95), (3.35, 1.58), (3.35, 1.70), (1.55, 1.55), (-4.15, 1.42)], W * .98, (0, 0, 1.68), "yellow", bevel=.03, taper=1.0); [m.box((.14, .12, 1.30), (-3.4 + i * 1.02, W * .497, 2.42), "yellow", bevel=.02, mirror=True, rot=(0, 5, 0)) for i in range(5)]; m.box((4.9, W * .84, .10), (-1.30, 0, 3.12), "hole", bevel=0, rot=(0, 1.2, 0)); flash(m, -1.95, W * .492, 2.62, .80, .42); [m.cyl(.09, 1.1, (.6, s * .55, 1.50), "chrome", seg=8, rot=(0, -24, 0)) for s in (-1, 1)]
    with m.part("cargo", (-1.3, 0, 3.05)): m.hull([(1.45, 1.1, .20, .1, 3.10, 2.2), (.4, 1.30, .72, .1, 3.10, 2.2), (-1.4, 1.34, .84, .1, 3.10, 2.2), (-3.0, 1.26, .62, .1, 3.10, 2.2), (-3.9, .95, .15, .1, 3.10, 2.2)], "rock", seg=16, fine=2); [m.ball(.30 + .08 * (i % 3), (-3.2 + i * .52, ((i * 5) % 7 - 3) * .27, 3.62 + .10 * (i % 2)), "rock", seg=7, scale=(1, .9, .7)) for i in range(8)]

@model("hauler_light")
def hauler_light(m, n):
    """Small two-axle lorry with a canvas-strapped load."""
    L, W = 5.4, 2.05; truck(m, L, W, (1.75, -1.55), r=.46, deck=.92, tw=.32, tank=False); cab(m, L / 2, W, 1.52, 1.60, .84, hatch=False, stack=False); m.box((3.45, W, .10), (-.94, 0, 1.0), "camo2", bevel=.01)
    for s in (-1, 1): m.box((3.4, .05, .38), (-.94, s * W * .49, 1.24), "camo", bevel=.01); [m.box((.07, .08, .46), (-2.58 + i * .82, s * W * .505, 1.23), "camo2", bevel=0) for i in range(5)]
    m.box((.05, W * .96, .38), (-2.64, 0, 1.24), "camo", bevel=.01); m.box((.06, W * .92, .85), (.78, 0, 1.45), "camo2", bevel=.01); flash(m, -1.0, W * .506, 1.25, .50, .22); m.cyl(.20, .9, (.2, -W / 2 + .30, .60), "olive", "x", seg=12)
    with m.part("cargo", (-.95, 0, 1.06)):
        for x, y, z, c in ((-2.05, .45, 1.44, "wood"), (-2.05, -.45, 1.44, "olive"), (-1.10, .45, 1.44, "olive"), (-1.10, -.45, 1.44, "wood"), (-.12, 0, 1.44, "box_red"), (-1.55, 0, 2.12, "olive")): m.crate((.84, .84, .68), (x, y, z), c)

@model("ew_truck")
def ew_truck(m, n):
    """Electronic warfare: a cabin full of transmitters, a forest of antennas, a turning array."""
    L, W = 7.0, 2.5; truck(m, L, W, (2.35, -1.05, -2.35), r=.58, deck=1.15); cab(m, L / 2, W, 1.72, 1.85, 1.10); m.box((4.3, W, 1.95), (-1.25, 0, 2.25), "camo", bevel=.05); m.box((4.34, W + .04, .10), (-1.25, 0, 1.36), "camo2", bevel=0)
    for s in (-1, 1): m.box((.85, .05, 1.45), (-2.55, s * W * .502, 2.15), "camo2", bevel=.015); m.box((.10, .06, .05), (-2.25, s * W * .512, 2.10), "dark", bevel=0); [m.box((.55, .05, .36), (-1.40 + i * .75, s * W * .502, 2.72), "dark", bevel=0) for i in range(3)]; [m.box((.52, .06, .03), (-1.40 + i * .75, s * W * .505, 2.60 + k * .08), "camo", bevel=0) for i in range(3) for k in range(4)]; flash(m, -.30, W * .507, 2.05, .55, .30) if s > 0 else None
    m.box((.05, 1.0, 1.5), (-3.41, 0, 2.15), "camo2", bevel=.02); m.box((.6, 1.0, .05), (-3.65, 0, 1.12), "dark", bevel=0, rot=(0, -30, 0)); [m.box((.62, .52, .30), (-2.85 + i * .78, -.82, 3.36), "box_grey", bevel=.03) for i in range(3)]; [m.cyl(.20, .04, (-2.85 + i * .78, -.82, 3.52), "dark", seg=12) for i in range(3)]
    for x, y, h in ((.65, .95, 2.6), (.65, -.95, 2.2), (-3.15, .95, 2.6), (-3.15, -.45, 1.6)): aerial(m, x, y, 3.22, h)
    for x, y in ((.15, .55), (.15, -.35)): m.cyl(.05, .75, (x, y, 3.55), "steel", seg=8); m.cyl(.26, .20, (x, y, 3.95), "radome", seg=16, bevel=.04)
    m.cyl(.13, .9, (-1.35, .45, 3.62), "steel", seg=12); [m.cyl(.05, .95, (q, W * .46, .62), "steel", seg=8, mirror=True) for q in (.55, -3.2)]
    with m.part("spinner", (-1.35, .45, 4.05)):
        m.box((.34, .5, .34), (-1.35, .45, 4.20), "camo2", bevel=.04); m.box((.16, 2.5, 1.0), (-1.25, .45, 4.80), "camo", bevel=.03); m.box((.03, 2.4, .9), (-1.155, .45, 4.80), "dark", bevel=0)
        for i in range(9):
            for k in range(3): m.box((.10, .16, .20), (-1.10, .45 - 1.06 + i * .265, 4.50 + k * .30), "radome_light", bevel=.01)

@model("convoy_truck")
def convoy_truck(m, n):
    """Civilian road train with a sea container: the trade that is worth protecting or attacking."""
    W = 2.4; x = 4.6
    for q in (3.65, .75): m.wheel(.50, .32 if q > 3 else .56, (q, W / 2 - (.18 if q > 3 else .28), .50), hub="chrome")
    for q in (-2.6, -3.75, -4.9): m.wheel(.50, .56, (q, W / 2 - .28, .50), hub="steel")
    [m.box((4.6, .12, .24), (2.4, s * .42, .84), "dark", bevel=.01) for s in (-1, 1)]; [m.box((8.6, .13, .30), (-1.75, s * .42, 1.08), "box_grey", bevel=.01) for s in (-1, 1)]
    # cab with sleeper and wind deflector
    m.prism([(-2.15, 0), (-.05, 0), (.05, .35), (.02, 1.15), (-.20, 1.92), (-.48, 2.30), (-2.15, 2.42)], W, (x, 0, .72), "tank_white", taper=.97, bevel=.08); m.prism([(-2.1, 0), (-.62, 0), (-1.35, .62), (-2.1, .68)], W * .86, (x, 0, 3.05), "tank_white", bevel=.06, taper=.90); m.box((.05, W * .84, .72), (x - .10, 0, 2.18), "dark", bevel=0, rot=(0, -16, 0)); m.box((.05, W * .78, .64), (x - .08, 0, 2.18), "glass", bevel=0, rot=(0, -16, 0)); m.box((.05, W * .72, .50), (x + .05, 0, 1.30), "dark", bevel=.02); [m.box((.05, W * .70, .04), (x + .08, 0, 1.12 + i * .10), "chrome", bevel=0) for i in range(5)]; m.box((.26, W * 1.0, .42), (x + .08, 0, .66), "box_grey", bevel=.07); m.lamps(x + .22, W * .38, .70, .11)
    for s in (-1, 1): m.box((.72, .05, .62), (x - .72, s * W * .492, 2.15), "glass", bevel=0); [m.box((.02, .05, 1.9), (x + q, s * W * .498, 1.72), "dark", bevel=0) for q in (-1.16, -.26)]; m.box((.12, .05, .04), (x - 1.05, s * W * .505, 1.62), "dark", bevel=0); m.box((2.1, .04, .16), (x - 1.08, s * W * .502, 1.18), "team2", bevel=0); m.box((.10, .20, .52), (x - .02, s * W * .58, 2.35), "dark", bevel=.02); m.cyl(.26, 1.2, (2.1, s * .92, .78), "chrome", "x", seg=16, bevel=.03); m.cyl(.07, 1.5, (2.32, s * .98, 2.35), "chrome", seg=10); [m.box((.14, .10, .06), (x - .55 - i * 0, s * (.35 + i * .35), 3.12), "band_yellow", bevel=0) for i in range(2)]
    m.prism([(-.62, 0), (-.46, .22), (.46, .22), (.62, 0), (.54, 0), (.40, .16), (-.40, .16), (-.54, 0)], .36, (3.65, W / 2 - .18, .92), "dark", bevel=0, mirror=True)
    # container
    c = "box_red"; m.box((7.6, W + .04, 2.5), (-1.95, 0, 2.50), c, bevel=.02); [m.box((7.66, .12, .13), (-1.95, s * W * .485, q), "dark", bevel=0) for s in (-1, 1) for q in (1.28, 3.74)]; [m.box((.13, .13, 2.5), (-1.95 + sx * 3.77, sy * W * .485, 2.5), "dark", bevel=0) for sx in (-1, 1) for sy in (-1, 1)]; [m.cyl(.025, 2.3, (-5.79, t, 2.5), "steel", seg=6) for t in (-.75, -.30, .30, .75)]; m.box((.03, .03, 2.3), (-5.78, 0, 2.5), "dark", bevel=0); m.box((2.2, .02, .75), (-1.6, W * .512, 2.65), "team2", bevel=0, mirror=True); [m.box((.05, .22, .12), (-6.02, s * .95, 1.02), "red_lamp", bevel=0) for s in (-1, 1)]; m.box((.08, W * .94, .14), (-5.95, 0, .92), "band_yellow", bevel=0); [m.cyl(.07, .75, (.6, s * .75, .62), "steel", seg=8) for s in (-1, 1)]; m.box((4.0, .05, .34), (-.8, W * .46, .82), "box_grey", bevel=0, mirror=True) if False else None


# ---------------------------------------------------------------- artillery
def recoil(m, x, z, L=1.6, r=.075): [m.cyl(r, L, (x, s * r * 2.1, z), "camo2", "x", seg=10, bevel=.01) for s in (-1, 1)]; [m.cyl(r * .55, L * 1.3, (x + L * .2, s * r * 2.1, z), "chrome", "x", seg=8) for s in (-1, 1)]

def spade(m, x, W, z=.75): m.box((.12, W, .78), (x, 0, z), "camo2", bevel=.03, rot=(0, -10, 0)); [m.box((.55, .14, .16), (x + .32, s * W * .32, z + .22), "gunmetal", bevel=.02, rot=(0, 14, 0)) for s in (-1, 1)]; [m.box((.16, .12, .24), (x - .05, (i - 2) * W * .22, z - .46), "gunmetal", bevel=0) for i in range(5)]

@model("mortar_carrier")
def mortar(m, n):
    """Tracked carrier, open at the top, with a heavy automatic mortar."""
    L, W = 5.8, 3.0; m.tracks(L * .97, .98, .48, W / 2 - .25, wheels=5, skirt=.48, rollers=0); m.prism([(-L / 2 + .1, .48), (L / 2 - .85, .48), (L / 2 - .08, .98), (-L / 2, .98)], W - 1.05, (0, 0, 0), "camo2", bevel=.02)
    m.prism([(-L / 2, .94), (L / 2 - .15, .94), (L / 2 - .04, 1.06), (L / 2 - 1.35, 1.78), (.55, 1.82), (.55, 1.30), (-L / 2 + .25, 1.30), (-L / 2 + .25, 1.10), (-L / 2, 1.10)], W * .96, (0, 0, 0), "camo", taper=.93, bevel=.03); m.box((3.15, .13, .80), (-1.20, W * .435, 1.45), "camo", bevel=.03, mirror=True); m.box((.12, W * .86, .60), (-L / 2 + .14, 0, 1.38), "camo2", bevel=.03); m.box((3.0, W * .78, .05), (-1.18, 0, 1.22), "dark", bevel=0)
    m.lamps(L / 2 - .30, 1.02, 1.18, .075, guard=True); m.hatch((1.05, .62, 1.82), .29); m.grille((.85, .80, .05), (1.05, -.60, 1.85), 6); links(m, L / 2 - .78, 0, 1.46, 4, 90); side_kit(m, L, W, 1.62, W * .53); aerial(m, .70, -1.15, 1.80, 2.0); roof_flash(m, .72, 1.83, .22, 1.3); m.number("15", -.4, W * .503, 1.42, .26)
    for i in range(6): m.cyl(.075, .62, (-2.45 + (i % 3) * .20, .95 if i < 3 else -.95, 1.56), "olive", seg=10); m.cyl(.05, .12, (-2.45 + (i % 3) * .20, .95 if i < 3 else -.95, 1.92), "band_yellow", seg=8, r2=.02)
    with m.part("turret", (-1.0, 0, 1.24)):
        m.cyl(.92, .12, (-1.0, 0, 1.31), "dark", seg=24); m.box((.55, .16, .85), (-1.15, .46, 1.72), "camo2", bevel=.04, mirror=True); m.box((.45, .5, .42), (-1.70, 0, 1.58), "camo2", bevel=.05); m.box((.26, .30, .26), (-.80, .62, 1.90), "gunmetal", bevel=.03)
        with m.part("gun", (-1.12, 0, 1.95)): m.box((.75, .44, .40), (-1.25, 0, 1.95), "camo2", bevel=.05); m.cyl(.125, 2.15, (.05, 0, 1.97), "gunmetal", "x", seg=16); m.cyl(.155, .45, (-.70, 0, 1.97), "camo2", "x", seg=16); m.cyl(.15, .12, (1.08, 0, 1.97), "gunmetal", "x", seg=16); m.cyl(.095, .02, (1.15, 0, 1.97), "hole", "x", seg=14); recoil(m, -.55, 1.76, .8, .05); m.mark("muzzle", (1.35, 0, 1.97))

@model("howitzer_tracked")
def thunderhead(m, n):
    """Self-propelled howitzer: a house-sized turret and a very long barrel resting in its clamp."""
    L, W = 7.8, 3.50; d = tank_hull(m, L, W, h=1.05, deck=1.50, nose=2.0, wheels=7, tw=.55, skirt=.40, kit=False); spade(m, -L / 2 - .25, 2.5); [m.box((.10, .10, 1.05), (L / 2 - 1.75, s * .34, d + .42), "camo2", bevel=0, rot=(s * -15, 0, 0)) for s in (-1, 1)]; m.box((.12, .52, .10), (L / 2 - 1.75, 0, d + .92), "camo2", bevel=.02); tools(m, 1.6, -W * .40, d); rope(m, .4, 2.4, W * .44, d + .03)
    with m.part("turret", (-1.1, 0, d)):
        m.cyl(1.40, .10, (-1.1, 0, d + .04), "dark", seg=28); m.plan([(1.90, .90), (1.45, 1.64), (-2.15, 1.70), (-2.15, 0), (1.90, 0)], 1.50, (-1.1, 0, d + .09), "camo", bevel=.05, top=.91, mirror=True); t = d + 1.59
        for s in (-1, 1): m.box((.85, .06, 1.0), (-.75, s * 1.62, d + .82), "camo2", bevel=.02, rot=(s * 4.5, 0, 0)); m.box((.10, .07, .05), (-.45, s * 1.66, d + .85), "dark", bevel=0); m.crate((1.0, .26, .55), (-1.95, s * 1.70, d + .78)); m.box((.03, .05, .95), (-1.38, s * 1.655, d + .8), "dark", bevel=0); [m.box((.05, .03, .05), (.10, s * 1.55, d + .35 + i * .28), "dark", bevel=0) for i in range(4)]
        m.crate((.65, 2.6, .85), (-3.62, 0, d + .72)); [m.box((.04, 1.0, .03), (-1.9 + i * .3, 0, t + .01), "dark", bevel=0) for i in range(3)]; cupola(m, -.40, -.78, t, .38); m.hatch((-.40, .78, t), .32); optic(m, .35, .85, t - .05, .40, .46, .30); m.smoke_tubes((.30, 1.52, d + 1.32), 4); aerial(m, -2.95, 1.25, t - .04, 2.5); aerial(m, -2.95, -1.25, t - .04, 2.5); bags(m, -2.6, 0, t, .7, 1.8, 3); roof_flash(m, -1.45, t + .008, .75, 1.1); m.number("301", -1.15, 1.625, d + 1.22, .30)
        with m.part("gun", (.75, 0, d + .80)): m.box((.65, 1.05, .85), (.80, 0, d + .80), "camo2", bevel=.09); m.box((.50, .62, .55), (1.25, 0, d + .82), "camo2", bevel=.08); recoil(m, 1.95, d + 1.10, 1.5, .08); m.barrel(5.7, .118, (1.2, 0, d + .84), sleeve=False, brake=True); m.cyl(.20, .85, (3.85, 0, d + .84), "camo2", "x", seg=16, bevel=.04); [m.cyl(.150, .05, (q, 0, d + .84), "dark", "x", seg=14) for q in (2.6, 3.3, 4.5)]

@model("howitzer_wheeled")
def drumfire(m, n):
    """Lorry with a long howitzer at the back that drops its spade before it fires."""
    L, W = 8.2, 2.55; truck(m, L, W, (2.95, 1.55, -1.75, -3.05), r=.60, deck=1.20); cab(m, L / 2, W, 1.42, 2.1, 1.06, armoured=True); m.box((4.9, W * .96, .16), (-1.55, 0, 1.30), "camo2", bevel=.02); m.crate((.95, W * .94, .95), (1.25, 0, 1.86)); m.crate((.75, .5, .55), (.35, .92, 1.66), mirror=True); spade(m, -L / 2 - .15, 1.9, .85); [m.cyl(.09, 1.0, (.55, s * W * .46, .72), "steel", seg=10) for s in (-1, 1)]; flash(m, 1.25, W * .482, 1.92, .50, .30); m.number("62", 1.25, W * .482, 2.20, .22) if False else None
    with m.part("turret", (-1.95, 0, 1.38)):
        m.cyl(.92, .20, (-1.95, 0, 1.48), "dark", seg=24); m.box((1.35, .20, 1.50), (-1.95, .55, 2.28), "camo", bevel=.05, mirror=True, top=(.7, 1)); m.box((.8, .45, .55), (-2.45, .95, 1.90), "camo2", bevel=.05); m.box((.34, .34, .40), (-1.45, .92, 2.20), "gunmetal", bevel=.04); m.box((.6, .5, .08), (-2.15, -.98, 1.72), "dark", bevel=.02); m.box((.10, .5, .5), (-2.45, -.98, 1.98), "dark", bevel=.02)
        with m.part("gun", (-1.95, 0, 2.86)): m.box((1.7, .56, .50), (-2.15, 0, 2.86), "camo2", bevel=.06); m.box((.45, .66, .62), (-2.90, 0, 2.86), "gunmetal", bevel=.05); recoil(m, -.70, 3.14, 1.6, .085); m.box((2.4, .34, .16), (-.55, 0, 2.66), "camo2", bevel=.03); m.barrel(5.7, .112, (-1.4, 0, 2.88), sleeve=False, brake=True); [m.cyl(.142, .05, (q, 0, 2.88), "dark", "x", seg=14) for q in (.7, 1.7, 2.8)]
    [m.box((.10, .10, 1.0), (1.95, s * .30, 2.55), "camo2", bevel=0, rot=(s * -13, 0, 0)) for s in (-1, 1)] if False else None

@model("siege_gun")
def landslide(m, n):
    """Gigantic gun on an open carriage. Everything about it is barrel."""
    L, W = 8.2, 3.55; m.tracks(L * .985, 1.12, .64, W / 2 - .32, wheels=7, rollers=4); m.prism([(-L / 2 + .2, .50), (L / 2 - .9, .50), (L / 2 - .1, 1.0), (L / 2 - .1, 1.12), (-L / 2, 1.12)], W - 1.34, (0, 0, 0), "camo2", bevel=.03); m.box((L * .90, .62, .05), (-.05, W / 2 - .32, 1.17), "camo2", bevel=0, mirror=True)
    m.prism([(1.55, 1.10), (L / 2 - .05, 1.10), (L / 2, 1.24), (L / 2 - .75, 1.98), (1.55, 2.04)], W * .97, (0, 0, 0), "camo", taper=.93, bevel=.04); [m.box((.05, .62, .32), (L / 2 - .46, s * .72, 1.68), "dark", bevel=0, rot=(0, -45, 0)) for s in (-1, 1)]; [m.box((.05, .54, .24), (L / 2 - .44, s * .72, 1.69), "glass", bevel=0, rot=(0, -45, 0)) for s in (-1, 1)]; m.hatch((2.55, .85, 2.02), .32); m.hatch((2.55, -.85, 2.02), .32); m.lamps(L / 2 - .12, 1.30, 1.34, .085, guard=True); m.crate((1.3, .55, .42), (-.2, W * .41, 1.42), mirror=True); m.crate((1.1, .50, .36), (1.0 - 2.6, W * .41, 1.40), mirror=True); spade(m, -L / 2 - .35, 3.1, .80); roof_flash(m, 1.95, 2.05, .40, 1.5); m.number("203", 2.6, W * .478, 1.55, .32); aerial(m, 1.75, 1.35, 2.0, 2.4)
    with m.part("turret", (-1.05, 0, 1.18)):
        m.cyl(1.05, .16, (-1.05, 0, 1.26), "dark", seg=26); m.prism([(-1.45, 0), (.95, 0), (.55, 1.05), (.10, 1.40), (-.55, 1.35)], .22, (-1.05, .68, 1.34), "camo", bevel=.04, mirror=True); m.box((.60, .42, .60), (-1.55, 1.05, 1.70), "camo2", bevel=.05); m.box((.5, .5, .10), (-2.1, 1.05, 1.50), "dark", bevel=.02); m.box((.10, .5, .5), (-2.35, 1.05, 1.78), "dark", bevel=.02); m.box((1.7, .55, .16), (-2.4, -.98, 1.55), "steel", bevel=.03, rot=(0, -8, 0)); m.cyl(.13, .8, (-2.4, -.98, 1.72), "olive", "x", seg=14); m.cyl(.13, .28, (-1.88, -.98, 1.80), "olive", "x", seg=14, r2=.02)
        with m.part("gun", (-1.35, 0, 2.42)): m.box((1.7, .86, .74), (-1.90, 0, 2.42), "camo2", bevel=.08); m.box((.38, .98, .88), (-2.75, 0, 2.42), "gunmetal", bevel=.06); m.cyl(.36, 2.2, (.05, 0, 2.45), "camo2", "x", seg=22, bevel=.04); recoil(m, .15, 2.95, 2.0, .12); m.box((2.6, .5, .20), (.1, 0, 2.04), "camo2", bevel=.04); m.cyl(.275, 5.6, (3.7, 0, 2.45), "camo2", "x", seg=20, r2=.215); [m.cyl(.30 - .012 * i, .10, (1.4 + i * 1.05, 0, 2.45), "dark", "x", seg=20) for i in range(5)]; m.cyl(.27, .28, (6.42, 0, 2.45), "gunmetal", "x", seg=20, bevel=.03); m.cyl(.165, .02, (6.57, 0, 2.45), "hole", "x", seg=18); m.mark("muzzle", (6.8, 0, 2.45))

def tube_pack(m, cx, cz, length, cols, rows, r, gap=1.10, color="camo2", frame="camo"):
    """Bundle of launch tubes in a frame."""
    w, h = cols * r * 2 * gap, rows * r * 2 * gap; [m.box((.10, w + .12, h + .12), (cx + length * k, 0, cz), frame, bevel=.02) for k in (-.34, .02, .38)]; [m.box((length * .8, .06, .06), (cx, s * (w / 2 + .03), cz + q * (h / 2 + .03)), frame, bevel=0) for s in (-1, 1) for q in (-1, 1)]
    for i in range(cols):
        for k in range(rows): y, z = (i - (cols - 1) / 2) * r * 2 * gap, cz + (k - (rows - 1) / 2) * r * 2 * gap; m.cyl(r, length, (cx, y, z), color, "x", seg=10); m.cyl(r * .80, .03, (cx + length / 2 + .005, y, z), "hole", "x", seg=10); m.cyl(r * .62, .05, (cx + length / 2 + .01, y, z), "olive", "x", seg=8, r2=r * .2); m.cyl(r * .80, .03, (cx - length / 2 - .005, y, z), "hole", "x", seg=10)
    m.mark("muzzle", (cx + length / 2 + .3, 0, cz))

@model("rockets_light")
def monsoon(m, n):
    """Forty tubes on a six-wheeled lorry."""
    L, W = 7.2, 2.5; truck(m, L, W, (2.45, -1.15, -2.45), r=.58, deck=1.15); cab(m, L / 2, W, 1.72, 1.85, 1.10); m.box((4.4, W * .96, .13), (-1.35, 0, 1.25), "camo2", bevel=.01); m.cyl(.44, .24, (1.10, 0, 1.80), "rubber", "x", seg=18, bevel=.05); m.crate((.5, .45, .42), (.55, .92, 1.52), mirror=True); [m.box((.55, .10, .10), (-3.45, s * .8, .92), "steel", bevel=.01, rot=(0, 40, 0)) for s in (-1, 1)]; flash(m, .15, W * .482, 1.30, .40, .10) if False else None
    with m.part("turret", (-2.0, 0, 1.32)):
        m.cyl(.72, .22, (-2.0, 0, 1.43), "dark", seg=22); m.box((.95, .14, .62), (-2.0, .52, 1.80), "camo2", bevel=.03, mirror=True, top=(.6, 1)); m.box((.34, .5, .34), (-1.35, .82, 1.72), "camo2", bevel=.03); m.box((.24, .24, .30), (-1.30, .82, 2.02), "gunmetal", bevel=.03)
        with m.part("gun", (-2.35, 0, 2.05)): m.box((2.6, 1.3, .12), (-1.75, 0, 1.96), "camo2", bevel=.02); tube_pack(m, -1.55, 2.42, 3.2, 10, 4, .092); m.box((.55, 1.9, .012), (-1.55, 0, 2.855), "team", bevel=0)

@model("rockets_heavy")
def cinderfall(m, n):
    """Twelve large tubes on an eight-wheeled carrier."""
    L, W = 8.6, 2.85; truck(m, L, W, (3.15, 1.85, -1.65, -2.95), r=.66, deck=1.28, tw=.50); cab(m, L / 2, W, 1.62, 1.7, 1.18, hatch=True); m.box((5.6, W * .96, .15), (-1.45, 0, 1.38), "camo2", bevel=.02); m.crate((.85, W * .9, .85), (1.75, 0, 1.90)); m.crate((.9, .42, .5), (.6, W * .39, 1.72), mirror=True); [m.cyl(.11, 1.05, (-3.95, s * W * .42, .78), "steel", seg=10) for s in (-1, 1)]; [m.cyl(.20, .06, (-3.95, s * W * .42, .24), "steel", seg=12) for s in (-1, 1)]; aerial(m, 1.55, 1.1, 2.32, 2.2)
    with m.part("turret", (-2.35, 0, 1.46)):
        m.cyl(.95, .20, (-2.35, 0, 1.56), "dark", seg=24); m.box((1.3, .16, .75), (-2.45, .72, 1.98), "camo2", bevel=.04, mirror=True, top=(.6, 1)); m.box((.42, .5, .42), (-1.35, -1.05, 1.86), "camo2", bevel=.03)
        with m.part("gun", (-3.0, 0, 2.25)): m.box((4.4, 1.6, .14), (-1.35, 0, 2.16), "camo2", bevel=.02); tube_pack(m, -1.15, 2.78, 5.0, 4, 3, .185); [m.cyl(.09, 1.3, (-1.6, s * .55, 2.02), "chrome", "x", seg=8, rot=(0, 8, 0)) for s in (-1, 1)]; m.box((.75, 1.35, .012), (-1.15, 0, 3.465), "team", bevel=0)

@model("rockets_guided")
def trueflight(m, n):
    """Armoured lorry with one sealed pod of six guided rockets."""
    L, W = 7.2, 2.45; truck(m, L, W, (2.45, -1.10, -2.40), r=.60, deck=1.18); cab(m, L / 2, W, 1.68, 2.0, 1.12, armoured=True); m.box((4.2, W * .96, .15), (-1.40, 0, 1.28), "camo2", bevel=.02); m.crate((.60, W * .92, .80), (.90, 0, 1.78)); m.crate((.7, .40, .42), (.20, W * .40, 1.58), mirror=True); aerial(m, .85, 1.0, 2.16, 2.0); tools(m, -1.2, -W * .43, 1.37)
    with m.part("turret", (-2.05, 0, 1.36)):
        m.cyl(.86, .20, (-2.05, 0, 1.46), "dark", seg=24); m.box((1.1, .18, .80), (-2.25, .95, 1.90), "camo2", bevel=.05, mirror=True, top=(.6, 1))
        with m.part("gun", (-2.7, 0, 2.1)):
            m.box((4.0, 2.05, .14), (-1.35, 0, 1.96), "camo2", bevel=.02); m.box((3.9, 1.55, 1.0), (-1.30, 0, 2.55), "camo", bevel=.05); [m.box((.09, 1.62, 1.07), (-1.30 + q, 0, 2.55), "camo2", bevel=.01) for q in (-1.75, -.7, .35, 1.4)]; [m.box((3.9, .12, 1.15), (-1.30, s * .95, 2.52), "camo2", bevel=.03) for s in (-1, 1)]
            for i in range(3):
                for k in range(2): y, z = (i - 1) * .49, 2.32 + k * .47; m.cyl(.20, .04, (.665, y, z), "camo2", "x", seg=16); m.cyl(.165, .05, (.675, y, z), "dark", "x", seg=14); m.box((.02, .05, .30), (.71, y, z), "band_yellow", bevel=0); m.cyl(.165, .05, (-3.26, y, z), "burnt", "x", seg=14)
            m.box((.62, 1.0, .012), (-1.30, 0, 3.057), "team", bevel=0); m.mark("muzzle", (.95, 0, 2.55))

def big_missile(m, x, y, z, length, r, body="olive", nose="olive_dark", fins=True):
    """Ballistic missile lying on its launcher; x is the middle."""
    a = length / 2; m.hull([(a, .03, .03, .03, 0), (a - r * .8, r * .34, r * .34, r * .34, 0), (a - r * 2.4, r * .72, r * .72, r * .72, 0), (a - r * 4.6, r, r, r, 0), (-a + r * 1.2, r, r, r, 0), (-a, r * .88, r * .88, r * .88, 0)], body, seg=22, fine=2, loc=(x, y, z)); m.hull([(a + .004, .032, .032, .032, 0), (a - r * .8, r * .35, r * .35, r * .35, 0), (a - r * 1.9, r * .63, r * .63, r * .63, 0)], nose, seg=22, fine=2, loc=(x, y, z)); [m.cyl(r * 1.02, .05, (x + length * k, y, z), "dark", "x", seg=22) for k in (-.32, -.05, .16)]; m.cyl(r * 1.012, .16, (x + length * .05, y, z), "band_yellow", "x", seg=22); m.cyl(r * .62, .30, (x - a - .10, y, z), "burnt", "x", seg=16, r2=r * .45); m.box((length * .55, .10, .06), (x - length * .08, y, z + r), "olive_dark", bevel=.01)
    if fins: [m.box((r * 1.5, r * 1.0, .05), (x - a + r * .9, y + math.cos(math.radians(q)) * r * 1.35, z + math.sin(math.radians(q)) * r * 1.35), "olive_dark", bevel=0, rot=(q, 0, 0)) for q in (45, 135, 225, 315)]

@model("launcher_ballistic")
def long_reach(m, n):
    """Ten-wheeled erector with one ballistic missile. It raises the missile upright before launch."""
    L, W = 9.8, 2.85; [m.wheel(.66, .48, (x, W / 2 - .24, .66)) for x in (3.95, 2.55, -.55, -2.05, -3.55)]; [m.cyl(.09, W - .5, (x, 0, .66), "dark", "y", seg=8) for x in (3.95, 2.55, -.55, -2.05, -3.55)]; m.box((L * .97, W * .50, .52), (-.05, 0, 1.12), "camo2", bevel=.04); m.box((L * .60, W * .98, .14), (-1.65, 0, 1.44), "camo2", bevel=.02)
    cab(m, L / 2, W * .96, 1.40, 1.75, 1.10, armoured=True, stack=False); m.box((1.35, W * .94, .75), (2.25, 0, 1.78), "camo", bevel=.05); m.grille((.9, 1.4, .05), (2.25, 0, 2.17), 7)
    for s in (-1, 1): m.box((6.3, .42, .62), (-1.55, s * W * .415, 1.82), "camo", bevel=.05); [m.box((.03, .44, .60), (-3.9 + i * 1.05, s * W * .418, 1.82), "dark", bevel=0) for i in range(6)]; [m.box((.10, .04, .05), (-3.4 + i * 1.05, s * W * .565, 1.86), "dark", bevel=0) for i in range(5)]; m.box((.55, .46, .40), (.98, s * W * .40, .82), "olive_dark", bevel=.04); [m.cyl(.12, 1.0, (q, s * W * .43, .82), "steel", seg=10) for q in (.35, -4.55)]; [m.cyl(.24, .07, (q, s * W * .43, .30), "steel", seg=14) for q in (.35, -4.55)]
    flash(m, .95, W * .575, 1.86, .50, .30); m.number("08", -.35, W * .572, 1.86, .30); m.box((.10, .8, .8), (-4.88, 0, 1.55), "gunmetal", bevel=.03); m.lamps(L / 2 + .2, 1.05, .92, .09)
    with m.part("gun", (-4.45, 0, 1.75)):
        m.box((7.4, .30, .26), (-.85, .28, 1.86), "camo2", bevel=.03); m.box((7.4, .30, .26), (-.85, -.28, 1.86), "camo2", bevel=.03); [m.box((.16, 1.25, .34), (q, 0, 2.02), "camo2", bevel=.03) for q in (-3.6, -1.7, .4, 2.2)]; [m.cyl(.62, .12, (q, 0, 2.58), "camo2", "x", seg=20) for q in (-2.7, .9)]; m.box((.30, 1.35, .30), (-4.55, 0, 1.92), "gunmetal", bevel=.04)
        with m.part("missile"): big_missile(m, -.55, 0, 2.58, 7.9, .47)
        m.mark("muzzle", (3.6, 0, 2.58))
    [m.cyl(.13, 2.2, (-2.6, s * .42, 1.66), "chrome", "x", seg=10, rot=(0, 3, 0)) for s in (-1, 1)]

@model("launcher_cruise")
def treetop(m, n):
    """Eight-wheeled launcher with two box containers for cruise missiles."""
    L, W = 8.6, 2.75; truck(m, L, W, (3.10, 1.75, -1.75, -3.05), r=.64, deck=1.24, tw=.48); cab(m, L / 2, W, 1.55, 1.75, 1.16, armoured=True); m.box((5.5, W * .96, .16), (-1.50, 0, 1.36), "camo2", bevel=.02); m.crate((.90, W * .92, .95), (1.50, 0, 1.94)); m.crate((.8, .42, .5), (.45, W * .40, 1.70), mirror=True); [m.cyl(.11, 1.0, (q, s * W * .43, .76), "steel", seg=10) for s in (-1, 1) for q in (.0, -4.05)]; [m.cyl(.21, .06, (q, s * W * .43, .24), "steel", seg=12) for s in (-1, 1) for q in (.0, -4.05)]; aerial(m, 1.25, 1.1, 2.40, 2.4)
    with m.part("turret", (-2.65, 0, 1.44)):
        m.cyl(.90, .18, (-2.65, 0, 1.53), "dark", seg=24); m.box((1.2, .16, .60), (-2.85, .55, 1.84), "camo2", bevel=.04, mirror=True)
        with m.part("gun", (-3.55, 0, 1.95)):
            m.box((5.0, 1.7, .16), (-1.45, 0, 1.92), "camo2", bevel=.02)
            for y in (-.57, .57):
                m.box((5.9, 1.02, 1.02), (-1.35, y, 2.54), "camo", bevel=.05); [m.box((.11, 1.09, 1.09), (-3.95 + i * 1.04, y, 2.54), "camo2", bevel=.01) for i in range(6)]; m.box((.06, .90, .90), (1.62, y, 2.54), "camo2", bevel=.03); m.cyl(.37, .05, (1.65, y, 2.54), "dark", "x", seg=20); m.box((.03, .05, .70), (1.685, y, 2.54), "band_yellow", bevel=0); m.box((.06, .80, .80), (-4.32, y, 2.54), "burnt", bevel=.03); m.box((.55, .60, .012), (-1.60, y, 3.057), "team", bevel=0)
            m.number("12", -.35, 1.086, 2.62, .30); m.mark("muzzle", (1.95, 0, 2.54))


# ---------------------------------------------------------------- air defence
def radar_plate(m, x, y, z, w=1.7, h=.72, tilt=8, neck=.5):
    """Search radar that turns all the time."""
    m.cyl(.11, neck, (x, y, z + neck / 2), "camo2", seg=12)
    with m.part("spinner", (x, y, z + neck)):
        q = z + neck; m.box((.40, .46, .26), (x, y, q + .12), "camo2", bevel=.04); m.box((.13, w, h), (x + .10, y, q + .30 + h / 2), "camo", bevel=.03, rot=(0, -tilt, 0)); m.box((.03, w * .94, h * .86), (x + .175, y, q + .31 + h / 2), "dark", bevel=0, rot=(0, -tilt, 0)); [m.box((.04, w * .92, .025), (x + .19 - q2 * .14, y, q + .31 + h / 2 + q2 * h), "camo2", bevel=0, rot=(0, -tilt, 0)) for q2 in (-.3, -.1, .1, .3)]; m.box((.10, w * .6, .08), (x + .02, y, q + .36 + h), "camo2", bevel=.02); [m.box((.26, .05, .05), (x - .10, y + s * w * .30, q + .30), "camo2", bevel=0, rot=(0, 35, 0)) for s in (-1, 1)]

def tracker(m, x, y, z, r=.40):
    """Fire-control radar: a round dish in a housing."""
    m.box((.34, r * 1.9, r * 1.9), (x - .12, y, z), "camo2", bevel=.08); m.cyl(r, .14, (x + .10, y, z), "radome_light", "x", seg=22, r2=r * .82); m.cyl(r * 1.05, .06, (x + .04, y, z), "camo2", "x", seg=22)

@model("aa_tracked")
def skyfence(m, n):
    """Anti-aircraft tank: twin cannon at the sides, search radar behind, tracking radar in front."""
    L, W = 7.0, 3.35; d = tank_hull(m, L, W, h=1.0, deck=1.36, nose=1.7, wheels=6, tw=.55, skirt=.44)
    with m.part("turret", (-.3, 0, d)):
        m.cyl(1.16, .10, (-.3, 0, d + .04), "dark", seg=26); m.plan([(1.30, .52), (.92, .98), (-1.30, 1.02), (-1.55, .78), (-1.55, 0), (1.30, 0)], 1.10, (-.3, 0, d + .09), "camo", bevel=.05, top=.86, mirror=True); tracker(m, 1.08, 0, d + .66, .42); radar_plate(m, -1.42, 0, d + 1.17, 1.9, .70); cupola(m, -.55, -.42, d + 1.18, .33, gun=False); optic(m, .28, .42, d + 1.16, .34, .40, .30); m.smoke_tubes((-.95, .98, d + .90), 4); aerial(m, -1.55, .62, d + 1.10, 1.9); roof_flash(m, .18, d + 1.198, .30, .55, -.35); m.number("77", -1.35, .985, d + .55, .28); m.crate((.42, 1.5, .50), (-2.05, 0, d + .52))
        with m.part("gun", (-.25, 0, d + .72)):
            for s in (-1, 1):
                y = s * 1.38; m.box((1.65, .44, .62), (-.25, y, d + .72), "camo", bevel=.05); m.box((.55, .48, .40), (-.75, y, d + .62), "camo2", bevel=.04); m.cyl(.30, .24, (-.25, s * 1.10, d + .72), "camo2", "y", seg=18); m.box((.35, .30, .34), (.72, y, d + .74), "camo2", bevel=.05)
                for q in ((0,) if False else (-.10, .10)): m.cyl(.078, .95, (1.20, y + q, d + .76), "gunmetal", "x", seg=10); m.cyl(.045, 2.4, (2.1, y + q, d + .76), "gunmetal", "x", seg=9); m.cyl(.085, .30, (3.28, y + q, d + .76), "gunmetal", "x", seg=10); [m.cyl(.088, .03, (.9 + i * .16, y + q, d + .76), "dark", "x", seg=10) for i in range(4)]
                m.mark("muzzle", (3.55, y, d + .76))

@model("aa_wheeled")
def magpie(m, n):
    """Lorry with a twin 23 mm gun on the bed, crew behind a shield."""
    L, W = 6.0, 2.3; truck(m, L, W, (1.95, -1.65), r=.54, deck=1.05, tw=.38); cab(m, L / 2, W, 1.60, 1.70, 1.0, stack=True); m.box((3.7, W * .98, .12), (-1.10, 0, 1.15), "camo2", bevel=.01); [m.box((3.65, .05, .34), (-1.10, s * W * .48, 1.38), "camo", bevel=.01) for s in (-1, 1)]; m.box((.05, W * .94, .34), (-2.92, 0, 1.38), "camo", bevel=.01); m.crate((.45, 1.4, .42), (.48, 0, 1.44), "olive"); [m.crate((.55, .32, .28), (-2.55, s * .82, 1.36), "olive") for s in (-1, 1)]; flash(m, -.35, W * .492, 1.39, .42, .20)
    with m.part("turret", (-1.25, 0, 1.22)):
        m.cyl(.72, .10, (-1.25, 0, 1.27), "dark", seg=22); [m.box((1.3, .10, .10), (-1.25, 0, 1.36), "camo2", bevel=.01, rot=(0, 0, a)) for a in (35, 145)]; m.box((.40, .60, .50), (-1.30, 0, 1.62), "camo2", bevel=.04); m.box((.36, .36, .06), (-1.95, .30, 1.60), "dark", bevel=.02); m.box((.07, .36, .40), (-2.13, .30, 1.80), "dark", bevel=.02); m.box((.22, .20, .22), (-1.35, .52, 2.15), "gunmetal", bevel=.03); m.cyl(.07, .03, (-1.23, .52, 2.17), "lens", "x", seg=10)
        with m.part("gun", (-1.2, 0, 1.92)):
            for s in (-1, 1): m.box((1.05, .15, .22), (-1.10, s * .34, 1.92), "gunmetal", bevel=.02); m.cyl(.055, .85, (-.15, s * .34, 1.94), "gunmetal", "x", seg=10); m.cyl(.034, 1.9, (.55, s * .34, 1.94), "gunmetal", "x", seg=8); m.cyl(.065, .26, (1.52, s * .34, 1.94), "gunmetal", "x", seg=8, r2=.09); m.cyl(.24, .20, (-1.15, s * .62, 1.92), "olive", "y", seg=18); m.box((.04, .62, .74), (-.62, s * .62, 2.02), "camo", bevel=.01, rot=(0, -10, 0)); m.mark("muzzle", (1.75, s * .34, 1.94))

@model("sam_short")
def palisade(m, n):
    """Short-range missile tank: eight ready tubes, search radar and tracking radar on one turret."""
    L, W = 7.0, 3.35; d = tank_hull(m, L, W, h=1.0, deck=1.40, nose=1.7, wheels=6, tw=.55, skirt=.40)
    with m.part("turret", (-.6, 0, d)):
        m.cyl(1.16, .10, (-.6, 0, d + .04), "dark", seg=26); m.box((1.95, 1.32, 1.25), (-.65, 0, d + .72), "camo", bevel=.07, top=(.88, .88)); m.box((1.2, .04, .7), (-.65, .665, d + .72), "camo2", bevel=.02, mirror=True, rot=(3, 0, 0)); tracker(m, .46, 0, d + .92, .46); radar_plate(m, -1.35, 0, d + 1.34, 2.1, .62); optic(m, .10, .36, d + 1.33, .30, .36, .26, eyes=2); m.hatch((-.45, -.32, d + 1.345), .27); m.smoke_tubes((-.9, .74, d + 1.10), 4); aerial(m, -1.45, .52, d + 1.32, 1.6); roof_flash(m, -.80, d + 1.352, .26, .60, .22); m.crate((.5, 1.1, .52), (-1.95, 0, d + .56))
        with m.part("gun", (-.7, 0, d + .85)):
            for s in (-1, 1):
                m.cyl(.24, .34, (-.65, s * .76, d + .85), "camo2", "y", seg=16)
                for k in range(2):
                    for j in range(2): y, z = s * (1.10 + j * .40), d + .62 + k * .44; m.box((3.0, .36, .38), (-.35, y, z), "camo2", bevel=.02); m.cyl(.145, .03, (1.165, y, z), "dark", "x", seg=14); m.box((.02, .04, .24), (1.185, y, z), "band_yellow", bevel=0); m.cyl(.145, .03, (-1.865, y, z), "burnt", "x", seg=14)
                [m.box((.09, .86, .90), (q, s * 1.30, d + .84), "camo", bevel=.01) for q in (-1.45, -.35, .75)]; m.box((.40, .012, .24), (-.90, s * 1.70, d + .86), "team", bevel=0); m.mark("muzzle", (1.4, s * 1.25, d + .85))

@model("sam_long")
def highwatch(m, n):
    """Heavy missile battery: four tall tubes that stand upright, engagement radar behind the cab."""
    L, W = 8.6, 2.80; truck(m, L, W, (3.10, 1.75, -1.75, -3.05), r=.64, deck=1.24, tw=.48); cab(m, L / 2, W, 1.55, 1.75, 1.16); m.box((5.5, W * .96, .16), (-1.50, 0, 1.36), "camo2", bevel=.02); m.box((1.25, W * .92, 1.15), (1.35, 0, 2.02), "camo", bevel=.05); m.box((.62, .04, .85), (1.35, W * .465, 1.98), "camo2", bevel=.02, mirror=True); radar_plate(m, 1.35, 0, 2.60, 2.0, 1.15, 14, .30); [m.cyl(.11, 1.0, (q, s * W * .47, .74), "steel", seg=10) for s in (-1, 1) for q in (.25, -4.05)]; [m.cyl(.23, .06, (q, s * W * .47, .24), "steel", seg=12) for s in (-1, 1) for q in (.25, -4.05)]; [m.box((.12, W * 1.0, .14), (q, 0, 1.10), "camo2", bevel=.01) for q in (.25, -4.05)]
    with m.part("turret", (-3.05, 0, 1.46)):
        m.box((1.35, 1.95, .34), (-3.05, 0, 1.62), "gunmetal", bevel=.05); m.box((.35, 1.5, 3.4), (-2.05, 0, 3.10), "camo2", bevel=.04); [m.cyl(.09, 1.7, (-1.45, s * .5, 2.10), "chrome", seg=8, rot=(0, -36, 0)) for s in (-1, 1)]
        for y in (-.49, .49):
            for x in (-3.55, -2.57): m.cyl(.42, 5.0, (x, y, 4.28), "camo", seg=20, bevel=.03); [m.cyl(.455, .14, (x, y, q), "camo2", seg=20) for q in (2.1, 3.4, 4.7, 6.1)]; m.cyl(.36, .05, (x, y, 6.80), "dark", seg=18); m.cyl(.44, .10, (x, y, 6.72), "camo2", seg=20)
        flash(m, -3.05, .945, 5.4, 1.0, .40); m.mark("muzzle", (-3.05, 0, 7.1))
