# Story voices

`lines.tsv` holds every story line in Nepali: the recording's name (level, `a` opening or `b` closing, line number; `21` is the ending), who says it, and the words. The English subtitles are in `Assets/Scripts/LevelCatalog.cs`; when one changes, change its line here too.

To make the recordings again, in an empty folder:

1. Unpack [Piper](https://github.com/rhasspy/piper/releases) 2023.11.14-2 for Windows into `zip/`.
2. From [piper-voices](https://huggingface.co/rhasspy/piper-voices/tree/main/ne/ne_NP), save `ne_NP-google-medium` as `voices/google.onnx` and `ne_NP-chitwan-medium` as `voices/chitwan.onnx`, each with its `.onnx.json`. This Piper only reads single-letter sounds, so delete the two-letter keys (such as `aɪ`) from `phoneme_id_map` in both `.json` files.
3. Make folders `raw` and `voice`, then run `node speak.js` and `node finish.js` from there.
4. Copy `voice/*.wav` to `Assets/Resources/StoryVoices`.

`crowd.js` mixes the background of the panic scenes. Save the three screams named in the main README as `scream/men.wav`, `scream/ahhh.wav` and `scream/demon.wav`, make folders `shouts` and `sounds`, run `node crowd.js`, and copy `sounds/*.wav` to `Assets/Resources/StorySounds`.
