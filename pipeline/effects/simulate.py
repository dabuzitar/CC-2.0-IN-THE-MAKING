"""
Simulates explosions, fire and smoke with real fluid dynamics and renders them frame by frame.
Started by "pipeline/make.py effects", which runs it in Blender without a window.

    blender --background --python simulate.py -- <recipe> <work folder> [--res=128] [--size=512] [--samples=40] [--frames=64]

One render holds everything the game needs, because the three light sources have pure colours and the smoke is grey:
    red = light from above, green = glow of the fire, blue = light from the side, alpha = opacity.
pack.py turns the pictures into one sheet per effect. To change an effect, edit its recipe below.
"""

import bpy, json, math, os, random, sys, time
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1 :]
NAME, WORK = ARGS[0], os.path.abspath(ARGS[1])
OPT = dict(a[2:].split("=") for a in ARGS[2:] if a.startswith("--"))
FAST = "fast" in OPT


# ---------------------------------------------------------------- recipes
class Recipe:
    """What burns, how it moves and how it is filmed. Lengths are metres of a large bomb, times are frames (24 per second)."""

    box = (13, 13, 13)  # simulated space, standing on the ground
    span = 150  # simulated frames
    tilt = 40  # the camera looks down by this angle
    view = 13.0  # width of the picture
    look = 4.6  # height of the middle of the picture
    pace = 1.55  # > 1: the start is shown with more frames than the end
    thick, fire, sharp = 7.0, 16.0, 1.5
    rough = 0.8  # strength of the finest turbulence
    settings = {}
    seed = 1
    floor, loop, angles, times = True, False, 1, ()
    sculpted = False  # True: the shape comes from mushroom.py instead of the fluid

    def emit(self, rng):
        raise NotImplementedError


RECIPES = {}


def recipe(name):
    def wrap(cls):
        RECIPES[name] = cls
        return cls

    return wrap


def burst(rng, count, reach, size, up=(0.05, 1.0), z=0.5, fuel=1.6, smoke=1.0, stop=5, kind="BOTH", push=1.0, heat=2.0, flat=1.0, delay=0):
    """Glowing lumps that fly apart and drag the burning gas with them; they give the fireball its knobbly shape."""
    out = []
    for i in range(count):
        a = rng.uniform(0, math.tau)
        s = rng.uniform(*up)
        c = math.sqrt(max(0, 1 - s * s))
        d = Vector((math.cos(a) * c, math.sin(a) * c, s * flat))
        far = rng.uniform(*reach)
        r = rng.uniform(*size)
        first = 1 + delay + (rng.randrange(3) if delay else 0)
        out.append(
            dict(
                size=r,
                kind=kind,
                fuel=fuel * rng.uniform(0.8, 1.2),
                smoke=smoke,
                heat=heat,
                push=push,
                on=(first, first + stop),
                path=[(first + t, Vector((0, 0, z)) + d * far * (1 - math.exp(-t * 0.55))) for t in range(0, stop + 3)],
            )
        )
    return out


@recipe("blast_a")
class BlastA(Recipe):
    """A big bomb on the ground: a rolling ball of fire that turns into a dark cloud and climbs."""

    box, view, look, span = (16.5, 16.5, 16), 16.5, 5.9, 132
    thick, fire, sharp = 22, 24, 2.6
    settings = dict(
        vorticity=0.12, alpha=0.25, beta=2.7, burning_rate=0.16, flame_smoke=1.1, flame_vorticity=0.6, flame_ignition=2.0, flame_max_temp=4.0
    )

    def emit(self, rng):
        return burst(rng, 22, (1.0, 2.9), (0.45, 0.85), up=(0.02, 0.95), fuel=2.1) + burst(
            rng, 16, (2.4, 4.3), (0.13, 0.27), up=(0.05, 0.7), fuel=1.7, stop=6
        )


@recipe("blast_b")
class BlastB(BlastA):
    """The same bomb once more, with fingers of fire thrown out to the sides."""

    seed = 7

    def emit(self, rng):
        return burst(rng, 16, (0.8, 2.6), (0.5, 0.95), up=(0.2, 1.0), fuel=2.2) + burst(
            rng, 20, (2.6, 5.0), (0.13, 0.28), up=(0.1, 0.85), fuel=1.8, stop=6
        )


@recipe("air")
class Air(Recipe):
    """An explosion in the sky: a ragged ball without ground under it."""

    box, view, look, span, tilt, seed, floor = (14, 14, 14), 13.4, 7.2, 110, 25, 3, False
    thick, fire, sharp = 18, 24, 2.6
    settings = dict(
        vorticity=0.16, alpha=0.05, beta=1.2, burning_rate=0.2, flame_smoke=1.0, flame_vorticity=0.7, flame_ignition=1.6, flame_max_temp=3.0
    )

    def emit(self, rng):
        return burst(rng, 26, (0.8, 2.3), (0.4, 0.7), up=(-1, 1), z=6.4, fuel=1.9) + burst(
            rng, 18, (2.4, 4.2), (0.16, 0.3), up=(-1, 1), z=6.4, fuel=1.5, stop=6
        )


@recipe("dirt")
class Dirt(Recipe):
    """What a shell does to the ground: jets of earth shoot up and fall back, dust rolls outwards."""

    box, view, look, span, tilt, seed = (14, 14, 14), 14.0, 5.2, 110, 38, 5
    thick, fire, sharp = 14, 0, 1
    settings = dict(vorticity=0.14, alpha=-1.1, beta=0, use_dissolve_smoke=True, dissolve_speed=150)

    def emit(self, rng):
        jets = burst(rng, 54, (2.0, 9.0), (0.10, 0.24), up=(0.62, 1.0), z=0.2, kind="SMOKE", heat=0, stop=8, push=1.0)
        return (
            jets
            + burst(rng, 16, (1.0, 3.4), (0.3, 0.6), up=(0.45, 1.0), z=0.3, kind="SMOKE", heat=0, stop=6)
            + burst(rng, 16, (2.4, 4.6), (0.3, 0.5), up=(0.01, 0.10), z=0.3, kind="SMOKE", heat=0, stop=6)
        )


@recipe("carpet")
class Carpet(Recipe):
    """Burning fuel: a low, wide wave of fire that boils up and burns for a long time."""

    box, view, look, span, seed = (23, 23, 15), 21.5, 5.4, 170, 11
    thick, fire, sharp = 15, 24, 2.2
    settings = dict(
        vorticity=0.2, alpha=0.2, beta=2.6, burning_rate=0.13, flame_smoke=1.3, flame_vorticity=0.8, flame_ignition=1.8, flame_max_temp=3.4
    )

    def emit(self, rng):
        return burst(rng, 40, (2.0, 6.4), (0.4, 0.8), up=(0.02, 0.28), z=0.5, fuel=2.6, stop=7) + burst(
            rng, 10, (1.0, 3.5), (0.4, 0.7), up=(0.4, 0.9), fuel=2.2
        )


@recipe("burn")
class Burn(Recipe):
    """Flames that burn on and on. The end is blended into the start, so it repeats without a jump."""

    box, view, look, span, tilt, seed = (7, 7, 11), 8.0, 3.3, 134, 30, 4
    loop, first = True, 54
    thick, fire, sharp = 9, 20, 1.6
    settings = dict(
        vorticity=0.45,
        alpha=1.0,
        beta=6.0,
        burning_rate=0.42,
        flame_smoke=0.6,
        flame_vorticity=1.0,
        flame_ignition=2.0,
        flame_max_temp=3.6,
        use_dissolve_smoke=True,
        dissolve_speed=50,
    )

    def emit(self, rng):
        out = []
        for i in range(9):
            a, r = rng.uniform(0, math.tau), rng.uniform(0, 1.15)
            c = Vector((math.cos(a) * r, math.sin(a) * r, 0.22))
            w = rng.uniform(0.2, 0.5)
            q = rng.uniform(0, 6)
            out.append(
                dict(
                    size=rng.uniform(0.28, 0.5),
                    kind="BOTH",
                    fuel=rng.uniform(1.2, 2.0),
                    smoke=0.25,
                    heat=2.2,
                    push=0.6,
                    out=0.3,
                    vel=(0, 0, 1.2),
                    on=(1, 400),
                    path=[(t, c + Vector((math.sin(t * 0.21 + q), math.cos(t * 0.17 + q * 2), 0)) * w * 0.5) for t in range(1, 136, 6)],
                )
            )
        return out


@recipe("nuke")
class Nuke(Recipe):
    """The mushroom cloud. Its shape is sculpted in mushroom.py, because a real one is too large to simulate well."""

    box, view, look, span, tilt, pace, sculpted = (25, 25, 25.5), 25.0, 11.2, 1, 24, 1.45, True
    thick, fire, sharp = 5.5, 9, 1.5


@recipe("puffs")
class Puffs(Recipe):
    """Sixteen single clouds for smoke and dust of every kind: four moments, each seen from four sides."""

    box, view, look, span, tilt, seed, floor, angles = (9, 9, 9), 7.4, 4.5, 40, 25, 9, False, 4
    thick, fire, sharp, times = 3.6, 0, 1, (14, 21, 29, 38)
    settings = dict(vorticity=0.30, alpha=0.0, beta=0.0)

    def emit(self, rng):
        return burst(rng, 34, (0.1, 1.45), (0.45, 0.95), up=(-1, 1), z=4.5, kind="SMOKE", heat=0, stop=4)


# ---------------------------------------------------------------- scene
def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def fluid(o, kind):
    m = o.modifiers.new("Fluid", "FLUID")
    m.fluid_type = kind
    return m.domain_settings if kind == "DOMAIN" else m.flow_settings if kind == "FLOW" else m.effector_settings


def build(r):
    clear()
    sc = bpy.context.scene
    rng = random.Random(r.seed)
    sc.frame_start, sc.frame_end = 1, r.span
    sc.render.fps = 24
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, r.box[2] / 2))
    dom = bpy.context.object
    dom.scale = r.box
    bpy.ops.object.transform_apply(scale=True, location=False)
    dom.name = "Domain"
    d = fluid(dom, "DOMAIN")
    d.domain_type = "GAS"
    d.resolution_max = int(OPT.get("res", 72 if FAST else 144))
    d.use_adaptive_domain = True
    d.adapt_margin = 6
    d.adapt_threshold = 0.004
    d.additional_res = 0
    if "noise" in OPT:
        d.use_noise = True
        d.noise_scale = int(OPT["noise"])
        d.noise_strength = r.rough
        d.noise_pos_scale = 2.0
        d.noise_time_anim = 0.12
    d.use_adaptive_timesteps = True
    d.cfl_condition = 3.0
    d.timesteps_max = 6
    d.timesteps_min = 1
    d.time_scale = 1.0
    for side in ("front", "back", "left", "right", "top"):
        setattr(d, f"use_collision_border_{side}", False)
    d.use_collision_border_bottom = r.floor
    d.cache_type = "ALL"
    d.cache_frame_start, d.cache_frame_end = 1, r.span
    d.cache_directory = os.path.join(WORK, "cache")
    for k, v in r.settings.items():
        setattr(d, k, type(getattr(d, k))(v))
    for i, e in enumerate(r.emit(rng)):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=e["size"], location=e["path"][0][1])
        o = bpy.context.object
        o.name = f"Lump{i}"
        o.hide_render = True
        for v in o.data.vertices:
            v.co *= rng.uniform(0.75, 1.2)
        for t, p in e["path"]:
            o.location = p
            o.keyframe_insert("location", frame=t)
        f = fluid(o, "FLOW")
        f.flow_type = e["kind"]
        f.flow_behavior = "INFLOW"
        f.fuel_amount = e["fuel"]
        f.density = e["smoke"]
        f.temperature = e["heat"]
        f.surface_distance = 0.3
        f.subframes = 2
        f.use_initial_velocity = True
        f.velocity_factor = e["push"]
        f.velocity_normal = e.get("out", 0.6)
        if "vel" in e:
            f.velocity_coord = e["vel"]
        a, b = e["on"]
        for t, on in ((0, a <= 0), (a, True), (b, False)):
            f.use_inflow = on
            f.keyframe_insert("use_inflow", frame=t)
    return sc, dom, d


def sculpt(r):
    """A cloud whose shape is written as a file for every picture."""
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import openvdb
    from mushroom import Mushroom

    clear()
    sc = bpy.context.scene
    shape = Mushroom(int(OPT.get("res", 84 if FAST else 200)))
    cloud = bpy.data.volumes.new("Cloud")
    o = bpy.data.objects.new("Cloud", cloud)
    sc.collection.objects.link(o)

    def show(t, i):
        grids = []
        for name, values in zip(("density", "flame"), shape.at(t)):
            g = openvdb.FloatGrid()
            g.copyFromArray(values, tolerance=0.004)
            m = openvdb.createLinearTransform(voxelSize=shape.h)
            m.postTranslate(tuple(float(v) for v in shape.origin))
            g.transform = m
            g.name = name
            grids.append(g)
        file = os.path.join(WORK, f"cloud{i:03d}.vdb")
        openvdb.write(file, grids=grids)
        cloud.filepath = file
        if i > 0:
            os.remove(os.path.join(WORK, f"cloud{i - 1:03d}.vdb"))

    return sc, o, show


def material(dom, r):
    mat = bpy.data.materials.new("Cloud")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new
    out = N("ShaderNodeOutputMaterial")
    vol = N("ShaderNodeVolumePrincipled")
    L(vol.outputs[0], out.inputs["Volume"])

    def attr(name):
        n = N("ShaderNodeAttribute")
        n.attribute_name = name
        return n.outputs["Fac"]

    def calc(op, a, b):
        n = N("ShaderNodeMath")
        n.operation = op
        (L(a, n.inputs[0]) if not isinstance(a, (int, float)) else setattr(n.inputs[0], "default_value", a))
        (L(b, n.inputs[1]) if not isinstance(b, (int, float)) else setattr(n.inputs[1], "default_value", b))
        return n.outputs[0]

    smoke, flame = attr("density"), attr("flame")
    vol.inputs["Color"].default_value = (0.62, 0.62, 0.62, 1)
    vol.inputs["Density Attribute"].default_value = ""
    vol.inputs["Anisotropy"].default_value = 0.15
    L(calc("ADD", calc("MULTIPLY", smoke, r.thick), calc("MULTIPLY", flame, r.thick * 0.35)), vol.inputs["Density"])
    vol.inputs["Emission Color"].default_value = (0, 1, 0, 1)
    L(calc("MULTIPLY", calc("POWER", flame, r.sharp), r.fire), vol.inputs["Emission Strength"])
    vol.inputs["Blackbody Intensity"].default_value = 0
    vol.inputs["Temperature Attribute"].default_value = ""
    dom.data.materials.clear()
    dom.data.materials.append(mat)
    mat.cycles.volume_step_rate = 1.0


def film(sc, r):
    size = int(OPT.get("size", 160 if FAST else 512))
    cam = bpy.data.cameras.new("Cam")
    cam.type = "ORTHO"
    cam.ortho_scale = r.view
    co = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(co)
    sc.camera = co
    t = math.radians(r.tilt)
    away = Vector((0, -math.cos(t), math.sin(t)))
    co.location = Vector((0, 0, r.look)) + away * 40
    co.rotation_euler = (math.pi / 2 - t, 0, 0)
    cam.clip_end = 100

    def sun(colour, frm, power):
        l = bpy.data.lights.new("Sun", "SUN")
        l.color = colour
        l.energy = power
        l.angle = math.radians(6)
        o = bpy.data.objects.new("Sun", l)
        sc.collection.objects.link(o)
        o.rotation_euler = Vector(frm).to_track_quat("Z", "Y").to_euler()

    sun((1, 0, 0), (-0.12, -0.30, 1), 5.0)
    sun((0, 0, 1), (-1, -0.45, 0.28), 5.0)
    turn = bpy.data.objects.new("Turn", None)
    sc.collection.objects.link(turn)
    for o in [co] + [o for o in sc.collection.objects if o.type == "LIGHT"]:
        o.parent = turn
    w = bpy.data.worlds.new("Dark")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0, 0.05, 1)
    sc.render.engine = "CYCLES"
    c = sc.cycles
    p = bpy.context.preferences.addons["cycles"].preferences
    p.compute_device_type = "OPTIX"
    p.get_devices()
    for dev in p.devices:
        dev.use = dev.type == "OPTIX"
    c.device = "GPU"
    c.samples = int(OPT.get("samples", 12 if FAST else 40))
    c.use_adaptive_sampling = False
    c.volume_bounces = 3
    c.max_bounces = 4
    c.use_denoising = True
    c.denoiser = "OPENIMAGEDENOISE"
    c.denoising_use_gpu = True
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = size
    sc.render.resolution_percentage = 100
    sc.render.use_persistent_data = True
    sc.view_settings.view_transform = "Raw"
    sc.render.image_settings.file_format = "OPEN_EXR"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.image_settings.color_depth = "16"


def main():
    r = RECIPES[NAME]()
    os.makedirs(WORK, exist_ok=True)
    start = time.time()
    r.settings = dict(r.settings)
    for pair in filter(None, OPT.get("set", "").split(",")):  # quick experiments: --set=beta:2,thick:9
        k, v = pair.split(":")
        (r.settings.__setitem__(k, float(v)) if hasattr(bpy.types.FluidDomainSettings, k) or k in r.settings else setattr(r, k, float(v)))
    r.span = int(r.span)
    if r.sculpted:
        sc, dom, show = sculpt(r)
        material(dom, r)
        film(sc, r)
    else:
        sc, dom, d = build(r)
        material(dom, r)
        film(sc, r)
        bpy.context.view_layer.objects.active = dom
        dom.select_set(True)
        bpy.ops.fluid.bake_all()
    print(f"BAKED {NAME} {time.time() - start:.0f} s", flush=True)
    # where the ground point lies in the picture, measured from the lower edge
    foot = 0.5 - (r.look if r.floor else 0) * math.cos(math.radians(r.tilt)) / r.view
    json.dump(dict(foot=foot, pace=r.pace, loop=r.loop, times=len(r.times), fire=r.fire > 0), open(os.path.join(WORK, "info.json"), "w"))
    n = int(OPT.get("frames", 16 if FAST else 64))
    if r.sculpted:
        shots = [((i / (n - 1)) ** r.pace, 0) for i in range(n)]
    elif r.times:
        shots = [(t, a) for t in r.times for a in range(r.angles)]
    elif r.loop:
        over = n // 8
        shots = [(r.first + i * (r.span - r.first) / (n + over), 0) for i in range(n + over)]  # the surplus is blended over the start
    else:
        shots = [(1 + (r.span - 1) * (i / (n - 1)) ** r.pace, 0) for i in range(n)]
    for i, (t, a) in enumerate(shots):
        bpy.data.objects["Turn"].rotation_euler.z = a * math.tau / r.angles
        if r.sculpted:
            show(t, i)
        else:
            sc.frame_set(int(t), subframe=0)
        sc.render.filepath = os.path.join(WORK, f"f{i:03d}.exr")
        bpy.ops.render.render(write_still=True)
    n = len(shots)
    print(f"DONE {NAME} {n} pictures {time.time() - start:.0f} s", flush=True)
    sys.stdout.flush()
    os._exit(0)


main()
