# Blender models

The game's small props are made by these scripts in [Blender](https://www.blender.org/) 5.3, with no
hand modelling. `kit.py` holds what they share (materials, baking, export, icons); each other script
is one set of models:

| Script | Models | Copy into |
|---|---|---|
| `salvage.py` | Scrap, Cloth, Chemicals, Wire (salvage zombies drop for the workbench) | `Assets/Resources/Salvage/` |
| `props.py` | AmmoCan, MedKit (the supply drops) | `Assets/Resources/Pickups/` |
| `story.py` | Keycard, AcidSample, Diary (story items found during fights) | `Assets/Resources/StoryItems/` |

Run one with:

    blender -b --factory-startup -P props.py -- <output folder>

For each model it builds the mesh, bakes its look into one 512 px picture, exports an FBX for Unity
and renders a 256 px icon with a see-through background. Copy the results into the game:

- `<Name>.fbx` to the folder in the table
- `<Name>_color.png` to that folder's `Textures/`
- `<Name>_icon.png` to `Assets/Resources/Icons/<Name>.png`, where the game shows an icon (salvage)

Each run prints every model's triangle count and size in metres; keep props under about 5,000
triangles, as several can be on screen at once on a phone.
