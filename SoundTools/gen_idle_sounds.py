import numpy as np, subprocess
import scipy.io.wavfile as w
from scipy.signal import butter, lfilter

sr = 22050
rng = np.random.default_rng(11)

def bp(x, lo, hi, order=2):
    b, a = butter(order, [lo / (sr / 2), hi / (sr / 2)], btype="band")
    return lfilter(b, a, x)

def lpf(x, f, order=2):
    b, a = butter(order, f / (sr / 2))
    return lfilter(b, a, x)

def hpf(x, f, order=2):
    b, a = butter(order, f / (sr / 2), btype="high")
    return lfilter(b, a, x)

def env(n, att, dec):
    t = np.arange(n) / sr
    e = np.minimum(1.0, t / max(att, 1e-4)) * np.exp(-np.maximum(0, t - att) / dec)
    return e

def save(name, y, peak):
    y = y - np.mean(y)
    y = y / np.max(np.abs(y)) * peak
    fade = int(sr * 0.01)
    y[-fade:] *= np.linspace(1, 0, fade)
    w.write(name + ".wav", sr, (y * 32767).astype(np.int16))
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", name + ".wav", "-codec:a", "libmp3lame", "-q:a", "2", name + ".mp3"])

def sweep(f0, f1, n, curve=1.0):
    k = np.linspace(0, 1, n) ** curve
    f = f0 + (f1 - f0) * k
    return np.cumsum(2 * np.pi * f / sr)

def puff():
    n = int(sr * 1.6)
    t = np.arange(n) / sr
    wn = rng.uniform(-1, 1, n)
    body = bp(wn, 250, 2400) * (np.minimum(1, t / 0.12) * np.exp(-np.maximum(0, t - 0.12) / 0.55))
    air = hpf(wn, 3000) * 0.25 * np.exp(-t / 0.35)
    pf = bp(wn, 600, 3500) * env(n, 0.005, 0.05) * 1.6
    y = body * (1 - 0.3 * t / 1.6) + air + pf
    return lpf(y, 5000)

def gulp():
    n = int(sr * 0.42)
    t = np.arange(n) / sr
    ph = sweep(340, 110, n, 0.6)
    tone = np.sin(ph) * env(n, 0.01, 0.07)
    bub = np.sin(sweep(900, 520, n)) * env(n, 0.002, 0.03) * 0.4
    click = bp(rng.uniform(-1, 1, n), 1500, 4000) * env(n, 0.001, 0.008) * 0.6
    swallow = bp(rng.uniform(-1, 1, n), 120, 600) * np.exp(-np.abs(t - 0.22) / 0.05) * 0.5
    return tone + bub + click + swallow

def beat():
    bpm = 116.0
    bl = 60.0 / bpm
    n = int(sr * bl * 4)
    y = np.zeros(n)
    for i in range(4):
        s = int(i * bl * sr)
        L = int(sr * 0.35)
        k = np.sin(sweep(120, 42, L, 0.4)) * env(L, 0.002, 0.12)
        y[s:s + L] += k[: n - s] * 1.0
        if i % 2 == 1:
            sn = bp(rng.uniform(-1, 1, L), 900, 5000) * env(L, 0.001, 0.07) * 0.55 + np.sin(sweep(200, 170, L)) * env(L, 0.001, 0.05) * 0.3
            y[s:s + L] += sn[: n - s]
        h = int(s + bl * 0.5 * sr)
        Lh = int(sr * 0.06)
        if h + Lh < n:
            y[h:h + Lh] += hpf(rng.uniform(-1, 1, Lh), 6000) * env(Lh, 0.001, 0.015) * 0.35
    notes = [55.0, 55.0, 65.41, 73.42]
    for i, f in enumerate(notes):
        s = int(i * bl * sr)
        L = int(bl * sr * 0.85)
        tt = np.arange(L) / sr
        saw = 2 * ((tt * f) % 1.0) - 1
        bass = lpf(saw, 420) * env(L, 0.005, 0.25) * 0.45
        y[s:s + L] += bass[: n - s]
    return y

def salute():
    n = int(sr * 0.45)
    t = np.arange(n) / sr
    y = np.zeros(n)
    for d, a in [(0.0, 1.0), (0.055, 0.8)]:
        s = int(d * sr)
        L = n - s
        c = bp(rng.uniform(-1, 1, L), 1800, 5200) * env(L, 0.0005, 0.012) * a
        th = np.sin(sweep(160, 70, L)) * env(L, 0.001, 0.04) * 0.7 * a
        y[s:] += c + th
    return y + lpf(rng.uniform(-1, 1, n), 300) * env(n, 0.002, 0.05) * 0.3

def whistle():
    parts = []
    for f0, f1, d, c in [(1150, 2050, 0.24, 0.7), (0, 0, 0.08, 1), (1950, 1050, 0.36, 1.4)]:
        n = int(sr * d)
        if f0 == 0:
            parts.append(np.zeros(n))
            continue
        t = np.arange(n) / sr
        ph = sweep(f0, f1, n, c) + 0.08 * np.sin(2 * np.pi * 6 * t)
        e = np.sin(np.pi * np.linspace(0, 1, n)) ** 0.6
        breath = bp(rng.uniform(-1, 1, n), 1500, 4500) * 0.08
        parts.append((np.sin(ph) + 0.12 * np.sin(2 * ph)) * e + breath * e)
    return np.concatenate(parts)

def yawn():
    n = int(sr * 1.7)
    t = np.arange(n) / sr
    f0 = 230 - 90 * (t / 1.7) ** 0.8 + 6 * np.sin(2 * np.pi * 5 * t)
    ph = np.cumsum(2 * np.pi * f0 / sr)
    saw = 2 * ((ph / (2 * np.pi)) % 1.0) - 1
    open_ = np.clip(np.sin(np.pi * np.clip(t / 1.5, 0, 1)), 0, 1)
    v = bp(saw, 600, 900) * 1.0 + bp(saw, 1000, 1350) * 0.6 * open_ + bp(saw, 2300, 2900) * 0.2
    breath = bp(rng.uniform(-1, 1, n), 500, 3000) * 0.25
    e = np.minimum(1, t / 0.25) * np.exp(-np.maximum(0, t - 0.9) / 0.35)
    return (v + breath) * e

def magic():
    n = int(sr * 1.8)
    t = np.arange(n) / sr
    y = np.zeros(n)
    for i, f in enumerate([1046.5, 1318.5, 1568.0, 2093.0, 2637.0]):
        s = int(i * 0.07 * sr)
        L = n - s
        tt = np.arange(L) / sr
        y[s:] += (np.sin(2 * np.pi * f * tt) + 0.3 * np.sin(2 * np.pi * f * 2.01 * tt)) * np.exp(-tt / 0.55) * 0.5
    sp = hpf(rng.uniform(-1, 1, n), 5000) * (rng.uniform(0, 1, n) > 0.985) * np.exp(-t / 0.7) * 1.5
    y += sp
    whoosh = bp(rng.uniform(-1, 1, n), 800, 3000) * np.exp(-np.abs(t - 0.12) / 0.08) * 0.4
    y += whoosh
    out = y.copy()
    for d, g in [(0.083, 0.35), (0.127, 0.28), (0.191, 0.2)]:
        k = int(d * sr)
        out[k:] += y[:-k] * g
    return out

def chew():
    n = int(sr * 0.55)
    y = np.zeros(n)
    for d in [0.0, 0.17, 0.33]:
        s = int(d * sr)
        L = int(sr * 0.12)
        wn = rng.uniform(-1, 1, L)
        crackle = bp(wn * (rng.uniform(0, 1, L) > 0.8), 1500, 6000) * env(L, 0.002, 0.04) * 1.2
        squish = bp(wn, 200, 900) * env(L, 0.005, 0.05) * 0.6
        thump = np.sin(sweep(140, 80, L)) * env(L, 0.002, 0.03) * 0.5
        seg = (crackle + squish + thump) * rng.uniform(0.75, 1.0)
        e = min(L, n - s)
        y[s:s + e] += seg[:e]
    return y

save("idle_puff", puff(), 0.7)
save("idle_gulp", gulp(), 0.75)
save("idle_beat", beat(), 0.75)
save("idle_salute", salute(), 0.8)
save("idle_whistle", whistle(), 0.7)
save("idle_yawn", yawn(), 0.7)
save("idle_magic", magic(), 0.7)
save("idle_chew", chew(), 0.75)
print("done")
