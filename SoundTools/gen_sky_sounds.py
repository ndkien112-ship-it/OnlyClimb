import numpy as np, subprocess
import scipy.io.wavfile as w
from scipy.signal import butter, lfilter

def onepole(x, a):
    y = np.zeros_like(x); acc = 0.0
    for i in range(len(x)):
        acc += (x[i] - acc) * a
        y[i] = acc
    return y

def loop_seam(y, sr, fade_s):
    f = int(sr * fade_s)
    head = y[:f].copy(); tail = y[-f:]
    k = np.linspace(0, 1, f)
    y[:f] = tail * (1 - k) + head * k
    return y[:-f]

def save(name, y, sr, peak):
    y = y / np.max(np.abs(y)) * peak
    w.write(name + ".wav", sr, (y * 32767).astype(np.int16))
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", name + ".wav", "-codec:a", "libmp3lame", "-q:a", "2", name + ".mp3"])

rng = np.random.default_rng(7)
sr = 22050
n = sr * 2
t = np.arange(n) / sr
wn = rng.uniform(-1, 1, n)
lp = onepole(wn, 0.06)
lp2 = onepole(lp, 0.1)
y = (lp2 * 2.4 + (wn - lp) * 0.05) * (0.85 + 0.15 * np.sin(t * np.pi))
save("jet_rumble", loop_seam(y, sr, 0.05), sr, 0.7)

n = sr * 3
t = np.arange(n) / sr
wn = rng.uniform(-1, 1, n)
deep = onepole(onepole(wn, 0.02), 0.05) * 6.0
mid = onepole(wn, 0.12) - onepole(wn, 0.03)
crack = np.zeros(n)
for _ in range(140):
    p = rng.integers(0, n - 800)
    L = rng.integers(200, 800)
    crack[p:p + L] += rng.uniform(-1, 1, L) * np.exp(-np.arange(L) / (L * 0.2)) * rng.uniform(0.3, 1.0)
b, a = butter(2, [1200 / (sr / 2), 4500 / (sr / 2)], btype="band")
crack = lfilter(b, a, crack)
sub = np.sin(2 * np.pi * 38 * t + 0.6 * np.sin(2 * np.pi * 0.7 * t)) * 0.35
y = deep + mid * 0.6 + crack * 0.5 + sub
y *= 0.85 + 0.15 * np.sin(2 * np.pi * t / 3.0)
save("meteor_roar", loop_seam(y, sr, 0.08), sr, 0.8)
print("done")
