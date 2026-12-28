"""Works out what a mouth is doing in every recorded line and writes public/js/lips.js.

The words give the order of the sounds. The recording gives the time: each sound is stretched or squeezed until loud ones
lie on loud parts, hisses on bright parts and closed lips on quiet ones. Run after voices.py; same needs."""

import json
import re
import subprocess

import numpy as np
from kokoro_onnx.tokenizer import Tokenizer

from paths import ROOT
from voices import CAST

SITE = ROOT + 'pi-web/public/'
RATE, STEP = 24000, 240  # a hundred looks a second
OUT = 20  # what the game keeps
# sounds: shape, usual length in hundredths, how loud, how bright
SOUNDS = {
    **dict.fromkeys('aɑʌæɐ', ('a', 11, 1.0, 0.5)),
    **dict.fromkeys('iɪeɛjɜəᵊ', ('E', 8, 0.8, 0.6)),
    **dict.fromkeys('ɔɒo', ('O', 11, 0.95, 0.3)),
    **dict.fromkeys('uʊw', ('U', 8, 0.7, 0.2)),
    'ɹ': ('U', 5, 0.65, 0.35),
    'r': ('U', 5, 0.65, 0.35),
    **dict.fromkeys('pb', ('P', 7, 0.15, 0.3)),
    'm': ('P', 7, 0.45, 0.15),
    **dict.fromkeys('fv', ('F', 8, 0.3, 0.8)),
    **dict.fromkeys('szʃʒ', ('S', 9, 0.35, 1.0)),
    **dict.fromkeys('tdnlkɡgŋθðɾʔ', ('D', 6, 0.4, 0.45)),
    'h': ('a', 5, 0.25, 0.6),
}


def recording(path):
    raw = subprocess.run(['ffmpeg', '-loglevel', 'error', '-i', path, '-f', 'f32le', '-ac', '1', '-ar', str(RATE), '-'], check=True, capture_output=True).stdout
    x = np.frombuffer(raw, '<f4')
    n = max(1, len(x) // STEP)
    wide = 600
    x = np.pad(x, (wide // 2, wide))
    frames = np.stack([x[i * STEP : i * STEP + wide] for i in range(n)]) * np.hanning(wide)
    power = np.abs(np.fft.rfft(frames)) ** 2
    hz = np.fft.rfftfreq(wide, 1 / RATE)
    loud = np.log10(power.sum(1) + 1e-6)
    low, high = np.percentile(loud, [8, 95])
    loud = ((loud - low) / max(high - low, 0.5)).clip(0, 1)
    middle = (power * hz).sum(1) / (power.sum(1) + 1e-6)
    a, b = np.percentile(middle, [5, 95])
    return loud, ((middle - a) / max(b - a, 1)).clip(0, 1)


def sounds(words, voice, speak):
    said = speak.phonemize(words.replace('’', "'").replace('“', '').replace('”', '').replace('Dr ', 'Doctor '), 'en-gb' if voice[0] == 'b' else 'en-us')
    out = [('.', 4, 0.0, 0.3)]
    for c in said:
        if c == 'ː' and out:
            s = out[-1]
            out[-1] = (s[0], s[1] * 1.5, *s[2:])
        elif c in SOUNDS:
            out.append(SOUNDS[c])
        elif re.match(r'[.,!?;:—]', c):
            out.append(('.', 22, 0.0, 0.3))
    out.append(('.', 6, 0.0, 0.3))
    # nothing is said in less than a third of its usual time
    return [(shape, long / parts, e, b) for shape, long, e, b in out for parts in [1 if shape == '.' else max(1, round(long / 3))] for _ in range(parts)]


def fit(list_, loud, bright):
    """The cheapest way through the sounds in order, one step at a time. Silences may be left out."""
    n, m = len(loud), len(list_)
    E, B = np.array([s[2] for s in list_]), np.array([s[3] for s in list_])
    still = np.array([s[0] == '.' for s in list_])
    long = np.array([s[1] for s in list_])
    middle = (np.cumsum(long) - long / 2) / long.sum() * n
    t = np.arange(n)[:, None]
    cost = (loud[:, None] - E) ** 2 + 0.45 * (bright[:, None] - B) ** 2 * (E > 0.05) + 0.003 * ((t - middle) / 6) ** 2
    best = np.full(m, np.inf)
    best[0] = cost[0, 0]
    if m > 1:
        best[1] = cost[0, 1]
    came = np.zeros((n, m), np.int8)
    leave = 0.5 / long  # staying costs a little more for short sounds
    for i in range(1, n):
        stay = best + leave * 0.12
        one = np.r_[np.inf, best[:-1]]
        two = np.r_[np.inf, np.inf, np.where(still[1:-1], best[:-2], np.inf)]
        all_ = np.stack([stay, one, two])
        came[i] = all_.argmin(0)
        best = all_.min(0) + cost[i]
    path = np.zeros(n, int)
    path[-1] = m - 1 if best[-1] <= best[-2] else m - 2
    for i in range(n - 1, 0, -1):
        path[i - 1] = path[i] - came[i, path[i]]
    return path


def main():
    script = "import('" + SITE + "js/said.js').then((s) => console.log(JSON.stringify(s.SAID)))"
    said = json.loads(subprocess.run(['node', '-e', script], check=True, capture_output=True, text=True).stdout)
    speak, lips = Tokenizer(), {}
    for line, name in said.items():
        who, words = line.split('|', 1)
        if not who:
            continue  # nobody is seen telling the story
        loud, bright = recording(SITE + f'voice/{name}.mp3')
        list_ = sounds(words, CAST[who][0], speak)
        path = fit(list_, loud, bright)
        text, hop = '', 100 // OUT
        for i in range(0, len(path), hop):
            shapes = [list_[k][0] for k in path[i : i + hop]]
            # lips that close must be seen to close, however short it was
            text += next((s for s in 'PF' if shapes.count(s) >= 2), max(set(shapes), key=shapes.count))
        lips[name] = text
    body = json.dumps(lips, indent=2)
    open(SITE + 'js/lips.js', 'w').write(f'// Written by art/lips.py: the shape of the mouth, twenty times a second, for each recording.\nexport const LIPS = {body};\n')
    print(len(lips), 'lines', len(body), 'bytes')


if __name__ == '__main__':
    main()
