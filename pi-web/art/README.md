# How the models are made

These scripts turn the Unity game's own files into the small ones in `public/models`. They need `pip install bpy opencv-python-headless numpy pillow` and the repository's LFS files. `gun.py` also needs clones of makehumancommunity's `makehuman` and `mpfb2`, named in `paths.py`.

| Script | Makes |
| --- | --- |
| `convert.py NAME` | One character from `cast.py`: lighter mesh, twenty-two shared bones, one picture. Townspeople with a `dead` number are given dead skin, wounds and blood |
| `dog.py` | Sheru, from Rocketbox. `public/js/dog.js` moves him |
| `sleeves.py` | The player's hands for each survivor. Run after `gun.py` |
| `faces.mjs` | The pictures for the shop and the board, drawn by the game's own renderer. Run last |
| `clips.py` | Motion for all of them, from the Mixamo and Rocketbox clips |
| `gun.py` | The PT-9M, and hands posed round its grip from MakeHuman's public-domain body |
| `guns.py` | The revolver, shotgun, SMG and rifle (Quaternius, CC0) and this game's crossbow, with softened edges and painted wear |
| `street.py` | The street, modelled here, with baked shadowing, and its windows. Raises the back road too |
| `quarter.py` | The back road: fuel station, market, shop, playground, field station. Also writes `public/js/quarter.js`, what stops you there. Called by `street.py` |
| `rooms.py` | The home, shop, clinic and science lab, with their walls and search spots for the game. Run after `surfaces.py` |
| `surfaces.py` | Paints the road, brick, boards, paint, rust and grass. Run after `street.py` |
| `grenade.py` | The grenade |
| `pack.py` | Packs the converted characters for the web |
| `talk.py` | Faces that move: visemes, blinks and brows from Rocketbox, fitted to the game's lighter heads. Run after `pack.py` |
| `voices.py` | Speaks every line of the story and writes `public/voice` |
| `lips.py` | Works out the shape of the mouth twenty times a second for each recording. Run after `voices.py` |
| `squeeze.py` | Run last, after any of the others: gzips the `.bin` files and writes `public/js/sizes.js` |

The survivors, their walk and the dog come from a clone of `microsoft/Microsoft-Rocketbox`, named in `paths.py`.

The soldier's cap, collar and medals carry insignia from a real wartime uniform. `convert.py` removes them and paints out the chest badge. Keep that step.
