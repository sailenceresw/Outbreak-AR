# The game's own object spotter

`build_spotter.py` makes `Assets/Resources/Spotter/Spotter.onnx` from YOLOX-Nano. It keeps 14 of the 80 kinds, fixes the picture at 384 x 224 for a phone held sideways, and puts the colour and box sums inside the model.

```
git clone https://github.com/Megvii-BaseDetection/YOLOX
curl -LO https://github.com/Megvii-BaseDetection/YOLOX/releases/download/0.1.1rc0/yolox_nano.pth
pip install torch torchvision onnx onnxruntime opencv-python loguru tabulate psutil
python build_spotter.py --yolox YOLOX --weights yolox_nano.pth --out ../../Assets/Resources/Spotter/Spotter.onnx
python check_spotter.py ../../Assets/Resources/Spotter/Spotter.onnx path/to/coco128
```

## How good it is now

Measured on the 128 photos of COCO128, counting things that fill at least 3% of the picture. These photos are among the ones YOLOX was trained on, so expect less in a real room.

| Picture | Found | Right | One picture, one desktop core |
|---|---|---|---|
| 320 x 192 | 70% | 83% | 4.2 ms |
| **384 x 224** | **75%** | **83%** | **5.9 ms** |
| 416 x 416 | 77% | 85% | 12.4 ms |

It is good with people, cars and bikes, and weak with sofas (5 of 16) and screens (1 of 4). The game waits for two sightings before it believes one.

## Next: training on our own pictures

The weights are still YOLOX's. To make it better in real homes it needs pictures of them: phone held sideways, evening light, sofas, beds, TVs, tables and fridges, 200 to 300 to start with. Use our own photos, pictures rendered in Unity, and open datasets whose picture licences allow commercial use. Don't use pictures found through an image search. Training needs a graphics card.
