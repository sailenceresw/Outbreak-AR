"""Builds the game's own object spotter from YOLOX-Nano (Apache 2.0).

    python build_spotter.py --yolox path/to/YOLOX --weights yolox_nano.pth --out spotter.onnx

YOLOX-Nano knows 80 kinds of thing. The game needs 14, seen through a phone held sideways, so this keeps only those
outputs of the last layers, fixes the picture at 384 x 224, and puts the preparation and the box sums inside the
model. In: 1x3x224x384, RGB, 0 to 1. Out: boxes (centre and size, 0 to 1 of the picture) and a score for each kind.
"""
import argparse
import sys

import torch
import torch.nn as nn

# place in the 80, in the order the game's ThingKind expects (SpotterKinds.cs)
KINDS = {0: "person", 1: "bicycle", 2: "car", 3: "motorbike", 5: "bus", 7: "truck", 56: "chair", 57: "sofa",
         58: "plant", 59: "bed", 60: "table", 62: "tv", 63: "laptop", 72: "fridge"}
WIDTH, HEIGHT = 384, 224


class Spotter(nn.Module):
    def __init__(self, yolox, width, height):
        super().__init__()
        self.yolox = yolox
        yolox.head.decode_in_inference = False
        grid, step = [], []
        for stride in (8, 16, 32):
            ys, xs = torch.meshgrid(torch.arange(height // stride), torch.arange(width // stride), indexing="ij")
            grid.append(torch.stack((xs, ys), 2).reshape(-1, 2).float())
            step.append(torch.full((grid[-1].shape[0], 1), float(stride)))
        self.register_buffer("grid", torch.cat(grid)[None])
        self.register_buffer("step", torch.cat(step)[None])
        self.register_buffer("size", torch.tensor([width, height]).float())

    def forward(self, picture):
        # YOLOX was trained on blue, green, red from 0 to 255
        r, g, b = picture[:, 0:1], picture[:, 1:2], picture[:, 2:3]
        out = self.yolox(torch.cat((b, g, r), 1) * 255.0)
        centre = (out[..., 0:2] + self.grid) * self.step / self.size
        extent = torch.exp(out[..., 2:4]) * self.step / self.size
        return torch.cat((centre, extent), -1), out[..., 4:5] * out[..., 5:]


def load(yolox_dir, weights, kinds=tuple(KINDS)):
    sys.path.insert(0, yolox_dir)
    from yolox.models import YOLOX, YOLOPAFPN, YOLOXHead
    channels = [256, 512, 1024]
    model = YOLOX(YOLOPAFPN(0.33, 0.25, in_channels=channels, depthwise=True), YOLOXHead(80, 0.25, in_channels=channels, depthwise=True))
    for m in model.modules():
        if isinstance(m, nn.BatchNorm2d):
            m.eps, m.momentum = 1e-3, 0.03
    model.load_state_dict(torch.load(weights, map_location="cpu", weights_only=True)["model"])
    keep = torch.tensor(kinds)
    for i, old in enumerate(model.head.cls_preds):
        new = nn.Conv2d(old.in_channels, len(kinds), 1)
        new.weight.data, new.bias.data = old.weight.data[keep].clone(), old.bias.data[keep].clone()
        model.head.cls_preds[i] = new
    model.head.num_classes = len(kinds)
    return model.eval()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--yolox", required=True)
    parser.add_argument("--weights", required=True)
    parser.add_argument("--out", default="spotter.onnx")
    args = parser.parse_args()
    spotter = Spotter(load(args.yolox, args.weights), WIDTH, HEIGHT).eval()
    torch.onnx.export(spotter, torch.rand(1, 3, HEIGHT, WIDTH), args.out, opset_version=15, dynamo=False,
                      input_names=["picture"], output_names=["boxes", "scores"])
    print("wrote", args.out, sum(p.numel() for p in spotter.parameters()), "parameters")
