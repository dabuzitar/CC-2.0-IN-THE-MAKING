"""Lists the names of picture categories that start with certain words. Does not use the busy search engine.

python -I pipeline/photos/categories.py <out.txt> "F-16" "F-15" ...
"""

import json, sys, time, urllib.parse, urllib.request

AGENT, API = "photo-icon-fetcher/1.0", "https://commons.wikimedia.org/w/api.php"
with open(sys.argv[1], "w", encoding="utf-8") as out:
    for prefix in sys.argv[2:]:
        q = dict(action="query", format="json", list="allcategories", acprefix=prefix, acmin=6, aclimit=60, acprop="size")
        for wait in (2, 5, 12, 30):
            try:
                with urllib.request.urlopen(
                    urllib.request.Request(API + "?" + urllib.parse.urlencode(q), headers={"User-Agent": AGENT}), timeout=40
                ) as r:
                    d = json.loads(r.read())
                    break
            except Exception:
                d = {}
                time.sleep(wait)
        rows = [(c["*"], c.get("files", 0)) for c in d.get("query", {}).get("allcategories", []) if c.get("files", 0) >= 6]
        out.write("## " + prefix + "\n" + "; ".join(f"{n} ({k})" for n, k in rows) + "\n")
        out.flush()
        time.sleep(0.25)
