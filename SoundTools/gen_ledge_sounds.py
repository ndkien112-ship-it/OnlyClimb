import subprocess
import numpy as np
import scipy.io.wavfile as w
from scipy.signal import butter, lfilter

SR = 44100
rng = np.random.default_rng(21)


def band(x, lo, hi):
    b, a = butter(2, [lo / (SR / 2), hi / (SR / 2)], 'band')
    return lfilter(b, a, x)


def slap(y, at, gain, tone):
    m = int(0.1 * SR)
    t = np.arange(m) / SR
    s = (band(rng.standard_normal(m), 900, 5200) * np.exp(-t / 0.011) * 1.4 + np.sin(2 * np.pi * tone * t) * np.exp(-t / 0.03) * 0.8) * gain
    i = int(at * SR)
    y[i:i + m] += s[:len(y) - i]


def step(y, at, g):
    m = int(0.14 * SR)
    t = np.arange(m) / SR
    s = (np.sin(2 * np.pi * (95 - 40 * t / 0.14) * t) * np.exp(-t / 0.035)
         + band(rng.standard_normal(m), 1200, 6000) * np.exp(-t / 0.008) * 0.6
         + band(rng.standard_normal(m), 2000, 7000) * np.exp(-np.maximum(t - 0.02, 0) / 0.03) * 0.15) * g
    i = int(at * SR)
    y[i:i + m] += s[:len(y) - i]


def save(name, y):
    y = y / np.max(np.abs(y)) * 0.9
    y[-300:] *= np.linspace(1, 0, 300)
    w.write(name + '.wav', SR, (y * 32767).astype(np.int16))
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', name + '.wav', '-codec:a', 'libmp3lame', '-q:a', '2', name + '.mp3'])


y = np.zeros(int(0.3 * SR))
slap(y, 0, 1, 150)
slap(y, 0.05, 0.85, 132)
m = int(0.12 * SR)
t = np.arange(m) / SR
y[int(0.09 * SR):int(0.09 * SR) + m] += band(rng.standard_normal(m), 300, 1800) * np.exp(-t / 0.04) * 0.15
save('ledge_grab', y)

y = np.zeros(int(0.9 * SR))
m = int(0.5 * SR)
t = np.arange(m) / SR
y[:m] += band(rng.standard_normal(m), 500, 3500) * (0.4 + 0.6 * rng.random(m) ** 6) * np.sin(np.pi * t / 0.5) ** 1.2 * 0.35
step(y, 0.32, 1.0)
step(y, 0.72, 0.8)
save('ledge_climb', y)
