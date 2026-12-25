"""Last step: gzips every .bin in public/models and lists the size of each file, so the game can show honest progress."""

import gzip
import json
import os

from paths import ROOT

SITE = ROOT + 'pi-web/public/'
MODELS = SITE + 'models/'
# made on the way but never drawn, so players shouldn't download them
UNUSED = ('jogger-n.webp', 'neighbour-n.webp', 'shopkeeper-n.webp', 'student-n.webp', 's-glass-n.webp', 's-lit-n.webp')

if __name__ == '__main__':
    for name in UNUSED:
        if os.path.exists(MODELS + name):
            os.remove(MODELS + name)
    for name in sorted(os.listdir(MODELS)):
        data = open(MODELS + name, 'rb').read()
        if name.endswith('.bin') and data[:2] != b'\x1f\x8b':
            open(MODELS + name, 'wb').write(gzip.compress(data, 9, mtime=0))
    sizes = {name: os.path.getsize(MODELS + name) for name in sorted(os.listdir(MODELS))}
    text = json.dumps(sizes, indent=2)
    open(SITE + 'js/sizes.js', 'w').write(f'// Written by art/squeeze.py: what each model file weighs on the way down.\nexport const SIZES = {text};\n')
    print(len(sizes), 'files', sum(sizes.values()), 'bytes')
