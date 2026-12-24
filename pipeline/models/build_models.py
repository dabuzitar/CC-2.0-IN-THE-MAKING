"""
Makes all 3D models of the game. Use pipeline/make.py models, which runs this in Blender without a window.

Every file in recipes/ holds functions marked with @model("id"). To change a model, edit its function.
To add one, add a function, or put a finished .glb with the right name into game/models.
Names after "--" build only models whose id contains one of them. --share=1/4 builds every fourth one.
"""

import glob, importlib.util, os, sys, time, traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
OUT = os.path.abspath(os.path.join(HERE, "../../game/models"))
import kit

REGISTRY = {}


def model(*names, longest=None, folder=""):
    """Marks a function as the recipe for one or more models."""

    def wrap(fn):
        for n in names or (fn.__name__,):
            REGISTRY[n] = (fn, longest, folder)
        return fn

    return wrap


kit.model = model


def load_recipes():
    for path in sorted(glob.glob(os.path.join(HERE, "recipes", "*.py"))):
        name = "recipe_" + os.path.basename(path)[:-3]
        spec = importlib.util.spec_from_file_location(name, path)
        sys.modules[name] = mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    share = next((a for a in args if a.startswith("--share=")), None)
    want = [a for a in args if not a.startswith("--")]
    load_recipes()
    names = [n for n in REGISTRY if not want or any(w in n for w in want)]
    if share:
        i, n = map(int, share[8:].split("/"))
        names = names[i - 1 :: n]
    bad = 0
    start = time.time()
    total = 0
    for n in names:
        fn, longest, folder = REGISTRY[n]
        try:
            m = kit.Model(n)
            fn(m, n)
            os.makedirs(os.path.join(OUT, folder), exist_ok=True)
            tri = m.export(os.path.join(OUT, folder, n + ".glb"), longest=longest)
            total += tri
            print(f"MODEL {n} {tri} triangles", flush=True)
        except Exception:
            bad += 1
            print("FAILED", n)
            traceback.print_exc()
    print(f"DONE {len(names) - bad} of {len(names)} models, {total} triangles, {time.time() - start:.0f} s")
    sys.stdout.flush()
    os._exit(1 if bad else 0)
