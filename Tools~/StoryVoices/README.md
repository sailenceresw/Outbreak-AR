# Story voices

`lines.tsv` holds every story line in Nepali: the recording's name (level, `a` opening or `b` closing, line number; `21` is the ending after Dinesh, `25` the final ending; `n1` lines are Night 1), who says it, and the words. `styles.tsv` says how each line is spoken (for example "terrified teenage girl, whispering fast, out of breath"). The English subtitles are in `Assets/Scripts/LevelCatalog.cs`; when one changes, change its line here too.

The voices are Google's Gemini speech voices (`gemini-3.8-flash-tts`):

| Who | Voice |
|---|---|
| Mira | Leda |
| Asha | Kore |
| Suraj | Puck |
| Dinesh Karki | Enceladus |
| Narrator | Charon |
| Emergency broadcast | Alnilam |
| Kamala | Gacrux |

To make the recordings again:

1. Get a Gemini API key at [aistudio.google.com](https://aistudio.google.com/apikey) and set it as the `GEMINI_API_KEY` environment variable. The scripts never print or save it. The free plan allows about 10 voice requests a day, so the whole story takes more than one day.
2. Copy this folder somewhere empty and make folders `raw`, `voice`, `shouts`, `sounds` and `scream` in it.
3. Make the lines one character at a time, several lines per request: `node batch.js ask <name> <line ids...>`, for example `node batch.js ask asha1 03a1 03a2 03b1`. Each request is saved in `raw/` and cut at its long pauses into `voice/<id>.wav`. `node gemini.js <id>` makes a single line on its own.
4. `node check.js <ids...>` has Gemini write down what it hears and scores it against `lines.tsv`; make again any line that scores low. It uses the newest Gemini Flash model; when that one is used up for the day, pick another with the `EAR` environment variable, for example `EAR=gemini-3.6-flash`.
   When the model leaves no clear pauses between lines, a cut can land in the middle of one. `node piece.js <raw name> <from> <to> <id> <who>` cuts the piece between two times (in seconds) into `try/<id>.wav`, to check and copy over.
5. Copy `voice/*.wav` to `Assets/Resources/StoryVoices`.

The crowd in the panic scenes: `node shouts.js` makes ten Nepali shouts, each by another voice. Save the three screams named in the main README as `scream/men.wav`, `scream/ahhh.wav` and `scream/demon.wav`, run `node crowd.js`, and copy `sounds/*.wav` to `Assets/Resources/StorySounds`.
