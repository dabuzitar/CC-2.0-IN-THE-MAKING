"""Collects free photographs from picture categories and lays them out for choosing.

    python -I pipeline/photos/from_categories.py pipeline/photos/lists/air.json tools/photos/air [number per item] [only,these,ids]

The list maps every game id to one or more category names of Wikimedia Commons, or to the first words of file
names (written as "File:A-10 in flight"). Only pictures listed there as public domain or CC0 are kept, wide enough
and not upright. Every picture gets its own folder. One request at a time.
"""

import json, os, sys, time, urllib.parse, urllib.request, urllib.error

AGENT, API = "photo-icon-fetcher/1.0", "https://commons.wikimedia.org/w/api.php"


def get(url, tries=6):
    wait = 2
    for _ in range(tries):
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
        wait = min(45, wait * 2)
    return None


def members(category, pages=1):
    """Pictures of a category, or pictures whose file name begins with the words after "File:"."""
    if category.startswith("File:"):
        choice = dict(generator="allimages", gaisort="name", gaiprefix=category[5:], gailimit=60)
    else:
        choice = dict(generator="categorymembers", gcmtitle="Category:" + category, gcmtype="file", gcmlimit=60)
    q = dict(
        action="query",
        format="json",
        **choice,
        prop="imageinfo",
        iiprop="url|size|mime|sha1|extmetadata",
        iiurlwidth=500,
        iiextmetadatafilter="License|LicenseShortName|Artist|Credit|ImageDescription",
    )
    cont = {}
    for _ in range(pages):
        raw = get(API + "?" + urllib.parse.urlencode({**q, **cont}))
        if raw is None:
            return
        d = json.loads(raw)
        yield from d.get("query", {}).get("pages", {}).values()
        cont = d.get("continue") or {}
        if not cont:
            return
        time.sleep(0.3)


def below(category):
    """Names of the categories inside this one."""
    if category.startswith("File:"):
        return []
    raw = get(
        API
        + "?"
        + urllib.parse.urlencode(
            dict(action="query", format="json", list="categorymembers", cmtitle="Category:" + category, cmtype="subcat", cmlimit=40)
        )
    )
    names = [m["title"][9:] for m in json.loads(raw).get("query", {}).get("categorymembers", [])] if raw else []
    return [
        n
        for n in names
        if not any(
            w in n.lower() for w in ("museum", "drawing", "diagram", "model", "toy", "video", "insignia", "people", "crash", "destroyed", "map")
        )
    ][:5]


def usable(p, seen):
    i = (p.get("imageinfo") or [None])[0]
    return (
        i
        if i
        and p["title"] not in seen
        and i["mime"] in ("image/jpeg", "image/png")
        and i["width"] >= 1000
        and 1.05 <= i["width"] / i["height"] <= 2.3
        and free(i)
        else None
    )


def free(info):
    m = info.get("extmetadata", {})
    v = lambda k: str(m.get(k, {}).get("value", "")).strip().lower()
    return v("License") in ("pd", "cc0") or v("License").startswith("pd-") or v("LicenseShortName") in ("public domain", "cc0", "cc0 1.0")


def main():
    spec, out, count = json.load(open(sys.argv[1], encoding="utf-8")), sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 14
    only = set(sys.argv[4].split(",")) if len(sys.argv) > 4 else None
    for key, names in spec.items():
        if only and key not in only:
            continue
        home = os.path.join(out, key)
        listing = os.path.join(home, "list.json")
        if os.path.exists(listing):
            continue
        found, seen = [], set()
        share = -(-count // len(names))
        for name in names:
            good = []
            for p in members(name):
                if i := usable(p, seen):
                    seen.add(p["title"])
                    good.append((p, i))
            if len(good) < share:  # often the pictures lie one level deeper
                for sub in below(name):
                    for p in members(sub, 1):
                        if i := usable(p, seen):
                            seen.add(p["title"])
                            good.append((p, i))
                    if len(good) >= share * 2:
                        break
            step = max(1, len(good) / share)
            for n in range(min(share, len(good))):
                p, i = good[int(n * step)]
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
                        text=m.get("ImageDescription", {}).get("value", "")[:300],
                        search=name,
                    )
                )
        for n, f in enumerate(found):
            d = os.path.join(home, f"{n:02}")
            os.makedirs(d, exist_ok=True)
            raw = get(f["thumb"])
            if raw:
                open(os.path.join(d, "thumb.jpg"), "wb").write(raw)
            time.sleep(0.1)
        if not found:
            print(key, 0, flush=True)
            continue
        os.makedirs(home, exist_ok=True)
        json.dump(found, open(listing, "w", encoding="utf-8"), indent=1)
        print(key, len(found), flush=True)


main()
