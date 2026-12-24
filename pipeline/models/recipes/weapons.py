"""
Everything that flies towards a target: missiles, rockets, bombs and shells. All point to +X, their middle is at 0.
Drawn in metres of real weapons of that kind; data/flights/flights.json makes them bigger, so that they can be seen from above.
"""
import math
from kit import model


def fins(m, x, r, span, chord, sweep=.5, tip=.5, n=4, at=45, color="round_grey", t=.018):
    """Fins around the body. sweep: how far the front edge runs back, tip: length of the outer edge (both as a share of the chord)."""
    f, b = x + chord / 2, x - chord / 2
    for i in range(n): m.prism([(f, r * .9), (f - sweep * chord, r + span), (f - (sweep + tip) * chord, r + span), (b, r * .9)], t, (0, 0, 0), color, bevel=0, rot=(at + 360 / n * i, 0, 0))

def tube(m, x0, x1, r, color, seg=18): m.cyl(r, abs(x1 - x0), ((x0 + x1) / 2, 0, 0), color, "x", seg=seg)
def ring(m, x, r, color, w=.06, seg=18): m.cyl(r * 1.012, w, (x, 0, 0), color, "x", seg=seg)

def nose(m, x, r, length, color, blunt=.08, seg=18):
    """Pointed, slightly curved tip that starts at x."""
    m.hull([(x + length * k, *(max(.004, r * max(blunt * (k > .7), (1 - k ** 1.8) ** .85)),) * 3, 0) for k in (1, .94, .8, .55, .28, 0)], color, seg=seg, fine=1)

def back(m, x, r, glow=True):
    """Rocket nozzle and the point where flame and smoke begin."""
    m.cyl(r * .80, .10, (x - .04, 0, 0), "burnt", "x", seg=14); m.cyl(r * .62, .11, (x - .05, 0, 0), "hole", "x", seg=14)
    if glow: m.cyl(r * .5, .115, (x - .05, 0, 0), "engine", "x", seg=12)
    m.mark("tail", (x - .1, 0, 0))

def stripe(m, x, L, r, a=0, color="band_black", w=.03): m.box((L, w, .012), (x, -math.sin(math.radians(a)) * r, math.cos(math.radians(a)) * r), color, bevel=0, rot=(a, 0, 0))


# ---------------------------------------------------------------- against aircraft
@model("shot_air_short")
def air_short(m, n):
    """Heat-seeking missile with small steering fins right behind its glass eye."""
    r = .0635; tube(m, -1.45, 1.22, r, "round_grey"); m.ball(r, (1.24, 0, 0), "glass", scale=(1.3, 1, 1), seg=12); tube(m, 1.05, 1.24, r * 1.02, "steel"); ring(m, .55, r, "band_yellow", .05); ring(m, -.25, r, "band_brown", .05); fins(m, .95, r, .16, .26, .8, .1); fins(m, -1.20, r, .25, .46, .45, .5); back(m, -1.45, r)

@model("shot_air_long")
def air_long(m, n):
    """Radar missile with a pointed white cap."""
    r = .09; tube(m, -1.82, 1.15, r, "round"); nose(m, 1.15, r, .66, "radome_light"); ring(m, .85, r, "band_yellow", .05); ring(m, -.35, r, "band_brown", .05); fins(m, .15, r, .19, .40, .85, .1, color="round"); fins(m, -1.55, r, .22, .30, .5, .45, color="round_grey"); back(m, -1.82, r); stripe(m, .4, .5, r, 40)

@model("shot_manpad")
def manpad(m, n):
    r = .036; tube(m, -.72, .62, r, "olive"); nose(m, .62, r, .13, "steel"); ring(m, .35, r, "band_yellow", .04); fins(m, .42, r, .05, .08, .3, .7, color="steel", t=.008); fins(m, -.66, r, .06, .1, .3, .7, color="steel", t=.008); back(m, -.72, r)

@model("shot_sam_short")
def sam_short(m, n):
    """Quick missile of mobile air defence."""
    r = .115; tube(m, -1.4, .95, r, "round"); nose(m, .95, r, .5, "radome"); ring(m, .8, r, "steel", .06); ring(m, .35, r, "band_yellow", .06); ring(m, -.4, r, "band_brown", .06); fins(m, .72, r, .17, .24, .7, .25, color="round_grey"); fins(m, -1.15, r, .28, .42, .5, .45, color="round_grey"); back(m, -1.4, r); stripe(m, -.1, .7, r, 30)

@model("shot_sam_long")
def sam_long(m, n):
    """Big anti-aircraft missile, five metres long."""
    r = .205; tube(m, -2.62, 1.65, r, "round", 22); nose(m, 1.65, r, 1.0, "radome_light", seg=22); ring(m, 1.62, r, "steel", .05); ring(m, 1.0, r, "band_yellow", .09); ring(m, -.2, r, "band_brown", .09); ring(m, -1.9, r, "team2", .22); fins(m, -2.2, r, .27, .62, .62, .36, color="round_grey", t=.03); m.box((2.6, .05, .05), (-.7, 0, r), "round_grey", bevel=.01); back(m, -2.62, r)
    for a in (20, 200): stripe(m, .3, .9, r, a, w=.05)

@model("shot_interceptor")
def interceptor(m, n):
    """Two-stage missile that meets its target near space: a slim killer on a powerful motor."""
    r = .20; tube(m, -3.1, .55, r, "round", 22); m.cyl(r, .5, (.8, 0, 0), "steel", "x", r2=.15, seg=22); tube(m, 1.05, 1.95, .15, "round_grey", 20); nose(m, 1.95, .15, 1.15, "radome", .05, 20); ring(m, .52, r, "band_brown", .10); ring(m, -2.2, r, "team2", .25); m.box((3.0, .06, .05), (-1.4, 0, r), "round_grey", bevel=.01); m.cyl(r, .45, (-3.25, 0, 0), "burnt", "x", r2=.30, seg=20, rot=(0, 180, 0)); fins(m, -2.75, r, .20, .45, .5, .5, color="round_grey", t=.03); back(m, -3.42, .27)


# ---------------------------------------------------------------- against tanks, radars and ships
@model("shot_antitank")
def antitank(m, n):
    """Guided missile of soldiers and light vehicles."""
    r = .066; tube(m, -.55, .42, r, "olive"); m.ball(r, (.43, 0, 0), "glass", scale=(1.2, 1, 1), seg=12); ring(m, .30, r, "band_yellow", .035); ring(m, -.1, r, "band_brown", .035); fins(m, .02, r, .11, .12, .2, .7, n=8, at=22, color="olive_dark", t=.008); fins(m, -.48, r, .12, .12, .3, .65, color="olive_dark", t=.008); back(m, -.55, r)

@model("shot_laser_missile")
def laser_missile(m, n):
    """Tank hunter of helicopters and drones."""
    r = .089; tube(m, -.82, .60, r, "olive"); m.cyl(r, .17, (.68, 0, 0), "steel", "x", r2=.062, seg=18); m.ball(.062, (.77, 0, 0), "glass", seg=12); ring(m, .42, r, "band_yellow", .045); ring(m, .0, r, "band_brown", .045); fins(m, .52, r, .055, .12, .4, .5, color="olive_dark", t=.01); fins(m, -.62, r, .11, .34, .35, .6, color="olive_dark", t=.01); back(m, -.82, r)

@model("shot_ground_missile")
def ground_missile(m, n):
    """Heavy missile of attack aircraft: thick, with four long delta fins and a television eye."""
    r = .152; tube(m, -1.22, .95, r, "round_grey"); m.hull([(1.24, .02, .02, .02, 0), (1.18, .10, .10, .10, 0), (1.06, .14, .14, .14, 0), (.95, r, r, r, 0)], "glass", seg=18, fine=1); ring(m, .96, r, "steel", .05); ring(m, .55, r, "band_yellow", .06); ring(m, -.35, r, "band_brown", .06); fins(m, -.45, r, .21, 1.35, .86, .13, color="round_grey", t=.02); fins(m, -1.12, r, .20, .15, .0, .95, color="olive_dark", t=.02); back(m, -1.22, r)

@model("shot_radar_hunter")
def radar_hunter(m, n):
    """Very fast missile that flies down the beam of a radar."""
    r = .127; tube(m, -2.05, 1.35, r, "round"); nose(m, 1.35, r, .75, "radome", .03); ring(m, 1.0, r, "band_yellow", .06); ring(m, -.5, r, "band_brown", .06); fins(m, .22, r, .42, .62, .72, .06, color="round", t=.02); fins(m, -1.75, r, .24, .42, .35, .55, color="round_grey", t=.02); back(m, -2.05, r); stripe(m, .8, .5, r, 45)

@model("shot_ship_killer")
def ship_killer(m, n):
    """Sea-skimming missile with short wings and an air intake below."""
    r = .172; tube(m, -1.75, 1.55, r, "round", 20); nose(m, 1.55, r, .55, "radome", .12, 20); ring(m, 1.52, r, "steel", .05); ring(m, .95, r, "band_yellow", .07); fins(m, .05, r, .29, .62, .55, .42, color="round", t=.03); fins(m, -1.5, r, .2, .3, .45, .5, color="round_grey", t=.03); m.box((.7, .20, .13), (-.5, 0, -r - .02), "round_grey", bevel=.04, top=(.7, 1)); m.box((.03, .15, .09), (-.14, 0, -r - .03), "hole", bevel=0); tube(m, -2.35, -1.75, r * .96, "round_grey", 20); fins(m, -2.15, r, .17, .28, .4, .6, color="round_grey", t=.03); back(m, -2.35, r)

@model("shot_torpedo")
def torpedo(m, n):
    r = .267; m.hull([(2.9, .10, .10, .10, 0), (2.82, .20, .20, .20, 0), (2.6, r, r, r, 0), (-2.0, r, r, r, 0), (-2.7, .10, .10, .10, 0)], "olive_dark", seg=20, fine=2); ring(m, 2.2, r, "band_red", .14); ring(m, 1.4, r, "steel", .05); ring(m, -.6, r, "steel", .05); fins(m, -2.45, .14, .20, .36, .3, .6, color="copper", t=.03); m.cyl(.24, .12, (-2.78, 0, 0), "gold", "x", seg=8); m.mark("tail", (-2.9, 0, 0))


# ---------------------------------------------------------------- cruise and ballistic missiles
@model("shot_cruise")
def cruise(m, n):
    """Small unmanned aircraft with a warhead: folding wings, jet engine, flies below the radar."""
    r = .26; m.hull([(2.95, .03, .03, .03, 0), (2.85, .12, .12, .12, 0), (2.5, .22, .22, .22, 0), (2.0, r, r, r, 0), (-2.0, r, r, r, 0), (-2.75, .19, .19, .19, 0)], "round_grey", seg=20, fine=2); ring(m, 1.75, r, "band_yellow", .08); ring(m, .6, r, "steel", .03); ring(m, -1.2, r, "steel", .03)
    m.aero([(.28, -.16, .2, .02, .07), (.16, -.20, 1.34, .02, .035)], "round_grey"); m.prism([(-1.0, -.24), (-1.2, -.46), (-1.95, -.46), (-2.1, -.22)], .26, (0, 0, 0), "round_grey", bevel=.05); m.box((.03, .2, .17), (-1.12, 0, -.37), "hole", bevel=0, rot=(0, 30, 0)); fins(m, -2.45, .19, .33, .28, .35, .6, color="round_grey", t=.025); ring(m, -1.9, r, "team2", .16); back(m, -2.75, .17, glow=False); m.box((.6, .012, .10), (1.2, .262, 0), "band_black", bevel=0, mirror=True)

@model("shot_air_cruise")
def air_cruise(m, n):
    """Angular cruise missile that aircraft carry; hard to see on radar."""
    m.loft([(2.15, .02, .03, 0), (1.75, .20, .15, 0), (1.1, .30, .22, 0), (-1.3, .30, .23, 0), (-2.1, .17, .14, .02)], "stealth", seg=12, square=5, smooth=False); m.aero([(.35, -.18, .26, .12, .06), (-.35, -.72, 1.22, .12, .03)], "stealth2"); m.prism([(-1.35, .10), (-1.75, .72), (-2.05, .72), (-2.0, .10)], .03, (0, 0, 0), "stealth2", bevel=0); m.box((.4, .3, .1), (1.6, 0, .10), "glass", bevel=.02, rot=(0, 18, 0)); m.box((.5, .24, .08), (-.9, 0, -.24), "hole", bevel=0); m.box((.12, .62, .47), (.9, 0, 0), "band_yellow", bevel=0); m.box((.2, .615, .465), (-1.0, 0, 0), "team2", bevel=0); back(m, -2.1, .12, glow=False)

@model("shot_ballistic")
def ballistic(m, n):
    """Seven metres long, climbs to the edge of space and falls faster than any gun can follow."""
    r = .46; tube(m, -3.3, .7, r, "olive", 26); nose(m, .7, r, 2.95, "olive_dark", .03, 26); ring(m, .68, r, "steel", .05, 26); ring(m, -.2, r, "band_yellow", .10, 26); ring(m, -2.4, r, "team2", .26, 26); m.box((3.7, .10, .07), (-1.3, 0, r), "olive_dark", bevel=.01); m.box((3.7, .10, .07), (-1.3, 0, -r), "olive_dark", bevel=.01); fins(m, -2.95, r, .42, .66, .55, .4, color="olive_dark", t=.05); tube(m, -3.55, -3.3, r * .9, "steel", 24); back(m, -3.55, .36)
    for a in (60, 240): stripe(m, -.8, .9, r, a, "round", .07)

@model("shot_icbm")
def icbm(m, n):
    """Intercontinental missile: three stages, a cable duct along the side, a pointed cover over the warheads."""
    tube(m, -9.0, -2.6, .84, "round", 30); m.cyl(.84, .8, (-2.2, 0, 0), "round_grey", "x", r2=.67, seg=30); tube(m, -1.8, 2.0, .67, "round", 28); ring(m, 1.95, .67, "band_black", .25, 28); tube(m, 2.0, 4.6, .65, "round", 28); m.cyl(.65, .5, (4.85, 0, 0), "steel", "x", r2=.66, seg=28); nose(m, 5.1, .66, 3.5, "round_grey", .05, 28)
    ring(m, -8.6, .84, "steel", .5, 30); ring(m, -2.65, .84, "band_black", .30, 30); ring(m, -6.0, .84, "team", .55, 30); m.box((9.8, .22, .16), (-3.0, 0, .82), "round_grey", bevel=.03); m.box((9.4, .16, .12), (-3.0, .80, .1), "round_grey", bevel=.02); [m.box((.55, .02, .42), (-4.6 + i * .75, -.835, .15), "band_black", bevel=0) for i in range(3)]; m.box((1.6, .02, .5), (3.2, .648, 0), "team", bevel=0, mirror=True)
    for y, z in ((.38, .38), (.38, -.38), (-.38, .38), (-.38, -.38)): m.cyl(.22, .7, (-9.25, y, z), "burnt", "x", r2=.34, seg=16, rot=(0, 180, 0)); m.cyl(.30, .04, (-9.60, y, z), "engine", "x", seg=14)
    m.mark("tail", (-9.7, 0, 0))

@model("shot_icbm_heavy")
def icbm_heavy(m, n):
    """The heaviest missile there is, with chequered measuring marks and a bulky head."""
    paint = "east_green"; tube(m, -10.4, -1.2, 1.42, paint, 34); ring(m, -1.25, 1.42, "band_black", .4, 34); tube(m, -1.0, 4.2, 1.42, paint, 34); m.cyl(1.42, .7, (4.55, 0, 0), "round_grey", "x", r2=1.16, seg=34); tube(m, 4.9, 7.0, 1.16, "round", 30); nose(m, 7.0, 1.16, 3.6, "round", .16, 30)
    for i in range(12):
        if i % 2: m.box((.9, .76, .03), (-9.7, -math.sin(math.tau * i / 12) * 1.42, math.cos(math.tau * i / 12) * 1.42), "round", bevel=0, rot=(360 / 12 * i, 0, 0)); m.box((.7, .6, .03), (5.8, -math.sin(math.tau * i / 12) * 1.16, math.cos(math.tau * i / 12) * 1.16), "band_black", bevel=0, rot=(360 / 12 * i, 0, 0))
    ring(m, -5.0, 1.42, "team", .7, 34); m.box((13.0, .3, .2), (-3.4, 0, 1.42), "olive_dark", bevel=.03); m.box((13.0, .3, .2), (-3.4, 0, -1.42), "olive_dark", bevel=.03); ring(m, 1.5, 1.42, "steel", .12, 34)
    for i in range(4): a = math.tau * (i + .5) / 4; m.cyl(.36, 1.0, (-10.8, math.cos(a) * .72, math.sin(a) * .72), "burnt", "x", r2=.60, seg=18, rot=(0, 180, 0)); m.cyl(.54, .05, (-11.3, math.cos(a) * .72, math.sin(a) * .72), "engine", "x", seg=16)
    m.mark("tail", (-11.4, 0, 0))

@model("shot_glider")
def glider(m, n):
    """Wedge that rides its own shock wave; the edges glow with heat."""
    m.aero([(3.2, -2.6, 0, 0, .75), (1.4, -2.6, .45, 0, .50), (-1.9, -2.7, 1.35, -.04, .10)], "night2", rough=True); m.hull([(3.3, .04, .04, .04, 0), (2.2, .24, .22, .12, 0), (0, .46, .42, .16, 0), (-2.5, .50, .46, .18, 0)], "night", seg=16); m.box((.06, .06, .05), (3.28, 0, 0), "engine", bevel=0)
    for i in range(7): t = (i + .5) / 7; m.box((.62, .05, .05), (3.1 - 4.9 * t, .04 + 1.26 * t ** 1.15, 0), "engine", bevel=0, rot=(0, 0, 164.5), mirror=True)
    m.prism([(-1.7, .2), (-2.3, .9), (-2.7, .9), (-2.6, .2)], .05, (0, .72, 0), "night2", bevel=0, mirror=True); m.box((.4, .5, .02), (-1.4, 0, .47), "team", bevel=0); back(m, -2.6, .22, glow=False)

@model("shot_rod")
def rod(m, n):
    """A telegraph pole of tungsten."""
    tube(m, -3.0, 2.4, .15, "steel", 14); m.cyl(.15, .9, (2.85, 0, 0), "engine", "x", r2=.02, seg=14); m.cyl(.155, 1.0, (1.95, 0, 0), "engine", "x", seg=14); fins(m, -2.7, .15, .22, .5, .4, .6, color="gun", t=.03); m.mark("tail", (-3.0, 0, 0))


# ---------------------------------------------------------------- bombs
def bomb_body(m, L, r, color="bomb", tail=.42, seg=20):
    m.hull([(L * .5, .012, .012, .012, 0), (L * .47, r * .36, r * .36, r * .36, 0), (L * .38, r * .74, r * .74, r * .74, 0), (L * .22, r, r, r, 0), (-L * .04, r, r, r, 0), (-L * .26, r * .72, r * .72, r * .72, 0), (-L * .5, r * tail, r * tail, r * tail, 0)], color, seg=seg, fine=2)

@model("shot_bomb")
def iron_bomb(m, n):
    """Plain falling bomb, drops in long rows."""
    r = .137; bomb_body(m, 2.2, r); ring(m, .62, r * .97, "band_yellow", .05); fins(m, -.86, r * .5, .13, .40, .45, .5, color="bomb", t=.012); m.cyl(.03, .08, (1.12, 0, 0), "steel", "x", seg=8); m.mark("tail", (-1.1, 0, 0))

@model("shot_guided_bomb")
def guided_bomb(m, n):
    """The same bomb with an eye in front and wings that unfold behind."""
    r = .137; bomb_body(m, 2.3, r); ring(m, .55, r, "band_yellow", .05); tube(m, 1.02, 1.52, .066, "bomb_grey", 14); m.ball(.075, (1.58, 0, 0), "glass", scale=(1.3, 1, 1), seg=12); fins(m, 1.22, .062, .13, .22, .3, .6, color="bomb_grey", t=.012); tube(m, -1.75, -1.05, .085, "bomb_grey", 14); fins(m, -1.42, .08, .36, .50, .45, .35, color="bomb_grey", t=.014); m.mark("tail", (-1.8, 0, 0))

@model("shot_deep_bomb")
def deep_bomb(m, n):
    """Two and a half tons of hardened steel, long and narrow, for bunkers deep in the rock."""
    r = .20; m.hull([(2.85, .02, .02, .02, 0), (2.7, .08, .08, .08, 0), (2.2, .16, .16, .16, 0), (1.5, r, r, r, 0), (-1.9, r, r, r, 0), (-2.4, .16, .16, .16, 0)], "bomb_grey", seg=22, fine=2); ring(m, 1.2, r, "band_yellow", .06); ring(m, .95, r, "band_yellow", .06); ring(m, -.9, r, "steel", .08); fins(m, -2.05, r, .30, .62, .5, .45, color="bomb", t=.02); fins(m, .1, r, .16, 1.0, .8, .15, color="bomb", t=.02); m.box((.7, .012, .1), (.4, r * 1.01, 0), "band_black", bevel=0, mirror=True); m.mark("tail", (-2.5, 0, 0))

@model("shot_fire_bomb")
def fire_bomb(m, n):
    """Thin silver canister full of burning jelly. It has no fins and tumbles."""
    r = .235; m.hull([(1.65, .02, .02, .02, 0), (1.45, .13, .13, .13, 0), (.8, r, r, r, 0), (-.8, r, r, r, 0), (-1.45, .13, .13, .13, 0), (-1.65, .02, .02, .02, 0)], "silver", seg=22, fine=2); ring(m, .5, r, "band_red", .09); ring(m, -.5, r, "band_red", .09); m.cyl(.05, .06, (.95, 0, r * .9), "steel", seg=10); m.cyl(.05, .06, (-.95, 0, r * .9), "steel", seg=10); m.mark("tail", (-1.6, 0, 0))

@model("shot_scatter_bomb")
def scatter_bomb(m, n):
    """Container that opens in the air and spills hundreds of small charges."""
    r = .20; m.hull([(1.2, .05, .05, .05, 0), (1.1, .15, .15, .15, 0), (.8, r, r, r, 0), (-.75, r, r, r, 0), (-1.0, .15, .15, .15, 0)], "olive", seg=20, fine=2); ring(m, .55, r, "band_yellow", .06); ring(m, .25, r, "steel", .03); ring(m, -.4, r, "steel", .03)
    for a in (0, 120, 240): stripe(m, -.05, 1.4, r, a, "band_black", .015)
    fins(m, -.95, .15, .22, .40, .3, .7, color="olive_dark", t=.015); m.mark("tail", (-1.2, 0, 0))

@model("shot_bomblet")
def bomblet(m, n): m.cyl(.06, .22, (0, 0, 0), "band_yellow", "x", seg=8); m.cyl(.09, .06, (-.14, 0, 0), "steel", "x", seg=8, r2=.05)

@model("shot_dark_bomb")
def dark_bomb(m, n):
    """Spreads threads of graphite that switch off power stations."""
    r = .20; m.hull([(1.2, .04, .04, .04, 0), (1.0, .14, .14, .14, 0), (.7, r, r, r, 0), (-.8, r, r, r, 0), (-1.05, .15, .15, .15, 0)], "bomb_grey", seg=20, fine=2); ring(m, .5, r, "screen", .06); ring(m, -.2, r, "band_black", .25); fins(m, -.95, .15, .22, .40, .3, .7, color="stealth2", t=.015); m.mark("tail", (-1.2, 0, 0))

@model("shot_tac_nuke")
def tac_nuke(m, n):
    """Small atomic bomb for fighters: slim, silver, with a dark red nose."""
    r = .17; m.hull([(1.85, .03, .03, .03, 0), (1.7, .10, .10, .10, 0), (1.15, r, r, r, 0), (-1.0, r, r, r, 0), (-1.7, .12, .12, .12, 0)], "silver", seg=22, fine=2); m.hull([(1.87, .032, .032, .032, 0), (1.70, .105, .105, .105, 0), (1.45, .148, .148, .148, 0)], "band_red", seg=22, fine=2); ring(m, .9, r, "steel", .04); ring(m, -.2, r, "band_black", .05); ring(m, -.9, r, "steel", .04); fins(m, -1.42, .13, .22, .46, .55, .4, color="round_grey", t=.02); m.box((.5, .012, .08), (.3, r, 0), "band_black", bevel=0, mirror=True); m.mark("tail", (-1.75, 0, 0))


# ---------------------------------------------------------------- shells and rockets
@model("shot_shell")
def shell(m, n):
    r = .0775; m.hull([(.46, .008, .008, .008, 0), (.40, .022, .022, .022, 0), (.22, .055, .055, .055, 0), (0, r, r, r, 0), (-.40, r, r, r, 0), (-.44, .066, .066, .066, 0)], "olive_dark", seg=14, fine=1); ring(m, -.32, r * 1.03, "gold", .04, 14); ring(m, .02, r, "band_yellow", .03, 14); m.mark("tail", (-.45, 0, 0))

@model("shot_mortar")
def mortar(m, n): m.hull([(.34, .01, .01, .01, 0), (.24, .045, .045, .045, 0), (.1, .06, .06, .06, 0), (-.12, .035, .035, .035, 0), (-.3, .02, .02, .02, 0)], "olive_dark", seg=12, fine=1); ring(m, .12, .06, "band_yellow", .03, 12); fins(m, -.27, .02, .04, .09, .2, .8, n=6, color="steel", t=.006); m.mark("tail", (-.32, 0, 0))

@model("shot_rocket")
def rocket(m, n):
    """Unguided rocket of launch pods and lorries."""
    r = .061; tube(m, -1.1, .85, r, "olive", 14); nose(m, .85, r, .45, "bomb_grey", .1, 14); ring(m, .8, r, "band_yellow", .05, 14); ring(m, -.2, r, "band_brown", .05, 14); fins(m, -1.0, r, .13, .24, .5, .5, color="steel", t=.01); back(m, -1.1, r)

@model("shot_rocket_heavy")
def rocket_heavy(m, n):
    """Heavy rocket, as thick as a tree trunk."""
    r = .135; tube(m, -1.9, 1.25, r, "olive", 18); nose(m, 1.25, r, .8, "olive_dark", .06, 18); ring(m, 1.2, r, "steel", .05); ring(m, .8, r, "band_yellow", .07); ring(m, -.4, r, "band_brown", .07); fins(m, -1.68, r, .19, .36, .5, .45, color="steel", t=.015); back(m, -1.9, r)

@model("shot_grenade_rocket")
def grenade_rocket(m, n):
    """Shoulder-fired rocket with a thick cone for a head."""
    m.hull([(.50, .01, .01, .01, 0), (.42, .02, .02, .02, 0), (.16, .046, .046, .046, 0), (.0, .044, .044, .044, 0), (-.14, .02, .02, .02, 0)], "olive", seg=14, fine=1); tube(m, -.55, -.1, .02, "steel", 10); fins(m, -.48, .02, .09, .1, .4, .6, color="steel", t=.006); back(m, -.55, .03)
