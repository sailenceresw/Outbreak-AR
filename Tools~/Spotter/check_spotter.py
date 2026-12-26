"""Measures a spotter on photos with known answers (YOLO text labels), and how long it takes on this computer.

    python check_spotter.py spotter.onnx path/to/coco128
"""
import glob
import os
import sys
import time

import cv2
import numpy as np
import onnxruntime as ort

from build_spotter import KINDS

# what the game tells apart; the model's kinds fold into these
GROUPS = {"person": [0], "bike": [1, 3], "vehicle": [2, 5, 7], "seat": [56, 57], "plant": [58], "bed": [59],
          "table": [60], "screen": [62, 63], "fridge": [72]}
OF = {k: g for g, ks in GROUPS.items() for k in ks}


def fit(picture, w, h):
    """The whole photo inside the model's picture, grey round it; the scale and offset to undo it."""
    s = min(w / picture.shape[1], h / picture.shape[0])
    nw, nh = int(picture.shape[1] * s), int(picture.shape[0] * s)
    out = np.full((h, w, 3), 114, np.uint8)
    x, y = (w - nw) // 2, (h - nh) // 2
    out[y:y + nh, x:x + nw] = cv2.resize(picture, (nw, nh), interpolation=cv2.INTER_AREA)
    return out, s, x, y


def iou(a, b):
    x = min(a[2], b[2]) - max(a[0], b[0])
    y = min(a[3], b[3]) - max(a[1], b[1])
    if x <= 0 or y <= 0:
        return 0.0
    return x * y / ((a[2] - a[0]) * (a[3] - a[1]) + (b[2] - b[0]) * (b[3] - b[1]) - x * y)


def spot(session, picture, least):
    _, _, h, w = session.get_inputs()[0].shape
    small, s, ox, oy = fit(picture, w, h)
    boxes, scores = session.run(None, {"picture": small[..., ::-1].transpose(2, 0, 1)[None].astype(np.float32) / 255})
    kinds = list(KINDS)
    found = []
    best = scores[0].argmax(1)
    top = scores[0].max(1)
    for i in np.argsort(-top):
        if top[i] < least:
            break
        cx, cy, bw, bh = boxes[0][i] * [w, h, w, h]
        box = [(cx - bw / 2 - ox) / s, (cy - bh / 2 - oy) / s, (cx + bw / 2 - ox) / s, (cy + bh / 2 - oy) / s]
        group = OF[kinds[best[i]]]
        if all(g != group or iou(box, b) < 0.5 for g, b, _ in found):
            found.append((group, box, float(top[i])))
    return found


if __name__ == "__main__":
    options = ort.SessionOptions()
    options.intra_op_num_threads = 1
    session = ort.InferenceSession(sys.argv[1], options)
    least = float(sys.argv[3]) if len(sys.argv) > 3 else 0.35
    tally = {g: [0, 0, 0] for g in GROUPS}
    for path in sorted(glob.glob(os.path.join(sys.argv[2], "images", "*", "*.jpg"))):
        picture = cv2.imread(path)
        h, w = picture.shape[:2]
        label = path.replace("images", "labels").replace(".jpg", ".txt")
        real = []
        if os.path.exists(label):
            for line in open(label):
                k, cx, cy, bw, bh = map(float, line.split())
                # the game only cares about things that fill a good part of the view
                if int(k) in OF and bw * bh > 0.03:
                    real.append([OF[int(k)], [(cx - bw / 2) * w, (cy - bh / 2) * h, (cx + bw / 2) * w, (cy + bh / 2) * h], False])
        for r in real:
            tally[r[0]][0] += 1
        for group, box, _ in spot(session, picture, least):
            if (box[2] - box[0]) * (box[3] - box[1]) < 0.03 * w * h:
                continue
            hit = max((r for r in real if r[0] == group and not r[2]), key=lambda r: iou(r[1], box), default=None)
            if hit and iou(hit[1], box) > 0.5:
                hit[2] = True
                tally[group][1] += 1
            else:
                tally[group][2] += 1
    print("%-9s %5s %5s %6s" % ("kind", "real", "found", "wrong"))
    for g, t in tally.items():
        print("%-9s %5d %5d %6d" % (g, *t))
    total = np.sum(list(tally.values()), 0)
    print("all       %5d %5d %6d   found %.0f%%, right %.0f%%" % (*total, 100 * total[1] / total[0], 100 * total[1] / max(total[1] + total[2], 1)))
    _, _, h, w = session.get_inputs()[0].shape
    blank = {"picture": np.random.rand(1, 3, h, w).astype(np.float32)}
    for _ in range(5):
        session.run(None, blank)
    start = time.perf_counter()
    for _ in range(50):
        session.run(None, blank)
    print("%d x %d, %.1f ms a picture on one core here" % (w, h, (time.perf_counter() - start) * 20))
