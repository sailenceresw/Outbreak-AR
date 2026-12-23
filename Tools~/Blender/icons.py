# Raised, metal-shaded icons from the flat white game-icons.net silhouettes in icons_flat/.
# Each icon gets a bevel lit from the top left, a cool shine, a darker rim and a soft drop shadow.
# The result stays near white so the game can still tint an icon with Image.color.
#   blender -b --factory-startup -P icons.py -- <flat folder> <out folder> [Name ...]
import bpy, os, sys
import numpy as np

args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[0], args[1]
only = set(args[2:])
PAD = 32          # room around the icon for the shadow


def blur(a, sigma):
    # gaussian blur through the FFT, wrapping is harmless with the padding
    h, w = a.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    g = np.exp(-2 * (np.pi * sigma) ** 2 * (fx * fx + fy * fy))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def emboss(alpha):
    size = alpha.shape[0]
    # height: a rounded bevel that rises over the first few pixels inside the edge
    height = smooth(0.0, 1.0, blur(alpha, size / 110)) * alpha
    gy, gx = np.gradient(blur(height, 1.2))
    k = size / 18
    n = np.dstack([-gx * k, -gy * k, np.ones_like(gx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)

    light = np.array([-0.55, 0.65, 0.75])       # pixels run bottom-up, so +y is the top
    light /= np.linalg.norm(light)
    half = light + np.array([0, 0, 1.0])
    half /= np.linalg.norm(half)
    diffuse = np.clip(n @ light, 0, 1)
    spec = np.clip(n @ half, 0, 1) ** 36

    # brushed metal: brighter at the top of the icon, a little darker at the bottom
    rows = np.where(alpha.max(axis=1) > 0.5)[0]
    lo, hi = (rows.min(), rows.max()) if len(rows) else (0, size - 1)
    t = np.clip((np.arange(size) - lo) / max(1, hi - lo), 0, 1)[:, None]
    base = 0.74 + 0.26 * t

    tone = base * (0.6 + 0.45 * diffuse) + 0.55 * spec
    # a thin darker rim right at the outline, so the shape reads on bright buttons too
    tone *= 0.55 + 0.45 * smooth(0.25, 0.9, blur(alpha, 1.6))
    tone = np.clip(tone, 0, 1)
    # cool steel tint, kept slight
    rgb = np.dstack([tone * 0.97, tone * 0.985, tone])

    # drop shadow below and a little to the right
    shadow = np.roll(np.roll(blur(alpha, size / 90), -int(size / 70), axis=0), int(size / 200), axis=1)
    shadow = np.clip(shadow * 0.75, 0, 1)
    a_out = alpha + shadow * (1 - alpha)
    rgb_out = rgb * alpha[..., None] / np.maximum(a_out, 1e-4)[..., None]
    return np.dstack([rgb_out, a_out])


os.makedirs(out, exist_ok=True)
for name in sorted(os.listdir(src)):
    if not name.lower().endswith(".png"):
        continue
    stem = name[:-4]
    if only and stem not in only:
        continue
    img = bpy.data.images.load(os.path.join(src, name))
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    alpha = px[..., 3] * (px[..., :3].max(axis=2) > 0.5)   # white shape only
    bpy.data.images.remove(img)

    canvas = np.zeros((h + 2 * PAD, w + 2 * PAD), np.float32)
    canvas[PAD:PAD + h, PAD:PAD + w] = alpha
    result = emboss(canvas)

    size = canvas.shape[0]
    outimg = bpy.data.images.new(stem, size, size, alpha=True)
    outimg.alpha_mode = 'STRAIGHT'
    outimg.colorspace_settings.name = 'sRGB'
    outimg.pixels = result.astype(np.float32).ravel()
    outimg.filepath_raw = os.path.join(out, name)
    outimg.file_format = 'PNG'
    outimg.save()
    bpy.data.images.remove(outimg)
    print("icon", stem)
