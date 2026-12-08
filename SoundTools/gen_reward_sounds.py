import numpy as np, subprocess
import scipy.io.wavfile as w

sr = 44100

def save(name, y, peak=0.8):
    y = y / np.max(np.abs(y)) * peak
    w.write(name + ".wav", sr, (y * 32767).astype(np.int16))
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", name + ".wav", "-codec:a", "libmp3lame", "-q:a", "2", name + ".mp3"])

def bell(f, dur, decay=6.0, bright=1.0):
    t = np.arange(int(sr * dur)) / sr
    env = np.exp(-t * decay) * np.minimum(1, t / 0.004)
    y = np.sin(2 * np.pi * f * t) + 0.45 * bright * np.sin(2 * np.pi * f * 2.0 * t) * np.exp(-t * 4) + 0.2 * bright * np.sin(2 * np.pi * f * 3.01 * t) * np.exp(-t * 9)
    return y * env

def place(buf, y, at):
    i = int(at * sr)
    buf[i:i + len(y)] += y[:len(buf) - i]

rng = np.random.default_rng(3)

out = np.zeros(int(sr * 1.4))
notes = [1318.5, 1568.0, 1975.5, 2637.0]
for i, f in enumerate(notes):
    place(out, bell(f, 0.7, 7) * 0.6, i * 0.07)
for k in range(16):
    f = rng.uniform(2600, 4200)
    place(out, bell(f, 0.18, 22, 0.4) * rng.uniform(0.15, 0.35), 0.12 + k * 0.045 + rng.uniform(0, 0.02))
save("reward_claim", out)

out = np.zeros(int(sr * 1.6))
chord = [(783.99, 0.0), (987.77, 0.11), (1174.66, 0.22), (1567.98, 0.36)]
for f, at in chord:
    place(out, bell(f, 1.2, 3.2) * 0.55, at)
    place(out, bell(f * 0.5, 1.0, 3.5, 0.3) * 0.25, at)
save("quest_complete", out)

out = np.zeros(int(sr * 1.8))
t = np.arange(int(sr * 0.45)) / sr
creak = np.sin(2 * np.pi * (180 + 140 * t) * t + 3 * np.sin(2 * np.pi * 23 * t)) * np.exp(-t * 3)
creak += rng.uniform(-1, 1, len(t)) * 0.15 * np.exp(-t * 6)
place(out, creak * 0.5, 0.0)
thud_t = np.arange(int(sr * 0.25)) / sr
place(out, np.sin(2 * np.pi * 85 * thud_t) * np.exp(-thud_t * 18) * 0.9, 0.42)
for k in range(9):
    f = 1046.5 * 2 ** (k / 6)
    place(out, bell(f, 0.9, 5, 0.6) * 0.35, 0.5 + k * 0.05)
shimmer = np.zeros(int(sr * 1.2))
for k in range(40):
    place(shimmer, bell(rng.uniform(3000, 6000), 0.12, 30, 0.2) * rng.uniform(0.05, 0.15), rng.uniform(0, 1.05))
place(out, shimmer, 0.55)
save("chest_open", out)
print("done")
