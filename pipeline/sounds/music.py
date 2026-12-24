"""Composes the music: python music.py <folder for .wav files> [track ...]. Every note is written down here and played by code."""

import sys
from pathlib import Path
import numpy as np
from synth import *

NAMES = {"c": 0, "d": 2, "e": 4, "f": 5, "g": 7, "a": 9, "b": 11}


def hz(note):
    """a4 = 440 Hz; # raises, b after the letter lowers: "eb3"."""
    n = NAMES[note[0]] + 12 * (int(note[-1]) + 1) + note.count("#") - note[1:-1].count("b")
    return 440 * 2 ** ((n - 69) / 12)


def saw(f, seconds, detune=0.0, wobble=0.0, phase=0.0):
    x = t(seconds)
    v = 1 + wobble * np.sin(2 * np.pi * 5.1 * x + phase) * np.clip(x / 0.5, 0, 1)
    p = np.cumsum(f * 2 ** (detune / 1200) * v) / RATE + phase
    out = np.zeros(len(x))
    # built from single overtones, so high notes stay clean
    for k in range(1, min(28, int(15000 / f)) + 1):
        out += np.sin(2 * np.pi * k * p) / k * (1 - k / 40)
    return out * 0.6


def shape(seconds, attack, release):
    x = t(seconds)
    return np.minimum(x / attack, 1) * np.clip((seconds - x) / release, 0, 1)


def both(x, pan=0.0):
    return np.stack([x * np.sqrt((1 - pan) / 2), x * np.sqrt((1 + pan) / 2)], 1)


# ----- instruments: each returns stereo ----------------------------------------------------------


def pad(f, seconds, bright=900):
    n = seconds + 0.9
    e = shape(n, 0.9, 1.2)
    return np.stack([low(saw(f, n, d) + saw(f, n, -d * 0.7, phase=0.3) + 0.5 * saw(f / 2, n, d / 2), bright) * e for d in (7, -8)], 1) * 0.22


def strings(f, seconds, bright=2300, pan=0.0):
    n = seconds + 0.35
    e = shape(n, 0.16, 0.45)
    l = saw(f, n, 6, 0.0035) + saw(f, n, -7, 0.003, 0.4)
    r = saw(f, n, 3, 0.0035, 0.2) + saw(f, n, -11, 0.003, 0.7)
    return np.stack([low(l, bright) * e * np.sqrt((1 - pan) / 2), low(r, bright) * e * np.sqrt((1 + pan) / 2)], 1) * 0.42


def spic(f, seconds, pan=0.0, bright=3000):
    n = 0.26
    x = saw(f, n, 5) + saw(f, n, -6, phase=0.3)
    bow = band(noise(n, int(f)), 1500, 5000) * decay(n, 0.012) * 0.5
    return both((low(x, bright) * decay(n, 0.075, 0.006) + bow) * 0.62, pan)


def horn(f, seconds, bright=1300, pan=-0.2):
    n = seconds + 0.25
    x = saw(f, n, 2, 0.003) + saw(f, n, -3, 0.003, 0.5)
    e = shape(n, 0.07, 0.28)
    dull = low(x, 480)
    return both((dull + (low(x, bright) - dull) * np.minimum(t(n) / 0.16, 1)) * e * 0.62, pan)


def trumpet(f, seconds, pan=0.25):
    return horn(f, seconds, 3400, pan) * 0.72


def bass(f, seconds):
    n = seconds + 0.06
    x = np.sin(2 * np.pi * f * t(n)) * 0.9 + low(saw(f, n), 420) * 0.6
    return both(drive(x * shape(n, 0.008, 0.06), 1.3) * 0.62)


def pulse(f, seconds, pan=0.0):
    n = seconds
    x = low(np.tanh(saw(f, n) * 3), 1500 + 900 * np.exp(-1)) * decay(n, max(seconds * 0.5, 0.06), 0.004)
    return both(x * 0.34, pan)


def pluck(f, seconds, pan=0.2):
    n = 1.3
    x = (
        sum(np.sin(2 * np.pi * f * k * t(n)) * np.exp(-t(n) * (2.2 + k * 2.0)) / k**0.9 for k in range(1, 9))
        + high(noise(n, int(f)), 2500) * decay(n, 0.006) * 0.4
    )
    return both(x * 0.42 * np.minimum(t(n) / 0.002, 1), pan)


def bell(f, seconds, pan=0.0):
    n = 2.6
    return both(
        sum(np.sin(2 * np.pi * f * k * t(n)) * np.exp(-t(n) * (1.3 + k * 0.9)) * a for k, a in ((1, 1), (2.01, 0.5), (3.03, 0.25), (4.2, 0.12)))
        * 0.30,
        pan,
    )


def choir(f, seconds):
    n = seconds + 0.8
    x = np.stack([saw(f, n, d, 0.005, d) + saw(f, n, -d, 0.004, 0.4) for d in (8, -9)], 1)
    e = shape(n, 0.5, 0.9)[:, None]
    return np.stack([(band(x[:, k], 450, 800) * 1.4 + band(x[:, k], 950, 1300) * 0.8 + low(x[:, k], 300) * 0.4) for k in (0, 1)], 1) * e * 0.40


# ----- drums ---------------------------------------------------------------------------------------


def taiko(g=1, s=0):
    n = 0.95
    return both(
        drive(
            (
                sweep(n, 150, 54, 0.05) * decay(n, 0.23, 0.002) * 1.6
                + band(noise(n, s), 180, 900) * decay(n, 0.045) * 1.2
                + high(noise(n, s + 1), 2000) * decay(n, 0.004) * 0.6
            ),
            1.6,
        )
        * g
    )


def tom(g=1, s=0):
    n = 0.5
    return both(drive(sweep(n, 230, 96, 0.04) * decay(n, 0.12, 0.002) * 1.3 + band(noise(n, s), 300, 1500) * decay(n, 0.03), 1.4) * g * 0.7, 0.3)


def kick(g=1, s=0):
    n = 0.4
    return both(drive(sweep(n, 190, 47, 0.032) * decay(n, 0.15, 0.001) * 1.7 + high(noise(n, 1), 3000) * decay(n, 0.003) * 0.4, 1.7) * g * 0.95)


def snare(g=1, s=0):
    n = 0.42
    return both(
        (band(noise(n, s + 3), 900, 8000, 1) * decay(n, 0.085, 0.001) * 1.1 + sweep(n, 260, 175, 0.02) * decay(n, 0.06) * 0.7) * g * 0.8, 0.05
    )


def roll(g=1, s=0):
    n = 0.10
    return both(band(noise(n, s + 9), 1200, 7500, 1) * decay(n, 0.028, 0.001) * g * 0.6, 0.12)


def hat(g=1, s=0):
    n = 0.09
    return both(high(noise(n, s + 5), 7000) * decay(n, 0.018, 0.0005) * g * 0.35, -0.3)


def shaker(g=1, s=0):
    n = 0.12
    return both(band(noise(n, s + 6), 4500, 11000) * decay(n, 0.035, 0.015) * g * 0.35, 0.35)


def frame(g=1, s=0):
    n = 0.5
    return both((sweep(n, 175, 88, 0.03) * decay(n, 0.11, 0.002) * 1.2 + band(noise(n, s), 500, 2600) * decay(n, 0.018)) * g * 0.75, -0.15)


def ring(g=1, s=0):
    n = 0.22
    return both((band(noise(n, s + 2), 1800, 6500) * decay(n, 0.03, 0.0008) + np.sin(2 * np.pi * 480 * t(n)) * decay(n, 0.03) * 0.5) * g * 0.6, 0.25)


def crash(g=1, s=0):
    n = 3.0
    return np.stack([high(noise(n, k + s), 3500, 1) * decay(n, 0.75, 0.004) for k in (31, 32)], 1) * g * 0.30


def boom(g=1, s=0):
    n = 2.6
    return both(drive(sweep(n, 95, 34, 0.12) * decay(n, 0.75, 0.004) * 1.7 + low(noise(n, s), 300) * decay(n, 0.2) * 2.5, 1.4) * g)


def riser(seconds):
    x = t(seconds)
    return np.stack([band(noise(seconds, k), 600, 7000, 1) * (x / seconds) ** 3 * 0.5 for k in (41, 42)], 1)


DRUMS = {"T": taiko, "t": tom, "K": kick, "S": snare, "r": roll, "h": hat, "s": shaker, "F": frame, "i": ring, "C": crash, "B": boom}


class Track:
    def __init__(self, bpm, bars, beats=4):
        self.beat, self.beats = 60 / bpm, beats
        self.seconds = bars * beats * self.beat + 4.0
        self.dry = np.zeros((int(self.seconds * RATE), 2))
        self.wet = self.dry.copy()
        self.cache = {}

    def put(self, x, beat, gain, wet):
        i = int(beat * self.beat * RATE)
        if i >= len(self.dry):
            return
        n = min(len(x), len(self.dry) - i)
        self.dry[i : i + n] += x[:n] * gain
        self.wet[i : i + n] += x[:n] * gain * wet

    def play(self, instrument, bar, notes, gain=1.0, wet=0.3, step=1.0, **kw):
        """notes: "e4:2 g4 . b4+e5:4" = name:length in steps, . = pause, + = together."""
        at = bar * self.beats
        for word in notes.split():
            names, _, length = word.partition(":")
            length = float(length or 1) * step
            if names[0] != ".":
                for n in names.split("+"):
                    key = (instrument.__name__, n, length, tuple(kw.items()))
                    if key not in self.cache:
                        self.cache[key] = instrument(hz(n), length * self.beat, **kw)
                    self.put(self.cache[key], at, gain, wet)
            at += length

    def drum(self, kind, bar, pattern, gain=1.0, wet=0.25):
        """One sign per 16th: X loud, x normal, - soft, . nothing."""
        for i, c in enumerate(pattern.replace(" ", "")):
            if c != ".":
                g = {"X": 1.0, "x": 0.7, "-": 0.4}[c]
                key = (kind, i % 5)
                if key not in self.cache:
                    self.cache[key] = DRUMS[kind](1, i % 5)
                self.put(self.cache[key], bar * self.beats + i / 4, g * gain, wet)

    def finish(self, path, hall=2.6, dark=4200, loud=0.86):
        out = self.dry.copy()
        for k in (0, 1):
            out[:, k] += fftconvolve(self.wet[:, k], room(hall, dark, 50 + k, 0.02))[: len(out)] * 1.5
        out = np.stack([high(out[:, k], 28) for k in (0, 1)], 1)
        level = np.sqrt((out**2).mean())
        out = np.tanh(out / level * 0.21) * 1.1
        n = int(3.5 * RATE)
        out[-n:] *= (np.linspace(1, 0, n) ** 1.3)[:, None]
        save(path, out, loud)
        print(f"music: {Path(path).stem} {len(out) / RATE:.0f} s", flush=True)


def menu_1(path):
    """Calm and wide: a planet seen from above."""
    m = Track(72, 32)
    chords = ["d3+a3+f4", "bb2+f3+d4", "f3+c4+a4", "c3+g3+e4", "d3+a3+f4", "g2+d3+bb3", "bb2+f3+d4", "a2+e3+c#4"]
    roots = ["d2", "bb1", "f2", "c2", "d2", "g1", "bb1", "a1"]
    for i in range(32):
        k = i % 8
        m.play(pad, i, chords[k] + ":4", 0.75 if i < 4 else 0.95, 0.5, bright=700 + 500 * (i / 32))
        if i >= 4:
            m.play(bass, i, roots[k] + ":3.8", 0.55, 0.15)
        if i >= 8 and i % 2 == 0:
            m.drum("B", i, "X", 0.55, 0.4)
        if i >= 8:
            m.drum("T", i, "x..... ....x...-." if i % 2 else "X............-..", 0.35, 0.6)
        if i >= 16:
            m.play(
                spic,
                i,
                {
                    "d": "d4 a4 f4 a4 d5 a4 f4 a4",
                    "b": "bb3 f4 d4 f4 bb4 f4 d4 f4",
                    "f": "f4 c5 a4 c5 f5 c5 a4 c5",
                    "c": "c4 g4 e4 g4 c5 g4 e4 g4",
                    "g": "g3 d4 bb3 d4 g4 d4 bb3 d4",
                    "a": "a3 e4 c#4 e4 a4 e4 c#4 e4",
                }[roots[k][0]],
                0.30,
                0.5,
                0.5,
                pan=0.3,
            )
    horns = "f4:3 e4 d4:4 c4:2 d4 f4 e4:4 | d4:3 e4 f4:2 g4:2 f4:3 d4 e4:4".split("|")
    for start, g in ((8, 0.55), (16, 0.75), (24, 0.85)):
        m.play(horn, start, horns[0], g, 0.6)
        m.play(horn, start + 4, horns[1], g, 0.6)
    for start in (16, 24):
        m.play(strings, start, "a4:4 bb4:3 a4 a4:4 g4:4 a4:4 bb4:4 d5:4 c#5:4", 0.42, 0.6, pan=0.25)
        m.play(choir, start, "d4+a4:4 d4+f4:4 c4+f4:4 c4+e4:4 d4+f4:4 d4+g4:4 d4+f4:4 c#4+e4:4", 0.45, 0.7)
    for i in range(0, 32, 4):
        m.play(bell, i, ". . a5:2 | . f5 . . ".split("|")[i // 4 % 2], 0.35, 0.8, pan=0.4)
    m.drum("C", 16, "X", 0.6)
    m.drum("C", 24, "X", 0.7)
    m.finish(path, 4.2, 3600, 0.75)


def battle_1(path):
    """Marching forward: strings, war drums and brass."""
    m = Track(112, 44)
    line = {
        "e": "e3 e3 b3 e3 g3 e3 b3 e3 e3 e3 b3 e3 a3 g3 f#3 g3",
        "c": "c3 c3 g3 c3 e3 c3 g3 c3 c3 c3 g3 c3 a3 g3 e3 g3",
        "g": "g2 g2 d3 g2 b2 g2 d3 g2 g2 g2 d3 g2 e3 d3 b2 d3",
        "d": "d3 d3 a3 d3 f#3 d3 a3 d3 d3 d3 a3 d3 b3 a3 f#3 a3",
        "a": "a2 a2 e3 a2 c3 a2 e3 a2 a2 a2 e3 a2 f#3 e3 c3 e3",
        "b": "b2 b2 f#3 b2 d#3 b2 f#3 b2 b2 b2 f#3 b2 a3 f#3 d#3 f#3",
    }
    order = "eecg eadb eecg cdee".replace(" ", "")
    low_note = {"e": "e1", "c": "c2", "g": "g1", "d": "d2", "a": "a1", "b": "b1"}
    chord = {"e": "e3+b3+g4", "c": "c3+g3+e4", "g": "g3+d4+b4", "d": "d3+a3+f#4", "a": "a3+e4+c5", "b": "b2+f#3+d#4"}
    for i in range(44):
        c = order[(i - 4) % 16] if i >= 4 else "e"
        calm = 28 <= i < 32
        m.play(spic, i, line[c], 0.55 if not calm else 0.3, 0.3, 0.25, pan=-0.25)
        if i >= 4:
            m.play(bass, i, f"{low_note[c]}:1.5 {low_note[c]}:.5 {low_note[c]}:1 {low_note[c]}:1", 0.6 if not calm else 0.3, 0.1)
        if i >= 4 and not calm:
            m.drum("T", i, "X..x..X. ..x.X.x." if i % 2 else "X..x..X. ..X.x...", 0.62, 0.35)
            m.drum("s", i, "x-x-x-x- x-x-x-x-", 0.5)
        if i >= 12 and not calm:
            m.drum("S", i, "....X... ....X..-", 0.55)
            m.drum("r", i, "..-.-.-. .-..x-x-", 0.5)
        if i >= 12:
            m.play(strings, i, chord[c] + ":4", 0.30, 0.45, bright=1700)
        if i % 8 == 3:
            m.drum("r", i, "-.-.-.-. -xxxxxXX", 0.8)
    theme = [
        "e4:1.5 f#4:.5 g4:2 b4:3 a4 g4:2 e4:2 d4:3 .",
        "e4:1.5 g4:.5 a4:2 c5:3 b4 a4:2 f#4:2 b3:3 .",
        "e4:1.5 f#4:.5 g4:2 b4:3 d5 e5:2 d5:2 b4:3 .",
        "c5:2 b4 a4 a4:2 g4 f#4 e4:4 e4:3 .",
    ]
    for start, inst, g in ((12, horn, 0.75), (32, horn, 0.8), (32, trumpet, 0.55)):
        for k in range(4 if start == 12 else 3):
            m.play(inst, start + 4 * k, theme[k], g, 0.45)
    m.play(choir, 28, "e4+b4:4 e4+c5:4 d4+b4:4 d#4+b4:4", 0.6, 0.7)
    m.play(horn, 28, "b3:3 a3 g3:4 a3:3 g3 f#3:4", 0.6, 0.6)
    for i in (4, 12, 20, 32, 40):
        m.drum("C", i, "X", 0.9)
        m.drum("B", i, "X", 0.7)
    x = riser(4 * m.beat)
    m.put(x, 31 * 4, 0.6, 0.3)
    m.finish(path)


def battle_2(path):
    """Heat and dust: hand drums, plucked strings and a long low tone."""
    m = Track(98, 40)
    for i in range(40):
        calm = 20 <= i < 24
        if i % 2 == 0:
            m.play(pad, i, ("d2+a2+d3" if i % 8 < 6 else "eb2+bb2+eb3") + ":8", 0.8, 0.4, bright=620)
        if i >= 2 and not calm:
            m.drum("F", i, "X..-..x. X...x.-." if i % 2 else "X..-..x. x.x.X...", 0.85, 0.3)
            m.drum("i", i, "..x.-.-x ..x.-xx." if i % 2 else "..x.-..x ..x.-.x.", 0.7, 0.35)
        if i >= 8 and not calm:
            m.drum("T", i, "X....... ..x.X...", 0.55, 0.35)
            m.drum("s", i, "x.x-x.x- x.x-x.x-", 0.7)
        if i >= 8:
            m.play(bass, i, "d2:1.5 d2:.5 d2 f#2:.5 eb2:.5" if i % 4 != 3 else "eb2:1.5 eb2:.5 c2 d2", 0.6 if not calm else 0.3, 0.1)
    riff = ["d4 eb4 f#4 g4 a4 g4 f#4 eb4", "d4 . f#4 g4 a4 bb4 a4 g4", "f#4 g4 a4 bb4 a4 g4 f#4 eb4", "d4 eb4 d4 c4 d4:4"]
    for i in range(4, 40):
        m.play(pluck, i, riff[i % 4], 0.46 if not 20 <= i < 24 else 0.3, 0.4, 0.5, pan=0.3)
    for i in range(24, 40):
        m.play(spic, i, "d3 d3 a3 d3 d3 bb3 a3 d3 d3 d3 a3 d3 g3 f#3 eb3 d3", 0.42, 0.3, 0.25, pan=-0.3)
    song = ["a4:3 bb4:.5 a4:.5 g4:2 f#4:2", "g4:1.5 f#4:.5 eb4:2 d4:4", "d5:3 c5:.5 bb4:.5 a4:2 g4:2", "f#4 g4 a4 bb4 a4:4"]
    for start, inst, g in ((12, strings, 0.55), (20, choir, 0.7), (28, strings, 0.6), (28, horn, 0.5)):
        for k in range(8 if start in (12, 28) else 4):
            m.play(inst, start + k, song[k % 4], g, 0.6)
    for i in (8, 12, 24, 28, 36):
        m.drum("B", i, "X", 0.7)
        m.drum("C", i, "X", 0.5)
    m.put(riser(8 * m.beat), 22 * 4, 0.6, 0.3)
    m.finish(path, 2.2)


def battle_3(path):
    """Cold machines: a fast electric pulse under slow strings."""
    m = Track(124, 48)
    arp = {
        "g": "g2 g3 d3 g3 bb3 g3 d3 g3 g2 g3 d3 g3 c4 bb3 g3 d3",
        "e": "eb2 eb3 bb2 eb3 g3 eb3 bb2 eb3 eb2 eb3 bb2 eb3 bb3 g3 eb3 bb2",
        "c": "c2 c3 g2 c3 eb3 c3 g2 c3 c2 c3 g2 c3 g3 eb3 c3 g2",
        "d": "d2 d3 a2 d3 f#3 d3 a2 d3 d2 d3 a2 d3 a3 f#3 d3 a2",
    }
    wide = {"g": "g3+d4+bb4", "e": "eb3+bb3+g4", "c": "c3+g3+eb4", "d": "d3+a3+f#4"}
    root = {"g": "g1", "e": "eb1", "c": "c2", "d": "d2"}
    order = "ggeegcdd"
    for i in range(48):
        c = order[i // 2 % 8] if i >= 4 else "g"
        calm = 24 <= i < 32
        m.play(pulse, i, arp[c], 0.75 if not calm else 0.5, 0.25, 0.25, pan=0.15 if i % 2 else -0.15)
        if i >= 4 and i % 2 == 0:
            m.play(strings, i, wide[c] + ":8", 0.34 if i < 32 else 0.42, 0.5, bright=1300 + i * 25)
        if i >= 8 and not calm:
            m.drum("K", i, "X...X... X...X..x", 0.7, 0.05)
            m.drum("h", i, "..x.-.x. ..x.-.x-", 0.9, 0.1)
            m.play(bass, i, " ".join([root[c] + ":.5"] * 8), 0.45, 0.05)
        if i >= 16 and not calm:
            m.drum("S", i, "....X... ....X...", 0.65, 0.3)
            m.drum("t", i, "........ ..x.x.xX" if i % 4 == 3 else ".......x ........", 0.7, 0.3)
        if calm and i % 2 == 0:
            m.drum("T", i, "X..... ....x.....", 0.6, 0.6)
    tune = ["d5:6 c5:2", "bb4:4 a4:4", "g4:6 a4:2", "bb4:4 c5:4", "d5:6 f5:2", "eb5:4 d5:4", "a4:6 bb4:2", "a4:8"]
    for start, inst, g in ((16, horn, 0.55), (24, choir, 0.7), (32, horn, 0.6), (32, strings, 0.5)):
        for k in range(8 if start == 32 else 4):
            m.play(inst, start + 2 * k, tune[k], g, 0.6)
    for i in (8, 16, 32, 40):
        m.drum("C", i, "X", 0.8)
        m.drum("B", i, "X", 0.8)
    m.put(riser(8 * m.beat), 30 * 4, 0.7, 0.3)
    m.put(riser(4 * m.beat), 7 * 4, 0.5, 0.3)
    m.finish(path)


if __name__ == "__main__":
    tracks = {k: v for k, v in globals().items() if k.startswith(("menu_", "battle_"))}
    for name in sys.argv[2:] or tracks:
        tracks[name](Path(sys.argv[1], name + ".wav"))
