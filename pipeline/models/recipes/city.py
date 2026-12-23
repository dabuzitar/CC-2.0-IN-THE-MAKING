"""
City buildings in five regional styles: western, eastern, desert, oriental, tropical.
File names are <building>_<style>, for example city_house_desert. Walls painted with a FACADE or GLASS
paint get their windows from the model shader, so they stay cheap and light up at night.
"""
import math, random
import kit
from kit import model, paint, PAINT
from recipe_buildings import ac, dish, flagpole, lamp_post, parapet, windows, tank_v

FACADE, GLASS = .25, .75
STYLES = {
    # wall colours, trim, roof colour, flat roof?
    "western": dict(walls=[(.62, .36, .27), (.80, .74, .62), (.72, .70, .66), (.55, .47, .40)], trim=(.88, .86, .80), roof=(.36, .17, .13), flat=False, glass=(.30, .42, .50)),
    "eastern": dict(walls=[(.66, .66, .62), (.72, .62, .48), (.56, .60, .62), (.74, .70, .58)], trim=(.82, .82, .80), roof=(.20, .33, .30), flat=False, glass=(.28, .36, .42)),
    "desert": dict(walls=[(.80, .68, .50), (.86, .80, .70), (.74, .58, .42), (.88, .84, .76)], trim=(.92, .88, .80), roof=(.70, .58, .43), flat=True, glass=(.30, .44, .46)),
    "oriental": dict(walls=[(.84, .82, .77), (.70, .70, .68), (.78, .68, .56), (.60, .58, .56)], trim=(.52, .13, .10), roof=(.19, .21, .23), flat=False, glass=(.26, .40, .46)),
    "tropical": dict(walls=[(.86, .72, .44), (.52, .72, .70), (.86, .60, .50), (.80, .82, .74)], trim=(.94, .94, .90), roof=(.42, .24, .16), flat=False, glass=(.28, .46, .50)),
}


def colours(m, name):
    """Registers wall0..3, facade0..3, trim, roof and glasswall for the style in the model name."""
    style = name.rsplit("_", 1)[1]; s = STYLES[style]
    for i, w in enumerate(s["walls"]): paint(f"wall{i}", *w, kit.PLAIN, 0, .85); paint(f"facade{i}", *w, FACADE, 0, .85)
    paint("trim", *s["trim"], kit.PLAIN, 0, .8); paint("roof", *s["roof"], kit.PLAIN, .05, .75); paint("glasswall", *s["glass"], GLASS, .55, .16); paint("lawn", .22, .34, .13, kit.PLAIN, 0, .95); paint("paving", .60, .57, .52, kit.PLAIN, 0, .9)
    return style, s


def styled(*names, longest=None):
    """Registers one recipe for all five styles."""
    def wrap(fn): return model(*[f"{n}_{s}" for n in names for s in STYLES], longest=longest)(fn)
    return wrap


def gable(m, L, W, h, x, y, z, color="roof", over=.4, axis="x"):
    """Pitched roof with the ridge along the axis."""
    m.prism([(-W / 2 - over, -.05), (W / 2 + over, -.05), (.12, h), (-.12, h)], L + over * 1.6, (x, y, z), color, bevel=.03, rot=(0, 0, 90 if axis == "x" else 0))


def hip(m, L, W, h, x, y, z, color="roof", over=.5): m.box((L + over * 2, W + over * 2, h), (x, y, z + h / 2), color, bevel=.04, top=(max(.05, 1 - 1.5 * h / L), .1))


def eaves(m, L, W, h, x, y, z, color="roof"):
    """Curved roof with raised corners."""
    a, b = L / 2 + .9, W / 2 + .9
    import bmesh
    def build():
        bm = bmesh.new(); n = 4; rows = []
        for k in range(5):
            t = k / 4; sx, sy = a * (1 - t * .62), b * (1 - t * .92); zz = h * (t ** 1.5)
            ring = []
            for (x0, y0), (x1, y1) in (((-sx, -sy), (sx, -sy)), ((sx, -sy), (sx, sy)), ((sx, sy), (-sx, sy)), ((-sx, sy), (-sx, -sy))):
                for i in range(n): u = i / n; lift = (1 - t) ** 2 * .55 * abs(2 * u - 1) ** 3; ring.append(bm.verts.new((x0 + (x1 - x0) * u, y0 + (y1 - y0) * u, zz + lift)))
            rows.append(ring)
        c = len(rows[0])
        for p, q in zip(rows, rows[1:]):
            for i in range(c): bm.faces.new((p[i], p[(i + 1) % c], q[(i + 1) % c], q[i]))
        bm.faces.new(rows[-1]); bm.faces.new(rows[0][::-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return bm
    m._emit(build, (x, y, z), (0, 0, 0), color); m.box((L * .42, .28, .3), (x, y, z + h + .1), "trim", bevel=.05)


def dome(m, r, x, y, z, color="copper", drum=1.2, spire=True):
    m.cyl(r * 1.02, drum, (x, y, z + drum / 2), "trim", seg=24); [m.box((.05, r * .2, drum * .6), (x + math.cos(a * math.tau / 10) * r * 1.02, y + math.sin(a * math.tau / 10) * r * 1.02, z + drum / 2), "window", bevel=0, rot=(0, 0, a * 36)) for a in range(10)]; m.ball(r, (x, y, z + drum), color, scale=(1, 1, .95), seg=24, half=True)
    if spire: m.cyl(.12, 1.8, (x, y, z + drum + r + .6), "gold", seg=8, r2=.02); m.ball(.2, (x, y, z + drum + r + .2), "gold", seg=8)


def roof_for(m, style, s, L, W, x, y, z, big=False):
    if style == "desert": parapet(m, L + .1, W + .1, x, y, z, "wall1", .7); m.cyl(.55, 1.1, (x - L * .25, y + W * .2, z + .9), "white", seg=12); m.box((.9, .9, .3), (x - L * .25, y + W * .2, z + .2), "steel", bevel=.02)
    elif style == "oriental": eaves(m, L, W, 1.9 if not big else 2.8, x, y, z)
    elif style == "tropical": hip(m, L, W, 1.6 if not big else 2.4, x, y, z, over=.8)
    else: gable(m, L, W, 2.0 if not big else 2.8, x, y, z)


@styled("city_house", longest=4)
def house(m, n):
    style, s = colours(m, n); k = m.jitter.randrange(4); r = m.jitter; m.box((7.6, 7.6, .16), (0, 0, .02), "lawn", bevel=0); m.box((3.4, 1.2, .18), (2.1, .3, .03), "paving", bevel=0)
    L, W, H = 5.0, 5.4, 4.6; m.box((L, W, H), (-.6, .2, H / 2), f"wall{k}", bevel=.05); m.box((L + .1, W + .1, .3), (-.6, .2, .15), "trim", bevel=.02); m.box((L + .08, W + .08, .16), (-.6, .2, 2.4), "trim", bevel=.02)
    for y in (-1.5, 1.8): windows(m, y - .01, y + .01, 1.92, 3.5, 1, axis="y"); windows(m, y - .01, y + .01, -3.12, 3.5, 1, axis="y")
    windows(m, -1.71, -1.7, 1.92, 1.4, 1, 1.3, 1.1, axis="y"); windows(m, -2.8, 1.6, 2.92, 1.4, 2); windows(m, -2.8, 1.6, 2.92, 3.5, 2); windows(m, -2.8, 1.6, -2.52, 1.4, 2); windows(m, -2.8, 1.6, -2.52, 3.5, 2); m.box((.1, 1.0, 2.0), (1.93, .6, 1.0), "wood", bevel=.02); m.box((.9, 1.7, .12), (2.3, .6, 2.2), "roof", bevel=.02)
    roof_for(m, style, s, L, W, -.6, .2, H)
    if style in ("western", "eastern"): m.box((.6, .6, 1.8), (-1.8, 1.5, H + 1.6), "brick", bevel=.03); m.mark("smoke", (-1.8, 1.5, H + 2.6))
    if style == "tropical": m.box((1.8, 5.4, .1), (2.6, .2, 2.5), "roof", bevel=.02, rot=(0, 6, 0)); [m.cyl(.07, 2.4, (3.3, y, 1.2), "trim", seg=6) for y in (-2.2, 2.6)]
    for i in range(6): m.box((.08, .9, .8), (3.6, -3.2 + i * 1.25, .45), "wood" if style != "desert" else "wall1", bevel=.01) if i not in (2, 3) else None
    m.ball(.7, (-3.2, -3.1, .5), "leaf", seg=8, scale=(1, 1, .8)); m.ball(.5, (2.8, 3.1, .4), "leaf", seg=8)


@styled("city_shop", longest=4)
def shop(m, n):
    style, s = colours(m, n); k = m.jitter.randrange(4); m.box((7.8, 7.8, .16), (0, 0, .02), "paving", bevel=0); H = 4.6; m.box((6.2, 6.6, H), (-.5, 0, H / 2), f"wall{k}", bevel=.05); m.box((.1, 5.8, 2.0), (2.62, 0, 1.25), "glass", bevel=0); [m.box((.14, .1, 2.0), (2.63, -2.9 + i * 1.45, 1.25), "trim", bevel=0) for i in range(5)]
    c = ("hazard", "navy", "copper", "warhead")[k]
    for i in range(8): m.box((1.3, .74, .06), (3.15, -2.6 + i * .745, 2.55), c if i % 2 else "white", bevel=0, rot=(0, 16, 0))
    m.box((.16, 4.6, .8), (2.66, 0, 3.4), c, bevel=.03); m.box((.04, 3.6, .34), (2.76, 0, 3.4), "lamp", bevel=0); windows(m, -2.8, 1.8, 3.32, 3.3, 3); windows(m, -2.8, 1.8, -3.32, 3.3, 3); parapet(m, 6.3, 6.7, -.5, 0, H, "trim", .5); ac(m, -1.6, 1.4, H, .8); ac(m, -1.6, -1.2, H, .8); m.crate((.7, .7, .5), (3.2, 2.9, .35), "wood")
    if style == "oriental": eaves(m, 3.0, 4.6, 1.2, -.4, 0, H + .4)


@styled("city_apartment", longest=6)
def apartment(m, n):
    style, s = colours(m, n); k = m.jitter.randrange(4); m.box((11.6, 11.6, .16), (0, 0, .02), "paving", bevel=0); m.box((3.0, 10.6, .2), (4.1, 0, .04), "lawn", bevel=0); L, W, H = 7.0, 10.0, 19.2 if style != "desert" else 16.0
    m.box((L, W, H), (-1.6, 0, H / 2), f"facade{k}", bevel=.05); m.box((L + .16, W + .16, 1.0), (-1.6, 0, .5), "trim", bevel=.03)
    for f in range(1, int(H / 3.2)):
        z = f * 3.2
        for y in (-3.3, 0, 3.3): m.box((1.2, 2.3, .14), (2.4, y, z + .1), "trim", bevel=.02); m.box((.06, 2.3, .75), (2.98, y, z + .5), "team2" if False else ("glass" if style == "western" else f"wall{(k + 1) % 4}"), bevel=.01)
    parapet(m, L + .1, W + .1, -1.6, 0, H, "trim", .6); m.box((2.4, 3.0, 2.2), (-2.4, 0, H + 1.1), f"wall{k}", bevel=.05); ac(m, -3.6, 3.2, H); ac(m, -.6, -3.2, H); m.cyl(.7, 1.6, (-.2, 3.4, H + 1.2), "steel" if style != "desert" else "white", seg=12); m.box((.1, 1.8, 2.3), (1.92, 0, 1.2), "glass", bevel=0); m.box((1.6, 2.8, .16), (2.6, 0, 2.6), "trim", bevel=.02)
    if style in ("oriental",): eaves(m, L * .6, W * .5, 1.8, -1.6, 0, H + 2.1)
    if style == "eastern": gable(m, W, L, 2.2, -1.6, 0, H, axis="y")
    for y in (-4.2, 4.2): m.ball(.8, (4.4, y, .7), "leaf", seg=8)


@styled("city_office", longest=6)
def office(m, n):
    style, s = colours(m, n); k = m.jitter.randrange(4); m.box((11.6, 11.6, .16), (0, 0, .02), "paving", bevel=0); H = 25.0; m.box((9.4, 9.4, 4.4), (0, 0, 2.2), "trim", bevel=.06); m.box((.1, 7.0, 2.8), (4.7, 0, 1.7), "glass", bevel=0); m.box((8.4, 8.4, H - 4.4), (0, 0, 4.4 + (H - 4.4) / 2), "glasswall" if k % 2 else f"facade{k}", bevel=.06)
    for sx in (-1, 1): m.box((.5, .5, H - 4), (sx * 4.1, 4.1, 4.4 + (H - 4) / 2), "trim", bevel=.04, mirror=True)
    m.box((8.8, 8.8, .7), (0, 0, H + .2), "trim", bevel=.05); m.box((3.6, 5.2, 2.2), (-1, 0, H + 1.5), f"wall{k}", bevel=.05); ac(m, 2.4, 2.2, H + .5, 1.2); ac(m, 2.4, -2.2, H + .5, 1.2); m.antenna((-2.4, 1.8, H + 2.5), 4.0); m.box((2.0, 5.0, .18), (5.2, 0, 3.4), "trim", bevel=.03); m.box((.06, 3.4, 1.0), (4.26, 0, H - 1.6), "lamp", bevel=0)


@styled("city_tower", longest=8)
def tower(m, n):
    style, s = colours(m, n); r = m.jitter; m.box((11.6, 11.6, .16), (0, 0, .02), "paving", bevel=0); m.box((10.6, 10.6, 5.0), (0, 0, 2.5), "trim", bevel=.08); m.box((10.64, 8.4, 3.2), (0, 0, 1.9), "glass", bevel=0); m.box((8.4, 10.64, 3.2), (0, 0, 1.9), "glass", bevel=0)
    if style in ("western", "tropical"):
        m.box((8.4, 8.4, 26), (0, 0, 18), "glasswall", bevel=.08); m.box((6.8, 6.8, 12), (0, 0, 37), "glasswall", bevel=.08); [m.box((.36, .36, 26), (sx * 4.2, 4.2, 18), "trim", bevel=.03, mirror=True) for sx in (-1, 1)]; m.box((7.1, 7.1, .6), (0, 0, 43.2), "trim", bevel=.05); m.box((3.4, 3.4, 2.4), (0, 0, 44.6), "grey", bevel=.05); m.cyl(.16, 8, (0, 0, 49.5), "steel", seg=8, r2=.04); m.ball(.16, (0, 0, 53.6), "red_lamp", seg=8)
    elif style == "eastern":
        m.box((8.6, 8.6, 24), (0, 0, 17), "facade0", bevel=.08); m.box((6.4, 6.4, 8), (0, 0, 33), "facade3", bevel=.08); m.box((4.2, 4.2, 5), (0, 0, 39.5), "facade3", bevel=.06); m.cyl(1.6, 5, (0, 0, 44.4), "roof", seg=8, r2=.1); m.ball(.4, (0, 0, 47), "gold", seg=8); [m.box((1.4, 1.4, 2.6), (sx * 3.4, 3.4, 30.2), "trim", bevel=.05, mirror=True, top=(.3, .3)) for sx in (-1, 1)]
    elif style == "desert":
        m.loft([(5, 4.3, 4.3, 0, 3.0), (20, 3.7, 3.7, 0, 3.0), (34, 2.8, 2.8, 0, 2.6), (43, 1.7, 1.7, 0, 2.2), (46, .5, .5, 0, 2)], "glasswall", axis="z", seg=24, smooth=True); [m.cyl(r0, .4, (0, 0, z), "trim", seg=28) for r0, z in ((4.05, 14), (3.5, 24), (2.7, 35))]; m.cyl(.14, 7, (0, 0, 49), "gold", seg=8, r2=.03)
    else:
        for i in range(5): w = 8.6 - i * .9; m.box((w, w, 6.6), (0, 0, 8.4 + i * 7.2), "facade0" if i % 2 else "glasswall", bevel=.06); m.box((w + 1.1, w + 1.1, .5), (0, 0, 11.95 + i * 7.2), "roof", bevel=.05, top=(.9, .9)); m.box((w + .5, w + .5, .24), (0, 0, 11.6 + i * 7.2), "trim", bevel=.02)
        eaves(m, 3.6, 3.6, 2.4, 0, 0, 41.2); m.cyl(.14, 5, (0, 0, 46), "gold", seg=8, r2=.03)
    ac(m, 4.0, 4.0, 5.0); ac(m, -4.0, -4.0, 5.0)


@styled("city_school", longest=5)
def school(m, n):
    style, s = colours(m, n); m.box((15.6, 15.6, .16), (0, 0, .02), "paving", bevel=0); m.box((6.6, 9.0, .18), (3.6, -2.4, .03), "copper", bevel=0); m.box((6.0, .1, .19), (3.6, -2.4, .035), "line", bevel=0); m.cyl(1.2, .19, (3.6, -2.4, .036), "line", seg=20); m.cyl(1.08, .192, (3.6, -2.4, .037), "copper", seg=20)
    m.box((5.0, 14.0, 6.6), (-4.6, 0, 3.3), "facade1", bevel=.06); m.box((7.6, 4.4, 5.2), (2.0, 4.8, 2.6), "facade3", bevel=.06); m.box((5.2, 14.2, .5), (-4.6, 0, .25), "trim", bevel=.02)
    if style in ("desert",): parapet(m, 5.1, 14.1, -4.6, 0, 6.6, "trim"); parapet(m, 7.7, 4.5, 2, 4.8, 5.2, "trim"); dome(m, 1.6, -4.6, 0, 6.6, "copper", .8)
    else: gable(m, 14, 5, 2.0, -4.6, 0, 6.6, axis="y"); gable(m, 7.6, 4.4, 1.6, 2.0, 4.8, 5.2)
    m.box((1.8, 1.8, 3.6), (-4.6, 0, 8.6), "trim", bevel=.05); m.cyl(.7, .06, (-3.66, 0, 9.4), "white", "x", seg=18); m.box((.06, .06, .5), (-3.6, 0, 9.6), "dark", bevel=0); hip(m, 1.8, 1.8, 1.3, -4.6, 0, 10.4, over=.2); m.box((.1, 2.0, 2.4), (-2.06, 0, 1.2), "glass", bevel=0); flagpole(m, .2, .8, .1, 6); m.box((.1, 3.6, .7), (-2.04, 0, 3.0), "lamp", bevel=0); [m.ball(.9, (x, y, .7), "leaf", seg=8) for x, y in ((6.8, 6.8), (6.8, -7.0), (-.8, -7.0))]


@styled("city_hospital", longest=5)
def hospital(m, n):
    style, s = colours(m, n); paint("cross", .05, .48, .24); paint("facadew", .88, .89, .88, FACADE, 0, .7); m.box((15.6, 15.6, .16), (0, 0, .02), "paving", bevel=0); m.box((7.4, 13.4, 12.8), (-3.2, 0, 6.4), "facadew", bevel=.08); m.box((6.4, 7.0, 6.4), (3.6, 2.8, 3.2), "facadew", bevel=.08); parapet(m, 7.5, 13.5, -3.2, 0, 12.8, "trim"); parapet(m, 6.5, 7.1, 3.6, 2.8, 6.4, "trim")
    m.cyl(2.7, .1, (-3.2, 3.0, 12.9), "asphalt", seg=24); m.cyl(2.4, .11, (-3.2, 3.0, 12.91), "line", seg=24); m.cyl(2.2, .12, (-3.2, 3.0, 12.915), "asphalt", seg=24); m.box((.4, 2.0, .13), (-3.8, 3.0, 12.92), "line", bevel=0); m.box((.4, 2.0, .13), (-2.6, 3.0, 12.92), "line", bevel=0); m.box((1.0, .4, .13), (-3.2, 3.0, 12.92), "line", bevel=0)
    for x, y, rot in ((.56, -3.6, 0), (-3.2, 6.78, 90)): m.box((.1, 2.2, .7), (x, y, 10.6), "cross", bevel=.01, rot=(0, 0, rot)); m.box((.1, .7, 2.2), (x, y, 10.6), "cross", bevel=.01, rot=(0, 0, rot))
    m.box((3.4, 3.6, .3), (5.4, -3.4, 3.2), "trim", bevel=.04); [m.cyl(.14, 3.1, (6.7, y, 1.6), "trim", seg=8) for y in (-4.9, -1.9)]; m.box((.1, 2.6, 2.3), (.54, -3.4, 1.2), "glass", bevel=0); m.box((.12, 2.8, .5), (7.1, -3.4, 3.2), "red_lamp", bevel=.02); ac(m, -4.6, -4.4, 12.8, 1.2); ac(m, -2.0, -4.4, 12.8, 1.2); m.box((2.6, 2.4, 2.2), (-3.2, -1.6, 13.9), "trim", bevel=.05); flagpole(m, 6.8, 7.0, .1, 6)


@styled("city_landmark", longest=5)
def landmark(m, n):
    style, s = colours(m, n); m.box((15.8, 15.8, .16), (0, 0, .02), "paving", bevel=0)
    for i in range(3): m.box((13.6 - i * .8, 13.6 - i * .8, .3), (0, 0, .25 + i * .3), "concrete", bevel=.04)
    z = 1.0
    if style in ("western", "eastern"):
        m.box((9.4, 9.4, 7), (-.8, 0, z + 3.5), "wall1", bevel=.08); m.box((9.8, 9.8, .7), (-.8, 0, z + 7.2), "trim", bevel=.06); [m.cyl(.36, 6.2, (5.0, -4.0 + i * 1.6, z + 3.1), "trim", seg=14, bevel=.04) for i in range(6)]; m.box((2.2, 9.6, .8), (4.8, 0, z + 6.6), "trim", bevel=.05); m.prism([(-5, 0), (5, 0), (0, 1.9)], 2.2, (4.8, 0, z + 7.0), "trim", bevel=.05, rot=(0, 0, 90)); windows(m, -4.4, 2.8, 4.76, z + 3.6, 5, .8, 2.8); windows(m, -4.4, 2.8, -4.76, z + 3.6, 5, .8, 2.8); m.box((.1, 1.6, 3.2), (3.95, 0, z + 1.6), "wood", bevel=.02)
        dome(m, 3.0, -.8, 0, z + 7.4, "copper" if style == "western" else "gold", 2.4)
        if style == "eastern": [dome(m, 1.1, -.8 + sx * 3.4, sy * 3.4, z + 7.4, "copper", 1.6) for sx in (-1, 1) for sy in (-1, 1)]
    elif style == "desert":
        m.box((10.4, 10.4, 6.4), (0, 0, z + 3.2), "wall1", bevel=.08); parapet(m, 10.6, 10.6, 0, 0, z + 6.4, "trim", .8); dome(m, 3.6, 0, 0, z + 6.4, "wall3", 1.8); [m.cyl(.8, 13, (sx * 5.6, sy * 5.6, z + 6.5), "wall1", seg=12, r2=.6) for sx in (-1, 1) for sy in (-1, 1)]; [m.cyl(1.0, .5, (sx * 5.6, sy * 5.6, z + 10.4), "trim", seg=12) for sx in (-1, 1) for sy in (-1, 1)]; [m.ball(.75, (sx * 5.6, sy * 5.6, z + 13.0), "copper", seg=12, scale=(1, 1, 1.3)) for sx in (-1, 1) for sy in (-1, 1)]
        for i in range(3): m.box((.12, 1.7, 4.0), (5.22, -3.0 + i * 3.0, z + 2.2), "window", bevel=.02); m.cyl(.85, .12, (5.22, -3.0 + i * 3.0, z + 4.2), "window", "x", seg=16); windows(m, -3.8, 3.8, 5.24, z + 3, 3, 1.2, 3.0); windows(m, -3.8, 3.8, -5.24, z + 3, 3, 1.2, 3.0)
    elif style == "oriental":
        for i, (w, h) in enumerate(((10.4, 4.0), (8.0, 3.4), (5.8, 3.0))):
            base = z + (0, 5.6, 10.4)[i]; m.box((w, w, h), (0, 0, base + h / 2), "wall0", bevel=.05); [m.cyl(.24, h, (sx * (w / 2 + .1), -w / 2 + k * w / 4, base + h / 2), "trim", seg=10) for sx in (-1, 1) for k in range(5)]; [m.box((w / 6, .1, h * .6), (-w / 3 + k * w / 3, sy * (w / 2 + .02), base + h * .5), "window", bevel=0) for sy in (-1, 1) for k in range(3)]; eaves(m, w + 1.0, w + 1.0, 1.7, 0, 0, base + h)
        m.cyl(.16, 3, (0, 0, z + 16.6), "gold", seg=8, r2=.04)
    else:
        m.box((10.4, 7.2, 6.2), (-.8, 0, z + 3.1), "wall0", bevel=.08); gable(m, 10.4, 7.2, 3.4, -.8, 0, z + 6.2, over=.6); m.box((3.0, 3.0, 12), (4.2, 0, z + 6), "wall3", bevel=.08); m.box((3.3, 3.3, .4), (4.2, 0, z + 8.0), "trim", bevel=.03); hip(m, 3.0, 3.0, 3.6, 4.2, 0, z + 12, over=.3); [m.box((.1, 1.0, 1.8), (5.74, 0, z + h), "window", bevel=.02) for h in (6.0, 10.2)]; m.cyl(.8, .08, (5.74, 0, z + 3.9), "glass", "x", seg=18); m.box((.1, 1.6, 2.6), (5.74, 0, z + 1.3), "wood", bevel=.02); windows(m, -5.4, 2.0, 3.66, z + 3.2, 5, .8, 2.6); windows(m, -5.4, 2.0, -3.66, z + 3.2, 5, .8, 2.6)
    flagpole(m, 7.0, 6.6, .1, 6)


@model("route_strait", "route_canal", "route_port", "route_pass", "route_pipeline", "route_bridge", longest=4)
def route(m, n):
    """Set piece that shows what kind of trade route is being fought over."""
    kind = n[6:]
    if kind in ("strait", "port"):
        m.cyl(2.2, 1.4, (0, 0, .7), "concrete2", seg=20, bevel=.1); [m.cyl(1.7 - i * .14, 2.4, (0, 0, 2.6 + i * 2.4), "white" if i % 2 else "warhead", seg=20, r2=1.56 - i * .14) for i in range(5)]; m.cyl(1.5, .3, (0, 0, 13.5), "concrete", seg=20); m.cyl(.85, 1.5, (0, 0, 14.4), "lamp", seg=14); m.ball(1.1, (0, 0, 15.1), "warhead", seg=16, half=True); m.mark("beacon", (0, 0, 14.4)); m.mark("flag", (0, 0, 17)); m.cyl(.06, 1.6, (0, 0, 16.4), "chrome", seg=6)
    elif kind == "canal":
        for s in (-1, 1): m.box((2.0, 2.2, 7), (0, s * 3.4, 3.5), "concrete", bevel=.12); m.box((2.6, 2.8, .7), (0, s * 3.4, 7.2), "camo2", bevel=.06); m.box((.08, 1.6, .7), (1.04, s * 3.4, 5.8), "window", bevel=0)
        m.box((.6, 4.8, 3.4), (0, 0, 3.0), "steel", bevel=.05); [m.box((.7, 4.8, .2), (0, 0, 1.6 + i * .8), "hazard", bevel=0) for i in range(4)]; m.box((1.0, 6.4, .5), (0, 0, 6.6), "yellow", bevel=.04); m.cyl(.08, 5, (0, 3.4, 10), "chrome", seg=7); m.mark("flag", (0, 3.4, 12.4)); m.mark("beacon", (0, -3.4, 8.2))
    elif kind == "pipeline":
        m.box((6, 6, .4), (0, 0, .2), "concrete2", bevel=.05); [m.cyl(.45, 8, (0, y, 1.5), "copper", "x", seg=14) for y in (-1.6, 0, 1.6)]; [m.cyl(.62, .3, (x, y, 1.5), "steel", "x", seg=14) for x in (-2, 0, 2) for y in (-1.6, 0, 1.6)]; [m.cyl(.45, .1, (0, y, 2.9), "warhead", seg=14) for y in (-1.6, 0, 1.6)]; [m.cyl(.07, 1.0, (0, y, 2.3), "steel", seg=6) for y in (-1.6, 0, 1.6)]; m.box((2.2, 2, 2.4), (-2.2, 4.2, 1.2), "camo", bevel=.06); m.cyl(.08, 8, (2.6, 3.4, 4), "chrome", seg=7); m.mark("flag", (2.6, 3.4, 7.9)); m.mark("beacon", (-2.2, 4.2, 2.8)); m.mark("smoke", (0, 0, 3))
    else:
        for s in (-1, 1): m.box((2.2, 2.0, 6), (0, s * (3.6 if kind == "pass" else 7.4), 3), "concrete", bevel=.12); m.box((2.6, 2.4, .6), (0, s * (3.6 if kind == "pass" else 7.4), 6.2), "camo2", bevel=.05); m.box((.08, 1.2, .6), (1.14, s * (3.6 if kind == "pass" else 7.4), 4.6), "window", bevel=0)
        w = 7.4 if kind == "pass" else 15; m.box((1.2, w, .9), (0, 0, 6.6), "concrete", bevel=.06); m.box((.1, w * .5, .6), (.64, 0, 6.6), "lamp", bevel=0); y = 3.6 if kind == "pass" else 7.4; m.cyl(.08, 5, (0, y, 8.8), "chrome", seg=7); m.mark("flag", (0, y, 11.2)); m.mark("beacon", (0, -y, 7.0))
