"""The music, the gunshot and the zombie's groan, worked out from nothing but arithmetic, so the game owns all of them.

    pip install numpy scipy        (and ffmpeg for the .ogg files)
    python3 make.py <output folder>

Copy the results to Assets/Audio. Every number below is free to change; the same numbers always give the same sound."""
import os
import subprocess
import sys

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt

RATE = 44100
rng = np.random.default_rng(7)


def seconds(length):
    return np.arange(int(length * RATE)) / RATE


def band(x, low=None, high=None, order=2):
    if low and high:
        sos = butter(order, [low, high], 'bandpass', fs=RATE, output='sos')
    elif low:
        sos = butter(order, low, 'highpass', fs=RATE, output='sos')
    else:
        sos = butter(order, high, 'lowpass', fs=RATE, output='sos')
    return sosfilt(sos, x, axis=-1)


def noise(n):
    return rng.standard_normal(n)


def sweep(t, start, end, fall):
    """A tone that drops from one pitch to another."""
    pitch = end + (start - end) * np.exp(-t / fall)
    return np.sin(2 * np.pi * np.cumsum(pitch) / RATE)


def save(folder, name, sound, loudest, quality):
    sound = sound / np.abs(sound).max() * loudest
    pcm = (np.atleast_2d(sound).T * 32767).astype('<i2').tobytes()
    channels = 1 if sound.ndim == 1 else sound.shape[0]
    path = os.path.join(folder, name + '.ogg')
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 's16le', '-ar', str(RATE), '-ac', str(channels), '-i', '-',
                    '-c:a', 'libvorbis', '-q:a', str(quality), '-map_metadata', '-1', '-fflags', '+bitexact',
                    '-flags:a', '+bitexact', path], input=pcm, check=True)
    print('%s: %.1f s, %d kB' % (name, sound.shape[-1] / RATE, os.path.getsize(path) // 1000))


# ---------- gunshot ----------

def gunshot():
    """Crack, blast, a thump in the chest, the slide slamming back and home, and the room answering."""
    t = seconds(1.5)
    n = len(t)
    crack = band(noise(n), 2500) * np.exp(-t / 0.0016) * 2.2
    # most of it above 300 Hz, because a phone's speaker plays nothing lower
    blast = band(noise(n), 300, 5200) * np.exp(-t / 0.034) * 3.4 + band(noise(n), 450, 1700) * np.exp(-t / 0.085) * 1.5
    thump = sweep(t, 190, 48, 0.028) * np.exp(-t / 0.075) * 0.95
    shot = np.tanh((crack + blast + thump) * 2.2)

    slide = np.zeros(n)
    for at, pitch, level in ((0.046, 2100, 0.1), (0.083, 1450, 0.15)):
        k = int(at * RATE)
        s = t[:n - k]
        slide[k:] += level * (band(noise(n - k), 1200, 7000) * np.exp(-s / 0.006)
                              + np.sin(2 * np.pi * pitch * s) * np.exp(-s / 0.014) * 0.5)

    # a small hard room: a few separate echoes, then a wash that loses its treble first
    echo = np.zeros(int(0.9 * RATE))
    for at, level in ((0.009, 0.5), (0.016, -0.4), (0.027, 0.34), (0.041, -0.25), (0.063, 0.2)):
        echo[int(at * RATE)] = level
    s = seconds(0.9)
    wash = band(noise(len(s)), 150, 1500) * np.exp(-s / 0.19) + band(noise(len(s)), 1500, 6000) * np.exp(-s / 0.07) * 0.6
    echo += wash * np.minimum(s / 0.02, 1) * 0.021
    room = fftconvolve(shot, echo)[:n]
    sound = shot + slide + room * 1.1
    return sound * np.minimum((1.5 - t) / 0.2, 1)


# ---------- groan ----------

def groan():
    """A throat that no longer breathes for itself: slack vocal folds pushed through a mouth that slowly opens."""
    length = 2.6
    t = seconds(length)
    n = len(t)
    wander = band(noise(n), high=5) * 90
    pitch = np.interp(t, [0, 0.35, 1.2, 2.0, length], [62, 88, 80, 64, 50]) * (1 + 0.05 * np.sin(2 * np.pi * 4.3 * t)) + wander
    phase = np.cumsum(np.maximum(pitch, 30)) / RATE
    # each opening of the folds snaps shut; every other one is weaker, which is what makes it rattle
    cycle = phase % 1
    folds = np.where(cycle < 0.62, np.sin(np.pi * cycle / 0.62) ** 2, 0) - 0.3
    folds *= 1 - 0.45 * (np.floor(phase) % 2)
    folds = np.diff(folds, prepend=folds[0]) * 40
    air = band(noise(n), 300, 5000) * (0.10 + 0.22 * (cycle < 0.5))
    source = folds + air

    # the mouth: resonances that glide from a closed "uh" to an open "aah" and back
    places = np.linspace(0, n, 27).astype(int)
    shapes = {0: (380, 870, 2250), 0.35: (560, 1020, 2350), 0.6: (690, 1120, 2450), 1: (400, 800, 2200)}
    out = np.zeros(n)
    for a, b in zip(places[:-1], places[1:]):
        # overlapping slices, so the sound glides instead of stepping
        half = b - a
        lo, hi = max(0, a - half), min(n, b + half)
        where = np.arange(lo, hi)
        fade = np.clip(1 - np.abs(where - (a + b) / 2) / half, 0, 1)
        at = (a + b) / 2 / n
        voice = np.zeros(hi - lo)
        lead = min(lo, 2000)
        piece = source[lo - lead:hi]
        for f, width, level in zip(range(3), (90, 130, 220), (1, 0.62, 0.3)):
            centre = np.interp(at, list(shapes), [s[f] for s in shapes.values()])
            voice += band(piece, centre - width / 2, centre + width / 2, 1)[lead:] * level
        out[lo:hi] += voice * fade
    out += band(source, high=160) * 0.35
    out = np.tanh(out / np.abs(out).max() * 2.6)
    wet = band(noise(n), 900, 3200) * np.maximum(0, np.sin(2 * np.pi * 11 * t + 3 * np.sin(2 * np.pi * 1.7 * t))) ** 6 * 0.1
    swell = np.interp(t, [0, 0.25, 0.9, 1.7, length - 0.08, length], [0, 0.75, 1, 0.8, 0.02, 0])
    return (out + wet) * swell


# ---------- music ----------

BEAT = 60 / 54
BARS = 32


def music():
    """Two and a bit minutes that loop without a seam: everything that rings past the end is folded back to the start.
    It's in D, and never quite settles: the E flat beside it keeps pulling."""
    n = int(BARS * 4 * BEAT * RATE)
    total = np.zeros((2, n))
    note = lambda half_steps: 73.416 * 2 ** (half_steps / 12)      # from the D two octaves below middle C

    def put(sound, at, level=1.0, pan=0.0):
        start = int(at * RATE) % n
        where = (start + np.arange(len(sound))) % n
        for side, gain in ((0, np.sqrt((1 - pan) / 2)), (1, np.sqrt((1 + pan) / 2))):
            np.add.at(total[side], where, sound * level * gain * 1.414)

    def strings(pitch, length, bright):
        """A section of eight players, none of them quite in tune or in time."""
        t = seconds(length)
        out = np.zeros((2, len(t)))
        for player in range(8):
            drift = 1 + rng.normal(0, 0.0032) + 0.0016 * np.sin(2 * np.pi * rng.uniform(3.8, 5.4) * t + rng.uniform(0, 6))
            phase = 2 * np.pi * np.cumsum(pitch * drift) / RATE + rng.uniform(0, 6)
            voice = sum(np.sin(phase * k) / k ** 1.25 for k in range(1, 13) if pitch * k < bright * 3)
            side = rng.uniform(0.2, 0.8)
            out[0] += voice * (1 - side)
            out[1] += voice * side
        rise = np.interp(t, [0, length * 0.38, length * 0.62, length], [0, 1, 1, 0]) ** 1.4
        return band(out, high=bright) * rise / 8

    def put2(pair, at, level):
        start = int(at * RATE) % n
        where = (start + np.arange(pair.shape[1])) % n
        np.add.at(total[0], where, pair[0] * level)
        np.add.at(total[1], where, pair[1] * level)

    bar = 4 * BEAT
    # a drone under all of it. Whole numbers of waves fit the loop, so it has no join
    t = np.arange(n) / RATE
    fit = lambda f: round(f * n / RATE) * RATE / n
    for f, level in ((note(-12), 0.5), (note(-12) * 1.0045, 0.4), (note(-5), 0.16), (note(0), 0.14)):
        slow = 0.75 + 0.25 * np.sin(2 * np.pi * fit(0.031 + f / 9000) * t)
        total += np.sin(2 * np.pi * fit(f) * t) * slow * level * 0.34

    # the heart: two soft beats and a long wait. It starts late, and stops for four bars so you notice
    for b in range(BARS):
        if b < 4 or 20 <= b < 24:
            continue
        for beat in (0, 2):
            for late, level in ((0, 1.0), (0.27, 0.62)):
                s = seconds(0.55)
                put(sweep(s, 105, 41, 0.03) * np.exp(-s / 0.11) + band(noise(len(s)), high=240) * np.exp(-s / 0.03) * 0.5,
                    b * bar + beat * BEAT + late, 0.62 * level)

    # strings: one chord for every four bars, each leaning on the one before
    chords = [(0, 7, 15), (0, 8, 13), (-2, 7, 15), (1, 8, 17), (0, 7, 15), (-4, 3, 12), (1, 7, 13), (-1, 6, 14)]
    for i, chord in enumerate(chords):
        for voice in chord:
            put2(strings(note(voice + 12), bar * 5.4, 620 + 190 * (i % 4)), i * 4 * bar - bar * 0.7, 0.34)

    # an old piano in another room: a few notes, far apart
    def piano(pitch, length=6.0):
        s = seconds(length)
        out = np.zeros(len(s))
        for k in range(1, 9):
            stretch = k * np.sqrt(1 + 0.0007 * k * k)
            for detune in (0.9985, 1.0012):
                out += np.sin(2 * np.pi * pitch * stretch * detune * s) * np.exp(-s * (0.55 + 0.42 * k)) / k ** 1.5
        hammer = band(noise(len(s)), 200, 1800) * np.exp(-s / 0.012) * 0.35
        return (out + hammer) * np.minimum(s / 0.004, 1)

    tune = [(4, 0, 24), (4, 3, 27), (5, 2, 25), (8, 0, 31), (9, 1, 32), (9, 3, 25), (12, 0, 24), (13, 2, 20), (16, 1, 27), (17, 0, 25),
            (20, 0, 36), (21, 2, 37), (22, 2, 32), (25, 0, 24), (26, 1, 27), (27, 3, 25), (29, 0, 20), (30, 2, 19)]
    for b, beat, step in tune:
        put(band(piano(note(step)), high=2300), b * bar + beat * BEAT + rng.normal(0, 0.018), 0.15, rng.uniform(-0.5, 0.5))

    # metal dragged somewhere behind you, and a long breath before the heart comes back
    for b, pan in ((7, -0.8), (14.5, 0.75), (19, -0.4), (28, 0.85)):
        s = seconds(4.5)
        out = np.zeros(len(s))
        for f in (311, 467, 689, 934, 1377, 1811):
            bend = f * (1 + 0.035 * np.sin(2 * np.pi * 0.23 * s + f))
            out += np.sin(2 * np.pi * np.cumsum(bend) / RATE) * rng.uniform(0.4, 1)
        rough = 0.5 + 0.5 * band(noise(len(s)), high=28) / 0.03
        out = out * np.clip(rough, 0, 1.6) * np.sin(np.pi * s / 4.5) ** 3
        put(out, b * bar, 0.022, pan)
    s = seconds(2 * bar)
    swell = band(noise(len(s)), 220, 1300) * (s / s[-1]) ** 3 * np.minimum((s[-1] - s) / 0.12, 1)
    put(swell, 22 * bar, 0.16)

    # one big, dark room around everything, folded round the loop as well
    s = seconds(3.6)
    wet = np.zeros_like(total)
    for side in range(2):
        hall = band(noise(len(s)), 120, 2600) * np.exp(-s / 0.95) * np.minimum(s / 0.03, 1)
        hall /= np.sqrt((hall ** 2).sum())
        dry = band(np.tile(total[side], 2), 90)
        wet[side] = fftconvolve(dry, hall)[n:2 * n]
    mixed = total + wet * 0.55
    mixed = np.tanh(mixed / np.abs(mixed).max() * 1.5)
    return mixed


if __name__ == '__main__':
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    save(folder, 'Gunshot', gunshot(), 0.97, 5)
    save(folder, 'Groan', groan(), 0.6, 4)
    save(folder, 'Music', music(), 0.63, 3)
