"""
One command for every step that produces game files. Nothing opens a window.

    python pipeline/make.py models [name ...]      3D models (Blender)            -> game/models
    python pipeline/make.py textures [kind ...]    painted by code (numpy)        -> game/textures
    python pipeline/make.py icons                  photos of all models (engine)  -> game/icons
    python pipeline/make.py sheet out.png a,b,c    one picture with some models, to check them
    python pipeline/make.py battle out=x a=.. b=.. pictures of a match that plays by itself (see game/scripts/app/Tools.cs)
"""
import re, glob, os, subprocess, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
HIDDEN = os.path.join(ROOT, "pipeline", "hidden_run.py")
BLENDER = (glob.glob(os.path.join(ROOT, "tools/blender/*/blender.exe")) or [""])[0]
GODOT = (glob.glob(os.path.join(ROOT, "tools/godot/*/Godot*_mono_win64.exe")) or [""])[0]
LOGS = os.path.join(os.environ.get("CLAUDE_JOB_DIR", os.path.join(ROOT, "build")), "tmp"); os.makedirs(LOGS, exist_ok=True)

def hidden(cmds, timeout=600):
    """Runs programs side by side on the invisible desktop and returns their output."""
    procs = []
    for i, cmd in enumerate(cmds):
        log = os.path.join(LOGS, f"make_{os.getpid()}_{i}.log")
        procs.append((log, subprocess.Popen([sys.executable, HIDDEN, "--timeout", str(timeout), "--log", log, "--tail", "0", "--", *cmd], stdout=subprocess.PIPE, text=True, cwd=ROOT)))
    out, ok = [], True
    for log, p in procs:
        audit = p.communicate()[0]; ok &= p.returncode == 0
        out.append(open(log, encoding="utf-8", errors="replace").read()); print(audit.strip().splitlines()[-1])
    return out, ok

def models(names):
    n = 1 if len(names) in (1, 2) else 5
    base = [BLENDER, "--background", "--factory-startup", "--python", os.path.join(ROOT, "pipeline/models/build_models.py"), "--"]
    out, ok = hidden([base + [f"--share={i + 1}/{n}", *names] for i in range(n)])
    for text in out:
        for line in text.splitlines():
            if line.startswith(("DONE", "FAILED")) or "Error" in line or line.startswith("  File") and "recipes" in line: print(line)
    return ok

def textures(names): return subprocess.run([sys.executable, os.path.join(ROOT, "pipeline/textures/make_textures.py"), *names]).returncode == 0

def engine(args, timeout=240, size="640x360"):
    """Runs the project itself in the engine, hidden and silent."""
    out, ok = hidden([[GODOT, "--path", os.path.join(ROOT, "game"), "--windowed", "--resolution", size, "--", *args]], timeout)
    lines, trace = [], False
    for l in out[0].splitlines():
        if "backtrace (most recent" in l: trace = True; continue
        if trace and re.match(r"\s+\[\d+\]", l):
            if ".cs:" in l and "game\\scripts" in l: lines.append("      " + l.split("scripts\\")[-1].rstrip(")"))
            continue
        trace = False
        if re.match(r"\s*\d+ \|", l) or not l.strip() or l.startswith(("Godot Engine", "Vulkan", "OpenGL", "D3D12", "TextServer")): continue
        if l not in lines[-6:]: lines.append(l)
    text = "\n".join(lines)
    print(text[-3500:]); return ok

def build(): return subprocess.run(["dotnet", "build", os.path.join(ROOT, "game/IronMeridian.csproj"), "-v", "q", "-nologo", "-clp:ErrorsOnly"]).returncode == 0
def icons(names): return build() and engine(["tool=icons"])
def battle(names): return build() and engine(["tool=battle", *names])
def sheet(names): return build() and engine(["tool=sheet", "out=" + os.path.abspath(names[0]), "names=" + names[1], *names[2:]])

if __name__ == "__main__":
    step, rest = (sys.argv[1] if len(sys.argv) > 1 else ""), sys.argv[2:]
    steps = {k: v for k, v in globals().items() if callable(v) and k in ("models", "textures", "icons", "sheet", "battle")}
    if step not in steps: raise SystemExit(__doc__)
    sys.exit(0 if steps[step](rest) else 1)
