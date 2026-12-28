"""Speaks every line of the story with the open Kokoro voices (Apache 2.0) and writes public/voice and public/js/said.js.

Needs `pip install kokoro-onnx soundfile`, ffmpeg, node, and the two model files from
https://github.com/thewh1teagle/kokoro-onnx/releases (model-files-v1.0) in the folder named by KOKORO."""

import json
import os
import subprocess
import tempfile

import soundfile
from kokoro_onnx import Kokoro

from paths import ROOT

SITE = ROOT + 'pi-web/public/'
FOLDER = os.environ.get('KOKORO', 'kokoro')
# who: voice, pace, and whether it comes over the phone or the radio
CAST = {
    '': ('bm_george', 0.9, False),
    'Mira': ('af_sky', 1.02, True),
    'Asha': ('bf_isabella', 0.96, True),
    'Suraj': ('am_puck', 1.04, True),
    'Halden': ('am_michael', 0.92, True),
    'Kamala': ('bf_emma', 0.84, False),
    'Kamala’s note': ('bf_emma', 0.82, False),
    'Dinesh': ('bm_lewis', 0.72, False),
    'Dinesh’s diary': ('bm_lewis', 0.86, False),
    'Sagar': ('am_liam', 1.0, False),
    'Rekha': ('bf_alice', 0.98, False),
    'Rekha’s ledger': ('bf_alice', 0.88, False),
    'Bishnu': ('bm_daniel', 0.88, True),
    'Bishnu’s note': ('bm_daniel', 0.86, False),
    'Old Tamang': ('bm_fable', 0.82, True),
    'Dipesh': ('am_fenrir', 1.02, False),
    'Halden’s clipboard': ('am_michael', 0.9, False),
    'The clipboard man': ('am_eric', 0.9, False),
    'Anita’s note': ('bf_lily', 0.86, False),
}
RADIO = 'highpass=f=320,lowpass=f=3300,acompressor=threshold=-20dB:ratio=5,'


def main():
    script = "import('" + SITE + "js/story.js').then((s) => console.log(JSON.stringify(s.everyLine())))"
    lines = json.loads(subprocess.run(['node', '-e', script], check=True, capture_output=True, text=True).stdout)
    kokoro = Kokoro(os.path.join(FOLDER, 'kokoro-v1.0.onnx'), os.path.join(FOLDER, 'voices-v1.0.bin'))
    os.makedirs(SITE + 'voice', exist_ok=True)
    # lines that already have a recording keep it; delete said.js to speak everything again
    script = "import('" + SITE + "js/said.js').then((s) => console.log(JSON.stringify(s.SAID)), () => console.log('{}'))"
    spoken = json.loads(subprocess.run(['node', '-e', script], check=True, capture_output=True, text=True).stdout)
    wanted = [f'{who}|{words}' for who, words in lines]
    said, total = {line: spoken[line] for line in wanted if line in spoken}, 0
    for old in os.listdir(SITE + 'voice'):
        if old[:-4] not in said.values():
            os.remove(SITE + 'voice/' + old)
    number = max((int(name) for name in said.values()), default=-1)
    for who, words in lines:
        if f'{who}|{words}' in said:
            continue
        number += 1
        voice, pace, radio = CAST[who]
        text = words.replace('’', "'").replace('“', '').replace('”', '').replace('Dr ', 'Doctor ')
        sound, rate = kokoro.create(text, voice=voice, speed=pace, lang='en-gb' if voice[0] == 'b' else 'en-us')
        name = f'{number:02d}'
        with tempfile.NamedTemporaryFile(suffix='.wav') as file:
            soundfile.write(file.name, sound, rate)
            tidy = (RADIO if radio else '') + 'silenceremove=start_periods=1:start_threshold=-50dB,loudnorm=I=-17:TP=-1.5'
            subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', file.name, '-af', tidy, '-ar', '24000', '-ac', '1', '-b:a', '40k', SITE + f'voice/{name}.mp3'], check=True)
        said[f'{who}|{words}'] = name
        total += len(sound) / rate
    text = json.dumps(said, indent=2, ensure_ascii=False)
    open(SITE + 'js/said.js', 'w').write(f'// Written by art/voices.py: which recording says which line.\nexport const SAID = {text};\n')
    print(len(said), 'lines', round(total), 'seconds')


if __name__ == '__main__':
    main()
