"""
One command for every step that produces game files. Nothing opens a window.

    python pipeline/make.py models [name ...]      3D models (Blender)            -> game/models
    python pipeline/make.py textures [kind ...]    painted by code (numpy)        -> game/textures
    python pipeline/make.py icons                  photos of all models (engine)  -> game/icons
    python pipeline/make.py glyphs                 symbols of operations, strikes ..., mouse pointers -> game/icons
    python pipeline/make.py photos [id ...]        real photographs, chosen in photos/choices.json -> game/photos (needs the internet)
    python pipeline/make.py surfaces               photographed concrete, brick, metal ... for buildings (free, ambientCG.com)  -> game/textures/surface
    python pipeline/make.py leaves                 scanned leaves put together to branches (free, ambientCG.com)  -> game/textures/leaves.webp
    python pipeline/make.py effects [name ...]     explosions, fire and smoke as fluid simulation  -> game/textures/fx (hours)
    python pipeline/make.py flags [country ...]    flags, described in flags/flags.txt -> game/flags
    python pipeline/make.py globe                  the changed world map               -> game/globe
    python pipeline/make.py portraits [face ...]   the leaders, see portraits/leaders.txt -> game/portraits
    python pipeline/make.py sounds [name ...]      sound effects                       -> game/sounds
    python pipeline/make.py music [track ...]      composed and played by code         -> game/sounds/music
    python pipeline/make.py all                    everything above except photos and effects, takes a while

    python pipeline/make.py check                  lists files that the data names but that do not exist, and what has no photograph yet
    python pipeline/make.py test                   checks all data files and plays a few matches without graphics
    python pipeline/make.py export                 the finished Windows game           -> build/IronMeridian.exe

    python pipeline/make.py sheet out.png a,b,c    one picture with some models, to check them
    python pipeline/make.py battle out=x a=.. b=.. pictures of a match that plays by itself (see game/scripts/app/Tools.cs)
    python pipeline/make.py play out=x "do=..."    a robot with mouse and keyboard plays (see game/scripts/app/Robot.cs)
"""

import re, glob, os, shutil, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
HIDDEN = os.path.join(ROOT, "pipeline", "hidden_run.py")
BLENDER = (glob.glob(os.path.join(ROOT, "tools/blender/*/blender.exe")) or [""])[0]
GODOT = (glob.glob(os.path.join(ROOT, "tools/godot/*/Godot*_mono_win64.exe")) or [""])[0]
LOGS = os.path.join(os.environ.get("CLAUDE_JOB_DIR", os.path.join(ROOT, "build")), "tmp")
os.makedirs(LOGS, exist_ok=True)


def hidden(cmds, timeout=600):
    """Runs programs side by side on the invisible desktop and returns their output."""
    procs = []
    for i, cmd in enumerate(cmds):
        log = os.path.join(LOGS, f"make_{os.getpid()}_{i}.log")
        procs.append(
            (
                log,
                subprocess.Popen(
                    [sys.executable, HIDDEN, "--timeout", str(timeout), "--log", log, "--tail", "0", "--", *cmd],
                    stdout=subprocess.PIPE,
                    text=True,
                    cwd=ROOT,
                ),
            )
        )
    out, ok = [], True
    for log, p in procs:
        audit = p.communicate()[0]
        ok &= p.returncode == 0
        out.append(open(log, encoding="utf-8", errors="replace").read())
        print(audit.strip().splitlines()[-1])
    return out, ok


def models(names):
    n = 1 if len(names) in (1, 2) else 5
    base = [BLENDER, "--background", "--factory-startup", "--python", os.path.join(ROOT, "pipeline/models/build_models.py"), "--"]
    out, ok = hidden([base + [f"--share={i + 1}/{n}", *names] for i in range(n)])
    for text in out:
        for line in text.splitlines():
            if line.startswith(("DONE", "FAILED")) or "Error" in line or line.startswith("  File") and "recipes" in line:
                print(line)
    return ok


def textures(names):
    return subprocess.run([sys.executable, os.path.join(ROOT, "pipeline/textures/make_textures.py"), *names]).returncode == 0


def surfaces(names):
    """Photographed concrete, brick, metal ... for buildings; loads the free originals when they are missing."""
    return (
        subprocess.run(
            [sys.executable, "-I", os.path.join(ROOT, "pipeline/textures/make_surfaces.py"), os.path.join(ROOT, "tools/surfaces"), os.path.join(ROOT, "game/textures/surface")]
        ).returncode
        == 0
    )


def leaves(names):
    """The branches that trees, bushes and grass wear."""
    return wait(python("textures/make_leaves.py", os.path.join(ROOT, "tools/surfaces"), os.path.join(GAME, "textures/leaves.webp"), isolated=True))


def engine(args, timeout=240, size="640x360"):
    """Runs the project itself in the engine, hidden and silent."""
    out, ok = hidden([[GODOT, "--path", os.path.join(ROOT, "game"), "--windowed", "--resolution", size, "--", *args]], timeout)
    lines, trace = [], False
    for l in out[0].splitlines():
        if "backtrace (most recent" in l:
            trace = True
            continue
        if trace and re.match(r"\s+\[\d+\]", l):
            if ".cs:" in l and "game\\scripts" in l:
                lines.append("      " + l.split("scripts\\")[-1].rstrip(")"))
            continue
        trace = False
        if re.match(r"\s*\d+ \|", l) or not l.strip() or l.startswith(("Godot Engine", "Vulkan", "OpenGL", "D3D12", "TextServer")):
            continue
        if l not in lines[-6:]:
            lines.append(l)
    text = "\n".join(lines)
    print(text[-3500:])
    return ok


def build():
    return (
        subprocess.run(["dotnet", "build", os.path.join(ROOT, "game/IronMeridian.csproj"), "-v", "q", "-nologo", "-clp:ErrorsOnly"]).returncode == 0
    )


def icons(names):
    return build() and engine(["tool=icons"])


def battle(names):
    return build() and engine(["tool=battle", *names])


def sheet(names):
    return build() and engine(["tool=sheet", "out=" + os.path.abspath(names[0]), "names=" + names[1], *names[2:]])


def play(names):
    return build() and engine(["tool=play", *names])


def check(names):
    return build() and engine(["tool=check"])


def python(script, *args, isolated=False):
    """Starts one of the painting or sound scripts; returns the running process."""
    return subprocess.Popen([sys.executable, *(["-I"] if isolated else []), os.path.join(ROOT, "pipeline", script), *args], cwd=ROOT)


def wait(*jobs):
    return all([j.wait() == 0 for j in jobs])


GAME = os.path.join(ROOT, "game")


def glyphs(names):
    if names:
        return wait(python("icons/make_glyphs.py", *names))
    return wait(python("icons/make_glyphs.py"), python("icons/make_pointers.py"))


def flags(names):
    return wait(python("flags/make_flags.py", GAME, *names))


def globe(names):
    return wait(
        python("globe/make_globe.py", os.path.join(ROOT, "tools/download/natural_earth/ne_50m_admin_0_countries.geojson"), GAME, isolated=True)
    )


def portraits(names):
    return wait(python("portraits/make_portraits.py", GAME, *names))


def photos(names):
    """The candidates come from pipeline/photos/collect.py; only public domain and CC0 pictures are accepted."""
    found = os.path.join(ROOT, "tools/photos")
    return wait(
        python(
            "photos/make_photos.py",
            os.path.join(ROOT, "pipeline/photos/choices.json"),
            found,
            os.path.join(found, "originals"),
            os.path.join(GAME, "photos"),
            *names,
            isolated=True,
        )
    )


# name of the film -> fineness of the simulated space; every one takes between ten minutes and an hour
FILMS = {"blast_a": 104, "blast_b": 104, "air": 100, "dirt": 100, "carpet": 112, "burn": 88, "puffs": 88, "nuke": 104}


def effects(names):
    good = True
    for n in names or FILMS:
        work = os.path.join(LOGS, "effects", n)
        shutil.rmtree(work, ignore_errors=True)
        os.makedirs(work)
        out, ok = hidden(
            [
                [
                    BLENDER,
                    "--background",
                    "--factory-startup",
                    "--python",
                    os.path.join(ROOT, "pipeline/effects/simulate.py"),
                    "--",
                    n,
                    work,
                    f"--res={FILMS[n]}",
                    "--noise=2",
                    "--size=448",
                    "--samples=40",
                ]
            ],
            3600,
        )
        shutil.rmtree(os.path.join(work, "cache"), ignore_errors=True)
        good &= ok and wait(python("effects/pack.py", work, n, GAME))
    return good


def sounds(names):
    if names:
        return wait(python("sounds/effects.py", GAME, *names))
    return wait(*[python("sounds/effects.py", GAME, f"--share={i + 1}/5") for i in range(5)])


def music(names):
    names = names or ["menu_1", "battle_1", "battle_2", "battle_3"]
    work = os.path.join(LOGS, "music")
    if not wait(*[python("sounds/music.py", work, n) for n in names]):
        return False
    pairs = [x for n in names for x in (os.path.join(work, n + ".wav"), os.path.join(GAME, "sounds/music", n + ".ogg"))]
    out, ok = hidden([[BLENDER, "--background", "--factory-startup", "--python", os.path.join(ROOT, "pipeline/sounds/to_ogg.py"), "--", *pairs]])
    return ok and all(os.path.exists(p) for p in pairs[1::2])


LOOSE = ["data", "models", "textures", "icons", "photos", "flags", "globe", "portraits", "sounds"]


def export(names):
    """Builds the finished game. The files the player may change lie as ordinary folders beside the program.
    Another folder can be named, so that a new version can be made while the old one is being played."""
    target = os.path.join(ROOT, names[0] if names else "build")
    os.makedirs(target, exist_ok=True)
    exe = os.path.join(target, "IronMeridian.exe")
    try:
        if os.path.exists(exe):
            open(exe, "r+b").close()
    except OSError:
        raise SystemExit("The game is running. Close it first, or export into another folder: python pipeline/make.py export build_next")
    out, ok = hidden([[GODOT, "--headless", "--path", GAME, "--export-release", "Windows", exe]], 300)
    for line in out[0].splitlines():
        if "ERROR" in line or "error CS" in line:
            print(line)
    count = 0
    for folder in LOOSE:
        a, b = os.path.join(GAME, folder), os.path.join(target, folder)
        have = set()
        for base, _, files in os.walk(a):
            for f in files:
                if f == ".gdignore":
                    continue
                src = os.path.join(base, f)
                rel = os.path.relpath(src, a)
                dst = os.path.join(b, rel)
                have.add(os.path.normcase(rel))
                if os.path.exists(dst) and os.path.getmtime(dst) >= os.path.getmtime(src) and os.path.getsize(dst) == os.path.getsize(src):
                    continue
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                shutil.copy2(src, dst)
                count += 1
        # files that no longer exist in the project
        for base, _, files in os.walk(b):
            for f in files:
                if os.path.normcase(os.path.relpath(os.path.join(base, f), b)) not in have:
                    os.remove(os.path.join(base, f))
    custom = os.path.join(target, "custom")
    os.makedirs(custom, exist_ok=True)
    with open(os.path.join(custom, "READ ME.txt"), "w", encoding="utf-8") as f:
        f.write(
            "A file in here is used instead of the original with the same path.\n\nExamples:\n  custom/models/apc.glb          another 3D model for this vehicle\n  custom/flags/averica.png       another flag\n  custom/sounds/cannon.ogg       another gun sound\n  custom/data/units/my_unit.json changed or new units\n\nDelete the file to get the original back.\n"
        )
    size = sum(os.path.getsize(os.path.join(b, f)) for b, _, fs in os.walk(target) for f in fs)
    print(f"export: {exe}, {count} loose files updated, {size / 1048576:.0f} MB in total")
    return ok and os.path.exists(exe)


def test(names):
    folder = os.path.join(ROOT, "tests")
    if subprocess.run(["dotnet", "build", "-c", "Release", "-v", "q", "-nologo", "-clp:ErrorsOnly"], cwd=folder).returncode:
        return False
    run = ["dotnet", "bin/Release/net10.0/SimTests.dll"]
    return wait(*[subprocess.Popen(run + a, cwd=folder) for a in ([names] if names else [["check"], ["ladder", "4"]])])


def everything(names):
    return all(step([]) for step in (textures, surfaces, leaves, models, icons, glyphs, flags, globe, portraits, sounds, music))


STEPS = {
    "models": models,
    "textures": textures,
    "surfaces": surfaces,
    "leaves": leaves,
    "icons": icons,
    "glyphs": glyphs,
    "flags": flags,
    "globe": globe,
    "portraits": portraits,
    "sounds": sounds,
    "music": music,
    "photos": photos,
    "effects": effects,
    "sheet": sheet,
    "battle": battle,
    "play": play,
    "check": check,
    "test": test,
    "export": export,
    "all": everything,
}

if __name__ == "__main__":
    step, rest = (sys.argv[1] if len(sys.argv) > 1 else ""), sys.argv[2:]
    if step not in STEPS:
        raise SystemExit(__doc__)
    sys.exit(0 if STEPS[step](rest) else 1)
