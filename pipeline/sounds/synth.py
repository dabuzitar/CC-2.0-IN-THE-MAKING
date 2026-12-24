"""Small sound laboratory shared by effects.py and music.py. Everything is computed, nothing is recorded."""

import wave
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

RATE = 44100


def t(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(seconds, seed=0):
    return np.random.default_rng(seed).standard_normal(int(seconds * RATE))


def low(x, f, order=2):
    return sosfilt(butter(order, min(f, RATE * 0.45), "low", fs=RATE, output="sos"), x)


def high(x, f, order=2):
    return sosfilt(butter(order, f, "high", fs=RATE, output="sos"), x)


def band(x, a, b, order=2):
    return sosfilt(butter(order, [a, min(b, RATE * 0.45)], "band", fs=RATE, output="sos"), x)


def decay(seconds, tau, attack=0.001):
    x = t(seconds)
    return np.minimum(x / attack, 1) * np.exp(-x / tau)


def sweep(seconds, f0, f1, tau):
    x = t(seconds)
    f = f1 + (f0 - f1) * np.exp(-x / tau)
    return np.sin(2 * np.pi * np.cumsum(f) / RATE)


def drive(x, k):
    return np.tanh(x * k) / np.tanh(k)


def fit(x, n):
    return x[:n] if len(x) >= n else np.pad(x, (0, n - len(x)))


def add(target, x, at=0.0, gain=1.0):
    """Mixes x into target at a time in seconds, cuts what does not fit."""
    i = int(at * RATE)
    if i >= len(target):
        return target
    n = min(len(x), len(target) - i)
    target[i : i + n] += x[:n] * gain
    return target


def fade(x, start=0.002, end=0.03):
    x = x.copy()
    a, b = int(start * RATE), int(end * RATE)
    if a:
        x[:a] *= np.linspace(0, 1, a)
    if b:
        x[-b:] *= np.linspace(1, 0, b) ** 1.5
    return x


def room(seconds, dark=3000, seed=5, pre=0.012):
    """Echo of an open landscape or a hall."""
    n = noise(seconds, seed) * np.exp(-t(seconds) / (seconds / 4.5))
    return np.concatenate([np.zeros(int(pre * RATE)), low(n, dark)]) * 0.05


def echo(x, seconds=1.2, amount=0.35, dark=2600, seed=5):
    return np.pad(x, (0, int(seconds * RATE))) + fftconvolve(x, room(seconds, dark, seed))[: len(x) + int(seconds * RATE)] * amount if amount else x


def save(path, x, peak=0.89, rate=RATE, endless=False):
    """"endless" sounds are filtered as if they had always been playing, so the end still fits the start."""
    x = np.asarray(x, float)
    if endless:
        spare = min(len(x), RATE)
        x = np.concatenate([x[-spare:], x, x[:spare]])
    if rate != RATE:
        n = int(x.shape[0] * rate / RATE)
        pos = np.linspace(0, x.shape[0] - 1, n)
        x = (
            np.interp(pos, np.arange(x.shape[0]), low(x, rate * 0.46, 4))
            if x.ndim == 1
            else np.stack([np.interp(pos, np.arange(x.shape[0]), low(x[:, k], rate * 0.46, 4)) for k in range(x.shape[1])], 1)
        )
    if endless:
        cut = round(spare * rate / RATE)
        x = x[cut:-cut]
    top = np.abs(x).max()
    if top > 0:
        x = x / top * peak
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1 if x.ndim == 1 else x.shape[1])
        f.setsampwidth(2)
        f.setframerate(rate)
        f.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
