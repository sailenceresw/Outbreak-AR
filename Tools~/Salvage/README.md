# Salvage models

The four pieces of salvage that zombies drop (scrap metal, cloth, chemicals, wire) are made by
`salvage.py` in [Blender](https://www.blender.org/) 5.3, with no hand modelling:

    blender -b --factory-startup -P salvage.py -- <output folder>

For each item it builds the model, bakes its look into one 512 px picture, exports an FBX for Unity
and renders a 256 px icon with a see-through background. Copy the results into the game:

- `<Name>.fbx` to `Assets/Resources/Salvage/`
- `<Name>_color.png` to `Assets/Resources/Salvage/Textures/`
- `<Name>_icon.png` to `Assets/Resources/Icons/<Name>.png`
