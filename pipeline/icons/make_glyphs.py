"""Draws the flat symbols for operations, strikes, upgrades and buttons -> game/icons/glyph_*.webp

Each symbol is a short list of strokes on a 100 x 75 canvas:
  P x,y ...  filled shape      L x,y ...  line            O x,y,r  circle        F x,y,r  dot
  A x,y,r,from,to  arc         p / l / o / f  the same, but cut out of what is already there      W n  line width
Add a line here to add a symbol, or put your own picture with the same name into game/custom/icons.
"""

import os
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "../../game/icons")
S = 8  # drawn large, then reduced
OFFENCE, DEFENCE, ECONOMY, INTEL, SATELLITE, PLAIN = "#ff9550", "#62b4ff", "#ffd257", "#5fe3cf", "#bb9bff", "#dfe8ee"
SHIELD = "P 50,8 76,17 74,42 50,68 26,42 24,17"
TARGET = "O 50,38,22;L 50,8 50,24;L 50,52 50,68;L 20,38 36,38;L 64,38 80,38"
PLANE = "P 50,8 54,26 80,44 80,50 54,44 53,58 62,65 62,69 50,66 38,69 38,65 47,58 46,44 20,50 20,44 46,26"
MISSILE = "P 50,6 56,18 56,50 64,60 64,66 36,66 36,60 44,50 44,18"
BOMB = "P 42,8 58,8 58,16 53,20 60,30 60,46 50,64 40,46 40,30 47,20 42,16"
SAT = "P 42,30 58,30 58,46 42,46;P 12,30 36,30 36,46 12,46;P 64,30 88,30 88,46 64,46;W 2;l 20,30 20,46;l 28,30 28,46;l 72,30 72,46;l 80,30 80,46;W 4;L 50,46 50,56;A 50,66,12,210,330"
EYE = "P 12,38 28,22 50,15 72,22 88,38 72,54 50,61 28,54;f 50,38,15;F 50,38,8"
RADAR = "A 50,58,46,205,335;A 50,58,32,205,335;A 50,58,18,205,335;F 50,58,5;L 50,58 72,20"
COIN = "O 50,38,26;W 6;L 50,20 50,56;A 50,30,9,90,360;A 50,46,9,270,540"
GLYPHS = {
    # operations, named after their effect
    "reveal": (SATELLITE, SAT),
    "discover": (SATELLITE, "P 40,8 52,8 52,20 40,20;P 14,8 36,8 36,20 14,20;P 56,8 78,8 78,20 56,20;W 3;L 44,24 24,62;L 48,24 72,62;A 48,64,27,180,360;F 48,50,6;F 35,60,3;F 61,60,3"),
    "watch": (PLAIN, "P 14,24 62,24 62,60 14,60;P 66,38 88,24 88,60 66,46;F 26,14,8;F 48,14,8;f 26,14,3;f 48,14,3"),
    "satelliteJam": (SATELLITE, SAT + ";W 7;l 14,68 86,8;W 4;L 17,70 89,10"),
    "stealMoney": (INTEL, COIN + ";W 5;L 84,20 84,56;L 74,46 84,58 94,46"),
    "stealPlans": (INTEL, "P 26,8 60,8 74,22 74,68 26,68;W 3;l 34,30 66,30;l 34,40 66,40;l 34,50 56,50;p 60,8 60,22 74,22"),
    "blackout": (INTEL, "P 56,6 28,42 47,42 42,69 72,30 53,30"),
    "jamRadar": (INTEL, RADAR + ";W 6;l 20,66 80,10;W 4;L 22,68 82,12"),
    "disableArea": (INTEL, "P 53,16 36,40 48,40 44,60 64,32 52,32;O 50,38,30"),
    "sabotage": (INTEL, "F 46,44,20;L 58,30 66,20 76,22;F 80,18,5;f 40,38,5"),
    "counterIntel": (INTEL, SHIELD + ";f 50,34,12;F 50,34,6"),
    "paradrop": (
        OFFENCE,
        "P 16,34 22,18 36,9 50,6 64,9 78,18 84,34 70,29 61,34 50,29 39,34 30,29;W 2;L 18,34 47,56;L 39,34 49,56;L 61,34 51,56;L 82,34 53,56;P 43,56 57,56 57,69 43,69",
    ),
    "barrage": (OFFENCE, "P 16,50 60,18 66,26 24,58;F 28,60,10;F 78,12,5;F 88,26,4;F 86,8,3"),
    "airRaid": (
        OFFENCE,
        "P 30,6 33,20 52,32 52,37 33,31 32,42 38,47 38,50 30,48 22,50 22,47 28,42 27,31 8,37 8,32 27,20;P 70,20 73,34 92,46 92,51 73,45 72,56 78,61 78,64 70,62 62,64 62,61 68,56 67,45 48,51 48,46 67,34",
    ),
    "droneSwarm": (
        OFFENCE,
        "P 50,8 60,24 50,20 40,24;P 26,26 36,42 26,38 16,42;P 74,26 84,42 74,38 64,42;P 50,34 60,50 50,46 40,50;P 32,52 42,68 32,64 22,68;P 68,52 78,68 68,64 58,68",
    ),
    "overdrive": (OFFENCE, "P 14,14 38,38 14,62 14,48 24,38 14,28;P 38,14 62,38 38,62 38,48 48,38 38,28;P 62,14 86,38 62,62 62,48 72,38 62,28"),
    "repairAll": (DEFENCE, "P 22,62 52,32 50,20 60,9 72,8 62,18 66,26 74,28 84,18 84,30 73,40 60,40 30,70"),
    "fortify": (
        DEFENCE,
        "P 12,40 88,40 88,66 12,66;P 12,22 26,22 26,40 12,40;P 43,22 57,22 57,40 43,40;P 74,22 88,22 88,40 74,40;W 2;l 12,53 88,53;l 36,40 36,53;l 64,40 64,53;l 50,53 50,66;l 24,53 24,66;l 76,53 76,66",
    ),
    "conscript": (DEFENCE, "F 50,20,9;P 36,32 64,32 66,68 34,68;F 24,26,7;P 14,36 32,36 30,66 12,66;F 76,26,7;P 68,36 86,36 88,66 70,66"),
    "smoke": (DEFENCE, "F 30,44,16;F 48,32,18;F 68,42,17;F 50,50,16;P 22,50 78,50 78,60 22,60;f 40,40,3"),
    "evacuate": (DEFENCE, "P 12,34 32,14 52,34 48,34 48,62 16,62 16,34;P 58,38 74,38 74,28 92,46 74,64 74,54 58,54"),
    "warBonds": (ECONOMY, "P 12,18 88,18 88,58 12,58;f 50,38,13;F 50,38,8;W 3;l 20,26 30,26;l 70,50 80,50"),
    "transitDeal": (
        ECONOMY,
        "P 14,46 86,46 74,64 26,64;P 26,30 40,30 40,44 26,44;P 43,30 57,30 57,44 43,44;P 60,30 74,30 74,44 60,44;P 43,14 57,14 57,28 43,28",
    ),
    "foreignAid": (ECONOMY, "P 18,24 82,24 82,66 18,66;W 5;l 50,24 50,66;l 18,44 82,44;P 38,8 50,22 62,8 66,14 52,24 48,24 34,14"),
    # strikes
    "precision": (OFFENCE, TARGET + ";F 50,38,6"),
    "deep": (OFFENCE, BOMB + ";W 4;L 16,68 40,68;L 60,68 84,68"),
    "carpet": (
        OFFENCE,
        "P 14,20 20,20 24,34 17,46 10,34;P 34,20 40,20 44,34 37,46 30,34;P 54,20 60,20 64,34 57,46 50,34;P 74,20 80,20 84,34 77,46 70,34;W 5;L 8,60 92,60;P 84,50 96,60 84,70",
    ),
    "fire": (OFFENCE, "P 50,6 62,24 60,32 70,28 74,46 66,62 50,69 34,62 26,46 34,26 40,34;p 50,38 58,52 50,63 42,52"),
    "scatter": (OFFENCE, "F 50,14,8;F 26,30,5;F 42,34,5;F 60,32,5;F 76,28,5;F 18,50,5;F 34,54,5;F 52,52,5;F 68,54,5;F 84,48,5"),
    "sea": (OFFENCE, "P 12,34 88,34 74,52 24,52;P 38,20 62,20 62,34 38,34;L 50,20 50,8;W 4;A 24,68,12,200,340;A 50,68,12,200,340;A 76,68,12,200,340"),
    "radar_hunt": (OFFENCE, RADAR + ";O 72,20,11;F 72,20,4"),
    "standoff": (OFFENCE, "P 8,34 48,34 60,40 48,46 8,46;P 14,22 24,34 14,34;P 14,58 24,46 14,46;O 80,40,11;F 80,40,4"),
    "cruise": (OFFENCE, "P 10,32 70,32 84,38 70,44 10,44;P 34,16 48,32 38,32;P 34,60 48,44 38,44;P 10,24 18,32 10,32;P 10,52 18,44 10,44"),
    "ballistic": (OFFENCE, MISSILE),
    "sea_cruise": (
        OFFENCE,
        "P 30,14 66,14 76,19 66,24 30,24;P 40,4 48,14 42,14;P 14,44 86,44 74,60 24,60;P 40,34 60,34 60,44 40,44;W 3;L 50,34 50,26",
    ),
    "salvo": (
        OFFENCE,
        "P 26,10 31,20 31,50 36,58 16,58 21,50 21,20;P 50,6 55,16 55,52 60,62 40,62 45,52 45,16;P 74,10 79,20 79,50 84,58 64,58 69,50 69,20",
    ),
    "nuclear": (OFFENCE, "F 50,38,7;P 50,38 34,10 66,10;P 50,38 82,38 66,66;P 50,38 18,38 34,66;f 50,38,11;F 50,38,6;O 50,38,33"),
    # upgrades
    "composite_armour": (OFFENCE, SHIELD + ";p 50,20 64,26 62,40 50,54 38,40 36,26;P 50,27 57,30 56,39 50,46 44,39 43,30"),
    "smart_shells": (OFFENCE, "P 44,8 50,4 56,8 60,26 60,56 40,56 40,26;P 38,60 62,60 62,68 38,68;f 50,30,6"),
    "long_barrels": (OFFENCE, "P 10,34 72,34 72,30 88,30 88,48 72,48 72,44 10,44;P 10,26 34,26 34,52 10,52"),
    "jet_engines": (OFFENCE, PLANE),
    "smart_bombs": (OFFENCE, BOMB + ";O 80,20,10;F 80,20,4"),
    "missile_fuel": (OFFENCE, MISSILE + ";P 72,20 90,20 90,56 72,56;p 76,26 86,26 86,36 76,36"),
    "ship_steel": (OFFENCE, "P 12,38 88,38 74,60 24,60;P 36,20 64,20 64,38 36,38;l 24,48 78,48"),
    "body_armour": (DEFENCE, "P 30,10 42,10 50,20 58,10 70,10 78,24 72,30 72,66 28,66 28,30 22,24;W 3;l 50,26 50,60"),
    "hardened_walls": (
        DEFENCE,
        "P 14,16 86,16 86,64 14,64;W 3;l 14,32 86,32;l 14,48 86,48;l 38,16 38,32;l 62,16 62,32;l 26,32 26,48;l 50,32 50,48;l 74,32 74,48;l 38,48 38,64;l 62,48 62,64",
    ),
    "fast_radar": (DEFENCE, RADAR),
    "night_optics": (INTEL, "O 30,40,17;O 70,40,17;F 30,40,8;F 70,40,8;L 46,36 54,36;L 14,30 20,14;L 86,30 80,14"),
    "signals_network": (
        INTEL,
        "F 50,38,8;F 20,16,6;F 80,16,6;F 20,60,6;F 80,60,6;W 3;L 50,38 20,16;L 50,38 80,16;L 50,38 20,60;L 50,38 80,60;L 20,16 80,16;L 20,60 80,60",
    ),
    "cheap_operations": (INTEL, "F 50,22,12;P 26,66 32,42 68,42 74,66;P 32,16 68,16 64,8 36,8"),
    "satellite_network": (SATELLITE, SAT + ";W 3;A 50,66,22,205,335"),
    "logistics_software": (ECONOMY, "P 10,22 58,22 58,54 10,54;P 62,32 78,32 90,44 90,54 62,54;f 26,56,9;f 74,56,9;F 26,57,7;F 74,57,7"),
    "deep_drilling": (ECONOMY, "P 46,6 54,6 72,62 62,62 50,22 38,62 28,62;W 4;L 38,46 62,46;L 42,32 58,32;P 14,62 86,62 86,68 14,68"),
    "free_ports": (ECONOMY, "O 50,16,7;W 6;L 50,24 50,64;L 34,32 66,32;A 50,38,26,20,160;P 18,40 32,46 20,56;P 82,40 68,46 80,56"),
    # orders and buttons
    "stop": (PLAIN, "P 36,12 64,12 80,28 80,48 64,64 36,64 20,48 20,28;p 34,34 66,34 66,42 34,42"),
    "hold": (PLAIN, SHIELD),
    "attack": ("#ff6a4d", TARGET),
    "guard": (PLAIN, "P 50,10 72,18 70,40 50,62 30,40 28,18;f 50,34,10;F 50,34,5"),
    "scatter_units": (PLAIN, "F 50,38,7;P 50,4 60,18 40,18;P 50,72 60,58 40,58;P 12,38 28,28 28,48;P 88,38 72,28 72,48"),
    "return": (PLAIN, "A 52,38,22,-150,120;P 20,30 44,28 32,48"),
    "unload": (PLAIN, "P 20,10 80,10 80,30 20,30;P 42,34 58,34 58,50 70,50 50,69 30,50 42,50"),
    "rally": (PLAIN, "P 30,8 36,8 36,68 30,68;P 38,10 78,22 38,36"),
    "sell": (ECONOMY, COIN),
    "repair": (DEFENCE, "P 22,62 52,32 50,20 60,9 72,8 62,18 66,26 74,28 84,18 84,30 73,40 60,40 30,70"),
    "capture": (PLAIN, "P 26,8 32,8 32,68 26,68;P 34,10 80,10 70,22 80,34 34,34"),
    "missile_hit": ("#ff6a4d", MISSILE),
    "satellite": (SATELLITE, SAT),
    "money": (ECONOMY, COIN),
    "power": ("#ffe06a", "P 56,6 28,42 47,42 42,69 72,30 53,30"),
    "opinion": ("#8fd0ff", "F 34,24,10;P 16,64 20,38 48,38 52,64;F 68,20,9;P 56,38 82,38 86,64 58,64"),
    "rank": ("#ffd257", "P 50,6 58,28 82,28 63,42 70,66 50,52 30,66 37,42 18,28 42,28"),
    "offence": (OFFENCE, TARGET + ";F 50,38,6"),
    "defence": (DEFENCE, SHIELD),
    "economy": (ECONOMY, COIN),
    "intelligence": (INTEL, EYE),
    "menu": (PLAIN, "P 18,14 82,14 82,24 18,24;P 18,33 82,33 82,43 18,43;P 18,52 82,52 82,62 18,62"),
    "pause": (PLAIN, "P 30,12 43,12 43,64 30,64;P 57,12 70,12 70,64 57,64"),
    "play": (PLAIN, "P 32,10 76,38 32,66"),
    "lock": ("#8a97a3", "P 28,34 72,34 72,68 28,68;W 6;A 50,34,15,180,360;f 50,48,5;p 48,48 52,48 53,60 47,60"),
}


def pts(text):
    return [tuple(float(v) * S for v in p.split(",")) for p in text.split()]


def draw(color, spec):
    mask = Image.new("L", (100 * S, 75 * S), 0)
    d = ImageDraw.Draw(mask)
    w = 5
    for part in spec.split(";"):
        op, _, rest = part.strip().partition(" ")
        ink = 0 if op.islower() else 255
        op = op.upper()
        if op == "W":
            w = float(rest)
        elif op == "P":
            d.polygon(pts(rest), fill=ink)
        elif op == "L":
            q = pts(rest)
            d.line(q, fill=ink, width=int(w * S), joint="curve")
            for x, y in q:
                r = w * S / 2
                d.ellipse((x - r, y - r, x + r, y + r), fill=ink)
        else:
            v = [float(x) for x in rest.split(",")]
            x, y, r = (n * S for n in v[:3])
            box = (x - r, y - r, x + r, y + r)
            if op == "F":
                d.ellipse(box, fill=ink)
            elif op == "O":
                d.ellipse(box, outline=ink, width=int(w * S))
            elif op == "A":
                d.arc(box, v[3], v[4], fill=ink, width=int(w * S))
    size = (256, 192)
    mask = mask.resize(size, Image.LANCZOS)
    c = tuple(int(color[i : i + 2], 16) for i in (1, 3, 5))
    out = Image.new("RGBA", size, (*c, 0))
    glow = mask.filter(ImageFilter.GaussianBlur(9)).point(lambda v: int(v * 0.42))
    out.paste(Image.new("RGBA", size, (*c, 255)), (0, 0), glow)
    out.putalpha(glow)
    # a light from above gives the flat shape some body
    face = Image.new("RGBA", size)
    for y in range(size[1]):
        k = 1.12 - 0.34 * y / size[1]
        ImageDraw.Draw(face).line((0, y, size[0], y), fill=(*(min(255, int(v * k + 14 * (1 - y / size[1]))) for v in c), 255))
    face.putalpha(mask)
    return Image.alpha_composite(out, face)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, (color, spec) in GLYPHS.items():
        draw(color, spec).save(os.path.join(OUT, f"glyph_{name}.webp"), quality=90)
    print(f"{len(GLYPHS)} symbols")
