"""Looks for free photographs and lays them out for choosing.

    python -I pipeline/photos/find_photos.py pipeline/photos/lists/words.json tools/photos/candidates [number per item] [only,these,ids]

Only pictures that Wikimedia Commons lists as public domain or CC0 are kept. Every picture gets its own folder.
Runs slowly on purpose: one request at a time.
"""

import json, os, sys, time, urllib.parse, urllib.request, urllib.error

AGENT = "photo-icon-fetcher/1.0"
API = "https://commons.wikimedia.org/w/api.php"


def get(url, tries=7):
    wait = 3
    for n in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": AGENT}), timeout=60) as r:
                return r.read()
        except urllib.error.HTTPError as e:
            if e.code in (404, 400):
                return None
            wait = max(wait, int(e.headers.get("Retry-After") or 0))
        except Exception:
            pass
        time.sleep(wait)
        wait = min(60, wait * 2)
    return None


def search(words, limit=50):
    q = dict(
        action="query",
        format="json",
        generator="search",
        gsrnamespace=6,
        gsrlimit=limit,
        gsrsearch=words + " filetype:bitmap",
        prop="imageinfo",
        iiprop="url|size|mime|sha1|extmetadata",
        iiurlwidth=500,
    )
    wait = 4
    for _ in range(9):
        raw = get(API + "?" + urllib.parse.urlencode(q))
        if raw is None:
            return []
        d = json.loads(raw)
        if "error" not in d:
            pages = d.get("query", {}).get("pages", {}).values()
            return sorted(pages, key=lambda p: p.get("index", 999))
        time.sleep(wait)
        wait = min(40, wait * 1.6)
    return []


def free(info):
    m = info.get("extmetadata", {})
    v = lambda k: str(m.get(k, {}).get("value", "")).strip().lower()
    return v("License") in ("pd", "cc0") or v("License").startswith("pd-") or v("LicenseShortName") in ("public domain", "cc0", "cc0 1.0")


def main():
    spec, out, count = json.load(open(sys.argv[1], encoding="utf-8")), sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 10
    only = set(sys.argv[4].split(",")) if len(sys.argv) > 4 else None
    for key, searches in spec.items():
        if only and key not in only:
            continue
        home = os.path.join(out, key)
        listing = os.path.join(home, "list.json")
        if os.path.exists(listing):
            continue
        found, seen = [], set()
        share = -(-count // len(searches)) + 2
        for words in searches:
            n = 0
            for p in search(words):
                i = p["imageinfo"][0]
                if p["title"] in seen or i["mime"] not in ("image/jpeg", "image/png") or i["width"] < 900 or not free(i):
                    continue
                if not 1.0 <= i["width"] / i["height"] <= 2.4:
                    continue
                seen.add(p["title"])
                n += 1
                m = i["extmetadata"]
                found.append(
                    dict(
                        title=p["title"],
                        page=i["descriptionurl"],
                        url=i["url"],
                        thumb=i["thumburl"],
                        width=i["width"],
                        height=i["height"],
                        sha1=i["sha1"],
                        licence=m.get("LicenseShortName", {}).get("value", ""),
                        author=m.get("Artist", {}).get("value", "")[:300],
                        search=words,
                    )
                )
                if n >= share:
                    break
            time.sleep(0.4)
        found = found[: count + 4]
        for n, f in enumerate(found):
            d = os.path.join(home, f"{n:02}")
            os.makedirs(d, exist_ok=True)
            raw = get(f["thumb"])
            if raw:
                open(os.path.join(d, "thumb.jpg"), "wb").write(raw)
            time.sleep(0.12)
        os.makedirs(home, exist_ok=True)
        json.dump(found, open(listing, "w", encoding="utf-8"), indent=1)
        print(key, len(found), flush=True)


main()
