# The player's own hands, once for each survivor: the sleeve they wear, and skin or gloves. Run after gun.py.
import cv2
import numpy as np
from paths import ROOT

D = ROOT + 'pi-web/public/models/'
base = cv2.imread(D + 'hands.webp').astype(np.float32) / 255
grey = base @ [0.114, 0.587, 0.299]
y, x = np.mgrid[0:1024, 0:1024]
sleeve = cv2.GaussianBlur(((base[..., 2] < base[..., 1] * 1.05) & (y < 300) & (grey > 0.03)).astype(np.float32), (0, 0), 1)[..., None]
fold = (grey / 0.165)[..., None].clip(0.5, 1.6)
# how far along the sleeve, from the cuff
along = np.where(x < 512, x - 28, 752 - x)
bgr = lambda h: np.array([int(h[i : i + 2], 16) for i in (5, 3, 1)], np.float32) / 255
paint = lambda c: np.broadcast_to(bgr(c), base.shape).copy()


def bands(cloth, colour, *at):
    for a, b in at:
        cloth[(along > a) & (along < b)] = bgr(colour)
    return cloth


def plaid():
    c = paint('#8d1c1a')
    c[(x // 9 % 3 == 0)] *= 0.45
    c[(y // 9 % 3 == 0)] *= 0.55
    return c


# cloth, and gloves or None for bare hands (with how brown they are)
WEAR = {
    'neighbour': (paint('#8a1a1c'), None, 1.12),
    'gardener': (paint('#4a3826'), '#8d9078', 1),
    'lumber': (plaid(), None, 1.05),
    'builder': (bands(paint('#1d3f8a'), '#c9c9c2', (44, 58)), '#6f6430', 1),
    'medic': (bands(paint('#1f3fae'), '#d5d8dc', (30, 48)), None, 1.2),
    'riot': (paint('#191b1e'), '#1b1c1e', 1),
    'fire': (bands(bands(paint('#1d2127'), '#cfc65a', (20, 27), (47, 54)), '#c7cbd0', (27, 47)), '#222326', 1),
}
for name, (cloth, glove, pale) in WEAR.items():
    hand = np.clip(base * pale, 0, 1) if glove is None else bgr(glove) * (0.55 + 1.35 * grey[..., None])
    out = hand * (1 - sleeve) + cloth * fold * sleeve
    out[grey < 0.02] = 0
    cv2.imwrite(D + f'hands-{name}.webp', (out.clip(0, 1) * 255).astype(np.uint8), [cv2.IMWRITE_WEBP_QUALITY, 80])
