"""Generate Occular Mutation's movement sounds into OccularMutation/Sounds.

Run from the project directory: python dev/make_sounds.py
Qud loads any .wav in an enabled mod; a "-N" suffix makes variants of one clip that play at random.
"""
import math
import os
import struct
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "OccularMutation", "Sounds")


def biquad(signal, kind, freq, q=0.707):
    w = 2 * math.pi * freq / RATE
    alpha = math.sin(w) / (2 * q)
    cos = math.cos(w)
    if kind == "low":
        b = [(1 - cos) / 2, 1 - cos, (1 - cos) / 2]
    elif kind == "high":
        b = [(1 + cos) / 2, -(1 + cos), (1 + cos) / 2]
    else:  # band, constant peak gain
        b = [alpha, 0.0, -alpha]
    a = [1 + alpha, -2 * cos, 1 - alpha]
    b = [x / a[0] for x in b]
    a = [1.0, a[1] / a[0], a[2] / a[0]]
    out = np.zeros_like(signal)
    x1 = x2 = y1 = y2 = 0.0
    for i, x in enumerate(signal):
        y = b[0] * x + b[1] * x1 + b[2] * x2 - a[1] * y1 - a[2] * y2
        out[i] = y
        x2, x1, y2, y1 = x1, x, y1, y
    return out


def envelope(n, attack, decay):
    t = np.arange(n) / RATE
    rise = np.clip(t / attack, 0, 1)
    return rise * np.exp(-np.maximum(t - attack, 0) / decay)


def fade(signal, ms=8):
    n = min(len(signal), int(RATE * ms / 1000))
    signal[-n:] *= np.linspace(1, 0, n)
    return signal


def normalise(signal, peak_db):
    peak = np.max(np.abs(signal)) or 1.0
    return signal / peak * (10 ** (peak_db / 20))


def write(name, signal):
    os.makedirs(OUT, exist_ok=True)
    data = np.clip(signal, -1, 1)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(b"".join(struct.pack("<h", int(v * 32767)) for v in data))


def step(rng):
    n = int(RATE * 0.13)
    noise = rng.standard_normal(n)
    # Two contacts, heel then toe, a few milliseconds apart.
    toe = int(RATE * rng.uniform(0.012, 0.022))
    grit = biquad(noise, "band", rng.uniform(500, 900), q=0.9) * envelope(n, 0.002, rng.uniform(0.018, 0.026))
    grit += 0.6 * np.roll(biquad(noise, "band", rng.uniform(900, 1500), q=1.2) * envelope(n, 0.002, 0.014), toe)
    t = np.arange(n) / RATE
    thump = np.sin(2 * math.pi * rng.uniform(85, 120) * t) * envelope(n, 0.003, 0.025)
    signal = biquad(grit, "low", 2500) + 0.5 * thump
    return fade(normalise(signal, -4.0))


def splash(rng):
    n = int(RATE * 0.2)
    noise = rng.standard_normal(n)
    wash = biquad(noise, "band", rng.uniform(1600, 2400), q=0.7) * envelope(n, 0.004, 0.05)
    t = np.arange(n) / RATE
    bubbles = np.zeros(n)
    for _ in range(3):
        start = rng.uniform(0.01, 0.08)
        f0 = rng.uniform(600, 900)
        local = np.maximum(t - start, 0)
        chirp = np.sin(2 * math.pi * (f0 * local + 2500 * local ** 2)) * np.exp(-local / 0.02) * (t >= start)
        bubbles += chirp
    low = np.sin(2 * math.pi * 110 * t) * envelope(n, 0.003, 0.03)
    signal = biquad(wash, "low", 3500) + 0.35 * bubbles + 0.4 * low
    return fade(normalise(signal, -5.0))


def bump(rng):
    n = int(RATE * 0.16)
    t = np.arange(n) / RATE
    # A falling low tone reads as a dull knock rather than a footfall.
    freq = rng.uniform(70, 85) * np.exp(-t / 0.08)
    phase = 2 * math.pi * np.cumsum(freq) / RATE
    body = np.sin(phase) * envelope(n, 0.002, 0.05)
    knock = biquad(rng.standard_normal(n), "low", 600) * envelope(n, 0.001, 0.012)
    signal = body + 0.8 * knock
    return fade(normalise(signal, -3.0))


def main():
    rng = np.random.default_rng(27244811)
    for i in range(1, 5):
        write(f"occularmutation_step-{i}", step(rng))
    for i in range(1, 4):
        write(f"occularmutation_splash-{i}", splash(rng))
    for i in range(1, 3):
        write(f"occularmutation_bump-{i}", bump(rng))


if __name__ == "__main__":
    main()
