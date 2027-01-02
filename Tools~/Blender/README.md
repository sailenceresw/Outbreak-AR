# Blender models

The game's small props are made by these scripts in [Blender](https://www.blender.org/) 5.3, with no
hand modelling. `kit.py` holds what they share (materials, baking, export, icons); each other script
is one set of models:

| Script | Models | Copy into |
|---|---|---|
| `salvage.py` | Scrap, Cloth, Chemicals, Wire (salvage zombies drop for the workbench) | `Assets/Resources/Salvage/` |
| `props.py` | AmmoCan, MedKit (the supply drops) | `Assets/Resources/Pickups/` |
| `story.py` | Keycard, AcidSample, Diary (story items found during fights) | `Assets/Resources/StoryItems/` |
| `walls.py` | Pipes, BoardedWindow, Poster, Vent (fixed to the ruined room's walls) | `Assets/Resources/WallProps/` |
| `fx.py` | Casing, ShotgunShell, Grenade, Trap (spent shells, the thrown grenade and capture trap) | `Assets/Resources/FX/Models/` |
| `pistol.py` | Pistol, the H7 the player starts with, with a 1024 px picture and its side view | `Assets/Resources/Weapons/` |
| `guns.py` | Sniper, Crossbow, with side views for the shop (`<name>_side.png` becomes `Resources/WeaponIcons/<name>.png`) | `Assets/Resources/Weapons/` |
| `gadgets.py` | TurretBase, TurretHead, Mine, Decoy, Wire (the gadgets set down in a fight) | `Assets/Resources/Gadgets/` |
| `zombie_gear.py` | RiotHelmet, RiotVest, BloaterSac (worn by the Riot and Bloater zombies) | `Assets/Resources/ZombieGear/` |

Run one with:

    blender -b --factory-startup -P props.py -- <output folder>

or, without installing Blender, `pip install bpy` and `python3 props.py -- <output folder>`.

For each model it builds the mesh, bakes its look into one 512 px picture, exports an FBX for Unity
and renders a 256 px icon with a see-through background. Copy the results into the game:

- `<Name>.fbx` to the folder in the table
- `<Name>_color.png` to that folder's `Textures/`
- `<Name>_icon.png` to `Assets/Resources/Icons/<Name>.png`, where the game shows an icon (salvage)

Each run prints every model's triangle count and size in metres; keep props under about 5,000
triangles, as several can be on screen at once on a phone.

## The ruined room's surfaces

`room.py` makes the pictures laid over the scanned room: `Wall` (bricks under chipped plaster),
`Floor` (cracked concrete with rubble and casings) and `Metal` (rusty riveted plates, over tables),
each with a `_normal` map. Each is real geometry in one tile, copied into the tiles around it, and
rendered from straight above, so the pictures repeat without seams:

    blender -b --factory-startup -P room.py -- <output folder>

It takes about three minutes. Copy all six PNGs to `Assets/Resources/Room/`; the `_normal` ones are
imported as normal maps. `ROOM_ONLY=Wall` makes just one, and `ROOM_SIZE=256 ROOM_SAMPLES=8` makes a
quick small draft.

## The home screen's backdrop

`backdrop.py` renders a quarantined street at night: burning cars (glowing volumes, with smoke over
them), wrecks, a barricade, and shapes far off in the haze. The game's own zombies stand in front of it
on the menu (`Assets/Resources/Art/HomeHorde.png`, rendered in Unity), and the menus behind the home
screen show it darkened.

    blender -b --factory-startup -P backdrop.py -- <output folder>

At 1280 x 576 and 64 samples it takes about ten minutes. Copy `Backdrop.png` to
`Assets/Resources/Art/HomeBackdrop.png`. `BACKDROP_W=640 BACKDROP_H=288 BACKDROP_SAMPLES=24` makes a
quick draft.

## Raised icons

`icons.py` shades the flat white icons in `icons_flat/` (from game-icons.net, CC BY 3.0; see
`Assets/Resources/Icons/CREDITS.txt`): a bevel lit from the top left, a steel shine, a darker rim and a
drop shadow. They stay near white so the game can still tint them.

    blender -b --factory-startup -P icons.py -- icons_flat <output folder> [Name ...]

Copy the results to `Assets/Resources/Icons/`. A new icon goes in `icons_flat/` first, as a white
512 px PNG on a clear background.
