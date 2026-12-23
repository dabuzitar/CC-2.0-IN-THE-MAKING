"""
Makes all 3D models. Run without a window:
  tools/blender/.../blender.exe --background --python pipeline/models/build_models.py -- [name part ...]
Without names every model is rebuilt. Results go to game/models.
"""
import os, sys, time, traceback
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
OUT = os.path.abspath(os.path.join(HERE, "../../game/models"))
import kit

REGISTRY = {}
def model(*names, longest=None, folder=""):
    """Marks a function as the recipe for one or more models."""
    def wrap(fn):
        for n in names or (fn.__name__,): REGISTRY[n] = (fn, longest, folder)
        return fn
    return wrap
kit.model = model

import vehicles, aircraft, ships, soldiers, buildings, city, nature  # noqa: E402  (they register themselves)

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    share = next((a for a in args if a.startswith("--share=")), None)  # --share=1/4 builds every fourth model
    want = [a for a in args if not a.startswith("--")]
    names = [n for n in REGISTRY if not want or any(w in n for w in want)]
    if share: i, n = map(int, share[8:].split("/")); names = names[i - 1::n]
    bad = 0; start = time.time(); total = 0
    for n in names:
        fn, longest, folder = REGISTRY[n]
        try:
            m = kit.Model(n); fn(m, n)
            os.makedirs(os.path.join(OUT, folder), exist_ok=True)
            tri = m.export(os.path.join(OUT, folder, n + ".glb"), longest=longest); total += tri
            print(f"MODEL {n} {tri} triangles", flush=True)
        except Exception:
            bad += 1; print("FAILED", n); traceback.print_exc()
    print(f"DONE {len(names) - bad} of {len(names)} models, {total} triangles, {time.time() - start:.0f} s")
    sys.exit(1 if bad else 0)
