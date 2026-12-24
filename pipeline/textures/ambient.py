"""Loads photographed surfaces and leaves from ambientCG.com (CC0, free for every use), each into a folder of its own."""

import glob, io, os, urllib.request, zipfile

AGENT = "photo-icon-fetcher/1.0"


def fetch(root, asset, parts):
    """Loads the pictures of one set once and keeps only the wanted ones, for example _Color and _Opacity."""
    home = os.path.join(root, asset)
    if glob.glob(os.path.join(home, "*_Color.jpg")):
        return
    os.makedirs(home, exist_ok=True)
    ask = urllib.request.Request(f"https://ambientcg.com/get?file={asset}_1K-JPG.zip", headers={"User-Agent": AGENT})
    with urllib.request.urlopen(ask, timeout=120) as r, zipfile.ZipFile(io.BytesIO(r.read())) as z:
        for i in z.infolist():
            n = os.path.basename(i.filename)
            if n.lower().endswith(".jpg") and i.file_size < 60_000_000 and any(p in n for p in parts):
                with open(os.path.join(home, n), "wb") as f:
                    f.write(z.read(i))
