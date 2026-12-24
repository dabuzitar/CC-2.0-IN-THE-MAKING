"""Turns the chosen photographs into game pictures and writes the list of sources.

    python -I pipeline/photos/make_photos.py <choices.json> <folder with candidates> <folder for originals> <game/photos> [ids ...]

choices.json says for every game id which candidate is used and, if needed, which part of it (left, top, right, bottom
as shares of the picture). "blur" names areas in the same way that become unreadable, for example company signs. "whole" shows an object on a
plain background from end to end instead of cutting its ends off. Before a picture is used, its page is read once more:
only public domain and CC0 pass.
"""

import html, json, os, re, sys, time, urllib.parse, urllib.request, urllib.error
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageOps

AGENT, API = "photo-icon-fetcher/1.0", "https://commons.wikimedia.org/w/api.php"
SIZE = (480, 320)
Image.MAX_IMAGE_PIXELS = 200_000_000


def get(url, tries=6):
    wait = 2
    for _ in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": AGENT}), timeout=90) as r:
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


def plain(text):
    return " ".join(html.unescape(re.sub(r"<[^>]+>", " ", text or "")).split())


def check(title):
    """Reads the licence from the page of the picture itself."""
    raw = get(
        API
        + "?"
        + urllib.parse.urlencode(
            dict(
                action="query",
                format="json",
                titles=title,
                prop="imageinfo|categories",
                cllimit=100,
                iiprop="url|size|sha1|extmetadata",
                iiurlwidth=1280,
                iiextmetadatafilter="License|LicenseShortName|Artist|Credit|UsageTerms",
            )
        )
    )
    page = next(iter(json.loads(raw)["query"]["pages"].values()))
    i = page["imageinfo"][0]
    m = i["extmetadata"]
    v = lambda k: plain(str(m.get(k, {}).get("value", "")))
    tags = [c["title"][9:] for c in page.get("categories", [])]
    pd = [t for t in tags if t.lower().startswith(("pd ", "pd-", "cc-zero", "cc zero")) or "public domain" in t.lower()]
    ok = v("License").lower().startswith(("pd", "cc0")) or v("LicenseShortName").lower() in ("public domain", "cc0")
    risky = [
        t
        for t in tags
        if any(w in t.lower() for w in ("deletion request", "licence review needed", "license review needed", "missing permission", "no source"))
    ]
    return ok and not risky, i, v("Artist") or v("Credit"), v("LicenseShortName"), pd


def soft_mask(size, area):
    """White inside the area, with rounded corners and a soft edge."""
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle(area, radius=min(area[2] - area[0], area[3] - area[1]) * 0.45, fill=255)
    return mask.filter(ImageFilter.GaussianBlur(size[0] / 220))


def main():
    choices, found, originals, out = json.load(open(sys.argv[1], encoding="utf-8")), *sys.argv[2:5]
    only = sys.argv[5:]
    os.makedirs(out, exist_ok=True)
    path = os.path.join(out, "credits.json")
    credits = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    for key, c in choices.items():
        if (
            only
            and key not in only
            or not only
            and credits.get(key, {}).get("from") == json.dumps(c, sort_keys=True)
            and os.path.exists(os.path.join(out, key + ".jpg"))
        ):
            continue
        group, item, number = c["from"].split("/")
        entry = json.load(open(os.path.join(found, group, item, "list.json"), encoding="utf-8"))[int(number)]
        ok, info, author, licence, tags = check(entry["title"])
        if not ok:
            print("REFUSED", key, licence, tags, flush=True)
            continue
        home = os.path.join(originals, key)
        file = os.path.join(home, info["sha1"] + ".img")
        if not os.path.exists(file):
            os.makedirs(home, exist_ok=True)
            url = info["thumburl"] if info["width"] > 1280 and "crop" not in c else info["url"]
            raw = get(url)
            if raw is None:
                print("NO FILE", key, flush=True)
                continue
            open(file, "wb").write(raw)
            time.sleep(0.3)
        img = ImageOps.exif_transpose(Image.open(file)).convert("RGB")
        part = lambda box: tuple(int(share * side) for share, side in zip(box, (img.width, img.height) * 2))
        for area in map(part, c.get("blur", [])):
            img = Image.composite(img.filter(ImageFilter.GaussianBlur(img.width / 70)), img, soft_mask(img.size, area))
        if "crop" in c:
            img = img.crop(part(c["crop"]))
        if c.get("mirror"):
            img = ImageOps.mirror(img)
        if c.get("whole"):
            img = ImageOps.pad(img, SIZE, Image.LANCZOS, color=img.getpixel((2, 2)))
        else:
            img = ImageOps.fit(img, SIZE, Image.LANCZOS, centering=tuple(c.get("center", (0.5, 0.5))))
        # one look for all: full contrast, slightly calmer colours, a little sharper
        img = ImageOps.autocontrast(img, cutoff=(0.4, 0.4), preserve_tone=True)
        img = ImageEnhance.Color(img).enhance(c.get("colour", 0.92))
        img = ImageEnhance.Brightness(img).enhance(c.get("light", 1.0))
        img = img.filter(ImageFilter.UnsharpMask(1.1, 60, 2))
        img.save(os.path.join(out, key + ".jpg"), quality=88, optimize=True)
        credits[key] = dict(
            title=plain(entry["title"][5:]),
            author=author[:160] or "unknown",
            licence=licence,
            page=info["descriptionurl"],
            tags=tags[:3],
            **{"from": json.dumps(c, sort_keys=True)},
        )
        json.dump(dict(sorted(credits.items())), open(path, "w", encoding="utf-8", newline="\n"), indent=1, ensure_ascii=False)
        print("OK", key, "|", licence, "|", "; ".join(tags[:3]).encode("ascii", "ignore").decode(), flush=True)


main()
