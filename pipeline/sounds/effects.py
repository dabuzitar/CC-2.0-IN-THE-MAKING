"""Makes all battle and interface sounds: python effects.py <game folder> [name part ...]"""

import sys
from pathlib import Path
import numpy as np
from synth import *

MADE = {}


def sound(name, variations=1, rate=32000, peak=0.89):
    def wrap(f):
        MADE[name] = (f, variations, rate, peak)
        return f

    return wrap


def bang(seconds, size, seed, crack, r):
    """Every pitch fades at its own speed, deep tones last longest."""
    x = np.zeros(int(seconds * RATE))
    for f, g in ((45, 1.5), (80, 1.5), (140, 1.25), (250, 1.0), (450, 0.8), (800, 0.6), (1500, 0.45), (2800, 0.32), (5200, 0.22), (9000, 0.12)):
        tau = size * 0.62 * (f / 100) ** -0.52
        x += band(noise(seconds, r.integers(1e9)), f * 0.7, f * 1.42, 1) * decay(seconds, tau, 0.002 + 0.10 / f) * g
    x += sweep(seconds, 150 / size**0.4, 30, 0.09 * size) * decay(seconds, 0.33 * size, 0.003) * 2.6
    x += high(noise(seconds, seed + 7), 2500) * decay(seconds, 0.012, 0.0002) * 1.3 * crack
    return drive(x / np.abs(x).max() * 1.9, 1.0)


def blast(seconds, size, seed, crack=1.0):
    """Explosion: a bang, then debris raining down."""
    r = np.random.default_rng(seed)
    x = bang(seconds, size, seed, crack, r)
    for _ in range(int(26 * size)):
        at = r.random() ** 1.3 * seconds * 0.75 + 0.08
        l = 0.02 + r.random() * 0.05
        add(
            x,
            band(noise(l, r.integers(1e9)), 400 + r.random() * 1500, 3000 + r.random() * 4000, 1) * decay(l, l / 4),
            at,
            0.10 * r.random() * np.exp(-at / size),
        )
    return x


@sound("rifle", 3, peak=0.7)
def rifle(s):
    out = np.zeros(int(0.62 * RATE))
    r = np.random.default_rng(s)
    for i in range(3):
        a = (
            high(noise(0.16, r.integers(1e9)), 900) * decay(0.16, 0.012, 0.0003)
            + low(noise(0.16, r.integers(1e9)), 900) * decay(0.16, 0.03) * 1.6
            + sweep(0.16, 420, 120, 0.012) * decay(0.16, 0.02) * 0.9
        )
        add(out, drive(a, 2.2), 0.085 * i + r.random() * 0.012, 0.9 + r.random() * 0.2)
    return echo(out, 0.6, 0.5, 2400)


@sound("silenced", 2, peak=0.5)
def silenced(s):
    return echo(band(noise(0.18, s), 600, 3800) * decay(0.18, 0.022) + sweep(0.18, 300, 90, 0.02) * decay(0.18, 0.02) * 0.8, 0.3, 0.2)


@sound("mg", 3, peak=0.75)
def mg(s):
    out = np.zeros(int(0.85 * RATE))
    r = np.random.default_rng(s)
    for i in range(7):
        a = (
            band(noise(0.14, r.integers(1e9)), 500, 6500, 1) * decay(0.14, 0.017, 0.0003)
            + low(noise(0.14, r.integers(1e9)), 420) * decay(0.14, 0.04) * 2.2
            + sweep(0.14, 260, 75, 0.016) * decay(0.14, 0.03) * 1.3
        )
        add(out, drive(a, 2.6), 0.092 * i + r.random() * 0.006, 0.85 + r.random() * 0.25)
    return echo(out, 0.7, 0.5, 2000)


@sound("autocannon", 3, peak=0.85)
def autocannon(s):
    out = np.zeros(int(1.0 * RATE))
    r = np.random.default_rng(s)
    for i in range(4):
        a = (
            band(noise(0.3, r.integers(1e9)), 250, 5000, 1) * decay(0.3, 0.03, 0.0004) * 1.2
            + low(noise(0.3, r.integers(1e9)), 260) * decay(0.3, 0.08) * 3
            + sweep(0.3, 190, 52, 0.03) * decay(0.3, 0.075) * 2
        )
        add(out, drive(a, 2.3), 0.17 * i, 0.9 + r.random() * 0.15)
    return echo(out, 0.9, 0.5, 1700)


@sound("aa_gun", 2, peak=0.85)
def aa_gun(s):
    out = np.zeros(int(0.95 * RATE))
    r = np.random.default_rng(s)
    for i in range(6):
        a = (
            band(noise(0.22, r.integers(1e9)), 400, 6000, 1) * decay(0.22, 0.022, 0.0004) * 1.3
            + low(noise(0.22, r.integers(1e9)), 300) * decay(0.22, 0.055) * 2.4
            + sweep(0.22, 230, 70, 0.02) * decay(0.22, 0.05) * 1.7
        )
        add(out, drive(a, 2.4), 0.105 * i, 0.9 + r.random() * 0.15)
    return echo(out, 0.9, 0.45, 2100)


@sound("jet_gun", 2, peak=0.8)
def jet_gun(s):
    n = 0.75
    x = t(n)
    buzz = np.sign(np.sin(2 * np.pi * 74 * x)) * 0.5 + np.sin(2 * np.pi * 148 * x) * 0.4
    a = low(noise(n, s) * (0.55 + 0.45 * np.sin(2 * np.pi * 74 * x)), 3800) + buzz * 0.9
    return echo(drive(a * np.minimum(x / 0.03, 1) * np.clip((n - x) / 0.16, 0, 1), 1.8), 1.0, 0.6, 1800)


def gun(s, seconds, deep, long, bright):
    a = (
        high(noise(seconds, s), 1800) * decay(seconds, 0.006, 0.0002) * 1.8 * bright
        + band(noise(seconds, s + 1), 200, 2600, 1) * decay(seconds, 0.05 * long, 0.0006) * 1.4
    )
    a += (
        low(noise(seconds, s + 2), 170) * decay(seconds, 0.17 * long, 0.002) * 4.5
        + sweep(seconds, deep * 3.4, deep, 0.035) * decay(seconds, 0.16 * long, 0.002) * 2.9
    )
    return drive(a, 2.1)


@sound("cannon", 3)
def cannon(s):
    return echo(gun(s, 0.75, 52, 1, 1), 1.5, 0.75, 1500)


@sound("cannon_heavy", 3)
def cannon_heavy(s):
    return echo(gun(s, 1.0, 43, 1.35, 0.9), 1.9, 0.85, 1300)


@sound("howitzer", 2)
def howitzer(s):
    return echo(gun(s, 1.1, 40, 1.5, 0.7), 2.1, 0.95, 1100)


@sound("howitzer_heavy", 2)
def howitzer_heavy(s):
    return echo(gun(s, 1.4, 33, 2.0, 0.6), 2.6, 1.1, 900)


@sound("mortar", 2, peak=0.8)
def mortar(s):
    return echo(
        drive(sweep(0.5, 260, 78, 0.05) * decay(0.5, 0.09, 0.004) * 1.6 + band(noise(0.5, s), 180, 900) * decay(0.5, 0.06) * 2, 1.6), 0.9, 0.5, 1300
    )


@sound("charge", 2)
def charge(s):
    return blast(1.9, 0.8, s)


def whoosh(s, seconds, a, b, rise, tau, rumble=1.0):
    x = t(seconds)
    env = np.minimum(x / rise, 1) ** 1.5 * np.exp(-np.maximum(x - rise, 0) / tau)
    n = band(noise(seconds, s), a, b, 1) + high(noise(seconds, s + 1), 3000) * 0.35 + low(noise(seconds, s + 2), 160) * 2.2 * rumble
    flutter = 1 + 0.35 * low(noise(seconds, s + 3), 26) / 0.03 * 0.1
    return drive(n * env * flutter, 1.7)


@sound("rocket", 2)
def rocket(s):
    return echo(add(whoosh(s, 1.0, 500, 4200, 0.03, 0.26), gun(s, 0.4, 70, 0.6, 1), 0, 0.7), 1.0, 0.5, 2000)


@sound("missile", 3)
def missile(s):
    return echo(add(whoosh(s, 1.5, 420, 5200, 0.06, 0.42), gun(s, 0.3, 80, 0.5, 0.8), 0, 0.45), 1.2, 0.5, 2100)


@sound("missile_heavy", 2)
def missile_heavy(s):
    return echo(add(whoosh(s, 2.2, 260, 3600, 0.08, 0.7, 1.6), gun(s, 0.6, 50, 0.9, 0.8), 0, 0.7), 1.7, 0.6, 1600)


@sound("rocket_salvo", 3)
def rocket_salvo(s):
    return echo(whoosh(s, 0.95, 380, 5600, 0.035, 0.22, 1.2), 1.1, 0.55, 2000)


@sound("launch", 1)
def launch(s):
    n = 6.5
    x = t(n)
    env = np.minimum(x / 0.35, 1) * np.exp(-np.maximum(x - 1.8, 0) / 1.5)
    crackle = np.maximum(noise(n, s + 5) - 2.2, 0) * 3
    a = (
        low(noise(n, s), 120, 1) * 7
        + band(noise(n, s + 1), 150, 900, 1) * 2.4
        + band(noise(n, s + 2), 900, 4200, 1) * 0.8
        + band(crackle, 300, 3500, 1) * 2.5
    )
    return echo(drive(a * env, 1.5), 2.2, 0.8, 1200)


@sound("bomb_drop", 2, peak=0.45)
def bomb_drop(s):
    n = 1.1
    x = t(n)
    f = 1500 - 700 * x / n + s * 40
    return fade(
        np.sin(2 * np.pi * np.cumsum(f) / RATE) * 0.35 * np.minimum(x / 0.25, 1) + band(noise(n, s), 700, 2600) * 0.5 * np.minimum(x / 0.4, 1),
        0.05,
        0.2,
    )


@sound("torpedo", 1, peak=0.7)
def torpedo(s):
    out = np.zeros(int(1.6 * RATE))
    add(out, splash_(s, 0.9) * 0.8)
    r = np.random.default_rng(s)
    for _ in range(38):
        l = 0.03 + r.random() * 0.05
        f = 260 + r.random() * 700
        add(out, np.sin(2 * np.pi * f * t(l) * (1 + t(l) * 6)) * decay(l, l / 3, 0.004), 0.15 + r.random() * 1.3, 0.12)
    return out


def splash_(s, seconds):
    return (
        band(noise(seconds, s), 350, 5200, 1) * decay(seconds, seconds * 0.2, 0.03)
        + low(noise(seconds, s + 1), 220) * decay(seconds, seconds * 0.12, 0.01) * 3
        + sweep(seconds, 130, 48, 0.06) * decay(seconds, 0.12) * 0.8
    )


@sound("splash", 2)
def splash(s):
    return echo(splash_(s, 1.6), 0.8, 0.3, 3000)


@sound("hit", 4, peak=0.6)
def hit(s):
    r = np.random.default_rng(s)
    a = band(noise(0.22, s), 900, 7500, 1) * decay(0.22, 0.02, 0.0004) + low(noise(0.22, s + 3), 500) * decay(0.22, 0.035) * 1.8
    for f in (1250, 1870, 2710):
        a += np.sin(2 * np.pi * f * (0.85 + 0.3 * r.random()) * t(0.22)) * decay(0.22, 0.035) * 0.22
    return echo(a, 0.35, 0.25)


@sound("boom_small", 4)
def boom_small(s):
    return echo(blast(1.3, 0.55, s, 1.2), 0.9, 0.4, 1800)


@sound("boom_medium", 4)
def boom_medium(s):
    return echo(blast(2.1, 0.95, s), 1.4, 0.5, 1500)


@sound("boom_large", 3)
def boom_large(s):
    return echo(blast(3.3, 1.6, s), 2.0, 0.6, 1200)


@sound("boom_huge", 2)
def boom_huge(s):
    return echo(add(blast(5.0, 2.7, s), blast(3.0, 1.5, s + 9), 0.16, 0.5), 2.8, 0.7, 1000)


@sound("nuke", 1)
def nuke(s):
    n = 15.0
    x = t(n)
    out = np.zeros(len(x))
    add(out, blast(6.0, 3.6, s, 2.0), 0, 1.0)
    slow = 1 + 0.45 * low(noise(n, s + 3), 3) / 0.012 * 0.25
    rumble = low(noise(n, s + 1), 75, 2) * 9 + band(noise(n, s + 2), 70, 260, 1) * 2.4
    out += rumble * slow * np.minimum(x / 1.1, 1) * np.exp(-np.maximum(x - 2.5, 0) / 3.4) * 1.1
    add(out, blast(6.0, 3.0, s + 20, 0.2), 1.5, 0.85)  # the shock wave arrives later
    wind = band(noise(n, s + 4), 200, 1400, 1) * np.clip((x - 1.4) / 0.6, 0, 1) * np.exp(-np.maximum(x - 2.4, 0) / 2.2)
    out = out + wind * 0.9
    return fade(drive(out / np.abs(out).max() * 1.8, 1.0), 0, 2.5)


@sound("sonic_boom", 2, peak=0.95)
def sonic_boom(s):
    """The shock waves of nose and tail: two hard bangs a tenth of a second apart, then the echo rolls over the land."""
    n = 2.6
    r = np.random.default_rng(s)
    out = np.zeros(int(n * RATE))
    gap = 0.105 + 0.02 * r.random()
    for at, gain, crack in ((0, 1.0, 2.6), (gap, 0.95, 2.2)):
        add(out, bang(1.5, 0.75, s + int(at * 1000), crack, r), at, gain)
        # the pressure jumps within a thousandth of a second, that is the sharp crack that hurts the ears
        add(out, band(noise(0.12, s + 70 + int(at * 1000)), 600, 6500, 1) * decay(0.12, 0.012, 0.0002) * 3.4, at, gain)
        add(out, bang(1.2, 0.9, s + 40 + int(at * 1000), 0.6, r), at + 0.031, 0.42)  # thrown back by the ground
    out += low(noise(n, s + 3), 70, 1) * 6 * decay(n, 0.7, 0.05)
    return fade(echo(drive(out, 1.5), 3.4, 0.9, 850), 0, 1.0)


@sound("dig", 2)
def dig(s):
    """A heavy bomb drives into the ground without exploding."""
    n = 1.5
    r = np.random.default_rng(s)
    a = sweep(n, 120, 34, 0.06) * decay(n, 0.2, 0.002) * 2.2 + low(noise(n, s), 260) * decay(n, 0.13) * 3.5
    for i in range(26):
        l = 0.02 + r.random() * 0.07
        add(a, band(noise(l, r.integers(1e9)), 250, 2600, 1) * decay(l, l / 3), 0.05 + r.random() ** 1.4 * 1.1, 0.5 * r.random())
    return echo(drive(a, 1.3), 0.9, 0.4, 1400)


@sound("touchdown", 2, peak=0.6)
def touchdown(s):
    """Tyres that are pulled up to speed by the runway."""
    out = np.zeros(int(1.1 * RATE))
    for at, g in ((0, 1.0), (0.13, 0.8)):
        x = t(0.42)
        f = 900 + 420 * np.exp(-x / 0.10) + 40 * np.sin(2 * np.pi * 47 * x)
        squeal = np.sin(2 * np.pi * np.cumsum(f) / RATE + 1.5 * low(noise(0.42, s), 300) / 0.1) * decay(0.42, 0.11, 0.006)
        add(out, squeal * 0.6 + band(noise(0.42, s + 1), 700, 3200, 1) * decay(0.42, 0.10, 0.004) + low(noise(0.42, s + 2), 170) * decay(0.42, 0.07) * 3, at, g)
    return echo(out, 0.5, 0.3, 2200)


@sound("emp", 2)
def emp(s):
    n = 1.9
    x = t(n)
    r = np.random.default_rng(s)
    f = 90 + 2600 * np.exp(-x / 0.16) + 60 * np.sin(2 * np.pi * 31 * x)
    a = np.sin(2 * np.pi * np.cumsum(f) / RATE + 3.0 * np.sin(2 * np.pi * 173 * x)) * np.exp(-x / 0.42)
    for _ in range(60):
        l = 0.004 + r.random() * 0.02
        add(a, high(noise(l, r.integers(1e9)), 2500) * decay(l, l / 3), r.random() ** 1.5 * 1.6, 0.5 * r.random())
    return echo(a + low(noise(n, s), 140) * np.exp(-x / 0.3) * 4, 1.2, 0.45, 3800)


@sound("beam", 2, peak=0.7)
def beam(s):
    """Energy beam: a falling hum with a fast flutter and crackling air."""
    n = 0.95
    x = t(n)
    r = np.random.default_rng(s)
    f = 165 + 1500 * np.exp(-x / 0.05) + 25 * np.sin(2 * np.pi * 6 * x)
    ph = 2 * np.pi * np.cumsum(f) / RATE
    a = (np.sin(ph) + 0.6 * np.sin(ph * 2.01 + 1.5 * np.sin(ph * 0.5)) + 0.35 * np.sin(ph * 5.03)) * (0.75 + 0.25 * np.sin(2 * np.pi * 41 * x))
    a = a * np.minimum(x / 0.008, 1) * np.exp(-x / 0.34) + low(noise(n, s), 180) * np.exp(-x / 0.12) * 3
    for _ in range(34):
        l = 0.003 + r.random() * 0.012
        add(a, high(noise(l, r.integers(1e9)), 3000) * decay(l, l / 3), r.random() ** 1.4 * 0.6, 0.4 * r.random())
    return echo(drive(a, 1.5), 1.0, 0.4, 3200)


@sound("thunder", 3)
def thunder(s):
    n = 6.5
    x = t(n)
    r = np.random.default_rng(s)
    out = low(noise(n, s), 95, 1) * 5 * np.minimum(x / 0.3, 1) * np.exp(-x / 1.9) * (1 + 0.6 * low(noise(n, s + 1), 4) / 0.014 * 0.3)
    for i in range(9):
        add(out, blast(1.6, 0.9, s * 31 + i, 0.6), 0.05 + r.random() ** 1.6 * 2.4, 0.75 * np.exp(-i / 4))
    return fade(echo(out, 2.5, 0.8, 900), 0, 1.2)


@sound("jet_pass", 3)
def jet_pass(s):
    n = 4.2
    x = t(n)
    m = 1.75
    near = 1 / np.sqrt(1 + ((x - m) / 0.33) ** 2)
    src = band(noise(n, s), 160, 2400, 1) * 1.2 + low(noise(n, s + 1), 200) * 3 + band(noise(n, s + 2), 2200, 6500) * 0.6
    # the pitch falls when the aircraft has passed
    speed = 1.28 - 0.52 / (1 + np.exp(-(x - m) * 7))
    pos = np.cumsum(speed)
    pos = np.clip(pos / pos[-1] * (len(x) - 1), 0, len(x) - 1)
    a = np.interp(pos, np.arange(len(x)), src) * near**1.25
    whine = np.sin(2 * np.pi * np.cumsum(2300 * speed) / RATE) * near**2 * 0.10
    return fade(echo(drive(a + whine, 1.4), 1.2, 0.45, 1600), 0.2, 0.5)


# ----- loops for the background ------------------------------------------------------------


def loop(x, blend=1.0):
    """Cross-fades the end into the start, so nobody hears the seam."""
    b = int(blend * RATE)
    w = np.linspace(0, 1, b)
    out = x[:-b].copy()
    out[:b] = x[:b] * np.sqrt(w) + x[-b:] * np.sqrt(1 - w)
    return out


@sound("loop_wind", 1, 22050, 0.6)
def wind(s):
    n = 13
    g = 0.6 + 0.4 * low(noise(n, s + 1), 0.4, 1) / 0.0045 * 0.35
    return loop(band(noise(n, s), 90, 620, 1) * np.clip(g, 0.1, 2) + band(noise(n, s + 2), 700, 1500, 2) * np.clip(g - 0.5, 0, 2) * 0.4)


@sound("loop_rain", 1, 32000, 0.6)
def rain(s):
    n = 10
    a = high(noise(n, s), 1600, 1) * 0.35 + band(noise(n, s + 1), 350, 1500, 1) * 0.25
    r = np.random.default_rng(s)
    for _ in range(1500):
        l = 0.006 + r.random() * 0.012
        add(a, np.sin(2 * np.pi * (1400 + r.random() * 3800) * t(l)) * decay(l, l / 3), r.random() * (n - 0.1), 0.35 * r.random())
    return loop(a)


@sound("loop_engine", 1, 22050, 0.7)
def engine(s):
    n = 7
    x = t(n)
    f = 31 * (1 + 0.012 * np.sin(2 * np.pi * 0.6 * x))
    ph = 2 * np.pi * np.cumsum(f) / RATE
    a = sum(np.sin(ph * k + k) / k**0.8 for k in (1, 2, 3, 4, 6, 8)) * (0.8 + 0.2 * np.sin(ph / 2))
    clank = band(noise(n, s), 900, 2400, 1) * (np.maximum(np.sin(2 * np.pi * 9.5 * x), 0) ** 6)
    return loop(drive(a * 0.5 + low(noise(n, s + 1), 210, 1) * 2.4 + clank * 0.55, 1.3))


@sound("loop_rotor", 1, 22050, 0.7)
def rotor(s):
    n = 6
    x = t(n)
    p = (x * 11.5) % 1
    chop = np.exp(-p * 7) * np.minimum(p / 0.03, 1)
    return loop(
        low(noise(n, s), 420, 1) * chop * 5 + np.sin(2 * np.pi * 46 * x) * chop * 1.1 + band(noise(n, s + 1), 1800, 4200, 1) * (0.15 + chop * 0.25),
        0.522,
    )


@sound("loop_jet", 1, 32000, 0.7)
def jet(s):
    """Turbine and exhaust of a jet engine without afterburner."""
    n = 9
    x = t(n)
    g = np.clip(1 + 0.3 * low(noise(n, s + 1), 6) / 0.017 * 0.3, 0.4, 1.8)
    a = low(noise(n, s), 130, 1) * 4.5 + band(noise(n, s + 2), 130, 950, 1) * 2.2 + band(noise(n, s + 3), 900, 4600, 1) * 0.6
    whine = sum(np.sin(2 * np.pi * f * x + f) * v for f, v in ((2310, 0.10), (2316, 0.08), (3465, 0.05), (4620, 0.03)))
    return loop(drive(a * g * 0.55, 1.2) + whine * 0.6)


@sound("loop_burner", 1, 32000, 0.8)
def burner(s):
    """Raw fuel that burns behind the engine: a deep roar that tears the air."""
    n = 9
    g = np.clip(1 + 0.5 * low(noise(n, s + 1), 11) / 0.022 * 0.3, 0.3, 2.2)
    tear = np.maximum(noise(n, s + 5) - 2.2, 0) * 3
    a = low(noise(n, s), 85, 1) * 8 + band(noise(n, s + 2), 60, 430, 1) * 3.2 + band(tear, 220, 3600, 1) * 3.6
    return loop(drive(a * g * 0.5, 1.5))


@sound("loop_prop", 1, 22050, 0.7)
def prop(s):
    """Big propellers that do not turn at quite the same speed."""
    n = 9
    x = t(n)
    a = np.zeros(len(x))
    for f, g in ((98, 1.0), (99, 0.9), (101, 0.8)):
        for k in range(1, 9):
            a += np.sin(2 * np.pi * f * k * x + k * f) * g / k**1.1
    return loop(drive(a * 0.32 + low(noise(n, s), 260, 1) * 1.6 + band(noise(n, s + 1), 600, 2200, 1) * 0.25, 1.3))


@sound("loop_fire", 1, 22050, 0.6)
def fire(s):
    n = 9
    a = low(noise(n, s), 260, 1) * (1 + 0.5 * low(noise(n, s + 1), 5) / 0.015 * 0.3) * 2
    r = np.random.default_rng(s)
    for _ in range(340):
        l = 0.003 + r.random() * 0.02
        add(a, band(noise(l + 0.002, r.integers(1e9)), 900, 6000, 1) * decay(l + 0.002, l / 3 + 0.001), r.random() * (n - 0.1), 1.6 * r.random() ** 2)
    return loop(a)


@sound("loop_alarm", 1, 22050, 0.5)
def base_alarm(s):
    x = t(6.0)
    f = 420 + 260 * (0.5 - 0.5 * np.cos(2 * np.pi * x / 3.0))
    wail = np.tanh(1.6 * np.sin(2 * np.pi * np.cumsum(f) / RATE)) * 0.5
    # a second far-away siren answers a little later, both without a seam
    both = wail + 0.35 * low(np.roll(wail, int(0.42 * RATE)), 1100)
    return low(both, 2000)[len(x) // 2 :]


@sound("loop_town", 1, 22050, 0.5)
def town(s):
    n = 14
    a = band(noise(n, s), 70, 420, 1) * 0.9 + band(noise(n, s + 1), 400, 1200, 1) * 0.12
    for f, at in ((392, 3.1), (440, 6.4), (349, 10.2)):
        add(
            a,
            low(np.sign(np.sin(2 * np.pi * f * t(0.4))) + np.sign(np.sin(2 * np.pi * f * 1.26 * t(0.4))), 1500)
            * fade(np.ones(int(0.4 * RATE)), 0.02, 0.05),
            at,
            0.035,
        )
    return loop(a)


# ----- interface ---------------------------------------------------------------------------------


def tone(f, seconds, tau, kind="soft", attack=0.004):
    x = t(seconds)
    a = np.sin(2 * np.pi * f * x)
    if kind == "bell":
        a += 0.5 * np.sin(2 * np.pi * f * 2.01 * x) * np.exp(-x / tau * 1.5) + 0.25 * np.sin(2 * np.pi * f * 3.02 * x) * np.exp(-x / tau * 3)
    if kind == "radio":
        a = drive(a + 0.3 * np.sin(2 * np.pi * f * 2 * x), 1.6)
    return a * decay(seconds, tau, attack)


def seq(length, *notes):
    out = np.zeros(int(length * RATE))
    for at, x, g in notes:
        add(out, x, at, g)
    return out


def click_noise(f1, f2, l, s=1):
    return band(noise(l, s), f1, f2, 1) * decay(l, l / 5, 0.0004)


@sound("click", 1, peak=0.45)
def click(s):
    return fade(seq(0.09, (0, tone(1650, 0.05, 0.008), 0.7), (0, click_noise(1800, 7000, 0.03), 0.6), (0.028, tone(1100, 0.05, 0.010), 0.35)))


@sound("select", 2, peak=0.45)
def select(s):
    f = 880 + 90 * (s % 2)
    return fade(
        seq(
            0.22, (0, tone(f, 0.09, 0.022, "radio"), 0.6), (0.055, tone(f * 1.335, 0.13, 0.03, "radio"), 0.55), (0, click_noise(900, 3500, 0.05), 0.4)
        )
    )


@sound("order", 2, peak=0.45)
def order(s):
    f = 660 + 60 * (s % 2)
    return fade(
        seq(
            0.24,
            (0, click_noise(700, 3000, 0.10, s), 0.45),
            (0.02, tone(f, 0.08, 0.025, "radio"), 0.6),
            (0.085, tone(f, 0.10, 0.03, "radio"), 0.6),
            (0.17, click_noise(700, 2600, 0.05, s + 1), 0.35),
        )
    )


@sound("order_attack", 2, peak=0.5)
def order_attack(s):
    f = 392 + 30 * (s % 2)
    return fade(
        seq(
            0.30,
            (0, click_noise(500, 2600, 0.10, s), 0.5),
            (0.02, tone(f, 0.11, 0.035, "radio"), 0.8),
            (0.11, tone(f * 1.5, 0.15, 0.04, "radio"), 0.8),
        )
    )


@sound("launch_order", 1, peak=0.6)
def launch_order(s):
    x = t(0.9)
    up = np.sin(2 * np.pi * np.cumsum(220 + 660 * (x / 0.9) ** 2) / RATE) * np.minimum(x / 0.1, 1)
    return echo(
        fade(
            seq(
                1.15,
                (0, low(np.sign(up) * 0.4 + up, 2600), 0.35),
                (0.9, tone(988, 0.25, 0.09, "radio"), 0.9),
                (0.9, click_noise(200, 3000, 0.15), 0.8),
            )
        ),
        0.5,
        0.3,
    )


@sound("place", 1, peak=0.65)
def place(s):
    return echo(
        seq(
            0.6,
            (0, sweep(0.3, 170, 55, 0.04) * decay(0.3, 0.08), 1.4),
            (0, click_noise(200, 2400, 0.16), 1.3),
            (0.11, band(noise(0.4, 3), 900, 3200) * decay(0.4, 0.12, 0.05), 0.35),
        ),
        0.4,
        0.3,
    )


@sound("refuse", 1, peak=0.45)
def refuse(s):
    return fade(
        seq(
            0.32,
            (0, low(np.sign(tone(165, 0.11, 0.2)) * fade(np.ones(int(0.11 * RATE)), 0.004, 0.02), 1100), 0.6),
            (0.15, low(np.sign(tone(131, 0.15, 0.2)) * fade(np.ones(int(0.15 * RATE)), 0.004, 0.03), 1000), 0.6),
        )
    )


@sound("ready", 1, peak=0.5)
def ready(s):
    return echo(
        seq(0.9, (0, tone(659, 0.5, 0.16, "bell"), 0.6), (0.10, tone(880, 0.5, 0.18, "bell"), 0.6), (0.20, tone(1319, 0.6, 0.20, "bell"), 0.5)),
        0.8,
        0.35,
        5000,
    )


@sound("cash", 1, peak=0.5)
def cash(s):
    return echo(
        seq(
            0.8,
            *[(0.05 * i, tone(f, 0.4, 0.09, "bell", 0.001), 0.4) for i, f in enumerate((2093, 2637, 2349, 3136, 2794))],
            (0, click_noise(2500, 9000, 0.08), 0.5),
        ),
        0.5,
        0.3,
        7000,
    )


@sound("alarm", 1, peak=0.55)
def alarm(s):
    out = np.zeros(int(1.1 * RATE))
    for i in range(3):
        add(
            out,
            low(np.sign(np.sin(2 * np.pi * 740 * t(0.13))) + np.sign(np.sin(2 * np.pi * 748 * t(0.13))), 2600)
            * fade(np.ones(int(0.13 * RATE)), 0.004, 0.02),
            0.30 * i,
            0.4,
        )
        add(out, low(np.sign(np.sin(2 * np.pi * 554 * t(0.13))), 2400) * fade(np.ones(int(0.13 * RATE)), 0.004, 0.02), 0.30 * i + 0.14, 0.5)
    return echo(out, 0.7, 0.35, 3000)


@sound("siren", 1, peak=0.75)
def siren(s):
    n = 5.6
    x = t(n)
    f = 300 + 360 * np.clip(np.sin(2 * np.pi * x / 2.8 - np.pi / 2) * 0.5 + 0.5, 0, 1) ** 0.7
    ph = 2 * np.pi * np.cumsum(f) / RATE
    a = sum(np.sin(ph * k * d) / k for k in (1, 2, 3, 4, 5) for d in (1, 1.006))
    return echo(fade(low(drive(a * 0.35, 1.6), 2300), 0.3, 0.6), 2.0, 0.7, 1800)


def brass(f, seconds, bright=1.0):
    x = t(seconds)
    v = 1 + 0.004 * np.sin(2 * np.pi * 5.2 * x) * np.clip(x - 0.25, 0, 1)
    ph = np.cumsum(f * v) / RATE
    a = sum((2 * ((ph * d) % 1) - 1) for d in (1, 1.004, 0.997)) / 3
    env = np.minimum(x / 0.045, 1) * np.clip((seconds - x) / 0.12, 0, 1)
    dull = low(a, 700)
    return (dull + (low(a, 700 + 2600 * bright) - dull) * np.minimum(x / 0.09, 1) * (0.5 + 0.5 * np.exp(-x / 0.8))) * env


@sound("news", 1, 44100, 0.6)
def news(s):
    return echo(
        seq(
            2.3,
            *[(0.14 * i, tone(f, 0.35, 0.10, "bell", 0.002), 0.45) for i, f in enumerate((1175, 1175, 1568, 1175, 1760, 1568, 1175, 2349))],
            (0, brass(196, 0.5), 0.6),
            (0.56, brass(294, 0.5), 0.6),
            (1.12, brass(392, 1.0), 0.6),
            (1.12, brass(294, 1.0), 0.4),
        ),
        1.3,
        0.4,
        4500,
    )


@sound("victory", 1, 44100, 0.8)
def victory(s):
    b = 0.24
    n = [
        (0, 392, 1),
        (1, 392, 0.5),
        (1.5, 392, 0.5),
        (2, 523, 2),
        (4, 494, 1),
        (5, 523, 1),
        (6, 587, 2),
        (8, 659, 1),
        (9, 587, 0.5),
        (9.5, 659, 0.5),
        (10, 784, 6),
    ]
    parts = [(at * b, brass(f, l * b + 0.08), 0.6) for at, f, l in n] + [(at * b, brass(f / 2, l * b + 0.08, 0.7), 0.5) for at, f, l in n]
    parts += [(10 * b, brass(f, 6 * b), 0.4) for f in (262, 330, 523, 659)] + [
        (at * b, sweep(0.9, 110, 52, 0.06) * decay(0.9, 0.25), 0.9) for at in (0, 2, 4, 6, 8, 9, 9.5, 10, 11, 12, 13, 14, 15)
    ]
    return echo(seq(18 * b, *parts, (10 * b, high(noise(2.5, 4), 4500) * decay(2.5, 0.7), 0.25)), 2.4, 0.6, 4000)


@sound("defeat", 1, 44100, 0.75)
def defeat(s):
    b = 0.62
    n = [(0, 294, 2), (2, 277, 2), (4, 233, 2), (6, 220, 4)]
    parts = (
        [(at * b, brass(f, l * b + 0.15, 0.25), 0.5) for at, f, l in n]
        + [(at * b, brass(f / 2, l * b + 0.15, 0.2), 0.6) for at, f, l in n]
        + [(6 * b, brass(f, 4 * b, 0.2), 0.35) for f in (147, 175, 110)]
    )
    return echo(seq(10.4 * b, *parts, *[(k * b, sweep(1.2, 80, 42, 0.08) * decay(1.2, 0.35), 0.9) for k in (0, 2, 4, 6, 6.5)]), 2.6, 0.7, 2600)


if __name__ == "__main__":
    out = Path(sys.argv[1], "sounds")
    parts = [a for a in sys.argv[2:] if not a.startswith("--")]
    made = 0
    # "--share=2/5" makes every fifth sound, so several processes can work side by side
    me, of = next((map(int, a[8:].split("/")) for a in sys.argv if a.startswith("--share=")), (1, 1))
    for n, (name, (f, count, rate, peak)) in enumerate(MADE.items()):
        if n % of != me - 1:
            continue
        if parts and not any(p in name for p in parts):
            continue
        for i in range(count):
            x = f(11 + i * 17)
            endless = name.startswith("loop_")
            save(out / (f"{name}_{i + 1}.wav" if count > 1 else f"{name}.wav"), x if endless else fade(x, 0.0005, 0.04), peak, rate, endless)
            made += 1
    print(f"sounds: {made} files")
